using System.Drawing;
using System.IO;
using System.Reflection;

namespace NucSnip
{
    /// <summary>
    /// Wariant programu, wybierany przy budowie. Domyślny: nuc. Własny wariant: folder z icon.ico, logo.png i Brand.cs
    /// (partial class Brand z Id, Title i kolorami) – dotnet build -p:Brand=nazwa -p:BrandDir=ścieżka.
    /// Nazwa, logo, kolory i plik ustawień osobno, więc warianty mogą działać obok siebie.
    /// </summary>
    static partial class Brand
    {
        static Color H(string hex) => ColorTranslator.FromHtml(hex);
        public const string DefaultHotkey = "Win+Shift+Q";

#if !BRAND_EXTERNAL
        public const string Id = "nuc-snip";
        public const string Title = "NUC Snip";
        // skórka nuc (żółty akcent, ciemny tekst na przyciskach)
        public static readonly Color BarBg = H("#2b2d31"), BarHover = H("#40434a"), CanvasBg = H("#323439");
        public static readonly Color SideBg = H("#e6e7e9"), Border = H("#d0d2d6"), Text = H("#2b2d31"), Muted = H("#5b5e65");
        public static readonly Color Accent = H("#ffc93c"), AccentHover = H("#ffd466"), AccentText = H("#2b2d31");
        public static readonly Color Highlight = H("#ffc93c");
#endif

        /// <summary>Logo wariantu (wbudowane w exe, 64 px).</summary>
        public static Image Logo()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                foreach (var n in asm.GetManifestResourceNames())
                    if (n.EndsWith("logo.png"))
                        using (var s = asm.GetManifestResourceStream(n))
                        using (var ms = new MemoryStream())
                        {
                            s.CopyTo(ms); ms.Position = 0;
                            return new Bitmap(Image.FromStream(ms));
                        }
            }
            catch { }
            return null;
        }
    }
}
