/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Common.Browser;

namespace Sanctuary.Forest.Scroll;

// Godot → note page calls (see IWebMethod). Source had one file per method under
// scrolls/internal/core/webMethods/; they're one line each here, so they share a file. More
// arrive with the features that need them (SetNoteContent, themes, media, …).

// Turns the editor on or off.
public sealed record SetNoteEditable(bool NoteEditable) : IWebMethod;

// Replaces the note's content with this HTML (the Body element).
public sealed record SetNoteContent(string Content) : IWebMethod;

// Switches to a built-in theme (BuiltinThemes).
public sealed record SetNoteTheme(string Name) : IWebMethod;

// Shows or hides the note's button that opens the editor UI (scroll_editor forest).
public sealed record ToggleEditorButton(bool EditorToggle) : IWebMethod;

/* created at 2026-11-11, Wed, 07:23 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
