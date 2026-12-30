# Content Type Localization Migrator - Core preview

Offline .NET 10 library, not a dashboard. Provide two separate ZIPs of uSync .config files: Dictionary and ContentTypes. The caller owns the streams.

```csharp
using Migrator.Core;
using var dictionary = File.OpenRead("Dictionary.zip");
using var types = File.OpenRead("ContentTypes.zip");
var inputs = ArchiveReader.Read(dictionary, types);
var plan = MigrationPlanner.Analyze(inputs, new MigrationOptions());
foreach (var issue in plan.Issues) Console.WriteLine(issue);
foreach (var change in plan.Changes)
    Console.WriteLine($"{change.File}: {change.OldValue} -> {change.NewValue}");
if (plan.CanExport && Console.ReadLine() == "export")
{
    using var output = File.Open("Migration.zip", FileMode.CreateNew);
    output.Write(MigrationExporter.Export(inputs, plan));
}
```

Defaults select all files, fields and cultures. Review region mappings and missing values before exporting. Back up files and database and review uSync differences on staging before manual import. Merge incremental resources from MergeOnly; do not overwrite existing modules. A no-change run produces reports only. This preview has not been validated in a running Umbraco backoffice.
