// Shell: brand bar, grouped navigation, page host, the watchdog tick.
using System;
using System.Collections.Generic;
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
        private const string IconPresets = "M8 3 H20 V16 H17 V6 H8 Z M4 7 H16 V21 H4 Z";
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
        private DashboardView _dashboard;
        private FlagsView _flags;
        private PresetsView _presets;
        private CustomizationView _customization;
        private SettingsView _settings;
        private LogsView _logs;
        private SupportView _support;
        private UpdateView _update;
        private AssistantView _assistant;
        private readonly Grid _host;
        private readonly bool _preview;
        private readonly Grid _root;
        private readonly Grid _body;

        private Button _maxButton;
        private Button _minButton;
        private Button _closeButton;
        private Path _maxGlyph;
        private Path _restoreGlyph;
        private Button _perfChip;
        private DiscordPresence _presence;
        private bool _maximizeHooked;

        private System.Windows.Forms.NotifyIcon _tray;
        private System.Windows.Forms.ContextMenuStrip _trayMenu;
        private System.Windows.Forms.ToolStripMenuItem _trayOpenItem;
        private System.Windows.Forms.ToolStripMenuItem _trayPerfItem;
        private System.Windows.Forms.ToolStripMenuItem _trayCloseItem;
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

        private Grid _ambient;
        private Rectangle _auroraA;
        private Rectangle _auroraB;
        private Rectangle _ambientAccent;
        private Rectangle _ambientCore;
        private Canvas _particleLayer;
        private readonly List<ClockController> _ambientClocks = new List<ClockController>();
        private readonly List<ClockController> _particleClocks = new List<ClockController>();
        private bool _particlesActive;
        private bool _auroraActive;
        private Border _cursorGlow;
        private TranslateTransform _cursorGlowMove;
        private bool _cursorVisible;
        private long _cursorGlowLastSlide;

        private Grid _backdrop;
        private Image _backdropImage;
        private Border _backdropShade;
        private GifPlayer _backdropPlayer;
        private string _backdropPath;

        private Border[] _navBars;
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
        private Grid _languageOverlay;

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
            Locale.Set(_state.Settings.Language);
            _presence = new DiscordPresence(_state.Settings.DiscordPresence);
            Palette.InstallScrollbars();
            Palette.ApplyAccent(_state.Settings.AccentColor);
            Palette.ApplySecondary(_state.Settings.SecondaryColor);
            Palette.ApplyGlass(_state.Settings.Glass, _state.Settings.GlassIntensity);
            Palette.ApplySurface(_state.Settings.SurfaceColor);
            Palette.ApplyEffectsColor(_state.Settings.EffectsColor);
            Palette.PerformanceMode = _state.Settings != null && _state.Settings.Optimize;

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

            _host = new Grid();
            RebuildPages();

            _nav = new Button[9];
            _glyphs = new Path[9];
            _navLabels = new TextBlock[9];
            _navBars = new Border[9];

            _root = new Grid();
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _ambient = BuildAmbient();
            Grid.SetRowSpan(_ambient, 3);
            _root.Children.Add(_ambient);

            _backdrop = BuildBackdrop();
            Grid.SetRowSpan(_backdrop, 3);
            _root.Children.Add(_backdrop);

            // Pointer halo sits above the ambience/backdrop but under the
            // chrome and pages, so it lights the shell without washing text.
            BuildCursorGlow();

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
            ApplyEffects();
            PreviewMouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (_cursorGlow != null && _state.Settings.CursorGlow)
                    MoveCursorGlow(e.GetPosition(_root));
            };
            MouseLeave += delegate
            {
                if (_cursorVisible) HideCursorGlow();
            };
            SourceInitialized += delegate { ApplyWindowGlass(); };
            if (!_preview)
            {
                // Decorative loops and the GIF backdrop only run while BRStrap
                // is the real foreground window. Behind Roblox or in the tray
                // the WPF render thread can then sleep, leaving the CPU/GPU
                // for the game.
                Activated += delegate { SyncLoops(); };
                Deactivated += delegate { SyncLoops(); };
                StateChanged += delegate { SyncLoops(); };
            }
            Loaded += delegate
            {
                InstallMaximizeHook();
                PlayStartupAnimation();
                ShowLanguageOverlayIfNeeded();
                if (_preview && _state.Settings.CursorGlow && !Palette.PerformanceMode)
                {
                    // Preview screenshots have no real pointer, so place the
                    // halo where a pointer would rest to show the effect.
                    double width = ActualWidth > 0 ? ActualWidth : Width;
                    double height = ActualHeight > 0 ? ActualHeight : Height;
                    MoveCursorGlow(new Point(width * 0.36, height * 0.6), true);
                }
                if (!_preview) SyncLoops();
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
                // Hidden/behind the game: the dashboard refreshes as soon as
                // the window is brought back, so skip the hidden work.
                if (Palette.LoopsPaused) return;
                _dashboard.Refresh();
            };
            _state.MemoryAppliedEvent += ShowApplyToast;
            Locale.Changed += ApplyLanguage;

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
                        // Safety net for missed activation events: decorative
                        // loops only run while this window is the real
                        // foreground window (WPF IsActive can go stale when a
                        // window is shown/hidden outside WPF, e.g. tray).
                        SyncLoops();
                        _state.AutoTick();
                        tick++;
                        // Hidden or behind the game there is nobody looking at
                        // the dashboard or the title bar: skip the periodic UI
                        // rebuilds (process list, version scan, text layout)
                        // so only the lightweight watchdog runs.
                        if ((tick % 4) == 0 && !Palette.LoopsPaused)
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

            _state.Log("INFO", "BRstrap " + AppIcon.Version + " " +
                Locale.L("iniciado", "started", "iniciado"));

            int bools = 0, ints = 0, texts = 0;
            for (int i = 0; i < catalog.Flags.Count; i++)
            {
                if (catalog.Flags[i].Type == FlagType.Toggle) bools++;
                else if (catalog.Flags[i].Type == FlagType.Number) ints++;
                else texts++;
            }

            _state.Log("INFO", Locale.L("catálogo: ", "catalog: ", "catálogo: ") + catalog.Flags.Count + " flags · " + bools +
                " bool, " + ints + " int, " + texts + " string (" + catalog.Source + ")");
            if (!string.IsNullOrEmpty(catalog.LoadWarning))
                _state.Log("WARN", Locale.L("catálogo: ", "catalog: ", "catálogo: ") + catalog.LoadWarning);

            ClientInstall install = RobloxClient.Newest();
            if (install == null)
                _state.Log("WARN", Locale.L("Roblox: nenhuma instalação encontrada", "Roblox: no installation found",
                    "Roblox: no se encontró ninguna instalación"));
            else
                _state.Log("INFO", "Roblox: " + install.Version + " · " + install.Exe);

            int running = RobloxClient.Running();
            string start = Locale.L("conjunto: ", "set: ", "conjunto: ");
            _state.Log("INFO", "Roblox: " + (running > 0
                ? string.Format(Locale.L("{0} processo(s) em execução", "{0} process(es) running", "{0} proceso(s) en ejecución"), running)
                : Locale.L("fechado", "closed", "cerrado")));
            _state.Log("INFO", Locale.L("arquivos: ", "files: ", "archivos: ") + ClientSettings.Describe());
            _state.Log("INFO", Locale.L("configurações: framecap ", "settings: framecap ", "configuración: framecap ") +
                _state.Settings.FrameCap +
                " · auto-reapply " + (_state.Settings.AutoReapply
                    ? Locale.L("ligado", "on", "activado") : Locale.L("desligado", "off", "desactivado")) +
                " (" + _state.Settings.IntervalSeconds + " s) · " +
                Locale.L("ao abrir ", "on launch ", "al abrir ") +
                (_state.Settings.AutoApplyOnLaunch
                    ? Locale.L("ligado", "on", "activado") : Locale.L("desligado", "off", "desactivado")));

            int restored;
            _loading = true;
            try { restored = _state.LoadSaved(); }
            finally { _loading = false; }

            if (restored > 0)
                _state.Log("OK", start + string.Format(
                    Locale.L("{0} flags carregadas de {1}", "{0} flags loaded from {1}", "{0} flags cargadas de {1}"),
                    restored, ClientSettings.SetPath));
            else
                _state.Log("INFO", start + Locale.L("vazio (", "empty (", "vacío (") + ClientSettings.SetPath + ")");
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

            Microsoft.Win32.SystemEvents.SessionEnding += OnSystemSessionEnding;
            if (!_preview)
            {
                try { Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged; }
                catch (Exception) { }
            }

            Closed += delegate
            {
                _closing = true;
                try { Microsoft.Win32.SystemEvents.SessionEnding -= OnSystemSessionEnding; }
                catch (Exception) { }
                try { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; }
                catch (Exception) { }
                try { if (_displayDebounce != null) _displayDebounce.Stop(); }
                catch (Exception) { }
                try
                {
                    if (_timer != null) _timer.Stop();
                    if (_toastTimer != null) _toastTimer.Stop();
                    if (_backdropPlayer != null) _backdropPlayer.Stop();
                    StopClockList(_ambientClocks);
                    StopClockList(_particleClocks);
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

        private void OnSystemSessionEnding(object sender, Microsoft.Win32.SessionEndingEventArgs e)
        {
            try { RunExitCleanup(); }
            catch (Exception) { }
        }

        private DispatcherTimer _displayDebounce;

        // Fires when Windows changes resolution (perf mode, TV, remote desktop).
        // Debounced so Windows has finished updating SystemParameters first.
        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_closing) return;
                    if (_displayDebounce == null)
                    {
                        _displayDebounce = new DispatcherTimer();
                        _displayDebounce.Interval = TimeSpan.FromMilliseconds(350);
                        _displayDebounce.Tick += delegate
                        {
                            _displayDebounce.Stop();
                            FitWindowToScreen();
                        };
                    }
                    _displayDebounce.Stop();
                    _displayDebounce.Start();
                }));
            }
            catch (Exception) { }
        }

        // When the desktop becomes smaller than the window (e.g. the user
        // changed the resolution) the bottom of the UI and the caption buttons
        // end up off-screen. Re-clamp size and position to the current work area
        // so the app is always fully reachable. Modo Desempenho no longer
        // changes the desktop resolution, so this only reacts to real changes.
        private void FitWindowToScreen()
        {
            if (_closing || _exitRequested) return;
            try
            {
                Rect area = WorkArea();
                if (area.Width < 100 || area.Height < 100) return;
                double maxW = Math.Max(320, area.Width - 20);
                double maxH = Math.Max(240, area.Height - 20);

                if (WindowState == WindowState.Normal)
                {
                    if (Width > maxW) Width = maxW;
                    if (Height > maxH) Height = maxH;
                    if (Left < area.Left) Left = area.Left;
                    if (Top < area.Top) Top = area.Top;
                    if (Left + Width > area.Right) Left = Math.Max(area.Left, area.Right - Width);
                    if (Top + Height > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
                }

                // A MinWidth/MinHeight larger than the screen would stop the
                // user from ever shrinking the window back into view.
                if (MinWidth > maxW) MinWidth = maxW;
                if (MinHeight > maxH) MinHeight = maxH;
            }
            catch (Exception) { }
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
                try { _state.Log("WARN", Locale.L("ao fechar: ", "on close: ", "al cerrar: ") + ex.Message); }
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
                _state.EnsureRobloxAutoUpdateBlocked();

                if (_state.Settings.AutoApplyOnLaunch)
                {
                    JObj payload = _state.Payload();
                    if (payload.Count > 0)
                    {
                        ApplyResult result = ClientSettings.Apply(payload);
                        for (int i = 0; i < result.Errors.Count; i++)
                            _state.Log("WARN", Locale.L("ao abrir: ", "on open: ", "al abrir: ") + result.Errors[i]);
                    }
                }

                System.Collections.Generic.List<string> capErrors =
                    new System.Collections.Generic.List<string>();
                GlobalSettings.Sync(_state.Settings.FrameCap, _state.Settings.Optimize,
                    false, capErrors);
                for (int i = 0; i < capErrors.Count; i++)
                    _state.Log("WARN", Locale.L("ao abrir: ", "on open: ", "al abrir: ") + capErrors[i]);

                // Modo Desempenho: borderless fullscreen + per-user tweaks.
                // Old low-res backups are restored by the watcher or here.
                if (_state.Settings.Optimize)
                {
                    PerformanceDisplay.SetEnabled(true, false, _state.Settings.RobloxLowRes,
                        _state.Settings.RobloxLowResResolution);
                    PerformanceDisplay.DrainLogs(_state.Log);
                    _state.RecoverPerformanceDisplay();
                    if (RobloxClient.Running() > 0)
                        _state.ApplyRobloxPriorityBoost(true, false);
                    try { _state.ApplyRobloxWindowPerformanceMode(false, false); } catch (Exception) { } // cleanup legacy mode
                }
                else
                {
                    // Crash/forced-close recovery: restore display/window if a backup was left behind.
                    _state.RecoverPerformanceDisplay();
                    try { _state.ApplyRobloxWindowPerformanceMode(false, false); } catch (Exception) { }
                }
            }
            catch (Exception ex)
            {
                // Never let a cleanup/apply failure stop the window from opening.
                _state.Log("WARN", Locale.L("ao abrir: ", "on open: ", "al abrir: ") + ex.Message);
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        // True only while BRStrap's window (or one of its own popups/dialogs)
        // is the window the user is actually working with. GetForegroundWindow
        // is the source of truth: WPF's IsActive can remain true after an
        // external show/hide, which would keep the loops burning CPU behind
        // Roblox.
        private bool IsAppForeground()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd)) return false;
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                if (fg == hwnd) return true;
                return GetAncestor(fg, 3 /* GA_ROOTOWNER */) == hwnd;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private DateTime _lastFootprintTrim = DateTime.MinValue;
        private bool _footprintInBackground;

        private void SyncLoops()
        {
            if (_preview) return;
            bool minimized = WindowState == WindowState.Minimized;
            bool foreground = IsAppForeground();
            bool paused = minimized || !foreground;
            Palette.SetLoopsPaused(paused);
            if (_backdropPlayer != null) _backdropPlayer.SetPaused(paused);
            if (_customization != null) _customization.SetPreviewPaused(paused);
            if (paused && _cursorGlow != null)
            {
                // No pointer halo while another app is in front; the next
                // mouse move brings it back.
                _cursorVisible = false;
                _cursorGlow.BeginAnimation(UIElement.OpacityProperty, null);
                _cursorGlow.Opacity = 0;
            }

            // Performance Mode: while BRStrap is hidden behind the game (or
            // any other app), hand its memory pages over to Roblox: low
            // memory priority plus a trimmed working set, refreshed every
            // 10 s. Restored the moment the window comes back or the mode is
            // turned off.
            bool background = paused && _state != null && _state.Settings != null &&
                _state.Settings.Optimize;
            if (background)
            {
                DateTime now = DateTime.UtcNow;
                if (!_footprintInBackground ||
                    (now - _lastFootprintTrim).TotalSeconds >= 10)
                {
                    _lastFootprintTrim = now;
                    _footprintInBackground = true;
                    SystemTweaks.SetBackgroundFootprint(true);
                }
            }
            else if (_footprintInBackground)
            {
                _footprintInBackground = false;
                SystemTweaks.SetBackgroundFootprint(false);
            }
        }

        private void PlayStartupAnimation()
        {
            try
            {
                if (_root == null) return;

                Palette.PerformanceMode = _state != null && _state.Settings != null && _state.Settings.Optimize;
                if (Palette.PerformanceMode)
                {
                    _root.Opacity = 1;
                    _root.RenderTransform = null;
                    return;
                }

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
                    _state.Log("WARN", Locale.L("ao fechar: ", "on close: ", "al cerrar: ") + errors[i]);

                if (removed > 0)
                    _state.Log("INFO", Locale.L(
                        "ao fechar: ClientAppSettings limpo (Roblox inicia sem flags)",
                        "on close: ClientAppSettings cleaned (Roblox starts without flags)",
                        "al cerrar: ClientAppSettings limpio (Roblox inicia sin flags)"));
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("ao fechar: ", "on close: ", "al cerrar: ") + ex.Message);
            }

            try
            {
                // Stop the Roblox window watcher and give the game window back
                // its original style and size if perf mode changed it.
                PerformanceDisplay.Shutdown(true);
                PerformanceDisplay.DrainLogs(_state.Log);
            }
            catch (Exception) { }

            try
            {
                // Restore Roblox process priority if perf mode boosted it.
                _state.ApplyRobloxPriorityBoost(false, false);
            }
            catch (Exception) { }

            try
            {
                // Restore power plan / GPU preference / Game DVR if perf mode changed them.
                _state.ApplySystemTweaks(false, false);
            }
            catch (Exception) { }

            try
            {
                System.Collections.Generic.List<string> capErrors =
                    new System.Collections.Generic.List<string>();
                bool capRestored = GlobalSettings.RestoreOriginal(true, capErrors);
                for (int i = 0; i < capErrors.Count; i++)
                    _state.Log("WARN", Locale.L("ao fechar: ", "on close: ", "al cerrar: ") + capErrors[i]);

                // If the process list cannot be read, Running() returns -1 and
                // the backup is kept: without a clear "client closed" answer it
                // is not safe to discard the original values.
                int running = -1;
                try { running = RobloxClient.Running(); }
                catch (Exception) { running = -1; }

                if (capRestored && running == 0) GlobalSettings.ForgetBackup();
                if (capRestored)
                    _state.Log("INFO", Locale.L("ao fechar: framerate cap/qualidade restaurados",
                        "on close: framerate cap/quality restored", "al cerrar: framerate cap/calidad restaurados"));
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("ao fechar: ", "on close: ", "al cerrar: ") + ex.Message);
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


        private void RebuildPages()
        {
            // Recreate page views so perf-mode toggles actually remove existing animations/sheens.
            Palette.ResetLoops();
            _dashboard = new DashboardView(_state, Show, delegate { Show(1); },
                delegate
                {
                    Show(5);
                    _settings.FocusRobloxUpdate(true);
                },
                ShowRobloxProfileSettings);
            _flags = new FlagsView(_state);
            _presets = new PresetsView(_state);
            _customization = new CustomizationView(_state, ApplyBackdrop, ApplyGlass, ApplySurfaceTheme,
                ApplyWindowLayout, ApplyEffects);
            _settings = new SettingsView(_state, ApplyDiscordPresence, ApplyPerformanceVisuals, ApplyImportedProfileVisuals,
                RefreshProfileFromSettings);
            _logs = new LogsView(_state);
            _support = new SupportView(_state);
            _update = new UpdateView(_state, _preview);
            _assistant = new AssistantView(_state);

            _host.Children.Clear();
            _host.Children.Add(_dashboard);
            _host.Children.Add(_flags);
            _host.Children.Add(_presets);
            _host.Children.Add(_customization);
            _host.Children.Add(_logs);
            _host.Children.Add(_settings);
            _host.Children.Add(_support);
            _host.Children.Add(_update);
            _host.Children.Add(_assistant);
        }

        private void ApplyPerformanceVisuals()
        {
            // Toggle path: disable/enable strap-side effects without moving/rebuilding the window.
            try
            {
                Palette.PerformanceMode = _state != null && _state.Settings != null && _state.Settings.Optimize;
                RebuildPages();
                BuildShell();
                ApplyGlass();
                Show(_page);
                if (_root != null)
                {
                    _root.BeginAnimation(UIElement.OpacityProperty, null);
                    _root.Opacity = 1;
                    _root.RenderTransform = null;
                }
                RefreshChrome();
                SyncLoops();
            }
            catch (Exception ex)
            {
                try { _state.Log("WARN", Locale.L("desempenho: ", "performance: ", "rendimiento: ") + ex.Message); } catch (Exception) { }
            }
        }
        private void ShowRobloxProfileSettings()
        {
            Show(5);
            if (_settings != null) _settings.FocusRobloxProfile();
        }

        private void RefreshProfileFromSettings()
        {
            try
            {
                if (_dashboard != null) _dashboard.RefreshProfileNow();
            }
            catch (Exception)
            {
            }
        }

        // Recolours the base surfaces (panels, cards, chrome). Pages are
        // rebuilt because hero washes and cached swatches bake the surface
        // colour in; the permanent shell only holds shared mutable brushes.
        private void ApplySurfaceTheme()
        {
            Palette.ApplySurface(_state.Settings.SurfaceColor);
            try
            {
                RebuildPages();
                BuildShell();
                Show(_page);
                RefreshChrome();
                ApplyGlass();
                if (_root != null)
                {
                    _root.BeginAnimation(UIElement.OpacityProperty, null);
                    _root.Opacity = 1;
                    _root.RenderTransform = null;
                }
                SyncLoops();
            }
            catch (Exception ex)
            {
                try { _state.Log("WARN", Locale.L("customização: falha ao aplicar cor base: ",
                    "customization: failed to apply base color: ",
                    "personalización: falló al aplicar color base: ") + ex.Message); } catch (Exception) { }
            }
        }

        private void ApplyImportedProfileVisuals()
        {
            // Profile import may change layout/language/accent/performance mode; do a full refresh.
            try
            {
                Palette.PerformanceMode = _state != null && _state.Settings != null && _state.Settings.Optimize;
                ApplyWindowLayout();
            }
            catch (Exception ex)
            {
                try { _state.Log("WARN", Locale.L("perfil: falha ao aplicar layout: ", "profile: failed to apply layout: ", "perfil: falló al aplicar el diseño: ") + ex.Message); } catch (Exception) { }
            }

            try
            {
                Palette.PerformanceMode = _state != null && _state.Settings != null && _state.Settings.Optimize;
                Palette.ApplySurface(_state.Settings.SurfaceColor);
                RebuildPages();
                BuildShell();
                ApplyGlass();
            }
            catch (Exception ex)
            {
                try { _state.Log("WARN", Locale.L("perfil: falha ao aplicar visual: ", "profile: failed to apply visuals: ", "perfil: falló al aplicar lo visual: ") + ex.Message); } catch (Exception) { }
            }

            try
            {
                string target = Locale.Normalize(_state.Settings.Language);
                if (target.Length == 0) target = Locale.Portuguese;
                if (!string.Equals(Locale.Current, target, StringComparison.Ordinal))
                    Locale.Set(target); // triggers ApplyLanguage -> rebuilds nav/shell/texts
                else
                    ApplyLanguage();
            }
            catch (Exception ex)
            {
                try { _state.Log("WARN", Locale.L("idioma: ", "language: ", "idioma: ") + ex.Message); } catch (Exception) { }
            }

            try
            {
                if (Palette.PerformanceMode && _root != null)
                {
                    _root.BeginAnimation(UIElement.OpacityProperty, null);
                    _root.Opacity = 1;
                    _root.RenderTransform = null;
                }
                Show(_page);
                RefreshChrome();
            }
            catch (Exception) { }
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
            bar.Height = 36;
            bar.Background = Palette.Chrome;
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

            // The BR mark is white, so it sits on a dark accent tile to stay
            // visible on light base colours too.
            Border iconTile = new Border();
            iconTile.Width = 18;
            iconTile.Height = 18;
            iconTile.CornerRadius = new CornerRadius(5);
            iconTile.Background = Palette.BrandTile;
            iconTile.VerticalAlignment = VerticalAlignment.Center;

            Image icon = new Image();
            icon.Source = AppIcon.Mark();
            icon.Width = 13;
            icon.Height = 13;
            icon.Stretch = Stretch.Uniform;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            iconTile.Child = icon;
            brand.Children.Add(iconTile);

            TextBlock title = Palette.Label("BRstrap " + AppIcon.Version, 11.5,
                Palette.TextSoft, FontWeights.SemiBold);
            title.Margin = new Thickness(8, 0, 0, 0);
            title.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(title);
            line.Children.Add(brand);

            // Always-reachable escape hatch: when Modo Desempenho is on, the
            // title bar shows a chip that turns it off in one click, no matter
            // which page is open or how small the screen is.
            _perfChip = new Button();
            _perfChip.Focusable = false;
            _perfChip.Cursor = Cursors.Hand;
            _perfChip.HorizontalAlignment = HorizontalAlignment.Left;
            _perfChip.VerticalAlignment = VerticalAlignment.Center;
            _perfChip.Margin = new Thickness(14, 0, 0, 0);
            _perfChip.Padding = new Thickness(9, 2, 9, 2);
            _perfChip.BorderThickness = new Thickness(0);
            _perfChip.Background = Palette.AccentDim;
            _perfChip.Template = ChipTemplate();
            _perfChip.Content = Palette.Label(
                Locale.L("Modo Desempenho ativo · Desativar", "Performance Mode on · Turn off", "Modo Rendimiento activo · Desactivar"),
                10, Palette.NavActiveText, FontWeights.SemiBold);
            _perfChip.ToolTip = Locale.L(
                "Desliga o Modo Desempenho agora e restaura janela do Roblox, configurações e prioridade",
                "Turns Performance Mode off now and restores the Roblox window, settings and priority",
                "Desactiva el Modo Rendimiento ahora y restaura la ventana de Roblox, configuración y prioridad");
            AutomationProperties.SetName(_perfChip, Locale.L("Desativar Modo Desempenho", "Turn off Performance Mode",
                "Desactivar Modo Rendimiento"));
            _perfChip.Visibility = _state.Settings.Optimize ? Visibility.Visible : Visibility.Collapsed;
            _perfChip.MouseEnter += delegate { try { _perfChip.Background = Palette.PanelAlt; } catch (Exception) { } };
            _perfChip.MouseLeave += delegate { try { _perfChip.Background = Palette.AccentDim; } catch (Exception) { } };
            _perfChip.Click += delegate { DisablePerformanceMode(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_perfChip, true);
            Grid.SetColumn(_perfChip, 1);
            line.Children.Add(_perfChip);

            SolidColorBrush hover = (SolidColorBrush)Palette.NavHover;
            SolidColorBrush closeHover = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
            closeHover.Freeze();

            StackPanel controls = new StackPanel();
            controls.Orientation = Orientation.Horizontal;
            controls.HorizontalAlignment = HorizontalAlignment.Right;

            _minButton = CaptionButton(Locale.L("minimizar", "minimize", "minimizar"), "M 0,5 L 10,5", hover,
                delegate { MinimizeToTray(); });
            controls.Children.Add(_minButton);

            _maxGlyph = CaptionPath("M 0.5,0.5 L 9.5,0.5 L 9.5,9.5 L 0.5,9.5 Z");
            _restoreGlyph = CaptionPath("M 0,2.5 L 7.5,2.5 L 7.5,10 L 0,10 Z M 2.5,0 L 10,0 L 10,7.5 L 7.5,7.5");
            _restoreGlyph.Visibility = Visibility.Collapsed;

            Canvas glyphs = new Canvas();
            glyphs.Width = 10;
            glyphs.Height = 10;
            glyphs.Children.Add(_maxGlyph);
            glyphs.Children.Add(_restoreGlyph);

            _maxButton = CaptionButton(Locale.L("maximizar", "maximize", "maximizar"), null, hover,
                delegate { ToggleMaximize(); });
            _maxButton.Content = glyphs;
            controls.Children.Add(_maxButton);

            _closeButton = CaptionButton(Locale.L("fechar", "close", "cerrar"), "M 0,0 L 10,10 M 10,0 L 0,10",
                closeHover, delegate { SystemCommands.CloseWindow(this); });
            controls.Children.Add(_closeButton);

            Grid.SetColumn(controls, 2);
            line.Children.Add(controls);

            bar.Child = line;
            return bar;
        }

        private Button CaptionButton(string tooltip, string glyph, Brush hover, Action click)
        {
            Button button = new Button();
            button.Width = 46;
            button.Height = 35;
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

        private static ControlTemplate ChipTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            border.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Border.BackgroundProperty));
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

            RefreshCaptionTexts();
        }

        // Window chrome lives outside the rebuilt pages, so its tooltips and
        // automation names follow the language explicitly.
        private void RefreshCaptionTexts()
        {
            bool maximized = WindowState == WindowState.Maximized;
            if (_minButton != null)
            {
                string text = Locale.L("minimizar", "minimize", "minimizar");
                _minButton.ToolTip = text;
                AutomationProperties.SetName(_minButton, text);
            }
            if (_maxButton != null)
            {
                string text = maximized
                    ? Locale.L("restaurar", "restore", "restaurar")
                    : Locale.L("maximizar", "maximize", "maximizar");
                _maxButton.ToolTip = text;
                AutomationProperties.SetName(_maxButton, text);
            }
            if (_closeButton != null)
            {
                string text = Locale.L("fechar", "close", "cerrar");
                _closeButton.ToolTip = text;
                AutomationProperties.SetName(_closeButton, text);
            }
        }

        private void InstallMaximizeHook()
        {
            if (_maximizeHooked) return;

            HwndSource source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if (source == null) return;

            source.AddHook(MaximizeHook);
            _maximizeHooked = true;
        }

        // WindowChrome lets a maximized window cover the taskbar; keep it
        // inside the monitor's work area.
        private IntPtr MaximizeHook(IntPtr hwnd, int message, IntPtr wParam,
            IntPtr lParam, ref bool handled)
        {
            // Installer asks for a clean exit; WM_CLOSE alone only minimizes to tray.
            if (message == 0x8001)
            {
                handled = true;
                try
                {
                    Dispatcher.BeginInvoke(new Action(ExitFromTray));
                }
                catch (Exception) { }
                return IntPtr.Zero;
            }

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
            top.Background = Palette.Chrome;
            top.BorderBrush = Palette.LineSoft;
            top.BorderThickness = new Thickness(0, 0, 0, 1);
            top.Padding = new Thickness(20, 12, 20, 12);

            Grid line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid brand = new Grid();
            brand.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            brand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border mark = new Border();
            mark.Width = 38;
            mark.Height = 38;
            mark.CornerRadius = new CornerRadius(11);
            mark.Background = Palette.BrandTile;
            mark.BorderBrush = Palette.Accent;
            mark.BorderThickness = new Thickness(1);
            mark.VerticalAlignment = VerticalAlignment.Center;

            Image logo = new Image();
            logo.Source = AppIcon.Mark();
            logo.Width = 20;
            logo.Height = 20;
            logo.Stretch = Stretch.Uniform;
            logo.SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            mark.Child = logo;
            brand.Children.Add(mark);

            StackPanel words = new StackPanel();
            words.Margin = new Thickness(10, 0, 0, 0);
            words.VerticalAlignment = VerticalAlignment.Center;
            TextBlock wordmark = Palette.Label("BRstrap", 17, Palette.Text, FontWeights.Bold);
            wordmark.FontFamily = Palette.Display;
            words.Children.Add(wordmark);
            TextBlock sub = Palette.Label("BY S7HU", 10, Palette.AccentInk, FontWeights.SemiBold);
            sub.Margin = new Thickness(1, -1, 0, 0);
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
            version.Background = Palette.AccentDim;
            version.BorderBrush = Palette.Line;
            version.BorderThickness = new Thickness(1);
            version.CornerRadius = new CornerRadius(20);
            version.Padding = new Thickness(11, 4, 11, 4);
            version.Child = Palette.MonoLabel("v" + AppIcon.Version, 10, Palette.NavActiveText);
            right.Children.Add(version);

            Grid.SetColumn(right, 1);
            line.Children.Add(right);

            top.Child = line;
            return top;
        }

        // ---------- backdrop ----------

        // Painted behind every page: a faint dot grid over the near-black
        // shell, an aurora glow in the theme's complementary hue and an accent
        // glow anchored to the top-right. It always shows, even when a
        // wallpaper is loaded, and the optional layers (drifting aurora and
        // particle specks) are switched on top of it by ApplyEffects.
        private Grid BuildAmbient()
        {
            Grid layer = new Grid();
            layer.IsHitTestVisible = false;
            layer.Background = Palette.Back;

            DrawingBrush grid = new DrawingBrush();
            grid.TileMode = TileMode.Tile;
            grid.Viewport = new Rect(0, 0, 28, 28);
            grid.ViewportUnits = BrushMappingMode.Absolute;
            grid.Stretch = Stretch.None;
            GeometryDrawing dot = new GeometryDrawing(
                new SolidColorBrush(Color.FromArgb(30, 148, 164, 204)), null,
                new EllipseGeometry(new Point(1.5, 1.5), 1.0, 1.0));
            grid.Drawing = dot;
            Rectangle dots = new Rectangle();
            dots.Fill = grid;
            layer.Children.Add(dots);

            _auroraA = new Rectangle();
            _auroraA.Fill = Palette.PinnedAuroraGlow(0.30);
            _auroraA.Width = 900;
            _auroraA.Height = 760;
            _auroraA.HorizontalAlignment = HorizontalAlignment.Left;
            _auroraA.VerticalAlignment = VerticalAlignment.Bottom;
            _auroraA.Margin = new Thickness(-360, 0, 0, -390);
            layer.Children.Add(_auroraA);

            _auroraB = new Rectangle();
            _auroraB.Fill = Palette.PinnedAuroraGlow(0.18);
            _auroraB.Width = 640;
            _auroraB.Height = 520;
            _auroraB.HorizontalAlignment = HorizontalAlignment.Center;
            _auroraB.VerticalAlignment = VerticalAlignment.Top;
            _auroraB.Margin = new Thickness(-260, -280, 0, 0);
            layer.Children.Add(_auroraB);

            _ambientAccent = new Rectangle();
            _ambientAccent.Fill = Palette.PinnedEffectAltGlow(0.26);
            _ambientAccent.Width = 820;
            _ambientAccent.Height = 620;
            _ambientAccent.HorizontalAlignment = HorizontalAlignment.Right;
            _ambientAccent.VerticalAlignment = VerticalAlignment.Top;
            _ambientAccent.Margin = new Thickness(0, -260, -240, 0);
            layer.Children.Add(_ambientAccent);

            _ambientCore = new Rectangle();
            _ambientCore.Fill = Palette.PinnedEffectAltGlow(0.16);
            _ambientCore.Width = 520;
            _ambientCore.Height = 420;
            _ambientCore.HorizontalAlignment = HorizontalAlignment.Right;
            _ambientCore.VerticalAlignment = VerticalAlignment.Top;
            _ambientCore.Margin = new Thickness(0, -90, -70, 0);
            layer.Children.Add(_ambientCore);

            _particleLayer = new Canvas();
            _particleLayer.IsHitTestVisible = false;
            _particleLayer.Visibility = Visibility.Collapsed;
            layer.Children.Add(_particleLayer);
            return layer;
        }

        // Soft accent halo that follows the pointer. It lives above the pages
        // but below the toast, and it is skipped entirely in Modo Desempenho.
        private void BuildCursorGlow()
        {
            _cursorGlowMove = new TranslateTransform(0, 0);
            _cursorGlow = new Border();
            _cursorGlow.Width = 280;
            _cursorGlow.Height = 280;
            _cursorGlow.CornerRadius = new CornerRadius(140);
            _cursorGlow.Background = Palette.PinnedAuroraGlow(0.20);
            _cursorGlow.IsHitTestVisible = false;
            _cursorGlow.Opacity = 0;
            _cursorGlow.RenderTransform = _cursorGlowMove;
            _cursorGlow.HorizontalAlignment = HorizontalAlignment.Left;
            _cursorGlow.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetRowSpan(_cursorGlow, 3);
            _root.Children.Add(_cursorGlow);
        }

        // ---------- optional ambience effects ----------

        // Reconciles the optional window-level effects with the saved
        // settings. Called at startup and whenever the Customization page
        // changes a toggle; no page rebuild is needed because these layers
        // live in the permanent shell.
        private void ApplyEffects()
        {
            if (_state == null || _state.Settings == null || _ambient == null) return;
            bool optimize = _state.Settings.Optimize;
            bool auroraOn = !optimize && _state.Settings.Aurora;
            bool particlesOn = !optimize && _state.Settings.Particles;
            bool cursorOn = !optimize && _state.Settings.CursorGlow;

            // Aurora: the glows are always part of the shell; the toggle
            // decides whether they drift. Restarting the clocks is cheap and
            // keeps switching on/off deterministic.
            if (_auroraActive != auroraOn)
            {
                _auroraActive = auroraOn;
                StopClockList(_ambientClocks);
                if (_auroraA != null)
                {
                    _auroraA.RenderTransform = null;
                    _auroraB.RenderTransform = null;
                    if (_ambientAccent != null) _ambientAccent.RenderTransform = null;
                    if (_ambientCore != null) _ambientCore.RenderTransform = null;
                }
                if (auroraOn && _auroraA != null)
                {
                    AnimateAurora(_auroraA, -26, 42, 19);
                    AnimateAurora(_auroraB, 22, -34, 23);
                    AnimateAurora(_ambientAccent, 14, -22, 25);
                    AnimateAurora(_ambientCore, -10, 16, 11);
                }
            }

            RebuildParticles(particlesOn);

            if (!cursorOn && _cursorGlow != null)
            {
                _cursorVisible = false;
                _cursorGlow.BeginAnimation(UIElement.OpacityProperty, null);
                _cursorGlow.Opacity = 0;
            }
        }

        // Drives one rectangle's render transform in a slow, seamless loop
        // (AutoReverse + SineEase) so the aurora never jumps at wrap-around.
        private void AnimateAurora(Rectangle rect, double offsetX, double offsetY, double seconds)
        {
            if (rect == null) return;
            TranslateTransform move = new TranslateTransform(0, 0);
            rect.RenderTransform = move;

            SineEase ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            DoubleAnimation animateX = new DoubleAnimation(offsetX, TimeSpan.FromSeconds(seconds));
            animateX.AutoReverse = true;
            animateX.RepeatBehavior = RepeatBehavior.Forever;
            animateX.EasingFunction = ease;

            // Slightly slower vertical motion keeps the loop from looking
            // like a simple diagonal bounce.
            DoubleAnimation animateY = new DoubleAnimation(offsetY, TimeSpan.FromSeconds(seconds * 1.25));
            animateY.AutoReverse = true;
            animateY.RepeatBehavior = RepeatBehavior.Forever;
            animateY.EasingFunction = ease;

            ClockController cx = Palette.ApplyControllableClock(move, TranslateTransform.XProperty, animateX);
            if (cx != null) _ambientClocks.Add(cx);
            ClockController cy = Palette.ApplyControllableClock(move, TranslateTransform.YProperty, animateY);
            if (cy != null) _ambientClocks.Add(cy);
        }

        private static void StopClockList(List<ClockController> list)
        {
            for (int i = 0; i < list.Count; i++) Palette.ReleasePinnedClock(list[i]);
            list.Clear();
        }

        // ---------- particle specks ----------

        // Slow, low-opacity specks drifting above the aurora. Rebuilt when the
        // toggle changes; each speck gets its own transform and opacity pulse.
        private void RebuildParticles(bool enabled)
        {
            if (_particlesActive == enabled && _particleLayer != null &&
                _particleLayer.Visibility == (enabled ? Visibility.Visible : Visibility.Collapsed))
                return;
            _particlesActive = enabled;
            StopClockList(_particleClocks);
            if (_particleLayer == null) return;
            _particleLayer.Children.Clear();
            _particleLayer.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            if (!enabled) return;

            Random random = new Random(20261225);
            const int count = 26;
            for (int i = 0; i < count; i++)
            {
                double size = 2.0 + random.NextDouble() * 2.6;
                Ellipse speck = new Ellipse();
                speck.Width = size;
                speck.Height = size;
                bool altTint = i % 3 == 0;
                speck.Fill = altTint ? (Brush)Palette.EffectAlt : (Brush)Palette.EffectColor;
                speck.Opacity = 0.12;
                speck.IsHitTestVisible = false;

                Canvas.SetLeft(speck, random.NextDouble() * 1360);
                Canvas.SetTop(speck, random.NextDouble() * 860);

                TranslateTransform move = new TranslateTransform(0, 0);
                speck.RenderTransform = move;
                _particleLayer.Children.Add(speck);

                double driftX = (random.NextDouble() * 2 - 1) * 34;
                double driftY = -14 - random.NextDouble() * 26;
                double driftDuration = 9 + random.NextDouble() * 9;
                double driftDelay = random.NextDouble() * 6;
                double minOpacity = 0.08 + random.NextDouble() * 0.08;
                double maxOpacity = 0.28 + random.NextDouble() * 0.22;
                double pulseDuration = 2.8 + random.NextDouble() * 3.4;
                double pulseDelay = random.NextDouble() * 5;

                SineEase ease = new SineEase { EasingMode = EasingMode.EaseInOut };

                DoubleAnimation driftXAnim = new DoubleAnimation(0, driftX,
                    TimeSpan.FromSeconds(driftDuration));
                driftXAnim.BeginTime = TimeSpan.FromSeconds(driftDelay);
                driftXAnim.AutoReverse = true;
                driftXAnim.RepeatBehavior = RepeatBehavior.Forever;
                driftXAnim.EasingFunction = ease;
                ClockController cx = Palette.ApplyControllableClock(move,
                    TranslateTransform.XProperty, driftXAnim);
                if (cx != null) _particleClocks.Add(cx);

                DoubleAnimation driftYAnim = new DoubleAnimation(0, driftY,
                    TimeSpan.FromSeconds(driftDuration * 1.3));
                driftYAnim.BeginTime = TimeSpan.FromSeconds(driftDelay);
                driftYAnim.AutoReverse = true;
                driftYAnim.RepeatBehavior = RepeatBehavior.Forever;
                driftYAnim.EasingFunction = ease;
                ClockController cy = Palette.ApplyControllableClock(move,
                    TranslateTransform.YProperty, driftYAnim);
                if (cy != null) _particleClocks.Add(cy);

                DoubleAnimation pulse = new DoubleAnimation(minOpacity, maxOpacity,
                    TimeSpan.FromSeconds(pulseDuration));
                pulse.BeginTime = TimeSpan.FromSeconds(pulseDelay);
                pulse.AutoReverse = true;
                pulse.RepeatBehavior = RepeatBehavior.Forever;
                pulse.EasingFunction = ease;
                ClockController cp = Palette.ApplyControllableClock(speck,
                    UIElement.OpacityProperty, pulse);
                if (cp != null) _particleClocks.Add(cp);
            }
        }

        // ---------- pointer halo ----------

        private void MoveCursorGlow(Point point)
        {
            MoveCursorGlow(point, false);
        }

        private void MoveCursorGlow(Point point, bool immediate)
        {
            if (_cursorGlow == null || _root == null) return;
            if (Palette.PerformanceMode || _state.Settings.Optimize || !_state.Settings.CursorGlow)
            {
                HideCursorGlow();
                return;
            }

            double targetX = point.X - _cursorGlow.Width / 2;
            double targetY = point.Y - _cursorGlow.Height / 2;
            if (!_cursorVisible)
            {
                _cursorVisible = true;
                _cursorGlowMove.BeginAnimation(TranslateTransform.XProperty, null);
                _cursorGlowMove.BeginAnimation(TranslateTransform.YProperty, null);
                _cursorGlowMove.X = targetX;
                _cursorGlowMove.Y = targetY;
                _cursorGlow.BeginAnimation(UIElement.OpacityProperty, null);
                _cursorGlow.Opacity = immediate ? 1 : 0;
                _cursorGlowLastSlide = 0;
            }

            if (immediate)
            {
                _cursorGlowMove.BeginAnimation(TranslateTransform.XProperty, null);
                _cursorGlowMove.BeginAnimation(TranslateTransform.YProperty, null);
                _cursorGlowMove.X = targetX;
                _cursorGlowMove.Y = targetY;
                _cursorGlow.Opacity = 1;
                return;
            }

            // High-polling mice fire far more moves than the screen repaints;
            // cap the halo animation to roughly one start per frame.
            long now = DateTime.UtcNow.Ticks;
            if (_cursorGlowLastSlide != 0 &&
                now - _cursorGlowLastSlide < TimeSpan.TicksPerMillisecond * 14)
                return;
            _cursorGlowLastSlide = now;

            QuadraticEase ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation slideX = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(190));
            slideX.EasingFunction = ease;
            _cursorGlowMove.BeginAnimation(TranslateTransform.XProperty, slideX);
            DoubleAnimation slideY = new DoubleAnimation(targetY, TimeSpan.FromMilliseconds(190));
            slideY.EasingFunction = ease;
            _cursorGlowMove.BeginAnimation(TranslateTransform.YProperty, slideY);

            if (_cursorGlow.Opacity < 0.99)
            {
                DoubleAnimation fade = new DoubleAnimation(1, TimeSpan.FromMilliseconds(260));
                fade.EasingFunction = ease;
                _cursorGlow.BeginAnimation(UIElement.OpacityProperty, fade);
            }
        }

        private void HideCursorGlow()
        {
            if (_cursorGlow == null) return;
            if (_cursorVisible)
            {
                _cursorVisible = false;
                DoubleAnimation fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180));
                _cursorGlow.BeginAnimation(UIElement.OpacityProperty, fade);
            }
            else
            {
                _cursorGlow.BeginAnimation(UIElement.OpacityProperty, null);
                _cursorGlow.Opacity = 0;
            }
        }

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
            _backdropPlayer.SetPaused(Palette.LoopsPaused);

            _backdropShade = new Border();
            _backdropShade.Background = new SolidColorBrush(Color.FromArgb(125, 5, 6, 10));

            Grid grid = new Grid();
            grid.Children.Add(_backdropImage);
            grid.Children.Add(_backdropShade);
            grid.Visibility = Visibility.Collapsed;
            return grid;
        }

        private void ApplyBackdrop()
        {
            if (_backdrop == null) return;

            // Performance mode: skip backdrop/GIF decode and painting for max strap FPS.
            // The glass effect no longer hides the chosen background: the
            // translucent cards and bars sit over the image instead.
            if (_state.Settings.Optimize)
            {
                _backdropPlayer.Clear();
                _backdropPath = null;
                _backdropImage.Source = null;
                _backdrop.Visibility = Visibility.Collapsed;
                return;
            }

            int dim = _state.Settings.BackgroundDim;
            if (dim < 0) dim = 0;
            if (dim > 90) dim = 90;
            _backdropShade.Background = Palette.BackdropShade(dim / 100.0);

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
            bool glass = _state.Settings.Glass && !(_state.Settings != null && _state.Settings.Optimize);
            Palette.ApplyGlass(glass, _state.Settings.GlassIntensity);
            // The shell is painted by _ambient; with glass on the Window must
            // not add a second tint on top of the acrylic backdrop.
            Background = glass ? Brushes.Transparent : Palette.Back;
            ApplyBackdrop();
            ApplyEffects();
            if (_logs != null) _logs.RefreshTheme();
            ApplyWindowGlass();
        }

        private void ApplyWindowGlass()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;

            bool on = _state.Settings.Glass && !(_state.Settings != null && _state.Settings.Optimize);

            try
            {
                HwndSource source = HwndSource.FromHwnd(handle);
                if (source != null && source.CompositionTarget != null)
                {
                    source.CompositionTarget.BackgroundColor = on
                        ? Colors.Transparent
                        : Palette.SurfaceColor;
                }

                string mode = WindowGlass.Apply(handle, on);
                if (on) _state.Log("OK", Locale.L("vidro: ", "glass: ", "vidrio: ") + mode);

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
                _state.Log("WARN", Locale.L("vidro: ", "glass: ", "vidrio: ") + ex.Message);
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
                return Locale.L("indisponível", "unavailable", "no disponible");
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
                groups.Children.Add(NavGroup(Locale.T("nav.group.overview"),
                    new string[] { IconHome },
                    new string[] { Locale.T("nav.home") },
                    new int[] { 0 }, true));
                groups.Children.Add(NavGroup(Locale.T("nav.group.configure"),
                    new string[] { IconFlags, IconPresets, IconCustomization },
                    new string[] { Locale.T("nav.flags"), Locale.T("nav.presets"), Locale.T("nav.customization") },
                    new int[] { 1, 2, 3 }, true));
                groups.Children.Add(NavGroup(Locale.T("nav.group.tools"),
                    new string[] { IconLogs, IconAssistant, IconUpdate },
                    new string[] { Locale.T("nav.logs"), Locale.T("nav.assistant"), Locale.T("nav.update") },
                    new int[] { 4, 8, 7 }, true));
                groups.Children.Add(NavGroup(Locale.T("nav.group.help"),
                    new string[] { IconSupport },
                    new string[] { Locale.T("nav.support") },
                    new int[] { 6 }, true));
                groups.Children.Add(NavGroup(Locale.T("nav.group.system"),
                    new string[] { IconSettings },
                    new string[] { Locale.T("nav.settings") },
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
            groupsH.Children.Add(NavGroup(Locale.T("nav.group.overview"),
                new string[] { IconHome },
                new string[] { Locale.T("nav.home") },
                new int[] { 0 }, false));
            groupsH.Children.Add(NavGroup(Locale.T("nav.group.configure"),
                new string[] { IconFlags, IconPresets, IconCustomization },
                new string[] { Locale.T("nav.flags"), Locale.T("nav.presets"), Locale.T("nav.customization") },
                new int[] { 1, 2, 3 }, false));
            groupsH.Children.Add(NavGroup(Locale.T("nav.group.tools"),
                new string[] { IconLogs, IconAssistant, IconUpdate },
                new string[] { Locale.T("nav.logs"), Locale.T("nav.assistant"), Locale.T("nav.update") },
                new int[] { 4, 8, 7 }, false));
            groupsH.Children.Add(NavGroup(Locale.T("nav.group.help"),
                new string[] { IconSupport },
                new string[] { Locale.T("nav.support") },
                new int[] { 6 }, false));
            groupsH.Children.Add(NavGroup(Locale.T("nav.group.system"),
                new string[] { IconSettings },
                new string[] { Locale.T("nav.settings") },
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

            _statusText = Palette.Label(Locale.T("home.status.checking"), 10.5, Palette.Text, FontWeights.Normal);
            status.Children.Add(_statusText);
            return status;
        }

        private UIElement NavGroup(string title, string[] icons, string[] labels, int[] pages,
            bool vertical)
        {
            StackPanel group = new StackPanel();
            group.Margin = vertical
                ? new Thickness(0, 0, 0, 14)
                : new Thickness(0, 0, 14, 0);

            TextBlock caption = Palette.Label(title, 10, Palette.Muted, FontWeights.SemiBold);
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
            Path glyph = icon == IconUpdate
                ? Palette.LineIcon(icon, 15, Palette.Muted, 1.8)
                : Palette.Icon(icon, 15, Palette.Muted);
            glyph.Margin = new Thickness(0, 0, 7, 0);
            glyph.VerticalAlignment = VerticalAlignment.Center;
            glyph.IsHitTestVisible = false;

            Border bar = new Border();
            bar.Width = 3;
            bar.Height = 15;
            bar.CornerRadius = new CornerRadius(1.5);
            bar.Background = Brushes.Transparent;
            bar.Margin = new Thickness(-1, 0, 7, 0);
            bar.VerticalAlignment = VerticalAlignment.Center;

            TextBlock label = Palette.Label(text, 12.5, Palette.Muted, FontWeights.Normal);
            label.TextWrapping = TextWrapping.NoWrap;
            label.TextTrimming = TextTrimming.None;
            label.VerticalAlignment = VerticalAlignment.Center;

            // The fit box used to be a fixed 64px slot, which shrunk only the
            // long names ("Configurações", "Customização") and left the nav
            // with mixed font sizes. Give each item the width its own label
            // needs (measured at SemiBold, the active weight); the Viewbox is
            // now only a safety net for very narrow windows. The container is
            // still required because a horizontal StackPanel measures with
            // infinite width.
            double textWidth = vertical ? 96 : NavLabelWidth(label);
            Border fitBox = new Border();
            fitBox.Width = textWidth;
            fitBox.Height = 18;
            fitBox.HorizontalAlignment = HorizontalAlignment.Left;
            fitBox.VerticalAlignment = VerticalAlignment.Center;
            fitBox.ClipToBounds = true;

            Viewbox fit = new Viewbox();
            fit.Stretch = Stretch.Uniform;
            fit.StretchDirection = StretchDirection.DownOnly;
            fit.HorizontalAlignment = HorizontalAlignment.Left;
            fit.VerticalAlignment = VerticalAlignment.Center;
            fit.Child = label;
            fitBox.Child = fit;

            StackPanel content = new StackPanel();
            content.Orientation = Orientation.Horizontal;
            content.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(bar);
            content.Children.Add(glyph);
            content.Children.Add(fitBox);

            Button button = new Button();
            button.Content = content;
            button.Height = 38;
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.Cursor = System.Windows.Input.Cursors.Hand;
            button.ToolTip = text;
            button.Template = NavTemplate();
            AutomationProperties.SetName(button, text);
            button.Click += delegate { Show(index); };
            button.MouseEnter += delegate
            {
                if (_page != index) button.Background = Palette.NavHover;
            };
            button.MouseLeave += delegate
            {
                if (_page != index) button.Background = Brushes.Transparent;
            };

            if (vertical)
            {
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.Margin = new Thickness(0, 0, 0, 4);
                button.Padding = new Thickness(10, 0, 10, 0);
            }
            else
            {
                button.Margin = new Thickness(0, 0, 3, 0);
                button.Padding = new Thickness(8, 0, 10, 0);
            }

            _nav[index] = button;
            _glyphs[index] = glyph;
            _navLabels[index] = label;
            _navBars[index] = bar;
            return button;
        }

        // Width a horizontal nav label needs at the active (SemiBold) weight
        // plus a small breathing margin, so switching pages never rescales text.
        private static double NavLabelWidth(TextBlock label)
        {
            try
            {
                Typeface face = new Typeface(Palette.Ui, FontStyles.Normal,
                    FontWeights.SemiBold, FontStretches.Normal);
                FormattedText text = new FormattedText(label.Text ?? string.Empty,
                    CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face,
                    label.FontSize, Brushes.White, 1.0);
                double width = Math.Ceiling(text.WidthIncludingTrailingWhitespace) + 3;
                return Math.Max(16, Math.Min(width, 120));
            }
            catch (Exception)
            {
                return 64;
            }
        }
        private static ControlTemplate NavTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Border.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(FrameworkElement.MarginProperty,
                new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;

            // Hover is handled by the button itself (Nav) so the active page
            // keeps its highlight while the pointer passes over it.

            // Bright 1px rim for keyboard users; same colour as the other
            // focusable controls (buttons, fields, combo boxes, toggles).
            SolidColorBrush ring = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xFF));
            ring.Freeze();
            Trigger focus = new Trigger();
            focus.Property = UIElement.IsKeyboardFocusedProperty;
            focus.Value = true;
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, ring, "shell"));
            template.Triggers.Add(focus);

            return template;
        }

        private static string NowText()
        {
            // Let the culture format weekday and month names so the clock
            // follows the selected interface language too.
            string culture = Locale.Current == Locale.English ? "en-US"
                : (Locale.Current == Locale.Spanish ? "es-ES" : "pt-BR");
            try
            {
                return DateTime.Now.ToString("ddd, dd MMM · HH:mm", new CultureInfo(culture));
            }
            catch (Exception)
            {
                return DateTime.Now.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
            }
        }

        private void RefreshChrome()
        {
            int running = RobloxClient.Running();
            ClientInstall install = RobloxClient.Newest();

            if (install == null)
            {
                _statusText.Text = Locale.T("home.cards.roblox_not_installed");
                _statusText.Foreground = Palette.Bad;
                _statusDot.Background = Palette.Bad;
            }
            else if (running > 0)
            {
                _statusText.Text = Locale.T("home.cards.roblox_running");
                _statusText.Foreground = Palette.Text;
                _statusDot.Background = Palette.ToolbarPrimary;
            }
            else
            {
                _statusText.Text = Locale.T("home.cards.roblox_closed");
                _statusText.Foreground = Palette.Text;
                _statusDot.Background = Palette.Muted;
            }

            if (_presence != null)
            {
                string details = install == null ? Locale.T("home.cards.roblox_not_installed")
                    : running > 0 ? Locale.T("home.cards.roblox_running") : Locale.T("home.cards.roblox_closed");
                int flags = _state.AppliedCount > 0 ? _state.AppliedCount : _state.Loaded.Count;
                _presence.SetState(details, flags + (flags == 1 ? " flag" : " flags"));
            }

            _clock.Text = NowText();

            bool optimize = _state != null && _state.Settings != null && _state.Settings.Optimize;
            if (_perfChip != null)
                _perfChip.Visibility = optimize ? Visibility.Visible : Visibility.Collapsed;
            if (_trayPerfItem != null)
                _trayPerfItem.Visible = optimize;
        }

        // One-click OFF for Modo Desempenho. SetOptimize(false) already
        // restores the Roblox window, Roblox/Windows settings and the process
        // priority, even if a rewrite fails; here we only refresh the UI and
        // confirm with a toast.
        private void DisablePerformanceMode()
        {
            if (_state == null || _state.Settings == null || !_state.Settings.Optimize) return;

            try
            {
                _state.SetOptimize(false);
            }
            catch (Exception ex)
            {
                try { _state.Log("WARN", Locale.L("desempenho: ", "performance: ", "rendimiento: ") + ex.Message); } catch (Exception) { }
            }

            ApplyPerformanceVisuals();
            ShowSimpleToast(Locale.L("MODO DESEMPENHO DESATIVADO", "PERFORMANCE MODE TURNED OFF", "MODO RENDIMIENTO DESACTIVADO"),
                Locale.L("Janela do Roblox, configurações e prioridade restauradas", "Roblox window, settings and priority restored",
                    "Ventana de Roblox, configuración y prioridad restauradas"),
                Locale.L("O Roblox volta ao normal no próximo início; nada mais é reaplicado.",
                    "Roblox goes back to normal on the next launch; nothing else is reapplied.",
                    "Roblox vuelve a la normalidad en el próximo inicio; nada más se vuelve a aplicar."));
        }

        private void ShowSimpleToast(string eyebrow, string headline, string sub)
        {
            if (_toast == null) return;

            _toast.BorderBrush = Palette.Accent;
            _toastEyebrow.Text = eyebrow;
            _toastEyebrow.Foreground = Palette.AccentInk;
            _toastIcon.Background = Palette.GoodDim;
            _toastTick.Text = "✓";
            _toastTick.Foreground = Palette.Good;
            _toastBar.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            _toastBar.ColumnDefinitions[1].Width = new GridLength(0, GridUnitType.Star);
            _toastHeadline.Text = headline;
            _toastSub.Text = sub;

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

        private void ShowLanguageOverlayIfNeeded()
        {
            try
            {
                if (_preview || _closing) return;
                if (_state == null || _state.Settings == null) return;
                if (_state.Settings.LanguageSelected) return;
                if (_languageOverlay != null) return;

                _languageOverlay = new Grid();
                _languageOverlay.Opacity = 0;
                _languageOverlay.Background = new SolidColorBrush(Color.FromArgb(180, 5, 6, 10));
                Grid.SetRowSpan(_languageOverlay, 3);
                Panel.SetZIndex(_languageOverlay, 250);

                FrameworkElement picker = (FrameworkElement)LanguageDialog.BuildPicker(
                    _state.Settings.Language, CompleteLanguageSelection, true);
                picker.RenderTransformOrigin = new Point(0.5, 0.5);
                ScaleTransform scale = new ScaleTransform(0.96, 0.96);
                picker.RenderTransform = scale;
                _languageOverlay.Children.Add(picker);
                _root.Children.Add(_languageOverlay);

                DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220));
                fade.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                _languageOverlay.BeginAnimation(UIElement.OpacityProperty, fade);

                DoubleAnimation sx = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(260));
                sx.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                DoubleAnimation sy = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(260));
                sy.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("idioma overlay: ", "language overlay: ", "overlay de idioma: ") + ex.Message);
            }
        }

        private void CompleteLanguageSelection(string picked)
        {
            try
            {
                string normalized = Locale.Normalize(picked);
                if (normalized.Length == 0) normalized = Locale.Portuguese;

                _state.Settings.Language = normalized;
                _state.Settings.LanguageSelected = true;
                _state.Settings.Save();
                Locale.Set(normalized);
                _state.Log("INFO", string.Format(Locale.T("home.language.changed"), Locale.LanguageName(normalized)));

                HideLanguageOverlay();
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "idioma: " + ex.Message);
            }
        }

        private void HideLanguageOverlay()
        {
            Grid overlay = _languageOverlay;
            _languageOverlay = null;
            if (overlay == null) return;

            DoubleAnimation fade = new DoubleAnimation(overlay.Opacity, 0, TimeSpan.FromMilliseconds(180));
            fade.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn };
            fade.Completed += delegate
            {
                try { if (_root != null) _root.Children.Remove(overlay); } catch (Exception) { }
            };
            overlay.BeginAnimation(UIElement.OpacityProperty, fade);
        }
        private void ApplyLanguage()
        {
            try
            {
                if (_closing) return;
                // Every page builds its texts in the active language, so a
                // language switch rebuilds the pages together with the shell.
                RebuildPages();
                BuildShell();
                Show(_page);
                RefreshChrome();
                RefreshTrayLanguage();
                RefreshCaptionTexts();
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("idioma: ", "language: ", "idioma: ") + ex.Message);
            }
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
            _toastEyebrow = Palette.Label(
                Locale.L("APLICAÇÃO CONCLUÍDA", "APPLICATION COMPLETE", "APLICACIÓN COMPLETADA"),
                10, Palette.AccentInk, FontWeights.SemiBold);
            words.Children.Add(_toastEyebrow);

            _toastHeadline = Palette.Label(
                Locale.L("0 flags injetadas na memória", "0 flags injected into memory", "0 flags inyectadas en la memoria"),
                16, Palette.Text, FontWeights.SemiBold);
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
            close.ToolTip = Locale.L("fechar", "close", "cerrar");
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
            // Nobody sees a toast while BRStrap is hidden behind Roblox; the
            // application is already recorded in the log and on the dashboard,
            // and skipping avoids feeding an invisible animation/timer.
            if (Palette.LoopsPaused || _closing) return;

            bool full = report.Failed == 0 && report.Missing == 0 &&
                        report.Applied >= report.Total - report.Skipped;

            // Outline and progress bar follow the primary button colour. The
            // icon keeps the semantic green check or partial warning.
            _toast.BorderBrush = Palette.Accent;
            _toastEyebrow.Text = full
                ? Locale.L("APLICAÇÃO CONCLUÍDA", "APPLICATION COMPLETE", "APLICACIÓN COMPLETADA")
                : Locale.L("APLICAÇÃO PARCIAL", "PARTIAL APPLICATION", "APLICACIÓN PARCIAL");
            _toastEyebrow.Foreground = Palette.AccentInk;
            _toastIcon.Background = full ? Palette.GoodDim : Palette.AccentDim;
            _toastTick.Text = full ? "✓" : "!";
            _toastTick.Foreground = full ? Palette.Good : (Brush)Palette.AccentInk;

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
                ? string.Format(Locale.L("{0} flags aplicadas na memória", "{0} flags applied in memory",
                    "{0} flags aplicadas en la memoria"), report.Applied.ToString(CultureInfo.InvariantCulture))
                : string.Format(Locale.L("{0} de {1} flags aplicadas na memória", "{0} of {1} flags applied in memory",
                    "{0} de {1} flags aplicadas en la memoria"),
                    report.Applied.ToString(CultureInfo.InvariantCulture),
                    report.Total.ToString(CultureInfo.InvariantCulture));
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
                ? Locale.L("1 cliente", "1 client", "1 cliente")
                : string.Format(Locale.L("{0} clientes", "{0} clients", "{0} clientes"),
                    report.Clients.ToString(CultureInfo.InvariantCulture));
            string pids = PidLine(report);
            string where = clients + (pids.Length > 0 ? " · " + pids : string.Empty);

            if (full)
            {
                string tail = report.Skipped > 0
                    ? string.Format(
                        report.Skipped == 1
                            ? Locale.L("{0} string foi para o arquivo", "{0} string went to the file",
                                "{0} cadena fue al archivo")
                            : Locale.L("{0} strings foram para o arquivo", "{0} strings went to the file",
                                "{0} cadenas fueron al archivo"),
                        report.Skipped.ToString(CultureInfo.InvariantCulture))
                    : Locale.L("o Roblox já está tunado", "Roblox is already tuned", "Roblox ya está optimizado");
                return where + " · " + tail;
            }

            string detail = string.Empty;
            if (report.Failed > 0)
                detail = report.Failed == 1
                    ? Locale.L("1 falhou", "1 failed", "1 falló")
                    : string.Format(Locale.L("{0} falharam", "{0} failed", "{0} fallaron"),
                        report.Failed.ToString(CultureInfo.InvariantCulture));
            if (report.Missing > 0)
            {
                if (detail.Length > 0) detail += " · ";
                detail += report.Missing == 1
                    ? Locale.L("1 ausente", "1 missing", "1 ausente")
                    : string.Format(Locale.L("{0} ausentes", "{0} missing", "{0} ausentes"),
                        report.Missing.ToString(CultureInfo.InvariantCulture));
            }
            if (report.Skipped > 0)
            {
                if (detail.Length > 0) detail += " · ";
                detail += report.Skipped == 1
                    ? Locale.L("1 ignorada", "1 skipped", "1 ignorada")
                    : string.Format(Locale.L("{0} ignoradas", "{0} skipped", "{0} ignoradas"),
                        report.Skipped.ToString(CultureInfo.InvariantCulture));
            }
            if (detail.Length == 0)
                detail = Locale.L("confira o console", "check the console", "revisa la consola");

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
                    _tray.BalloonTipTitle = Locale.L("BRstrap ainda está aberto", "BRstrap is still running", "BRstrap sigue abierto");
                    _tray.BalloonTipText = Locale.L(
                        "O BRstrap continua em segundo plano. Clique no ícone para abrir, ou use o menu do ícone para fechar.",
                        "BRstrap keeps running in the background. Click the icon to open it, or use the icon menu to close it.",
                        "BRstrap sigue en segundo plano. Haz clic en el icono para abrirlo o usa el menú del icono para cerrarlo.");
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
            Brush accentDim = Palette.BrandTile;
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
            title.Text = Locale.L("Ainda rodando em segundo plano", "Still running in the background", "Sigue ejecutándose en segundo plano");
            title.FontFamily = Palette.Ui;
            title.FontSize = 17;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = text;
            title.Margin = new Thickness(0, 3, 0, 0);
            title.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(title);

            TextBlock body = new TextBlock();
            body.Text = Locale.L(
                "O BRstrap continua ativo na bandeja.\nClique aqui para abrir ou use o menu do ícone para fechar.",
                "BRstrap stays active in the tray.\nClick here to open it or use the icon menu to close it.",
                "BRstrap sigue activo en la bandeja.\nHaz clic aquí para abrirlo o usa el menú del icono para cerrarlo.");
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

        public void ShowFromTray()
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

            _trayOpenItem = new System.Windows.Forms.ToolStripMenuItem(
                Locale.L("Abrir BRstrap", "Open BRstrap", "Abrir BRstrap"));
            _trayOpenItem.Font = new System.Drawing.Font(_trayOpenItem.Font, System.Drawing.FontStyle.Bold);
            _trayOpenItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); };
            _trayMenu.Items.Add(_trayOpenItem);

            _trayPerfItem = new System.Windows.Forms.ToolStripMenuItem(
                Locale.L("Desativar Modo Desempenho", "Turn off Performance Mode", "Desactivar Modo Rendimiento"));
            _trayPerfItem.Visible = _state != null && _state.Settings != null && _state.Settings.Optimize;
            _trayPerfItem.Click += delegate { Dispatcher.BeginInvoke(new Action(DisablePerformanceMode)); };
            _trayMenu.Items.Add(_trayPerfItem);

            _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            _trayCloseItem = new System.Windows.Forms.ToolStripMenuItem(
                Locale.L("Fechar BRstrap", "Close BRstrap", "Cerrar BRstrap"));
            _trayCloseItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ExitFromTray)); };
            _trayMenu.Items.Add(_trayCloseItem);

            _tray = new System.Windows.Forms.NotifyIcon();
            _tray.Icon = AppIcon.TrayIcon();
            _tray.Text = "BRstrap " + AppIcon.Version;
            _tray.Visible = true;
            _tray.ContextMenuStrip = _trayMenu;
            _tray.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); };
            _tray.BalloonTipClicked += delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); };
        }

        // Tray items live outside the WPF visual tree, so they are not rebuilt
        // with the pages; refresh their captions when the language changes.
        private void RefreshTrayLanguage()
        {
            if (_trayOpenItem != null)
                _trayOpenItem.Text = Locale.L("Abrir BRstrap", "Open BRstrap", "Abrir BRstrap");
            if (_trayPerfItem != null)
                _trayPerfItem.Text = Locale.L("Desativar Modo Desempenho", "Turn off Performance Mode", "Desactivar Modo Rendimiento");
            if (_trayCloseItem != null)
                _trayCloseItem.Text = Locale.L("Fechar BRstrap", "Close BRstrap", "Cerrar BRstrap");
            if (_backgroundNotice != null)
            {
                try { _backgroundNotice.Close(); } catch (Exception) { }
                _backgroundNotice = null;
            }
        }

        private void DisposeTray()
        {
            System.Windows.Forms.NotifyIcon tray = _tray;
            System.Windows.Forms.ContextMenuStrip menu = _trayMenu;
            Window notice = _backgroundNotice;
            _tray = null;
            _trayMenu = null;
            _trayOpenItem = null;
            _trayPerfItem = null;
            _trayCloseItem = null;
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

            if (Palette.PerformanceMode || !IsAppForeground())
            {
                Palette.CancelEntrance(active);
                return;
            }

            // Lay the incoming page out while it is still transparent and only
            // then start the entrance clock. Starting the fade before WPF has
            // built/measured a page visited for the first time let the first
            // frame wait for layout and jump straight to a later fade progress.
            Palette.PrepareEntrance(active, 10);
            _host.UpdateLayout();
            Palette.BeginEntrance(active, 10, 210);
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
                if (_navBars != null && _navBars[i] != null)
                    _navBars[i].Background = active ? Palette.Accent : Brushes.Transparent;
                AutomationProperties.SetItemStatus(_nav[i], active
                    ? Locale.L("página atual", "current page", "página actual")
                    : string.Empty);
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

        // Test hook for --shotexpand: opens one BR preset's flag preview.
        // "BR adicionais" opens the extras tab; "extra:<key>" expands one
        // option there.
        public void ExpandPresetsBuiltIn(string name)
        {
            if (string.Equals(name, "BR adicionais", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "BR extras", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "BR adicionales", StringComparison.OrdinalIgnoreCase))
            {
                _presets.ShowExtrasTab();
                return;
            }
            if (name != null && name.StartsWith("extra:", StringComparison.OrdinalIgnoreCase))
            {
                _presets.ExpandExtra(name.Substring(6));
                return;
            }
            _presets.ExpandBuiltIn(name);
        }

        // Test hook: preview the dashboard update banner without touching GitHub.
        internal void ShowUpdateNoticePreview(string version)
        {
            _dashboard.ShowUpdateNotice(version);
        }
    }
}
