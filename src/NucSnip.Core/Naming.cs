using System;
using System.Globalization;
using System.IO;

namespace NucSnip.Core
{
    public static class Naming
    {
        /// <summary>„Zrzut 2026-12-17 201530” – po dacie, jak w Windows, sortuje się chronologicznie.</summary>
        public static string BaseName(DateTime t) =>
            "Zrzut " + t.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture);

        /// <summary>Wolna nazwa w folderze: dopisuje „ (2)”, „ (3)”… gdy plik już jest.</summary>
        public static string FreeBaseName(string folder, DateTime t, Func<string, bool> exists = null)
        {
            exists = exists ?? File.Exists;
            string b = BaseName(t);
            if (!exists(Path.Combine(folder, b + ".png"))) return b;
            for (int i = 2; ; i++)
            {
                string c = b + " (" + i + ")";
                if (!exists(Path.Combine(folder, c + ".png"))) return c;
            }
        }

        /// <summary>Nazwa bezpieczna jako folder (projekt).</summary>
        public static string SafeFolderName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "bez-projektu";
            var chars = name.Trim().ToCharArray();
            var bad = Path.GetInvalidFileNameChars();
            for (int i = 0; i < chars.Length; i++)
                if (Array.IndexOf(bad, chars[i]) >= 0 || chars[i] == '\\' || chars[i] == '/' || chars[i] == ':') chars[i] = '-';
            return new string(chars).TrimEnd('.', ' ');
        }

        public static string RoundFolder(int n) => "runda-" + n.ToString("00", CultureInfo.InvariantCulture);
    }
}
