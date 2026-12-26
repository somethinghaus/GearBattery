// Any device: what no brand reader handles.
// - Bluetooth: Windows keeps the battery of every paired device; we only read it.
// - HID standard: a device whose descriptor declares a battery value (Battery Strength 0x06/0x20,
//   Relative State of Charge 0x85/0x64, Remaining Capacity 0x85/0x66) is read the same way for every brand.
// - Anything else that says it is wireless is shown as "not supported yet", so the user can report it.
// Reads only; nothing here changes a device setting.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace GearBattery
{
    // one USB device as Windows lists it: its HID collections grouped by vendor and product ID
    class HidDev
    {
        public ushort Vid, Pid;
        public string Product;
        public readonly List<HidCol> Cols = new List<HidCol>();
    }

    class HidCol
    {
        public string Path;
        public int Mi = -1;   // USB interface number, -1 when the device has only one
        public ushort Page, Usage, InLen, OutLen, FeatLen;
        public readonly List<BatCap> Battery = new List<BatCap>();
    }

    // a battery value the descriptor declares
    class BatCap
    {
        public int Type;   // 0 input report, 2 feature report
        public byte Report;
        public ushort Page, Usage;
        public int Min, Max;
    }

    class BtInfo { public string Name; public int Level; public bool Connected; }

    static class Generic
    {
        static readonly string[] WirelessWords = { "wireless", "receiver", "dongle", "lightspeed", "hyperspeed", "slipstream", "unifying", "2.4g", "2.4 g", "2.4ghz" };
        static readonly string[] HeadsetWords = { "headset", "headphone", "earbud", "buds", "airpods", "arctis", "cloud", "void", "virtuoso", "barracuda", "kraken", "blackshark", "wh-", "wf-", "jabra", "bose", "beats", "astro", "a50", "nova pro", "hs80", "hs70", "g733", "g535", "pro x 2" };
        static readonly string[] ControllerWords = { "controller", "gamepad", "8bitdo", "gamesir", "dualsense", "dualshock" };
        static readonly string[] KeyboardWords = { "keyboard", "keys", "k380", "k70", "k100", "apex", "alloy", "huntsman", "blackwidow" };
        static readonly string[] MouseWords = { "mouse", "mx master", "mx anywhere", "mx ergo", "trackball", "aerox", "rival", "prime", "pulsefire", "viper", "deathadder", "basilisk", "superlight", "kone", "sabre", "dark core", "harpoon" };

        static bool Has(string s, string[] words)
        {
            if (string.IsNullOrEmpty(s)) return false;
            string l = s.ToLowerInvariant();
            foreach (var w in words) if (l.IndexOf(w, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // whole words only ("wireless", not a word that merely contains it)
        public static bool LooksWireless(string product)
        {
            if (string.IsNullOrEmpty(product)) return false;
            string l = product.ToLowerInvariant();
            foreach (var w in WirelessWords)
                for (int i = l.IndexOf(w, StringComparison.Ordinal); i >= 0; i = l.IndexOf(w, i + 1, StringComparison.Ordinal))
                {
                    int e = i + w.Length;
                    if ((i == 0 || !char.IsLetterOrDigit(l[i - 1])) && (e >= l.Length || !char.IsLetterOrDigit(l[e]))) return true;
                }
            return false;
        }

        static DeviceKind? KindOfName(string name)
        {
            if (Has(name, HeadsetWords)) return DeviceKind.Headset;
            if (Has(name, KeyboardWords)) return DeviceKind.Keyboard;
            if (Has(name, MouseWords)) return DeviceKind.Mouse;
            return null;
        }

        public static DeviceKind KindOf(HidDev d)
        {
            var byName = KindOfName(d.Product);
            if (byName != null) return byName.Value;
            if (Has(d.Product, ControllerWords)) return DeviceKind.Controller;
            bool mouse = false, keyboard = false, pad = false;
            foreach (var c in d.Cols)
            {
                if (c.Page == 0x0B) return DeviceKind.Headset;   // telephony: headset buttons
                if (c.Page == 1 && c.Usage == 2) mouse = true;
                if (c.Page == 1 && c.Usage == 6) keyboard = true;
                if (c.Page == 1 && (c.Usage == 4 || c.Usage == 5)) pad = true;   // some mice and keyboards have one too
            }
            if (pad && !mouse && !keyboard) return DeviceKind.Controller;
            return mouse || !keyboard ? DeviceKind.Mouse : DeviceKind.Keyboard;
        }

        // Bluetooth: only gear; phones, pens, controllers and speakers are left out
        public static DeviceKind? KindOfBluetooth(string name) { return KindOfName(name); }

        public static int Scale(long v, int min, int max)
        {
            if (max <= min) return -1;
            long p = ((v - min) * 100 + (max - min) / 2) / (max - min);
            return (int)Math.Max(0, Math.Min(100, p));
        }

        public static bool IsBatteryUsage(ushort page, ushort usage)
        {
            return (page == 0x06 && usage == 0x20) || (page == 0x85 && (usage == 0x64 || usage == 0x66));
        }

        // a UPS or other power device: has a battery but is not gear
        public static bool IsPowerDevice(HidDev d)
        {
            foreach (var c in d.Cols) if (c.Page == 0x84 || c.Page == 0x85) return true;
            return false;
        }

        // not mice, keyboards or headsets: pen tablets and touch screens (pen battery), gamepads and joysticks
        public static bool IsOtherGear(HidDev d)
        {
            foreach (var c in d.Cols) if (c.Page == 0x0D || (c.Page == 1 && (c.Usage == 4 || c.Usage == 5))) return true;
            return false;
        }

        // Remaining Capacity is a percentage only when its range says so
        public static bool Usable(BatCap b) { return b.Max > b.Min && !(b.Page == 0x85 && b.Usage == 0x66 && b.Max > 100); }

        public static string Slug(string prefix, string name)
        {
            var sb = new StringBuilder(prefix);
            bool dash = false;
            foreach (char ch in (name ?? "").ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) { sb.Append(ch); dash = false; }
                else if (!dash && sb.Length > prefix.Length) { sb.Append('-'); dash = true; }
            }
            return sb.ToString().TrimEnd('-');
        }

        public static string KeyOf(HidDev d) { return string.Format("gen-{0:x4}{1:x4}", d.Vid, d.Pid); }

        // what a support request needs: names and USB IDs only (device paths carry serial numbers)
        public static string ReportText(HidDev d)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Device: " + (d.Product ?? "(no name)"));
            sb.AppendLine(string.Format("USB ID: VID {0:X4} PID {1:X4}", d.Vid, d.Pid));
            sb.AppendLine("HID collections:");
            foreach (var c in d.Cols)
                sb.AppendLine(string.Format("- interface {0}, usage page {1:X4}, usage {2:X4}, input {3}, output {4}, feature {5}",
                    c.Mi < 0 ? "-" : c.Mi.ToString(), c.Page, c.Usage, c.InLen, c.OutLen, c.FeatLen));
            sb.AppendLine("GearBattery " + App.Version);
            return sb.ToString();
        }

        public const string Repo = "https://github.com/REPLACE-OWNER/GearBattery";   // set before the first release

        public static string ReportUrl(HidDev d)
        {
            return Repo + "/issues/new?labels=device-request&title=" + Uri.EscapeDataString("Support " + (d.Product ?? "a device"))
                 + "&body=" + Uri.EscapeDataString("Please add support for this device.\n\n" + ReportText(d));
        }
    }

    class GenericReader
    {
        readonly Func<HidCol, BatCap, int> read;   // the raw value, or -1 when the device does not answer
        readonly Func<HidDev, bool> claimed;         // a brand reader already shows it
        readonly Action<Device> added;
        readonly Action<Device> changed;
        readonly Dictionary<string, Device> devices = new Dictionary<string, Device>();
        readonly Dictionary<string, HidDev> unsupported = new Dictionary<string, HidDev>();
        public Action<Device, Action> Log;
        int busy;

        public GenericReader(Func<HidCol, BatCap, int> read, Func<HidDev, bool> claimed, Action<Device> added, Action<Device> changed)
        {
            this.read = read; this.claimed = claimed; this.added = added; this.changed = changed;
        }

        // the device behind a "not supported yet" row, for the report
        public HidDev UnsupportedDevice(string key)
        {
            lock (unsupported) { HidDev d; return unsupported.TryGetValue(key, out d) ? d : null; }
        }

        public void Query()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            try
            {
                Poll(HidScan.Current(), HidScan.Bluetooth());
            }
            catch { }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        // hid or bt null: leave those devices as they are
        internal void Poll(List<HidDev> hid, List<BtInfo> bt)
        {
            if (hid != null) PollHid(hid);
            if (bt != null) PollBluetooth(bt);
        }

        void PollHid(List<HidDev> hid)
        {
            var present = new HashSet<string>();
            foreach (var d in hid)
            {
                if (IsSkipped(d)) continue;
                string key = Generic.KeyOf(d);
                int level = -1;
                foreach (var c in d.Cols)
                {
                    foreach (var b in c.Battery)
                    {
                        if (!Generic.Usable(b)) continue;
                        int raw = read(c, b);
                        if (raw >= 0) { level = Generic.Scale(raw, b.Min, b.Max); if (level > 0) break; }
                    }
                    if (level > 0) break;
                }
                Device dev;
                devices.TryGetValue(key, out dev);
                if (level > 0)   // 0 is what a device that is off or waking up reports: never shown as an empty battery
                {
                    present.Add(key);
                    dev = Ensure(dev, key, d.Product, Generic.KindOf(d), false);
                    dev.Unsupported = false;
                    lock (unsupported) unsupported.Remove(key);
                    Accept(dev, level);
                }
                else if (dev != null && !dev.Unsupported)
                {
                    present.Add(key); Set(dev, DevState.Off);   // the dongle is there, the device did not answer
                }
                else if (Generic.LooksWireless(d.Product))
                {
                    present.Add(key);
                    dev = Ensure(dev, key, d.Product, Generic.KindOf(d), true);
                    dev.Unsupported = true; dev.Level = 0; dev.Charging = dev.Full = false;
                    lock (unsupported) unsupported[key] = d;
                    Set(dev, DevState.Ok);
                }
            }
            foreach (var dev in devices.Values)
                if (!dev.Key.StartsWith("bt-", StringComparison.Ordinal) && !present.Contains(dev.Key)) Set(dev, DevState.NoReceiver);
        }

        bool IsSkipped(HidDev d) { return d.Vid == 0 || Generic.IsPowerDevice(d) || Generic.IsOtherGear(d) || claimed(d); }

        void PollBluetooth(List<BtInfo> bt)
        {
            // one device can have several Bluetooth nodes: the connected one wins
            var best = new Dictionary<string, BtInfo>();
            var order = new List<string>();
            foreach (var b in bt)
            {
                if (Generic.KindOfBluetooth(b.Name) == null || b.Level < 0 || b.Level > 100) continue;
                string k = Generic.Slug("bt-", b.Name);
                BtInfo had;
                if (!best.TryGetValue(k, out had)) { best[k] = b; order.Add(k); }
                else if (b.Connected && !had.Connected) best[k] = b;
            }
            var seen = new HashSet<string>();
            foreach (var key in order)
            {
                var b = best[key];
                var kind = Generic.KindOfBluetooth(b.Name);
                seen.Add(key);
                Device dev;
                devices.TryGetValue(key, out dev);
                if (!b.Connected) { if (dev != null) Set(dev, DevState.Off); continue; }
                dev = Ensure(dev, key, b.Name, kind.Value, false);
                Accept(dev, b.Level);
            }
            foreach (var dev in devices.Values)
                if (dev.Key.StartsWith("bt-", StringComparison.Ordinal) && !seen.Contains(dev.Key)) Set(dev, DevState.NoReceiver);
        }

        Device Ensure(Device dev, string key, string name, DeviceKind kind, bool unsupported)
        {
            if (dev != null) return dev;
            string n = string.IsNullOrEmpty(name) ? "Wireless device" : name.Trim();
            dev = new Device { Key = key, Name = n, Model = n, Kind = kind, Unsupported = unsupported };
            devices[key] = dev;
            if (added != null) added(dev);
            return dev;
        }

        void Accept(Device dev, int level)
        {
            Device d = dev;
            Action a = delegate { d.Accept(level, false, false); };
            if (Log != null) Log(d, a); else a();
            Set(d, DevState.Ok);
        }

        void Set(Device d, DevState s)
        {
            d.State = s;
            if (changed != null) changed(d);
        }
    }
}
