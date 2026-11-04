# Note persistence: design note

> Design for how Neo stores notes on disk: notebooks, the note file format, schema migrations
> and the one-time import of Source data. It replaces Source's `core/data-persistent`
> (`DataLocator`, `NoteDataLoader`, `NoteDataSaver`, the `note-parsers`, `DataVersions`).
> Nothing here is implemented yet. Settled points are under *Decided*; the rest is *Open*.
> Written 2026-11-01. Companion to the scroll state design (plan steps 1 and 2 in
> `docs/sanctuary/development/scroll_port_kickoff.md`).
>
> Source reference: `sanctuary-legacy/sanctuary/Assets/Fillory/scripts/core/data-persistent/`.
> Sample data: `sanctuary-legacy/sanctuary/Assets/Fillory/mockup/` (`kimja/` is v4,
> `archival_notes/` holds older versions).

## What Source did

- **Fixed location.** `StaticDataRootPathLocator` hardcodes the root per platform
  (`~/Documents/sanctuary_magic_box` on Linux, `~/Library/Application Support/...` on macOS).
  Under it: `<username>/user.cfg`, `data/notes/<year>/*.html`, `data/media/{image,video}/<year>/`,
  `mods/themes/scroll/`, `mods/fonts/`.
- **One user.** A "user" is a directory holding `user.cfg`, named by the welcome screen
  signature. With more than one, Source logs "unsupported, picking first".
- **Note file.** HTML (from a template) with the metadata embedded in a
  `<script>const sndata_v4_<version-guid> = {…}</script>`. Content is the `<body>`.
- **Versioning.** `DataVersions` (a ScriptableObject) lists five parsers, v0–v4. The version is
  read by trying each parser's regex against the whole document. One number covers both the  file wrapper (md → html template) and the data schema.
- **Migration.** On load, if any note is older, `GitFairy` commits, each note is parsed,
  string-migrated (`IJsonMigrator.Up`, regex on raw JSON), deserialised and re-saved; then a second commit. Completion is guessed with a 1 s `Delay`.

## What goes wrong in Source, and what Neo does instead

| Source                                                                                              | Problem                                                                                                                    | Neo                                                                                                                                    |
| --------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| `"$type": "Sanctuary.<br>Data.Notes.PositionElement, com.sanctuary.shared"` (Newtonsoft type names) | Data is coupled to C# namespaces and assembly names. v3→v4 existed only to rename an assembly. Every Neo namespace differs | No CLR type names. Elements are told apart by a `kind` discriminator (Source already had one: `ElementaryType`)                        |
| Version encoded in a variable name with a per-version GUID, found by regex                          | Regex over HTML; brittle with `\r\n`; version detection is trial and error                                                 | Metadata lives in `<script type="application/json" id="sanctuary-note">`, found by its tag. The JSON carries an explicit `"schema": N` |
| One version for wrapper and schema                                                                  | Changing the HTML template forces a data version bump                                                                      | Only the JSON schema is versioned. The wrapper is located structurally, so it can change freely                                        |
| `IJsonMigrator.Up(string)` with regex; `Down` never implemented                                     | Untestable without files; dead half of the interface                                                                       | Pure `JsonObject → JsonObject` steps, up only. Going back is git or the backup                                                         |
| Migration wired through the river, `GitFairy` called directly, 1 s `Delay` to guess completion      | Timing hack, hidden coupling, hard to reason about                                                                         | A plain, synchronous migration pass run when the notebook opens, before anything is published                                          |
| Failed notes dropped with `return default`                                                          | Silent data loss from the user's point of view                                                                             | All or nothing; every failure is reported by file name                                                                                 |
| `SaveNoteFile` writes over the file directly                                                        | A crash mid-write truncates the note                                                                                       | Atomic writes: temp file in the same directory, then rename                                                                            |
| Unknown fields lost on deserialise/serialise                                                        | A newer build's data is destroyed by an older one, or by a partly-ported feature                                           | Unknown fields and elements round-trip untouched                                                                                       |
| `MagicNumber`                                                                                       | Carried no meaning                                                                                                         | Dropped                                                                                                                                |
| User directory + `user.cfg` + welcome screen signature                                              | One user only, location not choosable                                                                                      | Notebooks (below). The notebook name replaces the user name                                                                            |

## Decided

### Notebooks

A **notebook** is a self-contained folder the user picks; it can live anywhere.

```
<any folder>/              ← notebook root (later the git repo, plan step 4)
  sanctuary.json           ← marker: name, schema version, created at
  notes/<year>/*.html
  media/image/<year>/…
  mods/                    ← everything user-made that customises the notebook
    themes/…               ← custom themes
    fonts/…                ← fonts (used by themes and inscriptions)
    …                      ← later: additional game environments
```

- **Everything a note references lives in the notebook**: media, and all mods (custom themes,
  fonts, later additional game environments) under `mods/`. Built-in themes and fonts ship
  with the game. Moving or copying the folder moves everything.
- **App-level config** lives in `user://` (Godot `ConfigFile`) and holds only machine-level
  things: recent notebooks, the last one opened, graphics, keybinds.
- **The notebook name replaces the user name** and the welcome screen signature.
- Picking, creating and opening use `DisplayServer.FileDialogShow` in directory mode (the
  portal dialog, same as the image picker).
- Choosing a notebook is a **startup step** that runs before "load notes and spawn scrolls".
  The picker takes a `UI` input lease; the player still takes Freewalk on `FilloryReady`.

### Data model

Source's `core/data-structure/note` is an entity with an id and a bag of typed elements
(`INotable.Elements`). That core idea stays: it is the right base for "everything is a note"
(see Source's `core/data-structure/note/questions.md`). What changes is the structure around
it:

| Source | Problem | Neo |
|---|---|---|
| `IUnique` → `IDataObject` → `INotable`, one implementer (`Note`) | Kind expressed twice, by interfaces and by elements | One `Note` record. An entity's kind comes from its elements only |
| `ElementaryType` closed enum | New elements edit a core enum; unknown kinds can't survive a save | `kind` string ↔ element type through a registry; `UnknownElement` keeps the raw JSON |
| `FileName` on the entity; "no filename" means "not saved yet" | Persistence leaks into the model | No filename on `Note`. The notebook keeps id → path privately |
| `MagicNumber` = `GuidNumerology.ToMagicNumber(guid)` | Derived, carries no meaning | Dropped |
| `ContentElement` is an element but `[JsonIgnore]`d and stored as the body | Hidden special case | `Body` element; the codec maps it to `<body>` explicitly |
| `ThemeElement` doesn't implement `IElementary<T>` | Inconsistent | Every element is a record deriving from `Element` |
| `Position` and `Rotation` as two elements, always set together | Two halves of one fact | One `Placement` element |
| "One per kind" enforced only by `NoteBuilder.AddReplaceElement` | Not guaranteed by the type | Elements keyed by kind. Multiple values (later relations) live as a list inside one element |
| `NoteBuilder` | Boilerplate | Records with `with` expressions |
| `LightboxStateElement` | A stopgap until image notes existed | Not ported. Replaced by the image note form. The importer must decide what to do with notes that carry it |

Sketch (names provisional, settled with schema 1):

```csharp
public sealed record Note(NoteId Id, DateTimeOffset CreatedAt, ElementSet Elements);

public abstract record Element;
public sealed record Placement(Vector3 Position, Quaternion Rotation) : Element;
public sealed record Body(string Html) : Element;
public sealed record ThemeRef(string Id) : Element;
public sealed record UnknownElement(string Kind, JsonObject Raw) : Element;
```

`Note` and its elements are plain data and live in **blood**. The JSON codec lives with the
notebook forest.

### Data flow: no store for scrolls to query

Source had a central mutable store (`NotableFountain`) with two doors: scrolls read it
synchronously (`TryGetPosition`, `TryGetContent`, `TryGetTheme`, …) while writes went through
the river via `NotableWishGranter`. Saving was requested from three places
(`ScrollEditingState`, `ScrollAngel`, `NotableWishGranter`).

In Neo:

- The **scroll spawner** hands each scroll its `Note` as a per-instance registration in the
  scroll's scope (as in `sandbox/research_injection/demo`). A scroll never looks notes up.
- A scroll **publishes what changed** (e.g. `NoteChanged(note)`) as matter.
- A **notebook forest** keeps its own id-keyed copy and **decides on its own when to save**:
  when a note is marked dirty, on `ScrollEditingEnded`, and on quit. No component ever asks
  for a save.
- Nothing queries notes synchronously, so no fairy is needed. Source's one cross-note question
  (`ScrollAngel`'s `HasFilename`, i.e. "is it saved yet?") becomes part of the scroll's own
  state.

### Note file format

One HTML file per note, metadata embedded (not a sidecar):

```html
<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8" />
  <script type="application/json" id="sanctuary-note">
  {
    "schema": 1,
    "id": "ece7a0db-463b-4436-b69f-f782039779e4",
    "createdAt": "2023-11-12T21:41:32.8515301+01:00",
    "elements": [
      { "kind": "position", "value": { "x": -8.40, "y": 0.68, "z": -2.47 } },
      { "kind": "rotation", "value": { "x": 0.0, "y": -0.63, "z": 0.0, "w": 0.77 } },
      { "kind": "theme", "value": "…" }
    ]
  }
  </script>
</head>
<body>…editor content…</body>
</html>
```

**Schema 1 is in code now** (2026-11-03) and the code is the authority:
`fillory/blood/notes/` (record, elements) and `fillory/forest/notebook/NoteCodec.cs`, tested
in `tests/Sanctuary.Tests`. It differs from the example above: one `placement` element with
`position` / `rotation` arrays, unknown top-level fields kept on `NoteFile` (not on `Note`),
and a malformed known element kept as unknown with a warning instead of failing the note.

- JSON with invariant culture, ISO 8601 dates with offset.
- Unknown top-level fields and unknown element kinds are preserved on save.

### Filenames are cosmetic

The note's identity is the `id` inside the file, never its path or filename. The filename only
helps a human browsing the folder (Source used `yyMMdd_<first words>`). Consequences:

- Renaming or moving a file by hand, or a git merge doing so, breaks nothing. The loader scans
  `notes/` for files carrying a `sanctuary-note` block.
- Renaming a note in-game may rename its file, but nothing else depends on it.
- References between things (media, later links between notes) use ids or notebook-relative
  paths, never note filenames.

### Migrations within Neo

- Each migration is a pure function `JsonObject Up(JsonObject note)` taking schema N to N+1,
  registered in an ordered chain. No river, no IO, no `Down`.
- Each note carries its `schema`; `sanctuary.json` carries the notebook's.
- **Eager, per notebook, at open time**, before anything is published to the river:
  1. Backup: a git commit if the notebook is a repo, otherwise a copy of the folder.
  2. Migrate every note into a temp file next to it.
  3. Validate by re-parsing each result.
  4. Swap in with atomic renames, then bump `sanctuary.json`.
  Any failure aborts the whole pass and lists the failing files; the notebook stays as it was.
- A notebook or note with a schema **newer** than the build is refused with a clear message,
  never half-loaded.
- Migrations are unit-tested against fixture notes (input + expected output).

### Source data: import, never open

- Neo never opens a Source notebook directly. Source data comes in through a one-time
  **importer** that reads Source v4 and writes a **new** Neo notebook. The Source folder is
  never written to.
- Only v4 is supported. Older notes are brought to v4 in Source first.
- The importer offers a dry run first: how many notes, which failed, and why.
- **It doesn't ship until it passes tests** built from real Source notes (the `mockup/` data and
  a copy of the real notebook), covering v4 edge cases: missing elements, odd characters in
  content, `\r\n`, empty bodies, theme references, media references.
- Coordinate conversion: Unity is left-handed, Godot right-handed, so positions and quaternions
  need converting. Neo's world isn't Source's world either, so imported positions may not land
  anywhere sensible; see *Open*.

## Open

- **Imported positions.** Map them, or import scrolls as "unplanted" and let the user replant?
  Depends on whether Neo's scene keeps Source's layout.
- **Exact schema 1**: element kinds and their shapes. Settled with the scroll state matter.
- ~~Duplicate ids~~: opening never changes files; the first by path loads, the copy is reported
  as skipped (2026-11-04, `NotebookFolder`). A "fix it" action can come later.
- ~~`notebook.cfg` format~~: JSON, as `sanctuary.json` (engine-free, testable; named so the folder is recognisable at a glance; 2026-11-04).
- **Concurrent use**: a lock file in the notebook root so two instances can't write to it at
  once. Stale-lock handling.
- **Startup behaviour**: always show the picker, or open the last notebook and offer switching
  from a menu?
- **Scope of "note".** Source's `questions.md` imagined everything (tags, comments,
  collections) as entities. Proposal: narrow it to **"everything placed in the world is a
  note"**. Planned forms: text scroll (today's), image hanging in the air like a scroll, and
  text attached to or above surfaces (graffiti-like). Tags and other relations start as data
  *on* notes (an element), not as entities. If tags later need their own properties
  (description, comments), a migration can turn tag elements into references to tag notes;
  the migration system is what makes deferring this cheap.
- **How a note's form is chosen.** Inferring it from which elements are present gets
  ambiguous (a note with both `Body` and an image). Proposal: an explicit `form`
  (`scroll` / `image` / `inscription`, names provisional) that the spawner maps to a scene
  factory; elements stay pure data.
- **Exact matter** between scroll and notebook (`NoteChanged` and friends) and the save policy
  details (debounce, dirty tracking). Settled with the scroll state matter.
- **Theme reference format**: id vs notebook-relative path, and what happens when a theme is
  missing.
