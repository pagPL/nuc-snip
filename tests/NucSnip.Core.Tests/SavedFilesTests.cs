using System;
using System.IO;
using System.Linq;
using NucSnip.Core;
using Xunit;

public class SavedFilesTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "nucsnip-" + Guid.NewGuid().ToString("N"));
    public SavedFilesTests() { Directory.CreateDirectory(_dir); }
    public void Dispose() => Directory.Delete(_dir, true);

    string P(string name) => Path.Combine(_dir, name);
    void Touch(params string[] names) { foreach (var n in names) File.WriteAllText(P(n), "x"); }
    void Ours(string name)
    {
        Touch(name + ".png", name + ".md");
        EditStore.Save(P(name + ".png"), new Snip());
        foreach (var f in new[] { EditStore.CleanPath(P(name + ".png")), EditStore.AgentPath(P(name + ".png")), EditStore.OriginalPath(P(name + ".png")) }) File.WriteAllText(f, "x");
    }
    static void Delete(System.Collections.Generic.List<string> files) => files.ForEach(File.Delete);
    string[] Left() => Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal).ToArray();

    [Fact]
    public void ForeignFiles_AreNeverListed()
    {
        Touch("Zrzut ekranu 2026-12-01.png", "telefon.jpg", "notatki.md", "Zrzut 2026-12-17 201530.png");
        Assert.Empty(SavedFiles.ImageFiles(_dir)); Assert.Empty(SavedFiles.NoteFiles(_dir));
        Ours("telefon opis");
        Assert.Equal(new[] { P("telefon opis.png") }, SavedFiles.Images(_dir));
        Assert.Equal(new[] { P("telefon opis.md") }, SavedFiles.Notes(_dir));
        Delete(SavedFiles.ImageFiles(_dir)); Delete(SavedFiles.NoteFiles(_dir));
        Assert.Equal(new[] { "Zrzut 2026-12-17 201530.png", "Zrzut ekranu 2026-12-01.png", "notatki.md", "telefon.jpg" }, Left());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ImagesAndNotes_DeleteSeparately_InAnyOrder(bool imagesFirst)
    {
        Ours("Zrzut 1"); Ours("Zrzut 2"); Touch("Zrzut 1 oryginał.png");
        Assert.Equal(3, SavedFiles.Images(_dir).Count);
        if (imagesFirst)
        {
            Delete(SavedFiles.ImageFiles(_dir));
            Assert.Equal(new[] { "Zrzut 1.json", "Zrzut 1.md", "Zrzut 2.json", "Zrzut 2.md" }, Left());
            Assert.Equal(2, SavedFiles.Notes(_dir).Count);
            Delete(SavedFiles.NoteFiles(_dir));
        }
        else
        {
            Delete(SavedFiles.NoteFiles(_dir));
            Assert.Equal(3, SavedFiles.Images(_dir).Count);
            Assert.True(EditStore.Has(P("Zrzut 1.png")));   // znaczniki dalej do poprawy
            Delete(SavedFiles.ImageFiles(_dir));
        }
        Assert.Empty(Left());
    }

    [Fact]
    public void ProjectFolders_AndMissingFolder_AreIgnored()
    {
        string round = P("projekt"); Directory.CreateDirectory(round);
        EditStore.Save(Path.Combine(round, "a.png"), new Snip()); File.WriteAllText(Path.Combine(round, "a.png"), "x");
        Assert.Empty(SavedFiles.ImageFiles(_dir));
        Assert.Empty(SavedFiles.Images(P("nie ma"))); Assert.Empty(SavedFiles.Images(""));
    }
}
