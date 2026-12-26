using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using NucSnip.Core;

namespace NucSnip
{
    /// <summary>Zapis PNG + .md i schowek.</summary>
    static class Output
    {
        public sealed class Result
        {
            public string PngPath;
            public string Message;
        }

        /// <param name="besideFile">przeglądarka: zapisz „&lt;nazwa&gt; opis.png” obok tego pliku, poza notatnikiem</param>
        /// <param name="exactPng">ponowna edycja: nadpisz ten plik (i jego .md)</param>
        public static Result Save(Bitmap crop, Snip snip, double dpiScale, OutputMode mode, Settings settings, Notebook notebook,
                                  string besideFile = null, string exactPng = null)
        {
            // „tylko tekst” dotyczy czatu i agenta; sam obraz i wersja dla ludzi idą jak zwykle
            if (mode == OutputMode.ImageOnly || mode == OutputMode.People) { snip.TextOnly = false; snip.OcrText = null; }
            string folder = exactPng != null ? Path.GetDirectoryName(exactPng)
                          : besideFile != null ? Path.GetDirectoryName(besideFile) : notebook.TargetFolder();
            string baseName = exactPng != null ? Path.GetFileNameWithoutExtension(exactPng)
                            : besideFile != null ? Browse.DescribedBaseName(besideFile) : Naming.FreeBaseName(folder, snip.Taken);
            snip.FileName = baseName + ".png";
            string png = Path.Combine(folder, snip.FileName);

            using (var burned = Renderer.Burn(crop, snip.Annotations, Math.Max(1.0, dpiScale)))
            {
                burned.Save(png, ImageFormat.Png);
                if (settings.KeepOriginal) crop.Save(Path.Combine(folder, baseName + " oryginał.png"), ImageFormat.Png);
                File.WriteAllText(Path.Combine(folder, baseName + ".md"), Prompt.Sidecar(snip), new UTF8Encoding(false));
                // do ponownej edycji: czysty obraz + znaczniki (ukryty podfolder .snip)
                try
                {
                    EditStore.Save(png, snip);
                    crop.Save(EditStore.CleanPath(png), ImageFormat.Png);
                }
                catch { /* brak miejsca / uprawnień – zrzut i tak jest zapisany */ }
                if (besideFile == null && exactPng == null) notebook.Record(folder, snip);

                bool two = snip.WithOriginal && SaveOriginal(crop, snip, dpiScale, png, settings);
                int tok = AgentTokens(snip, two && mode != OutputMode.ClaudeCode) * (two && mode == OutputMode.ClaudeCode ? 2 : 1);
                string what = two ? "obraz (z uwagami i oryginał)" : "obraz";
                string where = exactPng != null ? "poprawiono " + snip.FileName
                             : besideFile != null ? "obok oryginału (" + snip.FileName + ")"
                             : notebook.Active != null ? notebook.Active.Name + " / " + Path.GetFileName(folder) : "folder zrzutów";
                switch (mode)
                {
                    case OutputMode.Chat when snip.TextOnly:
                        SetClipboard(() => Clipboard.SetText(Prompt.ForChat(snip)));
                        return new Result { PngPath = png, Message = "Skopiowano sam tekst ze zrzutu (~" + AgentSize.TextTokens(Prompt.ForChat(snip)) + " tok., z obrazem byłoby o ~" + tok + " więcej). Zapis: " + where };
                    case OutputMode.Chat:
                        using (var img = ForAgent(burned, snip, two ? png : null, dpiScale, settings))
                            CopyImageAndText(img, Prompt.ForChat(snip, two));
                        return new Result { PngPath = png, Message = "Skopiowano " + what + " + uwagi (~" + tok + " tok.). Ctrl+V; jeśli wkleił się tylko obraz – tekst jest pod Win+V. Zapis: " + where };
                    case OutputMode.ImageOnly:
                        using (var img = ForAgent(burned, snip, two ? png : null, dpiScale, settings))
                            CopyImageAndText(img, null);
                        return new Result { PngPath = png, Message = "Skopiowano " + what + " (~" + tok + " tok.). Zapis: " + where };
                    case OutputMode.ClaudeCode:
                    {
                        // @ wskazuje zmniejszoną kopię (mniej tokenów); przy „pełnej rozdzielczości” – zapisany PNG
                        string target = png; bool small = false;
                        if (snip.TextOnly)
                        {
                            SetClipboard(() => Clipboard.SetText(Prompt.ForClaudeCode(snip, png)));
                            return new Result { PngPath = png, Message = "Skopiowano sam tekst ze zrzutu dla agenta AI (~" + AgentSize.TextTokens(Prompt.ForClaudeCode(snip, png)) + " tok.). Zapis: " + where };
                        }
                        if (settings.AgentSizeOnClipboard)
                            try
                            {
                                using (var a = Renderer.Resize(burned, snip.AgentWidth, snip.AgentHeight)) a.Save(EditStore.AgentPath(png), ImageFormat.Png);
                                target = EditStore.AgentPath(png); small = true;
                            }
                            catch { }
                        SetClipboard(() => Clipboard.SetText(Prompt.ForClaudeCode(snip, target, small, two ? EditStore.OriginalPath(png) : null)));
                        return new Result { PngPath = png, Message = "Skopiowano @ścieżkę + uwagi dla agenta AI (~" + (small ? tok : AgentSize.Tokens(snip.Width, snip.Height) * (two ? 2 : 1)) + " tok.). Zapis: " + where };
                    }
                    case OutputMode.People:
                    {
                        string text = Prompt.ForChat(snip);
                        using (var withLegend = Renderer.WithLegend(burned, text, Math.Max(1.0, dpiScale)))
                            CopyForPeople(withLegend, text);
                        return new Result { PngPath = png, Message = "Skopiowano dla ludzi (Teams, mail): obraz z listą uwag pod spodem. Zapis: " + where };
                    }
                    default:
                        return new Result { PngPath = png, Message = "Zapisano: " + where };
                }
            }
        }

        /// <summary>Zrzut bez oznaczeń w rozmiarze dla AI, obok danych do ponownej edycji. false = nie udało się zapisać.</summary>
        static bool SaveOriginal(Bitmap crop, Snip snip, double dpiScale, string png, Settings settings)
        {
            try
            {
                using (var clean = Renderer.Original(crop, snip.Annotations, Math.Max(1.0, dpiScale)))
                using (var img = AgentImage(clean, snip, settings)) img.Save(EditStore.OriginalPath(png), ImageFormat.Png);
                return true;
            }
            catch { return false; }
        }

        /// <summary>Obraz do schowka; z oryginałem (<paramref name="originalOf"/> = zapisany PNG) dwie wersje w jednym obrazie.</summary>
        public static Bitmap ForAgent(Bitmap burned, Snip snip, string originalOf, double dpiScale, Settings settings)
        {
            var img = AgentImage(burned, snip, settings);
            if (originalOf == null) return img;
            using (img)
            using (var file = new Bitmap(EditStore.OriginalPath(originalOf)))
            using (var original = Renderer.Resize(file, img.Width, img.Height))
                return Renderer.Pair(img, original, settings.AgentSizeOnClipboard ? 1.0 : Math.Max(1.0, dpiScale));
        }

        static int AgentTokens(Snip snip, bool two)
        {
            if (!two) return AgentSize.Tokens(snip.AgentWidth, snip.AgentHeight);
            var p = OriginalView.Pair(snip.AgentWidth, snip.AgentHeight);
            return AgentSize.Tokens(p.Width, p.Height);
        }

        static Bitmap AgentImage(Bitmap burned, Snip snip, Settings settings) =>
            settings.AgentSizeOnClipboard ? Renderer.Resize(burned, snip.AgentWidth, snip.AgentHeight) : (Bitmap)burned.Clone();

        /// <summary>
        /// Najpierw sam tekst, potem obraz + tekst w jednym wpisie. Dzięki temu w historii schowka (Win+V)
        /// są oba wpisy, a programy, które przy wklejaniu biorą tylko obraz, nie gubią uwag.
        /// </summary>
        public static void CopyImageAndText(Bitmap image, string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                SetClipboard(() => Clipboard.SetText(text));
                Thread.Sleep(150); // historia schowka zapisuje osobny wpis
            }
            var data = new DataObject();
            data.SetImage(image);                         // CF_BITMAP / CF_DIB
            var ms = new MemoryStream();
            image.Save(ms, ImageFormat.Png);
            data.SetData("PNG", false, ms);                // przeglądarki i Office wolą PNG
            if (!string.IsNullOrEmpty(text)) data.SetText(text, TextDataFormat.UnicodeText);
            SetClipboard(() => Clipboard.SetDataObject(data, true));
        }

        /// <summary>Teams / Outlook / Word: obraz z wypisanymi uwagami + HTML (tekst i obraz w jednym) + sam tekst.</summary>
        public static void CopyForPeople(Bitmap image, string text)
        {
            var data = new DataObject();
            data.SetImage(image);
            var ms = new MemoryStream();
            image.Save(ms, ImageFormat.Png);
            data.SetData("PNG", false, ms);
            string html = ClipHtml.Build(ClipHtml.Body(text, Convert.ToBase64String(ms.ToArray())));
            data.SetData(DataFormats.Html, false, new MemoryStream(Encoding.UTF8.GetBytes(html)));
            data.SetText(text, TextDataFormat.UnicodeText);
            SetClipboard(() => Clipboard.SetDataObject(data, true));
        }

        public static void SetClipboard(Action a)
        {
            for (int i = 0; ; i++)
            {
                try { a(); return; }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    if (i >= 9) throw new InvalidOperationException("Schowek jest zajęty przez inny program – zrzut zapisany, skopiuj go z folderu.");
                    Thread.Sleep(100);
                }
            }
        }
    }
}
