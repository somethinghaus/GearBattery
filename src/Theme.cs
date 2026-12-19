// Tema do popup e ícones de linha dos dispositivos.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GearBattery
{
    // ------------------------------------------------------------------ Tema
    class Theme
    {
        public bool Dark;
        public Color Bg, Card, Stroke, Text, Text2, Accent, Risk, Track, Hover;

        public static bool ReadLight(string value)
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", value, 0);
                return v is int && (int)v == 1;
            }
            catch { return false; }
        }

        public static Theme Current()
        {
            if (Prefs.Theme == ThemeMode.Dark) return Make(true);
            if (Prefs.Theme == ThemeMode.Light) return Make(false);
            return Make(!ReadLight("AppsUseLightTheme"));
        }

        // Paleta GearBattery (Ciano elétrico): ciano = energia/carga, laranja = risco
        public static Theme Make(bool dark)
        {
            var t = new Theme();
            t.Dark = dark;
            if (dark)
            {
                t.Bg = Color.FromArgb(0x16, 0x16, 0x18);
                t.Card = Color.FromArgb(0x20, 0x20, 0x23);
                t.Stroke = Color.FromArgb(0x2E, 0x2E, 0x33);
                t.Text = Color.FromArgb(0xF2, 0xF2, 0xF2);
                t.Text2 = Color.FromArgb(0x9C, 0x9C, 0xA3);
                t.Accent = Logo.Cyan;
                t.Risk = Logo.RiskColor;
                t.Track = Color.FromArgb(0x33, 0x33, 0x38);
                t.Hover = Color.FromArgb(0x2A, 0x2A, 0x2E);
            }
            else
            {
                t.Bg = Color.FromArgb(0xF3, 0xF3, 0xF3);
                t.Card = Color.White;
                t.Stroke = Color.FromArgb(0xE2, 0xE2, 0xE5);
                t.Text = Color.FromArgb(0x1B, 0x1B, 0x1F);
                t.Text2 = Color.FromArgb(0x5F, 0x5F, 0x66);
                t.Accent = Logo.CyanOnLight;
                t.Risk = Logo.RiskOnLight;
                t.Track = Color.FromArgb(0xE4, 0xE4, 0xE8);
                t.Hover = Color.FromArgb(0xEA, 0xEA, 0xED);
            }
            return t;
        }
    }

    // ------------------------------------------------------------------ Ícones de linha (grelha 24×24)
    static class Glyphs
    {
        internal static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Pen MakePen(Color c, float w)
        {
            var pen = new Pen(c, w);
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            return pen;
        }

        static void Begin(Graphics g, float x, float y, float size, out GraphicsState st)
        {
            st = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 24f, size / 24f);
        }

        public static void Mouse(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            using (var p = RoundRect(6, 2.5f, 12, 19, 6)) g.DrawPath(pen, p);
            g.DrawLine(pen, 12, 6.5f, 12, 10f);
            g.Restore(st);
        }

        public static void Headset(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            g.DrawArc(pen, 3.5f, 3.5f, 17, 17, 180, 180);
            g.DrawLine(pen, 3.5f, 12, 3.5f, 14);
            g.DrawLine(pen, 20.5f, 12, 20.5f, 14);
            using (var p = RoundRect(3.5f, 14, 4.5f, 6.5f, 1.8f)) g.DrawPath(pen, p);
            using (var p = RoundRect(16, 14, 4.5f, 6.5f, 1.8f)) g.DrawPath(pen, p);
            g.Restore(st);
        }

        public static void Bolt(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            g.DrawPolygon(pen, new[] { new PointF(13, 2.5f), new PointF(5.5f, 13.5f), new PointF(11.5f, 13.5f),
                                       new PointF(10.5f, 21.5f), new PointF(18.5f, 10.5f), new PointF(12.5f, 10.5f) });
            g.Restore(st);
        }

        public static void Refresh(Graphics g, Pen pen, float x, float y, float size)
        {
            GraphicsState st; Begin(g, x, y, size, out st);
            g.DrawArc(pen, 5, 5, 14, 14, -40, -280);
            g.DrawLines(pen, new[] { new PointF(17.6f, 3.6f), new PointF(17.4f, 7.6f), new PointF(13.4f, 7.4f) });
            g.Restore(st);
        }

        public static void Device(Graphics g, Pen pen, bool mouse, float x, float y, float size)
        {
            DeviceFilled(g, pen.Color, mouse, x, y, size);
        }

        // Ícones cheios ao estilo SF Symbols (grelha 24×24). Os recortes são buracos no próprio desenho,
        // por isso funcionam sobre qualquer fundo (incluindo a barra transparente).
        public static void DeviceFilled(Graphics g, Color c, bool mouse, float x, float y, float size)
        {
            bool detail = size >= 22;   // no painel; na barra (16 px) a versão simples fica mais nítida
            GraphicsState st; Begin(g, x, y, size, out st);
            using (var b = new SolidBrush(c))
            {
                if (mouse)
                {
                    using (var p = new GraphicsPath(FillMode.Alternate))
                    {
                        p.AddPath(RoundRect(5.5f, 1.5f, 13, 21, 6.5f), false);
                        p.AddPath(RoundRect(10.6f, 5.0f, 2.8f, 6.0f, 1.4f), false);          // roda
                        p.AddRectangle(new RectangleF(11.35f, 1.55f, 1.3f, 3.45f));            // divisão dos botões
                        if (detail)
                        {
                            p.AddPath(RoundRect(6.9f, 8.6f, 1.1f, 2.4f, 0.55f), false);          // botões laterais
                            p.AddPath(RoundRect(6.9f, 11.6f, 1.1f, 2.4f, 0.55f), false);
                            p.AddPath(RoundRect(9.0f, 16.6f, 6.0f, 1.0f, 0.5f), false);          // linha da base
                        }
                        g.FillPath(b, p);
                    }
                    if (detail)   // nervuras da roda
                        for (int i = 0; i < 3; i++) g.FillRectangle(b, 11.2f, 6.3f + i * 1.3f, 1.6f, 0.55f);
                }
                else
                {
                    // fita: anel grosso (com almofada no topo na versão detalhada)
                    float cx = 12, cy = 12.2f;
                    using (var band = new GraphicsPath())
                    {
                        float ro = 9.4f, ri = detail ? 7.6f : 7.9f;
                        band.AddArc(cx - ro, cy - ro, ro * 2, ro * 2, 185, 170);
                        band.AddArc(cx - ri, cy - ri, ri * 2, ri * 2, 355, -170);
                        band.CloseFigure();
                        g.FillPath(b, band);
                    }
                    if (detail)
                        using (var pad = new GraphicsPath())
                        {
                            float r1 = 7.0f, r2 = 5.6f;
                            pad.AddArc(cx - r1, cy - r1, r1 * 2, r1 * 2, 228, 84);
                            pad.AddArc(cx - r2, cy - r2, r2 * 2, r2 * 2, 312, -84);
                            pad.CloseFigure();
                            g.FillPath(b, pad);
                        }
                    // conchas: casca + almofada recortada virada para dentro
                    using (var p = new GraphicsPath(FillMode.Alternate))
                    {
                        p.AddPath(RoundRect(2.0f, 12.4f, 6.6f, 9.6f, 2.8f), false);
                        p.AddPath(RoundRect(6.1f, 13.9f, 1.2f, 6.6f, 0.6f), false);
                        p.AddPath(RoundRect(15.4f, 12.4f, 6.6f, 9.6f, 2.8f), false);
                        p.AddPath(RoundRect(16.7f, 13.9f, 1.2f, 6.6f, 0.6f), false);
                        g.FillPath(b, p);
                    }
                    if (detail)   // braços que ligam a fita às conchas
                    {
                        g.FillRectangle(b, 3.4f, 11.0f, 1.6f, 1.8f);
                        g.FillRectangle(b, 19.0f, 11.0f, 1.6f, 1.8f);
                    }
                }
            }
            g.Restore(st);
        }
    }
}
