// AirPods and Beats (off by default). They broadcast their battery over Bluetooth in steps of 10%; we only listen, and only
// - while a pair that Windows knows is connected, and Windows itself does not know its battery;
// - for about 3 s at a time: scanning without pause could disturb the sound.
// The broadcast does not say whose it is: the strongest signal of the same model is taken.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace GearBattery
{
    // a paired Apple headset as Windows lists it
    class AppleNode { public string Name; public ushort Model; public bool Connected, WindowsKnows; }

    // one broadcast. Levels 0-100, -1 = not known
    class AppleAdvert
    {
        public ushort Model;
        public int Left = -1, Right = -1, Case = -1, Rssi;
        public bool LeftCharging, RightCharging, CaseCharging;

        static readonly ushort[] Single = { 0x200A, 0x201F, 0x202D, 0x2003, 0x2005, 0x2006, 0x2009, 0x200C, 0x200D, 0x2010, 0x2017, 0x2025, 0x201A };
        static int Level(int nibble) { return nibble <= 10 ? nibble * 10 : -1; }

        // data: what follows Apple's company ID, a list of type, length, value
        public static AppleAdvert Parse(byte[] data, int rssi)
        {
            if (data == null) return null;
            for (int i = 0; i + 1 < data.Length; i += 2 + data[i + 1])
            {
                if (data[i] != 0x07) continue;
                if (data[i + 1] != 0x19 || i + 27 > data.Length || data[i + 2] != 0x01 || data[i + 4] != 0x20) return null;   // [2] 0 = pairing mode
                var a = new AppleAdvert { Model = (ushort)(data[i + 3] | data[i + 4] << 8), Rssi = rssi };
                int own = data[i + 6] & 15, other = data[i + 6] >> 4, bits = data[i + 7] >> 4;
                bool ownC = (bits & 1) != 0, otherC = (bits & 2) != 0;
                if (Array.IndexOf(Single, a.Model) >= 0)
                {
                    bool swap = own == 0 && other >= 1 && other <= 10;
                    a.Left = Level(swap ? other : own); a.LeftCharging = swap ? otherC : ownC;
                    return a;
                }
                bool left = (data[i + 5] & 0x20) != 0;   // which bud is talking
                a.Left = Level(left ? own : other); a.LeftCharging = left ? ownC : otherC;
                a.Right = Level(left ? other : own); a.RightCharging = left ? otherC : ownC;
                a.Case = Level(data[i + 7] & 15); a.CaseCharging = (bits & 4) != 0;
                return a;
            }
            return null;
        }

        // one number for the row: the lowest bud in use; if both charge, the lowest of them. false: no bud known
        public bool Shown(out int level, out bool charging)
        {
            level = -1; charging = false;
            foreach (bool c in new[] { false, true })
            {
                if (Left >= 0 && LeftCharging == c) level = Left;
                if (Right >= 0 && RightCharging == c && (level < 0 || Right < level)) level = Right;
                if (level >= 0) { charging = c; return true; }
            }
            return false;
        }

        public static AppleAdvert Pick(IEnumerable<AppleAdvert> heard, ushort model)
        {
            AppleAdvert best = null; int l; bool c;
            foreach (var a in heard) if (a.Model == model && a.Rssi >= -90 && a.Shown(out l, out c) && (best == null || a.Rssi >= best.Rssi)) best = a;
            return best;
        }
    }

    interface IAppleListener { bool Start(Action<AppleAdvert> heard); void Stop(); }

    // Runs on the poller thread: Poll starts listening, Finish (about 3 s later) reads what was heard and stops
    class AppleReader
    {
        const int EverySeconds = 60, ForgetSeconds = 300;
        readonly Func<List<AppleNode>> nodes; readonly IAppleListener listener; readonly Action<Device> added, changed;
        readonly Dictionary<string, Device> devices = new Dictionary<string, Device>();
        readonly List<AppleAdvert> heard = new List<AppleAdvert>();
        List<AppleNode> wanted = new List<AppleNode>();
        DateTime last = DateTime.MinValue; bool listening;
        public Action<Device, Action> Log;
        internal Func<DateTime> Now = () => DateTime.UtcNow;

        public AppleReader(Func<List<AppleNode>> nodes, IAppleListener listener, Action<Device> added, Action<Device> changed)
        {
            this.nodes = nodes; this.listener = listener; this.added = added; this.changed = changed;
        }

        static string KeyOf(AppleNode n) { return Generic.Slug("ap-", n.Name); }

        // true: listening now, call Finish later
        public bool Poll(bool now)
        {
            wanted = new List<AppleNode>();
            if (Prefs.AirPods) foreach (var n in nodes()) if (n.Connected && !n.WindowsKnows && n.Model >> 8 == 0x20) wanted.Add(n);
            foreach (var d in devices.Values)
                if (!wanted.Exists(n => KeyOf(n) == d.Key)) Set(d, DevState.NoReceiver);
                else if (d.Connected && (Now() - d.LastReply).TotalSeconds > ForgetSeconds) Set(d, DevState.Off);
            if (wanted.Count == 0) { Stop(); last = DateTime.MinValue; return false; }
            bool missing = wanted.Exists(n => !devices.ContainsKey(KeyOf(n)) || !devices[KeyOf(n)].Connected);
            if (listening) return true;
            if (!missing && (Now() - last).TotalSeconds < (now ? 10 : EverySeconds - 5)) return false;
            lock (heard) heard.Clear();
            last = Now();
            return listening = listener.Start(a => { lock (heard) if (heard.Count < 500) heard.Add(a); });
        }

        public void Finish()
        {
            if (!listening) return;
            Stop();
            AppleAdvert[] all; lock (heard) { all = heard.ToArray(); heard.Clear(); }
            foreach (var n in wanted)
            {
                var a = AppleAdvert.Pick(all, n.Model);
                if (a == null) continue;   // silent this time: keep what we had, Poll forgets it after 5 min
                int level; bool charging; a.Shown(out level, out charging);
                Device d; string key = KeyOf(n);
                if (!devices.TryGetValue(key, out d))
                {
                    devices[key] = d = new Device { Key = key, Name = n.Name, Model = n.Name, Kind = DeviceKind.Headset };
                    if (added != null) added(d);
                }
                d.LastReply = Now();
                Action accept = delegate { d.Accept(level, charging && level < 100, charging && level >= 100); };
                if (Log != null) Log(d, accept); else accept();
                Set(d, DevState.Ok);
            }
        }

        void Stop() { if (listening) { listening = false; listener.Stop(); } }
        void Set(Device d, DevState s) { d.State = s; if (changed != null) changed(d); }
    }

    // Windows' Bluetooth LE listener (Windows 10 and later), reached by name: the build needs no Windows SDK
    // and nothing of it is loaded while the option is off
    class AppleListener : IAppleListener
    {
        const string Ns = "Windows.Devices.Bluetooth.Advertisement.", Win = ", Windows, ContentType=WindowsRuntime";
        object watcher; Action<AppleAdvert> heard;
        static MethodInfo fromBuffer, readBytes;
        internal string Error;   // for the diagnostics

        public bool Start(Action<AppleAdvert> heard)
        {
            this.heard = heard; Error = null;
            try
            {
                if (watcher == null)
                {
                    var t = Type.GetType(Ns + "BluetoothLEAdvertisementWatcher" + Win, true);
                    var reader = Type.GetType("Windows.Storage.Streams.DataReader" + Win, true);
                    fromBuffer = reader.GetMethod("FromBuffer"); readBytes = reader.GetMethod("ReadBytes");
                    object w = Activator.CreateInstance(t);
                    // only Apple's broadcasts wake us
                    object maker = Activator.CreateInstance(Type.GetType(Ns + "BluetoothLEManufacturerData" + Win, true));
                    maker.GetType().GetProperty("CompanyId").SetValue(maker, (ushort)0x004C, null);
                    object list = Get(Get(Get(w, "AdvertisementFilter"), "Advertisement"), "ManufacturerData");
                    typeof(ICollection<>).MakeGenericType(maker.GetType()).GetMethod("Add").Invoke(list, new[] { maker });
                    var ev = t.GetEvent("Received");
                    ev.GetAddMethod().Invoke(w, new object[] { Delegate.CreateDelegate(ev.EventHandlerType, this, typeof(AppleListener).GetMethod("Received", BindingFlags.NonPublic | BindingFlags.Instance)) });
                    watcher = w;
                }
                watcher.GetType().GetMethod("Start").Invoke(watcher, null);
                return true;
            }
            catch (Exception e) { Error = (e.InnerException ?? e).Message; watcher = null; return false; }   // no Bluetooth, or an older Windows
        }

        public void Stop()
        {
            heard = null;
            try { if (watcher != null) watcher.GetType().GetMethod("Stop").Invoke(watcher, null); } catch { watcher = null; }
        }

        internal string Status { get { try { return watcher == null ? "none" : Get(watcher, "Status").ToString(); } catch { return "?"; } } }
        static object Get(object o, string name) { return o.GetType().GetProperty(name).GetValue(o, null); }

        void Received(object sender, object args)   // on a thread of Windows
        {
            var to = heard; if (to == null) return;
            try
            {
                int rssi = Convert.ToInt32(Get(args, "RawSignalStrengthInDBm"));
                foreach (object m in (IEnumerable)Get(Get(args, "Advertisement"), "ManufacturerData"))
                {
                    if ((ushort)Get(m, "CompanyId") != 0x004C) continue;
                    object buffer = Get(m, "Data"); var b = new byte[(uint)Get(buffer, "Length")];
                    object r = fromBuffer.Invoke(null, new[] { buffer });
                    readBytes.Invoke(r, new object[] { b });
                    var a = AppleAdvert.Parse(b, rssi);
                    if (a != null) to(a);
                }
            }
            catch { }
        }
    }
}
