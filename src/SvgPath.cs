// Leitor mínimo de traçados SVG (M L H V Q T C S Z, absolutos e relativos) para GraphicsPath.
// Chega para os ícones Material Symbols; sem dependências.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace GearBattery
{
    static class SvgPath
    {
        // viewBox (vx, vy, vw, vh) mapeado para um quadrado de lado size
        public static GraphicsPath Parse(string d, float vx, float vy, float vw, float size)
        {
            var p = new GraphicsPath(FillMode.Winding);
            float k = size / vw;
            Func<PointF, PointF> T = delegate (PointF q) { return new PointF((q.X - vx) * k, (q.Y - vy) * k); };
            int i = 0;
            char cmd = ' ';
            PointF cur = PointF.Empty, start = PointF.Empty, ctrl = PointF.Empty;
            char last = ' ';
            Func<float> num = delegate
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ',')) i++;
                int s = i;
                if (i < d.Length && (d[i] == '-' || d[i] == '+')) i++;
                bool dot = false;
                while (i < d.Length && (char.IsDigit(d[i]) || (d[i] == '.' && !dot)))
                { if (d[i] == '.') dot = true; i++; }
                if (i < d.Length && (d[i] == 'e' || d[i] == 'E'))
                { i++; if (d[i] == '-' || d[i] == '+') i++; while (i < d.Length && char.IsDigit(d[i])) i++; }
                return float.Parse(d.Substring(s, i - s), CultureInfo.InvariantCulture);
            };
            Func<bool> more = delegate
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ',')) i++;
                return i < d.Length && (char.IsDigit(d[i]) || d[i] == '-' || d[i] == '+' || d[i] == '.');
            };
            Action<PointF, PointF, PointF> quad = delegate (PointF a, PointF c, PointF b)
            {
                var c1 = new PointF(a.X + 2f / 3f * (c.X - a.X), a.Y + 2f / 3f * (c.Y - a.Y));
                var c2 = new PointF(b.X + 2f / 3f * (c.X - b.X), b.Y + 2f / 3f * (c.Y - b.Y));
                p.AddBezier(T(a), T(c1), T(c2), T(b));
            };
            while (i < d.Length)
            {
                if (char.IsLetter(d[i]) && d[i] != 'e' && d[i] != 'E') cmd = d[i++];
                else if (!more()) { i++; continue; }
                bool rel = char.IsLower(cmd);
                PointF o = rel ? cur : PointF.Empty;
                switch (char.ToUpperInvariant(cmd))
                {
                    case 'M':
                        cur = new PointF(o.X + num(), o.Y + num()); start = cur; p.StartFigure();
                        cmd = rel ? 'l' : 'L';   // pares seguintes são linhas
                        break;
                    case 'L': { var n = new PointF(o.X + num(), o.Y + num()); p.AddLine(T(cur), T(n)); cur = n; break; }
                    case 'H': { var n = new PointF((rel ? cur.X : 0) + num(), cur.Y); p.AddLine(T(cur), T(n)); cur = n; break; }
                    case 'V': { var n = new PointF(cur.X, (rel ? cur.Y : 0) + num()); p.AddLine(T(cur), T(n)); cur = n; break; }
                    case 'Q':
                        {
                            var c = new PointF(o.X + num(), o.Y + num()); var n = new PointF(o.X + num(), o.Y + num());
                            quad(cur, c, n); ctrl = c; cur = n; break;
                        }
                    case 'T':
                        {
                            var c = (last == 'Q' || last == 'T') ? new PointF(2 * cur.X - ctrl.X, 2 * cur.Y - ctrl.Y) : cur;
                            var n = new PointF(o.X + num(), o.Y + num());
                            quad(cur, c, n); ctrl = c; cur = n; break;
                        }
                    case 'C':
                        {
                            var c1 = new PointF(o.X + num(), o.Y + num()); var c2 = new PointF(o.X + num(), o.Y + num()); var n = new PointF(o.X + num(), o.Y + num());
                            p.AddBezier(T(cur), T(c1), T(c2), T(n)); ctrl = c2; cur = n; break;
                        }
                    case 'S':
                        {
                            var c1 = (last == 'C' || last == 'S') ? new PointF(2 * cur.X - ctrl.X, 2 * cur.Y - ctrl.Y) : cur;
                            var c2 = new PointF(o.X + num(), o.Y + num()); var n = new PointF(o.X + num(), o.Y + num());
                            p.AddBezier(T(cur), T(c1), T(c2), T(n)); ctrl = c2; cur = n; break;
                        }
                    case 'Z': p.CloseFigure(); cur = start; break;
                    default: throw new FormatException("SVG command " + cmd);
                }
                last = char.ToUpperInvariant(cmd);
                if (last == 'Z') last = ' ';
            }
            return p;
        }
    }
}
