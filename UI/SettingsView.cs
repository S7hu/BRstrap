// Settings page: Roblox version chooser, paths, backups, catalog info.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class SettingsView : Grid
    {
        private readonly AppState _state;
        private readonly Action _presenceChanged;
        private readonly Action _visualChanged;
        private readonly Action _profileVisualChanged;
        private readonly Action _profileChanged;
        private ToggleSwitch _presetOnlyToggle;
        private ToggleSwitch _discordToggle;
        private ToggleSwitch _performanceToggle;
        private ToggleSwitch _robloxLowResToggle;
        private ToggleAccent _presetOnlyAccent;
        private ToggleAccent _performanceAccent;
        private ToggleAccent _lowResAccent;
        private ToggleAccent _discordAccent;
        private ComboBox _lowResResolutionCombo;
        private bool _updatingLowResCombo;
        private bool _syncingToggles;

        // "Meu perfil Roblox" card (lookup runs in the background).
        private TextBox _profileInput;
        private Button _profileSaveButton;
        private Button _profileOpenButton;
        private Button _profileRefreshButton;
        private Border _profileAvatar;
        private Image _profileImage;
        private TextBlock _profileInitial;
        private TextBlock _profileName;
        private TextBlock _profileUser;
        private TextBlock _profileSub;
        private TextBlock _profileStatus;
        private Border _profileVerified;
        private string _profileQuery = string.Empty;
        private int _profileVersion;
        private bool _profileBusy;
        private bool _profileSyncingInput;

        // Resolution choices for the Roblox-only low-res window. "auto" keeps
        // the adaptive half-monitor size (at most 1280 px wide); fixed sizes
        // are even WIDTHxHEIGHT and are stretched to fill the monitor.
        private static readonly string[] LowResResolutionKeys = new string[]
        {
            "auto", "800x450", "960x540", "1024x576", "1152x648",
            "1280x720", "1366x768", "1600x900", "1920x1080"
        };

        private static string LowResResolutionLabel(string key)
        {
            int w, h;
            if (PerformanceDisplay.TryParseResolution(key, out w, out h))
                return w.ToString(CultureInfo.InvariantCulture) + " × " +
                    h.ToString(CultureInfo.InvariantCulture);
            return Locale.L("Automática (metade da tela, até 1280 px)",
                "Automatic (half the screen, up to 1280 px)",
                "Automática (mitad de la pantalla, hasta 1280 px)");
        }

        private static int LowResResolutionIndex(string key)
        {
            string normalized = PerformanceDisplay.NormalizeResolution(key);
            for (int i = 0; i < LowResResolutionKeys.Length; i++)
                if (LowResResolutionKeys[i] == normalized) return i;
            return 0;
        }
        private readonly StackPanel _paths;
        private readonly TextBlock _installedValue;
        private readonly TextBlock _installedSub;
        private readonly TextBlock _offsetsValue;
        private readonly TextBlock _offsetsSub;
        private readonly TextBlock _versionHint;
        private readonly StackPanel _versions;
        private readonly Border _compatChip;
        private readonly TextBlock _compatText;
        private readonly Border _compatDot;
        private readonly ComboBox _versionCombo;
        private readonly TextBox _versionInput;
        private readonly TextBlock _versionPreview;
        private readonly TextBlock _versionStatus;
        private readonly ProgressBar _versionProgress;
        private readonly Button _installButton;
        private readonly Button _refreshButton;
        private readonly List<RobloxVersion> _choices = new List<RobloxVersion>();
        private Button _fixButton;
        private Border _installedRail;
        private Border _offsetsRail;

        private const string IconSliders =
            "M4 6 H20 V8 H4 Z M4 16 H20 V18 H4 Z M9 4 V10 H11 V4 Z M14 14 V20 H16 V14 Z";
        private const string IconBolt = "M13 2 L4 14 H11 L10 22 L20 9 H13 Z";
        private const string IconChat = "M4 5 H20 V16 H12 L7 20 V16 H4 Z";
        private const string IconFolder = "M3 6 H9 L11 9 H21 V19 H3 Z";
        private const string IconFix = "M8 7 H16 V19 H8 Z M7 5 H17 V7 H7 Z M10 3 H14 V5 H10 Z";
        private const string IconRefresh =
            "M17.65 6.35C16.2 4.9 14.21 4 12 4c-4.42 0-7.99 3.58-7.99 8s3.57 8 7.99 8c3.73 0 " +
            "6.84-2.55 7.73-6h-2.08c-.82 2.33-3.04 4-5.65 4-3.31 0-6-2.69-6-6s2.69-6 6-6c1.66 " +
            "0 3.14.69 4.22 1.78L13 11h7V4l-2.35 2.35z";
        private const string IconArchive =
            "M4 5 H20 V9 H4 Z M5 9 H19 V20 H5 Z M9 13 H15 V15 H9 Z";
        private const string IconBook = "M4 5 H11 V20 H4 Z M13 5 H20 V20 H13 Z";
        private const string IconSave = "M5 4 H16 L20 8 V20 H4 V4 Z M8 4 V9 H15 V4 M9 14 H15 V20 H9 Z";
        private const string IconPerson =
            "M12 3 A4 4 0 1 1 11.99 3 Z M4 21 C4 16 8 14 12 14 C16 14 20 16 20 21 Z";

        private bool _fetchingVersions;
        private bool _installingVersion;
        private bool _updatingCombo;
        private bool _updatingInput;
        private bool _versionInputDirty;
        private bool _closed;
        private bool _closedHooked;
        private WebClient _installerClient;
        private string _installerPath;
        private int _installerAttempt;
        private string _pendingGuid;
        private string _pendingVersion;
        private DateTime _installStartedAt = DateTime.MinValue;
        private DateTime _lastFetchAttempt = DateTime.MinValue;
        private bool _pendingRobloxUpdateFocus;
        private bool _robloxUpdateNotice;
        private bool _pendingRobloxUpdateAutoInstall;

        public SettingsView(AppState state, Action presenceChanged, Action visualChanged, Action profileVisualChanged,
            Action profileChanged)
        {
            _state = state;
            _presenceChanged = presenceChanged;
            _visualChanged = visualChanged;
            _profileVisualChanged = profileVisualChanged;
            _profileChanged = profileChanged;

            _versionCombo = Palette.MakeCombo();
            _versionCombo.SelectionChanged += delegate
            {
                if (_updatingCombo) return;
                _pendingRobloxUpdateFocus = false;
                _robloxUpdateNotice = false;
                _pendingRobloxUpdateAutoInstall = false;
                _versionInputDirty = false;
                SyncInputToSelection();
                UpdateInstallButton();
            };

            _versionInput = Palette.MakeField(Locale.L(
                "Ou digite version-<hash> ou a versão, ex.: 0.748.0.7481526",
                "Or type version-<hash> or the version, e.g.: 0.748.0.7481526",
                "O escribe version-<hash> o la versión, ej.: 0.748.0.7481526"));
            _versionInput.FontFamily = Palette.Mono;
            _versionInput.FontSize = 11.5;
            _versionInput.TextChanged += delegate
            {
                if (_updatingInput) return;
                _pendingRobloxUpdateFocus = false;
                _robloxUpdateNotice = false;
                _pendingRobloxUpdateAutoInstall = false;
                _versionInputDirty = _versionInput.Text.Length > 0;
                UpdateInstallButton();
            };

            _versionPreview = Palette.Label(string.Empty, 9.5, Palette.Muted, FontWeights.Normal);
            _versionPreview.TextWrapping = TextWrapping.Wrap;

            _versionStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.Normal);
            _versionStatus.TextWrapping = TextWrapping.Wrap;

            _versionProgress = MakeProgressBar();

            _installButton = Palette.MakeButton(
                Locale.L("Instalar versão", "Install version", "Instalar versión"), true);
            _installButton.Padding = new Thickness(15, 7, 15, 7);
            _installButton.MinWidth = 140;
            _installButton.Margin = new Thickness(0);
            _installButton.Click += delegate { InstallOrUseSelected(); };

            _refreshButton = Palette.MakeIconButton(IconRefresh, Locale.L(
                "Atualizar", "Refresh", "Actualizar"), false);
            _refreshButton.Padding = new Thickness(11, 7, 13, 7);
            _refreshButton.Click += delegate
            {
                _pendingRobloxUpdateFocus = false;
                _robloxUpdateNotice = false;
                _pendingRobloxUpdateAutoInstall = false;
                Refresh();
                LoadVersions(true);
                _state.Log("INFO", Locale.L("versões: consulta atualizada",
                    "versions: refreshed list", "versiones: consulta actualizada"));
            };

            // Unloaded also fires when the shell swaps layouts (horizontal <->
            // vertical), so the "closed" state must follow the window, not
            // this page: otherwise a running install is cancelled and stuck.
            Loaded += delegate
            {
                Window owner = Window.GetWindow(this);
                if (owner == null || _closedHooked) return;
                _closedHooked = true;
                owner.Closed += delegate
                {
                    _closed = true;
                    try
                    {
                        if (_installerClient != null) _installerClient.CancelAsync();
                    }
                    catch (Exception)
                    {
                    }
                };
            };

            _installedValue = Palette.MonoLabel(string.Empty, 12, Palette.Text);
            _installedSub = Palette.Label(string.Empty, 9.5, Palette.Muted, FontWeights.Normal);
            _offsetsValue = Palette.MonoLabel(string.Empty, 12, Palette.Text);
            _offsetsSub = Palette.Label(string.Empty, 9.5, Palette.Muted, FontWeights.Normal);
            _versionHint = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _versions = new StackPanel();
            _versions.Margin = new Thickness(0, 2, 0, 0);
            _compatChip = new Border();
            _compatText = Palette.Label(string.Empty, 9.5, Palette.Good, FontWeights.SemiBold);
            _compatDot = Palette.Dot(Palette.Good, 6);

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Children.Add(BuildHeader());

            StackPanel stack = new StackPanel();
            _paths = new StackPanel();
            stack.Children.Add(VersionCard());
            stack.Children.Add(RobloxProfileCard());
            stack.Children.Add(PerformanceCard());
            stack.Children.Add(ApplyCard());
            stack.Children.Add(DiscordCard());
            stack.Children.Add(Section(IconFolder,
                Locale.L("ONDE GRAVA", "WHERE IT WRITES", "DÓNDE ESCRIBE"),
                Locale.L("merge em cada ClientAppSettings; o arquivo antigo vai para o backup",
                    "merged into each ClientAppSettings; the old file goes to backup",
                    "se combina en cada ClientAppSettings; el archivo anterior va al backup"), _paths));

            stack.Children.Add(BackupCard());
            stack.Children.Add(ProfileCard());
            stack.Children.Add(CatalogCard());
            stack.Children.Add(AboutCard());

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = stack;
            Grid.SetRow(scroll, 1);
            Children.Add(scroll);

            Refresh();
        }

        public void ApplyLanguage()
        {
            // Home screen owns the language selector; this keeps the shell call safe.
        }

        // "Meu perfil Roblox" shortcut from the home chip when nothing is saved.
        public void FocusRobloxProfile()
        {
            if (_profileInput == null) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_profileInput == null) return;
                _profileInput.BringIntoView();
                _profileInput.Focus();
                _profileInput.SelectAll();
            }), DispatcherPriority.Loaded);
        }

        public void Refresh()
        {
            _syncingToggles = true;
            try
            {
                if (_presetOnlyToggle != null) _presetOnlyToggle.IsOn = _state.Settings.PresetOnly;
                if (_performanceToggle != null) _performanceToggle.IsOn = _state.Settings.Optimize;
                if (_robloxLowResToggle != null) _robloxLowResToggle.IsOn = _state.Settings.RobloxLowRes;
                if (_lowResResolutionCombo != null)
                {
                    _updatingLowResCombo = true;
                    _lowResResolutionCombo.SelectedIndex = LowResResolutionIndex(_state.Settings.RobloxLowResResolution);
                    _lowResResolutionCombo.IsEnabled = _state.Settings.Optimize && _state.Settings.RobloxLowRes;
                    _updatingLowResCombo = false;
                }
                if (_discordToggle != null) _discordToggle.IsOn = _state.Settings.DiscordPresence;
            }
            finally { _syncingToggles = false; }

            if (_presetOnlyAccent != null) _presetOnlyAccent.Paint(_state.Settings.PresetOnly);
            if (_performanceAccent != null) _performanceAccent.Paint(_state.Settings.Optimize);
            if (_lowResAccent != null) _lowResAccent.Paint(_state.Settings.RobloxLowRes);
            if (_discordAccent != null) _discordAccent.Paint(_state.Settings.DiscordPresence);

            UpdateVersionSection();
            LoadVersions(false);
            RefreshChoiceLabels();
            UpdateInstallButton();
            SyncProfileCard();

            _paths.Children.Clear();

            List<ClientTarget> targets = ClientSettings.Discover();
            for (int i = 0; i < targets.Count; i++)
                _paths.Children.Add(PathRow(targets[i].Label, targets[i].Path));

            if (targets.Count == 0)
                _paths.Children.Add(Palette.Label(Locale.L(
                    "nenhum ClientSettings encontrado",
                    "no ClientSettings found",
                    "ningún ClientSettings encontrado"),
                    11, Palette.Bad, FontWeights.Normal));
        }

        private UIElement BuildHeader()
        {
            return Palette.Hero(Locale.L("Configurações", "Settings", "Configuración"),
                Locale.L("versões do Roblox, aplicação, caminhos, backups e catálogo",
                    "Roblox versions, applying, paths, backups and catalog",
                    "versiones de Roblox, aplicación, rutas, backups y catálogo"),
                IconSliders,
                Palette.Pill(Locale.L("salvo automaticamente", "saved automatically", "guardado automáticamente"),
                    Palette.Accent, false),
                5);
        }

        // ---------- Roblox / offsets versions ----------

        private UIElement VersionCard()
        {
            StackPanel content = new StackPanel();

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            actions.VerticalAlignment = VerticalAlignment.Center;

            _compatChip.CornerRadius = new CornerRadius(20);
            _compatChip.BorderThickness = new Thickness(1);
            _compatChip.Padding = new Thickness(10, 4, 10, 4);
            _compatChip.Margin = new Thickness(0, 0, 8, 0);
            _compatChip.VerticalAlignment = VerticalAlignment.Center;

            StackPanel chipBody = new StackPanel();
            chipBody.Orientation = Orientation.Horizontal;
            _compatDot.Margin = new Thickness(0, 0, 6, 0);
            chipBody.Children.Add(_compatDot);
            chipBody.Children.Add(_compatText);
            _compatChip.Child = chipBody;
            actions.Children.Add(_compatChip);

            actions.Children.Add(_refreshButton);

            content.Children.Add(CardHead(IconBolt,
                Locale.L("VERSÃO DO ROBLOX & COMPATIBILIDADE",
                    "ROBLOX VERSION & COMPATIBILITY",
                    "VERSIÓN DE ROBLOX & COMPATIBILIDAD"),
                null, actions, true));

            Grid boxes = new Grid();
            boxes.Margin = new Thickness(0, 12, 0, 0);
            boxes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            boxes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border installed = VersionBox(Locale.L(
                "VERSÃO INSTALADA NO PC", "VERSION INSTALLED ON PC", "VERSIÓN INSTALADA EN PC"),
                _installedValue, _installedSub, out _installedRail);
            installed.Margin = new Thickness(0, 0, 5, 0);
            boxes.Children.Add(installed);

            Border offsets = VersionBox(Locale.L(
                "VERSÃO DOS OFFSETS ATIVOS", "ACTIVE OFFSETS VERSION", "VERSIÓN DE OFFSETS ACTIVOS"),
                _offsetsValue, _offsetsSub, out _offsetsRail);
            offsets.Margin = new Thickness(5, 0, 0, 0);
            Grid.SetColumn(offsets, 1);
            boxes.Children.Add(offsets);
            content.Children.Add(boxes);

            _versionHint.Margin = new Thickness(0, 10, 0, 0);
            _versionHint.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(_versionHint);

            TextBlock chooserLabel = Palette.Label(Locale.L(
                "ESCOLHER VERSÃO DO ROBLOX", "CHOOSE ROBLOX VERSION", "ELEGIR VERSIÓN DE ROBLOX"), 8.5,
                Palette.Muted, FontWeights.SemiBold);
            chooserLabel.Margin = new Thickness(0, 14, 0, 6);
            content.Children.Add(chooserLabel);

            content.Children.Add(_versionCombo);

            _versionInput.Margin = new Thickness(0, 8, 0, 0);
            content.Children.Add(_versionInput);

            TextBlock chooserHint = Palette.Label(Locale.L(
                "As 4 versões mais recentes da CDN. Selecione para instalar ou usar uma " +
                "versão já instalada.",
                "The 4 most recent CDN versions. Select one to install or use an " +
                "already installed version.",
                "Las 4 versiones más recientes de la CDN. Selecciona una para instalar o usar " +
                "una versión ya instalada."), 9.5, Palette.Muted, FontWeights.Normal);
            chooserHint.Margin = new Thickness(0, 7, 0, 0);
            chooserHint.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(chooserHint);

            _versionPreview.Margin = new Thickness(0, 4, 0, 0);
            content.Children.Add(_versionPreview);

            StackPanel chooserActions = new StackPanel();
            chooserActions.Orientation = Orientation.Horizontal;
            chooserActions.Margin = new Thickness(0, 10, 0, 0);
            chooserActions.Children.Add(_installButton);
            content.Children.Add(chooserActions);

            _versionStatus.Margin = new Thickness(0, 8, 0, 0);
            content.Children.Add(_versionStatus);
            content.Children.Add(_versionProgress);

            TextBlock versionsLabel = Palette.Label(Locale.L(
                "VERSÕES INSTALADAS", "INSTALLED VERSIONS", "VERSIONES INSTALADAS"), 8.5, Palette.Muted,
                FontWeights.SemiBold);
            versionsLabel.Margin = new Thickness(0, 12, 0, 5);
            content.Children.Add(versionsLabel);
            content.Children.Add(_versions);

            StackPanel footer = new StackPanel();
            footer.Orientation = Orientation.Horizontal;
            footer.Margin = new Thickness(0, 12, 0, 0);

            Button openVersions = Palette.MakeIconButton(IconFolder, Locale.L(
                "Abrir pasta de versões", "Open versions folder", "Abrir carpeta de versiones"), false);
            openVersions.Padding = new Thickness(12, 7, 13, 7);
            openVersions.Margin = new Thickness(0, 0, 8, 0);
            openVersions.Click += delegate
            {
                Open(Path.Combine(ClientSettings.RobloxRoot, "Versions"));
            };
            footer.Children.Add(openVersions);

            _fixButton = Palette.MakeIconButton(IconFix, Locale.L(
                "Corrigir offsets", "Fix offsets", "Corregir offsets"), false);
            _fixButton.Padding = new Thickness(12, 7, 13, 7);
            _fixButton.Margin = new Thickness(0);
            _fixButton.Click += delegate { FixOffsets(); };
            footer.Children.Add(_fixButton);
            content.Children.Add(footer);

            return SettingsCard(content);
        }

        private static Border VersionBox(string label, TextBlock value, TextBlock sub,
            out Border rail)
        {
            StackPanel body = new StackPanel();
            body.Margin = new Thickness(15, 10, 12, 11);

            TextBlock cap = Palette.Label(label, 8.5, Palette.Muted, FontWeights.SemiBold);
            body.Children.Add(cap);

            value.Margin = new Thickness(0, 6, 0, 0);
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(value);

            if (!(sub.Parent is Panel))
            {
                body.Children.Add(sub);
                sub.TextWrapping = TextWrapping.Wrap;
            }
            sub.Margin = new Thickness(0, 4, 0, 0);

            rail = new Border();
            rail.Width = 3;
            rail.Background = Palette.Line;
            rail.HorizontalAlignment = HorizontalAlignment.Left;
            rail.CornerRadius = new CornerRadius(9, 0, 0, 9);

            Grid inner = new Grid();
            inner.Children.Add(rail);
            inner.Children.Add(body);

            Border box = new Border();
            box.Background = Palette.PanelAlt;
            box.BorderBrush = Palette.Line;
            box.BorderThickness = new Thickness(1);
            box.CornerRadius = new CornerRadius(10);
            box.Child = inner;
            return box;
        }

        private void UpdateVersionSection()
        {
            List<ClientInstall> installs = RobloxClient.Installs();
            ClientInstall active = RobloxClient.Newest();
            ClientInstall newestInstalled = RobloxClient.NewestInstalled();

            string preferred = _state.Settings.PreferredVersion ?? string.Empty;
            bool preferredActive = active != null && preferred.Length > 0 &&
                SameVersion(active.Name, preferred);
            bool preferredMissing = active != null && preferred.Length > 0 && !preferredActive;

            string offsetsPath = Path.Combine(ClientSettings.AppDir, "offsets.json");
            bool cacheExists = File.Exists(offsetsPath);

            int cached;
            string offsetsVersion = ReadOffsetsVersion(out cached);
            string installedVersion = active == null ? string.Empty : "version-" + active.Version;

            _installedValue.Text = installedVersion.Length > 0
                ? installedVersion
                : Locale.L("não encontrada", "not found", "no encontrada");
            _installedValue.Foreground = active == null ? Palette.Bad : Palette.Text;
            _installedRail.Background = active == null ? Palette.Bad : Palette.Accent;

            if (active == null)
            {
                _installedSub.Text = Locale.L(
                    "nenhuma pasta version-* com RobloxPlayerBeta.exe",
                    "no version-* folder with RobloxPlayerBeta.exe",
                    "ninguna carpeta version-* con RobloxPlayerBeta.exe");
            }
            else
            {
                string source = preferredActive
                    ? Locale.L("selecionada para o BRstrap", "selected for BRstrap", "seleccionada para BRstrap")
                    : (preferredMissing
                        ? Locale.L("preferida não instalada; usando a mais recente",
                            "preferred not installed; using the newest",
                            "preferida no instalada; usando la más reciente")
                        : Locale.L("build mais recente", "newest build", "build más reciente"));
                _installedSub.Text = source + " · " + installs.Count +
                    (installs.Count == 1
                        ? Locale.L(" versão instalada", " installed version", " versión instalada")
                        : Locale.L(" versões instaladas", " installed versions", " versiones instaladas"));
            }

            _offsetsValue.Text = offsetsVersion.Length > 0
                ? offsetsVersion
                : (cacheExists
                    ? Locale.L("cache ilegível", "unreadable cache", "caché ilegible")
                    : Locale.L("sem cache", "no cache", "sin caché"));
            _offsetsValue.Foreground = offsetsVersion.Length > 0 ? Palette.Text : Palette.Muted;
            _offsetsRail.Background = offsetsVersion.Length > 0 &&
                active != null && SameVersion(installedVersion, offsetsVersion)
                ? Palette.Good
                : Palette.Amber;
            _offsetsSub.Text = offsetsVersion.Length > 0
                ? cached + Locale.L(" RVAs em cache", " RVAs cached", " RVAs en caché")
                : (cacheExists
                    ? Locale.L("o arquivo existe, mas não tem uma versão legível",
                        "the file exists, but it has no readable version",
                        "el archivo existe, pero no tiene una versión legible")
                    : Locale.L("o cache é criado na primeira injeção",
                        "the cache is created on the first injection",
                        "la caché se crea en la primera inyección"));

            if (active == null)
            {
                SetCompat(Locale.L("ROBLOX NÃO INSTALADO", "ROBLOX NOT INSTALLED", "ROBLOX NO INSTALADO"),
                    Palette.Bad);
                _versionHint.Text = Locale.L(
                    "Instale o Roblox para o BRstrap localizar o build do cliente.",
                    "Install Roblox so BRstrap can locate the client build.",
                    "Instala Roblox para que BRstrap localice el build del cliente.");
                _versionHint.Foreground = Palette.Bad;
            }
            else if (!cacheExists)
            {
                SetCompat(Locale.L("SEM CACHE DE OFFSETS", "NO OFFSETS CACHE", "SIN CACHÉ DE OFFSETS"),
                    Palette.Amber);
                _versionHint.Text = Locale.L(
                    "A primeira injeção cria o cache de offsets a partir do build instalado.",
                    "The first injection creates the offsets cache from the installed build.",
                    "La primera inyección crea la caché de offsets a partir del build instalado.");
                _versionHint.Foreground = Palette.Muted;
            }
            else if (offsetsVersion.Length == 0)
            {
                SetCompat(Locale.L("CACHE ILEGÍVEL", "UNREADABLE CACHE", "CACHÉ ILEGIBLE"), Palette.Amber);
                _versionHint.Text = Locale.L(
                    "O arquivo de offsets não tem uma versão legível. " +
                    "Use Corrigir offsets para apagá-lo; a próxima injeção recria o cache.",
                    "The offsets file has no readable version. " +
                    "Use Fix offsets to delete it; the next injection recreates the cache.",
                    "El archivo de offsets no tiene una versión legible. " +
                    "Usa Corregir offsets para borrarlo; la próxima inyección recrea la caché.");
                _versionHint.Foreground = Palette.Amber;
            }
            else if (SameVersion(installedVersion, offsetsVersion))
            {
                SetCompat(Locale.L("COMPATÍVEL", "COMPATIBLE", "COMPATIBLE"), Palette.Good);
                _versionHint.Text = Locale.L(
                    "Os offsets ativos foram gerados para o build instalado no PC.",
                    "The active offsets were generated for the build installed on the PC.",
                    "Los offsets activos se generaron para el build instalado en el PC.");
                _versionHint.Foreground = Palette.Muted;
            }
            else
            {
                SetCompat(Locale.L("OFFSETS DESATUALIZADOS", "OUTDATED OFFSETS", "OFFSETS DESACTUALIZADOS"),
                    Palette.Amber);
                _versionHint.Text = Locale.L(
                    "O cache ativo é de outro build. Use Corrigir offsets para apagá-lo; " +
                    "a próxima injeção recria o cache a partir da versão instalada.",
                    "The active cache is from another build. Use Fix offsets to delete it; " +
                    "the next injection recreates the cache from the installed version.",
                    "La caché activa es de otro build. Usa Corregir offsets para borrarlo; " +
                    "la próxima inyección recrea la caché a partir de la versión instalada.");
                _versionHint.Foreground = Palette.Amber;
            }

            if (preferredMissing)
            {
                _versionHint.Text = Locale.L("A versão ", "Version ", "La versión ") + preferred +
                    Locale.L(" não está mais instalada. ", " is no longer installed. ", " ya no está instalada. ") +
                    _versionHint.Text;
                _versionHint.Foreground = Palette.Amber;
            }

            if (_fixButton != null) _fixButton.IsEnabled = cacheExists;

            _versions.Children.Clear();
            if (installs.Count == 0)
            {
                _versions.Children.Add(Palette.Label(Locale.L(
                    "nenhuma versão do Roblox encontrada",
                    "no Roblox version found",
                    "ninguna versión de Roblox encontrada"),
                    10.5, Palette.Bad, FontWeights.Normal));
                return;
            }

            for (int i = 0; i < installs.Count; i++)
            {
                ClientInstall install = installs[i];
                string name = "version-" + install.Version;
                bool isActive = active != null &&
                    string.Equals(install.Folder, active.Folder, StringComparison.OrdinalIgnoreCase);
                bool isNewest = newestInstalled != null &&
                    string.Equals(install.Folder, newestInstalled.Folder,
                        StringComparison.OrdinalIgnoreCase);

                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Border rowShell = new Border();
                rowShell.Background = isActive ? Palette.AccentDim : Palette.PanelAlt;
                rowShell.BorderBrush = isActive ? Palette.Accent : Palette.Line;
                rowShell.BorderThickness = new Thickness(1);
                rowShell.CornerRadius = new CornerRadius(7);
                rowShell.Padding = new Thickness(10, 5, 7, 5);
                rowShell.Margin = new Thickness(0, 0, 0, 4);
                rowShell.Child = row;

                TextBlock version = Palette.MonoLabel(name, 11, Palette.Text);
                version.TextTrimming = TextTrimming.CharacterEllipsis;
                version.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(version);

                StackPanel badges = new StackPanel();
                badges.Orientation = Orientation.Horizontal;
                badges.HorizontalAlignment = HorizontalAlignment.Right;
                badges.VerticalAlignment = VerticalAlignment.Center;

                if (isActive)
                {
                    Border badge = Badge(Locale.L("ATIVA", "ACTIVE", "ACTIVA"), Palette.Good);
                    badge.Margin = new Thickness(0, 0, 4, 0);
                    badges.Children.Add(badge);
                }
                if (isNewest && !isActive)
                {
                    Border badge = Badge(Locale.L("MAIS RECENTE", "NEWEST", "MÁS RECIENTE"),
                        Palette.AccentInk);
                    badge.Margin = new Thickness(0, 0, 8, 0);
                    badges.Children.Add(badge);
                }

                Grid.SetColumn(badges, 1);
                row.Children.Add(badges);

                if (!isActive)
                {
                    Button use = Palette.MakeButton(Locale.L("Usar", "Use", "Usar"), false);
                    use.Padding = new Thickness(10, 5, 10, 5);
                    use.FontSize = 10.5;
                    use.Margin = new Thickness(0);
                    use.MinWidth = 58;
                    use.VerticalAlignment = VerticalAlignment.Center;
                    string folder = install.Name;
                    use.Click += delegate { UseVersion(folder); };
                    Grid.SetColumn(use, 2);
                    row.Children.Add(use);
                }

                _versions.Children.Add(rowShell);
            }
        }

        // ---------- version chooser ----------

        private static readonly string[] InstallerHosts =
        {
            "https://setup.rbxcdn.com/",
            "https://setup-ak.rbxcdn.com/",
            "https://setup-aws.rbxcdn.com/"
        };

        // WebClient defaults to a ~100s connect timeout and has no read/write
        // bound. A dead CDN edge then freezes the whole download before the
        // fallback host is tried, which is what made installs look hung.
        private const int InstallerConnectTimeoutMs = 20000;
        private const int InstallerReadWriteTimeoutMs = 30000;
        private const int InstallerPollMs = 180000;

        private sealed class InstallerClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                HttpWebRequest http = request as HttpWebRequest;
                if (http != null)
                {
                    http.Timeout = InstallerConnectTimeoutMs;
                    http.ReadWriteTimeout = InstallerReadWriteTimeoutMs;
                    http.AllowAutoRedirect = true;
                    http.AutomaticDecompression =
                        DecompressionMethods.GZip | DecompressionMethods.Deflate;
                }
                return request;
            }
        }

        private static ProgressBar MakeProgressBar()
        {
            ProgressBar bar = new ProgressBar();
            bar.Height = 4;
            bar.Margin = new Thickness(0, 8, 0, 0);
            bar.Minimum = 0;
            bar.Maximum = 100;
            bar.Visibility = Visibility.Collapsed;
            bar.Foreground = Palette.AccentInk;
            bar.Background = Palette.PanelAlt;
            bar.BorderThickness = new Thickness(0);

            try
            {
                bar.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                    " xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
                    " TargetType='ProgressBar'>" +
                    "  <Grid x:Name='PART_Track'>" +
                    "    <Border Background='{TemplateBinding Background}' CornerRadius='2'/>" +
                    "    <Border x:Name='PART_Indicator' Background='{TemplateBinding Foreground}'" +
                    "            CornerRadius='2' HorizontalAlignment='Left'/>" +
                    "  </Grid>" +
                    "</ControlTemplate>");
            }
            catch (Exception)
            {
                // The stock template still works if parsing ever fails.
            }

            return bar;
        }

        public void FocusRobloxUpdate(bool autoInstall)
        {
            _pendingRobloxUpdateFocus = true;
            _robloxUpdateNotice = true;
            _pendingRobloxUpdateAutoInstall = autoInstall;
            Refresh();
            LoadVersions(true);
            TrySelectLatestForUpdate();

            try
            {
                _versionCombo.Focus();
                _versionCombo.BringIntoView();
            }
            catch (Exception)
            {
            }
        }

        private void TrySelectLatestForUpdate()
        {
            if (!_pendingRobloxUpdateFocus && !_robloxUpdateNotice) return;
            if (_installingVersion)
            {
                _pendingRobloxUpdateAutoInstall = false;
                return;
            }
            if (_choices.Count == 0) return;

            bool autoInstall = _pendingRobloxUpdateAutoInstall;
            ClientInstall active = RobloxClient.Newest();
            RobloxVersion target = null;

            // The list is sorted newest first; the update target is always the
            // first entry, never an older build just because it is not active.
            for (int i = 0; i < _choices.Count; i++)
            {
                RobloxVersion item = _choices[i];
                if (item == null || string.IsNullOrEmpty(item.Guid)) continue;
                target = item;
                break;
            }

            if (target == null)
            {
                _pendingRobloxUpdateFocus = false;
                _pendingRobloxUpdateAutoInstall = false;
                return;
            }

            if (active != null && SameVersion(active.Name, target.Guid))
            {
                _versionStatus.Text = Locale.L(
                    "Roblox já está na versão mais recente: ", "Roblox is already on the latest version: ",
                    "Roblox ya está en la versión más reciente: ") + target.Guid + ".";
                _versionStatus.Foreground = Palette.Good;
                _pendingRobloxUpdateFocus = false;
                _robloxUpdateNotice = false;
                _pendingRobloxUpdateAutoInstall = false;
                return;
            }

            int index = -1;
            for (int i = 0; i < _choices.Count; i++)
            {
                if (SameVersion(_choices[i].Guid, target.Guid)) { index = i; break; }
            }
            if (index < 0) index = 0;

            _updatingCombo = true;
            _versionCombo.SelectedIndex = index;
            _updatingCombo = false;
            _versionInputDirty = false;
            SyncInputToSelection();
            UpdateInstallButton();

            // The dashboard banner's Update button asks for the download
            // directly. InstallOrUseSelected switches to the build when it is
            // already installed, or starts the installer download otherwise.
            if (autoInstall)
            {
                _pendingRobloxUpdateFocus = false;
                _robloxUpdateNotice = false;
                _pendingRobloxUpdateAutoInstall = false;
                InstallOrUseSelected();
                return;
            }

            if (active != null && !SameVersion(active.Name, target.Guid))
            {
                _versionStatus.Text = Locale.L(
                    "Atualização do Roblox disponível: ", "Roblox update available: ",
                    "Actualización de Roblox disponible: ") + target.Guid +
                    " (" + (target.Version ?? Locale.L("mais recente", "latest", "más reciente")) +
                    Locale.L("). Instale/selecione para atualizar. " +
                        "O cache de offsets será recriado automaticamente para o build instalado (compatível com a versão dos offsets).",
                        "). Install/select to update. " +
                        "The offsets cache will be automatically recreated for the installed build (compatible with the offsets version).",
                        "). Instala/selecciona para actualizar. " +
                        "La caché de offsets se recreará automáticamente para el build instalado (compatible con la versión de los offsets).");
                _versionStatus.Foreground = Palette.Amber;
                // Keep _robloxUpdateNotice so a background catalog refresh
                // finishing right after the click does not overwrite this
                // notice with the generic "N versions" status line.
                _pendingRobloxUpdateFocus = false;
                return;
            }
            else if (active == null)
            {
                _versionStatus.Text = Locale.L(
                    "Roblox não instalado. Selecione uma versão para instalar.",
                    "Roblox is not installed. Select a version to install.",
                    "Roblox no está instalado. Selecciona una versión para instalar.");
                _versionStatus.Foreground = Palette.Amber;
            }
            else
            {
                _versionStatus.Text = Locale.L(
                    "Roblox já está na versão selecionada: ", "Roblox is already on the selected version: ",
                    "Roblox ya está en la versión seleccionada: ") + target.Guid + ".";
                _versionStatus.Foreground = Palette.Good;
            }

            _pendingRobloxUpdateFocus = false;
            _robloxUpdateNotice = false;
            _pendingRobloxUpdateAutoInstall = false;
        }

        private void LoadVersions(bool force)
        {
            if (_fetchingVersions || _installingVersion) return;
            if (_choices.Count > 0 && !force) return;

            bool stale = true;
            if (_choices.Count == 0)
            {
                VersionCatalogResult cached = VersionCatalog.Cached(4);
                if (cached.Versions.Count > 0)
                {
                    PopulateVersions(cached);
                    stale = cached.FetchedAt == DateTime.MinValue ||
                        (DateTime.UtcNow - cached.FetchedAt) > TimeSpan.FromMinutes(30);
                }
            }

            if (!force && !stale) return;
            if (!force && (DateTime.UtcNow - _lastFetchAttempt) < TimeSpan.FromMinutes(2)) return;

            _lastFetchAttempt = DateTime.UtcNow;
            _fetchingVersions = true;
            if (_choices.Count == 0)
            {
                _versionStatus.Text = Locale.L(
                    "Consultando as versões mais recentes da CDN do Roblox…",
                    "Checking the latest Roblox CDN versions…",
                    "Consultando las versiones más recientes de la CDN de Roblox…");
                _versionStatus.Foreground = Palette.Muted;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                // Never let an exception escape the worker: besides killing
                // the process it would leave _fetchingVersions stuck true.
                VersionCatalogResult fresh;
                try
                {
                    fresh = VersionCatalog.Refresh(4);
                }
                catch (Exception ex)
                {
                    fresh = new VersionCatalogResult();
                    fresh.Error = ex.Message;
                    fresh.FromCache = true;
                }

                if (fresh == null)
                {
                    fresh = new VersionCatalogResult();
                    fresh.Error = "resposta vazia";
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _fetchingVersions = false;
                        if (_closed) return;

                        if (fresh.Versions.Count > 0)
                        {
                            PopulateVersions(fresh);
                        }
                        else
                        {
                            string message = string.IsNullOrEmpty(fresh.Error)
                                ? Locale.L("nenhuma versão retornada", "no versions returned",
                                    "ninguna versión devuelta")
                                : fresh.Error;
                            _versionStatus.Text = Locale.L(
                                "Não foi possível atualizar a lista de versões: ",
                                "Could not refresh the version list: ",
                                "No se pudo actualizar la lista de versiones: ") + message;
                            _versionStatus.Foreground = Palette.Amber;
                            _state.Log("WARN", Locale.L("versões: ", "versions: ", "versiones: ") + message);
                        }

                        UpdateInstallButton();
                    }));
                }
                catch (Exception)
                {
                    // The window closed while the fetch was running.
                    _fetchingVersions = false;
                }
            });
        }

        private void PopulateVersions(VersionCatalogResult result)
        {
            RobloxVersion selectedBefore = SelectedChoice();
            string previous = selectedBefore == null ? string.Empty : selectedBefore.Guid;
            ClientInstall active = RobloxClient.Newest();
            List<ClientInstall> installs = RobloxClient.Installs();

            List<RobloxVersion> merged = new List<RobloxVersion>();
            for (int i = 0; i < result.Versions.Count; i++)
            {
                RobloxVersion item = result.Versions[i];
                item.Installed = RobloxClient.IsInstalled(item.Guid);
                item.Active = active != null && SameVersion(active.Name, item.Guid);
                merged.Add(item);
            }

            // Installed builds that are no longer on the CDN list still need to
            // be selectable, otherwise the user cannot switch back.
            for (int i = 0; i < installs.Count; i++)
            {
                string folder = installs[i].Name;
                bool known = false;
                for (int j = 0; j < merged.Count; j++)
                {
                    if (SameVersion(merged[j].Guid, folder)) { known = true; break; }
                }
                if (known) continue;

                merged.Add(new RobloxVersion
                {
                    Version = installs[i].Version,
                    Guid = folder,
                    Installed = true,
                    Active = active != null && SameVersion(active.Name, folder)
                });
            }

            _choices.Clear();
            _choices.AddRange(merged);

            string preferred = _state.Settings.PreferredVersion ?? string.Empty;
            int selected = -1;

            _updatingCombo = true;
            _versionCombo.Items.Clear();
            for (int i = 0; i < _choices.Count; i++)
            {
                RobloxVersion item = _choices[i];
                string label = ChoiceLabel(item);
                _versionCombo.Items.Add(label);

                if (selected < 0 && previous.Length > 0 && SameVersion(item.Guid, previous))
                    selected = i;
                if (selected < 0 && preferred.Length > 0 && SameVersion(item.Guid, preferred))
                    selected = i;
                if (selected < 0 && item.Active)
                    selected = i;
            }

            if (selected < 0 && _choices.Count > 0) selected = 0;
            _versionCombo.SelectedIndex = selected;
            _updatingCombo = false;
            SyncInputToSelection();

            bool oldCache = result.FromCache &&
                (result.FetchedAt == DateTime.MinValue ||
                 (DateTime.UtcNow - result.FetchedAt) > TimeSpan.FromMinutes(30));

            if (oldCache || !string.IsNullOrEmpty(result.Error))
            {
                string when = result.FetchedAt == DateTime.MinValue
                    ? Locale.L("lista local", "local list", "lista local")
                    : Locale.L("lista local de ", "local list from ", "lista local de ") +
                        result.FetchedAt.ToLocalTime().ToString(
                            Locale.L("dd/MM 'às' HH:mm", "MM/dd 'at' HH:mm", "dd/MM 'a las' HH:mm"),
                            CultureInfo.InvariantCulture);
                _versionStatus.Text = when + " · " + _choices.Count +
                    Locale.L(" versões · use Atualizar para consultar a CDN",
                        " versions · use Refresh to query the CDN",
                        " versiones · usa Actualizar para consultar la CDN");
                _versionStatus.Foreground = Palette.Amber;
            }
            else
            {
                _versionStatus.Text = _choices.Count +
                    Locale.L(" versões · ", " versions · ", " versiones · ") + result.Source +
                    " · " + result.FetchedAt.ToLocalTime().ToString(
                        Locale.L("dd/MM 'às' HH:mm", "MM/dd 'at' HH:mm", "dd/MM 'a las' HH:mm"),
                        CultureInfo.InvariantCulture);
                _versionStatus.Foreground = Palette.Muted;
            }

            UpdateInstallButton();
            TrySelectLatestForUpdate();
        }

        private RobloxVersion SelectedChoice()
        {
            int index = _versionCombo.SelectedIndex;
            if (index < 0 || index >= _choices.Count) return null;
            return _choices[index];
        }

        private static string ChoiceLabel(RobloxVersion item)
        {
            string label = item.Version;
            if (item.Installed) label += Locale.L("  ·  instalada", "  ·  installed", "  ·  instalada");
            if (item.Active) label += Locale.L("  ·  ativa", "  ·  active", "  ·  activa");
            return label;
        }

        private void RefreshChoiceLabels()
        {
            if (_installingVersion || _choices.Count == 0) return;

            int selected = _versionCombo.SelectedIndex;
            ClientInstall active = RobloxClient.Newest();

            _updatingCombo = true;
            for (int i = 0; i < _choices.Count; i++)
            {
                RobloxVersion item = _choices[i];
                item.Installed = RobloxClient.IsInstalled(item.Guid);
                item.Active = active != null && SameVersion(active.Name, item.Guid);
                if (i < _versionCombo.Items.Count)
                    _versionCombo.Items[i] = ChoiceLabel(item);
            }
            _versionCombo.SelectedIndex = selected;
            _updatingCombo = false;
        }

        private void SyncInputToSelection()
        {
            RobloxVersion choice = SelectedChoice();
            if (choice == null) return;

            // A background version fetch must not erase what the user typed.
            if (_versionInputDirty) return;

            _updatingInput = true;
            _versionInput.Text = choice.Guid;
            _versionInput.CaretIndex = _versionInput.Text.Length;
            _updatingInput = false;
        }

        private RobloxVersion ResolveChoice()
        {
            string typed = (_versionInput.Text ?? string.Empty).Trim();
            RobloxVersion selected = SelectedChoice();
            if (typed.Length == 0) return selected;

            for (int i = 0; i < _choices.Count; i++)
            {
                if (string.Equals(_choices[i].Version, typed,
                        StringComparison.OrdinalIgnoreCase) ||
                    SameVersion(_choices[i].Guid, typed))
                    return _choices[i];
            }

            if (selected != null && SameVersion(selected.Guid, typed))
                return selected;

            string guid = RobloxClient.NormalizeVersion(typed);
            if (!RobloxClient.IsValidVersion(guid)) return null;

            ClientInstall active = RobloxClient.Newest();
            return new RobloxVersion
            {
                Version = guid,
                Guid = guid,
                Installed = RobloxClient.IsInstalled(guid),
                Active = active != null && SameVersion(active.Name, guid)
            };
        }

        private void UpdateInstallButton()
        {
            if (_installingVersion) return;

            RobloxVersion choice = ResolveChoice();
            if (choice == null)
            {
                _installButton.Content = Locale.L("Instalar versão", "Install version", "Instalar versión");
                _installButton.IsEnabled = false;

                string typed = (_versionInput.Text ?? string.Empty).Trim();
                _versionPreview.Text = typed.Length > 0
                    ? Locale.L("GUID inválido. Use version-<hash> (16 hex) ou uma versão da lista.",
                        "Invalid GUID. Use version-<hash> (16 hex) or a version from the list.",
                        "GUID no válido. Usa version-<hash> (16 hex) o una versión de la lista.")
                    : string.Empty;
                return;
            }

            bool installed = RobloxClient.IsInstalled(choice.Guid);
            ClientInstall active = RobloxClient.Newest();
            bool isActive = active != null && SameVersion(active.Name, choice.Guid);

            _versionPreview.Text = isActive
                ? Locale.L("Esta é a versão ativa no BRstrap.",
                    "This is the active version in BRstrap.",
                    "Esta es la versión activa en BRstrap.")
                : (installed
                    ? Locale.L("Pasta local encontrada; pode usar esta versão.",
                        "Local folder found; you can use this version.",
                        "Carpeta local encontrada; puedes usar esta versión.")
                    : Locale.L("Ainda não instalada; o instalador será baixado da CDN.",
                        "Not installed yet; the installer will be downloaded from the CDN.",
                        "Aún no instalada; el instalador se descargará de la CDN."));

            if (isActive)
            {
                _installButton.Content = Locale.L("Versão ativa", "Active version", "Versión activa");
                _installButton.IsEnabled = false;
            }
            else if (installed)
            {
                _installButton.Content = Locale.L("Trocar versão", "Switch version", "Cambiar versión");
                _installButton.IsEnabled = true;
            }
            else
            {
                _installButton.Content = Locale.L("Instalar versão", "Install version", "Instalar versión");
                _installButton.IsEnabled = true;
            }
        }

        private void UseVersion(string folder)
        {
            string normalized = RobloxClient.NormalizeVersion(folder);
            if (!RobloxClient.IsInstalled(normalized))
            {
                _versionStatus.Text = Locale.L("A pasta ", "The folder ", "La carpeta ") + normalized +
                    Locale.L(" não está mais instalada.", " is no longer installed.", " ya no está instalada.");
                _versionStatus.Foreground = Palette.Amber;
                return;
            }

            _pendingRobloxUpdateFocus = false;
            _robloxUpdateNotice = false;
            _pendingRobloxUpdateAutoInstall = false;
            _state.Settings.PreferredVersion = normalized;
            _state.Settings.Save();
            RobloxClient.SetPreferred(normalized);
            _state.Log("OK", Locale.L("versão: ", "version: ", "versión: ") + normalized +
                Locale.L(" selecionada para o BRstrap", " selected for BRstrap", " seleccionada para BRstrap"));

            Refresh();
            _state.MergeBuildOffsets();
            _state.RefreshViews();
            _versionStatus.Text = Locale.L("BRstrap vai usar ", "BRstrap will use ", "BRstrap usará ") +
                normalized + Locale.L(" ao abrir e aplicar no Roblox.",
                    " when opening and applying to Roblox.",
                    " al abrir y aplicar en Roblox.");
            _versionStatus.Foreground = Palette.Good;
        }

        private void InstallOrUseSelected()
        {
            if (_installingVersion) return;

            RobloxVersion choice = ResolveChoice();
            if (choice == null)
            {
                _versionStatus.Text = Locale.L(
                    "Digite um GUID version-<hash> válido ou escolha uma versão da lista.",
                    "Type a valid version-<hash> GUID or choose a version from the list.",
                    "Escribe un GUID version-<hash> válido o elige una versión de la lista.");
                _versionStatus.Foreground = Palette.Amber;
                return;
            }

            if (RobloxClient.IsInstalled(choice.Guid))
            {
                UseVersion(choice.Guid);
                return;
            }

            StartInstall(choice);
        }

        private void StartInstall(RobloxVersion choice)
        {
            _pendingRobloxUpdateFocus = false;
            _robloxUpdateNotice = false;
            _pendingRobloxUpdateAutoInstall = false;
            if (RobloxClient.Running() > 0)
            {
                MessageBox.Show(
                    Locale.L("Feche o Roblox antes de instalar ou trocar a versão.\n\n" +
                            "O instalador precisa gravar em %LOCALAPPDATA%\\Roblox\\Versions " +
                            "(ou em C:\\Program Files\\Roblox\\Versions se o BRstrap estiver como administrador).",
                        "Close Roblox before installing or switching versions.\n\n" +
                            "The installer needs to write to %LOCALAPPDATA%\\Roblox\\Versions " +
                            "(or C:\\Program Files\\Roblox\\Versions if BRstrap is running as administrator).",
                        "Cierra Roblox antes de instalar o cambiar la versión.\n\n" +
                            "El instalador necesita escribir en %LOCALAPPDATA%\\Roblox\\Versions " +
                            "(o en C:\\Program Files\\Roblox\\Versions si BRstrap se ejecuta como administrador)."),
                    "BRstrap", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                ClientSettings.EnsureFolders();
                string downloads = Path.Combine(ClientSettings.AppDir, "downloads");
                if (!Directory.Exists(downloads)) Directory.CreateDirectory(downloads);
                _installerPath = Path.Combine(downloads,
                    choice.Guid + "-RobloxPlayerInstaller.exe");
            }
            catch (Exception ex)
            {
                _versionStatus.Text = Locale.L("Não foi possível preparar o download: ",
                    "Could not prepare the download: ",
                    "No se pudo preparar la descarga: ") + ex.Message;
                _versionStatus.Foreground = Palette.Bad;
                _state.Log("WARN", Locale.L("versões: ", "versions: ", "versiones: ") + ex.Message);
                return;
            }

            _pendingGuid = choice.Guid;
            _pendingVersion = choice.Version;
            _installerAttempt = 0;
            _installStartedAt = DateTime.UtcNow;
            _installingVersion = true;
            _installButton.IsEnabled = false;
            _refreshButton.IsEnabled = false;
            _versionProgress.Visibility = Visibility.Visible;
            _versionProgress.Value = 0;
            _versionStatus.Text = Locale.L("Baixando o instalador de ",
                "Downloading the installer for ", "Descargando el instalador de ") +
                choice.Version + "… 0%";
            _versionStatus.Foreground = Palette.Muted;
            _state.Log("INFO", Locale.L("versão: baixando instalador ",
                "version: downloading installer ", "versión: descargando instalador ") + choice.Guid);

            BeginDownload();
        }

        private void BeginDownload()
        {
            if (_closed) return;
            if (_installerAttempt < 0) _installerAttempt = 0;
            if (_installerAttempt >= InstallerHosts.Length)
                _installerAttempt = InstallerHosts.Length - 1;

            // A previous attempt may have died mid-write; never validate or
            // execute a stale/partial file from another host.
            TryDeleteInstaller();

            string url = InstallerHosts[_installerAttempt] + _pendingGuid +
                "-RobloxPlayerInstaller.exe";

            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            InstallerClient client = new InstallerClient();
            client.Headers.Add("User-Agent", "BRstrap/" + AppIcon.Version);
            client.DownloadProgressChanged += delegate(object sender, DownloadProgressChangedEventArgs e)
            {
                if (_closed) return;
                _versionProgress.Value = e.ProgressPercentage;
                _versionStatus.Text = Locale.L("Baixando o instalador de ",
                    "Downloading the installer for ", "Descargando el instalador de ") +
                    _pendingVersion + "… " + e.ProgressPercentage + "%";
            };
            client.DownloadFileCompleted += delegate(object sender, AsyncCompletedEventArgs e)
            {
                if (ReferenceEquals(_installerClient, client)) _installerClient = null;
                try { client.Dispose(); }
                catch (Exception) { }
                OnInstallerDownloaded(e);
            };

            _installerClient = client;
            try
            {
                client.DownloadFileAsync(new Uri(url), _installerPath);
            }
            catch (Exception ex)
            {
                if (ReferenceEquals(_installerClient, client)) _installerClient = null;
                try { client.Dispose(); }
                catch (Exception) { }
                OnInstallerDownloaded(new AsyncCompletedEventArgs(ex, false, null));
            }
        }

        private void OnInstallerDownloaded(AsyncCompletedEventArgs e)
        {
            if (_closed)
            {
                TryDeleteInstaller();
                return;
            }

            if (e.Cancelled)
            {
                TryDeleteInstaller();
                ResetInstall(Locale.L("Download do instalador cancelado.",
                    "Installer download cancelled.", "Descarga del instalador cancelada."),
                    Palette.Muted, "INFO");
                return;
            }

            if (e.Error != null)
            {
                TryDeleteInstaller();
                if (_installerAttempt + 1 < InstallerHosts.Length)
                {
                    _installerAttempt++;
                    _state.Log("WARN", Locale.L(
                        "versões: host do instalador falhou (",
                        "versions: installer host failed (",
                        "versiones: el host del instalador falló (") +
                        e.Error.Message + Locale.L("), tentando outro",
                        "), trying another", "), probando otro"));
                    BeginDownload();
                    return;
                }

                ResetInstall(Locale.L("Não foi possível baixar o instalador: ",
                    "Could not download the installer: ",
                    "No se pudo descargar el instalador: ") + e.Error.Message,
                    Palette.Bad, "WARN");
                return;
            }

            _installerClient = null;

            if (!RobloxClient.IsValidExecutable(_installerPath))
            {
                TryDeleteInstaller();
                _state.Log("WARN", Locale.L(
                    "versões: download do instalador não é um executável válido (host " +
                        InstallerHosts[_installerAttempt] + ")",
                    "versions: installer download is not a valid executable (host " +
                        InstallerHosts[_installerAttempt] + ")",
                    "versiones: la descarga del instalador no es un ejecutable válido (host " +
                        InstallerHosts[_installerAttempt] + ")"));
                if (_installerAttempt + 1 < InstallerHosts.Length)
                {
                    _installerAttempt++;
                    BeginDownload();
                    return;
                }

                ResetInstall(Locale.L(
                    "O arquivo baixado não é um instalador válido do Roblox.",
                    "The downloaded file is not a valid Roblox installer.",
                    "El archivo descargado no es un instalador válido de Roblox."),
                    Palette.Bad, "WARN");
                return;
            }

            _versionProgress.Value = 100;
            _versionStatus.Text = Locale.L("Instalador baixado. Instalando ",
                "Installer downloaded. Installing ", "Instalador descargado. Instalando ") +
                _pendingVersion + "…";
            _versionStatus.Foreground = Palette.Muted;

            string file = _installerPath;
            string guid = _pendingGuid;
            Thread thread = new Thread(delegate()
            {
                string error = null;
                try
                {
                    ProcessStartInfo info = new ProcessStartInfo(file);
                    // version-<hash> alone installs that exact build. Passing
                    // "-channel LIVE" makes the bootstrapper query the
                    // PCClientBootstrapper/live bucket, which currently returns
                    // 403 and stalls the install for ~70s in retries.
                    info.Arguments = guid;
                    info.UseShellExecute = true;
                    info.WorkingDirectory = Path.GetDirectoryName(file);

                    Process process = Process.Start(info);
                    if (process == null)
                    {
                        error = Locale.L("o instalador não iniciou",
                            "the installer did not start", "el instalador no se inició");
                    }
                    else if (!process.WaitForExit(600000))
                    {
                        error = Locale.L("o instalador não terminou em 10 minutos",
                            "the installer did not finish within 10 minutes",
                            "el instalador no terminó en 10 minutos");
                    }
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                // Some installers spawn a helper and exit early; wait until
                // the requested build or a freshly deployed one shows up in
                // either the per-user or the per-machine Versions folder.
                if (error == null && !RobloxClient.IsInstalled(guid))
                {
                    for (int waited = 0; waited < InstallerPollMs && !RobloxClient.IsInstalled(guid) &&
                        NewestInstallSince(_installStartedAt) == null; waited += 500)
                        Thread.Sleep(500);
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate { FinishInstall(error); }));
                }
                catch (Exception)
                {
                    // The window closed while the installer was running.
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private bool TryDeleteInstaller()
        {
            try
            {
                if (!string.IsNullOrEmpty(_installerPath) && File.Exists(_installerPath))
                    File.Delete(_installerPath);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void FinishInstall(string error)
        {
            if (_closed) return;

            string guid = _pendingGuid;
            string version = _pendingVersion;

            if (!string.IsNullOrEmpty(error))
            {
                ResetInstall(Locale.L("Falha ao instalar ", "Failed to install ", "Error al instalar ") +
                    version + ": " + error, Palette.Bad, "WARN");
                return;
            }

            _installingVersion = false;
            _installButton.IsEnabled = true;
            _refreshButton.IsEnabled = true;
            _versionProgress.Visibility = Visibility.Collapsed;

            string installedGuid = guid;
            if (!RobloxClient.IsInstalled(installedGuid))
            {
                // The installer may have deployed a different build than the
                // one requested (or installed per-machine under Program Files).
                // Accept any build that appeared after this install started.
                ClientInstall fresh = NewestInstallSince(_installStartedAt);
                if (fresh != null) installedGuid = fresh.Name;
            }

            if (RobloxClient.IsInstalled(installedGuid))
            {
                _state.Settings.PreferredVersion = installedGuid;
                _state.Settings.Save();
                RobloxClient.SetPreferred(installedGuid);
                _state.Log("OK", Locale.L("versão: ", "version: ", "versión: ") + installedGuid +
                    Locale.L(" instalada e selecionada", " installed and selected", " instalada y seleccionada"));

                TryDeleteInstaller();

                Refresh();
                // The just-installed build may not be on the cached catalog
                // list (custom build, per-machine deploy), so merge installed
                // versions into the chooser and select the new one.
                VersionCatalogResult cached = VersionCatalog.Cached(4);
                PopulateVersions(cached ?? new VersionCatalogResult());
                SelectChoice(installedGuid);
                RefreshChoiceLabels();
                _state.MergeBuildOffsets();
                _state.RefreshViews();
                _versionStatus.Text = Locale.L("Versão ", "Version ", "Versión ") + version +
                    Locale.L(" instalada e selecionada para o BRstrap.",
                        " installed and selected for BRstrap.",
                        " instalada y seleccionada para BRstrap.");
                _versionStatus.Foreground = Palette.Good;
            }
            else
            {
                ResetInstall(Locale.L("O instalador terminou, mas ", "The installer finished, but ", "El instalador terminó, pero ") +
                    guid + Locale.L(" não apareceu em %LOCALAPPDATA%\\Roblox\\Versions nem em C:\\Program Files\\Roblox\\Versions.",
                        " did not appear in %LOCALAPPDATA%\\Roblox\\Versions or C:\\Program Files\\Roblox\\Versions.",
                        " no apareció en %LOCALAPPDATA%\\Roblox\\Versions ni en C:\\Program Files\\Roblox\\Versions."),
                    Palette.Amber, "WARN");
            }
        }

        private static ClientInstall NewestInstallSince(DateTime sinceUtc)
        {
            List<ClientInstall> installs = RobloxClient.Installs();
            ClientInstall best = null;
            DateTime bestStamp = DateTime.MinValue;
            DateTime threshold = sinceUtc.AddSeconds(-5);

            for (int i = 0; i < installs.Count; i++)
            {
                DateTime stamp;
                try
                {
                    // Config writes touch the folder but not the build
                    // executable; only executable/folder-creation timestamps
                    // tell a freshly deployed build from an old one.
                    stamp = File.GetLastWriteTimeUtc(installs[i].Exe);
                    DateTime created = File.GetCreationTimeUtc(installs[i].Exe);
                    if (created > stamp) stamp = created;
                    DateTime folderCreated = Directory.GetCreationTimeUtc(installs[i].Folder);
                    if (folderCreated > stamp) stamp = folderCreated;
                }
                catch (Exception)
                {
                    continue;
                }

                if (stamp < threshold) continue;
                if (best == null || stamp > bestStamp)
                {
                    best = installs[i];
                    bestStamp = stamp;
                }
            }
            return best;
        }

        // Selects a version in the chooser by GUID (used after installing).
        private void SelectChoice(string guid)
        {
            if (string.IsNullOrEmpty(guid) || _choices.Count == 0) return;

            for (int i = 0; i < _choices.Count; i++)
            {
                if (!SameVersion(_choices[i].Guid, guid)) continue;

                _updatingCombo = true;
                _versionCombo.SelectedIndex = i;
                _updatingCombo = false;
                _versionInputDirty = false;
                SyncInputToSelection();
                UpdateInstallButton();
                return;
            }
        }

        private void ResetInstall(string message, Brush colour, string level)
        {
            _installingVersion = false;
            _installerClient = null;
            TryDeleteInstaller();
            _versionProgress.Visibility = Visibility.Collapsed;
            _installButton.IsEnabled = true;
            _refreshButton.IsEnabled = true;
            _versionStatus.Text = message;
            _versionStatus.Foreground = colour;
            _state.Log(level, Locale.L("versão: ", "version: ", "versión: ") + message);
            UpdateInstallButton();
        }

        private void SetCompat(string text, Brush colour)
        {
            _compatText.Text = text;
            _compatText.Foreground = colour;
            _compatDot.Background = colour;
            _compatChip.BorderBrush = colour;

            SolidColorBrush solid = colour as SolidColorBrush;
            _compatChip.Background = solid == null
                ? Brushes.Transparent
                : new SolidColorBrush(Color.FromArgb(26, solid.Color.R, solid.Color.G, solid.Color.B));
        }

        private static Border Badge(string text, Brush colour)
        {
            Border badge = Palette.Chip(text, colour);
            badge.Margin = new Thickness(0, 0, 6, 0);
            badge.VerticalAlignment = VerticalAlignment.Center;
            return badge;
        }

        private static string ReadOffsetsVersion(out int count)
        {
            count = 0;
            try
            {
                string path = Path.Combine(ClientSettings.AppDir, "offsets.json");
                if (!File.Exists(path)) return string.Empty;

                JObj root = Json.ParseObject(File.ReadAllText(path));
                string version = root["version"] as string;
                JObj flags = root["flags"] as JObj;
                if (flags != null) count = flags.Count;
                return version ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string BareVersion(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            value = value.Trim();
            if (value.StartsWith("version-", StringComparison.OrdinalIgnoreCase))
                value = value.Substring("version-".Length);
            return value;
        }

        private static bool SameVersion(string a, string b)
        {
            string bare = BareVersion(a);
            return bare.Length > 0 &&
                   string.Equals(bare, BareVersion(b), StringComparison.OrdinalIgnoreCase);
        }

        private void FixOffsets()
        {
            string path = Path.Combine(ClientSettings.AppDir, "offsets.json");
            if (!File.Exists(path))
            {
                _state.Log("INFO", Locale.L("offsets: cache já está limpo",
                    "offsets: cache is already clean", "offsets: la caché ya está limpia"));
                Refresh();
                return;
            }

            MessageBoxResult answer = MessageBox.Show(
                Locale.L("Apagar o cache de offsets?\n\nEle será recriado automaticamente na próxima injeção, " +
                        "a partir do build instalado.",
                    "Delete the offsets cache?\n\nIt will be recreated automatically on the next injection, " +
                        "from the installed build.",
                    "¿Borrar la caché de offsets?\n\nSe recreará automáticamente en la próxima inyección, " +
                        "a partir del build instalado."),
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            try
            {
                File.Delete(path);
                string temp = path + ".tmp";
                if (File.Exists(temp)) File.Delete(temp);
                MemoryEngine.ForgetScans();
                _state.Log("OK", Locale.L("offsets: cache apagado; será recriado na próxima injeção",
                    "offsets: cache deleted; it will be recreated on the next injection",
                    "offsets: caché borrada; se recreará en la próxima inyección"));
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("offsets: não apagou o cache: ",
                    "offsets: could not delete the cache: ",
                    "offsets: no se borró la caché: ") + ex.Message);
            }

            Refresh();
        }

        private static Border SettingsCard(UIElement content)
        {
            Border card = Palette.Card(content, new Thickness(16, 13, 16, 14));
            card.CornerRadius = new CornerRadius(10);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        // Shared card header: accent tick, icon square and an optional action
        // area, so every settings card matches the home stat cards.
        private static StackPanel CardHead(string icon, string title, string hint,
            FrameworkElement right, bool roblox = false)
        {
            StackPanel wrapper = new StackPanel();

            Border tick = new Border();
            tick.Width = 22;
            tick.Height = 2;
            tick.CornerRadius = new CornerRadius(1);
            tick.Background = Palette.Accent;
            tick.HorizontalAlignment = HorizontalAlignment.Left;
            tick.Margin = new Thickness(0, 0, 0, 9);
            wrapper.Children.Add(tick);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;

            Border iconBox = new Border();
            if (roblox)
            {
                iconBox.Width = 28;
                iconBox.Height = 28;
                iconBox.CornerRadius = new CornerRadius(8);
                iconBox.Background = Palette.RobloxSurface();
                iconBox.BorderBrush = Palette.RobloxBlue;
                iconBox.BorderThickness = new Thickness(1);
                iconBox.Margin = new Thickness(0, 0, 9, 0);
                iconBox.Child = Palette.RobloxLogo(16, Brushes.White);
            }
            else
            {
                iconBox.Width = 24;
                iconBox.Height = 24;
                iconBox.CornerRadius = new CornerRadius(7);
                iconBox.Background = Palette.AccentDim;
                iconBox.Margin = new Thickness(0, 0, 9, 0);
                iconBox.Child = Palette.Icon(icon, 12, Palette.AccentInk);
            }
            left.Children.Add(iconBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;

            TextBlock titleBlock = Palette.Label(title, 10.5, Palette.TextSoft, FontWeights.SemiBold);
            words.Children.Add(titleBlock);

            if (!string.IsNullOrEmpty(hint))
            {
                TextBlock hintBlock = Palette.Label(hint, 10.5, Palette.Muted, FontWeights.Normal);
                hintBlock.Margin = new Thickness(0, 2, 0, 0);
                hintBlock.TextWrapping = TextWrapping.Wrap;
                words.Children.Add(hintBlock);
            }
            left.Children.Add(words);
            row.Children.Add(left);

            if (right != null)
            {
                right.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(right, 1);
                row.Children.Add(right);
            }

            wrapper.Children.Add(row);
            return wrapper;
        }

        private static UIElement Section(string icon, string title, string hint, UIElement body)
        {
            StackPanel content = new StackPanel();
            content.Children.Add(CardHead(icon, title, hint, null));

            StackPanel padded = new StackPanel();
            padded.Margin = new Thickness(0, 11, 0, 0);
            padded.Children.Add(body);
            content.Children.Add(padded);

            return SettingsCard(content);
        }

        // Keeps the state accents of an on/off tile (left bar and status
        // chip) in sync with its switch, both when the user flips it and
        // when Refresh() reloads the saved settings.
        private sealed class ToggleAccent
        {
            public Border Bar;
            public Border Chip;
            public TextBlock Label;

            public void Paint(bool on)
            {
                if (Bar != null) Bar.Background = on ? (Brush)Palette.Accent : Palette.Line;
                if (Chip != null)
                {
                    Chip.Background = on ? Palette.AccentDim : Palette.Panel;
                    Chip.BorderBrush = on ? Brushes.Transparent : Palette.Line;
                }
                if (Label != null)
                {
                    Label.Text = on ? Locale.L("ATIVO", "ON", "ACTIVO")
                                    : Locale.L("INATIVO", "OFF", "INACTIVO");
                    Label.Foreground = on ? (Brush)Palette.AccentInk : Palette.Muted;
                }
            }
        }

        // Inset rounded shell shared by the on/off rows. It gives the switch
        // a clear hit area and visually separates the setting from the card
        // header above it.
        private static Border ToggleTile(UIElement child, Thickness margin)
        {
            Border tile = new Border();
            tile.Background = Palette.PanelAlt;
            tile.BorderBrush = Palette.Line;
            tile.BorderThickness = new Thickness(1);
            tile.CornerRadius = new CornerRadius(10);
            tile.Padding = new Thickness(13, 10, 12, 10);
            tile.Margin = margin;
            tile.Child = child;
            return tile;
        }

        // One setting row: accent bar + title with a state chip on the left,
        // wrapped hint below, and the toggle pinned to the top-right corner
        // so it lines up with the title on one-line and multi-line rows.
        private static Grid ToggleRow(string title, FrameworkElement hint, ToggleSwitch toggle,
            out ToggleAccent accent)
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            ToggleAccent paint = new ToggleAccent();
            accent = paint;

            Border bar = new Border();
            bar.Width = 3;
            bar.CornerRadius = new CornerRadius(2);
            bar.Margin = new Thickness(0, 1, 12, 1);
            bar.Background = Palette.Line;
            paint.Bar = bar;
            row.Children.Add(bar);

            StackPanel text = new StackPanel();
            text.Margin = new Thickness(0, 0, 14, 0);

            StackPanel titleLine = new StackPanel();
            titleLine.Orientation = Orientation.Horizontal;

            TextBlock titleBlock = Palette.Label(title, 12.5, Palette.Text, FontWeights.SemiBold);
            titleBlock.VerticalAlignment = VerticalAlignment.Center;
            titleLine.Children.Add(titleBlock);

            Border chip = new Border();
            chip.CornerRadius = new CornerRadius(20);
            chip.BorderThickness = new Thickness(1);
            chip.Padding = new Thickness(8, 1, 8, 1);
            chip.Margin = new Thickness(9, 0, 0, 0);
            chip.VerticalAlignment = VerticalAlignment.Center;
            TextBlock chipText = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.SemiBold);
            chip.Child = chipText;
            paint.Chip = chip;
            paint.Label = chipText;
            titleLine.Children.Add(chip);
            text.Children.Add(titleLine);

            if (hint != null)
            {
                TextBlock plain = hint as TextBlock;
                if (plain != null) plain.TextWrapping = TextWrapping.Wrap;
                hint.Margin = new Thickness(0, 4, 0, 0);
                text.Children.Add(hint);
            }
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            toggle.HorizontalAlignment = HorizontalAlignment.Right;
            toggle.VerticalAlignment = VerticalAlignment.Top;
            toggle.Margin = new Thickness(0, 3, 0, 0);
            Grid.SetColumn(toggle, 2);
            row.Children.Add(toggle);

            paint.Paint(toggle.IsOn);
            return row;
        }

        private static UIElement PathRow(string label, string path)
        {
            bool exists = File.Exists(path);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel nameRow = new StackPanel();
            nameRow.Orientation = Orientation.Horizontal;

            FrameworkElement icon = Palette.Icon(IconFolder, 11,
                exists ? Palette.Muted : Palette.Bad);
            icon.Margin = new Thickness(0, 0, 6, 0);
            nameRow.Children.Add(icon);
            nameRow.Children.Add(Palette.Label(label, 10.5, Palette.Text, FontWeights.SemiBold));
            row.Children.Add(nameRow);

            TextBlock value = Palette.Label(path, 10.5,
                exists ? Palette.Muted : Palette.Bad, FontWeights.Normal);
            value.FontFamily = Palette.Mono;
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            value.VerticalAlignment = VerticalAlignment.Center;
            value.ToolTip = path;
            Grid.SetColumn(value, 1);
            row.Children.Add(value);

            Border shell = new Border();
            shell.Background = Palette.PanelAlt;
            shell.BorderBrush = Palette.Line;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(6);
            shell.Padding = new Thickness(10, 7, 10, 7);
            shell.Margin = new Thickness(0, 0, 0, 6);
            shell.Child = row;
            return shell;
        }

        // ---------- Roblox profile ----------

        private UIElement RobloxProfileCard()
        {
            StackPanel body = new StackPanel();

            TextBlock hint = Palette.Label(Locale.L(
                "Mostra seu avatar e seu nome na página inicial e aqui. Digite o nome de usuário, o ID ou cole o link do seu perfil do Roblox.",
                "Shows your avatar and name on the home page and here. Type your username, user ID or paste your Roblox profile link.",
                "Muestra tu avatar y tu nombre en la página de inicio y aquí. Escribe tu nombre de usuario, el ID o pega el enlace de tu perfil de Roblox."),
                11, Palette.Muted, FontWeights.Normal);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 0, 0, 9);
            body.Children.Add(hint);

            Grid inputRow = new Grid();
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _profileInput = Palette.MakeField(Locale.L(
                "nome de usuário, ID ou link do perfil",
                "username, user ID or profile link",
                "nombre de usuario, ID o enlace del perfil"));
            _profileInput.Margin = new Thickness(0, 0, 8, 0);
            _profileInput.TextChanged += delegate
            {
                if (_profileSyncingInput) return;
                UpdateProfileButtons();
            };
            _profileInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                SaveProfile();
            };
            inputRow.Children.Add(_profileInput);

            _profileSaveButton = Palette.MakeButton(Locale.L("Salvar", "Save", "Guardar"), true);
            _profileSaveButton.Margin = new Thickness(0);
            _profileSaveButton.Click += delegate { SaveProfile(); };
            Grid.SetColumn(_profileSaveButton, 1);
            inputRow.Children.Add(_profileSaveButton);
            body.Children.Add(inputRow);

            Border preview = new Border();
            preview.Background = Palette.PanelAlt;
            preview.BorderBrush = Palette.Line;
            preview.BorderThickness = new Thickness(1);
            preview.CornerRadius = new CornerRadius(8);
            preview.Padding = new Thickness(12, 10, 12, 10);
            preview.Margin = new Thickness(0, 10, 0, 0);

            Grid layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _profileAvatar = new Border();
            _profileAvatar.Width = 58;
            _profileAvatar.Height = 58;
            _profileAvatar.CornerRadius = new CornerRadius(29);
            _profileAvatar.Background = Palette.AccentDim;
            _profileAvatar.VerticalAlignment = VerticalAlignment.Center;

            Grid avatarLayer = new Grid();
            _profileImage = new Image();
            _profileImage.Width = 58;
            _profileImage.Height = 58;
            _profileImage.Stretch = Stretch.UniformToFill;
            _profileImage.Clip = new EllipseGeometry(new Point(29, 29), 29, 29);
            _profileImage.Visibility = Visibility.Collapsed;
            avatarLayer.Children.Add(_profileImage);

            _profileInitial = Palette.Label("?", 20, Palette.Text, FontWeights.SemiBold);
            _profileInitial.HorizontalAlignment = HorizontalAlignment.Center;
            _profileInitial.VerticalAlignment = VerticalAlignment.Center;
            avatarLayer.Children.Add(_profileInitial);
            _profileAvatar.Child = avatarLayer;
            Grid.SetColumn(_profileAvatar, 0);
            layout.Children.Add(_profileAvatar);

            StackPanel info = new StackPanel();
            info.VerticalAlignment = VerticalAlignment.Center;
            info.Margin = new Thickness(12, 0, 10, 0);

            StackPanel nameLine = new StackPanel();
            nameLine.Orientation = Orientation.Horizontal;

            _profileName = Palette.Label(string.Empty, 14, Palette.Text, FontWeights.SemiBold);
            _profileName.VerticalAlignment = VerticalAlignment.Center;
            _profileName.TextTrimming = TextTrimming.CharacterEllipsis;
            nameLine.Children.Add(_profileName);

            _profileVerified = new Border();
            _profileVerified.Background = Palette.AccentDim;
            _profileVerified.CornerRadius = new CornerRadius(20);
            _profileVerified.Padding = new Thickness(9, 2, 9, 2);
            _profileVerified.Margin = new Thickness(8, 0, 0, 0);
            _profileVerified.VerticalAlignment = VerticalAlignment.Center;
            _profileVerified.Visibility = Visibility.Collapsed;
            _profileVerified.Child = Palette.Label(Locale.L("verificado", "verified", "verificado"), 10,
                Palette.AccentInk, FontWeights.SemiBold);
            nameLine.Children.Add(_profileVerified);
            info.Children.Add(nameLine);

            _profileUser = Palette.Label(string.Empty, 11.5, Palette.Muted, FontWeights.Normal);
            _profileUser.Margin = new Thickness(0, 2, 0, 0);
            _profileUser.Visibility = Visibility.Collapsed;
            info.Children.Add(_profileUser);

            _profileSub = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _profileSub.Margin = new Thickness(0, 4, 0, 0);
            _profileSub.TextWrapping = TextWrapping.Wrap;
            info.Children.Add(_profileSub);

            Grid.SetColumn(info, 1);
            layout.Children.Add(info);

            StackPanel actions = new StackPanel();
            actions.VerticalAlignment = VerticalAlignment.Center;

            _profileOpenButton = Palette.MakeButton(Locale.L("Abrir perfil", "Open profile", "Abrir perfil"), true);
            _profileOpenButton.Margin = new Thickness(0, 0, 0, 6);
            _profileOpenButton.Click += delegate { OpenProfileFromCard(); };
            actions.Children.Add(_profileOpenButton);

            _profileRefreshButton = Palette.MakeButton(Locale.L("Atualizar", "Refresh", "Actualizar"), false);
            _profileRefreshButton.Margin = new Thickness(0);
            _profileRefreshButton.Click += delegate
            {
                if (!RobloxProfile.IsValidQuery(_profileQuery)) return;
                StartProfileLookup(_profileQuery, true);
            };
            actions.Children.Add(_profileRefreshButton);

            Grid.SetColumn(actions, 2);
            layout.Children.Add(actions);

            preview.Child = layout;
            body.Children.Add(preview);

            _profileStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.Normal);
            _profileStatus.Margin = new Thickness(0, 8, 0, 0);
            _profileStatus.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(_profileStatus);

            RenderProfileAccount(null, null);
            SetProfileStatus(Locale.L(
                "nenhum perfil salvo — digite seu usuário, ID ou link e clique em Salvar.",
                "no profile saved — type your username, ID or link and click Save.",
                "ningún perfil guardado — escribe tu usuario, ID o enlace y haz clic en Guardar."), false);
            UpdateProfileButtons();

            return Section(IconPerson,
                Locale.L("MEU PERFIL ROBLOX", "MY ROBLOX PROFILE", "MI PERFIL DE ROBLOX"),
                Locale.L("seu avatar e nome na página inicial e aqui",
                    "your avatar and name on the home page and here",
                    "tu avatar y nombre en la página de inicio y aquí"),
                body);
        }

        private void SyncProfileCard()
        {
            if (_profileInput == null || _profileSyncingInput) return;

            string saved = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);

            if (!_profileInput.IsKeyboardFocused)
            {
                string typed = RobloxProfile.NormalizeInput(_profileInput.Text);
                if (!string.Equals(typed, saved, StringComparison.OrdinalIgnoreCase))
                {
                    _profileSyncingInput = true;
                    try { _profileInput.Text = saved; }
                    finally { _profileSyncingInput = false; }
                }
            }

            UpdateProfileButtons();
            if (string.Equals(saved, _profileQuery, StringComparison.OrdinalIgnoreCase)) return;

            _profileQuery = saved;
            _profileBusy = false;
            _profileVersion++;

            if (!RobloxProfile.IsValidQuery(saved))
            {
                RenderProfileAccount(null, null);
                SetProfileStatus(Locale.L(
                    "nenhum perfil salvo — digite seu usuário, ID ou link e clique em Salvar.",
                    "no profile saved — type your username, ID or link and click Save.",
                    "ningún perfil guardado — escribe tu usuario, ID o enlace y haz clic en Guardar."), false);
                UpdateProfileButtons();
                return;
            }

            StartProfileLookup(saved, false);
        }

        private void SaveProfile()
        {
            if (_profileInput == null) return;

            string raw = (_profileInput.Text ?? string.Empty).Trim();
            string query = RobloxProfile.NormalizeInput(raw);
            if (raw.Length > 0 && !RobloxProfile.IsValidQuery(query))
            {
                SetProfileStatus(Locale.L(
                    "isso não parece um usuário, ID ou link do Roblox",
                    "that does not look like a Roblox user, ID or link",
                    "eso no parece un usuario, ID o enlace de Roblox"), true);
                return;
            }

            _profileSyncingInput = true;
            try { _profileInput.Text = query; }
            finally { _profileSyncingInput = false; }

            string previous = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);
            if (string.Equals(previous, query, StringComparison.OrdinalIgnoreCase))
            {
                // Same account: act as a refresh instead of a no-op Save.
                if (RobloxProfile.IsValidQuery(query)) StartProfileLookup(query, true);
                else SyncProfileCard();
                return;
            }

            _state.Settings.RobloxProfileQuery = query;
            _state.Settings.Save();
            _state.Log("INFO", query.Length == 0
                ? Locale.L("perfil Roblox: removido", "Roblox profile: cleared", "perfil de Roblox: eliminado")
                : Locale.L("perfil Roblox: ", "Roblox profile: ", "perfil de Roblox: ") + query);

            if (_profileChanged != null)
            {
                try { _profileChanged(); }
                catch (Exception) { }
            }
            SyncProfileCard();
        }

        private void OpenProfileFromCard()
        {
            string saved = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);
            string typed = _profileInput != null ? RobloxProfile.NormalizeInput(_profileInput.Text) : string.Empty;
            string target = RobloxProfile.IsValidQuery(saved) ? saved : typed;

            string error;
            if (!RobloxProfile.OpenProfile(target, out error)) SetProfileStatus(error, true);
        }

        private void StartProfileLookup(string query, bool force)
        {
            query = RobloxProfile.NormalizeInput(query);
            if (!RobloxProfile.IsValidQuery(query)) return;

            _profileQuery = query;
            _profileBusy = true;
            int version = ++_profileVersion;
            UpdateProfileButtons();
            RenderProfileAccount(null, null);
            SetProfileStatus(Locale.L("consultando o Roblox…", "looking up Roblox…", "consultando a Roblox…"), false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                RobloxProfileResult result = null;
                try { result = RobloxProfile.Lookup(query, force); }
                catch (Exception ex)
                {
                    result = new RobloxProfileResult();
                    result.Error = ex.Message;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate { ApplyProfileLookup(query, version, result); }));
                }
                catch (Exception)
                {
                    // Window already closed.
                }
            });
        }

        private void ApplyProfileLookup(string query, int version, RobloxProfileResult result)
        {
            if (version != _profileVersion) return;
            _profileBusy = false;

            string saved = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);
            if (!string.Equals(query, saved, StringComparison.OrdinalIgnoreCase))
            {
                _profileQuery = string.Empty;
                if (!RobloxProfile.IsValidQuery(saved))
                {
                    RenderProfileAccount(null, null);
                    SetProfileStatus(Locale.L(
                        "nenhum perfil salvo — digite seu usuário, ID ou link e clique em Salvar.",
                        "no profile saved — type your username, ID or link and click Save.",
                        "ningún perfil guardado — escribe tu usuario, ID o enlace y haz clic en Guardar."), false);
                    UpdateProfileButtons();
                    return;
                }
                SyncProfileCard();
                return;
            }

            if (result == null || result.Account == null)
            {
                RenderProfileAccount(null, null);
                string error = result == null || string.IsNullOrEmpty(result.Error)
                    ? Locale.L("não foi possível consultar a conta", "could not look up the account",
                        "no se pudo consultar la cuenta")
                    : result.Error;
                SetProfileStatus(error, true);
                UpdateProfileButtons();
                return;
            }

            RenderProfileAccount(result.Account, result.Avatar);
            if (!string.IsNullOrEmpty(result.Error))
            {
                SetProfileStatus((result.FromCache
                        ? Locale.L("sem conexão; mostrando os dados salvos: ",
                            "offline; showing saved data: ", "sin conexión; mostrando los datos guardados: ")
                        : string.Empty) + result.Error, true);
            }
            else
            {
                SetProfileStatus(Locale.L("perfil atualizado", "profile up to date", "perfil actualizado"), false);
            }
            UpdateProfileButtons();
        }

        private void RenderProfileAccount(RobloxAccount account, byte[] avatar)
        {
            if (_profileName == null) return;

            if (account == null)
            {
                _profileImage.Source = null;
                _profileImage.Visibility = Visibility.Collapsed;
                _profileInitial.Text = "?";
                _profileInitial.Visibility = Visibility.Visible;
                _profileName.Text = _profileQuery.Length > 0
                    ? _profileQuery
                    : Locale.L("Nenhum perfil salvo", "No profile saved", "Ningún perfil guardado");
                _profileUser.Text = string.Empty;
                _profileUser.Visibility = Visibility.Collapsed;
                _profileVerified.Visibility = Visibility.Collapsed;
                _profileSub.Text = string.Empty;
                return;
            }

            _profileImage.Source = Palette.LoadImageBytes(avatar);
            bool hasAvatar = _profileImage.Source != null;
            _profileImage.Visibility = hasAvatar ? Visibility.Visible : Visibility.Collapsed;
            _profileInitial.Text = account.Username.Substring(0, 1).ToUpperInvariant();
            _profileInitial.Visibility = hasAvatar ? Visibility.Collapsed : Visibility.Visible;

            _profileName.Text = account.DisplayName;
            _profileUser.Text = "@" + account.Username + "  ·  ID " +
                account.Id.ToString(CultureInfo.InvariantCulture);
            _profileUser.Visibility = Visibility.Visible;
            _profileVerified.Visibility = account.Verified ? Visibility.Visible : Visibility.Collapsed;

            string sub = account.Created != DateTime.MinValue
                ? Locale.L("conta criada em ", "account created ", "cuenta creada ") +
                  account.Created.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : string.Empty;
            if (account.Banned)
            {
                string banned = Locale.L("conta banida", "account banned", "cuenta baneada");
                sub = sub.Length > 0 ? sub + "  ·  " + banned : banned;
            }
            _profileSub.Text = sub;
        }

        private void SetProfileStatus(string text, bool warn)
        {
            if (_profileStatus == null) return;
            _profileStatus.Text = text ?? string.Empty;
            _profileStatus.Foreground = warn ? Palette.Amber : Palette.Muted;
        }

        private void UpdateProfileButtons()
        {
            if (_profileInput == null) return;

            string saved = RobloxProfile.NormalizeInput(_state.Settings.RobloxProfileQuery);
            bool hasSaved = RobloxProfile.IsValidQuery(saved);
            string raw = (_profileInput.Text ?? string.Empty).Trim();
            string typed = RobloxProfile.NormalizeInput(raw);
            bool typedValid = RobloxProfile.IsValidQuery(typed);

            if (_profileSaveButton != null)
            {
                bool canSave = raw.Length == 0
                    ? RobloxProfile.NormalizeInput(saved).Length > 0
                    : typedValid;
                _profileSaveButton.IsEnabled = canSave;
            }
            if (_profileOpenButton != null)
                _profileOpenButton.IsEnabled = hasSaved || typedValid;
            if (_profileRefreshButton != null)
                _profileRefreshButton.IsEnabled = hasSaved && !_profileBusy;
        }

        private UIElement ApplyCard()
        {
            StackPanel body = new StackPanel();

            TextBlock hint = Palette.Label(Locale.L(
                "Quando ligado, a página Presets mostra só os presets da BR e a página " +
                "FastFlags fica sem adicionar, importar ou editar valores; apenas as flags " +
                "desses presets são aplicadas (o framecap da página Início continua livre), e " +
                "as demais são ignoradas na aplicação e no ClientAppSettings.",
                "When on, the Presets page shows only the BR presets and the FastFlags page " +
                "can no longer add, import or edit values; only flags from those presets are " +
                "applied (the framecap on the Home page stays free), and the rest are ignored " +
                "when applying and in ClientAppSettings.",
                "Cuando está activado, la página Presets muestra solo los presets de BR y la " +
                "página FastFlags ya no permite agregar, importar ni editar valores; solo se " +
                "aplican las flags de esos presets (el framecap de la página Inicio sigue " +
                "libre) y las demás se ignoran al aplicar y en ClientAppSettings."),
                10.5, Palette.Muted, FontWeights.Normal);

            _presetOnlyToggle = new ToggleSwitch(_state.Settings.PresetOnly);
            _presetOnlyToggle.Changed += delegate
            {
                if (_syncingToggles) return;
                if (_presetOnlyAccent != null) _presetOnlyAccent.Paint(_presetOnlyToggle.IsOn);
                _state.Settings.PresetOnly = _presetOnlyToggle.IsOn;
                _state.Settings.Save();
                _state.RefreshViews();

                int presets = Library.Presets().Length;
                if (_presetOnlyToggle.IsOn)
                {
                    _state.Log("INFO", Locale.L(
                        "modo presets ATIVADO: só flags de preset serão " +
                        "aplicadas; editar valores, adicionar e importar bloqueados; framecap livre",
                        "presets mode ON: only preset flags will be " +
                        "applied; editing values, adding and importing are blocked; framecap stays free",
                        "modo presets ACTIVADO: solo se aplicarán flags de preset; " +
                        "editar valores, agregar e importar quedan bloqueados; framecap libre"));
                    if (presets == 0)
                        _state.Log("WARN", Locale.L(
                            "modo presets: nenhum preset salvo; carregue ou " +
                            "salve um preset antes de aplicar",
                            "presets mode: no saved preset; load or " +
                            "save a preset before applying",
                            "modo presets: ningún preset guardado; carga o " +
                            "guarda un preset antes de aplicar"));
                }
                else
                {
                    _state.Log("INFO", Locale.L(
                        "modo presets DESATIVADO: todas as flags marcadas " +
                        "podem ser aplicadas; adicionar e importar liberados",
                        "presets mode OFF: all checked flags " +
                        "can be applied; adding and importing enabled",
                        "modo presets DESACTIVADO: todas las flags marcadas " +
                        "se pueden aplicar; agregar e importar habilitados"));
                }
            };

            ToggleAccent accent;
            Grid row = ToggleRow(Locale.L(
                "Modo preset BR", "BR preset mode", "Modo preset BR"),
                hint, _presetOnlyToggle, out accent);
            _presetOnlyAccent = accent;
            body.Children.Add(ToggleTile(row, new Thickness(0)));

            return Section(IconSliders, Locale.L("APLICAÇÃO", "APPLICATION", "APLICACIÓN"),
                Locale.L("controle o que entra no Roblox e no ClientAppSettings",
                    "control what goes into Roblox and ClientAppSettings",
                    "controla lo que entra en Roblox y en ClientAppSettings"), body);
        }

        private UIElement PerformanceCard()
        {
            StackPanel body = new StackPanel();

            TextBlock hint = Palette.Label(Locale.L(
                "Prioriza os FPS no Roblox com um clique. Tudo é reversível: ao desligar ou fechar, o app restaura o que mudou.",
                "Prioritizes FPS in Roblox with one click. Everything is reversible: when you turn it off or close the app, it restores what changed.",
                "Prioriza los FPS en Roblox con un clic. Todo es reversible: al desactivarlo o cerrar, la app restaura lo que cambió."),
                10.5, Palette.Muted, FontWeights.Normal);

            _performanceToggle = new ToggleSwitch(_state.Settings.Optimize);
            _performanceToggle.Changed += delegate
            {
                if (_syncingToggles) return;
                if (_performanceAccent != null) _performanceAccent.Paint(_performanceToggle.IsOn);
                _state.SetOptimize(_performanceToggle.IsOn);
                if (_visualChanged != null) _visualChanged();
                Refresh();
            };

            ToggleAccent perfAccent;
            Grid row = ToggleRow(Locale.L(
                "Modo Desempenho (FPS máximo)", "Performance Mode (max FPS)", "Modo Rendimiento (FPS máximo)"),
                hint, _performanceToggle, out perfAccent);
            _performanceAccent = perfAccent;
            body.Children.Add(ToggleTile(row, new Thickness(0, 0, 0, 8)));

            TextBlock lowHint = Palette.Label(Locale.L(
                "Com o Modo Desempenho ligado, o Roblox renderiza na resolução escolhida abaixo e a imagem é ampliada para cobrir a tela inteira, sem bordas: menos pixels renderizados, mais FPS, imagem um pouco serrilhada. O Windows continua na resolução normal, nenhuma FastFlag é usada e o mouse mantém a mesma sensibilidade da tela cheia normal. Se outra janela sempre no topo (como o overlay do Discord) cobrir o jogo, a baixa resolução pausa e o Roblox fica em tela cheia sem bordas até ela sumir.",
                "While Performance Mode is on, Roblox renders at the resolution chosen below and the image is scaled up to cover the whole screen, borderless: fewer rendered pixels, more FPS, slightly jagged image. Windows stays at its normal resolution, no FastFlag is used and the mouse keeps the same sensitivity as normal fullscreen. If another always-on-top window (such as the Discord overlay) covers the game, low resolution pauses and Roblox stays borderless fullscreen until it goes away.",
                "Con el Modo Rendimiento activado, Roblox renderiza en la resolución elegida abajo y la imagen se amplía para cubrir toda la pantalla, sin bordes: menos píxeles renderizados, más FPS, imagen algo dentada. Windows sigue en su resolución normal, no se usa ninguna FastFlag y el mouse mantiene la misma sensibilidad que a pantalla completa normal. Si otra ventana siempre encima (como el overlay de Discord) cubre el juego, la baja resolución se pausa y Roblox queda en pantalla completa sin bordes hasta que desaparezca."),
                10.5, Palette.Muted, FontWeights.Normal);
            lowHint.TextWrapping = TextWrapping.Wrap;

            StackPanel lowPick = new StackPanel();
            lowPick.Orientation = Orientation.Horizontal;
            lowPick.Margin = new Thickness(0, 6, 0, 0);
            TextBlock lowPickLabel = Palette.Label(Locale.L(
                "Resolução interna do Roblox:",
                "Roblox internal resolution:",
                "Resolución interna de Roblox:"), 10.5, Palette.Muted, FontWeights.Normal);
            lowPickLabel.VerticalAlignment = VerticalAlignment.Center;
            lowPickLabel.Margin = new Thickness(0, 0, 8, 0);
            lowPick.Children.Add(lowPickLabel);

            _lowResResolutionCombo = Palette.MakeCombo();
            for (int i = 0; i < LowResResolutionKeys.Length; i++)
                _lowResResolutionCombo.Items.Add(LowResResolutionLabel(LowResResolutionKeys[i]));
            _updatingLowResCombo = true;
            _lowResResolutionCombo.SelectedIndex = LowResResolutionIndex(_state.Settings.RobloxLowResResolution);
            _lowResResolutionCombo.IsEnabled = _state.Settings.Optimize && _state.Settings.RobloxLowRes;
            _updatingLowResCombo = false;
            _lowResResolutionCombo.MinWidth = 220;
            _lowResResolutionCombo.SelectionChanged += delegate
            {
                if (_updatingLowResCombo) return;
                int index = _lowResResolutionCombo.SelectedIndex;
                if (index < 0 || index >= LowResResolutionKeys.Length) return;
                _state.SetRobloxLowResResolution(LowResResolutionKeys[index]);
                Refresh();
            };
            lowPick.Children.Add(_lowResResolutionCombo);

            // The combo lives under the hint inside the same row, so it moves
            // with the text when the tile narrows in vertical layout.
            StackPanel lowText = new StackPanel();
            lowText.Children.Add(lowHint);
            lowText.Children.Add(lowPick);

            _robloxLowResToggle = new ToggleSwitch(_state.Settings.RobloxLowRes);
            _robloxLowResToggle.Changed += delegate
            {
                if (_syncingToggles) return;
                if (_lowResAccent != null) _lowResAccent.Paint(_robloxLowResToggle.IsOn);
                _state.SetRobloxLowRes(_robloxLowResToggle.IsOn);
                Refresh();
            };

            ToggleAccent lowAccent;
            Grid lowRow = ToggleRow(Locale.L(
                "Resolução só no Roblox: baixa resolução em tela cheia",
                "Roblox-only resolution: low-res fullscreen",
                "Resolución solo en Roblox: baja resolución a pantalla completa"),
                lowText, _robloxLowResToggle, out lowAccent);
            _lowResAccent = lowAccent;
            body.Children.Add(ToggleTile(lowRow, new Thickness(0)));

            return Section(IconBolt, Locale.L("DESEMPENHO", "PERFORMANCE", "RENDIMIENTO"),
                Locale.L("priorize os FPS com um clique (reversível)",
                    "prioritize FPS with one click (reversible)",
                    "prioriza los FPS con un clic (reversible)"), body);
        }
        private UIElement DiscordCard()
        {
            StackPanel body = new StackPanel();

            TextBlock hint = Palette.Label(Locale.L(
                "Mostra \"BRstrap\" no seu perfil enquanto o app estiver aberto. " +
                "O Discord vê só a contagem de flags; a lista completa fica na página FastFlags.",
                "Shows \"BRstrap\" on your profile while the app is open. " +
                "Discord only sees the flag count; the full list is on the FastFlags page.",
                "Muestra \"BRstrap\" en tu perfil mientras la app está abierta. " +
                "Discord solo ve el conteo de flags; la lista completa está en la página FastFlags."),
                10.5, Palette.Muted, FontWeights.Normal);

            _discordToggle = new ToggleSwitch(_state.Settings.DiscordPresence);
            _discordToggle.Changed += delegate
            {
                if (_syncingToggles) return;
                if (_discordAccent != null) _discordAccent.Paint(_discordToggle.IsOn);
                _state.Settings.DiscordPresence = _discordToggle.IsOn;
                _state.Settings.Save();
                if (_presenceChanged != null) _presenceChanged();

                _state.Log("INFO", Locale.L("discord: atividade ", "discord: activity ", "discord: actividad ") +
                    (_discordToggle.IsOn
                        ? Locale.L("ligada", "on", "activada")
                        : Locale.L("desligada", "off", "desactivada")));
            };

            ToggleAccent accent;
            Grid row = ToggleRow(Locale.L(
                "Atividade no Discord", "Discord Activity", "Actividad en Discord"),
                hint, _discordToggle, out accent);
            _discordAccent = accent;
            body.Children.Add(ToggleTile(row, new Thickness(0)));

            return Section(IconChat, "DISCORD",
                Locale.L("ícone e status no perfil do Discord",
                    "icon and status on your Discord profile",
                    "icono y estado en tu perfil de Discord"), body);
        }

        private UIElement ProfileCard()
        {
            StackPanel body = new StackPanel();

            TextBlock hint = Palette.Label(Locale.L(
                "Exporta/importa um perfil completo (flags, configurações, preset ativo e frame cap) em um único JSON. " +
                "Copiar diagnóstico inclui versão, Roblox, offsets e erros recentes (sem dados pessoais).",
                "Exports/imports a full profile (flags, settings, active preset and frame cap) in a single JSON. " +
                "Copy diagnostics includes version, Roblox, offsets and recent errors (no personal data).",
                "Exporta/importa un perfil completo (flags, configuración, preset activo y frame cap) en un solo JSON. " +
                "Copiar diagnóstico incluye versión, Roblox, offsets y errores recientes (sin datos personales)."),
                10.5, Palette.Muted, FontWeights.Normal);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 0, 0, 10);
            body.Children.Add(hint);

            WrapPanel actions = new WrapPanel();
            actions.Margin = new Thickness(0, 0, 0, 0);

            Button export = Palette.MakeButton(Locale.L(
                "Exportar perfil (.json)", "Export profile (.json)", "Exportar perfil (.json)"), false);
            export.Margin = new Thickness(0, 0, 8, 8);
            export.Click += delegate { ExportProfile(); };
            actions.Children.Add(export);

            Button import = Palette.MakeButton(Locale.L(
                "Importar perfil (.json)", "Import profile (.json)", "Importar perfil (.json)"), false);
            import.Margin = new Thickness(0, 0, 8, 8);
            import.Click += delegate { ImportProfile(); };
            actions.Children.Add(import);

            Button diag = Palette.MakeButton(Locale.L(
                "Copiar diagnóstico", "Copy diagnostics", "Copiar diagnóstico"), true);
            diag.Margin = new Thickness(0, 0, 8, 8);
            diag.Click += delegate { CopyDiagnostics(); };
            actions.Children.Add(diag);

            body.Children.Add(actions);
            return Section(IconSave, Locale.L("PERFIL / DIAGNÓSTICO", "PROFILE / DIAGNOSTICS", "PERFIL / DIAGNÓSTICO"),
                Locale.L("backup rápido do seu setup e texto pronto para suporte",
                    "quick backup of your setup and ready-to-send support text",
                    "backup rápido de tu configuración y texto listo para soporte"), body);
        }

        private void ExportProfile()
        {
            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog();
            dialog.Title = Locale.L("Exportar perfil BRstrap", "Export BRstrap profile", "Exportar perfil BRstrap");
            dialog.Filter = "JSON (*.json)|*.json";
            dialog.FileName = "brstrap-profile.json";
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            try
            {
                File.WriteAllText(dialog.FileName, Json.Write(_state.ExportProfile(), true));
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("não exportou perfil: ", "did not export profile: ", "no se exportó el perfil: ") + ex.Message);
                return;
            }

            _state.Log("OK", Locale.L("perfil exportado: ", "profile exported: ", "perfil exportado: ") + Path.GetFileName(dialog.FileName));
        }

        private void ImportProfile()
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.Title = Locale.L("Importar perfil BRstrap", "Import BRstrap profile", "Importar perfil BRstrap");
            dialog.Filter = Locale.L("JSON (*.json)|*.json|Todos (*.*)|*.*",
                "JSON (*.json)|*.json|All (*.*)|*.*",
                "JSON (*.json)|*.json|Todos (*.*)|*.*");
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            string text;
            try
            {
                text = File.ReadAllText(dialog.FileName);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("não leu perfil: ", "could not read profile: ", "no se leyó el perfil: ") + ex.Message);
                return;
            }

            string error;
            int imported = _state.ImportProfile(text, out error);
            if (!string.IsNullOrEmpty(error))
            {
                _state.Log("WARN", Locale.L("perfil inválido: ", "invalid profile: ", "perfil no válido: ") + error);
                MessageBox.Show(Window.GetWindow(this), error,
                    Locale.L("Importar perfil", "Import profile", "Importar perfil"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ApplyImportedProfileSettings();
            _state.Log("OK", Locale.L("perfil importado: ", "profile imported: ", "perfil importado: ") +
                imported + " flags (" + Path.GetFileName(dialog.FileName) + ")");
            Refresh();
        }

        private void CopyDiagnostics()
        {
            string text = _state.BuildDiagnosticsText();
            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("não copiou diagnóstico: ",
                    "could not copy diagnostics: ", "no se copió el diagnóstico: ") + ex.Message);
                return;
            }

            _state.Log("OK", Locale.L("diagnóstico copiado para a área de transferência",
                "diagnostics copied to clipboard",
                "diagnóstico copiado al portapapeles"));
        }

        private void ApplyImportedProfileSettings()
        {
            try
            {
                string accent = _state.Settings.AccentColor;
                if (string.IsNullOrEmpty(accent)) Palette.ResetAccent();
                else Palette.ApplyAccent(accent);

                string secondary = _state.Settings.SecondaryColor;
                if (string.IsNullOrEmpty(secondary)) Palette.ResetSecondary();
                else Palette.ApplySecondary(secondary);

                string surface = _state.Settings.SurfaceColor;
                if (string.IsNullOrEmpty(surface)) Palette.ResetSurface();
                else Palette.ApplySurface(surface);
            }
            catch (Exception) { }

            try
            {
                if (_visualChanged != null) _visualChanged();
            }
            catch (Exception) { }

            try
            {
                if (_presenceChanged != null) _presenceChanged();
            }
            catch (Exception) { }
        }

        private UIElement BackupCard()
        {
            StackPanel body = new StackPanel();
            body.Orientation = Orientation.Horizontal;

            Button save = Palette.MakeButton(Locale.L(
                "Salvar backup agora", "Save backup now", "Guardar copia ahora"), true);
            save.Click += delegate
            {
                List<string> errors;
                string folder = ClientSettings.SaveBackup(out errors);
                for (int i = 0; i < errors.Count; i++) _state.Log("WARN", errors[i]);
                if (folder.Length > 0)
                {
                    _state.Log("OK", Locale.L("backup salvo: ", "backup saved: ", "copia guardada: ") + folder);
                    MessageBox.Show(Window.GetWindow(this),
                        Locale.L("Backup salvo em:\n\n", "Backup saved to:\n\n", "Copia guardada en:\n\n") + folder,
                        Locale.L("Backup salvo", "Backup saved", "Copia guardada"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    string why = errors.Count > 0 ? errors[0] : Locale.L(
                        "nada foi salvo", "nothing was saved", "no se guardó nada");
                    _state.Log("WARN", Locale.L("backup não salvo: ", "backup not saved: ", "copia no guardada: ") + why);
                    MessageBox.Show(Window.GetWindow(this),
                        Locale.L("Não foi possível salvar o backup:\n\n", "Could not save the backup:\n\n",
                            "No se pudo guardar la copia:\n\n") + why,
                        Locale.L("Backup não salvo", "Backup not saved", "Copia no guardada"),
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            body.Children.Add(save);

            Button open = Palette.MakeButton(Locale.L("Abrir backups", "Open backups", "Abrir backups"), false);
            open.Click += delegate { Open(ClientSettings.BackupDir); };
            body.Children.Add(open);

            Button data = Palette.MakeButton(Locale.L(
                "Abrir pasta de dados", "Open data folder", "Abrir carpeta de datos"), false);
            data.Click += delegate { Open(ClientSettings.AppDir); };
            body.Children.Add(data);

            return Section(IconArchive, Locale.L("BACKUP", "BACKUP", "BACKUP"),
                Locale.L("só salvar cópias, sem restaurar pela interface: um conjunto por gravação, com manifest",
                    "only saves copies, no restore in the interface: one set per write, with manifest",
                    "solo guarda copias, sin restaurar en la interfaz: un conjunto por escritura, con manifest"), body);
        }

        private UIElement CatalogCard()
        {
            StackPanel body = new StackPanel();

            Border sourceBox = new Border();
            sourceBox.Background = Palette.PanelAlt;
            sourceBox.BorderBrush = Palette.Line;
            sourceBox.BorderThickness = new Thickness(1);
            sourceBox.CornerRadius = new CornerRadius(6);
            sourceBox.Padding = new Thickness(10, 7, 10, 7);

            StackPanel sourceBody = new StackPanel();
            sourceBody.Children.Add(Palette.Label(Locale.L(
                "ARQUIVO DO CATÁLOGO", "CATALOG FILE", "ARCHIVO DEL CATÁLOGO"), 8.5,
                Palette.Muted, FontWeights.SemiBold));

            TextBlock source = Palette.Label(_state.Catalog.Source, 10.5, Palette.Text,
                FontWeights.Normal);
            source.FontFamily = Palette.Mono;
            source.TextTrimming = TextTrimming.CharacterEllipsis;
            source.Margin = new Thickness(0, 4, 0, 0);
            sourceBody.Children.Add(source);

            sourceBox.Child = sourceBody;
            body.Children.Add(sourceBox);

            StackPanel meta = new StackPanel();
            meta.Orientation = Orientation.Horizontal;
            meta.Margin = new Thickness(0, 9, 0, 10);

            Border count = Palette.Chip(
                _state.Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) + " flags",
                Palette.AccentInk);
            count.VerticalAlignment = VerticalAlignment.Center;
            meta.Children.Add(count);

            TextBlock origin = Palette.Label(
                _state.Catalog.External
                    ? Locale.L("arquivo externo", "external file", "archivo externo")
                    : Locale.L("embutido no exe", "embedded in the exe", "integrado en el exe"),
                10.5, Palette.Muted, FontWeights.Normal);
            origin.Margin = new Thickness(8, 0, 0, 0);
            meta.Children.Add(origin);
            body.Children.Add(meta);

            Button open = Palette.MakeButton(Locale.L(
                "Abrir pasta do catálogo", "Open catalog folder", "Abrir carpeta del catálogo"), false);
            open.HorizontalAlignment = HorizontalAlignment.Left;
            open.Click += delegate
            {
                string folder = _state.Catalog.External
                    ? Path.GetDirectoryName(_state.Catalog.Source)
                    : AppDomain.CurrentDomain.BaseDirectory;
                Open(folder);
            };
            body.Children.Add(open);

            return Section(IconBook, Locale.L("CATÁLOGO", "CATALOG", "CATÁLOGO"),
                Locale.L("o offsets.json que veio junto; nada inventado",
                    "the offsets.json that shipped with it; nothing made up",
                    "el offsets.json que viene incluido; nada inventado"), body);
        }

        private UIElement AboutCard()
        {
            StackPanel body = new StackPanel();

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;

            Border logoBox = new Border();
            logoBox.Width = 46;
            logoBox.Height = 46;
            logoBox.CornerRadius = new CornerRadius(12);
            logoBox.Background = Palette.BrandTile;
            logoBox.BorderBrush = Palette.Line;
            logoBox.BorderThickness = new Thickness(1);
            logoBox.VerticalAlignment = VerticalAlignment.Center;

            Image mark = new Image();
            mark.Source = AppIcon.Mark();
            mark.Width = 26;
            mark.Height = 26;
            mark.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);
            logoBox.Child = mark;
            brand.Children.Add(logoBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(12, 0, 0, 0);

            TextBlock wordmark = Palette.Label("BRstrap", 24, Palette.Text, FontWeights.Bold);
            wordmark.FontFamily = Palette.Display;
            words.Children.Add(wordmark);

            TextBlock name = Palette.Label(Locale.L("versão ", "version ", "versión ") + AppIcon.Version,
                11, Palette.Muted, FontWeights.SemiBold);
            name.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(name);
            brand.Children.Add(words);
            body.Children.Add(brand);

            Border divider = Palette.Divider();
            divider.Margin = new Thickness(0, 13, 0, 11);
            body.Children.Add(divider);

            TextBlock author = Palette.Label(Locale.L(
                "projeto e interface: S7HU", "design and interface: S7HU", "diseño e interfaz: S7HU"), 10.5,
                Palette.Muted, FontWeights.SemiBold);
            body.Children.Add(author);

            TextBlock line = Palette.Label(Locale.L(
                "FastFlags e desempenho · .NET Framework 4.8 · WPF",
                "FastFlags and performance · .NET Framework 4.8 · WPF",
                "FastFlags y rendimiento · .NET Framework 4.8 · WPF"),
                10.5, Palette.Muted, FontWeights.Normal);
            line.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(line);

            return Section(IconPerson, Locale.L("SOBRE", "ABOUT", "ACERCA DE"), string.Empty, body);
        }

        private void Open(string path)
        {
            try
            {
                if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("não abriu a pasta: ",
                    "could not open the folder: ", "no se abrió la carpeta: ") + ex.Message);
            }
        }
    }
}
