// Update page: keeps BRstrap on the newest release published on GitHub.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class UpdateView : Grid
    {
        private const string IconUpdate =
            "M12 3 A9 9 0 1 0 21 12 M21 3 V9 H15";
        private const string IconAuto =
            "M12 8 V12 L15 14 M12 3 A9 9 0 1 0 21 12 M21 3 V9 H15";
        private const string IconNotes =
            "M6 3 H18 V21 H6 Z M9 8 H15 M9 12 H15 M9 16 H13";

        private readonly AppState _state;
        private readonly bool _preview;

        private readonly TextBlock _installedValue;
        private readonly TextBlock _latestValue;
        private readonly TextBlock _status;
        private readonly TextBlock _arrow;
        private readonly ProgressBar _progress;
        private readonly Button _check;
        private readonly Button _install;
        private readonly Button _open;
        private readonly StackPanel _notes;
        private readonly ToggleSwitch _auto;

        private AppRelease _release;
        private WebClient _client;
        private bool _checking;
        private bool _downloading;
        private bool _autoChecked;

        public UpdateView(AppState state, bool preview)
        {
            _state = state;
            _preview = preview;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _installedValue = Palette.MonoLabel("v" + AppIcon.Version, 24, Palette.Text);
            _latestValue = Palette.MonoLabel("—", 24, Palette.Muted);
            _status = Palette.Label("pronto para verificar", 11, Palette.Muted, FontWeights.Normal);
            _status.TextWrapping = TextWrapping.Wrap;
            _arrow = Palette.Label("→", 18, Palette.Muted, FontWeights.Normal);
            _progress = MakeProgressBar();

            _notes = new StackPanel();

            _check = Palette.MakeButton("Verificar agora", true);
            _check.Click += delegate { Check(); };

            _install = Palette.MakeButton("Baixar e instalar", true);
            _install.IsEnabled = false;
            _install.Click += delegate { Install(); };

            _open = Palette.MakeButton("Abrir release", false);
            _open.Click += delegate { OpenPage(); };

            _auto = new ToggleSwitch(_state.Settings.AutoUpdateCheck);
            _auto.VerticalAlignment = VerticalAlignment.Center;
            _auto.Changed += delegate
            {
                _state.Settings.AutoUpdateCheck = _auto.IsOn;
                _state.Settings.Save();
                _state.Log("INFO", "atualizações: verificação automática " +
                    (_auto.IsOn ? "ligada" : "desligada"));
                if (_auto.IsOn) Check();
            };

            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            Children.Add(header);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

            StackPanel content = new StackPanel();
            content.Children.Add(BuildVersionCard());
            content.Children.Add(BuildAutoCard());
            content.Children.Add(BuildNotesCard());
            scroll.Content = content;

            Grid.SetRow(scroll, 1);
            Children.Add(scroll);

            RenderNotes(string.Empty);
            Refresh();
        }

        // Called every time the page is shown.
        public void Refresh()
        {
            _installedValue.Text = "v" + AppIcon.Version;
            if (_preview) return;
            if (_state.Settings.AutoUpdateCheck && !_autoChecked && !_checking && !_downloading)
                Check();
        }

        private UIElement BuildHeader()
        {
            return Palette.Hero("ATUALIZAÇÕES",
                "mantenha o BRstrap na versão mais recente", IconUpdate,
                Palette.Pill("v" + AppIcon.Version, Palette.Accent, true), 7);
        }

        private UIElement BuildVersionCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconUpdate, "VERSÃO",
                "instalada e a publicada no GitHub", null));

            Grid row = new Grid();
            row.Margin = new Thickness(0, 10, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel installed = new StackPanel();
            installed.Children.Add(Palette.Label("INSTALADA", 9, Palette.Muted, FontWeights.SemiBold));
            installed.Children.Add(_installedValue);
            row.Children.Add(installed);

            TextBlock arrow = _arrow;
            arrow.Margin = new Thickness(18, 18, 18, 0);
            Grid.SetColumn(arrow, 1);
            row.Children.Add(arrow);

            StackPanel latest = new StackPanel();
            latest.Children.Add(Palette.Label("MAIS RECENTE", 9, Palette.Muted, FontWeights.SemiBold));
            latest.Children.Add(_latestValue);
            Grid.SetColumn(latest, 2);
            row.Children.Add(latest);

            body.Children.Add(row);

            _status.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(_status);
            body.Children.Add(_progress);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.Margin = new Thickness(0, 12, 0, 0);
            buttons.Children.Add(_check);
            buttons.Children.Add(_install);
            buttons.Children.Add(_open);
            body.Children.Add(buttons);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 0, 3);
        }

        private UIElement BuildAutoCard()
        {
            StackPanel body = new StackPanel();

            body.Children.Add(Palette.CardHead(IconAuto, "VERIFICAÇÃO AUTOMÁTICA",
                "mantém o BRstrap atualizado sem sair do app", _auto));

            TextBlock hint = Palette.Label(
                "consulta o GitHub quando o app inicia e ao abrir esta página. " +
                "se houver versão nova, o log avisa.",
                10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(0, 10, 0, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(hint);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return Palette.WithShine(card, 1, 3);
        }

        private UIElement BuildNotesCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconNotes, "NOVIDADES",
                "notas da release publicada no GitHub", null));
            _notes.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(_notes);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 0);
            return Palette.WithShine(card, 2, 3);
        }

        // ---------- release notes ----------

        // GitHub sends Markdown. Render the subset releases use (headings,
        // bullets, bold, code, links, quotes and rules) with the app's theme
        // instead of showing raw asterisks in a text box.
        private void RenderNotes(string markdown)
        {
            _notes.Children.Clear();

            string text = (markdown ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
            if (text.Trim().Length == 0)
            {
                _notes.Children.Add(Palette.Label("sem notas da release", 11,
                    Palette.Muted, FontWeights.Normal));
                return;
            }

            string[] lines = text.Split('\n');
            bool inCode = false;
            for (int i = 0; i < lines.Length && i < 600; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();

                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    inCode = !inCode;
                    continue;
                }

                if (inCode)
                {
                    AddCodeLine(line);
                    continue;
                }

                if (trimmed.Length == 0) continue;

                if (trimmed == "---" || trimmed == "***" || trimmed == "___")
                {
                    Border rule = new Border();
                    rule.Height = 1;
                    rule.Background = Palette.Line;
                    rule.Margin = new Thickness(0, 8, 0, 8);
                    _notes.Children.Add(rule);
                    continue;
                }

                if (trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    int level = 0;
                    while (level < trimmed.Length && trimmed[level] == '#') level++;
                    string headText = trimmed.Substring(level).Trim();

                    double size = level <= 1 ? 17 : level == 2 ? 14.5 : level == 3 ? 12.5 : 11.5;
                    Brush colour = level <= 2 ? Palette.Text : Palette.Muted;
                    TextBlock head = Palette.Label(string.Empty, size, colour, FontWeights.Bold);
                    head.TextWrapping = TextWrapping.Wrap;
                    head.Margin = new Thickness(0, level <= 2 ? 10 : 6, 0, 4);
                    AddInline(head, headText);
                    _notes.Children.Add(head);
                    continue;
                }

                if (trimmed.StartsWith(">", StringComparison.Ordinal))
                {
                    Border quote = new Border();
                    quote.BorderBrush = Palette.Accent;
                    quote.BorderThickness = new Thickness(2, 0, 0, 0);
                    quote.Padding = new Thickness(9, 2, 0, 2);
                    quote.Margin = new Thickness(0, 4, 0, 4);

                    TextBlock body = Palette.Label(string.Empty, 11, Palette.Muted,
                        FontWeights.Normal);
                    body.TextWrapping = TextWrapping.Wrap;
                    AddInline(body, trimmed.Substring(1).Trim());
                    quote.Child = body;
                    _notes.Children.Add(quote);
                    continue;
                }

                int indent = line.Length - line.TrimStart().Length;
                string marker = null;
                string itemText = null;

                if (trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                    trimmed.StartsWith("* ", StringComparison.Ordinal) ||
                    trimmed.StartsWith("+ ", StringComparison.Ordinal))
                {
                    marker = "•";
                    itemText = trimmed.Substring(2);
                }
                else
                {
                    int dot = trimmed.IndexOf(". ", StringComparison.Ordinal);
                    if (dot > 0 && dot <= 3)
                    {
                        bool digits = true;
                        for (int d = 0; d < dot; d++)
                            if (!char.IsDigit(trimmed[d])) { digits = false; break; }
                        if (digits)
                        {
                            marker = trimmed.Substring(0, dot + 1);
                            itemText = trimmed.Substring(dot + 2);
                        }
                    }
                }

                if (itemText != null)
                {
                    AddBullet(marker, itemText, Math.Min(indent / 2, 4));
                    continue;
                }

                TextBlock paragraph = Palette.Label(string.Empty, 11, Palette.Text,
                    FontWeights.Normal);
                paragraph.TextWrapping = TextWrapping.Wrap;
                paragraph.Margin = new Thickness(0, 2, 0, 2);
                AddInline(paragraph, trimmed);
                _notes.Children.Add(paragraph);
            }
        }

        private void AddBullet(string marker, string text, int depth)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(depth * 14, 1, 0, 3);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(17) });
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            TextBlock dot = Palette.Label(marker, 11, Palette.Accent, FontWeights.Bold);
            dot.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(dot);

            TextBlock body = Palette.Label(string.Empty, 11, Palette.Text, FontWeights.Normal);
            body.TextWrapping = TextWrapping.Wrap;
            AddInline(body, text);
            Grid.SetColumn(body, 1);
            row.Children.Add(body);

            _notes.Children.Add(row);
        }

        private void AddCodeLine(string line)
        {
            Border shell = new Border();
            shell.Background = Palette.PanelAlt;
            shell.Padding = new Thickness(8, 2, 8, 2);

            TextBlock code = Palette.MonoLabel(line.Length == 0 ? " " : line, 10.5,
                Palette.Text);
            code.TextWrapping = TextWrapping.NoWrap;
            shell.Child = code;
            _notes.Children.Add(shell);
        }

        // Inline subset: **bold**, `code`, [text](url) and bare http(s) links.
        private static void AddInline(TextBlock block, string text)
        {
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == '[')
                {
                    int close = text.IndexOf(']', i + 1);
                    if (close > i && close + 1 < text.Length && text[close + 1] == '(')
                    {
                        int end = text.IndexOf(')', close + 2);
                        if (end > close)
                        {
                            string label = text.Substring(i + 1, close - i - 1);
                            string url = text.Substring(close + 2, end - close - 2).Trim();
                            block.Inlines.Add(Link(label, url));
                            i = end + 1;
                            continue;
                        }
                    }
                }

                if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
                {
                    int end = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                    if (end > i + 1)
                    {
                        Run bold = new Run(text.Substring(i + 2, end - i - 2));
                        bold.FontWeight = FontWeights.Bold;
                        block.Inlines.Add(bold);
                        i = end + 2;
                        continue;
                    }
                }

                if (text[i] == '`')
                {
                    int end = text.IndexOf('`', i + 1);
                    if (end > i)
                    {
                        Run code = new Run(text.Substring(i + 1, end - i - 1));
                        code.FontFamily = Palette.Mono;
                        code.Foreground = Palette.Accent;
                        block.Inlines.Add(code);
                        i = end + 1;
                        continue;
                    }
                }

                if (text[i] == 'h' &&
                    (StartsWith(text, i, "https://") || StartsWith(text, i, "http://")))
                {
                    int end = i;
                    while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
                    string url = text.Substring(i, end - i).TrimEnd('.', ',', ')', ';');
                    block.Inlines.Add(Link(url, url));
                    i += url.Length;
                    continue;
                }

                int next = i + 1;
                while (next < text.Length && text[next] != '[' && text[next] != '*' &&
                       text[next] != '`' && text[next] != 'h')
                    next++;
                block.Inlines.Add(new Run(text.Substring(i, next - i)));
                i = next;
            }
        }

        private static bool StartsWith(string text, int index, string value)
        {
            return index + value.Length <= text.Length &&
                string.Compare(text, index, value, 0, value.Length,
                    StringComparison.OrdinalIgnoreCase) == 0;
        }

        private static Hyperlink Link(string label, string url)
        {
            Hyperlink link = new Hyperlink(new Run(label));
            link.Foreground = Palette.Accent;
            link.TextDecorations = TextDecorations.Underline;

            if (!string.IsNullOrEmpty(url) &&
                (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                 url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            {
                link.NavigateUri = new Uri(url);
                link.RequestNavigate += delegate(object sender,
                    System.Windows.Navigation.RequestNavigateEventArgs e)
                {
                    try
                    {
                        Process.Start(e.Uri.AbsoluteUri);
                    }
                    catch (Exception)
                    {
                    }
                    e.Handled = true;
                };
            }

            return link;
        }

        // ---------- actions ----------

        private void Check()
        {
            if (_preview || _checking || _downloading) return;

            _autoChecked = true;
            _checking = true;
            _check.IsEnabled = false;
            _install.IsEnabled = false;
            _status.Text = "consultando o GitHub…";
            _status.Foreground = Palette.Muted;

            Thread thread = new Thread(delegate()
            {
                AppRelease release = null;
                string error = null;
                try
                {
                    release = AppUpdater.FetchLatest();
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate { OnChecked(release, error); }));
                }
                catch (Exception)
                {
                    // The window closed while the request was running.
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void OnChecked(AppRelease release, string error)
        {
            _checking = false;
            _check.IsEnabled = true;

            if (error != null)
            {
                _status.Text = "não verificou: " + error;
                _status.Foreground = Palette.Bad;
                _state.Log("WARN", "atualização: " + error);
                return;
            }

            _release = release;
            _latestValue.Text = release.Tag.Length > 0 ? release.Tag : "v" + release.Version;
            RenderNotes(release.Notes);

            int order = AppUpdater.CompareVersions(release.Version, AppIcon.Version);
            if (order > 0)
            {
                _arrow.Foreground = Palette.Amber;
                _status.Text = "nova versão disponível: " + release.Version +
                    " (instalada: " + AppIcon.Version + ")";
                _status.Foreground = Palette.Amber;
                _install.Content = release.AssetUrl.Length > 0
                    ? "Baixar e instalar " + release.Version
                    : "Release sem instalador .exe";
                _install.IsEnabled = release.AssetUrl.Length > 0;
                _state.Log("INFO", "atualização disponível: " + release.Version +
                    " (instalada: " + AppIcon.Version + ")");
            }
            else
            {
                _arrow.Foreground = Palette.Good;
                _status.Text = "você está na versão mais recente";
                _status.Foreground = Palette.Good;
                _install.IsEnabled = false;
                _state.Log("INFO", "atualização: já está na versão mais recente");
            }
        }

        private void Install()
        {
            if (_release == null || _downloading) return;
            if (string.IsNullOrEmpty(_release.AssetUrl))
            {
                _status.Text = "a release mais recente não tem instalador .exe";
                _status.Foreground = Palette.Bad;
                return;
            }

            string path = AppUpdater.InstallerPath(_release);
            _downloading = true;
            _check.IsEnabled = false;
            _install.IsEnabled = false;
            _open.IsEnabled = false;
            _progress.Visibility = Visibility.Visible;
            _progress.Value = 0;
            _status.Text = "baixando o instalador… 0%";
            _status.Foreground = Palette.Muted;
            _state.Log("INFO", "atualização: baixando " + _release.AssetName);

            WebClient client = new WebClient();
            client.Headers.Add("User-Agent", AppUpdater.UserAgent);
            client.DownloadProgressChanged += delegate(object sender, DownloadProgressChangedEventArgs e)
            {
                _progress.Value = e.ProgressPercentage;
                _status.Text = "baixando o instalador… " + e.ProgressPercentage + "%";
            };
            client.DownloadFileCompleted += delegate(object sender, AsyncCompletedEventArgs e)
            {
                _client = null;
                try
                {
                    client.Dispose();
                }
                catch (Exception)
                {
                }
                if (e.Error != null)
                {
                    ResetDownload("não baixou: " + e.Error.Message, Palette.Bad);
                    return;
                }
                if (e.Cancelled)
                {
                    ResetDownload("download cancelado", Palette.Muted);
                    return;
                }

                _progress.Value = 100;
                _status.Text = "instalador baixado; pronto para instalar";
                _status.Foreground = Palette.Good;
                _state.Log("OK", "atualização: instalador baixado em " + path);
                RunInstaller(path);
            };

            _client = client;
            try
            {
                client.DownloadFileAsync(new Uri(_release.AssetUrl), path);
            }
            catch (Exception ex)
            {
                _client = null;
                try
                {
                    client.Dispose();
                }
                catch (Exception)
                {
                }
                ResetDownload("não baixou: " + ex.Message, Palette.Bad);
            }
        }

        private void RunInstaller(string path)
        {
            MessageBoxResult answer = MessageBox.Show(Window.GetWindow(this),
                "O BRstrap vai fechar, instalar a versão " + _release.Version +
                " e abrir de novo.\n\nContinuar?",
                "Atualizar BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (answer != MessageBoxResult.Yes)
            {
                _downloading = false;
                _check.IsEnabled = true;
                _install.IsEnabled = true;
                _open.IsEnabled = true;
                _status.Text = "instalador pronto: " + Path.GetFileName(path);
                _status.Foreground = Palette.Muted;
                return;
            }

            try
            {
                ProcessStartInfo info = new ProcessStartInfo(path);
                info.Arguments = "--install --silent";
                info.UseShellExecute = true;
                info.WorkingDirectory = Path.GetDirectoryName(path);
                Process.Start(info);
            }
            catch (Exception ex)
            {
                ResetDownload("não iniciou o instalador: " + ex.Message, Palette.Bad);
                return;
            }

            // The setup replaces the exe and reopens it; leaving now releases
            // the files it needs.
            _state.Save();
            _state.Settings.Save();
            Application.Current.Shutdown();
        }

        private void OpenPage()
        {
            string url = _release != null && !string.IsNullOrEmpty(_release.PageUrl)
                ? _release.PageUrl : AppUpdater.ReleasesPage;
            try
            {
                Process.Start(url);
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "não abriu a página da release: " + ex.Message);
            }
        }

        private void ResetDownload(string message, Brush colour)
        {
            _downloading = false;
            _progress.Visibility = Visibility.Collapsed;
            _status.Text = message;
            _status.Foreground = colour;
            _check.IsEnabled = true;
            _install.IsEnabled = _release != null && _release.AssetUrl.Length > 0;
            _open.IsEnabled = true;
            _state.Log("WARN", "atualização: " + message);
        }

        // ---------- skin ----------

        private static ProgressBar MakeProgressBar()
        {
            ProgressBar bar = new ProgressBar();
            bar.Height = 4;
            bar.Margin = new Thickness(0, 8, 0, 0);
            bar.Minimum = 0;
            bar.Maximum = 100;
            bar.Visibility = Visibility.Collapsed;
            bar.Foreground = Palette.Accent;
            bar.Background = Palette.PanelAlt;
            bar.BorderThickness = new Thickness(0);

            try
            {
                bar.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                    " xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
                    " TargetType='ProgressBar'>" +
                    "  <Grid x:Name='PART_Track'>" +
                    "    <Border Background='{TemplateBinding Background}' CornerRadius='2'/>" +
                    "    <Border x:Name='PART_Indicator' Background='{TemplateBinding Foreground}'" +
                    "            CornerRadius='2' HorizontalAlignment='Left'/>" +
                    "  </Grid>" +
                    "</ControlTemplate>");
            }
            catch (Exception)
            {
                // The stock template still works if parsing ever fails.
            }

            return bar;
        }
    }
}
