using System.Text;

namespace FFXIInventoryViewer.Core;

public static class CsvExporter
{
    public static readonly string[] Fields = ["Character", "Container", "Name", "Count", "Attributes", "Description", "Type/slot", "Races", "Level", "Jobs", "Remarks"];

    public static string BuildBgWikiUrl(string displayName)
    {
        var title = string.Join('_', displayName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return $"https://www.bg-wiki.com/ffxi/{Uri.EscapeDataString(title)}";
    }

    public static async Task ExportAsync(string destination, IEnumerable<string> selectedFields,
        IEnumerable<(CharacterInfo Character, IEnumerable<InventoryItem> Items)> byCharacter,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string>? containerLabels = null)
    {
        var selected = selectedFields.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var columns = Fields.Where(x => selected.Contains(x)).ToList();
        if (selected.Contains("BG Wiki")) columns.Add("BG Wiki");
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', columns.Select(Escape)));
        foreach (var (character, items) in byCharacter)
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string Value(string field) => field switch
            {
                "Character" => character.DisplayName,
                "Container" => item.Occurrences.FirstOrDefault() is { } occurrence
                    ? containerLabels?.GetValueOrDefault(occurrence.ContainerFile) ?? occurrence.ContainerFile : "",
                "Name" => item.Metadata.Name,
                "Count" => item.Count.ToString(),
                "Attributes" => item.Metadata.Attributes,
                "Description" => item.Metadata.Description,
                "Type/slot" => item.Metadata.Type,
                "Races" => item.Metadata.Races,
                "Level" => item.Metadata.Level,
                "Jobs" => item.Metadata.Jobs,
                "Remarks" => item.Metadata.Remarks,
                "BG Wiki" => BuildBgWikiUrl(item.Metadata.Name),
                _ => ""
            };
            sb.AppendLine(string.Join(',', columns.Select(field => Escape(Value(field)))));
        }
        await File.WriteAllTextAsync(destination, sb.ToString(), new UTF8Encoding(true), cancellationToken);
    }

    private static string Escape(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
