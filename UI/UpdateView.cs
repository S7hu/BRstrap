// Update page: keeps BRstrap on the newest release published on GitHub.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class UpdateView : Grid
    {
        private readonly AppState _state;
        private readonly bool _preview;

        private readonly TextBlock _installedValue;
        private readonly TextBlock _latestValue;
        private readonly TextBlock _status;
        private readonly ProgressBar _progress;
        private readonly Button _check;
        private readonly Button _install;
        private readonly Button _open;
        private readonly TextBox _notes;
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
            _progress = MakeProgressBar();

            _notes = Palette.MakeField("as notas da release aparecem aqui");
            _notes.IsReadOnly = true;
            _notes.AcceptsReturn = true;
            _notes.TextWrapping = TextWrapping.Wrap;
            _notes.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _notes.Height = 170;
            _notes.Margin = new Thickness(0, 6, 0, 0);
            _notes.FontSize = 11;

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
            StackPanel head = new StackPanel();
            head.Margin = new Thickness(0, 0, 0, 14);
            head.Children.Add(Palette.Label("ATUALIZAÇÕES", 26, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label("mantenha o BRstrap na versão mais recente", 11.5,
                Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 1, 0, 0);
            head.Children.Add(sub);
            return head;
        }

        private UIElement BuildVersionCard()
        {
            StackPanel body = new StackPanel();

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel installed = new StackPanel();
            installed.Children.Add(Palette.Label("INSTALADA", 9, Palette.Muted, FontWeights.SemiBold));
            installed.Children.Add(_installedValue);
            row.Children.Add(installed);

            TextBlock arrow = Palette.Label("→", 18, Palette.Muted, FontWeights.Normal);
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

            return Palette.Card(body);
        }

        private UIElement BuildAutoCard()
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel text = new StackPanel();
            text.Children.Add(Palette.Label("verificar ao abrir", 12, Palette.Text,
                FontWeights.SemiBold));
            TextBlock hint = Palette.Label(
                "consulta o GitHub quando o app inicia e ao abrir esta página; " +
                "se houver versão nova, o log avisa",
                10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(0, 3, 14, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(hint);
            row.Children.Add(text);

            Grid.SetColumn(_auto, 1);
            row.Children.Add(_auto);

            Border card = Palette.Card(row);
            card.Margin = new Thickness(0, 8, 0, 0);
            return card;
        }

        private UIElement BuildNotesCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.Label("NOVIDADES", 9.5, Palette.Muted, FontWeights.SemiBold));
            body.Children.Add(_notes);
            Border card = Palette.Card(body);
            card.Margin = new Thickness(0, 8, 0, 0);
            return card;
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
            _notes.Text = string.IsNullOrEmpty(release.Notes)
                ? "sem notas da release" : release.Notes;

            int order = AppUpdater.CompareVersions(release.Version, AppIcon.Version);
            if (order > 0)
            {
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
