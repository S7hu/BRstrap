// Support page: Discord contact, community servers and quick instructions.
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class SupportView : Grid
    {
        private const string IconChat = "M4 5 H20 V16 H12 L7 20 V16 H4 Z";
        private const string IconServer = "M4 6 H20 V18 H4 Z M8 10 H16 M8 14 H13";

        public const string ProfileUrl = "https://discord.com/users/1528773284202549380";
        public const string ProfileId = "1528773284202549380";
        public const string ServerOne = "https://discord.gg/blrbr";
        public const string ServerTwo = "https://discord.gg/drrankings";
        public const string ServerThree = "https://discord.gg/9DqaXz3vpQ";

        // Used by the selftest so the published contact links cannot silently
        // disappear from a future layout change.
        public static readonly string[] Links = new string[]
        {
            ProfileUrl, ServerOne, ServerTwo, ServerThree
        };

        private readonly AppState _state;

        public SupportView(AppState state)
        {
            _state = state;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Children.Add(BuildHeader());

            Grid columns = new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });

            UIElement profile = ProfileCard();
            Grid.SetColumn(profile, 0);
            columns.Children.Add(profile);

            UIElement servers = ServersCard();
            Grid.SetColumn(servers, 2);
            columns.Children.Add(servers);

            StackPanel stack = new StackPanel();
            stack.Children.Add(columns);
            stack.Children.Add(HelpCard());

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = stack;
            Grid.SetRow(scroll, 1);
            Children.Add(scroll);
        }

        public void Refresh()
        {
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            return Palette.Hero(Locale.L("Suporte", "Support", "Soporte"),
                Locale.L("meu Discord e os servidores da comunidade em um só lugar",
                "my Discord and the community servers in one place",
                "mi Discord y los servidores de la comunidad en un solo lugar"),
                IconChat, Palette.Pill("DISCORD", Palette.Accent, false), 6);
        }

        // ---------- profile ----------

        private UIElement ProfileCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconChat, Locale.L("MEU DISCORD", "MY DISCORD", "MI DISCORD"),
                Locale.L("fale comigo no direct", "talk to me in DMs", "escríbeme por DM"), null));

            TextBlock name = Palette.Label("S7HU", 30, Palette.AccentInk, FontWeights.Bold);
            name.FontFamily = Palette.Display;
            name.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(name);

            TextBlock id = Palette.MonoLabel("ID " + ProfileId, 10.5, Palette.Muted);
            id.Margin = new Thickness(0, 2, 0, 0);
            body.Children.Add(id);

            TextBlock hint = Palette.Label(
                Locale.L("suporte, dúvidas sobre flags, parcerias ou só para conversar comigo. chame no direct pelo perfil abaixo.",
                "support, flag questions, partnerships, or just to chat with me. send me a direct message through the profile below.",
                "soporte, dudas sobre flags, alianzas o solo para conversar conmigo. escríbeme por DM usando el perfil de abajo."),
                11, Palette.Muted, FontWeights.Normal);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(hint);

            TextBlock link = Palette.MonoLabel("discord.com/users/" + ProfileId, 9.5, Palette.Muted);
            link.TextTrimming = TextTrimming.CharacterEllipsis;
            link.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(link);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.Margin = new Thickness(0, 13, 0, 0);

            Button open = Palette.MakeButton(Locale.L("Abrir perfil", "Open profile", "Abrir perfil"), true);
            open.Margin = new Thickness(0);
            open.Click += delegate { Open(ProfileUrl); };
            buttons.Children.Add(open);

            Button copy = Palette.MakeButton(Locale.L("Copiar ID", "Copy ID", "Copiar ID"), false);
            copy.Margin = new Thickness(8, 0, 0, 0);
            copy.Click += delegate { Copy(ProfileId, Locale.L("ID do Discord", "Discord ID", "ID de Discord")); };
            buttons.Children.Add(copy);

            body.Children.Add(buttons);

            Border card = Palette.SurfaceCard(body);
            return Palette.WithShine(card, 0, 3);
        }

        // ---------- servers ----------

        private UIElement ServersCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconServer, Locale.L("SERVIDORES", "SERVERS", "SERVIDORES"),
                Locale.L("entre na comunidade e abra um ticket",
                "join the community and open a ticket",
                "únete a la comunidad y abre un ticket"), null));

            body.Children.Add(ServerRow("BR Rankings | BLR", "discord.gg/blrbr", ServerOne,
                AppIcon.ServerBlr(), Colors.White));
            body.Children.Add(Separator());
            body.Children.Add(ServerRow("DR Rankings | BLR", "discord.gg/drrankings", ServerTwo,
                AppIcon.ServerDr(), Color.FromRgb(0xE0, 0x5A, 0x5A)));
            body.Children.Add(Separator());
            body.Children.Add(ServerRow("SR Rankings | BLR", "discord.gg/9DqaXz3vpQ", ServerThree,
                AppIcon.ServerSr(), Color.FromRgb(0x5F, 0xD0, 0xE8)));

            Border card = Palette.SurfaceCard(body);
            return Palette.WithShine(card, 1, 3);
        }

        private UIElement ServerRow(string name, string code, string url,
            BitmapSource photo, Color accent)
        {
            // The whole row gets a soft hover plate; the server icon grows a
            // little and its coloured glow comes up. The movement is only
            // visual (RenderTransform), so the list never reflows.
            Border shell = new Border();
            shell.CornerRadius = new CornerRadius(10);
            shell.Padding = new Thickness(8, 7, 8, 7);
            shell.Margin = new Thickness(-8, 0, -8, 0);

            SolidColorBrush plate = new SolidColorBrush(Colors.Transparent);
            shell.Background = plate;

            TranslateTransform slide = new TranslateTransform(0, 0);
            shell.RenderTransform = slide;

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;

            Border avatar = new Border();
            avatar.Width = 44;
            avatar.Height = 44;
            avatar.CornerRadius = new CornerRadius(13);
            avatar.Background = Palette.PanelAlt;
            avatar.BorderBrush = new SolidColorBrush(
                Color.FromArgb(120, accent.R, accent.G, accent.B));
            avatar.BorderThickness = new Thickness(1);
            avatar.Margin = new Thickness(0, 0, 11, 0);
            avatar.VerticalAlignment = VerticalAlignment.Center;

            ScaleTransform grow = new ScaleTransform(1, 1);
            avatar.RenderTransform = grow;
            avatar.RenderTransformOrigin = new Point(0.5, 0.5);

            DropShadowEffect glow = new DropShadowEffect();
            glow.Color = accent;
            glow.BlurRadius = 14;
            glow.ShadowDepth = 0;
            glow.Opacity = 0.22;
            avatar.Effect = glow;

            if (photo != null)
            {
                Image art = new Image();
                art.Source = photo;
                art.Stretch = Stretch.UniformToFill;
                RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);

                Border shade = new Border();
                shade.Background = new LinearGradientBrush(
                    Color.FromArgb(0, 0, 0, 0), Color.FromArgb(115, 0, 0, 0),
                    new Point(0, 0.42), new Point(0, 1));

                Grid picture = new Grid();
                picture.Children.Add(art);
                picture.Children.Add(shade);

                Border frame = new Border();
                frame.CornerRadius = new CornerRadius(12);
                frame.ClipToBounds = true;
                frame.Clip = new RectangleGeometry(new Rect(0, 0, 42, 42), 12, 12);
                frame.Child = picture;
                avatar.Child = frame;
            }
            else
            {
                TextBlock fallback = Palette.Label("BR", 12, Palette.AccentInk, FontWeights.Bold);
                fallback.FontFamily = Palette.Display;
                fallback.HorizontalAlignment = HorizontalAlignment.Center;
                fallback.VerticalAlignment = VerticalAlignment.Center;
                avatar.Child = fallback;
            }

            left.Children.Add(avatar);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(Palette.Label(name, 13.5, Palette.Text, FontWeights.SemiBold));
            TextBlock codeLine = Palette.MonoLabel(code, 10.5, Palette.Muted);
            codeLine.Margin = new Thickness(0, 2, 0, 0);
            words.Children.Add(codeLine);
            left.Children.Add(words);

            row.Children.Add(left);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;

            Button enter = Palette.MakeButton(Locale.L("Entrar", "Join", "Unirse"), true);
            enter.Padding = new Thickness(13, 5, 13, 5);
            enter.Margin = new Thickness(0);
            enter.Click += delegate { Open(url); };
            actions.Children.Add(enter);

            Button copy = Palette.MakeButton(Locale.L("Copiar", "Copy", "Copiar"), false);
            copy.Padding = new Thickness(11, 5, 11, 5);
            copy.Margin = new Thickness(7, 0, 0, 0);
            copy.Click += delegate
            {
                Copy(url, Locale.L("convite do ", "invite for ", "invitación de ") + name);
            };
            actions.Children.Add(copy);

            Grid.SetColumn(actions, 1);
            row.Children.Add(actions);
            shell.Child = row;

            shell.MouseEnter += delegate
            {
                AnimateColor(plate, Color.FromRgb(0x14, 0x15, 0x18), 120);
                Animate(slide, TranslateTransform.XProperty, 3, 140);
                Animate(grow, ScaleTransform.ScaleXProperty, 1.07, 150);
                Animate(grow, ScaleTransform.ScaleYProperty, 1.07, 150);
                Animate(glow, DropShadowEffect.OpacityProperty, 0.5, 160);
            };
            shell.MouseLeave += delegate
            {
                AnimateColor(plate, Colors.Transparent, 180);
                Animate(slide, TranslateTransform.XProperty, 0, 180);
                Animate(grow, ScaleTransform.ScaleXProperty, 1, 180);
                Animate(grow, ScaleTransform.ScaleYProperty, 1, 180);
                Animate(glow, DropShadowEffect.OpacityProperty, 0.22, 180);
            };

            return shell;
        }

        private static void Animate(DependencyObject target, DependencyProperty property,
            double to, int milliseconds)
        {
            DoubleAnimation change = new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds));
            change.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            ((IAnimatable)target).BeginAnimation(property, change);
        }

        private static void AnimateColor(SolidColorBrush brush, Color to, int milliseconds)
        {
            ColorAnimation change = new ColorAnimation(to, TimeSpan.FromMilliseconds(milliseconds));
            change.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            brush.BeginAnimation(SolidColorBrush.ColorProperty, change);
        }

        private static UIElement Separator()
        {
            Border line = new Border();
            line.Height = 1;
            line.Background = Palette.Line;
            line.Margin = new Thickness(0, 10, 0, 10);
            return line;
        }

        // ---------- instructions ----------

        private UIElement HelpCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconChat, Locale.L("COMO PEDIR AJUDA", "HOW TO GET HELP", "CÓMO PEDIR AYUDA"),
                Locale.L("quanto mais detalhe, mais rápido o suporte",
                "the more detail, the faster the support",
                "cuanto más detalle, más rápido el soporte"), null));

            body.Children.Add(Step("1", Locale.L("Entre em um dos servidores ou abra meu perfil no Discord.",
                "Join one of the servers or open my profile on Discord.",
                "Únete a uno de los servidores o abre mi perfil en Discord.")));
            body.Children.Add(Step("2", Locale.L("Abra um ticket ou mande uma mensagem no direct.",
                "Open a ticket or send me a direct message.",
                "Abre un ticket o envíame un mensaje directo.")));
            body.Children.Add(Step("3", Locale.L("Descreva o problema, envie um print e diga o que estava fazendo.",
                "Describe the problem, send a screenshot and say what you were doing.",
                "Describe el problema, envía una captura y di qué estabas haciendo.")));

            TextBlock note = Palette.Label(
                Locale.L("o suporte acontece pelo Discord. nunca envie sua senha, token ou dados pessoais.",
                "support happens on Discord. never send your password, token or personal data.",
                "el soporte se hace por Discord. nunca envíes tu contraseña, token o datos personales."),
                10, Palette.Muted, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(note);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 10, 0, 0);
            return Palette.WithShine(card, 2, 3);
        }

        private static UIElement Step(string number, string text)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 8, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border badge = new Border();
            badge.Width = 21;
            badge.Height = 21;
            badge.CornerRadius = new CornerRadius(11);
            badge.Background = Palette.AccentDim;
            badge.VerticalAlignment = VerticalAlignment.Top;

            TextBlock digit = Palette.Label(number, 10, Palette.AccentInk, FontWeights.Bold);
            digit.HorizontalAlignment = HorizontalAlignment.Center;
            digit.VerticalAlignment = VerticalAlignment.Center;
            badge.Child = digit;
            row.Children.Add(badge);

            TextBlock words = Palette.Label(text, 11, Palette.Text, FontWeights.Normal);
            words.TextWrapping = TextWrapping.Wrap;
            words.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(words, 1);
            row.Children.Add(words);

            return row;
        }

        // ---------- actions ----------

        private void Open(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                _state.Log("OK", Locale.L("suporte: link aberto (", "support: link opened (",
                    "soporte: enlace abierto (") + url + ")");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("suporte: não abriu o link: ",
                    "support: could not open the link: ",
                    "soporte: no se abrió el enlace: ") + ex.Message);
            }
        }

        private void Copy(string text, string label)
        {
            try
            {
                Clipboard.SetText(text);
                _state.Log("OK", Locale.L("suporte: ", "support: ", "soporte: ") + label +
                    Locale.L(" copiado", " copied", " copiado"));
            }
            catch (Exception ex)
            {
                _state.Log("WARN", Locale.L("suporte: não copiei ", "support: could not copy ",
                    "soporte: no se copió ") + label + ": " + ex.Message);
            }
        }
    }
}
