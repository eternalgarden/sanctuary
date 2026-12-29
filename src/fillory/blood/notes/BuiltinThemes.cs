/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Blood.Notes;

// The themes that come with Sanctuary, by the ids the UI pages know them by
// (ui/src/components/common/themes/note/builtin-themes-enum.ts).
public static class BuiltinThemes
{
    public const string IlCovile = "IlCovile";
    public const string OfMiceAndRabbits = "OfMiceAndRabbits";

    public const string Default = OfMiceAndRabbits;

    public static bool Contains(string id) => id is IlCovile or OfMiceAndRabbits;

    // The theme to show for a note. One without a theme, or with one that isn't known here,
    // looks like the default; its ThemeRef is left alone, so the theme can come back.
    public static string Resolve(ThemeRef? theme) =>
        theme is not null && Contains(theme.Id) ? theme.Id : Default;
}

/* created at 2026-12-28, Mon, 23:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
