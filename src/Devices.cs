// Devices: state shared by all brands.
using System;

namespace GearBattery
{
    enum DeviceKind { Mouse, Headset, Keyboard }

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
        int pending = -1, pendingCount;

        // Smooths the reading: the battery flickers between neighbouring steps (e.g. 30 ↔ 40).
        // When not charging, a drop needs 2 identical readings in a row and a rise needs 3.
        public void Accept(int raw, bool charging, bool full)
        {
            bool wasOk = State == DevState.Ok;
            bool chargeChanged = charging != Charging || full != Full;
            Charging = charging; Full = full;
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
