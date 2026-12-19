// "Bar Arc" symbol: open ring of 4 bars on the golden grid (64 units, center 32,32).
// 52.5° opening (360/φ⁴) centered at 45° (upper right). The 1st bar, next to the opening on the
// right side, is the energy (cyan). At risk, only it stays lit, in the risk color; the other three go dark.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace GearBattery
{
    enum LogoState { Normal, Risk }

    static class Logo
    {
        public static readonly Color Cyan = Color.FromArgb(0x00, 0xE5, 0xFF), CyanOnLight = Color.FromArgb(0x00, 0x7C, 0x8C);
        public static readonly Color RiskColor = Color.FromArgb(0xFF, 0x4A, 0x1C), RiskOnLight = Color.FromArgb(0xC2, 0x36, 0x0A);
        public static readonly Color InkDark = Color.White, InkLight = Color.FromArgb(0x1B, 0x1B, 0x1F);

        const float Gap = 52.5f, GapCentre = 45f;

        // tray icon: each size has its own radius, stroke and spacing (at 16 px the pixel grid rules)
        public static Bitmap Render(int px, LogoState s, bool lightTaskbar)
        {
            float r, w, sep;
            switch (px)
            {
                case 16: r = 5.75f; w = 2.5f; sep = 22f; break;   // fills ~14 px, like the system icons
                case 20: r = 7.25f; w = 3f; sep = 19f; break;
                case 24: r = 8.75f; w = 3.5f; sep = 17f; break;
                case 32: r = 11.75f; w = 4.5f; sep = 13f; break;
                default: r = px * 0.33f; w = px * 0.125f; sep = 13f; break;
            }
            Color ink = lightTaskbar ? InkLight : InkDark;
            Color acc = s == LogoState.Risk ? (lightTaskbar ? RiskOnLight : RiskColor) : (lightTaskbar ? CyanOnLight : Cyan);
            var bmp = new Bitmap(px, px, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.Clear(Color.Transparent);
                Ring(g, px / 2f, px / 2f, r, w, sep, ink, acc, s);
            }
            return bmp;
        }

        // vector version (popup, app icon): exact proportions of the 64 grid
        public static void DrawSymbol(Graphics g, RectangleF box, Color ink, Color accent, LogoState s)
        {
            float k = Math.Min(box.Width, box.Height) / 64f;
            Ring(g, box.X + box.Width / 2f, box.Y + box.Height / 2f, 19.416f * k, 9.17f * k, 9f, ink, accent, s);
        }

        static void Ring(Graphics g, float cx, float cy, float r, float w, float sep, Color ink, Color acc, LogoState s)
        {
            float span = 360f - Gap, seg = (span - 3 * sep) / 4f;
            // GDI+ measures angles clockwise (y down): the right edge of the opening is at -(45-26.25)
            float a = -(GapCentre - Gap / 2f);
            var rect = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
            for (int i = 0; i < 4; i++)
            {
                Color c = i == 0 ? acc : s == LogoState.Risk ? Color.FromArgb(77, ink) : ink;
                using (var pen = new Pen(c, w) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                    g.DrawArc(pen, rect, a, seg);
                a += seg + sep;
            }
        }

        // icon with a true alpha channel (PNG inside an .ico); Bitmap.GetHicon jags the edges
        public static Icon ToIcon(Bitmap bmp)
        {
            byte[] png;
            using (var ms = new System.IO.MemoryStream()) { bmp.Save(ms, ImageFormat.Png); png = ms.ToArray(); }
            var ico = new System.IO.MemoryStream();
            var w = new System.IO.BinaryWriter(ico);
            w.Write((short)0); w.Write((short)1); w.Write((short)1);                       // ICONDIR
            w.Write((byte)(bmp.Width >= 256 ? 0 : bmp.Width)); w.Write((byte)(bmp.Height >= 256 ? 0 : bmp.Height));
            w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);     // ICONDIRENTRY
            w.Write(png.Length); w.Write(22);
            w.Write(png); w.Flush();
            ico.Position = 0;
            return new Icon(ico, bmp.Width, bmp.Height);
        }

        // preview sheet: every size and state, on dark and light taskbars, magnified 8×
        public static void WriteSheet(string dir)
        {
            int[] sizes = { 16, 20, 24, 32 };
            int cell = 32 * 8 + 24;
            using (var sheet = new Bitmap(cell * sizes.Length, cell * 4))
            using (var g = Graphics.FromImage(sheet))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int row = 0;
                foreach (bool light in new[] { false, true })
                    foreach (LogoState st in new[] { LogoState.Normal, LogoState.Risk })
                    {
                        using (var bg = new SolidBrush(light ? Color.FromArgb(0xF3, 0xF3, 0xF3) : Color.FromArgb(0x1C, 0x1C, 0x1C)))
                            g.FillRectangle(bg, 0, row * cell, sheet.Width, cell);
                        for (int i = 0; i < sizes.Length; i++)
                            using (var b = Render(sizes[i], st, light))
                            {
                                b.Save(System.IO.Path.Combine(dir, "icon_" + sizes[i] + "_" + st.ToString().ToLower() + "_" + (light ? "light" : "dark") + ".png"));
                                g.DrawImage(b, i * cell + 12, row * cell + 12, sizes[i] * 8, sizes[i] * 8);
                                g.DrawImage(b, i * cell + 12 + sizes[i] * 8 + 2, row * cell + 12, sizes[i], sizes[i]);   // actual size
                            }
                        row++;
                    }
                sheet.Save(System.IO.Path.Combine(dir, "icons.png"));
            }
        }
    }
}
