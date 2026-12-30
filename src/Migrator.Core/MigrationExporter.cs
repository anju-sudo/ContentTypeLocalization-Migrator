using System.IO.Compression;
using System.Xml.Linq;

namespace Migrator.Core;

public static class MigrationExporter
{
    public static byte[] Export(Inputs inputs, MigrationPlan plan)
    {
        if (!ReferenceEquals(inputs, plan.Source) || !plan.CanExport)
            throw new InvalidOperationException("Resolve blocking issues and preview these inputs first.");
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            ReportWriter.Write(zip, plan);
            if (plan.KeyCount != 0)
            {
                LocalizationWriter.Write(zip, plan);
                var changes = plan.Rows.ToLookup(x => x.File);
                var hasRoot = inputs.Files.All(p => p.StartsWith("ContentTypes/", StringComparison.OrdinalIgnoreCase));
                foreach (var (path, file) in inputs.Sources)
                {
                    var relative = hasRoot ? path["ContentTypes/".Length..] : path;
                    using var output = zip.CreateEntry("ContentTypes/" + relative).Open();
                    if (!changes.Contains(path))
                    {
                        output.Write(file.Bytes);
                        continue;
                    }
                    var xml = new XDocument(file.Xml);
                    var targets = ReferenceScanner.Scan(xml.Root!).ToArray();
                    foreach (var row in changes[path])
                    {
                        var element = targets[row.Position].Node;
                        if (element.Nodes().FirstOrDefault() is XCData && element.Nodes().Count() == 1)
                            element.ReplaceNodes(new XCData(row.NewValue));
                        else element.Value = row.NewValue;
                    }
                    if (xml.Declaration != null) xml.Declaration.Encoding = "utf-8";
                    xml.Save(output, SaveOptions.DisableFormatting);
                }
            }
        }
        return buffer.ToArray();
    }

    internal static void WriteText(ZipArchive zip, string name, string text)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(text);
    }
}
