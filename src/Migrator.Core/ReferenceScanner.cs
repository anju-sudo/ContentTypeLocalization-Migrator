using System.Xml.Linq;

namespace Migrator.Core;

internal sealed record Target(XElement Node, string Field, string Area, bool Wrapped = false);

internal static class ReferenceScanner
{
    internal static IEnumerable<Target> Scan(XElement root)
    {
        var info = root.Element("Info")!;
        if (info.Element("Name") is { } name) yield return new(name, "typeName", "contentTypes");
        if (info.Element("Description") is { } desc) yield return new(desc, "typeDescription", "contentTypes");

        var containers = root.Element("Tabs")?.Elements("Tab").ToArray() ?? [];
        var byAlias = containers.ToLookup(x => (string?)x.Element("Alias"), StringComparer.OrdinalIgnoreCase);
        // A caption and every property pointing to it must move together.
        var references = root.Element("GenericProperties")?.Elements("GenericProperty").Elements("Tab")
            .ToLookup(x => (string?)x.Attribute("Alias"), StringComparer.OrdinalIgnoreCase);
        foreach (var tab in containers)
        {
            if (tab.Element("Caption") is { } caption)
            {
                var alias = (string?)tab.Element("Alias");
                var mismatch = byAlias[alias].Count() != 1 || references?[alias].Any(x => x.Value != caption.Value) == true;
                var area = mismatch ? "" : Area(tab);
                yield return new(caption, area, area);
            }
        }
        foreach (var property in root.Element("GenericProperties")?.Elements("GenericProperty") ?? [])
        {
            foreach (var element in property.Elements())
            {
                switch (element.Name.LocalName)
                {
                    case "Name": yield return new(element, "propertyName", "properties"); break;
                    case "Description": yield return new(element, "propertyDescription", "properties", true); break;
                    case "MandatoryMessage": case "ValidationRegExpMessage":
                        yield return new(element, "validation", "properties", true); break;
                    case "Tab":
                        var alias = (string?)element.Attribute("Alias");
                        var matches = byAlias[alias].ToArray();
                        var area = !string.IsNullOrWhiteSpace(alias) && matches.Length == 1 &&
                            matches[0].Element("Caption")?.Value == element.Value ? Area(matches[0]) : "";
                        yield return new(element, area, area);
                        break;
                }
            }
        }
    }

    private static string Area(XElement tab) => tab.Element("Type")?.Value.ToLowerInvariant() switch
    {
        "tab" => "tabs", "group" => "groups", _ => ""
    };
}
