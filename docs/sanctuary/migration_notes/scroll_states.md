# Scroll states and their matter: design note

Status: **proposal** (2026-11-03). Maps Source's scroll state machine and the matter around
it, then proposes Neo's. Companions: `note_persistence.md` (Note record, notebook forest,
saving), `scroll_rendering.md` (display states, browser interface, budget).

## What Source did

One `Scroll` per note (Zenject sub-container, `Scroll.Factory(Guid)`), holding a dictionary
of state objects keyed by `ScrollStateType { Disabled, Default, Editing, Destroyed }`. Each
state has `Begin()` / `End()` and a `Subject<ScrollStateType>` to ask for the next state.

Next to that, and **not** part of the state machine, the activation grouper drives the
browser's life through `Activate` / `Show` / `Hide` / `Release` (load page → push content,
theme, text scaling, media URL, lightbox; hide = keep warm; release = free the browser).

**Default** (`ScrollDefaultState`)

- Looms `RaycastActionEvoked + InputHandlerTypeState` → `ScrollEditingStarted(ScrollData)`
  when the player *uses* this scroll in freewalk. **Every** scroll in Default runs this
  filter on every raycast (the code itself calls it a weak spot).
- To change state after its own matter went out, it registers a one-shot `Weave` inside
  `Do` (also flagged in the code as a recurring awkward pattern).
- Fades out nearby scrolls when another one starts editing (alpha tween, colliders off),
  back in on `ScrollEditingEnded`; publishes `ScrollFading` / `ScrollUnfading` (no
  consumers).

**Editing** (`ScrollEditingState`)

- Escape → `ScrollEditingEnded(data, wasNoteDeleted: false)` → Default.
  Delete button → `ScrollEditingEnded(data, wasNoteDeleted: true)` → Destroyed.
- On begin: `SetNoteEditable(true)`, browser input focus; high resolution once the camera
  arrives (`CameraPositionRelativeChanged`). On end: the reverse, editor toggle off.
- Page listeners → matter: `OnNoteContentUpdated` → `NoteContentUpdated`; image pick
  (`OnOpenImageFileBrowserClicked`, file dialog) and paste (`OnClipboardImagePasted`,
  base64 → temp file) → `SaveMediaFileRequest` / response → `SetMediaNodeSrc`;
  `OnFullscreenViewRequested` → `FullscreenViewerState`; `OnEditorToggleRequested` →
  `ScrollEditorToggleButtonPressed`; `OnUIError` → Horror; debug log.
- Theme: `ButtonPressed_ScrollEditor_SetNoteTheme` → `SetNoteThemeRequest`; on response,
  push builtin or custom theme CSS; reload of a custom theme re-pushes it.
- Editor fairy: on `ScrollEditorReady` for this scroll, show the editor toggle button.
- `NoteEditorInputFocusChange` → browser input focus (UI text fields).
- **Autosave every 2 minutes** → `SaveNoteRequest(guid)`.

**Destroyed**: destroys the GameObject. **Disabled**: the null state used on dispose.

### Matter and who listened

| Matter | Published by | Consumed by |
|---|---|---|
| `ScrollEditingStarted(ScrollData)` | Default state | camera positioner, perspective switcher, freewalk input actions, editor fairy, ScrollAngel |
| `ScrollEditingEnded(ScrollData, wasNoteDeleted)` | Editing state | ScrollAngel (save **or** delete), scroll input actions (relinquish input), camera, perspective switcher, framerate manager, Default states (unfade) |
| `CurrentlyEditedScrollState` `[HasState]` | ScrollAngel | editor fairy positioner and its states |
| `ScrollFading` / `ScrollUnfading` | Default state | nobody |
| `NoteContentUpdated(guid, html)` | Editing state | NotableWishGranter (writes the store) |
| `SaveNoteRequest(guid)` | Editing (2 min), ScrollAngel | NoteDataSaver, NotableWishGranter |

`ScrollData` = identity, guid, position, rotation, forward/right/up, centre offset and the
**world-space mesh vertices**: camera framing data riding on general-purpose matter.

## What to change

| Source | Problem | Neo |
|---|---|---|
| One state machine + a separate Activate/Show/Hide/Release API | Two axes tangled; "Disabled" is just dispose | **Two explicit axes**: interaction (below) and display (`scroll_rendering.md`) |
| Every scroll filters every raycast | O(scrolls) work per click, all in the river | The interaction forest casts once and publishes `Interacted("scroll", noteId)`; the **scrolls forest** looks the scroll up by id and calls it directly (forest-internal), see `interaction.md` |
| Weave-inside-Do to react to its own matter | Fragile, easy to race | Rzeka is single-threaded: the scroll switches its own state, then publishes |
| Delete as a flag on `ScrollEditingEnded` | Every consumer must know about deletion | `NoteDeletionRequested(NoteId)` of its own; editing just ends |
| Store write via `NoteContentUpdated` + 2 min `SaveNoteRequest` | Store queried by scrolls; timer saves | Scroll owns its `Note`, publishes `NoteChanged(Note)`; notebook forest saves (see `note_persistence.md`) |
| `ScrollData` with mesh vertices | Camera details in general matter | A small `ScrollFrame` (plane transform + size): what `ScrollFramingSolver` needs |
| Fading as per-scroll matter nobody reads | Noise | The scrolls forest fades neighbours itself; no matter (until someone needs it) |
| `ScrollsInputActions` relinquishing on end | Input owned by a third party | The scroll **takes the `Scrolls` input lease** while editing (`Rzeka.Lease`), disposing it ends it |

## Proposed for Neo

### Interaction axis

```
Idle ──use──▶ Editing ──Escape / leave──▶ Idle
                 └──delete──▶ Gone (node freed, scope disposed)
```

- **Idle**: shown however the display axis says (orb, snapshot, live). Not editable.
- **Editing**: requires a live browser. Entering editing **pins** the browser in the pool
  (never evicted, highest score) and waits for it if it is still loading (the orb/snapshot
  stays until the page is ready; no blink). Holds the `Scrolls` input lease; Escape is
  caught before input is forwarded to the page.
- **Gone**: after `NoteDeletionRequested`; the notebook forest removes the file.

States are small classes with `Begin`/`End` and their own `CollectibleDisposable Q`, as in
Source, but the scroll calls transitions directly (no subject).

### Matter (blood, `Sanctuary.Blood.Scrolls`)

| Matter | Kind | Published by | Who reacts |
|---|---|---|---|
| `ScrollEditingStarted(NoteId, ScrollFrame)` | event | scroll | camera (frame the note), scrolls forest (fade neighbours), editor UI later |
| `ScrollEditingEnded(NoteId)` | event | scroll | camera (back), notebook forest (save now), framerate etc. later |
| `EditedScrollState(NoteId?, ScrollFrame?)` | `[HasState]` | scrolls forest | late subscribers (editor UI) |
| `NoteChanged(Note)` | event | scroll | notebook forest (dirty → save) |
| `NoteDeletionRequested(NoteId)` | event | scroll | notebook forest (delete file) |
| `InputModeRequested(Scrolls)` / `InputModeReleased` | lease | scroll | input forest (exists) |

`ScrollFrame` = `Transform3D` of the note plane + its size in metres. Enough for
`ScrollFramingSolver.SolvePose`.

### Page messages → Neo

Over `INoteBrowser.Message` (JSON `{name, args}`, see `scroll_rendering.md`):

| Page callback | Neo | When |
|---|---|---|
| `OnNoteContentUpdated(html)` | update own `Note` (pure reducer in blood) → `NoteChanged` | step 1 |
| `OnUIError(msg)` | `Rzeka.Speak(…, Horror)` | step 1 |
| `OnEditorToggleRequested` | editor UI | later |
| `OnThemeSelectButtonPressed`, theme reload/duplicate/folder | theme matter, `mods/themes/` | later |
| `OnOpenImageFileBrowserClicked`, `OnClipboardImagePasted` | `DisplayServer.FileDialogShow`, media into `media/image/<year>/` | later |
| `OnFullscreenViewRequested` / `Closed` | fullscreen viewer | later |
| `OnDeleteButtonPressed` | `NoteDeletionRequested` | later |
| `OnRenameNoteRequested` | rename (cosmetic filename) | later |
| `OnLinkPressed` | open link | later |
| `OnUITextInputFocused` / `Blurred` | keyboard focus for UI fields | later |
| `OnLightboxStateChanged` | dropped (no LightboxState, see `note_persistence.md`) | — |
| `OnOpenMagicBoxButtonPressed` | editor fairy (Source `ScrollEditorActiveState`) | later |
| `OnTakeMeToSafety`, `OnUserSettingsUpdated` | not the note page: GBob window (settings UI) | — |
| `OnNewOccurence` | not the note page: realm / eris pages | — |
| `OnTransparencyRectanglesChanged` | Source's click-through for transparent browser areas (raycast filter); on a 3D plane only needed if notes get transparent regions | later, maybe |

Godot → page stays `eval` of `window.Set…` functions (`SetNoteContent`, `SetNoteEditable`,
`SetBuiltinNoteTheme`, `SetTextScaling`, …) through `INoteBrowser.Eval`, wrapped in typed
C# methods so callers never build JS strings.

### Step 1 scope

One scroll out of the sandbox: load a note from a notebook, use → editing (camera frames
it, `Scrolls` lease), type, Escape → idle, saved. Uses `INoteBrowser`
(`SubViewportNoteBrowser`), each scroll with its own material (fixes the shared
`scroll_plane_mat.tres` in `PlaneMeshGdcef`). Matter: `ScrollEditingStarted`,
`ScrollEditingEnded`, `NoteChanged`, the lease. Everything marked "later" above waits.

## Open

- ~~How "use" finds the scroll~~: proposed in `interaction.md`. An interaction forest casts on
  `interact_use` and publishes `Interacted("scroll", noteId, Use)`; the scrolls forest
  looks the scroll up by id. Each scroll writes its interactable metadata when it spawns.
- ~~Escape~~: already decided in `input_module.md`. The scroll catches it while holding the
  lease, never forwards it, and ends editing.
- **`NoteChanged` rate**: per keystroke (cheap, the notebook forest debounces) or debounced
  in the scroll?
- **Save policy**: on `ScrollEditingEnded`, on quit, plus idle debounce (e.g. 5 s after the
  last change) instead of Source's 2-minute timer?
- **Fading neighbours**: keep Source's behaviour (scrolls within rendering distance fade
  while one is edited)? It also keeps them out of the camera's way.
- **High resolution while editing**: Source switched resolution once the camera arrived.
  Neo builds the browser at its pixel-perfect size once (`CameraPositioningSandbox`), so
  that size would be every live browser's size. Fine for memory (texture ~4.6 MB at
  800×1280), but check against snapshot size.
- `ScrollEditingEnded` reason (escape, deleted, scene unload) needed by anyone?
