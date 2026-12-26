// Small modal dialogs: pick a flag from the catalog, or type a preset name.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class AddFlagDialog : Window
    {
        private readonly Catalog _catalog;
        private readonly TextBox _search;
        private readonly TextBox _name;
        private readonly TextBox _value;
        private readonly TextBlock _hint;
        private readonly ListBox _results;
        private FlagInfo _picked;

        public string FlagName { get; private set; }
        public string FlagValue { get; private set; }
        public FlagType FlagKind { get; private set; }

        public AddFlagDialog(Catalog catalog)
        {
            _catalog = catalog;

            Title = Locale.L("Adicionar flag", "Add flag", "Agregar flag");
            Width = 560;
            Height = 540;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Palette.OpaqueBack;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            Icon = AppIcon.Window();

            Grid root = new Grid();
            root.Margin = new Thickness(18);

            for (int i = 0; i < 6; i++)
                root.RowDefinitions.Add(new RowDefinition
                {
                    Height = i == 3 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto
                });

            root.Children.Add(Palette.Label(Locale.L("Adicionar flag", "Add flag", "Agregar flag"), 17, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label(Locale.L(
                    "busque no catálogo ou digite um nome que não esteja nele",
                    "search the catalog or type a name that isn't in it",
                    "busca en el catálogo o escribe un nombre que no esté en él"),
                11, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 10);
            Grid.SetRow(sub, 1);
            root.Children.Add(sub);

            _search = Palette.MakeField(Locale.L("buscar por nome ou offset", "search by name or offset", "buscar por nombre u offset"));
            _search.TextChanged += delegate { Fill(); };
            Grid.SetRow(_search, 2);
            root.Children.Add(_search);

            _results = new ListBox();
            _results.Background = Palette.Panel;
            _results.BorderBrush = Palette.Line;
            _results.BorderThickness = new Thickness(1);
            _results.Foreground = Palette.Text;
            _results.Margin = new Thickness(0, 8, 0, 10);
            _results.ItemTemplate = ResultTemplate();
            _results.ItemContainerStyle = ResultStyle();
            _results.SelectionChanged += delegate
            {
                FlagInfo info = _results.SelectedItem as FlagInfo;
                if (info == null) return;
                _picked = info;
                _name.Text = info.Name;
                _value.Text = info.DefaultText;
            };
            _results.MouseDoubleClick += delegate { Commit(); };
            Grid.SetRow(_results, 3);
            root.Children.Add(_results);

            Grid fields = new Grid();
            fields.Margin = new Thickness(0, 0, 0, 10);
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });

            StackPanel nameBox = new StackPanel();
            nameBox.Children.Add(FieldLabel(Locale.L("nome", "name", "nombre")));
            _name = Palette.MakeField(Locale.L("NomeDaFlag", "FlagName", "NombreDeFlag"));
            _name.FontFamily = Palette.Mono;
            nameBox.Children.Add(_name);
            fields.Children.Add(nameBox);

            StackPanel valueBox = new StackPanel();
            valueBox.Children.Add(FieldLabel(Locale.L("valor", "value", "valor")));
            _value = Palette.MakeField(Locale.L("true, 240, texto", "true, 240, text", "true, 240, texto"));
            _value.FontFamily = Palette.Mono;
            valueBox.Children.Add(_value);
            Grid.SetColumn(valueBox, 2);
            fields.Children.Add(valueBox);

            Grid.SetRow(fields, 4);
            root.Children.Add(fields);

            Grid bottom = new Grid();
            _hint = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            bottom.Children.Add(_hint);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;

            Button cancel = Palette.MakeButton(Locale.L("Cancelar", "Cancel", "Cancelar"), false);
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            buttons.Children.Add(cancel);

            Button add = Palette.MakeButton(Locale.L("Adicionar", "Add", "Agregar"), true);
            add.IsDefault = true;
            add.Click += delegate { Commit(); };
            buttons.Children.Add(add);

            bottom.Children.Add(buttons);
            Grid.SetRow(bottom, 5);
            root.Children.Add(bottom);

            Content = root;

            PreviewKeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && _name.IsFocused)
                {
                    Commit();
                    e.Handled = true;
                }
            };

            Loaded += delegate
            {
                _search.Focus();
                Fill();
            };
        }

        private static TextBlock FieldLabel(string text)
        {
            TextBlock block = Palette.Label(text, 10, Palette.Muted, FontWeights.SemiBold);
            block.Margin = new Thickness(0, 0, 0, 4);
            return block;
        }

        private void Fill()
        {
            string needle = (_search.Text ?? string.Empty).Trim();

            List<FlagInfo> matches = new List<FlagInfo>();
            for (int i = 0; i < _catalog.Flags.Count; i++)
            {
                FlagInfo info = _catalog.Flags[i];
                if (needle.Length > 0 &&
                    info.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    info.OffsetHex.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                matches.Add(info);
                if (matches.Count >= 300) break;
            }

            _results.ItemsSource = matches;
            _hint.Text = string.Format(Locale.L(
                    "{0} de {1} flags no catálogo",
                    "{0} of {1} flags in the catalog",
                    "{0} de {1} flags en el catálogo"),
                matches.Count, _catalog.Flags.Count);
        }

        private void Commit()
        {
            string name = (_name.Text ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                _hint.Text = Locale.L("nome vazio", "empty name", "nombre vacío");
                _hint.Foreground = Palette.Bad;
                return;
            }

            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsWhiteSpace(name[i]))
                {
                    _hint.Text = Locale.L("o nome não pode ter espaços", "the name cannot contain spaces", "el nombre no puede contener espacios");
                    _hint.Foreground = Palette.Bad;
                    return;
                }
            }

            FlagName = name;
            FlagValue = (_value.Text ?? string.Empty).Trim();
            FlagKind = _picked != null && string.Equals(_picked.Name, name, StringComparison.Ordinal)
                ? _picked.Type
                : Catalog.ParseType(null, name, FlagValue);
            DialogResult = true;
        }

        private static Style ResultStyle()
        {
            Style style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 3, 8, 3)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,
                HorizontalAlignment.Stretch));
            return style;
        }

        private static DataTemplate ResultTemplate()
        {
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>" +
                "  <Grid>" +
                "    <Grid.ColumnDefinitions>" +
                "      <ColumnDefinition Width='*'/>" +
                "      <ColumnDefinition Width='100'/>" +
                "      <ColumnDefinition Width='56'/>" +
                "    </Grid.ColumnDefinitions>" +
                "    <TextBlock Grid.Column='0' Text='{Binding Name}' Foreground='" + Palette.ColorHex(Palette.Text.Color) + "'" +
                "               FontFamily='Consolas' FontSize='11' TextTrimming='CharacterEllipsis'/>" +
                "    <TextBlock Grid.Column='1' Text='{Binding OffsetHex}' Foreground='" + Palette.ColorHex(Palette.Text.Color) + "'" +
                "               FontFamily='Consolas' FontSize='10.5'/>" +
                "    <TextBlock Grid.Column='2' Text='{Binding TypeLabel}' Foreground='" + Palette.ColorHex(Palette.Muted.Color) + "'" +
                "               FontSize='10'/>" +
                "  </Grid>" +
                "</DataTemplate>";

            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }
    }

    internal sealed class TextPromptDialog : Window
    {
        private readonly TextBox _box;
        private readonly TextBlock _error;
        private readonly Func<string, string> _validator;

        public string ValueText { get; private set; }

        // validator, when given, receives the trimmed text and returns an
        // error message to keep the dialog open, or null/empty to accept it.
        public TextPromptDialog(string title, string hint, string initial,
            Func<string, string> validator = null)
        {
            _validator = validator;
            Title = title;
            Width = 400;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Palette.OpaqueBack;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            Icon = AppIcon.Window();

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(18);

            root.Children.Add(Palette.Label(title, 15, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label(hint, 11, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 10);
            root.Children.Add(sub);

            _box = Palette.MakeField(hint);
            _box.Text = initial ?? string.Empty;
            _box.TextChanged += delegate
            {
                if (_error != null) _error.Visibility = Visibility.Collapsed;
            };
            root.Children.Add(_box);

            _error = Palette.Label(string.Empty, 10.5, Palette.Warn, FontWeights.Normal);
            _error.Margin = new Thickness(0, 6, 0, 0);
            _error.TextWrapping = TextWrapping.Wrap;
            _error.Visibility = Visibility.Collapsed;
            root.Children.Add(_error);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 14, 0, 0);

            Button cancel = Palette.MakeButton(Locale.L("Cancelar", "Cancel", "Cancelar"), false);
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            buttons.Children.Add(cancel);

            Button ok = Palette.MakeButton(Locale.L("Salvar", "Save", "Guardar"), true);
            ok.IsDefault = true;
            ok.Click += delegate { Commit(); };
            buttons.Children.Add(ok);

            root.Children.Add(buttons);
            Content = root;

            Loaded += delegate { _box.Focus(); _box.SelectAll(); };
        }

        private void Commit()
        {
            string text = (_box.Text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                ShowError(Locale.L("digite um nome", "type a name", "escribe un nombre"));
                return;
            }
            if (_validator != null)
            {
                string problem = _validator(text);
                if (!string.IsNullOrEmpty(problem))
                {
                    ShowError(problem);
                    return;
                }
            }
            ValueText = text;
            DialogResult = true;
        }

        private void ShowError(string message)
        {
            _error.Text = message;
            _error.Visibility = Visibility.Visible;
            _box.Focus();
            _box.SelectAll();
        }
    }

    // Read-only table with every flag BRstrap injected into Roblox memory,
    // each with its value and the date/time of the last successful injection.
    internal sealed class MemoryFlagsDialog : Window
    {
        private readonly AppState _state;
        private readonly List<MemoryFlagRecord> _all = new List<MemoryFlagRecord>();
        private readonly List<MemoryFlagRecord> _shown = new List<MemoryFlagRecord>();
        private readonly TextBox _search;
        private readonly ListBox _list;
        private readonly TextBlock _count;
        private readonly TextBlock _empty;

        public MemoryFlagsDialog()
            : this(null)
        {
        }

        public MemoryFlagsDialog(AppState state)
        {
            _state = state;

            Title = Locale.L("Flags na memória", "Flags in memory", "Flags en memoria");
            Width = 860;
            Height = 610;
            MinWidth = 640;
            MinHeight = 430;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Palette.OpaqueBack;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            Icon = AppIcon.Window();

            Grid root = new Grid();
            root.Margin = new Thickness(18);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titles = new StackPanel();
            titles.Children.Add(Palette.Label(Locale.L("Flags na memória", "Flags in memory", "Flags en memoria"), 17,
                Palette.Text, FontWeights.Bold));
            TextBlock sub = Palette.Label(Locale.L(
                    "todas as flags aplicadas na memória do Roblox, com data e hora",
                    "all flags applied to Roblox memory, with date and time",
                    "todas las flags aplicadas en la memoria de Roblox, con fecha y hora"),
                11, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            titles.Children.Add(sub);
            head.Children.Add(titles);

            Button refresh = Palette.MakeButton(Locale.L("Atualizar", "Refresh", "Actualizar"), false);
            refresh.Padding = new Thickness(11, 5, 11, 5);
            refresh.Margin = new Thickness(0);
            refresh.VerticalAlignment = VerticalAlignment.Center;
            refresh.ToolTip = Locale.L(
                "recarrega o histórico de injeções na memória",
                "reloads the injection history from memory",
                "recarga el historial de inyecciones en memoria");
            refresh.Click += delegate { Reload(); };
            Grid.SetColumn(refresh, 1);
            head.Children.Add(refresh);
            root.Children.Add(head);

            _search = Palette.MakeField(Locale.L("buscar por flag, valor ou data", "search by flag, value or date", "buscar por flag, valor o fecha"));
            _search.Margin = new Thickness(0, 14, 0, 10);
            _search.TextChanged += delegate { ApplyFilter(); };
            Grid.SetRow(_search, 1);
            root.Children.Add(_search);

            Border tableHeader = new Border();
            tableHeader.Background = Palette.PanelAlt;
            tableHeader.BorderBrush = Palette.Line;
            tableHeader.BorderThickness = new Thickness(1);
            tableHeader.CornerRadius = new CornerRadius(6);
            tableHeader.Padding = new Thickness(14, 6, 14, 6);
            tableHeader.Margin = new Thickness(0, 0, 0, 6);

            Grid headerRow = new Grid();
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(146) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });

            TextBlock whenHead = Palette.Label(Locale.L("DATA E HORA", "DATE AND TIME", "FECHA Y HORA"), 9.5,
                Palette.Muted, FontWeights.SemiBold);
            headerRow.Children.Add(whenHead);

            TextBlock flagHead = Palette.Label("FLAG", 9.5,
                Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(flagHead, 1);
            headerRow.Children.Add(flagHead);

            TextBlock valueHead = Palette.Label(Locale.L("VALOR", "VALUE", "VALOR"), 9.5,
                Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(valueHead, 2);
            headerRow.Children.Add(valueHead);

            tableHeader.Child = headerRow;
            Grid.SetRow(tableHeader, 2);
            root.Children.Add(tableHeader);

            _list = new ListBox();
            _list.Background = Brushes.Transparent;
            _list.BorderThickness = new Thickness(0);
            _list.Foreground = Palette.Text;
            _list.FontFamily = Palette.Ui;
            _list.ItemTemplate = RowTemplate();
            _list.ItemContainerStyle = RowStyle();
            _list.SelectionMode = SelectionMode.Single;
            _list.Padding = new Thickness(0);
            _list.Margin = new Thickness(0);
            VirtualizingStackPanel.SetIsVirtualizing(_list, true);
            VirtualizingStackPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_list, true);
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(_list, ScrollBarVisibility.Auto);

            _empty = Palette.Label(Locale.L(
                    "nenhuma flag foi aplicada na memória ainda",
                    "no flag has been applied to memory yet",
                    "aún no se ha aplicado ninguna flag en memoria"),
                11.5, Palette.Muted, FontWeights.Normal);
            _empty.HorizontalAlignment = HorizontalAlignment.Center;
            _empty.VerticalAlignment = VerticalAlignment.Center;
            _empty.IsHitTestVisible = false;

            Grid area = new Grid();
            Border card = Palette.Card(_list, new Thickness(8, 6, 8, 6));
            area.Children.Add(card);
            area.Children.Add(_empty);
            Grid.SetRow(area, 3);
            root.Children.Add(area);

            Grid footer = new Grid();
            footer.Margin = new Thickness(2, 10, 0, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _count = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _count.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(_count);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;

            Button export = Palette.MakeButton(Locale.L("Exportar histórico", "Export history", "Exportar historial"), false);
            export.Padding = new Thickness(11, 5, 11, 5);
            export.Margin = new Thickness(0, 0, 8, 0);
            export.ToolTip = Locale.L(
                "salva as flags exibidas na busca em arquivo de texto ou JSON",
                "saves the flags shown in the search to a text or JSON file",
                "guarda las flags mostradas en la búsqueda en un archivo de texto o JSON");
            export.Click += delegate { ExportShown(); };
            actions.Children.Add(export);

            Button close = Palette.MakeButton(Locale.L("Fechar", "Close", "Cerrar"), true);
            close.IsCancel = true;
            close.Margin = new Thickness(0);
            close.Click += delegate { DialogResult = false; };
            actions.Children.Add(close);

            Grid.SetColumn(actions, 1);
            footer.Children.Add(actions);
            Grid.SetRow(footer, 4);
            root.Children.Add(footer);

            Content = root;

            Loaded += delegate
            {
                Reload();
                _search.Focus();
            };
        }

        private void Reload()
        {
            List<MemoryFlagRecord> loaded = MemoryFlagStore.Load();
            _all.Clear();
            for (int i = 0; i < loaded.Count; i++) _all.Add(loaded[i]);
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string needle = (_search.Text ?? string.Empty).Trim();
            List<MemoryFlagRecord> shown = new List<MemoryFlagRecord>();
            for (int i = 0; i < _all.Count; i++)
            {
                MemoryFlagRecord record = _all[i];
                if (needle.Length == 0 ||
                    record.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    record.Value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    record.Stamp.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    shown.Add(record);
            }

            _shown.Clear();
            _shown.AddRange(shown);
            _list.ItemsSource = shown;

            string text = string.Format(CultureInfo.InvariantCulture,
                Locale.L("{0} de {1} flags", "{0} of {1} flags", "{0} de {1} flags"),
                shown.Count, _all.Count);
            if (_all.Count > 0)
            {
                text += string.Format(CultureInfo.InvariantCulture,
                    Locale.L(" · última injeção {0}", " · last injection {0}", " · última inyección {0}"),
                    _all[0].Stamp);
            }
            _count.Text = text;

            if (_all.Count == 0)
            {
                _empty.Text = Locale.L(
                    "nenhuma flag foi aplicada na memória ainda",
                    "no flag has been applied to memory yet",
                    "aún no se ha aplicado ninguna flag en memoria");
                _empty.Visibility = Visibility.Visible;
            }
            else if (shown.Count == 0)
            {
                _empty.Text = Locale.L(
                    "nenhuma flag corresponde à busca",
                    "no flag matches the search",
                    "ninguna flag coincide con la búsqueda");
                _empty.Visibility = Visibility.Visible;
            }
            else
            {
                _empty.Visibility = Visibility.Collapsed;
            }
        }

        private void ExportShown()
        {
            if (_shown.Count == 0)
            {
                MessageBox.Show(_all.Count == 0
                        ? Locale.L(
                            "Nenhuma flag foi aplicada na memória do Roblox ainda.",
                            "No flag has been applied to Roblox memory yet.",
                            "Aún no se ha aplicado ninguna flag en la memoria de Roblox.")
                        : Locale.L(
                            "Nenhuma flag corresponde à busca; limpe a busca para exportar o histórico.",
                            "No flag matches the search; clear the search to export the history.",
                            "Ninguna flag coincide con la búsqueda; borra la búsqueda para exportar el historial."),
                    "BRstrap", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string path;
            string error;
            MemoryFlagsExportUi.Save(this, _shown, DateTime.Now, out path, out error);
            if (error != null)
            {
                MessageBox.Show(string.Format(
                        Locale.L(
                            "Não foi possível exportar o histórico:\n\n{0}",
                            "Could not export the history:\n\n{0}",
                            "No se pudo exportar el historial:\n\n{0}"),
                        error),
                    "BRstrap", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (path == null) return;

            if (_state != null)
                _state.Log("OK", string.Format(CultureInfo.InvariantCulture,
                    Locale.L(
                        "memória: histórico exportado ({0} flags) para {1}",
                        "memory: history exported ({0} flags) to {1}",
                        "memoria: historial exportado ({0} flags) a {1}"),
                    _shown.Count, Path.GetFileName(path)));

            MessageBox.Show(string.Format(CultureInfo.InvariantCulture,
                    Locale.L(
                        "Histórico exportado: {0} {1}\n\n{2}",
                        "History exported: {0} {1}\n\n{2}",
                        "Historial exportado: {0} {1}\n\n{2}"),
                    _shown.Count, _shown.Count == 1 ? "flag" : "flags", path),
                "BRstrap", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static DataTemplate RowTemplate()
        {
            string mutedInk = Palette.ColorHex(Palette.Muted.Color);
            string nameInk = Palette.ColorHex(Palette.Text.Color);
            string valueInk = Palette.ColorHex(Palette.TextSoft.Color);
            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>" +
                "  <Border Background='Transparent' Padding='6,4' Margin='0,1'>" +
                "    <Grid>" +
                "      <Grid.ColumnDefinitions>" +
                "        <ColumnDefinition Width='146'/>" +
                "        <ColumnDefinition Width='*'/>" +
                "        <ColumnDefinition Width='170'/>" +
                "      </Grid.ColumnDefinitions>" +
                "      <TextBlock Grid.Column='0' Text='{Binding Stamp}' Foreground='" + mutedInk + "'" +
                "                 FontFamily='Consolas' FontSize='10.5' VerticalAlignment='Top'/>" +
                "      <TextBlock Grid.Column='1' Text='{Binding Name}' Foreground='" + nameInk + "'" +
                "                 FontFamily='Consolas' FontSize='11' TextWrapping='Wrap'" +
                "                 Margin='0,0,12,0' VerticalAlignment='Top'/>" +
                "      <TextBlock Grid.Column='2' Text='{Binding Value}' Foreground='" + valueInk + "'" +
                "                 FontFamily='Consolas' FontSize='11' TextWrapping='Wrap'" +
                "                 VerticalAlignment='Top'/>" +
                "    </Grid>" +
                "  </Border>" +
                "</DataTemplate>";

            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private static Style RowStyle()
        {
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,
                HorizontalAlignment.Stretch);

            ControlTemplate template = new ControlTemplate(typeof(ListBoxItem));
            template.VisualTree = presenter;

            Style style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,
                HorizontalAlignment.Stretch));
            style.Setters.Add(new Setter(UIElement.FocusableProperty, false));
            return style;
        }
    }

    // Shared export flow for the memory ledger: text for reading/sharing, or
    // the same JSON layout as memory-flags.json. path == null and error == null
    // means the save dialog was cancelled.
    internal static class MemoryFlagsExportUi
    {
        public static void Save(Window owner, IList<MemoryFlagRecord> records, DateTime now,
            out string path, out string error)
        {
            path = null;
            error = null;

            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog();
            dialog.Title = Locale.L("Exportar histórico da memória", "Export memory history", "Exportar historial de memoria");
            dialog.Filter = Locale.L(
                "Texto (*.txt)|*.txt|JSON (*.json)|*.json",
                "Text (*.txt)|*.txt|JSON (*.json)|*.json",
                "Texto (*.txt)|*.txt|JSON (*.json)|*.json");
            dialog.FilterIndex = 1;
            dialog.FileName = "brstrap-memory-flags-" +
                now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".txt";

            if (dialog.ShowDialog(owner) != true) return;

            bool json = dialog.FilterIndex == 2 ||
                dialog.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

            try
            {
                string text = json
                    ? MemoryFlagStore.Serialize(records)
                    : MemoryFlagStore.ToText(records, now);
                Library.WriteAtomic(dialog.FileName, text);
            }
            catch (IOException ex)
            {
                error = ex.Message;
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                error = ex.Message;
                return;
            }
            catch (System.Security.SecurityException ex)
            {
                error = ex.Message;
                return;
            }

            path = dialog.FileName;
        }
    }
}
