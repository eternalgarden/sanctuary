/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Collections.Immutable;

namespace Sanctuary.Blood.Notes;

// What was wrong with the notebook's files when it opened: notes that were skipped, and notes
// that loaded with something off. Published once by the notebook forest, empty when all is
// well; [HasState], so whoever shows it (the startup screen, later a notebook view) gets it
// whenever it starts.
[HasState]
public class NotebookProblems : Matter
{
    public ImmutableArray<NoteProblem> Skipped { get; }
    public ImmutableArray<NoteProblem> Warnings { get; }

    public bool Any => Skipped.Length > 0 || Warnings.Length > 0;

    public NotebookProblems(ImmutableArray<NoteProblem> skipped, ImmutableArray<NoteProblem> warnings)
    {
        Skipped = skipped;
        Warnings = warnings;
    }
}

/* created at 2026-11-14, Sat, 12:33 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
