using System.Text.RegularExpressions;

namespace Migrator.Core;

public static class MigrationPlanner
{
    private static readonly Regex Native = new(@"^(contentTypes|tabs|groups|properties)_[a-zA-Z0-9_]+$");

    public static MigrationPlan Analyze(Inputs inputs, MigrationOptions options)
    {
        var plan = new MigrationPlan(inputs);
        var cultures = options.Cultures ?? inputs.Index.Values.SelectMany(x => x.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (cultures.Length > 128 || (options.Fallback != null && !cultures.Contains(options.Fallback, StringComparer.OrdinalIgnoreCase)))
        {
            plan.Messages.Add(new("", "", "Select at most 128 cultures and choose a fallback from that selection.", true));
            return plan;
        }
        var outputs = cultures.Select(c => options.CultureMap?.GetValueOrDefault(c) ?? c).ToArray();
        if (outputs.Length == 0 || outputs.Any(c => !ArchiveReader.ValidCulture(c)) ||
            outputs.Distinct(StringComparer.OrdinalIgnoreCase).Count() != outputs.Length)
        {
            plan.Messages.Add(new("", "", "Select unique valid UI cultures.", true));
            return plan;
        }
        var keys = new Dictionary<string,string>(StringComparer.Ordinal);
        var cache = new Dictionary<(string Area, string Alias), IReadOnlyDictionary<string,string>>();
        long outputChars = 0;
        int scanned = 0;
        var used = new HashSet<string>();
        var existing = new HashSet<string>();
        foreach (var (file, source) in inputs.Sources.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var position = -1;
            foreach (var target in ReferenceScanner.Scan(source.Xml.Root!))
            {
                if (++scanned > 100_000 || plan.Messages.Count >= 20_000)
                {
                    plan.Messages.Add(new(file, "", "Preview too large. Split the input archives.", true));
                    return plan;
                }
                position++;
                var raw = target.Node.Value.Trim();
                if (raw.StartsWith("{#") && raw.EndsWith('}')) raw = raw[1..^1];
                void Issue(string message, bool block = true) => plan.Messages.Add(new(file, target.Field, message, block));
                if (!raw.StartsWith('#'))
                {
                    if (raw.Contains("{#")) Issue("Embedded reference preserved.", false);
                    continue;
                }
                var alias = raw[1..];
                if (Native.IsMatch(alias))
                {
                    existing.Add(alias);
                    if (!alias.StartsWith(target.Area + "_", StringComparison.Ordinal)) Issue("Existing area mismatch preserved: " + raw, false);
                    continue;
                }
                if (options.Files != null && !options.Files.Contains(file)) continue;
                if (target.Area == "") { Issue("Unresolved container for " + raw); continue; }
                if (options.Fields != null && !options.Fields.Contains(target.Field)) continue;
                if (!inputs.Index.TryGetValue(alias, out var translations))
                {
                    Issue("Unknown dictionary reference: " + raw, !options.SkipMissing);
                    continue;
                }
                used.Add(alias);
                var key = Regex.Replace(alias.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
                var id = target.Area + "_" + key;
                if (!cache.TryGetValue((target.Area, alias), out var resolved))
                {
                    var values = new Dictionary<string,string>();
                    for (int i = 0; i < cultures.Length; i++)
                    {
                        var value = translations.GetValueOrDefault(cultures[i]);
                        if (string.IsNullOrWhiteSpace(value))
                        {
                            if (options.Fallback != null) value = translations.GetValueOrDefault(options.Fallback);
                            if (string.IsNullOrWhiteSpace(value))
                            {
                                Issue($"Missing {cultures[i]} for {raw}; skipped.", !options.SkipMissing);
                                break;
                            }
                            Issue($"Using {options.Fallback} for {raw} in {cultures[i]}.", false);
                        }
                        values.Add(outputs[i], value);
                    }
                    if (values.Count != cultures.Length) continue;
                    if (key.Length == 0 || !keys.TryAdd(id, alias))
                    {
                        Issue("Empty or colliding localization key: " + id);
                        continue;
                    }
                    outputChars += values.Values.Sum(v => (long)v.Length + key.Length + 32);
                    if (outputChars > 16 * 1024 * 1024)
                    {
                        Issue("Localization output too large. Select fewer cultures or files.");
                        return plan;
                    }
                    resolved = values.AsReadOnly();
                    cache.Add((target.Area, alias), resolved);
                }
                var replacement = target.Wrapped ? "{#" + id + "}" : "#" + id;
                plan.Rows.Add(new(file, position, target.Field, target.Node.Value, replacement, alias, target.Area, key, resolved));
            }
        }
        foreach (var id in existing.Intersect(keys.Keys))
            plan.Messages.Add(new("", "", "Already referenced native key: " + id, true));
        plan.Incremental = existing.Count != 0;
        plan.UnusedCount = inputs.Index.Count - used.Count;
        return plan;
    }
}
