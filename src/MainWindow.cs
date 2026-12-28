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
using Microsoft.Win32;

namespace DL2ItemSpawner
{
    public sealed class QueueItem
    {
        public string ItemName { get; set; }
        public int Quantity { get; set; }
        public bool SendToStash { get; set; }
        public string Display { get { return string.Format("{0}x  {1}  [{2}]", Quantity, ItemName, SendToStash ? "Stash" : "Inventory"); } }
    }

    public sealed class CategoryRow
    {
        public string Name { get; set; }
        public string DisplayName { get { return Localization.CategoryName(Name); } }
        public int Count { get; set; }
        public string Glyph { get { return Name == ItemDatabase.CatAll ? "❖" : (Name == ItemDatabase.CatFavorites ? "★" : ItemMetadata.GetGlyphForCategory(Name)); } }
        public Brush AccentBrush { get { return Name == ItemDatabase.CatFavorites ? Theme.StatusAmber : Theme.GetCategoryBrush(Name); } }
    }

    public sealed class MainWindow : Window
    {
        private readonly ItemDatabase _db;
        private readonly IconStore _iconStore;
        private readonly AppSettings _settings;
        private readonly SpawnerEngine _engine;
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _armorSearchTimer;
        private readonly DispatcherTimer _watchdogTimer;
        private readonly ObservableCollection<QueueItem> _queue = new ObservableCollection<QueueItem>();

        private bool _needsLanguageModal;

        private string _activeCategory = ItemDatabase.CatAll;
        private ItemRarity? _activeRarity;
        private string _sortMode = "Default";
        private bool _sortAscending;
        private ItemRarity? _armorRarity;
        private bool _sendToStash;
        private bool _isBusy;
        private bool _showingArmorTab;
        private bool _technicalListMode;

        private ImageSource _appIcon;

        // Root overlays: Splash Loader vs Main App vs Language Modal vs Product Tour
        private Grid _splashOverlay;
        private ProgressBar _splashProgress;
        private TextBlock _splashStatus;
        private StackPanel _splashMissingActions;
        private Grid _appShell;
        private Grid _languageModal;
        private TourOverlay _tourOverlay;

        // Tour target containers
        private FrameworkElement _tourCategoriesTarget;
        private FrameworkElement _tourSearchTarget;
        private FrameworkElement _tourInspectorTarget;

        // Localized labels needing live updates
        private Button _btnLang;
        private TextBlock _langLabel;
        private Popup _langPopup;
        private readonly Dictionary<string, Button> _langOptionButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private Button _btnTourHelp;
        private TextBlock _lblCategories;
        private TextBlock _lblInternalId;
        private TextBlock _lblQuantity;
        private TextBlock _lblDestination;
        private TextBlock _lblSpawnQueue;
        private Button _btnQueueRemove;
        private Button _btnQueueClear;
        private TextBlock _lblSelectedSetHeader;
        private TextBlock _lblSortBy;
        private TextBlock _lblStatDur;
        private TextBlock _lblStatPrice;
        private TextBlock _lblStatStack;
        private TextBlock _lblStatRank;
        private TextBlock _lblLastQty;
        private TextBlock _lblLastDur;
        private TextBlock _lblLastPrice;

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
        private TextBlock _pakBadgeText;

        // Items View UI
        private ListBox _categoryList;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private Button _btnSortTrigger;
        private TextBlock _sortTriggerLabel;
        private System.Windows.Shapes.Path _sortArrowPath;
        private Button _btnSortDir;
        private System.Windows.Shapes.Path _sortDirArrow;
        private Popup _sortPopup;
        private readonly Dictionary<string, Button> _sortOptionButtons = new Dictionary<string, Button>();
        private Button _btnViewCards;
        private Button _btnViewList;
        private TextBlock _resultsCountText;
        private ListBox _itemList;
        private readonly Dictionary<string, Button> _rarityChips = new Dictionary<string, Button>();

        // Right Inspector
        private TextBox _selectedIdBox;
        private Border _selectedIconFrame;
        private Image _selectedIconImg;
        private TextBlock _selectedIconGlyph;
        private TextBlock _selectedNameText;
        private TextBlock _selectedMetaText;
        private Border _selectedStatsCard;
        private TextBlock _statDmg;
        private TextBlock _statDur;
        private TextBlock _statPrice;
        private TextBlock _statStack;
        private TextBox _qtyBox;
        private Button _btnDestInv;
        private Button _btnDestStash;
        private Button _btnSpawn;
        private Button _btnFav;
        private Button _btnCopy;
        private Button _btnAddQueue;
        private ListBox _queueList;
        private Button _btnSpawnQueue;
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

        private TextBlock _logStatusText;

        public MainWindow()
        {
            _settings = new AppSettings();
            if (!string.IsNullOrEmpty(_settings.Language))
            {
                Localization.SetLanguage(_settings.Language);
            }
            else
            {
                string detected = Localization.DetectSystemLanguage();
                if (detected != null)
                {
                    Localization.SetLanguage(detected);
                }
                else
                {
                    Localization.SetLanguage("en-US");
                    _needsLanguageModal = true;
                }
            }

            _db = new ItemDatabase();
            _iconStore = new IconStore();
            _engine = new SpawnerEngine();

            Title = "DL2 Item Spawner";
            Width = 1220;
            Height = 760;
            MinWidth = 1000;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.BgMain;
            Foreground = Theme.TextPrimary;
            FontFamily = new FontFamily("Segoe UI");

            _appIcon = LoadEmbeddedIcon();
            if (_appIcon != null) Icon = _appIcon;

            Resources.MergedDictionaries.Add(Theme.CreateResourceDictionary());
            BuildRootLayout();

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            _searchTimer.Tick += (s, e) => { _searchTimer.Stop(); RefreshItemList(); };

            _armorSearchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            _armorSearchTimer.Tick += (s, e) => { _armorSearchTimer.Stop(); RefreshArmorSets(); };

            _watchdogTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            _watchdogTimer.Tick += OnWatchdogTick;
            _watchdogTimer.Start();

            Closing += (s, e) => { _watchdogTimer.Stop(); _engine.Dispose(); };
            Loaded += async (s, e) => await RunStartupDetectionAsync();
        }

        private static ImageSource LoadEmbeddedIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("DL2ItemSpawner.app.ico"))
                {
                    if (s == null) return null;
                    var dec = new IconBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    return dec.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
                }
            }
            catch { return null; }
        }

        private void BuildRootLayout()
        {
            var container = new Grid();
            _appShell = BuildAppShell();
            _appShell.Visibility = Visibility.Collapsed;
            _splashOverlay = BuildSplashOverlay();
            _languageModal = BuildLanguageModal();
            _tourOverlay = new TourOverlay(Resources);

            container.Children.Add(_appShell);
            container.Children.Add(_splashOverlay);
            container.Children.Add(_languageModal);
            container.Children.Add(_tourOverlay);
            Content = container;
        }

        private Grid BuildLanguageModal()
        {
            var overlay = new Grid
            {
                Background = new SolidColorBrush(Color.FromArgb(190, 10, 11, 14)),
                Visibility = Visibility.Collapsed
            };
            var card = new Border
            {
                Width = 360,
                Background = Theme.BgSidebar,
                BorderBrush = Theme.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(24, 22, 24, 20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = Localization.T("lang_modal_title"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 4)
            });
            stack.Children.Add(new TextBlock
            {
                Text = Localization.T("lang_modal_sub"),
                FontSize = 12,
                Foreground = Theme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            });

            var options = new[]
            {
                new Tuple<string, string>("en-US", "English (US)"),
                new Tuple<string, string>("pt-BR", "Português (Brasil)"),
                new Tuple<string, string>("es-ES", "Español")
            };
            foreach (var opt in options)
            {
                string code = opt.Item1;
                var b = new Button
                {
                    Content = opt.Item2,
                    Style = (Style)Resources["SecondaryButton"],
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(14, 10, 14, 10),
                    Margin = new Thickness(0, 0, 0, 8),
                    FontSize = 13
                };
                b.Click += (s, e) =>
                {
                    Localization.SetLanguage(code);
                    _settings.Language = code;
                    _settings.Save();
                    _needsLanguageModal = false;
                    _languageModal.Visibility = Visibility.Collapsed;
                    ApplyLocalization();
                    if (!_settings.OnboardingDone)
                        StartTour();
                };
                stack.Children.Add(b);
            }

            card.Child = stack;
            overlay.Children.Add(card);
            return overlay;
        }

        private void StartTour()
        {
            _showingArmorTab = false;
            UpdateTabStyles();
            UpdateLayout();

            var steps = new[]
            {
                new TourStep { Target = _btnAttach, TitleKey = "tour_1_title", BodyKey = "tour_1_body" },
                new TourStep { Target = _tourCategoriesTarget, TitleKey = "tour_2_title", BodyKey = "tour_2_body" },
                new TourStep { Target = _tourSearchTarget, TitleKey = "tour_3_title", BodyKey = "tour_3_body" },
                new TourStep { Target = _itemList, TitleKey = "tour_4_title", BodyKey = "tour_4_body" },
                new TourStep { Target = _tourInspectorTarget, TitleKey = "tour_5_title", BodyKey = "tour_5_body" }
            };
            _tourOverlay.Start(steps, () =>
            {
                _settings.OnboardingDone = true;
                _settings.Save();
            });
        }

        private void ApplyLocalization()
        {
            _tabItemsBtn.Content = Localization.T("tab_items");
            _tabArmorBtn.Content = string.Format(Localization.T("tab_armor_sets"), _db.ArmorSets.Count);
            _langLabel.Text = Localization.ShortLabel(Localization.CurrentCode);
            foreach (var kv in _langOptionButtons)
            {
                bool active = string.Equals(kv.Key, Localization.CurrentCode, StringComparison.OrdinalIgnoreCase);
                kv.Value.Background = active ? Theme.BgSelected : Brushes.Transparent;
                kv.Value.Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
            }
            _btnTourHelp.ToolTip = Localization.T("tour_help_tip");
            _btnAttach.Content = _engine.IsAttached ? Localization.T("btn_detach") : Localization.T("btn_attach");
            _btnAdmin.Content = Localization.T("btn_run_admin");
            _lblCategories.Text = Localization.T("categories");
            _searchPlaceholder.Text = Localization.T("search_items");
            _armorSearchPlaceholder.Text = Localization.T("search_armor");
            _btnViewCards.Content = Localization.T("view_cards");
            _btnViewList.Content = Localization.T("view_list");
            _lblInternalId.Text = Localization.T("internal_id");
            _lblQuantity.Text = Localization.T("quantity");
            _lblDestination.Text = Localization.T("destination");
            _btnDestInv.Content = Localization.T("dest_inventory");
            _btnDestStash.Content = Localization.T("dest_stash");
            _btnArmorDestInv.Content = Localization.T("dest_inventory");
            _btnArmorDestStash.Content = Localization.T("dest_stash");
            _btnSpawn.Content = Localization.T("btn_spawn");
            _btnCopy.Content = Localization.T("btn_copy");
            _btnAddQueue.Content = Localization.T("btn_queue");
            _lblSpawnQueue.Text = Localization.T("spawn_queue");
            _btnSpawnQueue.Content = Localization.T("btn_spawn_all");
            _btnQueueRemove.Content = Localization.T("btn_remove");
            _btnQueueClear.Content = Localization.T("btn_clear");
            _lblSelectedSetHeader.Text = Localization.T("selected_set");
            _lblSortBy.Text = Localization.T("sort_by");
            _btnLang.ToolTip = Localization.T("tip_language");
            _btnSortDir.ToolTip = Localization.T("tip_sort_dir");
            _lblStatDur.Text = Localization.T("stat_dur");
            _lblStatPrice.Text = Localization.T("stat_price");
            _lblStatStack.Text = Localization.T("stat_stack");
            _lblStatRank.Text = Localization.T("stat_rank");
            _lblLastQty.Text = Localization.T("last_qty");
            _lblLastDur.Text = Localization.T("last_dur");
            _lblLastPrice.Text = Localization.T("last_price");
            _pakBadgeText.Text = _db.PakLoaded
                ? (_db.LoadedIconsCount > 0
                    ? string.Format(Localization.T("pak_loaded_icons"), _db.PakMatchedCount, _db.LoadedIconsCount)
                    : string.Format(Localization.T("pak_loaded"), _db.PakMatchedCount))
                : Localization.T("list_only");
            _btnViewCards.ToolTip = _db.PakLoaded ? Localization.T("tip_card_view") : Localization.T("tip_requires_pak");
            foreach (var kv in _rarityChips)
                kv.Value.Content = Localization.RarityName(kv.Key);
            foreach (var kv in _armorRarityChips)
                kv.Value.Content = Localization.RarityName(kv.Key);
            if (_selectedSet == null)
            {
                _selectedSetTitle.Text = Localization.T("select_set");
                _selectedSetMeta.Text = Localization.T("select_set_tip");
                _btnSpawnSet.Content = Localization.T("btn_spawn_set");
            }
            else
            {
                _btnSpawnSet.Content = string.Format(Localization.T("btn_spawn_set_cnt"), _selectedSet.Pieces.Count);
            }
            if (_itemList.SelectedItem == null)
            {
                _selectedNameText.Text = Localization.T("select_item");
                _selectedMetaText.Text = Localization.T("dbl_click_tip");
            }
            RefreshCategories();
            UpdateSortUi();
            RefreshItemList();
            RefreshArmorSets();
            UpdateFavButton(_itemList.SelectedItem as ItemEntry);
            UpdateAttachUi(_engine.IsAttached, null, false);
        }

        private Grid BuildSplashOverlay()
        {
            var overlay = new Grid { Background = Theme.BgRail };
            var card = new Border
            {
                Width = 440,
                Background = Theme.BgSidebar,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(32, 30, 32, 28),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
            if (_appIcon != null)
            {
                stack.Children.Add(new Border
                {
                    Width = 72,
                    Height = 72,
                    CornerRadius = new CornerRadius(14),
                    ClipToBounds = true,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 16),
                    Child = new Image { Source = _appIcon, Stretch = Stretch.UniformToFill }
                });
            }

            stack.Children.Add(new TextBlock
            {
                Text = "DL2 Item Spawner",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            stack.Children.Add(new TextBlock
            {
                Text = Localization.T("splash_looking"),
                FontSize = 12,
                Foreground = Theme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 20)
            });

            _splashProgress = new ProgressBar { Value = 0, Maximum = 100, Margin = new Thickness(0, 0, 0, 10) };
            stack.Children.Add(_splashProgress);

            _splashStatus = new TextBlock
            {
                Text = "Searching for data0.pak...",
                FontSize = 11.5,
                Foreground = Theme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            stack.Children.Add(_splashStatus);

            _splashMissingActions = new StackPanel
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 20, 0, 0)
            };

            var warnBox = new Border
            {
                Background = Theme.StatusAmberBg,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 14),
                Child = new TextBlock
                {
                    Text = "data0.pak was not found. Pick it manually for item stats, or open the plain ID list.",
                    FontSize = 11.5,
                    Foreground = Theme.StatusAmber,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            _splashMissingActions.Children.Add(warnBox);

            var btnBrowse = new Button
            {
                Content = "Browse data0.pak...",
                Style = (Style)Resources["PrimaryButton"],
                Margin = new Thickness(0, 0, 0, 8)
            };
            btnBrowse.Click += async (s, e) => await BrowseAndLoadPakAsync();
            _splashMissingActions.Children.Add(btnBrowse);

            var btnBasic = new Button
            {
                Content = "Open ID List Only",
                Style = (Style)Resources["SecondaryButton"],
                Padding = new Thickness(12, 9, 12, 9)
            };
            btnBasic.Click += (s, e) => EnterMainApp(false);
            _splashMissingActions.Children.Add(btnBasic);

            stack.Children.Add(_splashMissingActions);
            card.Child = stack;
            overlay.Children.Add(card);
            return overlay;
        }

        private async Task RunStartupDetectionAsync()
        {
            _splashMissingActions.Visibility = Visibility.Collapsed;
            _splashProgress.IsIndeterminate = true;
            _splashStatus.Text = "Searching Steam / Epic / running game for data0.pak...";

            string pakPath = await Task.Run(() => PakDataLoader.AutoDetectDataPak());
            if (string.IsNullOrEmpty(pakPath))
            {
                _splashProgress.IsIndeterminate = false;
                _splashProgress.Value = 0;
                _splashStatus.Text = "data0.pak not detected";
                _splashMissingActions.Visibility = Visibility.Visible;
                return;
            }

            await LoadPakAndEnterAsync(pakPath);
        }

        private async Task BrowseAndLoadPakAsync()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Dying Light 2 data0.pak",
                Filter = "Dying Light 2 PAK (data0.pak)|data0.pak|All PAK files (*.pak)|*.pak",
                CheckFileExists = true
            };
            if (dlg.ShowDialog(this) == true)
                await LoadPakAndEnterAsync(dlg.FileName);
        }

        private async Task LoadPakAndEnterAsync(string pakPath)
        {
            _splashMissingActions.Visibility = Visibility.Collapsed;
            _splashProgress.IsIndeterminate = false;
            _splashProgress.Value = 0;
            _splashStatus.Text = "Opening " + Path.GetFileName(pakPath) + "...";

            PakLoadResult res = await Task.Run(() =>
                PakDataLoader.LoadFromPak(pakPath, (cur, total, fileName) =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _splashProgress.Maximum = total;
                        _splashProgress.Value = cur;
                        _splashStatus.Text = string.Format(Localization.T("splash_reading"), fileName, cur, total);
                    }));
                }));

            if (res.Found)
            {
                _db.ApplyPakMetadata(res);
                _db.ApplyIcons(_iconStore);
                _splashProgress.Value = _splashProgress.Maximum;
                _splashStatus.Text = string.Format(Localization.T("splash_loaded"), _db.PakMatchedCount);
                await Task.Delay(220);
                EnterMainApp(true);
            }
            else
            {
                _splashStatus.Text = "Failed to read data0.pak: " + res.Error;
                _splashMissingActions.Visibility = Visibility.Visible;
            }
        }

        private void EnterMainApp(bool pakLoaded)
        {
            _technicalListMode = !pakLoaded;
            _splashOverlay.Visibility = Visibility.Collapsed;
            _appShell.Visibility = Visibility.Visible;

            if (pakLoaded)
            {
                _pakBadgeText.Text = _db.LoadedIconsCount > 0
                    ? string.Format("data0.pak ({0:N0} items, {1:N0} icons)", _db.PakMatchedCount, _db.LoadedIconsCount)
                    : string.Format("data0.pak ({0:N0} items)", _db.PakMatchedCount);
                _pakBadgeText.Foreground = Theme.TextMuted;
                _btnViewCards.IsEnabled = true;
                _btnViewCards.ToolTip = "Card view";
            }
            else
            {
                _db.ApplyIcons(_iconStore);
                _pakBadgeText.Text = "List only";
                _pakBadgeText.Foreground = Theme.StatusAmber;
                _btnViewCards.IsEnabled = false;
                _btnViewCards.ToolTip = "Requires data0.pak";
            }

            RefreshCategories();
            UpdateViewModeUi();
            ApplyLocalization();
            UpdateRarityChipStyles();
            UpdateArmorRarityChipStyles();
            UpdateDestinationButtons();
            UpdateTabStyles();
            UpdateAttachUi(false, Localization.T("status_ready"));

            if (Process.GetProcessesByName(SpawnerEngine.ProcessName).Length > 0)
            {
                var _ = TryAttachAsync();
            }

            // First-run flow: Language modal (only if OS locale unsupported) -> Spotlight tour
            if (_needsLanguageModal)
            {
                _languageModal.Visibility = Visibility.Visible;
            }
            else if (!_settings.OnboardingDone)
            {
                Dispatcher.BeginInvoke(new Action(StartTour), DispatcherPriority.Background);
            }
        }

        private Grid BuildAppShell()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });

            // ========== HEADER (Discord Rail) ==========
            var header = new Border
            {
                Background = Theme.BgRail,
                BorderBrush = Theme.Divider,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 0, 14, 0)
            };

            var hg = new Grid();
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
            if (_appIcon != null)
            {
                brand.Children.Add(new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(6), ClipToBounds = true, Margin = new Thickness(0, 0, 9, 0),
                    Child = new Image { Source = _appIcon, Stretch = Stretch.UniformToFill }
                });
            }
            brand.Children.Add(new TextBlock { Text = "DL2 Item Spawner", FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(brand, 0);
            hg.Children.Add(brand);

            var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _tabItemsBtn = new Button { Content = "Items", Style = (Style)Resources["GhostButton"], FontSize = 13, Padding = new Thickness(12, 6, 12, 6) };
            _tabItemsBtn.Click += (s, e) => { _showingArmorTab = false; UpdateTabStyles(); };
            _tabArmorBtn = new Button { Content = string.Format("Armor Sets ({0})", _db.ArmorSets.Count), Style = (Style)Resources["GhostButton"], FontSize = 13, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(4, 0, 0, 0) };
            _tabArmorBtn.Click += (s, e) => { _showingArmorTab = true; UpdateTabStyles(); };
            nav.Children.Add(_tabItemsBtn);
            nav.Children.Add(_tabArmorBtn);
            Grid.SetColumn(nav, 1);
            hg.Children.Add(nav);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var langContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _langLabel = new TextBlock
            {
                Text = Localization.ShortLabel(Localization.CurrentCode),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            var langArrow = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 0 0 L 3.5 3.5 L 7 0"),
                Stroke = Theme.TextMuted,
                StrokeThickness = 1.4,
                VerticalAlignment = VerticalAlignment.Center
            };
            langContent.Children.Add(_langLabel);
            langContent.Children.Add(langArrow);

            _btnLang = new Button
            {
                Content = langContent,
                Style = (Style)Resources["GhostButton"],
                Padding = new Thickness(9, 5, 8, 5),
                Margin = new Thickness(0, 0, 4, 0),
                ToolTip = Localization.T("tip_language")
            };
            _btnLang.Click += (s, e) => _langPopup.IsOpen = !_langPopup.IsOpen;

            _langPopup = new Popup
            {
                PlacementTarget = _btnLang,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                PopupAnimation = PopupAnimation.Slide
            };
            var langPopupBorder = new Border
            {
                Background = Theme.BgRail,
                BorderBrush = Theme.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(5),
                Margin = new Thickness(0, 4, 0, 0),
                MinWidth = 165
            };
            var langPopupStack = new StackPanel();
            foreach (var opt in new[]
            {
                new Tuple<string, string>("en-US", "English (US)"),
                new Tuple<string, string>("pt-BR", "Português (Brasil)"),
                new Tuple<string, string>("es-ES", "Español")
            })
            {
                string code = opt.Item1;
                var lb = new Button
                {
                    Content = opt.Item2,
                    Style = (Style)Resources["GhostButton"],
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 1, 0, 1),
                    FontSize = 12
                };
                lb.Click += (s, e) =>
                {
                    Localization.SetLanguage(code);
                    _settings.Language = code;
                    _settings.Save();
                    _langPopup.IsOpen = false;
                    ApplyLocalization();
                };
                _langOptionButtons[code] = lb;
                langPopupStack.Children.Add(lb);
            }
            langPopupBorder.Child = langPopupStack;
            _langPopup.Child = langPopupBorder;

            right.Children.Add(_btnLang);

            _btnTourHelp = new Button
            {
                Content = "?",
                Style = (Style)Resources["GhostButton"],
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = Localization.T("tour_help_tip")
            };
            _btnTourHelp.Click += (s, e) => StartTour();
            right.Children.Add(_btnTourHelp);

            _statusBadge = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0) };
            var si = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusDot = new TextBlock { Text = "●", FontSize = 9, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _statusText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            si.Children.Add(_statusDot); si.Children.Add(_statusText);
            _statusBadge.Child = si;
            right.Children.Add(_statusBadge);

            _btnAdmin = new Button { Content = "Run as Admin", Style = (Style)Resources["SecondaryButton"], Margin = new Thickness(0, 0, 6, 0), Visibility = Visibility.Collapsed };
            _btnAdmin.Click += (s, e) => RestartAsAdmin();
            right.Children.Add(_btnAdmin);

            _btnAttach = new Button { Content = "Attach", Style = (Style)Resources["PrimaryButton"], Padding = new Thickness(14, 6, 14, 6), FontSize = 12 };
            _btnAttach.Click += async (s, e) =>
            {
                if (_engine.IsAttached)
                {
                    _engine.Detach();
                    UpdateAttachUi(false, "Detached");
                }
                else await TryAttachAsync();
            };
            right.Children.Add(_btnAttach);

            Grid.SetColumn(right, 3);
            hg.Children.Add(right);
            header.Child = hg;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // ========== CONTENT ==========
            var contentHost = new Grid();
            _itemsView = BuildItemsView();
            _armorView = BuildArmorSetsView();
            contentHost.Children.Add(_itemsView);
            contentHost.Children.Add(_armorView);
            Grid.SetRow(contentHost, 1);
            root.Children.Add(contentHost);

            // ========== FOOTER ==========
            var footer = new Border { Background = Theme.BgRail, BorderBrush = Theme.Divider, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(14, 0, 14, 0) };
            var fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _logStatusText = new TextBlock { FontSize = 11.5, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_logStatusText, 0);
            fg.Children.Add(_logStatusText);

            _pakBadgeText = new TextBlock { FontSize = 11, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_pakBadgeText, 1);
            fg.Children.Add(_pakBadgeText);

            footer.Child = fg;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            return root;
        }

        private Grid BuildItemsView()
        {
            var body = new Grid { Background = Theme.BgMain };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });

            // LEFT SIDEBAR (Discord channel list style)
            var sidebar = new Border { Background = Theme.BgSidebar, BorderBrush = Theme.Divider, BorderThickness = new Thickness(0, 0, 1, 0) };
            _tourCategoriesTarget = sidebar;
            var catDock = new DockPanel();
            _lblCategories = new TextBlock
            {
                Text = Localization.T("categories"),
                FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted,
                Margin = new Thickness(14, 14, 14, 6)
            };
            DockPanel.SetDock(_lblCategories, Dock.Top);
            catDock.Children.Add(_lblCategories);

            _categoryList = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 0, 4, 10),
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
            sidebar.Child = catDock;
            Grid.SetColumn(sidebar, 0);
            body.Children.Add(sidebar);

            // CENTER: Main Workspace
            var main = new Grid { Margin = new Thickness(16, 14, 16, 12) };
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Search + Sort + View Toggle
            var topBar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            _tourSearchTarget = topBar;
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var searchWrap = new Grid();
            _searchBox = new TextBox { Height = 34, Padding = new Thickness(10, 0, 28, 0), VerticalContentAlignment = VerticalAlignment.Center };
            _searchBox.TextChanged += (s, e) =>
            {
                _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _searchTimer.Stop();
                _searchTimer.Start();
            };
            _searchPlaceholder = new TextBlock
            {
                Text = "Search items...",
                Foreground = Theme.TextMuted,
                FontSize = 12.5,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(11, 0, 0, 0)
            };
            var clearBtn = new Button
            {
                Content = "×", Width = 24, Height = 24, Background = Brushes.Transparent, Foreground = Theme.TextMuted,
                BorderThickness = new Thickness(0), FontSize = 15, Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0)
            };
            clearBtn.Click += (s, e) => { _searchBox.Text = ""; _searchBox.Focus(); };
            searchWrap.Children.Add(_searchBox);
            searchWrap.Children.Add(_searchPlaceholder);
            searchWrap.Children.Add(clearBtn);
            Grid.SetColumn(searchWrap, 0);
            topBar.Children.Add(searchWrap);

            // Interactive Sort Popup + Direction Toggle Arrow
            var sortBar = new Border { Background = Theme.BgRail, CornerRadius = new CornerRadius(4), Height = 34 };
            var sortBarStack = new StackPanel { Orientation = Orientation.Horizontal };

            var sortTriggerContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _sortTriggerLabel = new TextBlock { Text = "Sort: Default", FontSize = 12, Foreground = Theme.TextPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            _sortArrowPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 0 0 L 4 4 L 8 0"),
                Stroke = Theme.TextMuted,
                StrokeThickness = 1.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            sortTriggerContent.Children.Add(_sortTriggerLabel);
            sortTriggerContent.Children.Add(_sortArrowPath);

            _btnSortTrigger = new Button
            {
                Content = sortTriggerContent,
                Style = (Style)Resources["GhostButton"],
                Padding = new Thickness(10, 4, 8, 4),
                Height = 34
            };
            _btnSortTrigger.Click += (s, e) => _sortPopup.IsOpen = !_sortPopup.IsOpen;

            _sortDirArrow = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 4 0 L 4 9 M 1 6 L 4 9 L 7 6"),
                Stroke = Theme.TextSecondary,
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 9,
                Height = 10,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _btnSortDir = new Button
            {
                Content = _sortDirArrow,
                Style = (Style)Resources["GhostButton"],
                Width = 30,
                Height = 34,
                Padding = new Thickness(0),
                ToolTip = "Toggle ascending / descending"
            };
            _btnSortDir.Click += (s, e) =>
            {
                if (_sortMode == "Default") _sortMode = "Name";
                _sortAscending = !_sortAscending;
                UpdateSortUi();
                RefreshItemList();
            };

            sortBarStack.Children.Add(_btnSortTrigger);
            sortBarStack.Children.Add(new Border { Width = 1, Background = Theme.Divider, Margin = new Thickness(0, 7, 0, 7) });
            sortBarStack.Children.Add(_btnSortDir);
            sortBar.Child = sortBarStack;

            _sortPopup = new Popup
            {
                PlacementTarget = sortBar,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                PopupAnimation = PopupAnimation.Slide
            };
            var popupBorder = new Border
            {
                Background = Theme.BgRail,
                BorderBrush = Theme.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(5),
                Margin = new Thickness(0, 4, 0, 0),
                MinWidth = 170
            };
            var popupStack = new StackPanel();
            _lblSortBy = new TextBlock { Text = Localization.T("sort_by"), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted, Margin = new Thickness(8, 3, 8, 5) };
            popupStack.Children.Add(_lblSortBy);
            foreach (string opt in new[] { "Default", "Name", "Rarity", "Tier", "Durability", "Price", "Stack" })
            {
                string mode = opt;
                var btn = new Button
                {
                    Content = mode,
                    Style = (Style)Resources["GhostButton"],
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 1, 0, 1),
                    FontSize = 12
                };
                btn.Click += (s, e) =>
                {
                    if (_sortMode == mode && mode != "Default")
                        _sortAscending = !_sortAscending;
                    else
                    {
                        _sortMode = mode;
                        _sortAscending = (mode == "Name");
                    }
                    UpdateSortUi();
                    RefreshItemList();
                    _sortPopup.IsOpen = false;
                };
                _sortOptionButtons[mode] = btn;
                popupStack.Children.Add(btn);
            }
            popupBorder.Child = popupStack;
            _sortPopup.Child = popupBorder;

            Grid.SetColumn(sortBar, 2);
            topBar.Children.Add(sortBar);

            // Cards vs List toggle
            var viewToggle = new Border { Background = Theme.BgRail, CornerRadius = new CornerRadius(4), Padding = new Thickness(2), Height = 34 };
            var vtStack = new StackPanel { Orientation = Orientation.Horizontal };
            _btnViewCards = new Button { Content = "Cards", Style = (Style)Resources["GhostButton"], Padding = new Thickness(10, 4, 10, 4), FontSize = 11.5 };
            _btnViewCards.Click += (s, e) => { if (_db.PakLoaded) { _technicalListMode = false; UpdateViewModeUi(); } };
            _btnViewList = new Button { Content = "List", Style = (Style)Resources["GhostButton"], Padding = new Thickness(10, 4, 10, 4), FontSize = 11.5 };
            _btnViewList.Click += (s, e) => { _technicalListMode = true; UpdateViewModeUi(); };
            vtStack.Children.Add(_btnViewCards);
            vtStack.Children.Add(_btnViewList);
            viewToggle.Child = vtStack;
            Grid.SetColumn(viewToggle, 4);
            topBar.Children.Add(viewToggle);

            Grid.SetRow(topBar, 0);
            main.Children.Add(topBar);

            // Rarity filter pills
            var rarityWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var opt in new[]
            {
                new Tuple<string, ItemRarity?>("All", null),
                new Tuple<string, ItemRarity?>("Exotic", ItemRarity.Exotic),
                new Tuple<string, ItemRarity?>("Legendary", ItemRarity.Legendary),
                new Tuple<string, ItemRarity?>("Artifact", ItemRarity.Artifact),
                new Tuple<string, ItemRarity?>("Unique", ItemRarity.Unique),
                new Tuple<string, ItemRarity?>("Rare", ItemRarity.Rare),
                new Tuple<string, ItemRarity?>("Uncommon", ItemRarity.Uncommon),
                new Tuple<string, ItemRarity?>("Common", ItemRarity.Common)
            })
            {
                string key = opt.Item1;
                ItemRarity? val = opt.Item2;
                var chip = new Button { Content = key, Style = (Style)Resources["GhostButton"], Margin = new Thickness(0, 0, 4, 2), FontSize = 11.5 };
                chip.Click += (s, e) => { _activeRarity = val; UpdateRarityChipStyles(); RefreshItemList(); };
                _rarityChips[key] = chip;
                rarityWrap.Children.Add(chip);
            }
            Grid.SetRow(rarityWrap, 1);
            main.Children.Add(rarityWrap);

            _resultsCountText = new TextBlock { FontSize = 11, Foreground = Theme.TextMuted, Margin = new Thickness(2, 0, 0, 6) };
            Grid.SetRow(_resultsCountText, 2);
            main.Children.Add(_resultsCountText);

            _itemList = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ItemContainerStyle = (Style)Resources["DarkListItem"]
            };
            VirtualizingPanel.SetIsVirtualizing(_itemList, true);
            VirtualizingPanel.SetVirtualizationMode(_itemList, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_itemList, true);
            ScrollViewer.SetHorizontalScrollBarVisibility(_itemList, ScrollBarVisibility.Disabled);

            _itemList.SelectionChanged += (s, e) => UpdateSelectedInspector(_itemList.SelectedItem as ItemEntry);
            _itemList.MouseDoubleClick += async (s, e) =>
            {
                var entry = _itemList.SelectedItem as ItemEntry;
                if (entry != null) { _selectedIdBox.Text = entry.Name; await SpawnCurrentAsync(); }
            };
            Grid.SetRow(_itemList, 3);
            main.Children.Add(_itemList);

            Grid.SetColumn(main, 1);
            body.Children.Add(main);

            // RIGHT INSPECTOR (Discord member sidebar style)
            var inspector = new Border { Background = Theme.BgSidebar, BorderBrush = Theme.Divider, BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(16, 14, 16, 14) };
            _tourInspectorTarget = inspector;
            var ig = new Grid();
            ig.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ig.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            ig.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var sp = new StackPanel();
            var selHeader = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            selHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            selHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _selectedIconFrame = new Border
            {
                Width = 44, Height = 44, CornerRadius = new CornerRadius(6),
                Background = Theme.BgRail, Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var iconStack = new Grid();
            _selectedIconGlyph = new TextBlock { Text = "❖", FontSize = 18, Foreground = Theme.TextMuted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _selectedIconImg = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(4), Visibility = Visibility.Collapsed };
            iconStack.Children.Add(_selectedIconGlyph);
            iconStack.Children.Add(_selectedIconImg);
            _selectedIconFrame.Child = iconStack;
            Grid.SetColumn(_selectedIconFrame, 0);
            selHeader.Children.Add(_selectedIconFrame);

            var selTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _selectedNameText = new TextBlock { Text = "Select an item", FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis };
            _selectedMetaText = new TextBlock { Text = "Double-click any item to spawn", FontSize = 11.5, Foreground = Theme.TextMuted, Margin = new Thickness(0, 2, 0, 0) };
            selTxt.Children.Add(_selectedNameText);
            selTxt.Children.Add(_selectedMetaText);
            Grid.SetColumn(selTxt, 1);
            selHeader.Children.Add(selTxt);
            sp.Children.Add(selHeader);

            // Real data0.pak stats card
            _selectedStatsCard = new Border
            {
                Background = Theme.BgRail,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };
            var stGrid = new Grid();
            stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _statDur = AddMiniStat(stGrid, 0, "DUR", "-", out _lblStatDur);
            _statPrice = AddMiniStat(stGrid, 1, "PRICE", "-", out _lblStatPrice);
            _statStack = AddMiniStat(stGrid, 2, "STACK", "-", out _lblStatStack);
            _statDmg = AddMiniStat(stGrid, 3, "RANK", "-", out _lblStatRank);
            _selectedStatsCard.Child = stGrid;
            sp.Children.Add(_selectedStatsCard);

            _lblInternalId = MakeLabel(Localization.T("internal_id"));
            sp.Children.Add(_lblInternalId);
            _selectedIdBox = new TextBox { FontFamily = new FontFamily("Consolas"), FontSize = 12, Height = 34, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 4, 0, 8), VerticalContentAlignment = VerticalAlignment.Center };
            _selectedIdBox.KeyDown += async (s, e) => { if (e.Key == Key.Enter) await SpawnCurrentAsync(); };
            sp.Children.Add(_selectedIdBox);

            var utilRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _btnFav = new Button { Content = "☆ Fav", Style = (Style)Resources["SecondaryButton"] };
            _btnFav.Click += (s, e) => ToggleFavoriteSelected();
            Grid.SetColumn(_btnFav, 0); utilRow.Children.Add(_btnFav);
            _btnCopy = new Button { Content = "Copy", Style = (Style)Resources["SecondaryButton"] };
            _btnCopy.Click += (s, e) => { if (!string.IsNullOrWhiteSpace(_selectedIdBox.Text)) { Clipboard.SetText(_selectedIdBox.Text.Trim()); SetLog("Copied ID to clipboard", false, false); } };
            Grid.SetColumn(_btnCopy, 2); utilRow.Children.Add(_btnCopy);
            _btnAddQueue = new Button { Content = "+ Queue", Style = (Style)Resources["SecondaryButton"] };
            _btnAddQueue.Click += (s, e) => AddCurrentToQueue();
            Grid.SetColumn(_btnAddQueue, 4); utilRow.Children.Add(_btnAddQueue);
            sp.Children.Add(utilRow);

            _lblQuantity = MakeLabel(Localization.T("quantity"));
            sp.Children.Add(_lblQuantity);
            _qtyBox = new TextBox { Text = "1", FontFamily = new FontFamily("Consolas"), FontSize = 13, Height = 34, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 4, 0, 6), VerticalContentAlignment = VerticalAlignment.Center };
            sp.Children.Add(_qtyBox);

            var presets = new UniformGrid { Columns = 6, Margin = new Thickness(0, 0, 0, 12) };
            foreach (int q in new[] { 1, 5, 10, 50, 99, 999 })
            {
                int val = q;
                var b = new Button { Content = val.ToString(), Style = (Style)Resources["GhostButton"], FontSize = 11, Padding = new Thickness(2, 4, 2, 4) };
                b.Click += (s, e) => _qtyBox.Text = val.ToString();
                presets.Children.Add(b);
            }
            sp.Children.Add(presets);

            _lblDestination = MakeLabel(Localization.T("destination"));
            sp.Children.Add(_lblDestination);
            var dest = new Grid { Margin = new Thickness(0, 4, 0, 14) };
            dest.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dest.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            dest.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _btnDestInv = new Button { Content = "Inventory", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 7, 8, 7) };
            _btnDestInv.Click += (s, e) => { _sendToStash = false; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnDestInv, 0); dest.Children.Add(_btnDestInv);
            _btnDestStash = new Button { Content = "Stash", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 7, 8, 7) };
            _btnDestStash.Click += (s, e) => { _sendToStash = true; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnDestStash, 2); dest.Children.Add(_btnDestStash);
            sp.Children.Add(dest);

            _btnSpawn = new Button { Content = "Spawn Item", Style = (Style)Resources["PrimaryButton"], Height = 40 };
            _btnSpawn.Click += async (s, e) => await SpawnCurrentAsync();
            sp.Children.Add(_btnSpawn);
            Grid.SetRow(sp, 0);
            ig.Children.Add(sp);

            // Queue section
            var qWrap = new Grid { Margin = new Thickness(0, 14, 0, 12) };
            qWrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            qWrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            qWrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _lblSpawnQueue = MakeLabel(Localization.T("spawn_queue"));
            _lblSpawnQueue.Margin = new Thickness(0, 0, 0, 6);
            Grid.SetRow(_lblSpawnQueue, 0); qWrap.Children.Add(_lblSpawnQueue);

            _queueList = new ListBox
            {
                ItemsSource = _queue, DisplayMemberPath = "Display",
                Background = Theme.BgRail, BorderThickness = new Thickness(0),
                ItemContainerStyle = (Style)Resources["DarkListItem"],
                FontSize = 11, FontFamily = new FontFamily("Consolas")
            };
            Grid.SetRow(_queueList, 1); qWrap.Children.Add(_queueList);

            var qBtns = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            qBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            qBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            qBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            qBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            qBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });
            _btnSpawnQueue = new Button { Content = "Spawn All", Style = (Style)Resources["PrimaryButton"], Padding = new Thickness(6, 5, 6, 5), FontSize = 11.5 };
            _btnSpawnQueue.Click += async (s, e) => await SpawnQueueAsync();
            Grid.SetColumn(_btnSpawnQueue, 0); qBtns.Children.Add(_btnSpawnQueue);
            _btnQueueRemove = new Button { Content = Localization.T("btn_remove"), Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(6, 5, 6, 5), FontSize = 11.5 };
            _btnQueueRemove.Click += (s, e) => { var qi = _queueList.SelectedItem as QueueItem; if (qi != null) _queue.Remove(qi); };
            Grid.SetColumn(_btnQueueRemove, 2); qBtns.Children.Add(_btnQueueRemove);
            _btnQueueClear = new Button { Content = Localization.T("btn_clear"), Style = (Style)Resources["GhostButton"], Padding = new Thickness(6, 5, 6, 5), FontSize = 11.5 };
            _btnQueueClear.Click += (s, e) => _queue.Clear();
            Grid.SetColumn(_btnQueueClear, 4); qBtns.Children.Add(_btnQueueClear);
            Grid.SetRow(qBtns, 2); qWrap.Children.Add(qBtns);
            Grid.SetRow(qWrap, 1);
            ig.Children.Add(qWrap);

            // Last spawned compact readout
            var lastBox = new Border { Background = Theme.BgRail, CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8, 10, 8) };
            var lGrid = new Grid();
            lGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            lGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            lGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _lastAmountText = AddMiniStat(lGrid, 0, "LAST QTY", "-", out _lblLastQty);
            _lastDurabilityText = AddMiniStat(lGrid, 1, "LAST DUR", "-", out _lblLastDur);
            _lastPriceText = AddMiniStat(lGrid, 2, "LAST PRICE", "-", out _lblLastPrice);
            lastBox.Child = lGrid;
            Grid.SetRow(lastBox, 2);
            ig.Children.Add(lastBox);

            inspector.Child = ig;
            Grid.SetColumn(inspector, 2);
            body.Children.Add(inspector);
            return body;
        }

        private Grid BuildArmorSetsView()
        {
            var body = new Grid { Background = Theme.BgMain, Visibility = Visibility.Collapsed };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(390) });

            var left = new Grid { Margin = new Thickness(16, 14, 16, 12) };
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var sw = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            _armorSearchBox = new TextBox { Height = 34, Padding = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center };
            _armorSearchBox.TextChanged += (s, e) =>
            {
                _armorSearchPlaceholder.Visibility = string.IsNullOrEmpty(_armorSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _armorSearchTimer.Stop();
                _armorSearchTimer.Start();
            };
            _armorSearchPlaceholder = new TextBlock { Text = "Search armor sets (Healer, Ranger, Blackout, Army...)", Foreground = Theme.TextMuted, FontSize = 12.5, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) };
            sw.Children.Add(_armorSearchBox); sw.Children.Add(_armorSearchPlaceholder);
            Grid.SetRow(sw, 0); left.Children.Add(sw);

            var rWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var o in new[]
            {
                new Tuple<string, ItemRarity?>("All", null),
                new Tuple<string, ItemRarity?>("Artifact", ItemRarity.Artifact),
                new Tuple<string, ItemRarity?>("Unique", ItemRarity.Unique),
                new Tuple<string, ItemRarity?>("Rare", ItemRarity.Rare),
                new Tuple<string, ItemRarity?>("Uncommon", ItemRarity.Uncommon),
                new Tuple<string, ItemRarity?>("Common", ItemRarity.Common),
                new Tuple<string, ItemRarity?>("Base", ItemRarity.None)
            })
            {
                string k = o.Item1;
                ItemRarity? v = o.Item2;
                var chip = new Button { Content = k, Style = (Style)Resources["GhostButton"], Margin = new Thickness(0, 0, 4, 2), FontSize = 11.5 };
                chip.Click += (s, e) => { _armorRarity = v; UpdateArmorRarityChipStyles(); RefreshArmorSets(); };
                _armorRarityChips[k] = chip;
                rWrap.Children.Add(chip);
            }
            Grid.SetRow(rWrap, 1); left.Children.Add(rWrap);

            _armorCountText = new TextBlock { FontSize = 11, Foreground = Theme.TextMuted, Margin = new Thickness(2, 0, 0, 6) };
            Grid.SetRow(_armorCountText, 2); left.Children.Add(_armorCountText);

            _armorSetList = new ListBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                ItemContainerStyle = (Style)Resources["DarkListItem"],
                ItemTemplate = BuildArmorSetTemplate()
            };
            _armorSetList.SelectionChanged += (s, e) => { _selectedSet = _armorSetList.SelectedItem as ArmorSetGroup; RenderSelectedArmorSet(); };
            Grid.SetRow(_armorSetList, 3); left.Children.Add(_armorSetList);
            Grid.SetColumn(left, 0); body.Children.Add(left);

            var right = new Border { Background = Theme.BgSidebar, BorderBrush = Theme.Divider, BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(16, 14, 16, 14) };
            var rg = new Grid();
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var hs = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            _lblSelectedSetHeader = MakeLabel(Localization.T("selected_set"));
            hs.Children.Add(_lblSelectedSetHeader);
            _selectedSetTitle = new TextBlock { Text = "Select a set", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, Margin = new Thickness(0, 4, 0, 2) };
            _selectedSetMeta = new TextBlock { Text = "Choose a set on the left to spawn all pieces.", FontSize = 11.5, Foreground = Theme.TextMuted };
            hs.Children.Add(_selectedSetTitle); hs.Children.Add(_selectedSetMeta);
            Grid.SetRow(hs, 0); rg.Children.Add(hs);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = Theme.BgRail, Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 12) };
            _armorPiecesList = new ItemsControl();
            scroll.Content = _armorPiecesList;
            Grid.SetRow(scroll, 1); rg.Children.Add(scroll);

            var fs = new StackPanel();
            fs.Children.Add(MakeLabel("DESTINATION"));
            var dg = new Grid { Margin = new Thickness(0, 4, 0, 12) };
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _btnArmorDestInv = new Button { Content = "Inventory", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 7, 8, 7) };
            _btnArmorDestInv.Click += (s, e) => { _sendToStash = false; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnArmorDestInv, 0); dg.Children.Add(_btnArmorDestInv);
            _btnArmorDestStash = new Button { Content = "Stash", Style = (Style)Resources["SecondaryButton"], Padding = new Thickness(8, 7, 8, 7) };
            _btnArmorDestStash.Click += (s, e) => { _sendToStash = true; UpdateDestinationButtons(); };
            Grid.SetColumn(_btnArmorDestStash, 2); dg.Children.Add(_btnArmorDestStash);
            fs.Children.Add(dg);

            _btnSpawnSet = new Button { Content = "Spawn Full Set", Style = (Style)Resources["PrimaryButton"], Height = 40 };
            _btnSpawnSet.Click += async (s, e) => await SpawnSelectedArmorSetAsync();
            fs.Children.Add(_btnSpawnSet);
            Grid.SetRow(fs, 2); rg.Children.Add(fs);

            right.Child = rg;
            Grid.SetColumn(right, 1); body.Children.Add(right);
            return body;
        }

        private void UpdateViewModeUi()
        {
            _itemList.ItemTemplate = _technicalListMode ? BuildTechnicalListTemplate() : BuildItemCardTemplate();
            _btnViewCards.Background = !_technicalListMode ? Theme.BgSelected : Brushes.Transparent;
            _btnViewCards.Foreground = !_technicalListMode ? Theme.TextPrimary : Theme.TextMuted;
            _btnViewList.Background = _technicalListMode ? Theme.BgSelected : Brushes.Transparent;
            _btnViewList.Foreground = _technicalListMode ? Theme.TextPrimary : Theme.TextMuted;
        }

        private void UpdateSelectedInspector(ItemEntry entry)
        {
            if (entry == null) return;
            _selectedIdBox.Text = entry.Name;
            _selectedNameText.Text = _technicalListMode ? entry.Name : entry.DisplayName;
            _selectedMetaText.Text = entry.MetaLine + (entry.Rarity != ItemRarity.None ? "  ·  " + entry.Rarity : "");
            UpdateFavButton(entry);

            if (entry.IconImage != null)
            {
                _selectedIconImg.Source = entry.IconImage;
                _selectedIconImg.Visibility = Visibility.Visible;
                _selectedIconGlyph.Visibility = Visibility.Collapsed;
            }
            else
            {
                _selectedIconImg.Source = null;
                _selectedIconImg.Visibility = Visibility.Collapsed;
                _selectedIconGlyph.Text = entry.CategoryShortGlyph;
                _selectedIconGlyph.Foreground = entry.CategoryAccentBrush;
                _selectedIconGlyph.Visibility = Visibility.Visible;
            }

            if (entry.HasPakData)
            {
                _selectedStatsCard.Visibility = Visibility.Visible;
                _statDur.Text = entry.Condition > 0 ? entry.Condition.ToString() : "-";
                _statPrice.Text = entry.Price > 0 ? "$" + entry.Price.ToString("N0") : "-";
                _statStack.Text = entry.MaxStackCount > 0 ? entry.MaxStackCount.ToString() : "-";
                _statDmg.Text = entry.Rank > 0 ? entry.Rank.ToString() : (entry.Tier > 0 ? entry.Tier.ToString() : "-");
            }
            else
            {
                _selectedStatsCard.Visibility = Visibility.Collapsed;
            }
        }

        private DataTemplate BuildCategoryTemplate()
        {
            var dock = new FrameworkElementFactory(typeof(DockPanel));
            var g = new FrameworkElementFactory(typeof(TextBlock));
            g.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Glyph"));
            g.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("AccentBrush"));
            g.SetValue(TextBlock.WidthProperty, 20.0);
            g.SetValue(TextBlock.FontSizeProperty, 12.0);
            g.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            g.SetValue(DockPanel.DockProperty, Dock.Left);

            var cnt = new FrameworkElementFactory(typeof(TextBlock));
            cnt.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Count") { StringFormat = "{0:N0}" });
            cnt.SetValue(TextBlock.FontSizeProperty, 10.5);
            cnt.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            cnt.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            cnt.SetValue(DockPanel.DockProperty, Dock.Right);

            var nm = new FrameworkElementFactory(typeof(TextBlock));
            nm.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("DisplayName"));
            nm.SetValue(TextBlock.FontSizeProperty, 12.5);
            nm.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);

            dock.AppendChild(g); dock.AppendChild(cnt); dock.AppendChild(nm);
            return new DataTemplate { VisualTree = dock };
        }

        private DataTemplate BuildTechnicalListTemplate()
        {
            var dock = new FrameworkElementFactory(typeof(DockPanel));
            var cat = new FrameworkElementFactory(typeof(TextBlock));
            cat.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Category"));
            cat.SetValue(TextBlock.FontSizeProperty, 10.5);
            cat.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            cat.SetValue(DockPanel.DockProperty, Dock.Right);
            cat.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);

            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
            name.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
            name.SetValue(TextBlock.FontSizeProperty, 12.0);
            name.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);

            dock.AppendChild(cat); dock.AppendChild(name);
            return new DataTemplate { VisualTree = dock };
        }

        private DataTemplate BuildItemCardTemplate()
        {
            var grid = new FrameworkElementFactory(typeof(Grid));
            var c0 = new FrameworkElementFactory(typeof(ColumnDefinition)); c0.SetValue(ColumnDefinition.WidthProperty, new GridLength(36));
            var c1 = new FrameworkElementFactory(typeof(ColumnDefinition)); c1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var c2 = new FrameworkElementFactory(typeof(ColumnDefinition)); c2.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            grid.AppendChild(c0); grid.AppendChild(c1); grid.AppendChild(c2);

            var iconBox = new FrameworkElementFactory(typeof(Border));
            iconBox.SetValue(Border.WidthProperty, 30.0);
            iconBox.SetValue(Border.HeightProperty, 30.0);
            iconBox.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            iconBox.SetValue(Border.BackgroundProperty, Theme.BgRail);
            iconBox.SetValue(Grid.ColumnProperty, 0);
            var iconHost = new FrameworkElementFactory(typeof(Grid));
            var gl = new FrameworkElementFactory(typeof(TextBlock));
            gl.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("CategoryShortGlyph"));
            gl.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("CategoryAccentBrush"));
            gl.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("GlyphVisibility"));
            gl.SetValue(TextBlock.FontSizeProperty, 13.0);
            gl.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            gl.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            var img = new FrameworkElementFactory(typeof(Image));
            img.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding("IconImage"));
            img.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("RealIconVisibility"));
            img.SetValue(Image.StretchProperty, Stretch.Uniform);
            img.SetValue(FrameworkElement.MarginProperty, new Thickness(3));
            iconHost.AppendChild(gl);
            iconHost.AppendChild(img);
            iconBox.AppendChild(iconHost);
            grid.AppendChild(iconBox);

            var mid = new FrameworkElementFactory(typeof(StackPanel));
            mid.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 8, 0));
            mid.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            mid.SetValue(Grid.ColumnProperty, 1);
            var row = new FrameworkElementFactory(typeof(StackPanel)); row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            var star = new FrameworkElementFactory(typeof(TextBlock));
            star.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("IsFavorite") { Converter = new BoolToStarConverter() });
            star.SetValue(TextBlock.ForegroundProperty, Theme.StatusAmber);
            star.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 4, 0));
            row.AppendChild(star);
            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("DisplayName"));
            title.SetValue(TextBlock.FontSizeProperty, 13.0);
            title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            row.AppendChild(title);
            mid.AppendChild(row);
            var idLine = new FrameworkElementFactory(typeof(TextBlock));
            idLine.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
            idLine.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
            idLine.SetValue(TextBlock.FontSizeProperty, 10.2);
            idLine.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            idLine.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            mid.AppendChild(idLine);
            grid.AppendChild(mid);

            var right = new FrameworkElementFactory(typeof(StackPanel));
            right.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            right.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            right.SetValue(Grid.ColumnProperty, 2);

            var badge = new FrameworkElementFactory(typeof(Border));
            badge.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("RarityBgBrush"));
            badge.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("RarityVisibility"));
            badge.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            badge.SetValue(Border.PaddingProperty, new Thickness(6, 1, 6, 1));
            badge.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            var bTxt = new FrameworkElementFactory(typeof(TextBlock));
            bTxt.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("RarityLabel"));
            bTxt.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("RarityBrush"));
            bTxt.SetValue(TextBlock.FontSizeProperty, 9.0);
            bTxt.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            badge.AppendChild(bTxt);
            right.AppendChild(badge);

            var stats = new FrameworkElementFactory(typeof(TextBlock));
            stats.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("StatsLine"));
            stats.SetValue(TextBlock.FontSizeProperty, 10.2);
            stats.SetValue(TextBlock.ForegroundProperty, Theme.TextSecondary);
            stats.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
            stats.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            stats.SetValue(TextBlock.MarginProperty, new Thickness(0, 2, 0, 0));
            right.AppendChild(stats);
            grid.AppendChild(right);

            return new DataTemplate { VisualTree = grid };
        }

        private DataTemplate BuildArmorSetTemplate()
        {
            var dock = new FrameworkElementFactory(typeof(DockPanel));
            var badge = new FrameworkElementFactory(typeof(Border));
            badge.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("RarityBgBrush"));
            badge.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            badge.SetValue(Border.PaddingProperty, new Thickness(6, 2, 6, 2));
            badge.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            badge.SetValue(DockPanel.DockProperty, Dock.Right);
            var bt = new FrameworkElementFactory(typeof(TextBlock));
            bt.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("RarityLabel"));
            bt.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("RarityBrush"));
            bt.SetValue(TextBlock.FontSizeProperty, 9.5);
            bt.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            badge.AppendChild(bt);
            dock.AppendChild(badge);

            var st = new FrameworkElementFactory(typeof(StackPanel));
            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("DisplayName"));
            title.SetValue(TextBlock.FontSizeProperty, 13.0);
            title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            var meta = new FrameworkElementFactory(typeof(TextBlock));
            meta.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("MetaLine"));
            meta.SetValue(TextBlock.FontSizeProperty, 10.5);
            meta.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);
            st.AppendChild(title); st.AppendChild(meta);
            dock.AppendChild(st);
            return new DataTemplate { VisualTree = dock };
        }

        private void RenderSelectedArmorSet()
        {
            if (_selectedSet == null) { _armorPiecesList.ItemsSource = null; _btnSpawnSet.Content = "Spawn Full Set"; return; }
            _selectedSetTitle.Text = _selectedSet.DisplayName;
            _selectedSetMeta.Text = _selectedSet.MetaLine;
            _btnSpawnSet.Content = string.Format("Spawn Full Set ({0} pcs)", _selectedSet.Pieces.Count);

            var list = new List<UIElement>();
            foreach (ArmorSetPiece p in _selectedSet.Pieces)
            {
                ArmorSetPiece piece = p;
                var row = new Border { Background = Theme.BgSidebar, CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 5) };
                var cb = new CheckBox { IsChecked = piece.Selected, VerticalContentAlignment = VerticalAlignment.Center, Foreground = Theme.TextPrimary };
                cb.Checked += (s, e) => piece.Selected = true;
                cb.Unchecked += (s, e) => piece.Selected = false;
                var st = new StackPanel { Margin = new Thickness(4, 0, 0, 0) };
                st.Children.Add(new TextBlock { Text = piece.Part, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary });
                st.Children.Add(new TextBlock { Text = piece.ItemId, FontSize = 10.5, FontFamily = new FontFamily("Consolas"), Foreground = Theme.TextMuted });
                cb.Content = st;
                row.Child = cb;
                list.Add(row);
            }
            _armorPiecesList.ItemsSource = list;
        }

        private async Task SpawnSelectedArmorSetAsync()
        {
            if (_isBusy || _selectedSet == null) return;
            if (!_engine.IsAttached) { SetLog("Not attached! Click Attach first.", true, false); return; }
            var selected = _selectedSet.Pieces.Where(p => p.Selected).ToList();
            if (selected.Count == 0) { SetLog("Select at least one armor piece.", true, false); return; }

            _isBusy = true; _btnSpawnSet.IsEnabled = false;
            int ok = 0;
            foreach (ArmorSetPiece piece in selected)
            {
                SpawnOutcome o = await _engine.SpawnAsync(piece.ItemId, 1, _sendToStash);
                ApplySpawnOutcome(o);
                if (o.Status == SpawnResultStatus.Success) ok++;
                else if (o.Status == SpawnResultStatus.PlayerNotLoaded || o.Status == SpawnResultStatus.NotAttached || o.Status == SpawnResultStatus.Timeout) break;
                await Task.Delay(70);
            }
            SetLog(string.Format("Armor set '{0}': {1}/{2} spawned", _selectedSet.DisplayName, ok, selected.Count), ok != selected.Count, ok == 0);
            _btnSpawnSet.IsEnabled = true; _isBusy = false;
        }

        private void UpdateTabStyles()
        {
            _itemsView.Visibility = _showingArmorTab ? Visibility.Collapsed : Visibility.Visible;
            _armorView.Visibility = _showingArmorTab ? Visibility.Visible : Visibility.Collapsed;
            _tabItemsBtn.Background = !_showingArmorTab ? Theme.BgSelected : Brushes.Transparent;
            _tabItemsBtn.Foreground = !_showingArmorTab ? Theme.TextPrimary : Theme.TextMuted;
            _tabArmorBtn.Background = _showingArmorTab ? Theme.BgSelected : Brushes.Transparent;
            _tabArmorBtn.Foreground = _showingArmorTab ? Theme.TextPrimary : Theme.TextMuted;
        }

        private void UpdateRarityChipStyles()
        {
            foreach (var kv in _rarityChips)
            {
                bool active = (_activeRarity == null && kv.Key == "All") || (_activeRarity.HasValue && _activeRarity.Value.ToString() == kv.Key);
                ItemRarity r; bool isR = Enum.TryParse(kv.Key, out r);
                kv.Value.Background = active ? (isR ? Theme.GetRarityBgBrush(r) : Theme.AccentSoft) : Brushes.Transparent;
                kv.Value.Foreground = active ? (isR ? Theme.GetRarityBrush(r) : Theme.Accent) : (isR ? Theme.GetRarityBrush(r) : Theme.TextMuted);
            }
        }

        private void UpdateArmorRarityChipStyles()
        {
            foreach (var kv in _armorRarityChips)
            {
                bool active = (_armorRarity == null && kv.Key == "All") || (_armorRarity == ItemRarity.None && kv.Key == "Base") || (_armorRarity.HasValue && kv.Key.StartsWith(_armorRarity.Value.ToString()));
                kv.Value.Background = active ? Theme.AccentSoft : Brushes.Transparent;
                kv.Value.Foreground = active ? Theme.Accent : Theme.TextMuted;
            }
        }

        private void RefreshCategories()
        {
            var rows = ItemDatabase.OrderedCategories.Select(c => new CategoryRow { Name = c, Count = _db.CategoryCounts.ContainsKey(c) ? _db.CategoryCounts[c] : 0 }).ToList();
            _categoryList.ItemsSource = rows;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Name == _activeCategory) { _categoryList.SelectedIndex = i; break; }
        }

        private void UpdateSortUi()
        {
            _sortTriggerLabel.Text = Localization.T("sort_prefix") + Localization.SortName(_sortMode);
            // Down arrow = descending, Up arrow = ascending
            _sortDirArrow.Data = Geometry.Parse(_sortAscending
                ? "M 4 9 L 4 0 M 1 3 L 4 0 L 7 3"
                : "M 4 0 L 4 9 M 1 6 L 4 9 L 7 6");
            _sortDirArrow.Stroke = _sortMode == "Default" ? Theme.TextMuted : Theme.Accent;

            foreach (var kv in _sortOptionButtons)
            {
                bool active = kv.Key == _sortMode;
                kv.Value.Background = active ? Theme.BgSelected : Brushes.Transparent;
                kv.Value.Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                string label = Localization.SortName(kv.Key);
                kv.Value.Content = active && kv.Key != "Default"
                    ? label + (_sortAscending ? "   ↑" : "   ↓")
                    : label;
            }
        }

        private void RefreshItemList()
        {
            List<ItemEntry> filtered = _db.Filter(_activeCategory, _activeRarity, _searchBox.Text, _sortMode, _sortAscending);
            _itemList.ItemsSource = filtered;
            _resultsCountText.Text = string.Format(Localization.T("items_count"), filtered.Count);
        }

        private void RefreshArmorSets()
        {
            List<ArmorSetGroup> sets = _db.FilterArmorSets(_armorSearchBox.Text, _armorRarity);
            _armorSetList.ItemsSource = sets;
            _armorCountText.Text = string.Format(Localization.T("armor_count"), sets.Count);
        }

        private void UpdateDestinationButtons()
        {
            StyleDest(_btnDestInv, _btnDestStash);
            StyleDest(_btnArmorDestInv, _btnArmorDestStash);
        }

        private void StyleDest(Button inv, Button stash)
        {
            inv.Background = !_sendToStash ? Theme.AccentSoft : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4E5058"));
            inv.Foreground = !_sendToStash ? Theme.Accent : Theme.TextPrimary;
            stash.Background = _sendToStash ? Theme.AccentSoft : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4E5058"));
            stash.Foreground = _sendToStash ? Theme.Accent : Theme.TextPrimary;
        }

        private void UpdateFavButton(ItemEntry entry) { _btnFav.Content = (entry != null && entry.IsFavorite) ? "★ " + Localization.T("btn_unfav") : "☆ " + Localization.T("btn_fav"); }

        private void ToggleFavoriteSelected()
        {
            var entry = _itemList.SelectedItem as ItemEntry ?? _db.AllItems.Find(x => string.Equals(x.Name, _selectedIdBox.Text.Trim(), StringComparison.OrdinalIgnoreCase));
            if (entry == null) return;
            bool fav = _db.ToggleFavorite(entry);
            UpdateFavButton(entry);
            RefreshCategories();
            RefreshItemList();
            SetLog((fav ? "Favorited: " : "Unfavorited: ") + entry.DisplayName, false, false);
        }

        private void AddCurrentToQueue()
        {
            string name = _selectedIdBox.Text.Trim();
            if (name.Length == 0) return;
            int qty = ParseQuantity();
            _queue.Add(new QueueItem { ItemName = name, Quantity = qty, SendToStash = _sendToStash });
            SetLog(string.Format("Queued {0}x {1}", qty, name), false, false);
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
                _statusDot.Foreground = Theme.StatusGreen;
                _statusText.Foreground = Theme.StatusGreen;
                _statusText.Text = string.Format(Localization.T("status_attached_pid"), _engine.ProcessId);
                _btnAttach.Content = Localization.T("btn_detach");
                _btnAttach.Style = (Style)Resources["SecondaryButton"];
                _btnAdmin.Visibility = Visibility.Collapsed;
            }
            else if (isError)
            {
                _statusBadge.Background = Theme.StatusRedBg;
                _statusDot.Foreground = Theme.StatusRed;
                _statusText.Foreground = Theme.StatusRed;
                _statusText.Text = Localization.T("status_not_attached");
                _btnAttach.Content = Localization.T("btn_attach");
                _btnAttach.Style = (Style)Resources["PrimaryButton"];
                _btnAdmin.Visibility = _engine.AccessDenied ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                _statusBadge.Background = Theme.StatusAmberBg;
                _statusDot.Foreground = Theme.StatusAmber;
                _statusText.Foreground = Theme.TextSecondary;
                _statusText.Text = Localization.T("status_disconnected");
                _btnAttach.Content = Localization.T("btn_attach");
                _btnAttach.Style = (Style)Resources["PrimaryButton"];
                _btnAdmin.Visibility = Visibility.Collapsed;
            }
            if (!string.IsNullOrEmpty(statusText)) SetLog(statusText, false, isError);
        }

        private async Task TryAttachAsync()
        {
            if (_isBusy) return;
            _isBusy = true; _btnAttach.IsEnabled = false;
            _statusText.Text = "Scanning...";
            string err = null;
            bool ok = await Task.Run(() => _engine.Attach(out err));
            _btnAttach.IsEnabled = true; _isBusy = false;
            if (ok) UpdateAttachUi(true, _engine.StatusDetail);
            else UpdateAttachUi(false, err, true);
        }

        private async Task SpawnCurrentAsync()
        {
            if (_isBusy) return;
            if (!_engine.IsAttached) { SetLog("Not attached! Click Attach first.", true, false); return; }
            string name = _selectedIdBox.Text.Trim();
            if (name.Length == 0) return;
            int qty = ParseQuantity();
            _isBusy = true; _btnSpawn.IsEnabled = false;
            SpawnOutcome o = await _engine.SpawnAsync(name, qty, _sendToStash);
            ApplySpawnOutcome(o);
            _btnSpawn.IsEnabled = true; _isBusy = false;
        }

        private async Task SpawnQueueAsync()
        {
            if (_isBusy || _queue.Count == 0) return;
            if (!_engine.IsAttached) { SetLog("Not attached! Click Attach first.", true, false); return; }
            _isBusy = true; _btnSpawn.IsEnabled = false; _btnSpawnQueue.IsEnabled = false;
            int ok = 0, total = _queue.Count;
            foreach (QueueItem item in new List<QueueItem>(_queue))
            {
                SpawnOutcome o = await _engine.SpawnAsync(item.ItemName, item.Quantity, item.SendToStash);
                ApplySpawnOutcome(o);
                if (o.Status == SpawnResultStatus.Success) { ok++; _queue.Remove(item); }
                else if (o.Status == SpawnResultStatus.PlayerNotLoaded || o.Status == SpawnResultStatus.NotAttached || o.Status == SpawnResultStatus.Timeout) break;
                await Task.Delay(60);
            }
            SetLog(string.Format("Queue finished: {0}/{1} spawned", ok, total), ok != total, ok == 0);
            _btnSpawn.IsEnabled = true; _btnSpawnQueue.IsEnabled = true; _isBusy = false;
        }

        private void ApplySpawnOutcome(SpawnOutcome o)
        {
            bool err = o.Status == SpawnResultStatus.Error || o.Status == SpawnResultStatus.NotAttached || o.Status == SpawnResultStatus.Timeout;
            bool warn = o.Status == SpawnResultStatus.ItemNotFound || o.Status == SpawnResultStatus.PlayerNotLoaded;
            SetLog(o.Message, warn, err);
            if (o.Status == SpawnResultStatus.Success && o.Info.Valid)
            {
                _lastAmountText.Text = o.Info.Amount.ToString("N0");
                _lastDurabilityText.Text = o.Info.Durability.ToString("0.##");
                _lastPriceText.Text = o.Info.Price.ToString("N0");
            }
            else if (o.Status == SpawnResultStatus.NotAttached) UpdateAttachUi(false, o.Message, true);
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
                UpdateAttachUi(false, "Dying Light 2 closed");
            }
        }

        private static TextBlock MakeLabel(string text)
        {
            return new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted };
        }

        private static TextBlock AddMiniStat(Grid parent, int col, string label, string value, out TextBlock labelOut)
        {
            var st = new StackPanel { Margin = new Thickness(col == 0 ? 0 : 4, 0, 0, 0) };
            labelOut = new TextBlock { Text = label, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted };
            st.Children.Add(labelOut);
            var val = new TextBlock { Text = value, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, FontFamily = new FontFamily("Consolas"), Margin = new Thickness(0, 1, 0, 0) };
            st.Children.Add(val);
            Grid.SetColumn(st, col);
            parent.Children.Add(st);
            return val;
        }

        private static void RestartAsAdmin()
        {
            try { Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location) { UseShellExecute = true, Verb = "runas" }); Application.Current.Shutdown(); }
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
