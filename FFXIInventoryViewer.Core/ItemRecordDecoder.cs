using System.Buffers.Binary;
using System.Text;

namespace FFXIInventoryViewer.Core;

/// <summary>Decodes item text rows and the common fields used by the inventory browser.</summary>
public static class ItemRecordDecoder
{
    static ItemRecordDecoder() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private const int ImageOffset = 0x280;
    private static readonly string[] SlotNames = ["Main", "Sub", "Ranged", "Ammo", "Head", "Body", "Hands", "Legs", "Feet", "Neck", "Waist", "Left ear", "Right ear", "Left ring", "Right ring", "Back"];
    private static readonly string[] JobNames = ["", "WAR", "MNK", "WHM", "BLM", "RDM", "THF", "PLD", "DRK", "BST", "BRD", "RNG", "SAM", "NIN", "DRG", "SMN", "BLU", "COR", "PUP", "DNC", "SCH", "GEO", "RUN", "MON"];
    private static readonly string[] RaceNames = ["", "Hume male", "Hume female", "Elvaan male", "Elvaan female", "Tarutaru male", "Tarutaru female", "Mithra", "Galka"];
    private static readonly string[] SkillNames = ["", "Hand-to-Hand", "Dagger", "Sword", "Great Sword", "Axe", "Great Axe", "Scythe", "Polearm", "Katana", "Great Katana", "Club", "Staff", "Weapon 12", "Weapon 11", "Weapon 10", "Weapon 9", "Weapon 8", "Weapon 7", "Weapon 6", "Weapon 5", "Weapon 4", "Automaton Melee", "Automaton Archery", "Automaton Magic", "Archery", "Marksmanship", "Throwing", "Guard", "Evasion", "Shield", "Parrying", "Divine Magic", "Healing Magic", "Enhancing Magic", "Enfeebling Magic", "Elemental Magic", "Dark Magic", "Summoning Magic", "Ninjutsu", "Singing", "Stringed Instrument", "Wind Instrument", "Blue Magic", "Geomancy", "Handbell", "Magic 2", "Magic 1", "Fishing", "Woodworking", "Smithing", "Goldsmithing", "Clothcraft", "Leatherworking", "Bonecraft", "Alchemy", "Cooking", "Synergy", "Synthesis 6", "Synthesis 5", "Synthesis 4", "Synthesis 3", "Synthesis 2", "Synthesis 1"];
    private static readonly IReadOnlyDictionary<byte, char> LatinSubstitutions = BuildLatinSubstitutions();

    public static ItemMetadata Decode(ushort itemId, DecodedItemRecord record, ItemLanguage language)
    {
        var decodedRecord = record.Bytes.AsSpan();
        if (decodedRecord.Length is not (0xC00 or 0x1400)) throw new InvalidDataException("Invalid item DAT record length.");
        var headerId = U32(decodedRecord, 0);
        if (headerId != itemId) throw new InvalidDataException($"DAT header ID {headerId:X4} did not match requested item {itemId:X4}.");

        var textOffset = TextOffset(record.Family, record.Layout, language);
        var cells = ReadItemRow(decodedRecord, textOffset, ImageOffset, language);
        var nameIndex = 0;
        var descriptionIndex = language switch
        {
            ItemLanguage.Japanese => 1,
            ItemLanguage.English => 4,
            ItemLanguage.French => 5,
            ItemLanguage.German => 8,
            _ => 1
        };
        var name = CellString(cells, nameIndex);
        var description = CellString(cells, descriptionIndex);
        var headerFlags = decodedRecord[4];
        var itemFlags = decodedRecord[5];
        var headerSize = record.Layout == DatRecordLayout.Current1400 ? 16 : 14;
        var attributes = new List<string>();
        if ((itemFlags & 0x80) != 0) attributes.Add("Rare");
        if ((itemFlags & 0x40) != 0) attributes.Add("Ex");
        if ((headerFlags & 0x20) != 0) attributes.Add("Inscribable");
        if ((itemFlags & 0x08) != 0) attributes.Add("Equipment");
        var stack = U16(decodedRecord, record.Layout == DatRecordLayout.Current1400 ? 8 : 6);
        if (stack > 1) attributes.Add($"Stack: {stack}");

        var level = "";
        var jobs = "";
        var races = "";
        var type = FamilyName(record.Family);
        var remarks = "";
        var spec = headerSize;
        if (record.Family is DatItemFamily.Weapon or DatItemFamily.Armor)
        {
            var levelValue = U16(decodedRecord, spec);
            if (levelValue > 0 && levelValue < 256) level = levelValue.ToString();
            var slots = U16(decodedRecord, spec + 2);
            var slotText = FormatMask(slots, SlotNames);
            if (slotText != "All") type += " - " + slotText;
            var raceMask = U16(decodedRecord, spec + 4);
            races = FormatMask(raceMask, RaceNames);
            var jobsOffset = spec + (record.Layout == DatRecordLayout.Current1400 ? 8 : 6);
            var jobMask = U32(decodedRecord, jobsOffset);
            jobs = FormatMask(jobMask, JobNames);
            if (record.Family == DatItemFamily.Weapon)
            {
                var damageOffset = record.Layout switch
                {
                    DatRecordLayout.Legacy0C00 when language is ItemLanguage.French or ItemLanguage.German => spec + 10,
                    DatRecordLayout.Legacy0C00 => spec + 14,
                    _ => spec + 16
                };
                var damage = U16(decodedRecord, damageOffset);
                var delay = U16(decodedRecord, damageOffset + 2);
                if (damage > 0) attributes.Add($"DMG: {damage}");
                if (delay > 0) attributes.Add($"Delay: {delay}");
                var skillOffset = record.Layout switch
                {
                    DatRecordLayout.Legacy0C00 when language is ItemLanguage.French or ItemLanguage.German => spec + 16,
                    DatRecordLayout.Legacy0C00 => spec + 20,
                    _ => spec + 22
                };
                var skill = decodedRecord[skillOffset];
                if (skill > 0 && skill < SkillNames.Length) type += $" ({SkillNames[skill]})";
                var chargesOffset = record.Layout switch
                {
                    DatRecordLayout.Legacy0C00 when language is ItemLanguage.French or ItemLanguage.German => spec + 22,
                    DatRecordLayout.Legacy0C00 => spec + 26,
                    _ => spec + 28
                };
                var charges = decodedRecord[chargesOffset];
                if (charges > 0) remarks = $"Charges: {charges}";
            }
            else
            {
                var chargesOffset = record.Layout switch
                {
                    DatRecordLayout.Legacy0C00 when language is ItemLanguage.French or ItemLanguage.German => spec + 12,
                    DatRecordLayout.Legacy0C00 => spec + 14,
                    _ => spec + 16
                };
                var charges = decodedRecord[chargesOffset];
                if (charges > 0) remarks = $"Charges: {charges}";
            }
        }
        else if (record.Family == DatItemFamily.Puppet)
        {
            var slots = U32(decodedRecord, spec);
            var puppetSlots = new List<string>();
            if ((slots & 1) != 0) puppetSlots.Add("Head");
            if ((slots & 2) != 0) puppetSlots.Add("Body");
            if ((slots & 4) != 0) puppetSlots.Add("Attachment");
            if (puppetSlots.Count > 0) type += " - " + string.Join("/", puppetSlots);
        }

        if ((itemFlags & 1) != 0 && !attributes.Contains("Linkshell")) attributes.Add("Linkshell");
        if ((itemFlags & 2) != 0 && !attributes.Contains("Usable")) attributes.Add("Usable");
        var icon = DecodeIcon(decodedRecord);
        return new ItemMetadata(itemId,
            string.IsNullOrWhiteSpace(name) ? $"Item {itemId:X4}" : name,
            string.Join(", ", attributes), description, type, races, level, jobs, remarks, icon);
    }

    private static byte[]? DecodeIcon(ReadOnlySpan<byte> record)
    {
        // Item DATs store a length and packed FFXI image at 0x280/0x284. The packed
        // image header is 57 bytes, followed by a BGRA palette and bottom-up 8-bit pixels.
        const int lengthOffset = 0x280;
        const int imageStart = 0x284;
        if (record.Length < imageStart) return null;
        var imageLength = I32(record, lengthOffset);
        if (imageLength <= 0 || imageStart + (long)imageLength > record.Length) return null;
        var image = record.Slice(imageStart, imageLength);

        // Locate the packed FFXI bitmap header (1-byte type, group/name, then version/size).
        const int imageHeaderSize = 57;
        for (var header = 0; header + imageHeaderSize + 1024 + 1024 <= image.Length; header++)
        {
            if (image[header] is not (0x91 or 0xB1)) continue;
            var width = I32(image, header + 21);
            var height = I32(image, header + 25);
            var mipmaps = U16(image, header + 29);
            var bitCount = U16(image, header + 31);
            if (width != 32 || height != 32 || mipmaps != 1 || bitCount != 8) continue;

            var paletteStart = header + imageHeaderSize;
            var pixelsStart = paletteStart + 1024;
            var rgba = new byte[32 * 32 * 4];
            for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                var sourceY = 31 - y;
                var paletteIndex = image[pixelsStart + sourceY * 32 + x];
                var palette = paletteStart + paletteIndex * 4;
                var target = (y * 32 + x) * 4;
                // FFXI palette entries are A8R8G8B8 (little endian: B, G, R, A).
                rgba[target] = image[palette + 2];
                rgba[target + 1] = image[palette + 1];
                rgba[target + 2] = image[palette];
                rgba[target + 3] = image[palette + 3];
            }
            return rgba;
        }
        return null;
    }

    private static int TextOffset(DatItemFamily family, DatRecordLayout layout, ItemLanguage language)
    {
        if (layout == DatRecordLayout.Current1400)
            return family switch { DatItemFamily.Weapon => 60, DatItemFamily.Armor => 48, _ => 28 };
        var oldFrenchGerman = language is ItemLanguage.French or ItemLanguage.German;
        return family switch
        {
            DatItemFamily.Weapon => oldFrenchGerman ? 48 : 56,
            DatItemFamily.Armor => oldFrenchGerman ? 40 : 44,
            DatItemFamily.Usable => oldFrenchGerman ? 24 : 28,
            _ => 24
        };
    }

    private static List<RowCell> ReadItemRow(ReadOnlySpan<byte> record, int tableStart, int textEnd, ItemLanguage language)
    {
        if (tableStart < 0 || tableStart + 4 > textEnd) throw new InvalidDataException("Item text row starts outside the record.");
        var count = I32(record, tableStart);
        if (count is < 1 or > 16 || tableStart + 4L + count * 8 > textEnd)
            throw new InvalidDataException("Item text row cell count is invalid.");
        var dataStart = tableStart + 4 + count * 8;
        var enc = Encoding.GetEncoding(language == ItemLanguage.Japanese ? 932 : 1252);
        var cells = new List<RowCell>(count);
        for (var i = 0; i < count; i++)
        {
            var entry = tableStart + 4 + i * 8;
            var offset = I32(record, entry);
            var type = I32(record, entry + 4);
            var target = (long)tableStart + offset;
            if (type is not (0 or 1) || offset < 4 + count * 8 || target < dataStart || target + (type == 1 ? 4 : 28) > textEnd)
                throw new InvalidDataException("Item text row cell points outside its data area.");
            if (type == 1)
            {
                cells.Add(new(null, I32(record, (int)target)));
                continue;
            }
            if (I32(record, (int)target) != 1) throw new InvalidDataException("Item text cell has an invalid string marker.");
            for (var z = 0; z < 6; z++)
                if (I32(record, (int)target + 4 + z * 4) != 0) throw new InvalidDataException("Item text cell has an invalid string header.");
            var start = (int)target + 28;
            var end = start;
            while (end < textEnd && record[end] != 0) end++;
            if (end == textEnd) throw new InvalidDataException("Item text string has no terminator.");
            cells.Add(new(DecodeGameText(record[start..end], language, enc), null));
        }
        return cells;
    }

    private static string DecodeGameText(ReadOnlySpan<byte> bytes, ItemLanguage language, Encoding encoding)
    {
        var text = new StringBuilder(bytes.Length);
        if (language == ItemLanguage.Japanese)
        {
            text.Append(encoding.GetString(bytes));
        }
        else
        {
            var shiftJis = Encoding.GetEncoding(932);
            for (var i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] == 0x85 && i + 1 < bytes.Length && LatinSubstitutions.TryGetValue(bytes[i + 1], out var mapped))
                {
                    text.Append(mapped);
                    i++;
                }
                else if (IsUndefinedWindows1252Byte(bytes[i]) && i + 1 < bytes.Length && IsShiftJisTrail(bytes[i + 1]))
                {
                    // Some English DAT names contain Shift-JIS symbols (for example 81 F4 = ♪).
                    // Windows-1252 treats the lead byte as undefined and the trail as Latin text.
                    text.Append(shiftJis.GetString(bytes.Slice(i, 2)));
                    i++;
                }
                else text.Append(encoding.GetString(bytes.Slice(i, 1)));
            }
        }
        return new string(text.ToString().Where(c => !char.IsControl(c) || c is '\r' or '\n' or '\t').ToArray()).Trim();
    }

    private static bool IsUndefinedWindows1252Byte(byte value) => value is 0x81 or 0x8D or 0x8F or 0x90 or 0x9D;
    private static bool IsShiftJisTrail(byte value) => value is >= 0x40 and <= 0xFC && value != 0x7F;

    private static IReadOnlyDictionary<byte, char> BuildLatinSubstitutions()
    {
        var map = new Dictionary<byte, char>
        {
            [0x40]='€',[0x42]='‚',[0x44]='„',[0x45]='…',[0x46]='†',[0x47]='‡',[0x49]='‰',[0x4A]='Š',[0x4B]='‹',[0x4C]='Œ',[0x4E]='Ž',
            [0x51]='‘',[0x52]='’',[0x53]='“',[0x54]='”',[0x55]='•',[0x56]='-',[0x57]='-',[0x59]='™',[0x5A]='š',[0x5B]='›',[0x5C]='œ',[0x5E]='ž',[0x5F]='Ÿ',
            [0x61]='¡',[0x62]='¢',[0x63]='£',[0x64]='¤',[0x65]='¥',[0x66]='¦',[0x67]='§',[0x68]='¨',[0x69]='©',[0x6A]='ª',[0x6B]='«',[0x6C]='¬',[0x6E]='®',[0x6F]='¯',
            [0x70]='°',[0x71]='±',[0x72]='²',[0x73]='³',[0x74]='´',[0x75]='µ',[0x76]='¶',[0x77]='.',[0x78]='¸',[0x79]='¹',[0x7A]='º',[0x7B]='»',[0x7C]='¼',[0x7D]='½',[0x7E]='¾',[0x7F]='¿',
            [0x80]='¿',[0x97]='×',[0x9F]='À',[0xB6]='×',[0xB7]='Ø',[0xBE]='ß'
        };
        AddRange(0x81, 0xC1, 22); AddRange(0x99, 0xD9, 5);
        AddRange(0xA0, 0xC1, 22); AddRange(0xB8, 0xD9, 6);
        AddRange(0xBF, 0xE0, 23); AddRange(0xD8, 0xF9, 7);
        return map;

        void AddRange(byte startCode, int startCharacter, int count)
        {
            for (var i = 0; i < count; i++) map[(byte)(startCode + i)] = (char)(startCharacter + i);
        }
    }
    private sealed record RowCell(string? Text, int? Number);
    private static string CellString(IReadOnlyList<RowCell> cells, int index) => index >= 0 && index < cells.Count ? cells[index].Text ?? "" : "";
    private static ushort U16(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
    private static uint U32(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
    private static int I32(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, 4));
    private static string FamilyName(DatItemFamily family) => family switch
    {
        DatItemFamily.Usable => "Usable item", DatItemFamily.Puppet => "Puppet item",
        DatItemFamily.Armor => "Armor", DatItemFamily.Weapon => "Weapon", _ => "Item"
    };
    private static string FormatMask(uint mask, IReadOnlyList<string> labels)
    {
        var selected = Enumerable.Range(0, labels.Count).Where(i => (mask & (1u << i)) != 0 && labels[i].Length > 0).Select(i => labels[i]).ToArray();
        return selected.Length == 0 ? "All" : string.Join(", ", selected);
    }

    public static IReadOnlyList<string> ReadStringTable(ReadOnlySpan<byte> record, int tableStart, ItemLanguage language)
    {
        if (tableStart < 0 || tableStart + 4 > record.Length) throw new InvalidDataException("String table starts outside the DAT record.");
        var count = BitConverter.ToUInt32(record.Slice(tableStart, 4));
        if (count is 0 or > 8) throw new InvalidDataException("String table entry count is invalid.");
        var directoryEnd = checked(tableStart + 4 + (int)count * 4);
        if (directoryEnd > record.Length) throw new InvalidDataException("String table directory is truncated.");
        var enc = language == ItemLanguage.Japanese ? Encoding.GetEncoding(932) : Encoding.UTF8;
        var values = new List<string>((int)count);
        for (var i = 0; i < count; i++)
        {
            var relative = BitConverter.ToUInt32(record.Slice(tableStart + 4 + (int)i * 4, 4));
            var startLong = (long)tableStart + relative + 4;
            if (startLong < directoryEnd || startLong >= record.Length) throw new InvalidDataException("String table entry points outside its record.");
            var start = (int)startLong;
            var end = start;
            while (end < record.Length && record[end] != 0) end++;
            if (end == record.Length) throw new InvalidDataException("String table string is missing its terminator.");
            values.Add(enc.GetString(record[start..end]));
        }
        return values;
    }
}
