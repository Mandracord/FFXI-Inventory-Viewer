using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Windowing;
using FFXIInventoryViewer.Core;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FFXIInventoryViewer.App;

public sealed partial class MainWindow : Window
{
    private sealed record ContainerNavigationItem(string FileName, string DisplayName, string ItemCount);

    private readonly AppConfiguration _config;
    private readonly AuctionHouseClient _auctionHouse;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
    private CancellationTokenSource? _priceLoadCts;
    private Task? _priceLoadTask;
    private string? _priceLoadScope;
    private bool _priceLoadPending;
    private Dictionary<ushort, List<TextBlock>> _visiblePriceCells = [];
    private string? _gamePath;
    private InventoryService? _inventory;
    private IReadOnlyList<CharacterInfo> _characters = [];
    private IReadOnlyList<CharacterInfo> _visibleCharacters = [];
    private IReadOnlyList<InventoryContainer> _containers = [];
    private string? _containerCountCharacterId;
    private bool _updatingContainerList;
    private IReadOnlyList<InventoryOccurrence> _activeOccurrences = [];
    private IReadOnlyList<InventoryItem> _activeItems = [];
    private IReadOnlyList<InventoryItem> _searchItems = [];
    private readonly Dictionary<string, IReadOnlyList<InventoryOccurrence>> _characterOccurrences = [];
    private bool _initializing = true;
    private bool _japanese;
    private static readonly IReadOnlyDictionary<string, string> JapaneseUi = new Dictionary<string, string>
    {
        ["Auction House server"] = "競売サーバー", ["Select a server"] = "サーバーを選択", ["Apply"] = "適用", ["AH PRICE"] = "競売価格",
        ["Single"] = "単品", ["Stack"] = "スタック", ["Loading"] = "読み込み中", ["Set an AH server in Settings"] = "設定で競売サーバーを指定してください", ["Price unavailable"] = "価格を取得できません",
        ["Open Vana Portal AH"] = "Vana Portal の競売を開く", ["Open on Vana Portal AH"] = "Vana Portal の競売を開く",
        ["Inventory browser"] = "インベントリブラウザー", ["CHARACTERS"] = "キャラクター", ["Find a character"] = "キャラクターを検索",
        ["Inventory"] = "インベントリ", ["Select a character to browse their items"] = "キャラクターを選択してアイテムを表示",
        ["Export CSV"] = "CSV にエクスポート", ["Search all containers"] = "すべての保管場所を検索",
        ["Settings"] = "設定", ["App language"] = "アプリの言語", ["English"] = "英語", ["Japanese"] = "日本語", ["Theme"] = "テーマ",
        ["System"] = "システム", ["Light"] = "ライト", ["Dark"] = "ダーク",
        ["Rename character"] = "キャラクター名を変更", ["Character name"] = "キャラクター名", ["Save"] = "保存", ["Cancel"] = "キャンセル",
        ["Rename selected character"] = "選択中のキャラクター名を変更",
        ["Compact rows"] = "コンパクト表示", ["ITEM"] = "アイテム", ["TYPE / SLOT"] = "種類 / スロット", ["COUNT"] = "個数", ["SLOT"] = "場所", ["No items in this inventory"] = "アイテムがありません",
        ["Try another container or clear your search."] = "別の保管場所を選ぶか、検索を消してください。", ["ITEM DETAILS"] = "アイテム詳細",
        ["Select an item"] = "アイテムを選択", ["Item information appears here"] = "アイテム情報をここに表示します",
        ["Races"] = "種族", ["Jobs"] = "ジョブ", ["ATTRIBUTES"] = "性能", ["DESCRIPTION"] = "説明",
        ["Select an item to read its description."] = "アイテムを選択すると説明が表示されます。", ["REMARKS"] = "備考",
        ["Open BG Wiki"] = "BG Wiki を開く", ["Ready"] = "準備完了", ["0 items"] = "0 個のアイテム",
        ["Connect your FFXI installation"] = "FFXI のインストール先を指定", ["Your game files are only read, never modified."] = "ゲームファイルは読み取りのみで、変更しません。",
        ["Open item on BG Wiki"] = "BG Wiki でアイテムを開く", ["This inventory is empty"] = "この保管場所は空です",
        ["No matching items"] = "一致するアイテムがありません", ["Choose another container or refresh this inventory."] = "別の保管場所を選ぶか、インベントリを更新してください。",
        ["Try a different search or clear the search field."] = "別の語句で検索するか、検索欄を消してください。",
        ["Mog Safe"] = "モグ金庫", ["Mog Safe 2"] = "モグ金庫 2", ["Storage"] = "収納", ["Mog Locker"] = "モグロッカー",
        ["Mog Satchel"] = "モグサッチェル", ["Mog Sack"] = "モグサック", ["Mog Case"] = "モグケース",
        ["Mog Wardrobe"] = "モグワードローブ", ["Mog Wardrobe 2"] = "モグワードローブ 2", ["Mog Wardrobe 3"] = "モグワードローブ 3",
        ["Mog Wardrobe 4"] = "モグワードローブ 4", ["Mog Wardrobe 5"] = "モグワードローブ 5", ["Mog Wardrobe 6"] = "モグワードローブ 6",
        ["Mog Wardrobe 7"] = "モグワードローブ 7", ["Mog Wardrobe 8"] = "モグワードローブ 8",
        ["Weapon"] = "武器", ["Armor"] = "防具", ["Usable item"] = "消耗品", ["Puppet item"] = "オートマトン用品", ["Item"] = "アイテム",
        ["Main"] = "メイン", ["Sub"] = "サブ", ["Ranged"] = "遠隔", ["Ammo"] = "矢弾", ["Head"] = "頭", ["Body"] = "胴",
        ["Hands"] = "両手", ["Legs"] = "両脚", ["Feet"] = "両足", ["Neck"] = "首", ["Waist"] = "腰", ["Left ear"] = "左耳",
        ["Right ear"] = "右耳", ["Left ring"] = "左指", ["Right ring"] = "右指", ["Back"] = "背",
        ["Hume male"] = "ヒューム男性", ["Hume female"] = "ヒューム女性", ["Elvaan male"] = "エルヴァーン男性",
        ["Elvaan female"] = "エルヴァーン女性", ["Tarutaru male"] = "タルタル男性", ["Tarutaru female"] = "タルタル女性",
        ["Mithra"] = "ミスラ", ["Galka"] = "ガルカ", ["Rare"] = "レア", ["Ex"] = "EX", ["Inscribable"] = "銘入れ可能",
        ["Equipment"] = "装備品", ["Linkshell"] = "リンクシェル", ["Usable"] = "使用可能", ["All"] = "すべて", ["Could not detect a Final Fantasy XI installation from the PlayOnline registry."] = "PlayOnline レジストリから FINAL FANTASY XI のインストール先を検出できませんでした。", ["FFXI installation not detected"] = "FFXI のインストール先が見つかりません", ["Check that PlayOnline and FFXI are installed, then restart FFXI Inventory Viewer."] = "PlayOnline と FFXI がインストールされていることを確認し、FFXI Inventory Viewer を再起動してください。", ["This folder must contain both USER and ROM directories."] = "このフォルダーには USER と ROM の両方が必要です。", ["No characters found"] = "キャラクターが見つかりません", ["No character folders were found in this installation's USER directory."] = "このインストール先の USER フォルダーにキャラクターがありません。"
    };

    public MainWindow()
    {
        InitializeComponent();
        InventoryTableBorder.SizeChanged += (_, _) => UpdateInventoryColumnPositions();
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(this));
        Activated += MainWindow_Activated;
        _config = AppConfiguration.Load(GetConfigPath());
        _auctionHouse = new AuctionHouseClient(Path.Combine(Path.GetDirectoryName(_config.FilePath)!, "auction-prices.json"));
        AuctionServerBox.SelectedIndex = -1;
        for (var index = 0; index < AuctionServerBox.Items.Count; index++)
        {
            if (AuctionServerBox.Items[index] is ComboBoxItem serverItem
                && string.Equals(serverItem.Tag?.ToString(), _config.AuctionServer, StringComparison.OrdinalIgnoreCase))
            {
                AuctionServerBox.SelectedIndex = index;
                break;
            }
        }
        LanguageBox.SelectedIndex = _config.Language == ItemLanguage.Japanese ? 1 : 0;
        _japanese = _config.Language == ItemLanguage.Japanese;
        CompactToggle.IsOn = _config.CompactList;
        ThemeBox.SelectedIndex = (int)_config.Theme;
        ApplyTheme(_config.Theme);
        ApplyLocalization();
        _gamePath = ValidGamePath(_config.FfxiPath) ? _config.FfxiPath : GameInstallLocator.FindFromRegistry(_config.Region);
        if (_gamePath is not null) LoadGame(_gamePath);
        else
        {
            SetupPanel.Visibility = Visibility.Visible;
            InventorySurface.Visibility = Visibility.Collapsed;
            SetupMessage.Text = Ui("Check that PlayOnline and FFXI are installed, then restart FFXI Inventory Viewer.");
        }
        _initializing = false;
    }

    private static string GetConfigPath()
    {
        var configDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Mandracord",
            "FFXI Inventory Viewer");
        Directory.CreateDirectory(configDirectory);

        var configPath = Path.Combine(configDirectory, "config.ini");
        var legacyPath = Path.Combine(AppContext.BaseDirectory, "config.ini");
        if (!File.Exists(configPath) && File.Exists(legacyPath))
            File.Copy(legacyPath, configPath);

        return configPath;
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated) return;
        Activated -= MainWindow_Activated;

        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(this));
        var appWindow = AppWindow.GetFromWindowId(windowId);
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath)) appWindow?.SetIcon(iconPath);
        var workArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary)?.WorkArea;
        var areaWidth = workArea?.Width ?? 1920;
        var areaHeight = workArea?.Height ?? 1080;
        var width = Math.Min(areaWidth, Math.Max(1600, (int)Math.Round(areaWidth * 0.8)));
        var height = Math.Min(areaHeight, Math.Max(1000, (int)Math.Round(areaHeight * 0.6)));
        appWindow?.Resize(new Windows.Graphics.SizeInt32(width, height));
    }

    private static bool ValidGamePath(string path) => !string.IsNullOrWhiteSpace(path)
        && Directory.Exists(Path.Combine(path, "USER")) && Directory.Exists(Path.Combine(path, "ROM"));

    private void LoadGame(string path)
    {
        if (!Directory.Exists(Path.Combine(path, "USER")) || !Directory.Exists(Path.Combine(path, "ROM")))
        { SetStatus("This folder must contain both USER and ROM directories.", InfoBarSeverity.Error); return; }
        _gamePath = path;
        _config.FfxiPath = path;
        _inventory = new InventoryService(path);
        _containers = _config.GetContainers();
        _characters = GameInstallLocator.FindCharacters(path, _config);
        _visibleCharacters = _characters;
        CharacterList.ItemsSource = _visibleCharacters;
        SetupPanel.Visibility = _characters.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        InventorySurface.Visibility = _characters.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_characters.Count == 0)
            SetupMessage.Text = Ui("No character folders were found in this installation's USER directory.");
        else
            SetupMessage.Text = Ui("Check that PlayOnline and FFXI are installed, then restart FFXI Inventory Viewer.");
        ContainerCountText.Text = _containers.Count.ToString();
        ContainerList.ItemsSource = _containers.Select(container =>
            new ContainerNavigationItem(container.FileName, Ui(container.Label), "0")).ToArray();
        _containerCountCharacterId = null;
        if (_containers.Count > 0) ContainerList.SelectedIndex = Math.Clamp(_config.SelectedTab, 0, _containers.Count - 1);
        if (_characters.Count > 0)
        {
            var selected = Math.Clamp(_config.SelectedChar, 0, _characters.Count - 1);
            CharacterList.SelectedIndex = selected;
            _config.SelectedChar = selected;
        }
        _config.Save();
        PageSubtitle.Text = _characters.Count == 0 ? Ui("No characters found") : _japanese ? $"キャラクター {_characters.Count} 人, 保管場所 {_containers.Count} 件" : $"{_characters.Count} characters, {_containers.Count} containers";
    }

    private void LoadSelectedInventory()
    {
        if (_inventory is null || CharacterList.SelectedItem is not CharacterInfo character || ContainerList.SelectedItem is not ContainerNavigationItem selectedContainer) return;
        var container = _containers.FirstOrDefault(x => x.FileName == selectedContainer.FileName);
        if (container is null) return;
        PageTitle.Text = Ui(container.Label);
        if (_containerCountCharacterId != character.Id)
        {
            _characterOccurrences.Clear();
            foreach (var item in _containers)
                _characterOccurrences[item.FileName] = _inventory.Read(character.Id, item).Occurrences;
            var selectedIndex = ContainerList.SelectedIndex;
            var counts = _containers.Select(item => new ContainerNavigationItem(item.FileName, Ui(item.Label),
                _characterOccurrences[item.FileName].Count.ToString())).ToArray();
            _containerCountCharacterId = character.Id;
            _updatingContainerList = true;
            ContainerList.ItemsSource = counts;
            ContainerList.SelectedIndex = selectedIndex;
            _updatingContainerList = false;
        }
        var occurrences = _characterOccurrences.GetValueOrDefault(container.FileName, []);
        var result = new InventoryReadResult(occurrences);
        _activeOccurrences = result.Occurrences;
        _activeItems = _inventory.Aggregate(_activeOccurrences, _config.Language);
        _searchItems = _inventory.Aggregate(_characterOccurrences.Values.SelectMany(x => x), _config.Language);
        PageSubtitle.Text = $"{character.DisplayName}, {Ui(container.Label)}";
        FilterActiveItems(InventorySearchBox.Text);
        if (result.Error is not null) SetStatus(result.Error, InfoBarSeverity.Error);
        _config.SelectedChar = _characters.ToList().FindIndex(c => c.Id == character.Id);
        _config.SelectedTab = ContainerList.SelectedIndex;
        _config.Save();
    }

    private void FilterActiveItems(string query)
    {
        ItemList.Items.Clear();
        var displayItems = string.IsNullOrWhiteSpace(query) ? _activeItems : _searchItems;
        var priceCells = displayItems.ToDictionary(item => item.Metadata.ItemId, _ => new List<TextBlock>());
        _visiblePriceCells = priceCells;
        var server = _config.AuctionServer.Trim();
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var filtered = displayItems.Where(item =>
        {
            var m = item.Metadata;
            var text = string.Join('\n', m.ItemId.ToString("X4"), m.Name, m.Attributes, m.Description, m.Type, m.Races, m.Level, m.Jobs, m.Remarks);
            return terms.All(term => text.Contains(term, StringComparison.CurrentCultureIgnoreCase));
        }).ToArray();

        var rows = filtered.SelectMany(item => item.Occurrences
            .GroupBy(occurrence => occurrence.ContainerFile)
            .Select(group => (Item: item, ContainerFile: group.Key, Occurrences: group.ToArray())))
            .OrderBy(row => row.Item.Metadata.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(row => _containers.ToList().FindIndex(container => container.FileName == row.ContainerFile))
            .ToArray();
        foreach (var resultRow in rows)
        {
            var item = resultRow.Item;
            var m = item.Metadata;
            var row = new Grid { Padding = _config.CompactList ? new Thickness(16, 5, 16, 5) : new Thickness(16, 10, 16, 10) };
            var icon = new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(9),
                Background = (Brush)Application.Current.Resources["ControlFillColorSecondaryBrush"],
                Child = CreateItemIcon(m)
            };
            var namePanel = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 11 };
            namePanel.Children.Add(icon);
            var nameText = new TextBlock
            {
                Text = m.Name, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameText, 1); namePanel.Children.Add(nameText);
            row.Children.Add(namePanel);
            var containerLabel = _containers.FirstOrDefault(container => container.FileName == resultRow.ContainerFile)?.Label ?? resultRow.ContainerFile;
            var containerCell = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            containerCell.Children.Add(new TextBlock { Text = Ui(containerLabel), FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(containerCell);
            var containerQuantity = GetItemQuantity(m, resultRow.Occurrences);
            var quantityCell = MakeCell(containerQuantity?.ToString("N0", System.Globalization.CultureInfo.CurrentCulture) ?? "-", HorizontalAlignment.Right);
            row.Children.Add(quantityCell);
            AuctionPrice? cachedPrice = null;
            var hasCachedPrice = server.Length > 0 && _auctionHouse.TryGetCachedPrice(server, m.ItemId, out cachedPrice);
            var priceCell = new TextBlock
            {
                Text = server.Length == 0 ? "-" : hasCachedPrice
                    ? cachedPrice is null ? "-" : $"{Ui("Single")} {FormatGil(cachedPrice.SingleMedianPrice)} gil\n{Ui("Stack")} {FormatGil(cachedPrice.StackMedianPrice)} gil"
                    : Ui("Loading"), FontSize = 11, TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left
            };
            if (hasCachedPrice)
                ToolTipService.SetToolTip(priceCell, cachedPrice?.UpdatedAt is { } cachedUpdatedAt
                    ? $"Updated {cachedUpdatedAt.ToLocalTime():g}" : cachedPrice is null ? Ui("Price unavailable") : "");
            row.Children.Add(priceCell);
            if (!priceCells.TryGetValue(m.ItemId, out var itemPriceCells)) priceCells[m.ItemId] = itemPriceCells = [];
            itemPriceCells.Add(priceCell);

            var listItem = new ListViewItem
            {
                Content = row,
                Tag = item,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 1, 0, 1)
            };
            ToolTipService.SetToolTip(listItem, m.Description);
            var menu = new MenuFlyout();
            var wikiAction = new MenuFlyoutItem
            {
                Text = Ui("Open item on BG Wiki"),
                Icon = new ImageIcon { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/bgwiki.png")) }
            };
            wikiAction.Click += (_, _) => BgWiki.OpenItem(m.Name);
            menu.Items.Add(wikiAction);
            var auctionAction = new MenuFlyoutItem
            {
                Text = Ui("Open on Vana Portal AH"),
                IsEnabled = !string.IsNullOrWhiteSpace(_config.AuctionServer),
                Icon = new ImageIcon { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/vanaportal-16x16.png")) }
            };
            auctionAction.Click += (_, _) => OpenAuctionHouse(m.ItemId);
            menu.Items.Add(auctionAction);
            listItem.ContextFlyout = menu;
            listItem.SizeChanged += (_, _) => UpdateInventoryColumnPositions();
            ItemList.Items.Add(listItem);
        }
        ItemList.SelectedIndex = -1;
        UpdateItemDetails(null);
        var totalFound = rows.Sum(row => row.Occurrences.Length);
        if (string.IsNullOrWhiteSpace(query))
        {
            SearchTotalText.Visibility = Visibility.Collapsed;
            RecordCountText.Text = $"{filtered.Length:N0} items";
        }
        else
        {
            SearchTotalText.Text = filtered.Length == 1
                ? $"Total {filtered[0].Metadata.Name} found: {totalFound:N0}"
                : $"Total items matching ‘{query}’ found: {totalFound:N0}";
            SearchTotalText.Visibility = Visibility.Visible;
            RecordCountText.Text = $"{rows.Length:N0} container rows";
        }
        InventoryEmptyState.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ItemList.Visibility = rows.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        EmptyTitle.Text = Ui(displayItems.Count == 0 ? "This inventory is empty" : "No matching items");
        EmptyMessage.Text = Ui(displayItems.Count == 0 ? "Choose another container or refresh this inventory." : "Try a different search or clear the search field.");

        if (server.Length == 0)
        {
            _priceLoadCts?.Cancel();
            _priceLoadCts = null;
            _priceLoadTask = null;
            _priceLoadScope = null;
            _priceLoadPending = false;
            InventoryValueText.Text = "-";
            InventoryValueStatusText.Text = Ui("Select an AH server in Settings");
            foreach (var cell in priceCells.Values.SelectMany(cells => cells))
                ToolTipService.SetToolTip(cell, Ui("Set an AH server in Settings"));
        }
        else if (_searchItems.Count > 0)
        {
            InventoryValueStatusText.Text = $"Updating value for {_searchItems.Count:N0} item types";
            var characterId = (CharacterList.SelectedItem as CharacterInfo)?.Id ?? "";
            var scope = $"{server.ToUpperInvariant()}|{characterId}|{_config.Language}";
            if (!string.Equals(scope, _priceLoadScope, StringComparison.Ordinal))
            {
                _priceLoadCts?.Cancel();
                _priceLoadPending = false;
                _priceLoadTask = null;
                _priceLoadScope = scope;
            }
            if (!_priceLoadPending && _priceLoadTask is null)
            {
                _priceLoadCts?.Dispose();
                _priceLoadCts = new CancellationTokenSource();
                var token = _priceLoadCts.Token;
                var itemsToValue = _searchItems;
                _priceLoadPending = true;
                _dispatcherQueue.TryEnqueue(() =>
                {
                    if (token.IsCancellationRequested || scope != _priceLoadScope) return;
                    _priceLoadPending = false;
                    _priceLoadTask = Task.Run(() => LoadAuctionPricesAsync(server, characterId, itemsToValue, scope, token));
                });
            }
        }
        else
        {
            InventoryValueText.Text = "0 gil";
            InventoryValueStatusText.Text = Ui("No items to value");
        }
    }

    private static TextBlock MakeCell(string value, HorizontalAlignment alignment) => new()
    {
        Text = value, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = alignment
    };

    private void UpdateInventoryColumnPositions()
    {
        var width = InventoryColumnHeader.ActualWidth;
        if (width <= 0) return;
        var contentWidth = Math.Max(0, width - 32);
        Position(ItemHeader, 16, contentWidth * 0.25);
        Position(ContainerHeader, 16 + contentWidth * 0.25, contentWidth * 0.25);
        Position(QuantityHeader, 16 + contentWidth * 0.50, contentWidth * 0.25);
        Position(PriceHeader, 16 + contentWidth * 0.75, contentWidth * 0.25);

        foreach (var listItem in ItemList.Items.OfType<ListViewItem>())
        {
            if (listItem.Content is not Grid row || row.Children.Count < 4) continue;
            row.Width = listItem.ActualWidth;
            contentWidth = Math.Max(0, row.Width - 32);
            if (row.Children[0] is FrameworkElement itemCell) Position(itemCell, 16, contentWidth * 0.25);
            if (row.Children[1] is FrameworkElement containerCell) Position(containerCell, 16 + contentWidth * 0.25, contentWidth * 0.25);
            if (row.Children[2] is FrameworkElement quantityCell) Position(quantityCell, 16 + contentWidth * 0.50, contentWidth * 0.25);
            if (row.Children[3] is FrameworkElement priceCell) Position(priceCell, 16 + contentWidth * 0.75, contentWidth * 0.25);
        }
    }

    private static void Position(FrameworkElement element, double left, double width)
    {
        element.HorizontalAlignment = HorizontalAlignment.Left;
        element.Width = width;
        element.Margin = new Thickness(left, element.Margin.Top, 0, element.Margin.Bottom);
    }

    private static string FamilyGlyph(string type) => type.StartsWith("Weapon", StringComparison.OrdinalIgnoreCase) ? "W"
        : type.StartsWith("Armor", StringComparison.OrdinalIgnoreCase) ? "A"
        : type.StartsWith("Usable", StringComparison.OrdinalIgnoreCase) ? "U"
        : type.StartsWith("Puppet", StringComparison.OrdinalIgnoreCase) ? "P" : "I";

    private static UIElement CreateItemIcon(ItemMetadata metadata, double size = 32)
    {
        if (metadata.IconRgba is { Length: 4096 } rgba)
        {
            var bitmap = new Microsoft.UI.Xaml.Media.Imaging.WriteableBitmap(32, 32);
            using var stream = System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsStream(bitmap.PixelBuffer);
            var bgra = new byte[rgba.Length];
            for (var i = 0; i < rgba.Length; i += 4)
            {
                var alpha = rgba[i + 3];
                bgra[i] = (byte)(rgba[i + 2] * alpha / 255);
                bgra[i + 1] = (byte)(rgba[i + 1] * alpha / 255);
                bgra[i + 2] = (byte)(rgba[i] * alpha / 255);
                bgra[i + 3] = alpha;
            }
            stream.Write(bgra, 0, bgra.Length);
            bitmap.Invalidate();
            return new Image { Source = bitmap, Width = size, Height = size, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform };
        }

        return new TextBlock
        {
            Text = FamilyGlyph(metadata.Type), FontSize = size >= 48 ? 20 : 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"],
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
    }

    private void UpdateItemDetails(InventoryItem? item)
    {
        var m = item?.Metadata;
        DetailIconHost.Visibility = m is null ? Visibility.Collapsed : Visibility.Visible;
        DetailIconHost.Child = m is null ? null : CreateItemIcon(m, 48);
        DetailName.Text = m?.Name ?? Ui("Select an item");
        DetailType.Text = m is null ? Ui("Item information appears here") : $"{UiMetadata(m.Type)}, Item ID {m.ItemId}";
        DetailLevel.Text = string.IsNullOrWhiteSpace(m?.Level) ? "-" : m.Level;
        DetailRaces.Text = string.IsNullOrWhiteSpace(m?.Races) ? "-" : UiMetadata(m.Races);
        DetailJobs.Text = string.IsNullOrWhiteSpace(m?.Jobs) ? "-" : m.Jobs;
        DetailAttributes.Text = string.IsNullOrWhiteSpace(m?.Attributes) ? "-" : UiMetadata(m.Attributes);
        DetailDescription.Text = string.IsNullOrWhiteSpace(m?.Description) ? Ui("No description is available for this item.") : m.Description;
        DetailRemarks.Text = m?.Remarks ?? "";
        RemarksSection.Visibility = string.IsNullOrWhiteSpace(m?.Remarks) ? Visibility.Collapsed : Visibility.Visible;
        WikiButton.IsEnabled = m is not null;
        AuctionHouseButton.IsEnabled = m is not null && !string.IsNullOrWhiteSpace(_config.AuctionServer);
    }

    private async Task LoadAuctionPricesAsync(string server, string characterId,
        IReadOnlyList<InventoryItem> valuationItems, string priceLoadScope, CancellationToken cancellationToken)
    {
        var itemById = valuationItems.ToDictionary(item => item.Metadata.ItemId);
        var estimates = new System.Collections.Concurrent.ConcurrentDictionary<ushort, decimal>();
        try
        {
            await Parallel.ForEachAsync(itemById,
                new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
                async (entry, token) =>
                {
                    AuctionPrice? price;
                    try
                    {
                        price = await _auctionHouse.GetPriceAsync(server, entry.Key, token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
                    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or IOException)
                    {
                        price = null;
                    }

                    var value = price is null
                        ? "-"
                        : $"{Ui("Single")} {FormatGil(price.SingleMedianPrice)} gil\n{Ui("Stack")} {FormatGil(price.StackMedianPrice)} gil";
                    var tooltip = price?.UpdatedAt is { } updatedAt
                        ? $"Updated {updatedAt.ToLocalTime():g}"
                        : price is null ? Ui("Price unavailable") : "";
                    var item = itemById[entry.Key];
                    if (price is not null)
                    {
                        var stackSize = GetStackSize(item.Metadata);
                        var occurrenceValues = item.Occurrences.Select(occurrence =>
                        {
                            if (stackSize <= 1) return price.SingleMedianPrice is { } singlePrice ? (decimal?)singlePrice : null;
                            var quantity = (int)occurrence.QuantityOrFlags;
                            if (quantity <= 0 || quantity > stackSize) return null;
                            if (quantity == stackSize && price.StackMedianPrice is { } stackPrice) return (decimal?)stackPrice;
                            return price.SingleMedianPrice is { } unitPrice ? (decimal?)(unitPrice * quantity) : null;
                        }).ToArray();
                        if (occurrenceValues.All(value => value.HasValue))
                        {
                            var itemValue = occurrenceValues.Sum(value => value!.Value);
                            estimates[entry.Key] = itemValue;
                        }
                    }
                    _dispatcherQueue.TryEnqueue(() =>
                    {
                        if (priceLoadScope != _priceLoadScope || cancellationToken.IsCancellationRequested) return;
                        if (_visiblePriceCells.TryGetValue(entry.Key, out var cells))
                        {
                            foreach (var cell in cells)
                            {
                                cell.Text = value;
                                ToolTipService.SetToolTip(cell, tooltip);
                            }
                        }
                    });
                });
            if (!cancellationToken.IsCancellationRequested)
            {
                var total = estimates.Values.Sum();
                _dispatcherQueue.TryEnqueue(() =>
                {
                    if (cancellationToken.IsCancellationRequested || priceLoadScope != _priceLoadScope) return;
                    InventoryValueText.Text = $"{total.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)} gil";
                    InventoryValueStatusText.Text = $"{estimates.Count:N0} of {valuationItems.Count:N0} item types valued";
                });
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private static int GetStackSize(ItemMetadata metadata)
    {
        foreach (var attribute in metadata.Attributes.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (attribute.StartsWith("Stack:", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(attribute.AsSpan("Stack:".Length).Trim(), out var size) && size > 1)
                return size;
        return 1;
    }

    private static int? GetItemQuantity(ItemMetadata metadata, IEnumerable<InventoryOccurrence> occurrences)
    {
        var stackSize = GetStackSize(metadata);
        var slotQuantities = occurrences.Select(occurrence =>
        {
            if (stackSize <= 1) return (int?)1;
            var quantity = (int)occurrence.QuantityOrFlags;
            return quantity > 0 && quantity <= stackSize ? quantity : null;
        }).ToArray();
        return slotQuantities.All(quantity => quantity.HasValue)
            ? slotQuantities.Sum(quantity => quantity!.Value)
            : null;
    }

    private static string FormatGil(long? amount)
        => amount?.ToString("N0", System.Globalization.CultureInfo.CurrentCulture) ?? "-";

    private void Character_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _containerCountCharacterId = null;
        LoadSelectedInventory();
    }
    private void Container_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingContainerList) LoadSelectedInventory();
    }
    private void Item_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateItemDetails((ItemList.SelectedItem as ListViewItem)?.Tag as InventoryItem);
    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        _priceLoadCts?.Cancel();
        _priceLoadTask = null;
        _priceLoadScope = null;
        _containerCountCharacterId = null;
        LoadSelectedInventory();
    }

    private void InventorySearch_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        => FilterActiveItems(sender.Text);

    private void CharacterSearch_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        var selectedId = (CharacterList.SelectedItem as CharacterInfo)?.Id;
        var query = sender.Text.Trim();
        _visibleCharacters = string.IsNullOrEmpty(query) ? _characters : _characters
            .Where(c => c.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || c.Id.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        CharacterList.ItemsSource = _visibleCharacters;
        if (selectedId is not null)
            CharacterList.SelectedItem = _visibleCharacters.FirstOrDefault(c => c.Id == selectedId);
    }

    private void Language_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || LanguageBox.SelectedItem is not ComboBoxItem item || !Enum.TryParse<ItemLanguage>(item.Tag?.ToString(), out var language)) return;
        _config.Language = language;
        _japanese = language == ItemLanguage.Japanese;
        _config.Save();
        ApplyLocalization();
        if (_gamePath is not null) { LoadGame(_gamePath); LoadSelectedInventory(); }
    }
    private void Compact_Toggled(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _config.CompactList = CompactToggle.IsOn; _config.Save(); FilterActiveItems(InventorySearchBox.Text);
    }

    private void Theme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || ThemeBox.SelectedItem is not ComboBoxItem item || !Enum.TryParse<AppTheme>(item.Tag?.ToString(), out var theme)) return;
        _config.Theme = theme;
        _config.Save();
        ApplyTheme(theme);
    }

    private void AuctionServer_Apply_Click(object sender, RoutedEventArgs e)
    {
        var server = (AuctionServerBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
        _config.AuctionServer = server;
        _config.Save();
        FilterActiveItems(InventorySearchBox.Text);
    }

    private void ApplyTheme(AppTheme theme)
    {
        if (Content is FrameworkElement root) root.RequestedTheme = theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        ApplyTitleBarTheme(theme);
    }

    private void ApplyTitleBarTheme(AppTheme theme)
    {
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(this));
        var titleBar = AppWindow.GetFromWindowId(windowId)?.TitleBar;
        if (titleBar is null) return;

        Windows.UI.Color? background = theme switch
        {
            AppTheme.Dark => Windows.UI.Color.FromArgb(255, 32, 32, 32),
            AppTheme.Light => Windows.UI.Color.FromArgb(255, 243, 243, 243),
            _ => null
        };
        Windows.UI.Color? foreground = theme switch
        {
            AppTheme.Dark => Windows.UI.Color.FromArgb(255, 255, 255, 255),
            AppTheme.Light => Windows.UI.Color.FromArgb(255, 26, 26, 26),
            _ => null
        };
        Windows.UI.Color? hoverBackground = theme switch
        {
            AppTheme.Dark => Windows.UI.Color.FromArgb(255, 64, 64, 64),
            AppTheme.Light => Windows.UI.Color.FromArgb(255, 229, 229, 229),
            _ => null
        };
        Windows.UI.Color? pressedBackground = theme switch
        {
            AppTheme.Dark => Windows.UI.Color.FromArgb(255, 80, 80, 80),
            AppTheme.Light => Windows.UI.Color.FromArgb(255, 210, 210, 210),
            _ => null
        };

        titleBar.BackgroundColor = background;
        titleBar.ForegroundColor = foreground;
        titleBar.ButtonBackgroundColor = background;
        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonHoverBackgroundColor = hoverBackground;
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonPressedBackgroundColor = pressedBackground;
        titleBar.ButtonPressedForegroundColor = foreground;
        titleBar.InactiveBackgroundColor = background;
        titleBar.InactiveForegroundColor = foreground;
        titleBar.ButtonInactiveBackgroundColor = background;
        titleBar.ButtonInactiveForegroundColor = foreground;
    }

    private string Ui(string english) => _japanese && JapaneseUi.TryGetValue(english, out var japanese) ? japanese : english;

    private void CharacterList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs e)
    {
        if (e.InRecycleQueue || e.Item is not CharacterInfo character) return;
        var menu = new MenuFlyout();
        var rename = new MenuFlyoutItem { Text = Ui("Rename character") };
        rename.Click += async (_, _) => await RenameCharacterAsync(character);
        menu.Items.Add(rename);
        e.ItemContainer.ContextFlyout = menu;
    }

    private async void RenameSelectedCharacter_Click(object sender, RoutedEventArgs e)
    {
        if (CharacterList.SelectedItem is CharacterInfo character)
            await RenameCharacterAsync(character);
        else
            SetStatus(_japanese ? "先にキャラクターを選択してください。" : "Select a character first.", InfoBarSeverity.Warning);
    }

    private async Task RenameCharacterAsync(CharacterInfo character)
    {
        var nameBox = new TextBox { Text = character.DisplayName, PlaceholderText = Ui("Character name") };
        var dialog = new ContentDialog
        {
            Title = Ui("Rename character"),
            Content = nameBox,
            PrimaryButtonText = Ui("Save"),
            CloseButtonText = Ui("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = ((FrameworkElement)Content).XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(nameBox.Text)) return;

        var selectedId = (CharacterList.SelectedItem as CharacterInfo)?.Id ?? character.Id;
        _config.SetCharacterName(character.Id, nameBox.Text.Trim());
        var updated = GameInstallLocator.FindCharacters(_gamePath!, _config);
        _config.SelectedChar = Math.Max(0, updated.ToList().FindIndex(c => c.Id == selectedId));
        _config.Save();
        if (_gamePath is not null) LoadGame(_gamePath);
    }

    private string UiMetadata(string value)
    {
        if (!_japanese) return value;
        foreach (var (english, japanese) in JapaneseUi.OrderByDescending(pair => pair.Key.Length))
            value = value.Replace(english, japanese, StringComparison.Ordinal);
        return value;
    }

    private void ApplyLocalization()
    {
        if (Content is not FrameworkElement root) return;
        SettingsButtonText.Text = Ui("Settings");
        SettingsTitle.Text = Ui("Settings");
        AuctionServerLabel.Text = Ui("Auction House server");
        AuctionServerBox.PlaceholderText = Ui("Select a server");
        AuctionServerApplyButton.Content = Ui("Apply");
        LanguageLabel.Text = Ui("App language");
        ThemeLabel.Text = Ui("Theme");
        CompactToggle.Header = Ui("Compact rows");
        foreach (ComboBoxItem language in LanguageBox.Items)
            if (language.Tag is string englishLabel) language.Content = Ui(englishLabel);
        foreach (ComboBoxItem theme in ThemeBox.Items)
            if (theme.Tag is string englishLabel) theme.Content = Ui(englishLabel);
        var reverse = JapaneseUi.GroupBy(pair => pair.Value).ToDictionary(group => group.Key, group => group.First().Key);
        Visit(root);

        void Visit(DependencyObject node)
        {
            if (node is TextBlock text)
            {
                if (_japanese && JapaneseUi.TryGetValue(text.Text, out var japanese)) text.Text = japanese;
                else if (!_japanese && reverse.TryGetValue(text.Text, out var english)) text.Text = english;
            }
            else if (node is AutoSuggestBox search)
            {
                if (_japanese && JapaneseUi.TryGetValue(search.PlaceholderText, out var japanese)) search.PlaceholderText = japanese;
                else if (!_japanese && reverse.TryGetValue(search.PlaceholderText, out var english)) search.PlaceholderText = english;
            }
            else if (node is ToggleSwitch toggle && toggle.Header is string header)
            {
                if (_japanese && JapaneseUi.TryGetValue(header, out var japanese)) toggle.Header = japanese;
                else if (!_japanese && reverse.TryGetValue(header, out var english)) toggle.Header = english;
            }
            else if (node is ComboBoxItem combo && combo.Content is string content)
            {
                if (_japanese && JapaneseUi.TryGetValue(content, out var japanese)) combo.Content = japanese;
                else if (!_japanese && reverse.TryGetValue(content, out var english)) combo.Content = english;
            }
            for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node); index++)
                Visit(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, index));
        }
    }

    private void SetStatus(string message, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        if (severity == InfoBarSeverity.Informational)
        {
            StatusText.Text = "";
            StatusIcon.Visibility = Visibility.Collapsed;
            return;
        }
        StatusText.Text = Ui(message);
        StatusIcon.Visibility = Visibility.Visible;
        StatusIcon.Glyph = severity switch
        {
            InfoBarSeverity.Error => "\uE783",
            InfoBarSeverity.Warning => "\uE7BA",
            _ => "\uE946"
        };
    }

    private void OpenWiki_Click(object sender, RoutedEventArgs e)
    {
        if ((ItemList.SelectedItem as ListViewItem)?.Tag is InventoryItem item) BgWiki.OpenItem(item.Metadata.Name);
    }

    private void OpenAuctionHouse_Click(object sender, RoutedEventArgs e)
    {
        if ((ItemList.SelectedItem as ListViewItem)?.Tag is not InventoryItem item) return;
        OpenAuctionHouse(item.Metadata.ItemId);
    }

    private void OpenAuctionHouse(ushort itemId)
    {
        if (string.IsNullOrWhiteSpace(_config.AuctionServer)) return;
        var server = Uri.EscapeDataString(_config.AuctionServer);
        var url = $"https://vana-portal.com/auction-house/items/{itemId}?stack=0&server={server}";
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_inventory is null || CharacterList.SelectedItem is not CharacterInfo character) { SetStatus("Load a game folder and select a character first.", InfoBarSeverity.Warning); return; }
        var allContainers = new CheckBox { Content = Ui("All containers"), IsChecked = true };
        var allCharacters = new CheckBox { Content = Ui("All characters"), IsChecked = false };
        var selectedContainer = new CheckBox
        {
            Content = $"Selected container ({Ui(_containers.ElementAtOrDefault(ContainerList.SelectedIndex)?.Label ?? "")})",
            IsChecked = false
        };
        var selectionActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var selectAllButton = new Button { Content = Ui("Select all") };
        var selectedCharacterButton = new Button { Content = Ui("Selected character only") };
        selectionActions.Children.Add(selectAllButton);
        selectionActions.Children.Add(selectedCharacterButton);
        var characterChecks = _characters.Select(item => new CheckBox
        {
            Content = item.DisplayName,
            Tag = item.Id,
            IsChecked = item.Id == character.Id
        }).ToArray();
        var characterList = new StackPanel { Spacing = 3 };
        foreach (var check in characterChecks) characterList.Children.Add(check);
        var containerChecks = _containers.Select((item, index) => new CheckBox
        {
            Content = Ui(item.Label),
            Tag = item.FileName,
            IsChecked = selectedContainer.IsChecked == true ? index == ContainerList.SelectedIndex : true
        }).ToArray();
        var containerList = new StackPanel { Spacing = 3 };
        foreach (var check in containerChecks) containerList.Children.Add(check);
        allContainers.Checked += (_, _) => { foreach (var check in containerChecks) check.IsChecked = true; };
        allContainers.Unchecked += (_, _) => { foreach (var check in containerChecks) check.IsChecked = false; };
        allCharacters.Checked += (_, _) => { foreach (var check in characterChecks) check.IsChecked = true; };
        allCharacters.Unchecked += (_, _) => { foreach (var check in characterChecks) check.IsChecked = false; };
        selectAllButton.Click += (_, _) =>
        {
            allCharacters.IsChecked = true;
            allContainers.IsChecked = true;
        };
        selectedCharacterButton.Click += (_, _) =>
        {
            allCharacters.IsChecked = false;
            foreach (var check in characterChecks) check.IsChecked = (string?)check.Tag == character.Id;
            allContainers.IsChecked = true;
        };
        var characterColumn = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } }, RowSpacing = 8 };
        characterColumn.Children.Add(new TextBlock { Text = Ui("Characters"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var characterScroll = new ScrollViewer
        {
            MaxHeight = 340, MinWidth = 250, Content = characterList,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            ZoomMode = ZoomMode.Disabled
        };
        Grid.SetRow(characterScroll, 1);
        characterColumn.Children.Add(characterScroll);
        var containerColumn = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } }, RowSpacing = 8 };
        containerColumn.Children.Add(new TextBlock { Text = Ui("Containers"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var containerScroll = new ScrollViewer
        {
            MaxHeight = 340, MinWidth = 250, Content = containerList,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            ZoomMode = ZoomMode.Disabled
        };
        Grid.SetRow(containerScroll, 1);
        containerColumn.Children.Add(containerScroll);
        var choicesGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } }, ColumnSpacing = 28 };
        choicesGrid.Children.Add(characterColumn);
        Grid.SetColumn(containerColumn, 1);
        choicesGrid.Children.Add(containerColumn);
        var scopePanel = new StackPanel { Spacing = 12 };
        scopePanel.Children.Add(selectionActions);
        scopePanel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Children = { allCharacters, allContainers } });
        scopePanel.Children.Add(selectedContainer);
        scopePanel.Children.Add(new TextBlock
        {
            Text = Ui("Scroll each list to see more options."),
            FontSize = 12,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
        });
        scopePanel.Children.Add(choicesGrid);
        var dialog = new ContentDialog
        {
            Title = Ui("Export CSV"),
            Content = scopePanel,
            PrimaryButtonText = Ui("Continue"),
            CloseButtonText = Ui("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Content.XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var selectedCharacterIds = characterChecks.Where(check => check.IsChecked == true).Select(check => (string)check.Tag).ToHashSet(StringComparer.Ordinal);
        var selectedContainerFiles = selectedContainer.IsChecked == true
            ? new HashSet<string>(new[] { _containers[ContainerList.SelectedIndex].FileName }, StringComparer.OrdinalIgnoreCase)
            : containerChecks.Where(check => check.IsChecked == true).Select(check => (string)check.Tag).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (selectedCharacterIds.Count == 0 || selectedContainerFiles.Count == 0)
        {
            SetStatus("Select at least one character and one container to export.", InfoBarSeverity.Warning);
            return;
        }
        var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary, SuggestedFileName = "FFXI-Inventory-Viewer-inventory" };
        picker.FileTypeChoices.Add("CSV file", [".csv"]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
        var file = await picker.PickSaveFileAsync();
        if (file is null) return;
        try
        {
            var exportRows = new List<(CharacterInfo Character, IEnumerable<InventoryItem> Items)>();
            foreach (var exportCharacter in _characters.Where(item => selectedCharacterIds.Contains(item.Id)))
            {
                var occurrences = _containers.Where(container => selectedContainerFiles.Contains(container.FileName))
                    .SelectMany(container => _inventory.Read(exportCharacter.Id, container).Occurrences).ToArray();
                var perContainer = occurrences.GroupBy(occurrence => occurrence.ContainerFile)
                    .SelectMany(group => _inventory.Aggregate(group, _config.Language));
                exportRows.Add((exportCharacter, perContainer));
            }
            var containerLabels = _containers.ToDictionary(container => container.FileName, container => Ui(container.Label));
            await CsvExporter.ExportAsync(file.Path, CsvExporter.Fields.Where(f => _config.GetExportField(f)), exportRows,
                containerLabels: containerLabels);
            SetStatus($"Exported CSV to {file.Path}");
        }
        catch (Exception ex) { SetStatus($"Export failed: {ex.Message}", InfoBarSeverity.Error); }
    }
}
