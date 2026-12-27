using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DL2ItemSpawner
{
    public sealed class QueueItem
    {
        public string ItemName { get; set; }
        public int Quantity { get; set; }
        public bool SendToStash { get; set; }

        public string Display
        {
            get { return string.Format("{0}x  {1}  [{2}]", Quantity, ItemName, SendToStash ? "Stash" : "Inventory"); }
        }
    }

    public sealed class CategoryRow
    {
        public string Name { get; set; }
        public int Count { get; set; }
        public string Glyph { get { return Name == ItemDatabase.CatAll ? "❖" : (Name == ItemDatabase.CatFavorites ? "★" : ItemMetadata.GetGlyphForCategory(Name)); } }
        public Brush AccentBrush { get { return Name == ItemDatabase.CatFavorites ? Theme.Accent : Theme.GetCategoryBrush(Name); } }
    }

    public sealed class MainWindow : Window
    {
        private readonly ItemDatabase _db;
        private readonly SpawnerEngine _engine;
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _armorSearchTimer;
        private readonly DispatcherTimer _watchdogTimer;
        private readonly ObservableCollection<QueueItem> _queue = new ObservableCollection<QueueItem>();

        private string _activeCategory = ItemDatabase.CatAll;
        private ItemRarity? _activeRarity;
        private string _sortMode = "Default";
        private ItemRarity? _armorRarity;
        private bool _sendToStash;
        private bool _isBusy;
        private bool _showingArmorTab;

        // Shared Header UI
        private Border _statusBadge;
        private TextBlock _statusDot;
        private TextBlock _statusText;
        private Button _btnAttach;
        private Button _btnAdmin;
        private Button _tabItemsBtn;
        private Button _tabArmorBtn;
        private Grid _itemsView;
        private Grid _armorView;

        // Items View UI
        private ListBox _categoryList;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private ComboBox _sortCombo;
        private TextBlock _resultsCountText;
        private ListBox _itemList;
        private readonly Dictionary<string, Button> _rarityChips = new Dictionary<string, Button>();

        private TextBox _selectedIdBox;
        private TextBlock _selectedMetaText;
        private TextBox _qtyBox;
        private Button _btnDestInv;
        private Button _btnDestStash;
        private Button _btnSpawn;
        private Button _btnFav;
        private Button _btnCopy;
        private Button _btnAddQueue;

        private ListBox _queueList;
        private Button _btnSpawnQueue;
        private Button _btnRemoveQueue;
        private Button _btnClearQueue;

        private TextBlock _lastAmountText;
        private TextBlock _lastDurabilityText;
        private TextBlock _lastPriceText;

        // Armor Sets View UI
        private TextBox _armorSearchBox;
        private TextBlock _armorSearchPlaceholder;
        private TextBlock _armorCountText;
        private ListBox _armorSetList;
        private TextBlock _selectedSetTitle;
        private TextBlock _selectedSetMeta;
        private ItemsControl _armorPiecesList;
        private Button _btnArmorDestInv;
        private Button _btnArmorDestStash;
        private Button _btnSpawnSet;
        private readonly Dictionary<string, Button> _armorRarityChips = new Dictionary<string, Button>();
        private ArmorSetGroup _selectedSet;

        // Footer
        private TextBlock _logStatusText;

        public MainWindow()
        {
            _db = new ItemDatabase();
            _engine = new SpawnerEngine();

            Title = "DL2 Item Spawner — v1.1.0";
            Width = 1220;
            Height = 760;
            MinWidth = 1020;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.BgWindow;
            Foreground = Theme.TextPrimary;
            FontFamily = new FontFamily("Segoe UI");

            ImageSource appIcon = LoadEmbeddedIcon();
            if (appIcon != null)
                Icon = appIcon;

            Resources.MergedDictionaries.Add(Theme.CreateResourceDictionary());
            BuildLayout(appIcon);

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            _searchTimer.Tick += (s, e) => { _searchTimer.Stop(); RefreshItemList(); };

            _armorSearchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            _armorSearchTimer.Tick += (s, e) => { _armorSearchTimer.Stop(); RefreshArmorSets(); };

            _watchdogTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            _watchdogTimer.Tick += OnWatchdogTick;
            _watchdogTimer.Start();

            RefreshCategories();
            RefreshItemList();
            RefreshArmorSets();
            UpdateRarityChipStyles();
            UpdateArmorRarityChipStyles();
            UpdateDestinationButtons();
            UpdateTabStyles();
            UpdateAttachUi(false, "Disconnected — Launch Dying Light 2 and click Attach");

            Closing += (s, e) => { _watchdogTimer.Stop(); _engine.Dispose(); };
            Loaded += async (s, e) =>
            {
                await Task.Delay(250);
                if (Process.GetProcessesByName(SpawnerEngine.ProcessName).Length > 0)
                    await TryAttachAsync();
            };
        }

        private static ImageSource LoadEmbeddedIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("DL2ItemSpawner.app.ico"))
                {
                    if (s == null) return null;
                    var dec = new IconBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    return dec.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
                }
            }
            catch
            {
                return null;
            }
        }

        private void BuildLayout(ImageSource appIcon)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });

            // ========== HEADER ==========
            var header = new Border
            {
                Background = Theme.BgPanel,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(18, 0, 18, 0)
            };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Logo + Title
            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 26, 0) };
            if (appIcon != null)
            {
                titleStack.Children.Add(new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(8),
                    ClipToBounds = true,
                    Margin = new Thickness(0, 0, 11, 0),
                    Child = new Image { Source = appIcon, Stretch = Stretch.UniformToFill }
                });
            }
            var titleTextStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleTextStack.Children.Add(new TextBlock
            {
                Text = "DL2 Item Spawner",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary
            });
            titleTextStack.Children.Add(new TextBlock
            {
                Text = string.Format("Portable v1.1 • {0:N0} items • {1} armor sets", _db.AllItems.Count, _db.ArmorSets.Count),
                FontSize = 10.5,
                Foreground = Theme.TextSecondary
            });
            titleStack.Children.Add(titleTextStack);
            Grid.SetColumn(titleStack, 0);
            headerGrid.Children.Add(titleStack);

            // Top Navigation Tabs
            var navPanel = new Border
            {
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(3),
                VerticalAlignment = VerticalAlignment.Center
            };
            var navStack = new StackPanel { Orientation = Orientation.Horizontal };
            _tabItemsBtn = new Button
            {
                Content = "Items",
                Style = (Style)Resources["SecondaryButton"],
                BorderThickness = new Thickness(0),
                Padding = new Thickness(16, 6, 16, 6),
                FontSize = 12
            };
            _tabItemsBtn.Click += (s, e) => { _showingArmorTab = false; UpdateTabStyles(); };

            _tabArmorBtn = new Button
            {
                Content = string.Format("Armor Sets ({0})", _db.ArmorSets.Count),
                Style = (Style)Resources["SecondaryButton"],
                BorderThickness = new Thickness(0),
                Padding = new Thickness(16, 6, 16, 6),
                Margin = new Thickness(3, 0, 0, 0),
                FontSize = 12
            };
            _tabArmorBtn.Click += (s, e) => { _showingArmorTab = true; UpdateTabStyles(); };

            navStack.Children.Add(_tabItemsBtn);
            navStack.Children.Add(_tabArmorBtn);
            navPanel.Child = navStack;
            Grid.SetColumn(navPanel, 1);
            headerGrid.Children.Add(navPanel);

            // Right header controls
            var rightHeader = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _statusBadge = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(0, 0, 10, 0),
                BorderThickness = new Thickness(1)
            };
            var statusInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusDot = new TextBlock { Text = "●", FontSize = 10, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _statusText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            statusInner.Children.Add(_statusDot);
            statusInner.Children.Add(_statusText);
            _statusBadge.Child = statusInner;
            rightHeader.Children.Add(_statusBadge);

            _btnAdmin = new Button
            {
                Content = "Restart as Admin",
                Style = (Style)Resources["SecondaryButton"],
                Margin = new Thickness(0, 0, 8, 0),
                Visibility = Visibility.Collapsed
            };
            _btnAdmin.Click += (s, e) => RestartAsAdmin();
            rightHeader.Children.Add(_btnAdmin);

            _btnAttach = new Button
            {
                Content = "Attach to Game",
                Style = (Style)Resources["PrimaryButton"],
                Padding = new Thickness(14, 7, 14, 7),
                FontSize = 12
            };
            _btnAttach.Click += async (s, e) =>
            {
                if (_engine.IsAttached)
                {
                    _engine.Detach();
                    UpdateAttachUi(false, "Detached cleanly — original game bytes restored");
                    SetLog("Detached cleanly from Dying Light 2.", false, false);
                }
                else
                {
                    await TryAttachAsync();
                }
            };
            rightHeader.Children.Add(_btnAttach);

            Grid.SetColumn(rightHeader, 3);
            headerGrid.Children.Add(rightHeader);
            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // ========== MAIN CONTENT CONTAINER ==========
            var contentHost = new Grid();
            _itemsView = BuildItemsView();
            _armorView = BuildArmorSetsView();
            contentHost.Children.Add(_itemsView);
            contentHost.Children.Add(_armorView);
            Grid.SetRow(contentHost, 1);
            root.Children.Add(contentHost);

            // ========== FOOTER ==========
            var logBanner = new Border
            {
                Background = Theme.BgPanel,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(18, 0, 18, 0)
            };
            var footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _logStatusText = new TextBlock
            {
                Text = "Ready. Double-click any item to spawn directly to your Inventory or Stash.",
                FontSize = 11.5,
                Foreground = Theme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_logStatusText, 0);
            footerGrid.Children.Add(_logStatusText);

            var tipText = new TextBlock
            {
                Text = "Tip: Use Armor Sets tab to spawn complete outfits at once",
                FontSize = 11,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tipText, 1);
            footerGrid.Children.Add(tipText);

            logBanner.Child = footerGrid;
            Grid.SetRow(logBanner, 2);
            root.Children.Add(logBanner);

            Content = root;
        }

        private Grid BuildItemsView()
        {
            var body = new Grid { Margin = new Thickness(14, 14, 14, 10) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(206) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(365) });

            // LEFT: Categories
            var catCard = MakeCard(new Thickness(8));
            var catDock = new DockPanel();
            var catHeader = MakeSectionLabel("CATEGORIES");
            catHeader.Margin = new Thickness(8, 4, 8, 8);
            DockPanel.SetDock(catHeader, Dock.Top);
            catDock.Children.Add(catHeader);

            _categoryList = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ItemContainerStyle = (Style)Resources["DarkListItem"],
                ItemTemplate = BuildCategoryTemplate()
            };
            _categoryList.SelectionChanged += (s, e) =>
            {
                var row = _categoryList.SelectedItem as CategoryRow;
                if (row != null && row.Name != _activeCategory)
                {
                    _activeCategory = row.Name;
                    RefreshItemList();
                }
            };
            catDock.Children.Add(_categoryList);
            catCard.Child = catDock;
            Grid.SetColumn(catCard, 0);
            body.Children.Add(catCard);

            // CENTER: Search + Rarity Chips + Sort + Virtualized Item Cards
            var browserCard = MakeCard(new Thickness(10));
            var browserGrid = new Grid();
            browserGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            browserGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            browserGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            browserGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Search + Sort row
            var topBar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });

            var searchWrap = new Grid();
            _searchBox = new TextBox { Padding = new Thickness(10, 8, 30, 8) };
            _searchBox.TextChanged += (s, e) =>
            {
                _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _searchTimer.Stop();
                _searchTimer.Start();
            };
            _searchPlaceholder = new TextBlock
            {
                Text = "Search name, ID or type (e.g. katana exotic, bat fire)...",
                Foreground = Theme.TextMuted,
                FontSize = 12,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            var clearBtn = new Button
            {
                Content = "×",
                Width = 24,
                Height = 24,
                Background = Brushes.Transparent,
                Foreground = Theme.TextSecondary,
                BorderThickness = new Thickness(0),
                FontSize = 16,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };
            clearBtn.Click += (s, e) => { _searchBox.Text = ""; _searchBox.Focus(); };
            searchWrap.Children.Add(_searchBox);
            searchWrap.Children.Add(_searchPlaceholder);
            searchWrap.Children.Add(clearBtn);
            Grid.SetColumn(searchWrap, 0);
            topBar.Children.Add(searchWrap);

            _sortCombo = new ComboBox
            {
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(8, 6, 8, 6),
                Background = Theme.BgInput,
                Foreground = Theme.TextPrimary,
                BorderBrush = Theme.BorderBrush
            };
            _sortCombo.Items.Add(new ComboBoxItem { Content = "Sort: Default", Tag = "Default", IsSelected = true });
            _sortCombo.Items.Add(new ComboBoxItem { Content = "Sort: Name A–Z", Tag = "Name" });
            _sortCombo.Items.Add(new ComboBoxItem { Content = "Sort: Rarity ↓", Tag = "Rarity" });
            _sortCombo.Items.Add(new ComboBoxItem { Content = "Sort: Tier ↓", Tag = "Tier" });
            _sortCombo.SelectionChanged += (s, e) =>
            {
                var cbi = _sortCombo.SelectedItem as ComboBoxItem;
                if (cbi != null)
                {
                    _sortMode = (string)cbi.Tag;
                    RefreshItemList();
                }
            };
            Grid.SetColumn(_sortCombo, 2);
            topBar.Children.Add(_sortCombo);

            Grid.SetRow(topBar, 0);
            browserGrid.Children.Add(topBar);

            // Rarity filter chips
            var rarityWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var rarityOpts = new[]
            {
                new Tuple<string, ItemRarity?>("All", null),
                new Tuple<string, ItemRarity?>("Exotic", ItemRarity.Exotic),
                new Tuple<string, ItemRarity?>("Legendary", ItemRarity.Legendary),
                new Tuple<string, ItemRarity?>("Artifact", ItemRarity.Artifact),
                new Tuple<string, ItemRarity?>("Unique", ItemRarity.Unique),
                new Tuple<string, ItemRarity?>("Rare", ItemRarity.Rare),
                new Tuple<string, ItemRarity?>("Uncommon", ItemRarity.Uncommon),
                new Tuple<string, ItemRarity?>("Common", ItemRarity.Common)
            };
            foreach (var opt in rarityOpts)
            {
                string key = opt.Item1;
                ItemRarity? val = opt.Item2;
                var chip = new Button
                {
                    Content = key,
                    Style = (Style)Resources["SecondaryButton"],
                    Padding = new Thickness(9, 3, 9, 3),
                    Margin = new Thickness(0, 0, 5, 4),
                    FontSize = 10.5
                };
                chip.Click += (s, e) =>
                {
                    _activeRarity = val;
                    UpdateRarityChipStyles();
                    RefreshItemList();
                };
                _rarityChips[key] = chip;
                rarityWrap.Children.Add(chip);
            }
            Grid.SetRow(rarityWrap, 1);
            browserGrid.Children.Add(rarityWrap);

            _resultsCountText = new TextBlock
            {
                FontSize = 11,
                Foreground = Theme.TextSecondary,
                Margin = new Thickness(2, 0, 2, 6)
            };
            Grid.SetRow(_resultsCountText, 2);
            browserGrid.Children.Add(_resultsCountText);

            _itemList = new ListBox
            {
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                ItemContainerStyle = (Style)Resources["DarkListItem"],
                ItemTemplate = BuildItemCardTemplate()
            };
            VirtualizingPanel.SetIsVirtualizing(_itemList, true);
            VirtualizingPanel.SetVirtualizationMode(_itemList, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_itemList, true);
            ScrollViewer.SetHorizontalScrollBarVisibility(_itemList, ScrollBarVisibility.Disabled);

            _itemList.SelectionChanged += (s, e) =>
            {
                var entry = _itemList.SelectedItem as ItemEntry;
                if (entry != null)
                {
                    _selectedIdBox.Text = entry.Name;
                    _selectedMetaText.Text = string.Format("{0}  •  {1}{2}",
                        entry.DisplayName,
                        entry.MetaLine,
                        entry.Rarity != ItemRarity.None ? "  •  " + entry.Rarity : "");
                    UpdateFavButton(entry);
                }
            };
            _itemList.MouseDoubleClick += async (s, e) =>
            {
                var entry = _itemList.SelectedItem as ItemEntry;
                if (entry != null)
                {
                    _selectedIdBox.Text = entry.Name;
                    await SpawnCurrentAsync();
                }
            };

            Grid.SetRow(_itemList, 3);
            browserGrid.Children.Add(_itemList);
            browserCard.Child = browserGrid;
            Grid.SetColumn(browserCard, 2);
            body.Children.Add(browserCard);

            // RIGHT: Spawn Controls + Queue + Last Spawned Viewer
            var rightStack = new Grid();
            rightStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var spawnCard = MakeCard(new Thickness(14));
            var sp = new StackPanel();
            sp.Children.Add(MakeSectionLabel("SELECTED / CUSTOM ITEM ID"));
            _selectedIdBox = new TextBox
            {
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(9, 8, 9, 8),
                Margin = new Thickness(0, 4, 0, 4)
            };
            _selectedIdBox.KeyDown += async (s, e) => { if (e.Key == Key.Enter) await SpawnCurrentAsync(); };
            sp.Children.Add(_selectedIdBox);

            _selectedMetaText = new TextBlock
            {
                Text = "Pick an item from the list or paste an ID",
                FontSize = 10.5,
                Foreground = Theme.TextMuted,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 0, 10)
            };
            sp.Children.Add(_selectedMetaText);

            var utilRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

            _btnFav = new Button { Content = "☆ Favorite", Style = (Style)Resources["SecondaryButton"] };
            _btnFav.Click += (s, e) => ToggleFavoriteSelected();
            Grid.SetColumn(_btnFav, 0);
            utilRow.Children.Add(_btnFav);

            _btnCopy = new Button { Content = "Copy ID", Style = (Style)Resources["SecondaryButton"] };
            _btnCopy.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(_selectedIdBox.Text))
                {
                    Clipboard.SetText(_selectedIdBox.Text.Trim());
                    SetLog("Copied ID: " + _selectedIdBox.Text.Trim(), false, false);
                }
            };
            Grid.SetColumn(_btnCopy, 2);
            utilRow.Children.Add(_btnCopy);

            _btnAddQueue = new Button { Content = "+ Queue", Style = (Style)Resources["SecondaryButton"] };
            _btnAddQueue.Click += (s, e) => AddCurrentToQueue();
            Grid.SetColumn(_btnAddQueue, 4);
            utilRow.Children.Add(_btnAddQueue);
            sp.Children.Add(utilRow);

            sp.Children.Add(MakeSectionLabel("QUANTITY"));
            _qtyBox = new TextBox
            {
                Text = "1",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                Padding = new Thickness(9, 7, 9, 7),
                Margin = new Thickness(0, 4, 0, 6)
            };
            sp.Children.Add(_qtyBox);

            var presetPanel = new UniformGrid { Columns = 6, Margin = new Thickness(0, 0, 0, 12) };
            foreach (int q in new[] { 1, 5, 10, 50, 99, 999 })
            {
                int val = q;
                var b = new Button
                {
                    Content = val.ToString(),
                    Style = (Style)Resources["SecondaryButton"],
                    Padding = new Thickness(4, 4, 4, 4),
                    Margin = new Thickness(0, 0, 4, 0),
                    FontSize = 11
                };
                b.Click += (s, e) => _qtyBox.Text = val.ToString();
                presetPanel.Children.Add(b);
            }
            sp.Children.Add(presetPanel);

            sp.Children.Add(MakeSectionLabel("DESTINATION"));
            var destGrid = new Grid { Margin = new Thickness(0, 4, 0, 14) };
            destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnDestInv = new Button { Content = "Inventory (0x0C)", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 8, 8, 8) };
            _btnDestInv.Click += (s, e) => { _sendToStash = false; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnDestInv, 0);
            destGrid.Children.Add(_btnDestInv);

            _btnDestStash = new Button { Content = "Stash (0x03)", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 8, 8, 8) };
            _btnDestStash.Click += (s, e) => { _sendToStash = true; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnDestStash, 2);
            destGrid.Children.Add(_btnDestStash);
            sp.Children.Add(destGrid);

            _btnSpawn = new Button
            {
                Content = "SPAWN ITEM",
                Style = (Style)Resources["PrimaryButton"],
                Height = 42,
                FontSize = 14
            };
            _btnSpawn.Click += async (s, e) => await SpawnCurrentAsync();
            sp.Children.Add(_btnSpawn);
            spawnCard.Child = sp;
            Grid.SetRow(spawnCard, 0);
            rightStack.Children.Add(spawnCard);

            // Queue card
            var queueCard = MakeCard(new Thickness(12));
            var qGrid = new Grid();
            qGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            qGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            qGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var qHeader = MakeSectionLabel("SPAWN QUEUE");
            qHeader.Margin = new Thickness(0, 0, 0, 6);
            Grid.SetRow(qHeader, 0);
            qGrid.Children.Add(qHeader);

            _queueList = new ListBox
            {
                ItemsSource = _queue,
                DisplayMemberPath = "Display",
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                ItemContainerStyle = (Style)Resources["DarkListItem"],
                FontSize = 11.5,
                FontFamily = new FontFamily("Consolas")
            };
            Grid.SetRow(_queueList, 1);
            qGrid.Children.Add(_queueList);

            var qBtnRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            qBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            qBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            qBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            qBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            qBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });

            _btnSpawnQueue = new Button { Content = "Spawn All", Style = (Style)Resources["PrimaryButton"], Padding = new Thickness(8, 6, 8, 6), FontSize = 12 };
            _btnSpawnQueue.Click += async (s, e) => await SpawnQueueAsync();
            Grid.SetColumn(_btnSpawnQueue, 0);
            qBtnRow.Children.Add(_btnSpawnQueue);

            _btnRemoveQueue = new Button { Content = "Remove", Style = (Style)Resources["SecondaryButton"] };
            _btnRemoveQueue.Click += (s, e) => { var qi = _queueList.SelectedItem as QueueItem; if (qi != null) _queue.Remove(qi); };
            Grid.SetColumn(_btnRemoveQueue, 2);
            qBtnRow.Children.Add(_btnRemoveQueue);

            _btnClearQueue = new Button { Content = "Clear", Style = (Style)Resources["SecondaryButton"] };
            _btnClearQueue.Click += (s, e) => _queue.Clear();
            Grid.SetColumn(_btnClearQueue, 4);
            qBtnRow.Children.Add(_btnClearQueue);

            Grid.SetRow(qBtnRow, 2);
            qGrid.Children.Add(qBtnRow);
            queueCard.Child = qGrid;
            Grid.SetRow(queueCard, 2);
            rightStack.Children.Add(queueCard);

            // Last spawned stats
            var lastCard = MakeCard(new Thickness(12));
            var lastStack = new StackPanel();
            lastStack.Children.Add(MakeSectionLabel("LAST SPAWNED ITEM VIEWER"));
            var statsGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _lastAmountText = AddStatTile(statsGrid, 0, "AMOUNT", "—");
            _lastDurabilityText = AddStatTile(statsGrid, 1, "DURABILITY", "—");
            _lastPriceText = AddStatTile(statsGrid, 2, "PRICE", "—");
            lastStack.Children.Add(statsGrid);
            lastCard.Child = lastStack;
            Grid.SetRow(lastCard, 4);
            rightStack.Children.Add(lastCard);

            Grid.SetColumn(rightStack, 4);
            body.Children.Add(rightStack);
            return body;
        }

        private Grid BuildArmorSetsView()
        {
            var body = new Grid { Margin = new Thickness(14, 14, 14, 10), Visibility = Visibility.Collapsed };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(410) });

            // LEFT: Set Browser
            var leftCard = MakeCard(new Thickness(12));
            var leftGrid = new Grid();
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var searchWrap = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            _armorSearchBox = new TextBox { Padding = new Thickness(10, 8, 30, 8) };
            _armorSearchBox.TextChanged += (s, e) =>
            {
                _armorSearchPlaceholder.Visibility = string.IsNullOrEmpty(_armorSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _armorSearchTimer.Stop();
                _armorSearchTimer.Start();
            };
            _armorSearchPlaceholder = new TextBlock
            {
                Text = "Search armor sets (e.g. Healer, Ranger, Blackout, Tank, Army)...",
                Foreground = Theme.TextMuted,
                FontSize = 12,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            searchWrap.Children.Add(_armorSearchBox);
            searchWrap.Children.Add(_armorSearchPlaceholder);
            Grid.SetRow(searchWrap, 0);
            leftGrid.Children.Add(searchWrap);

            // Armor rarity chips
            var rWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var opts = new[]
            {
                new Tuple<string, ItemRarity?>("All", null),
                new Tuple<string, ItemRarity?>("Artifact (Orange)", ItemRarity.Artifact),
                new Tuple<string, ItemRarity?>("Unique (Violet)", ItemRarity.Unique),
                new Tuple<string, ItemRarity?>("Rare (Blue)", ItemRarity.Rare),
                new Tuple<string, ItemRarity?>("Uncommon (Green)", ItemRarity.Uncommon),
                new Tuple<string, ItemRarity?>("Common (White)", ItemRarity.Common),
                new Tuple<string, ItemRarity?>("Base", ItemRarity.None)
            };
            foreach (var o in opts)
            {
                string key = o.Item1;
                ItemRarity? val = o.Item2;
                var chip = new Button
                {
                    Content = key,
                    Style = (Style)Resources["SecondaryButton"],
                    Padding = new Thickness(9, 4, 9, 4),
                    Margin = new Thickness(0, 0, 5, 4),
                    FontSize = 11
                };
                chip.Click += (s, e) =>
                {
                    _armorRarity = val;
                    UpdateArmorRarityChipStyles();
                    RefreshArmorSets();
                };
                _armorRarityChips[key] = chip;
                rWrap.Children.Add(chip);
            }
            Grid.SetRow(rWrap, 1);
            leftGrid.Children.Add(rWrap);

            _armorCountText = new TextBlock { FontSize = 11, Foreground = Theme.TextSecondary, Margin = new Thickness(2, 0, 2, 6) };
            Grid.SetRow(_armorCountText, 2);
            leftGrid.Children.Add(_armorCountText);

            _armorSetList = new ListBox
            {
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                ItemContainerStyle = (Style)Resources["DarkListItem"],
                ItemTemplate = BuildArmorSetCardTemplate()
            };
            _armorSetList.SelectionChanged += (s, e) =>
            {
                _selectedSet = _armorSetList.SelectedItem as ArmorSetGroup;
                RenderSelectedArmorSet();
            };
            Grid.SetRow(_armorSetList, 3);
            leftGrid.Children.Add(_armorSetList);
            leftCard.Child = leftGrid;
            Grid.SetColumn(leftCard, 0);
            body.Children.Add(leftCard);

            // RIGHT: Selected Set Pieces + Spawn Full Set
            var rightCard = MakeCard(new Thickness(16));
            var rGrid = new Grid();
            rGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var headerStack = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            headerStack.Children.Add(MakeSectionLabel("SELECTED ARMOR SET"));
            _selectedSetTitle = new TextBlock
            {
                Text = "Select an armor set",
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(0, 4, 0, 2)
            };
            _selectedSetMeta = new TextBlock
            {
                Text = "Choose a set on the left to inspect and spawn all pieces at once.",
                FontSize = 11.5,
                Foreground = Theme.TextSecondary
            };
            headerStack.Children.Add(_selectedSetTitle);
            headerStack.Children.Add(_selectedSetMeta);
            Grid.SetRow(headerStack, 0);
            rGrid.Children.Add(headerStack);

            var piecesScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 0, 14)
            };
            _armorPiecesList = new ItemsControl();
            piecesScroll.Content = _armorPiecesList;
            Grid.SetRow(piecesScroll, 1);
            rGrid.Children.Add(piecesScroll);

            var footerStack = new StackPanel();
            footerStack.Children.Add(MakeSectionLabel("DESTINATION"));
            var destGrid = new Grid { Margin = new Thickness(0, 4, 0, 12) };
            destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnArmorDestInv = new Button { Content = "Inventory (0x0C)", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 8, 8, 8) };
            _btnArmorDestInv.Click += (s, e) => { _sendToStash = false; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnArmorDestInv, 0);
            destGrid.Children.Add(_btnArmorDestInv);

            _btnArmorDestStash = new Button { Content = "Stash (0x03)", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 8, 8, 8) };
            _btnArmorDestStash.Click += (s, e) => { _sendToStash = true; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnArmorDestStash, 2);
            destGrid.Children.Add(_btnArmorDestStash);
            footerStack.Children.Add(destGrid);

            _btnSpawnSet = new Button
            {
                Content = "SPAWN FULL SET",
                Style = (Style)Resources["PrimaryButton"],
                Height = 44,
                FontSize = 14
            };
            _btnSpawnSet.Click += async (s, e) => await SpawnSelectedArmorSetAsync();
            footerStack.Children.Add(_btnSpawnSet);

            Grid.SetRow(footerStack, 2);
            rGrid.Children.Add(footerStack);
            rightCard.Child = rGrid;
            Grid.SetColumn(rightCard, 2);
            body.Children.Add(rightCard);

            return body;
        }

        private void RenderSelectedArmorSet()
        {
            if (_selectedSet == null)
            {
                _selectedSetTitle.Text = "Select an armor set";
                _selectedSetMeta.Text = "Choose a set on the left to inspect and spawn all pieces at once.";
                _armorPiecesList.ItemsSource = null;
                _btnSpawnSet.Content = "SPAWN FULL SET";
                return;
            }

            _selectedSetTitle.Text = _selectedSet.DisplayName;
            _selectedSetMeta.Text = _selectedSet.MetaLine;
            _btnSpawnSet.Content = string.Format("SPAWN FULL SET ({0} pieces)", _selectedSet.Pieces.Count);

            var uiItems = new List<UIElement>();
            foreach (ArmorSetPiece p in _selectedSet.Pieces)
            {
                ArmorSetPiece piece = p;
                var row = new Border
                {
                    Background = Theme.BgCard,
                    BorderBrush = Theme.BorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var cb = new CheckBox
                {
                    IsChecked = piece.Selected,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Foreground = Theme.TextPrimary
                };
                cb.Checked += (s, e) => piece.Selected = true;
                cb.Unchecked += (s, e) => piece.Selected = false;

                var content = new StackPanel { Margin = new Thickness(4, 0, 0, 0) };
                content.Children.Add(new TextBlock { Text = piece.Part, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary });
                content.Children.Add(new TextBlock { Text = piece.ItemId, FontSize = 10.5, FontFamily = new FontFamily("Consolas"), Foreground = Theme.TextMuted });
                cb.Content = content;
                row.Child = cb;
                uiItems.Add(row);
            }
            _armorPiecesList.ItemsSource = uiItems;
        }

        private async Task SpawnSelectedArmorSetAsync()
        {
            if (_isBusy || _selectedSet == null) return;
            if (!_engine.IsAttached)
            {
                SetLog("Not attached! Click 'Attach to Game' first.", true, false);
                return;
            }

            var selected = _selectedSet.Pieces.Where(p => p.Selected).ToList();
            if (selected.Count == 0)
            {
                SetLog("Select at least one armor piece to spawn.", true, false);
                return;
            }

            _isBusy = true;
            _btnSpawnSet.IsEnabled = false;
            int ok = 0;

            foreach (ArmorSetPiece piece in selected)
            {
                SpawnOutcome outcome = await _engine.SpawnAsync(piece.ItemId, 1, _sendToStash);
                ApplySpawnOutcome(outcome);
                if (outcome.Status == SpawnResultStatus.Success)
                {
                    ok++;
                }
                else if (outcome.Status == SpawnResultStatus.PlayerNotLoaded ||
                         outcome.Status == SpawnResultStatus.NotAttached ||
                         outcome.Status == SpawnResultStatus.Timeout)
                {
                    break;
                }
                await Task.Delay(75);
            }

            SetLog(string.Format("Armor set '{0}': {1}/{2} pieces spawned → {3}",
                _selectedSet.DisplayName, ok, selected.Count, _sendToStash ? "Stash" : "Inventory"),
                ok != selected.Count, ok == 0);

            _btnSpawnSet.IsEnabled = true;
            _isBusy = false;
        }

        private DataTemplate BuildCategoryTemplate()
        {
            var dock = new FrameworkElementFactory(typeof(DockPanel));

            var iconTb = new FrameworkElementFactory(typeof(TextBlock));
            iconTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Glyph"));
            iconTb.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("AccentBrush"));
            iconTb.SetValue(TextBlock.FontSizeProperty, 12.5);
            iconTb.SetValue(TextBlock.WidthProperty, 20.0);
            iconTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            iconTb.SetValue(DockPanel.DockProperty, Dock.Left);

            var countTb = new FrameworkElementFactory(typeof(TextBlock));
            countTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Count") { StringFormat = "{0:N0}" });
            countTb.SetValue(TextBlock.FontSizeProperty, 10.5);
            countTb.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            countTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            countTb.SetValue(DockPanel.DockProperty, Dock.Right);

            var nameTb = new FrameworkElementFactory(typeof(TextBlock));
            nameTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
            nameTb.SetValue(TextBlock.FontSizeProperty, 12.0);
            nameTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);

            dock.AppendChild(iconTb);
            dock.AppendChild(countTb);
            dock.AppendChild(nameTb);
            return new DataTemplate { VisualTree = dock };
        }

        private DataTemplate BuildItemCardTemplate()
        {
            var grid = new FrameworkElementFactory(typeof(Grid));
            grid.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 1));

            var colIcon = new FrameworkElementFactory(typeof(ColumnDefinition));
            colIcon.SetValue(ColumnDefinition.WidthProperty, new GridLength(36));
            var colText = new FrameworkElementFactory(typeof(ColumnDefinition));
            colText.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var colBadge = new FrameworkElementFactory(typeof(ColumnDefinition));
            colBadge.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            grid.AppendChild(colIcon);
            grid.AppendChild(colText);
            grid.AppendChild(colBadge);

            // Category Icon Box
            var iconBorder = new FrameworkElementFactory(typeof(Border));
            iconBorder.SetValue(Border.WidthProperty, 30.0);
            iconBorder.SetValue(Border.HeightProperty, 30.0);
            iconBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            iconBorder.SetValue(Border.BackgroundProperty, Theme.BgCard);
            iconBorder.SetValue(Border.BorderBrushProperty, Theme.BorderBrush);
            iconBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            iconBorder.SetValue(Grid.ColumnProperty, 0);

            var glyph = new FrameworkElementFactory(typeof(TextBlock));
            glyph.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("CategoryShortGlyph"));
            glyph.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("CategoryAccentBrush"));
            glyph.SetValue(TextBlock.FontSizeProperty, 13.5);
            glyph.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            glyph.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            iconBorder.AppendChild(glyph);
            grid.AppendChild(iconBorder);

            // Friendly Name + Internal ID
            var textStack = new FrameworkElementFactory(typeof(StackPanel));
            textStack.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 0, 8, 0));
            textStack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            textStack.SetValue(Grid.ColumnProperty, 1);

            var titleRow = new FrameworkElementFactory(typeof(StackPanel));
            titleRow.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            var star = new FrameworkElementFactory(typeof(TextBlock));
            star.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("IsFavorite") { Converter = new BoolToStarConverter() });
            star.SetValue(TextBlock.ForegroundProperty, Theme.Accent);
            star.SetValue(TextBlock.FontSizeProperty, 12.0);
            star.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 4, 0));
            titleRow.AppendChild(star);

            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("DisplayName"));
            title.SetValue(TextBlock.FontSizeProperty, 12.5);
            title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            titleRow.AppendChild(title);
            textStack.AppendChild(titleRow);

            var idLine = new FrameworkElementFactory(typeof(TextBlock));
            idLine.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
            idLine.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
            idLine.SetValue(TextBlock.FontSizeProperty, 10.2);
            idLine.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            idLine.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            textStack.AppendChild(idLine);
            grid.AppendChild(textStack);

            // Right: Rarity badge + MetaLine
            var rightStack = new FrameworkElementFactory(typeof(StackPanel));
            rightStack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            rightStack.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            rightStack.SetValue(Grid.ColumnProperty, 2);

            var badge = new FrameworkElementFactory(typeof(Border));
            badge.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("RarityBgBrush"));
            badge.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("RarityBrush"));
            badge.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("RarityVisibility"));
            badge.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            badge.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            badge.SetValue(Border.PaddingProperty, new Thickness(6, 1, 6, 1));
            badge.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);

            var badgeTxt = new FrameworkElementFactory(typeof(TextBlock));
            badgeTxt.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("RarityLabel"));
            badgeTxt.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("RarityBrush"));
            badgeTxt.SetValue(TextBlock.FontSizeProperty, 9.0);
            badgeTxt.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            badge.AppendChild(badgeTxt);
            rightStack.AppendChild(badge);

            var meta = new FrameworkElementFactory(typeof(TextBlock));
            meta.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("MetaLine"));
            meta.SetValue(TextBlock.FontSizeProperty, 10.0);
            meta.SetValue(TextBlock.ForegroundProperty, Theme.TextSecondary);
            meta.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            meta.SetValue(TextBlock.MarginProperty, new Thickness(0, 2, 0, 0));
            rightStack.AppendChild(meta);
            grid.AppendChild(rightStack);

            return new DataTemplate { VisualTree = grid };
        }

        private DataTemplate BuildArmorSetCardTemplate()
        {
            var dock = new FrameworkElementFactory(typeof(DockPanel));

            var iconBorder = new FrameworkElementFactory(typeof(Border));
            iconBorder.SetValue(Border.WidthProperty, 34.0);
            iconBorder.SetValue(Border.HeightProperty, 34.0);
            iconBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            iconBorder.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("RarityBgBrush"));
            iconBorder.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("RarityBrush"));
            iconBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            iconBorder.SetValue(Border.MarginProperty, new Thickness(0, 0, 10, 0));
            iconBorder.SetValue(DockPanel.DockProperty, Dock.Left);

            var g = new FrameworkElementFactory(typeof(TextBlock));
            g.SetValue(TextBlock.TextProperty, "⛨");
            g.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("RarityBrush"));
            g.SetValue(TextBlock.FontSizeProperty, 15.0);
            g.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            g.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            iconBorder.AppendChild(g);
            dock.AppendChild(iconBorder);

            var badge = new FrameworkElementFactory(typeof(Border));
            badge.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("RarityBgBrush"));
            badge.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("RarityBrush"));
            badge.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            badge.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            badge.SetValue(Border.PaddingProperty, new Thickness(7, 2, 7, 2));
            badge.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            badge.SetValue(DockPanel.DockProperty, Dock.Right);

            var bTxt = new FrameworkElementFactory(typeof(TextBlock));
            bTxt.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("RarityLabel"));
            bTxt.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("RarityBrush"));
            bTxt.SetValue(TextBlock.FontSizeProperty, 9.5);
            bTxt.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            badge.AppendChild(bTxt);
            dock.AppendChild(badge);

            var st = new FrameworkElementFactory(typeof(StackPanel));
            st.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("DisplayName"));
            title.SetValue(TextBlock.FontSizeProperty, 13.0);
            title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            var meta = new FrameworkElementFactory(typeof(TextBlock));
            meta.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("MetaLine"));
            meta.SetValue(TextBlock.FontSizeProperty, 10.5);
            meta.SetValue(TextBlock.ForegroundProperty, Theme.TextSecondary);
            st.AppendChild(title);
            st.AppendChild(meta);
            dock.AppendChild(st);

            return new DataTemplate { VisualTree = dock };
        }

        private void UpdateTabStyles()
        {
            _itemsView.Visibility = _showingArmorTab ? Visibility.Collapsed : Visibility.Visible;
            _armorView.Visibility = _showingArmorTab ? Visibility.Visible : Visibility.Collapsed;

            _tabItemsBtn.Background = !_showingArmorTab ? Theme.AccentSoft : Brushes.Transparent;
            _tabItemsBtn.Foreground = !_showingArmorTab ? Theme.Accent : Theme.TextSecondary;
            _tabArmorBtn.Background = _showingArmorTab ? Theme.AccentSoft : Brushes.Transparent;
            _tabArmorBtn.Foreground = _showingArmorTab ? Theme.Accent : Theme.TextSecondary;
        }

        private void UpdateRarityChipStyles()
        {
            foreach (var kv in _rarityChips)
            {
                bool active = (_activeRarity == null && kv.Key == "All") ||
                              (_activeRarity.HasValue && _activeRarity.Value.ToString() == kv.Key);
                ItemRarity r;
                bool isRarity = Enum.TryParse(kv.Key, out r);
                if (active)
                {
                    kv.Value.Background = isRarity ? Theme.GetRarityBgBrush(r) : Theme.AccentSoft;
                    kv.Value.BorderBrush = isRarity ? Theme.GetRarityBrush(r) : Theme.Accent;
                    kv.Value.Foreground = isRarity ? Theme.GetRarityBrush(r) : Theme.Accent;
                }
                else
                {
                    kv.Value.Background = Theme.BgCard;
                    kv.Value.BorderBrush = Theme.BorderBrush;
                    kv.Value.Foreground = isRarity ? Theme.GetRarityBrush(r) : Theme.TextSecondary;
                }
            }
        }

        private void UpdateArmorRarityChipStyles()
        {
            foreach (var kv in _armorRarityChips)
            {
                bool active = (_armorRarity == null && kv.Key == "All") ||
                              (_armorRarity == ItemRarity.None && kv.Key == "Base") ||
                              (_armorRarity.HasValue && kv.Key.StartsWith(_armorRarity.Value.ToString()));
                kv.Value.Background = active ? Theme.AccentSoft : Theme.BgCard;
                kv.Value.BorderBrush = active ? Theme.Accent : Theme.BorderBrush;
                kv.Value.Foreground = active ? Theme.Accent : Theme.TextSecondary;
            }
        }

        private void RefreshCategories()
        {
            var rows = new List<CategoryRow>();
            foreach (string cat in ItemDatabase.OrderedCategories)
            {
                int cnt;
                _db.CategoryCounts.TryGetValue(cat, out cnt);
                rows.Add(new CategoryRow { Name = cat, Count = cnt });
            }
            _categoryList.ItemsSource = rows;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Name == _activeCategory)
                {
                    _categoryList.SelectedIndex = i;
                    break;
                }
            }
        }

        private void RefreshItemList()
        {
            List<ItemEntry> filtered = _db.Filter(_activeCategory, _activeRarity, _searchBox.Text, _sortMode);
            _itemList.ItemsSource = filtered;
            _resultsCountText.Text = string.Format("{0:N0} items shown  •  {1}{2}",
                filtered.Count,
                _activeCategory,
                _activeRarity.HasValue ? "  •  " + _activeRarity.Value : "");
        }

        private void RefreshArmorSets()
        {
            List<ArmorSetGroup> sets = _db.FilterArmorSets(_armorSearchBox.Text, _armorRarity);
            _armorSetList.ItemsSource = sets;
            _armorCountText.Text = string.Format("{0} armor sets shown", sets.Count);
        }

        private void UpdateDestinationButtons()
        {
            StyleDestPair(_btnDestInv, _btnDestStash);
            StyleDestPair(_btnArmorDestInv, _btnArmorDestStash);
        }

        private void StyleDestPair(Button inv, Button stash)
        {
            inv.Background = !_sendToStash ? Theme.AccentSoft : Theme.BgCard;
            inv.BorderBrush = !_sendToStash ? Theme.Accent : Theme.BorderBrush;
            inv.Foreground = !_sendToStash ? Theme.Accent : Theme.TextPrimary;

            stash.Background = _sendToStash ? Theme.AccentSoft : Theme.BgCard;
            stash.BorderBrush = _sendToStash ? Theme.Accent : Theme.BorderBrush;
            stash.Foreground = _sendToStash ? Theme.Accent : Theme.TextPrimary;
        }

        private void UpdateFavButton(ItemEntry entry)
        {
            _btnFav.Content = (entry != null && entry.IsFavorite) ? "★ Unfav" : "☆ Favorite";
        }

        private void ToggleFavoriteSelected()
        {
            var entry = _itemList.SelectedItem as ItemEntry;
            if (entry == null)
            {
                string id = _selectedIdBox.Text.Trim();
                if (id.Length == 0) return;
                entry = _db.AllItems.Find(x => string.Equals(x.Name, id, StringComparison.OrdinalIgnoreCase));
            }
            if (entry == null)
            {
                SetLog("Select an item from the list to toggle favorite.", true, false);
                return;
            }
            bool isFav = _db.ToggleFavorite(entry);
            UpdateFavButton(entry);
            RefreshCategories();
            RefreshItemList();
            SetLog((isFav ? "Added to favorites: " : "Removed from favorites: ") + entry.DisplayName, false, false);
        }

        private void AddCurrentToQueue()
        {
            string name = _selectedIdBox.Text.Trim();
            if (name.Length == 0) { SetLog("Select or type an item ID first.", true, false); return; }
            int qty = ParseQuantity();
            _queue.Add(new QueueItem { ItemName = name, Quantity = qty, SendToStash = _sendToStash });
            SetLog(string.Format("Queued {0}x {1} → {2}", qty, name, _sendToStash ? "Stash" : "Inventory"), false, false);
        }

        private int ParseQuantity()
        {
            int q;
            if (!int.TryParse(_qtyBox.Text.Trim(), out q) || q < 1) q = 1;
            if (q > 999999) q = 999999;
            _qtyBox.Text = q.ToString();
            return q;
        }

        private void UpdateAttachUi(bool attached, string statusText, bool isError = false)
        {
            if (attached)
            {
                _statusBadge.Background = Theme.StatusGreenBg;
                _statusBadge.BorderBrush = Theme.StatusGreen;
                _statusDot.Foreground = Theme.StatusGreen;
                _statusText.Foreground = Theme.StatusGreen;
                _statusText.Text = string.Format("Attached (PID {0})", _engine.ProcessId);
                _btnAttach.Content = "Detach";
                _btnAttach.Style = (Style)Resources["SecondaryButton"];
                _btnAdmin.Visibility = Visibility.Collapsed;
            }
            else if (isError)
            {
                _statusBadge.Background = Theme.StatusRedBg;
                _statusBadge.BorderBrush = Theme.StatusRed;
                _statusDot.Foreground = Theme.StatusRed;
                _statusText.Foreground = Theme.StatusRed;
                _statusText.Text = "Not Attached";
                _btnAttach.Content = "Attach to Game";
                _btnAttach.Style = (Style)Resources["PrimaryButton"];
                _btnAdmin.Visibility = _engine.AccessDenied ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                _statusBadge.Background = Theme.StatusAmberBg;
                _statusBadge.BorderBrush = Theme.BorderBrush;
                _statusDot.Foreground = Theme.StatusAmber;
                _statusText.Foreground = Theme.TextSecondary;
                _statusText.Text = "Disconnected";
                _btnAttach.Content = "Attach to Game";
                _btnAttach.Style = (Style)Resources["PrimaryButton"];
                _btnAdmin.Visibility = Visibility.Collapsed;
            }

            if (!string.IsNullOrEmpty(statusText))
                SetLog(statusText, false, isError);
        }

        private async Task TryAttachAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            _btnAttach.IsEnabled = false;
            _statusText.Text = "Scanning AOBs...";
            SetLog("Scanning gamedll_ph_x64_rwdi.dll signatures...", false, false);

            string err = null;
            bool ok = await Task.Run(() => _engine.Attach(out err));

            _btnAttach.IsEnabled = true;
            _isBusy = false;

            if (ok) UpdateAttachUi(true, _engine.StatusDetail);
            else UpdateAttachUi(false, err, true);
        }

        private async Task SpawnCurrentAsync()
        {
            if (_isBusy) return;
            if (!_engine.IsAttached) { SetLog("Not attached! Click 'Attach to Game' first.", true, false); return; }
            string name = _selectedIdBox.Text.Trim();
            if (name.Length == 0) { SetLog("Enter or select an item ID to spawn.", true, false); return; }

            int qty = ParseQuantity();
            _isBusy = true;
            _btnSpawn.IsEnabled = false;
            SpawnOutcome outcome = await _engine.SpawnAsync(name, qty, _sendToStash);
            ApplySpawnOutcome(outcome);
            _btnSpawn.IsEnabled = true;
            _isBusy = false;
        }

        private async Task SpawnQueueAsync()
        {
            if (_isBusy || _queue.Count == 0) return;
            if (!_engine.IsAttached) { SetLog("Not attached! Click 'Attach to Game' first.", true, false); return; }

            _isBusy = true;
            _btnSpawn.IsEnabled = false;
            _btnSpawnQueue.IsEnabled = false;

            int okCount = 0;
            int total = _queue.Count;
            foreach (QueueItem item in new List<QueueItem>(_queue))
            {
                SpawnOutcome outcome = await _engine.SpawnAsync(item.ItemName, item.Quantity, item.SendToStash);
                ApplySpawnOutcome(outcome);
                if (outcome.Status == SpawnResultStatus.Success)
                {
                    okCount++;
                    _queue.Remove(item);
                }
                else if (outcome.Status == SpawnResultStatus.PlayerNotLoaded ||
                         outcome.Status == SpawnResultStatus.NotAttached ||
                         outcome.Status == SpawnResultStatus.Timeout)
                {
                    break;
                }
                await Task.Delay(60);
            }

            SetLog(string.Format("Queue finished: {0}/{1} spawned.", okCount, total), okCount != total, okCount == 0);
            _btnSpawn.IsEnabled = true;
            _btnSpawnQueue.IsEnabled = true;
            _isBusy = false;
        }

        private void ApplySpawnOutcome(SpawnOutcome outcome)
        {
            bool isErr = outcome.Status == SpawnResultStatus.Error ||
                         outcome.Status == SpawnResultStatus.NotAttached ||
                         outcome.Status == SpawnResultStatus.Timeout;
            bool isWarn = outcome.Status == SpawnResultStatus.ItemNotFound ||
                          outcome.Status == SpawnResultStatus.PlayerNotLoaded;
            SetLog(outcome.Message, isWarn, isErr);

            if (outcome.Status == SpawnResultStatus.Success && outcome.Info.Valid)
            {
                _lastAmountText.Text = outcome.Info.Amount.ToString("N0");
                _lastDurabilityText.Text = outcome.Info.Durability.ToString("0.##");
                _lastPriceText.Text = outcome.Info.Price.ToString("N0");
            }
            else if (outcome.Status == SpawnResultStatus.NotAttached)
            {
                UpdateAttachUi(false, outcome.Message, true);
            }
        }

        private void SetLog(string text, bool isWarning, bool isError)
        {
            _logStatusText.Text = text;
            _logStatusText.Foreground = isError ? Theme.StatusRed : (isWarning ? Theme.StatusAmber : Theme.StatusGreen);
        }

        private void OnWatchdogTick(object sender, EventArgs e)
        {
            if (_engine.IsAttached && !_engine.IsProcessAlive())
            {
                _engine.Detach();
                UpdateAttachUi(false, "Dying Light 2 closed — detached automatically");
            }
        }

        private static Border MakeCard(Thickness padding)
        {
            return new Border
            {
                Background = Theme.BgPanel,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = padding
            };
        }

        private static TextBlock MakeSectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextSecondary
            };
        }

        private static TextBlock AddStatTile(Grid parent, int col, string label, string value)
        {
            var box = new Border
            {
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(col == 0 ? 0 : 4, 0, col == 2 ? 0 : 4, 0)
            };
            var st = new StackPanel();
            st.Children.Add(new TextBlock { Text = label, FontSize = 9.5, Foreground = Theme.TextMuted, FontWeight = FontWeights.Bold });
            var val = new TextBlock { Text = value, FontSize = 13.5, Foreground = Theme.TextPrimary, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Consolas"), Margin = new Thickness(0, 2, 0, 0) };
            st.Children.Add(val);
            box.Child = st;
            Grid.SetColumn(box, col);
            parent.Children.Add(box);
            return val;
        }

        private static void RestartAsAdmin()
        {
            try
            {
                var psi = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location) { UseShellExecute = true, Verb = "runas" };
                Process.Start(psi);
                Application.Current.Shutdown();
            }
            catch { }
        }
    }

    internal sealed class BoolToStarConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            return (value is bool && (bool)value) ? "★" : "";
        }
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
