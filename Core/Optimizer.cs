// "Otimizacao completa": a curated set of render flags that trade visual
// quality for frame time. They behave like the framecap overlay: while the
// option is on they join the payload and the memory pass; turning it off
// rewrites ClientAppSettings without them (ClientSettings.MergeForWrite).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BRStrap.Core
{
    public static class Optimizer
    {
        public const string Origin = "otimizacao";

        // name, value, kind ("int" or "bool"). The names already carry the
        // engine prefix the client expects; the values are a known-good set
        // validated on this build.
        private static readonly string[][] Flags =
        {
            new[] { "DFIntDebugFRMQualityLevelOverride", "1", "int" },
            new[] { "DFIntDebugDynamicRenderKiloPixels", "720", "int" },
            new[] { "DFIntRenderPostFxBasePixelCount", "0", "int" },
            new[] { "FIntDebugForceMSAASamples", "1", "int" },
            new[] { "FIntRenderShadowIntensity", "0", "int" },
            new[] { "DFFlagTextureQualityOverrideEnabled", "true", "bool" },
            new[] { "DFIntTextureQualityOverride", "0", "int" },
            new[] { "FFlagDisablePostFx", "true", "bool" }
        };

        public static int KeyCount { get { return Flags.Length; } }

        private static bool IsBool(int index)
        {
            return string.Equals(Flags[index][2], "bool", StringComparison.Ordinal);
        }

        public static bool IsOptimizationKey(string name)
        {
            string bare = MemoryEngine.StripPrefix(name ?? string.Empty);
            for (int i = 0; i < Flags.Length; i++)
            {
                if (string.Equals(bare, MemoryEngine.StripPrefix(Flags[i][0]),
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // JObj keys are case sensitive; Roblox is not.
        public static bool HasEquivalent(JObj payload, string name)
        {
            if (payload == null) return false;

            string bare = MemoryEngine.StripPrefix(name);
            foreach (string key in payload.Keys)
            {
                if (string.Equals(MemoryEngine.StripPrefix(key), bare,
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // Added to the payload only for keys the user did not set by hand.
        public static void ApplyFlags(JObj payload)
        {
            if (payload == null) return;

            for (int i = 0; i < Flags.Length; i++)
            {
                if (HasEquivalent(payload, Flags[i][0])) continue;
                payload[Flags[i][0]] = IsBool(i)
                    ? (object)bool.Parse(Flags[i][1])
                    : (object)long.Parse(Flags[i][1], CultureInfo.InvariantCulture);
            }
        }

        public static IList<FlagEntry> Entries()
        {
            List<FlagEntry> list = new List<FlagEntry>();
            for (int i = 0; i < Flags.Length; i++)
            {
                FlagType type = IsBool(i) ? FlagType.Toggle : FlagType.Number;
                FlagInfo info = new FlagInfo { Name = Flags[i][0], Offset = 0, Type = type };
                list.Add(new FlagEntry(info, Flags[i][1], type, Origin));
            }
            return list;
        }
    }
}
