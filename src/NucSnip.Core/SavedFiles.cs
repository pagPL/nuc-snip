using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NucSnip.Core
{
    /// <summary>
    /// Kasowanie zapisanych zrzutów. Pliki programu poznajemy po danych w ukrytym .snip (nie po nazwie), więc zrzuty Windows,
    /// zdjęcia z telefonu i cudze pliki .md nigdy nie trafiają na listę. Tylko ten jeden folder, bez podfolderów projektów.
    /// </summary>
    public static class SavedFiles
    {
        const string OriginalSuffix = " oryginał.png";   // Settings.KeepOriginal

        static IEnumerable<string> Saved(string folder)
        {
            string dir = Path.Combine(folder ?? "", EditStore.Folder);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(dir)) return Enumerable.Empty<string>();
            return Directory.GetFiles(dir, "*.json").Select(f => Path.Combine(folder, Path.GetFileNameWithoutExtension(f) + ".png"));
        }

        static string Md(string png) => Path.ChangeExtension(png, ".md");
        static string Original(string png) => png.Substring(0, png.Length - ".png".Length) + OriginalSuffix;

        /// <summary>Widoczne w folderze obrazy zapisane przez program.</summary>
        public static List<string> Images(string folder) =>
            Saved(folder).SelectMany(p => new[] { p, Original(p) }).Where(File.Exists).ToList();

        /// <summary>Opisy .md zapisane przez program.</summary>
        public static List<string> Notes(string folder) => Saved(folder).Select(Md).Where(File.Exists).ToList();

        /// <summary>Obrazy razem z ukrytymi kopiami. Znaczniki (.json) zostają, dopóki jest .md – po nich poznajemy, że to nasz plik.</summary>
        public static List<string> ImageFiles(string folder) => Saved(folder).SelectMany(p =>
            new[] { p, Original(p), EditStore.CleanPath(p), EditStore.AgentPath(p), EditStore.OriginalPath(p) }
                .Concat(File.Exists(Md(p)) ? new string[0] : new[] { EditStore.DataPath(p) })).Where(File.Exists).ToList();

        /// <summary>Opisy .md; znaczniki (.json) tylko tam, gdzie nie ma już obrazu.</summary>
        public static List<string> NoteFiles(string folder) => Saved(folder).Where(p => File.Exists(Md(p))).SelectMany(p =>
            File.Exists(p) || File.Exists(Original(p)) ? new[] { Md(p) } : new[] { Md(p), EditStore.DataPath(p) }).ToList();
    }
}
