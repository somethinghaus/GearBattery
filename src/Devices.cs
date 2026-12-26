// Devices: state shared by all brands.
using System;

namespace GearBattery
{
    enum DeviceKind { Mouse, Headset, Keyboard, Controller }

    enum DevState { NoReceiver, Off, Sleep, Ok }

    class Device
    {
        public string Key, Name, Model;   // Key: stable identifier (history), e.g. "lg-sl2"
        public DeviceKind Kind;
        public bool IsMouse { get { return Kind == DeviceKind.Mouse; } set { Kind = value ? DeviceKind.Mouse : DeviceKind.Headset; } }
        public bool Connected { get { return State == DevState.Ok; } }
        public DevState State = DevState.NoReceiver;
        public int Level;
        public bool Charging, Full;
        public bool Unsupported;   // plugged in, but its battery cannot be read yet: shown without a level
        public DateTime LastQuery, LastReply;
        // The MCHOSE on its cable keeps sending the level it had before it was plugged in (seen on the owner's: 20% for two
        // hours, then 80% as soon as the cable came out). That level is not shown, nor used for alerts, until a new one comes.
        public bool FrozenOnCable, LevelUnknown;
        internal Func<DateTime> Now = () => DateTime.UtcNow;
        const int ThawSeconds = 120;   // a very short charge: the level can really be the same
        int frozen; DateTime unplugged;
        int pending = -1, pendingCount;

        // Smooths the reading: the battery flickers between neighbouring steps (e.g. 30 ↔ 40).
        // When not charging, a drop needs 2 identical readings in a row and a rise needs 3.
        public void Accept(int raw, bool charging, bool full)
        {
            bool wasOk = State == DevState.Ok;
            bool chargeChanged = charging != Charging || full != Full;
            Charging = charging; Full = full;
            if (FrozenOnCable && charging) { LevelUnknown = true; frozen = raw; unplugged = DateTime.MinValue; }
            else if (LevelUnknown)
            {
                if (unplugged == DateTime.MinValue) unplugged = Now();
                if (full || raw > frozen || Now() >= unplugged.AddSeconds(ThawSeconds))
                {
                    LevelUnknown = false; Level = raw; pending = -1; pendingCount = 0;
                    return;
                }
            }
            if (!wasOk || charging || full || chargeChanged || raw == Level)
            {
                Level = raw; pending = -1; pendingCount = 0;
                return;
            }
            if (raw == pending) pendingCount++; else { pending = raw; pendingCount = 1; }
            if (pendingCount >= (raw > Level ? 3 : 2)) { Level = raw; pending = -1; pendingCount = 0; }
        }

    }
}
