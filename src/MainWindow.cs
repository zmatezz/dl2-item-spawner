using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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
        public string DisplayName { get { return Name == ItemDatabase.CatFavorites ? "★ Favorites" : Name; } }
    }

    public sealed class MainWindow : Window
    {
        private readonly ItemDatabase _db;
        private readonly SpawnerEngine _engine;
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _watchdogTimer;
        private readonly ObservableCollection<QueueItem> _queue = new ObservableCollection<QueueItem>();

        private string _activeCategory = ItemDatabase.CatAll;
        private bool _sendToStash;
        private bool _isBusy;

        // UI Controls
        private Border _statusBadge;
        private TextBlock _statusDot;
        private TextBlock _statusText;
        private Button _btnAttach;
        private Button _btnAdmin;

        private ListBox _categoryList;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private TextBlock _resultsCountText;
        private ListBox _itemList;

        private TextBox _selectedIdBox;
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
        private TextBlock _logStatusText;
        private Border _logBanner;

        public MainWindow()
        {
            _db = new ItemDatabase();
            _engine = new SpawnerEngine();

            Title = "DL2 Item Spawner — Portable";
            Width = 1140;
            Height = 720;
            MinWidth = 960;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.BgWindow;
            Foreground = Theme.TextPrimary;
            FontFamily = new FontFamily("Segoe UI");

            Resources.MergedDictionaries.Add(Theme.CreateResourceDictionary());
            BuildLayout();

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            _searchTimer.Tick += (s, e) =>
            {
                _searchTimer.Stop();
                RefreshItemList();
            };

            _watchdogTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            _watchdogTimer.Tick += OnWatchdogTick;
            _watchdogTimer.Start();

            RefreshCategories();
            RefreshItemList();
            UpdateDestinationButtons();
            UpdateAttachUi(false, "Disconnected — Launch Dying Light 2 and click Attach");

            Closing += (s, e) =>
            {
                _watchdogTimer.Stop();
                _engine.Dispose();
            };
            Loaded += async (s, e) =>
            {
                // Auto-attempt attach silently if the game is already running
                await Task.Delay(250);
                if (Process.GetProcessesByName(SpawnerEngine.ProcessName).Length > 0)
                    await TryAttachAsync();
            };
        }

        private void BuildLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) });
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
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var logoBadge = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(6),
                Background = Theme.AccentSoft,
                BorderBrush = Theme.Accent,
                BorderThickness = new Thickness(1.2),
                Margin = new Thickness(0, 0, 10, 0),
                Child = new TextBlock
                {
                    Text = "DL2",
                    Foreground = Theme.Accent,
                    FontWeight = FontWeights.ExtraBold,
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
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
                Text = string.Format("Portable • {0:N0} internal item IDs", _db.AllItems.Count),
                FontSize = 11,
                Foreground = Theme.TextSecondary
            });
            titleStack.Children.Add(logoBadge);
            titleStack.Children.Add(titleTextStack);
            Grid.SetColumn(titleStack, 0);
            headerGrid.Children.Add(titleStack);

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

            Grid.SetColumn(rightHeader, 2);
            headerGrid.Children.Add(rightHeader);
            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // ========== MAIN CONTENT ==========
            var body = new Grid { Margin = new Thickness(14, 14, 14, 10) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(195) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });

            // --- LEFT: Categories ---
            var catCard = MakeCard(new Thickness(8));
            var catDock = new DockPanel();
            var catHeader = new TextBlock
            {
                Text = "CATEGORIES",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextSecondary,
                Margin = new Thickness(8, 4, 8, 8)
            };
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

            // --- CENTER: Search + Item Browser ---
            var browserCard = MakeCard(new Thickness(10));
            var browserGrid = new Grid();
            browserGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            browserGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            browserGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Search Box with placeholder
            var searchWrap = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            _searchBox = new TextBox { Padding = new Thickness(10, 8, 30, 8) };
            _searchBox.TextChanged += (s, e) =>
            {
                _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _searchTimer.Stop();
                _searchTimer.Start();
            };
            _searchPlaceholder = new TextBlock
            {
                Text = "Search items (multi-word supported, e.g. katana legend)...",
                Foreground = Theme.TextMuted,
                FontSize = 12,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            var clearSearchBtn = new Button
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
                Margin = new Thickness(0, 0, 4, 0),
                ToolTip = "Clear search"
            };
            clearSearchBtn.Click += (s, e) => { _searchBox.Text = ""; _searchBox.Focus(); };
            searchWrap.Children.Add(_searchBox);
            searchWrap.Children.Add(_searchPlaceholder);
            searchWrap.Children.Add(clearSearchBtn);
            Grid.SetRow(searchWrap, 0);
            browserGrid.Children.Add(searchWrap);

            _resultsCountText = new TextBlock
            {
                FontSize = 11,
                Foreground = Theme.TextSecondary,
                Margin = new Thickness(2, 0, 2, 6)
            };
            Grid.SetRow(_resultsCountText, 1);
            browserGrid.Children.Add(_resultsCountText);

            _itemList = new ListBox
            {
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderBrush,
                BorderThickness = new Thickness(1),
                ItemContainerStyle = (Style)Resources["DarkListItem"],
                ItemTemplate = BuildItemTemplate()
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

            Grid.SetRow(_itemList, 2);
            browserGrid.Children.Add(_itemList);
            browserCard.Child = browserGrid;
            Grid.SetColumn(browserCard, 2);
            body.Children.Add(browserCard);

            // --- RIGHT: Spawn Controls, Queue & Last Spawned ---
            var rightStack = new Grid();
            rightStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            rightStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Card 1: Spawn Action
            var spawnCard = MakeCard(new Thickness(14));
            var sp = new StackPanel();

            sp.Children.Add(MakeSectionLabel("ITEM ID (OR TYPE CUSTOM)"));
            _selectedIdBox = new TextBox
            {
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(9, 8, 9, 8),
                Margin = new Thickness(0, 4, 0, 8)
            };
            _selectedIdBox.KeyDown += async (s, e) =>
            {
                if (e.Key == Key.Enter)
                    await SpawnCurrentAsync();
            };
            sp.Children.Add(_selectedIdBox);

            // Quick utility row: Favorite / Copy / Add to Queue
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
                    SetLog("Copied ID to clipboard: " + _selectedIdBox.Text.Trim(), false, false);
                }
            };
            Grid.SetColumn(_btnCopy, 2);
            utilRow.Children.Add(_btnCopy);

            _btnAddQueue = new Button { Content = "+ Queue", Style = (Style)Resources["SecondaryButton"] };
            _btnAddQueue.Click += (s, e) => AddCurrentToQueue();
            Grid.SetColumn(_btnAddQueue, 4);
            utilRow.Children.Add(_btnAddQueue);
            sp.Children.Add(utilRow);

            // Quantity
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

            // Destination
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

            // Card 2: Spawn Queue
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
            _btnRemoveQueue.Click += (s, e) =>
            {
                var qi = _queueList.SelectedItem as QueueItem;
                if (qi != null) _queue.Remove(qi);
            };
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

            // Card 3: Last Spawned Viewer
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

            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // ========== FOOTER STATUS BAR ==========
            _logBanner = new Border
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
                Text = "Ready. Double-click any item to spawn, or type a custom ID.",
                FontSize = 11.5,
                Foreground = Theme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_logStatusText, 0);
            footerGrid.Children.Add(_logStatusText);

            var tipText = new TextBlock
            {
                Text = "Tip: Double-click item to spawn",
                FontSize = 11,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tipText, 1);
            footerGrid.Children.Add(tipText);

            _logBanner.Child = footerGrid;
            Grid.SetRow(_logBanner, 2);
            root.Children.Add(_logBanner);

            Content = root;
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

        private DataTemplate BuildCategoryTemplate()
        {
            var factory = new FrameworkElementFactory(typeof(DockPanel));
            var nameTb = new FrameworkElementFactory(typeof(TextBlock));
            nameTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("DisplayName"));
            nameTb.SetValue(TextBlock.FontSizeProperty, 12.0);
            nameTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);

            var countTb = new FrameworkElementFactory(typeof(TextBlock));
            countTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Count") { StringFormat = "{0:N0}" });
            countTb.SetValue(TextBlock.FontSizeProperty, 10.5);
            countTb.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            countTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            countTb.SetValue(DockPanel.DockProperty, Dock.Right);

            factory.AppendChild(countTb);
            factory.AppendChild(nameTb);
            return new DataTemplate { VisualTree = factory };
        }

        private DataTemplate BuildItemTemplate()
        {
            var dock = new FrameworkElementFactory(typeof(DockPanel));

            var catTb = new FrameworkElementFactory(typeof(TextBlock));
            catTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Category"));
            catTb.SetValue(TextBlock.FontSizeProperty, 10.5);
            catTb.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            catTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            catTb.SetValue(TextBlock.MarginProperty, new Thickness(8, 0, 2, 0));
            catTb.SetValue(DockPanel.DockProperty, Dock.Right);

            var starTb = new FrameworkElementFactory(typeof(TextBlock));
            starTb.SetValue(TextBlock.FontSizeProperty, 12.0);
            starTb.SetValue(TextBlock.ForegroundProperty, Theme.Accent);
            starTb.SetValue(TextBlock.WidthProperty, 18.0);
            starTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            starTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("IsFavorite")
            {
                Converter = new BoolToStarConverter()
            });
            starTb.SetValue(DockPanel.DockProperty, Dock.Left);

            var nameTb = new FrameworkElementFactory(typeof(TextBlock));
            nameTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
            nameTb.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
            nameTb.SetValue(TextBlock.FontSizeProperty, 12.0);
            nameTb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            nameTb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);

            dock.AppendChild(catTb);
            dock.AppendChild(starTb);
            dock.AppendChild(nameTb);
            return new DataTemplate { VisualTree = dock };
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
            List<ItemEntry> filtered = _db.Filter(_activeCategory, _searchBox.Text);
            _itemList.ItemsSource = filtered;
            _resultsCountText.Text = string.Format("{0:N0} items shown  •  Category: {1}", filtered.Count, _activeCategory);
        }

        private void UpdateDestinationButtons()
        {
            _btnDestInv.Background = !_sendToStash ? Theme.AccentSoft : Theme.BgCard;
            _btnDestInv.BorderBrush = !_sendToStash ? Theme.Accent : Theme.BorderBrush;
            _btnDestInv.Foreground = !_sendToStash ? Theme.Accent : Theme.TextPrimary;

            _btnDestStash.Background = _sendToStash ? Theme.AccentSoft : Theme.BgCard;
            _btnDestStash.BorderBrush = _sendToStash ? Theme.Accent : Theme.BorderBrush;
            _btnDestStash.Foreground = _sendToStash ? Theme.Accent : Theme.TextPrimary;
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
            SetLog((isFav ? "Added to favorites: " : "Removed from favorites: ") + entry.Name, false, false);
        }

        private void AddCurrentToQueue()
        {
            string name = _selectedIdBox.Text.Trim();
            if (name.Length == 0)
            {
                SetLog("Select or type an item ID first.", true, false);
                return;
            }
            int qty = ParseQuantity();
            _queue.Add(new QueueItem { ItemName = name, Quantity = qty, SendToStash = _sendToStash });
            SetLog(string.Format("Queued {0}x {1} → {2}", qty, name, _sendToStash ? "Stash" : "Inventory"), false, false);
        }

        private int ParseQuantity()
        {
            int q;
            if (!int.TryParse(_qtyBox.Text.Trim(), out q) || q < 1)
                q = 1;
            if (q > 999999)
                q = 999999;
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

            if (ok)
                UpdateAttachUi(true, _engine.StatusDetail);
            else
                UpdateAttachUi(false, err, true);
        }

        private async Task SpawnCurrentAsync()
        {
            if (_isBusy) return;

            if (!_engine.IsAttached)
            {
                SetLog("Not attached! Click 'Attach to Game' first.", true, false);
                return;
            }

            string name = _selectedIdBox.Text.Trim();
            if (name.Length == 0)
            {
                SetLog("Enter or select an item ID to spawn.", true, false);
                return;
            }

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

            if (!_engine.IsAttached)
            {
                SetLog("Not attached! Click 'Attach to Game' first.", true, false);
                return;
            }

            _isBusy = true;
            _btnSpawn.IsEnabled = false;
            _btnSpawnQueue.IsEnabled = false;

            int okCount = 0;
            int total = _queue.Count;
            var snapshot = new List<QueueItem>(_queue);

            foreach (QueueItem item in snapshot)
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
            if (isError)
                _logStatusText.Foreground = Theme.StatusRed;
            else if (isWarning)
                _logStatusText.Foreground = Theme.StatusAmber;
            else
                _logStatusText.Foreground = Theme.StatusGreen;
        }

        private void OnWatchdogTick(object sender, EventArgs e)
        {
            if (_engine.IsAttached && !_engine.IsProcessAlive())
            {
                _engine.Detach();
                UpdateAttachUi(false, "Dying Light 2 closed — detached automatically");
            }
        }

        private static void RestartAsAdmin()
        {
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                var psi = new ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                Application.Current.Shutdown();
            }
            catch
            {
                // User cancelled UAC
            }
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
