# Zmiany

Format: [Keep a Changelog](https://keepachangelog.com/pl/1.1.0/), wersje: [SemVer](https://semver.org/lang/pl/)
(`MAJOR.MINOR.PATCH`: MINOR = nowe funkcje, PATCH = poprawki). Każde wydanie = tag `vX.Y.Z` + program w `.zip` w Releases.

## [Nieopublikowane]

## [0.4.0] – 2026-12-28

### Dodane
- Rozgałęzienia łączników: zacznij albo skończ linię na innym łączniku. Kropka = połączenie, mostek = linie tylko się mijają.
  Odgałęzienie idzie za łącznikiem, a kropkę można po nim przesuwać.
- Kopiowanie stylu (pędzel jak w Visio): kolor, grubość i wypełnienie. Dwuklik w pędzel – wiele obiektów; Ctrl+Shift+C / V.
- Linie pomocnicze przy przesuwaniu bloków: równe krawędzie, środki i odstępy (G wyłącza). Pasek układu nad kartką, gdy
  zaznaczono kilka rzeczy: 6 wyrównań i równe odstępy.
- Grupowanie: Ctrl+G, Ctrl+Shift+G rozgrupowuje. Klik zaznacza całą grupę, drugi klik jeden element.

### Zmienione
- Boczny pasek: pełnym kolorem świeci tylko aktywne narzędzie. Ustawienia (groty, magnes, mostki, grubość, wypełnienie) mają
  szare tło z kreską.
- Łącznik to osobne narzędzie: prosty, łamany albo łukowy, z grotem na końcu, na obu końcach albo bez. Groty i typ gotowego
  zmienisz po zaznaczeniu (V). Linia i strzałki z „Kształtów” są zawsze proste.
- Opis łącznika (dwuklik) omija kropki odgałęzień.

## [0.3.0] – 2026-12-27

### Dodane
- Jasny i ciemny motyw edytora: ikona słońca / księżyca w prawym górnym rogu, wybór zapamiętany. Na start ciemny.
  Nie zmienia zrzutu ani zapisanych obrazów.
- Czysta kartka: „Nowy” albo Ctrl+N w edytorze (też w menu ikony) otwiera białą stronę na schemat. To, co było na ekranie,
  zapisuje się samo. Gdy folder zrzutów jest pusty, Enter w nakładce też otwiera czystą kartkę.
- „Kasuj”: usuwa z folderu zrzutów pliki zapisane przez program, osobno obrazy i osobno pliki `.md`. Trafiają do Kosza;
  cudze pliki i foldery projektów zostają.
- „Tylko tekst, bez obrazu”: AI dostaje odczytany ze zrzutu tekst (rozpoznawanie wbudowane w Windows, bez internetu) zamiast
  obrazu. `[1]` pokazuje miejsce uwagi 1, `==…==` zakreślenie, a rozmyte słowa nie wychodzą. Wybór dla jednego zrzutu.
- Zamazywanie e-maili i telefonów jednym kliknięciem (boczny pasek albo Shift+M). Gdy na zrzucie coś zamazano, e-maile
  i telefony znikają też z tytułu okna w opisie.
- Próbnik koloru (K): lupa z kodem koloru, klik dodaje kod do uwag.
- Zakreślacz (H), półprzezroczysty, z własnym kolorem.
- Dowolny kształt zaznaczenia: w nakładce przeciągnij z Ctrl; poza kształtem jest biało.
- Boczny pasek rysowania (z lewej): prostokąt, zaokrąglony, elipsa, romb, trójkąt, linia, strzałka bez numeru i w obie
  strony (klawisze 1–8), 12 kolorów, grubości 1 / 2 / 3 / 5 / 8, wypełnienie (brak, jasne, pełne). Dwuklik albo F2 – napis
  na kształcie. Kształty nie mają numeru; do tekstu dla AI trafiają tylko te z napisem.
- Łączniki jak w Visio: proste, łamane i łukowe. Końce strzałek łapią się kształtów i idą za nimi przy przesuwaniu
  (włącznik z magnesem albo G, zapamiętany). Grot strzałki z numerem też się łapie.
- „Dołącz oryginał bez oznaczeń” (włącznik nad przyciskami, tylko dla bieżącego zrzutu, domyślnie wyłączony): AI dostaje
  też ten sam zrzut bez rysunków, więc widzi, co jest pod spodem. Rozmycia zostają. W schowku obie wersje są w jednym
  obrazie, dla agenta AI to druga ścieżka.
- Mostki: gdy łączniki się krzyżują, jeden omija drugi półokręgiem (włącznik na pasku, zapamiętany).
  Półokrąg jest zawsze na wierzchu.
- Odwracanie strzałki (O): początek zamienia się z grotem.
- Polilinia (9), np. do wygrodzeń: klik = punkt, dwuklik albo Enter kończy, klik w pierwszy punkt zamyka obszar.
- Większe tło: „+” na krawędzi obrazu (z Shift – zabierz) albo przycisk na pasku dodaje białe miejsce wokół zrzutu,
  bez skalowania.
- Zaznaczanie kilku elementów (V + przeciągnięcie, Shift+klik, Ctrl+A), Ctrl+C / X / V, Ctrl+D powiela, Ctrl + przeciągnięcie
  = kopia. Działa też na ramkach, strzałkach, numerach i dymkach.
- Wycinek zrzutu (W): zaznaczony kawałek obrazu można przenieść, skopiować albo usunąć – żeby pokazać, jak ma być.
  Tekst dla AI mówi, co skąd i dokąd przeniesiono.
- „Wróć do ostatniego opisu”: skrót zrzutu, potem **Ctrl+Z** (albo menu ikony) otwiera ostatni opis ze wszystkimi
  znacznikami i uwagami – także po wysłaniu (Enter za wcześnie, zły skrót). Menu „Ostatnie opisy” – 10 ostatnich.
- Szkic: zamknięcie bez zapisu (Esc, krzyżyk) zostawia znaczniki i uwagi do przywrócenia.
- Jeden numer – wiele wskazań: strzałka puszczona na numerze innej strzałki dostaje ten sam numer.

### Zmienione
- Wygląd Windows 11: belka okna w motywie z efektem Mica, przełączniki, rogi i cieńsze ikony jak w systemie, menu przy zegarze
  i małe okienka w tym samym motywie. W Windows 10 wszystko działa, tylko bez Mica i zaokrągleń.
- Nowa ikona i logo programu.
- Pasek edytora bez nazwy programu: logo i nazwa są na belce okna.
- „Przesuń” (V) jest teraz na bocznym pasku jako „Zaznacz”.
- Edytor: logo tylko na belce okna (ikona), pod belką już bez drugiego logo – sama nazwa wariantu.
- **Win+Shift+S** robi zrzut nuc-snip (przejęty od Wycinka Windows, bez zmian w systemie). Win+Shift+Q działa
  dalej obok – także zapasowo, gdy przejęcie się nie uda. Oddać Win+Shift+S Windows: `"KeepWinShiftS": true` w ustawieniach.
- Cichy start: bez dymka „działa” po uruchomieniu (komunikat tylko, gdy żaden skrót nie działa).
- Bezpieczny Enter: pisząc opis, Enter (także z Ctrl/Shift) tylko kończy pisanie; kopiuje dopiero drugi Enter.
- Lista uwag: formularz i uwagi przewijają się razem, nagłówek „Uwagi (n)” zostaje na górze, zaznaczona uwaga
  zawsze widoczna; w niskim oknie przyciski wysyłania w jednym rzędzie.

### Poprawione
- Wybór typu łącznika podczas rysowania dotyczy następnego i nie zmienia właśnie narysowanego; gotowy zmienia się po
  zaznaczeniu (V).
- Łącznik nie odpina się już przy przesuwaniu połączonych kształtów: klik przy grocie łapie kształt, a przeciągnięcie
  samej linii jej nie odczepia. Odpina się tylko przez przeciągnięcie końca.

## [0.2.0] – 2026-12-18

### Dodane
- Licencja GPL-3.0 (z zezwoleniem na biblioteki WebView2), strona projektu `docs/index.html`.
- Nowy edytor w WebView2 (silnik Edge wbudowany w Windows): nowoczesny, płynny wygląd w kolorach wariantu,
  okno przygotowane w tle (otwiera się od razu), zapamiętany pełny ekran albo okno na miarę zrzutu.
- Wybór „Obraz dla AI: Mniejszy / Pełny” z rozmiarem w px i tokenami – decyzja po zrzucie.
- Podpowiedzi na dolnym pasku, włącznik „Opisy” (F1), włącznik „Autostart”.
- Ctrl+Y – ponów; Ctrl+Z działa także podczas pisania uwagi.
- Tryb „Dla ludzi” (Teams, mail): obraz z legendą uwag.
- Warianty z jednego kodu (`-p:Brand=`): własna nazwa, logo, kolory i ustawienia.
- Menu ikony: „Prosty edytor (stary wygląd)” – zapasowy edytor, gdy WebView2 nie działa.

### Zmienione
- Strzałka i dymek: zaczynasz na wskazanym punkcie, puszczasz tam, gdzie ma stać numer lub dymek.
- Przesuwanie (V): zaznaczony znacznik ma pierwszeństwo, łapanie po rzeczywistym kształcie.
- Napisy „AI / model AI” zamiast nazwy jednego modelu.
- `zbuduj.bat` buduje program także wtedy, gdy test nie przejdzie (wyświetla ostrzeżenie).

### Poprawione
- Numer znacznika widoczny już w trakcie rysowania i nie zasłonięty przez uchwyt.
- Test notatnika zależny od strefy czasowej.

## [0.1.0] – 2026-12-17

### Dodane
- Pierwsza wersja: skrót Win+Shift+Q, zamrożony ekran, wybór okna/obszaru, ramka, strzałka, numer, dymek, tekst,
  rozmycie, uwagi 1..n, zapis PNG + `.md`, schowek obraz + tekst, `@ścieżka` dla agenta w terminalu,
  projekty i rundy testów, przeglądarka zrzutów (← →), porównanie dwóch zrzutów, poprawianie zapisanych zrzutów,
  kolor = status, plik i miejsce w Office.
