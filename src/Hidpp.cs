// HID++ 2.0 (Logitech): build requests and parse responses. Pure code only, no device access.
// Long message: [0] 0x11, [1] device index, [2] feature index, [3] function<<4 | software ID, [4..19] data.
using System;

namespace GearBattery
{
    static class Hidpp
    {
        public const byte Long = 0x11;
        public const byte SwId = 0x0B;   // LG HUB uses other IDs: its responses are ignored

        public struct Battery { public int Level; public bool Charging; public bool Full; }

        public static byte[] Request(byte devIndex, byte featIndex, byte func, params byte[] args)
        {
            var r = new byte[20];
            r[0] = Long; r[1] = devIndex; r[2] = featIndex; r[3] = (byte)((func << 4) | SwId);
            for (int i = 0; i < args.Length && i < 16; i++) r[4 + i] = args[i];
            return r;
        }

        public static bool IsOurReply(byte[] r, byte devIndex, byte featIndex, byte func)
        {
            return r != null && r.Length >= 20 && r[0] == Long && r[1] == devIndex && r[2] == featIndex
                && (r[3] & 0x0F) == SwId && (r[3] >> 4) == func;
        }

        // 0xFF: HID++ 2.0 error; 0x8F: HID++ 1.0 error (e.g. mouse off, the receiver cannot reach it)
        public static bool IsError(byte[] r)
        {
            return r != null && r.Length >= 4 && (r[2] == 0xFF || r[2] == 0x8F);
        }

        // unsolicited notification from the device (software ID 0)
        public static bool IsEvent(byte[] r, byte featIndex)
        {
            return r != null && r.Length >= 20 && r[0] == Long && r[2] == featIndex && (r[3] & 0x0F) == 0;
        }

        // 0x1004 Unified Battery, get_status: [4] charge %, [6] 0 discharging, 1-2 charging, 3 full
        public static Battery Parse1004Status(byte[] r)
        {
            return FromStatus(r[4], r[6]);
        }

        // 0x1000 Battery Level Status: [4] %, [6] 0 discharging, 1-2 charging, 3 full
        public static Battery Parse1000Status(byte[] r)
        {
            return FromStatus(r[4], r[6]);
        }

        static Battery FromStatus(int level, int status)
        {
            var b = new Battery { Level = Math.Max(0, Math.Min(100, level)) };
            if (status == 1 || status == 2) b.Charging = true;
            else if (status == 3) { b.Full = true; b.Level = 100; }
            return b;
        }

        // 0x1001 Battery Voltage: typical LiPo cell curve
        static readonly int[] mv = { 4186, 4067, 3989, 3922, 3859, 3811, 3778, 3751, 3717, 3671, 3554, 3500 };
        static readonly int[] pc = { 100, 90, 80, 70, 60, 50, 40, 30, 20, 10, 5, 0 };

        public static int VoltageToPercent(int mV)
        {
            if (mV >= mv[0]) return 100;
            if (mV <= mv[mv.Length - 1]) return 0;
            for (int i = 1; i < mv.Length; i++)
                if (mV >= mv[i])
                    return (int)Math.Round(pc[i] + (pc[i - 1] - pc[i]) * (double)(mV - mv[i]) / (mv[i - 1] - mv[i]));
            return 0;
        }
    }
}
