/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;

namespace Sanctuary.Blood.Notes;

// Which notebook the game works in. Published once by the notebook forest; [HasState], so a
// forest that starts later still gets it. Carries no notes: a snapshot would go stale as
// notes change, so their current versions are asked for (PlacedNotesRequest).
[HasState]
public class NotebookOpened : Matter
{
    public string Name { get; }

    public NotebookOpened(string name) => Name = name;
}

/* created at 2026-11-12, Thu, 14:44 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
