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

                int tok = AgentSize.Tokens(snip.AgentWidth, snip.AgentHeight);
                string where = exactPng != null ? "poprawiono " + snip.FileName
                             : besideFile != null ? "obok oryginału (" + snip.FileName + ")"
                             : notebook.Active != null ? notebook.Active.Name + " / " + Path.GetFileName(folder) : "folder zrzutów";
                switch (mode)
                {
                    case OutputMode.Chat:
                        using (var small = AgentImage(burned, snip, settings))
                            CopyImageAndText(small, Prompt.ForChat(snip));
                        return new Result { PngPath = png, Message = "Skopiowano obraz + uwagi (~" + tok + " tok.). Ctrl+V; jeśli wkleił się tylko obraz – tekst jest pod Win+V. Zapis: " + where };
                    case OutputMode.ImageOnly:
                        using (var small = AgentImage(burned, snip, settings))
                            CopyImageAndText(small, null);
                        return new Result { PngPath = png, Message = "Skopiowano obraz (~" + tok + " tok.). Zapis: " + where };
                    case OutputMode.ClaudeCode:
                    {
                        // @ wskazuje zmniejszoną kopię (mniej tokenów); przy „pełnej rozdzielczości” – zapisany PNG
                        string target = png; bool small = false;
                        if (settings.AgentSizeOnClipboard)
                            try
                            {
                                using (var a = Renderer.Resize(burned, snip.AgentWidth, snip.AgentHeight)) a.Save(EditStore.AgentPath(png), ImageFormat.Png);
                                target = EditStore.AgentPath(png); small = true;
                            }
                            catch { }
                        SetClipboard(() => Clipboard.SetText(Prompt.ForClaudeCode(snip, target, small)));
                        return new Result { PngPath = png, Message = "Skopiowano @ścieżkę + uwagi dla agenta AI (~" + (small ? tok : AgentSize.Tokens(snip.Width, snip.Height)) + " tok.). Zapis: " + where };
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
