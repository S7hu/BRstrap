// Presets page: named flag sets saved on disk. With the preset mode from
// Settings off it lists the saved presets and the "Salvar conjunto atual"
// toolbar (the normal library). With the preset mode on the page becomes
// "Presets da BR": the four built-in presets shipped in the executable
// (PresetMode.Presets()) plus the ones the user saves right there, with no
// access to the rest of the library. Selecting a built-in installs its JSON
// in the presets folder and loads it as the active preset; a saved BR preset
// is a normal preset file listed in br-presets.json.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class PresetsView : Grid
    {
        private const string IconPreset =
            "M4 5 H20 V8 H4 Z M4 10.5 H20 V13.5 H4 Z M4 16 H14 V19 H4 Z";
        private const string IconBolt = "M13 2 L4 14 H11 L10 22 L20 9 H13 Z";

        private readonly AppState _state;
        private readonly StackPanel _list;
        private readonly TextBlock _empty;
        private readonly Border _toolbar;
        private readonly Border _tabs;
        private Button _tabPresets;
        private Button _tabExtras;
        private TextBlock _heroCount;
        private bool _refreshQueued;
        private bool _extrasTab;
        private bool _extrasRebuilding;
        private string _expandedBuiltIn = string.Empty;
        private string _expandedExtra = string.Empty;

        public PresetsView(AppState state)
        {
            _state = state;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            Children.Add(header);

            _toolbar = (Border)BuildToolbar();
            Grid.SetRow(_toolbar, 1);
            Children.Add(_toolbar);

            _tabs = BuildTabs();
            Grid.SetRow(_tabs, 1);
            Children.Add(_tabs);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Padding = new Thickness(0, 0, 6, 0);

            Grid area = new Grid();
            _list = new StackPanel();
            area.Children.Add(_list);

            _empty = Palette.Label(Locale.L("nenhum preset salvo ainda", "no saved presets yet", "aún no hay presets guardados"), 11.5, Palette.Muted, FontWeights.Normal);
            _empty.HorizontalAlignment = HorizontalAlignment.Center;
            _empty.VerticalAlignment = VerticalAlignment.Center;
            _empty.Margin = new Thickness(0, 30, 0, 0);
            _empty.TextWrapping = TextWrapping.Wrap;
            _empty.TextAlignment = TextAlignment.Center;
            area.Children.Add(_empty);

            scroll.Content = area;
            Grid.SetRow(scroll, 2);
            Children.Add(scroll);

            state.Changed += QueueRefresh;
            Unloaded += delegate
            {
                _unloaded = true;
                state.Changed -= QueueRefresh;
            };
            Refresh();
        }

        private bool _unloaded;

        // AppState fires Changed once per flag, so a 300 flag load would
        // rebuild the page 300 times without this coalescing.
        private void QueueRefresh()
        {
            if (_refreshQueued || _unloaded) return;
            _refreshQueued = true;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _refreshQueued = false;
                if (_unloaded) return;
                Refresh();
            }));
        }

        // Test hook for --shotexpand: expands the preview of one BR preset.
        public void ExpandBuiltIn(string name)
        {
            _expandedBuiltIn = name ?? string.Empty;
            Refresh();
        }

        public void Refresh()
        {
            bool mode = _state.Settings.PresetOnly;
            if (!mode)
            {
                _expandedBuiltIn = string.Empty;
                _expandedExtra = string.Empty;
                _extrasTab = false;
            }

            _toolbar.Visibility = mode ? Visibility.Collapsed : Visibility.Visible;
            _tabs.Visibility = mode ? Visibility.Visible : Visibility.Collapsed;
            if (mode) UpdateTabs();
            _list.Children.Clear();

            // With the preset mode on the page becomes "Presets da BR" with a
            // second tab, "BR adicionais": the saved library (and its toolbar)
            // stays out of the way until the mode is turned off.
            if (mode)
            {
                if (_extrasTab) RefreshExtrasTab();
                else RefreshBrPresets();
                return;
            }
            RefreshPresetsTab();
        }

        // Test hook for --shotpage 2 --shotexpand "BR adicionais": opens the
        // extra flags tab so a screenshot can capture it without UI clicks.
        public void ShowExtrasTab()
        {
            _extrasTab = true;
            Refresh();
        }

        // Test hook: expands the flag preview of one option in "BR adicionais".
        public void ExpandExtra(string key)
        {
            _extrasTab = true;
            _expandedExtra = key ?? string.Empty;
            Refresh();
        }

        private void SwitchTab(bool extras)
        {
            if (_extrasTab == extras) return;
            _extrasTab = extras;
            Refresh();
        }

        private void RefreshPresetsTab()
        {
            string[] names = Library.Presets();
            if (_heroCount != null) _heroCount.Text = PresetCountText(names.Length);

            _empty.Text = Locale.L("nenhum preset salvo ainda", "no saved presets yet", "aún no hay presets guardados");
            _empty.Visibility = names.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

            for (int i = 0; i < names.Length; i++)
                _list.Children.Add(Row(names[i], i, names.Length));
        }

        // Everything the "Presets da BR" page shows: the four ready-made
        // presets followed by the ones the user saved from here, plus the
        // button that saves the current set as a new BR preset.
        private void RefreshBrPresets()
        {
            IList<BuiltInPreset> presets = PresetMode.Presets();
            string[] custom = Library.BrPresets();
            int total = presets.Count + custom.Length;

            string activeName = string.Empty;
            if (!string.IsNullOrEmpty(_state.ActivePreset))
            {
                for (int i = 0; i < presets.Count; i++)
                    if (string.Equals(presets[i].Name, _state.ActivePreset,
                            StringComparison.OrdinalIgnoreCase))
                        activeName = presets[i].Name;
                for (int i = 0; i < custom.Length && activeName.Length == 0; i++)
                    if (string.Equals(custom[i], _state.ActivePreset,
                            StringComparison.OrdinalIgnoreCase))
                        activeName = custom[i];
            }
            if (_heroCount != null)
                _heroCount.Text = activeName.Length > 0
                    ? string.Format(
                        Locale.L("{0} preset(s) da BR · ativo: {1}",
                            "{0} BR preset(s) · active: {1}",
                            "{0} preset(s) de BR · activo: {1}"),
                        total, activeName)
                    : string.Format(
                        Locale.L("{0} preset(s) da BR", "{0} BR preset(s)", "{0} preset(s) de BR"),
                        total);

            _empty.Visibility = Visibility.Collapsed;

            Grid banner = new Grid();
            banner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            banner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border bannerIcon = Palette.IconBox(IconPreset, 30, 14, Palette.AccentDim, Palette.AccentInk);
            bannerIcon.CornerRadius = new CornerRadius(8);
            bannerIcon.BorderBrush = Palette.Line;
            bannerIcon.BorderThickness = new Thickness(1);
            bannerIcon.Margin = new Thickness(0, 0, 10, 0);
            bannerIcon.VerticalAlignment = VerticalAlignment.Top;
            banner.Children.Add(bannerIcon);

            StackPanel bannerText = new StackPanel();
            bannerText.Children.Add(Palette.Label(
                Locale.L("Presets da BR", "BR presets", "Presets de BR"),
                11.5, Palette.Text, FontWeights.SemiBold));
            TextBlock bannerSub = Palette.Label(
                Locale.L(
                    "Escolha um preset e clique em Selecionar: ele vira um preset salvo e ativo e já é aplicado no ClientAppSettings e na memória do Roblox. Use Ver flags para conferir o conteúdo antes.",
                    "Pick a preset and click Select: it becomes a saved, active preset and is applied right away to ClientAppSettings and the running Roblox memory. Use View flags to preview the contents first.",
                    "Elige un preset y haz clic en Seleccionar: se vuelve un preset guardado y activo y se aplica en el acto en ClientAppSettings y en la memoria de Roblox. Usa Ver flags para revisar el contenido antes."),
                10.5, Palette.Muted, FontWeights.Normal);
            bannerSub.TextWrapping = TextWrapping.Wrap;
            bannerSub.Margin = new Thickness(0, 2, 0, 0);
            bannerText.Children.Add(bannerSub);
            Grid.SetColumn(bannerText, 1);
            banner.Children.Add(bannerText);

            Border hint = Palette.SurfaceCard(banner, new Thickness(14, 10, 14, 10));
            hint.Margin = new Thickness(0, 0, 0, 10);
            _list.Children.Add(hint);

            // Save the current set right from this page.
            Grid saveBar = new Grid();
            saveBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            saveBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button save = Palette.MakeButton(Locale.L(
                "Salvar como preset da BR", "Save as BR preset", "Guardar como preset de BR"), true);
            save.Padding = new Thickness(13, 5, 13, 5);
            save.ToolTip = Locale.L(
                "salva o conjunto atual (flags marcadas) como um preset novo desta lista",
                "saves the current set (marked flags) as a new preset in this list",
                "guarda el conjunto actual (flags marcadas) como un nuevo preset de esta lista");
            save.Click += delegate { SaveBrPreset(); };
            saveBar.Children.Add(save);

            TextBlock saveHint = Palette.Label(Locale.L(
                "o conjunto atual vira um preset novo aqui na lista",
                "the current set becomes a new preset in this list",
                "el conjunto actual se vuelve un preset nuevo en esta lista"),
                10.5, Palette.Muted, FontWeights.Normal);
            saveHint.HorizontalAlignment = HorizontalAlignment.Right;
            saveHint.VerticalAlignment = VerticalAlignment.Center;
            saveHint.Margin = new Thickness(12, 0, 4, 0);
            Grid.SetColumn(saveHint, 1);
            saveBar.Children.Add(saveHint);

            Border saveShell = Palette.SurfaceCard(saveBar, new Thickness(14, 10, 14, 10));
            saveShell.Margin = new Thickness(0, 0, 0, 10);
            _list.Children.Add(saveShell);

            for (int i = 0; i < presets.Count; i++)
                _list.Children.Add(BuiltInRow(presets[i], i, total));
            for (int i = 0; i < custom.Length; i++)
                _list.Children.Add(CustomBrRow(custom[i], presets.Count + i, total));
        }

        // ---------- BR adicionais tab ----------

        private void RefreshExtrasTab()
        {
            IList<BrExtraGroup> options = BrExtras.Options();
            List<string> selected = BrExtras.Sanitize(_state.Settings.BrExtrasSelected);

            if (_heroCount != null)
            {
                _heroCount.Text = selected.Count > 0
                    ? string.Format(Locale.L("{0} de {1} adicionais ativos",
                        "{0} of {1} extras active", "{0} de {1} adicionales activos"),
                        selected.Count, options.Count)
                    : string.Format(Locale.L("{0} adicionais disponíveis",
                        "{0} extras available", "{0} adicionales disponibles"), options.Count);
            }

            _empty.Visibility = Visibility.Collapsed;

            StackPanel banner = new StackPanel();
            Grid bannerHead = new Grid();
            bannerHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bannerHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel bannerWords = new StackPanel();
            TextBlock bannerTitle = Palette.Label(Locale.L("BR adicionais", "BR extras", "BR adicionales"),
                9.5, Palette.Muted, FontWeights.SemiBold);
            bannerWords.Children.Add(bannerTitle);
            TextBlock bannerText = Palette.Label(Locale.L(
                "Ligue os blocos que quiser usar junto com o preset ativo. Eles entram no ClientAppSettings e na memória sem mudar o preset; você pode alterar o valor só das adicionais. Na API gráfica use só um bloco.",
                "Turn on the blocks you want to use with the active preset. They go into ClientAppSettings and memory without changing the preset; you can edit only the extra values. Use only one graphics API block.",
                "Activa los bloques que quieras usar con el preset activo. Entran en ClientAppSettings y en la memoria sin cambiar el preset; puedes cambiar solo los valores de los adicionales. En la API gráfica usa solo un bloque."),
                10.5, Palette.Muted, FontWeights.Normal);
            bannerText.TextWrapping = TextWrapping.Wrap;
            bannerText.Margin = new Thickness(0, 2, 10, 0);
            bannerWords.Children.Add(bannerText);
            bannerHead.Children.Add(bannerWords);

            Border countChip = SoftChip(string.Format(Locale.L("{0} ativo(s)", "{0} active", "{0} activo(s)"),
                selected.Count));
            countChip.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(countChip, 1);
            bannerHead.Children.Add(countChip);
            banner.Children.Add(bannerHead);

            int totalFlags = 0;
            for (int i = 0; i < options.Count; i++) totalFlags += options[i].Flags.Count;
            Border note = new Border();
            note.Background = Palette.Back;
            note.BorderBrush = Palette.Line;
            note.BorderThickness = new Thickness(1);
            note.CornerRadius = new CornerRadius(10);
            note.Padding = new Thickness(12, 8, 12, 8);
            note.Margin = new Thickness(0, 10, 0, 0);
            TextBlock noteText = Palette.Label(string.Format(Locale.L(
                "{0} blocos · {1} flags no total · valores editáveis só nas adicionais · só valem com o modo presets ligado e o preset ativo é preservado.",
                "{0} blocks · {1} flags in total · editable values only on extras · only apply while preset mode is on and the active preset is preserved.",
                "{0} bloques · {1} flags en total · valores editables solo en los adicionales · solo valen con el modo presets activo y el preset activo se conserva."),
                options.Count, totalFlags), 10, Palette.TextSoft, FontWeights.Normal);
            noteText.TextWrapping = TextWrapping.Wrap;
            note.Child = noteText;
            banner.Children.Add(note);

            Border bannerCard = Palette.SurfaceCard(banner, new Thickness(16, 12, 16, 12));
            bannerCard.Margin = new Thickness(0, 0, 0, 8);
            _list.Children.Add(bannerCard);

            for (int i = 0; i < options.Count; i++)
            {
                BrExtraGroup option = options[i];
                _list.Children.Add(ExtraCard(option, selected, i, options.Count));
            }
        }

        private void SaveBrPreset()
        {
            if (_state.Included == 0)
            {
                MessageBox.Show(Locale.L(
                    "Nenhuma flag marcada para salvar. Marque ao menos uma flag na página FastFlags e tente de novo.",
                    "No flags are marked to save. Enable at least one flag on the FastFlags page and try again.",
                    "No hay flags marcadas para guardar. Marca al menos una flag en la página FastFlags e inténtalo de nuevo."),
                    Locale.L("Salvar como preset da BR", "Save as BR preset", "Guardar como preset de BR"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            TextPromptDialog dialog = new TextPromptDialog(
                Locale.L("Salvar como preset da BR", "Save as BR preset", "Guardar como preset de BR"),
                Locale.L("nome do novo preset (ex.: Meu preset BR)",
                    "name of the new preset (e.g.: My BR preset)",
                    "nombre del nuevo preset (ej.: Mi preset BR)"),
                Locale.L("meu-preset-br", "my-br-preset", "mi-preset-br"),
                ValidateBrPresetName);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog() != true) return;

            if (!_state.SaveBrPreset(dialog.ValueText)) return;
            // Selecting a BR preset applies it right away; a freshly saved one
            // follows the same path so the client already has the new set and
            // the "flags.json" snapshot matches the preset.
            _state.Apply();
            Refresh();
        }

        // Inline check for the "Salvar como preset da BR" dialog. Explains
        // exactly why a name cannot be used before anything is written.
        private static string ValidateBrPresetName(string text)
        {
            string clean = Library.BrPresetFileName(text);
            if (clean.Length == 0)
                return Locale.L(
                    "nome inválido: use até 48 caracteres, sem \\ / : * ? \" < > |, sem começar ou terminar com ponto e sem nomes reservados do Windows",
                    "invalid name: use up to 48 characters, without \\ / : * ? \" < > |, not starting or ending with a dot, and not a Windows reserved name",
                    "nombre inválido: usa hasta 48 caracteres, sin \\ / : * ? \" < > |, sin empezar ni terminar con punto y sin nombres reservados de Windows");
            if (Library.IsBuiltInBrPreset(clean))
                return Locale.L(
                    "esse nome já é de um preset pronto da BR; escolha outro",
                    "that name already belongs to a ready-made BR preset; pick another one",
                    "ese nombre ya es de un preset listo de BR; elige otro");
            if (File.Exists(Library.PresetPath(clean)))
                return Locale.L(
                    "já existe um preset salvo com esse nome; escolha outro",
                    "a saved preset with that name already exists; pick another one",
                    "ya existe un preset guardado con ese nombre; elige otro");
            return null;
        }

        private static string BuiltInSummary(string name)
        {
            if (string.Equals(name, "1 - 10 ms", StringComparison.OrdinalIgnoreCase))
                return Locale.L("rede e RakNet para ping de 1 a 10 ms",
                    "network and RakNet tuned for 1–10 ms ping",
                    "red y RakNet para ping de 1 a 10 ms");
            if (string.Equals(name, "11 - 49 ms", StringComparison.OrdinalIgnoreCase))
                return Locale.L("rede e RakNet para ping de 11 a 49 ms",
                    "network and RakNet tuned for 11–49 ms ping",
                    "red y RakNet para ping de 11 a 49 ms");
            if (string.Equals(name, "50 + ms", StringComparison.OrdinalIgnoreCase))
                return Locale.L("rede e RakNet para ping de 50 ms ou mais",
                    "network and RakNet tuned for 50 ms and above ping",
                    "red y RakNet para ping de 50 ms o más");
            if (string.Equals(name, "preset gk", StringComparison.OrdinalIgnoreCase))
                return Locale.L("ajuste enxuto de rede: envio da física e loop do RakNet",
                    "lean network tweak: physics send rate and RakNet loop",
                    "ajuste ligero de red: envío de física y bucle de RakNet");
            return Locale.L("preset pronto da BR", "ready-made BR preset", "preset listo de BR");
        }

        private static string TypeLabel(FlagType type)
        {
            if (type == FlagType.Toggle) return "bool";
            if (type == FlagType.Number) return "int";
            return "string";
        }

        private static string BuildKindsText(List<FlagSeed> flags)
        {
            int network = 0, physics = 0, render = 0, other = 0;
            for (int i = 0; i < flags.Count; i++)
            {
                string name = (flags[i].Name ?? string.Empty).ToLowerInvariant();
                if (name.IndexOf("raknet", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("network", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("packet", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("qos", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("replicat", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("signalr", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("mtu", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("sender", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("ping", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("bandwidth", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("compression", StringComparison.Ordinal) >= 0)
                    network++;
                else if (name.IndexOf("sim", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("physics", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("arbiter", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("timestep", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("stasis", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("interpolat", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("jitter", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("solver", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("ldl", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("constraint", StringComparison.Ordinal) >= 0)
                    physics++;
                else if (name.IndexOf("render", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("texture", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("mip", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("aniso", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("shader", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("graphics", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("shadow", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("blur", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("quality", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("frametime", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("refresh", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("threading", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("camera", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("menu", StringComparison.Ordinal) >= 0)
                    render++;
                else
                    other++;
            }

            List<string> parts = new List<string>();
            if (network > 0)
                parts.Add(string.Format(Locale.L("{0} rede", "{0} network", "{0} red"), network));
            if (physics > 0)
                parts.Add(string.Format(Locale.L("{0} física", "{0} physics", "{0} física"), physics));
            if (render > 0)
                parts.Add(string.Format(Locale.L("{0} render", "{0} render", "{0} render"), render));
            if (other > 0)
                parts.Add(string.Format(Locale.L("{0} outras", "{0} other", "{0} otras"), other));
            return string.Join("  ·  ", parts.ToArray());
        }

        private UIElement BuiltInRow(BuiltInPreset preset, int index, int total)
        {
            List<string> errors;
            List<FlagSeed> flags = PresetMode.Flags(preset, out errors);
            bool active = string.Equals(_state.ActivePreset, preset.Name,
                StringComparison.OrdinalIgnoreCase);
            bool saved = false;
            try { saved = File.Exists(Library.PresetPath(preset.Name)); }
            catch (Exception) { }

            return PresetCard(preset.Name, flags, errors, BuiltInSummary(preset.Name),
                active, saved, false, index, total, delegate
                {
                    if (_state.LoadBuiltInPreset(preset))
                        _state.Apply();
                    Refresh();
                });
        }

        // A BR preset the user saved from this page. The JSON is a normal
        // preset file; what puts it on this page is br-presets.json.
        private UIElement CustomBrRow(string presetName, int index, int total)
        {
            List<FlagSeed> flags = Library.LoadSetDetailed(Library.PresetPath(presetName));
            bool active = string.Equals(_state.ActivePreset, presetName,
                StringComparison.OrdinalIgnoreCase);
            return PresetCard(presetName, flags, new List<string>(),
                Locale.L("preset salvo por você", "preset saved by you", "preset guardado por ti"),
                active, true, true, index, total, delegate
                {
                    if (_state.LoadBrPreset(presetName))
                        _state.Apply();
                    Refresh();
                });
        }

        private void DeleteCustomBrPreset(string presetName)
        {
            MessageBoxResult answer = MessageBox.Show(
                string.Format(Locale.L(
                    "Apagar o preset da BR \"{0}\"?\n\nAs flags continuam no conjunto atual; só o preset salvo some da lista.",
                    "Delete the BR preset \"{0}\"?\n\nThe flags stay in the current set; only the saved preset leaves the list.",
                    "¿Eliminar el preset de BR \"{0}\"?\n\nLas flags siguen en el conjunto actual; solo el preset guardado sale de la lista."),
                    presetName),
                Locale.L("Apagar preset da BR", "Delete BR preset", "Eliminar preset de BR"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;

            try
            {
                string path = Library.PresetPath(presetName);
                if (File.Exists(path)) File.Delete(path);
                Library.UnregisterBrPreset(presetName);
                _state.ForgetPresets();
                if (string.Equals(_state.ActivePreset, presetName, StringComparison.OrdinalIgnoreCase))
                    _state.ForgetActivePreset();
                _state.Log("OK", Locale.L("preset da BR apagado: ", "BR preset deleted: ",
                    "preset de BR eliminado: ") + presetName);
            }
            catch (IOException ex)
            {
                _state.Log("WARN", Locale.L("não apagou o preset da BR: ", "could not delete the BR preset: ",
                    "no se eliminó el preset de BR: ") + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                _state.Log("WARN", Locale.L("não apagou o preset da BR: ", "could not delete the BR preset: ",
                    "no se eliminó el preset de BR: ") + ex.Message);
            }
            Refresh();
        }

        // One card on the BR page, shared by the ready-made and the user's own
        // BR presets. onSelect is the primary action (Select/Reload).
        private UIElement PresetCard(string presetName, List<FlagSeed> flags, List<string> errors,
            string summaryText, bool active, bool saved, bool custom, int index, int total,
            Action onSelect)
        {
            bool expanded = string.Equals(_expandedBuiltIn, presetName,
                StringComparison.OrdinalIgnoreCase);

            int bools = 0, numbers = 0, texts = 0;
            for (int i = 0; i < flags.Count; i++)
            {
                if (flags[i].Type == FlagType.Toggle) bools++;
                else if (flags[i].Type == FlagType.Number) numbers++;
                else texts++;
            }

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = Palette.IconBox(IconBolt, 34, 16,
                active ? Palette.Accent : Palette.AccentDim,
                active ? Palette.PrimaryButtonText : Palette.AccentInk);
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.BorderBrush = active ? Palette.Accent : Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.Margin = new Thickness(0, 0, 11, 0);
            iconBox.VerticalAlignment = VerticalAlignment.Top;
            content.Children.Add(iconBox);

            StackPanel text = new StackPanel();
            text.VerticalAlignment = VerticalAlignment.Center;

            StackPanel titleLine = new StackPanel();
            titleLine.Orientation = Orientation.Horizontal;
            titleLine.Children.Add(Palette.Label(presetName, 13, Palette.Text, FontWeights.SemiBold));
            if (active)
            {
                Border chip = Palette.Chip(Locale.L("ATIVO", "ACTIVE", "ACTIVO"), Palette.AccentInk);
                chip.Margin = new Thickness(8, 0, 0, 0);
                chip.VerticalAlignment = VerticalAlignment.Center;
                titleLine.Children.Add(chip);
            }
            if (custom)
            {
                Border mineChip = SoftChip(Locale.L("MEU", "MINE", "MÍO"));
                mineChip.Margin = new Thickness(8, 0, 0, 0);
                mineChip.VerticalAlignment = VerticalAlignment.Center;
                titleLine.Children.Add(mineChip);
            }
            if (saved && !active && !custom)
            {
                Border savedChip = SoftChip(Locale.L("SALVO", "SAVED", "GUARDADO"));
                savedChip.Margin = new Thickness(8, 0, 0, 0);
                savedChip.VerticalAlignment = VerticalAlignment.Center;
                titleLine.Children.Add(savedChip);
            }
            text.Children.Add(titleLine);

            TextBlock summary = Palette.Label(summaryText, 10.5,
                flags.Count == 0 && errors.Count > 0 ? Palette.Bad : Palette.Muted,
                FontWeights.Normal);
            summary.Margin = new Thickness(0, 2, 0, 0);
            summary.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(summary);

            if (flags.Count > 0)
            {
                StringBuilder meta = new StringBuilder();
                meta.Append(string.Format(Locale.L("{0} flags", "{0} flags", "{0} flags"),
                    flags.Count));
                meta.Append("  ·  ");
                meta.Append(bools.ToString(CultureInfo.InvariantCulture)).Append(" bool");
                if (numbers > 0)
                    meta.Append(" + ").Append(numbers.ToString(CultureInfo.InvariantCulture)).Append(" int");
                if (texts > 0)
                    meta.Append(" + ").Append(texts.ToString(CultureInfo.InvariantCulture)).Append(" string");
                string kinds = BuildKindsText(flags);
                if (kinds.Length > 0)
                    meta.Append("  ·  ").Append(kinds);
                TextBlock metaLabel = Palette.Label(meta.ToString(), 10,
                    Palette.Muted, FontWeights.Normal);
                metaLabel.Margin = new Thickness(0, 2, 0, 0);
                metaLabel.TextTrimming = TextTrimming.CharacterEllipsis;
                text.Children.Add(metaLabel);
            }
            else if (errors.Count > 0)
            {
                TextBlock errLabel = Palette.Label(errors[0], 10, Palette.Bad, FontWeights.Normal);
                errLabel.Margin = new Thickness(0, 2, 0, 0);
                errLabel.TextTrimming = TextTrimming.CharacterEllipsis;
                text.Children.Add(errLabel);
            }

            Grid.SetColumn(text, 1);
            content.Children.Add(text);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;

            Button preview = Palette.MakeButton(expanded
                    ? Locale.L("Ocultar", "Hide", "Ocultar")
                    : Locale.L("Ver flags", "View flags", "Ver flags"),
                false);
            preview.Padding = new Thickness(11, 5, 11, 5);
            preview.Margin = new Thickness(0, 0, 8, 0);
            preview.ToolTip = Locale.L("mostra o começo da lista de flags do preset",
                "shows the start of the preset's flag list",
                "muestra el comienzo de la lista de flags del preset");
            preview.Click += delegate
            {
                _expandedBuiltIn = expanded ? string.Empty : presetName;
                Refresh();
            };
            actions.Children.Add(preview);

            Button select = Palette.MakeButton(active
                    ? Locale.L("Recarregar", "Reload", "Recargar")
                    : Locale.L("Selecionar", "Select", "Seleccionar"),
                true);
            select.Padding = new Thickness(12, 5, 12, 5);
            select.ToolTip = custom
                ? Locale.L("carrega este preset e já aplica no ClientAppSettings e na memória do Roblox",
                    "loads this preset and applies it right away to ClientAppSettings and the running Roblox memory",
                    "carga este preset y lo aplica en el acto en ClientAppSettings y en la memoria de Roblox")
                : Locale.L("salva uma cópia na pasta de presets e carrega como preset ativo",
                    "saves a copy into the presets folder and loads it as the active preset",
                    "guarda una copia en la carpeta de presets y lo carga como preset activo");
            select.Click += delegate { onSelect(); };
            actions.Children.Add(select);

            if (custom)
            {
                Button remove = Palette.MakeButton(Locale.L("Apagar", "Delete", "Eliminar"), false);
                remove.Padding = new Thickness(11, 5, 11, 5);
                remove.Margin = new Thickness(8, 0, 0, 0);
                remove.ToolTip = Locale.L("apaga este preset da BR da lista",
                    "deletes this BR preset from the list",
                    "elimina este preset de BR de la lista");
                remove.Click += delegate { DeleteCustomBrPreset(presetName); };
                actions.Children.Add(remove);
            }

            Grid.SetColumn(actions, 2);
            actions.Margin = new Thickness(12, 0, 0, 0);
            content.Children.Add(actions);

            StackPanel body = new StackPanel();
            body.Children.Add(content);

            if (expanded && flags.Count > 0)
            {
                int shownCount = Math.Min(8, flags.Count);
                StackPanel previewList = new StackPanel();

                TextBlock previewHead = Palette.Label(string.Format(
                    Locale.L("prévia — {0} de {1} flags", "preview — {0} of {1} flags", "vista previa — {0} de {1} flags"),
                    shownCount, flags.Count), 10, Palette.AccentInk, FontWeights.SemiBold);
                previewHead.Margin = new Thickness(0, 0, 0, 5);
                previewList.Children.Add(previewHead);

                for (int i = 0; i < shownCount; i++)
                {
                    FlagSeed seed = flags[i];
                    Grid row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    TextBlock name = Palette.MonoLabel(seed.Name, 10.5, Palette.Text);
                    name.TextTrimming = TextTrimming.CharacterEllipsis;
                    name.Margin = new Thickness(0, 0, 12, 0);
                    row.Children.Add(name);

                    string shownValue = seed.Value == null || seed.Value.Length == 0
                        ? Locale.L("(vazio)", "(empty)", "(vacío)")
                        : seed.Value;
                    if (shownValue.Length > 34)
                        shownValue = shownValue.Substring(0, 31) + "…";
                    TextBlock value = Palette.MonoLabel(
                        shownValue + "  ·  " + TypeLabel(seed.Type),
                        10.5, Palette.Muted);
                    Grid.SetColumn(value, 1);
                    row.Children.Add(value);

                    row.Margin = new Thickness(0, 1, 0, 1);
                    previewList.Children.Add(row);
                }

                if (flags.Count > shownCount)
                {
                    TextBlock more = Palette.Label(string.Format(
                        Locale.L("+ {0} outra(s) flag(s) — o preset completo entra ao selecionar",
                            "+ {0} more flag(s) — the full preset loads when selected",
                            "+ {0} flag(s) más — el preset completo entra al seleccionar"),
                        flags.Count - shownCount), 10, Palette.Muted, FontWeights.Normal);
                    more.Margin = new Thickness(0, 6, 0, 0);
                    previewList.Children.Add(more);
                }

                Border previewBorder = new Border();
                previewBorder.Background = Palette.Back;
                previewBorder.BorderBrush = Palette.Line;
                previewBorder.BorderThickness = new Thickness(1);
                previewBorder.CornerRadius = new CornerRadius(8);
                previewBorder.Padding = new Thickness(11, 8, 11, 8);
                previewBorder.Margin = new Thickness(45, 10, 0, 0);
                previewBorder.Child = previewList;
                body.Children.Add(previewBorder);
            }

            Border card = Palette.SurfaceCard(body, new Thickness(16, 12, 16, 12));
            card.BorderBrush = active ? Palette.Accent : Palette.Line;
            card.Margin = new Thickness(0, 0, 0, 8);
            Palette.AttachHoverLift(card, -2);
            return Palette.WithShine(card, index, total);
        }

        private Dictionary<string, string> CopyExtraOverrides()
        {
            Dictionary<string, string> copy =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> pair in _state.Settings.BrExtrasValues)
                copy[pair.Key] = pair.Value;
            return copy;
        }

        private static bool SameOverrides(IDictionary<string, string> a,
            IDictionary<string, string> b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            foreach (KeyValuePair<string, string> pair in a)
            {
                string other;
                if (!b.TryGetValue(pair.Key, out other) ||
                    !string.Equals(pair.Value, other, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }

        // Validates only the values of one extra block. Nothing is saved or
        // applied when any field is invalid, so a typo cannot half-apply a
        // block; preset flags never pass through here.
        private void ApplyExtraValues(BrExtraGroup option, IList<TextBox> boxes, TextBlock status)
        {
            if (option == null || boxes == null || status == null) return;
            if (boxes.Count != option.Flags.Count) return;

            Dictionary<string, string> next = CopyExtraOverrides();
            int firstBad = -1;
            string firstError = string.Empty;

            for (int i = 0; i < option.Flags.Count; i++)
            {
                BrExtraFlag flag = option.Flags[i];
                TextBox box = boxes[i];
                string error;
                if (!BrExtras.TrySetOverride(next, flag, box.Text, out error))
                {
                    box.BorderBrush = Palette.Bad;
                    box.ToolTip = string.Format(Locale.L(
                        "valor inválido: {0}", "invalid value: {0}", "valor inválido: {0}"), error);
                    if (firstBad < 0)
                    {
                        firstBad = i;
                        firstError = error;
                    }
                }
                else
                {
                    box.BorderBrush = BrExtras.IsOverridden(next, flag)
                        ? Palette.Accent
                        : Palette.Line;
                }
            }

            if (firstBad >= 0)
            {
                status.Foreground = Palette.Bad;
                status.Text = string.Format(Locale.L(
                    "Valor inválido em {0}: {1}. Nada foi aplicado.",
                    "Invalid value in {0}: {1}. Nothing was applied.",
                    "Valor inválido en {0}: {1}. No se aplicó nada."),
                    option.Flags[firstBad].Name, firstError);
                boxes[firstBad].Focus();
                boxes[firstBad].SelectAll();
                return;
            }

            Dictionary<string, string> clean = BrExtras.SanitizeValues(next);
            if (!SameOverrides(_state.Settings.BrExtrasValues, clean))
            {
                _state.Settings.BrExtrasValues = clean;
                _state.Settings.Save();
                _state.Apply();
                _extrasRebuilding = true;
                try { Refresh(); }
                finally { _extrasRebuilding = false; }
                return;
            }

            for (int i = 0; i < option.Flags.Count; i++)
            {
                boxes[i].Text = BrExtras.EffectiveValue(clean, option.Flags[i]);
                boxes[i].BorderBrush = BrExtras.IsOverridden(clean, option.Flags[i])
                    ? Palette.Accent
                    : Palette.Line;
                boxes[i].ToolTip = string.Format(Locale.L(
                    "{0} · padrão: {1}", "{0} · default: {1}", "{0} · predeterminado: {1}"),
                    option.Flags[i].Name, option.Flags[i].Value);
            }
            bool blockActive = BrExtras.IsEnabled(_state.Settings.BrExtrasSelected, option.Key);
            status.Foreground = Palette.Muted;
            status.Text = blockActive
                ? Locale.L("Valores já estão aplicados.",
                    "Values are already applied.", "Los valores ya están aplicados.")
                : Locale.L("Valores salvos; ligue o bloco para aplicar.",
                    "Values saved; turn on the block to apply them.",
                    "Valores guardados; activa el bloque para aplicarlos.");
        }

        private void ResetExtraValues(BrExtraGroup option, IList<TextBox> boxes, TextBlock status)
        {
            if (option == null) return;

            Dictionary<string, string> next = CopyExtraOverrides();
            bool hadOverride = false;
            for (int i = 0; i < option.Flags.Count; i++)
            {
                if (BrExtras.IsOverridden(next, option.Flags[i])) hadOverride = true;
            }

            BrExtras.ResetOverrides(next, option);
            if (hadOverride)
            {
                _state.Settings.BrExtrasValues = BrExtras.SanitizeValues(next);
                _state.Settings.Save();
                _state.Apply();
                Refresh();
                return;
            }

            if (boxes != null)
            {
                for (int i = 0; i < boxes.Count && i < option.Flags.Count; i++)
                {
                    boxes[i].Text = option.Flags[i].Value;
                    boxes[i].BorderBrush = Palette.Line;
                    boxes[i].ToolTip = string.Format(Locale.L(
                        "{0} · padrão: {1}", "{0} · default: {1}", "{0} · predeterminado: {1}"),
                        option.Flags[i].Name, option.Flags[i].Value);
                }
            }
            if (status != null)
            {
                status.Foreground = Palette.Muted;
                status.Text = Locale.L("Valores padrão restaurados.",
                    "Default values restored.", "Valores predeterminados restaurados.");
            }
        }

        private UIElement ExtraCard(BrExtraGroup option, List<string> selected,
            int index, int total)
        {
            bool active = BrExtras.IsEnabled(selected, option.Key);
            bool expanded = string.Equals(_expandedExtra, option.Key,
                StringComparison.OrdinalIgnoreCase);

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = Palette.IconBox(ExtraIcon(option.Key), 32, 15,
                Palette.AccentDim, Palette.AccentInk);
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.Margin = new Thickness(0, 1, 12, 0);
            iconBox.VerticalAlignment = VerticalAlignment.Top;
            content.Children.Add(iconBox);

            StackPanel text = new StackPanel();

            StackPanel titleLine = new StackPanel();
            titleLine.Orientation = Orientation.Horizontal;
            TextBlock title = Palette.Label(option.Title, 13, Palette.Text, FontWeights.SemiBold);
            titleLine.Children.Add(title);

            if (option.ExclusiveApi)
            {
                Border apiChip = SoftChip("API");
                apiChip.Margin = new Thickness(8, 0, 0, 0);
                apiChip.VerticalAlignment = VerticalAlignment.Center;
                titleLine.Children.Add(apiChip);
            }
            if (active)
            {
                Border activeChip = Palette.Chip(
                    Locale.L("ATIVO", "ACTIVE", "ACTIVO"), Palette.AccentInk);
                activeChip.Margin = new Thickness(8, 0, 0, 0);
                activeChip.VerticalAlignment = VerticalAlignment.Center;
                titleLine.Children.Add(activeChip);
            }
            text.Children.Add(titleLine);

            TextBlock desc = Palette.Label(option.Description, 10.5, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Margin = new Thickness(0, 3, 0, 0);
            text.Children.Add(desc);

            int edits = 0;
            for (int f = 0; f < option.Flags.Count; f++)
            {
                if (BrExtras.IsOverridden(_state.Settings.BrExtrasValues, option.Flags[f]))
                    edits++;
            }
            string metaText = string.Format(
                Locale.L("{0} flags neste bloco", "{0} flags in this block", "{0} flags en este bloque"),
                option.Flags.Count);
            if (edits > 0)
            {
                metaText += "  ·  " + string.Format(Locale.L(
                    "{0} valor(es) alterado(s)", "{0} value(s) changed", "{0} valor(es) cambiado(s)"), edits);
            }
            TextBlock meta = Palette.Label(metaText, 10,
                active || edits > 0 ? Palette.AccentInk : Palette.Muted, FontWeights.Normal);
            meta.Margin = new Thickness(0, 5, 0, 0);
            text.Children.Add(meta);

            Grid.SetColumn(text, 1);
            content.Children.Add(text);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Top;

            Button preview = Palette.MakeButton(expanded
                    ? Locale.L("Ocultar", "Hide", "Ocultar")
                    : Locale.L("Ver flags", "View flags", "Ver flags"),
                false);
            preview.Padding = new Thickness(11, 5, 11, 5);
            preview.Margin = new Thickness(0, 0, 8, 0);
            preview.Click += delegate
            {
                _expandedExtra = expanded ? string.Empty : option.Key;
                Refresh();
            };
            actions.Children.Add(preview);

            ToggleSwitch toggle = new ToggleSwitch(active);
            toggle.VerticalAlignment = VerticalAlignment.Center;
            toggle.Margin = new Thickness(0, 1, 0, 0);
            AutomationProperties.SetName(toggle, option.Title);
            toggle.Changed += delegate
            {
                if (_extrasRebuilding) return;
                _state.Settings.BrExtrasSelected = BrExtras.Toggle(
                    _state.Settings.BrExtrasSelected, option.Key);
                _state.Settings.Save();
                _state.Apply();
                _extrasRebuilding = true;
                try { Refresh(); }
                finally { _extrasRebuilding = false; }
            };
            actions.Children.Add(toggle);

            Grid.SetColumn(actions, 2);
            actions.Margin = new Thickness(12, 0, 0, 0);
            content.Children.Add(actions);

            StackPanel body = new StackPanel();
            body.Children.Add(content);

            if (expanded)
            {
                StackPanel previewList = new StackPanel();

                Grid previewHeadRow = new Grid();
                previewHeadRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                previewHeadRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock previewHead = Palette.Label(string.Format(
                    Locale.L("bloco — {0} flags", "block — {0} flags", "bloque — {0} flags"),
                    option.Flags.Count), 10, Palette.AccentInk, FontWeights.SemiBold);
                previewHeadRow.Children.Add(previewHead);

                TextBlock editHint = Palette.Label(Locale.L(
                    "valor editável só nas adicionais",
                    "value editable only on extras",
                    "valor editable solo en los adicionales"), 10, Palette.Muted, FontWeights.Normal);
                Grid.SetColumn(editHint, 1);
                previewHeadRow.Children.Add(editHint);
                previewHeadRow.Margin = new Thickness(0, 0, 0, 6);
                previewList.Children.Add(previewHeadRow);

                List<TextBox> boxes = new List<TextBox>();
                for (int i = 0; i < option.Flags.Count; i++)
                {
                    BrExtraFlag flag = option.Flags[i];
                    bool overridden = BrExtras.IsOverridden(_state.Settings.BrExtrasValues, flag);

                    Grid row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    TextBlock name = Palette.MonoLabel(flag.Name, 10.5, Palette.Text);
                    name.TextTrimming = TextTrimming.CharacterEllipsis;
                    name.Margin = new Thickness(0, 0, 10, 0);
                    name.ToolTip = flag.Name;
                    row.Children.Add(name);

                    TextBox box = Palette.MakeField(flag.Value);
                    box.Text = BrExtras.EffectiveValue(_state.Settings.BrExtrasValues, flag);
                    box.Width = 96;
                    box.MinHeight = 28;
                    box.Height = 28;
                    box.Padding = new Thickness(8, 3, 8, 3);
                    box.FontFamily = Palette.Mono;
                    box.FontSize = 10.5;
                    box.BorderBrush = overridden ? Palette.Accent : Palette.Line;
                    box.ToolTip = string.Format(Locale.L(
                        "{0} · padrão: {1}", "{0} · default: {1}", "{0} · predeterminado: {1}"),
                        flag.Name, flag.Value);
                    AutomationProperties.SetName(box, flag.Name);
                    AutomationProperties.SetHelpText(box, string.Format(Locale.L(
                        "Valor da adicional {0}; padrão {1}",
                        "Value of extra {0}; default {1}",
                        "Valor del adicional {0}; predeterminado {1}"), flag.Name, flag.Value));
                    Grid.SetColumn(box, 1);
                    row.Children.Add(box);
                    boxes.Add(box);

                    TextBlock type = Palette.MonoLabel(TypeLabel(flag.Type), 10.5, Palette.Muted);
                    type.Margin = new Thickness(8, 0, 0, 0);
                    Grid.SetColumn(type, 2);
                    row.Children.Add(type);

                    row.Margin = new Thickness(0, 2, 0, 2);
                    previewList.Children.Add(row);
                }

                StackPanel editActions = new StackPanel();
                editActions.Orientation = Orientation.Horizontal;
                editActions.Margin = new Thickness(0, 9, 0, 0);

                Button applyValues = Palette.MakeButton(
                    Locale.L("Aplicar valores", "Apply values", "Aplicar valores"), true);
                applyValues.Padding = new Thickness(11, 5, 11, 5);
                applyValues.FontSize = 10.5;
                applyValues.ToolTip = Locale.L(
                    "aplica só os valores deste bloco de adicionais; o preset ativo não muda",
                    "applies only this extra block's values; the active preset stays unchanged",
                    "aplica solo los valores de este bloque de adicionales; el preset activo no cambia");
                editActions.Children.Add(applyValues);

                Button resetValues = Palette.MakeButton(
                    Locale.L("Restaurar padrão", "Restore defaults", "Restaurar predeterminados"), false);
                resetValues.Padding = new Thickness(11, 5, 11, 5);
                resetValues.FontSize = 10.5;
                resetValues.Margin = new Thickness(8, 0, 0, 0);
                resetValues.ToolTip = Locale.L(
                    "volta este bloco aos valores originais",
                    "returns this block to its original values",
                    "vuelve este bloque a sus valores originales");
                editActions.Children.Add(resetValues);
                previewList.Children.Add(editActions);

                TextBlock editStatus = Palette.Label(string.Empty, 10,
                    Palette.Muted, FontWeights.Normal);
                editStatus.TextWrapping = TextWrapping.Wrap;
                editStatus.Margin = new Thickness(0, 7, 0, 0);
                previewList.Children.Add(editStatus);

                int blockEdits = 0;
                for (int i = 0; i < option.Flags.Count; i++)
                {
                    if (BrExtras.IsOverridden(_state.Settings.BrExtrasValues, option.Flags[i]))
                        blockEdits++;
                }
                bool blockOn = BrExtras.IsEnabled(_state.Settings.BrExtrasSelected, option.Key);
                if (blockEdits > 0)
                {
                    editStatus.Foreground = Palette.AccentInk;
                    editStatus.Text = blockOn
                        ? string.Format(Locale.L(
                            "{0} valor(es) alterado(s) só nas adicionais. Enter aplica; Esc restaura o padrão.",
                            "{0} value(s) changed only on extras. Enter applies; Esc restores defaults.",
                            "{0} valor(es) cambiado(s) solo en los adicionales. Enter aplica; Esc restaura los predeterminados."),
                            blockEdits)
                        : string.Format(Locale.L(
                            "{0} valor(es) alterado(s) salvos; este bloco está desligado, ligue-o para aplicar.",
                            "{0} changed value(s) saved; this block is off, turn it on to apply.",
                            "{0} valor(es) cambiado(s) guardado(s); este bloque está desactivado, actívalo para aplicar."),
                            blockEdits);
                }
                else if (!blockOn)
                {
                    editStatus.Text = Locale.L(
                        "Bloco desligado. Você pode deixar valores prontos; eles só entram no preset ativo quando o bloco for ligado.",
                        "Block is off. You can set values in advance; they only join the active preset once the block is on.",
                        "Bloque desactivado. Puedes dejar valores listos; solo entran en el preset activo cuando se activa el bloque.");
                }
                else
                {
                    editStatus.Text = Locale.L(
                        "Valores padrão deste bloco. Você pode alterar só o valor das adicionais; o preset não muda.",
                        "Default values for this block. You can change only the extra values; the preset stays unchanged.",
                        "Valores predeterminados de este bloque. Puedes cambiar solo el valor de los adicionales; el preset no cambia.");
                }

                applyValues.Click += delegate
                {
                    ApplyExtraValues(option, boxes, editStatus);
                };
                resetValues.Click += delegate
                {
                    ResetExtraValues(option, boxes, editStatus);
                };
                for (int i = 0; i < boxes.Count; i++)
                {
                    boxes[i].KeyDown += delegate(object sender, KeyEventArgs e)
                    {
                        if (e.Key == Key.Enter)
                        {
                            e.Handled = true;
                            ApplyExtraValues(option, boxes, editStatus);
                        }
                        else if (e.Key == Key.Escape)
                        {
                            e.Handled = true;
                            ResetExtraValues(option, boxes, editStatus);
                        }
                    };
                }

                Border previewBorder = new Border();
                previewBorder.Background = Palette.Back;
                previewBorder.BorderBrush = Palette.Line;
                previewBorder.BorderThickness = new Thickness(1);
                previewBorder.CornerRadius = new CornerRadius(8);
                previewBorder.Padding = new Thickness(11, 8, 11, 8);
                previewBorder.Margin = new Thickness(44, 10, 0, 0);
                previewBorder.Child = previewList;
                body.Children.Add(previewBorder);
            }

            Border card = Palette.SurfaceCard(body, new Thickness(16, 12, 16, 12));
            card.BorderBrush = active ? Palette.Accent : Palette.Line;
            card.Margin = new Thickness(0, 0, 0, 8);
            Palette.AttachHoverLift(card, -2);
            return Palette.WithShine(card, index, total);
        }

        private static string ExtraIcon(string key)
        {
            switch (key)
            {
                case "dpi-shift-f5":
                case "small-shift-f5-text":
                    return "M4 4 H20 V8 H4 Z M4 10 H20 V14 H4 Z M4 16 H14 V20 H4 Z";
                case "api-d3d11":
                case "api-d3d10":
                case "api-vulkan":
                    return "M8 2 H10 V6 H8 Z M14 2 H16 V6 H14 Z M8 18 H10 V22 H8 Z M14 18 H16 V22 H14 Z M2 8 H6 V10 H2 Z M2 14 H6 V16 H2 Z M18 8 H22 V10 H18 Z M18 14 H22 V16 H18 Z M6 6 H18 V18 H6 Z";
                case "textures":
                    return "M4 5 H20 V19 H4 Z M5.5 17 L9.5 11 L12.5 15 L15 12.5 L18.5 17 Z M15.5 9 A1.5 1.5 0 1 1 18.5 9 A1.5 1.5 0 1 1 15.5 9 Z";
                case "light-fx":
                case "voxel-light":
                    return "M12 3 L14 9 L20 12 L14 15 L12 21 L10 15 L4 12 L10 9 Z";
                case "grass-lod":
                    return "M3 19 L7 8 L9 13 L12 5 L15 13 L17 8 L21 19 Z";
                case "culling-cache":
                    return "M12 5 C6 5 2 12 2 12 C2 12 6 19 12 19 C18 19 22 12 22 12 C22 12 18 5 12 5 Z M12 9 A3 3 0 1 0 12 15 A3 3 0 1 0 12 9 Z";
                case "fast-f3":
                    return "M13 2 L4 14 H11 L10 22 L20 9 H13 Z";
                case "gray-sky":
                    return "M6 18 H18 A3.5 3.5 0 0 0 18 11 A5.5 5.5 0 0 0 7.2 10 A4 4 0 0 0 6 18 Z";
                case "skipmips-line-gk":
                    return "M11 2 H13 V9 H20 V11 H13 V20 H11 V11 H4 V9 H11 Z";
                case "show-fps":
                    return "M4 18 V10 H7 V18 Z M10.5 18 V6 H13.5 V18 Z M17 18 V13 H20 V18 Z";
                case "kilopixels":
                    return "M4 5 H20 V19 H4 Z M7 8 H10 V11 H7 Z M14 8 H17 V11 H14 Z M7 13 H10 V16 H7 Z M14 13 H17 V16 H14 Z";
                default:
                    return "M4 19 L19 4 L21 6 L6 21 Z";
            }
        }

        private static Border SoftChip(string text)
        {
            Border chip = new Border();
            chip.Background = Palette.PanelAlt;
            chip.BorderBrush = Palette.Line;
            chip.BorderThickness = new Thickness(1);
            chip.CornerRadius = new CornerRadius(20);
            chip.Padding = new Thickness(9, 2, 9, 2);
            chip.Child = Palette.Label(text, 10, Palette.TextSoft, FontWeights.SemiBold);
            return chip;
        }

        private Button MakeTabButton(string text, bool active)
        {
            Button button = Palette.MakeButton(text, false);
            button.Padding = new Thickness(18, 8, 18, 8);
            button.Margin = new Thickness(0, 0, 4, 0);
            button.FontSize = 12;
            button.FontWeight = FontWeights.SemiBold;
            AutomationProperties.SetName(button, text);
            if (active)
                Palette.SetButtonBase(button, Palette.Accent, Palette.Accent,
                    Palette.PrimaryButtonText, Palette.AccentHover, Palette.AccentHover,
                    Palette.PrimaryButtonText);
            else
                Palette.SetButtonBase(button, Brushes.Transparent, Brushes.Transparent,
                    Palette.TextSoft, Palette.PanelAlt, Palette.Line, Palette.Text);
            return button;
        }

        private Border BuildTabs()
        {
            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;

            _tabPresets = MakeTabButton(Locale.L("Presets da BR", "BR presets", "Presets de BR"), true);
            _tabPresets.Click += delegate { SwitchTab(false); };
            row.Children.Add(_tabPresets);

            _tabExtras = MakeTabButton(Locale.L("BR adicionais", "BR extras", "BR adicionales"), false);
            _tabExtras.Margin = new Thickness(0);
            _tabExtras.Click += delegate { SwitchTab(true); };
            row.Children.Add(_tabExtras);

            Border bar = new Border();
            bar.Background = Palette.Back;
            bar.BorderBrush = Palette.Line;
            bar.BorderThickness = new Thickness(1);
            bar.CornerRadius = new CornerRadius(12);
            bar.Padding = new Thickness(4);
            bar.Margin = new Thickness(0, 0, 0, 12);
            bar.HorizontalAlignment = HorizontalAlignment.Left;
            bar.Child = row;
            return bar;
        }

        private void UpdateTabs()
        {
            if (_tabPresets == null || _tabExtras == null) return;

            string presetsLabel = Locale.L("Presets da BR", "BR presets", "Presets de BR");
            string extrasLabel = Locale.L("BR adicionais", "BR extras", "BR adicionales");
            if ((_tabPresets.Content as string) != presetsLabel)
            {
                _tabPresets.Content = presetsLabel;
                AutomationProperties.SetName(_tabPresets, presetsLabel);
            }
            if ((_tabExtras.Content as string) != extrasLabel)
            {
                _tabExtras.Content = extrasLabel;
                AutomationProperties.SetName(_tabExtras, extrasLabel);
            }

            if (_extrasTab)
                Palette.SetButtonBase(_tabExtras, Palette.Accent, Palette.Accent,
                    Palette.PrimaryButtonText, Palette.AccentHover, Palette.AccentHover,
                    Palette.PrimaryButtonText);
            else
                Palette.SetButtonBase(_tabExtras, Brushes.Transparent, Brushes.Transparent,
                    Palette.TextSoft, Palette.PanelAlt, Palette.Line, Palette.Text);

            if (_extrasTab)
                Palette.SetButtonBase(_tabPresets, Brushes.Transparent, Brushes.Transparent,
                    Palette.TextSoft, Palette.PanelAlt, Palette.Line, Palette.Text);
            else
                Palette.SetButtonBase(_tabPresets, Palette.Accent, Palette.Accent,
                    Palette.PrimaryButtonText, Palette.AccentHover, Palette.AccentHover,
                    Palette.PrimaryButtonText);
        }

        private UIElement BuildHeader()
        {
            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;

            _heroCount = Palette.Label(PresetCountText(0), 10.5, Palette.Text, FontWeights.Normal);

            Border pill = new Border();
            pill.Background = Palette.Scrim;
            pill.BorderBrush = Palette.Line;
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(11, 4, 13, 4);
            pill.VerticalAlignment = VerticalAlignment.Center;

            StackPanel line = new StackPanel();
            line.Orientation = Orientation.Horizontal;
            line.VerticalAlignment = VerticalAlignment.Center;
            Border dot = Palette.Dot(Palette.Accent, 6);
            dot.Margin = new Thickness(0, 0, 7, 0);
            line.Children.Add(dot);
            line.Children.Add(_heroCount);
            pill.Child = line;
            right.Children.Add(pill);

            return Palette.Hero("Presets",
                Locale.L("conjuntos salvos, prontos para carregar", "saved sets, ready to load", "conjuntos guardados, listos para cargar"),
                IconPreset, right, 2);
        }

        private static string PresetCountText(int count)
        {
            return string.Format(Locale.L("{0} salvo(s)", "{0} saved", "{0} guardado(s)"), count);
        }

        private UIElement BuildToolbar()
        {
            Grid bar = new Grid();
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;

            Button save = Palette.MakeButton(Locale.L("Salvar conjunto atual", "Save current set", "Guardar conjunto actual"), true);
            save.Margin = new Thickness(0, 0, 8, 0);
            save.Click += delegate
            {
                TextPromptDialog dialog = new TextPromptDialog(
                    Locale.L("Salvar preset", "Save preset", "Guardar preset"),
                    Locale.L("nome do preset", "preset name", "nombre del preset"),
                    Locale.L("meu-preset", "my-preset", "mi-preset"));
                dialog.Owner = Window.GetWindow(this);
                if (dialog.ShowDialog() != true) return;
                if (_state.SavePreset(dialog.ValueText)) Refresh();
            };
            actions.Children.Add(save);

            Button open = Palette.MakeButton(Locale.L("Abrir pasta", "Open folder", "Abrir carpeta"), false);
            open.Margin = new Thickness(0);
            open.Click += delegate
            {
                try
                {
                    ClientSettings.EnsureFolders();
                    System.Diagnostics.Process.Start("explorer.exe",
                        "\"" + ClientSettings.PresetDir + "\"");
                }
                catch (Exception ex)
                {
                    _state.Log("WARN", Locale.L("não abriu a pasta: ", "could not open the folder: ", "no se abrió la carpeta: ") + ex.Message);
                }
            };
            actions.Children.Add(open);
            bar.Children.Add(actions);

            TextBlock hint = Palette.Label(
                Locale.L("os presets ficam na pasta de dados do BRstrap", "presets live in the BRstrap data folder",
                    "los presets están en la carpeta de datos de BRstrap"),
                10, Palette.Muted, FontWeights.Normal);
            hint.HorizontalAlignment = HorizontalAlignment.Right;
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.Margin = new Thickness(12, 0, 4, 0);
            Grid.SetColumn(hint, 1);
            bar.Children.Add(hint);

            Border shell = Palette.SurfaceCard(bar, new Thickness(14, 10, 14, 10));
            shell.Margin = new Thickness(0, 0, 0, 12);
            return shell;
        }

        private UIElement Row(string name, int index, int total)
        {
            List<KeyValuePair<string, string>> flags = Library.LoadSet(Library.PresetPath(name));
            string stamp = Locale.L("sem data", "no date", "sin fecha");
            bool active = string.Equals(_state.ActivePreset, name,
                StringComparison.OrdinalIgnoreCase);

            try
            {
                FileInfo info = new FileInfo(Library.PresetPath(name));
                if (info.Exists) stamp = info.LastWriteTime.ToString("dd/MM/yyyy HH:mm",
                    CultureInfo.InvariantCulture);
            }
            catch (IOException)
            {
            }

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = Palette.IconBox(IconPreset, 34, 16, Palette.AccentDim, Palette.AccentInk);
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.BorderBrush = Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.Margin = new Thickness(0, 0, 11, 0);
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            Palette.AttachScaleHover(iconBox, 1.08);
            content.Children.Add(iconBox);

            StackPanel text = new StackPanel();
            text.VerticalAlignment = VerticalAlignment.Center;

            StackPanel titleLine = new StackPanel();
            titleLine.Orientation = Orientation.Horizontal;
            titleLine.Children.Add(Palette.Label(name, 13, Palette.Text, FontWeights.SemiBold));
            if (active)
            {
                Border chip = Palette.Chip(Locale.L("ATIVO", "ACTIVE", "ACTIVO"), Palette.AccentInk);
                chip.Margin = new Thickness(8, 0, 0, 0);
                chip.VerticalAlignment = VerticalAlignment.Center;
                titleLine.Children.Add(chip);
            }
            text.Children.Add(titleLine);

            TextBlock sub = Palette.Label(string.Format(
                Locale.L("{0} flags  ·  {1}", "{0} flags  ·  {1}", "{0} flags  ·  {1}"),
                flags.Count, stamp), 10.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(sub);
            Grid.SetColumn(text, 1);
            content.Children.Add(text);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.VerticalAlignment = VerticalAlignment.Center;

            Button load = Palette.MakeButton(Locale.L("Carregar", "Load", "Cargar"), true);
            load.Padding = new Thickness(12, 5, 12, 5);
            load.Click += delegate
            {
                _state.LoadPreset(name);
                Refresh();
            };
            buttons.Children.Add(load);

            Button remove = Palette.MakeButton(Locale.L("Apagar", "Delete", "Eliminar"), false);
            remove.Padding = new Thickness(12, 5, 12, 5);
            remove.Margin = new Thickness(0);
            remove.Click += delegate
            {
                MessageBoxResult answer = MessageBox.Show(
                    string.Format(Locale.L("Apagar o preset \"{0}\"?", "Delete the preset \"{0}\"?", "¿Eliminar el preset \"{0}\"?"), name),
                    "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes) return;

                try
                {
                    File.Delete(Library.PresetPath(name));
                    Library.UnregisterBrPreset(name);
                    _state.ForgetPresets();
                    if (string.Equals(_state.ActivePreset, name,
                        StringComparison.OrdinalIgnoreCase))
                        _state.ForgetActivePreset();
                    _state.Log("OK", Locale.L("preset apagado: ", "preset deleted: ", "preset eliminado: ") + name);
                }
                catch (IOException ex)
                {
                    _state.Log("WARN", Locale.L("não apagou o preset: ", "could not delete the preset: ", "no se eliminó el preset: ") + ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _state.Log("WARN", Locale.L("não apagou o preset: ", "could not delete the preset: ", "no se eliminó el preset: ") + ex.Message);
                }
                Refresh();
            };
            buttons.Children.Add(remove);

            Grid.SetColumn(buttons, 2);
            content.Children.Add(buttons);

            Border card = Palette.SurfaceCard(content, new Thickness(16, 12, 16, 12));
            card.BorderBrush = active ? Palette.Accent : Palette.Line;
            card.Margin = new Thickness(0, 0, 0, 8);
            Palette.AttachHoverLift(card, -2);
            return Palette.WithShine(card, index, total);
        }
    }
}
