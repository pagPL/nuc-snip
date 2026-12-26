using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NucSnip.Core
{
    /// <summary>
    /// Tekst dla Claude: krótka linijka kontekstu + lista uwag 1..n powiązanych z numerami na obrazku.
    /// Celowo zwięźle – każdy znak to tokeny.
    /// </summary>
    public static class Prompt
    {
        public static string Header(Snip s)
        {
            var parts = new List<string> { s.TextOnly ? "[tekst ze zrzutu, bez obrazu]" : "[zrzut]" };
            if (!string.IsNullOrWhiteSpace(s.Project)) parts.Add("projekt: " + s.Project.Trim());
            string win = WindowLabel(s);
            if (win.Length > 0) parts.Add("okno: " + win);
            parts.Add(Snip.KindLabel(s.Kind));
            string head = string.Join(" · ", parts);
            string doc = DocumentLine(s);
            if (doc.Length > 0) head += "\n" + doc;
            if (!string.IsNullOrWhiteSpace(s.Context)) head += "\nkontekst: " + s.Context.Trim();
            return head;
        }

        static string WindowLabel(Snip s)
        {
            string app = (s.AppName ?? "").Trim(), title = Safe(s, s.WindowTitle);
            if (title.Length > 80) title = title.Substring(0, 77) + "…";
            if (app.Length > 0 && title.Length > 0) return app + " „" + title + "”";
            return app.Length > 0 ? app : (title.Length > 0 ? "„" + title + "”" : "");
        }

        /// <summary>Gdy na zrzucie coś zamazano, e-mail i telefon znikają też z tytułu okna (np. „Skrzynka – jan@firma.pl”).</summary>
        public static string Safe(Snip s, string text) =>
            (s.Annotations != null && s.Annotations.Any(a => a.Kind == AnnotationKind.Blur) ? Pii.Mask(text) : text ?? "").Trim();

        /// <summary>„plik: C:\…\Budżet.xlsx · arkusz: Dane · zaznaczenie: B2:D10” – Claude wie, którego pliku i miejsca dotyczy zrzut.</summary>
        public static string DocumentLine(Snip s)
        {
            var bits = new List<string>();
            if (!string.IsNullOrWhiteSpace(s.Document)) bits.Add("plik: " + s.Document.Trim());
            if (!string.IsNullOrWhiteSpace(s.Location)) bits.Add(s.Location.Trim());
            return string.Join(" · ", bits);
        }

        /// <summary>Porównanie: „2 zrzuty obok siebie – lewy: …, prawy: …”. Pusty, gdy jeden zrzut.</summary>
        public static string PartsLine(Snip s)
        {
            if (s.Parts == null || s.Parts.Count < 2) return "";
            string[] names = s.PartsSideBySide ? new[] { "lewy", "prawy" } : new[] { "górny", "dolny" };
            var items = new List<string>();
            for (int i = 0; i < s.Parts.Count; i++)
            {
                string n = s.Parts.Count == 2 ? names[i] : (i + 1).ToString(CultureInfo.InvariantCulture);
                string d = Safe(s, s.Parts[i]);
                items.Add(d.Length > 0 ? n + ": " + d : n);
            }
            return s.Parts.Count + " zrzuty " + (s.PartsSideBySide ? "obok siebie" : "jeden pod drugim") + " – " + string.Join(", ", items);
        }

        /// <summary>Linie uwag: „1. (ramka, lewa góra) treść”.</summary>
        public static IEnumerable<string> NoteLines(Snip s)
        {
            foreach (var grp in Numbering.ByNumber(s.Annotations))
            {
                var a = grp[0];
                string note = (a.Note ?? "").Trim();
                string st = s.ColorStatus ? Palette.Status(a.Color) : null;
                if (st != null) note = ("[" + st + "] " + note).Trim();
                yield return (a.Number + ". (" + Where(grp, s) + ") " + note).TrimEnd();
            }
            foreach (var a in s.Annotations.Where(x => x.Kind == AnnotationKind.Text && !string.IsNullOrWhiteSpace(x.Note)))
                yield return "• (tekst na obrazku) " + a.Note.Trim();
            foreach (var l in DrawingLines(s)) yield return l;
        }

        /// <summary>
        /// Rysunek bez numerów: kształt tylko, gdy ma napis; przeniesione, wstawione i usunięte fragmenty zawsze –
        /// z samego obrazka nie widać, że coś zmieniło miejsce.
        /// </summary>
        static IEnumerable<string> DrawingLines(Snip s)
        {
            string Pos(Pt p) => Position.Describe(p, s.Width, s.Height);
            foreach (var a in s.Annotations.Where(x => x.IsShape && !string.IsNullOrWhiteSpace(x.Note)))
                yield return "• (" + Annotation.KindLabel(a.Kind) + ", " + Pos(a.Anchor) + ") " + a.Note.Trim();
            var holes = s.Annotations.Where(x => x.Kind == AnnotationKind.Erase).ToList();
            foreach (var a in s.Annotations.Where(x => x.Kind == AnnotationKind.Patch))
            {
                var hole = holes.FirstOrDefault(h => h.A.X == a.From.X && h.A.Y == a.From.Y);
                if (hole == null) { yield return "• (wstawiony fragment zrzutu) " + Pos(a.Anchor); continue; }
                holes.Remove(hole);
                string from = Pos(hole.Anchor), to = Pos(a.Anchor);
                yield return "• (przeniesiony fragment zrzutu) " + (from != to ? from + " ➜ " + to : to + ", " + Shift(hole.Anchor, a.Anchor));
            }
            foreach (var h in holes) yield return "• (usunięty fragment zrzutu) " + Pos(h.Anchor);
        }

        /// <summary>Małe przesunięcie w obrębie tej samej części obrazu: „w prawo i w dół”.</summary>
        static string Shift(Pt a, Pt b)
        {
            int dx = b.X - a.X, dy = b.Y - a.Y;
            string h = dx == 0 ? "" : dx > 0 ? "w prawo" : "w lewo", v = dy == 0 ? "" : dy > 0 ? "w dół" : "w górę";
            // kierunek uboczny (mniej niż 1/5 głównego) to drżenie ręki
            if (System.Math.Abs(dy) * 5 < System.Math.Abs(dx)) v = "";
            if (System.Math.Abs(dx) * 5 < System.Math.Abs(dy)) h = "";
            return h.Length > 0 && v.Length > 0 ? h + " i " + v : h + v;
        }

        /// <summary>„ramka, lewa góra” albo dla jednego numeru z kilkoma wskazaniami „2 strzałki: lewa góra; prawy dół”.</summary>
        static string Where(List<Annotation> grp, Snip s)
        {
            string Pos(Annotation a) => Position.Describe(a.Anchor, s.Width, s.Height);
            if (grp.Count == 1) return Annotation.KindLabel(grp[0].Kind) + ", " + Pos(grp[0]);
            // znacznik w grupie to tylko miejsce numeru – liczą się groty strzałek
            var pts = grp.Where(x => x.Kind != AnnotationKind.Step).ToList();
            if (pts.Count == 0) pts = grp;
            if (pts.All(x => x.Kind == pts[0].Kind))
            {
                string label = pts.Count == 1 ? Annotation.KindLabel(pts[0].Kind) : Plural(pts[0].Kind, pts.Count);
                return label + (pts.Count == 1 ? ", " : ": ") + string.Join("; ", pts.Select(Pos));
            }
            return string.Join("; ", pts.Select(x => Annotation.KindLabel(x.Kind) + ", " + Pos(x)));
        }

        static string Plural(AnnotationKind k, int n)
        {
            bool few = n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14);
            string w;
            switch (k)
            {
                case AnnotationKind.Arrow: w = few ? "strzałki" : "strzałek"; break;
                case AnnotationKind.Step: w = few ? "znaczniki" : "znaczników"; break;
                default: w = "× " + Annotation.KindLabel(k); break;
            }
            return n + " " + w;
        }

        /// <summary>Tekst do wklejenia razem z obrazem (Claude Desktop / claude.ai).</summary>
        /// <param name="withOriginal">obraz zawiera dwie wersje zrzutu (<see cref="OriginalView"/>)</param>
        public static string ForChat(Snip s, bool withOriginal = false)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Header(s));
            if (withOriginal)
                sb.AppendLine(OriginalView.SideBySide(s.Width, s.Height)
                    ? "2 wersje zrzutu – lewa: z uwagami (miejsca w nawiasach dotyczą jej), prawa: oryginał bez oznaczeń"
                    : "2 wersje zrzutu – górna: z uwagami (miejsca w nawiasach dotyczą jej), dolna: oryginał bez oznaczeń");
            if (PartsLine(s).Length > 0) sb.AppendLine(PartsLine(s));
            if (!string.IsNullOrWhiteSpace(s.Title)) sb.AppendLine(s.Title.Trim());
            foreach (var l in NoteLines(s)) sb.AppendLine(l);
            AppendText(sb, s);
            return sb.ToString().TrimEnd();
        }

        /// <summary>Wariant dla Claude Code: ścieżka do pliku zamiast obrazu w schowku.</summary>
        /// <param name="agentCopy">ścieżka wskazuje zmniejszoną kopię dla agenta (rozmiar AgentWidth×AgentHeight)</param>
        /// <param name="originalPath">druga ścieżka: ten sam zrzut bez oznaczeń</param>
        public static string ForClaudeCode(Snip s, string fullPath, bool agentCopy = false, string originalPath = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Header(s));
            // sam tekst: ścieżka bez „@”, żeby agent nie wczytał obrazu od razu, a w razie potrzeby wiedział, gdzie jest
            if (s.TextOnly) sb.AppendLine("obraz, tylko gdy tekst nie wystarczy: " + fullPath);
            else sb.AppendLine("@" + fullPath + "   (" + (agentCopy ? s.AgentWidth + "×" + s.AgentHeight : s.Width + "×" + s.Height) + ")");
            if (originalPath != null) sb.AppendLine("@" + originalPath + "   (oryginał bez oznaczeń)");
            if (PartsLine(s).Length > 0) sb.AppendLine(PartsLine(s));
            if (!string.IsNullOrWhiteSpace(s.Title)) sb.AppendLine(s.Title.Trim());
            foreach (var l in NoteLines(s)) sb.AppendLine(l);
            AppendText(sb, s);
            return sb.ToString().TrimEnd();
        }

        /// <summary>Plik .md obok zrzutu – ta sama nazwa, opis do notatnika.</summary>
        public static string Sidecar(Snip s)
        {
            var sb = new StringBuilder();
            string title = string.IsNullOrWhiteSpace(s.Title) ? Snip.KindLabel(s.Kind) : s.Title.Trim();
            sb.AppendLine("# " + title);
            sb.AppendLine();
            sb.AppendLine("- data: " + s.Taken.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(s.Project)) sb.AppendLine("- projekt: " + s.Project.Trim());
            string win = WindowLabel(s);
            if (win.Length > 0) sb.AppendLine("- okno: " + win);
            if (!string.IsNullOrWhiteSpace(s.Document)) sb.AppendLine("- plik: " + s.Document.Trim());
            if (!string.IsNullOrWhiteSpace(s.Location)) sb.AppendLine("- miejsce: " + s.Location.Trim());
            sb.AppendLine("- typ: " + Snip.KindLabel(s.Kind));
            if (PartsLine(s).Length > 0) sb.AppendLine("- " + PartsLine(s));
            sb.AppendLine("- obraz: ![](" + Md(s.FileName) + ") " + s.Width + "×" + s.Height
                          + ", dla AI " + s.AgentWidth + "×" + s.AgentHeight
                          + " (~" + AgentSize.Tokens(s.AgentWidth, s.AgentHeight) + " tok.)");
            var lines = NoteLines(s).ToList();
            if (lines.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Uwagi");
                foreach (var l in lines) sb.AppendLine(l);
            }
            if (s.TextOnly && !string.IsNullOrWhiteSpace(s.OcrText))
            {
                sb.AppendLine();
                sb.AppendLine("## Tekst ze zrzutu");
                sb.AppendLine(s.OcrText.Trim());
            }
            return sb.ToString();
        }

        /// <summary>Tekst rozpoznany na zrzucie, z krótkim wyjaśnieniem znaków, które w nim są.</summary>
        static void AppendText(StringBuilder sb, Snip s)
        {
            if (!s.TextOnly || string.IsNullOrWhiteSpace(s.OcrText)) return;
            var key = new List<string>();
            if (s.Annotations.Any(a => a.Number > 0 && s.OcrText.Contains("[" + a.Number + "]"))) key.Add("[1] = miejsce uwagi 1");
            if (s.Annotations.Any(a => a.Kind == AnnotationKind.Highlight) && s.OcrText.Contains("==")) key.Add("==zakreślone==");
            sb.AppendLine("tekst" + (key.Count > 0 ? " (" + string.Join(", ", key) + ")" : "") + ":");
            sb.AppendLine(s.OcrText.Trim());
        }

        /// <summary>Ścieżka w linku Markdown – spacje jako %20.</summary>
        public static string Md(string fileName) => (fileName ?? "").Replace(" ", "%20");
    }
}
