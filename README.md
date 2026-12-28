# nuc-snip

**Zrzuty ekranu z uwagami dla modeli AI** (Claude, ChatGPT, Copilot…) – szybko, mało klikania, mało tokenów.
Windows 10/11, jeden plik `.exe`, bez instalacji. Licencja GPL-3.0.

![Instruktaż: zrzut, uwagi, zamazywanie danych, tylko tekst, czysta kartka, motyw](docs/demo.gif)

## Po co

Kiedy pokazujesz modelowi AI, co poprawić w aplikacji, zwykły zrzut ekranu to za mało: model zgaduje, o który
przycisk chodzi, a duży obraz zjada tokeny. nuc-snip robi z tego jeden ruch:

1. **Win+Shift+S** (albo Win+Shift+Q) – ekran zamarza, klikasz okno albo przeciągasz obszar.
2. Zaznaczasz miejsca: **ramka, strzałka, numer, dymek, tekst, rozmycie** (hasła, dane osobowe).
   Każdy znacznik dostaje numer i pole na uwagę.
3. **Enter** – do schowka trafia **obraz + krótki tekst uwag**. Wklejasz Ctrl+V w czacie AI.

Na obrazku są tylko numery (nic nie zasłania treści), a pełne zdania są w tekście, np.:

```
[zrzut] · projekt: moja-aplikacja · okno: „Nowa faktura” · do poprawy
1. (ramka, lewa strona, środek) [do poprawy] Kwota z groszami przez przecinek jest odrzucana
2. (strzałka, lewy dół) [do poprawy] Zapisz jest szary mimo poprawnych danych
3. (dymek, środek) [OK] Termin OK
```

## Mniej tokenów („dbamy o środowisko”)

- Obraz jest zmniejszany „dla agenta”: 1 piksel na punkt ekranu i najwyżej ok. 1568 px – przy skalowaniu 150%
  to ok. 2,25× mniej tokenów przy tej samej czytelności. Wybór **Mniejszy / Pełny** widać w edytorze z liczbą tokenów.
- **P – przytnij do uwag**: zostaje tylko obszar wokół znaczników.
- Opis położenia słowami („lewy dół”) i nazwa okna / pliku (Excel: ścieżka, arkusz, zaznaczenie) to kilkanaście tokenów,
  a model od razu wie, czego dotyczy zrzut.
- Zapisany zrzut zawsze ma pełną rozdzielczość – zmniejszona jest tylko kopia w schowku.

## Pobierz i uruchom

1. Pobierz `nuc-snip.zip` z [Releases](../../releases/latest) i rozpakuj `nuc-snip.exe` do dowolnego folderu (np. `Dokumenty\nuc-snip`).
2. Uruchom. Przy pierwszym uruchomieniu Windows może pokazać **„System Windows ochronił ten komputer”** (SmartScreen),
   bo plik nie ma płatnego podpisu – kliknij **Więcej informacji ➜ Uruchom mimo to**.
3. Ikona pojawi się przy zegarze. Zrzut: **Win+Shift+S** (albo Win+Shift+Q) lub klik w ikonę. Autostart: włącznik w edytorze
   albo menu ikony ➜ „Uruchamiaj razem z Windows”.

Wymagania: Windows 10/11 (.NET Framework 4.8 i WebView2 są już w systemie). Na innym komputerze wystarczy skopiować
ten jeden plik; ustawienia (`nuc-snip-ustawienia.json`) leżą obok niego.

## Co jeszcze potrafi

- **Rysowanie jak w Visio** (boczny pasek): kształty z napisem, łączniki, które trzymają się bloków i rozgałęziają (kropka = połączenie),
  wyrównywanie, grupy, kopiowanie stylu, kolory, grubości, a także przenoszenie, kopiowanie i usuwanie
  kawałków samego zrzutu – pokazujesz, jak ma wyglądać po zmianie.
- **Tylko tekst, bez obrazu**: AI dostaje tekst odczytany ze zrzutu (rozpoznawanie wbudowane w Windows, bez internetu),
  z zaznaczonymi miejscami uwag. Zwykle to ułamek tokenów obrazu.
- **Zamazywanie danych**: jedno kliknięcie (Shift+M) znajduje i zamazuje e-maile i telefony. Sprawdź wynik – program może coś pominąć.
- **Próbnik koloru** (K) i **zakreślacz** (H).
- **Enter** – obraz + uwagi (czat AI w przeglądarce, aplikacja desktop). **Shift+Enter** – sam obraz.
  **Ctrl+Enter** – `@ścieżka` do pliku + uwagi dla agenta AI w terminalu (np. Claude Code). **Ctrl+Shift+Enter** – dla ludzi
  (Teams, mail): obraz z legendą uwag pod spodem.
- **Kolor = status**: czerwony do poprawy, pomarańczowy do sprawdzenia, zielony OK (Alt+R / O / G).
- **Porównanie**: przy otwartym edytorze skrót dokłada drugi zrzut obok albo pod spodem (przed / po).
- **Projekty i rundy testów**: zrzuty z jednej rundy w jednym folderze, „Przekaż rundę” składa wszystkie uwagi w `RUNDA.md`.
- **Przeglądarka zrzutów** (← →) – np. zrzuty z telefonu w folderze OneDrive; opisujesz po kolei.
- **Poprawianie** zapisanego zrzutu: znaczniki wracają, można zmienić kolor/status i uwagi.

## Klawisze

| Gdzie | Klawisz | Co |
|---|---|---|
| wszędzie | Win+Shift+S, Win+Shift+Q | zrzut. Win+Shift+S jest przejęty od Wycinka Windows (oddać: `"KeepWinShiftS": true` w ustawieniach); Win+Shift+Q działa zawsze obok, gdy zajęty przez inny program: Win+Alt+S, potem Ctrl+Alt+S (aktywny skrót widać w menu ikony); własny: `Hotkey` w pliku ustawień |
| nakładka | klik / przeciągnij / Enter / Esc | okno / obszar / **przeglądarka zrzutów** (ostatnie zdjęcie) / anuluj |
| nakładka | Ctrl + przeciągnij | dowolny kształt zaznaczenia (poza nim biało) |
| nakładka | **Ctrl+Z** | wróć do ostatniego opisu (po wysłaniu albo zamknięciu bez zapisu) |
| przeglądarka | ← → | poprzednie / następne zdjęcie w folderze; Enter zapisuje `<nazwa> opis.png` + `.md` obok oryginału |
| edytor (obraz aktywny) | V R A N B T M | zaznacz i przesuń, ramka, strzałka, numer, dymek, tekst, rozmycie |
| edytor | V albo prawy przycisk + przeciągnij | przesuń znacznik albo zmień kształt: ramka i rozmycie za rogi i krawędzie, strzałka za końce (długość i kąt), strzałka i dymek: zaczynasz na wskazanym punkcie, puszczasz tam, gdzie ma stać numer lub dymek |
| edytor, boczny pasek | 1–8 | kształty bez numeru: prostokąt, zaokrąglony, elipsa, romb, trójkąt, linia, strzałka, strzałka w obie strony; obok kolory, grubości i wypełnienie. Dwuklik albo F2 – napis na kształcie |
| edytor, boczny pasek | H | zakreślacz (Shift – prosta linia); ma własny kolor, dwuklik – uwaga dla AI |
| edytor, boczny pasek | K | próbnik koloru: klik = kolejny numer z kodem koloru, a gdy coś jest zaznaczone – kod w jego opisie (Shift – zawsze osobny numer) |
| edytor, boczny pasek | Shift+M | zamaż e-maile i telefony |
| edytor, boczny pasek | 9 | polilinia (np. wygrodzenie): klik = punkt, dwuklik albo Enter kończy, klik w pierwszy punkt zamyka obszar, Backspace cofa punkt, Esc rezygnuje |
| edytor, boczny pasek | G, O | przyciąganie strzałek do kształtów (włącznik), odwrócenie zaznaczonej strzałki. Obok: łącznik prosty, łamany, łukowy i jego groty: jeden, dwa, bez (dla następnego; gotowy po zaznaczeniu V) i mostki na skrzyżowaniach |
| edytor, boczny pasek | linia od innej linii | rozgałęzienie: kropka = połączenie (mostek = linie się mijają). Dwuklik na łączniku – opis, np. nazwa sygnału |
| edytor, boczny pasek | Ctrl+Shift+C / V, pędzel | kopiuj styl: kolor, grubość, wypełnienie. Pędzel: zaznacz wzór, kliknij pędzel, kliknij obiekt (dwuklik w pędzel – wiele) |
| edytor | Ctrl+G, Ctrl+Shift+G | grupuj / rozgrupuj; klik zaznacza grupę, drugi klik jeden element. Przy kilku zaznaczonych nad kartką jest pasek: wyrównanie i równe odstępy |
| edytor | „+” na krawędzi obrazu | białe miejsce do rysowania z tej strony, bez skalowania (Shift – zabierz; przycisk na pasku – dookoła) |
| edytor, boczny pasek | W | wycinek zrzutu: zaznacz kawałek obrazu i przeciągnij w nowe miejsce (z Ctrl – kopia), Delete usuwa |
| edytor | ikona słońca / księżyca (prawy górny róg) | jasny albo ciemny motyw okna, zapamiętany; zrzutu nie zmienia |
| edytor | **Ctrl+N** albo „Nowy” | czysta kartka na schemat (też w menu ikony). To, co było na ekranie, zapisuje się samo |
| edytor | przycisk „Kasuj” | skasuj zapisane zrzuty z folderu zrzutów: osobno obrazy, osobno pliki `.md`. Tylko pliki tego programu, do Kosza; foldery projektów zostają |
| edytor | Ctrl+C / X / V, Ctrl+D, Ctrl+A | kopiuj, wytnij, wklej, powiel, zaznacz wszystko; V + przeciągnięcie po pustym albo Shift+klik zaznacza kilka |
| edytor (obraz aktywny) | P | przytnij do uwag – zostaje tylko obszar wokół znaczników (mniej tokenów) |
| edytor | Alt+R / O / G / B / K | kolor: czerwony = do poprawy, pomarańczowy = do sprawdzenia, zielony = OK, niebieski, czarny (zmienia też zaznaczony znacznik) |
| edytor | ● Kolor = status (włącznik) | status z koloru trafia do opisu dla AI, np. „1. (ramka, lewa góra) [do poprawy] …” |
| edytor otwarty | skrót zrzutu ponownie | ⧉ Porównanie (włącznik, pamiętany): drugi zrzut obok albo pod spodem, zależnie od kształtu |
| edytor | Shift podczas rysowania | kwadrat, strzałka co 45° |
| edytor | Ctrl+Z, Ctrl+Y, Delete | cofnij (także w polu uwagi), ponów, usuń zaznaczoną |
| edytor | **Enter** | zapisz + obraz i uwagi do schowka (czat AI: aplikacja albo przeglądarka); w polu opisu Enter tylko kończy pisanie |
| edytor | Shift+Enter | zapisz + sam obraz |
| edytor | Ctrl+Enter | zapisz + `@ścieżka` i uwagi (agent AI w terminalu, np. Claude Code; ścieżka do zmniejszonej kopii `.snip\*.claude.png`) |
| edytor | Ctrl+Shift+Enter | zapisz + **dla ludzi** (Teams, Outlook, mail): obraz z listą uwag pod spodem, pełna rozdzielczość |
| edytor | Obraz dla AI: Mniejszy / Pełny (nad przyciskami, zapamiętany) | wybierasz po zrzucie; przy każdej opcji rozmiar w px i tokeny. Zrzut zawsze zapisany w pełnej rozdzielczości |
| edytor | 💡 Opisy (włącznik, F1) | napisy na przyciskach i podpowiedzi na dolnym pasku; wyłączone = same ikony. Włączniki są na dolnym pasku po prawej |
| edytor | Ctrl+S, Esc | tylko zapisz, zamknij bez zapisu (Esc w polu uwagi = wróć do rysowania) |

Menu ikony: „Zrzut za 3 s” (żeby złapać otwarte menu), „Kopiuj ostatni zrzut ponownie”, Projekt ➜ „Kontekst dla AI…”
(jedna linijka, np. „repo nuc-portal, strona logowania”, dopisywana do każdego zrzutu projektu), „Uruchamiaj razem z Windows”.

## Poprawianie zapisanego zrzutu

Każdy zapis zostawia w ukrytym podfolderze `.snip` czysty obraz i znaczniki (JSON). Otwórz zapisany PNG w programie
(skrót zrzutu ➜ Ctrl+Z, menu ikony ➜ „Wróć do ostatniego opisu” / „Ostatnie opisy”, przeglądarka ← →, albo prawy klik ➜ „Opisz w …”) – znaczniki wracają:
zaznacz znacznik (klik w pole uwagi albo V + klik) i Alt+G / Alt+R … zmienia kolor i status; Enter nadpisuje PNG i `.md`.

## Czego dotyczy zrzut

Do opisu (`.md` i tekst dla AI) trafia aplikacja i tytuł okna, a gdy się da także **plik i miejsce**:
Excel – pełna ścieżka skoroszytu, arkusz i zaznaczenie; Word – plik i strona; PowerPoint – plik i slajd;
Eksplorator – folder. Np. `plik: C:\Dane\Budżet.xlsx · arkusz: Dane · zaznaczenie: B2:D10` (ok. 15 tokenów).

## Zrzuty z telefonu

1. Telefon wysyła zrzuty do wspólnego folderu na PC (np. OneDrive w telefonie ➜ kopia zapasowa folderu Zrzuty ekranu).
2. Menu ikony ➜ „Folder przeglądania…” ➜ wskaż ten folder (raz).
3. Win+Shift+S ➜ Enter (albo menu ➜ „Przeglądaj zrzuty”) ➜ ostatni zrzut; ← → przewija, opisujesz, Enter.
4. Menu ➜ „Zdjęcia: Opisz w nuc-snip w Eksploratorze” dodaje pozycję do menu prawego przycisku. Żeby Enter/dwuklik na zdjęciu
   otwierał nuc-snip: prawy klik ➜ Otwórz za pomocą ➜ Wybierz inną aplikację ➜ nuc-snip ➜ Zawsze.

Zrzuty z telefonu są zmniejszane do ~1 piksela na punkt ekranu telefonu (np. 1080×2400 ➜ 411×914, ok. 500 tok.).

## Gdzie zapisuje

- Bez projektu: folder zrzutów Windows (ten sam co Win+PrtScn / Wycinanie, także w OneDrive), np.
  `Obrazy\Zrzuty ekranu\Zrzut 2026-12-17 201530.png` + `.md` o tej samej nazwie.
- Z aktywnym projektem: `<folder projektu>\runda-NN\` + `runda.json` (indeks rundy). Folder projektu domyślnie
  `Obrazy\Zrzuty ekranu\<projekt>`, zmiana w menu ➜ Projekt ➜ Folder projektu (albo przy „Nowa runda testów”).
- Ustawienia: `nuc-snip-ustawienia.json` obok exe (przenośne, bez rejestru).

## Budowa ze źródeł

Jednorazowo: `winget install Microsoft.DotNet.SDK.8`. Potem `zbuduj.bat` ➜ testy rdzenia + `dist\nuc-snip.exe`.
Z linii poleceń: `dotnet test tests/NucSnip.Core.Tests` (działa też na Linuksie), `dotnet build src/NucSnip -c Release`.
Test edytora w przeglądarce (bez Windows): `node tests/web/e2e.js`, `e2e-narzedzia.js`, `e2e-kartka.js`, `e2e-motyw.js` i `e2e-schemat.js` (Playwright). Nowy gif do instruktażu: `node tools/gif.js`. Ręczne sprawdzenie GUI: [TESTY-RECZNE.md](TESTY-RECZNE.md).

```
src/NucSnip.Core/   rdzeń bez GUI (netstandard2.0): adnotacje, rozmiar dla AI, opis położenia, tekst uwag, notatnik, ustawienia
src/NucSnip/        aplikacja Windows (.NET Framework 4.8): zasobnik, skrót, nakładka, schowek, zapis
src/NucSnip/web/    edytor (HTML/CSS/JS w WebView2)
tests/              testy rdzenia (xUnit) i edytora (Playwright)
tools/gif.js        nagrywa docs/demo.gif z prawdziwego edytora
```

Biblioteki WebView2 i pliki rdzenia są wkompilowane w exe, więc wynik to jeden plik (ok. 1,5 MB).
Gdy WebView2 nie działa, otwiera się prosty edytor (WinForms); można go też wybrać w menu ikony.

### Własny wariant (nazwa, logo, kolory)

`dotnet build src/NucSnip -c Release -p:Brand=<nazwa>` – ikona i logo z `assets/<nazwa>/`, kolory w `src/NucSnip/Brand.cs`.
Każdy wariant ma osobny plik ustawień, więc może działać obok innych.

## Wersje

[CHANGELOG.md](CHANGELOG.md) – SemVer, każde wydanie to tag `vX.Y.Z` z programem w `.zip` w Releases.

## Licencja i podziękowania

[GPL-3.0](LICENSE) z [zezwoleniem na biblioteki WebView2](LICENSE-EXCEPTION.md) – możesz używać, zmieniać i rozdawać,
ale zmienione wersje też muszą być otwarte (GPL). Pomysł zmniejszania obrazów „dla agenta” zainspirowany projektem
[anup-a/screenshot-for-agents](https://github.com/anup-a/screenshot-for-agents) (macOS, MIT) – kod jest własny.
