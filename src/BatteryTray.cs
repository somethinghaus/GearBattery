// BatteryTray — bateria do rato AULA X5 Ultra e dos phones MCHOSE V9 PRO na tray.
// Fala diretamente com os receivers por HID; não precisa do AULA HUB nem do MCHOSE HUB.
// Compilar (C# 5, .NET Framework 4.x que vem com o Windows): ver build.cmd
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

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int n);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pt, ref SIZE sz, IntPtr src, ref POINT srcPt, int key, ref BLEND b, int flags);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);

        public static string ClassOf(IntPtr h)
        {
            var sb = new System.Text.StringBuilder(64); GetClassName(h, sb, 64); return sb.ToString();
        }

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
    // Uma ligação HID aberta em permanência: lê tudo o que o dispositivo envia (tempo real)
    // e permite enviar pedidos. Volta a ligar sozinha quando o receiver é desligado e ligado.
    class HidLink
    {
        readonly ushort vid, pid, page, usage;
        readonly string match;
        SafeFileHandle handle;
        int inLen, outLen;
        readonly object writeLock = new object();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        public Action<byte[]> OnReport;
        public Action<bool> OnConnection;
        public volatile bool Connected;
        public ushort[] ExcludePids;   // com pid 0: qualquer produto deste fabricante, menos estes

        public HidLink(ushort vid, ushort pid, ushort usagePage) : this(vid, pid, usagePage, 0) { }

        // usage 0 = qualquer; os recetores Logitech têm duas coleções na mesma página (curta 0x0001, longa 0x0002)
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
                            if (caps.UsagePage == page && (usage == 0 || caps.Usage == usage)) { inLen = caps.InputReportByteLength; outLen = caps.OutputReportByteLength; return path; }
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
            IntPtr buf = Marshal.AllocHGlobal(256);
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
                    if (handle == null) { wake.WaitOne(5000); continue; }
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

        // packet[0] é o report ID. Completa com zeros até ao tamanho do output report.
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

    // ------------------------------------------------------------------ Estado
    // ------------------------------------------------------------------ Histórico e estimativa
    // Uma linha por acontecimento: dispositivo, hora, nível, tipo (I = 1.ª leitura, C = mudança, S = sessão nova), a carregar.
    // A velocidade só é medida entre mudanças (C) dentro do mesmo troço: o momento exato em que o nível muda é o único
    // instante conhecido. Troços partem-se em sessões novas, mudança de carga ou intervalos de mais de 4 h.
    class History
    {
        struct Rec { public string Dev; public char Kind; public DateTime T; public int Level; public bool Chg; }
        readonly List<Rec> recs = new List<Rec>();
        readonly string path;
        readonly object gate = new object();
        public bool ReadOnly;   // diagnóstico (--check): não escreve no histórico

        public History()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = System.IO.Path.Combine(root, "GearBattery");
            path = System.IO.Path.Combine(dir, "history.csv");
            try
            {
                System.IO.Directory.CreateDirectory(dir);
                string old = System.IO.Path.Combine(root, "BatteryTray\\history.csv");   // histórico da v1
                if (!System.IO.File.Exists(path) && System.IO.File.Exists(old)) System.IO.File.Copy(old, path);
                if (!System.IO.File.Exists(path)) return;
                DateTime cutoff = DateTime.Now.AddDays(-45);
                foreach (var line in System.IO.File.ReadAllLines(path))
                {
                    var p = line.Split(',');
                    if (p.Length < 5) continue;
                    var r = new Rec { Dev = MigrateKey(p[0]), T = DateTime.Parse(p[1], null, System.Globalization.DateTimeStyles.RoundtripKind),
                                      Level = int.Parse(p[2]), Kind = p[3][0], Chg = p[4] == "1" };
                    if (r.T > cutoff) recs.Add(r);
                }
                if (recs.Count > 4000) recs.RemoveRange(0, recs.Count - 4000);
                Rewrite();
            }
            catch { }
        }

        // a v1 guardava "M" (rato AULA) e "H" (phones MCHOSE)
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

        // devolve %/hora: a descer (descarga) ou a subir (carga); NaN se não houver dados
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
            if (double.IsNaN(rate) || rate <= 0) return null;   // ainda sem dados: a linha mostra "learning…"
            double hours = (d.Charging ? 100 - d.Level : d.Level) / rate;
            string t = Fmt(hours);
            return d.Charging ? "full in " + t : t + " left";
        }

        static string Fmt(double h)
        {
            if (h < 1) return "~" + Math.Max(5, (int)Math.Round(h * 60 / 5) * 5) + " min";
            if (h < 24) { int hh = (int)h, mm = (int)Math.Round((h - hh) * 60 / 10) * 10; if (mm == 60) { hh++; mm = 0; } return "~" + hh + " h" + (mm > 0 && hh < 10 ? " " + mm.ToString("00") : ""); }
            int days = (int)(h / 24), rh = (int)Math.Round(h - days * 24);
            if (rh == 24) { days++; rh = 0; }
            return "~" + days + " d" + (rh > 0 ? " " + rh + " h" : "");
        }
    }

    class Monitor
    {
        public readonly History History = new History();
        public readonly Device Mouse = new Device { Key = "aula-x5", Name = "Mouse", Model = "AULA X5 Ultra", IsMouse = true };
        public readonly Device Headset = new Device { Key = "mchose-v9", Name = "Headset", Model = "MCHOSE V9 PRO", Kind = DeviceKind.Headset };
        public readonly List<Device> Devices = new List<Device>();
        public readonly Device Logitech = new Device { Key = "lg-sl2", Name = "Mouse", Model = "PRO X SUPERLIGHT 2", Kind = DeviceKind.Mouse };
        readonly LogitechReader logi;
        public Monitor()
        {
            Devices.Add(Mouse); Devices.Add(Logitech); Devices.Add(Headset);
            logi = new LogitechReader(Logitech, delegate { if (Changed != null) Changed(); }, Log);
        }
        readonly HidLink mouseLink = new HidLink(0x38A6, 0x28F9, 0xFFA8);
        readonly HidLink headLink = new HidLink(0x291D, 0x385D, 0xFF90);
        readonly HidLink wiredLink = new HidLink(0x0D8C, 0x0343, 0xFF90);
        // rato ligado por cabo: aparece como 38A6:2F08, com a mesma interface e o mesmo protocolo do recetor
        readonly HidLink mouseWired = new HidLink(0x38A6, 0x2F08, 0xFFA8);
        DateTime lastWired = DateTime.MinValue;
        public Action Changed;
        System.Threading.Timer timer;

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
            // com o cabo ligado ao PC os phones aparecem como outro aparelho (C-Media 0D8C:0343) e mandam a
            // bateria sozinhos a cada ~10 s; não respondem a pedidos, por isso só se ouve
            wiredLink.OnConnection = delegate (bool on)
            {
                if (on)
                {
                    // cabo ligado = a carregar; mostra já com o último nível conhecido, o 1.º aviso (≤10 s) confirma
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
            History.Add(Mouse.Key, 'S', -1, false);    // sessão nova: não medir o tempo em que a app esteve fechada
            History.Add(Headset.Key, 'S', -1, false);
            mouseLink.OnReport = delegate (byte[] r) { OnMouseReport(r, false); };
            headLink.OnReport = OnHeadsetReport;
            mouseLink.Start();
            mouseWired.Start();
            headLink.Start();
            logi.Start();
            // rede de segurança: os dispositivos já avisam sozinhos, mas pergunta a cada 30 s
            timer = new System.Threading.Timer(delegate { QueryAll(); CheckTimeouts(); }, null, 30000, 30000);
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(2500); logi.CheckTimeout(); });
        }

        public void RetryOpen() { logi.Retry(); mouseLink.Retry(); mouseWired.Retry(); headLink.Retry(); wiredLink.Retry(); }

        public void QueryAll()
        {
            QueryMouse(); QueryHeadset(); logi.Query();
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(2500); logi.CheckTimeout(); });
        }

        void QueryMouse()
        {
            Mouse.LastQuery = DateTime.Now;
            if (mouseWired.Connected) { mouseWired.Send(0x0B, 0x81); return; }   // por cabo: pergunta direto ao rato
            mouseLink.Send(0x0B, 0xD0);   // IsConnectMouse
            mouseLink.Send(0x0B, 0x81);   // DevGetInfo (bateria)
        }

        void QueryHeadset()
        {
            Headset.LastQuery = DateTime.Now;
            headLink.Send(0x55, 0x65, 0x01);   // BLK read battery
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(2500); CheckTimeouts(); });
        }

        void CheckTimeouts()
        {
            // phones desligados: o dongle não responde ao pedido (e o cabo também não deu sinal nos últimos 30 s)
            if (wiredLink.Connected || (DateTime.Now - lastWired).TotalSeconds < 30) return;
            if (headLink.Connected && Headset.LastQuery > Headset.LastReply.AddSeconds(2)
                && (DateTime.Now - Headset.LastQuery).TotalSeconds >= 2)
                Set(Headset, DevState.Off);
        }

        void OnMouseReport(byte[] r, bool wired)
        {
            if (r.Length < 20 || r[0] != 0x0A) return;
            if (!wired && mouseWired.Connected) return;   // com cabo, o recetor diz "rato desligado": ignora-o
            switch (r[1])
            {
                case 0xD0:   // rato ligado ao receiver?
                    if (!wired && r[4] != 1) Set(Mouse, DevState.Off);
                    break;
                case 0x81:   // info: [17] a carregar, [18] nível, [19] cheio
                    if (Mouse.State == DevState.Off && r[18] == 0) break;
                    Mouse.LastReply = DateTime.Now;
                    bool mFull = r[19] == 1;
                    Log(Mouse, delegate { Mouse.Accept(mFull ? 100 : Math.Min((int)r[18], 100), r[17] == 1 && !mFull, mFull); });
                    Set(Mouse, DevState.Ok);
                    break;
                case 0x80:   // o rato avisou que algo mudou (bateria, ligação, ...): pergunta outra vez
                    ThreadPool.QueueUserWorkItem(delegate { QueryMouse(); });
                    break;
            }
        }

        void OnHeadsetReport(byte[] r)
        {
            if (r.Length < 4 || r[0] != 0x55) return;
            if (r[1] == 0x65)   // [2] nível, [3] estado: 2 descarga, 3 carrega, 4 cheio, 26 repouso
            {
                Headset.LastReply = DateTime.Now;
                if (r[3] == 26) { Set(Headset, DevState.Sleep); return; }
                Log(Headset, delegate { Headset.Accept(Math.Min((int)r[2], 100), r[3] == 3, r[3] == 4); });
                Set(Headset, DevState.Ok);
            }
            else
            {
                ThreadPool.QueueUserWorkItem(delegate { QueryHeadset(); });
            }
        }

        // regista no histórico: 1.ª leitura depois de ligar (I) ou mudança de nível/carga (C)
        void Log(Device d, Action accept)
        {
            bool wasOk = d.State == DevState.Ok;
            int lvl = d.Level; bool chg = d.Charging, full = d.Full;
            accept();
            if (!wasOk) History.Add(d.Key, 'I', d.Level, d.Charging || d.Full);
            else if (lvl != d.Level || chg != d.Charging || full != d.Full) History.Add(d.Key, 'C', d.Level, d.Charging || d.Full);
        }

        void Set(Device d, DevState s)
        {
            d.State = s;
            if (Changed != null) Changed();
        }
    }

    // ------------------------------------------------------------------ Anéis (desenho do widget na barra)
    // Cada aparelho: anel de progresso com o ícone lá dentro, número ao lado e um raio pequeno se carrega.
    static class Rings
    {
        const float RING = 24, STROKE = 2.4f, ICON = 13, GAP = 5, NUM = 12.5f, BOLTGAP = 2, BOLTW = 7;
        static readonly Bitmap probeBmp = new Bitmap(1, 1);
        static readonly Graphics probe = Graphics.FromImage(probeBmp);

        static int Px(float k, float dip) { return (int)Math.Round(dip * k); }
        static bool Charge(Device d) { return d.State == DevState.Ok && d.Charging && !d.Full; }
        static string Text(Device d) { return d.State == DevState.Ok ? d.Level.ToString() : "–"; }

        static float TextW(Font f, string s)
        {
            lock (probe) return probe.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic).Width;
        }

        public static float Width(float k, Device d, Func<float, Font> font)
        {
            float w = Px(k, RING) + Px(k, GAP) + TextW(font(NUM * k), Text(d));
            if (Charge(d)) w += Px(k, BOLTGAP) + Px(k, BOLTW);
            return w;
        }

        // devolve a largura usada
        public static float Draw(Graphics g, float k, Device d, float x, float cy, bool light, Func<float, Font> font)
        {
            bool ok = d.State == DevState.Ok;
            Color fg = light ? Color.FromArgb(0x1B, 0x1F, 0x24) : Color.FromArgb(0xF3, 0xF3, 0xF3);
            Color green = light ? Color.FromArgb(0x1F, 0xA8, 0x4A) : Color.FromArgb(0x34, 0xC7, 0x59);
            Color warn = light ? Color.FromArgb(0xC2, 0x7C, 0x0E) : Color.FromArgb(0xFF, 0xB3, 0x40);
            Color low = light ? Color.FromArgb(0xD7, 0x2C, 0x2C) : Color.FromArgb(0xFF, 0x45, 0x3A);
            Color col = !ok ? Color.FromArgb(light ? 120 : 130, fg)
                      : Charge(d) ? green : d.Level <= 15 ? low : d.Level <= 30 ? warn : fg;

            float r = Px(k, RING), sw = Math.Max(1.5f, STROKE * k);
            var box = new RectangleF(x + sw / 2f, cy - r / 2f + sw / 2f, r - sw, r - sw);
            using (var track = new Pen(Color.FromArgb(light ? 40 : 55, fg), sw))
                g.DrawEllipse(track, box);
            if (ok && d.Level > 0)
                using (var arc = new Pen(col, sw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(arc, box, -90, Math.Max(4f, 360f * Math.Min(d.Level, 100) / 100f) - (d.Level >= 100 ? 0 : 0.01f));

            float ic = Px(k, ICON);
            Glyphs.DeviceFilled(g, ok ? (Charge(d) || d.Level <= 15 ? col : fg) : col, d.IsMouse, x + (r - ic) / 2f, cy - ic / 2f, ic);

            float tx = x + r + Px(k, GAP);
            string s = Text(d);
            Font f = font(NUM * k);
            SizeF ts;
            lock (probe) ts = probe.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic);
            using (var tb = new SolidBrush(ok && (Charge(d) || d.Level <= 30) ? col : ok ? fg : col))
                g.DrawString(s, f, tb, tx, cy - ts.Height / 2f, StringFormat.GenericTypographic);
            float w = r + Px(k, GAP) + ts.Width;

            if (Charge(d))
            {
                float bx = tx + ts.Width + Px(k, BOLTGAP), bw = Px(k, BOLTW), bh = Px(k, 11), by = cy - bh / 2f;
                var pts = new[] {
                    new PointF(bx + bw * .62f, by), new PointF(bx, by + bh * .58f), new PointF(bx + bw * .45f, by + bh * .58f),
                    new PointF(bx + bw * .38f, by + bh), new PointF(bx + bw, by + bh * .40f), new PointF(bx + bw * .55f, by + bh * .40f) };
                using (var bb = new SolidBrush(green)) g.FillPolygon(bb, pts);
                w += Px(k, BOLTGAP) + bw;
            }
            return w;
        }
    }

    // ------------------------------------------------------------------ Tema
    class Theme
    {
        public bool Dark;
        public Color Bg, Card, Stroke, Text, Text2, Accent, Track, Warn, Low, Hover;

        public static bool ReadLight(string value)
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", value, 0);
                return v is int && (int)v == 1;
            }
            catch { return false; }
        }

        // Paleta própria: grafite + menta (não usa as cores da nuvemo).
        public static Theme Current()
        {
            var t = new Theme();
            t.Dark = !ReadLight("AppsUseLightTheme");
            if (t.Dark)
            {
                t.Bg = Color.FromArgb(0x1A, 0x1D, 0x21);
                t.Card = Color.FromArgb(0x23, 0x27, 0x2C);
                t.Stroke = Color.FromArgb(0x30, 0x35, 0x3B);
                t.Text = Color.FromArgb(0xF1, 0xF3, 0xF5);
                t.Text2 = Color.FromArgb(0x9B, 0xA4, 0xAE);
                t.Accent = Color.FromArgb(0x6E, 0xE7, 0xB7);
                t.Track = Color.FromArgb(0x33, 0x39, 0x40);
                t.Warn = Color.FromArgb(0xF5, 0xC2, 0x6B);
                t.Low = Color.FromArgb(0xFF, 0x8A, 0x80);
                t.Hover = Color.FromArgb(0x2C, 0x31, 0x37);
            }
            else
            {
                t.Bg = Color.FromArgb(0xF3, 0xF5, 0xF7);
                t.Card = Color.White;
                t.Stroke = Color.FromArgb(0xE1, 0xE5, 0xE9);
                t.Text = Color.FromArgb(0x1B, 0x1F, 0x24);
                t.Text2 = Color.FromArgb(0x5D, 0x67, 0x73);
                t.Accent = Color.FromArgb(0x0F, 0x8A, 0x63);
                t.Track = Color.FromArgb(0xE3, 0xE7, 0xEB);
                t.Warn = Color.FromArgb(0xB7, 0x79, 0x1F);
                t.Low = Color.FromArgb(0xC9, 0x3A, 0x3A);
                t.Hover = Color.FromArgb(0xE9, 0xEC, 0xEF);
            }
            return t;
        }

        public Color LevelColor(Device d)
        {
            if (d.State != DevState.Ok) return Text2;
            if (d.Charging || d.Full) return Accent;
            if (d.Level <= 15) return Low;
            if (d.Level <= 30) return Warn;
            return Accent;
        }
    }

    // ------------------------------------------------------------------ Ícones de linha (grelha 24×24)
    static class Glyphs
    {
        static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Pen MakePen(Color c, float w)
        {
            var pen = new Pen(c, w);
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            return pen;
        }

        static void Begin(Graphics g, float x, float y, float size, out GraphicsState st)
        {
            st = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 24f, size / 24f);
        }

        public static void Mouse(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            using (var p = RoundRect(6, 2.5f, 12, 19, 6)) g.DrawPath(pen, p);
            g.DrawLine(pen, 12, 6.5f, 12, 10f);
            g.Restore(st);
        }

        public static void Headset(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            g.DrawArc(pen, 3.5f, 3.5f, 17, 17, 180, 180);
            g.DrawLine(pen, 3.5f, 12, 3.5f, 14);
            g.DrawLine(pen, 20.5f, 12, 20.5f, 14);
            using (var p = RoundRect(3.5f, 14, 4.5f, 6.5f, 1.8f)) g.DrawPath(pen, p);
            using (var p = RoundRect(16, 14, 4.5f, 6.5f, 1.8f)) g.DrawPath(pen, p);
            g.Restore(st);
        }

        public static void Bolt(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            g.DrawPolygon(pen, new[] { new PointF(13, 2.5f), new PointF(5.5f, 13.5f), new PointF(11.5f, 13.5f),
                                       new PointF(10.5f, 21.5f), new PointF(18.5f, 10.5f), new PointF(12.5f, 10.5f) });
            g.Restore(st);
        }

        public static void Refresh(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            g.DrawArc(pen, 5, 5, 14, 14, -40, -280);
            g.DrawLines(pen, new[] { new PointF(17.6f, 3.6f), new PointF(17.4f, 7.6f), new PointF(13.4f, 7.4f) });
            g.Restore(st);
        }

        public static void Device(Graphics g, Pen pen, bool mouse, float x, float y, float size)
        {
            DeviceFilled(g, pen.Color, mouse, x, y, size);
        }

        // Ícones cheios ao estilo SF Symbols (grelha 24×24). Os recortes são buracos no próprio desenho,
        // por isso funcionam sobre qualquer fundo (incluindo a barra transparente).
        public static void DeviceFilled(Graphics g, Color c, bool mouse, float x, float y, float size)
        {
            bool detail = size >= 22;   // no painel; na barra (16 px) a versão simples fica mais nítida
            GraphicsState st; Begin(g, x, y, size, out st);
            using (var b = new SolidBrush(c))
            {
                if (mouse)
                {
                    using (var p = new GraphicsPath(FillMode.Alternate))
                    {
                        p.AddPath(RoundRect(5.5f, 1.5f, 13, 21, 6.5f), false);
                        p.AddPath(RoundRect(10.6f, 5.0f, 2.8f, 6.0f, 1.4f), false);          // roda
                        p.AddRectangle(new RectangleF(11.35f, 1.55f, 1.3f, 3.45f));            // divisão dos botões
                        if (detail)
                        {
                            p.AddPath(RoundRect(6.9f, 8.6f, 1.1f, 2.4f, 0.55f), false);          // botões laterais
                            p.AddPath(RoundRect(6.9f, 11.6f, 1.1f, 2.4f, 0.55f), false);
                            p.AddPath(RoundRect(9.0f, 16.6f, 6.0f, 1.0f, 0.5f), false);          // linha da base
                        }
                        g.FillPath(b, p);
                    }
                    if (detail)   // nervuras da roda
                        for (int i = 0; i < 3; i++) g.FillRectangle(b, 11.2f, 6.3f + i * 1.3f, 1.6f, 0.55f);
                }
                else
                {
                    // fita: anel grosso (com almofada no topo na versão detalhada)
                    float cx = 12, cy = 12.2f;
                    using (var band = new GraphicsPath())
                    {
                        float ro = 9.4f, ri = detail ? 7.6f : 7.9f;
                        band.AddArc(cx - ro, cy - ro, ro * 2, ro * 2, 185, 170);
                        band.AddArc(cx - ri, cy - ri, ri * 2, ri * 2, 355, -170);
                        band.CloseFigure();
                        g.FillPath(b, band);
                    }
                    if (detail)
                        using (var pad = new GraphicsPath())
                        {
                            float r1 = 7.0f, r2 = 5.6f;
                            pad.AddArc(cx - r1, cy - r1, r1 * 2, r1 * 2, 228, 84);
                            pad.AddArc(cx - r2, cy - r2, r2 * 2, r2 * 2, 312, -84);
                            pad.CloseFigure();
                            g.FillPath(b, pad);
                        }
                    // conchas: casca + almofada recortada virada para dentro
                    using (var p = new GraphicsPath(FillMode.Alternate))
                    {
                        p.AddPath(RoundRect(2.0f, 12.4f, 6.6f, 9.6f, 2.8f), false);
                        p.AddPath(RoundRect(6.1f, 13.9f, 1.2f, 6.6f, 0.6f), false);
                        p.AddPath(RoundRect(15.4f, 12.4f, 6.6f, 9.6f, 2.8f), false);
                        p.AddPath(RoundRect(16.7f, 13.9f, 1.2f, 6.6f, 0.6f), false);
                        g.FillPath(b, p);
                    }
                    if (detail)   // braços que ligam a fita às conchas
                    {
                        g.FillRectangle(b, 3.4f, 11.0f, 1.6f, 1.8f);
                        g.FillRectangle(b, 19.0f, 11.0f, 1.6f, 1.8f);
                    }
                }
            }
            g.Restore(st);
        }
    }

    // ------------------------------------------------------------------ Ícone da tray
    static class TrayIcon
    {
        public static Font Font(float px, bool semibold)
        {
            string[] names = semibold
                ? new[] { "Segoe UI Variable Display Semib", "Segoe UI Variable Display", "Segoe UI Semibold", "Segoe UI" }
                : new[] { "Segoe UI Variable Text", "Segoe UI" };
            foreach (var n in names)
            {
                try
                {
                    var f = new Font(n, px, semibold && n.IndexOf("Semib") < 0 && n != "Segoe UI Variable Display" ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                    if (f.Name == n) return f;
                    f.Dispose();
                }
                catch { }
            }
            return new Font(FontFamily.GenericSansSerif, px, semibold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        // Duas linhas: [ícone rato] 81 / [ícone phones] 40
        public static Bitmap Render(int S, Device mouse, Device head)
        {
            bool lightTaskbar = Theme.ReadLight("SystemUsesLightTheme");
            Theme t = Theme.Current();
            Color fg = lightTaskbar ? Color.FromArgb(0x1B, 0x1F, 0x24) : Color.White;
            Color warn = lightTaskbar ? Color.FromArgb(0xB7, 0x79, 0x1F) : Color.FromArgb(0xF5, 0xC2, 0x6B);
            Color low = lightTaskbar ? Color.FromArgb(0xC9, 0x3A, 0x3A) : Color.FromArgb(0xFF, 0x8A, 0x80);
            Color acc = lightTaskbar ? Color.FromArgb(0x0F, 0x8A, 0x63) : Color.FromArgb(0x6E, 0xE7, 0xB7);
            Color dim = Color.FromArgb(lightTaskbar ? 110 : 120, fg);

            var bmp = new Bitmap(S, S);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float row = S / 2f;
                Device[] devs = { mouse, head };
                for (int i = 0; i < 2; i++)
                {
                    Device d = devs[i];
                    float y = i * row;
                    bool ok = d.State == DevState.Ok;
                    float gs = row;  // ícone ocupa a altura da linha
                    using (var pen = Glyphs.MakePen(ok ? fg : dim, Math.Max(1f, S / 18f)))
                        Glyphs.Device(g, pen, d.IsMouse, -row * 0.12f, y, gs);

                    string txt = ok ? (d.Level >= 100 ? "100" : d.Level.ToString()) : "–";
                    Color c = !ok ? dim : (d.Charging || d.Full) ? acc : d.Level <= 15 ? low : d.Level <= 30 ? warn : fg;
                    float x0 = row * 0.82f, avail = S - x0;
                    float px = row * 1.08f;
                    Font f = Font(px, true);
                    SizeF sz = g.MeasureString(txt, f, PointF.Empty, StringFormat.GenericTypographic);
                    if (sz.Width > avail) { f.Dispose(); px *= avail / sz.Width; f = Font(px, true); sz = g.MeasureString(txt, f, PointF.Empty, StringFormat.GenericTypographic); }
                    using (var b = new SolidBrush(c))
                        g.DrawString(txt, f, b, S - sz.Width, y + (row - sz.Height) / 2f, StringFormat.GenericTypographic);
                    f.Dispose();
                }
            }
            return bmp;
        }
    }

    // ------------------------------------------------------------------ Painel
    class Flyout : Form
    {
        readonly Monitor mon;
        Theme th;
        float k = 1f;   // escala DPI
        RectangleF refreshRect;
        bool hoverRefresh;
        System.Windows.Forms.Timer anim;
        DateTime animStart;
        int targetTop;
        public DateTime HiddenAt;
        public Action DeviceChange;

        const int W = 320, PAD = 16, HEAD = 36, CARD = 78, GAP = 8, FOOT = 22;

        public Flyout(Monitor m)
        {
            mon = m;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            anim = new System.Windows.Forms.Timer { Interval = 10 };
            anim.Tick += delegate { Animate(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80;          // WS_EX_TOOLWINDOW: fora do Alt+Tab
                cp.ClassStyle |= 0x20000;    // CS_DROPSHADOW
                return cp;
            }
        }

        int Px(float dip) { return (int)Math.Round(dip * k); }

        public void ShowNear(Point cursor)
        {
            th = Theme.Current();
            BackColor = th.Bg;
            if (!IsHandleCreated) CreateHandle();
            int dpi = 96;
            try { dpi = Native.GetDpiForWindow(Handle); } catch { }
            k = dpi / 96f;
            Native.RoundAndTint(Handle, th.Dark, th.Stroke);

            int w = Px(W), h = Px(PAD + HEAD + GAP + CARD + GAP + CARD + 10 + FOOT + PAD - 6);
            Rectangle wa = Screen.FromPoint(cursor).WorkingArea, sb = Screen.FromPoint(cursor).Bounds;
            int m = Px(12);
            int x = Math.Max(wa.Left + m, Math.Min(cursor.X - w / 2, wa.Right - w - m));
            int y;
            if (wa.Top > sb.Top) y = wa.Top + m;                 // barra em cima
            else y = wa.Bottom - h - m;                          // barra em baixo (normal)
            if (wa.Left > sb.Left) x = wa.Left + m;
            if (wa.Right < sb.Right) x = wa.Right - w - m;
            targetTop = y;
            Bounds = new Rectangle(x, y + Px(14), w, h);
            Opacity = 0;
            Show();
            Activate();
            Native.SetForegroundWindow(Handle);
            animStart = DateTime.Now;
            anim.Start();
            mon.QueryAll();
            Invalidate();
        }

        void Animate()
        {
            double t = Math.Min(1.0, (DateTime.Now - animStart).TotalMilliseconds / 180.0);
            double e = 1 - Math.Pow(1 - t, 3);   // ease-out
            Opacity = e;
            Top = targetTop + (int)Math.Round(Px(14) * (1 - e));
            if (t >= 1) { anim.Stop(); Opacity = 1; Top = targetTop; }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            HideNow();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) HideNow();
            base.OnKeyDown(e);
        }

        public void HideNow()
        {
            if (!Visible) return;
            anim.Stop();
            Hide();
            HiddenAt = DateTime.Now;
            Native.TrimMemory();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = refreshRect.Contains(e.Location);
            if (h != hoverRefresh) { hoverRefresh = h; Cursor = h ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverRefresh) { hoverRefresh = false; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (refreshRect.Contains(e.Location)) { mon.RetryOpen(); mon.QueryAll(); }
        }

        protected override void WndProc(ref Message msg)
        {
            if (msg.Msg == 0x219 && DeviceChange != null) DeviceChange();   // WM_DEVICECHANGE
            base.WndProc(ref msg);
        }

        static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (th == null) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var tf = StringFormat.GenericTypographic;

            using (var title = TrayIcon.Font(15 * k, true))
            using (var b = new SolidBrush(th.Text))
                g.DrawString("Bateria", title, b, Px(PAD), Px(PAD + 6), tf);

            float rs = Px(32);
            refreshRect = new RectangleF(Width - Px(PAD) - rs + Px(6), Px(PAD), rs, rs);
            if (hoverRefresh)
                using (var hb = new SolidBrush(th.Hover)) using (var p = Round(refreshRect, Px(4))) g.FillPath(hb, p);
            using (var pen = Glyphs.MakePen(hoverRefresh ? th.Text : th.Text2, 1.5f * k))
                Glyphs.Refresh(g, pen, refreshRect.X + Px(6), refreshRect.Y + Px(6), Px(20));

            float y = Px(PAD + HEAD + GAP);
            DrawCard(g, mon.Mouse, y);
            y += Px(CARD + GAP);
            DrawCard(g, mon.Headset, y);
            y += Px(CARD + 10);

            DateTime last = mon.Mouse.LastReply > mon.Headset.LastReply ? mon.Mouse.LastReply : mon.Headset.LastReply;
            string foot = last == DateTime.MinValue ? "À espera dos dispositivos…" : "Em tempo real · última leitura às " + last.ToString("HH:mm");
            using (var f = TrayIcon.Font(12 * k, false))
            using (var b = new SolidBrush(th.Text2))
                g.DrawString(foot, f, b, Px(PAD + 2), y + Px(2), tf);
        }

        void DrawCard(Graphics g, Device d, float y)
        {
            var tf = StringFormat.GenericTypographic;
            var r = new RectangleF(Px(PAD), y, Width - Px(PAD) * 2, Px(CARD));
            using (var p = Round(r, Px(8)))
            using (var fill = new SolidBrush(th.Card))
            using (var stroke = new Pen(th.Stroke, Math.Max(1, k)))
            {
                g.FillPath(fill, p);
                g.DrawPath(stroke, p);
            }

            bool ok = d.State == DevState.Ok;
            Color lc = th.LevelColor(d);
            float ix = r.X + Px(14), iy = r.Y + Px(14);
            using (var pen = Glyphs.MakePen(ok ? th.Text : th.Text2, 1.6f * k))
                Glyphs.Device(g, pen, d.IsMouse, ix, iy, Px(24));

            float tx = ix + Px(36);
            using (var name = TrayIcon.Font(14 * k, true))
            using (var b = new SolidBrush(th.Text))
                g.DrawString(d.Name, name, b, tx, r.Y + Px(12), tf);
            using (var sub = TrayIcon.Font(12 * k, false))
            using (var b = new SolidBrush(th.Text2))
            {
                g.DrawString(d.StatusText, sub, b, tx, r.Y + Px(32), tf);
                // estimativa por baixo da percentagem, à direita
                string est = ok ? mon.History.Estimate(d) : null;
                if (est != null)
                {
                    if (est != null && est.StartsWith("a aprender")) est = "a aprender…";
                    SizeF es = g.MeasureString(est, sub, PointF.Empty, tf);
                    g.DrawString(est, sub, b, r.Right - Px(14) - es.Width, r.Y + Px(40), tf);
                }
            }

            // percentagem à direita
            string pct = ok ? d.Level + "%" : "—";
            using (var big = TrayIcon.Font(22 * k, true))
            using (var b = new SolidBrush(ok ? th.Text : th.Text2))
            {
                SizeF sz = g.MeasureString(pct, big, PointF.Empty, tf);
                float px = r.Right - Px(14) - sz.Width;
                g.DrawString(pct, big, b, px, r.Y + Px(8), tf);
                if (ok && (d.Charging || d.Full))
                    using (var pen = Glyphs.MakePen(th.Accent, 1.6f * k))
                        Glyphs.Bolt(g, pen, px - Px(20), r.Y + Px(13), Px(16));
            }

            // barra de progresso
            float bx = r.X + Px(14), bw = r.Width - Px(28), bh = Px(4), by = r.Bottom - Px(14) - bh;
            using (var tb = new SolidBrush(th.Track)) using (var p = Round(new RectangleF(bx, by, bw, bh), bh / 2)) g.FillPath(tb, p);
            if (ok && d.Level > 0)
            {
                float fw = Math.Max(bh, bw * d.Level / 100f);
                using (var fb = new SolidBrush(lc)) using (var p = Round(new RectangleF(bx, by, fw, bh), bh / 2)) g.FillPath(fb, p);
            }
        }

        public void ThemeChanged() { th = Theme.Current(); BackColor = th.Bg; if (Visible) { Native.RoundAndTint(Handle, th.Dark, th.Stroke); Invalidate(); } }
    }

    // ------------------------------------------------------------------ Widget na barra de tarefas
    // Janela transparente (per-pixel alpha) encostada à esquerda da tray: [rato] 81%  [phones] 30%
    class Widget : Form
    {
        readonly Monitor mon;
        bool hover;
        float k = 1f;
        int barH = 48;
        Rectangle placed = Rectangle.Empty;
        bool shown;
        readonly System.Windows.Forms.Timer keeper;
        readonly Native.WinEventProc hookProc;   // guardado para o GC não o recolher
        public Action LeftClick, RightClick, LeftGame;
        public bool GameMode;
        bool light = Theme.ReadLight("SystemUsesLightTheme");   // lido uma vez; atualizado quando o tema muda
        readonly Dictionary<int, Font> fonts = new Dictionary<int, Font>();

        Font CachedNumFont(float px)
        {
            int key = (int)Math.Round(px * 10);
            Font f;
            if (!fonts.TryGetValue(key, out f)) { f = NumFont(px); fonts[key] = f; }
            return f;
        }

        public void ThemeChanged() { light = Theme.ReadLight("SystemUsesLightTheme"); Refresh2(); }

        public Widget(Monitor m)
        {
            mon = m;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            // só uma verificação lenta de reserva; o resto vem dos avisos do Windows (SetWinEventHook)
            keeper = new System.Windows.Forms.Timer { Interval = 5000 };
            keeper.Tick += delegate { Place(); };
            hookProc = delegate { if (IsHandleCreated) BeginInvoke(new Action(Place)); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x8 | 0x08000000;   // LAYERED | TOOLWINDOW | TOPMOST | NOACTIVATE
                return cp;
            }
        }

        public void Start()
        {
            CreateHandle();
            // reage logo quando outra janela (ex.: a própria barra) passa para a frente
            // avisos "fora de processo" (flag 0 = WINEVENT_OUTOFCONTEXT): não injetam nada noutras apps nem no jogo
            Native.SetWinEventHook(0x03, 0x03, IntPtr.Zero, hookProc, 0, 0, 0);   // janela ativa mudou (Alt+Tab)
            Native.SetWinEventHook(0x0B, 0x0B, IntPtr.Zero, hookProc, 0, 0, 0);   // fim de mover/redimensionar
            Native.SetWinEventHook(0x16, 0x17, IntPtr.Zero, hookProc, 0, 0, 0);   // minimizar / restaurar
            keeper.Start();
            Place();
        }

        static bool FullscreenActive()
        {
            int st;
            if (Native.SHQueryUserNotificationState(out st) == 0 && (st == 2 || st == 3 || st == 4)) return true;
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            string cls = Native.ClassOf(fg);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
            Native.RECT r; Native.GetWindowRect(fg, out r);
            Rectangle sb = Screen.FromHandle(fg).Bounds;
            return r.L <= sb.Left && r.T <= sb.Top && r.R >= sb.Right && r.B >= sb.Bottom;
        }

        // Calcula a posição a partir da barra de tarefas; esconde em ecrã inteiro ou barra escondida.
        public void Place()
        {
            IntPtr bar = Native.FindWindow("Shell_TrayWnd", null);
            Native.RECT br = new Native.RECT(), tr;
            // jogo/vídeo em ecrã inteiro: o widget esconde-se (nada por cima do jogo), mas os valores continuam a
            // ser atualizados em memória; ao sair (Alt+Tab) aparece logo e pede uma leitura fresca
            bool game = FullscreenActive();
            if (game != GameMode) { GameMode = game; if (!game && LeftGame != null) LeftGame(); }
            bool ok = !game && bar != IntPtr.Zero && Native.IsWindowVisible(bar) && Native.GetWindowRect(bar, out br);
            if (ok)
            {
                Rectangle scr = Screen.FromHandle(bar).Bounds;
                ok = br.B - br.T < br.R - br.L                                  // só barra horizontal
                     && br.T >= scr.Top - 1 && br.B <= scr.Bottom + 1
                     && (br.B - br.T) > 20 && br.T < scr.Bottom - 8;             // não está auto-escondida
                if (ok)
                {
                    IntPtr tray = Native.FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
                    int right = br.R - Px(200);
                    if (tray != IntPtr.Zero && Native.GetWindowRect(tray, out tr)) right = tr.L;
                    try { k = Native.GetDpiForWindow(bar) / 96f; } catch { k = 1f; }
                    int h = br.B - br.T;
                    if (h != barH || k != lastK) { barH = h; lastK = k; sizeDirty = true; }
                    if (sizeDirty) { cachedSize = Measure(); sizeDirty = false; }
                    Size sz = cachedSize;
                    var target = new Rectangle(right - sz.Width - Px(2), br.T + (barH - sz.Height) / 2, sz.Width, sz.Height);
                    if (target != placed || !shown) { placed = target; Render(); }
                    if (!shown) { Show(); shown = true; Render(); }
                    Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);   // TOPMOST, sem mover/ativar
                    return;
                }
            }
            if (shown) { Hide(); shown = false; }
        }

        int Px(float dip) { return (int)Math.Round(dip * k); }

        const float PADX = 6, GAP2 = 12;

        Size Measure()
        {
            float w = Px(PADX) * 2 + Px(GAP2) + Rings.Width(k, mon.Mouse, CachedNumFont) + Rings.Width(k, mon.Headset, CachedNumFont);
            return new Size((int)Math.Ceiling(w), Math.Min(barH - Px(8), Px(40)));
        }

        public static Font NumFont(float px)
        {
            foreach (var n in new[] { "Segoe UI Variable Small Semibol", "Segoe UI Semibold" })
            {
                try { var f = new Font(n, px, FontStyle.Regular, GraphicsUnit.Pixel); if (f.Name == n) return f; f.Dispose(); } catch { }
            }
            return new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        Size cachedSize;
        bool sizeDirty = true;
        float lastK;

        public void Refresh2()
        {
            sizeDirty = true;
            if (!shown) return;
            Size sz = Measure();
            if (sz != placed.Size) Place(); else Render();
        }

        void Render()
        {
            if (placed.Width <= 0) return;
            hover = placed.Contains(Cursor.Position);   // estado real, não depende de eventos perdidos

            using (var bmp = new Bitmap(placed.Width, placed.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // alpha 1 em todo o lado para receber cliques; realce como os botões da barra ao passar o rato
                    g.Clear(Color.FromArgb(1, 0, 0, 0));
                    if (hover)
                        using (var hb = new SolidBrush(light ? Color.FromArgb(18, 0, 0, 0) : Color.FromArgb(22, 255, 255, 255)))
                        using (var p = RoundPath(new RectangleF(0, 0, placed.Width, placed.Height), Px(4)))
                            g.FillPath(hb, p);

                    float x = Px(PADX), cy = placed.Height / 2f;
                    foreach (var d in new[] { mon.Mouse, mon.Headset })
                        x += Rings.Draw(g, k, d, x, cy, light, CachedNumFont) + Px(GAP2);
                }
                Push(bmp);
            }
        }

        static GraphicsPath RoundPath(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        void Push(Bitmap bmp)
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen);
            IntPtr hb = bmp.GetHbitmap(Color.FromArgb(0)), old = Native.SelectObject(mem, hb);
            try
            {
                var pt = new Native.POINT(placed.X, placed.Y);
                var sz = new Native.SIZE(placed.Width, placed.Height);
                var src = new Native.POINT(0, 0);
                var bl = new Native.BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
                Native.UpdateLayeredWindow(Handle, screen, ref pt, ref sz, mem, ref src, 0, ref bl, 2);
            }
            finally
            {
                Native.SelectObject(mem, old); Native.DeleteObject(hb); Native.DeleteDC(mem); Native.ReleaseDC(IntPtr.Zero, screen);
            }
        }

        public Rectangle ScreenRect { get { return placed; } }

        protected override void OnMouseEnter(EventArgs e) { Render(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { BeginInvoke(new Action(Render)); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && LeftClick != null) LeftClick();
            if (e.Button == MouseButtons.Right && RightClick != null) RightClick();
            base.OnMouseUp(e);
        }
    }

    // ------------------------------------------------------------------ Menu escuro
    class MenuColors : ProfessionalColorTable
    {
        readonly Theme t;
        public MenuColors(Theme t) { this.t = t; UseSystemColors = false; }
        public override Color ToolStripDropDownBackground { get { return t.Card; } }
        public override Color ImageMarginGradientBegin { get { return t.Card; } }
        public override Color ImageMarginGradientMiddle { get { return t.Card; } }
        public override Color ImageMarginGradientEnd { get { return t.Card; } }
        public override Color MenuBorder { get { return t.Stroke; } }
        public override Color MenuItemBorder { get { return t.Hover; } }
        public override Color MenuItemSelected { get { return t.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return t.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return t.Hover; } }
        public override Color SeparatorDark { get { return t.Stroke; } }
        public override Color SeparatorLight { get { return t.Card; } }
        public override Color CheckBackground { get { return t.Card; } }
        public override Color CheckSelectedBackground { get { return t.Hover; } }
        public override Color CheckPressedBackground { get { return t.Hover; } }
    }

    class MenuRenderer : ToolStripProfessionalRenderer
    {
        readonly Theme t;
        public MenuRenderer(Theme t) : base(new MenuColors(t)) { this.t = t; RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = t.Text; base.OnRenderItemText(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            using (var pen = Glyphs.MakePen(t.Accent, Math.Max(1.5f, r.Height / 9f)))
                g.DrawLines(pen, new[] { new PointF(r.X + r.Width * .2f, r.Y + r.Height * .55f),
                                         new PointF(r.X + r.Width * .42f, r.Y + r.Height * .75f),
                                         new PointF(r.X + r.Width * .82f, r.Y + r.Height * .3f) });
        }
    }

    // ------------------------------------------------------------------ App
    class App : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", AppName = "BatteryTray";
        readonly Monitor mon = new Monitor();
        readonly Flyout flyout;
        readonly Widget widget;
        ContextMenuStrip menu;

        public App(bool demo)
        {
            flyout = new Flyout(mon);
            var h = flyout.Handle;   // cria a janela (para BeginInvoke e WM_DEVICECHANGE)
            flyout.DeviceChange = delegate { mon.RetryOpen(); };

            widget = new Widget(mon);
            menu = BuildMenu();
            widget.LeftClick = delegate
            {
                if (flyout.Visible) { flyout.HideNow(); return; }
                if ((DateTime.Now - flyout.HiddenAt).TotalMilliseconds < 250) return;   // o clique que o fechou
                Rectangle r = widget.ScreenRect;
                flyout.ShowNear(new Point(r.X + r.Width / 2, r.Y));
            };
            widget.RightClick = delegate { flyout.HideNow(); menu.Show(Cursor.Position); };
            widget.LeftGame = delegate { ThreadPool.QueueUserWorkItem(delegate { mon.QueryAll(); }); };   // Alt+Tab: leitura fresca
            SystemEvents.UserPreferenceChanged += delegate
            {
                flyout.BeginInvoke(new Action(delegate { widget.ThemeChanged(); flyout.ThemeChanged(); menu = BuildMenu(); }));
            };
            SystemEvents.DisplaySettingsChanged += delegate { flyout.BeginInvoke(new Action(widget.Place)); };

            mon.Changed = delegate { try { flyout.BeginInvoke(new Action(UpdateUi)); } catch { } };
            if (demo)   // estados falsos para ver o desenho (sem tocar nos dispositivos)
            {
                mon.Mouse.State = DevState.Ok; mon.Mouse.Level = 81;
                mon.Headset.State = DevState.Ok; mon.Headset.Level = 40; mon.Headset.Charging = true;
                widget.Start();
                return;
            }
            widget.Start();
            mon.Start();
        }

        ContextMenuStrip BuildMenu()
        {
            Theme t = Theme.Current();
            var m = new ContextMenuStrip();
            m.Renderer = new MenuRenderer(t);
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;
            m.Padding = new Padding(4);
            var auto = new ToolStripMenuItem("Arrancar com o Windows");
            auto.Padding = new Padding(4, 6, 4, 6);
            auto.Click += delegate { ToggleAutostart(); };
            var quit = new ToolStripMenuItem("Sair");
            quit.Padding = new Padding(4, 6, 4, 6);
            quit.Click += delegate { Application.Exit(); };
            m.Items.Add(auto);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(quit);
            m.Opening += delegate { auto.Checked = AutostartEnabled(); };
            m.Opened += delegate { Native.RoundAndTint(m.Handle, t.Dark, t.Stroke); };
            m.Closed += delegate { Native.TrimMemory(); };
            return m;
        }

        static bool AutostartEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(AppName) != null;
        }

        static void ToggleAutostart()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k.GetValue(AppName) != null) k.DeleteValue(AppName);
                else k.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
            }
        }

        void UpdateUi()
        {
            widget.Refresh2();
            if (flyout.Visible) flyout.Invalidate();
            Native.TrimMemory();
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            if (args.Length > 1 && args[0] == "--states") { Preview.States(args[1]); return; }   // PNGs para mockups
            if (args.Length > 1 && args[0] == "--icons") { Logo.WriteSheet(args[1]); return; }    // ícones da tray em PNG
            if (args.Length > 1 && args[0] == "--check")   // diagnóstico: escreve o estado num ficheiro
            {
                var m = new Monitor(); m.History.ReadOnly = true; m.Start();
                Thread.Sleep(3500);
                var sb = new System.Text.StringBuilder();
                foreach (var d in m.Devices)
                    sb.Append(d.Model + ": " + d.State + " " + d.Level + "% carregar=" + d.Charging + " cheio=" + d.Full + "\r\n");
                System.IO.File.WriteAllText(args[1], sb.ToString());
                return;
            }
            using (var mutex = new Mutex(true, @"Local\BatteryTray", out created))
            {
                if (!created) return;
                try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) Native.SetProcessDPIAware(); }
                catch { try { Native.SetProcessDPIAware(); } catch { } }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (args.Length > 0 && args[0] == "--preview") { Preview.Run(args); return; }
                // Erros na thread da UI: regista e continua (sem diálogo); noutras threads: regista antes de fechar.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log("erro UI: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log("erro fatal: " + e.ExceptionObject);
                Application.ApplicationExit += delegate { Log("saída normal"); };
                Log("arranque");
                Application.Run(new App(args.Length > 0 && args[0] == "--demo"));
            }
        }

        // Registo mínimo em %LOCALAPPDATA%\BatteryTray\log.txt (só arranque, saída e erros; corta a 64 KB).
        public static void Log(string msg)
        {
            try
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BatteryTray");
                System.IO.Directory.CreateDirectory(dir);
                string f = System.IO.Path.Combine(dir, "log.txt");
                if (System.IO.File.Exists(f) && new System.IO.FileInfo(f).Length > 65536) System.IO.File.Delete(f);
                System.IO.File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + "\r\n");
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ Pré-visualização (para testar o desenho)
    static class Preview
    {
        // cada estado do widget num PNG transparente, à escala real (1×), para montar mockups
        public static void States(string dir)
        {
            var fonts = new Dictionary<int, Font>();
            Func<float, Font> font = delegate (float px) { int key = (int)Math.Round(px * 10); Font f; if (!fonts.TryGetValue(key, out f)) { f = Widget.NumFont(px); fonts[key] = f; } return f; };
            Func<int, bool, bool, Device> mk = delegate (int lvl, bool chg, bool mouse) { return new Device { IsMouse = mouse, State = DevState.Ok, Level = lvl, Charging = chg }; };
            var sets = new[] {
                new[] { mk(84, false, true), mk(60, false, false) },
                new[] { mk(89, true, true), mk(60, false, false) },
                new[] { mk(84, false, true), mk(41, true, false) },
                new[] { mk(84, false, true), mk(25, false, false) },
                new[] { mk(84, false, true), mk(12, false, false) },
                new[] { mk(91, false, true), new Device { IsMouse = false, State = DevState.Off } } };
            for (int i = 0; i < sets.Length; i++)
            {
                float w = 6 * 2 + 12;
                foreach (var d in sets[i]) w += Rings.Width(1f, d, font);
                using (var bmp = new Bitmap((int)Math.Ceiling(w), 40, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    float x = 6;
                    foreach (var d in sets[i]) x += Rings.Draw(g, 1f, d, x, 20, false, font) + 12;
                    bmp.Save(System.IO.Path.Combine(dir, "state_" + i + ".png"));
                }
            }
        }

        // estados de exemplo do widget, a 1× e 2×, sobre barra escura e clara
        static void WidgetSheet(string file)
        {
            var fonts = new Dictionary<int, Font>();
            Func<float, Font> font = delegate (float px) { int key = (int)Math.Round(px * 10); Font f; if (!fonts.TryGetValue(key, out f)) { f = Widget.NumFont(px); fonts[key] = f; } return f; };
            Func<int, bool, bool, Device> mk = delegate (int lvl, bool chg, bool mouse) { return new Device { IsMouse = mouse, State = DevState.Ok, Level = lvl, Charging = chg }; };
            var sets = new[] {
                new[] { mk(84, false, true), mk(60, false, false) },
                new[] { mk(89, true, true), mk(60, false, false) },
                new[] { mk(84, false, true), mk(25, false, false) },
                new[] { mk(84, false, true), mk(12, false, false) },
                new[] { mk(100, false, true), new Device { IsMouse = false, State = DevState.Off } } };
            int W = 1100, rowH = 64;
            using (var bmp = new Bitmap(W, rowH * 4))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                int row = 0;
                foreach (bool light in new[] { false, true })
                    foreach (float k in new[] { 1f, 2f })
                    {
                        using (var bg = new SolidBrush(light ? Color.FromArgb(0xEE, 0xEE, 0xEE) : Color.FromArgb(0x1C, 0x1C, 0x1C)))
                            g.FillRectangle(bg, 0, row * rowH, W, rowH);
                        float x = 12, cy = row * rowH + rowH / 2f;
                        foreach (var set in sets)
                        {
                            foreach (var d in set) x += Rings.Draw(g, k, d, x, cy, light, font) + 12 * k;
                            x += 18 * k;
                        }
                        row++;
                    }
                bmp.Save(file);
            }
        }

        public static void Run(string[] args)
        {
            var m = new Monitor();
            m.Mouse.State = DevState.Ok; m.Mouse.Level = 81;
            m.Headset.State = DevState.Ok; m.Headset.Level = 40; m.Headset.Charging = true;
            string dir = args.Length > 1 ? args[1] : ".";
            WidgetSheet(System.IO.Path.Combine(dir, "widget.png"));
            foreach (int s in new[] { 16, 20, 24, 32 })
                using (var b = TrayIcon.Render(s, m.Mouse, m.Headset))
                using (var big = new Bitmap(s * 6, s * 6))
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Theme.ReadLight("SystemUsesLightTheme") ? Color.FromArgb(0xEE, 0xEE, 0xEE) : Color.FromArgb(0x20, 0x20, 0x20));
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(b, 0, 0, s * 6, s * 6);
                    big.Save(System.IO.Path.Combine(dir, "tray_" + s + ".png"));
                }
            var f = new Flyout(m);
            f.ShowNear(new Point(Screen.PrimaryScreen.WorkingArea.Right - 200, Screen.PrimaryScreen.WorkingArea.Bottom));
            var t = new System.Windows.Forms.Timer { Interval = 600 };
            t.Tick += delegate
            {
                t.Stop();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                    bmp.Save(System.IO.Path.Combine(dir, "flyout.png"));
                }
                Application.Exit();
            };
            t.Start();
            Application.Run();
        }
    }
}
