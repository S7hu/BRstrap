// Shell: brand bar, grouped navigation, page host, the watchdog tick.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using BRStrap.Core;

namespace BRStrap.UI
{
    public sealed class MainWindow : Window
    {
        private const string IconHome = "M3 11 L12 3 L21 11 L21 21 L14 21 L14 14 L10 14 L10 21 L3 21 Z";
        private const string IconFlags = "M6 3 L18 3 L18 21 L12 17 L6 21 Z";
        private const string IconPresets = "M4 5 H20 V8 H4 Z M4 10.5 H20 V13.5 H4 Z M4 16 H14 V19 H4 Z";
        private const string IconSettings = "M4 6 H20 V8 H4 Z M4 16 H20 V18 H4 Z M9 4 V10 H11 V4 Z M14 14 V20 H16 V14 Z";
        private const string IconLogs = "M5 4 H19 V6 H5 Z M5 9 H19 V11 H5 Z M5 14 H19 V16 H5 Z M5 19 H14 V21 H5 Z";
        private const string IconSupport = "M4 5 H20 V16 H12 L7 20 V16 H4 Z M8 9 H16 M8 13 H14";
        private const string IconUpdate = "M12 3 V15 M6 9 L12 15 L18 9 M4 20 H20";
        private const string IconAssistant =
            "M12 2 L14.3 9.7 L22 12 L14.3 14.3 L12 22 L9.7 14.3 L2 12 L9.7 9.7 Z";
        private const string IconCustomization =
            "M12 3 C6.5 3 2 6.9 2 12 C2 17.1 6.5 21 12 21 C13.4 21 14.2 20.1 14.2 19 " +
            "C14.2 18.4 14 17.9 13.7 17.5 C13.4 17.1 13.3 16.7 13.3 16.2 " +
            "C13.3 15.1 14.2 14.3 15.3 14.3 L17 14.3 C19.8 14.3 22 12.1 22 9.3 " +
            "C22 5.8 17.5 3 12 3 Z " +
            "M6.5 12.5 C5.7 12.5 5 11.8 5 11 C5 10.2 5.7 9.5 6.5 9.5 " +
            "C7.3 9.5 8 10.2 8 11 C8 11.8 7.3 12.5 6.5 12.5 Z " +
            "M9.5 8 C8.7 8 8 7.3 8 6.5 C8 5.7 8.7 5 9.5 5 C10.3 5 11 5.7 11 6.5 " +
            "C11 7.3 10.3 8 9.5 8 Z " +
            "M14.5 8 C13.7 8 13 7.3 13 6.5 C13 5.7 13.7 5 14.5 5 C15.3 5 16 5.7 16 6.5 " +
            "C16 7.3 15.3 8 14.5 8 Z " +
            "M17.5 12.5 C16.7 12.5 16 11.8 16 11 C16 10.2 16.7 9.5 17.5 9.5 " +
            "C18.3 9.5 19 10.2 19 11 C19 11.8 18.3 12.5 17.5 12.5 Z";

        private readonly AppState _state;
        private readonly DashboardView _dashboard;
        private readonly FlagsView _flags;
        private readonly PresetsView _presets;
        private readonly CustomizationView _customization;
        private readonly SettingsView _settings;
        private readonly LogsView _logs;
        private readonly SupportView _support;
        private readonly UpdateView _update;
        private readonly AssistantView _assistant;
        private readonly Grid _host;
        private readonly bool _preview;
        private readonly Grid _root;
        private readonly Grid _body;

        private Button _maxButton;
        private Path _maxGlyph;
        private Path _restoreGlyph;
        private DiscordPresence _presence;
        private bool _maximizeHooked;

        private System.Windows.Forms.NotifyIcon _tray;
        private System.Windows.Forms.ContextMenuStrip _trayMenu;
        private bool _exitRequested;
        private Window _backgroundNotice;

        private readonly Button[] _nav;
        private readonly Path[] _glyphs;
        private readonly TextBlock[] _navLabels;
        private DispatcherTimer _timer;
        private int _page;
        private int _shownPage = -1;
        private bool _closing;
        private bool _loading;
        private int _cleanupDone;

        private Grid _backdrop;
        private Image _backdropImage;
        private Border _backdropShade;
        private GifPlayer _backdropPlayer;
        private string _backdropPath;

        private TextBlock _statusText;
        private Border _statusDot;
        private TextBlock _clock;
        private Border _toast;
        private Border _toastIcon;
        private TextBlock _toastTick;
        private TextBlock _toastEyebrow;
        private TextBlock _toastHeadline;
        private TextBlock _toastSub;
        private Grid _toastBar;
        private DispatcherTimer _toastTimer;

        public MainWindow(Catalog catalog)
            : this(catalog, false)
        {
        }

        // Preview mode is used by --shot*: it loads the same data but never
        // starts the watchdog, so a screenshot cannot touch the live client.
        public MainWindow(Catalog catalog, bool preview)
        {
            _preview = preview;
            _state = new AppState(catalog, Settings.Load(), !preview);
            _presence = new DiscordPresence(_state.Settings.DiscordPresence);
            Palette.InstallScrollbars();
            Palette.ApplyAccent(_state.Settings.AccentColor);
            Palette.ApplySecondary(_state.Settings.SecondaryColor);
            Palette.ApplyGlass(_state.Settings.Glass);

            Title = "BRstrap " + AppIcon.Version;
            ApplyWindowSize(IsVerticalLayout);
            Background = Palette.Back;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = AppIcon.Window();

            WindowStyle = WindowStyle.None;
            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 32;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            _dashboard = new DashboardView(_state, Show, delegate { Show(1); },
                delegate
                {
                    Show(5);
                    _settings.FocusRobloxUpdate();
                });
            _flags = new FlagsView(_state);
            _presets = new PresetsView(_state);
            _customization = new CustomizationView(_state, ApplyBackdrop, ApplyGlass,
                ApplyWindowLayout);
            _settings = new SettingsView(_state, ApplyDiscordPresence, ApplyImportedProfileVisuals);
            _logs = new LogsView(_state);
            _support = new SupportView(_state);
            _update = new UpdateView(_state, _preview);
            _assistant = new AssistantView(_state);

            _host = new Grid();
            _host.Children.Add(_dashboard);
            _host.Children.Add(_flags);
            _host.Children.Add(_presets);
            _host.Children.Add(_customization);
            _host.Children.Add(_logs);
            _host.Children.Add(_settings);
            _host.Children.Add(_support);
            _host.Children.Add(_update);
            _host.Children.Add(_assistant);

            _nav = new Button[9];
            _glyphs = new Path[9];
            _navLabels = new TextBlock[9];

            _root = new Grid();
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _backdrop = BuildBackdrop();
            Grid.SetRowSpan(_backdrop, 3);
            _root.Children.Add(_backdrop);

            _root.Children.Add(BuildTitleBar());

            UIElement topBar = BuildTopBar();
            Grid.SetRow(topBar, 1);
            _root.Children.Add(topBar);

            _body = new Grid();
            Grid.SetRow(_body, 2);
            _root.Children.Add(_body);

            _toast = BuildToast();
            Grid.SetRowSpan(_toast, 3);
            Panel.SetZIndex(_toast, 100);
            _root.Children.Add(_toast);

            BuildShell();
            Content = _root;
            ApplyBackdrop();
            SourceInitialized += delegate { ApplyWindowGlass(); };
            Loaded += delegate
            {
                InstallMaximizeHook();
                PlayStartupAnimation();
            };

            _toastTimer = new DispatcherTimer();
            _toastTimer.Interval = TimeSpan.FromSeconds(5.5);
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                HideToast();
            };

            // FlagsView listens to Changed itself; refreshing it here too
            // rebuilt the list twice for every flag loaded. Log changes are
            // coalesced by DashboardView. The load also fires Changed once per
            // flag, so the batch is skipped and refreshed once at the end.
            _state.Changed += delegate
            {
                if (_closing || _loading) return;
                if (!Dispatcher.CheckAccess()) return;
                _dashboard.Refresh();
            };
            _state.MemoryAppliedEvent += ShowApplyToast;

            if (!_preview)
            {
                _timer = new DispatcherTimer();
                _timer.Interval = TimeSpan.FromMilliseconds(500);
                int tick = 0;
                _timer.Tick += delegate
                {
                    if (_closing) return;

                    try
                    {
                        _state.AutoTick();
                        tick++;
                        if ((tick % 4) == 0)
                        {
                            _dashboard.Refresh();
                            RefreshChrome();
                            if (_page == 8) _assistant.Refresh();
                        }
                    }
                    catch (Exception ex)
                    {
                        _state.Log("WARN", "timer: " + ex.Message);
                    }
                };
                _timer.Start();
            }

            _state.Log("INFO", "BRstrap " + AppIcon.Version + " iniciado");

            int bools = 0, ints = 0, texts = 0;
            for (int i = 0; i < catalog.Flags.Count; i++)
            {
                if (catalog.Flags[i].Type == FlagType.Toggle) bools++;
                else if (catalog.Flags[i].Type == FlagType.Number) ints++;
                else texts++;
            }

            _state.Log("INFO", "catálogo: " + catalog.Flags.Count + " flags · " + bools +
                " bool, " + ints + " int, " + texts + " string (" + catalog.Source + ")");
            if (!string.IsNullOrEmpty(catalog.LoadWarning))
                _state.Log("WARN", "catálogo: " + catalog.LoadWarning);

            ClientInstall install = RobloxClient.Newest();
            if (install == null)
                _state.Log("WARN", "Roblox: nenhuma instalação encontrada");
            else
                _state.Log("INFO", "Roblox: " + install.Version + " · " + install.Exe);

            int running = RobloxClient.Running();
            _state.Log("INFO", "Roblox: " + (running > 0
                ? running + " processo(s) rodando" : "fechado"));
            _state.Log("INFO", "arquivos: " + ClientSettings.Describe());
            _state.Log("INFO", "configurações: framecap " + _state.Settings.FrameCap +
                " · auto-reapply " + (_state.Settings.AutoReapply ? "ligado" : "desligado") +
                " (" + _state.Settings.IntervalSeconds + " s) · ao abrir " +
                (_state.Settings.AutoApplyOnLaunch ? "ligado" : "desligado"));

            int restored;
            _loading = true;
            try { restored = _state.LoadSaved(); }
            finally { _loading = false; }

            if (restored > 0)
                _state.Log("OK", "conjunto: " + restored + " flags carregadas de " + ClientSettings.SetPath);
            else
                _state.Log("INFO", "conjunto: vazio (" + ClientSettings.SetPath + ")");
            _state.CaptureSessionBaseline();
            _dashboard.Refresh();

            Show(0);
            RefreshChrome();

            StateChanged += delegate
            {
                UpdateMaximizeGlyph();
                if (!_preview && !_closing && !_exitRequested && WindowState == WindowState.Minimized)
                    MinimizeToTray();
            };

            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (_preview || _exitRequested || _closing) return;
                try
                {
                    if (System.Windows.Application.Current != null &&
                        System.Windows.Application.Current.Dispatcher.HasShutdownStarted)
                        return;
                }
                catch (Exception) { }

                e.Cancel = true;
                MinimizeToTray();
            };

            Closed += delegate
            {
                _closing = true;
                try
                {
                    if (_timer != null) _timer.Stop();
                    if (_toastTimer != null) _toastTimer.Stop();
                    if (_backdropPlayer != null) _backdropPlayer.Stop();
                    if (_presence != null) _presence.Dispose();
                    if (_assistant != null) _assistant.Close();
                    DisposeTray();
                }
                catch (Exception)
                {
                }
                finally
                {
                    try { RunExitCleanup(); }
                    finally { RobloxClient.ReleaseSingleton(); }
                }
            };

            if (!_preview) _presence.Start();
            if (!_preview) ApplyStateOnOpen();
        }

        // Every exit path (normal close, Windows shutdown, fatal error) goes
        // through here, and only once. A Roblox started after BRstrap must
        // never inherit the flags of the last session.
        public void RunExitCleanup()
        {
            if (_preview) return;
            if (Interlocked.Exchange(ref _cleanupDone, 1) == 1) return;

            try
            {
                ReleaseAppliedState();
            }
            catch (Exception ex)
            {
                try { _state.Log("WARN", "ao fechar: " + ex.Message); }
                catch (Exception) { }
            }

            try { _state.Save(); }
            catch (Exception) { }
        }

        // BRStrap writes the flags and the framerate cap while the app is open
        // and puts the previous state back on exit. That way a Roblox launched
        // without BRStrap does not inherit the last session.
        private void ApplyStateOnOpen()
        {
            try
            {
                GlobalSettings.ReconcileBackup();

                if (_state.Settings.AutoApplyOnLaunch)
                {
                    JObj payload = _state.Payload();
                    if (payload.Count > 0)
                    {
                        ApplyResult result = ClientSettings.Apply(payload);
                        for (int i = 0; i < result.Errors.Count; i++)
                            _state.Log("WARN", "ao abrir: " + result.Errors[i]);
                    }
                }

                System.Collections.Generic.List<string> capErrors =
                    new System.Collections.Generic.List<string>();
                GlobalSettings.Sync(_state.Settings.FrameCap, _state.Settings.Optimize,
                    false, capErrors);
                for (int i = 0; i < capErrors.Count; i++)
                    _state.Log("WARN", "ao abrir: " + capErrors[i]);
            }
            catch (Exception ex)
            {
                // Never let a cleanup/apply failure stop the window from opening.
                _state.Log("WARN", "ao abrir: " + ex.Message);
            }
        }

        private void PlayStartupAnimation()
        {
            try
            {
                if (_root == null) return;

                _root.Opacity = 0;
                ScaleTransform scale = new ScaleTransform(0.965, 0.965);
                TranslateTransform slide = new TranslateTransform(0, 28);
                TransformGroup group = new TransformGroup();
                group.Children.Add(scale);
                group.Children.Add(slide);
                _root.RenderTransformOrigin = new Point(0.5, 0.5);
                _root.RenderTransform = group;

                DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420));
                fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                _root.BeginAnimation(UIElement.OpacityProperty, fade);

                DoubleAnimation sx = new DoubleAnimation(0.965, 1.0, TimeSpan.FromMilliseconds(460));
                sx.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                DoubleAnimation sy = new DoubleAnimation(0.965, 1.0, TimeSpan.FromMilliseconds(460));
                sy.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);

                DoubleAnimation move = new DoubleAnimation(28, 0, TimeSpan.FromMilliseconds(460));
                move.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                slide.BeginAnimation(TranslateTransform.YProperty, move);
            }
            catch (Exception) { }
        }

        private void ReleaseAppliedState()
        {
            try
            {
                System.Collections.Generic.List<string> errors;
                int removed = ClientSettings.Release(out errors);

                for (int i = 0; i < errors.Count; i++)
                    _state.Log("WARN", "ao fechar: " + errors[i]);

                if (removed > 0)
                    _state.Log("INFO", "ao fechar: ClientAppSettings limpo (Roblox inicia sem flags)");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "ao fechar: " + ex.Message);
            }

            try
            {
                System.Collections.Generic.List<string> capErrors =
                    new System.Collections.Generic.List<string>();
                bool capRestored = GlobalSettings.RestoreOriginal(true, capErrors);
                for (int i = 0; i < capErrors.Count; i++)
                    _state.Log("WARN", "ao fechar: " + capErrors[i]);

                // If the process list cannot be read, Running() returns -1 and
                // the backup is kept: without a clear "client closed" answer it
                // is not safe to discard the original values.
                int running = -1;
                try { running = RobloxClient.Running(); }
                catch (Exception) { running = -1; }

                if (capRestored && running == 0) GlobalSettings.ForgetBackup();
                if (capRestored)
                    _state.Log("INFO", "ao fechar: framerate cap/qualidade restaurados");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "ao fechar: " + ex.Message);
            }
        }

        private bool IsVerticalLayout
        {
            get
            {
                return string.Equals(_state.Settings.WindowLayout, "vertical",
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        private void ApplyWindowSize(bool vertical)
        {
            Rect area = SystemParameters.WorkArea;
            double width = vertical ? 900 : 1180;
            double height = vertical ? 1000 : 790;

            width = Math.Min(width, Math.Max(760, area.Width - 40));
            height = Math.Min(height, Math.Max(620, area.Height - 40));

            MinWidth = Math.Min(vertical ? 760 : 1000, width);
            MinHeight = Math.Min(vertical ? 700 : 640, height);
            Width = width;
            Height = height;
        }

        private void ApplyWindowLayout()
        {
            if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
            ApplyWindowSize(IsVerticalLayout);
            BuildShell();

            Rect area = WorkArea();
            Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
            Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
        }


        private void ApplyImportedProfileVisuals()
        {
            try
            {
                ApplyWindowLayout();
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "perfil: falha ao aplicar layout: " + ex.Message);
            }

            try
            {
                ApplyGlass();
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "perfil: falha ao aplicar visual: " + ex.Message);
            }

            RefreshChrome();
        }
        // Work area of the monitor the window is on; SystemParameters.WorkArea
        // is always the primary one and would drag the window back there.
        private Rect WorkArea()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            IntPtr monitor = handle == IntPtr.Zero ? IntPtr.Zero : MonitorFromWindow(handle, 2);
            if (monitor == IntPtr.Zero) return SystemParameters.WorkArea;

            MonitorInfo info = new MonitorInfo();
            info.Size = Marshal.SizeOf(typeof(MonitorInfo));
            if (!GetMonitorInfo(monitor, ref info)) return SystemParameters.WorkArea;

            double scale = 1.0 / VisualTreeHelper.GetDpi(this).DpiScaleX;
            return new Rect(info.Work.Left * scale, info.Work.Top * scale,
                (info.Work.Right - info.Work.Left) * scale,
                (info.Work.Bottom - info.Work.Top) * scale);
        }

        private void BuildShell()
        {
            bool vertical = IsVerticalLayout;

            _body.Children.Clear();
            _body.RowDefinitions.Clear();
            _body.ColumnDefinitions.Clear();
            Grid.SetRow(_host, 0);
            Grid.SetColumn(_host, 0);

            UIElement nav = BuildNav(vertical);

            if (vertical)
            {
                _body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                _body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                _body.Children.Add(nav);
                Grid.SetColumn(_host, 1);
                _body.Children.Add(_host);
            }
            else
            {
                _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                _body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                _body.Children.Add(nav);
                Grid.SetRow(_host, 1);
                _body.Children.Add(_host);
            }

            _dashboard.SetVertical(vertical);
            _assistant.SetVertical(vertical);
            ApplyNavSelection();
        }

        private UIElement BuildTitleBar()
        {
            Border bar = new Border();
            bar.Height = 32;
            bar.Background = Palette.OpaqueBack;
            bar.BorderBrush = Palette.Line;
            bar.BorderThickness = new Thickness(0, 0, 0, 1);

            Grid line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;
            brand.Margin = new Thickness(10, 0, 0, 0);
            brand.IsHitTestVisible = false;

            Image icon = new Image();
            icon.Source = AppIcon.Mark();
            icon.Width = 15;
            icon.Height = 15;
            icon.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            brand.Children.Add(icon);

            TextBlock title = Palette.Label("BRstrap " + AppIcon.Version, 10.5,
                Palette.Text, FontWeights.Normal);
            title.Margin = new Thickness(7, 0, 0, 0);
            title.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(title);
            line.Children.Add(brand);

            SolidColorBrush hover = new SolidColorBrush(Color.FromRgb(0x23, 0x24, 0x27));
            hover.Freeze();
            SolidColorBrush closeHover = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
            closeHover.Freeze();

            StackPanel controls = new StackPanel();
            controls.Orientation = Orientation.Horizontal;
            controls.HorizontalAlignment = HorizontalAlignment.Right;

            controls.Children.Add(CaptionButton("minimizar", "M 0,5 L 10,5", hover,
                delegate { MinimizeToTray(); }));

            _maxGlyph = CaptionPath("M 0.5,0.5 L 9.5,0.5 L 9.5,9.5 L 0.5,9.5 Z");
            _restoreGlyph = CaptionPath("M 0,2.5 L 7.5,2.5 L 7.5,10 L 0,10 Z M 2.5,0 L 10,0 L 10,7.5 L 7.5,7.5");
            _restoreGlyph.Visibility = Visibility.Collapsed;

            Canvas glyphs = new Canvas();
            glyphs.Width = 10;
            glyphs.Height = 10;
            glyphs.Children.Add(_maxGlyph);
            glyphs.Children.Add(_restoreGlyph);

            _maxButton = CaptionButton("maximizar", null, hover,
                delegate { ToggleMaximize(); });
            _maxButton.Content = glyphs;
            controls.Children.Add(_maxButton);

            controls.Children.Add(CaptionButton("fechar", "M 0,0 L 10,10 M 10,0 L 0,10",
                closeHover, delegate { SystemCommands.CloseWindow(this); }));

            Grid.SetColumn(controls, 2);
            line.Children.Add(controls);

            bar.Child = line;
            return bar;
        }

        private Button CaptionButton(string tooltip, string glyph, Brush hover, Action click)
        {
            Button button = new Button();
            button.Width = 46;
            button.Height = 31;
            button.ToolTip = tooltip;
            button.Focusable = false;
            button.Cursor = Cursors.Arrow;
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.Padding = new Thickness(0);
            button.Template = CaptionTemplate();
            AutomationProperties.SetName(button, tooltip);

            if (glyph != null) button.Content = CaptionPath(glyph);

            button.Click += delegate { click(); };
            button.MouseEnter += delegate { button.Background = hover; };
            button.MouseLeave += delegate { button.Background = Brushes.Transparent; };
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            return button;
        }

        private static Path CaptionPath(string data)
        {
            Path path = new Path();
            path.Data = Geometry.Parse(data);
            path.Stroke = Palette.Text;
            path.StrokeThickness = 1;
            path.StrokeLineJoin = PenLineJoin.Miter;
            path.SnapsToDevicePixels = true;
            path.UseLayoutRounding = true;
            return path;
        }

        private static ControlTemplate CaptionTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Border.BackgroundProperty));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;
            return template;
        }

        private void ToggleMaximize()
        {
            if (WindowState == WindowState.Maximized)
                SystemCommands.RestoreWindow(this);
            else
                SystemCommands.MaximizeWindow(this);
        }

        private void UpdateMaximizeGlyph()
        {
            if (_maxButton == null || _maxGlyph == null || _restoreGlyph == null) return;

            bool maximized = WindowState == WindowState.Maximized;
            _maxGlyph.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
            _restoreGlyph.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;

            string name = maximized ? "restaurar" : "maximizar";
            _maxButton.ToolTip = name;
            AutomationProperties.SetName(_maxButton, name);
        }

        private void InstallMaximizeHook()
        {
            if (_maximizeHooked) return;

            HwndSource source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if (source == null) return;

            source.AddHook(MaximizeHook);
            _maximizeHooked = true;
        }

        // WindowChrome lets a maximized window cover the taskbar. The work
        // area is the honest boundary; the invisible resize border still
        // hangs outside it, which is normal for custom chrome.
        private IntPtr MaximizeHook(IntPtr hwnd, int message, IntPtr wParam,
            IntPtr lParam, ref bool handled)
        {
            if (message != 0x0024) return IntPtr.Zero;

            IntPtr monitor = MonitorFromWindow(hwnd, 2);
            if (monitor == IntPtr.Zero) return IntPtr.Zero;

            MonitorInfo info = new MonitorInfo();
            info.Size = Marshal.SizeOf(typeof(MonitorInfo));
            if (!GetMonitorInfo(monitor, ref info)) return IntPtr.Zero;

            MinMaxInfo bounds = (MinMaxInfo)Marshal.PtrToStructure(lParam, typeof(MinMaxInfo));
            bounds.MaxPosition.X = info.Work.Left - info.Monitor.Left;
            bounds.MaxPosition.Y = info.Work.Top - info.Monitor.Top;
            bounds.MaxSize.X = info.Work.Right - info.Work.Left;
            bounds.MaxSize.Y = info.Work.Bottom - info.Work.Top;
            Marshal.StructureToPtr(bounds, lParam, true);

            handled = true;
            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PixelPoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public PixelPoint Reserved;
            public PixelPoint MaxSize;
            public PixelPoint MaxPosition;
            public PixelPoint MinTrackSize;
            public PixelPoint MaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PixelRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public PixelRect Monitor;
            public PixelRect Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpFrameChanged = 0x0020;
        private const uint RdwInvalidate = 0x0001;
        private const uint RdwFrame = 0x0400;
        private const uint RdwAllChildren = 0x0080;
        private const uint RdwUpdateNow = 0x0100;

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y,
            int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hwnd, IntPtr update,
            IntPtr region, uint flags);

        private void ApplyDiscordPresence()
        {
            if (_presence == null) return;

            _presence.Enabled = _state.Settings.DiscordPresence;
            if (_state.Settings.DiscordPresence) RefreshChrome();
        }

        private UIElement BuildTopBar()
        {
            Border top = new Border();
            top.Background = Palette.Back;
            top.BorderBrush = Palette.Line;
            top.BorderThickness = new Thickness(0, 0, 0, 1);
            top.Padding = new Thickness(20, 10, 20, 10);

            Grid line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid brand = new Grid();
            brand.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            brand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border mark = new Border();
            mark.Width = 32;
            mark.Height = 32;
            mark.CornerRadius = new CornerRadius(7);
            mark.Background = Palette.AccentDim;
            mark.BorderBrush = Palette.Line;
            mark.BorderThickness = new Thickness(1);
            mark.VerticalAlignment = VerticalAlignment.Center;

            Image logo = new Image();
            logo.Source = AppIcon.Mark();
            logo.Width = 17;
            logo.Height = 17;
            logo.Stretch = Stretch.Uniform;
            logo.SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            mark.Child = logo;
            brand.Children.Add(mark);

            StackPanel words = new StackPanel();
            words.Margin = new Thickness(10, 0, 0, 0);
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(Palette.Label("BRstrap", 14, Palette.Text, FontWeights.Bold));
            TextBlock sub = Palette.Label("BY S7HU", 8.5, Palette.ToolbarPrimary, FontWeights.SemiBold);
            sub.Margin = new Thickness(0, 1, 0, 0);
            words.Children.Add(sub);
            Grid.SetColumn(words, 1);
            brand.Children.Add(words);
            line.Children.Add(brand);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;

            _clock = Palette.Label(NowText(), 10.5, Palette.Muted, FontWeights.Normal);
            _clock.Margin = new Thickness(0, 0, 14, 0);
            TextOptions.SetTextFormattingMode(_clock, TextFormattingMode.Ideal);
            right.Children.Add(_clock);

            Border version = new Border();
            version.Background = Palette.PanelAlt;
            version.BorderBrush = Palette.Line;
            version.BorderThickness = new Thickness(1);
            version.CornerRadius = new CornerRadius(4);
            version.Padding = new Thickness(8, 3, 8, 3);
            version.Child = Palette.MonoLabel("v" + AppIcon.Version, 9.5, Palette.Muted);
            right.Children.Add(version);

            Grid.SetColumn(right, 1);
            line.Children.Add(right);

            top.Child = line;
            return top;
        }

        // ---------- backdrop ----------

        private Grid BuildBackdrop()
        {
            _backdropImage = new Image();
            _backdropImage.Stretch = Stretch.UniformToFill;
            _backdropImage.HorizontalAlignment = HorizontalAlignment.Stretch;
            _backdropImage.VerticalAlignment = VerticalAlignment.Stretch;
            RenderOptions.SetBitmapScalingMode(_backdropImage, BitmapScalingMode.HighQuality);

            _backdropPlayer = new GifPlayer(delegate(BitmapSource source)
            {
                _backdropImage.Source = source;
            });

            _backdropShade = new Border();
            _backdropShade.Background = new SolidColorBrush(Color.FromArgb(115, 5, 5, 6));

            Grid grid = new Grid();
            grid.Children.Add(_backdropImage);
            grid.Children.Add(_backdropShade);
            grid.Visibility = Visibility.Collapsed;
            return grid;
        }

        private void ApplyBackdrop()
        {
            if (_backdrop == null) return;

            if (_state.Settings.Glass)
            {
                _backdropPlayer.Clear();
                _backdropPath = null;
                _backdrop.Visibility = Visibility.Collapsed;
                return;
            }

            int dim = _state.Settings.BackgroundDim;
            if (dim < 0) dim = 0;
            if (dim > 90) dim = 90;
            _backdropShade.Background = new SolidColorBrush(
                Color.FromArgb((byte)(dim * 255 / 100), 5, 5, 6));

            // Dim changes repaint the shade only; redecoding the GIF here
            // would restart the animation on every click.
            string path = _state.Settings.BackgroundImage;
            if (!string.Equals(path, _backdropPath, StringComparison.OrdinalIgnoreCase))
            {
                _backdropPath = path;
                _backdropPlayer.Play(path);
            }

            if (_backdropImage.Source == null)
            {
                _backdrop.Visibility = Visibility.Collapsed;
                return;
            }

            _backdrop.Visibility = Visibility.Visible;
        }

        // ---------- Windows glass ----------

        private void ApplyGlass()
        {
            Palette.ApplyGlass(_state.Settings.Glass);
            Background = Palette.Back;
            ApplyBackdrop();
            if (_logs != null) _logs.RefreshTheme();
            ApplyWindowGlass();
        }

        private void ApplyWindowGlass()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;

            bool on = _state.Settings.Glass;

            try
            {
                HwndSource source = HwndSource.FromHwnd(handle);
                if (source != null && source.CompositionTarget != null)
                {
                    source.CompositionTarget.BackgroundColor = on
                        ? Colors.Transparent
                        : Color.FromRgb(5, 5, 6);
                }

                string mode = WindowGlass.Apply(handle, on);
                if (on) _state.Log("OK", "vidro: " + mode);

                // Toggling the accent can leave a stale band until something
                // forces DWM to rebuild the frame, so ask for it here.
                SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0,
                    SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate |
                    SwpFrameChanged);
                RedrawWindow(handle, IntPtr.Zero, IntPtr.Zero,
                    RdwInvalidate | RdwAllChildren | RdwUpdateNow | RdwFrame);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "vidro: " + ex.Message);
            }
        }

        // DWM acrylic on Windows 11 22H2+; the older composition attribute is
        // the fallback for Windows 10 and early Windows 11 builds. The methods
        // are undocumented, so every call is guarded and failure is harmless:
        // the translucent palette still gives a glass-like window.
        private static class WindowGlass
        {
            private const int WcaAccentPolicy = 19;
            private const int DwmwaUseImmersiveDarkMode = 20;
            private const int DwmwaSystemBackdropType = 38;
            private const int DwmsbtNone = 1;
            private const int DwmsbtTransientWindow = 3;
            private const int AccentDisabled = 0;
            private const int AccentEnableBlurBehind = 3;
            private const int AccentEnableAcrylicBlurBehind = 4;

            public static string Apply(IntPtr handle, bool on)
            {
                // A dark title bar matches the shell and makes DWM use the
                // dark acrylic variant on Windows 11.
                int dark = 1;
                if (DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode,
                        ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
                }

                if (!on)
                {
                    int none = DwmsbtNone;
                    DwmSetWindowAttribute(handle, DwmwaSystemBackdropType,
                        ref none, sizeof(int));

                    Margins zero = new Margins();
                    DwmExtendFrameIntoClientArea(handle, ref zero);
                    SetAccent(handle, AccentDisabled, false);
                    return "desligado";
                }

                Margins full = new Margins
                {
                    LeftWidth = -1,
                    RightWidth = -1,
                    TopHeight = -1,
                    BottomHeight = -1
                };
                DwmExtendFrameIntoClientArea(handle, ref full);

                int acrylic = DwmsbtTransientWindow;
                int result = DwmSetWindowAttribute(handle, DwmwaSystemBackdropType,
                    ref acrylic, sizeof(int));

                if (result == 0) return "DWM acrylic";

                // The accent path does not use an extended frame.
                Margins reset = new Margins();
                DwmExtendFrameIntoClientArea(handle, ref reset);

                if (SetAccent(handle, AccentEnableAcrylicBlurBehind, true))
                    return "acrylic";
                if (SetAccent(handle, AccentEnableBlurBehind, true))
                    return "blur";
                return "indisponível";
            }

            private static bool SetAccent(IntPtr handle, int state, bool tint)
            {
                AccentPolicy policy = new AccentPolicy();
                policy.AccentState = state;
                policy.AccentFlags = tint ? 2 : 0;
                policy.GradientColor = tint ? 0x33000000 : 0;

                int size = Marshal.SizeOf(policy);
                IntPtr pointer = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(policy, pointer, false);

                    WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                    data.Attribute = WcaAccentPolicy;
                    data.Data = pointer;
                    data.SizeOfData = size;

                    return SetWindowCompositionAttribute(handle, ref data) != 0;
                }
                finally
                {
                    Marshal.FreeHGlobal(pointer);
                }
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct AccentPolicy
            {
                public int AccentState;
                public int AccentFlags;
                public int GradientColor;
                public int AnimationId;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct WindowCompositionAttributeData
            {
                public int Attribute;
                public IntPtr Data;
                public int SizeOfData;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct Margins
            {
                public int LeftWidth;
                public int RightWidth;
                public int TopHeight;
                public int BottomHeight;
            }

            [DllImport("dwmapi.dll")]
            private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute,
                ref int value, int size);

            [DllImport("dwmapi.dll")]
            private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,
                ref Margins margins);

            [DllImport("user32.dll")]
            private static extern int SetWindowCompositionAttribute(IntPtr hwnd,
                ref WindowCompositionAttributeData data);
        }

        private UIElement BuildNav(bool vertical)
        {
            Border nav = new Border();
            nav.Background = Palette.Panel;
            nav.BorderBrush = Palette.Line;

            if (vertical)
            {
                nav.Width = 172;
                nav.BorderThickness = new Thickness(0, 0, 1, 0);
                nav.Padding = new Thickness(12, 16, 12, 14);

                Grid line = new Grid();
                line.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                line.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                line.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                StackPanel groups = new StackPanel();
                groups.Children.Add(NavGroup("VISÃO GERAL",
                    new string[] { IconHome },
                    new string[] { "Início" },
                    new int[] { 0 }, true));
                groups.Children.Add(NavGroup("CONFIGURAR",
                    new string[] { IconFlags, IconPresets, IconCustomization },
                    new string[] { "FastFlags", "Presets", "Customização" },
                    new int[] { 1, 2, 3 }, true));
                groups.Children.Add(NavGroup("FERRAMENTAS",
                    new string[] { IconLogs, IconAssistant, IconUpdate },
                    new string[] { "Logs", "IA", "Atualizar" },
                    new int[] { 4, 8, 7 }, true));
                groups.Children.Add(NavGroup("AJUDA",
                    new string[] { IconSupport },
                    new string[] { "Suporte" },
                    new int[] { 6 }, true));
                groups.Children.Add(NavGroup("SISTEMA",
                    new string[] { IconSettings },
                    new string[] { "Configurações" },
                    new int[] { 5 }, true));
                line.Children.Add(groups);

                StackPanel status = BuildStatus();
                status.Margin = new Thickness(2, 0, 0, 0);
                Grid.SetRow(status, 2);
                line.Children.Add(status);

                nav.Child = line;
                return nav;
            }

            nav.BorderThickness = new Thickness(0, 0, 0, 1);
            nav.Padding = new Thickness(20, 8, 20, 8);

            Grid horizontal = new Grid();
            horizontal.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            horizontal.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel groupsH = new StackPanel();
            groupsH.Orientation = Orientation.Horizontal;
            groupsH.Children.Add(NavGroup("VISÃO GERAL",
                new string[] { IconHome },
                new string[] { "Início" },
                new int[] { 0 }, false));
            groupsH.Children.Add(NavGroup("CONFIGURAR",
                new string[] { IconFlags, IconPresets, IconCustomization },
                new string[] { "FastFlags", "Presets", "Customização" },
                new int[] { 1, 2, 3 }, false));
            groupsH.Children.Add(NavGroup("FERRAMENTAS",
                new string[] { IconLogs, IconAssistant, IconUpdate },
                new string[] { "Logs", "IA", "Atualizar" },
                new int[] { 4, 8, 7 }, false));
            groupsH.Children.Add(NavGroup("AJUDA",
                new string[] { IconSupport },
                new string[] { "Suporte" },
                new int[] { 6 }, false));
            groupsH.Children.Add(NavGroup("SISTEMA",
                new string[] { IconSettings },
                new string[] { "Configurações" },
                new int[] { 5 }, false));
            horizontal.Children.Add(groupsH);

            StackPanel statusH = BuildStatus();
            statusH.Margin = new Thickness(0, 0, 0, 7);
            Grid.SetColumn(statusH, 1);
            horizontal.Children.Add(statusH);

            nav.Child = horizontal;
            return nav;
        }

        private StackPanel BuildStatus()
        {
            StackPanel status = new StackPanel();
            status.Orientation = Orientation.Horizontal;
            status.VerticalAlignment = VerticalAlignment.Bottom;

            _statusDot = Palette.Dot(Palette.Accent, 7);
            _statusDot.Margin = new Thickness(0, 0, 7, 0);
            status.Children.Add(_statusDot);

            _statusText = Palette.Label("verificando", 10.5, Palette.Text, FontWeights.Normal);
            status.Children.Add(_statusText);
            return status;
        }

        private UIElement NavGroup(string title, string[] icons, string[] labels, int[] pages,
            bool vertical)
        {
            StackPanel group = new StackPanel();
            group.Margin = vertical
                ? new Thickness(0, 0, 0, 14)
                : new Thickness(0, 0, 20, 0);

            TextBlock caption = Palette.Label(title, 8.5, Palette.Muted, FontWeights.SemiBold);
            caption.Margin = new Thickness(2, 0, 0, 4);
            group.Children.Add(caption);

            StackPanel row = new StackPanel();
            row.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
            for (int i = 0; i < labels.Length; i++)
                row.Children.Add(Nav(icons[i], labels[i], pages[i], vertical));
            group.Children.Add(row);

            return group;
        }

        private Button Nav(string icon, string text, int index, bool vertical)
        {
            Path glyph = Palette.Icon(icon, 15, Palette.Muted);
            glyph.Margin = new Thickness(0, 0, 7, 0);

            TextBlock label = Palette.Label(text, 12, Palette.Muted, FontWeights.Normal);

            StackPanel content = new StackPanel();
            content.Orientation = Orientation.Horizontal;
            content.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(glyph);
            content.Children.Add(label);

            Button button = new Button();
            button.Content = content;
            button.Height = 34;
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.Cursor = System.Windows.Input.Cursors.Hand;
            button.ToolTip = text;
            button.Template = NavTemplate();
            AutomationProperties.SetName(button, text);
            button.Click += delegate { Show(index); };

            if (vertical)
            {
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.Margin = new Thickness(0, 0, 0, 3);
                button.Padding = new Thickness(10, 0, 10, 0);
            }
            else
            {
                button.Margin = new Thickness(0, 0, 4, 0);
                button.Padding = new Thickness(12, 0, 12, 0);
            }

            _nav[index] = button;
            _glyphs[index] = glyph;
            _navLabels[index] = label;
            return button;
        }

        private static ControlTemplate NavTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Border.BackgroundProperty));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(FrameworkElement.MarginProperty,
                new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Palette.NavHover, "shell"));
            template.Triggers.Add(hover);

            return template;
        }

        private static string NowText()
        {
            string[] days = new string[]
                { "dom", "seg", "ter", "qua", "qui", "sex", "sáb" };
            string[] months = new string[]
                { "jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez" };

            DateTime now = DateTime.Now;
            return days[(int)now.DayOfWeek] + ", " + now.Day.ToString("00", CultureInfo.InvariantCulture) +
                   " " + months[now.Month - 1] + " · " +
                   now.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        private void RefreshChrome()
        {
            int running = RobloxClient.Running();
            ClientInstall install = RobloxClient.Newest();

            if (install == null)
            {
                _statusText.Text = "Roblox não instalado";
                _statusText.Foreground = Palette.Bad;
                _statusDot.Background = Palette.Bad;
            }
            else if (running > 0)
            {
                _statusText.Text = "Roblox rodando";
                _statusText.Foreground = Palette.Text;
                _statusDot.Background = Palette.ToolbarPrimary;
            }
            else
            {
                _statusText.Text = "Roblox parado";
                _statusText.Foreground = Palette.Text;
                _statusDot.Background = Palette.Muted;
            }

            if (_presence != null)
            {
                string details = install == null ? "Roblox não instalado"
                    : running > 0 ? "Roblox rodando" : "Roblox parado";
                int flags = _state.AppliedCount > 0 ? _state.AppliedCount : _state.Loaded.Count;
                _presence.SetState(details, flags + (flags == 1 ? " flag" : " flags"));
            }

            _clock.Text = NowText();
        }

        // ---------- injection toast ----------

        private Border BuildToast()
        {
            Border shell = new Border();
            shell.Background = Palette.Panel;
            shell.BorderBrush = Palette.Good;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(10);
            shell.Padding = new Thickness(14, 12, 14, 12);
            shell.Margin = new Thickness(0, 0, 24, 24);
            shell.HorizontalAlignment = HorizontalAlignment.Right;
            shell.VerticalAlignment = VerticalAlignment.Bottom;
            shell.MaxWidth = 430;
            shell.Visibility = Visibility.Collapsed;
            shell.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 24,
                ShadowDepth = 4,
                Opacity = 0.55
            };

            Grid line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _toastIcon = new Border();
            _toastIcon.Width = 32;
            _toastIcon.Height = 32;
            _toastIcon.CornerRadius = new CornerRadius(8);
            _toastIcon.Background = Palette.GoodDim;
            _toastIcon.VerticalAlignment = VerticalAlignment.Top;
            _toastIcon.Margin = new Thickness(0, 1, 11, 0);

            _toastTick = Palette.Label("✓", 15, Palette.Good, FontWeights.Bold);
            _toastTick.FontFamily = Palette.Display;
            _toastTick.HorizontalAlignment = HorizontalAlignment.Center;
            _toastTick.VerticalAlignment = VerticalAlignment.Center;
            _toastIcon.Child = _toastTick;
            line.Children.Add(_toastIcon);

            StackPanel words = new StackPanel();
            _toastEyebrow = Palette.Label("APLICAÇÃO CONCLUÍDA", 10, Palette.Accent, FontWeights.SemiBold);
            words.Children.Add(_toastEyebrow);

            _toastHeadline = Palette.Label("0 flags injetadas na memória", 16,
                Palette.Text, FontWeights.SemiBold);
            _toastHeadline.FontFamily = Palette.Display;
            _toastHeadline.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(_toastHeadline);

            _toastSub = Palette.Label(string.Empty, 11, Palette.Muted, FontWeights.Normal);
            _toastSub.FontFamily = Palette.Display;
            _toastSub.Margin = new Thickness(0, 3, 0, 0);
            _toastSub.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(_toastSub);

            Grid.SetColumn(words, 1);
            line.Children.Add(words);

            TextBlock close = Palette.Label("✕", 11.5, Palette.Muted, FontWeights.Normal);
            close.Cursor = Cursors.Hand;
            close.Margin = new Thickness(12, 0, 0, 0);
            close.VerticalAlignment = VerticalAlignment.Top;
            close.ToolTip = "fechar";
            close.MouseLeftButtonUp += delegate { HideToast(); };
            Grid.SetColumn(close, 2);
            line.Children.Add(close);

            // Small progress bar showing how many flags reached memory. The
            // fill uses the same mutable accent brush as the primary buttons,
            // so it follows the colour chosen in Customizacao.
            _toastBar = new Grid();
            _toastBar.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _toastBar.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) });

            Border fill = new Border();
            fill.Background = Palette.Accent;
            fill.CornerRadius = new CornerRadius(1.5);
            _toastBar.Children.Add(fill);

            Border track = new Border();
            track.Height = 3;
            track.CornerRadius = new CornerRadius(1.5);
            track.Background = Palette.PanelAlt;
            track.ClipToBounds = true;
            track.Margin = new Thickness(0, 11, 0, 0);
            track.Child = _toastBar;

            StackPanel body = new StackPanel();
            body.Children.Add(line);
            body.Children.Add(track);
            shell.Child = body;
            return shell;
        }

        private void ShowApplyToast(MemoryReport report)
        {
            if (_toast == null || report == null) return;

            bool full = report.Failed == 0 && report.Missing == 0 &&
                        report.Applied >= report.Total - report.Skipped;

            // Outline and progress bar follow the primary button colour. The
            // icon keeps the semantic green check or partial warning.
            _toast.BorderBrush = Palette.Accent;
            _toastEyebrow.Text = full ? "APLICAÇÃO CONCLUÍDA" : "APLICAÇÃO PARCIAL";
            _toastEyebrow.Foreground = Palette.Accent;
            _toastIcon.Background = full ? Palette.GoodDim : Palette.AccentDim;
            _toastTick.Text = full ? "✓" : "!";
            _toastTick.Foreground = full ? Palette.Good : (Brush)Palette.Accent;

            double fraction = report.Total > 0
                ? (double)report.Applied / report.Total
                : 0.0;
            if (fraction < 0) fraction = 0;
            if (fraction > 1) fraction = 1;
            _toastBar.ColumnDefinitions[0].Width =
                new GridLength(fraction, GridUnitType.Star);
            _toastBar.ColumnDefinitions[1].Width =
                new GridLength(1.0 - fraction, GridUnitType.Star);

            _toastHeadline.Text = full
                ? report.Applied.ToString(CultureInfo.InvariantCulture) + " flags aplicadas na memória"
                : report.Applied.ToString(CultureInfo.InvariantCulture) + " de " +
                  report.Total.ToString(CultureInfo.InvariantCulture) + " flags aplicadas na memória";
            _toastSub.Text = ToastDetail(report, full);

            _toast.BeginAnimation(UIElement.OpacityProperty, null);
            _toast.Opacity = 0;
            _toast.Visibility = Visibility.Visible;
            _toast.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));

            if (_toastTimer != null)
            {
                _toastTimer.Stop();
                _toastTimer.Start();
            }
        }

        private static string ToastDetail(MemoryReport report, bool full)
        {
            string clients = report.Clients == 1
                ? "1 cliente"
                : report.Clients.ToString(CultureInfo.InvariantCulture) + " clientes";
            string pids = PidLine(report);
            string where = clients + (pids.Length > 0 ? " · " + pids : string.Empty);

            if (full)
            {
                string tail = report.Skipped > 0
                    ? (report.Skipped == 1
                        ? "1 string foi para o arquivo"
                        : report.Skipped.ToString(CultureInfo.InvariantCulture) + " strings foram para o arquivo")
                    : "o Roblox já está tunado";
                return where + " · " + tail;
            }

            string detail = string.Empty;
            if (report.Failed > 0)
                detail = report.Failed == 1 ? "1 falhou" : report.Failed + " falharam";
            if (report.Missing > 0)
            {
                if (detail.Length > 0) detail += " · ";
                detail += report.Missing == 1 ? "1 ausente" : report.Missing + " ausentes";
            }
            if (report.Skipped > 0)
            {
                if (detail.Length > 0) detail += " · ";
                detail += report.Skipped == 1 ? "1 ignorada" : report.Skipped + " ignoradas";
            }
            if (detail.Length == 0) detail = "confira o console";

            return where + " · " + detail;
        }

        private static string PidLine(MemoryReport report)
        {
            if (report.Pids == null || report.Pids.Count == 0) return string.Empty;

            StringBuilder text = new StringBuilder(report.Pids.Count == 1 ? "pid " : "pids ");
            for (int i = 0; i < report.Pids.Count && i < 4; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(report.Pids[i].ToString(CultureInfo.InvariantCulture));
            }
            if (report.Pids.Count > 4) text.Append("+");
            return text.ToString();
        }

        private void HideToast()
        {
            if (_toast == null) return;
            if (_toastTimer != null) _toastTimer.Stop();
            _toast.BeginAnimation(UIElement.OpacityProperty, null);
            _toast.Visibility = Visibility.Collapsed;
        }

        private void MinimizeToTray()
        {
            if (_preview || _closing) return;
            EnsureTray();
            ShowInTaskbar = false;
            Hide();
            ShowBackgroundNotice();
        }

                private void ShowBackgroundNotice()
        {
            if (_tray == null) return;

            try
            {
                ShowTrayNoticeWindow();
            }
            catch (Exception)
            {
                try
                {
                    _tray.BalloonTipTitle = "BRstrap ainda est\u00E1 aberto";
                    _tray.BalloonTipText = "O BRstrap continua em segundo plano. Clique no \u00EDcone para abrir, ou use o menu do \u00EDcone para fechar.";
                    _tray.BalloonTipIcon = System.Windows.Forms.ToolTipIcon.Info;
                    _tray.ShowBalloonTip(4000);
                }
                catch (Exception) { }
            }
        }

        private void ShowTrayNoticeWindow()
        {
            if (_preview || _closing) return;

            Window old = _backgroundNotice;
            _backgroundNotice = null;
            if (old != null)
            {
                try { old.Close(); } catch (Exception) { }
            }

            SolidColorBrush bg = new SolidColorBrush(Color.FromRgb(0x14, 0x15, 0x18));
            SolidColorBrush border = new SolidColorBrush(Color.FromRgb(0x2C, 0x2F, 0x36));
            SolidColorBrush text = new SolidColorBrush(Color.FromRgb(0xF3, 0xF4, 0xF6));
            SolidColorBrush muted = new SolidColorBrush(Color.FromRgb(0xA8, 0xAD, 0xB7));
            Brush accent = Palette.Accent;
            Brush accentDim = Palette.AccentDim;
            SolidColorBrush closeFg = new SolidColorBrush(Color.FromRgb(0x9A, 0x9F, 0xA8));
            SolidColorBrush closeHover = new SolidColorBrush(Color.FromRgb(0x2A, 0x2D, 0x33));
            bg.Freeze();
            border.Freeze();
            text.Freeze();
            muted.Freeze();
            closeFg.Freeze();
            closeHover.Freeze();

            Color accentColor = Palette.Accent.Color;
            SolidColorBrush accentBorder = new SolidColorBrush(Color.FromArgb(90, accentColor.R, accentColor.G, accentColor.B));
            accentBorder.Freeze();

            Border shell = new Border();
            shell.Background = bg;
            shell.BorderBrush = border;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(14);
            shell.Padding = new Thickness(0);
            shell.Margin = new Thickness(16);
            shell.SnapsToDevicePixels = true;
            shell.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 30,
                ShadowDepth = 8,
                Opacity = 0.40,
                Direction = 270
            };

            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border accentBar = new Border();
            accentBar.Background = accent;
            accentBar.CornerRadius = new CornerRadius(14, 0, 0, 14);
            root.Children.Add(accentBar);

            Grid content = new Grid();
            content.Margin = new Thickness(16, 16, 14, 15);
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(content, 1);
            root.Children.Add(content);

            Border iconWrap = new Border();
            iconWrap.Width = 42;
            iconWrap.Height = 42;
            iconWrap.CornerRadius = new CornerRadius(11);
            iconWrap.Background = accentDim;
            iconWrap.BorderBrush = accentBorder;
            iconWrap.BorderThickness = new Thickness(1);
            iconWrap.VerticalAlignment = VerticalAlignment.Top;
            iconWrap.Margin = new Thickness(0, 1, 14, 0);

            Image mark = new Image();
            mark.Source = AppIcon.Mark();
            mark.Width = 24;
            mark.Height = 16;
            mark.Stretch = Stretch.Uniform;
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.VerticalAlignment = VerticalAlignment.Center;
            mark.SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);
            iconWrap.Child = mark;
            content.Children.Add(iconWrap);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;

            TextBlock eyebrow = new TextBlock();
            eyebrow.Text = "BRSTRAP";
            eyebrow.FontFamily = Palette.Ui;
            eyebrow.FontSize = 10;
            eyebrow.FontWeight = FontWeights.SemiBold;
            eyebrow.Foreground = accent;
            words.Children.Add(eyebrow);

            TextBlock title = new TextBlock();
            title.Text = "Ainda rodando em segundo plano";
            title.FontFamily = Palette.Ui;
            title.FontSize = 17;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = text;
            title.Margin = new Thickness(0, 3, 0, 0);
            title.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(title);

            TextBlock body = new TextBlock();
            body.Text = "O BRstrap continua ativo na bandeja.\nClique aqui para abrir ou use o menu do \u00EDcone para fechar.";
            body.FontFamily = Palette.Ui;
            body.FontSize = 12.5;
            body.Foreground = muted;
            body.Margin = new Thickness(0, 6, 0, 0);
            body.TextWrapping = TextWrapping.Wrap;
            body.LineHeight = 19;
            words.Children.Add(body);

            Grid.SetColumn(words, 1);
            content.Children.Add(words);

            Border close = new Border();
            close.Width = 28;
            close.Height = 28;
            close.CornerRadius = new CornerRadius(7);
            close.Background = Brushes.Transparent;
            close.VerticalAlignment = VerticalAlignment.Top;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(10, -2, -2, 0);
            close.Cursor = Cursors.Hand;

            TextBlock closeText = new TextBlock();
            closeText.Text = "\u00D7";
            closeText.FontFamily = Palette.Ui;
            closeText.FontSize = 16;
            closeText.Foreground = closeFg;
            closeText.HorizontalAlignment = HorizontalAlignment.Center;
            closeText.VerticalAlignment = VerticalAlignment.Center;
            closeText.Margin = new Thickness(0, -1, 0, 0);
            close.Child = closeText;
            Grid.SetColumn(close, 2);
            content.Children.Add(close);

            shell.Child = root;

            Window notice = new Window();
            notice.WindowStyle = WindowStyle.None;
            notice.ResizeMode = ResizeMode.NoResize;
            notice.AllowsTransparency = true;
            notice.Background = Brushes.Transparent;
            notice.ShowInTaskbar = false;
            notice.ShowActivated = false;
            notice.Topmost = true;
            notice.SizeToContent = SizeToContent.WidthAndHeight;
            notice.MaxWidth = 430;
            notice.MinWidth = 390;
            notice.Content = shell;
            notice.Opacity = 0;

            DispatcherTimer hideTimer = new DispatcherTimer();
            hideTimer.Interval = TimeSpan.FromMilliseconds(5200);
            hideTimer.Tick += delegate
            {
                hideTimer.Stop();
                try { notice.Close(); } catch (Exception) { }
            };

            close.MouseEnter += delegate { close.Background = closeHover; };
            close.MouseLeave += delegate { close.Background = Brushes.Transparent; };
            close.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                try { hideTimer.Stop(); } catch (Exception) { }
                try { notice.Close(); } catch (Exception) { }
            };
            shell.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (close.IsMouseOver) return;
                try { hideTimer.Stop(); } catch (Exception) { }
                try { notice.Close(); } catch (Exception) { }
                try { ShowFromTray(); } catch (Exception) { }
            };
            notice.Closed += delegate
            {
                try { hideTimer.Stop(); } catch (Exception) { }
                if (object.ReferenceEquals(_backgroundNotice, notice)) _backgroundNotice = null;
            };

            _backgroundNotice = notice;
            notice.Show();
            notice.UpdateLayout();

            Rect work = WorkArea();
            notice.Left = work.Right - notice.ActualWidth - 8;
            notice.Top = work.Bottom - notice.ActualHeight - 8;

            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
            fade.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            notice.BeginAnimation(UIElement.OpacityProperty, fade);
            hideTimer.Start();
        }

        private void ShowFromTray()
        {
            if (_closing) return;
            try
            {
                Window notice = _backgroundNotice;
                _backgroundNotice = null;
                if (notice != null)
                {
                    try { notice.Close(); } catch (Exception) { }
                }

                Show();
                ShowInTaskbar = true;
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                Activate();
                UpdateMaximizeGlyph();
            }
            catch (Exception) { }
        }
        private void ExitFromTray()
        {
            if (_closing) return;
            _exitRequested = true;
            try { DisposeTray(); } catch (Exception) { }
            try { Close(); }
            catch (Exception)
            {
                try { System.Windows.Application.Current.Shutdown(); } catch (Exception) { }
            }
        }

        private void EnsureTray()
        {
            if (_tray != null || _preview) return;

            _trayMenu = new System.Windows.Forms.ContextMenuStrip();
            _trayMenu.ShowImageMargin = false;

            System.Windows.Forms.ToolStripMenuItem openItem = new System.Windows.Forms.ToolStripMenuItem("Abrir BRstrap");
            openItem.Font = new System.Drawing.Font(openItem.Font, System.Drawing.FontStyle.Bold);
            openItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); };
            _trayMenu.Items.Add(openItem);

            _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            System.Windows.Forms.ToolStripMenuItem closeItem = new System.Windows.Forms.ToolStripMenuItem("Fechar BRstrap");
            closeItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ExitFromTray)); };
            _trayMenu.Items.Add(closeItem);

            _tray = new System.Windows.Forms.NotifyIcon();
            _tray.Icon = AppIcon.TrayIcon();
            _tray.Text = "BRstrap " + AppIcon.Version;
            _tray.Visible = true;
            _tray.ContextMenuStrip = _trayMenu;
            _tray.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); };
            _tray.BalloonTipClicked += delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); };
        }

        private void DisposeTray()
        {
            System.Windows.Forms.NotifyIcon tray = _tray;
            System.Windows.Forms.ContextMenuStrip menu = _trayMenu;
            Window notice = _backgroundNotice;
            _tray = null;
            _trayMenu = null;
            _backgroundNotice = null;

            try { if (notice != null) notice.Close(); } catch (Exception) { }

            try
            {
                if (tray != null)
                {
                    tray.Visible = false;
                    System.Drawing.Icon icon = tray.Icon;
                    tray.Icon = null;
                    tray.Dispose();
                    if (icon != null) icon.Dispose();
                }
            }
            catch (Exception) { }

            try
            {
                if (menu != null) menu.Dispose();
            }
            catch (Exception) { }
        }

        private void Show(int page)
        {
            _page = page;

            _dashboard.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
            _flags.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
            _presets.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
            _customization.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;
            _logs.Visibility = page == 4 ? Visibility.Visible : Visibility.Collapsed;
            _settings.Visibility = page == 5 ? Visibility.Visible : Visibility.Collapsed;
            _support.Visibility = page == 6 ? Visibility.Visible : Visibility.Collapsed;
            _update.Visibility = page == 7 ? Visibility.Visible : Visibility.Collapsed;
            _assistant.Visibility = page == 8 ? Visibility.Visible : Visibility.Collapsed;

            ApplyNavSelection();

            if (page == 0) _dashboard.Refresh();
            if (page == 1) _flags.Refresh();
            if (page == 2) _presets.Refresh();
            if (page == 3) _customization.Refresh();
            if (page == 4) _logs.Refresh();
            if (page == 5) _settings.Refresh();
            if (page == 7) _update.Refresh();
            if (page == 8) _assistant.Refresh();

            // Fade and slide the freshly opened page. The first paint (before
            // the window is loaded) is left alone so startup stays instant.
            if (_shownPage == page) return;
            _shownPage = page;
            if (!IsLoaded) return;

            FrameworkElement active = null;
            if (page == 0) active = _dashboard;
            else if (page == 1) active = _flags;
            else if (page == 2) active = _presets;
            else if (page == 3) active = _customization;
            else if (page == 4) active = _logs;
            else if (page == 5) active = _settings;
            else if (page == 6) active = _support;
            else if (page == 7) active = _update;
            else active = _assistant;
            Palette.PlayEntrance(active, 10, 210);
        }

        private void ApplyNavSelection()
        {
            for (int i = 0; i < _nav.Length; i++)
            {
                bool active = i == _page;
                _nav[i].Background = active ? Palette.NavActive : Brushes.Transparent;
                _glyphs[i].Fill = active ? Palette.ToolbarPrimary : Palette.Muted;
                _navLabels[i].Foreground = active ? Palette.NavActiveText : Palette.Muted;
                _navLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        // Used by --shotflags so the build can verify the list page too.
        public void ShowFlagsPage()
        {
            Show(1);
        }

        // Used by --shotpage for the remaining pages.
        public void ShowPage(int page)
        {
            Show(page);
        }

        // Test hook: preview the dashboard update banner without touching GitHub.
        internal void ShowUpdateNoticePreview(string version)
        {
            _dashboard.ShowUpdateNotice(version);
        }
    }
}
