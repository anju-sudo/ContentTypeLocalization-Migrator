using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Migrator.Umbraco;

public class EndpointTests
{
    private static MigrationController Controller() => new()
    {
        ControllerContext = new() { HttpContext = new DefaultHttpContext() }
    };

    private static IFormFile File(string name, Stream content) => new FormFile(content, 0, content.Length, name, name + ".zip");

    [Fact]
    public void RequiresBackofficeAdministrator()
    {
        var attribute = Assert.Single(typeof(MigrationController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>());
        Assert.Equal("admin", attribute.Roles);
        Assert.NotEmpty(attribute.AuthenticationSchemes!);
    }

    [Fact]
    public async Task ResubmitsInputsAndRejectsStalePreview()
    {
        var controller = Controller();
        var dictionary = File("dictionary", Fixtures.Sample("Dictionary"));
        var contentTypes = File("contentTypes", Fixtures.Sample("ContentTypes"));
        var preview = Assert.IsType<OkObjectResult>(await controller.Analyze(dictionary, contentTypes, "{}", default));
        var data = JsonSerializer.SerializeToElement(preview.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.True(data.GetProperty("canExport").GetBoolean());
        Assert.Equal(7, data.GetProperty("changes").GetArrayLength());
        var fingerprint = data.GetProperty("fingerprint").GetString();
        Assert.IsType<ConflictObjectResult>(await controller.Export(dictionary, contentTypes, "{\"skipMissing\":true}", fingerprint, default));
        var changed = File("contentTypes", Fixtures.Zip(("x.config", "<ContentType><Info/></ContentType>")));
        Assert.IsType<ConflictObjectResult>(await controller.Export(dictionary, changed, "{}", fingerprint, default));
        var export = Assert.IsType<FileContentResult>(await controller.Export(dictionary, contentTypes, "{}", fingerprint, default));
        using var zip = new ZipArchive(new MemoryStream(export.FileContents));
        Assert.NotNull(zip.GetEntry("ContentTypes/headercontrols.config"));
    }

    [Fact]
    public async Task PreviewReportsOutputCulturesAndFallback()
    {
        var dictionary = File("dictionary", Fixtures.Zip(("a.config", "<Dictionary Alias='A'><Translations><Translation Language='en-US'>Label</Translation></Translations></Dictionary>")));
        var types = File("contentTypes", Fixtures.Zip(("x.config", "<ContentType><Info><Name>#A</Name></Info></ContentType>")));
        var result = Assert.IsType<OkObjectResult>(await Controller().Analyze(dictionary, types,
            """{"cultures":["en-US","da-DK"],"cultureMap":{"en-US":"en","da-DK":"da"},"fallback":"en-US"}""", default));
        var preview = JsonSerializer.SerializeToElement(result.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var change = preview.GetProperty("changes")[0];
        var entry = preview.GetProperty("coverage")[0];
        Assert.Equal(change.GetProperty("area").GetString(), entry.GetProperty("area").GetString());
        Assert.Equal(change.GetProperty("key").GetString(), entry.GetProperty("key").GetString());
        var coverage = entry.GetProperty("cultures");
        Assert.Null(coverage[0].GetProperty("fallback").GetString());
        Assert.Equal("en", coverage[0].GetProperty("culture").GetString());
        Assert.Equal("da", coverage[1].GetProperty("culture").GetString());
        Assert.Equal("en-US", coverage[1].GetProperty("fallback").GetString());
    }

    [Fact]
    public async Task RejectsOversizedOptions()
    {
        var result = await Controller().Analyze(File("dictionary", Fixtures.Sample("Dictionary")),
            File("contentTypes", Fixtures.Sample("ContentTypes")), "{}" + new string(' ', 256 * 1024), default);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task InvalidInputReturnsClientError()
    {
        var file = File("dictionary", new MemoryStream([1, 2, 3]));
        Assert.IsType<BadRequestObjectResult>(await Controller().Analyze(file, file, null, default));
    }
}
