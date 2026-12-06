// Logs page: every flag, memory and file event in one scrollable view.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class LogsView : Grid
    {
        private readonly AppState _state;
        private readonly TextBox _search;
        private readonly ComboBox _level;
        private readonly ListBox _list;
        private readonly ObservableCollection<LogRow> _rows = new ObservableCollection<LogRow>();
        private readonly ListCollectionView _view;
        private readonly TextBlock _count;
        private readonly TextBlock _empty;
        private readonly TextBlock _path;
        private readonly ToggleSwitch _whiteLogs;
        private int _liveAdded;

        public LogsView(AppState state)
        {
            _state = state;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _search = Palette.MakeField("buscar nos logs");
            _search.TextChanged += delegate { ApplyFilter(); };

            _level = Palette.MakeCombo("Todos", "INFO", "OK", "WARN", "ERRO");
            _level.Width = 132;
            _level.SelectionChanged += delegate { ApplyFilter(); };

            _count = Palette.Label(string.Empty, 11.5, Palette.Muted, FontWeights.Normal);
            _path = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _path.TextTrimming = TextTrimming.CharacterEllipsis;
            _path.VerticalAlignment = VerticalAlignment.Center;

            _whiteLogs = new ToggleSwitch(_state.Settings.WhiteLogs);
            _whiteLogs.ToolTip = "deixa todo o texto das logs em branco";
            _whiteLogs.Changed += delegate
            {
                _state.Settings.WhiteLogs = _whiteLogs.IsOn;
                _state.Settings.Save();
                _list.ItemTemplate = RowTemplate(_whiteLogs.IsOn);
            };

            _view = new ListCollectionView(_rows);
            _view.Filter = Filter;
            LoadHistory();
            AppendNewLogs();

            _list = new ListBox();
            _list.ItemsSource = _view;
            _list.Background = Brushes.Transparent;
            _list.BorderThickness = new Thickness(0);
            _list.Foreground = Palette.Text;
            _list.FontFamily = Palette.Ui;
            _list.ItemTemplate = RowTemplate(_state.Settings.WhiteLogs);
            _list.ItemContainerStyle = RowStyle();
            _list.SelectionMode = SelectionMode.Single;
            _list.Padding = new Thickness(0);
            _list.Margin = new Thickness(0);
            VirtualizingStackPanel.SetIsVirtualizing(_list, true);
            VirtualizingStackPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_list, true);
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(_list, ScrollBarVisibility.Auto);

            _empty = Palette.Label("nenhuma log ainda", 11.5, Palette.Muted, FontWeights.Normal);
            _empty.HorizontalAlignment = HorizontalAlignment.Center;
            _empty.VerticalAlignment = VerticalAlignment.Center;
            _empty.IsHitTestVisible = false;

            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            Children.Add(header);

            UIElement filters = BuildFilters();
            Grid.SetRow(filters, 1);
            Children.Add(filters);

            UIElement tableHeader = BuildTableHeader();
            Grid.SetRow(tableHeader, 2);
            Children.Add(tableHeader);

            Grid area = new Grid();
            Border card = Palette.Card(_list, new Thickness(8, 6, 8, 6));
            area.Children.Add(card);
            area.Children.Add(_empty);
            Grid.SetRow(area, 3);
            Children.Add(area);

            Grid footer = BuildFooter();
            Grid.SetRow(footer, 4);
            Children.Add(footer);

            _state.LogAdded += OnLogAdded;
            ApplyFilter();
        }

        public void Refresh()
        {
            ApplyFilter();
        }

        private void OnLogAdded()
        {
            AppendNewLogs();
            ApplyFilter();
            ScrollToEnd();
        }

        // The page keeps its own list so it can show the file history and the
        // live session together without making the dashboard console reload it.
        // Both the new daily files and the legacy brstrap.log are read, so an
        // update never hides the injections that happened before this page.
        private void LoadHistory()
        {
            List<LogRow> history = new List<LogRow>();
            LoadDailyLogs(history);
            LoadLegacyLog(history);

            history.Sort(delegate (LogRow a, LogRow b) { return a.When.CompareTo(b.When); });

            List<LogRow> merged = new List<LogRow>();
            for (int i = 0; i < history.Count; i++)
            {
                LogRow row = history[i];
                if (merged.Count > 0)
                {
                    LogRow last = merged[merged.Count - 1];
                    if (last.Level == row.Level && last.Text == row.Text)
                    {
                        last.Repeat++;
                        continue;
                    }
                }
                merged.Add(row);
            }

            int start = Math.Max(0, merged.Count - 5000);
            for (int i = start; i < merged.Count; i++) _rows.Add(merged[i]);
        }

        private void LoadDailyLogs(List<LogRow> history)
        {
            try
            {
                if (!Directory.Exists(AppState.LogsDir)) return;

                string[] files = Directory.GetFiles(AppState.LogsDir, "app-*.log");
                Array.Sort(files, StringComparer.Ordinal);
                for (int i = 0; i < files.Length; i++) LoadLogFile(files[i], history);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private void LoadLegacyLog(List<LogRow> history)
        {
            string path = Path.Combine(ClientSettings.AppDir, "brstrap.log");
            if (File.Exists(path)) LoadLogFile(path, history);
        }

        private void LoadLogFile(string path, List<LogRow> history)
        {
            try
            {
                string[] lines = File.ReadAllLines(path);
                int start = Math.Max(0, lines.Length - 5000);
                for (int i = start; i < lines.Length; i++)
                {
                    LogRow row;
                    if (!TryParseLine(lines[i], out row)) continue;

                    // The live collection already owns this session. Reading it
                    // back from disk would duplicate every entry on the page.
                    if (row.When >= _state.SessionStarted) continue;
                    history.Add(row);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static bool TryParseLine(string line, out LogRow row)
        {
            row = null;
            if (string.IsNullOrEmpty(line)) return false;

            // New daily format: 2026-12-03 05:35:54|INFO|texto
            string[] parts = line.Split(new char[] { '|' }, 3);
            if (parts.Length == 3)
            {
                DateTime when;
                if (DateTime.TryParseExact(parts[0], "yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                {
                    row = new LogRow(parts[1], parts[2], when);
                    return true;
                }
            }

            // Legacy format: 2026-12-03T05:35:54 INFO texto (level optional)
            if (line.Length < 19) return false;

            DateTime legacyWhen;
            if (!DateTime.TryParseExact(line.Substring(0, 19), "yyyy-MM-ddTHH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out legacyWhen))
                return false;

            string rest = line.Substring(19).TrimStart();
            string level = "INFO";
            string[] levels = new string[] { "INFO", "OK", "WARN", "ERRO", "ERROR" };
            for (int i = 0; i < levels.Length; i++)
            {
                if (rest.Length <= levels[i].Length) continue;
                if (!rest.StartsWith(levels[i] + " ", StringComparison.OrdinalIgnoreCase)) continue;

                level = levels[i] == "ERROR" ? "ERRO" : levels[i];
                rest = rest.Substring(levels[i].Length).TrimStart();
                break;
            }

            // Screenshot runs are build checks, not user events. Keeping them
            // out of the page leaves the injection history clean.
            if (rest.StartsWith("shot ", StringComparison.OrdinalIgnoreCase)) return false;

            row = new LogRow(level, rest, legacyWhen);
            return true;
        }

        private void AppendNewLogs()
        {
            // The live list is capped; when the oldest entries are dropped the
            // index no longer matches. Remove the live rows already shown and
            // replay the current window instead of duplicating everything.
            if (_liveAdded > _state.Logs.Count)
            {
                int history = _rows.Count - _liveAdded;
                if (history < 0) history = 0;
                while (_rows.Count > history) _rows.RemoveAt(_rows.Count - 1);
                _liveAdded = 0;
            }

            while (_liveAdded < _state.Logs.Count)
            {
                _rows.Add(_state.Logs[_liveAdded]);
                _liveAdded++;
            }
        }

        private void ScrollToEnd()
        {
            if (_list.Items.Count == 0) return;

            _list.ScrollIntoView(_list.Items[_list.Items.Count - 1]);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_list.Items.Count == 0) return;
                _list.ScrollIntoView(_list.Items[_list.Items.Count - 1]);
            }), DispatcherPriority.Background);
        }

        private void ApplyFilter()
        {
            _view.Refresh();
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            int visible = 0;
            foreach (object item in _view) if (item != null) visible++;

            _count.Text = visible.ToString(CultureInfo.InvariantCulture) + " / " +
                _rows.Count.ToString(CultureInfo.InvariantCulture) + " entradas";

            if (_rows.Count == 0)
            {
                _empty.Text = "nenhuma log ainda";
                _empty.Visibility = Visibility.Visible;
            }
            else if (visible == 0)
            {
                _empty.Text = "nenhuma log corresponde ao filtro";
                _empty.Visibility = Visibility.Visible;
            }
            else
            {
                _empty.Visibility = Visibility.Collapsed;
            }

            _path.Text = "fontes: " + AppState.LogsDir + " · brstrap.log";
        }

        private bool Filter(object item)
        {
            LogRow row = item as LogRow;
            if (row == null) return false;

            string level = _level.SelectedItem as string;
            if (!string.IsNullOrEmpty(level) &&
                !string.Equals(level, "Todos", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(row.Level, level, StringComparison.OrdinalIgnoreCase))
                return false;

            string needle = (_search.Text ?? string.Empty).Trim();
            if (needle.Length == 0) return true;

            return row.Time.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   row.Level.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   row.Text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            Grid header = new Grid();
            header.Margin = new Thickness(0, 0, 0, 12);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Children.Add(Palette.Label("Logs", 26, Palette.Text, FontWeights.Bold));
            TextBlock sub = Palette.Label("todas as logs de injeção, memória e arquivos", 11.5,
                Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            left.Children.Add(sub);
            header.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;
            _count.Margin = new Thickness(0, 0, 16, 0);
            right.Children.Add(_count);
            Border dot = Palette.Dot(Palette.Accent, 7);
            dot.Margin = new Thickness(0, 0, 7, 0);
            right.Children.Add(dot);
            TextBlock live = Palette.Label("sincronizado ao vivo", 11.5, Palette.Text, FontWeights.Normal);
            right.Children.Add(live);
            Grid.SetColumn(right, 1);
            header.Children.Add(right);

            return header;
        }

        private UIElement BuildFilters()
        {
            Grid bar = new Grid();
            bar.Margin = new Thickness(0, 0, 0, 10);
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            bar.Children.Add(_search);
            Grid.SetColumn(_level, 2);
            bar.Children.Add(_level);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;

            Button clear = Palette.MakeButton("Limpar", false);
            clear.Padding = new Thickness(11, 5, 11, 5);
            clear.ToolTip = "apaga todas as logs: sessão, histórico e arquivos";
            clear.Click += delegate { ClearAllLogs(); };
            actions.Children.Add(clear);

            Button folder = Palette.MakeButton("Abrir pasta", false);
            folder.Padding = new Thickness(11, 5, 11, 5);
            folder.Margin = new Thickness(0);
            folder.Click += delegate { OpenLogFolder(); };
            actions.Children.Add(folder);

            Grid.SetColumn(actions, 4);
            bar.Children.Add(actions);

            return bar;
        }

        private UIElement BuildTableHeader()
        {
            Border bar = new Border();
            bar.Background = Palette.PanelAlt;
            bar.BorderBrush = Palette.Line;
            bar.BorderThickness = new Thickness(1);
            bar.CornerRadius = new CornerRadius(6);
            bar.Padding = new Thickness(8, 6, 8, 6);
            bar.Margin = new Thickness(0, 0, 0, 6);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });

            row.Children.Add(Palette.Label("HORA", 9.5, Palette.Muted, FontWeights.SemiBold));
            TextBlock level = Palette.Label("NÍVEL", 9.5, Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(level, 1);
            row.Children.Add(level);

            TextBlock message = Palette.Label("MENSAGEM", 9.5, Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(message, 2);
            row.Children.Add(message);

            TextBlock repeat = Palette.Label("REP", 9.5, Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(repeat, 3);
            repeat.HorizontalAlignment = HorizontalAlignment.Right;
            row.Children.Add(repeat);

            bar.Child = row;
            return bar;
        }

        private Grid BuildFooter()
        {
            Grid footer = new Grid();
            footer.Margin = new Thickness(2, 7, 2, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            footer.Children.Add(_path);

            StackPanel white = new StackPanel();
            white.Orientation = Orientation.Horizontal;
            white.VerticalAlignment = VerticalAlignment.Center;
            TextBlock label = Palette.Label("texto branco", 10.5, Palette.Muted, FontWeights.Normal);
            label.Margin = new Thickness(0, 0, 8, 0);
            white.Children.Add(label);
            white.Children.Add(_whiteLogs);
            Grid.SetColumn(white, 1);
            footer.Children.Add(white);

            return footer;
        }

        // ---------- actions ----------

        private void ClearAllLogs()
        {
            MessageBoxResult answer = MessageBox.Show(
                "Limpar todas as logs?\n\nAs entradas desta sessão, o histórico carregado e " +
                "os arquivos de log serão apagados.",
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            int files = 0;
            List<string> errors = new List<string>();
            DeleteLogFiles(ref files, errors);

            int entries = _rows.Count;
            _rows.Clear();
            _state.Logs.Clear();
            _liveAdded = 0;
            ApplyFilter();

            _state.Log("OK", "logs limpas: " + entries + " entrada(s), " + files +
                " arquivo(s)");
            for (int i = 0; i < errors.Count; i++)
                _state.Log("WARN", "log não apagada: " + errors[i]);
        }

        // Removes the daily files and the old single-file log. A file that
        // cannot be deleted is reported, but the in-memory view is still
        // cleared so the page never keeps showing what the user just wiped.
        private static void DeleteLogFiles(ref int deleted, List<string> errors)
        {
            try
            {
                if (Directory.Exists(AppState.LogsDir))
                {
                    string[] files = Directory.GetFiles(AppState.LogsDir, "*.log");
                    for (int i = 0; i < files.Length; i++)
                        DeleteLogFile(files[i], ref deleted, errors);
                }
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
            }

            string legacy = Path.Combine(ClientSettings.AppDir, "brstrap.log");
            if (File.Exists(legacy)) DeleteLogFile(legacy, ref deleted, errors);
        }

        private static void DeleteLogFile(string path, ref int deleted, List<string> errors)
        {
            try
            {
                File.Delete(path);
                deleted++;
            }
            catch (IOException ex)
            {
                errors.Add(Path.GetFileName(path) + ": " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                errors.Add(Path.GetFileName(path) + ": " + ex.Message);
            }
        }

        private void OpenLogFolder()
        {
            try
            {
                if (!Directory.Exists(AppState.LogsDir)) Directory.CreateDirectory(AppState.LogsDir);
                Process.Start("explorer.exe", "\"" + AppState.LogsDir + "\"");
            }
            catch (Exception ex)
            {
                _state.Log("WARN", "nao abriu a pasta de logs: " + ex.Message);
            }
        }

        // ---------- rows ----------

        private static DataTemplate RowTemplate(bool white)
        {
            // White mode raises the entire row to #FFFFFF. The normal mode keeps
            // the quieter grey scale and only colours the level badge.
            string timeColour = white ? "#FFFFFF" : "#6E727A";
            string levelColour = white ? "#FFFFFF" : "#8A8F98";
            string textColour = white ? "#FFFFFF" : "#C7CACF";
            string repeatColour = white ? "#FFFFFF" : "#6E727A";

            string triggers = white ? string.Empty :
                "  <DataTemplate.Triggers>" +
                "    <DataTrigger Binding='{Binding Level}' Value='OK'>" +
                "      <Setter TargetName='lvl' Property='Foreground' Value='#4A8CFF'/>" +
                "    </DataTrigger>" +
                "    <DataTrigger Binding='{Binding Level}' Value='WARN'>" +
                "      <Setter TargetName='lvl' Property='Foreground' Value='#E0B15C'/>" +
                "    </DataTrigger>" +
                "    <DataTrigger Binding='{Binding Level}' Value='ERRO'>" +
                "      <Setter TargetName='lvl' Property='Foreground' Value='#E08585'/>" +
                "    </DataTrigger>" +
                "  </DataTemplate.Triggers>";

            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "  <Grid Margin='0,2'>" +
                "    <Grid.ColumnDefinitions>" +
                "      <ColumnDefinition Width='64'/>" +
                "      <ColumnDefinition Width='58'/>" +
                "      <ColumnDefinition Width='*'/>" +
                "      <ColumnDefinition Width='44'/>" +
                "    </Grid.ColumnDefinitions>" +
                "    <TextBlock Grid.Column='0' Text='{Binding Time}' Foreground='" + timeColour + "'" +
                "               FontSize='11' VerticalAlignment='Top'/>" +
                "    <TextBlock x:Name='lvl' Grid.Column='1' Text='{Binding Level}'" +
                "               Foreground='" + levelColour + "' FontSize='11'" +
                "               FontWeight='Bold' VerticalAlignment='Top'/>" +
                "    <TextBlock Grid.Column='2' Text='{Binding Text}' Foreground='" + textColour + "'" +
                "               FontSize='12' TextWrapping='Wrap'" +
                "               VerticalAlignment='Top'/>" +
                "    <TextBlock Grid.Column='3' Text='{Binding RepeatLabel}' Foreground='" + repeatColour + "'" +
                "               FontSize='10.5' HorizontalAlignment='Right'" +
                "               Margin='0,0,4,0' VerticalAlignment='Top'/>" +
                "  </Grid>" +
                triggers +
                "</DataTemplate>";

            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private static Style RowStyle()
        {
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);

            ControlTemplate template = new ControlTemplate(typeof(ListBoxItem));
            template.VisualTree = presenter;

            Style style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,
                HorizontalAlignment.Stretch));
            style.Setters.Add(new Setter(UIElement.FocusableProperty, false));
            return style;
        }
    }
}
