using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Migrator.Core;

public static class ArchiveReader
{
    private const int MiB = 1024 * 1024;
    private static readonly Regex Device = new(@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static bool ValidCulture(string value) => Regex.IsMatch(value, "\\A[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8}){0,6}\\z");

    public static Inputs Read(Stream dictionary, Stream contentTypes)
    {
        var inputs = new Inputs();
        foreach (var (path, file) in Unpack(dictionary, "Dictionary"))
        {
            var root = file.Xml.Root!;
            var alias = (string?)root.Attribute("Alias");
            var values = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(alias) || !inputs.Index.TryAdd(alias, values.AsReadOnly()))
                throw new InvalidDataException($"Missing or duplicate dictionary alias in {path}.");
            foreach (var node in root.Element("Translations")?.Elements("Translation") ?? [])
            {
                var culture = (string?)node.Attribute("Language") ?? "";
                if (!ValidCulture(culture) || !values.TryAdd(culture, node.Value))
                    throw new InvalidDataException($"Invalid or duplicate language in {path}.");
            }
        }
        foreach (var (path, file) in Unpack(contentTypes, "ContentType"))
            inputs.Sources.Add(path, file);
        return inputs;
    }

    private static MemoryStream LimitedCopy(Stream source, int limit)
    {
        var copy = new MemoryStream();
        byte[] buffer = new byte[16384];
        int read;
        while ((read = source.Read(buffer)) != 0)
        {
            if (copy.Length + read > limit) throw new InvalidDataException("ZIP exceeds size limit.");
            copy.Write(buffer, 0, read);
        }
        copy.Position = 0;
        return copy;
    }

    private static IEnumerable<(string, SourceFile)> Unpack(Stream source, string kind)
    {
        using var buffer = LimitedCopy(source, 8 * MiB);
        using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
        if (archive.Entries.Count > 4096) throw new InvalidDataException("Too many ZIP entries.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var remaining = 32 * MiB;
        var found = false;
        foreach (var entry in archive.Entries)
        {
            var path = entry.FullName.Replace('\\', '/');
            var parts = path.TrimEnd('/').Split('/');
            if (parts.Any(p => p.Length is 0 or > 255 || p.EndsWith('.') || p.EndsWith(' ') || Device.IsMatch(p) ||
                p.Any(c => char.IsControl(c) || "<>:\"|?*".Contains(c))) || !paths.Add(path))
                throw new InvalidDataException("Unsafe or duplicate ZIP path.");
            if (path.EndsWith('/') && entry.Length == 0) continue;
            if (!path.EndsWith(".config", StringComparison.OrdinalIgnoreCase) || entry.Length > remaining)
                throw new InvalidDataException($"Expected bounded {kind} .config files only: {path}.");
            using var stream = entry.Open();
            using var bytes = LimitedCopy(stream, remaining);
            remaining -= (int)bytes.Length;
            XDocument doc;
            try
            {
                using var reader = XmlReader.Create(bytes, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                doc = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            }
            catch (XmlException ex) { throw new InvalidDataException($"Invalid XML in {path}.", ex); }
            if (doc.Root?.Name != kind || (kind == "ContentType" && doc.Root.Element("Info") is null))
                throw new InvalidDataException($"Expected uSync {kind} in {path}.");
            found = true;
            yield return (path, new(bytes.ToArray(), doc));
        }
        if (!found) throw new InvalidDataException($"No {kind} files found.");
    }
}
