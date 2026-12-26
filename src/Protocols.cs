// Shared families, second part (beta): SteelSeries, HyperX, Corsair, ASUS ROG, Keychron, Jabra, JBL, controllers and keyboards.
// Protocol facts (USB IDs, frames, offsets) as documented by the open-source project BatteryHub
// (github.com/krisgfx9/Wireless-Device-Battery-Monitor); this is our own code, not theirs.
// Every question here only ASKS, and each one passes its protocol's Allowed right before it is written.
//
// Offsets: input reports whose report ID is 0 have lost that byte (HidIo.Normalize), so they count from the first data
// byte; numbered input reports and all feature reports count from the report ID.
// An answer that could be our own question echoed back (level 0, all zeros) is never taken for a battery level.
using System;
using System.Collections.Generic;

namespace GearBattery
{
    static partial class Families
    {
        const int KeyboardSeconds = 600;   // a keyboard asked more often cannot sleep

        static byte[] Q(params int[] x) { var r = new byte[x.Length]; for (int i = 0; i < x.Length; i++) r[i] = (byte)x[i]; return r; }
        static Func<byte[], bool> Only(params byte[][] asks) { return q => Array.Exists(asks, a => Same(q, a)); }
        static Reading Lvl(int level, bool charging) { return new Reading { Level = Math.Min(100, level), Charging = charging }; }
        static Reading Gone() { return new Reading { Off = true }; }

        static Proto MakeMore(string protocol, ushort pid, bool cable)
        {
            const DeviceKind mouse = DeviceKind.Mouse, headset = DeviceKind.Headset, keyboard = DeviceKind.Keyboard, pad = DeviceKind.Controller;
            switch (protocol)
            {
                // ---- SteelSeries
                case "gen2": return new Proto { Kind = mouse, Mi = 3, Allowed = Only(Q(0, 0xD2), Q(0, 0x92)), Talk = a => Gen2(a, cable) };
                case "gamebuds": return new Proto { Kind = headset, Page = 0xFFC0, Usage = 1, Allowed = Only(NovaAsk), Talk = GameBuds };
                case "elite": return new Proto { Kind = headset, Mi = 3, Page = 0xFFC0, Allowed = Only(EliteAsk), Talk = a => Elite(a, false) };
                case "omni": return new Proto { Kind = headset, Page = 0xFFC0, Usage = 1, Allowed = Only(EliteAsk), Talk = a => Elite(a, true) };
                case "arctispro": return new Proto { Kind = headset, Mi = 0, Allowed = Only(Q(0, 0x41, 0xAA), Q(0, 0x40, 0xAA)), Talk = ArctisPro };

                // ---- HyperX
                case "hx66": return new Proto { Echoes = true, Kind = headset, InLen = 62, OutLen = 62, Allowed = Only(Q(0x66, 0x82), Q(0x66, 0x8A), Q(0x66, 0x89)), Talk = Hx66 };
                case "hx66core": return new Proto { Echoes = true, Kind = headset, Vendor = true, MinLen = 62, Allowed = Only(Q(0x66, 0x82), Q(0x66, 0x8A), Q(0x66, 0x89)), Talk = Hx66 };
                case "hx06": return new Proto { Kind = headset, Page = 0xFF90, Usage = 0x0303, Allowed = Only(Q(6, 0xFF, 0xBB, 2), Q(6, 0xFF, 0xBB, 3)), Talk = Hx06 };
                case "hx0c": return new Proto { Echoes = true, Kind = headset, Page = 0x01C0, InLen = 64, OutLen = 64, Allowed = Only(Hx0CAsk(2), Hx0CAsk(6), Hx0CAsk(0x48)), Talk = Hx0C };
                case "hx21": return new Proto { Kind = headset, Vendor = true, Allowed = Only(Q(0x21, 0xFF, 5)), Talk = Hx21 };
                case "hx50": return new Proto { Kind = mouse, Vendor = true, InLen = 64, OutLen = 64, Allowed = Only(Q(0x52, 1), Q(0x50, 2)), Talk = a => Hx50(a, pid, cable) };
                case "hx51":
                case "hxdart": return new Proto { Kind = mouse, Mi = 2, Page = 0xFF00, Usage = 1, InLen = 65, OutLen = 65, Allowed = Only(Q(0, 0x51)), Talk = a => Hx51(a, protocol == "hxdart") };

                // ---- Corsair
                case "bragi": return new Proto { Kind = mouse, Vendor = true, MinLen = 64, Allowed = BragiAllowed, Talk = a => Bragi(a, false, cable) };
                case "bragihs": return new Proto { Kind = headset, Page = 0xFF42, MinLen = 64, Allowed = BragiAllowed, Talk = a => Bragi(a, true, cable) };

                // ---- ASUS (documentation only: no captured reply was available to test against)
                case "asusk": return Asus(pid, keyboard, 1, 0, 6, false);
                case "asuskany": return Asus(pid, keyboard, -1, 0, 6, false);
                case "asuskf": return Asus(pid, keyboard, 1, 0, 11, false);
                case "asuskfany": return Asus(pid, keyboard, -1, 0, 11, false);
                case "asuskr": return Asus(pid, keyboard, 2, 2, 6, false);
                case "asuskrf": return Asus(pid, keyboard, 2, 2, 11, false);
                case "asusm": return Asus(pid, mouse, 0, 0, 5, false);
                case "asusm25": return Asus(pid, mouse, 0, 0, 5, true);
                case "asusgladius2": return Asus(pid, mouse, 2, 0, 5, true);
                case "asuscarry": return Asus(pid, mouse, 1, 0, 7, true);
                case "asusmr": return Asus(pid, mouse, 2, 3, 5, false);
                case "asushs": return new Proto { Kind = headset, Mi = 3, Page = 0xFF00, Usage = 1, InLen = 64, OutLen = 64, OutReport = true, SettleSeconds = 10, Allowed = Only(Q(0xCC, 0x12, 7), Q(0xCC, 0x12, 8)), Talk = a => AsusHeadset(a, pid) };
                case "asusbuds": return new Proto { Kind = headset, Mi = 3, Page = 0xFF00, Usage = 1, InLen = 64, OutLen = 64, OutReport = true, SettleSeconds = 10, Allowed = Only(Q(0xCC, 0x12, 0x12)), Talk = AsusBuds };

                // ---- Keychron and the Telink mice
                case "kc4k": return new Proto { Kind = mouse, Page = 0xFF0A, Usage = 1, InLen = 65, OutLen = 65, Allowed = Only(LaunchAsk(1), LaunchAsk(0x41)), Talk = Keychron4K };
                case "kcffc1": return new Proto { Kind = mouse, Page = 0xFFC1, Usage = 1, InLen = 64, OutLen = 64, Allowed = Only(Q(0xB5, 3), Q(0xB3, 6)), Talk = a => KeychronC1(a, cable) };
                case "kctelink": return new Proto { Kind = mouse, Page = 0x008C, Usage = 1, FeatLen = 21, SetFeature = true, GetFeature = true, GetAfter = 40, Allowed = Only(Q(0x51, 6)), Talk = a => Telink(a, 0x3434, cable) };
                case "telink": return new Proto { Kind = mouse, Page = 0x008C, Usage = 1, FeatLen = 21, FeatBuf = 21, SetFeature = true, GetFeature = true, GetAfter = 10, Allowed = Only(Q(0x51, 6)), Talk = a => Telink(a, 0x248A, cable) };

                // ---- headsets
                case "jabra": return new Proto { Kind = headset, Page = 0xFF00, Usage = 5, AltUsage = 1, InLen = 64, OutLen = 64, Allowed = JabraAllowed, Talk = a => Jabra(a, pid == 0x2E51 ? (byte)4 : (byte)8) };
                case "jblread": return JblRead(pid);
                case "jblv3": return new Proto { Kind = headset, Page = 0xFF12, FeatLen = 11, SetFeature = true, Allowed = Only(JblAsk), Talk = JblV3 };
                case "blk": return new Proto { Kind = headset, Page = 0xFF90, Usage = 1, InLen = 64, OutLen = 64, Allowed = Only(Q(0x55, 0x65, 1)), Talk = Blk };
                case "hecate": return new Proto { Kind = headset, Page = 0xFF02, Usage = 2, InLen = 64, OutLen = 64, Allowed = Only(Q(0xD0, 0x35, 0xBB, 1), Q(0xE0, 0x35, 0xBB, 1)), Talk = a => Hecate(a, cable) };
                case "fractal": return new Proto { Echoes = true, Kind = headset, Page = 0xFF00, Usage = 1, MinLen = 4, Allowed = Only(Q(2, 0x11, 0x21), Q(2, 0xF1, 0x21)), Talk = a => Fractal(a, cable) };

                // ---- controllers
                case "bitdo": return new Proto { Kind = pad, Page = 0xFF7A, Page2 = 0xFFA0, Usage = 1, MinLen = 64, Allowed = Only(BitdoInfo, BitdoLink, BitdoBattery), Talk = Bitdo };
                case "gsinfo": return new Proto { Kind = pad, Page = 0xFF7A, InLen = 65, OutLen = 65, Allowed = Only(Q(0, 1, 1)), Talk = a => GameSirInfo(a, false) };
                case "gsinfo7": return new Proto { Kind = pad, Page = 0xFF7A, InLen = 65, OutLen = 65, Allowed = Only(Q(0, 1, 1)), Talk = a => GameSirInfo(a, true) };
                case "gsbase": return new Proto { Kind = pad, Page = 0xFF7A, MinLen = 36, MinOut = 6, Allowed = Only(Q(0, 0x20, 0, 4, 0x24)), Talk = GameSirBase };
                case "gssap": return new Proto { Kind = pad, Page = 0xFFA0, InLen = 64, OutLen = 32, Allowed = Only(Q(7, 3, 0x0A, 1)), Talk = GameSirSap };
                case "flydigi": return Flydigi(pid);
                case "mojhon": return new Proto { Kind = pad, Vendor = true, InLen = 65, OutLen = 65, Allowed = Only(Q(0, 0xA5, 4, 4, 0xAD)), Talk = Mojhon };

                // ---- mice
                case "evmouse": return new Proto { Kind = mouse, Page = 0xFF1C, Usage = 0x92, InLen = 64, OutLen = 64, Allowed = q => EvAllowed(q, 2), Talk = a => Evision(a, 2) };
                case "sum1a": return new Proto { Kind = mouse, Page = 0xFF1C, Usage = 0x92, InLen = 64, OutLen = 64, Allowed = Only(SumAsk), Talk = Sum1A };
                case "nearlink": return new Proto { Kind = mouse, Page = 0xFFA0, Usage = 2, InLen = 64, Allowed = Only(Q(0xA0, 2)), Talk = NearLink };
                case "yjx": return new Proto { Kind = mouse, Page = 0xFF01, Usage = 0x10, InLen = 65, OutLen = 65, Allowed = Only(YjxAsk), Talk = Yjx };
                case "sino": return new Proto { Kind = mouse, Mi = 1, Page = 0xFF00, Usage = 1, FeatLen = 8, FeatExact = true, NoIo = true, SetFeature = true, GetFeature = true, Allowed = Only(Q(5, 0x80), Q(5, 0x90)), Talk = Sino };
                case "bei0": return new Proto { Kind = mouse, Page = 0xFF00, Usage = 1, FeatLen = 64, FeatExact = true, SetFeature = true, GetFeature = true, GetAfter = 200, Allowed = Only(BeiAsk(0, 0x4F, 0x81), BeiAsk(0, 0x47, 0)), Talk = a => Bei(a, 0, !cable) };
                case "bei2": return new Proto { Kind = mouse, Page = 0xFF00, Usage = 1, FeatLen = 64, FeatExact = true, SetFeature = true, GetFeature = true, GetAfter = 200, Allowed = Only(BeiAsk(2, 0x4F, 0x81)), Talk = a => Bei(a, 2, false) };
                case "booster": return new Proto { Kind = mouse, Page = 0xFF01, Usage = 1, FeatLen = 41, FeatExact = true, SetFeature = true, GetFeature = true, GetAfter = 80, Allowed = BoosterAllowed, Talk = a => Booster(a, cable) };
                case "mcinv": return new Proto { Kind = mouse, Page = 0xFF01, Usage = 1, FeatLen = 65, FeatExact = true, SetFeature = true, GetFeature = true, GetAfter = 120, Allowed = Only(InvAsk(0x12), InvAsk(0x11)), Talk = Inverted };
                case "xm2we": return new Proto { Kind = mouse, Page = 0xFF02, Usage = 2, FeatLen = 17, SetFeature = true, ReplyPage = 0xFF01, Allowed = CompxAllowed, Talk = Xm2we };
                case "nin06": return new Proto { Kind = mouse, Page = 0xFF01, Usage = 1, FeatLen = 16, SetFeature = true, GetFeature = true, GetAfter = 30, Allowed = Only(Nin(0x13), Nin(0x12), Nin(0x11)), Talk = a => Ninjutso06(a, cable) };
                case "cooler": return new Proto { Kind = mouse, Mi = 3, Page = 0xFF0A, Allowed = Only(Q(0, 0x46, 0x81)), Talk = Cooler };
                case "crociris": return new Proto { Kind = mouse, Page = 0xFF0A, Usage = 1, InLen = 65, OutLen = 65, Allowed = Only(Q(0, 0xAA, 0x12)), Talk = Crociris };

                // ---- keyboards
                case "evkey": return new Proto { Kind = keyboard, MinSeconds = KeyboardSeconds, Page = 0xFF1C, Usage = 0x92, InLen = 64, OutLen = 64, Allowed = q => EvAllowed(q, 0), Talk = a => Evision(a, 0) };
                case "iqunix": return new Proto { Kind = keyboard, MinSeconds = KeyboardSeconds, Page = 0xFF1C, Usage = 0x92, InLen = 64, OutLen = 64, Allowed = Only(Q(4, 0, 0, 0x1A)), Talk = Iqunix };
                case "sum1ak": return new Proto { Kind = keyboard, MinSeconds = KeyboardSeconds, Page = 0xFF1C, Usage = 0x92, InLen = 64, OutLen = 64, Allowed = Only(SumAsk), Talk = Sum1A };
                case "semico": return new Proto { Kind = keyboard, MinSeconds = KeyboardSeconds, Mi = 0, Page = 0xFF02, Usage = 2, InLen = 65, OutLen = 65, Allowed = Only(SemicoAsk), Talk = Semico };
                case "semicom": return new Proto { Kind = mouse, Mi = 0, Page = 0xFF02, Usage = 2, InLen = 65, OutLen = 65, Allowed = Only(SemicoAsk), Talk = Semico };
                case "ff60": return Ff60(pid);
            }
            return null;
        }

        // ================================================================ SteelSeries
        static Reading Gen2(Ask ask, bool cable)
        {
            int cmd = cable ? 0x92 : 0xD2;
            bool gone = false;
            Func<byte[], bool> match = delegate (byte[] r)
            {
                if (!Len(r, 3)) return false;
                if (r[0] == 0x40 && r[1] == 0xFF) { gone = true; return false; }
                return r[0] == cmd && r[1] <= 2 && (r[2] <= 100 || r[2] == 0xFF);
            };
            var b = ask(Q(0, cmd), match, 300) ?? (gone ? null : ask(Q(0, cmd), match, 300));
            if (b == null) return gone ? Gone() : null;
            if (b[2] == 0xFF) return new Reading { Charging = b[1] != 0 };   // not measured yet
            return b[1] == 0 && b[2] == 0 ? Gone() : Lvl(b[2], b[1] != 0);
        }

        static readonly byte[] NovaAsk = { 0, 0xB0 };
        static Reading GameBuds(Ask ask)
        {
            var b = ask(NovaAsk, r => Len(r, 7) && r[0] == 0xB0 && r[5] <= 100 && r[6] <= 100, 1000);
            if (b == null) return null;
            bool left = b[3] == 3, right = b[4] == 3;   // 3: out of the case
            if (!left && !right) return Gone();
            int l = left && right ? Math.Min(b[5], b[6]) : left ? b[5] : b[6];
            return l == 0 ? new Reading() : Lvl(l, false);
        }

        static readonly byte[] EliteAsk = { 1, 0xB0 };
        static Reading Elite(Ask ask, bool omni)
        {
            var b = ask(EliteAsk, r => Len(r, 16) && r[0] == 1 && r[1] == 0xB0 && r[6] <= 100, 1000);
            if (b == null) return null;
            if (omni ? b[15] == 1 || b[14] != 8 : b[14] == 1) return Gone();
            return b[6] == 0 ? new Reading { Charging = b[15] == 2 } : Lvl(omni && b[6] == 99 ? 100 : b[6], b[15] == 2);
        }

        // replies do not name their question: the second one is only asked after the first was answered
        static Reading ArctisPro(Ask ask)
        {
            var s = ask(Q(0, 0x41, 0xAA), r => Len(r, 1) && (r[0] == 2 || r[0] == 4), 1000);
            if (s == null) return null;
            if (s[0] == 2) return Gone();
            var b = ask(Q(0, 0x40, 0xAA), r => Len(r, 1) && r[0] <= 4, 1000);
            return b == null ? null : Lvl(b[0] * 25, false);
        }

        // ================================================================ HyperX
        static Reading Hx66(Ask ask)
        {
            Func<int, Func<byte[], bool>> m = cmd => r => Len(r, 5) && r[0] == 0x66 && r[1] == cmd;
            var link = ask(Q(0x66, 0x82), m(0x82), 800);
            if (link == null) return null;
            if (link[2] == 0) return Gone();
            var b = ask(Q(0x66, 0x89), r => m(0x89)(r) && r[4] >= 1 && r[4] <= 100, 800);
            if (b == null) return new Reading();
            var c = ask(Q(0x66, 0x8A), m(0x8A), 800);
            return Lvl(b[4], c != null && c[2] == 1);
        }

        static Reading Hx06(Ask ask)
        {
            var b = ask(Q(6, 0xFF, 0xBB, 2), r => Len(r, 8) && r[0] == 6 && r[2] == 0xBB && r[3] == 2 && r[7] >= 1 && r[7] <= 100, 1000);
            if (b == null) return null;
            var c = ask(Q(6, 0xFF, 0xBB, 3), r => Len(r, 5) && r[0] == 6 && r[2] == 0xBB && r[3] == 3, 1000);
            return Lvl(b[7], c != null && c[4] == 1);
        }

        static byte[] Hx0CAsk(int what) { return Q(0x0C, 2, 3, 1, 0, what); }
        static Reading Hx0C(Ask ask)
        {
            Func<int, Func<byte[], bool>> m = what => r => Len(r, 7) && r[0] == 0x0C && r[5] == what;
            var link = ask(Hx0CAsk(2), m(2), 1000);
            if (link == null) return null;
            if (link[6] != 2) return Gone();
            var b = ask(Hx0CAsk(6), m(6), 1000);
            if (b == null || b[6] < 1 || b[6] > 100) return new Reading();
            var c = ask(Hx0CAsk(0x48), m(0x48), 1000);
            return Lvl(b[6], c != null && (c[6] == 1 || c[6] == 2));
        }

        static Reading Hx21(Ask ask)
        {
            var b = ask(Q(0x21, 0xFF, 5), r => Len(r, 5) && r[0] == 0x21 && ((r[3] << 8) | r[4]) >= 3000 && ((r[3] << 8) | r[4]) <= 4500, 1000);
            if (b == null) return null;
            int mv = (b[3] << 8) | b[4];
            return mv > 4107 ? new Reading { Charging = true } : Lvl(Brands.CloudFlightPercent(mv), false);
        }

        // right after the mouse links up the receiver says about 40%, whatever the battery: not believed for 6 seconds
        static readonly Dictionary<ushort, DateTime> hxLinked = new Dictionary<ushort, DateTime>();
        static Reading Hx50(Ask ask, ushort pid, bool cable)
        {
            var link = ask(Q(0x52, 1), r => Len(r, 3) && r[0] == 0x53 && r[1] == 1, 1000);
            if (link != null && link[2] == 0) { hxLinked.Remove(pid); return Gone(); }
            byte[] b = null;
            for (int i = 0; i < 4; i++)
            {
                b = ask(Q(0x50, 2), r => Len(r, 4) && (r[0] == 0xFF || (r[0] == 0x51 && r[1] == 2 && r[2] <= 100)), 1000);
                if (b == null || b[0] == 0x51) break;
                b = null; ask(null, null, 30);   // FF: the mouse is waking up
            }
            if (b == null) return link != null ? new Reading() : null;
            DateTime at;
            if (!hxLinked.TryGetValue(pid, out at)) hxLinked[pid] = at = DateTime.UtcNow;
            if (b[2] == 0 || (!cable && b[2] >= 38 && b[2] <= 42 && DateTime.UtcNow < at.AddSeconds(6))) return new Reading();
            return Lvl(b[2], b[3] == 1 || b[3] == 2);
        }

        static Reading Hx51(Ask ask, bool dart)
        {
            // the Dart also sends 51 00 02 EC 05, which holds no level
            var b = ask(Q(0, 0x51), r => Len(r, 6) && r[0] == 0x51 && (!dart || (r[1] == 0 && r[2] == 0 && r[3] == 3)) && r[4] >= 1 && r[4] <= 100, 1000);
            return b == null ? null : Lvl(b[4], !dart && (b[5] == 1 || b[5] == 2));
        }

        // ================================================================ Corsair "Bragi": reads one property of the device at a target.
        // 08 is the receiver itself, 09-0F the devices behind it. Three ways to frame it; the first one answered is used.
        // Replies do not name the property, so the exchange ends at the first silence. One row per receiver: the first device linked.
        static byte[] BragiAsk(int form, int target, int prop) { return form == 0 ? Q(2, target, 2, prop) : form == 1 ? Q(0, 2, target, 2, prop) : Q(0, target, 2, prop); }
        static bool BragiAllowed(byte[] q)
        {
            foreach (int prop in new[] { 0x0F, 0x10, 0x12, 0x36 })
                for (int t = 8; t < 16; t++)
                    for (int form = 0; form < 3; form++) if (Same(q, BragiAsk(form, t, prop))) return true;
            return false;
        }
        const long Silent = -1, NoSuch = -2;
        static long BragiGet(Ask ask, int form, int target, int prop)
        {
            int o = form == 2 ? 0 : 1;   // plain frames have no byte before the source
            var r = ask(BragiAsk(form, target, prop), x => Len(x, o + 7) && x[o] == (target & 7) && x[o + 1] == 2, 300);
            return r == null ? Silent : r[o + 2] != 0 ? NoSuch : BitConverter.ToUInt32(r, o + 3);
        }
        static Reading Bragi(Ask ask, bool headset, bool cable)
        {
            long linked = Silent; int form = 0;
            for (; form < 3; form++) { linked = BragiGet(ask, form, 8, 0x36); if (linked != Silent) break; }
            if (linked == Silent) return null;
            var targets = new List<int>();
            if (cable) targets.Add(8);   // on its cable the device answers for itself
            for (int i = 1; i < 8; i++) if (linked > 0 ? (linked >> i & 1) != 0 : i <= 3) targets.Add(8 | i);
            if (!cable) targets.Add(8);
            foreach (int t in targets)
            {
                long v = BragiGet(ask, form, t, 0x0F);
                if (v == 0 || v > 1000) v = BragiGet(ask, form, t, 0x0F);
                if (v == Silent) return linked == 0 ? Gone() : null;
                if (v <= 0 || v > 1000) continue;
                long c = BragiGet(ask, form, t, 0x10), model = c == Silent ? Silent : BragiGet(ask, form, t, 0x12);
                var r = Lvl((int)(v + 5) / 10, c == 1 || c == 3);
                r.Kind = headset || (model > 0 && ((model >> 8 & 0xFF) == 0x0A || (model >> 8 & 0xFF) == 0x2A)) ? DeviceKind.Headset : DeviceKind.Mouse;
                return r;
            }
            return linked == 0 ? Gone() : null;
        }

        // ================================================================ ASUS ROG: <id> 12 01 asks a keyboard, <id> 12 07 a mouse.
        // Report ID 0 talks to the device or its own receiver; 2 and 3 are the channels of a receiver for both.
        // `level` is the offset in the Windows buffer. FF AA: asleep, off or nothing paired.
        static Proto Asus(ushort pid, DeviceKind kind, int mi, int id, int level, bool quarters)
        {
            bool keys = kind == DeviceKind.Keyboard;
            var q = Q(id, 0x12, keys ? 1 : 7);
            int o = id == 0 ? -1 : 0;   // report ID 0 was removed from the reply
            return new Proto { Echoes = true, Kind = kind, Mi = mi, Vendor = true, MinLen = 12, MinSeconds = keys ? KeyboardSeconds : 0, ColTag = id == 0 ? null : "col0" + id, Allowed = Only(q), Talk = delegate (Ask ask)
            {
                bool away = false;
                var b = ask(q, delegate (byte[] r)
                {
                    if (!Len(r, 12) || (id != 0 && r[0] != id)) return false;
                    if (r[1 + o] == 0xFF && r[2 + o] == 0xAA) away = true;
                    return r[1 + o] == 0x12 && r[2 + o] == q[2] && r[level + o] <= (quarters ? 4 : 100);
                }, 500);
                if (b == null) return away && IsProven(Id(0x0B05, pid)) ? Gone() : null;   // an empty receiver says the same: not an answer yet
                int l = b[level + o] * (quarters ? 25 : 1);
                bool charging = keys ? b[9 + o] == 1 : b[10 + o] != 0;
                return l == 0 ? new Reading { Charging = charging } : Lvl(l, charging);
            } };
        }

        static byte[] AsusCc(Ask ask, int what, ref bool away)
        {
            bool gone = false;
            var b = ask(Q(0xCC, 0x12, what), delegate (byte[] r)
            {
                if (!Len(r, 8) || r[0] != 0xCC) return false;
                if ((r[1] == 0xFF && r[2] == 0xAA) || (r[1] == 0x12 && r[2] == what && r[5] == 0xFF && r[6] == 0xAA)) { gone = true; return false; }
                return r[1] == 0x12 && r[2] == what;
            }, 1200);
            away |= gone;
            return b;
        }
        static Reading AsusHeadset(Ask ask, ushort pid)
        {
            bool away = false;
            var b = AsusCc(ask, 7, ref away);
            if (b == null) return away && IsProven(Id(0x0B05, pid)) ? Gone() : null;
            if (b[6] < 1 || b[6] > 100) return null;   // FE: unknown
            var c = AsusCc(ask, 8, ref away);
            return Lvl(b[6], c != null && c[5] == 1);
        }
        static Reading AsusBuds(Ask ask)
        {
            bool away = false;
            var b = AsusCc(ask, 0x12, ref away);
            if (b == null || b[5] > 100 || b[6] > 100 || (b[5] | b[6]) == 0) return null;
            return Lvl(b[5] == 0 ? b[6] : b[6] == 0 ? b[5] : Math.Min(b[5], b[6]), false);
        }

        // ================================================================ Keychron, Machenike and others on Telink
        static byte[] LaunchAsk(int cmd) { var q = new byte[65]; q[1] = (byte)cmd; q[3] = 0x81; q[4] = 1; q[64] = LauncherSum(q, 1); return q; }
        static Reading Keychron4K(Ask ask)
        {
            Func<int, Func<byte[], bool>> m = cmd => r => Len(r, 64) && r[0] == cmd && r[3] == 1 && r[2] != 0x81;   // 81 there: our own question
            var a = ask(LaunchAsk(1), m(1), 600);
            if (a != null && a[6] == 0x34 && a[7] == 0x34) return a[11] < 1 || a[11] > 100 ? null : Lvl(a[11], a[10] != 0);
            if (a == null || (a[6] == 0x2D && a[7] == 0x36)) return null;   // that one is the 8K layout
            var b = ask(LaunchAsk(0x41), r => m(0x41)(r) && r[6] >= 1 && r[6] <= 100, 600);
            return b == null ? null : Lvl(b[6], b[5] != 0);
        }

        static Reading KeychronC1(Ask ask, bool cable)
        {
            if (!cable)
            {
                var s = ask(Q(0xB5, 3), r => Len(r, 18) && (r[0] == 0xB5 || r[0] == 0xB6) && r[1] == 3 && (r[3] | r[4] | r[8] | r[9] | r[13] | r[14]) != 0, 600);
                if (s == null) return null;
                if (s[7] != 1 && s[12] != 1 && s[17] != 1) return Gone();   // three slots of maker, model, linked
            }
            var b = ask(Q(0xB3, 6), r => Len(r, 21) && (r[0] == 0xB3 || r[0] == 0xB4) && r[1] == 6 && (r[20] & 0x7F) >= 1 && (r[20] & 0x7F) <= 100, 600);
            return b == null ? null : Lvl(b[20] & 0x7F, (b[20] & 0x80) != 0);
        }

        static Reading Telink(Ask ask, int vid, bool cable)
        {
            var b = ask(Q(0x51, 6), r => Len(r, 13) && r[0] == 0x51 && r[1] == 6 && r[2] == 1 && (r[4] | r[5] << 8) == vid && r[11] <= 100, 250);
            if (b == null) return null;
            if (!cable && (b[10] & 8) == 0) return Gone();   // the receiver goes on repeating the last level
            return Lvl(b[11], b[12] == 1);
        }

        // ================================================================ headsets
        static byte[] JabraAsk(byte to, byte seq) { return Q(5, to, 0, seq, 0x46, 0x12, 2); }
        static bool JabraAllowed(byte[] q) { return Len(q, 7) && (q[1] == 4 || q[1] == 8) && Same(q, JabraAsk(q[1], q[3])); }
        static Reading Jabra(Ask ask, byte first)
        {
            foreach (byte to in new[] { first, (byte)(12 - first) })   // 4: behind a Link receiver, 8: the headset itself
            {
                byte seq = (byte)(1 + System.Threading.Interlocked.Increment(ref turn) % 200), dst = to;
                var b = ask(JabraAsk(dst, seq), r => Len(r, 9) && r[0] == 5 && r[1] == 0 && r[2] == dst && r[3] == seq && (r[4] & 0xC0) == 0xC0
                                                 && ((r[5] == 0x12 && r[6] == 2 && r[8] <= 100) || r[5] == 0xFE), 700);
                if (b == null) continue;
                if (b[5] == 0x12) return b[8] == 0 ? new Reading() : Lvl(b[8], (b[7] & 1) != 0);
                if (b[6] == 0xF3) return Gone();   // refused: headset offline
            }
            return null;
        }

        // nothing is sent to these: the two reports are just read
        static Proto JblRead(ushort pid)
        {
            var p = new Proto { Kind = DeviceKind.Headset, Mi = pid == 0x206B ? 3 : 5, FeatLen = 2, ReadOnly = true, GetFeature = true, GetAfter = 0, Allowed = Only(Q(0x68), Q(0x49)), Talk = Jbl };
            if (pid == 0x206B || pid == 0x2115) { p.Exact = true; p.Page = 1; }
            if (pid == 0x2069) { p.Page = 0xFF13; p.Usage = 1; }
            if (pid == 0x203E) { p.Page = 0xFF00; p.Usage = 1; }
            return p;
        }
        static Reading Jbl(Ask ask)
        {
            var link = ask(Q(0x68), r => Len(r, 2) && r[0] == 0x68, 300);
            if (link == null) return null;
            if (link[1] != 1) return Gone();
            var b = ask(Q(0x49), r => Len(r, 2) && r[0] == 0x49 && r[1] >= 1 && r[1] <= 100, 300);
            return b == null ? new Reading() : Lvl(b[1], false);
        }

        static readonly byte[] JblAsk = { 0x88, 0, 0xDD, 1, 0, 1, 0, 2, 0, 0x0D, 0 };
        static Reading JblV3(Ask ask)
        {
            var b = ask(JblAsk, r => Len(r, 16) && r[0] == 0x86 && r[2] == 0xDD && r[3] == 1 && r[5] == 1 && (r[10] & 0x80) == 0 && r[11] == 0x0D && r[12] == 0
                                   && (r[13] | r[14]) != 0 && (r[15] & 0x7F) >= 1 && (r[15] & 0x7F) <= 100, 800);
            return b == null ? null : Lvl(b[15] & 0x7F, (b[15] & 0x80) != 0);
        }

        static Reading Blk(Ask ask)
        {
            Func<byte[], bool> m = r => Len(r, 4) && r[0] == 0x55 && (r[1] == 0x0A || (r[1] == 0x65 && (r[3] == 0x1A || (r[3] >= 2 && r[3] <= 4 && r[2] >= 1 && r[2] <= 100))));
            var b = ask(Q(0x55, 0x65, 1), m, 1000) ?? ask(Q(0x55, 0x65, 1), m, 1000);
            if (b == null) return null;
            return b[1] == 0x0A || b[3] == 0x1A ? Gone() : Lvl(b[3] == 4 ? 100 : b[2], b[3] != 2);
        }

        static Reading Hecate(Ask ask, bool cable)
        {
            int id = cable ? 0xE0 : 0xD0;
            var b = ask(Q(id, 0x35, 0xBB, 1), r => Len(r, 8) && r[0] == id && r[1] == 0x35 && r[2] == 0xBB && r[3] == (cable ? 7 : 0x0A) && r[6] >= 1 && r[6] <= 100, 800);
            return b == null ? null : Lvl(b[6], b[7] != 0);
        }

        static Reading Fractal(Ask ask, bool cable)
        {
            if (!cable)
            {
                var link = ask(Q(2, 0x11, 0x21), r => Len(r, 5) && r[0] == 2 && r[1] == 0x11 && r[2] == 0x21, 1000);
                if (link == null) return null;
                if (link[4] != 1) return Gone();
            }
            var b = ask(Q(2, 0xF1, 0x21), r => Len(r, 24) && r[0] == 2 && r[1] == 0xF1 && r[2] == 0x21 && r[15] >= 1 && r[15] <= 100, 1000);
            return b == null ? null : Lvl(b[15], b[23] == 1);
        }

        // ================================================================ controllers
        static readonly byte[] BitdoInfo = { 0x81, 4, 0, 1 }, BitdoLink = { 0x81, 4, 0x20, 1 }, BitdoBattery = { 0x81, 4, 0x21, 1, 0, 0, 6 };
        static Reading Bitdo(Ask ask)
        {
            Func<int, Func<byte[], bool>> m = what => r => Len(r, 24) && r[0] == 2 && r[1] == 4 && r[4] == what && r[5] == 1;
            var info = ask(BitdoInfo, m(0), 300);
            if (info == null) return null;
            int model = info[22] | info[23] << 8;
            bool cable = model != 0x6013 && model != 0x3109;   // those two are the receivers
            if (!cable)
            {
                var link = ask(BitdoLink, m(0x20), 300);
                if (link != null && link[18] == 0) return Gone();
            }
            var b = ask(BitdoBattery, r => m(0x21)(r) && (r[18] & 0x7F) >= 1 && (r[18] & 0x7F) <= 100, 300);
            return b == null ? new Reading() : Lvl(b[18] & 0x7F, cable || (b[18] & 0x80) != 0);
        }

        static Reading GameSirInfo(Ask ask, bool chargeBit)
        {
            // the receiver's address (1-5) is never all zeros: that would be our own question
            var b = ask(Q(0, 1, 1), r => Len(r, 19) && r[0] == 1 && (r[2] | r[3] | r[4] | r[5]) != 0, 800);
            if (b == null) return null;
            int v = b[18];
            if (!chargeBit && v == 0xFF) return new Reading { Charging = true };
            int l = chargeBit ? v & 0x7F : v;
            return l < 1 || l > 100 ? new Reading() : Lvl(l, chargeBit && (v & 0x80) != 0);
        }

        static Reading GameSirBase(Ask ask)
        {
            var b = ask(Q(0, 0x20, 0, 4, 0x24), r => Len(r, 23) && r[0] == 0x20 && r[1] == 0 && r[2] == 0x23 && r[21] >= 1 && r[21] <= 100, 800);
            return b == null ? null : Lvl(b[21], b[22] == 1);
        }

        static Reading GameSirSap(Ask ask)
        {
            var b = ask(Q(7, 3, 0x0A, 1), r => Len(r, 15) && r[0] == 6 && r[1] >= 0x0E && r[2] == 0x0A && r[3] == 1, 900);
            if (b == null) return null;
            return b[13] == 0xFF ? new Reading { Charging = true } : b[13] == 0 ? new Reading() : Lvl(b[13], false);
        }

        static Proto Flydigi(ushort pid)
        {
            byte id = (byte)(pid == 0x2501 ? 3 : 0);
            byte[] hello = Q(id, 0x5A, 0xA5, 7), state = Q(id, 0x5A, 0xA5, 1, 2);
            return new Proto { Kind = DeviceKind.Controller, Page = 0xFFA0, Usage = 1, MinLen = 12, Allowed = Only(hello, state), Talk = delegate (Ask ask)
            {
                // the reply's report ID is 0 (removed) or 4 (kept)
                Func<byte[], int> at = r => Len(r, 14) && r[0] == 0x5A && r[1] == 0xA5 ? 0 : Len(r, 14) && r[1] == 0x5A && r[2] == 0xA5 ? 1 : -1;
                ask(hello, r => at(r) >= 0 && r[at(r) + 2] == 7, 800);   // older ones stay silent here
                var b = ask(state, r => at(r) >= 0 && r[at(r) + 2] == 1 && r[at(r) + 5] != 0, 800);
                if (b == null) return null;
                int v = b[at(b) + 11], step = v & 15, how = v >> 4, per = pid == 0x2502 ? 10 : 20;
                if (how == 2) return Lvl(100, true);
                return how > 2 || step * per > 100 ? null : step == 0 ? new Reading { Charging = how == 1 } : Lvl(step * per, how == 1);
            } };
        }

        static Reading Mojhon(Ask ask)
        {
            var b = ask(Q(0, 0xA5, 4, 4, 0xAD), delegate (byte[] r)
            {
                if (!Len(r, 6) || r[0] != 0xA5 || r[1] < 5 || r[1] > r.Length || r[2] != 4 || r[3] < 1 || r[3] > 100) return false;
                int sum = 0;
                for (int i = 0; i < r[1] - 1; i++) sum += r[i];
                return (byte)sum == r[r[1] - 1];
            }, 800);
            return b == null ? null : Lvl(b[3], b[1] > 5 && b[4] == 1);
        }

        // ================================================================ EVision: 04 <number, echoed> 1A <0 keyboard, 2 mouse>
        static bool EvAllowed(byte[] q, byte what) { return Len(q, 5) && Same(q, Q(4, q[1], q[2], 0x1A, what)); }
        static Reading Evision(Ask ask, byte what)
        {
            for (int i = 0; i < 2; i++)
            {
                int n = 1 + (System.Threading.Interlocked.Increment(ref turn) & 0x3FFF);
                var q = Q(4, n & 0xFF, n >> 8, 0x1A, what);
                var b = ask(q, r => Len(r, 10) && r[0] == 4 && r[1] == q[1] && r[2] == q[2] && r[3] == 0x1A && r[5] == 0 && r[6] == 0 && r[8] >= 1 && r[8] <= 100 && r[9] <= 2, 700);
                if (b != null) return Lvl(b[8], b[9] != 0);
            }
            return null;
        }

        static Reading Iqunix(Ask ask)
        {
            var b = ask(Q(4, 0, 0, 0x1A), r => Len(r, 10) && r[0] == 4 && r[3] == 0x1A && r[7] == 1 && r[8] >= 1 && r[8] <= 100, 1000);
            return b == null ? null : Lvl(b[8], false);
        }

        // the same question with a checksum where EVision has a number (CHERRY keyboards, Akko V9 mice)
        static readonly byte[] SumAsk = { 4, 0x72, 0, 0x1A, 3, 0, 0, 0x55 };
        static Reading Sum1A(Ask ask)
        {
            Func<byte[], bool> m = r => Len(r, 10) && r[0] == 4 && r[3] == 0x1A && r[8] >= 1 && r[8] <= 100;
            var b = ask(SumAsk, m, 400) ?? ask(SumAsk, m, 400);
            return b == null ? null : Lvl(b[8], b[9] != 0);
        }

        // ================================================================ keyboards on SONiX receivers: 20 01, 8-bit sum in byte 32
        static Proto Ff60(ushort pid)
        {
            var q = new byte[33]; q[1] = 0x20; q[2] = 1; q[32] = 0x21;
            bool wide = pid == 0xFEF9 || pid == 0xFEFA;
            int mi = pid == 0x024F || pid == 0xFDFD || pid == 0xFEFD || wide ? 3 : pid == 0xE411 ? 1 : pid == 0xE489 ? 2 : -1;
            // 05AC:024F is a number Apple also uses: the page, usage and lengths have to match too
            return new Proto { Kind = DeviceKind.Keyboard, MinSeconds = KeyboardSeconds, Mi = mi, Page = 0xFF60, Usage = 0x61, InLen = (ushort)(wide ? 65 : 33), OutLen = (ushort)(wide ? 65 : 33),
                Allowed = Only(q), Talk = delegate (Ask ask)
            {
                // plain VIA keyboards send the question back: level 0 is not an answer
                Func<byte[], bool> m = r => Len(r, 4) && r[0] == 0x20 && r[1] == 1 && r[2] == 0 && r[3] >= 1 && r[3] <= 100;
                var b = ask(q, m, 500) ?? ask(q, m, 500);
                return b == null ? null : Lvl(b[3], false);
            } };
        }

        static readonly byte[] SemicoAsk = { 0, 0xAA, 0x55, 0xCC, 0x33, 0x0E };
        static Reading Semico(Ask ask)
        {
            var b = ask(SemicoAsk, r => Len(r, 7) && r[0] == 0xAA && r[1] == 0x55 && r[2] == 0xCC && r[3] == 0x33 && r[4] == 0x0E && r[5] <= 100 && r[6] <= 3 && (r[5] | r[6]) != 0, 600);
            if (b == null) return null;
            return b[6] == 0 ? Gone() : b[5] == 0 ? new Reading() : Lvl(b[5], false);
        }

        // ================================================================ mice
        static Reading NearLink(Ask ask)
        {
            var b = ask(Q(0xA0, 2), r => Len(r, 23) && r[0] == 0xA1 && r[1] == 2 && r[20] == 2 && r[21] == 0x25 && r[22] >= 1 && r[22] <= 100, 1000);
            return b == null ? null : Lvl(b[22], false);
        }

        static readonly byte[] YjxAsk = { 0, 0x55, 0x30, 0xA5, 0x0B, 0x2E, 1, 1, 1 };
        static Reading Yjx(Ask ask)
        {
            var b = ask(YjxAsk, r => Len(r, 10) && r[0] == 0xAA && r[1] == 0x30 && r[8] >= 1 && r[8] <= 100, 1000);
            return b == null ? null : Lvl(b[8], b[9] == 1);
        }

        static Reading Sino(Ask ask)
        {
            var link = ask(Q(5, 0x80), r => Len(r, 4) && r[0] == 5 && r[1] == 0x80, 200);
            if (link == null || link[2] != 1) return null;   // 0 is also our own question read back
            var b = ask(Q(5, 0x90), r => Len(r, 4) && r[0] == 5 && r[1] == 0x90 && r[2] == 0x11 && r[3] >= 1 && r[3] <= 100, 200);
            return b == null ? new Reading() : Lvl(b[3], false);
        }

        static byte[] BeiAsk(int seq, int cmd, int sub) { return Q(3, 0x50 + seq + cmd + sub, 0x50, 0, seq, cmd, sub); }
        static Reading Bei(Ask ask, byte seq, bool link)
        {
            Func<byte[], bool> m = r => Len(r, 8) && r[0] == 3 && r[1] == 0x50 && r[2] == 0 && r[3] != 0 && r[4] == seq;
            byte[] l = null;
            if (link)
            {
                l = ask(BeiAsk(seq, 0x47, 0), m, 400);
                if (l == null) return null;
                if (l[6] != 1) return Gone();
            }
            // read too early, the previous reply comes back
            var b = ask(BeiAsk(seq, 0x4F, 0x81), r => m(r) && (l == null || !Same(r, l)) && (seq == 0 || r[5] == 1) && (r[6] & 0x7F) >= 1 && (r[6] & 0x7F) <= 100, 500);
            return b == null ? null : Lvl(b[6] & 0x7F, (b[6] & 0x80) != 0);
        }

        static byte[] BoosterAsk(int seq) { return Q(6, 0, 0, 0x81, seq, 0, 0, 0, 3); }
        static bool BoosterAllowed(byte[] q) { return Len(q, 9) && Same(q, BoosterAsk(q[4])); }
        static Reading Booster(Ask ask, bool cable)
        {
            for (int i = 0; i < 3; i++)
            {
                byte seq = (byte)(1 + System.Threading.Interlocked.Increment(ref turn) % 200);
                var b = ask(BoosterAsk(seq), r => Len(r, 11) && r[0] == 6 && r[2] == 0 && r[3] == 0x81 && r[4] == seq && r[8] != 0 && (r[9] | r[10]) != 0, 200);
                if (b == null) continue;
                if (!cable && b[9] != 1) return Gone();
                return (b[10] & 0x7F) == 0 ? new Reading() : Lvl(b[10] & 0x7F, (b[10] & 0x80) != 0);
            }
            return null;
        }

        // MCHOSE: everything after the command travels inverted
        static byte[] InvAsk(byte id) { var q = new byte[65]; for (int i = 2; i < 65; i++) q[i] = 0xFF; q[0] = id; q[1] = 0xF9; return q; }
        // the maker's number of the paired mouse; another one means the reply is not in this format
        static bool PairedMaker(byte[] r) { int v = (r[2] | r[3] << 8) ^ 0xFFFF; return v == 0x3837 || v == 0x5253 || v == 0x41E4; }
        static Reading Inverted(Ask ask)
        {
            foreach (byte id in new byte[] { 0x12, 0x11 })
            {
                byte rid = id;
                var b = ask(InvAsk(rid), r => Len(r, 13) && r[0] == rid && r[1] == 0xF9 && PairedMaker(r) && (r[11] ^ 0xFF) >= 1 && (r[11] ^ 0xFF) <= 100, 300);
                if (b != null) return Lvl(b[11] ^ 0xFF, b[12] != 0xFF);
            }
            return null;
        }

        static Reading Xm2we(Ask ask)
        {
            Func<int, Func<byte[], bool>> m = cmd => delegate (byte[] r)
            {
                if (!Len(r, 17) || r[0] != 9 || r[1] != cmd) return false;
                int sum = 0;
                for (int i = 0; i < 17; i++) sum += r[i];
                return (sum & 0xFF) == 0x55;
            };
            var b = ask(CompxAsk(4), r => m(4)(r) && r[6] <= 100, 400);
            if (b == null) return null;
            if (b[7] == 1) return Lvl(b[6], true);
            var link = ask(CompxAsk(3), m(3), 400);
            return link == null || link[6] != 1 ? Gone() : Lvl(b[6], false);   // the receiver keeps the last level
        }

        static byte[] Nin(int cmd) { return Q(6, cmd, 0, 0, 1); }
        static Reading Ninjutso06(Ask ask, bool cable)
        {
            Func<int, Func<byte[], bool>> m = cmd => r => Len(r, 9) && r[0] == 6 && r[1] == cmd;
            if (!cable && ask(Nin(0x13), r => m(0x13)(r) && r[8] == 1, 200) == null) return null;
            var b = ask(Nin(0x12), r => m(0x12)(r) && r[8] >= 1 && r[8] <= 100, 200);
            if (b == null) return null;
            var c = ask(Nin(0x11), r => m(0x11)(r) && r[8] == 1, 200);
            return Lvl(b[8], c != null);
        }

        static Reading Cooler(Ask ask)
        {
            var b = ask(Q(0, 0x46, 0x81), r => Len(r, 12) && r[0] == 0x47 && r[1] == 0x81 && r[10] >= 1 && r[10] <= 100, 500);
            return b == null ? null : Lvl(b[10], b[11] != 0);
        }

        static Reading Crociris(Ask ask)
        {
            var b = ask(Q(0, 0xAA, 0x12), r => Len(r, 8) && r[0] == 0x55 && r[1] == 0x12 && r[2] >= 2 && r[4] <= 1 && r[5] <= 100, 1000);
            if (b == null) return null;
            return b[5] == 0 ? Gone() : Lvl(b[5], b[4] == 1);   // 0: the receiver answers for a mouse that is asleep
        }
    }
}
