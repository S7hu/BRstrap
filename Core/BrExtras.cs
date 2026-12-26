// "BR adicionais" tab shown on the Presets page while preset mode is on.
// Each entry is an optional block of flags that rides on top of the active
// BR preset in both ClientAppSettings and the running client's memory,
// without changing the preset file or the visible flag set.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BRStrap.Core
{
    public sealed class BrExtraFlag
    {
        public readonly string Name;
        public readonly string Value;
        public readonly FlagType Type;

        public BrExtraFlag(string name, string value, FlagType type)
        {
            Name = name ?? string.Empty;
            Value = value ?? string.Empty;
            Type = type;
        }
    }

    public sealed class BrExtraGroup
    {
        public readonly string Key;
        public readonly string Title;
        public readonly string Description;
        public readonly bool ExclusiveApi;
        public readonly List<BrExtraFlag> Flags;

        public BrExtraGroup(string key, string title, string description,
            bool exclusiveApi, List<BrExtraFlag> flags)
        {
            Key = key ?? string.Empty;
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
            ExclusiveApi = exclusiveApi;
            Flags = flags ?? new List<BrExtraFlag>();
        }
    }

    public static class BrExtras
    {
        public const string Origin = "br-extra";

        // Fixed tab order and the complete list of valid keys. Kept apart
        // from Options() so settings load/save never depends on the active
        // language or rebuilds localized text on every auto-reapply tick.
        private static readonly string[] KeyOrder = new string[]
        {
            "dpi-shift-f5",
            "api-d3d11",
            "api-d3d10",
            "api-vulkan",
            "textures",
            "light-fx",
            "voxel-light",
            "grass-lod",
            "culling-cache",
            "small-shift-f5-text",
            "fast-f3",
            "gray-sky",
            "zero-textures",
            "skipmips-line-gk",
            "show-fps",
            "kilopixels"
        };

        private static readonly Dictionary<string, List<BrExtraFlag>> FlagsByKey =
            BuildFlags();

        private static readonly Dictionary<string, BrExtraFlag> DefaultsByName =
            BuildDefaultsByName();

        private static BrExtraFlag B(string name, bool value)
        {
            return new BrExtraFlag(name, value ? "True" : "False", FlagType.Toggle);
        }

        private static BrExtraFlag N(string name, long value)
        {
            return new BrExtraFlag(name, value.ToString(CultureInfo.InvariantCulture),
                FlagType.Number);
        }

        private static List<BrExtraFlag> L(params BrExtraFlag[] flags)
        {
            return new List<BrExtraFlag>(flags);
        }

        private static string T(string pt, string en, string es)
        {
            return Locale.L(pt, en, es);
        }

        private static Dictionary<string, List<BrExtraFlag>> BuildFlags()
        {
            Dictionary<string, List<BrExtraFlag>> map =
                new Dictionary<string, List<BrExtraFlag>>(StringComparer.OrdinalIgnoreCase);

            map["dpi-shift-f5"] = L(
                B("DFFlagDisableDPIScale", true),
                N("FIntFontSizePadding", 0));

            List<BrExtraFlag> d3d11 = L(
                B("FFlagDebugGraphicsPreferD3D11", true),
                B("FFlagDebugGraphicsDisableDirect3D11", false),
                B("FFlagDebugGraphicsPreferVulkan", false),
                B("FFlagDebugGraphicsDisableVulkan", true),
                B("FFlagDebugGraphicsDisableVulkan11", true),
                B("FFlagRenderEnableGlobalInstancingD3D11", true),
                B("FFlagGraphicsD3D11FlipDiscard2", true));
            map["api-d3d11"] = d3d11;

            map["api-d3d10"] = L(
                B("FFlagDebugGraphicsPreferD3D11", true),
                B("FFlagDebugGraphicsPreferD3D11FL10", true),
                B("FFlagDebugGraphicsDisableDirect3D11", false),
                B("FFlagDebugGraphicsDisableVulkan", true),
                B("FFlagDebugGraphicsDisableVulkan11", true),
                B("FFlagGraphicsEnableD3D10Compute", true),
                B("FFlagRenderEnableGlobalInstancingD3D10", true));

            map["api-vulkan"] = L(
                B("FFlagDebugGraphicsPreferVulkan", true),
                B("FFlagDebugGraphicsPreferD3D11", false),
                B("FFlagDebugGraphicsDisableDirect3D11", true),
                B("FFlagDebugGraphicsDisableVulkan", false),
                B("FFlagDebugGraphicsDisableVulkan11", false),
                B("FFlagRenderEnableGlobalInstancingVulkan", true),
                B("FFlagGraphicsVulkanMtSubmitWaitLater", true),
                B("FFlagGraphicsVulkanBonusMemory", true));

            map["textures"] = L(
                B("DFFlagTextureQualityOverrideEnabled", true),
                N("DFIntTextureQualityOverride", 1),
                N("FIntDebugTextureManagerSkipMips", 8),
                N("DFIntDebugLimitMinTextureResolutionWhenSkipMips", 2147483647L),
                B("FFlagTM2SkipMipsForUnstreamable2", true),
                B("DFFlagDoNotSkipMipsBasedOnSystemMemoryPS", true),
                N("FIntTerrainOTAMaxTextureSize", 1024),
                N("FIntUITextureMaxRenderTextureSize", 1024),
                N("DFIntDebugDynamicRenderKiloPixels", 2074));

            map["light-fx"] = L(
                B("FFlagDisablePostFx", true),
                N("FIntDebugForceMSAASamples", 1),
                N("FIntDebugFRMOptionalMSAALevelOverride", 0),
                N("FIntSSAOMipLevels", 0),
                B("FFlagDebugSSAOForce", false),
                N("FIntRobloxGuiBlurIntensity", 0),
                N("FIntRenderShadowIntensity", 0),
                N("FIntRenderShadowmapBias", 0),
                N("FIntRenderMaxShadowAtlasUsageBeforeDownscale", 0),
                N("FIntRenderLocalLightUpdatesMin", 1),
                N("FIntRenderLocalLightUpdatesMax", 1),
                N("FIntRenderLightGrid", 0),
                N("FIntUnifiedLightingBlendZone", 0),
                N("FIntRenderLocalLightFadeInMs", 0),
                B("FFlagRenderFixFog", true));

            map["voxel-light"] = L(
                B("DFFlagDebugRenderForceTechnologyVoxel", true),
                N("FIntForceLightingTechnology", 1),
                B("DFFlagDisableLightInfluence", true),
                B("DFFlagDisableShadowMap", true),
                B("FFlagLightingForceDisableGlobalShadows", true),
                B("FFlagGraphicsDisableSunRayEffect", true),
                N("FIntSunRayEffectQuality", 0));

            map["grass-lod"] = L(
                N("FIntFRMMinGrassDistance", 0),
                N("FIntFRMMaxGrassDistance", 0),
                N("FIntRenderGrassDetailStrands", 0),
                N("FIntGrassMovementReducedMotionFactor", 0),
                N("FIntGrassLengthCustomization_FRMDensityScaling_UpperBound", 0),
                N("DFIntCSGLevelOfDetailSwitchingDistance", 0),
                N("DFIntCSGLevelOfDetailSwitchingDistanceL12", 0),
                N("DFIntCSGLevelOfDetailSwitchingDistanceL23", 0),
                N("DFIntCSGLevelOfDetailSwitchingDistanceL34", 0),
                N("DFIntCSGv2LodsToGenerate", 0),
                N("DFIntAnimationLodFacsDistanceMin", 0),
                N("DFIntAnimationLodFacsDistanceMax", 0),
                N("DFIntAnimationLodFacsVisibilityDenominator", 0));

            map["culling-cache"] = L(
                N("FIntDefaultMeshCacheSizeMB", 384),
                B("FFlagFastGPULightCulling1", true),
                B("FFlagFastCPULightCulling1", true),
                B("FFlagRenderCheckThreading", true),
                B("FFlagOcclusionCullingBetaFeature", true),
                B("FFlagRenderTestEnableDistanceCulling", true),
                B("FFlagRenderEmitterOcclusionCulling", true),
                B("FFlagRenderFastClusterOcclusionCulling4", true),
                B("FFlagSmoothClusterOcclusionCulling2", true),
                B("FFlagLightOcclusionCull2", true),
                B("FFlagOCIgnoreGpuBound", true),
                B("FFlagDynamicGeometryBufferSizing", true),
                B("FFlagRenderGpuTextureCompressor", true),
                N("DFIntVideoMaxNumberOfVideosPlaying", 0),
                B("FFlagDebugDisableOnScreenProfiler", true));

            map["small-shift-f5-text"] = L(
                N("DFIntMicroProfilerDpiScaleOverride", 90));

            map["fast-f3"] = L(
                N("FIntNetworkStatRefreshRate", 0));

            map["gray-sky"] = L(
                B("FFlagDebugSkyGray", true));

            map["zero-textures"] = L(
                N("RenderTextureTotalBudgetCount", 0));

            // The note on the list asks for a value above 4 so the game
            // crosshair is not erased; 8 is used here and shown on the card.
            map["skipmips-line-gk"] = L(
                N("FIntMaxCloudAssetDimension", 8));

            map["show-fps"] = L(
                B("FFlagDebugDisplayFPS", true));

            map["kilopixels"] = L(
                B("FFlagAutomaticDRS5", false),
                B("FFlagEnableAutomaticDRS", false),
                N("DFIntDebugDynamicRenderKiloPixels", 2074));

            return map;
        }

        private static bool IsApiKey(string key)
        {
            return string.Equals(key, "api-d3d11", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(key, "api-d3d10", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(key, "api-vulkan", StringComparison.OrdinalIgnoreCase);
        }

        // Drops unknown keys, duplicates and the second API block (keeping the
        // one that comes first in KeyOrder). The result is always in the same
        // order as the tab, so settings never depend on click history.
        public static List<string> Sanitize(IEnumerable<string> selected)
        {
            List<string> result = new List<string>();
            if (selected == null) return result;

            HashSet<string> wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in selected)
            {
                if (raw == null) continue;
                string key = raw.Trim();
                if (key.Length > 0) wanted.Add(key);
            }

            bool apiTaken = false;
            for (int i = 0; i < KeyOrder.Length; i++)
            {
                string key = KeyOrder[i];
                if (!wanted.Contains(key)) continue;
                if (IsApiKey(key))
                {
                    if (apiTaken) continue;
                    apiTaken = true;
                }
                result.Add(key);
            }
            return result;
        }

        public static bool IsEnabled(IList<string> selected, string key)
        {
            List<string> clean = Sanitize(selected);
            for (int i = 0; i < clean.Count; i++)
                if (string.Equals(clean[i], key, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        // Turns one option on/off. Enabling an API block turns the other two
        // off in the same step, so two graphics API blocks never mix.
        public static List<string> Toggle(IList<string> selected, string key)
        {
            List<string> clean = Sanitize(selected);
            string wanted = (key ?? string.Empty).Trim();
            if (wanted.Length == 0) return clean;

            bool known = false;
            bool wasOn = false;
            bool api = IsApiKey(wanted);
            for (int i = 0; i < KeyOrder.Length; i++)
            {
                if (string.Equals(KeyOrder[i], wanted, StringComparison.OrdinalIgnoreCase))
                {
                    known = true;
                    wanted = KeyOrder[i];
                    break;
                }
            }
            if (!known) return clean;

            List<string> next = new List<string>();
            for (int i = 0; i < clean.Count; i++)
            {
                string item = clean[i];
                if (string.Equals(item, wanted, StringComparison.OrdinalIgnoreCase))
                {
                    wasOn = true;
                    continue;
                }
                if (!wasOn && api && IsApiKey(item)) continue;
                next.Add(item);
            }

            if (wasOn)
            {
                // If the key that was on sits before another API block (only
                // possible with a hand-edited selection), the loop above has
                // already dropped it; Sanitize puts everything in tab order.
                return Sanitize(next);
            }

            // Turning on: remove any other API block regardless of order.
            List<string> withoutOthers = new List<string>();
            for (int i = 0; i < clean.Count; i++)
            {
                string item = clean[i];
                if (api && IsApiKey(item)) continue;
                if (string.Equals(item, wanted, StringComparison.OrdinalIgnoreCase)) continue;
                withoutOthers.Add(item);
            }
            withoutOthers.Add(wanted);
            return Sanitize(withoutOthers);
        }

        private static Dictionary<string, BrExtraFlag> BuildDefaultsByName()
        {
            Dictionary<string, BrExtraFlag> map =
                new Dictionary<string, BrExtraFlag>(StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < KeyOrder.Length; k++)
            {
                List<BrExtraFlag> flags;
                if (!FlagsByKey.TryGetValue(KeyOrder[k], out flags)) continue;
                for (int i = 0; i < flags.Count; i++)
                {
                    BrExtraFlag flag = flags[i];
                    if (!map.ContainsKey(flag.Name)) map[flag.Name] = flag;
                }
            }
            return map;
        }

        public static BrExtraFlag FindFlag(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            BrExtraFlag flag;
            return DefaultsByName.TryGetValue(name.Trim(), out flag) ? flag : null;
        }

        // Only extra flags are editable. Toggles accept true/false (or 1/0)
        // and are stored as True/False to match the original blocks; numbers
        // must fit a 32-bit integer. Returns a localized reason on failure.
        public static bool TryNormalizeValue(BrExtraFlag flag, string text,
            out string normalized, out string error)
        {
            normalized = string.Empty;
            error = string.Empty;
            if (flag == null)
            {
                error = Locale.L("flag inválida", "invalid flag", "flag inválida");
                return false;
            }

            string raw = (text ?? string.Empty).Trim();
            if (flag.Type == FlagType.Toggle)
            {
                if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) || raw == "1")
                {
                    normalized = "True";
                    return true;
                }
                if (string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase) || raw == "0")
                {
                    normalized = "False";
                    return true;
                }
                error = Locale.L("use true ou false", "use true or false", "usa true o false");
                return false;
            }

            if (flag.Type == FlagType.Number)
            {
                long number;
                if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture,
                        out number) &&
                    number >= int.MinValue && number <= int.MaxValue)
                {
                    normalized = number.ToString(CultureInfo.InvariantCulture);
                    return true;
                }
                error = Locale.L("use um número inteiro", "use a whole number",
                    "usa un número entero");
                return false;
            }

            normalized = raw;
            return true;
        }

        public static string EffectiveValue(IDictionary<string, string> overrides,
            BrExtraFlag flag)
        {
            if (flag == null) return string.Empty;
            if (overrides != null)
            {
                string raw;
                if (overrides.TryGetValue(flag.Name, out raw))
                {
                    string normalized;
                    string error;
                    if (TryNormalizeValue(flag, raw, out normalized, out error) &&
                        !string.Equals(normalized, flag.Value, StringComparison.OrdinalIgnoreCase))
                        return normalized;
                }
            }
            return flag.Value;
        }

        public static bool IsOverridden(IDictionary<string, string> overrides,
            BrExtraFlag flag)
        {
            return !string.Equals(EffectiveValue(overrides, flag), flag.Value,
                StringComparison.OrdinalIgnoreCase);
        }

        // Applies one edited value. Setting the default value removes the
        // override so settings.json stays clean and the block goes back to
        // following its original value.
        public static bool TrySetOverride(IDictionary<string, string> overrides,
            BrExtraFlag flag, string text, out string error)
        {
            error = string.Empty;
            if (overrides == null || flag == null) return false;

            string normalized;
            if (!TryNormalizeValue(flag, text, out normalized, out error)) return false;

            if (string.Equals(normalized, flag.Value, StringComparison.OrdinalIgnoreCase))
                overrides.Remove(flag.Name);
            else
                overrides[flag.Name] = normalized;
            return true;
        }

        public static void ResetOverrides(IDictionary<string, string> overrides,
            BrExtraGroup group)
        {
            if (overrides == null || group == null) return;
            for (int i = 0; i < group.Flags.Count; i++)
                overrides.Remove(group.Flags[i].Name);
        }

        // Drops unknown flags, invalid values and values equal to the default,
        // in fixed tab/flag order so settings.json is stable and extras can
        // never smuggle a value for a flag outside the BR adicionais list.
        public static Dictionary<string, string> SanitizeValues(
            IDictionary<string, string> raw)
        {
            Dictionary<string, string> result =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (raw == null) return result;

            for (int k = 0; k < KeyOrder.Length; k++)
            {
                List<BrExtraFlag> flags;
                if (!FlagsByKey.TryGetValue(KeyOrder[k], out flags)) continue;
                for (int i = 0; i < flags.Count; i++)
                {
                    BrExtraFlag flag = flags[i];
                    if (result.ContainsKey(flag.Name)) continue;

                    string value;
                    if (!raw.TryGetValue(flag.Name, out value)) continue;
                    string normalized;
                    string error;
                    if (!TryNormalizeValue(flag, value, out normalized, out error)) continue;
                    if (string.Equals(normalized, flag.Value, StringComparison.OrdinalIgnoreCase))
                        continue;
                    result[flag.Name] = normalized;
                }
            }
            return result;
        }

        // Flags contributed by the selected options. Callers only use this
        // while preset mode is on; outside it the tab does not apply anything.
        public static List<FlagEntry> OverlayEntries(Settings settings)
        {
            List<FlagEntry> entries = new List<FlagEntry>();
            if (settings == null || !settings.PresetOnly) return entries;

            // Two blocks can carry the same flag (DFIntDebugDynamicRenderKiloPixels
            // is in Texturas and in KiloPixels). A later block in tab order wins,
            // matching ClientAppSettings where the last key written wins; keeping
            // only the winner avoids memory picking the first (older) block.
            List<FlagEntry> ordered = new List<FlagEntry>();
            List<string> selected = Sanitize(settings.BrExtrasSelected);
            for (int i = 0; i < selected.Count; i++)
            {
                List<BrExtraFlag> flags;
                if (!FlagsByKey.TryGetValue(selected[i], out flags)) continue;
                for (int j = 0; j < flags.Count; j++)
                {
                    BrExtraFlag flag = flags[j];
                    FlagInfo info = new FlagInfo
                    {
                        Name = flag.Name,
                        Offset = 0,
                        Type = flag.Type
                    };
                    ordered.Add(new FlagEntry(info,
                        EffectiveValue(settings.BrExtrasValues, flag),
                        flag.Type, Origin));
                }
            }

            List<FlagEntry> deduped = new List<FlagEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = ordered.Count - 1; i >= 0; i--)
            {
                string bare = MemoryEngine.StripPrefix(ordered[i].Name);
                if (!seen.Add(bare)) continue;
                deduped.Add(ordered[i]);
            }
            deduped.Reverse();
            return deduped;
        }

        // Localized cards for the "BR adicionais" tab, in fixed tab order.
        public static IList<BrExtraGroup> Options()
        {
            List<BrExtraGroup> list = new List<BrExtraGroup>();

            list.Add(new BrExtraGroup("dpi-shift-f5",
                T("DPI / texto do Shift+F5 (teste)",
                    "DPI / Shift+F5 text (test)",
                    "DPI / texto de Shift+F5 (prueba)"),
                T("Desliga a escala DPI e zera o padding da fonte. Não é garantido — teste um por vez.",
                    "Turns off DPI scaling and zeroes font padding. Not guaranteed — test one at a time.",
                    "Desactiva la escala DPI y pone el padding de fuente en cero. No está garantizado — prueba una opción a la vez."),
                false, FlagsByKey["dpi-shift-f5"]));

            list.Add(new BrExtraGroup("api-d3d11",
                T("D3D11 (padrão, mais estável)",
                    "D3D11 (default, most stable)",
                    "D3D11 (predeterminada, más estable)"),
                T("API padrão do Roblox, costuma ser a mais estável. Use só um bloco de API.",
                    "Roblox's default API and usually the most stable. Use only one API block.",
                    "API predeterminada de Roblox y normalmente la más estable. Usa solo un bloque de API."),
                true, FlagsByKey["api-d3d11"]));

            list.Add(new BrExtraGroup("api-d3d10",
                T("D3D10 (PC fraco/antigo)",
                    "D3D10 (weak/old PC)",
                    "D3D10 (PC débil/antiguo)"),
                T("Roda o D3D11 no feature level 10. Não é um renderer D3D10 separado.",
                    "Runs D3D11 at feature level 10. It is not a separate D3D10 renderer.",
                    "Ejecuta D3D11 en feature level 10. No es un renderer D3D10 separado."),
                true, FlagsByKey["api-d3d10"]));

            list.Add(new BrExtraGroup("api-vulkan",
                T("Vulkan (GPU recente; normalmente AMD)",
                    "Vulkan (recent GPU; usually AMD)",
                    "Vulkan (GPU reciente; normalmente AMD)"),
                T("Testa o ganho em GPU recente, normalmente AMD. Use só um bloco de API.",
                    "Tests the gain on a recent GPU, usually AMD. Use only one API block.",
                    "Prueba la ganancia en GPU reciente, normalmente AMD. Usa solo un bloque de API."),
                true, FlagsByKey["api-vulkan"]));

            list.Add(new BrExtraGroup("textures",
                T("Texturas, SkipMips e resolução",
                    "Textures, SkipMips and resolution",
                    "Texturas, SkipMips y resolución"),
                T("Textura mínima e SkipMips forte. KiloPixels limita a resolução de render: quanto menor, mais borrado e mais FPS; 1080p = 2074.",
                    "Minimum texture quality and strong SkipMips. KiloPixels caps the render resolution: lower means blurrier and more FPS; 1080p = 2074.",
                    "Textura mínima y SkipMips fuerte. KiloPixels limita la resolución de render: cuanto menor, más borroso y más FPS; 1080p = 2074."),
                false, FlagsByKey["textures"]));

            list.Add(new BrExtraGroup("light-fx",
                T("Luz, sombra e efeitos",
                    "Lighting, shadows and effects",
                    "Luz, sombra y efectos"),
                T("Sem pós-processamento, MSAA, SSAO e blur. Sombra e luz local no mínimo.",
                    "No post-processing, MSAA, SSAO or blur. Shadows and local lights at minimum.",
                    "Sin posprocesamiento, MSAA, SSAO ni blur. Sombra y luz local al mínimo."),
                false, FlagsByKey["light-fx"]));

            list.Add(new BrExtraGroup("voxel-light",
                T("Iluminação leve (Voxel)",
                    "Lightweight lighting (Voxel)",
                    "Iluminación ligera (Voxel)"),
                T("Voxel (a mais leve), sem shadow map, sem sombra global e sem raios de sol.",
                    "Voxel (the lightest), no shadow map, no global shadows and no sun rays.",
                    "Voxel (la más ligera), sin shadow map, sin sombra global y sin rayos de sol."),
                false, FlagsByKey["voxel-light"]));

            list.Add(new BrExtraGroup("grass-lod",
                T("Grama e LOD", "Grass and LOD", "Hierba y LOD"),
                T("Grama zerada e modelos/animações sempre no LOD mais baixo.",
                    "Grass zeroed and models/animations always at the lowest LOD.",
                    "Hierba a cero y modelos/animaciones siempre en el LOD más bajo."),
                false, FlagsByKey["grass-lod"]));

            list.Add(new BrExtraGroup("culling-cache",
                T("Culling, cache e CPU", "Culling, cache and CPU", "Culling, caché y CPU"),
                T("Cache de malhas maior, culling agressivo e sem vídeos ou profiler na tela.",
                    "Bigger mesh cache, aggressive culling and no videos or on-screen profiler.",
                    "Caché de mallas mayor, culling agresivo y sin vídeos ni profiler en pantalla."),
                false, FlagsByKey["culling-cache"]));

            list.Add(new BrExtraGroup("small-shift-f5-text",
                T("Texto pequeno no Shift+F5",
                    "Small text on Shift+F5",
                    "Texto pequeño en Shift+F5"),
                T("Controla o tamanho do texto: 100 = normal, menor = mais pequeno. Valor usado: 90.",
                    "Controls the text size: 100 = normal, lower = smaller. Value used: 90.",
                    "Controla el tamaño del texto: 100 = normal, menor = más pequeño. Valor usado: 90."),
                false, FlagsByKey["small-shift-f5-text"]));

            list.Add(new BrExtraGroup("fast-f3",
                T("Letras do Shift+F3 atualizam rápido",
                    "Shift+F3 stats refresh fast",
                    "Las letras de Shift+F3 se actualizan rápido"),
                T("Faz as estatísticas de rede do Shift+F3 atualizarem sem espera.",
                    "Makes the Shift+F3 network stats refresh without delay.",
                    "Hace que las estadísticas de red de Shift+F3 se actualicen sin espera."),
                false, FlagsByKey["fast-f3"]));

            list.Add(new BrExtraGroup("gray-sky",
                T("Céu cinza", "Gray sky", "Cielo gris"),
                T("Linha para deixar o céu cinza e aliviar o custo do céu.",
                    "Line to turn the sky gray and ease the sky cost.",
                    "Línea para dejar el cielo gris y aliviar el coste del cielo."),
                false, FlagsByKey["gray-sky"]));

            list.Add(new BrExtraGroup("zero-textures",
                T("Zero textura", "Zero texture", "Cero textura"),
                T("FFlag de zero textura: só pode usar no valor 0.",
                    "Zero-texture flag: can only be used with value 0.",
                    "Flag de cero textura: solo se puede usar con valor 0."),
                false, FlagsByKey["zero-textures"]));

            list.Add(new BrExtraGroup("skipmips-line-gk",
                T("SkipMips para linha e GK",
                    "SkipMips for crosshair and GK",
                    "SkipMips para mira y GK"),
                T("Recomendado usar apenas acima de 4 para não apagar a crosshair do jogo. Valor usado: 8.",
                    "Recommended only above 4 so the game crosshair is not erased. Value used: 8.",
                    "Recomendado usar solo por encima de 4 para no borrar la mira del juego. Valor usado: 8."),
                false, FlagsByKey["skipmips-line-gk"]));

            list.Add(new BrExtraGroup("show-fps",
                T("Mostrar FPS", "Show FPS", "Mostrar FPS"),
                T("Exibe o contador de FPS do Roblox na tela.",
                    "Shows Roblox's FPS counter on screen.",
                    "Muestra el contador de FPS de Roblox en pantalla."),
                false, FlagsByKey["show-fps"]));

            list.Add(new BrExtraGroup("kilopixels",
                T("KiloPixels (resolução de render)",
                    "KiloPixels (render resolution)",
                    "KiloPixels (resolución de render)"),
                T("Desliga o DRS automático e fixa 2074 kilopixels (1080p). Quanto menor o valor, mais borrado e mais FPS.",
                    "Turns off automatic DRS and fixes 2074 kilopixels (1080p). Lower values mean blurrier and more FPS.",
                    "Desactiva el DRS automático y fija 2074 kilopíxeles (1080p). Valores menores significan más borroso y más FPS."),
                false, FlagsByKey["kilopixels"]));

            return list;
        }
    }
}
