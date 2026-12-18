using System;
using System.Globalization;

namespace NucSnip.Core
{
    /// <summary>Daty w plikach jako tekst „2026-12-17T20:15:30” (czas lokalny, bez strefy) – bezpiecznie w każdej strefie.</summary>
    public static class Dates
    {
        const string Format = "yyyy-MM-ddTHH:mm:ss";
        public static string Write(DateTime d) => d == DateTime.MinValue ? "" : d.ToString(Format, CultureInfo.InvariantCulture);
        public static DateTime Read(string s) =>
            DateTime.TryParseExact(s, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.MinValue;
    }
}
