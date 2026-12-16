// Texturas page: texture quality, terrain grass and the flat sky option.
// Every flag used here is on Roblox's official allowlist; the page explains
// why the old terrain-texture flags are ignored by the current client.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BRStrap.Core;

namespace BRStrap.UI
{
    internal sealed class TexturesView : Grid
    {
        private const string IconTexture =
            "M3 3 H10 V10 H3 Z M14 3 H21 V10 H14 Z M3 14 H10 V21 H3 Z M14 14 H21 V21 H14 Z";
        private const string IconQuality =
            "M12 3 L21 8 L12 13 L3 8 Z M4 12 L12 17 L20 12 L21 13 L12 18.5 L3 13 Z";
        private const string IconGrass =
            "M4 20 C5 14 8 9 12 4 C11 10 11 15 12 20 Z " +
            "M12 20 C13 14 16 9 20 5 C19 11 19 16 20 20 Z";
        private const string IconSky =
            "M6.5 19 H18 A4.5 4.5 0 0 0 18 10 A6 6 0 0 0 6.5 11.5 " +
            "A3.8 3.8 0 0 0 6.5 19 Z";
        private const string IconShield =
            "M12 3 L20 6 V12 C20 16.5 16.7 19.8 12 21 C7.3 19.8 4 16.5 4 12 V6 Z";
        private const string IconFlag = "M6 3 L18 3 L18 21 L12 17 L6 21 Z";

        private static readonly int[] QualityValues = { -1, 0, 1, 2, 3 };
        private static readonly string[] QualityNames =
        {
            "Padrão", "Mínima · 0", "Baixa · 1", "Média · 2", "Alta · 3"
        };

        private readonly AppState _state;
        private readonly Button[] _qualityButtons;
        private readonly ToggleSwitch _noGrassToggle;
        private readonly ToggleSwitch _graySkyToggle;
        private readonly TextBlock _headerStatus;
        private readonly TextBlock _qualityStatus;
        private readonly TextBlock _grassStatus;
        private readonly TextBlock _skyStatus;
        private readonly TextBlock _noticeText;
        private readonly Border _notice;
        private readonly StackPanel _flagRows;
        private readonly TextBlock _flagsSummary;
        private readonly Button _resetButton;
        private bool _syncing;

        public TexturesView(AppState state)
        {
            _state = state;
            _qualityButtons = new Button[QualityValues.Length];

            _headerStatus = Palette.Label("padrão do Roblox", 10.5,
                Palette.Text, FontWeights.Normal);
            _qualityStatus = Palette.Label("padrão do Roblox", 10.5,
                Palette.Muted, FontWeights.Normal);
            _grassStatus = Palette.Label("desligado", 10.5,
                Palette.Muted, FontWeights.Normal);
            _skyStatus = Palette.Label("desligado", 10.5,
                Palette.Muted, FontWeights.Normal);

            _noGrassToggle = new ToggleSwitch(_state.Settings.TextureNoGrass);
            _noGrassToggle.ToolTip = "zera a distância e o balanço da grama do terreno";
            _noGrassToggle.Changed += delegate
            {
                if (_syncing) return;
                ApplyTextures(_state.Settings.TextureQuality, _noGrassToggle.IsOn,
                    _state.Settings.TextureGraySky);
            };

            _graySkyToggle = new ToggleSwitch(_state.Settings.TextureGraySky);
            _graySkyToggle.ToolTip = "troca o céu por um cinza plano e remove as estrelas";
            _graySkyToggle.Changed += delegate
            {
                if (_syncing) return;
                ApplyTextures(_state.Settings.TextureQuality, _state.Settings.TextureNoGrass,
                    _graySkyToggle.IsOn);
            };

            _noticeText = Palette.Label(string.Empty, 10.5, Palette.Amber,
                FontWeights.Normal);
            _noticeText.TextWrapping = TextWrapping.Wrap;

            _notice = new Border();
            _notice.Background = Palette.PanelAlt;
            _notice.BorderBrush = Palette.Amber;
            _notice.BorderThickness = new Thickness(1);
            _notice.CornerRadius = new CornerRadius(8);
            _notice.Padding = new Thickness(12, 8, 12, 8);
            _notice.Margin = new Thickness(0, 0, 0, 10);
            _notice.Child = _noticeText;
            _notice.Visibility = Visibility.Collapsed;

            _flagRows = new StackPanel();
            _flagRows.Margin = new Thickness(0, 10, 0, 0);
            _flagsSummary = Palette.Label(string.Empty, 10,
                Palette.Muted, FontWeights.Normal);
            _flagsSummary.TextWrapping = TextWrapping.Wrap;
            _flagsSummary.Margin = new Thickness(0, 8, 0, 0);

            _resetButton = Palette.MakeButton("Restaurar padrão", false);
            _resetButton.Padding = new Thickness(11, 5, 11, 5);
            _resetButton.Margin = new Thickness(0);
            _resetButton.ToolTip = "desliga a qualidade forçada, a grama e o céu cinza";
            _resetButton.Click += delegate { ApplyTextures(-1, false, false); };

            Margin = new Thickness(20, 16, 20, 12);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Children.Add(BuildHeader());

            StackPanel stack = new StackPanel();
            stack.Children.Add(_notice);
            stack.Children.Add(QualityCard());
            stack.Children.Add(GrassCard());
            stack.Children.Add(SkyCard());
            stack.Children.Add(AppliedFlagsCard());
            stack.Children.Add(AllowlistCard());

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = stack;
            Grid.SetRow(scroll, 1);
            Children.Add(scroll);

            _state.Changed += Refresh;
            Refresh();
        }

        public void Refresh()
        {
            if (_qualityButtons == null || _qualityButtons[0] == null) return;

            Settings settings = _state.Settings;
            bool optimize = settings.Optimize;

            // While Modo Desempenho is on, its fixed set wins over this page.
            // Showing its effective values (and disabling the controls) avoids
            // pretending that a custom choice is being applied.
            int quality = optimize ? 0 : settings.TextureQuality;
            bool grass = optimize || settings.TextureNoGrass;
            bool sky = optimize || settings.TextureGraySky;

            _syncing = true;
            try
            {
                for (int i = 0; i < _qualityButtons.Length; i++)
                {
                    bool selected = QualityValues[i] == quality;
                    Palette.SetButtonBase(_qualityButtons[i],
                        selected ? (Brush)Palette.Accent : Palette.ButtonSecondary,
                        selected ? (Brush)Palette.Accent : Palette.Line,
                        selected ? (Brush)Palette.PrimaryButtonText : Palette.Text);
                    _qualityButtons[i].IsEnabled = !optimize;
                    _qualityButtons[i].Opacity = optimize ? 0.5 : 1.0;
                }

                _noGrassToggle.IsOn = grass;
                _noGrassToggle.IsHitTestVisible = !optimize;
                _noGrassToggle.Opacity = optimize ? 0.5 : 1.0;

                _graySkyToggle.IsOn = sky;
                _graySkyToggle.IsHitTestVisible = !optimize;
                _graySkyToggle.Opacity = optimize ? 0.5 : 1.0;

                _qualityStatus.Text = optimize
                    ? "mínima (0) · Modo Desempenho"
                    : TextureFlags.QualityLabel(settings.TextureQuality);
                _qualityStatus.Foreground = optimize || settings.TextureQuality >= 0
                    ? Palette.Accent : Palette.Muted;

                _grassStatus.Text = grass ? "ligado" : "desligado";
                _grassStatus.Foreground = grass ? Palette.Good : Palette.Muted;
                _skyStatus.Text = sky ? "ligado" : "desligado";
                _skyStatus.Foreground = sky ? Palette.Good : Palette.Muted;

                _headerStatus.Text = optimize ? "Modo Desempenho ativo"
                    : HeaderSummary(settings);

                List<string> notices = new List<string>();
                if (settings.PresetOnly)
                    notices.Add("Modo presets ativo: só flags presentes em algum preset salvo " +
                        "são aplicadas na memória e no ClientAppSettings.");
                if (optimize)
                    notices.Add("Modo Desempenho ligado: ele tem prioridade e fixa textura " +
                        "mínima (0), sem grama e céu cinza. Desligue em Configurações para " +
                        "personalizar esta página.");
                _noticeText.Text = JoinLines(notices);
                _notice.Visibility = notices.Count > 0
                    ? Visibility.Visible : Visibility.Collapsed;

                _resetButton.IsEnabled = !optimize;
                _resetButton.Opacity = optimize ? 0.45 : 1.0;

                RebuildAppliedFlags(optimize);
            }
            finally
            {
                _syncing = false;
            }
        }

        private static string HeaderSummary(Settings settings)
        {
            int count = 0;
            if (settings.TextureQuality >= 0) count++;
            if (settings.TextureNoGrass) count++;
            if (settings.TextureGraySky) count++;

            if (count == 0) return "padrão do Roblox";
            if (count == 1) return "1 opção ativa";
            return count.ToString(CultureInfo.InvariantCulture) + " opções ativas";
        }

        private static string JoinLines(List<string> lines)
        {
            string text = string.Empty;
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0) text += Environment.NewLine;
                text += lines[i];
            }
            return text;
        }

        private void ApplyTextures(int quality, bool noGrass, bool graySky)
        {
            if (_syncing || _state.Settings.Optimize) return;
            _state.SetTextures(quality, noGrass, graySky);
            Refresh();
        }

        // ---------- header ----------

        private UIElement BuildHeader()
        {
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
            line.Children.Add(_headerStatus);
            pill.Child = line;

            return Palette.Hero("TEXTURAS",
                "qualidade das texturas, grama e céu do Roblox", IconTexture, pill, 5);
        }

        // ---------- cards ----------

        private UIElement QualityCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconQuality, "QUALIDADE DAS TEXTURAS",
                "nível de detalhe das texturas do chão e das peças", _qualityStatus));

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.Margin = new Thickness(0, 12, 0, 0);

            for (int i = 0; i < QualityValues.Length; i++)
            {
                int value = QualityValues[i];
                Button button = Palette.MakeButton(QualityNames[i], false);
                button.FontSize = 11.5;
                button.Padding = new Thickness(13, 6, 13, 6);
                button.Margin = new Thickness(0, 0, 8, 0);
                button.ToolTip = value < 0
                    ? "remove a sobrescrita e deixa o Roblox escolher as texturas"
                    : "força a qualidade das texturas para " + TextureFlags.QualityLabel(value);
                button.Click += delegate
                {
                    ApplyTextures(value, _state.Settings.TextureNoGrass,
                        _state.Settings.TextureGraySky);
                };
                _qualityButtons[i] = button;
                buttons.Children.Add(button);
            }
            body.Children.Add(buttons);

            TextBlock note = Palette.Label(
                "mínima (0) é o mesmo nível usado pelo Modo Desempenho: o chão fica liso, " +
                "quase sem detalhe, e é a opção mais leve. Alta (3) é a qualidade máxima.",
                9.5, Palette.Muted, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(note);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private UIElement GrassCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconGrass, "GRAMA E VEGETAÇÃO",
                "remove a grama do terreno e para o balanço", null));

            Grid row = new Grid();
            row.Margin = new Thickness(0, 12, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel text = new StackPanel();
            text.Children.Add(Palette.Label("Sem grama", 12,
                Palette.Text, FontWeights.SemiBold));

            TextBlock hint = Palette.Label(
                "zera FIntFRMMinGrassDistance, FIntFRMMaxGrassDistance e " +
                "FIntGrassMovementReducedMotionFactor: a grama some e não balança.",
                10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(0, 3, 14, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(hint);
            row.Children.Add(text);

            StackPanel control = new StackPanel();
            control.Orientation = Orientation.Horizontal;
            control.VerticalAlignment = VerticalAlignment.Center;
            _grassStatus.Margin = new Thickness(0, 0, 9, 0);
            control.Children.Add(_grassStatus);
            control.Children.Add(_noGrassToggle);
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            body.Children.Add(row);

            TextBlock greenHint = Palette.Label(
                "Dica para um campo mais verde: a allowlist não tem flag de cor do terreno. " +
                "Aumente um pouco a saturação/vibrance no painel da placa de vídeo " +
                "(NVIDIA/AMD/Intel) — isso afeta a tela toda. Com qualidade mínima (0) + " +
                "sem grama o chão também fica mais uniforme.",
                9.5, Palette.Muted, FontWeights.Normal);
            greenHint.TextWrapping = TextWrapping.Wrap;
            greenHint.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(greenHint);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private UIElement SkyCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconSky, "CÉU",
                "céu cinza plano, sem estrelas, para aliviar a GPU", null));

            Grid row = new Grid();
            row.Margin = new Thickness(0, 12, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel text = new StackPanel();
            text.Children.Add(Palette.Label("Céu cinza", 12,
                Palette.Text, FontWeights.SemiBold));

            TextBlock hint = Palette.Label(
                "aplica FFlagDebugSkyGray = true: o céu vira um cinza plano e as estrelas " +
                "somem. É a mesma flag usada pelo Modo Desempenho.",
                10.5, Palette.Muted, FontWeights.Normal);
            hint.Margin = new Thickness(0, 3, 14, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(hint);
            row.Children.Add(text);

            StackPanel control = new StackPanel();
            control.Orientation = Orientation.Horizontal;
            control.VerticalAlignment = VerticalAlignment.Center;
            _skyStatus.Margin = new Thickness(0, 0, 9, 0);
            control.Children.Add(_skyStatus);
            control.Children.Add(_graySkyToggle);
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            body.Children.Add(row);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private UIElement AppliedFlagsCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconFlag, "FLAGS DE TEXTURA APLICADAS",
                "nomes completos que entram na memória e no ClientAppSettings", _resetButton));
            body.Children.Add(_flagRows);
            body.Children.Add(_flagsSummary);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private void RebuildAppliedFlags(bool optimize)
        {
            _flagRows.Children.Clear();

            List<FlagEntry> flags = new List<FlagEntry>();
            if (optimize)
            {
                IList<FlagEntry> all = Optimizer.Entries();
                for (int i = 0; i < all.Count; i++)
                    if (TextureFlags.IsTextureKey(all[i].Name)) flags.Add(all[i]);
            }
            else
            {
                IList<FlagEntry> active = TextureFlags.Entries(_state.Settings.TextureQuality,
                    _state.Settings.TextureNoGrass, _state.Settings.TextureGraySky);
                for (int i = 0; i < active.Count; i++) flags.Add(active[i]);
            }

            if (flags.Count == 0)
            {
                TextBlock empty = Palette.Label(
                    "nenhuma flag de textura ativa · o Roblox usa as texturas padrão",
                    10.5, Palette.Muted, FontWeights.Normal);
                empty.TextWrapping = TextWrapping.Wrap;
                _flagRows.Children.Add(empty);
            }
            else
            {
                for (int i = 0; i < flags.Count; i++) _flagRows.Children.Add(FlagRow(flags[i]));
            }

            if (optimize)
            {
                _flagsSummary.Text = "em uso: Modo Desempenho — ele tem prioridade e fixa " +
                    "textura mínima (0), sem grama e céu cinza.";
                _flagsSummary.Foreground = Palette.Amber;
            }
            else if (flags.Count > 0)
            {
                _flagsSummary.Text = "aplicadas na memória e no ClientAppSettings · flags " +
                    "manuais com o mesmo nome são sobrepostas enquanto a opção está ligada · " +
                    "ao desligar, os valores em memória valem até reiniciar o Roblox";
                _flagsSummary.Foreground = Palette.Muted;
            }
            else
            {
                _flagsSummary.Text = "escolha uma qualidade ou ligue uma opção acima para " +
                    "gerar as flags desta página.";
                _flagsSummary.Foreground = Palette.Muted;
            }
        }

        private static Border FlagRow(FlagEntry entry)
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock name = Palette.MonoLabel(entry.Name, 10.5, Palette.Text);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.ToolTip = entry.Name;
            row.Children.Add(name);

            TextBlock value = Palette.MonoLabel(entry.EffectiveText, 10.5, Palette.Accent);
            value.VerticalAlignment = VerticalAlignment.Center;
            value.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(value, 1);
            row.Children.Add(value);

            Border shell = new Border();
            shell.Background = Palette.PanelAlt;
            shell.BorderBrush = Palette.Line;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(5);
            shell.Padding = new Thickness(9, 6, 9, 6);
            shell.Margin = new Thickness(0, 0, 0, 4);
            shell.Child = row;
            return shell;
        }

        private UIElement AllowlistCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconShield, "ALLOWLIST DO ROBLOX",
                "o que o cliente atual aceita e o que fica de fora", null));

            TextBlock intro = Palette.Label(
                "estas flags de terreno/textura saíram da allowlist oficial e o cliente " +
                "atual as ignora. O BRstrap não usa injeção de memória para forçá-las:",
                10.5, Palette.Muted, FontWeights.Normal);
            intro.TextWrapping = TextWrapping.Wrap;
            intro.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(intro);

            Border code = new Border();
            code.Background = Palette.PanelAlt;
            code.BorderBrush = Palette.Line;
            code.BorderThickness = new Thickness(1);
            code.CornerRadius = new CornerRadius(6);
            code.Padding = new Thickness(10, 8, 10, 8);
            code.Margin = new Thickness(0, 8, 0, 0);

            StackPanel names = new StackPanel();
            string[] ignored =
            {
                "FIntTerrainArraySliceSize",
                "FStringTerrainMaterialTable2022",
                "FStringTerrainMaterialTablePre2022",
                "FStringPartTexturePackTable2022",
                "FStringPartTexturePackTablePre2022"
            };
            for (int i = 0; i < ignored.Length; i++)
            {
                TextBlock name = Palette.MonoLabel(ignored[i], 10.5, Palette.Text);
                name.Margin = new Thickness(0, i == 0 ? 0 : 3, 0, 0);
                names.Children.Add(name);
            }
            code.Child = names;
            body.Children.Add(code);

            TextBlock outro = Palette.Label(
                "para o chão o mais liso permitido, use a qualidade mínima (0) e desligue a " +
                "grama. RenderTextureTotalBudgetCount e FIntMaxCloudAssetDimension também " +
                "ficam fora do conjunto gerenciado.",
                9.5, Palette.Muted, FontWeights.Normal);
            outro.TextWrapping = TextWrapping.Wrap;
            outro.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(outro);

            TextBlock colorTitle = Palette.Label("COR DO TERRENO", 9,
                Palette.Muted, FontWeights.SemiBold);
            colorTitle.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(colorTitle);

            TextBlock colorNote = Palette.Label(
                "a allowlist também não tem flag de cor do terreno: nenhuma flag permitida " +
                "deixa o chão mais verde. Para isso, use Terrain.MaterialColors, " +
                "MaterialVariant ou ColorCorrection no seu jogo (Studio), ou aumente a " +
                "saturação no driver de vídeo — o que afeta a tela toda.",
                9.5, Palette.Muted, FontWeights.Normal);
            colorNote.TextWrapping = TextWrapping.Wrap;
            colorNote.Margin = new Thickness(0, 3, 0, 0);
            body.Children.Add(colorNote);

            Border card = Palette.SurfaceCard(body);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }
    }
}
