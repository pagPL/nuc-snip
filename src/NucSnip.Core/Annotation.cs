using System.Collections.Generic;
using System.Runtime.Serialization;

namespace NucSnip.Core
{
    /// <summary>Rodzaje adnotacji na zrzucie.</summary>
    public enum AnnotationKind { Box, Arrow, Step, Bubble, Text, Blur }

    /// <summary>Punkt w pikselach obrazu (przed skalowaniem dla agenta).</summary>
    [DataContract]
    public struct Pt
    {
        [DataMember] public int X;
        [DataMember] public int Y;
        public Pt(int x, int y) { X = x; Y = y; }
    }

    /// <summary>
    /// Jedna adnotacja. Box/Ellipse: A = lewy górny róg, B = prawy dolny. Arrow: A = początek, B = grot.
    /// Step: A = środek znacznika. Bubble: A = czubek ogonka (wskazywany punkt), B = środek dymka. Text: A = lewy górny róg.
    /// Note = pełna uwaga do listy (tekst dla agenta). Na obrazku Box/Arrow/Step pokazują tylko numer,
    /// Bubble i Text pokazują swój tekst (krótki).
    /// </summary>
    [DataContract]
    public class Annotation
    {
        [DataMember] public AnnotationKind Kind;
        [DataMember] public Pt A;
        [DataMember] public Pt B;
        [DataMember] public string Color = Palette.Red;
        [DataMember] public string Note = "";

        /// <summary>Numer na liście uwag (1..n) albo 0, gdy adnotacja nie ma numeru (np. rozmycie).</summary>
        [DataMember] public int Number;

        /// <summary>
        /// Grupa „jeden numer – wiele wskazań” (0 = brak). Strzałki/znaczniki z tą samą grupą dzielą numer i uwagę;
        /// uwaga jest w pierwszym z grupy (w kolejności rysowania).
        /// </summary>
        [DataMember] public int Group;

        public bool IsNumbered => Kind == AnnotationKind.Box || Kind == AnnotationKind.Arrow
                                  || Kind == AnnotationKind.Step || Kind == AnnotationKind.Bubble;

        /// <summary>Punkt, do którego odnosi się uwaga (do opisu położenia słowami).</summary>
        public Pt Anchor
        {
            get
            {
                switch (Kind)
                {
                    case AnnotationKind.Box:
                    case AnnotationKind.Blur:
                        return new Pt((A.X + B.X) / 2, (A.Y + B.Y) / 2);
                    case AnnotationKind.Arrow:
                        return B; // grot wskazuje rzecz
                    default:
                        return A;
                }
            }
        }

        public static string KindLabel(AnnotationKind k)
        {
            switch (k)
            {
                case AnnotationKind.Box: return "ramka";
                case AnnotationKind.Arrow: return "strzałka";
                case AnnotationKind.Step: return "znacznik";
                case AnnotationKind.Bubble: return "dymek";
                case AnnotationKind.Text: return "tekst";
                default: return "rozmycie";
            }
        }
    }

    public static class Palette
    {
        public const string Red = "#E5262B";
        public const string Orange = "#F28C18";
        public const string Green = "#1A9E4B";
        public const string Blue = "#1F6FEB";
        public const string Black = "#1B1B1B";
        public const string Yellow = "#F2B705"; // dawny kolor – zostaje dla starych zapisów
        public static readonly IReadOnlyList<string> All = new[] { Red, Orange, Green, Blue, Black };

        /// <summary>Klawisz koloru (z Alt): Alt+R czerwony, Alt+O pomarańczowy, Alt+G zielony, Alt+B niebieski, Alt+K czarny.</summary>
        public static string ForKey(char k)
        {
            switch (char.ToUpperInvariant(k))
            {
                case 'R': return Red;
                case 'O': return Orange;
                case 'G': return Green;
                case 'B': return Blue;
                case 'K': return Black;
                default: return null;
            }
        }

        public static string Name(string hex)
        {
            switch ((hex ?? "").ToUpperInvariant())
            {
                case Red: return "czerwony";
                case Orange: return "pomarańczowy";
                case Green: return "zielony";
                case Blue: return "niebieski";
                case Black: return "czarny";
                default: return "kolor";
            }
        }

        /// <summary>
        /// Tryb „kolor = status zgłoszenia”: czerwony do poprawy, pomarańczowy do sprawdzenia, zielony OK (akceptacja).
        /// Niebieski i czarny – bez statusu (zwykła informacja). Zwraca null, gdy kolor nie niesie statusu.
        /// </summary>
        public static string Status(string hex)
        {
            switch ((hex ?? "").ToUpperInvariant())
            {
                case Red: return "do poprawy";
                case Orange: return "do sprawdzenia";
                case Yellow: return "do sprawdzenia";
                case Green: return "OK";
                default: return null;
            }
        }
    }

    public static class Recolor
    {
        /// <summary>Zmienia kolor zaznaczonej adnotacji (myszą z paska albo Alt+litera). false = nic nie zaznaczono.</summary>
        public static bool Apply(IList<Annotation> items, int selected, string hex)
        {
            if (items == null || selected < 0 || selected >= items.Count || string.IsNullOrEmpty(hex)) return false;
            items[selected].Color = hex;
            return true;
        }
    }

    public static class Numbering
    {
        /// <summary>Nadaje numery 1..n adnotacjom z numerem, w kolejności rysowania. Grupa dostaje jeden numer.</summary>
        public static void Renumber(IList<Annotation> items)
        {
            int n = 0;
            var groups = new Dictionary<int, int>();
            foreach (var a in items)
            {
                if (!a.IsNumbered) { a.Number = 0; continue; }
                if (a.Group > 0 && groups.TryGetValue(a.Group, out int g)) { a.Number = g; continue; }
                a.Number = ++n;
                if (a.Group > 0) groups[a.Group] = n;
            }
        }

        /// <summary>Pierwsza adnotacja każdego numeru (ta z uwagą) razem z resztą wskazań tego numeru.</summary>
        public static List<List<Annotation>> ByNumber(IList<Annotation> items)
        {
            Renumber(items);
            var list = new List<List<Annotation>>();
            var byNum = new Dictionary<int, List<Annotation>>();
            foreach (var a in items)
            {
                if (a.Number <= 0) continue;
                if (!byNum.TryGetValue(a.Number, out var l)) { l = new List<Annotation>(); byNum[a.Number] = l; list.Add(l); }
                l.Add(a);
            }
            return list;
        }
    }
}
