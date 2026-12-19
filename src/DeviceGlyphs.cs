// Ícones dos dispositivos no popup, desenhados de raiz numa grelha de 24 (silhuetas cheias com recortes).
// Os recortes são buracos no próprio desenho, por isso funcionam sobre qualquer fundo.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GearBattery
{
    static class DeviceGlyphs
    {
        public static void Draw(Graphics g, DeviceKind kind, Color c, float x, float y, float size)
        {
            var st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 24f, size / 24f);
            using (var b = new SolidBrush(c))
            using (var p = kind == DeviceKind.Mouse ? Mouse() : kind == DeviceKind.Headset ? Headset() : Keyboard())
                g.FillPath(b, p);
            g.Restore(st);
        }

        // rato visto de cima: forma de ovo (mais largo atrás), dois botões, roda
        static GraphicsPath Mouse()
        {
            var p = new GraphicsPath(FillMode.Alternate);
            p.StartFigure();
            p.AddBezier(12f, 1.6f, 15.6f, 1.6f, 17.6f, 4.2f, 17.9f, 9.0f);
            p.AddBezier(17.9f, 9.0f, 18.3f, 15.2f, 17.6f, 22.4f, 12f, 22.4f);
            p.AddBezier(12f, 22.4f, 6.4f, 22.4f, 5.7f, 15.2f, 6.1f, 9.0f);
            p.AddBezier(6.1f, 9.0f, 6.4f, 4.2f, 8.4f, 1.6f, 12f, 1.6f);
            p.CloseFigure();
            // linha entre os botões (recorte fino até à roda)
            p.AddRectangle(new RectangleF(11.45f, 1.5f, 1.1f, 2.6f));
            // roda
            p.AddPath(Round(10.75f, 4.2f, 2.5f, 4.6f, 1.25f), false);
            // fim dos botões: arco fino
            p.StartFigure();
            p.AddBezier(6.2f, 10.2f, 9.6f, 11.7f, 14.4f, 11.7f, 17.8f, 10.2f);
            p.AddLine(17.8f, 10.2f, 17.82f, 11.3f);
            p.AddBezier(17.82f, 11.3f, 14.4f, 12.8f, 9.6f, 12.8f, 6.18f, 11.3f);
            p.CloseFigure();
            return p;
        }

        // auscultadores de frente: arco, hastes e duas conchas com almofada
        static GraphicsPath Headset()
        {
            var p = new GraphicsPath(FillMode.Winding);
            // arco (banda) com 2.2 de espessura
            p.StartFigure();
            p.AddArc(3.0f, 2.2f, 18f, 18f, 180, 180);
            p.AddLine(21f, 11.2f, 18.8f, 11.2f);
            p.AddArc(5.2f, 4.4f, 13.6f, 13.6f, 0, -180);
            p.CloseFigure();
            // conchas
            p.AddPath(Round(2.2f, 11.6f, 6.2f, 10.4f, 2.6f), false);
            p.AddPath(Round(15.6f, 11.6f, 6.2f, 10.4f, 2.6f), false);
            var cut = new GraphicsPath(FillMode.Alternate);
            cut.AddPath(p, false);
            // almofadas (recorte junto à cabeça)
            cut.AddPath(Round(6.6f, 13.6f, 1.0f, 6.4f, 0.5f), false);
            cut.AddPath(Round(16.4f, 13.6f, 1.0f, 6.4f, 0.5f), false);
            p.Dispose();
            return cut;
        }

        // teclado: corpo com teclas recortadas e barra de espaço
        static GraphicsPath Keyboard()
        {
            var p = new GraphicsPath(FillMode.Alternate);
            p.AddPath(Round(1.2f, 5.2f, 21.6f, 13.6f, 2.6f), false);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 7; i++)
                    p.AddPath(Round(3.6f + i * 2.5f, 7.8f + row * 2.6f, 1.6f, 1.6f, 0.4f), false);
            p.AddPath(Round(7.4f, 13.4f, 9.2f, 1.7f, 0.6f), false);
            return p;
        }

        static GraphicsPath Round(float x, float y, float w, float h, float r)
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
    }
}
