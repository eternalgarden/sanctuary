/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace Sanctuary.Sandbox;

/// <summary>
/// Spike 5 for docs/sanctuary/migration_notes/scroll_rendering.md: the temporary workaround for
/// page → Godot messages. CefTexture2D has no ipc_message signal, but the Control-based
/// CefTexture does, so each note is a CefTexture inside its own SubViewport, and the
/// SubViewport's texture is the albedo of a 3D quad. Mouse input is ray-cast onto the quad and
/// pushed into the SubViewport at the hit pixel; keys are pushed while editing.
///
/// Page side: a preload script defines every window.On… callback the UI calls as a forwarder
/// to window.sendIpcMessage(JSON {name, args}), so ui/src stays untouched.
///
/// Answers: does the page reach Godot (ipc_message, console_message, load_*)? How long is a
/// round trip? Do clicks, typing, scrolling land where they should through the 3D mapping?
/// Can the viewport texture be read back for snapshots, and how fast? What does each extra
/// SubViewport cost per frame?
///
/// Mouse: hover/scroll over the note goes to the page; left click on it starts editing (keys go
/// to the page); click off it or Escape stops editing.
/// Keys (when not editing): P ping (ipc and eval routes) · E toggle editable · R readback bench ·
/// N add a passive note (cost) · D dump all ipc names seen.
/// Every line of output starts with 🧪 and also goes to user://spike/spike_subviewport.log.
/// </summary>
public partial class SubViewportCefSpike : Node3D
{
    [Export] public Vector2I NoteSize = new(800, 1280);
    [Export] public string UrlFragment = "#debug";
    [Export] public bool EditableOnLoad = true;
    [Export] public Camera3D? Camera;
    [Export] public Label? Hud;

    const string CefClass = "CefTexture";
    const string BuiltUi = "res://moon/browser/dist/";
    const int UiDevServerPort = 9001;
    const string NotePage = "components/note/note.html";
    static readonly Vector2 PlaneSize = new(0.625f, 1f);
    const float PlaneScale = 2.6f;

    // Every window.On… the UI calls (grep of ui/src), forwarded as JSON {name, args}.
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

    sealed class Note
    {
        public required int Index;
        public required SubViewport Viewport;
        public required Control Browser;
        public required MeshInstance3D Mesh;
        public bool Loaded;
    }

    readonly List<Note> _notes = [];
    Note? _main;
    string _url = "";
    bool _editing;
    bool _editable;
    Vector2? _hover;
    string _lastIpc = "—";
    readonly Dictionary<string, int> _ipcCounts = [];
    readonly Dictionary<string, ulong> _pingsSent = [];
    string _lastRtt = "—";
    string _lastReadback = "—";

    public override void _Ready()
    {
        OpenLogFile();
        _editable = EditableOnLoad;
        _url = ResolveUiRoot() + NotePage + UrlFragment;
        Log($"url: {_url}");
        if (!ClassDB.ClassExists(CefClass))
        {
            Log($"!! {CefClass} is not registered; is the godot_cef addon loaded?");
            return;
        }
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        _main = AddNote(new Vector3(0, 2.6f, 0), yawDegrees: 20f);
    }

    public override void _ExitTree()
    {
        _logFile?.Dispose();
        _logFile = null;
    }

    Note AddNote(Vector3 position, float yawDegrees)
    {
        int index = _notes.Count;

        SubViewport viewport = new()
        {
            Name = $"note_{index}_viewport",
            Size = NoteSize,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            // Input only arrives through PushInput, never from the window.
            HandleInputLocally = true,
        };
        AddChild(viewport);
        RenderingServer.ViewportSetMeasureRenderTime(viewport.GetViewportRid(), true);

        // Properties first: the addon creates the browser when the node enters the tree.
        Control browser = ClassDB.Instantiate(CefClass).AsGodotObject() as Control
            ?? throw new InvalidOperationException($"{CefClass} did not instantiate as a Control");
        browser.Name = $"note_{index}_browser";
        browser.Size = NoteSize;
        browser.FocusMode = Control.FocusModeEnum.All;
        browser.Set("enable_accelerated_osr", false);
        browser.Set("preload_script", PreloadScript());
        browser.Set("url", _url);
        viewport.AddChild(browser);
        browser.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        StandardMaterial3D material = new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = viewport.GetTexture(),
        };
        MeshInstance3D mesh = new()
        {
            Name = $"note_{index}",
            Mesh = new QuadMesh { Size = PlaneSize },
            MaterialOverride = material,
            Position = position,
            RotationDegrees = new Vector3(0, yawDegrees, 0),
            Scale = Vector3.One * PlaneScale,
        };
        AddChild(mesh);

        Note note = new() { Index = index, Viewport = viewport, Browser = browser, Mesh = mesh };
        ConnectSignals(note);
        _notes.Add(note);
        Log($"note {index}: added ({NoteSize.X}x{NoteSize.Y}, SubViewport + {CefClass})");
        return note;
    }

    void ConnectSignals(Note note)
    {
        Control b = note.Browser;
        string tag = $"note {note.Index}";
        b.Connect("ipc_message", Callable.From<string>(m => OnIpcMessage(note, m)));
        b.Connect("console_message", Callable.From<int, string, string, int>((level, message, source, line) =>
            Log($"{tag}: console[{level}] {Clip(message, 160)}  ({Path.GetFileName(source)}:{line})")));
        b.Connect("load_started", Callable.From<string>(url => Log($"{tag}: load_started {url}")));
        b.Connect("load_finished", Callable.From<string, int>((url, status) =>
        {
            Log($"{tag}: load_finished {status} {url}");
            note.Loaded = true;
            if (note == _main)
                ApplyEditable();
        }));
        b.Connect("load_error", Callable.From<string, int, string>((url, code, text) =>
            Log($"{tag}: !! load_error {code} {text} {url}")));
        b.Connect("render_process_terminated", Callable.From<int, string>((status, message) =>
            Log($"{tag}: !! render_process_terminated {status} {message}")));
    }

    void OnIpcMessage(Note note, string message)
    {
        string name = "?";
        string args = message;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(message);
            name = doc.RootElement.GetProperty("name").GetString() ?? "?";
            args = doc.RootElement.TryGetProperty("args", out JsonElement a) ? a.GetRawText() : "";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            name = "(not json)";
        }

        _ipcCounts[name] = _ipcCounts.GetValueOrDefault(name) + 1;
        _lastIpc = $"{name} {Clip(args, 60)}";

        if (name is "Pong" or "EvalPong" && _pingsSent.Remove(name, out ulong sentUsec))
        {
            _lastRtt = $"{name} {Ms(Time.GetTicksUsec() - sentUsec)}";
            Log($"note {note.Index}: {name} round trip {Ms(Time.GetTicksUsec() - sentUsec)}");
            return;
        }
        // Content updates fire per keystroke; log their size, not the html.
        Log(name == "OnNoteContentUpdated"
            ? $"note {note.Index}: ipc {name} ({args.Length} chars)"
            : $"note {note.Index}: ipc {name} {Clip(args, 120)}");
    }

    // ───────────────────────────── input

    public override void _Input(InputEvent e)
    {
        if (_main is null)
            return;

        switch (e)
        {
            case InputEventMouse mouse:
                HandleMouse(mouse);
                break;
            case InputEventKey key when _editing:
                if (key is { Pressed: true, Keycode: Key.Escape })
                    StopEditing("escape");
                else
                    _main.Viewport.PushInput(key, true);
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    void HandleMouse(InputEventMouse mouse)
    {
        bool hit = TryHitPixel(_main!, mouse.Position, out Vector2 pixel);
        _hover = hit ? pixel : null;

        bool leftPress = mouse is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left };
        bool release = mouse is InputEventMouseButton { Pressed: false };
        if (leftPress && !hit && _editing)
            StopEditing("clicked off");

        // Releases always go through (a drag-select may end off the note).
        if (!hit && !release)
            return;

        InputEventMouse copy = (InputEventMouse)mouse.Duplicate();
        copy.Position = pixel.Clamp(Vector2.Zero, NoteSize - Vector2.One);
        copy.GlobalPosition = copy.Position;
        _main!.Viewport.PushInput(copy, true);

        if (leftPress && hit && !_editing)
            StartEditing();
        GetViewport().SetInputAsHandled();
    }

    /// Ray from the camera through the screen point, intersected with the quad in its local
    /// space (plane z = 0), turned into a pixel of the note.
    bool TryHitPixel(Note note, Vector2 screen, out Vector2 pixel)
    {
        pixel = Vector2.Zero;
        Camera3D? camera = Camera ?? GetViewport().GetCamera3D();
        if (camera is null)
            return false;

        Transform3D toLocal = note.Mesh.GlobalTransform.AffineInverse();
        Vector3 origin = toLocal * camera.ProjectRayOrigin(screen);
        Vector3 direction = toLocal.Basis * camera.ProjectRayNormal(screen);
        if (Mathf.Abs(direction.Z) < 1e-6f)
            return false;
        float t = -origin.Z / direction.Z;
        if (t <= 0)
            return false;

        Vector3 p = origin + direction * t;
        float u = p.X / PlaneSize.X + 0.5f;
        float v = 0.5f - p.Y / PlaneSize.Y;
        pixel = new Vector2(u * NoteSize.X, v * NoteSize.Y);
        return u is >= 0 and <= 1 && v is >= 0 and <= 1;
    }

    void StartEditing()
    {
        _editing = true;
        _main!.Browser.GrabFocus();
        Log("editing: on (keys go to the page)");
    }

    void StopEditing(string why)
    {
        _editing = false;
        _main!.Browser.ReleaseFocus();
        Log($"editing: off ({why})");
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (_main is null || e is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.P: Ping(); break;
            case Key.E:
                _editable = !_editable;
                ApplyEditable();
                break;
            case Key.R: ReadbackBench(); break;
            case Key.N:
                int n = _notes.Count;
                AddNote(new Vector3(-3.2f + (n - 1) % 6 * 1.3f, 0.9f, -2.5f), yawDegrees: 0);
                break;
            case Key.D:
                Log("ipc names seen: " + string.Join(", ", _ipcCounts.Select(kv => $"{kv.Key}×{kv.Value}")));
                break;
        }
    }

    // ───────────────────────────── tests

    void Ping()
    {
        ulong now = Time.GetTicksUsec();
        // Route 1: Godot → page with send_ipc_message, page answers through the preload's onIpcMessage.
        _pingsSent["Pong"] = now;
        _main!.Browser.Call("send_ipc_message", $"ping:{now}");
        // Route 2: Godot → page with eval, page answers directly.
        _pingsSent["EvalPong"] = now;
        _main.Browser.Call("eval",
            $"window.sendIpcMessage(JSON.stringify({{ name: 'EvalPong', args: ['{now}'] }}))");
        Log("ping sent (ipc + eval)");
    }

    void ApplyEditable()
    {
        string flag = _editable ? "true" : "false";
        _main!.Browser.Call("eval",
            $"window.SetNoteEditable ? window.SetNoteEditable({{ noteEditable: {flag} }}) " +
            ": console.warn('[spike] SetNoteEditable missing')");
        Log($"editable: {flag}");
    }

    void ReadbackBench()
    {
        const int runs = 10;
        ViewportTexture texture = _main!.Viewport.GetTexture();
        Image? image = null;
        ulong start = Time.GetTicksUsec();
        for (int i = 0; i < runs; i++)
            image = texture.GetImage();
        double avg = (Time.GetTicksUsec() - start) / 1000.0 / runs;

        if (image is null || image.IsEmpty())
        {
            _lastReadback = "empty";
            Log("readback: !! empty image");
            return;
        }
        string dir = ProjectSettings.GlobalizePath("user://spike");
        string path = $"{dir}/subviewport_readback.png";
        image.SavePng(path);
        _lastReadback = $"{avg:F2} ms ({image.GetWidth()}x{image.GetHeight()} {image.GetFormat()})";
        Log($"readback: avg {avg:F2} ms over {runs}, {image.GetWidth()}x{image.GetHeight()} {image.GetFormat()} → {path}");
    }

    // ───────────────────────────── hud

    public override void _Process(double delta)
    {
        if (Hud is null)
            return;

        double mainGpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid());
        double subGpu = 0, subCpu = 0;
        foreach (Note note in _notes)
        {
            subGpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(note.Viewport.GetViewportRid());
            subCpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(note.Viewport.GetViewportRid());
        }

        string hover = _hover is { } h ? $"{h.X:F0}, {h.Y:F0}" : "off";
        Hud.Text =
            $"notes {_notes.Count} (loaded {_notes.Count(n => n.Loaded)}) · fps {Engine.GetFramesPerSecond():F0}\n" +
            $"gpu main {mainGpu:F2} ms · subviewports {subGpu:F2} ms gpu, {subCpu:F2} ms cpu\n" +
            $"editing {(_editing ? "ON (Esc to stop)" : "off")} · editable {_editable} · hover {hover}\n" +
            $"last ipc: {_lastIpc}\n" +
            $"round trip: {_lastRtt} · readback: {_lastReadback}\n" +
            "P ping · E editable · R readback · N add note · D ipc names";
    }

    // ───────────────────────────── page side

    static string PreloadScript()
    {
        string names = string.Join(", ", PageCallbacks.Select(n => $"'{n}'"));
        return $$"""
            (() => {
              const send = (name, args) => {
                const s = window.sendIpcMessage;
                if (typeof s !== 'function') { console.warn('[shim] sendIpcMessage missing, dropped ' + name); return; }
                let payload;
                try { payload = JSON.stringify({ name, args }); }
                catch (e) { payload = JSON.stringify({ name, args: ['(unserializable) ' + e] }); }
                s(payload);
              };
              for (const n of [{{names}}]) {
                if (typeof window[n] !== 'function') window[n] = (...args) => send(n, args);
              }
              window.onIpcMessage = (m) => {
                if (typeof m === 'string' && m.startsWith('ping:')) send('Pong', [m]);
                else console.log('[shim] ipc from godot: ' + m);
              };
              document.addEventListener('DOMContentLoaded', () => send('ShimDomReady', [location.href]));
            })();
            """;
    }

    // ───────────────────────────── helpers

    static string ResolveUiRoot()
    {
        if (OS.IsDebugBuild() && IsUiDevServerUp())
            return $"http://127.0.0.1:{UiDevServerPort}/";
        if (!Godot.FileAccess.FileExists(BuiltUi + NotePage))
            Log($"!! UI not built: {BuiltUi + NotePage} is missing (npm run build in ui/, or npm run dev)");
        return BuiltUi;
    }

    static bool IsUiDevServerUp()
    {
        using TcpClient client = new();
        try
        {
            return client.ConnectAsync(IPAddress.Loopback, UiDevServerPort).Wait(100);
        }
        catch (Exception e) when (e is AggregateException or SocketException)
        {
            return false;
        }
    }

    static string Clip(string s, int max) => s.Length > max ? s[..max] + "…" : s;

    static string Ms(ulong usec) => $"{usec / 1000.0:F1} ms";

    static StreamWriter? _logFile;

    static void OpenLogFile()
    {
        string dir = ProjectSettings.GlobalizePath("user://spike");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        _logFile = new StreamWriter($"{dir}/spike_subviewport.log", append: false) { AutoFlush = true };
    }

    static void Log(string message)
    {
        string line = $"🧪 {message}";
        Print(line);
        _logFile?.WriteLine($"{Time.GetTicksMsec() / 1000.0,8:F2}s {line}");
    }
}

/* created at 2026-11-03, Tue, 10:37 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
