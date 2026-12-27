using System;
using System.Collections.Generic;

namespace NucSnip.Core
{
    /// <summary>Przebieg linii, łącznika i polilinii – wspólny dla rysowania, obszaru i napisu (tak samo liczy editor.html).</summary>
    public static class LinePath
    {
        const int CurveSteps = 96;

        public struct P { public double X, Y; public P(double x, double y) { X = x; Y = y; } }

        public static bool IsCurve(Annotation a) => a.Route == RouteKind.Curve && a.Points != null && a.Points.Count == 4;

        /// <summary>Kolejne punkty łamanej; łuk podzielony na krótkie odcinki, zamknięta polilinia wraca do początku.</summary>
        public static List<P> Flatten(Annotation a)
        {
            var list = new List<P>();
            var pts = a.Points;
            if (pts == null || pts.Count < 2) { list.Add(new P(a.A.X, a.A.Y)); list.Add(new P(a.B.X, a.B.Y)); return list; }
            if (IsCurve(a))
            {
                for (int i = 0; i <= CurveSteps; i++)
                {
                    double t = (double)i / CurveSteps, s = 1 - t;
                    double k0 = s * s * s, k1 = 3 * s * s * t, k2 = 3 * s * t * t, k3 = t * t * t;
                    list.Add(new P(k0 * pts[0].X + k1 * pts[1].X + k2 * pts[2].X + k3 * pts[3].X, k0 * pts[0].Y + k1 * pts[1].Y + k2 * pts[2].Y + k3 * pts[3].Y));
                }
                return list;
            }
            foreach (var p in pts) list.Add(new P(p.X, p.Y));
            if (a.Closed) list.Add(list[0]);
            return list;
        }

        const int HopSteps = 14;

        /// <summary>Trasa z półokrągłymi mostkami w miejscach z Hops (wybrzuszenie w górę, przy pionowej linii w prawo).</summary>
        public static List<P> WithHops(Annotation a)
        {
            var path = Flatten(a);
            var hops = a.Hops;
            if (hops == null || hops.Count < 2) return path;
            var list = new List<P>();
            double s = 0; int h = 0;
            list.Add(path[0]);
            for (int i = 1; i < path.Count; i++)
            {
                double d = Dist(path[i - 1], path[i]);
                while (h + 1 < hops.Count && hops[h] <= s + d) { Arc(list, At(path, hops[h]), At(path, hops[h + 1])); h += 2; }
                s += d;
                if (h < 2 || s > hops[h - 1]) list.Add(path[i]);
            }
            return list;
        }

        /// <summary>
        /// Same półokręgi linii <paramref name="hopping"/> nad linią <paramref name="crossed"/>. Rysujemy je jeszcze raz po niej,
        /// żeby półokrąg był zawsze na wierzchu, także gdy omijaną linię narysowano później.
        /// </summary>
        public static List<List<P>> ArcsOver(Annotation hopping, Annotation crossed)
        {
            var arcs = new List<List<P>>();
            var hops = hopping.Hops;
            if (hops == null || !crossed.IsLine) return arcs;
            List<P> path = Flatten(hopping), other = Flatten(crossed);
            for (int h = 0; h + 1 < hops.Count; h += 2)
            {
                P a = At(path, hops[h]), b = At(path, hops[h + 1]), mid = new P((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                if (DistTo(other, mid) > Dist(a, b) / 2) continue;
                var arc = new List<P>(); Arc(arc, a, b); arcs.Add(arc);
            }
            return arcs;
        }

        static double DistTo(List<P> path, P p)
        {
            double best = double.MaxValue;
            for (int i = 1; i < path.Count; i++)
            {
                P a = path[i - 1], b = path[i];
                double dx = b.X - a.X, dy = b.Y - a.Y, len = dx * dx + dy * dy;
                double t = len > 0 ? Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len)) : 0;
                best = Math.Min(best, Dist(p, new P(a.X + dx * t, a.Y + dy * t)));
            }
            return best;
        }

        static void Arc(List<P> list, P a, P b)
        {
            double cx = (a.X + b.X) / 2, cy = (a.Y + b.Y) / 2, dx = (b.X - a.X) / 2, dy = (b.Y - a.Y) / 2;
            double nx = dy, ny = -dx;
            if (ny > 1e-6 || (Math.Abs(ny) <= 1e-6 && nx < 0)) { nx = -nx; ny = -ny; }
            for (int k = 0; k <= HopSteps; k++)
            {
                double t = Math.PI * k / HopSteps, c = -Math.Cos(t), v = Math.Sin(t);
                list.Add(new P(cx + dx * c + nx * v, cy + dy * c + ny * v));
            }
        }

        static P At(List<P> p, double s)
        {
            for (int i = 1; i < p.Count; i++)
            {
                double d = Dist(p[i - 1], p[i]);
                if (d > 0 && s <= d) return new P(p[i - 1].X + (p[i].X - p[i - 1].X) * s / d, p[i - 1].Y + (p[i].Y - p[i - 1].Y) * s / d);
                s -= d;
            }
            return p[p.Count - 1];
        }

        /// <summary>Skraca trasę o grot: punkty bliżej niż head od końca zastępuje podstawą grotu.</summary>
        public static void CutEnd(List<P> path, double head, P baseAt)
        {
            var tip = path[path.Count - 1];
            while (path.Count > 1 && Dist(path[path.Count - 1], tip) < head) path.RemoveAt(path.Count - 1);
            path.Add(baseAt);
        }

        /// <summary>Punkt w połowie długości (albo w LabelAt) – tam stoi napis łącznika.</summary>
        public static P Middle(Annotation a)
        {
            var p = Flatten(a);
            double total = 0;
            for (int i = 1; i < p.Count; i++) total += Dist(p[i - 1], p[i]);
            double left = total * (a.LabelAt > 0 ? a.LabelAt / 1e6 : 0.5);
            for (int i = 1; i < p.Count; i++)
            {
                double d = Dist(p[i - 1], p[i]);
                if (d > 0 && left <= d) { double t = left / d; return new P(p[i - 1].X + (p[i].X - p[i - 1].X) * t, p[i - 1].Y + (p[i].Y - p[i - 1].Y) * t); }
                left -= d;
            }
            return p[p.Count - 1];
        }

        static double Dist(P a, P b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }
}
