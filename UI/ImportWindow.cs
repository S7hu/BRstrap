// Import window: paste box, file drop, live parse with a per-flag preview.
using System;
using System.Collections.Generic;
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
    // One line in the preview list. Measured against the saved set so an
    // import never silently hides the fact that it overwrites something.
    internal sealed class ImportRow : INotifyPropertyChanged
    {
        private bool _checked = true;

        public FlagSeed Seed;
        public string Name { get { return Seed.Name; } }
        public string ValueText { get { return Seed.Value; } }
        public string TypeLabel { get { return Catalog.TypeName(Seed.Type); } }
        public string StatusLabel
        {
            get
            {
                return Exists
                    ? Locale.L("atualiza", "updates", "actualiza")
                    : Locale.L("nova", "new", "nueva");
            }
        }
        public bool Exists;
        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Raise("Checked");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void Raise(string name)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }

    internal sealed class ImportWindow : Window
    {
        private readonly AppState _state;
        private TextBox _input;
        private ListBox _preview;
        private readonly List<ImportRow> _rows = new List<ImportRow>();
        private TextBlock _format;
        private TextBlock _status;
        private TextBlock _boolCount;
        private TextBlock _intCount;
        private TextBlock _stringCount;
        private TextBlock _totalCount;
        private TextBlock _summary;
        private Button _apply;
        private readonly DispatcherTimer _debounce;
        private string _parsedText;

        public List<FlagSeed> Selected { get; private set; }

        public ImportWindow(AppState state, string seedText, string seedLabel)
        {
            _state = state;
            Selected = new List<FlagSeed>();

            Title = Locale.L("Importar FastFlags", "Import FastFlags", "Importar FastFlags");
            Width = 800;
            Height = 592;
            MinWidth = 720;
            MinHeight = 520;
            Background = Palette.OpaqueBack;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Icon = AppIcon.Window();

            Grid root = new Grid();
            root.Margin = new Thickness(22, 18, 22, 18);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(BuildHeader());

            Grid body = BuildBody();
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            Grid footer = BuildFooter();
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;

            _debounce = new DispatcherTimer();
            _debounce.Interval = TimeSpan.FromMilliseconds(180);
            _debounce.Tick += delegate
            {
                _debounce.Stop();
                Parse();
            };
            Closed += delegate { _debounce.Stop(); };

            _input.TextChanged += delegate
            {
                _debounce.Stop();
                _debounce.Start();
            };

            if (!string.IsNullOrEmpty(seedText))
            {
                _input.Text = seedText;
                _status.Text = seedLabel ?? string.Empty;
            }

            Parse();
            if (state.Settings.PresetOnly)
            {
                _status.Text = Locale.L(
                    "modo presets ativo: importar está bloqueado; carregue um preset",
                    "preset mode active: importing is locked; load a preset",
                    "modo presets activo: importar está bloqueado; carga un preset");
                _status.Foreground = Palette.Amber;
            }
            Loaded += delegate
            {
                _input.Focus();
                _input.CaretIndex = _input.Text.Length;
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    Accept();
                    e.Handled = true;
                }
            };
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            Grid header = new Grid();
            header.Margin = new Thickness(0, 0, 0, 14);

            StackPanel left = new StackPanel();
            left.Children.Add(Palette.Label(Locale.L("IMPORTAR FASTFLAGS", "IMPORT FASTFLAGS", "IMPORTAR FASTFLAGS"),
                19, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label(Locale.L(
                    "Cole um objeto ou uma lista JSON, solte um arquivo aqui ou carregue do disco.",
                    "Paste a JSON object or array, drop a file here, or load from disk.",
                    "Pega un objeto o una lista JSON, suelta un archivo aquí o carga desde el disco."),
                11.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 3, 0, 0);
            left.Children.Add(sub);
            header.Children.Add(left);

            _format = Palette.Label(Locale.L("formato: —", "format: —", "formato: —"), 10, Palette.Muted, FontWeights.SemiBold);
            _format.HorizontalAlignment = HorizontalAlignment.Right;
            _format.VerticalAlignment = VerticalAlignment.Center;

            Border chip = new Border();
            chip.Background = Palette.AccentDim;
            chip.BorderBrush = Palette.Line;
            chip.BorderThickness = new Thickness(1);
            chip.CornerRadius = new CornerRadius(20);
            chip.Padding = new Thickness(11, 5, 11, 5);
            chip.HorizontalAlignment = HorizontalAlignment.Right;
            chip.VerticalAlignment = VerticalAlignment.Center;
            chip.Child = _format;
            header.Children.Add(chip);

            return header;
        }

        // ---------- body ----------

        private Grid BuildBody()
        {
            Grid body = new Grid();
            body.Margin = new Thickness(0, 0, 0, 14);
            body.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1.15, GridUnitType.Star)
            });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            body.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            body.Children.Add(BuildInputPane());

            UIElement pane = BuildPreviewPane();
            Grid.SetColumn(pane, 2);
            body.Children.Add(pane);

            return body;
        }

        private UIElement BuildInputPane()
        {
            Grid pane = new Grid();
            pane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            pane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border shell = new Border();
            shell.Background = Palette.Panel;
            shell.BorderBrush = Palette.Line;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(12);
            shell.Padding = new Thickness(2);

            _input = new TextBox();
            _input.AcceptsReturn = true;
            _input.AcceptsTab = true;
            _input.FontFamily = Palette.Mono;
            _input.FontSize = 11.5;
            _input.Foreground = Palette.Text;
            _input.Background = Brushes.Transparent;
            _input.BorderThickness = new Thickness(0);
            _input.Padding = new Thickness(10, 8, 10, 8);
            _input.CaretBrush = Palette.Text;
            _input.SelectionBrush = Palette.Accent;
            _input.SelectionTextBrush = Palette.Text;
            _input.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _input.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            _input.TextWrapping = TextWrapping.NoWrap;
            Palette.Skin(_input);
            _input.GotKeyboardFocus += delegate { shell.BorderBrush = Palette.Text; };
            _input.LostKeyboardFocus += delegate { shell.BorderBrush = Palette.Line; };
            shell.Child = _input;

            shell.AllowDrop = true;
            shell.DragOver += delegate(object sender, DragEventArgs e)
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
                    ? DragDropEffects.Copy
                    : DragDropEffects.None;
                shell.BorderBrush = e.Effects == DragDropEffects.Copy ? Palette.Text : Palette.Line;
                e.Handled = true;
            };
            shell.DragLeave += delegate { shell.BorderBrush = Palette.Line; };
            shell.Drop += delegate(object sender, DragEventArgs e)
            {
                shell.BorderBrush = Palette.Line;
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                Load(files[0]);
                e.Handled = true;
            };

            pane.Children.Add(shell);

            _status = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _status.Margin = new Thickness(2, 7, 0, 0);
            _status.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetRow(_status, 1);
            pane.Children.Add(_status);

            return pane;
        }

        private UIElement BuildPreviewPane()
        {
            Grid pane = new Grid();
            pane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid head = new Grid();
            head.Margin = new Thickness(0, 0, 0, 8);

            TextBlock title = Palette.Label(Locale.L("PRÉVIA", "PREVIEW", "VISTA PREVIA"), 10, Palette.Text, FontWeights.SemiBold);
            title.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(title);

            _totalCount = Palette.Label("0 flags", 10.5, Palette.Muted, FontWeights.Normal);
            _totalCount.HorizontalAlignment = HorizontalAlignment.Right;
            _totalCount.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(_totalCount);
            pane.Children.Add(head);

            _boolCount = Palette.Label("0 bool", 10, Palette.Muted, FontWeights.Normal);
            _intCount = Palette.Label("0 int", 10, Palette.Muted, FontWeights.Normal);
            _stringCount = Palette.Label("0 string", 10, Palette.Muted, FontWeights.Normal);

            WrapPanel chips = new WrapPanel();
            chips.Margin = new Thickness(0, 0, 0, 8);
            chips.Children.Add(ChipShell(_boolCount));
            chips.Children.Add(ChipShell(_intCount));
            chips.Children.Add(ChipShell(_stringCount));
            Grid.SetRow(chips, 1);
            pane.Children.Add(chips);

            Border shell = new Border();
            shell.Background = Palette.Panel;
            shell.BorderBrush = Palette.Line;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(12);

            _preview = new ListBox();
            _preview.Background = Brushes.Transparent;
            _preview.BorderThickness = new Thickness(0);
            _preview.Foreground = Palette.Text;
            _preview.FontFamily = Palette.Ui;
            _preview.ItemTemplate = RowTemplate();
            _preview.ItemContainerStyle = RowStyle();
            _preview.SelectionMode = SelectionMode.Single;
            _preview.Margin = new Thickness(0, 6, 0, 6);
            VirtualizingStackPanel.SetIsVirtualizing(_preview, true);
            VirtualizingStackPanel.SetVirtualizationMode(_preview, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_preview, true);
            _preview.ItemContainerGenerator.StatusChanged += delegate
            {
                if (_preview.ItemContainerGenerator.Status !=
                    System.Windows.Controls.Primitives.GeneratorStatus.ContainersGenerated)
                    return;
                Dispatcher.BeginInvoke(new Action(delegate { Palette.SkinTree(_preview); }),
                    DispatcherPriority.Loaded);
            };
            _preview.Loaded += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { Palette.SkinTree(_preview); }),
                    DispatcherPriority.Loaded);
            };
            _preview.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Space) return;
                ImportRow row = _preview.SelectedItem as ImportRow;
                if (row == null) return;
                row.Checked = !row.Checked;
                RefreshSummary();
                e.Handled = true;
            };
            shell.Child = _preview;

            Grid.SetRow(shell, 2);
            pane.Children.Add(shell);

            return pane;
        }

        private static Border ChipShell(TextBlock label)
        {
            Border shell = new Border();
            shell.Background = Palette.PanelAlt;
            shell.BorderBrush = Palette.Line;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(20);
            shell.Padding = new Thickness(9, 3, 9, 3);
            shell.Margin = new Thickness(0, 0, 6, 0);
            shell.Child = label;
            return shell;
        }

        // ---------- footer ----------

        private Grid BuildFooter()
        {
            Grid footer = new Grid();

            WrapPanel left = new WrapPanel();
            left.VerticalAlignment = VerticalAlignment.Center;

            Button file = Palette.MakeButton(Locale.L("Selecionar arquivo JSON", "Select JSON file", "Seleccionar archivo JSON"), false);
            file.Margin = new Thickness(0, 0, 8, 0);
            file.Click += delegate { PickFile(); };
            left.Children.Add(file);

            Button sample = Palette.MakeButton(Locale.L("Exemplo", "Sample", "Ejemplo"), false);
            sample.Click += delegate { _input.Text = SampleText; };
            left.Children.Add(sample);

            footer.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;

            _summary = Palette.Label(Locale.L("nada lido ainda", "nothing read yet", "nada leído aún"), 10.5, Palette.Muted, FontWeights.Normal);
            _summary.VerticalAlignment = VerticalAlignment.Center;
            _summary.Margin = new Thickness(0, 0, 14, 0);
            right.Children.Add(_summary);

            Button cancel = Palette.MakeButton(Locale.L("Cancelar", "Cancel", "Cancelar"), false);
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Click += delegate { DialogResult = false; };
            right.Children.Add(cancel);

            _apply = Palette.MakeButton(Locale.L("Importar", "Import", "Importar"), true);
            _apply.Padding = new Thickness(18, 7, 18, 7);
            _apply.Click += delegate { Accept(); };
            right.Children.Add(_apply);

            footer.Children.Add(right);
            return footer;
        }

        // ---------- parse ----------

        private void Parse()
        {
            string text = _input.Text ?? string.Empty;
            List<string> errors;
            List<FlagSeed> seeds = Library.ParseFlags(text, out errors);

            _rows.Clear();
            for (int i = 0; i < seeds.Count; i++)
            {
                ImportRow row = new ImportRow();
                row.Seed = seeds[i];
                row.Exists = _state.Find(seeds[i].Name) != null;
                row.PropertyChanged += delegate { RefreshSummary(); };
                _rows.Add(row);
            }

            _preview.ItemsSource = null;
            _preview.ItemsSource = _rows;

            _format.Text = string.Format(Locale.L("formato: {0}", "format: {0}", "formato: {0}"), DetectFormat(text));
            _format.Foreground = text.Trim().Length == 0 ? Palette.Muted : Palette.Text;

            if (text.Trim().Length == 0)
            {
                _status.Text = Locale.L("aguardando conteúdo", "waiting for content", "esperando contenido");
                _status.Foreground = Palette.Muted;
            }
            else if (errors.Count > 0)
            {
                _status.Text = errors[0] + (errors.Count > 1
                    ? string.Format(CultureInfo.InvariantCulture,
                        Locale.L("  ·  +{0} aviso(s)", "  ·  +{0} warning(s)", "  ·  +{0} aviso(s)"),
                        errors.Count - 1)
                    : string.Empty);
                _status.Foreground = Palette.Bad;
            }
            else
            {
                _status.Text = string.Format(CultureInfo.InvariantCulture,
                    Locale.L("{0} flags lidas  ·  Ctrl+Enter importa",
                        "{0} flags read  ·  Ctrl+Enter imports",
                        "{0} flags leídas  ·  Ctrl+Enter importa"),
                    seeds.Count);
                _status.Foreground = Palette.Muted;
            }

            _parsedText = text;
            RefreshSummary();
        }

        private void RefreshSummary()
        {
            int numbers = 0;
            int toggles = 0;
            int texts = 0;
            int checkedCount = 0;
            int updates = 0;

            for (int i = 0; i < _rows.Count; i++)
            {
                ImportRow row = _rows[i];
                if (row.Seed.Type == FlagType.Number) numbers++;
                else if (row.Seed.Type == FlagType.Text) texts++;
                else toggles++;

                if (!row.Checked) continue;
                checkedCount++;
                if (row.Exists) updates++;
            }

            _boolCount.Text = toggles.ToString(CultureInfo.InvariantCulture) + " bool";
            _intCount.Text = numbers.ToString(CultureInfo.InvariantCulture) + " int";
            _stringCount.Text = texts.ToString(CultureInfo.InvariantCulture) + " string";
            _totalCount.Text = _rows.Count.ToString(CultureInfo.InvariantCulture) + " flags";

            bool locked = _state.Settings.PresetOnly;
            _apply.IsEnabled = checkedCount > 0 && !locked;
            _apply.Content = checkedCount == 0
                ? Locale.L("Importar", "Import", "Importar")
                : string.Format(CultureInfo.InvariantCulture,
                    Locale.L("Importar {0}", "Import {0}", "Importar {0}"), checkedCount);
            _apply.ToolTip = locked
                ? Locale.L("desativado no modo presets", "disabled in preset mode", "desactivado en modo presets")
                : null;

            if (_rows.Count == 0)
            {
                _summary.Text = Locale.L("nada lido ainda", "nothing read yet", "nada leído aún");
                return;
            }

            int fresh = checkedCount - updates;
            _summary.Text = string.Format(CultureInfo.InvariantCulture,
                Locale.L(
                    "{0} nova(s)  ·  {1} atualiza(m)",
                    "{0} new  ·  {1} update(s)",
                    "{0} nueva(s)  ·  {1} actualiza(n)"),
                fresh, updates);
        }

        private static string DetectFormat(string text)
        {
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0) return "—";
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
                return Locale.L("lista JSON", "JSON array", "lista JSON");
            if (trimmed.StartsWith("{", StringComparison.Ordinal))
            {
                if (trimmed.IndexOf("\"flags\"", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Locale.L("conjunto { flags }", "{ flags } set", "conjunto { flags }");
                if (trimmed.IndexOf("\"name\"", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Locale.L("objeto do BRstrap", "BRstrap object", "objeto de BRstrap");
                return Locale.L("JSON plano", "flat JSON", "JSON plano");
            }
            if (trimmed.IndexOf('=') > 0)
                return Locale.L("Nome=valor", "Name=value", "Nombre=valor");
            return Locale.L("texto", "text", "texto");
        }

        // ---------- actions ----------

        private void PickFile()
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.Title = Locale.L("Importar flags", "Import flags", "Importar flags");
            dialog.Filter = Locale.L(
                "JSON (*.json)|*.json|Texto (*.txt)|*.txt|Tudo (*.*)|*.*",
                "JSON (*.json)|*.json|Text (*.txt)|*.txt|All files (*.*)|*.*",
                "JSON (*.json)|*.json|Texto (*.txt)|*.txt|Todos (*.*)|*.*");
            if (dialog.ShowDialog(this) != true) return;
            Load(dialog.FileName);
        }

        private void Load(string path)
        {
            try
            {
                _input.Text = File.ReadAllText(path);
                _debounce.Stop();
                Parse();
                _status.Text = Path.GetFileName(path) + "  ·  " + _status.Text;
            }
            catch (Exception ex)
            {
                // Dropped paths can be folders or files we cannot read.
                _status.Text = string.Format(
                    Locale.L("não foi possível ler: {0}", "could not read: {0}", "no se pudo leer: {0}"),
                    ex.Message);
                _status.Foreground = Palette.Bad;
            }
        }

        private void Accept()
        {
            if (_state.Settings.PresetOnly)
            {
                _status.Text = Locale.L(
                    "modo presets ativo: importar está bloqueado; carregue um preset",
                    "preset mode active: importing is locked; load a preset",
                    "modo presets activo: importar está bloqueado; carga un preset");
                _status.Foreground = Palette.Amber;
                _apply.IsEnabled = false;
                return;
            }

            // The preview is debounced; import what is on screen right now,
            // not the previous parse. Rebuilding is only needed when the text
            // changed, otherwise the user's unchecked rows must be preserved.
            _debounce.Stop();
            if (!string.Equals(_input.Text ?? string.Empty, _parsedText,
                StringComparison.Ordinal))
                Parse();

            Selected.Clear();
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Checked) Selected.Add(_rows[i].Seed);
            }
            if (Selected.Count == 0) return;
            DialogResult = true;
        }

        private const string SampleText =
            "{\n" +
            "  \"flags\": [\n" +
            "    { \"name\": \"TaskSchedulerTargetFps\", \"value\": \"240\", \"type\": \"int\", \"enabled\": true },\n" +
            "    { \"name\": \"RenderEmitterOcclusionCulling\", \"value\": \"false\", \"type\": \"bool\", \"enabled\": true }\n" +
            "  ]\n" +
            "}";

        // ---------- list skin ----------

        private static Style RowStyle()
        {
            Style style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,
                HorizontalAlignment.Stretch));
            style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
            return style;
        }

        private static DataTemplate RowTemplate()
        {
            string hoverBg = Palette.ColorHex(Palette.PanelAlt.Color);
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "  <Border x:Name='row' Padding='10,5' Background='Transparent'>" +
                "    <Grid>" +
                "      <Grid.ColumnDefinitions>" +
                "        <ColumnDefinition Width='22'/>" +
                "        <ColumnDefinition Width='*'/>" +
                "        <ColumnDefinition Width='72'/>" +
                "        <ColumnDefinition Width='62'/>" +
                "      </Grid.ColumnDefinitions>" +
                "      <CheckBox Grid.Column='0' IsChecked='{Binding Checked, Mode=TwoWay}'" +
                "                VerticalAlignment='Center' Cursor='Hand'/>" +
                "      <TextBlock Grid.Column='1' Text='{Binding Name}' Foreground='" + Palette.ColorHex(Palette.Text.Color) + "'" +
                "                 FontFamily='Consolas' FontSize='11' VerticalAlignment='Center'" +
                "                 TextTrimming='CharacterEllipsis' Margin='0,0,6,0'/>" +
                "      <TextBlock Grid.Column='2' Text='{Binding TypeLabel}' Foreground='" + Palette.ColorHex(Palette.Muted.Color) + "'" +
                "                 FontSize='10.5' VerticalAlignment='Center'/>" +
                "      <TextBlock Grid.Column='3' Text='{Binding StatusLabel}' Foreground='" + Palette.ColorHex(Palette.Muted.Color) + "'" +
                "                 FontSize='10.5' VerticalAlignment='Center'/>" +
                "    </Grid>" +
                "  </Border>" +
                "  <DataTemplate.Triggers>" +
                "    <Trigger SourceName='row' Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='row' Property='Background' Value='" + hoverBg + "'/>" +
                "    </Trigger>" +
                "  </DataTemplate.Triggers>" +
                "</DataTemplate>";

            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }
    }
}
