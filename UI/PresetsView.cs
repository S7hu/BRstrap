// Presets page: named flag sets saved on disk.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class PresetsView : Grid
    {
        private const string IconPreset =
            "M4 5 H20 V8 H4 Z M4 10.5 H20 V13.5 H4 Z M4 16 H14 V19 H4 Z";

        private readonly AppState _state;
        private readonly StackPanel _list;
        private readonly TextBlock _empty;
        private TextBlock _heroCount;
        private bool _refreshQueued;

        public PresetsView(AppState state)
        {
            _state = state;

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            Children.Add(header);

            UIElement toolbar = BuildToolbar();
            Grid.SetRow(toolbar, 1);
            Children.Add(toolbar);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

            Grid area = new Grid();
            _list = new StackPanel();
            area.Children.Add(_list);

            _empty = Palette.Label("nenhum preset salvo ainda", 11.5, Palette.Muted, FontWeights.Normal);
            _empty.HorizontalAlignment = HorizontalAlignment.Center;
            _empty.VerticalAlignment = VerticalAlignment.Center;
            _empty.Margin = new Thickness(0, 30, 0, 0);
            area.Children.Add(_empty);

            scroll.Content = area;
            Grid.SetRow(scroll, 2);
            Children.Add(scroll);

            state.Changed += QueueRefresh;
            Refresh();
        }

        // AppState fires Changed once per flag, so a 300 flag load would
        // rebuild this page 300 times. Coalesce everything into one redraw.
        private void QueueRefresh()
        {
            if (_refreshQueued) return;
            _refreshQueued = true;

            Dispatcher.BeginInvoke(new Action(delegate
            {
                _refreshQueued = false;
                Refresh();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        public void Refresh()
        {
            _list.Children.Clear();

            string[] names = Library.Presets();
            _empty.Visibility = names.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_heroCount != null)
                _heroCount.Text = names.Length + (names.Length == 1 ? " salvo" : " salvos");

            for (int i = 0; i < names.Length; i++)
                _list.Children.Add(Row(names[i], i, names.Length));
        }

        private UIElement BuildHeader()
        {
            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;

            _heroCount = Palette.Label("0 salvos", 10.5, Palette.Text, FontWeights.Normal);

            Border pill = new Border();
            pill.Background = new SolidColorBrush(Color.FromArgb(160, 5, 5, 6));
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
            line.Children.Add(_heroCount);
            pill.Child = line;
            right.Children.Add(pill);

            return Palette.Hero("PRESETS", "conjuntos salvos, prontos para carregar",
                IconPreset, right, 2);
        }

        private UIElement BuildToolbar()
        {
            Grid bar = new Grid();
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;

            Button save = Palette.MakeButton("Salvar conjunto atual", true);
            save.Margin = new Thickness(0, 0, 8, 0);
            save.Click += delegate
            {
                TextPromptDialog dialog = new TextPromptDialog("Salvar preset", "nome do preset",
                    "meu-preset");
                dialog.Owner = Window.GetWindow(this);
                if (dialog.ShowDialog() != true) return;
                if (_state.SavePreset(dialog.ValueText)) Refresh();
            };
            actions.Children.Add(save);

            Button open = Palette.MakeButton("Abrir pasta", false);
            open.Margin = new Thickness(0);
            open.Click += delegate
            {
                try
                {
                    ClientSettings.EnsureFolders();
                    System.Diagnostics.Process.Start("explorer.exe",
                        "\"" + ClientSettings.PresetDir + "\"");
                }
                catch (Exception ex)
                {
                    _state.Log("WARN", "não abriu a pasta: " + ex.Message);
                }
            };
            actions.Children.Add(open);
            bar.Children.Add(actions);

            TextBlock hint = Palette.Label("os presets ficam na pasta de dados do BRstrap",
                10, Palette.Muted, FontWeights.Normal);
            hint.HorizontalAlignment = HorizontalAlignment.Right;
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.Margin = new Thickness(12, 0, 4, 0);
            Grid.SetColumn(hint, 1);
            bar.Children.Add(hint);

            Border shell = Palette.SurfaceCard(bar, new Thickness(14, 10, 14, 10));
            shell.Margin = new Thickness(0, 0, 0, 12);
            return shell;
        }

        private UIElement Row(string name, int index, int total)
        {
            List<KeyValuePair<string, string>> flags = Library.LoadSet(Library.PresetPath(name));
            string stamp = "sem data";
            bool active = string.Equals(_state.ActivePreset, name,
                StringComparison.OrdinalIgnoreCase);

            try
            {
                FileInfo info = new FileInfo(Library.PresetPath(name));
                if (info.Exists) stamp = info.LastWriteTime.ToString("dd/MM/yyyy HH:mm",
                    CultureInfo.InvariantCulture);
            }
            catch (IOException)
            {
            }

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = Palette.IconBox(IconPreset, 34, 16, Palette.AccentDim, Palette.Accent);
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.BorderBrush = Palette.Line;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.Margin = new Thickness(0, 0, 11, 0);
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            Palette.AttachScaleHover(iconBox, 1.08);
            content.Children.Add(iconBox);

            StackPanel text = new StackPanel();
            text.VerticalAlignment = VerticalAlignment.Center;

            StackPanel titleLine = new StackPanel();
            titleLine.Orientation = Orientation.Horizontal;
            titleLine.Children.Add(Palette.Label(name, 13, Palette.Text, FontWeights.SemiBold));
            if (active)
            {
                Border chip = Palette.Chip("ATIVO", Palette.Accent);
                chip.Margin = new Thickness(8, 0, 0, 0);
                chip.VerticalAlignment = VerticalAlignment.Center;
                titleLine.Children.Add(chip);
            }
            text.Children.Add(titleLine);

            TextBlock sub = Palette.Label(flags.Count + " flags  ·  " + stamp, 10.5,
                Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(sub);
            Grid.SetColumn(text, 1);
            content.Children.Add(text);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.VerticalAlignment = VerticalAlignment.Center;

            Button load = Palette.MakeButton("Carregar", true);
            load.Padding = new Thickness(12, 5, 12, 5);
            load.Click += delegate
            {
                _state.LoadPreset(name);
                Refresh();
            };
            buttons.Children.Add(load);

            Button remove = Palette.MakeButton("Apagar", false);
            remove.Padding = new Thickness(12, 5, 12, 5);
            remove.Margin = new Thickness(0);
            remove.Click += delegate
            {
                try
                {
                    File.Delete(Library.PresetPath(name));
                    _state.ForgetPresets();
                    if (string.Equals(_state.ActivePreset, name,
                        StringComparison.OrdinalIgnoreCase))
                        _state.ForgetActivePreset();
                    _state.Log("OK", "preset apagado: " + name);
                }
                catch (IOException ex)
                {
                    _state.Log("WARN", "não apagou: " + ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _state.Log("WARN", "não apagou: " + ex.Message);
                }
                Refresh();
            };
            buttons.Children.Add(remove);

            Grid.SetColumn(buttons, 2);
            content.Children.Add(buttons);

            Border card = Palette.SurfaceCard(content, new Thickness(16, 12, 16, 12));
            card.BorderBrush = active ? Palette.Accent : Palette.Line;
            card.Margin = new Thickness(0, 0, 0, 8);
            Palette.AttachHoverLift(card, -2);
            return Palette.WithShine(card, index, total);
        }
    }
}
