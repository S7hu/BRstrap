// Built-in BR presets shown on the "Presets da BR" page (preset mode on).
// Each one is kept as the original JSON text embedded in the executable
// (build.cmd maps presets\br-*.json to BRStrap.Presets.*). Selecting one writes
// that JSON to the presets folder and loads it as the active preset, so the
// normal preset flow (saved list, payload, memory) handles it with no special
// case in preset-only mode.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security;
using System.Text;

namespace BRStrap.Core
{
    public sealed class BuiltInPreset
    {
        public readonly string Name;
        public readonly string Resource;

        public BuiltInPreset(string name, string resource)
        {
            Name = name;
            Resource = resource;
        }
    }

    public static class PresetMode
    {
        private static readonly BuiltInPreset[] BuiltIns =
        {
            new BuiltInPreset("1 - 10 ms", "BRStrap.Presets.br-1-10ms.json"),
            new BuiltInPreset("11 - 49 ms", "BRStrap.Presets.br-11-49ms.json"),
            new BuiltInPreset("50 + ms", "BRStrap.Presets.br-50ms-plus.json"),
            new BuiltInPreset("preset gk", "BRStrap.Presets.br-preset-gk.json")
        };

        public static int Count { get { return BuiltIns.Length; } }

        public static IList<BuiltInPreset> Presets()
        {
            return BuiltIns;
        }

        public static BuiltInPreset Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string wanted = name.Trim();
            for (int i = 0; i < BuiltIns.Length; i++)
                if (string.Equals(BuiltIns[i].Name, wanted,
                        StringComparison.OrdinalIgnoreCase))
                    return BuiltIns[i];
            return null;
        }

        public static string ReadText(BuiltInPreset preset)
        {
            if (preset == null || string.IsNullOrEmpty(preset.Resource)) return null;
            try
            {
                Assembly assembly = typeof(PresetMode).Assembly;
                using (Stream stream = assembly.GetManifestResourceStream(preset.Resource))
                {
                    if (stream == null) return null;
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                        return reader.ReadToEnd();
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Parses one embedded preset without touching disk. errors is empty
        // for a valid file.
        public static List<FlagSeed> Flags(BuiltInPreset preset, out List<string> errors)
        {
            errors = new List<string>();
            string text = ReadText(preset);
            if (text == null)
            {
                errors.Add(Locale.L(
                    "preset da BR ausente no executável: ",
                    "BR preset missing from the executable: ",
                    "preset de BR ausente en el ejecutable: ") +
                    (preset == null ? "?" : preset.Name));
                return new List<FlagSeed>();
            }

            List<FlagSeed> flags = Library.ParseFlags(text, out errors);
            if (flags.Count == 0 && errors.Count == 0)
                errors.Add(Locale.L(
                    "preset da BR vazio: ", "empty BR preset: ", "preset de BR vacío: ") +
                    (preset == null ? "?" : preset.Name));
            return flags;
        }

        // Writes the bundled JSON under ClientSettings.PresetDir. Its file
        // stem is the preset name that Library.Presets() then lists.
        public static bool Install(BuiltInPreset preset, out string error)
        {
            error = null;
            if (preset == null)
            {
                error = Locale.L("preset da BR inválido", "invalid BR preset", "preset de BR inválido");
                return false;
            }

            try
            {
                ClientSettings.EnsureFolders();
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            return Install(preset, Library.PresetPath(preset.Name), out error);
        }

        internal static bool Install(BuiltInPreset preset, string path, out string error)
        {
            error = null;
            string text = ReadText(preset);
            List<string> parseErrors = new List<string>();
            List<FlagSeed> flags = text == null
                ? new List<FlagSeed>()
                : Library.ParseFlags(text, out parseErrors);
            if (text == null || flags.Count == 0)
            {
                error = parseErrors.Count > 0
                    ? parseErrors[0]
                    : Locale.L("preset da BR vazio: ", "empty BR preset: ", "preset de BR vacío: ") + preset.Name;
                return false;
            }

            try
            {
                if (File.Exists(path))
                {
                    try
                    {
                        if (string.Equals(File.ReadAllText(path), text, StringComparison.Ordinal))
                            return true;
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
                Library.WriteAtomic(path, text);
                return true;
            }
            catch (IOException ex)
            {
                error = ex.Message;
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                error = ex.Message;
                return false;
            }
            catch (SecurityException ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
