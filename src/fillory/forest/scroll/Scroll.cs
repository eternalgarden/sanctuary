/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Reactive.Subjects;
using Sanctuary.Blood.Input;
using Sanctuary.Blood.Interaction;
using Sanctuary.Blood.Notes;
using Sanctuary.Blood.Scrolls;
using Sanctuary.Common.Browser;
using Sanctuary.Common.Extensions;
using Sanctuary.Common.Framing;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Scroll;

// One scroll in the world (the root of scroll_plane.tscn): a note shown in its own browser.
// ScrollKeeper calls BeginEditing when the player uses it; Escape or a click off it ends
// editing. While editing, every change the page reports updates its Note and is published as
// NoteChanged; nothing saves it yet.
public partial class Scroll : Node3D
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // How much of the screen the note fills when framed. The browser is built for exactly
    // that size (pixel-perfect), and the camera frames it to match.
    [Export]
    public ScrollDisplaySettings DisplaySettings { get; set; } = new();

    // The note as it is now: set by ScrollKeeper before the scroll enters the tree, then
    // replaced (never changed in place) on every edit.
    public Note Note { get; set; } = Note.Create(DateTimeOffset.Now);

    public NoteId NoteId => Note.Id;

    // Strands, not a Pluck per edit: listeners keep mana while the scroll exists.
    readonly Subject<ScrollEditingStarted> _started = new();
    readonly Subject<ScrollEditingEnded> _ended = new();
    readonly Subject<NoteChanged> _changed = new();
    readonly Subject<ScrollEditorToggleRequested> _editorToggled = new();

    MeshInstance3D? _mesh;
    IBrowser? _browser;

    // Everything an editing session holds (the Scrolls lease, the mode Weave). Null when idle;
    // disposing it releases the lease.
    CollectibleDisposable? _editing;
    InputMode _mode = InputMode.Disabled;

    public override void _Ready()
    {
        SetProcessInput(false);
        Q += rzeka.Strand(this, _started.AsObservable());
        Q += rzeka.Strand(this, _ended.AsObservable());
        Q += rzeka.Strand(this, _changed.AsObservable());
        Q += rzeka.Strand(this, _editorToggled.AsObservable());

        _mesh = this.GetAllNodesOfType<MeshInstance3D>().FirstOrDefault();
        if (_mesh is null)
        {
            PushError($"Scroll '{Name}' has no mesh to show the note on.");
            return;
        }

        // Built once at the window's current height; resizing the window later makes it
        // slightly off pixel-perfect until the scroll is rebuilt.
        Vector2I size = ScrollFramingSolver.SolveCefSize(
            Frame(),
            (int)GetViewport().GetVisibleRect().Size.Y
        );
        SubViewportBrowser? browser = SubViewportBrowser.Create(
            size,
            NotePage.Url(),
            NotePage.PreloadScript()
        );
        if (browser is null)
            return;
        AddChild(browser);

        // The scene's material is a shared .tres, so setting its texture would put this
        // browser on every scroll. Each scroll gets its own copy instead.
        StandardMaterial3D material =
            _mesh.GetActiveMaterial(0)?.Duplicate() as StandardMaterial3D
            ?? new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        material.AlbedoTexture = browser.Texture;
        // Themes often fade their background out towards the edges, so the page's alpha is
        // blended rather than cut. Alpha-blended surfaces don't cast shadows.
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        _mesh.SetSurfaceOverrideMaterial(0, material);

        browser.LoadFinished += (url, status) => OnLoaded(url, status);
        browser.LoadError += (url, code, text) => Log($"!! load error {code} {text} {url}");
        browser.Crashed += (status, message) => Log($"!! browser crashed {status} {message}");
        browser.Console += (level, message) => Log($"console[{level}] {Clip(message, 160)}");
        browser.Message += OnPageMessage;
        _browser = browser;
    }

    public override void _ExitTree()
    {
        _editing?.Dispose();
        Q.Dispose();
        _started.Dispose();
        _ended.Dispose();
        _changed.Dispose();
        _editorToggled.Dispose();
    }

    // ───────────────────────────── the note and the page

    void OnLoaded(string url, int status)
    {
        Log($"loaded {status} {url}");
        ShowTheme();
        // A note without a Body (new, or only placed) starts empty.
        _browser?.Call(new SetNoteContent(Note.Get<Body>()?.Html ?? ""));
    }

    void OnPageMessage(string json)
    {
        if (!PageMessage.TryParse(json, out PageMessage message))
        {
            Log($"!! unreadable page message {Clip(json, 80)}");
            return;
        }

        switch (message.Name)
        {
            case "OnNoteContentUpdated":
                // Only while editing: the page also reports content Godot itself just set.
                if (_editing is not null && message.StringArg(0) is { } html)
                    OnContentEdited(html);
                break;

            case "OnEditorToggleRequested":
                if (_editing is not null)
                    _editorToggled.OnNext(new ScrollEditorToggleRequested(NoteId));
                break;

            // The rest arrive with the features that need them.
            default:
                Log($"page: {message.Name} (not handled yet)");
                break;
        }
    }

    void ShowTheme() =>
        _browser?.Call(new SetNoteTheme(BuiltinThemes.Resolve(Note.Get<ThemeRef>())));

    void OnThemePicked(ScrollThemePicked picked)
    {
        if (Note.Get<ThemeRef>() == picked.Theme)
            return;
        Note = Note.With(picked.Theme);
        ShowTheme();
        _changed.OnNext(new NoteChanged(Note).WithCircumstances(picked));
    }

    void OnContentEdited(string html)
    {
        if (Note.Get<Body>()?.Html == html)
            return;
        Note = Note.With(new Body(html));
        _changed.OnNext(new NoteChanged(Note));
    }

    // ───────────────────────────── editing

    public void BeginEditing(Interacted because)
    {
        if (_editing is not null || _browser is null)
            return;

        // The lease is taken first, so the mode Weave below starts out seeing Scrolls (the
        // whole chain runs synchronously). Stamped with the use that caused it.
        CollectibleDisposable editing = new();
        InputModeRequested request = new(InputMode.Scrolls);
        editing += rzeka.Lease(this, request, () => new InputModeReleased(request.LeaseId), because);
        editing += rzeka.Weave<InputModeState>(
            this,
            states =>
                states.Subscribe(
                    onNext: s => _mode = s.Current,
                    onError: err => rzeka.Whisper(err)
                )
        );
        editing += rzeka.Weave<ScrollThemePicked>(
            this,
            picks =>
                picks
                    .Where(p => p.NoteId == NoteId)
                    .Subscribe(onNext: OnThemePicked, onError: err => rzeka.Whisper(err))
        );
        _editing = editing;

        _browser.SetFocused(true);
        _browser.Call(new SetNoteEditable(true));
        _browser.Call(new ToggleEditorButton(true));
        SetProcessInput(true);

        Log("editing");
        _started.OnNext(new ScrollEditingStarted(NoteId, Frame()).WithCircumstances(because));
    }

    void EndEditing(string why)
    {
        if (_editing is null)
            return;

        SetProcessInput(false);
        _browser?.Call(new SetNoteEditable(false));
        _browser?.Call(new ToggleEditorButton(false));
        _browser?.SetFocused(false);
        _editing.Dispose();
        _editing = null;

        Log($"editing ended ({why})");
        _ended.OnNext(new ScrollEditingEnded(NoteId));
    }

    // ───────────────────────────── input while editing

    // _Input, not _UnhandledInput: while editing, the scroll gets every event first. Each one
    // it acts on is marked handled at once, because ending editing changes the mode during
    // this same event and the next listener would otherwise see Freewalk (input_module.md).
    //
    // TODO: the page's clipboard (Chromium's own, in-memory, it runs headless) and the
    // system's (Godot's DisplayServer) are entirely separate, so copy/paste only works
    // within the page. Bridging them means syncing both directions; doing only one would
    // break in-page copy/paste. Leads, unverified:
    // - page -> system: on Ctrl+C/X, eval `window.sendIpcMessage(getSelection().toString())`
    //   and ClipboardSet from the CefTexture2D `ipc_message` signal. Top-level eval can't
    //   see a selection inside a cross-origin iframe, so that likely needs a preload
    //   script hooking `copy` in every frame.
    // - system -> page: once the above keeps the system clipboard current, Ctrl+V can
    //   always paste it via CefTexture2D `ime_commit_text` (presumably CEF's
    //   ImeCommitText, which types into the focused field of any frame).
    public override void _Input(InputEvent @event)
    {
        // A higher lease (a menu, the console) can take over without editing ending.
        if (_mode != InputMode.Scrolls || _browser is null)
            return;

        switch (@event)
        {
            // Escape is never forwarded to the page: it's how you leave.
            case InputEventKey { Pressed: true, Keycode: Key.Escape }:
                GetViewport().SetInputAsHandled();
                EndEditing("escape");
                break;

            case InputEventKey key:
                GetViewport().SetInputAsHandled();
                _browser.ForwardInput(key);
                break;

            case InputEventMouse mouse:
                ForwardMouse(mouse, _browser);
                break;
        }
    }

    void ForwardMouse(InputEventMouse mouse, IBrowser browser)
    {
        bool hit = TryMapToPixel(mouse.Position, browser.Size, out Vector2 pixel);

        if (!hit && mouse is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            GetViewport().SetInputAsHandled();
            EndEditing("clicked off");
            return;
        }

        // Releases always go through, so a drag-select can end off the scroll.
        if (!hit && mouse is not InputEventMouseButton { Pressed: false })
            return;

        InputEventMouse copy = (InputEventMouse)mouse.Duplicate();
        copy.Position = pixel.Clamp(Vector2.Zero, (Vector2)browser.Size - Vector2.One);
        copy.GlobalPosition = copy.Position;
        GetViewport().SetInputAsHandled();
        browser.ForwardInput(copy);
    }

    // The ray from the camera through the screen point, met with the note's plane in the
    // mesh's own space (the plane is local XY, at the middle of the thin Z axis), then turned
    // into a browser pixel: top-left is (0, 0). Works from any angle, not only front-on.
    bool TryMapToPixel(Vector2 screen, Vector2I size, out Vector2 pixel)
    {
        pixel = Vector2.Zero;
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera is null || _mesh is null)
            return false;

        Transform3D toLocal = _mesh.GlobalTransform.AffineInverse();
        Vector3 origin = toLocal * camera.ProjectRayOrigin(screen);
        Vector3 direction = toLocal.Basis * camera.ProjectRayNormal(screen);
        Aabb box = _mesh.GetAabb();
        float planeZ = box.Position.Z + box.Size.Z / 2;

        if (Mathf.Abs(direction.Z) < 1e-6f)
            return false;
        float t = (planeZ - origin.Z) / direction.Z;
        if (t <= 0)
            return false;

        Vector3 p = origin + direction * t;
        float u = (p.X - box.Position.X) / box.Size.X;
        float v = (box.End.Y - p.Y) / box.Size.Y;
        pixel = new Vector2(u * size.X, v * size.Y);
        return u is >= 0 and <= 1 && v is >= 0 and <= 1;
    }

    // ───────────────────────────── helpers

    ScrollFrame Frame() => ScrollFrame.Of(_mesh!, DisplaySettings.FillFraction);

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
