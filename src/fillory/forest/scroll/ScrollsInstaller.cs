/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Microsoft.Extensions.DependencyInjection;
using Sanctuary.Common.Injection;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Scroll;

// The scroll forest's installer, on its "scrolls" node in Fillory.tscn: the only place that
// knows how the forest's parts fit together. Nodes are registered, never looked up; plain
// classes get them through their constructors (docs: zenject_migration.md, recipe C).
public partial class ScrollsInstaller : Installer
{
    [Export]
    public ScrollKeeper? Keeper { get; set; }

    [Export]
    public ScrollPlanter? Planter { get; set; }

    protected override void Install(IServiceCollection services, IServiceProvider parent)
    {
        // Until a root Fillory installer provides it: then services.Import<IRzeka>(parent).
        services.AddSingleton(Ursprung.Rzeka);

        services.AddSingleton(Keeper ?? throw Missing(nameof(Keeper)));
        services.AddSingleton(Planter ?? throw Missing(nameof(Planter)));

        services.AddInitializable<ScrollPlanting>();
        services.AddInitializable<ScrollReplanting>();
    }

    InvalidOperationException Missing(string export) =>
        new($"ScrollsInstaller '{Name}': {export} isn't assigned in the inspector.");
}

/* created at 2026-11-23, Mon, 17:30 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
