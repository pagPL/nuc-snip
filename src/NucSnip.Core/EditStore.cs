using System.IO;

namespace NucSnip.Core
{
    /// <summary>
    /// Ponowna edycja zapisanego zrzutu: obok PNG z adnotacjami trzymamy (w ukrytym podfolderze .snip)
    /// czysty obraz i znaczniki w JSON. Otwarcie takiego PNG w programie wczytuje znaczniki z powrotem –
    /// można zmienić kolor/status, przesunąć, dopisać uwagę i zapisać ponownie (PNG i .md są nadpisywane).
    /// </summary>
    public static class EditStore
    {
        public const string Folder = ".snip";

        public static string Dir(string png) => Path.Combine(Path.GetDirectoryName(png) ?? "", Folder);
        public static string CleanPath(string png) => Path.Combine(Dir(png), Path.GetFileNameWithoutExtension(png) + ".png");
        public static string DataPath(string png) => Path.Combine(Dir(png), Path.GetFileNameWithoutExtension(png) + ".json");
        /// <summary>Zmniejszona kopia dla Claude Code (to ją wskazuje @ścieżka – mniej tokenów niż pełny PNG).</summary>
        public static string AgentPath(string png) => Path.Combine(Dir(png), Path.GetFileNameWithoutExtension(png) + ".claude.png");
        /// <summary>Zrzut bez oznaczeń dla modelu AI (rozmycia zostają – w przeciwieństwie do <see cref="CleanPath"/>).</summary>
        public static string OriginalPath(string png) => Path.Combine(Dir(png), Path.GetFileNameWithoutExtension(png) + ".oryginal.png");
        public static bool Has(string png) => File.Exists(CleanPath(png)) && File.Exists(DataPath(png));

        public static Snip Load(string png)
        {
            try { return Json.Load<Snip>(DataPath(png)); } catch { return null; }
        }

        public static void Save(string png, Snip snip)
        {
            var d = new DirectoryInfo(Dir(png));
            if (!d.Exists) { d.Create(); try { d.Attributes |= FileAttributes.Hidden; } catch { } }
            Json.Save(DataPath(png), snip);
        }
    }
}
