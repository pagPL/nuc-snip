using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using NucSnip.Core;

namespace NucSnip
{
    /// <summary>Rysuje adnotacje na obrazie. „unit” = rozmiar zależny od skali ekranu, żeby po zmniejszeniu dla
    /// agenta numery i linie były tak samo czytelne jak na ekranie.</summary>
    static class Renderer
    {
        public static Color C(string hex)
        {
            try { return ColorTranslator.FromHtml(hex); } catch { return Color.Red; }
        }

        public static Bitmap Burn(Bitmap source, IList<Annotation> items, double unit)
        {
            var bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(source, 0, 0, source.Width, source.Height);
                Draw(g, source, items, unit, -1);
            }
            return bmp;
        }

        /// <param name="selected">indeks zaznaczonej adnotacji (obwódka w edytorze) albo -1</param>
        public static void Draw(Graphics g, Bitmap source, IList<Annotation> items, double unit, int selected)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Numbering.Renumber(items);
            // rozmycie najpierw, żeby nic go nie przykryło
            foreach (var a in items) if (a.Kind == AnnotationKind.Blur) Blur(g, source, R(a), unit);
            for (int i = 0; i < items.Count; i++)
            {
                var a = items[i];
                if (a.Kind == AnnotationKind.Blur) continue;
                var col = C(a.Color);
                float w = (float)(3 * unit);
                switch (a.Kind)
                {
                    case AnnotationKind.Box:
                        using (var pen = new Pen(col, w)) g.DrawRectangle(pen, R(a));
                        Badge(g, a.Number, OutsideCorner(R(a), source, unit), col, unit);
                        break;
                    case AnnotationKind.Arrow:
                        using (var pen = new Pen(col, w))
                        {
                            pen.CustomEndCap = new AdjustableArrowCap(4, 4, true);
                            g.DrawLine(pen, a.A.X, a.A.Y, a.B.X, a.B.Y);
                        }
                        Badge(g, a.Number, new PointF(a.A.X, a.A.Y), col, unit);
                        break;
                    case AnnotationKind.Step:
                        Badge(g, a.Number, new PointF(a.A.X, a.A.Y), col, unit);
                        break;
                    case AnnotationKind.Bubble:
                        Bubble(g, a, col, unit);
                        break;
                    case AnnotationKind.Text:
                        Label(g, a.Note, new PointF(a.A.X, a.A.Y), col, unit);
                        break;
                }
                if (i == selected)
                    using (var pen = new Pen(Color.FromArgb(160, 0, 120, 255), 1) { DashStyle = DashStyle.Dash })
                    {
                        var r = Bounds(a, unit); r.Inflate(4, 4); g.DrawRectangle(pen, r);
                    }
            }
        }

        public static Rectangle R(Annotation a) =>
            Rectangle.FromLTRB(Math.Min(a.A.X, a.B.X), Math.Min(a.A.Y, a.B.Y), Math.Max(a.A.X, a.B.X), Math.Max(a.A.Y, a.B.Y));

        /// <summary>Przybliżony obszar adnotacji – do zaznaczania myszą.</summary>
        public static Rectangle Bounds(Annotation a, double unit)
        {
            int r = (int)(14 * unit);
            switch (a.Kind)
            {
                case AnnotationKind.Step: return new Rectangle(a.A.X - r, a.A.Y - r, 2 * r, 2 * r);
                case AnnotationKind.Text: return new Rectangle(a.A.X, a.A.Y, (int)(Math.Max(40, (a.Note ?? "").Length * 8) * unit), (int)(22 * unit));
                case AnnotationKind.Bubble:
                    var b = BubbleRect(a, unit); return Rectangle.Union(Rectangle.Round(b), new Rectangle(a.A.X - r, a.A.Y - r, 2 * r, 2 * r));
                default: var x = R(a); x.Inflate(r / 2, r / 2); return x;
            }
        }

        /// <summary>Numer ramki na zewnątrz lewego górnego narożnika, żeby nie zasłaniał treści (przy krawędzi obrazu – do środka).</summary>
        static PointF OutsideCorner(Rectangle r, Bitmap img, double unit)
        {
            float rad = (float)(11 * unit), off = rad + (float)(2 * unit);
            float x = r.Left - off, y = r.Top - off;
            if (x < rad) x = r.Left + off;
            if (y < rad) y = r.Top + off;
            if (img != null) { x = Math.Min(x, img.Width - rad); y = Math.Min(y, img.Height - rad); }
            return new PointF(x, y);
        }

        static Font F(double unit, FontStyle st = FontStyle.Bold) => new Font("Segoe UI", (float)(11 * unit), st, GraphicsUnit.Pixel);

        static void Badge(Graphics g, int n, PointF c, Color col, double unit)
        {
            if (n <= 0) return;
            float r = (float)(11 * unit);
            var rect = new RectangleF(c.X - r, c.Y - r, 2 * r, 2 * r);
            using (var b = new SolidBrush(col)) g.FillEllipse(b, rect);
            using (var p = new Pen(Color.White, (float)(1.5 * unit))) g.DrawEllipse(p, rect);
            using (var f = F(unit * 1.15))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(n.ToString(), f, Brushes.White, rect, sf);
        }

        static void Label(Graphics g, string text, PointF at, Color col, double unit)
        {
            if (string.IsNullOrWhiteSpace(text)) text = "…";
            using (var f = F(unit * 1.3))
            {
                var size = g.MeasureString(text, f);
                var bg = new RectangleF(at.X - 3, at.Y - 2, size.Width + 6, size.Height + 4);
                using (var b = new SolidBrush(Color.FromArgb(215, 255, 255, 255))) g.FillRectangle(b, bg);
                using (var b = new SolidBrush(col)) g.DrawString(text, f, b, at);
            }
        }

        public static RectangleF BubbleRect(Annotation a, double unit)
        {
            string text = string.IsNullOrWhiteSpace(a.Note) ? "…" : a.Note;
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
            using (var f = F(unit, FontStyle.Regular))
            {
                var size = g.MeasureString(text, f, (int)(240 * unit));
                float pad = (float)(8 * unit);
                float w = size.Width + 2 * pad, h = size.Height + 2 * pad;
                return new RectangleF(a.B.X - w / 2, a.B.Y - h / 2, w, h);
            }
        }

        static void Bubble(Graphics g, Annotation a, Color col, double unit)
        {
            var rect = BubbleRect(a, unit);
            float pad = (float)(8 * unit);
            var center = new PointF(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            // ogonek: trójkąt od dymka do wskazanego punktu
            var dx = a.A.X - center.X; var dy = a.A.Y - center.Y;
            var len = (float)Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            float bw = (float)(9 * unit);
            var nx = -dy / len * bw; var ny = dx / len * bw;
            var tail = new[] { new PointF(center.X + nx, center.Y + ny), new PointF(a.A.X, a.A.Y), new PointF(center.X - nx, center.Y - ny) };
            using (var path = Rounded(rect, (float)(8 * unit)))
            using (var fill = new SolidBrush(Color.White))
            using (var pen = new Pen(col, (float)(2 * unit)))
            {
                g.FillPolygon(fill, tail); g.DrawPolygon(pen, tail);
                g.FillPath(fill, path); g.DrawPath(pen, path);
                g.FillPolygon(fill, new[] { tail[0], center, tail[2] }); // zakrywa łączenie ogonka
            }
            string text = string.IsNullOrWhiteSpace(a.Note) ? "…" : a.Note;
            using (var f = F(unit, FontStyle.Regular))
                g.DrawString(text, f, Brushes.Black, new RectangleF(rect.X + pad, rect.Y + pad, rect.Width - pad, rect.Height - pad));
            Badge(g, a.Number, new PointF(rect.X, rect.Y), col, unit);
        }

        static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        /// <summary>Mozaika: obszar zmniejszony ~12× i powiększony bez wygładzania – tekstu nie da się odczytać.</summary>
        static void Blur(Graphics g, Bitmap src, Rectangle r, double unit)
        {
            r.Intersect(new Rectangle(0, 0, src.Width, src.Height));
            if (r.Width < 2 || r.Height < 2) return;
            int cell = Math.Max(6, (int)(10 * unit));
            int sw = Math.Max(1, r.Width / cell), sh = Math.Max(1, r.Height / cell);
            using (var small = new Bitmap(sw, sh))
            {
                using (var gs = Graphics.FromImage(small))
                {
                    gs.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    gs.DrawImage(src, new Rectangle(0, 0, sw, sh), r, GraphicsUnit.Pixel);
                }
                var state = g.Save();
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.SmoothingMode = SmoothingMode.None;
                g.DrawImage(small, r, new Rectangle(0, 0, sw, sh), GraphicsUnit.Pixel);
                g.Restore(state);
            }
        }

        /// <summary>Dla ludzi (Teams, mail): pod obrazem biały pasek z listą uwag – działa w każdym programie.</summary>
        public static Bitmap WithLegend(Bitmap img, string text, double unit)
        {
            if (string.IsNullOrWhiteSpace(text)) return (Bitmap)img.Clone();
            using (var f = new Font("Segoe UI", (float)(13 * unit), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var tmp = new Bitmap(1, 1))
            using (var gm = Graphics.FromImage(tmp))
            {
                int pad = (int)(12 * unit);
                int w = Math.Max(img.Width, (int)(420 * unit));
                var size = gm.MeasureString(text, f, w - 2 * pad);
                int h = (int)Math.Ceiling(size.Height) + 2 * pad;
                var b = new Bitmap(w, img.Height + h, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.White);
                    g.DrawImage(img, 0, 0, img.Width, img.Height);
                    using (var pen = new Pen(Color.FromArgb(200, 200, 206))) g.DrawLine(pen, 0, img.Height, w, img.Height);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    using (var br = new SolidBrush(Color.FromArgb(30, 30, 34)))
                        g.DrawString(text, f, br, new RectangleF(pad, img.Height + pad, w - 2 * pad, h - pad));
                }
                return b;
            }
        }

        public static Bitmap Resize(Bitmap src, int w, int h)
        {
            if (w == src.Width && h == src.Height) return (Bitmap)src.Clone();
            var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, w, h));
            }
            return b;
        }
    }
}
