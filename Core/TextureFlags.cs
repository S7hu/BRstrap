// Texture options for the Texturas page: a small, allowlisted set of render
// flags that control texture quality, terrain grass and the sky. The page
// stores the choices in settings.json; while an option is active these flags
// join the payload and the memory pass, with the same priority rules as the
// performance mode (Modo Desempenho still wins over a custom texture value).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BRStrap.Core
{
    public static class TextureFlags
    {
        public const string Origin = "texturas";
        public const int QualityOff = -1;
        public const int QualityMax = 3;

        public const string QualityEnabled = "DFFlagTextureQualityOverrideEnabled";
        public const string QualityLevel = "DFIntTextureQualityOverride";
        public const string GrassMinDistance = "FIntFRMMinGrassDistance";
        public const string GrassMaxDistance = "FIntFRMMaxGrassDistance";
        public const string GrassMotion = "FIntGrassMovementReducedMotionFactor";
        public const string SkyGray = "FFlagDebugSkyGray";

        private static readonly string[] Keys =
        {
            QualityEnabled, QualityLevel,
            GrassMinDistance, GrassMaxDistance, GrassMotion,
            SkyGray
        };

        public static int KeyCount { get { return Keys.Length; } }

        public static bool IsTextureKey(string name)
        {
            string bare = MemoryEngine.StripPrefix(name ?? string.Empty);
            for (int i = 0; i < Keys.Length; i++)
            {
                if (string.Equals(bare, MemoryEngine.StripPrefix(Keys[i]),
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static bool HasOptions(int quality, bool noGrass, bool graySky)
        {
            return (quality >= 0 && quality <= QualityMax) || noGrass || graySky;
        }

        public static string QualityLabel(int quality)
        {
            switch (quality)
            {
                case 0: return "mínima (0)";
                case 1: return "baixa (1)";
                case 2: return "média (2)";
                case 3: return "alta (3)";
                default: return "padrão do Roblox";
            }
        }

        public static string Describe(int quality, bool noGrass, bool graySky)
        {
            List<string> parts = new List<string>();
            if (quality >= 0 && quality <= QualityMax)
                parts.Add("textura " + QualityLabel(quality));
            if (noGrass) parts.Add("sem grama");
            if (graySky) parts.Add("céu cinza");
            if (parts.Count == 0) return "padrão do Roblox";

            string text = parts[0];
            for (int i = 1; i < parts.Count; i++)
                text += ", " + parts[i];
            return text;
        }

        // JObj keys are case sensitive; Roblox is not. A texture option must
        // replace a manual flag with the same bare name (including another
        // prefix/case) so the page's choice is really the one written.
        public static void SetValue(JObj payload, string name, object value)
        {
            if (payload == null || string.IsNullOrEmpty(name)) return;

            string bare = MemoryEngine.StripPrefix(name);
            List<string> remove = new List<string>();
            foreach (string key in payload.Keys)
            {
                if (string.Equals(MemoryEngine.StripPrefix(key), bare,
                        StringComparison.OrdinalIgnoreCase))
                    remove.Add(key);
            }
            for (int i = 0; i < remove.Count; i++)
                payload.Remove(remove[i]);
            payload[name] = value;
        }

        public static void ApplyFlags(JObj payload, int quality, bool noGrass, bool graySky)
        {
            if (payload == null) return;

            if (quality >= 0 && quality <= QualityMax)
            {
                SetValue(payload, QualityEnabled, true);
                SetValue(payload, QualityLevel, (long)quality);
            }

            if (noGrass)
            {
                SetValue(payload, GrassMinDistance, 0L);
                SetValue(payload, GrassMaxDistance, 0L);
                SetValue(payload, GrassMotion, 0L);
            }

            if (graySky) SetValue(payload, SkyGray, true);
        }

        // One entry per flag for the memory pass and the applied-flags table.
        // Origin is the friendly "texturas" label in the FastFlags page.
        public static IList<FlagEntry> Entries(int quality, bool noGrass, bool graySky)
        {
            List<FlagEntry> list = new List<FlagEntry>();
            if (quality >= 0 && quality <= QualityMax)
            {
                list.Add(Entry(QualityEnabled, "true", FlagType.Toggle));
                list.Add(Entry(QualityLevel,
                    quality.ToString(CultureInfo.InvariantCulture), FlagType.Number));
            }

            if (noGrass)
            {
                list.Add(Entry(GrassMinDistance, "0", FlagType.Number));
                list.Add(Entry(GrassMaxDistance, "0", FlagType.Number));
                list.Add(Entry(GrassMotion, "0", FlagType.Number));
            }

            if (graySky) list.Add(Entry(SkyGray, "true", FlagType.Toggle));
            return list;
        }

        private static FlagEntry Entry(string name, string value, FlagType type)
        {
            FlagInfo info = new FlagInfo { Name = name, Offset = 0, Type = type };
            return new FlagEntry(info, value, type, Origin);
        }
    }
}
