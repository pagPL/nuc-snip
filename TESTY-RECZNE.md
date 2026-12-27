# Testy ręczne na PC (po każdej większej zmianie GUI)

Zaznaczaj [x]. Najpierw `zbuduj.bat` (testy automatyczne rdzenia muszą przejść).

## Start
- [ ] Dwuklik `dist\nuc-snip.exe` ➜ ikona w zasobniku i dymek „nuc-snip działa”.
- [ ] Drugi dwuklik ➜ nie ma drugiej ikony, za to startuje zrzut.
- [ ] Obok exe powstał `nuc-snip-ustawienia.json`.

## Zrzut
- [ ] Win+Shift+S ➜ nuc-snip (nie Wycinek Windows): ekran przyciemniony, okno pod kursorem podświetlone, lupa przy kursorze.
- [ ] Po Win+Shift+S nie otwiera się menu Start; Win+S (wyszukiwanie) i duże S w tekście działają normalnie.
- [ ] Win+Shift+Q robi to samo (zapas). `"KeepWinShiftS": true` + restart ➜ Win+Shift+S znów otwiera Wycinek.
- [ ] Start programu bez dymka „działa”.
- [ ] Klik w okno ➜ edytor z dokładnie tym oknem (bez cienia/pustych pasów).
- [ ] Przeciągnięcie ➜ edytor z zaznaczonym obszarem. Esc w nakładce anuluje.
- [ ] Ctrl + przeciągnięcie ➜ dowolny kształt, poza nim biało. Prostokąt i klik w okno działają jak dotąd.
- [ ] Ekran 100% i (jeśli jest) monitor 125/150% – obraz ostry, kadr się zgadza na obu.

## Edytor
- [ ] R/A/N/B/T/M zmieniają narzędzie; ramka, strzałka, numer, dymek, tekst, rozmycie rysują się.
- [ ] Słońce / księżyc w prawym górnym rogu: całe okno razem z belką zmienia motyw; po ponownym uruchomieniu zostaje wybrany.
- [ ] Windows 11: belka okna z efektem Mica (lekko w kolorze tapety), zaokrąglone rogi; menu przy zegarze i „Nowy projekt…” w tym samym motywie.
- [ ] Po narysowaniu kursor skacze do pola uwagi; numer na obrazku = numer na liście.
- [ ] Dymek: tekst z pola pojawia się na obrazku na bieżąco.
- [ ] Strzałka i dymek: start = wskazany punkt, puszczenie = miejsce numeru/dymku.
- [ ] Rozmycie zakrywa tekst nieczytelnie. Ctrl+Z cofa, × usuwa uwagę.
- [ ] Boczny pasek: kształty, kolory, grubości i wypełnienie rysują się; dwuklik na kształcie ➜ napis.
- [ ] Strzałka od kształtu do kształtu przyczepia się i idzie za nim; łamana i łukowa w zapisanym PNG wyglądają jak w edytorze. O odwraca.
- [ ] Krzyżujące się łączniki: półokrągły mostek w edytorze i w zapisanym PNG; wybór typu podczas rysowania nie zmienia poprzedniego.
- [ ] Linia zaczęta na innym łączniku: kropka w edytorze i w zapisanym PNG; po przesunięciu bloku kropka zostaje na łączniku.
- [ ] Pędzel i Ctrl+Shift+C / V przenoszą kolor, grubość i wypełnienie.
- [ ] Przesuwany blok łapie równe krawędzie i odstępy (różowe linie); pasek układu wyrównuje kilka bloków; Ctrl+G grupuje.
- [ ] Polilinia 9: Enter kończy (nie wysyła), klik w pierwszy punkt zamyka.
- [ ] „+” na krawędzi dodaje białe miejsce; po Enter jest ono też w schowku i w zapisanym PNG; Ctrl+Z cofa.
- [ ] V: przeciągnięcie po pustym zaznacza kilka, Ctrl+C / X / V / D działają, Ctrl + przeciągnięcie robi kopię.
- [ ] W: zaznaczony kawałek zrzutu da się przenieść; w zapisanym PNG wygląda tak samo jak w edytorze.
- [ ] Zapisany zrzut z przeniesionym fragmentem otwarty ponownie (Ctrl+Z przy zrzucie) ma ten fragment na miejscu.
- [ ] Na dole liczba tokenów (obraz + tekst).
- [ ] „Tylko tekst, bez obrazu”: po chwili widać odczytany tekst (polskie znaki!), Enter ➜ Ctrl+V wkleja sam tekst z `[1]` przy uwagach.
- [ ] Shift+M na zrzucie z e-mailem i telefonem: oba zamazane, kwoty i daty nie; Ctrl+Z zdejmuje.
- [ ] Rozmyte słowo w „tylko tekst” to `[ukryte]`.
- [ ] K: lupa z kodem koloru, klik dodaje uwagę z kodem. H: zakreślenie w zapisanym PNG wygląda jak w edytorze.

- [ ] Win+Shift+S ➜ Enter ➜ Ctrl+N: biała kartka, od razu rysuje się prostokąt; Enter kopiuje i zapisuje jak zrzut.
- [ ] Ctrl+N przy opisanym zrzucie: zrzut z uwagami jest w folderze, na ekranie czysta kartka.
- [ ] „Kasuj” ➜ „Skasuj obrazy”: obrazy programu są w Koszu, `.md` i zrzuty Windows zostały. Potem „Skasuj pliki MD”.
- [ ] Przywrócenie z Kosza (razem z plikami z `.snip`) ➜ zrzut otwiera się ze znacznikami.

## Zapis i schowek
- [ ] Enter ➜ w folderze zrzutów Windows są PNG z adnotacjami i `.md` o tej samej nazwie.
- [ ] **claude.ai (Chrome/Edge)**: Ctrl+V wkleja obraz. Czy wkleił się też tekst uwag? ……… Jeśli nie: Win+V ➜ wpis z tekstem.
- [ ] **Claude Desktop**: Ctrl+V – co się wkleiło (obraz / tekst / oba)? ………
- [ ] Shift+Enter ➜ sam obraz. Ctrl+Enter ➜ tekst z `@C:\...png`.
- [ ] „Dołącz oryginał bez oznaczeń” ➜ Enter ➜ Ctrl+V w claude.ai: jeden obraz z dwiema wersjami; rozmyte miejsce rozmyte w obu.
      Ctrl+Enter ➜ dwie ścieżki `@C:\...png`. Następny zrzut: włącznik znowu wyłączony.
- [ ] Pisząc opis: Enter tylko kończy pisanie (dymek „Opis gotowy”), drugi Enter kopiuje.
- [ ] Po wysłaniu: skrót zrzutu ➜ Ctrl+Z ➜ ten sam zrzut ze znacznikami i uwagami; Enter nadpisuje.
- [ ] Esc ➜ Zamknij ➜ skrót zrzutu ➜ Ctrl+Z ➜ szkic wraca (menu ➜ „Ostatnie opisy” ➜ „Niezapisany szkic”).
- [ ] 12+ uwag w małym oknie: lista się przewija, nagłówek „Uwagi (n)” zostaje u góry.
- [ ] Pictures w OneDrive (jeśli dotyczy) – zapis trafia do właściwego folderu.

## Notatnik (projekty i rundy)
- [ ] Menu ➜ Projekt ➜ Nowy projekt ➜ zrzut trafia do `Zrzuty ekranu\<projekt>\runda-01\`.
- [ ] Menu ➜ Nowa runda testów (z innym folderem) ➜ następny zrzut w `runda-02` we wskazanym folderze.
- [ ] Menu ➜ Przekaż rundę agentowi ➜ w schowku treść RUNDA.md, otwiera się folder rundy.
- [ ] Wklejenie RUNDA.md w Claude: agent rozumie, co poprawić? Uwagi: ………
