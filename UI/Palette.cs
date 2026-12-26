// Palette and control factories. Code-only WPF: no XAML files in the build.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using BRStrap.Core;
using Path = System.Windows.Shapes.Path;

namespace BRStrap.UI
{
    internal static class Palette
    {
        // When true, disables non-essential UI animations/effects to reduce CPU/GPU
        // usage in the strap itself (performance mode).
        public static bool PerformanceMode { get; set; }

        // Endless decorative animations (card sheens, live-dot pulses) keep WPF's
        // render thread busy on every frame. They are paused while the window is
        // not active/minimized so the app costs ~0% CPU in the background, and
        // they are rebuilt on every page rebuild so the list never grows stale.
        private static readonly List<ClockController> LoopControllers = new List<ClockController>();
        // Clocks owned by the permanent window chrome (ambient aurora, cursor
        // halo). ResetLoops leaves them alone, but they still pause with the
        // rest of the decorative motion when the window is in the background.
        private static readonly List<ClockController> PinnedLoops = new List<ClockController>();
        private static bool _loopsPaused;

        // Radial glows built from AccentGlow. They are refreshed in place when
        // the accent changes, so a live theme edit repaints every hero band.
        private static readonly List<RadialGradientBrush> GlowBrushes = new List<RadialGradientBrush>();
        // Window-level ambience (behind every page) never gets rebuilt, so
        // its glows live in a second list that ResetLoops leaves alone.
        private static readonly List<RadialGradientBrush> PinnedGlows = new List<RadialGradientBrush>();
        // Aurora glows (the theme's complementary colour) get their own list
        // so a live accent change repaints them too.
        private static readonly List<RadialGradientBrush> AuroraGlows = new List<RadialGradientBrush>();
        private static readonly List<RadialGradientBrush> EffectAltGlows = new List<RadialGradientBrush>();

        public static void ResetLoops()
        {
            // Keep the paused flag: a page rebuild while the window is in the
            // background must not restart the decorative loops.
            LoopControllers.Clear();
            GlowBrushes.Clear();
        }

        public static void SetLoopsPaused(bool paused)
        {
            if (_loopsPaused == paused) return;
            _loopsPaused = paused;
            SetControllersPaused(LoopControllers, paused);
            SetControllersPaused(PinnedLoops, paused);
        }

        private static void SetControllersPaused(List<ClockController> controllers, bool paused)
        {
            for (int i = 0; i < controllers.Count; i++)
            {
                try
                {
                    if (paused) controllers[i].Pause();
                    else controllers[i].Resume();
                }
                catch (Exception) { }
            }
        }

        // Same as ApplyLoopClock, but registered for the lifetime of the
        // window so ResetLoops never drops the pause handle.
        public static void ApplyPinnedClock(DependencyObject target, DependencyProperty property,
            AnimationTimeline animation)
        {
            ApplyControllableClock(target, property, animation);
        }

        // Applies a clock that the caller can later stop (for optional
        // ambience effects that can be switched off without rebuilding the
        // window). Returns null when the target cannot animate.
        public static ClockController ApplyControllableClock(DependencyObject target,
            DependencyProperty property, AnimationTimeline animation)
        {
            if (target == null || property == null || animation == null) return null;
            IAnimatable animatable = target as IAnimatable;
            if (animatable == null) return null;

            AnimationClock clock = animation.CreateClock();
            animatable.ApplyAnimationClock(property, clock);
            ClockController controller = clock.Controller;
            if (controller == null) return null;
            PinnedLoops.Add(controller);
            if (_loopsPaused) controller.Pause();
            return controller;
        }

        // Stops and forgets a controller returned by ApplyControllableClock.
        public static void ReleasePinnedClock(ClockController controller)
        {
            if (controller == null) return;
            PinnedLoops.Remove(controller);
            try { controller.Stop(); }
            catch (Exception) { }
        }

        public static bool LoopsPaused { get { return _loopsPaused; } }

        public static void ApplyLoopClock(DependencyObject target, DependencyProperty property,
            AnimationTimeline animation)
        {
            if (target == null || property == null || animation == null) return;
            IAnimatable animatable = target as IAnimatable;
            if (animatable == null) return;

            AnimationClock clock = animation.CreateClock();
            animatable.ApplyAnimationClock(property, clock);
            ClockController controller = clock.Controller;
            if (controller == null) return;
            LoopControllers.Add(controller);
            if (_loopsPaused) controller.Pause();
        }

        // The three surfaces below are mutable because the glass mode changes
        // their alpha at runtime. Dialogs keep OpaqueBack so they never turn
        // see-through when the main window is using the Windows glass effect.
        public static readonly SolidColorBrush Back = Mutable("#05060A");
        public static readonly SolidColorBrush Panel = Mutable("#0D1017");
        public static readonly SolidColorBrush PanelAlt = Mutable("#161A24");
        public static readonly SolidColorBrush OpaqueBack = Mutable("#05060A");
        public static readonly SolidColorBrush Line = Mutable("#232938");
        public static readonly SolidColorBrush LineSoft = Mutable("#1A1F2C");
        public static readonly SolidColorBrush Text = Mutable("#F4F6FB");
        // Secondary copy is one step brighter than the old #8A8F98 so hints,
        // captions and timestamps clear WCAG AA on every dark surface.
        public static readonly SolidColorBrush TextSoft = Mutable("#CDD3DF");
        public static readonly SolidColorBrush Muted = Mutable("#929CB0");
        // Translucent scrim used by chips/pills over heroes and previews.
        public static readonly SolidColorBrush Scrim = Mutable("#AA05060A");
        public static readonly SolidColorBrush Accent = Mutable("#4A8CFF");
        public static readonly SolidColorBrush AccentDim = Mutable("#152A4D");
        // Accent tuned for text/icons drawn on the base surface or AccentDim:
        // darkened on light shells, lightened on dark ones so it always reads.
        public static readonly SolidColorBrush AccentInk = Mutable("#4A8CFF");
        // Deep accent tile behind the white BR mark images; stays dark on
        // every surface so the logo keeps its contrast.
        public static readonly SolidColorBrush BrandTile = Mutable("#13213B");
        public static readonly SolidColorBrush AccentHover = Mutable("#6BA1FF");
        // Same colour as the accent, used at low opacity by the hero glows so
        // a theme change repaints the existing bands without a page rebuild.
        public static readonly SolidColorBrush AccentGlow = Mutable("#4A8CFF");
        // Colours used by the optional ambience (aurora, particles, pointer
        // halo). EffectColor is the user's pick (or the accent's paired hue);
        // EffectAlt is its companion shade for the two-tone aurora. Both are
        // refreshed in place, so changing them repaints the live window.
        public static readonly SolidColorBrush EffectColor = Mutable("#B851F8");
        public static readonly SolidColorBrush EffectAlt = Mutable("#4A8CFF");
        // Top bar and title bar. Opaque normally; slightly translucent under
        // glass so the window chrome reads as the same material as the shell.
        public static readonly SolidColorBrush Chrome = Mutable("#05060A");
        private static bool _effectsCustom;
        private static bool _secondaryCustom;
        private static bool _surfaceCustom;
        private static bool _glassOn;
        private static int _glassIntensity = 1;
        private static Color _accentColor = Color.FromRgb(0x4A, 0x8C, 0xFF);
        private static Color _surfaceColor = Color.FromRgb(5, 6, 10);
        public static readonly SolidColorBrush Warn = Mutable("#C9CDD3");
        public static readonly SolidColorBrush Bad = Mutable("#E08585");
        public static readonly SolidColorBrush Good = Mutable("#5FD08A");
        // Tinted tile behind the success tick; follows the surface like AccentDim.
        public static readonly SolidColorBrush GoodDim = Mutable("#12251A");
        public static readonly SolidColorBrush Amber = Mutable("#E0B15C");
        // Roblox brand accent, kept fixed regardless of the user's theme so
        // the platform logo and update surfaces stay recognizable.
        public static readonly Brush RobloxBlue = Frozen("#3156FF");

        // Toolbar strip used by the BRstrap shell.
        public static readonly Brush ToolbarPanel = Frozen("#282B30");
        public static readonly SolidColorBrush ToolbarButton = Mutable("#30343A");
        public static readonly SolidColorBrush ToolbarButtonBorder = Mutable("#3B3F46");
        public static readonly SolidColorBrush ToolbarButtonHover = Mutable("#3A3E45");
        public static readonly SolidColorBrush ToolbarButtonText = Mutable("#E8EAEE");
        public static readonly SolidColorBrush ToolbarPrimary = Mutable("#4A8CFF");
        public static readonly SolidColorBrush ToolbarPrimaryHover = Mutable("#6BA1FF");
        public static readonly SolidColorBrush ToolbarPrimaryText = Mutable("#050506");
        public static readonly Brush ToolbarDanger = Frozen("#4A2226");
        public static readonly Brush ToolbarDangerHover = Frozen("#5C2A2F");
        public static readonly Brush ToolbarDangerBorder = Frozen("#7A363C");
        public static readonly Brush ToolbarDangerText = Frozen("#FFD9D9");
        public static readonly SolidColorBrush ToolbarDisabled = Mutable("#2C2F35");
        public static readonly SolidColorBrush ToolbarDisabledText = Mutable("#9AA2AE");
        public static readonly SolidColorBrush ToolbarGhostText = Mutable("#C6CBD3");
        public static readonly SolidColorBrush ToolbarGhostHover = Mutable("#17191D");
        public static readonly SolidColorBrush ToolbarGhostBorder = Mutable("#2B2E34");
        public static readonly Brush ToolbarDangerGhostHover = Frozen("#221417");
        public static readonly Brush ToolbarDangerGhostBorder = Frozen("#4A2A2E");
        public static readonly Brush ToolbarDangerGhostText = Frozen("#F0A3A3");

        // Neutral buttons and the primary text colour follow the theme too.
        public static readonly SolidColorBrush ButtonSecondary = Mutable("#161A24");
        public static readonly SolidColorBrush ButtonSecondaryHover = Mutable("#202636");
        public static readonly SolidColorBrush PrimaryButtonText = Mutable("#050608");

        // Navigation selection: a blue-tinted block instead of the plain grey
        // hover state.
        public static readonly SolidColorBrush NavActive = Mutable("#162B4F");
        public static readonly SolidColorBrush NavActiveText = Mutable("#DCE8FF");
        public static readonly SolidColorBrush NavHover = Mutable("#141A26");
        // Off track of slide switches: darker than the card on dark bases and
        // darker than the card on light bases too, so the pill stays visible.
        public static readonly SolidColorBrush ToggleTrack = Mutable("#161A24");

        // Segoe UI has even lining figures, so versions and counters do not
        // bounce up and down like they did with Corbel. Bahnschrift ships with
        // Windows 10/11 and gives page titles and stat numbers their own voice.
        public static readonly FontFamily Ui =
            new FontFamily("Segoe UI Variable Text, Segoe UI, Arial");
        public static readonly FontFamily Mono = new FontFamily("Consolas");
        public static readonly FontFamily Display =
            new FontFamily("Bahnschrift, Segoe UI Variable Display, Segoe UI, Arial");

        // Nothing in the UI should render smaller than this. The old 8.5-9.5
        // captions were technically crisp but too small to read comfortably.
        public const double MinLabelSize = 10.0;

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
            "      <Border Background='#303A52' CornerRadius='4'/>" +
            "    </ControlTemplate>" +
            "    <ControlTemplate x:Key='PageTemplate' TargetType='RepeatButton'>" +
            "      <Border Background='Transparent'/>" +
            "    </ControlTemplate>" +
            "  </Style.Resources>" +
            "  <Setter Property='Width' Value='10'/>" +
            "  <Setter Property='Background' Value='Transparent'/>" +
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
                Back, Panel, PanelAlt, Chrome, OpaqueBack,
                Line, LineSoft, Text, TextSoft, Muted, Scrim,
                Accent, AccentDim, AccentInk, BrandTile, AccentHover, AccentGlow,
                EffectColor, EffectAlt,
                ToolbarButton, ToolbarButtonBorder, ToolbarButtonHover,
                ToolbarButtonText, ToolbarDisabled, ToolbarDisabledText,
                ToolbarGhostText, ToolbarGhostHover, ToolbarGhostBorder,
                ToolbarPrimary, ToolbarPrimaryHover, ToolbarPrimaryText,
                ButtonSecondary, ButtonSecondaryHover, PrimaryButtonText,
                NavHover, NavActive, NavActiveText, ToggleTrack, GoodDim,
                Warn, Bad, Good, Amber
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

            _accentColor = color;
            RepaintAccent();
        }

        public static void ResetAccent()
        {
            _accentColor = Hex("#4A8CFF");
            RepaintAccent();
        }

        // Recomputes every accent-derived brush from the current accent and
        // surface colours, so changing the base colour keeps dims/nav in sync.
        private static void RepaintAccent()
        {
            Color color = _accentColor;
            SetColor(Accent, color);
            SetColor(AccentGlow, color);
            SetColor(ToolbarPrimary, color);
            Color hover = Lighten(color, 0.16);
            SetColor(AccentHover, hover);
            SetColor(ToolbarPrimaryHover, hover);

            // Tinted accent blocks follow the base: deep jewel blocks on dark
            // shells, soft pastel washes on light ones, with an accent ink
            // tuned to stay legible on top of whichever wins.
            bool dark = IsDarkSurface(_surfaceColor);
            Color dim = Mix(color, _surfaceColor, dark ? 0.80 : 0.78);
            SetColor(AccentDim, dim);
            SetColor(BrandTile, Mix(color, Hex("#050608"), 0.78));
            SetColor(NavActive, Mix(color, _surfaceColor, dark ? 0.82 : 0.72));
            if (dark)
            {
                SetColor(NavActiveText, Mix(color, Colors.White, 0.70));
                SetColor(AccentInk, EnsureContrast(color, _surfaceColor, 4.5, true));
            }
            else
            {
                Color ink = EnsureContrast(color, dim, 4.5, false);
                SetColor(NavActiveText, ink);
                SetColor(AccentInk, ink);
            }

            Color text = ContrastText(color);
            SetColor(ToolbarPrimaryText, text);
            SetColor(PrimaryButtonText, text);
            if (!_effectsCustom) SetDefaultEffects(color);
            RepaintGlows();
        }

        public static void ApplySecondary(string hex)
        {
            Color color;
            if (!TryParseColor(hex, out color))
            {
                ResetSecondary();
                return;
            }

            _secondaryCustom = true;
            ApplySecondaryColor(color);
        }

        public static void ResetSecondary()
        {
            _secondaryCustom = false;
            RepaintSecondaryDefault();
        }

        private static void ApplySecondaryColor(Color color)
        {
            SetColor(ButtonSecondary, color);
            SetColor(ButtonSecondaryHover, Lighten(color, 0.05));
            SetColor(ToolbarButton, Lighten(color, 0.06));
            SetColor(ToolbarButtonHover, Lighten(color, 0.11));
            SetColor(ToolbarButtonBorder, Lighten(color, 0.14));
        }

        private static void RepaintSecondaryDefault()
        {
            if (!_surfaceCustom)
            {
                // Exact stock colours: the default shell must look untouched.
                SetColor(ButtonSecondary, Hex("#161A24"));
                SetColor(ButtonSecondaryHover, Lighten(Hex("#161A24"), 0.06));
                SetColor(ToolbarButton, Hex("#30343A"));
                SetColor(ToolbarButtonHover, Hex("#3A3E45"));
                SetColor(ToolbarButtonBorder, Hex("#3B3F46"));
                return;
            }
            Color color = Lighten(_surfaceColor, 0.07);
            SetColor(ButtonSecondary, color);
            SetColor(ButtonSecondaryHover, Lighten(_surfaceColor, 0.12));
            SetColor(ToolbarButton, Lighten(_surfaceColor, 0.085));
            SetColor(ToolbarButtonHover, Lighten(_surfaceColor, 0.135));
            SetColor(ToolbarButtonBorder, Lighten(_surfaceColor, 0.19));
        }

        public static bool IsEffectsColorCustom { get { return _effectsCustom; } }

        public static Color EffectsColor { get { return EffectColor.Color; } }

        // Empty/invalid input restores the accent-paired default. A valid
        // #RRGGBB drives the aurora, particles and pointer halo directly.
        public static void ApplyEffectsColor(string hex)
        {
            Color color;
            if (!TryParseColor(hex, out color))
            {
                ResetEffectsColor();
                return;
            }
            _effectsCustom = true;
            SetColor(EffectColor, color);
            SetColor(EffectAlt, ShiftHue(color, 105.0, 0.62));
            RepaintGlows();
        }

        public static void ResetEffectsColor()
        {
            _effectsCustom = false;
            SetDefaultEffects(Accent.Color);
        }

        private static void SetDefaultEffects(Color accent)
        {
            SetColor(EffectColor, ShiftHue(accent, 105.0, 0.62));
            SetColor(EffectAlt, accent);
            RepaintGlows();
        }

        // Rotates a colour's hue and lifts it to a vivid, luminous shade that
        // reads well as a low-opacity glow behind the shell.
        private static Color ShiftHue(Color source, double degrees, double minLuminance)
        {
            double r = source.R / 255.0, g = source.G / 255.0, b = source.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double l = (max + min) / 2.0;
            double h = 0, s = 0;
            if (max > min)
            {
                double d = max - min;
                s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
                if (max == r) h = (g - b) / d + (g < b ? 6.0 : 0.0);
                else if (max == g) h = (b - r) / d + 2.0;
                else h = (r - g) / d + 4.0;
                h *= 60.0;
            }

            if (s < 0.18)
            {
                // Near-grey colours have no hue to rotate; keep a soft violet
                // so the aurora still reads as a distinct second colour.
                h = 288.0;
                s = 0.55;
            }
            else
            {
                s = Math.Min(1.0, Math.Max(0.60, s * 0.92));
            }

            h = (h + degrees) % 360.0;
            if (h < 0) h += 360.0;
            l = Math.Min(0.72, Math.Max(minLuminance, l));
            double c = (1 - Math.Abs(2 * l - 1)) * s;
            double hp = h / 60.0;
            double x = c * (1 - Math.Abs(hp % 2 - 1));
            double m = l - c / 2;
            double rr = 0, gg = 0, bb = 0;
            if (hp < 1) { rr = c; gg = x; }
            else if (hp < 2) { rr = x; gg = c; }
            else if (hp < 3) { gg = c; bb = x; }
            else if (hp < 4) { gg = x; bb = c; }
            else if (hp < 5) { rr = x; bb = c; }
            else { rr = c; bb = x; }

            return Color.FromRgb(
                (byte)Math.Round((rr + m) * 255),
                (byte)Math.Round((gg + m) * 255),
                (byte)Math.Round((bb + m) * 255));
        }

        // The glass option keeps the text opaque and only lowers the alpha of
        // the large surfaces. The shell itself stays a single tinted layer (the
        // window chrome is transparent while glass is on) so the app behind
        // stays clearly visible; cards and nested panels keep their own, lighter
        // translucency for readability. Intensity: 0 = suave, 1 = equilibrada,
        // 2 = intensa.
        public static void ApplyGlass(bool glass)
        {
            ApplyGlass(glass, 1);
        }

        public static void ApplyGlass(bool glass, int intensity)
        {
            _glassOn = glass;
            _glassIntensity = Math.Max(0, Math.Min(2, intensity));
            RepaintSurface();
        }

        public static bool IsSurfaceColorCustom { get { return _surfaceCustom; } }

        public static Color SurfaceColor { get { return _surfaceColor; } }

        // Empty/invalid input restores the stock black shell; a valid #RRGGBB
        // recolours the whole base (window, cards, nested panels, chrome),
        // keeping text readable and glass alphas intact.
        public static void ApplySurface(string hex)
        {
            Color color;
            if (!TryParseColor(hex, out color) ||
                color == Color.FromRgb(5, 6, 10))
            {
                ResetSurface();
                return;
            }
            _surfaceCustom = true;
            _surfaceColor = color;
            RepaintSurface();
            if (!_secondaryCustom) RepaintSecondaryDefault();
            RepaintAccent();
        }

        public static void ResetSurface()
        {
            _surfaceCustom = false;
            _surfaceColor = Color.FromRgb(5, 6, 10);
            RepaintSurface();
            if (!_secondaryCustom) RepaintSecondaryDefault();
            RepaintAccent();
        }

        private static Color WithAlpha(Color color, byte alpha)
        {
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        private static void RepaintSurface()
        {
            Color baseColor = _surfaceColor;

            byte aBack = 255, aPanel = 255, aPanelAlt = 255, aChrome = 255;
            if (_glassOn)
            {
                if (_glassIntensity == 0) { aBack = 0xB8; aPanel = 0xE6; aPanelAlt = 0xF2; aChrome = 0xE0; }
                else if (_glassIntensity == 2) { aBack = 0x52; aPanel = 0x7A; aPanelAlt = 0x9E; aChrome = 0x99; }
                else { aBack = 0x80; aPanel = 0xB8; aPanelAlt = 0xD4; aChrome = 0xC4; }
            }

            bool dark = IsDarkSurface(baseColor);
            Color panel, panelAlt, line, lineSoft, navHover, scrim, toggleTrack;
            Color ink, soft, muted, goodDim;
            Color good, bad, warn, amber;
            Color ghostText, disabled, disabledText, ghostHover, ghostBorder;
            if (!_surfaceCustom)
            {
                // Stock shell: use the hand-tuned original colours verbatim so
                // the default black theme does not drift by a single channel.
                panel = Hex("#0D1017");
                panelAlt = Hex("#161A24");
                line = Hex("#232938");
                lineSoft = Hex("#1A1F2C");
                navHover = Hex("#141A26");
                scrim = Hex("#05060A");
                toggleTrack = panelAlt;
                goodDim = Hex("#12251A");
                ink = Hex("#F4F6FB");
                soft = Hex("#CDD3DF");
                muted = Hex("#929CB0");
                good = Hex("#5FD08A");
                bad = Hex("#E08585");
                warn = Hex("#C9CDD3");
                amber = Hex("#E0B15C");
                ghostText = Hex("#C6CBD3");
                disabled = Hex("#2C2F35");
                disabledText = Hex("#9AA2AE");
                ghostHover = Hex("#17191D");
                ghostBorder = Hex("#2B2E34");
            }
            else
            {
                panel = Lighten(baseColor, 0.035);
                panelAlt = Lighten(baseColor, 0.075);
                line = Lighten(baseColor, 0.15);
                lineSoft = Lighten(baseColor, 0.10);
                navHover = Lighten(baseColor, 0.065);
                scrim = Mix(baseColor, panel, 0.45);
                ink = dark ? Hex("#F4F6FB") : Hex("#0B0E14");
                toggleTrack = dark ? panelAlt : Mix(baseColor, ink, 0.14);
                // Secondary copy is nudged just enough to keep AA readability
                // even on mid-tone bases (saturated colours, greys).
                soft = EnsureContrast(Mix(ink, baseColor, 0.22), panelAlt, 7.0, dark);
                muted = EnsureContrast(Mix(ink, baseColor, 0.45), panelAlt, 4.5, dark);
                // Status tones start from the stock pair and are nudged until
                // they clear AA against the chosen base (saturated mids need it).
                good = EnsureContrast(dark ? Hex("#5FD08A") : Hex("#0E8A4A"), panelAlt, 4.5, dark);
                bad = EnsureContrast(dark ? Hex("#E08585") : Hex("#B92B34"), panelAlt, 4.5, dark);
                warn = EnsureContrast(dark ? Hex("#C9CDD3") : Hex("#55606F"), panelAlt, 4.5, dark);
                amber = EnsureContrast(dark ? Hex("#E0B15C") : Hex("#8A5A00"), panelAlt, 4.5, dark);
                goodDim = Mix(good, baseColor, dark ? 0.80 : 0.84);
                ghostText = Mix(ink, baseColor, 0.12);
                disabled = Lighten(baseColor, 0.09);
                disabledText = Mix(ink, baseColor, 0.50);
                ghostHover = Lighten(baseColor, 0.07);
                ghostBorder = Lighten(baseColor, 0.17);
            }

            SetColor(Back, WithAlpha(baseColor, aBack));
            SetColor(Chrome, WithAlpha(baseColor, aChrome));
            SetColor(Panel, WithAlpha(panel, aPanel));
            SetColor(PanelAlt, WithAlpha(panelAlt, aPanelAlt));
            SetColor(ToggleTrack, WithAlpha(toggleTrack, aPanelAlt));
            SetColor(OpaqueBack, baseColor);
            SetColor(Line, line);
            SetColor(LineSoft, lineSoft);
            SetColor(NavHover, navHover);
            SetColor(Scrim, WithAlpha(scrim, 0xAA));

            SetColor(Text, ink);
            SetColor(TextSoft, soft);
            SetColor(Muted, muted);

            // Status colours and legacy toolbar labels follow the base so they
            // stay legible on light and coloured shells alike.
            SetColor(Good, good);
            SetColor(GoodDim, goodDim);
            SetColor(Bad, bad);
            SetColor(Warn, warn);
            SetColor(Amber, amber);
            SetColor(ToolbarGhostText, ghostText);
            SetColor(ToolbarButtonText, ink);
            SetColor(ToolbarDisabled, disabled);
            SetColor(ToolbarDisabledText, disabledText);
            SetColor(ToolbarGhostHover, ghostHover);
            SetColor(ToolbarGhostBorder, ghostBorder);
        }

        // 120 sits where white and near-black ink have roughly equal contrast
        // (luminance ~0.18), so the flip happens at the true midpoint instead
        // of leaving washed-out greys/mid tones on white text.
        private static bool IsDarkSurface(Color color)
        {
            return (color.R * 0.299 + color.G * 0.587 + color.B * 0.114) < 120;
        }

        private static Color BackColor { get { return _surfaceColor; } }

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

        // Nudges a colour towards white (lighten=true) or black until it clears
        // the requested contrast ratio against the backing surface.
        private static Color EnsureContrast(Color color, Color background, double ratio, bool lighten)
        {
            Color target = lighten ? Colors.White : Colors.Black;
            if (ContrastRatio(color, background) >= ratio) return color;
            Color best = color;
            for (int step = 1; step <= 20; step++)
            {
                Color candidate = Mix(color, target, step / 20.0);
                best = candidate;
                if (ContrastRatio(candidate, background) >= ratio) break;
            }
            return best;
        }

        // WCAG relative luminance, used to pick whichever button label ink
        // (near-black or near-white) has the stronger contrast against the
        // accent the user picked. Light accents get dark text, dark accents
        // get white text, and mid tones go to whichever side wins.
        private static double RelativeLuminance(Color color)
        {
            return 0.2126 * LinearChannel(color.R) +
                   0.7152 * LinearChannel(color.G) +
                   0.0722 * LinearChannel(color.B);
        }

        private static double LinearChannel(byte channel)
        {
            double c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        public static double ContrastRatio(Color a, Color b)
        {
            double la = RelativeLuminance(a);
            double lb = RelativeLuminance(b);
            double hi = Math.Max(la, lb);
            double lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        private static Color ContrastText(Color background)
        {
            Color dark = Hex("#050506");
            Color light = Hex("#F7FAFF");
            return ContrastRatio(background, dark) >= ContrastRatio(background, light)
                ? dark : light;
        }

        public static BitmapImage LoadImageBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return null;
            try
            {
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

        // Official tilted-square Roblox mark drawn as a punch-out vector so it
        // stays sharp at any DPI and never needs an external asset.
        public static Grid RobloxLogo(double size, Brush fill)
        {
            Grid host = new Grid();
            host.Width = size;
            host.Height = size;
            host.HorizontalAlignment = HorizontalAlignment.Center;
            host.VerticalAlignment = VerticalAlignment.Center;

            CombinedGeometry mark = new CombinedGeometry(
                GeometryCombineMode.Exclude,
                Geometry.Parse("M5.4,3 H18.6 A2.4,2.4 0 0 1 21,5.4 V18.6 A2.4,2.4 0 0 1 18.6,21 " +
                    "H5.4 A2.4,2.4 0 0 1 3,18.6 V5.4 A2.4,2.4 0 0 1 5.4,3 Z"),
                Geometry.Parse("M8.8,8.8 H15.2 V15.2 H8.8 Z"));

            Path path = new Path();
            path.Data = mark;
            path.Fill = fill;
            path.Stretch = Stretch.Uniform;
            path.Width = size * 0.82;
            path.Height = size * 0.82;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.RenderTransformOrigin = new Point(0.5, 0.5);
            path.RenderTransform = new RotateTransform(-8);
            host.Children.Add(path);
            return host;
        }

        // Brand tile used behind the logo: a quiet blue gradient instead of
        // the flat grey square of generic feature icons.
        public static Brush RobloxSurface()
        {
            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new Point(0, 0);
            brush.EndPoint = new Point(1, 1);
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x4B, 0x70, 0xFF), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x23, 0x3F, 0xD6), 1));
            brush.Freeze();
            return brush;
        }

        public static TextBlock Label(string text, double size, Brush colour, FontWeight weight)
        {
            TextBlock block = new TextBlock();
            block.Text = text;
            // Every label goes through here, so the readability floor lives
            // here instead of being repeated at each call site.
            block.FontSize = size < MinLabelSize ? MinLabelSize : size;
            block.Foreground = colour;
            block.FontWeight = weight;
            block.FontFamily = Ui;
            block.VerticalAlignment = VerticalAlignment.Center;
            TextOptions.SetTextFormattingMode(block, TextFormattingMode.Display);
            return block;
        }

        public static TextBlock MonoLabel(string text, double size, Brush colour)
        {
            TextBlock block = Label(text, size, colour, FontWeights.Normal);
            block.FontFamily = Mono;
            return block;
        }

        private static readonly Brush EdgeSheen = BuildEdgeSheen();

        // Hairline highlight along the top edge of a card. It gives the flat
        // dark surface a glass-like rim without any bitmap effect.
        private static Brush BuildEdgeSheen()
        {
            LinearGradientBrush sheen = new LinearGradientBrush();
            sheen.StartPoint = new Point(0, 0.5);
            sheen.EndPoint = new Point(1, 0.5);
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(44, 255, 255, 255), 0.18));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(60, 255, 255, 255), 0.5));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(44, 255, 255, 255), 0.82));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            sheen.Freeze();
            return sheen;
        }

        public static Border Card(UIElement child)
        {
            return Card(child, new Thickness(16, 14, 16, 15));
        }

        public static Border Card(UIElement child, Thickness padding)
        {
            Border border = new Border();
            border.Background = Panel;
            border.BorderBrush = Line;
            border.BorderThickness = new Thickness(1);
            border.CornerRadius = new CornerRadius(14);

            if (PerformanceMode)
            {
                border.Padding = padding;
                border.Child = child;
                return border;
            }

            Grid shell = new Grid();
            Border edge = new Border();
            edge.Height = 1;
            edge.VerticalAlignment = VerticalAlignment.Top;
            edge.Margin = new Thickness(12, 0, 12, 0);
            edge.Background = EdgeSheen;
            edge.IsHitTestVisible = false;
            shell.Children.Add(edge);

            Border content = new Border();
            content.Padding = padding;
            content.Child = child;
            shell.Children.Add(content);

            border.Child = shell;
            return border;
        }

        // Rounded surface used by the newer pages: same rim, slightly roomier
        // padding so tables and toolbars breathe.
        public static Border SurfaceCard(UIElement child)
        {
            return SurfaceCard(child, new Thickness(18, 16, 18, 16));
        }

        public static Border SurfaceCard(UIElement child, Thickness padding)
        {
            return Card(child, padding);
        }

        // ---------- shared page chrome + motion ----------

        // Gradient band behind page headers; follows the base surface so a
        // recoloured shell keeps its hero cards in the same family.
        public static Brush HeroWash()
        {
            LinearGradientBrush wash = new LinearGradientBrush();
            wash.StartPoint = new Point(0, 0.5);
            wash.EndPoint = new Point(1, 0.5);
            Color high = Lighten(_surfaceColor, 0.05);
            Color mid = Lighten(_surfaceColor, 0.028);
            Color low = Lighten(_surfaceColor, 0.015);
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(252, high.R, high.G, high.B), 0));
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(240, mid.R, mid.G, mid.B), 0.5));
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(218, low.R, low.G, low.B), 1));
            wash.Freeze();
            return wash;
        }

        // Radial accent glow painted behind hero content. Soft edges come from
        // the gradient itself, so no bitmap effect is involved.
        public static Brush Glow(double opacity)
        {
            RadialGradientBrush glow = MakeGlow(opacity, 0.5, 0.5, 0.5, 0.5, AccentGlow.Color);
            GlowBrushes.Add(glow);
            return glow;
        }

        // Glow anchored anywhere inside a surface (relative 0..1 coordinates).
        public static Brush AnchoredGlow(double opacity, double cx, double cy,
            double rx, double ry)
        {
            RadialGradientBrush glow = MakeGlow(opacity, cx, cy, rx, ry, AccentGlow.Color);
            GlowBrushes.Add(glow);
            return glow;
        }

        // --- window-level ambience brushes (never rebuilt, always repainted) ---

        public static Brush PinnedAccentGlow(double opacity)
        {
            RadialGradientBrush glow = MakeGlow(opacity, 0.5, 0.5, 0.5, 0.5, AccentGlow.Color);
            PinnedGlows.Add(glow);
            return glow;
        }

        // Effect-colour glow: EffectColor on primary effect layers, EffectAlt
        // on their companion layer. Both repaint when the effect colour changes.
        public static Brush PinnedAuroraGlow(double opacity)
        {
            RadialGradientBrush glow = MakeGlow(opacity, 0.5, 0.5, 0.5, 0.5, EffectColor.Color);
            AuroraGlows.Add(glow);
            return glow;
        }

        public static Brush PinnedEffectAltGlow(double opacity)
        {
            RadialGradientBrush glow = MakeGlow(opacity, 0.5, 0.5, 0.5, 0.5, EffectAlt.Color);
            EffectAltGlows.Add(glow);
            return glow;
        }

        // Star-pale glow for the glass mock-up's inner highlights.
        // Vertical fade laid over the custom strap background. A little
        // darker at the top (behind the title/top bars) and at the bottom,
        // clearing the middle so the picture stays readable through the
        // translucent cards. opacity 0 leaves the image untouched.
        public static Brush BackdropShade(double opacity)
        {
            if (opacity < 0) opacity = 0;
            if (opacity > 1) opacity = 1;
            Color baseColor = Color.FromRgb(5, 6, 10);
            LinearGradientBrush shade = new LinearGradientBrush();
            shade.StartPoint = new Point(0.5, 0);
            shade.EndPoint = new Point(0.5, 1);
            shade.GradientStops.Add(new GradientStop(
                Color.FromArgb((byte)Math.Round(255 * Math.Min(1.0, opacity * 1.18)),
                    baseColor.R, baseColor.G, baseColor.B), 0));
            shade.GradientStops.Add(new GradientStop(
                Color.FromArgb((byte)Math.Round(255 * opacity * 0.86),
                    baseColor.R, baseColor.G, baseColor.B), 0.46));
            shade.GradientStops.Add(new GradientStop(
                Color.FromArgb((byte)Math.Round(255 * Math.Min(1.0, opacity * 1.14)),
                    baseColor.R, baseColor.G, baseColor.B), 1));
            shade.Freeze();
            return shade;
        }

        public static Brush SoftGlow(Color colour, double opacity)
        {
            return MakeGlow(opacity, 0.5, 0.5, 0.5, 0.5, colour);
        }

        private static RadialGradientBrush MakeGlow(double opacity, double cx, double cy,
            double rx, double ry, Color c)
        {
            if (opacity < 0) opacity = 0;
            if (opacity > 1) opacity = 1;
            RadialGradientBrush glow = new RadialGradientBrush();
            glow.Center = new Point(cx, cy);
            glow.GradientOrigin = new Point(cx, cy);
            glow.RadiusX = rx;
            glow.RadiusY = ry;
            glow.GradientStops.Add(new GradientStop(
                Color.FromArgb((byte)Math.Round(255 * opacity), c.R, c.G, c.B), 0));
            glow.GradientStops.Add(new GradientStop(
                Color.FromArgb((byte)Math.Round(255 * opacity * 0.38), c.R, c.G, c.B), 0.5));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
            return glow;
        }

        private static void RepaintGlows()
        {
            Color accent = AccentGlow.Color;
            for (int i = 0; i < GlowBrushes.Count; i++) RepaintGlow(GlowBrushes[i], accent);
            for (int i = 0; i < PinnedGlows.Count; i++) RepaintGlow(PinnedGlows[i], accent);
            Color effect = EffectColor.Color;
            for (int i = 0; i < AuroraGlows.Count; i++) RepaintGlow(AuroraGlows[i], effect);
            Color alt = EffectAlt.Color;
            for (int i = 0; i < EffectAltGlows.Count; i++) RepaintGlow(EffectAltGlows[i], alt);
        }

        private static void RepaintGlow(RadialGradientBrush glow, Color c)
        {
            if (glow == null || glow.GradientStops.Count < 3) return;
            byte a = glow.GradientStops[0].Color.A;
            byte b = glow.GradientStops[1].Color.A;
            glow.GradientStops[0].Color = Color.FromArgb(a, c.R, c.G, c.B);
            glow.GradientStops[1].Color = Color.FromArgb(b, c.R, c.G, c.B);
            glow.GradientStops[2].Color = Color.FromArgb(0, c.R, c.G, c.B);
        }

        // Two overlapping glows on the right side of a hero band: a wide cool
        // wash plus a tighter core. Painted as border backgrounds so they
        // follow the rounded corners and never affect the band's layout.
        private static Grid HeroAmbient()
        {
            Grid layer = new Grid();
            layer.IsHitTestVisible = false;

            Border wide = new Border();
            wide.CornerRadius = new CornerRadius(18);
            wide.Background = AnchoredGlow(0.38, 0.88, 0.45, 0.58, 1.05);
            layer.Children.Add(wide);

            Border core = new Border();
            core.CornerRadius = new CornerRadius(18);
            core.Background = AnchoredGlow(0.24, 0.88, 0.45, 0.30, 0.62);
            layer.Children.Add(core);

            return layer;
        }

        // Small accent tick that sits above every card heading.
        public static Border Tick()
        {
            Border tick = new Border();
            tick.Width = 22;
            tick.Height = 2;
            tick.CornerRadius = new CornerRadius(1);
            tick.Background = Accent;
            tick.HorizontalAlignment = HorizontalAlignment.Left;
            tick.Margin = new Thickness(0, 0, 0, 9);
            return tick;
        }

        // Rounded icon square. Used by the page hero bands and card headers.
        public static Border IconBox(string data, double size, double iconSize,
            Brush background, Brush foreground, bool outline = false)
        {
            Border box = new Border();
            box.Width = size;
            box.Height = size;
            box.CornerRadius = new CornerRadius(size * 0.29);
            box.Background = background;
            box.Child = outline
                ? (UIElement)LineIcon(data, iconSize, foreground, Math.Max(1.2, iconSize * 0.095))
                : Icon(data, iconSize, foreground);
            return box;
        }

        // Translucent status pill with a coloured dot, used on page headers.
        public static Border Pill(string text, Brush dotColour, bool pulse)
        {
            Border pill = new Border();
            pill.Background = Scrim;
            pill.BorderBrush = Line;
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(11, 4, 13, 4);
            pill.VerticalAlignment = VerticalAlignment.Center;

            StackPanel line = new StackPanel();
            line.Orientation = Orientation.Horizontal;
            line.VerticalAlignment = VerticalAlignment.Center;

            if (dotColour != null)
            {
                Border dot = Dot(dotColour, 6);
                dot.Margin = new Thickness(0, 0, 7, 0);
                line.Children.Add(dot);
                if (pulse) Pulse(dot, 0.35, 1.0);
            }
            line.Children.Add(Label(text, 10.5, Text, FontWeights.Normal));
            pill.Child = line;
            return pill;
        }

        // Standard page header: gradient band, 40px icon tile, display title
        // and an optional right-hand action/status element.
        public static Border Hero(string title, string subtitle, string iconData,
            UIElement right, int index, bool outline = false)
        {
            Border hero = new Border();
            hero.Margin = new Thickness(0, 0, 0, 14);
            hero.Padding = new Thickness(20, 17, 20, 17);
            hero.CornerRadius = new CornerRadius(18);
            hero.BorderThickness = new Thickness(1);
            hero.BorderBrush = Line;
            hero.Background = HeroWash();

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Grid (Auto + Star) instead of a horizontal StackPanel: the words
            // column then gets a real width, so long subtitles wrap instead
            // of being chopped off at the right-hand actions in vertical
            // layout, and the title ellipsis actually has a boundary.
            Grid left = new Grid();
            left.VerticalAlignment = VerticalAlignment.Center;
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            Border markBox = IconBox(iconData, 40, 19, AccentDim, AccentInk, outline);
            markBox.CornerRadius = new CornerRadius(11);
            markBox.BorderBrush = Line;
            markBox.BorderThickness = new Thickness(1);
            markBox.Margin = new Thickness(0, 0, 12, 0);
            markBox.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(markBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(0, 0, 12, 0);

            TextBlock titleBlock = Label(title, 25, Text, FontWeights.Bold);
            titleBlock.FontFamily = Display;
            titleBlock.TextTrimming = TextTrimming.CharacterEllipsis;
            words.Children.Add(titleBlock);

            TextBlock sub = Label(subtitle, 11.5, Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            sub.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(sub);
            Grid.SetColumn(words, 1);
            left.Children.Add(words);
            header.Children.Add(left);

            if (right != null)
            {
                FrameworkElement rightElement = right as FrameworkElement;
                if (rightElement != null)
                    rightElement.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(right, 1);
                header.Children.Add(right);
            }

            // A soft top rim matches the one on cards.
            Border edge = new Border();
            edge.Height = 1;
            edge.VerticalAlignment = VerticalAlignment.Top;
            edge.Margin = new Thickness(14, 0, 14, 0);
            edge.Background = EdgeSheen;
            edge.IsHitTestVisible = false;
            Grid shell = new Grid();
            shell.Children.Add(HeroAmbient());
            shell.Children.Add(edge);

            // Padding moves inside so the glow and the rim can span the full
            // rounded band while the content keeps its inset.
            Border pad = new Border();
            pad.Padding = hero.Padding;
            pad.Child = header;
            hero.Padding = new Thickness(0);

            Grid content = new Grid();
            content.Margin = new Thickness(0, 1, 0, 0);
            content.Children.Add(pad);
            if (!PerformanceMode)
                content.Children.Add(ShineOverlay((index * 650) % 5800, 5800, 1300, 18, 22, true));
            shell.Children.Add(content);
            hero.Child = shell;
            return hero;
        }

        // Adds the glow + periodic light sweep to an existing hand-built hero
        // band (the dashboard header has its own layout).
        public static void AddHeroSheen(Border hero, int index)
        {
            if (hero == null) return;
            UIElement child = hero.Child;
            if (child == null) return;
            hero.Child = null;

            Border pad = new Border();
            pad.Padding = hero.Padding;
            pad.Child = child;
            hero.Padding = new Thickness(0);

            Grid content = new Grid();
            content.Children.Add(HeroAmbient());
            content.Children.Add(pad);
            if (!PerformanceMode)
                content.Children.Add(ShineOverlay((index * 650) % 5800, 5800, 1300,
                    hero.CornerRadius.TopLeft, 22, true));
            hero.Child = content;
        }

        // Shared card heading: accent tick, 24px icon tile, optional hint and
        // right-hand action area.
        public static StackPanel CardHead(string icon, string title, string hint, UIElement right,
            bool outline = false)
        {
            TextBlock hintBlock = null;
            if (!string.IsNullOrEmpty(hint))
                hintBlock = Label(hint, 10.5, Muted, FontWeights.Normal);
            return CardHead(icon, title, hintBlock, right, outline);
        }

        public static StackPanel CardHead(string icon, string title, TextBlock hintBlock, UIElement right,
            bool outline = false)
        {
            StackPanel wrapper = new StackPanel();

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Grid instead of a horizontal StackPanel so the hint gets the
            // remaining width and can actually wrap in narrow windows.
            Grid left = new Grid();
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            Border iconBox = IconBox(icon, 28, 14, AccentDim, AccentInk, outline);
            iconBox.CornerRadius = new CornerRadius(8);
            iconBox.Margin = new Thickness(0, 0, 11, 0);
            iconBox.VerticalAlignment = VerticalAlignment.Top;
            left.Children.Add(iconBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(Label(title, 11.5, Text, FontWeights.SemiBold));

            if (hintBlock != null)
            {
                hintBlock.Margin = new Thickness(0, 2, 0, 0);
                hintBlock.TextWrapping = TextWrapping.Wrap;
                words.Children.Add(hintBlock);
            }
            Grid.SetColumn(words, 1);
            left.Children.Add(words);
            row.Children.Add(left);

            if (right != null)
            {
                FrameworkElement rightElement = right as FrameworkElement;
                if (rightElement != null)
                {
                    rightElement.VerticalAlignment = VerticalAlignment.Center;
                    // Keep a gutter between wrapped header text and a right-side
                    // pill/hint so the two can never touch in narrow windows.
                    Thickness margin = rightElement.Margin;
                    rightElement.Margin = new Thickness(margin.Left + 12, margin.Top,
                        margin.Right, margin.Bottom);
                }
                Grid.SetColumn(right, 1);
                row.Children.Add(right);
            }

            wrapper.Children.Add(row);
            return wrapper;
        }

        // Wraps a card in a non-interactive light sweep. The wrapper inherits
        // the card margin so callers do not need to change their layout.
        public static Grid WithShine(Border card, int index, int total)
        {
            Grid wrapper = new Grid();
            if (card == null) return wrapper;

            wrapper.Margin = card.Margin;
            card.Margin = new Thickness(0);
            int cycle = Math.Max(1, total) * 1320;
            wrapper.Children.Add(card);
            if (!PerformanceMode)
                wrapper.Children.Add(ShineOverlay(index * 1320, cycle, 850, card.CornerRadius.TopLeft, 34, true));
            return wrapper;
        }

        public static Grid ShineOverlay(int beginMs, int cycleMs, int sweepMs,
            double radius, byte alpha, bool diagonal)
        {
            GradientStop lead = new GradientStop(Color.FromArgb(0, 255, 255, 255), -0.25);
            GradientStop core = new GradientStop(Color.FromArgb(alpha, 255, 255, 255), -0.08);
            GradientStop tail = new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.09);

            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new Point(0, 0);
            brush.EndPoint = new Point(1, diagonal ? 1 : 0);
            brush.GradientStops.Add(lead);
            brush.GradientStops.Add(core);
            brush.GradientStops.Add(tail);

            Border band = new Border();
            band.Background = brush;
            band.IsHitTestVisible = false;

            Grid overlay = new Grid();
            overlay.IsHitTestVisible = false;
            overlay.Children.Add(band);
            overlay.SizeChanged += delegate
            {
                overlay.Clip = new RectangleGeometry(
                    new Rect(0, 0, overlay.ActualWidth, overlay.ActualHeight), radius, radius);
            };

            int cycle = Math.Max(1, cycleMs);
            int sweep = Math.Min(Math.Max(1, sweepMs), cycle);
            SweepStop(lead, beginMs, cycle, sweep, -0.25, 1.25);
            SweepStop(core, beginMs, cycle, sweep, -0.08, 1.42);
            SweepStop(tail, beginMs, cycle, sweep, 0.09, 1.59);
            return overlay;
        }

        private static void SweepStop(GradientStop stop, int begin, int cycle, int sweepMs,
            double from, double to)
        {
            if (PerformanceMode) return;
            DoubleAnimationUsingKeyFrames animation = new DoubleAnimationUsingKeyFrames();
            animation.BeginTime = TimeSpan.FromMilliseconds(begin);
            animation.Duration = new Duration(TimeSpan.FromMilliseconds(cycle));
            animation.RepeatBehavior = RepeatBehavior.Forever;
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(from,
                KeyTime.FromTimeSpan(TimeSpan.Zero)));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(to,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(sweepMs)),
                new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(to,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(cycle))));
            ApplyLoopClock(stop, GradientStop.OffsetProperty, animation);
        }

        public static void Animate(DependencyObject target, DependencyProperty property,
            double to, int milliseconds)
        {
            if (target == null || property == null) return;
            if (PerformanceMode) return;
            IAnimatable animatable = target as IAnimatable;
            if (animatable == null) return;
            DoubleAnimation change = new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds));
            change.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            animatable.BeginAnimation(property, change);
        }

        public static void AnimateColor(SolidColorBrush brush, Color to, int milliseconds)
        {
            if (brush == null) return;
            ColorAnimation change = new ColorAnimation(to, TimeSpan.FromMilliseconds(milliseconds));
            change.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            brush.BeginAnimation(SolidColorBrush.ColorProperty, change);
        }

        // Subtle scale on pointer-over for swatches, icon tiles and nav items.
        public static void AttachScaleHover(UIElement element, double toScale)
        {
            FrameworkElement fe = element as FrameworkElement;
            if (fe == null) return;
            if (PerformanceMode) return;
            ScaleTransform scale = new ScaleTransform(1, 1);
            fe.RenderTransformOrigin = new Point(0.5, 0.5);
            fe.RenderTransform = scale;
            fe.MouseEnter += delegate
            {
                if (PerformanceMode) return;
                Animate(scale, ScaleTransform.ScaleXProperty, toScale, 120);
                Animate(scale, ScaleTransform.ScaleYProperty, toScale, 120);
            };
            fe.MouseLeave += delegate
            {
                if (PerformanceMode) { scale.ScaleX = 1; scale.ScaleY = 1; return; }
                Animate(scale, ScaleTransform.ScaleXProperty, 1, 160);
                Animate(scale, ScaleTransform.ScaleYProperty, 1, 160);
            };
        }

        // Soft vertical lift plus accent border when a card or row is hovered.
        public static void AttachHoverLift(Border card, double lift)
        {
            if (card == null) return;
            if (PerformanceMode) return;
            Brush rest = card.BorderBrush;
            TranslateTransform move = new TranslateTransform(0, 0);
            card.RenderTransform = move;
            card.MouseEnter += delegate
            {
                card.BorderBrush = Accent;
                if (PerformanceMode) return;
                Animate(move, TranslateTransform.YProperty, lift, 130);
            };
            card.MouseLeave += delegate
            {
                card.BorderBrush = rest;
                if (PerformanceMode) { move.Y = 0; return; }
                Animate(move, TranslateTransform.YProperty, 0, 170);
            };
        }

        // Endless gentle ping for live indicators.
        public static void Pulse(Border dot, double minOpacity, double maxOpacity)
        {
            if (dot == null) return;
            if (PerformanceMode) { dot.Opacity = maxOpacity; return; }
            ScaleTransform scale = new ScaleTransform(1, 1);
            dot.RenderTransformOrigin = new Point(0.5, 0.5);
            dot.RenderTransform = scale;

            DoubleAnimation opacity = new DoubleAnimation(minOpacity, maxOpacity,
                TimeSpan.FromMilliseconds(900));
            opacity.AutoReverse = true;
            opacity.RepeatBehavior = RepeatBehavior.Forever;
            opacity.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            ApplyLoopClock(dot, UIElement.OpacityProperty, opacity);

            DoubleAnimation grow = new DoubleAnimation(0.82, 1.18,
                TimeSpan.FromMilliseconds(900));
            grow.AutoReverse = true;
            grow.RepeatBehavior = RepeatBehavior.Forever;
            grow.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            ApplyLoopClock(scale, ScaleTransform.ScaleXProperty, grow);
            ApplyLoopClock(scale, ScaleTransform.ScaleYProperty, grow);
        }

        // Three-step fade + slide used whenever the shell swaps pages. Setting
        // the start values, laying the incoming page out, and only then starting
        // the clocks keeps a page visited for the first time from burning part
        // of the animation while WPF is still building/measuring it (which made
        // the first visible frame jump straight into a later fade stage).
        public static void PrepareEntrance(FrameworkElement element, double fromY)
        {
            if (element == null) return;
            if (PerformanceMode) { CancelEntrance(element); return; }

            // Drop the previous entrance's holding clocks first; otherwise the
            // old animation keeps overriding Opacity/RenderTransform with its
            // finished values and the new entrance starts from the wrong pose.
            element.BeginAnimation(UIElement.OpacityProperty, null);
            TranslateTransform slide = element.RenderTransform as TranslateTransform;
            if (slide == null)
            {
                slide = new TranslateTransform(0, fromY);
                element.RenderTransform = slide;
            }
            else
            {
                slide.BeginAnimation(TranslateTransform.YProperty, null);
                slide.Y = fromY;
            }
            element.Opacity = 0;
        }

        public static void BeginEntrance(FrameworkElement element, double fromY, int milliseconds)
        {
            if (element == null) return;
            if (PerformanceMode) { CancelEntrance(element); return; }
            TranslateTransform slide = element.RenderTransform as TranslateTransform;
            if (slide == null) return;

            DoubleAnimation fade = new DoubleAnimation(0, 1,
                TimeSpan.FromMilliseconds(milliseconds));
            fade.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            element.BeginAnimation(UIElement.OpacityProperty, fade);

            DoubleAnimation move = new DoubleAnimation(fromY, 0,
                TimeSpan.FromMilliseconds(milliseconds));
            move.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            slide.BeginAnimation(TranslateTransform.YProperty, move);
        }

        // Leaves the element in its normal, fully visible resting pose with no
        // entrance clock attached (perf mode, window in the background/tests).
        public static void CancelEntrance(FrameworkElement element)
        {
            if (element == null) return;
            element.BeginAnimation(UIElement.OpacityProperty, null);
            TranslateTransform slide = element.RenderTransform as TranslateTransform;
            if (slide != null) slide.BeginAnimation(TranslateTransform.YProperty, null);
            element.Opacity = 1;
            element.RenderTransform = null;
        }

        public static Button MakeButton(string text, bool primary)
        {
            Brush baseBackground = primary ? (Brush)Accent : ButtonSecondary;
            Brush baseBorder = primary ? (Brush)Accent : Line;
            Brush baseForeground = primary ? (Brush)PrimaryButtonText : Text;
            Brush hoverBackground = primary ? (Brush)AccentHover : ButtonSecondaryHover;

            Button button = new Button();
            button.Content = text;
            button.FontFamily = Ui;
            button.FontSize = 12.5;
            button.FontWeight = FontWeights.SemiBold;
            button.Foreground = baseForeground;
            button.Background = baseBackground;
            button.BorderBrush = baseBorder;
            button.BorderThickness = new Thickness(1);
            button.Padding = new Thickness(14, 7, 14, 7);
            button.Margin = new Thickness(0, 0, 8, 0);
            button.Cursor = Cursors.Hand;
            button.Template = ButtonTemplate();
            HoverRest rest = AttachHover(button, hoverBackground, null, null);

            // Disabled buttons get a neutral, readable shell instead of a
            // faded accent (dark ink on dark blue was almost unreadable). The
            // handler updates the hover-rest state too, so MouseLeave cannot
            // put the enabled colours back while the button is still off.
            button.IsEnabledChanged += delegate
            {
                bool on = button.IsEnabled;
                Brush bg = on ? baseBackground : ToolbarDisabled;
                Brush border = on ? baseBorder : Line;
                Brush fg = on ? baseForeground : ToolbarDisabledText;
                rest.Background = bg;
                rest.Border = border;
                rest.Foreground = fg;
                rest.HoverBackground = on ? hoverBackground : null;
                button.Background = bg;
                button.BorderBrush = border;
                button.Foreground = fg;
                button.Cursor = on ? Cursors.Hand : Cursors.Arrow;
            };
            return button;
        }

        // Same button shell as MakeButton, with a leading vector glyph that
        // follows the button's foreground through hover/disabled states.
        public static Button MakeIconButton(string iconData, string text, bool primary)
        {
            Button button = MakeButton(text, primary);
            Grid row = new Grid();
            row.HorizontalAlignment = HorizontalAlignment.Center;
            row.VerticalAlignment = VerticalAlignment.Center;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Path glyph = Icon(iconData, 12, button.Foreground);
            glyph.Margin = new Thickness(0, 0, 7, 0);
            glyph.VerticalAlignment = VerticalAlignment.Center;
            glyph.IsHitTestVisible = false;
            BindingOperations.SetBinding(glyph, Shape.FillProperty, ForegroundBinding());
            row.Children.Add(glyph);

            TextBlock label = Label(text, button.FontSize, button.Foreground, button.FontWeight);
            label.IsHitTestVisible = false;
            BindingOperations.SetBinding(label, TextBlock.ForegroundProperty, ForegroundBinding());
            Grid.SetColumn(label, 1);
            row.Children.Add(label);

            button.Content = row;
            AutomationProperties.SetName(button, text);
            return button;
        }

        private static Binding ForegroundBinding()
        {
            Binding binding = new Binding("Foreground");
            binding.RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1);
            return binding;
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
            button.Padding = new Thickness(14, 7, 14, 7);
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
                button.ToolTip = Locale.L("Em breve", "Coming soon", "Próximamente");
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
                Brush baseBackground = button.Background;
                Brush baseBorder = button.BorderBrush;
                Brush baseForeground = button.Foreground;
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

                HoverRest rest = AttachHover(button, hoverBackground, hoverBorder, hoverText);

                // Toolbar buttons are disabled at runtime too (the add/import
                // buttons in preset mode), so they need the same neutral,
                // readable off state as MakeButton instead of a 0.45 fade.
                bool ghost = kind == ToolbarKind.Ghost || kind == ToolbarKind.DangerGhost;
                Brush offBackground = ghost ? Brushes.Transparent : ToolbarDisabled;
                Brush offBorder = ghost ? Brushes.Transparent : Line;
                button.IsEnabledChanged += delegate
                {
                    bool on = button.IsEnabled;
                    rest.Background = on ? baseBackground : offBackground;
                    rest.Border = on ? baseBorder : offBorder;
                    rest.Foreground = on ? baseForeground : ToolbarDisabledText;
                    rest.HoverBackground = on ? hoverBackground : null;
                    rest.HoverBorder = on ? hoverBorder : null;
                    rest.HoverForeground = on ? hoverText : null;
                    button.Background = rest.Background;
                    button.BorderBrush = rest.Border;
                    button.Foreground = rest.Foreground;
                    button.Cursor = on ? Cursors.Hand : Cursors.Arrow;
                };
            }

            return button;
        }

        private static ControlTemplate ToolbarButtonTemplate(ToolbarKind kind)
        {
            FrameworkElementFactory shell = new FrameworkElementFactory(typeof(Border));
            shell.Name = "shell";
            shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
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

                // Keyboard focus must stay visible on a dark shell. A fresh
                // brush keeps the template's frozen copy private.
                Trigger focus = new Trigger();
                focus.Property = UIElement.IsKeyboardFocusedProperty;
                focus.Value = true;
                focus.Setters.Add(new Setter(Border.BorderBrushProperty, FocusRing(), "shell"));
                focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "shell"));
                template.Triggers.Add(focus);
            }

            return template;
        }

        private static Brush FocusRing()
        {
            // Frozen on purpose: styles and templates may freeze their values.
            // A fresh ring is computed per built page from the current surface.
            SolidColorBrush brush = new SolidColorBrush(
                IsDarkSurface(_surfaceColor) ? Color.FromRgb(0xE8, 0xEE, 0xFF)
                    : Color.FromRgb(0x12, 0x17, 0x22));
            brush.Freeze();
            return brush;
        }

        private static Brush HoverRing()
        {
            SolidColorBrush brush = new SolidColorBrush(
                IsDarkSurface(_surfaceColor) ? Color.FromRgb(0x92, 0x9C, 0xB0)
                    : Color.FromRgb(0x55, 0x60, 0x6F));
            brush.Freeze();
            return brush;
        }

        private static Brush TickBrush()
        {
            SolidColorBrush brush = new SolidColorBrush(ContrastText(_accentColor));
            brush.Freeze();
            return brush;
        }

        private static ControlTemplate ButtonTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "shell";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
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

            // IsEnabled is handled in MakeButton: the shell swaps to neutral
            // colours instead of fading the accent into an unreadable state.
            Trigger focus = new Trigger();
            focus.Property = UIElement.IsKeyboardFocusedProperty;
            focus.Value = true;
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, FocusRing(), "shell"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "shell"));
            template.Triggers.Add(focus);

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
            public Brush HoverBackground;
            public Brush HoverBorder;
            public Brush HoverForeground;
        }

        private static readonly ConditionalWeakTable<Button, HoverRest> HoverRests =
            new ConditionalWeakTable<Button, HoverRest>();

        private static HoverRest AttachHover(Button button, Brush hoverBackground,
            Brush hoverBorder, Brush hoverText)
        {
            if (button == null) return null;

            HoverRest rest = new HoverRest();
            rest.Background = button.Background;
            rest.Border = button.BorderBrush;
            rest.Foreground = button.Foreground;
            rest.HoverBackground = hoverBackground;
            rest.HoverBorder = hoverBorder;
            rest.HoverForeground = hoverText;
            HoverRests.Remove(button);
            HoverRests.Add(button, rest);

            // A tiny scale on hover makes the flat buttons feel alive. The
            // transform does not affect layout, so rows never shift. Buttons
            // that already carry a transform are left alone.
            ScaleTransform scale = null;
            if (!PerformanceMode && (button.RenderTransform == null || button.RenderTransform.Value.IsIdentity))
            {
                scale = new ScaleTransform(1, 1);
                button.RenderTransform = scale;
                button.RenderTransformOrigin = new Point(0.5, 0.5);
            }

            button.MouseEnter += delegate
            {
                if (!button.IsEnabled) return;

                // Pick up any colour chosen after the button was created.
                rest.Background = button.Background;
                rest.Border = button.BorderBrush;
                rest.Foreground = button.Foreground;

                if (rest.HoverBackground != null) button.Background = rest.HoverBackground;
                if (rest.HoverBorder != null) button.BorderBrush = rest.HoverBorder;
                if (rest.HoverForeground != null) button.Foreground = rest.HoverForeground;
                if (scale != null) AnimateScale(scale, 1.03);
            };

            button.MouseLeave += delegate
            {
                button.Background = rest.Background;
                button.BorderBrush = rest.Border;
                button.Foreground = rest.Foreground;
                if (scale != null) AnimateScale(scale, 1.0);
            };

            return rest;
        }

        private static void AnimateScale(ScaleTransform scale, double value)
        {
            if (PerformanceMode) { scale.ScaleX = value; scale.ScaleY = value; return; }
            DoubleAnimation animation = new DoubleAnimation(value,
                TimeSpan.FromMilliseconds(120));
            animation.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
        }

        // Lets a button whose base colour changes (the dim-level selector)
        // keep the correct colour after the pointer leaves it.
        public static void SetButtonBase(Button button, Brush background,
            Brush border, Brush foreground)
        {
            SetButtonBase(button, background, border, foreground, null, null, null);
        }

        // Same as above, also updating the hover palette so a selected button
        // does not flash the secondary palette (and lose text contrast) when
        // hovered.
        public static void SetButtonBase(Button button, Brush background,
            Brush border, Brush foreground, Brush hoverBackground,
            Brush hoverBorder, Brush hoverForeground)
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
                if (hoverBackground != null) rest.HoverBackground = hoverBackground;
                if (hoverBorder != null) rest.HoverBorder = hoverBorder;
                if (hoverForeground != null) rest.HoverForeground = hoverForeground;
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
            box.Padding = new Thickness(11, 8, 11, 8);
            box.MinHeight = 38;
            box.VerticalContentAlignment = VerticalAlignment.Center;
            box.CaretBrush = Text;
            box.SelectionBrush = Accent;
            box.SelectionTextBrush = Text;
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
            shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            shell.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Control.BackgroundProperty));
            shell.SetValue(Border.BorderBrushProperty,
                new TemplateBindingExtension(Control.BorderBrushProperty));
            shell.SetValue(Border.BorderThicknessProperty,
                new TemplateBindingExtension(Control.BorderThicknessProperty));

            // TextBox already insets its content by Padding. Leaving Padding
            // off the border avoids doubling it and keeps the watermark and
            // the caret on the same origin.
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
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, FocusRing(), "shell"));
            template.Triggers.Add(focus);

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, HoverRing(), "shell"));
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
            tick.SetValue(Shape.StrokeProperty, TickBrush());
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

            // Space toggles the box; the ring around the plate shows where
            // the keyboard focus currently is.
            Trigger focus = new Trigger();
            focus.Property = UIElement.IsKeyboardFocusedProperty;
            focus.Value = true;
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, FocusRing(), "plate"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "plate"));
            template.Triggers.Add(focus);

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

        private static readonly ConditionalWeakTable<CheckBox, object> Skinned =
            new ConditionalWeakTable<CheckBox, object>();

        public static void Skin(CheckBox box)
        {
            if (box == null) return;

            object marker;
            if (Skinned.TryGetValue(box, out marker)) return;
            Skinned.Add(box, new object());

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

        // Skins every stock CheckBox inside a generated row. Virtualized lists
        // call this whenever containers are realized.
        public static void SkinTree(DependencyObject root)
        {
            if (root == null) return;

            CheckBox box = root as CheckBox;
            if (box != null) Skin(box);

            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
                SkinTree(VisualTreeHelper.GetChild(root, i));
        }

        public static void PaintCheck(CheckBox box)
        {
            if (box == null) return;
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

        // Line-art variant for paths whose strokes have no fill area (arrows,
        // clocks, documents): renders them with round caps so they stay crisp
        // at small sizes instead of collapsing into a sliver.
        public static Path LineIcon(string data, double size, Brush stroke, double thickness)
        {
            Path path = new Path();
            path.Data = Geometry.Parse(data);
            path.Fill = null;
            path.Stroke = stroke;
            path.StrokeThickness = thickness;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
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
            box.Padding = new Thickness(10, 6, 10, 6);
            box.MinHeight = 38;
            box.VerticalContentAlignment = VerticalAlignment.Center;

            for (int i = 0; i < items.Length; i++) box.Items.Add(items[i]);

            box.ItemContainerStyle = (Style)System.Windows.Markup.XamlReader.Parse(ComboItemStyle());
            box.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(ComboTemplate());

            if (items.Length > 0) box.SelectedIndex = 0;
            return box;
        }

        // The stock ComboBox template ignores Background on the Aero theme, so
        // the whole chrome is replaced: themed field, themed popup and accent
        // selection. The selected text lives in the ComboBox template itself,
        // where SelectionBoxItem resolves against the ComboBox.
        private static string ComboTemplate()
        {
            string arrow = ColorHex(Muted.Color);
            string popup = ColorHex(Lighten(_surfaceColor, 0.075));
            string popupBorder = ColorHex(Line.Color);
            string focus = ColorHex(Text.Color);
            return
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
                "                 TargetType='ComboBox'>" +
                "  <Grid>" +
                "    <Border x:Name='shell' Background='{TemplateBinding Background}'" +
                "            BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'" +
                "            CornerRadius='9'>" +
                "      <Grid>" +
                "        <Grid.ColumnDefinitions>" +
                "          <ColumnDefinition Width='*'/>" +
                "          <ColumnDefinition Width='24'/>" +
                "        </Grid.ColumnDefinitions>" +
                "        <ContentPresenter Grid.Column='0' Margin='10,0,0,0'" +
                "                          VerticalAlignment='Center'" +
                "                          Content='{Binding SelectionBoxItem," +
                "                                   RelativeSource={RelativeSource TemplatedParent}}'" +
                "                          ContentTemplate='{Binding SelectionBoxItemTemplate," +
                "                                           RelativeSource={RelativeSource TemplatedParent}}'/>" +
                "        <Path Grid.Column='1' Data='M0 0 L4 4 L8 0' Stroke='" + arrow + "'" +
                "              StrokeThickness='1.4' VerticalAlignment='Center'" +
                "              HorizontalAlignment='Center'/>" +
                "      </Grid>" +
                "    </Border>" +
                "    <Border x:Name='hover' Background='#FFFFFF' Opacity='0' CornerRadius='9'" +
                "            IsHitTestVisible='False'/>" +
                "    <ToggleButton Focusable='False' ClickMode='Press'" +
                "                  IsChecked='{Binding IsDropDownOpen, Mode=TwoWay," +
                "                             RelativeSource={RelativeSource TemplatedParent}}'>" +
                "      <ToggleButton.Template>" +
                "        <ControlTemplate TargetType='ToggleButton'>" +
                "          <Border Background='Transparent'/>" +
                "        </ControlTemplate>" +
                "      </ToggleButton.Template>" +
                "    </ToggleButton>" +
                "    <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom'" +
                "           AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>" +
                "      <Border Background='" + popup + "' BorderBrush='" + popupBorder + "' BorderThickness='1'" +
                "              CornerRadius='10' Margin='0,4,0,0' Padding='0,4'" +
                "              MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'>" +
                "        <ScrollViewer MaxHeight='240'>" +
                "          <StackPanel IsItemsHost='True'/>" +
                "        </ScrollViewer>" +
                "      </Border>" +
                "    </Popup>" +
                "  </Grid>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='hover' Property='Opacity' Value='0.045'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsKeyboardFocusWithin' Value='True'>" +
                "      <Setter TargetName='shell' Property='BorderBrush' Value='" + focus + "'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsEnabled' Value='False'>" +
                "      <Setter Property='Opacity' Value='0.5'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
        }

        private static string ComboItemStyle()
        {
            string ink = ColorHex(Text.Color);
            string hover = ColorHex(Lighten(_surfaceColor, 0.065));
            string selected = ColorHex(AccentDim.Color);
            return
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
                "       TargetType='ComboBoxItem'>" +
                "  <Setter Property='Foreground' Value='" + ink + "'/>" +
                "  <Setter Property='Background' Value='Transparent'/>" +
                "  <Setter Property='Padding' Value='10,7'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='ComboBoxItem'>" +
                "        <Border x:Name='shell' Background='{TemplateBinding Background}'" +
                "                Margin='4,2' CornerRadius='6'" +
                "                Padding='{TemplateBinding Padding}'>" +
                "          <ContentPresenter/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'>" +
                "            <Setter TargetName='shell' Property='Background' Value='" + hover + "'/>" +
                "          </Trigger>" +
                "          <Trigger Property='IsSelected' Value='True'>" +
                "            <Setter TargetName='shell' Property='Background' Value='" + selected + "'/>" +
                "          </Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
        }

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
            // Pills match the translucent status badges used on page headers.
            chip.CornerRadius = new CornerRadius(20);
            chip.Padding = new Thickness(8, 2, 8, 2);
            chip.Child = Label(text, 10.5, colour, FontWeights.SemiBold);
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
            Width = 46;
            Height = 26;
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;
            Focusable = true;
            FocusVisualStyle = null;

            _track = new Border();
            _track.CornerRadius = new CornerRadius(13);
            _track.BorderThickness = new Thickness(1);
            Children.Add(_track);

            _thumb = new Border();
            _thumb.Width = 18;
            _thumb.Height = 18;
            _thumb.CornerRadius = new CornerRadius(9);
            _thumb.HorizontalAlignment = HorizontalAlignment.Left;
            _thumb.VerticalAlignment = VerticalAlignment.Center;
            _thumb.Margin = new Thickness(4, 0, 0, 0);
            Children.Add(_thumb);

            _on = initial;
            Paint();

            IsKeyboardFocusedChanged += delegate { PaintFocus(); };
            MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                Toggle();
                e.Handled = true;
            };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Space || e.Key == Key.Enter)
                {
                    Toggle();
                    e.Handled = true;
                }
            };
        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new ToggleSwitchPeer(this);
        }

        internal void ToggleFromAutomation()
        {
            Toggle();
        }

        private void Toggle()
        {
            if (!IsEnabled) return;
            _on = !_on;
            Paint();
            if (Changed != null) Changed();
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
            // Off track sits darker than both the card and the inset setting
            // tiles, so the switch keeps its shape on either surface.
            _track.Background = _on ? Palette.Accent : Palette.ToggleTrack;
            // The enabled thumb uses the accent's contrast ink so it reads on
            // every accent colour and on light or dark shells alike.
            _thumb.Background = _on ? Palette.ToolbarPrimaryText : Palette.Muted;
            _thumb.Margin = new Thickness(_on ? 24 : 4, 0, 0, 0);
            PaintFocus();
        }

        // Keyboard focus gets a bright rim so Space/Enter users can see where
        // they are without changing the on/off colours.
        private void PaintFocus()
        {
            bool focus = IsKeyboardFocused;
            _track.BorderThickness = new Thickness(focus ? 2 : 1);
            _track.BorderBrush = focus
                ? Palette.Text
                : (_on ? Palette.AccentHover : Palette.Line);
        }
    }

    // Exposes ToggleSwitch as a check box to UI Automation / screen readers.
    internal sealed class ToggleSwitchPeer : FrameworkElementAutomationPeer, IToggleProvider
    {
        public ToggleSwitchPeer(ToggleSwitch owner) : base(owner)
        {
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.CheckBox;
        }

        protected override string GetClassNameCore()
        {
            return "ToggleSwitch";
        }

        public override object GetPattern(PatternInterface patternInterface)
        {
            if (patternInterface == PatternInterface.Toggle) return this;
            return base.GetPattern(patternInterface);
        }

        public ToggleState ToggleState
        {
            get
            {
                ToggleSwitch owner = SwitchOwner;
                return owner != null && owner.IsOn ? ToggleState.On : ToggleState.Off;
            }
        }

        public void Toggle()
        {
            ToggleSwitch owner = SwitchOwner;
            if (owner == null || !owner.IsEnabled) throw new ElementNotEnabledException();
            owner.ToggleFromAutomation();
        }

        private ToggleSwitch SwitchOwner
        {
            get { return Owner as ToggleSwitch; }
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
            if (_hint.Length > 0) AutomationProperties.SetName(this, _hint);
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
