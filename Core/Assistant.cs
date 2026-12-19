// Local assistant: explains flags (curated knowledge + name heuristics),
// reads the live BRstrap state for diagnostics and troubleshooting.
// Everything runs offline on this PC.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BRStrap.Core
{
    public enum AssistantTone { Ok, Info, Warn, Bad }

    public sealed class AssistantCheck
    {
        public string Label;
        public string Value;
        public string Hint;
        public AssistantTone Tone;

        public AssistantCheck(string label, string value, string hint, AssistantTone tone)
        {
            Label = label;
            Value = value;
            Hint = hint ?? string.Empty;
            Tone = tone;
        }
    }

    public sealed class AssistantSnapshot
    {
        public DateTime CapturedDate;
        public string CapturedAt = string.Empty;

        public bool RobloxInstalled;
        public int RobloxRunning;
        public string InstalledVersion = string.Empty;
        public string PreferredVersion = string.Empty;
        public bool PreferredMissing;

        public string OffsetsVersion = string.Empty;
        public int OffsetsCount;
        public bool OffsetsCacheExists;

        public int SavedFlags;
        public int EnabledFlags;
        public int Presets;
        public string ActivePreset = string.Empty;
        public int FrameCap;
        public bool PresetOnly;
        public bool Optimize;
        public bool AutoReapply;
        public bool AutoApplyOnLaunch;
        public int IntervalSeconds;
        public bool XmlCapKnown;
        public int XmlFrameCap;
        public bool MemoryRunning;
        public int MemoryApplied;
        public int MemoryTotal;
        public int BackupCount;
        public bool JournalPresent;
        public int WarnLogs;
        public string LastApply = "nunca";

        public List<string> RecentWarnings = new List<string>();
        public List<AssistantCheck> Checks = new List<AssistantCheck>();

        public string OffsetsText()
        {
            if (!OffsetsCacheExists) return "sem cache";
            if (OffsetsVersion.Length == 0) return "cache ilegível";
            return OffsetsVersion + (OffsetsCount > 0 ? " (" + OffsetsCount + " RVAs)" : string.Empty);
        }

        public string MemoryText()
        {
            if (RobloxRunning <= 0) return "Roblox fechado";
            if (MemoryTotal > 0)
                return MemoryApplied + "/" + MemoryTotal + (MemoryRunning ? " na memória" : " em andamento");
            return "aguardando sincronizar";
        }

        public string Compact()
        {
            StringBuilder sb = new StringBuilder();
            if (!RobloxInstalled)
                sb.AppendLine("- Roblox: não instalado");
            else
                sb.AppendLine("- Roblox: " + InstalledVersion + ", " +
                    (RobloxRunning > 0 ? "rodando" : "parado") +
                    (PreferredMissing ? "; versão preferida ausente" : string.Empty));

            sb.AppendLine("- Offsets: " + OffsetsText());
            sb.AppendLine("- Flags: " + SavedFlags + " salvas, " + EnabledFlags + " ativas; modo presets: " +
                (PresetOnly ? "ligado" : "desligado") + "; presets salvos: " + Presets +
                (ActivePreset.Length > 0 ? "; preset ativo: " + ActivePreset : string.Empty));
            sb.AppendLine("- Framecap: " + (FrameCap > 0
                    ? FrameCap.ToString(CultureInfo.InvariantCulture)
                    : "0 (desligado)") +
                (XmlCapKnown
                    ? " (XML atual: " + XmlFrameCap.ToString(CultureInfo.InvariantCulture) + ")"
                    : " (XML atual: desconhecido)") +
                "; Modo Desempenho: " + (Optimize ? "ligado" : "desligado") +
                "; auto-reapply: " + (AutoReapply
                    ? "ligado a cada " + IntervalSeconds + " s"
                    : "desligado") +
                "; aplicar ao abrir: " + (AutoApplyOnLaunch ? "ligado" : "desligado"));
            sb.AppendLine("- Memória: " + MemoryText());
            sb.AppendLine("- Backups: " + BackupCount + "; sessão com journal: " +
                (JournalPresent ? "sim" : "não") + "; última aplicação: " + LastApply);
            sb.AppendLine("- Avisos recentes no log: " + WarnLogs);
            return sb.ToString();
        }
    }

    public sealed class AssistantEngine
    {
        private readonly AppState _state;
        private readonly Dictionary<string, string> _known =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _valueHints =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _lastFlag = string.Empty;

        private static readonly string[] Prefixes =
        {
            "DFDouble", "DFString", "DFFlag", "DFInt",
            "FDouble", "FString", "FFlag", "FInt"
        };

        private static readonly string[] StopWords =
        {
            "para", "como", "qual", "quais", "onde", "porque", "porquê", "quando", "sobre",
            "the", "and", "com", "sem", "uma", "uns", "umas", "dos", "das", "que", "nao",
            "não", "meu", "minha", "meus", "minhas", "esta", "estao", "estou", "flag", "flags",
            "fastflag", "fastflags", "roblox", "brstrap", "strap", "fazer", "faz", "funciona",
            "significa", "explica", "explique", "mostra", "mostre", "quero", "saber", "tem",
            "tudo", "isso", "esse", "essa", "este", "esta", "aqui"
        };

        public AssistantEngine(AppState state)
        {
            _state = state;

            AddKnown("TaskSchedulerTargetFps",
                "Alvo de FPS do agendador do cliente. O motor do Roblox limita esse caminho a 240; " +
                "acima disso o BRstrap usa o FramerateCap no GlobalBasicSettings_13.xml com o overlay de flags.",
                "O BRstrap usa 0 dentro do overlay quando o framecap passa de 240; para definir o limite use " +
                "Início > Framerate cap (ex.: 240, 360 ou Max).");
            AddKnown("ApplicationFrameRatePolicy",
                "Liga a política de framerate do cliente. O BRstrap ativa junto com o overlay quando o framecap passa de 240.",
                "true — o overlay do framecap liga essa flag automaticamente.");
            AddKnown("ApplicationFrameRateClampToDisplay",
                "Prende (true) ou não (false) o FPS à taxa do monitor. O BRstrap usa false no overlay do framecap.",
                "false — o overlay usa false para não prender o FPS à taxa do monitor.");
            AddKnown("DebugFRMQualityLevelOverride",
                "Sobrescreve o nível de qualidade gráfica do render (1 a 21). O Modo Desempenho do BRstrap " +
                "usa 1 (mínimo); nos clientes atuais isso também limita a distância de renderização. " +
                "Está na allowlist oficial.",
                "1 a 21 (1 = mínimo, 21 = máximo). Use 1 para o maior ganho ou teste 2–5 para equilíbrio.");
            AddKnown("DebugDynamicRenderKiloPixels",
                "Resolução interna dinâmica em kilopixels. Valores menores renderizam menos pixels e ajudam o FPS; " +
                "não está na allowlist atual do Roblox, então o cliente atual ignora.");
            AddKnown("RenderPostFxBasePixelCount",
                "Base de pixels do pós-processamento; 0 desliga esse orçamento. Não está na allowlist atual.");
            AddKnown("DisablePostFx",
                "Desliga os efeitos de pós-processamento. Não está na allowlist atual do Roblox.");
            AddKnown("DebugForceMSAASamples",
                "Força a quantidade de amostras de MSAA. 1 desliga o antialiasing; o Modo Desempenho usa 1. " +
                "Está na allowlist oficial.",
                "1 desliga o antialiasing; 2, 4 ou 8 aumentam a qualidade e custam mais FPS.");
            AddKnown("RenderShadowIntensity",
                "Intensidade das sombras. 0 remove as sombras; não está na allowlist atual do Roblox.");
            AddKnown("TextureQualityOverrideEnabled",
                "Liga a sobrescrita da qualidade das texturas. O Modo Desempenho usa true. Está na allowlist oficial.",
                "true para ligar; combine com TextureQualityOverride.");
            AddKnown("TextureQualityOverride",
                "Qualidade das texturas forçada (0 a 3). 0 é o mínimo e deixa o chão liso; o Modo Desempenho usa 0. " +
                "Está na allowlist oficial.",
                "0 a 3 (0 = mínimo, 3 = máximo); use junto com TextureQualityOverrideEnabled=true.");
            AddKnown("CSGLevelOfDetailSwitchingDistance",
                "Distância em studs em que malhas CSG trocam para um nível de detalhe menor; menor dá mais FPS " +
                "e deixa o visual mais simples. O Modo Desempenho usa 100. Está na allowlist oficial.",
                "Em studs: menor = LOD mais simples e mais FPS. O BRstrap usava 100.");
            AddKnown("CSGLevelOfDetailSwitchingDistanceL12",
                "Distância de troca de LOD CSG para qualidade 1-2. O Modo Desempenho usa 75. Está na allowlist oficial.",
                "Em studs; o BRstrap usava 75.");
            AddKnown("CSGLevelOfDetailSwitchingDistanceL23",
                "Distância de troca de LOD CSG para qualidade 2-3. O Modo Desempenho usa 100. Está na allowlist oficial.",
                "Em studs; o BRstrap usava 100.");
            AddKnown("CSGLevelOfDetailSwitchingDistanceL34",
                "Distância de troca de LOD CSG para qualidade 3-4. O Modo Desempenho usa 150. Está na allowlist oficial.",
                "Em studs; o BRstrap usava 150.");
            AddKnown("FRMMinGrassDistance",
                "Distância mínima em que a grama do terreno aparece. 0 desliga a grama junto com FRMMaxGrassDistance. " +
                "O Modo Desempenho usa 0. Está na allowlist oficial.",
                "0 desliga a grama junto com FRMMaxGrassDistance=0.");
            AddKnown("FRMMaxGrassDistance",
                "Distância máxima em que a grama do terreno aparece. 0 desliga a grama. O Modo Desempenho usa 0. " +
                "Está na allowlist oficial.",
                "0 desliga a grama; combine com FRMMinGrassDistance=0.");
            AddKnown("GrassMovementReducedMotionFactor",
                "Fator de movimento da grama (0 a 100). 0 para a animação da grama; o Modo Desempenho usa 0. " +
                "Está na allowlist oficial.",
                "0 a 100; 0 para a animação da grama.");
            AddKnown("DebugSkyGray",
                "Troca o céu por um cinza plano e remove as estrelas. O Modo Desempenho usa true; alivia o custo " +
                "do céu em GPUs fracas. Está na allowlist oficial.",
                "true troca o céu por cinza plano e remove as estrelas.");
            AddKnown("DebugPauseVoxelizer",
                "Pausa a atualização do voxelizer de iluminação; alivia o custo de luz em troca de luzes mais " +
                "simples. O Modo Desempenho usa true. Está na allowlist oficial.",
                "true pausa o voxelizer de iluminação (luzes mais simples, mais FPS).");
            AddKnown("TerrainArraySliceSize",
                "Tamanho das fatias de dados do terreno; 0 desligava o detalhe/textura do terreno. Ficou fora da " +
                "allowlist oficial do Roblox (set/2025), então o cliente atual ignora essa flag.");
            AddKnown("PartTexturePackTable2022",
                "Tabela de texturas de materiais das peças (pacote 2022); vazia removia as texturas do chão/peças. " +
                "Fora da allowlist oficial atual do Roblox.");
            AddKnown("PartTexturePackTablePre2022",
                "Tabela de texturas de materiais das peças (pacote antigo); vazia removia as texturas. " +
                "Fora da allowlist oficial atual do Roblox.");
            AddKnown("TerrainMaterialTable2022",
                "Tabela de materiais do terreno (2022); vazia removia a textura do terreno. " +
                "Fora da allowlist oficial atual do Roblox.");
            AddKnown("TerrainMaterialTablePre2022",
                "Tabela de materiais do terreno (antiga); vazia removia a textura do terreno. " +
                "Fora da allowlist oficial atual do Roblox.");
            AddKnown("DebugGraphicsPreferD3D11",
                "Pede ao cliente para preferir Direct3D 11 como API gráfica, quando disponível.");
            AddKnown("DebugGraphicsPreferVulkan",
                "Pede ao cliente para preferir Vulkan como API gráfica, quando disponível.");
            AddKnown("DebugGraphicsPreferOpenGL",
                "Pede ao cliente para preferir OpenGL como API gráfica, quando disponível.");
        }

        private void AddKnown(string bareName, string description, string valueHint = null)
        {
            _known[bareName] = description;
            if (!string.IsNullOrEmpty(valueHint)) _valueHints[bareName] = valueHint;
        }

        public string Welcome
        {
            get
            {
                return "Oi! Sou a IA do BRstrap. Explico o que uma flag faz, procuro no catálogo e leio o " +
                    "estado do app para ajudar a resolver problemas.\n\n" +
                    "• envie o nome de uma flag, ex.: DFIntDebugFRMQualityLevelOverride\n" +
                    "• depois pergunte \"qual o tipo?\" ou \"qual valor usar?\" que eu continuo na mesma flag\n" +
                    "• pergunte \"minhas flags\", \"diagnóstico completo\" ou \"auto-reapply\" para ver o estado atual\n" +
                    "• descreva o problema, ex.: \"minhas flags não estão aplicando\" ou \"o framecap não mudou\"\n\n" +
                    "Se você errar a grafia de uma flag, eu sugiro nomes parecidos do catálogo. " +
                    "Funciono offline com a base local e com o estado do app; nada sai do seu PC.";
            }
        }

        // ---------- live diagnostics ----------

        public AssistantSnapshot Snapshot()
        {
            AssistantSnapshot s = new AssistantSnapshot();
            s.CapturedDate = DateTime.Now;
            s.CapturedAt = s.CapturedDate.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

            ClientInstall active = RobloxClient.Newest();
            s.RobloxInstalled = active != null;
            s.RobloxRunning = RobloxClient.Running();
            s.InstalledVersion = active == null ? string.Empty : active.Name;
            s.PreferredVersion = _state.Settings.PreferredVersion ?? string.Empty;
            s.PreferredMissing = active != null && s.PreferredVersion.Length > 0 &&
                !SameVersion(active.Name, s.PreferredVersion);

            string offsetsPath = Path.Combine(ClientSettings.AppDir, "offsets.json");
            s.OffsetsCacheExists = File.Exists(offsetsPath);
            int count;
            s.OffsetsVersion = ReadOffsetsVersion(out count);
            s.OffsetsCount = count;

            s.SavedFlags = _state.Loaded.Count;
            s.EnabledFlags = _state.Included;
            s.Presets = Library.Presets().Length;
            s.ActivePreset = _state.ActivePreset ?? string.Empty;
            s.FrameCap = _state.Settings.FrameCap;
            s.PresetOnly = _state.Settings.PresetOnly;
            s.Optimize = _state.Settings.Optimize;
            s.AutoReapply = _state.Settings.AutoReapply;
            s.AutoApplyOnLaunch = _state.Settings.AutoApplyOnLaunch;
            s.IntervalSeconds = _state.Settings.IntervalSeconds;
            ReadXmlCap(s);
            s.MemoryRunning = _state.MemoryRunning;
            s.MemoryApplied = _state.MemoryApplied;
            s.MemoryTotal = _state.MemoryTotal;
            s.BackupCount = CountBackups();
            s.JournalPresent = File.Exists(ClientSettings.JournalPath);
            s.LastApply = _state.LastApplyText ?? "nunca";

            CollectLogs(s);
            BuildChecks(s);
            return s;
        }

        private static string ReadOffsetsVersion(out int count)
        {
            count = 0;
            try
            {
                string path = Path.Combine(ClientSettings.AppDir, "offsets.json");
                if (!File.Exists(path)) return string.Empty;

                JObj root = Json.ParseObject(File.ReadAllText(path));
                string version = root["version"] as string;
                JObj flags = root["flags"] as JObj;
                if (flags != null) count = flags.Count;
                return version ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static void ReadXmlCap(AssistantSnapshot s)
        {
            try
            {
                string path = GlobalSettings.FilePath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                int cap;
                if (GlobalSettings.TryReadCapText(File.ReadAllText(path), out cap))
                {
                    s.XmlCapKnown = true;
                    s.XmlFrameCap = cap;
                }
            }
            catch (Exception)
            {
            }
        }

        private static int CountBackups()
        {
            try
            {
                if (!Directory.Exists(ClientSettings.BackupDir)) return 0;
                return Directory.GetDirectories(ClientSettings.BackupDir).Length;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private void CollectLogs(AssistantSnapshot s)
        {
            int scanned = 0;
            for (int i = _state.Logs.Count - 1; i >= 0 && scanned < 400; i--, scanned++)
            {
                LogRow row = _state.Logs[i];
                if (!string.Equals(row.Level, "WARN", StringComparison.OrdinalIgnoreCase)) continue;

                s.WarnLogs += Math.Max(1, row.Repeat);
                if (s.RecentWarnings.Count >= 3) continue;

                bool duplicate = false;
                for (int j = 0; j < s.RecentWarnings.Count; j++)
                    if (string.Equals(s.RecentWarnings[j], row.Text, StringComparison.Ordinal))
                        duplicate = true;
                if (!duplicate) s.RecentWarnings.Add(row.Text ?? string.Empty);
            }
        }

        private void BuildChecks(AssistantSnapshot s)
        {
            // Roblox
            if (!s.RobloxInstalled)
                s.Checks.Add(new AssistantCheck("ROBLOX", "não instalado",
                    "Instale o Roblox para o BRstrap localizar o cliente.", AssistantTone.Bad));
            else if (s.RobloxRunning > 0)
                s.Checks.Add(new AssistantCheck("ROBLOX", "rodando",
                    "build " + s.InstalledVersion, AssistantTone.Ok));
            else
                s.Checks.Add(new AssistantCheck("ROBLOX", "parado",
                    "build " + s.InstalledVersion + " · a memória entra quando abrir", AssistantTone.Info));

            if (s.PreferredMissing)
                s.Checks.Add(new AssistantCheck("VERSÃO PREFERIDA", "ausente",
                    s.PreferredVersion + " não está instalada; usando a mais recente. Escolha outra em Configurações.",
                    AssistantTone.Warn));

            // Offsets cache
            if (!s.OffsetsCacheExists)
                s.Checks.Add(new AssistantCheck("OFFSETS", "sem cache",
                    "A primeira aplicacao cria o offsets.json a partir do build instalado.", AssistantTone.Warn));
            else if (s.OffsetsVersion.Length == 0)
                s.Checks.Add(new AssistantCheck("OFFSETS", "cache ilegível",
                    "Use Configuracoes > Corrigir offsets; a proxima aplicacao recria o cache.", AssistantTone.Bad));
            else if (s.RobloxInstalled && !SameVersion(s.InstalledVersion, s.OffsetsVersion))
                s.Checks.Add(new AssistantCheck("OFFSETS", "desatualizado",
                    "Cache de " + s.OffsetsVersion + " e build " + s.InstalledVersion +
                    ". Use Configurações > Corrigir offsets.", AssistantTone.Warn));
            else if (s.RobloxInstalled)
                s.Checks.Add(new AssistantCheck("OFFSETS", "compatível",
                    s.OffsetsVersion, AssistantTone.Ok));
            else
                s.Checks.Add(new AssistantCheck("OFFSETS", "em cache",
                    s.OffsetsText(), AssistantTone.Info));

            // Flags set
            if (s.SavedFlags == 0 && s.FrameCap == 0 && !s.Optimize)
            {
                s.Checks.Add(new AssistantCheck("FLAGS", "nenhuma flag",
                    "Adicione flags em FastFlags ou defina um framecap em Início.", AssistantTone.Warn));
            }
            else if (s.EnabledFlags == 0 && s.FrameCap == 0 && !s.Optimize)
            {
                s.Checks.Add(new AssistantCheck("FLAGS", "0 ativas",
                    s.SavedFlags + " salvas, mas nenhuma marcada como ativa.", AssistantTone.Warn));
            }
            else
            {
                string hint = s.ActivePreset.Length > 0 ? "preset ativo: " + s.ActivePreset : string.Empty;
                s.Checks.Add(new AssistantCheck("FLAGS",
                    s.SavedFlags + " salvas · " + s.EnabledFlags + " ativas",
                    hint, AssistantTone.Ok));
            }

            // Modes
            string modes = "framecap " + (s.FrameCap > 0
                ? s.FrameCap.ToString(CultureInfo.InvariantCulture)
                : "0") + " · presets " + (s.PresetOnly ? "ON" : "OFF") +
                " · desempenho " + (s.Optimize ? "ON" : "OFF");
            if (s.PresetOnly && s.Presets == 0)
                s.Checks.Add(new AssistantCheck("MODOS", modes,
                    "Modo presets ligado sem nenhum preset salvo: nada será aplicado. Desligue em Configurações.",
                    AssistantTone.Bad));
            else if (s.PresetOnly)
                s.Checks.Add(new AssistantCheck("MODOS", modes,
                    "O modo presets só aplica flags presentes em presets salvos e bloqueia edição e framecap.",
                    AssistantTone.Info));
            else if (s.Optimize)
                s.Checks.Add(new AssistantCheck("MODOS", modes,
                    "O Modo Desempenho reduz qualidade e texturas ao mínimo, tira a grama, simplifica as malhas e pausa o voxelizer.", AssistantTone.Info));
            else
                s.Checks.Add(new AssistantCheck("MODOS", modes, string.Empty, AssistantTone.Info));

            if (s.FrameCap > 0 && s.XmlCapKnown && s.XmlFrameCap != s.FrameCap)
                s.Checks.Add(new AssistantCheck("FRAMECAP",
                    "XML com " + s.XmlFrameCap.ToString(CultureInfo.InvariantCulture) +
                    " · salvo " + s.FrameCap.ToString(CultureInfo.InvariantCulture),
                    "O XML será regravado ao aplicar; reinicie o Roblox para o novo teto valer.",
                    AssistantTone.Warn));

            // Memory apply
            if (s.RobloxRunning > 0)
            {
                if (s.MemoryTotal > 0 && s.MemoryApplied >= s.MemoryTotal && s.MemoryApplied > 0)
                    s.Checks.Add(new AssistantCheck("MEMÓRIA",
                        s.MemoryApplied + "/" + s.MemoryTotal + " na memória",
                    "aplicacao direta em andamento", AssistantTone.Ok));
                else if (s.MemoryTotal > 0 && s.MemoryApplied < s.MemoryTotal)
                    s.Checks.Add(new AssistantCheck("MEMÓRIA",
                        s.MemoryApplied + "/" + s.MemoryTotal + " na memória",
                        "Algumas flags não entraram; veja Logs (WARN) e reabra o Roblox com o BRstrap aberto.",
                        AssistantTone.Warn));
                else
                    s.Checks.Add(new AssistantCheck("MEMÓRIA", "aguardando sincronizar",
                    "O Roblox esta aberto; a aplicacao sincroniza em instantes. Se persistir, reabra o Roblox.",
                        AssistantTone.Warn));
            }
            else
            {
                s.Checks.Add(new AssistantCheck("MEMÓRIA", "Roblox fechado",
                    "A aplicacao em memoria entra quando o cliente abrir.", AssistantTone.Info));
            }

            // Backups
            s.Checks.Add(new AssistantCheck("BACKUPS",
                s.BackupCount == 0 ? "nenhum ainda" : s.BackupCount + " salvo(s)",
                s.BackupCount == 0
                    ? "Um backup é criado antes de cada gravação."
                    : "Restaurar último backup fica em Configurações > BACKUP.",
                s.BackupCount == 0 ? AssistantTone.Info : AssistantTone.Ok));

            // Logs
            if (s.WarnLogs > 0)
                s.Checks.Add(new AssistantCheck("LOG", s.WarnLogs + " aviso(s) na sessão",
                    s.RecentWarnings.Count > 0 ? Truncate(s.RecentWarnings[0], 120) : "Veja a página Logs.",
                    AssistantTone.Warn));
            else
                s.Checks.Add(new AssistantCheck("LOG", "sem avisos na sessão", string.Empty, AssistantTone.Ok));
        }

        // ---------- local answers ----------

        public void ResetContext()
        {
            _lastFlag = string.Empty;
        }

        public string AnswerLocal(string question)
        {
            string q = (question ?? string.Empty).Trim();
            if (q.Length == 0) return "Digite uma pergunta ou o nome de uma flag.";

            string norm = Fold(q);
            if (IsGreeting(norm)) return Welcome;

            AssistantSnapshot s = Snapshot();

            // A specific flag name gets a flag card before any intent.
            List<string> flags = ExtractFlags(q);
            if (flags.Count > 0)
            {
                StringBuilder cards = new StringBuilder();
                for (int i = 0; i < flags.Count; i++)
                {
                    string card = ExplainFlag(flags[i]);
                    if (string.IsNullOrEmpty(card)) continue;
                    if (cards.Length > 0) cards.Append("\n\n").Append(new string('─', 24)).Append("\n\n");
                    cards.Append(card);
                }
                if (cards.Length > 0)
                {
                    _lastFlag = flags[0];
                    if (flags.Count == 1 && IsDirectFlagAttributeQuestion(norm))
                    {
                        string attribute = FollowUpAnswer(norm, flags[0]);
                        if (attribute != null) return attribute;
                    }
                    return cards.ToString();
                }
            }

            // Short follow-ups ("e o tipo dela?", "qual valor usar?") reuse the
            // last explained flag until another topic takes over.
            if (_lastFlag.Length > 0 && LooksLikeFlagFollowUp(norm))
            {
                string follow = FollowUpAnswer(norm, _lastFlag);
                if (follow != null) return follow;
            }

            if (LooksLikeFlagsStatusQuestion(norm))
            {
                _lastFlag = string.Empty;
                return FlagsStatusAnswer(s);
            }

            bool catalogQuestion = LooksLikeCatalogSearch(norm);
            if (catalogQuestion)
            {
                string early = SearchCatalog(norm);
                if (early.Length > 0)
                {
                    _lastFlag = string.Empty;
                    return early;
                }
            }

            string topic = AnswerTopic(norm, s);
            if (topic != null)
            {
                _lastFlag = string.Empty;
                return topic;
            }

            string similar = SuggestSimilarFlagAnswer(q, norm);
            if (similar.Length > 0)
            {
                _lastFlag = string.Empty;
                return similar;
            }

            string search = SearchCatalog(norm);
            if (search.Length > 0)
            {
                _lastFlag = string.Empty;
                return search;
            }

            if (catalogQuestion) return SearchMissAnswer();

            return "Não entendi exatamente o que você quer saber. Posso:\n" +
                "• explicar uma flag — envie o nome, ex.: DFIntDebugFRMQualityLevelOverride;\n" +
                "• procurar flags por assunto — ex.: \"flags de sombra\";\n" +
                "• diagnosticar o BRstrap — pergunte \"diagnóstico completo\" ou \"minhas flags não aplicam\".\n\n" +
                "O painel Estado agora, ao lado, mostra a situação do app em tempo real.";
        }

        private string InstallAnswer()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Instalar e atualizar o BRstrap");
            sb.AppendLine();
            sb.AppendLine("• O instalador é o BRstrap-Setup-3.0.exe (na pasta BRStrap-normal ou em dist).");
            sb.AppendLine("• Abra o instalador: ele mostra a versão instalada, o destino " +
                "(%LOCALAPPDATA%\\Programs\\BRStrap) e as opções de atalho.");
            sb.AppendLine("• Escolha criar atalho no Menu Iniciar, na Área de Trabalho e se quer abrir o " +
                "BRstrap ao terminar.");
            sb.AppendLine("• Clique em Instalar agora (ou Reinstalar). Não precisa de administrador; suas " +
                "configurações, backups e logs em %LOCALAPPDATA%\\BRStrap são mantidos.");
            sb.AppendLine("• Para remover, use Desinstalar no mesmo instalador; ele pergunta se você quer " +
                "apagar também os dados.");
            sb.AppendLine();
            sb.Append("Se você já tem o app aberto, feche-o antes de reinstalar: o instalador também fecha " +
                "sozinho, mas fechar pela janela garante a limpeza das flags.");
            return sb.ToString();
        }

        private string AnswerTopic(string norm, AssistantSnapshot s)
        {
            if (ContainsAny(norm, "diagnostico", "checar tudo", "ver estado", "como esta o app",
                    "o que esta errado", "estado completo", "estado atual"))
                return DiagnosticReport(s);

            if (ContainsWord(norm, "dfint", "dfflag", "dfdouble", "dfstring",
                    "fflag", "fint", "fdouble", "fstring", "prefixo", "prefixos"))
                return PrefixAnswer();

            if (ContainsAny(norm, "auto-reapply", "auto reapply", "auto-reaplic", "auto reaplic",
                    "autoaplic", "auto-aplic", "auto apply", "autoapply", "reaplic", "re-aplic",
                    "reapply", "aplicar ao abrir", "aplicar no abrir"))
                return AutoReapplyAnswer(s);

            if (IsFrameCapQuestion(norm))
                return FrameCapAnswer(s);

            if ((ContainsWord(norm, "textura", "texturas") ||
                 ContainsAny(norm, "qualidade das texturas", "ceu cinza")) &&
                !ContainsAny(norm, "sem textura", "chao", "allowlist"))
                return TexturesAnswer();

            if (ContainsAny(norm, "modo desempenho", "desempenho", "otimiza", "qualidade grafica",
                    "melhorar fps", "fps baixo", "travando", "sem textura", "chao", "grama",
                    "upscale", "fsr", "dlss", "nis", "super resolution", "resolucao interna") ||
                ContainsWord(norm, "lag"))
                return OptimizeAnswer(s);

            if (ContainsAny(norm, "preset", "presets", "somente leitura", "bloquead"))
                return PresetAnswer(s);

            if (!ContainsAny(norm, "desinstal") &&
                ContainsAny(norm, "instalador", "instalar o brstrap", "instalar brstrap",
                    "como instalar o brstrap", "como instalar brstrap", "reinstalar",
                    "instalacao do brstrap"))
                return InstallAnswer();

            if (ContainsAny(norm, "desinstal", "remover o brstrap", "remover brstrap",
                    "apagar o brstrap", "apagar brstrap", "tirar o brstrap"))
                return UninstallAnswer(s);

            if (ContainsAny(norm, "nao abre", "nao inicia", "nao esta abrindo", "nao quer abrir",
                    "roblox fecha", "fecha sozinho", "crash", "erro ao abrir", "falha ao abrir"))
                return LaunchAnswer(s);

            if (ContainsAny(norm, "como abrir", "como iniciar", "abrir roblox", "abrir o roblox",
                    "iniciar roblox", "iniciar o roblox", "abrir pelo brstrap", "abrir o jogo",
                    "jogar pelo brstrap"))
                return OpenRobloxAnswer(s);

            if (ContainsAny(norm, "nao aplica", "nao aplicam", "nao aplicou", "nao aplicando",
                    "nao esta aplicando", "sem efeito", "0 flags",
                    "zero flags") ||
                (ContainsAny(norm, "flag", "flags") &&
                 ContainsAny(norm, "nao", "nada", "ignorad", "bloquead", "sumiu", "sumiram")))
                return ApplyIssueAnswer(s);

            if (ContainsAny(norm, "offset", "offsets", "compatib", "versao", "version-",
                    "build", "desatualizad", "atualizar roblox"))
                return VersionAnswer(s);

            if (ContainsAny(norm, "backup", "restaurar", "restore"))
                return BackupAnswer(s);

            if (ContainsAny(norm, "discord", "atividade", "presence", "status no discord"))
                return DiscordAnswer(s);

            if (ContainsAny(norm, "erro", "aviso", "warn", "historico") ||
                ContainsWord(norm, "log", "logs"))
                return LogsAnswer(s);

            if (ContainsAny(norm, "atualiza", "update", "nova versao", "release", "github"))
                return UpdateAnswer(s);

            if (ContainsAny(norm, "monitor", "seguranca", "seguro", "banimento", "detect", "risco") ||
                ContainsWord(norm, "ban", "bans", "banido", "banida"))
                return MonitorAnswer(s);

            if (ContainsAny(norm, "fechar", "fechou", "limpa", "limpou", "sumiram", "sumiu",
                    "saiu", "encerrar", "restaura"))
                return CleanupAnswer(s);

            if (ContainsAny(norm, "fundo", "customiza", "vidro", "glass", "layout",
                    "vertical", "horizontal") ||
                ContainsWord(norm, "cor", "cores", "tema", "temas"))
                return CustomizationAnswer(s);

            if (ContainsAny(norm, "onde fica", "onde ficam", "onde encontro", "pasta", "caminho",
                    "diretorio", "arquivo", "configuracoes ficam", "dados ficam",
                    "dados do brstrap", "salvo em", "salvos em", "fica salvo", "ficam salvos",
                    "local dos dados"))
                return PathsAnswer(s);

            if (ContainsAny(norm, "obrigad", "valeu", "vlw", "thanks", "obg", "brigad", "agradec"))
                return "De nada! Se precisar, envie o nome de uma flag ou descreva o problema do BRstrap.";

            if (ContainsAny(norm, "o que e", "o que sao", "fastflag", "fastflags",
                    "como funciona o brstrap", "como usar", "como aplica", "ajuda", "help"))
            {
                if (ContainsAny(norm, "flag", "fastflag") &&
                    !ContainsAny(norm, "brstrap", "aplicar", "funciona o app"))
                    return FastFlagsAnswer(s);
                return GeneralAnswer(s);
            }

            return null;
        }

        private static bool IsFrameCapQuestion(string norm)
        {
            if (ContainsAny(norm, "framecap", "frame cap", "limite de fps", "limite de quadros",
                    "travar fps", "task scheduler", "target fps", "targetfps", "cap de fps",
                    "fps cap", "limitar fps", "limitar os fps", "max fps", "fps maximo",
                    "fps max", "travar os fps", "travar o fps", "quantos fps", "framerate"))
                return true;
            if (norm.IndexOf("fps", StringComparison.Ordinal) < 0) return false;
            if (ContainsAny(norm, "configur", "definir", "define", "colocar", "aumentar", "diminuir",
                    "mudar", "trocar", "limitar", "limite", "maximo", "max", "cap", "travado",
                    "travada", "preso", "presa"))
                return true;
            return MentionsFpsNumber(norm);
        }

        private static bool MentionsFpsNumber(string norm)
        {
            List<string> tokens = Tokens(norm);
            for (int i = 0; i < tokens.Count; i++)
            {
                if (!string.Equals(tokens[i], "fps", StringComparison.OrdinalIgnoreCase)) continue;
                if (i > 0 && IsDigits(tokens[i - 1])) return true;
                if (i + 1 < tokens.Count && IsDigits(tokens[i + 1])) return true;
            }
            return false;
        }

        private static bool IsDigits(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
                if (!char.IsDigit(text[i])) return false;
            return true;
        }

        private static bool LooksLikeFlagsStatusQuestion(string norm)
        {
            if (ContainsAny(norm, "nao aplica", "nao aplicam", "nao aplica", "nao funcion",
                    "nao esta", "sumiram", "sumiu", "ignorad", "bloquead", "erro"))
                return false;
            return ContainsAny(norm, "minhas flags", "flags ativas", "flags salvas",
                "quais flags eu tenho", "que flags eu tenho", "meu conjunto", "flags configuradas",
                "flags atualmente", "flags estao ativas", "quais estao ativas",
                "o que esta ativo", "o que tenho ativado", "listar minhas flags",
                "mostra minhas flags", "mostre minhas flags", "ver minhas flags",
                "meu setup de flags", "quais flags estao salvas", "quais flags tenho",
                "quantas flags eu tenho", "quantas flags tenho", "quantas flags estao");
        }

        private static bool LooksLikeCatalogSearch(string norm)
        {
            if (ContainsAny(norm, "nao aplica", "nao aplicam", "nao aplica", "nao funcionou",
                    "minhas flags", "onde fica", "onde ficam"))
                return false;
            if (ContainsAny(norm, "quais flags", "quais as flags", "quais sao as flags",
                    "quais sao flags", "que flags", "existem flags", "tem flags", "alguma flag",
                    "algumas flags", "procurar flag", "procurar flags", "buscar flag",
                    "buscar flags", "listar flags", "lista de flags", "catalogo de flags",
                    "flags no catalogo", "me mostra flags", "me mostre flags", "flags de ",
                    "flags da ", "flags do ", "flags para ", "flags sobre ", "flags com "))
                return true;
            return ContainsWord(norm, "flag", "flags", "fastflag", "fastflags") &&
                ContainsAny(norm, "procur", "busc", "list", "existe", "quais", "catalogo",
                    "encontr", "tem ");
        }

        private static bool IsDirectFlagAttributeQuestion(string norm)
        {
            return ContainsAny(norm, "qual o valor", "qual valor", "valor padrao", "que valor",
                "valor usar", "qual o tipo", "qual tipo", "que tipo", "tipo dela", "tipo dele",
                "valor dela", "valor dele");
        }

        private static bool LooksLikeFlagFollowUp(string norm)
        {
            if (ContainsAny(norm, "essa flag", "esta flag", "a flag", "dela", "dele", "desse",
                    "dessa", "nele", "nela"))
                return true;
            string t = norm.Trim();
            if (ContainsAny(t, "qual o valor", "qual valor", "qual o tipo", "qual tipo",
                    "que valor", "que tipo", "valor padrao", "valor dela", "tipo dela",
                    "e o tipo", "e o valor", "e a descricao", "e o que faz", "e como usa",
                    "e como usar", "como adiciono", "onde adiciono", "posso usar"))
                return true;
            if (t.Length <= 28 &&
                (t.StartsWith("e o ", StringComparison.Ordinal) ||
                 t.StartsWith("e a ", StringComparison.Ordinal) ||
                 t.StartsWith("e qual", StringComparison.Ordinal) ||
                 t.StartsWith("e como", StringComparison.Ordinal)))
                return true;
            return false;
        }

        private string FollowUpAnswer(string norm, string token)
        {
            bool asksType = ContainsAny(norm, "tipo", "bool", "boolean", "int", "string",
                "numero", "decimal", "double");
            bool asksValue = ContainsAny(norm, "valor", "valores", "quanto", "padrao",
                "coloco", "que numero", "numero usar", "valor usar");
            if (asksType && !asksValue) return FlagTypeAnswer(token);
            if (asksValue) return FlagValueAnswer(token);

            if (ContainsAny(norm, "como uso", "como usar", "como adiciono", "onde adiciono",
                    "como configuro", "como aplico"))
                return ExplainFlag(token);

            if (ContainsAny(norm, "o que faz", "explica", "explicar", "significa",
                    "como funciona", "descricao", "para que serve", "serve para",
                    "essa flag", "esta flag", "o que e"))
                return ExplainFlag(token);

            return null;
        }

        private string FlagTypeAnswer(string token)
        {
            string full = (token ?? string.Empty).Trim();
            if (full.Length == 0) return string.Empty;
            string bare = StripAnyPrefix(full);
            string prefix = PrefixOf(full);
            FlagInfo info = FindCatalog(bare);
            if (info == null) info = FindCatalog(full);
            FlagEntry entry = FindLoaded(full);
            if (entry == null) entry = FindLoaded(bare);
            string type = TypeTextFor(full, info, entry);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Flag: " + full + " · tipo");
            sb.AppendLine();
            if (prefix.Length > 0)
            {
                string family = prefix.StartsWith("DF", StringComparison.OrdinalIgnoreCase)
                    ? "DF (variante dinâmica)" : "F (padrão)";
                sb.AppendLine("Tipo: " + type + " · prefixo " + prefix + " (família " + family + ").");
            }
            else
            {
                sb.AppendLine("Tipo: " + type + " (sem prefixo F/DF no nome; dá para ajustar o tipo no editor de flags).");
            }
            sb.AppendLine("Significa: " + TypeMeaning(type) + ".");
            sb.AppendLine("Catálogo: " + (info != null
                ? "encontrada · RVA 0x" + info.Offset.ToString("X", CultureInfo.InvariantCulture)
                : "não está no offsets.json"));
            sb.AppendLine("Sua lista: " + (entry != null
                ? (entry.Include ? "ativa" : "salva, mas desmarcada") + " · tipo " + entry.TypeLabel +
                  " · valor \"" + entry.Value + "\""
                : "não adicionada"));
            sb.AppendLine();
            sb.Append("Para o valor sugerido, pergunte \"qual valor usar?\". Para adicionar, use a aba FastFlags com o tipo " +
                type + ".");
            return sb.ToString();
        }

        private string FlagValueAnswer(string token)
        {
            string full = (token ?? string.Empty).Trim();
            if (full.Length == 0) return string.Empty;
            string bare = StripAnyPrefix(full);
            FlagInfo info = FindCatalog(bare);
            if (info == null) info = FindCatalog(full);
            FlagEntry entry = FindLoaded(full);
            if (entry == null) entry = FindLoaded(bare);
            string known;
            _known.TryGetValue(bare, out known);
            string hint;
            _valueHints.TryGetValue(bare, out hint);
            string type = TypeTextFor(full, info, entry);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Flag: " + full + " · valor");
            sb.AppendLine();
            sb.AppendLine("Tipo: " + type + " (" + TypeMeaning(type) + ").");
            if (!string.IsNullOrEmpty(hint))
                sb.AppendLine("Valor sugerido: " + hint);
            else if (type == "bool")
                sb.AppendLine("Valor: true ou false. O offsets.json não guarda o padrão oficial; teste uma mudança por vez.");
            else if (type == "int")
                sb.AppendLine("Valor: número inteiro. Comece com um valor conhecido (ex.: 0, 1 ou o do preset) e teste uma mudança por vez.");
            else if (type == "string")
                sb.AppendLine("Valor: texto (digite o conteúdo exatamente como a flag espera).");
            else
                sb.AppendLine("Valor: número decimal (use ponto como separador, ex.: 0.5).");
            if (entry != null)
                sb.AppendLine("Sua lista: " + (entry.Include ? "ativa" : "salva, mas desmarcada") +
                    " com valor \"" + entry.Value + "\" (" + entry.TypeLabel + "). Edite na aba FastFlags.");
            else
                sb.AppendLine("Sua lista: não adicionada. Adicione em FastFlags com o valor escolhido, marque como ativa e use Aplicar no Roblox.");
            if (known != null)
            {
                sb.AppendLine();
                sb.AppendLine("Contexto: " + known);
            }
            sb.AppendLine();
            sb.Append("O offsets.json guarda só nome e RVA, sem valor padrão oficial; teste uma flag por vez e veja se o efeito aparece no jogo.");
            return sb.ToString();
        }

        private static string TypeMeaning(string type)
        {
            if (type == "bool") return "true ou false (booleano)";
            if (type == "int") return "número inteiro";
            if (type == "string") return "texto";
            if (type == "número") return "número decimal";
            return type;
        }

        private string SearchMissAnswer()
        {
            return "Não encontrei flags no catálogo para essa busca.\n\n" +
                "Tente um termo em inglês (ex.: shadow, quality, texture, fps, camera, sound) ou " +
                "envie o nome de uma flag, como DFIntDebugFRMQualityLevelOverride.";
        }

        private string FlagsStatusAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Suas flags agora");
            sb.AppendLine();
            sb.AppendLine(s.EnabledFlags + " ativa(s) de " + s.SavedFlags + " salva(s)" +
                (s.ActivePreset.Length > 0 ? " · preset ativo: " + s.ActivePreset : string.Empty) +
                (s.PresetOnly ? " · modo presets LIGADO" : string.Empty) +
                " · framecap " + (s.FrameCap > 0 ? s.FrameCap.ToString(CultureInfo.InvariantCulture) : "desligado") +
                " · memória: " + s.MemoryText() + ".");
            sb.AppendLine();
            if (_state.Loaded.Count == 0)
            {
                sb.AppendLine("Você ainda não salvou nenhuma flag em flags.json.");
                sb.AppendLine("Para começar: aba FastFlags > adicionar ou importar, marque como ativa e use Aplicar no Roblox.");
                return sb.ToString().TrimEnd();
            }

            int shown = 0;
            for (int i = 0; i < _state.Loaded.Count && shown < 25; i++)
            {
                FlagEntry entry = _state.Loaded[i];
                sb.AppendLine("• " + entry.Name + " = \"" + entry.Value + "\" (" + entry.TypeLabel + ") — " +
                    (entry.Include ? "ativa" : "desligada"));
                shown++;
            }
            if (_state.Loaded.Count > shown)
                sb.AppendLine("… e mais " + (_state.Loaded.Count - shown) + " flag(s); veja a lista completa na aba FastFlags.");
            sb.AppendLine();
            if (s.PresetOnly)
                sb.Append("Modo presets ligado: só as flags presentes em presets salvos são aplicadas; editar e adicionar " +
                    "fica bloqueado em FastFlags.");
            else
                sb.Append("Para mudar algo use a aba FastFlags e depois Aplicar no Roblox. Envie o nome de uma delas para " +
                    "eu explicar o que faz.");
            return sb.ToString();
        }

        public string DiagnosticReport(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Diagnóstico do BRstrap · " + s.CapturedAt);
            sb.AppendLine();

            if (!s.RobloxInstalled)
                sb.AppendLine("• Roblox: não instalado");
            else
                sb.AppendLine("• Roblox: " + (s.RobloxRunning > 0 ? "rodando" : "parado") +
                    " · " + s.InstalledVersion +
                    (s.PreferredMissing ? " · versão preferida " + s.PreferredVersion + " ausente" : string.Empty));

            bool compatible = s.RobloxInstalled && s.OffsetsVersion.Length > 0 &&
                SameVersion(s.InstalledVersion, s.OffsetsVersion);
            sb.AppendLine("• Offsets: " + s.OffsetsText() +
                (compatible ? " · compatível com o build" : string.Empty));
            sb.AppendLine("• Flags: " + s.SavedFlags + " salvas · " + s.EnabledFlags + " ativas" +
                (s.ActivePreset.Length > 0 ? " · preset ativo: " + s.ActivePreset : string.Empty));
            sb.AppendLine("• Modos: framecap " + (s.FrameCap > 0
                    ? s.FrameCap.ToString(CultureInfo.InvariantCulture)
                    : "desligado") +
                (s.XmlCapKnown
                    ? " (XML " + s.XmlFrameCap.ToString(CultureInfo.InvariantCulture) + ")"
                    : " (XML desconhecido)") +
                " · presets " + (s.PresetOnly ? "ligado" : "desligado") +
                " · desempenho " + (s.Optimize ? "ligado" : "desligado"));
            sb.AppendLine("• Ajustes: auto-reapply " + (s.AutoReapply
                    ? "a cada " + s.IntervalSeconds.ToString(CultureInfo.InvariantCulture) + " s"
                    : "desligado") +
                " · aplicar ao abrir " + (s.AutoApplyOnLaunch ? "ligado" : "desligado"));
            sb.AppendLine("• Memória: " + s.MemoryText());
            sb.AppendLine("• Backups: " + s.BackupCount +
                " · sessão com journal: " + (s.JournalPresent ? "sim" : "não") +
                " · última aplicação: " + s.LastApply);
            sb.AppendLine("• Avisos no log desta sessão: " + s.WarnLogs);

            if (s.RecentWarnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Últimos avisos:");
                for (int i = 0; i < s.RecentWarnings.Count && i < 3; i++)
                    sb.AppendLine("• " + Truncate(s.RecentWarnings[i], 160));
            }

            int ok = 0, info = 0, warn = 0, bad = 0;
            List<AssistantCheck> issues = new List<AssistantCheck>();
            for (int i = 0; i < s.Checks.Count; i++)
            {
                AssistantCheck check = s.Checks[i];
                if (check.Tone == AssistantTone.Ok) ok++;
                else if (check.Tone == AssistantTone.Info) info++;
                else
                {
                    issues.Add(check);
                    if (check.Tone == AssistantTone.Bad) bad++;
                    else warn++;
                }
            }

            sb.AppendLine();
            sb.AppendLine("Checagens: " + ok + " ok · " + info + " info · " + warn + " atenção · " +
                bad + " crítico(s).");

            if (issues.Count == 0)
            {
                sb.AppendLine("Nenhum problema crítico nas checagens automáticas.");
            }
            else
            {
                sb.AppendLine(issues.Count + " ponto(s) para olhar:");
                for (int i = 0; i < issues.Count; i++)
                {
                    AssistantCheck check = issues[i];
                    sb.AppendLine("• " + check.Label + ": " + check.Value +
                        (check.Hint.Length > 0 ? " — " + check.Hint : string.Empty));
                }
            }

            List<string> steps = NextSteps(s, issues);
            if (steps.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Próximos passos:");
                for (int i = 0; i < steps.Count; i++)
                    sb.AppendLine((i + 1) + ". " + steps[i]);
            }

            sb.AppendLine();
            sb.Append("Se o problema continuar, veja a página Logs (filtro WARN) e descreva o que aconteceu.");
            return sb.ToString();
        }

        private static List<string> NextSteps(AssistantSnapshot s, List<AssistantCheck> issues)
        {
            List<string> steps = new List<string>();
            Action<string> add = delegate(string text)
            {
                if (string.IsNullOrEmpty(text)) return;
                for (int i = 0; i < steps.Count; i++)
                    if (string.Equals(steps[i], text, StringComparison.Ordinal)) return;
                if (steps.Count < 4) steps.Add(text);
            };

            if (!s.RobloxInstalled)
                add("Instale o Roblox antes de aplicar flags; o BRstrap precisa do cliente instalado.");

            for (int i = 0; i < issues.Count; i++)
            {
                AssistantCheck check = issues[i];
                string label = check.Label ?? string.Empty;
                string value = check.Value ?? string.Empty;
                if (label == "OFFSETS" && (value == "cache ilegível" || value == "desatualizado"))
                add("Use Configuracoes > Corrigir offsets; a proxima aplicacao recria o cache a partir do build instalado.");
                else if (label == "VERSÃO PREFERIDA")
                    add("Escolha uma versão instalada do Roblox em Configurações ou instale a versão preferida.");
                else if (label == "MODOS" && value.IndexOf("presets ON", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         s.PresetOnly && s.Presets == 0)
                    add("Desligue o modo presets em Configurações > Aplicação ou salve um preset na página Presets.");
                else if (label == "FRAMECAP")
                    add("Clique em Aplicar flags em Início para regravar o XML do framecap e reinicie o Roblox.");
                else if (label == "MEMÓRIA")
                    add(s.RobloxRunning > 0
                        ? "Veja Logs (WARN) e reabra o Roblox pelo BRstrap para sincronizar a memória."
                : "Abra o Roblox pelo BRstrap e mantenha o BRstrap aberto para a memoria ser aplicada.");
                else if (label == "FLAGS")
                    add("Marque ao menos uma flag como ativa em FastFlags ou defina um framecap em Início.");
                else if (label == "LOG")
                    add("Abra a página Logs com filtro WARN e veja qual flag ou etapa falhou.");
            }

            if (s.PresetOnly && s.Presets == 0)
                add("Desligue o modo presets em Configurações > Aplicação ou salve um preset na página Presets.");

            if (issues.Count == 0)
            {
                if (s.RobloxRunning == 0 && (s.EnabledFlags > 0 || s.FrameCap > 0))
                    add("Abra o Roblox pelo BRstrap e mantenha o BRstrap aberto para as flags e o framecap valerem.");
                else if (!s.AutoApplyOnLaunch && s.RobloxRunning > 0 && s.EnabledFlags > 0 && s.MemoryTotal == 0)
                    add("Ligue 'aplicar ao abrir o Roblox' em Início ou use Aplicar no Roblox em FastFlags.");
            }

            return steps;
        }

        private string PrefixAnswer()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Prefixos e tipos de FastFlag");
            sb.AppendLine();
            sb.AppendLine("O prefixo indica a família e o tipo do valor:");
            sb.AppendLine("• FFlag / DFFlag → Bool (true ou false)");
            sb.AppendLine("• FInt / DFInt → Int (número inteiro)");
            sb.AppendLine("• FString / DFString → String (texto)");
            sb.AppendLine("• FDouble / DFDouble → número decimal");
            sb.AppendLine();
            sb.AppendLine("A família F é a padrão; a família DF é a variante dinâmica. O offsets.json guarda " +
                "os nomes sem prefixo, e o BRstrap aceita a flag com ou sem prefixo, removendo-o para achar " +
                "o RVA e a memória. O tipo pode ser ajustado no editor de flags se necessário.");
            sb.AppendLine();
            sb.Append("Envie o nome completo de uma flag (ex.: DFIntDebugFRMQualityLevelOverride) para eu " +
                "explicar o que ela faz.");
            return sb.ToString();
        }

        private string AutoReapplyAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Auto-reapply e aplicar ao abrir");
            sb.AppendLine();
            sb.AppendLine("Agora: auto-reapply " + (s.AutoReapply
                    ? "LIGADO a cada " + s.IntervalSeconds.ToString(CultureInfo.InvariantCulture) + " s"
                    : "desligado") +
                " · aplicar ao abrir o Roblox " + (s.AutoApplyOnLaunch ? "LIGADO" : "desligado") +
                " · Roblox " + (s.RobloxRunning > 0 ? "rodando" : "fechado") +
                " · memória: " + s.MemoryText() + ".");
            sb.AppendLine();
            sb.AppendLine("Os dois toggles ficam em Início, no card AUTO-REAPPLY:");
            sb.AppendLine("• Aplicar ao abrir o Roblox: quando o BRstrap detecta o cliente abrindo, faz uma rajada " +
                "de aplicações nos primeiros segundos para alcançar a tabela de flags antes do jogo carregar.");
            sb.AppendLine("• Auto-reapply: enquanto o Roblox está aberto, reaplica suas flags na memória a cada " +
                "N segundos (1, 2, 3, 5, 10, 30 ou 60). Útil quando o cliente reseta valores ou uma flag não gruda.");
            sb.AppendLine("• Eles agem só na memória do Roblox (o arquivo ClientAppSettings é gravado ao aplicar); " +
                "mantenha o BRstrap aberto para continuar valendo. Nada é enviado para fora.");
            sb.AppendLine("- Quando o Roblox fecha, a aplicacao pausa; ao reabrir, o ciclo recomeca.");
            if (s.PresetOnly)
                sb.AppendLine("• Modo presets ligado: só as flags permitidas pelo preset entram na memória.");
            sb.AppendLine();
            if (s.RobloxRunning == 0)
                sb.Append("O Roblox está fechado agora: nada é reaplicado até você abri-lo pelo Início > Abrir Roblox " +
                    "com o BRstrap aberto.");
            else if (!s.AutoReapply && !s.AutoApplyOnLaunch)
                sb.Append("Os dois estão desligados: ligue ao menos um em Início ou clique em Aplicar no Roblox " +
                    "sempre que mudar uma flag.");
            else if (s.MemoryTotal > 0 && s.MemoryApplied < s.MemoryTotal)
                sb.Append("A memória está com " + s.MemoryApplied + "/" + s.MemoryTotal + " flags: veja Logs (WARN) " +
                    "e reabra o Roblox; auto-reapply não corrige flag ausente no build.");
            else
                sb.Append("Está tudo configurado para as flags voltarem sozinhas enquanto o BRstrap ficar aberto. " +
                    "Se o Roblox reiniciar, o ciclo recomeça na próxima abertura.");
            return sb.ToString();
        }

        private string FrameCapAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Framecap no BRstrap");
            sb.AppendLine();
            sb.AppendLine("Agora: " +
                (s.FrameCap > 0 ? "framecap " + s.FrameCap.ToString(CultureInfo.InvariantCulture) : "framecap desligado (0)") +
                (s.XmlCapKnown
                    ? " · XML atual " + s.XmlFrameCap.ToString(CultureInfo.InvariantCulture)
                    : " · XML atual desconhecido") +
                " · Roblox " + (s.RobloxRunning > 0 ? "rodando" : "fechado") +
                (s.PresetOnly ? " · modo presets ligado" : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine("Como funciona:");
            sb.AppendLine("• Defina em Início > Framerate cap e clique em Definir (mínimo 15; Max = 999999).");
            sb.AppendLine("• O motor do Roblox limita TaskSchedulerTargetFps a 240. Acima de 240 o BRstrap grava " +
                "FramerateCap no GlobalBasicSettings_13.xml e usa o overlay DFIntTaskSchedulerTargetFps=0, " +
                "FFlagApplicationFrameRatePolicy=true e FFlagApplicationFrameRateClampToDisplay=false.");
            sb.AppendLine("• O Roblox lê esse XML só ao iniciar: se estiver aberto, reinicie para valer.");
            sb.AppendLine("• Ao sair, o Roblox pode regravar o cap antigo; o BRstrap corrige o arquivo assim que " +
                "o cliente fecha, enquanto o app estiver aberto.");
            sb.AppendLine("• 0 desliga e restaura o FramerateCap original; ao fechar o BRstrap também restaura.");
            if (s.Optimize)
                sb.AppendLine("• O Modo Desempenho também está ligado e reduz qualidade, texturas e malhas ao mínimo, sem grama.");
            if (s.PresetOnly)
                sb.AppendLine("• Atenção: o modo presets bloqueia o framecap. Desligue em Configurações > Aplicação " +
                    "ou carregue um preset com TaskSchedulerTargetFps.");
            if (s.FrameCap > 0 && s.XmlCapKnown && s.XmlFrameCap != s.FrameCap)
            {
                sb.AppendLine("• O XML está com " + s.XmlFrameCap.ToString(CultureInfo.InvariantCulture) +
                    " e o valor salvo é " + s.FrameCap.ToString(CultureInfo.InvariantCulture) +
                    ": use Aplicar flags em Início para regravar o XML e reinicie o Roblox.");
            }
            sb.AppendLine();
            if (s.FrameCap <= 0)
                sb.Append("Para ativar: defina um valor em Início (ex.: 240, 360 ou Max) e reinicie o Roblox se ele estiver aberto.");
            else if (s.RobloxRunning > 0)
                sb.Append("O valor já está salvo; reinicie o Roblox para o cliente ler o novo cap.");
            else
                sb.Append("O valor está salvo. Abra o Roblox pelo BRstrap para o cap valer nesta sessão.");
            return sb.ToString();
        }

        private string OptimizeAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Modo Desempenho");
            sb.AppendLine();
            sb.AppendLine("O Modo Desempenho está indisponível por enquanto: o toggle e a descrição foram " +
                "removidos de Configurações e o valor salvo é ignorado.");
            sb.AppendLine("As flags manuais continuam funcionando na aba FastFlags, e o framecap continua em Início.");
            sb.AppendLine("Upscale (FSR/DLSS/NIS/resolução interna) não tem flag na allowlist oficial do Roblox " +
                "Player; o BRstrap nao aplica flags bloqueadas para simular isso. Para FPS, ajuste flags " +
                "allowlistadas manualmente na aba FastFlags e teste uma por vez.");
            return sb.ToString();
        }

        private string TexturesAnswer()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Aba Texturas");
            sb.AppendLine();
            sb.AppendLine("A aba Texturas foi removida do BRstrap. Qualidade de textura, sem grama e céu cinza " +
                "não têm mais controles separados.");
            sb.AppendLine("O Modo Desempenho está indisponível por enquanto. Para ajustar uma flag isolada, use a " +
                "aba FastFlags. Chão 100% sem textura continua indisponível: as flags de terreno/textura " +
                "sairam da allowlist oficial e o BRstrap nao forca flags fora do catalogo.");
            sb.AppendLine("Também não existe flag allowlistada para mudar a cor do terreno: para deixar o chão " +
                "mais verde, use Terrain.MaterialColors, MaterialVariant ou ColorCorrection no seu jogo " +
                "(Studio), ou aumente a saturação no driver de vídeo (afeta a tela toda).");
            return sb.ToString();
        }

        private string ApplyIssueAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Por que as flags podem não estar aplicando");
            sb.AppendLine();
            sb.AppendLine("Estado agora: " + s.EnabledFlags + " ativas de " + s.SavedFlags + " salvas · " +
                "framecap " + (s.FrameCap > 0 ? s.FrameCap.ToString(CultureInfo.InvariantCulture) : "desligado") +
                " · Roblox " + (s.RobloxRunning > 0 ? "rodando" : "fechado") +
                " · memória: " + s.MemoryText() + ".");
            sb.AppendLine();

            if (!s.RobloxInstalled)
            {
                sb.AppendLine("• O Roblox não está instalado neste PC. Instale o Roblox para o BRstrap localizar o cliente.");
                return sb.ToString();
            }

            if (s.PresetOnly)
            {
                if (s.Presets == 0)
                    sb.AppendLine("• Modo presets ligado e nenhum preset salvo: nada é aplicado. Desligue em " +
                        "Configurações > Aplicação ou salve um preset.");
                else
                    sb.AppendLine("• Modo presets ligado: só entram flags presentes em algum preset salvo; flags fora " +
                        "de preset são ignoradas. Carregue um preset na página Presets ou desligue o modo.");
            }

            if (!s.OffsetsCacheExists)
                sb.AppendLine("- Sem cache de offsets: a primeira aplicacao cria o offsets.json; se o Roblox ja esta aberto, reabra o cliente com o BRstrap aberto.");
            else if (s.OffsetsVersion.Length == 0)
                sb.AppendLine("- offsets.json ilegivel: use Configuracoes > Corrigir offsets; a proxima aplicacao recria o cache.");
            else if (!SameVersion(s.InstalledVersion, s.OffsetsVersion))
                sb.AppendLine("- Cache de offsets de outro build (" + s.OffsetsVersion + " x " + s.InstalledVersion +
                    "): use Configuracoes > Corrigir offsets; a proxima aplicacao recria.");

            if (s.PreferredMissing)
                sb.AppendLine("• A versão preferida " + s.PreferredVersion +
                    " não está instalada; escolha uma instalada em Configurações.");

            if (s.EnabledFlags == 0 && s.FrameCap == 0 && !s.Optimize)
                sb.AppendLine("• Nenhuma flag ativa e sem framecap/Modo Desempenho: marque ao menos uma flag como ativa " +
                    "em FastFlags ou defina um framecap em Início.");

            if (s.RobloxRunning > 0)
            {
                if (s.MemoryTotal > 0 && s.MemoryApplied < s.MemoryTotal)
                    sb.AppendLine("• A memória aplicou " + s.MemoryApplied + "/" + s.MemoryTotal +
                        " flags. Veja os WARN em Logs; algumas flags podem não existir nesse build ou o valor pode " +
                        "não ter sido aceito. Feche e reabra o Roblox com o BRstrap aberto.");
                else if (s.MemoryTotal == 0)
                    sb.AppendLine("- O Roblox esta aberto e a aplicacao em memoria ainda nao registrou este ciclo: " +
                        "aguarde instantes; se não mudar, feche e reabra o Roblox pelo BRstrap.");
                else
                    sb.AppendLine("- Aplicacao em memoria em andamento: " + s.MemoryApplied + "/" + s.MemoryTotal + ".");
            }
            else
            {
                sb.AppendLine("- O Roblox esta fechado: os arquivos ja ficam gravados, mas a aplicacao em memoria so entra " +
                    "quando o cliente abrir. Use Início > Abrir Roblox e mantenha o BRstrap aberto.");
            }

            bool healthy = s.RobloxInstalled && !s.PresetOnly && !s.PreferredMissing &&
                s.OffsetsCacheExists && s.OffsetsVersion.Length > 0 &&
                SameVersion(s.InstalledVersion, s.OffsetsVersion) &&
                s.RobloxRunning > 0 && s.MemoryTotal > 0 && s.MemoryApplied >= s.MemoryTotal &&
                s.MemoryApplied > 0 && s.WarnLogs == 0 &&
                !(s.FrameCap > 0 && s.XmlCapKnown && s.XmlFrameCap != s.FrameCap);

            sb.AppendLine();
            if (healthy)
            {
                sb.AppendLine("Pelo estado atual a aplicacao parece saudavel: " + s.MemoryApplied + "/" + s.MemoryTotal +
                    " na memória, offsets compatíveis e sem WARN na sessão.");
                sb.AppendLine("Se uma flag não fizer efeito no jogo:");
                sb.AppendLine("1. Confirme que ela está marcada como ativa em FastFlags (não só salva).");
                sb.AppendLine("2. Teste uma flag por vez; algumas só mudam o visual após reiniciar o Roblox.");
                sb.AppendLine("3. Pergunte \"diagnóstico completo\" ou veja Logs (WARN) para detalhes.");
            }
            else
            {
                sb.AppendLine("Checklist rápido:");
                sb.AppendLine("1. Confira se a flag está marcada como ativa (não só salva) em FastFlags.");
                sb.AppendLine("2. Reinicie o Roblox com o BRstrap aberto; os arquivos valem na próxima inicialização.");
                sb.AppendLine("3. Veja a página Logs e procure WARN; pergunte \"diagnóstico completo\" para o estado detalhado.");
                sb.AppendLine("4. Se uma flag específica quebrou algo, desmarque-a e teste de novo.");
            }
            return sb.ToString();
        }

        private string VersionAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Versão do Roblox e offsets");
            sb.AppendLine();
            sb.AppendLine("• Build instalado/ativo: " + (s.RobloxInstalled ? s.InstalledVersion : "nenhum"));
            sb.AppendLine("• Cache de offsets: " + s.OffsetsText());
            if (s.PreferredMissing)
                sb.AppendLine("• Versão preferida: " + s.PreferredVersion + " (não está mais instalada; usando a mais recente)");
            if (s.RobloxInstalled && s.OffsetsVersion.Length > 0)
                sb.AppendLine("• Compatibilidade: " +
                    (SameVersion(s.InstalledVersion, s.OffsetsVersion)
                        ? "offsets compatíveis com o build instalado"
                        : "offsets de outro build (desatualizados)"));
            sb.AppendLine();
            sb.AppendLine("O offsets.json guarda RVAs de um build específico. O cliente resolve FastFlag por nome, " +
                "então o número é informativo, mas um cache ilegível ou de outro build pode atrapalhar.");
            sb.AppendLine("- Para refazer o cache: Configuracoes > Corrigir offsets (apaga o arquivo; a proxima aplicacao " +
                "recria a partir do build instalado).");
            sb.AppendLine("• Para trocar de versão: Configurações > ESCOLHER VERSÃO DO ROBLOX. Feche o Roblox antes de " +
                "instalar ou trocar; a versão escolhida fica salva como preferida.");
            if (s.PreferredMissing)
                sb.Append("Sua versão preferida sumiu: escolha uma das instaladas na lista ou desinstale/instale a " +
                    "versão desejada e selecione de novo.");
            else if (!s.RobloxInstalled)
                sb.Append("O Roblox ainda não foi encontrado neste PC; instale-o para o BRstrap localizar o build.");
            return sb.ToString();
        }

        private string LaunchAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Roblox não abre");
            sb.AppendLine();
            if (!s.RobloxInstalled)
            {
                sb.Append("O BRstrap não encontrou nenhuma instalação do Roblox neste PC. Instale o Roblox primeiro; " +
                    "depois use Início > Abrir Roblox.");
                return sb.ToString();
            }
            sb.AppendLine("Agora: Roblox " + (s.RobloxRunning > 0 ? "rodando" : "parado") +
                " · build " + s.InstalledVersion +
                (s.PreferredMissing ? " · versão preferida " + s.PreferredVersion + " ausente" : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine("Passos:");
            if (s.PreferredMissing)
                sb.AppendLine("1. Sua versão preferida não está instalada. Abra Configurações e escolha uma versão instalada " +
                    "ou instale a desejada.");
            if (s.RobloxRunning == 0)
                sb.AppendLine("2. Use Início > Abrir Roblox. Se a abertura falhar, o motivo entra em Logs como " +
                    "WARN \"falha ao abrir o Roblox\".");
            else
                sb.AppendLine("2. Já existe um Roblox rodando; feche-o antes de tentar abrir de novo.");
            sb.AppendLine("3. Teste limpo: feche o BRstrap normalmente (ele limpa as flags e restaura cap/qualidade) e " +
                "abra o Roblox sozinho. Se abrir, alguma flag ou o cap está causando o fechamento.");
            sb.AppendLine("4. Se o problema começou depois de uma flag nova, desmarque as últimas flags adicionadas e " +
                "reabra o Roblox pelo BRstrap.");
            return sb.ToString();
        }

        private string OpenRobloxAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Abrir o Roblox pelo BRstrap");
            sb.AppendLine();
            if (!s.RobloxInstalled)
            {
                sb.Append("O BRstrap não encontrou nenhuma instalação do Roblox neste PC. Instale o Roblox primeiro; " +
                    "depois use Início > Abrir Roblox.");
                return sb.ToString();
            }
            sb.AppendLine("Agora: Roblox " + (s.RobloxRunning > 0 ? "rodando" : "parado") +
                " · build " + s.InstalledVersion +
                " · " + s.EnabledFlags + " flag(s) ativa(s) de " + s.SavedFlags + " salva(s)" +
                (s.FrameCap > 0 ? " · framecap " + s.FrameCap.ToString(CultureInfo.InvariantCulture) : string.Empty) +
                (s.PreferredMissing ? " · versão preferida " + s.PreferredVersion + " ausente" : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine("Passos:");
            sb.AppendLine("1. Em Início, clique em Abrir Roblox: ele inicia a instalação selecionada (ou a mais recente).");
            sb.AppendLine("2. Antes de abrir, deixe as flags marcadas como ativas em FastFlags e clique em Aplicar no Roblox " +
                "(ou use Aplicar flags em Início) para gravar os arquivos ClientAppSettings.");
            sb.AppendLine("3. Mantenha o BRstrap aberto: com o Roblox rodando, ele sincroniza a memória e reaplica " +
                "conforme o auto-reapply.");
            sb.AppendLine("4. Para as flags e o framecap entrarem sozinhos na próxima abertura, ligue 'aplicar ao abrir o " +
                "Roblox' ou auto-reapply em Início.");
            sb.AppendLine();
            if (s.RobloxRunning > 0)
                sb.Append("O Roblox já está aberto: para pegar valores novos de arquivo/framecap, feche-o e abra de novo " +
                    "pelo BRstrap. Para reaplicar só na memória agora, use Aplicar no Roblox em FastFlags.");
            else if (s.EnabledFlags == 0 && s.FrameCap == 0)
                sb.Append("Você ainda não tem flags ativas nem framecap definido: adicione flags em FastFlags ou defina " +
                    "um framecap em Início antes de abrir.");
            else if (s.PresetOnly && s.Presets == 0)
                sb.Append("Atenção: o modo presets está ligado e não há preset salvo; nada será aplicado. Desligue o " +
                    "modo em Configurações ou salve um preset.");
            else
                sb.Append("Agora é só clicar em Início > Abrir Roblox. O jogo abre normalmente; o BRstrap continua " +
                    "aplicando as flags enquanto estiver aberto.");
            return sb.ToString();
        }

        private string UninstallAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Desinstalar o BRstrap");
            sb.AppendLine();
            sb.AppendLine("• Feche o BRstrap normalmente antes: ao sair, ele remove as flags dos ClientAppSettings e " +
                "restaura o FramerateCap e a qualidade gráfica do Roblox.");
            sb.AppendLine("• Pelo instalador: abra BRstrap-Setup-3.0.exe e clique em Desinstalar. Ele remove o " +
                "aplicativo e os atalhos (Menu Iniciar e Área de Trabalho) e depois pergunta se você quer apagar " +
                "configurações, backups e logs.");
            sb.AppendLine("• Manual: apague a pasta %LOCALAPPDATA%\\Programs\\BRStrap e os atalhos BRstrap.lnk do Menu " +
                "Iniciar/Área de Trabalho. Se quiser apagar também os dados (flags, presets, backups e logs), " +
                "apague %LOCALAPPDATA%\\BRStrap.");
            sb.AppendLine("• O Roblox não é alterado: depois de fechar o BRstrap, o cliente volta a usar os arquivos " +
                "originais restaurados.");
            sb.AppendLine();
            if (s.JournalPresent)
                sb.Append("Há uma sessão com journal ativo agora; feche o BRstrap pela janela (ou encerre pelo botão " +
                    "de fechar) antes de apagar as pastas, para a limpeza das flags acontecer.");
            else
                sb.Append("Nenhuma sessão ativa com journal neste momento; pode desinstalar com segurança por qualquer " +
                    "um dos caminhos acima.");
            return sb.ToString();
        }

        private string PresetAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Modo presets");
            sb.AppendLine();
            sb.AppendLine("Agora: modo presets " + (s.PresetOnly ? "LIGADO" : "desligado") +
                " · presets salvos: " + s.Presets +
                (s.ActivePreset.Length > 0 ? " · preset ativo: " + s.ActivePreset : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine("Com o modo presets ligado (Configurações > APLICAÇÃO > Modo preset):");
            sb.AppendLine("• só flags que existem em algum preset salvo são aplicadas na memória e no ClientAppSettings;");
            sb.AppendLine("• flags marcadas fora de preset são ignoradas e aparecem no log;");
            sb.AppendLine("• a página FastFlags fica somente leitura: editar valores, adicionar e importar ficam bloqueados;");
            sb.AppendLine("• o framerate cap também fica bloqueado.");
            sb.AppendLine();
            if (s.PresetOnly && s.Presets == 0)
                sb.Append("Você está com o modo ligado e nenhum preset salvo: nada será aplicado. Desligue o toggle em " +
                    "Configurações ou salve um preset na página Presets.");
            else if (s.PresetOnly)
                sb.Append("Para carregar flags: abra Presets, escolha um preset e use Carregar. Para voltar ao modo livre, " +
                    "desligue o toggle em Configurações > Aplicação.");
            else
                sb.Append("Para usar o modo, salve um preset na página Presets e ligue o toggle em Configurações > Aplicação.");
            return sb.ToString();
        }

        private string BackupAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Backups e restauração");
            sb.AppendLine();
            sb.AppendLine("Agora: " + (s.BackupCount == 0 ? "nenhum backup salvo" : s.BackupCount + " backup(s) salvo(s)") + ".");
            sb.AppendLine();
            sb.AppendLine("• Antes de cada gravação, o BRstrap copia os ClientAppSettings atuais com um manifesto na pasta " +
                "backups (em %LOCALAPPDATA%\\BRStrap\\backups).");
            sb.AppendLine("• Para voltar: Configurações > BACKUP > Restaurar último backup. Ele sobrescreve o " +
                "ClientAppSettings atual; confirme na janela.");
            sb.AppendLine("• Restaurar é uma recuperação: funciona mesmo com o modo presets ligado.");
            sb.AppendLine("• O backup guarda os arquivos, não o conjunto de flags salvo em flags.json.");
            return sb.ToString();
        }

        private string DiscordAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Atividade no Discord");
            sb.AppendLine();
            sb.AppendLine("O BRstrap pode mostrar atividade no Discord enquanto o app esta aberto: status do Roblox, contagem de flags e tempo de sessao. O Discord ve so a contagem de flags; os nomes completos ficam locais.");
            sb.AppendLine();
            sb.AppendLine("• Ligue/desligue em Configurações > DISCORD > Atividade no Discord.");
            sb.AppendLine("• O Discord precisa estar aberto e com a atividade de jogo permitida; pode levar alguns " +
                "segundos para aparecer.");
            sb.AppendLine("• Os ícones dos servidores alternam a cada 10 segundos.");
            return sb.ToString();
        }

        private string LogsAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Logs e erros");
            sb.AppendLine();
            sb.AppendLine("A página Logs mostra os eventos desta sessão e os arquivos diários em " +
                "%LOCALAPPDATA%\\BRStrap\\logs.");
            sb.AppendLine();
            sb.AppendLine("• Use a busca e o filtro de nível (INFO, WARN, OK) para achar o trecho do problema.");
            sb.AppendLine("• O toggle de fundo branco só muda a leitura; Limpar apaga os logs da sessão e os arquivos.");
            sb.AppendLine("• Nesta sessão: " + s.WarnLogs + " aviso(s) WARN.");
            if (s.RecentWarnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Últimos avisos:");
                for (int i = 0; i < s.RecentWarnings.Count && i < 3; i++)
                    sb.AppendLine("• " + Truncate(s.RecentWarnings[i], 160));
            }
            return sb.ToString();
        }

        private string UpdateAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Atualizações do BRstrap");
            sb.AppendLine();
            sb.AppendLine("• A página Atualizar consulta a última release em github.com/S7hu/BRstrap e compara com a " +
                "versão instalada (v" + AppVersionText() + ").");
            sb.AppendLine("• Baixar e instalar fecha o BRstrap, instala a nova versão e reabre o app; suas configurações, " +
                "backups e logs são mantidos.");
            sb.AppendLine("• O toggle 'verificar ao abrir' (desligado por padrão) e o botão Verificar agora " +
                "ficam na página Atualizar.");
            return sb.ToString();
        }

        private string MonitorAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Seguranca e integridade");
            sb.AppendLine();
            sb.AppendLine("O BRstrap nao altera o executavel do Roblox e nao contorna protecoes, integridade ou restricoes do cliente.");
            sb.AppendLine();
            sb.AppendLine("O BRstrap registra apenas diagnosticos locais do proprio app (logs e status). Nada e enviado para fora.");
            return sb.ToString();
        }
        private string CleanupAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Limpeza ao fechar o BRstrap");
            sb.AppendLine();
            sb.AppendLine("• Enquanto o BRstrap está aberto, as flags ficam gravadas nos alvos e na memória do Roblox.");
            sb.AppendLine("• Ao fechar normalmente (ou no desligamento do Windows), o BRstrap remove todas as flags dos " +
                "ClientAppSettings e restaura FramerateCap e qualidade gráfica originais. Assim o Roblox inicia limpo " +
                "sem o BRstrap.");
            sb.AppendLine("• Sessão agora: " + (s.JournalPresent ? "com journal ativo" : "sem journal ativo") + ".");
            sb.AppendLine("• Se o processo for morto à força (Gerenciador de Tarefas), as flags podem ficar até o próximo " +
                "abrir/fechar do BRstrap, que limpa de novo.");
            sb.AppendLine("• O conjunto salvo em flags.json não é apagado; ele volta na próxima abertura.");
            return sb.ToString();
        }

        private string CustomizationAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Customização");
            sb.AppendLine();
            sb.AppendLine("Na página Customização você ajusta:");
            sb.AppendLine("• cor dos botões (paleta HSV e hexadecimal) e cor secundária;");
            sb.AppendLine("• efeito vidro (janela translúcida com blur do Windows; se o sistema não suportar, as " +
                "superfícies ficam translúcidas sem quebrar);");
            sb.AppendLine("• fundo do strap: imagem PNG/JPG/BMP ou GIF animado, com controle de escurecimento;");
            sb.AppendLine("• formato da janela: Horizontal (navegação no topo) ou Vertical (navegação lateral).");
            sb.AppendLine();
            sb.Append("Tudo fica salvo em settings.json e volta na próxima abertura.");
            return sb.ToString();
        }

        private string PathsAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Onde ficam os dados e os arquivos");
            sb.AppendLine();
            sb.AppendLine("%LOCALAPPDATA%\\BRStrap\\");
            sb.AppendLine("• flags.json — conjunto salvo");
            sb.AppendLine("• applied.json — journal da sessão ativa");
            sb.AppendLine("• settings.json — preferências do app");
            sb.AppendLine("• global-settings.json — backup de FramerateCap e qualidade originais");
            sb.AppendLine("• presets\\ — presets nomeados");
            sb.AppendLine("• backups\\ — cópias antes de cada gravação, com manifesto");
            sb.AppendLine("• logs\\ — log diário de eventos");
            sb.AppendLine();
            sb.AppendLine("Alvos gravados (Configurações > ONDE GRAVA mostra cada um e se existe):");
            sb.AppendLine("• %LOCALAPPDATA%\\Roblox\\ClientSettings\\ClientAppSettings.json/.txt");
            sb.AppendLine("• %LOCALAPPDATA%\\Roblox\\Versions\\version-*\\ClientSettings\\ClientAppSettings.json/.txt");
            sb.AppendLine("• %LOCALAPPDATA%\\Bloxstrap\\ClientSettings\\ClientAppSettings.json/.txt, se existir");
            return sb.ToString();
        }

        private string FastFlagsAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("O que são FastFlags");
            sb.AppendLine();
            sb.AppendLine("FastFlags são chaves de configuração do cliente Roblox (Bool, Int ou String). O BRstrap " +
                "trabalha com o catálogo offsets.json (" + _state.Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) +
                " nomes com RVA) e com as flags que você salva em flags.json.");
            sb.AppendLine();
            sb.AppendLine("• Ao aplicar, o BRstrap grava ClientAppSettings.json/.txt nos alvos e aplica na tabela de flags " +
                "do Roblox em execução quando o cliente está aberto.");
            sb.AppendLine("• Os arquivos valem na próxima inicialização do Roblox; a memória tenta valer na sessão atual.");
            sb.AppendLine("• Ao fechar o BRstrap, as flags são limpas dos alvos e o cap/qualidade originais são restaurados.");
            sb.AppendLine();
            sb.Append("Para entender uma flag específica, envie o nome dela (ex.: DFIntDebugFRMQualityLevelOverride). " +
                "Muitas flags são experimentais: teste uma por vez e anote o que mudou.");
            return sb.ToString();
        }

        private string GeneralAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Como o BRstrap pode ajudar");
            sb.AppendLine();
            sb.AppendLine("Estado: " + (s.RobloxInstalled
                    ? "Roblox " + (s.RobloxRunning > 0 ? "rodando" : "parado") + " · build " + s.InstalledVersion
                    : "Roblox não instalado") +
                " · " + s.SavedFlags + " flags salvas (" + s.EnabledFlags + " ativas) · offsets " + s.OffsetsText() + ".");
            sb.AppendLine();
            sb.AppendLine("• FastFlags: adicionar/editar/importar flags, aplicar no Roblox, salvar o conjunto.");
            sb.AppendLine("• Presets: conjuntos nomeados; com o modo presets, só o que está em preset é aplicado.");
            sb.AppendLine("• Início: status, atalhos, auto-reapply, framerate cap, console de logs.");
            sb.AppendLine("• Configurações: versão do Roblox/offsets, modo presets, Discord, onde grava, backups, catálogo.");
            sb.AppendLine("• Logs: eventos da sessão e arquivos diários; WARN indica problemas.");
            sb.AppendLine("• Suporte: Discord e servidores da comunidade; Atualizar: releases no GitHub.");
            sb.AppendLine();
            sb.Append("Pergunte o nome de uma flag, ou descreva um problema (ex.: \"nao aplica\", \"framecap nao mudou\").");
            return sb.ToString();
        }

        // ---------- flag knowledge ----------

        private string ExplainFlag(string token)
        {
            string full = (token ?? string.Empty).Trim();
            if (full.Length == 0) return string.Empty;

            string bare = StripAnyPrefix(full);
            string prefix = PrefixOf(full);
            FlagInfo info = FindCatalog(bare);
            if (info == null) info = FindCatalog(full);
            FlagEntry entry = FindLoaded(full);
            if (entry == null) entry = FindLoaded(bare);
            string known;
            _known.TryGetValue(bare, out known);

            if (info == null && known == null && entry == null && prefix.Length == 0)
                return string.Empty;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Flag: " + full);

            if (prefix.Length > 0)
            {
                string family = prefix.StartsWith("DF", StringComparison.OrdinalIgnoreCase)
                    ? "DF (variante dinâmica)"
                    : "F (padrão)";
                sb.AppendLine("Prefixo: " + prefix + " · família " + family +
                    " · tipo esperado: " + TypeTextFor(full, info, entry) + ".");
            }
            else
            {
                sb.AppendLine("Tipo: " + TypeTextFor(full, info, entry) +
                    " (sem prefixo F/DF no nome; o tipo pode ser ajustado no campo Tipo).");
            }

            if (info != null)
                sb.AppendLine("Catálogo: encontrada · RVA 0x" +
                    info.Offset.ToString("X", CultureInfo.InvariantCulture) + ".");
            else
                sb.AppendLine("Catálogo: não está no offsets.json (pode ser flag personalizada ou fora deste catálogo).");

            if (entry != null)
                sb.AppendLine("Sua lista: " + (entry.Include ? "ativa" : "salva, mas desmarcada") +
                    " · valor \"" + entry.Value + "\" · tipo " + entry.TypeLabel + ".");
            else
                sb.AppendLine("Sua lista: não adicionada.");

            sb.AppendLine();
            if (known != null)
            {
                sb.AppendLine("O que faz: " + known);
                sb.AppendLine();
                sb.AppendLine("(descrição da base local do BRstrap; o offsets.json guarda só nome e RVA.)");
            }
            else
            {
                string aspect = GuessAspect(bare);
                if (aspect.Length > 0)
                    sb.AppendLine("O que faz: o offsets.json guarda só nome e RVA, sem descrição oficial. " +
                        "Pelo nome, a flag parece mexer com " + aspect + ".");
                else
                    sb.AppendLine("O que faz: o offsets.json guarda só nome e RVA, sem descrição oficial, e o nome " +
                        "não deixa claro o efeito.");
                if (entry != null)
                    sb.AppendLine("Ela já está na sua lista: teste desmarcando/marcando, uma flag por vez, para ver o efeito no cliente.");
                else
                    sb.AppendLine("Para usar, adicione com o nome completo em FastFlags (valor inicial para " +
                        TypeTextFor(full, info, entry) + ": " + DefaultForType(TypeTextFor(full, info, entry)) + ").");
            }

            if (info == null && known == null && entry == null)
            {
                List<SimilarMatch> similar = FindSimilarFlags(bare, 4);
                if (similar.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("Talvez seja:");
                    for (int i = 0; i < similar.Count; i++)
                        sb.AppendLine("• " + similar[i].Name);
                    sb.Append("Envie o nome corrigido para ver o cartão completo.");
                }
            }
            return sb.ToString().TrimEnd();
        }

        private FlagInfo FindCatalog(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            FlagInfo exact = _state.Catalog.Find(name);
            if (exact != null) return exact;
            for (int i = 0; i < _state.Catalog.Flags.Count; i++)
            {
                FlagInfo info = _state.Catalog.Flags[i];
                if (string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase)) return info;
            }
            return null;
        }

        private FlagEntry FindLoaded(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < _state.Loaded.Count; i++)
            {
                FlagEntry entry = _state.Loaded[i];
                if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)) return entry;
            }
            return null;
        }

        private static string TypeTextFor(string full, FlagInfo info, FlagEntry entry)
        {
            string prefix = PrefixOf(full);
            if (prefix == "DFFlag" || prefix == "FFlag") return "bool";
            if (prefix == "DFInt" || prefix == "FInt") return "int";
            if (prefix == "DFString" || prefix == "FString") return "string";
            if (prefix == "DFDouble" || prefix == "FDouble") return "número";
            if (entry != null) return entry.TypeLabel.ToLowerInvariant();
            if (info != null) return info.TypeLabel.ToLowerInvariant();
            return Catalog.TypeName(Catalog.GuessType(full)).ToLowerInvariant();
        }

        private static string DefaultForType(string type)
        {
            if (type == "bool") return "true ou false";
            if (type == "int") return "0 ou outro inteiro";
            if (type == "string") return "texto";
            return "0";
        }

        private static string GuessAspect(string bare)
        {
            string lower = (bare ?? string.Empty).ToLowerInvariant();
            List<string> parts = new List<string>();
            AddAspect(parts, lower, "taxa de quadros / FPS", "fps", "framerate", "targetfps", "refresh", "frame");
            AddAspect(parts, lower, "qualidade gráfica", "quality");
            AddAspect(parts, lower, "renderização", "render");
            AddAspect(parts, lower, "texturas", "texture");
            AddAspect(parts, lower, "sombras", "shadow");
            AddAspect(parts, lower, "pós-processamento", "postfx", "postprocess");
            AddAspect(parts, lower, "antialiasing", "msaa", "antialias");
            AddAspect(parts, lower, "resolução", "pixel", "resolution", "kilo");
            AddAspect(parts, lower, "memória/cache", "memory", "cache", "allocat");
            AddAspect(parts, lower, "rede/replicação", "network", "replicat", "packet", "latency");
            AddAspect(parts, lower, "áudio/voz", "audio", "sound", "voice", "microphone");
            AddAspect(parts, lower, "chat", "chat");
            AddAspect(parts, lower, "câmera", "camera");
            AddAspect(parts, lower, "física", "physics", "collision");
            AddAspect(parts, lower, "animação", "animat");
            AddAspect(parts, lower, "telemetria/logs", "telemetry", "trace", "analytics");
            AddAspect(parts, lower, "entrada/controles", "input", "controller", "gamepad", "keyboard", "mouse");
            AddAspect(parts, lower, "carregamento de conteúdo", "asset", "preload", "content");
            AddAspect(parts, lower, "iluminação", "light");
            AddAspect(parts, lower, "terreno/grama", "terrain", "grass");
            AddAspect(parts, lower, "céu/nuvens", "sky", "cloud");
            AddAspect(parts, lower, "interface", "gui", "hud");
            AddAspect(parts, lower, "personagem/avatar", "character", "avatar", "humanoid");
            AddAspect(parts, lower, "scripts", "lua", "script");
            AddAspect(parts, lower, "requisições web", "http", "webrequest");

            if (parts.Count == 0) return string.Empty;
            if (parts.Count == 1) return parts[0];
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < parts.Count && i < 4; i++)
            {
                if (i > 0)
                {
                    if (i == parts.Count - 1 && parts.Count <= 4) sb.Append(" e ");
                    else sb.Append(", ");
                }
                sb.Append(parts[i]);
            }
            return sb.ToString();
        }

        private static void AddAspect(List<string> parts, string lower, string label, params string[] keys)
        {
            for (int i = 0; i < parts.Count; i++)
                if (string.Equals(parts[i], label, StringComparison.Ordinal)) return;
            for (int i = 0; i < keys.Length; i++)
            {
                if (lower.IndexOf(keys[i], StringComparison.Ordinal) >= 0)
                {
                    parts.Add(label);
                    return;
                }
            }
        }

        private List<string> ExtractFlags(string question)
        {
            List<string> tokens = Tokens(question);
            List<string> result = new List<string>();
            for (int i = 0; i < tokens.Count && result.Count < 3; i++)
            {
                string token = tokens[i];
                if (!IsFlagLike(token)) continue;

                bool duplicate = false;
                for (int j = 0; j < result.Count; j++)
                    if (string.Equals(result[j], token, StringComparison.OrdinalIgnoreCase)) duplicate = true;
                if (!duplicate) result.Add(token);
            }
            return result;
        }

        private bool IsFlagLike(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length < 5) return false;
            string prefix = PrefixOf(token);
            if (prefix.Length > 0 && token.Length > prefix.Length + 2) return true;
            if (token.Length < 6) return false;

            string bare = StripAnyPrefix(token);
            if (_known.ContainsKey(bare)) return true;
            if (FindCatalog(bare) != null) return true;
            if (FindCatalog(token) != null) return true;
            if (FindLoaded(token) != null || FindLoaded(bare) != null) return true;
            return false;
        }

        private string SuggestSimilarFlagAnswer(string question, string norm)
        {
            List<string> tokens = Tokens(question);
            for (int i = 0; i < tokens.Count; i++)
            {
                string token = tokens[i];
                if (!LooksLikeFlagNameToken(token)) continue;
                List<SimilarMatch> matches = FindSimilarFlags(token, 4);
                if (matches.Count == 0) continue;

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Não encontrei \"" + token + "\" no catálogo. Pela grafia, pode ser:");
                for (int j = 0; j < matches.Count; j++)
                    sb.AppendLine("• " + matches[j].Name);
                sb.AppendLine();
                sb.Append("Envie o nome de uma delas para eu explicar o que faz.");
                return sb.ToString();
            }
            return string.Empty;
        }

        private static bool LooksLikeFlagNameToken(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length < 7) return false;
            string folded = Fold(token);
            if (IsStopWord(folded)) return false;
            if (ContainsAny(folded, "flags", "fastflag", "fastflags", "roblox", "brstrap",
                    "configur", "diagnostico", "problema", "funcion", "existe", "quais", "como",
                    "onde", "quando", "porque", "aplicar", "aplica", "framecap"))
                return false;

            for (int i = 1; i < token.Length; i++)
                if (token[i] == '_' || char.IsUpper(token[i])) return true;
            return token.Length >= 12;
        }

        private List<SimilarMatch> FindSimilarFlags(string raw, int max)
        {
            List<SimilarMatch> best = new List<SimilarMatch>();
            string candidate = Fold(StripAnyPrefix((raw ?? string.Empty).Trim()));
            if (candidate.Length < 5) return best;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in _known.Keys)
            {
                if (!seen.Add(name)) continue;
                ConsiderSimilar(name, candidate, best, max);
            }
            for (int i = 0; i < _state.Catalog.Flags.Count; i++)
            {
                string name = _state.Catalog.Flags[i].Name;
                if (!seen.Add(name)) continue;
                ConsiderSimilar(name, candidate, best, max);
            }
            return best;
        }

        private static void ConsiderSimilar(string name, string candidate,
            List<SimilarMatch> best, int max)
        {
            if (string.IsNullOrEmpty(name)) return;
            string folded = Fold(name);
            if (folded.Length < 4 || string.Equals(folded, candidate, StringComparison.Ordinal)) return;

            int score = 0;
            if (candidate.Length >= 5 && folded.IndexOf(candidate, StringComparison.Ordinal) >= 0)
            {
                score = 120 + Math.Min(20, candidate.Length * 20 / Math.Max(candidate.Length, folded.Length));
            }
            else if (folded.Length >= 8 && candidate.IndexOf(folded, StringComparison.Ordinal) >= 0)
            {
                score = 110 + Math.Min(20, folded.Length * 20 / Math.Max(candidate.Length, folded.Length));
            }
            else
            {
                int maxLength = Math.Max(folded.Length, candidate.Length);
                int diff = Math.Abs(folded.Length - candidate.Length);
                int maxDistance = candidate.Length <= 8 ? 1 : candidate.Length <= 16 ? 2 : 3;
                if (diff > maxDistance) return;

                int common = CommonPrefix(folded, candidate);
                if (common < 4 && candidate.Length >= 10) return;

                int distance = LimitedDistance(folded, candidate, maxDistance);
                if (distance > maxDistance) return;

                int similarity = (int)Math.Round(100.0 * (maxLength - distance) / maxLength);
                if (similarity < 66) return;
                score = similarity;
                if (common >= 6) score += 4;
            }

            if (score <= 0) return;

            int index = best.Count;
            for (int i = 0; i < best.Count; i++)
            {
                if (score > best[i].Score ||
                    (score == best[i].Score && name.Length < best[i].Name.Length))
                {
                    index = i;
                    break;
                }
            }
            if (index >= max) return;
            best.Insert(index, new SimilarMatch(name, score));
            if (best.Count > max) best.RemoveAt(best.Count - 1);
        }

        private static int CommonPrefix(string a, string b)
        {
            int length = Math.Min(a.Length, b.Length);
            int i = 0;
            while (i < length && a[i] == b[i]) i++;
            return i;
        }

        private static int LimitedDistance(string a, string b, int max)
        {
            if (a.Length == 0) return b.Length;
            if (b.Length == 0) return a.Length;

            int[] previous = new int[b.Length + 1];
            int[] current = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) previous[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                current[0] = i;
                int rowMin = current[0];
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int value = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1),
                        previous[j - 1] + cost);
                    current[j] = value;
                    if (value < rowMin) rowMin = value;
                }
                if (rowMin > max) return max + 1;
                int[] swap = previous;
                previous = current;
                current = swap;
            }
            return previous[b.Length];
        }

        private sealed class SimilarMatch
        {
            public readonly string Name;
            public readonly int Score;

            public SimilarMatch(string name, int score)
            {
                Name = name;
                Score = score;
            }
        }

        private string SearchCatalog(string folded)
        {
            bool asks = ContainsAny(folded, "flag", "flags", "fastflag", "fastflags", "procura",
                "procurar", "busca", "buscar", "lista", "quais", "existe", "tem");
            List<string> patterns = new List<string>();
            AddSearch(patterns, folded, "sombra", "Shadow");
            AddSearch(patterns, folded, "textura", "Texture");
            AddSearch(patterns, folded, "qualidade", "Quality");
            AddSearch(patterns, folded, "render", "Render");
            AddSearch(patterns, folded, "fps", "Fps");
            AddSearch(patterns, folded, "fps", "TargetFps");
            AddSearch(patterns, folded, "quadros", "Frame");
            AddSearch(patterns, folded, "frame", "Frame");
            AddSearch(patterns, folded, "antialiasing", "MSAA");
            AddSearch(patterns, folded, "msaa", "MSAA");
            AddSearch(patterns, folded, "resolucao", "Resolution");
            AddSearch(patterns, folded, "pixel", "Pixel");
            AddSearch(patterns, folded, "luz", "Light");
            AddSearch(patterns, folded, "iluminacao", "Light");
            AddSearch(patterns, folded, "audio", "Audio");
            AddSearch(patterns, folded, "som", "Sound");
            AddSearch(patterns, folded, "voz", "Voice");
            AddSearch(patterns, folded, "rede", "Network");
            AddSearch(patterns, folded, "memoria", "Memory");
            AddSearch(patterns, folded, "cache", "Cache");
            AddSearch(patterns, folded, "camera", "Camera");
            AddSearch(patterns, folded, "fisica", "Physics");
            AddSearch(patterns, folded, "animacao", "Animation");
            AddSearch(patterns, folded, "chat", "Chat");
            AddSearch(patterns, folded, "grama", "Grass");
            AddSearch(patterns, folded, "ceu", "Sky");
            AddSearch(patterns, folded, "nuvem", "Cloud");
            AddSearch(patterns, folded, "nuvens", "Cloud");
            AddSearch(patterns, folded, "terreno", "Terrain");
            AddSearch(patterns, folded, "terra", "Terrain");
            AddSearch(patterns, folded, "chao", "Terrain");
            AddSearch(patterns, folded, "efeito", "PostFx");
            AddSearch(patterns, folded, "desempenho", "Performance");
            AddSearch(patterns, folded, "carregamento", "Load");
            AddSearch(patterns, folded, "telemetria", "Telemetry");
            AddSearch(patterns, folded, "controle", "Input");
            AddSearch(patterns, folded, "mouse", "Mouse");
            AddSearch(patterns, folded, "teclado", "Keyboard");
            AddSearch(patterns, folded, "personagem", "Character");
            AddSearch(patterns, folded, "avatar", "Avatar");

            // The catalog is in English; accept the same topics in English too.
            AddSearch(patterns, folded, "shadow", "Shadow");
            AddSearch(patterns, folded, "texture", "Texture");
            AddSearch(patterns, folded, "quality", "Quality");
            AddSearch(patterns, folded, "sound", "Sound");
            AddSearch(patterns, folded, "light", "Light");
            AddSearch(patterns, folded, "camera", "Camera");
            AddSearch(patterns, folded, "grass", "Grass");
            AddSearch(patterns, folded, "sky", "Sky");
            AddSearch(patterns, folded, "cloud", "Cloud");
            AddSearch(patterns, folded, "terrain", "Terrain");
            AddSearch(patterns, folded, "memory", "Memory");
            AddSearch(patterns, folded, "network", "Network");
            AddSearch(patterns, folded, "physics", "Physics");
            AddSearch(patterns, folded, "animation", "Animation");
            AddSearch(patterns, folded, "mouse", "Mouse");
            AddSearch(patterns, folded, "keyboard", "Keyboard");
            AddSearch(patterns, folded, "character", "Character");
            AddSearch(patterns, folded, "avatar", "Avatar");
            AddSearch(patterns, folded, "chat", "Chat");
            AddSearch(patterns, folded, "resolution", "Resolution");
            AddSearch(patterns, folded, "pixel", "Pixel");
            AddSearch(patterns, folded, "audio", "Audio");
            AddSearch(patterns, folded, "voice", "Voice");

            if (patterns.Count == 0 && asks)
            {
                string[] words = folded.Split(new[]
                {
                    ' ', ',', '.', '?', '!', ';', ':', '(', ')', '\n', '\r', '\t'
                }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < words.Length; i++)
                {
                    string word = words[i];
                    if (word.Length < 4 || IsStopWord(word)) continue;
                    if (CatalogContains(word)) AddPattern(patterns, word);
                }
            }

            if (patterns.Count == 0) return string.Empty;

            List<string> matches = new List<string>();
            int total = 0;
            for (int i = 0; i < _state.Catalog.Flags.Count; i++)
            {
                string name = _state.Catalog.Flags[i].Name;
                for (int j = 0; j < patterns.Count; j++)
                {
                    if (!CatalogNameMatches(name, patterns[j])) continue;
                    total++;
                    if (matches.Count < 9) matches.Add(name);
                    break;
                }
            }

            if (total == 0) return string.Empty;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Encontrei " + total + " flag(s) no catálogo para \"" + string.Join(", ", patterns.ToArray()) + "\":");
            for (int i = 0; i < matches.Count; i++)
                sb.AppendLine("• " + matches[i]);
            if (total > matches.Count)
                sb.AppendLine("… e mais " + (total - matches.Count) + ".");
            sb.AppendLine();
            sb.Append("Envie o nome de uma delas para eu explicar o que ela faz.");
            return sb.ToString();
        }

        private void AddSearch(List<string> patterns, string folded, string keyword, string catalogPattern)
        {
            if (!HasKeyword(folded, keyword)) return;
            AddPattern(patterns, catalogPattern);
        }

        private static bool HasKeyword(string folded, string keyword)
        {
            List<string> tokens = Tokens(folded);
            for (int i = 0; i < tokens.Count; i++)
                if (TokenMatchesKeyword(tokens[i], keyword)) return true;
            return false;
        }

        // Whole-token match with simple plurals. Stems of 5+ letters also match
        // longer words ("textura" -> "texturas"), while short words stay exact
        // ("som" must not match "sombras").
        private static bool TokenMatchesKeyword(string token, string keyword)
        {
            if (string.Equals(token, keyword, StringComparison.OrdinalIgnoreCase)) return true;
            if (token.Length == keyword.Length + 1 &&
                token.StartsWith(keyword, StringComparison.OrdinalIgnoreCase) &&
                token[token.Length - 1] == 's') return true;
            if (token.Length == keyword.Length + 2 &&
                token.StartsWith(keyword, StringComparison.OrdinalIgnoreCase) &&
                token[token.Length - 2] == 'e' && token[token.Length - 1] == 's') return true;
            if (keyword.Length >= 5 && token.Length > keyword.Length &&
                token.StartsWith(keyword, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void AddPattern(List<string> patterns, string pattern)
        {
            for (int i = 0; i < patterns.Count; i++)
                if (string.Equals(patterns[i], pattern, StringComparison.OrdinalIgnoreCase)) return;
            patterns.Add(pattern);
        }

        private bool CatalogContains(string word)
        {
            for (int i = 0; i < _state.Catalog.Flags.Count; i++)
                if (CatalogNameMatches(_state.Catalog.Flags[i].Name, word))
                    return true;
            return false;
        }

        // Catalog names are PascalCase. Match whole words (so "Light" does not
        // hit "Highlight"/"Flight"), allowing a stem prefix for words of 4+
        // letters ("Frame" -> "Framerate") and ordered multi-word patterns
        // ("TargetFps" -> TaskSchedulerTargetFps).
        private static bool CatalogNameMatches(string name, string pattern)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pattern)) return false;
            if (name.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) < 0) return false;

            List<string> nameWords = CamelWords(name);
            List<string> patternWords = CamelWords(pattern);
            if (patternWords.Count == 0) return false;

            if (patternWords.Count == 1)
            {
                string wanted = patternWords[0];
                for (int i = 0; i < nameWords.Count; i++)
                {
                    if (string.Equals(nameWords[i], wanted, StringComparison.OrdinalIgnoreCase))
                        return true;
                    if (wanted.Length >= 4 &&
                        nameWords[i].StartsWith(wanted, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                return false;
            }

            int index = 0;
            for (int i = 0; i < nameWords.Count && index < patternWords.Count; i++)
            {
                if (string.Equals(nameWords[i], patternWords[index], StringComparison.OrdinalIgnoreCase))
                    index++;
            }
            return index == patternWords.Count;
        }

        private static List<string> CamelWords(string text)
        {
            List<string> words = new List<string>();
            if (string.IsNullOrEmpty(text)) return words;

            StringBuilder current = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (!char.IsLetterOrDigit(c))
                {
                    if (current.Length > 0)
                    {
                        words.Add(current.ToString());
                        current.Length = 0;
                    }
                    continue;
                }

                if (current.Length > 0 && char.IsUpper(c))
                {
                    char previous = text[i - 1];
                    bool previousLowerOrDigit = char.IsLower(previous) || char.IsDigit(previous);
                    bool nextLower = i + 1 < text.Length && char.IsLower(text[i + 1]);
                    if (previousLowerOrDigit || (char.IsUpper(previous) && nextLower))
                    {
                        words.Add(current.ToString());
                        current.Length = 0;
                    }
                }
                current.Append(c);
            }
            if (current.Length > 0) words.Add(current.ToString());
            return words;
        }

        private static bool IsStopWord(string word)
        {
            for (int i = 0; i < StopWords.Length; i++)
                if (string.Equals(StopWords[i], word, StringComparison.Ordinal)) return true;
            return false;
        }

        // ---------- request helpers ----------

        // ---------- text utilities ----------

        internal static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string decomposed = text.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(decomposed.Length);
            for (int i = 0; i < decomposed.Length; i++)
            {
                char c = decomposed[i];
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static bool IsGreeting(string norm)
        {
            string t = norm.Trim();
            while (t.Length > 0 && char.IsPunctuation(t[t.Length - 1]))
                t = t.Substring(0, t.Length - 1).Trim();
            string[] exact =
            {
                "oi", "ola", "eae", "e ai", "ei", "bom dia", "boa tarde", "boa noite",
                "oi tudo bem", "ola tudo bem", "quem e voce", "qual seu nome",
                "o que voce faz", "ajuda", "help"
            };
            for (int i = 0; i < exact.Length; i++)
                if (string.Equals(t, exact[i], StringComparison.Ordinal)) return true;
            return false;
        }

        internal static bool ContainsAny(string norm, params string[] terms)
        {
            for (int i = 0; i < terms.Length; i++)
                if (norm.IndexOf(terms[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // Whole-word match for short terms that would otherwise fire inside
        // ordinary words ("lag" in "flags", "tema" in "sistema").
        internal static bool ContainsWord(string norm, params string[] words)
        {
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (string.IsNullOrEmpty(word)) continue;
                int start = 0;
                while (start <= norm.Length - word.Length)
                {
                    int index = norm.IndexOf(word, start, StringComparison.Ordinal);
                    if (index < 0) break;
                    bool before = index == 0 || !char.IsLetterOrDigit(norm[index - 1]);
                    int end = index + word.Length;
                    bool after = end >= norm.Length || !char.IsLetterOrDigit(norm[end]);
                    if (before && after) return true;
                    start = index + 1;
                }
            }
            return false;
        }

        internal static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= max) return text ?? string.Empty;
            return text.Substring(0, max - 1).TrimEnd() + "…";
        }

        private static List<string> Tokens(string text)
        {
            List<string> list = new List<string>();
            StringBuilder current = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    current.Append(c);
                }
                else if (current.Length > 0)
                {
                    list.Add(current.ToString());
                    current.Length = 0;
                }
            }
            if (current.Length > 0) list.Add(current.ToString());
            return list;
        }

        private static string PrefixOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            for (int i = 0; i < Prefixes.Length; i++)
            {
                string prefix = Prefixes[i];
                if (name.Length > prefix.Length &&
                    name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return prefix;
            }
            return string.Empty;
        }

        internal static string StripAnyPrefix(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string trimmed = name.Trim();
            string prefix = PrefixOf(trimmed);
            if (prefix.Length > 0 && trimmed.Length > prefix.Length + 1)
                return trimmed.Substring(prefix.Length);
            return trimmed;
        }

        private static bool SameVersion(string a, string b)
        {
            string bareA = RobloxClient.BareVersion(a ?? string.Empty);
            string bareB = RobloxClient.BareVersion(b ?? string.Empty);
            return bareA.Length > 0 && string.Equals(bareA, bareB, StringComparison.OrdinalIgnoreCase);
        }

        private static string AppVersionText()
        {
            // Avoid a UI reference from Core; the assembly version matches the app.
            Version version = typeof(AssistantEngine).Assembly.GetName().Version;
            return version == null ? "3.0" : version.Major + "." + version.Minor;
        }
    }
}
