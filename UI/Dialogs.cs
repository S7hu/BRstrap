// Small modal dialogs: pick a flag from the catalog, or type a preset name.
using System;
using System.Collections.Generic;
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

            Title = "Adicionar flag";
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

            root.Children.Add(Palette.Label("Adicionar flag", 17, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label("busca no catálogo, ou digita um nome que não está nele",
                11, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 10);
            Grid.SetRow(sub, 1);
            root.Children.Add(sub);

            _search = Palette.MakeField("buscar por nome ou offset");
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
            nameBox.Children.Add(FieldLabel("nome"));
            _name = Palette.MakeField("NomeDaFlag");
            _name.FontFamily = Palette.Mono;
            nameBox.Children.Add(_name);
            fields.Children.Add(nameBox);

            StackPanel valueBox = new StackPanel();
            valueBox.Children.Add(FieldLabel("valor"));
            _value = Palette.MakeField("true, 240, texto");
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

            Button cancel = Palette.MakeButton("Cancelar", false);
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            buttons.Children.Add(cancel);

            Button add = Palette.MakeButton("Adicionar", true);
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
            _hint.Text = matches.Count + " de " + _catalog.Flags.Count + " flags no catálogo";
        }

        private void Commit()
        {
            string name = (_name.Text ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                _hint.Text = "nome vazio";
                _hint.Foreground = Palette.Bad;
                return;
            }

            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsWhiteSpace(name[i]))
                {
                    _hint.Text = "nome não pode ter espaço";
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
                "    <TextBlock Grid.Column='0' Text='{Binding Name}' Foreground='#F2F3F5'" +
                "               FontFamily='Consolas' FontSize='11' TextTrimming='CharacterEllipsis'/>" +
                "    <TextBlock Grid.Column='1' Text='{Binding OffsetHex}' Foreground='#FFFFFF'" +
                "               FontFamily='Consolas' FontSize='10.5'/>" +
                "    <TextBlock Grid.Column='2' Text='{Binding TypeLabel}' Foreground='#8A8F98'" +
                "               FontSize='10'/>" +
                "  </Grid>" +
                "</DataTemplate>";

            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }
    }

    internal sealed class TextPromptDialog : Window
    {
        private readonly TextBox _box;

        public string ValueText { get; private set; }

        public TextPromptDialog(string title, string hint, string initial)
        {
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
            root.Children.Add(_box);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 14, 0, 0);

            Button cancel = Palette.MakeButton("Cancelar", false);
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            buttons.Children.Add(cancel);

            Button ok = Palette.MakeButton("Salvar", true);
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
            if (text.Length == 0) return;
            ValueText = text;
            DialogResult = true;
        }
    }
}
