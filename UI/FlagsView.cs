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
        private const string IconPlus = "M12 5 V19 M5 12 H19";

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
        private TextBlock _addSub;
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

            _newName = Palette.MakeField("NomeDaFlag");
            _newName.FontFamily = Palette.Mono;
            _newValue = Palette.MakeField("true, 240, texto");
            _newValue.FontFamily = Palette.Mono;
            _newType = Palette.MakeCombo("String", "Int", "Bool");
            _newType.Width = 108;

            _typeFilter = Palette.MakeCombo("Todos", "String", "Int", "Bool");
            _typeFilter.Width = 112;
            _scopeFilter = Palette.MakeCombo("Todas", "Marcadas", "Nao marcadas", "So alteradas", "Do preset", "Fora do preset");
            _scopeFilter.Width = 150;
            _prefixFilter = Palette.MakeField("prefixo (ex: DFInt)");
            _prefixFilter.Width = 140;
            _prefixFilter.FontFamily = Palette.Mono;
            _pendingText = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _pendingText.Margin = new Thickness(10, 0, 0, 0);

            UIElement addCard = BuildAddCard();
            Grid.SetRow(addCard, 1);
            Children.Add(addCard);

            _search = Palette.MakeField("buscar nas flags salvas");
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

        private bool NeedsPendingRefresh()
        {
            string scope = _scopeFilter == null ? null : _scopeFilter.SelectedItem as string;
            return string.Equals(scope, "So alteradas", StringComparison.OrdinalIgnoreCase);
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

            if (_addButton != null)
            {
                _addButton.IsEnabled = !locked;
                _addButton.Opacity = dim;
                _addButton.Cursor = locked ? Cursors.Arrow : Cursors.Hand;
                _addButton.ToolTip = locked ? "desativado no modo presets" : null;
                _addButton.Background = locked ? Palette.PanelAlt : (Brush)Palette.ToolbarPrimary;
                _addButton.BorderBrush = locked ? Palette.Line : (Brush)Palette.ToolbarPrimary;
                _addButton.Foreground = locked ? Palette.Muted : (Brush)Palette.ToolbarPrimaryText;
            }

            if (_importButton != null)
            {
                _importButton.IsEnabled = !locked;
                _importButton.Opacity = dim;
                _importButton.Cursor = locked ? Cursors.Arrow : Cursors.Hand;
                _importButton.ToolTip = locked ? "desativado no modo presets" : null;
                _importButton.Foreground = locked ? Palette.Muted : Palette.ToolbarGhostText;
            }

            if (_presetNotice != null)
                _presetNotice.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;

            if (_addSub != null)
            {
                _addSub.Text = locked
                    ? "MODO PRESETS ATIVO: valores, adicionar e importar estao desativados. Carregue um preset na pagina Presets ou desative o modo."
                    : "cria uma entrada personalizada de FastFlag, ou usa o catalogo";
                _addSub.Foreground = locked ? Palette.Amber : Palette.Muted;
            }

            if (_emptyHint != null)
            {
                _emptyHint.Text = locked
                    ? "Modo presets ativo: carregue um preset na pagina Presets."
                    : "Adicione acima, cole um bloco ou importe um JSON.";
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
                    _statusMemory.Text = "Memoria: " + _state.MemoryApplied + "/" + _state.MemoryTotal;
                    _statusMemory.Foreground = _state.MemoryApplied > 0 ? Palette.Good : Palette.Warn;
                }
                else
                {
                    _statusMemory.Text = "Memoria: pronta";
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
                    ? pending.ToString(CultureInfo.InvariantCulture) + " mudanca(s) nao aplicada(s)"
                    : "sem mudancas pendentes";
                _pendingText.Foreground = pending > 0 ? Palette.Warn : Palette.Muted;
            }
            if (_revertButton != null)
            {
                _revertButton.IsEnabled = pending > 0;
                _revertButton.Opacity = pending > 0 ? 1.0 : 0.55;
            }

            if (_statusLine != null)
            {
                string apply = "Ultima aplicacao: " + _state.LastApplyText;
                _statusLine.Text = visible == _state.Loaded.Count
                    ? apply
                    : "filtro: " + visible + " de " + _state.Loaded.Count + " | " + apply;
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

            string scope = _scopeFilter == null ? null : _scopeFilter.SelectedItem as string;
            if (!string.IsNullOrEmpty(scope) && !string.Equals(scope, "Todas", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(scope, "Marcadas", StringComparison.OrdinalIgnoreCase) && !entry.Include) return false;
                if (string.Equals(scope, "Nao marcadas", StringComparison.OrdinalIgnoreCase) && entry.Include) return false;
                if (string.Equals(scope, "So alteradas", StringComparison.OrdinalIgnoreCase) && !_state.IsPending(entry)) return false;
                if (string.Equals(scope, "Do preset", StringComparison.OrdinalIgnoreCase) && !_state.IsInSavedPresets(entry.Name)) return false;
                if (string.Equals(scope, "Fora do preset", StringComparison.OrdinalIgnoreCase) && _state.IsInSavedPresets(entry.Name)) return false;
            }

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
            string type = _typeFilter == null ? null : _typeFilter.SelectedItem as string;
            return type == null || string.Equals(type, "Todos", StringComparison.OrdinalIgnoreCase);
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
                "fastflags salvas | aplicacao na memoria + ClientAppSettings",
                IconFlag, right, 1);
        }

        // ---------- add form ----------

        private UIElement BuildAddCard()
        {
            StackPanel body = new StackPanel();

            Border badge = new Border();
            badge.Background = Palette.AccentDim;
            badge.CornerRadius = new CornerRadius(4);
            badge.Padding = new Thickness(7, 2, 7, 2);
            badge.VerticalAlignment = VerticalAlignment.Center;
            TextBlock badgeText = Palette.Label("CUSTOM", 8.5, Palette.Accent, FontWeights.SemiBold);
            badge.Child = badgeText;

            _addSub = Palette.Label(
                "cria uma entrada personalizada de FastFlag, ou usa o catálogo",
                10.5, Palette.Muted, FontWeights.Normal);
            body.Children.Add(Palette.CardHead(IconPlus, "NOVA FASTFLAG", _addSub, badge));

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
            nameBox.Children.Add(Palette.Label("Nome da flag", 9.5, Palette.Muted, FontWeights.SemiBold));
            _newName.Margin = new Thickness(0, 4, 0, 0);
            nameBox.Children.Add(_newName);
            row.Children.Add(nameBox);

            StackPanel valueBox = new StackPanel();
            valueBox.Children.Add(Palette.Label("Valor", 9.5, Palette.Muted, FontWeights.SemiBold));
            _newValue.Margin = new Thickness(0, 4, 0, 0);
            valueBox.Children.Add(_newValue);
            Grid.SetColumn(valueBox, 2);
            row.Children.Add(valueBox);

            StackPanel typeBox = new StackPanel();
            typeBox.Children.Add(Palette.Label("Tipo", 9.5, Palette.Muted, FontWeights.SemiBold));
            _newType.Margin = new Thickness(0, 4, 0, 0);
            typeBox.Children.Add(_newType);
            Grid.SetColumn(typeBox, 4);
            row.Children.Add(typeBox);

            _addButton = Palette.MakeToolbarButton("Adicionar", Palette.ToolbarKind.Primary);
            _addButton.Padding = new Thickness(16, 7, 16, 7);
            _addButton.Margin = new Thickness(0, 0, 0, 0);
            _addButton.VerticalAlignment = VerticalAlignment.Bottom;
            _addButton.Click += delegate { AddFromForm(); };
            Grid.SetColumn(_addButton, 6);
            row.Children.Add(_addButton);

            body.Children.Add(row);

            _presetNotice = Palette.Label(
                "MODO PRESETS ATIVO: valores, adicionar e importar estao desativados. " +
                "Carregue um preset na pagina Presets ou desative o modo.",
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
                _state.Log("WARN", "modo presets: adicionar flags está bloqueado; " +
                    "carregue um preset na página Presets");
                return;
            }

            string name = (_newName.Text ?? string.Empty).Trim();
            string value = (_newValue.Text ?? string.Empty).Trim();

            if (name.Length == 0)
            {
                _state.Log("WARN", "nome da flag vazio");
                return;
            }

            for (int i = 0; i < name.Length; i++)
            {
                if (!char.IsWhiteSpace(name[i])) continue;
                _state.Log("WARN", "nome da flag nao pode ter espaco");
                return;
            }

            FlagEntry entry = _state.Add(name, value, SelectedType(), "custom");
            if (entry == null) return;

            _state.Save();
            _state.Log("OK", "flag adicionada: " + entry.Name + " = " + entry.EffectiveText +
                             " (" + entry.TypeLabel + ")");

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
            left.Children.Add(Palette.Label("FASTFLAGS SALVAS", 10, Palette.Text, FontWeights.SemiBold));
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

            Button apply = Palette.MakeToolbarButton("Aplicar no Roblox", Palette.ToolbarKind.Primary);
            apply.Content = ApplyLabel();
            System.Windows.Automation.AutomationProperties.SetName(apply, "Aplicar no Roblox");
            apply.Padding = new Thickness(16, 8, 18, 8);
            apply.Margin = new Thickness(0);
            apply.Click += delegate
            {
                ApplyResult result = _state.Apply(false);
                if (result != null) Refresh();
            };
            primary.Children.Add(apply);

            StackPanel files = new StackPanel();
            files.Orientation = Orientation.Horizontal;
            files.HorizontalAlignment = HorizontalAlignment.Left;
            files.VerticalAlignment = VerticalAlignment.Center;
            files.Margin = new Thickness(10, 0, 0, 0);

            Button save = Palette.MakeToolbarButton("Salvar", Palette.ToolbarKind.Ghost);
            save.Margin = new Thickness(0, 0, 6, 0);
            save.Click += delegate { SavePreset(); };
            files.Children.Add(save);

            _importButton = Palette.MakeToolbarButton("Importar", Palette.ToolbarKind.Ghost);
            _importButton.Margin = new Thickness(0, 0, 6, 0);
            _importButton.Click += delegate { Import(); };
            files.Children.Add(_importButton);

            Button export = Palette.MakeToolbarButton("Exportar", Palette.ToolbarKind.Ghost);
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

            Button all = Palette.MakeToolbarButton("Selecionar tudo", Palette.ToolbarKind.Ghost);
            all.Margin = new Thickness(0, 0, 6, 0);
            all.Click += delegate { SelectAll(true); };
            tools.Children.Add(all);

            Button shortcut = Palette.MakeToolbarButton("Configurar atalho", Palette.ToolbarKind.Disabled);
            shortcut.Background = Brushes.Transparent;
            shortcut.BorderBrush = Brushes.Transparent;
            shortcut.Margin = new Thickness(0, 0, 6, 0);
            tools.Children.Add(shortcut);

            Button scan = Palette.MakeToolbarButton("Escanear Offsets (Day-0)", Palette.ToolbarKind.Ghost);
            scan.Margin = new Thickness(0, 0, 6, 0);
            scan.Click += delegate { ScanOffsets(); };
            tools.Children.Add(scan);

            _revertButton = Palette.MakeToolbarButton("Reverter sessao", Palette.ToolbarKind.Ghost);
            _revertButton.Margin = new Thickness(0);
            _revertButton.Click += delegate { RevertSession(); };
            tools.Children.Add(_revertButton);
            utility.Children.Add(tools);

            StackPanel danger = new StackPanel();
            danger.Orientation = Orientation.Horizontal;
            danger.HorizontalAlignment = HorizontalAlignment.Right;
            danger.VerticalAlignment = VerticalAlignment.Center;

            Button remove = Palette.MakeToolbarButton("Remover selecionado", Palette.ToolbarKind.DangerGhost);
            remove.Margin = new Thickness(0, 0, 6, 0);
            remove.Click += delegate { RemoveSelected(); };
            danger.Children.Add(remove);

            Button clear = Palette.MakeToolbarButton("Excluir tudo", Palette.ToolbarKind.DangerGhost);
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

        private static UIElement ApplyLabel()
        {
            StackPanel label = new StackPanel();
            label.Orientation = Orientation.Horizontal;

            System.Windows.Shapes.Path bolt = Palette.Icon(
                "M13 2 L4 14 H11 L9 22 L20 9 H13 Z", 11, Palette.ToolbarPrimaryText);
            bolt.Margin = new Thickness(0, 0, 7, 0);
            label.Children.Add(bolt);

            label.Children.Add(Palette.Label("Aplicar no Roblox", 12.5,
                Palette.ToolbarPrimaryText, FontWeights.Bold));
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
            header.Margin = new Thickness(12, 9, 12, 9);

            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

            header.Children.Add(Column("Ativo", 0));
            header.Children.Add(Column("Nome", 1));
            header.Children.Add(Column("Valor", 2));
            header.Children.Add(Column("Tipo", 3));
            header.Children.Add(Column("Atalho", 4));
            header.Children.Add(Column("Origem", 5));

            Border bottom = new Border();
            bottom.Height = 1;
            bottom.Background = Palette.Line;
            bottom.VerticalAlignment = VerticalAlignment.Bottom;

            Grid wrapper = new Grid();
            wrapper.Children.Add(header);
            wrapper.Children.Add(bottom);
            return wrapper;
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
            // blue focus ring, so both get a skin inline here.
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "  <Border x:Name='row' Padding='12,4' Background='Transparent'>" +
                "    <Grid>" +
                "      <Grid.ColumnDefinitions>" +
                "        <ColumnDefinition Width='40'/>" +
                "        <ColumnDefinition Width='*'/>" +
                "        <ColumnDefinition Width='240'/>" +
                "        <ColumnDefinition Width='70'/>" +
                "        <ColumnDefinition Width='70'/>" +
                "        <ColumnDefinition Width='90'/>" +
                "      </Grid.ColumnDefinitions>" +
                "      <CheckBox Grid.Column='0' IsChecked='{Binding Include, Mode=TwoWay}'" +
                "                VerticalAlignment='Center' Cursor='Hand'/>" +
                "      <TextBlock Grid.Column='1' Text='{Binding Name}' Foreground='#F2F3F5'" +
                "                 FontFamily='Consolas' FontSize='11.5' VerticalAlignment='Center'" +
                "                 TextTrimming='CharacterEllipsis'/>" +
                "      <TextBox Grid.Column='2' Text='{Binding Value, Mode=TwoWay," +
                "               UpdateSourceTrigger=PropertyChanged}' IsReadOnly='{Binding ValueLocked}'" +
                "               Foreground='#F2F3F5'" +
                "               Background='#141518' BorderBrush='#24262B' BorderThickness='1'" +
                "               FontFamily='Consolas' FontSize='11' Padding='5,2,5,2' Margin='2,0,8,0'" +
                "               CaretBrush='#F2F3F5' SelectionBrush='#F2F3F5' SelectionTextBrush='#050506'" +
                "               ToolTip='true / false / número / texto'>" +
                "        <TextBox.Style>" +
                "          <Style TargetType='TextBox'>" +
                "            <Setter Property='Template'>" +
                "              <Setter.Value>" +
                "                <ControlTemplate TargetType='TextBox'>" +
                "                  <Border x:Name='shell' CornerRadius='4'" +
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
                "                      <Setter TargetName='shell' Property='BorderBrush' Value='#F2F3F5'/>" +
                "                    </Trigger>" +
                "                  </ControlTemplate.Triggers>" +
                "                </ControlTemplate>" +
                "              </Setter.Value>" +
                "            </Setter>" +
                "            <Style.Triggers>" +
                "              <DataTrigger Binding='{Binding ValueLocked}' Value='True'>" +
                "                <Setter Property='Opacity' Value='0.62'/>" +
                "                <Setter Property='Cursor' Value='Arrow'/>" +
                "              </DataTrigger>" +
                "            </Style.Triggers>" +
                "          </Style>" +
                "        </TextBox.Style>" +
                "      </TextBox>" +
                "      <TextBlock Grid.Column='3' Text='{Binding TypeLabel}' Foreground='#8A8F98'" +
                "                 FontSize='10.5' VerticalAlignment='Center'/>" +
                "      <TextBlock Grid.Column='4' Text='—' Foreground='#6E727A'" +
                "                 FontSize='10.5' VerticalAlignment='Center'/>" +
                "      <TextBlock Grid.Column='5' Text='{Binding OriginLabel}' Foreground='#8A8F98'" +
                "                 FontSize='10.5' VerticalAlignment='Center'/>" +
                "    </Grid>" +
                "  </Border>" +
                "  <DataTemplate.Triggers>" +
                "    <Trigger SourceName='row' Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='row' Property='Background' Value='#141518'/>" +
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

            TextBlock title = Palette.Label("Nenhuma FastFlag ainda", 13, Palette.Text, FontWeights.SemiBold);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 8, 0, 0);
            empty.Children.Add(title);

            _emptyHint = Palette.Label(
                "Adicione acima, cole um bloco ou importe um JSON.",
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
                _state.Log("WARN", "modo presets: adicionar flags está bloqueado; " +
                    "carregue um preset na página Presets");
                return;
            }

            AddFlagDialog dialog = new AddFlagDialog(_state.Catalog);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog() != true) return;

            FlagEntry entry = _state.Add(dialog.FlagName, dialog.FlagValue, dialog.FlagKind, "catalogo");
            if (entry == null) return;

            _state.Save();
            _state.Log("OK", "flag adicionada: " + entry.Name + " = " + entry.EffectiveText +
                             " (" + entry.TypeLabel + ")");
            Refresh();
            _list.ScrollIntoView(entry);
        }

        private void PasteFlags()
        {
            string text = string.Empty;
            string label = "aguardando conteúdo";
            try
            {
                if (Clipboard.ContainsText()) text = Clipboard.GetText();
                if (text != null && text.Trim().Length > 0) label = "colado da area de transferencia";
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
            TextPromptDialog dialog = new TextPromptDialog("Salvar", "nome do preset", "meu-preset");
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog() != true) return;
            if (_state.SavePreset(dialog.ValueText)) Refresh();
        }

        // Real Day-0 scan: with the client open this walks its live flag table;
        // with it closed it scans the installed exe and fills the RVA cache.
        private void ScanOffsets()
        {
            if (_state.Loaded.Count == 0)
            {
                MessageBox.Show("Nenhuma flag salva para escanear.", "Escanear Offsets (Day-0)",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            MemoryScanReport report = MemoryEngine.Scan(_state.Loaded);
            if (!report.Ok)
            {
                string failure = "Não foi possível escanear os offsets.\n\n" + report.Error +
                    "\n\nAbra o Roblox uma vez e tente de novo.";
                _state.Log("WARN", "Escanear Offsets (Day-0): " + report.Error);
                MessageBox.Show(failure, "Escanear Offsets (Day-0)",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string message = "Fonte: " + report.Source +
                             "\nBuild: " + report.Version +
                             "\n\nFlags resolvidas: " + report.Found + " de " + report.Wanted +
                             "\nVindas do cache: " + report.Cached;

            if (report.Missing > 0)
            {
                message += "\n\nAusentes neste build:";
                for (int i = 0; i < report.MissingNames.Count; i++)
                    message += "\n  " + report.MissingNames[i];
                if (report.Missing > report.MissingNames.Count) message += "\n  ...";

                message += "\n\nSe o cliente estava fechado, abra o Roblox para escanear a memória " +
                           "do processo em vez do arquivo.";
            }

            _state.Log(report.Found > 0 ? "OK" : "WARN",
                "Escanear Offsets (Day-0): " + report.Found + "/" + report.Wanted +
                " em " + report.Source);

            MessageBox.Show(message, "Escanear Offsets (Day-0)",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Import()
        {
            RunImport(string.Empty, "carregue um arquivo ou cole o conteúdo");
        }

        // One window for both paths: paste and file land in the same preview.
        private void RunImport(string text, string label)
        {
            if (_state.Settings.PresetOnly)
            {
                _state.Log("WARN", "modo presets: importar está bloqueado; " +
                    "carregue um preset na página Presets");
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
            _state.Log("OK", "importado: " + added + " novas, " + updated + " atualizadas");
            Refresh();
            if (last != null) _list.ScrollIntoView(last);
        }

        private void Export()
        {
            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog();
            dialog.Title = "Exportar flags";
            dialog.Filter = "JSON (*.json)|*.json";
            dialog.FileName = "brstrap-flags.json";

            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            List<FlagSeed> seeds = new List<FlagSeed>();
            for (int i = 0; i < _state.Loaded.Count; i++)
            {
                FlagEntry entry = _state.Loaded[i];
                seeds.Add(new FlagSeed(entry.Name, entry.Value, entry.Type, entry.Include, entry.Origin));
            }

            try
            {
                Library.SaveSetDetailed(dialog.FileName, seeds);
            }
            catch (IOException ex)
            {
                _state.Log("WARN", "nao gravou o arquivo: " + ex.Message);
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                _state.Log("WARN", "nao gravou o arquivo: " + ex.Message);
                return;
            }
            catch (System.Security.SecurityException ex)
            {
                _state.Log("WARN", "nao gravou o arquivo: " + ex.Message);
                return;
            }

            _state.Log("OK", "exportado: " + seeds.Count + " flags para " +
                             Path.GetFileName(dialog.FileName));
        }

        private void SelectAll(bool include)
        {
            for (int i = 0; i < _state.Loaded.Count; i++) _state.Loaded[i].Include = include;
            _state.Save();
            _state.Log("OK", include ? "todas marcadas" : "nenhuma marcada");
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
                _state.Log("WARN", "selecione uma flag na lista para remover");
                return;
            }

            for (int i = 0; i < selected.Count; i++) _state.Remove(selected[i]);
            _state.Save();
            _state.Log("OK", selected.Count + " flag(s) removida(s)");
            Refresh();
        }

        private void ClearAll()
        {
            if (_state.Loaded.Count == 0) return;

            MessageBoxResult answer = MessageBox.Show(
                "Excluir as " + _state.Loaded.Count + " flags salvas?",
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (answer != MessageBoxResult.Yes) return;

            _state.Clear();
            _state.Save();
            _state.Log("OK", "lista de flags limpa");
            Refresh();
        }

        private void RevertSession()
        {
            int pending = _state.PendingChangesTotal();
            if (pending == 0)
            {
                _state.Log("INFO", "nenhuma mudanca pendente para reverter");
                return;
            }

            MessageBoxResult answer = MessageBox.Show(
                "Reverter as mudancas desta sessao? Isso restaura flags e preset ativo para o estado carregado ao abrir o BRStrap.",
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            int count = _state.RevertToSessionBaseline();
            _state.Log("OK", "sessao revertida (" + count + " flags)");
            Refresh();
        }
    }
}
