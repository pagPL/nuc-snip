using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace NucSnip.Core
{
    public enum SnipKind { Fix, Bug, Question, Info }

    /// <summary>Jeden zrzut z adnotacjami i opisem – to, co trafia do notatnika i do Claude.</summary>
    [DataContract]
    public class Snip
    {
        /// <summary>Czas zrzutu. W JSON jako tekst ISO – wbudowany zapis DateTime wywraca się w strefie UTC+1
        /// przy wartości domyślnej (DateTime.MinValue).</summary>
        public DateTime Taken;
        [DataMember(Name = "Taken")]
        string TakenIso { get => Dates.Write(Taken); set => Taken = Dates.Read(value); }
        [DataMember] public string FileName = "";      // np. "Zrzut 2026-12-17 201530.png"
        [DataMember] public string Project = "";
        [DataMember] public string Context = "";       // kontekst projektu w jednej linijce
        [DataMember] public string WindowTitle = "";
        [DataMember] public string AppName = "";
        /// <summary>Plik otwarty w oknie (np. pełna ścieżka skoroszytu Excela), jeśli da się ustalić.</summary>
        [DataMember] public string Document = "";
        /// <summary>Miejsce w pliku: arkusz i zaznaczenie w Excelu, strona w Wordzie, slajd w PowerPoint.</summary>
        [DataMember] public string Location = "";
        [DataMember] public SnipKind Kind = SnipKind.Fix;
        [DataMember] public string Title = "";         // jedno zdanie: o co chodzi
        [DataMember] public int Width;                 // obraz zapisany (piksele)
        [DataMember] public int Height;
        [DataMember] public int AgentWidth;            // obraz w schowku dla Claude
        [DataMember] public int AgentHeight;
        /// <summary>Tryb porównania: opisy części obrazu po kolei (np. okna), pusta = jeden zrzut.</summary>
        [DataMember] public List<string> Parts = new List<string>();
        [DataMember] public bool PartsSideBySide = true;
        /// <summary>Kolor adnotacji = status zgłoszenia (czerwony do poprawy, pomarańczowy do sprawdzenia, zielony OK).</summary>
        [DataMember] public bool ColorStatus;
        /// <summary>Do modelu AI idzie też ten sam zrzut bez oznaczeń. Wybór dla jednego zrzutu, nie ustawienie.</summary>
        [DataMember(EmitDefaultValue = false)] public bool WithOriginal;
        /// <summary>Do modelu AI idzie sam tekst ze zrzutu (OcrText), bez obrazu. Wybór dla jednego zrzutu.</summary>
        [DataMember(EmitDefaultValue = false)] public bool TextOnly;
        [DataMember(EmitDefaultValue = false)] public string OcrText;
        [DataMember] public List<Annotation> Annotations = new List<Annotation>();

        public static string KindLabel(SnipKind k)
        {
            switch (k)
            {
                case SnipKind.Bug: return "błąd";
                case SnipKind.Question: return "pytanie";
                case SnipKind.Info: return "informacja";
                default: return "do poprawy";
            }
        }
    }
}
