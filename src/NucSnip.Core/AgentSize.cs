using System;

namespace NucSnip.Core
{
    /// <summary>
    /// Rozmiar obrazu „dla agenta”: zamiast pikseli fizycznych (przy skalowaniu Windows 150% jest ich 2,25× więcej)
    /// dajemy 1 piksel na punkt logiczny ekranu i pilnujemy limitu dłuższego boku. Model liczy obraz w tokenach
    /// mniej więcej jako szerokość × wysokość / 750, więc mniej pikseli = mniej tokenów, a czytelność zostaje.
    /// </summary>
    public static class AgentSize
    {
        public const int DefaultMaxLongEdge = 1568;
        public const int DefaultMaxPixels = 1_150_000;

        public struct Size
        {
            public int Width;
            public int Height;
            public Size(int w, int h) { Width = w; Height = h; }
            public override string ToString() => Width + "×" + Height;
        }

        /// <param name="width">szerokość w pikselach fizycznych</param>
        /// <param name="height">wysokość w pikselach fizycznych</param>
        /// <param name="dpiScale">skala ekranu Windows: 1.0, 1.25, 1.5, 2.0…</param>
        public static Size Target(int width, int height, double dpiScale,
                                  int maxLongEdge = DefaultMaxLongEdge, int maxPixels = DefaultMaxPixels)
        {
            if (width <= 0 || height <= 0) return new Size(Math.Max(width, 0), Math.Max(height, 0));
            if (dpiScale < 1.0) dpiScale = 1.0;
            double f = 1.0 / dpiScale;
            double w = width * f, h = height * f;
            double longEdge = Math.Max(w, h);
            if (maxLongEdge > 0 && longEdge > maxLongEdge) { double g = maxLongEdge / longEdge; w *= g; h *= g; }
            if (maxPixels > 0 && w * h > maxPixels) { double g = Math.Sqrt(maxPixels / (w * h)); w *= g; h *= g; }
            return new Size(Math.Max(1, (int)Math.Round(w)), Math.Max(1, (int)Math.Round(h)));
        }

        /// <summary>Przybliżona liczba tokenów obrazu (szer × wys / 750).</summary>
        public static int Tokens(int width, int height) => (int)Math.Ceiling(width * (double)height / 750.0);

        /// <summary>Tokeny tekstu – zgrubnie 1 token na ok. 3 znaki (polski tekst).</summary>
        public static int TextTokens(string text) => string.IsNullOrEmpty(text) ? 0 : (int)Math.Ceiling(text.Length / 3.0);
    }
}
