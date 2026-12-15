namespace FFXIInventoryViewer.Core;

public sealed record DatLocation(string RelativePath, ushort RangeBase, DatItemFamily Family)
{
    public long OffsetFor(ushort itemId, int recordSize) => checked((long)(itemId - RangeBase) * recordSize);
}

public enum DatItemFamily { General, Usable, Puppet, Armor, Weapon }
public enum DatRecordLayout { Legacy0C00, Current1400 }
public sealed record DecodedItemRecord(byte[] Bytes, DatItemFamily Family, DatRecordLayout Layout);

public static class DatCatalog
{
    private sealed record Range(ushort First, ushort Last, ushort Base, DatItemFamily Family, string[] Paths);
    private static readonly Range[] Ranges =
    [
        new(0x0001,0x0FFF,0x0000,DatItemFamily.General,[@"0\4.DAT",@"118\106.DAT",@"178\40.DAT",@"176\101.DAT"]),
        new(0x1000,0x1FFF,0x1000,DatItemFamily.Usable,[ @"0\5.DAT",@"118\107.DAT",@"178\41.DAT",@"176\102.DAT"]),
        new(0x2000,0x21FF,0x2000,DatItemFamily.Puppet,[ @"0\8.DAT",@"118\110.DAT",@"178\44.DAT",@"176\115.DAT"]),
        new(0x2200,0x27FF,0x2200,DatItemFamily.General,[ @"301\114.DAT",@"301\115.DAT",@"301\117.DAT",@"301\116.DAT"]),
        new(0x2800,0x3FFF,0x2800,DatItemFamily.Armor,[ @"0\7.DAT",@"118\109.DAT",@"178\43.DAT",@"176\104.DAT"]),
        new(0x4000,0x59FF,0x4000,DatItemFamily.Weapon,[ @"0\6.DAT",@"118\108.DAT",@"178\42.DAT",@"176\103.DAT"]),
        new(0x5A00,0x6FFF,0x5A00,DatItemFamily.Armor,[ @"286\72.DAT",@"286\73.DAT",@"286\75.DAT",@"286\74.DAT"])
    ];

    public static DatLocation? Resolve(ushort itemId, ItemLanguage language)
    {
        var index = (int)language - 1;
        var range = Ranges.FirstOrDefault(r => itemId >= r.First && itemId <= r.Last);
        return range is null || index is < 0 or > 3 ? null : new($"ROM\\{range.Paths[index]}", range.Base, range.Family);
    }
}

public sealed class DatRecordReader(string gamePath)
{
    public static byte RotateRightFive(byte value) => (byte)((value >> 5) | (value << 3));

    public DecodedItemRecord ReadDecodedRecord(ushort itemId, ItemLanguage language)
    {
        var location = DatCatalog.Resolve(itemId, language) ?? throw new InvalidDataException($"No DAT mapping for item {itemId:X4}.");
        var path = Path.Combine(gamePath, location.RelativePath);
        using var stream = File.OpenRead(path);
        foreach (var (size, layout) in new[] { (0x1400, DatRecordLayout.Current1400), (0xC00, DatRecordLayout.Legacy0C00) })
        {
            var offset = location.OffsetFor(itemId, size);
            if (offset + size > stream.Length) continue;
            stream.Position = offset;
            var encoded = new byte[size];
            stream.ReadExactly(encoded);
            for (var i = 0; i < encoded.Length; i++) encoded[i] = RotateRightFive(encoded[i]);
            if (BitConverter.ToUInt32(encoded, 0) == itemId)
                return new(encoded, location.Family, layout);
        }
        throw new InvalidDataException($"No complete item record with matching ID {itemId:X4} was found in {path}.");
    }
}
