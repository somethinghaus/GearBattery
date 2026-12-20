// Logitech (HID++ 2.0): mouse battery via the LIGHTSPEED receiver or the cable.
// Only asks for the battery; changes no mouse setting. Coexists with LG HUB (own software ID).
using System;
using System.Threading;

namespace GearBattery
{
    class LogitechReader
    {
        const ushort Vid = 0x046D, Receiver = 0xC54D, Page = 0xFF00, LongUsage = 0x0002;
        // known receivers: the cable is any other Logitech device with the long HID++ collection
        internal static readonly ushort[] Receivers = { 0xC52B, 0xC52F, 0xC532, 0xC534, 0xC539, 0xC53A, 0xC53F, 0xC541, 0xC545, 0xC547, 0xC548, 0xC54D };
        static readonly ushort[] Features = { 0x1004, 0x1000, 0x1001 };

        readonly Device dev;
        readonly Action changed;
        readonly Action<Device, Action> log;
        readonly object gate = new object();
        HidLink rx, wired;
        bool wiredNoBattery;           // the cable device has no battery (it is not the mouse): carry on via the receiver

        byte devIndex = 0x01;          // 0x01 via the receiver, 0xFF via the cable
        byte battIndex; ushort battFeature;
        int probe = -1;                // index into Features during discovery; -1 = stopped
        readonly byte[] found = new byte[3];
        DateTime asked = DateTime.MinValue, answered = DateTime.MinValue;

        public LogitechReader(Device d, Action changed, Action<Device, Action> log)
        {
            dev = d; this.changed = changed; this.log = log;
        }

        public static byte PickBatteryFeature(byte idx1004, byte idx1000, byte idx1001)
        {
            return idx1004 != 0 ? idx1004 : idx1000 != 0 ? idx1000 : idx1001;
        }

        public void Start()
        {
            rx = new HidLink(Vid, Receiver, Page, LongUsage);
            wired = new HidLink(Vid, 0, Page, LongUsage) { ExcludePids = Receivers };
            rx.OnReport = delegate (byte[] r) { if (!UsingWired) OnReport(r); };
            wired.OnReport = delegate (byte[] r) { if (UsingWired) OnReport(r); };
            rx.OnConnection = delegate (bool on) { if (!UsingWired) Reset(on, 0x01); };
            wired.OnConnection = delegate (bool on)
            {
                lock (gate) wiredNoBattery = false;
                if (on) Reset(true, 0xFF);
                else Reset(rx.Connected, 0x01);
            };
            rx.Start(); wired.Start();
        }

        public void Retry() { if (rx != null) { rx.Retry(); wired.Retry(); } }

        bool UsingWired { get { lock (gate) return wired != null && wired.Connected && !wiredNoBattery; } }
        HidLink Link { get { return UsingWired ? wired : rx; } }
        internal byte DevIndex { get { lock (gate) return devIndex; } }

        void Reset(bool on, byte index)
        {
            lock (gate) { devIndex = index; battIndex = 0; battFeature = 0; probe = -1; }
            if (!on) { SetState(DevState.NoReceiver); return; }
            Query();
        }

        // requests the battery; if it does not yet know where the feature is, starts with discovery
        public void Query()
        {
            HidLink l = Link;
            if (l == null || !l.Connected) return;
            byte[] req = NextQuery();
            if (req != null) l.Send(req);
        }

        // the next request; null while a discovery is still waiting for a response (restarting it would mix up the responses)
        internal byte[] NextQuery()
        {
            lock (gate)
            {
                byte[] req;
                if (battIndex == 0)
                {
                    if (probe >= 0 && (DateTime.Now - asked).TotalSeconds < 2) return null;
                    probe = 0; found[0] = found[1] = found[2] = 0;
                    req = GetFeature(Features[0]);
                }
                else req = Hidpp.Request(devIndex, battIndex, (byte)(battFeature == 0x1004 ? 1 : 0));
                asked = DateTime.Now;
                return req;
            }
        }

        internal void BeginWiredProbeForTest()
        {
            lock (gate) { devIndex = 0xFF; battIndex = 0; battFeature = 0; probe = -1; }
            NextQuery();
        }

        byte[] GetFeature(ushort id) { return Hidpp.Request(devIndex, 0x00, 0, (byte)(id >> 8), (byte)id); }

        // no response in 2 s: the mouse is off or out of range
        public void CheckTimeout()
        {
            bool late, silentWired = false;
            lock (gate)
            {
                late = asked > answered && (DateTime.Now - asked).TotalSeconds >= 2;
                if (late && devIndex == 0xFF && battIndex == 0)
                {
                    // the Logitech cable device does not answer HID++ 2.0 (unknown receiver, HID++ 1.0): use the receiver
                    wiredNoBattery = true; devIndex = 0x01; probe = -1; found[0] = found[1] = found[2] = 0;
                    silentWired = true;
                }
            }
            if (silentWired)
            {
                if (rx == null || !rx.Connected) { if (rx != null) SetState(DevState.NoReceiver); return; }
                byte[] q = NextQuery(); if (q != null) rx.Send(q);
                return;
            }
            if (late && dev.State == DevState.Ok) SetState(DevState.Off);
        }

        internal void AgeQueryForTest(int seconds) { lock (gate) asked = DateTime.Now.AddSeconds(-seconds); }

        internal void SetFeatureForTest(byte index, ushort feature) { battIndex = index; battFeature = feature; }

        internal void OnReport(byte[] r)
        {
            if (r == null || r.Length < 7) return;
            byte[] next = Handle(r);
            DevState? s;
            lock (gate) { s = pending; pending = null; }
            if (s.HasValue) SetState(s.Value);
            if (next != null) { HidLink l = Link; if (l != null) l.Send(next); }
        }

        byte[] Handle(byte[] r)
        {
            byte[] next = null;
            lock (gate)
            {
                if (r[1] != devIndex) return null;
                if (Hidpp.IsError(r))
                {
                    if ((r[4] & 0x0F) != Hidpp.SwId) return null;   // 0x8F and 0xFF: [3] feature, [4] function|swId, [5] code; from another app, ignore
                    answered = DateTime.Now;
                    if (probe >= 0 && r[2] == 0xFF) next = Advance(0);
                    else { battIndex = 0; probe = -1; Unlocked(DevState.Off); return null; }
                }
                else if (probe >= 0 && Hidpp.IsOurReply(r, devIndex, 0x00, 0))
                {
                    answered = DateTime.Now;
                    next = Advance(r[4]);
                }
                else if (battIndex != 0 && (Hidpp.IsOurReply(r, devIndex, battIndex, (byte)(battFeature == 0x1004 ? 1 : 0)) || Hidpp.IsEvent(r, battIndex)))
                {
                    answered = DateTime.Now;
                    Hidpp.Battery b;
                    if (battFeature == 0x1001)
                    {
                        int mv = (r[4] << 8) | r[5];
                        b = new Hidpp.Battery { Level = Hidpp.VoltageToPercent(mv), Charging = (r[6] & 0x80) != 0 };
                    }
                    else b = battFeature == 0x1004 ? Hidpp.Parse1004Status(r) : Hidpp.Parse1000Status(r);
                    if (b.Level <= 0 && !b.Charging && !b.Full) return null;   // empty reading (waking up)
                    log(dev, delegate { dev.Accept(b.Level, b.Charging, b.Full); });
                    Unlocked(DevState.Ok);
                    return null;
                }
                else return null;
            }
            return next;
        }

        // records the index found for Features[probe] and returns the next request (or the battery one)
        byte[] Advance(byte index)
        {
            found[probe] = index;
            probe++;
            asked = DateTime.Now;
            if (probe < Features.Length) return GetFeature(Features[probe]);
            probe = -1;
            battIndex = PickBatteryFeature(found[0], found[1], found[2]);
            if (battIndex == 0 && devIndex == 0xFF)
            {
                // the cable has another Logitech device without a battery (keyboard, unknown receiver): go back to the receiver
                wiredNoBattery = true; devIndex = 0x01;
                if (rx == null || !rx.Connected) { Unlocked(DevState.NoReceiver); return null; }
                probe = 0; found[0] = found[1] = found[2] = 0;
                return GetFeature(Features[0]);
            }
            if (battIndex == 0) { Unlocked(DevState.Off); return null; }
            battFeature = battIndex == found[0] ? (ushort)0x1004 : battIndex == found[1] ? (ushort)0x1000 : (ushort)0x1001;
            asked = DateTime.Now;
            return Hidpp.Request(devIndex, battIndex, (byte)(battFeature == 0x1004 ? 1 : 0));
        }

        // called with the lock held: the state changes (and notifies) only after the lock is released
        DevState? pending;
        void Unlocked(DevState s) { pending = s; }

        void SetState(DevState s)
        {
            dev.State = s;
            if (changed != null) changed();
        }
    }
}
