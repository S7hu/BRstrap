// Modal colour picker: saturation/value square, hue strip and hex field.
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
    internal sealed class ColorPickerDialog : Window
    {
        private const double SvWidth = 276;
        private const double SvHeight = 176;
        private const double HueWidth = 276;
        private const double HueHeight = 14;

        private Canvas _sv;
        private Rectangle _svBase;
        private Ellipse _svMarker;
        private Canvas _hue;
        private Border _hueMarker;
        private Border _preview;
        private TextBox _hex;
        private TextBlock _hint;

        private double _hueValue;
        private double _saturation = 1;
        private double _value = 1;
        private bool _updatingHex;
        private bool _draggingSv;
        private bool _draggingHue;

        public Color SelectedColor { get; private set; }

        public ColorPickerDialog(Color initial)
        {
            Title = Locale.L("Escolher cor", "Choose color", "Elegir color");
            Width = 340;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.None;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Palette.OpaqueBack;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            Icon = AppIcon.Window();

            Border shell = new Border();
            shell.Background = Palette.Panel;
            shell.BorderBrush = Palette.Line;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(10);
            shell.Padding = new Thickness(16, 14, 16, 14);
            Content = shell;

            StackPanel root = new StackPanel();
            shell.Child = root;

            root.Children.Add(BuildHeader());
            root.Children.Add(BuildSubtitle());
            root.Children.Add(BuildSquare());
            root.Children.Add(BuildHue());
            root.Children.Add(BuildHexRow());

            _hint = Palette.Label(string.Empty, 9.5, Palette.Muted, FontWeights.Normal);
            _hint.Margin = new Thickness(0, 5, 0, 0);
            _hint.MinHeight = 14;
            root.Children.Add(_hint);

            root.Children.Add(BuildButtons());

            PreviewKeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    DialogResult = false;
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter)
                {
                    Commit();
                    e.Handled = true;
                }
            };

            Loaded += delegate
            {
                SetColor(initial, true);
                _hex.Focus();
                _hex.SelectAll();
            };
        }

        private UIElement BuildHeader()
        {
            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock title = Palette.Label(Locale.L("ESCOLHER COR", "CHOOSE COLOR", "ELEGIR COLOR"), 13, Palette.Text, FontWeights.Bold);
            head.Children.Add(title);

            TextBlock close = Palette.Label("✕", 12, Palette.Muted, FontWeights.Normal);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Cursor = Cursors.Hand;
            close.ToolTip = Locale.L("fechar", "close", "cerrar");
            close.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e)
            {
                // The header starts a window drag; the close button must win.
                e.Handled = true;
            };
            close.MouseLeftButtonUp += delegate { DialogResult = false; };
            Grid.SetColumn(close, 1);
            head.Children.Add(close);

            head.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };

            return head;
        }

        private UIElement BuildSubtitle()
        {
            TextBlock sub = Palette.Label(
                Locale.L(
                    "arraste no quadro e na faixa; ou digite o hexadecimal.",
                    "drag on the square and strip, or type the hex code.",
                    "arrastra en el cuadro y la franja; o escribe el hexadecimal."),
                10.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 3, 0, 11);
            return sub;
        }

        private UIElement BuildSquare()
        {
            _sv = new Canvas();
            _sv.Width = SvWidth;
            _sv.Height = SvHeight;
            _sv.Background = Brushes.Transparent;
            _sv.ClipToBounds = true;
            _sv.HorizontalAlignment = HorizontalAlignment.Center;
            _sv.Cursor = Cursors.Cross;

            _svBase = new Rectangle();
            _svBase.Width = SvWidth;
            _svBase.Height = SvHeight;
            _svBase.RadiusX = 4;
            _svBase.RadiusY = 4;
            _sv.Children.Add(_svBase);

            Rectangle white = new Rectangle();
            white.Width = SvWidth;
            white.Height = SvHeight;
            white.RadiusX = 4;
            white.RadiusY = 4;
            LinearGradientBrush whiteFade = new LinearGradientBrush();
            whiteFade.StartPoint = new Point(0, 0.5);
            whiteFade.EndPoint = new Point(1, 0.5);
            whiteFade.GradientStops.Add(new GradientStop(Colors.White, 0));
            whiteFade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            white.Fill = whiteFade;
            _sv.Children.Add(white);

            Rectangle black = new Rectangle();
            black.Width = SvWidth;
            black.Height = SvHeight;
            black.RadiusX = 4;
            black.RadiusY = 4;
            LinearGradientBrush blackFade = new LinearGradientBrush();
            blackFade.StartPoint = new Point(0.5, 0);
            blackFade.EndPoint = new Point(0.5, 1);
            blackFade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0));
            blackFade.GradientStops.Add(new GradientStop(Colors.Black, 1));
            black.Fill = blackFade;
            _sv.Children.Add(black);

            _svMarker = new Ellipse();
            _svMarker.Width = 13;
            _svMarker.Height = 13;
            _svMarker.Stroke = Brushes.White;
            _svMarker.StrokeThickness = 2;
            _svMarker.IsHitTestVisible = false;

            // A dark halo keeps the white ring readable over pale colours.
            DropShadowEffect halo = new DropShadowEffect();
            halo.Color = Colors.Black;
            halo.BlurRadius = 3;
            halo.ShadowDepth = 0;
            halo.Opacity = 0.85;
            _svMarker.Effect = halo;
            _sv.Children.Add(_svMarker);

            _sv.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e)
            {
                _draggingSv = true;
                _sv.CaptureMouse();
                PickSaturationValue(e.GetPosition(_sv));
                e.Handled = true;
            };
            _sv.MouseMove += delegate (object sender, MouseEventArgs e)
            {
                if (_draggingSv && e.LeftButton == MouseButtonState.Pressed)
                    PickSaturationValue(e.GetPosition(_sv));
            };
            _sv.MouseLeftButtonUp += delegate (object sender, MouseButtonEventArgs e)
            {
                _draggingSv = false;
                _sv.ReleaseMouseCapture();
                e.Handled = true;
            };
            _sv.LostMouseCapture += delegate { _draggingSv = false; };

            Border frame = new Border();
            frame.Background = Palette.PanelAlt;
            frame.BorderBrush = Palette.Line;
            frame.BorderThickness = new Thickness(1);
            frame.CornerRadius = new CornerRadius(6);
            frame.Padding = new Thickness(1);
            frame.HorizontalAlignment = HorizontalAlignment.Center;
            frame.Child = _sv;
            return frame;
        }

        private UIElement BuildHue()
        {
            _hue = new Canvas();
            _hue.Width = HueWidth;
            _hue.Height = HueHeight + 4;
            _hue.Background = Brushes.Transparent;
            _hue.HorizontalAlignment = HorizontalAlignment.Center;
            _hue.Cursor = Cursors.Hand;
            _hue.Margin = new Thickness(0, 12, 0, 0);

            Rectangle rainbow = new Rectangle();
            rainbow.Width = HueWidth;
            rainbow.Height = HueHeight;
            rainbow.RadiusX = 3;
            rainbow.RadiusY = 3;

            LinearGradientBrush spectrum = new LinearGradientBrush();
            spectrum.StartPoint = new Point(0, 0.5);
            spectrum.EndPoint = new Point(1, 0.5);
            spectrum.GradientStops.Add(new GradientStop(Colors.Red, 0));
            spectrum.GradientStops.Add(new GradientStop(Colors.Yellow, 1.0 / 6.0));
            spectrum.GradientStops.Add(new GradientStop(Colors.Lime, 2.0 / 6.0));
            spectrum.GradientStops.Add(new GradientStop(Colors.Cyan, 3.0 / 6.0));
            spectrum.GradientStops.Add(new GradientStop(Colors.Blue, 4.0 / 6.0));
            spectrum.GradientStops.Add(new GradientStop(Colors.Magenta, 5.0 / 6.0));
            spectrum.GradientStops.Add(new GradientStop(Colors.Red, 1));
            rainbow.Fill = spectrum;
            Canvas.SetTop(rainbow, 2);
            _hue.Children.Add(rainbow);

            _hueMarker = new Border();
            _hueMarker.Width = 7;
            _hueMarker.Height = HueHeight + 4;
            _hueMarker.CornerRadius = new CornerRadius(2);
            _hueMarker.Background = Brushes.White;
            _hueMarker.BorderBrush = Palette.Back;
            _hueMarker.BorderThickness = new Thickness(1);
            _hueMarker.IsHitTestVisible = false;
            Canvas.SetTop(_hueMarker, 0);
            _hue.Children.Add(_hueMarker);

            _hue.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e)
            {
                _draggingHue = true;
                _hue.CaptureMouse();
                PickHue(e.GetPosition(_hue));
                e.Handled = true;
            };
            _hue.MouseMove += delegate (object sender, MouseEventArgs e)
            {
                if (_draggingHue && e.LeftButton == MouseButtonState.Pressed)
                    PickHue(e.GetPosition(_hue));
            };
            _hue.MouseLeftButtonUp += delegate (object sender, MouseButtonEventArgs e)
            {
                _draggingHue = false;
                _hue.ReleaseMouseCapture();
                e.Handled = true;
            };
            _hue.LostMouseCapture += delegate { _draggingHue = false; };

            return _hue;
        }

        private UIElement BuildHexRow()
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 13, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            _preview = new Border();
            _preview.Width = 46;
            _preview.Height = 34;
            _preview.CornerRadius = new CornerRadius(6);
            _preview.BorderBrush = Palette.Line;
            _preview.BorderThickness = new Thickness(1);
            _preview.VerticalAlignment = VerticalAlignment.Bottom;
            row.Children.Add(_preview);

            StackPanel field = new StackPanel();
            TextBlock caption = Palette.Label("HEXADECIMAL", 8.5, Palette.Muted,
                FontWeights.SemiBold);
            caption.Margin = new Thickness(0, 0, 0, 4);
            field.Children.Add(caption);

            _hex = Palette.MakeField("#RRGGBB");
            _hex.FontFamily = Palette.Mono;
            _hex.FontSize = 11.5;
            _hex.CharacterCasing = CharacterCasing.Upper;
            _hex.TextChanged += delegate
            {
                if (_updatingHex) return;

                Color parsed;
                if (Palette.TryParseColor(_hex.Text, out parsed))
                {
                    SetColor(parsed, false);
                    SetHint(string.Empty, Palette.Muted);
                }
                else
                {
                    SetHint(Locale.L("use #RRGGBB", "use #RRGGBB", "usa #RRGGBB"), Palette.Bad);
                }
            };
            _hex.GotKeyboardFocus += delegate { _hex.SelectAll(); };
            field.Children.Add(_hex);

            Grid.SetColumn(field, 2);
            row.Children.Add(field);
            return row;
        }

        private UIElement BuildButtons()
        {
            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 12, 0, 0);

            Button cancel = Palette.MakeButton(Locale.L("Cancelar", "Cancel", "Cancelar"), false);
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            buttons.Children.Add(cancel);

            Button apply = Palette.MakeButton(Locale.L("Aplicar cor", "Apply color", "Aplicar color"), true);
            apply.IsDefault = true;
            apply.Click += delegate { Commit(); };
            buttons.Children.Add(apply);

            return buttons;
        }

        private void SetColor(Color color, bool updateHex)
        {
            double hue, saturation, value;
            ColorToHsv(color, out hue, out saturation, out value);

            // Keep the last hue when the new colour is grey. Otherwise the hue
            // strip jumps to red while the user drags brightness to zero.
            if (saturation > 0.0001 && value > 0.0001) _hueValue = hue;
            _saturation = saturation;
            _value = value;
            UpdateFromHsv(updateHex);
        }

        private void PickSaturationValue(Point point)
        {
            double x = Clamp(point.X, 0, SvWidth);
            double y = Clamp(point.Y, 0, SvHeight);
            _saturation = x / SvWidth;
            _value = 1.0 - (y / SvHeight);
            UpdateFromHsv(true);
        }

        private void PickHue(Point point)
        {
            double x = Clamp(point.X, 0, HueWidth);
            _hueValue = x / HueWidth * 360.0;
            if (_hueValue >= 360.0) _hueValue = 0;
            UpdateFromHsv(true);
        }

        private void UpdateFromHsv(bool updateHex)
        {
            Color color = HsvToColor(_hueValue, _saturation, _value);

            _preview.Background = new SolidColorBrush(color);
            _svBase.Fill = new SolidColorBrush(HsvToColor(_hueValue, 1, 1));

            double markerX = Clamp(_saturation * SvWidth - _svMarker.Width / 2,
                0, SvWidth - _svMarker.Width);
            double markerY = Clamp((1 - _value) * SvHeight - _svMarker.Height / 2,
                0, SvHeight - _svMarker.Height);
            Canvas.SetLeft(_svMarker, markerX);
            Canvas.SetTop(_svMarker, markerY);

            double hueX = Clamp(_hueValue / 360.0 * HueWidth - _hueMarker.Width / 2,
                0, HueWidth - _hueMarker.Width);
            Canvas.SetLeft(_hueMarker, hueX);

            if (updateHex)
            {
                _updatingHex = true;
                _hex.Text = Palette.ColorHex(color);
                _updatingHex = false;
            }
        }

        private void SetHint(string text, Brush colour)
        {
            _hint.Text = text;
            _hint.Foreground = colour;
        }

        private void Commit()
        {
            Color color;
            if (!Palette.TryParseColor(_hex.Text, out color))
            {
                SetHint(Locale.L("use #RRGGBB", "use #RRGGBB", "usa #RRGGBB"), Palette.Bad);
                _hex.Focus();
                return;
            }

            SelectedColor = color;
            DialogResult = true;
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        internal static Color HsvToColor(double hue, double saturation, double value)
        {
            hue = hue % 360.0;
            if (hue < 0) hue += 360.0;
            if (saturation < 0) saturation = 0;
            if (saturation > 1) saturation = 1;
            if (value < 0) value = 0;
            if (value > 1) value = 1;

            double c = value * saturation;
            double x = c * (1 - Math.Abs((hue / 60.0) % 2 - 1));
            double m = value - c;

            double r = 0, g = 0, b = 0;
            if (hue < 60) { r = c; g = x; }
            else if (hue < 120) { r = x; g = c; }
            else if (hue < 180) { g = c; b = x; }
            else if (hue < 240) { g = x; b = c; }
            else if (hue < 300) { r = x; b = c; }
            else { r = c; b = x; }

            return Color.FromRgb(
                (byte)Math.Round((r + m) * 255),
                (byte)Math.Round((g + m) * 255),
                (byte)Math.Round((b + m) * 255));
        }

        internal static void ColorToHsv(Color color,
            out double hue, out double saturation, out double value)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            value = max;
            saturation = max <= 0 ? 0 : delta / max;

            if (delta <= 0)
            {
                hue = 0;
                return;
            }

            if (max == r) hue = 60 * (((g - b) / delta) % 6);
            else if (max == g) hue = 60 * (((b - r) / delta) + 2);
            else hue = 60 * (((r - g) / delta) + 4);

            if (hue < 0) hue += 360;
        }
    }
}
