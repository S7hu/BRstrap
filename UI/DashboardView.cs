// Home hub: status cards, quick access, live controls, actions, console.
using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
        private const string IconPresets = "M4 5 H20 V8 H4 Z M4 10.5 H20 V13.5 H4 Z M4 16 H14 V19 H4 Z";
        private const string IconSettings = "M4 6 H20 V8 H4 Z M4 16 H20 V18 H4 Z M9 4 V10 H11 V4 Z M14 14 V20 H16 V14 Z";
        private const string IconLogs = "M5 4 H19 V6 H5 Z M5 9 H19 V11 H5 Z M5 14 H19 V16 H5 Z M5 19 H14 V21 H5 Z";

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
        private WrapPanel _capRow;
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

        public DashboardView(AppState state, Action<int> navigate, Action openFlags, Action requestRobloxUpdate)
        {
            _state = state;
            _navigate = navigate;
            _openFlags = openFlags;
            _requestRobloxUpdate = requestRobloxUpdate;

            Margin = new Thickness(20, 14, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _flagsValue = Big("0");
            _robloxValue = Big("--");
            _robloxSub = Palette.Label("verificando", 11, Palette.Muted, FontWeights.Normal);
            _offsetsValue = Big("0");
            _offsetsSub = Palette.Label(string.Empty, 11, Palette.Muted, FontWeights.Normal);
            _appliedValue = Big("0");
            _appliedSub = Palette.Label("nunca", 11, Palette.Muted, FontWeights.Normal);
            _autoText = Palette.Label(string.Empty, 12, Palette.Text, FontWeights.Normal);
            _autoDot = Palette.Dot(Palette.Accent, 7);
            _cap = Palette.MakeField("0");
            _cap.Width = 96;
            _cap.FontFamily = Palette.Mono;
            _cap.Text = state.Settings.FrameCap.ToString(CultureInfo.InvariantCulture);

            _updateTitle = Palette.Label("Nova atualizacao disponivel", 12.5, Palette.Text, FontWeights.SemiBold);
            _updateTitle.FontFamily = Palette.Display;
            _updateSub = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _updateSub.TextWrapping = TextWrapping.Wrap;
            _updateSub.Margin = new Thickness(0, 2, 0, 0);
            _updateBanner = BuildUpdateBanner();

            _robloxUpdateTitle = Palette.Label("Atualizacao do Roblox disponivel", 12.5, Palette.Text, FontWeights.SemiBold);
            _robloxUpdateTitle.FontFamily = Palette.Display;
            _robloxUpdateSub = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _robloxUpdateSub.TextWrapping = TextWrapping.Wrap;
            _robloxUpdateSub.Margin = new Thickness(0, 2, 0, 0);
            _robloxUpdateBanner = BuildRobloxUpdateBanner();

            _tileFlagsBadge = Palette.MonoLabel("0", 9.5, Palette.Muted);
            _tilePresetsBadge = Palette.MonoLabel("0", 9.5, Palette.Muted);
            _tileLogsBadge = Palette.MonoLabel("0", 9.5, Palette.Muted);
            _tileSettingsBadge = Palette.MonoLabel("v" + AppIcon.Version, 9.5, Palette.Muted);

            _systemRoblox = Palette.Label("verificando", 11.5, Palette.Text, FontWeights.Normal);
            _systemBuild = Palette.MonoLabel("build --", 9.5, Palette.Muted);
            _systemTargets = Palette.Label("--", 10, Palette.Muted, FontWeights.Normal);
            _systemCatalog = Palette.Label("--", 10, Palette.Muted, FontWeights.Normal);
            _systemVersion = Palette.Label("--", 10, Palette.Muted, FontWeights.Normal);
            _systemTargets.FontFamily = Palette.Display;
            _systemCatalog.FontFamily = Palette.Display;
            _systemVersion.FontFamily = Palette.Display;
            _systemDot = Palette.Dot(Palette.Muted, 7);

            _consoleEmpty = Palette.Label("sem eventos ainda", 11, Palette.Muted, FontWeights.Normal);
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

            state.LogAdded += delegate { ScrollConsole(); };
            Refresh();
            QueueUpdateCheck();
            QueueRobloxUpdateCheck(false);
        }

        public void Refresh()
        {
            _flagsValue.Text = _state.Loaded.Count.ToString(CultureInfo.InvariantCulture);
            _offsetsValue.Text = _state.Catalog.Flags.Count.ToString(CultureInfo.InvariantCulture);
            _offsetsSub.Text = _state.Catalog.External ? "arquivo externo" : "catalogo embutido";
            _appliedValue.Text = _state.AppliedCount.ToString(CultureInfo.InvariantCulture);
            _appliedSub.Text = _state.LastApplyText;

            if (_state.MemoryRunning && _state.MemoryTotal > 0)
            {
                _appliedValue.Text = _state.MemoryApplied.ToString(CultureInfo.InvariantCulture);
                _appliedSub.Text = "de " + _state.MemoryTotal.ToString(CultureInfo.InvariantCulture) +
                                    " na memória";
            }

            _appliedValue.Foreground = _state.MemoryRunning && _state.MemoryApplied > 0
                ? (Brush)Palette.Accent : Palette.Text;

            int running = RobloxClient.Running();
            ClientInstall install = RobloxClient.Newest();

            if (install == null)
            {
                _robloxValue.Text = "Sem cliente";
                _robloxValue.Foreground = Palette.Text;
                _robloxSub.Text = "Roblox não instalado";
                _systemRoblox.Text = "Roblox não instalado";
                _systemBuild.Text = "build --";
                _systemDot.Background = Palette.Bad;
                _heroStatusText.Text = "Roblox não instalado";
                _heroStatusDot.Background = Palette.Bad;
            }
            else if (running > 0)
            {
                _robloxValue.Text = "Rodando";
                _robloxValue.Foreground = Palette.Accent;
                _robloxSub.Text = "build " + install.Version;
                _systemRoblox.Text = "Roblox rodando";
                _systemBuild.Text = "build " + install.Version;
                _systemDot.Background = Palette.Accent;
                _heroStatusText.Text = "Roblox rodando";
                _heroStatusDot.Background = Palette.Accent;
            }
            else
            {
                _robloxValue.Text = "Parado";
                _robloxValue.Foreground = Palette.Text;
                _robloxSub.Text = "build " + install.Version;
                _systemRoblox.Text = "Roblox parado";
                _systemBuild.Text = "build " + install.Version;
                _systemDot.Background = Palette.Muted;
                _heroStatusText.Text = "Roblox parado";
                _heroStatusDot.Background = Palette.Muted;
            }

            bool auto = _state.Settings.AutoReapply;
            _autoText.Text = auto
                ? "Ligado, a cada " + _state.Settings.IntervalSeconds + " s"
                : "Desligado";
            _autoDot.Background = auto ? Palette.Accent : Palette.Muted;

            if (_capRow != null)
            {
                bool capLocked = _state.Settings.PresetOnly;
                _capRow.IsEnabled = !capLocked;
                _capRow.Opacity = capLocked ? 0.45 : 1.0;
                _capRow.ToolTip = capLocked
                    ? "bloqueado no modo presets: carregue um preset"
                    : null;
            }

            _consoleEmpty.Visibility = _state.Logs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            _tileFlagsBadge.Text = _state.Loaded.Count.ToString(CultureInfo.InvariantCulture);
            _tilePresetsBadge.Text = Library.Presets().Length.ToString(CultureInfo.InvariantCulture);
            _tileLogsBadge.Text = _state.Logs.Count.ToString(CultureInfo.InvariantCulture);
            _tileSettingsBadge.Text = "v" + AppIcon.Version;

            _systemTargets.Text = ClientSettings.Describe();
            _systemCatalog.Text = _state.Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) +
                                  " · " + (_state.Catalog.External ? "externo" : "embutido");
            _systemVersion.Text = AppIcon.Version;

            QueueRobloxUpdateCheck(false);
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            // Hero band: the wallpaper is still visible, but a gradient wash
            // keeps the title readable over a busy picture.
            Border hero = new Border();
            hero.Margin = new Thickness(0, 0, 0, 12);
            hero.Padding = new Thickness(16, 13, 16, 13);
            hero.CornerRadius = new CornerRadius(12);
            hero.BorderThickness = new Thickness(1);
            hero.BorderBrush = Palette.Line;

            LinearGradientBrush wash = new LinearGradientBrush();
            wash.StartPoint = new Point(0, 0);
            wash.EndPoint = new Point(1, 0);
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(244, 11, 12, 14), 0));
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(210, 11, 12, 14), 0.55));
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(150, 11, 12, 14), 1));
            hero.Background = wash;

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;

            Border markBox = new Border();
            markBox.Width = 40;
            markBox.Height = 40;
            markBox.CornerRadius = new CornerRadius(11);
            markBox.Background = Palette.AccentDim;
            markBox.BorderBrush = Palette.Line;
            markBox.BorderThickness = new Thickness(1);
            markBox.VerticalAlignment = VerticalAlignment.Center;

            Image mark = new Image();
            mark.Source = AppIcon.Mark();
            mark.Width = 22;
            mark.Height = 22;
            mark.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);
            markBox.Child = mark;
            left.Children.Add(markBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(12, 0, 0, 0);

            TextBlock wordmark = Palette.Label("BRstrap", 25, Palette.Text, FontWeights.Bold);
            wordmark.FontFamily = Palette.Display;
            words.Children.Add(wordmark);

            TextBlock sub = Palette.Label("FastFlags e desempenho · central de controle", 11.5,
                Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(sub);
            left.Children.Add(words);
            header.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;

            Border pill = new Border();
            pill.Background = new SolidColorBrush(Color.FromArgb(160, 5, 5, 6));
            pill.BorderBrush = Palette.Line;
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(11, 4, 13, 4);
            pill.Margin = new Thickness(0, 0, 10, 0);
            pill.VerticalAlignment = VerticalAlignment.Center;

            StackPanel pillLine = new StackPanel();
            pillLine.Orientation = Orientation.Horizontal;

            _heroStatusDot = Palette.Dot(Palette.Muted, 6);
            _heroStatusDot.Margin = new Thickness(0, 0, 7, 0);
            pillLine.Children.Add(_heroStatusDot);

            _heroStatusText = Palette.Label("verificando", 10.5, Palette.Text, FontWeights.Normal);
            pillLine.Children.Add(_heroStatusText);

            pill.Child = pillLine;
            right.Children.Add(pill);

            Button play = Palette.MakeButton("Abrir Roblox", false);
            play.Margin = new Thickness(0);
            play.VerticalAlignment = VerticalAlignment.Center;
            play.Click += delegate
            {
                string error;
                int pid = RobloxClient.Launch(out error);
                if (pid == 0) _state.Log("WARN", "falha ao abrir o Roblox: " + error);
                else _state.Log("OK", "Roblox aberto (pid " + pid + ")");
            };
            right.Children.Add(play);

            Grid.SetColumn(right, 1);
            header.Children.Add(right);

            hero.Child = header;
            Palette.AddHeroSheen(hero, 0);
            return hero;
        }

        // ---------- cards ----------

        private static TextBlock Big(string text)
        {
            TextBlock block = Palette.Label(text, 30, Palette.Text, FontWeights.Bold);
            block.FontFamily = Palette.Display;
            block.Margin = new Thickness(0, 2, 0, 0);
            return block;
        }

        private UIElement BuildCards()
        {
            _cards = new Grid();
            _cards.Margin = new Thickness(0, 0, 0, 12);

            _cardItems[0] = StatCard(IconFlag, "flags carregadas", _flagsValue,
                Palette.Label("no conjunto atual", 11, Palette.Muted, FontWeights.Normal), 0);
            _cardItems[1] = StatCard(IconChip, "roblox", _robloxValue, _robloxSub, 1, true);
            _cardItems[2] = StatCard(IconBolt, "offsets", _offsetsValue, _offsetsSub, 2);
            _cardItems[3] = StatCard(IconPlay, "aplicadas", _appliedValue, _appliedSub, 3);

            for (int i = 0; i < _cardItems.Length; i++) _cards.Children.Add(_cardItems[i]);
            LayoutCards(false);
            return _cards;
        }

        public void SetVertical(bool vertical)
        {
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

            Border tick = new Border();
            tick.Width = 22;
            tick.Height = 2;
            tick.CornerRadius = new CornerRadius(1);
            tick.Background = Palette.Accent;
            tick.HorizontalAlignment = HorizontalAlignment.Left;
            tick.Margin = new Thickness(0, 0, 0, 9);
            body.Children.Add(tick);

            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;

            Border iconBox = new Border();
            iconBox.Width = 24;
            iconBox.Height = 24;
            iconBox.CornerRadius = new CornerRadius(7);
            iconBox.Background = roblox ? Palette.PanelAlt : (Brush)Palette.AccentDim;
            iconBox.Margin = new Thickness(0, 0, 8, 0);
            iconBox.Child = roblox
                ? (UIElement)RobloxGlyph(15, Palette.Text)
                : Palette.Icon(icon, 12, Palette.ToolbarPrimary);
            head.Children.Add(iconBox);
            head.Children.Add(Palette.Label(title.ToUpperInvariant(), 9.5, Palette.Muted, FontWeights.SemiBold));
            body.Children.Add(head);

            value.Margin = new Thickness(0, 7, 0, 0);
            body.Children.Add(value);
            sub.Margin = new Thickness(0, 2, 0, 0);
            body.Children.Add(sub);

            Border card = Palette.Card(body, new Thickness(14, 12, 14, 12));
            card.CornerRadius = new CornerRadius(10);

            // The shine sits above the card and must never eat clicks.
            Grid wrapper = new Grid();
            wrapper.Children.Add(card);
            wrapper.Children.Add(Shine(index, 4));
            return wrapper;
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
                    new Rect(0, 0, overlay.ActualWidth, overlay.ActualHeight), 10, 10);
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
            stop.BeginAnimation(GradientStop.OffsetProperty, animation);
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
            quickHead.Children.Add(Palette.Label("ACESSO RÁPIDO", 9.5, Palette.Text, FontWeights.SemiBold));
            TextBlock quickHint = Palette.Label("tudo em um só lugar", 10, Palette.Muted, FontWeights.Normal);
            quickHint.Margin = new Thickness(8, 0, 0, 0);
            quickHead.Children.Add(quickHint);

            // A small scrim keeps the caption readable over the wallpaper.
            Border quickHeadBox = new Border();
            quickHeadBox.Background = new SolidColorBrush(Color.FromArgb(165, 5, 5, 6));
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
            _quickTiles[0] = Tile(IconFlag, "FastFlags", "editor, tabela e importação",
                _tileFlagsBadge, 1);
            _quickTiles[1] = Tile(IconPresets, "Presets", "conjuntos salvos em disco",
                _tilePresetsBadge, 2);
            _quickTiles[2] = Tile(IconLogs, "Logs", "eventos e histórico ao vivo",
                _tileLogsBadge, 4);
            _quickTiles[3] = Tile(IconSettings, "Configurações", "versões, caminhos e backups",
                _tileSettingsBadge, 5);

            for (int i = 0; i < _quickTiles.Length; i++) _quick.Children.Add(_quickTiles[i]);
            LayoutQuickAccess(false);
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
                tile.Height = vertical ? 62 : 80;
                tile.Margin = new Thickness(0, 0,
                    column < columns - 1 ? 8 : 0, row < (vertical ? 3 : 1) ? 8 : 0);
            }
        }

        private Button Tile(string icon, string title, string sub, TextBlock badge, int page)
        {
            Border iconBox = new Border();
            iconBox.Width = 34;
            iconBox.Height = 34;
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.Background = Palette.AccentDim;
            iconBox.BorderBrush = Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            iconBox.Child = Palette.Icon(icon, 16, Palette.ToolbarPrimary);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(10, 0, 0, 0);
            words.Children.Add(Palette.Label(title, 12.5, Palette.Text, FontWeights.SemiBold));
            TextBlock subLabel = Palette.Label(sub, 10, Palette.Muted, FontWeights.Normal);
            subLabel.Margin = new Thickness(0, 1, 0, 0);
            subLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            words.Children.Add(subLabel);

            Border badgeBox = new Border();
            badgeBox.Background = Palette.PanelAlt;
            badgeBox.BorderBrush = Palette.Line;
            badgeBox.BorderThickness = new Thickness(1);
            badgeBox.CornerRadius = new CornerRadius(4);
            badgeBox.Padding = new Thickness(6, 2, 6, 2);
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
            button.Height = 80;
            button.Padding = new Thickness(12, 8, 10, 8);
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
                Animate(lift, TranslateTransform.YProperty, -2, 130);
            };
            button.MouseLeave += delegate
            {
                button.Background = Palette.Panel;
                button.BorderBrush = Palette.Line;
                Animate(lift, TranslateTransform.YProperty, 0, 170);
            };
            button.Click += delegate { _navigate(page); };
            return button;
        }

        private static ControlTemplate TileTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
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
            body.Children.Add(CardHead(IconChip, "SISTEMA"));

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

            body.Children.Add(InfoRow("alvos", _systemTargets));
            body.Children.Add(InfoRow("catálogo", _systemCatalog));
            body.Children.Add(InfoRow("versão", _systemVersion));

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

        private static Grid InfoRow(string label, TextBlock value)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 4, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            row.Children.Add(Palette.Label(label, 10, Palette.Muted, FontWeights.Normal));
            value.HorizontalAlignment = HorizontalAlignment.Right;
            value.TextAlignment = TextAlignment.Right;
            Grid.SetColumn(value, 1);
            row.Children.Add(value);

            return row;
        }

        private Border BuildAutoCard()
        {
            StackPanel auto = new StackPanel();
            auto.Children.Add(CardHead(IconBolt, "AUTO-REAPPLY"));

            Grid autoRow = new Grid();
            autoRow.Margin = new Thickness(0, 8, 0, 0);
            autoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            autoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            autoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel autoLeft = new StackPanel();
            autoLeft.Orientation = Orientation.Horizontal;
            autoLeft.Children.Add(_autoDot);
            _autoText.Margin = new Thickness(8, 0, 0, 0);
            autoLeft.Children.Add(_autoText);
            autoRow.Children.Add(autoLeft);

            ToggleSwitch toggle = new ToggleSwitch(_state.Settings.AutoReapply);
            toggle.HorizontalAlignment = HorizontalAlignment.Right;
            toggle.Changed += delegate
            {
                _state.Settings.AutoReapply = toggle.IsOn;
                _state.Settings.Save();
                _state.Log("INFO", "auto-reapply " + (toggle.IsOn ? "ligado" : "desligado"));
                Refresh();
            };
            Grid.SetColumn(toggle, 2);
            autoRow.Children.Add(toggle);

            auto.Children.Add(autoRow);

            Grid launchRow = new Grid();
            launchRow.Margin = new Thickness(0, 8, 0, 0);
            launchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            launchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            launchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock launchLabel = Palette.Label("aplicar ao abrir o Roblox", 11.5, Palette.Text,
                FontWeights.Normal);
            launchRow.Children.Add(launchLabel);

            ToggleSwitch launch = new ToggleSwitch(_state.Settings.AutoApplyOnLaunch);
            launch.HorizontalAlignment = HorizontalAlignment.Right;
            launch.Changed += delegate
            {
                _state.Settings.AutoApplyOnLaunch = launch.IsOn;
                _state.Settings.Save();
                _state.Log("INFO", "aplicar ao abrir " + (launch.IsOn ? "ligado" : "desligado"));
            };
            Grid.SetColumn(launch, 2);
            launchRow.Children.Add(launch);
            auto.Children.Add(launchRow);

            Grid intervalRow = new Grid();
            intervalRow.Margin = new Thickness(0, 8, 0, 0);
            intervalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            intervalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            intervalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock intervalLabel = Palette.Label("intervalo", 11.5, Palette.Text,
                FontWeights.Normal);
            intervalRow.Children.Add(intervalLabel);

            StackPanel intervalRight = new StackPanel();
            intervalRight.Orientation = Orientation.Horizontal;
            intervalRight.HorizontalAlignment = HorizontalAlignment.Right;

            string currentInterval = _state.Settings.IntervalSeconds.ToString(CultureInfo.InvariantCulture);
            ComboBox interval = Palette.MakeCombo("1", "2", "3", "5", "10", "30", "60");
            interval.FontFamily = Palette.Display;
            interval.Width = 70;
            bool hasInterval = false;
            for (int i = 0; i < interval.Items.Count; i++)
            {
                if (string.Equals(interval.Items[i] as string, currentInterval, StringComparison.Ordinal))
                {
                    hasInterval = true;
                    break;
                }
            }
            if (!hasInterval) interval.Items.Add(currentInterval);
            interval.SelectedItem = currentInterval;
            interval.SelectionChanged += delegate
            {
                int seconds;
                if (!int.TryParse(interval.SelectedItem as string, NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out seconds))
                    return;

                _state.Settings.IntervalSeconds = seconds;
                _state.Settings.Save();
                _state.Log("INFO", "intervalo do auto-reapply: " + seconds + " s");
                Refresh();
            };
            intervalRight.Children.Add(interval);

            TextBlock unit = Palette.Label("s", 11, Palette.Muted, FontWeights.Normal);
            unit.Margin = new Thickness(6, 0, 0, 0);
            unit.VerticalAlignment = VerticalAlignment.Center;
            intervalRight.Children.Add(unit);

            Grid.SetColumn(intervalRight, 2);
            intervalRow.Children.Add(intervalRight);
            auto.Children.Add(intervalRow);

            return Palette.Card(auto);
        }

        private Border BuildCapCard()
        {
            StackPanel cap = new StackPanel();
            cap.Children.Add(CardHead(IconPlay, "FRAMERATE CAP"));

            WrapPanel capRow = new WrapPanel();
            capRow.Orientation = Orientation.Horizontal;
            capRow.Margin = new Thickness(0, 8, 0, 0);
            capRow.Children.Add(_cap);
            _capRow = capRow;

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

            Button max = Palette.MakeButton("Máx", false);
            max.Padding = new Thickness(9, 5, 9, 5);
            max.Margin = new Thickness(6, 0, 0, 0);
            max.ToolTip = "sem limite prático (999999, acima do clamp de 240)";
            max.Click += delegate { _cap.Text = "999999"; };
            capRow.Children.Add(max);

            Button set = Palette.MakeButton("Definir", true);
            set.Padding = new Thickness(12, 5, 12, 5);
            set.Margin = new Thickness(10, 0, 0, 0);
            set.Click += delegate { SetCap(); };
            capRow.Children.Add(set);

            cap.Children.Add(capRow);
            return Palette.Card(cap);
        }

        private void SetCap()
        {
            if (_state.Settings.PresetOnly)
            {
                _state.Log("WARN", "modo presets: framerate cap está bloqueado; " +
                    "carregue um preset na página Presets");
                Refresh();
                return;
            }

            int value;
            if (!int.TryParse((_cap.Text ?? string.Empty).Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out value) || value < 0 ||
                (value > 0 && value < 15))
            {
                _state.Log("WARN", "framerate cap invalido: 0 para desligar, ou 15 ou mais");
                return;
            }

            if (value == 0)
            {
                _state.SetFrameCap(0);
                _state.Log("OK", "framerate cap desligado: GlobalBasicSettings restaurado" +
                    (RobloxClient.Running() > 0 ? " • reinicie o Roblox" : string.Empty));
                Refresh();
                return;
            }

            ApplyResult result = _state.SetFrameCap(value);
            if (result == null) return;
            _state.Log("OK", "framerate cap definido em " + value +
                (value > 240 ? " (sem clamp de 240: flags de FPS + GlobalBasicSettings)" : string.Empty) +
                (RobloxClient.Running() > 0 ? " • reinicie o Roblox para aplicar o novo teto" : string.Empty));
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

            Button update = Palette.MakeButton("Atualizar", true);
            update.Margin = new Thickness(0, 0, 8, 0);
            update.VerticalAlignment = VerticalAlignment.Top;
            update.MinWidth = 110;
            update.Click += delegate
            {
                _updateBanner.Visibility = Visibility.Collapsed;
                _navigate(7);
            };
            Grid.SetColumn(update, 2);
            grid.Children.Add(update);

            TextBlock close = Palette.Label("X", 11, Palette.Muted, FontWeights.SemiBold);
            close.FontFamily = Palette.Display;
            close.Cursor = Cursors.Hand;
            close.Padding = new Thickness(6, 2, 6, 2);
            close.VerticalAlignment = VerticalAlignment.Top;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.ToolTip = "Fechar";
            close.MouseLeftButtonUp += delegate
            {
                if (_updateRelease != null)
                    _dismissedUpdateVersion = (_updateRelease.Version ?? _updateRelease.Tag ?? string.Empty).Trim();
                _updateBanner.Visibility = Visibility.Collapsed;
            };
            Grid.SetColumn(close, 3);
            grid.Children.Add(close);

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
            _updateTitle.Text = "Atualizacao disponivel";
            _updateSub.Text = "BRstrap v" + version + " esta disponivel no GitHub. Clique em Atualizar para instalar.";
            _updateBanner.Visibility = Visibility.Visible;
            _state.Log("INFO", "atualizacao disponivel: v" + version + " (instalada: v" + AppIcon.Version + ")");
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
            _updateTitle.Text = "Atualizacao disponivel";
            _updateSub.Text = "BRstrap v" + release.Version + " esta disponivel no GitHub. Clique em Atualizar para instalar.";
            _updateBanner.Visibility = Visibility.Visible;
        }

        // ---------- Roblox update banner ----------

        private Border BuildRobloxUpdateBanner()
        {
            Border shell = new Border();
            shell.Margin = new Thickness(0, 0, 0, 10);
            shell.Padding = new Thickness(14, 10, 10, 10);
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
            iconBox.Width = 34;
            iconBox.Height = 34;
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.Background = Palette.PanelAlt;
            iconBox.BorderBrush = Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.VerticalAlignment = VerticalAlignment.Top;
            iconBox.Margin = new Thickness(0, 2, 12, 0);
            iconBox.Child = Palette.Icon(IconChip, 16, Palette.Amber);
            grid.Children.Add(iconBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(0, 0, 12, 0);
            words.Children.Add(_robloxUpdateTitle);
            words.Children.Add(_robloxUpdateSub);
            Grid.SetColumn(words, 1);
            grid.Children.Add(words);

            Button update = Palette.MakeButton("Atualizar", true);
            update.Margin = new Thickness(0, 0, 8, 0);
            update.VerticalAlignment = VerticalAlignment.Top;
            update.MinWidth = 110;
            update.Click += delegate
            {
                if (_requestRobloxUpdate != null) _requestRobloxUpdate();
            };
            Grid.SetColumn(update, 2);
            grid.Children.Add(update);

            TextBlock close = Palette.Label("X", 11, Palette.Muted, FontWeights.SemiBold);
            close.FontFamily = Palette.Display;
            close.Cursor = Cursors.Hand;
            close.Padding = new Thickness(6, 2, 6, 2);
            close.VerticalAlignment = VerticalAlignment.Top;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.ToolTip = "Fechar";
            close.MouseLeftButtonUp += delegate
            {
                if (_robloxUpdateLatest != null)
                    _dismissedRobloxUpdateVersion = (_robloxUpdateLatest.Guid ?? string.Empty).Trim();
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
            };
            Grid.SetColumn(close, 3);
            grid.Children.Add(close);

            shell.Child = grid;
            return shell;
        }

        private void QueueRobloxUpdateCheck(bool force)
        {
            if (_robloxUpdateCheckQueued) return;

            DateTime now = DateTime.UtcNow;
            if (!force && (now - _lastRobloxUpdateCheck) < TimeSpan.FromMinutes(10))
                return;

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
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            string latestGuid = RobloxClient.NormalizeVersion(latest.Guid);
            if (installed == null)
            {
                // Sem Roblox instalado: nao e "desatualizado", e instalacao inicial.
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            string installedGuid = installed.Name;
            bool outdated = !RobloxClient.SameVersion(installedGuid, latestGuid);
            if (!outdated)
            {
                _robloxUpdateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            if (string.Equals(_dismissedRobloxUpdateVersion, latestGuid, StringComparison.OrdinalIgnoreCase))
                return;

            string offsetsVersion;
            int offsetsCount;
            bool offsetsCacheExists;
            ReadOffsetsCache(out offsetsVersion, out offsetsCount, out offsetsCacheExists);

            bool offsetsMatchLatest = offsetsVersion.Length > 0 &&
                RobloxClient.SameVersion(offsetsVersion, latestGuid);
            bool offsetsMatchInstalled = offsetsVersion.Length > 0 &&
                RobloxClient.SameVersion(offsetsVersion, installedGuid);

            string compat;
            if (offsetsMatchLatest)
            {
                compat = "Offsets compativeis com a versao mais recente.";
            }
            else if (offsetsMatchInstalled)
            {
                compat = "Apos atualizar, o cache de offsets sera recriado para o novo build (compativel com a versao dos offsets).";
            }
            else if (offsetsVersion.Length == 0)
            {
                compat = "O cache de offsets sera criado/recriado automaticamente para o build instalado.";
            }
            else
            {
                compat = "Apos atualizar, o cache de offsets sera recriado para o novo build para manter compatibilidade.";
            }

            _robloxUpdateLatest = latest;
            _robloxUpdateTitle.Text = "Atualizacao do Roblox disponivel";
            _robloxUpdateSub.Text = "Instalada: " + installedGuid + "  |  Disponivel: " + latestGuid +
                " (" + (latest.Version ?? "latest") + "). " + compat +
                " Clique em Atualizar para instalar a versao compativel.";
            _robloxUpdateBanner.Visibility = Visibility.Visible;

            _state.Log("INFO", "roblox: atualizacao disponivel " + installedGuid + " -> " + latestGuid +
                (offsetsMatchLatest ? " (offsets compativeis)" : " (offsets serao sincronizados)"));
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

            Button editor = Palette.MakeButton("Editor de flags", false);
            editor.Click += delegate { _openFlags(); };
            left.Children.Add(editor);

            Button apply = Palette.MakeButton("Aplicar flags", true);
            apply.Click += delegate
            {
                ApplyResult result = _state.Apply(false);
                if (result != null) Refresh();
            };
            left.Children.Add(apply);

            row.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;

            Button restore = Palette.MakeButton("Restaurar backup", false);
            restore.Click += delegate { RestoreBackup(); };
            right.Children.Add(restore);

            row.Children.Add(right);
            return row;
        }

        private void RestoreBackup()
        {
            MessageBoxResult answer = MessageBox.Show(Window.GetWindow(this),
                "Restaurar o último backup sobrescreve o ClientAppSettings atual. Continuar?",
                "Restaurar backup", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            System.Collections.Generic.List<string> errors;
            System.Collections.Generic.List<string> restored = ClientSettings.RestoreLatest(out errors);

            for (int i = 0; i < errors.Count; i++) _state.Log("WARN", errors[i]);
            _state.Log(restored.Count > 0 ? "OK" : "WARN",
                "restaurado: " + restored.Count + " arquivo(s)");
            Refresh();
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
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>" +
                "  <Grid Margin='0,2'>" +
                "    <Grid.ColumnDefinitions>" +
                "      <ColumnDefinition Width='62'/>" +
                "      <ColumnDefinition Width='46'/>" +
                "      <ColumnDefinition Width='*'/>" +
                "      <ColumnDefinition Width='36'/>" +
                "    </Grid.ColumnDefinitions>" +
                "    <TextBlock Grid.Column='0' Text='{Binding Time}' Foreground='#6E727A'" +
                "               FontFamily='Consolas' FontSize='10.5'/>" +
                "    <TextBlock Grid.Column='1' Text='{Binding Level}' Foreground='#FFFFFF'" +
                "               FontFamily='Consolas' FontSize='10.5' FontWeight='Bold'/>" +
                "    <TextBlock Grid.Column='2' Text='{Binding Text}' Foreground='#C7CACF'" +
                "               FontFamily='Consolas' FontSize='11' TextTrimming='CharacterEllipsis'/>" +
                "    <TextBlock Grid.Column='3' Text='{Binding RepeatLabel}' Foreground='#6E727A'" +
                "               FontFamily='Consolas' FontSize='10' HorizontalAlignment='Right'/>" +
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
            head.Children.Add(CardHead(IconLogs, "CONSOLE"));

            Button clear = Palette.MakeButton("Limpar", false);
            clear.Padding = new Thickness(10, 4, 10, 4);
            clear.HorizontalAlignment = HorizontalAlignment.Right;
            clear.Click += delegate
            {
                _state.Logs.Clear();
                Refresh();
            };
            head.Children.Add(clear);

            body.Children.Add(head);

            Grid area = new Grid();
            area.Children.Add(_consoleScroll);
            area.Children.Add(_consoleEmpty);
            Grid.SetRow(area, 1);
            body.Children.Add(area);

            Border card = Palette.Card(body);
            card.Margin = new Thickness(0, 0, 0, 0);
            return card;
        }

        private static void Animate(DependencyObject target, DependencyProperty property,
            double to, int milliseconds)
        {
            DoubleAnimation change = new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds));
            change.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            ((IAnimatable)target).BeginAnimation(property, change);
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
