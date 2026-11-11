/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Common.Browser;

namespace Sanctuary.Forest.Scroll.Browser;

// The note page: its path and the window.On… callbacks it calls. The general browser parts
// are in common/browser.
public static class NotePage
{
    const string Page = "components/note/note.html";

    // Every window.On… the note UI calls (grep of ui/src), forwarded to Godot as JSON
    // {name, args}. Some belong to other pages (OnNewOccurence: Eris; OnTakeMeToSafety,
    // OnUserSettingsUpdated: settings) and move to those pages' lists once they exist.
    static readonly string[] PageCallbacks =
    [
        "OnClipboardImagePasted", "OnDeleteButtonPressed", "OnDuplicateThemeButtonPressed",
        "OnEditorToggleRequested", "OnFullscreenViewerClosed", "OnFullscreenViewRequested",
        "OnImageData", "OnLightboxStateChanged", "OnLinkPressed", "OnNewOccurence",
        "OnNoteContentUpdated", "OnOpenFileButtonPressed", "OnOpenImageFileBrowserClicked",
        "OnOpenMagicBoxButtonPressed", "OnOpenThemeFolderButtonPressed",
        "OnReloadCustomThemeButtonPressed", "OnRenameNoteRequested", "OnTakeMeToSafety",
        "OnThemeSelectButtonPressed", "OnTransparencyRectanglesChanged", "OnUIError",
        "OnUITextInputBlurred", "OnUITextInputFocused", "OnUserSettingsUpdated",
    ];

    // fragment: e.g. "#debug" (fills the note with lorem ipsum).
    public static string Url(string fragment = "") => UiPages.Url(Page, fragment);

    public static string PreloadScript() => UiPages.PreloadShim(PageCallbacks);
}

/* created at 2026-11-11, Wed, 06:45 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
