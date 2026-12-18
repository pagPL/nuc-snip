using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace NucSnip
{
    /// <summary>
    /// Czego dotyczy okno: pełna ścieżka pliku i miejsce w nim (Excel: arkusz i zaznaczenie, Word: strona,
    /// PowerPoint: slajd, Eksplorator: folder). Przez COM, bez bibliotek; gdy się nie da – pusto, bez błędu.
    /// Koszt dla Claude: kilkanaście tokenów, a od razu wie, który plik otworzyć.
    /// </summary>
    static class Office
    {
        public sealed class Info { public string Document = ""; public string Location = ""; }

        public static Info Detect(Native.WindowInfo w)
        {
            var info = new Info();
            if (w == null) return info;
            try
            {
                switch ((w.Process ?? "").ToUpperInvariant())
                {
                    case "EXCEL": Excel(w, info); break;
                    case "WINWORD": Word(w, info); break;
                    case "POWERPNT": PowerPoint(w, info); break;
                    case "EXPLORER": Explorer(w, info); break;
                }
            }
            catch { /* program zajęty (np. edycja komórki) albo brak COM – zostaje tytuł okna */ }
            return info;
        }

        static object Get(object o, string name, params object[] args) =>
            o?.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, args.Length == 0 ? null : args);

        static object Call(object o, string name, params object[] args) =>
            o?.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, o, args.Length == 0 ? null : args);

        static string S(object o) => o == null ? "" : Convert.ToString(o);

        /// <summary>Szukamy pliku, którego nazwa jest w tytule zrzuconego okna (gdy otwartych jest kilka).</summary>
        static object Match(object collection, string title, object active)
        {
            if (active != null && title.IndexOf(S(Get(active, "Name")), StringComparison.OrdinalIgnoreCase) >= 0) return active;
            int n = Convert.ToInt32(Get(collection, "Count"));
            for (int i = 1; i <= n; i++)
            {
                var item = Get(collection, "Item", i);
                string name = S(Get(item, "Name"));
                if (name.Length > 0 && title.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return item;
            }
            return active;
        }

        static void Excel(Native.WindowInfo w, Info info)
        {
            var app = Marshal.GetActiveObject("Excel.Application");
            var wb = Match(Get(app, "Workbooks"), w.Title ?? "", Get(app, "ActiveWorkbook"));
            if (wb == null) return;
            info.Document = S(Get(wb, "FullName"));
            string sheet = S(Get(Get(wb, "ActiveSheet"), "Name"));
            string sel = "";
            try { sel = S(Get(Get(app, "Selection"), "Address")).Replace("$", ""); } catch { }
            info.Location = "arkusz: " + sheet + (sel.Length > 0 && sel.Length < 60 ? " · zaznaczenie: " + sel : "");
        }

        static void Word(Native.WindowInfo w, Info info)
        {
            var app = Marshal.GetActiveObject("Word.Application");
            var doc = Match(Get(app, "Documents"), w.Title ?? "", Get(app, "ActiveDocument"));
            if (doc == null) return;
            info.Document = S(Get(doc, "FullName"));
            try { info.Location = "strona: " + S(Get(Get(app, "Selection"), "Information", 3 /*wdActiveEndPageNumber*/)); } catch { }
        }

        static void PowerPoint(Native.WindowInfo w, Info info)
        {
            var app = Marshal.GetActiveObject("PowerPoint.Application");
            var pres = Match(Get(app, "Presentations"), w.Title ?? "", Get(app, "ActivePresentation"));
            if (pres == null) return;
            info.Document = S(Get(pres, "FullName"));
            try { info.Location = "slajd: " + S(Get(Get(Get(Get(app, "ActiveWindow"), "View"), "Slide"), "SlideIndex")); } catch { }
        }

        static void Explorer(Native.WindowInfo w, Info info)
        {
            var t = Type.GetTypeFromProgID("Shell.Application");
            if (t == null) return;
            var shell = Activator.CreateInstance(t);
            var windows = Call(shell, "Windows");
            int n = Convert.ToInt32(Get(windows, "Count"));
            for (int i = 0; i < n; i++)
            {
                var win = Call(windows, "Item", i);
                if (win == null) continue;
                long hwnd = Convert.ToInt64(Get(win, "HWND"));
                if (hwnd != w.Handle.ToInt64()) continue;
                string path = S(Get(Get(Get(Get(win, "Document"), "Folder"), "Self"), "Path"));
                if (path.Length > 0) info.Document = path;
                return;
            }
        }
    }
}
