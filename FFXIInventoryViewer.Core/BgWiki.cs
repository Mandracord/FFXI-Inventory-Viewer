namespace FFXIInventoryViewer.Core;

public static class BgWiki
{
    public static string ItemUrl(string displayName) => CsvExporter.BuildBgWikiUrl(displayName);
    public static void OpenItem(string displayName)
    {
        var info = new System.Diagnostics.ProcessStartInfo(ItemUrl(displayName)) { UseShellExecute = true };
        System.Diagnostics.Process.Start(info);
    }
}
