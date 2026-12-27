using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NucSnip
{
    /// <summary>Jasny / ciemny motyw okien Windows (menu przy zegarze, małe okienka). Edytor ma te same kolory w editor.html.</summary>
    static class Theme
    {
        public static bool Light;
        public static Color Bar => Light ? Ui.Mix(Color.White, Brand.SideBg, 0.4f) : Brand.BarBg;
        public static Color Card => Light ? Color.White : Ui.Mix(Brand.BarBg, Brand.BarHover, 0.6f);
        public static Color Text => Light ? Brand.Text : Color.FromArgb(236, 238, 240);
        public static Color Border => Light ? Brand.Border : Ui.Mix(Brand.BarHover, Color.White, 0.18f);
        public static Color Hover => Light ? Ui.Mix(Bar, Color.Black, 0.07f) : Ui.Mix(Bar, Color.White, 0.10f);

        /// <summary>Czcionka Windows 11, a gdy jej nie ma (Windows 10) – Segoe UI.</summary>
        public static Font Font(float px, FontStyle style = FontStyle.Regular)
        {
            var f = new Font("Segoe UI Variable Text", px, style, GraphicsUnit.Pixel);
            if (f.Name == "Segoe UI Variable Text") return f;
            f.Dispose();
            return new Font("Segoe UI", px, style, GraphicsUnit.Pixel);
        }
    }

    /// <summary>Menu jak w Windows 11: kolor motywu, zaokrąglone podświetlenie i rogi, cienkie kreski.</summary>
    sealed class MenuLook : ToolStripRenderer
    {
        static float S(ToolStrip t) => Math.Max(1f, t.Font.Height / 19f);   // skala z czcionki menu (rośnie z powiększeniem ekranu)

        /// <summary>Nadaje wygląd menu i wszystkim podmenu; wołać po zbudowaniu pozycji.</summary>
        public static void Apply(ToolStripDropDown menu)
        {
            menu.Renderer = new MenuLook();
            menu.BackColor = Theme.Bar; menu.ForeColor = Theme.Text;
            menu.HandleCreated -= Round; menu.HandleCreated += Round;
            if (menu.IsHandleCreated) Round(menu, EventArgs.Empty);
            foreach (ToolStripItem i in menu.Items)
            {
                if (i is ToolStripSeparator) continue;
                i.Padding = new Padding(0, 3, 0, 3);
                if (i is ToolStripMenuItem mi && mi.HasDropDownItems) { mi.DropDown.Font = menu.Font; Apply(mi.DropDown); }
            }
        }

        static void Round(object sender, EventArgs e) => Native.RoundMenu(((Control)sender).Handle);

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Theme.Bar);
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float s = S(e.ToolStrip);
            using (var path = Ui.Round(new RectangleF(4 * s, 1, e.Item.Width - 8 * s, e.Item.Height - 2), 4 * s))
            using (var b = new SolidBrush(Theme.Hover)) g.FillPath(b, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Theme.Text; base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            var r = e.ArrowRectangle; float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, d = e.Item?.Owner == null ? 4 : 4 * S(e.Item.Owner);
            Line(e.Graphics, d, new PointF(x - d / 2, y - d), new PointF(x + d / 2, y), new PointF(x - d / 2, y + d));
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle; float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, d = 4 * S(e.ToolStrip);
            Line(e.Graphics, d, new PointF(x - d * 1.2f, y), new PointF(x - d * 0.3f, y + d * 0.9f), new PointF(x + d * 1.3f, y - d * 0.9f));
        }

        static void Line(Graphics g, float d, params PointF[] pts)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(Theme.Text, d * 0.36f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, pts);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, y, e.Item.Width, y);
        }
    }
}
