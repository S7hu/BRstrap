// Local assistant: answers questions about flags and reads the app state.
// Runs offline, no network calls.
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
        public bool RobloxLowRes;
        public string RobloxLowResResolution = "auto";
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
        public string LastApply = Locale.L("nunca", "never", "nunca");

        public List<string> RecentWarnings = new List<string>();
        public List<AssistantCheck> Checks = new List<AssistantCheck>();

        public string OffsetsText()
        {
            if (!OffsetsCacheExists) return Locale.L("sem cache", "no cache", "sin caché");
            if (OffsetsVersion.Length == 0) return Locale.L("cache ilegível", "unreadable cache", "caché ilegible");
            return OffsetsVersion + (OffsetsCount > 0 ? " (" + OffsetsCount + " RVAs)" : string.Empty);
        }

        public string MemoryText()
        {
            if (RobloxRunning <= 0) return Locale.L("Roblox fechado", "Roblox closed", "Roblox cerrado");
            if (MemoryTotal > 0)
                return MemoryApplied + "/" + MemoryTotal +
                    (MemoryRunning ? Locale.L(" na memória", " in memory", " en memoria") :
                        Locale.L(" em andamento", " in progress", " en curso"));
            return Locale.L("aguardando sincronizar", "waiting to sync", "esperando sincronizar");
        }

        public string Compact()
        {
            StringBuilder sb = new StringBuilder();
            if (!RobloxInstalled)
                sb.AppendLine(Locale.L("- Roblox: não instalado", "- Roblox: not installed", "- Roblox: no instalado"));
            else
                sb.AppendLine("- Roblox: " + InstalledVersion + ", " +
                    (RobloxRunning > 0 ? Locale.L("rodando", "running", "en ejecución")
                        : Locale.L("parado", "stopped", "detenido")) +
                    (PreferredMissing
                        ? Locale.L("; versão preferida ausente", "; preferred version missing",
                            "; versión preferida ausente")
                        : string.Empty));

            sb.AppendLine("- Offsets: " + OffsetsText());
            sb.AppendLine(Locale.L("- Flags: ", "- Flags: ", "- Flags: ") + SavedFlags +
                Locale.L(" salvas, ", " saved, ", " guardadas, ") + EnabledFlags +
                Locale.L(" ativas; modo presets: ", " active; presets mode: ", " activas; modo presets: ") +
                (PresetOnly ? Locale.L("ligado", "on", "activado") : Locale.L("desligado", "off", "desactivado")) +
                Locale.L("; presets salvos: ", "; saved presets: ", "; presets guardados: ") + Presets +
                (ActivePreset.Length > 0
                    ? Locale.L("; preset ativo: ", "; active preset: ", "; preset activo: ") + ActivePreset
                    : string.Empty));
            sb.AppendLine("- Framecap: " + (FrameCap > 0
                    ? FrameCap.ToString(CultureInfo.InvariantCulture)
                    : Locale.L("0 (desligado)", "0 (off)", "0 (desactivado)")) +
                (XmlCapKnown
                    ? Locale.L(" (XML atual: ", " (current XML: ", " (XML actual: ") +
                      XmlFrameCap.ToString(CultureInfo.InvariantCulture) + ")"
                    : Locale.L(" (XML atual: desconhecido)", " (current XML: unknown)",
                        " (XML actual: desconocido)")) +
                Locale.L("; Modo Desempenho: ", "; Performance Mode: ", "; Modo Rendimiento: ") +
                (Optimize ? Locale.L("ligado", "on", "activado") : Locale.L("desligado", "off", "desactivado")) +
                "; auto-reapply: " + (AutoReapply
                    ? Locale.L("ligado a cada ", "on every ", "activado cada ") + IntervalSeconds + " s"
                    : Locale.L("desligado", "off", "desactivado")) +
                Locale.L("; aplicar ao abrir: ", "; apply on launch: ", "; aplicar al abrir: ") +
                (AutoApplyOnLaunch ? Locale.L("ligado", "on", "activado")
                    : Locale.L("desligado", "off", "desactivado")));
            sb.AppendLine(Locale.L("- Memória: ", "- Memory: ", "- Memoria: ") + MemoryText());
            sb.AppendLine("- Backups: " + BackupCount +
                Locale.L("; sessão com journal: ", "; session with journal: ", "; sesión con journal: ") +
                (JournalPresent ? Locale.L("sim", "yes", "sí") : Locale.L("não", "no", "no")) +
                Locale.L("; última aplicação: ", "; last apply: ", "; última aplicación: ") + LastApply);
            sb.AppendLine(Locale.L("- Avisos recentes no log: ", "- Recent warnings in the log: ",
                "- Avisos recientes en el log: ") + WarnLogs);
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
            BuildKnown();
        }

        // The knowledge base is localized, so it is rebuilt whenever the UI
        // language changes instead of baking the startup language forever.
        private string _knownLanguage = string.Empty;

        private void EnsureKnownLanguage()
        {
            if (!string.Equals(_knownLanguage, Locale.Current, StringComparison.Ordinal)) BuildKnown();
        }

        private void BuildKnown()
        {
            _known.Clear();
            _valueHints.Clear();
            _knownLanguage = Locale.Current;

            AddKnown("TaskSchedulerTargetFps",
                Locale.L(
                    "Alvo de FPS do agendador do cliente. O motor do Roblox limita esse caminho a 240; " +
                    "acima disso o BRstrap usa o FramerateCap no GlobalBasicSettings_13.xml com o overlay de flags.",
                    "Client scheduler FPS target. The Roblox engine caps this path at 240; " +
                    "above that BRstrap uses FramerateCap in GlobalBasicSettings_13.xml with the flag overlay.",
                    "Objetivo de FPS del planificador del cliente. El motor de Roblox limita esta vía a 240; " +
                    "por encima de eso BRstrap usa FramerateCap en GlobalBasicSettings_13.xml con el overlay de flags."),
                Locale.L(
                    "O BRstrap usa 0 dentro do overlay quando o framecap passa de 240; para definir o limite use " +
                    "Início > Framerate cap (ex.: 240, 360 ou Max).",
                    "BRstrap uses 0 inside the overlay when the framecap is above 240; to set the limit use " +
                    "Home > Framerate cap (e.g. 240, 360 or Max).",
                    "BRstrap usa 0 dentro del overlay cuando el framecap supera 240; para definir el límite usa " +
                    "Inicio > Framerate cap (ej.: 240, 360 o Max)."));
            AddKnown("ApplicationFrameRatePolicy",
                Locale.L(
                    "Liga a política de framerate do cliente. O BRstrap ativa junto com o overlay quando o framecap passa de 240.",
                    "Enables the client frame rate policy. BRstrap turns it on with the overlay when the framecap is above 240.",
                    "Activa la política de framerate del cliente. BRstrap la activa junto con el overlay cuando el framecap supera 240."),
                Locale.L("true — o overlay do framecap liga essa flag automaticamente.",
                    "true — the framecap overlay turns this flag on automatically.",
                    "true — el overlay del framecap activa esta flag automáticamente."));
            AddKnown("ApplicationFrameRateClampToDisplay",
                Locale.L(
                    "Prende (true) ou não (false) o FPS à taxa do monitor. O BRstrap usa false no overlay do framecap.",
                    "Locks (true) or not (false) FPS to the monitor refresh rate. BRstrap uses false in the framecap overlay.",
                    "Fija (true) o no (false) los FPS a la tasa del monitor. BRstrap usa false en el overlay del framecap."),
                Locale.L("false — o overlay usa false para não prender o FPS à taxa do monitor.",
                    "false — the overlay uses false so FPS is not locked to the monitor refresh rate.",
                    "false — el overlay usa false para no fijar los FPS a la tasa del monitor."));
            AddKnown("DebugFRMQualityLevelOverride",
                Locale.L(
                    "Sobrescreve o nível de qualidade gráfica do render (1 a 21); nos clientes atuais isso também " +
                    "limita a distância de renderização. Está na allowlist oficial.",
                    "Overrides the render graphics quality level (1 to 21); in current clients this also limits " +
                    "render distance. It is on the official allowlist.",
                    "Sobrescribe el nivel de calidad gráfica del render (1 a 21); en los clientes actuales esto también " +
                    "limita la distancia de renderizado. Está en la allowlist oficial."),
                Locale.L("1 a 21 (1 = mínimo, 21 = máximo). Use 1 para o maior ganho ou teste 2–5 para equilíbrio.",
                    "1 to 21 (1 = minimum, 21 = maximum). Use 1 for the biggest gain or try 2–5 for balance.",
                    "1 a 21 (1 = mínimo, 21 = máximo). Usa 1 para la mayor ganancia o prueba 2–5 para equilibrio."));
            AddKnown("DebugDynamicRenderKiloPixels",
                Locale.L(
                    "Limite da resolução interna do render 3D em kilopixels (total de pixels ÷ 1000): 921 ≈ 1280×720, 590 ≈ 1024×576, 360 ≈ 800×450. " +
                    "Valores menores renderizam menos pixels e ajudam o FPS; não está na allowlist do arquivo, mas o BRstrap aplica na memória do jogo aberto se você adicionar a flag.",
                    "Internal 3D render resolution cap in kilopixels (total pixels ÷ 1000): 921 ≈ 1280×720, 590 ≈ 1024×576, 360 ≈ 800×450. " +
                    "Lower values render fewer pixels and help FPS; it is not on the file allowlist, but BRstrap applies it to the running game's memory if you add the flag.",
                    "Límite de la resolución interna del render 3D en kilopíxeles (píxeles totales ÷ 1000): 921 ≈ 1280×720, 590 ≈ 1024×576, 360 ≈ 800×450. " +
                    "Valores menores renderizan menos píxeles y ayudan a los FPS; no está en la allowlist del archivo, pero BRstrap lo aplica en la memoria del juego abierto si agregas la flag."),
                Locale.L("921 ≈ 1280×720; menor = menos pixels.",
                    "921 ≈ 1280×720; lower = fewer pixels.",
                    "921 ≈ 1280×720; menor = menos píxeles."));
            AddKnown("MaxCloudAssetDimension",
                Locale.L(
                    "Dimensão máxima (px) das texturas servidas por streaming em nuvem no TextureManager2; padrão 4096. Valores menores reduzem os bytes decodificados por textura.",
                    "Maximum dimension (px) of cloud-streamed textures in TextureManager2; default 4096. Lower values cut decoded bytes per texture.",
                    "Dimensión máxima (px) de las texturas servidas por streaming en la nube en TextureManager2; estándar 4096. Valores menores reducen los bytes decodificados por textura."),
                Locale.L("Não está na allowlist do arquivo; se adicionada, é aplicada na memória do jogo aberto.",
                    "Not on the file allowlist; if added, it is applied to the running game's memory.",
                    "No está en la allowlist del archivo; si se agrega, se aplica a la memoria del juego abierto."));
            AddKnown("TextureCompositorLowResFactor",
                Locale.L(
                    "Fator de redução do compositor de texturas (roupas clássicas e em camadas); padrão 4. 1 mantém 1:1 para as roupas não sumirem/ficarem borradas.",
                    "Downsample factor of the texture compositor (classic and layered clothing); default 4. 1 keeps 1:1 so clothing does not disappear or turn blurry.",
                    "Factor de reducción del compositor de texturas (ropa clásica y por capas); estándar 4. 1 mantiene 1:1 para que la ropa no desaparezca ni se vea borrosa."),
                Locale.L("Não está na allowlist do arquivo.",
                    "Not on the file allowlist.",
                    "No está en la allowlist del archivo."));
            AddKnown("RenderPostFxBasePixelCount",
                Locale.L(
                    "Base de pixels do pós-processamento; 0 desliga esse orçamento. Não está na allowlist do arquivo.",
                    "Post-processing pixel base; 0 disables that budget. It is not on the file allowlist.",
                    "Base de píxeles del posprocesamiento; 0 desactiva ese presupuesto. No está en la allowlist del archivo."));
            AddKnown("DisablePostFx",
                Locale.L("Desliga os efeitos de pós-processamento. Não está na allowlist atual do Roblox.",
                    "Disables post-processing effects. It is not on Roblox's current allowlist.",
                    "Desactiva los efectos de posprocesamiento. No está en la allowlist actual de Roblox."));
            AddKnown("DebugForceMSAASamples",
                Locale.L(
                    "Força a quantidade de amostras de MSAA. 1 desliga o antialiasing. " +
                    "Está na allowlist oficial.",
                    "Forces the MSAA sample count. 1 disables antialiasing. " +
                    "It is on the official allowlist.",
                    "Fuerza la cantidad de muestras de MSAA. 1 desactiva el antialiasing. " +
                    "Está en la allowlist oficial."),
                Locale.L("1 desliga o antialiasing; 2, 4 ou 8 aumentam a qualidade e custam mais FPS.",
                    "1 disables antialiasing; 2, 4 or 8 increase quality and cost more FPS.",
                    "1 desactiva el antialiasing; 2, 4 u 8 aumentan la calidad y cuestan más FPS."));
            AddKnown("RenderShadowIntensity",
                Locale.L("Intensidade das sombras. 0 remove as sombras; não está na allowlist atual do Roblox.",
                    "Shadow intensity. 0 removes shadows; it is not on Roblox's current allowlist.",
                    "Intensidad de las sombras. 0 quita las sombras; no está en la allowlist actual de Roblox."));
            AddKnown("TextureQualityOverrideEnabled",
                Locale.L(
                    "Liga a sobrescrita da qualidade das texturas. Está na allowlist oficial, mas o Player atual não traz mais essa flag (o nome nem aparece no executável).",
                    "Enables the texture quality override. It is on the official allowlist, but the current Player no longer carries this flag (the name is not even in the executable).",
                    "Activa la sobrescritura de la calidad de las texturas. Está en la allowlist oficial, pero el Player actual ya no trae esta flag (el nombre ni aparece en el ejecutable)."),
                Locale.L("true para ligar; sem efeito no Player atual.",
                    "true to enable; no effect in the current Player.",
                    "true para activar; sin efecto en el Player actual."));
            AddKnown("TextureQualityOverride",
                Locale.L(
                    "Qualidade das texturas forçada (0 a 3); 0 é o mínimo. O Player atual não traz mais essa flag.",
                    "Forced texture quality (0 to 3); 0 is the minimum. The current Player no longer carries this flag.",
                    "Calidad de las texturas forzada (0 a 3); 0 es el mínimo. El Player actual ya no trae esta flag."),
                Locale.L("0 a 3 (0 = mínimo, 3 = máximo); sem efeito no Player atual.",
                    "0 to 3 (0 = minimum, 3 = maximum); no effect in the current Player.",
                    "0 a 3 (0 = mínimo, 3 = máximo); sin efecto en el Player actual."));
            AddKnown("CSGLevelOfDetailSwitchingDistance",
                Locale.L(
                    "Distância em studs em que malhas CSG trocam para um nível de detalhe menor; menor dá mais FPS " +
                    "e deixa o visual mais simples. Está na allowlist oficial.",
                    "Distance in studs at which CSG meshes switch to a lower level of detail; lower gives more FPS " +
                    "and simplifies the visuals. It is on the official allowlist.",
                    "Distancia en studs a la que las mallas CSG cambian a un nivel de detalle menor; menor da más FPS " +
                    "y simplifica lo visual. Está en la allowlist oficial."),
                Locale.L("Em studs: menor = LOD mais simples e mais FPS.",
                    "In studs: lower = simpler LOD and more FPS.",
                    "En studs: menor = LOD más simple y más FPS."));
            AddKnown("CSGLevelOfDetailSwitchingDistanceL12",
                Locale.L(
                    "Distância de troca de LOD CSG para qualidade 1-2. Está na allowlist oficial.",
                    "CSG LOD switching distance for quality 1-2. It is on the official allowlist.",
                    "Distancia de cambio de LOD CSG para calidad 1-2. Está en la allowlist oficial."),
                Locale.L("Em studs.", "In studs.", "En studs."));
            AddKnown("CSGLevelOfDetailSwitchingDistanceL23",
                Locale.L(
                    "Distância de troca de LOD CSG para qualidade 2-3. Está na allowlist oficial.",
                    "CSG LOD switching distance for quality 2-3. It is on the official allowlist.",
                    "Distancia de cambio de LOD CSG para calidad 2-3. Está en la allowlist oficial."),
                Locale.L("Em studs.", "In studs.", "En studs."));
            AddKnown("CSGLevelOfDetailSwitchingDistanceL34",
                Locale.L(
                    "Distância de troca de LOD CSG para qualidade 3-4. Está na allowlist oficial.",
                    "CSG LOD switching distance for quality 3-4. It is on the official allowlist.",
                    "Distancia de cambio de LOD CSG para calidad 3-4. Está en la allowlist oficial."),
                Locale.L("Em studs.", "In studs.", "En studs."));
            AddKnown("FRMMinGrassDistance",
                Locale.L(
                    "Distância mínima em que a grama do terreno aparece. 0 desliga a grama junto com FRMMaxGrassDistance. " +
                    "Está na allowlist oficial.",
                    "Minimum distance at which terrain grass appears. 0 turns grass off together with FRMMaxGrassDistance. " +
                    "It is on the official allowlist.",
                    "Distancia mínima a la que aparece el césped del terreno. 0 desactiva el césped junto con FRMMaxGrassDistance. " +
                    "Está en la allowlist oficial."),
                Locale.L("0 desliga a grama junto com FRMMaxGrassDistance=0.",
                    "0 turns grass off together with FRMMaxGrassDistance=0.",
                    "0 desactiva el césped junto con FRMMaxGrassDistance=0."));
            AddKnown("FRMMaxGrassDistance",
                Locale.L(
                    "Distância máxima em que a grama do terreno aparece. 0 desliga a grama. " +
                    "Está na allowlist oficial.",
                    "Maximum distance at which terrain grass appears. 0 turns grass off. " +
                    "It is on the official allowlist.",
                    "Distancia máxima a la que aparece el césped del terreno. 0 desactiva el césped. " +
                    "Está en la allowlist oficial."),
                Locale.L("0 desliga a grama; combine com FRMMinGrassDistance=0.",
                    "0 turns grass off; combine with FRMMinGrassDistance=0.",
                    "0 desactiva el césped; combínalo con FRMMinGrassDistance=0."));
            AddKnown("GrassMovementReducedMotionFactor",
                Locale.L(
                    "Fator de movimento da grama (0 a 100). 0 para a animação da grama. " +
                    "Está na allowlist oficial.",
                    "Grass movement factor (0 to 100). 0 stops grass animation. " +
                    "It is on the official allowlist.",
                    "Factor de movimiento del césped (0 a 100). 0 detiene la animación del césped. " +
                    "Está en la allowlist oficial."),
                Locale.L("0 a 100; 0 para a animação da grama.", "0 to 100; 0 stops grass animation.",
                    "0 a 100; 0 detiene la animación del césped."));
            AddKnown("DebugSkyGray",
                Locale.L(
                    "Troca o céu por um cinza plano e remove as estrelas; alivia o custo " +
                    "do céu em GPUs fracas. Está na allowlist oficial.",
                    "Replaces the sky with flat gray and removes the stars; it eases " +
                    "the sky cost on weak GPUs. It is on the official allowlist.",
                    "Cambia el cielo por un gris plano y quita las estrellas; alivia el coste " +
                    "del cielo en GPUs débiles. Está en la allowlist oficial."),
                Locale.L("true troca o céu por cinza plano e remove as estrelas.",
                    "true replaces the sky with flat gray and removes the stars.",
                    "true cambia el cielo por gris plano y quita las estrellas."));
            AddKnown("DebugPauseVoxelizer",
                Locale.L(
                    "Pausa a atualização do voxelizer de iluminação; alivia o custo de luz em troca de luzes mais " +
                    "simples. Está na allowlist oficial.",
                    "Pauses lighting voxelizer updates; it eases the lighting cost in exchange for simpler " +
                    "lighting. It is on the official allowlist.",
                    "Pausa la actualización del voxelizer de iluminación; alivia el coste de luz a cambio de luces más " +
                    "simples. Está en la allowlist oficial."),
                Locale.L("true pausa o voxelizer de iluminação (luzes mais simples, mais FPS).",
                    "true pauses the lighting voxelizer (simpler lights, more FPS).",
                    "true pausa el voxelizer de iluminación (luces más simples, más FPS)."));
            AddKnown("TerrainArraySliceSize",
                Locale.L(
                    "Tamanho das fatias de dados do terreno; 0 desligava o detalhe/textura do terreno. Ficou fora da " +
                    "allowlist oficial do Roblox (set/2025), então o cliente atual ignora essa flag.",
                    "Size of terrain data slices; 0 disabled terrain detail/texture. It fell off " +
                    "Roblox's official allowlist (Sep/2025), so the current client ignores this flag.",
                    "Tamaño de las porciones de datos del terreno; 0 desactivaba el detalle/textura del terreno. Quedó fuera de la " +
                    "allowlist oficial de Roblox (sep/2025), así que el cliente actual ignora esta flag."));
            AddKnown("PartTexturePackTable2022",
                Locale.L(
                    "Tabela de texturas de materiais das peças (pacote 2022); vazia removia as texturas do chão/peças. " +
                    "Fora da allowlist oficial atual do Roblox.",
                    "Part material texture table (2022 pack); empty removed the floor/part textures. " +
                    "Outside Roblox's current official allowlist.",
                    "Tabla de texturas de materiales de las piezas (paquete 2022); vacía quitaba las texturas del suelo/piezas. " +
                    "Fuera de la allowlist oficial actual de Roblox."));
            AddKnown("PartTexturePackTablePre2022",
                Locale.L(
                    "Tabela de texturas de materiais das peças (pacote antigo); vazia removia as texturas. " +
                    "Fora da allowlist oficial atual do Roblox.",
                    "Part material texture table (old pack); empty removed the textures. " +
                    "Outside Roblox's current official allowlist.",
                    "Tabla de texturas de materiales de las piezas (paquete antiguo); vacía quitaba las texturas. " +
                    "Fuera de la allowlist oficial actual de Roblox."));
            AddKnown("TerrainMaterialTable2022",
                Locale.L(
                    "Tabela de materiais do terreno (2022); vazia removia a textura do terreno. " +
                    "Fora da allowlist oficial atual do Roblox.",
                    "Terrain material table (2022); empty removed the terrain texture. " +
                    "Outside Roblox's current official allowlist.",
                    "Tabla de materiales del terreno (2022); vacía quitaba la textura del terreno. " +
                    "Fuera de la allowlist oficial actual de Roblox."));
            AddKnown("TerrainMaterialTablePre2022",
                Locale.L(
                    "Tabela de materiais do terreno (antiga); vazia removia a textura do terreno. " +
                    "Fora da allowlist oficial atual do Roblox.",
                    "Terrain material table (old); empty removed the terrain texture. " +
                    "Outside Roblox's current official allowlist.",
                    "Tabla de materiales del terreno (antigua); vacía quitaba la textura del terreno. " +
                    "Fuera de la allowlist oficial actual de Roblox."));
            AddKnown("DebugGraphicsPreferD3D11",
                Locale.L("Pede ao cliente para preferir Direct3D 11 como API gráfica, quando disponível. Está na allowlist oficial.",
                    "Asks the client to prefer Direct3D 11 as the graphics API when available. It is on the official allowlist.",
                    "Pide al cliente que prefiera Direct3D 11 como API gráfica, cuando esté disponible. Está en la allowlist oficial."));
            AddKnown("DebugGraphicsDisableDirect3D11",
                Locale.L("Desliga o Direct3D 11 no cliente (true desliga). Não está na allowlist do arquivo; se adicionada, é aplicada na memória do jogo aberto.",
                    "Disables Direct3D 11 in the client (true disables it). It is not on the file allowlist; if added, it is applied to the running game's memory.",
                    "Desactiva Direct3D 11 en el cliente (true lo desactiva). No está en la allowlist del archivo; si se agrega, se aplica a la memoria del juego abierto."));
            AddKnown("DisableDPIScale",
                Locale.L("Desliga a escala de DPI da interface (o HUD fica em pixels nativos). Está na allowlist oficial.",
                    "Disables UI DPI scaling (the HUD renders at native pixels). It is on the official allowlist.",
                    "Desactiva la escala DPI de la interfaz (el HUD se dibuja en píxeles nativos). Está en la allowlist oficial."));
            AddKnown("DebugGraphicsPreferVulkan",
                Locale.L("Pede ao cliente para preferir Vulkan como API gráfica, quando disponível. Se adicionada, é aplicada na memória do jogo aberto.",
                    "Asks the client to prefer Vulkan as the graphics API when available. If added, it is applied to the running game's memory.",
                    "Pide al cliente que prefiera Vulkan como API gráfica, cuando esté disponible. Si se agrega, se aplica a la memoria del juego abierto."));
            AddKnown("DebugGraphicsPreferOpenGL",
                Locale.L("Pede ao cliente para preferir OpenGL como API gráfica, quando disponível. Se adicionada, é aplicada na memória do jogo aberto.",
                    "Asks the client to prefer OpenGL as the graphics API when available. If added, it is applied to the running game's memory.",
                    "Pide al cliente que prefiera OpenGL como API gráfica, cuando esté disponible. Si se agrega, se aplica a la memoria del juego abierto."));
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
                return Locale.L(
                    "Oi! Sou a IA do BRstrap. Explico o que uma flag faz, procuro no catálogo e leio o " +
                    "estado do app para ajudar a resolver problemas.\n\n" +
                    "• envie o nome de uma flag, ex.: DFIntDebugFRMQualityLevelOverride\n" +
                    "• depois pergunte \"qual o tipo?\" ou \"qual valor usar?\" que eu continuo na mesma flag\n" +
                    "• pergunte \"minhas flags\", \"diagnóstico completo\" ou \"auto-reapply\" para ver o estado atual\n" +
                    "• descreva o problema, ex.: \"minhas flags não estão aplicando\" ou \"o framecap não mudou\"\n\n" +
                    "Se você errar a grafia de uma flag, eu sugiro nomes parecidos do catálogo. " +
                    "Funciono offline com a base local e com o estado do app; nada sai do seu PC.",
                    "Hi! I'm the BRstrap AI. I explain what a flag does, search the catalog and read the app " +
                    "state to help troubleshoot.\n\n" +
                    "• send a flag name, e.g. DFIntDebugFRMQualityLevelOverride\n" +
                    "• then ask \"what type?\" or \"what value should I use?\" and I keep the same flag in context\n" +
                    "• ask \"my flags\", \"full diagnostic\" or \"auto-reapply\" to see the current state\n" +
                    "• describe the issue, e.g. \"my flags aren't applying\" or \"the framecap didn't change\"\n\n" +
                    "If you misspell a flag, I suggest similar names from the catalog. " +
                    "I work offline with the local knowledge base and the app state; nothing leaves your PC.",
                    "¡Hola! Soy la IA de BRstrap. Explico qué hace una flag, busco en el catálogo y leo el " +
                    "estado de la app para ayudar a resolver problemas.\n\n" +
                    "• envía el nombre de una flag, p. ej. DFIntDebugFRMQualityLevelOverride\n" +
                    "• luego pregunta \"¿qué tipo?\" o \"¿qué valor usar?\" y sigo con la misma flag\n" +
                    "• pregunta \"mis flags\", \"diagnóstico completo\" o \"auto-reapply\" para ver el estado actual\n" +
                    "• describe el problema, p. ej. \"mis flags no se están aplicando\" o \"el framecap no cambió\"\n\n" +
                    "Si te equivocas al escribir una flag, sugiero nombres parecidos del catálogo. " +
                    "Funciono sin conexión con la base local y el estado de la app; nada sale de tu PC.");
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
            s.RobloxLowRes = _state.Settings.RobloxLowRes;
            s.RobloxLowResResolution = PerformanceDisplay.NormalizeResolution(
                _state.Settings.RobloxLowResResolution);
            s.AutoReapply = _state.Settings.AutoReapply;
            s.AutoApplyOnLaunch = _state.Settings.AutoApplyOnLaunch;
            s.IntervalSeconds = _state.Settings.IntervalSeconds;
            ReadXmlCap(s);
            s.MemoryRunning = _state.MemoryRunning;
            s.MemoryApplied = _state.MemoryApplied;
            s.MemoryTotal = _state.MemoryTotal;
            s.BackupCount = CountBackups();
            s.JournalPresent = File.Exists(ClientSettings.JournalPath);
            s.LastApply = _state.LastApplyText ?? Locale.L("nunca", "never", "nunca");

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
                s.Checks.Add(new AssistantCheck("ROBLOX",
                    Locale.L("não instalado", "not installed", "no instalado"),
                    Locale.L("Instale o Roblox para o BRstrap localizar o cliente.",
                        "Install Roblox so BRstrap can locate the client.",
                        "Instala Roblox para que BRstrap localice el cliente."),
                    AssistantTone.Bad));
            else if (s.RobloxRunning > 0)
                s.Checks.Add(new AssistantCheck("ROBLOX",
                    Locale.L("rodando", "running", "en ejecución"),
                    "build " + s.InstalledVersion, AssistantTone.Ok));
            else
                s.Checks.Add(new AssistantCheck("ROBLOX",
                    Locale.L("parado", "stopped", "detenido"),
                    "build " + s.InstalledVersion + Locale.L(" · a memória entra quando abrir",
                        " · memory kicks in when it opens", " · la memoria entra al abrirlo"),
                    AssistantTone.Info));

            if (s.PreferredMissing)
                s.Checks.Add(new AssistantCheck(
                    Locale.L("VERSÃO PREFERIDA", "PREFERRED VERSION", "VERSIÓN PREFERIDA"),
                    Locale.L("ausente", "missing", "ausente"),
                    s.PreferredVersion + Locale.L(
                        " não está instalada; usando a mais recente. Escolha outra em Configurações.",
                        " is not installed; using the latest. Pick another one in Settings.",
                        " no está instalada; usando la más reciente. Elige otra en Configuración."),
                    AssistantTone.Warn));

            // Offsets cache
            if (!s.OffsetsCacheExists)
                s.Checks.Add(new AssistantCheck("OFFSETS",
                    Locale.L("sem cache", "no cache", "sin caché"),
                    Locale.L("A primeira aplicação cria o offsets.json a partir do build instalado.",
                        "The first apply creates offsets.json from the installed build.",
                        "La primera aplicación crea offsets.json a partir del build instalado."),
                    AssistantTone.Warn));
            else if (s.OffsetsVersion.Length == 0)
                s.Checks.Add(new AssistantCheck("OFFSETS",
                    Locale.L("cache ilegível", "unreadable cache", "caché ilegible"),
                    Locale.L("Use Configurações > Corrigir offsets; a próxima aplicação recria o cache.",
                        "Use Settings > Fix offsets; the next apply rebuilds the cache.",
                        "Usa Configuración > Corregir offsets; la próxima aplicación recrea la caché."),
                    AssistantTone.Bad));
            else if (s.RobloxInstalled && !SameVersion(s.InstalledVersion, s.OffsetsVersion))
                s.Checks.Add(new AssistantCheck("OFFSETS",
                    Locale.L("desatualizado", "outdated", "desactualizado"),
                    Locale.L("Cache de ", "Cache for ", "Caché de ") + s.OffsetsVersion +
                    Locale.L(" e build ", " and build ", " y build ") + s.InstalledVersion +
                    Locale.L(". Use Configurações > Corrigir offsets.",
                        ". Use Settings > Fix offsets.",
                        ". Usa Configuración > Corregir offsets."), AssistantTone.Warn));
            else if (s.RobloxInstalled)
                s.Checks.Add(new AssistantCheck("OFFSETS",
                    Locale.L("compatível", "compatible", "compatible"),
                    s.OffsetsVersion, AssistantTone.Ok));
            else
                s.Checks.Add(new AssistantCheck("OFFSETS",
                    Locale.L("em cache", "cached", "en caché"),
                    s.OffsetsText(), AssistantTone.Info));

            // Flags set
            if (s.SavedFlags == 0 && s.FrameCap == 0 && !s.Optimize)
            {
                s.Checks.Add(new AssistantCheck("FLAGS",
                    Locale.L("nenhuma flag", "no flags", "ninguna flag"),
                    Locale.L("Adicione flags em FastFlags ou defina um framecap em Início.",
                        "Add flags in FastFlags or set a framecap on Home.",
                        "Añade flags en FastFlags o define un framecap en Inicio."),
                    AssistantTone.Warn));
            }
            else if (s.EnabledFlags == 0 && s.FrameCap == 0 && !s.Optimize)
            {
                s.Checks.Add(new AssistantCheck("FLAGS",
                    Locale.L("0 ativas", "0 active", "0 activas"),
                    string.Format(CultureInfo.InvariantCulture,
                        Locale.L("{0} salvas, mas nenhuma marcada como ativa.",
                            "{0} saved, but none marked as active.",
                            "{0} guardadas, pero ninguna marcada como activa."),
                        s.SavedFlags),
                    AssistantTone.Warn));
            }
            else
            {
                string hint = s.ActivePreset.Length > 0
                    ? Locale.L("preset ativo: ", "active preset: ", "preset activo: ") + s.ActivePreset
                    : string.Empty;
                s.Checks.Add(new AssistantCheck("FLAGS",
                    string.Format(CultureInfo.InvariantCulture,
                        Locale.L("{0} salvas · {1} ativas", "{0} saved · {1} active", "{0} guardadas · {1} activas"),
                        s.SavedFlags, s.EnabledFlags),
                    hint, AssistantTone.Ok));
            }

            // Modes
            string modes = "framecap " + (s.FrameCap > 0
                ? s.FrameCap.ToString(CultureInfo.InvariantCulture)
                : "0") + " · presets " + (s.PresetOnly ? "ON" : "OFF") +
                Locale.L(" · desempenho ", " · performance ", " · rendimiento ") + (s.Optimize ? "ON" : "OFF");
            if (s.PresetOnly && s.Presets == 0)
                s.Checks.Add(new AssistantCheck(Locale.L("MODOS", "MODES", "MODOS"), modes,
                    Locale.L("Modo presets ligado sem nenhum preset salvo: nenhuma flag de preset será aplicada (o framecap da Home continua livre). Desligue em Configurações.",
                        "Preset mode is on with no saved presets: no preset flag will be applied (the Home framecap stays free). Turn it off in Settings.",
                        "Modo presets activado sin ningún preset guardado: no se aplicará ninguna flag de preset (el framecap de Inicio sigue libre). Desactívalo en Configuración."),
                    AssistantTone.Bad));
            else if (s.PresetOnly)
                s.Checks.Add(new AssistantCheck(Locale.L("MODOS", "MODES", "MODOS"), modes,
                    Locale.L("O modo presets só aplica flags presentes em presets salvos e bloqueia edição e importação em FastFlags; o framecap da Home continua livre.",
                        "Preset mode only applies flags present in saved presets and blocks editing and importing in FastFlags; the Home framecap stays free.",
                        "El modo presets solo aplica flags presentes en presets guardados y bloquea la edición e importación en FastFlags; el framecap de Inicio sigue libre."),
                    AssistantTone.Info));
            else if (s.Optimize)
                s.Checks.Add(new AssistantCheck(Locale.L("MODOS", "MODES", "MODOS"), modes,
                    Locale.L("O Modo Desempenho não usa FastFlags: define qualidade gráfica mínima e tela cheia (ou baixa resolução ampliada para cobrir a tela inteira, opcional) no Roblox e aplica ajustes de SO/processo (prioridade, timer 1 ms, plano de energia, GPU, Game Mode, DVR/Game Bar), tudo reversível.",
                        "Performance Mode does not use FastFlags: it sets minimum graphics quality and fullscreen (or low resolution scaled up to cover the whole screen, optional) in Roblox and applies OS/process tweaks (priority, 1 ms timer, power plan, GPU, Game Mode, DVR/Game Bar), all reversible.",
                        "El Modo Rendimiento no usa FastFlags: define calidad gráfica mínima y pantalla completa (o baja resolución ampliada para cubrir toda la pantalla, opcional) en Roblox y aplica ajustes de SO/proceso (prioridad, temporizador 1 ms, plan de energía, GPU, Modo Juego, DVR/Game Bar), todo reversible."),
                    AssistantTone.Info));
            else
                s.Checks.Add(new AssistantCheck(Locale.L("MODOS", "MODES", "MODOS"), modes, string.Empty, AssistantTone.Info));

            if (s.FrameCap > 0 && s.XmlCapKnown && s.XmlFrameCap != s.FrameCap)
                s.Checks.Add(new AssistantCheck("FRAMECAP",
                    Locale.L("XML com ", "XML at ", "XML con ") + s.XmlFrameCap.ToString(CultureInfo.InvariantCulture) +
                    Locale.L(" · salvo ", " · saved ", " · guardado ") + s.FrameCap.ToString(CultureInfo.InvariantCulture),
                    Locale.L("O XML será regravado ao aplicar; reinicie o Roblox para o novo teto valer.",
                        "The XML is rewritten on apply; restart Roblox for the new cap to take effect.",
                        "El XML se reescribirá al aplicar; reinicia Roblox para que el nuevo límite surta efecto."),
                    AssistantTone.Warn));

            // Memory apply
            if (s.RobloxRunning > 0)
            {
                if (s.MemoryTotal > 0 && s.MemoryApplied >= s.MemoryTotal && s.MemoryApplied > 0)
                    s.Checks.Add(new AssistantCheck(Locale.L("MEMÓRIA", "MEMORY", "MEMORIA"),
                        s.MemoryApplied + "/" + s.MemoryTotal + Locale.L(" na memória", " in memory", " en memoria"),
                    Locale.L("aplicação direta em andamento", "direct apply in progress", "aplicación directa en curso"),
                    AssistantTone.Ok));
                else if (s.MemoryTotal > 0 && s.MemoryApplied < s.MemoryTotal)
                    s.Checks.Add(new AssistantCheck(Locale.L("MEMÓRIA", "MEMORY", "MEMORIA"),
                        s.MemoryApplied + "/" + s.MemoryTotal + Locale.L(" na memória", " in memory", " en memoria"),
                        Locale.L("Algumas flags não entraram; veja Logs (WARN) e reabra o Roblox com o BRstrap aberto.",
                            "Some flags did not go in; check Logs (WARN) and reopen Roblox with BRstrap open.",
                            "Algunas flags no entraron; mira Logs (WARN) y vuelve a abrir Roblox con BRstrap abierto."),
                        AssistantTone.Warn));
                else
                    s.Checks.Add(new AssistantCheck(Locale.L("MEMÓRIA", "MEMORY", "MEMORIA"),
                        Locale.L("aguardando sincronizar", "waiting to sync", "esperando sincronizar"),
                    Locale.L("O Roblox está aberto; a aplicação sincroniza em instantes. Se persistir, reabra o Roblox.",
                        "Roblox is open; apply syncs in a moment. If it persists, reopen Roblox.",
                        "Roblox está abierto; la aplicación se sincroniza en instantes. Si persiste, vuelve a abrir Roblox."),
                        AssistantTone.Warn));
            }
            else
            {
                s.Checks.Add(new AssistantCheck(Locale.L("MEMÓRIA", "MEMORY", "MEMORIA"),
                    Locale.L("Roblox fechado", "Roblox closed", "Roblox cerrado"),
                    Locale.L("A aplicação em memória entra quando o cliente abrir.",
                        "The memory apply kicks in when the client opens.",
                        "La aplicación en memoria entra cuando se abra el cliente."), AssistantTone.Info));
            }

            // Backups
            s.Checks.Add(new AssistantCheck("BACKUPS",
                s.BackupCount == 0
                    ? Locale.L("nenhum ainda", "none yet", "ninguno aún")
                    : string.Format(CultureInfo.InvariantCulture,
                        Locale.L("{0} salvo(s)", "{0} saved", "{0} guardado(s)"), s.BackupCount),
                s.BackupCount == 0
                    ? Locale.L("Um backup é criado antes de cada gravação.",
                        "A backup is created before each write.",
                        "Se crea un backup antes de cada escritura.")
                    : Locale.L("Salvar um backup agora fica em Configurações > BACKUP (a interface não restaura backups).",
                        "Saving a backup now lives in Settings > BACKUP (the interface does not restore backups).",
                        "Guardar una copia ahora está en Configuración > BACKUP (la interfaz no restaura copias)."),
                s.BackupCount == 0 ? AssistantTone.Info : AssistantTone.Ok));

            // Logs
            if (s.WarnLogs > 0)
                s.Checks.Add(new AssistantCheck("LOG",
                    string.Format(CultureInfo.InvariantCulture,
                        Locale.L("{0} aviso(s) na sessão", "{0} warning(s) this session", "{0} aviso(s) en la sesión"),
                        s.WarnLogs),
                    s.RecentWarnings.Count > 0
                        ? Truncate(s.RecentWarnings[0], 120)
                        : Locale.L("Veja a página Logs.", "See the Logs page.", "Mira la página Logs."),
                    AssistantTone.Warn));
            else
                s.Checks.Add(new AssistantCheck("LOG",
                    Locale.L("sem avisos na sessão", "no warnings this session", "sin avisos en la sesión"),
                    string.Empty, AssistantTone.Ok));
        }

        // ---------- local answers ----------

        public void ResetContext()
        {
            _lastFlag = string.Empty;
        }

        public string AnswerLocal(string question)
        {
            EnsureKnownLanguage();
            string q = (question ?? string.Empty).Trim();
            if (q.Length == 0)
                return Locale.L("Digite uma pergunta ou o nome de uma flag.",
                    "Type a question or a flag name.",
                    "Escribe una pregunta o el nombre de una flag.");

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

            return Locale.L(
                "Não entendi exatamente o que você quer saber. Posso:\n" +
                "• explicar uma flag — envie o nome, ex.: DFIntDebugFRMQualityLevelOverride;\n" +
                "• procurar flags por assunto — ex.: \"flags de sombra\";\n" +
                "• diagnosticar o BRstrap — pergunte \"diagnóstico completo\" ou \"minhas flags não aplicam\".\n\n" +
                "O painel Estado agora, ao lado, mostra a situação do app em tempo real.",
                "I didn't quite understand what you want to know. I can:\n" +
                "• explain a flag — send its name, e.g. DFIntDebugFRMQualityLevelOverride;\n" +
                "• search flags by topic — e.g. \"shadow flags\";\n" +
                "• diagnose BRstrap — ask \"full diagnostic\" or \"my flags aren't applying\".\n\n" +
                "The Current state panel next to the chat shows the live app status.",
                "No entendí exactamente lo que quieres saber. Puedo:\n" +
                "• explicar una flag — envía el nombre, p. ej. DFIntDebugFRMQualityLevelOverride;\n" +
                "• buscar flags por tema — p. ej. \"flags de sombra\";\n" +
                "• diagnosticar BRstrap — pregunta \"diagnóstico completo\" o \"mis flags no se aplican\".\n\n" +
                "El panel Estado actual, al lado, muestra la situación de la app en tiempo real.");
        }

        private string InstallAnswer()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Instalar e atualizar o BRstrap",
                "Install and update BRstrap", "Instalar y actualizar BRstrap"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "• O instalador é o BRstrap-Setup-3.0.exe (na pasta BRStrap-normal ou em dist).",
                "• The installer is BRstrap-Setup-3.0.exe (in the BRStrap-normal folder or in dist).",
                "• El instalador es BRstrap-Setup-3.0.exe (en la carpeta BRStrap-normal o en dist)."));
            sb.AppendLine(Locale.L(
                "• Abra o instalador: ele mostra a versão instalada, o destino " +
                "(%LOCALAPPDATA%\\Programs\\BRStrap) e as opções de atalho.",
                "• Open the installer: it shows the installed version, the destination " +
                "(%LOCALAPPDATA%\\Programs\\BRStrap) and the shortcut options.",
                "• Abre el instalador: muestra la versión instalada, el destino " +
                "(%LOCALAPPDATA%\\Programs\\BRStrap) y las opciones de acceso directo."));
            sb.AppendLine(Locale.L(
                "• Escolha criar atalho no Menu Iniciar, na Área de Trabalho e se quer abrir o " +
                "BRstrap ao terminar.",
                "• Choose whether to create shortcuts on the Start Menu and Desktop and whether to open " +
                "BRstrap when done.",
                "• Elige si quieres crear accesos directos en el Menú Inicio y en el Escritorio y si quieres abrir " +
                "BRstrap al terminar."));
            sb.AppendLine(Locale.L(
                "• Clique em Instalar agora (ou Reinstalar). Não precisa de administrador; suas " +
                "configurações, backups e logs em %LOCALAPPDATA%\\BRStrap são mantidos.",
                "• Click Install now (or Reinstall). No administrator is required; your " +
                "settings, backups and logs in %LOCALAPPDATA%\\BRStrap are kept.",
                "• Haz clic en Instalar ahora (o Reinstalar). No necesitas administrador; tus " +
                "ajustes, copias de seguridad y registros en %LOCALAPPDATA%\\BRStrap se conservan."));
            sb.AppendLine(Locale.L(
                "• Para remover, use Desinstalar no mesmo instalador; ele pergunta se você quer " +
                "apagar também os dados.",
                "• To remove it, use Uninstall in the same installer; it asks whether you also want " +
                "to delete the data.",
                "• Para quitarlo, usa Desinstalar en el mismo instalador; pregunta si también quieres " +
                "borrar los datos."));
            sb.AppendLine();
            sb.Append(Locale.L(
                "Se você já tem o app aberto, feche-o antes de reinstalar: o instalador também fecha " +
                "sozinho, mas fechar pela janela garante a limpeza das flags.",
                "If the app is already open, close it before reinstalling: the installer also closes " +
                "it automatically, but closing it from the window ensures the flags are cleaned up.",
                "Si ya tienes la app abierta, ciérrala antes de reinstalar: el instalador también la cierra " +
                "solo, pero cerrarla desde la ventana garantiza la limpieza de las flags."));
            return sb.ToString();
        }

        private string AnswerTopic(string norm, AssistantSnapshot s)
        {
            if (ContainsAny(norm, "diagnostico", "checar tudo", "ver estado", "como esta o app",
                    "o que esta errado", "estado completo", "estado atual",
                    "diagnostic", "full check", "check everything", "check status", "app status",
                    "estado completo", "comprobar estado", "revision completa", "revisión completa"))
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

            if (ContainsAny(norm, "preset", "presets", "somente leitura", "bloquead",
                    "read only", "readonly", "solo lectura"))
                return PresetAnswer(s);

            if (!ContainsAny(norm, "desinstal", "uninstall") &&
                ContainsAny(norm, "instalador", "instalar o brstrap", "instalar brstrap",
                    "como instalar o brstrap", "como instalar brstrap", "reinstalar",
                    "instalacao do brstrap", "installer", "install brstrap", "how to install",
                    "instalar brstrap", "reinstalar brstrap"))
                return InstallAnswer();

            if (ContainsAny(norm, "desinstal", "remover o brstrap", "remover brstrap",
                    "apagar o brstrap", "apagar brstrap", "tirar o brstrap",
                    "uninstall", "desinstalar", "como desinstalar"))
                return UninstallAnswer(s);

            if (ContainsAny(norm, "nao abre", "nao inicia", "nao esta abrindo", "nao quer abrir",
                    "roblox fecha", "fecha sozinho", "crash", "erro ao abrir", "falha ao abrir",
                    "won't open", "wont open", "not opening", "not launching", "crashes",
                    "crashing", "no abre", "no inicia", "roblox se cierra"))
                return LaunchAnswer(s);

            if (ContainsAny(norm, "como abrir", "como iniciar", "abrir roblox", "abrir o roblox",
                    "iniciar roblox", "iniciar o roblox", "abrir pelo brstrap", "abrir o jogo",
                    "jogar pelo brstrap", "open roblox", "launch roblox", "open the game",
                    "launch the game", "abrir el juego", "abrir roblox"))
                return OpenRobloxAnswer(s);

            if (ContainsAny(norm, "nao aplica", "nao aplicam", "nao aplicou", "nao aplicando",
                    "nao esta aplicando", "sem efeito", "0 flags",
                    "zero flags", "not applying", "not working", "not being applied",
                    "no aplica", "no se aplica", "no se aplican", "no funcionan", "sin efecto") ||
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

            if (ContainsAny(norm, "erro", "aviso", "warn", "historico", "error", "errors", "warning",
                    "warnings", "history", "historial", "advertencia", "advertencias") ||
                ContainsWord(norm, "log", "logs"))
                return LogsAnswer(s);

            if (ContainsAny(norm, "atualiza", "update", "nova versao", "release", "github",
                    "actualizacion", "actualizar", "nueva version"))
                return UpdateAnswer(s);

            if (ContainsAny(norm, "monitor", "seguranca", "seguro", "banimento", "detect", "risco",
                    "security", "safe", "risk", "seguridad", "riesgo", "deteccion") ||
                ContainsWord(norm, "ban", "bans", "banido", "banida"))
                return MonitorAnswer(s);

            if (ContainsAny(norm, "fechar", "fechou", "limpa", "limpou", "sumiram", "sumiu",
                    "saiu", "encerrar", "restaura", "clean", "clear", "cerrar", "limpiar"))
                return CleanupAnswer(s);

            if (ContainsAny(norm, "fundo", "customiza", "vidro", "glass", "layout",
                    "vertical", "horizontal", "background", "theme", "appearance",
                    "apariencia", "personalizacion") ||
                ContainsWord(norm, "cor", "cores", "tema", "temas", "color", "colors"))
                return CustomizationAnswer(s);

            if (ContainsAny(norm, "onde fica", "onde ficam", "onde encontro", "pasta", "caminho",
                    "diretorio", "arquivo", "configuracoes ficam", "dados ficam",
                    "dados do brstrap", "salvo em", "salvos em", "fica salvo", "ficam salvos",
                    "local dos dados", "where is", "where are", "folder", "path",
                    "donde esta", "donde estan", "carpeta", "ruta"))
                return PathsAnswer(s);

            if (ContainsAny(norm, "obrigad", "valeu", "vlw", "thanks", "thank", "obg", "brigad",
                    "agradec", "gracias", "thx"))
                return Locale.L("De nada! Se precisar, envie o nome de uma flag ou descreva o problema do BRstrap.",
                    "You're welcome! If you need anything, send a flag name or describe the BRstrap issue.",
                    "¡De nada! Si lo necesitas, envía el nombre de una flag o describe el problema de BRstrap.");

            if (ContainsAny(norm, "o que e", "o que sao", "fastflag", "fastflags",
                    "como funciona o brstrap", "como usar", "como aplica", "ajuda", "help",
                    "what are", "what is", "how does", "how to use", "que son", "que es",
                    "como funciona", "ayuda"))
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
                "valor dela", "valor dele", "what type", "which type", "what value", "default value",
                "que tipo", "que valor", "valor por defecto", "cual es el tipo", "cual es el valor");
        }

        private static bool LooksLikeFlagFollowUp(string norm)
        {
            if (ContainsAny(norm, "essa flag", "esta flag", "a flag", "dela", "dele", "desse",
                    "dessa", "nele", "nela", "this flag", "that flag", "the flag", "its ",
                    "esa flag", "la flag", "de ella"))
                return true;
            string t = norm.Trim();
            if (ContainsAny(t, "qual o valor", "qual valor", "qual o tipo", "qual tipo",
                    "que valor", "que tipo", "valor padrao", "valor dela", "tipo dela",
                    "e o tipo", "e o valor", "e a descricao", "e o que faz", "e como usa",
                    "e como usar", "como adiciono", "onde adiciono", "posso usar",
                    "what type", "what value", "which type", "which value", "default value",
                    "que tipo", "que valor", "valor por defecto", "como agrego", "como anadir"))
                return true;
            if (t.Length <= 32 &&
                (t.StartsWith("e o ", StringComparison.Ordinal) ||
                 t.StartsWith("e a ", StringComparison.Ordinal) ||
                 t.StartsWith("e qual", StringComparison.Ordinal) ||
                 t.StartsWith("e como", StringComparison.Ordinal) ||
                 t.StartsWith("what ", StringComparison.Ordinal) ||
                 t.StartsWith("how do i ", StringComparison.Ordinal) ||
                 t.StartsWith("how to ", StringComparison.Ordinal) ||
                 t.StartsWith("how can i ", StringComparison.Ordinal) ||
                 t.StartsWith("que ", StringComparison.Ordinal) ||
                 t.StartsWith("como ", StringComparison.Ordinal) ||
                 t.StartsWith("cual ", StringComparison.Ordinal)))
                return true;
            return false;
        }

        private string FollowUpAnswer(string norm, string token)
        {
            bool asksType = ContainsAny(norm, "tipo", "bool", "boolean", "int", "string",
                "numero", "decimal", "double", "type", "kind", "number", "text");
            bool asksValue = ContainsAny(norm, "valor", "valores", "quanto", "padrao",
                "coloco", "que numero", "numero usar", "valor usar",
                "value", "default", "how much", "recommended");
            if (asksType && !asksValue) return FlagTypeAnswer(token);
            if (asksValue) return FlagValueAnswer(token);

            if (ContainsAny(norm, "como uso", "como usar", "como adiciono", "onde adiciono",
                    "como configuro", "como aplico", "how do i use", "how to use",
                    "how do i add", "how to add", "how to set", "como agrego", "como usar",
                    "como anadir", "como configuro"))
                return ExplainFlag(token);

            if (ContainsAny(norm, "o que faz", "explica", "explicar", "significa",
                    "como funciona", "descricao", "para que serve", "serve para",
                    "essa flag", "esta flag", "o que e", "what does", "what do", "what is",
                    "explain", "describe", "que hace", "que es", "explica", "para que sirve",
                    "como funciona"))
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
            sb.AppendLine("Flag: " + full + " · " + Locale.L("tipo", "type", "tipo"));
            sb.AppendLine();
            if (prefix.Length > 0)
            {
                string family = prefix.StartsWith("DF", StringComparison.OrdinalIgnoreCase)
                    ? Locale.L("DF (variante dinâmica)", "DF (dynamic variant)", "DF (variante dinámica)")
                    : Locale.L("F (padrão)", "F (standard)", "F (estándar)");
                sb.AppendLine(Locale.L("Tipo: ", "Type: ", "Tipo: ") + TypeDisplay(type) +
                    Locale.L(" · prefixo ", " · prefix ", " · prefijo ") + prefix +
                    Locale.L(" (família ", " (family ", " (familia ") + family + ").");
            }
            else
            {
                sb.AppendLine(Locale.L("Tipo: ", "Type: ", "Tipo: ") + TypeDisplay(type) +
                    Locale.L(" (sem prefixo F/DF no nome; dá para ajustar o tipo no editor de flags).",
                        " (no F/DF prefix in the name; you can adjust the type in the flags editor).",
                        " (sin prefijo F/DF en el nombre; puedes ajustar el tipo en el editor de flags)."));
            }
            sb.AppendLine(Locale.L("Significa: ", "Meaning: ", "Significa: ") + TypeMeaning(type) + ".");
            sb.AppendLine(Locale.L("Catálogo: ", "Catalog: ", "Catálogo: ") + (info != null
                ? Locale.L("encontrada · RVA 0x", "found · RVA 0x", "encontrada · RVA 0x") +
                  info.Offset.ToString("X", CultureInfo.InvariantCulture)
                : Locale.L("não está no offsets.json", "not in offsets.json", "no está en offsets.json")));
            sb.AppendLine(Locale.L("Sua lista: ", "Your list: ", "Tu lista: ") + (entry != null
                ? (entry.Include
                    ? Locale.L("ativa", "active", "activa")
                    : Locale.L("salva, mas desmarcada", "saved, but unchecked", "guardada, pero desmarcada")) +
                  Locale.L(" · tipo ", " · type ", " · tipo ") + entry.TypeLabel +
                  Locale.L(" · valor \"", " · value \"", " · valor \"") + entry.Value + "\""
                : Locale.L("não adicionada", "not added", "no añadida")));
            sb.AppendLine();
            sb.Append(Locale.L(
                "Para o valor sugerido, pergunte \"qual valor usar?\". Para adicionar, use a aba FastFlags com o tipo ",
                "For the suggested value, ask \"what value should I use?\". To add it, use the FastFlags tab with type ",
                "Para el valor sugerido, pregunta \"¿qué valor usar?\". Para añadirla, usa la pestaña FastFlags con el tipo ") +
                TypeDisplay(type) + ".");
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
            sb.AppendLine("Flag: " + full + " · " + Locale.L("valor", "value", "valor"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Tipo: ", "Type: ", "Tipo: ") + TypeDisplay(type) + " (" + TypeMeaning(type) + ").");
            if (!string.IsNullOrEmpty(hint))
                sb.AppendLine(Locale.L("Valor sugerido: ", "Suggested value: ", "Valor sugerido: ") + hint);
            else if (type == "bool")
                sb.AppendLine(Locale.L(
                    "Valor: true ou false. O offsets.json não guarda o padrão oficial; teste uma mudança por vez.",
                    "Value: true or false. offsets.json does not store the official default; test one change at a time.",
                    "Valor: true o false. offsets.json no guarda el valor predeterminado oficial; prueba un cambio a la vez."));
            else if (type == "int")
                sb.AppendLine(Locale.L(
                    "Valor: número inteiro. Comece com um valor conhecido (ex.: 0, 1 ou o do preset) e teste uma mudança por vez.",
                    "Value: whole number. Start with a known value (e.g. 0, 1 or the preset value) and test one change at a time.",
                    "Valor: número entero. Empieza con un valor conocido (ej.: 0, 1 o el del preset) y prueba un cambio a la vez."));
            else if (type == "string")
                sb.AppendLine(Locale.L(
                    "Valor: texto (digite o conteúdo exatamente como a flag espera).",
                    "Value: text (type the content exactly as the flag expects).",
                    "Valor: texto (escribe el contenido exactamente como la flag lo espera)."));
            else
                sb.AppendLine(Locale.L(
                    "Valor: número decimal (use ponto como separador, ex.: 0.5).",
                    "Value: decimal number (use a dot as separator, e.g. 0.5).",
                    "Valor: número decimal (usa el punto como separador, ej.: 0.5)."));
            if (entry != null)
                sb.AppendLine(Locale.L("Sua lista: ", "Your list: ", "Tu lista: ") +
                    (entry.Include
                        ? Locale.L("ativa", "active", "activa")
                        : Locale.L("salva, mas desmarcada", "saved, but unchecked", "guardada, pero desmarcada")) +
                    Locale.L(" com valor \"", " with value \"", " con valor \"") + entry.Value + "\" (" +
                    entry.TypeLabel + "). " +
                    Locale.L("Edite na aba FastFlags.", "Edit it in the FastFlags tab.", "Edítala en la pestaña FastFlags."));
            else
                sb.AppendLine(Locale.L(
                    "Sua lista: não adicionada. Adicione em FastFlags com o valor escolhido, marque como ativa e use Aplicar no Roblox.",
                    "Your list: not added. Add it in FastFlags with the chosen value, check it as active and use Apply to Roblox.",
                    "Tu lista: no añadida. Añádela en FastFlags con el valor elegido, márcala como activa y usa Aplicar en Roblox."));
            if (known != null)
            {
                sb.AppendLine();
                sb.AppendLine(Locale.L("Contexto: ", "Context: ", "Contexto: ") + known);
            }
            sb.AppendLine();
            sb.Append(Locale.L(
                "O offsets.json guarda só nome e RVA, sem valor padrão oficial; teste uma flag por vez e veja se o efeito aparece no jogo.",
                "offsets.json stores only the name and RVA, with no official default value; test one flag at a time and see if the effect shows up in the game.",
                "offsets.json guarda solo el nombre y el RVA, sin valor predeterminado oficial; prueba una flag a la vez y observa si el efecto aparece en el juego."));
            return sb.ToString();
        }

        private static string TypeMeaning(string type)
        {
            if (type == "bool") return Locale.L("true ou false (booleano)", "true or false (boolean)", "true o false (booleano)");
            if (type == "int") return Locale.L("número inteiro", "whole number", "número entero");
            if (type == "string") return Locale.L("texto", "text", "texto");
            if (type == "número") return Locale.L("número com casas decimais", "number with decimals",
                "número con decimales");
            return type;
        }

        // Display label for the internal type keys (used by DefaultForType).
        private static string TypeDisplay(string type)
        {
            if (type == "bool") return "bool";
            if (type == "int") return "int";
            if (type == "string") return "string";
            if (type == "número") return Locale.L("número decimal", "decimal number", "número decimal");
            return type;
        }

        private string SearchMissAnswer()
        {
            return Locale.L("Não encontrei flags no catálogo para essa busca.\n\n",
                "I could not find any flags in the catalog for that search.\n\n",
                "No encontré flags en el catálogo para esa búsqueda.\n\n") +
                Locale.L("Tente um termo em inglês (ex.: shadow, quality, texture, fps, camera, sound) ou " +
                "envie o nome de uma flag, como DFIntDebugFRMQualityLevelOverride.",
                "Try an English term (e.g. shadow, quality, texture, fps, camera, sound) or " +
                "send a flag name, such as DFIntDebugFRMQualityLevelOverride.",
                "Prueba con un término en inglés (ej.: shadow, quality, texture, fps, camera, sound) o " +
                "envía el nombre de una flag, como DFIntDebugFRMQualityLevelOverride.");
        }

        private string FlagsStatusAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Suas flags agora", "Your flags right now", "Tus flags ahora"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(s.EnabledFlags + " ativa(s) de " + s.SavedFlags + " salva(s)",
                    s.EnabledFlags + " active of " + s.SavedFlags + " saved",
                    s.EnabledFlags + " activa(s) de " + s.SavedFlags + " guardada(s)") +
                (s.ActivePreset.Length > 0
                    ? Locale.L(" · preset ativo: ", " · active preset: ", " · preset activo: ") + s.ActivePreset
                    : string.Empty) +
                (s.PresetOnly ? Locale.L(" · modo presets LIGADO", " · presets-only mode ON", " · modo presets ACTIVADO") : string.Empty) +
                " · framecap " + (s.FrameCap > 0 ? s.FrameCap.ToString(CultureInfo.InvariantCulture)
                    : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" · memória: ", " · memory: ", " · memoria: ") + s.MemoryText() + ".");
            sb.AppendLine();
            if (_state.Loaded.Count == 0)
            {
                sb.AppendLine(Locale.L("Você ainda não salvou nenhuma flag em flags.json.",
                    "You have not saved any flags to flags.json yet.",
                    "Todavía no has guardado ninguna flag en flags.json."));
                sb.AppendLine(Locale.L(
                    "Para começar: aba FastFlags > adicionar ou importar, marque como ativa e use Aplicar no Roblox.",
                    "To get started: FastFlags tab > add or import, check it as active and use Apply to Roblox.",
                    "Para empezar: pestaña FastFlags > añadir o importar, márcala como activa y usa Aplicar en Roblox."));
                return sb.ToString().TrimEnd();
            }

            int shown = 0;
            for (int i = 0; i < _state.Loaded.Count && shown < 25; i++)
            {
                FlagEntry entry = _state.Loaded[i];
                sb.AppendLine("• " + entry.Name + " = \"" + entry.Value + "\" (" + entry.TypeLabel + ") — " +
                    (entry.Include ? Locale.L("ativa", "active", "activa")
                        : Locale.L("desligada", "off", "desactivada")));
                shown++;
            }
            if (_state.Loaded.Count > shown)
                sb.AppendLine(Locale.L("… e mais ", "… and ", "… y ") + (_state.Loaded.Count - shown) +
                    Locale.L(" flag(s); veja a lista completa na aba FastFlags.",
                        " more flag(s); see the full list in the FastFlags tab.",
                        " flag(s) más; mira la lista completa en la pestaña FastFlags."));
            sb.AppendLine();
            if (s.PresetOnly)
                sb.Append(Locale.L(
                    "Modo presets ligado: só as flags presentes em presets salvos são aplicadas; editar e adicionar " +
                    "fica bloqueado em FastFlags. O framecap da Home continua livre.",
                    "Presets-only mode is on: only flags present in saved presets are applied; editing and adding " +
                    "is locked in FastFlags. The Home framecap stays free.",
                    "Modo presets activado: solo se aplican las flags presentes en presets guardados; editar y añadir " +
                    "está bloqueado en FastFlags. El framecap de Inicio sigue libre."));
            else
                sb.Append(Locale.L(
                    "Para mudar algo use a aba FastFlags e depois Aplicar no Roblox. Envie o nome de uma delas para " +
                    "eu explicar o que faz.",
                    "To change something, use the FastFlags tab and then Apply to Roblox. Send the name of one of them " +
                    "and I will explain what it does.",
                    "Para cambiar algo usa la pestaña FastFlags y luego Aplicar en Roblox. Envía el nombre de una de ellas " +
                    "para que explique qué hace."));
            return sb.ToString();
        }

        public string DiagnosticReport(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Diagnóstico do BRstrap · ", "BRstrap diagnostics · ", "Diagnóstico de BRstrap · ") +
                s.CapturedAt);
            sb.AppendLine();

            if (!s.RobloxInstalled)
                sb.AppendLine(Locale.L("• Roblox: não instalado", "• Roblox: not installed", "• Roblox: no instalado"));
            else
                sb.AppendLine("• Roblox: " + (s.RobloxRunning > 0
                        ? Locale.L("rodando", "running", "en ejecución")
                        : Locale.L("parado", "stopped", "detenido")) +
                    " · " + s.InstalledVersion +
                    (s.PreferredMissing
                        ? Locale.L(" · versão preferida ", " · preferred version ", " · versión preferida ") +
                          s.PreferredVersion + Locale.L(" ausente", " missing", " ausente")
                        : string.Empty));

            bool compatible = s.RobloxInstalled && s.OffsetsVersion.Length > 0 &&
                SameVersion(s.InstalledVersion, s.OffsetsVersion);
            sb.AppendLine("• Offsets: " + s.OffsetsText() +
                (compatible ? Locale.L(" · compatível com o build", " · compatible with the build",
                    " · compatible con el build") : string.Empty));
            sb.AppendLine(Locale.L("• Flags: ", "• Flags: ", "• Flags: ") + s.SavedFlags +
                Locale.L(" salvas · ", " saved · ", " guardadas · ") + s.EnabledFlags +
                Locale.L(" ativas", " active", " activas") +
                (s.ActivePreset.Length > 0
                    ? Locale.L(" · preset ativo: ", " · active preset: ", " · preset activo: ") + s.ActivePreset
                    : string.Empty));
            sb.AppendLine(Locale.L("• Modos: framecap ", "• Modes: framecap ", "• Modos: framecap ") + (s.FrameCap > 0
                    ? s.FrameCap.ToString(CultureInfo.InvariantCulture)
                    : Locale.L("desligado", "off", "desactivado")) +
                (s.XmlCapKnown
                    ? " (XML " + s.XmlFrameCap.ToString(CultureInfo.InvariantCulture) + ")"
                    : Locale.L(" (XML desconhecido)", " (XML unknown)", " (XML desconocido)")) +
                Locale.L(" · presets ", " · presets ", " · presets ") +
                (s.PresetOnly ? Locale.L("ligado", "on", "activado") : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" · desempenho ", " · performance ", " · rendimiento ") +
                (s.Optimize ? Locale.L("ligado", "on", "activado") : Locale.L("desligado", "off", "desactivado")));
            sb.AppendLine(Locale.L("• Ajustes: auto-reapply ", "• Settings: auto-reapply ", "• Ajustes: auto-reapply ") +
                (s.AutoReapply
                    ? Locale.L("a cada ", "every ", "cada ") +
                      s.IntervalSeconds.ToString(CultureInfo.InvariantCulture) + " s"
                    : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" · aplicar ao abrir ", " · apply on launch ", " · aplicar al abrir ") +
                (s.AutoApplyOnLaunch ? Locale.L("ligado", "on", "activado")
                    : Locale.L("desligado", "off", "desactivado")));
            sb.AppendLine(Locale.L("• Memória: ", "• Memory: ", "• Memoria: ") + s.MemoryText());
            sb.AppendLine("• Backups: " + s.BackupCount +
                Locale.L(" · sessão com journal: ", " · session with journal: ", " · sesión con journal: ") +
                (s.JournalPresent ? Locale.L("sim", "yes", "sí") : Locale.L("não", "no", "no")) +
                Locale.L(" · última aplicação: ", " · last apply: ", " · última aplicación: ") + s.LastApply);
            sb.AppendLine(Locale.L("• Avisos no log desta sessão: ", "• Warnings in this session's log: ",
                "• Avisos en el log de esta sesión: ") + s.WarnLogs);

            if (s.RecentWarnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(Locale.L("Últimos avisos:", "Latest warnings:", "Últimos avisos:"));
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
            sb.AppendLine(Locale.L("Checagens: ", "Checks: ", "Comprobaciones: ") + ok + " ok · " + info + " info · " +
                warn + Locale.L(" atenção · ", " warning · ", " atención · ") +
                bad + Locale.L(" crítico(s).", " critical.", " crítico(s)."));

            if (issues.Count == 0)
            {
                sb.AppendLine(Locale.L("Nenhum problema crítico nas checagens automáticas.",
                    "No critical problems in the automatic checks.",
                    "Ningún problema crítico en las comprobaciones automáticas."));
            }
            else
            {
                sb.AppendLine(issues.Count + Locale.L(" ponto(s) para olhar:", " item(s) to look at:",
                    " punto(s) a revisar:"));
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
                sb.AppendLine(Locale.L("Próximos passos:", "Next steps:", "Próximos pasos:"));
                for (int i = 0; i < steps.Count; i++)
                    sb.AppendLine((i + 1) + ". " + steps[i]);
            }

            sb.AppendLine();
            sb.Append(Locale.L(
                "Se o problema continuar, veja a página Logs (filtro WARN) e descreva o que aconteceu.",
                "If the problem continues, check the Logs page (WARN filter) and describe what happened.",
                "Si el problema continúa, mira la página Logs (filtro WARN) y describe lo que ocurrió."));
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
                add(Locale.L("Instale o Roblox antes de aplicar flags; o BRstrap precisa do cliente instalado.",
                    "Install Roblox before applying flags; BRstrap needs the client installed.",
                    "Instala Roblox antes de aplicar flags; BRstrap necesita el cliente instalado."));

            for (int i = 0; i < issues.Count; i++)
            {
                AssistantCheck check = issues[i];
                string label = check.Label ?? string.Empty;
                string value = check.Value ?? string.Empty;
                if (label == "OFFSETS" &&
                    (value == Locale.L("cache ilegível", "unreadable cache", "caché ilegible") ||
                     value == Locale.L("desatualizado", "outdated", "desactualizado")))
                    add(Locale.L(
                        "Use Configurações > Corrigir offsets; a próxima aplicação recria o cache a partir do build instalado.",
                        "Use Settings > Fix offsets; the next apply rebuilds the cache from the installed build.",
                        "Usa Configuración > Corregir offsets; la próxima aplicación recrea la caché a partir del build instalado."));
                else if (label == Locale.L("VERSÃO PREFERIDA", "PREFERRED VERSION", "VERSIÓN PREFERIDA"))
                    add(Locale.L(
                        "Escolha uma versão instalada do Roblox em Configurações ou instale a versão preferida.",
                        "Pick an installed Roblox version in Settings or install the preferred version.",
                        "Elige una versión instalada de Roblox en Configuración o instala la versión preferida."));
                else if (label == Locale.L("MODOS", "MODES", "MODOS") &&
                         value.IndexOf("presets ON", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         s.PresetOnly && s.Presets == 0)
                    add(Locale.L(
                        "Desligue o modo presets em Configurações > Aplicação ou salve um preset na página Presets.",
                        "Turn off preset mode in Settings > Application or save a preset on the Presets page.",
                        "Desactiva el modo presets en Configuración > Aplicación o guarda un preset en la página Presets."));
                else if (label == "FRAMECAP")
                    add(Locale.L(
                        "Clique em Aplicar flags em Início para regravar o XML do framecap e reinicie o Roblox.",
                        "Click Apply flags on Home to rewrite the framecap XML and restart Roblox.",
                        "Haz clic en Aplicar flags en Inicio para reescribir el XML del framecap y reinicia Roblox."));
                else if (label == Locale.L("MEMÓRIA", "MEMORY", "MEMORIA"))
                    add(s.RobloxRunning > 0
                        ? Locale.L("Veja Logs (WARN) e reabra o Roblox pelo BRstrap para sincronizar a memória.",
                            "Check Logs (WARN) and reopen Roblox through BRstrap to sync memory.",
                            "Mira Logs (WARN) y vuelve a abrir Roblox desde BRstrap para sincronizar la memoria.")
                        : Locale.L("Abra o Roblox pelo BRstrap e mantenha o BRstrap aberto para a memória ser aplicada.",
                            "Open Roblox through BRstrap and keep BRstrap open so memory is applied.",
                            "Abre Roblox desde BRstrap y mantén BRstrap abierto para que se aplique la memoria."));
                else if (label == "FLAGS")
                    add(Locale.L(
                        "Marque ao menos uma flag como ativa em FastFlags ou defina um framecap em Início.",
                        "Mark at least one flag as active in FastFlags or set a framecap on Home.",
                        "Marca al menos una flag como activa en FastFlags o define un framecap en Inicio."));
                else if (label == "LOG")
                    add(Locale.L("Abra a página Logs com filtro WARN e veja qual flag ou etapa falhou.",
                        "Open the Logs page with the WARN filter and see which flag or step failed.",
                        "Abre la página Logs con filtro WARN y mira qué flag o paso falló."));
            }

            if (s.PresetOnly && s.Presets == 0)
                add(Locale.L(
                    "Desligue o modo presets em Configurações > Aplicação ou salve um preset na página Presets.",
                    "Turn off preset mode in Settings > Application or save a preset on the Presets page.",
                    "Desactiva el modo presets en Configuración > Aplicación o guarda un preset en la página Presets."));

            if (issues.Count == 0)
            {
                if (s.RobloxRunning == 0 && (s.EnabledFlags > 0 || s.FrameCap > 0))
                    add(Locale.L(
                        "Abra o Roblox pelo BRstrap e mantenha o BRstrap aberto para as flags e o framecap valerem.",
                        "Open Roblox through BRstrap and keep BRstrap open for the flags and framecap to take effect.",
                        "Abre Roblox desde BRstrap y mantén BRstrap abierto para que las flags y el framecap surtan efecto."));
                else if (!s.AutoApplyOnLaunch && s.RobloxRunning > 0 && s.EnabledFlags > 0 && s.MemoryTotal == 0)
                    add(Locale.L(
                        "Ligue 'aplicar ao abrir o Roblox' em Início ou use Aplicar no Roblox em FastFlags.",
                        "Turn on 'apply when Roblox opens' on Home or use Apply to Roblox in FastFlags.",
                        "Activa 'aplicar al abrir Roblox' en Inicio o usa Aplicar en Roblox en FastFlags."));
            }

            return steps;
        }

        private string PrefixAnswer()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Prefixos e tipos de FastFlag", "FastFlag prefixes and types",
                "Prefijos y tipos de FastFlag"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("O prefixo indica a família e o tipo do valor:",
                "The prefix indicates the family and the value type:",
                "El prefijo indica la familia y el tipo de valor:"));
            sb.AppendLine(Locale.L("• FFlag / DFFlag → Bool (true ou false)",
                "• FFlag / DFFlag → Bool (true or false)", "• FFlag / DFFlag → Bool (true o false)"));
            sb.AppendLine(Locale.L("• FInt / DFInt → Int (número inteiro)",
                "• FInt / DFInt → Int (whole number)", "• FInt / DFInt → Int (número entero)"));
            sb.AppendLine(Locale.L("• FString / DFString → String (texto)",
                "• FString / DFString → String (text)", "• FString / DFString → String (texto)"));
            sb.AppendLine(Locale.L("• FDouble / DFDouble → número decimal",
                "• FDouble / DFDouble → decimal number", "• FDouble / DFDouble → número decimal"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "A família F é a padrão; a família DF é a variante dinâmica. O offsets.json guarda " +
                "os nomes sem prefixo, e o BRstrap aceita a flag com ou sem prefixo, removendo-o para achar " +
                "o RVA e a memória. O tipo pode ser ajustado no editor de flags se necessário.",
                "The F family is the standard one; the DF family is the dynamic variant. offsets.json stores " +
                "names without the prefix, and BRstrap accepts the flag with or without it, stripping it to find " +
                "the RVA and memory. The type can be adjusted in the flags editor if needed.",
                "La familia F es la estándar; la familia DF es la variante dinámica. offsets.json guarda " +
                "los nombres sin prefijo, y BRstrap acepta la flag con o sin prefijo, quitándolo para encontrar " +
                "el RVA y la memoria. El tipo se puede ajustar en el editor de flags si es necesario."));
            sb.AppendLine();
            sb.Append(Locale.L(
                "Envie o nome completo de uma flag (ex.: DFIntDebugFRMQualityLevelOverride) para eu " +
                "explicar o que ela faz.",
                "Send the full name of a flag (e.g. DFIntDebugFRMQualityLevelOverride) and I will " +
                "explain what it does.",
                "Envía el nombre completo de una flag (ej.: DFIntDebugFRMQualityLevelOverride) y te " +
                "explico qué hace."));
            return sb.ToString();
        }

        private string AutoReapplyAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Auto-reapply e aplicar ao abrir", "Auto-reapply and apply on launch",
                "Auto-reapply y aplicar al abrir"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Agora: auto-reapply ", "Now: auto-reapply ", "Ahora: auto-reapply ") + (s.AutoReapply
                    ? Locale.L("LIGADO a cada ", "ON every ", "ACTIVADO cada ") +
                      s.IntervalSeconds.ToString(CultureInfo.InvariantCulture) + " s"
                    : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" · aplicar ao abrir o Roblox ", " · apply when Roblox opens ", " · aplicar al abrir Roblox ") +
                (s.AutoApplyOnLaunch ? Locale.L("LIGADO", "ON", "ACTIVADO")
                    : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" · Roblox ", " · Roblox ", " · Roblox ") +
                (s.RobloxRunning > 0 ? Locale.L("rodando", "running", "en ejecución")
                    : Locale.L("fechado", "closed", "cerrado")) +
                Locale.L(" · memória: ", " · memory: ", " · memoria: ") + s.MemoryText() + ".");
            sb.AppendLine();
            sb.AppendLine(Locale.L("Os dois toggles ficam em Início, no card AUTO-REAPPLY:",
                "Both toggles live on Home, in the AUTO-REAPPLY card:",
                "Los dos interruptores están en Inicio, en la tarjeta AUTO-REAPPLY:"));
            sb.AppendLine(Locale.L(
                "• Aplicar ao abrir o Roblox: quando o BRstrap detecta o cliente abrindo, faz uma rajada " +
                "de aplicações nos primeiros segundos para alcançar a tabela de flags antes do jogo carregar.",
                "• Apply when Roblox opens: when BRstrap detects the client opening, it fires a burst " +
                "of applies in the first seconds to reach the flag table before the game loads.",
                "• Aplicar al abrir Roblox: cuando BRstrap detecta que el cliente se abre, hace una ráfaga " +
                "de aplicaciones en los primeros segundos para alcanzar la tabla de flags antes de que cargue el juego."));
            sb.AppendLine(Locale.L(
                "• Auto-reapply: enquanto o Roblox está aberto, reaplica suas flags na memória a cada " +
                "N segundos (1, 2, 3, 5, 10, 30 ou 60). Útil quando o cliente reseta valores ou uma flag não gruda.",
                "• Auto-reapply: while Roblox is open, it reapplies your flags to memory every " +
                "N seconds (1, 2, 3, 5, 10, 30 or 60). Useful when the client resets values or a flag does not stick.",
                "• Auto-reapply: mientras Roblox está abierto, reaplica tus flags en memoria cada " +
                "N segundos (1, 2, 3, 5, 10, 30 o 60). Útil cuando el cliente reinicia valores o una flag no se queda."));
            sb.AppendLine(Locale.L(
                "• Eles agem só na memória do Roblox (o arquivo ClientAppSettings é gravado ao aplicar); " +
                "mantenha o BRstrap aberto para continuar valendo. Nada é enviado para fora.",
                "• They act only on Roblox memory (the ClientAppSettings file is written on apply); " +
                "keep BRstrap open for them to stay in effect. Nothing is sent out.",
                "• Actúan solo en la memoria de Roblox (el archivo ClientAppSettings se escribe al aplicar); " +
                "mantén BRstrap abierto para que sigan vigentes. Nada se envía fuera."));
            sb.AppendLine(Locale.L("• Quando o Roblox fecha, a aplicação pausa; ao reabrir, o ciclo recomeça.",
                "• When Roblox closes, applying pauses; when it reopens, the cycle starts again.",
                "• Cuando Roblox se cierra, la aplicación se pausa; al reabrirlo, el ciclo vuelve a empezar."));
            if (s.PresetOnly)
                sb.AppendLine(Locale.L("• Modo presets ligado: só as flags permitidas pelo preset entram na memória.",
                    "• Presets-only mode is on: only flags allowed by the preset go into memory.",
                    "• Modo presets activado: solo las flags permitidas por el preset entran en memoria."));
            sb.AppendLine();
            if (s.RobloxRunning == 0)
                sb.Append(Locale.L(
                    "O Roblox está fechado agora: nada é reaplicado até você abri-lo pelo Início > Abrir Roblox " +
                    "com o BRstrap aberto.",
                    "Roblox is closed right now: nothing is reapplied until you open it via Home > Open Roblox " +
                    "with BRstrap open.",
                    "Roblox está cerrado ahora: no se reaplica nada hasta que lo abras desde Inicio > Abrir Roblox " +
                    "con BRstrap abierto."));
            else if (!s.AutoReapply && !s.AutoApplyOnLaunch)
                sb.Append(Locale.L(
                    "Os dois estão desligados: ligue ao menos um em Início ou clique em Aplicar no Roblox " +
                    "sempre que mudar uma flag.",
                    "Both are off: turn on at least one on Home or click Apply to Roblox " +
                    "whenever you change a flag.",
                    "Ambos están desactivados: activa al menos uno en Inicio o haz clic en Aplicar en Roblox " +
                    "siempre que cambies una flag."));
            else if (s.MemoryTotal > 0 && s.MemoryApplied < s.MemoryTotal)
                sb.Append(Locale.L("A memória está com ", "Memory has ", "La memoria tiene ") +
                    s.MemoryApplied + "/" + s.MemoryTotal + Locale.L(" flags: veja Logs (WARN) ",
                        " flags: check Logs (WARN) ", " flags: mira Logs (WARN) ") +
                    Locale.L("e reabra o Roblox; auto-reapply não corrige flag ausente no build.",
                        "and reopen Roblox; auto-reapply does not fix a flag missing from the build.",
                        "y vuelve a abrir Roblox; auto-reapply no corrige una flag ausente en el build."));
            else
                sb.Append(Locale.L(
                    "Está tudo configurado para as flags voltarem sozinhas enquanto o BRstrap ficar aberto. " +
                    "Se o Roblox reiniciar, o ciclo recomeça na próxima abertura.",
                    "Everything is set for the flags to come back on their own while BRstrap stays open. " +
                    "If Roblox restarts, the cycle starts again on the next launch.",
                    "Todo está configurado para que las flags vuelvan solas mientras BRstrap siga abierto. " +
                    "Si Roblox se reinicia, el ciclo vuelve a empezar en la próxima apertura."));
            return sb.ToString();
        }

        private string FrameCapAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Framecap no BRstrap", "Framecap in BRstrap", "Framecap en BRstrap"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Agora: ", "Now: ", "Ahora: ") +
                (s.FrameCap > 0 ? "framecap " + s.FrameCap.ToString(CultureInfo.InvariantCulture)
                    : Locale.L("framecap desligado (0)", "framecap off (0)", "framecap desactivado (0)")) +
                (s.XmlCapKnown
                    ? Locale.L(" · XML atual ", " · current XML ", " · XML actual ") +
                      s.XmlFrameCap.ToString(CultureInfo.InvariantCulture)
                    : Locale.L(" · XML atual desconhecido", " · current XML unknown", " · XML actual desconocido")) +
                Locale.L(" · Roblox ", " · Roblox ", " · Roblox ") +
                (s.RobloxRunning > 0 ? Locale.L("rodando", "running", "en ejecución")
                    : Locale.L("fechado", "closed", "cerrado")) +
                (s.PresetOnly ? Locale.L(" · modo presets ligado", " · presets-only mode on",
                    " · modo presets activado") : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine(Locale.L("Como funciona:", "How it works:", "Cómo funciona:"));
            sb.AppendLine(Locale.L(
                "• Defina em Início > Framerate cap e clique em Definir (mínimo 15; Max = 999999).",
                "• Set it on Home > Framerate cap and click Set (minimum 15; Max = 999999).",
                "• Defínelo en Inicio > Framerate cap y haz clic en Definir (mínimo 15; Max = 999999)."));
            sb.AppendLine(Locale.L(
                "• O motor do Roblox limita TaskSchedulerTargetFps a 240. Acima de 240 o BRstrap grava " +
                "FramerateCap no GlobalBasicSettings_13.xml e usa o overlay DFIntTaskSchedulerTargetFps=0, " +
                "FFlagApplicationFrameRatePolicy=true e FFlagApplicationFrameRateClampToDisplay=false.",
                "• The Roblox engine caps TaskSchedulerTargetFps at 240. Above 240 BRstrap writes " +
                "FramerateCap into GlobalBasicSettings_13.xml and uses the overlay DFIntTaskSchedulerTargetFps=0, " +
                "FFlagApplicationFrameRatePolicy=true and FFlagApplicationFrameRateClampToDisplay=false.",
                "• El motor de Roblox limita TaskSchedulerTargetFps a 240. Por encima de 240 BRstrap escribe " +
                "FramerateCap en GlobalBasicSettings_13.xml y usa el overlay DFIntTaskSchedulerTargetFps=0, " +
                "FFlagApplicationFrameRatePolicy=true y FFlagApplicationFrameRateClampToDisplay=false."));
            sb.AppendLine(Locale.L("• O Roblox lê esse XML só ao iniciar: se estiver aberto, reinicie para valer.",
                "• Roblox reads that XML only at startup: if it is open, restart it for the change to apply.",
                "• Roblox lee ese XML solo al iniciar: si está abierto, reinícialo para que surta efecto."));
            sb.AppendLine(Locale.L(
                "• Ao sair, o Roblox pode regravar o cap antigo; o BRstrap corrige o arquivo assim que " +
                "o cliente fecha, enquanto o app estiver aberto.",
                "• On exit, Roblox may rewrite the old cap; BRstrap fixes the file as soon as " +
                "the client closes, as long as the app is open.",
                "• Al salir, Roblox puede reescribir el límite antiguo; BRstrap corrige el archivo en cuanto " +
                "se cierra el cliente, mientras la app esté abierta."));
            sb.AppendLine(Locale.L("• 0 desliga e restaura o FramerateCap original; ao fechar o BRstrap também restaura.",
                "• 0 turns it off and restores the original FramerateCap; closing BRstrap also restores it.",
                "• 0 lo desactiva y restaura el FramerateCap original; al cerrar BRstrap también se restaura."));
            if (s.Optimize)
                sb.AppendLine(Locale.L(
                    "• O Modo Desempenho também está ligado (qualidade gráfica mínima, tela cheia ou baixa resolução ampliada para cobrir a tela inteira e ajustes de SO/processo; ele não adiciona FastFlags).",
                    "• Performance Mode is also on (minimum graphics quality, fullscreen or low resolution scaled up to cover the whole screen and OS/process tweaks; it adds no FastFlags).",
                    "• El Modo Rendimiento también está activado (calidad gráfica mínima, pantalla completa o baja resolución ampliada para cubrir toda la pantalla y ajustes de SO/proceso; no agrega FastFlags)."));
            if (s.PresetOnly)
                sb.AppendLine(Locale.L(
                    "• O framecap continua livre no modo presets: ajuste o valor na Home normalmente.",
                    "• The framecap stays free in preset mode: set the value on Home as usual.",
                    "• El framecap sigue libre en el modo presets: ajusta el valor en Inicio normalmente."));
            if (s.FrameCap > 0 && s.XmlCapKnown && s.XmlFrameCap != s.FrameCap)
            {
                sb.AppendLine(Locale.L("• O XML está com ", "• The XML has ", "• El XML tiene ") +
                    s.XmlFrameCap.ToString(CultureInfo.InvariantCulture) +
                    Locale.L(" e o valor salvo é ", " and the saved value is ", " y el valor guardado es ") +
                    s.FrameCap.ToString(CultureInfo.InvariantCulture) +
                    Locale.L(": use Aplicar flags em Início para regravar o XML e reinicie o Roblox.",
                        ": use Apply flags on Home to rewrite the XML and restart Roblox.",
                        ": usa Aplicar flags en Inicio para reescribir el XML y reinicia Roblox."));
            }
            sb.AppendLine();
            if (s.FrameCap <= 0)
                sb.Append(Locale.L(
                    "Para ativar: defina um valor em Início (ex.: 240, 360 ou Max) e reinicie o Roblox se ele estiver aberto.",
                    "To enable it: set a value on Home (e.g. 240, 360 or Max) and restart Roblox if it is open.",
                    "Para activarlo: define un valor en Inicio (ej.: 240, 360 o Max) y reinicia Roblox si está abierto."));
            else if (s.RobloxRunning > 0)
                sb.Append(Locale.L("O valor já está salvo; reinicie o Roblox para o cliente ler o novo cap.",
                    "The value is already saved; restart Roblox so the client reads the new cap.",
                    "El valor ya está guardado; reinicia Roblox para que el cliente lea el nuevo límite."));
            else
                sb.Append(Locale.L("O valor está salvo. Abra o Roblox pelo BRstrap para o cap valer nesta sessão.",
                    "The value is saved. Open Roblox through BRstrap for the cap to apply in this session.",
                    "El valor está guardado. Abre Roblox desde BRstrap para que el límite rija en esta sesión."));
            return sb.ToString();
        }

        private string OptimizeAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Modo Desempenho (FPS máximo)", "Performance Mode (maximum FPS)",
                "Modo Rendimiento (FPS máximo)"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Estado: ", "Status: ", "Estado: ") +
                (s.Optimize ? Locale.L("LIGADO", "ON", "ACTIVADO") : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" (Configurações > Desempenho).", " (Settings > Performance).",
                    " (Configuración > Rendimiento)."));
            sb.AppendLine(Locale.L(
                "Quando ligado, não adiciona nenhuma FastFlag ao ClientAppSettings nem à memória do Roblox: sem flags de render, resolução interna ou chaves de memória pelo modo. As flags continuam vindo só dos seus presets/ajustes manuais.",
                "When on, it adds no FastFlag to ClientAppSettings or to Roblox's memory: no render flags, internal resolution or memory keys from the mode. Flags still come only from your presets/manual entries.",
                "Cuando está activado, no agrega ninguna FastFlag a ClientAppSettings ni a la memoria de Roblox: sin flags de render, resolución interna ni claves de memoria por el modo. Las flags siguen viniendo solo de tus presets/ajustes manuales."));
            sb.AppendLine(Locale.L(
                "No arquivo GlobalBasicSettings_13.xml do Roblox (reversível): qualidade gráfica manual no nível 1 (mínimo, modo de otimização Performance), tela cheia e tamanho de janela inicial menor como reserva. O Windows nunca muda de resolução.",
                "In Roblox's GlobalBasicSettings_13.xml file (reversible): manual graphics quality at level 1 (minimum, Performance optimization mode), fullscreen and a smaller stored start window size as fallback. Windows resolution is never changed.",
                "En el archivo GlobalBasicSettings_13.xml de Roblox (reversible): calidad gráfica manual en nivel 1 (mínimo, modo de optimización Performance), pantalla completa y tamaño inicial de ventana menor como reserva. Windows nunca cambia de resolución."));
            sb.AppendLine(Locale.L(
                "Janela do Roblox: quando está em foco, o BRstrap a coloca em tela cheia sem bordas (janela já em tela cheia pelo F11 não é alterada) e devolve estilo e tamanho originais ao desligar, fechar o jogo ou sair.",
                "Roblox window: while focused, BRstrap makes it borderless fullscreen (a window already fullscreen via F11 is left untouched) and restores the original style and size on disable, game close or exit.",
                "Ventana de Roblox: mientras está enfocada, BRstrap la pone en pantalla completa sin bordes (una ventana ya en pantalla completa con F11 no se modifica) y devuelve el estilo y tamaño originales al desactivar, cerrar el juego o salir."));
            string lowResSize = s.RobloxLowResResolution == PerformanceDisplay.AutoResolution
                ? Locale.L("automática (~metade da tela, até 1280 px de largura)",
                    "automatic (~half the screen, up to 1280 px wide)",
                    "automática (~mitad de la pantalla, hasta 1280 px de ancho)")
                : s.RobloxLowResResolution.Replace("x", "×");
            string lowResSizeEn = s.RobloxLowResResolution == PerformanceDisplay.AutoResolution
                ? "automatic (~half the screen, up to 1280 px wide)"
                : s.RobloxLowResResolution.Replace("x", "×");
            string lowResSizeEs = s.RobloxLowResResolution == PerformanceDisplay.AutoResolution
                ? "automática (~mitad de la pantalla, hasta 1280 px de ancho)"
                : s.RobloxLowResResolution.Replace("x", "×");
            sb.AppendLine(Locale.L(
                "Resolução só no Roblox (toggle em Configurações > Desempenho): " +
                (s.RobloxLowRes ? "LIGADA" : "desligada") +
                ". Resolução interna escolhida: " + lowResSize +
                ". Ligada, o Roblox renderiza nessa baixa resolução e a imagem é esticada para cobrir a tela inteira, sem bordas, sem mudar a resolução do Windows e sem FastFlags. A janela acompanha o cursor só com o mouse livre (o cursor continua alinhado com os botões) e fica fixa durante câmera/shift lock, então a sensibilidade do mouse fica igual à da tela cheia normal em qualquer resolução.",
                "Roblox-only resolution (toggle in Settings > Performance): " +
                (s.RobloxLowRes ? "ON" : "off") +
                ". Chosen internal resolution: " + lowResSizeEn +
                ". When on, Roblox renders at that low resolution and the image is stretched to cover the whole screen, borderless, without changing Windows resolution or using FastFlags. The window follows the cursor only while the mouse is free (keeping the cursor aligned with buttons) and stays fixed during camera/shift lock, so mouse sensitivity matches normal fullscreen at any resolution.",
                "Resolución solo en Roblox (interruptor en Configuración > Rendimiento): " +
                (s.RobloxLowRes ? "ACTIVADA" : "desactivada") +
                ". Resolución interna elegida: " + lowResSizeEs +
                ". Activada, Roblox renderiza en esa baja resolución y la imagen se estira para cubrir toda la pantalla, sin bordes, sin cambiar la resolución de Windows ni usar FastFlags. La ventana sigue al cursor solo con el mouse libre (el cursor queda alineado con los botones) y queda fija durante cámara/shift lock, así que la sensibilidad del mouse es igual a la de pantalla completa normal en cualquier resolución."));
            sb.AppendLine(Locale.L(
                "SO e processos (reversível): plano de energia Ultimate Performance (ou Alto Desempenho), GPU de alto desempenho para o Roblox, Game Mode ligado, Game DVR e Game Bar desligados. Com o jogo aberto: prioridade High sem EcoQoS (o processo só da bandeja fica em Idle) e timer do Windows em 1 ms. Em segundo plano, o BRstrap pausa animações, para de atualizar o painel, fica com prioridade de memória baixa e libera o working set.",
                "OS and processes (reversible): Ultimate Performance power plan (or High Performance), high performance GPU for Roblox, Game Mode on, Game DVR and Game Bar off. While the game is open: High priority without EcoQoS (the tray-only process stays at Idle) and the 1 ms Windows timer. In the background, BRstrap pauses animations, stops refreshing the dashboard, lowers its memory priority and trims its working set.",
                "SO y procesos (reversible): plan de energía Ultimate Performance (o Alto Rendimiento), GPU de alto rendimiento para Roblox, Modo Juego activado, Game DVR y Game Bar desactivados. Con el juego abierto: prioridad High sin EcoQoS (el proceso solo de bandeja queda en Idle) y temporizador de Windows en 1 ms. En segundo plano, BRstrap pausa animaciones, deja de actualizar el panel, baja su prioridad de memoria y libera su working set."));
            sb.AppendLine(Locale.L(
                "Esses ajustes ficam ativos enquanto o modo está ligado e são restaurados ao fechar o Roblox, desligar o modo ou fechar o BRstrap (backups em global-settings.json e system-tweaks.json). A preferência de GPU pode exigir reiniciar o Roblox.",
                "Those tweaks stay active while the mode is on and are restored when Roblox closes, the mode is turned off or BRstrap closes (backups in global-settings.json and system-tweaks.json). The GPU preference may require restarting Roblox.",
                "Esos ajustes permanecen activos mientras el modo está activado y se restauran al cerrar Roblox, desactivar el modo o cerrar BRstrap (copias en global-settings.json y system-tweaks.json). La preferencia de GPU puede requerir reiniciar Roblox."));
            sb.AppendLine(Locale.L(
                "A allowlist oficial não tem flag para 'unscale'/upscaler real no Roblox Player; o ganho do Modo Desempenho agora vem de qualidade gráfica, janela e ajustes de SO/processo. Para flags de render (grama, céu, MSAA, LOD), carregue um preset ou adicione manualmente na aba FastFlags.",
                "The official allowlist has no flag for real 'unscale'/upscaling in Roblox Player; Performance Mode now gains from graphics quality, window and OS/process tweaks. For render flags (grass, sky, MSAA, LOD), load a preset or add them manually on the FastFlags tab.",
                "La allowlist oficial no tiene flag para 'unscale'/upscaler real en Roblox Player; el Modo Rendimiento ahora gana con calidad gráfica, ventana y ajustes de SO/proceso. Para flags de render (césped, cielo, MSAA, LOD), carga un preset o agrégalas manualmente en la pestaña FastFlags."));
            return sb.ToString();
        }
        private string TexturesAnswer()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Aba Texturas", "Textures tab", "Pestaña Texturas"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "A aba Texturas foi removida do BRstrap. Qualidade de textura, sem grama e céu cinza " +
                "não têm mais controles separados.",
                "The Textures tab was removed from BRstrap. Texture quality, no grass and gray sky " +
                "no longer have separate controls.",
                "La pestaña Texturas se eliminó de BRstrap. La calidad de textura, sin césped y cielo gris " +
                "ya no tienen controles separados."));
            sb.AppendLine(Locale.L(
                "Para FPS máximo rápido, use Configurações > Desempenho (Modo Desempenho). Para ajuste fino, use a aba FastFlags.",
                "For quick maximum FPS, use Settings > Performance (Performance Mode). For fine tuning, use the FastFlags tab.",
                "Para FPS máximo rápido, usa Configuración > Rendimiento (Modo Rendimiento). Para ajuste fino, usa la pestaña FastFlags."));
            sb.AppendLine(Locale.L(
                "Chão 100% sem textura continua indisponível: as flags de terreno/textura saíram da allowlist oficial e o BRstrap não força flags fora do catálogo.",
                "A 100% textureless floor is still unavailable: terrain/texture flags left the official allowlist and BRstrap does not force flags outside the catalog.",
                "Un suelo 100% sin textura sigue sin estar disponible: las flags de terreno/textura salieron de la allowlist oficial y BRstrap no fuerza flags fuera del catálogo."));
            sb.AppendLine(Locale.L(
                "Também não existe flag allowlistada para mudar a cor do terreno: para deixar o chão " +
                "mais verde, use Terrain.MaterialColors, MaterialVariant ou ColorCorrection no seu jogo " +
                "(Studio), ou aumente a saturação no driver de vídeo (afeta a tela toda).",
                "There is also no allowlisted flag to change terrain color: to make the ground " +
                "greener, use Terrain.MaterialColors, MaterialVariant or ColorCorrection in your game " +
                "(Studio), or raise saturation in the video driver (affects the whole screen).",
                "Tampoco existe una flag allowlisted para cambiar el color del terreno: para que el suelo " +
                "sea más verde, usa Terrain.MaterialColors, MaterialVariant o ColorCorrection en tu juego " +
                "(Studio), o aumenta la saturación en el controlador de vídeo (afecta a toda la pantalla)."));
            return sb.ToString();
        }
        private string ApplyIssueAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Por que as flags podem não estar aplicando",
                "Why the flags may not be applying", "Por qué las flags pueden no estar aplicándose"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Estado agora: ", "Current state: ", "Estado actual: ") + s.EnabledFlags +
                Locale.L(" ativas de ", " active of ", " activas de ") + s.SavedFlags +
                Locale.L(" salvas · ", " saved · ", " guardadas · ") +
                "framecap " + (s.FrameCap > 0 ? s.FrameCap.ToString(CultureInfo.InvariantCulture)
                    : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" · Roblox ", " · Roblox ", " · Roblox ") +
                (s.RobloxRunning > 0 ? Locale.L("rodando", "running", "en ejecución")
                    : Locale.L("fechado", "closed", "cerrado")) +
                Locale.L(" · memória: ", " · memory: ", " · memoria: ") + s.MemoryText() + ".");
            sb.AppendLine();

            if (!s.RobloxInstalled)
            {
                sb.AppendLine(Locale.L(
                    "• O Roblox não está instalado neste PC. Instale o Roblox para o BRstrap localizar o cliente.",
                    "• Roblox is not installed on this PC. Install Roblox so BRstrap can locate the client.",
                    "• Roblox no está instalado en este PC. Instala Roblox para que BRstrap localice el cliente."));
                return sb.ToString();
            }

            if (s.PresetOnly)
            {
                if (s.Presets == 0)
                    sb.AppendLine(Locale.L(
                        "• Modo presets ligado e nenhum preset salvo: nenhuma flag de preset é aplicada (o framecap da Home continua livre). Desligue em " +
                        "Configurações > Aplicação ou salve um preset.",
                        "• Presets-only mode is on and no preset is saved: no preset flag is applied (the Home framecap stays free). Turn it off in " +
                        "Settings > Application or save a preset.",
                        "• Modo presets activado y ningún preset guardado: no se aplica ninguna flag de preset (el framecap de Inicio sigue libre). Desactívalo en " +
                        "Configuración > Aplicación o guarda un preset."));
                else
                    sb.AppendLine(Locale.L(
                        "• Modo presets ligado: só entram flags presentes em algum preset salvo; flags fora " +
                        "de preset são ignoradas (o overlay do framecap continua entrando). Carregue um preset na página Presets ou desligue o modo.",
                        "• Presets-only mode is on: only flags present in a saved preset are applied; flags outside " +
                        "presets are ignored (the framecap overlay still goes in). Load a preset on the Presets page or turn the mode off.",
                        "• Modo presets activado: solo entran flags presentes en algún preset guardado; las flags fuera " +
                        "de preset se ignoran (el overlay del framecap sigue entrando). Carga un preset en la página Presets o desactiva el modo."));
            }

            if (!s.OffsetsCacheExists)
                sb.AppendLine(Locale.L(
                    "• Sem cache de offsets: a primeira aplicação cria o offsets.json; se o Roblox já está aberto, reabra o cliente com o BRstrap aberto.",
                    "• No offsets cache: the first apply creates offsets.json; if Roblox is already open, reopen the client with BRstrap open.",
                    "• Sin caché de offsets: la primera aplicación crea offsets.json; si Roblox ya está abierto, vuelve a abrir el cliente con BRstrap abierto."));
            else if (s.OffsetsVersion.Length == 0)
                sb.AppendLine(Locale.L(
                    "• offsets.json ilegível: use Configurações > Corrigir offsets; a próxima aplicação recria o cache.",
                    "• offsets.json unreadable: use Settings > Fix offsets; the next apply rebuilds the cache.",
                    "• offsets.json ilegible: usa Configuración > Corregir offsets; la próxima aplicación recrea la caché."));
            else if (!SameVersion(s.InstalledVersion, s.OffsetsVersion))
                sb.AppendLine(Locale.L("• Cache de offsets de outro build (", "• Offsets cache from another build (",
                        "• Caché de offsets de otro build (") + s.OffsetsVersion + " x " + s.InstalledVersion +
                    Locale.L("): use Configurações > Corrigir offsets; a próxima aplicação recria.",
                        "): use Settings > Fix offsets; the next apply rebuilds it.",
                        "): usa Configuración > Corregir offsets; la próxima aplicación la recrea."));

            if (s.PreferredMissing)
                sb.AppendLine(Locale.L("• A versão preferida ", "• The preferred version ", "• La versión preferida ") +
                    s.PreferredVersion +
                    Locale.L(" não está instalada; escolha uma instalada em Configurações.",
                        " is not installed; pick an installed one in Settings.",
                        " no está instalada; elige una instalada en Configuración."));

            if (s.EnabledFlags == 0 && s.FrameCap == 0)
                sb.AppendLine(Locale.L(
                    "• Nenhuma flag ativa e sem framecap: marque ao menos uma flag como ativa " +
                    "em FastFlags ou defina um framecap em Início.",
                    "• No active flags and no framecap: mark at least one flag as active " +
                    "in FastFlags or set a framecap on Home.",
                    "• Ninguna flag activa y sin framecap: marca al menos una flag como activa " +
                    "en FastFlags o define un framecap en Inicio."));

            if (s.RobloxRunning > 0)
            {
                if (s.MemoryTotal > 0 && s.MemoryApplied < s.MemoryTotal)
                    sb.AppendLine(Locale.L("• A memória aplicou ", "• Memory applied ", "• La memoria aplicó ") +
                        s.MemoryApplied + "/" + s.MemoryTotal +
                        Locale.L(" flags. Veja os WARN em Logs; algumas flags podem não existir nesse build ou o valor pode " +
                            "não ter sido aceito. Feche e reabra o Roblox com o BRstrap aberto.",
                            " flags. Check WARN entries in Logs; some flags may not exist in this build or the value may " +
                            "not have been accepted. Close and reopen Roblox with BRstrap open.",
                            " flags. Mira los WARN en Logs; algunas flags pueden no existir en este build o el valor puede " +
                            "no haber sido aceptado. Cierra y vuelve a abrir Roblox con BRstrap abierto."));
                else if (s.MemoryTotal == 0)
                    sb.AppendLine(Locale.L(
                        "• O Roblox está aberto e a aplicação em memória ainda não registrou este ciclo: " +
                        "aguarde instantes; se não mudar, feche e reabra o Roblox pelo BRstrap.",
                        "• Roblox is open and the memory apply has not recorded this cycle yet: " +
                        "wait a moment; if nothing changes, close and reopen Roblox through BRstrap.",
                        "• Roblox está abierto y la aplicación en memoria aún no registró este ciclo: " +
                        "espera un momento; si no cambia, cierra y vuelve a abrir Roblox desde BRstrap."));
                else
                    sb.AppendLine(Locale.L("• Aplicação em memória em andamento: ", "• Memory apply in progress: ",
                        "• Aplicación en memoria en curso: ") + s.MemoryApplied + "/" + s.MemoryTotal + ".");
            }
            else
            {
                sb.AppendLine(Locale.L(
                    "• O Roblox está fechado: os arquivos já ficam gravados, mas a aplicação em memória só entra " +
                    "quando o cliente abrir. Use Início > Abrir Roblox e mantenha o BRstrap aberto.",
                    "• Roblox is closed: the files are already written, but the memory apply only kicks in " +
                    "when the client opens. Use Home > Open Roblox and keep BRstrap open.",
                    "• Roblox está cerrado: los archivos ya quedan escritos, pero la aplicación en memoria solo entra " +
                    "cuando se abre el cliente. Usa Inicio > Abrir Roblox y mantén BRstrap abierto."));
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
                sb.AppendLine(Locale.L("Pelo estado atual a aplicação parece saudável: ",
                        "From the current state, applying looks healthy: ",
                        "Según el estado actual, la aplicación parece saludable: ") +
                    s.MemoryApplied + "/" + s.MemoryTotal +
                    Locale.L(" na memória, offsets compatíveis e sem WARN na sessão.",
                        " in memory, compatible offsets and no WARN this session.",
                        " en memoria, offsets compatibles y sin WARN en la sesión."));
                sb.AppendLine(Locale.L("Se uma flag não fizer efeito no jogo:", "If a flag has no effect in the game:",
                    "Si una flag no surte efecto en el juego:"));
                sb.AppendLine(Locale.L("1. Confirme que ela está marcada como ativa em FastFlags (não só salva).",
                    "1. Make sure it is checked as active in FastFlags (not just saved).",
                    "1. Confirma que está marcada como activa en FastFlags (no solo guardada)."));
                sb.AppendLine(Locale.L("2. Teste uma flag por vez; algumas só mudam o visual após reiniciar o Roblox.",
                    "2. Test one flag at a time; some only change the visuals after restarting Roblox.",
                    "2. Prueba una flag a la vez; algunas solo cambian lo visual tras reiniciar Roblox."));
                sb.AppendLine(Locale.L("3. Pergunte \"diagnóstico completo\" ou veja Logs (WARN) para detalhes.",
                    "3. Ask for a \"full diagnostic\" or check Logs (WARN) for details.",
                    "3. Pregunta \"diagnóstico completo\" o mira Logs (WARN) para más detalles."));
            }
            else
            {
                sb.AppendLine(Locale.L("Checklist rápido:", "Quick checklist:", "Lista rápida:"));
                sb.AppendLine(Locale.L("1. Confira se a flag está marcada como ativa (não só salva) em FastFlags.",
                    "1. Check that the flag is marked active (not just saved) in FastFlags.",
                    "1. Comprueba que la flag está marcada como activa (no solo guardada) en FastFlags."));
                sb.AppendLine(Locale.L("2. Reinicie o Roblox com o BRstrap aberto; os arquivos valem na próxima inicialização.",
                    "2. Restart Roblox with BRstrap open; the files take effect on the next launch.",
                    "2. Reinicia Roblox con BRstrap abierto; los archivos rigen en el próximo inicio."));
                sb.AppendLine(Locale.L("3. Veja a página Logs e procure WARN; pergunte \"diagnóstico completo\" para o estado detalhado.",
                    "3. Check the Logs page for WARN; ask for a \"full diagnostic\" for the detailed state.",
                    "3. Mira la página Logs y busca WARN; pregunta \"diagnóstico completo\" para el estado detallado."));
                sb.AppendLine(Locale.L("4. Se uma flag específica quebrou algo, desmarque-a e teste de novo.",
                    "4. If a specific flag broke something, uncheck it and test again.",
                    "4. Si una flag específica rompió algo, desmárcala y prueba de nuevo."));
            }
            return sb.ToString();
        }

        private string VersionAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Versão do Roblox e offsets", "Roblox version and offsets",
                "Versión de Roblox y offsets"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("• Build instalado/ativo: ", "• Installed/active build: ",
                    "• Build instalado/activo: ") +
                (s.RobloxInstalled ? s.InstalledVersion : Locale.L("nenhum", "none", "ninguno")));
            sb.AppendLine(Locale.L("• Cache de offsets: ", "• Offsets cache: ", "• Caché de offsets: ") + s.OffsetsText());
            if (s.PreferredMissing)
                sb.AppendLine(Locale.L("• Versão preferida: ", "• Preferred version: ", "• Versión preferida: ") +
                    s.PreferredVersion +
                    Locale.L(" (não está mais instalada; usando a mais recente)",
                        " (no longer installed; using the latest one)",
                        " (ya no está instalada; usando la más reciente)"));
            if (s.RobloxInstalled && s.OffsetsVersion.Length > 0)
                sb.AppendLine(Locale.L("• Compatibilidade: ", "• Compatibility: ", "• Compatibilidad: ") +
                    (SameVersion(s.InstalledVersion, s.OffsetsVersion)
                        ? Locale.L("offsets compatíveis com o build instalado",
                            "offsets compatible with the installed build",
                            "offsets compatibles con el build instalado")
                        : Locale.L("offsets de outro build (desatualizados)",
                            "offsets from another build (outdated)",
                            "offsets de otro build (desactualizados)")));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "O offsets.json guarda RVAs de um build específico. O cliente resolve FastFlag por nome, " +
                "então o número é informativo, mas um cache ilegível ou de outro build pode atrapalhar.",
                "offsets.json stores RVAs for a specific build. The client resolves FastFlags by name, " +
                "so the number is informational, but an unreadable cache or one from another build can get in the way.",
                "offsets.json guarda RVAs de un build específico. El cliente resuelve FastFlag por nombre, " +
                "así que el número es informativo, pero una caché ilegible o de otro build puede estorbar."));
            sb.AppendLine(Locale.L(
                "• Para refazer o cache: Configurações > Corrigir offsets (apaga o arquivo; a próxima aplicação " +
                "recria a partir do build instalado).",
                "• To rebuild the cache: Settings > Fix offsets (deletes the file; the next apply " +
                "recreates it from the installed build).",
                "• Para rehacer la caché: Configuración > Corregir offsets (borra el archivo; la próxima aplicación " +
                "la recrea a partir del build instalado)."));
            sb.AppendLine(Locale.L(
                "• Para trocar de versão: Configurações > ESCOLHER VERSÃO DO ROBLOX. Feche o Roblox antes de " +
                "instalar ou trocar; a versão escolhida fica salva como preferida.",
                "• To switch versions: Settings > CHOOSE ROBLOX VERSION. Close Roblox before " +
                "installing or switching; the chosen version is saved as preferred.",
                "• Para cambiar de versión: Configuración > ELEGIR VERSIÓN DE ROBLOX. Cierra Roblox antes de " +
                "instalar o cambiar; la versión elegida se guarda como preferida."));
            if (s.PreferredMissing)
                sb.Append(Locale.L(
                    "Sua versão preferida sumiu: escolha uma das instaladas na lista ou desinstale/instale a " +
                    "versão desejada e selecione de novo.",
                    "Your preferred version is gone: pick one of the installed ones from the list or uninstall/install the " +
                    "desired version and select it again.",
                    "Tu versión preferida desapareció: elige una de las instaladas en la lista o desinstala/instala la " +
                    "versión deseada y vuelve a seleccionarla."));
            else if (!s.RobloxInstalled)
                sb.Append(Locale.L(
                    "O Roblox ainda não foi encontrado neste PC; instale-o para o BRstrap localizar o build.",
                    "Roblox has not been found on this PC yet; install it so BRstrap can locate the build.",
                    "Roblox aún no se ha encontrado en este PC; instálalo para que BRstrap localice el build."));
            return sb.ToString();
        }

        private string LaunchAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Roblox não abre", "Roblox will not open", "Roblox no abre"));
            sb.AppendLine();
            if (!s.RobloxInstalled)
            {
                sb.Append(Locale.L(
                    "O BRstrap não encontrou nenhuma instalação do Roblox neste PC. Instale o Roblox primeiro; " +
                    "depois use Início > Abrir Roblox.",
                    "BRstrap did not find any Roblox installation on this PC. Install Roblox first; " +
                    "then use Home > Open Roblox.",
                    "BRstrap no encontró ninguna instalación de Roblox en este PC. Instala Roblox primero; " +
                    "luego usa Inicio > Abrir Roblox."));
                return sb.ToString();
            }
            sb.AppendLine(Locale.L("Agora: Roblox ", "Now: Roblox ", "Ahora: Roblox ") +
                (s.RobloxRunning > 0 ? Locale.L("rodando", "running", "en ejecución")
                    : Locale.L("parado", "stopped", "detenido")) +
                " · build " + s.InstalledVersion +
                (s.PreferredMissing
                    ? Locale.L(" · versão preferida ", " · preferred version ", " · versión preferida ") +
                      s.PreferredVersion + Locale.L(" ausente", " missing", " ausente")
                    : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine(Locale.L("Passos:", "Steps:", "Pasos:"));
            if (s.PreferredMissing)
                sb.AppendLine(Locale.L(
                    "1. Sua versão preferida não está instalada. Abra Configurações e escolha uma versão instalada " +
                    "ou instale a desejada.",
                    "1. Your preferred version is not installed. Open Settings and pick an installed version " +
                    "or install the one you want.",
                    "1. Tu versión preferida no está instalada. Abre Configuración y elige una versión instalada " +
                    "o instala la deseada."));
            if (s.RobloxRunning == 0)
                sb.AppendLine(Locale.L(
                    "2. Use Início > Abrir Roblox. Se a abertura falhar, o motivo entra em Logs como " +
                    "WARN \"falha ao abrir o Roblox\".",
                    "2. Use Home > Open Roblox. If launching fails, the reason is logged in Logs as " +
                    "WARN \"failed to open Roblox\".",
                    "2. Usa Inicio > Abrir Roblox. Si la apertura falla, el motivo entra en Logs como " +
                    "WARN \"fallo al abrir Roblox\"."));
            else
                sb.AppendLine(Locale.L("2. Já existe um Roblox rodando; feche-o antes de tentar abrir de novo.",
                    "2. A Roblox instance is already running; close it before trying to open it again.",
                    "2. Ya hay un Roblox en ejecución; ciérralo antes de intentar abrirlo de nuevo."));
            sb.AppendLine(Locale.L(
                "3. Teste limpo: feche o BRstrap normalmente (ele limpa as flags e restaura cap/qualidade) e " +
                "abra o Roblox sozinho. Se abrir, alguma flag ou o cap está causando o fechamento.",
                "3. Clean test: close BRstrap normally (it clears the flags and restores cap/quality) and " +
                "open Roblox by itself. If it opens, some flag or the cap is causing the crash.",
                "3. Prueba limpia: cierra BRstrap normalmente (limpia las flags y restaura cap/calidad) y " +
                "abre Roblox solo. Si abre, alguna flag o el límite está causando el cierre."));
            sb.AppendLine(Locale.L(
                "4. Se o problema começou depois de uma flag nova, desmarque as últimas flags adicionadas e " +
                "reabra o Roblox pelo BRstrap.",
                "4. If the problem started after a new flag, uncheck the last flags you added and " +
                "reopen Roblox through BRstrap.",
                "4. Si el problema empezó después de una flag nueva, desmarca las últimas flags añadidas y " +
                "vuelve a abrir Roblox desde BRstrap."));
            return sb.ToString();
        }

        private string OpenRobloxAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Abrir o Roblox pelo BRstrap", "Opening Roblox through BRstrap",
                "Abrir Roblox desde BRstrap"));
            sb.AppendLine();
            if (!s.RobloxInstalled)
            {
                sb.Append(Locale.L(
                    "O BRstrap não encontrou nenhuma instalação do Roblox neste PC. Instale o Roblox primeiro; " +
                    "depois use Início > Abrir Roblox.",
                    "BRstrap did not find any Roblox installation on this PC. Install Roblox first; " +
                    "then use Home > Open Roblox.",
                    "BRstrap no encontró ninguna instalación de Roblox en este PC. Instala Roblox primero; " +
                    "luego usa Inicio > Abrir Roblox."));
                return sb.ToString();
            }
            sb.AppendLine(Locale.L("Agora: Roblox ", "Now: Roblox ", "Ahora: Roblox ") +
                (s.RobloxRunning > 0 ? Locale.L("rodando", "running", "en ejecución")
                    : Locale.L("parado", "stopped", "detenido")) +
                " · build " + s.InstalledVersion +
                " · " + s.EnabledFlags + Locale.L(" flag(s) ativa(s) de ", " active flag(s) of ",
                    " flag(s) activa(s) de ") + s.SavedFlags + Locale.L(" salva(s)", " saved", " guardada(s)") +
                (s.FrameCap > 0 ? " · framecap " + s.FrameCap.ToString(CultureInfo.InvariantCulture) : string.Empty) +
                (s.PreferredMissing
                    ? Locale.L(" · versão preferida ", " · preferred version ", " · versión preferida ") +
                      s.PreferredVersion + Locale.L(" ausente", " missing", " ausente")
                    : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine(Locale.L("Passos:", "Steps:", "Pasos:"));
            sb.AppendLine(Locale.L(
                "1. Em Início, clique em Abrir Roblox: ele inicia a instalação selecionada (ou a mais recente).",
                "1. On Home, click Open Roblox: it launches the selected installation (or the latest one).",
                "1. En Inicio, haz clic en Abrir Roblox: inicia la instalación seleccionada (o la más reciente)."));
            sb.AppendLine(Locale.L(
                "2. Antes de abrir, deixe as flags marcadas como ativas em FastFlags e clique em Aplicar no Roblox " +
                "(ou use Aplicar flags em Início) para gravar os arquivos ClientAppSettings.",
                "2. Before opening, leave the flags checked as active in FastFlags and click Apply to Roblox " +
                "(or use Apply flags on Home) to write the ClientAppSettings files.",
                "2. Antes de abrir, deja las flags marcadas como activas en FastFlags y haz clic en Aplicar en Roblox " +
                "(o usa Aplicar flags en Inicio) para escribir los archivos ClientAppSettings."));
            sb.AppendLine(Locale.L(
                "3. Mantenha o BRstrap aberto: com o Roblox rodando, ele sincroniza a memória e reaplica " +
                "conforme o auto-reapply.",
                "3. Keep BRstrap open: while Roblox is running, it syncs memory and reapplies " +
                "according to auto-reapply.",
                "3. Mantén BRstrap abierto: con Roblox en ejecución, sincroniza la memoria y reaplica " +
                "según el auto-reapply."));
            sb.AppendLine(Locale.L(
                "4. Para as flags e o framecap entrarem sozinhos na próxima abertura, ligue 'aplicar ao abrir o " +
                "Roblox' ou auto-reapply em Início.",
                "4. For the flags and framecap to kick in on the next launch, turn on 'apply when Roblox opens' " +
                "or auto-reapply on Home.",
                "4. Para que las flags y el framecap entren solos en la próxima apertura, activa 'aplicar al abrir " +
                "Roblox' o auto-reapply en Inicio."));
            sb.AppendLine();
            if (s.RobloxRunning > 0)
                sb.Append(Locale.L(
                    "O Roblox já está aberto: para pegar valores novos de arquivo/framecap, feche-o e abra de novo " +
                    "pelo BRstrap. Para reaplicar só na memória agora, use Aplicar no Roblox em FastFlags.",
                    "Roblox is already open: to pick up new file/framecap values, close it and open it again " +
                    "through BRstrap. To reapply memory only right now, use Apply to Roblox in FastFlags.",
                    "Roblox ya está abierto: para tomar valores nuevos de archivo/framecap, ciérralo y vuelve a abrirlo " +
                    "desde BRstrap. Para reaplicar solo en memoria ahora, usa Aplicar en Roblox en FastFlags."));
            else if (s.EnabledFlags == 0 && s.FrameCap == 0)
                sb.Append(Locale.L(
                    "Você ainda não tem flags ativas nem framecap definido: adicione flags em FastFlags ou defina " +
                    "um framecap em Início antes de abrir.",
                    "You do not have active flags or a framecap set yet: add flags in FastFlags or set " +
                    "a framecap on Home before opening.",
                    "Todavía no tienes flags activas ni framecap definido: añade flags en FastFlags o define " +
                    "un framecap en Inicio antes de abrir."));
            else if (s.PresetOnly && s.Presets == 0)
                sb.Append(Locale.L(
                    "Atenção: o modo presets está ligado e não há preset salvo; nenhuma flag de preset será aplicada (o framecap, se definido, continua valendo). Desligue o " +
                    "modo em Configurações ou salve um preset.",
                    "Note: presets-only mode is on and no preset is saved; no preset flag will be applied (the framecap, if set, still applies). Turn the " +
                    "mode off in Settings or save a preset.",
                    "Atención: el modo presets está activado y no hay preset guardado; no se aplicará ninguna flag de preset (el framecap, si está definido, sigue valiendo). Desactiva el " +
                    "modo en Configuración o guarda un preset."));
            else
                sb.Append(Locale.L(
                    "Agora é só clicar em Início > Abrir Roblox. O jogo abre normalmente; o BRstrap continua " +
                    "aplicando as flags enquanto estiver aberto.",
                    "Now just click Home > Open Roblox. The game opens normally; BRstrap keeps " +
                    "applying the flags while it is open.",
                    "Ahora solo haz clic en Inicio > Abrir Roblox. El juego abre normalmente; BRstrap sigue " +
                    "aplicando las flags mientras esté abierto."));
            return sb.ToString();
        }

        private string UninstallAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Desinstalar o BRstrap", "Uninstalling BRstrap", "Desinstalar BRstrap"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "• Feche o BRstrap normalmente antes: ao sair, ele remove as flags dos ClientAppSettings e " +
                "restaura o FramerateCap e a qualidade gráfica do Roblox.",
                "• Close BRstrap normally first: on exit, it removes the flags from ClientAppSettings and " +
                "restores Roblox's FramerateCap and graphics quality.",
                "• Cierra BRstrap normalmente antes: al salir, quita las flags de ClientAppSettings y " +
                "restaura el FramerateCap y la calidad gráfica de Roblox."));
            sb.AppendLine(Locale.L(
                "• Pelo instalador: abra BRstrap-Setup-3.0.exe e clique em Desinstalar. Ele remove o " +
                "aplicativo e os atalhos (Menu Iniciar e Área de Trabalho) e depois pergunta se você quer apagar " +
                "configurações, backups e logs.",
                "• Through the installer: open BRstrap-Setup-3.0.exe and click Uninstall. It removes the " +
                "app and the shortcuts (Start Menu and Desktop) and then asks whether you want to delete " +
                "settings, backups and logs.",
                "• Desde el instalador: abre BRstrap-Setup-3.0.exe y haz clic en Desinstalar. Quita la " +
                "aplicación y los accesos directos (Menú Inicio y Escritorio) y luego pregunta si quieres borrar " +
                "ajustes, copias de seguridad y registros."));
            sb.AppendLine(Locale.L(
                "• Manual: apague a pasta %LOCALAPPDATA%\\Programs\\BRStrap e os atalhos BRstrap.lnk do Menu " +
                "Iniciar/Área de Trabalho. Se quiser apagar também os dados (flags, presets, backups e logs), " +
                "apague %LOCALAPPDATA%\\BRStrap.",
                "• Manual: delete the %LOCALAPPDATA%\\Programs\\BRStrap folder and the BRstrap.lnk shortcuts in the " +
                "Start Menu/Desktop. If you also want to delete the data (flags, presets, backups and logs), " +
                "delete %LOCALAPPDATA%\\BRStrap.",
                "• Manual: borra la carpeta %LOCALAPPDATA%\\Programs\\BRStrap y los accesos directos BRstrap.lnk del Menú " +
                "Inicio/Escritorio. Si también quieres borrar los datos (flags, presets, copias y registros), " +
                "borra %LOCALAPPDATA%\\BRStrap."));
            sb.AppendLine(Locale.L(
                "• O Roblox não é alterado: depois de fechar o BRstrap, o cliente volta a usar os arquivos " +
                "originais restaurados.",
                "• Roblox itself is not modified: after closing BRstrap, the client goes back to using the " +
                "restored original files.",
                "• Roblox no se modifica: después de cerrar BRstrap, el cliente vuelve a usar los archivos " +
                "originales restaurados."));
            sb.AppendLine();
            if (s.JournalPresent)
                sb.Append(Locale.L(
                    "Há uma sessão com journal ativo agora; feche o BRstrap pela janela (ou encerre pelo botão " +
                    "de fechar) antes de apagar as pastas, para a limpeza das flags acontecer.",
                    "There is a session with an active journal right now; close BRstrap from the window (or via the " +
                    "close button) before deleting the folders, so the flags get cleaned up.",
                    "Hay una sesión con journal activo ahora; cierra BRstrap desde la ventana (o con el botón " +
                    "de cerrar) antes de borrar las carpetas, para que ocurra la limpieza de las flags."));
            else
                sb.Append(Locale.L(
                    "Nenhuma sessão ativa com journal neste momento; pode desinstalar com segurança por qualquer " +
                    "um dos caminhos acima.",
                    "No active session with a journal right now; you can safely uninstall through any " +
                    "of the paths above.",
                    "Ninguna sesión activa con journal en este momento; puedes desinstalar con seguridad por cualquiera " +
                    "de las rutas anteriores."));
            return sb.ToString();
        }

        private string PresetAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Modo presets", "Presets mode", "Modo presets"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Agora: modo presets ", "Now: presets mode ", "Ahora: modo presets ") +
                (s.PresetOnly ? Locale.L("LIGADO", "ON", "ACTIVADO")
                    : Locale.L("desligado", "off", "desactivado")) +
                Locale.L(" · presets salvos: ", " · saved presets: ", " · presets guardados: ") + s.Presets +
                (s.ActivePreset.Length > 0
                    ? Locale.L(" · preset ativo: ", " · active preset: ", " · preset activo: ") + s.ActivePreset
                    : string.Empty) + ".");
            sb.AppendLine();
            sb.AppendLine(Locale.L("Com o Modo preset BR ligado (Configurações > APLICAÇÃO > Modo preset BR):",
                "With BR preset mode on (Settings > APPLICATION > BR preset mode):",
                "Con el Modo preset BR activado (Configuración > APLICACIÓN > Modo preset BR):"));
            sb.AppendLine(Locale.L(
                "• só flags que existem em algum preset salvo são aplicadas na memória e no ClientAppSettings (o overlay do framecap da Home continua entrando);",
                "• only flags that exist in a saved preset are applied to memory and ClientAppSettings (the Home framecap overlay still goes in);",
                "• solo las flags que existen en algún preset guardado se aplican en memoria y en ClientAppSettings (el overlay del framecap de Inicio sigue entrando);"));
            sb.AppendLine(Locale.L("• flags marcadas fora de preset são ignoradas e aparecem no log;",
                "• flags checked outside a preset are ignored and show up in the log;",
                "• las flags marcadas fuera de preset se ignoran y aparecen en el log;"));
            sb.AppendLine(Locale.L(
                "• a página FastFlags fica somente leitura: editar valores, adicionar e importar ficam bloqueados;",
                "• the FastFlags page becomes read-only: editing values, adding and importing are locked;",
                "• la página FastFlags queda en solo lectura: editar valores, añadir e importar quedan bloqueados;"));
            sb.AppendLine(Locale.L("• o framecap da Home continua livre e pode ser alterado normalmente.",
                "• the Home framecap stays free and can be changed normally.",
                "• el framecap de Inicio sigue libre y se puede cambiar normalmente."));
            sb.AppendLine();
            if (s.PresetOnly && s.Presets == 0)
                sb.Append(Locale.L(
                    "Você está com o modo ligado e nenhum preset salvo: nenhuma flag de preset será aplicada (o framecap da Home continua livre). Desligue o toggle em " +
                    "Configurações ou salve um preset na página Presets.",
                    "The mode is on and no preset is saved: no preset flag will be applied (the Home framecap stays free). Turn the toggle off in " +
                    "Settings or save a preset on the Presets page.",
                    "Tienes el modo activado y ningún preset guardado: no se aplicará ninguna flag de preset (el framecap de Inicio sigue libre). Desactiva el interruptor en " +
                    "Configuración o guarda un preset en la página Presets."));
            else if (s.PresetOnly)
                sb.Append(Locale.L(
                    "Para carregar flags: abra Presets, escolha um preset e use Carregar. Para voltar ao modo livre, " +
                    "desligue o toggle em Configurações > Aplicação.",
                    "To load flags: open Presets, pick a preset and use Load. To go back to free mode, " +
                    "turn the toggle off in Settings > Application.",
                    "Para cargar flags: abre Presets, elige un preset y usa Cargar. Para volver al modo libre, " +
                    "desactiva el interruptor en Configuración > Aplicación."));
            else
                sb.Append(Locale.L(
                    "Para usar o modo, salve um preset na página Presets e ligue o toggle em Configurações > Aplicação.",
                    "To use the mode, save a preset on the Presets page and turn the toggle on in Settings > Application.",
                    "Para usar el modo, guarda un preset en la página Presets y activa el interruptor en Configuración > Aplicación."));
            return sb.ToString();
        }

        private string BackupAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Backups (somente salvar)", "Backups (save only)", "Copias (solo guardar)"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Agora: ", "Now: ", "Ahora: ") + (s.BackupCount == 0
                    ? Locale.L("nenhum backup salvo", "no backups saved", "ninguna copia guardada")
                    : s.BackupCount + Locale.L(" backup(s) salvo(s)", " backup(s) saved", " copia(s) guardada(s)")) + ".");
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "• Antes de cada gravação, o BRstrap copia os ClientAppSettings atuais com um manifesto na pasta " +
                "backups (em %LOCALAPPDATA%\\BRStrap\\backups).",
                "• Before every write, BRstrap copies the current ClientAppSettings with a manifest into the " +
                "backups folder (in %LOCALAPPDATA%\\BRStrap\\backups).",
                "• Antes de cada escritura, BRstrap copia los ClientAppSettings actuales con un manifiesto en la carpeta " +
                "backups (en %LOCALAPPDATA%\\BRStrap\\backups)."));
            sb.AppendLine(Locale.L(
                "• Em Configurações > BACKUP dá para salvar um backup agora; a interface só salva e abre as pastas, " +
                "não restaura backups.",
                "• In Settings > BACKUP you can save a backup now; the interface only saves and opens the " +
                "folders, it does not restore backups.",
                "• En Configuración > BACKUP puedes guardar una copia ahora; la interfaz solo guarda y abre las " +
                "carpetas, no restaura copias."));
            sb.AppendLine(Locale.L("• O backup guarda os arquivos, não o conjunto de flags salvo em flags.json.",
                "• The backup stores the files, not the flag set saved in flags.json.",
                "• La copia guarda los archivos, no el conjunto de flags guardado en flags.json."));
            return sb.ToString();
        }

        private string DiscordAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Atividade no Discord", "Discord activity", "Actividad en Discord"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "O BRstrap pode mostrar atividade no Discord enquanto o app está aberto: status do Roblox, contagem de flags e tempo de sessão. O Discord vê só a contagem de flags; os nomes completos ficam locais.",
                "BRstrap can show Discord activity while the app is open: Roblox status, flag count and session time. Discord only sees the flag count; full names stay local.",
                "BRstrap puede mostrar actividad en Discord mientras la app está abierta: estado de Roblox, recuento de flags y tiempo de sesión. Discord solo ve el recuento de flags; los nombres completos quedan locales."));
            sb.AppendLine();
            sb.AppendLine(Locale.L("• Ligue/desligue em Configurações > DISCORD > Atividade no Discord.",
                "• Turn it on/off in Settings > DISCORD > Discord activity.",
                "• Actívalo/desactívalo en Configuración > DISCORD > Actividad en Discord."));
            sb.AppendLine(Locale.L(
                "• O Discord precisa estar aberto e com a atividade de jogo permitida; pode levar alguns " +
                "segundos para aparecer.",
                "• Discord must be open and game activity allowed; it may take a few " +
                "seconds to show up.",
                "• Discord debe estar abierto y con la actividad de juego permitida; puede tardar unos " +
                "segundos en aparecer."));
            sb.AppendLine(Locale.L("• Os ícones dos servidores alternam a cada 10 segundos.",
                "• The server icons rotate every 10 seconds.",
                "• Los iconos de los servidores rotan cada 10 segundos."));
            return sb.ToString();
        }

        private string LogsAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Logs e erros", "Logs and errors", "Logs y errores"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("A página Logs mostra os eventos desta sessão e os arquivos diários em ",
                "The Logs page shows this session's events and the daily files in ",
                "La página Logs muestra los eventos de esta sesión y los archivos diarios en ") +
                "%LOCALAPPDATA%\\BRStrap\\logs.");
            sb.AppendLine();
            sb.AppendLine(Locale.L("• Use a busca e o filtro de nível (INFO, WARN, OK) para achar o trecho do problema.",
                "• Use the search box and level filter (INFO, WARN, OK) to find the problem section.",
                "• Usa la búsqueda y el filtro de nivel (INFO, WARN, OK) para encontrar el tramo del problema."));
            sb.AppendLine(Locale.L("• O toggle de fundo branco só muda a leitura; Limpar apaga os logs da sessão e os arquivos.",
                "• The white background toggle only changes readability; Clear deletes the session logs and the files.",
                "• El interruptor de fondo blanco solo cambia la lectura; Limpiar borra los logs de la sesión y los archivos."));
            sb.AppendLine(Locale.L("• Nesta sessão: ", "• This session: ", "• En esta sesión: ") + s.WarnLogs +
                Locale.L(" aviso(s) WARN.", " WARN warning(s).", " aviso(s) WARN."));
            if (s.RecentWarnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(Locale.L("Últimos avisos:", "Latest warnings:", "Últimos avisos:"));
                for (int i = 0; i < s.RecentWarnings.Count && i < 3; i++)
                    sb.AppendLine("• " + Truncate(s.RecentWarnings[i], 160));
            }
            return sb.ToString();
        }

        private string UpdateAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Atualizações do BRstrap", "BRstrap updates", "Actualizaciones de BRstrap"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "• A página Atualizar consulta a última release em github.com/S7hu/BRstrap e compara com a " +
                "versão instalada (v",
                "• The Update page checks the latest release at github.com/S7hu/BRstrap and compares it with the " +
                "installed version (v",
                "• La página Actualizar consulta la última release en github.com/S7hu/BRstrap y la compara con la " +
                "versión instalada (v") + AppVersionText() + ").");
            sb.AppendLine(Locale.L(
                "• Baixar e instalar fecha o BRstrap, instala a nova versão e reabre o app; suas configurações, " +
                "backups e logs são mantidos.",
                "• Download and install closes BRstrap, installs the new version and reopens the app; your settings, " +
                "backups and logs are kept.",
                "• Descargar e instalar cierra BRstrap, instala la nueva versión y vuelve a abrir la app; tus ajustes, " +
                "copias de seguridad y registros se conservan."));
            sb.AppendLine(Locale.L(
                "• O toggle 'verificar ao abrir' (desligado por padrão) e o botão Verificar agora " +
                "ficam na página Atualizar.",
                "• The 'check on launch' toggle (off by default) and the Check now button " +
                "are on the Update page.",
                "• El interruptor 'comprobar al abrir' (desactivado por defecto) y el botón Comprobar ahora " +
                "están en la página Actualizar."));
            return sb.ToString();
        }

        private string MonitorAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Segurança e integridade", "Safety and integrity", "Seguridad e integridad"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "O BRstrap não altera o executável do Roblox e não contorna proteções, integridade ou restrições do cliente.",
                "BRstrap does not modify the Roblox executable and does not bypass client protections, integrity or restrictions.",
                "BRstrap no modifica el ejecutable de Roblox y no elude protecciones, integridad ni restricciones del cliente."));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "O BRstrap registra apenas diagnósticos locais do próprio app (logs e status). Nada é enviado para fora.",
                "BRstrap only records local diagnostics of the app itself (logs and status). Nothing is sent out.",
                "BRstrap solo registra diagnósticos locales de la propia app (logs y estado). Nada se envía fuera."));
            return sb.ToString();
        }
        private string CleanupAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Limpeza ao fechar o BRstrap", "Cleanup when BRstrap closes",
                "Limpieza al cerrar BRstrap"));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "• Enquanto o BRstrap está aberto, as flags ficam gravadas nos alvos e na memória do Roblox.",
                "• While BRstrap is open, the flags stay written to the targets and to Roblox memory.",
                "• Mientras BRstrap está abierto, las flags quedan escritas en los destinos y en la memoria de Roblox."));
            sb.AppendLine(Locale.L(
                "• Ao fechar normalmente (ou no desligamento do Windows), o BRstrap remove todas as flags dos " +
                "ClientAppSettings e restaura FramerateCap e qualidade gráfica originais. Assim o Roblox inicia limpo " +
                "sem o BRstrap.",
                "• On a normal close (or Windows shutdown), BRstrap removes all flags from " +
                "ClientAppSettings and restores the original FramerateCap and graphics quality. That way Roblox starts clean " +
                "without BRstrap.",
                "• Al cerrar normalmente (o al apagar Windows), BRstrap quita todas las flags de " +
                "ClientAppSettings y restaura el FramerateCap y la calidad gráfica originales. Así Roblox inicia limpio " +
                "sin BRstrap."));
            sb.AppendLine(Locale.L("• Sessão agora: ", "• Session now: ", "• Sesión ahora: ") +
                (s.JournalPresent
                    ? Locale.L("com journal ativo", "with active journal", "con journal activo")
                    : Locale.L("sem journal ativo", "without active journal", "sin journal activo")) + ".");
            sb.AppendLine(Locale.L(
                "• Se o processo for morto à força (Gerenciador de Tarefas), as flags podem ficar até o próximo " +
                "abrir/fechar do BRstrap, que limpa de novo.",
                "• If the process is killed forcefully (Task Manager), the flags may stay until the next " +
                "open/close of BRstrap, which cleans up again.",
                "• Si el proceso se mata a la fuerza (Administrador de tareas), las flags pueden quedar hasta la próxima " +
                "apertura/cierre de BRstrap, que limpia de nuevo."));
            sb.AppendLine(Locale.L("• O conjunto salvo em flags.json não é apagado; ele volta na próxima abertura.",
                "• The set saved in flags.json is not deleted; it comes back on the next launch.",
                "• El conjunto guardado en flags.json no se borra; vuelve en la próxima apertura."));
            return sb.ToString();
        }

        private string CustomizationAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Customização", "Customization", "Personalización"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Na página Customização você ajusta:", "On the Customization page you can adjust:",
                "En la página Personalización puedes ajustar:"));
            sb.AppendLine(Locale.L("• cor dos botões (paleta HSV e hexadecimal) e cor secundária;",
                "• button color (HSV and hex palette) and secondary color;",
                "• color de los botones (paleta HSV y hexadecimal) y color secundario;"));
            sb.AppendLine(Locale.L(
                "• efeito vidro (janela translúcida com blur do Windows; se o sistema não suportar, as " +
                "superfícies ficam translúcidas sem quebrar);",
                "• glass effect (translucent window with Windows blur; if the system does not support it, the " +
                "surfaces stay translucent without breaking);",
                "• efecto cristal (ventana translúcida con desenfoque de Windows; si el sistema no lo admite, las " +
                "superficies quedan translúcidas sin romperse);"));
            sb.AppendLine(Locale.L(
                "• fundo do strap: imagem PNG/JPG/BMP ou GIF animado, com controle de escurecimento;",
                "• strap background: PNG/JPG/BMP image or animated GIF, with a dimming control;",
                "• fondo del strap: imagen PNG/JPG/BMP o GIF animado, con control de oscurecimiento;"));
            sb.AppendLine(Locale.L(
                "• formato da janela: Horizontal (navegação no topo) ou Vertical (navegação lateral).",
                "• window layout: Horizontal (top navigation) or Vertical (side navigation).",
                "• formato de la ventana: Horizontal (navegación arriba) o Vertical (navegación lateral)."));
            sb.AppendLine();
            sb.Append(Locale.L("Tudo fica salvo em settings.json e volta na próxima abertura.",
                "Everything is saved in settings.json and comes back on the next launch.",
                "Todo queda guardado en settings.json y vuelve en la próxima apertura."));
            return sb.ToString();
        }

        private string PathsAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Onde ficam os dados e os arquivos", "Where the data and files live",
                "Dónde están los datos y los archivos"));
            sb.AppendLine();
            sb.AppendLine("%LOCALAPPDATA%\\BRStrap\\");
            sb.AppendLine(Locale.L("• flags.json — conjunto salvo", "• flags.json — saved flag set",
                "• flags.json — conjunto guardado"));
            sb.AppendLine(Locale.L("• applied.json — journal da sessão ativa", "• applied.json — active session journal",
                "• applied.json — journal de la sesión activa"));
            sb.AppendLine(Locale.L("• settings.json — preferências do app", "• settings.json — app preferences",
                "• settings.json — preferencias de la app"));
            sb.AppendLine(Locale.L("• global-settings.json — backup de FramerateCap e qualidade originais",
                "• global-settings.json — backup of original FramerateCap and quality",
                "• global-settings.json — copia del FramerateCap y la calidad originales"));
            sb.AppendLine(Locale.L("• presets\\ — presets nomeados", "• presets\\ — named presets",
                "• presets\\ — presets con nombre"));
            sb.AppendLine(Locale.L("• backups\\ — cópias antes de cada gravação e ao salvar na página, com manifesto",
                "• backups\\ — copies before every write and when saving on the page, with a manifest",
                "• backups\\ — copias antes de cada escritura y al guardar en la página, con manifiesto"));
            sb.AppendLine(Locale.L("• logs\\ — log diário de eventos", "• logs\\ — daily event log",
                "• logs\\ — log diario de eventos"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Alvos gravados (Configurações > ONDE GRAVA mostra cada um e se existe):",
                "Written targets (Settings > WHERE IT WRITES shows each one and whether it exists):",
                "Destinos escritos (Configuración > DÓNDE ESCRIBE muestra cada uno y si existe):"));
            sb.AppendLine("• %LOCALAPPDATA%\\Roblox\\ClientSettings\\ClientAppSettings.json/.txt");
            sb.AppendLine("• %LOCALAPPDATA%\\Roblox\\Versions\\version-*\\ClientSettings\\ClientAppSettings.json/.txt");
            sb.AppendLine(Locale.L("• %LOCALAPPDATA%\\Bloxstrap\\ClientSettings\\ClientAppSettings.json/.txt, se existir",
                "• %LOCALAPPDATA%\\Bloxstrap\\ClientSettings\\ClientAppSettings.json/.txt, if present",
                "• %LOCALAPPDATA%\\Bloxstrap\\ClientSettings\\ClientAppSettings.json/.txt, si existe"));
            return sb.ToString();
        }

        private string FastFlagsAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("O que são FastFlags", "What FastFlags are", "Qué son las FastFlags"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("FastFlags são chaves de configuração do cliente Roblox (Bool, Int ou String). O BRstrap " +
                    "trabalha com o catálogo offsets.json (",
                    "FastFlags are Roblox client configuration keys (Bool, Int or String). BRstrap " +
                    "works with the offsets.json catalog (",
                    "Las FastFlags son claves de configuración del cliente Roblox (Bool, Int o String). BRstrap " +
                    "trabaja con el catálogo offsets.json (") +
                _state.Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) +
                Locale.L(" nomes com RVA) e com as flags que você salva em flags.json.",
                    " names with RVA) and with the flags you save in flags.json.",
                    " nombres con RVA) y con las flags que guardas en flags.json."));
            sb.AppendLine();
            sb.AppendLine(Locale.L(
                "• Ao aplicar, o BRstrap grava ClientAppSettings.json/.txt nos alvos e aplica na tabela de flags " +
                "do Roblox em execução quando o cliente está aberto.",
                "• On apply, BRstrap writes ClientAppSettings.json/.txt to the targets and applies to the running " +
                "Roblox flag table when the client is open.",
                "• Al aplicar, BRstrap escribe ClientAppSettings.json/.txt en los destinos y aplica en la tabla de flags " +
                "de Roblox en ejecución cuando el cliente está abierto."));
            sb.AppendLine(Locale.L(
                "• Os arquivos valem na próxima inicialização do Roblox; a memória tenta valer na sessão atual.",
                "• The files take effect on the next Roblox launch; memory tries to apply in the current session.",
                "• Los archivos rigen en el próximo inicio de Roblox; la memoria intenta regir en la sesión actual."));
            sb.AppendLine(Locale.L(
                "• Ao fechar o BRstrap, as flags são limpas dos alvos e o cap/qualidade originais são restaurados.",
                "• When BRstrap closes, the flags are cleared from the targets and the original cap/quality are restored.",
                "• Al cerrar BRstrap, las flags se limpian de los destinos y se restauran el límite y la calidad originales."));
            sb.AppendLine();
            sb.Append(Locale.L(
                "Para entender uma flag específica, envie o nome dela (ex.: DFIntDebugFRMQualityLevelOverride). " +
                "Muitas flags são experimentais: teste uma por vez e anote o que mudou.",
                "To understand a specific flag, send its name (e.g. DFIntDebugFRMQualityLevelOverride). " +
                "Many flags are experimental: test one at a time and note what changed.",
                "Para entender una flag específica, envía su nombre (ej.: DFIntDebugFRMQualityLevelOverride). " +
                "Muchas flags son experimentales: prueba una a la vez y anota qué cambió."));
            return sb.ToString();
        }

        private string GeneralAnswer(AssistantSnapshot s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("Como o BRstrap pode ajudar", "How BRstrap can help", "Cómo puede ayudar BRstrap"));
            sb.AppendLine();
            sb.AppendLine(Locale.L("Estado: ", "Status: ", "Estado: ") + (s.RobloxInstalled
                    ? "Roblox " + (s.RobloxRunning > 0 ? Locale.L("rodando", "running", "en ejecución")
                            : Locale.L("parado", "stopped", "detenido")) + " · build " + s.InstalledVersion
                    : Locale.L("Roblox não instalado", "Roblox not installed", "Roblox no instalado")) +
                " · " + s.SavedFlags + Locale.L(" flags salvas (", " flags saved (", " flags guardadas (") +
                s.EnabledFlags + Locale.L(" ativas) · offsets ", " active) · offsets ", " activas) · offsets ") +
                s.OffsetsText() + ".");
            sb.AppendLine();
            sb.AppendLine(Locale.L("• FastFlags: adicionar/editar/importar flags, aplicar no Roblox, salvar o conjunto.",
                "• FastFlags: add/edit/import flags, apply to Roblox, save the set.",
                "• FastFlags: añadir/editar/importar flags, aplicar en Roblox, guardar el conjunto."));
            sb.AppendLine(Locale.L("• Presets: conjuntos nomeados; com o modo presets, só o que está em preset é aplicado.",
                "• Presets: named sets; with presets mode, only what is in a preset is applied.",
                "• Presets: conjuntos con nombre; con el modo presets, solo se aplica lo que está en un preset."));
            sb.AppendLine(Locale.L("• Início: status, atalhos, auto-reapply, framerate cap, console de logs.",
                "• Home: status, shortcuts, auto-reapply, framerate cap, log console.",
                "• Inicio: estado, accesos directos, auto-reapply, framerate cap, consola de logs."));
            sb.AppendLine(Locale.L("• Configurações: versão do Roblox/offsets, modo presets, Discord, onde grava, backups, catálogo.",
                "• Settings: Roblox version/offsets, presets mode, Discord, where it writes, backups, catalog.",
                "• Configuración: versión de Roblox/offsets, modo presets, Discord, dónde escribe, copias, catálogo."));
            sb.AppendLine(Locale.L("• Logs: eventos da sessão e arquivos diários; WARN indica problemas.",
                "• Logs: session events and daily files; WARN indicates problems.",
                "• Logs: eventos de la sesión y archivos diarios; WARN indica problemas."));
            sb.AppendLine(Locale.L("• Suporte: Discord e servidores da comunidade; Atualizar: releases no GitHub.",
                "• Support: Discord and community servers; Update: GitHub releases.",
                "• Soporte: Discord y servidores de la comunidad; Actualizar: releases en GitHub."));
            sb.AppendLine();
            sb.Append(Locale.L(
                "Pergunte o nome de uma flag, ou descreva um problema (ex.: \"não aplica\", \"framecap não mudou\").",
                "Ask for a flag name, or describe a problem (e.g. \"not applying\", \"framecap did not change\").",
                "Pregunta el nombre de una flag, o describe un problema (ej.: \"no aplica\", \"framecap no cambió\")."));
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
                    ? Locale.L("DF (variante dinâmica)", "DF (dynamic variant)", "DF (variante dinámica)")
                    : Locale.L("F (padrão)", "F (standard)", "F (estándar)");
                sb.AppendLine(Locale.L("Prefixo: ", "Prefix: ", "Prefijo: ") + prefix +
                    Locale.L(" · família ", " · family ", " · familia ") + family +
                    Locale.L(" · tipo esperado: ", " · expected type: ", " · tipo esperado: ") +
                    TypeDisplay(TypeTextFor(full, info, entry)) + ".");
            }
            else
            {
                sb.AppendLine(Locale.L("Tipo: ", "Type: ", "Tipo: ") +
                    TypeDisplay(TypeTextFor(full, info, entry)) +
                    Locale.L(" (sem prefixo F/DF no nome; o tipo pode ser ajustado no campo Tipo).",
                        " (no F/DF prefix in the name; the type can be adjusted in the Type field).",
                        " (sin prefijo F/DF en el nombre; el tipo puede ajustarse en el campo Tipo)."));
            }

            if (info != null)
                sb.AppendLine(Locale.L("Catálogo: encontrada · RVA 0x", "Catalog: found · RVA 0x",
                        "Catálogo: encontrada · RVA 0x") +
                    info.Offset.ToString("X", CultureInfo.InvariantCulture) + ".");
            else
                sb.AppendLine(Locale.L(
                    "Catálogo: não está no offsets.json (pode ser flag personalizada ou fora deste catálogo).",
                    "Catalog: not in offsets.json (it may be a custom flag or outside this catalog).",
                    "Catálogo: no está en offsets.json (puede ser una flag personalizada o fuera de este catálogo)."));

            if (entry != null)
                sb.AppendLine(Locale.L("Sua lista: ", "Your list: ", "Tu lista: ") +
                    (entry.Include ? Locale.L("ativa", "active", "activa")
                        : Locale.L("salva, mas desmarcada", "saved, but unchecked", "guardada, pero desmarcada")) +
                    Locale.L(" · valor \"", " · value \"", " · valor \"") + entry.Value + "\"" +
                    Locale.L(" · tipo ", " · type ", " · tipo ") + entry.TypeLabel + ".");
            else
                sb.AppendLine(Locale.L("Sua lista: não adicionada.", "Your list: not added.",
                    "Tu lista: no añadida."));

            sb.AppendLine();
            if (known != null)
            {
                sb.AppendLine(Locale.L("O que faz: ", "What it does: ", "Qué hace: ") + known);
                sb.AppendLine();
                sb.AppendLine(Locale.L(
                    "(descrição da base local do BRstrap; o offsets.json guarda só nome e RVA.)",
                    "(description from BRstrap's local knowledge base; offsets.json stores only name and RVA.)",
                    "(descripción de la base local de BRstrap; offsets.json guarda solo nombre y RVA.)"));
            }
            else
            {
                string aspect = GuessAspect(bare);
                if (aspect.Length > 0)
                    sb.AppendLine(Locale.L(
                        "O que faz: o offsets.json guarda só nome e RVA, sem descrição oficial. " +
                        "Pelo nome, a flag parece mexer com ",
                        "What it does: offsets.json stores only name and RVA, with no official description. " +
                        "From the name, the flag seems to affect ",
                        "Qué hace: offsets.json guarda solo nombre y RVA, sin descripción oficial. " +
                        "Por el nombre, la flag parece afectar a ") + aspect + ".");
                else
                    sb.AppendLine(Locale.L(
                        "O que faz: o offsets.json guarda só nome e RVA, sem descrição oficial, e o nome " +
                        "não deixa claro o efeito.",
                        "What it does: offsets.json stores only name and RVA, with no official description, and the name " +
                        "does not make the effect clear.",
                        "Qué hace: offsets.json guarda solo nombre y RVA, sin descripción oficial, y el nombre " +
                        "no deja claro el efecto."));
                if (entry != null)
                    sb.AppendLine(Locale.L(
                        "Ela já está na sua lista: teste desmarcando/marcando, uma flag por vez, para ver o efeito no cliente.",
                        "It is already in your list: test by unchecking/checking it, one flag at a time, to see the effect in the client.",
                        "Ya está en tu lista: prueba desmarcándola/marcándola, una flag a la vez, para ver el efecto en el cliente."));
                else
                    sb.AppendLine(Locale.L("Para usar, adicione com o nome completo em FastFlags (valor inicial para ",
                            "To use it, add it with the full name in FastFlags (starting value for ",
                            "Para usarla, añádela con el nombre completo en FastFlags (valor inicial para ") +
                        TypeDisplay(TypeTextFor(full, info, entry)) + ": " + DefaultForType(TypeTextFor(full, info, entry)) + ").");
            }

            if (info == null && known == null && entry == null)
            {
                List<SimilarMatch> similar = FindSimilarFlags(bare, 4);
                if (similar.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine(Locale.L("Talvez seja:", "Maybe you meant:", "Tal vez sea:"));
                    for (int i = 0; i < similar.Count; i++)
                        sb.AppendLine("• " + similar[i].Name);
                    sb.Append(Locale.L("Envie o nome corrigido para ver o cartão completo.",
                        "Send the corrected name to see the full card.",
                        "Envía el nombre corregido para ver la ficha completa."));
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
            if (type == "bool") return Locale.L("true ou false", "true or false", "true o false");
            if (type == "int") return Locale.L("0 ou outro inteiro", "0 or another whole number",
                "0 u otro entero");
            if (type == "string") return Locale.L("texto", "text", "texto");
            return "0";
        }

        private static string GuessAspect(string bare)
        {
            string lower = (bare ?? string.Empty).ToLowerInvariant();
            List<string> parts = new List<string>();
            AddAspect(parts, lower, Locale.L("taxa de quadros / FPS", "frame rate / FPS", "tasa de fotogramas / FPS"),
                "fps", "framerate", "targetfps", "refresh", "frame");
            AddAspect(parts, lower, Locale.L("qualidade gráfica", "graphics quality", "calidad gráfica"), "quality");
            AddAspect(parts, lower, Locale.L("renderização", "rendering", "renderizado"), "render");
            AddAspect(parts, lower, Locale.L("texturas", "textures", "texturas"), "texture");
            AddAspect(parts, lower, Locale.L("sombras", "shadows", "sombras"), "shadow");
            AddAspect(parts, lower, Locale.L("pós-processamento", "post-processing", "posprocesamiento"),
                "postfx", "postprocess");
            AddAspect(parts, lower, "antialiasing", "msaa", "antialias");
            AddAspect(parts, lower, Locale.L("resolução", "resolution", "resolución"),
                "pixel", "resolution", "kilo");
            AddAspect(parts, lower, Locale.L("memória/cache", "memory/cache", "memoria/caché"),
                "memory", "cache", "allocat");
            AddAspect(parts, lower, Locale.L("rede/replicação", "network/replication", "red/replicación"),
                "network", "replicat", "packet", "latency");
            AddAspect(parts, lower, Locale.L("áudio/voz", "audio/voice", "audio/voz"),
                "audio", "sound", "voice", "microphone");
            AddAspect(parts, lower, "chat", "chat");
            AddAspect(parts, lower, Locale.L("câmera", "camera", "cámara"), "camera");
            AddAspect(parts, lower, Locale.L("física", "physics", "física"), "physics", "collision");
            AddAspect(parts, lower, Locale.L("animação", "animation", "animación"), "animat");
            AddAspect(parts, lower, Locale.L("telemetria/logs", "telemetry/logs", "telemetría/logs"),
                "telemetry", "trace", "analytics");
            AddAspect(parts, lower, Locale.L("entrada/controles", "input/controls", "entrada/controles"),
                "input", "controller", "gamepad", "keyboard", "mouse");
            AddAspect(parts, lower, Locale.L("carregamento de conteúdo", "content loading", "carga de contenido"),
                "asset", "preload", "content");
            AddAspect(parts, lower, Locale.L("iluminação", "lighting", "iluminación"), "light");
            AddAspect(parts, lower, Locale.L("terreno/grama", "terrain/grass", "terreno/césped"),
                "terrain", "grass");
            AddAspect(parts, lower, Locale.L("céu/nuvens", "sky/clouds", "cielo/nubes"), "sky", "cloud");
            AddAspect(parts, lower, Locale.L("interface", "interface", "interfaz"), "gui", "hud");
            AddAspect(parts, lower, Locale.L("personagem/avatar", "character/avatar", "personaje/avatar"),
                "character", "avatar", "humanoid");
            AddAspect(parts, lower, Locale.L("scripts", "scripts", "scripts"), "lua", "script");
            AddAspect(parts, lower, Locale.L("requisições web", "web requests", "peticiones web"),
                "http", "webrequest");

            if (parts.Count == 0) return string.Empty;
            if (parts.Count == 1) return parts[0];
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < parts.Count && i < 4; i++)
            {
                if (i > 0)
                {
                    if (i == parts.Count - 1 && parts.Count <= 4)
                        sb.Append(Locale.L(" e ", " and ", " y "));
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
                sb.AppendLine(Locale.L("Não encontrei \"", "I did not find \"", "No encontré \"") + token +
                    Locale.L("\" no catálogo. Pela grafia, pode ser:",
                        "\" in the catalog. Based on the spelling, it could be:",
                        "\" en el catálogo. Por la grafía, puede ser:"));
                for (int j = 0; j < matches.Count; j++)
                    sb.AppendLine("• " + matches[j].Name);
                sb.AppendLine();
                sb.Append(Locale.L("Envie o nome de uma delas para eu explicar o que faz.",
                    "Send the name of one of them and I will explain what it does.",
                    "Envía el nombre de una de ellas y te explico qué hace."));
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
            sb.AppendLine(Locale.L("Encontrei ", "I found ", "Encontré ") + total +
                Locale.L(" flag(s) no catálogo para \"", " flag(s) in the catalog for \"",
                    " flag(s) en el catálogo para \"") +
                string.Join(", ", patterns.ToArray()) + "\":");
            for (int i = 0; i < matches.Count; i++)
                sb.AppendLine("• " + matches[i]);
            if (total > matches.Count)
                sb.AppendLine(Locale.L("… e mais ", "… and ", "… y ") + (total - matches.Count) + ".");
            sb.AppendLine();
            sb.Append(Locale.L("Envie o nome de uma delas para eu explicar o que ela faz.",
                "Send the name of one of them and I will explain what it does.",
                "Envía el nombre de una de ellas y te explico qué hace."));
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
                "o que voce faz", "ajuda", "help", "hello", "hi", "hey", "hola",
                "buenos dias", "buenas tardes", "buenas noches", "que tal",
                "who are you", "what is your name", "what do you do", "ayuda"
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
