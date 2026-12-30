using System.IO.Compression;
using System.Text.Json;

namespace Migrator.Core;

internal static class LocalizationWriter
{
    private const string Folder = "App_Plugins/ContentTypeLocalization/";
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    internal static void Write(ZipArchive zip, MigrationPlan plan)
    {
        var prefix = plan.Incremental ? "MergeOnly/" : "";
        var keys = plan.Rows.DistinctBy(x => (x.Area, x.Key)).ToArray();
        var extensions = new List<object>();
        foreach (var culture in keys[0].Values.Keys.Order(StringComparer.Ordinal))
        {
            var file = $"{Folder}content-type-{culture}.js";
            var areas = keys.GroupBy(x => x.Area).ToDictionary(g => g.Key,
                g => g.ToDictionary(x => x.Key, x => x.Values[culture]));
            MigrationExporter.WriteText(zip, prefix + file, "export default " + JsonSerializer.Serialize(areas, Format) + ";\n");
            extensions.Add(new { type = "localization", alias = "ContentTypeLocalization." + culture,
                name = "Content type labels - " + culture, meta = new { culture }, js = "/" + file });
        }
        var manifest = new { name = "Content Type Localization", extensions };
        MigrationExporter.WriteText(zip, prefix + Folder + "umbraco-package.json", JsonSerializer.Serialize(manifest, Format));
    }
}
