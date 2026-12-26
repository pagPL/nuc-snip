using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NucSnip.Core
{
    /// <summary>Słowo rozpoznane na zrzucie i jego miejsce w pikselach obrazu.</summary>
    public sealed class OcrWord
    {
        public string Text;
        public int X, Y, W, H;
        public OcrWord(string text, int x, int y, int w, int h) { Text = text ?? ""; X = x; Y = y; W = w; H = h; }
        public int Right => X + W;
        public int Bottom => Y + H;
        public double MidY => Y + H / 2.0;
    }

    /// <summary>Wynik rozpoznawania: linie złożone ze słów.</summary>
    public sealed class OcrPage
    {
        public readonly List<List<OcrWord>> Lines = new List<List<OcrWord>>();

        /// <summary>Linie pocięte w szerokich przerwach – osobne kolumny tabeli albo napisy obok siebie.</summary>
        public List<List<OcrWord>> Cells()
        {
            var cells = new List<List<OcrWord>>();
            foreach (var line in Lines)
            {
                List<OcrWord> cell = null;
                foreach (var w in line.Where(x => x.Text.Trim().Length > 0).OrderBy(x => x.X))
                {
                    var last = cell?[cell.Count - 1];
                    if (last == null || w.X - last.Right > 1.5 * Math.Max(w.H, last.H)) cells.Add(cell = new List<OcrWord>());
                    cell.Add(w);
                }
            }
            return cells;
        }
    }

    /// <summary>Powiększenie przed rozpoznawaniem: drobny tekst ekranu (100%) czyta się dużo lepiej w podwójnym rozmiarze.</summary>
    public static class OcrScale
    {
        public const double MaxPixels = 12_000_000;   // więcej = długie czekanie

        public static double For(int w, int h, double dpi, int maxSide)
        {
            if (w <= 0 || h <= 0) return 1;
            double s = dpi >= 1.5 ? 1 : 2;
            if (s > 1) s = Math.Max(1, Math.Min(s, Math.Sqrt(MaxPixels / ((double)w * h))));
            int side = Math.Max(w, h);
            return maxSide > 0 && side * s > maxSide ? (double)maxSide / side : s;
        }
    }

    /// <summary>
    /// Tekst ze zrzutu do trybu „tylko tekst”: wiersze od góry, kolumny rozdzielone „ | ”. Miejsca uwag zaznacza „[1]”
    /// przed słowem, a zakreślenia „==…==”, bo model nie widzi obrazu. Rozmyte słowa nie wychodzą – zamiast nich „[ukryte]”.
    /// </summary>
    public static class OcrText
    {
        public const string Hidden = "[ukryte]";

        public static string Compose(OcrPage page, IList<Annotation> items, double unit)
        {
            if (page == null) return "";
            var rows = Rows(page.Cells());
            var words = rows.SelectMany(r => r.SelectMany(c => c)).ToList();
            var hidden = new HashSet<OcrWord>(words.Where(w => items.Any(a => a.Kind == AnnotationKind.Blur && Touches(w, a))));
            var bright = new HashSet<OcrWord>(words.Where(w => items.Any(a => a.Kind == AnnotationKind.Highlight && Highlighted(w, a, unit))));
            var marks = Marks(words, items, unit);

            var sb = new StringBuilder();
            foreach (var row in rows)
            {
                if (sb.Length > 0) sb.Append('\n');
                for (int c = 0; c < row.Count; c++)
                {
                    if (c > 0) sb.Append(" | ");
                    Cell(sb, row[c], hidden, bright, marks);
                }
            }
            return sb.ToString();
        }

        static void Cell(StringBuilder sb, List<OcrWord> cell, HashSet<OcrWord> hidden, HashSet<OcrWord> bright, Dictionary<OcrWord, List<int>> marks)
        {
            bool open = false;
            for (int i = 0; i < cell.Count; i++)
            {
                var w = cell[i];
                bool on = bright.Contains(w);
                if (open && !on) { sb.Append("=="); open = false; }
                bool mark = marks.TryGetValue(w, out var nums);
                // kilka ukrytych słów pod rząd to jedno „[ukryte]”
                if (i > 0 && !mark && hidden.Contains(w) && hidden.Contains(cell[i - 1])) continue;
                if (i > 0) sb.Append(' ');
                if (mark) foreach (int n in nums) sb.Append('[').Append(n).Append("] ");
                if (on && !open) { sb.Append("=="); open = true; }
                sb.Append(hidden.Contains(w) ? Hidden : w.Text);
            }
            if (open) sb.Append("==");
        }

        /// <summary>Kawałki na tej samej wysokości tworzą jeden wiersz, od lewej do prawej.</summary>
        static List<List<List<OcrWord>>> Rows(List<List<OcrWord>> cells)
        {
            var rows = new List<List<List<OcrWord>>>();
            foreach (var cell in cells.OrderBy(Mid))
            {
                var row = rows.Count > 0 ? rows[rows.Count - 1] : null;
                if (row != null && Math.Abs(Mid(cell) - Mid(row[0])) <= 0.5 * Math.Min(Height(cell), Height(row[0]))) row.Add(cell);
                else rows.Add(new List<List<OcrWord>> { cell });
            }
            foreach (var r in rows) r.Sort((a, b) => a[0].X.CompareTo(b[0].X));
            return rows;
        }

        static double Mid(List<OcrWord> cell) => cell.Average(w => w.MidY);
        static double Height(List<OcrWord> cell) => cell.Max(w => w.H);

        static bool Touches(OcrWord w, Annotation a)
        {
            int l = Math.Min(a.A.X, a.B.X), t = Math.Min(a.A.Y, a.B.Y), r = Math.Max(a.A.X, a.B.X), b = Math.Max(a.A.Y, a.B.Y);
            return w.X < r && w.Right > l && w.Y < b && w.Bottom > t;
        }

        static bool Highlighted(OcrWord w, Annotation a, double unit)
        {
            // środek słowa pod pociągnięciem; długie słowo wystarczy przykryć w części
            double reach = a.HighlightWidth * unit / 2;
            var p = LinePath.Flatten(a);
            for (int i = 1; i < p.Count; i++)
            {
                double dx = p[i].X - p[i - 1].X, dy = p[i].Y - p[i - 1].Y;
                int n = Math.Max(1, (int)(Math.Sqrt(dx * dx + dy * dy) / 3));
                for (int k = 0; k <= n; k++)
                {
                    double x = p[i - 1].X + dx * k / n, y = p[i - 1].Y + dy * k / n;
                    if (x >= w.X && x <= w.Right && Math.Abs(y - w.MidY) <= reach) return true;
                }
            }
            return false;
        }

        /// <summary>Do którego słowa odnosi się każdy numer: ramka – pierwsze słowo w środku, reszta – najbliższe wskazanemu punktowi.</summary>
        static Dictionary<OcrWord, List<int>> Marks(List<OcrWord> words, IList<Annotation> items, double unit)
        {
            var map = new Dictionary<OcrWord, List<int>>();
            Numbering.Renumber(items);
            foreach (var a in items.Where(x => x.Number > 0))
            {
                // znacznik we wspólnym numerze to tylko miejsce numeru – liczą się groty strzałek
                if (a.Kind == AnnotationKind.Step && a.Group > 0 && items.Any(x => x.Group == a.Group && x.Kind != AnnotationKind.Step)) continue;
                OcrWord best = null;
                if (a.Kind == AnnotationKind.Box) best = words.FirstOrDefault(w => Touches(Middle(w), a));
                if (best == null)
                {
                    double near = 60 * unit;
                    foreach (var w in words)
                    {
                        double dx = Math.Max(0, Math.Max(w.X - a.Anchor.X, a.Anchor.X - w.Right)), dy = Math.Max(0, Math.Max(w.Y - a.Anchor.Y, a.Anchor.Y - w.Bottom));
                        double d = Math.Sqrt(dx * dx + dy * dy);
                        if (d < near) { near = d; best = w; }
                    }
                }
                if (best == null) continue;
                if (!map.TryGetValue(best, out var l)) map[best] = l = new List<int>();
                if (!l.Contains(a.Number)) l.Add(a.Number);
            }
            return map;
        }

        static OcrWord Middle(OcrWord w) => new OcrWord("", w.X + w.W / 2, w.Y + w.H / 2, 1, 1);
    }
}
