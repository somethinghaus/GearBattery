// Battery history of one device: what was seen (spans), and the same reduced to one value per pixel column.
using System;
using System.Collections.Generic;

namespace GearBattery
{
    // The device was seen in use from From to To at this level. Level -1: in use, but its level was not known.
    struct Span { public DateTime From, To; public int Level; public bool Charging; }

    static class HistoryChart
    {
        const int Flicker = 10;                   // coarse devices flip between two neighbouring steps
        const double MaxGap = 4, Restart = 0.75;  // h without a note: longer than this and nobody was looking

        // recs in time order. live: the device is connected now. frozen: its level on the cable is an old one (Device.FrozenOnCable)
        internal static List<Span> Series(IEnumerable<History.Rec> recs, string dev, DateTime from, DateTime now, bool live, bool frozen)
        {
            var all = new List<Span>();
            bool any = false, on = false; History.Rec p = default(History.Rec); int level = 0;
            foreach (var r in recs)
            {
                if (r.Dev != dev || r.Level < 0 || r.Kind == 'S' || r.T > now) continue;
                int next = r.Level;
                if (any)
                {
                    double gap = (r.T - p.T).TotalHours;
                    bool seen = on && gap <= (r.Kind == 'I' ? Restart : MaxGap);
                    Add(all, p.T, seen ? r.T : p.T, level, p.Chg, frozen);
                    // a battery does not go up without a charge: a small rise that was watched is the sensor
                    if (seen && r.Kind != 'I' && !r.Chg && !p.Chg && r.Level > level && r.Level - level <= Flicker) next = level;
                }
                any = true; on = r.Kind != 'O'; p = r; level = next;
            }
            if (any) Add(all, p.T, on && live && (now - p.T).TotalHours <= MaxGap ? now : p.T, live ? p.Level : level, p.Chg, frozen);

            var cut = new List<Span>();
            foreach (var s in all)
            {
                if (s.To < from) continue;
                var c = s; if (c.From < from) c.From = from;
                cut.Add(c);
            }
            return cut;
        }

        static void Add(List<Span> to, DateTime a, DateTime b, int level, bool chg, bool frozen)
        {
            if (frozen && chg) level = -1;
            int n = to.Count - 1;
            if (n >= 0 && to[n].To == a && to[n].Level == level && to[n].Charging == chg) { var s = to[n]; s.To = b; to[n] = s; }
            else to.Add(new Span { From = a, To = b, Level = level, Charging = chg });
        }

        // one bar of the chart. Last -1: level not known then. Seen: in use at some point (otherwise the level before it is kept)
        internal struct Bar { public DateTime From, To; public int Low, High, Last; public bool Charging, Seen; }

        // edges: the start of each bar, and the end of the last one
        internal static Bar[] Bars(List<Span> spans, DateTime[] edges)
        {
            var bars = new Bar[edges.Length - 1];
            int first = -1, last = -1;
            for (int i = 0; i < bars.Length; i++)
            {
                var b = new Bar { From = edges[i], To = edges[i + 1], Low = -1, High = -1, Last = -1 };
                foreach (var s in spans)
                {
                    if (s.From >= b.To || s.To < b.From || (s.To == b.From && s.From < s.To)) continue;
                    b.Seen = true;
                    if (s.Charging) b.Charging = true;
                    if (s.Level < 0) continue;
                    b.Low = b.Low < 0 ? s.Level : Math.Min(b.Low, s.Level); b.High = Math.Max(b.High, s.Level); b.Last = s.Level;
                }
                if (b.Seen) { if (first < 0) first = i; last = i; }
                bars[i] = b;
            }
            int level = -1;
            for (int i = Math.Max(0, first); i <= last; i++)   // off in between: the battery stays where it was
            {
                if (bars[i].Seen) level = bars[i].Last;
                else bars[i].Low = bars[i].High = bars[i].Last = level;
            }
            return bars;
        }

        // 24 hours in groups of 6, 7 days in quarters, 30 days in groups of 10; the last bar holds now, or its day does
        internal static DateTime[] Edges(int range, DateTime now)
        {
            int n = range == 0 ? 24 : range == 1 ? 28 : 30;
            var from = range == 0 ? now.Date.AddHours(now.Hour - 23) : now.Date.AddDays(range == 1 ? -6 : -29);
            var e = new DateTime[n + 1];
            for (int i = 0; i <= n; i++) e[i] = from.AddHours(i * (range == 0 ? 1 : range == 1 ? 6 : 24));
            return e;
        }
    }
}
