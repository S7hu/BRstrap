// Roblox side: which client is installed, is it running, start it, and hold
// the singleton event so a second client is allowed in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace BRStrap.Core
{
    public sealed class ClientInstall
    {
        public string Version;
        public string Folder;
        public string Exe;

        // version-<hash> folder name, without the Versions parent path.
        public string Name { get { return Path.GetFileName(Folder); } }
    }

    public static class RobloxClient
    {
        private const string SingletonName = "ROBLOX_singletonEvent";

        private static IntPtr _singleton;
        private static string _preferred = string.Empty;

        public static string Preferred { get { return _preferred; } }

        public static void SetPreferred(string version)
        {
            _preferred = NormalizeVersion(version);
        }

        public static string NormalizeVersion(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            value = value.Trim();
            if (value.StartsWith("version-", StringComparison.OrdinalIgnoreCase))
                return "version-" + value.Substring("version-".Length).ToLowerInvariant();
            return "version-" + value.ToLowerInvariant();
        }

        public static string BareVersion(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            value = value.Trim();
            if (value.StartsWith("version-", StringComparison.OrdinalIgnoreCase))
                value = value.Substring("version-".Length);
            return value;
        }

        // "version-abc" and "abc" are the same build; empty never matches.
        public static bool SameVersion(string a, string b)
        {
            string left = BareVersion(a ?? string.Empty);
            string right = BareVersion(b ?? string.Empty);
            return left.Length > 0 &&
                   string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsValidVersion(string value)
        {
            string guid = NormalizeVersion(value);
            string prefix = "version-";
            if (!guid.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            string hash = guid.Substring(prefix.Length);
            if (hash.Length != 16) return false;

            for (int i = 0; i < hash.Length; i++)
            {
                if (!Uri.IsHexDigit(hash[i])) return false;
            }
            return true;
        }

        // RobloxPlayerBeta checks for this updater in its own version folder at
        // launch. When the file is missing it logs "Updater not found. Skipping
        // update." and keeps running the installed build instead of silently
        // downloading and restarting into a newer one. BRstrap keeps the file
        // parked under a different name, so nothing is deleted and the block
        // can be undone by renaming it back.
        public const string UpdaterFileName = "RobloxPlayerInstaller.exe";
        public const string ParkedUpdaterFileName = "RobloxPlayerInstaller.exe.brstrap-disabled";

        public static int BlockAutoUpdates(List<string> errors)
        {
            int blocked = 0;
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string localRoot = ClientSettings.RobloxRoot;
            string machineRoot = MachineRobloxRoot;
            BlockAutoUpdatesInRoot(localRoot, visited, errors, ref blocked);

            // A per-user BRstrap cannot rename files under Program Files, so
            // scanning that root unprivileged would only emit a permission
            // error on every launch. When elevated all builds are guarded;
            // otherwise only the active machine build is attempted, so a user
            // that selects a per-machine version still gets the warning.
            if (ClientSettings.IsElevated())
            {
                BlockAutoUpdatesInRoot(machineRoot, visited, errors, ref blocked);
            }
            else
            {
                ClientInstall active = Newest();
                if (active != null && IsUnderRoot(active.Folder, machineRoot))
                    BlockUpdaterInFolder(active.Folder, visited, errors, ref blocked);
            }
            return blocked;
        }

        private static bool IsUnderRoot(string folder, string root)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(root)) return false;
            try
            {
                string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
                string fullFolder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
                return fullFolder.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void BlockAutoUpdatesInRoot(string root, HashSet<string> visited,
            List<string> errors, ref int blocked)
        {
            if (string.IsNullOrEmpty(root)) return;
            string versions;
            string[] dirs;
            try
            {
                versions = Path.Combine(root, "Versions");
                if (!Directory.Exists(versions)) return;
                dirs = Directory.GetDirectories(versions, "version-*");
            }
            catch (Exception ex)
            {
                if (errors != null) errors.Add(root + ": " + ex.Message);
                return;
            }

            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < dirs.Length; i++)
                BlockUpdaterInFolder(dirs[i], visited, errors, ref blocked);
        }

        private static void BlockUpdaterInFolder(string folder, HashSet<string> visited,
            List<string> errors, ref int blocked)
        {
            string full;
            try { full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar); }
            catch (Exception) { return; }
            if (!visited.Add(full)) return;

            string updater = Path.Combine(full, UpdaterFileName);
            string parked = Path.Combine(full, ParkedUpdaterFileName);
            try
            {
                if (!File.Exists(updater)) return;
                if (File.Exists(parked)) File.Delete(parked);
                File.Move(updater, parked);
                blocked++;
            }
            catch (Exception ex)
            {
                if (errors != null) errors.Add(updater + ": " + ex.Message);
            }
        }

        public static bool IsInstalled(string version)
        {
            string folder = NormalizeVersion(version);
            if (folder.Length == 0) return false;

            List<ClientInstall> installs = Installs();
            for (int i = 0; i < installs.Count; i++)
            {
                if (string.Equals(installs[i].Name, folder, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // Validates a downloaded installer before Windows executes it: a CDN
        // error page or a truncated download must never be started. Requires
        // a PE image (MZ header + e_lfanew pointing at a PE\0\0 signature)
        // within sane installer bounds.
        public static bool IsValidExecutable(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                FileInfo info = new FileInfo(path);
                if (!info.Exists || info.Length < 128 || info.Length > 512L * 1024L * 1024L)
                    return false;

                using (FileStream stream = new FileStream(path, FileMode.Open,
                    FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    byte[] dos = new byte[64];
                    if (ReadFully(stream, dos, dos.Length) < dos.Length) return false;
                    if (dos[0] != (byte)'M' || dos[1] != (byte)'Z') return false;

                    long peOffset = dos[0x3C] | ((long)dos[0x3D] << 8) |
                        ((long)dos[0x3E] << 16) | ((long)dos[0x3F] << 24);
                    if (peOffset < 0x40 || peOffset > info.Length - 88) return false;

                    stream.Seek(peOffset, SeekOrigin.Begin);
                    byte[] pe = new byte[88];
                    if (ReadFully(stream, pe, pe.Length) < pe.Length) return false;
                    if (pe[0] != (byte)'P' || pe[1] != (byte)'E' ||
                        pe[2] != 0 || pe[3] != 0) return false;

                    int machine = pe[4] | (pe[5] << 8);
                    if (machine != 0x014C && machine != 0x8664) return false;

                    // Optional header: PE32 (0x10B) or PE32+ (0x20B), with
                    // SizeOfHeaders at optional-header offset 60.
                    int magic = pe[24] | (pe[25] << 8);
                    if (magic != 0x010B && magic != 0x020B) return false;
                    long sizeOfHeaders = pe[84] | ((long)pe[85] << 8) |
                        ((long)pe[86] << 16) | ((long)pe[87] << 24);
                    return sizeOfHeaders > 0 && sizeOfHeaders <= info.Length;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int ReadFully(Stream stream, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int got = stream.Read(buffer, read, count - read);
                if (got <= 0) break;
                read += got;
            }
            return read;
        }

        // Per-user installs live in %LOCALAPPDATA%\Roblox. When BRstrap (or the
        // Roblox installer) runs elevated, Roblox installs per-machine under
        // Program Files instead; both roots must be scanned or a successful
        // install looks like a failure.
        public static string MachineRobloxRoot
        {
            get
            {
                string overrideRoot = Environment.GetEnvironmentVariable("BRSTRAP_ROBLOX_MACHINE_ROOT");
                if (!string.IsNullOrEmpty(overrideRoot)) return overrideRoot;

                string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (string.IsNullOrEmpty(programFiles)) return string.Empty;
                return Path.Combine(programFiles, "Roblox");
            }
        }

        public static List<ClientInstall> Installs()
        {
            List<ClientInstall> list = new List<ClientInstall>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ScanRoot(ClientSettings.RobloxRoot, list, seen);
            ScanRoot(MachineRobloxRoot, list, seen);

            list.Sort(delegate(ClientInstall a, ClientInstall b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private static void ScanRoot(string root, List<ClientInstall> list, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(root)) return;
            string versions = Path.Combine(root, "Versions");

            string[] dirs;
            try
            {
                if (!Directory.Exists(versions)) return;
                dirs = Directory.GetDirectories(versions, "version-*");
            }
            catch (IOException)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }

            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < dirs.Length; i++)
            {
                string name = Path.GetFileName(dirs[i]);
                if (seen.Contains(name)) continue;

                string exe = Path.Combine(dirs[i], "RobloxPlayerBeta.exe");
                if (!File.Exists(exe)) continue;

                seen.Add(name);
                list.Add(new ClientInstall
                {
                    Version = BareVersion(name),
                    Folder = dirs[i],
                    Exe = exe
                });
            }
        }

        // Active build: the version picked in Settings when it is still
        // installed, otherwise the most recently written installation.
        public static ClientInstall Newest()
        {
            List<ClientInstall> installs = Installs();
            if (installs.Count == 0) return null;

            ClientInstall preferred = FindPreferred(installs);
            if (preferred != null) return preferred;
            return NewestInstalled(installs);
        }

        public static ClientInstall NewestInstalled()
        {
            return NewestInstalled(Installs());
        }

        private static ClientInstall NewestInstalled(List<ClientInstall> installs)
        {
            if (installs.Count == 0) return null;

            ClientInstall best = installs[0];
            DateTime stamp = DateTime.MinValue;

            for (int i = 0; i < installs.Count; i++)
            {
                DateTime current = File.GetLastWriteTimeUtc(installs[i].Exe);
                if (current > stamp) { stamp = current; best = installs[i]; }
            }
            return best;
        }

        private static ClientInstall FindPreferred(List<ClientInstall> installs)
        {
            if (string.IsNullOrEmpty(_preferred)) return null;

            string bare = BareVersion(_preferred);
            for (int i = 0; i < installs.Count; i++)
            {
                if (string.Equals(installs[i].Name, _preferred,
                        StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(installs[i].Version, bare,
                        StringComparison.OrdinalIgnoreCase))
                    return installs[i];
            }
            return null;
        }

        public static int Running()
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName("RobloxPlayerBeta");
            }
            catch (Exception)
            {
                // The status probe must never take the UI down. -1 means
                // "unknown": callers that write settings treat it as possibly
                // running and wait for a clear answer.
                return -1;
            }

            try
            {
                return processes.Length;
            }
            finally
            {
                for (int i = 0; i < processes.Length; i++)
                    processes[i].Dispose();
            }
        }

        // OS-level FPS help (no flags): raise the priority of the Roblox game
        // process while performance mode is on and turn off EcoQoS / power
        // throttling for it, so Windows does not park its threads on efficiency
        // cores or slow them down. The tray-only helper process Roblox keeps
        // around after launch-to-tray has no game window and stays at Idle.
        // Restoring only touches processes raised here.
        public static int SetPriorityBoost(bool enable, out string error)
        {
            error = null;
            int changed = 0;
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName("RobloxPlayerBeta");
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return 0;
            }

            try
            {
                for (int i = 0; i < processes.Length; i++)
                {
                    try
                    {
                        Process process = processes[i];
                        if (process.HasExited) continue;

                        if (!enable)
                        {
                            bool tracked;
                            lock (PowerGate) tracked = EcoQosOff.Contains(process.Id);
                            ProcessPriorityClass current = process.PriorityClass;
                            bool hadPriority = current == ProcessPriorityClass.High ||
                                current == ProcessPriorityClass.AboveNormal;
                            if (!hadPriority && !tracked) continue;

                            if (hadPriority) process.PriorityClass = ProcessPriorityClass.Normal;
                            if (tracked)
                            {
                                SetPowerThrottling(process, true);
                                lock (PowerGate) EcoQosOff.Remove(process.Id);
                            }
                            changed++;
                            continue;
                        }

                        if (!IsGameProcess(process)) continue;
                        bool priorityChanged = process.PriorityClass != ProcessPriorityClass.High;
                        if (priorityChanged) process.PriorityClass = ProcessPriorityClass.High;

                        // Already at High and EcoQoS already off from an earlier
                        // probe: nothing to do, so the per-second watchdog does
                        // not even open a process handle for the game.
                        bool ecoTracked;
                        lock (PowerGate) ecoTracked = EcoQosOff.Contains(process.Id);
                        if (!priorityChanged && ecoTracked) continue;

                        // 0 = execution-speed control off (no EcoQoS);
                        // tracked only when the API accepted it.
                        bool ecoOk = SetPowerThrottling(process, false);
                        bool ecoNew = false;
                        if (ecoOk && !ecoTracked)
                        {
                            lock (PowerGate) ecoNew = EcoQosOff.Add(process.Id);
                        }
                        if (priorityChanged || ecoNew) changed++;
                    }
                    catch (Exception ex)
                    {
                        if (string.IsNullOrEmpty(error)) error = ex.Message;
                    }
                }

                if (!enable)
                {
                    lock (PowerGate) EcoQosOff.Clear();
                }
            }
            finally
            {
                for (int i = 0; i < processes.Length; i++)
                    processes[i].Dispose();
            }

            return changed;
        }

        // EcoQoS is the Windows power-throttling hint that lets the scheduler
        // run a process' threads at lower efficiency. Setting ControlMask to
        // EXECUTION_SPEED with StateMask 0 turns that hint off explicitly;
        // clearing both masks (restore) returns the process to the system
        // default. GetProcessInformation for this class is unsupported on
        // Windows 10, so BRStrap keeps track of the processes it asked for.
        private static bool SetPowerThrottling(Process process, bool restore)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = OpenProcess(ProcessSetInformation, false, process.Id);
                if (handle == IntPtr.Zero) return false;

                PowerThrottlingState state = new PowerThrottlingState();
                state.Version = PowerThrottlingCurrentVersion;
                state.ControlMask = restore ? 0u : PowerThrottlingExecutionSpeed;
                state.StateMask = 0u;
                return SetProcessInformation(handle, ProcessPowerThrottlingClass, ref state,
                    (uint)Marshal.SizeOf(typeof(PowerThrottlingState)));
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (handle != IntPtr.Zero) CloseHandle(handle);
            }
        }

        // The game process owns a visible, unowned top-level window once the
        // player is in game (or on its loading screen); it stays the same window
        // when minimized. The helper left behind by launch-to-tray only owns a
        // hidden tray icon, so it never matches.
        internal static bool HasGameWindow(Process process)
        {
            IntPtr hwnd;
            try { hwnd = process.MainWindowHandle; }
            catch (Exception) { return false; }
            if (hwnd == IntPtr.Zero) return false;
            if (!IsWindowVisible(hwnd)) return false;
            if (GetWindow(hwnd, 4 /* GW_OWNER */) != IntPtr.Zero) return false;
            return true;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        // Some builds keep the game top-level window unowned without exposing
        // it as Process.MainWindowHandle for the process we enumerate. Fall
        // back to any visible, unowned top-level window (minimized included).
        private static bool HasVisibleTopWindow(int pid)
        {
            bool found = false;
            try
            {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    uint owner;
                    GetWindowThreadProcessId(hWnd, out owner);
                    if (owner != (uint)pid) return true;
                    if (!IsWindowVisible(hWnd)) return true;
                    if (GetWindow(hWnd, 4 /* GW_OWNER */) != IntPtr.Zero) return true;
                    found = true;
                    return false;
                }, IntPtr.Zero);
            }
            catch (Exception) { }
            return found;
        }

        internal static bool IsGameProcess(Process process)
        {
            if (process == null) return false;
            try
            {
                if (process.HasExited) return false;
                if (HasGameWindow(process)) return true;
                return HasVisibleTopWindow(process.Id);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Number of Roblox *game* processes (visible game window), ignoring
        // the launch-to-tray helper that stays alive after the player closes.
        public static int GameRunning()
        {
            Process[] processes;
            try { processes = Process.GetProcessesByName("RobloxPlayerBeta"); }
            catch (Exception) { return 0; }

            int count = 0;
            try
            {
                for (int i = 0; i < processes.Length; i++)
                {
                    try
                    {
                        if (IsGameProcess(processes[i])) count++;
                    }
                    catch (Exception) { }
                }
            }
            finally
            {
                for (int i = 0; i < processes.Length; i++)
                {
                    try { processes[i].Dispose(); } catch (Exception) { }
                }
            }
            return count;
        }

        // --- Windows timer resolution (non-flag FPS/frame-pacing help) ---
        // The default 15.6 ms system timer quantizes sleep/timeout waits; games
        // that pace frames or poll with short waits benefit from a 1 ms timer.
        // Only held while a boosted game is running and released on disable,
        // game close and app exit.
        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint milliseconds);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint milliseconds);

        private static readonly object TimerGate = new object();
        private static int _timerHolds;

        public static bool SetHighResolutionTimer(bool enable)
        {
            lock (TimerGate)
            {
                if (enable)
                {
                    if (_timerHolds == 0)
                    {
                        try { if (TimeBeginPeriod(1) != 0) return false; }
                        catch (Exception) { return false; }
                    }
                    _timerHolds++;
                    return true;
                }

                if (_timerHolds <= 0) return false;
                _timerHolds--;
                if (_timerHolds == 0)
                {
                    try { TimeEndPeriod(1); } catch (Exception) { }
                }
                return true;
            }
        }

        public static bool HighResolutionTimerActive
        {
            get { lock (TimerGate) return _timerHolds > 0; }
        }
        public static bool HoldSingleton()
        {
            if (_singleton != IntPtr.Zero) return true;

            _singleton = CreateEvent(IntPtr.Zero, false, false, SingletonName);
            if (_singleton == IntPtr.Zero) return false;

            SetEvent(_singleton);
            return true;
        }

        public static void ReleaseSingleton()
        {
            if (_singleton == IntPtr.Zero) return;
            CloseHandle(_singleton);
            _singleton = IntPtr.Zero;
        }

        public static int Launch(out string error)
        {
            error = null;
            ClientInstall install = Newest();
            if (install == null)
            {
                error = Locale.L("nenhuma instalação do Roblox encontrada",
                    "no Roblox installation found",
                    "no se encontró ninguna instalación de Roblox");
                return 0;
            }

            try
            {
                // Last check right before starting: a freshly deployed build
                // (or a manual launch of Roblox's own updater) must not sneak
                // an automatic update past the guard.
                BlockAutoUpdates(null);

                ProcessStartInfo info = new ProcessStartInfo(install.Exe);
                info.WorkingDirectory = install.Folder;
                info.UseShellExecute = true;

                Process process = Process.Start(info);
                if (process == null)
                {
                    error = Locale.L("o processo não subiu", "the process did not start",
                        "el proceso no se inició");
                    return 0;
                }

                try
                {
                    return process.Id;
                }
                finally
                {
                    process.Dispose();
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return 0;
            }
        }

        // Roblox-only window performance mode (does NOT touch global Windows display resolution).
        // Applies borderless low-res window to Roblox while perf mode is on, restores on off/close.
        private sealed class WindowBackup
        {
            public int Style;
            public int ExStyle;
            public RECT Rect;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const int WS_MINIMIZE = 0x20000000;
        private const int WS_MAXIMIZE = 0x01000000;
        private const int WS_SYSMENU = 0x00080000;
        private const int WS_EX_DLGMODALFRAME = 0x00000001;
        private const int WS_EX_WINDOWEDGE = 0x00000100;
        private const int WS_EX_CLIENTEDGE = 0x00000200;
        private const int WS_EX_STATICEDGE = 0x00020000;
        private const int SWP_NOZORDER = 0x0004;
        private const int SWP_FRAMECHANGED = 0x0020;
        private const int SWP_SHOWWINDOW = 0x0040;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private static readonly object WindowGate = new object();
        private static readonly Dictionary<IntPtr, WindowBackup> WindowBackups = new Dictionary<IntPtr, WindowBackup>();

        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, int uFlags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")] private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        private static int GetWindowLong(IntPtr hWnd, int nIndex)
        {
            if (IntPtr.Size == 8) return (int)(long)GetWindowLongPtr64(hWnd, nIndex);
            return GetWindowLong32(hWnd, nIndex);
        }

        private static void SetWindowLong(IntPtr hWnd, int nIndex, int value)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(hWnd, nIndex, new IntPtr(value));
            else SetWindowLong32(hWnd, nIndex, value);
        }

        public static int ApplyPerformanceWindowMode(bool enable, int width, int height, out string message)
        {
            lock (WindowGate)
            {
                message = string.Empty;
                int changed = 0;
                Process[] processes = null;
                try { processes = Process.GetProcessesByName("RobloxPlayerBeta"); }
                catch (Exception ex)
                {
                    message = Locale.L("falha ao enumerar Roblox: ", "failed to enumerate Roblox: ",
                        "error al enumerar Roblox: ") + ex.Message;
                    return 0;
                }

                try
                {
                    int targetW = width > 0 ? width : 800;
                    int targetH = height > 0 ? height : 600;

                    for (int i = 0; i < processes.Length; i++)
                    {
                        Process p = processes[i];
                        try
                        {
                            if (p.HasExited) continue;
                            p.Refresh();
                            IntPtr hWnd = p.MainWindowHandle;
                            if (hWnd == IntPtr.Zero || !IsWindow(hWnd) || !IsWindowVisible(hWnd)) continue;

                            RECT client;
                            if (!GetClientRect(hWnd, out client)) continue;
                            int cw = client.Right - client.Left;
                            int ch = client.Bottom - client.Top;
                            if (cw < 200 || ch < 200) continue; // ignore tiny/hidden helper windows

                            if (enable)
                            {
                                WindowBackup b;
                                if (!WindowBackups.TryGetValue(hWnd, out b))
                                {
                                    RECT wr;
                                    if (!GetWindowRect(hWnd, out wr)) continue;
                                    b = new WindowBackup();
                                    b.Style = GetWindowLong(hWnd, GWL_STYLE);
                                    b.ExStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
                                    b.Rect = wr;
                                    WindowBackups[hWnd] = b;
                                }

                                MONITORINFO mi = new MONITORINFO();
                                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                                IntPtr mon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
                                if (!GetMonitorInfo(mon, ref mi)) continue;
                                int monW = mi.rcMonitor.Right - mi.rcMonitor.Left;
                                int monH = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
                                int useW = targetW;
                                int useH = targetH;
                                // 0x0 means "cover the monitor" (borderless fullscreen) - used with low-res display mode.
                                if (useW <= 0 || useH <= 0) { useW = monW; useH = monH; }
                                int x = mi.rcMonitor.Left + Math.Max(0, (monW - useW) / 2);
                                int y = mi.rcMonitor.Top + Math.Max(0, (monH - useH) / 2);

                                RECT cur;
                                bool hasCur = GetWindowRect(hWnd, out cur);
                                int curW = hasCur ? (cur.Right - cur.Left) : -1;
                                int curH = hasCur ? (cur.Bottom - cur.Top) : -1;
                                int styleNow = GetWindowLong(hWnd, GWL_STYLE);
                                bool hasCaption = (styleNow & WS_CAPTION) != 0 || (styleNow & WS_THICKFRAME) != 0;
                                if (hasCur && curW == targetW && curH == targetH && !hasCaption && cur.Left == x && cur.Top == y)
                                    continue;

                                int style = styleNow;
                                style &= ~(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZE | WS_MAXIMIZE | WS_SYSMENU);
                                int ex = GetWindowLong(hWnd, GWL_EXSTYLE);
                                ex &= ~(WS_EX_DLGMODALFRAME | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE | WS_EX_STATICEDGE);
                                SetWindowLong(hWnd, GWL_STYLE, style);
                                SetWindowLong(hWnd, GWL_EXSTYLE, ex);
                                if (SetWindowPos(hWnd, IntPtr.Zero, x, y, targetW, targetH, SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW))
                                    changed++;
                            }
                            else
                            {
                                WindowBackup b;
                                if (!WindowBackups.TryGetValue(hWnd, out b)) continue;
                                SetWindowLong(hWnd, GWL_STYLE, b.Style);
                                SetWindowLong(hWnd, GWL_EXSTYLE, b.ExStyle);
                                int w = Math.Max(100, b.Rect.Right - b.Rect.Left);
                                int h = Math.Max(100, b.Rect.Bottom - b.Rect.Top);
                                SetWindowPos(hWnd, IntPtr.Zero, b.Rect.Left, b.Rect.Top, w, h, SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
                                WindowBackups.Remove(hWnd);
                                changed++;
                            }
                        }
                        catch (Exception ex) { if (string.IsNullOrEmpty(message)) message = ex.Message; }
                    }

                    if (!enable)
                    {
                        // Cleanup stale handles.
                        List<IntPtr> dead = new List<IntPtr>();
                        foreach (KeyValuePair<IntPtr, WindowBackup> kv in WindowBackups)
                            if (!IsWindow(kv.Key)) dead.Add(kv.Key);
                        for (int i = 0; i < dead.Count; i++) WindowBackups.Remove(dead[i]);
                    }

                    if (string.IsNullOrEmpty(message))
                    {
                        if (enable) message = changed > 0
                            ? Locale.L("janela Roblox 800x600 aplicada (só Roblox, sem mudar a resolução do Windows)",
                                "Roblox window 800x600 applied (Roblox only, Windows resolution unchanged)",
                                "ventana de Roblox 800x600 aplicada (solo Roblox, sin cambiar la resolución de Windows)")
                            : Locale.L("Roblox não encontrado para ajustar a janela",
                                "Roblox not found to adjust the window",
                                "Roblox no encontrado para ajustar la ventana");
                        else message = changed > 0
                            ? Locale.L("janela do Roblox restaurada", "Roblox window restored",
                                "ventana de Roblox restaurada")
                            : string.Empty;
                    }
                }
                finally
                {
                    for (int i = 0; i < processes.Length; i++) { try { processes[i].Dispose(); } catch (Exception) { } }
                }

                return changed;
            }
        }
        // ProcessPowerThrottling = 4; Version 1; EXECUTION_SPEED = 1.
        private const uint ProcessSetInformation = 0x0200;
        private const int ProcessPowerThrottlingClass = 4;
        private const uint PowerThrottlingCurrentVersion = 1;
        private const uint PowerThrottlingExecutionSpeed = 1;

        private static readonly object PowerGate = new object();
        private static readonly HashSet<int> EcoQosOff = new HashSet<int>();

        [StructLayout(LayoutKind.Sequential)]
        private struct PowerThrottlingState
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr process, int infoClass,
            ref PowerThrottlingState info, uint size);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateEvent(IntPtr attributes, bool manualReset,
            bool initialState, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetEvent(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
