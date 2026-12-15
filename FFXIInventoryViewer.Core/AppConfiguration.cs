namespace FFXIInventoryViewer.Core;

public sealed class AppConfiguration
{
    private readonly IniDocument _ini;
    public string FilePath { get; }
    public string FfxiPath { get => _ini.Get("Config", "FFXiPath") ?? ""; set => _ini.Set("Config", "FFXiPath", value); }
    public string AuctionServer { get => _ini.Get("Config", "AuctionServer") ?? ""; set => _ini.Set("Config", "AuctionServer", value); }
    public int Width { get => Int("Width", 1920); set => Put("Width", value); }
    public int Height { get => Int("Height", 1080); set => Put("Height", value); }
    public int SelectedChar { get => Int("SelectedChar", 0); set => Put("SelectedChar", value); }
    public int SelectedTab { get => Int("SelectedTab", 0); set => Put("SelectedTab", value); }
    public GameRegion Region { get => EnumValue("Region", GameRegion.UnitedStates); set => Put("Region", (int)value); }
    public ItemLanguage Language { get => EnumValue("Language", ItemLanguage.English); set => Put("Language", (int)value); }
    public bool CompactList { get => Bool("CompactList", true); set => Put("CompactList", value); }
    public bool LightMode { get => Bool("LightMode", false); set => Put("LightMode", value); }
    public AppTheme Theme
    {
        get
        {
            if (Enum.TryParse<AppTheme>(_ini.Get("Config", "Theme"), true, out var theme)) return theme;
            return _ini.Get("Config", "LightMode") is null ? AppTheme.System : LightMode ? AppTheme.Light : AppTheme.Dark;
        }
        set => Put("Theme", value);
    }
    private int Int(string key, int fallback) => int.TryParse(_ini.Get("Config", key), out var value) ? value : fallback;
    private bool Bool(string key, bool fallback) => bool.TryParse(_ini.Get("Config", key), out var value) ? value : fallback;
    private T EnumValue<T>(string key, T fallback) where T : struct, Enum => Enum.TryParse<T>(_ini.Get("Config", key), out var value) ? value : fallback;
    private void Put(string key, object value) => _ini.Set("Config", key, value.ToString()!.ToLowerInvariant());
    private AppConfiguration(string path, IniDocument ini) { FilePath = path; _ini = ini; }
    public static AppConfiguration Load(string path) => new(path, IniDocument.Load(path));
    public IReadOnlyList<InventoryContainer> GetContainers()
    {
        var names = Defaults.Containers.ToDictionary(x => x.FileName, x => x.Label, StringComparer.OrdinalIgnoreCase);
        // Defaults are always present; user-defined entries can replace/add labels.
        foreach (var known in names.Keys.ToArray())
        {
            var value = _ini.Get("Inventory", known);
            if (value is not null) names[known] = value;
        }
        foreach (var (file, label) in _ini.GetSection("Inventory")) names[file] = label;
        return names.Select(p => new InventoryContainer(p.Key, p.Value)).ToArray();
    }
    public string? GetCharacterName(string id) => _ini.Get("Characters", id);
    public void SetCharacterName(string id, string name) => _ini.Set("Characters", id, name);
    public int? GetColumnWidth(string name) => int.TryParse(_ini.Get("Columns", name), out var value) ? value : null;
    public void SetColumnWidth(string name, int width) => _ini.Set("Columns", name, width.ToString());
    public bool GetExportField(string name, bool fallback = true) => bool.TryParse(_ini.Get("Export", name), out var value) ? value : fallback;
    public void Save() => _ini.Save(FilePath);
}
