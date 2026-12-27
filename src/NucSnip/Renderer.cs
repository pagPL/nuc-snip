using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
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
            // (i zmiany samego zrzutu: wycięte miejsca i przeniesione fragmenty – kolejno, jak w edytorze)
            using (var layers = Layers(source, items, unit))
                if (layers != null) g.DrawImage(layers, 0, 0, layers.Width, layers.Height);
                else foreach (var a in items) if (a.Kind == AnnotationKind.Blur) Blur(g, source, R(a), unit);
            for (int i = 0; i < items.Count; i++)
            {
                var a = items[i];
                var col = C(a.Color);
                float w = (float)(a.LineWidth * unit);
                if (a.IsShape) Shape(g, a, col, w, unit);
                if (a.IsLine)
                {
                    for (int j = 0; j < i; j++) HopsOver(g, items[j], a, unit);
                    Dots(g, a, 0, unit);
                    if (a.Id > 0) for (int j = 0; j < i; j++) Dots(g, items[j], a.Id, unit);
                }
                switch (a.Kind)
                {
                    case AnnotationKind.Box:
                        using (var pen = new Pen(col, w)) g.DrawRectangle(pen, R(a));
                        Badge(g, a.Number, OutsideCorner(R(a), source, unit), col, unit);
                        break;
                    case AnnotationKind.Arrow:
                        using (var pen = new Pen(col, w))
                        {
                            float cap = (float)(HeadLength(a) * unit) / w;
                            pen.CustomEndCap = new AdjustableArrowCap(cap, cap, true);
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

        /// <summary>
        /// Zrzut po wycięciach, przeniesieniach i rozmyciach, w kolejności rysowania; null, gdy fragmentów nikt nie ruszał.
        /// Rozmycie bierze piksele z tego, co już przeniesiono – przesunięte hasło pod rozmyciem nie wyjdzie na wierzch.
        /// </summary>
        static Bitmap Layers(Bitmap source, IList<Annotation> items, double unit)
        {
            bool any = false;
            foreach (var a in items) any |= a.Kind == AnnotationKind.Erase || a.Kind == AnnotationKind.Patch;
            if (!any) return null;
            var bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(source, 0, 0, source.Width, source.Height);
                foreach (var a in items)
                    if (a.Kind == AnnotationKind.Erase) using (var b = new SolidBrush(C(a.Color))) g.FillRectangle(b, R(a));
                    else if (a.Kind == AnnotationKind.Patch) Patch(g, a);
                    else if (a.Kind == AnnotationKind.Blur) { g.Flush(); using (var now = (Bitmap)bmp.Clone()) Blur(g, now, R(a), unit); }
            }
            return bmp;
        }

        static void Patch(Graphics g, Annotation a)
        {
            var r = R(a);
            if (string.IsNullOrEmpty(a.Data) || r.Width < 1 || r.Height < 1) return;
            try
            {
                using (var ms = new System.IO.MemoryStream(Convert.FromBase64String(a.Data)))
                using (var img = new Bitmap(ms))
                using (var attr = new ImageAttributes())
                {
                    attr.SetWrapMode(WrapMode.TileFlipXY);   // bez półprzezroczystej obwódki przy zmianie rozmiaru
                    var state = g.Save();
                    g.InterpolationMode = img.Width == r.Width && img.Height == r.Height ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(img, r, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attr);
                    g.Restore(state);
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is ArgumentException) { /* uszkodzony zapis – reszta zrzutu i tak się rysuje */ }
        }

        /// <summary>Długość grotu w punktach: przy grubości 3 jak dotąd 12, cienkie linie nie gubią grotu.</summary>
        static double HeadLength(Annotation a) => 6 + 2 * a.LineWidth;

        /// <summary>Krycie zakreślacza – to samo w editor.html. Tekst pod spodem zostaje czytelny na jasnym i ciemnym tle.</summary>
        const int HighlightAlpha = 97;

        static void Shape(Graphics g, Annotation a, Color col, float w, double unit)
        {
            if (a.Kind == AnnotationKind.Highlight)
            {
                // napis tylko w tekście dla AI – na obrazie zasłoniłby zakreślone słowa
                using (var pen = new Pen(Color.FromArgb(HighlightAlpha, col), (float)(a.HighlightWidth * unit)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, Vertices(a));
                return;
            }
            using (var pen = new Pen(col, w) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var fill = new SolidBrush(a.Fill == NucSnip.Core.FillMode.Light ? Color.FromArgb(56, col) : col))
            {
                if (a.IsLine)
                {
                    var pts = Vertices(a);
                    int n = pts.Length - 1;
                    float head = (float)(HeadLength(a) * unit);
                    PointF start = pts[0], end = pts[n];
                    float dot = (float)(a.DotRadius * unit), ra = a.AtA > 0 ? dot : 0, rb = a.AtB > 0 ? dot : 0;   // grot kończy się na brzegu kropki
                    if (a.Kind != AnnotationKind.Line) end = Head(g, fill, Beside(pts[n], pts[n - 1], rb), pts[n - 1], head);
                    if (a.Kind == AnnotationKind.DoubleArrow) start = Head(g, fill, Beside(pts[0], pts[1], ra), pts[1], head);
                    if (a.Hops != null)
                    {
                        var path = LinePath.WithHops(a);
                        if (a.Kind != AnnotationKind.Line) LinePath.CutEnd(path, head + rb, new LinePath.P(end.X, end.Y));
                        if (a.Kind == AnnotationKind.DoubleArrow) { path.Reverse(); LinePath.CutEnd(path, head + ra, new LinePath.P(start.X, start.Y)); }
                        g.DrawLines(pen, path.ConvertAll(p => new PointF((float)p.X, (float)p.Y)).ToArray());
                        if (!string.IsNullOrWhiteSpace(a.Note)) ShapeText(g, a, col, unit);
                        return;
                    }
                    pts[0] = start; pts[n] = end;
                    if (LinePath.IsCurve(a)) g.DrawBezier(pen, pts[0], pts[1], pts[2], pts[3]);
                    else g.DrawLines(pen, pts);
                }
                else if (a.Kind == AnnotationKind.Polyline)
                {
                    var pts = Vertices(a);
                    if (a.Closed && pts.Length > 2)
                    {
                        if (a.Fill != NucSnip.Core.FillMode.None) g.FillPolygon(fill, pts);
                        g.DrawPolygon(pen, pts);
                    }
                    else g.DrawLines(pen, pts);
                }
                else
                {
                    var r = R(a);
                    using (var path = Outline(a.Kind, r, (float)(10 * unit)))
                    {
                        if (a.Fill != NucSnip.Core.FillMode.None) g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(a.Note)) ShapeText(g, a, col, unit);
        }

        /// <summary>Mostki wcześniejszej linii na wierzch linii, którą właśnie narysowano.</summary>
        static void HopsOver(Graphics g, Annotation hopping, Annotation crossed, double unit)
        {
            foreach (var arc in LinePath.ArcsOver(hopping, crossed))
                using (var pen = new Pen(C(hopping.Color), (float)(hopping.LineWidth * unit)) { LineJoin = LineJoin.Round })
                    g.DrawLines(pen, arc.ConvertAll(p => new PointF((float)p.X, (float)p.Y)).ToArray());
        }

        /// <summary>Kropki połączeń łącznika; only > 0 – tylko te na łączniku o tym Id (narysowanym później).</summary>
        static void Dots(Graphics g, Annotation a, int only, double unit)
        {
            if (!a.IsLine) return;
            float r = (float)(a.DotRadius * unit);
            using (var b = new SolidBrush(C(a.Color)))
            {
                if (a.AtA > 0 && (only == 0 || a.GlueA == only)) g.FillEllipse(b, a.A.X - r, a.A.Y - r, 2 * r, 2 * r);
                if (a.AtB > 0 && (only == 0 || a.GlueB == only)) g.FillEllipse(b, a.B.X - r, a.B.Y - r, 2 * r, 2 * r);
            }
        }

        static PointF Beside(PointF tip, PointF from, float d)
        {
            float len = (float)Math.Max(1, Math.Sqrt((tip.X - from.X) * (tip.X - from.X) + (tip.Y - from.Y) * (tip.Y - from.Y)));
            return new PointF(tip.X - (tip.X - from.X) / len * d, tip.Y - (tip.Y - from.Y) / len * d);
        }

        static PointF[] Vertices(Annotation a)
        {
            if (a.Points == null || a.Points.Count < 2) return new[] { new PointF(a.A.X, a.A.Y), new PointF(a.B.X, a.B.Y) };
            return a.Points.ConvertAll(p => new PointF(p.X, p.Y)).ToArray();
        }

        /// <summary>Grot w punkcie tip, skierowany od punktu from; zwraca miejsce, gdzie kończy się linia.</summary>
        static PointF Head(Graphics g, Brush b, PointF tip, PointF from, float head)
        {
            float len = (float)Math.Max(1, Math.Sqrt((tip.X - from.X) * (tip.X - from.X) + (tip.Y - from.Y) * (tip.Y - from.Y)));
            float ux = (tip.X - from.X) / len, uy = (tip.Y - from.Y) / len;
            float x = tip.X - ux * head, y = tip.Y - uy * head, h = head / 2;
            g.FillPolygon(b, new[] { tip, new PointF(x - uy * h, y + ux * h), new PointF(x + uy * h, y - ux * h) });
            return new PointF(x, y);
        }

        static GraphicsPath Outline(AnnotationKind k, Rectangle r, float radius)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            var p = new GraphicsPath();
            switch (k)
            {
                case AnnotationKind.Ellipse: p.AddEllipse(r); return p;
                case AnnotationKind.Diamond: p.AddPolygon(new[] { new PointF(cx, r.Top), new PointF(r.Right, cy), new PointF(cx, r.Bottom), new PointF(r.Left, cy) }); return p;
                case AnnotationKind.Triangle: p.AddPolygon(new[] { new PointF(cx, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) }); return p;
                case AnnotationKind.RoundRect:
                    float rad = Math.Min(radius, Math.Min(r.Width, r.Height) / 2f);
                    if (rad >= 1) { p.Dispose(); return Rounded(r, rad); }
                    break;
            }
            p.AddRectangle(r); return p;
        }

        /// <summary>Napis na środku kształtu (jak w Visio); bez pełnego wypełnienia – na jasnym tle, żeby był czytelny na zrzucie.</summary>
        static void ShapeText(Graphics g, Annotation a, Color col, double unit)
        {
            var r = R(a);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            if (a.Kind == AnnotationKind.Triangle) cy += r.Height / 6f;
            bool line = a.IsLine || (a.Kind == AnnotationKind.Polyline && !a.Closed);
            if (line) { var m = LinePath.Middle(a); cx = (float)m.X; cy = (float)m.Y; }
            double share = a.Kind == AnnotationKind.Diamond || a.Kind == AnnotationKind.Triangle ? 0.55 : a.Kind == AnnotationKind.Ellipse ? 0.75 : 0.92;
            int max = (int)Math.Max(60 * unit, line ? 200 * unit : r.Width * share);
            bool solid = a.Fill == NucSnip.Core.FillMode.Solid && !line;
            using (var f = F(unit * 1.2))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                string text = a.Note.Trim();
                var size = g.MeasureString(text, f, max, sf);
                var box = new RectangleF(cx - size.Width / 2 - 1, cy - size.Height / 2 - 1, size.Width + 2, size.Height + 2);
                if (!solid) using (var b = new SolidBrush(Color.FromArgb(215, 255, 255, 255))) g.FillRectangle(b, box);
                bool dark = col.R * 0.299 + col.G * 0.587 + col.B * 0.114 < 150;
                using (var b = new SolidBrush(solid && dark ? Color.White : Color.FromArgb(17, 17, 17))) g.DrawString(text, f, b, box, sf);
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
                case AnnotationKind.Line:
                case AnnotationKind.PlainArrow:
                case AnnotationKind.DoubleArrow:
                case AnnotationKind.Polyline:
                    var p = LinePath.Flatten(a);
                    var l = Rectangle.FromLTRB((int)p.Min(q => q.X), (int)p.Min(q => q.Y), (int)p.Max(q => q.X), (int)p.Max(q => q.Y));
                    l.Inflate(r / 2, r / 2); return l;
                case AnnotationKind.Highlight:
                    var h = R(a); int half = (int)Math.Ceiling(a.HighlightWidth * unit / 2); h.Inflate(half, half); return h;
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
            // biały kolor: numer i obwódka ciemne, żeby było je widać
            var ink = col.R * 0.299 + col.G * 0.587 + col.B * 0.114 > 215 ? Color.FromArgb(17, 17, 17) : Color.White;
            using (var p = new Pen(ink, (float)(1.5 * unit))) g.DrawEllipse(p, rect);
            using (var f = F(unit * 1.15))
            using (var tb = new SolidBrush(ink))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(n.ToString(), f, tb, rect, sf);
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

        /// <summary>To, co widać na zrzucie po przeniesieniach i wycięciach, bez znaczników – do czytania tekstu.</summary>
        public static Bitmap Flat(Bitmap source, IList<Annotation> items, double unit) => Layers(source, items, unit) ?? (Bitmap)source.Clone();

        /// <summary>Zrzut bez oznaczeń; rozmycia zostają, bo zasłaniają dane.</summary>
        public static Bitmap Original(Bitmap source, IList<Annotation> items, double unit) => Burn(source, OriginalView.Blurs(items), unit);

        /// <summary>Dwie wersje tego samego rozmiaru w jednym obrazie, z podpisami.</summary>
        public static Bitmap Pair(Bitmap marked, Bitmap original, double unit)
        {
            int cap = (int)Math.Round(OriginalView.Caption * unit);
            var p = OriginalView.Pair(marked.Width, marked.Height, cap);
            var b = new Bitmap(p.Width, p.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            using (var f = new Font("Segoe UI", (float)(13 * unit), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bar = new SolidBrush(Color.FromArgb(48, 50, 56)))
            using (var fmt = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                g.Clear(Color.White);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                void Part(Bitmap img, int x, int y, string caption)
                {
                    var r = new Rectangle(x, y - cap, img.Width, cap);
                    g.FillRectangle(bar, r);
                    g.DrawString(caption, f, Brushes.White, new RectangleF(r.X + cap / 4f, r.Y, r.Width - cap / 4f, r.Height), fmt);
                    g.DrawImage(img, x, y, img.Width, img.Height);
                }
                Part(marked, 0, cap, "z uwagami");
                Part(original, p.X2, p.Y2, "oryginał");
            }
            return b;
        }

        /// <summary>Zaznaczenie w dowolnym kształcie: prostokąt wokół niego, a poza kształtem biało.</summary>
        public static Bitmap CutShape(Bitmap screen, Rectangle area, Point[] shape)
        {
            var b = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            using (var path = new GraphicsPath(System.Drawing.Drawing2D.FillMode.Winding))
            {
                g.Clear(Color.White);
                g.TranslateTransform(-area.X, -area.Y);
                path.AddPolygon(shape);
                g.SetClip(path);
                g.DrawImage(screen, area, area, GraphicsUnit.Pixel);
            }
            return b;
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
