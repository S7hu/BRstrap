// Entry point: the window, plus the CLI build.cmd drives.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BRStrap.Core;
using BRStrap.UI;

namespace BRStrap
{
    internal static class Program
    {
        private const string MutexName = "BRStrap.UI.SingleInstance";

        // Second launch sets this event to bring the window back from the tray.
        private const string ActivateEventName = "BRStrap.UI.Activate";

        // Selftest output belongs on the console, not in the user's log.
        private static bool LogToFile = true;

        // Real Win32 windows for the external-overlay detector selftest
        // (offscreen, never activated, destroyed right after the check).
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(int exStyle, string className, string title,
            int style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hwnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool MoveWindow(IntPtr hwnd, int x, int y, int width, int height, bool repaint);

        [STAThread]
        private static int Main(string[] args)
        {
            bool selftest = false;
            bool checkUpdate = false;
            bool checkRoblox = false;
            bool scan = false;
            bool applyMemory = false;
            string getNeedle = null;
            string applyPath = null;
            string listNeedle = null;
            string offsetsPath = null;
            string shotPath = null;
            string shotFlagsPath = null;
            string shotDialogKind = null;
            string shotDialogPath = null;
            string shotPagePath = null;
            string shotUpdatePath = null;
            string shotExpand = null;
            int shotPageIndex = -1;
            bool shotBottom = false;
            int shotHeight = 0;
            int shotWait = 0;
            long? fps = null;
            string cliError = null;

            for (int i = 0; i < args.Length && cliError == null; i++)
            {
                string arg = args[i] ?? string.Empty;
                switch (arg.ToLowerInvariant())
                {
                    case "--selftest": selftest = true; break;
                    case "--checkupdate": checkUpdate = true; break;
                    case "--check-roblox": checkRoblox = true; break;
                    case "--scan": scan = true; break;
                    case "--apply-memory": applyMemory = true; break;
                    case "--get":
                        if (i + 1 >= args.Length) cliError = "--get: faltou o nome da flag";
                        else getNeedle = args[++i];
                        break;
                    case "--apply":
                        if (i + 1 >= args.Length) cliError = "--apply: faltou o caminho do arquivo";
                        else applyPath = args[++i];
                        break;
                    case "--list":
                        if (i + 1 >= args.Length) cliError = "--list: faltou o termo de busca";
                        else listNeedle = args[++i];
                        break;
                    case "--offsets":
                        if (i + 1 >= args.Length) cliError = "--offsets: faltou o caminho do catálogo";
                        else offsetsPath = args[++i];
                        break;
                    case "--shot":
                        if (i + 1 >= args.Length) cliError = "--shot: faltou o arquivo .png";
                        else shotPath = args[++i];
                        break;
                    case "--shotflags":
                        if (i + 1 >= args.Length) cliError = "--shotflags: faltou o arquivo .png";
                        else shotFlagsPath = args[++i];
                        break;
                    case "--shotdialog":
                        if (i + 2 >= args.Length)
                            cliError = "--shotdialog: use --shotdialog <add|import|preset|color|memory> <arquivo.png>";
                        else
                        {
                            shotDialogKind = args[++i];
                            shotDialogPath = args[++i];
                        }
                        break;
                    case "--shotupdate":
                        if (i + 1 >= args.Length) cliError = "--shotupdate: faltou o arquivo .png";
                        else shotUpdatePath = args[++i];
                        break;
                    case "--shotpage":
                        if (i + 2 < args.Length)
                        {
                            int pageIndex;
                            string pageText = args[++i];
                            if (!int.TryParse(pageText, NumberStyles.Integer,
                                    CultureInfo.InvariantCulture, out pageIndex) ||
                                pageIndex < 0 || pageIndex > 8)
                            {
                                Report("--shotpage: índice inválido: " + pageText);
                                return 2;
                            }
                            shotPageIndex = pageIndex;
                            shotPagePath = args[++i];
                        }
                        else
                        {
                            Report("--shotpage: faltou o índice ou o caminho");
                            return 2;
                        }
                        break;
                    case "--shotbottom": shotBottom = true; break;
                    case "--shotexpand":
                        if (i + 1 >= args.Length) cliError = "--shotexpand: faltou o nome do preset";
                        else shotExpand = args[++i];
                        break;
                    case "--shotheight":
                        {
                            int height;
                            if (i + 1 >= args.Length ||
                                !int.TryParse(args[i + 1], NumberStyles.Integer,
                                    CultureInfo.InvariantCulture, out height) || height <= 0)
                            {
                                cliError = "--shotheight: informe uma altura válida (ex.: 1200)";
                                break;
                            }
                            shotHeight = height;
                            i++;
                        }
                        break;
                    case "--shotwait":
                        {
                            int wait;
                            if (i + 1 >= args.Length ||
                                !int.TryParse(args[i + 1], NumberStyles.Integer,
                                    CultureInfo.InvariantCulture, out wait) || wait <= 0)
                            {
                                cliError = "--shotwait: informe os milissegundos (ex.: 4000)";
                                break;
                            }
                            shotWait = wait;
                            i++;
                        }
                        break;
                    case "--fps":
                        {
                            long parsed;
                            if (i + 1 >= args.Length ||
                                !long.TryParse(args[i + 1], NumberStyles.Integer,
                                    CultureInfo.InvariantCulture, out parsed))
                            {
                                cliError = "--fps: informe um número inteiro (ex.: 240)";
                                break;
                            }
                            fps = parsed;
                            i++;
                        }
                        break;
                    default:
                        cliError = "opção desconhecida: " + arg;
                        break;
                }
            }

            if (cliError != null)
            {
                Report(cliError);
                return 2;
            }

            if (selftest) return RunSelftest(offsetsPath);
            if (checkUpdate) return RunUpdateCheck();
            if (checkRoblox) return RunRobloxUpdateCheck();
            if (scan) return RunScan(offsetsPath);
            if (applyMemory) return RunApplyMemory(offsetsPath);
            if (getNeedle != null) return RunGet(getNeedle, offsetsPath);
            if (applyPath != null) return RunApply(applyPath);
            if (listNeedle != null) return RunList(Load(offsetsPath), listNeedle);
            if (fps.HasValue) return RunFps(fps.Value);
            if (shotPath != null) return RunShot(Load(offsetsPath), shotPath, 0);
            if (shotFlagsPath != null) return RunShot(Load(offsetsPath), shotFlagsPath, 1);
            if (shotPageIndex >= 0 && shotPagePath != null)
                return RunShot(Load(offsetsPath), shotPagePath, shotPageIndex, shotBottom,
                    shotHeight, shotWait, shotExpand);
            if (shotDialogKind != null) return RunDialogShot(Load(offsetsPath), shotDialogKind, shotDialogPath);
            if (shotUpdatePath != null) return RunUpdateShot(Load(offsetsPath), shotUpdatePath);

            return RunUi(offsetsPath);
        }

        // With BRSTRAP_DATA_DIR (portable or tests) the instance name follows
        // the data folder, so it does not collide with the installed app.
        private static string InstanceName(string baseName)
        {
            string dir = Path.GetFullPath(ClientSettings.AppDir).TrimEnd('\\');
            string normal = Path.GetFullPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BRStrap")).TrimEnd('\\');
            if (string.Equals(dir, normal, StringComparison.OrdinalIgnoreCase)) return baseName;

            uint hash = 2166136261;
            string key = dir.ToLowerInvariant();
            for (int i = 0; i < key.Length; i++)
            {
                hash ^= key[i];
                hash *= 16777619;
            }
            return baseName + "." + hash.ToString("x8", CultureInfo.InvariantCulture);
        }

        private static int RunUi(string offsetsPath)
        {
            string mutexName = InstanceName(MutexName);
            string activateName = InstanceName(ActivateEventName);
            bool created;
            using (Mutex mutex = new Mutex(true, mutexName, out created))
            {
                if (!created)
                {
                    try
                    {
                        using (EventWaitHandle wake = EventWaitHandle.OpenExisting(activateName))
                            wake.Set();
                    }
                    catch (Exception) { }
                    Report("já está aberto");
                    return 0;
                }

                Catalog catalog = Load(offsetsPath);
                RefreshBuildOffsets(catalog);
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;

                MainWindow window = new MainWindow(catalog);
                app.MainWindow = window;

                EventWaitHandle activate = new EventWaitHandle(false, EventResetMode.AutoReset,
                    activateName);
                ManualResetEvent shutdown = new ManualResetEvent(false);
                Thread activationThread = new Thread(delegate()
                {
                    WaitHandle[] handles = new WaitHandle[] { activate, shutdown };
                    while (true)
                    {
                        int signalled;
                        try { signalled = WaitHandle.WaitAny(handles); }
                        catch (Exception) { return; }
                        if (signalled == 1) return;
                        try
                        {
                            app.Dispatcher.BeginInvoke(new Action(delegate { window.ShowFromTray(); }));
                        }
                        catch (Exception) { }
                    }
                });
                activationThread.IsBackground = true;
                activationThread.Name = "BRStrap activate";
                activationThread.Start();

                // The normal close already cleans up. These cover Windows
                // shutdown/logoff and a fatal error, so the flags do not stay
                // behind when the app does not get to run Closed normally.
                app.SessionEnding += delegate
                {
                    try { window.RunExitCleanup(); }
                    catch (Exception) { }
                };

                app.DispatcherUnhandledException += delegate(
                    object sender, DispatcherUnhandledExceptionEventArgs e)
                {
                    string crashPath = WriteCrashLog(e.Exception);
                    try { window.RunExitCleanup(); }
                    catch (Exception) { }

                    try
                    {
                        MessageBox.Show(
                            Locale.L("O BRstrap encontrou um erro e vai fechar.",
                                "BRstrap hit an error and will close.",
                                "BRstrap encontró un error y se cerrará.") +
                            "\n\n" + e.Exception.Message +
                            (crashPath != null
                                ? Locale.L("\n\nDetalhes salvos em:\n", "\n\nDetails saved to:\n",
                                    "\n\nDetalles guardados en:\n") + crashPath
                                : string.Empty) +
                            Locale.L("\n\nAs flags do BRstrap foram removidas.",
                                "\n\nBRstrap flags were removed.",
                                "\n\nLas flags de BRstrap fueron removidas."),
                            "BRstrap", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    catch (Exception) { }

                    e.Handled = true;
                    app.Shutdown(1);
                };

                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    // Background-thread crash: best effort before the process dies.
                    WriteCrashLog(e.ExceptionObject);
                    try { window.RunExitCleanup(); }
                    catch (Exception) { }
                };

                try
                {
                    return app.Run(window);
                }
                finally
                {
                    shutdown.Set();
                    try { activate.Dispose(); } catch (Exception) { }
                    try { shutdown.Dispose(); } catch (Exception) { }
                }
            }
        }

        // Fatal errors go to logs\crash-*.log next to the normal logs, so the
        // stack trace can be sent with a bug report. Keeps the last 10 files.
        private static string WriteCrashLog(object error)
        {
            try
            {
                Directory.CreateDirectory(AppState.LogsDir);
                DateTime now = DateTime.Now;
                string path = Path.Combine(AppState.LogsDir,
                    "crash-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log");

                StringBuilder text = new StringBuilder();
                text.AppendLine("BRstrap " + AppIcon.Version + " - crash em " +
                    now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                text.AppendLine("OS: " + Environment.OSVersion.VersionString +
                    " | .NET " + Environment.Version +
                    " | 64-bit: " + Environment.Is64BitProcess);
                text.AppendLine();
                Exception ex = error as Exception;
                text.AppendLine(ex != null
                    ? ex.ToString()
                    : Convert.ToString(error, CultureInfo.InvariantCulture));

                string[] existing = Directory.GetFiles(AppState.LogsDir, "crash-*.log");
                if (existing.Length >= 10)
                {
                    Array.Sort(existing, StringComparer.Ordinal);
                    for (int i = 0; i <= existing.Length - 10; i++)
                    {
                        try { File.Delete(existing[i]); }
                        catch (Exception) { }
                    }
                }

                File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
                return path;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Catalog Load(string offsetsPath)
        {
            try
            {
                return Catalog.Load(offsetsPath);
            }
            catch (Exception ex)
            {
                Report("catálogo: " + ex.Message);
                return Catalog.Empty();
            }
        }

        // The embedded offsets.json is a snapshot of one build. On startup the
        // installed client is read once per build (the cache is versioned) and
        // every flag name it exposes joins the catalog for this session, so the
        // list keeps growing with Roblox instead of ageing with the snapshot.
        private static void RefreshBuildOffsets(Catalog catalog)
        {
            try
            {
                ClientInstall install = RobloxClient.Newest();

                // Keep a full scan already on disk when it belongs to an
                // installed build. Rescanning only the preferred version here
                // dropped the cache just produced for a newer client that
                // Roblox auto-updated to and was actually running.
                RvaCache cache = RvaCache.LoadAny();
                bool reuse = cache != null && cache.Full && cache.Rvas.Count > 0 &&
                             cache.Version.Length > 0 && RobloxClient.IsInstalled(cache.Version);

                if (!reuse)
                {
                    if (install == null) return;

                    string version = System.IO.Path.GetFileName(install.Folder);
                    cache = RvaCache.Load(version);
                    if (!cache.Full)
                    {
                        MemoryApplyEngine engine = new MemoryApplyEngine(install.Exe, version);
                        engine.ScanAll(cache, null);
                        cache.Save();
                    }
                }

                catalog.MergeBuildScan(cache.Rvas, cache.Version);
            }
            catch (Exception ex)
            {
                Report("catálogo do build: " + ex.Message);
            }
        }

        private static int RunFps(long fps)
        {
            if (fps < 15 || fps > int.MaxValue)
            {
                Report("fps fora da faixa (15 ou mais)");
                return 1;
            }

            Settings settings = Settings.Load();
            Catalog catalog = Load(null);
            AppState state = new AppState(catalog, settings);
            state.LoadSaved();

            ApplyResult result = state.SetFrameCap((int)fps);
            if (result == null)
            {
                Report("fps " + fps + ": nada para gravar");
                return 1;
            }

            for (int i = 0; i < result.Errors.Count; i++) Report("erro " + result.Errors[i]);
            for (int i = 0; i < result.Changes.Count; i++)
                Report("valor alterado: " + result.Changes[i].Text);
            Report("fps " + fps + " -> " + result.Files + " arquivo(s)");
            Report("memoria: " + state.MemoryApplied + "/" + state.MemoryTotal +
                   " em " + (state.MemoryRunning ? "cliente aberto" : "cliente fechado"));
            return result.Ok ? 0 : 1;
        }

        private static int RunApply(string path)
        {
            if (Settings.Load().PresetOnly)
            {
                Report("modo presets ativo: aplicar flags por arquivo está bloqueado; " +
                    "carregue um preset no app");
                return 1;
            }

            if (!File.Exists(path))
            {
                Report("arquivo não encontrado: " + path);
                return 1;
            }

            string text = File.ReadAllText(path);
            List<string> errors;
            List<FlagSeed> flags = Library.ParseFlags(text, out errors);
            for (int i = 0; i < errors.Count; i++) Report("aviso " + errors[i]);

            if (flags.Count == 0)
            {
                Report("nenhuma flag reconhecida");
                return 1;
            }

            JObj payload = new JObj();
            for (int i = 0; i < flags.Count; i++)
            {
                if (!flags[i].Enabled) continue;

                FlagInfo info = new FlagInfo
                {
                    Name = flags[i].Name,
                    Offset = 0,
                    Type = flags[i].Type
                };
                payload[flags[i].Name] = info.Value(flags[i].Value, flags[i].Type);
            }

            ApplyResult result = ClientSettings.ApplyOnce(payload);
            for (int i = 0; i < result.Written.Count; i++) Report("gravado " + result.Written[i]);
            for (int i = 0; i < result.Errors.Count; i++) Report("erro " + result.Errors[i]);
            for (int i = 0; i < result.Changes.Count; i++)
                Report("valor alterado: " + result.Changes[i].Text);
            Report("aplicado " + payload.Count + " flags em " + result.Files + " arquivo(s)");
            return result.Ok ? 0 : 1;
        }

        // Exit 0 when current, 1 when a newer release exists, 2 on failure.
        private static int RunUpdateCheck()
        {
            AppRelease release;
            try
            {
                release = AppUpdater.FetchLatest();
            }
            catch (Exception ex)
            {
                Report("atualização: " + ex.Message);
                return 2;
            }

            Report("instalada: " + AppIcon.Version);
            Report("mais recente: " + (release.Tag.Length > 0 ? release.Tag : release.Version));
            if (release.AssetName.Length > 0) Report("instalador: " + release.AssetName);

            if (AppUpdater.CompareVersions(release.Version, AppIcon.Version) > 0)
            {
                Report("atualização disponível");
                return 1;
            }

            Report("já está na versão mais recente");
            return 0;
        }

        // Exit 0 when the active Roblox build is current, 1 when outdated,
        // 2 when the catalog or the local install cannot be resolved.
        private static int RunRobloxUpdateCheck()
        {
            VersionCatalogResult result = VersionCatalog.Refresh(4);
            ClientInstall installed = RobloxClient.Newest();
            Report("instalada: " + (installed == null
                ? "(nenhuma)"
                : installed.Name + " · " + installed.Folder));

            if (result == null || result.Versions.Count == 0 || !string.IsNullOrEmpty(result.Error))
            {
                Report("atualização do Roblox: " +
                    (result == null || string.IsNullOrEmpty(result.Error)
                        ? "sem resposta" : result.Error));
                return 2;
            }

            RobloxVersion latest = result.Versions[0];
            Report("mais recente: " + latest.Guid +
                (string.IsNullOrEmpty(latest.Version) ? string.Empty : " (" + latest.Version + ")"));
            Report("fonte: " + result.Source);

            if (installed == null)
            {
                Report("Roblox não instalado");
                return 2;
            }

            if (RobloxClient.SameVersion(installed.Name, latest.Guid))
            {
                Report("Roblox atualizado");
                return 0;
            }

            Report("atualização disponível");
            return 1;
        }

        private static int RunList(Catalog catalog, string needle)
        {
            int shown = 0;
            for (int i = 0; i < catalog.Flags.Count; i++)
            {
                FlagInfo info = catalog.Flags[i];
                if (needle.Length > 0 &&
                    info.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                Console.WriteLine(info.Name + "\t" + info.OffsetHex + "\t" + info.TypeLabel);
                shown++;
                if (shown >= 200) break;
            }
            Console.WriteLine(shown + " de " + catalog.Flags.Count);
            return 0;
        }

        private static int RunGet(string needle, string offsetsPath)
        {
            Catalog catalog = Load(offsetsPath);
            AppState state = new AppState(catalog, Settings.Load());
            state.LoadSaved();

            string bareNeedle = MemoryEngine.StripPrefix(needle);
            FlagEntry entry = null;
            for (int i = 0; i < state.Loaded.Count; i++)
            {
                if (string.Equals(state.Loaded[i].Name, needle, StringComparison.Ordinal) ||
                    string.Equals(MemoryEngine.StripPrefix(state.Loaded[i].Name), bareNeedle,
                        StringComparison.Ordinal))
                {
                    entry = state.Loaded[i];
                    break;
                }
            }

            if (entry == null)
            {
                Report("flag nao esta no conjunto: " + needle);
                return 1;
            }

            if (!entry.Include)
                entry = new FlagEntry(entry.Info, entry.Value, entry.Type, entry.Origin);

            string value;
            string error;
            if (!MemoryEngine.TryRead(entry, out value, out error))
            {
                Report("get " + entry.Name + ": " + error);
                return 1;
            }

            Report(entry.Name + " = " + value);
            return 0;
        }

        private static int RunScan(string offsetsPath)
        {
            Catalog catalog = Load(offsetsPath);
            AppState state = new AppState(catalog, Settings.Load());
            int loaded = state.LoadSaved();
            Report("flags salvas: " + loaded);

            MemoryScanReport report = MemoryEngine.Scan(state.Loaded);
            if (!report.Ok)
            {
                Report("scan: " + report.Error);
                return 1;
            }

            Report("fonte: " + report.Source);
            Report("build: " + report.Version);
            Report("nomes no cache: " + report.Recorded + " (+" + report.Added + " agora)");
            if (report.Wanted > 0)
                Report("resolvidas: " + report.Found + "/" + report.Wanted +
                       " (cache " + report.Cached + ")");

            for (int i = 0; i < report.MissingNames.Count; i++)
                Report("ausente: " + report.MissingNames[i]);
            if (report.Missing > report.MissingNames.Count)
                Report("ausentes: +" + (report.Missing - report.MissingNames.Count));

            return report.Ok ? 0 : 1;
        }

        private static int RunApplyMemory(string offsetsPath)
        {
            Catalog catalog = Load(offsetsPath);
            AppState state = new AppState(catalog, Settings.Load());
            int loaded = state.LoadSaved();
            Report("flags salvas: " + loaded);

            MemoryReport report = MemoryEngine.Apply(state.MemoryApplyEntries(), true);
            Report("clientes: " + report.Clients);
            Report("aplicadas: " + report.Applied + "/" + report.Total);
            for (int i = 0; i < report.Changes.Count; i++)
                Report("valor alterado: " + report.Changes[i].Text);
            Report("ausentes: " + report.Missing + ", falharam: " + report.Failed +
                   ", ignoradas: " + report.Skipped);

            for (int i = 0; i < report.Messages.Count; i++)
                Report("aviso: " + report.Messages[i]);
            for (int i = 0; i < report.MissingNames.Count; i++)
                Report("ausente: " + report.MissingNames[i]);

            return report.Applied > 0 ? 0 : 1;
        }

        private static int RunShot(Catalog catalog, string path, int page, bool bottom = false,
            int forcedHeight = 0, int waitMs = 0, string expandBuiltIn = null)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            MainWindow window = new MainWindow(catalog, true);
            window.ShowPage(page);
            if (page == 2 && !string.IsNullOrEmpty(expandBuiltIn))
                window.ExpandPresetsBuiltIn(expandBuiltIn);
            // Tall shots fit cards that would otherwise need scrolling. Test
            // tooling only; normal launches keep the saved window size.
            if (forcedHeight >= 400) window.Height = forcedHeight;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -20000;
            window.Top = 0;
            window.ShowInTaskbar = false;
            window.Show();
            window.UpdateLayout();
            window.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);

            // Give the 500 ms watcher one or two ticks so the shot shows the
            // memory counters instead of the pre-apply placeholder. --shotwait
            // extends this for shots that wait on a network check.
            Pump(window.Dispatcher, TimeSpan.FromMilliseconds(waitMs > 0 ? waitMs : 1200));

            if (bottom)
            {
                ScrollViewer scroller = FindScroller(window);
                if (scroller != null)
                {
                    scroller.ScrollToEnd();
                    window.UpdateLayout();
                    Pump(window.Dispatcher, TimeSpan.FromMilliseconds(250));
                }
            }

            int width = (int)Math.Ceiling(window.ActualWidth);
            int height = (int)Math.Ceiling(window.ActualHeight);
            if (width <= 0 || height <= 0)
            {
                width = (int)window.Width;
                height = (int)window.Height;
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(Math.Max(width, 1), Math.Max(height, 1),
                96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(path))
                encoder.Save(stream);

            window.Close();
            app.Shutdown();

            Report("shot " + path + " " + width + "x" + height);
            return 0;
        }

        // The first ScrollViewer in the tree is usually a closed ComboBox popup;
        // the page scroller is the tallest one that can actually scroll.
        private static ScrollViewer FindScroller(DependencyObject root)
        {
            ScrollViewer best = null;
            FindScroller(root, ref best);
            return best;
        }

        private static void FindScroller(DependencyObject node, ref ScrollViewer best)
        {
            ScrollViewer scroller = node as ScrollViewer;
            if (scroller != null && scroller.ScrollableHeight > 0 &&
                (best == null || scroller.ActualHeight > best.ActualHeight))
                best = scroller;

            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
                FindScroller(VisualTreeHelper.GetChild(node, i), ref best);
        }

        // Pumps the dispatcher for a short while without blocking the WPF timers.
        private static void Pump(Dispatcher dispatcher, TimeSpan duration)
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
            timer.Interval = duration;
            timer.Tick += delegate
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static int RunUpdateShot(Catalog catalog, string path)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            MainWindow window = new MainWindow(catalog, true);
            window.ShowPage(0);
            window.ShowUpdateNoticePreview("3.1.0");
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -20000;
            window.Top = 0;
            window.ShowInTaskbar = false;
            window.Show();
            window.UpdateLayout();
            window.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
            Pump(window.Dispatcher, TimeSpan.FromMilliseconds(350));

            int width = (int)Math.Ceiling(window.ActualWidth);
            int height = (int)Math.Ceiling(window.ActualHeight);
            if (width <= 0 || height <= 0)
            {
                width = (int)window.Width;
                height = (int)window.Height;
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(Math.Max(width, 1), Math.Max(height, 1),
                96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                encoder.Save(stream);

            window.Close();
            app.Shutdown();
            return 0;
        }

        private static int RunDialogShot(Catalog catalog, string kind, string path)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Palette.InstallScrollbars();
            // Honour the saved theme so dialog shots show the same surface,
            // accent and button colours as the main window.
            Settings shotSettings = Settings.Load();
            Palette.ApplyAccent(shotSettings.AccentColor);
            Palette.ApplySecondary(shotSettings.SecondaryColor);
            Palette.ApplySurface(shotSettings.SurfaceColor);

            Window dialog;
            string key = (kind ?? string.Empty).ToLowerInvariant();

            if (key == "add") dialog = new AddFlagDialog(catalog);
            else if (key == "import")
                dialog = new ImportWindow(new AppState(catalog, new Settings()), string.Empty, null);
            else if (key == "preset")
                dialog = new TextPromptDialog(
                    Locale.L("Salvar preset", "Save preset", "Guardar preset"),
                    Locale.L("nome do preset", "preset name", "nombre del preset"),
                    string.Empty);
            else if (key == "color")
                dialog = new ColorPickerDialog((Color)ColorConverter.ConvertFromString("#E07A3F"));
            else if (key == "memory") dialog = new MemoryFlagsDialog();
            else if (key == "language") dialog = LanguageDialog.CreateForPreview(Locale.Portuguese);
            else
            {
                Report("dialogo desconhecido: " + kind);
                return 2;
            }

            dialog.WindowStartupLocation = WindowStartupLocation.Manual;
            dialog.Left = -20000;
            dialog.Top = 0;
            dialog.ShowInTaskbar = false;
            dialog.Show();
            dialog.UpdateLayout();
            dialog.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);

            int width = (int)Math.Ceiling(dialog.ActualWidth);
            int height = (int)Math.Ceiling(dialog.ActualHeight);
            if (width <= 0 || height <= 0)
            {
                width = (int)dialog.Width;
                height = (int)dialog.Height;
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(Math.Max(width, 1), Math.Max(height, 1),
                96, 96, PixelFormats.Pbgra32);
            bitmap.Render(dialog);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(path))
                encoder.Save(stream);

            dialog.Close();
            app.Shutdown();

            Report("shot " + path + " " + width + "x" + height);
            return 0;
        }

        // Every check runs against throwaway app data: the selftest must never
        // read or write the user's real %LOCALAPPDATA%\BRStrap (settings,
        // global-settings backup, version cache, presets, logs). Checks that
        // need the Roblox installation only read it.
        private static int RunSelftest(string offsetsPath)
        {
            string oldData = Environment.GetEnvironmentVariable("BRSTRAP_DATA_DIR");
            string tempData = Path.Combine(Path.GetTempPath(),
                "brstrap-selftest-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempData);
                Environment.SetEnvironmentVariable("BRSTRAP_DATA_DIR", tempData);
                return RunSelftestCore(offsetsPath);
            }
            finally
            {
                Environment.SetEnvironmentVariable("BRSTRAP_DATA_DIR", oldData);
                try { Directory.Delete(tempData, true); }
                catch (Exception) { }
            }
        }

        private static int RunSelftestCore(string offsetsPath)
        {
            LogToFile = false;

            int checks = 0;
            int failures = 0;

            Action<bool, string> check = delegate (bool ok, string label)
            {
                checks++;
                if (!ok) failures++;
                Report((ok ? "PASS  " : "FAIL  ") + label);
            };

            Catalog catalog = Load(offsetsPath);
            check(catalog.Flags.Count > 15000, "catalogo com " + catalog.Flags.Count + " flags");
            check(catalog.Source.Length > 0, "fonte " + catalog.Source);

            bool sorted = true;
            long smallest = long.MaxValue;
            int toggles = 0, numbers = 0, texts = 0;

            for (int i = 0; i < catalog.Flags.Count; i++)
            {
                FlagInfo info = catalog.Flags[i];
                if (i > 0 && string.CompareOrdinal(catalog.Flags[i - 1].Name, info.Name) > 0)
                    sorted = false;
                if (info.Offset < smallest) smallest = info.Offset;

                if (info.Type == FlagType.Number) numbers++;
                else if (info.Type == FlagType.Text) texts++;
                else toggles++;
            }

            check(sorted, "ordenado por nome");
            check(smallest > 0, "todo offset é positivo");
            check(toggles + numbers + texts == catalog.Flags.Count,
                "tipos: " + toggles + " bool, " + numbers + " int, " + texts + " string");

            FlagInfo fps = catalog.Find("TaskSchedulerTargetFps");
            check(fps != null, "TaskSchedulerTargetFps no catálogo");
            check(fps != null && fps.Offset > 0, "offset " + (fps == null ? "?" : fps.OffsetHex));

            FlagInfo probe = fps ?? new FlagInfo { Name = "probe", Offset = 1, Type = FlagType.Number };
            check(probe.Value("240") is long && (long)probe.Value("240") == 240, "valor 240 -> int");
            check(probe.Value("texto") is string, "valor texto -> string");
            check(probe.Value("") is long, "valor vazio -> default do tipo");

            Catalog mergedCatalog = Catalog.Empty();
            Dictionary<string, long> scannedRvas = new Dictionary<string, long>(StringComparer.Ordinal);
            scannedRvas["TaskSchedulerTargetFps"] = 0x81715B0;
            scannedRvas["BRStrapScanProbe"] = 0x1234;
            int mergedFirst = mergedCatalog.MergeBuildScan(scannedRvas, "test-build");
            int mergedAgain = mergedCatalog.MergeBuildScan(scannedRvas, "test-build");
            check(mergedFirst == 2 && mergedAgain == 0 && mergedCatalog.Flags.Count == 2,
                "offsets: merge do build não duplica");
            FlagInfo mergedProbe = mergedCatalog.Find("BRStrapScanProbe");
            check(mergedProbe != null && mergedProbe.Offset == 0x1234 &&
                  mergedCatalog.BuildScanCount == 2,
                "offsets: merge do build guarda RVA e contagem");
            scannedRvas["TaskSchedulerTargetFps"] = 0x2222;
            mergedCatalog.MergeBuildScan(scannedRvas, "test-build");
            check(mergedCatalog.Find("TaskSchedulerTargetFps").Offset == 0x2222 &&
                  mergedCatalog.BuildScanUpdated >= 1,
                "offsets: merge atualiza RVA existente");

            AppState mergeState = new AppState(Catalog.Empty(), new Settings(), false);
            RvaCache oldCache = new RvaCache();
            oldCache.Version = "version-oldbuild";
            oldCache.Rvas["BRStrapStaleProbe"] = 0x777;
            int staleAdded = mergeState.MergeBuildOffsets(oldCache, "version-newbuild");
            check(staleAdded == 0 && mergeState.Catalog.Flags.Count == 0 &&
                  mergeState.Catalog.BuildScanVersion.Length == 0,
                "offsets: merge ignora cache de outro build");
            RvaCache activeCache = new RvaCache();
            activeCache.Version = "version-newbuild";
            activeCache.Rvas["BRStrapActiveProbe"] = 0x888;
            int activeAdded = mergeState.MergeBuildOffsets(activeCache, "newbuild");
            check(activeAdded == 1 && mergeState.Catalog.Find("BRStrapActiveProbe") != null &&
                  mergeState.Catalog.BuildScanVersion == "version-newbuild",
                "offsets: merge aceita cache do build ativo");

            RvaCache parsedEmpty = RvaCache.Parse(
                "{\"version\":\"version-test\",\"full\":true,\"flags\":{}}");
            check(parsedEmpty.Version == "version-test" && !parsedEmpty.Full &&
                  parsedEmpty.Rvas.Count == 0,
                "offsets: cache vazio não fica marcado como completo");
            RvaCache parsedFull = RvaCache.Parse(
                "{\"schema\":2,\"version\":\"version-test\",\"full\":true,\"flags\":{\"DebugProbe\":\"1A2B\"}}");
            check(parsedFull.Full && parsedFull.Rvas.Count == 1 &&
                  parsedFull.Rvas["DebugProbe"] == 0x1A2B,
                "offsets: cache completo lê RVA em hexadecimal");
            RvaCache parsedLegacy = RvaCache.Parse(
                "{\"version\":\"version-test\",\"full\":true,\"flags\":{\"OnScreenKeyboar\":\"1A2B\"}}");
            check(parsedLegacy.Version == "version-test" && !parsedLegacy.Full &&
                  parsedLegacy.Rvas.Count == 0,
                "offsets: cache de scanner antigo é refeito");
            RvaCache copyA = RvaCache.LoadAny();
            RvaCache copyB = RvaCache.LoadAny();
            copyA.Rvas["BRStrapCloneProbe"] = 0x99;
            copyA.Full = !copyA.Full;
            check(!copyB.Rvas.ContainsKey("BRStrapCloneProbe") &&
                  copyB.Full != copyA.Full,
                "offsets: carga do cache devolve cópia independente");
            RvaCache blankScan = new RvaCache();
            MemoryApplyEngine.ResolveSections(new Dictionary<string, long>(StringComparer.Ordinal),
                null, new byte[64], new byte[64], 0L, 0u, 0u, blankScan, true);
            check(!blankScan.Full && blankScan.Rvas.Count == 0,
                "offsets: varredura sem nomes não marca cache completo");
            check(MemoryApplyEngine.PlausibleFlagName("DebugFRMQualityLevelOverride") &&
                  MemoryApplyEngine.PlausibleFlagName("CLI241639A") &&
                  MemoryApplyEngine.PlausibleFlagName("CLI20390_2") &&
                  MemoryApplyEngine.PlausibleFlagName("HTTP2CLI246021") &&
                  MemoryApplyEngine.PlausibleFlagName("RBXASSERT_CLI155121") &&
                  MemoryApplyEngine.PlausibleFlagName("UISYS_1436") &&
                  MemoryApplyEngine.PlausibleFlagName("mi_option_reserve_huge_os_pages") &&
                  MemoryApplyEngine.PlausibleFlagName("OPENXR") &&
                  Catalog.IsKnownName("OPENXR") &&
                  !Catalog.IsKnownName("BRStrapNotRegisteredProbe") &&
                  !MemoryApplyEngine.PlausibleFlagName("NOTAFLAG") &&
                  !MemoryApplyEngine.PlausibleFlagName("com espaço"),
                "offsets: filtro de nome aceita flags do jogo e do catálogo, rejeita lixo");

            // Abreviações geradas por comprimento errado (PhysicsImp dentro de
            // PhysicsImproved...; prefixo sem NUL) não podem entrar no cache,
            // nem o allow-list do catálogo pode aceitar nome sem registro.
            string rdataText = "OnScreenKeyboardWindowDelegate\0DebugTextureManagerSkipMips\0OPENXR\0CLI241639A\0";
            byte[] fakeRdata = Encoding.ASCII.GetBytes(rdataText);
            byte[] fakeData = new byte[4 * 24];
            for (int i = 0; i < 4; i++)
            {
                string pick = i == 0 ? "OnScreenKeyboardWindowDelegate" : i == 1 ? "DebugTextureManagerSkipMips" :
                              i == 2 ? "OPENXR" : "CLI241639A";
                int len = i == 0 ? 15 : pick.Length; // PhysicsImp-style: len corta antes do NUL
                int off = rdataText.IndexOf(pick, StringComparison.Ordinal);
                BitConverter.GetBytes(0x1000000L + 0x2000 + off).CopyTo(fakeData, i * 24 + 8);
                BitConverter.GetBytes((uint)len).CopyTo(fakeData, i * 24 + 16);
            }
            RvaCache probeCache = new RvaCache();
            MemoryApplyEngine.ResolveSections(new Dictionary<string, long>(StringComparer.Ordinal),
                null, fakeData, fakeRdata, 0x1000000L, 0x1000u, 0x2000u, probeCache, true);
            check(probeCache.Rvas.ContainsKey("DebugTextureManagerSkipMips") &&
                  probeCache.Rvas.ContainsKey("OPENXR") &&
                  probeCache.Rvas.ContainsKey("CLI241639A") &&
                  !probeCache.Rvas.ContainsKey("OnScreenKeyboar") &&
                  probeCache.Rvas.Count == 3,
                "offsets: varredura exige NUL e aceita nomes legítimos (" + probeCache.Rvas.Count + ")");


            FlagInfo toggle = new FlagInfo { Name = "toggle", Offset = 1, Type = FlagType.Toggle };
            check(toggle.Value("TRUE") is bool && (bool)toggle.Value("TRUE"), "valor TRUE -> bool");
            check(toggle.Value("1") is bool && (bool)toggle.Value("1"), "valor 1 -> bool");
            check(toggle.Value("false") is bool && !(bool)toggle.Value("false"), "valor false -> bool");

            FlagInfo text = new FlagInfo { Name = "text", Offset = 1, Type = FlagType.Text };
            check(text.Value("240") is string, "tipo String mantém 240 como texto");

            JObj map = new JObj();
            map["A"] = true;
            map["B"] = (long)7;
            map["C"] = "esc \" q";
            JObj nested = new JObj();
            nested["inner"] = (long)1;
            map["D"] = nested;

            JObj back = Json.ParseObject(Json.Write(map, true));
            check(back.Count == 4, "json round trip: chaves");
            check(back["A"] is bool && (bool)back["A"], "json round trip: bool");
            check(back["C"] as string == "esc \" q", "json round trip: texto escapado");
            check(back["D"] is JObj && ((JObj)back["D"])["inner"] is long, "json round trip: aninhado");

            JObj existing = new JObj();
            existing["Keep"] = (long)1;
            existing["Owned"] = (long)2;

            JObj payload = new JObj();
            payload["Owned"] = (long)9;
            payload["Fresh"] = true;

            JObj merged = ClientSettings.Merge(existing, payload);
            check(merged.Count == 3, "merge mantém chaves existentes");
            check((long)merged["Keep"] == 1, "merge preserva valor não tocado");
            check((long)merged["Owned"] == 9, "merge sobrescreve a chave marcada");

            JObj caseExisting = new JObj();
            caseExisting["DFIntRaknetBandwidth"] = (long)1;
            JObj casePayload = new JObj();
            casePayload["DFIntRakNetBandwidth"] = (long)2;
            JObj caseMerged = ClientSettings.Merge(caseExisting, casePayload);
            check(caseMerged.Count == 1 && caseMerged.Has("DFIntRakNetBandwidth") &&
                  (long)caseMerged["DFIntRakNetBandwidth"] == 2,
                "merge une chaves que só diferem por caixa");

            List<FlagChange> changes = new List<FlagChange>();
            ClientSettings.CollectChanges(existing, payload, changes,
                new HashSet<string>(StringComparer.Ordinal));
            check(changes.Count == 1 && changes[0].Name == "Owned" &&
                  changes[0].Before == "2" && changes[0].After == "9",
                "diff: só valor alterado");

            List<FlagChange> caseChanges = new List<FlagChange>();
            ClientSettings.CollectChanges(caseExisting, casePayload, caseChanges,
                new HashSet<string>(StringComparer.Ordinal));
            check(caseChanges.Count == 1 && caseChanges[0].Name == "DFIntRakNetBandwidth" &&
                  caseChanges[0].Before == "1" && caseChanges[0].After == "2",
                "diff: chave existente difere só por caixa");

            HashSet<string> presetNames = new HashSet<string>(StringComparer.Ordinal);
            presetNames.Add("DFIntTaskSchedulerTargetFps");
            presetNames.Add("TaskSchedulerTargetFps");
            check(AppState.PresetAllows(presetNames, "DFIntTaskSchedulerTargetFps"),
                "presets: nome exato permitido");
            check(AppState.PresetAllows(presetNames, "FIntTaskSchedulerTargetFps"),
                "presets: prefixo equivalente permitido");
            check(!AppState.PresetAllows(presetNames, "DFIntOtherFlag"),
                "presets: flag fora dos presets bloqueada");
            check(AppState.PresetAllows(null, "qualquer"),
                "presets: modo desligado permite tudo");

            Settings guardSettings = new Settings();
            AppState guardState = new AppState(catalog, guardSettings, false);
            FlagEntry guardEntry = guardState.Add("DFIntTaskSchedulerTargetFps", "60",
                FlagType.Number, "teste");
            guardSettings.PresetOnly = true;
            guardState.RefreshViews();
            guardEntry.Value = "240";
            check(guardEntry.Value == "60", "presets: edição direta do valor bloqueada");
            FlagEntry blockedAdd = guardState.Add("FFlagForaDosPresets", "true",
                FlagType.Toggle, "teste");
            check(blockedAdd == null && guardState.Find("FFlagForaDosPresets") == null,
                "presets: flag nova bloqueada no núcleo");
            guardState.Add("DFIntTaskSchedulerTargetFps", "240", FlagType.Number, "teste");
            check(guardEntry.Value == "60", "presets: importação não sobrescreve valor");
            guardSettings.PresetOnly = false;
            guardState.RefreshViews();
            guardEntry.Value = "240";
            check(guardEntry.Value == "240", "presets: valor liberado ao desligar o modo");
            check(guardState.Find("dfinttaskschedulertargetfps") == guardEntry,
                "presets: busca ignora caixa");

            guardSettings.PresetOnly = true;
            guardState.RefreshViews();
            check(guardState.Payload().Count == 0,
                "presets: payload ignora flag manual sem preset");
            IList<FlagEntry> guardMemory = guardState.MemoryApplyEntries();
            bool manualInMemory = false;
            for (int i = 0; i < guardMemory.Count; i++)
                if (MemoryEngine.StripPrefix(guardMemory[i].Name) == "TaskSchedulerTargetFps")
                    manualInMemory = true;
            check(!manualInMemory, "presets: memória ignora flag manual sem preset");

            // Frame cap is not a FastFlag and stays open in preset mode: its
            // overlay enters both the payload and memory even with no preset
            // allowing the manual TaskSchedulerTargetFps entry.
            guardSettings.FrameCap = 360;
            guardState.RefreshViews();
            JObj guardCapPayload = guardState.Payload();
            IList<FlagEntry> guardCapMemory = guardState.MemoryApplyEntries();
            check(guardCapPayload.Count == 1 &&
                  guardCapPayload[GlobalSettings.TargetFpsFlag] is long &&
                  (long)guardCapPayload[GlobalSettings.TargetFpsFlag] == 360,
                "presets: framecap > 240 continua livre e entra no payload com o modo ligado");
            check(guardCapMemory.Count == 1 &&
                  guardCapMemory[0].Name == GlobalSettings.TargetFpsFlag &&
                  guardCapMemory[0].Value == "360" &&
                  string.Equals(guardCapMemory[0].Origin, "framerate",
                      StringComparison.OrdinalIgnoreCase),
                "presets: overlay do framecap entra na memória com o modo ligado");
            guardSettings.FrameCap = 0;
            guardState.RefreshViews();
            check(guardState.Payload().Count == 0 &&
                  guardState.MemoryApplyEntries().Count == 0,
                "presets: overlay do framecap some quando o cap volta a 0");

            IList<BuiltInPreset> brPresets = PresetMode.Presets();
            string[] brNames = { "1 - 10 ms", "11 - 49 ms", "50 + ms", "preset gk" };
            int[] brCounts = { 90, 108, 170, 2 };
            check(brPresets.Count == 4 && PresetMode.Count == 4,
                "presets da BR: 4 presets embutidos");
            string tempPresetDir = Path.Combine(Path.GetTempPath(),
                "brstrap-brpresets-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempPresetDir);
                for (int i = 0; i < brPresets.Count; i++)
                {
                    BuiltInPreset preset = brPresets[i];
                    check(string.Equals(preset.Name, brNames[i], StringComparison.Ordinal),
                        "presets da BR: nome " + brNames[i]);

                    List<string> brErrors;
                    List<FlagSeed> brParsed = PresetMode.Flags(preset, out brErrors);
                    check(brErrors.Count == 0 && brParsed.Count == brCounts[i],
                        "presets da BR: " + preset.Name + " traz " + brParsed.Count + " flags");

                    string target = Path.Combine(tempPresetDir,
                        (i + 1).ToString(CultureInfo.InvariantCulture) + ".json");
                    string installError;
                    bool installed = PresetMode.Install(preset, target, out installError);
                    check(installed && File.Exists(target) &&
                          File.ReadAllText(target) == PresetMode.ReadText(preset) &&
                          Library.LoadSetDetailed(target).Count == brCounts[i],
                        "presets da BR: " + preset.Name + " instala JSON original");
                }

                List<string> brParseErrors;
                List<FlagSeed> gk = PresetMode.Flags(brPresets[3], out brParseErrors);
                bool gkValues = false;
                for (int i = 0; i < gk.Count; i++)
                {
                    if (gk[i].Name == "DFIntS2PhysicsSenderRate" &&
                        gk[i].Value == "250" && gk[i].Type == FlagType.Number)
                        gkValues = true;
                }
                check(gk.Count == 2 && gkValues,
                    "presets da BR: preset gk mantém S2PhysicsSenderRate=250");

                check(catalog.Find("TextureQualityOverrideEnabled") == null &&
                      catalog.Find("TextureQualityOverride") == null,
                    "catálogo: não carrega flags de textura que sumiram do Player");

                bool skipCatalogOk = true;
                string[] skipBare =
                {
                    "DebugTextureManagerSkipMips",
                    "DebugAdditionalNumberOfMipsToSkipForNonAlbedoTextures",
                    "DebugLimitMinTextureResolutionWhenSkipMips",
                    "TM2SkipMipsForUnstreamable",
                    "MaxCloudAssetDimension",
                    "TextureCompositorLowResFactor",
                    "DebugForceAnisoOff",
                    "DebugFRMQualityLevelOverride"
                };
                for (int i = 0; i < skipBare.Length; i++)
                {
                    FlagInfo info = catalog.Find(skipBare[i]);
                    if (info == null || info.Offset <= 0) skipCatalogOk = false;
                }
                check(skipCatalogOk &&
                      Catalog.GuessType("FIntDebugTextureManagerSkipMips") == FlagType.Number &&
                      Catalog.GuessType("DFIntDebugAdditionalNumberOfMipsToSkipForNonAlbedoTextures") == FlagType.Number &&
                      Catalog.GuessType("DFIntDebugLimitMinTextureResolutionWhenSkipMips") == FlagType.Number &&
                      Catalog.GuessType("FFlagTM2SkipMipsForUnstreamable") == FlagType.Toggle &&
                      Catalog.GuessType("FIntMaxCloudAssetDimension") == FlagType.Number &&
                      Catalog.GuessType("FIntTextureCompositorLowResFactor") == FlagType.Number &&
                      Catalog.GuessType("DFFlagDebugForceAnisoOff") == FlagType.Toggle &&
                      Catalog.GuessType("DFIntDebugFRMQualityLevelOverride") == FlagType.Number,
                    "catálogo: as 8 flags de textura/mipmap existem no offsets com o tipo certo");

                FlagInfo skipUnstreamable = catalog.Find("TM2SkipMipsForUnstreamable");
                FlagInfo skipUnstreamable2 = catalog.Find("TM2SkipMipsForUnstreamable2");
                FlagInfo skipMemTier = catalog.Find("RenderTextureMipSkipUseMemoryTierPolicy");
                check(skipUnstreamable != null && skipUnstreamable2 != null &&
                      skipMemTier != null &&
                      skipUnstreamable.Offset > 0 && skipUnstreamable2.Offset > 0 &&
                      skipMemTier.Offset > 0 &&
                      Catalog.GuessType("FFlagTM2SkipMipsForUnstreamable") == FlagType.Toggle &&
                      Catalog.GuessType("FFlagTM2SkipMipsForUnstreamable2") == FlagType.Toggle &&
                      Catalog.GuessType("FFlagRenderTextureMipSkipUseMemoryTierPolicy") == FlagType.Toggle,
                    "catálogo: skip mips também achou as FFlags de textura no catálogo");

                List<FlagSeed> p3 = PresetMode.Flags(brPresets[0], out brParseErrors);
                int duplicateCount = 0;
                long cutoff = -1;
                for (int i = 0; i < p3.Count; i++)
                {
                    if (p3[i].Name != "DFIntLargePacketQueueSizeCutoffMB") continue;
                    duplicateCount++;
                    long.TryParse(p3[i].Value, out cutoff);
                }
                check(duplicateCount == 1 && cutoff == 1000,
                    "presets da BR: chave repetida no JSON fica uma vez só");

                List<FlagSeed> p2 = PresetMode.Flags(brPresets[1], out brParseErrors);
                bool pingBool = false;
                for (int i = 0; i < p2.Count; i++)
                    if (p2[i].Name == "FFlagPerfStatNetworkPing2" &&
                        p2[i].Value == "false" && p2[i].Type == FlagType.Toggle)
                        pingBool = true;
                check(pingBool, "presets da BR: bool em texto vira Bool");

                List<FlagSeed> p1 = PresetMode.Flags(brPresets[2], out brParseErrors);
                bool stringText = false, quotedNumber = false;
                for (int i = 0; i < p1.Count; i++)
                {
                    if (p1[i].Name == "DFStringOverrideSendRakNetStatsThrottleCountries" &&
                        p1[i].Value.Length == 0 && p1[i].Type == FlagType.Text)
                        stringText = true;
                    if (p1[i].Name == "FIntLDLStasisCachePurgeRate" &&
                        p1[i].Value == "1200" && p1[i].Type == FlagType.Number)
                        quotedNumber = true;
                }
                check(stringText && quotedNumber,
                    "presets da BR: texto e número entre aspas preservam o tipo");
            }
            finally
            {
                try { Directory.Delete(tempPresetDir, true); }
                catch (Exception) { }
            }

            // Selecting a BR preset must go through the real AppState flow:
            // writes presets\<name>.json under the data dir, loads its flags,
            // sets ActivePreset and feeds Payload/MemoryEntries. Runs in a
            // throwaway BRSTRAP_DATA_DIR so a selftest never touches real data.
            string brDataOld = Environment.GetEnvironmentVariable("BRSTRAP_DATA_DIR");
            string brDataTmp = Path.Combine(Path.GetTempPath(),
                "brstrap-brselect-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(brDataTmp);
                Environment.SetEnvironmentVariable("BRSTRAP_DATA_DIR", brDataTmp);

                Settings brSelectSettings = new Settings();
                brSelectSettings.PresetOnly = true;
                AppState brSelectState = new AppState(catalog, brSelectSettings, false);

                bool brSelectedAll = true;
                bool brPayloadCounts = true;
                for (int i = 0; i < brPresets.Count; i++)
                {
                    BuiltInPreset preset = brPresets[i];
                    bool picked = brSelectState.LoadBuiltInPreset(preset);
                    string savedFile = Path.Combine(brDataTmp, "presets", preset.Name + ".json");
                    if (!picked || !File.Exists(savedFile) ||
                        !string.Equals(brSelectState.ActivePreset, preset.Name,
                            StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(brSelectState.Settings.ActivePreset, preset.Name,
                            StringComparison.OrdinalIgnoreCase))
                        brSelectedAll = false;

                    JObj brSelectPayload = brSelectState.Payload();
                    if (brSelectPayload.Count != brCounts[i] ||
                        brSelectState.Loaded.Count != brCounts[i])
                        brPayloadCounts = false;

                    if (i == 0)
                    {
                        check(brSelectPayload.Has("DFFlagDebugMechanismInterpolationWorldSpace") &&
                              brSelectPayload["DFFlagDebugMechanismInterpolationWorldSpace"] is bool &&
                              (bool)brSelectPayload["DFFlagDebugMechanismInterpolationWorldSpace"],
                            "presets da BR: selecionar carrega booleano true no payload");
                    }
                    if (i == 2)
                    {
                        check(brSelectPayload.Has("FIntLDLStasisCachePurgeRate") &&
                              brSelectPayload["FIntLDLStasisCachePurgeRate"] is long &&
                              (long)brSelectPayload["FIntLDLStasisCachePurgeRate"] == 1200 &&
                              brSelectPayload.Has("DFStringOverrideSendRakNetStatsThrottleCountries") &&
                              brSelectPayload["DFStringOverrideSendRakNetStatsThrottleCountries"] is string,
                            "presets da BR: selecionar preserva número e texto no payload");
                    }
                    if (i == 3)
                    {
                        check(brSelectPayload.Has("DFIntS2PhysicsSenderRate") &&
                              brSelectPayload["DFIntS2PhysicsSenderRate"] is long &&
                              (long)brSelectPayload["DFIntS2PhysicsSenderRate"] == 250,
                            "presets da BR: preset gk aplica 250 no S2PhysicsSenderRate");
                    }
                }

                check(brSelectedAll, "presets da BR: selecionar grava arquivo, ativa e salva settings");
                check(brPayloadCounts, "presets da BR: payload e Loaded batem com as flags do preset");
                string[] brSavedNames = Library.Presets();
                check(brSavedNames.Length == 4,
                    "presets da BR: quatro arquivos ficam salvos na pasta de presets");
                check(string.Equals(Settings.Load().ActivePreset, "preset gk",
                        StringComparison.OrdinalIgnoreCase) &&
                      Library.LoadSetDetailed(Path.Combine(brDataTmp, "flags.json")).Count == 2,
                    "presets da BR: último selecionado persiste em settings e flags.json");

                IList<FlagEntry> brSelectMemory = brSelectState.MemoryApplyEntries();
                bool brMemoryGk = false;
                for (int i = 0; i < brSelectMemory.Count; i++)
                    if (MemoryEngine.StripPrefix(brSelectMemory[i].Name) == "S2PhysicsSenderRate" &&
                        brSelectMemory[i].Value == "250")
                        brMemoryGk = true;
                check(brMemoryGk, "presets da BR: preset gk entra também na memória do Roblox");
            }
            finally
            {
                Environment.SetEnvironmentVariable("BRSTRAP_DATA_DIR", brDataOld);
                try { Directory.Delete(brDataTmp, true); }
                catch (Exception) { }
            }

            // Saving the current set as a new BR preset from the BR page. Runs
            // in its own throwaway data dir, with preset-only mode already on.
            string brCustomOld = Environment.GetEnvironmentVariable("BRSTRAP_DATA_DIR");
            string brCustomTmp = Path.Combine(Path.GetTempPath(),
                "brstrap-brcustom-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(brCustomTmp);
                Directory.CreateDirectory(Path.Combine(brCustomTmp, "presets"));
                Environment.SetEnvironmentVariable("BRSTRAP_DATA_DIR", brCustomTmp);

                check(Library.BrPresetFileName("Meu preset BR") == "Meu preset BR" &&
                      Library.BrPresetFileName("  Meu preset BR  ") == "Meu preset BR" &&
                      Library.BrPresetFileName("   ").Length == 0 &&
                      Library.BrPresetFileName("a/b").Length == 0 &&
                      Library.BrPresetFileName("CON").Length == 0 &&
                      Library.BrPresetFileName(".").Length == 0 &&
                      Library.BrPresetFileName("..").Length == 0 &&
                      Library.BrPresetFileName(".oculto").Length == 0 &&
                      Library.BrPresetFileName("fim.").Length == 0 &&
                      Library.BrPresetFileName(new string('x', 48)).Length == 48 &&
                      Library.BrPresetFileName(new string('x', 49)).Length == 0,
                    "presets da BR: nome do preset novo é validado");

                Settings brCustomSettings = new Settings();
                AppState brCustomState = new AppState(catalog, brCustomSettings, false);
                brCustomState.Add("FFlagBrCustomAtiva", "true", FlagType.Toggle, "teste");
                brCustomState.Add("DFIntBrCustomValor", "7", FlagType.Number, "teste");
                FlagEntry brCustomOff = brCustomState.Add("FFlagBrCustomFora", "true",
                    FlagType.Toggle, "teste");
                brCustomOff.Include = false;

                brCustomSettings.PresetOnly = true;
                brCustomState.RefreshViews();

                check(!brCustomState.SaveBrPreset("preset gk") &&
                      !brCustomState.SaveBrPreset("a/b") &&
                      Library.BrPresets().Length == 0,
                    "presets da BR: nome pronto ou inválido não cria preset novo");

                File.WriteAllText(Library.PresetPath("Comum"), "{\"version\":1,\"flags\":[]}");
                check(!brCustomState.SaveBrPreset("Comum") &&
                      Library.BrPresets().Length == 0 &&
                      File.ReadAllText(Library.PresetPath("Comum")).IndexOf(
                          "\"flags\":[]", StringComparison.Ordinal) >= 0,
                    "presets da BR: preset comum existente não é sobrescrito");
                File.Delete(Library.PresetPath("Comum"));
                check(brCustomState.SaveBrPreset("Meu preset BR") &&
                      Library.BrPresets().Length == 1 &&
                      string.Equals(Library.BrPresets()[0], "Meu preset BR",
                          StringComparison.Ordinal) &&
                      File.Exists(Library.PresetPath("Meu preset BR")),
                    "presets da BR: salvar cria preset novo e registra na página da BR");
                check(string.Equals(brCustomState.ActivePreset, "Meu preset BR",
                          StringComparison.Ordinal) &&
                      string.Equals(brCustomState.Settings.ActivePreset, "Meu preset BR",
                          StringComparison.Ordinal) &&
                      string.Equals(Settings.Load().ActivePreset, "Meu preset BR",
                          StringComparison.Ordinal) &&
                      brCustomState.Included == 2 &&
                      brCustomState.Find("FFlagBrCustomFora") == null &&
                      Library.LoadSetDetailed(Library.PresetPath("Meu preset BR")).Count == 2 &&
                      Library.LoadSetDetailed(Path.Combine(brCustomTmp, "flags.json")).Count == 2,
                    "presets da BR: salvar já deixa o preset novo ativo, persistido e com as flags marcadas");
                check(!brCustomState.SaveBrPreset("Meu preset BR") &&
                      !brCustomState.SaveBrPreset("meu preset br") &&
                      Library.BrPresets().Length == 1,
                    "presets da BR: salvar de novo com o mesmo nome não sobrescreve");

                JObj brCustomPayload = brCustomState.Payload();
                check(brCustomPayload["DFIntBrCustomValor"] is long &&
                      (long)brCustomPayload["DFIntBrCustomValor"] == 7 &&
                      brCustomPayload["FFlagBrCustomAtiva"] is bool &&
                      (bool)brCustomPayload["FFlagBrCustomAtiva"],
                    "presets da BR: payload do preset novo leva as flags salvas");

                AppState brCustomReload = new AppState(catalog, Settings.Load(), false);
                int brCustomReloaded = brCustomReload.LoadSaved();
                check(brCustomReloaded == 2 &&
                      string.Equals(brCustomReload.ActivePreset, "Meu preset BR",
                          StringComparison.Ordinal) &&
                      brCustomReload.Find("DFIntBrCustomValor") != null &&
                      brCustomReload.Find("DFIntBrCustomValor").Value == "7",
                    "presets da BR: preset novo salvo sobrevive ao reinício");

                check(brCustomState.LoadBuiltInPreset(PresetMode.Find("preset gk")) &&
                      string.Equals(brCustomState.ActivePreset, "preset gk",
                          StringComparison.OrdinalIgnoreCase) &&
                      Library.BrPresets().Length == 1 &&
                      brCustomState.LoadBrPreset("Meu preset BR") &&
                      string.Equals(brCustomState.ActivePreset, "Meu preset BR",
                          StringComparison.Ordinal) &&
                      brCustomState.Find("FFlagBrCustomFora") == null &&
                      brCustomState.Find("DFIntBrCustomValor") != null &&
                      brCustomState.Find("DFIntBrCustomValor").Value == "7",
                    "presets da BR: carregar preset novo restaura as flags salvas");

                File.Delete(Library.PresetPath("Meu preset BR"));
                Library.UnregisterBrPreset("Meu preset BR");
                check(Library.BrPresets().Length == 0 &&
                      Library.ReadBrRegistry().Count == 0 &&
                      !Library.RegisterBrPreset("preset gk") &&
                      !Library.RegisterBrPreset("a/b") &&
                      !Library.RegisterBrPreset(".oculto"),
                    "presets da BR: arquivo apagado some da lista e nome pronto não registra");
            }
            finally
            {
                Environment.SetEnvironmentVariable("BRSTRAP_DATA_DIR", brCustomOld);
                try { Directory.Delete(brCustomTmp, true); }
                catch (Exception) { }
            }

            guardSettings.PresetOnly = false;
            guardState.RefreshViews();

            // Frame cap path: above 240 the scheduler flag itself carries the
            // cap (in file and memory); up to 240 it stays 0 and the XML
            // FramerateCap is the cap. The old policy/clamp flags never appear.
            Settings capSettings = new Settings();
            capSettings.FrameCap = 360;
            AppState capState = new AppState(catalog, capSettings, false);
            capState.Add("DFIntTaskSchedulerTargetFps", "240", FlagType.Number, "import");
            capState.Add("FIntTargetRefreshRate", "240", FlagType.Number, "import");
            JObj capPayload = capState.Payload();
            check(capPayload.Has("DFIntTaskSchedulerTargetFps") &&
                  capPayload["DFIntTaskSchedulerTargetFps"] is long &&
                  (long)capPayload["DFIntTaskSchedulerTargetFps"] == 360 &&
                  !capPayload.Has("FFlagApplicationFrameRatePolicy") &&
                  !capPayload.Has("FFlagApplicationFrameRateClampToDisplay") &&
                  !capPayload.Has("FIntTargetRefreshRate"),
                "cap > 240: scheduler flag recebe o cap e flags obsoletas somem do payload");

            IList<FlagEntry> capEntries = capState.MemoryApplyEntries();
            int targetEntries = 0;
            for (int i = 0; i < capEntries.Count; i++)
            {
                if (MemoryEngine.StripPrefix(capEntries[i].Name) == "TaskSchedulerTargetFps")
                    targetEntries++;
            }
            check(capEntries.Count == 1 && targetEntries == 1 &&
                  capEntries[0].Name == GlobalSettings.TargetFpsFlag &&
                  capEntries[0].Value == "360",
                "cap > 240: memória recebe o cap no scheduler flag");

            JObj staleClient = new JObj();
            staleClient["DFIntTaskSchedulerTargetFps"] = 240L;
            staleClient["FIntTargetRefreshRate"] = 240L;
            staleClient["FFlagApplicationFrameRatePolicy"] = true;
            staleClient["FFlagApplicationFrameRateClampToDisplay"] = false;
            staleClient["KeepMe"] = 7L;
            JObj mergedCap = ClientSettings.MergeForWrite(staleClient, capPayload);
            check(mergedCap.Has("DFIntTaskSchedulerTargetFps") &&
                  (long)mergedCap["DFIntTaskSchedulerTargetFps"] == 360 &&
                  !mergedCap.Has("FIntTargetRefreshRate") &&
                  !mergedCap.Has("FFlagApplicationFrameRatePolicy") &&
                  !mergedCap.Has("FFlagApplicationFrameRateClampToDisplay") &&
                  (long)mergedCap["KeepMe"] == 7,
                "cap > 240: escrita tira flags antigas/obsoletas e grava o cap");

            check(GlobalSettings.SchedulerCapValue(0) == 0 &&
                  GlobalSettings.SchedulerCapValue(60) == 0 &&
                  GlobalSettings.SchedulerCapValue(240) == 0 &&
                  GlobalSettings.SchedulerCapValue(241) == 241 &&
                  GlobalSettings.SchedulerCapValue(999999) == 999999,
                "cap: scheduler só carrega o valor acima de 240");
            Settings midSettings = new Settings();
            midSettings.FrameCap = 144;
            AppState midState = new AppState(catalog, midSettings, false);
            midState.Add("DFIntTaskSchedulerTargetFps", "999", FlagType.Number, "import");
            midState.Add("FIntTargetRefreshRate", "240", FlagType.Number, "import");
            JObj midPayload = midState.Payload();
            IList<FlagEntry> midEntries = midState.MemoryApplyEntries();
            check((long)midPayload["DFIntTaskSchedulerTargetFps"] == 0 &&
                  !midPayload.Has("FFlagApplicationFrameRatePolicy") &&
                  !midPayload.Has("FIntTargetRefreshRate") &&
                  midEntries.Count == 1 && midEntries[0].Value == "0",
                "cap <= 240: scheduler fica em 0 e o limite vem do XML");

            Settings offSettings = new Settings();
            AppState offState = new AppState(catalog, offSettings, false);
            offState.Add("DFIntTaskSchedulerTargetFps", "240", FlagType.Number, "import");
            JObj offPayload = offState.Payload();
            check((long)offPayload["DFIntTaskSchedulerTargetFps"] == 240 &&
                  !offPayload.Has("FFlagApplicationFrameRateClampToDisplay") &&
                  !offPayload.Has("FFlagApplicationFrameRatePolicy"),
                "cap 0: payload manual continua igual");

            string gbsXml = "<roblox><Properties>\n\t\t<int name=\"FramerateCap\">60</int>\n</Properties></roblox>";
            int gbsCap;
            bool gbsRead = GlobalSettings.TryReadCapText(gbsXml, out gbsCap) && gbsCap == 60;
            string gbsSet = GlobalSettings.SetCapText(gbsXml, 999999);
            bool gbsSetOk = GlobalSettings.TryReadCapText(gbsSet, out gbsCap) && gbsCap == 999999 &&
                            gbsSet.IndexOf("<int name=\"FramerateCap\">999999</int>",
                                StringComparison.Ordinal) >= 0;
            string gbsNoCap = "<roblox><Properties>\n\t</Properties></roblox>";
            string gbsAdded = GlobalSettings.SetCapText(gbsNoCap, 360);
            bool gbsAddOk = GlobalSettings.TryReadCapText(gbsAdded, out gbsCap) && gbsCap == 360;
            string gbsRemoved = GlobalSettings.RemoveCapText(gbsXml);
            int ignoredCap;
            bool gbsRemoveOk = !GlobalSettings.TryReadCapText(gbsRemoved, out ignoredCap) &&
                               gbsRemoved.IndexOf("FramerateCap", StringComparison.Ordinal) < 0;
            check(gbsRead && gbsSetOk && gbsAddOk && gbsRemoveOk,
                "global settings: lê, troca, adiciona e remove FramerateCap");

            string gbsQuality = "<roblox><Properties>\n\t\t<int name=\"GraphicsQualityLevel\">5</int>\n</Properties></roblox>";
            int qualityLevel;
            bool qualityRead = GlobalSettings.TryReadQualityText(gbsQuality, out qualityLevel) &&
                               qualityLevel == 5;
            string qualitySet = GlobalSettings.SetQualityText(gbsQuality, 1);
            bool qualitySetOk = GlobalSettings.TryReadQualityText(qualitySet, out qualityLevel) &&
                                qualityLevel == 1;
            string qualityRemoved = GlobalSettings.RemoveQualityText(gbsQuality);
            bool qualityRemoveOk = !GlobalSettings.TryReadQualityText(qualityRemoved, out qualityLevel) &&
                                   qualityRemoved.IndexOf("GraphicsQualityLevel",
                                       StringComparison.Ordinal) < 0;
            check(qualityRead && qualitySetOk && qualityRemoveOk,
                "global settings: lê, troca e remove GraphicsQualityLevel");

            string gbsToken = "<roblox><Properties>\n\t\t<token name=\"SavedQualityLevel\">2</token>\n\t\t<token name=\"GraphicsOptimizationMode\">1</token>\n</Properties></roblox>";
            int savedQuality;
            int optimizationMode;
            bool tokenRead = GlobalSettings.TryReadSavedQualityText(gbsToken, out savedQuality) &&
                             savedQuality == 2 &&
                             GlobalSettings.TryReadOptimizationModeText(gbsToken, out optimizationMode) &&
                             optimizationMode == 1;
            string savedSet = GlobalSettings.SetSavedQualityText(gbsToken, 1);
            bool savedSetOk = GlobalSettings.TryReadSavedQualityText(savedSet, out savedQuality) &&
                              savedQuality == 1 &&
                              savedSet.IndexOf("<token name=\"SavedQualityLevel\">1</token>",
                                  StringComparison.Ordinal) >= 0;
            string modeSet = GlobalSettings.SetOptimizationModeText(gbsToken, 0);
            bool modeSetOk = GlobalSettings.TryReadOptimizationModeText(modeSet, out optimizationMode) &&
                             optimizationMode == 0 &&
                             modeSet.IndexOf("<token name=\"GraphicsOptimizationMode\">0</token>",
                                 StringComparison.Ordinal) >= 0;
            string gbsTokenAdded = GlobalSettings.SetSavedQualityText(
                "<roblox><Properties>\n\t</Properties></roblox>", 1);
            bool tokenAddOk = GlobalSettings.TryReadSavedQualityText(gbsTokenAdded, out savedQuality) &&
                              savedQuality == 1 &&
                              gbsTokenAdded.IndexOf("<token name=\"SavedQualityLevel\">1</token>",
                                  StringComparison.Ordinal) >= 0;
            check(tokenRead && savedSetOk && modeSetOk && tokenAddOk,
                "global settings: lê, troca e adiciona tokens de qualidade");


            string gbsSelfClosed = "<roblox><Properties>\n\t\t<int name=\"FramerateCap\" /></Properties></roblox>";
            bool gbsSelfRead = !GlobalSettings.TryReadCapText(gbsSelfClosed, out gbsCap);
            string gbsSelfSet = GlobalSettings.SetCapText(gbsSelfClosed, 999999);
            bool gbsSelfSetOk = GlobalSettings.TryReadCapText(gbsSelfSet, out gbsCap) &&
                                gbsCap == 999999 &&
                                gbsSelfSet.IndexOf("/>", StringComparison.Ordinal) < 0 &&
                                gbsSelfSet.IndexOf("FramerateCap", StringComparison.Ordinal) >= 0 &&
                                gbsSelfSet.IndexOf("FramerateCap", StringComparison.Ordinal) ==
                                    gbsSelfSet.LastIndexOf("FramerateCap", StringComparison.Ordinal);
            string gbsSelfRemoved = GlobalSettings.RemoveCapText(gbsSelfClosed);
            bool gbsSelfRemoveOk = gbsSelfRemoved.IndexOf("FramerateCap",
                                       StringComparison.Ordinal) < 0;
            check(gbsSelfRead && gbsSelfSetOk && gbsSelfRemoveOk,
                "global settings: tag self-closing lida, trocada e removida");

            string gbsFs = "<roblox><Properties>\n\t\t<bool name=\"Fullscreen\">false</bool>\n</Properties></roblox>";
            bool fsVal;
            bool fsRead = GlobalSettings.TryReadFullscreenText(gbsFs, out fsVal) && !fsVal;
            string gbsFsSet = GlobalSettings.SetFullscreenText(gbsFs, true);
            bool fsSetOk = GlobalSettings.TryReadFullscreenText(gbsFsSet, out fsVal) && fsVal;
            check(fsRead && fsSetOk, "global settings: le e troca Fullscreen");

            string gbsSize = "<roblox><Properties>\n\t\t<Vector2 name=\"StartScreenSize\">\n\t\t\t<X>1920</X>\n\t\t\t<Y>1080</Y>\n\t\t</Vector2>\n</Properties></roblox>";
            int sw, sh;
            bool sizeRead = GlobalSettings.TryReadStartSizeText(gbsSize, out sw, out sh) && sw == 1920 && sh == 1080;
            string gbsSizeSet = GlobalSettings.SetStartSizeText(gbsSize, 1280, 720);
            bool sizeSetOk = GlobalSettings.TryReadStartSizeText(gbsSizeSet, out sw, out sh) && sw == 1280 && sh == 720;
            int lw, lh;
            GlobalSettings.GetLowResolution(1920, 1080, out lw, out lh);
            check(sizeRead && sizeSetOk && lw > 0 && lh > 0 && lw <= 1920 && lh <= 1080 && (lw % 2) == 0 && (lh % 2) == 0,
                "global settings: le/troca StartScreenSize e calcula resolucao baixa");

            // Sem FastFlags: o Modo Desempenho não cria payload nem chaves de
            // memória; flags do usuário, presets e framecap continuam valendo
            // normalmente com o modo ligado.
            Settings optSettings = new Settings();
            optSettings.Optimize = true;
            AppState optState = new AppState(catalog, optSettings, false);
            JObj optPayload = optState.Payload();
            IList<FlagEntry> optEntries = optState.MemoryApplyEntries();
            check(optPayload.Count == 0 && optEntries.Count == 0,
                "desempenho: modo ligado sem flags do usuário não adiciona nada ao payload nem à memória");
            int lw2, lh2, lw3, lh3;
            GlobalSettings.GetLowResolution(1920, 1080, out lw2, out lh2);
            GlobalSettings.GetLowResolution(2560, 1440, out lw3, out lh3);
            check(lw2 == 960 && lh2 == 540 && lw3 == 1152 && lh3 == 648,
                "global settings: resolucao baixa proporcional para FPS");

            int perfQuality, perfSaved, perfMode;
            bool perfFs;
            string gbsPerfSrc = "<roblox><Properties>\n" +
                "\t\t<int name=\"GraphicsQualityLevel\">5</int>\n" +
                "\t\t<token name=\"SavedQualityLevel\">2</token>\n" +
                "\t\t<token name=\"GraphicsOptimizationMode\">1</token>\n" +
                "\t\t<bool name=\"Fullscreen\">false</bool>\n" +
                "</Properties></roblox>";
            string gbsPerf = GlobalSettings.ApplyPerformanceText(gbsPerfSrc);
            check(GlobalSettings.TryReadQualityText(gbsPerf, out perfQuality) && perfQuality == 1 &&
                  GlobalSettings.TryReadSavedQualityText(gbsPerf, out perfSaved) && perfSaved == 1 &&
                  GlobalSettings.TryReadOptimizationModeText(gbsPerf, out perfMode) && perfMode == 0 &&
                  GlobalSettings.TryReadFullscreenText(gbsPerf, out perfFs) && perfFs,
                "global settings: desempenho usa qualidade manual 1 (nao Automatic)");

            // User flags (including texture/mipmap, resolution and Vulkan) are not
            // overridden or duplicated by the mode.
            optState.Add("DFIntCSGLevelOfDetailSwitchingDistanceL12", "999", FlagType.Number, "import");
            optState.Add("FFlagDebugSkyGray", "false", FlagType.Toggle, "import");
            optState.Add("DFIntDebugDynamicRenderKiloPixels", "1280", FlagType.Number, "import");
            optState.Add("FIntDebugTextureManagerSkipMips", "8", FlagType.Number, "import");
            optState.Add("FFlagDebugGraphicsPreferVulkan", "true", FlagType.Toggle, "import");
            JObj optUserPayload = optState.Payload();
            IList<FlagEntry> optUserEntries = optState.MemoryApplyEntries();
            string userSkipMips = null, userKp = null, userVulkan = null;
            int userTargets = 0, userSkyCount = 0;
            for (int i = 0; i < optUserEntries.Count; i++)
            {
                string bare = MemoryEngine.StripPrefix(optUserEntries[i].Name);
                if (bare == "CSGLevelOfDetailSwitchingDistanceL12") userTargets++;
                if (bare == "DebugSkyGray") userSkyCount++;
                if (bare == "DebugTextureManagerSkipMips") userSkipMips = optUserEntries[i].Value;
                if (bare == "DebugDynamicRenderKiloPixels") userKp = optUserEntries[i].Value;
                if (bare == "DebugGraphicsPreferVulkan") userVulkan = optUserEntries[i].Value;
            }
            check(optUserPayload.Has("DFIntCSGLevelOfDetailSwitchingDistanceL12") &&
                  (long)optUserPayload["DFIntCSGLevelOfDetailSwitchingDistanceL12"] == 999 &&
                  optUserPayload.Has("FFlagDebugSkyGray") &&
                  optUserPayload["FFlagDebugSkyGray"] is bool &&
                  !(bool)optUserPayload["FFlagDebugSkyGray"] &&
                  optUserPayload.Has("DFIntDebugDynamicRenderKiloPixels") &&
                  (long)optUserPayload["DFIntDebugDynamicRenderKiloPixels"] == 1280 &&
                  optUserPayload.Has("FIntDebugTextureManagerSkipMips") &&
                  (long)optUserPayload["FIntDebugTextureManagerSkipMips"] == 8 &&
                  optUserPayload.Has("FFlagDebugGraphicsPreferVulkan") &&
                  optUserPayload["FFlagDebugGraphicsPreferVulkan"] is bool &&
                  (bool)optUserPayload["FFlagDebugGraphicsPreferVulkan"] &&
                  optUserEntries.Count == 5 && userTargets == 1 && userSkyCount == 1 &&
                  userSkipMips == "8" && userKp == "1280" && userVulkan == "true",
                "desempenho: flags do usuário (inclusive textura/mipmap, resolução e Vulkan) não são sobrescritas pelo modo");

            Settings optPresetSettings = new Settings();
            optPresetSettings.Optimize = true;
            optPresetSettings.PresetOnly = true;
            AppState optPresetState = new AppState(catalog, optPresetSettings, false);
            JObj optPresetPayload = optPresetState.Payload();
            IList<FlagEntry> optPresetEntries = optPresetState.MemoryApplyEntries();
            check(optPresetPayload.Count == 0 && optPresetEntries.Count == 0,
                "desempenho: só-presets sem preset salvo não recebe flags do modo");
            optPresetState.Add("FFlagDebugSkyGray", "true", FlagType.Toggle, "import");
            check(optPresetState.Payload().Count == 0,
                "desempenho: só-presets continua filtrando flags manuais");

            // Turning the mode on/off no longer strips keys from the file:
            // the payload written is exactly the user's flag set.
            JObj optExisting = new JObj();
            optExisting["DFIntDebugFRMQualityLevelOverride"] = 5L;
            optExisting["Outra"] = 1L;
            JObj optKept = ClientSettings.MergeForWrite(optExisting, new JObj());
            check((long)optKept["DFIntDebugFRMQualityLevelOverride"] == 5 &&
                  (long)optKept["Outra"] == 1,
                "desempenho: desligar sem payload não remove flags do usuário do arquivo");
            JObj optUserNew = new JObj();
            optUserNew["DFIntDebugFRMQualityLevelOverride"] = 9L;
            JObj optMerged = ClientSettings.MergeForWrite(optExisting, optUserNew);
            check((long)optMerged["DFIntDebugFRMQualityLevelOverride"] == 9 &&
                  (long)optMerged["Outra"] == 1,
                "desempenho: merge normal do usuário atualiza só a chave enviada");

            // Optimization resolution was removed: the old key in settings.json
            // is ignored on load and never written back.
            string optPath = Path.Combine(ClientSettings.AppDir, "selftest-opt-settings.json");
            try
            {
                File.WriteAllText(optPath, "{\"optimize\":true,\"optimizeResolution\":\"maxima\"}", Encoding.UTF8);
                Settings optLoaded = Settings.Load(optPath);
                Settings optRound = new Settings();
                optRound.Optimize = true;
                optRound.RobloxLowRes = true;
                optRound.RobloxLowResResolution = "960x540";
                optRound.Save(optPath);
                string optSavedText = File.ReadAllText(optPath);
                JObj optSavedRoot = Json.ParseObject(optSavedText);
                Settings optReloaded = Settings.Load(optPath);
                check(optLoaded != null && optLoaded.Optimize &&
                      optSavedText.IndexOf("\"optimizeResolution\"", StringComparison.Ordinal) < 0 &&
                      !optSavedRoot.Has("optimizeResolution") &&
                      optSavedRoot.Has("optimize") && optSavedRoot["optimize"] is bool &&
                      (bool)optSavedRoot["optimize"] &&
                      optSavedRoot.Has("robloxLowRes") && optSavedRoot["robloxLowRes"] is bool &&
                      (bool)optSavedRoot["robloxLowRes"] && optReloaded.RobloxLowRes &&
                      optSavedRoot.Has("robloxLowResResolution") &&
                      optSavedRoot["robloxLowResResolution"] is string &&
                      (string)optSavedRoot["robloxLowResResolution"] == "960x540" &&
                      optReloaded.RobloxLowResResolution == "960x540",
                    "desempenho: optimizeResolution antigo é ignorado, robloxLowRes e a resolução escolhida persistem");
            }
            finally
            {
                try { File.Delete(optPath); } catch (Exception) { }
            }

            check(AppUpdater.CompareVersions("v2.1.0", "2.0") > 0,
                "atualização: versão maior");
            check(AppUpdater.CompareVersions("2.0.0", "2.0") == 0,
                "atualização: mesma versão com zeros");
            check(AppUpdater.CompareVersions("1.9.9", "2.0") < 0,
                "atualização: versão menor");

            AppRelease parsed = AppUpdater.ParseRelease(
                "{\"tag_name\":\"v2.1.0\",\"name\":\"2.1\",\"body\":\"notas\"," +
                "\"html_url\":\"https://example.test/release\",\"assets\":[" +
                "{\"name\":\"source.zip\",\"browser_download_url\":\"https://example.test/source.zip\",\"size\":10}," +
                "{\"name\":\"BRstrap_Setup-2.1.0.exe\",\"browser_download_url\":\"https://example.test/setup.exe\",\"size\":20}]}");
            check(parsed.Version == "2.1.0" &&
                  parsed.AssetName == "BRstrap_Setup-2.1.0.exe" &&
                  parsed.AssetUrl == "https://example.test/setup.exe" &&
                  parsed.AssetSize == 20,
                "atualização: parse da release escolhe o instalador");

            AppRelease withDigest = AppUpdater.ParseRelease(
                "{\"tag_name\":\"v3.1.0\",\"assets\":[{\"name\":\"BRStrap-Setup-3.1.0.exe\"," +
                "\"browser_download_url\":\"https://example.test/setup.exe\",\"size\":3," +
                "\"digest\":\"sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad\"}]}");
            check(withDigest.AssetDigest ==
                  "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
                "atualização: parse do digest sha256 do asset");

            string updTmp = Path.Combine(Path.GetTempPath(),
                "brstrap-selftest-update-" + Guid.NewGuid().ToString("N") + ".bin");
            try
            {
                // SHA-256("abc") = ba7816bf...
                File.WriteAllBytes(updTmp, new byte[] { 0x61, 0x62, 0x63 });
                UpdateVerification okVerify = AppUpdater.VerifyInstaller(updTmp, withDigest);
                check(okVerify.Ok && !okVerify.Signed, "atualização: SHA-256 do instalador confere");

                AppRelease badDigest = new AppRelease();
                badDigest.AssetSize = 3;
                badDigest.AssetDigest = "sha256:" + new string('0', 64);
                check(!AppUpdater.VerifyInstaller(updTmp, badDigest).Ok,
                    "atualização: SHA-256 divergente é recusado");

                AppRelease noProof = new AppRelease();
                noProof.AssetSize = 3;
                check(!AppUpdater.VerifyInstaller(updTmp, noProof).Ok,
                    "atualização: instalador sem hash nem assinatura é recusado");

                AppRelease wrongSize = new AppRelease();
                wrongSize.AssetSize = 99;
                wrongSize.AssetDigest = withDigest.AssetDigest;
                check(!AppUpdater.VerifyInstaller(updTmp, wrongSize).Ok,
                    "atualização: tamanho divergente é recusado");
            }
            finally
            {
                try { if (File.Exists(updTmp)) File.Delete(updTmp); }
                catch (Exception) { }
            }

            check(AppUpdater.IsHttpsUrl("https://github.com/S7hu/BRstrap/releases/download/v3/BRstrap-Setup.exe") &&
                  !AppUpdater.IsHttpsUrl("http://github.com/a.exe") &&
                  !AppUpdater.IsHttpsUrl("file:///C:/a.exe") &&
                  !AppUpdater.IsHttpsUrl("") &&
                  !AppUpdater.IsHttpsUrl(null),
                "atualização: só aceita download https");

            check(Catalog.GuessType("DFIntTaskSchedulerTargetFps") == FlagType.Number, "tipo int pelo sufixo");
            check(Catalog.GuessType("FFlagDebugSomething") == FlagType.Toggle, "tipo bool por padrão");
            check(Catalog.GuessType("SomethingUrl") == FlagType.Text, "tipo string pelo sufixo");
            check(Catalog.GuessType("DFStringCacheFile") == FlagType.Text &&
                  Catalog.GuessType("FStringLabel") == FlagType.Text &&
                  Catalog.ParseType(null, "DFStringEmpty", "") == FlagType.Text,
                "tipo string pelo prefixo DFString/FString mesmo vazio");
            check(Catalog.GuessType("FFlagSomethingCount") == FlagType.Toggle &&
                  Catalog.GuessType("DFFlagOther") == FlagType.Toggle &&
                  Catalog.GuessType("DFIntSomethingCount") == FlagType.Number &&
                  Catalog.GuessType("FIntSomethingElse") == FlagType.Number,
                "tipo bool/int pelo prefixo do engine vence sufixo");

            List<string> errors;
            List<KeyValuePair<string, string>> lines =
                Library.ParseImport("A=1\nB=true\n# comentário\nC=texto", out errors);
            check(lines.Count == 3 && errors.Count == 0, "importa linhas Nome=valor");

            List<KeyValuePair<string, string>> fromJson =
                Library.ParseImport("{\"A\":1,\"B\":false}", out errors);
            check(fromJson.Count == 2 && errors.Count == 0, "importa JSON plano");

            List<KeyValuePair<string, string>> fromSet =
                Library.ParseImport("{\"flags\":[{\"name\":\"A\",\"value\":2}]}", out errors);
            check(fromSet.Count == 1 && fromSet[0].Key == "A", "importa conjunto {flags:[...]}");

            List<FlagSeed> nestedFlags = Library.ParseFlags(
                "{\"flags\":{\"A\":1,\"B\":true}}", out errors);
            check(nestedFlags.Count == 2 && errors.Count == 0 &&
                  nestedFlags[0].Name == "A" && nestedFlags[0].Type == FlagType.Number &&
                  nestedFlags[1].Name == "B" && nestedFlags[1].Type == FlagType.Toggle,
                "importa mapa de flags dentro de flags");
            List<FlagSeed> invalidContainer = Library.ParseFlags(
                "{\"flags\":123}", out errors);
            check(invalidContainer.Count == 0 && errors.Count == 1,
                "importa rejeita campo flags inválido");

            List<KeyValuePair<string, string>> broken =
                Library.ParseImport("sem valor\nD=2", out errors);
            check(broken.Count == 1 && errors.Count == 1, "importa e reporta linha torta");

            // BRstrap export: one object per flag, type and enabled included.
            List<FlagSeed> strap = Library.ParseFlags(
                "{\"name\":\"TextureTotalBudgetCount\",\"value\":\"0\",\"type\":\"int\",\"enabled\":true}",
                out errors);
            check(strap.Count == 1 && strap[0].Name == "TextureTotalBudgetCount" &&
                  strap[0].Type == FlagType.Number && strap[0].Enabled,
                "importa objeto BRstrap com tipo");

            List<FlagSeed> strapList = Library.ParseFlags(
                "{\"flags\":[{\"name\":\"A\",\"value\":\"true\",\"type\":\"bool\",\"enabled\":false}," +
                "{\"name\":\"B\",\"value\":\"texto\",\"type\":\"string\"}]}", out errors);
            check(strapList.Count == 2 && strapList[0].Type == FlagType.Toggle &&
                  !strapList[0].Enabled && strapList[1].Type == FlagType.Text,
                "importa lista com tipos e enabled");

            List<FlagSeed> arrayOnly = Library.ParseFlags(
                "[{\"name\":\"A\",\"value\":1},{\"name\":\"B\",\"value\":2}]", out errors);
            check(arrayOnly.Count == 2, "importa array puro de flags");

            check(Library.SafeName("meu/preset:*") == "meu_preset__", "nome de preset saneado");
            check(Library.SafeName("CON") == "_CON" &&
                  Library.SafeName("nul.txt") == "_nul.txt" &&
                  Library.SafeName("COM1") == "_COM1" &&
                  Library.SafeName("lpt9.foo") == "_lpt9.foo" &&
                  Library.SafeName("console") == "console",
                "nome de preset: reservados do Windows saneados");
            check(Library.SafeName(null) == "preset", "nome de preset nulo não quebra");

            string tempDir = Path.Combine(Path.GetTempPath(),
                "brstrap-selftest-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempDir);

                string atomicPath = Path.Combine(tempDir, "atomic.json");
                Library.WriteAtomic(atomicPath, "primeiro");
                Library.WriteAtomic(atomicPath, "segundo");
                check(File.ReadAllText(atomicPath) == "segundo",
                    "gravação atômica substitui o arquivo");

                string brokenPath = Path.Combine(tempDir, "flags.json");
                File.WriteAllText(brokenPath, "{ quebrado");
                List<FlagSeed> brokenLoad = Library.LoadSetDetailed(brokenPath);
                string[] preserved = Directory.GetFiles(tempDir, "flags.json.broken-*");
                check(brokenLoad.Count == 0 && preserved.Length == 1 &&
                      !File.Exists(brokenPath),
                    "conjunto corrompido é preservado, não apagado");

                string emptyOffsets = Path.Combine(tempDir, "offsets.json");
                File.WriteAllText(emptyOffsets, "{}");
                Catalog fallback = Catalog.Load(emptyOffsets);
                check(fallback.Flags.Count > 15000 && fallback.LoadWarning.Length > 0,
                    "offsets externo vazio cai no embutido");

                string memoryPath = Path.Combine(tempDir, "memory-flags.json");
                List<MemoryAppliedFlag> memoryFirst = new List<MemoryAppliedFlag>();
                MemoryAppliedFlag memA = new MemoryAppliedFlag();
                memA.Name = "DFIntTaskSchedulerTargetFps";
                memA.Value = "0";
                memA.Changed = true;
                MemoryAppliedFlag memB = new MemoryAppliedFlag();
                memB.Name = "FFlagDebugSkyGray";
                memB.Value = "true";
                memoryFirst.Add(memA);
                memoryFirst.Add(memB);
                DateTime memWhen = new DateTime(2026, 12, 16, 12, 30, 45);
                MemoryFlagStore.Record(memoryFirst, memWhen, "1234", memoryPath);
                List<MemoryFlagRecord> memLoaded = MemoryFlagStore.Load(memoryPath);
                check(memLoaded.Count == 2 &&
                      memLoaded[0].Name == "DFIntTaskSchedulerTargetFps" &&
                      memLoaded[0].Stamp == "16/12/2026 12:30:45" &&
                      memLoaded[1].Name == "FFlagDebugSkyGray" &&
                      memLoaded[1].Value == "true",
                    "memória: histórico grava flags com data e hora");

                List<MemoryAppliedFlag> memorySecond = new List<MemoryAppliedFlag>();
                MemoryAppliedFlag memChanged = new MemoryAppliedFlag();
                memChanged.Name = "FFlagDebugSkyGray";
                memChanged.Value = "false";
                memChanged.Changed = true;
                memorySecond.Add(memChanged);
                DateTime memWhen2 = new DateTime(2026, 12, 16, 12, 35, 45);
                MemoryFlagStore.Record(memorySecond, memWhen2, "5678", memoryPath);
                List<MemoryFlagRecord> memUpdated = MemoryFlagStore.Load(memoryPath);
                check(memUpdated.Count == 2 &&
                      memUpdated[0].Name == "FFlagDebugSkyGray" &&
                      memUpdated[0].Value == "false" &&
                      memUpdated[0].Stamp == "16/12/2026 12:35:45" &&
                      memUpdated[1].Name == "DFIntTaskSchedulerTargetFps" &&
                      memUpdated[1].Stamp == "16/12/2026 12:30:45",
                    "memória: histórico atualiza só a flag reaplicada");

                string memoryExportText = MemoryFlagStore.ToText(memUpdated,
                    new DateTime(2026, 12, 16, 12, 40, 0));
                check(memoryExportText.IndexOf("Total: 2 flags", StringComparison.Ordinal) >= 0 &&
                      memoryExportText.IndexOf("FFlagDebugSkyGray", StringComparison.Ordinal) >= 0 &&
                      memoryExportText.IndexOf("DFIntTaskSchedulerTargetFps", StringComparison.Ordinal) >= 0 &&
                      memoryExportText.IndexOf("16/12/2026 12:35:45", StringComparison.Ordinal) >= 0 &&
                      memoryExportText.IndexOf("false", StringComparison.Ordinal) >= 0,
                    "memória: exportação em texto inclui data, flag e valor");

                string memoryExportPath = Path.Combine(tempDir, "memory-export.json");
                Library.WriteAtomic(memoryExportPath, MemoryFlagStore.Serialize(memUpdated));
                List<MemoryFlagRecord> memoryExportReloaded =
                    MemoryFlagStore.Load(memoryExportPath);
                check(memoryExportReloaded.Count == 2 &&
                      memoryExportReloaded[0].Name == "FFlagDebugSkyGray" &&
                      memoryExportReloaded[0].Value == "false" &&
                      memoryExportReloaded[0].Stamp == "16/12/2026 12:35:45" &&
                      memoryExportReloaded[1].Name == "DFIntTaskSchedulerTargetFps" &&
                      memoryExportReloaded[1].Value == "0",
                    "memória: exportação JSON recarrega igual ao histórico");

                string settingsPath = Path.Combine(tempDir, "settings.json");
                File.WriteAllText(settingsPath,
                    "{\"optimize\":true,\"textureQuality\":2,\"textureNoGrass\":true,\"textureGraySky\":true}");
                Settings legacySettings = Settings.Load(settingsPath);
                legacySettings.Save(settingsPath);
                string legacySaved = File.ReadAllText(settingsPath);
                check(legacySettings.Optimize &&
                      new AppState(catalog, legacySettings, false).Payload().Count == 0 &&
                      legacySaved.IndexOf("textureQuality", StringComparison.Ordinal) < 0 &&
                      legacySaved.IndexOf("textureNoGrass", StringComparison.Ordinal) < 0 &&
                      legacySaved.IndexOf("textureGraySky", StringComparison.Ordinal) < 0,
                    "configuracoes: optimize persiste, não adiciona flags e chaves antigas de textura somem ao salvar");
            }
            finally
            {
                try { Directory.Delete(tempDir, true); }
                catch (Exception) { }
            }

            List<ClientTarget> targets = ClientSettings.Discover();
            check(targets.Count > 0, "alvos: " + targets.Count + " ClientAppSettings");
            check(RobloxClient.Installs().Count > 0, "instalação do Roblox encontrada");
            check(RobloxClient.Newest() != null, "versão mais nova resolvida");

            string oldRobloxRoot = Environment.GetEnvironmentVariable("BRSTRAP_ROBLOX_ROOT");
            string oldMachineRoot = Environment.GetEnvironmentVariable("BRSTRAP_ROBLOX_MACHINE_ROOT");
            string oldPreferred = RobloxClient.Preferred;
            string rootsDir = Path.Combine(Path.GetTempPath(),
                "brstrap-roots-" + Guid.NewGuid().ToString("N"));
            try
            {
                string localRoot = Path.Combine(rootsDir, "local");
                string machineRoot = Path.Combine(rootsDir, "machine");
                string[] localVersions = { "version-aaaaaaaaaaaaaaaa", "version-bbbbbbbbbbbbbbbb" };
                string[] machineVersions = { "version-bbbbbbbbbbbbbbbb", "version-cccccccccccccccc" };
                for (int i = 0; i < localVersions.Length; i++)
                {
                    string dir = Path.Combine(localRoot, "Versions", localVersions[i]);
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "RobloxPlayerBeta.exe"), "stub");
                    File.WriteAllText(Path.Combine(dir, RobloxClient.UpdaterFileName), "updater");
                }
                for (int i = 0; i < machineVersions.Length; i++)
                {
                    string dir = Path.Combine(machineRoot, "Versions", machineVersions[i]);
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "RobloxPlayerBeta.exe"), "stub");
                    File.WriteAllText(Path.Combine(dir, RobloxClient.UpdaterFileName), "updater");
                }

                Environment.SetEnvironmentVariable("BRSTRAP_ROBLOX_ROOT", localRoot);
                Environment.SetEnvironmentVariable("BRSTRAP_ROBLOX_MACHINE_ROOT", machineRoot);
                RobloxClient.SetPreferred("version-aaaaaaaaaaaaaaaa");
                List<string> guardErrors = new List<string>();
                int blockedUpdaters = RobloxClient.BlockAutoUpdates(guardErrors);
                string parkedA = Path.Combine(localRoot, "Versions", localVersions[0],
                    RobloxClient.ParkedUpdaterFileName);
                string parkedB = Path.Combine(localRoot, "Versions", localVersions[1],
                    RobloxClient.ParkedUpdaterFileName);
                string machineCUpdater = Path.Combine(machineRoot, "Versions", "version-cccccccccccccccc",
                    RobloxClient.UpdaterFileName);
                string machineCParked = Path.Combine(machineRoot, "Versions", "version-cccccccccccccccc",
                    RobloxClient.ParkedUpdaterFileName);
                bool elevatedTests = ClientSettings.IsElevated();
                check(guardErrors.Count == 0 && File.Exists(parkedA) && File.Exists(parkedB) &&
                      !File.Exists(Path.Combine(localRoot, "Versions", localVersions[0], RobloxClient.UpdaterFileName)) &&
                      !File.Exists(Path.Combine(localRoot, "Versions", localVersions[1], RobloxClient.UpdaterFileName)) &&
                      (elevatedTests ? File.Exists(machineCParked) && !File.Exists(machineCUpdater)
                                     : File.Exists(machineCUpdater)) &&
                      blockedUpdaters == (elevatedTests ? 4 : 2),
                    "atualizações: instalador do Roblox estacionado no build local (e por máquina se elevado)");
                check(RobloxClient.BlockAutoUpdates(null) == 0,
                    "atualizações: bloquear de novo não mexe no que já está estacionado");
                RobloxClient.SetPreferred(string.Empty);

                List<ClientInstall> both = RobloxClient.Installs();
                bool machineFound = false;
                bool localWonDuplicate = false;
                for (int i = 0; i < both.Count; i++)
                {
                    if (string.Equals(both[i].Name, "version-cccccccccccccccc", StringComparison.OrdinalIgnoreCase))
                        machineFound = both[i].Folder.StartsWith(machineRoot, StringComparison.OrdinalIgnoreCase);
                    if (string.Equals(both[i].Name, "version-bbbbbbbbbbbbbbbb", StringComparison.OrdinalIgnoreCase))
                        localWonDuplicate = both[i].Folder.StartsWith(localRoot, StringComparison.OrdinalIgnoreCase);
                }
                check(both.Count == 3 && machineFound && localWonDuplicate,
                    "versões: instalação por usuário e por máquina detectadas sem duplicar");
                check(RobloxClient.IsInstalled("cccccccccccccccc") &&
                      !RobloxClient.IsInstalled("dddddddddddddddd"),
                    "versões: IsInstalled cobre Program Files");
                RobloxClient.SetPreferred("version-cccccccccccccccc");
                ClientInstall chosen = RobloxClient.Newest();
                check(chosen != null && chosen.Name == "version-cccccccccccccccc" &&
                      chosen.Folder.StartsWith(machineRoot, StringComparison.OrdinalIgnoreCase),
                    "versões: versão preferida em Program Files vira a ativa");
                check(ClientSettings.ActiveBuildIsPerMachine(),
                    "alvos: build ativo em Program Files é reconhecido");
                RobloxClient.SetPreferred("version-aaaaaaaaaaaaaaaa");
                check(!ClientSettings.ActiveBuildIsPerMachine(),
                    "alvos: build local não é confundido com Program Files");
                RobloxClient.SetPreferred("version-cccccccccccccccc");
                check(AppState.AcceptBuildCache("version-bbbbbbbbbbbbbbbb", "version-cccccccccccccccc") &&
                      AppState.AcceptBuildCache("version-cccccccccccccccc", "version-cccccccccccccccc") &&
                      !AppState.AcceptBuildCache("version-dddddddddddddddd", "version-cccccccccccccccc"),
                    "offsets: cache de build instalado (auto-atualizado) entra no catálogo");

                string localWithoutSettings = Path.Combine(localRoot, "Versions",
                    "version-aaaaaaaaaaaaaaaa", "ClientSettings", "ClientAppSettings.json");
                string machineWithSettings = Path.Combine(machineRoot, "Versions",
                    "version-cccccccccccccccc", "ClientSettings", "ClientAppSettings.json");
                List<ClientTarget> fakeTargets = ClientSettings.Discover();
                bool localBuildTargeted = false;
                for (int i = 0; i < fakeTargets.Count; i++)
                    if (string.Equals(fakeTargets[i].Path, localWithoutSettings,
                            StringComparison.OrdinalIgnoreCase))
                        localBuildTargeted = true;
                check(localBuildTargeted,
                    "alvos: build por usuário sem ClientSettings também recebe flags");

                string backupLocalTarget = Path.Combine(localRoot, "Versions",
                    "version-aaaaaaaaaaaaaaaa", "ClientSettings", "ClientAppSettings.json");
                string backupMachineTarget = Path.Combine(machineRoot, "Versions",
                    "version-cccccccccccccccc", "ClientSettings", "ClientAppSettings.json");
                Directory.CreateDirectory(Path.GetDirectoryName(backupLocalTarget));
                Directory.CreateDirectory(Path.GetDirectoryName(backupMachineTarget));
                File.WriteAllText(backupLocalTarget, "{\"DFIntBackupTest\": 1}");
                File.WriteAllText(backupMachineTarget, "{\"FFlagBackupTest\": true}");
                List<string> backupSaveErrors;
                int backupFoldersBefore = Directory.Exists(ClientSettings.BackupDir)
                    ? Directory.GetDirectories(ClientSettings.BackupDir).Length : 0;
                string savedBackup = ClientSettings.SaveBackup(out backupSaveErrors);
                int backupFoldersAfter = Directory.Exists(ClientSettings.BackupDir)
                    ? Directory.GetDirectories(ClientSettings.BackupDir).Length : 0;
                bool savedManifestOk = false;
                bool savedCopyOk = false;
                bool savedMachineOk = !ClientSettings.IsElevated();
                if (savedBackup.Length > 0 && backupSaveErrors.Count == 0 &&
                    File.Exists(Path.Combine(savedBackup, "manifest.json")))
                {
                    JObj savedManifest = Json.ParseObject(File.ReadAllText(
                        Path.Combine(savedBackup, "manifest.json")));
                    List<object> savedFiles = savedManifest["files"] as List<object>;
                    if (savedFiles != null)
                    {
                        for (int i = 0; i < savedFiles.Count; i++)
                        {
                            JObj item = savedFiles[i] as JObj;
                            if (item == null) continue;
                            string target = item["target"] as string;
                            string copy = item["backup"] as string;
                            if (copy == null) continue;
                            string copyPath = Path.Combine(savedBackup, copy);
                            if (string.Equals(target, backupLocalTarget,
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                savedManifestOk = true;
                                if (File.Exists(copyPath) &&
                                    File.ReadAllText(copyPath).IndexOf("DFIntBackupTest",
                                        StringComparison.Ordinal) >= 0)
                                    savedCopyOk = true;
                            }
                            if (string.Equals(target, backupMachineTarget,
                                    StringComparison.OrdinalIgnoreCase) &&
                                File.Exists(copyPath) &&
                                File.ReadAllText(copyPath).IndexOf("FFlagBackupTest",
                                    StringComparison.Ordinal) >= 0)
                                savedMachineOk = true;
                        }
                    }
                }
                check(savedBackup.Length > 0 && backupSaveErrors.Count == 0 &&
                      backupFoldersAfter == backupFoldersBefore + 1 &&
                      savedManifestOk && savedCopyOk && savedMachineOk,
                    "backups: salvar agora copia os alvos com manifesto");

                File.WriteAllText(backupLocalTarget, "{}");
                File.WriteAllText(backupMachineTarget, "{}");
                List<string> emptyBackupErrors;
                string emptyBackup = ClientSettings.SaveBackup(out emptyBackupErrors);
                check(emptyBackup.Length == 0 && emptyBackupErrors.Count == 1 &&
                      Directory.GetDirectories(ClientSettings.BackupDir).Length == backupFoldersAfter,
                    "backups: nada é salvo quando os alvos estão vazios");

                byte[] pe = new byte[1024];
                pe[0] = (byte)'M'; pe[1] = (byte)'Z';
                pe[0x3C] = 0x80;
                pe[0x80] = (byte)'P'; pe[0x81] = (byte)'E';
                pe[0x84] = 0x64; pe[0x85] = (byte)0x86; // PE32+ x64
                pe[0x98] = 0x0B; pe[0x99] = 0x02;       // 0x20B
                pe[0xD4] = 0x00; pe[0xD5] = 0x04;       // SizeOfHeaders 1024
                string fakeInstaller = Path.Combine(rootsDir, "fake-installer.exe");
                File.WriteAllBytes(fakeInstaller, pe);
                string htmlInstaller = Path.Combine(rootsDir, "page.exe");
                File.WriteAllText(htmlInstaller, "<html>403 Forbidden</html>");
                string cutInstaller = Path.Combine(rootsDir, "cut.exe");
                byte[] cut = new byte[200];
                Array.Copy(pe, cut, cut.Length);
                File.WriteAllBytes(cutInstaller, cut);
                check(RobloxClient.IsValidExecutable(fakeInstaller) &&
                      !RobloxClient.IsValidExecutable(htmlInstaller) &&
                      !RobloxClient.IsValidExecutable(cutInstaller) &&
                      !RobloxClient.IsValidExecutable(Path.Combine(rootsDir, "sumiu.exe")),
                    "instalação: executável PE validado antes de rodar");

                string gbsPath = Path.Combine(localRoot, "GlobalBasicSettings_13.xml");
                File.WriteAllText(gbsPath,
                    "<roblox><Item class=\"Concrete\"><Properties>" +
                    "<int name=\"FramerateCap\">-1</int>" +
                    "</Properties></Item></roblox>");
                List<string> gbsErrors = new List<string>();
                bool gbsChanged = GlobalSettings.Sync(999999, false, true, gbsErrors);
                bool gbsRestored = GlobalSettings.RestoreOriginal(true, gbsErrors);
                int restoredCap = -777;
                bool gbsReadOk = GlobalSettings.TryReadCapText(File.ReadAllText(gbsPath), out restoredCap);
                check(gbsChanged && gbsRestored &&
                      gbsReadOk && restoredCap == -1,
                    "GlobalBasicSettings: FramerateCap -1 original restaurado (não vira 240) [chg=" + gbsChanged +
                    " rst=" + gbsRestored + " read=" + gbsReadOk + " cap=" + restoredCap +
                    " err=" + string.Join("|", gbsErrors.ToArray()) + " xml=" + File.ReadAllText(gbsPath) + "]");
            }
            finally
            {
                Environment.SetEnvironmentVariable("BRSTRAP_ROBLOX_ROOT", oldRobloxRoot);
                Environment.SetEnvironmentVariable("BRSTRAP_ROBLOX_MACHINE_ROOT", oldMachineRoot);
                RobloxClient.SetPreferred(oldPreferred);
                try { Directory.Delete(rootsDir, true); }
                catch (Exception) { }
            }

            ClientInstall newestInstall = RobloxClient.Newest();
            if (newestInstall != null)
            {
                string scanVersion = System.IO.Path.GetFileName(newestInstall.Folder);
                RvaCache scanCache = new RvaCache();
                scanCache.Version = scanVersion;
                MemoryApplyEngine scanEngine = new MemoryApplyEngine(newestInstall.Exe, scanVersion);
                scanEngine.ScanAll(scanCache, null);

                int shared = 0;
                for (int i = 0; i < catalog.Flags.Count; i++)
                    if (scanCache.Rvas.ContainsKey(catalog.Flags[i].Name)) shared++;

                check(scanCache.Rvas.Count > 1000,
                    "offsets: leitura completa do build (" + scanCache.Rvas.Count + " nomes)");
                check(shared > 1000,
                    "offsets: " + shared + " nomes do catálogo batem com o build");
                check(scanCache.Full, "offsets: leitura completa marca o cache");
            }
            check(VersionCatalog.CompareVersions("0.749.0.1", "0.748.0.9") > 0,
                "versões: comparação numérica");
            check(VersionCatalog.CompareVersions("1.2.3", "1.2.3.0") == 0 &&
                  VersionCatalog.CompareVersions("0.749", "0.749.0.0") == 0 &&
                  VersionCatalog.CompareVersions("v1.2.3", "1.2.3") == 0 &&
                  VersionCatalog.CompareVersions("1.2.3.1", "1.2.3") > 0 &&
                  VersionCatalog.CompareVersions("1.2.3", "1.2.3.1") < 0,
                "versões: zeros à direita e prefixo v normalizados");
            check(VersionCatalog.CompareVersions("1.02.beta", "1.2.beta") == 0 &&
                  VersionCatalog.CompareVersions("1.02.alpha", "1.2.beta") < 0,
                "versões: fallback textual não quebra zeros à esquerda");
            check(RobloxClient.SameVersion("version-AbC123", "abc123") &&
                  !RobloxClient.SameVersion("version-AbC123", "version-other") &&
                  !RobloxClient.SameVersion("", "version-AbC123"),
                "versões: SameVersion ignora prefixo e caixa");
            check(RobloxClient.NormalizeVersion("abc") == "version-abc",
                "versões: prefixo normalizado");
            check(RobloxClient.NormalizeVersion("  VERSION-AbC123  ") == "version-abc123",
                "versões: prefixo e caixa normalizados para o CDN");
            check(RobloxClient.BareVersion("version-abc") == "abc",
                "versões: prefixo removido");
            check(RobloxClient.IsValidVersion("a6be0dc9d0dd480e"),
                "versões: GUID válido");
            check(!RobloxClient.IsValidVersion("version-xyz"),
                "versões: GUID inválido rejeitado");

            check(MemoryEngine.StripPrefix("DFIntTaskSchedulerTargetFps") ==
                  "TaskSchedulerTargetFps", "memoria: prefixo removido");
            check(MemoryEngine.KindFor("FFlagDebug", FlagType.Toggle) == MemKind.Bool,
                "memoria: FFlag -> bool");
            check(MemoryEngine.KindFor("DFIntCap", FlagType.Number) == MemKind.Int,
                "memoria: DFInt -> int");
            check(MemoryEngine.KindFor("FDoubleThing", FlagType.Number) == MemKind.Double,
                "memoria: FDouble -> double");

            string canonical;
            string error;
            MemoryEngine.TryCanonical(MemKind.Bool, "1", out canonical, out error);
            check(canonical == "true", "memoria: bool 1 -> true");
            MemoryEngine.TryCanonical(MemKind.Int, "240", out canonical, out error);
            check(canonical == "240", "memoria: int 240");
            byte[] packed = MemoryEngine.ToBytes(MemKind.Int, "240");
            check(MemoryEngine.FromBytes(MemKind.Int, packed) == "240", "memoria: bytes int");
            check(MemoryEngine.ToBytes(MemKind.Bool, "true").Length == 1 &&
                  MemoryEngine.ToBytes(MemKind.Int, "240").Length == 4 &&
                  MemoryEngine.ToBytes(MemKind.Double, "1.5").Length == 8,
                "memoria: escrita na largura exata do tipo");
            check(MemoryEngine.FromBytes(MemKind.Bool, new byte[] { 1 }) == "true" &&
                  MemoryEngine.FromBytes(MemKind.Bool, new byte[] { 0 }) == "false",
                "memoria: leitura bool");

            RvaCache aliasCache = new RvaCache();
            aliasCache.Full = true;
            aliasCache.Rvas["TM2SkipMipsForUnstreamable"] = 0x86F0460;
            aliasCache.Rvas["AutomaticDRS"] = 0x8706B28;
            check(MemoryApplyEngine.ResolveTableName("TM2SkipMipsForUnstreamable2", aliasCache, false) ==
                  "TM2SkipMipsForUnstreamable" &&
                  MemoryApplyEngine.ResolveTableName("AutomaticDRS5", aliasCache, false) ==
                  "AutomaticDRS" &&
                  MemoryApplyEngine.ResolveTableName("UnknownFlag", aliasCache, true) == "UnknownFlag",
                "memoria: nomes antigos do pacote caem no flag atual");
            aliasCache.Rvas["TM2SkipMipsForUnstreamable2"] = 0x1111;
            RvaCache emptyCache = new RvaCache();
            emptyCache.Full = false;
            check(MemoryApplyEngine.ResolveTableName("TM2SkipMipsForUnstreamable2", aliasCache, false) ==
                  "TM2SkipMipsForUnstreamable2" &&
                  MemoryApplyEngine.ResolveTableName("AutomaticDRS5", emptyCache, false) == "AutomaticDRS5" &&
                  MemoryApplyEngine.ResolveTableName("AutomaticDRS5", emptyCache, true) == "AutomaticDRS",
                "memoria: nome tipado vence e cache vazio só usa alias com scan");

            check(SystemTweaks.SetGpuHigh(null) == "GpuPreference=2;" &&
                  SystemTweaks.SetGpuHigh("GpuPreference=1;") == "GpuPreference=2;" &&
                  SystemTweaks.SetGpuHigh("SwapEffectUpgradeEnable=1;") ==
                      "SwapEffectUpgradeEnable=1;GpuPreference=2;",
                "desempenho: preferencia de GPU dedicada preserva outras chaves");

            check(SystemTweaks.IsHighPerformancePlanName(
                      "6032700f-4e44-45c3-9389-38d70f38f9ac", "Ultimate Performance") &&
                  SystemTweaks.IsHighPerformancePlanName("x", "Plano de desempenho m\u00E1ximo") &&
                  SystemTweaks.IsHighPerformancePlanName(
                      "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "") &&
                  !SystemTweaks.IsHighPerformancePlanName(
                      "381b4222-f694-41f0-9685-ff5bb260df2e", "Equilibrado") &&
                  !SystemTweaks.IsHighPerformancePlanName(
                      "a1841308-3541-4fab-bc81-f71556f20b4a", "Economia de energia"),
                "desempenho: plano de energia de alto desempenho reconhecido");

            check(PerformanceDisplay.CoversMonitor(0, 0, 1920, 1080, 0, 0, 1920, 1080) &&
                  PerformanceDisplay.CoversMonitor(-8, -8, 1928, 1088, 0, 0, 1920, 1080) &&
                  PerformanceDisplay.CoversMonitor(0, 0, 800, 600, 0, 0, 800, 600) &&
                  !PerformanceDisplay.CoversMonitor(0, 0, 1936, 1056, 0, 0, 1920, 1080) &&
                  !PerformanceDisplay.CoversMonitor(0, 0, 1280, 720, 0, 0, 1920, 1080) &&
                  !PerformanceDisplay.CoversMonitor(0, 0, 800, 600, 0, 0, 1920, 1080) &&
                  !PerformanceDisplay.CoversMonitor(0, 0, 0, 0, 0, 0, 0, 0),
                "desempenho: upscale so ativa com a janela do Roblox cobrindo o monitor");

            int lowX, lowY, lowW, lowH;
            bool lowFullHd = PerformanceDisplay.TryGetLowResRect(0, 0, 1920, 1080,
                out lowX, out lowY, out lowW, out lowH);
            check(lowFullHd && lowW == 960 && lowH == 540 && lowX == 480 && lowY == 270,
                "desempenho: janela Roblox em baixa resolucao 1920x1080 -> 960x540 centralizada");
            bool lowQuadHd = PerformanceDisplay.TryGetLowResRect(0, 0, 2560, 1440,
                out lowX, out lowY, out lowW, out lowH);
            check(lowQuadHd && lowW == 1280 && lowH == 720 && lowX == 640 && lowY == 360,
                "desempenho: janela Roblox em baixa resolucao 2560x1440 -> 1280x720");
            bool lowUhd = PerformanceDisplay.TryGetLowResRect(0, 0, 3840, 2160,
                out lowX, out lowY, out lowW, out lowH);
            check(lowUhd && lowW == 1280 && lowH == 720 && lowX == 1280 && lowY == 720,
                "desempenho: janela Roblox em baixa resolucao 4K limitada a 1280x720");
            bool lowLeft = PerformanceDisplay.TryGetLowResRect(-1920, 0, 0, 1080,
                out lowX, out lowY, out lowW, out lowH);
            check(lowLeft && lowW == 960 && lowH == 540 && lowX == -1440 && lowY == 270,
                "desempenho: janela Roblox em baixa resolucao respeita monitor a esquerda");
            bool lowOdd = PerformanceDisplay.TryGetLowResRect(0, 0, 1366, 768,
                out lowX, out lowY, out lowW, out lowH);
            check(lowOdd && lowW == 682 && lowH == 384 - 2 && (lowW % 2) == 0 && (lowH % 2) == 0 &&
                  lowX == (1366 - lowW) / 2,
                "desempenho: janela Roblox em baixa resolucao usa dimensoes pares");
            bool lowTiny = PerformanceDisplay.TryGetLowResRect(0, 0, 1024, 768,
                out lowX, out lowY, out lowW, out lowH);
            check(!lowTiny && lowW == 0 && lowH == 0,
                "desempenho: monitor pequeno cai para tela cheia sem janela minuscula");

            int pickW, pickH;
            bool pick720 = PerformanceDisplay.TryGetLowResRectForKey(0, 0, 1920, 1080,
                "1280x720", out lowX, out lowY, out pickW, out pickH);
            check(pick720 && pickW == 1280 && pickH == 720 && lowX == 320 && lowY == 180,
                "desempenho: resolução escolhida 1280x720 centralizada no monitor");
            int pick540X, pick540Y, pick540W, pick540H;
            bool pick540 = PerformanceDisplay.TryGetLowResRectForKey(0, 0, 1920, 1080,
                "960x540", out pick540X, out pick540Y, out pick540W, out pick540H);
            int pick450X, pick450Y, pick450W, pick450H;
            bool pick450 = PerformanceDisplay.TryGetLowResRectForKey(0, 0, 1920, 1080,
                "800x450", out pick450X, out pick450Y, out pick450W, out pick450H);
            check(pick540 && pick540W == 960 && pick540H == 540 &&
                  pick540X == 480 && pick540Y == 270 &&
                  pick450 && pick450W == 800 && pick450H == 450 &&
                  pick450X == 560 && pick450Y == 315,
                "desempenho: resoluções 960x540 e 800x450 escolhidas funcionam");
            int pickFullX, pickFullY, pickFullW, pickFullH;
            bool pickFull = PerformanceDisplay.TryGetLowResRectForKey(0, 0, 1920, 1080,
                "1920x1080", out pickFullX, out pickFullY, out pickFullW, out pickFullH);
            int pickBigX, pickBigY, pickBigW, pickBigH;
            bool pickTooBig = PerformanceDisplay.TryGetLowResRectForKey(0, 0, 1920, 1080,
                "2560x1440", out pickBigX, out pickBigY, out pickBigW, out pickBigH);
            check(pickFull && pickFullW == 1920 && pickFullH == 1080 &&
                  pickFullX == 0 && pickFullY == 0 && !pickTooBig &&
                  pickBigW == 0 && pickBigH == 0,
                "desempenho: resolução 1920x1080 cabe; maior que o monitor é rejeitada");
            int pickOddX, pickOddY, pickOddW, pickOddH;
            bool pickOdd = PerformanceDisplay.TryGetLowResRectForKey(0, 0, 1920, 1080,
                "961x540", out pickOddX, out pickOddY, out pickOddW, out pickOddH);
            int pickAutoX, pickAutoY, pickAutoW, pickAutoH;
            bool pickAuto = PerformanceDisplay.TryGetLowResRectForKey(0, 0, 1920, 1080,
                "auto", out pickAutoX, out pickAutoY, out pickAutoW, out pickAutoH);
            check(!pickOdd && pickOddW == 0 && pickOddH == 0 &&
                  pickAuto && pickAutoW == 960 && pickAutoH == 540 &&
                  PerformanceDisplay.NormalizeResolution("960X540") == "960x540" &&
                  PerformanceDisplay.NormalizeResolution("1920x1080") == "1920x1080" &&
                  PerformanceDisplay.NormalizeResolution("lixo") == "auto" &&
                  PerformanceDisplay.NormalizeResolution("") == "auto",
                "desempenho: resolução inválida é rejeitada e normalizada; auto mantém 960x540");

            int coveredNext;
            check(PerformanceDisplay.ResolveCoveredWindow(
                      PerformanceDisplay.WindowStateFullscreen, true, out coveredNext) &&
                  coveredNext == PerformanceDisplay.WindowStateFullscreen,
                "desempenho: ligar baixa resolucao converte a tela cheia sem bordas do modo");
            int mapX, mapY;
            PerformanceDisplay.GetSourceOrigin(100, 200, 960, 540, 0, 0, 1920, 1080, out mapX, out mapY);
            int centerX, centerY;
            PerformanceDisplay.GetSourceOrigin(960, 540, 960, 540, 0, 0, 1920, 1080, out centerX, out centerY);
            int startX, startY;
            PerformanceDisplay.GetSourceOrigin(-50, -50, 960, 540, 0, 0, 1920, 1080, out startX, out startY);
            check(mapX == 50 && mapY == 100 && centerX == 480 && centerY == 270 &&
                  startX == 0 && startY == 0,
                "desempenho: janela de baixa resolucao segue o cursor para o jogo receber o mouse direto");

            int map4kX, map4kY;
            PerformanceDisplay.GetSourceOrigin(3839, 2159, 1280, 720, 0, 0, 3840, 2160, out map4kX, out map4kY);
            int overX, overY;
            PerformanceDisplay.GetSourceOrigin(99999, 99999, 1280, 720, 0, 0, 3840, 2160, out overX, out overY);
            check(map4kX == 2560 && map4kY == 1440 && overX == 2560 && overY == 1440,
                "desempenho: janela de baixa resolucao 4K segue o cursor sem sair do monitor");

            int leftX, leftY;
            PerformanceDisplay.GetSourceOrigin(-100, 200, 960, 540, -1920, 0, 0, 1080, out leftX, out leftY);
            check(leftX == -1010 && leftY == 100,
                "desempenho: janela de baixa resolucao segue o cursor em monitor a esquerda");

            bool lowResF11 = !PerformanceDisplay.ResolveCoveredWindow(
                PerformanceDisplay.WindowStateLowRes, true, out coveredNext);
            int userFull = coveredNext;
            int userFullNext;
            bool userFullStays = !PerformanceDisplay.ResolveCoveredWindow(
                userFull, true, out userFullNext) &&
                userFullNext == PerformanceDisplay.WindowStateUserFullscreen;
            check(lowResF11 &&
                  userFull == PerformanceDisplay.WindowStateUserFullscreen &&
                  userFullStays,
                "desempenho: F11 do jogador na janela de baixa resolucao e respeitado");
            int fullOffNext;
            check(!PerformanceDisplay.ResolveCoveredWindow(
                      PerformanceDisplay.WindowStateFullscreen, false, out fullOffNext) &&
                  fullOffNext == PerformanceDisplay.WindowStateFullscreen,
                "desempenho: com baixa resolucao desligada a tela cheia sem bordas fica como esta");

            // External always-on-top overlays (Discord, etc.) over the low-res
            // area: full overlay glued to the small window, monitor-sized
            // overlay, widget-only overlays and the taskbar.
            int ovFullWindow = PerformanceDisplay.OverlapPercent(100, 100, 900, 550, 100, 100, 900, 550);
            int ovMonitor = PerformanceDisplay.OverlapPercent(0, 0, 1920, 1080, 560, 315, 1360, 765);
            int ovHalf = PerformanceDisplay.OverlapPercent(560, 315, 960, 765, 560, 315, 1360, 765);
            int ovQuarter = PerformanceDisplay.OverlapPercent(560, 315, 960, 540, 560, 315, 1360, 765);
            int ovWidgetCorner = PerformanceDisplay.OverlapPercent(560, 315, 760, 415, 560, 315, 1360, 765);
            int ovWidgetOutside = PerformanceDisplay.OverlapPercent(0, 0, 400, 200, 560, 315, 1360, 765);
            int ovTaskbar = PerformanceDisplay.OverlapPercent(0, 1040, 1920, 1080, 560, 315, 1360, 765);
            int ov4k = PerformanceDisplay.OverlapPercent(1000, 500, 3000, 1700, 1280, 720, 2560, 1440);
            int ovEmpty = PerformanceDisplay.OverlapPercent(0, 0, 0, 0, 560, 315, 1360, 765);
            int ovContained = PerformanceDisplay.OverlapPercent(600, 350, 700, 450, 560, 315, 1360, 765);
            check(ovFullWindow == 100 && ovMonitor == 100 && ov4k == 100 &&
                  ovHalf == 50 && ovQuarter == 25 && ovWidgetCorner == 5 &&
                  ovWidgetOutside == 0 && ovTaskbar == 0 && ovEmpty == 0 &&
                  ovContained == 2 &&
                  PerformanceDisplay.IsForeignCoverEnough(ovFullWindow) &&
                  PerformanceDisplay.IsForeignCoverEnough(ovMonitor) &&
                  PerformanceDisplay.IsForeignCoverEnough(ovHalf) &&
                  PerformanceDisplay.IsForeignCoverEnough(ovQuarter) &&
                  !PerformanceDisplay.IsForeignCoverEnough(24) &&
                  PerformanceDisplay.IsForeignCoverEnough(25) &&
                  !PerformanceDisplay.IsForeignCoverEnough(ovWidgetCorner) &&
                  !PerformanceDisplay.IsForeignCoverEnough(ovWidgetOutside) &&
                  !PerformanceDisplay.IsForeignCoverEnough(ovTaskbar) &&
                  !PerformanceDisplay.IsForeignCoverEnough(ovEmpty) &&
                  !PerformanceDisplay.IsForeignCoverEnough(ovContained),
                "desempenho: overlay externo no topo (Discord) pausa a baixa resolucao; widget pequeno e barra de tarefas nao");

            // Real Win32 check of the detector: an offscreen topmost "overlay"
            // window glued to an offscreen "game" window. ownPid = 0 plays the
            // role of another process, since both test windows belong to this
            // selftest process.
            IntPtr fakeGame = CreateWindowEx(0, "STATIC", "BRStrapSelfTestGame",
                unchecked((int)0x90000000), -4200, -4200, 800, 450,
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            IntPtr fakeOverlay = CreateWindowEx(0x00000008 | 0x00000080 | 0x08000000,
                "STATIC", "BRStrapSelfTestOverlay", unchecked((int)0x90000000),
                -4200, -4200, 800, 450, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            bool realOverlayWin32 = false;
            try
            {
                if (fakeGame != IntPtr.Zero && fakeOverlay != IntPtr.Zero)
                {
                    IntPtr hit = PerformanceDisplay.FindForeignOverlayAbove(
                        fakeGame, 0, -4200, -4200, -3400, -3750, 0);
                    MoveWindow(fakeOverlay, -4600, -4200, 800, 450, false);
                    IntPtr half = PerformanceDisplay.FindForeignOverlayAbove(
                        fakeGame, 0, -4200, -4200, -3400, -3750, 0);
                    MoveWindow(fakeOverlay, -5200, -4200, 800, 450, false);
                    IntPtr miss = PerformanceDisplay.FindForeignOverlayAbove(
                        fakeGame, 0, -4200, -4200, -3400, -3750, 0);
                    MoveWindow(fakeOverlay, -4200, -4200, 800, 90, false);
                    IntPtr tiny = PerformanceDisplay.FindForeignOverlayAbove(
                        fakeGame, 0, -4200, -4200, -3400, -3750, 0);
                    IntPtr self = PerformanceDisplay.FindForeignOverlayAbove(
                        fakeGame, (uint)System.Diagnostics.Process.GetCurrentProcess().Id,
                        -4200, -4200, -3400, -3750, 0);
                    realOverlayWin32 = hit == fakeOverlay && half == fakeOverlay &&
                        miss == IntPtr.Zero && tiny == IntPtr.Zero && self == IntPtr.Zero;
                }
            }
            finally
            {
                if (fakeOverlay != IntPtr.Zero) DestroyWindow(fakeOverlay);
                if (fakeGame != IntPtr.Zero) DestroyWindow(fakeGame);
            }
            check(realOverlayWin32,
                "desempenho: detector Win32 acha overlay topmost externo cobrindo o jogo e ignora fora da area, faixa fina e o proprio processo");

            PeImage selfPe = new PeImage(
                System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName);
            check(selfPe.Find(".text") != null && selfPe.Sections.Count >= 2,
                "memoria: PE .text + " + selfPe.Sections.Count + " secoes");

            Color hsv = ColorPickerDialog.HsvToColor(0, 1, 1);
            check(hsv == Color.FromRgb(255, 0, 0), "cor: HSV vermelho");
            hsv = ColorPickerDialog.HsvToColor(180, 1, 1);
            check(hsv == Color.FromRgb(0, 255, 255), "cor: HSV ciano");

            double hue, saturation, value;
            ColorPickerDialog.ColorToHsv(Color.FromRgb(0, 128, 255),
                out hue, out saturation, out value);
            check(ColorPickerDialog.HsvToColor(hue, saturation, value) ==
                Color.FromRgb(0, 128, 255), "cor: RGB <-> HSV");

            // Assistant: local knowledge, catalog search and live diagnostics.
            AssistantEngine assistant = new AssistantEngine(
                new AppState(catalog, Settings.Load(), false));
            string known = assistant.AnswerLocal("o que faz DFIntDebugFRMQualityLevelOverride?");
            check(known.IndexOf("Sobrescreve o", StringComparison.Ordinal) >= 0 &&
                  known.IndexOf("Catálogo: encontrada", StringComparison.Ordinal) >= 0,
                "ia: explica flag conhecida");
            string unknown = assistant.AnswerLocal("FFlagNaoExisteXYZ");
            check(unknown.IndexOf("não está no offsets.json", StringComparison.Ordinal) >= 0,
                "ia: flag fora do catálogo");
            string capAnswer = assistant.AnswerLocal("o framecap não mudou");
            check(capAnswer.IndexOf("Framecap no BRstrap", StringComparison.Ordinal) >= 0,
                "ia: fluxo de framecap");
            string applyIssueAnswer = assistant.AnswerLocal("minhas flags nao aplicam");
            check(applyIssueAnswer.IndexOf("Por que as flags", StringComparison.Ordinal) >= 0,
                "ia: fluxo de aplicacao");
            string searchAnswer = assistant.AnswerLocal("quais flags de sombra existem?");
            check(searchAnswer.IndexOf("Encontrei", StringComparison.Ordinal) >= 0 &&
                  searchAnswer.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0,
                "ia: busca no catálogo");
            string diagAnswer = assistant.AnswerLocal("diagnóstico completo");
            check(diagAnswer.IndexOf("Diagnóstico do BRstrap", StringComparison.Ordinal) >= 0 &&
                  diagAnswer.IndexOf("Offsets:", StringComparison.Ordinal) >= 0,
                "ia: diagnóstico ao vivo");
            string prefixAnswer = assistant.AnswerLocal("o que significa DFInt?");
            check(prefixAnswer.IndexOf("Prefixos e tipos", StringComparison.Ordinal) >= 0 &&
                  prefixAnswer.IndexOf("DFInt", StringComparison.Ordinal) >= 0,
                "ia: explica prefixos e tipos");
            string chatty = assistant.AnswerLocal("quais flags de sombra existem?");
            check(chatty.IndexOf("Encontrei", StringComparison.Ordinal) >= 0,
                "ia: pergunta com a palavra flags não vira Modo Desempenho");
            string texAnswer = assistant.AnswerLocal("como funciona a aba de texturas?");
            check(texAnswer.IndexOf("aba Texturas foi removida", StringComparison.Ordinal) >= 0 &&
                  texAnswer.IndexOf("Modo Desempenho", StringComparison.Ordinal) >= 0 &&
                  texAnswer.IndexOf("allowlist", StringComparison.Ordinal) >= 0 &&
                  texAnswer.IndexOf("cor do terreno", StringComparison.Ordinal) >= 0,
                "ia: informa que a aba Texturas foi removida");
            string upscaleAnswer = assistant.AnswerLocal("upscale aumenta o fps?");
            check(upscaleAnswer.IndexOf("Modo Desempenho", StringComparison.Ordinal) >= 0 &&
                  upscaleAnswer.IndexOf("allowlist", StringComparison.OrdinalIgnoreCase) >= 0 &&
                  upscaleAnswer.IndexOf("unscale", StringComparison.OrdinalIgnoreCase) >= 0 &&
                  upscaleAnswer.IndexOf("1280 px", StringComparison.Ordinal) >= 0,
                "ia: explica limite de upscale e Modo Desempenho");
            string backupAnswer = assistant.AnswerLocal("como funciona o backup?");
            check(backupAnswer.IndexOf("não restaura backups", StringComparison.Ordinal) >= 0 &&
                  backupAnswer.IndexOf("Restaurar último backup", StringComparison.Ordinal) < 0,
                "ia: backup só salva, sem restaurar pela interface");
            string soundAnswer = assistant.AnswerLocal("quais flags de som existem?");
            check(soundAnswer.IndexOf("para \"Sound\"", StringComparison.Ordinal) >= 0 &&
                  soundAnswer.IndexOf("Shadow", StringComparison.Ordinal) < 0,
                "ia: busca de som não colide com sombra");
            string lightAnswer = assistant.AnswerLocal("quais flags de luz existem?");
            check(lightAnswer.IndexOf("para \"Light\"", StringComparison.Ordinal) >= 0 &&
                  lightAnswer.IndexOf("Highlight", StringComparison.OrdinalIgnoreCase) < 0 &&
                  lightAnswer.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) < 0,
                "ia: busca de luz ignora Highlight/Flight");
            string englishAnswer = assistant.AnswerLocal("quality flags");
            check(englishAnswer.IndexOf("para \"Quality\"", StringComparison.Ordinal) >= 0,
                "ia: busca aceita tópico em inglês");
            string typoAnswer = assistant.AnswerLocal("o que faz DebugFRMQualityLevelOveride?");
            check(typoAnswer.IndexOf("Pela grafia", StringComparison.Ordinal) >= 0 &&
                  typoAnswer.IndexOf("DebugFRMQualityLevelOverride", StringComparison.Ordinal) >= 0,
                "ia: sugere flag parecida quando há erro de grafia");
            string prefixedTypo = assistant.AnswerLocal("o que faz FFlagDebugFRMQualityLevelOveride?");
            check(prefixedTypo.IndexOf("não está no offsets.json", StringComparison.Ordinal) >= 0 &&
                  prefixedTypo.IndexOf("Talvez seja", StringComparison.Ordinal) >= 0 &&
                  prefixedTypo.IndexOf("DebugFRMQualityLevelOverride", StringComparison.Ordinal) >= 0,
                "ia: flag com prefixo errado também sugere a correta");
            assistant.AnswerLocal("o que faz DFIntDebugFRMQualityLevelOverride?");
            string typeFollow = assistant.AnswerLocal("e o tipo dela?");
            check(typeFollow.IndexOf("Tipo: int", StringComparison.Ordinal) >= 0 &&
                  typeFollow.IndexOf("Significa:", StringComparison.Ordinal) >= 0,
                "ia: follow-up de tipo usa a última flag");
            string valueFollow = assistant.AnswerLocal("qual valor usar?");
            check(valueFollow.IndexOf("Flag: DFIntDebugFRMQualityLevelOverride", StringComparison.Ordinal) >= 0 &&
                  valueFollow.IndexOf("Valor sugerido:", StringComparison.Ordinal) >= 0,
                "ia: follow-up de valor usa a dica da flag");
            assistant.ResetContext();
            string afterReset = assistant.AnswerLocal("e o tipo dela?");
            check(afterReset.IndexOf("Flag:", StringComparison.Ordinal) < 0,
                "ia: reset limpa o contexto de follow-up");
            string installHelp = assistant.AnswerLocal("como instalar o brstrap?");
            check(installHelp.IndexOf("Instalar e atualizar o BRstrap", StringComparison.Ordinal) >= 0 &&
                  installHelp.IndexOf("Programs", StringComparison.Ordinal) >= 0,
                "ia: explica o instalador");
            string autoAnswer = assistant.AnswerLocal("me explica o auto-reapply");
            check(autoAnswer.IndexOf("Auto-reapply e aplicar ao abrir", StringComparison.Ordinal) >= 0 &&
                  autoAnswer.IndexOf("AUTO-REAPPLY", StringComparison.Ordinal) >= 0,
                "ia: explica auto-reapply e aplicar ao abrir");
            string openAnswer = assistant.AnswerLocal("como abrir o roblox pelo brstrap?");
            check(openAnswer.IndexOf("Abrir o Roblox pelo BRstrap", StringComparison.Ordinal) >= 0 &&
                  openAnswer.IndexOf("Abrir Roblox", StringComparison.Ordinal) >= 0,
                "ia: explica como abrir o Roblox pelo BRstrap");
            string uninstallAnswer = assistant.AnswerLocal("como desinstalar o brstrap?");
            check(uninstallAnswer.IndexOf("Desinstalar o BRstrap", StringComparison.Ordinal) >= 0 &&
                  uninstallAnswer.IndexOf("Programs", StringComparison.Ordinal) >= 0,
                "ia: explica como desinstalar");
            string myFlags = assistant.AnswerLocal("minhas flags");
            check(myFlags.IndexOf("Suas flags agora", StringComparison.Ordinal) >= 0 &&
                  myFlags.IndexOf("ativa(s) de", StringComparison.Ordinal) >= 0,
                "ia: mostra o estado das flags salvas");
            check(diagAnswer.IndexOf("Checagens:", StringComparison.Ordinal) >= 0,
                "ia: diagnóstico resume checagens por tom");

            // Language switch: long assistant answers and the diagnostic report
            // must follow Locale without breaking the follow-up/flag logic.
            string languageBefore = Locale.Current;
            try
            {
                Locale.Set(Locale.English);
                string enKnown = assistant.AnswerLocal("what is DFIntDebugFRMQualityLevelOverride?");
                check(enKnown.IndexOf("What it does:", StringComparison.Ordinal) >= 0 &&
                      enKnown.IndexOf("Sobrescreve o", StringComparison.Ordinal) < 0 &&
                      enKnown.IndexOf("Catalog: found", StringComparison.Ordinal) >= 0,
                    "ia: resposta longa em inglês");
                string enDiag = assistant.AnswerLocal("diagnostic");
                check(enDiag.IndexOf("BRstrap diagnostics", StringComparison.Ordinal) >= 0 &&
                      enDiag.IndexOf("Checks:", StringComparison.Ordinal) >= 0 &&
                      enDiag.IndexOf("Diagnóstico do BRstrap", StringComparison.Ordinal) < 0,
                    "ia: diagnóstico em inglês");
                string enCap = assistant.AnswerLocal("framecap");
                check(enCap.IndexOf("Framecap in BRstrap", StringComparison.Ordinal) >= 0 &&
                      enCap.IndexOf("Framecap no BRstrap", StringComparison.Ordinal) < 0,
                    "ia: framecap em inglês");
                string enType = assistant.AnswerLocal("tipo de DFDoubleDebugTeste");
                check(enType.IndexOf("decimal number", StringComparison.Ordinal) >= 0 &&
                      enType.IndexOf("número decimal", StringComparison.Ordinal) < 0,
                    "ia: tipo decimal em inglês");
                Locale.Set(Locale.Spanish);
                string esKnown = assistant.AnswerLocal("que hace DFIntDebugFRMQualityLevelOverride?");
                check(esKnown.IndexOf("Qué hace:", StringComparison.Ordinal) >= 0 &&
                      esKnown.IndexOf("Catálogo: encontrada", StringComparison.Ordinal) >= 0,
                    "ia: resposta longa em espanhol");
                string esDiag = assistant.AnswerLocal("diagnostico");
                check(esDiag.IndexOf("Diagnóstico de BRstrap", StringComparison.Ordinal) >= 0 &&
                      esDiag.IndexOf("Comprobaciones:", StringComparison.Ordinal) >= 0 &&
                      esDiag.IndexOf("Diagnóstico do BRstrap", StringComparison.Ordinal) < 0,
                    "ia: diagnóstico em espanhol");
                string esType = assistant.AnswerLocal("tipo de DFDoubleDebugTeste");
                check(esType.IndexOf("número decimal", StringComparison.Ordinal) >= 0,
                    "ia: tipo decimal em espanhol");
            }
            finally
            {
                Locale.Set(languageBefore);
            }
            // Windows timer resolution refcount: the 1 ms request is held once
            // while Performance Mode sees a game and released exactly once on
            // disable/game close/exit; acquiring twice must not double-release.
            check(!RobloxClient.HighResolutionTimerActive,
                "timer: começa sem pedido de 1 ms ativo");
            bool timerFirst = RobloxClient.SetHighResolutionTimer(true);
            bool timerSecond = RobloxClient.SetHighResolutionTimer(true);
            bool timerStillAfterOne = timerSecond && RobloxClient.HighResolutionTimerActive;
            bool timerReleaseOne = RobloxClient.SetHighResolutionTimer(false);
            bool timerStillAfterReleaseOne = RobloxClient.HighResolutionTimerActive;
            bool timerReleaseTwo = RobloxClient.SetHighResolutionTimer(false);
            bool timerOff = !RobloxClient.HighResolutionTimerActive;
            bool timerExtraRelease = RobloxClient.SetHighResolutionTimer(false);
            check(timerFirst && timerSecond && timerStillAfterOne,
                "timer: pedido de 1 ms acumula referências");
            check(timerReleaseOne && timerStillAfterReleaseOne && timerReleaseTwo && timerOff,
                "timer: 1 ms só é liberado quando a última referência sai");
            check(!timerExtraRelease && !RobloxClient.HighResolutionTimerActive,
                "timer: liberar sem referência não mexe no timer do sistema");

            // Roblox profile card: normalization, public links, settings
            // persistence and the cached lookup must work without network.
            check(RobloxProfile.NormalizeInput("  @Roblox ") == "Roblox",
                "perfil: @usuario normaliza");
            check(RobloxProfile.NormalizeInput("https://www.roblox.com/users/1/profile") == "1",
                "perfil: link por ID vira ID");
            check(RobloxProfile.NormalizeInput("www.roblox.com/users/156/profile") == "156",
                "perfil: link sem https vira ID");
            check(RobloxProfile.NormalizeInput(
                    "https://www.roblox.com/users/profile?username=builderman") == "builderman",
                "perfil: link por nome vira usuário");
            check(RobloxProfile.NormalizeInput("https://example.com/users/1/profile") == string.Empty &&
                  !RobloxProfile.IsValidQuery("https://example.com/users/1/profile"),
                "perfil: link de outro site é recusado");
            check(!RobloxProfile.IsValidQuery("nome inválido!") && !RobloxProfile.IsValidQuery("0"),
                "perfil: entradas inválidas são recusadas");
            check(RobloxProfile.ProfileUrl("1") == "https://www.roblox.com/users/1/profile" &&
                  RobloxProfile.ProfileUrl("@builderman") ==
                      "https://www.roblox.com/users/profile?username=builderman",
                "perfil: URL pública por ID e por nome");

            Settings profileSettings = new Settings();
            profileSettings.RobloxProfileQuery = "https://www.roblox.com/users/156/profile";
            string profileSettingsPath = Path.Combine(ClientSettings.AppDir, "profile-settings-probe.json");
            profileSettings.Save(profileSettingsPath);
            Settings profileReloaded = Settings.Load(profileSettingsPath);
            check(profileReloaded.RobloxProfileQuery == "156",
                "perfil: settings.json guarda e normaliza o perfil");

            Directory.CreateDirectory(ClientSettings.AppDir);
            JObj cachedRoot = new JObj();
            cachedRoot["query"] = "Roblox";
            cachedRoot["fetchedAt"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            JObj cachedAccount = new JObj();
            cachedAccount["id"] = 1L;
            cachedAccount["name"] = "Roblox";
            cachedAccount["displayName"] = "Roblox";
            cachedAccount["hasVerifiedBadge"] = true;
            cachedRoot["account"] = cachedAccount;
            cachedRoot["avatar"] = string.Empty;
            File.WriteAllText(RobloxProfile.CachePath, Json.Write(cachedRoot, true));
            RobloxProfileResult cachedProfile = RobloxProfile.Lookup("@Roblox", false);
            check(cachedProfile.Account != null && cachedProfile.Account.Id == 1 &&
                  cachedProfile.Account.Verified && cachedProfile.FromCache && cachedProfile.Error == null,
                "perfil: cache local evita consulta ao Roblox");

            // Regression: applying a colour after every page template has been
            // sealed used to freeze shared brushes and crash with
            // InvalidOperationException. Build the real window, visit every
            // page, then change both theme colours.
            CheckTheme(catalog, check);

            Report(failures == 0
                ? "SELFTEST OK  " + checks + " checks"
                : "SELFTEST FAILED  " + failures + "/" + checks);

            return failures == 0 ? 0 : 1;
        }

        private static void CheckTheme(Catalog catalog, Action<bool, string> check)
        {
            Application app = Application.Current;
            bool ownsApplication = app == null;
            if (ownsApplication)
            {
                app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            MainWindow window = null;
            try
            {
                window = new MainWindow(catalog, true);
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -20000;
                window.Top = 0;
                window.ShowInTaskbar = false;
                window.Show();

                // Visit all nine pages so each page template is applied/sealed.
                bool restoreButtonSeen = false;
                bool saveBackupButtonSeen = false;
                for (int page = 0; page < 9; page++)
                {
                    window.ShowPage(page);
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(new Action(delegate { }),
                        DispatcherPriority.ApplicationIdle);

                    restoreButtonSeen = restoreButtonSeen ||
                        HasButtonText(window, "Restaurar backup") ||
                        HasButtonText(window, "Restaurar último backup") ||
                        HasButtonText(window, "Restore backup") ||
                        HasButtonText(window, "Restore latest backup");
                    saveBackupButtonSeen = saveBackupButtonSeen ||
                        HasButtonText(window, "Salvar backup agora");
                }
                check(!restoreButtonSeen &&
                      saveBackupButtonSeen,
                    "backups: interface só salva, sem botão de restaurar backup");

                Color accent = (Color)ColorConverter.ConvertFromString("#D9A62E");
                Palette.ApplyAccent("#D9A62E");
                check(Palette.Accent.Color == accent, "tema: destaque aplica depois dos templates");

                Color secondary = (Color)ColorConverter.ConvertFromString("#1D1727");
                Palette.ApplySecondary("#1D1727");
                check(Palette.ButtonSecondary.Color == secondary,
                    "tema: fundo dos botões aplica depois dos templates");

                Palette.ApplyGlass(true);
                check(Palette.Back.Color.A < 255 && Palette.Panel.Color.A < 255 &&
                      Palette.PanelAlt.Color.A < 255,
                    "vidro: superfícies translúcidas");

                Palette.ApplyGlass(false);
                check(Palette.Back.Color.A == 255 && Palette.Panel.Color.A == 255 &&
                      Palette.PanelAlt.Color.A == 255,
                    "vidro: superfícies opacas ao desligar");

                // Base colour recolours every shell surface, keeps accent
                // readable on top and flips the text ink on light bases.
                Color jewel = (Color)ColorConverter.ConvertFromString("#1A1238");
                Palette.ApplySurface("#1A1238");
                check(Palette.IsSurfaceColorCustom && Palette.SurfaceColor == jewel &&
                      Palette.Back.Color == jewel &&
                      Palette.Panel.Color.B > Palette.Back.Color.B &&
                      Palette.OpaqueBack.Color == jewel &&
                      Palette.Chrome.Color == jewel &&
                      Palette.ContrastRatio(Palette.Text.Color, Palette.Panel.Color) >= 7.0,
                    "tema: cor base escura recolore o fundo e mantém o texto claro");

                Palette.ApplyAccent("#D9A62E");
                Palette.ApplySurface("#EEF1F6");
                check(Palette.Back.Color == Color.FromRgb(0xEE, 0xF1, 0xF6) &&
                      Palette.ContrastRatio(Palette.Text.Color, Palette.Panel.Color) >= 7.0 &&
                      Palette.ContrastRatio(Palette.Muted.Color, Palette.PanelAlt.Color) >= 4.5 &&
                      Palette.ContrastRatio(Palette.AccentInk.Color, Palette.Panel.Color) >= 4.5 &&
                      Palette.ToggleTrack.Color.R < Palette.PanelAlt.Color.R,
                    "tema: cor base clara inverte o texto e mantém o contraste");

                Palette.ApplyGlass(true, 2);
                check(Palette.Back.Color.A < 255 && Palette.Back.Color.R == 0xEE &&
                      Palette.Panel.Color.A < 255 && Palette.Panel.Color.R >= 0xEE &&
                      Palette.Chrome.Color.R == 0xEE,
                    "vidro: transparência preserva a cor base");

                Palette.ApplyGlass(false);
                // Saturated mid-tone bases are the hardest case: every ink and
                // status colour must still clear AA on top of them.
                Palette.ApplySurface("#B03A2E");
                check(Palette.ContrastRatio(Palette.TextSoft.Color, Palette.PanelAlt.Color) >= 4.5 &&
                      Palette.ContrastRatio(Palette.Muted.Color, Palette.PanelAlt.Color) >= 4.5 &&
                      Palette.ContrastRatio(Palette.Bad.Color, Palette.PanelAlt.Color) >= 4.5 &&
                      Palette.ContrastRatio(Palette.Amber.Color, Palette.PanelAlt.Color) >= 4.5 &&
                      Palette.ContrastRatio(Palette.Good.Color, Palette.PanelAlt.Color) >= 4.5,
                    "tema: cor base saturada mantém textos e status legíveis");

                Palette.ApplyAccent("");
                Palette.ApplySurface("");
                check(!Palette.IsSurfaceColorCustom &&
                      Palette.Back.Color == Color.FromRgb(5, 6, 10) &&
                      Palette.Panel.Color == Color.FromRgb(13, 16, 23) &&
                      Palette.ToggleTrack.Color == Color.FromRgb(0x16, 0x1A, 0x24) &&
                      Palette.ContrastRatio(Palette.Text.Color, Palette.Panel.Color) >= 7.0,
                    "tema: limpar cor base restaura o preto padrão");

                check(SupportView.Links.Length == 4 &&
                      SupportView.Links[0] == SupportView.ProfileUrl &&
                      SupportView.Links[1] == SupportView.ServerOne &&
                      SupportView.Links[2] == SupportView.ServerTwo &&
                      SupportView.Links[3] == SupportView.ServerThree,
                    "suporte: links do Discord e dos servidores");

                bool frozen = false;
                SolidColorBrush[] brushes = Palette.ThemeBrushes();
                for (int i = 0; i < brushes.Length; i++)
                    if (brushes[i].IsFrozen) frozen = true;
                check(!frozen, "tema: brushes compartilhados continuam mutáveis");
            }
            catch (Exception ex)
            {
                check(false, "tema: " + ex.GetType().Name + " · " + ex.Message);
            }
            finally
            {
                Palette.ResetAccent();
                Palette.ResetSecondary();
                Palette.ResetSurface();
                Palette.ApplyGlass(false);
                if (window != null) window.Close();
                if (ownsApplication) app.Shutdown();
            }
        }

        private static bool HasButtonText(DependencyObject root, string text)
        {
            if (root == null) return false;
            Button button = root as Button;
            if (button != null)
            {
                string content = button.Content as string;
                if (content != null &&
                    string.Equals(content.Trim(), text, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                if (HasButtonText(VisualTreeHelper.GetChild(root, i), text)) return true;
            }
            return false;
        }

        private static void Report(string line)
        {
            Console.WriteLine(line);
            if (!LogToFile) return;
            try
            {
                ClientSettings.EnsureFolders();
                File.AppendAllText(Path.Combine(ClientSettings.AppDir, "brstrap.log"),
                    DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) +
                    " " + line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
