// Borderless Roblox window while Modo Desempenho is on: either fullscreen
// covering the monitor or, with RobloxLowRes, a low-resolution borderless
// Roblox window covered by a topmost, click-through DWM-thumbnail overlay
// that scales it up to the whole monitor, so the game renders far fewer
// pixels while the Windows desktop resolution is never touched and no
// FastFlag is written. The overlay ignores the mouse completely and Roblox
// itself is moved to stay under the real cursor, so clicks and mouse-look
// reach the game natively (no synthetic input). Window style and rectangle
// are saved before changing and restored when the mode turns off, Roblox
// closes, or BRStrap exits. A window already in F11 fullscreen is left
// alone unless RobloxLowRes is on (Roblox may launch fullscreen on its own
// because GlobalBasicSettings has Fullscreen=1).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace BRStrap.Core
{
    internal static class PerformanceDisplay
    {
        private const int PollMs = 70;

        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const int WS_MINIMIZEBOX = 0x00020000;
        private const int WS_MAXIMIZEBOX = 0x00010000;
        private const int WS_SYSMENU = 0x00080000;
        private const int WS_MINIMIZE = 0x20000000;
        private const int WS_MAXIMIZE = 0x01000000;
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_DLGMODALFRAME = 0x00000001;
        private const int WS_EX_WINDOWEDGE = 0x00000100;
        private const int WS_EX_CLIENTEDGE = 0x00000200;
        private const int WS_EX_STATICEDGE = 0x00020000;
        private const int SWP_NOSIZE = 0x0001;
        private const int SWP_NOMOVE = 0x0002;
        private const int SWP_NOZORDER = 0x0004;
        private const int SWP_NOREDRAW = 0x0008;
        private const int SWP_NOACTIVATE = 0x0010;
        private const int SWP_FRAMECHANGED = 0x0020;
        private const int SWP_SHOWWINDOW = 0x0040;
        private const int HWND_TOPMOST = -1;
        private const uint GW_OWNER = 4;
        private const uint GW_HWNDNEXT = 2;
        // A foreign always-on-top window covering at least a quarter of the
        // low-res game area (Discord's in-game overlay, for example) pauses
        // the low-res mode instead of letting the game window chase the cursor
        // underneath it. The taskbar at the screen edge stays well below this.
        private const int ForeignCoverPercent = 25;
        // Polls (~70 ms each) the foreign overlay must stay gone before the
        // low-res mode resumes; avoids resizing back and forth while Roblox
        // and the other overlay regain focus in different ticks.
        private const int ForeignGoneTicks = 8;
        private const uint MONITOR_DEFAULTTOPRIMARY = 1;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int CS_VREDRAW = 0x0001;
        private const int CS_HREDRAW = 0x0002;
        private const int CS_DBLCLKS = 0x0008;
        private const int IDC_ARROW = 32512;
        private const int BLACK_BRUSH = 4;
        private const int ERROR_CLASS_ALREADY_EXISTS = 1410;
        private const int WH_MOUSE_LL = 14;
        private const int HC_ACTION = 0;

        // Roblox-only low-res fullscreen. The overlay is always
        // WS_EX_TRANSPARENT (click-through) and never activates: every mouse
        // message and raw input goes to the real Roblox window underneath,
        // so Roblox's own mouse-look (including shift lock) and UI work
        // untouched. The cursor is Windows' own over Roblox: visible in
        // menus, hidden/confined by Roblox in game.
        private const string OverlayClassName = "BRStrapLowResOverlay";
        private const int VK_RBUTTON = 0x02;
        private const int VK_MBUTTON = 0x04;
        private const int VK_XBUTTON1 = 0x05;
        private const int VK_XBUTTON2 = 0x06;
        // While Roblox is reading camera look (cursor captured/clipped or a
        // look button held), the source window stays put: moving it under the
        // cursor would turn every real mouse delta into a half delta in client
        // pixels, changing the game's sensitivity. It is re-centered under the
        // cursor only when the cursor would leave the window.
        private const int CameraLookEdgePx = 24;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int SW_HIDE = 0;
        private const int SW_SHOWNOACTIVATE = 4;
        private const int DWM_TNP_RECTDESTINATION = 0x00000001;
        private const int DWM_TNP_RECTSOURCE = 0x00000002;
        private const int DWM_TNP_OPACITY = 0x00000004;
        private const int DWM_TNP_VISIBLE = 0x00000008;
        private const int DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010;
        private const int PM_REMOVE = 0x0001;
        private const uint QS_ALLINPUT = 0x04FF;
        private const uint MWMO_INPUTAVAILABLE = 0x0004;
        private const uint WAIT_OBJECT_0 = 0;
        private const uint WAIT_FAILED = 0xFFFFFFFF;

        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public int cbSize;
            public int style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_THUMBNAIL_PROPERTIES
        {
            public int dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
        }

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        private delegate IntPtr MouseHookDelegate(int nCode, IntPtr wParam, IntPtr lParam);

        private sealed class WindowBackup
        {
            public int Style;
            public int ExStyle;
            public RECT Rect;
            public int State;
        }

        // What this module last did to a tracked window.
        internal const int WindowStateFullscreen = 1;
        internal const int WindowStateLowRes = 2;
        internal const int WindowStateUserFullscreen = 3;

        // A window we changed can end up covering its monitor either because
        // we made it borderless fullscreen or because the player switched the
        // low-res window to fullscreen (F11). Only the first case may be
        // converted when "low resolution" is toggled on; a gap here was why
        // enabling the toggle after Modo Desempenho was already on did nothing.
        internal static bool ResolveCoveredWindow(int currentState, bool lowRes, out int nextState)
        {
            nextState = currentState;
            if (currentState == WindowStateFullscreen)
                return lowRes;
            if (currentState == WindowStateLowRes)
            {
                nextState = WindowStateUserFullscreen;
                return false;
            }
            return false;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
        [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after,
            int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] private static extern int GetWindowLong32(IntPtr hWnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")] private static extern int SetWindowLong32(IntPtr hWnd, int index, int value);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")] private static extern bool GetClipCursor(out RECT rect);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook,
            MouseHookDelegate lpfn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int nCode,
            IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG msg, IntPtr hWnd,
            uint filterMin, uint filterMax, uint remove);
        [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref MSG msg);
        [DllImport("user32.dll")] private static extern uint MsgWaitForMultipleObjectsEx(uint count,
            IntPtr[] handles, uint milliseconds, uint wakeMask, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DefWindowProc(IntPtr hWnd,
            uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateWindowEx(
            int exStyle, string className, string windowName, int style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")] private static extern IntPtr LoadCursor(IntPtr instance, IntPtr cursorName);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string moduleName);
        [DllImport("gdi32.dll")] private static extern IntPtr GetStockObject(int index);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr dest, IntPtr src1, IntPtr src2, int mode);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr hWnd, IntPtr region, bool redraw);
        [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr thumbnail);
        [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
        [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail,
            ref DWM_THUMBNAIL_PROPERTIES props);

        private static int GetWindowLong(IntPtr hWnd, int index)
        {
            if (IntPtr.Size == 8) return (int)(long)GetWindowLongPtr64(hWnd, index);
            return GetWindowLong32(hWnd, index);
        }

        private static void SetWindowLong(IntPtr hWnd, int index, int value)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(hWnd, index, new IntPtr(value));
            else SetWindowLong32(hWnd, index, value);
        }

        private static readonly object Gate = new object();
        private static readonly object LogGate = new object();
        private static readonly Queue<KeyValuePair<string, string>> LogQueue =
            new Queue<KeyValuePair<string, string>>();

        private static Thread _worker;
        private static ManualResetEvent _stop;
        private static volatile bool _lowRes;
        private static volatile string _resKey = AutoResolution;
        private static volatile bool _resChanged;

        // Worker-thread state (touched by Shutdown only after the thread joins).
        private static readonly Dictionary<IntPtr, WindowBackup> Backups =
            new Dictionary<IntPtr, WindowBackup>();
        private static readonly HashSet<IntPtr> Handled = new HashSet<IntPtr>();
        private static readonly WndProcDelegate OverlayProc = OverlayWndProc;
        private static readonly MouseHookDelegate HookProc = MouseHookProc;
        private static IntPtr _arrowCursor;
        private static IntPtr _overlay;
        private static IntPtr _overlaySource;
        private static IntPtr _thumbnail;
        private static RECT _overlayMonitor;
        private static bool _overlayShown;
        private static bool _classRegistered;
        private static bool _overlayErrorLogged;
        private static bool _hookWarned;
        private static int _holeX = int.MinValue;
        private static int _holeY = int.MinValue;

        // Worker-thread tracking of the low-res source window: it follows the
        // real cursor so Roblox's own hit-testing and mouse-look line up.
        private static IntPtr _sourceHwnd;
        private static IntPtr _mouseHook;
        private static bool _cameraInput;
        private static RECT _sourceMonitor;
        private static RECT _sourceTarget;
        private static RECT _sourcePosition;
        private static bool _hasSourcePosition;
        private static int _sourceClientW;
        private static int _sourceClientH;
        private static bool _sourceFillsMonitor;
        private static bool _foreignPause;
        private static IntPtr _foreignPausedBy;
        private static int _foreignGoneTicks;
        private static readonly uint CurrentPid = (uint)Process.GetCurrentProcess().Id;

        public static bool IsEnabled
        {
            get { return _worker != null; }
        }

        // True when the window rectangle completely fills the monitor rectangle
        // (a few pixels of slack cover the usual invisible fullscreen borders).
        internal static bool CoversMonitor(int wl, int wt, int wr, int wb,
            int ml, int mt, int mr, int mb)
        {
            const int slack = 2;
            if (wr <= wl || wb <= wt || mr <= ml || mb <= mt) return false;
            return wl <= ml + slack && wt <= mt + slack &&
                wr >= mr - slack && wb >= mb - slack;
        }

        private static bool CoversMonitor(RECT window, RECT monitor)
        {
            return CoversMonitor(window.Left, window.Top, window.Right, window.Bottom,
                monitor.Left, monitor.Top, monitor.Right, monitor.Bottom);
        }

        private static bool SameRect(RECT a, RECT b)
        {
            return a.Left == b.Left && a.Top == b.Top &&
                a.Right == b.Right && a.Bottom == b.Bottom;
        }

        // "auto" keeps the old adaptive choice (~half the monitor, at most
        // 1280x720); any explicit "WIDTHxHEIGHT" is stretched to fill the
        // monitor without touching the Windows display resolution.
        internal const string AutoResolution = "auto";

        internal static bool TryParseResolution(string key, out int width, out int height)
        {
            width = 0; height = 0;
            if (string.IsNullOrEmpty(key)) return false;
            string text = key.Trim().ToLowerInvariant();
            int x = text.IndexOf('x');
            if (x <= 0 || x != text.LastIndexOf('x') || x >= text.Length - 1) return false;
            int w, h;
            if (!int.TryParse(text.Substring(0, x), NumberStyles.None,
                    CultureInfo.InvariantCulture, out w)) return false;
            if (!int.TryParse(text.Substring(x + 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out h)) return false;
            if (w < 640 || h < 360 || w > 7680 || h > 4320) return false;
            if ((w & 1) != 0 || (h & 1) != 0) return false;
            width = w;
            height = h;
            return true;
        }

        internal static string NormalizeResolution(string key)
        {
            int w, h;
            if (TryParseResolution(key, out w, out h))
                return w.ToString(CultureInfo.InvariantCulture) + "x" +
                    h.ToString(CultureInfo.InvariantCulture);
            return AutoResolution;
        }

        // Low-resolution Roblox-only window: roughly half the monitor, capped
        // at 1280 px wide, proportional and even-sized, centered on the
        // monitor. Returns false on small monitors where shrinking would make
        // the game too tiny (fullscreen is used instead).
        internal static bool TryGetLowResRect(int ml, int mt, int mr, int mb,
            out int x, out int y, out int w, out int h)
        {
            x = 0; y = 0; w = 0; h = 0;
            int monW = mr - ml;
            int monH = mb - mt;
            if (monW < 1280 || monH < 720) return false;

            int targetW = Math.Min(monW / 2, 1280);
            if ((targetW & 1) != 0) targetW--;
            int targetH = (int)Math.Round((double)targetW * monH / monW);
            if ((targetH & 1) != 0) targetH--;

            return FitLowResRect(ml, mt, mr, mb, targetW, targetH,
                out x, out y, out w, out h);
        }

        // Chooses the low-res rectangle for the selected resolution key
        // ("auto" or an explicit even WIDTHxHEIGHT that fits the monitor).
        internal static bool TryGetLowResRectForKey(int ml, int mt, int mr, int mb,
            string key, out int x, out int y, out int w, out int h)
        {
            x = 0; y = 0; w = 0; h = 0;
            string text = key == null ? string.Empty : key.Trim();
            if (text.Length == 0 || string.Equals(text, AutoResolution, StringComparison.OrdinalIgnoreCase))
                return TryGetLowResRect(ml, mt, mr, mb, out x, out y, out w, out h);
            int rw, rh;
            if (!TryParseResolution(text, out rw, out rh)) return false;
            return FitLowResRect(ml, mt, mr, mb, rw, rh, out x, out y, out w, out h);
        }

        private static bool FitLowResRect(int ml, int mt, int mr, int mb,
            int width, int height, out int x, out int y, out int w, out int h)
        {
            x = 0; y = 0; w = 0; h = 0;
            int monW = mr - ml;
            int monH = mb - mt;
            if (monW <= 0 || monH <= 0) return false;
            if (width < 640 || height < 360) return false;
            if (width > monW || height > monH) return false;
            if ((width & 1) != 0 || (height & 1) != 0) return false;
            x = ml + (monW - width) / 2;
            y = mt + (monH - height) / 2;
            w = width;
            h = height;
            return true;
        }

        // Where to place the low-res Roblox window so the real cursor (at
        // cursorX,cursorY) is over the Roblox client pixel that the stretched
        // thumbnail shows at that same screen position: cursor minus its
        // scaled-down offset inside the client area, clamped to the monitor.
        // Then WindowFromPoint, WM_MOUSEMOVE, raw input and Roblox's own
        // mouse-look all use the real cursor natively, including shift lock.
        // Returns the top-left of the client area; the window itself gets
        // this position.
        internal static void GetSourceOrigin(int cursorX, int cursorY,
            int clientW, int clientH, int ml, int mt, int mr, int mb,
            out int x, out int y)
        {
            x = ml;
            y = mt;
            int monW = mr - ml;
            int monH = mb - mt;
            if (monW <= 0 || monH <= 0 || clientW <= 0 || clientH <= 0) return;

            int relX = cursorX - ml;
            if (relX < 0) relX = 0; else if (relX >= monW) relX = monW - 1;
            int relY = cursorY - mt;
            if (relY < 0) relY = 0; else if (relY >= monH) relY = monH - 1;

            int localX = (int)((long)relX * clientW / monW);
            if (localX >= clientW) localX = clientW - 1;
            int localY = (int)((long)relY * clientH / monH);
            if (localY >= clientH) localY = clientH - 1;

            x = ml + relX - localX;
            y = mt + relY - localY;
        }

        // Starts or stops watching the Roblox window. Disabling restores the
        // original style and rectangle of every window this module changed.
        // Calling SetEnabled(true, ..., lowRes) again while active switches
        // between fullscreen and the low-resolution window on the next tick.
        public static void SetEnabled(bool enable, bool announce, bool lowRes)
        {
            SetEnabled(enable, announce, lowRes, AutoResolution);
        }

        public static void SetEnabled(bool enable, bool announce, bool lowRes, string resolution)
        {
            if (!enable)
            {
                _lowRes = false;
                _resChanged = false;
                Shutdown(announce);
                return;
            }

            string key = NormalizeResolution(resolution);
            lock (Gate)
            {
                if (_worker != null)
                {
                    if (_lowRes == lowRes && _resKey == key) return;
                    _lowRes = lowRes;
                    _resKey = key;
                    _resChanged = true;
                    QueueLog("INFO", lowRes ? Locale.L(
                        "janela: Roblox renderiza em baixa resolução ampliada para cobrir a tela inteira (só o Roblox; Windows não muda)",
                        "window: Roblox renders at low resolution scaled up to cover the whole screen (Roblox only; Windows unchanged)",
                        "ventana: Roblox renderiza en baja resolución ampliada para cubrir toda la pantalla (solo Roblox; Windows no cambia)")
                        : Locale.L(
                        "janela: Roblox volta para tela cheia sem bordas",
                        "window: Roblox returns to borderless fullscreen",
                        "ventana: Roblox vuelve a pantalla completa sin bordes"));
                    return;
                }

                ManualResetEvent stop = new ManualResetEvent(false);
                _stop = stop;
                _lowRes = lowRes;
                _resKey = key;
                _resChanged = false;
                _overlayErrorLogged = false;
                if (announce)
                    QueueLog("INFO", lowRes
                        ? Locale.L(
                            "janela: Roblox em foco renderiza em baixa resolução ampliada para cobrir a tela inteira " +
                            "(até 1280 px de largura); o Windows continua na resolução normal",
                            "window: focused Roblox renders at low resolution scaled up to cover the whole screen " +
                            "(up to 1280 px wide); Windows stays at the normal resolution",
                            "ventana: Roblox enfocado renderiza en baja resolución ampliada para cubrir toda la pantalla " +
                            "(hasta 1280 px de ancho); Windows sigue en la resolución normal")
                        : Locale.L(
                            "janela: Roblox em foco vira tela cheia sem bordas; " +
                            "o Windows continua na resolução normal (o BRstrap não mexe em flags)",
                            "window: focused Roblox becomes borderless fullscreen; " +
                            "Windows stays at the normal resolution (BRstrap does not touch flags)",
                            "ventana: Roblox enfocado pasa a pantalla completa sin bordes; " +
                            "Windows sigue en la resolución normal (BRstrap no toca flags)"));

                Thread thread = new Thread(delegate() { WorkerLoop(stop); });
                thread.IsBackground = true;
                thread.Name = "BRStrap perf window";
                _worker = thread;
                thread.Start();
            }
        }

        public static void Shutdown(bool announce)
        {
            Thread thread;
            ManualResetEvent stop;
            lock (Gate)
            {
                thread = _worker;
                stop = _stop;
                _worker = null;
                _stop = null;
                if (stop != null) stop.Set();
            }

            if (thread != null && thread != Thread.CurrentThread)
                try { thread.Join(4000); } catch (Exception) { }
            if (stop != null)
                try { stop.Close(); } catch (Exception) { }

            _foreignPause = false;
            _foreignPausedBy = IntPtr.Zero;
            _foreignGoneTicks = 0;
            lock (Gate)
            {
                RestoreAll();
            }
        }

        public static void DrainLogs(Action<string, string> log)
        {
            if (log == null) return;
            while (true)
            {
                KeyValuePair<string, string> item;
                lock (LogGate)
                {
                    if (LogQueue.Count == 0) return;
                    item = LogQueue.Dequeue();
                }
                try { log(item.Key, item.Value); } catch (Exception) { }
            }
        }

        private static void QueueLog(string level, string text)
        {
            lock (LogGate)
            {
                LogQueue.Enqueue(new KeyValuePair<string, string>(level, text));
                if (LogQueue.Count > 64) LogQueue.Dequeue();
            }
        }

        private static void WorkerLoop(ManualResetEvent stop)
        {
            try
            {
                while (!stop.WaitOne(0))
                {
                    try
                    {
                        Tick();
                    }
                    catch (Exception ex)
                    {
                        QueueLog("WARN", Locale.L("janela: ", "window: ", "ventana: ") + ex.Message);
                        if (PumpUntil(stop, 500)) return;
                        continue;
                    }
                    if (PumpUntil(stop, PollMs)) return;
                }
            }
            finally
            {
                DestroyOverlay();
            }
        }

        // Pumps the overlay window messages while waiting for the next tick,
        // so mouse clicks and cursor changes are handled without waiting for
        // the 70 ms poll. The low-level mouse hook callback runs on this
        // thread, so the wait must wake for messages too: blocking only on
        // the stop event delayed every mouse event by the wait interval and
        // made the camera in low resolution feel slower. Returns true when
        // shutdown was requested.
        private static bool PumpUntil(ManualResetEvent stop, int timeoutMs)
        {
            int deadline = Environment.TickCount + timeoutMs;
            IntPtr[] handles = new IntPtr[] { stop.SafeWaitHandle.DangerousGetHandle() };
            while (true)
            {
                MSG msg;
                while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
                if (stop.WaitOne(0)) return true;
                int remaining = deadline - Environment.TickCount;
                if (remaining <= 0) return false;
                uint wait = MsgWaitForMultipleObjectsEx(1, handles, (uint)remaining,
                    QS_ALLINPUT, MWMO_INPUTAVAILABLE);
                if (wait == WAIT_OBJECT_0) return true;
                if (wait == WAIT_FAILED)
                {
                    if (stop.WaitOne(Math.Min(remaining, 8))) return true;
                }
            }
        }

        // ---- External always-on-top overlays (Discord, etc.) ---------------

        private static void SetForeignPause(bool pause, IntPtr foreign, bool log)
        {
            if (_foreignPause == pause)
            {
                if (pause) _foreignPausedBy = foreign;
                return;
            }
            _foreignPause = pause;
            _foreignPausedBy = pause ? foreign : IntPtr.Zero;
            _foreignGoneTicks = 0;
            if (!log) return;
            QueueLog("INFO", pause
                ? Locale.L(
                    "janela: outra janela sempre no topo cobre o Roblox (ex.: overlay do Discord); baixa resolução pausada e o jogo fica em tela cheia sem bordas até ela sumir",
                    "window: another always-on-top window covers Roblox (e.g. Discord overlay); low resolution paused and the game stays borderless fullscreen until it goes away",
                    "ventana: otra ventana siempre encima cubre Roblox (p. ej., overlay de Discord); baja resolución pausada y el juego queda en pantalla completa sin bordes hasta que desaparezca")
                : Locale.L(
                    "janela: overlay externo sumiu; baixa resolução retomada",
                    "window: external overlay is gone; low resolution resumed",
                    "ventana: el overlay externo desapareció; se reanudó la baja resolución"));
        }

        private static bool IsForeignOverlayWindow(IntPtr candidate, IntPtr game, uint gamePid, uint ownPid)
        {
            if (candidate == IntPtr.Zero || !IsWindow(candidate) ||
                candidate == game || candidate == _overlay)
                return false;
            if (!IsWindowVisible(candidate) || IsIconic(candidate)) return false;
            if ((GetWindowLong(candidate, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0) return false;
            uint pid = 0;
            GetWindowThreadProcessId(candidate, out pid);
            if (pid == gamePid || pid == ownPid) return false;
            return true;
        }

        internal static IntPtr FindForeignOverlayAbove(IntPtr game, uint gamePid, RECT rect)
        {
            return FindForeignOverlayAbove(game, gamePid, rect, CurrentPid);
        }

        // Walks the always-on-top band from the front window down to the game
        // window and returns the first foreign window covering at least
        // ForeignCoverPercent of rect. The taskbar, invisible helper windows
        // and small always-on-top tools stay below the threshold.
        internal static IntPtr FindForeignOverlayAbove(IntPtr game, uint gamePid,
            int left, int top, int right, int bottom, uint ownPid)
        {
            RECT rect = new RECT();
            rect.Left = left; rect.Top = top; rect.Right = right; rect.Bottom = bottom;
            return FindForeignOverlayAbove(game, gamePid, rect, ownPid);
        }

        internal static IntPtr FindForeignOverlayAbove(IntPtr game, uint gamePid, RECT rect, uint ownPid)
        {
            long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
            if (area <= 0) return IntPtr.Zero;
            IntPtr h = GetTopWindow(IntPtr.Zero);
            int guard = 0;
            while (h != IntPtr.Zero && guard++ < 4096)
            {
                if (h == game) break;
                if (IsForeignOverlayWindow(h, game, gamePid, ownPid))
                {
                    RECT r;
                    if (GetWindowRect(h, out r) &&
                        IsForeignCoverEnough(OverlapPercent(r.Left, r.Top, r.Right, r.Bottom,
                            rect.Left, rect.Top, rect.Right, rect.Bottom)))
                        return h;
                }
                h = GetWindow(h, GW_HWNDNEXT);
            }
            return IntPtr.Zero;
        }

        // Percentage (0-100) of the reference rectangle covered by other.
        internal static int OverlapPercent(int ol, int ot, int or, int ob,
            int rl, int rt, int rr, int rb)
        {
            long refArea = (long)(rr - rl) * (rb - rt);
            if (refArea <= 0) return 0;
            if (or <= ol || ob <= ot) return 0;
            int il = ol > rl ? ol : rl;
            int it = ot > rt ? ot : rt;
            int ir = or < rr ? or : rr;
            int ib = ob < rb ? ob : rb;
            if (ir <= il || ib <= it) return 0;
            long overlap = (long)(ir - il) * (ib - it);
            int percent = (int)(overlap * 100 / refArea);
            return percent > 100 ? 100 : percent;
        }

        internal static bool IsForeignCoverEnough(int percent)
        {
            return percent >= ForeignCoverPercent;
        }

        private static void Tick()
        {
            uint gamePid;
            bool focusedAny;
            IntPtr hwnd = FindGameWindow(out gamePid, out focusedAny);
            CleanupDead();

            if (hwnd == IntPtr.Zero || !focusedAny)
            {
                HideOverlay(false, false);
                return;
            }

            bool primary;
            RECT monitor = MonitorRect(hwnd, out primary);
            if (!primary || monitor.Right <= monitor.Left || monitor.Bottom <= monitor.Top)
            {
                HideOverlay(true, false);
                return;
            }

            RECT window;
            if (!GetWindowRect(hwnd, out window))
            {
                HideOverlay(false, false);
                return;
            }

            // Low-res target for this tick is computed before the covered
            // check: a chosen resolution equal to the monitor fills it with
            // no scaling, and must stay in low-res state so picking a
            // smaller resolution later still applies.
            bool lowRes = _lowRes;
            RECT target = monitor;
            bool fills = false;
            if (lowRes)
            {
                int lx, ly, lw, lh;
                if (TryGetLowResRectForKey(monitor.Left, monitor.Top, monitor.Right,
                    monitor.Bottom, _resKey, out lx, out ly, out lw, out lh))
                {
                    target.Left = lx;
                    target.Top = ly;
                    target.Right = lx + lw;
                    target.Bottom = ly + lh;
                    fills = CoversMonitor(target, monitor);
                }
                else
                {
                    lowRes = false;
                }
            }

            // Low-res pauses while another app's always-on-top window (such as
            // Discord's in-game overlay) sits over the Roblox area: the game
            // window stays still as normal borderless fullscreen instead of
            // being shrunk and dragged around under the cursor, which made the
            // external overlay jump with it. It resumes when that window goes
            // away.
            bool pauseForeign = false;
            if (!lowRes || fills)
            {
                if (_foreignPause) SetForeignPause(false, IntPtr.Zero, lowRes);
            }
            else if (_foreignPause)
            {
                if (IsForeignOverlayWindow(_foreignPausedBy, hwnd, gamePid, CurrentPid))
                {
                    _foreignGoneTicks = 0;
                    pauseForeign = true;
                }
                else if (++_foreignGoneTicks < ForeignGoneTicks)
                {
                    // Grace period: the other overlay may just be hidden
                    // while Roblox regains focus and about to show again.
                    pauseForeign = true;
                }
                else
                {
                    SetForeignPause(false, IntPtr.Zero, true);
                }
            }

            bool resChanged = _resChanged;
            _resChanged = false;

            WindowBackup backup;
            bool tracked = Backups.TryGetValue(hwnd, out backup);
            if (CoversMonitor(window, monitor))
            {
                if (!tracked)
                {
                    if (!lowRes)
                    {
                        // Already fullscreen before this module touched it
                        // (F11): remember it so leaving fullscreen is not
                        // undone by us.
                        Handled.Add(hwnd);
                        HideOverlay(true, false);
                        return;
                    }
                    // Low-res is requested: Roblox may have launched
                    // fullscreen on its own (GlobalBasicSettings has
                    // Fullscreen=1), so convert it below.
                }
                else
                {
                    // An explicit resolution/mode change wins over a
                    // previous F11 fullscreen or a monitor-sized low-res
                    // choice made earlier.
                    if (lowRes && resChanged &&
                        (backup.State == WindowStateUserFullscreen ||
                         (backup.State == WindowStateLowRes && _sourceFillsMonitor && !fills)))
                        backup.State = WindowStateFullscreen;
                    if (lowRes && fills && backup.State == WindowStateLowRes)
                    {
                        ApplyBorderless(hwnd, monitor, true);
                        backup.State = WindowStateLowRes;
                        _sourceFillsMonitor = true;
                        HideOverlay(true, false);
                        return;
                    }
                    int nextState;
                    if (!ResolveCoveredWindow(backup.State, lowRes, out nextState))
                    {
                        backup.State = nextState;
                        _sourceFillsMonitor = false;
                        HideOverlay(true, false);
                        return;
                    }
                    // Tracked and last made fullscreen by us while low-res
                    // was off, or reset by an explicit change: fall through
                    // to convert it to the low-res rectangle plus overlay.
                }
            }

            if (!pauseForeign && lowRes && !fills)
            {
                // Only windows above the low-res Roblox rectangle count: the
                // centered target before the first shrink, the real current
                // window while it is following the cursor.
                RECT probe = tracked && backup.State == WindowStateLowRes ? window : target;
                IntPtr foreign = FindForeignOverlayAbove(hwnd, gamePid, probe);
                if (foreign != IntPtr.Zero)
                {
                    SetForeignPause(true, foreign, true);
                    pauseForeign = true;
                }
            }
            if (pauseForeign)
            {
                if (!tracked && !CoversMonitor(window, monitor))
                {
                    SaveBackup(hwnd, window);
                    backup = Backups[hwnd];
                    tracked = true;
                    Handled.Add(hwnd);
                    QueueLog("INFO", Locale.L(
                        "janela: Roblox em modo janela -> tela cheia sem bordas (só a janela do Roblox)",
                        "window: Roblox in windowed mode -> borderless fullscreen (Roblox window only)",
                        "ventana: Roblox en modo ventana -> pantalla completa sin bordes (solo la ventana de Roblox)"));
                }
                if (tracked && backup.State != WindowStateUserFullscreen)
                {
                    ApplyBorderless(hwnd, monitor, true);
                    backup.State = WindowStateFullscreen;
                }
                _sourceFillsMonitor = false;
                HideOverlay(true, false);
                return;
            }

            // Windowed while focused: convert once per window to a borderless
            // window (covering the monitor, or the smaller low-res rectangle
            // scaled up by the overlay when RobloxLowRes is on). If the client
            // resets its own size/style (graphics init, leaving F11), fit it
            // back the same way without overwriting the first saved original.
            // The backup map (not the Handled set) decides whether there is an
            // original rect to save.
            if (!tracked)
            {
                SaveBackup(hwnd, window);
                backup = Backups[hwnd];
                Handled.Add(hwnd);
                QueueLog("INFO", lowRes
                    ? Locale.L(
                        "janela: Roblox -> renderização em baixa resolução ampliada para cobrir a tela inteira (só a janela do Roblox)",
                        "window: Roblox -> low-resolution rendering scaled up to cover the whole screen (Roblox window only)",
                        "ventana: Roblox -> renderizado en baja resolución ampliado para cubrir toda la pantalla (solo la ventana de Roblox)")
                    : Locale.L(
                        "janela: Roblox em modo janela -> tela cheia sem bordas (só a janela do Roblox)",
                        "window: Roblox in windowed mode -> borderless fullscreen (Roblox window only)",
                        "ventana: Roblox en modo ventana -> pantalla completa sin bordes (solo la ventana de Roblox)"));
            }
            ApplyBorderless(hwnd, target, !lowRes || fills);
            backup.State = lowRes ? WindowStateLowRes : WindowStateFullscreen;
            _sourceFillsMonitor = lowRes && fills;
            if (lowRes && !fills) ShowOverlay(hwnd, monitor, target);
            else HideOverlay(true, false);
        }

        private static void RestoreAll()
        {
            List<IntPtr> handles = new List<IntPtr>(Backups.Keys);
            for (int i = 0; i < handles.Count; i++)
            {
                IntPtr h = handles[i];
                if (!IsWindow(h)) continue;
                RestoreWindow(h, Backups[h]);
            }
            Backups.Clear();
            Handled.Clear();
            _sourceFillsMonitor = false;
        }

        private static void CleanupDead()
        {
            if (Backups.Count > 0)
            {
                List<IntPtr> dead = new List<IntPtr>();
                foreach (KeyValuePair<IntPtr, WindowBackup> pair in Backups)
                    if (!IsWindow(pair.Key)) dead.Add(pair.Key);
                for (int i = 0; i < dead.Count; i++)
                {
                    Backups.Remove(dead[i]);
                    Handled.Remove(dead[i]);
                }
            }
            if (Handled.Count > 0)
            {
                List<IntPtr> gone = new List<IntPtr>();
                foreach (IntPtr h in Handled)
                    if (!IsWindow(h)) gone.Add(h);
                for (int i = 0; i < gone.Count; i++) Handled.Remove(gone[i]);
            }
            if (_overlaySource != IntPtr.Zero && !IsWindow(_overlaySource))
                HideOverlay(true, false);
        }

        // ---- Low-resolution full-screen overlay (DWM thumbnail) -------------

        private static bool EnsureOverlay()
        {
            if (_overlay != IntPtr.Zero && IsWindow(_overlay)) return true;
            _overlay = IntPtr.Zero;
            if (!_classRegistered)
            {
                IntPtr instance = GetModuleHandle(null);
                _arrowCursor = LoadCursor(IntPtr.Zero, new IntPtr(IDC_ARROW));
                WNDCLASSEX wc = new WNDCLASSEX();
                wc.cbSize = Marshal.SizeOf(typeof(WNDCLASSEX));
                wc.style = CS_DBLCLKS | CS_HREDRAW | CS_VREDRAW;
                wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(OverlayProc);
                wc.hInstance = instance;
                wc.hCursor = _arrowCursor;
                wc.hbrBackground = GetStockObject(BLACK_BRUSH);
                wc.lpszClassName = OverlayClassName;
                ushort atom = RegisterClassEx(ref wc);
                if (atom == 0)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != ERROR_CLASS_ALREADY_EXISTS)
                    {
                        LogOverlayError(Locale.L(
                            "janela: não foi possível registrar a janela de ampliação (erro ",
                            "window: could not register the scaling window (error ",
                            "ventana: no se pudo registrar la ventana de ampliación (error ") +
                            err.ToString() + ")");
                        return false;
                    }
                }
                _classRegistered = true;
            }

            // WS_EX_TRANSPARENT from the start: the overlay is purely visual
            // (DWM thumbnail) and never receives mouse messages, hit-tests or
            // activation. Roblox itself is always the window under the mouse.
            IntPtr hwnd = CreateWindowEx(
                WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
                OverlayClassName, string.Empty, WS_POPUP, 0, 0, 1, 1,
                IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
            if (hwnd == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                LogOverlayError(Locale.L(
                    "janela: não foi possível criar a janela de ampliação (erro ",
                    "window: could not create the scaling window (error ",
                    "ventana: no se pudo crear la ventana de ampliación (error ") +
                    err.ToString() + ")");
                return false;
            }
            _overlay = hwnd;
            _overlayShown = false;
            _holeX = int.MinValue;
            _holeY = int.MinValue;
            return true;
        }

        private static void LogOverlayError(string what)
        {
            if (_overlayErrorLogged) return;
            _overlayErrorLogged = true;
            QueueLog("WARN", what + Locale.L(
                "; o Roblox fica em tela cheia sem ampliação",
                "; Roblox stays fullscreen without scaling",
                "; Roblox queda en pantalla completa sin ampliación"));
        }

        private static bool EnsureHook()
        {
            if (_mouseHook != IntPtr.Zero) return true;
            IntPtr hook = SetWindowsHookEx(WH_MOUSE_LL, HookProc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero)
            {
                if (!_hookWarned)
                {
                    _hookWarned = true;
                    QueueLog("WARN", Locale.L(
                        "janela: não foi possível seguir o mouse em tempo real (gancho do mouse); a janela é reposicionada a cada leitura",
                        "window: could not follow the mouse in real time (mouse hook); the window is repositioned on every poll",
                        "ventana: no se pudo seguir el mouse en tiempo real (gancho del mouse); la ventana se reposiciona en cada lectura"));
                }
                return false;
            }
            _mouseHook = hook;
            return true;
        }

        private static void StopTracking()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
            _sourceHwnd = IntPtr.Zero;
            _hasSourcePosition = false;
            _sourceClientW = 0;
            _sourceClientH = 0;
            _cameraInput = false;
        }

        // Shows the topmost click-through overlay covering the monitor with
        // the Roblox window's low-resolution client area stretched to fill
        // it. Only a DWM thumbnail is used: no display mode/resolution
        // change and no FastFlag. The real Roblox window is moved to sit
        // under the real cursor so the game receives native mouse input.
        private static void ShowOverlay(IntPtr source, RECT monitor, RECT target)
        {
            if (!EnsureOverlay()) return;
            int mw = monitor.Right - monitor.Left;
            int mh = monitor.Bottom - monitor.Top;
            if (mw <= 0 || mh <= 0) return;

            RECT client;
            if (!GetClientRect(source, out client)) return;
            int cw = client.Right - client.Left;
            int ch = client.Bottom - client.Top;
            if (cw <= 0 || ch <= 0) return;

            if (_overlaySource != source || _thumbnail == IntPtr.Zero)
            {
                ReleaseThumbnail();
                IntPtr thumb;
                int hr = DwmRegisterThumbnail(_overlay, source, out thumb);
                if (hr != 0 || thumb == IntPtr.Zero)
                {
                    LogOverlayError(Locale.L(
                        "janela: não foi possível ampliar a baixa resolução (DWM 0x",
                        "window: could not scale up the low resolution (DWM 0x",
                        "ventana: no se pudo ampliar la baja resolución (DWM 0x") +
                        ((uint)hr).ToString("X8") + ")");
                    return;
                }
                _thumbnail = thumb;
                _overlaySource = source;
                QueueLog("INFO", Locale.L(
                    "janela: baixa resolução ampliada para cobrir a tela inteira (imagem esticada; o Windows continua na resolução normal)",
                    "window: low resolution scaled up to cover the whole screen (stretched image; Windows stays at the normal resolution)",
                    "ventana: baja resolución ampliada para cubrir toda la pantalla (imagen estirada; Windows sigue en la resolución normal)"));
            }

            if (!_overlayShown || !SameRect(_overlayMonitor, monitor))
            {
                _overlayMonitor = monitor;
                SetWindowPos(_overlay, new IntPtr(HWND_TOPMOST), monitor.Left, monitor.Top,
                    mw, mh, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                ShowWindow(_overlay, SW_SHOWNOACTIVATE);
                _overlayShown = true;
            }

            DWM_THUMBNAIL_PROPERTIES props = new DWM_THUMBNAIL_PROPERTIES();
            props.dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_RECTSOURCE | DWM_TNP_OPACITY |
                DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY;
            props.rcDestination.Left = 0;
            props.rcDestination.Top = 0;
            props.rcDestination.Right = mw;
            props.rcDestination.Bottom = mh;
            props.rcSource.Left = 0;
            props.rcSource.Top = 0;
            props.rcSource.Right = cw;
            props.rcSource.Bottom = ch;
            props.opacity = 255;
            props.fVisible = true;
            props.fSourceClientAreaOnly = true;
            int updateHr = DwmUpdateThumbnailProperties(_thumbnail, ref props);
            if (updateHr != 0)
            {
                LogOverlayError(Locale.L(
                    "janela: não foi possível ampliar a baixa resolução (DWM 0x",
                    "window: could not scale up the low resolution (DWM 0x",
                    "ventana: no se pudo ampliar la baja resolución (DWM 0x") +
                    ((uint)updateHr).ToString("X8") + ")");
                StopTracking();
                ReleaseThumbnail();
                if (_overlayShown)
                {
                    ShowWindow(_overlay, SW_HIDE);
                    _overlayShown = false;
                }
                return;
            }

            bool freshSource = _sourceHwnd != source || !_hasSourcePosition ||
                _sourceClientW != cw || _sourceClientH != ch || !SameRect(_sourceMonitor, monitor);
            _sourceHwnd = source;
            _sourceMonitor = monitor;
            _sourceTarget = target;
            _sourceClientW = cw;
            _sourceClientH = ch;
            if (freshSource)
            {
                _sourcePosition = target;
                _hasSourcePosition = false;
                _cameraInput = false;
            }
            EnsureHook();
            FollowCursor();
        }

        // True while Roblox is in mouse-look / captured-cursor mode: the
        // cursor is clipped anywhere inside the monitor (shift lock, first
        // person, LockCenter) or a look button (right/middle/side) is held.
        // Moving the source window during this state would shrink the
        // client-pixel delta the camera receives and change the game's
        // sensitivity, so it stays fixed.
        private static bool IsCameraInputActive()
        {
            RECT clip;
            if (GetClipCursor(out clip))
            {
                RECT mon = _sourceMonitor;
                if (clip.Right <= clip.Left || clip.Bottom <= clip.Top) return true;
                if (clip.Left > mon.Left || clip.Top > mon.Top ||
                    clip.Right < mon.Right || clip.Bottom < mon.Bottom) return true;
            }
            if ((GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0) return true;
            if ((GetAsyncKeyState(VK_MBUTTON) & 0x8000) != 0) return true;
            if ((GetAsyncKeyState(VK_XBUTTON1) & 0x8000) != 0) return true;
            if ((GetAsyncKeyState(VK_XBUTTON2) & 0x8000) != 0) return true;
            return false;
        }

        // Keeps the low-res Roblox window positioned so the screen point
        // under the real cursor lands on the client pixel that the thumbnail
        // shows there. Called from the low-level mouse hook (instant, before
        // the game reads the mouse) and from every poll as a fallback.
        // While Roblox is reading camera look the window is held still until
        // the cursor approaches an edge, then centered in one jump, so the
        // cursor's client-pixel movement (and the game's sensitivity) stays
        // identical to fullscreen.
        private static void FollowCursor()
        {
            if (!_overlayShown || _sourceHwnd == IntPtr.Zero || !IsWindow(_sourceHwnd)) return;
            int cw = _sourceClientW;
            int ch = _sourceClientH;
            if (cw <= 0 || ch <= 0) return;
            POINT cursor;
            if (!GetCursorPos(out cursor)) return;
            UpdateCursorHole(cursor.X, cursor.Y);
            bool camera = IsCameraInputActive();
            if (camera)
            {
                if (!_cameraInput)
                {
                    // Entering mouse look: center the window under the cursor
                    // once so there is room to look in every direction.
                    _cameraInput = true;
                    MoveSourceUnderCursor(cursor.X, cursor.Y, cw, ch);
                    return;
                }
                if (_hasSourcePosition &&
                    cursor.X >= _sourcePosition.Left + CameraLookEdgePx &&
                    cursor.X < _sourcePosition.Right - CameraLookEdgePx &&
                    cursor.Y >= _sourcePosition.Top + CameraLookEdgePx &&
                    cursor.Y < _sourcePosition.Bottom - CameraLookEdgePx)
                    return;
                MoveSourceUnderCursor(cursor.X, cursor.Y, cw, ch);
                return;
            }
            if (_cameraInput)
            {
                _cameraInput = false;
                MoveSourceUnderCursor(cursor.X, cursor.Y, cw, ch);
                return;
            }
            MoveSourceUnderCursor(cursor.X, cursor.Y, cw, ch);
        }

        private static void MoveSourceUnderCursor(int cursorX, int cursorY, int cw, int ch)
        {
            int x, y;
            GetSourceOrigin(cursorX, cursorY, cw, ch,
                _sourceMonitor.Left, _sourceMonitor.Top, _sourceMonitor.Right, _sourceMonitor.Bottom,
                out x, out y);
            if (_hasSourcePosition && _sourcePosition.Left == x && _sourcePosition.Top == y)
                return;
            RECT current;
            if (GetWindowRect(_sourceHwnd, out current) &&
                current.Left == x && current.Top == y)
            {
                _sourcePosition = current;
                _hasSourcePosition = true;
                return;
            }
            SetWindowPos(_sourceHwnd, IntPtr.Zero, x, y, 0, 0,
                SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            _sourcePosition.Left = x;
            _sourcePosition.Top = y;
            _sourcePosition.Right = x + cw;
            _sourcePosition.Bottom = y + ch;
            _hasSourcePosition = true;
        }

        // Tiny hole in the overlay centered on the real cursor: WindowFromPoint
        // (used by games to check whether the mouse is over their window)
        // reports the Roblox window underneath, which we just moved so the
        // cursor is over the corresponding low-res pixel. The few raw pixels
        // revealed under the cursor are indistinguishable while playing and
        // the overlay still ignores the mouse (WS_EX_TRANSPARENT), so input
        // reaches Roblox natively in menus, shift lock and normal mouse-look.
        private static void UpdateCursorHole(int cursorX, int cursorY)
        {
            if (_overlay == IntPtr.Zero || !_overlayShown) return;
            int w = _overlayMonitor.Right - _overlayMonitor.Left;
            int h = _overlayMonitor.Bottom - _overlayMonitor.Top;
            if (w <= 0 || h <= 0) return;
            int hx = cursorX - _overlayMonitor.Left;
            int hy = cursorY - _overlayMonitor.Top;
            if (hx == _holeX && hy == _holeY) return;
            _holeX = hx;
            _holeY = hy;

            int left = hx - 2;
            int top = hy - 2;
            int right = hx + 3;
            int bottom = hy + 3;
            if (left < 0) left = 0;
            if (top < 0) top = 0;
            if (right > w) right = w;
            if (bottom > h) bottom = h;
            if (right <= left || bottom <= top) return;

            IntPtr full = CreateRectRgn(0, 0, w, h);
            IntPtr hole = CreateRectRgn(left, top, right, bottom);
            if (full == IntPtr.Zero || hole == IntPtr.Zero)
            {
                if (full != IntPtr.Zero) DeleteObject(full);
                if (hole != IntPtr.Zero) DeleteObject(hole);
                return;
            }
            int combined = CombineRgn(full, full, hole, 4); // RGN_DIFF
            DeleteObject(hole);
            if (combined == 0)
            {
                DeleteObject(full);
                return;
            }
            if (SetWindowRgn(_overlay, full, true) == 0)
                DeleteObject(full);
        }

        private static IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= HC_ACTION && _overlayShown && _mouseHook != IntPtr.Zero)
                {
                    int msg = wParam.ToInt32();
                    if (msg == 0x0200 || // WM_MOUSEMOVE
                        (msg >= 0x0201 && msg <= 0x020E))
                    {
                        FollowCursor();
                    }
                }
            }
            catch (Exception)
            {
            }
            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private static void HideOverlay(bool releaseSource, bool destroyOverlay)
        {
            StopTracking();
            if (_overlayShown && _overlay != IntPtr.Zero)
            {
                ShowWindow(_overlay, SW_HIDE);
                _overlayShown = false;
            }
            if (releaseSource) ReleaseThumbnail();
            if (destroyOverlay) DestroyOverlayWindow();
        }

        private static void DestroyOverlayWindow()
        {
            if (_overlay != IntPtr.Zero)
            {
                if (_overlayShown) ShowWindow(_overlay, SW_HIDE);
                ReleaseThumbnail();
                if (IsWindow(_overlay)) DestroyWindow(_overlay);
                _overlay = IntPtr.Zero;
            }
            else
            {
                ReleaseThumbnail();
            }
            _overlayShown = false;
            _overlayMonitor = new RECT();
            _holeX = int.MinValue;
            _holeY = int.MinValue;
        }

        private static void DestroyOverlay()
        {
            StopTracking();
            DestroyOverlayWindow();
        }

        private static void ReleaseThumbnail()
        {
            if (_thumbnail != IntPtr.Zero)
            {
                DwmUnregisterThumbnail(_thumbnail);
                _thumbnail = IntPtr.Zero;
            }
            _overlaySource = IntPtr.Zero;
        }

        private static IntPtr OverlayWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            return DefWindowProc(hwnd, msg, wParam, lParam);
        }

        // Saves the original style and rectangle once per window, before this
        // module touches it for the first time.
        private static void SaveBackup(IntPtr hwnd, RECT current)
        {
            if (Backups.ContainsKey(hwnd)) return;
            WindowBackup backup = new WindowBackup();
            backup.Style = GetWindowLong(hwnd, GWL_STYLE);
            backup.ExStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            backup.Rect = current;
            Backups[hwnd] = backup;
        }

        // Borderless window at the target rectangle (the monitor or the
        // low-res rectangle), derived from the saved original style so
        // repeated calls are idempotent.
        private static void ApplyBorderless(IntPtr hwnd, RECT target, bool move)
        {
            WindowBackup backup;
            if (!Backups.TryGetValue(hwnd, out backup)) return;

            int style = backup.Style;
            style &= ~(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX |
                WS_SYSMENU | WS_MINIMIZE | WS_MAXIMIZE);
            style |= WS_POPUP;
            int ex = backup.ExStyle;
            ex &= ~(WS_EX_DLGMODALFRAME | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE | WS_EX_STATICEDGE);

            bool styleChanged = false;
            if (GetWindowLong(hwnd, GWL_STYLE) != style ||
                GetWindowLong(hwnd, GWL_EXSTYLE) != ex)
            {
                SetWindowLong(hwnd, GWL_STYLE, style);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex);
                styleChanged = true;
            }

            RECT current;
            bool have = GetWindowRect(hwnd, out current);
            int w = target.Right - target.Left;
            int h = target.Bottom - target.Top;
            bool sameSize = have && current.Right - current.Left == w &&
                current.Bottom - current.Top == h;
            if (!styleChanged && sameSize && (!move || SameRect(current, target))) return;

            SetWindowPos(hwnd, IntPtr.Zero, move ? target.Left : 0, move ? target.Top : 0,
                w, h, (move ? 0 : SWP_NOMOVE) | SWP_NOZORDER | SWP_FRAMECHANGED | SWP_NOACTIVATE);
        }

        private static void RestoreWindow(IntPtr hwnd, WindowBackup backup)
        {
            SetWindowLong(hwnd, GWL_STYLE, backup.Style);
            SetWindowLong(hwnd, GWL_EXSTYLE, backup.ExStyle);
            int w = Math.Max(100, backup.Rect.Right - backup.Rect.Left);
            int h = Math.Max(100, backup.Rect.Bottom - backup.Rect.Top);
            SetWindowPos(hwnd, IntPtr.Zero, backup.Rect.Left, backup.Rect.Top, w, h,
                SWP_NOZORDER | SWP_FRAMECHANGED | SWP_NOACTIVATE);
        }

        // Returns the largest visible top-level game window of any
        // RobloxPlayerBeta process. focusedAny is true when the foreground
        // window belongs to a Roblox process (main window, popup or child).
        private static IntPtr FindGameWindow(out uint gamePid, out bool focusedAny)
        {
            gamePid = 0;
            focusedAny = false;

            uint fgPid = 0;
            IntPtr foreground = GetForegroundWindow();
            if (foreground != IntPtr.Zero) GetWindowThreadProcessId(foreground, out fgPid);

            Process[] processes = null;
            try { processes = Process.GetProcessesByName("RobloxPlayerBeta"); }
            catch (Exception) { return IntPtr.Zero; }
            if (processes == null || processes.Length == 0)
            {
                if (processes != null)
                    for (int i = 0; i < processes.Length; i++)
                        try { processes[i].Dispose(); } catch (Exception) { }
                return IntPtr.Zero;
            }

            try
            {
                IntPtr best = IntPtr.Zero;
                long bestArea = 0;
                for (int i = 0; i < processes.Length; i++)
                {
                    Process p = processes[i];
                    try
                    {
                        if ((uint)p.Id == fgPid) focusedAny = true;

                        IntPtr h = p.MainWindowHandle;
                        if (h == IntPtr.Zero || !IsWindow(h) || !IsWindowVisible(h) || IsIconic(h))
                            continue;
                        if (GetWindow(h, GW_OWNER) != IntPtr.Zero) continue;

                        RECT r;
                        if (!GetWindowRect(h, out r)) continue;
                        long w = r.Right - r.Left;
                        long hh = r.Bottom - r.Top;
                        if (w < 200 || hh < 200) continue; // ignore tiny helper windows

                        long area = w * hh;
                        if (area > bestArea)
                        {
                            bestArea = area;
                            best = h;
                            gamePid = (uint)p.Id;
                        }
                    }
                    catch (Exception) { }
                }
                return best;
            }
            finally
            {
                for (int i = 0; i < processes.Length; i++)
                    try { processes[i].Dispose(); } catch (Exception) { }
            }
        }

        private static RECT MonitorRect(IntPtr hwnd, out bool primary)
        {
            primary = false;
            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero) return new RECT();

            MONITORINFO info = new MONITORINFO();
            info.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (!GetMonitorInfo(monitor, ref info)) return new RECT();

            POINT origin = new POINT();
            IntPtr primaryMonitor = MonitorFromPoint(origin, MONITOR_DEFAULTTOPRIMARY);
            MONITORINFO primaryInfo = new MONITORINFO();
            primaryInfo.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (primaryMonitor != IntPtr.Zero && GetMonitorInfo(primaryMonitor, ref primaryInfo))
                primary = monitor == primaryMonitor || SameRect(info.rcMonitor, primaryInfo.rcMonitor);

            return info.rcMonitor;
        }
    }
}
