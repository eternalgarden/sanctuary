/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Common.Browser;
using Sanctuary.Common.Extensions;
using Sanctuary.Common.Reactive;
using Sanctuary.Forest.Scroll.Browser;

namespace Sanctuary.Forest.Scroll;

// One scroll in the world (the root of scroll_plane.tscn). For now it shows a debug note in
// its own browser; editing, the note itself and saving come in the next steps.
public partial class Scroll : Node3D
{
    static IRzeka rzeka => Ursprung.Rzeka;

    // Not pixel-perfect yet: that size comes from ScrollFramingSolver.SolveCefSize, which
    // lives in the camera forest and has to move to common before a scroll can use it.
    [Export]
    public Vector2I BrowserSize { get; set; } = new(800, 1280);

    // Fills the note with lorem ipsum, since no note data is sent yet.
    const string DebugFragment = "#debug";

    IBrowser? _browser;

    public override void _Ready()
    {
        MeshInstance3D? mesh = this.GetAllNodesOfType<MeshInstance3D>().FirstOrDefault();
        if (mesh is null)
        {
            PushError($"Scroll '{Name}' has no mesh to show the note on.");
            return;
        }

        SubViewportBrowser? browser = SubViewportBrowser.Create(
            BrowserSize,
            NotePage.Url(DebugFragment),
            NotePage.PreloadScript()
        );
        if (browser is null)
            return;
        AddChild(browser);

        // The scene's material is a shared .tres, so setting its texture would put this
        // browser on every scroll. Each scroll gets its own copy instead.
        StandardMaterial3D material =
            mesh.GetActiveMaterial(0)?.Duplicate() as StandardMaterial3D
            ?? new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        material.AlbedoTexture = browser.Texture;
        mesh.SetSurfaceOverrideMaterial(0, material);

        browser.LoadFinished += (url, status) => Log($"loaded {status} {url}");
        browser.LoadError += (url, code, text) => Log($"!! load error {code} {text} {url}");
        browser.Crashed += (status, message) => Log($"!! browser crashed {status} {message}");
        browser.Console += (level, message) => Log($"console[{level}] {Clip(message, 160)}");
        browser.Message += message => Log($"message {Clip(message, 80)}");
        _browser = browser;
    }

    void Log(string message)
    {
        rzeka.Whisper($"scroll {Name}: {message}");
        if (OS.IsDebugBuild())
            Print($"[scroll {Name}] {message}");
    }

    static string Clip(string s, int max) => s.Length > max ? s[..max] + "…" : s;
}

/* created at 2026-11-11, Wed, 06:45 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
