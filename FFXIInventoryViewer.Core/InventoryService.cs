namespace FFXIInventoryViewer.Core;

public sealed class InventoryService(string gamePath)
{
    private readonly InventoryReader _reader = new();
    private readonly Dictionary<(ItemLanguage Language, ushort Id), ItemMetadata> _metadata = [];
    private readonly DatRecordReader _dat = new(gamePath);
    public event Action<int, int>? ProgressChanged;

    public InventoryReadResult Read(string characterId, InventoryContainer container)
    {
        var path = Path.Combine(gamePath, "USER", characterId, container.FileName);
        return _reader.Read(path, characterId, container.FileName);
    }

    public ItemMetadata GetMetadata(ushort itemId, ItemLanguage language)
    {
        if (_metadata.TryGetValue((language, itemId), out var cached)) return cached;
        // The spec does not define the type-specific field offsets that precede the string table.
        // Read and validate the actual localized record now; decoding is delegated to the parser boundary.
        try
        {
            var record = _dat.ReadDecodedRecord(itemId, language);
            return _metadata[(language, itemId)] = ItemRecordDecoder.Decode(itemId, record, language);
        }
        catch (IOException) { return _metadata[(language, itemId)] = ItemMetadata.Unavailable(itemId); }
        catch (UnauthorizedAccessException) { return _metadata[(language, itemId)] = ItemMetadata.Unavailable(itemId); }
        catch (InvalidDataException) { return _metadata[(language, itemId)] = ItemMetadata.Unavailable(itemId); }
    }

    public IReadOnlyList<InventoryItem> Aggregate(IEnumerable<InventoryOccurrence> occurrences, ItemLanguage language)
        => occurrences.GroupBy(x => x.ItemId).Select(g => new InventoryItem(GetMetadata(g.Key, language), g.ToArray()))
            .OrderBy(x => x.Metadata.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    public IReadOnlyList<InventoryOccurrence> Search(SearchRequest request, IEnumerable<InventoryOccurrence> source, ItemLanguage language)
    {
        var candidates = source.Where(x => request.CharacterIds.Contains(x.CharacterId) && request.ContainerFiles.Contains(x.ContainerFile)).ToArray();
        var matches = new List<InventoryOccurrence>();
        var ids = candidates.Select(x => x.ItemId).Distinct().ToArray();
        for (var i = 0; i < ids.Length; i++)
        {
            ProgressChanged?.Invoke(i + 1, ids.Length);
            var item = GetMetadata(ids[i], language);
            if (Matches(item, request.Query)) matches.AddRange(candidates.Where(x => x.ItemId == ids[i]));
        }
        return matches;
    }

    private static bool Matches(ItemMetadata item, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var haystack = string.Join('\n', item.Name, item.Attributes, item.Description, item.Type, item.Races, item.Level, item.Jobs, item.Remarks);
        return terms.All(term => haystack.Contains(term, StringComparison.CurrentCultureIgnoreCase));
    }
}
