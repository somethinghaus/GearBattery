// The reminder notification and the "is a game running?" check.
// Uses only documented Windows APIs that read the desktop state: it does not open the process
// of the game, injects nothing, reads no memory. Safe with VAC, FACEIT, Vanguard, EAC and BattlEye.
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GearBattery
{
    static class Notify
    {
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int msg, ref NOTIFYICONDATA data);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public int cbSize; public IntPtr hWnd; public int uID, uFlags, uCallbackMessage; public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public int uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
        }

        // fullscreen (exclusive or borderless), presentation mode, or locked screen
        public static bool Gaming()
        {
            try
            {
                int s;
                // 1 not present, 2 busy, 3 Direct3D fullscreen, 4 presentation, 7 fullscreen app
                if (SHQueryUserNotificationState(out s) == 0 && (s == 1 || s == 2 || s == 3 || s == 4 || s == 7)) return true;
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                var cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;   // desktop
                RECT r; if (!GetWindowRect(fg, out r)) return false;
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (!GetMonitorInfo(MonitorFromWindow(fg, 2), ref mi)) return false;
                // borderless window the size of the monitor = fullscreen game (or video)
                return r.L <= mi.rcMonitor.L && r.T <= mi.rcMonitor.T && r.R >= mi.rcMonitor.R && r.B >= mi.rcMonitor.B;
            }
            catch { return false; }
        }

        // silent Windows notification that respects "Do not disturb"
        public static void Silent(NotifyIcon tray, string title, string text)
        {
            try
            {
                var ft = typeof(NotifyIcon);
                var id = (int)ft.GetField("id", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tray);
                var win = (NativeWindow)ft.GetField("window", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tray);
                var d = new NOTIFYICONDATA
                {
                    cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA)), hWnd = win.Handle, uID = id,
                    uFlags = 0x10,                     // NIF_INFO
                    szInfo = text, szInfoTitle = title, szTip = "",
                    dwInfoFlags = 0x10 | 0x80          // NIIF_NOSOUND | NIIF_RESPECT_QUIET_TIME
                };
                bool ok = Shell_NotifyIcon(1, ref d);   // NIM_MODIFY
                App.Log("reminder: " + title + (ok ? "" : " (fallback)"));
                if (ok) return;
            }
            catch { }
            tray.ShowBalloonTip(5000, title, text, ToolTipIcon.None);   // fallback (with the system sound)
        }
    }
}
