/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Text.Json.Serialization;

namespace Sanctuary.Blood.Startup;

// A line of detail under a startup step (a skipped note, a missing asset, …). The step's owner
// words it, since it knows its domain; the startup screen only shows it, coloured by level,
// without knowing which step it belongs to.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StepDetailLevel
{
    Info,
    Warning,
    Problem,
}

public record StepDetail(StepDetailLevel Level, string Text);

/* created at 2026-11-14, Sat, 12:53 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
