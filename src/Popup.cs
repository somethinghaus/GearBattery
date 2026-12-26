// Popup: opens above the taskbar when the icon is clicked, shows one row per connected device and
// closes (and frees itself) on focus loss, on Esc or on another click on the icon.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GearBattery
{
    partial class Popup : Form
    {
        // measurements in DIPs (scaled by the screen DPI)
        // spaces come from one golden scale, 8 13 21 34: Gap between cards, In inside them, Pad around them
        public const int W = 334, Pad = 21, Head = 27, RowH = 66, Gap = 8, In = 13, EmptyH = 55;
        const int Text0 = In + 40 + In;   // where the text of a row starts: after its icon

        readonly Monitor mon;
        Theme th;
        float k = 1f;
        List<Row> rows;
        // movement: how far in (0 to 1), height in px, level per device, pointer over / pressed per item
        readonly Motion shown = new Motion(0), height = new Motion(0), press = new Motion(0);
        readonly Dictionary<string, Motion> levels = new Dictionary<string, Motion>(), hot = new Dictionary<string, Motion>();
        bool animate = true, moving, done, atTop, redraw;
        int edge;                        // the side next to the taskbar: that one stays still
        string hoverKey, pressKey, focusKey;
        const string Gear = "\0gear";   // the settings button among the device keys
        public bool Leaving { get; private set; }
#if DEVTOOLS
        public int FramesDrawn; public bool FailNext; public string HistoryOf { get { return open; } }
        public double LevelShown(string key) { return levels[key].At(Motion.Now); }
#endif
        public static DateTime LastClosed;
        public static bool StayOpen;   // --open: does not close on focus loss (only to review the design)
        public static Action SettingsRequested;   // settings button in the header
        public static Action<string> ReportRequested;   // a "not supported yet" row was clicked (device key)

        Popup(Monitor m)
        {
            mon = m;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            Text = Strings.AppName;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80;          // WS_EX_TOOLWINDOW: kept out of Alt+Tab
                cp.ClassStyle |= 0x20000;    // CS_DROPSHADOW
                return cp;
            }
        }

        public static Popup Open(Monitor m, Point anchor)
        {
            var p = new Popup(m);
            p.Place(anchor);
            p.Show();
            p.Activate();
            Native.SetForegroundWindow(p.Handle);
            return p;
        }

        int Px(float dip) { return (int)Math.Round(dip * k); }

        public static int HeightDip(int rowCount)
        {
            return Pad + Head + Gap + (rowCount == 0 ? EmptyH : rowCount * RowH + (rowCount - 1) * Gap) + Pad;
        }

        void Place(Point anchor)
        {
            th = Theme.Current();
            BackColor = th.Bg;
            CreateHandle();
            try { k = Native.GetDpiForWindow(Handle) / 96f; } catch { k = 1f; }
            Native.RoundAndTint(Handle, th.Dark, th.Stroke);
            rows = Rows.Build(mon.Devices, mon.History.Estimate);

            Screen scr = Screen.FromPoint(anchor);
            Rectangle wa = scr.WorkingArea;
            int w = Px(W), h = Px(HeightDip(rows.Count)), m = Px(12);
            int x = Math.Max(wa.Left + m, Math.Min(anchor.X - w / 2, wa.Right - w - m));
            atTop = wa.Top > scr.Bounds.Top;   // taskbar at the top
            edge = atTop ? wa.Top + m : wa.Bottom - m;
            animate = Motion.Allowed;
            double now = Motion.Now;
            height.Go(h, 1, now, false);
            foreach (var row in rows) levels[row.Key] = new Motion(row.Level);
            Opacity = 0;
            SetBounds(x, atTop ? edge : edge - h, w, h);
            shown.Go(1, 30, now, animate);
            Step(now);
            Kick();
        }

        // ---------------------------------------------------------------- movement
        void Kick()
        {
            if (moving || done) return;
            moving = true;
            Frames.Run(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Frames.Message) { m.Result = (IntPtr)(Frame() ? 1 : 0); return; }
            base.WndProc(ref m);
        }

        bool Frame()
        {
            if (done) return false;
            try { return Draw(); }
            catch (Exception e)   // a popup that cannot move must not stay on top of everything: close it
            {
                App.Log("popup: " + e);
                moving = false; done = true; Close();
                return false;
            }
        }

        bool Draw()
        {
#if DEVTOOLS
            FramesDrawn++;
            if (FailNext) { FailNext = false; throw new InvalidOperationException("test"); }
#endif
            double now = Motion.Now;
            Step(now);
            if (Leaving && (shown.Settled(now) || shown.At(now) < 0.02)) { done = true; Close(); return false; }
            // sliding and fading are done by Windows with the picture it has: only draw when something inside changes
            bool slides = !shown.Settled(now), changes = !height.Settled(now) || !press.Settled(now) || (open != null && !rise.Settled(now));
            foreach (var m in levels.Values) changes |= !m.Settled(now);
            foreach (var m in hot.Values) changes |= !m.Settled(now);
            if (redraw || changes) { Invalidate(); Update(); }   // now, before asking for the next frame
            redraw = changes;   // and once more at the end, on the final values
            return moving = slides || changes;
        }

        // place, size and opacity of this moment
        void Step(double now)
        {
            double s = Math.Max(0, Math.Min(1, shown.At(now)));
            int h = (int)Math.Round(height.At(now)), slide = (int)Math.Round((1 - s) * 10 * k);
            int top = atTop ? edge - slide : edge - h + slide;
            if (top != Top || h != Height) SetBounds(Left, top, Width, h);
            if (Opacity != s) Opacity = s;
        }

        // leaves softly; called again halfway it turns around (Reopen)
        public void Dismiss()
        {
            if (Leaving || done) return;
            Leaving = true; LastClosed = DateTime.Now;
            shown.Go(0, 45, Motion.Now, animate);
            Kick();
        }

        public void Reopen()
        {
            if (!Leaving || done) return;
            Leaving = false;
            shown.Go(1, 30, Motion.Now, animate);
            Activate(); Native.SetForegroundWindow(Handle);
            Kick();
        }

        // data changed while the popup is open: levels and height glide to the new values
        public void Refresh2()
        {
            if (done) return;
            rows = Rows.Build(mon.Devices, mon.History.Estimate);
            double now = Motion.Now;
            foreach (var row in rows)
            {
                Motion m;
                if (levels.TryGetValue(row.Key, out m)) m.Go(row.Level, 14, now, animate && row.Level >= 0 && m.At(now) >= 0);
                else levels[row.Key] = new Motion(row.Level);
            }
            foreach (var key in new List<string>(levels.Keys)) if (!rows.Exists(x => x.Key == key)) levels.Remove(key);
            if (focusKey != null && IndexOf(focusKey) < 0) focusKey = null;
            if (open != null && !rows.Exists(x => x.Key == open)) ShowHistory(null);   // that device is gone
            else if (open != null) LoadChart();
            height.Go(Px(TargetDip()), 22, now, animate);
            redraw = true;
            Kick();
        }

        public void ThemeChanged()
        {
            th = Theme.Current(); BackColor = th.Bg;
            Native.RoundAndTint(Handle, th.Dark, th.Stroke);
            Invalidate();
        }

        // settings button: top right corner of the header
        static RectangleF GearRect(float k, int width) { return new RectangleF(width - (Pad + 25) * k, (Pad - 5) * k, 32 * k, 32 * k); }   // its drawing, not its hit area, ends at the margin

        // the row under a point, or null
        Row RowAt(Point p)
        {
            if (rows != null && open == null) for (int i = 0; i < rows.Count; i++) if (RowRect(i).Contains(p)) return rows[i];
            return null;
        }

        RectangleF RowRect(int i) { return new RectangleF(Pad * k, (Pad + Head + Gap + i * (RowH + Gap)) * k, Width - 2 * Pad * k, RowH * k); }

        // items in reading order: the rows, then the settings button; in the history: back, the device, the ranges, the chart
        List<string> Keys_()
        {
            var l = new List<string>();
            if (open == null) foreach (var r in rows) l.Add(r.Key);
            else { l.Add(BackKey); l.Add(open); for (int i = 0; i < 3; i++) l.Add(TabKey + i); l.Add(ChartKey); }
            l.Add(Gear);
            return l;
        }
        int Items { get { return Keys_().Count; } }
        string KeyAt(int i) { return Keys_()[i]; }
        int IndexOf(string key) { return Keys_().IndexOf(key); }
        bool Clickable(string key) { return key != null && key != open && key != ChartKey && IndexOf(key) >= 0; }

        RectangleF RectOf(string key)
        {
            if (key == Gear) return GearRect(k, Width);
            if (key == BackKey) return BackRect(k);
            if (key == ChartKey) return PlotRect(k, Width);
            if (key.StartsWith(TabKey, StringComparison.Ordinal)) return TabRect(k, key[TabKey.Length] - '0');
            return RowRect(open != null ? 0 : IndexOf(key));
        }

        string NameOf(string key)
        {
            if (key == Gear) return Strings.SettingsTitle;
            if (key == BackKey) return Strings.Back;
            if (key == ChartKey) return SpokenChart(chart);
            if (key.StartsWith(TabKey, StringComparison.Ordinal)) return RangeName(key[TabKey.Length] - '0');
            return Rows.Spoken(rows.Find(x => x.Key == key));
        }

        string ItemAt(Point p)   // only what answers to a click
        {
            foreach (var key in Keys_()) if (Clickable(key) && RectOf(key).Contains(p)) return key;
            return null;
        }

        void Hover(string key)
        {
            if (key == hoverKey) return;
            double now = Motion.Now; Motion m;
            if (hoverKey != null && hot.TryGetValue(hoverKey, out m)) m.Go(0, 28, now, animate);
            if (key != null)
            {
                if (!hot.TryGetValue(key, out m)) hot[key] = m = new Motion(0);
                m.Go(1, 40, now, animate);
            }
            hoverKey = key;
            Cursor = key != null ? Cursors.Hand : Cursors.Default;
            redraw = true;
            Kick();
        }

        void Press(string key)
        {
            if (key != null) pressKey = key;   // stays set while the item comes back up
            press.Go(key != null ? 1 : 0, 50, Motion.Now, animate);
            redraw = true;
            Kick();
        }

        void Do(string key)
        {
            if (Leaving || !Clickable(key)) return;
            if (key == BackKey) { ShowHistory(null); return; }
            if (key.StartsWith(TabKey, StringComparison.Ordinal)) { SetRange(key[TabKey.Length] - '0'); return; }
            if (key != Gear && !rows.Find(x => x.Key == key).Unsupported) { ShowHistory(key); return; }
            Dismiss();
            if (key == Gear) { if (SettingsRequested != null) SettingsRequested(); }
            else if (ReportRequested != null) ReportRequested(key);
        }

        protected override void OnMouseMove(MouseEventArgs e) { Hover(ItemAt(e.Location)); HoverChart(e.Location); base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover(null); HoverChart(new Point(-1, -1)); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            focusKey = null;
            string key = e.Button == MouseButtons.Left ? ItemAt(e.Location) : null;
            pressKey = null;
            if (key != null) Press(key); else Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            string key = ItemAt(e.Location), down = pressKey;
            Press(null);
            if (e.Button == MouseButtons.Left && key != null && key == down) Do(key);
            base.OnMouseUp(e);
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!StayOpen) Dismiss(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { if (open != null) ShowHistory(null); else Dismiss(); }
            base.OnKeyDown(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key) { return Use(key) || base.ProcessCmdKey(ref msg, key); }

        // keyboard: arrows or Tab walk through the rows and the settings button, Enter or Space opens
        internal bool Use(Keys key)
        {
            int i = focusKey == null ? -1 : IndexOf(focusKey), n = Items;
            switch (key)
            {
                case Keys.Down: case Keys.Tab: i = (i + 1) % n; break;
                case Keys.Up: case Keys.Shift | Keys.Tab: i = i <= 0 ? n - 1 : i - 1; break;
                case Keys.Home: i = 0; break;
                case Keys.End: i = n - 1; break;
                case Keys.Enter: case Keys.Space: if (focusKey == null) return false; Do(focusKey); return true;
                default: return false;
            }
            focusKey = KeyAt(i);
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.Focus, i);
            return true;
        }

        // ---------------------------------------------------------------- screen readers
        protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }

        class Spoken : ControlAccessibleObject
        {
            readonly Popup p;
            public Spoken(Popup p) : base(p) { this.p = p; }
            public override AccessibleRole Role { get { return AccessibleRole.List; } }
            public override int GetChildCount() { return p.Items; }
            public override AccessibleObject GetChild(int i) { return i >= 0 && i < p.Items ? new Item(p, i) : null; }
            public override AccessibleObject GetFocused() { return p.focusKey == null ? this : GetChild(p.IndexOf(p.focusKey)); }
            public override AccessibleObject HitTest(int x, int y)
            {
                for (int i = 0; i < p.Items; i++) { var c = GetChild(i); if (c.Bounds.Contains(x, y)) return c; }
                return base.HitTest(x, y);
            }
        }

        class Item : AccessibleObject
        {
            readonly Popup p; readonly string key;   // by key: rows move when devices come and go
            public Item(Popup p, int i) { this.p = p; key = p.KeyAt(i); }
            int At { get { return p.IndexOf(key); } }   // -1: that device is gone
            public override string Name { get { int i = At; return i < 0 ? "" : p.NameOf(key); } set { } }
            public override AccessibleRole Role { get { return key == ChartKey ? AccessibleRole.Chart : key.StartsWith(TabKey, StringComparison.Ordinal) ? AccessibleRole.RadioButton : p.Clickable(key) ? AccessibleRole.PushButton : AccessibleRole.ListItem; } }
            public override AccessibleStates State { get { return AccessibleStates.Focusable | (p.focusKey == key ? AccessibleStates.Focused : 0) | (key == TabKey + range ? AccessibleStates.Checked : 0); } }
            public override Rectangle Bounds { get { int i = At; return i < 0 ? Rectangle.Empty : p.RectangleToScreen(Rectangle.Round(p.RectOf(key))); } }
            public override AccessibleObject Parent { get { return p.AccessibilityObject; } }
            public override AccessibleObject Navigate(AccessibleNavigation to)
            {
                int i = At; if (i < 0) return null;
                if (to == AccessibleNavigation.Next || to == AccessibleNavigation.Down) return p.AccessibilityObject.GetChild(i + 1);
                if (to == AccessibleNavigation.Previous || to == AccessibleNavigation.Up) return p.AccessibilityObject.GetChild(i - 1);
                return null;
            }
            public override string DefaultAction { get { return p.Clickable(key) ? "Press" : null; } }
            public override void DoDefaultAction() { p.Do(key); }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (!Leaving) LastClosed = DateTime.Now;
            done = true;
            DeviceImages.Release();
            base.OnFormClosed(e);
            BeginInvoke(new Action(Dispose));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            double now = Motion.Now; Motion m;
            foreach (var row in rows)
            {
                row.Shown = levels.TryGetValue(row.Key, out m) ? m.At(now) : -1;
                row.Hot = HotAt(row.Key, now);
                row.Press = row.Key == pressKey ? press.At(now) : 0;
                row.Focus = row.Key == focusKey;
            }
            if (open != null) chart.Rise = rise.At(now);
            if (open != null)
                DrawHistory(e.Graphics, k, th, rows.Find(x => x.Key == open), chart, Width,
                    key => new Look { Hot = HotAt(key, now), Press = key == pressKey ? press.At(now) : 0, Focus = key == focusKey });
            else Draw(e.Graphics, k, th, rows, Width);
            DrawGear(e.Graphics, k, th, Width, HotAt(Gear, now), pressKey == Gear ? press.At(now) : 0, focusKey == Gear);
        }

        double HotAt(string key, double now) { Motion m; return hot.TryGetValue(key, out m) ? m.At(now) : 0; }

        static Color Mix(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        static void Ring(Graphics g, RectangleF r, float rad, float w, Color c)
        {
            r.Inflate(-w / 2, -w / 2);
            using (var p = Round(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        // ---------------------------------------------------------------- drawing (also used by the preview)
        public static void Draw(Graphics g, float k, Theme th, List<Row> rows, int width)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(th.Bg);
            Func<float, float> P = delegate (float d) { return d * k; };

            // header: symbol + "Gear" "Battery"
            float hy = P(Pad);
            Logo.DrawSymbol(g, new RectangleF(P(Pad) - P(3.67f), hy - P(3.67f), P(29.33f), P(29.33f)), th.Text, th.Accent, LogoState.Normal);
            using (var f = Fonts.Latin(P(16), true))
            {
                int tx = (int)P(Pad + 31), ty = (int)(hy + P(11) - Txt.Height(g, f) / 2f);
                Txt.Draw(g, "Gear", f, th.Text, th.Bg, tx, ty);
                Txt.Draw(g, "Battery", f, th.Accent, th.Bg, tx + Txt.Width(g, "Gear", f), ty);
            }

            float y = P(Pad + Head + Gap);
            if (rows == null || rows.Count == 0)
            {
                var r = new RectangleF(P(Pad), y, width - 2 * P(Pad), P(EmptyH));
                using (var path = Round(r, P(8))) using (var b = new SolidBrush(th.Card)) g.FillPath(b, path);
                using (var f = Fonts.Get(P(13), false))
                    TextRenderer.DrawText(g, Strings.NoDevices, f, Rectangle.Round(r), th.Text2, th.Card,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                return;
            }
            foreach (var row in rows)
            {
                DrawRow(g, P, th, row, new RectangleF(P(Pad), y, width - 2 * P(Pad), P(RowH)));
                y += P(RowH + Gap);
            }
        }

        public static void DrawGear(Graphics g, float k, Theme th, int width, bool hover) { DrawGear(g, k, th, width, hover ? 1 : 0, 0, false); }

        static void DrawGear(Graphics g, float k, Theme th, int width, double hot, double press, bool focus)
        {
            var r = GearRect(k, width);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hot > 0) using (var p = Round(r, 4 * k)) using (var b = new SolidBrush(Mix(th.Bg, th.Hover, hot))) g.FillPath(b, p);
            if (focus) Ring(g, r, 4 * k, 2 * k, th.Text);
            DeviceGlyphs.DrawSettings(g, Mix(th.Text2, th.Text, focus ? 1 : hot), Rectangle.Round(r), (float)(18 - 2 * press) * k);
        }

        static void DrawRow(Graphics g, Func<float, float> P, Theme th, Row row, RectangleF r)
        {
            Color card = Mix(th.Card, th.Hover, row.Hot);
            var box = r; box.Inflate(-P(2) * (float)row.Press, -P(2) * (float)row.Press);
            using (var path = Round(box, P(8))) using (var b = new SolidBrush(card)) g.FillPath(b, path);
            if (row.Focus) Ring(g, box, P(8), P(2), th.Text);
            double level = row.Shown >= 0 ? row.Shown : row.Level;
            Color acc = row.Accent == Accent.Charging ? th.Accent : row.Accent == Accent.Risk ? th.Risk : th.Text;

            // user photo (if any) or drawn icon, in a 44 column
            int ip = (int)P(44);
            Bitmap photo = DeviceImages.Get(row.Key, ip);
            if (photo != null) g.DrawImage(photo, (int)(r.X + P(In - 2)), (int)(r.Y + (r.Height - ip) / 2f), ip, ip);
            else
            {
                // no photo: the drawn icon on a tile the size of the photos, so the rows line up
                var tile = new RectangleF(r.X + P(In), r.Y + (r.Height - P(40)) / 2f, P(40), P(40));
                using (var tp = Round(tile, P(10))) using (var tb = new SolidBrush(th.Track)) g.FillPath(tb, tp);
                DeviceGlyphs.Draw(g, row.Kind, th.Text, th.Track, Rectangle.Round(tile), P(24));
            }

            float tx = r.X + P(Text0);
            // percentage on the right
            string pct = row.Level < 0 ? "\u2014" : (int)Math.Round(level) + "%";
            int pw;
            using (var f = Fonts.Latin(P(20), true))
            {
                pw = Txt.Width(g, pct, f);
                Txt.Draw(g, pct, f, row.Level < 0 ? th.Text2 : row.Accent == Accent.Normal ? th.Text : acc, card, (int)(r.Right - P(In)) - pw, (int)(r.Y + P(8)));
            }
            // name and detail
            using (var f = Fonts.Get(P(14), true))
                Txt.Draw(g, Txt.Fit(g, row.Model, f, (int)(r.Right - P(In + 12) - pw - tx)), f, th.Text, card, (int)tx, (int)(r.Y + P(9)));
            float dx = tx, end = r.Right - P(In);
            if (row.Opens)   // there is more behind this row: its history
            {
                using (var pen = new Pen(Mix(th.Text2, th.Text, row.Hot), P(1.5f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new PointF(end - P(4), r.Y + P(34)), new PointF(end - P(0.5f), r.Y + P(37.5f)), new PointF(end - P(4), r.Y + P(41)) });
                end -= P(12);
            }
            if (row.Accent == Accent.Charging)
            {
                DeviceGlyphs.DrawBolt(g, th.Accent, card, new Rectangle((int)dx - (int)P(1), (int)(r.Y + P(29)), (int)P(14), (int)P(16)), P(14));
                dx += P(15);
            }
            using (var f = Fonts.Get(P(12), false))
                Txt.Draw(g, Txt.Fit(g, row.Detail, f, (int)(end - dx)), f, row.Accent == Accent.Normal ? th.Text2 : acc, card, (int)dx, (int)(r.Y + P(29)));

            // level bar
            var bar = new RectangleF(tx, r.Bottom - P(In + 4), r.Right - P(In) - tx, P(4));   // ends level with the icon
            using (var path = Round(bar, P(2))) using (var b = new SolidBrush(th.Track)) g.FillPath(b, path);
            float fw = bar.Width * (float)Math.Max(0, Math.Min(100, level)) / 100f;
            if (fw > P(4))
                using (var path = Round(new RectangleF(bar.X, bar.Y, fw, bar.Height), P(2)))
                using (var b = new SolidBrush(row.Accent == Accent.Normal ? Color.FromArgb(217, th.Text) : acc))
                    g.FillPath(b, path);
        }

        static void Keyboard(Graphics g, Color c, float x, float y, float size)
        {
            float s = size / 24f;
            using (var b = new SolidBrush(c))
            using (var cut = new GraphicsPath(FillMode.Alternate))
            {
                cut.AddPath(Round(new RectangleF(x + 1.5f * s, y + 5.5f * s, 21 * s, 13 * s), 2.5f * s), false);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 6; i++)
                        cut.AddRectangle(new RectangleF(x + (4f + i * 2.9f) * s, y + (8.4f + row * 2.9f) * s, 1.6f * s, 1.6f * s));
                cut.AddRectangle(new RectangleF(x + 7.5f * s, y + 14.2f * s, 9 * s, 1.6f * s));
                g.FillPath(b, cut);
            }
        }

        static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // text with the Windows engine (GDI/ClearType): sharper than GDI+ for small text at 100 %
    static class Txt
    {
        const TextFormatFlags F = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        // with the background color: ClearType blends with it instead of black (in the light theme the text looked too heavy)
        public static void Draw(Graphics g, string s, Font f, Color c, Color back, int x, int y) { TextRenderer.DrawText(g, s, f, new Point(x, y), c, back, F); }
        // truncates with "…" until it fits in max pixels
        public static string Fit(Graphics g, string s, Font f, int max)
        {
            if (string.IsNullOrEmpty(s) || Width(g, s, f) <= max) return s;
            for (int n = s.Length - 1; n > 0; n--)
            {
                string t = s.Substring(0, n).TrimEnd() + "\u2026";
                if (Width(g, t, f) <= max) return t;
            }
            return "\u2026";
        }
        public static int Width(Graphics g, string s, Font f) { return TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), F).Width; }
        public static int Height(Graphics g, Font f) { return TextRenderer.MeasureText(g, "Ag", f, new Size(int.MaxValue, int.MaxValue), F).Height; }
    }

    // Segoe UI Variable when available (Windows 11), Segoe UI otherwise
    static class Fonts
    {
        // Japanese, Korean and Chinese: the Windows font for that script (the fallback font comes out taller and misaligned)
        public static string[] Cjk(bool semibold)
        {
            switch (Lang.Active)
            {
                case "ja": return semibold ? new[] { "Yu Gothic UI Semibold", "Yu Gothic UI" } : new[] { "Yu Gothic UI" };
                case "ko": return new[] { "Malgun Gothic" };
                case "zh-Hans": return new[] { "Microsoft YaHei UI" };
                case "zh-Hant": return new[] { "Microsoft JhengHei UI" };
            }
            return new string[0];
        }

        // UI text (in the font of the active language)
        public static Font Get(float px, bool semibold) { return Pick(px, semibold, true); }
        // brand and numbers: always Segoe
        public static Font Latin(float px, bool semibold) { return Pick(px, semibold, false); }

        static Font Pick(float px, bool semibold, bool cjk)
        {
            var names = new System.Collections.Generic.List<string>();
            if (cjk) names.AddRange(Cjk(semibold));
            names.AddRange(semibold
                ? new[] { "Segoe UI Variable Display Semib", "Segoe UI Semibold", "Segoe UI" }
                : new[] { "Segoe UI Variable Text", "Segoe UI" });
            foreach (var n in names)
            {
                try
                {
                    bool bold = semibold && !n.Contains("Semib");
                    var f = new Font(n, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                    if (f.Name == n) return f;
                    f.Dispose();
                }
                catch { }
            }
            return new Font(FontFamily.GenericSansSerif, px, semibold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }
    }
}
