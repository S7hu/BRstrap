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

        // Selftest output belongs on the console, not in the user's log.
        private static bool LogToFile = true;

        [STAThread]
        private static int Main(string[] args)
        {
            bool selftest = false;
            bool restore = false;
            bool checkUpdate = false;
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
            int shotPageIndex = -1;
            bool shotBottom = false;
            int shotHeight = 0;
            long? fps = null;
            string cliError = null;

            for (int i = 0; i < args.Length && cliError == null; i++)
            {
                string arg = args[i] ?? string.Empty;
                switch (arg.ToLowerInvariant())
                {
                    case "--selftest": selftest = true; break;
                    case "--restore": restore = true; break;
                    case "--checkupdate": checkUpdate = true; break;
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
            if (restore) return RunRestore();
            if (checkUpdate) return RunUpdateCheck();
            if (scan) return RunScan(offsetsPath);
            if (applyMemory) return RunApplyMemory(offsetsPath);
            if (getNeedle != null) return RunGet(getNeedle, offsetsPath);
            if (applyPath != null) return RunApply(applyPath);
            if (listNeedle != null) return RunList(Load(offsetsPath), listNeedle);
            if (fps.HasValue) return RunFps(fps.Value);
            if (shotPath != null) return RunShot(Load(offsetsPath), shotPath, 0);
            if (shotFlagsPath != null) return RunShot(Load(offsetsPath), shotFlagsPath, 1);
            if (shotPageIndex >= 0 && shotPagePath != null)
                return RunShot(Load(offsetsPath), shotPagePath, shotPageIndex, shotBottom, shotHeight);
            if (shotDialogKind != null) return RunDialogShot(Load(offsetsPath), shotDialogKind, shotDialogPath);
            if (shotUpdatePath != null) return RunUpdateShot(Load(offsetsPath), shotUpdatePath);

            return RunUi(offsetsPath);
        }

        private static int RunUi(string offsetsPath)
        {
            bool created;
            using (Mutex mutex = new Mutex(true, MutexName, out created))
            {
                if (!created)
                {
                    Report("já está aberto");
                    return 0;
                }

                Catalog catalog = Load(offsetsPath);
                RefreshBuildOffsets(catalog);
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;

                MainWindow window = new MainWindow(catalog);
                app.MainWindow = window;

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
                    try { window.RunExitCleanup(); }
                    catch (Exception) { }

                    try
                    {
                        MessageBox.Show(
                            "O BRstrap encontrou um erro e vai fechar.\n\n" +
                            e.Exception.Message +
                            "\n\nAs flags do BRstrap foram removidas.",
                            "BRstrap", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    catch (Exception) { }

                    e.Handled = true;
                    app.Shutdown(1);
                };

                AppDomain.CurrentDomain.UnhandledException += delegate
                {
                    // Background-thread crash: best effort before the process dies.
                    try { window.RunExitCleanup(); }
                    catch (Exception) { }
                };

                return app.Run(window);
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
                if (install == null) return;

                string version = System.IO.Path.GetFileName(install.Folder);
                RvaCache cache = RvaCache.Load(version);
                if (!cache.Full)
                {
                    MemoryApplyEngine engine = new MemoryApplyEngine(install.Exe, version);
                    engine.ScanAll(cache, null);
                    cache.Save();
                }

                catalog.MergeBuildScan(cache.Rvas, version);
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
            if (settings.PresetOnly)
            {
                Report("modo presets ativo: framerate cap bloqueado; carregue um preset no app");
                return 1;
            }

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

        private static int RunRestore()
        {
            List<string> errors;
            List<string> restored = ClientSettings.RestoreLatest(out errors);
            for (int i = 0; i < restored.Count; i++) Report("restaurado " + restored[i]);
            for (int i = 0; i < errors.Count; i++) Report("erro " + errors[i]);
            Report("restore: " + restored.Count + " arquivo(s)");
            return errors.Count == 0 ? 0 : 1;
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
            int forcedHeight = 0)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            MainWindow window = new MainWindow(catalog, true);
            window.ShowPage(page);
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
            // memory counters instead of the pre-apply placeholder.
            Pump(window.Dispatcher, TimeSpan.FromMilliseconds(1200));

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

            Window dialog;
            string key = (kind ?? string.Empty).ToLowerInvariant();

            if (key == "add") dialog = new AddFlagDialog(catalog);
            else if (key == "import")
                dialog = new ImportWindow(new AppState(catalog, new Settings()), string.Empty, null);
            else if (key == "preset") dialog = new TextPromptDialog("Salvar preset", "nome do preset", string.Empty);
            else if (key == "color")
                dialog = new ColorPickerDialog((Color)ColorConverter.ConvertFromString("#E07A3F"));
            else if (key == "memory") dialog = new MemoryFlagsDialog();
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

        private static int RunSelftest(string offsetsPath)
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
                "{\"version\":\"version-test\",\"full\":true,\"flags\":{\"DebugProbe\":\"1A2B\"}}");
            check(parsedFull.Full && parsedFull.Rvas.Count == 1 &&
                  parsedFull.Rvas["DebugProbe"] == 0x1A2B,
                "offsets: cache completo lê RVA em hexadecimal");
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
                  !MemoryApplyEngine.PlausibleFlagName("mi_option_reserve_huge_os_pages") &&
                  !MemoryApplyEngine.PlausibleFlagName("VCS") &&
                  !MemoryApplyEngine.PlausibleFlagName("com espaço"),
                "offsets: filtro de nome aceita só flag");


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
            ApplyResult blockedCap = guardState.SetFrameCap(360);
            check(blockedCap == null && guardSettings.FrameCap == 0 && guardEntry.Value == "60",
                "presets: framerate cap bloqueado no núcleo");
            guardSettings.PresetOnly = false;
            guardState.RefreshViews();
            guardEntry.Value = "240";
            check(guardEntry.Value == "240", "presets: valor liberado ao desligar o modo");
            check(guardState.Find("dfinttaskschedulertargetfps") == guardEntry,
                "presets: busca ignora caixa");

            // Frame cap path: the engine flag is forced to 0 and the policy/clamp
            // flags carry the real cap (>240) stored in GlobalBasicSettings.
            Settings capSettings = new Settings();
            capSettings.FrameCap = 360;
            AppState capState = new AppState(catalog, capSettings, false);
            capState.Add("DFIntTaskSchedulerTargetFps", "240", FlagType.Number, "import");
            capState.Add("FIntTargetRefreshRate", "240", FlagType.Number, "import");
            JObj capPayload = capState.Payload();
            check(capPayload.Has("DFIntTaskSchedulerTargetFps") &&
                  capPayload["DFIntTaskSchedulerTargetFps"] is long &&
                  (long)capPayload["DFIntTaskSchedulerTargetFps"] == 0 &&
                  capPayload["FFlagApplicationFrameRatePolicy"] is bool &&
                  (bool)capPayload["FFlagApplicationFrameRatePolicy"] &&
                  capPayload["FFlagApplicationFrameRateClampToDisplay"] is bool &&
                  !(bool)capPayload["FFlagApplicationFrameRateClampToDisplay"] &&
                  !capPayload.Has("FIntTargetRefreshRate"),
                "cap > 240: flags de uncap forçadas no payload");

            IList<FlagEntry> capEntries = capState.MemoryApplyEntries();
            int targetEntries = 0;
            for (int i = 0; i < capEntries.Count; i++)
            {
                if (MemoryEngine.StripPrefix(capEntries[i].Name) == "TaskSchedulerTargetFps")
                    targetEntries++;
            }
            check(capEntries.Count >= 3 && targetEntries == 1 &&
                  capEntries[0].Value == "0" &&
                  capEntries[1].Name == GlobalSettings.PolicyFlag &&
                  capEntries[1].Value == "true" &&
                  capEntries[2].Name == GlobalSettings.ClampFlag &&
                  capEntries[2].Value == "false",
                "cap > 240: memória recebe 0 + policy + clamp=false");

            JObj staleClient = new JObj();
            staleClient["DFIntTaskSchedulerTargetFps"] = 240L;
            staleClient["FIntTargetRefreshRate"] = 240L;
            staleClient["KeepMe"] = 7L;
            JObj mergedCap = ClientSettings.MergeForWrite(staleClient, capPayload);
            check(mergedCap.Has("DFIntTaskSchedulerTargetFps") &&
                  (long)mergedCap["DFIntTaskSchedulerTargetFps"] == 0 &&
                  !mergedCap.Has("FIntTargetRefreshRate") &&
                  (long)mergedCap["KeepMe"] == 7,
                "cap > 240: escrita remove flags antigas do arquivo");

            Settings offSettings = new Settings();
            AppState offState = new AppState(catalog, offSettings, false);
            offState.Add("DFIntTaskSchedulerTargetFps", "240", FlagType.Number, "import");
            JObj offPayload = offState.Payload();
            check((long)offPayload["DFIntTaskSchedulerTargetFps"] == 240 &&
                  !offPayload.Has("FFlagApplicationFrameRateClampToDisplay"),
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

            // "Otimizacao completa": fixed performance set, manual flag wins,
            // and turning it off strips the managed keys from the file.
            Settings optSettings = new Settings();
            optSettings.Optimize = true;
            AppState optState = new AppState(catalog, optSettings, false);
            JObj optPayload = optState.Payload();
            check(optPayload.Has("DFIntDebugFRMQualityLevelOverride") &&
                  (long)optPayload["DFIntDebugFRMQualityLevelOverride"] == 1 &&
                  optPayload.Has("DFIntCSGLevelOfDetailSwitchingDistanceL12") &&
                  (long)optPayload["DFIntCSGLevelOfDetailSwitchingDistanceL12"] == 75 &&
                  optPayload.Has("FIntFRMMaxGrassDistance") &&
                  (long)optPayload["FIntFRMMaxGrassDistance"] == 0 &&
                  optPayload.Has("FIntGrassMovementReducedMotionFactor") &&
                  (long)optPayload["FIntGrassMovementReducedMotionFactor"] == 0 &&
                  optPayload.Has("DFFlagTextureQualityOverrideEnabled") &&
                  optPayload["DFFlagTextureQualityOverrideEnabled"] is bool &&
                  (bool)optPayload["DFFlagTextureQualityOverrideEnabled"] &&
                  optPayload.Has("FFlagDebugSkyGray") &&
                  optPayload["FFlagDebugSkyGray"] is bool &&
                  (bool)optPayload["FFlagDebugSkyGray"] &&
                  optPayload.Has("DFFlagDebugPauseVoxelizer") &&
                  optPayload["DFFlagDebugPauseVoxelizer"] is bool &&
                  (bool)optPayload["DFFlagDebugPauseVoxelizer"] &&
                  !optPayload.Has("FFlagDisablePostFx") &&
                  !optPayload.Has("DFIntDebugDynamicRenderKiloPixels"),
                "otimização: payload recebe as flags de desempenho atuais");

            optState.Add("DFIntCSGLevelOfDetailSwitchingDistanceL12", "999", FlagType.Number, "import");
            check((long)optState.Payload()["DFIntCSGLevelOfDetailSwitchingDistanceL12"] == 75,
                "otimização: o modo tem prioridade sobre flag manual com mesmo nome");

            optState.Add("FIntTextureQualityOverride", "3", FlagType.Number, "import");
            JObj optEquivalent = optState.Payload();
            check(optEquivalent.Has("DFIntTextureQualityOverride") &&
                  (long)optEquivalent["DFIntTextureQualityOverride"] == 0 &&
                  !optEquivalent.Has("FIntTextureQualityOverride"),
                "otimização: remove equivalente com outro prefixo");

            IList<FlagEntry> optEntries = optState.MemoryApplyEntries();
            int optTargets = 0;
            string optTargetValue = null;
            for (int i = 0; i < optEntries.Count; i++)
                if (MemoryEngine.StripPrefix(optEntries[i].Name) == "CSGLevelOfDetailSwitchingDistanceL12")
                {
                    optTargets++;
                    optTargetValue = optEntries[i].Value;
                }
            check(optTargets == 1 && optTargetValue == "75",
                "otimização: memória não duplica e usa o valor do modo");

            JObj optExisting = new JObj();
            optExisting["DFIntDebugFRMQualityLevelOverride"] = 5L;
            optExisting["Outra"] = 1L;
            JObj optStripped = ClientSettings.MergeForWrite(optExisting, new JObj(), true);
            check(!optStripped.Has("DFIntDebugFRMQualityLevelOverride") &&
                  (long)optStripped["Outra"] == 1,
                "otimização: desligar remove as flags do arquivo");
            JObj optKept = ClientSettings.MergeForWrite(optExisting, new JObj());
            check((long)optKept["DFIntDebugFRMQualityLevelOverride"] == 5,
                "otimização: sem forçar, flag do usuário fica");

            check(Optimizer.IsOptimizationKey("DFIntDebugFRMQualityLevelOverride") &&
                  Optimizer.IsOptimizationKey("FIntFRMMaxGrassDistance") &&
                  Optimizer.IsOptimizationKey("DFFlagDebugPauseVoxelizer") &&
                  Optimizer.IsOptimizationKey("FFlagDisablePostFx") &&
                  !Optimizer.IsOptimizationKey("DFIntDebugSomething"),
                "otimização: reconhece as chaves atuais e antigas");
            check(Optimizer.KeyCount == 13,
                "otimização: conjunto atual tem 13 flags");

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

            check(Catalog.GuessType("DFIntTaskSchedulerTargetFps") == FlagType.Number, "tipo int pelo sufixo");
            check(Catalog.GuessType("FFlagDebugSomething") == FlagType.Toggle, "tipo bool por padrão");
            check(Catalog.GuessType("SomethingUrl") == FlagType.Text, "tipo string pelo sufixo");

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
                check(!legacySettings.Optimize &&
                      new AppState(catalog, legacySettings, false).Payload().Count == 0 &&
                      legacySaved.IndexOf("textureQuality", StringComparison.Ordinal) < 0 &&
                      legacySaved.IndexOf("textureNoGrass", StringComparison.Ordinal) < 0 &&
                      legacySaved.IndexOf("textureGraySky", StringComparison.Ordinal) < 0,
                    "configurações: opções antigas de textura são ignoradas e removidas ao salvar");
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
            check(upscaleAnswer.IndexOf("indisponível por enquanto", StringComparison.Ordinal) >= 0 &&
                  upscaleAnswer.IndexOf("Upscale", StringComparison.Ordinal) >= 0 &&
                  upscaleAnswer.IndexOf("allowlist", StringComparison.Ordinal) >= 0,
                "ia: informa que o Modo Desempenho está indisponível e não há flag de upscale");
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
                for (int page = 0; page < 9; page++)
                {
                    window.ShowPage(page);
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(new Action(delegate { }),
                        DispatcherPriority.ApplicationIdle);
                }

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
                Palette.ApplyGlass(false);
                if (window != null) window.Close();
                if (ownsApplication) app.Shutdown();
            }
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
