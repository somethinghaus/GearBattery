// Razer (beta): battery of Razer wireless mice, read from the dongle or the cable.
// Protocol facts as documented by the OpenRazer project (openrazer.github.io); this is our own code, not theirs.
// A request is a 90-byte HID feature report: [0] status, [1] transaction ID, [2..3] remaining packets, [4] protocol,
// [5] data size, [6] command class, [7] command, [8..87] arguments, [88] XOR checksum of bytes 2..87, [89] reserved.
// Windows adds the report ID (0) in front, so every index below is one higher.
// Only asks for the battery and the charging state (class 0x07); changes no mouse setting. Coexists with Synapse.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GearBattery
{
    static class Razer
    {
        public const ushort Vid = 0x1532;
        public const int ReportLen = 91;   // report ID + 90 bytes
        public const byte ClassPower = 0x07, CmdBattery = 0x80, CmdCharging = 0x84;
        public const byte Ok = 0x02, Busy = 0x01;
        // the transaction ID depends on the model: newest mice first (Viper V3/V4 Pro, DeathAdder V3/V4 Pro, Basilisk V3 Pro…)
        public static readonly byte[] Transactions = { 0x1F, 0x3F, 0xFF };

        public static byte[] Request(byte txn, byte cls, byte cmd, byte size)
        {
            var r = new byte[ReportLen];
            r[2] = txn; r[6] = size; r[7] = cls; r[8] = cmd;
            r[89] = Crc(r);
            return r;
        }

        public static byte Crc(byte[] r)
        {
            byte c = 0;
            for (int i = 3; i < 89; i++) c ^= r[i];
            return c;
        }

        // the status of our reply (2 = done), or -1 if this is not the reply to our request (e.g. Synapse's)
        public static int Status(byte[] r, byte txn, byte cls, byte cmd)
        {
            if (r == null || r.Length < ReportLen || r[2] != txn || r[7] != cls || r[8] != cmd) return -1;
            return r[1];
        }

        public static int Arg(byte[] r, int i) { return r[9 + i]; }

        public static int Percent(int raw) { return Math.Max(0, Math.Min(100, (raw * 100 + 127) / 255)); }

        static readonly string[] Suffixes = { " Wireless Receiver", " Receiver", " Dongle", " (Wired)", " (Wireless)", " Wired", " Wireless" };

        public static string CleanName(string product)
        {
            string n = (product ?? "").Trim();
            if (n.StartsWith("Razer ", StringComparison.OrdinalIgnoreCase)) n = n.Substring(6).Trim();
            bool again = true;
            while (again)
            {
                again = false;
                foreach (var s in Suffixes)
                    if (n.EndsWith(s, StringComparison.OrdinalIgnoreCase)) { n = n.Substring(0, n.Length - s.Length).Trim(); again = true; }
            }
            // a shared dongle (HyperPolling) does not say which mouse is behind it
            if (n.Length == 0 || n.IndexOf("HyperPolling", StringComparison.OrdinalIgnoreCase) >= 0) return "Razer mouse";
            return n;
        }

        public static string Key(string name)
        {
            var sb = new StringBuilder("rz-");
            bool dash = false;
            foreach (char ch in name.ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) { sb.Append(ch); dash = false; }
                else if (!dash && sb.Length > 3) { sb.Append('-'); dash = true; }
            }
            return sb.ToString().TrimEnd('-');
        }

        public static DeviceKind KindOf(string name)
        {
            foreach (var k in new[] { "BlackWidow", "Huntsman", "DeathStalker", "Ornata", "Cynosa", "Pro Type" })
                if (name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return DeviceKind.Keyboard;
            return DeviceKind.Mouse;
        }
    }

    // one Razer HID collection with the 90-byte feature report
    class RazerHid { public string Path, Product; }

    class RazerReader
    {
        readonly Func<string, byte[], byte[]> exchange;
        readonly Action<Device> added;
        readonly Action<Device> changed;   // a device's state or reading was updated
        readonly Action<Device, Action> log;
        readonly Dictionary<string, Device> devices = new Dictionary<string, Device>();
        readonly Dictionary<string, byte> txnOf = new Dictionary<string, byte>();   // path -> working transaction ID
        readonly HashSet<string> silent = new HashSet<string>();   // paths that answered no ID (not a mouse): skipped until Retry
        const int NoReply = -1, Silent = -2;
        int busy, version, foundVersion = -1;
        List<RazerHid> found;

        public RazerReader(Func<string, byte[], byte[]> exchange, Action<Device> added, Action<Device> changed, Action<Device, Action> log)
        {
            this.exchange = exchange; this.added = added; this.changed = changed; this.log = log;
        }

        // the dongle may have changed (plugged in or out): list the collections again and probe the silent ones
        public void Retry() { Interlocked.Increment(ref version); }

        // reads every Razer collection once; runs on a pool thread (each exchange waits for the device)
        public void Query()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            try
            {
                // a Retry during the read (device plugged in meanwhile) makes it list and read again
                for (int pass = 0; pass < 3; pass++)
                {
                    int v = Thread.VolatileRead(ref version);
                    List<RazerHid> list = found;
                    if (list == null || foundVersion != v) { list = RazerHidIo.Find(); found = list; foundVersion = v; }
                    Poll(list);
                    if (Thread.VolatileRead(ref version) == v) break;
                }
            }
            catch { }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        int seenVersion;

        internal void Poll(IList<RazerHid> list)
        {
            int v = Thread.VolatileRead(ref version);
            if (v != seenVersion) { silent.Clear(); seenVersion = v; }
            var present = new HashSet<string>();   // a collection of this mouse is plugged in
            var ok = new HashSet<string>();        // read this round
            var off = new HashSet<string>();       // the dongle answered, the mouse did not
            foreach (var h in list)
            {
                string name = Razer.CleanName(h.Product), key = Razer.Key(name);
                present.Add(key);
                if (ok.Contains(key) || silent.Contains(h.Path)) continue;   // the same mouse already read through another collection
                int raw; bool charging;
                int st = Read(h.Path, out raw, out charging);
                if (st == Silent) { silent.Add(h.Path); continue; }
                if (st == NoReply) continue;                                 // a missed reply: keep what we had
                if (st != Razer.Ok || (raw == 0 && !charging)) { off.Add(key); continue; }   // mouse off, out of range or waking up
                ok.Add(key);
                Device d;
                if (!devices.TryGetValue(key, out d))
                {
                    d = new Device { Key = key, Name = name, Model = name, Kind = Razer.KindOf(name) };
                    devices[key] = d;
                    if (added != null) added(d);
                }
                int lvl = Razer.Percent(raw);
                bool full = charging && lvl >= 100;
                Device dd = d;
                Action accept = delegate { dd.Accept(full ? 100 : lvl, charging && !full, full); };
                if (log != null) log(dd, accept); else accept();
                SetState(d, DevState.Ok);
            }
            foreach (var d in devices.Values)
            {
                if (ok.Contains(d.Key)) continue;
                if (off.Contains(d.Key)) SetState(d, DevState.Off);
                else if (!present.Contains(d.Key)) SetState(d, DevState.NoReceiver);
            }
        }

        // asks for the battery (and the charging state). Returns 2 when read, another status when the device answered
        // without a reading, NoReply when nothing usable came back, Silent when no transaction ID is understood here.
        int Read(string path, out int raw, out bool charging)
        {
            raw = 0; charging = false;
            byte known;
            if (txnOf.TryGetValue(path, out known))
            {
                int st = Ask(path, known, out raw, out charging);
                if (st != 0x03 && st != 0x05) return st;
                txnOf.Remove(path);   // "failure" or "not supported" with the old ID (e.g. new firmware): look again
            }
            bool answered = false;
            int last = NoReply;
            foreach (byte t in Razer.Transactions)
            {
                int st = Ask(path, t, out raw, out charging);
                if (st == Razer.Ok) { txnOf[path] = t; return st; }
                if (st == 0x04) { answered = true; last = st; }   // this ID reached the dongle, the mouse did not answer
                else if (st == NoReply) answered = true;          // nothing came back: do not rule this path out
            }
            return answered ? last : Silent;
        }

        int Ask(string path, byte t, out int raw, out bool charging)
        {
            raw = 0; charging = false;
            byte[] rep = exchange(path, Razer.Request(t, Razer.ClassPower, Razer.CmdBattery, 2));
            int st = Razer.Status(rep, t, Razer.ClassPower, Razer.CmdBattery);
            if (st == Razer.Busy) st = Razer.Ok;   // as in OpenRazer: some devices answer "busy" with the reading in place
            if (st != Razer.Ok) return st < 0 ? NoReply : st;
            raw = Razer.Arg(rep, 1);
            byte[] c = exchange(path, Razer.Request(t, Razer.ClassPower, Razer.CmdCharging, 2));
            int cs = Razer.Status(c, t, Razer.ClassPower, Razer.CmdCharging);
            charging = (cs == Razer.Ok || cs == Razer.Busy) && Razer.Arg(c, 1) == 1;
            return Razer.Ok;
        }

        void SetState(Device d, DevState s)
        {
            d.State = s;
            if (changed != null) changed(d);
        }
    }

    // Windows side: lists the Razer collections and sends one feature report at a time.
    static class RazerHidIo
    {
        [DllImport("hid.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int len);
        [DllImport("hid.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder buf, int bytes);

        public static List<RazerHid> Find()
        {
            var list = new List<RazerHid>();
            string match = string.Format("vid_{0:x4}&pid_", Razer.Vid);
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == new IntPtr(-1)) return list;
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new Native.SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    int req; Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req < 8 || req > 4096) continue;
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                        if (path == null || path.ToLowerInvariant().IndexOf(match) < 0) continue;
                        using (var h = Native.CreateFile(path, 0, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid) continue;
                            IntPtr pp; if (!Native.HidD_GetPreparsedData(h, out pp)) continue;
                            Native.HIDP_CAPS caps; Native.HidP_GetCaps(pp, out caps); Native.HidD_FreePreparsedData(pp);
                            if (caps.FeatureReportByteLength != Razer.ReportLen) continue;
                            var name = new StringBuilder(128);
                            HidD_GetProductString(h, name, 256);
                            list.Add(new RazerHid { Path = path, Product = name.ToString() });
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        // sends the request and reads the reply; the dongle needs a moment to ask the mouse.
        // Opened with no read/write access: Windows keeps mouse and keyboard collections for itself,
        // and feature reports do not need those rights (read/write access would be refused).
        public static byte[] Exchange(string path, byte[] req)
        {
            try
            {
                using (var h = Native.CreateFile(path, 0, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid || !HidD_SetFeature(h, req, req.Length)) return null;
                    byte[] rep = null;
                    for (int i = 0; i < 4; i++)
                    {
                        Thread.Sleep(60);
                        rep = new byte[Razer.ReportLen];
                        if (!HidD_GetFeature(h, rep, rep.Length)) return null;
                        if (rep[1] != Razer.Busy) return rep;
                    }
                    return rep;   // still "busy": the reader decides (it may already hold the reading)
                }
            }
            catch { }
            return null;
        }
    }
}
