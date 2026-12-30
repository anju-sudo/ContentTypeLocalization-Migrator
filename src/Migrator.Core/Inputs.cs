using System.Xml.Linq;

namespace Migrator.Core;

public sealed class Inputs
{
    internal Inputs() { }
    internal Dictionary<string, IReadOnlyDictionary<string,string>> Index { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, SourceFile> Sources { get; } = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string,string>> Translations => Index.AsReadOnly();
    public IReadOnlyCollection<string> Files => Sources.Keys;
}

internal sealed record SourceFile(byte[] Bytes, XDocument Xml);
