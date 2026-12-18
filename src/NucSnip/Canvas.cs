using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using NucSnip.Core;

namespace NucSnip
{
    /// <summary>Płótno edytora: obraz dopasowany do okna + rysowanie adnotacji myszą.</summary>
    sealed class Canvas : Control
    {
        public Bitmap Image;
        public List<Annotation> Items = new List<Annotation>();
        public AnnotationKind Tool = AnnotationKind.Box;
        public string ColorHex = Palette.Red;
        public double Unit = 1;
        public int Selected = -1;
        /// <summary>Narzędzie „Przesuń” (V): lewy przycisk przesuwa zamiast rysować. Prawy przycisk przesuwa zawsze.</summary>
        public bool MoveTool;

        /// <summary>Przed dodaniem adnotacji (do cofania).</summary>
        public event Action BeforeChange;
        /// <summary>Dodano adnotację (indeks).</summary>
        public event Action<int> Added;

        Annotation _draft;
        Point _start;
        int _moving = -1; Move.Grip _grip; Point _last; bool _moved;

        public Canvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(45, 45, 48);
            Cursor = Cursors.Cross;
            TabStop = true;
        }

        // dopasowanie do okna; małe wycinki powiększamy do 2× (ostro, bez rozmywania)
        float Zoom => Image == null ? 1 : Math.Min(2f, Math.Min((Width - 40f) / Image.Width, (Height - 40f) / Image.Height));
        PointF Origin { get { float z = Zoom; return new PointF((Width - Image.Width * z) / 2, (Height - Image.Height * z) / 2); } }

        Point ToImage(Point p)
        {
            var o = Origin; float z = Zoom;
            int x = (int)Math.Round((p.X - o.X) / z), y = (int)Math.Round((p.Y - o.Y) / z);
            return new Point(Math.Max(0, Math.Min(Image.Width - 1, x)), Math.Max(0, Math.Min(Image.Height - 1, y)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (Image == null) return;
            var o = Origin; float z = Zoom;
            var state = g.Save();
            g.TranslateTransform(o.X, o.Y);
            g.ScaleTransform(z, z);
            g.InterpolationMode = z < 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(Image, 0, 0, Image.Width, Image.Height);
            var all = new List<Annotation>(Items);
            if (_draft != null) all.Add(_draft);
            Renderer.Draw(g, Image, all, Unit, Selected);
            g.Restore(state);
            if (MoveTool && Selected >= 0 && Selected < Items.Count) DrawHandles(g, Items[Selected], o, z);
            using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255))) g.DrawRectangle(pen, o.X - 1, o.Y - 1, Image.Width * z + 1, Image.Height * z + 1);
        }

        /// <summary>Najwyższa adnotacja pod punktem albo -1.</summary>
        int HitTest(Point p)
        {
            for (int i = Items.Count - 1; i >= 0; i--)
            {
                var r = Renderer.Bounds(Items[i], Unit); r.Inflate(4, 4);
                if (r.Contains(p)) return i;
            }
            return -1;
        }

        /// <summary>Tolerancja chwytu: ok. 9 pikseli ekranu niezależnie od powiększenia.</summary>
        int GripRadius => Math.Max(4, (int)(9 / Zoom));

        static Cursor CursorFor(NucSnip.Core.Move.Grip g)
        {
            switch (g)
            {
                case NucSnip.Core.Move.Grip.TopLeft: case NucSnip.Core.Move.Grip.BottomRight: return Cursors.SizeNWSE;
                case NucSnip.Core.Move.Grip.TopRight: case NucSnip.Core.Move.Grip.BottomLeft: return Cursors.SizeNESW;
                case NucSnip.Core.Move.Grip.Left: case NucSnip.Core.Move.Grip.Right: return Cursors.SizeWE;
                case NucSnip.Core.Move.Grip.Top: case NucSnip.Core.Move.Grip.Bottom: return Cursors.SizeNS;
                case NucSnip.Core.Move.Grip.A: case NucSnip.Core.Move.Grip.B: return Cursors.Cross;
                default: return Cursors.SizeAll;
            }
        }

        public void SetImage(Bitmap b) { Image = b; Invalidate(); }

        /// <summary>Uchwyty zaznaczonego znacznika w trybie V: rogi i krawędzie ramki, końce strzałki, czubek dymka.</summary>
        void DrawHandles(Graphics g, Annotation a, PointF o, float z)
        {
            var pts = new List<Point>();
            if (a.Kind == AnnotationKind.Box || a.Kind == AnnotationKind.Blur)
            {
                var r = Renderer.R(a);
                int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                pts.AddRange(new[] { new Point(r.Left, r.Top), new Point(r.Right, r.Top), new Point(r.Left, r.Bottom), new Point(r.Right, r.Bottom),
                                     new Point(cx, r.Top), new Point(cx, r.Bottom), new Point(r.Left, cy), new Point(r.Right, cy) });
            }
            else if (a.Kind == AnnotationKind.Arrow || a.Kind == AnnotationKind.Bubble)
                pts.AddRange(new[] { new Point(a.A.X, a.A.Y), new Point(a.B.X, a.B.Y) });
            int h = 4;
            foreach (var p in pts)
            {
                var sp = new PointF(o.X + p.X * z, o.Y + p.Y * z);
                var rect = new RectangleF(sp.X - h, sp.Y - h, 2 * h, 2 * h);
                g.FillRectangle(Brushes.White, rect);
                using (var pen = new Pen(Color.FromArgb(31, 111, 235), 1.5f)) g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (Image == null) return;
            var p0 = ToImage(e.Location);
            if (e.Button == MouseButtons.Right || (e.Button == MouseButtons.Left && MoveTool))
            {
                _moving = HitTest(p0);
                if (_moving >= 0)
                {
                    _grip = NucSnip.Core.Move.Pick(Items[_moving], new Pt(p0.X, p0.Y), GripRadius);
                    _last = p0; _moved = false; Selected = _moving;
                    Cursor = CursorFor(_grip); Invalidate();
                }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            _start = p0;
            var p = new Pt(_start.X, _start.Y);
            _draft = new Annotation { Kind = Tool, A = p, B = p, Color = ColorHex };
            if (Tool == AnnotationKind.Bubble) _draft.B = new Pt(p.X + (int)(90 * Unit), p.Y - (int)(50 * Unit)); // start = wskazany punkt
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_moving >= 0)
            {
                var p = ToImage(e.Location);
                if (!_moved) { BeforeChange?.Invoke(); _moved = true; }
                NucSnip.Core.Move.Apply(Items[_moving], _grip, p.X - _last.X, p.Y - _last.Y);
                _last = p; Invalidate();
                return;
            }
            if (Image != null && e.Button == MouseButtons.None)
            {
                if (MoveTool)
                {
                    var hp = ToImage(e.Location); int hit = HitTest(hp);
                    Cursor = hit >= 0 ? CursorFor(NucSnip.Core.Move.Pick(Items[hit], new Pt(hp.X, hp.Y), GripRadius)) : Cursors.Default;
                }
                else Cursor = Cursors.Cross;
            }
            if (_draft == null) return;
            var q = ToImage(e.Location);
            bool shift = (ModifierKeys & Keys.Shift) != 0;
            if (_draft.Kind == AnnotationKind.Step || _draft.Kind == AnnotationKind.Text) _draft.A = new Pt(q.X, q.Y);
            else if (_draft.Kind == AnnotationKind.Bubble)
            {
                // jak strzałka: zaczynasz na wskazanym punkcie, puszczasz tam, gdzie ma stać dymek
                if (Distance(_start, q) > 8)
                {
                    if (shift) q = Constrain(_start, q, true);
                    _draft.B = new Pt(q.X, q.Y);
                }
            }
            else if (_draft.Kind == AnnotationKind.Arrow)
            {
                // zaczynasz na wskazanym punkcie (grot), puszczasz tam, gdzie ma stać numer
                if (shift) q = Constrain(_start, q, true);
                _draft.B = new Pt(_start.X, _start.Y);
                _draft.A = new Pt(q.X, q.Y);
            }
            else
            {
                if (shift) q = Constrain(_start, q, false);
                _draft.B = new Pt(q.X, q.Y);
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_moving >= 0) { if (_moving < Items.Count) NucSnip.Core.Move.Finish(Items[_moving]); _moving = -1; Cursor = MoveTool ? Cursors.Default : Cursors.Cross; Invalidate(); return; }
            if (_draft == null) return;
            var d = _draft; _draft = null;
            bool point = d.Kind == AnnotationKind.Step || d.Kind == AnnotationKind.Text || d.Kind == AnnotationKind.Bubble;
            var r = Renderer.R(d);
            if (!point && r.Width < 4 && r.Height < 4) { Invalidate(); return; } // zwykły klik – nic
            BeforeChange?.Invoke();
            Items.Add(d);
            Selected = Items.Count - 1;
            Invalidate();
            Added?.Invoke(Items.Count - 1);
        }

        static int Distance(Point a, Point b) => (int)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>Shift: kwadrat dla ramki/rozmycia, linia co 45° dla strzałki.</summary>
        static Point Constrain(Point a, Point b, bool arrow)
        {
            int dx = b.X - a.X, dy = b.Y - a.Y;
            if (!arrow) { int m = Math.Max(Math.Abs(dx), Math.Abs(dy)); return new Point(a.X + Math.Sign(dx) * m, a.Y + Math.Sign(dy) * m); }
            double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
            double len = Math.Sqrt(dx * dx + dy * dy);
            return new Point(a.X + (int)(Math.Cos(ang) * len), a.Y + (int)(Math.Sin(ang) * len));
        }
    }
}
