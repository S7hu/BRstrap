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
            Grid header = new Grid();
            header.Margin = new Thickness(0, 0, 0, 14);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Children.Add(Palette.Label("SUPORTE", 26, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label(
                "meu Discord e os servidores da comunidade em um só lugar",
                11.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 1, 0, 0);
            left.Children.Add(sub);
            header.Children.Add(left);

            Border badge = new Border();
            badge.Background = Palette.AccentDim;
            badge.BorderBrush = Palette.Accent;
            badge.BorderThickness = new Thickness(1);
            badge.CornerRadius = new CornerRadius(20);
            badge.Padding = new Thickness(11, 5, 13, 5);
            badge.VerticalAlignment = VerticalAlignment.Center;

            StackPanel badgeLine = new StackPanel();
            badgeLine.Orientation = Orientation.Horizontal;
            Border dot = Palette.Dot(Palette.Accent, 6);
            dot.Margin = new Thickness(0, 0, 7, 0);
            badgeLine.Children.Add(dot);
            badgeLine.Children.Add(Palette.Label("DISCORD", 9.5, Palette.Text, FontWeights.SemiBold));
            badge.Child = badgeLine;

            Grid.SetColumn(badge, 1);
            header.Children.Add(badge);
            return header;
        }

        // ---------- profile ----------

        private UIElement ProfileCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(CardTitle(IconChat, "MEU DISCORD", "fale comigo no direct"));

            TextBlock name = Palette.Label("S7hu", 30, Palette.Accent, FontWeights.Bold);
            name.FontFamily = Palette.Display;
            name.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(name);

            TextBlock id = Palette.MonoLabel("ID " + ProfileId, 10.5, Palette.Muted);
            id.Margin = new Thickness(0, 2, 0, 0);
            body.Children.Add(id);

            TextBlock hint = Palette.Label(
                "suporte, dúvidas sobre flags, parcerias ou só para trocar ideia. " +
                "chame no direct pelo perfil abaixo.",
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

            Button open = Palette.MakeButton("Abrir perfil", true);
            open.Margin = new Thickness(0);
            open.Click += delegate { Open(ProfileUrl); };
            buttons.Children.Add(open);

            Button copy = Palette.MakeButton("Copiar ID", false);
            copy.Margin = new Thickness(8, 0, 0, 0);
            copy.Click += delegate { Copy(ProfileId, "ID do Discord"); };
            buttons.Children.Add(copy);

            body.Children.Add(buttons);
            return Palette.Card(body, new Thickness(16, 14, 16, 14));
        }

        // ---------- servers ----------

        private UIElement ServersCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(CardTitle(IconServer, "SERVIDORES",
                "entre na comunidade e abra um ticket"));

            body.Children.Add(ServerRow("BR Rankings | BLR", "discord.gg/blrbr", ServerOne,
                AppIcon.ServerBlr(), Color.FromRgb(0x4A, 0x8C, 0xFF)));
            body.Children.Add(Separator());
            body.Children.Add(ServerRow("DR Rankings | BLR", "discord.gg/drrankings", ServerTwo,
                AppIcon.ServerDr(), Color.FromRgb(0xE0, 0x5A, 0x5A)));
            body.Children.Add(Separator());
            body.Children.Add(ServerRow("SR Rankings | BLR", "discord.gg/9DqaXz3vpQ", ServerThree,
                AppIcon.ServerSr(), Color.FromRgb(0x5F, 0xD0, 0xE8)));

            return Palette.Card(body, new Thickness(16, 14, 16, 14));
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
            avatar.Width = 40;
            avatar.Height = 40;
            avatar.CornerRadius = new CornerRadius(12);
            avatar.Background = Palette.PanelAlt;
            avatar.BorderBrush = new SolidColorBrush(Color.FromArgb(125, accent.R, accent.G, accent.B));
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
            glow.Opacity = 0.28;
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
                frame.CornerRadius = new CornerRadius(11);
                frame.ClipToBounds = true;
                frame.Clip = new RectangleGeometry(new Rect(0, 0, 38, 38), 11, 11);
                frame.Child = picture;
                avatar.Child = frame;
            }
            else
            {
                TextBlock fallback = Palette.Label("BR", 12, Palette.Accent, FontWeights.Bold);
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

            Button enter = Palette.MakeButton("Entrar", true);
            enter.Padding = new Thickness(13, 5, 13, 5);
            enter.Margin = new Thickness(0);
            enter.Click += delegate { Open(url); };
            actions.Children.Add(enter);

            Button copy = Palette.MakeButton("Copiar", false);
            copy.Padding = new Thickness(11, 5, 11, 5);
            copy.Margin = new Thickness(7, 0, 0, 0);
            copy.Click += delegate { Copy(url, "convite do " + name); };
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
                Animate(glow, DropShadowEffect.OpacityProperty, 0.62, 160);
            };
            shell.MouseLeave += delegate
            {
                AnimateColor(plate, Colors.Transparent, 180);
                Animate(slide, TranslateTransform.XProperty, 0, 180);
                Animate(grow, ScaleTransform.ScaleXProperty, 1, 180);
                Animate(grow, ScaleTransform.ScaleYProperty, 1, 180);
                Animate(glow, DropShadowEffect.OpacityProperty, 0.28, 180);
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
            body.Children.Add(CardTitle(IconChat, "COMO PEDIR AJUDA",
                "quanto mais detalhe, mais rápido o suporte"));

            body.Children.Add(Step("1", "Entre em um dos servidores ou abra meu perfil no Discord."));
            body.Children.Add(Step("2", "Abra um ticket ou mande uma mensagem no direct."));
            body.Children.Add(Step("3", "Descreva o problema, envie um print e diga o que estava fazendo."));

            TextBlock note = Palette.Label(
                "o suporte acontece pelo Discord. nunca envie sua senha, token ou dados pessoais.",
                10, Palette.Muted, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(note);

            Border card = Palette.Card(body, new Thickness(16, 14, 16, 14));
            card.Margin = new Thickness(0, 10, 0, 0);
            return card;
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

            TextBlock digit = Palette.Label(number, 10, Palette.Accent, FontWeights.Bold);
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

        // ---------- shared card heading ----------

        private static UIElement CardTitle(string icon, string title, string hint)
        {
            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;
            left.Children.Add(Palette.Icon(icon, 14, Palette.Accent));

            TextBlock titleText = Palette.Label(title, 10.5, Palette.Accent, FontWeights.SemiBold);
            titleText.Margin = new Thickness(8, 0, 0, 0);
            left.Children.Add(titleText);
            head.Children.Add(left);

            TextBlock hintText = Palette.Label(hint, 9.5, Palette.Muted, FontWeights.Normal);
            hintText.HorizontalAlignment = HorizontalAlignment.Right;
            hintText.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(hintText, 1);
            head.Children.Add(hintText);

            return head;
        }

        // ---------- actions ----------

        private void Open(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                _state.Log("OK", "suporte: link aberto (" + url + ")");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "suporte: nao abriu o link: " + ex.Message);
            }
        }

        private void Copy(string text, string label)
        {
            try
            {
                Clipboard.SetText(text);
                _state.Log("OK", "suporte: " + label + " copiado");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "suporte: nao copiei " + label + ": " + ex.Message);
            }
        }
    }
}
