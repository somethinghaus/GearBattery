// GearBattery: common base: Win32, HID connection, history and the Monitor that combines each brand's readers.
// Talks to the receivers directly over HID; needs neither the AULA HUB nor the MCHOSE HUB.
// Building (C# 5, the .NET Framework 4.x that ships with Windows): see build.cmd
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace GearBattery
{
    // ------------------------------------------------------------------ Win32
    static class Native
    {
        public const int DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_RW = 3, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
        public const int ERROR_IO_PENDING = 997;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid ClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort a, b, c, d, e, f, g, h, i, j;
        }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr p, out HIDP_CAPS caps);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr en, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr di, ref Guid g, int idx, ref SP_DEVICE_INTERFACE_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int req, IntPtr di);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int len, IntPtr read, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int len, IntPtr written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll")] public static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();

        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] public static extern int GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        public static void TrimMemory()
        {
            try { SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1)); } catch { }
        }

        public static void RoundAndTint(IntPtr hwnd, bool dark, Color border)
        {
            try
            {
                int round = 2; DwmSetWindowAttribute(hwnd, 33, ref round, 4);          // DWMWA_WINDOW_CORNER_PREFERENCE
                int d = dark ? 1 : 0; DwmSetWindowAttribute(hwnd, 20, ref d, 4);        // DWMWA_USE_IMMERSIVE_DARK_MODE
                int c = border.R | (border.G << 8) | (border.B << 16);
                DwmSetWindowAttribute(hwnd, 34, ref c, 4);                              // DWMWA_BORDER_COLOR
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ HID
    // A permanently open HID connection: reads everything the device sends (real time)
    // and allows sending requests. Reconnects by itself when the receiver is unplugged and plugged back in.
    class HidLink
    {
        // the report size is what the device declares: we only open those that fit the read buffer
        internal const int MaxReport = 256;
        internal static bool UsableLength(int n) { return n > 0 && n <= MaxReport; }

        readonly ushort vid, pid, page, usage;
        readonly string match;
        SafeFileHandle handle;
        int inLen, outLen;
        readonly object writeLock = new object();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        public Action<byte[]> OnReport;
        public Action<bool> OnConnection;
        public volatile bool Connected;
        public ushort[] ExcludePids;   // with pid 0: any product from this vendor except these

        public HidLink(ushort vid, ushort pid, ushort usagePage) : this(vid, pid, usagePage, 0) { }

        // usage 0 = any; Logitech receivers have two collections on the same page (short 0x0001, long 0x0002)
        public HidLink(ushort vid, ushort pid, ushort usagePage, ushort usage)
        {
            this.vid = vid; this.pid = pid; this.page = usagePage; this.usage = usage;
            match = pid == 0 ? string.Format("vid_{0:x4}&pid_", vid) : string.Format("vid_{0:x4}&pid_{1:x4}", vid, pid);
        }

        public void Start()
        {
            var t = new Thread(Loop); t.IsBackground = true; t.Name = "hid " + match; t.Start();
        }

        public void Retry() { wake.Set(); }

        string FindPath()
        {
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == new IntPtr(-1)) return null;
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new Native.SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    int req; Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req < 8 || req > 4096) continue;   // device removed in the middle of the list
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                        if (path == null || path.ToLowerInvariant().IndexOf(match) < 0) continue;
                        if (ExcludePids != null && Excluded(path)) continue;
                        using (var h = Native.CreateFile(path, 0, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid) continue;
                            IntPtr pp; if (!Native.HidD_GetPreparsedData(h, out pp)) continue;
                            Native.HIDP_CAPS caps; Native.HidP_GetCaps(pp, out caps); Native.HidD_FreePreparsedData(pp);
                            if (caps.UsagePage == page && (usage == 0 || caps.Usage == usage) && UsableLength(caps.InputReportByteLength) && caps.OutputReportByteLength <= MaxReport) { inLen = caps.InputReportByteLength; outLen = caps.OutputReportByteLength; return path; }
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return null;
        }

        bool Excluded(string path)
        {
            string p = path.ToLowerInvariant();
            foreach (ushort x in ExcludePids) if (p.IndexOf(string.Format("pid_{0:x4}", x)) >= 0) return true;
            return false;
        }

        static IntPtr NewOverlapped(ManualResetEvent ev)
        {
            int size = IntPtr.Size * 3 + 8;
            IntPtr ov = Marshal.AllocHGlobal(size);
            for (int i = 0; i < size; i++) Marshal.WriteByte(ov, i, 0);
            Marshal.WriteIntPtr(ov, IntPtr.Size * 2 + 8, ev.SafeWaitHandle.DangerousGetHandle());
            return ov;
        }

        void Loop()
        {
            var readEv = new ManualResetEvent(false);
            IntPtr ov = NewOverlapped(readEv);
            IntPtr buf = Marshal.AllocHGlobal(MaxReport);
            while (true)
            {
                if (handle == null)
                {
                    string path = FindPath();
                    if (path != null)
                    {
                        var h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_RW,
                                                  IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                        if (!h.IsInvalid) { handle = h; Connected = true; if (OnConnection != null) OnConnection(true); }
                    }
                    // plugging in a device wakes it up right away (WM_DEVICECHANGE -> Retry); this is only the safety net
                    if (handle == null) { wake.WaitOne(60000); continue; }
                }
                readEv.Reset();
                bool ok = Native.ReadFile(handle, buf, inLen, IntPtr.Zero, ov);
                int n = 0;
                if (!ok && Marshal.GetLastWin32Error() == Native.ERROR_IO_PENDING)
                    ok = Native.GetOverlappedResult(handle, ov, out n, true);
                else if (ok)
                    Native.GetOverlappedResult(handle, ov, out n, false);

                if (!ok || n <= 0)
                {
                    lock (writeLock) { handle.Dispose(); handle = null; }
                    Connected = false;
                    if (OnConnection != null) OnConnection(false);
                    wake.WaitOne(2000);
                    continue;
                }
                var data = new byte[n];
                Marshal.Copy(buf, data, 0, n);
                try { if (OnReport != null) OnReport(data); } catch { }
            }
        }

        // packet[0] is the report ID. Pads with zeros up to the output report size.
        public bool Send(params byte[] packet)
        {
            lock (writeLock)
            {
                if (handle == null || outLen == 0) return false;
                var ev = new ManualResetEvent(false);
                IntPtr ov = NewOverlapped(ev);
                IntPtr buf = Marshal.AllocHGlobal(outLen);
                try
                {
                    for (int i = 0; i < outLen; i++) Marshal.WriteByte(buf, i, i < packet.Length ? packet[i] : (byte)0);
                    bool ok = Native.WriteFile(handle, buf, outLen, IntPtr.Zero, ov);
                    if (!ok && Marshal.GetLastWin32Error() == Native.ERROR_IO_PENDING)
                    {
                        if (!ev.WaitOne(1000)) { Native.CancelIoEx(handle, ov); int m; Native.GetOverlappedResult(handle, ov, out m, true); return false; }
                        int n; ok = Native.GetOverlappedResult(handle, ov, out n, false);
                    }
                    return ok;
                }
                catch { return false; }
                finally { Marshal.FreeHGlobal(buf); Marshal.FreeHGlobal(ov); ev.Dispose(); }
            }
        }
    }

    // ------------------------------------------------------------------ State
    // ------------------------------------------------------------------ History and estimate
    // One line per event: device, time, level, type (I = first reading, C = change, S = new session), charging.
    // The rate is only measured between changes (C) within the same segment: the exact moment the level changes is the only
    // known instant. Segments are split by new sessions, charge state changes or gaps longer than 4 h.
    class History
    {
        // one history line; null if corrupt (e.g. half-written when the power went out)
        internal static object ParseLine(string line)
        {
            var p = line.Split(',');
            if (p.Length < 5 || p[3].Length == 0) return null;
            DateTime t; int level;
            if (!DateTime.TryParse(p[1], null, System.Globalization.DateTimeStyles.RoundtripKind, out t)) return null;
            if (!int.TryParse(p[2], out level) || level < 0 || level > 100) return null;
            return new Rec { Dev = MigrateKey(p[0]), T = t, Level = level, Kind = p[3][0], Chg = p[4] == "1" };
        }

        struct Rec { public string Dev; public char Kind; public DateTime T; public int Level; public bool Chg; }
        readonly List<Rec> recs = new List<Rec>();
        readonly string path;
        readonly object gate = new object();
        public bool ReadOnly;   // diagnostics (--check): does not write to the history

        public History()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = System.IO.Path.Combine(root, "GearBattery");
            path = System.IO.Path.Combine(dir, "history.csv");
            try
            {
                System.IO.Directory.CreateDirectory(dir);
                string old = System.IO.Path.Combine(root, "BatteryTray\\history.csv");   // v1 history
                if (!System.IO.File.Exists(path) && System.IO.File.Exists(old)) System.IO.File.Copy(old, path);
                if (!System.IO.File.Exists(path)) return;
                DateTime cutoff = DateTime.Now.AddDays(-45);
                foreach (var line in System.IO.File.ReadAllLines(path))
                {
                    object o = ParseLine(line);
                    if (o == null) continue;
                    var r = (Rec)o;
                    if (r.T > cutoff) recs.Add(r);
                }
                if (recs.Count > 4000) recs.RemoveRange(0, recs.Count - 4000);
                Rewrite();
            }
            catch { }
        }

        // v1 stored "M" (AULA mouse) and "H" (MCHOSE headset)
        public static string MigrateKey(string old)
        {
            if (old == "M") return "aula-x5";
            if (old == "H") return "mchose-v9";
            return old;
        }

        void Rewrite()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in recs) sb.AppendLine(Line(r));
            System.IO.File.WriteAllText(path, sb.ToString());
        }

        static string Line(Rec r) { return r.Dev + "," + r.T.ToString("o") + "," + r.Level + "," + r.Kind + "," + (r.Chg ? "1" : "0"); }

        public void Add(string key, char kind, int level, bool charging)
        {
            if (ReadOnly) return;
            var r = new Rec { Dev = key, Kind = kind, T = DateTime.Now, Level = level, Chg = charging };
            lock (gate)
            {
                recs.Add(r);
                try { System.IO.File.AppendAllText(path, Line(r) + Environment.NewLine); } catch { }
            }
        }

        // returns %/hour: falling (discharge) or rising (charge); NaN if there is no data
        void Rates(string dev, bool charging, out double cur, out double hist)
        {
            cur = double.NaN; hist = double.NaN;
            double sumD = 0, sumH = 0;
            Rec? prevC = null, last = null;
            bool lastSegIsCurrent = false;
            double segD = 0, segH = 0;
            lock (gate)
            {
                foreach (var r in recs)
                {
                    if (r.Dev != dev) continue;
                    bool brk = r.Kind == 'S' || r.Kind == 'I' || (last.HasValue && (last.Value.Chg != r.Chg || (r.T - last.Value.T).TotalHours > 4));
                    if (brk) { prevC = null; segD = 0; segH = 0; }
                    if (r.Kind == 'C' && r.Chg == charging)
                    {
                        if (prevC.HasValue)
                        {
                            double d = charging ? r.Level - prevC.Value.Level : prevC.Value.Level - r.Level;
                            double h = (r.T - prevC.Value.T).TotalHours;
                            if (d > 0 && h > 0.02) { sumD += d; sumH += h; segD += d; segH += h; }
                        }
                        prevC = r;
                    }
                    last = r;
                }
                lastSegIsCurrent = last.HasValue && last.Value.Chg == charging && (DateTime.Now - last.Value.T).TotalHours < 4;
            }
            if (sumH > 0.3) hist = sumD / sumH;
            if (lastSegIsCurrent && segH > 0.5) cur = segD / segH;
        }

        public string Estimate(Device d)
        {
            if (d.State != DevState.Ok) return null;
            if (d.Full) return null;
            double cur, hist;
            Rates(d.Key, d.Charging, out cur, out hist);
            double rate = !double.IsNaN(cur) && !double.IsNaN(hist) ? (cur + hist) / 2 : !double.IsNaN(hist) ? hist : cur;
            if (double.IsNaN(rate) || rate <= 0) return null;   // no data yet: the row shows "learning…"
            double hours = (d.Charging ? 100 - d.Level : d.Level) / rate;
            string t = Fmt(hours);
            return string.Format(d.Charging ? Strings.FullIn : Strings.Left, t);
        }

        public static string Fmt(double h)
        {
            if (h < 1) return string.Format(Strings.Minutes, Math.Max(5, (int)Math.Round(h * 60 / 5) * 5));
            if (h < 24)
            {
                int hh = (int)h, mm = (int)Math.Round((h - hh) * 60 / 10) * 10;
                if (mm == 60) { hh++; mm = 0; }
                return mm > 0 && hh < 10 ? string.Format(Strings.HoursMinutes, hh, mm.ToString("00")) : string.Format(Strings.Hours, hh);
            }
            int days = (int)(h / 24), rh = (int)Math.Round(h - days * 24);
            if (rh == 24) { days++; rh = 0; }
            return rh > 0 ? string.Format(Strings.DaysHours, days, rh) : string.Format(Strings.Days, days);
        }
    }

    class Monitor
    {
        public readonly History History = new History();
        public readonly Device Mouse = new Device { Key = "aula-x5", Name = "Mouse", Model = "AULA X5 Ultra", IsMouse = true };
        public readonly Device Headset = new Device { Key = "mchose-v9", Name = "Headset", Model = "MCHOSE V9 PRO", Kind = DeviceKind.Headset };
        // replaced, never changed in place: the UI can go through it while a new Razer mouse is added
        volatile List<Device> devices = new List<Device>();
        public List<Device> Devices { get { return devices; } }
        public readonly Device Logitech = new Device { Key = "lg-sl2", Name = "Mouse", Model = "PRO X SUPERLIGHT 2", Kind = DeviceKind.Mouse };
        readonly LogitechReader logi;
        readonly RazerReader razer;
        readonly GenericReader generic;
        readonly object addLock = new object();
        readonly BrandReader brands;
        public Monitor()
        {
            devices.Add(Mouse); devices.Add(Logitech); devices.Add(Headset);
            logi = new LogitechReader(Logitech, delegate { if (Changed != null) Changed(); }, Log);
            razer = new RazerReader(RazerHidIo.Exchange, AddDevice, delegate (Device d) { if (gate.Changed(d) && Changed != null) Changed(); }, Log);
            generic = new GenericReader(HidScan.ReadValue, Claimed, AddDevice, delegate (Device d) { if (gate.Changed(d) && Changed != null) Changed(); }) { Log = Log };
            brands = new BrandReader(HidIo.Transact, AddDevice, delegate (Device d) { if (gate.Changed(d) && Changed != null) Changed(); }) { Log = Log };
        }

        // USB devices a brand reader already shows, so the generic reader leaves them alone
        public static bool IsClaimed(HidDev d) { return Claimed(d); }
        static bool Claimed(HidDev d)
        {
            if (Brands.For(d.Vid, d.Pid) != null) return true;   // SteelSeries, HyperX, Corsair, Logitech headsets
            if (d.Vid == 0x38A6 && (d.Pid == 0x28F9 || d.Pid == 0x2F08)) return true;   // AULA X5
            if ((d.Vid == 0x291D && d.Pid == 0x385D) || (d.Vid == 0x0D8C && d.Pid == 0x0343)) return true;   // MCHOSE V9 PRO
            foreach (var c in d.Cols)
            {
                // Logitech HID++: the receiver the Logitech reader reads, or a device on its cable (other receivers are not read yet)
                if (d.Vid == 0x046D && c.Page == 0xFF00 && c.Usage == 0x0002 && (d.Pid == 0xC54D || Array.IndexOf(LogitechReader.Receivers, d.Pid) < 0)) return true;
                if (d.Vid == Razer.Vid && c.FeatLen == Razer.ReportLen) return true;
            }
            return false;
        }

        public HidDev UnsupportedDevice(string key) { return generic.UnsupportedDevice(key); }

        // a Razer mouse seen for the first time this session
        void AddDevice(Device d)
        {
            lock (addLock) { var n = new List<Device>(devices); n.Add(d); devices = n; }   // readers run on different threads
            if (!d.Unsupported) History.Add(d.Key, 'S', -1, false);
        }
        readonly HidLink mouseLink = new HidLink(0x38A6, 0x28F9, 0xFFA8);
        readonly HidLink headLink = new HidLink(0x291D, 0x385D, 0xFF90);
        readonly HidLink wiredLink = new HidLink(0x0D8C, 0x0343, 0xFF90);
        // mouse connected by cable: shows up as 38A6:2F08, with the same interface and protocol as the receiver
        readonly HidLink mouseWired = new HidLink(0x38A6, 0x2F08, 0xFFA8);
        DateTime lastWired = DateTime.MinValue;
        public Action Changed;
        Poller poller;   // one thread of its own for the 30 s poll, the 2.5 s "no answer" check and on-demand jobs

        // run on the poller thread (the thread pool would start a new thread each time, see Poller)
        public void Post(Action job)
        {
            var p = poller;
            if (p != null) p.Post(job); else ThreadPool.QueueUserWorkItem(delegate { job(); });
        }

        public void QueryNow() { Post(QueryAll); }

        public void Start()
        {
            mouseLink.OnConnection = delegate (bool on) { if (on) QueryMouse(); else if (!mouseWired.Connected) Set(Mouse, DevState.NoReceiver); };
            mouseWired.OnConnection = delegate (bool on)
            {
                if (on) QueryMouse();
                else if (mouseLink.Connected) QueryMouse();
                else Set(Mouse, DevState.NoReceiver);
            };
            mouseWired.OnReport = delegate (byte[] r) { OnMouseReport(r, true); };
            headLink.OnConnection = delegate (bool on)
            {
                if (on) QueryHeadset();
                else if (!wiredLink.Connected) Set(Headset, DevState.NoReceiver);
            };
            // with the cable plugged into the PC the headset shows up as another device (C-Media 0D8C:0343) and sends its
            // battery on its own every ~10 s; it does not answer requests, so we only listen
            wiredLink.OnConnection = delegate (bool on)
            {
                if (on)
                {
                    // cable plugged in = charging; show it right away with the last known level, the first notice (≤10 s) confirms
                    lastWired = DateTime.Now;
                    if (Headset.Level > 0 && !Headset.Full)
                    {
                        Headset.Charging = true;
                        Set(Headset, DevState.Ok);
                    }
                    return;
                }
                if (headLink.Connected) QueryHeadset(); else Set(Headset, DevState.NoReceiver);
            };
            wiredLink.OnReport = delegate (byte[] r)
            {
                if (r.Length >= 4 && r[0] == 0x55 && r[1] == 0x65) { lastWired = DateTime.Now; OnHeadsetReport(r); }
            };
            wiredLink.Start();
            History.Add(Logitech.Key, 'S', -1, false);
            History.Add(Mouse.Key, 'S', -1, false);    // new session: do not measure the time the app was closed
            History.Add(Headset.Key, 'S', -1, false);
            mouseLink.OnReport = delegate (byte[] r) { OnMouseReport(r, false); };
            headLink.OnReport = OnHeadsetReport;
            mouseLink.Start();
            mouseWired.Start();
            headLink.Start();
            logi.Start();
            // safety net: devices already notify on their own, but ask every 30 s
            poller = new Poller(delegate { QueryAll(); CheckTimeouts(); }, 30000, delegate { logi.CheckTimeout(); CheckTimeouts(); }, 2500);
            poller.Start(30000);
            poller.ArmLate();
            Post(delegate { razer.Query(); brands.Query(); generic.Query(); });
        }

        public void RetryOpen()
        {
            logi.Retry(); mouseLink.Retry(); mouseWired.Retry(); headLink.Retry(); wiredLink.Retry();
            razer.Retry(); HidScan.Invalidate(); Post(delegate { razer.Query(); brands.Query(); generic.Query(); });
        }

        public void QueryAll()
        {
            QueryMouse(); QueryHeadset(); logi.Query();
            if (poller != null) poller.ArmLate();
            razer.Query();   // each Razer request waits for the dongle
            brands.Query();
            generic.Query();
        }

        void QueryMouse()
        {
            Mouse.LastQuery = DateTime.Now;
            if (mouseWired.Connected) { mouseWired.Send(0x0B, 0x81); return; }   // by cable: ask the mouse directly
            mouseLink.Send(0x0B, 0xD0);   // IsConnectMouse
            mouseLink.Send(0x0B, 0x81);   // DevGetInfo (battery)
        }

        void QueryHeadset()
        {
            Headset.LastQuery = DateTime.Now;
            headLink.Send(0x55, 0x65, 0x01);   // BLK read battery
            if (poller != null) poller.ArmLate();
        }

        void CheckTimeouts()
        {
            // headset off: the dongle does not answer the request (and the cable has not signalled in the last 30 s either)
            if (wiredLink.Connected || (DateTime.Now - lastWired).TotalSeconds < 30) return;
            if (headLink.Connected && Headset.LastQuery > Headset.LastReply.AddSeconds(2)
                && (DateTime.Now - Headset.LastQuery).TotalSeconds >= 2)
                Set(Headset, DevState.Off);
        }

        void OnMouseReport(byte[] r, bool wired)
        {
            if (r.Length < 20 || r[0] != 0x0A) return;
            if (!wired && mouseWired.Connected) return;   // with the cable, the receiver says "mouse disconnected": ignore it
            switch (r[1])
            {
                case 0xD0:   // mouse connected to the receiver?
                    if (!wired && r[4] != 1) Set(Mouse, DevState.Off);
                    break;
                case 0x81:   // info: [17] charging, [18] level, [19] full
                    if (Mouse.State == DevState.Off && r[18] == 0) break;
                    Mouse.LastReply = DateTime.Now;
                    bool mFull = r[19] == 1;
                    Log(Mouse, delegate { Mouse.Accept(mFull ? 100 : Math.Min((int)r[18], 100), r[17] == 1 && !mFull, mFull); });
                    Set(Mouse, DevState.Ok);
                    break;
                case 0x80:   // the mouse reported that something changed (battery, connection, ...): ask again
                    Post(QueryMouse);
                    break;
            }
        }

        void OnHeadsetReport(byte[] r)
        {
            if (r.Length < 4 || r[0] != 0x55) return;
            if (r[1] == 0x65)   // [2] level, [3] state: 2 discharging, 3 charging, 4 full, 26 idle
            {
                Headset.LastReply = DateTime.Now;
                if (r[3] == 26) { Set(Headset, DevState.Sleep); return; }
                Log(Headset, delegate { Headset.Accept(Math.Min((int)r[2], 100), r[3] == 3, r[3] == 4); });
                Set(Headset, DevState.Ok);
            }
            else
            {
                Post(QueryHeadset);
            }
        }

        // records in the history: first reading after connecting (I) or level/charge change (C)
        void Log(Device d, Action accept)
        {
            bool wasOk = d.State == DevState.Ok;
            int lvl = d.Level; bool chg = d.Charging, full = d.Full;
            accept();
            if (!wasOk) History.Add(d.Key, 'I', d.Level, d.Charging || d.Full);
            else if (lvl != d.Level || chg != d.Charging || full != d.Full) History.Add(d.Key, 'C', d.Level, d.Charging || d.Full);
        }

        readonly ChangeGate gate = new ChangeGate();

        // only notifies the UI when something visible changed (the headset answers every few seconds with the same value)
        void Set(Device d, DevState s)
        {
            d.State = s;
            if (gate.Changed(d) && Changed != null) Changed();
        }
    }

    // remembers the last state of each device; Changed is true only when state, level or charge change
    class ChangeGate
    {
        readonly Dictionary<string, long> last = new Dictionary<string, long>();

        public bool Changed(Device d)
        {
            long sig = ((long)d.State << 16) | ((long)(d.Level & 0xFF) << 8) | (d.Charging ? 2L : 0) | (d.Full ? 1L : 0);
            lock (last)
            {
                long old;
                if (last.TryGetValue(d.Key ?? "", out old) && old == sig) return false;
                last[d.Key ?? ""] = sig;
                return true;
            }
        }
    }
}
