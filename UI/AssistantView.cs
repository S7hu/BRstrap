// AI page: local assistant chat, live BRstrap diagnostics and the optional
// online provider configuration. The local engine always answers; the online
// path is only used when configured and falls back to local on any error.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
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
        private const string IconCloud =
            "M7 18 H18 A4 4 0 0 0 18 10 A6 6 0 0 0 6.5 9 A4.5 4.5 0 0 0 7 18 Z";
        private const string IconChat = "M4 5 H20 V16 H12 L7 20 V16 H4 Z";

        private static readonly Brush UserBubbleBorder =
            Freeze("#2F4A73");

        private readonly AppState _state;
        private readonly AssistantEngine _engine;
        private AiSettings _ai;

        private readonly StackPanel _messages;
        private readonly ScrollViewer _messagesScroll;
        private readonly TextBox _input;
        private readonly Button _send;
        private readonly Button _clear;
        private readonly List<Button> _quickButtons = new List<Button>();

        private readonly StackPanel _checks;
        private readonly TextBlock _updated;
        private readonly Border _modeChip;
        private readonly Border _modeDot;
        private readonly TextBlock _modeText;

        private readonly ToggleSwitch _onlineSwitch;
        private readonly TextBox _endpoint;
        private readonly TextBox _model;
        private readonly PasswordBox _key;
        private readonly Button _save;
        private readonly Button _test;
        private readonly TextBlock _onlineStatus;

        private Border _chatCard;
        private ScrollViewer _sideScroll;

        private bool _busy;
        private bool _testing;
        private bool _closed;
        private bool _closedHooked;
        private string _lastStateKey = string.Empty;
        private Border _typing;

        public AssistantView(AppState state)
        {
            _state = state;
            _engine = new AssistantEngine(state);
            _ai = AiSettings.Load();

            // ---------- message area ----------
            _messages = new StackPanel();
            _messages.Margin = new Thickness(0, 8, 4, 4);

            _messagesScroll = new ScrollViewer();
            _messagesScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _messagesScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _messagesScroll.Content = _messages;
            _messagesScroll.Focusable = false;

            _input = Palette.MakeField("Pergunte sobre uma flag ou problema do BRstrap…");
            _input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                SendCurrent();
            };

            _send = Palette.MakeButton("Enviar", true);
            _send.Margin = new Thickness(8, 0, 0, 0);
            _send.Padding = new Thickness(16, 7, 16, 7);
            _send.Click += delegate { SendCurrent(); };

            _clear = Palette.MakeButton("Limpar", false);
            _clear.Padding = new Thickness(10, 4, 10, 4);
            _clear.FontSize = 11;
            _clear.FontWeight = FontWeights.Normal;
            _clear.Margin = new Thickness(0);
            _clear.ToolTip = "Apagar a conversa e começar de novo";
            AutomationProperties.SetName(_clear, "Limpar conversa");
            _clear.Click += delegate
            {
                if (_busy) return;
                ResetConversation();
            };

            // ---------- diagnostics card ----------
            _checks = new StackPanel();
            _updated = Palette.Label("verificando…", 9.5, Palette.Muted, FontWeights.Normal);
            _updated.Margin = new Thickness(0, 7, 0, 0);

            // ---------- online card ----------
            _onlineSwitch = new ToggleSwitch(_ai.Online);
            _onlineSwitch.Changed += delegate
            {
                _ai.Online = _onlineSwitch.IsOn;
                SaveAiSettings();
                UpdateOnlineStatus();
                RefreshModeChip();
            };

            _endpoint = Palette.MakeField("https://api.openai.com/v1/chat/completions");
            _endpoint.FontFamily = Palette.Mono;
            _endpoint.FontSize = 9.5;
            _endpoint.Padding = new Thickness(9, 8, 9, 8);
            _endpoint.Text = _ai.Endpoint ?? string.Empty;

            _model = Palette.MakeField("gpt-4o-mini");
            _model.FontFamily = Palette.Mono;
            _model.FontSize = 11;
            _model.Text = _ai.Model ?? string.Empty;

            _key = new PasswordBox();
            _key.FontFamily = Palette.Mono;
            _key.FontSize = 11;
            _key.Foreground = Palette.Text;
            _key.Background = Palette.PanelAlt;
            _key.BorderBrush = Palette.Line;
            _key.BorderThickness = new Thickness(1);
            _key.Padding = new Thickness(9, 6, 9, 6);
            _key.MinHeight = 30;
            _key.VerticalContentAlignment = VerticalAlignment.Center;
            _key.Password = _ai.ApiKey ?? string.Empty;
            _key.ToolTip = "chave enviada como Authorization: Bearer; fica protegida pelo Windows";

            _save = Palette.MakeButton("Salvar", false);
            _save.Padding = new Thickness(11, 5, 11, 5);
            _save.Click += delegate
            {
                _ai.Endpoint = _endpoint.Text.Trim();
                _ai.Model = _model.Text.Trim();
                _ai.ApiKey = _key.Password;
                _ai.Online = _onlineSwitch.IsOn;
                SaveAiSettings();
                UpdateOnlineStatus();
                RefreshModeChip();
            };

            _test = Palette.MakeButton("Testar", false);
            _test.Padding = new Thickness(11, 5, 11, 5);
            _test.Click += delegate { TestConnection(); };

            _onlineStatus = Palette.Label(string.Empty, 10, Palette.Muted, FontWeights.Normal);
            _onlineStatus.TextWrapping = TextWrapping.Wrap;
            _onlineStatus.Margin = new Thickness(0, 9, 0, 0);

            // ---------- mode chip ----------
            _modeChip = new Border();
            _modeChip.CornerRadius = new CornerRadius(20);
            _modeChip.BorderThickness = new Thickness(1);
            _modeChip.BorderBrush = Palette.Line;
            _modeChip.Background = new SolidColorBrush(Color.FromArgb(160, 5, 5, 6));
            _modeChip.Padding = new Thickness(9, 3, 11, 3);
            _modeChip.VerticalAlignment = VerticalAlignment.Center;
            _modeChip.Margin = new Thickness(0, 0, 8, 0);

            StackPanel chipLine = new StackPanel();
            chipLine.Orientation = Orientation.Horizontal;
            _modeDot = Palette.Dot(Palette.Accent, 6);
            _modeDot.Margin = new Thickness(0, 0, 6, 0);
            chipLine.Children.Add(_modeDot);
            _modeText = Palette.Label("local · offline", 10, Palette.Text, FontWeights.Normal);
            chipLine.Children.Add(_modeText);
            _modeChip.Child = chipLine;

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
            side.Children.Add(BuildOnlineCard());

            _sideScroll = new ScrollViewer();
            _sideScroll.Width = 312;
            _sideScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _sideScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _sideScroll.Content = side;
            Grid.SetColumn(_sideScroll, 1);
            body.Children.Add(_sideScroll);

            // The view follows the window lifetime: a late online reply after
            // the window closed is dropped on the floor.
            Loaded += delegate
            {
                Window owner = Window.GetWindow(this);
                if (owner == null || _closedHooked) return;
                _closedHooked = true;
                owner.Closed += delegate { _closed = true; };
            };

            ResetConversation();
            UpdateOnlineStatus();
            RefreshModeChip();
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
                _updated.Text = "não consegui ler o estado: " + ex.Message;
                return;
            }

            string key = SnapshotKey(snapshot);
            if (!string.Equals(key, _lastStateKey, StringComparison.Ordinal))
            {
                _lastStateKey = key;
                RebuildChecks(snapshot);
            }

            _updated.Text = "atualizado às " + snapshot.CapturedAt;
            RefreshModeChip();
        }

        public void SetVertical(bool vertical)
        {
            if (_sideScroll != null) _sideScroll.Width = vertical ? 236 : 312;
            if (_chatCard != null) _chatCard.Margin = new Thickness(0, 0, vertical ? 10 : 12, 0);
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            Border hero = new Border();
            hero.Margin = new Thickness(0, 0, 0, 12);
            hero.Padding = new Thickness(16, 13, 16, 13);
            hero.CornerRadius = new CornerRadius(12);
            hero.BorderThickness = new Thickness(1);
            hero.BorderBrush = Palette.Line;

            LinearGradientBrush wash = new LinearGradientBrush();
            wash.StartPoint = new Point(0, 0);
            wash.EndPoint = new Point(1, 0);
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(244, 11, 12, 14), 0));
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(210, 11, 12, 14), 0.55));
            wash.GradientStops.Add(new GradientStop(Color.FromArgb(150, 11, 12, 14), 1));
            hero.Background = wash;

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;

            Border markBox = new Border();
            markBox.Width = 40;
            markBox.Height = 40;
            markBox.CornerRadius = new CornerRadius(11);
            markBox.Background = Palette.AccentDim;
            markBox.BorderBrush = Palette.Line;
            markBox.BorderThickness = new Thickness(1);
            markBox.VerticalAlignment = VerticalAlignment.Center;
            markBox.Child = Palette.Icon(IconSpark, 19, Palette.Accent);
            left.Children.Add(markBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(12, 0, 0, 0);

            TextBlock title = Palette.Label("IA", 25, Palette.Text, FontWeights.Bold);
            title.FontFamily = Palette.Display;
            words.Children.Add(title);

            TextBlock sub = Palette.Label(
                "explica o que as flags fazem, diagnostica o BRstrap e ajuda a resolver problemas",
                11.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            words.Children.Add(sub);
            left.Children.Add(words);
            header.Children.Add(left);

            Border pill = new Border();
            pill.Background = new SolidColorBrush(Color.FromArgb(160, 5, 5, 6));
            pill.BorderBrush = Palette.Line;
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(11, 4, 13, 4);
            pill.VerticalAlignment = VerticalAlignment.Center;

            StackPanel pillLine = new StackPanel();
            pillLine.Orientation = Orientation.Horizontal;

            Border dot = Palette.Dot(Palette.Accent, 6);
            dot.Margin = new Thickness(0, 0, 7, 0);
            pillLine.Children.Add(dot);
            pillLine.Children.Add(Palette.Label("offline primeiro · online opcional", 10.5,
                Palette.Text, FontWeights.Normal));
            pill.Child = pillLine;

            Grid.SetColumn(pill, 1);
            header.Children.Add(pill);

            hero.Child = header;
            return hero;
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
            actions.Children.Add(_modeChip);
            actions.Children.Add(_clear);

            StackPanel head = CardHead(IconChat, "CONVERSA",
                "pergunte o nome de uma flag ou descreva o problema do BRstrap", actions);
            root.Children.Add(head);

            Grid.SetRow(_messagesScroll, 1);
            root.Children.Add(_messagesScroll);

            WrapPanel prompts = new WrapPanel();
            prompts.Margin = new Thickness(0, 8, 0, 10);
            AddQuick(prompts, "O que são FastFlags?");
            AddQuick(prompts, "Diagnóstico completo");
            AddQuick(prompts, "Flags não aplicam");
            AddQuick(prompts, "Framecap não mudou");
            AddQuick(prompts, "Modo Desempenho");
            AddQuick(prompts, "Avisos do log");
            Grid.SetRow(prompts, 2);
            root.Children.Add(prompts);

            Grid inputRow = new Grid();
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputRow.Children.Add(_input);
            Grid.SetColumn(_send, 1);
            inputRow.Children.Add(_send);
            Grid.SetRow(inputRow, 3);
            root.Children.Add(inputRow);

            TextBlock note = Palette.Label(
                "A IA local funciona offline com a base do BRstrap e o estado do app. " +
                "No modo online, a sua pergunta e um resumo técnico sem caminhos pessoais são enviados " +
                "ao provedor configurado; a chave nunca entra nos logs.",
                9.5, Palette.Muted, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(note, 4);
            root.Children.Add(note);

            Border card = Palette.Card(root, new Thickness(16, 13, 16, 14));
            card.CornerRadius = new CornerRadius(10);
            card.Margin = new Thickness(0, 0, 12, 0);
            return card;
        }

        private void AddQuick(WrapPanel parent, string question)
        {
            Button button = Palette.MakeButton(question, false);
            button.FontSize = 11;
            button.FontWeight = FontWeights.Normal;
            button.Padding = new Thickness(10, 4, 10, 4);
            button.Margin = new Thickness(0, 0, 6, 6);
            button.Click += delegate
            {
                if (_busy) return;
                Submit(question);
            };
            _quickButtons.Add(button);
            parent.Children.Add(button);
        }

        // ---------- sidebar: live state ----------

        private UIElement BuildStateCard()
        {
            StackPanel content = new StackPanel();

            Button refresh = Palette.MakeButton("Atualizar", false);
            refresh.Padding = new Thickness(9, 4, 9, 4);
            refresh.FontSize = 11;
            refresh.FontWeight = FontWeights.Normal;
            refresh.Margin = new Thickness(0);
            refresh.VerticalAlignment = VerticalAlignment.Center;
            refresh.ToolTip = "Ler o estado agora";
            refresh.Click += delegate { Refresh(); };

            content.Children.Add(CardHead(IconShield, "ESTADO AGORA",
                "checagens ao vivo do BRstrap e do Roblox", refresh));

            StackPanel padded = new StackPanel();
            padded.Margin = new Thickness(0, 11, 0, 0);
            padded.Children.Add(_checks);
            padded.Children.Add(_updated);
            content.Children.Add(padded);

            Border card = SettingsCard(content);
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

        // ---------- sidebar: optional online provider ----------

        private UIElement BuildOnlineCard()
        {
            StackPanel body = new StackPanel();

            Grid toggleRow = new Grid();
            toggleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toggleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel toggleWords = new StackPanel();
            toggleWords.Children.Add(Palette.Label("Usar IA online", 12, Palette.Text, FontWeights.SemiBold));
            TextBlock toggleHint = Palette.Label(
                "envia a pergunta e um resumo técnico do app ao provedor configurado",
                10.5, Palette.Muted, FontWeights.Normal);
            toggleHint.Margin = new Thickness(0, 3, 10, 0);
            toggleHint.TextWrapping = TextWrapping.Wrap;
            toggleWords.Children.Add(toggleHint);
            toggleRow.Children.Add(toggleWords);

            _onlineSwitch.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_onlineSwitch, 1);
            toggleRow.Children.Add(_onlineSwitch);
            body.Children.Add(toggleRow);
            body.Children.Add(Palette.Divider());

            body.Children.Add(FieldLabel("ENDPOINT (OPENAI-COMPATÍVEL)"));
            body.Children.Add(_endpoint);

            body.Children.Add(FieldLabel("MODELO"));
            body.Children.Add(_model);

            body.Children.Add(FieldLabel("CHAVE DA API"));
            body.Children.Add(_key);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            _save.Padding = new Thickness(12, 5, 12, 5);
            _test.Padding = new Thickness(12, 5, 12, 5);
            buttons.Children.Add(_save);
            buttons.Children.Add(_test);
            body.Children.Add(buttons);

            body.Children.Add(_onlineStatus);

            TextBlock note = Palette.Label(
                "A chave fica protegida pelo Windows (DPAPI) em ai-settings.json e nunca vai para os logs. " +
                "Se a IA online falhar ou faltar configuração, a IA local responde.",
                9.5, Palette.Muted, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(note);

            StackPanel content = new StackPanel();
            content.Children.Add(CardHead(IconCloud, "IA ONLINE (OPCIONAL)",
                "provedor no formato OpenAI", null));

            StackPanel padded = new StackPanel();
            padded.Margin = new Thickness(0, 11, 0, 0);
            padded.Children.Add(body);
            content.Children.Add(padded);

            Border card = SettingsCard(content);
            return card;
        }

        private static TextBlock FieldLabel(string text)
        {
            TextBlock label = Palette.Label(text, 8.5, Palette.Muted, FontWeights.SemiBold);
            label.Margin = new Thickness(0, 10, 0, 4);
            return label;
        }

        private void SaveAiSettings()
        {
            try { _ai.Save(); }
            catch (Exception ex)
            {
                _onlineStatus.Text = "não consegui salvar: " + ex.Message;
                _onlineStatus.Foreground = Palette.Bad;
            }
        }

        private void UpdateOnlineStatus()
        {
            string problem = AssistantOnline.Validate(_ai.Endpoint, _ai.Model, _ai.ApiKey);
            if (_ai.Online && problem.Length > 0)
            {
                _onlineStatus.Text = "configuração incompleta: " + problem +
                    ". A IA local continua respondendo.";
                _onlineStatus.Foreground = Palette.Amber;
            }
            else if (_ai.Online)
            {
                _onlineStatus.Text = "salvo · IA online ativa com " + _ai.Model.Trim();
                _onlineStatus.Foreground = Palette.Good;
            }
            else
            {
                _onlineStatus.Text = "salvo · IA online desligada; usando a IA local";
                _onlineStatus.Foreground = Palette.Muted;
            }
        }

        private void RefreshModeChip()
        {
            string problem = AssistantOnline.Validate(_ai.Endpoint, _ai.Model, _ai.ApiKey);
            bool online = _ai.Online && problem.Length == 0;
            if (online)
            {
                _modeDot.Background = Palette.Good;
                string model = (_ai.Model ?? string.Empty).Trim();
                if (model.Length > 22) model = model.Substring(0, 21) + "…";
                _modeText.Text = "online · " + model;
                _modeChip.ToolTip = "As perguntas usam o provedor online configurado; se falhar, a IA local responde.";
            }
            else
            {
                _modeDot.Background = Palette.Accent;
                _modeText.Text = "local · offline";
                _modeChip.ToolTip = _ai.Online
                    ? "IA online ligada, mas a configuração está incompleta: " + problem
                    : "A IA local responde sem internet usando a base do BRstrap e o estado do app.";
            }
        }

        private void TestConnection()
        {
            if (_testing) return;

            string endpoint = _endpoint.Text.Trim();
            string model = _model.Text.Trim();
            string apiKey = _key.Password;
            string problem = AssistantOnline.Validate(endpoint, model, apiKey);
            if (problem.Length > 0)
            {
                _onlineStatus.Text = "não deu para testar: " + problem;
                _onlineStatus.Foreground = Palette.Amber;
                return;
            }

            _testing = true;
            _test.IsEnabled = false;
            _onlineStatus.Text = "testando conexão com " + model + "…";
            _onlineStatus.Foreground = Palette.Muted;

            DateTime started = DateTime.UtcNow;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                string answer = null;
                try
                {
                    answer = AssistantOnline.Ask(endpoint, model, apiKey,
                        "Você é um teste de conexão. Responda apenas: OK.",
                        "Responda apenas: OK.", out error, 20000);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                double elapsed = (DateTime.UtcNow - started).TotalSeconds;
                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_closed) return;
                        _testing = false;
                        _test.IsEnabled = true;
                        if (!string.IsNullOrEmpty(answer))
                        {
                            _onlineStatus.Text = "conexão ok em " +
                                elapsed.ToString("0.0", CultureInfo.InvariantCulture) + " s · resposta recebida";
                            _onlineStatus.Foreground = Palette.Good;
                        }
                        else
                        {
                            _onlineStatus.Text = "falhou: " +
                                (string.IsNullOrEmpty(error) ? "sem resposta do provedor" : error);
                            _onlineStatus.Foreground = Palette.Bad;
                        }
                    }));
                }
                catch (Exception)
                {
                }
            });
        }

        // ---------- conversation ----------

        private void ResetConversation()
        {
            _messages.Children.Clear();
            _typing = null;
            AddAssistant(_engine.Welcome, "IA LOCAL");
        }

        private void SendCurrent()
        {
            if (_busy) return;
            string text = _input.Text.Trim();
            if (text.Length == 0) return;
            _input.Text = string.Empty;
            Submit(text);
        }

        private void Submit(string question)
        {
            if (_busy) return;
            question = (question ?? string.Empty).Trim();
            if (question.Length == 0) return;

            AddUser(question);

            if (_ai.Online)
            {
                string problem = AssistantOnline.Validate(_ai.Endpoint, _ai.Model, _ai.ApiKey);
                if (problem.Length == 0)
                {
                    string systemPrompt = null;
                    try { systemPrompt = _engine.BuildOnlineSystemPrompt(question); }
                    catch (Exception) { systemPrompt = null; }

                    if (systemPrompt != null)
                    {
                        AskOnline(question, systemPrompt);
                        return;
                    }
                    problem = "não consegui montar o contexto";
                }

                AddNote("IA online indisponível (" + problem + ") — respondendo com a IA local.");
            }

            AnswerLocally(question);
        }

        private void AskOnline(string question, string systemPrompt)
        {
            string endpoint = _ai.Endpoint;
            string model = _ai.Model;
            string apiKey = _ai.ApiKey;

            SetBusy(true);
            _typing = AddTyping("consultando " + model.Trim() + "…");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                string answer = null;
                try
                {
                    answer = AssistantOnline.Ask(endpoint, model, apiKey, systemPrompt,
                        question, out error, 45000);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        FinishOnline(question, answer, error);
                    }));
                }
                catch (Exception)
                {
                }
            });
        }

        private void FinishOnline(string question, string answer, string error)
        {
            if (_closed) return;

            RemoveTyping();
            SetBusy(false);

            if (!string.IsNullOrEmpty(answer))
            {
                AddAssistant(answer, "IA ONLINE");
                return;
            }

            AddNote("IA online falhou: " +
                (string.IsNullOrEmpty(error) ? "sem resposta do provedor" : error) +
                " — usando a IA local.");
            AnswerLocally(question);
        }

        private void AnswerLocally(string question)
        {
            string answer;
            try { answer = _engine.AnswerLocal(question); }
            catch (Exception ex) { answer = "Não consegui responder agora: " + ex.Message; }
            AddAssistant(answer, "IA LOCAL");
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _send.IsEnabled = !busy;
            _send.Content = busy ? "Consultando…" : "Enviar";
            _clear.IsEnabled = !busy;
        }

        private void AddUser(string text)
        {
            Border bubble = new Border();
            bubble.Background = Palette.AccentDim;
            bubble.BorderBrush = UserBubbleBorder;
            bubble.BorderThickness = new Thickness(1);
            bubble.CornerRadius = new CornerRadius(10);
            bubble.Padding = new Thickness(12, 8, 12, 9);
            bubble.Margin = new Thickness(0, 0, 0, 8);
            bubble.HorizontalAlignment = HorizontalAlignment.Right;
            bubble.MaxWidth = 560;

            TextBlock body = Palette.Label(text, 12.5, Palette.Text, FontWeights.Normal);
            body.TextWrapping = TextWrapping.Wrap;
            body.LineHeight = 18.5;
            body.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            bubble.Child = body;

            _messages.Children.Add(bubble);
            ScrollToEnd();
        }

        private void AddAssistant(string text, string eyebrow)
        {
            Border bubble = BuildAssistantBubble(eyebrow);
            StackPanel content = (StackPanel)bubble.Child;
            content.Children.Add(BodyText(text));
            _messages.Children.Add(bubble);
            ScrollToEnd();
        }

        private Border AddTyping(string text)
        {
            Border bubble = BuildAssistantBubble("IA ONLINE");
            StackPanel content = (StackPanel)bubble.Child;
            TextBlock body = Palette.Label(text, 11.5, Palette.Muted, FontWeights.Normal);
            body.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(body);
            _messages.Children.Add(bubble);
            ScrollToEnd();
            return bubble;
        }

        private void RemoveTyping()
        {
            if (_typing == null) return;
            _messages.Children.Remove(_typing);
            _typing = null;
        }

        private void AddNote(string text)
        {
            TextBlock note = Palette.Label(text, 10.5, Palette.Amber, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            note.TextAlignment = TextAlignment.Center;
            note.Margin = new Thickness(10, 0, 10, 8);
            _messages.Children.Add(note);
            ScrollToEnd();
        }

        private static Border BuildAssistantBubble(string eyebrow)
        {
            Border bubble = new Border();
            bubble.Background = Palette.PanelAlt;
            bubble.BorderBrush = Palette.Line;
            bubble.BorderThickness = new Thickness(1);
            bubble.CornerRadius = new CornerRadius(10);
            bubble.Padding = new Thickness(12, 9, 12, 10);
            bubble.Margin = new Thickness(0, 0, 0, 8);
            bubble.HorizontalAlignment = HorizontalAlignment.Left;
            bubble.MaxWidth = 660;

            StackPanel content = new StackPanel();
            TextBlock tag = Palette.Label(eyebrow, 8.5, Palette.Accent, FontWeights.SemiBold);
            tag.Margin = new Thickness(0, 0, 0, 4);
            content.Children.Add(tag);
            bubble.Child = content;
            return bubble;
        }

        private static TextBlock BodyText(string text)
        {
            TextBlock body = Palette.Label(text, 12.5, Palette.Text, FontWeights.Normal);
            body.TextWrapping = TextWrapping.Wrap;
            body.LineHeight = 18.5;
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

        // ---------- shared card chrome (matches Settings/Home) ----------

        private static Border SettingsCard(UIElement content)
        {
            Border card = Palette.Card(content, new Thickness(16, 13, 16, 14));
            card.CornerRadius = new CornerRadius(10);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private static StackPanel CardHead(string icon, string title, string hint,
            FrameworkElement right)
        {
            StackPanel wrapper = new StackPanel();

            Border tick = new Border();
            tick.Width = 22;
            tick.Height = 2;
            tick.CornerRadius = new CornerRadius(1);
            tick.Background = Palette.Accent;
            tick.HorizontalAlignment = HorizontalAlignment.Left;
            tick.Margin = new Thickness(0, 0, 0, 9);
            wrapper.Children.Add(tick);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid left = new Grid();
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border iconBox = new Border();
            iconBox.Width = 24;
            iconBox.Height = 24;
            iconBox.CornerRadius = new CornerRadius(7);
            iconBox.Background = Palette.AccentDim;
            iconBox.Margin = new Thickness(0, 2, 9, 0);
            iconBox.VerticalAlignment = VerticalAlignment.Top;
            iconBox.Child = Palette.Icon(icon, 12, Palette.Accent);
            left.Children.Add(iconBox);

            StackPanel words = new StackPanel();
            words.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(words, 1);

            TextBlock titleBlock = Palette.Label(title, 9.5, Palette.Muted, FontWeights.SemiBold);
            words.Children.Add(titleBlock);

            if (!string.IsNullOrEmpty(hint))
            {
                TextBlock hintBlock = Palette.Label(hint, 10.5, Palette.Muted, FontWeights.Normal);
                hintBlock.Margin = new Thickness(0, 2, 0, 0);
                hintBlock.TextWrapping = TextWrapping.Wrap;
                words.Children.Add(hintBlock);
            }
            left.Children.Add(words);
            row.Children.Add(left);

            if (right != null)
            {
                right.VerticalAlignment = VerticalAlignment.Center;
                right.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetColumn(right, 1);
                row.Children.Add(right);
            }

            wrapper.Children.Add(row);
            return wrapper;
        }

        private static Brush Freeze(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
