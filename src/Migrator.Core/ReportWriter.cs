using System.IO.Compression;
using System.Text.Json;

namespace Migrator.Core;

internal static class ReportWriter
{
    internal static void Write(ZipArchive zip, MigrationPlan plan)
    {
        var summary = new { plan.KeyCount, references = plan.Rows.Count, plan.Incremental, plan.UnusedCount, issues = plan.Messages.Count };
        MigrationExporter.WriteText(zip, "Reports/summary.json", JsonSerializer.Serialize(summary));
        MigrationExporter.WriteText(zip, "Reports/mappings.csv", "file,field,alias,before,after\r\n" +
            string.Concat(plan.Rows.Select(x => Csv(x.File, x.Field, x.Alias, x.OldValue, x.NewValue))));
        MigrationExporter.WriteText(zip, "Reports/issues.csv", "file,field,message\r\n" +
            string.Concat(plan.Messages.Select(x => Csv(x.File, x.Field, x.Message))));
        if (plan.KeyCount == 0) return;
        var mode = plan.Incremental ? "Incremental export: manually merge entries from MergeOnly before deployment. Never copy partial modules over existing files.\n" : "";
        MigrationExporter.WriteText(zip, "README.md", mode + """
            Back up the database, localization assets and uSync files first. Review Reports for skipped labels.
            Deploy App_Plugins on staging; merge existing manifests and modules instead of overwriting them.
            Restart Umbraco. Compare ContentTypes with the matching export and review uSync changes before importing.
            Import only the intended changes. Reload the browser and verify labels for each backoffice UI culture.
            Keep the generated assets when removing the migrator. Restore backups if verification fails.
            """);
    }

    private static string Csv(params string[] values) => string.Join(',', values.Select(value =>
    {
        if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' || value.StartsWith('\t') || value.StartsWith('\r'))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    })) + "\r\n";
}
