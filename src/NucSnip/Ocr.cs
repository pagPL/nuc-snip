using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using NucSnip.Core;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Security.Cryptography;

namespace NucSnip
{
    /// <summary>
    /// Tekst ze zrzutu: rozpoznawanie wbudowane w Windows 10/11 (Windows.Media.Ocr) – bez internetu i bez dodatkowych plików.
    /// Osobna klasa, bo typy Windows ładują się dopiero przy pierwszym użyciu.
    /// </summary>
    static class Ocr
    {
        /// <summary>Piksele i rozmiar przygotowane na wątku okna – Bitmap nie wolno czytać z dwóch wątków naraz.</summary>
        public sealed class Input
        {
            public byte[] Bgra;
            public int Width, Height;
            public double Scale;
        }

        public static Input Prepare(Bitmap image, double dpi)
        {
            double scale = OcrScale.For(image.Width, image.Height, dpi, (int)OcrEngine.MaxImageDimension);
            int w = Math.Max(1, (int)Math.Round(image.Width * scale)), h = Math.Max(1, (int)Math.Round(image.Height * scale));
            using (var b = Renderer.Resize(image, w, h))
            {
                var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var px = new byte[w * h * 4];
                    for (int y = 0; y < h; y++) Marshal.Copy(d.Scan0 + y * d.Stride, px, y * w * 4, w * 4);
                    return new Input { Bgra = px, Width = w, Height = h, Scale = scale };
                }
                finally { b.UnlockBits(d); }
            }
        }

        /// <summary>Wywoływać poza wątkiem okna – czeka na wynik (zwykle ułamek sekundy).</summary>
        public static OcrPage Read(Input input)
        {
            var engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
            {
                var lang = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
                engine = lang == null ? null : OcrEngine.TryCreateFromLanguage(lang);
            }
            if (engine == null) throw new InvalidOperationException("Windows nie ma dodanego rozpoznawania tekstu. Ustawienia ➜ Czas i język ➜ Język i region ➜ dodaj polski z „Optycznym rozpoznawaniem znaków”.");
            using (var bmp = SoftwareBitmap.CreateCopyFromBuffer(CryptographicBuffer.CreateFromByteArray(input.Bgra), BitmapPixelFormat.Bgra8, input.Width, input.Height, BitmapAlphaMode.Ignore))
            {
                var op = engine.RecognizeAsync(bmp);
                for (int i = 0; op.Status == AsyncStatus.Started; i++)
                {
                    if (i > 3000) { op.Cancel(); throw new TimeoutException("Rozpoznawanie tekstu trwa za długo."); }
                    Thread.Sleep(10);
                }
                if (op.Status == AsyncStatus.Error) throw op.ErrorCode;
                double k = 1 / input.Scale;
                var page = new OcrPage();
                foreach (var line in op.GetResults().Lines)
                    page.Lines.Add(line.Words.Select(w => new Core.OcrWord(w.Text, (int)Math.Floor(w.BoundingRect.X * k), (int)Math.Floor(w.BoundingRect.Y * k),
                        (int)Math.Ceiling(w.BoundingRect.Width * k), (int)Math.Ceiling(w.BoundingRect.Height * k))).ToList());
                return page;
            }
        }
    }
}
