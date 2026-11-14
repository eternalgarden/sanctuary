/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;
using Sanctuary.Blood.Notes;
using Sanctuary.Blood.Scrolls;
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
        OpenedNotebook? notebook = OpenOrCreate(ProjectSettings.GlobalizePath(DebugNotebook));
        if (notebook is null)
            return;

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

        rzeka.Pluck(this, new NotebookOpened(notebook.Info.Name));
    }

    // Quitting frees the tree, so this is also the "save on quit".
    public override void _ExitTree()
    {
        foreach (NoteId id in _dirty.ToList())
            Save(id);
        Q.Dispose();
    }

    OpenedNotebook? OpenOrCreate(string root)
    {
        try
        {
            return File.Exists(Path.Combine(root, NotebookFolder.MarkerFile))
                ? NotebookFolder.Open(root)
                : NotebookFolder.Create(root, DebugNotebookName, DateTimeOffset.Now);
        }
        catch (Exception e)
            when (e is NotebookException or IOException or UnauthorizedAccessException)
        {
            PushError($"📓 Couldn't open the notebook at {root}: {e.Message}");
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
