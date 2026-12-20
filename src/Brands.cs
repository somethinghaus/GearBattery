// SteelSeries, HyperX, Corsair and Logitech headsets (beta): battery over each brand's own dongle protocol.
// Protocol facts as documented by the open-source projects HeadsetControl (github.com/Sapd/HeadsetControl)
// and rivalcfg (github.com/flozz/rivalcfg); this is our own code, not theirs.
// Every request here only ASKS for battery, charging or connection state. Nothing changes a device setting.
//
// Byte convention (the one both projects use): a request's byte 0 is the report ID; a reply whose report ID
// is 0 has that byte removed (HidIo.Normalize), so offsets match the projects' documentation.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GearBattery
{
    class Reading { public int Level = -1; public bool Charging, Off; }

    class Query
    {
        public byte[] Req;
        public Func<byte[], bool> Match;      // is this reply the answer to Req (and not another app's traffic)?
        public Action<byte[], Reading> Apply;
    }

    class Proto
    {
        public string Brand, Name;
        public ushort Vid;
        public ushort[] Pids;
        public int Mi = -1;              // USB interface, -1: any
        public ushort Page, Usage;       // 0: any
        public DeviceKind Kind = DeviceKind.Headset;
        public Func<ushort, Query[]> Queries;

        public Query[] QueriesFor(ushort pid) { return Queries(pid); }

        public bool Has(ushort vid, ushort pid) { return vid == Vid && Array.IndexOf(Pids, pid) >= 0; }

        public HidCol Pick(HidDev d)
        {
            HidCol best = null;
            foreach (var c in d.Cols)
            {
                if (Mi >= 0 && c.Mi >= 0 && c.Mi != Mi) continue;
                if (Page != 0 && c.Page != Page) continue;
                if (Usage != 0 && c.Usage != Usage) continue;
                if (c.OutLen == 0 || c.InLen == 0) continue;
                if (best == null || (Mi >= 0 && c.Mi == Mi && best.Mi != Mi)) best = c;
            }
            return best;
        }
    }

    static class Brands
    {
        static bool Len(byte[] r, int n) { return r != null && r.Length >= n; }
        static int Clamp(double v) { return (int)Math.Max(0, Math.Min(100, Math.Round(v))); }
        static ushort[] P(params int[] x) { var r = new ushort[x.Length]; for (int i = 0; i < x.Length; i++) r[i] = (ushort)x[i]; return r; }
        static byte[] B(params int[] x) { var r = new byte[x.Length]; for (int i = 0; i < x.Length; i++) r[i] = (byte)x[i]; return r; }

        static Query[] One(byte[] req, Func<byte[], bool> match, Action<byte[], Reading> apply)
        {
            return new[] { new Query { Req = req, Match = match, Apply = apply } };
        }

        // HyperX Cloud Flight: millivolts to percent (curve from HeadsetControl's documentation)
        public static int CloudFlightPercent(int mv)
        {
            if (mv <= 3648) return Clamp(0.00125 * mv);
            if (mv > 3975) return 100;
            double v = mv;
            return Clamp(2.547505e-8 * Math.Pow(v, 4) - 3.900299e-4 * Math.Pow(v, 3) + 2.238321 * v * v - 5706.256 * v + 5452299);
        }

        static int FlightMv(byte[] r) { return (r[3] << 8) | r[4]; }

        static readonly ushort[] NovaDiscrete = P(0x2202, 0x2206, 0x220A, 0x223A, 0x227A, 0x22A4);

        public static readonly Proto[] All =
        {
            // ---------------------------------------------------------------- SteelSeries headsets
            new Proto { Brand = "SteelSeries", Name = "Arctis Nova Pro Wireless", Vid = 0x1038, Pids = P(0x12E0, 0x12E5), Mi = 4,
                Queries = pid => One(B(0x06, 0xB0), r => Len(r, 16) && r[1] == 0xB0 && r[6] <= 8,
                    (r, x) => { x.Level = Clamp(r[6] * 12.5); x.Charging = r[15] == 0x02; x.Off = r[15] == 0x01; }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis Nova 7", Vid = 0x1038, Mi = 3, Page = 0xFFC0, Usage = 1,
                Pids = P(0x2202, 0x22A1, 0x227E, 0x2206, 0x2258, 0x229E, 0x22AD, 0x223A, 0x22A9, 0x227A, 0x22A4, 0x22A5, 0x220A, 0x22A7, 0x2298),
                Queries = pid => One(B(0x00, 0xB0), r => Len(r, 4) && r[3] <= 3 && r[2] <= (Array.IndexOf(NovaDiscrete, pid) >= 0 ? 4 : 100),
                    (r, x) => { x.Off = r[3] == 0; x.Charging = r[3] == 1 || r[3] == 2; x.Level = Array.IndexOf(NovaDiscrete, pid) >= 0 ? Clamp(r[2] * 25) : Clamp(r[2]); }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis 7+", Vid = 0x1038, Mi = 3, Page = 0xFFC0, Usage = 1, Pids = P(0x220E, 0x2212, 0x2216, 0x2236),
                Queries = pid => One(B(0x00, 0xB0), r => Len(r, 4) && r[2] <= 4 && r[3] <= 1,
                    (r, x) => { x.Off = r[1] == 0x01; x.Level = Clamp(r[2] * 25); x.Charging = r[3] == 1; }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis Nova 5", Vid = 0x1038, Mi = 3, Page = 0xFFC0, Usage = 1, Pids = P(0x2269, 0x226D, 0x2232, 0x2253),
                Queries = pid => One(B(0x00, 0xB0), r => Len(r, 5) && r[3] <= 100 && r[4] <= 1,
                    (r, x) => { x.Off = r[1] == 0x02; x.Level = Clamp(r[3]); x.Charging = r[4] == 1; }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis 7", Vid = 0x1038, Mi = 5, Page = 0xFF43, Usage = 0x0202, Pids = P(0x1260, 0x12AD, 0x1252, 0x1280),
                Queries = pid => One(B(0x06, 0x18), r => Len(r, 3) && r[2] <= 100, (r, x) => { x.Level = Clamp(r[2]); }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis 1 Wireless", Vid = 0x1038, Mi = 3, Page = 0xFF43, Usage = 0x0202, Pids = P(0x12B3, 0x12B6, 0x12D7, 0x12D5),
                Queries = pid => One(B(0x06, 0x12), r => Len(r, 4) && r[2] <= 1 && r[3] <= 100, (r, x) => { x.Off = r[2] == 0x01; x.Level = Clamp(r[3]); }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis 9", Vid = 0x1038, Mi = 0, Pids = P(0x12C2, 0x12C4),
                Queries = pid => One(B(0x00, 0x20), r => Len(r, 5) && r[3] >= 0x5A && r[3] <= 0xA4 && r[4] <= 1,
                    (r, x) => { x.Level = Clamp((r[3] - 0x64) * 100.0 / (0x9A - 0x64)); x.Charging = r[4] == 1; }) },

            // ---------------------------------------------------------------- SteelSeries mice (rivalcfg)
            new Proto { Brand = "SteelSeries", Name = "Aerox / Prime Wireless", Vid = 0x1038, Mi = 3, Kind = DeviceKind.Mouse,
                Pids = P(0x1838, 0x1878, 0x1852, 0x185C, 0x1860, 0x1858, 0x1874, 0x1840, 0x1848,    // 2.4 GHz dongle
                         0x183A, 0x187A, 0x1854, 0x185E, 0x1862, 0x185A, 0x1876, 0x1842, 0x184A),   // cable
                Queries = pid => One(B(0x00, IsAeroxCable(pid) ? 0x92 : 0xD2), r => Len(r, 2) && (r[1] & 0x7F) >= 1 && (r[1] & 0x7F) <= 21,
                    (r, x) => { x.Charging = (r[1] & 0x80) != 0; x.Level = Clamp(((r[1] & 0x7F) - 1) * 5); }) },
            new Proto { Brand = "SteelSeries", Name = "Rival 3 Wireless", Vid = 0x1038, Mi = 3, Kind = DeviceKind.Mouse, Pids = P(0x1830, 0x1872),
                Queries = pid => One(B(0x00, 0xAA, 0x01), r => Len(r, 3) && r[0] <= 100, (r, x) => { x.Level = Clamp(r[0]); x.Charging = r[2] != 0; }) },
            new Proto { Brand = "SteelSeries", Name = "Rival 650 Wireless", Vid = 0x1038, Mi = 0, Kind = DeviceKind.Mouse, Pids = P(0x1726, 0x172B),
                Queries = pid => One(B(0x00, 0xAA, 0x01), r => Len(r, 3) && r[0] <= 100, (r, x) => { x.Level = Clamp(r[0]); x.Charging = r[2] != 0; }) },

            // ---------------------------------------------------------------- HyperX
            new Proto { Brand = "HyperX", Name = "Cloud II Wireless", Vid = 0x03F0, Mi = 0, Page = 0xFF90, Usage = 0x0303, Pids = P(0x0696, 0x018B),
                Queries = pid => new[] {
                    new Query { Req = B(0x06, 0xFF, 0xBB, 0x02, 0x00), Match = r => Len(r, 8) && r[0] == 0x06 && r[2] == 0xBB && r[3] == 0x02, Apply = (r, x) => { x.Level = Clamp(r[7]); } },
                    new Query { Req = B(0x06, 0xFF, 0xBB, 0x03, 0x00), Match = r => Len(r, 5) && r[0] == 0x06 && r[2] == 0xBB && r[3] == 0x03, Apply = (r, x) => { x.Charging = r[4] == 1; } } } },
            new Proto { Brand = "HyperX", Name = "Cloud III S Wireless", Vid = 0x03F0, Mi = 3, Pids = P(0x02CC),
                Queries = pid => new[] {
                    new Query { Req = B(0x0C, 0x02, 0x03, 0x01, 0x00, 0x06), Match = r => Len(r, 7) && r[0] == 0x0C && r[3] == 0x01 && r[5] == 0x06,
                                Apply = (r, x) => { if (r[6] > 100) x.Off = true; else x.Level = r[6]; } },
                    new Query { Req = B(0x0C, 0x02, 0x03, 0x01, 0x00, 0x48), Match = r => Len(r, 7) && r[0] == 0x0C && r[3] == 0x01 && r[5] == 0x48, Apply = (r, x) => { x.Charging = r[6] == 1; } },
                    new Query { Req = B(0x0C, 0x02, 0x03, 0x01, 0x00, 0x02), Match = r => Len(r, 7) && r[0] == 0x0C && r[3] == 0x01 && r[5] == 0x02, Apply = (r, x) => { if (r[6] != 0x02) x.Off = true; } } } },
            new Proto { Brand = "HyperX", Name = "Cloud Alpha 2 Wireless", Vid = 0x03F0, Mi = 2, Page = 0xFF13, Usage = 0xFF00, Pids = P(0x08BE),
                Queries = pid => new[] {
                    new Query { Req = B(0x52, 0x01), Match = r => Len(r, 3) && r[0] == 0x53 && r[1] == 0x01, Apply = (r, x) => { if (r[2] == 0) x.Off = true; } },
                    new Query { Req = B(0x50, 0x02), Match = r => Len(r, 4) && r[0] == 0x51 && r[1] == 0x02, Apply = (r, x) => { x.Level = Clamp(r[2]); x.Charging = r[3] == 1; } } } },
            new Proto { Brand = "HyperX", Name = "Cloud Alpha Wireless", Vid = 0x03F0, Mi = 0, Pids = P(0x098D),
                Queries = pid => new[] {
                    new Query { Req = B(0x21, 0xBB, 0x03), Match = r => Len(r, 4) && r[0] == 0x21 && r[1] == 0xBB && r[2] == 0x03, Apply = (r, x) => { if (r[3] == 0x01) x.Off = true; } },
                    new Query { Req = B(0x21, 0xBB, 0x0C), Match = r => Len(r, 4) && r[0] == 0x21 && r[1] == 0xBB && r[2] == 0x0C, Apply = (r, x) => { x.Charging = r[3] == 1; } },
                    new Query { Req = B(0x21, 0xBB, 0x0B), Match = r => Len(r, 4) && r[0] == 0x21 && r[1] == 0xBB && r[2] == 0x0B, Apply = (r, x) => { x.Level = Clamp(r[3]); } } } },
            new Proto { Brand = "HyperX", Name = "Cloud Flight", Vid = 0x0951, Mi = 0, Pids = P(0x16C4, 0x1723),
                Queries = pid => One(B(0x21, 0xFF, 0x05), r => Len(r, 5) && FlightMv(r) >= 3000 && FlightMv(r) <= 4500,
                    (r, x) => { int mv = FlightMv(r); if (mv > 4107) x.Charging = true; else x.Level = CloudFlightPercent(mv); }) },

            // ---------------------------------------------------------------- Corsair
            new Proto { Brand = "Corsair", Name = "Void Wireless", Vid = 0x1B1C, Mi = 3, Page = 0xFFC5, Usage = 1,
                Pids = P(0x1B27, 0x0A14, 0x0A16, 0x0A1D, 0x0A1A, 0x1B2A, 0x0A55, 0x0A51, 0x0A52, 0x0A38, 0x0A4F, 0x0A2B, 0x0A75, 0x0A56),
                Queries = pid => One(B(0xC9, 0x64), r => Len(r, 5) && r[0] == 0x64,
                    (r, x) => { x.Level = Clamp(r[2] & 0x7F); x.Off = r[4] == 0; x.Charging = r[4] == 4 || r[4] == 5; }) },
            new Proto { Brand = "Corsair", Name = "Virtuoso", Vid = 0x1B1C, Mi = 3, Page = 0xFF42, Usage = 1, Pids = P(0x0A64, 0x0A62, 0x0A3E, 0x0A3D),
                Queries = pid => {
                    byte target = (byte)(pid == 0x0A62 || pid == 0x0A3D ? 0x08 : 0x09);   // by cable: ask the headset itself
                    return new[] {
                        new Query { Req = B(0x02, target, 0x02, 0x0F), Match = r => Len(r, 8) && r[0] == 0x01 && r[2] == 0x02, Apply = (r, x) => {
                            if (r[3] != 0) { x.Off = true; return; }
                            x.Level = Clamp(BitConverter.ToUInt32(r, 4) / 10.0); } },
                        new Query { Req = B(0x02, target, 0x02, 0x10), Match = r => Len(r, 8) && r[0] == 0x01 && r[2] == 0x02, Apply = (r, x) => {
                            if (r[3] == 0) x.Charging = BitConverter.ToUInt32(r, 4) == 1; } } };
                } },

            // ---------------------------------------------------------------- Logitech PRO X 2 LIGHTSPEED (not HID++)
            new Proto { Brand = "Logitech", Name = "PRO X 2 LIGHTSPEED", Vid = 0x046D, Mi = 3, Page = 0xFFA0, Usage = 1, Pids = P(0x0AF7),
                Queries = pid => new[] {
                    new Query { Req = B(0x51, 0x08, 0x00, 0x03, 0x1A, 0x00, 0x03, 0x00, 0x04, 0x0A),
                                Match = r => Len(r, 13) && r[0] == 0x51 && ((r[1] == 0x0B && r[8] == 0x04) || r[1] == 0x05),
                                Apply = (r, x) => { if (r[1] == 0x05) { if (r[6] == 0) x.Off = true; return; } x.Level = Clamp(r[10]); x.Charging = r[12] == 0x02; } } } },
        };

        static bool IsAeroxCable(ushort pid) { return Array.IndexOf(P(0x183A, 0x187A, 0x1854, 0x185E, 0x1862, 0x185A, 0x1876, 0x1842, 0x184A), pid) >= 0; }

        public static Proto For(ushort vid, ushort pid)
        {
            foreach (var p in All) if (p.Has(vid, pid)) return p;
            return null;
        }

        static readonly string[] Prefixes = { "SteelSeries ", "HyperX ", "HP HyperX ", "Corsair ", "CORSAIR ", "Logitech ", "Kingston " };

        public static string NameOf(Proto p, string product)
        {
            string n = (product ?? "").Trim();
            foreach (var x in Prefixes) if (n.StartsWith(x, StringComparison.OrdinalIgnoreCase)) n = n.Substring(x.Length).Trim();
            return n.Length > 2 ? n : p.Name;
        }
    }

    class BrandReader
    {
        readonly Func<HidCol, byte[], Func<byte[], bool>, byte[]> transact;   // the matching reply, or null
        readonly Action<Device> added, changed;
        readonly Dictionary<string, Device> devices = new Dictionary<string, Device>();
        public Action<Device, Action> Log;
        int busy;

        public BrandReader(Func<HidCol, byte[], Func<byte[], bool>, byte[]> transact, Action<Device> added, Action<Device> changed)
        {
            this.transact = transact; this.added = added; this.changed = changed;
        }

        public void Query()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            try { Poll(HidScan.Current().FindAll(d => Brands.For(d.Vid, d.Pid) != null)); }
            catch { }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        internal void Poll(List<HidDev> list)
        {
            var present = new HashSet<string>();   // a dongle or cable of this device is plugged in
            var ok = new HashSet<string>();        // read this round
            var off = new HashSet<string>();       // plugged in, but the device did not answer
            foreach (var d in list)
            {
                var p = Brands.For(d.Vid, d.Pid);
                if (p == null) continue;
                var col = p.Pick(d);
                if (col == null) continue;
                string name = Brands.NameOf(p, d.Product);
                string key = Generic.Slug(p.Brand.ToLowerInvariant().Substring(0, 2) + "-", name);
                present.Add(key);
                if (ok.Contains(key)) continue;   // already read through its dongle or its cable
                var r = new Reading();
                bool answered = false;
                foreach (var q in p.QueriesFor(d.Pid))
                {
                    var rep = transact(col, q.Req, q.Match);
                    if (rep == null) break;   // silent: off or out of range; do not wait for the other questions
                    answered = true;
                    q.Apply(rep, r);
                    if (r.Off) break;
                }
                Device dev;
                devices.TryGetValue(key, out dev);
                if (!answered || r.Off) { off.Add(key); continue; }
                if (r.Level < 0 && !(r.Charging && dev != null)) continue;   // nothing to show yet
                ok.Add(key);
                if (dev == null)
                {
                    dev = new Device { Key = key, Name = name, Model = name, Kind = p.Kind };
                    devices[key] = dev;
                    if (added != null) added(dev);
                }
                int lvl = r.Level >= 0 ? r.Level : dev.Level;   // some headsets give no level while charging
                bool full = r.Charging && lvl >= 100, chg = r.Charging && !full;
                Device dd = dev;
                Action a = delegate { dd.Accept(lvl, chg, full); };
                if (Log != null) Log(dd, a); else a();
                Set(dev, DevState.Ok);
            }
            foreach (var dev in devices.Values)
            {
                if (ok.Contains(dev.Key)) continue;
                if (off.Contains(dev.Key)) Set(dev, DevState.Off);
                else if (!present.Contains(dev.Key)) Set(dev, DevState.NoReceiver);
            }
        }

        void Set(Device d, DevState s)
        {
            d.State = s;
            if (changed != null) changed(d);
        }
    }

    // one request, one matching reply, with a time limit; other apps' traffic on the same collection is skipped
    static class HidIo
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, byte[] buf, int len, IntPtr written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, byte[] buf, int len, IntPtr read, IntPtr ov);

        // as the projects count bytes: a reply whose report ID is 0 loses that byte
        public static byte[] Normalize(byte[] raw)
        {
            if (raw == null || raw.Length == 0 || raw[0] != 0) return raw;
            var r = new byte[raw.Length - 1];
            Array.Copy(raw, 1, r, 0, r.Length);
            return r;
        }

        public static byte[] Transact(HidCol c, byte[] req, Func<byte[], bool> match)
        {
            try
            {
                using (var h = Native.CreateFile(c.Path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero))
                {
                    if (h.IsInvalid) return null;
                    var outBuf = new byte[c.OutLen];
                    Array.Copy(req, outBuf, Math.Min(req.Length, outBuf.Length));
                    if (!Io(h, outBuf, true, 300)) return null;
                    var until = DateTime.UtcNow.AddMilliseconds(1000);
                    for (int i = 0; i < 8 && DateTime.UtcNow < until; i++)
                    {
                        var inBuf = new byte[c.InLen];
                        int ms = Math.Max(1, (int)(until - DateTime.UtcNow).TotalMilliseconds);
                        if (!Io(h, inBuf, false, ms)) return null;
                        var r = Normalize(inBuf);
                        if (match(r)) return r;
                    }
                }
            }
            catch { }
            return null;
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, int inLen, byte[] outBuf, int outLen, IntPtr returned, IntPtr ov);
        const uint IOCTL_HID_GET_FEATURE = 0xB0192, IOCTL_HID_GET_INPUT_REPORT = 0xB01A2;

        // GET_REPORT with a time limit (HidD_GetFeature/HidD_GetInputReport can wait forever on a device that never answers)
        public static bool GetReport(string path, byte[] buf, bool feature, int timeoutMs)
        {
            try
            {
                using (var h = Native.CreateFile(path, 0, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero))
                {
                    if (h.IsInvalid) return false;
                    uint code = feature ? IOCTL_HID_GET_FEATURE : IOCTL_HID_GET_INPUT_REPORT;
                    return Run(h, buf, ov => DeviceIoControl(h, code, IntPtr.Zero, 0, buf, buf.Length, IntPtr.Zero, ov), timeoutMs);
                }
            }
            catch { return false; }
        }

        static bool Io(SafeFileHandle h, byte[] buf, bool write, int timeoutMs)
        {
            return Run(h, buf, ov => write ? WriteFile(h, buf, buf.Length, IntPtr.Zero, ov) : ReadFile(h, buf, buf.Length, IntPtr.Zero, ov), timeoutMs);
        }

        static bool Run(SafeFileHandle h, byte[] buf, Func<IntPtr, bool> start, int timeoutMs)
        {
            using (var ev = new ManualResetEvent(false))
            {
                int size = IntPtr.Size * 3 + 8;
                IntPtr ov = Marshal.AllocHGlobal(size);
                var pin = GCHandle.Alloc(buf, GCHandleType.Pinned);
                try
                {
                    for (int i = 0; i < size; i++) Marshal.WriteByte(ov, i, 0);
                    Marshal.WriteIntPtr(ov, IntPtr.Size * 2 + 8, ev.SafeWaitHandle.DangerousGetHandle());
                    bool ok = start(ov);
                    if (!ok && Marshal.GetLastWin32Error() != Native.ERROR_IO_PENDING) return false;
                    int n;
                    if (!ok && !ev.WaitOne(timeoutMs))
                    {
                        Native.CancelIoEx(h, ov);
                        Native.GetOverlappedResult(h, ov, out n, true);   // wait for the cancel before freeing the buffers
                        return false;
                    }
                    return Native.GetOverlappedResult(h, ov, out n, false) && n > 0;
                }
                finally { pin.Free(); Marshal.FreeHGlobal(ov); }
            }
        }
    }
}
