// Right-click menu using the theme colors.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GearBattery
{
    // ------------------------------------------------------------------ Dark menu
    class MenuColors : ProfessionalColorTable
    {
        readonly Theme t;
        public MenuColors(Theme t) { this.t = t; UseSystemColors = false; }
        public override Color ToolStripDropDownBackground { get { return t.Card; } }
        public override Color ImageMarginGradientBegin { get { return t.Card; } }
        public override Color ImageMarginGradientMiddle { get { return t.Card; } }
        public override Color ImageMarginGradientEnd { get { return t.Card; } }
        public override Color MenuBorder { get { return t.Stroke; } }
        public override Color MenuItemBorder { get { return t.Hover; } }
        public override Color MenuItemSelected { get { return t.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return t.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return t.Hover; } }
        public override Color SeparatorDark { get { return t.Stroke; } }
        public override Color SeparatorLight { get { return t.Card; } }
        public override Color CheckBackground { get { return t.Card; } }
        public override Color CheckSelectedBackground { get { return t.Hover; } }
        public override Color CheckPressedBackground { get { return t.Hover; } }
    }

    // Custom drawing in the style of Windows 11 menus: centered text, rounded highlight,
    // thin arrows, check mark in the brand color. The rounded corners and border come from DWM (RoundAndTint).
    class MenuRenderer : ToolStripRenderer
    {
        readonly Theme t;
        public MenuRenderer(Theme t) { this.t = t; }

        static float S(Graphics g) { return g.DpiX / 96f; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(t.Card)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics; float s = S(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(4 * s, 1 * s, e.Item.Width - 8 * s, e.Item.Height - 2 * s);
            using (var path = Glyphs.RoundRect(r.X, r.Y, r.Width, r.Height, 4 * s))
            using (var b = new SolidBrush(t.Hover)) g.FillPath(b, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var r = new Rectangle(e.TextRectangle.X, 0, e.Item.Width - e.TextRectangle.X, e.Item.Height);
            var c = e.Item.Enabled ? t.Text : t.Text2;
            var back = e.Item.Selected && e.Item.Enabled ? t.Hover : t.Card;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, r, c, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics; float s = S(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = e.ImageRectangle.X + e.ImageRectangle.Width / 2f, cy = e.Item.Height / 2f;
            using (var pen = Glyphs.MakePen(t.Accent, 1.6f * s))
                g.DrawLines(pen, new[] { new PointF(cx - 5 * s, cy + 0.2f * s), new PointF(cx - 1.6f * s, cy + 3.4f * s), new PointF(cx + 5 * s, cy - 3.6f * s) });
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            var g = e.Graphics; float s = S(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = e.Item.Width - 16 * s, cy = e.Item.Height / 2f;
            using (var pen = Glyphs.MakePen(t.Text2, 1.3f * s))
                g.DrawLines(pen, new[] { new PointF(cx - 2 * s, cy - 4 * s), new PointF(cx + 2 * s, cy), new PointF(cx - 2 * s, cy + 4 * s) });
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var g = e.Graphics; float s = S(g);
            int y = e.Item.Height / 2;
            using (var p = new Pen(t.Stroke, Math.Max(1f, s))) g.DrawLine(p, 12 * s, y, e.Item.Width - 12 * s, y);
        }
    }

    static class MenuStyle
    {
        // font and measurements shared by all menus and submenus
        public static Font Font(bool bold)
        {
            var names = new List<string>(Fonts.Cjk(bold));
            names.Add("Segoe UI Variable Text"); names.Add("Segoe UI");
            foreach (var n in names)
            {
                var f = new Font(n, 9.75f, bold && !n.Contains("Semib") ? FontStyle.Bold : FontStyle.Regular);
                if (string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase)) return f;
                f.Dispose();
            }
            return new Font(SystemFonts.MenuFont.FontFamily, 9.75f);
        }

        public static void Apply(ToolStripDropDownMenu m, ToolStripRenderer r)
        {
            m.Renderer = r;
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;
            m.Padding = new Padding(0, 4, 0, 4);
            m.Font = Font(false);
            m.MinimumSize = new Size(200, 0);
        }

        public static ToolStripMenuItem Item(string text)
        {
            return new ToolStripMenuItem(text) { Padding = new Padding(0, 7, 16, 7) };
        }
    }
}
