/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Notes;
using Xunit;

namespace Sanctuary.Tests;

public class BuiltinThemesTests
{
    [Fact]
    public void KnownThemeIsKept() =>
        Assert.Equal(
            BuiltinThemes.IlCovile,
            BuiltinThemes.Resolve(new ThemeRef(BuiltinThemes.IlCovile))
        );

    [Fact]
    public void MissingOrUnknownThemeLooksLikeTheDefault()
    {
        Assert.Equal(BuiltinThemes.Default, BuiltinThemes.Resolve(null));
        Assert.Equal(BuiltinThemes.Default, BuiltinThemes.Resolve(new ThemeRef("midnight")));
    }
}

/* created at 2026-12-28, Mon, 23:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
