/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Notes;
using Sanctuary.Forest.Notebook;

namespace Sanctuary.Tests;

public sealed class NotebookFolderTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("sanctuary-notebook-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-04T08:25:00+01:00");

    string NewNotebook() => NotebookFolder.Create(Path.Combine(_root, "nb"), "Morskie Oko", Now).Root;

    static Note PutNote(string root, string relativePath, Note? note = null)
    {
        note ??= Note.Create(Now).With(new Body("<p>hello</p>"));
        string path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, NoteCodec.Write(new NoteFile(note)));
        return note;
    }

    [Fact]
    public void Creates_and_opens_an_empty_notebook()
    {
        OpenedNotebook nb = NotebookFolder.Create(Path.Combine(_root, "nb"), "  Morskie Oko ", Now);

        Assert.Equal(new NotebookInfo("Morskie Oko", Now), nb.Info);
        Assert.Empty(nb.Notes);
        Assert.True(Directory.Exists(Path.Combine(nb.Root, "notes")));
    }

    [Fact]
    public void Loads_notes_from_any_subfolder_and_remembers_their_paths()
    {
        string root = NewNotebook();
        Note a = PutNote(root, "notes/2023/231112_first.html");
        Note b = PutNote(root, "notes/2026/deeper/renamed by hand.html");

        OpenedNotebook nb = NotebookFolder.Open(root);

        Assert.Equal(a, nb.Notes[a.Id].Note);
        Assert.Equal(b, nb.Notes[b.Id].Note);
        Assert.Equal(Path.Combine("notes", "2023", "231112_first.html"), nb.Paths[a.Id]);
        Assert.Empty(nb.Skipped);
    }

    [Fact]
    public void A_broken_file_is_skipped_and_the_rest_still_load()
    {
        string root = NewNotebook();
        Note good = PutNote(root, "notes/2026/good.html");
        File.WriteAllText(Path.Combine(root, "notes/2026/broken.html"), "<html>just a page</html>");

        OpenedNotebook nb = NotebookFolder.Open(root);

        Assert.Single(nb.Notes);
        Assert.True(nb.Notes.ContainsKey(good.Id));
        Assert.Equal(
            new NoteProblem(Path.Combine("notes", "2026", "broken.html"), NoteProblemKind.NotANote, "No sanctuary-note block."),
            Assert.Single(nb.Skipped));
    }

    [Fact]
    public void A_copied_note_keeps_the_first_by_path_and_reports_the_copy()
    {
        string root = NewNotebook();
        Note note = PutNote(root, "notes/2026/a.html");
        PutNote(root, "notes/2026/b copy.html", note);
        string before = File.ReadAllText(Path.Combine(root, "notes/2026/b copy.html"));

        OpenedNotebook nb = NotebookFolder.Open(root);

        Assert.Equal(Path.Combine("notes", "2026", "a.html"), nb.Paths[note.Id]);
        Assert.Equal(NoteProblemKind.DuplicateId, Assert.Single(nb.Skipped).Kind);
        Assert.Equal(before, File.ReadAllText(Path.Combine(root, "notes/2026/b copy.html")));
    }

    [Fact]
    public void Note_warnings_are_reported_with_their_file()
    {
        string root = NewNotebook();
        File.WriteAllText(Path.Combine(root, "notes/odd.html"), """
            <script type="application/json" id="sanctuary-note">
            { "schema": 1, "id": "ece7a0db-463b-4436-b69f-f782039779e4", "createdAt": "2023-01-01T00:00:00Z",
              "elements": [ { "kind": "placement", "position": [1, 2] } ] }
            </script>
            """);

        OpenedNotebook nb = NotebookFolder.Open(root);

        Assert.Single(nb.Notes);
        NoteProblem warning = Assert.Single(nb.Warnings);
        Assert.Equal(Path.Combine("notes", "odd.html"), warning.Path);
        Assert.Equal(NoteProblemKind.ElementKeptAsUnknown, warning.Kind);
    }

    [Fact]
    public void Refuses_a_folder_that_is_not_a_notebook()
    {
        NotebookException e = Assert.Throws<NotebookException>(() => NotebookFolder.Open(_root));

        Assert.Equal(NotebookProblemKind.NotANotebook, e.Kind);
    }

    [Fact]
    public void Refuses_a_notebook_from_a_newer_version()
    {
        string root = NewNotebook();
        string marker = Path.Combine(root, NotebookFolder.MarkerFile);
        File.WriteAllText(marker, File.ReadAllText(marker).Replace("\"schema\": 1", "\"schema\": 99"));

        NotebookException e = Assert.Throws<NotebookException>(() => NotebookFolder.Open(root));

        Assert.Equal(NotebookProblemKind.NewerSchema, e.Kind);
    }

    [Fact]
    public void Refuses_an_unreadable_marker()
    {
        string root = NewNotebook();
        File.WriteAllText(Path.Combine(root, NotebookFolder.MarkerFile), "{ \"schema\": 1 ");

        NotebookException e = Assert.Throws<NotebookException>(() => NotebookFolder.Open(root));

        Assert.Equal(NotebookProblemKind.MarkerUnreadable, e.Kind);
    }

    [Fact]
    public void Create_refuses_a_blank_name()
    {
        NotebookException e = Assert.Throws<NotebookException>(
            () => NotebookFolder.Create(Path.Combine(_root, "nb"), "   ", Now));

        Assert.Equal(NotebookProblemKind.NameMissing, e.Kind);
    }

    [Fact]
    public void Create_refuses_a_folder_that_is_not_empty()
    {
        File.WriteAllText(Path.Combine(_root, "something.txt"), "mine");

        NotebookException e = Assert.Throws<NotebookException>(() => NotebookFolder.Create(_root, "nb", Now));

        Assert.Equal(NotebookProblemKind.FolderNotEmpty, e.Kind);
        Assert.False(File.Exists(Path.Combine(_root, NotebookFolder.MarkerFile)));
    }
}

/* created at 2026-11-04, Wed, 08:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
