/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Text.Json;
using Sanctuary.Common.Browser;

namespace Sanctuary.Forest.ScrollEditor;

// The editor page (Source's "editor fairy"): its path, the window.On… callbacks it calls and
// the calls Godot makes into it.
public static class EditorPage
{
    const string Page = "components/editor-fairy/editor-fairy.html";

    static readonly string[] PageCallbacks =
    [
        "OnDeleteButtonPressed", "OnDuplicateThemeButtonPressed", "OnLinkPressed",
        "OnOpenFileButtonPressed", "OnOpenMagicBoxButtonPressed",
        "OnOpenThemeFolderButtonPressed", "OnReloadCustomThemeButtonPressed",
        "OnRenameNoteRequested", "OnThemeSelectButtonPressed",
        "OnTransparencyRectanglesChanged", "OnUIError", "OnUITextInputBlurred",
        "OnUITextInputFocused",
    ];

    public static string Url() => UiPages.Url(Page);

    public static string PreloadScript() => UiPages.PreloadShim(PageCallbacks);

    // OnTransparencyRectanglesChanged's argument: the page's boxes with a margin around them,
    // already scaled from CSS pixels to browser pixels.
    public static Rect2[] ReadRects(PageMessage message)
    {
        if (message.Args.ValueKind != JsonValueKind.Array || message.Args.GetArrayLength() == 0)
            return [];
        JsonElement rects = message.Args[0];
        if (rects.ValueKind != JsonValueKind.Array)
            return [];
        return
        [
            .. rects
                .EnumerateArray()
                .Select(r => new Rect2(
                    r.GetProperty("left").GetSingle(),
                    r.GetProperty("top").GetSingle(),
                    r.GetProperty("width").GetSingle(),
                    r.GetProperty("height").GetSingle()
                )),
        ];
    }
}

// The note's edges in percent of the page, from its top left. The panels fill what's left of
// the page on both sides of it.
public sealed record SetEditorPositioning(float Left, float Top, float Right, float Bottom)
    : IWebMethod;

// FileName without .html, null for a note never saved. CreationDate in Unix seconds.
public sealed record SetBasicNoteInfo(string? FileName, long CreationDate) : IWebMethod;

// The answer to OnRenameNoteRequested. NewFileName without .html.
public sealed record SetNoteRenameResult(bool Success, string? NewFileName, string? Error)
    : IWebMethod;

// Which theme the picker shows as the note's.
public sealed record SetSelectedNoteTheme(string Name, bool IsCustom) : IWebMethod;

/* created at 2026-12-28, Mon, 21:04 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
