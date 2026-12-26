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
using System.Windows.Media.Effects;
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
        private const string IconSparkle =
            "M10 2.5 L11.7 8.1 L17.3 9.8 L11.7 11.5 L10 17.1 L8.3 11.5 L2.7 9.8 L8.3 8.1 Z " +
            "M18.2 13 L19.2 16.1 L22.3 17.1 L19.2 18.1 L18.2 21.2 L17.2 18.1 L14.1 17.1 L17.2 16.1 Z " +
            "M18.5 2.2 L19.3 4.6 L21.7 5.4 L19.3 6.2 L18.5 8.6 L17.7 6.2 L15.3 5.4 L17.7 4.6 Z";
        private const string IconAurora =
            "M2 15 C5 8 9 8 12 13 C15 18 19 18 22 11 L22 14 C19 21 15 21 12 16 C9 11 5 11 2 18 Z " +
            "M2 8 C5 2 9 2 12 6 C15 10 19 10 22 4 L22 6 C19 12 15 12 12 8 C9 4 5 4 2 10 Z";
        private const string IconWindow = "M3 5 H21 V19 H3 Z M3 9 H21";
        private const string IconImage =
            "M3 4 H21 V20 H3 Z M5 18 L9.5 12 L13 16 L16 13 L19 18 Z M8 9.5 A2 2 0 1 1 8 9.4 Z";
        private const string IconLayoutWide = "M3 5 H21 V19 H3 Z M3 9 H21";
        private const string IconLayoutTall = "M3 5 H21 V19 H3 Z M8 5 V19";
        private const string IconCheck = "M2.5 6.5 L5.5 9.5 L11 3.5";
        private const string IconTrash =
            "M9 3 H15 V5 H21 V7 H3 V5 H9 Z M5 8 H19 L18 21 H6 Z " +
            "M8.5 10 H10.5 V18.5 H8.5 Z M11 10 H13 V18.5 H11 Z M13.5 10 H15.5 V18.5 H13.5 Z";

        private const string DefaultAccentHex = "#4A8CFF";
        private const string DefaultSecondaryHex = "#161A24";
        private const string DefaultSurfaceHex = "#05060A";

        private static readonly string[] AccentPresets =
        {
            "#4A8CFF", "#2F72E8", "#1FA7C9", "#2FA866", "#7C5CFF",
            "#D64C8F", "#E07A3F", "#D9534F", "#D9A62E"
        };

        // Base surfaces: the stock near-black plus deep jewel tones that keep
        // white text readable. Any other colour can be picked in the palette.
        private static readonly string[] SurfacePresets =
        {
            "#05060A", "#0F1B33", "#102A33", "#102A20",
            "#251536", "#33141F", "#2C1C12", "#1C2330"
        };

        private static readonly string[] SecondaryPresets =
        {
            "#161A24", "#202636", "#16202E", "#14231B", "#24161A", "#1D1727"
        };

        private static readonly string[] EffectPresets =
        {
            "#4A8CFF", "#B851F8", "#FF4D9D", "#FF7A45",
            "#FFC247", "#3FE0A0", "#2ED3E8", "#FF5C5C"
        };

        private static readonly int[] DimLevels = { 25, 45, 65, 85 };

        // Swatch chips sit on the dark panel; this ring keeps even the deepest
        // secondary colours readable, and the selected chip swaps to a thick
        // white ring with a check mark.
        private static readonly Brush SwatchRing = FrozenRing("#3A4660");

        private static Brush FrozenRing(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private readonly AppState _state;
        private readonly Action _backdropChanged;
        private readonly Action _glassChanged;
        private readonly Action _surfaceChanged;
        private readonly Action _layoutChanged;
        private readonly Action _effectsChanged;
        private readonly TextBox _accentInput;
        private readonly TextBox _secondaryInput;
        private readonly TextBox _surfaceInput;
        private readonly TextBlock _accentStatus;
        private readonly TextBlock _secondaryStatus;
        private readonly TextBlock _surfaceStatus;
        private readonly Border _accentStatusDot;
        private readonly Border _secondaryStatusDot;
        private readonly Border _surfaceStatusDot;
        private readonly Border _accentSwatch;
        private readonly Border _secondarySwatch;
        private readonly Border _surfaceSwatch;
        private readonly ToggleSwitch _glassToggle;
        private readonly TextBlock _glassStatus;
        private readonly List<Border> _accentChips = new List<Border>();
        private readonly List<Border> _secondaryChips = new List<Border>();
        private readonly List<Border> _surfaceChips = new List<Border>();
        private readonly Border _previewPhoto;
        private readonly Border _previewShade;
        private readonly Border _previewMock;
        private readonly Border _previewDimChip;
        private readonly TextBlock _previewDimChipText;
        private readonly ImageBrush _previewBrush;
        private readonly GifPlayer _previewPlayer;
        private string _previewPath;
        private readonly TextBlock _previewEmpty;
        private readonly TextBlock _previewEmptyHint;
        private readonly StackPanel _previewEmptyBox;
        private readonly TextBlock _imagePath;
        private readonly TextBlock _imageFolder;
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

        // Glass card: mock preview + intensity selector.
        private Button[] _glassLevelButtons = new Button[3];
        private Border _glassMockTint;
        private Grid _glassMockFrost;
        private Border _glassMockFrame;
        private TextBlock _glassHint;
        private Border _glassStatusDot;
        private FrameworkElement _glassMock;
        private Grid _glassLevelsHost;

        // Effects card.
        private readonly ToggleSwitch _fxAurora;
        private readonly ToggleSwitch _fxParticles;
        private readonly ToggleSwitch _fxCursor;
        private readonly TextBlock _fxSummary;
        private readonly Border _fxSummaryDot;
        private Border _fxContainer;
        private TextBlock _fxNote;
        private readonly TextBox _fxColorInput;
        private readonly TextBlock _fxColorStatus;
        private readonly Border _fxColorStatusDot;
        private readonly Border _fxColorSwatch;
        private readonly List<Border> _fxColorChips = new List<Border>();

        public CustomizationView(AppState state, Action backdropChanged, Action glassChanged,
            Action surfaceChanged, Action layoutChanged, Action effectsChanged)
        {
            _state = state;
            _backdropChanged = backdropChanged;
            _glassChanged = glassChanged;
            _surfaceChanged = surfaceChanged;
            _layoutChanged = layoutChanged;
            _effectsChanged = effectsChanged;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _accentInput = Palette.MakeField(DefaultAccentHex);
            _accentInput.FontFamily = Palette.Mono;
            _accentInput.FontSize = 12;
            _accentInput.Width = 92;
            _accentInput.Height = 36;
            _accentInput.Padding = new Thickness(10, 0, 10, 0);
            _accentInput.VerticalContentAlignment = VerticalAlignment.Center;

            _secondaryInput = Palette.MakeField(DefaultSecondaryHex);
            _secondaryInput.FontFamily = Palette.Mono;
            _secondaryInput.FontSize = 12;
            _secondaryInput.Width = 92;
            _secondaryInput.Height = 36;
            _secondaryInput.Padding = new Thickness(10, 0, 10, 0);
            _secondaryInput.VerticalContentAlignment = VerticalAlignment.Center;

            _surfaceInput = Palette.MakeField(DefaultSurfaceHex);
            _surfaceInput.FontFamily = Palette.Mono;
            _surfaceInput.FontSize = 12;
            _surfaceInput.Width = 92;
            _surfaceInput.Height = 36;
            _surfaceInput.Padding = new Thickness(10, 0, 10, 0);
            _surfaceInput.VerticalContentAlignment = VerticalAlignment.Center;
            _surfaceInput.ToolTip = Locale.L(
                "cor base do app; digite #RRGGBB e pressione Enter",
                "base app color; type #RRGGBB and press Enter",
                "color base de la app; escribe #RRGGBB y pulsa Enter");
            _surfaceInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    ApplySurfaceFromInput();
                    e.Handled = true;
                }
            };

            _accentStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.SemiBold);
            _secondaryStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.SemiBold);
            _surfaceStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.SemiBold);
            _accentStatusDot = Palette.Dot(Palette.Muted, 5);
            _accentStatusDot.Margin = new Thickness(0, 0, 5, 0);
            _secondaryStatusDot = Palette.Dot(Palette.Muted, 5);
            _secondaryStatusDot.Margin = new Thickness(0, 0, 5, 0);
            _surfaceStatusDot = Palette.Dot(Palette.Muted, 5);
            _surfaceStatusDot.Margin = new Thickness(0, 0, 5, 0);

            _accentSwatch = new Border();
            _accentSwatch.Width = 36;
            _accentSwatch.Height = 36;
            _accentSwatch.CornerRadius = new CornerRadius(10);
            _accentSwatch.Background = Palette.Accent;
            _accentSwatch.BorderBrush = SwatchRing;
            _accentSwatch.BorderThickness = new Thickness(1);
            _accentSwatch.Margin = new Thickness(0, 0, 12, 0);
            _accentSwatch.VerticalAlignment = VerticalAlignment.Top;

            _secondarySwatch = new Border();
            _secondarySwatch.Width = 36;
            _secondarySwatch.Height = 36;
            _secondarySwatch.CornerRadius = new CornerRadius(10);
            _secondarySwatch.Background = Palette.ButtonSecondary;
            _secondarySwatch.BorderBrush = SwatchRing;
            _secondarySwatch.BorderThickness = new Thickness(1);
            _secondarySwatch.Margin = new Thickness(0, 0, 12, 0);
            _secondarySwatch.VerticalAlignment = VerticalAlignment.Top;

            _surfaceSwatch = new Border();
            _surfaceSwatch.Width = 36;
            _surfaceSwatch.Height = 36;
            _surfaceSwatch.CornerRadius = new CornerRadius(10);
            _surfaceSwatch.Background = new SolidColorBrush(Palette.SurfaceColor);
            _surfaceSwatch.BorderBrush = SwatchRing;
            _surfaceSwatch.BorderThickness = new Thickness(1);
            _surfaceSwatch.Margin = new Thickness(0, 0, 12, 0);
            _surfaceSwatch.VerticalAlignment = VerticalAlignment.Top;

            _previewPhoto = new Border();
            _previewPhoto.CornerRadius = new CornerRadius(11);

            _previewBrush = new ImageBrush();
            _previewBrush.Stretch = Stretch.UniformToFill;
            _previewPhoto.Background = _previewBrush;
            _previewPlayer = new GifPlayer(delegate(BitmapSource source)
            {
                _previewBrush.ImageSource = source;
            });
            _previewPlayer.SetPaused(Palette.LoopsPaused);

            _previewShade = new Border();
            _previewShade.CornerRadius = new CornerRadius(11);
            _previewShade.Background = Brushes.Transparent;

            // Miniature card drawn over the preview so the user sees how the
            // translucent surfaces sit on top of the chosen background. It
            // follows Palette.Panel, so the glass intensity reflects here too.
            _previewMock = new Border();
            _previewMock.Background = Palette.Panel;
            _previewMock.BorderBrush = Palette.Line;
            _previewMock.BorderThickness = new Thickness(1);
            _previewMock.CornerRadius = new CornerRadius(9);
            _previewMock.Padding = new Thickness(10, 8, 10, 9);
            _previewMock.Width = 146;
            _previewMock.HorizontalAlignment = HorizontalAlignment.Left;
            _previewMock.VerticalAlignment = VerticalAlignment.Bottom;
            _previewMock.Margin = new Thickness(12, 0, 0, 12);
            _previewMock.IsHitTestVisible = false;
            _previewMock.Visibility = Visibility.Collapsed;

            StackPanel mockBody = new StackPanel();
            Grid mockHead = new Grid();
            mockHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mockHead.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            Border mockDot = Palette.Dot(Palette.Accent, 6);
            mockDot.VerticalAlignment = VerticalAlignment.Center;
            mockDot.Margin = new Thickness(0, 0, 6, 0);
            mockHead.Children.Add(mockDot);
            Border mockTitle = new Border();
            mockTitle.Height = 5;
            mockTitle.Width = 64;
            mockTitle.CornerRadius = new CornerRadius(2.5);
            mockTitle.Background = Palette.Text;
            mockTitle.Opacity = 0.62;
            mockTitle.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(mockTitle, 1);
            mockHead.Children.Add(mockTitle);
            mockBody.Children.Add(mockHead);
            Border mockLine = new Border();
            mockLine.Height = 4;
            mockLine.Width = 104;
            mockLine.CornerRadius = new CornerRadius(2);
            mockLine.Background = Palette.Text;
            mockLine.Opacity = 0.26;
            mockLine.HorizontalAlignment = HorizontalAlignment.Left;
            mockLine.Margin = new Thickness(0, 6, 0, 0);
            mockBody.Children.Add(mockLine);
            Border mockLine2 = new Border();
            mockLine2.Height = 4;
            mockLine2.Width = 72;
            mockLine2.CornerRadius = new CornerRadius(2);
            mockLine2.Background = Palette.Text;
            mockLine2.Opacity = 0.16;
            mockLine2.HorizontalAlignment = HorizontalAlignment.Left;
            mockLine2.Margin = new Thickness(0, 4, 0, 0);
            mockBody.Children.Add(mockLine2);
            _previewMock.Child = mockBody;

            _previewDimChipText = Palette.Label(string.Empty, 9.5, Palette.TextSoft,
                FontWeights.SemiBold);
            _previewDimChip = new Border();
            _previewDimChip.Background = Palette.Scrim;
            _previewDimChip.BorderBrush = Palette.Line;
            _previewDimChip.BorderThickness = new Thickness(1);
            _previewDimChip.CornerRadius = new CornerRadius(20);
            _previewDimChip.Padding = new Thickness(8, 2, 8, 3);
            _previewDimChip.HorizontalAlignment = HorizontalAlignment.Right;
            _previewDimChip.VerticalAlignment = VerticalAlignment.Top;
            _previewDimChip.Margin = new Thickness(0, 10, 10, 0);
            _previewDimChip.Child = _previewDimChipText;
            _previewDimChip.IsHitTestVisible = false;
            _previewDimChip.Visibility = Visibility.Collapsed;

            _previewEmpty = Palette.Label(Locale.L("nenhum fundo escolhido",
                "no background chosen", "ningún fondo elegido"), 11, Palette.Text,
                FontWeights.SemiBold);
            _previewEmpty.HorizontalAlignment = HorizontalAlignment.Center;
            _previewEmptyHint = Palette.Label(Locale.L("escolha uma imagem ou GIF ao lado",
                "choose an image or GIF on the right",
                "elige una imagen o GIF a la derecha"), 9.5,
                Palette.Muted, FontWeights.Normal);
            _previewEmptyHint.HorizontalAlignment = HorizontalAlignment.Center;
            _previewEmptyHint.Margin = new Thickness(0, 3, 0, 0);

            StackPanel empty = new StackPanel();
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.VerticalAlignment = VerticalAlignment.Center;

            Border emptyIcon = Palette.IconBox(IconImage, 34, 16, Palette.Panel, Palette.Muted, true);
            emptyIcon.BorderBrush = Palette.Line;
            emptyIcon.BorderThickness = new Thickness(1);
            emptyIcon.HorizontalAlignment = HorizontalAlignment.Center;
            emptyIcon.Margin = new Thickness(0, 0, 0, 9);
            empty.Children.Add(emptyIcon);
            empty.Children.Add(_previewEmpty);
            empty.Children.Add(_previewEmptyHint);
            _previewEmptyBox = empty;

            _imagePath = Palette.Label(string.Empty, 12, Palette.Text, FontWeights.SemiBold);
            _imagePath.TextTrimming = TextTrimming.CharacterEllipsis;
            _imagePath.Margin = new Thickness(0, 2, 0, 0);
            _imageFolder = Palette.MonoLabel(string.Empty, 9.5, Palette.Muted);
            _imageFolder.TextTrimming = TextTrimming.CharacterEllipsis;
            _imageFolder.Margin = new Thickness(0, 2, 0, 0);

            _glassToggle = new ToggleSwitch(_state.Settings.Glass);
            _glassToggle.ToolTip = Locale.L(
                "deixa o app aberto atrás do Strap visível através da janela",
                "lets the app open behind Strap stay visible through the window",
                "deja visible la app abierta detrás de Strap a través de la ventana");
            _glassToggle.Changed += delegate { ApplyGlass(); };
            _glassStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.Normal);
            _glassStatusDot = Palette.Dot(Palette.Muted, 5);
            _glassStatusDot.VerticalAlignment = VerticalAlignment.Center;
            _glassStatusDot.Margin = new Thickness(0, 0, 6, 0);

            _fxAurora = new ToggleSwitch(_state.Settings.Aurora);
            _fxAurora.Changed += delegate { ApplyEffects(); };
            _fxParticles = new ToggleSwitch(_state.Settings.Particles);
            _fxParticles.Changed += delegate { ApplyEffects(); };
            _fxCursor = new ToggleSwitch(_state.Settings.CursorGlow);
            _fxCursor.Changed += delegate { ApplyEffects(); };
            _fxSummary = Palette.Label(string.Empty, 10.5, Palette.Text, FontWeights.Normal);
            _fxSummary.VerticalAlignment = VerticalAlignment.Center;
            _fxSummaryDot = Palette.Dot(Palette.Good, 6);
            _fxSummaryDot.VerticalAlignment = VerticalAlignment.Center;
            _fxSummaryDot.Margin = new Thickness(0, 0, 7, 0);

            _fxColorInput = Palette.MakeField(string.Empty);
            _fxColorInput.FontFamily = Palette.Mono;
            _fxColorInput.FontSize = 12;
            _fxColorInput.Width = 92;
            _fxColorInput.Height = 34;
            _fxColorInput.Padding = new Thickness(9, 0, 9, 0);
            _fxColorInput.VerticalContentAlignment = VerticalAlignment.Center;
            _fxColorInput.ToolTip = Locale.L(
                "deixe vazio para seguir a cor de destaque", "leave empty to follow the accent color",
                "déjalo vacío para seguir el color de acento");
            _fxColorInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    ApplyEffectsColorFromInput();
                    e.Handled = true;
                }
            };
            _fxColorStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.SemiBold);
            _fxColorStatusDot = Palette.Dot(Palette.Muted, 5);
            _fxColorStatusDot.VerticalAlignment = VerticalAlignment.Center;
            _fxColorStatusDot.Margin = new Thickness(0, 0, 5, 0);
            _fxColorSwatch = new Border();
            _fxColorSwatch.Width = 32;
            _fxColorSwatch.Height = 32;
            _fxColorSwatch.CornerRadius = new CornerRadius(9);
            _fxColorSwatch.Background = Palette.EffectColor;
            _fxColorSwatch.BorderBrush = SwatchRing;
            _fxColorSwatch.BorderThickness = new Thickness(1);
            _fxColorSwatch.Margin = new Thickness(0, 0, 12, 0);
            _fxColorSwatch.VerticalAlignment = VerticalAlignment.Top;
            _fxColorSwatch.Cursor = Cursors.Hand;
            _fxColorSwatch.ToolTip = Locale.L("abre a paleta com todas as cores",
                "opens the palette with all colors", "abre la paleta con todos los colores");
            _fxColorSwatch.MouseLeftButtonUp += delegate { PickColor(false, true); };

            Children.Add(BuildHeader());

            StackPanel stack = new StackPanel();
            stack.Children.Add(ColorCard());
            stack.Children.Add(GlassCard());
            stack.Children.Add(LayoutCard());
            stack.Children.Add(BackdropCard());
            stack.Children.Add(EffectsCard());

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

        public void SetPreviewPaused(bool paused)
        {
            if (_previewPlayer != null) _previewPlayer.SetPaused(paused);
        }

        public void Refresh()
        {
            if (_accentInput == null) return;

            _accentInput.Text = _state.Settings.AccentColor ?? string.Empty;
            _secondaryInput.Text = _state.Settings.SecondaryColor ?? string.Empty;
            _surfaceInput.Text = _state.Settings.SurfaceColor ?? string.Empty;

            MarkSelected(_accentChips, _state.Settings.AccentColor, DefaultAccentHex);
            MarkSelected(_secondaryChips, _state.Settings.SecondaryColor, DefaultSecondaryHex);
            MarkSelected(_surfaceChips, _state.Settings.SurfaceColor, DefaultSurfaceHex);

            bool accentCustom = !string.IsNullOrEmpty(_state.Settings.AccentColor);
            bool secondaryCustom = !string.IsNullOrEmpty(_state.Settings.SecondaryColor);
            bool surfaceCustom = !string.IsNullOrEmpty(_state.Settings.SurfaceColor);
            SetStatus(_accentStatus, _accentStatusDot, accentCustom
                    ? Locale.L("personalizada", "custom", "personalizado")
                    : Locale.L("padrão", "default", "predeterminado"),
                accentCustom ? Palette.Good : Palette.Muted);
            SetStatus(_secondaryStatus, _secondaryStatusDot, secondaryCustom
                    ? Locale.L("personalizado", "custom", "personalizado")
                    : Locale.L("padrão", "default", "predeterminado"),
                secondaryCustom ? Palette.Good : Palette.Muted);
            SetStatus(_surfaceStatus, _surfaceStatusDot, surfaceCustom
                    ? Locale.L("personalizada", "custom", "personalizado")
                    : Locale.L("padrão", "default", "predeterminado"),
                surfaceCustom ? Palette.Good : Palette.Muted);

            UpdateBackdropPreview();
            UpdateDimButtons();
            UpdateGlass();
            UpdateLayoutButtons();
            UpdateEffects();
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            Border pill = Palette.Pill(Locale.L("personalização ao vivo",
                "live customization", "personalización en vivo"), Palette.Accent, true);
            return Palette.Hero(Locale.L("Customização", "Customization", "Personalización"),
                Locale.L("cores, efeito vidro, formato da janela, fundo e efeitos do BRstrap",
                    "colors, glass effect, window layout, background and BRstrap effects",
                    "colores, efecto vidrio, formato de la ventana, fondo y efectos de BRstrap"),
                IconPalette, pill, 3);
        }

        // ---------- colours ----------

        private UIElement ColorCard()
        {
            StackPanel body = new StackPanel();

            body.Children.Add(Palette.CardHead(IconPalette,
                Locale.L("CORES DO STRAP", "STRAP COLORS", "COLORES DEL STRAP"),
                Locale.L("muda na hora · salvo automaticamente",
                    "changes instantly · saved automatically",
                    "cambia al instante · se guarda automáticamente"), null));

            // The base colour replaces every dark shell surface (window, cards,
            // nested panels, top bar). It spans the full row so the three
            // colour zones read as one clear group.
            Border surface = ColorPanel(
                Locale.L("Cor base do app (troca o preto)", "App base color (replaces black)",
                    "Color base de la app (cambia el negro)"),
                Locale.L("fundo da janela, cards, painéis e barras; o texto se ajusta sozinho.",
                    "window background, cards, panels and bars; text adjusts itself.",
                    "fondo de la ventana, tarjetas, paneles y barras; el texto se ajusta solo."),
                _surfaceInput, _surfaceStatus, _surfaceStatusDot, _surfaceChips, _surfaceSwatch,
                SurfacePresets, false, false, true);
            surface.Margin = new Thickness(0, 12, 0, 8);
            body.Children.Add(surface);

            Grid panels = new Grid();
            panels.Margin = new Thickness(0, 0, 0, 0);
            // The vertical window has a narrower content column, so the two
            // colour panels stack there instead of squeezing their controls.
            bool stacked = string.Equals(_state.Settings.WindowLayout, "vertical",
                StringComparison.OrdinalIgnoreCase);
            panels.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            if (!stacked)
            {
                panels.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(1, GridUnitType.Star)
                });
            }
            else
            {
                panels.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                panels.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            Border accent = ColorPanel(Locale.L("Cor de destaque", "Accent color", "Color de acento"),
                Locale.L("botões principais, navegação ativa, toggles e detalhes.",
                    "primary buttons, active navigation, toggles and details.",
                    "botones principales, navegación activa, toggles y detalles."),
                _accentInput, _accentStatus, _accentStatusDot, _accentChips, _accentSwatch,
                AccentPresets, true, false);
            accent.Margin = stacked ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 7, 0);
            panels.Children.Add(accent);

            Border secondary = ColorPanel(Locale.L("Fundo dos botões", "Button background",
                    "Fondo de los botones"),
                Locale.L("botões secundários e ações neutras.",
                    "secondary buttons and neutral actions.",
                    "botones secundarios y acciones neutras."),
                _secondaryInput, _secondaryStatus, _secondaryStatusDot, _secondaryChips,
                _secondarySwatch, SecondaryPresets, false, false);
            secondary.Margin = stacked ? new Thickness(0) : new Thickness(7, 0, 0, 0);
            if (stacked) Grid.SetRow(secondary, 1);
            else Grid.SetColumn(secondary, 1);
            panels.Children.Add(secondary);

            body.Children.Add(panels);
            body.Children.Add(LivePreview());

            Border card = Palette.SurfaceCard(body, new Thickness(16, 13, 16, 15));
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 0, 4);
        }

        private Border ColorPanel(string title, string description, TextBox input,
            TextBlock status, Border statusDot, List<Border> chips, Border swatch,
            string[] presets, bool accent, bool effects = false, bool surface = false)
        {
            Border panel = new Border();
            panel.Background = Palette.PanelAlt;
            panel.BorderBrush = Palette.Line;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = new CornerRadius(10);
            panel.Padding = new Thickness(14, 13, 14, 12);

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
            words.VerticalAlignment = VerticalAlignment.Top;
            words.Margin = new Thickness(0, 1, 10, 0);
            words.Children.Add(Palette.Label(title, 12.5, Palette.Text, FontWeights.SemiBold));
            TextBlock desc = Palette.Label(description, 10.5, Palette.Muted, FontWeights.Normal);
            desc.Margin = new Thickness(0, 3, 0, 0);
            desc.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(desc);
            Grid.SetColumn(words, 1);
            head.Children.Add(words);

            Border badge = new Border();
            badge.Background = Palette.Panel;
            badge.BorderBrush = Palette.Line;
            badge.BorderThickness = new Thickness(1);
            badge.CornerRadius = new CornerRadius(20);
            badge.Padding = new Thickness(9, 3, 10, 3);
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

            WrapPanel swatches = new WrapPanel();
            swatches.Margin = new Thickness(0, 12, 0, 6);
            for (int i = 0; i < presets.Length; i++)
            {
                string hex = presets[i];
                Color swatchColor = (Color)ColorConverter.ConvertFromString(hex);

                Border chip = new Border();
                chip.Width = 28;
                chip.Height = 28;
                chip.CornerRadius = new CornerRadius(8);
                chip.Background = new SolidColorBrush(swatchColor);
                chip.BorderBrush = SwatchRing;
                chip.BorderThickness = new Thickness(1);
                chip.Margin = new Thickness(0, 0, 8, 0);
                chip.Cursor = Cursors.Hand;
                chip.ToolTip = hex;
                chip.Tag = hex;

                WPath check = new WPath();
                check.Data = Geometry.Parse(IconCheck);
                check.Stroke = ContrastBrush(swatchColor);
                check.StrokeThickness = 2.2;
                check.StrokeStartLineCap = PenLineCap.Round;
                check.StrokeEndLineCap = PenLineCap.Round;
                check.StrokeLineJoin = PenLineJoin.Round;
                check.Width = 13;
                check.Height = 13;
                check.Stretch = Stretch.Uniform;
                check.HorizontalAlignment = HorizontalAlignment.Center;
                check.VerticalAlignment = VerticalAlignment.Center;
                check.Visibility = Visibility.Collapsed;
                check.IsHitTestVisible = false;
                chip.Child = check;

                chip.MouseLeftButtonUp += delegate
                {
                    input.Text = hex;
                    if (effects) ApplyEffectsColor(hex);
                    else if (surface) ApplySurface(hex);
                    else if (accent) ApplyAccent(hex);
                    else ApplySecondary(hex);
                };
                Palette.AttachScaleHover(chip, 1.08);

                swatches.Children.Add(chip);
                chips.Add(chip);
            }
            section.Children.Add(swatches);

            WrapPanel controls = new WrapPanel();
            controls.Margin = new Thickness(0, 5, 0, 0);

            input.Margin = new Thickness(0, 0, 6, 0);
            controls.Children.Add(input);

            Button apply = SmallButton(Locale.L("Aplicar", "Apply", "Aplicar"), true);
            apply.Click += delegate
            {
                if (effects) ApplyEffectsColorFromInput();
                else if (surface) ApplySurfaceFromInput();
                else if (accent) ApplyAccentFromInput();
                else ApplySecondaryFromInput();
            };
            controls.Children.Add(apply);

            Button picker = SmallButton(Locale.L("Paleta", "Palette", "Paleta"), false);
            picker.ToolTip = Locale.L("abre a paleta com todas as cores",
                "opens the palette with all colors", "abre la paleta con todos los colores");
            System.Windows.Automation.AutomationProperties.SetName(picker,
                Locale.L("Escolher cor na paleta", "Choose color from palette",
                    "Elegir color de la paleta"));
            picker.Click += delegate { PickColor(accent, effects, surface); };
            controls.Children.Add(picker);

            Button reset = SmallButton(Locale.L("Padrão", "Default", "Estándar"), false);
            reset.Margin = new Thickness(0);
            reset.ToolTip = effects
                ? Locale.L("volta a seguir a cor de destaque", "follows the accent color again",
                    "vuelve a seguir el color de acento")
                : (surface
                    ? Locale.L("restaura o preto padrão do BRstrap", "restores the default BRstrap black",
                        "restaura el negro predeterminado de BRstrap")
                    : Locale.L("restaura a cor padrão do BRstrap",
                        "restores the default BRstrap color",
                        "restaura el color predeterminado de BRstrap"));
            reset.Click += delegate
            {
                if (effects) ResetEffectsColor();
                else if (surface) ResetSurfaceTheme();
                else if (accent) ResetAccentTheme();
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
            button.FontSize = 12;
            button.Height = 36;
            button.Padding = new Thickness(12, 0, 12, 0);
            button.Margin = new Thickness(0, 0, 6, 0);
            return button;
        }

        private static Button PreviewButton(string text, bool primary)
        {
            Button button = Palette.MakeButton(text, primary);
            button.FontSize = 12;
            button.Padding = new Thickness(14, 7, 14, 7);
            button.Margin = new Thickness(0);
            button.IsHitTestVisible = false;
            button.Focusable = false;
            button.Cursor = Cursors.Arrow;
            return button;
        }

        // Picks whichever tick colour has the higher WCAG contrast ratio on the
        // swatch, so ticks stay readable on bright accents and dark neutrals.
        private static Brush ContrastBrush(Color color)
        {
            double luminance = 0.2126 * LinearChannel(color.R) +
                               0.7152 * LinearChannel(color.G) +
                               0.0722 * LinearChannel(color.B);
            double onLight = 1.05 / (luminance + 0.05);
            double onDark = (luminance + 0.05) / 0.052;
            return onLight >= onDark ? Brushes.White : (Brush)Palette.OpaqueBack;
        }

        private static double LinearChannel(byte channel)
        {
            double c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private Border LivePreview()
        {
            Border preview = new Border();
            preview.Background = Palette.PanelAlt;
            preview.BorderBrush = Palette.Line;
            preview.BorderThickness = new Thickness(1);
            preview.CornerRadius = new CornerRadius(10);
            preview.Padding = new Thickness(14, 11, 14, 12);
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
            caption.Children.Add(Palette.Label(
                Locale.L("PRÉVIA AO VIVO", "LIVE PREVIEW", "VISTA PREVIA EN VIVO"),
                10, Palette.TextSoft, FontWeights.SemiBold));
            head.Children.Add(caption);

            TextBlock hint = Palette.Label(
                Locale.L("botões, navegação e toggle acompanham as cores",
                    "buttons, navigation and toggle follow the colors",
                    "botones, navegación y toggle siguen los colores"),
                10.5, Palette.Muted, FontWeights.Normal);
            hint.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(hint, 1);
            head.Children.Add(hint);
            body.Children.Add(head);

            WrapPanel row = new WrapPanel();
            row.Margin = new Thickness(0, 12, 0, 0);

            Border navActive = new Border();
            navActive.Background = Palette.AccentDim;
            navActive.BorderBrush = Palette.Accent;
            navActive.BorderThickness = new Thickness(1);
            navActive.CornerRadius = new CornerRadius(8);
            navActive.Padding = new Thickness(11, 6, 11, 6);
            navActive.Margin = new Thickness(0, 0, 10, 4);
            navActive.VerticalAlignment = VerticalAlignment.Center;

            StackPanel navLine = new StackPanel();
            navLine.Orientation = Orientation.Horizontal;
            navLine.VerticalAlignment = VerticalAlignment.Center;
            Border navDot = Palette.Dot(Palette.Accent, 5);
            navDot.Margin = new Thickness(0, 0, 6, 0);
            navLine.Children.Add(navDot);
            navLine.Children.Add(Palette.Label(Locale.L("Início", "Home", "Inicio"), 11,
                Palette.NavActiveText, FontWeights.SemiBold));
            navActive.Child = navLine;
            row.Children.Add(navActive);

            Button primary = PreviewButton(
                Locale.L("Botão principal", "Primary button", "Botón principal"), true);
            primary.Margin = new Thickness(0, 0, 8, 4);
            row.Children.Add(primary);

            Button secondary = PreviewButton(
                Locale.L("Botão secundário", "Secondary button", "Botón secundario"), false);
            secondary.Margin = new Thickness(0, 0, 12, 4);
            row.Children.Add(secondary);

            StackPanel toggleSample = new StackPanel();
            toggleSample.Orientation = Orientation.Horizontal;
            toggleSample.VerticalAlignment = VerticalAlignment.Center;
            toggleSample.Margin = new Thickness(0, 0, 0, 4);
            toggleSample.IsHitTestVisible = false;

            // Mirrors the real ToggleSwitch (44x24 track, 16 white thumb).
            Border track = new Border();
            track.Width = 44;
            track.Height = 24;
            track.CornerRadius = new CornerRadius(12);
            track.Background = Palette.Accent;
            track.BorderBrush = Palette.Accent;
            track.BorderThickness = new Thickness(1);

            Border thumb = new Border();
            thumb.Width = 16;
            thumb.Height = 16;
            thumb.CornerRadius = new CornerRadius(8);
            thumb.Background = Palette.PrimaryButtonText;
            thumb.HorizontalAlignment = HorizontalAlignment.Right;
            thumb.VerticalAlignment = VerticalAlignment.Center;
            thumb.Margin = new Thickness(0, 0, 3, 0);
            track.Child = thumb;
            toggleSample.Children.Add(track);

            TextBlock toggleLabel = Palette.Label(
                Locale.L("toggle ligado", "toggle on", "toggle activado"),
                10.5, Palette.Muted, FontWeights.Normal);
            toggleLabel.Margin = new Thickness(8, 0, 0, 0);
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
                Locale.L("transforma a janela em vidro fosco: o app aberto atrás aparece desfocado através do Strap.",
                    "turns the window into frosted glass: the app open behind shows blurred through Strap.",
                    "convierte la ventana en vidrio esmerilado: la app abierta detrás se ve borrosa a través de Strap."),
                10.5, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(Palette.CardHead(IconGlass,
                Locale.L("EFEITO VIDRO", "GLASS EFFECT", "EFECTO VIDRIO"), desc, null));

            // Live mock-up: an "app behind" window and the Strap shell floating
            // over it. When the effect is on, the Strap layer turns translucent
            // and shows a genuinely blurred copy of the app behind it.
            body.Children.Add(GlassMock());
            body.Children.Add(BuildGlassStrip());

            // Intensity picker.
            TextBlock levelLabel = Palette.Label(
                Locale.L("INTENSIDADE DO VIDRO", "GLASS STRENGTH", "INTENSIDAD DEL VIDRIO"),
                10, Palette.Muted, FontWeights.SemiBold);
            levelLabel.Margin = new Thickness(0, 12, 0, 7);
            body.Children.Add(levelLabel);

            string[] levelNames = new string[]
            {
                Locale.L("Suave", "Soft", "Suave"),
                Locale.L("Equilibrada", "Balanced", "Equilibrada"),
                Locale.L("Intensa", "Intense", "Intensa")
            };
            Grid levels = new Grid();
            _glassLevelsHost = levels;
            for (int i = 0; i < levelNames.Length; i++)
            {
                levels.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(1, GridUnitType.Star)
                });
                int level = i;
                Button button = Palette.MakeButton(levelNames[i], false);
                button.FontSize = 12;
                button.Height = 36;
                button.Padding = new Thickness(8, 0, 8, 0);
                button.Margin = new Thickness(i == 0 ? 0 : 4, 0,
                    i == levelNames.Length - 1 ? 0 : 4, 0);
                button.ToolTip = level == 0
                    ? Locale.L("mais opaca, deixa o app atrás só como silhueta",
                        "more opaque, the app behind is just a silhouette",
                        "más opaca, la app de atrás es solo una silueta")
                    : (level == 1
                        ? Locale.L("opacidade equilibrada com desfoque",
                            "balanced opacity with blur",
                            "opacidad equilibrada con desenfoque")
                        : Locale.L("bem mais transparente, mostra o app atrás com força",
                            "much more transparent, shows the app behind strongly",
                            "mucho más transparente, muestra la app de atrás con fuerza"));
                button.Click += delegate { ApplyGlassIntensity(level); };
                Grid.SetColumn(button, i);
                levels.Children.Add(button);
                _glassLevelButtons[i] = button;
            }
            body.Children.Add(levels);

            _glassHint = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _glassHint.Margin = new Thickness(0, 8, 0, 0);
            _glassHint.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(_glassHint);

            TextBlock note = Palette.Label(
                Locale.L("com o efeito ligado, o app que estiver atrás do Strap aparece ao vivo através da janela; se houver um fundo personalizado, ele fica na frente e os cards continuam translúcidos por cima.",
                    "with the effect on, the app behind Strap shows live through the window; when a custom background is set, it sits in front and the cards stay translucent over it.",
                    "con el efecto activado, la app que esté detrás de Strap aparece en vivo a través de la ventana; si hay un fondo personalizado, queda delante y las tarjetas siguen translúcidas encima."),
                10.5, Palette.Muted, FontWeights.Normal);
            note.Margin = new Thickness(0, 10, 0, 0);
            note.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(note);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 1, 4);
        }

        private Border BuildGlassStrip()
        {
            Border strip = new Border();
            strip.Background = Palette.PanelAlt;
            strip.BorderBrush = Palette.Line;
            strip.BorderThickness = new Thickness(1);
            strip.CornerRadius = new CornerRadius(10);
            strip.Padding = new Thickness(14, 10, 12, 10);
            strip.Margin = new Thickness(0, 12, 0, 0);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(Palette.Label(
                Locale.L("janela translúcida", "translucent window", "ventana translúcida"),
                12.5, Palette.Text, FontWeights.SemiBold));
            TextBlock state = Palette.Label(
                Locale.L("mostra o que está atrás da janela",
                    "shows what is behind the window",
                    "muestra lo que está detrás de la ventana"), 10.5,
                Palette.Muted, FontWeights.Normal);
            state.Margin = new Thickness(0, 3, 0, 0);
            words.Children.Add(state);
            row.Children.Add(words);

            StackPanel control = new StackPanel();
            control.Orientation = Orientation.Horizontal;
            control.VerticalAlignment = VerticalAlignment.Center;
            _glassStatusDot.Margin = new Thickness(0, 0, 6, 0);
            _glassStatusDot.VerticalAlignment = VerticalAlignment.Center;
            _glassStatus.Margin = new Thickness(0, 0, 10, 0);
            _glassStatus.VerticalAlignment = VerticalAlignment.Center;
            control.Children.Add(_glassStatusDot);
            control.Children.Add(_glassStatus);
            control.Children.Add(_glassToggle);
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            strip.Child = row;
            return strip;
        }

        // Miniature scene for the glass card: a wallpaper, an "app behind"
        // window and the Strap shell floating on top. The shell has a blurred
        // copy of the app behind it, clipped to its rounded frame, so turning
        // the effect on visibly reveals the app through the tint.
        private UIElement GlassMock()
        {
            const double sceneW = 360;
            const double sceneH = 100;
            const double strapLeft = 148;
            const double strapTop = 8;
            const double strapW = 198;
            const double strapH = 88;

            Border host = new Border();
            host.CornerRadius = new CornerRadius(12);
            host.BorderBrush = Palette.Line;
            host.BorderThickness = new Thickness(1);
            host.Height = 138;
            host.Margin = new Thickness(0, 12, 0, 0);
            host.Background = MockWallpaper();
            _glassMock = host;

            Grid scene = new Grid();
            scene.Width = sceneW;
            scene.Height = sceneH;
            scene.LayoutTransform = new ScaleTransform(1.25, 1.25);
            scene.HorizontalAlignment = HorizontalAlignment.Center;
            scene.VerticalAlignment = VerticalAlignment.Center;
            host.Child = scene;

            System.Windows.Shapes.Ellipse blueGlow = new System.Windows.Shapes.Ellipse();
            blueGlow.Width = 190;
            blueGlow.Height = 150;
            blueGlow.Fill = Palette.SoftGlow(Color.FromRgb(74, 140, 255), 0.42);
            blueGlow.HorizontalAlignment = HorizontalAlignment.Left;
            blueGlow.VerticalAlignment = VerticalAlignment.Top;
            blueGlow.Margin = new Thickness(-50, -50, 0, 0);
            blueGlow.IsHitTestVisible = false;
            scene.Children.Add(blueGlow);

            System.Windows.Shapes.Ellipse violetGlow = new System.Windows.Shapes.Ellipse();
            violetGlow.Width = 200;
            violetGlow.Height = 150;
            violetGlow.Fill = Palette.SoftGlow(Color.FromRgb(184, 81, 248), 0.36);
            violetGlow.HorizontalAlignment = HorizontalAlignment.Right;
            violetGlow.VerticalAlignment = VerticalAlignment.Bottom;
            violetGlow.Margin = new Thickness(0, 0, -40, -50);
            violetGlow.IsHitTestVisible = false;
            scene.Children.Add(violetGlow);

            Canvas stage = new Canvas();
            stage.Width = sceneW;
            stage.Height = sceneH;
            scene.Children.Add(stage);

            // The app that is behind the Strap window.
            Border appBehind = MockAppWindow();
            Canvas.SetLeft(appBehind, 10);
            Canvas.SetTop(appBehind, 12);
            stage.Children.Add(appBehind);

            // The Strap window floating over it.
            Grid strap = new Grid();
            strap.Width = strapW;
            strap.Height = strapH;
            Canvas.SetLeft(strap, strapLeft);
            Canvas.SetTop(strap, strapTop);
            stage.Children.Add(strap);

            // Frost layer: blurred copy of everything behind, clipped to the
            // rounded window shape. Hidden while glass is off.
            Grid frost = new Grid();
            frost.Background = MockWallpaper();
            frost.Clip = new RectangleGeometry(new Rect(0, 0, strapW, strapH), 9, 9);
            frost.SizeChanged += delegate(object sender, SizeChangedEventArgs e)
            {
                frost.Clip = new RectangleGeometry(
                    new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), 9, 9);
            };
            Canvas copy = new Canvas();
            copy.Width = sceneW;
            copy.Height = sceneH;
            copy.RenderTransform = new TranslateTransform(-strapLeft, -strapTop);
            Border appCopy = MockAppWindow();
            Canvas.SetLeft(appCopy, 10);
            Canvas.SetTop(appCopy, 12);
            copy.Children.Add(appCopy);
            copy.Effect = new BlurEffect
            {
                Radius = 11,
                KernelType = KernelType.Gaussian,
                RenderingBias = RenderingBias.Performance
            };
            frost.Children.Add(copy);
            _glassMockFrost = frost;
            strap.Children.Add(frost);

            // Tint layer: surface-coloured and opaque when off, translucent when on.
            Border tint = new Border();
            tint.CornerRadius = new CornerRadius(9);
            tint.Background = new SolidColorBrush(Palette.SurfaceColor);
            _glassMockTint = tint;
            strap.Children.Add(tint);

            // Miniature Strap chrome drawn over the tint.
            Grid chrome = new Grid();

            StackPanel bar = new StackPanel();
            bar.Orientation = Orientation.Horizontal;
            bar.Margin = new Thickness(10, 9, 10, 0);
            bar.VerticalAlignment = VerticalAlignment.Top;
            System.Windows.Shapes.Ellipse brandDot = new System.Windows.Shapes.Ellipse();
            brandDot.Width = 7;
            brandDot.Height = 7;
            brandDot.Fill = Palette.Accent;
            bar.Children.Add(brandDot);
            Border titleStub = MockBar(34, 4, 0x77);
            titleStub.Margin = new Thickness(6, 0, 0, 0);
            bar.Children.Add(titleStub);
            double[] navWidths = new double[] { 22, 26, 18 };
            for (int i = 0; i < navWidths.Length; i++)
            {
                Border stub = MockBar(navWidths[i], 4, i == 0 ? (byte)0x88 : (byte)0x45);
                stub.Margin = new Thickness(i == 0 ? 18 : 5, 0, 0, 0);
                bar.Children.Add(stub);
            }
            chrome.Children.Add(bar);

            Grid cards = new Grid();
            cards.Margin = new Thickness(10, 26, 10, 10);
            cards.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });

            Border leftCard = new Border();
            leftCard.Background = MockWhite(0x24);
            leftCard.BorderBrush = MockWhite(0x3A);
            leftCard.BorderThickness = new Thickness(1);
            leftCard.CornerRadius = new CornerRadius(6);
            StackPanel leftWords = new StackPanel();
            leftWords.Margin = new Thickness(7, 6, 7, 6);
            Border line1 = MockBar(54, 4, 0xAA);
            line1.HorizontalAlignment = HorizontalAlignment.Left;
            leftWords.Children.Add(line1);
            Border line2 = MockBar(36, 3, 0x66);
            line2.HorizontalAlignment = HorizontalAlignment.Left;
            line2.Margin = new Thickness(0, 4, 0, 0);
            leftWords.Children.Add(line2);
            Border cta = new Border();
            cta.Width = 34;
            cta.Height = 10;
            cta.CornerRadius = new CornerRadius(4);
            cta.Background = Palette.Accent;
            cta.HorizontalAlignment = HorizontalAlignment.Left;
            cta.Margin = new Thickness(0, 6, 0, 0);
            leftWords.Children.Add(cta);
            leftCard.Child = leftWords;
            cards.Children.Add(leftCard);

            Border rightCard = new Border();
            rightCard.Background = MockWhite(0x1E);
            rightCard.BorderBrush = MockWhite(0x30);
            rightCard.BorderThickness = new Thickness(1);
            rightCard.CornerRadius = new CornerRadius(6);
            Grid.SetColumn(rightCard, 2);
            StackPanel rightWords = new StackPanel();
            rightWords.Margin = new Thickness(7, 7, 7, 6);
            System.Windows.Shapes.Ellipse avatar = new System.Windows.Shapes.Ellipse();
            avatar.Width = 16;
            avatar.Height = 16;
            avatar.Fill = MockWhite(0x55);
            avatar.HorizontalAlignment = HorizontalAlignment.Left;
            rightWords.Children.Add(avatar);
            Border rline1 = MockBar(34, 3, 0x77);
            rline1.HorizontalAlignment = HorizontalAlignment.Left;
            rline1.Margin = new Thickness(0, 6, 0, 0);
            rightWords.Children.Add(rline1);
            Border rline2 = MockBar(22, 3, 0x45);
            rline2.HorizontalAlignment = HorizontalAlignment.Left;
            rline2.Margin = new Thickness(0, 4, 0, 0);
            rightWords.Children.Add(rline2);
            rightCard.Child = rightWords;
            cards.Children.Add(rightCard);
            chrome.Children.Add(cards);
            strap.Children.Add(chrome);

            // Frame + glass highlight drawn above the chrome.
            Border frame = new Border();
            frame.CornerRadius = new CornerRadius(9);
            frame.BorderThickness = new Thickness(1);
            frame.BorderBrush = Palette.Line;
            frame.IsHitTestVisible = false;
            _glassMockFrame = frame;
            strap.Children.Add(frame);

            return host;
        }

        private static Brush MockWallpaper()
        {
            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new Point(0, 0);
            brush.EndPoint = new Point(1, 1);
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(22, 32, 62), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(55, 40, 96), 0.55));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(17, 23, 46), 1));
            brush.Freeze();
            return brush;
        }

        private static Brush MockWhite(byte alpha)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255));
            brush.Freeze();
            return brush;
        }

        private static Border MockBar(double width, double height, byte alpha)
        {
            Border bar = new Border();
            bar.Width = width;
            bar.Height = height;
            bar.CornerRadius = new CornerRadius(height / 2);
            bar.Background = MockWhite(alpha);
            bar.VerticalAlignment = VerticalAlignment.Center;
            return bar;
        }

        // Fake "other app" window that sits behind the Strap mock window.
        // Its vivid photo block is what the blurred frost layer picks up.
        private static Border MockAppWindow()
        {
            Border window = new Border();
            window.Width = 282;
            window.Height = 78;
            window.CornerRadius = new CornerRadius(8);
            window.Background = new SolidColorBrush(Color.FromRgb(17, 23, 40));
            window.BorderBrush = MockWhite(0x26);
            window.BorderThickness = new Thickness(1);

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
            layout.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(1, GridUnitType.Star)
            });

            Border bar = new Border();
            bar.Background = new SolidColorBrush(Color.FromRgb(27, 35, 58));
            bar.CornerRadius = new CornerRadius(7, 7, 0, 0);
            StackPanel dots = new StackPanel();
            dots.Orientation = Orientation.Horizontal;
            dots.Margin = new Thickness(8, 0, 0, 0);
            dots.VerticalAlignment = VerticalAlignment.Center;
            Color[] dotColors = new Color[]
            {
                Color.FromRgb(240, 106, 106),
                Color.FromRgb(244, 201, 93),
                Color.FromRgb(107, 214, 143)
            };
            for (int i = 0; i < dotColors.Length; i++)
            {
                System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse();
                dot.Width = 4;
                dot.Height = 4;
                dot.Fill = new SolidColorBrush(dotColors[i]);
                dot.Margin = new Thickness(0, 0, 4, 0);
                dots.Children.Add(dot);
            }
            Border title = MockBar(46, 4, 0x3D);
            title.Margin = new Thickness(6, 0, 0, 0);
            dots.Children.Add(title);
            bar.Child = dots;
            layout.Children.Add(bar);

            Grid content = new Grid();
            content.Margin = new Thickness(8, 5, 8, 6);
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            content.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            Grid.SetRow(content, 1);
            layout.Children.Add(content);

            Border side = new Border();
            side.Background = MockWhite(0x12);
            side.CornerRadius = new CornerRadius(4);
            StackPanel sideWords = new StackPanel();
            sideWords.Margin = new Thickness(6, 6, 6, 6);
            Border s1 = MockBar(24, 3, 0x66);
            s1.HorizontalAlignment = HorizontalAlignment.Left;
            sideWords.Children.Add(s1);
            Border s2 = MockBar(16, 3, 0x40);
            s2.HorizontalAlignment = HorizontalAlignment.Left;
            s2.Margin = new Thickness(0, 5, 0, 0);
            sideWords.Children.Add(s2);
            Border s3 = MockBar(20, 3, 0x40);
            s3.HorizontalAlignment = HorizontalAlignment.Left;
            s3.Margin = new Thickness(0, 5, 0, 0);
            sideWords.Children.Add(s3);
            side.Child = sideWords;
            content.Children.Add(side);

            StackPanel main = new StackPanel();
            Grid.SetColumn(main, 2);
            Border photo = new Border();
            photo.Height = 30;
            photo.CornerRadius = new CornerRadius(4);
            LinearGradientBrush vivid = new LinearGradientBrush();
            vivid.StartPoint = new Point(0, 0);
            vivid.EndPoint = new Point(1, 1);
            vivid.GradientStops.Add(new GradientStop(Color.FromRgb(47, 125, 255), 0));
            vivid.GradientStops.Add(new GradientStop(Color.FromRgb(139, 92, 246), 0.55));
            vivid.GradientStops.Add(new GradientStop(Color.FromRgb(255, 122, 89), 1));
            vivid.Freeze();
            photo.Background = vivid;
            main.Children.Add(photo);
            Border m1 = MockBar(120, 4, 0x66);
            m1.HorizontalAlignment = HorizontalAlignment.Left;
            m1.Margin = new Thickness(0, 5, 0, 0);
            main.Children.Add(m1);
            Border m2 = MockBar(78, 4, 0x38);
            m2.HorizontalAlignment = HorizontalAlignment.Left;
            m2.Margin = new Thickness(0, 4, 0, 0);
            main.Children.Add(m2);
            content.Children.Add(main);

            window.Child = layout;
            return window;
        }

        private void PaintGlassMock(bool on, int level, bool optimize)
        {
            if (_glassMockTint == null || _glassMockFrost == null || _glassMockFrame == null) return;

            bool active = on && !optimize;
            if (_glassMock != null) _glassMock.Opacity = optimize ? 0.58 : (on ? 1.0 : 0.9);
            _glassMockFrost.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            _glassMockFrost.Opacity = active ? 1 : 0;
            _glassMockTint.Background = active
                ? (Brush)new SolidColorBrush(GlassTintColor(level))
                : new SolidColorBrush(Palette.SurfaceColor);
            _glassMockFrame.BorderBrush = active ? Palette.Accent : Palette.Line;
            _glassMockFrame.Background = active ? GlassHighlight() : Brushes.Transparent;
        }

        // Mirrors the shell alphas used by Palette.ApplyGlass over the current surface.
        private static Color GlassTintColor(int level)
        {
            byte alpha = level <= 0 ? (byte)0xB8 : (level >= 2 ? (byte)0x52 : (byte)0x80);
            Color baseColor = Palette.SurfaceColor;
            return Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B);
        }

        private static Brush GlassHighlight()
        {
            LinearGradientBrush shine = new LinearGradientBrush();
            shine.StartPoint = new Point(0, 0);
            shine.EndPoint = new Point(0.62, 0.78);
            shine.GradientStops.Add(new GradientStop(Color.FromArgb(52, 255, 255, 255), 0));
            shine.GradientStops.Add(new GradientStop(Color.FromArgb(14, 255, 255, 255), 0.42));
            shine.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.62));
            shine.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            shine.Freeze();
            return shine;
        }

        private void ApplyGlass()
        {
            _state.Settings.Glass = _glassToggle.IsOn;
            _state.Settings.Save();

            if (_glassChanged != null) _glassChanged();
            UpdateGlass();
            _state.Log("OK", _glassToggle.IsOn
                ? Locale.L("vidro: fundo do app ligado", "glass: app background on",
                    "vidrio: fondo de la app activado")
                : Locale.L("vidro: desligado", "glass: off", "vidrio: desactivado"));
        }

        private void ApplyGlassIntensity(int level)
        {
            if (level < 0) level = 0;
            if (level > 2) level = 2;
            if (_state.Settings.GlassIntensity == level)
            {
                UpdateGlass();
                return;
            }

            _state.Settings.GlassIntensity = level;
            _state.Settings.Save();
            if (_glassChanged != null) _glassChanged();
            UpdateGlass();
            _state.Log("INFO", Locale.L("vidro: intensidade ", "glass: strength ", "vidrio: intensidad ") +
                level);
        }

        private void UpdateGlass()
        {
            if (_glassStatus == null) return;

            bool on = _state.Settings.Glass;
            bool optimize = _state != null && _state.Settings != null && _state.Settings.Optimize;
            int level = _state.Settings.GlassIntensity;
            if (level < 0) level = 0;
            if (level > 2) level = 2;

            _glassToggle.IsOn = on;
            _glassStatus.Text = on && optimize
                ? Locale.L("pausado", "paused", "pausado")
                : (on
                    ? Locale.L("ligado", "on", "activado")
                    : Locale.L("desligado", "off", "desactivado"));
            Brush statusColour = on && optimize ? Palette.Amber : (on ? Palette.Good : Palette.Muted);
            _glassStatus.Foreground = statusColour;
            if (_glassStatusDot != null) _glassStatusDot.Background = statusColour;

            for (int i = 0; i < _glassLevelButtons.Length; i++)
            {
                Button button = _glassLevelButtons[i];
                if (button == null) continue;
                bool selected = i == level;
                Palette.SetButtonBase(button,
                    selected ? (Brush)Palette.AccentDim : Palette.PanelAlt,
                    selected ? (Brush)Palette.Accent : Palette.Line,
                    selected ? (Brush)Palette.NavActiveText : (on ? Palette.Text : Palette.Muted),
                    selected ? (Brush)Palette.AccentDim : (Brush)Palette.PanelAlt,
                    selected ? (Brush)Palette.AccentHover : Palette.Line,
                    selected ? (Brush)Palette.NavActiveText : (Brush)Palette.Text);
            }

            if (_glassHint != null)
            {
                if (optimize)
                {
                    _glassHint.Text = Locale.L(
                        "o Modo Desempenho deixa o vidro pausado enquanto estiver ativo; a janela volta ao fundo sólido.",
                        "Performance Mode keeps glass paused while it is on; the window stays solid.",
                        "el Modo Rendimiento mantiene el vidrio en pausa mientras está activo; la ventana vuelve al fondo sólido.");
                    _glassHint.Foreground = Palette.Amber;
                }
                else if (!on)
                {
                    _glassHint.Text = Locale.L(
                        "ligue o efeito vidro para aplicar; a intensidade escolhida fica guardada para depois.",
                        "turn on the glass effect to apply it; your chosen strength is kept for later.",
                        "activa el efecto vidrio para aplicarlo; la intensidad elegida queda guardada.");
                    _glassHint.Foreground = Palette.Muted;
                }
                else
                {
                    _glassHint.Text = level == 0
                        ? Locale.L("Suave: mais opaca e discreta; o app atrás aparece só como silhueta desfocada.",
                            "Soft: more opaque and discreet; the app behind shows only as a blurred silhouette.",
                            "Suave: más opaca y discreta; la app de atrás se ve solo como una silueta borrosa.")
                        : (level == 1
                            ? Locale.L("Equilibrada: o app atrás aparece desfocado sem perder a leitura dos cards.",
                                "Balanced: the app behind shows blurred without hurting card readability.",
                                "Equilibrada: la app de atrás se ve borrosa sin perder la lectura de las tarjetas.")
                            : Locale.L("Intensa: bem mais transparente; o app atrás aparece com força total.",
                                "Intense: much more transparent; the app behind shows through strongly.",
                                "Intensa: mucho más transparente; la app de atrás se deja ver con fuerza."));
                    _glassHint.Foreground = Palette.Muted;
                }
            }

            if (_glassLevelsHost != null) _glassLevelsHost.Opacity = on ? 1.0 : 0.72;
            PaintGlassMock(on, level, optimize);
        }

        // ---------- window layout ----------

        private Grid LayoutCard()
        {
            StackPanel body = new StackPanel();

            TextBlock desc = Palette.Label(
                Locale.L("escolha a janela larga, com a navegação no topo, ou a alta, com a navegação na lateral.",
                    "choose the wide window, with navigation at the top, or the tall one, with navigation on the side.",
                    "elige la ventana ancha, con la navegación arriba, o la alta, con la navegación lateral."),
                10.5, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(Palette.CardHead(IconWindow,
                Locale.L("FORMATO DA JANELA", "WINDOW LAYOUT", "FORMATO DE LA VENTANA"),
                desc, null, true));

            _layoutWide = LayoutOptionButton(
                Locale.L("Horizontal", "Horizontal", "Horizontal"),
                Locale.L("navegação no topo", "navigation at the top", "navegación arriba"),
                IconLayoutWide, out _layoutWideIcon, out _layoutWideTitle, out _layoutWideNote);
            _layoutWide.ToolTip = Locale.L("janela larga, com a navegação no topo",
                "wide window, with navigation at the top",
                "ventana ancha, con la navegación arriba");
            _layoutWide.Click += delegate { SetLayout("horizontal"); };

            _layoutTall = LayoutOptionButton(
                Locale.L("Vertical", "Vertical", "Vertical"),
                Locale.L("navegação na lateral", "navigation on the side", "navegación lateral"),
                IconLayoutTall, out _layoutTallIcon, out _layoutTallTitle, out _layoutTallNote);
            _layoutTall.Margin = new Thickness(8, 0, 0, 0);
            _layoutTall.ToolTip = Locale.L("janela alta, com a navegação na lateral",
                "tall window, with navigation on the side",
                "ventana alta, con la navegación lateral");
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
                Locale.L("a troca é imediata; a janela volta ao tamanho padrão do formato escolhido.",
                    "the switch is immediate; the window returns to the default size for the chosen format.",
                    "el cambio es inmediato; la ventana vuelve al tamaño predeterminado del formato elegido."),
                10.5, Palette.Muted, FontWeights.Normal);
            note.Margin = new Thickness(0, 10, 0, 0);
            note.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(note);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 2, 4);
        }

        private static Button LayoutOptionButton(string title, string caption, string iconData,
            out WPath icon, out TextBlock titleBlock, out TextBlock noteBlock)
        {
            Button button = Palette.MakeButton(string.Empty, false);
            button.FontSize = 12;
            button.Padding = new Thickness(12, 10, 12, 10);
            button.Margin = new Thickness(0);
            button.MinHeight = 54;

            icon = StrokeIcon(iconData, 18, Palette.Muted, 1.5);
            icon.Margin = new Thickness(0, 0, 11, 0);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            titleBlock = Palette.Label(title, 12, Palette.Text, FontWeights.SemiBold);
            noteBlock = Palette.Label(caption, 10.5, Palette.Muted, FontWeights.Normal);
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

            _state.Log("INFO", Locale.L("janela: ", "window: ", "ventana: ") +
                (layout == "vertical" ? "vertical" : "horizontal"));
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

        private void PickColor(bool accent, bool effects = false, bool surface = false)
        {
            Color current;
            string text = surface ? _surfaceInput.Text
                : (effects ? _fxColorInput.Text : (accent ? _accentInput.Text : _secondaryInput.Text));
            if (!Palette.TryParseColor(text, out current))
                current = surface ? Palette.SurfaceColor
                    : (effects ? Palette.EffectsColor
                        : (accent ? Palette.Accent.Color : Palette.ButtonSecondary.Color));

            ColorPickerDialog dialog = new ColorPickerDialog(current);
            Window owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            if (dialog.ShowDialog() != true) return;

            string hex = Palette.ColorHex(dialog.SelectedColor);
            if (surface)
            {
                _surfaceInput.Text = hex;
                ApplySurface(hex);
            }
            else if (effects)
            {
                _fxColorInput.Text = hex;
                ApplyEffectsColor(hex);
            }
            else if (accent)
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
                SetStatus(_accentStatus, _accentStatusDot,
                    Locale.L("usa #RRGGBB", "use #RRGGBB", "usa #RRGGBB"), Palette.Bad);
                _state.Log("WARN", Locale.L("customização: cor de destaque inválida",
                    "customization: invalid accent color",
                    "personalización: color de acento inválido"));
                return;
            }

            ApplyAccent(Palette.ColorHex(color));
        }

        private void ApplySecondaryFromInput()
        {
            Color color;
            if (!Palette.TryParseColor(_secondaryInput.Text, out color))
            {
                SetStatus(_secondaryStatus, _secondaryStatusDot,
                    Locale.L("usa #RRGGBB", "use #RRGGBB", "usa #RRGGBB"), Palette.Bad);
                _state.Log("WARN", Locale.L("customização: cor dos botões inválida",
                    "customization: invalid button color",
                    "personalización: color de los botones inválido"));
                return;
            }

            ApplySecondary(Palette.ColorHex(color));
        }

        private void ApplySurfaceFromInput()
        {
            Color color;
            if (!Palette.TryParseColor(_surfaceInput.Text, out color))
            {
                SetStatus(_surfaceStatus, _surfaceStatusDot,
                    Locale.L("usa #RRGGBB", "use #RRGGBB", "usa #RRGGBB"), Palette.Bad);
                _state.Log("WARN", Locale.L("customização: cor base inválida",
                    "customization: invalid base color",
                    "personalización: color base inválido"));
                return;
            }

            ApplySurface(Palette.ColorHex(color));
        }

        private void ApplyEffectsColorFromInput()
        {
            Color color;
            if (!Palette.TryParseColor(_fxColorInput.Text, out color))
            {
                SetStatus(_fxColorStatus, _fxColorStatusDot,
                    Locale.L("usa #RRGGBB", "use #RRGGBB", "usa #RRGGBB"), Palette.Bad);
                _state.Log("WARN", Locale.L("efeitos: cor inválida",
                    "effects: invalid color", "efectos: color inválido"));
                return;
            }

            ApplyEffectsColor(Palette.ColorHex(color));
        }

        private void ApplyEffectsColor(string hex)
        {
            Color color;
            if (!Palette.TryParseColor(hex, out color))
            {
                UpdateEffects();
                return;
            }

            string normalized = Palette.ColorHex(color);
            _state.Settings.EffectsColor = normalized;
            _state.Settings.Save();
            Palette.ApplyEffectsColor(normalized);
            if (_fxColorInput != null) _fxColorInput.Text = normalized;
            UpdateEffects();
            _state.Log("OK", Locale.L("efeitos: cor ", "effects: color ", "efectos: color ") + normalized);
        }

        private void ResetEffectsColor()
        {
            _state.Settings.EffectsColor = string.Empty;
            _state.Settings.Save();
            Palette.ResetEffectsColor();
            if (_fxColorInput != null) _fxColorInput.Text = string.Empty;
            UpdateEffects();
            _state.Log("INFO", Locale.L("efeitos: cor volta a seguir o destaque",
                "effects: color follows accent again",
                "efectos: el color vuelve a seguir el acento"));
        }

        private void UpdateEffectsColor()
        {
            if (_fxColorStatus == null) return;
            string customHex = _state.Settings.EffectsColor ?? string.Empty;
            bool custom = customHex.Length > 0;

            if (_fxColorSwatch != null)
            {
                _fxColorSwatch.Background = Palette.EffectColor;
                _fxColorSwatch.BorderBrush = custom ? Palette.Text : SwatchRing;
                _fxColorSwatch.BorderThickness = new Thickness(custom ? 2 : 1);
            }
            if (_fxColorInput != null) _fxColorInput.Text = customHex;

            SetStatus(_fxColorStatus, _fxColorStatusDot,
                custom
                    ? Locale.L("personalizada", "custom", "personalizado")
                    : Locale.L("segue o destaque", "follows accent", "sigue al acento"),
                custom ? Palette.Good : Palette.Muted);
            MarkSelected(_fxColorChips, customHex, Palette.ColorHex(Palette.EffectColor.Color));
        }

        private void ApplyAccent(string hex)
        {
            _state.Settings.AccentColor = hex;
            _state.Settings.Save();
            Palette.ApplyAccent(hex);

            _accentInput.Text = hex;
            SetStatus(_accentStatus, _accentStatusDot,
                Locale.L("aplicada", "applied", "aplicado"), Palette.Good);
            MarkSelected(_accentChips, hex, DefaultAccentHex);
            UpdateEffects();
            _state.Log("OK", Locale.L("customização: cor de destaque ",
                "customization: accent color ", "personalización: color de acento ") + hex);
        }

        private void ApplySecondary(string hex)
        {
            _state.Settings.SecondaryColor = hex;
            _state.Settings.Save();
            Palette.ApplySecondary(hex);

            _secondaryInput.Text = hex;
            SetStatus(_secondaryStatus, _secondaryStatusDot,
                Locale.L("aplicado", "applied", "aplicado"), Palette.Good);
            MarkSelected(_secondaryChips, hex, DefaultSecondaryHex);
            _state.Log("OK", Locale.L("customização: fundo dos botões ",
                "customization: button background ",
                "personalización: fondo de los botones ") + hex);
        }

        private void ResetAccentTheme()
        {
            _state.Settings.AccentColor = string.Empty;
            _state.Settings.Save();
            Palette.ResetAccent();

            _accentInput.Text = string.Empty;
            SetStatus(_accentStatus, _accentStatusDot,
                Locale.L("padrão", "default", "predeterminado"), Palette.Muted);
            MarkSelected(_accentChips, string.Empty, DefaultAccentHex);
            UpdateEffects();
            _state.Log("INFO", Locale.L("customização: cor de destaque restaurada",
                "customization: accent color restored",
                "personalización: color de acento restaurado"));
        }

        private void ResetSecondaryTheme()
        {
            _state.Settings.SecondaryColor = string.Empty;
            _state.Settings.Save();
            Palette.ResetSecondary();

            _secondaryInput.Text = string.Empty;
            SetStatus(_secondaryStatus, _secondaryStatusDot,
                Locale.L("padrão", "default", "predeterminado"), Palette.Muted);
            MarkSelected(_secondaryChips, string.Empty, DefaultSecondaryHex);
            _state.Log("INFO", Locale.L("customização: fundo dos botões restaurado",
                "customization: button background restored",
                "personalización: fondo de los botones restaurado"));
        }

        private void ApplySurface(string hex)
        {
            Color color;
            if (!Palette.TryParseColor(hex, out color)) return;

            string normalized = Palette.ColorHex(color);
            // Picking the stock black is the same as "default": keep the saved
            // setting empty so the reset chip stays highlighted.
            string stored = string.Equals(normalized, DefaultSurfaceHex, StringComparison.OrdinalIgnoreCase)
                ? string.Empty : normalized;
            _state.Settings.SurfaceColor = stored;
            _state.Settings.Save();
            _state.Log("OK", Locale.L("customização: cor base ", "customization: base color ",
                "personalización: color base ") + normalized);

            if (_surfaceChanged != null)
            {
                _surfaceChanged();
                return;
            }
            Palette.ApplySurface(stored);
            Refresh();
        }

        private void ResetSurfaceTheme()
        {
            _state.Settings.SurfaceColor = string.Empty;
            _state.Settings.Save();
            _state.Log("INFO", Locale.L("customização: cor base restaurada",
                "customization: base color restored",
                "personalización: color base restaurado"));

            if (_surfaceChanged != null)
            {
                _surfaceChanged();
                return;
            }
            Palette.ResetSurface();
            Refresh();
        }

        private static void MarkSelected(List<Border> chips, string hex, string defaultHex)
        {
            // An empty setting means the stock colour, so the chip that matches
            // the effective colour is highlighted even before any custom pick.
            string target = string.IsNullOrEmpty(hex) ? defaultHex : hex;
            for (int i = 0; i < chips.Count; i++)
            {
                string tag = chips[i].Tag as string ?? string.Empty;
                bool selected = string.Equals(tag, target, StringComparison.OrdinalIgnoreCase);
                Color chipColor = (Color)ColorConverter.ConvertFromString(tag);
                chips[i].BorderBrush = selected ? ContrastBrush(chipColor) : SwatchRing;
                chips[i].BorderThickness = new Thickness(selected ? 2 : 1);

                WPath check = chips[i].Child as WPath;
                if (check != null)
                {
                    check.Stroke = ContrastBrush(chipColor);
                    check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
                }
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

        // ---------- living effects ----------

        private Grid EffectsCard()
        {
            StackPanel body = new StackPanel();

            TextBlock desc = Palette.Label(
                Locale.L("camadas de vida no fundo do app: luz, partículas e brilho que segue o mouse.",
                    "layers of life behind the app: light, particles and a glow that follows the mouse.",
                    "capas de vida detrás de la app: luz, partículas y un brillo que sigue al ratón."),
                10.5, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;

            Border badge = new Border();
            badge.Background = Palette.Panel;
            badge.BorderBrush = Palette.Line;
            badge.BorderThickness = new Thickness(1);
            badge.CornerRadius = new CornerRadius(20);
            badge.Padding = new Thickness(9, 3, 10, 3);
            StackPanel badgeRow = new StackPanel();
            badgeRow.Orientation = Orientation.Horizontal;
            badgeRow.VerticalAlignment = VerticalAlignment.Center;
            badgeRow.Children.Add(_fxSummaryDot);
            badgeRow.Children.Add(_fxSummary);
            badge.Child = badgeRow;

            body.Children.Add(Palette.CardHead(IconSparkle,
                Locale.L("EFEITOS DO STRAP", "STRAP EFFECTS", "EFECTOS DE STRAP"), desc, badge));

            Border panel = new Border();
            panel.Background = Palette.PanelAlt;
            panel.BorderBrush = Palette.Line;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = new CornerRadius(10);
            panel.Padding = new Thickness(14, 4, 12, 4);
            panel.Margin = new Thickness(0, 12, 0, 0);
            _fxContainer = panel;

            StackPanel rows = new StackPanel();
            rows.Children.Add(EffectRow(Palette.Icon(IconAurora, 15, Palette.AccentInk),
                Locale.L("Aurora animada", "Animated aurora", "Aurora animada"),
                Locale.L("as luzes do tema flutuam devagar pelo fundo.",
                    "the theme lights drift slowly across the background.",
                    "las luces del tema flotan despacio por el fondo."),
                _fxAurora));
            rows.Children.Add(EffectDivider());
            rows.Children.Add(EffectRow(Palette.Icon(IconSparkle, 15, Palette.AccentInk),
                Locale.L("Partículas", "Particles", "Partículas"),
                Locale.L("pontinhos de luz sobem como poeira estelar.",
                    "tiny specks of light float upward like stardust.",
                    "pequeños puntos de luz suben como polvo de estrellas."),
                _fxParticles));
            rows.Children.Add(EffectDivider());
            rows.Children.Add(EffectRow(CursorGlowIcon(),
                Locale.L("Brilho do mouse", "Cursor glow", "Brillo del ratón"),
                Locale.L("um halo suave segue o ponteiro e ilumina o fundo.",
                    "a soft halo follows the pointer and lights the background.",
                    "un halo suave sigue al cursor e ilumina el fondo."),
                _fxCursor));
            panel.Child = rows;
            body.Children.Add(panel);

            Border colorPanel = ColorPanel(
                Locale.L("Cor dos efeitos", "Effects color", "Color de los efectos"),
                Locale.L("tinge a aurora, as partículas e o brilho do mouse; a luz de apoio ganha um tom vizinho.",
                    "tints the aurora, particles and pointer glow; the support light gets a matching shade.",
                    "tiñe la aurora, las partículas y el brillo del ratón; la luz de apoyo recibe un tono vecino."),
                _fxColorInput, _fxColorStatus, _fxColorStatusDot, _fxColorChips, _fxColorSwatch,
                EffectPresets, false, true);
            colorPanel.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(colorPanel);

            _fxNote = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _fxNote.Margin = new Thickness(0, 10, 0, 0);
            _fxNote.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(_fxNote);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0);
            return Palette.WithShine(card, 0, 4);
        }

        private static Grid CursorGlowIcon()
        {
            Grid box = new Grid();
            box.Width = 16;
            box.Height = 16;
            System.Windows.Shapes.Ellipse ring = new System.Windows.Shapes.Ellipse();
            ring.Width = 15;
            ring.Height = 15;
            ring.Stroke = Palette.AccentInk;
            ring.StrokeThickness = 1.6;
            ring.HorizontalAlignment = HorizontalAlignment.Center;
            ring.VerticalAlignment = VerticalAlignment.Center;
            box.Children.Add(ring);
            System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse();
            dot.Width = 4;
            dot.Height = 4;
            dot.Fill = Palette.AccentInk;
            dot.HorizontalAlignment = HorizontalAlignment.Center;
            dot.VerticalAlignment = VerticalAlignment.Center;
            box.Children.Add(dot);
            return box;
        }

        private static Border EffectDivider()
        {
            Border line = new Border();
            line.Height = 1;
            line.Background = Palette.LineSoft;
            line.Margin = new Thickness(0, 2, 0, 2);
            return line;
        }

        private static Grid EffectRow(UIElement icon, string title, string caption, ToggleSwitch toggle)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 8, 0, 8);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border tile = new Border();
            tile.Width = 30;
            tile.Height = 30;
            tile.CornerRadius = new CornerRadius(8);
            tile.Background = Palette.AccentDim;
            tile.VerticalAlignment = VerticalAlignment.Center;
            tile.Margin = new Thickness(0, 0, 11, 0);
            tile.Child = icon;
            row.Children.Add(tile);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(0, 0, 10, 0);
            words.Children.Add(Palette.Label(title, 12, Palette.Text, FontWeights.SemiBold));
            TextBlock hint = Palette.Label(caption, 10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(0, 2, 0, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(hint);
            Grid.SetColumn(words, 1);
            row.Children.Add(words);

            toggle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(toggle, 2);
            row.Children.Add(toggle);
            return row;
        }

        private void ApplyEffects()
        {
            _state.Settings.Aurora = _fxAurora.IsOn;
            _state.Settings.Particles = _fxParticles.IsOn;
            _state.Settings.CursorGlow = _fxCursor.IsOn;
            _state.Settings.Save();

            if (_effectsChanged != null) _effectsChanged();
            UpdateEffects();
            _state.Log("OK", Locale.L("efeitos do fundo atualizados", "background effects updated",
                "efectos de fondo actualizados"));
        }

        private void UpdateEffects()
        {
            if (_fxAurora == null || _fxSummary == null) return;
            bool optimize = _state != null && _state.Settings != null && _state.Settings.Optimize;
            _fxAurora.IsOn = _state.Settings.Aurora;
            _fxParticles.IsOn = _state.Settings.Particles;
            _fxCursor.IsOn = _state.Settings.CursorGlow;

            int active = 0;
            if (_state.Settings.Aurora) active++;
            if (_state.Settings.Particles) active++;
            if (_state.Settings.CursorGlow) active++;

            string summary;
            Brush colour;
            if (optimize)
            {
                summary = Locale.L("pausados", "paused", "pausados");
                colour = Palette.Amber;
            }
            else if (active == 0)
            {
                summary = Locale.L("desligados", "off", "desactivados");
                colour = Palette.Muted;
            }
            else if (active == 3)
            {
                summary = Locale.L("todos ativos", "all on", "todos activos");
                colour = Palette.Good;
            }
            else
            {
                summary = string.Format(Locale.L("{0} de 3 ativos", "{0} of 3 on", "{0} de 3 activos"), active);
                colour = Palette.Good;
            }

            _fxSummary.Text = summary;
            _fxSummary.Foreground = colour;
            if (_fxSummaryDot != null) _fxSummaryDot.Background = colour;
            if (_fxContainer != null) _fxContainer.Opacity = optimize ? 0.55 : 1.0;

            if (_fxNote != null)
            {
                if (optimize)
                {
                    _fxNote.Text = Locale.L(
                        "o Modo Desempenho pausa estes efeitos enquanto estiver ativo; suas escolhas ficam guardadas.",
                        "Performance Mode pauses these effects while it is on; your choices are kept.",
                        "el Modo Rendimiento pausa estos efectos mientras está activo; tus elecciones se conservan.");
                    _fxNote.Foreground = Palette.Amber;
                }
                else
                {
                    _fxNote.Text = Locale.L(
                        "os efeitos pausam sozinhos quando o Strap fica atrás de outro app e não gastam CPU parados.",
                        "the effects pause on their own when Strap is behind another app and use no CPU while idle.",
                        "los efectos se pausan solos cuando Strap queda detrás de otra app y no gastan CPU en reposo.");
                    _fxNote.Foreground = Palette.Muted;
                }
            }

            UpdateEffectsColor();
        }

        // ---------- backdrop ----------

        private UIElement BackdropCard()
        {
            StackPanel body = new StackPanel();

            // The accepted formats live inside the description so the header
            // never wraps a right-side hint against the text in vertical layout.
            TextBlock desc = Palette.Label(
                Locale.L("a imagem ou o GIF aparece atrás dos cards do Strap. Aceita PNG, JPG, BMP ou GIF animado; GIFs são ajustados na importação para tocar sem falhas.",
                    "the image or GIF appears behind the Strap cards. Accepts PNG, JPG, BMP or animated GIF; GIFs are adjusted on import so they play smoothly.",
                    "la imagen o el GIF aparece detrás de las tarjetas de Strap. Acepta PNG, JPG, BMP o GIF animado; los GIF se ajustan al importarlos para reproducirse sin fallos."),
                10.5, Palette.Muted, FontWeights.Normal);
            desc.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(Palette.CardHead(IconImage,
                Locale.L("FUNDO DO STRAP", "STRAP BACKGROUND", "FONDO DE STRAP"), desc, null, true));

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
            frame.Height = 190;
            frame.Background = Palette.PanelAlt;
            frame.BorderBrush = Palette.Line;
            frame.BorderThickness = new Thickness(1);
            frame.CornerRadius = new CornerRadius(12);
            frame.ClipToBounds = true;
            frame.Margin = new Thickness(0, 0, 16, 0);

            // The image is painted in its own border so the grid can be
            // clipped to the rounded corners (WPF Border does not clip its
            // child to CornerRadius).
            Grid preview = new Grid();
            preview.Children.Add(_previewPhoto);
            preview.Children.Add(_previewShade);
            preview.Children.Add(_previewMock);
            preview.Children.Add(_previewEmptyBox);

            Border badge = new Border();
            badge.Background = Palette.Scrim;
            badge.BorderBrush = Palette.Line;
            badge.BorderThickness = new Thickness(1);
            badge.CornerRadius = new CornerRadius(20);
            badge.Padding = new Thickness(9, 2, 9, 3);
            badge.HorizontalAlignment = HorizontalAlignment.Left;
            badge.VerticalAlignment = VerticalAlignment.Top;
            badge.Margin = new Thickness(10, 10, 0, 0);

            StackPanel badgeRow = new StackPanel();
            badgeRow.Orientation = Orientation.Horizontal;
            badgeRow.VerticalAlignment = VerticalAlignment.Center;
            Border badgeDot = Palette.Dot(Palette.Accent, 5);
            badgeDot.Margin = new Thickness(0, 0, 5, 0);
            badgeRow.Children.Add(badgeDot);
            badgeRow.Children.Add(Palette.Label(
                Locale.L("PRÉVIA", "PREVIEW", "VISTA PREVIA"), 10, Palette.Muted,
                FontWeights.SemiBold));
            badge.Child = badgeRow;
            badge.IsHitTestVisible = false;
            preview.Children.Add(badge);
            preview.Children.Add(_previewDimChip);
            preview.ClipToBounds = true;
            preview.SizeChanged += delegate
            {
                double w = preview.ActualWidth;
                double h = preview.ActualHeight;
                if (w > 0 && h > 0)
                    preview.Clip = new RectangleGeometry(new Rect(0, 0, w, h), 11, 11);
            };

            frame.Child = preview;
            content.Children.Add(frame);

            StackPanel controls = new StackPanel();
            Grid.SetColumn(controls, 1);

            Border fileBox = new Border();
            fileBox.Background = Palette.PanelAlt;
            fileBox.BorderBrush = Palette.Line;
            fileBox.BorderThickness = new Thickness(1);
            fileBox.CornerRadius = new CornerRadius(10);
            fileBox.Padding = new Thickness(12, 9, 12, 10);

            Grid fileBody = new Grid();
            fileBody.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fileBody.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            Border fileIcon = Palette.IconBox(IconImage, 30, 14, Palette.AccentDim,
                Palette.AccentInk, true);
            fileIcon.VerticalAlignment = VerticalAlignment.Center;
            fileIcon.Margin = new Thickness(0, 0, 10, 0);
            fileBody.Children.Add(fileIcon);

            StackPanel fileWords = new StackPanel();
            fileWords.VerticalAlignment = VerticalAlignment.Center;
            fileWords.Children.Add(Palette.Label(
                Locale.L("ARQUIVO ATUAL", "CURRENT FILE", "ARCHIVO ACTUAL"), 9.5, Palette.Muted,
                FontWeights.SemiBold));
            fileWords.Children.Add(_imagePath);
            fileWords.Children.Add(_imageFolder);
            Grid.SetColumn(fileWords, 1);
            fileBody.Children.Add(fileWords);
            fileBox.Child = fileBody;
            controls.Children.Add(fileBox);

            WrapPanel actions = new WrapPanel();
            actions.Margin = new Thickness(0, 10, 0, 0);

            Button choose = Palette.MakeIconButton(IconImage,
                Locale.L("Escolher fundo", "Choose background", "Elegir fondo"), true);
            choose.Height = 36;
            choose.Padding = new Thickness(13, 0, 13, 0);
            choose.Margin = new Thickness(0, 0, 7, 6);
            choose.ToolTip = Locale.L("escolher uma imagem PNG, JPG, BMP ou GIF animado",
                "choose a PNG, JPG, BMP or animated GIF image",
                "elegir una imagen PNG, JPG, BMP o GIF animado");
            choose.Click += delegate { ChooseImage(); };
            _chooseButton = choose;
            actions.Children.Add(choose);

            Button remove = Palette.MakeIconButton(IconTrash,
                Locale.L("Remover fundo", "Remove background", "Quitar fondo"), false);
            remove.Height = 36;
            remove.Padding = new Thickness(13, 0, 13, 0);
            remove.Margin = new Thickness(0, 0, 0, 6);
            remove.Click += delegate { RemoveBackdrop(); };
            _removeButton = remove;
            actions.Children.Add(remove);
            controls.Children.Add(actions);

            TextBlock dimLabel = Palette.Label(
                Locale.L("ESCURECER FUNDO", "DARKEN BACKGROUND", "OSCURECER FONDO"),
                10, Palette.Muted, FontWeights.SemiBold);
            dimLabel.Margin = new Thickness(0, 5, 0, 7);
            controls.Children.Add(dimLabel);

            Grid dimRow = new Grid();
            for (int i = 0; i < DimLevels.Length; i++)
            {
                dimRow.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(1, GridUnitType.Star)
                });
                int level = DimLevels[i];

                Button button = Palette.MakeButton(
                    level.ToString(CultureInfo.InvariantCulture) + "%", false);
                button.FontSize = 12;
                button.Padding = new Thickness(6, 0, 6, 0);
                button.Height = 34;
                button.Margin = new Thickness(i == 0 ? 0 : 4, 0,
                    i == DimLevels.Length - 1 ? 0 : 4, 0);
                button.ToolTip = Locale.L("escurecer o fundo em ",
                    "darken the background by ", "oscurecer el fondo en ") + level + "%";
                button.Click += delegate { SetDim(level); };
                Grid.SetColumn(button, i);
                dimRow.Children.Add(button);
                _dimButtons[i] = button;
            }
            controls.Children.Add(dimRow);

            TextBlock dimHint = Palette.Label(
                Locale.L("mais escuro = fundo mais discreto atrás dos cards.",
                    "darker = subtler background behind the cards.",
                    "más oscuro = fondo más discreto detrás de las tarjetas."), 10.5, Palette.Muted,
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
            dialog.Title = Locale.L("Escolher fundo do Strap", "Choose Strap background",
                "Elegir fondo de Strap");
            dialog.Filter = Locale.L("Imagens e GIFs", "Images and GIFs", "Imágenes y GIFs") +
                            " (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|" +
                            Locale.L("Todos os arquivos", "All files", "Todos los archivos") +
                            " (*.*)|*.*";

            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

            if (Palette.LoadImage(dialog.FileName) == null)
            {
                _state.Log("WARN", Locale.L("fundo: arquivo inválido ou formato não suportado",
                    "background: invalid file or unsupported format",
                    "fondo: archivo inválido o formato no compatible"));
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
                _state.Log("WARN", Locale.L("fundo: não foi possível preparar a pasta: ",
                    "background: could not prepare the folder: ",
                    "fondo: no se pudo preparar la carpeta: ") + ex.Message);
                return;
            }

            _importing = true;
            if (_chooseButton != null) _chooseButton.IsEnabled = false;
            if (_removeButton != null) _removeButton.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;

            if (string.Equals(extension, ".gif", StringComparison.OrdinalIgnoreCase))
            {
                _previewEmpty.Text = Locale.L("preparando o GIF...", "preparing the GIF...",
                    "preparando el GIF...");
                _previewEmptyHint.Text = Locale.L("aguarde enquanto o arquivo é otimizado",
                    "please wait while the file is optimized",
                    "espera mientras se optimiza el archivo");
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
            Mouse.OverrideCursor = null;

            if (task.IsFaulted)
            {
                Exception error = task.Exception == null ? null : task.Exception.GetBaseException();
                _state.Log("WARN", Locale.L("fundo: não foi possível importar o arquivo",
                    "background: could not import the file",
                    "fondo: no se pudo importar el archivo") +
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
                // Re-importing the same format reuses "backdrop.<ext>", so the
                // cached path alone would keep showing the previous image.
                _previewPath = null;
                _previewPlayer.Clear();
                UpdateBackdropPreview();
                _state.Log("OK", Locale.L("fundo: ", "background: ", "fondo: ") + name);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("fundo: falha ao salvar a escolha: ",
                    "background: failed to save the choice: ",
                    "fondo: error al guardar la elección: ") + ex.Message);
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
            _state.Log("INFO", Locale.L("fundo: removido", "background: removed",
                "fondo: eliminado"));
        }

        private void TryDeleteBackdrop(string path)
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
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("fundo: não foi possível apagar o arquivo: ",
                    "background: could not delete the file: ",
                    "fondo: no se pudo borrar el archivo: ") + ex.Message);
            }
        }

        private void SetDim(int level)
        {
            _state.Settings.BackgroundDim = level;
            _state.Settings.Save();

            if (_backdropChanged != null) _backdropChanged();
            UpdateBackdropPreview();
            UpdateDimButtons();
            _state.Log("INFO", Locale.L("fundo: escurecimento em ",
                "background: dimming at ", "fondo: oscurecimiento en ") + level + "%");
        }

        private void UpdateBackdropPreview()
        {
            if (_previewPhoto == null) return;

            string path = _state.Settings.BackgroundImage;
            bool empty = string.IsNullOrEmpty(path);
            if (_chooseButton != null) _chooseButton.IsEnabled = !_importing;
            if (_removeButton != null) _removeButton.IsEnabled = !_importing && !empty;

            // Dim and page switches call this too; only a new file needs the
            // expensive decode.
            if (empty)
            {
                if (_previewPath != null || _previewBrush.ImageSource != null)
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

            int dim = _state.Settings.BackgroundDim;
            if (dim < 0) dim = 0;
            if (dim > 90) dim = 90;
            _previewDimChipText.Text = string.Format(Locale.L(
                "escurecido {0}%", "darkened {0}%", "oscurecido {0}%"), dim);

            if (_previewBrush.ImageSource == null)
            {
                _previewShade.Background = Brushes.Transparent;
                _previewMock.Visibility = Visibility.Collapsed;
                _previewDimChip.Visibility = Visibility.Collapsed;
                _previewEmptyBox.Visibility = Visibility.Visible;
                _previewEmpty.Text = empty
                    ? Locale.L("nenhum fundo escolhido", "no background chosen",
                        "ningún fondo elegido")
                    : Locale.L("não foi possível abrir o fundo",
                        "could not open the background", "no se pudo abrir el fondo");
                _previewEmptyHint.Text = empty
                    ? Locale.L("escolha uma imagem ou GIF ao lado",
                        "choose an image or GIF on the right",
                        "elige una imagen o GIF a la derecha")
                    : Locale.L("tente escolher outro arquivo", "try choosing another file",
                        "intenta elegir otro archivo");

                _imagePath.Text = empty
                    ? Locale.L("nenhum fundo escolhido", "no background chosen",
                        "ningún fondo elegido")
                    : Path.GetFileName(path);
                _imagePath.Foreground = empty ? Palette.Muted : Palette.Bad;
                _imagePath.ToolTip = empty ? null : path;
                _imageFolder.Text = empty
                    ? Locale.L("PNG, JPG, BMP ou GIF animado",
                        "PNG, JPG, BMP or animated GIF", "PNG, JPG, BMP o GIF animado")
                    : (Path.GetDirectoryName(path) ?? string.Empty);
                _imageFolder.ToolTip = empty ? null : path;
                return;
            }

            _previewShade.Background = ShadeBrush();
            _previewMock.Visibility = Visibility.Visible;
            _previewDimChip.Visibility = Visibility.Visible;
            _previewEmptyBox.Visibility = Visibility.Collapsed;

            _imagePath.Text = Path.GetFileName(path);
            _imagePath.Foreground = Palette.Text;
            _imagePath.ToolTip = path;
            _imageFolder.Text = Path.GetDirectoryName(path) ?? string.Empty;
            _imageFolder.ToolTip = path;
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

        private Brush ShadeBrush()
        {
            int dim = _state.Settings.BackgroundDim;
            if (dim < 0) dim = 0;
            if (dim > 90) dim = 90;
            return Palette.BackdropShade(dim / 100.0);
        }
    }
}
