// Windows side of "any device": lists every USB HID device with its collections and declared battery values,
// reads one battery value, and reads the battery Windows keeps for Bluetooth devices.
// Every handle is opened with no read/write access (enough for descriptors, strings and reports) and closed at once.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GearBattery
{
    static class HidScan
    {
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder buf, int bytes);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetInputReport(SafeFileHandle h, byte[] buf, int len);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort len, IntPtr pp);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pp, byte[] report, int len);

        const int HIDP_STATUS_SUCCESS = 0x00110000, ValueCapsSize = 72;

        // "\\?\hid#vid_1038&pid_12ad&mi_03&col02#..." -> 0x1038, 0x12AD, 3
        public static bool ParsePath(string path, out ushort vid, out ushort pid, out int mi)
        {
            vid = 0; pid = 0; mi = -1;
            if (path == null) return false;
            string p = path.ToLowerInvariant();
            int v = p.IndexOf("vid_", StringComparison.Ordinal), d = p.IndexOf("pid_", StringComparison.Ordinal);
            if (v < 0 || d < 0 || v + 8 > p.Length || d + 8 > p.Length) return false;
            if (!ushort.TryParse(p.Substring(v + 4, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out vid)) return false;
            if (!ushort.TryParse(p.Substring(d + 4, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out pid)) return false;
            int m = p.IndexOf("mi_", StringComparison.Ordinal);
            int n;
            if (m >= 0 && m + 5 <= p.Length && int.TryParse(p.Substring(m + 3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n)) mi = n;
            return true;
        }

        // one scan shared by every reader, redone after a device change
        static readonly object cacheLock = new object();
        static int cacheVersion, version;
        static List<HidDev> cache;
        public static void Invalidate() { Interlocked.Increment(ref version); }
        public static List<HidDev> Current()
        {
            lock (cacheLock)
            {
                int v = Thread.VolatileRead(ref version);
                if (cache == null || cacheVersion != v) { cache = All(); cacheVersion = v; }
                return cache;
            }
        }

        public static List<HidDev> All()
        {
            var byId = new Dictionary<uint, HidDev>();
            var list = new List<HidDev>();
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == new IntPtr(-1)) return list;
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new Native.SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    string path = PathOf(set, ref d);
                    ushort vid, pid; int mi;
                    if (!ParsePath(path, out vid, out pid, out mi)) continue;
                    var col = Describe(path, mi);
                    if (col == null) continue;
                    uint id = ((uint)vid << 16) | pid;
                    HidDev dev;
                    if (!byId.TryGetValue(id, out dev)) { dev = new HidDev { Vid = vid, Pid = pid }; byId[id] = dev; list.Add(dev); }
                    if (string.IsNullOrEmpty(dev.Product)) dev.Product = ProductOf(path);
                    dev.Cols.Add(col);
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        static string PathOf(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA d)
        {
            int req; Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
            if (req < 8 || req > 4096) return null;
            IntPtr buf = Marshal.AllocHGlobal(req);
            try
            {
                Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                if (!Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, req, out req, IntPtr.Zero)) return null;
                return Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static SafeFileHandle Open(string path)
        {
            return Native.CreateFile(path, 0, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        }

        static string ProductOf(string path)
        {
            try
            {
                using (var h = Open(path))
                {
                    if (h.IsInvalid) return null;
                    var sb = new StringBuilder(128);
                    return HidD_GetProductString(h, sb, 256) ? sb.ToString().Trim() : null;
                }
            }
            catch { return null; }
        }

        static HidCol Describe(string path, int mi)
        {
            try
            {
                using (var h = Open(path))
                {
                    if (h.IsInvalid) return null;
                    IntPtr pp; if (!Native.HidD_GetPreparsedData(h, out pp)) return null;
                    try
                    {
                        Native.HIDP_CAPS caps; Native.HidP_GetCaps(pp, out caps);
                        var col = new HidCol { Path = path, Mi = mi, Page = caps.UsagePage, Usage = caps.Usage,
                                               InLen = caps.InputReportByteLength, OutLen = caps.OutputReportByteLength, FeatLen = caps.FeatureReportByteLength };
                        AddBattery(col, 0, caps.c, pp);   // input value caps
                        AddBattery(col, 2, caps.i, pp);   // feature value caps
                        return col;
                    }
                    finally { Native.HidD_FreePreparsedData(pp); }
                }
            }
            catch { return null; }
        }

        static void AddBattery(HidCol col, int type, ushort count, IntPtr pp)
        {
            if (count == 0 || count > 512) return;
            var buf = new byte[count * ValueCapsSize];
            ushort n = count;
            if (HidP_GetValueCaps(type, buf, ref n, pp) != HIDP_STATUS_SUCCESS) return;
            for (int i = 0; i < n; i++)
            {
                int o = i * ValueCapsSize;
                ushort page = BitConverter.ToUInt16(buf, o);
                bool range = buf[o + 12] != 0;
                ushort u0 = BitConverter.ToUInt16(buf, o + 56), u1 = range ? BitConverter.ToUInt16(buf, o + 58) : u0;
                foreach (ushort usage in new ushort[] { 0x20, 0x64, 0x66 })
                    if (usage >= u0 && usage <= u1 && Generic.IsBatteryUsage(page, usage))
                        col.Battery.Add(new BatCap { Type = type, Report = buf[o + 2], Page = page, Usage = usage,
                                                     Min = BitConverter.ToInt32(buf, o + 40), Max = BitConverter.ToInt32(buf, o + 44) });
            }
        }

        // asks the device for the report that carries the value; -1 when it does not answer
        public static int ReadValue(HidCol c, BatCap b)
        {
            int len = b.Type == 0 ? c.InLen : c.FeatLen;
            if (len <= 0 || len > 4096) return -1;
            try
            {
                using (var h = Open(c.Path))
                {
                    if (h.IsInvalid) return -1;
                    var rep = new byte[len]; rep[0] = b.Report;
                    if (!HidIo.GetReport(c.Path, rep, b.Type == 2, 500)) return -1;
                    IntPtr pp; if (!Native.HidD_GetPreparsedData(h, out pp)) return -1;
                    try
                    {
                        uint v;
                        return HidP_GetUsageValue(b.Type, b.Page, 0, b.Usage, out v, pp, rep, len) == HIDP_STATUS_SUCCESS ? (int)Math.Min(v, int.MaxValue) : -1;
                    }
                    finally { Native.HidD_FreePreparsedData(pp); }
                }
            }
            catch { return -1; }
        }

        // ---------------------------------------------------------------- Bluetooth
        [StructLayout(LayoutKind.Sequential)] struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct DEVPROPKEY { public Guid fmtid; public uint pid; public DEVPROPKEY(string g, uint p) { fmtid = new Guid(g); pid = p; } }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevsW(IntPtr guid, string enumerator, IntPtr parent, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref SP_DEVINFO_DATA data);
        [DllImport("setupapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA data, ref DEVPROPKEY key, out uint type, byte[] buf, int size, out int req, int flags);

        const int DIGCF_ALLCLASSES = 0x4;
        static DEVPROPKEY BatteryKey = new DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);    // battery % Windows shows in Settings
        static DEVPROPKEY ConnectedKey = new DEVPROPKEY("83DA6326-97A6-4088-9453-A1923F573B29", 15); // connected now (when Windows sets it)
        static DEVPROPKEY FriendlyKey = new DEVPROPKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        static DEVPROPKEY DescKey = new DEVPROPKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 2);

        public static List<BtInfo> Bluetooth()
        {
            var list = new List<BtInfo>();
            foreach (var en in new[] { "BTHENUM", "BTHLE" }) ReadEnumerator(en, list);
            return list;
        }

        static void ReadEnumerator(string enumerator, List<BtInfo> list)
        {
            IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, enumerator, IntPtr.Zero, DIGCF_ALLCLASSES | Native.DIGCF_PRESENT);
            if (set == new IntPtr(-1)) return;
            try
            {
                var buf = new byte[512];
                for (int i = 0; i < 2048; i++)
                {
                    var d = new SP_DEVINFO_DATA(); d.cbSize = Marshal.SizeOf(d);
                    if (!SetupDiEnumDeviceInfo(set, i, ref d)) break;
                    uint type; int req;
                    if (!SetupDiGetDevicePropertyW(set, ref d, ref BatteryKey, out type, buf, buf.Length, out req, 0) || req < 1) continue;
                    int level = buf[0];
                    bool connected = true;
                    if (SetupDiGetDevicePropertyW(set, ref d, ref ConnectedKey, out type, buf, buf.Length, out req, 0) && type == 0x11 && req >= 1)
                        connected = buf[0] != 0;
                    string name = Text(set, ref d, ref FriendlyKey, buf) ?? Text(set, ref d, ref DescKey, buf);
                    if (!string.IsNullOrEmpty(name)) list.Add(new BtInfo { Name = name, Level = level, Connected = connected });
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref SP_DEVINFO_DATA data, StringBuilder id, int size, out int req);

        // paired AirPods and Beats: one "DEV_<address>" node (name, connected) and service nodes with the model in their ID.
        // The address only joins the nodes of one device here; it is not kept
        public static List<AppleNode> Apple()
        {
            var by = new Dictionary<string, AppleNode>();
            IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, "BTHENUM", IntPtr.Zero, DIGCF_ALLCLASSES | Native.DIGCF_PRESENT);
            if (set == new IntPtr(-1)) return new List<AppleNode>();
            try
            {
                var buf = new byte[512];
                for (int i = 0; i < 2048; i++)
                {
                    var d = new SP_DEVINFO_DATA(); d.cbSize = Marshal.SizeOf(d);
                    if (!SetupDiEnumDeviceInfo(set, i, ref d)) break;
                    var id = new StringBuilder(400); int req; uint type;
                    if (!SetupDiGetDeviceInstanceIdW(set, ref d, id, id.Capacity, out req)) continue;
                    string address; ushort model;
                    if (!AppleId(id.ToString(), out address, out model)) continue;
                    AppleNode n; if (!by.TryGetValue(address, out n)) by[address] = n = new AppleNode();
                    if (model != 0) n.Model = model;
                    else
                    {
                        n.Name = Text(set, ref d, ref FriendlyKey, buf) ?? Text(set, ref d, ref DescKey, buf);
                        n.Connected = SetupDiGetDevicePropertyW(set, ref d, ref ConnectedKey, out type, buf, buf.Length, out req, 0) && type == 0x11 && req >= 1 && buf[0] != 0;
                    }
                    if (SetupDiGetDevicePropertyW(set, ref d, ref BatteryKey, out type, buf, buf.Length, out req, 0) && req >= 1) n.WindowsKnows = true;
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            var list = new List<AppleNode>();
            foreach (var n in by.Values) if (n.Model != 0 && !string.IsNullOrEmpty(n.Name)) list.Add(n);
            return list;
        }

        // model 0: the node of the device itself (any brand)
        internal static bool AppleId(string id, out string address, out ushort model)
        {
            address = null; model = 0;
            string u = id.ToUpperInvariant(); const string dev = "BTHENUM\\DEV_";
            if (u.StartsWith(dev, StringComparison.Ordinal) && u.Length >= dev.Length + 12) { address = u.Substring(dev.Length, 12); return true; }
            int v = u.IndexOf("_VID&0001004C_PID&", StringComparison.Ordinal), e = u.LastIndexOf('_');
            if (v < 0 || v + 22 > u.Length || e < v + 22 + 12) return false;
            address = u.Substring(e - 12, 12);
            return ushort.TryParse(u.Substring(v + 18, 4), System.Globalization.NumberStyles.HexNumber, null, out model) && model != 0;
        }

        static string Text(IntPtr set, ref SP_DEVINFO_DATA d, ref DEVPROPKEY key, byte[] buf)
        {
            uint type; int req;
            if (!SetupDiGetDevicePropertyW(set, ref d, ref key, out type, buf, buf.Length, out req, 0) || type != 0x12 || req < 2) return null;
            return Encoding.Unicode.GetString(buf, 0, Math.Min(req, buf.Length)).TrimEnd('\0').Trim();
        }
    }
}
