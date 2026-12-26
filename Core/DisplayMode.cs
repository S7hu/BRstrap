using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace BRStrap.Core
{
    // Old display-resolution mode (kept to restore backups from older builds).
    internal static class DisplayMode
    {
        private const int DM_PELSWIDTH = 0x00080000;
        private const int DM_PELSHEIGHT = 0x00100000;
        private const int DM_DISPLAYFREQUENCY = 0x00400000;
        private const int DISP_CHANGE_SUCCESSFUL = 0;
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int CDS_FULLSCREEN = 0x00000004;

        private static readonly object Gate = new object();

        private sealed class Mode
        {
            public int Width;
            public int Height;
            public int Frequency;
            public int Bits;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        private static extern int ChangeDisplaySettings(ref DEVMODE devMode, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        private static extern int ChangeDisplaySettings(IntPtr devMode, int flags);

        private static string BackupPath
        {
            get { return Path.Combine(ClientSettings.AppDir, "display-mode.json"); }
        }

        public static void ApplyLowResolution(out string message)
        {
            lock (Gate)
            {
                message = string.Empty;
                try
                {
                    Mode current = Current();
                    if (current == null)
                    {
                        message = Locale.L("não foi possível ler a resolução atual",
                            "could not read the current resolution",
                            "no se pudo leer la resolución actual");
                        return;
                    }

                    // The target is always computed from the user's ORIGINAL
                    // resolution (the backup), never from the current one.
                    // Otherwise every re-apply (startup, watchdog tick) would
                    // pick a resolution lower than the previous step and the
                    // display would cascade down: 1920x1080 -> 800x600 -> 640x480.
                    Mode original = ReadBackup();
                    if (original == null)
                    {
                        // First call: remember the user's resolution before
                        // touching anything.
                        EnsureBackup(current);
                        original = ReadBackup() ?? current;
                    }

                    Mode target = PickTarget(original);
                    if (target == null)
                    {
                        // No low mode available: undo any partial change so the
                        // user is never left on a lower resolution than before.
                        if (current.Width != original.Width || current.Height != original.Height)
                            Restore(false, out message);
                        else
                            message = Locale.L("nenhuma resolução baixa compatível encontrada",
                                "no compatible lower resolution found",
                                "no se encontró una resolución baja compatible");
                        return;
                    }

                    if (current.Width == target.Width && current.Height == target.Height)
                    {
                        // Already at target: idempotent, nothing to do.
                        return;
                    }

                    if (current.Width == original.Width && current.Height == original.Height)
                    {
                        message = Locale.L("resolução original ", "original resolution ", "resolución original ") +
                            original.Width + "x" + original.Height +
                            " -> " + target.Width + "x" + target.Height +
                            Locale.L(" (restaura ao desligar/fechar)", " (restores on OFF/close)",
                                " (se restaura al desactivar/cerrar)");
                    }
                    else
                    {
                        message = Locale.L("resolução ", "resolution ", "resolución ") +
                            current.Width + "x" + current.Height +
                            " -> " + target.Width + "x" + target.Height +
                            Locale.L(" (alvo do modo desempenho)", " (performance mode target)",
                                " (objetivo del modo rendimiento)");
                    }

                    DEVMODE dm = new DEVMODE();
                    dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                    dm.dmPelsWidth = target.Width;
                    dm.dmPelsHeight = target.Height;
                    dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT;
                    if (current.Frequency > 0)
                    {
                        dm.dmDisplayFrequency = current.Frequency;
                        dm.dmFields |= DM_DISPLAYFREQUENCY;
                    }

                    int result = ChangeDisplaySettings(ref dm, CDS_FULLSCREEN);
                    if (result == DISP_CHANGE_SUCCESSFUL)
                    {
                        message = "Windows " + current.Width + "x" + current.Height +
                            " -> " + target.Width + "x" + target.Height +
                            Locale.L(" (restaura ao desligar/fechar)", " (restores on OFF/close)",
                                " (se restaura al desactivar/cerrar)");
                    }
                    else
                    {
                        message = Locale.L("falha ao mudar a resolução do Windows (code ",
                            "failed to change the Windows resolution (code ",
                            "falló al cambiar la resolución de Windows (código ") + result + ")";
                    }
                }
                catch (Exception ex)
                {
                    message = Locale.L("falha ao mudar a resolução: ",
                        "failed to change the resolution: ",
                        "falló al cambiar la resolución: ") + ex.Message;
                }
            }
        }

        public static void Restore(out string message)
        {
            Restore(false, out message);
        }

        public static void Restore(bool forceReset, out string message)
        {
            lock (Gate)
            {
                message = string.Empty;
                try
                {
                    Mode backup = ReadBackup();
                    if (backup == null)
                    {
                        // No backup file. Only force-reset when explicitly asked
                        // (user turned perf mode off) to avoid resetting unrelated
                        // temporary display changes on normal app close/open.
                        if (forceReset)
                        {
                            int r = ChangeDisplaySettings(IntPtr.Zero, 0);
                            if (r == DISP_CHANGE_SUCCESSFUL)
                                message = Locale.L("Windows: resolução temporária resetada",
                                    "Windows: temporary resolution reset",
                                    "Windows: resolución temporal restablecida");
                            else
                                message = Locale.L("falha ao resetar a resolução do Windows (code ",
                                    "failed to reset the Windows resolution (code ",
                                    "falló al restablecer la resolución de Windows (código ") + r + ")";
                        }
                        return;
                    }

                    Mode current = Current();
                    if (current != null && current.Width == backup.Width && current.Height == backup.Height)
                    {
                        TryDeleteBackup();
                        message = Locale.L("Windows já está em ", "Windows is already at ",
                            "Windows ya está en ") + backup.Width + "x" + backup.Height;
                        return;
                    }

                    // Undo the temporary CDS_FULLSCREEN change.
                    int result = ChangeDisplaySettings(IntPtr.Zero, 0);
                    if (result == DISP_CHANGE_SUCCESSFUL)
                    {
                        TryDeleteBackup();
                        Mode after = Current();
                        if (after != null)
                            message = Locale.L("Windows restaurado para ", "Windows restored to ",
                                "Windows restablecido a ") + after.Width + "x" + after.Height;
                        else
                            message = Locale.L("Windows restaurado para ", "Windows restored to ",
                                "Windows restablecido a ") + backup.Width + "x" + backup.Height;
                        return;
                    }

                    // Fallback: explicitly set the backed-up mode.
                    DEVMODE dm = new DEVMODE();
                    dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                    dm.dmPelsWidth = backup.Width;
                    dm.dmPelsHeight = backup.Height;
                    dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT;
                    if (backup.Frequency > 0)
                    {
                        dm.dmDisplayFrequency = backup.Frequency;
                        dm.dmFields |= DM_DISPLAYFREQUENCY;
                    }
                    if (backup.Bits > 0)
                    {
                        dm.dmBitsPerPel = backup.Bits;
                        dm.dmFields |= 0x00040000; // DM_BITSPERPEL
                    }

                    result = ChangeDisplaySettings(ref dm, CDS_FULLSCREEN);
                    if (result == DISP_CHANGE_SUCCESSFUL)
                    {
                        TryDeleteBackup();
                        message = Locale.L("Windows restaurado para ", "Windows restored to ",
                            "Windows restablecido a ") + backup.Width + "x" + backup.Height;
                    }
                    else
                    {
                        // Keep backup so we can retry on next close/start.
                        message = Locale.L("falha ao restaurar a resolução do Windows (code ",
                            "failed to restore the Windows resolution (code ",
                            "falló al restaurar la resolución de Windows (código ") + result + ")";
                    }
                }
                catch (Exception ex)
                {
                    message = Locale.L("falha ao restaurar a resolução: ",
                        "failed to restore the resolution: ",
                        "falló al restaurar la resolución: ") + ex.Message;
                }
            }
        }

        private static Mode Current()
        {
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm)) return null;
            Mode mode = new Mode();
            mode.Width = dm.dmPelsWidth;
            mode.Height = dm.dmPelsHeight;
            mode.Frequency = dm.dmDisplayFrequency;
            mode.Bits = dm.dmBitsPerPel;
            if (mode.Width <= 0 || mode.Height <= 0) return null;
            return mode;
        }

        private static List<Mode> SupportedModes()
        {
            List<Mode> list = new List<Mode>();
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            for (int i = 0; EnumDisplaySettings(null, i, ref dm); i++)
            {
                if (dm.dmPelsWidth < 640 || dm.dmPelsHeight < 480) continue;
                Mode mode = new Mode();
                mode.Width = dm.dmPelsWidth;
                mode.Height = dm.dmPelsHeight;
                mode.Frequency = dm.dmDisplayFrequency;
                mode.Bits = dm.dmBitsPerPel;
                list.Add(mode);
                dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            }
            return list;
        }

        private static Mode PickTarget(Mode current)
        {
            if (current == null) return null;
            List<Mode> modes = SupportedModes();

            // Prefer common "FPS boost" low resolutions (stretched fullscreen look).
            // 800x600 is the aggressive low-res choice seen in many Roblox FPS tutorials.
            int[,] prefs = new int[,]
            {
                { 800, 600 },
                { 1024, 768 },
                { 960, 720 },
                { 1024, 576 },
                { 1280, 720 },
                { 1280, 768 },
                { 1366, 768 }
            };

            int curFreq = current.Frequency;
            for (int p = 0; p < prefs.GetLength(0); p++)
            {
                int w = prefs[p, 0];
                int h = prefs[p, 1];
                if (w >= current.Width && h >= current.Height) continue;

                Mode best = null;
                for (int i = 0; i < modes.Count; i++)
                {
                    Mode m = modes[i];
                    if (m.Width != w || m.Height != h) continue;
                    if (best == null) { best = m; continue; }
                    // Prefer same frequency, then higher frequency, then higher bits.
                    bool bestFreqMatch = best.Frequency == curFreq;
                    bool mFreqMatch = m.Frequency == curFreq;
                    if (!bestFreqMatch && mFreqMatch) { best = m; continue; }
                    if (bestFreqMatch == mFreqMatch)
                    {
                        if (m.Frequency > best.Frequency) best = m;
                        else if (m.Frequency == best.Frequency && m.Bits > best.Bits) best = m;
                    }
                }
                if (best != null) return best;
            }

            // Fallback: lowest supported mode not larger than 1280x720.
            Mode fallback = null;
            for (int i = 0; i < modes.Count; i++)
            {
                Mode m = modes[i];
                if (m.Width > 1280 || m.Height > 720) continue;
                if (m.Width >= current.Width || m.Height >= current.Height) continue;
                long area = (long)m.Width * m.Height;
                long bestArea = fallback == null ? long.MaxValue : ((long)fallback.Width * fallback.Height);
                if (fallback == null || area < bestArea) fallback = m;
            }
            return fallback;
        }

        private static int ReadInt(JObj obj, string key)
        {
            if (obj == null) return 0;
            object v = obj[key];
            if (v is long) return (int)(long)v;
            if (v is int) return (int)v;
            if (v is double) return (int)(double)v;
            if (v is string)
            {
                int n;
                if (int.TryParse((string)v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            }
            return 0;
        }

        private static void EnsureBackup(Mode current)
        {
            if (current == null) return;
            if (ReadBackup() != null) return; // keep original (rewrite if missing/corrupt)
            JObj root = new JObj();
            root["width"] = (long)current.Width;
            root["height"] = (long)current.Height;
            root["frequency"] = (long)current.Frequency;
            Directory.CreateDirectory(ClientSettings.AppDir);
            Library.WriteAtomic(BackupPath, Json.Write(root, true));
        }

        private static Mode ReadBackup()
        {
            try
            {
                if (!File.Exists(BackupPath)) return null;
                JObj root = Json.ParseObject(File.ReadAllText(BackupPath));
                Mode mode = new Mode();
                mode.Width = ReadInt(root, "width");
                mode.Height = ReadInt(root, "height");
                mode.Frequency = ReadInt(root, "frequency");
                if (mode.Width <= 0 || mode.Height <= 0) return null;
                return mode;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void TryDeleteBackup()
        {
            try { if (File.Exists(BackupPath)) File.Delete(BackupPath); }
            catch (Exception) { }
        }

        public static bool HasBackup()
        {
            try { return File.Exists(BackupPath); }
            catch (Exception) { return false; }
        }
    }
}
