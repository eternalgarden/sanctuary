
/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Collections.Immutable;

namespace Sanctuary.Blood.Startup;

public class StartupStepReached(
    StartupStep startupStep,
    bool wasSuccessful,
    string? reason = null,
    ImmutableArray<StepDetail> details = default
    ) : Matter
{
    public StartupStep StartupStep { get; } = startupStep;
    public bool WasSuccessful { get; } = wasSuccessful;
    public string? Reason { get; } = reason;

    // Lines shown under the step, worded by whoever reached it. Empty when there's nothing.
    public ImmutableArray<StepDetail> Details { get; } = details.IsDefault ? [] : details;
}

/* created at 2026-08-15, Sat, 09:48 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
