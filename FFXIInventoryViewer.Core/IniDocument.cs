using System.Text;

namespace FFXIInventoryViewer.Core;

/// <summary>Small INI reader/writer that retains comments and unknown keys verbatim.</summary>
public sealed class IniDocument
{
    private readonly List<Line> _lines = [];
    private sealed record Line(string Raw, string? Section = null, string? Key = null, string? Value = null);
    public static IniDocument Load(string path)
    {
        var doc = new IniDocument();
        if (!File.Exists(path)) return doc;
        string? section = null;
        foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
        {
            var trimmed = raw.Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']')) { section = trimmed[1..^1].Trim(); doc._lines.Add(new(raw, section)); continue; }
            var eq = raw.IndexOf('=');
            if (eq > 0 && !trimmed.StartsWith(';') && !trimmed.StartsWith('#'))
                doc._lines.Add(new(raw, section, raw[..eq].Trim(), raw[(eq + 1)..].Trim()));
            else doc._lines.Add(new(raw));
        }
        return doc;
    }
    public string? Get(string section, string key) => _lines.LastOrDefault(x => x.Key?.Equals(key, StringComparison.OrdinalIgnoreCase) == true && x.Section?.Equals(section, StringComparison.OrdinalIgnoreCase) == true)?.Value;
    public IReadOnlyDictionary<string, string> GetSection(string section) => _lines
        .Where(x => x.Key is not null && x.Section?.Equals(section, StringComparison.OrdinalIgnoreCase) == true)
        .GroupBy(x => x.Key!, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.Last().Value ?? "", StringComparer.OrdinalIgnoreCase);
    public void Set(string section, string key, string value)
    {
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var line = _lines[i];
            if (line.Key?.Equals(key, StringComparison.OrdinalIgnoreCase) == true && line.Section?.Equals(section, StringComparison.OrdinalIgnoreCase) == true)
            { _lines[i] = new($"{key}={value}", section, key, value); return; }
        }
        var header = _lines.FindLastIndex(x => x.Section?.Equals(section, StringComparison.OrdinalIgnoreCase) == true && x.Key is null && x.Raw.Trim().StartsWith('['));
        if (header < 0) { if (_lines.Count > 0 && _lines[^1].Raw.Length != 0) _lines.Add(new("")); _lines.Add(new($"[{section}]", section)); header = _lines.Count - 1; }
        var next = _lines.FindIndex(header + 1, x => x.Raw.Trim().StartsWith('[') && x.Raw.Trim().EndsWith(']'));
        _lines.Insert(next < 0 ? _lines.Count : next, new($"{key}={value}", section, key, value));
    }
    public void Save(string path) => File.WriteAllLines(path, _lines.Select(x => x.Raw), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
}
