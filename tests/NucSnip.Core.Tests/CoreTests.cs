using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NucSnip.Core;
using Xunit;

public class AgentSizeTests
{
    [Fact]
    public void Scale150_GivesLogicalPixels()
    {
        var t = AgentSize.Target(1920, 1080, 1.5, 0, 0);
        Assert.Equal(1280, t.Width);
        Assert.Equal(720, t.Height);
    }

    [Fact]
    public void LongEdgeLimit()
    {
        var t = AgentSize.Target(3840, 2160, 1.0, 1568, 0);
        Assert.Equal(1568, t.Width);
        Assert.Equal(882, t.Height);
    }

    [Fact]
    public void PixelLimit()
    {
        var t = AgentSize.Target(1500, 1500, 1.0, 1568, 1_150_000);
        Assert.True(t.Width * t.Height <= 1_150_000 + 2000);
        Assert.Equal(t.Width, t.Height);
    }

    [Fact]
    public void SmallRegionUntouched_AndDpiBelowOneIgnored()
    {
        var t = AgentSize.Target(600, 400, 0.8);
        Assert.Equal(600, t.Width);
        Assert.Equal(400, t.Height);
        Assert.Equal(320, AgentSize.Tokens(600, 400));
    }
}

public class PositionTests
{
    [Theory]
    [InlineData(10, 10, "lewa góra")]
    [InlineData(990, 10, "prawa góra")]
    [InlineData(10, 990, "lewy dół")]
    [InlineData(990, 990, "prawy dół")]
    [InlineData(500, 500, "środek")]
    [InlineData(500, 10, "góra, środek")]
    [InlineData(10, 500, "lewa strona, środek")]
    public void Describe(int x, int y, string expected) =>
        Assert.Equal(expected, Position.Describe(new Pt(x, y), 1000, 1000));
}

public class PromptTests
{
    static Snip Sample() => new Snip
    {
        Taken = new DateTime(2026, 12, 17, 20, 15, 30),
        FileName = "Zrzut 2026-12-17 201530.png",
        Project = "nuc-portal", AppName = "Chrome", WindowTitle = "Portal – start",
        Title = "Ekran startowy", Width = 1280, Height = 720, AgentWidth = 1280, AgentHeight = 720,
        Annotations = new List<Annotation>
        {
            new Annotation { Kind = AnnotationKind.Box, A = new Pt(10, 10), B = new Pt(200, 100), Note = "logo rozmyte" },
            new Annotation { Kind = AnnotationKind.Blur, A = new Pt(300, 300), B = new Pt(400, 320) },
            new Annotation { Kind = AnnotationKind.Arrow, A = new Pt(1000, 600), B = new Pt(640, 360), Note = "za mały przycisk" },
            new Annotation { Kind = AnnotationKind.Text, A = new Pt(50, 600), Note = "v1.2" },
        }
    };

    [Fact]
    public void ChatText_NumbersMatchImage()
    {
        string t = Prompt.ForChat(Sample());
        var lines = t.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        Assert.Equal("[zrzut] · projekt: nuc-portal · okno: Chrome „Portal – start” · do poprawy", lines[0]);
        Assert.Equal("Ekran startowy", lines[1]);
        Assert.Equal("1. (ramka, lewa góra) logo rozmyte", lines[2]);
        Assert.Equal("2. (strzałka, środek) za mały przycisk", lines[3]);
        Assert.Equal("• (tekst na obrazku) v1.2", lines[4]);
        Assert.Equal(5, lines.Length);
    }

    [Fact]
    public void ClaudeCodeText_HasAtPath()
    {
        string t = Prompt.ForClaudeCode(Sample(), @"C:\Users\x\Pictures\Screenshots\Zrzut 2026-12-17 201530.png");
        Assert.Contains(@"@C:\Users\x\Pictures\Screenshots\Zrzut 2026-12-17 201530.png   (1280×720)", t);
    }

    [Fact]
    public void Sidecar_HasImageLinkAndTokens()
    {
        string md = Prompt.Sidecar(Sample());
        Assert.StartsWith("# Ekran startowy", md);
        Assert.Contains("![](Zrzut%202026-12-17%20201530.png)", md);
        Assert.Contains("~1229 tok.", md);
        Assert.Contains("## Uwagi", md);
    }

    [Fact]
    public void ChatText_IsShort()
    {
        // tekst ma kosztować ułamek obrazu
        Assert.True(AgentSize.TextTokens(Prompt.ForChat(Sample())) < 100);
    }
}

public class NamingTests
{
    [Fact]
    public void BaseName_AndCollision()
    {
        var t = new DateTime(2026, 12, 17, 20, 15, 30);
        Assert.Equal("Zrzut 2026-12-17 201530", Naming.BaseName(t));
        var taken = new HashSet<string> { Path.Combine("f", "Zrzut 2026-12-17 201530.png"), Path.Combine("f", "Zrzut 2026-12-17 201530 (2).png") };
        Assert.Equal("Zrzut 2026-12-17 201530 (3)", Naming.FreeBaseName("f", t, taken.Contains));
    }

    [Fact]
    public void SafeFolderName()
    {
        Assert.Equal("nuc-portal", Naming.SafeFolderName(" nuc-portal "));
        Assert.Equal("a-b-c", Naming.SafeFolderName("a/b:c"));
        Assert.Equal("bez-projektu", Naming.SafeFolderName("  "));
    }
}

public class NotebookTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "nucsnip-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void NoProject_SavesToScreenshots()
    {
        var nb = new Notebook(new Settings(), _dir);
        Assert.Equal(_dir, nb.TargetFolder());
    }

    [Fact]
    public void Project_RoundsAndHandover()
    {
        var s = new Settings();
        var nb = new Notebook(s, _dir);
        var p = nb.AddProject("nuc-portal");
        string r1 = nb.TargetFolder();
        Assert.Equal(Path.Combine(_dir, "nuc-portal", "runda-01"), r1);
        Assert.Equal(r1, nb.TargetFolder()); // ta sama otwarta runda

        nb.Record(r1, new Snip { FileName = "a.png", Title = "logo", Width = 600, Height = 400, AgentWidth = 600, AgentHeight = 400,
            Annotations = new List<Annotation> { new Annotation { Kind = AnnotationKind.Step, A = new Pt(1, 1), Note = "podmień" } } });
        nb.Record(r1, new Snip { FileName = "b c.png", Kind = SnipKind.Bug, AgentWidth = 300, AgentHeight = 200 });

        string md = nb.HandOver(p);
        string text = File.ReadAllText(md);
        Assert.Contains("# nuc-portal – runda 01", text);
        Assert.Contains("2 zrzutów, obrazy razem ~400 tok.", text);
        Assert.Contains("- [ ] 1.1. (znacznik, lewa góra) podmień", text);
        Assert.Contains("](b%20c.png)", text);
        Assert.True(nb.LoadRound(r1).Closed);

        // po przekazaniu następny zrzut otwiera nową rundę
        Assert.Equal(Path.Combine(_dir, "nuc-portal", "runda-02"), nb.TargetFolder());
    }

    [Fact]
    public void Project_CustomFolder_NewRoundClosesPrevious()
    {
        var s = new Settings();
        var nb = new Notebook(s, _dir);
        string custom = Path.Combine(_dir, "test-przed-wdrozeniem");
        var p = nb.AddProject("nauka", custom);
        string r1 = nb.TargetFolder();
        Assert.StartsWith(custom, r1);
        string r2 = nb.NewRound(p, "logowanie na telefonie");
        Assert.True(nb.LoadRound(r1).Closed);
        Assert.Equal("logowanie na telefonie", nb.LoadRound(r2).Goal);
    }

    [Fact]
    public void Settings_RoundTrip_AndBrokenFile()
    {
        Directory.CreateDirectory(_dir);
        string f = Path.Combine(_dir, Settings.FileName);
        var s = new Settings { ActiveProject = "x", LightTheme = true };
        s.Projects.Add(new Project { Name = "x" });
        Json.Save(f, s);
        Json.Save(f, s); // nadpisanie
        var r = Settings.Load(f);
        Assert.Equal("x", r.ActiveProject);
        Assert.True(r.LightTheme);
        Assert.Single(r.Projects);

        File.WriteAllText(f, "{zepsute");
        Assert.Equal("Win+Shift+Q", Settings.Load(f).Hotkey);

        // stary zapisany skrót Win+Shift+A przechodzi na Win+Shift+Q
        Json.Save(f, new Settings { Hotkey = "Win+Shift+A" });
        Assert.Equal("Win+Shift+Q", Settings.Load(f).Hotkey);
        Json.Save(f, new Settings { Hotkey = "Win+Shift+E" });
        Assert.Equal("Win+Shift+Q", Settings.Load(f).Hotkey);
        Json.Save(f, new Settings { Hotkey = "Ctrl+Alt+X" });
        Assert.Equal("Ctrl+Alt+X", Settings.Load(f).Hotkey);
    }
}

public class HotkeyTests
{
    [Fact]
    public void Candidates_MainFirstThenFallbacks_NoDuplicates()
    {
        var s = new Settings();
        Assert.Equal(new[] { "Win+Shift+Q", "Win+Alt+S", "Ctrl+Alt+S" }, s.HotkeyCandidates().ToArray());
        s.Hotkey = "win+alt+s";
        Assert.Equal(new[] { "win+alt+s", "Ctrl+Alt+S" }, s.HotkeyCandidates().ToArray());
    }

    [Fact]
    public void EmptyNote_NoPlaceholder()
    {
        var s = new Snip { Width = 100, Height = 100, Annotations = new List<Annotation> { new Annotation { Kind = AnnotationKind.Box, A = new Pt(1, 1), B = new Pt(20, 20) } } };
        Assert.Equal("1. (ramka, lewa góra)", Prompt.NoteLines(s).Single());
    }
}

public class DatesTests
{
    [Fact]
    public void DefaultDate_SerializesInAnyTimezone()
    {
        // regresja: DateTime.MinValue w strefie UTC+1 wywracał zapis JSON (PC w Polsce)
        var json = Json.Write(new Snip());
        Assert.Contains("\"Taken\":\"\"", json.Replace(" ", ""));
        var t = new DateTime(2026, 12, 17, 20, 15, 30);
        var back = Json.Read<Snip>(Json.Write(new Snip { Taken = t }));
        Assert.Equal(t, back.Taken);
    }
}

public class CompareTests
{
    [Fact]
    public void WideScreen_TwoTallShots_SideBySide()
    {
        var p = Compose.Place(600, 800, 600, 800, 1600, 900);
        Assert.True(p.SideBySide);
        Assert.Equal(600 + Compose.Gap, p.X2);
        Assert.Equal(1212, p.Width);
    }

    [Fact]
    public void WideShots_Stacked()
    {
        var p = Compose.Place(1400, 300, 1200, 300, 1600, 900);
        Assert.False(p.SideBySide);
        Assert.Equal(300 + Compose.Gap, p.Y2);
        Assert.Equal(1400, p.Width);
    }

    [Fact]
    public void PartsLine_InChatText()
    {
        var s = new Snip { Width = 100, Height = 100, Parts = new List<string> { "Chrome „Portal”", "Figma „Projekt”" }, PartsSideBySide = true };
        var t = Prompt.ForChat(s).Split('\n').Select(x => x.TrimEnd('\r')).ToArray();
        Assert.Equal("2 zrzuty obok siebie – lewy: Chrome „Portal”, prawy: Figma „Projekt”", t[1]);
        s.PartsSideBySide = false;
        Assert.StartsWith("2 zrzuty jeden pod drugim – górny:", Prompt.PartsLine(s));
        Assert.Equal("", Prompt.PartsLine(new Snip()));
    }
}

public class MoveTests
{
    [Fact]
    public void Arrow_EndsAndWhole()
    {
        var a = new Annotation { Kind = AnnotationKind.Arrow, A = new Pt(0, 0), B = new Pt(100, 0) };
        Assert.Equal(Move.Grip.B, Move.Pick(a, new Pt(98, 2), 10));
        Assert.Equal(Move.Grip.A, Move.Pick(a, new Pt(3, 1), 10));
        Assert.Equal(Move.Grip.Whole, Move.Pick(a, new Pt(50, 0), 10));
        Move.Apply(a, Move.Grip.Whole, 5, 7);
        Assert.Equal(5, a.A.X); Assert.Equal(107, a.B.X + 2); Assert.Equal(7, a.B.Y);
    }

    [Fact]
    public void Bubble_BodyMovesTipStays()
    {
        var a = new Annotation { Kind = AnnotationKind.Bubble, A = new Pt(10, 10), B = new Pt(200, 50) };
        var g = Move.Pick(a, new Pt(200, 50), 10);
        Assert.Equal(Move.Grip.B, g);
        Move.Apply(a, g, 20, 0);
        Assert.Equal(10, a.A.X); Assert.Equal(220, a.B.X);
    }
}

public class ColorStatusTests
{
    static Snip WithColors(bool status) => new Snip
    {
        Width = 300, Height = 300, ColorStatus = status,
        Annotations = new List<Annotation>
        {
            new Annotation { Kind = AnnotationKind.Box, A = new Pt(1, 1), B = new Pt(20, 20), Color = Palette.Red, Note = "zły kolor" },
            new Annotation { Kind = AnnotationKind.Step, A = new Pt(150, 150), Color = Palette.Green, Note = "ten zostaje" },
            new Annotation { Kind = AnnotationKind.Step, A = new Pt(290, 290), Color = Palette.Orange },
            new Annotation { Kind = AnnotationKind.Step, A = new Pt(290, 10), Color = Palette.Blue, Note = "info" },
        }
    };

    [Fact]
    public void StatusOn_AddsLabels()
    {
        var l = Prompt.NoteLines(WithColors(true)).ToArray();
        Assert.Equal("1. (ramka, lewa góra) [do poprawy] zły kolor", l[0]);
        Assert.Equal("2. (znacznik, środek) [OK] ten zostaje", l[1]);
        Assert.Equal("3. (znacznik, prawy dół) [do sprawdzenia]", l[2]);
        Assert.Equal("4. (znacznik, prawa góra) info", l[3]);
    }

    [Fact]
    public void StatusOff_NoLabels()
    {
        Assert.DoesNotContain(Prompt.NoteLines(WithColors(false)), x => x.Contains("["));
    }

    [Fact]
    public void Keys()
    {
        Assert.Equal(Palette.Green, Palette.ForKey('g'));
        Assert.Equal(Palette.Orange, Palette.ForKey('O'));
        Assert.Null(Palette.ForKey('x'));
    }
}

public class TrimAndContextTests
{
    [Fact]
    public void Trim_AroundMarksWithMargin()
    {
        var b = TrimPlan.Plan(new[] { new TrimPlan.Box(100, 100, 50, 40), new TrimPlan.Box(300, 120, 20, 20) }, 1000, 800, 30).Value;
        Assert.Equal(70, b.X); Assert.Equal(70, b.Y);
        Assert.Equal(350 - 70 + 0, b.W); // 320+30 - 70
        Assert.Equal(170 - 70, b.H);     // 140+30 - 70
    }

    [Fact]
    public void Trim_NothingOrNoGain()
    {
        Assert.Null(TrimPlan.Plan(new TrimPlan.Box[0], 100, 100, 10));
        Assert.Null(TrimPlan.Plan(new[] { new TrimPlan.Box(5, 5, 90, 90) }, 100, 100, 10));
    }

    [Fact]
    public void Trim_ShiftsAnnotations()
    {
        var a = new Annotation { Kind = AnnotationKind.Box, A = new Pt(100, 100), B = new Pt(150, 140) };
        TrimPlan.Shift(new[] { a }, 70, 70);
        Assert.Equal(30, a.A.X); Assert.Equal(70, a.B.Y);
    }

    [Fact]
    public void Context_InHeader()
    {
        var s = new Snip { Project = "nuc-portal", Context = "repo nuc-portal, strona logowania" };
        var lines = Prompt.ForChat(s).Split('\n').Select(x => x.TrimEnd('\r')).ToArray();
        Assert.Equal("[zrzut] · projekt: nuc-portal · do poprawy", lines[0]);
        Assert.Equal("kontekst: repo nuc-portal, strona logowania", lines[1]);
    }
}

public class BrowseTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "nucsnip-b-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Images_SortedByTime_SkipsDescribedAndOther()
    {
        Directory.CreateDirectory(_dir);
        foreach (var f in new[] { "b.jpg", "a.png", "a opis.png", "notatka.md", "c.PNG" }) File.WriteAllText(Path.Combine(_dir, f), "x");
        var times = new Dictionary<string, DateTime> { ["b.jpg"] = new DateTime(2026, 1, 1), ["a.png"] = new DateTime(2026, 1, 3), ["c.PNG"] = new DateTime(2026, 1, 2) };
        var list = Browse.Images(_dir, p => times.TryGetValue(Path.GetFileName(p), out var t) ? t : DateTime.MinValue).Select(Path.GetFileName).ToArray();
        Assert.Equal(new[] { "b.jpg", "c.PNG", "a.png" }, list);
    }

    [Fact]
    public void DescribedName()
    {
        Assert.Equal("Screenshot_20261217 opis", Browse.DescribedBaseName(Path.Combine("x", "Screenshot_20261217.jpg")));
        Assert.True(Browse.IsDescribed("Screenshot_20261217 opis.png"));
    }

    [Fact]
    public void SavedNotesFoundBesideOriginal()
    {
        string orig = Path.Combine("x", "Screenshot_1.jpg"), desc = Path.Combine("x", "Screenshot_1 opis.png");
        Assert.Equal(desc, Browse.DescribedPath(orig));
        Assert.Null(Browse.SavedPng(orig, p => false));
        Assert.Equal(desc, Browse.SavedPng(orig, p => p == desc));     // opisane wcześniej (np. autozapis strzałką)
        Assert.Equal(orig, Browse.SavedPng(orig, p => true));          // nasz zrzut – sam plik
        Assert.Null(Browse.SavedPng(desc, p => p != desc));
    }

    [Fact]
    public void PhoneScale()
    {
        Assert.Equal(1080 / 411.0, Browse.GuessScale(1080, 2400), 3);
        Assert.Equal(1.0, Browse.GuessScale(1920, 1080));
        var t = AgentSize.Target(1080, 2400, Browse.GuessScale(1080, 2400));
        Assert.Equal(411, t.Width); // ~1 piksel na punkt telefonu
        Assert.True(AgentSize.Tokens(t.Width, t.Height) < 520);
    }
}

public class DocumentTests
{
    [Fact]
    public void DocumentLine_InChatAndSidecar()
    {
        var s = new Snip { AppName = "Microsoft Excel", WindowTitle = "Budżet.xlsx - Excel", Document = @"C:\Dane\Budżet.xlsx", Location = "arkusz: Dane · zaznaczenie: B2:D10" };
        var lines = Prompt.ForChat(s).Split('\n').Select(x => x.TrimEnd('\r')).ToArray();
        Assert.Equal(@"plik: C:\Dane\Budżet.xlsx · arkusz: Dane · zaznaczenie: B2:D10", lines[1]);
        string md = Prompt.Sidecar(s);
        Assert.Contains(@"- plik: C:\Dane\Budżet.xlsx", md);
        Assert.Contains("- miejsce: arkusz: Dane · zaznaczenie: B2:D10", md);
        Assert.Equal("", Prompt.DocumentLine(new Snip()));
    }
}

public class EditStoreTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "nucsnip-e-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void SaveLoad_RoundTrip_AndHiddenFromBrowse()
    {
        Directory.CreateDirectory(_dir);
        string png = Path.Combine(_dir, "Zrzut 2026-12-17 201530.png");
        File.WriteAllText(png, "x");
        Assert.False(EditStore.Has(png));
        var s = new Snip { Title = "t", Annotations = new List<Annotation> { new Annotation { Kind = AnnotationKind.Box, Color = Palette.Red, Note = "n" } } };
        EditStore.Save(png, s);
        File.WriteAllText(EditStore.CleanPath(png), "clean");
        Assert.True(EditStore.Has(png));
        var back = EditStore.Load(png);
        Assert.Equal(Palette.Red, back.Annotations[0].Color);
        Assert.Equal(new[] { png }, Browse.Images(_dir).ToArray()); // podfolder .snip nie wchodzi do przeglądania
    }
}

public class ReshapeTests
{
    static Annotation Box() => new Annotation { Kind = AnnotationKind.Box, A = new Pt(200, 150), B = new Pt(100, 50) }; // narysowana od prawego dołu

    [Fact]
    public void Corners_Edges_Center()
    {
        Assert.Equal(Move.Grip.TopLeft, Move.Pick(Box(), new Pt(102, 52), 8));
        Assert.Equal(Move.Grip.BottomRight, Move.Pick(Box(), new Pt(199, 149), 8));
        Assert.Equal(Move.Grip.TopRight, Move.Pick(Box(), new Pt(200, 50), 8));
        Assert.Equal(Move.Grip.Left, Move.Pick(Box(), new Pt(103, 100), 8));
        Assert.Equal(Move.Grip.Bottom, Move.Pick(Box(), new Pt(150, 147), 8));
        Assert.Equal(Move.Grip.Whole, Move.Pick(Box(), new Pt(150, 100), 8));
    }

    [Fact]
    public void ResizeCorner_AndFlipNormalized()
    {
        var a = Box(); Move.Normalize(a);
        Move.Apply(a, Move.Grip.BottomRight, 30, 20);
        Assert.Equal(230, a.B.X); Assert.Equal(170, a.B.Y); Assert.Equal(100, a.A.X);
        Move.Apply(a, Move.Grip.Right, -200, 0); // przeciągnięta za lewą krawędź
        Move.Finish(a);
        Assert.Equal(30, a.A.X); Assert.Equal(100, a.B.X);
    }

    [Fact]
    public void Arrow_EndChangesLengthAndAngle()
    {
        var a = new Annotation { Kind = AnnotationKind.Arrow, A = new Pt(0, 0), B = new Pt(100, 0) };
        Move.Apply(a, Move.Pick(a, new Pt(100, 0), 8), 0, 50);
        Assert.Equal(0, a.A.X); Assert.Equal(50, a.B.Y);
    }
}

public class RecolorTests
{
    [Fact]
    public void SelectedGetsColorAndStatus()
    {
        var items = new List<Annotation> { new Annotation { Kind = AnnotationKind.Box, Color = Palette.Red }, new Annotation { Kind = AnnotationKind.Step, Color = Palette.Red } };
        Assert.True(Recolor.Apply(items, 1, Palette.Green));
        Assert.Equal(Palette.Red, items[0].Color);
        Assert.Equal("OK", Palette.Status(items[1].Color));
        Assert.False(Recolor.Apply(items, -1, Palette.Green));
        Assert.False(Recolor.Apply(items, 5, Palette.Green));
    }
}

public class ClipHtmlTests
{
    [Fact]
    public void Offsets_PointAtFragment()
    {
        string frag = ClipHtml.Body("1. (ramka) zły kolor <b>\nŻółw", "QUJD");
        Assert.Contains("&lt;b&gt;", frag);
        Assert.Contains("<img src=\"data:image/png;base64,QUJD\">", frag);
        string html = ClipHtml.Build(frag);
        var bytes = System.Text.Encoding.UTF8.GetBytes(html);
        int Num(string key) { int i = html.IndexOf(key) + key.Length; return int.Parse(html.Substring(i, 10)); }
        int sf = Num("StartFragment:"), ef = Num("EndFragment:"), eh = Num("EndHTML:");
        Assert.Equal(frag, System.Text.Encoding.UTF8.GetString(bytes, sf, ef - sf));
        Assert.Equal(bytes.Length, eh);
    }

    [Fact]
    public void ClaudeCode_AgentCopySize()
    {
        var s = new Snip { Width = 1920, Height = 1080, AgentWidth = 1280, AgentHeight = 720 };
        Assert.Contains("(1280×720)", Prompt.ForClaudeCode(s, "x.claude.png", true));
        Assert.Contains("(1920×1080)", Prompt.ForClaudeCode(s, "x.png"));
    }
}

public class GroupTests
{
    static Annotation Arrow(int ax, int ay, int bx, int by, int group = 0, string note = "") =>
        new Annotation { Kind = AnnotationKind.Arrow, A = new Pt(ax, ay), B = new Pt(bx, by), Group = group, Note = note };

    [Fact]
    public void Group_OneNumber_ManyPointers()
    {
        var items = new List<Annotation>
        {
            Arrow(50, 50, 10, 10, 1, "Te same przyciski"),
            new Annotation { Kind = AnnotationKind.Box, A = new Pt(40, 40), B = new Pt(60, 60) },
            Arrow(50, 50, 90, 90, 1),
        };
        Numbering.Renumber(items);
        Assert.Equal(new[] { 1, 2, 1 }, items.Select(a => a.Number).ToArray());
        var s = new Snip { Width = 100, Height = 100, Annotations = items };
        var l = Prompt.NoteLines(s).ToArray();
        Assert.Equal(2, l.Length);
        Assert.Equal("1. (2 strzałki: lewa góra; prawy dół) Te same przyciski", l[0]);
        Assert.Equal("2. (ramka, środek)", l[1]);
    }

    [Fact]
    public void Group_FiveArrows_PluralAndStepIgnored()
    {
        var items = new List<Annotation> { new Annotation { Kind = AnnotationKind.Step, A = new Pt(50, 50), Group = 3, Note = "x" } };
        for (int i = 0; i < 5; i++) items.Add(Arrow(50, 50, 10, 10, 3));
        var s = new Snip { Width = 100, Height = 100, Annotations = items };
        Assert.StartsWith("1. (5 strzałek: lewa góra;", Prompt.NoteLines(s).Single());
    }

    [Fact]
    public void Group_SurvivesJson()
    {
        var back = Json.Read<List<Annotation>>(Json.Write(new List<Annotation> { Arrow(1, 1, 2, 2, 7) }));
        Assert.Equal(7, back[0].Group);
        // stary zapis bez pola Group
        var old = Json.Read<List<Annotation>>("[{\"Kind\":1,\"A\":{\"X\":1,\"Y\":1},\"B\":{\"X\":5,\"Y\":5},\"Color\":\"#E5262B\",\"Note\":\"\",\"Number\":0}]");
        Assert.Equal(0, old[0].Group);
    }
}

public class ShapeTests
{
    static Snip S(params Annotation[] a) => new Snip { Width = 900, Height = 900, Annotations = a.ToList() };
    static Annotation A(AnnotationKind k, int x, int y, int x2, int y2, string note = "") => new Annotation { Kind = k, A = new Pt(x, y), B = new Pt(x2, y2), Note = note };

    [Fact]
    public void KindNumbers_AreStable()   // numery są w plikach .snip i w editor.html
    {
        Assert.Equal(5, (int)AnnotationKind.Blur);
        Assert.Equal(6, (int)AnnotationKind.Rect);
        Assert.Equal(13, (int)AnnotationKind.DoubleArrow);
        Assert.Equal(15, (int)AnnotationKind.Patch);
    }

    [Fact]
    public void Shapes_NoNumber_OnlyLabelledOnesCostTokens()
    {
        var s = S(A(AnnotationKind.Rect, 0, 0, 100, 100), A(AnnotationKind.Box, 0, 0, 100, 100, "popraw"), A(AnnotationKind.Diamond, 700, 700, 800, 800, "Nowy krok"));
        Assert.Equal(new[] { "1. (ramka, lewa góra) popraw", "• (romb, prawy dół) Nowy krok" }, Prompt.NoteLines(s));
    }

    [Fact]
    public void MovedCopiedDeletedFragments_Described()
    {
        var moved = A(AnnotationKind.Patch, 700, 700, 800, 800); moved.From = new Pt(10, 10);
        var copied = A(AnnotationKind.Patch, 400, 400, 500, 500); copied.From = new Pt(600, 10);
        var s = S(A(AnnotationKind.Erase, 10, 10, 110, 110), moved, copied, A(AnnotationKind.Erase, 10, 700, 50, 750));
        Assert.Equal(new[] { "• (przeniesiony fragment zrzutu) lewa góra ➜ prawy dół", "• (wstawiony fragment zrzutu) środek", "• (usunięty fragment zrzutu) lewy dół" }, Prompt.NoteLines(s));
    }

    [Fact]
    public void SmallMove_SaysDirection()
    {
        var moved = A(AnnotationKind.Patch, 90, 14, 140, 64); moved.From = new Pt(10, 10);
        Assert.Equal(new[] { "• (przeniesiony fragment zrzutu) lewa góra, w prawo" }, Prompt.NoteLines(S(A(AnnotationKind.Erase, 10, 10, 60, 60), moved)));
    }

    [Fact]
    public void Trim_ShiftsPatchOrigin_AndOldFilesGetDefaultWidth()
    {
        var p = A(AnnotationKind.Patch, 200, 200, 250, 250); p.From = new Pt(100, 120); p.Data = "AAAA";
        TrimPlan.Shift(new[] { p }, 50, 60);
        Assert.Equal(new Pt(50, 60), p.From);
        var back = Json.Read<Snip>(Json.Write(S(p))).Annotations[0];
        Assert.Equal("AAAA", back.Data); Assert.Equal(new Pt(50, 60), back.From);
        var old = Json.Read<Annotation>("{\"Kind\":0,\"A\":{\"X\":1,\"Y\":2},\"B\":{\"X\":3,\"Y\":4},\"Color\":\"#E5262B\",\"Note\":\"\",\"Number\":1}");
        Assert.Equal(3, old.LineWidth); Assert.Equal(FillMode.None, old.Fill);
        Assert.DoesNotContain("Data", Json.Write(old));
    }

    [Fact]
    public void Connector_PathMiddleTrimAndJson()
    {
        var a = A(AnnotationKind.PlainArrow, 100, 100, 200, 300); a.Route = RouteKind.Elbow; a.GlueA = 4; a.PortB = 3;
        a.Points = new List<Pt> { new Pt(100, 100), new Pt(200, 100), new Pt(200, 300) };
        var m = LinePath.Middle(a); Assert.Equal(200, m.X, 3); Assert.Equal(150, m.Y, 3);
        TrimPlan.Shift(new[] { a }, 50, 20);
        Assert.Equal(new Pt(150, 80), a.Points[1]);
        var back = Json.Read<Annotation>(Json.Write(a));
        Assert.Equal(a.Points, back.Points); Assert.Equal(4, back.GlueA); Assert.Equal(3, back.PortB); Assert.Equal(RouteKind.Elbow, back.Route);
        Assert.DoesNotContain("Glue", Json.Write(A(AnnotationKind.Box, 0, 0, 1, 1)));
    }

    [Fact]
    public void Branch_JsonLabelPlaceAndSimpleEditorDetach()
    {
        var a = A(AnnotationKind.PlainArrow, 0, 100, 200, 100); a.GlueA = 3; a.AtA = 250000; a.GlueB = 4; a.PortB = 2; a.Cluster = 7; a.LabelAt = 250000;
        var r = Json.Read<Annotation>(Json.Write(a));
        Assert.Equal((250000, 0, 7, 250000), (r.AtA, r.AtB, r.Cluster, r.LabelAt));
        Assert.DoesNotContain("AtB", Json.Write(a));                       // stare zapisy bez nowych pól
        Assert.Equal(50, LinePath.Middle(a).X, 3);
        Move.Apply(a, Move.Grip.Whole, 10, 10); Assert.Equal(250000, a.AtA);
        Move.Apply(a, Move.Grip.A, 10, 10); Assert.Equal((0, 0, 4), (a.AtA, a.GlueA, a.GlueB));
    }

    [Fact]
    public void Hops_ArcUpOnStraightLine_AndCutForArrowHead()
    {
        var a = A(AnnotationKind.PlainArrow, 0, 100, 200, 100); a.Hops = new List<int> { 90, 110 };
        var p = LinePath.WithHops(a);
        Assert.Equal(90, p.Min(q => q.Y), 3); Assert.Equal(100, p.Max(q => q.Y), 3);
        Assert.Equal(200, p[p.Count - 1].X, 3);
        Assert.True(p.Zip(p.Skip(1), (q, r) => r.X >= q.X - 1e-9).All(x => x));
        LinePath.CutEnd(p, 12, new LinePath.P(188, 100)); Assert.Equal(188, p[p.Count - 1].X, 3);
        var down = A(AnnotationKind.Line, 50, 200, 50, 0); down.Hops = new List<int> { 90, 110 };
        Assert.Equal(60, LinePath.WithHops(down).Max(q => q.X), 3);
        Assert.Equal(a.Hops, Json.Read<Annotation>(Json.Write(a)).Hops);
    }

    [Fact]
    public void ArcsOver_OnlyAtTheCrossedLine()
    {
        var a = A(AnnotationKind.PlainArrow, 0, 100, 400, 100); a.Hops = new List<int> { 90, 110, 290, 310 };
        var arc = Assert.Single(LinePath.ArcsOver(a, A(AnnotationKind.Line, 100, 0, 100, 200)));
        Assert.Equal((90.0, 110.0, 90.0), (Math.Round(arc.Min(p => p.X)), Math.Round(arc.Max(p => p.X)), Math.Round(arc.Min(p => p.Y))));
        Assert.Empty(LinePath.ArcsOver(a, A(AnnotationKind.Line, 200, 0, 200, 200)));
        Assert.Empty(LinePath.ArcsOver(a, A(AnnotationKind.Rect, 90, 90, 110, 110)));
    }

    [Fact]
    public void Polyline_ClosesAndKeepsKindNumber()
    {
        var a = A(AnnotationKind.Polyline, 0, 0, 100, 100, "wygrodzenie"); a.Closed = true;
        a.Points = new List<Pt> { new Pt(0, 0), new Pt(100, 0), new Pt(100, 100) };
        Assert.Equal(16, (int)a.Kind); Assert.True(a.IsShape); Assert.False(a.IsArea);
        Assert.Equal(4, LinePath.Flatten(a).Count);
        Assert.Equal(new[] { "• (polilinia, lewa góra) wygrodzenie" }, Prompt.NoteLines(S(a)));
    }

    [Fact]
    public void Curve_StartsAndEndsAtEnds()
    {
        var a = A(AnnotationKind.Line, 0, 0, 90, 60); a.Route = RouteKind.Curve;
        a.Points = new List<Pt> { new Pt(0, 0), new Pt(50, 0), new Pt(40, 60), new Pt(90, 60) };
        var p = LinePath.Flatten(a); Assert.Equal(97, p.Count); Assert.Equal(90, p[96].X, 3);
        var m = LinePath.Middle(a); Assert.Equal(45, m.X, 3); Assert.Equal(30, m.Y, 3);
    }

    [Fact]
    public void Reshape_LineEndsAndShapeCorners()
    {
        Assert.Equal(Move.Grip.B, Move.Pick(A(AnnotationKind.Line, 0, 0, 100, 100), new Pt(98, 99), 8));
        Assert.Equal(Move.Grip.TopRight, Move.Pick(A(AnnotationKind.Ellipse, 0, 0, 100, 100), new Pt(99, 1), 8));
    }
}

public class RecentTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "nucsnip-recent-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Push_najnowszy_pierwszy_bez_powtorzen_i_limit()
    {
        var l = new List<string>();
        for (int i = 0; i < 12; i++) Recent.Push(l, "C:\\z\\" + i + ".png");
        Recent.Push(l, "c:\\Z\\5.PNG");
        Assert.Equal(Recent.Max, l.Count);
        Assert.Equal("c:\\Z\\5.PNG", l[0]);
        Assert.Equal("C:\\z\\11.png", l[1]);
        Assert.Single(l, p => p.EndsWith("5.png", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Alive_pomija_usuniete()
    {
        var l = new List<string> { "a", "b", "", "c" };
        Assert.Equal(new[] { "a", "c" }, Recent.Alive(l, p => p != "b"));
    }

    [Fact]
    public void Szkic_tylko_gdy_cos_jest_i_wybor_nowszego()
    {
        Assert.False(Recent.WorthKeeping(new Snip()));
        Assert.True(Recent.WorthKeeping(new Snip { Title = "przycisk" }));
        Assert.True(Recent.WorthKeeping(new Snip { Annotations = { new Annotation() } }));
        var t = new DateTime(2026, 12, 20, 16, 0, 0);
        Assert.True(Recent.DraftIsNewer(t, t.AddMinutes(-1)));
        Assert.False(Recent.DraftIsNewer(t, t.AddMinutes(1)));
        Assert.True(Recent.DraftIsNewer(t, null));
        Assert.False(Recent.DraftIsNewer(null, t));
    }

    [Fact]
    public void Szkic_zapis_odczyt_czyszczenie()
    {
        var d = new Draft(_dir);
        Assert.False(d.Has);
        d.Save(new Snip { Title = "zły Enter", Annotations = { new Annotation { Note = "pełne zdanie" } } }, p => File.WriteAllText(p, "obraz"));
        Assert.True(d.Has);
        var s = d.Load();
        Assert.Equal("zły Enter", s.Title);
        Assert.Equal("pełne zdanie", s.Annotations[0].Note);
        Assert.NotNull(d.Time);
        d.Clear();
        Assert.False(d.Has);
    }
}

public class SystemHotkeyTests
{
    [Fact]
    public void Matches_OnlyExactWinShiftS()
    {
        Assert.True(SystemHotkey.Matches(0x53, true, true, false, false));
        Assert.False(SystemHotkey.Matches(0x53, true, false, false, false));   // Win+S = wyszukiwanie
        Assert.False(SystemHotkey.Matches(0x53, false, true, false, false));   // Shift+S = duże S
        Assert.False(SystemHotkey.Matches(0x53, true, true, true, false));
        Assert.False(SystemHotkey.Matches(0x53, true, true, false, true));
        Assert.False(SystemHotkey.Matches(0x51, true, true, false, false));
    }

    [Fact]
    public void Describe_HookFirst_FallbackAlongside()
    {
        Assert.Equal("Win+Shift+S, Win+Shift+Q", SystemHotkey.Describe(true, "Win+Shift+Q"));
        Assert.Equal("Win+Shift+Q", SystemHotkey.Describe(false, "Win+Shift+Q"));
        Assert.Equal("Win+Shift+S", SystemHotkey.Describe(true, ""));
        Assert.Equal("Win+Shift+S", SystemHotkey.Describe(true, "win+shift+s"));
        Assert.Equal("klik w ikonę", SystemHotkey.Describe(false, null));
    }

    [Fact]
    public void Settings_TakeOverByDefault_AlsoForOldFiles()
    {
        Assert.False(new Settings().KeepWinShiftS);
        Assert.False(Json.Read<Settings>("{\"Hotkey\":\"Win+Shift+Q\"}").KeepWinShiftS);
        Assert.True(Json.Read<Settings>(Json.Write(new Settings { KeepWinShiftS = true })).KeepWinShiftS);
    }
}

public class OriginalViewTests
{
    static Annotation A(AnnotationKind k, int l, int t, int r, int b) => new Annotation { Kind = k, A = new Pt(l, t), B = new Pt(r, b) };

    [Fact]
    public void Pair_WideStacked_TallSideBySide()
    {
        var w = OriginalView.Pair(1000, 600, 20);
        Assert.Equal((1000, 1240, 0, 640), (w.Width, w.Height, w.X2, w.Y2));
        var h = OriginalView.Pair(400, 900, 20);
        Assert.Equal((800 + Compose.Gap, 920, 400 + Compose.Gap, 20), (h.Width, h.Height, h.X2, h.Y2));
    }

    [Fact]
    public void Blurs_OnlyBlursStay()
    {
        var r = OriginalView.Blurs(new[] { A(AnnotationKind.Box, 0, 0, 50, 50), A(AnnotationKind.Blur, 90, 40, 10, 20), A(AnnotationKind.Erase, 0, 0, 9, 9) });
        Assert.Equal((10, 20, 90, 40), (Assert.Single(r).A.X, r[0].A.Y, r[0].B.X, r[0].B.Y));
    }

    [Fact]
    public void Blurs_MovedFragment_HidesSourceToo()
    {
        // fragment 100×40 z (10,10), rozciągnięty 2× i położony w (300,300); rozmyta prawa połowa
        var png = new byte[24]; png[19] = 100; png[23] = 40;
        var p = A(AnnotationKind.Patch, 300, 300, 500, 380); p.From = new Pt(10, 10); p.Data = Convert.ToBase64String(png);
        var r = OriginalView.Blurs(new[] { p, A(AnnotationKind.Blur, 400, 290, 520, 400), A(AnnotationKind.Blur, 0, 200, 20, 220) });
        Assert.Equal(3, r.Count);
        Assert.Equal((60, 10, 110, 50), (r[1].A.X, r[1].A.Y, r[1].B.X, r[1].B.Y));
    }

    [Fact]
    public void Text_SaysWhichVersionIsWhich_OnlyWhenAttached()
    {
        var s = new Snip { Width = 1280, Height = 720 };
        Assert.DoesNotContain("oryginał", Prompt.ForChat(s));
        Assert.Contains("dolna: oryginał bez oznaczeń", Prompt.ForChat(s, true));
        s.Height = 2000;
        Assert.Contains("prawa: oryginał bez oznaczeń", Prompt.ForChat(s, true));
        Assert.Contains("@b.png   (oryginał bez oznaczeń)", Prompt.ForClaudeCode(s, "a.png", false, "b.png"));
        Assert.DoesNotContain("oryginał", Prompt.ForClaudeCode(s, "a.png"));
    }

    [Fact]
    public void WithOriginal_OffByDefault_AndRemembered()
    {
        Assert.False(Json.Read<Snip>("{}").WithOriginal);
        Assert.True(Json.Read<Snip>(Json.Write(new Snip { WithOriginal = true })).WithOriginal);
    }
}
