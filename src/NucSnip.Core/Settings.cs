using System.Collections.Generic;
using System.Runtime.Serialization;

namespace NucSnip.Core
{
    /// <summary>Zeszyt notatnika = projekt. Folder pusty = podfolder w folderze zrzutów Windows.</summary>
    [DataContract]
    public class Project
    {
        [DataMember] public string Name = "";
        [DataMember] public string Folder = "";
        [DataMember] public bool Archived;
        /// <summary>Jedna linijka dla agenta: czego dotyczy projekt (np. „repo nuc-portal, strona logowania”).</summary>
        [DataMember] public string Context = "";
    }

    /// <summary>Ustawienia w pliku nuc-snip-ustawienia.json obok exe (przenośne, bez rejestru).</summary>
    [DataContract]
    public class Settings
    {
        public const string FileName = "nuc-snip-ustawienia.json";

        [DataMember] public string Hotkey = DefaultHotkey;
        /// <summary>Domyślny skrót (ustawia go program przy starcie).</summary>
        public static string DefaultHotkey = "Win+Shift+Q";
        /// <summary>Zapasowe skróty, gdy główny zajmuje inny program – próbowane po kolei.</summary>
        public static readonly string[] FallbackHotkeys = { "Win+Alt+S", "Ctrl+Alt+S" };

        /// <summary>Kolejność prób: ustawiony skrót, potem zapasowe (bez powtórzeń).</summary>
        public System.Collections.Generic.IEnumerable<string> HotkeyCandidates()
        {
            var seen = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var h in new[] { Hotkey }) if (!string.IsNullOrWhiteSpace(h) && seen.Add(h.Trim())) yield return h.Trim();
            foreach (var h in FallbackHotkeys) if (seen.Add(h)) yield return h;
        }

        /// <summary>true = Win+Shift+S zostaje dla Wycinka Windows (domyślnie nuc-snip go przejmuje).</summary>
        [DataMember] public bool KeepWinShiftS;

        [DataMember] public string ScreenshotsFolder = "";   // puste = folder zrzutów Windows
        [DataMember] public int MaxLongEdge = AgentSize.DefaultMaxLongEdge;
        [DataMember] public int MaxPixels = AgentSize.DefaultMaxPixels;
        [DataMember] public bool AgentSizeOnClipboard = true;
        [DataMember] public bool KeepOriginal;
        /// <summary>Porównanie: skrót przy otwartym edytorze dokłada drugi zrzut obok / pod spodem.</summary>
        [DataMember] public bool CompareMode = true;
        /// <summary>Folder przeglądarki zrzutów (np. zrzuty z telefonu w OneDrive). Puste = folder zrzutów Windows.</summary>
        [DataMember] public string BrowseFolder = "";
        /// <summary>Kolor = status zgłoszenia (czerwony do poprawy, pomarańczowy do sprawdzenia, zielony OK).</summary>
        [DataMember] public bool ColorStatus = true;
        [DataMember] public bool HideLabels;
        /// <summary>Jasny motyw edytora (domyślnie ciemny).</summary>
        [DataMember] public bool LightTheme;
        /// <summary>Wyłączone przyciąganie strzałek do kształtów (domyślnie działa).</summary>
        [DataMember] public bool SnapOff;
        /// <summary>Wyłączone mostki na skrzyżowaniach łączników (domyślnie działają).</summary>
        [DataMember] public bool HopsOff;
        [DataMember] public bool ClassicEditor;
        [DataMember] public bool EditorMaximized;             // ostatnio pełny ekran ➜ następny też; inaczej okno na miarę zrzutu               // true = stary edytor WinForms zamiast nowego (WebView2)                  // false = napisy na przyciskach i podpowiedzi (włącznik „Opisy”)
        [DataMember] public string ActiveProject = "";        // puste = bez projektu (jak Windows)
        [DataMember] public List<Project> Projects = new List<Project>();
        [DataMember] public string LastColor = Palette.Red;
        /// <summary>Ostatnio zapisane zrzuty (najnowszy pierwszy) – „Wróć do ostatniego opisu”.</summary>
        [DataMember] public List<string> RecentSnips = new List<string>();

        public static Settings Load(string path)
        {
            Settings s = null;
            try { s = Json.Load<Settings>(path); } catch { /* uszkodzony plik = domyślne */ }
            s = s ?? new Settings();
            if (s.Projects == null) s.Projects = new List<Project>();
            if (s.RecentSnips == null) s.RecentSnips = new List<string>();
            if (s.MaxLongEdge <= 0) s.MaxLongEdge = AgentSize.DefaultMaxLongEdge;
            if (s.MaxPixels <= 0) s.MaxPixels = AgentSize.DefaultMaxPixels;
            // dawne domyślne skróty z wcześniejszych wersji ➜ obecny domyślny
            var dawne = new[] { "Win+Shift+A", "Win+Shift+E", "Win+Shift+W" };
            if (string.IsNullOrWhiteSpace(s.Hotkey) || System.Array.Exists(dawne, d => d.Equals(s.Hotkey.Trim(), System.StringComparison.OrdinalIgnoreCase)))
                s.Hotkey = DefaultHotkey;
            return s;
        }

        public Project Find(string name) =>
            Projects.Find(p => string.Equals(p.Name, name, System.StringComparison.OrdinalIgnoreCase));
    }
}
