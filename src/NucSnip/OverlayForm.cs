using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NucSnip
{
    /// <summary>
    /// Zamrożony obraz wszystkich monitorów. Najedź na okno – podświetli się, kliknij, żeby je wziąć.
    /// Przeciągnij, żeby zaznaczyć obszar; z Ctrl – dowolny kształt. Esc – anuluj. Prawy klik – zacznij od nowa.
    /// </summary>
    sealed class OverlayForm : Form
    {
        readonly Bitmap _screen;               // cały pulpit wirtualny w pikselach fizycznych
        readonly Rectangle _virtual;           // jego położenie na ekranie
        readonly List<Native.WindowInfo> _windows;
        Point _down, _cur;                     // współrzędne obrazu
        bool _dragging;
        List<Point> _free;                     // punkty kształtu rysowanego z Ctrl; null = prostokąt
        Native.WindowInfo _hover;

        public Rectangle Selection { get; private set; }   // współrzędne obrazu
        /// <summary>Obrys dowolnego kształtu (współrzędne obrazu) albo null, gdy wybrano prostokąt lub okno.</summary>
        public Point[] FreeShape { get; private set; }
        public Native.WindowInfo Window { get; private set; }
        /// <summary>Enter bez zaznaczania = otwórz przeglądarkę zrzutów (ostatnie zdjęcie).</summary>
        public bool BrowseRequested { get; private set; }
        /// <summary>Ctrl+Z bez zaznaczania = wróć do ostatniego opisu (po pomyłkowym Enterze, złym skrócie, Esc).</summary>
        public bool RestoreRequested { get; private set; }

        public OverlayForm(Bitmap screen, Rectangle virtualScreen, List<Native.WindowInfo> windows)
        {
            _screen = screen; _virtual = virtualScreen; _windows = windows;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = virtualScreen;
            TopMost = true; ShowInTaskbar = false; KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            Text = Brand.Id;
        }

        protected override void WndProc(ref Message m)
        {
            // nakładka ma zostać dokładnie na pulpicie – ignorujemy przeskalowanie przy innej skali monitora
            if (m.Msg == Native.WM_DPICHANGED) { m.Result = IntPtr.Zero; return; }
            base.WndProc(ref m);
        }

        static volatile OverlayForm _open;   // nakładka na ekranie (czyta ją hak klawiatury z własnego wątku)

        /// <summary>
        /// Hak klawiatury: Esc/Enter/Ctrl+Z, gdy nakładka jest otwarta – trafia do niej, gdziekolwiek jest fokus.
        /// Bez tego przy drugim zrzucie z otwartego edytora klawisze szły do ukrytego okna WebView2 i z zaznaczania
        /// nie dało się wyjść. true = klawisz przejęty.
        /// </summary>
        public static bool HookKey(Keys key)
        {
            var f = _open;
            if (f == null || f.IsDisposed || !f.IsHandleCreated) return false;
            try { f.BeginInvoke((Action)(() => f.Key(key))); return true; }
            catch { return false; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = _virtual;
            _open = this;
            TakeFocus();
            BeginInvoke((Action)TakeFocus);      // drugi raz, gdy Windows skończy przełączać okna
            UpdateHover(PointToClient(Cursor.Position));
        }

        void TakeFocus()
        {
            if (IsDisposed) return;
            Activate();
            Native.SetForegroundWindow(Handle);
            Focus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_open == this) _open = null;
            base.OnFormClosed(e);
        }

        bool Key(Keys keyData)
        {
            if (DialogResult != DialogResult.None || IsDisposed) return true;
            if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
            if (keyData == Keys.Enter) { BrowseRequested = true; DialogResult = DialogResult.Cancel; return true; }
            if (keyData == (Keys.Control | Keys.Z)) { RestoreRequested = true; DialogResult = DialogResult.Cancel; return true; }
            return false;
        }

        Point ToImage(Point client) => client; // forma leży dokładnie na pulpicie wirtualnym

        void UpdateHover(Point p)
        {
            _cur = ToImage(p);
            var screenPt = new Point(_cur.X + _virtual.X, _cur.Y + _virtual.Y);
            _hover = null;
            foreach (var w in _windows) if (w.Bounds.Contains(screenPt)) { _hover = w; break; }
        }

        Rectangle DragRect() => Rectangle.FromLTRB(Math.Min(_down.X, _cur.X), Math.Min(_down.Y, _cur.Y),
                                                   Math.Max(_down.X, _cur.X), Math.Max(_down.Y, _cur.Y));

        Rectangle Around(List<Point> shape)
        {
            int l = shape[0].X, t = shape[0].Y, r = l, b = t;
            foreach (var p in shape) { l = Math.Min(l, p.X); t = Math.Min(t, p.Y); r = Math.Max(r, p.X); b = Math.Max(b, p.Y); }
            return Rectangle.Intersect(Rectangle.FromLTRB(l, t, r, b), new Rectangle(Point.Empty, _screen.Size));
        }

        Rectangle HoverRect()
        {
            if (_hover == null) return Rectangle.Empty;
            var r = _hover.Bounds; r.Offset(-_virtual.X, -_virtual.Y);
            r.Intersect(new Rectangle(Point.Empty, _screen.Size));
            return r;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { _dragging = false; _free = null; Invalidate(); return; }
            if (e.Button != MouseButtons.Left) return;
            _down = _cur = ToImage(e.Location); _dragging = true;
            _free = (ModifierKeys & Keys.Control) != 0 ? new List<Point> { _down } : null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            UpdateHover(e.Location);
            if (_dragging && _free != null && _free[_free.Count - 1] != _cur) _free.Add(_cur);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !_dragging) return;
            _dragging = false;
            var shape = _free; _free = null;
            var r = shape != null ? Around(shape) : DragRect();
            bool picked = r.Width >= 5 || r.Height >= 5;
            if (!picked)
            {
                // klik = całe okno pod kursorem (albo cały monitor, gdy pod spodem pulpit)
                r = HoverRect();
                Window = _hover;
                if (r.IsEmpty) r = MonitorRect(_cur);
            }
            else
            {
                // okno w środku zaznaczenia – do opisu, skąd pochodzi zrzut
                var c = new Point(r.X + r.Width / 2 + _virtual.X, r.Y + r.Height / 2 + _virtual.Y);
                foreach (var w in _windows) if (w.Bounds.Contains(c)) { Window = w; break; }
            }
            if (r.Width < 2 || r.Height < 2) return;
            if (picked && shape != null && shape.Count > 2) FreeShape = shape.ToArray();
            Selection = r;
            DialogResult = DialogResult.OK;
        }

        Rectangle MonitorRect(Point img)
        {
            var s = Screen.FromPoint(new Point(img.X + _virtual.X, img.Y + _virtual.Y)).Bounds;
            s.Offset(-_virtual.X, -_virtual.Y);
            return s;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Key(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(_screen, 0, 0, _screen.Width, _screen.Height);
            bool shape = _dragging && _free != null;
            Rectangle hi = shape ? Around(_free) : _dragging ? DragRect() : HoverRect();
            using (var path = new GraphicsPath(FillMode.Winding))
            {
                if (shape && _free.Count > 2) path.AddPolygon(_free.ToArray());
                using (var dim = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                using (var region = new Region(new Rectangle(Point.Empty, _screen.Size)))
                {
                    if (shape) region.Exclude(path); else if (!hi.IsEmpty) region.Exclude(hi);
                    g.FillRegion(dim, region);
                }
                using (var pen = new Pen(Color.FromArgb(255, 31, 111, 235), 2))
                    if (shape) g.DrawPath(pen, path); else if (!hi.IsEmpty) g.DrawRectangle(pen, hi);
            }

            // podpowiedź i rozmiar
            string info = _dragging ? hi.Width + " × " + hi.Height
                        : (_hover != null ? Short(_hover.App, _hover.Title) + " – klik: okno · przeciągnij: obszar · z Ctrl: dowolny kształt · Enter: przeglądaj · Ctrl+Z: wróć do opisu · Esc"
                                          : "Przeciągnij, żeby zaznaczyć obszar, z Ctrl – dowolny kształt; Enter – przeglądaj zrzuty; Ctrl+Z – wróć do ostatniego opisu; Esc anuluje");
            using (var f = new Font("Segoe UI", 14f * (float)Native.ScaleAt(Cursor.Position), FontStyle.Regular, GraphicsUnit.Pixel))
            {
                var size = g.MeasureString(info, f);
                var at = new PointF(_cur.X + 18, _cur.Y + 22);
                if (at.X + size.Width > _screen.Width) at.X = _cur.X - size.Width - 18;
                if (at.Y + size.Height > _screen.Height) at.Y = _cur.Y - size.Height - 22;
                using (var bg = new SolidBrush(Color.FromArgb(220, 20, 20, 20))) g.FillRectangle(bg, at.X - 4, at.Y - 2, size.Width + 8, size.Height + 4);
                g.DrawString(info, f, Brushes.White, at);
            }
            DrawLoupe(g);
        }

        /// <summary>Lupa 8× przy kursorze – do dokładnego kadru.</summary>
        void DrawLoupe(Graphics g)
        {
            const int src = 15, zoom = 8; int size = src * zoom;
            var from = new Rectangle(_cur.X - src / 2, _cur.Y - src / 2, src, src);
            var at = new Rectangle(_cur.X + 18, _cur.Y - size - 18, size, size);
            if (at.Right > _screen.Width) at.X = _cur.X - size - 18;
            if (at.Y < 0) at.Y = _cur.Y + 60;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_screen, at, from, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            using (var pen = new Pen(Color.White, 2)) g.DrawRectangle(pen, at);
            using (var pen = new Pen(Color.FromArgb(200, 229, 38, 43), 1))
            {
                int c = at.X + size / 2, m = at.Y + size / 2;
                g.DrawRectangle(pen, c - zoom / 2, m - zoom / 2, zoom, zoom);
            }
        }

        static string Short(string app, string title)
        {
            string s = string.IsNullOrWhiteSpace(title) ? app : (string.IsNullOrWhiteSpace(app) ? title : app + " – " + title);
            return s != null && s.Length > 60 ? s.Substring(0, 57) + "…" : s;
        }
    }
}
