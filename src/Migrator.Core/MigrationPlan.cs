namespace Migrator.Core;

public sealed record MigrationOptions(string[]? Files = null, string[]? Fields = null, string[]? Cultures = null,
    bool SkipMissing = false, string? Fallback = null, Dictionary<string,string>? CultureMap = null);

public sealed record Change(string File, int Position, string Field, string OldValue, string NewValue,
    string Alias, string Area, string Key, IReadOnlyDictionary<string,string> Values);

public sealed record Diagnostic(string File, string Field, string Message, bool Blocking);

public sealed class MigrationPlan
{
    internal MigrationPlan(Inputs inputs) => Source = inputs;
    internal Inputs Source { get; }
    internal List<Change> Rows { get; } = [];
    internal List<Diagnostic> Messages { get; } = [];
    public IReadOnlyList<Change> Changes => Rows.AsReadOnly();
    public IReadOnlyList<Diagnostic> Issues => Messages.AsReadOnly();
    public bool CanExport => !Messages.Any(x => x.Blocking);
    public bool Incremental { get; internal set; }
    public int KeyCount => Rows.Select(x => (x.Area, x.Key)).Distinct().Count();
    public int UnusedCount { get; internal set; }
}
