// Menu do botão direito com as cores do tema.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GearBattery
{
    // ------------------------------------------------------------------ Menu escuro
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

    class MenuRenderer : ToolStripProfessionalRenderer
    {
        readonly Theme t;
        public MenuRenderer(Theme t) : base(new MenuColors(t)) { this.t = t; RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = t.Text; base.OnRenderItemText(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            using (var pen = Glyphs.MakePen(t.Accent, Math.Max(1.5f, r.Height / 9f)))
                g.DrawLines(pen, new[] { new PointF(r.X + r.Width * .2f, r.Y + r.Height * .55f),
                                         new PointF(r.X + r.Width * .42f, r.Y + r.Height * .75f),
                                         new PointF(r.X + r.Width * .82f, r.Y + r.Height * .3f) });
        }
    }
}
