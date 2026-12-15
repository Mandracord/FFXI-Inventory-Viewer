namespace FFXIInventoryViewer.Core;

public enum GameRegion { Japan = 1, UnitedStates = 2, Europe = 3 }
public enum ItemLanguage { Japanese = 1, English = 2, French = 3, German = 4 }
public enum AppTheme { System, Light, Dark }

public sealed record InventoryContainer(string FileName, string Label);
public sealed record CharacterInfo(string Id, string DisplayName);
public sealed record InventoryOccurrence(string CharacterId, string ContainerFile, int SlotIndex, ushort ItemId, ushort QuantityOrFlags);
public sealed record ItemMetadata(
    ushort ItemId, string Name = "", string Attributes = "", string Description = "", string Type = "",
    string Races = "", string Level = "", string Jobs = "", string Remarks = "", byte[]? IconRgba = null)
{
    public static ItemMetadata Unavailable(ushort id) => new(id, Name: $"Item {id:X4}");
}
public sealed record InventoryItem(ItemMetadata Metadata, IReadOnlyList<InventoryOccurrence> Occurrences)
{
    public int Count => Occurrences.Count;
}
public sealed record InventoryReadResult(IReadOnlyList<InventoryOccurrence> Occurrences, string? Error = null);
public sealed record SearchRequest(string Query, IReadOnlySet<string> CharacterIds, IReadOnlySet<string> ContainerFiles);
public sealed record SearchView(int Number, SearchRequest Request, IReadOnlyList<InventoryOccurrence> Occurrences);
