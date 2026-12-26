using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class LanguageDialog : Window
    {
        private const string GlobeIconPath =
            "M12 3 C7.03 3 3 7.03 3 12 C3 16.97 7.03 21 12 21 C16.97 21 21 16.97 21 12 " +
            "C21 7.03 16.97 3 12 3 Z " +
            "M12 3 C9.45 5.4 8.2 8.5 8.2 12 C8.2 15.5 9.45 18.6 12 21 " +
            "M12 3 C14.55 5.4 15.8 8.5 15.8 12 C15.8 15.5 14.55 18.6 12 21 " +
            "M3.4 12 H20.6";
        private const string CheckIconPath = "M5 12.5 L10 17.5 L19 7.5";

        // Frozen local tones: hover stays clearly different from the selected
        // row, and the empty radio ring stays visible on the dark card.
        private static readonly Brush HoverFill = Hex("#1A2030");
        private static readonly Brush HoverBorder = Hex("#34405A");
        private static readonly Brush RingOff = Hex("#5C677E");

        private static SolidColorBrush Hex(string value)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            return brush;
        }

        public string SelectedLanguage { get; private set; }

        private LanguageDialog(string current)
        {
            SelectedLanguage = Locale.Normalize(current);
            if (SelectedLanguage.Length == 0) SelectedLanguage = Locale.Portuguese;

            Title = "BRStrap";
            Width = 560;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Background = Palette.OpaqueBack;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            Icon = AppIcon.Window();

            Border shell = new Border();
            shell.Padding = new Thickness(24);
            shell.Background = Palette.OpaqueBack;
            shell.Child = BuildPicker(SelectedLanguage, delegate(string code)
            {
                SelectedLanguage = code;
                try { DialogResult = true; } catch (Exception) { Close(); }
            }, false);
            Content = shell;
        }

        internal static FrameworkElement BuildPicker(string current, Action<string> onPick, bool overlay)
        {
            string selected = Locale.Normalize(current);
            if (selected.Length == 0) selected = Locale.Portuguese;

            Border card = new Border();
            card.Width = 500;
            card.Padding = new Thickness(28, 24, 28, 22);
            card.CornerRadius = new CornerRadius(16);
            card.Background = Palette.Panel;
            card.BorderBrush = Palette.Line;
            card.BorderThickness = new Thickness(1);
            card.MaxWidth = 560;
            card.MinWidth = 420;
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 34,
                ShadowDepth = 0,
                Opacity = 0.55
            };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            head.Margin = new Thickness(0, 0, 0, 2);

            Border markBox = new Border();
            markBox.Width = 44;
            markBox.Height = 44;
            markBox.CornerRadius = new CornerRadius(13);
            markBox.Background = Palette.AccentDim;
            markBox.BorderBrush = Palette.Line;
            markBox.BorderThickness = new Thickness(1);
            markBox.Margin = new Thickness(0, 0, 13, 0);
            markBox.Child = Palette.LineIcon(GlobeIconPath, 22, Palette.AccentInk, 1.7);
            head.Children.Add(markBox);

            StackPanel titles = new StackPanel();
            titles.VerticalAlignment = VerticalAlignment.Center;
            // "BRSTRAP" is the wordmark; keep it identical in every language.
            TextBlock eyebrow = Palette.Label("BRSTRAP", 10, Palette.AccentInk, FontWeights.SemiBold);
            titles.Children.Add(eyebrow);
            TextBlock title = Palette.Label(Locale.L("Escolha seu idioma", "Choose your language", "Elige tu idioma"), 24, Palette.Text, FontWeights.Bold);
            title.FontFamily = Palette.Display;
            title.Margin = new Thickness(0, 1, 0, 0);
            titles.Children.Add(title);
            head.Children.Add(titles);
            root.Children.Add(head);

            TextBlock sub = Palette.Label(Locale.L(
                "Escolha seu idioma / Choose your language / Elige tu idioma",
                "Choose your language / Escolha seu idioma / Elige tu idioma",
                "Elige tu idioma / Choose your language / Escolha seu idioma"), 12.5, Palette.TextSoft, FontWeights.Normal);
            sub.Margin = new Thickness(0, 10, 0, 16);
            sub.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(sub, 1);
            root.Children.Add(sub);

            StackPanel options = new StackPanel();
            // Language names stay in their own language (autonyms) so anyone can find theirs.
            options.Children.Add(MakeOption("Portugu\u00EAs", "Brasil / Portugal", Locale.Portuguese, selected, onPick));
            options.Children.Add(MakeOption("English", "United States / International", Locale.English, selected, onPick));
            options.Children.Add(MakeOption("Espa\u00F1ol", "Espa\u00F1a / Latinoam\u00E9rica", Locale.Spanish, selected, onPick));
            Grid.SetRow(options, 2);
            root.Children.Add(options);

            Border rule = new Border();
            rule.Height = 1;
            rule.Background = Palette.Line;
            rule.Margin = new Thickness(0, 4, 0, 11);
            Grid.SetRow(rule, 3);
            root.Children.Add(rule);

            TextBlock hint = Palette.Label(overlay
                ? Locale.L(
                    "Selecione para continuar. Voc\u00EA pode mudar depois na tela inicial.",
                    "Select to continue. You can change it later on the home screen.",
                    "Selecciona para continuar. Puedes cambiarlo m\u00E1s tarde en la pantalla de inicio.")
                : Locale.L(
                    "Voc\u00EA pode mudar depois na tela inicial.",
                    "You can change it later on the home screen.",
                    "Puedes cambiarlo m\u00E1s tarde en la pantalla de inicio."), 10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(2, 0, 0, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(hint, 4);
            root.Children.Add(hint);

            card.Child = root;
            return card;
        }

        private static UIElement MakeOption(string title, string subtitle, string code, string selectedCode, Action<string> onPick)
        {
            bool selected = string.Equals(selectedCode, code, StringComparison.Ordinal);

            Border border = new Border();
            border.Margin = new Thickness(0, 0, 0, 8);
            border.Padding = new Thickness(14, 12, 14, 12);
            border.CornerRadius = new CornerRadius(12);
            border.BorderThickness = new Thickness(selected ? 1.5 : 1);
            border.BorderBrush = selected ? (Brush)Palette.Accent : Palette.Line;
            border.Background = selected ? (Brush)Palette.AccentDim : Palette.PanelAlt;
            border.Cursor = Cursors.Hand;

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border flag = new Border();
            flag.Width = 40;
            flag.Height = 40;
            flag.CornerRadius = new CornerRadius(11);
            flag.Background = selected ? (Brush)Palette.Accent : Palette.Panel;
            flag.BorderBrush = selected ? (Brush)Palette.Accent : Palette.Line;
            flag.BorderThickness = new Thickness(1);
            flag.Margin = new Thickness(0, 0, 13, 0);
            flag.VerticalAlignment = VerticalAlignment.Center;
            TextBlock codeText = Palette.Label(code.ToUpperInvariant(), 11.5,
                selected ? (Brush)Palette.PrimaryButtonText : Palette.TextSoft, FontWeights.Bold);
            codeText.HorizontalAlignment = HorizontalAlignment.Center;
            codeText.VerticalAlignment = VerticalAlignment.Center;
            flag.Child = codeText;
            grid.Children.Add(flag);

            StackPanel text = new StackPanel();
            text.VerticalAlignment = VerticalAlignment.Center;
            TextBlock t = Palette.Label(title, 16, Palette.Text, FontWeights.SemiBold);
            t.FontFamily = Palette.Display;
            text.Children.Add(t);

            TextBlock s = Palette.Label(subtitle, 11.5, Palette.Muted, FontWeights.Normal);
            s.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(s);
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            Border badge = new Border();
            badge.Width = 24;
            badge.Height = 24;
            badge.CornerRadius = new CornerRadius(12);
            badge.BorderThickness = new Thickness(selected ? 0 : 1.5);
            badge.BorderBrush = selected ? Brushes.Transparent : RingOff;
            badge.Background = selected ? (Brush)Palette.Accent : Brushes.Transparent;
            badge.VerticalAlignment = VerticalAlignment.Center;
            if (selected)
            {
                Path check = Palette.LineIcon(CheckIconPath, 12, Palette.PrimaryButtonText, 2.2);
                check.HorizontalAlignment = HorizontalAlignment.Center;
                check.VerticalAlignment = VerticalAlignment.Center;
                badge.Child = check;
            }
            Grid.SetColumn(badge, 2);
            grid.Children.Add(badge);

            border.Child = grid;

            border.MouseEnter += delegate
            {
                if (string.Equals(selectedCode, code, StringComparison.Ordinal)) return;
                border.Background = HoverFill;
                border.BorderBrush = HoverBorder;
            };
            border.MouseLeave += delegate
            {
                bool isSelected = string.Equals(selectedCode, code, StringComparison.Ordinal);
                border.Background = isSelected ? (Brush)Palette.AccentDim : Palette.PanelAlt;
                border.BorderBrush = isSelected ? (Brush)Palette.Accent : Palette.Line;
            };
            border.MouseLeftButtonUp += delegate
            {
                if (onPick != null) onPick(code);
            };

            return border;
        }

        public static string Pick(string current)
        {
            try
            {
                LanguageDialog dialog = new LanguageDialog(current);
                bool? ok = dialog.ShowDialog();
                if (ok == true && !string.IsNullOrEmpty(dialog.SelectedLanguage))
                    return dialog.SelectedLanguage;
            }
            catch (Exception)
            {
            }
            return Locale.Normalize(current).Length > 0 ? Locale.Normalize(current) : Locale.Portuguese;
        }

        internal static Window CreateForPreview(string current)
        {
            return new LanguageDialog(current);
        }
    }
}