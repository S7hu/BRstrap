// Palette and control factories. Code-only WPF: no XAML files in the build.
using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace BRStrap.UI
{
    internal static class Palette
    {
        // The three surfaces below are mutable because the glass mode changes
        // their alpha at runtime. Dialogs keep OpaqueBack so they never turn
        // see-through when the main window is using the Windows glass effect.
        public static readonly SolidColorBrush Back = Mutable("#050506");
        public static readonly SolidColorBrush Panel = Mutable("#0B0C0E");
        public static readonly SolidColorBrush PanelAlt = Mutable("#141518");
        public static readonly Brush OpaqueBack = Frozen("#050506");
        public static readonly Brush Line = Frozen("#24262B");
        public static readonly Brush Text = Frozen("#F2F3F5");
        public static readonly Brush Muted = Frozen("#8A8F98");
        public static readonly SolidColorBrush Accent = Mutable("#4A8CFF");
        public static readonly SolidColorBrush AccentDim = Mutable("#13223A");
        public static readonly SolidColorBrush AccentHover = Mutable("#4A8CFF");
        public static readonly Brush Warn = Frozen("#C9CDD3");
        public static readonly Brush Bad = Frozen("#E08585");
        public static readonly Brush Good = Frozen("#5FD08A");
        public static readonly Brush GoodDim = Frozen("#12251A");
        public static readonly Brush Amber = Frozen("#E0B15C");

        // Toolbar strip used by the BRstrap shell.
        public static readonly Brush ToolbarPanel = Frozen("#282B30");
        public static readonly SolidColorBrush ToolbarButton = Mutable("#30343A");
        public static readonly SolidColorBrush ToolbarButtonBorder = Mutable("#3B3F46");
        public static readonly SolidColorBrush ToolbarButtonHover = Mutable("#3A3E45");
        public static readonly Brush ToolbarButtonText = Frozen("#E8EAEE");
        public static readonly SolidColorBrush ToolbarPrimary = Mutable("#2F72E8");
        public static readonly SolidColorBrush ToolbarPrimaryHover = Mutable("#4A8CFF");
        public static readonly SolidColorBrush ToolbarPrimaryText = Mutable("#F7FAFF");
        public static readonly Brush ToolbarDanger = Frozen("#223A5C");
        public static readonly Brush ToolbarDangerHover = Frozen("#2C4A73");
        public static readonly Brush ToolbarDangerBorder = Frozen("#365A8A");
        public static readonly Brush ToolbarDangerText = Frozen("#DCE9FF");
        public static readonly Brush ToolbarDisabled = Frozen("#2C2F35");
        public static readonly Brush ToolbarDisabledText = Frozen("#6E727A");
        public static readonly Brush ToolbarGhostText = Frozen("#B9BEC6");
        public static readonly Brush ToolbarGhostHover = Frozen("#17191D");
        public static readonly Brush ToolbarGhostBorder = Frozen("#2B2E34");
        public static readonly Brush ToolbarDangerGhostHover = Frozen("#221417");
        public static readonly Brush ToolbarDangerGhostBorder = Frozen("#4A2A2E");
        public static readonly Brush ToolbarDangerGhostText = Frozen("#F0A3A3");

        // Neutral buttons and the primary text colour follow the theme too.
        public static readonly SolidColorBrush ButtonSecondary = Mutable("#141518");
        public static readonly SolidColorBrush ButtonSecondaryHover = Mutable("#1E2025");
        public static readonly SolidColorBrush PrimaryButtonText = Mutable("#050506");

        // Navigation selection: a blue-tinted block instead of the plain grey
        // hover state.
        public static readonly SolidColorBrush NavActive = Mutable("#13223A");
        public static readonly SolidColorBrush NavActiveText = Mutable("#CFE0FF");
        public static readonly Brush NavHover = Frozen("#141518");

        // Corbel is a humanist face with a large x-height, easier to read on
        // the dark panels than Segoe UI at the same size. The fallback covers
        // machines where the font was removed from Windows.
        public static readonly FontFamily Ui = new FontFamily("Corbel, Segoe UI");
        public static readonly FontFamily Mono = new FontFamily("Consolas");

        // The stock WPF scrollbar is a light Aero strip that clashes with the
        // dark shell. One implicit style covers every ScrollViewer in the app.
        public static void InstallScrollbars()
        {
            Application app = Application.Current;
            if (app == null) return;
            if (app.Resources.Contains(typeof(ScrollBar))) return;
            app.Resources[typeof(ScrollBar)] =
                (Style)System.Windows.Markup.XamlReader.Parse(ScrollBarStyle);
        }

        private const string ScrollBarStyle =
            "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
            "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
            "       TargetType='ScrollBar'>" +
            "  <Style.Resources>" +
            "    <ControlTemplate x:Key='ThumbTemplate' TargetType='Thumb'>" +
            "      <Border Background='#2A2D33' CornerRadius='4'/>" +
            "    </ControlTemplate>" +
            "    <ControlTemplate x:Key='PageTemplate' TargetType='RepeatButton'>" +
            "      <Border Background='Transparent'/>" +
            "    </ControlTemplate>" +
            "  </Style.Resources>" +
            "  <Setter Property='Width' Value='10'/>" +
            "  <Setter Property='Background' Value='#0B0C0E'/>" +
            "  <Setter Property='Template'>" +
            "    <Setter.Value>" +
            "      <ControlTemplate TargetType='ScrollBar'>" +
            "        <Grid Background='{TemplateBinding Background}'>" +
            "          <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>" +
            "            <Track.DecreaseRepeatButton>" +
            "              <RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'" +
            "                            IsTabStop='False' Template='{StaticResource PageTemplate}'/>" +
            "            </Track.DecreaseRepeatButton>" +
            "            <Track.Thumb>" +
            "              <Thumb Margin='2,1' Template='{StaticResource ThumbTemplate}'/>" +
            "            </Track.Thumb>" +
            "            <Track.IncreaseRepeatButton>" +
            "              <RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'" +
            "                            IsTabStop='False' Template='{StaticResource PageTemplate}'/>" +
            "            </Track.IncreaseRepeatButton>" +
            "          </Track>" +
            "        </Grid>" +
            "      </ControlTemplate>" +
            "    </Setter.Value>" +
            "  </Setter>" +
            "  <Style.Triggers>" +
            "    <Trigger Property='Orientation' Value='Horizontal'>" +
            "      <Setter Property='Width' Value='Auto'/>" +
            "      <Setter Property='Height' Value='10'/>" +
            "      <Setter Property='Template'>" +
            "        <Setter.Value>" +
            "          <ControlTemplate TargetType='ScrollBar'>" +
            "            <Grid Background='{TemplateBinding Background}'>" +
            "              <Track x:Name='PART_Track' IsDirectionReversed='False' Orientation='Horizontal'>" +
            "                <Track.DecreaseRepeatButton>" +
            "                  <RepeatButton Command='ScrollBar.PageLeftCommand' Focusable='False'" +
            "                                IsTabStop='False' Template='{StaticResource PageTemplate}'/>" +
            "                </Track.DecreaseRepeatButton>" +
            "                <Track.Thumb>" +
            "                  <Thumb Margin='1,2' Template='{StaticResource ThumbTemplate}'/>" +
            "                </Track.Thumb>" +
            "                <Track.IncreaseRepeatButton>" +
            "                  <RepeatButton Command='ScrollBar.PageRightCommand' Focusable='False'" +
            "                                IsTabStop='False' Template='{StaticResource PageTemplate}'/>" +
            "                </Track.IncreaseRepeatButton>" +
            "              </Track>" +
            "            </Grid>" +
            "          </ControlTemplate>" +
            "        </Setter.Value>" +
            "      </Setter>" +
            "    </Trigger>" +
            "  </Style.Triggers>" +
            "</Style>";

        private static Brush Frozen(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private static SolidColorBrush Mutable(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }

        // ---------- theme ----------

        // Every brush the theme can repaint. Used by the selftest to prove no
        // template or style froze a shared brush.
        public static SolidColorBrush[] ThemeBrushes()
        {
            return new SolidColorBrush[]
            {
                Back, Panel, PanelAlt,
                Accent, AccentDim, AccentHover,
                ToolbarButton, ToolbarButtonBorder, ToolbarButtonHover,
                ToolbarPrimary, ToolbarPrimaryHover, ToolbarPrimaryText,
                ButtonSecondary, ButtonSecondaryHover, PrimaryButtonText,
                NavActive, NavActiveText
            };
        }

        // Empty input restores the stock palette; a valid #RRGGBB is applied to
        // every primary button, the active nav block and the accent details.
        public static void ApplyAccent(string hex)
        {
            Color color;
            if (!TryParseColor(hex, out color))
            {
                ResetAccent();
                return;
            }

            SetColor(Accent, color);
            SetColor(ToolbarPrimary, color);
            SetColor(AccentHover, Lighten(color, 0.12));
            SetColor(ToolbarPrimaryHover, Lighten(color, 0.12));
            SetColor(AccentDim, Mix(color, BackColor, 0.86));
            SetColor(NavActive, Mix(color, BackColor, 0.86));
            SetColor(NavActiveText, Mix(color, Colors.White, 0.62));

            Color text = Luminance(color) > 0.55 ? BackColor : Hex("#F7FAFF");
            SetColor(ToolbarPrimaryText, text);
            SetColor(PrimaryButtonText, text);
        }

        public static void ResetAccent()
        {
            SetColor(Accent, Hex("#4A8CFF"));
            SetColor(ToolbarPrimary, Hex("#2F72E8"));
            SetColor(AccentHover, Hex("#4A8CFF"));
            SetColor(ToolbarPrimaryHover, Hex("#4A8CFF"));
            SetColor(AccentDim, Hex("#13223A"));
            SetColor(NavActive, Hex("#13223A"));
            SetColor(NavActiveText, Hex("#CFE0FF"));
            SetColor(ToolbarPrimaryText, Hex("#F7FAFF"));
            SetColor(PrimaryButtonText, Hex("#050506"));
        }

        public static void ApplySecondary(string hex)
        {
            Color color;
            if (!TryParseColor(hex, out color))
            {
                ResetSecondary();
                return;
            }

            SetColor(ButtonSecondary, color);
            SetColor(ButtonSecondaryHover, Lighten(color, 0.05));
            SetColor(ToolbarButton, Lighten(color, 0.06));
            SetColor(ToolbarButtonHover, Lighten(color, 0.11));
            SetColor(ToolbarButtonBorder, Lighten(color, 0.14));
        }

        public static void ResetSecondary()
        {
            SetColor(ButtonSecondary, Hex("#141518"));
            SetColor(ButtonSecondaryHover, Hex("#1E2025"));
            SetColor(ToolbarButton, Hex("#30343A"));
            SetColor(ToolbarButtonHover, Hex("#3A3E45"));
            SetColor(ToolbarButtonBorder, Hex("#3B3F46"));
        }

        // The glass option keeps the text opaque and only lowers the alpha of
        // the large surfaces. That is what lets the Windows wallpaper show
        // through while the cards remain readable.
        public static void ApplyGlass(bool glass)
        {
            SetColor(Back, Hex(glass ? "#80050506" : "#050506"));
            SetColor(Panel, Hex(glass ? "#B30B0C0E" : "#0B0C0E"));
            SetColor(PanelAlt, Hex(glass ? "#D9141518" : "#141518"));
        }

        private static Color BackColor { get { return ((SolidColorBrush)Back).Color; } }

        private static void SetColor(SolidColorBrush brush, Color color)
        {
            if (brush == null) return;

            // WPF seals templates when they are first used and freezes any
            // Freezable placed in a setter. Shared theme brushes therefore must
            // never be used inside styles/templates; this guard keeps a future
            // regression from taking the whole app down.
            if (brush.IsFrozen)
            {
                System.Diagnostics.Debug.WriteLine("BRstrap: brush congelado ignorado");
                return;
            }

            brush.Color = color;
        }

        private static Color Hex(string text)
        {
            return (Color)ColorConverter.ConvertFromString(text);
        }

        public static bool TryParseColor(string text, out Color color)
        {
            color = Colors.Transparent;
            if (string.IsNullOrEmpty(text)) return false;

            string value = text.Trim();
            if (value.StartsWith("#", StringComparison.Ordinal)) value = value.Substring(1);
            if (value.Length != 6) return false;

            for (int i = 0; i < value.Length; i++)
                if (!Uri.IsHexDigit(value[i])) return false;

            color = (Color)ColorConverter.ConvertFromString("#" + value);
            return true;
        }

        public static string ColorHex(Color color)
        {
            return "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) +
                         color.G.ToString("X2", CultureInfo.InvariantCulture) +
                         color.B.ToString("X2", CultureInfo.InvariantCulture);
        }

        private static Color Lighten(Color color, double amount)
        {
            return Mix(color, Colors.White, amount);
        }

        private static Color Mix(Color from, Color to, double amount)
        {
            double t = Math.Max(0, Math.Min(1, amount));
            return Color.FromRgb(
                (byte)Math.Round(from.R + (to.R - from.R) * t),
                (byte)Math.Round(from.G + (to.G - from.G) * t),
                (byte)Math.Round(from.B + (to.B - from.B) * t));
        }

        private static double Luminance(Color color)
        {
            return (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
        }

        // Reads the file into memory so the background does not keep a lock on
        // the user's original image.
        public static BitmapSource LoadImage(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

                byte[] bytes = File.ReadAllBytes(path);
                using (MemoryStream stream = new MemoryStream(bytes))
                {
                    BitmapImage image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Finds the image Windows is currently using as the desktop wallpaper.
        // The theme file is the reliable fallback when the wallpaper is a
        // slideshow or when SystemParametersInfo returns an empty path.
        public static string DesktopWallpaper()
        {
            const int SpiGetDesktopWallpaper = 0x0014;

            try
            {
                StringBuilder buffer = new StringBuilder(1024);
                if (SystemParametersInfo(SpiGetDesktopWallpaper, buffer.Capacity, buffer, 0))
                {
                    string path = buffer.ToString();
                    if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                {
                    string path = key == null ? null : key.GetValue("WallPaper") as string;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
                }
            }
            catch (Exception)
            {
            }

            string themes = System.IO.Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes");
            string transcoded = System.IO.Path.Combine(themes, "TranscodedWallpaper");
            if (File.Exists(transcoded)) return transcoded;

            try
            {
                string cached = System.IO.Path.Combine(themes, "CachedFiles");
                if (Directory.Exists(cached))
                {
                    string[] files = Directory.GetFiles(cached, "*.jpg");
                    if (files.Length > 0) return files[0];
                }
            }
            catch (Exception)
            {
            }

            string stock = System.IO.Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.Windows), @"Web\Wallpaper\Windows\img0.jpg");
            return File.Exists(stock) ? stock : null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SystemParametersInfo(int action, int param,
            StringBuilder value, int update);

        public static TextBlock Label(string text, double size, Brush colour, FontWeight weight)
        {
            TextBlock block = new TextBlock();
            block.Text = text;
            block.FontSize = size;
            block.Foreground = colour;
            block.FontWeight = weight;
            block.FontFamily = Ui;
            block.VerticalAlignment = VerticalAlignment.Center;
            return block;
        }

        public static TextBlock MonoLabel(string text, double size, Brush colour)
        {
            TextBlock block = Label(text, size, colour, FontWeights.Normal);
            block.FontFamily = Mono;
            return block;
        }

        public static Border Card(UIElement child)
        {
            Border border = new Border();
            border.Background = Panel;
            border.BorderBrush = Line;
            border.BorderThickness = new Thickness(1);
            border.CornerRadius = new CornerRadius(8);
            border.Padding = new Thickness(14, 12, 14, 12);
            border.Child = child;
            return border;
        }

        public static Border Card(UIElement child, Thickness padding)
        {
            Border border = Card(child);
            border.Padding = padding;
            return border;
        }

        public static Button MakeButton(string text, bool primary)
        {
            Button button = new Button();
            button.Content = text;
            button.FontFamily = Ui;
            button.FontSize = 12.5;
            button.FontWeight = FontWeights.SemiBold;
            button.Foreground = primary ? (Brush)PrimaryButtonText : Text;
            button.Background = primary ? (Brush)Accent : ButtonSecondary;
            button.BorderBrush = primary ? (Brush)Accent : Line;
            button.BorderThickness = new Thickness(1);
            button.Padding = new Thickness(14, 7, 14, 7);
            button.Margin = new Thickness(0, 0, 8, 0);
            button.Cursor = Cursors.Hand;
            button.Template = ButtonTemplate();
            AttachHover(button, primary ? (Brush)AccentHover : ButtonSecondaryHover, null, null);
            return button;
        }

        public enum ToolbarKind { Secondary, Primary, Danger, Disabled, Ghost, DangerGhost }

        public static Button MakeToolbarButton(string text, ToolbarKind kind)
        {
            Button button = new Button();
            button.Content = text;
            button.FontFamily = Ui;
            button.FontSize = 12.5;
            button.FontWeight = FontWeights.SemiBold;
            button.BorderThickness = new Thickness(1);
            button.Padding = new Thickness(13, 7, 13, 7);
            button.Margin = new Thickness(0, 0, 8, 0);
            button.Template = ToolbarButtonTemplate(kind);

            if (kind == ToolbarKind.Primary)
            {
                button.Foreground = ToolbarPrimaryText;
                button.Background = ToolbarPrimary;
                button.BorderBrush = ToolbarPrimary;
                button.Cursor = Cursors.Hand;
            }
            else if (kind == ToolbarKind.Danger)
            {
                button.Foreground = ToolbarDangerText;
                button.Background = ToolbarDanger;
                button.BorderBrush = ToolbarDangerBorder;
                button.Cursor = Cursors.Hand;
            }
            else if (kind == ToolbarKind.Disabled)
            {
                button.Foreground = ToolbarDisabledText;
                button.Background = ToolbarDisabled;
                button.BorderBrush = ToolbarDisabled;
                button.Cursor = Cursors.Arrow;
                button.IsEnabled = false;
                button.ToolTip = "Em breve";
            }
            else if (kind == ToolbarKind.Ghost)
            {
                button.Foreground = ToolbarGhostText;
                button.Background = Brushes.Transparent;
                button.BorderBrush = Brushes.Transparent;
                button.Cursor = Cursors.Hand;
            }
            else if (kind == ToolbarKind.DangerGhost)
            {
                button.Foreground = Bad;
                button.Background = Brushes.Transparent;
                button.BorderBrush = Brushes.Transparent;
                button.Cursor = Cursors.Hand;
            }
            else
            {
                button.Foreground = ToolbarButtonText;
                button.Background = ToolbarButton;
                button.BorderBrush = ToolbarButtonBorder;
                button.Cursor = Cursors.Hand;
            }

            if (kind != ToolbarKind.Disabled)
            {
                Brush hoverBackground = ToolbarButtonHover;
                Brush hoverBorder = null;
                Brush hoverText = null;

                if (kind == ToolbarKind.Primary) hoverBackground = ToolbarPrimaryHover;
                else if (kind == ToolbarKind.Danger) hoverBackground = ToolbarDangerHover;
                else if (kind == ToolbarKind.Ghost)
                {
                    hoverBackground = ToolbarGhostHover;
                    hoverBorder = ToolbarGhostBorder;
                    hoverText = Text;
                }
                else if (kind == ToolbarKind.DangerGhost)
                {
                    hoverBackground = ToolbarDangerGhostHover;
                    hoverBorder = ToolbarDangerGhostBorder;
                    hoverText = ToolbarDangerGhostText;
                }

                AttachHover(button, hoverBackground, hoverBorder, hoverText);
            }

            return button;
        }

        private static ControlTemplate ToolbarButtonTemplate(ToolbarKind kind)
        {
            FrameworkElementFactory shell = new FrameworkElementFactory(typeof(Border));
            shell.Name = "shell";
            shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            shell.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Border.BackgroundProperty));
            shell.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            shell.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            shell.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = shell;

            if (kind != ToolbarKind.Disabled)
            {
                Trigger press = new Trigger();
                press.Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty;
                press.Value = true;
                press.Setters.Add(new Setter(UIElement.OpacityProperty, 0.84, "shell"));
                template.Triggers.Add(press);
            }

            return template;
        }

        private static ControlTemplate ButtonTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Border.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;

            Trigger press = new Trigger();
            press.Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty;
            press.Value = true;
            press.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82, "shell"));
            template.Triggers.Add(press);

            Trigger off = new Trigger();
            off.Property = UIElement.IsEnabledProperty;
            off.Value = false;
            off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "shell"));
            template.Triggers.Add(off);

            return template;
        }

        // Hover is wired in code instead of a template trigger. WPF seals a
        // template the first time it is applied and freezes every brush used by
        // its setters; a frozen shared brush then throws when the theme changes.
        private sealed class HoverRest
        {
            public Brush Background;
            public Brush Border;
            public Brush Foreground;
        }

        private static readonly ConditionalWeakTable<Button, HoverRest> HoverRests =
            new ConditionalWeakTable<Button, HoverRest>();

        private static void AttachHover(Button button, Brush hoverBackground,
            Brush hoverBorder, Brush hoverText)
        {
            if (button == null) return;

            HoverRest rest = new HoverRest();
            rest.Background = button.Background;
            rest.Border = button.BorderBrush;
            rest.Foreground = button.Foreground;
            HoverRests.Remove(button);
            HoverRests.Add(button, rest);

            button.MouseEnter += delegate
            {
                if (!button.IsEnabled) return;

                // Pick up any colour chosen after the button was created.
                rest.Background = button.Background;
                rest.Border = button.BorderBrush;
                rest.Foreground = button.Foreground;

                if (hoverBackground != null) button.Background = hoverBackground;
                if (hoverBorder != null) button.BorderBrush = hoverBorder;
                if (hoverText != null) button.Foreground = hoverText;
            };

            button.MouseLeave += delegate
            {
                button.Background = rest.Background;
                button.BorderBrush = rest.Border;
                button.Foreground = rest.Foreground;
            };
        }

        // Lets a button whose base colour changes (the dim-level selector)
        // keep the correct colour after the pointer leaves it.
        public static void SetButtonBase(Button button, Brush background,
            Brush border, Brush foreground)
        {
            if (button == null) return;

            button.Background = background;
            button.BorderBrush = border;
            button.Foreground = foreground;

            HoverRest rest;
            if (HoverRests.TryGetValue(button, out rest))
            {
                rest.Background = background;
                rest.Border = border;
                rest.Foreground = foreground;
            }
        }

        public static TextBox MakeField(string placeholder)
        {
            FieldBox box = new FieldBox(placeholder);
            box.FontFamily = Ui;
            box.FontSize = 12.5;
            box.Foreground = Text;
            box.Background = PanelAlt;
            box.BorderBrush = Line;
            box.BorderThickness = new Thickness(1);
            box.Padding = new Thickness(9, 7, 9, 7);
            box.CaretBrush = Text;
            box.SelectionBrush = Text;
            box.SelectionTextBrush = Back;
            box.ToolTip = placeholder;
            Skin(box);
            return box;
        }

        // Stock WPF fields flash the system accent on focus; the skin keeps the
        // border in-house: line grey at rest, white when focused.
        public static Style FieldStyle()
        {
            FrameworkElementFactory shell = new FrameworkElementFactory(typeof(Border));
            shell.Name = "shell";
            shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            shell.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Control.BackgroundProperty));
            shell.SetValue(Border.BorderBrushProperty,
                new TemplateBindingExtension(Control.BorderBrushProperty));
            shell.SetValue(Border.BorderThicknessProperty,
                new TemplateBindingExtension(Control.BorderThicknessProperty));
            shell.SetValue(Border.PaddingProperty,
                new TemplateBindingExtension(Control.PaddingProperty));

            FrameworkElementFactory host = new FrameworkElementFactory(typeof(ScrollViewer));
            host.Name = "PART_ContentHost";
            host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,
                new TemplateBindingExtension(ScrollViewer.HorizontalScrollBarVisibilityProperty));
            host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,
                new TemplateBindingExtension(ScrollViewer.VerticalScrollBarVisibilityProperty));
            shell.AppendChild(host);

            ControlTemplate template = new ControlTemplate(typeof(TextBox));
            template.VisualTree = shell;

            Trigger focus = new Trigger();
            focus.Property = UIElement.IsKeyboardFocusWithinProperty;
            focus.Value = true;
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Text, "shell"));
            template.Triggers.Add(focus);

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, Muted, "shell"));
            template.Triggers.Add(hover);

            Style style = new Style(typeof(TextBox));
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        public static Style CheckStyle()
        {
            FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
            root.SetValue(FrameworkElement.WidthProperty, 16.0);
            root.SetValue(FrameworkElement.HeightProperty, 16.0);

            FrameworkElementFactory plate = new FrameworkElementFactory(typeof(Border));
            plate.Name = "plate";
            plate.SetValue(Border.CornerRadiusProperty, new CornerRadius(3.5));
            plate.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Control.BackgroundProperty));
            plate.SetValue(Border.BorderBrushProperty,
                new TemplateBindingExtension(Control.BorderBrushProperty));
            plate.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            root.AppendChild(plate);

            FrameworkElementFactory tick = new FrameworkElementFactory(typeof(Path));
            tick.Name = "tick";
            tick.SetValue(Path.DataProperty, Geometry.Parse("M3 8 L6.2 11.2 L12.5 4.6"));
            tick.SetValue(Shape.StrokeProperty, Text);
            tick.SetValue(Shape.StrokeThicknessProperty, 1.8);
            tick.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
            tick.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
            tick.SetValue(UIElement.OpacityProperty, 0.0);
            tick.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            tick.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            root.AppendChild(tick);

            ControlTemplate template = new ControlTemplate(typeof(CheckBox));
            template.VisualTree = root;

            Trigger on = new Trigger();
            on.Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty;
            on.Value = true;
            on.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "tick"));
            template.Triggers.Add(on);

            Style style = new Style(typeof(CheckBox));
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        public static void Skin(TextBox box)
        {
            if (box == null) return;
            box.Style = FieldStyle();
            box.FocusVisualStyle = null;
        }

        public static void Skin(CheckBox box)
        {
            if (box == null) return;
            box.Style = CheckStyle();
            box.FocusVisualStyle = null;
            box.Cursor = Cursors.Hand;

            // The check state paints the control directly. Using these shared
            // brushes in a template trigger would freeze them.
            box.Checked += delegate { PaintCheck(box); };
            box.Unchecked += delegate { PaintCheck(box); };
            box.MouseEnter += delegate
            {
                if (box.IsChecked != true) box.BorderBrush = Muted;
            };
            box.MouseLeave += delegate { PaintCheck(box); };
            PaintCheck(box);
        }

        private static void PaintCheck(CheckBox box)
        {
            bool on = box.IsChecked == true;
            box.Background = on ? (Brush)ToolbarPrimary : PanelAlt;
            box.BorderBrush = on ? (Brush)ToolbarPrimary : Line;
        }

        public static Path Icon(string data, double size, Brush fill)
        {
            Path path = new Path();
            path.Data = Geometry.Parse(data);
            path.Fill = fill;
            path.Stretch = Stretch.Uniform;
            path.Width = size;
            path.Height = size;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.IsHitTestVisible = false;
            return path;
        }

        public static ComboBox MakeCombo(params string[] items)
        {
            ComboBox box = new ComboBox();
            box.Background = PanelAlt;
            box.Foreground = Text;
            box.BorderBrush = Line;
            box.BorderThickness = new Thickness(1);
            box.FontFamily = Ui;
            box.FontSize = 12.5;
            box.Padding = new Thickness(7, 5, 7, 5);
            box.MinHeight = 30;
            box.VerticalContentAlignment = VerticalAlignment.Center;

            for (int i = 0; i < items.Length; i++) box.Items.Add(items[i]);

            box.ItemContainerStyle = (Style)System.Windows.Markup.XamlReader.Parse(ComboItemStyle);
            box.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(ComboTemplate);

            if (items.Length > 0) box.SelectedIndex = 0;
            return box;
        }

        // The stock ComboBox template ignores Background on the Aero theme, so
        // the whole chrome is replaced: dark field, dark popup, green selection.
        private const string ComboTemplate =
            "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
            "                 TargetType='ComboBox'>" +
            "  <Grid>" +
            "    <ToggleButton Focusable='False' ClickMode='Press'" +
            "                  IsChecked='{Binding IsDropDownOpen, Mode=TwoWay," +
            "                             RelativeSource={RelativeSource TemplatedParent}}'>" +
            "      <ToggleButton.Template>" +
            "        <ControlTemplate TargetType='ToggleButton'>" +
            "          <Border Background='#141518' BorderBrush='#24262B' BorderThickness='1'" +
            "                  CornerRadius='4'>" +
            "            <Grid>" +
            "              <Grid.ColumnDefinitions>" +
            "                <ColumnDefinition Width='*'/>" +
            "                <ColumnDefinition Width='20'/>" +
            "              </Grid.ColumnDefinitions>" +
            "              <ContentPresenter Grid.Column='0' Margin='9,0,0,0'" +
            "                                VerticalAlignment='Center'" +
            "                                Content='{Binding SelectionBoxItem," +
            "                                         RelativeSource={RelativeSource AncestorType=ComboBox}}'" +
            "                                ContentTemplate='{Binding SelectionBoxItemTemplate," +
            "                                                 RelativeSource={RelativeSource AncestorType=ComboBox}}'/>" +
            "              <Path Grid.Column='1' Data='M0 0 L4 4 L8 0' Stroke='#8A8F98'" +
            "                    StrokeThickness='1.4' VerticalAlignment='Center'" +
            "                    HorizontalAlignment='Center'/>" +
            "            </Grid>" +
            "          </Border>" +
            "        </ControlTemplate>" +
            "      </ToggleButton.Template>" +
            "    </ToggleButton>" +
            "    <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom'" +
            "           AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>" +
            "      <Border Background='#0B0C0E' BorderBrush='#24262B' BorderThickness='1'" +
            "              CornerRadius='4' Margin='0,2,0,0'" +
            "              MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'>" +
            "        <ScrollViewer MaxHeight='240'>" +
            "          <StackPanel IsItemsHost='True'/>" +
            "        </ScrollViewer>" +
            "      </Border>" +
            "    </Popup>" +
            "  </Grid>" +
            "</ControlTemplate>";

        private const string ComboItemStyle =
            "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
            "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
            "       TargetType='ComboBoxItem'>" +
            "  <Setter Property='Foreground' Value='#F2F3F5'/>" +
            "  <Setter Property='Background' Value='Transparent'/>" +
            "  <Setter Property='Padding' Value='9,6'/>" +
            "  <Setter Property='Template'>" +
            "    <Setter.Value>" +
            "      <ControlTemplate TargetType='ComboBoxItem'>" +
            "        <Border x:Name='shell' Background='{TemplateBinding Background}'" +
            "                Padding='{TemplateBinding Padding}'>" +
            "          <ContentPresenter/>" +
            "        </Border>" +
            "        <ControlTemplate.Triggers>" +
            "          <Trigger Property='IsMouseOver' Value='True'>" +
            "            <Setter TargetName='shell' Property='Background' Value='#1E2025'/>" +
            "          </Trigger>" +
            "          <Trigger Property='IsSelected' Value='True'>" +
            "            <Setter TargetName='shell' Property='Background' Value='#2A2C30'/>" +
            "          </Trigger>" +
            "        </ControlTemplate.Triggers>" +
            "      </ControlTemplate>" +
            "    </Setter.Value>" +
            "  </Setter>" +
            "</Style>";

        public static Border Dot(Brush colour, double size)
        {
            Border dot = new Border();
            dot.Width = size;
            dot.Height = size;
            dot.CornerRadius = new CornerRadius(size / 2);
            dot.Background = colour;
            dot.VerticalAlignment = VerticalAlignment.Center;
            return dot;
        }

        public static Border Chip(string text, Brush colour)
        {
            Border chip = new Border();
            chip.Background = new SolidColorBrush(Color.FromArgb(30,
                ((SolidColorBrush)colour).Color.R,
                ((SolidColorBrush)colour).Color.G,
                ((SolidColorBrush)colour).Color.B));
            chip.BorderBrush = colour;
            chip.BorderThickness = new Thickness(1);
            chip.CornerRadius = new CornerRadius(4);
            chip.Padding = new Thickness(6, 1, 6, 1);
            chip.Child = Label(text, 10, colour, FontWeights.SemiBold);
            return chip;
        }

        public static StackPanel Row(params UIElement[] children)
        {
            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            for (int i = 0; i < children.Length; i++) row.Children.Add(children[i]);
            return row;
        }

        public static Border Divider()
        {
            Border line = new Border();
            line.Height = 1;
            line.Background = Line;
            return line;
        }
    }

    // Slide switch used by auto-reapply.
    internal sealed class ToggleSwitch : Grid
    {
        private readonly Border _track;
        private readonly Border _thumb;
        private bool _on;

        public event Action Changed;

        public ToggleSwitch(bool initial)
        {
            Width = 44;
            Height = 24;
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;

            _track = new Border();
            _track.CornerRadius = new CornerRadius(12);
            _track.BorderThickness = new Thickness(1);
            Children.Add(_track);

            _thumb = new Border();
            _thumb.Width = 16;
            _thumb.Height = 16;
            _thumb.CornerRadius = new CornerRadius(8);
            _thumb.HorizontalAlignment = HorizontalAlignment.Left;
            _thumb.VerticalAlignment = VerticalAlignment.Center;
            _thumb.Margin = new Thickness(4, 0, 0, 0);
            Children.Add(_thumb);

            _on = initial;
            Paint();

            MouseLeftButtonUp += delegate
            {
                _on = !_on;
                Paint();
                if (Changed != null) Changed();
            };
        }

        public bool IsOn
        {
            get { return _on; }
            set
            {
                if (_on == value) return;
                _on = value;
                Paint();
            }
        }

        private void Paint()
        {
            _track.Background = _on ? Palette.Accent : Palette.PanelAlt;
            _track.BorderBrush = _on ? Palette.Accent : Palette.Line;
            _thumb.Background = _on ? Palette.Back : Palette.Muted;
            _thumb.Margin = new Thickness(_on ? 24 : 4, 0, 0, 0);
        }
    }

    // TextBox with a real watermark. A tooltip alone is not enough: an empty
    // field on a dark panel reads as a dead control. The hint is drawn in an
    // adorner because the TextBox template paints its own background above
    // OnRender output.
    internal sealed class FieldBox : TextBox
    {
        private readonly string _hint;
        private HintAdorner _adorner;

        public FieldBox(string hint)
        {
            _hint = hint ?? string.Empty;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            IsVisibleChanged += delegate { PaintHint(); };
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_hint.Length == 0 || _adorner != null) return;

            AdornerLayer layer = AdornerLayer.GetAdornerLayer(this);
            if (layer == null) return;

            _adorner = new HintAdorner(this, _hint);
            layer.Add(_adorner);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (_adorner == null) return;
            AdornerLayer layer = AdornerLayer.GetAdornerLayer(this);
            if (layer != null) layer.Remove(_adorner);
            _adorner = null;
        }

        protected override void OnTextChanged(TextChangedEventArgs e)
        {
            base.OnTextChanged(e);
            PaintHint();
        }

        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnGotKeyboardFocus(e);
            PaintHint();
        }

        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnLostKeyboardFocus(e);
            PaintHint();
        }

        private void PaintHint()
        {
            if (_adorner != null) _adorner.InvalidateVisual();
        }
    }

    internal sealed class HintAdorner : Adorner
    {
        private readonly string _hint;

        public HintAdorner(UIElement adorned, string hint) : base(adorned)
        {
            _hint = hint;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext dc)
        {
            TextBox box = AdornedElement as TextBox;
            if (box == null) return;
            if (!box.IsVisible) return;
            if (box.Text.Length != 0 || box.IsKeyboardFocused) return;

            FormattedText text = new FormattedText(
                _hint,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(box.FontFamily, box.FontStyle, box.FontWeight, box.FontStretch),
                box.FontSize,
                Palette.Muted,
                VisualTreeHelper.GetDpi(box).PixelsPerDip);

            text.MaxTextWidth = Math.Max(0, box.ActualWidth - box.Padding.Left - box.Padding.Right - 6);
            text.MaxLineCount = 1;
            text.Trimming = TextTrimming.CharacterEllipsis;

            double y = (box.ActualHeight - text.Height) / 2;
            if (y < box.Padding.Top) y = box.Padding.Top;

            dc.DrawText(text, new Point(box.Padding.Left + 1, y));
        }
    }
}
