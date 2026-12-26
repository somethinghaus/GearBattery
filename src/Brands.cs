// SteelSeries, HyperX, Corsair, Logitech, Razer BlackShark and ZOWIE (beta): battery over each brand's own dongle protocol.
// Protocol facts as documented by the open-source projects HeadsetControl (github.com/Sapd/HeadsetControl)
// and rivalcfg (github.com/flozz/rivalcfg); this is our own code, not theirs.
// Every request here only ASKS for battery, charging or connection state. Nothing changes a device setting.
// One exception to "only asks": the BlackShark V2 Pro answers only while its "remote mode" is on, so it is
// switched on for the question and off again right after, as Razer's own app does.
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
    // Level -1 and not Off: the device is there but gave no level (asleep, or charging): the last one stays
    class Reading { public int Level = -1; public bool Charging, Off; public DeviceKind? Kind; }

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

        // for devices that need a whole exchange instead of single questions; null: silent
        public Func<Ask, Reading> Talk;
        public Func<byte[], bool> Allowed;   // set: any other request is refused right before it would be written
        public ushort ReplyPage;             // the reply comes on another collection of the same interface
        public ushort ChargePid;             // this USB ID present = the device is on its cable
        public bool FixedName;               // the dongle's own name says nothing useful ("Receiver")
        public int SettleSeconds;            // do not ask this soon after it is plugged in
        public int MinSeconds;               // between two attempts, answered or not, even when the popup opens (asking can cut the radio link)

        // the shared families (Families.cs)
        public bool Exact;                   // Page and Usage must both match, 0 included
        public ushort InLen, OutLen, FeatLen;   // report lengths (0: any); FeatLen is a minimum
        public bool SetFeature, GetFeature;  // the request / the reply travels as a feature report
        public bool HighestMi;               // several equal collections: the one on the highest interface
        public int GetAfter = 100;           // ms between a feature request and the first look at its reply
        public bool Cable;                   // this USB ID is the device on its cable
        public ushort AltUsage;              // looked for when Usage is not there
        public bool NoIo;                    // the collection has feature reports only
        public ushort MinOut;                // shortest output report, when it differs from MinLen
        public bool Echoes;                  // a reply equal to the question is dropped. Not for all: some mice answer "not charging" exactly like that
        public bool OutReport;               // output reports go as a control transfer (HidD_SetOutputReport)
        public bool Vendor;                  // the maker's own pages only (FF00 and up): never a keyboard's or a mouse's own collection
        public ushort Page2;                 // the same protocol on another page
        public ushort MinLen;                // shortest input and output report
        public bool FeatExact;               // FeatLen is the exact length
        public ushort FeatBuf;               // feature buffer length, when it is not the collection's longest
        public bool ReadOnly;                // nothing is sent: the feature report is just read
        public string ColTag;                // part of the collection's path ("col02")
        public bool Unproven;                // taken over from the generic reader only after it has answered once

        public Query[] QueriesFor(ushort pid) { return Queries(pid); }

        public bool Has(ushort vid, ushort pid) { return vid == Vid && Array.IndexOf(Pids, pid) >= 0; }

        public HidCol Pick(HidDev d) { return Pick(d, Usage) ?? (AltUsage != 0 ? Pick(d, AltUsage) : null); }
        HidCol Pick(HidDev d, ushort usage)
        {
            HidCol best = null;
            foreach (var c in d.Cols)
            {
                if (Mi >= 0 && c.Mi >= 0 && c.Mi != Mi) continue;
                if (Vendor && c.Page < 0xFF00) continue;
                if ((Exact || Page != 0) && c.Page != Page && (Page2 == 0 || c.Page != Page2)) continue;
                if (MinLen != 0 && (c.OutLen < (MinOut != 0 ? MinOut : MinLen) || c.InLen < MinLen)) continue;
                if (NoIo && (c.InLen | c.OutLen) != 0) continue;
                if (FeatExact && c.FeatLen != FeatLen) continue;
                if (ColTag != null && (c.Path ?? "").IndexOf(ColTag, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if ((Exact || usage != 0) && c.Usage != usage) continue;
                if (OutLen != 0 && c.OutLen != OutLen) continue;
                if (InLen != 0 && ReplyPage == 0 && c.InLen != InLen) continue;
                if (c.FeatLen < FeatLen) continue;
                if (!ReadOnly && (SetFeature ? c.FeatLen : c.OutLen) == 0) continue;
                if (ReplyPage == 0 && (GetFeature ? c.FeatLen : c.InLen) == 0) continue;
                if (best == null || (Mi >= 0 && c.Mi == Mi && best.Mi != Mi) || (HighestMi && c.Mi > best.Mi)) best = c;
            }
            return best;
        }

        // the collection the reply comes on: the same one, or its neighbour on the same interface
        public HidCol PickReply(HidDev d, HidCol cmd)
        {
            if (ReplyPage == 0) return cmd;
            foreach (var c in d.Cols)
                if (c.Page == ReplyPage && c.InLen > 0 && c.Mi == cmd.Mi) return c;
            return null;
        }
    }

    // writes a request; with a match, returns the matching reply (null: none within ms); without one, just waits ms
    delegate byte[] Ask(byte[] req, Func<byte[], bool> match, int ms);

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

        // ---- Razer BlackShark V3 Pro (documented by HeadsetControl issue 661 and havioo/scythe): 64 bytes,
        // [9] 80 = the headset, [10] question, [62] XOR of bytes 0-61; a value of FF means the headset is off
        internal static Query V3Query(byte cmd, Action<byte, Reading> apply)
        {
            var q = new byte[64];
            q[0] = 0x02; q[2] = 0x60; q[6] = 0x04; q[9] = 0x80; q[10] = cmd;
            for (int i = 0; i < 62; i++) q[62] ^= q[i];
            return new Query { Req = q,
                Match = r => Len(r, 14) && r[0] == 0x02 && r[1] == 0x02 && r[9] == 0x80 && r[10] == cmd && r[11] == 0x01 && r[12] == 0x01,
                Apply = (r, x) => { if (r[13] == 0xFF) x.Off = true; else apply(r[13], x); } };
        }

        // ---- Razer BlackShark V2 Pro 2023 (documented by OpenRazer PR 2862 and matej-basic/blackshark-battery)
        static byte[] Mxic(int len, int group, int cmd, int value)
        {
            var q = new byte[64];
            Array.Copy(B(0x02, 0x80, len, 0, 0, 0x50, 0x41, len == 7 ? 0x0E : 0x08, 0, group, cmd, value), q, 12);
            return q;
        }

        static int V2Ask(Ask ask, byte cmd)
        {
            byte[] on = Mxic(7, 0x02, 0xE1, 1), off = Mxic(7, 0x02, 0xE1, 0);
            try
            {
                ask(on, null, 35);   // the first one only wakes the radio link
                for (int i = 0; i < 2; i++)
                {
                    ask(on, null, 35);
                    var r = ask(Mxic(8, 0x03, cmd, 0), x => Len(x, 16) && x[0] == 0x02 && x[1] == 0x0E && x[2] == 0x50 && x[3] == 0x49
                                                            && x[12] == cmd && x[13] == 0x01 && x[14] >= 1, 300);
                    if (r != null) return r[15];
                }
                return -1;
            }
            finally { ask(off, null, 35); }
        }

        static Reading TalkV2Pro(Ask ask)
        {
            int level = V2Ask(ask, 0x21);
            if (level < 0 || level > 100) return null;
            return new Reading { Level = level, Charging = V2Ask(ask, 0x2A) > 0 };
        }

        // ---- ZOWIE DW mice (documented by sdparklab/Voltide and two other projects). The receiver gives the battery
        // voltage only, and goes on repeating the last one after the mouse is gone, so the mouse's firmware version
        // is asked before and after: 0000 = the mouse is away. Any other command can reboot the receiver and lose
        // its pairing: ZowieAllowed is checked again right before every write.
        const byte ZowieVoltage = 0x15, ZowieVersion = 0x25;

        static bool ZowieAllowed(byte[] q)
        {
            if (q == null || q.Length < 3 || q[0] != 0x08 || q[1] != 0xB4 || (q[2] != ZowieVoltage && q[2] != ZowieVersion)) return false;
            for (int i = 3; i < q.Length; i++) if (q[i] != 0) return false;
            return true;
        }

        static byte[] ZowieAsk(Ask ask, byte cmd)
        {
            var q = new byte[16];
            q[0] = 0x08; q[1] = 0xB4; q[2] = cmd;
            int ok = cmd == ZowieVoltage ? 4 : 3;   // replies do not name their question; the place of C8 tells them apart
            for (int i = 0; i < 2; i++)
            {
                var r = ask(q, x => Len(x, 5) && x[0] == 0x09 && x[ok] == 0xC8 && !(cmd == ZowieVoltage && x[1] == 0xE6), 400);
                if (r != null) return r;
            }
            return null;
        }

        static readonly int[] ZowieMv = { 3500, 3680, 3760, 3890, 4000, 4200 }, ZowiePct = { 0, 10, 25, 50, 75, 100 };
        public static int ZowiePercent(int mv)
        {
            if (mv <= ZowieMv[0]) return 0;
            for (int i = 1; i < ZowieMv.Length; i++)
                if (mv <= ZowieMv[i])
                    return Clamp(ZowiePct[i - 1] + (double)(mv - ZowieMv[i - 1]) * (ZowiePct[i] - ZowiePct[i - 1]) / (ZowieMv[i] - ZowieMv[i - 1]));
            return 100;
        }

        static Reading TalkZowie(Ask ask)
        {
            var before = ZowieAsk(ask, ZowieVersion);
            if (before == null) return null;
            if (before[1] == 0 && before[2] == 0) return new Reading { Off = true };
            var volt = ZowieAsk(ask, ZowieVoltage);
            if (volt == null) return null;
            var after = ZowieAsk(ask, ZowieVersion);
            if (after == null) return null;
            if (after[1] != before[1] || after[2] != before[2]) return new Reading { Off = true };
            int mv = ((volt[1] << 8) | volt[2]) * 10;
            return mv < 3000 || mv > 5000 ? null : new Reading { Level = ZowiePercent(mv) };
        }

        static int FlightMv(byte[] r) { return (r[3] << 8) | r[4]; }

        static readonly ushort[] NovaDiscrete = P(0x2202, 0x2206, 0x220A, 0x223A, 0x227A, 0x22A4);

        public static readonly Proto[] All =
        {
            // ---------------------------------------------------------------- SteelSeries headsets
            new Proto { Brand = "SteelSeries", Name = "Arctis Nova Pro Wireless", Vid = 0x1038, Pids = P(0x12E0, 0x12E5, 0x225D), Mi = 4,
                Queries = pid => One(B(0x06, 0xB0), r => Len(r, 16) && r[1] == 0xB0 && r[6] <= 8,
                    (r, x) => { x.Level = Clamp(r[6] * 12.5); x.Charging = r[15] == 0x02; x.Off = r[15] == 0x01; }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis Nova 7", Vid = 0x1038, Mi = 3, Page = 0xFFC0, Usage = 1,
                Pids = P(0x2202, 0x22A1, 0x227E, 0x2206, 0x2258, 0x229E, 0x22AD, 0x223A, 0x22A9, 0x227A, 0x22A4, 0x22A5, 0x220A, 0x22A7, 0x2298, 0x22AB),
                Queries = pid => One(B(0x00, 0xB0), r => Len(r, 4) && r[3] <= 3 && r[2] <= (Array.IndexOf(NovaDiscrete, pid) >= 0 ? 4 : 100),
                    (r, x) => { x.Off = r[3] == 0; x.Charging = r[3] == 1 || r[3] == 2; x.Level = Array.IndexOf(NovaDiscrete, pid) >= 0 ? Clamp(r[2] * 25) : Clamp(r[2]); }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis 7+", Vid = 0x1038, Mi = 3, Page = 0xFFC0, Usage = 1, Pids = P(0x220E, 0x2212, 0x2216, 0x2236),
                Queries = pid => One(B(0x00, 0xB0), r => Len(r, 4) && r[2] <= 4 && r[3] <= 1,
                    (r, x) => { x.Off = r[1] == 0x01; x.Level = Clamp(r[2] * 25); x.Charging = r[3] == 1; }) },
            new Proto { Brand = "SteelSeries", Name = "Arctis Nova 5", Vid = 0x1038, Mi = 3, Page = 0xFFC0, Usage = 1, Pids = P(0x2269, 0x226D, 0x2232, 0x2253, 0x2255, 0x2264),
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
            new Proto { Brand = "HyperX", Name = "Cloud Flight", Vid = 0x0951, Mi = 0, Pids = P(0x16C4, 0x1723, 0x1749),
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

            // ---------------------------------------------------------------- Razer BlackShark
            new Proto { Brand = "Razer", Name = "BlackShark V3 Pro", Vid = 0x1532, Mi = 5, Page = 0xFF14, Usage = 1, Pids = P(0x0577), FixedName = true, SettleSeconds = 10, MinSeconds = 300,
                Queries = pid => new[] { V3Query(0x21, (v, x) => { if (v <= 100) x.Level = v; }), V3Query(0x2A, (v, x) => { x.Charging = v == 1; }) } },
            new Proto { Brand = "Razer", Name = "BlackShark V2 Pro", Vid = 0x1532, Mi = 3, Page = 0xFF00, Usage = 1, Pids = P(0x0555), FixedName = true, SettleSeconds = 10,
                Talk = TalkV2Pro },

            // ---------------------------------------------------------------- ZOWIE DW mice on their receiver
            new Proto { Brand = "ZOWIE", Name = "ZOWIE wireless mouse", Vid = 0x04A5, Page = 0xFF03, ReplyPage = 0xFF04, Kind = DeviceKind.Mouse, Pids = P(0x800A, 0x8008),
                FixedName = true, ChargePid = 0x800D, Allowed = ZowieAllowed, Talk = TalkZowie },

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
            return Families.For(vid, pid);
        }

        static readonly string[] Prefixes = { "SteelSeries ", "HyperX ", "HP HyperX ", "Corsair ", "CORSAIR ", "Logitech ", "Kingston " };

        public static string NameOf(Proto p, string product)
        {
            if (p.FixedName) return p.Name;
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
        public Func<Proto, HidCol, HidCol, Reading> Session = HidIo.Session;
        public Func<DateTime> Now = () => DateTime.UtcNow;
        int busy, fresh;

        // A headset plays sound through the same dongle it is asked on, and asking often can make it crackle:
        // once read, a headset is left alone for 5 minutes. One that is off is still looked for at every poll.
        const int HeadsetSeconds = 300;
        readonly Dictionary<string, DateTime> due = new Dictionary<string, DateTime>(), seen = new Dictionary<string, DateTime>();
        bool polled;

        // ask everything at the next poll (the popup opened, or a device was plugged in)
        public void Refresh() { Interlocked.Exchange(ref fresh, 1); }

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
            var cabled = new HashSet<string>();    // on its cable, whatever the receiver says
            DateTime now = Now();
            bool all = Interlocked.Exchange(ref fresh, 0) == 1;
            foreach (var d in CablesFirst(list))
            {
                var p = Brands.For(d.Vid, d.Pid);
                var col = p.Pick(d);
                if (col == null) continue;
                string name = Brands.NameOf(p, d.Product);
                string key = Generic.Slug(p.Brand.ToLowerInvariant().Substring(0, 2) + "-", name);
                present.Add(key);
                if (ok.Contains(key)) continue;   // already read through its dongle or its cable
                Device dev;
                devices.TryGetValue(key, out dev);
                DateTime at;
                if (!seen.TryGetValue(key, out at)) seen[key] = at = polled ? now : DateTime.MinValue;   // at the first poll it was there already
                if (p.SettleSeconds > 0 && now < at.AddSeconds(p.SettleSeconds)) continue;
                if (dev != null && Prefs.IsHidden(key)) continue;   // hidden by the user: known, so Settings lists it, but left alone
                if (!all && dev != null && dev.State == DevState.Ok && due.TryGetValue(key, out at) && now < at) continue;
                uint id = Families.Id(d.Vid, d.Pid);
                // a keyboard: every 10 minutes so it can sleep, or when the popup opens; before it ever answered, the silence rules below
                // (on its cable it has power, so it is asked at every poll)
                bool board = p.Kind == DeviceKind.Keyboard, keys = board && p.MinSeconds > 0 && !p.Cable;
                bool again = keys && (all || (missed.Contains(id) && dev != null && dev.State == DevState.Ok));
                bool unplugged = board && wasCabled.Contains(key) && !cabled.Contains(key);   // its cable was just taken out
                if (p.MinSeconds > 0 && !unplugged && !(board && p.Cable) && (!keys || Families.IsProven(id)) && attempt.TryGetValue(id, out at)
                    && now < at.AddSeconds(again ? KeyboardRetrySeconds : p.MinSeconds)) continue;
                Silence quiet = null;
                if (p.Unproven && !Families.IsProven(id) && silent.TryGetValue(id, out quiet) && quiet.Count >= SilentTries
                    && now < quiet.Last.AddSeconds(all ? SilentRefreshSeconds : SilentSeconds)) continue;

                if (p.MinSeconds > 0) attempt[id] = now;
                Reading r;
                bool answered;
                if (p.Talk != null)
                {
                    var reply = p.PickReply(d, col);
                    r = reply == null ? null : Session(p, col, reply);
                    answered = r != null;
                    if (r == null) r = new Reading();
                    if (p.ChargePid != 0 && list.Exists(x => x.Vid == p.Vid && x.Pid == p.ChargePid))
                    {
                        if (r.Off || !answered) { r = new Reading(); answered = dev != null; }   // on its cable it leaves the receiver: keep the last level
                        r.Charging = true;
                    }
                }
                else
                {
                    r = new Reading();
                    answered = false;
                    foreach (var q in p.QueriesFor(d.Pid))
                    {
                        var rep = transact(col, q.Req, q.Match);
                        if (rep == null) break;   // silent: off or out of range; do not wait for the other questions
                        answered = true;
                        q.Apply(rep, r);
                        if (r.Off) break;
                    }
                }
                if (p.Unproven)
                {
                    if (answered) { Families.Prove(id); silent.Remove(id); }
                    else if (!Families.IsProven(id)) { if (quiet == null) silent[id] = quiet = new Silence(); quiet.Count++; quiet.Last = now; }
                }
                if (answered) missed.Remove(id);
                else if (keys && dev != null && dev.State == DevState.Ok && missed.Add(id)) continue;   // asleep for a moment? one more look in a minute before the row goes
                if (p.Cable)
                {
                    cabled.Add(key);
                    if (!answered || r.Off) continue;   // plugged in for sure: keep what we had
                    r.Charging = true;
                }
                if (!answered || r.Off) { if (!cabled.Contains(key)) off.Add(key); continue; }
                if (r.Level < 0 && !(r.Charging && dev != null)) continue;   // nothing to show yet
                ok.Add(key);
                if (p.Kind == DeviceKind.Headset) due[key] = now.AddSeconds(HeadsetSeconds);
                if (dev == null)
                {
                    dev = new Device { Key = key, Name = name, Model = name, Kind = r.Kind ?? p.Kind };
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
            polled = true;
            wasCabled = cabled;
            foreach (var k in new List<string>(seen.Keys)) if (!present.Contains(k)) seen.Remove(k);
            foreach (var k in new List<uint>(attempt.Keys)) if (!list.Exists(x => Families.Id(x.Vid, x.Pid) == k)) { attempt.Remove(k); missed.Remove(k); }
            foreach (var k in new List<uint>(silent.Keys)) if (!list.Exists(x => Families.Id(x.Vid, x.Pid) == k)) silent.Remove(k);
        }

        // A device from the families that never answers (another model behind the same ID, or a mouse left off): after
        // three tries it is asked every 10 minutes, or when the popup opens, and stays with the generic reader meanwhile.
        class Silence { public int Count; public DateTime Last; }
        const int KeyboardRetrySeconds = 60;
        HashSet<string> wasCabled = new HashSet<string>();   // at the last poll
        readonly HashSet<uint> missed = new HashSet<uint>();
        const int SilentTries = 3, SilentSeconds = 600, SilentRefreshSeconds = 60;
        readonly Dictionary<uint, Silence> silent = new Dictionary<uint, Silence>();
        readonly Dictionary<uint, DateTime> attempt = new Dictionary<uint, DateTime>();   // only for devices with MinSeconds

        // a mouse on its cable leaves its receiver: the cable knows better
        static List<HidDev> CablesFirst(List<HidDev> list)
        {
            var cables = new List<HidDev>(); var others = new List<HidDev>();
            foreach (var d in list)
            {
                var p = Brands.For(d.Vid, d.Pid);
                if (p != null) (p.Cable ? cables : others).Add(d);
            }
            cables.AddRange(others);
            return cables;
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

        // One request and its reply over any transport. write and read move whole Windows buffers, report ID first.
        // Input reports lose a report ID of 0 (Normalize); feature reports keep it. A null request only looks for a reply.
        internal static Ask AskOver(Proto p, HidCol cmd, HidCol reply, Func<byte[], bool> write, Func<byte[], int, bool> read)
        {
            return delegate (byte[] req, Func<byte[], bool> match, int ms)
            {
                byte[] asked = null;
                if (req != null)
                {
                    if (p.Allowed != null && !p.Allowed(req)) return null;   // never reaches the device
                    if (!p.ReadOnly)
                    {
                        var outBuf = new byte[p.SetFeature ? (p.FeatBuf != 0 ? p.FeatBuf : cmd.FeatLen) : cmd.OutLen];
                        Array.Copy(req, outBuf, Math.Min(req.Length, outBuf.Length));
                        if (!write(outBuf)) return null;
                        if (p.Echoes) asked = outBuf;
                    }
                }
                if (match == null) { Thread.Sleep(ms); return null; }
                if (p.GetFeature) Thread.Sleep(p.GetAfter);
                var until = DateTime.UtcNow.AddMilliseconds(ms);
                while (DateTime.UtcNow < until)
                {
                    int left = Math.Max(1, (int)(until - DateTime.UtcNow).TotalMilliseconds);
                    var inBuf = new byte[p.GetFeature ? (p.FeatBuf != 0 ? p.FeatBuf : reply.FeatLen) : reply.InLen];
                    if (p.GetFeature)
                    {
                        if (req != null) inBuf[0] = req[0];
                        if (read(inBuf, left) && !Echo(asked, inBuf) && match(inBuf)) return inBuf;
                        Thread.Sleep(50);   // not ready yet: look again, never send again
                        continue;
                    }
                    if (!read(inBuf, left)) return null;
                    if (Echo(asked, inBuf)) continue;
                    var r = Normalize(inBuf);
                    if (match(r)) return r;
                }
                return null;
            };
        }

        // our own question sent back: it holds no answer, and its zeros could be read as "off" or 0%
        static bool Echo(byte[] asked, byte[] got)
        {
            if (asked == null) return false;
            for (int i = 0; i < Math.Min(asked.Length, got.Length); i++) if (asked[i] != got[i]) return false;
            return true;
        }

        // a whole exchange on one pair of handles; the reply side is open before the first request
        public static Reading Session(Proto p, HidCol cmd, HidCol reply)
        {
            const uint RW = Native.GENERIC_READ | Native.GENERIC_WRITE;
            SafeFileHandle w = null, rd = null;
            try
            {
                bool one = cmd == reply, feature = (p.SetFeature || p.ReadOnly) && p.GetFeature;
                // feature reports need no access rights, so they also work on collections Windows keeps for itself
                rd = Native.CreateFile(reply.Path, feature ? 0 : one ? RW : Native.GENERIC_READ, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                if (rd.IsInvalid) return null;
                w = one ? rd : Native.CreateFile(cmd.Path, p.SetFeature ? 0 : Native.GENERIC_WRITE, Native.FILE_SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                if (w.IsInvalid) return null;
                SafeFileHandle hw = w, hr = rd;
                return p.Talk(AskOver(p, cmd, reply,
                    buf => p.SetFeature ? Run(hw, buf, ov => DeviceIoControlIn(hw, IOCTL_HID_SET_FEATURE, buf, buf.Length, IntPtr.Zero, 0, IntPtr.Zero, ov), 500, true)
                         : (p.OutReport && Run(hw, buf, ov => DeviceIoControlIn(hw, IOCTL_HID_SET_OUTPUT_REPORT, buf, buf.Length, IntPtr.Zero, 0, IntPtr.Zero, ov), 500, true)) || Io(hw, buf, true, 300),
                    (buf, ms) => p.GetFeature ? Run(hr, buf, ov => DeviceIoControl(hr, IOCTL_HID_GET_FEATURE, IntPtr.Zero, 0, buf, buf.Length, IntPtr.Zero, ov), ms) : Io(hr, buf, false, ms)));
            }
            catch { return null; }
            finally { if (w != null) w.Dispose(); if (rd != null) rd.Dispose(); }
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, int inLen, byte[] outBuf, int outLen, IntPtr returned, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "DeviceIoControl")] static extern bool DeviceIoControlIn(SafeFileHandle h, uint code, byte[] inBuf, int inLen, IntPtr outBuf, int outLen, IntPtr returned, IntPtr ov);
        const uint IOCTL_HID_SET_FEATURE = 0xB0191, IOCTL_HID_SET_OUTPUT_REPORT = 0xB0195, IOCTL_HID_GET_FEATURE = 0xB0192, IOCTL_HID_GET_INPUT_REPORT = 0xB01A2;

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

        static bool Run(SafeFileHandle h, byte[] buf, Func<IntPtr, bool> start, int timeoutMs, bool emptyOk = false)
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
                    return Native.GetOverlappedResult(h, ov, out n, false) && (n > 0 || emptyOk);
                }
                finally { pin.Free(); Marshal.FreeHGlobal(ov); }
            }
        }
    }
}
