using System;
using System.Collections.Generic;
using System.IO;

namespace NucSnip.Core
{
    /// <summary>
    /// „Wróć do ostatniego opisu”: lista ostatnio zapisanych zrzutów (najnowszy pierwszy) i szkic –
    /// zrzut zamknięty bez zapisu. Po pomyłce (Enter za wcześnie, zły skrót, Esc) skrót zrzutu + Ctrl+Z
    /// otwiera najnowszy z nich ze wszystkimi znacznikami i uwagami.
    /// </summary>
    public static class Recent
    {
        public const int Max = 10;

        /// <summary>Dopisuje plik na początek listy (bez powtórzeń, najwyżej <see cref="Max"/>).</summary>
        public static void Push(List<string> list, string path, int max = Max)
        {
            if (list == null || string.IsNullOrWhiteSpace(path)) return;
            list.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, path);
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
        }

        /// <summary>Pliki, które nadal istnieją (usunięte w Eksploratorze znikają z listy).</summary>
        public static List<string> Alive(List<string> list, Func<string, bool> exists = null)
        {
            exists = exists ?? File.Exists;
            var r = new List<string>();
            if (list != null) foreach (var p in list) if (!string.IsNullOrWhiteSpace(p) && exists(p)) r.Add(p);
            return r;
        }

        /// <summary>Szkic jest do przywrócenia, gdy coś na nim jest: znacznik albo zdanie „o co chodzi”.</summary>
        public static bool WorthKeeping(Snip s) =>
            s != null && ((s.Annotations != null && s.Annotations.Count > 0) || !string.IsNullOrWhiteSpace(s.Title));

        /// <summary>Co przywrócić: true = szkic (nowszy od ostatniego zapisu), false = ostatni zapisany zrzut.</summary>
        public static bool DraftIsNewer(DateTime? draft, DateTime? lastSaved) =>
            draft != null && (lastSaved == null || draft.Value > lastSaved.Value);
    }

    /// <summary>Szkic: czysty obraz + znaczniki zamkniętego bez zapisu zrzutu (folder programu w %LOCALAPPDATA%).</summary>
    public sealed class Draft
    {
        readonly string _png;
        public Draft(string folder) { _png = Path.Combine(folder, "szkic.png"); }

        public string ImagePath => EditStore.CleanPath(_png);
        public bool Has => EditStore.Has(_png);
        public DateTime? Time => Has ? File.GetLastWriteTime(EditStore.DataPath(_png)) : (DateTime?)null;
        public Snip Load() => Has ? EditStore.Load(_png) : null;

        /// <summary>Zapisuje znaczniki; obraz zapisuje wywołujący pod <see cref="ImagePath"/> (Core nie zna Bitmap).</summary>
        public void Save(Snip snip, Action<string> saveImage)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_png));
            EditStore.Save(_png, snip);          // tworzy też ukryty podfolder na obraz
            saveImage(ImagePath);
        }

        public void Clear()
        {
            try { if (File.Exists(EditStore.DataPath(_png))) File.Delete(EditStore.DataPath(_png)); } catch { }
            try { if (File.Exists(ImagePath)) File.Delete(ImagePath); } catch { }
        }
    }
}
