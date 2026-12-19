// Ícones dos dispositivos e do "a carregar": Material Symbols (Rounded, preenchidos), da Google.
// Licença Apache 2.0, ver NOTICE. Guardados como traçados vetoriais: nítidos em qualquer escala.
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GearBattery
{
    static class DeviceGlyphs
    {
        // viewBox de todos: 0 -960 960 960
        const string Mouse = "M480-80q-117 0-198.5-81.5T200-360v-160h560v160q0 117-81.5 198.5T480-80ZM200-600q0-105 68-183.5T440-877v277H200Zm320 0v-277q104 15 172 93.5T760-600H520Z";
        const string Headset = "M200-160q-33 0-56.5-23.5T120-240v-280q0-74 28.5-139.5T226-774q49-49 114.5-77.5T480-880q74 0 139.5 28.5T734-774q49 49 77.5 114.5T840-520v400q0 33-23.5 56.5T760-40H520q-17 0-28.5-11.5T480-80q0-17 11.5-28.5T520-120h240v-40h-80q-33 0-56.5-23.5T600-240v-160q0-33 23.5-56.5T680-480h80v-40q0-116-82-198t-198-82q-116 0-198 82t-82 198v40h80q33 0 56.5 23.5T360-400v160q0 33-23.5 56.5T280-160h-80Z";
        const string Keyboard = "M160-200q-33 0-56.5-23.5T80-280v-400q0-33 23.5-56.5T160-760h640q33 0 56.5 23.5T880-680v400q0 33-23.5 56.5T800-200H160Zm200-120h240q17 0 28.5-11.5T640-360q0-17-11.5-28.5T600-400H360q-17 0-28.5 11.5T320-360q0 17 11.5 28.5T360-320ZM240-560q17 0 28.5-11.5T280-600q0-17-11.5-28.5T240-640q-17 0-28.5 11.5T200-600q0 17 11.5 28.5T240-560Zm120 0q17 0 28.5-11.5T400-600q0-17-11.5-28.5T360-640q-17 0-28.5 11.5T320-600q0 17 11.5 28.5T360-560Zm120 0q17 0 28.5-11.5T520-600q0-17-11.5-28.5T480-640q-17 0-28.5 11.5T440-600q0 17 11.5 28.5T480-560Zm120 0q17 0 28.5-11.5T640-600q0-17-11.5-28.5T600-640q-17 0-28.5 11.5T560-600q0 17 11.5 28.5T600-560Zm120 0q17 0 28.5-11.5T760-600q0-17-11.5-28.5T720-640q-17 0-28.5 11.5T680-600q0 17 11.5 28.5T720-560ZM240-440q17 0 28.5-11.5T280-480q0-17-11.5-28.5T240-520q-17 0-28.5 11.5T200-480q0 17 11.5 28.5T240-440Zm120 0q17 0 28.5-11.5T400-480q0-17-11.5-28.5T360-520q-17 0-28.5 11.5T320-480q0 17 11.5 28.5T360-440Zm120 0q17 0 28.5-11.5T520-480q0-17-11.5-28.5T480-520q-17 0-28.5 11.5T440-480q0 17 11.5 28.5T480-440Zm120 0q17 0 28.5-11.5T640-480q0-17-11.5-28.5T600-520q-17 0-28.5 11.5T560-480q0 17 11.5 28.5T600-440Zm120 0q17 0 28.5-11.5T760-480q0-17-11.5-28.5T720-520q-17 0-28.5 11.5T680-480q0 17 11.5 28.5T720-440Z";
        const string Bolt = "M360-360H236q-24 0-35.5-21.5T203-423l299-430q10-14 26-19.5t33 .5q17 6 25 21t6 32l-32 259h155q26 0 36.5 23t-6.5 43L416-100q-11 13-27 17t-31-3q-15-7-23.5-21.5T328-139l32-221Z";

        static readonly Dictionary<string, GraphicsPath> cache = new Dictionary<string, GraphicsPath>();

        static GraphicsPath Get(string d)
        {
            GraphicsPath p;
            if (!cache.TryGetValue(d, out p)) cache[d] = p = SvgPath.Parse(d, 0, -960, 960, 24f);
            return p;
        }

        static string For(DeviceKind k) { return k == DeviceKind.Headset ? Headset : k == DeviceKind.Keyboard ? Keyboard : Mouse; }

        // ícone de px×px centrado em r
        public static void Draw(Graphics g, DeviceKind kind, Color c, Color back, Rectangle r, float px) { Fill(g, For(kind), c, r, px); }
        public static void DrawBolt(Graphics g, Color c, Color back, Rectangle r, float px) { Fill(g, Bolt, c, r, px); }

        // engrenagem das definições: a do próprio Windows (Segoe Fluent Icons / MDL2), como nas apps do sistema
        public static void DrawSettings(Graphics g, Color c, Rectangle r, float px)
        {
            foreach (var n in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
                using (var f = new Font(n, px, GraphicsUnit.Pixel))
                    if (string.Equals(f.Name, n, System.StringComparison.OrdinalIgnoreCase))
                    {
                        var st = g.Save();
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        using (var b = new SolidBrush(c))
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString("\uE713", f, b, r, sf);
                        g.Restore(st);
                        return;
                    }
        }

        static void Fill(Graphics g, string d, Color c, Rectangle r, float px)
        {
            var st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(r.X + (r.Width - px) / 2f, r.Y + (r.Height - px) / 2f);
            g.ScaleTransform(px / 24f, px / 24f);
            using (var b = new SolidBrush(c)) g.FillPath(b, Get(d));
            g.Restore(st);
        }
    }
}
