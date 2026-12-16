// "Otimizacao completa": a curated set of render flags that trade visual
// quality for frame time. They behave like the framecap overlay: while the
// option is on they join the payload and the memory pass; turning it off
// rewrites ClientAppSettings without them (ClientSettings.MergeForWrite).
//
// The active keys are on Roblox's official FastFlag allowlist for the Player.
// Keys outside that list are ignored by the current client, so the old
// performance keys are kept only in LegacyFlags for cleanup.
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
        // covered by Roblox's allowlist and tested on current builds.
        private static readonly string[][] Flags =
        {
            new[] { "DFIntDebugFRMQualityLevelOverride", "1", "int" },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistance", "100", "int" },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistanceL12", "75", "int" },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistanceL23", "100", "int" },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistanceL34", "150", "int" },
            new[] { "DFFlagTextureQualityOverrideEnabled", "true", "bool" },
            new[] { "DFIntTextureQualityOverride", "0", "int" },
            new[] { "FIntDebugForceMSAASamples", "1", "int" },
            new[] { "FIntFRMMinGrassDistance", "0", "int" },
            new[] { "FIntFRMMaxGrassDistance", "0", "int" },
            new[] { "FIntGrassMovementReducedMotionFactor", "0", "int" },
            new[] { "FFlagDebugSkyGray", "true", "bool" },
            new[] { "DFFlagDebugPauseVoxelizer", "true", "bool" }
        };

        // Keys written by older builds of the performance mode. They are not
        // on the current allowlist (the client ignores them), but turning the
        // mode off still strips them from ClientAppSettings.
        private static readonly string[] LegacyFlags =
        {
            "DFIntDebugDynamicRenderKiloPixels",
            "DFIntRenderPostFxBasePixelCount",
            "FIntRenderShadowIntensity",
            "FFlagDisablePostFx"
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
            for (int i = 0; i < LegacyFlags.Length; i++)
            {
                if (string.Equals(bare, MemoryEngine.StripPrefix(LegacyFlags[i]),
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

        // Writes one managed key, replacing any manual flag with the same bare
        // name (including another prefix/case) so the performance set is really
        // applied while it is on.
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

        // Always writes the fixed performance values; a manual flag with the
        // same name returns when the mode is turned off.
        public static void ApplyFlags(JObj payload)
        {
            if (payload == null) return;

            for (int i = 0; i < Flags.Length; i++)
            {
                SetValue(payload, Flags[i][0], IsBool(i)
                    ? (object)bool.Parse(Flags[i][1])
                    : (object)long.Parse(Flags[i][1], CultureInfo.InvariantCulture));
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
