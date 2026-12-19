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
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class SettingsView : Grid
    {
        private readonly AppState _state;
        private readonly Action _presenceChanged;
        private readonly Action _visualChanged;
        private ToggleSwitch _presetOnlyToggle;
        private ToggleSwitch _discordToggle;
        private bool _syncingToggles;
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

        private const string IconSliders =
            "M4 6 H20 V8 H4 Z M4 16 H20 V18 H4 Z M9 4 V10 H11 V4 Z M14 14 V20 H16 V14 Z";
        private const string IconBolt = "M13 2 L4 14 H11 L10 22 L20 9 H13 Z";
        private const string IconChat = "M4 5 H20 V16 H12 L7 20 V16 H4 Z";
        private const string IconFolder = "M3 6 H9 L11 9 H21 V19 H3 Z";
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
        private DateTime _lastFetchAttempt = DateTime.MinValue;
        private bool _pendingRobloxUpdateFocus;

        public SettingsView(AppState state, Action presenceChanged, Action visualChanged)
        {
            _state = state;
            _presenceChanged = presenceChanged;
            _visualChanged = visualChanged;

            _versionCombo = Palette.MakeCombo();
            _versionCombo.SelectionChanged += delegate
            {
                if (_updatingCombo) return;
                _versionInputDirty = false;
                SyncInputToSelection();
                UpdateInstallButton();
            };

            _versionInput = Palette.MakeField(
                "Ou digite version-<hash> ou a versão, ex.: 0.748.0.7481526");
            _versionInput.FontFamily = Palette.Mono;
            _versionInput.FontSize = 11.5;
            _versionInput.TextChanged += delegate
            {
                if (_updatingInput) return;
                _versionInputDirty = _versionInput.Text.Length > 0;
                UpdateInstallButton();
            };

            _versionPreview = Palette.Label(string.Empty, 9.5, Palette.Muted, FontWeights.Normal);
            _versionPreview.TextWrapping = TextWrapping.Wrap;

            _versionStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.Normal);
            _versionStatus.TextWrapping = TextWrapping.Wrap;

            _versionProgress = MakeProgressBar();

            _installButton = Palette.MakeButton("Instalar versão", true);
            _installButton.Padding = new Thickness(11, 5, 11, 5);
            _installButton.Click += delegate { InstallOrUseSelected(); };

            _refreshButton = Palette.MakeButton("Atualizar", false);
            _refreshButton.Padding = new Thickness(11, 5, 11, 5);
            _refreshButton.Click += delegate
            {
                Refresh();
                LoadVersions(true);
                _state.Log("INFO", "versões: consulta atualizada");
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
            stack.Children.Add(ApplyCard());
            stack.Children.Add(DiscordCard());
            stack.Children.Add(Section(IconFolder, "ONDE GRAVA",
                "merge em cada ClientAppSettings; o arquivo antigo vai para o backup", _paths));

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

        public void Refresh()
        {
            UpdateVersionSection();
            LoadVersions(false);
            RefreshChoiceLabels();
            UpdateInstallButton();

            if (_presetOnlyToggle != null || _discordToggle != null)
            {
                _syncingToggles = true;
                try
                {
                    if (_presetOnlyToggle != null) _presetOnlyToggle.IsOn = _state.Settings.PresetOnly;
                    if (_discordToggle != null) _discordToggle.IsOn = _state.Settings.DiscordPresence;
                }
                finally { _syncingToggles = false; }
            }

            _paths.Children.Clear();

            List<ClientTarget> targets = ClientSettings.Discover();
            for (int i = 0; i < targets.Count; i++)
                _paths.Children.Add(PathRow(targets[i].Label, targets[i].Path));

            if (targets.Count == 0)
                _paths.Children.Add(Palette.Label("nenhum ClientSettings encontrado",
                    11, Palette.Bad, FontWeights.Normal));
        }

        private UIElement BuildHeader()
        {
            // Hero band: a gradient wash keeps the title readable over the
            // wallpaper, matching the home page.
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
            markBox.Child = Palette.Icon(IconSliders, 19, Palette.Accent);
            left.Children.Add(markBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(12, 0, 0, 0);

            TextBlock title = Palette.Label("CONFIGURAÇÕES", 25, Palette.Text, FontWeights.Bold);
            title.FontFamily = Palette.Display;
            words.Children.Add(title);

            TextBlock sub = Palette.Label("versões do Roblox, aplicacao, caminhos, backups e catálogo",
                11.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(sub);
            left.Children.Add(words);
            header.Children.Add(left);

            Border pill = new Border();
            pill.Background = new SolidColorBrush(Color.FromArgb(160, 5, 5, 6));
            pill.BorderBrush = Palette.Line;
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(11, 4, 13, 4);
            pill.VerticalAlignment = VerticalAlignment.Center;

            StackPanel pillLine = new StackPanel();
            pillLine.Orientation = Orientation.Horizontal;

            Border dot = Palette.Dot(Palette.Accent, 6);
            dot.Margin = new Thickness(0, 0, 7, 0);
            pillLine.Children.Add(dot);
            pillLine.Children.Add(Palette.Label("salvo automaticamente", 10.5,
                Palette.Text, FontWeights.Normal));
            pill.Child = pillLine;

            Grid.SetColumn(pill, 1);
            header.Children.Add(pill);

            hero.Child = header;
            Palette.AddHeroSheen(hero, 5);
            return hero;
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
            _compatChip.Padding = new Thickness(9, 3, 9, 3);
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

            content.Children.Add(CardHead(IconBolt, "VERSÃO DO ROBLOX & COMPATIBILIDADE",
                null, actions));

            Grid boxes = new Grid();
            boxes.Margin = new Thickness(0, 12, 0, 0);
            boxes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            boxes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            boxes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border installed = VersionBox("VERSÃO INSTALADA NO PC", _installedValue, _installedSub);
            boxes.Children.Add(installed);

            Border offsets = VersionBox("VERSÃO DOS OFFSETS ATIVOS", _offsetsValue, _offsetsSub);
            Grid.SetColumn(offsets, 2);
            boxes.Children.Add(offsets);
            content.Children.Add(boxes);

            _versionHint.Margin = new Thickness(0, 10, 0, 0);
            _versionHint.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(_versionHint);

            TextBlock chooserLabel = Palette.Label("ESCOLHER VERSÃO DO ROBLOX", 8.5,
                Palette.Muted, FontWeights.SemiBold);
            chooserLabel.Margin = new Thickness(0, 12, 0, 5);
            content.Children.Add(chooserLabel);

            content.Children.Add(_versionCombo);

            _versionInput.Margin = new Thickness(0, 6, 0, 0);
            content.Children.Add(_versionInput);

            TextBlock chooserHint = Palette.Label(
                "As 4 versões mais recentes da CDN. Selecione para instalar ou usar uma " +
                "versão já instalada.", 9.5, Palette.Muted, FontWeights.Normal);
            chooserHint.Margin = new Thickness(0, 5, 0, 0);
            chooserHint.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(chooserHint);

            _versionPreview.Margin = new Thickness(0, 4, 0, 0);
            content.Children.Add(_versionPreview);

            StackPanel chooserActions = new StackPanel();
            chooserActions.Orientation = Orientation.Horizontal;
            chooserActions.Margin = new Thickness(0, 9, 0, 0);
            chooserActions.Children.Add(_installButton);
            content.Children.Add(chooserActions);

            _versionStatus.Margin = new Thickness(0, 7, 0, 0);
            content.Children.Add(_versionStatus);
            content.Children.Add(_versionProgress);

            TextBlock versionsLabel = Palette.Label("VERSÕES INSTALADAS", 8.5, Palette.Muted,
                FontWeights.SemiBold);
            versionsLabel.Margin = new Thickness(0, 12, 0, 5);
            content.Children.Add(versionsLabel);
            content.Children.Add(_versions);

            StackPanel footer = new StackPanel();
            footer.Orientation = Orientation.Horizontal;
            footer.Margin = new Thickness(0, 12, 0, 0);

            Button openVersions = Palette.MakeButton("Abrir pasta de versões", false);
            openVersions.Click += delegate
            {
                Open(Path.Combine(ClientSettings.RobloxRoot, "Versions"));
            };
            footer.Children.Add(openVersions);

            _fixButton = Palette.MakeButton("Corrigir offsets", false);
            _fixButton.Padding = new Thickness(11, 5, 11, 5);
            _fixButton.Click += delegate { FixOffsets(); };
            footer.Children.Add(_fixButton);
            content.Children.Add(footer);

            return SettingsCard(content);
        }

        private static Border VersionBox(string label, TextBlock value, TextBlock sub)
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.Label(label, 8.5, Palette.Muted, FontWeights.SemiBold));

            value.Margin = new Thickness(0, 7, 0, 0);
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(value);

            sub.Margin = new Thickness(0, 4, 0, 0);
            sub.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(sub);

            Border box = new Border();
            box.Background = Palette.PanelAlt;
            box.BorderBrush = Palette.Line;
            box.BorderThickness = new Thickness(1);
            box.CornerRadius = new CornerRadius(8);
            box.Padding = new Thickness(13, 11, 13, 11);
            box.Child = body;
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

            _installedValue.Text = installedVersion.Length > 0 ? installedVersion : "não encontrada";
            _installedValue.Foreground = active == null ? Palette.Bad : Palette.Text;

            if (active == null)
            {
                _installedSub.Text = "nenhuma pasta version-* com RobloxPlayerBeta.exe";
            }
            else
            {
                string source = preferredActive
                    ? "selecionada para o BRstrap"
                    : (preferredMissing
                        ? "preferida não instalada; usando a mais recente"
                        : "build mais recente");
                _installedSub.Text = source + " · " + installs.Count +
                    (installs.Count == 1 ? " versão instalada" : " versões instaladas");
            }

            _offsetsValue.Text = offsetsVersion.Length > 0
                ? offsetsVersion
                : (cacheExists ? "cache ilegível" : "sem cache");
            _offsetsValue.Foreground = offsetsVersion.Length > 0 ? Palette.Text : Palette.Muted;
            _offsetsSub.Text = offsetsVersion.Length > 0
                ? cached + " RVAs em cache"
                : (cacheExists
                    ? "o arquivo existe, mas não tem uma versão legível"
                    : "o cache é criado na primeira injeção");

            if (active == null)
            {
                SetCompat("ROBLOX NÃO INSTALADO", Palette.Bad);
                _versionHint.Text = "Instale o Roblox para o BRstrap localizar o build do cliente.";
                _versionHint.Foreground = Palette.Bad;
            }
            else if (!cacheExists)
            {
                SetCompat("SEM CACHE DE OFFSETS", Palette.Amber);
                _versionHint.Text = "A primeira injeção cria o cache de offsets a partir do build instalado.";
                _versionHint.Foreground = Palette.Muted;
            }
            else if (offsetsVersion.Length == 0)
            {
                SetCompat("CACHE ILEGÍVEL", Palette.Amber);
                _versionHint.Text = "O arquivo de offsets não tem uma versão legível. " +
                    "Use Corrigir offsets para apagá-lo; a próxima injeção recria o cache.";
                _versionHint.Foreground = Palette.Amber;
            }
            else if (SameVersion(installedVersion, offsetsVersion))
            {
                SetCompat("COMPATÍVEL", Palette.Good);
                _versionHint.Text = "Os offsets ativos foram gerados para o build instalado no PC.";
                _versionHint.Foreground = Palette.Muted;
            }
            else
            {
                SetCompat("OFFSETS DESATUALIZADOS", Palette.Amber);
                _versionHint.Text = "O cache ativo é de outro build. Use Corrigir offsets para apagá-lo; " +
                    "a próxima injeção recria o cache a partir da versão instalada.";
                _versionHint.Foreground = Palette.Amber;
            }

            if (preferredMissing)
            {
                _versionHint.Text = "A versão " + preferred + " não está mais instalada. " +
                    _versionHint.Text;
                _versionHint.Foreground = Palette.Amber;
            }

            if (_fixButton != null) _fixButton.IsEnabled = cacheExists;

            _versions.Children.Clear();
            if (installs.Count == 0)
            {
                _versions.Children.Add(Palette.Label("nenhuma versão do Roblox encontrada",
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
                row.Margin = new Thickness(0, 0, 0, 4);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock version = Palette.MonoLabel(name, 10.5, Palette.Text);
                version.TextTrimming = TextTrimming.CharacterEllipsis;
                row.Children.Add(version);

                StackPanel badges = new StackPanel();
                badges.Orientation = Orientation.Horizontal;
                badges.HorizontalAlignment = HorizontalAlignment.Right;

                if (isActive)
                    badges.Children.Add(Badge("ATIVA", Palette.Good));
                if (isNewest && !isActive)
                    badges.Children.Add(Badge("MAIS RECENTE", Palette.Accent));

                Grid.SetColumn(badges, 1);
                row.Children.Add(badges);

                if (!isActive)
                {
                    Button use = Palette.MakeButton("Usar", false);
                    use.Padding = new Thickness(8, 2, 8, 2);
                    use.FontSize = 10.5;
                    use.Margin = new Thickness(8, 0, 0, 0);
                    string folder = install.Name;
                    use.Click += delegate { UseVersion(folder); };
                    Grid.SetColumn(use, 2);
                    row.Children.Add(use);
                }

                _versions.Children.Add(row);
            }
        }

        // ---------- version chooser ----------

        private static readonly string[] InstallerHosts =
        {
            "https://setup.rbxcdn.com/",
            "https://setup-aws.rbxcdn.com/"
        };

        private static ProgressBar MakeProgressBar()
        {
            ProgressBar bar = new ProgressBar();
            bar.Height = 4;
            bar.Margin = new Thickness(0, 8, 0, 0);
            bar.Minimum = 0;
            bar.Maximum = 100;
            bar.Visibility = Visibility.Collapsed;
            bar.Foreground = Palette.Accent;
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

        public void FocusRobloxUpdate()
        {
            _pendingRobloxUpdateFocus = true;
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
            if (!_pendingRobloxUpdateFocus) return;
            if (_choices.Count == 0) return;

            ClientInstall active = RobloxClient.Newest();
            RobloxVersion target = null;

            for (int i = 0; i < _choices.Count; i++)
            {
                RobloxVersion item = _choices[i];
                if (item == null || string.IsNullOrEmpty(item.Guid)) continue;
                if (active != null && SameVersion(active.Name, item.Guid)) continue;
                target = item;
                break;
            }

            if (target == null) target = _choices[0];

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

            if (active != null && !SameVersion(active.Name, target.Guid))
            {
                _versionStatus.Text = "Atualizacao do Roblox disponivel: " + target.Guid +
                    " (" + (target.Version ?? "latest") + "). Instale/selecione para atualizar. " +
                    "O cache de offsets sera recriado automaticamente para o build instalado (compativel com a versao dos offsets).";
                _versionStatus.Foreground = Palette.Amber;
            }
            else if (active == null)
            {
                _versionStatus.Text = "Roblox nao instalado. Selecione uma versao para instalar.";
                _versionStatus.Foreground = Palette.Amber;
            }
            else
            {
                _versionStatus.Text = "Roblox ja esta na versao selecionada: " + target.Guid + ".";
                _versionStatus.Foreground = Palette.Good;
            }

            _pendingRobloxUpdateFocus = false;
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
                _versionStatus.Text = "Consultando as versões mais recentes da CDN do Roblox…";
                _versionStatus.Foreground = Palette.Muted;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                VersionCatalogResult fresh = VersionCatalog.Refresh(4);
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
                                ? "nenhuma versão retornada"
                                : fresh.Error;
                            _versionStatus.Text = "Não foi possível atualizar a lista de versões: " + message;
                            _versionStatus.Foreground = Palette.Amber;
                            _state.Log("WARN", "versões: " + message);
                        }

                        UpdateInstallButton();
                    }));
                }
                catch (Exception)
                {
                    // The window closed while the fetch was running.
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
                    ? "lista local"
                    : "lista local de " + result.FetchedAt.ToLocalTime()
                        .ToString("dd/MM 'às' HH:mm", CultureInfo.InvariantCulture);
                _versionStatus.Text = when + " · " + _choices.Count +
                    " versões · use Atualizar para consultar a CDN";
                _versionStatus.Foreground = Palette.Amber;
            }
            else
            {
                _versionStatus.Text = _choices.Count + " versões · " + result.Source +
                    " · " + result.FetchedAt.ToLocalTime()
                        .ToString("dd/MM 'às' HH:mm", CultureInfo.InvariantCulture);
                _versionStatus.Foreground = Palette.Muted;
            }

            UpdateInstallButton();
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
            if (item.Installed) label += "  ·  instalada";
            if (item.Active) label += "  ·  ativa";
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
                _installButton.Content = "Instalar versão";
                _installButton.IsEnabled = false;

                string typed = (_versionInput.Text ?? string.Empty).Trim();
                _versionPreview.Text = typed.Length > 0
                    ? "GUID inválido. Use version-<hash> (16 hex) ou uma versão da lista."
                    : string.Empty;
                return;
            }

            bool installed = RobloxClient.IsInstalled(choice.Guid);
            ClientInstall active = RobloxClient.Newest();
            bool isActive = active != null && SameVersion(active.Name, choice.Guid);

            _versionPreview.Text = isActive
                ? "Esta é a versão ativa no BRstrap."
                : (installed
                    ? "Pasta local encontrada; pode usar esta versão."
                    : "Ainda não instalada; o instalador será baixado da CDN.");

            if (isActive)
            {
                _installButton.Content = "Versão ativa";
                _installButton.IsEnabled = false;
            }
            else if (installed)
            {
                _installButton.Content = "Trocar versão";
                _installButton.IsEnabled = true;
            }
            else
            {
                _installButton.Content = "Instalar versão";
                _installButton.IsEnabled = true;
            }
        }

        private void UseVersion(string folder)
        {
            string normalized = RobloxClient.NormalizeVersion(folder);
            if (!RobloxClient.IsInstalled(normalized))
            {
                _versionStatus.Text = "A pasta " + normalized + " não está mais instalada.";
                _versionStatus.Foreground = Palette.Amber;
                return;
            }

            _state.Settings.PreferredVersion = normalized;
            _state.Settings.Save();
            RobloxClient.SetPreferred(normalized);
            _state.Log("OK", "versão: " + normalized + " selecionada para o BRstrap");

            Refresh();
            _versionStatus.Text = "BRstrap vai usar " + normalized +
                " ao abrir e aplicar no Roblox.";
            _versionStatus.Foreground = Palette.Good;
        }

        private void InstallOrUseSelected()
        {
            if (_installingVersion) return;

            RobloxVersion choice = ResolveChoice();
            if (choice == null)
            {
                _versionStatus.Text = "Digite um GUID version-<hash> válido ou escolha uma versão da lista.";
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
            if (RobloxClient.Running() > 0)
            {
                MessageBox.Show(
                    "Feche o Roblox antes de instalar ou trocar a versão.\n\n" +
                    "O instalador precisa gravar em %LOCALAPPDATA%\\Roblox\\Versions.",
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
                _versionStatus.Text = "Não foi possível preparar o download: " + ex.Message;
                _versionStatus.Foreground = Palette.Bad;
                _state.Log("WARN", "versões: " + ex.Message);
                return;
            }

            _pendingGuid = choice.Guid;
            _pendingVersion = choice.Version;
            _installerAttempt = 0;
            _installingVersion = true;
            _installButton.IsEnabled = false;
            _refreshButton.IsEnabled = false;
            _versionProgress.Visibility = Visibility.Visible;
            _versionProgress.Value = 0;
            _versionStatus.Text = "Baixando o instalador de " + choice.Version + "… 0%";
            _versionStatus.Foreground = Palette.Muted;
            _state.Log("INFO", "versão: baixando instalador " + choice.Guid);

            BeginDownload();
        }

        private void BeginDownload()
        {
            // The previous WebClient already raised its completion event; just
            // drop the reference and start the next host.
            _installerClient = null;

            string url = InstallerHosts[_installerAttempt] + _pendingGuid +
                "-RobloxPlayerInstaller.exe";

            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            WebClient client = new WebClient();
            client.Headers.Add("User-Agent", "BRstrap/2.0");
            client.DownloadProgressChanged += delegate(object sender, DownloadProgressChangedEventArgs e)
            {
                if (_closed) return;
                _versionProgress.Value = e.ProgressPercentage;
                _versionStatus.Text = "Baixando o instalador de " + _pendingVersion + "… " +
                    e.ProgressPercentage + "%";
            };
            client.DownloadFileCompleted += delegate(object sender, AsyncCompletedEventArgs e)
            {
                OnInstallerDownloaded(e);
            };

            _installerClient = client;
            try
            {
                client.DownloadFileAsync(new Uri(url), _installerPath);
            }
            catch (Exception ex)
            {
                OnInstallerDownloaded(new AsyncCompletedEventArgs(ex, false, null));
            }
        }

        private void OnInstallerDownloaded(AsyncCompletedEventArgs e)
        {
            if (_closed) return;

            if (e.Cancelled)
            {
                ResetInstall("Download do instalador cancelado.", Palette.Muted, "INFO");
                return;
            }

            if (e.Error != null)
            {
                if (_installerAttempt + 1 < InstallerHosts.Length)
                {
                    _installerAttempt++;
                    _state.Log("WARN", "versões: host do instalador falhou, tentando outro");
                    BeginDownload();
                    return;
                }

                ResetInstall("Não foi possível baixar o instalador: " + e.Error.Message,
                    Palette.Bad, "WARN");
                return;
            }

            _installerClient = null;
            _versionProgress.Value = 100;
            _versionStatus.Text = "Instalador baixado. Instalando " + _pendingVersion + "…";
            _versionStatus.Foreground = Palette.Muted;

            string file = _installerPath;
            string guid = _pendingGuid;
            Thread thread = new Thread(delegate()
            {
                string error = null;
                try
                {
                    ProcessStartInfo info = new ProcessStartInfo(file);
                    info.Arguments = guid + " -channel LIVE";
                    info.UseShellExecute = true;
                    info.WorkingDirectory = Path.GetDirectoryName(file);

                    Process process = Process.Start(info);
                    if (process == null) error = "o instalador não iniciou";
                    else if (!process.WaitForExit(600000))
                        error = "o instalador não terminou em 10 minutos";
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                // Some installers spawn a helper and exit early; give the
                // version folder a moment to appear before reporting failure.
                if (error == null && !RobloxClient.IsInstalled(guid))
                {
                    for (int i = 0; i < 40 && !RobloxClient.IsInstalled(guid); i++)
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

        private void FinishInstall(string error)
        {
            if (_closed) return;

            string guid = _pendingGuid;
            string version = _pendingVersion;

            if (!string.IsNullOrEmpty(error))
            {
                ResetInstall("Falha ao instalar " + version + ": " + error, Palette.Bad, "WARN");
                return;
            }

            _installingVersion = false;
            _installButton.IsEnabled = true;
            _refreshButton.IsEnabled = true;
            _versionProgress.Visibility = Visibility.Collapsed;

            if (RobloxClient.IsInstalled(guid))
            {
                _state.Settings.PreferredVersion = guid;
                _state.Settings.Save();
                RobloxClient.SetPreferred(guid);
                _state.Log("OK", "versão: " + guid + " instalada e selecionada");

                try
                {
                    if (!string.IsNullOrEmpty(_installerPath) && File.Exists(_installerPath))
                        File.Delete(_installerPath);
                }
                catch (Exception)
                {
                    // A leftover installer is harmless.
                }

                Refresh();
                _versionStatus.Text = "Versão " + version +
                    " instalada e selecionada para o BRstrap.";
                _versionStatus.Foreground = Palette.Good;
            }
            else
            {
                ResetInstall("O instalador terminou, mas " + guid +
                    " não apareceu em Versions.", Palette.Amber, "WARN");
            }
        }

        private void ResetInstall(string message, Brush colour, string level)
        {
            _installingVersion = false;
            _installerClient = null;
            _versionProgress.Visibility = Visibility.Collapsed;
            _installButton.IsEnabled = true;
            _refreshButton.IsEnabled = true;
            _versionStatus.Text = message;
            _versionStatus.Foreground = colour;
            _state.Log(level, "versão: " + message);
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
                _state.Log("INFO", "offsets: cache já está limpo");
                Refresh();
                return;
            }

            MessageBoxResult answer = MessageBox.Show(
                "Apagar o cache de offsets?\n\nEle será recriado automaticamente na próxima injeção, " +
                "a partir do build instalado.",
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            try
            {
                File.Delete(path);
                string temp = path + ".tmp";
                if (File.Exists(temp)) File.Delete(temp);
                MemoryEngine.ForgetScans();
                _state.Log("OK", "offsets: cache apagado; será recriado na próxima injeção");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "offsets: não apagou o cache: " + ex.Message);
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
            FrameworkElement right)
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
            iconBox.Width = 24;
            iconBox.Height = 24;
            iconBox.CornerRadius = new CornerRadius(7);
            iconBox.Background = Palette.AccentDim;
            iconBox.Margin = new Thickness(0, 0, 9, 0);
            iconBox.Child = Palette.Icon(icon, 12, Palette.Accent);
            left.Children.Add(iconBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;

            TextBlock titleBlock = Palette.Label(title, 9.5, Palette.Muted, FontWeights.SemiBold);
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

        private UIElement ApplyCard()
        {
            StackPanel body = new StackPanel();

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel text = new StackPanel();
            text.Children.Add(Palette.Label("Aplicar apenas flags preset", 12,
                Palette.Text, FontWeights.SemiBold));

            TextBlock hint = Palette.Label(
                "quando ligado, apenas flags que existem em algum preset salvo são " +
                "aplicadas; as demais sao ignoradas na aplicacao e no ClientAppSettings",
                10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(0, 3, 14, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(hint);
            row.Children.Add(text);

            _presetOnlyToggle = new ToggleSwitch(_state.Settings.PresetOnly);
            _presetOnlyToggle.HorizontalAlignment = HorizontalAlignment.Right;
            _presetOnlyToggle.VerticalAlignment = VerticalAlignment.Center;
            _presetOnlyToggle.Changed += delegate
            {
                if (_syncingToggles) return;
                _state.Settings.PresetOnly = _presetOnlyToggle.IsOn;
                _state.Settings.Save();
                _state.RefreshViews();

                int presets = Library.Presets().Length;
                if (_presetOnlyToggle.IsOn)
                {
                    _state.Log("INFO", "modo presets ATIVADO: so flags preset serao " +
                        "aplicadas; editar valores, adicionar e importar bloqueados");
                    if (presets == 0)
                        _state.Log("WARN", "modo presets: nenhum preset salvo; carregue ou " +
                            "salve um preset antes de aplicar");
                }
                else
                {
                    _state.Log("INFO", "modo presets DESATIVADO: todas as flags marcadas " +
                        "podem ser aplicadas; adicionar e importar liberados");
                }
            };
            Grid.SetColumn(_presetOnlyToggle, 1);
            row.Children.Add(_presetOnlyToggle);

            body.Children.Add(row);
            return Section(IconSliders, "APLICACAO",
                "controle o que entra no Roblox e no ClientAppSettings", body);
        }

        private UIElement DiscordCard()
        {
            StackPanel body = new StackPanel();

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel text = new StackPanel();
            text.Children.Add(Palette.Label("Atividade no Discord", 12,
                Palette.Text, FontWeights.SemiBold));

            TextBlock hint = Palette.Label(
                "mostra \"BRStrap\" no seu perfil enquanto o app estiver aberto. " +
                "O Discord ve so a contagem de flags; a lista completa fica na pagina FastFlags.",
                10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(0, 3, 14, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(hint);
            row.Children.Add(text);

            _discordToggle = new ToggleSwitch(_state.Settings.DiscordPresence);
            _discordToggle.HorizontalAlignment = HorizontalAlignment.Right;
            _discordToggle.VerticalAlignment = VerticalAlignment.Center;
            _discordToggle.Changed += delegate
            {
                if (_syncingToggles) return;
                _state.Settings.DiscordPresence = _discordToggle.IsOn;
                _state.Settings.Save();
                if (_presenceChanged != null) _presenceChanged();

                _state.Log("INFO", "discord: atividade " +
                    (_discordToggle.IsOn ? "ligada" : "desligada"));
            };
            Grid.SetColumn(_discordToggle, 1);
            row.Children.Add(_discordToggle);

            body.Children.Add(row);

            return Section(IconChat, "DISCORD", string.Empty, body);
        }

        private UIElement ProfileCard()
        {
            StackPanel body = new StackPanel();

            TextBlock hint = Palette.Label(
                "Exporta/importa um perfil completo (flags, configuracoes, preset ativo e frame cap) em um unico JSON. " +
                "Copiar diagnostico inclui versao, Roblox, offsets e erros recentes (sem dados pessoais).",
                10.5, Palette.Muted, FontWeights.Normal);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 0, 0, 10);
            body.Children.Add(hint);

            WrapPanel actions = new WrapPanel();
            actions.Margin = new Thickness(0, 0, 0, 0);

            Button export = Palette.MakeButton("Exportar perfil (.json)", false);
            export.Margin = new Thickness(0, 0, 8, 8);
            export.Click += delegate { ExportProfile(); };
            actions.Children.Add(export);

            Button import = Palette.MakeButton("Importar perfil (.json)", false);
            import.Margin = new Thickness(0, 0, 8, 8);
            import.Click += delegate { ImportProfile(); };
            actions.Children.Add(import);

            Button diag = Palette.MakeButton("Copiar diagnostico", true);
            diag.Margin = new Thickness(0, 0, 8, 8);
            diag.Click += delegate { CopyDiagnostics(); };
            actions.Children.Add(diag);

            body.Children.Add(actions);
            return Section(IconSave, "PERFIL / DIAGNOSTICO",
                "backup rapido do seu setup e texto pronto para suporte", body);
        }

        private void ExportProfile()
        {
            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog();
            dialog.Title = "Exportar perfil BRStrap";
            dialog.Filter = "JSON (*.json)|*.json";
            dialog.FileName = "brstrap-profile.json";
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            try
            {
                File.WriteAllText(dialog.FileName, Json.Write(_state.ExportProfile(), true));
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "nao exportou perfil: " + ex.Message);
                return;
            }

            _state.Log("OK", "perfil exportado: " + Path.GetFileName(dialog.FileName));
        }

        private void ImportProfile()
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.Title = "Importar perfil BRStrap";
            dialog.Filter = "JSON (*.json)|*.json|Todos (*.*)|*.*";
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            string text;
            try
            {
                text = File.ReadAllText(dialog.FileName);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "nao leu perfil: " + ex.Message);
                return;
            }

            string error;
            int imported = _state.ImportProfile(text, out error);
            if (!string.IsNullOrEmpty(error))
            {
                _state.Log("WARN", "perfil invalido: " + error);
                MessageBox.Show(Window.GetWindow(this), error, "Importar perfil",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ApplyImportedProfileSettings();
            _state.Log("OK", "perfil importado: " + imported + " flags (" + Path.GetFileName(dialog.FileName) + ")");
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
                _state.Log("WARN", "nao copiou diagnostico: " + ex.Message);
                return;
            }

            _state.Log("OK", "diagnostico copiado para a area de transferencia");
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

            Button restore = Palette.MakeButton("Restaurar ultimo backup", true);
            restore.Click += delegate
            {
                MessageBoxResult answer = MessageBox.Show(Window.GetWindow(this),
                    "Restaurar o ultimo backup sobrescreve o ClientAppSettings atual. Continuar?",
                    "Restaurar backup", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;

                List<string> errors;
                List<string> restored = ClientSettings.RestoreLatest(out errors);
                for (int i = 0; i < errors.Count; i++) _state.Log("WARN", errors[i]);
                _state.Log(restored.Count > 0 ? "OK" : "WARN",
                    "restaurado: " + restored.Count + " arquivo(s)");
            };
            body.Children.Add(restore);

            Button open = Palette.MakeButton("Abrir backups", false);
            open.Click += delegate { Open(ClientSettings.BackupDir); };
            body.Children.Add(open);

            Button data = Palette.MakeButton("Abrir pasta de dados", false);
            data.Click += delegate { Open(ClientSettings.AppDir); };
            body.Children.Add(data);

            return Section(IconArchive, "BACKUP",
                "um conjunto por gravação, com manifest", body);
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
            sourceBody.Children.Add(Palette.Label("ARQUIVO DO CATÁLOGO", 8.5,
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
                Palette.Accent);
            count.VerticalAlignment = VerticalAlignment.Center;
            meta.Children.Add(count);

            TextBlock origin = Palette.Label(
                _state.Catalog.External ? "arquivo externo" : "embutido no exe",
                10.5, Palette.Muted, FontWeights.Normal);
            origin.Margin = new Thickness(8, 0, 0, 0);
            meta.Children.Add(origin);
            body.Children.Add(meta);

            Button open = Palette.MakeButton("Abrir pasta do catálogo", false);
            open.HorizontalAlignment = HorizontalAlignment.Left;
            open.Click += delegate
            {
                string folder = _state.Catalog.External
                    ? Path.GetDirectoryName(_state.Catalog.Source)
                    : AppDomain.CurrentDomain.BaseDirectory;
                Open(folder);
            };
            body.Children.Add(open);

            return Section(IconBook, "CATÁLOGO",
                "s offsets.json que veio junto; nada inventado", body);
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
            logoBox.Background = Palette.AccentDim;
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

            TextBlock name = Palette.Label("versão " + AppIcon.Version, 11, Palette.Muted,
                FontWeights.SemiBold);
            name.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(name);
            brand.Children.Add(words);
            body.Children.Add(brand);

            Border divider = Palette.Divider();
            divider.Margin = new Thickness(0, 13, 0, 11);
            body.Children.Add(divider);

            TextBlock author = Palette.Label("projeto e interface: S7HU", 10.5,
                Palette.Muted, FontWeights.SemiBold);
            body.Children.Add(author);

            TextBlock line = Palette.Label("FastFlags e desempenho · .NET Framework 4.8 · WPF",
                10.5, Palette.Muted, FontWeights.Normal);
            line.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(line);

            return Section(IconPerson, "SOBRE", string.Empty, body);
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
                _state.Log("WARN", "não abriu a pasta: " + ex.Message);
            }
        }
    }
}
