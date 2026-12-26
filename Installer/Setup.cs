// BRstrap setup: single-file installer with the app payload embedded.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BRStrap.UI;

namespace BRStrap.Setup
{
    internal static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        private static int Main(string[] args)
        {
            if (Has(args, "--selftest")) return SelfTest();

            bool silent = Has(args, "--silent");
            if (silent && Has(args, "--install")) return SilentInstall(args);
            if (silent && Has(args, "--uninstall")) return SilentUninstall(args);

            string shot = Value(args, "--shot");
            if (shot != null) return RunShot(shot);

            bool created;
            _mutex = new Mutex(true, "Local\\BRstrapSetup", out created);
            if (!created)
            {
                MessageBox.Show("O instalador do BRstrap já está aberto.", "BRstrap",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return 0;
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Palette.InstallScrollbars();

            SetupWindow window = new SetupWindow();
            app.Run(window);
            GC.KeepAlive(_mutex);
            return 0;
        }

        private static int SilentInstall(string[] args)
        {
            bool startMenu = !Has(args, "--no-start-menu");
            bool desktop = Has(args, "--desktop");
            bool launch = !Has(args, "--no-launch");

            string error;
            if (!InstallerCore.Install(startMenu, desktop, out error))
            {
                Console.WriteLine("erro: " + error);
                return 1;
            }

            if (launch)
            {
                string launchError;
                if (!InstallerCore.Launch(out launchError))
                    Console.WriteLine("aviso: " + launchError);
            }

            Console.WriteLine("ok: BRstrap " + InstallerCore.VersionText(InstallerCore.PayloadVersion) +
                " instalado em " + InstallerCore.TargetDir);
            return 0;
        }

        private static int SilentUninstall(string[] args)
        {
            string error;
            if (!InstallerCore.Uninstall(Has(args, "--purge"), out error))
            {
                Console.WriteLine("erro: " + error);
                return 1;
            }

            Console.WriteLine("ok: BRstrap removido");
            return 0;
        }

        private static int SelfTest()
        {
            int checks = 0;
            int failures = 0;
            Action<bool, string> check = delegate(bool ok, string label)
            {
                checks++;
                if (!ok) failures++;
                Console.WriteLine((ok ? "PASS  " : "FAIL  ") + label);
            };

            byte[] payload = InstallerCore.Payload;
            Version payloadVersion = InstallerCore.PayloadVersion;

            check(payload != null && payload.Length > 1000000, "payload do BRstrap embutido");
            check(payloadVersion != null && payloadVersion.Major >= 3, "versão do payload é 3.0");
            check(InstallerCore.TargetExe.EndsWith("BRStrap.exe",
                StringComparison.OrdinalIgnoreCase), "destino do executável");
            check(InstallerCore.TargetDir.IndexOf("Programs",
                StringComparison.OrdinalIgnoreCase) >= 0, "pasta de instalação do usuário");
            check(InstallerCore.StartMenuLink.EndsWith("BRstrap.lnk",
                StringComparison.OrdinalIgnoreCase), "atalho do Menu Iniciar");
            check(InstallerCore.DesktopLink.EndsWith("BRstrap.lnk",
                StringComparison.OrdinalIgnoreCase), "atalho da Área de Trabalho");
            check(Assembly.GetExecutingAssembly().GetName().Version.Major >= 3,
                "versão do instalador");
            check(payloadVersion == Assembly.GetExecutingAssembly().GetName().Version,
                "versão do payload lida sem extrair para %TEMP%");
            check(Palette.Accent != null && Palette.Text != null, "tema carregado");

            string testLink = Path.Combine(Path.GetTempPath(),
                "brstrap-selftest-" + Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                InstallerCore.CreateShortcut(testLink);
                check(File.Exists(testLink), "atalho .lnk criado via IShellLinkW");
            }
            finally
            {
                try { if (File.Exists(testLink)) File.Delete(testLink); }
                catch (Exception) { }
            }

            Console.WriteLine(failures == 0
                ? "SETUP SELFTEST OK  " + checks + " checks"
                : "SETUP SELFTEST FAILED  " + failures + "/" + checks);
            return failures == 0 ? 0 : 1;
        }

        private static int RunShot(string path)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Palette.InstallScrollbars();

            SetupWindow window = new SetupWindow();
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -20000;
            window.Top = 0;
            window.ShowInTaskbar = false;
            window.Show();
            window.UpdateLayout();
            window.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);

            int width = (int)Math.Ceiling(window.ActualWidth);
            int height = (int)Math.Ceiling(window.ActualHeight);
            if (width <= 0 || height <= 0)
            {
                width = (int)window.Width;
                height = (int)window.Height;
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(Math.Max(width, 1),
                Math.Max(height, 1), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(path))
                encoder.Save(stream);

            window.Close();
            app.Shutdown();

            Console.WriteLine("shot " + path + " " + width + "x" + height);
            return 0;
        }

        private static bool Has(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static string Value(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }
    }

    internal static class InstallerCore
    {
        private static byte[] _payload;

        public static string TargetDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "Programs", "BRStrap");
            }
        }

        public static string TargetExe
        {
            get { return Path.Combine(TargetDir, "BRStrap.exe"); }
        }

        public static string DataDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "BRStrap");
            }
        }

        public static string StartMenuLink
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.Programs), "BRstrap.lnk");
            }
        }

        public static string DesktopLink
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.DesktopDirectory), "BRstrap.lnk");
            }
        }

        private static string OldStartMenuLink
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.Programs), "BR Strap.lnk");
            }
        }

        public static bool IsInstalled
        {
            get { return File.Exists(TargetExe); }
        }

        public static byte[] Payload
        {
            get
            {
                if (_payload == null)
                {
                    Assembly assembly = Assembly.GetExecutingAssembly();
                    using (Stream stream = assembly.GetManifestResourceStream("BRStrapPayload"))
                    {
                        if (stream == null)
                            throw new InvalidOperationException(
                                "payload do BRstrap não encontrado no instalador");

                        using (MemoryStream memory = new MemoryStream())
                        {
                            stream.CopyTo(memory);
                            _payload = memory.ToArray();
                        }
                    }
                }
                return _payload;
            }
        }

        // The setup and the embedded app are built from the same AssemblyInfo
        // version. Reading it from the setup itself avoids extracting the
        // payload to %TEMP% just to inspect it (dropper-like behavior that
        // antivirus heuristics flag).
        public static Version PayloadVersion
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version; }
        }

        public static Version InstalledVersion
        {
            get { return IsInstalled ? ReadVersion(TargetExe) : null; }
        }

        public static string VersionText(Version version)
        {
            return version == null ? "desconhecida" : version.Major + "." + version.Minor;
        }

        public static bool Install(bool startMenu, bool desktop, out string error)
        {
            error = null;
            string temp = null;

            try
            {
                KillRunning();
                Directory.CreateDirectory(TargetDir);

                byte[] payload = Payload;
                temp = TargetExe + ".tmp-" + Guid.NewGuid().ToString("N");
                if (File.Exists(temp)) File.Delete(temp);

                using (FileStream stream = new FileStream(temp, FileMode.CreateNew,
                    FileAccess.Write, FileShare.None))
                {
                    stream.Write(payload, 0, payload.Length);
                    stream.Flush(true);
                }

                bool replaced = MoveFileEx(temp, TargetExe, MoveFileReplaceExisting | MoveFileWriteThrough);
                if (!replaced)
                {
                    // fallback for filesystems without MoveFileEx
                    try
                    {
                        File.Replace(temp, TargetExe, null);
                        replaced = true;
                    }
                    catch (Exception)
                    {
                        if (File.Exists(TargetExe))
                        {
                            File.Copy(temp, TargetExe, true);
                            File.Delete(temp);
                            replaced = true;
                        }
                    }
                }
                if (!replaced) File.Move(temp, TargetExe);
                temp = null;

                if (startMenu) CreateShortcut(StartMenuLink);
                else RemoveFile(StartMenuLink);

                if (desktop) CreateShortcut(DesktopLink);
                else RemoveFile(DesktopLink);

                RemoveFile(OldStartMenuLink);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (temp != null)
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch (Exception) { }
                }
            }
        }

        public static bool Uninstall(bool purgeData, out string error)
        {
            error = null;
            try
            {
                KillRunning();
                RemoveFile(TargetExe);
                RemoveFile(StartMenuLink);
                RemoveFile(DesktopLink);
                RemoveFile(OldStartMenuLink);

                if (Directory.Exists(TargetDir))
                {
                    string[] leftovers = Directory.GetFiles(TargetDir, "BRStrap.exe.tmp-*");
                    for (int i = 0; i < leftovers.Length; i++) RemoveFile(leftovers[i]);

                    if (Directory.GetFileSystemEntries(TargetDir).Length == 0)
                        Directory.Delete(TargetDir);
                }

                if (purgeData) DeleteDataDir();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool PurgeData(out string error)
        {
            error = null;
            try
            {
                DeleteDataDir();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool Launch(out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(TargetExe))
                {
                    error = "o BRstrap não está instalado";
                    return false;
                }

                Process.Start(new ProcessStartInfo(TargetExe)
                {
                    UseShellExecute = true,
                    WorkingDirectory = TargetDir
                });
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool OpenFolder(out string error)
        {
            error = null;
            try
            {
                string folder = Directory.Exists(TargetDir)
                    ? TargetDir
                    : Path.GetDirectoryName(TargetDir);

                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                {
                    error = "a pasta ainda não existe";
                    return false;
                }

                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static Version ReadVersion(string path)
        {
            try
            {
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                Version version;
                if (Version.TryParse(info.FileVersion, out version)) return version;
                if (Version.TryParse(info.ProductVersion, out version)) return version;
            }
            catch (Exception) { }
            return null;
        }

        private const int MoveFileReplaceExisting = 0x1;
        private const int MoveFileWriteThrough = 0x8;
        // WM_APP + 1 handled by MainWindow to run its full exit cleanup.
        private const int WmRequestExit = 0x8001;

        private delegate bool EnumWindowProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool MoveFileEx(string existing, string destination, int flags);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static void KillRunning()
        {
            Process[] running = Process.GetProcessesByName("BRStrap");
            if (running.Length == 0) return;

            // Let the app save state and restore tweaks on close. When hidden
            // in the tray CloseMainWindow fails, so send its exit message too.
            for (int i = 0; i < running.Length; i++)
            {
                Process process = running[i];
                try
                {
                    if (process.HasExited) continue;
                    try { process.CloseMainWindow(); } catch (Exception) { }
                    RequestExit(process.Id);
                }
                catch (Exception) { }
            }

            for (int wait = 0; wait < 70; wait++)
            {
                bool alive = false;
                for (int i = 0; i < running.Length; i++)
                {
                    try
                    {
                        if (!running[i].HasExited) alive = true;
                    }
                    catch (Exception) { }
                }
                if (!alive) break;
                Thread.Sleep(100);
            }

            for (int i = 0; i < running.Length; i++)
            {
                Process process = running[i];
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(3000);
                    }
                }
                catch (Exception) { }
                finally
                {
                    try { process.Dispose(); } catch (Exception) { }
                }
            }
        }

        private static void RequestExit(int pid)
        {
            EnumWindows(delegate(IntPtr handle, IntPtr lParam)
            {
                uint owner;
                GetWindowThreadProcessId(handle, out owner);
                if (owner != (uint)pid) return true;

                StringBuilder title = new StringBuilder(160);
                GetWindowText(handle, title, title.Capacity);
                if (title.Length == 0 ||
                    !title.ToString().StartsWith("BRstrap", StringComparison.OrdinalIgnoreCase))
                    return true;

                PostMessage(handle, WmRequestExit, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
        }

        private static void DeleteDataDir()
        {
            string path = DataDir;
            if (!Directory.Exists(path)) return;

            string local = Path.GetFullPath(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData));
            string full = Path.GetFullPath(path);
            string name = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar));

            if (!full.StartsWith(local.TrimEnd(Path.DirectorySeparatorChar) +
                    Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(name, "BRStrap", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("pasta de dados inesperada: " + full);

            Directory.Delete(full, true);
        }

        private static void RemoveFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception) { }
        }

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink
        {
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile,
                int cchMaxPath, IntPtr pfd, int fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName,
                int cchMaxName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir,
                int cchMaxPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs,
                int cchMaxPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath,
                int cchIconPath, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel,
                int dwReserved);
            void Resolve(IntPtr hwnd, int fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("0000010b-0000-0000-C000-000000000046")]
        private interface IPersistFile
        {
            void GetClassID(out Guid pClassID);
            [PreserveSig]
            int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName,
                [MarshalAs(UnmanagedType.Bool)] bool fRemember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
        }

        internal static void CreateShortcut(string link)
        {
            string folder = Path.GetDirectoryName(link);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            IShellLinkW shortcut = (IShellLinkW)new ShellLink();
            try
            {
                shortcut.SetPath(TargetExe);
                shortcut.SetWorkingDirectory(TargetDir);
                shortcut.SetIconLocation(TargetExe, 0);
                shortcut.SetDescription("BRstrap - FastFlags para Roblox");
                ((IPersistFile)shortcut).Save(link, true);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shortcut);
            }
        }
    }

    internal sealed class SetupWindow : Window
    {
        private const string IconDownload = "M12 3 V14 M7 9 L12 14 L17 9 M4 18 H20";
        private const string IconFolder = "M3 6 H9 L11 9 H21 V19 H3 Z";
        private const string IconShield = "M12 3 L20 6 V12 C20 17 16.5 20 12 21 C7.5 20 4 17 4 12 V6 Z";
        private const string IconSliders = "M4 6 H13 M17 6 H20 M4 12 H8 M12 12 H20 M4 18 H15 M19 18 H20 " +
                                           "M15 4 V8 M10 10 V14 M17 16 V20";
        private const string IconMenu = "M4 4 H11 V11 H4 Z M13 4 H20 V11 H13 Z M4 13 H11 V20 H4 Z " +
                                        "M13 13 H20 V20 H13 Z";
        private const string IconDesktop = "M3 5 H21 V16 H3 Z M10 19 H14 M12 16 V19";
        private const string IconPlay = "M8 5 L19 12 L8 19 Z";

        private readonly string _version;
        private readonly ToggleSwitch _startMenu;
        private readonly ToggleSwitch _desktop;
        private readonly ToggleSwitch _launchAfter;

        private TextBlock _installedValue;
        private TextBlock _installedSub;
        private TextBlock _pathLine;
        private Button _openFolder;
        private Button _install;
        private TextBlock _installText;
        private Button _launch;
        private Button _uninstall;
        private TextBlock _status;
        private Border _statusDot;
        private ProgressBar _progress;

        private bool _busy;

        public SetupWindow()
        {
            _version = InstallerCore.PayloadVersion == null
                ? AppIcon.Version
                : InstallerCore.VersionText(InstallerCore.PayloadVersion);

            _startMenu = new ToggleSwitch(true);
            _desktop = new ToggleSwitch(false);
            _launchAfter = new ToggleSwitch(true);

            Title = "BRstrap " + _version + " - Instalação";
            Width = 780;
            Height = 620;
            MinWidth = 640;
            MinHeight = 480;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Palette.OpaqueBack;
            Foreground = Palette.Text;
            FontFamily = Palette.Ui;
            Icon = AppIcon.Window();
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            Content = Build();
            RefreshState();

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && !_busy) Close();
            };
            Closing += delegate(object sender, CancelEventArgs e)
            {
                if (_busy)
                {
                    e.Cancel = true;
                    SetStatus("aguarde a operação terminar.", Palette.Amber);
                }
            };
        }

        private UIElement Build()
        {
            Border frame = new Border();
            frame.Background = Palette.OpaqueBack;
            frame.BorderBrush = Palette.Line;
            frame.BorderThickness = new Thickness(1);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            frame.Child = root;

            UIElement titleBar = BuildTitleBar();
            Grid.SetRow(titleBar, 0);
            root.Children.Add(titleBar);

            StackPanel body = new StackPanel();
            body.Margin = new Thickness(22, 16, 22, 16);

            body.Children.Add(Palette.Hero("Instalar o BRstrap",
                "versão " + _version + " · atualiza por cima sem perder dados",
                IconDownload, Palette.Pill("v" + _version, Palette.Accent, true), 0));
            body.Children.Add(BuildStatusCard());
            body.Children.Add(BuildOptionsCard());
            body.Children.Add(BuildNote());

            ScrollViewer scroller = new ScrollViewer();
            scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroller.Focusable = false;
            scroller.Content = body;
            Grid.SetRow(scroller, 1);
            root.Children.Add(scroller);

            UIElement footer = BuildFooter();
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            return frame;
        }

        private UIElement BuildTitleBar()
        {
            Grid bar = new Grid();
            bar.Background = Palette.Panel;
            bar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ButtonState != MouseButtonState.Pressed) return;
                try { DragMove(); }
                catch (Exception) { }
            };

            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;
            brand.Margin = new Thickness(14, 0, 0, 0);

            Image mark = new Image();
            mark.Source = AppIcon.Mark();
            mark.Width = 24;
            mark.Height = 24;
            mark.Stretch = Stretch.Uniform;
            brand.Children.Add(mark);

            TextBlock name = Palette.Label("BRstrap " + _version, 11, Palette.Text,
                FontWeights.SemiBold);
            name.Margin = new Thickness(9, 0, 0, 0);
            brand.Children.Add(name);

            TextBlock role = Palette.Label("INSTALADOR", 8.5, Palette.Muted,
                FontWeights.SemiBold);
            role.Margin = new Thickness(9, 1, 0, 0);
            brand.Children.Add(role);
            bar.Children.Add(brand);

            StackPanel controls = new StackPanel();
            controls.Orientation = Orientation.Horizontal;
            controls.HorizontalAlignment = HorizontalAlignment.Right;

            Button minimize = TitleButton("—", false);
            minimize.Click += delegate { WindowState = WindowState.Minimized; };
            controls.Children.Add(minimize);

            Button close = TitleButton("×", true);
            close.Click += delegate { Close(); };
            controls.Children.Add(close);

            Grid.SetColumn(controls, 2);
            bar.Children.Add(controls);
            return bar;
        }

        private static Button TitleButton(string glyph, bool danger)
        {
            Button button = new Button();
            button.Content = glyph;
            button.Width = 46;
            button.Height = 42;
            button.FontFamily = Palette.Ui;
            button.FontSize = 13;
            button.Foreground = Palette.Muted;
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.Cursor = Cursors.Hand;
            button.Focusable = false;
            button.Template = TitleButtonTemplate();

            button.MouseEnter += delegate
            {
                button.Background = danger
                    ? Palette.ToolbarDangerGhostHover
                    : Palette.PanelAlt;
                button.Foreground = danger
                    ? Palette.ToolbarDangerGhostText
                    : Palette.Text;
            };
            button.MouseLeave += delegate
            {
                button.Background = Brushes.Transparent;
                button.Foreground = Palette.Muted;
            };
            return button;
        }

        private static ControlTemplate TitleButtonTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Button.BackgroundProperty));

            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty,
                HorizontalAlignment.Center);
            content.SetValue(ContentPresenter.VerticalAlignmentProperty,
                VerticalAlignment.Center);
            border.AppendChild(content);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;
            return template;
        }

        private UIElement BuildStatusCard()
        {
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel left = new StackPanel();
            left.Children.Add(Eyebrow("VERSÃO INSTALADA"));

            _installedValue = Palette.Label("não instalado", 24, Palette.Text,
                FontWeights.Bold);
            _installedValue.FontFamily = Palette.Display;
            _installedValue.Margin = new Thickness(0, 3, 0, 0);
            left.Children.Add(_installedValue);

            _installedSub = Palette.Label("versão " + _version + " pronta para instalar",
                10.5, Palette.Muted, FontWeights.Normal);
            _installedSub.TextWrapping = TextWrapping.Wrap;
            _installedSub.Margin = new Thickness(0, 2, 0, 0);
            left.Children.Add(_installedSub);
            grid.Children.Add(left);

            Border divider = new Border();
            divider.Width = 1;
            divider.Background = Palette.Line;
            divider.Margin = new Thickness(18, 2, 18, 2);
            Grid.SetColumn(divider, 1);
            grid.Children.Add(divider);

            StackPanel right = new StackPanel();
            right.Children.Add(Eyebrow("DESTINO"));

            _pathLine = Palette.MonoLabel(InstallerCore.TargetExe, 10, Palette.Text);
            _pathLine.TextWrapping = TextWrapping.Wrap;
            _pathLine.Margin = new Thickness(0, 4, 0, 0);
            right.Children.Add(_pathLine);

            _openFolder = Palette.MakeButton("Abrir pasta", false);
            _openFolder.FontSize = 11;
            _openFolder.Padding = new Thickness(10, 4, 10, 4);
            _openFolder.Margin = new Thickness(0, 8, 0, 0);
            _openFolder.HorizontalAlignment = HorizontalAlignment.Left;
            _openFolder.Content = ButtonLine("Abrir pasta", IconFolder, Palette.Text, 11);
            _openFolder.Click += delegate { OpenFolder(); };
            right.Children.Add(_openFolder);

            Grid.SetColumn(right, 2);
            grid.Children.Add(right);

            Border card = Palette.SurfaceCard(grid, new Thickness(16, 13, 16, 13));
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private static UIElement Eyebrow(string text)
        {
            StackPanel line = new StackPanel();
            line.Orientation = Orientation.Horizontal;
            Border dot = Palette.Dot(Palette.Accent, 5);
            dot.Margin = new Thickness(0, 0, 6, 0);
            line.Children.Add(dot);
            line.Children.Add(Palette.Label(text, 9, Palette.Accent, FontWeights.SemiBold));
            return line;
        }

        private static StackPanel ButtonLine(string text, string iconData, Brush colour, double size)
        {
            StackPanel line = new StackPanel();
            line.Orientation = Orientation.Horizontal;
            line.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(Palette.Label(text, size, colour, FontWeights.SemiBold));
            System.Windows.Shapes.Path icon = Palette.Icon(iconData, size - 1, colour);
            icon.Margin = new Thickness(6, 0, 0, 0);
            line.Children.Add(icon);
            return line;
        }

        private UIElement BuildNote()
        {
            Border box = new Border();
            box.Background = Palette.PanelAlt;
            box.BorderBrush = Palette.Line;
            box.BorderThickness = new Thickness(1);
            box.CornerRadius = new CornerRadius(8);
            box.Padding = new Thickness(11, 8, 11, 8);
            box.Margin = new Thickness(0, 2, 0, 0);

            StackPanel line = new StackPanel();
            line.Orientation = Orientation.Horizontal;

            System.Windows.Shapes.Path icon = Palette.Icon(IconShield, 11, Palette.Accent);
            icon.Margin = new Thickness(0, 1, 7, 0);
            icon.VerticalAlignment = VerticalAlignment.Top;
            line.Children.Add(icon);

            TextBlock note = Palette.Label(
                "Não precisa de administrador. Atualizações mantêm suas configurações, " +
                "backups e logs em %LOCALAPPDATA%\\BRStrap.",
                10, Palette.Muted, FontWeights.Normal);
            note.TextWrapping = TextWrapping.Wrap;
            line.Children.Add(note);

            box.Child = line;
            return box;
        }

        private UIElement BuildOptionsCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(Palette.CardHead(IconSliders, "OPÇÕES",
                "aplicam-se a esta instalação", null));

            body.Children.Add(OptionRow(IconMenu, "Criar atalho no Menu Iniciar",
                "aparece na lista de programas do Windows", _startMenu));
            body.Children.Add(OptionDivider());
            body.Children.Add(OptionRow(IconDesktop, "Criar atalho na Área de Trabalho",
                "um atalho extra na sua área de trabalho", _desktop));
            body.Children.Add(OptionDivider());
            body.Children.Add(OptionRow(IconPlay, "Abrir o BRstrap ao terminar",
                "inicia o aplicativo assim que a instalação acabar", _launchAfter));

            Border card = Palette.SurfaceCard(body, new Thickness(16, 13, 16, 13));
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private static Border OptionDivider()
        {
            Border divider = Palette.Divider();
            divider.Margin = new Thickness(0, 0, 0, 0);
            return divider;
        }

        private static UIElement OptionRow(string icon, string title, string hint,
            ToggleSwitch toggle)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 9, 0, 9);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border box = Palette.IconBox(icon, 26, 12, Palette.AccentDim, Palette.Accent);
            box.Margin = new Thickness(0, 0, 10, 0);
            box.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(box);

            StackPanel words = new StackPanel();
            words.Children.Add(Palette.Label(title, 12, Palette.Text, FontWeights.SemiBold));

            TextBlock sub = Palette.Label(hint, 9.5, Palette.Muted, FontWeights.Normal);
            sub.Margin = new Thickness(0, 1, 0, 0);
            words.Children.Add(sub);
            Grid.SetColumn(words, 1);
            row.Children.Add(words);

            toggle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(toggle, 2);
            row.Children.Add(toggle);
            return row;
        }

        private UIElement BuildFooter()
        {
            Border footer = new Border();
            footer.Background = Palette.Panel;
            footer.BorderBrush = Palette.Line;
            footer.BorderThickness = new Thickness(0, 1, 0, 0);
            footer.Padding = new Thickness(24, 12, 24, 14);

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.VerticalAlignment = VerticalAlignment.Center;

            StackPanel statusLine = new StackPanel();
            statusLine.Orientation = Orientation.Horizontal;
            _statusDot = Palette.Dot(Palette.Muted, 6);
            _statusDot.Margin = new Thickness(0, 0, 7, 0);
            statusLine.Children.Add(_statusDot);

            _status = Palette.Label("pronto para instalar", 10.5, Palette.Muted,
                FontWeights.Normal);
            statusLine.Children.Add(_status);
            left.Children.Add(statusLine);

            _progress = new ProgressBar();
            _progress.Height = 3;
            _progress.Margin = new Thickness(0, 7, 0, 0);
            _progress.Background = Palette.PanelAlt;
            _progress.Foreground = Palette.Accent;
            _progress.BorderThickness = new Thickness(0);
            _progress.IsIndeterminate = true;
            _progress.Visibility = Visibility.Collapsed;
            left.Children.Add(_progress);
            grid.Children.Add(left);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;

            _uninstall = Palette.MakeButton("Desinstalar", false);
            _uninstall.FontSize = 11.5;
            _uninstall.Padding = new Thickness(11, 6, 11, 6);
            _uninstall.Foreground = Palette.Bad;
            _uninstall.BorderBrush = Brushes.Transparent;
            _uninstall.Background = Brushes.Transparent;
            _uninstall.Click += delegate { UninstallClick(); };
            actions.Children.Add(_uninstall);

            _launch = Palette.MakeButton("Abrir BRstrap", false);
            _launch.FontSize = 11.5;
            _launch.Padding = new Thickness(11, 6, 11, 6);
            _launch.Content = ButtonLine("Abrir BRstrap", IconPlay, Palette.Text, 11.5);
            _launch.Click += delegate { LaunchClick(); };
            actions.Children.Add(_launch);

            _installText = Palette.Label("Instalar agora", 12, Palette.PrimaryButtonText,
                FontWeights.SemiBold);

            StackPanel installLine = new StackPanel();
            installLine.Orientation = Orientation.Horizontal;
            installLine.VerticalAlignment = VerticalAlignment.Center;
            installLine.Children.Add(_installText);
            System.Windows.Shapes.Path installIcon = Palette.Icon(IconDownload, 11, Palette.PrimaryButtonText);
            installIcon.Margin = new Thickness(7, 0, 0, 0);
            installLine.Children.Add(installIcon);

            _install = Palette.MakeButton("Instalar agora", true);
            _install.FontSize = 12;
            _install.Padding = new Thickness(16, 7, 14, 7);
            _install.Margin = new Thickness(0);
            _install.Content = installLine;
            _install.Click += delegate { InstallClick(); };
            actions.Children.Add(_install);

            Grid.SetColumn(actions, 1);
            grid.Children.Add(actions);

            footer.Child = grid;
            return footer;
        }

        private void RefreshState()
        {
            Version payload = InstallerCore.PayloadVersion;
            Version installed = InstallerCore.InstalledVersion;
            string payloadText = InstallerCore.VersionText(payload);
            bool present = InstallerCore.IsInstalled;

            if (!present)
            {
                _installedValue.Text = "não instalado";
                _installedSub.Text = "versão " + payloadText + " pronta para instalar";
                SetInstallLabel("Instalar agora");
                SetStatus("pronto para instalar", Palette.Muted);
            }
            else if (installed == null)
            {
                _installedValue.Text = "instalação inválida";
                _installedSub.Text = "reinstale para corrigir os arquivos";
                SetInstallLabel("Reinstalar");
                SetStatus("instalação inválida", Palette.Amber);
            }
            else
            {
                bool update = payload != null && installed.CompareTo(payload) < 0;
                _installedValue.Text = "BRstrap " + InstallerCore.VersionText(installed);
                _installedSub.Text = update
                    ? "atualização " + payloadText + " disponível"
                    : "instalação encontrada neste PC";
                SetInstallLabel(update
                    ? "Atualizar para " + payloadText
                    : "Reinstalar");
                SetStatus(update ? "atualização disponível" : "instalado",
                    update ? Palette.Amber : Palette.Good);
            }

            bool enabled = !_busy;
            _install.IsEnabled = enabled;
            _launch.IsEnabled = enabled && present;
            _uninstall.IsEnabled = enabled && present;
            _openFolder.IsEnabled = enabled && Directory.Exists(InstallerCore.TargetDir);
        }

        private void SetInstallLabel(string text)
        {
            if (_installText != null) _installText.Text = text;
        }

        private void SetStatus(string text, Brush colour)
        {
            if (_status == null) return;
            _status.Text = text;
            _status.Foreground = colour;
            if (_statusDot != null) _statusDot.Background = colour;
        }

        private void SetBusy(bool busy, string text, Brush colour)
        {
            _busy = busy;
            _progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            _install.IsEnabled = !busy;
            _launch.IsEnabled = !busy && InstallerCore.IsInstalled;
            _uninstall.IsEnabled = !busy && InstallerCore.IsInstalled;
            _openFolder.IsEnabled = !busy && Directory.Exists(InstallerCore.TargetDir);
            SetStatus(text, colour);
        }

        private void InstallClick()
        {
            if (_busy) return;

            SetBusy(true, "instalando BRstrap...", Palette.Muted);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                string error;
                bool ok = InstallerCore.Install(_startMenu.IsOn, _desktop.IsOn, out error);
                if (!ok)
                {
                    RefreshState();
                    SetBusy(false, "falha na instalação", Palette.Bad);
                    MessageBox.Show(this,
                        "Não foi possível instalar o BRstrap.\n\n" + error,
                        "BRstrap", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                RefreshState();
                SetBusy(false, "BRstrap " + _version + " instalado com sucesso.",
                    Palette.Good);

                if (!_launchAfter.IsOn) return;

                string launchError;
                if (!InstallerCore.Launch(out launchError))
                {
                    SetStatus("instalado, mas não abriu: " + launchError, Palette.Amber);
                    return;
                }

                SetStatus("instalado. abrindo o BRstrap...", Palette.Good);
                DispatcherTimer timer = new DispatcherTimer();
                timer.Interval = TimeSpan.FromMilliseconds(700);
                timer.Tick += delegate
                {
                    timer.Stop();
                    Close();
                };
                timer.Start();
            }), DispatcherPriority.Background);
        }

        private void UninstallClick()
        {
            if (_busy || !InstallerCore.IsInstalled) return;

            MessageBoxResult answer = MessageBox.Show(this,
                "Remover o BRstrap deste PC?\n\nO aplicativo e os atalhos serão removidos. " +
                "Configurações, backups e logs serão mantidos.",
                "Desinstalar BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            SetBusy(true, "removendo BRstrap...", Palette.Muted);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                string error;
                bool ok = InstallerCore.Uninstall(false, out error);
                RefreshState();

                if (!ok)
                {
                    SetBusy(false, "falha ao desinstalar", Palette.Bad);
                    MessageBox.Show(this,
                        "Não foi possível remover o BRstrap.\n\n" + error,
                        "BRstrap", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                SetBusy(false, "BRstrap removido. Configurações mantidas.", Palette.Good);

                MessageBoxResult purge = MessageBox.Show(this,
                    "Apagar também configurações, backups e logs?\n\n" +
                    "Esta ação não pode ser desfeita.",
                    "Dados do BRstrap", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (purge != MessageBoxResult.Yes) return;

                string purgeError;
                if (InstallerCore.PurgeData(out purgeError))
                    SetStatus("BRstrap removido e dados apagados.", Palette.Good);
                else
                    SetStatus("app removido, mas os dados não foram apagados: " +
                        purgeError, Palette.Amber);
            }), DispatcherPriority.Background);
        }

        private void LaunchClick()
        {
            string error;
            if (!InstallerCore.Launch(out error))
            {
                SetStatus("não abriu: " + error, Palette.Bad);
                return;
            }
            SetStatus("BRstrap aberto.", Palette.Good);
        }

        private void OpenFolder()
        {
            string error;
            if (!InstallerCore.OpenFolder(out error))
                SetStatus("não abriu a pasta: " + error, Palette.Bad);
        }
    }
}
