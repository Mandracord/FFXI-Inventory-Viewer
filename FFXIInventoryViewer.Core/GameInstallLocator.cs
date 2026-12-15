using Microsoft.Win32;

namespace FFXIInventoryViewer.Core;

public static class GameInstallLocator
{
    public static string? FindFromRegistry(GameRegion region)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var regions = new[] { region }.Concat(Enum.GetValues<GameRegion>().Where(candidate => candidate != region));
        foreach (var candidateRegion in regions)
        {
            var subkey = candidateRegion switch
            {
                GameRegion.Japan => @"SOFTWARE\PlayOnline\InstallFolder",
                GameRegion.UnitedStates => @"SOFTWARE\PlayOnlineUS\InstallFolder",
                GameRegion.Europe => @"SOFTWARE\PlayOnlineEU\InstallFolder",
                _ => null
            };
            if (subkey is null) continue;

            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var key = baseKey.OpenSubKey(subkey);
                    var path = key?.GetValue("0001") as string ?? key?.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(path)
                        && Directory.Exists(Path.Combine(path, "USER"))
                        && Directory.Exists(Path.Combine(path, "ROM"))) return path;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
            }
        }
        return null;
    }

    public static IReadOnlyList<CharacterInfo> FindCharacters(string gamePath, AppConfiguration config)
    {
        var userPath = Path.Combine(gamePath, "USER");
        if (!Directory.Exists(userPath)) return [];
        return Directory.EnumerateDirectories(userPath)
            .Select(path => Path.GetFileName(path))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => new CharacterInfo(id!, config.GetCharacterName(id!) is { Length: > 0 } name
                ? name : id!))
            .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}
