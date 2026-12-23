using System;
using System.Collections.Generic;

namespace NucSnip.Core
{
    /// <summary>Przebieg linii, łącznika i polilinii – wspólny dla rysowania, obszaru i napisu (tak samo liczy editor.html).</summary>
    public static class LinePath
    {
        const int CurveSteps = 24;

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

        /// <summary>Punkt w połowie długości – tam stoi napis łącznika.</summary>
        public static P Middle(Annotation a)
        {
            var p = Flatten(a);
            double total = 0;
            for (int i = 1; i < p.Count; i++) total += Dist(p[i - 1], p[i]);
            double left = total / 2;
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
