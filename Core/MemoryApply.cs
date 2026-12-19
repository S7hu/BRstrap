// Memory apply: finds the flag table inside the running client (or the
// installed exe for a scan), writes typed values into the process, and caches
// the RVA per build.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BRStrap.Core
{
    internal enum MemKind { Bool, Int, Double, Text }

    internal sealed class PeSection
    {
        public string Name;
        public uint VirtualAddress;
        public uint VirtualSize;
        public uint RawPointer;
        public uint RawSize;
    }

    internal sealed class PeImage
    {
        public readonly List<PeSection> Sections = new List<PeSection>();
        public readonly ulong ImageBase;

        public PeImage(string path)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                stream.Position = 60;
                uint peOffset = reader.ReadUInt32();
                stream.Position = peOffset;
                if (reader.ReadUInt32() != 0x4550) throw new InvalidDataException("not a PE file");

                reader.ReadUInt16();
                int sectionCount = reader.ReadUInt16();

                stream.Position = peOffset + 20;
                int optionalSize = reader.ReadUInt16();

                long optionalStart = (long)peOffset + 24;
                stream.Position = optionalStart;
                ushort magic = reader.ReadUInt16();

                stream.Position = optionalStart + (magic == 0x20B ? 24 : 28);
                ImageBase = magic == 0x20B ? reader.ReadUInt64() : (ulong)reader.ReadUInt32();

                long sectionStart = optionalStart + optionalSize;
                for (int i = 0; i < sectionCount; i++)
                {
                    stream.Position = sectionStart + i * 40;
                    PeSection section = new PeSection();
                    section.Name = Encoding.ASCII.GetString(reader.ReadBytes(8)).TrimEnd('\0');
                    section.VirtualSize = reader.ReadUInt32();
                    section.VirtualAddress = reader.ReadUInt32();
                    section.RawSize = reader.ReadUInt32();
                    section.RawPointer = reader.ReadUInt32();
                    Sections.Add(section);
                }
            }
        }

        public PeSection Find(string name)
        {
            for (int i = 0; i < Sections.Count; i++)
            {
                if (string.Equals(Sections[i].Name, name, StringComparison.Ordinal))
                    return Sections[i];
            }
            return null;
        }
    }

    internal sealed class MemHandle : IDisposable
    {
        private const int ProcessVmOperation = 0x0008;
        private const int ProcessVmRead = 0x0010;
        private const int ProcessVmWrite = 0x0020;
        private const int ProcessQueryInformation = 0x0400;

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "OpenProcess")]
        private static extern IntPtr OpenProcessHandle(int access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "ReadProcessMemory")]
        private static extern bool ReadRemoteMemory(IntPtr handle, IntPtr address,
            byte[] buffer, IntPtr size, out IntPtr read);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "WriteProcessMemory")]
        private static extern bool WriteRemoteMemory(IntPtr handle, IntPtr address,
            byte[] buffer, IntPtr size, out IntPtr written);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        public readonly int Pid;
        public long ModuleBase;
        public int ModuleSize;

        private readonly Process _process;
        private IntPtr _handle;

        private MemHandle(int pid, Process process, IntPtr handle)
        {
            Pid = pid;
            _process = process;
            _handle = handle;
        }

        public static MemHandle Open(int pid)
        {
            Process process = Process.GetProcessById(pid);
            int access = ProcessVmOperation | ProcessVmRead | ProcessVmWrite | ProcessQueryInformation;
            IntPtr handle = OpenProcessHandle(access, false, pid);
            if (handle == IntPtr.Zero)
            {
                process.Dispose();
                throw new InvalidOperationException("Falha ao abrir processo (" +
                    Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ")");
            }

            MemHandle mem = new MemHandle(pid, process, handle);
            try
            {
                mem.ModuleBase = process.MainModule.BaseAddress.ToInt64();
                mem.ModuleSize = process.MainModule.ModuleMemorySize;
                return mem;
            }
            catch (Exception ex)
            {
                mem.Dispose();
                throw new InvalidOperationException("não consegui ler o módulo principal: " + ex.Message);
            }
        }

        public byte[] Read(long address, int size)
        {
            byte[] buffer = new byte[size];
            IntPtr read;
            if (!ReadRemoteMemory(_handle, new IntPtr(address), buffer, new IntPtr(size), out read))
                throw new InvalidOperationException("Leitura 0x" +
                    address.ToString("X", CultureInfo.InvariantCulture) + " (" +
                    Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ")");

            if (read.ToInt64() != size)
                throw new InvalidOperationException("leitura parcial em 0x" +
                    address.ToString("X", CultureInfo.InvariantCulture));

            return buffer;
        }

        public void Write(long address, byte[] data)
        {
            IntPtr written;
            if (!WriteRemoteMemory(_handle, new IntPtr(address), data, new IntPtr(data.Length), out written))
                throw new InvalidOperationException("Escrita 0x" +
                    address.ToString("X", CultureInfo.InvariantCulture) + " (" +
                    Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ")");

            if (written.ToInt64() != data.Length)
                throw new InvalidOperationException("escrita parcial em 0x" +
                    address.ToString("X", CultureInfo.InvariantCulture));
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
            if (_process != null) _process.Dispose();
        }
    }

    // Per-build cache: maps each build to the RVAs resolved by the scanner.
    // %LOCALAPPDATA%\BRStrap\offsets.json -> { version, full, flags: { name: "RVA" } }
    internal sealed class RvaCache
    {
        public string Version = string.Empty;
        public bool Full;
        public bool Changed;
        public readonly Dictionary<string, long> Rvas =
            new Dictionary<string, long>(StringComparer.Ordinal);

        // Last parsed file kept in memory, keyed by the file identity that
        // produced it. The per-second memory pass clones this snapshot instead
        // of reading and parsing the whole JSON file again.
        private static readonly object SnapshotGate = new object();
        private static RvaCache _snapshot;
        private static string _snapshotPath = string.Empty;
        private static long _snapshotLength = -1;
        private static DateTime _snapshotStamp = DateTime.MinValue;

        public static string CachePath
        {
            get { return Path.Combine(ClientSettings.AppDir, "offsets.json"); }
        }

        public static RvaCache Load(string version)
        {
            string wanted = version ?? string.Empty;
            RvaCache snapshot = GetSnapshot();
            if (!string.Equals(snapshot.Version, wanted, StringComparison.Ordinal))
            {
                RvaCache empty = new RvaCache();
                empty.Version = wanted;
                return empty;
            }
            return Clone(snapshot);
        }

        // Reads whatever build the file currently holds. Used when the app
        // just wants the newest scan (merge into the catalog), not a specific
        // Roblox install.
        public static RvaCache LoadAny()
        {
            return Clone(GetSnapshot());
        }

        private static RvaCache GetSnapshot()
        {
            string path = CachePath;
            try
            {
                if (!File.Exists(path))
                {
                    lock (SnapshotGate)
                    {
                        if (string.Equals(_snapshotPath, path, StringComparison.OrdinalIgnoreCase))
                        {
                            _snapshot = null;
                            _snapshotPath = string.Empty;
                            _snapshotLength = -1;
                            _snapshotStamp = DateTime.MinValue;
                        }
                    }
                    return new RvaCache();
                }

                FileInfo info = new FileInfo(path);
                long length = info.Length;
                DateTime stamp = info.LastWriteTimeUtc;

                lock (SnapshotGate)
                {
                    if (_snapshot != null &&
                        string.Equals(_snapshotPath, path, StringComparison.OrdinalIgnoreCase) &&
                        _snapshotLength == length && _snapshotStamp == stamp)
                        return _snapshot;
                }

                RvaCache loaded = Parse(File.ReadAllText(path));

                lock (SnapshotGate)
                {
                    _snapshot = Clone(loaded);
                    _snapshotPath = path;
                    _snapshotLength = length;
                    _snapshotStamp = stamp;
                }
                return loaded;
            }
            catch (Exception)
            {
                // A corrupt cache is just a cache: the next scan rebuilds it.
                return new RvaCache();
            }
        }

        internal static RvaCache Parse(string json)
        {
            RvaCache cache = new RvaCache();
            try
            {
                JObj root = Json.ParseObject(json);
                cache.Version = root["version"] as string ?? string.Empty;

                JObj flags = root["flags"] as JObj;
                if (flags != null)
                {
                    foreach (KeyValuePair<string, object> pair in flags)
                    {
                        string hex = pair.Value as string;
                        long rva;
                        if (hex != null && long.TryParse(hex, NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture, out rva))
                            cache.Rvas[pair.Key] = rva;
                    }
                }

                object full = root["full"];
                if (full is bool) cache.Full = (bool)full;
                // A scan that recorded nothing is not complete: keep retrying
                // instead of trusting a zeroed cache forever.
                if (cache.Rvas.Count == 0) cache.Full = false;
            }
            catch (Exception)
            {
                return new RvaCache();
            }
            return cache;
        }

        private static RvaCache Clone(RvaCache source)
        {
            RvaCache copy = new RvaCache();
            if (source == null) return copy;
            copy.Version = source.Version;
            copy.Full = source.Full;
            foreach (KeyValuePair<string, long> pair in source.Rvas)
                copy.Rvas[pair.Key] = pair.Value;
            return copy;
        }

        private static void Remember(RvaCache cache, string path)
        {
            try
            {
                FileInfo info = new FileInfo(path);
                if (!info.Exists)
                {
                    lock (SnapshotGate) { _snapshot = null; _snapshotPath = string.Empty; }
                    return;
                }
                long length = info.Length;
                DateTime stamp = info.LastWriteTimeUtc;
                RvaCache copy = Clone(cache);
                lock (SnapshotGate)
                {
                    _snapshot = copy;
                    _snapshotPath = path;
                    _snapshotLength = length;
                    _snapshotStamp = stamp;
                }
            }
            catch (Exception)
            {
                lock (SnapshotGate) { _snapshot = null; _snapshotPath = string.Empty; }
            }
        }

        public void Save()
        {
            if (!Changed) return;

            try
            {
                ClientSettings.EnsureFolders();

                JObj flags = new JObj();
                foreach (KeyValuePair<string, long> pair in Rvas)
                    flags[pair.Key] = pair.Value.ToString("X", CultureInfo.InvariantCulture);

                JObj root = new JObj();
                root["version"] = Version;
                root["full"] = Full;
                root["flags"] = flags;

                string path = CachePath;
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temp, Json.Write(root, true) + Environment.NewLine,
                        new UTF8Encoding(false));
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    Changed = false;
                    Remember(this, path);
                }
                finally
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch (IOException) { }
                }
            }
            catch (Exception)
            {
                // The cache is an optimization; apply already happened.
            }
        }
    }

    internal sealed class MemFlag
    {
        public string Name;
        public string Bare;
        public FlagEntry Entry;
        public MemKind Kind;
        public string Canonical;
        public string Error;
    }

    internal sealed class MemFlagResult
    {
        public MemFlag Flag;
        public string Status = "pendente";
        public string Detail = string.Empty;
        public long Address;
        public string Previous;
        public string ReadBack;
        public bool Changed;

        public bool Applied { get { return Status == "aplicado"; } }
    }

    internal sealed class MemoryApplyEngine
    {
        private readonly PeImage _pe;
        private readonly string _path;
        private readonly string _version;

        public MemoryApplyEngine(string exePath, string version)
        {
            _pe = new PeImage(exePath);
            _path = exePath;
            _version = version ?? string.Empty;
        }

        public Dictionary<string, long> Resolve(MemHandle mem, RvaCache cache,
            ICollection<string> wanted, bool allowScan)
        {
            Dictionary<string, long> resolved = new Dictionary<string, long>(StringComparer.Ordinal);
            List<string> missing = new List<string>();

            foreach (string name in wanted)
            {
                long rva;
                if (cache.Rvas.TryGetValue(name, out rva)) resolved[name] = rva;
                else missing.Add(name);
            }

            if (missing.Count == 0 || !allowScan) return resolved;

            PeSection data = _pe.Find(".data");
            PeSection rdata = _pe.Find(".rdata");
            if (data == null || rdata == null)
                throw new InvalidOperationException("seções .data/.rdata não encontradas no executável");
            if (data.VirtualSize > int.MaxValue || rdata.VirtualSize > int.MaxValue)
                throw new InvalidOperationException("secao grande demais para ler");

            byte[] dataBytes = mem.Read(mem.ModuleBase + data.VirtualAddress, (int)data.VirtualSize);
            byte[] rdataBytes = mem.Read(mem.ModuleBase + rdata.VirtualAddress, (int)rdata.VirtualSize);

            ResolveSections(resolved, missing, dataBytes, rdataBytes, mem.ModuleBase,
                data.VirtualAddress, rdata.VirtualAddress, cache, true);
            return resolved;
        }

        // Walks the whole flag table and records every plausible name in the
        // per-build cache, so later sessions can resolve any flag without
        // scanning again. The cache is keyed by build, so a Roblox update
        // starts from an empty cache and this runs once more.
        public int ScanAll(MemHandle mem, RvaCache cache, ICollection<string> wanted)
        {
            PeSection data = _pe.Find(".data");
            PeSection rdata = _pe.Find(".rdata");
            if (data == null || rdata == null)
                throw new InvalidOperationException("seções .data/.rdata não encontradas no executável");
            if (data.VirtualSize > int.MaxValue || rdata.VirtualSize > int.MaxValue)
                throw new InvalidOperationException("secao grande demais para ler");

            byte[] dataBytes = mem.Read(mem.ModuleBase + data.VirtualAddress, (int)data.VirtualSize);
            byte[] rdataBytes = mem.Read(mem.ModuleBase + rdata.VirtualAddress, (int)rdata.VirtualSize);

            int before = cache.Rvas.Count;
            ResolveSections(new Dictionary<string, long>(StringComparer.Ordinal), wanted,
                dataBytes, rdataBytes, mem.ModuleBase, data.VirtualAddress,
                rdata.VirtualAddress, cache, true);
            return cache.Rvas.Count - before;
        }

        // File-based twin of ScanAll: works with Roblox closed.
        public int ScanAll(RvaCache cache, ICollection<string> wanted)
        {
            PeSection data = _pe.Find(".data");
            PeSection rdata = _pe.Find(".rdata");
            if (data == null || rdata == null)
                throw new InvalidOperationException("seções .data/.rdata não encontradas no executável");

            byte[] dataBytes = ReadRawSection(data);
            byte[] rdataBytes = ReadRawSection(rdata);

            int before = cache.Rvas.Count;
            ResolveSections(new Dictionary<string, long>(StringComparer.Ordinal), wanted,
                dataBytes, rdataBytes, (long)_pe.ImageBase, data.VirtualAddress,
                rdata.VirtualAddress, cache, true);
            return cache.Rvas.Count - before;
        }

        // Scanning the executable on disk uses the same table layout, but the
        // pointers still carry the PE preferred base instead of the live ASLR base.
        public Dictionary<string, long> ResolveImage(RvaCache cache, ICollection<string> wanted)
        {
            Dictionary<string, long> resolved = new Dictionary<string, long>(StringComparer.Ordinal);
            List<string> missing = new List<string>();

            foreach (string name in wanted)
            {
                long rva;
                if (cache.Rvas.TryGetValue(name, out rva)) resolved[name] = rva;
                else missing.Add(name);
            }

            if (missing.Count == 0) return resolved;

            PeSection data = _pe.Find(".data");
            PeSection rdata = _pe.Find(".rdata");
            if (data == null || rdata == null)
                throw new InvalidOperationException("seções .data/.rdata não encontradas no executável");

            byte[] dataBytes = ReadRawSection(data);
            byte[] rdataBytes = ReadRawSection(rdata);
            ResolveSections(resolved, missing, dataBytes, rdataBytes, (long)_pe.ImageBase,
                data.VirtualAddress, rdata.VirtualAddress, cache, true);
            return resolved;
        }

        // Real flag names are identifiers: ASCII letters, digits and underscores,
        // starting uppercase and with at least one lowercase letter. This keeps
        // unrelated std::string globals out of the per-build cache.
        internal static bool PlausibleFlagName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 4) return false;
            if (!char.IsUpper(name[0])) return false;

            bool lower = false;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (!(char.IsLetterOrDigit(c) || c == '_')) return false;
                if (char.IsLower(c)) lower = true;
            }
            return lower;
        }

        internal static void ResolveSections(Dictionary<string, long> resolved, ICollection<string> wanted,
            byte[] data, byte[] rdata, long pointerBase, uint dataRva, uint rdataRva, RvaCache cache,
            bool recordAll)
        {
            if (data == null || rdata == null || data.Length < 24) return;

            HashSet<string> wantedSet = wanted == null
                ? new HashSet<string>(StringComparer.Ordinal)
                : new HashSet<string>(wanted, StringComparer.Ordinal);
            int maxName = 128;
            int found = 0;

            for (int i = 0; i + 24 <= data.Length; i += 8)
            {
                uint length = BitConverter.ToUInt32(data, i + 16);
                if (length < 1 || length > maxName) continue;
                if (length > rdata.Length) continue;

                long pointer = BitConverter.ToInt64(data, i + 8);
                long offset = pointer - (pointerBase + rdataRva);
                if (offset < 0 || offset > rdata.Length - length) continue;

                bool printable = true;
                for (int j = 0; j < length; j++)
                {
                    byte b = rdata[offset + j];
                    if (b < 32 || b > 126) { printable = false; break; }
                }
                if (!printable) continue;

                string name = Encoding.ASCII.GetString(rdata, (int)offset, (int)length);
                bool wantedName = wantedSet.Contains(name);
                if (!wantedName && (!recordAll || !PlausibleFlagName(name))) continue;
                found++;

                long rva = (long)dataRva + i;
                long known;
                if (!cache.Rvas.TryGetValue(name, out known) || known != rva)
                {
                    cache.Rvas[name] = rva;
                    cache.Changed = true;
                }
                if (wantedName) resolved[name] = rva;
            }

            // Empty scans must not look complete: if the table layout changes
            // and nothing is found, the next run has to try again.
            if (recordAll && !cache.Full && found > 0)
            {
                cache.Full = true;
                cache.Changed = true;
            }
        }

        public List<MemFlagResult> ApplyToProcess(MemHandle mem, RvaCache cache,
            List<MemFlag> flags, bool allowScan)
        {
            List<MemFlagResult> results = new List<MemFlagResult>();
            HashSet<string> wanted = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < flags.Count; i++)
            {
                if (flags[i].Kind == MemKind.Text || flags[i].Error != null) continue;
                wanted.Add(flags[i].Bare);
            }

            Dictionary<string, long> resolved =
                new Dictionary<string, long>(StringComparer.Ordinal);
            if (wanted.Count > 0)
                resolved = Resolve(mem, cache, wanted, allowScan);

            for (int i = 0; i < flags.Count; i++)
            {
                MemFlag flag = flags[i];
                MemFlagResult result = new MemFlagResult();
                result.Flag = flag;

                if (flag.Kind == MemKind.Text)
                {
                    result.Status = "ignorado";
                    result.Detail = "string não suportada em memória";
                    results.Add(result);
                    continue;
                }

                if (flag.Error != null)
                {
                    result.Status = "inválido";
                    result.Detail = flag.Error;
                    results.Add(result);
                    continue;
                }

                long rva;
                if (!resolved.TryGetValue(flag.Bare, out rva))
                {
                    result.Status = "ausente";
                    result.Detail = "flag não existe neste build do cliente";
                    results.Add(result);
                    continue;
                }

                long address = mem.ModuleBase + rva;
                result.Address = address;
                try
                {
                    try
                    {
                        result.Previous = MemoryEngine.FromBytes(flag.Kind, mem.Read(address, 8));
                    }
                    catch (Exception)
                    {
                        // The write below is what matters; a failed probe only
                        // means this change cannot be reported.
                    }

                    byte[] data = MemoryEngine.ToBytes(flag.Kind, flag.Canonical);
                    mem.Write(address, data);
                    byte[] back = mem.Read(address, 8);
                    result.ReadBack = MemoryEngine.FromBytes(flag.Kind, back);

                    if (result.ReadBack == flag.Canonical)
                    {
                        result.Status = "aplicado";
                        result.Detail = "0x" + address.ToString("X", CultureInfo.InvariantCulture);
                        result.Changed = result.Previous != null &&
                                         result.Previous != flag.Canonical;
                    }
                    else
                    {
                        result.Status = "falhou";
                        result.Detail = "leitura " + result.ReadBack + " != " + flag.Canonical;
                    }
                }
                catch (Exception ex)
                {
                    result.Status = "falhou";
                    result.Detail = ex.Message;
                }
                results.Add(result);
            }

            return results;
        }

        private byte[] ReadRawSection(PeSection section)
        {
            if (section.RawSize == 0 || section.RawSize > 512 * 1024 * 1024)
                throw new InvalidDataException("tamanho de secao suspeito");

            byte[] buffer = new byte[(int)section.RawSize];
            using (FileStream stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                stream.Position = section.RawPointer;
                int total = 0;
                while (total < buffer.Length)
                {
                    int read = stream.Read(buffer, total, buffer.Length - total);
                    if (read <= 0) break;
                    total += read;
                }
                if (total != buffer.Length) Array.Resize(ref buffer, total);
            }
            return buffer;
        }
    }

    // One successfully applied memory flag, kept with both the full flag name
    // and the canonical value that was written into the client.
    internal sealed class MemoryAppliedFlag
    {
        public string Name;
        public string Value;
        public string Address;
        public string Previous;
        public bool Changed;
    }

    internal sealed class MemoryReport
    {
        public bool ClientRunning;
        public int Clients;
        public int Total;
        public int Applied;
        public int Missing;
        public int Failed;
        public int Skipped;
        public string Error;
        public readonly List<int> Pids = new List<int>();
        public readonly List<string> Messages = new List<string>();
        public readonly List<string> MissingNames = new List<string>();
        public readonly List<FlagChange> Changes = new List<FlagChange>();
        public readonly List<MemoryAppliedFlag> AppliedFlags = new List<MemoryAppliedFlag>();
    }

    internal sealed class MemoryScanReport
    {
        public bool Ok;
        public string Source = string.Empty;
        public string Version = string.Empty;
        public int Wanted;
        public int Found;
        public int Missing;
        public int Cached;
        public int Recorded;
        public int Added;
        public string Error;
        public readonly List<string> MissingNames = new List<string>();
    }

    internal static class MemoryEngine
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, DateTime> LastScan =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public static MemoryReport Apply(IList<FlagEntry> entries, bool forceScan)
        {
            MemoryReport report = new MemoryReport();
            List<MemFlag> flags = Prepare(entries);
            report.Total = flags.Count;
            if (flags.Count == 0)
            {
                report.Error = "nenhuma flag ativa";
                return report;
            }

            List<Process> processes = Running();
            if (processes.Count == 0)
            {
                report.ClientRunning = false;
                return report;
            }

            Dictionary<string, MemFlagResult> merged =
                new Dictionary<string, MemFlagResult>(StringComparer.Ordinal);
            Dictionary<string, RvaCache> caches =
                new Dictionary<string, RvaCache>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < processes.Count; i++)
            {
                Process process = processes[i];
                try
                {
                    string exe = process.MainModule.FileName;
                    string version = Path.GetFileName(Path.GetDirectoryName(exe));

                    RvaCache cache;
                    if (!caches.TryGetValue(version, out cache))
                    {
                        cache = RvaCache.Load(version);
                        caches[version] = cache;
                    }

                    bool allowScan = forceScan || MayScan(version);
                    MemoryApplyEngine engine = new MemoryApplyEngine(exe, version);
                    using (MemHandle mem = MemHandle.Open(process.Id))
                    {
                        List<MemFlagResult> results = engine.ApplyToProcess(mem, cache, flags, allowScan);
                        report.Clients++;
                        report.Pids.Add(process.Id);

                        if (allowScan) MarkScan(version, true);

                        for (int j = 0; j < results.Count; j++)
                        {
                            MemFlagResult result = results[j];
                            string key = result.Flag.Bare;
                            MemFlagResult previous;
                            if (!merged.TryGetValue(key, out previous) ||
                                (result.Applied && !previous.Applied) ||
                                (result.Applied && previous.Applied &&
                                 result.Changed && !previous.Changed))
                                merged[key] = result;
                        }
                    }
                }
                catch (Exception ex)
                {
                    report.Messages.Add("pid " + process.Id + ": " + ex.Message);
                }
                finally
                {
                    process.Dispose();
                }
            }

            foreach (KeyValuePair<string, RvaCache> pair in caches)
                pair.Value.Save();

            for (int i = 0; i < flags.Count; i++)
            {
                MemFlagResult result;
                if (!merged.TryGetValue(flags[i].Bare, out result))
                {
                    report.Missing++;
                    if (report.MissingNames.Count < 8) report.MissingNames.Add(flags[i].Bare);
                    continue;
                }

                if (result.Applied)
                {
                    report.Applied++;
                    MemoryAppliedFlag applied = new MemoryAppliedFlag();
                    applied.Name = result.Flag.Name;
                    applied.Value = result.Flag.Canonical;
                    applied.Address = result.Detail;
                    applied.Previous = result.Previous;
                    applied.Changed = result.Changed;
                    report.AppliedFlags.Add(applied);

                    if (result.Changed && result.Previous != null)
                        report.Changes.Add(new FlagChange
                        {
                            Name = result.Flag.Bare,
                            Before = result.Previous,
                            After = result.Flag.Canonical
                        });
                }
                else if (result.Status == "ausente")
                {
                    report.Missing++;
                    if (report.MissingNames.Count < 8) report.MissingNames.Add(flags[i].Bare);
                }
                else if (result.Status == "ignorado") report.Skipped++;
                else report.Failed++;
            }

            report.ClientRunning = report.Clients > 0;
            if (!report.ClientRunning)
                report.Error = report.Messages.Count > 0
                    ? report.Messages[0]
                    : "nenhum cliente acessível";

            return report;
        }

        // Diagnostic read for one flag. The CLI uses it to prove that a value
        // really landed in the client after an apply.
        public static bool TryRead(FlagEntry entry, out string value, out string error)
        {
            value = null;
            error = null;

            if (entry == null)
            {
                error = "flag não informada";
                return false;
            }

            List<MemFlag> flags = Prepare(new FlagEntry[] { entry });
            if (flags.Count == 0)
            {
                error = "flag inválida";
                return false;
            }

            MemFlag flag = flags[0];
            if (flag.Kind == MemKind.Text)
            {
                error = "string não suportada em memória";
                return false;
            }
            if (flag.Error != null)
            {
                error = flag.Error;
                return false;
            }

            List<Process> processes = Running();
            if (processes.Count == 0)
            {
                error = "Roblox fechado";
                return false;
            }

            try
            {
                Process process = processes[0];
                string exe = process.MainModule.FileName;
                string version = Path.GetFileName(Path.GetDirectoryName(exe));
                RvaCache cache = RvaCache.Load(version);
                MemoryApplyEngine engine = new MemoryApplyEngine(exe, version);

                using (MemHandle mem = MemHandle.Open(process.Id))
                {
                    Dictionary<string, long> resolved = engine.Resolve(
                        mem, cache, new string[] { flag.Bare }, true);
                    cache.Save();

                    long rva;
                    if (!resolved.TryGetValue(flag.Bare, out rva))
                    {
                        error = "flag não existe neste build do cliente";
                        return false;
                    }

                    byte[] data = mem.Read(mem.ModuleBase + rva, 8);
                    value = FromBytes(flag.Kind, data);
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                for (int i = 0; i < processes.Count; i++) processes[i].Dispose();
            }
        }

        public static MemoryScanReport Scan(IList<FlagEntry> entries)
        {            MemoryScanReport report = new MemoryScanReport();
            List<MemFlag> flags = Prepare(entries);

            HashSet<string> wanted = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < flags.Count; i++)
            {
                if (flags[i].Kind != MemKind.Text && flags[i].Error == null)
                    wanted.Add(flags[i].Bare);
            }

            report.Wanted = wanted.Count;

            List<Process> processes = Running();
            try
            {
                if (processes.Count > 0)
                {
                    Process process = processes[0];
                    string exe = process.MainModule.FileName;
                    string version = Path.GetFileName(Path.GetDirectoryName(exe));
                    report.Version = version;

                    RvaCache cache = RvaCache.Load(version);
                    report.Cached = CountCached(cache, wanted);

                    MemoryApplyEngine engine = new MemoryApplyEngine(exe, version);
                    Dictionary<string, long> resolved;
                    using (MemHandle mem = MemHandle.Open(process.Id))
                    {
                        report.Added = engine.ScanAll(mem, cache, wanted);
                        resolved = engine.Resolve(mem, cache, wanted, false);
                    }

                    report.Recorded = cache.Rvas.Count;
                    cache.Save();
                    MarkScan(version, true);
                    report.Source = "memória (pid " + process.Id + ")";
                    FinishScan(report, wanted, resolved);
                    report.Ok = true;
                    return report;
                }

                ClientInstall install = RobloxClient.Newest();
                if (install == null)
                {
                    report.Error = "Roblox não instalado";
                    return report;
                }

                string versionName = Path.GetFileName(install.Folder);
                report.Version = versionName;

                RvaCache diskCache = RvaCache.Load(versionName);
                report.Cached = CountCached(diskCache, wanted);

                MemoryApplyEngine diskEngine = new MemoryApplyEngine(install.Exe, versionName);
                report.Added = diskEngine.ScanAll(diskCache, wanted);
                Dictionary<string, long> diskResolved = diskEngine.ResolveImage(diskCache, wanted);

                report.Recorded = diskCache.Rvas.Count;
                diskCache.Save();
                MarkScan(versionName, true);
                report.Source = "arquivo (" + versionName + ")";
                FinishScan(report, wanted, diskResolved);
                report.Ok = true;
                return report;
            }
            catch (Exception ex)
            {
                report.Error = ex.Message;
                return report;
            }
            finally
            {
                for (int i = 0; i < processes.Count; i++) processes[i].Dispose();
            }
        }

        private static void FinishScan(MemoryScanReport report, HashSet<string> wanted,
            Dictionary<string, long> resolved)
        {
            report.Found = 0;
            foreach (string name in wanted)
            {
                if (resolved.ContainsKey(name)) report.Found++;
                else if (report.MissingNames.Count < 8) report.MissingNames.Add(name);
            }
            report.Missing = report.Wanted - report.Found;
        }

        private static int CountCached(RvaCache cache, HashSet<string> wanted)
        {
            int count = 0;
            foreach (string name in wanted)
                if (cache.Rvas.ContainsKey(name)) count++;
            return count;
        }

        // Called after the offset cache is cleared, so the next automatic pass
        // is allowed to scan immediately instead of waiting out the cooldown.
        public static void ForgetScans()
        {
            lock (Gate) LastScan.Clear();
        }

        private static bool MayScan(string version)
        {
            lock (Gate)
            {
                DateTime last;
                if (!LastScan.TryGetValue(version, out last)) return true;
                return (DateTime.UtcNow - last).TotalSeconds >= 60;
            }
        }

        private static void MarkScan(string version, bool force)
        {
            lock (Gate)
            {
                if (!force && !MayScan(version)) return;
                LastScan[version] = DateTime.UtcNow;
            }
        }

        private static List<Process> Running()
        {
            List<Process> list = new List<Process>();
            try
            {
                Process[] all = Process.GetProcessesByName("RobloxPlayerBeta");
                for (int i = 0; i < all.Length; i++)
                {
                    try
                    {
                        if (all[i].MainModule != null) list.Add(all[i]);
                        else all[i].Dispose();
                    }
                    catch
                    {
                        all[i].Dispose();
                    }
                }
            }
            catch (Exception)
            {
            }
            return list;
        }

        private static List<MemFlag> Prepare(IList<FlagEntry> entries)
        {
            List<MemFlag> flags = new List<MemFlag>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            if (entries == null) return flags;

            for (int i = 0; i < entries.Count; i++)
            {
                FlagEntry entry = entries[i];
                if (entry == null || !entry.Include) continue;

                string bare = StripPrefix(entry.Name);
                if (bare.Length == 0 || seen.Contains(bare)) continue;

                MemFlag flag = new MemFlag();
                flag.Name = entry.Name;
                flag.Bare = bare;
                flag.Entry = entry;
                flag.Kind = KindFor(entry.Name, entry.Type);

                if (flag.Kind == MemKind.Text)
                {
                    flag.Canonical = entry.Value;
                }
                else
                {
                    string raw = (entry.Value ?? string.Empty).Trim();
                    if (raw.Length == 0) raw = entry.EffectiveText;
                    string error;
                    if (!TryCanonical(flag.Kind, raw, out flag.Canonical, out error))
                        flag.Error = error;
                }

                seen.Add(bare);
                flags.Add(flag);
            }
            return flags;
        }

        internal static string StripPrefix(string name)
        {
            if (string.IsNullOrEmpty(name)) return name ?? string.Empty;

            string[] prefixes = { "DFDouble", "DFString", "DFFlag", "DFInt",
                                  "FDouble", "FString", "FFlag", "FInt" };
            for (int i = 0; i < prefixes.Length; i++)
            {
                string prefix = prefixes[i];
                if (name.Length > prefix.Length &&
                    name.StartsWith(prefix, StringComparison.Ordinal) &&
                    char.IsUpper(name[prefix.Length]))
                    return name.Substring(prefix.Length);
            }
            return name;
        }

        internal static MemKind KindFor(string name, FlagType type)
        {
            string prefix = string.Empty;
            string[] prefixes = { "DFDouble", "DFString", "DFFlag", "DFInt",
                                  "FDouble", "FString", "FFlag", "FInt" };
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (name != null && name.Length > prefixes[i].Length &&
                    name.StartsWith(prefixes[i], StringComparison.Ordinal) &&
                    char.IsUpper(name[prefixes[i].Length]))
                {
                    prefix = prefixes[i];
                    break;
                }
            }

            if (prefix == "DFDouble" || prefix == "FDouble") return MemKind.Double;
            if (prefix == "DFString" || prefix == "FString") return MemKind.Text;
            if (prefix == "DFFlag" || prefix == "FFlag") return MemKind.Bool;
            if (prefix == "DFInt" || prefix == "FInt") return MemKind.Int;

            if (type == FlagType.Number) return MemKind.Int;
            if (type == FlagType.Text) return MemKind.Text;
            return MemKind.Bool;
        }

        internal static bool TryCanonical(MemKind kind, string raw, out string canonical,
            out string error)
        {
            canonical = null;
            error = null;
            string text = (raw ?? string.Empty).Trim();

            if (kind == MemKind.Bool)
            {
                if (text.Length == 0) { canonical = "true"; return true; }

                string lower = text.ToLowerInvariant();
                if (lower == "true" || lower == "1" || lower == "yes" || lower == "on")
                {
                    canonical = "true";
                    return true;
                }
                if (lower == "false" || lower == "0" || lower == "no" || lower == "off")
                {
                    canonical = "false";
                    return true;
                }
                error = "valor booleano inválido: " + raw;
                return false;
            }

            if (kind == MemKind.Int)
            {
                int value;
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture,
                        out value))
                {
                    error = "valor int inválido: " + raw;
                    return false;
                }
                canonical = value.ToString(CultureInfo.InvariantCulture);
                return true;
            }

            if (kind == MemKind.Double)
            {
                double value;
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture,
                        out value))
                {
                    error = "valor double inválido: " + raw;
                    return false;
                }
                canonical = value.ToString("R", CultureInfo.InvariantCulture);
                return true;
            }

            canonical = raw ?? string.Empty;
            return true;
        }

        internal static byte[] ToBytes(MemKind kind, string canonical)
        {
            byte[] data = new byte[8];
            if (kind == MemKind.Bool)
            {
                data[0] = canonical == "true" ? (byte)1 : (byte)0;
                return data;
            }
            if (kind == MemKind.Int)
            {
                Array.Copy(BitConverter.GetBytes(int.Parse(canonical, CultureInfo.InvariantCulture)),
                    data, 4);
                return data;
            }
            if (kind == MemKind.Double)
            {
                Array.Copy(BitConverter.GetBytes(double.Parse(canonical, CultureInfo.InvariantCulture)),
                    data, 8);
                return data;
            }
            return null;
        }

        internal static string FromBytes(MemKind kind, byte[] data)
        {
            if (kind == MemKind.Bool) return data[0] == 0 ? "false" : "true";
            if (kind == MemKind.Int)
                return BitConverter.ToInt32(data, 0).ToString(CultureInfo.InvariantCulture);
            if (kind == MemKind.Double)
                return BitConverter.ToDouble(data, 0).ToString("R", CultureInfo.InvariantCulture);
            return null;
        }
    }
}
