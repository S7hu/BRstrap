// Local assistant: explains flags (curated knowledge + name heuristics),
// reads the live BRstrap state for diagnostics and troubleshooting, and
// offers an optional OpenAI-compatible online mode.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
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
        public int IntervalSeconds;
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
                "; Modo Desempenho: " + (Optimize ? "ligado" : "desligado") +
                "; auto-reapply: " + (AutoReapply
                    ? "ligado a cada " + IntervalSeconds + " s"
                    : "desligado"));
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
                "acima disso o BRstrap usa o FramerateCap no GlobalBasicSettings_13.xml com o overlay de flags.");
            AddKnown("ApplicationFrameRatePolicy",
                "Liga a política de framerate do cliente. O BRstrap ativa junto com o overlay quando o framecap passa de 240.");
            AddKnown("ApplicationFrameRateClampToDisplay",
                "Prende (true) ou não (false) o FPS à taxa do monitor. O BRstrap usa false no overlay do framecap.");
            AddKnown("DebugFRMQualityLevelOverride",
                "Sobrescreve o nível de qualidade gráfica do render. O Modo Desempenho do BRstrap usa 1 (mínimo).");
            AddKnown("DebugDynamicRenderKiloPixels",
                "Resolução interna dinâmica em kilopixels. Valores menores renderizam menos pixels e ajudam o FPS; " +
                "o Modo Desempenho usa 720.");
            AddKnown("RenderPostFxBasePixelCount",
                "Base de pixels do pós-processamento; 0 desliga esse orçamento. O Modo Desempenho usa 0.");
            AddKnown("DisablePostFx",
                "Desliga os efeitos de pós-processamento. O Modo Desempenho usa true.");
            AddKnown("DebugForceMSAASamples",
                "Força a quantidade de amostras de MSAA. 1 desliga o antialiasing; o Modo Desempenho usa 1.");
            AddKnown("RenderShadowIntensity",
                "Intensidade das sombras. 0 remove as sombras; o Modo Desempenho usa 0.");
            AddKnown("TextureQualityOverrideEnabled",
                "Liga a sobrescrita da qualidade das texturas. O Modo Desempenho usa true.");
            AddKnown("TextureQualityOverride",
                "Qualidade das texturas forçada. 0 é o mínimo; o Modo Desempenho usa 0.");
            AddKnown("DebugGraphicsPreferD3D11",
                "Pede ao cliente para preferir Direct3D 11 como API gráfica, quando disponível.");
            AddKnown("DebugGraphicsPreferVulkan",
                "Pede ao cliente para preferir Vulkan como API gráfica, quando disponível.");
            AddKnown("DebugGraphicsPreferOpenGL",
                "Pede ao cliente para preferir OpenGL como API gráfica, quando disponível.");
        }

        private void AddKnown(string bareName, string description)
        {
            _known[bareName] = description;
        }

        public string Welcome
        {
            get
            {
                return "Oi! Sou a IA do BRstrap. Posso explicar o que uma flag faz, procurar flags no " +
                    "catálogo e ajudar a resolver problemas do app.\n\n" +
                    "• envie o nome de uma flag, ex.: DFIntDebugFRMQualityLevelOverride\n" +
                    "• pergunte \"diagnóstico completo\" para eu ler o estado atual do BRstrap\n" +
                    "• descreva o problema, ex.: \"minhas flags não estão aplicando\" ou \"o framecap não mudou\"\n\n" +
                    "Funciono offline com a base local e com o estado do app. A IA online é opcional e " +
                    "fica no painel ao lado.";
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
            s.IntervalSeconds = _state.Settings.IntervalSeconds;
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
                    "A primeira injeção cria o offsets.json a partir do build instalado.", AssistantTone.Warn));
            else if (s.OffsetsVersion.Length == 0)
                s.Checks.Add(new AssistantCheck("OFFSETS", "cache ilegível",
                    "Use Configurações > Corrigir offsets; a próxima injeção recria o cache.", AssistantTone.Bad));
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
                    "O Modo Desempenho reduz a qualidade gráfica ao mínimo.", AssistantTone.Info));
            else
                s.Checks.Add(new AssistantCheck("MODOS", modes, string.Empty, AssistantTone.Info));

            // Memory injection
            if (s.RobloxRunning > 0)
            {
                if (s.MemoryTotal > 0 && s.MemoryApplied >= s.MemoryTotal && s.MemoryApplied > 0)
                    s.Checks.Add(new AssistantCheck("MEMÓRIA",
                        s.MemoryApplied + "/" + s.MemoryTotal + " na memória",
                        "injeção direta em andamento", AssistantTone.Ok));
                else if (s.MemoryTotal > 0 && s.MemoryApplied < s.MemoryTotal)
                    s.Checks.Add(new AssistantCheck("MEMÓRIA",
                        s.MemoryApplied + "/" + s.MemoryTotal + " na memória",
                        "Algumas flags não entraram; veja Logs (WARN) e reabra o Roblox com o BRstrap aberto.",
                        AssistantTone.Warn));
                else
                    s.Checks.Add(new AssistantCheck("MEMÓRIA", "aguardando sincronizar",
                        "O Roblox está aberto; a injeção sincroniza em instantes. Se persistir, reabra o Roblox.",
                        AssistantTone.Warn));
            }
            else
            {
                s.Checks.Add(new AssistantCheck("MEMÓRIA", "Roblox fechado",
                    "A injeção em memória entra quando o cliente abrir.", AssistantTone.Info));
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
                if (cards.Length > 0) return cards.ToString();
            }

            if (ContainsAny(norm, "diagnostico", "checar tudo", "ver estado", "como esta o app",
                    "o que esta errado", "estado completo", "estado atual"))
                return DiagnosticReport(s);

            if (ContainsWord(norm, "dfint", "dfflag", "dfdouble", "dfstring",
                    "fflag", "fint", "fdouble", "fstring", "prefixo", "prefixos"))
                return PrefixAnswer();

            if (ContainsAny(norm, "framecap", "frame cap", "limite de fps", "limite de quadros",
                    "travar fps", "task scheduler", "target fps", "targetfps", "cap de fps", "fps cap"))
                return FrameCapAnswer(s);

            if (ContainsAny(norm, "modo desempenho", "desempenho", "otimiza", "qualidade grafica",
                    "melhorar fps", "fps baixo", "travando") ||
                ContainsWord(norm, "lag"))
                return OptimizeAnswer(s);

            if (ContainsAny(norm, "preset", "presets", "somente leitura", "bloquead"))
                return PresetAnswer(s);

            if (ContainsAny(norm, "nao abre", "nao inicia", "abrir roblox", "abrir o roblox",
                    "iniciar roblox", "roblox fecha", "crash"))
                return LaunchAnswer(s);

            if (ContainsAny(norm, "nao aplica", "nao aplicam", "nao aplicou", "nao aplicando",
                    "nao injeta", "nao injet", "nao esta injetando", "sem injecao", "0 flags",
                    "zero flags") ||
                (ContainsAny(norm, "flag", "flags") &&
                 ContainsAny(norm, "nao", "nada", "ignorad", "bloquead", "sumiu", "sumiram")))
                return InjectAnswer(s);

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

            if (ContainsAny(norm, "executor", "monitor", "byfron", "hyperion", "anti-cheat",
                    "anticheat", "burlar"))
                return MonitorAnswer(s);

            if (ContainsAny(norm, "fechar", "fechou", "limpa", "limpou", "sumiram", "sumiu",
                    "saiu", "encerrar", "restaura"))
                return CleanupAnswer(s);

            if (ContainsAny(norm, "fundo", "customiza", "vidro", "glass", "layout",
                    "vertical", "horizontal") ||
                ContainsWord(norm, "cor", "cores", "tema", "temas"))
                return CustomizationAnswer(s);

            if (ContainsAny(norm, "onde fica", "pasta", "caminho", "dados", "salvo", "arquivo", "config"))
                return PathsAnswer(s);

            if (ContainsAny(norm, "obrigad", "valeu", "vlw", "thanks"))
                return "De nada! Se precisar, envie o nome de uma flag ou descreva o problema do BRstrap.";

            if (ContainsAny(norm, "o que e", "o que sao", "fastflag", "fastflags",
                    "como funciona o brstrap", "como usar", "como aplica", "ajuda", "help"))
            {
                if (ContainsAny(norm, "flag", "fastflag") &&
                    !ContainsAny(norm, "brstrap", "aplicar", "funciona o app"))
                    return FastFlagsAnswer(s);
                return GeneralAnswer(s);
            }

            string search = SearchCatalog(norm);
            if (search.Length > 0) return search;

            return "Não entendi exatamente o que você quer saber. Posso:\n" +
                "• explicar uma flag — envie o nome, ex.: DFIntDebugFRMQualityLevelOverride;\n" +
                "• procurar flags por assunto — ex.: \"flags de sombra\";\n" +
                "• diagnosticar o BRstrap — pergunte \"diagnóstico completo\" ou \"minhas flags não aplicam\".\n\n" +
                "O painel Estado agora, ao lado, mostra a situação do app em tempo real.";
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
                " · presets " + (s.PresetOnly ? "ligado" : "desligado") +
                " · desempenho " + (s.Optimize ? "ligado" : "desligado"));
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

            sb.AppendLine();
            List<AssistantCheck> issues = new List<AssistantCheck>();
            for (int i = 0; i < s.Checks.Count; i++)
            {
                AssistantCheck check = s.Checks[i];
                if (check.Tone == AssistantTone.Warn || check.Tone == AssistantTone.Bad)
                    issues.Add(check);
            }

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

            sb.AppendLine();
            sb.Append("Se o problema continuar, veja a página Logs (filtro WARN) e descreva o que aconteceu.");
            return sb.ToString();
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

        private string FrameCapAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Framecap no BRstrap");
            sb.AppendLine();
            sb.AppendLine("Agora: " +
                (s.FrameCap > 0 ? "framecap " + s.FrameCap.ToString(CultureInfo.InvariantCulture) : "framecap desligado (0)") +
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
                sb.AppendLine("• O Modo Desempenho também está ligado e reduz a qualidade gráfica ao mínimo.");
            if (s.PresetOnly)
                sb.AppendLine("• Atenção: o modo presets bloqueia o framecap. Desligue em Configurações > Aplicação " +
                    "ou carregue um preset com TaskSchedulerTargetFps.");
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
            sb.AppendLine("Modo Desempenho (Configurações)");
            sb.AppendLine();
            sb.AppendLine("Agora: " + (s.Optimize ? "ligado" : "desligado") +
                " · framecap " + (s.FrameCap > 0 ? s.FrameCap.ToString(CultureInfo.InvariantCulture) : "desligado") +
                " · Roblox " + (s.RobloxRunning > 0 ? "rodando" : "fechado") + ".");
            sb.AppendLine();
            sb.AppendLine("O Modo Desempenho aplica um conjunto fixo de flags de render e baixa a qualidade gráfica " +
                "do Roblox ao mínimo no GlobalBasicSettings_13.xml (o valor original fica no backup e volta ao desligar):");
            sb.AppendLine("• DFIntDebugFRMQualityLevelOverride = 1");
            sb.AppendLine("• DFIntDebugDynamicRenderKiloPixels = 720");
            sb.AppendLine("• DFIntRenderPostFxBasePixelCount = 0");
            sb.AppendLine("• FFlagDisablePostFx = true");
            sb.AppendLine("• FIntDebugForceMSAASamples = 1");
            sb.AppendLine("• FIntRenderShadowIntensity = 0");
            sb.AppendLine("• DFFlagTextureQualityOverrideEnabled = true");
            sb.AppendLine("• DFIntTextureQualityOverride = 0");
            sb.AppendLine();
            sb.AppendLine("Uma flag sua com o mesmo nome vence o conjunto. Desligar remove essas flags do " +
                "ClientAppSettings; os valores em memória saem no próximo reinício do Roblox.");
            if (s.RobloxRunning > 0)
                sb.Append("Reinicie o Roblox para a mudança de qualidade e o que está em memória valerem.");
            else if (!s.Optimize)
                sb.Append("Para ligar, use o toggle Modo Desempenho em Configurações e abra o Roblox depois.");
            return sb.ToString();
        }

        private string InjectAnswer(AssistantSnapshot s)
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
                sb.AppendLine("• Sem cache de offsets: a primeira injeção cria o offsets.json; se o Roblox já está aberto, " +
                    "reabra o cliente com o BRstrap aberto.");
            else if (s.OffsetsVersion.Length == 0)
                sb.AppendLine("• offsets.json ilegível: use Configurações > Corrigir offsets; a próxima injeção recria o cache.");
            else if (!SameVersion(s.InstalledVersion, s.OffsetsVersion))
                sb.AppendLine("• Cache de offsets de outro build (" + s.OffsetsVersion + " × " + s.InstalledVersion +
                    "): use Configurações > Corrigir offsets; a próxima injeção recria.");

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
                    sb.AppendLine("• O Roblox está aberto e a injeção em memória ainda não registrou este ciclo: " +
                        "aguarde instantes; se não mudar, feche e reabra o Roblox pelo BRstrap.");
                else
                    sb.AppendLine("• Injeção em memória em andamento: " + s.MemoryApplied + "/" + s.MemoryTotal + ".");
            }
            else
            {
                sb.AppendLine("• O Roblox está fechado: os arquivos já ficam gravados, mas a injeção em memória só entra " +
                    "quando o cliente abrir. Use Início > Abrir Roblox e mantenha o BRstrap aberto.");
            }

            sb.AppendLine();
            sb.AppendLine("Checklist rápido:");
            sb.AppendLine("1. Confira se a flag está marcada como ativa (não só salva) em FastFlags.");
            sb.AppendLine("2. Reinicie o Roblox com o BRstrap aberto; os arquivos valem na próxima inicialização.");
            sb.AppendLine("3. Veja a página Logs e procure WARN; pergunte \"diagnóstico completo\" para o estado detalhado.");
            sb.AppendLine("4. Se uma flag específica quebrou algo, desmarque-a e teste de novo.");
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
            sb.AppendLine("• Para refazer o cache: Configurações > Corrigir offsets (apaga o arquivo; a próxima injeção " +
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

        private string PresetAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Modo presets");
            sb.AppendLine();
            sb.AppendLine("Agora: modo presets " + (s.PresetOnly ? "LIGADO" : "desligado") +
                " · presets salvos: " + s.Presets +
                (s.ActivePreset.Length > 0 ? " · preset ativo: " + s.ActivePreset : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine("Com o modo presets ligado (Configurações > APLICAÇÃO > Aplicar apenas flags preset):");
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
            sb.AppendLine("O BRstrap mostra \"INJETOR BR DE FLAGS\" no seu perfil enquanto o app está aberto: " +
                "status do Roblox, contagem de flags, imagens do BR Rankings e tempo de sessão. O Discord vê só a " +
                "contagem de flags; os nomes completos ficam locais.");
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
            sb.AppendLine("Monitor de executores e anti-cheat");
            sb.AppendLine();
            sb.AppendLine("O BRstrap não altera o executável do Roblox e não ajuda a burlar Byfron/Hyperion, anti-cheat " +
                "ou sistemas de banimento.");
            sb.AppendLine();
            sb.AppendLine("O monitor de executores é local e sempre ligado enquanto o app está aberto: ele olha nomes de " +
                "processos conhecidos e nomes com external/executor/injector/exploit/cheat/aimbot. Quando o Roblox está " +
                "aberto e um desses processos inicia, grava um WARN no log. Nada é enviado para fora e ele não vê DLLs " +
                "já injetadas.");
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
            sb.AppendLine("• ai-settings.json — configuração da IA online (chave protegida pelo Windows)");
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
            sb.AppendLine("• Ao aplicar, o BRstrap grava ClientAppSettings.json/.txt nos alvos e injeta na tabela de flags " +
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
            sb.AppendLine("• Configurações: versão do Roblox/offsets, modo presets, Modo Desempenho, Discord, onde grava, backups, catálogo.");
            sb.AppendLine("• Logs: eventos da sessão e arquivos diários; WARN indica problemas.");
            sb.AppendLine("• Suporte: Discord e servidores da comunidade; Atualizar: releases no GitHub.");
            sb.AppendLine();
            sb.Append("Pergunte o nome de uma flag, ou descreva um problema (ex.: \"não injeta\", \"framecap não mudou\").");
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
            AddSearch(patterns, folded, "terreno", "Terrain");
            AddSearch(patterns, folded, "efeito", "PostFx");
            AddSearch(patterns, folded, "desempenho", "Performance");
            AddSearch(patterns, folded, "carregamento", "Load");
            AddSearch(patterns, folded, "telemetria", "Telemetry");
            AddSearch(patterns, folded, "controle", "Input");
            AddSearch(patterns, folded, "mouse", "Mouse");
            AddSearch(patterns, folded, "teclado", "Keyboard");
            AddSearch(patterns, folded, "personagem", "Character");
            AddSearch(patterns, folded, "avatar", "Avatar");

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
                    if (name.IndexOf(patterns[j], StringComparison.OrdinalIgnoreCase) < 0) continue;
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
            if (folded.IndexOf(keyword, StringComparison.Ordinal) < 0) return;
            AddPattern(patterns, catalogPattern);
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
                if (_state.Catalog.Flags[i].Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private static bool IsStopWord(string word)
        {
            for (int i = 0; i < StopWords.Length; i++)
                if (string.Equals(StopWords[i], word, StringComparison.Ordinal)) return true;
            return false;
        }

        // ---------- request helpers ----------

        public string BuildOnlineSystemPrompt(string question)
        {
            AssistantSnapshot s = Snapshot();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Você é a IA integrada do BRstrap 2.0, um app Windows (WPF) para FastFlags do Roblox criado por S7HU.");
            sb.AppendLine("Responda em português do Brasil, direto e prático, com no máximo 220 palavras. Não invente recursos que o BRstrap não tem.");
            sb.AppendLine("Se a pergunta for sobre uma flag desconhecida, diga que o offsets.json só guarda nome e RVA e explique pelo prefixo/nome sem inventar.");
            sb.AppendLine("Não ajude a burlar Byfron/Hyperion, anti-cheat ou ban; o BRstrap não altera o executável do Roblox.");
            sb.AppendLine();
            sb.AppendLine("Como o BRstrap funciona:");
            sb.AppendLine("- Páginas: Início (status, acesso rápido, auto-reapply, framecap, console), FastFlags, Presets, Customização, Logs, Configurações, Suporte, Atualizar, IA.");
            sb.AppendLine("- O catálogo offsets.json tem " + _state.Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) + " nomes e RVAs. flags.json guarda a lista salva; aplicar grava ClientAppSettings.json/.txt nos alvos e injeta na memória do Roblox quando aberto.");
            sb.AppendLine("- Ao fechar o BRstrap normalmente, ele limpa todas as flags dos alvos e restaura FramerateCap/qualidade originais. Kill forçado pode deixar flags até o próximo abrir/fechar.");
            sb.AppendLine("- Auto-reapply (padrão ligado) reaplica arquivos se o cliente reescrever. Framecap acima de 240 usa GlobalBasicSettings_13.xml (FramerateCap) + overlay DFIntTaskSchedulerTargetFps=0, FFlagApplicationFrameRatePolicy=true, FFlagApplicationFrameRateClampToDisplay=false; o Roblox precisa reiniciar para ler o XML.");
            sb.AppendLine("- Modo presets (Configurações): só flags presentes em algum preset salvo entram; editar/adicionar e framecap ficam bloqueados.");
            sb.AppendLine("- Modo Desempenho (Configurações): conjunto fixo DFIntDebugFRMQualityLevelOverride=1, DFIntDebugDynamicRenderKiloPixels=720, DFIntRenderPostFxBasePixelCount=0, FFlagDisablePostFx=true, FIntDebugForceMSAASamples=1, FIntRenderShadowIntensity=0, DFFlagTextureQualityOverrideEnabled=true, DFIntTextureQualityOverride=0; baixa a qualidade gráfica no XML; desligar remove do ClientAppSettings e os valores em memória saem no próximo reinício do Roblox.");
            sb.AppendLine("- Backups: antes de cada gravação em backups com manifesto; Configurações > Restaurar último backup sobrescreve os ClientAppSettings atuais.");
            sb.AppendLine("- Offsets: %LOCALAPPDATA%\\BRStrap\\offsets.json é o cache de RVAs; se ausente/ilegível/desatualizado use Configurações > Corrigir offsets (apaga; a próxima injeção recria pelo build instalado).");
            sb.AppendLine("- Logs em %LOCALAPPDATA%\\BRStrap\\logs; monitor local de executores gera WARN; Discord presence mostra a contagem de flags, nomes ficam locais.");
            sb.AppendLine();
            sb.AppendLine("Estado atual (resumo, sem caminhos pessoais):");
            sb.Append(s.Compact());
            if (s.RecentWarnings.Count > 0)
            {
                sb.AppendLine("Avisos recentes (sanitizados):");
                for (int i = 0; i < s.RecentWarnings.Count && i < 2; i++)
                    sb.AppendLine("- " + Sanitize(Truncate(s.RecentWarnings[i], 140)));
            }

            string metadata = FlagContext(question);
            if (metadata.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Metadados das flags citadas:");
                sb.Append(metadata);
            }
            return sb.ToString();
        }

        private string FlagContext(string question)
        {
            List<string> flags = ExtractFlags(question);
            if (flags.Count == 0) return string.Empty;

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < flags.Count; i++)
            {
                string full = flags[i];
                string bare = StripAnyPrefix(full);
                FlagInfo info = FindCatalog(bare);
                if (info == null) info = FindCatalog(full);
                FlagEntry entry = FindLoaded(full);
                if (entry == null) entry = FindLoaded(bare);
                string known;
                _known.TryGetValue(bare, out known);

                sb.AppendLine("- " + full + ": prefixo " + (PrefixOf(full).Length > 0 ? PrefixOf(full) : "nenhum") +
                    ", tipo " + TypeTextFor(full, info, entry) +
                    ", no catálogo: " + (info != null ? "sim (RVA 0x" + info.Offset.ToString("X", CultureInfo.InvariantCulture) + ")" : "não") +
                    ", na lista: " + (entry != null ? (entry.Include ? "ativa" : "desmarcada") + " valor \"" + entry.Value + "\"" : "não"));
                if (!string.IsNullOrEmpty(known)) sb.AppendLine("  descrição local: " + known);
            }
            return sb.ToString();
        }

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

        internal static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string result = text;
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(local))
                    result = ReplaceIgnoreCase(result, local, "%LOCALAPPDATA%");
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(profile))
                    result = ReplaceIgnoreCase(result, profile, "%USERPROFILE%");
            }
            catch (Exception)
            {
            }
            return result;
        }

        private static string ReplaceIgnoreCase(string text, string search, string replacement)
        {
            if (string.IsNullOrEmpty(search)) return text;
            int index = text.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            if (index < 0) return text;
            StringBuilder sb = new StringBuilder();
            int start = 0;
            while (index >= 0)
            {
                sb.Append(text, start, index - start);
                sb.Append(replacement);
                start = index + search.Length;
                index = text.IndexOf(search, start, StringComparison.OrdinalIgnoreCase);
            }
            sb.Append(text, start, text.Length - start);
            return sb.ToString();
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
            return version == null ? "2.0" : version.Major + "." + version.Minor;
        }
    }

    // OpenAI-compatible chat/completions client. Only called from a worker
    // thread when the user turns online mode on and sends a question.
    public static class AssistantOnline
    {
        public static string Validate(string endpoint, string model, string apiKey)
        {
            if (string.IsNullOrWhiteSpace(endpoint)) return "falta o endpoint";
            Uri uri;
            if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttps &&
                 !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
                return "o endpoint precisa ser uma URL https (ou http em localhost)";
            if (string.IsNullOrWhiteSpace(model)) return "falta o modelo";
            if (string.IsNullOrWhiteSpace(apiKey) && !uri.IsLoopback) return "falta a chave da API";
            return string.Empty;
        }

        public static string Ask(string endpoint, string model, string apiKey,
            string systemPrompt, string userPrompt, out string error, int timeoutMs)
        {
            error = string.Empty;
            string problem = Validate(endpoint, model, apiKey);
            if (problem.Length > 0)
            {
                error = problem;
                return null;
            }

            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

                JObj body = new JObj();
                body["model"] = model.Trim();
                List<object> messages = new List<object>();
                JObj system = new JObj();
                system["role"] = "system";
                system["content"] = systemPrompt ?? string.Empty;
                messages.Add(system);
                JObj user = new JObj();
                user["role"] = "user";
                user["content"] = userPrompt ?? string.Empty;
                messages.Add(user);
                body["messages"] = messages;
                body["temperature"] = 0.3;
                body["max_tokens"] = 800L;

                byte[] bytes = Encoding.UTF8.GetBytes(Json.Write(body, false));
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(endpoint.Trim());
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Accept = "application/json";
                request.UserAgent = "BRstrap/2.0";
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.ContentLength = bytes.Length;
                if (!string.IsNullOrWhiteSpace(apiKey))
                    request.Headers["Authorization"] = "Bearer " + apiKey.Trim();

                using (Stream stream = request.GetRequestStream())
                    stream.Write(bytes, 0, bytes.Length);

                string text;
                using (WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    text = reader.ReadToEnd();

                return ParseAnswer(text, out error);
            }
            catch (WebException ex)
            {
                error = ReadWebError(ex);
                return null;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        internal static string ParseAnswer(string text, out string error)
        {
            error = string.Empty;
            try
            {
                JObj root = Json.ParseObject(text);
                JObj err = root["error"] as JObj;
                if (err != null)
                {
                    string providerError = err["message"] as string;
                    error = string.IsNullOrEmpty(providerError) ? "erro retornado pelo provedor" : providerError;
                    return null;
                }

                List<object> choices = root["choices"] as List<object>;
                if (choices == null || choices.Count == 0)
                {
                    error = "resposta sem choices";
                    return null;
                }
                JObj first = choices[0] as JObj;
                if (first == null)
                {
                    error = "resposta inválida do provedor";
                    return null;
                }
                JObj message = first["message"] as JObj;
                if (message == null)
                {
                    error = "resposta sem message";
                    return null;
                }

                object content = message["content"];
                string answer = content as string;
                if (answer == null)
                {
                    IEnumerable parts = content as IEnumerable;
                    if (parts != null)
                    {
                        StringBuilder joined = new StringBuilder();
                        foreach (object part in parts)
                        {
                            JObj partObj = part as JObj;
                            if (partObj == null) continue;
                            string piece = partObj["text"] as string;
                            if (!string.IsNullOrEmpty(piece)) joined.Append(piece);
                        }
                        answer = joined.ToString();
                    }
                }

                answer = (answer ?? string.Empty).Trim();
                if (answer.Length == 0)
                {
                    error = "o provedor retornou uma resposta vazia";
                    return null;
                }
                return answer;
            }
            catch (FormatException ex)
            {
                error = "resposta inválida: " + ex.Message;
                return null;
            }
        }

        private static string ReadWebError(WebException ex)
        {
            string message = ex.Message;
            try
            {
                if (ex.Response == null) return message;
                using (WebResponse response = ex.Response)
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    try
                    {
                        JObj root = Json.ParseObject(body);
                        JObj err = root["error"] as JObj;
                        string detail = err != null ? err["message"] as string : null;
                        if (!string.IsNullOrEmpty(detail)) return detail;
                    }
                    catch (FormatException)
                    {
                    }
                    if (!string.IsNullOrEmpty(body) && body.Length < 300) return body.Trim();
                }
            }
            catch (Exception)
            {
            }
            return message;
        }
    }
}
