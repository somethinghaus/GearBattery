// Popup, second view: the battery history of the device that was clicked.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace GearBattery
{
    // what the chart draws: computed when it opens, when the range changes and when data changes, never per frame
    class ChartData
    {
        public int Range, Alert;   // Alert: below this level a bar is orange
        public HistoryChart.Bar[] Bars;
        public int Hover = -1;     // the bar under the pointer
        public double Rise = 1;    // 0 to 1 while the bars grow
        public bool Empty { get { return !Array.Exists(Bars, b => b.Seen); } }
        public ChartData(List<Span> spans, int range, int alert, DateTime now) { Range = range; Alert = alert; Bars = HistoryChart.Bars(spans, HistoryChart.Edges(range, now)); }

        // the place of each bar, in whole pixels: groups with a wider gap between them, over the whole width
        public Rectangle[] Layout(Rectangle r, float k)
        {
            int n = Bars.Length, groups = Groups, bar = Math.Max(2, (int)((Range == 0 ? 8 : Range == 1 ? 7 : 6) * k)), gap = Math.Max(1, (int)Math.Round((Range == 1 ? 2 : 3) * k));
            while (gap > 1 && n * bar + (n - 1) * gap > r.Width + 1) gap--;
            double wide = (r.Width - n * bar - (n - groups) * gap) / (double)(groups - 1);
            var at = new Rectangle[n];
            for (int i = 0; i < n; i++)
            {
                int g = i / (n / groups);
                at[i] = new Rectangle(r.X + i * bar + (i - g) * gap + (int)Math.Round(g * wide), r.Y, bar, r.Height);
            }
            return at;
        }
        public int Groups { get { return Range == 0 ? 4 : Range == 1 ? 7 : 3; } }
    }

    partial class Popup
    {
        const int ChartH = 176, TabW = 62;
        const string BackKey = "\0back", TabKey = "\0tab", ChartKey = "\0chart";
        static int range = 1;     // 7 days; remembered while the app runs
        string open;              // the device whose history is on screen; null = the list
        ChartData chart;
        readonly Motion rise = new Motion(0);   // the bars grow when they appear

        public static int HistoryHeightDip { get { return Pad + Head + Gap + RowH + Gap + ChartH + Pad; } }
        static string RangeName(int i) { return i == 0 ? Strings.Hours24 : i == 1 ? Strings.Days7 : Strings.Days30; }

        static RectangleF BackRect(float k) { return new RectangleF((Pad - 9) * k, (Pad - 5) * k, 32 * k, 32 * k); }
        static RectangleF ChartRect(float k, int width) { return new RectangleF(Pad * k, (Pad + Head + Gap + RowH + Gap) * k, width - 2 * Pad * k, ChartH * k); }
        static RectangleF TabRect(float k, int i) { return new RectangleF((Pad + In + i * TabW) * k, (Pad + Head + Gap + RowH + Gap + In) * k, TabW * k, 24 * k); }
        // whole pixels, so the lines stay sharp
        static Rectangle PlotRect(float k, int width)
        {
            var c = ChartRect(k, width);
            int x = (int)Math.Round(c.X + In * k), y = (int)Math.Round(c.Y + (In + 24 + In) * k);
            return new Rectangle(x, y, (int)Math.Round(c.Right - In * k) - x, (int)Math.Round(92 * k));
        }

        void ShowHistory(string key)
        {
            string was = open; bool keys = focusKey != null;
            open = key;
            if (key == null) chart = null; else { chart = null; LoadChart(); Grow(); }
            focusKey = !keys ? null : key == null ? was : BackKey;
            pressKey = null;
            height.Go(Px(TargetDip()), 22, Motion.Now, animate);
            redraw = true;
            Kick();
            Hover(ItemAt(PointToClient(Cursor.Position)));
            AccessibilityNotifyClients(AccessibleEvents.Reorder, -1);
            if (focusKey != null) AccessibilityNotifyClients(AccessibleEvents.Focus, IndexOf(focusKey));
        }

        int TargetDip() { return open != null ? HistoryHeightDip : HeightDip(rows.Count); }

        void LoadChart()
        {
            Device d = null;
            foreach (var x in mon.Devices) if (x.Key == open) d = x;
            var now = DateTime.Now;
            int hover = chart == null || chart.Range != range ? -1 : chart.Hover;
            chart = new ChartData(d == null ? new List<Span>() : mon.History.Series(d, HistoryChart.Edges(range, now)[0], now), range, d == null ? 0 : Risk.ThresholdFor(d), now) { Hover = hover };
        }

        void Grow() { double now = Motion.Now; rise.Go(0, 1, now, false); rise.Go(1, 14, now, animate); }

        void SetRange(int i)
        {
            if (i == range) return;
            range = i; LoadChart(); Grow(); redraw = true; Kick();
            AccessibilityNotifyClients(AccessibleEvents.Selection, IndexOf(TabKey + i));
        }

        void HoverChart(Point p)
        {
            if (chart == null) return;
            var r = PlotRect(k, Width); int at = -1; r.Inflate(0, Px(8));
            if (r.Contains(p))
            {
                r.Inflate(0, -Px(8)); int best = int.MaxValue; var bars = chart.Layout(r, k);   // the nearest bar: no need to hit it
                for (int i = 0; i < bars.Length; i++) { int far = Math.Abs(p.X - (bars[i].X + bars[i].Width / 2)); if (far < best) { best = far; at = i; } }
            }
            if (at == chart.Hover) return;
            chart.Hover = at; redraw = true; Kick();
        }

        // the chart in words: lowest and highest level seen
        internal static string SpokenChart(ChartData c)
        {
            int lo = 101, hi = -1;
            foreach (var x in c.Bars) if (x.Seen && x.Last >= 0) { lo = Math.Min(lo, x.Low); hi = Math.Max(hi, x.High); }
            return Strings.History + ", " + RangeName(c.Range) + ", " + (hi < 0 ? Strings.NoHistory : lo == hi ? hi + "%" : lo + "% \u2013 " + hi + "%");
        }

        // ---------------------------------------------------------------- drawing
        class Look { public double Hot, Press; public bool Focus; }
        static readonly Look Still = new Look();

        // Draws the whole view except the settings button. look: pointer and keyboard state of an item
        static void DrawHistory(Graphics g, float k, Theme th, Row row, ChartData c, int width, Func<string, Look> look)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(th.Bg);
            Func<float, float> P = d => d * k;

            // header: back and the title
            var back = BackRect(k); var l = look(BackKey);
            if (l.Hot > 0) using (var p = Round(back, P(4))) using (var b = new SolidBrush(Mix(th.Bg, th.Hover, l.Hot))) g.FillPath(b, p);
            if (l.Focus) Ring(g, back, P(4), P(2), th.Text);
            float cx = back.X + back.Width / 2, cy = back.Y + back.Height / 2, s = P((float)(5 - l.Press));
            using (var pen = new Pen(Mix(th.Text2, th.Text, l.Focus ? 1 : l.Hot), P(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLines(pen, new[] { new PointF(cx - P(1), cy - s), new PointF(cx - P(1) - s, cy), new PointF(cx - P(1), cy + s) });
                g.DrawLine(pen, cx - P(1) - s, cy, cx + P(7), cy);
            }
            using (var f = Fonts.Get(P(16), true))
                Txt.Draw(g, Strings.History, f, th.Text, th.Bg, (int)P(Pad + 31), (int)(P(Pad + 11) - Txt.Height(g, f) / 2f));

            bool chevron = row.Opens; row.Opens = false;
            DrawRow(g, P, th, row, new RectangleF(P(Pad), P(Pad + Head + Gap), width - 2 * P(Pad), P(RowH)));
            row.Opens = chevron;

            var card = ChartRect(k, width);
            using (var p = Round(card, P(8))) using (var b = new SolidBrush(th.Card)) g.FillPath(b, p);
            for (int i = 0; i < 3; i++)
            {
                var r = TabRect(k, i); r.Inflate(-P(1), 0); l = look(TabKey + i);
                bool on = i == c.Range;
                Color bg = on ? th.Track : Mix(th.Card, th.Hover, l.Hot);
                using (var p = Round(r, P(4))) using (var b = new SolidBrush(bg)) g.FillPath(b, p);
                if (l.Focus) Ring(g, r, P(4), P(2), th.Text);
                using (var f = Fonts.Get(P(12), on))
                    TextRenderer.DrawText(g, RangeName(i), f, Rectangle.Round(r), on ? th.Text : Mix(th.Text2, th.Text, l.Hot), bg, Middle);
            }
            DrawPlot(g, k, th, c, PlotRect(k, width), (int)(card.Right - P(In)));
        }

        const TextFormatFlags Middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

        static void DrawPlot(Graphics g, float k, Theme th, ChartData c, Rectangle r, int right)
        {
            // every bar is a small version of the level bar in the rows: a track, and the level in the same colours
            var at = c.Layout(r, k);
            bool pick = c.Hover >= 0 && c.Hover < at.Length && !c.Empty;
            Color track = Mix(th.Card, th.Track, 0.6), off = Mix(th.Card, th.Text2, th.Dark ? 0.42 : 0.45);
            for (int i = 0; i < at.Length; i++)
            {
                var b = c.Bars[i]; double dim = pick && i != c.Hover ? 0.55 : 0;
                bool blind = b.Charging && b.Last < 0;   // on its cable, and the level was not known
                Pill(g, at[i], k, blind ? Mix(track, th.Accent, 0.22 * (1 - dim)) : pick && i == c.Hover ? th.Track : track);
                if (b.Last < 0) continue;
                // from left to right, one just after the other
                double rise = Math.Max(0, Math.Min(1, c.Rise * 1.6 - 0.6 * i / at.Length));
                int h = Math.Max(at[i].Width, (int)Math.Round(r.Height * b.Last / 100.0 * rise));
                Color col = !b.Seen ? off : b.Charging ? th.Accent : b.Last < c.Alert ? th.Risk : th.Dark ? Mix(th.Card, th.Text, 0.88) : th.Text;
                Pill(g, new Rectangle(at[i].X, r.Bottom - h, at[i].Width, h), k, Mix(col, th.Card, dim));
            }

            using (var small = Fonts.Get(11 * k, false))
            {
                int ty = r.Bottom + (int)(8 * k);
                if (c.Empty)
                {
                    int hh = Txt.Height(g, small), tw = Math.Min(r.Width, Txt.Width(g, Strings.NoHistory, small) + (int)(24 * k));
                    var box = new Rectangle(r.X + (r.Width - tw) / 2, r.Y + (r.Height - hh) / 2 - (int)(6 * k), tw, hh + (int)(12 * k));
                    using (var b = new SolidBrush(th.Card)) g.FillRectangle(b, box);
                    TextRenderer.DrawText(g, Strings.NoHistory, small, box, th.Text2, th.Card, Middle);
                }
                if (pick)
                {
                    var b = c.Bars[c.Hover];
                    string when = c.Range == 0 ? Clock(b.From) + " \u2013 " + Clock(b.To) : c.Range == 1 ? Day(b.From) + ", " + Clock(b.From) + " \u2013 " + Clock(b.To) : Day(b.From);
                    int ww = Txt.Width(g, when, small), mid = at[c.Hover].X + at[c.Hover].Width / 2;
                    Txt.Draw(g, when, small, th.Text, th.Card, Math.Max(r.X, Math.Min(r.Right - ww, mid - ww / 2)), ty);
                    using (var f = Fonts.Latin(13 * k, true))
                    {
                        string v = b.Last < 0 ? "\u2014" : b.Low == b.High ? b.Last + "%" : b.Low + "\u2013" + b.High + "%";
                        int x = right - Txt.Width(g, v, f), y = (int)(r.Y - 25 * k - Txt.Height(g, f) / 2f);
                        Txt.Draw(g, v, f, b.Seen ? th.Text : th.Text2, th.Card, x, y);
                        if (b.Charging) DeviceGlyphs.DrawBolt(g, th.Accent, th.Card, new Rectangle((int)(x - 16 * k), (int)(r.Y - 33 * k), (int)(14 * k), (int)(16 * k)), 14 * k);
                    }
                }
                else
                {
                    int per = at.Length / c.Groups;   // a name under each group: its hour, its weekday or its first day
                    for (int i = 0; i < at.Length; i += per)
                    {
                        string t = c.Range == 0 ? Clock(c.Bars[i].From) : c.Range == 1 ? Weekday(c.Bars[i].From) : Day(c.Bars[i].From);
                        int left = at[i].X, wide = at[i + per - 1].Right - left;
                        Txt.Draw(g, t, small, c.Range == 1 && i == at.Length - per ? th.Text : th.Text2, th.Card, c.Range == 1 ? left + (wide - Txt.Width(g, t, small)) / 2 : left, ty);
                    }
                }
            }
        }

        static void Pill(Graphics g, Rectangle r, float k, Color c)
        {
            using (var p = Round(r, Math.Min(r.Width / 2f, 3 * k))) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        static string Weekday(DateTime t) { return t.ToString("ddd", Culture()).TrimEnd('.'); }
        static CultureInfo Culture() { try { return CultureInfo.CreateSpecificCulture(Lang.Active); } catch (ArgumentException) { return CultureInfo.CurrentCulture; } }

        static string Clock(DateTime t) { return t.ToString("t", CultureInfo.CurrentCulture); }

        // "20 Dec" the way the app's language writes it
        static string Day(DateTime t)
        {
            var c = Culture();
            string p = c.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM").Replace("'de' ", "").Replace("dd", "d");
            return t.ToString(p, c);
        }

        // for the preview and the language check
        public static Bitmap RenderHistory(float k, Theme th, Row row, List<Span> spans, int range, DateTime now, int hover)
        {
            int w = (int)(W * k);
            var bmp = new Bitmap(w, (int)(HistoryHeightDip * k), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                var c = new ChartData(spans, range, 20, now); c.Hover = hover < 0 ? -1 : hover * c.Bars.Length / 100;
                DrawHistory(g, k, th, row, c, w, x => Still);
                DrawGear(g, k, th, w, false);
            }
            return bmp;
        }
    }
}
