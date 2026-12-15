using System.Buffers.Binary;

namespace FFXIInventoryViewer.Core;

public sealed class InventoryReader
{
    public const int HeaderOffset = 0x2B0;
    public const int PayloadLength = 0x288;
    public const int FirstSlotOffset = 0x08;
    public const int SlotStride = 8;
    public const int MaxSlots = 80;

    public InventoryReadResult Read(string filePath, string characterId, string containerFile)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            if (stream.Length < HeaderOffset + PayloadLength)
                return new([], $"Inventory file is truncated (expected at least {HeaderOffset + PayloadLength} bytes).");
            stream.Position = HeaderOffset;
            var payload = new byte[PayloadLength];
            stream.ReadExactly(payload);
            var records = new List<InventoryOccurrence>();
            for (var slot = 0; slot < MaxSlots; slot++)
            {
                var offset = FirstSlotOffset + slot * SlotStride;
                if (offset + SlotStride > payload.Length) break;
                var id = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(offset, 2));
                if (id is 0 or > 0x6FFF) continue;
                var quantityOrFlags = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(offset + 2, 2));
                records.Add(new(characterId, containerFile, slot, id, quantityOrFlags));
            }
            return new(records);
        }
        catch (FileNotFoundException) { return new([], $"Inventory file not found: {filePath}"); }
        catch (UnauthorizedAccessException) { return new([], $"Access denied reading inventory file: {filePath}"); }
        catch (IOException ex) { return new([], $"Could not read inventory file: {ex.Message}"); }
    }
}
