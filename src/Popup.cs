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
    class Popup : Form
    {
        // measurements in DIPs (scaled by the screen DPI)
        public const int W = 320, Pad = 16, Head = 36, RowH = 64, Gap = 8, EmptyH = 52;

        readonly Monitor mon;
        Theme th;
        float k = 1f;
        List<Row> rows;
        Timer anim;
        DateTime animStart;
        int targetTop, startTop;
        public static DateTime LastClosed;
        public static bool StayOpen;
        public static Action SettingsRequested;   // settings button in the header
        public static Action<string> ReportRequested;   // a "not supported yet" row was clicked (device key)
        bool gearHover;   // --open: does not close on focus loss (only to review the design)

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
            bool top = wa.Top > scr.Bounds.Top;   // taskbar at the top
            targetTop = top ? wa.Top + m : wa.Bottom - h - m;
            startTop = targetTop + (top ? -Px(10) : Px(10));
            SetBounds(x, startTop, w, h);
            Opacity = 0;
            anim = new Timer { Interval = 10 };
            anim.Tick += delegate { Animate(); };
            animStart = DateTime.Now;
            anim.Start();
        }

        // entrance: rises 10 px and fades in over 120 ms (ease-out)
        void Animate()
        {
            double t = Math.Min(1.0, (DateTime.Now - animStart).TotalMilliseconds / 120.0);
            double e = 1 - Math.Pow(1 - t, 3);
            Top = (int)Math.Round(startTop + (targetTop - startTop) * e);
            Opacity = e;
            if (t >= 1) { anim.Stop(); Opacity = 1; }
        }

        // data changed while the popup is open: rebuild the rows and the size
        public void Refresh2()
        {
            rows = Rows.Build(mon.Devices, mon.History.Estimate);
            int h = Px(HeightDip(rows.Count));
            if (h != Height)
            {
                int bottom = targetTop + Height;
                bool top = Screen.FromControl(this).WorkingArea.Top > Screen.FromControl(this).Bounds.Top;
                targetTop = top ? targetTop : bottom - h;
                SetBounds(Left, targetTop, Width, h);
            }
            Invalidate();
        }

        public void ThemeChanged()
        {
            th = Theme.Current(); BackColor = th.Bg;
            Native.RoundAndTint(Handle, th.Dark, th.Stroke);
            Invalidate();
        }

        // settings button: top right corner of the header
        static RectangleF GearRect(float k, int width) { return new RectangleF(width - (Pad + 32) * k, (Pad + 2) * k, 32 * k, 32 * k); }

        // the row under a point, or null
        Row RowAt(Point p)
        {
            if (rows == null || p.X < Pad * k || p.X > Width - Pad * k) return null;
            float y = (Pad + Head + Gap) * k;
            foreach (var row in rows)
            {
                if (p.Y >= y && p.Y < y + RowH * k) return row;
                y += (RowH + Gap) * k;
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = GearRect(k, Width).Contains(e.Location);
            var over = RowAt(e.Location);
            Cursor = h || (over != null && over.Unsupported) ? Cursors.Hand : Cursors.Default;
            if (h != gearHover) { gearHover = h; Invalidate(Rectangle.Ceiling(GearRect(k, Width))); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { if (gearHover) { gearHover = false; Invalidate(); } base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && GearRect(k, Width).Contains(e.Location) && SettingsRequested != null)
            {
                var open = SettingsRequested;
                Close();
                open();
            }
            else if (e.Button == MouseButtons.Left && ReportRequested != null)
            {
                var row = RowAt(e.Location);
                if (row != null && row.Unsupported) { var report = ReportRequested; string key = row.Key; Close(); report(key); }
            }
            base.OnMouseUp(e);
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!StayOpen) Close(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            LastClosed = DateTime.Now;
            DeviceImages.Release();
            if (anim != null) anim.Dispose();
            base.OnFormClosed(e);
            BeginInvoke(new Action(Dispose));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw(e.Graphics, k, th, rows, Width);
            DrawGear(e.Graphics, k, th, Width, gearHover);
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
            Logo.DrawSymbol(g, new RectangleF(P(Pad) - P(2), hy + P(4), P(28), P(28)), th.Text, th.Accent, LogoState.Normal);
            using (var f = Fonts.Latin(P(16), true))
            {
                int tx = (int)P(Pad + 32), ty = (int)(hy + P(18) - Txt.Height(g, f) / 2f);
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

        public static void DrawGear(Graphics g, float k, Theme th, int width, bool hover)
        {
            var r = GearRect(k, width);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hover) using (var p = Round(r, 4 * k)) using (var b = new SolidBrush(th.Card)) g.FillPath(b, p);
            DeviceGlyphs.DrawSettings(g, hover ? th.Text : th.Text2, Rectangle.Round(r), 18 * k);
        }

        static void DrawRow(Graphics g, Func<float, float> P, Theme th, Row row, RectangleF r)
        {
            using (var path = Round(r, P(8))) using (var b = new SolidBrush(th.Card)) g.FillPath(b, path);
            Color acc = row.Accent == Accent.Charging ? th.Accent : row.Accent == Accent.Risk ? th.Risk : th.Text;

            // user photo (if any) or drawn icon, in a 44 column
            int ip = (int)P(44);
            Bitmap photo = DeviceImages.Get(row.Key, ip);
            if (photo != null) g.DrawImage(photo, (int)(r.X + P(8)), (int)(r.Y + (r.Height - ip) / 2f), ip, ip);
            else
            {
                // no photo: the drawn icon on a tile the size of the photos, so the rows line up
                var tile = new RectangleF(r.X + P(10), r.Y + (r.Height - P(40)) / 2f, P(40), P(40));
                using (var tp = Round(tile, P(10))) using (var tb = new SolidBrush(th.Track)) g.FillPath(tb, tp);
                DeviceGlyphs.Draw(g, row.Kind, th.Text, th.Track, Rectangle.Round(tile), P(24));
            }

            float tx = r.X + P(60);
            // percentage on the right
            string pct = row.Unsupported ? "\u2014" : row.Level + "%";
            int pw;
            using (var f = Fonts.Latin(P(20), true))
            {
                pw = Txt.Width(g, pct, f);
                Txt.Draw(g, pct, f, row.Unsupported ? th.Text2 : row.Accent == Accent.Normal ? th.Text : acc, th.Card, (int)(r.Right - P(12)) - pw, (int)(r.Y + P(9)));
            }
            // name and detail
            using (var f = Fonts.Get(P(14), true))
                Txt.Draw(g, Txt.Fit(g, row.Model, f, (int)(r.Right - P(24) - pw - tx)), f, th.Text, th.Card, (int)tx, (int)(r.Y + P(10)));
            float dx = tx;
            if (row.Accent == Accent.Charging)
            {
                DeviceGlyphs.DrawBolt(g, th.Accent, th.Card, new Rectangle((int)dx - (int)P(1), (int)(r.Y + P(31)), (int)P(14), (int)P(16)), P(14));
                dx += P(15);
            }
            using (var f = Fonts.Get(P(12), false))
                Txt.Draw(g, Txt.Fit(g, row.Detail, f, (int)(r.Right - P(12) - dx)), f, row.Accent == Accent.Normal ? th.Text2 : acc, th.Card, (int)dx, (int)(r.Y + P(31)));

            // level bar
            var bar = new RectangleF(tx, r.Bottom - P(12), r.Right - P(12) - tx, P(4));
            using (var path = Round(bar, P(2))) using (var b = new SolidBrush(th.Track)) g.FillPath(b, path);
            float fw = bar.Width * Math.Max(0, Math.Min(100, row.Level)) / 100f;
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
