using System.Collections.Generic;
using System.Linq;
using NucSnip.Core;
using Xunit;

public class OcrTests
{
    /// <summary>Linia tekstu: każdy znak ma 10 px szerokości i 20 px wysokości, „|” robi szeroką przerwę (nową kolumnę).</summary>
    static void Line(OcrPage page, int x, int y, string text)
    {
        var line = new List<OcrWord>();
        foreach (var w in text.Split(' '))
        {
            if (w == "|") { x += 60; continue; }
            line.Add(new OcrWord(w, x, y, w.Length * 10, 20));
            x += w.Length * 10 + 8;
        }
        page.Lines.Add(line);
    }

    static OcrPage Page(params string[] lines)
    {
        var p = new OcrPage();
        for (int i = 0; i < lines.Length; i++) Line(p, 10, 10 + i * 40, lines[i]);
        return p;
    }

    static Annotation Area(AnnotationKind k, int l, int t, int r, int b) => new Annotation { Kind = k, A = new Pt(l, t), B = new Pt(r, b) };
    static Annotation Stroke(int x1, int y1, int x2, int y2) => new Annotation { Kind = AnnotationKind.Highlight, A = new Pt(x1, y1), B = new Pt(x2, y2), Points = new List<Pt> { new Pt(x1, y1), new Pt(x2, y2) } };
    static string Text(OcrPage p, params Annotation[] items) => OcrText.Compose(p, items, 1);

    [Fact]
    public void Text_RowsTopDown_ColumnsSeparated()
    {
        var p = new OcrPage();
        Line(p, 400, 52, "12,50 zł");            // osobna linia rozpoznawania, ale ta sama wysokość
        Line(p, 10, 10, "Nazwa | Kwota");
        Line(p, 10, 50, "Kawa mielona");
        Assert.Equal("Nazwa | Kwota\nKawa mielona | 12,50 zł", Text(p));
        Assert.Equal("", OcrText.Compose(null, new Annotation[0], 1));
        Assert.Equal("", Text(new OcrPage()));
    }

    [Fact]
    public void Text_BlurredWords_NeverComeOut()
    {
        var p = Page("Login: jan.kowalski haslo123 | OK");
        string t = Text(p, Area(AnnotationKind.Blur, 80, 5, 320, 35));
        Assert.Equal("Login: [ukryte] | OK", t);
        // rozmycie zahaczające tylko o brzeg słowa też je ukrywa (narysowane w dowolną stronę)
        Assert.DoesNotContain("haslo123", Text(p, Area(AnnotationKind.Blur, 300, 28, 280, 40)));
    }

    [Fact]
    public void Text_NumbersAndHighlights_ShowPlaces()
    {
        var p = Page("Zapisz zmiany teraz", "Anuluj");
        var box = Area(AnnotationKind.Box, 0, 0, 200, 35);
        var arrow = new Annotation { Kind = AnnotationKind.Arrow, A = new Pt(300, 200), B = new Pt(80, 60) };
        var far = new Annotation { Kind = AnnotationKind.Step, A = new Pt(900, 900), B = new Pt(900, 900) };
        Assert.Equal("[1] Zapisz zmiany teraz\n[2] Anuluj", Text(p, box, arrow, far));
        Assert.Equal("Zapisz ==zmiany teraz==\nAnuluj", Text(p, Stroke(80, 22, 190, 18)));
        Assert.Equal("Zapisz zmiany teraz\nAnuluj", Text(p, Stroke(80, 200, 190, 200)));
    }

    [Fact]
    public void Prompt_TextOnly_HasTextInsteadOfImage()
    {
        var s = new Snip { TextOnly = true, OcrText = "[1] Zapisz ==teraz==", Width = 100, Height = 100, AgentWidth = 100, AgentHeight = 100, FileName = "z.png" };
        s.Annotations.Add(new Annotation { Kind = AnnotationKind.Box, Note = "za mały", B = new Pt(20, 20) });
        s.Annotations.Add(Stroke(30, 10, 60, 10));
        string chat = Prompt.ForChat(s);
        Assert.StartsWith("[tekst ze zrzutu, bez obrazu]", chat);
        Assert.EndsWith("tekst ([1] = miejsce uwagi 1, ==zakreślone==):\n[1] Zapisz ==teraz==", chat.Replace("\r", ""));
        Assert.Contains("1. (ramka, lewa góra) za mały", chat);
        string cc = Prompt.ForClaudeCode(s, @"C:\z.png");
        Assert.DoesNotContain("@", cc);          // „@” wczytałoby obraz od razu
        Assert.Contains(@"C:\z.png", cc);
        Assert.Contains("## Tekst ze zrzutu", Prompt.Sidecar(s));
        Assert.Contains("Zapisz ==teraz==", Notebook.Handover(new Round { Snips = { s } }));
        s.TextOnly = false;
        Assert.DoesNotContain("teraz", Prompt.ForChat(s) + Prompt.Sidecar(s) + Prompt.ForClaudeCode(s, "z"));
        var back = Json.Read<Snip>(Json.Write(new Snip { TextOnly = true, OcrText = "a" }));
        Assert.True(back.TextOnly && back.OcrText == "a");
        Assert.DoesNotContain("OcrText", Json.Write(new Snip()));
    }

    [Fact]
    public void Prompt_BlurAlsoCleansWindowTitle()
    {
        var s = new Snip { WindowTitle = "Skrzynka – jan@firma.pl – Outlook", Width = 10, Height = 10, Parts = { "Poczta jan@firma.pl", "B" } };
        Assert.Contains("jan@firma.pl", Prompt.ForChat(s));
        s.Annotations.Add(Area(AnnotationKind.Blur, 0, 0, 5, 5));
        Assert.DoesNotContain("jan@firma.pl", Prompt.ForChat(s) + Prompt.Sidecar(s) + Notebook.Handover(new Round { Snips = { s } }));
        Assert.Contains("Skrzynka – [ukryte] – Outlook", Prompt.ForChat(s));
    }

    [Theory]
    [InlineData("jan.kowalski@firma.pl", "jan.kowalski@firma.pl")]
    [InlineData("Od: Jan <jan+faktury@dom-1.com.pl>, dziś", "jan+faktury@dom-1.com.pl")]
    [InlineData("jan @ firma . pl", "jan @ firma . pl")]
    [InlineData("jan@firma. pl", "jan@firma. pl")]
    [InlineData("jan©firma.pl", "jan©firma.pl")]
    [InlineData("jan@firma.pl. Proszę o kontakt", "jan@firma.pl")]
    [InlineData("jan.kowalski@fir…", "jan.kowalski@fir…")]
    [InlineData("x@uni.edu.ua", "x@uni.edu.ua")]
    public void Mail_Found(string text, string expected) => Assert.Equal(expected, One(text, Pii.Kind.Mail));

    [Theory]
    [InlineData("+48 600 700 800", "+48 600 700 800")]
    [InlineData("+48600700800", "+48600700800")]
    [InlineData("0048 600-700-800", "0048 600-700-800")]
    [InlineData("(+48) 600 700 800", "+48) 600 700 800")]
    [InlineData("+49 30 901820 55", "+49 30 901820 55")]
    [InlineData("Jan 600 700 800 dom", "600 700 800")]
    [InlineData("600-700-800", "600-700-800")]
    [InlineData("600700800,", "600700800")]
    [InlineData("biuro 22 123 45 67", "22 123 45 67")]
    [InlineData("(22) 123-45-67", "(22) 123-45-67")]
    [InlineData("tel. 221234567", "221234567")]
    [InlineData("Telefon: 123 45 67", "123 45 67")]
    [InlineData("(555) 123-4567", "(555) 123-4567")]
    public void Phone_Found(string text, string expected) => Assert.Equal(expected, One(text, Pii.Kind.Phone));

    static string One(string text, Pii.Kind kind)
    {
        var s = Assert.Single(Pii.Find(text));
        Assert.Equal(kind, s.Kind);
        return text.Substring(s.Start, s.Length);
    }

    [Theory]
    [InlineData("2026-12-26 08:27")]
    [InlineData("26.12.2026")]
    [InlineData("192.168.0.11")]
    [InlineData("root@192.168.0.11")]
    [InlineData("react@18.2.0")]
    [InlineData("500 000 000")]
    [InlineData("600 700 800 zł")]
    [InlineData("1 600 700 800")]
    [InlineData("+12 345,00 zł")]
    [InlineData("NIP 525-000-12-34")]
    [InlineData("PL61 1090 1014 0000 0712 1981 2874")]
    [InlineData("komputer 1234567")]
    [InlineData("REGON 221234567")]
    [InlineData("faktura FV/2026/600700800")]
    [InlineData("© 2026 firma.pl")]
    [InlineData("wersja 10.0.19041.2")]
    public void OrdinaryNumbers_Stay(string text) => Assert.Empty(Pii.Find(text));

    [Fact]
    public void Hits_CoverWholeWords_OnlyInTheirColumn()
    {
        var p = Page("Mail: jan@firma.pl | 600 700 800", "Kwota | 123 | 456 | 789");
        var hits = Pii.Find(p, 1);
        Assert.Equal(2, hits.Count);
        var mail = hits.Single(h => h.Kind == Pii.Kind.Mail); var w = p.Lines[0][1];
        Assert.True(mail.X < w.X && mail.X > p.Lines[0][0].Right - 5 && mail.X + mail.W > w.Right && mail.Y < w.Y && mail.Y + mail.H > w.Bottom);
        Assert.Equal("Mail: [ukryte] | [ukryte]\nKwota | 123 | 456 | 789",
            Text(p, hits.Select(h => Area(AnnotationKind.Blur, h.X, h.Y, h.X + h.W, h.Y + h.H)).ToArray()));
    }

    [Fact]
    public void Scale_DoublesSmallText_WithinLimits()
    {
        Assert.Equal(2, OcrScale.For(800, 600, 1.0, 10000));
        Assert.Equal(1, OcrScale.For(800, 600, 1.5, 10000));
        Assert.Equal(1, OcrScale.For(5000, 3000, 1.0, 10000));
        Assert.Equal(0.5, OcrScale.For(20000, 100, 2.0, 10000));
        Assert.InRange(OcrScale.For(3000, 2000, 1.0, 10000), 1.3, 1.5);
    }

    [Fact]
    public void Highlight_IsAShapeWithoutNumber()
    {
        var a = Stroke(0, 0, 50, 0); a.Note = "ważne";
        Assert.True(a.IsShape && !a.IsArea && !a.IsLine && !a.IsNumbered);
        Assert.Equal(20, a.HighlightWidth);
        Assert.Equal(17, (int)AnnotationKind.Highlight);
        Move.Apply(a, Move.Grip.Whole, 5, 5);
        Assert.Equal(55, a.Points[1].X);
        Assert.Contains("(zakreślenie, ", string.Join("\n", Prompt.NoteLines(new Snip { Width = 90, Height = 90, Annotations = { a } })));
    }
}
