/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Notes;
using Sanctuary.Forest.Notebook;

namespace Sanctuary.Tests;

public sealed class NoteSavingTests : IDisposable
{
    readonly string _root;

    public NoteSavingTests()
    {
        string temp = Directory.CreateTempSubdirectory("sanctuary-saving-").FullName;
        _root = NotebookFolder.Create(Path.Combine(temp, "nb"), "Morskie Oko", Now).Root;
    }

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_root)!, recursive: true);

    static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-04T10:57:00+01:00");

    static NoteFile NoteWith(string html) => new(Note.Create(Now).With(new Body(html)));

    static string P(params string[] parts) => Path.Combine(parts);

    [Fact]
    public void A_new_note_gets_a_dated_path_from_its_first_words()
    {
        string path = NotebookFolder.SaveNote(_root, NoteWith("<p>Hello <b>wide</b> world</p>"), null);

        Assert.Equal(P("notes", "2026", "261104_hello_wide_world.html"), path);
    }

    [Theory]
    [InlineData("<p>Zażółć gęślą jaźń 🌊 &amp; more</p>", "261104_zażółć_gęślą_jaźń_more.html")]
    [InlineData("<p>one two three four five six seven</p>", "261104_one_two_three_four_five.html")]
    [InlineData("<p>what: is/this? a \"file\" *name*</p>", "261104_what_is_this_a_file.html")]
    [InlineData("<p>🌊 &nbsp; …</p>", "261104_note.html")]
    [InlineData("", "261104_note.html")]
    public void Filenames_keep_letters_of_any_script_and_nothing_else(string html, string expected)
    {
        string path = NotebookFolder.SaveNote(_root, NoteWith(html), null);

        Assert.Equal(expected, Path.GetFileName(path));
    }

    // Marks (vowel signs, vowel points) belong to their letter and must not split the word.
    [Theory]
    [InlineData("<p>हिन्दी भाषा</p>", "261104_हिन्दी_भाषा.html")]
    [InlineData("<p>שָׁלוֹם עוֹלָם</p>", "261104_שָׁלוֹם_עוֹלָם.html")]
    public void Words_keep_their_marks(string html, string expected)
    {
        string path = NotebookFolder.SaveNote(_root, NoteWith(html), null);

        Assert.Equal(expected, Path.GetFileName(path));
    }

    // Japanese has no spaces, so the whole 53-character sentence is one "word". It is cut to
    // the 40-character limit instead of being dropped for "note".
    [Fact]
    public void A_first_word_longer_than_the_limit_is_cut()
    {
        const string sentence = "今日は海辺を散歩しながら波の音を聞いて心が静かになるのを感じたのでこのノートに書き留めておくことにしました";

        string path = NotebookFolder.SaveNote(_root, NoteWith($"<p>{sentence}</p>"), null);

        Assert.Equal("261104_" + sentence[..40] + ".html", Path.GetFileName(path));
    }

    // "q̃" is "q" plus a combining tilde (two UTF-16 units, no precomposed form). After the
    // "a", a cut at exactly 40 units would land between a "q" and its tilde, so the cut
    // moves back to the last whole character: "a" plus 19 "q̃", 39 units.
    [Fact]
    public void A_cut_never_separates_a_letter_from_its_mark()
    {
        string word = "a" + string.Concat(Enumerable.Repeat("q̃", 30));

        string path = NotebookFolder.SaveNote(_root, NoteWith($"<p>{word}</p>"), null);

        Assert.Equal("261104_a" + string.Concat(Enumerable.Repeat("q̃", 19)) + ".html", Path.GetFileName(path));
    }

    [Fact]
    public void A_name_clash_gets_a_number()
    {
        string first = NotebookFolder.SaveNote(_root, NoteWith("<p>same</p>"), null);
        string second = NotebookFolder.SaveNote(_root, NoteWith("<p>same</p>"), null);
        string third = NotebookFolder.SaveNote(_root, NoteWith("<p>same</p>"), null);

        Assert.Equal("261104_same.html", Path.GetFileName(first));
        Assert.Equal("261104_same_2.html", Path.GetFileName(second));
        Assert.Equal("261104_same_3.html", Path.GetFileName(third));
    }

    [Fact]
    public void Saving_again_keeps_the_path_even_when_the_text_changes()
    {
        NoteFile file = NoteWith("<p>first words</p>");
        string path = NotebookFolder.SaveNote(_root, file, null);

        NoteFile edited = file with { Note = file.Note.With(new Body("<p>completely different</p>")) };
        string again = NotebookFolder.SaveNote(_root, edited, path);

        Assert.Equal(path, again);
        Assert.Equal(edited, NoteCodec.Read(File.ReadAllText(Path.Combine(_root, path))));
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "notes"), "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("Morskie-Oko_2", "261104_Morskie-Oko_2.html")]
    [InlineData("  zażółć gęślą  ", "261104_zażółć_gęślą.html")]
    [InlineData("../../what: is/this?", "261104_what_is_this.html")]
    public void Renaming_keeps_the_date_and_the_folder(string name, string expected)
    {
        NoteFile file = NoteWith("<p>old</p>");
        string path = NotebookFolder.SaveNote(_root, file, null);

        string? renamed = NotebookFolder.RenameNote(_root, file.Note, path, name);

        Assert.Equal(P("notes", "2026", expected), renamed);
        Assert.Equal(renamed, NotebookFolder.Open(_root).Paths[file.Note.Id]);
    }

    [Fact]
    public void Renaming_never_overwrites_another_note()
    {
        NoteFile a = NoteWith("<p>a</p>");
        NoteFile b = NoteWith("<p>b</p>");
        string pathA = NotebookFolder.SaveNote(_root, a, null);
        NotebookFolder.SaveNote(_root, b, null);

        Assert.Null(NotebookFolder.RenameNote(_root, a.Note, pathA, "b"));
        Assert.Null(NotebookFolder.RenameNote(_root, a.Note, pathA, " / "));
        Assert.Equal(pathA, NotebookFolder.RenameNote(_root, a.Note, pathA, "a"));
        Assert.Equal(2, NotebookFolder.Open(_root).Notes.Count);
    }

    [Fact]
    public void Saved_notes_open_again_with_their_paths()
    {
        NoteFile a = NoteWith("<p>a</p>");
        NoteFile b = NoteWith("<p>b</p>");
        string pathA = NotebookFolder.SaveNote(_root, a, null);
        string pathB = NotebookFolder.SaveNote(_root, b, null);

        OpenedNotebook nb = NotebookFolder.Open(_root);

        Assert.Equal(a, nb.Notes[a.Note.Id]);
        Assert.Equal(b, nb.Notes[b.Note.Id]);
        Assert.Equal(pathA, nb.Paths[a.Note.Id]);
        Assert.Equal(pathB, nb.Paths[b.Note.Id]);
    }

    [Fact]
    public void A_leftover_temp_file_is_not_mistaken_for_a_note()
    {
        string path = NotebookFolder.SaveNote(_root, NoteWith("<p>kept</p>"), null);
        string dir = Path.GetDirectoryName(Path.Combine(_root, path))!;
        File.WriteAllText(Path.Combine(dir, ".261104_kept.html.0123abcd.tmp"), "half a no");

        OpenedNotebook nb = NotebookFolder.Open(_root);

        Assert.Single(nb.Notes);
        Assert.Empty(nb.Skipped);
    }
}

/* created at 2026-11-04, Wed, 10:57 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
