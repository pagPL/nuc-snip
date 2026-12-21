using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NucSnip.Core
{
    /// <summary>Przeglądarka zrzutów: zdjęcia w folderze (np. zsynchronizowane z telefonu), od najstarszego do najnowszego.</summary>
    public static class Browse
    {
        public const string DescribedSuffix = " opis";
        static readonly string[] Ext = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

        public static bool IsImage(string path) => Ext.Contains((Path.GetExtension(path) ?? "").ToLowerInvariant());

        /// <summary>Plik już opisany przez nuc-snip („… opis.png”) – pomijamy przy przewijaniu.</summary>
        public static bool IsDescribed(string path) =>
            Path.GetFileNameWithoutExtension(path).EndsWith(DescribedSuffix, StringComparison.OrdinalIgnoreCase);

        /// <summary>Zdjęcia do przewijania, posortowane po czasie zapisu (najnowsze na końcu).</summary>
        public static List<string> Images(string folder, Func<string, DateTime> time = null)
        {
            if (!Directory.Exists(folder)) return new List<string>();
            time = time ?? File.GetLastWriteTime;
            return Directory.GetFiles(folder).Where(f => IsImage(f) && !IsDescribed(f))
                            .OrderBy(time).ThenBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>„Screenshot_20261217-201530.jpg” ➜ „Screenshot_20261217-201530 opis” (PNG + .md obok oryginału).</summary>
        public static string DescribedBaseName(string original) => Path.GetFileNameWithoutExtension(original) + DescribedSuffix;

        /// <summary>Pełna ścieżka opisanej kopii: obok oryginału, „… opis.png”.</summary>
        public static string DescribedPath(string original) =>
            Path.Combine(Path.GetDirectoryName(original) ?? "", DescribedBaseName(original) + ".png");

        /// <summary>
        /// Gdzie leżą zapisane uwagi do zdjęcia: sam plik (nasz zrzut) albo jego opisana kopia obok
        /// (zdjęcie z telefonu opisane wcześniej – także automatycznie przy przejściu strzałką). null = brak uwag.
        /// </summary>
        public static string SavedPng(string path, Func<string, bool> hasData)
        {
            if (hasData(path)) return path;
            if (IsDescribed(path)) return null;
            string d = DescribedPath(path);
            return hasData(d) ? d : null;
        }

        /// <summary>
        /// Zrzut z telefonu (pionowy, gęsty ekran) ma ~2,5–3,5 piksela na punkt. Dla Claude wystarczy ~1 piksel na punkt
        /// (szerokość telefonu ~411 punktów), więc zwracamy skalę, jak dla monitora 250–350%. Dla zrzutów z PC – 1.
        /// </summary>
        public static double GuessScale(int width, int height)
        {
            if (width <= 0 || height <= 0) return 1.0;
            bool phone = height >= width * 1.6 && width >= 600 && width <= 1600;
            if (!phone) return 1.0;
            return Math.Max(1.0, Math.Min(4.0, width / 411.0));
        }
    }
}
