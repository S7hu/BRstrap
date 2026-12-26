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
        private const string IconLogs = "M5 4 H19 V6 H5 Z M5 9 H19 V11 H5 Z M5 14 H19 V16 H5 Z M5 19 H14 V21 H5 Z";
        private static readonly string[] LevelTags = new string[] { "INFO", "OK", "WARN", "ERRO" };

        private readonly AppState _state;
        private readonly TextBox _search;
        private readonly ComboBox _level;
        private readonly ListBox _list;
        private readonly ObservableCollection<LogRow> _rows = new ObservableCollection<LogRow>();
        private readonly ListCollectionView _view;
        private readonly TextBlock _count;
        private readonly TextBlock _empty;
        private readonly TextBlock _path;
        private readonly ToggleSwitch _lightLogs;
        private readonly TextBlock[] _tableLabels = new TextBlock[4];
        private Border _tableHeader;
        private Border _listCard;
        private int _liveAdded;
        private LogRow _lastLive;

        public LogsView(AppState state)
        {
            _state = state;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _search = Palette.MakeField(Locale.L("buscar nos logs", "search logs", "buscar en los logs"));
            _search.TextChanged += delegate { ApplyFilter(); };

            _level = Palette.MakeCombo(
                Locale.L("Todos", "All", "Todos"),
                LevelTags[0], LevelTags[1], LevelTags[2], LevelTags[3]);
            _level.Width = 132;
            _level.SelectionChanged += delegate { ApplyFilter(); };

            _count = Palette.Label(string.Empty, 11.5, Palette.Muted, FontWeights.Normal);
            _path = Palette.Label(string.Empty, 10.5, Palette.Muted, FontWeights.Normal);
            _path.TextTrimming = TextTrimming.CharacterEllipsis;
            _path.VerticalAlignment = VerticalAlignment.Center;

            _lightLogs = new ToggleSwitch(_state.Settings.LightLogs);
            _lightLogs.ToolTip = Locale.L(
                "mostra as logs com fundo branco e texto preto",
                "shows logs with a white background and black text",
                "muestra los logs con fondo blanco y texto negro");
            _lightLogs.Changed += delegate
            {
                _state.Settings.LightLogs = _lightLogs.IsOn;
                _state.Settings.Save();
                ApplyLogTheme();
                _state.Log("INFO", _lightLogs.IsOn
                    ? Locale.L("logs: fundo branco ligado", "logs: white background on", "logs: fondo blanco activado")
                    : Locale.L("logs: fundo branco desligado", "logs: white background off", "logs: fondo blanco desactivado"));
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
            _list.ItemTemplate = RowTemplate(_state.Settings.LightLogs);
            _list.ItemContainerStyle = RowStyle();
            _list.SelectionMode = SelectionMode.Single;
            _list.Padding = new Thickness(0);
            _list.Margin = new Thickness(0);
            VirtualizingStackPanel.SetIsVirtualizing(_list, true);
            VirtualizingStackPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_list, true);
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(_list, ScrollBarVisibility.Auto);

            _empty = Palette.Label(Locale.L("nenhum log ainda", "no logs yet", "aún no hay logs"), 11.5, Palette.Muted, FontWeights.Normal);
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
            _listCard = Palette.Card(_list, new Thickness(8, 6, 8, 6));
            area.Children.Add(_listCard);
            area.Children.Add(_empty);
            Grid.SetRow(area, 3);
            Children.Add(area);

            Grid footer = BuildFooter();
            Grid.SetRow(footer, 4);
            Children.Add(footer);

            ApplyLogTheme();

            // Re-hook on Loaded: the view can leave the tree and come back,
            // and the Unloaded cleanup below removes the subscription.
            Loaded += delegate
            {
                _state.LogAdded -= OnLogAdded;
                _state.LogAdded += OnLogAdded;
            };
            Unloaded += delegate { _state.LogAdded -= OnLogAdded; };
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
                    row = new LogRow(NormalizeLevel(parts[1]), parts[2], when);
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

        // Daily files may have been written by older builds or edited by hand;
        // keep the badges and the level filter in sync with the canonical tags.
        private static string NormalizeLevel(string raw)
        {
            string level = (raw ?? string.Empty).Trim().ToUpperInvariant();
            if (level == "ERROR") return "ERRO";
            if (level == "WARNING") return "WARN";
            return level.Length == 0 ? "INFO" : level;
        }

        private void AppendNewLogs()
        {
            // The live list is capped at 5000, so counting alone freezes the
            // page once the cap is reached: the oldest entries roll out and
            // the count stops matching. Anchor on the last row copied instead.
            int start = 0;
            if (_lastLive != null)
            {
                int index = _state.Logs.IndexOf(_lastLive);
                if (index >= 0)
                {
                    start = index + 1;
                }
                else
                {
                    // The window rolled past the anchor: drop the live rows
                    // already shown and replay the current window.
                    int history = _rows.Count - _liveAdded;
                    if (history < 0) history = 0;
                    while (_rows.Count > history) _rows.RemoveAt(_rows.Count - 1);
                    _liveAdded = 0;
                    _lastLive = null;
                }
            }

            for (int i = start; i < _state.Logs.Count; i++)
            {
                _rows.Add(_state.Logs[i]);
                _liveAdded++;
                _lastLive = _state.Logs[i];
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

            _count.Text = string.Format(CultureInfo.InvariantCulture,
                Locale.L("{0} de {1} entradas", "{0} of {1} entries", "{0} de {1} entradas"),
                visible, _rows.Count);

            if (_rows.Count == 0)
            {
                _empty.Text = Locale.L("nenhum log ainda", "no logs yet", "aún no hay logs");
                _empty.Visibility = Visibility.Visible;
            }
            else if (visible == 0)
            {
                _empty.Text = Locale.L("nenhum log corresponde ao filtro",
                    "no logs match the filter", "ningún log coincide con el filtro");
                _empty.Visibility = Visibility.Visible;
            }
            else
            {
                _empty.Visibility = Visibility.Collapsed;
            }

            _path.Text = Locale.L("fontes: ", "sources: ", "fuentes: ") +
                AppState.LogsDir + " · " + Path.Combine(ClientSettings.AppDir, "brstrap.log");
        }

        private bool Filter(object item)
        {
            LogRow row = item as LogRow;
            if (row == null) return false;

            int levelIndex = _level.SelectedIndex;
            if (levelIndex > 0 && levelIndex <= LevelTags.Length)
            {
                string level = LevelTags[levelIndex - 1];
                if (!string.Equals(row.Level, level, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            string needle = (_search.Text ?? string.Empty).Trim();
            if (needle.Length == 0) return true;

            return row.Time.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   row.Level.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   row.Text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;

            _count.Margin = new Thickness(0, 0, 12, 0);
            right.Children.Add(_count);

            Border pill = new Border();
            pill.Background = Palette.Scrim;
            pill.BorderBrush = Palette.Line;
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(11, 4, 13, 4);
            pill.VerticalAlignment = VerticalAlignment.Center;

            StackPanel line = new StackPanel();
            line.Orientation = Orientation.Horizontal;
            line.VerticalAlignment = VerticalAlignment.Center;

            Border dot = Palette.Dot(Palette.Accent, 6);
            dot.Margin = new Thickness(0, 0, 7, 0);
            line.Children.Add(dot);
            Palette.Pulse(dot, 0.35, 1.0);
            line.Children.Add(Palette.Label(Locale.L("sincronizado ao vivo", "synced live", "sincronizado en vivo"), 10.5,
                Palette.Text, FontWeights.Normal));
            pill.Child = line;
            right.Children.Add(pill);

            return Palette.Hero(Locale.L("Logs", "Logs", "Logs"),
                Locale.L("todas as logs de injeção, memória e arquivos",
                    "all injection, memory and file logs",
                    "todos los logs de inyección, memoria y archivos"),
                IconLogs, right, 4);
        }

        private UIElement BuildFilters()
        {
            Grid bar = new Grid();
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

            Button executors = Palette.MakeButton(Locale.L("Executores", "Executors", "Ejecutores"), false);
            executors.Padding = new Thickness(11, 5, 11, 5);
            executors.Margin = new Thickness(0, 0, 6, 0);
            executors.ToolTip = Locale.L(
                "filtra os avisos do monitor de executores (linhas 'monitor:'): lista de nomes conhecidos e padrões external/executor/injector/exploit/cheat/aimbot/esp",
                "filters the executor monitor alerts ('monitor:' lines): known-name list and external/executor/injector/exploit/cheat/aimbot/esp patterns",
                "filtra los avisos del monitor de ejecutores (líneas 'monitor:'): lista de nombres conocidos y patrones external/executor/injector/exploit/cheat/aimbot/esp");
            executors.Click += delegate
            {
                if (string.Equals((_search.Text ?? string.Empty).Trim(), "monitor:",
                    StringComparison.OrdinalIgnoreCase))
                {
                    _search.Text = string.Empty;
                }
                else
                {
                    _level.SelectedIndex = 0;
                    _search.Text = "monitor:";
                }
            };
            actions.Children.Add(executors);

            Button memory = Palette.MakeButton(Locale.L("Flags na memória", "Flags in memory", "Flags en memoria"), false);
            memory.Padding = new Thickness(11, 5, 11, 5);
            memory.ToolTip = Locale.L(
                "mostra todas as flags aplicadas na memória com data e hora",
                "shows all flags applied in memory with date and time",
                "muestra todas las flags aplicadas en memoria con fecha y hora");
            memory.Click += delegate { ShowMemoryFlags(); };
            actions.Children.Add(memory);

            Button clear = Palette.MakeButton(Locale.L("Limpar", "Clear", "Limpiar"), false);
            clear.Padding = new Thickness(11, 5, 11, 5);
            clear.ToolTip = Locale.L(
                "apaga todas as logs: sessão, histórico e arquivos",
                "deletes all logs: session, history and files",
                "borra todos los logs: sesión, historial y archivos");
            clear.Click += delegate { ClearAllLogs(); };
            actions.Children.Add(clear);

            Button folder = Palette.MakeButton(Locale.L("Abrir pasta", "Open folder", "Abrir carpeta"), false);
            folder.Padding = new Thickness(11, 5, 11, 5);
            folder.Margin = new Thickness(0);
            folder.Click += delegate { OpenLogFolder(); };
            actions.Children.Add(folder);

            Grid.SetColumn(actions, 4);
            bar.Children.Add(actions);

            Border shell = Palette.SurfaceCard(bar, new Thickness(12, 9, 12, 9));
            shell.Margin = new Thickness(0, 0, 0, 10);
            return shell;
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
            _tableHeader = bar;

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });

            _tableLabels[0] = Palette.Label(Locale.L("HORA", "TIME", "HORA"), 9.5, Palette.Muted, FontWeights.SemiBold);
            row.Children.Add(_tableLabels[0]);

            _tableLabels[1] = Palette.Label(Locale.L("NÍVEL", "LEVEL", "NIVEL"), 9.5, Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(_tableLabels[1], 1);
            row.Children.Add(_tableLabels[1]);

            _tableLabels[2] = Palette.Label(Locale.L("MENSAGEM", "MESSAGE", "MENSAJE"), 9.5, Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(_tableLabels[2], 2);
            row.Children.Add(_tableLabels[2]);

            _tableLabels[3] = Palette.Label(Locale.L("REP", "REP", "REP"), 9.5, Palette.Muted, FontWeights.SemiBold);
            Grid.SetColumn(_tableLabels[3], 3);
            _tableLabels[3].HorizontalAlignment = HorizontalAlignment.Right;
            row.Children.Add(_tableLabels[3]);

            bar.Child = row;
            return bar;
        }

        // Called by the shell when the glass option changes so the paper can
        // let a little more of the wallpaper through.
        public void RefreshTheme()
        {
            ApplyLogTheme();
        }

        // The light mode inverts only the log reader: white paper, dark ink.
        // The surrounding page keeps the dark shell so the switch does not
        // repaint the whole application.
        private void ApplyLogTheme()
        {
            bool light = _state.Settings.LightLogs;
            bool glass = _state.Settings.Glass;

            // With glass on, the paper stays almost white so the text remains
            // readable, but a little of the blurred wallpaper passes through.
            Brush paper = light
                ? (glass
                    ? (Brush)new SolidColorBrush(Color.FromArgb(232, 255, 255, 255))
                    : Brushes.White)
                : (Brush)Palette.Panel;
            Brush headerPaper = light
                ? (glass
                    ? (Brush)new SolidColorBrush(Color.FromArgb(240, 245, 245, 245))
                    : Brushes.WhiteSmoke)
                : (Brush)Palette.PanelAlt;

            if (_listCard != null)
            {
                _listCard.Background = paper;
                _listCard.BorderBrush = light ? Brushes.Gainsboro : Palette.Line;
            }

            if (_list != null)
            {
                _list.Background = light ? paper : Brushes.Transparent;
                _list.ItemTemplate = RowTemplate(light);
            }

            if (_empty != null)
                _empty.Foreground = light ? Brushes.DimGray : Palette.Muted;

            if (_tableHeader != null)
            {
                _tableHeader.Background = headerPaper;
                _tableHeader.BorderBrush = light ? Brushes.Gainsboro : Palette.Line;
            }

            for (int i = 0; i < _tableLabels.Length; i++)
            {
                if (_tableLabels[i] == null) continue;
                _tableLabels[i].Foreground = light ? Brushes.DimGray : Palette.Muted;
            }
        }

        private Grid BuildFooter()
        {
            Grid footer = new Grid();
            footer.Margin = new Thickness(2, 7, 2, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            footer.Children.Add(_path);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;

            Button export = Palette.MakeButton(Locale.L("Exportar histórico", "Export history", "Exportar historial"), false);
            export.Padding = new Thickness(11, 4, 11, 4);
            export.Margin = new Thickness(0, 0, 12, 0);
            export.ToolTip = Locale.L(
                "salva todas as flags da memória em arquivo de texto ou JSON",
                "saves all memory flags to a text file or JSON",
                "guarda todas las flags de memoria en un archivo de texto o JSON");
            export.Click += delegate { ExportMemoryHistory(); };
            right.Children.Add(export);

            StackPanel light = new StackPanel();
            light.Orientation = Orientation.Horizontal;
            light.VerticalAlignment = VerticalAlignment.Center;
            TextBlock label = Palette.Label(Locale.L("fundo branco", "white background", "fondo blanco"), 10.5, Palette.Muted, FontWeights.Normal);
            label.Margin = new Thickness(0, 0, 8, 0);
            light.Children.Add(label);
            light.Children.Add(_lightLogs);
            right.Children.Add(light);

            Grid.SetColumn(right, 1);
            footer.Children.Add(right);

            return footer;
        }

        // ---------- actions ----------

        private void ClearAllLogs()
        {
            MessageBoxResult answer = MessageBox.Show(
                Locale.L(
                    "Limpar todos os logs?\n\nAs entradas desta sessão, o histórico carregado e os arquivos de log do app serão apagados (os logs de crash são mantidos).",
                    "Clear all logs?\n\nThe entries from this session, the loaded history and the app log files will be deleted (crash logs are kept).",
                    "¿Limpiar todos los logs?\n\nLas entradas de esta sesión, el historial cargado y los archivos de log de la app se eliminarán (los logs de crash se conservan)."),
                "BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            int files = 0;
            List<string> errors = new List<string>();
            DeleteLogFiles(ref files, errors);

            int entries = _rows.Count;
            _rows.Clear();
            _state.Logs.Clear();
            _liveAdded = 0;
            _lastLive = null;
            ApplyFilter();

            _state.Log("OK", string.Format(CultureInfo.InvariantCulture,
                Locale.L("logs limpos: {0} entrada(s), {1} arquivo(s)",
                    "logs cleared: {0} entry(ies), {1} file(s)",
                    "logs limpiados: {0} entrada(s), {1} archivo(s)"),
                entries, files));
            for (int i = 0; i < errors.Count; i++)
                _state.Log("WARN", Locale.L("log não apagado: ", "log not deleted: ", "log no eliminado: ") + errors[i]);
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
                    string[] files = Directory.GetFiles(AppState.LogsDir, "app-*.log");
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

        private void ShowMemoryFlags()
        {
            MemoryFlagsDialog dialog = new MemoryFlagsDialog(_state);
            Window owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;
            dialog.ShowDialog();
        }

        private void ExportMemoryHistory()
        {
            List<MemoryFlagRecord> records = MemoryFlagStore.Load();
            if (records.Count == 0)
            {
                MessageBox.Show(
                    Locale.L(
                        "Nenhuma flag foi aplicada na memória do Roblox ainda.",
                        "No flags have been applied to Roblox memory yet.",
                        "Aún no se ha aplicado ninguna flag en la memoria de Roblox."),
                    "BRstrap", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string path;
            string error;
            MemoryFlagsExportUi.Save(Window.GetWindow(this), records, DateTime.Now, out path, out error);
            if (error != null)
            {
                _state.Log("WARN", Locale.L("não exportou o histórico: ", "history not exported: ", "no se exportó el historial: ") + error);
                return;
            }
            if (path == null) return;

            _state.Log("OK", string.Format(CultureInfo.InvariantCulture,
                Locale.L("memória: histórico exportado ({0} flags) para {1}",
                    "memory: history exported ({0} flags) to {1}",
                    "memoria: historial exportado ({0} flags) a {1}"),
                records.Count, Path.GetFileName(path)));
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
                _state.Log("WARN", Locale.L("não abriu a pasta de logs: ", "could not open the logs folder: ", "no se abrió la carpeta de logs: ") + ex.Message);
            }
        }

        // ---------- rows ----------

        private static DataTemplate RowTemplate(bool light)
        {
            // Light mode simulates paper: white behind, dark ink on top. The
            // level badge keeps a darker shade of its usual colour so it still
            // reads as OK/WARN/ERRO without glowing on the white background.
            // Outside paper mode the rows sit on Palette.Panel, so they follow
            // the live surface (readable on the stock black and on coloured or
            // light bases alike).
            string timeColour = light ? "#555555" : Palette.ColorHex(Palette.Muted.Color);
            string levelColour = light ? "#555555" : Palette.ColorHex(Palette.Muted.Color);
            string textColour = light ? "#101010" : Palette.ColorHex(Palette.TextSoft.Color);
            string repeatColour = light ? "#555555" : Palette.ColorHex(Palette.Muted.Color);
            string hoverColour = light ? "#F2F2F2" : Palette.ColorHex(Palette.PanelAlt.Color);
            // OK entries follow the live accent so a custom theme keeps the
            // log table in sync with the rest of the shell.
            string liveAccent = Palette.ColorHex(Palette.AccentInk.Color);
            string okColour = light ? "#1F5FBF" : liveAccent;
            string warnColour = light ? "#8A6100" : Palette.ColorHex(Palette.Amber.Color);
            string erroColour = light ? "#B33A3A" : Palette.ColorHex(Palette.Bad.Color);

            string triggers =
                "  <DataTemplate.Triggers>" +
                "    <Trigger SourceName='row' Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='row' Property='Background' Value='" + hoverColour + "'/>" +
                "    </Trigger>" +
                "    <DataTrigger Binding='{Binding Level}' Value='OK'>" +
                "      <Setter TargetName='lvl' Property='Foreground' Value='" + okColour + "'/>" +
                "    </DataTrigger>" +
                "    <DataTrigger Binding='{Binding Level}' Value='WARN'>" +
                "      <Setter TargetName='lvl' Property='Foreground' Value='" + warnColour + "'/>" +
                "    </DataTrigger>" +
                "    <DataTrigger Binding='{Binding Level}' Value='ERRO'>" +
                "      <Setter TargetName='lvl' Property='Foreground' Value='" + erroColour + "'/>" +
                "    </DataTrigger>" +
                "  </DataTemplate.Triggers>";

            string xaml =
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
                "              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "  <Border x:Name='row' Background='Transparent' Padding='6,3' Margin='0,1'>" +
                "    <Grid>" +
                "    <Grid.ColumnDefinitions>" +
                "      <ColumnDefinition Width='64'/>" +
                "      <ColumnDefinition Width='58'/>" +
                "      <ColumnDefinition Width='*'/>" +
                "      <ColumnDefinition Width='44'/>" +
                "    </Grid.ColumnDefinitions>" +
                "    <TextBlock Grid.Column='0' Text='{Binding Time}' Foreground='" + timeColour + "'" +
                "               FontFamily='Consolas' FontSize='11' VerticalAlignment='Top'/>" +
                "    <TextBlock x:Name='lvl' Grid.Column='1' Text='{Binding Level}'" +
                "               Foreground='" + levelColour + "' FontSize='11'" +
                "               FontWeight='Bold' VerticalAlignment='Top'/>" +
                "    <TextBlock Grid.Column='2' Text='{Binding Text}' Foreground='" + textColour + "'" +
                "               FontSize='12' TextWrapping='Wrap'" +
                "               VerticalAlignment='Top'/>" +
                "    <TextBlock Grid.Column='3' Text='{Binding RepeatLabel}' Foreground='" + repeatColour + "'" +
                "               FontFamily='Consolas' FontSize='10.5' HorizontalAlignment='Right'" +
                "               Margin='0,0,4,0' VerticalAlignment='Top'/>" +
                "    </Grid>" +
                "  </Border>" +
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
