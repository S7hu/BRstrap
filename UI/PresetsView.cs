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
        private readonly AppState _state;
        private readonly StackPanel _list;
        private readonly TextBlock _empty;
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

            for (int i = 0; i < names.Length; i++)
                _list.Children.Add(Row(names[i]));
        }

        private UIElement BuildHeader()
        {
            StackPanel head = new StackPanel();
            head.Margin = new Thickness(0, 0, 0, 14);
            head.Children.Add(Palette.Label("PRESETS", 26, Palette.Text, FontWeights.Bold));

            TextBlock sub = Palette.Label("conjuntos salvos, prontos para carregar", 11.5,
                Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 1, 0, 0);
            head.Children.Add(sub);
            return head;
        }

        private UIElement BuildToolbar()
        {
            StackPanel bar = new StackPanel();
            bar.Orientation = Orientation.Horizontal;
            bar.Margin = new Thickness(0, 0, 0, 12);

            Button save = Palette.MakeButton("Salvar conjunto atual", true);
            save.Click += delegate
            {
                TextPromptDialog dialog = new TextPromptDialog("Salvar preset", "nome do preset",
                    "meu-preset");
                dialog.Owner = Window.GetWindow(this);
                if (dialog.ShowDialog() != true) return;
                if (_state.SavePreset(dialog.ValueText)) Refresh();
            };
            bar.Children.Add(save);

            Button open = Palette.MakeButton("Abrir pasta", false);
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
                    _state.Log("WARN", "nao abriu a pasta: " + ex.Message);
                }
            };
            bar.Children.Add(open);

            return bar;
        }

        private UIElement Row(string name)
        {
            List<KeyValuePair<string, string>> flags = Library.LoadSet(Library.PresetPath(name));
            string stamp = "sem data";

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
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel text = new StackPanel();
            text.Children.Add(Palette.Label(name, 13, Palette.Text, FontWeights.SemiBold));

            TextBlock sub = Palette.Label(flags.Count + " flags  ·  " + stamp, 10.5,
                Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(sub);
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
                    _state.Log("WARN", "nao apagou: " + ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _state.Log("WARN", "nao apagou: " + ex.Message);
                }
                Refresh();
            };
            buttons.Children.Add(remove);

            Grid.SetColumn(buttons, 1);
            content.Children.Add(buttons);

            Border card = Palette.Card(content);
            card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }
    }
}
