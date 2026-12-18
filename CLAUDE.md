# nuc-snip – kontekst dla Claude Code

Komunikacja po polsku, krok po kroku. Plan i backlog są w repo `pagPL/nuc`
(`NUC project/pakiet-podsumowanie/04-Plany/PLAN-zrzuty.md`, `BACKLOG-zrzuty.md`) – aktualizuj statusy w backlogu.

- Windows: C# **.NET Framework 4.8** (wbudowany w Windows), WinForms (zasobnik, zaznaczanie). **Edytor = strona
  `src/NucSnip/web/editor.html` w WebView2** (Edge z Windows); biblioteki WebView2 są zasobami exe – dist\ ma jeden plik.
  Stary edytor WinForms (`EditorForm`) zostaje jako zapas (menu „Prosty edytor”, brak WebView2).
  Test edytora: `node tests/web/e2e.js` (Playwright, bez Windows). Logika bez GUI idzie do `src/NucSnip.Core` (z testami), GUI w `src/NucSnip`.
- Repo **publiczne** (GPL-3.0 + zezwolenie na WebView2, `LICENSE-EXCEPTION.md`): tylko wariant nuc. Prywatne warianty (nazwy, logo, kolory) są w prywatnym `pagPL/nuc-snip-private`
  (`brands/<nazwa>/`), klonowanym obok jako `..\nuc-snip-private` – `zbuduj.bat` buduje je sam. Ich nazw nie wpisuj tutaj.
- Autor commitów: `pagPL <43313449+pagPL@users.noreply.github.com>` (+ Co-Authored-By Claude).
- Testy **tylko lokalnie** (`dotnet test`), GitHub Actions nie używamy (brak limitu).
- Tekst dla Claude ma być krótki: numery na obrazku, pełne zdania w tekście (`Prompt.cs`). Każda zmiana formatu = test.
- Sekretów nie zapisujemy w repo. GitHub: tylko konto pagPL.
