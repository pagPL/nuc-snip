using System.Collections.Generic;
using System.Runtime.Serialization;

namespace NucSnip.Core
{
    /// <summary>
    /// Rodzaje adnotacji na zrzucie. Numery trafiają do plików .snip – nowe dopisujemy tylko na końcu.
    /// Od Rect do DoubleArrow oraz Polyline: zwykłe kształty z bocznego paska (bez numeru, napis w środku opcjonalny).
    /// Highlight = zakreślacz: odręczna, półprzezroczysta linia (Points), też bez numeru.
    /// Erase = zamalowane miejsce po wyciętym fragmencie zrzutu, Patch = fragment zrzutu wstawiony w inne miejsce.
    /// </summary>
    public enum AnnotationKind
    {
        Box, Arrow, Step, Bubble, Text, Blur,
        Rect, RoundRect, Ellipse, Diamond, Triangle, Line, PlainArrow, DoubleArrow,
        Erase, Patch,
        Polyline,
        Highlight
    }

    /// <summary>Przebieg linii i strzałek: prosty, łamany pod kątem prostym, łukowy (Points = 4 punkty krzywej Béziera).</summary>
    public enum RouteKind { Straight, Elbow, Curve }

    /// <summary>Wypełnienie zamkniętego kształtu.</summary>
    public enum FillMode { None, Light, Solid }

    /// <summary>Punkt w pikselach obrazu (przed skalowaniem dla agenta).</summary>
    [DataContract]
    public struct Pt
    {
        [DataMember] public int X;
        [DataMember] public int Y;
        public Pt(int x, int y) { X = x; Y = y; }
    }

    /// <summary>
    /// Jedna adnotacja. Box i inne prostokątne (IsArea): A = lewy górny róg, B = prawy dolny. Arrow: A = początek, B = grot.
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

        /// <summary>Grubość linii w punktach ekranu; 0 = domyślna (stare zapisy).</summary>
        [DataMember] public int Width;
        [DataMember] public FillMode Fill;

        /// <summary>Patch: piksele fragmentu (PNG w base64). Własna kopia – przycięcie zrzutu jej nie psuje.</summary>
        [DataMember(EmitDefaultValue = false)] public string Data;
        /// <summary>Patch: skąd wycięto fragment (lewy górny róg) – do opisu „przeniesiony z … do …”.</summary>
        [DataMember] public Pt From;

        /// <summary>
        /// Wierzchołki: polilinii albo policzonej w edytorze trasy łącznika (razem z końcami). Puste = prosta A–B.
        /// </summary>
        [DataMember(EmitDefaultValue = false)] public List<Pt> Points;
        /// <summary>Mostki nad innymi łącznikami: pary początek, koniec liczone wzdłuż trasy (w pikselach).</summary>
        [DataMember(EmitDefaultValue = false)] public List<int> Hops;
        [DataMember(EmitDefaultValue = false)] public RouteKind Route;
        /// <summary>Polilinia zamknięta (np. ogrodzony teren) – można ją wypełnić.</summary>
        [DataMember(EmitDefaultValue = false)] public bool Closed;

        /// <summary>Id kształtu, do którego coś jest przyczepione (0 = nic).</summary>
        [DataMember(EmitDefaultValue = false)] public int Id;
        /// <summary>Id kształtu, którego trzyma się koniec A / B, i jego punkt: 0 góra, 1 prawo, 2 dół, 3 lewo.</summary>
        [DataMember(EmitDefaultValue = false)] public int GlueA;
        [DataMember(EmitDefaultValue = false)] public int GlueB;
        [DataMember(EmitDefaultValue = false)] public int PortA;
        [DataMember(EmitDefaultValue = false)] public int PortB;
        /// <summary>Rozgałęzienie: koniec stoi na innym łączniku (Glue = jego Id), w tym miejscu trasy (milionowe długości). 0 = nie. Rysujemy tam kropkę.</summary>
        [DataMember(EmitDefaultValue = false)] public int AtA;
        [DataMember(EmitDefaultValue = false)] public int AtB;
        /// <summary>Miejsce napisu na łączniku z odgałęzieniami (milionowe długości trasy); 0 = środek.</summary>
        [DataMember(EmitDefaultValue = false)] public int LabelAt;
        /// <summary>Grupa bloków przesuwanych razem w edytorze (0 = brak). Nie mylić z Group (wspólny numer).</summary>
        [DataMember(EmitDefaultValue = false)] public int Cluster;

        public const int DefaultWidth = 3;
        public int LineWidth => Width > 0 ? Width : DefaultWidth;
        /// <summary>Promień kropki połączenia w punktach – to samo w editor.html (dotR).</summary>
        public double DotRadius => 2.5 + 1.25 * LineWidth;
        /// <summary>Szerokość zakreślacza w punktach: przy zwykłej grubości 3 zakrywa jedną linijkę tekstu.</summary>
        public int HighlightWidth => 8 + 4 * LineWidth;

        /// <summary>Zwykły kształt z bocznego paska (bez numeru).</summary>
        public bool IsShape => (Kind >= AnnotationKind.Rect && Kind <= AnnotationKind.DoubleArrow) || Kind == AnnotationKind.Polyline || Kind == AnnotationKind.Highlight;
        /// <summary>Opisany prostokątem: A = lewy górny róg, B = prawy dolny.</summary>
        public bool IsArea => Kind == AnnotationKind.Box || Kind == AnnotationKind.Blur || Kind == AnnotationKind.Erase
                              || Kind == AnnotationKind.Patch || (IsShape && !IsLine && Kind != AnnotationKind.Polyline && Kind != AnnotationKind.Highlight);
        public bool IsLine => Kind == AnnotationKind.Line || Kind == AnnotationKind.PlainArrow || Kind == AnnotationKind.DoubleArrow;

        public bool IsNumbered => Kind == AnnotationKind.Box || Kind == AnnotationKind.Arrow
                                  || Kind == AnnotationKind.Step || Kind == AnnotationKind.Bubble;

        /// <summary>Punkt, do którego odnosi się uwaga (do opisu położenia słowami).</summary>
        public Pt Anchor
        {
            get
            {
                switch (Kind)
                {
                    case AnnotationKind.Step:
                    case AnnotationKind.Bubble:
                    case AnnotationKind.Text:
                        return A;
                    case AnnotationKind.PlainArrow:
                        return B;
                    default:
                        return new Pt((A.X + B.X) / 2, (A.Y + B.Y) / 2);
                    case AnnotationKind.Arrow:
                        return B; // grot wskazuje rzecz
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
                case AnnotationKind.Rect: return "prostokąt";
                case AnnotationKind.RoundRect: return "zaokrąglony prostokąt";
                case AnnotationKind.Ellipse: return "elipsa";
                case AnnotationKind.Diamond: return "romb";
                case AnnotationKind.Triangle: return "trójkąt";
                case AnnotationKind.Line: return "linia";
                case AnnotationKind.PlainArrow: return "strzałka bez numeru";
                case AnnotationKind.DoubleArrow: return "strzałka w obie strony";
                case AnnotationKind.Erase: return "wycięte miejsce";
                case AnnotationKind.Patch: return "fragment";
                case AnnotationKind.Polyline: return "polilinia";
                case AnnotationKind.Highlight: return "zakreślenie";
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
