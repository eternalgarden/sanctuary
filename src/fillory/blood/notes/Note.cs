/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Blood.Notes;

public readonly record struct NoteId(Guid Value)
{
    public static NoteId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString("D");
}

// Everything placed in the world is a note. What kind of thing it is comes from its elements
// only. Plain data: change it with `with`, never in place.
public sealed record Note(NoteId Id, DateTimeOffset CreatedAt, ElementSet Elements)
{
    public static Note Create(DateTimeOffset now) => new(NoteId.New(), now, ElementSet.Empty);

    public T? Get<T>() where T : Element => Elements.Get<T>();

    public Note With(Element element) => this with { Elements = Elements.With(element) };
}

/* created at 2026-11-03, Tue, 11:51 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
