using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace NucSnip
{
    static class Native
    {
        public const int WM_HOTKEY = 0x0312;
        public const int WM_DPICHANGED = 0x02E0;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int index);
        delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out RECT value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int value, int size);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint dpiX, out uint dpiY);
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        [DllImport("shell32.dll")] static extern void SHChangeNotify(int eventId, uint flags, IntPtr a, IntPtr b);
        /// <summary>Odświeża skojarzenia plików w Eksploratorze po zmianie w rejestrze.</summary>
        public static void ShellChanged() { try { SHChangeNotify(0x08000000 /*SHCNE_ASSOCCHANGED*/, 0, IntPtr.Zero, IntPtr.Zero); } catch { } }

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80;
        const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;

        public class WindowInfo
        {
            public IntPtr Handle;
            public Rectangle Bounds;   // piksele fizyczne, współrzędne ekranu
            public string Title = "";
            public string App = "";
            public string Process = "";   // np. EXCEL, WINWORD, explorer
        }

        /// <summary>Widoczne okna od wierzchu (kolejność Z), do „kliknij w okno”.</summary>
        public static List<WindowInfo> VisibleWindows(IntPtr skip)
        {
            var list = new List<WindowInfo>();
            EnumWindows((h, l) =>
            {
                if (h == skip || !IsWindowVisible(h) || IsIconic(h)) return true;
                if ((GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return true;
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
                if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, Marshal.SizeOf(typeof(RECT))) != 0) return true;
                var rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                if (rect.Width < 40 || rect.Height < 30) return true;
                var sb = new StringBuilder(512);
                GetWindowText(h, sb, sb.Capacity);
                list.Add(new WindowInfo { Handle = h, Bounds = rect, Title = sb.ToString(), App = AppName(h), Process = ProcessName(h) });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static string ProcessName(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            try { return Process.GetProcessById((int)pid).ProcessName; } catch { return ""; }
        }

        static readonly Dictionary<uint, string> _appCache = new Dictionary<uint, string>();
        public static string AppName(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (_appCache.TryGetValue(pid, out var cached)) return cached;
            string name = "";
            try
            {
                var p = Process.GetProcessById((int)pid);
                name = p.ProcessName;
                try { var d = p.MainModule?.FileVersionInfo.FileDescription; if (!string.IsNullOrWhiteSpace(d)) name = d.Trim(); } catch { }
            }
            catch { }
            _appCache[pid] = name;
            return name;
        }

        /// <summary>Skala Windows (1.0, 1.25, 1.5…) monitora pod punktem.</summary>
        public static double ScaleAt(Point p)
        {
            try
            {
                var mon = MonitorFromPoint(new POINT { X = p.X, Y = p.Y }, 2 /*NEAREST*/);
                if (GetDpiForMonitor(mon, 0, out uint dx, out _) == 0 && dx > 0) return dx / 96.0;
            }
            catch { }
            return 1.0;
        }

        static bool Dwm(IntPtr hWnd, int attr, int value)
        {
            try { return DwmSetWindowAttribute(hWnd, attr, ref value, sizeof(int)) == 0; } catch { return false; }
        }

        /// <summary>
        /// Belka okna w motywie programu: Mica (Windows 11 22H2+), w starszym Windows 11 kolor paska edytora,
        /// w Windows 10 sama ciemna / jasna belka. Czego system nie zna, tego nie zmienia.
        /// </summary>
        public static void ThemeFrame(IntPtr hWnd, bool dark, Color bar)
        {
            Dwm(hWnd, 20 /*DWMWA_USE_IMMERSIVE_DARK_MODE*/, dark ? 1 : 0);
            Dwm(hWnd, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, 2 /*DWMWCP_ROUND*/);
            if (!Dwm(hWnd, 38 /*DWMWA_SYSTEMBACKDROP_TYPE*/, 2 /*DWMSBT_MAINWINDOW = Mica*/))
                Dwm(hWnd, 35 /*DWMWA_CAPTION_COLOR*/, ColorTranslator.ToWin32(bar));
        }

        /// <summary>Zaokrąglone rogi menu (Windows 11). false = system tego nie umie.</summary>
        public static bool RoundMenu(IntPtr hWnd) => Dwm(hWnd, 33, 3 /*DWMWCP_ROUNDSMALL*/);

        static readonly Guid FOLDERID_Screenshots = new Guid("b7bede81-df94-4682-a7d8-57a52620b86f");

        /// <summary>Folder zrzutów Windows (także gdy Obrazy są w OneDrive albo przeniesione).</summary>
        public static string ScreenshotsFolder()
        {
            try
            {
                if (SHGetKnownFolderPath(FOLDERID_Screenshots, 0x8000 /*KF_FLAG_CREATE*/, IntPtr.Zero, out IntPtr p) == 0)
                {
                    string s = Marshal.PtrToStringUni(p);
                    Marshal.FreeCoTaskMem(p);
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            catch { }
            return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        }
    }
}
