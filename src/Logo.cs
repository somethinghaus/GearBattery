// "Bar Arc" symbol: an open ring of 3 bars, built only from the golden series 24, 14.83, 9.17, 5.67
// (each 1/φ of the one before). Ring from the 1st to the 2nd circle, so it is as thick as the 3rd; the
// bars are 5.67 apart; the opening is 360°/φ⁴ = 52.5°, centered at 45° (upper right). The bar after the
// opening is the energy (cyan). At risk only it stays lit, in the risk color; the others go dark.
// One shape at every size: the tray icon is the icon of the app.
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

        const double Phi = 1.6180339887498949, Outer = 24, Inner = Outer / Phi, Between = Outer / (Phi * Phi * Phi);
        const double Opening = 360 / (Phi * Phi * Phi * Phi), Start = -(45 - Opening / 2);   // GDI+ angles go clockwise

        // The icon of the app, in the tray, in the taskbar and in the exe: the symbol on a dark rounded box, which
        // carries its own contrast to any taskbar, dark or light. One drawing per size, never one stretched to another.
        public static Bitmap Render(int px, LogoState s)
        {
            // drawn 8 times larger and averaged: the smoothing of GDI+ alone is heavier on one side, which shows at 16 px
            const int N = 8;
            int w = px * N;
            using (var big = new Bitmap(w, w, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                using (var bg = new LinearGradientBrush(new Rectangle(0, -1, w, w + 2), Color.FromArgb(0x38, 0x38, 0x3E), Color.FromArgb(0x1A, 0x1A, 0x1D), 90f))   // light enough to be seen on a dark taskbar
                using (var box = new GraphicsPath())
                {
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    float d = w * 0.45f;
                    box.AddArc(0, 0, d, d, 180, 90); box.AddArc(w - d, 0, d, d, 270, 90);
                    box.AddArc(w - d, w - d, d, d, 0, 90); box.AddArc(0, w - d, d, d, 90, 90);
                    box.CloseFigure();
                    g.FillPath(bg, box);
                    Ring(g, w / 2.0, w / 2.0, N * Radius(px), InkDark, s == LogoState.Risk ? RiskColor : Cyan, s);
                }
                return Shrink(big, px, N);
            }
        }

        // the margin of the 64 unit grid at every size, in whole pixels so the edges stay sharp
        static double Radius(int px) { return Math.Round(px * Outer / 64); }

        // the average of each n x n block

        static Bitmap Shrink(Bitmap big, int px, int n)
        {
            var from = new byte[px * n * px * n * 4]; var to = new byte[px * px * 4];
            var d = big.LockBits(new Rectangle(0, 0, px * n, px * n), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0, from, 0, from.Length); big.UnlockBits(d);
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                    for (int c = 0; c < 4; c++)
                    {
                        int sum = 0;
                        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) sum += from[((y * n + j) * px * n + x * n + i) * 4 + c];
                        to[(y * px + x) * 4 + c] = (byte)((sum + n * n / 2) / (n * n));
                    }
            var bmp = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
            d = bmp.LockBits(new Rectangle(0, 0, px, px), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            System.Runtime.InteropServices.Marshal.Copy(to, 0, d.Scan0, to.Length); bmp.UnlockBits(d);
            return bmp;
        }

        // in the popup and the app icon: with the margin of the 64 unit grid
        public static void DrawSymbol(Graphics g, RectangleF box, Color ink, Color accent, LogoState s)
        {
            Ring(g, box.X + box.Width / 2.0, box.Y + box.Height / 2.0, Math.Min(box.Width, box.Height) * Outer / 64, ink, accent, s);
        }

        static void Ring(Graphics g, double cx, double cy, double radius, Color ink, Color acc, LogoState s)
        {
            double k = radius / Outer, ri = Inner * k, half = Between * k / 2;
            double step = (360 - Opening) / 3;
            for (int i = 0; i < 3; i++)
            {
                double a = Start + i * step, b = a + step;
                Color c = i == 0 ? acc : s == LogoState.Risk ? Color.FromArgb(77, ink) : ink;
                using (var bar = new GraphicsPath())
                using (var brush = new SolidBrush(c))
                {
                    // the spaces between bars have parallel sides: the same width inside and outside
                    double oa = i == 0 ? 0 : Cut(half, radius), ob = i == 2 ? 0 : Cut(half, radius);
                    double ia = i == 0 ? 0 : Cut(half, ri), ib = i == 2 ? 0 : Cut(half, ri);
                    bar.AddArc((float)(cx - radius), (float)(cy - radius), (float)(2 * radius), (float)(2 * radius), (float)(a + oa), (float)(b - ob - a - oa));
                    bar.AddArc((float)(cx - ri), (float)(cy - ri), (float)(2 * ri), (float)(2 * ri), (float)(b - ib), (float)(a + ia - b + ib));
                    bar.CloseFigure();
                    g.FillPath(brush, bar);
                }
            }
        }

        static double Cut(double half, double r) { return Math.Asin(half / r) * 180 / Math.PI; }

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

#if DEVTOOLS
        // the symbol alone, for pages with their own background
        public static Bitmap Mark(int px, bool light)
        {
            var b = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; Ring(g, px / 2.0, px / 2.0, px / 2.0, light ? InkLight : InkDark, light ? CyanOnLight : Cyan, LogoState.Normal); }
            return b;
        }

        // the icon of the exe: the symbol on a dark rounded square, one drawing per size
        public static void WriteAppIcon(string path)
        {
            int[] sizes = { 16, 20, 24, 30, 32, 36, 40, 48, 64, 128, 256 };
            var pngs = new System.Collections.Generic.List<byte[]>();
            foreach (int px in sizes)
                using (var bmp = Render(px, LogoState.Normal))
                using (var ms = new System.IO.MemoryStream()) { bmp.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
            using (var w = new System.IO.BinaryWriter(System.IO.File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int at = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte b = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                    w.Write(b); w.Write(b); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(at); at += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }
#endif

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
                            using (var b = Render(sizes[i], st))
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
