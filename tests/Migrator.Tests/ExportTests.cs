using System.Text.Json;
using System.Xml.Linq;

public class ExportTests
{
    private static ZipArchive Export(Inputs data, MigrationOptions? options = null) =>
        new(new MemoryStream(MigrationExporter.Export(data, MigrationPlanner.Analyze(data, options ?? new()))));

    private static string Text(ZipArchive zip, string name)
    {
        using var reader = new StreamReader(zip.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void RoundTrip()
    {
        var inputs = PlannerTests.Site();
        using var zip = Export(inputs);
        var xml = XDocument.Parse(Text(zip, "ContentTypes/headercontrols.config"));
        var tab = xml.Root!.Element("Tabs")!.Element("Tab")!;
        Assert.Equal("#ContentTab", tab.Element("Alias")!.Value);
        Assert.Equal("#tabs_content_tab", tab.Element("Caption")!.Value);
        Assert.All(xml.Descendants("Tab").Where(t => t.Attribute("Alias") != null), t => Assert.Equal("#ContentTab", t.Attribute("Alias")!.Value));
        using var copy = new MemoryStream();
        zip.GetEntry("ContentTypes/article.config")!.Open().CopyTo(copy);
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(Fixtures.ArticleXml), copy.ToArray());
        Assert.Equal(7, MigrationPlanner.Analyze(inputs, new()).Changes.Count);
        var converted = Fixtures.Zip(zip.Entries.Where(e => e.FullName.StartsWith("ContentTypes/")).Select(e => (e.Name,Text(zip,e.FullName))).ToArray());
        using var again = Export(ArchiveReader.Read(Fixtures.Sample("Dictionary"), converted));
        Assert.All(again.Entries, x => Assert.StartsWith("Reports/", x.FullName));
    }

    [Fact]
    public void PortableModules()
    {
        var data = ArchiveReader.Read(Fixtures.Zip(("a.config", "<Dictionary Alias='=A'><Translations><Translation Language='en-US'>He said &quot;Hi&quot;</Translation><Translation Language='da'>Bl\u00e5</Translation></Translations></Dictionary>")),
            Fixtures.Zip(("ContentTypes/x.config", "<ContentType><Info><Name>#=A</Name><Description>#contentTypes_old</Description></Info></ContentType>")));
        using var zip = Export(data);
        Assert.NotNull(zip.GetEntry("ContentTypes/x.config"));
        Assert.Contains("merge", Text(zip,"README.md"));
        Assert.Contains("'=A", Text(zip,"Reports/mappings.csv"));
        Assert.DoesNotContain(zip.Entries, x => x.FullName.StartsWith("App_Plugins/"));
        using var manifest = JsonDocument.Parse(Text(zip,"MergeOnly/App_Plugins/ContentTypeLocalization/umbraco-package.json"));
        var extensions = manifest.RootElement.GetProperty("extensions");
        Assert.Equal(2, extensions.GetArrayLength());
        foreach (var ext in extensions.EnumerateArray())
        {
            var js = Text(zip, "MergeOnly/" + ext.GetProperty("js").GetString()!.TrimStart('/'));
            Assert.StartsWith("export default ", js);
            using var values = JsonDocument.Parse(js[15..].TrimEnd('\r','\n',';'));
            Assert.Equal(ext.GetProperty("meta").GetProperty("culture").GetString() == "da" ? "Bl\u00e5" : "He said \"Hi\"", values.RootElement.GetProperty("contentTypes").GetProperty("a").GetString());
        }
    }

    [Fact]
    public void RejectsUnresolved() => Assert.Throws<InvalidOperationException>(() => Export(PlannerTests.Data("<Name>#Missing</Name>", "", "A")));
}
