global using Migrator.Core;
global using System.IO.Compression;

public static class Fixtures
{
    public static MemoryStream Zip(params (string Path, string Xml)[] files)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            foreach (var file in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(file.Path).Open());
                writer.Write(file.Xml);
            }
        stream.Position = 0;
        return stream;
    }

    public const string ArticleXml = "<ContentType Alias='article'><Info><Name>Article</Name><Compositions><Composition>headerControls</Composition></Compositions></Info></ContentType>";

    public static MemoryStream Sample(string folder) => folder switch
    {
        "Dictionary" => Zip([
            ("site.config", "<Dictionary Alias='Site'><Info/><Translations/></Dictionary>"),
            ..new[] { "Content Tab", "Title", "Title Desc", "Subtitle", "Subtitle Desc" }.Select(alias =>
                ($"{alias}.config", $"<Dictionary Alias='{alias}'><Info><Parent>Site</Parent></Info><Translations><Translation Language='en-US'>{(alias == "Content Tab" ? "Content" : alias)}</Translation></Translations></Dictionary>"))]),
        "ContentTypes" => Zip(("article.config", ArticleXml), ("headercontrols.config", """
            <ContentType Alias='headerControls'>
              <Info><Name>Header controls</Name></Info>
              <GenericProperties>
                <GenericProperty><Name>#Title</Name><Alias>title</Alias><Description><![CDATA[#Title Desc]]></Description><Tab Alias='#ContentTab'>#Content Tab</Tab></GenericProperty>
                <GenericProperty><Name>#Subtitle</Name><Alias>subtitle</Alias><Description><![CDATA[#Subtitle Desc]]></Description><Tab Alias='#ContentTab'>#Content Tab</Tab></GenericProperty>
              </GenericProperties>
              <Tabs><Tab><Caption>#Content Tab</Caption><Alias>#ContentTab</Alias><Type>Tab</Type></Tab></Tabs>
            </ContentType>
            """)),
        _ => throw new ArgumentOutOfRangeException(nameof(folder))
    };
}

public class ArchiveTests
{
    [Fact]
    public void ReadsSiteRoot()
    {
        var inputs = ArchiveReader.Read(Fixtures.Sample("Dictionary"), Fixtures.Sample("ContentTypes"));
        Assert.Equal("Content", inputs.Translations["Content Tab"]["en-US"]);
        Assert.Equal(2, inputs.Files.Count);
    }

    [Theory]
    [InlineData("../x.config", "<Dictionary Alias='X'/>")]
    [InlineData("x.config", "<!DOCTYPE Dictionary><Dictionary Alias='X'/>")]
    [InlineData("x.config", "<ContentType/>")]
    [InlineData("x.config", "<Dictionary Alias='A'/>")]
    [InlineData("A.config", "<Dictionary Alias='X'/>")]
    public void InvalidInput(string path, string xml) => Assert.Throws<InvalidDataException>(() =>
        ArchiveReader.Read(Fixtures.Zip(("a.config", "<Dictionary Alias='A'/>"), (path, xml)), Fixtures.Sample("ContentTypes")));

    [Fact]
    public void LimitsExpansion() => Assert.Throws<InvalidDataException>(() => ArchiveReader.Read(
        Fixtures.Zip(("big.config", "<Dictionary Alias='A'>" + new string(' ', 32*1024*1024) + "</Dictionary>")), Fixtures.Sample("ContentTypes")));
}
