using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Migrator.Core;
using OpenIddict.Validation.AspNetCore;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core;

namespace Migrator.Umbraco;

[VersionedApiBackOfficeRoute("content-type-localization-migrator")]
[Authorize(Roles = Constants.Security.AdminGroupAlias, AuthenticationSchemes = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)]
[RequestSizeLimit(17 * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = MaxArchive, ValueLengthLimit = 256 * 1024, ValueCountLimit = 6)]
public sealed class MigrationController : ManagementApiControllerBase
{
    private const int MaxArchive = 8 * 1024 * 1024;
    private static readonly JsonSerializerOptions OptionsJson = new(JsonSerializerDefaults.Web);

    [HttpPost("analyze")]
    [Consumes("multipart/form-data")]
    public Task<IActionResult> Analyze([FromForm] IFormFile? dictionary, [FromForm] IFormFile? contentTypes,
        [FromForm] string? options, CancellationToken cancellationToken) =>
        Process(dictionary, contentTypes, options, null, false, cancellationToken);

    [HttpPost("export")]
    [Consumes("multipart/form-data")]
    public Task<IActionResult> Export([FromForm] IFormFile? dictionary, [FromForm] IFormFile? contentTypes,
        [FromForm] string? options, [FromForm] string? fingerprint, CancellationToken cancellationToken) =>
        Process(dictionary, contentTypes, options, fingerprint, true, cancellationToken);

    private async Task<IActionResult> Process(IFormFile? dictionary, IFormFile? contentTypes, string? options,
        string? fingerprint, bool export, CancellationToken cancellationToken)
    {
        if (dictionary is null || contentTypes is null || dictionary.Length is <= 0 or > MaxArchive || contentTypes.Length is <= 0 or > MaxArchive)
            return BadRequest(new { detail = "Upload two nonempty ZIP archives, up to 8 MiB each." });
        if (options is not null && System.Text.Encoding.UTF8.GetByteCount(options) > 256 * 1024)
            return BadRequest(new { detail = "Migration options must not exceed 256 KiB." });
        try
        {
            var settings = JsonSerializer.Deserialize<MigrationOptions>(options ?? "{}", OptionsJson) ?? new();
            if (settings.Cultures?.Any(string.IsNullOrWhiteSpace) == true || settings.CultureMap?.Values.Any(string.IsNullOrWhiteSpace) == true)
                return BadRequest(new { detail = "Culture names cannot be empty." });
            using var dictionaryStream = new MemoryStream((int)dictionary.Length);
            using var contentTypeStream = new MemoryStream((int)contentTypes.Length);
            // Multipart sections may share one request stream; read them sequentially.
            await dictionary.CopyToAsync(dictionaryStream, cancellationToken);
            await contentTypes.CopyToAsync(contentTypeStream, cancellationToken);
            var dictionaryHash = SHA256.HashData(dictionaryStream.GetBuffer().AsSpan(0, (int)dictionaryStream.Length));
            var typeHash = SHA256.HashData(contentTypeStream.GetBuffer().AsSpan(0, (int)contentTypeStream.Length));
            var settingsHash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(settings, OptionsJson));
            var stamp = Convert.ToHexString(SHA256.HashData([..dictionaryHash, ..typeHash, ..settingsHash]));
            if (export && !string.Equals(stamp, fingerprint, StringComparison.Ordinal))
                return Conflict(new { detail = "Files or settings changed. Preview the migration again." });
            dictionaryStream.Position = 0;
            contentTypeStream.Position = 0;
            var inputs = ArchiveReader.Read(dictionaryStream, contentTypeStream);
            var plan = MigrationPlanner.Analyze(inputs, settings);
            if (export)
                return plan.CanExport ? File(MigrationExporter.Export(inputs, plan), "application/zip", "localization-migration.zip") :
                    Conflict(new { detail = "Resolve blocking issues before exporting." });
            var availableCultures = inputs.Translations.Values.SelectMany(x => x.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return Ok(new
            {
                fingerprint = stamp, plan.CanExport, plan.Incremental, plan.KeyCount, plan.UnusedCount,
                files = inputs.Files.Order(StringComparer.Ordinal),
                cultures = availableCultures.Order(StringComparer.Ordinal),
                coverage = plan.Changes.DistinctBy(x => (x.Area, x.Key)).Select(x => new
                {
                    x.Area, x.Key, cultures = GetCoverage(inputs, settings, settings.Cultures ?? availableCultures, x)
                }),
                changes = plan.Changes.Select(x => new { x.File, x.Field, x.OldValue, x.NewValue, x.Area, x.Key }),
                plan.Issues
            });
        }
        catch (InvalidDataException ex) { return BadRequest(new { detail = ex.Message }); }
        catch (JsonException) { return BadRequest(new { detail = "Migration options are invalid." }); }
    }

    private static IEnumerable<object> GetCoverage(Inputs inputs, MigrationOptions settings, string[] cultures, Change change)
    {
        var translations = inputs.Translations[change.Alias];
        foreach (var culture in cultures)
            yield return new
            {
                culture = settings.CultureMap?.GetValueOrDefault(culture) ?? culture,
                fallback = string.IsNullOrWhiteSpace(translations.GetValueOrDefault(culture)) ? settings.Fallback : null
            };
    }
}
