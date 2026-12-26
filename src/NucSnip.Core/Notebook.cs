using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;

namespace NucSnip.Core
{
    /// <summary>Strona zeszytu = runda testów: lista zrzutów, które razem trafią do agenta.</summary>
    [DataContract]
    public class Round
    {
        public const string IndexFile = "runda.json";
        public const string HandoverFile = "RUNDA.md";

        [DataMember] public int Number;
        [DataMember] public string Project = "";
        public DateTime Started;
        [DataMember(Name = "Started")]
        string StartedIso { get => Dates.Write(Started); set => Started = Dates.Read(value); }
        [DataMember] public bool Closed;
        [DataMember] public string Goal = "";            // co testujemy w tej rundzie
        [DataMember] public List<Snip> Snips = new List<Snip>();
    }

    /// <summary>
    /// Notatnik: gdzie zapisać zrzut i jak złożyć rundę dla agenta.
    /// Bez projektu zrzut idzie prosto do folderu zrzutów (jak w Windows).
    /// Z projektem: &lt;folder projektu&gt;\runda-NN\.
    /// </summary>
    public class Notebook
    {
        readonly Settings _s;
        readonly string _screenshots;

        public Notebook(Settings settings, string windowsScreenshotsFolder)
        {
            _s = settings;
            _screenshots = string.IsNullOrWhiteSpace(settings.ScreenshotsFolder) ? windowsScreenshotsFolder : settings.ScreenshotsFolder;
        }

        public string ScreenshotsFolder => _screenshots;

        public Project Active => string.IsNullOrWhiteSpace(_s.ActiveProject) ? null : _s.Find(_s.ActiveProject);

        public string ProjectFolder(Project p) =>
            string.IsNullOrWhiteSpace(p.Folder) ? Path.Combine(_screenshots, Naming.SafeFolderName(p.Name)) : p.Folder;

        public Project AddProject(string name, string folder = "")
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("Pusta nazwa projektu");
            var p = _s.Find(name);
            if (p == null) { p = new Project { Name = name, Folder = folder ?? "" }; _s.Projects.Add(p); }
            else { p.Archived = false; if (!string.IsNullOrWhiteSpace(folder)) p.Folder = folder; }
            _s.ActiveProject = p.Name;
            return p;
        }

        // ---- rundy ----

        public IEnumerable<string> RoundFolders(Project p)
        {
            string f = ProjectFolder(p);
            if (!Directory.Exists(f)) return Enumerable.Empty<string>();
            return Directory.GetDirectories(f, "runda-*").OrderBy(x => x, StringComparer.Ordinal);
        }

        public Round LoadRound(string folder)
        {
            Round r = null;
            try { r = Json.Load<Round>(Path.Combine(folder, Round.IndexFile)); } catch { }
            if (r != null && r.Snips == null) r.Snips = new List<Snip>();
            return r;
        }

        /// <summary>Folder bieżącej (otwartej) rundy; gdy ostatnia zamknięta albo brak – zakłada nową.</summary>
        public string CurrentRoundFolder(Project p, string goal = null)
        {
            var last = RoundFolders(p).LastOrDefault();
            if (last != null)
            {
                var r = LoadRound(last);
                if (r != null && !r.Closed) return last;
            }
            return NewRound(p, goal);
        }

        /// <summary>„Nowa runda testów”: zamyka bieżącą i otwiera następną.</summary>
        public string NewRound(Project p, string goal = null)
        {
            var folders = RoundFolders(p).ToList();
            int n = 1;
            if (folders.Count > 0)
            {
                var name = Path.GetFileName(folders.Last());
                int.TryParse(name.Substring("runda-".Length), out n);
                n++;
                var prev = LoadRound(folders.Last());
                if (prev != null && !prev.Closed) { prev.Closed = true; Json.Save(Path.Combine(folders.Last(), Round.IndexFile), prev); }
            }
            string f = Path.Combine(ProjectFolder(p), Naming.RoundFolder(n));
            Directory.CreateDirectory(f);
            Json.Save(Path.Combine(f, Round.IndexFile), new Round { Number = n, Project = p.Name, Started = DateTime.Now, Goal = goal ?? "" });
            return f;
        }

        /// <summary>Folder, do którego trafi następny zrzut.</summary>
        public string TargetFolder()
        {
            var p = Active;
            string f = p == null ? _screenshots : CurrentRoundFolder(p);
            Directory.CreateDirectory(f);
            return f;
        }

        /// <summary>Dopisuje zrzut do rundy (gdy folder jest rundą) – wywołać po zapisaniu PNG i .md.</summary>
        public void Record(string folder, Snip snip)
        {
            string idx = Path.Combine(folder, Round.IndexFile);
            if (!File.Exists(idx)) return; // zwykły folder zrzutów – nic do prowadzenia
            var r = LoadRound(folder) ?? new Round();
            // do indeksu rundy bez pikseli przenoszonych fragmentów – te są w .snip przy zrzucie
            var copy = Json.Read<Snip>(Json.Write(snip));
            foreach (var a in copy.Annotations) a.Data = null;
            r.Snips.Add(copy);
            Json.Save(idx, r);
        }

        // ---- przekazanie agentowi ----

        public static string Handover(Round r)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# " + r.Project + " – runda " + r.Number.ToString("00"));
            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(r.Goal)) sb.AppendLine("Cel rundy: " + r.Goal.Trim());
            var ctx = r.Snips.Select(x => x.Context).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
            if (ctx != null) sb.AppendLine("Kontekst: " + ctx.Trim());
            int tokens = r.Snips.Sum(s => AgentSize.Tokens(s.AgentWidth, s.AgentHeight));
            sb.AppendLine(r.Snips.Count + " zrzutów, obrazy razem ~" + tokens + " tok. Otwieraj obraz tylko, gdy opis nie wystarcza.");
            sb.AppendLine("Po pracy odhacz uwagi: `- [x]`.");
            int i = 0;
            foreach (var s in r.Snips)
            {
                i++;
                sb.AppendLine();
                string title = string.IsNullOrWhiteSpace(s.Title) ? Snip.KindLabel(s.Kind) : s.Title.Trim();
                sb.AppendLine("## " + i + ". " + title + " (" + Snip.KindLabel(s.Kind) + ")");
                string win = string.IsNullOrWhiteSpace(s.WindowTitle) ? s.AppName : s.AppName + " „" + Prompt.Safe(s, s.WindowTitle) + "”";
                if (!string.IsNullOrWhiteSpace(win)) sb.AppendLine("okno: " + win.Trim());
                if (Prompt.DocumentLine(s).Length > 0) sb.AppendLine(Prompt.DocumentLine(s));
                if (Prompt.PartsLine(s).Length > 0) sb.AppendLine(Prompt.PartsLine(s));
                sb.AppendLine("obraz: [" + s.FileName + "](" + Prompt.Md(s.FileName) + ") " + s.AgentWidth + "×" + s.AgentHeight);
                foreach (var l in Prompt.NoteLines(s)) sb.AppendLine("- [ ] " + i + "." + l);
                if (s.TextOnly && !string.IsNullOrWhiteSpace(s.OcrText)) sb.AppendLine("tekst ze zrzutu:\n" + s.OcrText.Trim());
            }
            return sb.ToString();
        }

        /// <summary>Zapisuje RUNDA.md, zamyka rundę i zwraca ścieżkę do RUNDA.md.</summary>
        public string HandOver(Project p)
        {
            var last = RoundFolders(p).LastOrDefault();
            if (last == null) return null;
            var r = LoadRound(last);
            if (r == null) return null;
            string md = Path.Combine(last, Round.HandoverFile);
            File.WriteAllText(md, Handover(r), new UTF8Encoding(false));
            r.Closed = true;
            Json.Save(Path.Combine(last, Round.IndexFile), r);
            return md;
        }
    }
}
