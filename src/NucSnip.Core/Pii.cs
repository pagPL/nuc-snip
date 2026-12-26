using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NucSnip.Core
{
    /// <summary>
    /// Adresy e-mail i numery telefonów w tekście ze zrzutu. Lepiej zamazać coś za dużo niż pominąć, ale kwoty, daty,
    /// adresy IP i wersje programów zostają czytelne.
    /// </summary>
    public static class Pii
    {
        public enum Kind { Mail, Phone }

        public struct Span { public Kind Kind; public int Start, Length; }

        public struct Hit { public Kind Kind; public int X, Y, W, H; }

        const RegexOptions Opt = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
        const string S = @"[ .\-–]";                       // przerwa w numerze
        const string Before = @"(?<!\d[ .,\-–/])(?<![\w/#])";
        const string After = @"(?!\w)(?![ .\-–]\d{3}(?!\d))(?![\-–/.,]\d)";

        // rozpoznawanie potrafi dodać spację przy @ albo przed kropką i pomylić @ z © lub ®
        const string Local = @"[\w.+\-]*\w";
        static readonly Regex Mail = new Regex(
            Local + @" ?@ ?[\w\-]+(?: ?\. ?[\w\-]+)* ?\. ?(?:pl|com|eu|org|net|gov|edu|info|io|de)(?!\w|\.\w)"   // spacje tylko przy znanej końcówce
            + "|" + Local + @"(?: ?@ ?|[©®])[\w\-]+(?:\.[\w\-]+)*\.[a-z]{2,}(?!\w)"
            + "|" + Local + @"@[\w.\-]*[a-z][\w.\-]*(?:…|\.\.)", Opt);                                            // ucięty: „jan@fir…”
        static readonly Regex International = new Regex(@"(?<![\w+])(?:\+ ?|00(?=[1-9]))\(?\d{1,3}\)?(?:[ .\-–/]?\(?\d{1,4}\)?){2,6}(?!\w)", Opt);
        static readonly Regex Triples = new Regex(Before + @"\d{3}" + S + @"?\d{3}" + S + @"?\d{3}" + After, Opt);
        static readonly Regex Landline = new Regex(Before + @"(?:\(0?\d{2}\) ?|0?\d{2}[ \-–])\d{3}[ \-–]?\d{2}[ \-–]?\d{2}" + After, Opt);
        static readonly Regex American = new Regex(Before + @"(?:\(\d{3}\) ?|\d{3}[\-.])\d{3}[\-.]\d{4}" + After, Opt);
        static readonly Regex Labelled = new Regex(@"(?<!\w)(?:tel|telefon(?:u|y|iczny)?|kom|komórk(?:a|i|owy)|mobile|phone|fax|faks|infolinia|whatsapp)(?!\w)[ .:]*(?:nr[ .:]*)?([+(]?\d[\d ()./\-–]{5,18}\d)(?!\w)", Opt);
        static readonly Regex Amount = new Regex(@"\G ?(?:zł|PLN|EUR|USD|GBP|CHF|€|\$|£|%|szt|kg|km|m2|m²|[KMGT]B|B|bajt)(?!\w)", Opt);

        static readonly HashSet<string> MobilePrefix = new HashSet<string> { "45", "50", "51", "53", "57", "60", "66", "69", "72", "73", "78", "79", "88" };
        static readonly HashSet<string> AreaPrefix = new HashSet<string> {
            "12", "13", "14", "15", "16", "17", "18", "22", "23", "24", "25", "29", "32", "33", "34", "41", "42", "43", "44", "46", "48", "52", "54", "55", "56", "58", "59",
            "61", "62", "63", "65", "67", "68", "71", "74", "75", "76", "77", "81", "82", "83", "84", "85", "86", "87", "89", "91", "94", "95" };

        public static List<Span> Find(string text)
        {
            var found = new List<Span>();
            if (string.IsNullOrEmpty(text)) return found;
            void Add(Kind k, int start, int length)
            {
                if (!found.Any(f => start < f.Start + f.Length && start + length > f.Start)) found.Add(new Span { Kind = k, Start = start, Length = length });
            }
            foreach (Match m in Mail.Matches(text)) Add(Kind.Mail, m.Index, m.Length);
            foreach (Match m in Labelled.Matches(text)) if (Digits(m.Groups[1].Value).Length >= 7) Add(Kind.Phone, m.Groups[1].Index, m.Groups[1].Length);
            foreach (Match m in International.Matches(text)) if (Between(Digits(m.Value).Length, 9, 15) && !IsAmount(text, m)) Add(Kind.Phone, m.Index, m.Length);
            foreach (Match m in American.Matches(text)) Add(Kind.Phone, m.Index, m.Length);
            foreach (Match m in Triples.Matches(text))
            {
                string d = Digits(m.Value);
                if (MobilePrefix.Contains(d.Substring(0, 2)) && !d.EndsWith("000000") && !IsAmount(text, m)) Add(Kind.Phone, m.Index, m.Length);
            }
            foreach (Match m in Landline.Matches(text))
            {
                string d = Digits(m.Value).TrimStart('0');
                if (d.Length == 9 && AreaPrefix.Contains(d.Substring(0, 2)) && !IsAmount(text, m)) Add(Kind.Phone, m.Index, m.Length);
            }
            return found.OrderBy(f => f.Start).ToList();
        }

        /// <summary>Miejsca do zamazania na zrzucie: całe słowa, z małym zapasem.</summary>
        public static List<Hit> Find(OcrPage page, double unit)
        {
            var hits = new List<Hit>();
            if (page == null) return hits;
            int pad = (int)Math.Ceiling(3 * unit);
            foreach (var cell in page.Cells())
            {
                var sb = new StringBuilder(); var at = new List<int>();
                foreach (var w in cell) { if (sb.Length > 0) sb.Append(' '); at.Add(sb.Length); sb.Append(w.Text); }
                foreach (var s in Find(sb.ToString()))
                {
                    var words = cell.Where((w, i) => at[i] < s.Start + s.Length && at[i] + w.Text.Length > s.Start).ToList();
                    int l = words.Min(w => w.X) - pad, t = words.Min(w => w.Y) - pad, r = words.Max(w => w.Right) + pad, b = words.Max(w => w.Bottom) + pad;
                    hits.Add(new Hit { Kind = s.Kind, X = l, Y = t, W = r - l, H = b - t });
                }
            }
            return hits;
        }

        /// <summary>Ten sam tekst z ukrytymi danymi – np. tytuł okna poczty przy zamazanym zrzucie.</summary>
        public static string Mask(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            foreach (var s in Enumerable.Reverse(Find(text))) text = text.Substring(0, s.Start) + OcrText.Hidden + text.Substring(s.Start + s.Length);
            return text;
        }

        static string Digits(string s) => new string(s.Where(c => c >= '0' && c <= '9').ToArray());
        static bool Between(int v, int lo, int hi) => v >= lo && v <= hi;
        static bool IsAmount(string text, Match m) => Amount.IsMatch(text, m.Index + m.Length);
    }
}
