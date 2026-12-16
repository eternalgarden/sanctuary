/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Blood.Notes;

// One element per kind on a note. The kind string is what the file stores.
public abstract record Element
{
    public abstract string Kind { get; }
}

// Where the note stands in the world (Godot coordinates).
public sealed record Placement(Vector3 Position, Quaternion Rotation) : Element
{
    public const string KindName = "placement";
    public override string Kind => KindName;
}

// The editor's content. Stored as the file's <body>, not in the JSON block. An empty body and
// no body are the same thing.
public sealed record Body(string Html) : Element
{
    public const string KindName = "body";
    public override string Kind => KindName;
}

// Theme by id, resolved against built-in themes and the notebook's mods/themes/.
public sealed record ThemeRef(string Id) : Element
{
    public const string KindName = "theme";
    public override string Kind => KindName;
}

// A kind this version doesn't know (written by a newer version, or malformed). Kept as raw
// JSON so a save never drops it.
public sealed record UnknownElement : Element
{
    readonly string _kind;

    public UnknownElement(string kind, string rawJson)
    {
        _kind = kind;
        RawJson = rawJson;
    }

    public override string Kind => _kind;
    public string RawJson { get; }
}

/* created at 2026-11-03, Tue, 11:51 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
