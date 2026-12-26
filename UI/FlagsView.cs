// Flags page: custom entry form, saved flag table, import/export, apply.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class FlagsView : Grid
    {
        private const string IconFlag = "M6 3 L18 3 L18 21 L12 17 L6 21 Z";
        // Closed outline: CardHead renders filled glyphs, so an open stroke
        // path here produced an empty tile.
        private const string IconPlus = "M10 4 H14 V10 H20 V14 H14 V20 H10 V14 H4 V10 H10 Z";

        private readonly AppState _state;
        private readonly TextBox _search;
        private readonly TextBox _newName;
        private readonly TextBox _newValue;
        private readonly ComboBox _newType;
        private readonly ComboBox _typeFilter;
        private readonly ComboBox _scopeFilter;
        private readonly TextBox _prefixFilter;
        private readonly ListCollectionView _view;
        private readonly ListBox _list;
        private readonly StackPanel _empty;
        private readonly TextBlock _statusRoblox;
        private readonly TextBlock _statusMemory;
        private readonly TextBlock _statusOffsets;
        private readonly TextBlock _statusCount;
        private readonly TextBlock _pendingText;
        private readonly TextBlock _statusLine;
        private Button _addButton;
        private Button _importButton;
        private Button _revertButton;
        private TextBlock _presetNotice;
        private TextBlock _emptyHint;

        public FlagsView(AppState state)
        {
            _state = state;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _statusRoblox = Palette.Label(string.Empty, 11.5, Palette.Muted, FontWeights.Normal);
            _statusMemory = Palette.Label(string.Empty, 11.5, Palette.Muted, FontWeights.Normal);
            _statusOffsets = Palette.Label(string.Empty, 11.5, Palette.Muted, FontWeights.Normal);
            _statusCount = Palette.Label(string.Empty, 11.5, Palette.Muted, FontWeights.Normal);
            _statusRoblox.Margin = new Thickness(0, 0, 18, 0);
            _statusMemory.Margin = new Thickness(0, 0, 18, 0);
            _statusOffsets.Margin = new Thickness(0, 0, 18, 0);

            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            Children.Add(header);

            _newName = Palette.MakeField(Locale.L("NomeDaFlag", "FlagName", "NombreDeFlag"));
            _newName.FontFamily = Palette.Mono;
            _newValue = Palette.MakeField(Locale.L("true, 240, texto", "true, 240, text", "true, 240, texto"));
            _newValue.FontFamily = Palette.Mono;
            _newType = Palette.MakeCombo("String", "Int", "Bool");
            _newType.Width = 108;

            _typeFilter = Palette.MakeCombo(Locale.L("Todos", "All", "Todos"), "String", "Int", "Bool");
            _typeFilter.Width = 112;
            _scopeFilter = Palette.MakeCombo(
                Locale.L("Todas", "All", "Todas"),
                Locale.L("Marcadas", "Enabled", "Marcadas"),
                Locale.L("Não marcadas", "Disabled", "Desmarcadas"),
                Locale.L("Só alteradas", "Changed only", "Solo cambiadas"),
                Locale.L("Do preset", "In preset", "Del preset"),
                Locale.L("Fora do preset", "Outside preset", "Fuera del preset"));
            _scopeFilter.Width = 150;
            _scopeFilter.SelectedIndex = 0;
            _prefixFilter = Palette.MakeField(Locale.L("prefixo (DFInt)", "prefix (DFInt)", "prefijo (DFInt)"));
            _prefixFilter.Width = 140;
            _prefixFilter.FontFamily = Palette.Mono;
            _pendingText = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _pendingText.Margin = new Thickness(10, 0, 0, 0);

            UIElement addCard = BuildAddCard();
            Grid.SetRow(addCard, 1);
            Children.Add(addCard);

            _search = Palette.MakeField(Locale.L("buscar nas flags salvas", "search saved flags", "buscar en las flags guardadas"));
            _search.TextChanged += delegate { _view.Refresh(); UpdateStatus(); };
            _prefixFilter.TextChanged += delegate { _view.Refresh(); UpdateStatus(); };

            _view = new ListCollectionView(_state.Loaded);
            _view.Filter = Filter;
            _typeFilter.SelectionChanged += delegate
            {
                _view.Refresh();
                UpdateStatus();
            };
            _scopeFilter.SelectionChanged += delegate
            {
                _view.Refresh();
                UpdateStatus();
            };

            _list = new ListBox();
            _list.ItemsSource = _view;
            _list.Background = Brushes.Transparent;
            _list.BorderThickness = new Thickness(0);
            _list.Foreground = Palette.Text;
            _list.FontFamily = Palette.Ui;
            _list.ItemTemplate = RowTemplate();
            _list.ItemContainerStyle = RowStyle();
            _list.SelectionMode = SelectionMode.Extended;
            VirtualizingStackPanel.SetIsVirtualizing(_list, true);
            VirtualizingStackPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_list, true);
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            _list.Padding = new Thickness(0);
            _list.ItemContainerGenerator.StatusChanged += delegate
            {
                if (_list.ItemContainerGenerator.Status !=
                    System.Windows.Controls.Primitives.GeneratorStatus.ContainersGenerated)
                    return;
                Dispatcher.BeginInvoke(new Action(delegate { Palette.SkinTree(_list); }),
                    DispatcherPriority.Loaded);
            };
            _list.Loaded += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { Palette.SkinTree(_list); }),
                    DispatcherPriority.Loaded);
            };
            _list.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Delete) return;

                // Delete inside the value field (or any editor) must edit the
                // text, not remove the selected flags.
                if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;

                RemoveSelected();
                e.Handled = true;
            };

            UIElement listHeader = BuildListHeader();
            Grid.SetRow(listHeader, 2);
            Children.Add(listHeader);

            UIElement toolbar = BuildToolbar();
            Grid.SetRow(toolbar, 3);
            Children.Add(toolbar);

            UIElement table = BuildTable();
            Grid.SetRow(table, 4);
            Children.Add(table);

            _statusLine = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _statusLine.Margin = new Thickness(2, 6, 0, 0);
            Grid.SetRow(_statusLine, 5);
            Children.Add(_statusLine);

            _empty = BuildEmpty();
            Grid.SetRow(_empty, 4);
            Children.Add(_empty);

            state.Changed += Refresh;
            _state.Loaded.CollectionChanged += OnLoadedCollectionChanged;
            HookLoadedEntries();
            Refresh();

            // The shell rebuilds pages when the language or visual mode
            // changes. Detach from the long-lived state so the replaced view
            // can be collected and never runs callbacks against dead controls.
            Unloaded += delegate
            {
                state.Changed -= Refresh;
                _state.Loaded.CollectionChanged -= OnLoadedCollectionChanged;
                for (int i = 0; i < _state.Loaded.Count; i++)
                {
                    FlagEntry entry = _state.Loaded[i];
                    if (entry != null) entry.PropertyChanged -= OnEntryPropertyChanged;
                }
            };
        }

        private void OnLoadedCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                for (int i = 0; i < e.OldItems.Count; i++)
                {
                    FlagEntry entry = e.OldItems[i] as FlagEntry;
                    if (entry != null) entry.PropertyChanged -= OnEntryPropertyChanged;
                }
            }

            if (e.NewItems != null)
            {
                for (int i = 0; i < e.NewItems.Count; i++)
                {
                    FlagEntry entry = e.NewItems[i] as FlagEntry;
                    if (entry != null)
                    {
                        entry.PropertyChanged -= OnEntryPropertyChanged;
                        entry.PropertyChanged += OnEntryPropertyChanged;
                    }
                }
            }

            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                HookLoadedEntries();
            }

            Refresh();
        }

        private void HookLoadedEntries()
        {
            for (int i = 0; i < _state.Loaded.Count; i++)
            {
                FlagEntry entry = _state.Loaded[i];
                if (entry == null) continue;
                entry.PropertyChanged -= OnEntryPropertyChanged;
                entry.PropertyChanged += OnEntryPropertyChanged;
            }
        }

        private void OnEntryPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null) return;
            if (e.PropertyName == "Value" || e.PropertyName == "Include" || e.PropertyName == "Type" ||
                e.PropertyName == "Name" || e.PropertyName == "ValueLocked")
            {
                UpdateStatus();
                if (NeedsPendingRefresh()) _view.Refresh();
            }
        }

        private const int ScopePending = 3;

        private bool NeedsPendingRefresh()
        {
            return _scopeFilter != null && _scopeFilter.SelectedIndex == ScopePending;
        }

        public void Refresh()
        {
            _view.Refresh();
            UpdateStatus();
            ApplyPresetLock();
            _empty.Visibility = _state.Loaded.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // Preset-only mode turns the page into a read-only view of the current
        // set: flags enter through the Presets page, never by typing or import.
        private void ApplyPresetLock()
        {
            bool locked = _state.Settings.PresetOnly;
            double dim = locked ? 0.45 : 1.0;

            _newName.IsEnabled = !locked;
            _newValue.IsEnabled = !locked;
            _newType.IsEnabled = !locked;
            _newName.Opacity = dim;
            _newValue.Opacity = dim;
            _newType.Opacity = dim;

            // Both buttons keep their own palette shell: MakeToolbarButton
            // swaps to the neutral disabled colors when IsEnabled flips, so
            // only the tooltip lives here. Their Opacity stays at 1 so the
            // off-state text remains readable.
            if (_addButton != null)
            {
                _addButton.IsEnabled = !locked;
                _addButton.ToolTip = locked
                    ? Locale.L("desativado no modo presets", "disabled in preset mode", "desactivado en modo presets")
                    : null;
            }

            if (_importButton != null)
            {
                _importButton.IsEnabled = !locked;
                _importButton.ToolTip = locked
                    ? Locale.L("desativado no modo presets", "disabled in preset mode", "desactivado en modo presets")
                    : null;
            }

            // One amber notice under the form, instead of repeating the same
            // sentence in the card header as well.
            if (_presetNotice != null)
                _presetNotice.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;

            if (_emptyHint != null)
            {
                _emptyHint.Text = locked
                    ? Locale.L("Modo presets ativo: carregue um preset na página Presets.",
                        "Preset mode is on: load a preset on the Presets page.",
                        "Modo presets activo: carga un preset en la página Presets.")
                    : Locale.L("Adicione acima, cole um bloco ou importe um JSON.",
                        "Add one above, paste a block or import a JSON.",
                        "Agrega una arriba, pega un bloque o importa un JSON.");
            }
        }

        private void UpdateStatus()
        {
            bool locked = _state.Settings.PresetOnly;
            int visible = 0;
            for (int i = 0; i < _state.Loaded.Count; i++)
                if (Filter(_state.Loaded[i])) visible++;

            // The memory badge stays hidden in preset-only mode: the watchdog is
            // inactive and there is no memory target to report.
            if (!locked)
            {
                _statusMemory.Visibility = Visibility.Visible;
                if (_state.MemoryRunning)
                {
                    _statusMemory.Text = Locale.L("Memória: ", "Memory: ", "Memoria: ") +
                        _state.MemoryApplied + "/" + _state.MemoryTotal;
                    _statusMemory.Foreground = _state.MemoryApplied > 0 ? Palette.Good : Palette.Warn;
                }
                else
                {
                    _statusMemory.Text = Locale.L("Memória: pronto", "Memory: ready", "Memoria: lista");
                    _statusMemory.Foreground = Palette.Muted;
                }
            }
            else
            {
                _statusMemory.Visibility = Visibility.Collapsed;
            }

            _statusOffsets.Text = "Offsets: " + _state.Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture);
            _statusCount.Text = visible.ToString(CultureInfo.InvariantCulture) + " / " +
                                _state.Loaded.Count.ToString(CultureInfo.InvariantCulture) + " FastFlags";

            int pending = _state.PendingChangesTotal();
            if (_pendingText != null)
            {
                _pendingText.Text = pending > 0
                    ? string.Format(Locale.L("{0} mudança(s) não aplicada(s)", "{0} unapplied change(s)", "{0} cambio(s) sin aplicar"),
                        pending.ToString(CultureInfo.InvariantCulture))
                    : Locale.L("sem mudanças pendentes", "no pending changes", "sin cambios pendientes");
                _pendingText.Foreground = pending > 0 ? Palette.Warn : Palette.Muted;
            }
            if (_revertButton != null)
            {
                _revertButton.IsEnabled = pending > 0;
                _revertButton.Opacity = pending > 0 ? 1.0 : 0.55;
            }

            if (_statusLine != null)
            {
                string lastApply = _state.LastApplyText;
                if (string.IsNullOrEmpty(lastApply) || string.Equals(lastApply, "nunca", StringComparison.OrdinalIgnoreCase))
                    lastApply = Locale.L("nunca", "never", "nunca");
                string apply = Locale.L("Última aplicação: ", "Last apply: ", "Última aplicación: ") + lastApply;
                _statusLine.Text = visible == _state.Loaded.Count
                    ? apply
                    : string.Format(Locale.L("filtro: {0} de {1} | {2}", "filter: {0} of {1} | {2}", "filtro: {0} de {1} | {2}"),
                        visible, _state.Loaded.Count, apply);
            }
        }

        private bool Filter(object item)
        {
            FlagEntry entry = item as FlagEntry;
            if (entry == null) return false;

            if (!IsAllTypes())
            {
                string type = _typeFilter.SelectedItem as string;
                if (!string.Equals(entry.TypeLabel, type, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            int scope = _scopeFilter == null ? 0 : _scopeFilter.SelectedIndex;
            if (scope == 1 && !entry.Include) return false;
            if (scope == 2 && entry.Include) return false;
            if (scope == 3 && !_state.IsPending(entry)) return false;
            if (scope == 4 && !_state.IsInSavedPresets(entry.Name)) return false;
            if (scope == 5 && _state.IsInSavedPresets(entry.Name)) return false;

            string prefix = _prefixFilter == null ? string.Empty : (_prefixFilter.Text ?? string.Empty).Trim();
            if (prefix.Length > 0 &&
                entry.Name.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) != 0)
                return false;

            string needle = (_search.Text ?? string.Empty).Trim();
            if (needle.Length == 0) return true;

            return entry.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   entry.Value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   entry.TypeLabel.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   entry.OriginLabel.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool IsAllTypes()
        {
            return _typeFilter == null || _typeFilter.SelectedIndex <= 0;
        }
        // ---------- header ----------

        private UIElement BuildHeader()
        {
            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;
            right.Children.Add(_statusRoblox);
            right.Children.Add(_statusMemory);
            right.Children.Add(_statusOffsets);

            return Palette.Hero("FastFlags",
                Locale.L("fastflags salvas | aplicação na memória + ClientAppSettings",
                    "saved fastflags | memory overlay + ClientAppSettings",
                    "fastflags guardadas | aplicación en memoria + ClientAppSettings"),
                IconFlag, right, 1);
        }

        // ---------- add form ----------

        private UIElement BuildAddCard()
        {
            StackPanel body = new StackPanel();

            Border badge = new Border();
            badge.Background = Palette.AccentDim;
            badge.CornerRadius = new CornerRadius(20);
            badge.Padding = new Thickness(9, 2, 9, 2);
            badge.VerticalAlignment = VerticalAlignment.Center;
            TextBlock badgeText = Palette.Label("CUSTOM", 10, Palette.NavActiveText, FontWeights.SemiBold);
            badge.Child = badgeText;

            TextBlock addSub = Palette.Label(
                Locale.L("cria uma entrada personalizada de FastFlag, ou usa o catálogo",
                    "creates a custom FastFlag entry, or use the catalog",
                    "crea una entrada personalizada de FastFlag, o usa el catálogo"),
                10.5, Palette.Muted, FontWeights.Normal);
            body.Children.Add(Palette.CardHead(IconPlus, Locale.L("NOVA FASTFLAG", "NEW FASTFLAG", "NUEVA FASTFLAG"), addSub, badge));

            Grid row = new Grid();
            row.Margin = new Thickness(0, 10, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel nameBox = new StackPanel();
            nameBox.Children.Add(Palette.Label(Locale.L("Nome da flag", "Flag name", "Nombre de la flag"),
                9.5, Palette.Muted, FontWeights.SemiBold));
            _newName.Margin = new Thickness(0, 4, 0, 0);
            nameBox.Children.Add(_newName);
            row.Children.Add(nameBox);

            StackPanel valueBox = new StackPanel();
            valueBox.Children.Add(Palette.Label(Locale.L("Valor", "Value", "Valor"), 9.5, Palette.Muted, FontWeights.SemiBold));
            _newValue.Margin = new Thickness(0, 4, 0, 0);
            valueBox.Children.Add(_newValue);
            Grid.SetColumn(valueBox, 2);
            row.Children.Add(valueBox);

            StackPanel typeBox = new StackPanel();
            typeBox.Children.Add(Palette.Label(Locale.L("Tipo", "Type", "Tipo"), 9.5, Palette.Muted, FontWeights.SemiBold));
            _newType.Margin = new Thickness(0, 4, 0, 0);
            typeBox.Children.Add(_newType);
            Grid.SetColumn(typeBox, 4);
            row.Children.Add(typeBox);

            _addButton = Palette.MakeToolbarButton(Locale.L("Adicionar", "Add", "Agregar"), Palette.ToolbarKind.Primary);
            _addButton.Padding = new Thickness(16, 7, 16, 7);
            _addButton.Margin = new Thickness(0, 0, 0, 0);
            _addButton.VerticalAlignment = VerticalAlignment.Bottom;
            _addButton.Click += delegate { AddFromForm(); };
            Grid.SetColumn(_addButton, 6);
            row.Children.Add(_addButton);

            body.Children.Add(row);

            _presetNotice = Palette.Label(
                Locale.L(
                    "MODO PRESETS ATIVO: valores, adicionar e importar estão desativados. " +
                    "Carregue um preset na página Presets ou desative o modo.",
                    "PRESET MODE ON: values, adding and importing are disabled. " +
                    "Load a preset on the Presets page or turn the mode off.",
                    "MODO PRESETS ACTIVO: valores, agregar e importar están desactivados. " +
                    "Carga un preset en la página Presets o desactiva el modo."),
                10, Palette.Amber, FontWeights.Normal);
            _presetNotice.Margin = new Thickness(0, 7, 0, 0);
            _presetNotice.TextWrapping = TextWrapping.Wrap;
            _presetNotice.Visibility = Visibility.Collapsed;
            body.Children.Add(_presetNotice);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 0, 3);
        }

        private FlagType SelectedType()
        {
            if (_newType.SelectedIndex == 1) return FlagType.Number;
            if (_newType.SelectedIndex == 2) return FlagType.Toggle;
            return FlagType.Text;
        }

        private void AddFromForm()
        {
            if (_state.Settings.PresetOnly)
            {
                _state.Log("WARN", Locale.L("modo presets: adicionar flags está bloqueado; carregue um preset na página Presets",
                    "preset mode: adding flags is locked; load a preset on the Presets page",
                    "modo presets: agregar flags está bloqueado; carga un preset en la página Presets"));
                return;
            }

            string name = (_newName.Text ?? string.Empty).Trim();
            string value = (_newValue.Text ?? string.Empty).Trim();

            if (name.Length == 0)
            {
                _state.Log("WARN", Locale.L("nome da flag vazio", "flag name is empty", "nombre de la flag vacío"));
                return;
            }

            for (int i = 0; i < name.Length; i++)
            {
                if (!char.IsWhiteSpace(name[i])) continue;
                _state.Log("WARN", Locale.L("o nome da flag não pode ter espaço", "the flag name cannot contain spaces",
                    "el nombre de la flag no puede tener espacios"));
                return;
            }

            FlagEntry entry = _state.Add(name, value, SelectedType(), "custom");
            if (entry == null) return;

            _state.Save();
            _state.Log("OK", Locale.L("flag adicionada: ", "flag added: ", "flag agregada: ") + entry.Name + " = " +
                             entry.EffectiveText + " (" + entry.TypeLabel + ")");

            _newName.Text = string.Empty;
            _newValue.Text = string.Empty;
            _newName.Focus();

            Refresh();
            _list.ScrollIntoView(entry);
        }

        // ---------- list header + toolbar ----------

        private UIElement BuildListHeader()
        {
            Grid bar = new Grid();
            bar.Margin = new Thickness(0, 0, 0, 8);
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;
            left.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(Palette.Label(Locale.L("FASTFLAGS SALVAS", "SAVED FASTFLAGS", "FASTFLAGS GUARDADAS"),
                10, Palette.Text, FontWeights.SemiBold));
            _statusCount.Margin = new Thickness(8, 0, 0, 0);
            left.Children.Add(_statusCount);
            if (_pendingText != null) left.Children.Add(_pendingText);
            bar.Children.Add(left);

            Grid.SetColumn(_search, 1);
            bar.Children.Add(_search);

            Grid.SetColumn(_typeFilter, 3);
            bar.Children.Add(_typeFilter);

            Grid.SetColumn(_scopeFilter, 5);
            bar.Children.Add(_scopeFilter);

            Grid.SetColumn(_prefixFilter, 7);
            bar.Children.Add(_prefixFilter);

            return bar;
        }

        private UIElement BuildToolbar()
        {
            StackPanel body = new StackPanel();

            // Top tier: the primary action and the file actions sit in a single
            // left-to-right sequence, mirroring the utility row below.
            Grid primary = new Grid();
            primary.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            primary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            string applyText = Locale.L("Aplicar no Roblox", "Apply to Roblox", "Aplicar en Roblox");
            Button apply = Palette.MakeToolbarButton(applyText, Palette.ToolbarKind.Primary);
            System.Windows.Automation.AutomationProperties.SetName(apply, applyText);
            apply.Content = ApplyLabel(applyText);
            apply.Padding = new Thickness(16, 8, 18, 8);
            apply.Margin = new Thickness(0);
            apply.Click += delegate
            {
                ApplyResult result = _state.Apply();
                if (result != null) Refresh();
            };
            primary.Children.Add(apply);

            StackPanel files = new StackPanel();
            files.Orientation = Orientation.Horizontal;
            files.HorizontalAlignment = HorizontalAlignment.Left;
            files.VerticalAlignment = VerticalAlignment.Center;
            files.Margin = new Thickness(10, 0, 0, 0);

            Button save = Palette.MakeToolbarButton(Locale.L("Salvar", "Save", "Guardar"), Palette.ToolbarKind.Ghost);
            save.Margin = new Thickness(0, 0, 6, 0);
            save.Click += delegate { SavePreset(); };
            files.Children.Add(save);

            _importButton = Palette.MakeToolbarButton(Locale.L("Importar", "Import", "Importar"), Palette.ToolbarKind.Ghost);
            _importButton.Margin = new Thickness(0, 0, 6, 0);
            _importButton.Click += delegate { Import(); };
            files.Children.Add(_importButton);

            Button export = Palette.MakeToolbarButton(Locale.L("Exportar", "Export", "Exportar"), Palette.ToolbarKind.Ghost);
            export.Margin = new Thickness(0);
            export.Click += delegate { Export(); };
            files.Children.Add(export);

            Grid.SetColumn(files, 1);
            primary.Children.Add(files);
            body.Children.Add(primary);

            Border divider = new Border();
            divider.Height = 1;
            divider.Background = Palette.Line;
            divider.Margin = new Thickness(0, 10, 0, 8);
            body.Children.Add(divider);

            // Bottom tier: selection and maintenance on the left, destructive
            // actions isolated on the right.
            Grid utility = new Grid();
            utility.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            utility.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            utility.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            utility.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            utility.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel tools = new StackPanel();
            tools.Orientation = Orientation.Horizontal;
            tools.VerticalAlignment = VerticalAlignment.Center;

            Button all = Palette.MakeToolbarButton(Locale.L("Selecionar tudo", "Select all", "Seleccionar todo"), Palette.ToolbarKind.Ghost);
            all.Margin = new Thickness(0, 0, 6, 0);
            all.Click += delegate { SelectAll(true); };
            tools.Children.Add(all);

            Button scan = Palette.MakeToolbarButton(Locale.L("Escanear Offsets (Day-0)", "Scan Offsets (Day-0)", "Escanear Offsets (Day-0)"), Palette.ToolbarKind.Ghost);
            scan.Margin = new Thickness(0, 0, 6, 0);
            scan.Click += delegate { ScanOffsets(); };
            tools.Children.Add(scan);

            _revertButton = Palette.MakeToolbarButton(Locale.L("Reverter sessão", "Revert session", "Revertir sesión"), Palette.ToolbarKind.Ghost);
            _revertButton.Margin = new Thickness(0);
            _revertButton.Click += delegate { RevertSession(); };
            tools.Children.Add(_revertButton);
            utility.Children.Add(tools);

            StackPanel danger = new StackPanel();
            danger.Orientation = Orientation.Horizontal;
            danger.HorizontalAlignment = HorizontalAlignment.Right;
            danger.VerticalAlignment = VerticalAlignment.Center;

            Button remove = Palette.MakeToolbarButton(Locale.L("Remover selecionada", "Remove selected", "Quitar seleccionada"),
                Palette.ToolbarKind.DangerGhost);
            remove.Margin = new Thickness(0, 0, 6, 0);
            remove.Click += delegate { RemoveSelected(); };
            danger.Children.Add(remove);

            Button clear = Palette.MakeToolbarButton(Locale.L("Excluir tudo", "Delete all", "Eliminar todo"), Palette.ToolbarKind.DangerGhost);
            clear.Margin = new Thickness(0);
            clear.Click += delegate { ClearAll(); };
            danger.Children.Add(clear);

            Grid.SetColumn(danger, 2);
            utility.Children.Add(danger);

            // The destructive pair drops under the tools when the page is
            // narrow, instead of running past the card edge.
            bool stacked = false;
            utility.SizeChanged += delegate
            {
                bool narrow = utility.ActualWidth < 700;
                if (narrow == stacked) return;
                stacked = narrow;

                Grid.SetRow(danger, narrow ? 1 : 0);
                Grid.SetColumn(danger, narrow ? 0 : 2);
                Grid.SetColumnSpan(danger, narrow ? 3 : 1);
                danger.HorizontalAlignment = narrow
                    ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                danger.Margin = narrow ? new Thickness(0, 8, 0, 0) : new Thickness(0);
            };

            body.Children.Add(utility);

            Border shell = Palette.SurfaceCard(body, new Thickness(14, 11, 14, 11));
            shell.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(shell, 1, 3);
        }

        private static UIElement ApplyLabel(string text)
        {
            StackPanel label = new StackPanel();
            label.Orientation = Orientation.Horizontal;

            System.Windows.Shapes.Path bolt = Palette.Icon(
                "M13 2 L4 14 H11 L9 22 L20 9 H13 Z", 12, Palette.ToolbarPrimaryText);
            bolt.Margin = new Thickness(0, 0, 7, 0);
            label.Children.Add(bolt);

            label.Children.Add(Palette.Label(text, 12.5,
                Palette.ToolbarPrimaryText, FontWeights.SemiBold));
            return label;
        }

        // ---------- table ----------

        private UIElement BuildTable()
        {
            Grid body = new Grid();
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            body.Children.Add(BuildColumnHeader());

            Grid.SetRow(_list, 1);
            body.Children.Add(_list);

            Border shell = Palette.SurfaceCard(body, new Thickness(0));
            shell.Margin = new Thickness(0);
            return Palette.WithShine(shell, 2, 3);
        }

        private UIElement BuildColumnHeader()
        {
            Grid header = new Grid();
            header.Margin = new Thickness(14, 10, 14, 10);

            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

            header.Children.Add(Column(Locale.L("Ativo", "On", "Activa"), 0));
            header.Children.Add(Column(Locale.L("Nome", "Name", "Nombre"), 1));
            header.Children.Add(Column(Locale.L("Valor", "Value", "Valor"), 2));
            header.Children.Add(Column(Locale.L("Tipo", "Type", "Tipo"), 3));
            header.Children.Add(Column(Locale.L("Origem", "Origin", "Origen"), 4));

            // A slightly raised header strip separates the column captions
            // from the scrolling rows while matching the card's rounded top.
            Border strip = new Border();
            strip.Background = Palette.PanelAlt;
            strip.BorderBrush = Palette.Line;
            strip.BorderThickness = new Thickness(0, 0, 0, 1);
            strip.CornerRadius = new CornerRadius(13, 13, 0, 0);
            strip.Child = header;
            return strip;
        }

        private static TextBlock Column(string text, int column)
        {
            TextBlock block = Palette.Label(text, 10, Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(block, column);
            return block;
        }

        private static Style RowStyle()
        {
            Style style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,
                HorizontalAlignment.Stretch));
            return style;
        }

        private static DataTemplate RowTemplate()
        {
            // The stock check box and text field pull Windows' light chrome and
            // blue focus ring, so both get a skin inline here. Colours come from
            // the live surface brushes so custom/light base colours stay legible.
            string ink = Palette.ColorHex(Palette.Text.Color);
            string altBg = Palette.ColorHex(Palette.PanelAlt.Color);
            string lineInk = Palette.ColorHex(Palette.Line.Color);
            string mutedInk = Palette.ColorHex(Palette.Muted.Color);
            string accentInk = Palette.ColorHex(Palette.Accent.Color);
            string onAccentInk = Palette.ColorHex(Palette.PrimaryButtonText.Color);
            string hoverInk = Palette.ColorHex(Palette.NavHover.Color);
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "  <Border x:Name='row' Padding='14,5' Background='Transparent'>" +
                "    <Grid>" +
                "      <Grid.ColumnDefinitions>" +
                "        <ColumnDefinition Width='40'/>" +
                "        <ColumnDefinition Width='*'/>" +
                "        <ColumnDefinition Width='240'/>" +
                "        <ColumnDefinition Width='70'/>" +
                "        <ColumnDefinition Width='90'/>" +
                "      </Grid.ColumnDefinitions>" +
                "      <CheckBox Grid.Column='0' IsChecked='{Binding Include, Mode=TwoWay}'" +
                "                VerticalAlignment='Center' Cursor='Hand'/>" +
                "      <TextBlock Grid.Column='1' Text='{Binding Name}' Foreground='" + ink + "'" +
                "                 FontFamily='Consolas' FontSize='11.5' VerticalAlignment='Center'" +
                "                 TextTrimming='CharacterEllipsis'/>" +
                "      <TextBox Grid.Column='2' Text='{Binding Value, Mode=TwoWay," +
                "               UpdateSourceTrigger=PropertyChanged}' IsReadOnly='{Binding ValueLocked}'" +
                "               Foreground='" + ink + "'" +
                "               Background='" + altBg + "' BorderBrush='" + lineInk + "' BorderThickness='1'" +
                "               FontFamily='Consolas' FontSize='11.5' Padding='7,3,7,3' Margin='2,0,8,0'" +
                "               CaretBrush='" + ink + "' SelectionBrush='" + accentInk + "' SelectionTextBrush='" + onAccentInk + "'" +
                "               ToolTip='" + Locale.L("true / false / número / texto", "true / false / number / text", "true / false / número / texto") + "'>" +
                "        <TextBox.Style>" +
                "          <Style TargetType='TextBox'>" +
                "            <Setter Property='Template'>" +
                "              <Setter.Value>" +
                "                <ControlTemplate TargetType='TextBox'>" +
                "                  <Border x:Name='shell' CornerRadius='7'" +
                "                          Background='{TemplateBinding Background}'" +
                "                          BorderBrush='{TemplateBinding BorderBrush}'" +
                "                          BorderThickness='{TemplateBinding BorderThickness}'" +
                "                          Padding='{TemplateBinding Padding}'>" +
                "                    <ScrollViewer x:Name='PART_ContentHost'" +
                "                                  HorizontalScrollBarVisibility='Hidden'" +
                "                                  VerticalScrollBarVisibility='Hidden'/>" +
                "                  </Border>" +
                "                  <ControlTemplate.Triggers>" +
                "                    <Trigger Property='IsKeyboardFocusWithin' Value='True'>" +
                "                      <Setter TargetName='shell' Property='BorderBrush' Value='" + ink + "'/>" +
                "                    </Trigger>" +
                "                  </ControlTemplate.Triggers>" +
                "                </ControlTemplate>" +
                "              </Setter.Value>" +
                "            </Setter>" +
                "            <Style.Triggers>" +
                "              <DataTrigger Binding='{Binding ValueLocked}' Value='True'>" +
                "                <Setter Property='Opacity' Value='0.72'/>" +
                "                <Setter Property='Cursor' Value='Arrow'/>" +
                "              </DataTrigger>" +
                "            </Style.Triggers>" +
                "          </Style>" +
                "        </TextBox.Style>" +
                "      </TextBox>" +
                "      <TextBlock Grid.Column='3' Text='{Binding TypeLabel}' Foreground='" + mutedInk + "'" +
                "                 FontSize='11' VerticalAlignment='Center'/>" +
                "      <TextBlock Grid.Column='4' Text='{Binding OriginLabel}' Foreground='" + mutedInk + "'" +
                "                 FontSize='11' VerticalAlignment='Center'/>" +
                "    </Grid>" +
                "  </Border>" +
                "  <DataTemplate.Triggers>" +
                "    <Trigger SourceName='row' Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='row' Property='Background' Value='" + hoverInk + "'/>" +
                "    </Trigger>" +
                "  </DataTemplate.Triggers>" +
                "</DataTemplate>";

            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private StackPanel BuildEmpty()
        {
            StackPanel empty = new StackPanel();
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.VerticalAlignment = VerticalAlignment.Center;
            empty.IsHitTestVisible = false;

            TextBlock braces = Palette.MonoLabel("{ }", 22, Palette.Muted);
            braces.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(braces);

            TextBlock title = Palette.Label(Locale.L("Nenhuma FastFlag ainda", "No FastFlags yet", "Aún no hay FastFlags"),
                13, Palette.Text, FontWeights.SemiBold);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 8, 0, 0);
            empty.Children.Add(title);

            _emptyHint = Palette.Label(
                Locale.L("Adicione acima, cole um bloco ou importe um JSON.",
                    "Add one above, paste a block or import a JSON.",
                    "Agrega una arriba, pega un bloque o importa un JSON."),
                11, Palette.Muted, FontWeights.Normal);
            _emptyHint.HorizontalAlignment = HorizontalAlignment.Center;
            _emptyHint.Margin = new Thickness(0, 4, 0, 0);
            empty.Children.Add(_emptyHint);

            return empty;
        }

        // ---------- actions ----------

        private void AddFromCatalog()
        {
            if (_state.Settings.PresetOnly)
            {
                _state.Log("WARN", Locale.L("modo presets: adicionar flags está bloqueado; carregue um preset na página Presets",
                    "preset mode: adding flags is locked; load a preset on the Presets page",
                    "modo presets: agregar flags está bloqueado; carga un preset en la página Presets"));
                return;
            }

            AddFlagDialog dialog = new AddFlagDialog(_state.Catalog);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog() != true) return;

            FlagEntry entry = _state.Add(dialog.FlagName, dialog.FlagValue, dialog.FlagKind, "catalogo");
            if (entry == null) return;

            _state.Save();
            _state.Log("OK", Locale.L("flag adicionada: ", "flag added: ", "flag agregada: ") + entry.Name + " = " +
                             entry.EffectiveText + " (" + entry.TypeLabel + ")");
            Refresh();
            _list.ScrollIntoView(entry);
        }

        private void PasteFlags()
        {
            string text = string.Empty;
            string label = Locale.L("aguardando conteúdo", "waiting for content", "esperando contenido");
            try
            {
                if (Clipboard.ContainsText()) text = Clipboard.GetText();
                if (text != null && text.Trim().Length > 0)
                    label = Locale.L("colado da área de transferência", "pasted from the clipboard", "pegado del portapapeles");
            }
            catch (Exception)
            {
                // Clipboard can be locked by another process; an empty box is fine.
                text = string.Empty;
            }

            RunImport(text, label);
        }

        private void SavePreset()
        {
            TextPromptDialog dialog = new TextPromptDialog(
                Locale.L("Salvar preset", "Save preset", "Guardar preset"),
                Locale.L("nome do preset", "preset name", "nombre del preset"),
                Locale.L("meu-preset", "my-preset", "mi-preset"));
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog() != true) return;
            if (_state.SavePreset(dialog.ValueText)) Refresh();
        }

        // Real Day-0 scan: with the client open this walks its live flag table;
        // with it closed it scans the installed exe and fills the RVA cache.
        private void ScanOffsets()
        {
            string scanTitle = Locale.L("Escanear Offsets (Day-0)", "Scan Offsets (Day-0)", "Escanear Offsets (Day-0)");
            if (_state.Loaded.Count == 0)
            {
                MessageBox.Show(Locale.L("Nenhuma flag salva para escanear.", "No saved flags to scan.",
                    "No hay flags guardadas para escanear."), scanTitle,
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            MemoryScanReport report = MemoryEngine.Scan(_state.Loaded);
            if (!report.Ok)
            {
                string failure = Locale.L("Não foi possível escanear os offsets.\n\n", "Could not scan the offsets.\n\n",
                    "No se pudieron escanear los offsets.\n\n") + report.Error +
                    Locale.L("\n\nAbra o Roblox uma vez e tente de novo.", "\n\nOpen Roblox once and try again.",
                        "\n\nAbre Roblox una vez e inténtalo de nuevo.");
                _state.Log("WARN", scanTitle + ": " + report.Error);
                MessageBox.Show(failure, scanTitle,
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string message = Locale.L("Fonte: ", "Source: ", "Fuente: ") + report.Source +
                             Locale.L("\nBuild: ", "\nBuild: ", "\nBuild: ") + report.Version +
                             Locale.L("\n\nFlags resolvidas: ", "\n\nFlags resolved: ", "\n\nFlags resueltas: ") +
                             report.Found + Locale.L(" de ", " of ", " de ") + report.Wanted +
                             Locale.L("\nVindas do cache: ", "\nFrom cache: ", "\nDesde la caché: ") + report.Cached;

            if (report.Missing > 0)
            {
                message += Locale.L("\n\nAusentes neste build:", "\n\nMissing in this build:", "\n\nAusentes en este build:");
                for (int i = 0; i < report.MissingNames.Count; i++)
                    message += "\n  " + report.MissingNames[i];
                if (report.Missing > report.MissingNames.Count) message += "\n  ...";

                message += Locale.L(
                    "\n\nSe o cliente estava fechado, abra o Roblox para escanear a memória do processo em vez do arquivo.",
                    "\n\nIf the client was closed, open Roblox to scan the process memory instead of the file.",
                    "\n\nSi el cliente estaba cerrado, abre Roblox para escanear la memoria del proceso en vez del archivo.");
            }

            _state.Log(report.Found > 0 ? "OK" : "WARN",
                scanTitle + ": " + report.Found + "/" + report.Wanted +
                Locale.L(" em ", " in ", " en ") + report.Source);

            MessageBox.Show(message, scanTitle,
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Import()
        {
            RunImport(string.Empty, Locale.L("carregue um arquivo ou cole o conteúdo",
                "load a file or paste the content", "carga un archivo o pega el contenido"));
        }

        // One window for both paths: paste and file land in the same preview.
        private void RunImport(string text, string label)
        {
            if (_state.Settings.PresetOnly)
            {
                _state.Log("WARN", Locale.L("modo presets: importar está bloqueado; carregue um preset na página Presets",
                    "preset mode: importing is locked; load a preset on the Presets page",
                    "modo presets: importar está bloqueado; carga un preset en la página Presets"));
                return;
            }

            ImportWindow dialog = new ImportWindow(_state, text, label);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog() != true) return;

            int added = 0;
            int updated = 0;
            FlagEntry last = null;

            for (int i = 0; i < dialog.Selected.Count; i++)
            {
                FlagSeed seed = dialog.Selected[i];
                bool existed = _state.Find(seed.Name) != null;
                FlagEntry entry = _state.Add(seed);
                if (entry == null) continue;
                if (existed) updated++; else added++;
                last = entry;
            }

            _state.Save();
            _state.Log("OK", string.Format(
                Locale.L("importado: {0} novas, {1} atualizadas", "imported: {0} new, {1} updated", "importado: {0} nuevas, {1} actualizadas"),
                added, updated));
            Refresh();
            if (last != null) _list.ScrollIntoView(last);
        }

        private void Export()
        {
            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog();
            dialog.Title = Locale.L("Exportar flags", "Export flags", "Exportar flags");
            dialog.Filter = "JSON (*.json)|*.json";
            dialog.FileName = "brstrap-flags.json";

            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            List<FlagSeed> seeds = new List<FlagSeed>();
            for (int i = 0; i < _state.Loaded.Count; i++)
            {
                FlagEntry entry = _state.Loaded[i];
                seeds.Add(new FlagSeed(entry.Name, entry.Value, entry.Type, entry.Include, entry.Origin));
            }

            string writeFailed = Locale.L("não gravou o arquivo: ", "could not write the file: ", "no se guardó el archivo: ");
            try
            {
                Library.SaveSetDetailed(dialog.FileName, seeds);
            }
            catch (IOException ex)
            {
                _state.Log("WARN", writeFailed + ex.Message);
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                _state.Log("WARN", writeFailed + ex.Message);
                return;
            }
            catch (System.Security.SecurityException ex)
            {
                _state.Log("WARN", writeFailed + ex.Message);
                return;
            }

            _state.Log("OK", string.Format(Locale.L("exportado: {0} flags para {1}", "exported: {0} flags to {1}", "exportado: {0} flags a {1}"),
                seeds.Count, Path.GetFileName(dialog.FileName)));
        }

        private void SelectAll(bool include)
        {
            for (int i = 0; i < _state.Loaded.Count; i++) _state.Loaded[i].Include = include;
            _state.Save();
            _state.Log("OK", include
                ? Locale.L("todas marcadas", "all enabled", "todas marcadas")
                : Locale.L("nenhuma marcada", "none enabled", "ninguna marcada"));
            Refresh();
        }

        private void RemoveSelected()
        {
            List<FlagEntry> selected = new List<FlagEntry>();
            for (int i = 0; i < _list.SelectedItems.Count; i++)
            {
                FlagEntry entry = _list.SelectedItems[i] as FlagEntry;
                if (entry != null) selected.Add(entry);
            }

            if (selected.Count == 0)
            {
                _state.Log("WARN", Locale.L("selecione uma flag na lista para remover", "select a flag in the list to remove",
                    "selecciona una flag de la lista para quitar"));
                return;
            }

            for (int i = 0; i < selected.Count; i++) _state.Remove(selected[i]);
            _state.Save();
            _state.Log("OK", string.Format(Locale.L("{0} flag(s) removida(s)", "{0} flag(s) removed", "{0} flag(s) quitada(s)"),
                selected.Count));
            Refresh();
        }

        private void ClearAll()
        {
            if (_state.Loaded.Count == 0) return;

            MessageBoxResult answer = MessageBox.Show(
                string.Format(Locale.L("Excluir as {0} flags salvas?", "Delete all {0} saved flags?", "¿Eliminar las {0} flags guardadas?"),
                    _state.Loaded.Count),
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (answer != MessageBoxResult.Yes) return;

            _state.Clear();
            _state.Save();
            _state.Log("OK", Locale.L("lista de flags limpa", "flag list cleared", "lista de flags vaciada"));
            Refresh();
        }

        private void RevertSession()
        {
            int pending = _state.PendingChangesTotal();
            if (pending == 0)
            {
                _state.Log("INFO", Locale.L("nenhuma mudança pendente para reverter", "no pending changes to revert",
                    "no hay cambios pendientes para revertir"));
                return;
            }

            MessageBoxResult answer = MessageBox.Show(
                Locale.L("Reverter as mudanças desta sessão? Isso restaura flags e preset ativo para o estado carregado ao abrir o BRstrap.",
                    "Revert this session's changes? This restores flags and the active preset to the state loaded when BRstrap opened.",
                    "¿Revertir los cambios de esta sesión? Restaura las flags y el preset activo al estado cargado al abrir BRstrap."),
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            int count = _state.RevertToSessionBaseline();
            _state.Log("OK", string.Format(Locale.L("sessão revertida ({0} flags)", "session reverted ({0} flags)",
                "sesión revertida ({0} flags)"), count));
            Refresh();
        }
    }
}
