/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Collections.Immutable;
using Sanctuary.Blood.Notes;
using Sanctuary.Blood.Scrolls;
using Sanctuary.Blood.Startup;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Notebook;

// The notebook forest's node: opens the notebook, publishes its notes, keeps its own copy as
// they change, and decides when to save (note_persistence.md, "Data flow"): a changed note
// is written when its scroll stops being edited, and everything still unsaved on quit.
//
// For now always the same debug notebook in user://, created on first run. The picker and
// the last-opened notebook come later.
public partial class NotebookKeeper : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    const string DebugNotebook = "user://notebooks/debug";
    const string DebugNotebookName = "Debug notebook";

    string _root = "";
    readonly Dictionary<NoteId, NoteFile> _notes = [];
    // Relative to the root. Missing for a note that was never saved.
    readonly Dictionary<NoteId, string> _paths = [];
    readonly HashSet<NoteId> _dirty = [];

    public override void _Ready()
    {
        // A startup step, so a notebook that can't be opened shows on the startup screen (and
        // the steps that need it as aborted) instead of startup waiting forever. Waits for
        // FilloryLoadState: this node is ready before the startup process seeds it, and a
        // step reached before that would be lost.
        Q += rzeka.Loom<FilloryLoadState, StartupStepReached>(
            this,
            states =>
                states
                    .Where(s => s.LoadInfo.CanNotebookOpen)
                    .Take(1)
                    .Select(Open)
        );
    }

    // Fails only when the notebook itself can't be opened. Skipped notes still clear the step,
    // but are listed under it on the startup screen, where a log line is easy to miss.
    StartupStepReached Open(FilloryLoadState because)
    {
        OpenedNotebook? notebook = OpenOrCreate(
            ProjectSettings.GlobalizePath(DebugNotebook),
            out string? problem
        );
        if (notebook is null)
            return new StartupStepReached(StartupStep.NotebookLoaded, false, problem);

        _root = notebook.Root;
        foreach ((NoteId id, NoteFile file) in notebook.Notes)
            _notes[id] = file;
        foreach ((NoteId id, string path) in notebook.Paths)
            _paths[id] = path;

        Log($"opened '{notebook.Info.Name}' at {_root}: {_notes.Count} notes");
        foreach (NoteProblem p in notebook.Skipped)
            Log($"!! skipped {p.Path}: {p.Kind}, {p.Message}");
        foreach (NoteProblem p in notebook.Warnings)
            Log($"warning {p.Path}: {p.Kind}, {p.Message}");

        Q += rzeka.Weave<NoteChanged>(
            this,
            changes =>
                changes.Subscribe(onNext: OnNoteChanged, onError: err => rzeka.Whisper(err))
        );

        Q += rzeka.Weave<ScrollEditingEnded>(
            this,
            ended => ended.Subscribe(onNext: e => Save(e.NoteId), onError: err => rzeka.Whisper(err))
        );

        // Registered before NotebookOpened goes out, so anyone reacting to it can ask at once.
        Q += rzeka.Shuttle<PlacedNotesRequest, PlacedNotesResponse>(
            this,
            requests => requests.Select(AnswerPlacedNotes)
        );

        Q += rzeka.Shuttle<NoteDetailsRequest, NoteDetailsResponse>(
            this,
            requests => requests.Select(AnswerNoteDetails)
        );

        Q += rzeka.Shuttle<RenameNoteRequest, RenameNoteResponse>(
            this,
            requests => requests.Select(Rename)
        );

        Q += rzeka.Weave<NoteFileShowRequested>(
            this,
            requests =>
                requests.Subscribe(
                    onNext: r => ShowFile(r.NoteId),
                    onError: err => rzeka.Whisper(err)
                )
        );

        rzeka.Pluck(this, new NotebookOpened(notebook.Info.Name).WithCircumstances(because));

        // Nothing listens to this yet: the startup screen gets the same problems as step
        // details. It becomes useful once notebooks can be switched and loaded in-game, where
        // a picker or notebook view shows a notebook's problems without a startup step.
        // Always published, empty when all is well, so a display never waits for it.
        rzeka.Pluck(
            this,
            new NotebookProblems([.. notebook.Skipped], [.. notebook.Warnings]).WithCircumstances(
                because
            )
        );
        // No reason: that's for failures. Skipped notes are in the details.
        return new StartupStepReached(
            StartupStep.NotebookLoaded,
            true,
            details: StepDetails(notebook.Skipped, notebook.Warnings)
        );
    }

    // One line per problem for the startup screen, skipped notes first. NotebookProblems
    // carries the same as structured data, for anything that wants to show it differently.
    static ImmutableArray<StepDetail> StepDetails(
        IReadOnlyList<NoteProblem> skipped,
        IReadOnlyList<NoteProblem> warnings
    ) =>
        [
            .. skipped.Select(p => new StepDetail(
                StepDetailLevel.Problem,
                $"skipped: {p.Path} ({p.Kind}) {p.Message}"
            )),
            .. warnings.Select(p => new StepDetail(
                StepDetailLevel.Warning,
                $"warning: {p.Path} ({p.Kind}) {p.Message}"
            )),
        ];

    // Quitting frees the tree, so this is also the "save on quit".
    public override void _ExitTree()
    {
        foreach (NoteId id in _dirty.ToList())
            Save(id);
        Q.Dispose();
    }

    OpenedNotebook? OpenOrCreate(string root, out string? problem)
    {
        problem = null;
        try
        {
            return File.Exists(Path.Combine(root, NotebookFolder.MarkerFile))
                ? NotebookFolder.Open(root)
                : NotebookFolder.Create(root, DebugNotebookName, DateTimeOffset.Now);
        }
        catch (Exception e)
            when (e is NotebookException or IOException or UnauthorizedAccessException)
        {
            problem = $"Couldn't open the notebook at {root}: {e.Message}";
            PushError($"📓 {problem}");
            rzeka.Whisper(e);
            return null;
        }
    }

    // From the live copy, so edits since opening are included. Sorted by creation, so scrolls
    // always spawn in the same order.
    PlacedNotesResponse AnswerPlacedNotes(PlacedNotesRequest request)
    {
        List<Note> notes = [.. _notes.Values.Select(f => f.Note).OrderBy(n => n.CreatedAt)];
        List<Note> placed = [.. notes.Where(n => n.Get<Placement>() is not null)];
        return new PlacedNotesResponse(request, [.. placed], notes.Count - placed.Count);
    }

    NoteDetailsResponse AnswerNoteDetails(NoteDetailsRequest request)
    {
        if (!_notes.TryGetValue(request.NoteId, out NoteFile? file))
            return new NoteDetailsResponse(request);
        string? path = _paths.GetValueOrDefault(request.NoteId);
        return new NoteDetailsResponse(
            request,
            file.Note.CreatedAt,
            Path.GetFileNameWithoutExtension(path),
            file.Note.Get<ThemeRef>()
        );
    }

    RenameNoteResponse Rename(RenameNoteRequest request)
    {
        if (SavedPath(request.NoteId) is not { } path)
            return RenameNoteResponse.Failed(request, "The note couldn't be saved.");

        try
        {
            Note note = _notes[request.NoteId].Note;
            string? renamed = NotebookFolder.RenameNote(_root, note, path, request.Name);
            if (renamed is null)
                return RenameNoteResponse.Failed(
                    request,
                    "This name is already taken, or can't be used."
                );
            _paths[request.NoteId] = renamed;
            Log($"renamed {path} to {renamed}");
            return RenameNoteResponse.Renamed(request, Path.GetFileNameWithoutExtension(renamed));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            rzeka.Whisper(e);
            return RenameNoteResponse.Failed(request, "The file couldn't be renamed.");
        }
    }

    void ShowFile(NoteId id)
    {
        if (SavedPath(id) is not { } path)
            return;
        Error error = OS.ShellShowInFileManager(Path.Combine(_root, path), openFolder: false);
        if (error != Error.Ok)
            Log($"!! couldn't show {path} in the file manager: {error}");
    }

    // The note's path, after writing what isn't saved yet: a note planted or edited just now
    // may have no file, or an old one. Null when there's no such note or saving failed.
    string? SavedPath(NoteId id)
    {
        Save(id);
        return _paths.GetValueOrDefault(id);
    }

    // Only remembered here; the file is written later (see Save).
    void OnNoteChanged(NoteChanged changed)
    {
        Note note = changed.Note;
        // Keep the fields a newer version wrote, so saving doesn't drop them.
        string? extras = _notes.TryGetValue(note.Id, out NoteFile? old) ? old.Extras : null;
        _notes[note.Id] = new NoteFile(note, extras);
        _dirty.Add(note.Id);
    }

    void Save(NoteId id)
    {
        if (!_dirty.Contains(id) || !_notes.TryGetValue(id, out NoteFile? file))
            return;

        try
        {
            string path = NotebookFolder.SaveNote(_root, file, _paths.GetValueOrDefault(id));
            _paths[id] = path;
            _dirty.Remove(id);
            Log($"saved {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Stays dirty, so the next end of editing or the quit tries again.
            PushError($"📓 Couldn't save note {id}: {e.Message}");
            rzeka.Whisper(e);
        }
    }

    void Log(string message)
    {
        rzeka.Whisper($"notebook: {message}");
        if (OS.IsDebugBuild())
            Print($"[notebook] {message}");
    }
}

/* created at 2026-11-12, Thu, 14:44 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
