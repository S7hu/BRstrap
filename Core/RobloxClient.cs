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
                return value;
            return "version-" + value;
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

        public static List<ClientInstall> Installs()
        {
            List<ClientInstall> list = new List<ClientInstall>();
            string versions = Path.Combine(ClientSettings.RobloxRoot, "Versions");

            string[] dirs;
            try
            {
                if (!Directory.Exists(versions)) return list;
                dirs = Directory.GetDirectories(versions, "version-*");
            }
            catch (IOException)
            {
                return list;
            }
            catch (UnauthorizedAccessException)
            {
                return list;
            }

            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < dirs.Length; i++)
            {
                string exe = Path.Combine(dirs[i], "RobloxPlayerBeta.exe");
                if (!File.Exists(exe)) continue;

                list.Add(new ClientInstall
                {
                    Version = Path.GetFileName(dirs[i]).Replace("version-", string.Empty),
                    Folder = dirs[i],
                    Exe = exe
                });
            }
            return list;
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
                error = "nenhuma instalação do Roblox encontrada";
                return 0;
            }

            try
            {
                ProcessStartInfo info = new ProcessStartInfo(install.Exe);
                info.WorkingDirectory = install.Folder;
                info.UseShellExecute = true;

                Process process = Process.Start(info);
                if (process == null)
                {
                    error = "o processo não subiu";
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

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateEvent(IntPtr attributes, bool manualReset,
            bool initialState, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetEvent(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
