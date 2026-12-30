/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Reactive.Subjects;
using Sanctuary.Blood.Input;
using Sanctuary.Blood.Notes;
using Sanctuary.Blood.Scrolls;
using Sanctuary.Blood.Startup;
using Sanctuary.Common.Browser;
using Sanctuary.Common.Framing;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.ScrollEditor;

// The editor UI on both sides of the note being edited (note details, themes, …): one
// screen-sized browser over the world, opened and closed by the button on the note.
//
// Its node has to come after "scrolls" in Fillory.tscn: Godot gives _Input to later nodes
// first, so the editor takes what lands on its panels before the scroll would see a click
// off the note and end editing.
public partial class ScrollEditor : CanvasLayer
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // A Strand: listeners keep mana while the editor exists.
    readonly Subject<ScrollThemePicked> _themePicked = new();
    readonly Subject<NoteFileShowRequested> _fileShown = new();

    // Not published itself: each one becomes an Ask.
    readonly Subject<RenameNoteRequest> _renames = new();

    TextureRect _view = null!;
    SubViewportBrowser? _browser;
    bool _loaded;

    // The scroll being edited, null when none is.
    ScrollEditingStarted? _edited;
    NoteDetailsResponse? _details;

    InputMode _mode = InputMode.Disabled;

    // Where the mouse is the page's, in browser pixels: its boxes and a margin around them.
    // The rest lets the mouse through.
    Rect2[] _panels = [];

    // The left button went down on a panel: the mouse is the page's until it's released.
    bool _dragging;

    // One of the page's text fields has focus, so keys go there instead of to the note.
    bool _typing;

    public override void _Ready()
    {
        _view = new TextureRect
        {
            Name = "view",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        };
        AddChild(_view);
        _view.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        GetViewport().SizeChanged += PositionPanels;

        Q += rzeka.Strand(this, _themePicked.AsObservable());
        Q += rzeka.Strand(this, _fileShown.AsObservable());

        Q += _renames
            .SelectMany(r => rzeka.Ask<RenameNoteRequest, RenameNoteResponse>(this, r))
            .Subscribe(onNext: ShowRenamed, onError: err => rzeka.Whisper(err));

        // Loaded ahead of the first edit, but after startup has done its heavy work.
        Q += rzeka.Weave<FilloryReady>(
            this,
            ready =>
                ready.Take(1).Subscribe(onNext: _ => Build(), onError: err => rzeka.Whisper(err))
        );

        Q += rzeka.Weave<InputModeState>(
            this,
            states =>
                states.Subscribe(
                    onNext: s => _mode = s.Current,
                    onError: err => rzeka.Whisper(err)
                )
        );

        Q += rzeka.Weave<ScrollEditingStarted>(
            this,
            started =>
                started
                    .Do(Begin)
                    .SelectMany(s =>
                        rzeka.Ask<NoteDetailsRequest, NoteDetailsResponse>(
                            this,
                            new NoteDetailsRequest(s.NoteId).WithCircumstances(s)
                        )
                    )
                    .Subscribe(onNext: ShowDetails, onError: err => rzeka.Whisper(err))
        );

        Q += rzeka.Weave<ScrollEditingEnded>(
            this,
            ended => ended.Subscribe(onNext: _ => End(), onError: err => rzeka.Whisper(err))
        );

        Q += rzeka.Weave<ScrollEditorToggleRequested>(
            this,
            toggles =>
                toggles
                    .Where(t => t.NoteId == _edited?.NoteId)
                    .Subscribe(
                        onNext: _ => SetOpen(!_view.Visible),
                        onError: err => rzeka.Whisper(err)
                    )
        );
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= PositionPanels;
        Q.Dispose();
        _themePicked.Dispose();
        _fileShown.Dispose();
        _renames.Dispose();
    }

    void Build()
    {
        // Never resized (that crashes CEF): after a window resize the view is stretched.
        _browser = SubViewportBrowser.Create(
            (Vector2I)GetViewport().GetVisibleRect().Size,
            EditorPage.Url(),
            EditorPage.PreloadScript()
        );
        if (_browser is null)
            return;

        _browser.LoadFinished += (url, status) => OnLoaded(url, status);
        _browser.LoadError += (url, code, text) => Log($"!! load error {code} {text} {url}");
        _browser.Crashed += (status, message) => Log($"!! browser crashed {status} {message}");
        _browser.Console += (level, message) => Log($"console[{level}] {message}");
        _browser.Message += OnPageMessage;
        CallDeferred(Node.MethodName.AddChild, _browser);
        _view.Texture = _browser.Texture;
    }

    void OnLoaded(string url, int status)
    {
        Log($"loaded {status} {url}");
        _loaded = true;
        // Calls before this are lost, so a scroll already being edited is shown now.
        PositionPanels();
        if (_details is not null)
            ShowDetails(_details);
    }

    // ───────────────────────────── following the edited scroll

    void Begin(ScrollEditingStarted started)
    {
        _edited = started;
        _details = null;
        PositionPanels();
    }

    void End()
    {
        SetOpen(false);
        _edited = null;
        _details = null;
    }

    void SetOpen(bool open)
    {
        _view.Visible = open;
        _dragging = false;
        if (!open)
            StopTyping();
    }

    // Puts the panels against the note's edges. Doesn't wait for the camera: where the note
    // will be is known from its frame.
    void PositionPanels()
    {
        if (_edited is null || !_loaded)
            return;

        Rect2 note = ScrollFramingSolver.SolveScreenRect(
            _edited.Frame,
            GetViewport().GetVisibleRect().Size
        );
        Vector2 topLeft = note.Position.Clamp(Vector2.Zero, Vector2.One) * 100;
        Vector2 bottomRight = note.End.Clamp(Vector2.Zero, Vector2.One) * 100;
        _browser!.Call(
            new SetEditorPositioning(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y)
        );
    }

    void ShowDetails(NoteDetailsResponse details)
    {
        if (!details.WasSuccessful)
        {
            Log($"!! the notebook doesn't know note {details.Request.NoteId}");
            return;
        }

        _details = details;
        if (!_loaded)
            return;
        _browser!.Call(
            new SetBasicNoteInfo(details.FileName, details.CreatedAt.ToUnixTimeSeconds())
        );
        _browser!.Call(new SetSelectedNoteTheme(BuiltinThemes.Resolve(details.Theme), false));
    }

    void OnPageMessage(string json)
    {
        if (!PageMessage.TryParse(json, out PageMessage message))
        {
            Log("!! unreadable page message");
            return;
        }

        switch (message.Name)
        {
            case "OnTransparencyRectanglesChanged":
                _panels = EditorPage.ReadRects(message);
                break;
            case "OnUITextInputFocused":
                _typing = _view.Visible;
                break;
            case "OnUITextInputBlurred":
                _typing = false;
                break;

            case "OnThemeSelectButtonPressed":
                if (_edited is not null && message.StringArg(0) is { } theme)
                    PickTheme(theme);
                break;

            case "OnRenameNoteRequested":
                if (_edited is not null && message.StringArg(0) is { } name)
                    _renames.OnNext(new RenameNoteRequest(_edited.NoteId, name));
                break;
            case "OnOpenFileButtonPressed":
                if (_edited is not null)
                    _fileShown.OnNext(new NoteFileShowRequested(_edited.NoteId));
                break;

            // Custom themes and deleting come next.
            default:
                Log($"page: {message.Name} (not handled yet)");
                break;
        }
    }

    void PickTheme(string id)
    {
        if (BuiltinThemes.Contains(id))
            _themePicked.OnNext(new ScrollThemePicked(_edited!.NoteId, new ThemeRef(id)));
        else
            Log($"!! '{id}' isn't a built-in theme");
    }

    void ShowRenamed(RenameNoteResponse response)
    {
        if (response.Request.NoteId == _edited?.NoteId)
            _browser?.Call(
                new SetNoteRenameResult(response.WasSuccessful, response.FileName, response.Error)
            );
    }

    // ───────────────────────────── input while open

    // Marks handled only what's the editor's; the rest carries on to the scroll.
    public override void _Input(InputEvent @event)
    {
        if (!_view.Visible || _mode != InputMode.Scrolls || _browser is null)
            return;

        switch (@event)
        {
            // Escape always goes to the scroll, which ends editing.
            case InputEventKey { Keycode: not Key.Escape } key when _typing:
                GetViewport().SetInputAsHandled();
                _browser.ForwardInput(key);
                break;

            case InputEventMouse mouse:
                ForwardMouse(mouse, _browser);
                break;
        }
    }

    void ForwardMouse(InputEventMouse mouse, SubViewportBrowser browser)
    {
        Vector2 pixel = mouse.Position / GetViewport().GetVisibleRect().Size * browser.Size;
        InputEventMouseButton? left = mouse is InputEventMouseButton
        {
            ButtonIndex: MouseButton.Left,
        } b
            ? b
            : null;

        if (!_dragging)
        {
            if (!_panels.Any(p => p.HasPoint(pixel)))
            {
                if (mouse is InputEventMouseButton { Pressed: true })
                    StopTyping();
                return;
            }
            // Pressed on the note, released over a panel: the note needs that release.
            if (left is { Pressed: false })
                return;
        }

        if (left is not null)
        {
            _dragging = left.Pressed;
            if (left.Pressed)
                browser.SetFocused(true);
        }

        InputEventMouse copy = (InputEventMouse)mouse.Duplicate();
        copy.Position = pixel;
        copy.GlobalPosition = pixel;
        GetViewport().SetInputAsHandled();
        browser.ForwardInput(copy);
    }

    void StopTyping()
    {
        _typing = false;
        _browser?.SetFocused(false);
    }

    void Log(string message)
    {
        rzeka.Whisper($"scroll editor: {message}");
        if (OS.IsDebugBuild())
            Print($"[scroll editor] {message}");
    }
}

/* created at 2026-12-28, Mon, 21:04 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
