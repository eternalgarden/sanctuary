/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Notes;
using Sanctuary.Forest.Notebook;

namespace Sanctuary.Tests;

public class NoteCodecTests
{
    static Note FullNote() => new(
        new NoteId(Guid.Parse("ece7a0db-463b-4436-b69f-f782039779e4")),
        DateTimeOffset.Parse("2023-11-12T21:41:32.8515301+01:00"),
        ElementSet.Of(
            new Placement(new Vector3(-8.4f, 0.68f, -2.47f), new Quaternion(0f, -0.63f, 0f, 0.77f)),
            new ThemeRef("midnight"),
            new Body("<p>Zażółć gęślą jaźń 🌊 &amp; <strong>more</strong></p>")));

    [Fact]
    public void Round_trips_a_full_note()
    {
        NoteFile file = new(FullNote());

        NoteFile read = NoteCodec.Read(NoteCodec.Write(file), out IReadOnlyList<NoteProblem> warnings);

        Assert.Equal(file, read);
        Assert.Empty(warnings);
    }

    [Fact]
    public void Writing_is_stable()
    {
        string once = NoteCodec.Write(new NoteFile(FullNote()));
        string twice = NoteCodec.Write(NoteCodec.Read(once));

        Assert.Equal(once, twice);
    }

    [Fact]
    public void Empty_note_round_trips_without_a_body()
    {
        Note note = Note.Create(DateTimeOffset.UnixEpoch);

        NoteFile read = NoteCodec.Read(NoteCodec.Write(new NoteFile(note)));

        Assert.Equal(note, read.Note);
        Assert.Null(read.Note.Get<Body>());
    }

    [Fact]
    public void Keeps_unknown_elements_and_fields_through_a_save()
    {
        string html = NoteCodec.Write(new NoteFile(FullNote()))
            .Replace("\"elements\": [", "\"futureField\": { \"a\": 1 },\n  \"elements\": [\n    { \"kind\": \"tags\", \"values\": [\"sea\"] },");

        NoteFile read = NoteCodec.Read(html);
        string saved = NoteCodec.Write(read);
        NoteFile reread = NoteCodec.Read(saved);

        Assert.IsType<UnknownElement>(Assert.Single(reread.Note.Elements, e => e.Kind == "tags"));
        Assert.Contains("\"futureField\"", saved);
        Assert.Contains("\"sea\"", saved);
        Assert.Equal(read, reread);
    }

    [Fact]
    public void A_value_cannot_close_the_script_block()
    {
        Note note = FullNote().With(new ThemeRef("</script><b>x</b>"));

        NoteFile read = NoteCodec.Read(NoteCodec.Write(new NoteFile(note)));

        Assert.Equal("</script><b>x</b>", read.Note.Get<ThemeRef>()!.Id);
    }

    [Fact]
    public void Malformed_known_element_is_kept_as_unknown_and_reported()
    {
        const string html = """
            <script type="application/json" id="sanctuary-note">
            { "schema": 1, "id": "ece7a0db-463b-4436-b69f-f782039779e4", "createdAt": "2023-01-01T00:00:00Z",
              "elements": [ { "kind": "placement", "position": [1, 2] } ] }
            </script>
            <body><p>still here</p></body>
            """;

        NoteFile read = NoteCodec.Read(html, out IReadOnlyList<NoteProblem> warnings);

        Assert.IsType<UnknownElement>(read.Note.Elements.Single(e => e.Kind == "placement"));
        Assert.Equal("<p>still here</p>", read.Note.Get<Body>()!.Html);
        Assert.Equal(NoteProblemKind.ElementKeptAsUnknown, Assert.Single(warnings).Kind);
        Assert.Contains("[1,2]", NoteCodec.Write(read).Replace(" ", "").Replace("\n", ""));
    }

    [Theory]
    [InlineData("<html><body>no block</body></html>", NoteProblemKind.NotANote)]
    [InlineData("<script type=\"application/json\" id=\"sanctuary-note\">{ \"schema\": 2 }</script>", NoteProblemKind.NewerSchema)]
    [InlineData("<script type=\"application/json\" id=\"sanctuary-note\">{ \"schema\": 0 }</script>", NoteProblemKind.NeedsMigration)]
    [InlineData("<script type=\"application/json\" id=\"sanctuary-note\">{ \"schema\": 1 }</script>", NoteProblemKind.Malformed)]
    [InlineData("<script type=\"application/json\" id=\"sanctuary-note\">not json</script>", NoteProblemKind.Malformed)]
    [InlineData("<script type=\"application/json\" id=\"sanctuary-note\">{ \"schema\": 1, \"id\": \"nope\", \"createdAt\": \"2023-01-01T00:00:00Z\" }</script>", NoteProblemKind.Malformed)]
    public void Rejects_files_that_are_not_notes(string html, NoteProblemKind expected)
    {
        NoteFormatException e = Assert.Throws<NoteFormatException>(() => NoteCodec.Read(html));

        Assert.Equal(expected, e.Kind);
    }
}

/* created at 2026-11-03, Tue, 11:51 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
