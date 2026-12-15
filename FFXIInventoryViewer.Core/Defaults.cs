namespace FFXIInventoryViewer.Core;

public static class Defaults
{
    public static IReadOnlyList<InventoryContainer> Containers { get; } =
    [
        new("is.dat", "Inventory"), new("bs.dat", "Mog Safe"), new("b2.dat", "Mog Safe 2"),
        new("cl.dat", "Storage"), new("mb.dat", "Mog Locker"), new("sb.dat", "Mog Satchel"),
        new("sk.dat", "Mog Sack"), new("ca.dat", "Mog Case"), new("wr.dat", "Mog Wardrobe"),
        .. Enumerable.Range(2, 7).Select(i => new InventoryContainer($"wr_{i}.dat", $"Mog Wardrobe {i}"))
    ];
}
