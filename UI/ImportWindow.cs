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
        public string StatusLabel { get { return Exists ? "atualiza" : "nova"; } }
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

        public List<FlagSeed> Selected { get; private set; }

        public ImportWindow(AppState state, string seedText, string seedLabel)
        {
            _state = state;
            Selected = new List<FlagSeed>();

            Title = "Importar FastFlags";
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
                _status.Text = "modo presets ativo: importar está bloqueado; carregue um preset";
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
            left.Children.Add(Palette.Label("IMPORTAR FASTFLAGS", 19, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label(
                "Cole um objeto ou uma lista JSON, jogue um arquivo aqui, ou carregue do disco.",
                11.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 3, 0, 0);
            left.Children.Add(sub);
            header.Children.Add(left);

            _format = Palette.Label("formato: —", 10, Palette.Muted, FontWeights.SemiBold);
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
            shell.CornerRadius = new CornerRadius(8);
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
            _input.SelectionBrush = Palette.Text;
            _input.SelectionTextBrush = Palette.Back;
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

            TextBlock title = Palette.Label("PRÉVIA", 10, Palette.Text, FontWeights.SemiBold);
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
            shell.CornerRadius = new CornerRadius(8);

            _preview = new ListBox();
            _preview.Background = Brushes.Transparent;
            _preview.BorderThickness = new Thickness(0);
            _preview.Foreground = Palette.Text;
            _preview.ItemTemplate = RowTemplate();
            _preview.ItemContainerStyle = RowStyle();
            _preview.SelectionMode = SelectionMode.Single;
            _preview.Margin = new Thickness(0, 6, 0, 6);
            VirtualizingStackPanel.SetIsVirtualizing(_preview, true);
            VirtualizingStackPanel.SetVirtualizationMode(_preview, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_preview, true);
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
            shell.CornerRadius = new CornerRadius(4);
            shell.Padding = new Thickness(7, 3, 7, 3);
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

            Button file = Palette.MakeButton("Selecionar arquivo JSON", false);
            file.Margin = new Thickness(0, 0, 8, 0);
            file.Click += delegate { PickFile(); };
            left.Children.Add(file);

            Button sample = Palette.MakeButton("Exemplo", false);
            sample.Click += delegate { _input.Text = SampleText; };
            left.Children.Add(sample);

            footer.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;

            _summary = Palette.Label("nada lido ainda", 10.5, Palette.Muted, FontWeights.Normal);
            _summary.VerticalAlignment = VerticalAlignment.Center;
            _summary.Margin = new Thickness(0, 0, 14, 0);
            right.Children.Add(_summary);

            Button cancel = Palette.MakeButton("Cancelar", false);
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Click += delegate { DialogResult = false; };
            right.Children.Add(cancel);

            _apply = Palette.MakeButton("Importar", true);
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

            _format.Text = "formato: " + DetectFormat(text);
            _format.Foreground = text.Trim().Length == 0 ? Palette.Muted : Palette.Text;

            if (text.Trim().Length == 0)
            {
                _status.Text = "aguardando conteudo";
                _status.Foreground = Palette.Muted;
            }
            else if (errors.Count > 0)
            {
                _status.Text = errors[0] + (errors.Count > 1
                    ? "  ·  +" + (errors.Count - 1) + " aviso(s)"
                    : string.Empty);
                _status.Foreground = Palette.Bad;
            }
            else
            {
                _status.Text = seeds.Count + " flags lidas  ·  Ctrl+Enter importa";
                _status.Foreground = Palette.Muted;
            }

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
            _apply.Content = checkedCount == 0 ? "Importar" : "Importar " + checkedCount;
            _apply.ToolTip = locked ? "desativado no modo presets" : null;

            if (_rows.Count == 0)
            {
                _summary.Text = "nada lido ainda";
                return;
            }

            int fresh = checkedCount - updates;
            _summary.Text = fresh + " nova(s)  ·  " + updates + " atualiza(m)";
        }

        private static string DetectFormat(string text)
        {
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0) return "—";
            if (trimmed.StartsWith("[", StringComparison.Ordinal)) return "array JSON";
            if (trimmed.StartsWith("{", StringComparison.Ordinal))
            {
                if (trimmed.IndexOf("\"flags\"", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "conjunto { flags }";
                if (trimmed.IndexOf("\"name\"", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "objeto de strap";
                return "JSON plano";
            }
            if (trimmed.IndexOf('=') > 0) return "Nome=valor";
            return "texto";
        }

        // ---------- actions ----------

        private void PickFile()
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.Title = "Importar flags";
            dialog.Filter = "JSON (*.json)|*.json|Texto (*.txt)|*.txt|Tudo (*.*)|*.*";
            if (dialog.ShowDialog(this) != true) return;
            Load(dialog.FileName);
        }

        private void Load(string path)
        {
            try
            {
                _input.Text = File.ReadAllText(path);
                _status.Text = Path.GetFileName(path);
                _status.Foreground = Palette.Muted;
            }
            catch (Exception ex)
            {
                // Dropped paths can be folders or files we cannot read.
                _status.Text = "nao leu: " + ex.Message;
                _status.Foreground = Palette.Bad;
                return;
            }
            Parse();
        }

        private void Accept()
        {
            if (_state.Settings.PresetOnly)
            {
                _status.Text = "modo presets ativo: importar está bloqueado; carregue um preset";
                _status.Foreground = Palette.Amber;
                _apply.IsEnabled = false;
                return;
            }

            // The preview is debounced; import what is on screen right now,
            // not the previous parse.
            _debounce.Stop();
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
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "  <Border x:Name='row' Padding='10,5' Background='Transparent'>" +
                "    <Grid>" +
                "      <Grid.ColumnDefinitions>" +
                "        <ColumnDefinition Width='22'/>" +
                "        <ColumnDefinition Width='*'/>" +
                "        <ColumnDefinition Width='64'/>" +
                "        <ColumnDefinition Width='44'/>" +
                "      </Grid.ColumnDefinitions>" +
                "      <CheckBox Grid.Column='0' IsChecked='{Binding Checked, Mode=TwoWay}'" +
                "                VerticalAlignment='Center' Cursor='Hand'>" +
                "        <CheckBox.Style>" +
                "          <Style TargetType='CheckBox'>" +
                "            <Setter Property='Template'>" +
                "              <Setter.Value>" +
                "                <ControlTemplate TargetType='CheckBox'>" +
                "                  <Grid Width='14' Height='14'>" +
                "                    <Border x:Name='plate' CornerRadius='3' Background='#141518'" +
                "                            BorderBrush='#2C2F35' BorderThickness='1'/>" +
                "                    <Path x:Name='tick' Data='M2.6 7 L5.4 9.8 L11 4.2' Stroke='#050506'" +
                "                          StrokeThickness='1.7' StrokeStartLineCap='Round'" +
                "                          StrokeEndLineCap='Round' Opacity='0'" +
                "                          HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "                  </Grid>" +
                "                  <ControlTemplate.Triggers>" +
                "                    <Trigger Property='IsChecked' Value='True'>" +
                "                      <Setter TargetName='tick' Property='Opacity' Value='1'/>" +
                "                      <Setter TargetName='plate' Property='Background' Value='#F2F3F5'/>" +
                "                      <Setter TargetName='plate' Property='BorderBrush' Value='#F2F3F5'/>" +
                "                    </Trigger>" +
                "                  </ControlTemplate.Triggers>" +
                "                </ControlTemplate>" +
                "              </Setter.Value>" +
                "            </Setter>" +
                "          </Style>" +
                "        </CheckBox.Style>" +
                "      </CheckBox>" +
                "      <TextBlock Grid.Column='1' Text='{Binding Name}' Foreground='#F2F3F5'" +
                "                 FontFamily='Consolas' FontSize='10.5' VerticalAlignment='Center'" +
                "                 TextTrimming='CharacterEllipsis' Margin='0,0,6,0'/>" +
                "      <TextBlock Grid.Column='2' Text='{Binding TypeLabel}' Foreground='#8A8F98'" +
                "                 FontSize='9.5' VerticalAlignment='Center'/>" +
                "      <TextBlock Grid.Column='3' Text='{Binding StatusLabel}' Foreground='#8A8F98'" +
                "                 FontSize='9.5' VerticalAlignment='Center'/>" +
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
    }
}
