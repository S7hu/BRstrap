// AI page: local assistant chat and live BRstrap diagnostics. Everything runs
// offline on this PC; no provider or network call is involved.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class AssistantView : Grid
    {
        private const string IconSpark =
            "M12 2 L14.3 9.7 L22 12 L14.3 14.3 L12 22 L9.7 14.3 L2 12 L9.7 9.7 Z";
        private const string IconShield =
            "M12 2 L20 5 V11 C20 16 16.5 20 12 22 C7.5 20 4 16 4 11 V5 Z";
        private const string IconChat = "M4 5 H20 V16 H12 L7 20 V16 H4 Z";

        private readonly AssistantEngine _engine;

        private readonly StackPanel _messages;
        private readonly ScrollViewer _messagesScroll;
        private readonly FrameworkElement _welcomeStage;
        private readonly TextBox _input;
        private readonly Button _send;
        private readonly Button _clear;

        private readonly StackPanel _checks;
        private readonly TextBlock _updated;

        private Border _chatCard;
        private ScrollViewer _sideScroll;

        private bool _closed;
        private bool _closedHooked;
        private string _lastStateKey = string.Empty;

        public AssistantView(AppState state)
        {
            _engine = new AssistantEngine(state);

            // ---------- message area ----------
            _messages = new StackPanel();
            _messages.Margin = new Thickness(0, 0, 6, 0);
            _welcomeStage = BuildWelcome();

            StackPanel chatStack = new StackPanel();
            chatStack.Children.Add(_welcomeStage);
            chatStack.Children.Add(_messages);

            _messagesScroll = new ScrollViewer();
            _messagesScroll.Margin = new Thickness(0, 12, 0, 10);
            _messagesScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _messagesScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _messagesScroll.Content = chatStack;
            _messagesScroll.Focusable = false;

            _input = Palette.MakeField(Locale.L(
                "Pergunte sobre uma flag ou problema do BRstrap…",
                "Ask about a flag or a BRstrap issue…",
                "Pregunta sobre una flag o un problema con BRstrap…"));
            _input.Padding = new Thickness(13, 10, 13, 10);
            _input.MinHeight = 42;
            _input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                SendCurrent();
            };

            _send = Palette.MakeButton(Locale.L("Enviar", "Send", "Enviar"), true);
            _send.MinHeight = 42;
            _send.Margin = new Thickness(8, 0, 0, 0);
            _send.Padding = new Thickness(18, 9, 18, 9);
            _send.Click += delegate { SendCurrent(); };

            _clear = Palette.MakeButton(Locale.L("Limpar", "Clear", "Limpiar"), false);
            _clear.Padding = new Thickness(11, 4, 11, 4);
            _clear.MinHeight = 28;
            _clear.FontSize = 11;
            _clear.FontWeight = FontWeights.Normal;
            _clear.Margin = new Thickness(0);
            _clear.ToolTip = Locale.L(
                "Apagar a conversa e começar de novo",
                "Delete the conversation and start over",
                "Borrar la conversación y empezar de nuevo");
            AutomationProperties.SetName(_clear, Locale.L(
                "Limpar conversa", "Clear conversation", "Limpiar conversación"));
            _clear.Click += delegate
            {
                ResetConversation();
            };

            // ---------- diagnostics card ----------
            _checks = new StackPanel();
            _updated = Palette.Label(Locale.L("verificando…", "checking…", "comprobando…"),
                9.5, Palette.Muted, FontWeights.Normal);
            _updated.Margin = new Thickness(0, 7, 0, 0);

            // ---------- layout ----------
            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Children.Add(BuildHeader());

            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(body, 1);
            Children.Add(body);

            _chatCard = BuildChatCard();
            body.Children.Add(_chatCard);

            StackPanel side = new StackPanel();
            side.Children.Add(BuildStateCard());

            _sideScroll = new ScrollViewer();
            _sideScroll.Width = 312;
            _sideScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _sideScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _sideScroll.Content = side;
            Grid.SetColumn(_sideScroll, 1);
            body.Children.Add(_sideScroll);

            // The view follows the window lifetime: late UI callbacks after the
            // window closed are dropped on the floor.
            Loaded += delegate
            {
                Window owner = Window.GetWindow(this);
                if (owner == null || _closedHooked) return;
                _closedHooked = true;
                owner.Closed += delegate { _closed = true; };
            };

            ResetConversation();
            Refresh();
        }

        // Called by the shell when the window closes.
        public void Close()
        {
            _closed = true;
        }

        // Called whenever the page becomes visible and by the shell timer.
        public void Refresh()
        {
            if (_closed) return;

            AssistantSnapshot snapshot;
            try
            {
                snapshot = _engine.Snapshot();
            }
            catch (Exception ex)
            {
                _updated.Text = Locale.L("não consegui ler o estado: ", "could not read state: ",
                    "no pude leer el estado: ") + ex.Message;
                return;
            }

            string key = SnapshotKey(snapshot);
            if (!string.Equals(key, _lastStateKey, StringComparison.Ordinal))
            {
                _lastStateKey = key;
                RebuildChecks(snapshot);
            }

            _updated.Text = Locale.L("atualizado às ", "updated at ", "actualizado a las ") +
                snapshot.CapturedAt;
        }

        public void SetVertical(bool vertical)
        {
            if (_sideScroll != null) _sideScroll.Width = vertical ? 236 : 312;
            if (_chatCard != null) _chatCard.Margin = new Thickness(0, 0, vertical ? 10 : 12, 0);
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            return Palette.Hero(Locale.L("IA", "AI", "IA"),
                Locale.L("explica o que as flags fazem, diagnostica o BRstrap e ajuda a resolver problemas",
                    "explains what flags do, diagnoses BRstrap and helps you troubleshoot",
                    "explica qué hacen las flags, diagnostica BRstrap y ayuda a resolver problemas"),
                IconSpark,
                Palette.Pill(Locale.L("local · offline", "local · offline", "local · sin conexión"),
                    Palette.Accent, false),
                8);
        }

        // ---------- chat card ----------

        private Border BuildChatCard()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;
            actions.Children.Add(_clear);

            StackPanel head = Palette.CardHead(IconChat,
                Locale.L("CONVERSA", "CHAT", "CONVERSACIÓN"),
                Locale.L("pergunte o nome de uma flag ou descreva o problema do BRstrap",
                    "type a flag name or describe your BRstrap issue",
                    "escribe el nombre de una flag o describe el problema con BRstrap"),
                actions);
            root.Children.Add(head);

            // The welcome panel and the message list share the same scroll
            // area: the first message hides the welcome, Limpar brings it back.
            // Both stay in the tree so switching between them never rebuilds
            // the prompt.
            Grid.SetRow(_messagesScroll, 1);
            root.Children.Add(_messagesScroll);

            Grid quickBlock = new Grid();
            quickBlock.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            quickBlock.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            quickBlock.Margin = new Thickness(0, 0, 0, 9);

            TextBlock quickTitle = Palette.Label(
                Locale.L("PERGUNTAS RÁPIDAS", "QUICK QUESTIONS", "PREGUNTAS RÁPIDAS"),
                9.5, Palette.Muted, FontWeights.SemiBold);
            quickTitle.Margin = new Thickness(0, 0, 0, 7);
            quickBlock.Children.Add(quickTitle);

            WrapPanel prompts = new WrapPanel();
            AddQuick(prompts,
                Locale.L("O que são FastFlags?", "What are FastFlags?", "¿Qué son las FastFlags?"),
                "O que são FastFlags?");
            AddQuick(prompts,
                Locale.L("Diagnóstico completo", "Full diagnostic", "Diagnóstico completo"),
                "Diagnóstico completo");
            AddQuick(prompts,
                Locale.L("Flags não aplicam", "Flags not applying", "Las flags no se aplican"),
                "Flags não aplicam");
            AddQuick(prompts,
                Locale.L("Framecap não mudou", "Framecap didn't change", "El framecap no cambió"),
                "Framecap não mudou");
            AddQuick(prompts,
                Locale.L("Avisos do log", "Log warnings", "Avisos del log"),
                "Avisos do log");
            Grid.SetRow(prompts, 1);
            quickBlock.Children.Add(prompts);
            Grid.SetRow(quickBlock, 2);
            root.Children.Add(quickBlock);

            Grid inputRow = new Grid();
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputRow.Children.Add(_input);
            Grid.SetColumn(_send, 1);
            inputRow.Children.Add(_send);
            Grid.SetRow(inputRow, 3);
            root.Children.Add(inputRow);

            TextBlock note = Palette.Label(Locale.L(
                "A IA funciona offline, direto no seu PC, com a base do BRstrap e o estado do app. " +
                "Nada é enviado pela internet.",
                "The AI runs offline, right on your PC, using the BRstrap knowledge base and the app state. " +
                "Nothing is sent over the internet.",
                "La IA funciona sin conexión, directamente en tu PC, con la base de BRstrap y el estado de la app. " +
                "Nada se envía por internet."),
                9.5, Palette.Muted, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(note, 4);
            root.Children.Add(note);

            Border card = Palette.Card(root, new Thickness(16, 14, 16, 14));
            card.Margin = new Thickness(0, 0, 12, 0);
            return card;
        }

        private void AddQuick(WrapPanel parent, string label, string canonicalQuestion)
        {
            Button button = Palette.MakeButton(label, false);
            button.FontSize = 11.5;
            button.FontWeight = FontWeights.Normal;
            button.Padding = new Thickness(11, 5, 11, 5);
            button.Margin = new Thickness(0, 0, 7, 6);
            Palette.SetButtonBase(button, Palette.AccentDim, Palette.LineSoft, Palette.Text,
                Palette.ButtonSecondaryHover, Palette.AccentInk, Palette.Text);
            button.Click += delegate
            {
                // The offline engine matches Portuguese keywords, so the chip shows
                // the localized label but sends the canonical Portuguese question.
                Submit(label, canonicalQuestion);
            };
            parent.Children.Add(button);
        }

        // ---------- sidebar: live state ----------

        private UIElement BuildStateCard()
        {
            StackPanel content = new StackPanel();

            Button refresh = Palette.MakeButton(Locale.L("Atualizar", "Refresh", "Actualizar"), false);
            refresh.Padding = new Thickness(9, 4, 9, 4);
            refresh.MinHeight = 28;
            refresh.FontSize = 11;
            refresh.FontWeight = FontWeights.Normal;
            refresh.Margin = new Thickness(0);
            refresh.VerticalAlignment = VerticalAlignment.Center;
            refresh.ToolTip = Locale.L("Ler o estado agora", "Read the current state now",
                "Leer el estado ahora");
            refresh.Click += delegate { Refresh(); };

            content.Children.Add(Palette.CardHead(IconShield,
                Locale.L("ESTADO AGORA", "CURRENT STATE", "ESTADO ACTUAL"),
                Locale.L("checagens ao vivo do BRstrap e do Roblox",
                    "live checks of BRstrap and Roblox",
                    "comprobaciones en vivo de BRstrap y Roblox"),
                refresh));

            StackPanel padded = new StackPanel();
            padded.Margin = new Thickness(0, 12, 0, 0);
            padded.Children.Add(_checks);
            padded.Children.Add(_updated);
            content.Children.Add(padded);

            Border card = Palette.Card(content, new Thickness(16, 14, 16, 15));
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private void RebuildChecks(AssistantSnapshot s)
        {
            _checks.Children.Clear();
            for (int i = 0; i < s.Checks.Count; i++)
                _checks.Children.Add(CheckRow(s.Checks[i]));
        }

        private static UIElement CheckRow(AssistantCheck check)
        {
            StackPanel row = new StackPanel();
            row.Margin = new Thickness(0, 0, 0, 8);
            if (!string.IsNullOrEmpty(check.Hint)) row.ToolTip = check.Hint;

            Brush dotBrush;
            Brush valueBrush = Palette.Text;
            if (check.Tone == AssistantTone.Ok) dotBrush = Palette.Good;
            else if (check.Tone == AssistantTone.Warn) { dotBrush = Palette.Amber; valueBrush = Palette.Amber; }
            else if (check.Tone == AssistantTone.Bad) { dotBrush = Palette.Bad; valueBrush = Palette.Bad; }
            else dotBrush = Palette.Muted;

            Grid line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border dot = Palette.Dot(dotBrush, 6);
            dot.Margin = new Thickness(0, 0, 7, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(dot);

            TextBlock label = Palette.Label(check.Label, 8.5, Palette.Muted, FontWeights.SemiBold);
            label.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(label, 1);
            line.Children.Add(label);

            TextBlock value = Palette.Label(check.Value, 10.5, valueBrush, FontWeights.SemiBold);
            value.TextWrapping = TextWrapping.Wrap;
            value.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(value, 2);
            line.Children.Add(value);
            row.Children.Add(line);

            bool attention = check.Tone == AssistantTone.Warn || check.Tone == AssistantTone.Bad;
            if (attention && !string.IsNullOrEmpty(check.Hint))
            {
                TextBlock hint = Palette.Label(check.Hint, 10, Palette.Muted, FontWeights.Normal);
                hint.TextWrapping = TextWrapping.Wrap;
                hint.Margin = new Thickness(13, 3, 0, 0);
                row.Children.Add(hint);
            }

            return row;
        }

        private static string SnapshotKey(AssistantSnapshot s)
        {
            System.Text.StringBuilder key = new System.Text.StringBuilder();
            key.Append(s.Compact());
            for (int i = 0; i < s.Checks.Count; i++)
            {
                AssistantCheck check = s.Checks[i];
                key.Append('|').Append(check.Label).Append('=').Append(check.Value)
                   .Append('=').Append((int)check.Tone).Append('=').Append(check.Hint);
            }
            return key.ToString();
        }

        // ---------- conversation ----------

        private void ResetConversation()
        {
            _messages.Children.Clear();
            if (_welcomeStage != null) _welcomeStage.Visibility = Visibility.Visible;
            _engine.ResetContext();
            if (_input != null) _input.Text = string.Empty;
            if (_messagesScroll != null) _messagesScroll.ScrollToTop();
        }

        private void ShowConversation()
        {
            if (_welcomeStage != null) _welcomeStage.Visibility = Visibility.Collapsed;
        }

        private void SendCurrent()
        {
            string text = _input.Text.Trim();
            if (text.Length == 0) return;
            _input.Text = string.Empty;
            Submit(text);
        }

        private void Submit(string question)
        {
            Submit(question, question);
        }

        // displayText is echoed in the chat; canonicalQuestion is what the local
        // engine receives (chips send their Portuguese canonical question).
        private void Submit(string displayText, string canonicalQuestion)
        {
            displayText = (displayText ?? string.Empty).Trim();
            if (displayText.Length == 0) return;

            ShowConversation();
            AddUser(displayText);
            AnswerLocally(string.IsNullOrEmpty(canonicalQuestion) ? displayText : canonicalQuestion);
        }

        private void AnswerLocally(string question)
        {
            string answer;
            try { answer = _engine.AnswerLocal(question); }
            catch (Exception ex)
            {
                answer = Locale.L("Não consegui responder agora: ", "I couldn't answer right now: ",
                    "No pude responder ahora: ") + ex.Message;
            }
            AddAssistant(answer, Locale.L("IA LOCAL", "LOCAL AI", "IA LOCAL"));
        }

        private void AddUser(string text)
        {
            Border bubble = new Border();
            bubble.Background = Palette.AccentDim;
            bubble.BorderBrush = Palette.AccentGlow;
            bubble.BorderThickness = new Thickness(1);
            bubble.CornerRadius = new CornerRadius(12, 12, 4, 12);
            bubble.Padding = new Thickness(13, 9, 13, 10);
            bubble.Margin = new Thickness(0, 0, 0, 10);
            bubble.HorizontalAlignment = HorizontalAlignment.Right;
            bubble.MaxWidth = 560;

            TextBlock body = BodyText(text);
            body.Foreground = Palette.Text;
            bubble.Child = body;

            _messages.Children.Add(bubble);
            ScrollToEnd();
        }

        private void AddAssistant(string text, string eyebrow)
        {
            StackPanel content = new StackPanel();

            TextBlock tag = Palette.Label(eyebrow, 9.5, Palette.AccentInk, FontWeights.SemiBold);
            tag.Margin = new Thickness(0, 0, 0, 5);
            content.Children.Add(tag);

            AddRichText(content, text);

            Border bubble = new Border();
            bubble.Background = Palette.PanelAlt;
            bubble.BorderBrush = Palette.LineSoft;
            bubble.BorderThickness = new Thickness(1);
            bubble.CornerRadius = new CornerRadius(4, 12, 12, 12);
            bubble.Padding = new Thickness(13, 10, 14, 12);
            bubble.HorizontalAlignment = HorizontalAlignment.Left;
            bubble.MaxWidth = 660;
            bubble.Child = content;

            Border avatar = new Border();
            avatar.Width = 28;
            avatar.Height = 28;
            avatar.CornerRadius = new CornerRadius(9);
            avatar.Background = Palette.AccentDim;
            avatar.BorderBrush = Palette.Line;
            avatar.BorderThickness = new Thickness(1);
            avatar.VerticalAlignment = VerticalAlignment.Top;
            avatar.Margin = new Thickness(0, 2, 9, 0);
            avatar.Child = Palette.Icon(IconSpark, 13, Palette.AccentInk);

            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 10);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(avatar);
            Grid.SetColumn(bubble, 1);
            row.Children.Add(bubble);

            _messages.Children.Add(row);
            ScrollToEnd();
        }

        // Welcome panel shown above the quick prompts until the first message.
        // It replaces the old wall of plain text with a styled intro card while
        // still presenting the same onboarding content from the local engine.
        private FrameworkElement BuildWelcome()
        {
            Grid card = new Grid();
            card.Margin = new Thickness(0, 0, 0, 4);

            if (!Palette.PerformanceMode)
            {
                Border glow = new Border();
                glow.Width = 320;
                glow.Height = 320;
                glow.CornerRadius = new CornerRadius(160);
                glow.Background = Palette.Glow(0.16);
                glow.HorizontalAlignment = HorizontalAlignment.Left;
                glow.VerticalAlignment = VerticalAlignment.Top;
                glow.Margin = new Thickness(-135, -165, 0, 0);
                glow.IsHitTestVisible = false;
                card.Children.Add(glow);
            }

            Border panel = new Border();
            panel.Background = Palette.PanelAlt;
            panel.BorderBrush = Palette.Line;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = new CornerRadius(14);
            panel.Padding = new Thickness(18, 15, 18, 16);

            StackPanel body = new StackPanel();

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border mark = new Border();
            mark.Width = 34;
            mark.Height = 34;
            mark.CornerRadius = new CornerRadius(10);
            mark.Background = Palette.AccentDim;
            mark.BorderBrush = Palette.Line;
            mark.BorderThickness = new Thickness(1);
            mark.VerticalAlignment = VerticalAlignment.Center;
            mark.Child = Palette.Icon(IconSpark, 16, Palette.AccentInk);
            head.Children.Add(mark);

            StackPanel intro = new StackPanel();
            intro.VerticalAlignment = VerticalAlignment.Center;
            intro.Margin = new Thickness(11, 0, 0, 0);
            intro.Children.Add(Palette.Label(Locale.L("IA LOCAL", "LOCAL AI", "IA LOCAL"),
                9.5, Palette.AccentInk, FontWeights.SemiBold));
            TextBlock greeting = Palette.Label(
                Locale.L("Como posso ajudar?", "How can I help?", "¿Cómo puedo ayudar?"),
                16, Palette.Text, FontWeights.SemiBold);
            greeting.FontFamily = Palette.Display;
            greeting.Margin = new Thickness(0, 1, 0, 0);
            intro.Children.Add(greeting);
            Grid.SetColumn(intro, 1);
            head.Children.Add(intro);
            body.Children.Add(head);

            string welcome;
            try { welcome = _engine.Welcome ?? string.Empty; }
            catch (Exception) { welcome = string.Empty; }

            StackPanel rich = new StackPanel();
            rich.Margin = new Thickness(0, 11, 0, 0);
            AddRichText(rich, welcome);
            body.Children.Add(rich);

            panel.Child = body;
            card.Children.Add(panel);
            return card;
        }

        // Answers from the local engine use blank-line paragraphs and "• "
        // bullet lines. Rendering them with real spacing, wrapped bullets and an
        // accent dot makes long diagnostics much easier to scan than one raw
        // TextBlock with literal bullet glyphs.
        private static void AddRichText(StackPanel host, string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] blocks = normalized.Split(new string[] { "\n\n" }, StringSplitOptions.None);
            bool firstBlock = true;

            for (int b = 0; b < blocks.Length; b++)
            {
                string block = blocks[b].Trim();
                if (block.Length == 0) continue;

                StackPanel group = new StackPanel();
                if (!firstBlock) group.Margin = new Thickness(0, 10, 0, 0);
                firstBlock = false;

                StackPanel bullets = null;
                string[] lines = block.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0) continue;

                    bool isBullet = line.Length > 1 && line[0] == '\u2022';
                    if (isBullet)
                    {
                        if (bullets == null)
                        {
                            bullets = new StackPanel();
                            if (group.Children.Count > 0)
                                bullets.Margin = new Thickness(0, 6, 0, 0);
                            group.Children.Add(bullets);
                        }
                        AddBullet(bullets, line.Substring(1).Trim());
                    }
                    else
                    {
                        bullets = null;
                        TextBlock paragraph = BodyText(line);
                        if (group.Children.Count > 0) paragraph.Margin = new Thickness(0, 6, 0, 0);
                        group.Children.Add(paragraph);
                    }
                }

                host.Children.Add(group);
            }
        }

        private static void AddBullet(StackPanel list, string text)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 5);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border dot = Palette.Dot(Palette.Accent, 4);
            dot.VerticalAlignment = VerticalAlignment.Top;
            dot.Margin = new Thickness(2, 7, 9, 0);
            row.Children.Add(dot);

            TextBlock body = BodyText(text);
            body.FontSize = 12;
            body.LineHeight = 17.5;
            Grid.SetColumn(body, 1);
            row.Children.Add(body);
            list.Children.Add(row);
        }

        private static TextBlock BodyText(string text)
        {
            TextBlock body = Palette.Label(text, 12.5, Palette.Text, FontWeights.Normal);
            body.TextWrapping = TextWrapping.Wrap;
            body.LineHeight = 19;
            body.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            return body;
        }

        private void ScrollToEnd()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_closed) return;
                _messagesScroll.ScrollToEnd();
            }), DispatcherPriority.Background);
        }

    }
}
