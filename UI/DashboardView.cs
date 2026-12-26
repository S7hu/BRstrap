// Home hub: status cards, quick access, live controls, actions, console.
using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class DashboardView : Grid
    {
        private const string IconFlag = "M6 3 L18 3 L18 21 L12 17 L6 21 Z";
        private const string IconChip = "M7 7 H17 V17 H7 Z M3 10 H6 V14 H3 Z M18 10 H21 V14 H18 Z";
        private const string IconBolt = "M13 2 L4 14 H11 L10 22 L20 9 H13 Z";
        private const string IconPlay = "M7 4 L20 12 L7 20 Z";
        private const string IconPresets = "M8 3 H20 V16 H17 V6 H8 Z M4 7 H16 V21 H4 Z";
        private const string IconSettings = "M4 6 H20 V8 H4 Z M4 16 H20 V18 H4 Z M9 4 V10 H11 V4 Z M14 14 V20 H16 V14 Z";
        private const string IconLogs = "M5 4 H19 V6 H5 Z M5 9 H19 V11 H5 Z M5 14 H19 V16 H5 Z M5 19 H14 V21 H5 Z";
        private const string IconPerson =
            "M12 3 A4 4 0 1 1 11.99 3 Z M4 21 C4 16 8 14 12 14 C16 14 20 16 20 21 Z";

        private readonly AppState _state;
        private readonly Action<int> _navigate;
        private readonly Action _openFlags;

        private readonly TextBlock _flagsValue;
        private readonly TextBlock _robloxValue;
        private readonly TextBlock _robloxSub;
        private readonly TextBlock _offsetsValue;
        private readonly TextBlock _offsetsSub;
        private readonly TextBlock _appliedValue;
        private readonly TextBlock _appliedSub;
        private readonly TextBlock _autoText;
        private readonly Border _autoDot;
        private readonly TextBox _cap;
        private readonly TextBlock _consoleEmpty;
        private readonly ScrollViewer _consoleScroll;
        private bool _consoleRefreshQueued;

        private readonly TextBlock _tileFlagsBadge;
        private readonly TextBlock _tilePresetsBadge;
        private readonly TextBlock _tileLogsBadge;
        private readonly TextBlock _tileSettingsBadge;

        private readonly TextBlock _systemRoblox;
        private readonly TextBlock _systemBuild;
        private readonly TextBlock _systemTargets;
        private readonly TextBlock _systemCatalog;
        private readonly TextBlock _systemVersion;
        private readonly Border _systemDot;

        private TextBlock _heroStatusText;
        private Border _heroStatusDot;

        private bool _updateCheckQueued;

        private Grid _cards;
        private readonly UIElement[] _cardItems = new UIElement[4];
        private Grid _quick;
        private readonly Button[] _quickTiles = new Button[4];

        private readonly Border _updateBanner;
        private readonly TextBlock _updateTitle;
        private readonly TextBlock _updateSub;
        private AppRelease _updateRelease;
        private string _dismissedUpdateVersion = string.Empty;

        private readonly Border _robloxUpdateBanner;
        private readonly TextBlock _robloxUpdateTitle;
        private readonly TextBlock _robloxUpdateSub;
        private RobloxVersion _robloxUpdateLatest;
        private string _dismissedRobloxUpdateVersion = string.Empty;
        private bool _robloxUpdateCheckQueued;
        private DateTime _lastRobloxUpdateCheck = DateTime.MinValue;
        private readonly Action _requestRobloxUpdate;
        private bool _vertical;

        private TextBlock _heroSub;
        private TextBlock _quickTitle;
        private TextBlock _quickHint;
        private TextBlock _cardFlagsSub;
        private TextBlock _consoleTitle;
        private TextBlock _consoleSub;
        private TextBlock _systemTitle;
        private TextBlock _systemTargetsLabel;
        private TextBlock _systemCatalogLabel;
        private TextBlock _systemVersionLabel;
        private TextBlock _autoTitle;
        private TextBlock _capTitle;
        private TextBlock _capSub;
        private TextBlock _langTitle;
        private TextBlock _langSub;
        private TextBlock _autoLaunchLabel;
        private Button _langPt;
        private Button _langEn;
        private Button _langEs;
        private Button _openRobloxButton;
        private Button _openLogsButton;
        private Button _clearConsoleButton;
        private Button _applyFpsButton;
        private Button _editorButton;
        private Button _applyFlagsButton;
        private Button _updateButton;
        private TextBlock _updateClose;
        private Button _robloxUpdateButton;
        private TextBlock _robloxUpdateClose;

        private Button _profileChip;
        private Image _profileChipImage;
        private TextBlock _profileChipInitial;
        private Path _profileChipIcon;
        private TextBlock _profileChipName;
        private readonly Action _openProfileSettings;
        private string _profileChipQuery = string.Empty;
        private string _profileChipFailedQuery = string.Empty;
        private DateTime _profileChipFailedAt = DateTime.MinValue;
        private bool _profileChipLoaded;
        private int _profileChipVersion;
        private bool _profileChipBusy;
        private bool _profileChipUnloaded;

        public DashboardView(AppState state, Action<int> navigate, Action openFlags, Action requestRobloxUpdate,
            Action openProfileSettings)
        {
            _state = state;
            _navigate = navigate;
            _openFlags = openFlags;
            _requestRobloxUpdate = requestRobloxUpdate;
            _openProfileSettings = openProfileSettings;

            Margin = new Thickness(20, 14, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _flagsValue = Big("0");
            _robloxValue = Big("--");
            _robloxSub = Palette.Label(Locale.T("home.status.checking"), 11, Palette.Muted, FontWeights.Normal);
            _offsetsValue = Big("0");
            _offsetsSub = Palette.Label(string.Empty, 11, Palette.Muted, FontWeights.Normal);
            _appliedValue = Big("0");
            _appliedSub = Palette.Label(Locale.T("home.cards.never"), 11, Palette.Muted, FontWeights.Normal);
            _autoText = Palette.Label(string.Empty, 12, Palette.Text, FontWeights.Normal);
            _autoDot = Palette.Dot(Palette.Accent, 7);
            _cap = Palette.MakeField("0");
            _cap.Width = 96;
            _cap.FontFamily = Palette.Mono;
            _cap.Text = state.Settings.FrameCap.ToString(CultureInfo.InvariantCulture);

            _updateTitle = Palette.Label(Locale.T("home.update.title"), 12.5, Palette.Text, FontWeights.SemiBold);
            _updateTitle.FontFamily = Palette.Display;
            _updateSub = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _updateSub.TextWrapping = TextWrapping.Wrap;
            _updateSub.Margin = new Thickness(0, 2, 0, 0);
            _updateBanner = BuildUpdateBanner();

            _robloxUpdateTitle = Palette.Label(Locale.T("home.roblox_update.title"), 12.5, Palette.Text, FontWeights.SemiBold);
            _robloxUpdateTitle.FontFamily = Palette.Display;
            _robloxUpdateSub = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _robloxUpdateSub.TextWrapping = TextWrapping.Wrap;
            _robloxUpdateSub.Margin = new Thickness(0, 2, 0, 0);
            _robloxUpdateBanner = BuildRobloxUpdateBanner();

            _tileFlagsBadge = Palette.MonoLabel("0", 9.5, Palette.Muted);
            _tilePresetsBadge = Palette.MonoLabel("0", 9.5, Palette.Muted);
            _tileLogsBadge = Palette.MonoLabel("0", 9.5, Palette.Muted);
            _tileSettingsBadge = Palette.MonoLabel("v" + AppIcon.Version, 9.5, Palette.Muted);

            _systemRoblox = Palette.Label(Locale.T("home.status.checking"), 11.5, Palette.Text, FontWeights.Normal);
            _systemBuild = Palette.MonoLabel(Locale.L("build --", "build --", "build --"), 9.5, Palette.Muted);
            _systemTargets = Palette.Label("--", 10, Palette.Muted, FontWeights.Normal);
            _systemCatalog = Palette.Label("--", 10, Palette.Muted, FontWeights.Normal);
            _systemVersion = Palette.Label("--", 10, Palette.Muted, FontWeights.Normal);
            _systemTargets.FontFamily = Palette.Display;
            _systemCatalog.FontFamily = Palette.Display;
            _systemVersion.FontFamily = Palette.Display;
            _systemDot = Palette.Dot(Palette.Muted, 7);

            _consoleEmpty = Palette.Label(Locale.T("home.console.empty"), 11, Palette.Muted, FontWeights.Normal);
            _consoleEmpty.Margin = new Thickness(0, 6, 0, 0);
            _consoleEmpty.Visibility = Visibility.Collapsed;

            _consoleScroll = new ScrollViewer();
            _consoleScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _consoleScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _consoleScroll.Content = BuildLogList();

            RowDefinitions.Clear();
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            Children.Add(header);

            Grid.SetRow(_updateBanner, 1);
            Children.Add(_updateBanner);

            Grid.SetRow(_robloxUpdateBanner, 2);
            Children.Add(_robloxUpdateBanner);

            UIElement cards = BuildCards();
            Grid.SetRow(cards, 3);
            Children.Add(cards);

            Grid actions = BuildActions();
            Grid.SetRow(actions, 4);
            Children.Add(actions);

            UIElement main = BuildMain();
            Grid.SetRow(main, 5);
            Children.Add(main);

            Loaded += delegate
            {
                state.LogAdded -= OnLogAdded;
                state.LogAdded += OnLogAdded;
                _profileChipUnloaded = false;
                SyncProfileChip();
            };
            Unloaded += delegate
            {
                state.LogAdded -= OnLogAdded;
                _profileChipUnloaded = true;
            };
            Refresh();
            QueueUpdateCheck();
            QueueRobloxUpdateCheck(false);
        }

        private void OnLogAdded()
        {
            ScrollConsole();
        }

        public void Refresh()
        {
            _flagsValue.Text = _state.Loaded.Count.ToString(CultureInfo.InvariantCulture);
            _offsetsValue.Text = _state.Catalog.Flags.Count.ToString(CultureInfo.InvariantCulture);
            _offsetsSub.Text = _state.Catalog.External ? Locale.T("home.cards.catalog_external") : Locale.T("home.cards.catalog_embedded");
            _appliedValue.Text = _state.AppliedCount.ToString(CultureInfo.InvariantCulture);
            string lastApply = _state.LastApplyText;
            _appliedSub.Text = string.IsNullOrEmpty(lastApply) || lastApply == "nunca"
                ? Locale.T("home.cards.never")
                : lastApply;

            if (_state.MemoryRunning && _state.MemoryTotal > 0)
            {
                _appliedValue.Text = _state.MemoryApplied.ToString(CultureInfo.InvariantCulture);
                _appliedSub.Text = string.Format(Locale.T("home.cards.in_memory"), _state.MemoryTotal.ToString(CultureInfo.InvariantCulture));
            }

            _appliedValue.Foreground = _state.MemoryRunning && _state.MemoryApplied > 0
                ? (Brush)Palette.AccentInk : Palette.Text;

            int running = RobloxClient.Running();
            ClientInstall install = RobloxClient.Newest();

            if (install == null)
            {
                _robloxValue.Text = Locale.T("home.cards.no_client");
                _robloxValue.Foreground = Palette.Text;
                _robloxSub.Text = Locale.T("home.cards.roblox_not_installed");
                _systemRoblox.Text = Locale.T("home.cards.roblox_not_installed");
                _systemBuild.Text = Locale.L("build --", "build --", "build --");
                _systemDot.Background = Palette.Bad;
                _heroStatusText.Text = Locale.T("home.cards.roblox_not_installed");
                _heroStatusDot.Background = Palette.Bad;
            }
            else if (running > 0)
            {
                _robloxValue.Text = Locale.T("home.cards.roblox_running");
                _robloxValue.Foreground = Palette.AccentInk;
                _robloxSub.Text = string.Format(Locale.L("build {0}", "build {0}", "build {0}"), install.Version);
                _systemRoblox.Text = Locale.T("home.cards.roblox_running");
                _systemBuild.Text = string.Format(Locale.L("build {0}", "build {0}", "build {0}"), install.Version);
                _systemDot.Background = Palette.Accent;
                _heroStatusText.Text = Locale.T("home.cards.roblox_running");
                _heroStatusDot.Background = Palette.Accent;
            }
            else
            {
                _robloxValue.Text = Locale.T("home.cards.roblox_closed");
                _robloxValue.Foreground = Palette.Text;
                _robloxSub.Text = string.Format(Locale.L("build {0}", "build {0}", "build {0}"), install.Version);
                _systemRoblox.Text = Locale.T("home.cards.roblox_closed");
                _systemBuild.Text = string.Format(Locale.L("build {0}", "build {0}", "build {0}"), install.Version);
                _systemDot.Background = Palette.Muted;
                _heroStatusText.Text = Locale.T("home.cards.roblox_closed");
                _heroStatusDot.Background = Palette.Muted;
            }

            bool auto = _state.Settings.AutoReapply;
            _autoText.Text = auto
                ? string.Format(Locale.T("home.auto.on_interval"), _state.Settings.IntervalSeconds)
                : Locale.T("home.auto.off");
            _autoDot.Background = auto ? Palette.Accent : Palette.Muted;

            _consoleEmpty.Visibility = _state.Logs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            _tileFlagsBadge.Text = _state.Loaded.Count.ToString(CultureInfo.InvariantCulture);
            _tilePresetsBadge.Text = Library.Presets().Length.ToString(CultureInfo.InvariantCulture);
            _tileLogsBadge.Text = _state.Logs.Count.ToString(CultureInfo.InvariantCulture);
            _tileSettingsBadge.Text = "v" + AppIcon.Version;

            SyncProfileChip();

            _systemTargets.Text = ClientSettings.Describe();
            _systemCatalog.Text = _state.Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) +
                                  " / " + (_state.Catalog.External ? Locale.T("home.cards.catalog_external") : Locale.T("home.cards.catalog_embedded"));
            _systemVersion.Text = AppIcon.Version;

            QueueRobloxUpdateCheck(false);
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            // Hero band: the wallpaper is still visible, but a gradient wash
            // keeps the title readable over a busy picture.
            Border hero = new Border();
            hero.Margin = new Thickness(0, 0, 0, 14);
            hero.Padding = new Thickness(20, 17, 20, 17);
            hero.CornerRadius = new CornerRadius(18);
            hero.BorderThickness = new Thickness(1);
            hero.BorderBrush = Palette.Line;
            hero.Background = Palette.HeroWash();

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Auto + Star grid so the subtitle gets the space left by the
            // mark and the right-hand actions, wrapping in vertical layout
            // instead of clipping mid-sentence.
            Grid left = new Grid();
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            Border markBox = new Border();
            markBox.Width = 48;
            markBox.Height = 48;
            markBox.CornerRadius = new CornerRadius(14);
            markBox.Background = Palette.BrandTile;
            markBox.BorderBrush = Palette.Accent;
            markBox.BorderThickness = new Thickness(1);
            markBox.VerticalAlignment = VerticalAlignment.Center;

            Image mark = new Image();
            mark.Source = AppIcon.Mark();
            mark.Width = 26;
            mark.Height = 26;
            mark.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);
            markBox.Child = mark;
            left.Children.Add(markBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(12, 0, 12, 0);

            TextBlock wordmark = Palette.Label("BRstrap", 28, Palette.Text, FontWeights.Bold);
            wordmark.FontFamily = Palette.Display;
            words.Children.Add(wordmark);

            _heroSub = Palette.Label(Locale.T("home.subtitle"), 12,
                Palette.TextSoft, FontWeights.Normal);
            _heroSub.Margin = new Thickness(0, 2, 0, 0);
            _heroSub.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(_heroSub);
            Grid.SetColumn(words, 1);
            left.Children.Add(words);
            header.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;

            // Saved Roblox account shortcut next to the Roblox status; with no
            // profile saved it opens the Settings card so the feature is easy
            // to find from the home page.
            right.Children.Add(BuildProfileChip());

            Border pill = new Border();
            pill.Background = Palette.Scrim;
            pill.BorderBrush = Palette.Line;
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(12, 5, 14, 5);
            pill.Margin = new Thickness(0, 0, 10, 0);
            pill.VerticalAlignment = VerticalAlignment.Center;

            StackPanel pillLine = new StackPanel();
            pillLine.Orientation = Orientation.Horizontal;

            _heroStatusDot = Palette.Dot(Palette.Muted, 6);
            _heroStatusDot.Margin = new Thickness(0, 0, 7, 0);
            pillLine.Children.Add(_heroStatusDot);

            _heroStatusText = Palette.Label(Locale.T("home.status.checking"), 10.5, Palette.Text, FontWeights.Normal);
            pillLine.Children.Add(_heroStatusText);

            pill.Child = pillLine;
            right.Children.Add(pill);

            _openRobloxButton = Palette.MakeButton(Locale.T("home.open_roblox"), false);
            _openRobloxButton.Margin = new Thickness(0);
            _openRobloxButton.VerticalAlignment = VerticalAlignment.Center;
            _openRobloxButton.Click += delegate
            {
                string error;
                int pid = RobloxClient.Launch(out error);
                if (pid == 0) _state.Log("WARN", Locale.L("falha ao abrir o Roblox: ", "failed to open Roblox: ", "error al abrir Roblox: ") + error);
                else _state.Log("OK", string.Format(Locale.L("Roblox aberto (pid {0})", "Roblox opened (pid {0})", "Roblox abierto (pid {0})"), pid));
            };
            right.Children.Add(_openRobloxButton);

            Grid.SetColumn(right, 1);
            header.Children.Add(right);

            hero.Child = header;
            Palette.AddHeroSheen(hero, 0);
            return hero;
        }

        // ---------- Roblox profile chip ----------

        private UIElement BuildProfileChip()
        {
            _profileChip = new Button();
            _profileChip.Focusable = false;
            _profileChip.Cursor = Cursors.Hand;
            _profileChip.Margin = new Thickness(0, 0, 10, 0);
            _profileChip.Padding = new Thickness(4, 4, 9, 4);
            _profileChip.BorderThickness = new Thickness(1);
            _profileChip.BorderBrush = Palette.Line;
            _profileChip.Template = ChipTemplate();
            _profileChip.VerticalAlignment = VerticalAlignment.Center;

            Brush rest = Palette.Scrim;
            _profileChip.Background = rest;
            _profileChip.MouseEnter += delegate
            {
                _profileChip.Background = Palette.PanelAlt;
                _profileChip.BorderBrush = Palette.Accent;
            };
            _profileChip.MouseLeave += delegate
            {
                _profileChip.Background = rest;
                _profileChip.BorderBrush = Palette.Line;
            };
            _profileChip.Click += delegate { OpenProfileFromChip(); };

            StackPanel line = new StackPanel();
            line.Orientation = Orientation.Horizontal;
            line.VerticalAlignment = VerticalAlignment.Center;

            Border avatar = new Border();
            avatar.Width = 24;
            avatar.Height = 24;
            avatar.CornerRadius = new CornerRadius(12);
            avatar.Background = Palette.AccentDim;

            Grid layer = new Grid();
            _profileChipImage = new Image();
            _profileChipImage.Width = 24;
            _profileChipImage.Height = 24;
            _profileChipImage.Stretch = Stretch.UniformToFill;
            _profileChipImage.Clip = new EllipseGeometry(new Point(12, 12), 12, 12);
            _profileChipImage.Visibility = Visibility.Collapsed;
            layer.Children.Add(_profileChipImage);

            _profileChipInitial = Palette.Label(string.Empty, 10.5, Palette.Text, FontWeights.SemiBold);
            _profileChipInitial.HorizontalAlignment = HorizontalAlignment.Center;
            _profileChipInitial.VerticalAlignment = VerticalAlignment.Center;
            _profileChipInitial.Visibility = Visibility.Collapsed;
            layer.Children.Add(_profileChipInitial);

            _profileChipIcon = Palette.Icon(IconPerson, 13, Palette.Text);
            _profileChipIcon.Visibility = Visibility.Collapsed;
            layer.Children.Add(_profileChipIcon);

            avatar.Child = layer;
            line.Children.Add(avatar);

            _profileChipName = Palette.Label(string.Empty, 10.5, Palette.Text, FontWeights.SemiBold);
            _profileChipName.Margin = new Thickness(7, 0, 5, 0);
            _profileChipName.MaxWidth = 170;
            _profileChipName.TextTrimming = TextTrimming.CharacterEllipsis;
            _profileChipName.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(_profileChipName);

            Path arrow = Palette.LineIcon("M4 1 L8 5 L4 9", 7, Palette.Muted, 1.5);
            arrow.Margin = new Thickness(0, 0, 0, 0);
            line.Children.Add(arrow);

            _profileChip.Content = line;
            RenderProfileChipDefault();
            return _profileChip;
        }

        private static ControlTemplate ChipTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
            border.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Border.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty,
                new TemplateBindingExtension(Border.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty,
                new TemplateBindingExtension(Border.BorderThicknessProperty));
            border.SetValue(Border.PaddingProperty,
                new TemplateBindingExtension(Border.PaddingProperty));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;
            return template;
        }

        // Re-reads the saved profile when the Settings page stores a new one.
        public void RefreshProfileNow()
        {
            _profileChipFailedQuery = string.Empty;
            _profileChipFailedAt = DateTime.MinValue;
            _profileChipLoaded = false;
            _profileChipVersion++;
            _profileChipBusy = false;
            SyncProfileChip();
        }

        private static string ProfileChipLabel(string query)
        {
            long id;
            if (long.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out id))
                return "ID " + id.ToString(CultureInfo.InvariantCulture);
            return "@" + query;
        }

        // No profile saved yet: the chip is a shortcut to the Settings card.
        private void RenderProfileChipDefault()
        {
            _profileChipQuery = string.Empty;
            _profileChipLoaded = false;
            _profileChipImage.Source = null;
            _profileChipImage.Visibility = Visibility.Collapsed;
            _profileChipInitial.Visibility = Visibility.Collapsed;
            _profileChipIcon.Visibility = Visibility.Visible;
            _profileChipName.Text = Locale.L("Meu perfil Roblox", "My Roblox profile", "Mi perfil de Roblox");
            _profileChip.ToolTip = Locale.L(
                "configurar meu perfil do Roblox em Configurações",
                "set up my Roblox profile in Settings",
                "configurar mi perfil de Roblox en Configuración");
        }

        // Saved profile without avatar data yet (first lookup, offline, or rate
        // limited): keep the shortcut usable with the query as the label.
        private void RenderProfileChipPending(string query)
        {
            _profileChipImage.Source = null;
            _profileChipImage.Visibility = Visibility.Collapsed;
            _profileChipIcon.Visibility = Visibility.Collapsed;
            _profileChipInitial.Text = char.IsDigit(query[0])
                ? "#"
                : query.Substring(0, 1).ToUpperInvariant();
            _profileChipInitial.Visibility = Visibility.Visible;
            _profileChipName.Text = ProfileChipLabel(query);
            _profileChip.ToolTip = Locale.L("abrir meu perfil no Roblox", "open my Roblox profile",
                "abrir mi perfil de Roblox");
        }

        private void SyncProfileChip()
        {
            if (_profileChip == null || _profileChipUnloaded) return;

            string query = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);
            if (!RobloxProfile.IsValidQuery(query))
            {
                if (_profileChipQuery.Length == 0 && !_profileChipLoaded) return;
                _profileChipVersion++;
                _profileChipBusy = false;
                _profileChipFailedQuery = string.Empty;
                _profileChipFailedAt = DateTime.MinValue;
                RenderProfileChipDefault();
                return;
            }

            // Already showing (or fetching) this account.
            if (string.Equals(query, _profileChipQuery, StringComparison.OrdinalIgnoreCase) &&
                (_profileChipBusy || _profileChipLoaded))
                return;

            // A lookup for a different query is still in flight; bumping the
            // version makes its callback a no-op and we start the new one.
            if (_profileChipBusy)
            {
                _profileChipVersion++;
                _profileChipBusy = false;
            }

            // A failed lookup is retried slowly, not on every dashboard tick.
            if (string.Equals(query, _profileChipFailedQuery, StringComparison.OrdinalIgnoreCase) &&
                (DateTime.UtcNow - _profileChipFailedAt).TotalSeconds < 20)
            {
                if (!string.Equals(query, _profileChipQuery, StringComparison.OrdinalIgnoreCase))
                {
                    _profileChipQuery = query;
                    _profileChipLoaded = false;
                    RenderProfileChipPending(query);
                }
                return;
            }

            _profileChipQuery = query;
            _profileChipLoaded = false;
            RenderProfileChipPending(query);
            _profileChipBusy = true;
            int version = ++_profileChipVersion;
            ThreadPool.QueueUserWorkItem(delegate
            {
                RobloxProfileResult result = null;
                try { result = RobloxProfile.Lookup(query, false); }
                catch (Exception ex)
                {
                    result = new RobloxProfileResult();
                    result.Error = ex.Message;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate { ApplyProfileChip(query, version, result); }));
                }
                catch (Exception)
                {
                    // Window already closed.
                }
            });
        }

        private void ApplyProfileChip(string query, int version, RobloxProfileResult result)
        {
            if (_profileChipUnloaded || version != _profileChipVersion) return;
            _profileChipBusy = false;

            string saved = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);
            if (!string.Equals(query, saved, StringComparison.OrdinalIgnoreCase))
            {
                _profileChipQuery = string.Empty;
                _profileChipLoaded = false;
                SyncProfileChip();
                return;
            }

            if (result == null || result.Account == null)
            {
                bool firstFailure = !string.Equals(_profileChipFailedQuery, query,
                    StringComparison.OrdinalIgnoreCase);
                _profileChipLoaded = false;
                _profileChipFailedQuery = query;
                _profileChipFailedAt = DateTime.UtcNow;
                RenderProfileChipPending(query);
                // The chip retries every 20 s; log only the first failure for
                // an account so an offline Roblox does not flood the logs.
                if (firstFailure)
                {
                    _state.Log("WARN", Locale.L("perfil Roblox: ", "Roblox profile: ", "perfil de Roblox: ") +
                        (result == null || string.IsNullOrEmpty(result.Error)
                            ? Locale.L("não foi possível consultar a conta", "could not look up the account",
                                "no se pudo consultar la cuenta")
                            : result.Error));
                }
                return;
            }

            RobloxAccount account = result.Account;
            _profileChipQuery = query;
            _profileChipLoaded = true;
            _profileChipFailedQuery = string.Empty;
            _profileChipFailedAt = DateTime.MinValue;
            _profileChipName.Text = "@" + account.Username;
            _profileChip.ToolTip = Locale.L("abrir meu perfil no Roblox", "open my Roblox profile",
                "abrir mi perfil de Roblox");
            _profileChipIcon.Visibility = Visibility.Collapsed;

            BitmapImage avatar = Palette.LoadImageBytes(result.Avatar);
            if (avatar != null)
            {
                _profileChipImage.Source = avatar;
                _profileChipImage.Visibility = Visibility.Visible;
                _profileChipInitial.Visibility = Visibility.Collapsed;
            }
            else
            {
                _profileChipImage.Source = null;
                _profileChipImage.Visibility = Visibility.Collapsed;
                _profileChipInitial.Text = account.Username.Substring(0, 1).ToUpperInvariant();
                _profileChipInitial.Visibility = Visibility.Visible;
            }
        }

        private void OpenProfileFromChip()
        {
            string query = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);
            if (!RobloxProfile.IsValidQuery(query))
            {
                // No profile saved: take the user straight to the Settings card.
                if (_openProfileSettings != null) _openProfileSettings();
                return;
            }

            string error;
            if (!RobloxProfile.OpenProfile(query, out error))
            {
                _state.Log("WARN", Locale.L("perfil Roblox: ", "Roblox profile: ", "perfil de Roblox: ") + error);
            }
        }

        // ---------- cards ----------

        private static TextBlock Big(string text)
        {
            TextBlock block = Palette.Label(text, 32, Palette.Text, FontWeights.Bold);
            block.FontFamily = Palette.Display;
            block.Margin = new Thickness(0, 2, 0, 0);
            return block;
        }

        private UIElement BuildCards()
        {
            _cards = new Grid();
            _cards.Margin = new Thickness(0, 0, 0, 12);

            _cardFlagsSub = Palette.Label(Locale.T("home.cards.current_set"), 11, Palette.Muted, FontWeights.Normal);
            _cardItems[0] = StatCard(IconFlag, Locale.T("home.cards.loaded_flags"), _flagsValue, _cardFlagsSub, 0);
            _cardItems[1] = StatCard(IconChip, Locale.T("home.cards.roblox"), _robloxValue, _robloxSub, 1, true);
            _cardItems[2] = StatCard(IconBolt, Locale.T("home.cards.offsets"), _offsetsValue, _offsetsSub, 2);
            _cardItems[3] = StatCard(IconPlay, Locale.T("home.cards.applied"), _appliedValue, _appliedSub, 3);

            for (int i = 0; i < _cardItems.Length; i++) _cards.Children.Add(_cardItems[i]);
            LayoutCards(false);
            return _cards;
        }

        public void SetVertical(bool vertical)
        {
            _vertical = vertical;
            LayoutCards(vertical);
            LayoutQuickAccess(vertical);
        }

        private void LayoutCards(bool vertical)
        {
            if (_cards == null) return;

            _cards.ColumnDefinitions.Clear();
            _cards.RowDefinitions.Clear();

            int columns = vertical ? 2 : 4;
            for (int i = 0; i < columns; i++)
                _cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < (vertical ? 2 : 1); i++)
                _cards.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int i = 0; i < _cardItems.Length; i++)
            {
                UIElement card = _cardItems[i];
                int column = i % columns;
                int row = i / columns;

                Grid.SetColumn(card, column);
                Grid.SetRow(card, row);
                ((FrameworkElement)card).Margin = new Thickness(0, 0,
                    column < columns - 1 ? 10 : 0, vertical && row == 0 ? 10 : 0);
            }
        }

        private UIElement StatCard(string icon, string title, TextBlock value, TextBlock sub,
            int index, bool roblox = false)
        {
            StackPanel body = new StackPanel();

            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;

            Border iconBox = new Border();
            iconBox.Width = 30;
            iconBox.Height = 30;
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.Background = roblox ? Palette.PanelAlt : (Brush)Palette.AccentDim;
            iconBox.BorderBrush = Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.Margin = new Thickness(0, 0, 10, 0);
            iconBox.Child = roblox
                ? (UIElement)RobloxGlyph(17, Palette.Text)
                : Palette.Icon(icon, 14, Palette.ToolbarPrimary);
            head.Children.Add(iconBox);
            TextBlock titleLabel = Palette.Label(title.ToUpperInvariant(), 10, Palette.Muted, FontWeights.SemiBold);
            head.Children.Add(titleLabel);
            body.Children.Add(head);

            value.TextWrapping = TextWrapping.NoWrap;
            value.TextTrimming = TextTrimming.None;
            value.Margin = new Thickness(0, 0, 0, 0);

            Viewbox valueFit = new Viewbox();
            valueFit.Stretch = Stretch.Uniform;
            valueFit.StretchDirection = StretchDirection.DownOnly;
            valueFit.HorizontalAlignment = HorizontalAlignment.Left;
            valueFit.MaxHeight = 40;
            valueFit.Margin = new Thickness(0, 11, 0, 0);
            valueFit.Child = value;
            body.Children.Add(valueFit);

            sub.Margin = new Thickness(0, 3, 0, 0);
            body.Children.Add(sub);

            Border card = Palette.Card(body, new Thickness(16, 16, 16, 16));
            card.CornerRadius = new CornerRadius(14);

            // The shine sits above the card and must never eat clicks.
            Grid wrapper = new Grid();
            wrapper.Children.Add(card);
            CardHoverLift(wrapper, card);
            wrapper.Children.Add(Shine(index, 4));
            return wrapper;
        }

        // Subtle pointer-over lift for the hub cards. It only moves the card
        // by 2px (no shadow effect) and is skipped in performance mode.
        private static void CardHoverLift(FrameworkElement hit, Border card)
        {
            if (Palette.PerformanceMode) return;
            TranslateTransform lift = new TranslateTransform(0, 0);
            card.RenderTransform = lift;
            hit.MouseEnter += delegate { AnimateLift(lift, -2); };
            hit.MouseLeave += delegate { AnimateLift(lift, 0); };
        }

        private static void AnimateLift(TranslateTransform lift, double to)
        {
            DoubleAnimation move = new DoubleAnimation(to, TimeSpan.FromMilliseconds(150));
            move.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            lift.BeginAnimation(TranslateTransform.YProperty, move);
        }

        // Monochrome Roblox mark: a tilted rounded square with a square hole,
        // built from geometry so it stays crisp at any size.
        private static Path RobloxGlyph(double size, Brush fill)
        {
            RectangleGeometry outer = new RectangleGeometry(new Rect(2, 2, 20, 20), 3.5, 3.5);
            RectangleGeometry inner = new RectangleGeometry(new Rect(8.4, 8.4, 7.2, 7.2), 1.4, 1.4);
            CombinedGeometry mark = new CombinedGeometry(GeometryCombineMode.Exclude, outer, inner);
            mark.Transform = new RotateTransform(-13.5, 12, 12);

            Path path = new Path();
            path.Data = mark;
            path.Fill = fill;
            path.Stretch = Stretch.Uniform;
            path.Width = size;
            path.Height = size;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.IsHitTestVisible = false;
            return path;
        }

        // A soft band of light crosses one card at a time, then the next one.
        // The band is a gradient inside the card, so it adapts to any width.
        private static Grid Shine(int index, int total)
        {
            if (Palette.PerformanceMode) return new Grid();
            const int sweepMs = 850;
            const int gapMs = 320;
            int cycle = total * (sweepMs + gapMs);

            GradientStop lead = new GradientStop(Color.FromArgb(0, 255, 255, 255), -0.25);
            GradientStop core = new GradientStop(Color.FromArgb(40, 255, 255, 255), -0.08);
            GradientStop tail = new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.09);

            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new Point(0, 0);
            brush.EndPoint = new Point(1, 1);
            brush.GradientStops.Add(lead);
            brush.GradientStops.Add(core);
            brush.GradientStops.Add(tail);

            Border band = new Border();
            band.Background = brush;
            band.IsHitTestVisible = false;

            Grid overlay = new Grid();
            overlay.IsHitTestVisible = false;
            overlay.Children.Add(band);
            overlay.SizeChanged += delegate
            {
                overlay.Clip = new RectangleGeometry(
                    new Rect(0, 0, overlay.ActualWidth, overlay.ActualHeight), 14, 14);
            };

            int begin = index * (sweepMs + gapMs);
            Sweep(lead, begin, cycle, sweepMs, -0.25, 1.25);
            Sweep(core, begin, cycle, sweepMs, -0.08, 1.42);
            Sweep(tail, begin, cycle, sweepMs, 0.09, 1.59);
            return overlay;
        }

        private static void Sweep(GradientStop stop, int begin, int cycle, int sweepMs,
            double from, double to)
        {
            if (Palette.PerformanceMode) return;
            DoubleAnimationUsingKeyFrames animation = new DoubleAnimationUsingKeyFrames();
            animation.BeginTime = TimeSpan.FromMilliseconds(begin);
            animation.Duration = new Duration(TimeSpan.FromMilliseconds(cycle));
            animation.RepeatBehavior = RepeatBehavior.Forever;
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(from,
                KeyTime.FromTimeSpan(TimeSpan.Zero)));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(to,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(sweepMs)),
                new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(to,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(cycle))));
            Palette.ApplyLoopClock(stop, GradientStop.OffsetProperty, animation);
        }

        // ---------- hub ----------

        private UIElement BuildMain()
        {
            Grid main = new Grid();
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.55, GridUnitType.Star) });
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Grid left = new Grid();
            left.Margin = new Thickness(0, 0, 10, 0);
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel quickHead = new StackPanel();
            quickHead.Orientation = Orientation.Horizontal;

            Border quickTick = new Border();
            quickTick.Width = 3;
            quickTick.Height = 11;
            quickTick.CornerRadius = new CornerRadius(1.5);
            quickTick.Background = Palette.Accent;
            quickTick.Margin = new Thickness(0, 0, 7, 0);
            quickHead.Children.Add(quickTick);
            _quickTitle = Palette.Label(Locale.T("home.quick.title"), 9.5, Palette.Text, FontWeights.SemiBold);
            quickHead.Children.Add(_quickTitle);
            _quickHint = Palette.Label(Locale.T("home.quick.hint"), 10, Palette.Muted, FontWeights.Normal);
            _quickHint.Margin = new Thickness(8, 0, 0, 0);
            quickHead.Children.Add(_quickHint);
            // A small scrim keeps the caption readable over the wallpaper.
            Border quickHeadBox = new Border();
            quickHeadBox.Background = Palette.Scrim;
            quickHeadBox.CornerRadius = new CornerRadius(6);
            quickHeadBox.Padding = new Thickness(8, 3, 10, 3);
            quickHeadBox.HorizontalAlignment = HorizontalAlignment.Left;
            quickHeadBox.Margin = new Thickness(0, 0, 0, 7);
            quickHeadBox.Child = quickHead;

            Grid.SetRow(quickHeadBox, 0);
            left.Children.Add(quickHeadBox);

            UIElement quick = BuildQuickAccess();
            Grid.SetRow(quick, 1);
            left.Children.Add(quick);

            Border console = BuildConsole();
            console.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(console, 2);
            left.Children.Add(console);

            main.Children.Add(left);

            StackPanel right = new StackPanel();

            Border system = BuildSystemCard();
            system.Margin = new Thickness(0, 0, 0, 8);
            right.Children.Add(system);

            Border autoCard = BuildAutoCard();
            autoCard.Margin = new Thickness(0, 0, 0, 8);
            right.Children.Add(autoCard);

            Border langCard = BuildLanguageCard();
            langCard.Margin = new Thickness(0, 0, 0, 8);
            right.Children.Add(langCard);

            right.Children.Add(BuildCapCard());

            ScrollViewer rightScroll = new ScrollViewer();
            rightScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            rightScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            rightScroll.HorizontalAlignment = HorizontalAlignment.Right;
            rightScroll.Content = right;
            Grid.SetColumn(rightScroll, 1);
            main.Children.Add(rightScroll);

            main.SizeChanged += delegate
            {
                double width = main.ActualWidth / 2.55;
                if (width > 0) rightScroll.Width = width;
            };

            return main;
        }

        private UIElement BuildQuickAccess()
        {
            _quick = new Grid();
            _quickTiles[0] = Tile(IconFlag, Locale.T("home.quick.flags"), Locale.T("home.quick.flags.sub"),
                _tileFlagsBadge, 1);
            _quickTiles[1] = Tile(IconPresets, Locale.T("home.quick.presets"), Locale.T("home.quick.presets.sub"),
                _tilePresetsBadge, 2);
            _quickTiles[2] = Tile(IconLogs, Locale.T("home.quick.logs"), Locale.T("home.quick.logs.sub"),
                _tileLogsBadge, 4);
            _quickTiles[3] = Tile(IconSettings, Locale.T("home.quick.settings"), Locale.T("home.quick.settings.sub"),
                _tileSettingsBadge, 5);

            for (int i = 0; i < _quickTiles.Length; i++) _quick.Children.Add(_quickTiles[i]);
            LayoutQuickAccess(_vertical);
            return _quick;
        }
        private void LayoutQuickAccess(bool vertical)
        {
            if (_quick == null) return;

            _quick.ColumnDefinitions.Clear();
            _quick.RowDefinitions.Clear();

            int columns = vertical ? 1 : 2;
            for (int i = 0; i < columns; i++)
                _quick.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < (vertical ? 4 : 2); i++)
                _quick.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int i = 0; i < _quickTiles.Length; i++)
            {
                Button tile = _quickTiles[i];
                int column = i % columns;
                int row = i / columns;

                Grid.SetColumn(tile, column);
                Grid.SetRow(tile, row);
                tile.Height = vertical ? 68 : 84;
                tile.Margin = new Thickness(0, 0,
                    column < columns - 1 ? 8 : 0, row < (vertical ? 3 : 1) ? 8 : 0);
            }
        }

        private Button Tile(string icon, string title, string sub, TextBlock badge, int page)
        {
            Border iconBox = new Border();
            iconBox.Width = 40;
            iconBox.Height = 40;
            iconBox.CornerRadius = new CornerRadius(12);
            iconBox.Background = Palette.AccentDim;
            iconBox.BorderBrush = Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            iconBox.Child = Palette.Icon(icon, 18, Palette.ToolbarPrimary);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(12, 0, 0, 0);
            words.Children.Add(Palette.Label(title, 13, Palette.Text, FontWeights.SemiBold));
            TextBlock subLabel = Palette.Label(sub, 10.5, Palette.Muted, FontWeights.Normal);
            subLabel.Margin = new Thickness(0, 2, 0, 0);
            subLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            words.Children.Add(subLabel);

            Border badgeBox = new Border();
            badgeBox.Background = Palette.PanelAlt;
            badgeBox.BorderBrush = Palette.Line;
            badgeBox.BorderThickness = new Thickness(1);
            badgeBox.CornerRadius = new CornerRadius(20);
            badgeBox.Padding = new Thickness(10, 3, 10, 3);
            badgeBox.VerticalAlignment = VerticalAlignment.Center;
            badgeBox.Child = badge;

            TextBlock chevron = Palette.Label("›", 18, Palette.Muted, FontWeights.Normal);
            chevron.Margin = new Thickness(8, 0, 0, 0);
            chevron.VerticalAlignment = VerticalAlignment.Center;

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.Children.Add(iconBox);
            Grid.SetColumn(words, 1);
            content.Children.Add(words);
            Grid.SetColumn(badgeBox, 2);
            content.Children.Add(badgeBox);
            Grid.SetColumn(chevron, 3);
            content.Children.Add(chevron);

            Button button = new Button();
            button.Content = content;
            button.Height = 84;
            button.Padding = new Thickness(14, 10, 12, 10);
            button.Background = Palette.Panel;
            button.BorderBrush = Palette.Line;
            button.BorderThickness = new Thickness(1);
            button.Cursor = System.Windows.Input.Cursors.Hand;
            button.ToolTip = title;
            button.Template = TileTemplate();

            // The lift is a render transform, so hovering never moves the
            // neighbouring tiles.
            TranslateTransform lift = new TranslateTransform(0, 0);
            button.RenderTransform = lift;
            button.MouseEnter += delegate
            {
                button.Background = Palette.PanelAlt;
                button.BorderBrush = Palette.Accent;
                if (!Palette.PerformanceMode)
                    Palette.Animate(lift, TranslateTransform.YProperty, -2, 130);
            };
            button.MouseLeave += delegate
            {
                button.Background = Palette.Panel;
                button.BorderBrush = Palette.Line;
                if (!Palette.PerformanceMode)
                    Palette.Animate(lift, TranslateTransform.YProperty, 0, 170);
            };
            button.Click += delegate { _navigate(page); };
            return button;
        }

        private static ControlTemplate TileTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(FrameworkElement.MarginProperty,
                new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;

            Trigger press = new Trigger();
            press.Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty;
            press.Value = true;
            press.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "shell"));
            template.Triggers.Add(press);

            return template;
        }

        private Border BuildSystemCard()
        {
            StackPanel body = new StackPanel();
            StackPanel sysHead = new StackPanel();
            sysHead.Orientation = Orientation.Horizontal;
            Path sysGlyph = Palette.Icon(IconChip, 11, Palette.ToolbarPrimary);
            sysGlyph.Margin = new Thickness(0, 0, 7, 0);
            sysHead.Children.Add(sysGlyph);
            _systemTitle = Palette.Label(Locale.T("home.system.title"), 9.5, Palette.Muted, FontWeights.SemiBold);
            sysHead.Children.Add(_systemTitle);
            body.Children.Add(sysHead);

            Grid roblox = new Grid();
            roblox.Margin = new Thickness(0, 8, 0, 0);
            roblox.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            roblox.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _systemDot.Margin = new Thickness(0, 0, 7, 0);
            roblox.Children.Add(_systemDot);

            StackPanel words = new StackPanel();
            words.Children.Add(_systemRoblox);
            _systemBuild.Margin = new Thickness(0, 1, 0, 0);
            words.Children.Add(_systemBuild);
            Grid.SetColumn(words, 1);
            roblox.Children.Add(words);
            body.Children.Add(roblox);

            Border divider = Palette.Divider();
            divider.Margin = new Thickness(0, 4, 0, 2);
            body.Children.Add(divider);

            _systemTargetsLabel = Palette.Label(Locale.T("home.system.targets"), 10, Palette.Muted, FontWeights.Normal);
            body.Children.Add(InfoRow(_systemTargetsLabel, _systemTargets));
            _systemCatalogLabel = Palette.Label(Locale.T("home.system.catalog"), 10, Palette.Muted, FontWeights.Normal);
            body.Children.Add(InfoRow(_systemCatalogLabel, _systemCatalog));
            _systemVersionLabel = Palette.Label(Locale.T("home.system.version"), 10, Palette.Muted, FontWeights.Normal);
            body.Children.Add(InfoRow(_systemVersionLabel, _systemVersion));

            return Palette.Card(body);
        }
        private static StackPanel CardHead(string icon, string title)
        {
            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;

            Path glyph = Palette.Icon(icon, 11, Palette.ToolbarPrimary);
            glyph.Margin = new Thickness(0, 0, 7, 0);
            head.Children.Add(glyph);
            head.Children.Add(Palette.Label(title, 9.5, Palette.Muted, FontWeights.SemiBold));
            return head;
        }

        private static Grid InfoRow(TextBlock label, TextBlock value)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 4, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            row.Children.Add(label);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            value.TextAlignment = TextAlignment.Right;
            Grid.SetColumn(value, 1);
            row.Children.Add(value);

            return row;
        }

        private Border BuildLanguageCard()
        {
            StackPanel body = new StackPanel();

            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            Path glyph = Palette.Icon(IconSettings, 11, Palette.ToolbarPrimary);
            glyph.Margin = new Thickness(0, 0, 7, 0);
            head.Children.Add(glyph);
            _langTitle = Palette.Label(Locale.T("home.language.title"), 9.5, Palette.Muted, FontWeights.SemiBold);
            head.Children.Add(_langTitle);
            body.Children.Add(head);

            _langSub = Palette.Label(Locale.T("home.language.subtitle"), 10, Palette.Muted, FontWeights.Normal);
            _langSub.Margin = new Thickness(0, 6, 0, 10);
            _langSub.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(_langSub);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _langPt = MakeLangButton(Locale.T("home.language.pt"), Locale.Portuguese);
            _langEn = MakeLangButton(Locale.T("home.language.en"), Locale.English);
            _langEs = MakeLangButton(Locale.T("home.language.es"), Locale.Spanish);
            Grid.SetColumn(_langEn, 1);
            Grid.SetColumn(_langEs, 2);
            row.Children.Add(_langPt);
            row.Children.Add(_langEn);
            row.Children.Add(_langEs);
            body.Children.Add(row);

            UpdateLanguageButtons();
            return Palette.Card(body);
        }

        private Button MakeLangButton(string text, string code)
        {
            Button b = Palette.MakeButton(text, false);
            b.Padding = new Thickness(4, 5, 4, 5);
            b.Margin = new Thickness(0, 0, 5, 0);
            b.FontSize = 11.5;
            b.MinWidth = 0;
            b.Click += delegate { SetLanguage(code); };
            return b;
        }

        private void SetLanguage(string code)
        {
            string normalized = Locale.Normalize(code);
            if (normalized.Length == 0) normalized = Locale.Portuguese;
            if (string.Equals(_state.Settings.Language, normalized, StringComparison.Ordinal))
            {
                Locale.Set(normalized);
                UpdateLanguageButtons();
                return;
            }

            _state.Settings.Language = normalized;
            _state.Settings.Save();
            Locale.Set(normalized);
            UpdateLanguageButtons();
            _state.Log("INFO", string.Format(Locale.T("home.language.changed"), Locale.LanguageName(normalized)));
        }

        private void UpdateLanguageButtons()
        {
            string current = Locale.Normalize(_state.Settings.Language);
            if (current.Length == 0) current = Locale.Portuguese;
            StyleLangButton(_langPt, current == Locale.Portuguese, Locale.T("home.language.pt"));
            StyleLangButton(_langEn, current == Locale.English, Locale.T("home.language.en"));
            StyleLangButton(_langEs, current == Locale.Spanish, Locale.T("home.language.es"));
        }

        private static void StyleLangButton(Button button, bool active, string label)
        {
            if (button == null) return;
            button.Content = label;
            button.Background = active ? (Brush)Palette.Accent : Palette.ButtonSecondary;
            button.Foreground = active ? (Brush)Palette.PrimaryButtonText : Palette.Text;
            button.BorderBrush = active ? (Brush)Palette.Accent : Palette.Line;
        }

        public void ApplyLanguage()
        {
            try
            {
                if (_heroSub != null) _heroSub.Text = Locale.T("home.subtitle");
                if (_openRobloxButton != null) _openRobloxButton.Content = Locale.T("home.open_roblox");

                if (_quickTitle != null) _quickTitle.Text = Locale.T("home.quick.title");
                if (_quickHint != null) _quickHint.Text = Locale.T("home.quick.hint");

                if (_langTitle != null) _langTitle.Text = Locale.T("home.language.title");
                if (_langSub != null) _langSub.Text = Locale.T("home.language.subtitle");
                UpdateLanguageButtons();

                RebuildQuickAccess();
                RebuildCards();
                if (_clearConsoleButton != null) _clearConsoleButton.Content = Locale.T("home.console.clear");
                if (_consoleEmpty != null) _consoleEmpty.Text = Locale.T("home.console.empty");
                if (_editorButton != null) _editorButton.Content = Locale.T("home.actions.open_flags_editor");
                if (_applyFlagsButton != null) _applyFlagsButton.Content = Locale.T("home.actions.apply_flags");
                if (_openLogsButton != null) _openLogsButton.Content = Locale.T("home.console.open_logs");
                if (_consoleTitle != null) _consoleTitle.Text = Locale.T("home.console.title");
                if (_consoleSub != null) _consoleSub.Text = Locale.T("home.console.sub");
                if (_systemTitle != null) _systemTitle.Text = Locale.T("home.system.title");
                if (_systemTargetsLabel != null) _systemTargetsLabel.Text = Locale.T("home.system.targets");
                if (_systemCatalogLabel != null) _systemCatalogLabel.Text = Locale.T("home.system.catalog");
                if (_systemVersionLabel != null) _systemVersionLabel.Text = Locale.T("home.system.version");
                if (_autoTitle != null) _autoTitle.Text = Locale.T("home.auto_reapply.title");
                if (_autoLaunchLabel != null) _autoLaunchLabel.Text = Locale.T("home.auto_launch.sub");
                if (_capTitle != null) _capTitle.Text = Locale.T("home.fps.title");
                if (_capSub != null) _capSub.Text = Locale.T("home.fps.sub");
                if (_applyFpsButton != null) _applyFpsButton.Content = Locale.T("home.fps.apply");
                if (_updateButton != null) _updateButton.Content = Locale.T("home.update.action");
                if (_updateClose != null) _updateClose.ToolTip = Locale.T("home.update.close");
                if (_robloxUpdateButton != null) _robloxUpdateButton.Content = Locale.T("home.roblox_update.action");
                if (_robloxUpdateClose != null) _robloxUpdateClose.ToolTip = Locale.T("home.update.close");
                if (_updateTitle != null) _updateTitle.Text = Locale.T("home.update.title");
                if (_robloxUpdateTitle != null) _robloxUpdateTitle.Text = Locale.T("home.roblox_update.title");
                if (_updateRelease != null && _updateSub != null)
                {
                    string v = (_updateRelease.Version ?? _updateRelease.Tag ?? string.Empty).Trim();
                    if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase)) v = v.Substring(1);
                    _updateSub.Text = string.Format(Locale.T("home.update.sub"), v);
                }
                if (_robloxUpdateLatest != null && _robloxUpdateSub != null)
                {
                    RefreshRobloxUpdateBannerText();
                }

                Refresh();
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("idioma: ", "language: ", "idioma: ") + ex.Message);
            }
        }

        private void RebuildQuickAccess()
        {
            if (_quick == null) return;
            _quick.Children.Clear();
            Detach(_tileFlagsBadge);
            Detach(_tilePresetsBadge);
            Detach(_tileLogsBadge);
            Detach(_tileSettingsBadge);
            _quickTiles[0] = Tile(IconFlag, Locale.T("home.quick.flags"), Locale.T("home.quick.flags.sub"),
                _tileFlagsBadge, 1);
            _quickTiles[1] = Tile(IconPresets, Locale.T("home.quick.presets"), Locale.T("home.quick.presets.sub"),
                _tilePresetsBadge, 2);
            _quickTiles[2] = Tile(IconLogs, Locale.T("home.quick.logs"), Locale.T("home.quick.logs.sub"),
                _tileLogsBadge, 4);
            _quickTiles[3] = Tile(IconSettings, Locale.T("home.quick.settings"), Locale.T("home.quick.settings.sub"),
                _tileSettingsBadge, 5);
            for (int i = 0; i < _quickTiles.Length; i++) _quick.Children.Add(_quickTiles[i]);
            LayoutQuickAccess(_vertical);
        }

        private void RebuildCards()
        {
            if (_cards == null) return;
            _cards.Children.Clear();
            Detach(_flagsValue);
            Detach(_robloxValue);
            Detach(_offsetsValue);
            Detach(_appliedValue);
            Detach(_robloxSub);
            Detach(_offsetsSub);
            Detach(_appliedSub);
            _cardFlagsSub = Palette.Label(Locale.T("home.cards.current_set"), 11, Palette.Muted, FontWeights.Normal);
            _cardItems[0] = StatCard(IconFlag, Locale.T("home.cards.loaded_flags"), _flagsValue, _cardFlagsSub, 0);
            _cardItems[1] = StatCard(IconChip, Locale.T("home.cards.roblox"), _robloxValue, _robloxSub, 1, true);
            _cardItems[2] = StatCard(IconBolt, Locale.T("home.cards.offsets"), _offsetsValue, _offsetsSub, 2);
            _cardItems[3] = StatCard(IconPlay, Locale.T("home.cards.applied"), _appliedValue, _appliedSub, 3);
            for (int i = 0; i < _cardItems.Length; i++) _cards.Children.Add(_cardItems[i]);
            LayoutCards(_vertical);
        }

        private static void Detach(FrameworkElement element)
        {
            if (element == null) return;
            DependencyObject parent = LogicalTreeHelper.GetParent(element);
            Panel panel = parent as Panel;
            if (panel != null) { panel.Children.Remove(element); return; }
            Decorator decorator = parent as Decorator;
            if (decorator != null) { decorator.Child = null; return; }
            ContentControl content = parent as ContentControl;
            if (content != null) { content.Content = null; return; }
            ContentPresenter presenter = parent as ContentPresenter;
            if (presenter != null) { presenter.Content = null; return; }
        }
        private Border BuildAutoCard()
        {
            StackPanel auto = new StackPanel();
            StackPanel autoHead = new StackPanel();
            autoHead.Orientation = Orientation.Horizontal;
            Path autoGlyph = Palette.Icon(IconBolt, 11, Palette.ToolbarPrimary);
            autoGlyph.Margin = new Thickness(0, 0, 7, 0);
            autoHead.Children.Add(autoGlyph);
            _autoTitle = Palette.Label(Locale.T("home.auto_reapply.title"), 9.5, Palette.Muted, FontWeights.SemiBold);
            autoHead.Children.Add(_autoTitle);
            auto.Children.Add(autoHead);

            Grid autoRow = new Grid();
            autoRow.Margin = new Thickness(0, 8, 0, 0);
            autoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            autoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel autoLeft = new StackPanel();
            autoLeft.Orientation = Orientation.Horizontal;
            autoLeft.VerticalAlignment = VerticalAlignment.Center;
            autoLeft.Margin = new Thickness(0, 0, 10, 0);
            autoLeft.Children.Add(_autoDot);
            _autoText.Margin = new Thickness(8, 0, 0, 0);
            autoLeft.Children.Add(_autoText);
            autoRow.Children.Add(autoLeft);

            ToggleSwitch toggle = new ToggleSwitch(_state.Settings.AutoReapply);
            toggle.HorizontalAlignment = HorizontalAlignment.Right;
            toggle.VerticalAlignment = VerticalAlignment.Center;
            toggle.Changed += delegate
            {
                _state.Settings.AutoReapply = toggle.IsOn;
                _state.Settings.Save();
                _state.Log("INFO", toggle.IsOn ? Locale.T("home.auto.on_log") : Locale.T("home.auto.off_log"));
                Refresh();
            };
            Grid.SetColumn(toggle, 1);
            autoRow.Children.Add(toggle);

            auto.Children.Add(autoRow);

            Grid launchRow = new Grid();
            launchRow.Margin = new Thickness(0, 8, 0, 0);
            launchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            launchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _autoLaunchLabel = Palette.Label(Locale.T("home.auto_launch.sub"), 11.5, Palette.Text,
                FontWeights.Normal);
            _autoLaunchLabel.TextWrapping = TextWrapping.Wrap;
            _autoLaunchLabel.VerticalAlignment = VerticalAlignment.Center;
            _autoLaunchLabel.Margin = new Thickness(0, 0, 10, 0);
            launchRow.Children.Add(_autoLaunchLabel);

            ToggleSwitch launch = new ToggleSwitch(_state.Settings.AutoApplyOnLaunch);
            launch.HorizontalAlignment = HorizontalAlignment.Right;
            launch.VerticalAlignment = VerticalAlignment.Center;
            launch.Changed += delegate
            {
                _state.Settings.AutoApplyOnLaunch = launch.IsOn;
                _state.Settings.Save();
                _state.Log("INFO", launch.IsOn ? Locale.T("home.auto_launch.on_log") : Locale.T("home.auto_launch.off_log"));
            };
            Grid.SetColumn(launch, 1);
            launchRow.Children.Add(launch);
            auto.Children.Add(launchRow);

            return Palette.Card(auto);
        }
        private Border BuildCapCard()
        {
            StackPanel cap = new StackPanel();
            StackPanel capHead = new StackPanel();
            capHead.Orientation = Orientation.Horizontal;
            Path capGlyph = Palette.Icon(IconPlay, 11, Palette.ToolbarPrimary);
            capGlyph.Margin = new Thickness(0, 0, 7, 0);
            capHead.Children.Add(capGlyph);
            _capTitle = Palette.Label(Locale.T("home.fps.title"), 9.5, Palette.Muted, FontWeights.SemiBold);
            capHead.Children.Add(_capTitle);
            cap.Children.Add(capHead);

            _capSub = Palette.Label(Locale.T("home.fps.sub"), 10, Palette.Muted, FontWeights.Normal);
            _capSub.Margin = new Thickness(0, 6, 0, 0);
            _capSub.TextWrapping = TextWrapping.Wrap;
            cap.Children.Add(_capSub);

            WrapPanel capRow = new WrapPanel();
            capRow.Orientation = Orientation.Horizontal;
            capRow.Margin = new Thickness(0, 8, 0, 0);
            capRow.Children.Add(_cap);

            int[] presets = { 60, 144, 240, 360 };
            for (int i = 0; i < presets.Length; i++)
            {
                int value = presets[i];
                Button preset = Palette.MakeButton(value.ToString(CultureInfo.InvariantCulture), false);
                preset.FontFamily = Palette.Display;
                preset.Padding = new Thickness(9, 5, 9, 5);
                preset.Margin = new Thickness(6, 0, 0, 0);
                preset.Click += delegate { _cap.Text = value.ToString(CultureInfo.InvariantCulture); };
                capRow.Children.Add(preset);
            }

            Button max = Palette.MakeButton("Max", false);
            max.Padding = new Thickness(9, 5, 9, 5);
            max.Margin = new Thickness(6, 0, 0, 0);
            max.ToolTip = Locale.T("home.fps.max_tip");
            max.Click += delegate { _cap.Text = "999999"; };
            capRow.Children.Add(max);

            _applyFpsButton = Palette.MakeButton(Locale.T("home.fps.apply"), true);
            _applyFpsButton.Padding = new Thickness(12, 5, 12, 5);
            _applyFpsButton.Margin = new Thickness(10, 0, 0, 0);
            _applyFpsButton.Click += delegate { SetCap(); };
            capRow.Children.Add(_applyFpsButton);

            cap.Children.Add(capRow);
            return Palette.Card(cap);
        }
        private void SetCap()
        {
            int value;
            if (!int.TryParse((_cap.Text ?? string.Empty).Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out value) || value < 0 ||
                (value > 0 && value < 15))
            {
                _state.Log("WARN", Locale.T("home.cap.invalid"));
                return;
            }

            if (value == 0)
            {
                _state.SetFrameCap(0);
                _state.Log("OK", Locale.T("home.cap.disabled_log") +
                    (RobloxClient.Running() > 0 ? Locale.T("home.cap.restart_suffix_short") : string.Empty));
                Refresh();
                return;
            }

            ApplyResult result = _state.SetFrameCap(value);
            if (result == null) return;
            _state.Log("OK", string.Format(Locale.T("home.cap.set_log"), value) +
                (value > 240 ? Locale.T("home.cap.set_no_clamp") : string.Empty) +
                (RobloxClient.Running() > 0 ? Locale.T("home.cap.restart_suffix") : string.Empty));
            Refresh();
        }
        // ---------- update banner ----------

        private Border BuildUpdateBanner()
        {
            Border shell = new Border();
            shell.Margin = new Thickness(0, 0, 0, 10);
            shell.Padding = new Thickness(14, 10, 10, 10);
            shell.CornerRadius = new CornerRadius(10);
            shell.Background = Palette.Panel;
            shell.BorderBrush = Palette.Accent;
            shell.BorderThickness = new Thickness(1);
            shell.Visibility = Visibility.Collapsed;

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = new Border();
            iconBox.Width = 34;
            iconBox.Height = 34;
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.Background = Palette.AccentDim;
            iconBox.BorderBrush = Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.VerticalAlignment = VerticalAlignment.Top;
            iconBox.Margin = new Thickness(0, 2, 12, 0);
            iconBox.Child = Palette.Icon(
                "M12 3 A9 9 0 1 0 21 12 M21 3 V9 H15", 16, Palette.ToolbarPrimary);
            grid.Children.Add(iconBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(0, 0, 12, 0);
            words.Children.Add(_updateTitle);
            words.Children.Add(_updateSub);
            Grid.SetColumn(words, 1);
            grid.Children.Add(words);

            _updateButton = Palette.MakeButton(Locale.T("home.update.action"), true);
            _updateButton.Margin = new Thickness(0, 0, 8, 0);
            _updateButton.VerticalAlignment = VerticalAlignment.Top;
            _updateButton.MinWidth = 110;
            _updateButton.Click += delegate
            {
                _updateBanner.Visibility = Visibility.Collapsed;
                _navigate(7);
            };
            Grid.SetColumn(_updateButton, 2);
            grid.Children.Add(_updateButton);

            _updateClose = Palette.Label("X", 11, Palette.Muted, FontWeights.SemiBold);
            _updateClose.FontFamily = Palette.Display;
            _updateClose.Cursor = Cursors.Hand;
            _updateClose.Padding = new Thickness(6, 2, 6, 2);
            _updateClose.VerticalAlignment = VerticalAlignment.Top;
            _updateClose.HorizontalAlignment = HorizontalAlignment.Right;
            _updateClose.ToolTip = Locale.T("home.update.close");
            _updateClose.MouseLeftButtonUp += delegate
            {
                if (_updateRelease != null)
                    _dismissedUpdateVersion = (_updateRelease.Version ?? _updateRelease.Tag ?? string.Empty).Trim();
                _updateBanner.Visibility = Visibility.Collapsed;
            };
            Grid.SetColumn(_updateClose, 3);
            grid.Children.Add(_updateClose);

            shell.Child = grid;
            return shell;
        }

        private void QueueUpdateCheck()
        {
            // Programado: quando houver release nova no GitHub, mostra aviso na Home.
            // Segue a configuracao de verificacao automatica (nao posta nada).
            if (_updateCheckQueued) return;
            if (!_state.Settings.AutoUpdateCheck) return;
            _updateCheckQueued = true;

            Thread thread = new Thread(delegate()
            {
                AppRelease release = null;
                try
                {
                    release = AppUpdater.FetchLatest();
                }
                catch (Exception)
                {
                    return;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate()
                    {
                        ApplyUpdateRelease(release);
                    }));
                }
                catch (Exception)
                {
                    // Janela fechada durante a consulta.
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void ApplyUpdateRelease(AppRelease release)
        {
            if (release == null) return;

            string version = (release.Version ?? string.Empty).Trim();
            if (version.Length == 0) version = (release.Tag ?? string.Empty).Trim();
            if (version.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                version = version.Substring(1);
            if (version.Length == 0) return;

            int cmp = AppUpdater.CompareVersions(version, AppIcon.Version);
            if (cmp <= 0) return;
            if (string.Equals(_dismissedUpdateVersion, version, StringComparison.OrdinalIgnoreCase)) return;

            _updateRelease = release;
            _updateTitle.Text = Locale.T("home.update.title");
            _updateSub.Text = string.Format(Locale.T("home.update.sub"), version);
            _updateBanner.Visibility = Visibility.Visible;
            _state.Log("INFO", string.Format(Locale.L("atualização: v{0} (instalada: v{1})", "update: v{0} (installed: v{1})", "actualización: v{0} (instalada: v{1})"), version, AppIcon.Version));
        }

        internal void ShowUpdateNotice(string version)
        {
            AppRelease release = new AppRelease();
            release.Version = (version ?? string.Empty).Trim();
            release.Tag = release.Version.StartsWith("v", StringComparison.OrdinalIgnoreCase)
                ? release.Version : "v" + release.Version;
            release.PageUrl = AppUpdater.ReleasesPage;
            _updateRelease = release;
            _dismissedUpdateVersion = string.Empty;
            _updateTitle.Text = Locale.T("home.update.title");
            _updateSub.Text = string.Format(Locale.T("home.update.sub"), release.Version);
            _updateBanner.Visibility = Visibility.Visible;
        }

        // ---------- Roblox update banner ----------

        private Border BuildRobloxUpdateBanner()
        {
            Border shell = new Border();
            shell.Margin = new Thickness(0, 0, 0, 10);
            shell.Padding = new Thickness(12, 10, 10, 10);
            shell.CornerRadius = new CornerRadius(10);
            shell.Background = Palette.Panel;
            shell.BorderBrush = Palette.Amber;
            shell.BorderThickness = new Thickness(1);
            shell.Visibility = Visibility.Collapsed;

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = new Border();
            iconBox.Width = 40;
            iconBox.Height = 40;
            iconBox.CornerRadius = new CornerRadius(12);
            iconBox.Background = Palette.RobloxSurface();
            iconBox.BorderBrush = Palette.RobloxBlue;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            iconBox.Margin = new Thickness(0, 0, 13, 0);
            iconBox.Child = Palette.RobloxLogo(23, Brushes.White);
            grid.Children.Add(iconBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(0, 0, 12, 0);
            words.Children.Add(_robloxUpdateTitle);
            words.Children.Add(_robloxUpdateSub);
            Grid.SetColumn(words, 1);
            grid.Children.Add(words);

            _robloxUpdateButton = Palette.MakeButton(Locale.T("home.roblox_update.action"), true);
            _robloxUpdateButton.Margin = new Thickness(12, 0, 8, 0);
            _robloxUpdateButton.VerticalAlignment = VerticalAlignment.Center;
            _robloxUpdateButton.MinWidth = 110;
            _robloxUpdateButton.Padding = new Thickness(16, 8, 16, 8);
            _robloxUpdateButton.Click += delegate
            {
                if (_requestRobloxUpdate != null) _requestRobloxUpdate();
            };
            Grid.SetColumn(_robloxUpdateButton, 2);
            grid.Children.Add(_robloxUpdateButton);

            _robloxUpdateClose = Palette.Label("X", 11, Palette.Muted, FontWeights.SemiBold);
            _robloxUpdateClose.FontFamily = Palette.Display;
            _robloxUpdateClose.Cursor = Cursors.Hand;
            _robloxUpdateClose.Padding = new Thickness(6, 5, 6, 5);
            _robloxUpdateClose.VerticalAlignment = VerticalAlignment.Center;
            _robloxUpdateClose.HorizontalAlignment = HorizontalAlignment.Right;
            _robloxUpdateClose.ToolTip = Locale.T("home.update.close");
            _robloxUpdateClose.MouseLeftButtonUp += delegate
            {
                if (_robloxUpdateLatest != null)
                    _dismissedRobloxUpdateVersion = (_robloxUpdateLatest.Guid ?? string.Empty).Trim();
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
            };
            Grid.SetColumn(_robloxUpdateClose, 3);
            grid.Children.Add(_robloxUpdateClose);

            shell.Child = grid;
            return shell;
        }

        private void QueueRobloxUpdateCheck(bool force)
        {
            if (_robloxUpdateCheckQueued) return;

            DateTime now = DateTime.UtcNow;
            if (!force && (now - _lastRobloxUpdateCheck) < TimeSpan.FromMinutes(10))
            {
                // Throttled: still reconcile the banner with the cached
                // catalog so an update installed in Settings clears it right
                // away instead of lingering until the next network check.
                try
                {
                    VersionCatalogResult cached = VersionCatalog.Cached(4);
                    if (cached != null && cached.Versions.Count > 0)
                        ApplyRobloxUpdateLatest(cached.Versions[0]);
                }
                catch (Exception)
                {
                }
                return;
            }

            _robloxUpdateCheckQueued = true;
            _lastRobloxUpdateCheck = now;

            Thread thread = new Thread(delegate()
            {
                VersionCatalogResult result = null;
                try
                {
                    result = VersionCatalog.Refresh(4);
                    if (result == null || result.Versions.Count == 0)
                        result = VersionCatalog.Cached(4);
                }
                catch (Exception)
                {
                    try { result = VersionCatalog.Cached(4); } catch (Exception) { }
                }

                RobloxVersion latest = null;
                if (result != null && result.Versions.Count > 0)
                    latest = result.Versions[0];

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate()
                    {
                        _robloxUpdateCheckQueued = false;
                        ApplyRobloxUpdateLatest(latest);
                    }));
                }
                catch (Exception)
                {
                    _robloxUpdateCheckQueued = false;
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void ApplyRobloxUpdateLatest(RobloxVersion latest)
        {
            ClientInstall installed = RobloxClient.Newest();
            if (latest == null || string.IsNullOrEmpty(latest.Guid))
            {
                _robloxUpdateLatest = null;
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            string latestGuid = RobloxClient.NormalizeVersion(latest.Guid);
            if (installed == null)
            {
                // Sem Roblox instalado: nao e "desatualizado", e instalacao inicial.
                _robloxUpdateLatest = null;
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            string installedGuid = installed.Name;
            bool outdated = !RobloxClient.SameVersion(installedGuid, latestGuid);
            if (!outdated)
            {
                _robloxUpdateLatest = null;
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            if (string.Equals(_dismissedRobloxUpdateVersion, latestGuid, StringComparison.OrdinalIgnoreCase))
            {
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            bool sameNotice = _robloxUpdateLatest != null &&
                RobloxClient.SameVersion(_robloxUpdateLatest.Guid, latestGuid);
            _robloxUpdateLatest = latest;
            RefreshRobloxUpdateBannerText();
            _robloxUpdateBanner.Visibility = Visibility.Visible;

            if (!sameNotice)
            {
                _state.Log("INFO", string.Format(Locale.L("Roblox: atualização disponível {0} -> {1}", "Roblox: update available {0} -> {1}", "Roblox: actualización disponible {0} -> {1}"), installedGuid, latestGuid));
            }
        }

        private void RefreshRobloxUpdateBannerText()
        {
            if (_robloxUpdateLatest == null) return;

            ClientInstall installed = RobloxClient.Newest();
            string latestGuid = RobloxClient.NormalizeVersion(_robloxUpdateLatest.Guid ?? string.Empty);
            if (installed == null || RobloxClient.SameVersion(installed.Name, latestGuid))
            {
                _robloxUpdateLatest = null;
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            string installedGuid = installed.Name;

            string offsetsVersion;
            int offsetsCount;
            bool offsetsCacheExists;
            ReadOffsetsCache(out offsetsVersion, out offsetsCount, out offsetsCacheExists);

            bool offsetsMatchLatest = offsetsVersion.Length > 0 &&
                RobloxClient.SameVersion(offsetsVersion, latestGuid);
            bool offsetsMatchInstalled = offsetsVersion.Length > 0 &&
                RobloxClient.SameVersion(offsetsVersion, installedGuid);

            string compat;
            if (offsetsMatchLatest || offsetsMatchInstalled)
                compat = Locale.T("home.roblox_update.cache_recreate");
            else
                compat = Locale.T("home.roblox_update.cache_recreate_compat");

            _robloxUpdateTitle.Text = Locale.T("home.roblox_update.title");
            _robloxUpdateSub.Text = string.Format(Locale.T("home.roblox_update.sub"),
                installedGuid,
                latestGuid + " (" + (_robloxUpdateLatest.Version ?? Locale.L("mais recente", "latest", "más reciente")) + ")",
                compat + " " + Locale.T("home.roblox_update.cta"));
        }

        private static void ReadOffsetsCache(out string version, out int count, out bool exists)
        {
            version = string.Empty;
            count = 0;
            exists = false;
            try
            {
                string path = RvaCache.CachePath;
                exists = System.IO.File.Exists(path);
                if (!exists) return;
                JObj root = Json.ParseObject(System.IO.File.ReadAllText(path));
                version = root["version"] as string ?? string.Empty;
                JObj flags = root["flags"] as JObj;
                if (flags != null) count = flags.Count;
            }
            catch (Exception)
            {
                version = string.Empty;
                count = 0;
            }
        }

        // ---------- actions ----------

        private Grid BuildActions()
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 12);

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;

            _editorButton = Palette.MakeButton(Locale.T("home.actions.open_flags_editor"), false);
            _editorButton.Click += delegate { _openFlags(); };
            left.Children.Add(_editorButton);

            _applyFlagsButton = Palette.MakeButton(Locale.T("home.actions.apply_flags"), true);
            _applyFlagsButton.Click += delegate
            {
                ApplyResult result = _state.Apply();
                if (result != null) Refresh();
            };
            left.Children.Add(_applyFlagsButton);

            row.Children.Add(left);
            return row;
        }

        // ---------- console ----------

        private UIElement BuildLogList()
        {
            ItemsControl list = new ItemsControl();
            list.ItemsSource = _state.Logs;
            list.ItemTemplate = LogTemplate();
            list.Margin = new Thickness(0, 8, 0, 0);
            return list;
        }

        private static DataTemplate LogTemplate()
        {
            // Colours follow the live surface so the console stays readable on
            // light and coloured shells as well as on the stock black.
            string timeInk = Palette.ColorHex(Palette.Muted.Color);
            string levelInk = Palette.ColorHex(Palette.Text.Color);
            string textInk = Palette.ColorHex(Palette.TextSoft.Color);
            string repeatInk = Palette.ColorHex(Palette.Muted.Color);
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>" +
                "  <Grid Margin='0,2'>" +
                "    <Grid.ColumnDefinitions>" +
                "      <ColumnDefinition Width='66'/>" +
                "      <ColumnDefinition Width='50'/>" +
                "      <ColumnDefinition Width='*'/>" +
                "      <ColumnDefinition Width='40'/>" +
                "    </Grid.ColumnDefinitions>" +
                "    <TextBlock Grid.Column='0' Text='{Binding Time}' Foreground='" + timeInk + "'" +
                "               FontFamily='Consolas' FontSize='10.5'/>" +
                "    <TextBlock Grid.Column='1' Text='{Binding Level}' Foreground='" + levelInk + "'" +
                "               FontFamily='Consolas' FontSize='10.5' FontWeight='Bold'/>" +
                "    <TextBlock Grid.Column='2' Text='{Binding Text}' Foreground='" + textInk + "'" +
                "               FontFamily='Consolas' FontSize='11.5' TextTrimming='CharacterEllipsis'/>" +
                "    <TextBlock Grid.Column='3' Text='{Binding RepeatLabel}' Foreground='" + repeatInk + "'" +
                "               FontFamily='Consolas' FontSize='10.5' HorizontalAlignment='Right'/>" +
                "  </Grid>" +
                "</DataTemplate>";

            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private Border BuildConsole()
        {
            Grid body = new Grid();
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel title = new StackPanel();
            StackPanel consoleHead = new StackPanel();
            consoleHead.Orientation = Orientation.Horizontal;
            Path consoleGlyph = Palette.Icon(IconLogs, 11, Palette.ToolbarPrimary);
            consoleGlyph.Margin = new Thickness(0, 0, 7, 0);
            consoleHead.Children.Add(consoleGlyph);
            _consoleTitle = Palette.Label(Locale.T("home.console.title"), 9.5, Palette.Muted, FontWeights.SemiBold);
            consoleHead.Children.Add(_consoleTitle);
            title.Children.Add(consoleHead);
            _consoleSub = Palette.Label(Locale.T("home.console.sub"), 10, Palette.Muted, FontWeights.Normal);
            _consoleSub.Margin = new Thickness(18, 4, 0, 0);
            title.Children.Add(_consoleSub);
            head.Children.Add(title);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            _openLogsButton = Palette.MakeButton(Locale.T("home.console.open_logs"), false);
            _openLogsButton.Padding = new Thickness(10, 4, 10, 4);
            _openLogsButton.Margin = new Thickness(0, 0, 8, 0);
            _openLogsButton.Click += delegate { _navigate(4); };
            actions.Children.Add(_openLogsButton);

            _clearConsoleButton = Palette.MakeButton(Locale.T("home.console.clear"), false);
            _clearConsoleButton.Padding = new Thickness(10, 4, 10, 4);
            _clearConsoleButton.Click += delegate
            {
                _state.Logs.Clear();
                Refresh();
            };
            actions.Children.Add(_clearConsoleButton);
            Grid.SetColumn(actions, 1);
            head.Children.Add(actions);

            body.Children.Add(head);

            Grid area = new Grid();
            area.Children.Add(_consoleScroll);
            _consoleEmpty.Text = Locale.T("home.console.empty");
            area.Children.Add(_consoleEmpty);
            Grid.SetRow(area, 1);
            body.Children.Add(area);

            Border card = Palette.Card(body);
            card.Margin = new Thickness(0, 0, 0, 0);
            return card;
        }
        private void ScrollConsole()
        {
            // Apply() logs dozens of lines in a row; one queued refresh per
            // burst is enough and keeps the process and folder scans rare.
            if (_consoleRefreshQueued) return;
            _consoleRefreshQueued = true;

            Dispatcher.BeginInvoke(new Action(delegate
            {
                _consoleRefreshQueued = false;
                _consoleScroll.ScrollToEnd();
                Refresh();
            }), DispatcherPriority.Background);
        }
    }
}
