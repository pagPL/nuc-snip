using System;
using System.Collections.Generic;
using System.Linq;

namespace NucSnip.Core
{
    /// <summary>Tryb porównania: drugi zrzut dokładany obok albo pod pierwszym – tak, żeby całość była jak największa na ekranie.</summary>
    public static class Compose
    {
        public const int Gap = 12;

        public struct Placement
        {
            public bool SideBySide;
            public int Width, Height;   // całość
            public int X2, Y2;          // gdzie trafia drugi obraz
        }

        public static Placement Place(int w1, int h1, int w2, int h2, int viewW, int viewH)
        {
            var side = new Placement { SideBySide = true, Width = w1 + Gap + w2, Height = Math.Max(h1, h2), X2 = w1 + Gap, Y2 = 0 };
            var stack = new Placement { SideBySide = false, Width = Math.Max(w1, w2), Height = h1 + Gap + h2, X2 = 0, Y2 = h1 + Gap };
            return Fit(side, viewW, viewH) >= Fit(stack, viewW, viewH) ? side : stack;
        }

        static double Fit(Placement p, int vw, int vh) => Math.Min((double)vw / p.Width, (double)vh / p.Height);
    }

    /// <summary>Zrzut z uwagami i ten sam bez oznaczeń w jednym obrazie – schowek wkleja tylko jeden obraz.</summary>
    public static class OriginalView
    {
        /// <summary>Pasek z podpisem nad każdą wersją.</summary>
        public const int Caption = 22;

        public static bool SideBySide(int w, int h) => h > w;

        /// <summary>Szeroki zrzut: jeden pod drugim, wysoki: obok siebie (krótszy dłuższy bok = mniej zmniejszania).</summary>
        public static Compose.Placement Pair(int w, int h, int caption = Caption) => SideBySide(w, h)
            ? new Compose.Placement { SideBySide = true, Width = 2 * w + Compose.Gap, Height = h + caption, X2 = w + Compose.Gap, Y2 = caption }
            : new Compose.Placement { SideBySide = false, Width = w, Height = 2 * (h + caption), X2 = 0, Y2 = h + 2 * caption };

        /// <summary>
        /// Co zostaje zasłonięte na oryginale: wszystkie rozmycia, a gdy rozmyto przeniesiony fragment – także miejsce,
        /// z którego pochodzi. Inaczej ukryte hasło wróciłoby w wersji bez oznaczeń.
        /// </summary>
        public static List<Annotation> Blurs(IEnumerable<Annotation> items)
        {
            var all = items.ToList();
            var r = new List<Annotation>();
            foreach (var b in all.Where(a => a.Kind == AnnotationKind.Blur))
            {
                int l = Math.Min(b.A.X, b.B.X), t = Math.Min(b.A.Y, b.B.Y), rt = Math.Max(b.A.X, b.B.X), bt = Math.Max(b.A.Y, b.B.Y);
                r.Add(Blur(l, t, rt, bt));
                foreach (var p in all.Where(a => a.Kind == AnnotationKind.Patch))
                {
                    int pl = Math.Min(p.A.X, p.B.X), pt = Math.Min(p.A.Y, p.B.Y), pw = Math.Abs(p.B.X - p.A.X), ph = Math.Abs(p.B.Y - p.A.Y);
                    int x1 = Math.Max(l, pl), y1 = Math.Max(t, pt), x2 = Math.Min(rt, pl + pw), y2 = Math.Min(bt, pt + ph);
                    if (x2 <= x1 || y2 <= y1) continue;
                    // fragment mógł zostać rozciągnięty – przeliczamy na jego pierwotny rozmiar
                    double sx = 1, sy = 1; int sw, sh;
                    if (PngSize(p.Data, out sw, out sh)) { sx = sw / (double)pw; sy = sh / (double)ph; }
                    r.Add(Blur(p.From.X + (int)Math.Floor((x1 - pl) * sx), p.From.Y + (int)Math.Floor((y1 - pt) * sy),
                               p.From.X + (int)Math.Ceiling((x2 - pl) * sx), p.From.Y + (int)Math.Ceiling((y2 - pt) * sy)));
                }
            }
            return r;
        }

        static Annotation Blur(int l, int t, int r, int b) => new Annotation { Kind = AnnotationKind.Blur, A = new Pt(l, t), B = new Pt(r, b) };

        /// <summary>Rozmiar z nagłówka PNG (bajty 16–23).</summary>
        static bool PngSize(string base64, out int w, out int h)
        {
            w = h = 0;
            if (base64 == null || base64.Length < 32) return false;
            try
            {
                var d = Convert.FromBase64String(base64.Substring(0, 32));
                w = d[16] << 24 | d[17] << 16 | d[18] << 8 | d[19]; h = d[20] << 24 | d[21] << 16 | d[22] << 8 | d[23];
                return w > 0 && h > 0;
            }
            catch (FormatException) { return false; }
        }
    }

    /// <summary>
    /// Przesuwanie i zmiana kształtu myszą (narzędzie V / prawy przycisk): ramka i rozmycie – rogi i krawędzie,
    /// strzałka – każdy koniec osobno, dymek – czubek albo sam dymek; w środku – przesunięcie całości.
    /// </summary>
    public static class Move
    {
        public enum Grip { Whole, A, B, TopLeft, TopRight, BottomLeft, BottomRight, Left, Right, Top, Bottom }

        static bool IsRect(Annotation a) => a.IsArea;

        /// <summary>Ramkę trzymamy jako A = lewy górny, B = prawy dolny (po rysowaniu w dowolną stronę).</summary>
        public static void Normalize(Annotation a)
        {
            if (!IsRect(a)) return;
            int l = Math.Min(a.A.X, a.B.X), t = Math.Min(a.A.Y, a.B.Y), r = Math.Max(a.A.X, a.B.X), b = Math.Max(a.A.Y, a.B.Y);
            a.A = new Pt(l, t); a.B = new Pt(r, b);
        }

        public static Grip Pick(Annotation a, Pt p, int radius)
        {
            bool Near(int x, int y) => (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y) <= radius * radius;
            switch (a.IsArea ? AnnotationKind.Box : a.IsLine ? AnnotationKind.Arrow : a.Kind)
            {
                case AnnotationKind.Arrow:
                    if (Near(a.B.X, a.B.Y)) return Grip.B;
                    if (Near(a.A.X, a.A.Y)) return Grip.A;
                    return Grip.Whole;
                case AnnotationKind.Bubble:
                    return Near(a.A.X, a.A.Y) ? Grip.A : Grip.B;
                case AnnotationKind.Box:
                    Normalize(a);
                    int l = a.A.X, t = a.A.Y, r = a.B.X, b = a.B.Y;
                    if (Near(l, t)) return Grip.TopLeft;
                    if (Near(r, t)) return Grip.TopRight;
                    if (Near(l, b)) return Grip.BottomLeft;
                    if (Near(r, b)) return Grip.BottomRight;
                    bool inY = p.Y > t && p.Y < b, inX = p.X > l && p.X < r;
                    if (inY && Math.Abs(p.X - l) <= radius) return Grip.Left;
                    if (inY && Math.Abs(p.X - r) <= radius) return Grip.Right;
                    if (inX && Math.Abs(p.Y - t) <= radius) return Grip.Top;
                    if (inX && Math.Abs(p.Y - b) <= radius) return Grip.Bottom;
                    return Grip.Whole;
                default:
                    return Grip.Whole;
            }
        }

        public static void Apply(Annotation a, Grip g, int dx, int dy)
        {
            int ax = a.A.X, ay = a.A.Y, bx = a.B.X, by = a.B.Y;
            switch (g)
            {
                case Grip.Whole: ax += dx; ay += dy; bx += dx; by += dy; break;
                case Grip.A: ax += dx; ay += dy; break;
                case Grip.B: bx += dx; by += dy; break;
                case Grip.TopLeft: ax += dx; ay += dy; break;
                case Grip.BottomRight: bx += dx; by += dy; break;
                case Grip.TopRight: bx += dx; ay += dy; break;
                case Grip.BottomLeft: ax += dx; by += dy; break;
                case Grip.Left: ax += dx; break;
                case Grip.Right: bx += dx; break;
                case Grip.Top: ay += dy; break;
                case Grip.Bottom: by += dy; break;
            }
            a.A = new Pt(ax, ay); a.B = new Pt(bx, by);
            if (g != Grip.Whole && a.IsLine) a.Hops = null;
            if (g == Grip.A && a.AtA > 0) a.GlueA = a.AtA = 0;   // koniec zdjęty z łącznika – bez kropki
            if (g == Grip.B && a.AtB > 0) a.GlueB = a.AtB = 0;
            if (a.Points == null) return;
            if (g == Grip.Whole) for (int i = 0; i < a.Points.Count; i++) a.Points[i] = new Pt(a.Points[i].X + dx, a.Points[i].Y + dy);
            else if (a.IsLine) a.Points = null;   // prosty edytor nie liczy trasy – po przesunięciu końca linia jest prosta
        }

        /// <summary>Po puszczeniu myszy: ramka przeciągnięta „na lewą stronę” wraca do porządku.</summary>
        public static void Finish(Annotation a) => Normalize(a);
    }
}

namespace NucSnip.Core
{
    /// <summary>„Przytnij do uwag”: zostaw tylko obszar wokół znaczników – mniej pikseli, mniej tokenów.</summary>
    public static class TrimPlan
    {
        public struct Box { public int X, Y, W, H; public Box(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; } }

        /// <returns>obszar do zostawienia albo null, gdy nie ma czego przycinać (brak znaczników / zysk znikomy)</returns>
        public static Box? Plan(System.Collections.Generic.IEnumerable<Box> marks, int imgW, int imgH, int margin)
        {
            int l = int.MaxValue, t = int.MaxValue, r = int.MinValue, b = int.MinValue;
            foreach (var m in marks)
            {
                l = System.Math.Min(l, m.X); t = System.Math.Min(t, m.Y);
                r = System.Math.Max(r, m.X + m.W); b = System.Math.Max(b, m.Y + m.H);
            }
            if (l == int.MaxValue) return null;
            l = System.Math.Max(0, l - margin); t = System.Math.Max(0, t - margin);
            r = System.Math.Min(imgW, r + margin); b = System.Math.Min(imgH, b + margin);
            if (r - l < 20 || b - t < 20) return null;
            if ((long)(r - l) * (b - t) > (long)imgW * imgH * 9 / 10) return null; // mniej niż 10% zysku – nie warto
            return new Box(l, t, r - l, b - t);
        }

        /// <summary>Po przycięciu przesuwa wszystkie adnotacje o lewy górny róg obszaru.</summary>
        public static void Shift(System.Collections.Generic.IEnumerable<Annotation> items, int dx, int dy)
        {
            foreach (var a in items)
            {
                Move.Apply(a, Move.Grip.Whole, -dx, -dy);
                if (a.Kind == AnnotationKind.Patch) a.From = new Pt(a.From.X - dx, a.From.Y - dy);
            }
        }
    }
}
