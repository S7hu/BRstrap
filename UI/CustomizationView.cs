// Customization page: button colours and the photo behind the strap.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BRStrap.Core;
using WPath = System.Windows.Shapes.Path;

namespace BRStrap.UI
{
    internal sealed class CustomizationView : Grid
    {
        private const string IconPalette =
            "M12 3 C6.5 3 2 6.9 2 12 C2 17.1 6.5 21 12 21 C13.4 21 14.2 20.1 14.2 19 " +
            "C14.2 18.4 14 17.9 13.7 17.5 C13.4 17.1 13.3 16.7 13.3 16.2 " +
            "C13.3 15.1 14.2 14.3 15.3 14.3 L17 14.3 C19.8 14.3 22 12.1 22 9.3 " +
            "C22 5.8 17.5 3 12 3 Z " +
            "M6.5 12.5 C5.7 12.5 5 11.8 5 11 C5 10.2 5.7 9.5 6.5 9.5 " +
            "C7.3 9.5 8 10.2 8 11 C8 11.8 7.3 12.5 6.5 12.5 Z " +
            "M9.5 8 C8.7 8 8 7.3 8 6.5 C8 5.7 8.7 5 9.5 5 C10.3 5 11 5.7 11 6.5 " +
            "C11 7.3 10.3 8 9.5 8 Z " +
            "M14.5 8 C13.7 8 13 7.3 13 6.5 C13 5.7 13.7 5 14.5 5 C15.3 5 16 5.7 16 6.5 " +
            "C16 7.3 15.3 8 14.5 8 Z " +
            "M17.5 12.5 C16.7 12.5 16 11.8 16 11 C16 10.2 16.7 9.5 17.5 9.5 " +
            "C18.3 9.5 19 10.2 19 11 C19 11.8 18.3 12.5 17.5 12.5 Z";

        private const string IconGlass =
            "M12 3 L20 8 V16 L12 21 L4 16 V8 Z M12 5.7 L6 9.3 V14.7 L12 18.3 L18 14.7 V9.3 Z";
        private const string IconWindow = "M3 5 H21 V19 H3 Z M3 9 H21";
        private const string IconImage =
            "M3 4 H21 V20 H3 Z M5 18 L9.5 12 L13 16 L16 13 L19 18 Z M8 9.5 A2 2 0 1 1 8 9.4 Z";
        private const string IconLayoutWide = "M3 5 H21 V19 H3 Z M3 9 H21";
        private const string IconLayoutTall = "M3 5 H21 V19 H3 Z M8 5 V19";
        private const string IconCheck = "M2.5 6.5 L5.5 9.5 L11 3.5";

        private static readonly string[] AccentPresets =
        {
            "#2F72E8", "#1FA7C9", "#2FA866", "#7C5CFF",
            "#D64C8F", "#E07A3F", "#D9534F", "#D9A62E"
        };

        private static readonly string[] SecondaryPresets =
        {
            "#141518", "#1E2126", "#16202E", "#14231B", "#24161A", "#1D1727"
        };

        private static readonly int[] DimLevels = { 25, 45, 65, 85 };

        private readonly AppState _state;
        private readonly Action _backdropChanged;
        private readonly Action _glassChanged;
        private readonly Action _layoutChanged;
        private readonly TextBox _accentInput;
        private readonly TextBox _secondaryInput;
        private readonly TextBlock _accentStatus;
        private readonly TextBlock _secondaryStatus;
        private readonly Border _accentStatusDot;
        private readonly Border _secondaryStatusDot;
        private readonly Border _accentSwatch;
        private readonly Border _secondarySwatch;
        private readonly ToggleSwitch _glassToggle;
        private readonly TextBlock _glassStatus;
        private readonly List<Border> _accentChips = new List<Border>();
        private readonly List<Border> _secondaryChips = new List<Border>();
        private readonly Border _previewPhoto;
        private readonly Border _previewShade;
        private readonly ImageBrush _previewBrush;
        private readonly GifPlayer _previewPlayer;
        private string _previewPath;
        private readonly TextBlock _previewEmpty;
        private readonly TextBlock _previewEmptyHint;
        private readonly StackPanel _previewEmptyBox;
        private readonly TextBlock _imagePath;
        private readonly Button[] _dimButtons = new Button[4];
        private Button _layoutWide;
        private Button _layoutTall;
        private WPath _layoutWideIcon;
        private WPath _layoutTallIcon;
        private TextBlock _layoutWideTitle;
        private TextBlock _layoutWideNote;
        private TextBlock _layoutTallTitle;
        private TextBlock _layoutTallNote;
        private Button _chooseButton;
        private Button _removeButton;
        private bool _importing;

        public CustomizationView(AppState state, Action backdropChanged, Action glassChanged,
            Action layoutChanged)
        {
            _state = state;
            _backdropChanged = backdropChanged;
            _glassChanged = glassChanged;
            _layoutChanged = layoutChanged;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _accentInput = Palette.MakeField("#2F72E8");
            _accentInput.FontFamily = Palette.Mono;
            _accentInput.FontSize = 11.5;
            _accentInput.Width = 98;

            _secondaryInput = Palette.MakeField("#141518");
            _secondaryInput.FontFamily = Palette.Mono;
            _secondaryInput.FontSize = 11.5;
            _secondaryInput.Width = 98;

            _accentStatus = Palette.Label(string.Empty, 9, Palette.Muted, FontWeights.SemiBold);
            _secondaryStatus = Palette.Label(string.Empty, 9, Palette.Muted, FontWeights.SemiBold);
            _accentStatusDot = Palette.Dot(Palette.Muted, 5);
            _accentStatusDot.Margin = new Thickness(0, 0, 5, 0);
            _secondaryStatusDot = Palette.Dot(Palette.Muted, 5);
            _secondaryStatusDot.Margin = new Thickness(0, 0, 5, 0);

            _accentSwatch = new Border();
            _accentSwatch.Width = 32;
            _accentSwatch.Height = 32;
            _accentSwatch.CornerRadius = new CornerRadius(9);
            _accentSwatch.Background = Palette.Accent;
            _accentSwatch.BorderBrush = Palette.Line;
            _accentSwatch.BorderThickness = new Thickness(1);
            _accentSwatch.Margin = new Thickness(0, 0, 10, 0);
            _accentSwatch.VerticalAlignment = VerticalAlignment.Center;

            _secondarySwatch = new Border();
            _secondarySwatch.Width = 32;
            _secondarySwatch.Height = 32;
            _secondarySwatch.CornerRadius = new CornerRadius(9);
            _secondarySwatch.Background = Palette.ButtonSecondary;
            _secondarySwatch.BorderBrush = Palette.Line;
            _secondarySwatch.BorderThickness = new Thickness(1);
            _secondarySwatch.Margin = new Thickness(0, 0, 10, 0);
            _secondarySwatch.VerticalAlignment = VerticalAlignment.Center;

            _previewPhoto = new Border();
            _previewPhoto.CornerRadius = new CornerRadius(8);

            _previewBrush = new ImageBrush();
            _previewBrush.Stretch = Stretch.UniformToFill;
            _previewPhoto.Background = _previewBrush;
            _previewPlayer = new GifPlayer(delegate(BitmapSource source)
            {
                _previewBrush.ImageSource = source;
            });

            _previewShade = new Border();
            _previewShade.CornerRadius = new CornerRadius(8);
            _previewShade.Background = Brushes.Transparent;

            _previewEmpty = Palette.Label("nenhum fundo escolhido", 11, Palette.Text,
                FontWeights.SemiBold);
            _previewEmpty.HorizontalAlignment = HorizontalAlignment.Center;
            _previewEmptyHint = Palette.Label("escolha uma imagem ou GIF ao lado", 9.5,
                Palette.Muted, FontWeights.Normal);
            _previewEmptyHint.HorizontalAlignment = HorizontalAlignment.Center;
            _previewEmptyHint.Margin = new Thickness(0, 3, 0, 0);

            StackPanel empty = new StackPanel();
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.VerticalAlignment = VerticalAlignment.Center;

            Border emptyIcon = Palette.IconBox(IconImage, 34, 16, Palette.Panel, Palette.Muted);
            emptyIcon.BorderBrush = Palette.Line;
            emptyIcon.BorderThickness = new Thickness(1);
            emptyIcon.HorizontalAlignment = HorizontalAlignment.Center;
            emptyIcon.Margin = new Thickness(0, 0, 0, 9);
            empty.Children.Add(emptyIcon);
            empty.Children.Add(_previewEmpty);
            empty.Children.Add(_previewEmptyHint);
            _previewEmptyBox = empty;

            _imagePath = Palette.MonoLabel(string.Empty, 10, Palette.Muted);
            _imagePath.TextTrimming = TextTrimming.CharacterEllipsis;

            _glassToggle = new ToggleSwitch(_state.Settings.Glass);
            _glassToggle.ToolTip = "deixa o app aberto atrás do Strap visível através da janela";
            _glassToggle.Changed += delegate { ApplyGlass(); };
            _glassStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.Normal);

            Children.Add(BuildHeader());

            StackPanel stack = new StackPanel();
            stack.Children.Add(ColorCard());

            Grid settingsRow = new Grid();
            settingsRow.Margin = new Thickness(0, 0, 0, 10);
            settingsRow.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            settingsRow.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            Grid glass = GlassCard();
            glass.Margin = new Thickness(0, 0, 7, 0);
            settingsRow.Children.Add(glass);

            Grid layout = LayoutCard();
            layout.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetColumn(layout, 1);
            settingsRow.Children.Add(layout);
            stack.Children.Add(settingsRow);

            stack.Children.Add(BackdropCard());

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = stack;
            Grid.SetRow(scroll, 1);
            Children.Add(scroll);

            IsVisibleChanged += delegate
            {
                if (IsVisible) UpdateBackdropPreview();
                else
                {
                    _previewPlayer.Stop();
                    _previewPath = null;
                }
            };
            Unloaded += delegate
            {
                _previewPlayer.Stop();
                _previewPath = null;
            };

            Refresh();
        }

        public void Refresh()
        {
            if (_accentInput == null) return;

            _accentInput.Text = _state.Settings.AccentColor ?? string.Empty;
            _secondaryInput.Text = _state.Settings.SecondaryColor ?? string.Empty;

            MarkSelected(_accentChips, _state.Settings.AccentColor);
            MarkSelected(_secondaryChips, _state.Settings.SecondaryColor);

            bool accentCustom = !string.IsNullOrEmpty(_state.Settings.AccentColor);
            bool secondaryCustom = !string.IsNullOrEmpty(_state.Settings.SecondaryColor);
            SetStatus(_accentStatus, _accentStatusDot, accentCustom ? "personalizada" : "padrão",
                accentCustom ? Palette.Good : Palette.Muted);
            SetStatus(_secondaryStatus, _secondaryStatusDot,
                secondaryCustom ? "personalizado" : "padrão",
                secondaryCustom ? Palette.Good : Palette.Muted);

            UpdateBackdropPreview();
            UpdateDimButtons();
            UpdateGlass();
            UpdateLayoutButtons();
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            Border pill = Palette.Pill("personalização ao vivo", Palette.Accent, true);
            return Palette.Hero("CUSTOMIZAÇÃO",
                "cores, efeito vidro, formato da janela e fundo do BRstrap",
                IconPalette, pill, 3);
        }

        // ---------- colours ----------

        private UIElement ColorCard()
        {
            StackPanel body = new StackPanel();

            body.Children.Add(Palette.CardHead(IconPalette, "COR DOS BOTÕES",
                "muda na hora · salvo automaticamente", null));

            Grid panels = new Grid();
            panels.Margin = new Thickness(0, 12, 0, 0);
            panels.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            panels.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            Border accent = ColorPanel("Cor de destaque",
                "botões principais, navegação ativa, toggles e detalhes.",
                _accentInput, _accentStatus, _accentStatusDot, _accentChips, _accentSwatch,
                AccentPresets, true);
            accent.Margin = new Thickness(0, 0, 7, 0);
            panels.Children.Add(accent);

            Border secondary = ColorPanel("Fundo dos botões",
                "botões secundários e ações neutras.",
                _secondaryInput, _secondaryStatus, _secondaryStatusDot, _secondaryChips,
                _secondarySwatch, SecondaryPresets, false);
            secondary.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetColumn(secondary, 1);
            panels.Children.Add(secondary);

            body.Children.Add(panels);
            body.Children.Add(LivePreview());

            Border card = Palette.SurfaceCard(body, new Thickness(16, 13, 16, 15));
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 0, 4);
        }

        private Border ColorPanel(string title, string description, TextBox input,
            TextBlock status, Border statusDot, List<Border> chips, Border swatch,
            string[] presets, bool accent)
        {
            Border panel = new Border();
            panel.Background = Palette.PanelAlt;
            panel.BorderBrush = Palette.Line;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = new CornerRadius(9);
            panel.Padding = new Thickness(13, 12, 13, 11);

            StackPanel section = new StackPanel();

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            head.Children.Add(swatch);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(Palette.Label(title, 12, Palette.Text, FontWeights.SemiBold));
            Grid.SetColumn(words, 1);
            head.Children.Add(words);

            Border badge = new Border();
            badge.Background = Palette.Panel;
            badge.BorderBrush = Palette.Line;
            badge.BorderThickness = new Thickness(1);
            badge.CornerRadius = new CornerRadius(10);
            badge.Padding = new Thickness(8, 3, 9, 3);
            badge.VerticalAlignment = VerticalAlignment.Center;

            StackPanel badgeRow = new StackPanel();
            badgeRow.Orientation = Orientation.Horizontal;
            badgeRow.VerticalAlignment = VerticalAlignment.Center;
            badgeRow.Children.Add(statusDot);
            badgeRow.Children.Add(status);
            badge.Child = badgeRow;

            Grid.SetColumn(badge, 2);
            head.Children.Add(badge);
            section.Children.Add(head);

            TextBlock desc = Palette.Label(description, 9.5, Palette.Muted, FontWeights.Normal);
            desc.Margin = new Thickness(0, 8, 0, 0);
            desc.TextWrapping = TextWrapping.Wrap;
            section.Children.Add(desc);

            WrapPanel swatches = new WrapPanel();
            swatches.Margin = new Thickness(0, 10, 0, 4);
            for (int i = 0; i < presets.Length; i++)
            {
                string hex = presets[i];
                Color swatchColor = (Color)ColorConverter.ConvertFromString(hex);

                Border chip = new Border();
                chip.Width = 26;
                chip.Height = 26;
                chip.CornerRadius = new CornerRadius(7);
                chip.Background = new SolidColorBrush(swatchColor);
                chip.BorderBrush = Palette.Line;
                chip.BorderThickness = new Thickness(1);
                chip.Margin = new Thickness(0, 0, 7, 0);
                chip.Cursor = Cursors.Hand;
                chip.ToolTip = hex;
                chip.Tag = hex;

                WPath check = new WPath();
                check.Data = Geometry.Parse(IconCheck);
                check.Stroke = ContrastBrush(swatchColor);
                check.StrokeThickness = 2;
                check.StrokeStartLineCap = PenLineCap.Round;
                check.StrokeEndLineCap = PenLineCap.Round;
                check.StrokeLineJoin = PenLineJoin.Round;
                check.Width = 12;
                check.Height = 12;
                check.Stretch = Stretch.Uniform;
                check.Visibility = Visibility.Collapsed;
                check.IsHitTestVisible = false;
                chip.Child = check;

                chip.MouseLeftButtonUp += delegate
                {
                    input.Text = hex;
                    if (accent) ApplyAccent(hex);
                    else ApplySecondary(hex);
                };
                Palette.AttachScaleHover(chip, 1.1);

                swatches.Children.Add(chip);
                chips.Add(chip);
            }
            section.Children.Add(swatches);

            WrapPanel controls = new WrapPanel();
            controls.Margin = new Thickness(0, 3, 0, 0);

            input.Margin = new Thickness(0, 0, 6, 6);
            controls.Children.Add(input);

            Button apply = SmallButton("Aplicar", true);
            apply.Click += delegate
            {
                if (accent) ApplyAccentFromInput();
                else ApplySecondaryFromInput();
            };
            controls.Children.Add(apply);

            Button picker = SmallButton("Paleta", false);
            picker.ToolTip = "abre a paleta com todas as cores";
            System.Windows.Automation.AutomationProperties.SetName(picker, "Escolher cor na paleta");
            picker.Click += delegate { PickColor(accent); };
            controls.Children.Add(picker);

            Button reset = SmallButton("Padrão", false);
            reset.Margin = new Thickness(0, 0, 0, 6);
            reset.ToolTip = "restaura a cor padrão do BRstrap";
            reset.Click += delegate
            {
                if (accent) ResetAccentTheme();
                else ResetSecondaryTheme();
            };
            controls.Children.Add(reset);

            section.Children.Add(controls);
            panel.Child = section;
            return panel;
        }

        private static Button SmallButton(string text, bool primary)
        {
            Button button = Palette.MakeButton(text, primary);
            button.FontSize = 11.5;
            button.Height = 30;
            button.Padding = new Thickness(10, 0, 10, 0);
            button.Margin = new Thickness(0, 0, 6, 6);
            return button;
        }

        private static Button PreviewButton(string text, bool primary)
        {
            Button button = Palette.MakeButton(text, primary);
            button.FontSize = 11.5;
            button.Padding = new Thickness(13, 6, 13, 6);
            button.Margin = new Thickness(0);
            button.IsHitTestVisible = false;
            button.Focusable = false;
            button.Cursor = Cursors.Arrow;
            return button;
        }

        private static Brush ContrastBrush(Color color)
        {
            double luminance = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
            return luminance > 0.58 ? (Brush)Palette.OpaqueBack : Brushes.White;
        }

        private Border LivePreview()
        {
            Border preview = new Border();
            preview.Background = Palette.Panel;
            preview.BorderBrush = Palette.Line;
            preview.BorderThickness = new Thickness(1);
            preview.CornerRadius = new CornerRadius(9);
            preview.Padding = new Thickness(13, 10, 13, 12);
            preview.Margin = new Thickness(0, 12, 0, 0);

            StackPanel body = new StackPanel();

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel caption = new StackPanel();
            caption.Orientation = Orientation.Horizontal;
            Border captionDot = Palette.Dot(Palette.Accent, 5);
            captionDot.Margin = new Thickness(0, 0, 6, 0);
            caption.Children.Add(captionDot);
            caption.Children.Add(Palette.Label("PRÉVIA AO VIVO", 8.5, Palette.Muted,
                FontWeights.SemiBold));
            head.Children.Add(caption);

            TextBlock hint = Palette.Label("botões, navegação e toggle acompanham as cores",
                9, Palette.Muted, FontWeights.Normal);
            hint.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(hint, 1);
            head.Children.Add(hint);
            body.Children.Add(head);

            WrapPanel row = new WrapPanel();
            row.Margin = new Thickness(0, 10, 0, 0);

            Border navActive = new Border();
            navActive.Background = Palette.AccentDim;
            navActive.BorderBrush = Palette.Line;
            navActive.BorderThickness = new Thickness(1);
            navActive.CornerRadius = new CornerRadius(8);
            navActive.Padding = new Thickness(10, 5, 11, 5);
            navActive.Margin = new Thickness(0, 0, 10, 4);
            navActive.VerticalAlignment = VerticalAlignment.Center;

            StackPanel navLine = new StackPanel();
            navLine.Orientation = Orientation.Horizontal;
            navLine.VerticalAlignment = VerticalAlignment.Center;
            Border navDot = Palette.Dot(Palette.Accent, 5);
            navDot.Margin = new Thickness(0, 0, 6, 0);
            navLine.Children.Add(navDot);
            navLine.Children.Add(Palette.Label("Início", 10.5, Palette.NavActiveText,
                FontWeights.SemiBold));
            navActive.Child = navLine;
            row.Children.Add(navActive);

            Button primary = PreviewButton("Botão principal", true);
            primary.Margin = new Thickness(0, 0, 7, 4);
            row.Children.Add(primary);

            Button secondary = PreviewButton("Botão secundário", false);
            secondary.Margin = new Thickness(0, 0, 12, 4);
            row.Children.Add(secondary);

            StackPanel toggleSample = new StackPanel();
            toggleSample.Orientation = Orientation.Horizontal;
            toggleSample.VerticalAlignment = VerticalAlignment.Center;
            toggleSample.Margin = new Thickness(0, 0, 0, 4);
            toggleSample.IsHitTestVisible = false;

            Border track = new Border();
            track.Width = 38;
            track.Height = 21;
            track.CornerRadius = new CornerRadius(11);
            track.Background = Palette.Accent;
            track.BorderBrush = Palette.Accent;
            track.BorderThickness = new Thickness(1);

            Border thumb = new Border();
            thumb.Width = 14;
            thumb.Height = 14;
            thumb.CornerRadius = new CornerRadius(7);
            thumb.Background = Palette.Back;
            thumb.HorizontalAlignment = HorizontalAlignment.Right;
            thumb.VerticalAlignment = VerticalAlignment.Center;
            thumb.Margin = new Thickness(0, 0, 3, 0);
            track.Child = thumb;
            toggleSample.Children.Add(track);

            TextBlock toggleLabel = Palette.Label("toggle ligado", 9.5, Palette.Muted,
                FontWeights.Normal);
            toggleLabel.Margin = new Thickness(7, 0, 0, 0);
            toggleSample.Children.Add(toggleLabel);
            row.Children.Add(toggleSample);

            body.Children.Add(row);
            preview.Child = body;
            return preview;
        }

        // ---------- glass ----------

        private Grid GlassCard()
        {
            StackPanel body = new StackPanel();

            TextBlock desc = Palette.Label(
                "deixa o app aberto atrás do Strap aparecer através da janela, com desfoque.",
                10, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(Palette.CardHead(IconGlass, "EFEITO VIDRO", desc, null));

            Border strip = new Border();
            strip.Background = Palette.PanelAlt;
            strip.BorderBrush = Palette.Line;
            strip.BorderThickness = new Thickness(1);
            strip.CornerRadius = new CornerRadius(8);
            strip.Padding = new Thickness(12, 9, 12, 9);
            strip.Margin = new Thickness(0, 12, 0, 0);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(Palette.Label("janela translúcida", 11.5, Palette.Text,
                FontWeights.SemiBold));
            TextBlock state = Palette.Label("mostra o que está atrás da janela", 9,
                Palette.Muted, FontWeights.Normal);
            state.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(state);
            row.Children.Add(words);

            StackPanel control = new StackPanel();
            control.Orientation = Orientation.Horizontal;
            control.VerticalAlignment = VerticalAlignment.Center;
            _glassStatus.Margin = new Thickness(0, 0, 9, 0);
            control.Children.Add(_glassStatus);
            control.Children.Add(_glassToggle);
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            strip.Child = row;
            body.Children.Add(strip);

            TextBlock note = Palette.Label(
                "o app que estiver atrás do Strap aparece ao vivo; o fundo personalizado fica oculto enquanto o efeito estiver ligado.",
                9.5, Palette.Muted, FontWeights.Normal);
            note.Margin = new Thickness(0, 9, 0, 0);
            note.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(note);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0);
            return Palette.WithShine(card, 1, 4);
        }

        private void ApplyGlass()
        {
            _state.Settings.Glass = _glassToggle.IsOn;
            _state.Settings.Save();

            if (_glassChanged != null) _glassChanged();
            UpdateGlass();
            _state.Log("OK", _glassToggle.IsOn
                ? "vidro: fundo do app ligado" : "vidro: desligado");
        }

        private void UpdateGlass()
        {
            if (_glassStatus == null) return;

            _glassToggle.IsOn = _state.Settings.Glass;
            _glassStatus.Text = _state.Settings.Glass ? "ligado" : "desligado";
            _glassStatus.Foreground = _state.Settings.Glass ? Palette.Good : Palette.Muted;
        }

        // ---------- window layout ----------

        private Grid LayoutCard()
        {
            StackPanel body = new StackPanel();

            TextBlock desc = Palette.Label(
                "escolha a janela larga, com a navegação no topo, ou a alta, com a navegação na lateral.",
                10, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(Palette.CardHead(IconWindow, "FORMATO DA JANELA", desc, null));

            _layoutWide = LayoutOptionButton("Horizontal", "navegação no topo",
                IconLayoutWide, out _layoutWideIcon, out _layoutWideTitle, out _layoutWideNote);
            _layoutWide.ToolTip = "janela larga, com a navegação no topo";
            _layoutWide.Click += delegate { SetLayout("horizontal"); };

            _layoutTall = LayoutOptionButton("Vertical", "navegação na lateral",
                IconLayoutTall, out _layoutTallIcon, out _layoutTallTitle, out _layoutTallNote);
            _layoutTall.Margin = new Thickness(8, 0, 0, 0);
            _layoutTall.ToolTip = "janela alta, com a navegação na lateral";
            _layoutTall.Click += delegate { SetLayout("vertical"); };

            Grid choices = new Grid();
            choices.Margin = new Thickness(0, 12, 0, 0);
            choices.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            choices.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            choices.Children.Add(_layoutWide);
            Grid.SetColumn(_layoutTall, 1);
            choices.Children.Add(_layoutTall);
            body.Children.Add(choices);

            TextBlock note = Palette.Label(
                "a troca é imediata; a janela volta ao tamanho padrão do formato escolhido.",
                9.5, Palette.Muted, FontWeights.Normal);
            note.Margin = new Thickness(0, 9, 0, 0);
            note.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(note);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0);
            return Palette.WithShine(card, 2, 4);
        }

        private static Button LayoutOptionButton(string title, string caption, string iconData,
            out WPath icon, out TextBlock titleBlock, out TextBlock noteBlock)
        {
            Button button = Palette.MakeButton(string.Empty, false);
            button.FontSize = 11.5;
            button.Padding = new Thickness(10, 8, 11, 8);
            button.Margin = new Thickness(0);
            button.MinHeight = 46;

            icon = StrokeIcon(iconData, 16, Palette.Muted, 1.5);
            icon.Margin = new Thickness(0, 0, 9, 0);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            titleBlock = Palette.Label(title, 11.5, Palette.Text, FontWeights.SemiBold);
            noteBlock = Palette.Label(caption, 9, Palette.Muted, FontWeights.Normal);
            noteBlock.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(titleBlock);
            words.Children.Add(noteBlock);

            StackPanel content = new StackPanel();
            content.Orientation = Orientation.Horizontal;
            content.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(icon);
            content.Children.Add(words);
            button.Content = content;
            return button;
        }

        private static WPath StrokeIcon(string data, double size, Brush colour, double thickness)
        {
            WPath icon = new WPath();
            icon.Data = Geometry.Parse(data);
            icon.Stroke = colour;
            icon.StrokeThickness = thickness;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.IsHitTestVisible = false;
            return icon;
        }

        private void SetLayout(string layout)
        {
            if (string.Equals(_state.Settings.WindowLayout, layout,
                    StringComparison.OrdinalIgnoreCase))
                return;

            _state.Settings.WindowLayout = layout;
            _state.Settings.Save();
            UpdateLayoutButtons();
            if (_layoutChanged != null) _layoutChanged();

            _state.Log("INFO", "janela: " + (layout == "vertical" ? "vertical" : "horizontal"));
        }

        private void UpdateLayoutButtons()
        {
            if (_layoutWide == null || _layoutTall == null) return;

            bool vertical = string.Equals(_state.Settings.WindowLayout, "vertical",
                StringComparison.OrdinalIgnoreCase);
            PaintLayoutOption(_layoutWide, _layoutWideIcon, _layoutWideTitle, _layoutWideNote,
                !vertical);
            PaintLayoutOption(_layoutTall, _layoutTallIcon, _layoutTallTitle, _layoutTallNote,
                vertical);
        }

        private static void PaintLayoutOption(Button button, WPath icon, TextBlock title,
            TextBlock note, bool selected)
        {
            Brush foreground = selected ? (Brush)Palette.PrimaryButtonText : Palette.Text;
            Brush hover = selected ? (Brush)Palette.AccentHover : (Brush)Palette.ButtonSecondaryHover;

            Palette.SetButtonBase(button,
                selected ? (Brush)Palette.Accent : Palette.ButtonSecondary,
                selected ? (Brush)Palette.Accent : Palette.Line,
                foreground,
                hover,
                hover,
                foreground);
            icon.Stroke = foreground;
            title.Foreground = foreground;
            note.Foreground = foreground;
            note.Opacity = selected ? 0.72 : 0.82;
        }

        private void PickColor(bool accent)
        {
            Color current;
            string text = accent ? _accentInput.Text : _secondaryInput.Text;
            if (!Palette.TryParseColor(text, out current))
                current = accent ? Palette.Accent.Color : Palette.ButtonSecondary.Color;

            ColorPickerDialog dialog = new ColorPickerDialog(current);
            Window owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            if (dialog.ShowDialog() != true) return;

            string hex = Palette.ColorHex(dialog.SelectedColor);
            if (accent)
            {
                _accentInput.Text = hex;
                ApplyAccent(hex);
            }
            else
            {
                _secondaryInput.Text = hex;
                ApplySecondary(hex);
            }
        }

        private void ApplyAccentFromInput()
        {
            Color color;
            if (!Palette.TryParseColor(_accentInput.Text, out color))
            {
                SetStatus(_accentStatus, _accentStatusDot, "usa #RRGGBB", Palette.Bad);
                _state.Log("WARN", "customização: cor de destaque inválida");
                return;
            }

            ApplyAccent(Palette.ColorHex(color));
        }

        private void ApplySecondaryFromInput()
        {
            Color color;
            if (!Palette.TryParseColor(_secondaryInput.Text, out color))
            {
                SetStatus(_secondaryStatus, _secondaryStatusDot, "usa #RRGGBB", Palette.Bad);
                _state.Log("WARN", "customização: cor dos botões inválida");
                return;
            }

            ApplySecondary(Palette.ColorHex(color));
        }

        private void ApplyAccent(string hex)
        {
            _state.Settings.AccentColor = hex;
            _state.Settings.Save();
            Palette.ApplyAccent(hex);

            _accentInput.Text = hex;
            SetStatus(_accentStatus, _accentStatusDot, "aplicada", Palette.Good);
            MarkSelected(_accentChips, hex);
            _state.Log("OK", "customização: cor de destaque " + hex);
        }

        private void ApplySecondary(string hex)
        {
            _state.Settings.SecondaryColor = hex;
            _state.Settings.Save();
            Palette.ApplySecondary(hex);

            _secondaryInput.Text = hex;
            SetStatus(_secondaryStatus, _secondaryStatusDot, "aplicado", Palette.Good);
            MarkSelected(_secondaryChips, hex);
            _state.Log("OK", "customização: fundo dos botões " + hex);
        }

        private void ResetAccentTheme()
        {
            _state.Settings.AccentColor = string.Empty;
            _state.Settings.Save();
            Palette.ResetAccent();

            _accentInput.Text = string.Empty;
            SetStatus(_accentStatus, _accentStatusDot, "padrão", Palette.Muted);
            MarkSelected(_accentChips, string.Empty);
            _state.Log("INFO", "customização: cor de destaque restaurada");
        }

        private void ResetSecondaryTheme()
        {
            _state.Settings.SecondaryColor = string.Empty;
            _state.Settings.Save();
            Palette.ResetSecondary();

            _secondaryInput.Text = string.Empty;
            SetStatus(_secondaryStatus, _secondaryStatusDot, "padrão", Palette.Muted);
            MarkSelected(_secondaryChips, string.Empty);
            _state.Log("INFO", "customização: fundo dos botões restaurado");
        }

        private static void MarkSelected(List<Border> chips, string hex)
        {
            for (int i = 0; i < chips.Count; i++)
            {
                bool selected = !string.IsNullOrEmpty(hex) &&
                    string.Equals(chips[i].Tag as string, hex, StringComparison.OrdinalIgnoreCase);
                chips[i].BorderBrush = selected ? Palette.Text : Palette.Line;
                chips[i].BorderThickness = new Thickness(selected ? 2 : 1);

                WPath check = chips[i].Child as WPath;
                if (check != null)
                    check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static void SetStatus(TextBlock block, Border dot, string text, Brush colour)
        {
            if (block != null)
            {
                block.Text = text;
                block.Foreground = colour;
            }
            if (dot != null) dot.Background = colour;
        }

        // ---------- backdrop ----------

        private UIElement BackdropCard()
        {
            StackPanel body = new StackPanel();

            TextBlock desc = Palette.Label(
                "a imagem ou o GIF aparece atrás dos cards do Strap. GIFs são ajustados na importação para tocar sem falhas.",
                10, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;

            TextBlock hint = Palette.Label("PNG, JPG, BMP ou GIF animado", 9.5, Palette.Muted,
                FontWeights.Normal);
            hint.HorizontalAlignment = HorizontalAlignment.Right;
            hint.VerticalAlignment = VerticalAlignment.Center;
            body.Children.Add(Palette.CardHead(IconImage, "FUNDO DO STRAP", desc, hint));

            Grid content = new Grid();
            content.Margin = new Thickness(0, 12, 0, 0);
            content.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(5, GridUnitType.Star)
            });
            content.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(6, GridUnitType.Star)
            });

            Border frame = new Border();
            frame.Height = 178;
            frame.Background = Palette.PanelAlt;
            frame.BorderBrush = Palette.Line;
            frame.BorderThickness = new Thickness(1);
            frame.CornerRadius = new CornerRadius(9);
            frame.ClipToBounds = true;
            frame.Margin = new Thickness(0, 0, 16, 0);

            Grid preview = new Grid();
            preview.Children.Add(_previewPhoto);
            preview.Children.Add(_previewShade);
            preview.Children.Add(_previewEmptyBox);

            Border badge = new Border();
            badge.Background = new SolidColorBrush(Color.FromArgb(200, 5, 5, 6));
            badge.BorderBrush = Palette.Line;
            badge.BorderThickness = new Thickness(1);
            badge.CornerRadius = new CornerRadius(10);
            badge.Padding = new Thickness(8, 2, 8, 3);
            badge.HorizontalAlignment = HorizontalAlignment.Left;
            badge.VerticalAlignment = VerticalAlignment.Top;
            badge.Margin = new Thickness(9, 9, 0, 0);

            StackPanel badgeRow = new StackPanel();
            badgeRow.Orientation = Orientation.Horizontal;
            badgeRow.VerticalAlignment = VerticalAlignment.Center;
            Border badgeDot = Palette.Dot(Palette.Accent, 5);
            badgeDot.Margin = new Thickness(0, 0, 5, 0);
            badgeRow.Children.Add(badgeDot);
            badgeRow.Children.Add(Palette.Label("PRÉVIA", 8, Palette.Muted, FontWeights.SemiBold));
            badge.Child = badgeRow;
            preview.Children.Add(badge);

            frame.Child = preview;
            content.Children.Add(frame);

            StackPanel controls = new StackPanel();
            Grid.SetColumn(controls, 1);

            Border fileBox = new Border();
            fileBox.Background = Palette.PanelAlt;
            fileBox.BorderBrush = Palette.Line;
            fileBox.BorderThickness = new Thickness(1);
            fileBox.CornerRadius = new CornerRadius(7);
            fileBox.Padding = new Thickness(10, 6, 10, 7);

            StackPanel fileBody = new StackPanel();
            fileBody.Children.Add(Palette.Label("ARQUIVO ATUAL", 8, Palette.Muted,
                FontWeights.SemiBold));
            _imagePath.Margin = new Thickness(0, 3, 0, 0);
            fileBody.Children.Add(_imagePath);
            fileBox.Child = fileBody;
            controls.Children.Add(fileBox);

            WrapPanel actions = new WrapPanel();
            actions.Margin = new Thickness(0, 9, 0, 0);

            Button choose = Palette.MakeButton("Escolher fundo", true);
            choose.FontSize = 11.5;
            choose.Padding = new Thickness(12, 6, 12, 6);
            choose.Margin = new Thickness(0, 0, 7, 7);
            choose.Click += delegate { ChooseImage(); };
            _chooseButton = choose;
            actions.Children.Add(choose);

            Button remove = Palette.MakeButton("Remover fundo", false);
            remove.FontSize = 11.5;
            remove.Padding = new Thickness(12, 6, 12, 6);
            remove.Margin = new Thickness(0, 0, 0, 7);
            remove.Click += delegate { RemoveBackdrop(); };
            _removeButton = remove;
            actions.Children.Add(remove);
            controls.Children.Add(actions);

            TextBlock dimLabel = Palette.Label("ESCURECER FUNDO", 8.5, Palette.Muted,
                FontWeights.SemiBold);
            dimLabel.Margin = new Thickness(0, 3, 0, 6);
            controls.Children.Add(dimLabel);

            StackPanel dimRow = new StackPanel();
            dimRow.Orientation = Orientation.Horizontal;
            for (int i = 0; i < DimLevels.Length; i++)
            {
                int level = DimLevels[i];

                Button button = Palette.MakeButton(
                    level.ToString(CultureInfo.InvariantCulture) + "%", false);
                button.FontSize = 11.5;
                button.Padding = new Thickness(11, 0, 11, 0);
                button.Height = 28;
                button.Margin = new Thickness(0, 0, 6, 0);
                button.ToolTip = "escurecer o fundo em " + level + "%";
                button.Click += delegate { SetDim(level); };
                dimRow.Children.Add(button);
                _dimButtons[i] = button;
            }
            controls.Children.Add(dimRow);

            TextBlock dimHint = Palette.Label(
                "mais escuro = fundo mais discreto atrás dos cards.", 9.5, Palette.Muted,
                FontWeights.Normal);
            dimHint.Margin = new Thickness(0, 8, 0, 0);
            dimHint.TextWrapping = TextWrapping.Wrap;
            controls.Children.Add(dimHint);

            content.Children.Add(controls);
            body.Children.Add(content);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 3, 4);
        }

        private void ChooseImage()
        {
            if (_importing) return;

            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.Title = "Escolher fundo do Strap";
            dialog.Filter = "Imagens e GIFs (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|" +
                            "Todos os arquivos (*.*)|*.*";

            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            if (Palette.LoadImage(dialog.FileName) == null)
            {
                _state.Log("WARN", "fundo: arquivo inválido ou formato não suportado");
                return;
            }

            string source = dialog.FileName;
            string name = Path.GetFileName(source);
            string extension = Path.GetExtension(source);
            if (string.IsNullOrEmpty(extension)) extension = ".png";
            string destination = Path.Combine(ClientSettings.AppDir,
                "backdrop" + extension.ToLowerInvariant());

            try
            {
                ClientSettings.EnsureFolders();
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "fundo: não foi possível preparar a pasta: " + ex.Message);
                return;
            }

            _importing = true;
            if (_chooseButton != null) _chooseButton.IsEnabled = false;
            if (_removeButton != null) _removeButton.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;

            if (string.Equals(extension, ".gif", StringComparison.OrdinalIgnoreCase))
            {
                _previewEmpty.Text = "preparando o GIF...";
                _previewEmptyHint.Text = "aguarde enquanto o arquivo é otimizado";
                _previewEmptyBox.Visibility = Visibility.Visible;
            }

            Task.Factory.StartNew(delegate { Backdrop.Import(source, destination); })
                .ContinueWith(delegate(Task task)
                {
                    try
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            FinishImport(task, name, destination);
                        }));
                    }
                    catch (InvalidOperationException)
                    {
                    }
                });
        }

        private void FinishImport(Task task, string name, string destination)
        {
            _importing = false;
            if (_chooseButton != null) _chooseButton.IsEnabled = true;
            if (_removeButton != null) _removeButton.IsEnabled = true;
            Mouse.OverrideCursor = null;

            if (task.IsFaulted)
            {
                Exception error = task.Exception == null ? null : task.Exception.GetBaseException();
                _state.Log("WARN", "fundo: não foi possível importar o arquivo" +
                    (error == null ? string.Empty : ": " + error.Message));
                UpdateBackdropPreview();
                return;
            }

            try
            {
                string[] old = Directory.GetFiles(ClientSettings.AppDir, "backdrop.*");
                for (int i = 0; i < old.Length; i++)
                {
                    if (string.Equals(old[i], destination, StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(old[i]); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }

                _state.Settings.BackgroundImage = destination;
                _state.Settings.Save();
                if (_backdropChanged != null) _backdropChanged();
                UpdateBackdropPreview();
                _state.Log("OK", "fundo: " + name);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "fundo: falha ao salvar a escolha: " + ex.Message);
                UpdateBackdropPreview();
            }
        }

        private void RemoveBackdrop()
        {
            if (_importing) return;

            string path = _state.Settings.BackgroundImage;
            if (string.IsNullOrEmpty(path)) return;

            _state.Settings.BackgroundImage = string.Empty;
            _state.Settings.Save();
            TryDeleteBackdrop(path);

            if (_backdropChanged != null) _backdropChanged();
            UpdateBackdropPreview();
            _state.Log("INFO", "fundo: removido");
        }

        private static void TryDeleteBackdrop(string path)
        {
            if (string.IsNullOrEmpty(path)) return;

            try
            {
                string full = Path.GetFullPath(path);
                string root = Path.GetFullPath(ClientSettings.AppDir) + Path.DirectorySeparatorChar;
                string name = Path.GetFileName(full);
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;
                if (!name.StartsWith("backdrop", StringComparison.OrdinalIgnoreCase)) return;
                if (File.Exists(full)) File.Delete(full);
            }
            catch (Exception)
            {
            }
        }

        private void SetDim(int level)
        {
            _state.Settings.BackgroundDim = level;
            _state.Settings.Save();

            if (_backdropChanged != null) _backdropChanged();
            UpdateBackdropPreview();
            UpdateDimButtons();
            _state.Log("INFO", "fundo: escurecimento em " + level + "%");
        }

        private void UpdateBackdropPreview()
        {
            if (_previewPhoto == null) return;

            string path = _state.Settings.BackgroundImage;
            bool empty = string.IsNullOrEmpty(path);

            // Dim and page switches call this too; only a new file needs the
            // expensive decode.
            if (empty)
            {
                if (_previewPath != null)
                {
                    _previewPlayer.Clear();
                    _previewPath = null;
                }
            }
            else if (!string.Equals(path, _previewPath, StringComparison.OrdinalIgnoreCase))
            {
                _previewPath = path;
                _previewPlayer.Play(path);
            }

            if (_previewBrush.ImageSource == null)
            {
                _previewShade.Background = Brushes.Transparent;
                _previewEmptyBox.Visibility = Visibility.Visible;
                _previewEmpty.Text = empty
                    ? "nenhum fundo escolhido"
                    : "não foi possível abrir o fundo";
                _previewEmptyHint.Text = empty
                    ? "escolha uma imagem ou GIF ao lado"
                    : "tente escolher outro arquivo";

                _imagePath.Text = empty ? "nenhum fundo escolhido" : path;
                _imagePath.Foreground = empty ? Palette.Muted : Palette.Bad;
                return;
            }

            _previewShade.Background = ShadeBrush();
            _previewEmptyBox.Visibility = Visibility.Collapsed;

            _imagePath.Text = path;
            _imagePath.Foreground = Palette.Muted;
        }

        private void UpdateDimButtons()
        {
            for (int i = 0; i < _dimButtons.Length; i++)
            {
                Button button = _dimButtons[i];
                if (button == null) continue;

                bool selected = DimLevels[i] == _state.Settings.BackgroundDim;
                Palette.SetButtonBase(button,
                    selected ? (Brush)Palette.Accent : Palette.ButtonSecondary,
                    selected ? (Brush)Palette.Accent : Palette.Line,
                    selected ? (Brush)Palette.PrimaryButtonText : Palette.Text,
                    selected ? (Brush)Palette.AccentHover : (Brush)Palette.ButtonSecondaryHover,
                    selected ? (Brush)Palette.AccentHover : Palette.Line,
                    selected ? (Brush)Palette.PrimaryButtonText : Palette.Text);
            }
        }

        private SolidColorBrush ShadeBrush()
        {
            int dim = _state.Settings.BackgroundDim;
            if (dim < 0) dim = 0;
            if (dim > 90) dim = 90;
            return new SolidColorBrush(Color.FromArgb((byte)(dim * 255 / 100), 5, 5, 6));
        }
    }
}
