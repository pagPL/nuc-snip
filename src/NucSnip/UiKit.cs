using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NucSnip
{
    /// <summary>Wspólne kształty: zaokrąglony prostokąt, plakietka klawisza.</summary>
    static class Ui
    {
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Max(1, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        /// <summary>Mała plakietka z klawiszem, np. [Ctrl+Enter]. Zwraca jej szerokość.</summary>
        public static float Key(Graphics g, string key, Font f, float right, float midY, Color fg, Color bg, float s)
        {
            var size = g.MeasureString(key, f);
            float w = size.Width + 6 * s, h = size.Height + 2 * s;
            var r = new RectangleF(right - w, midY - h / 2, w, h);
            using (var path = Round(r, 4 * s))
            using (var b = new SolidBrush(bg)) g.FillPath(b, path);
            using (var b = new SolidBrush(fg)) g.DrawString(key, f, b, r.X + 3 * s, r.Y + 1 * s);
            return w;
        }

        public static Color Mix(Color a, Color b, float t) =>
            Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    /// <summary>Przycisk panelu: zaokrąglony, napis po lewej, klawisz jako plakietka po prawej.</summary>
    sealed class RoundButton : Button
    {
        public bool Main; public string Shortcut; public float UiScale = 1;
        bool _hover, _down;

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand; TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Brand.SideBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float s = UiScale;
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            Color fill = Main ? (_hover ? Brand.AccentHover : Brand.Accent) : (_hover ? Ui.Mix(Color.White, Brand.Accent, 0.10f) : Color.White);
            if (_down) fill = Ui.Mix(fill, Color.Black, 0.10f);
            Color text = Main ? Brand.AccentText : Brand.Text;
            if (!Main)   // delikatny cień pod spodem
                using (var sh = Ui.Round(new RectangleF(r.X, r.Y + 1.5f * s, r.Width, r.Height), 8 * s))
                using (var b = new SolidBrush(Color.FromArgb(28, 0, 0, 0))) g.FillPath(b, sh);
            using (var path = Ui.Round(r, 8 * s))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (!Main) using (var p = new Pen(_hover ? Brand.Accent : Brand.Border, 1)) g.DrawPath(p, path);
            }
            float right = r.Right - 10 * s;
            if (!string.IsNullOrEmpty(Shortcut))
                using (var kf = new Font(Font.FontFamily, Font.Size * 0.82f, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    Color kbg = Main ? Color.FromArgb(40, Brand.AccentText) : Ui.Mix(Brand.SideBg, Brand.Border, 0.5f);
                    right -= Ui.Key(g, Shortcut, kf, right, r.Y + r.Height / 2, Main ? Brand.AccentText : Brand.Muted, kbg, s) + 8 * s;
                }
            var tr = new RectangleF(r.X + 12 * s, r.Y, right - r.X - 12 * s, r.Height);
            // TextRenderer: zastępcze czcionki dla symboli (➤ ✉ ▣)
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(tr), text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Przycisk paska: ikona + napis, klawisz jako plakietka; włącznik ma suwak zamiast podświetlenia.</summary>
    sealed class BarButton : ToolStripButton
    {
        public string Icon, Label, Key; public bool Toggle, AlwaysLabel; public float Scale = 1;
        public static bool ShowLabels = true;

        public BarButton(string icon, string label, string key, float scale, bool toggle = false)
        {
            Icon = icon; Label = label; Key = key; Scale = scale; Toggle = toggle;
            TextAlign = ContentAlignment.MiddleLeft;
            AutoToolTip = false;
            Relabel();
        }

        public void Relabel()
        {
            Text = (ShowLabels || AlwaysLabel) && !string.IsNullOrEmpty(Label) ? (Icon + "  " + Label).Trim() : Icon;
            int left = (int)((Toggle ? 30 : 8) * Scale);
            Padding = new Padding(left, (int)(2 * Scale), (int)(8 * Scale), (int)(2 * Scale));
            Margin = new Padding((int)(2 * Scale), 0, (int)(2 * Scale), 0);
        }

        public override Size GetPreferredSize(Size constrainingSize)
        {
            var sz = base.GetPreferredSize(constrainingSize);
            if (ShowLabels && !string.IsNullOrEmpty(Key)) sz.Width += (int)(KeyWidth() + 8 * Scale);
            sz.Height = Math.Max(sz.Height, (int)((AlwaysLabel ? 30 : 34) * Scale));
            return sz;
        }

        float KeyWidth()
        {
            using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp)) using (var f = KeyFont())
                return g.MeasureString(Key, f).Width + 6 * Scale;
        }

        public Font KeyFont() => new Font(Font.FontFamily, Font.Size * 0.78f, FontStyle.Regular, Font.Unit);
    }

    /// <summary>Pasek narzędzi: zaokrąglone „pigułki”, plakietki klawiszy, suwaki włączników.</summary>
    sealed class BarRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (var b = new SolidBrush(Brand.BarBg)) e.Graphics.FillRectangle(b, e.AffectedBounds); }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var bb = e.Item as BarButton; float s = bb?.Scale ?? 1;
            var r = new RectangleF(1, 3 * s, e.Item.Width - 2, e.Item.Height - 6 * s);
            bool active = bb != null ? bb.Checked && !bb.Toggle : (e.Item as ToolStripButton)?.Checked == true;
            Color? c = active ? Brand.Accent : (e.Item.Selected ? Brand.BarHover : (Color?)null);
            if (e.Item.Pressed && !active) c = Ui.Mix(Brand.BarHover, Color.White, 0.12f);
            if (c != null) using (var path = Ui.Round(r, 7 * s)) using (var b = new SolidBrush(c.Value)) g.FillPath(b, path);
            if (bb != null && bb.Toggle)
            {
                // suwak: tor + gałka; włączony = kolor marki
                float tw = 20 * s, th = 11 * s, x = 7 * s, y = e.Item.Height / 2f - th / 2;
                using (var path = Ui.Round(new RectangleF(x, y, tw, th), th / 2))
                using (var b = new SolidBrush(bb.Checked ? Brand.Accent : Color.FromArgb(90, 94, 102))) g.FillPath(b, path);
                float k = th - 3 * s, kx = bb.Checked ? x + tw - k - 1.5f * s : x + 1.5f * s;
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, y + 1.5f * s, k, k);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var bb = e.Item as BarButton;
            bool active = bb != null && bb.Checked && !bb.Toggle;
            e.TextColor = active ? Brand.AccentText : (bb != null && bb.Toggle && !bb.Checked ? Color.FromArgb(190, 194, 200) : Color.White);
            base.OnRenderItemText(e);
            if (bb != null && BarButton.ShowLabels && !string.IsNullOrEmpty(bb.Key))
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var f = bb.KeyFont())
                    Ui.Key(g, bb.Key, f, e.Item.Width - 7 * bb.Scale, e.Item.Height / 2f,
                        active ? Brand.AccentText : Color.FromArgb(200, 204, 210),
                        active ? Color.FromArgb(45, Brand.AccentText) : Color.FromArgb(60, 255, 255, 255), bb.Scale);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int x = e.Item.Width / 2;
            using (var p = new Pen(Color.FromArgb(80, 82, 88))) e.Graphics.DrawLine(p, x, 8, x, e.Item.Height - 8);
        }
    }
}

namespace NucSnip
{
    /// <summary>Wybór z dwóch opcji obok siebie (np. rozmiar obrazu dla AI): tytuł + drobny opis w każdej.</summary>
    sealed class Segmented : Control
    {
        public string[] Titles = { "", "" }, Details = { "", "" };
        public int Selected;
        public float UiScale = 1;
        public Font DetailFont;
        public event Action<int> Changed;
        int _hover = -1;

        public Segmented()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        RectangleF Part(int i) { float w = (Width - 3) / 2f; return new RectangleF(1 + i * w, 1, w, Height - 3); }
        int At(Point p) => p.X < Width / 2 ? 0 : 1;

        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != _hover) { _hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = At(e.Location);
            if (i != Selected) { Selected = i; Invalidate(); Changed?.Invoke(i); }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; float s = UiScale;
            g.Clear(Parent?.BackColor ?? Brand.SideBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var all = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var path = Ui.Round(all, 8 * s))
            {
                using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
                using (var p = new Pen(Brand.Border)) g.DrawPath(p, path);
            }
            for (int i = 0; i < 2; i++)
            {
                var r = Part(i); r.Inflate(-3 * s, -3 * s);
                bool sel = i == Selected;
                Color? fill = sel ? Brand.Accent : (i == _hover ? Ui.Mix(Color.White, Brand.Accent, 0.10f) : (Color?)null);
                if (fill != null) using (var path = Ui.Round(r, 6 * s)) using (var b = new SolidBrush(fill.Value)) g.FillPath(b, path);
                Color fg = sel ? Brand.AccentText : Brand.Text;
                Color dim = sel ? Color.FromArgb(200, Brand.AccentText) : Brand.Muted;
                int half = (int)(r.Height / 2);
                var top = new Rectangle((int)r.X, (int)r.Y + (int)(2 * s), (int)r.Width, half);
                var bot = new Rectangle((int)r.X, (int)r.Y + half - (int)(1 * s), (int)r.Width, half);
                var fl = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                using (var bf = new Font(Font, FontStyle.Bold)) TextRenderer.DrawText(g, Titles[i], bf, top, fg, fl);
                TextRenderer.DrawText(g, Details[i], DetailFont ?? Font, bot, dim, fl);
            }
        }
    }
}
