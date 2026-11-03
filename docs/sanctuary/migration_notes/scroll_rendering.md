# Scroll rendering: design note

> How notes are drawn in the world, and what that costs. It covers browsers (gdcef), when a note
> holds one, and how the planned note forms (text scroll, image scroll, inscription) render.
> Nothing here is implemented yet. Settled points are under *Decided*, the design under
> *Proposed*, points waiting for agreement under *To confirm*, the rest under *Open*.
> Written 2026-11-02.
> Companion to `note_persistence.md` (data model, note forms).
>
> Source reference: `sanctuary-legacy/sanctuary/Assets/Fillory/scripts/`:
> `common/utility/BrowserBudget.cs`, `components/scrolls/internal/scrollAngel/`
> (`ScrollActivationGrouper.cs`, `ScrollAngel.cs`), `components/scrolls/internal/core/Scroll.cs`.

## The problem

Every scroll is a browser. A note browser is heavy: Source measured **~75 MB (PSS) per
browser** in a soak (render process, SPA heap, textures), and dense scenes **froze the whole
machine** through memory pressure. The cost grows with the number of notes, and notes are
exactly what a user accumulates.

## What Source did

- **`BrowserBudget`**: pre-boots a pool sized from total RAM (33% of RAM at 100 MB per
  browser, clamped to 8–40). `MaxLive` = pool size − 4 headroom, at least 4.
- **`ScrollActivationGrouper`**: every 0.2 s it ranks in-range scrolls by distance to the
  player and keeps the nearest `MaxLive` live. Loads start 2 per batch. Up to 12 scrolls the
  player walked away from stay warm-hidden (LRU) for instant re-entry. A deferred scroll must
  be 2 world units closer than a live one to preempt it (hysteresis).
- Scrolls beyond the cap **stay blank**. There is no cheap stand-in for a scroll without a
  browser.

**Keep:** a hard budget on live browsers, nearest-first ranking, hysteresis, batched loads.
**Change:** a scroll without a browser should still show its note (see *Snapshots*).

## Neo today

`forest/scroll/gdcef_bridge/PlaneMeshGdcef.cs` creates one `CefTexture2D` per plane
(`enable_accelerated_osr = false`, so CEF paints in software and the texture is uploaded) and
shuts it down in `_ExitTree`. There is no pool and no budget yet: the same shape that hit the
wall in Source.

## Proposed

### The principle

Separate **how a note looks at rest** from **how it is edited**. A browser renders and edits;
a texture displays. The number of live browsers is a fixed budget (the nearest few plus the one
being edited), independent of how many notes the notebook holds.

### Snapshots

- A small **browser pool** renders notes on demand. After a note renders (and after every
  edit), its texture is captured into an ordinary `ImageTexture` and the browser goes back to
  the pool.
- Snapshots are **cached** by note id + content hash (+ theme + size), so a relaunch doesn't
  re-render everything. Cache location: `user://` (machine-level, rebuildable), not the
  notebook.
- Themes keep working: they are applied when the snapshot is rendered.
- **Animated content** (gifs, video) freezes in a snapshot. The nearest few scrolls stay live,
  as Source's grouper already does.
- While a snapshot is missing (first launch, cache miss, evicted), the scroll shows its
  **orb** (see *Display states*).

### Display states

Every scroll is always in one display state. The score moves it up and down:

| State | Looks like | Holds |
|---|---|---|
| **Unloaded** | A shining **orb** of light (VFX) where the note sits | Nothing but its `Note` data. No texture, no browser |
| **Loading** | The orb changes **colour and intensity** as loading progresses | A pooled browser rendering it |
| **Snapshot** | The note itself, static | A snapshot texture |
| **Live** | The note itself, animated and interactive | A live browser |
| **Editing** | Live, focused | A live browser, outside the ranking |

- **Unloaded is the far level of detail.** Far notes show orbs instead of holding snapshots,
  which also caps the snapshot cache's VRAM: only nearer notes need a texture. Snapshots
  evicted from VRAM fall back to the orb, never to a blank.
- **Loading shows progress.** The orb's colour and intensity follow the loading stages:
  queued for a browser → browser created → page loaded (`is_loading()` false) → content
  painted (first non-blank readback) → settled (readback unchanged) → snapshot captured.
  All observable by polling `CefTexture2D` (spike run 2), no page signals needed.
  Each stage sets a target the VFX eases towards, so progress looks continuous even though
  the stages are discrete.
- **The orb hands over to the note** once the first frame is ready (snapshot captured or live
  page painted): the note fades or unfolds in as the orb fades out. Going back down (score
  falls, memory pressure) runs the other way.
- **Thresholds have hysteresis** per transition, so a note at the edge doesn't flicker
  between orb and page.
- On first launch the world starts as a field of orbs that resolve into notes as you look
  around and walk.

### Live browsers: view-weighted scoring

The snapshot is what everyone sees; a live browser is an upgrade, spent where it changes what's
on screen. Source ranked by distance alone, which wastes live browsers on scrolls behind the
player.

A live browser only adds something over a good snapshot when the note has **motion** (gifs,
video, CSS animation), needs **more detail up close** than the snapshot has, or is being
**interacted with** (hover, editing). So the rule is "live when looked at and it makes a
difference":

- Each scroll gets a **score** from: in view or not, how central in the view, distance, and
  whether it has animated content. Static notes score low for a live browser even when looked
  at.
- The highest scores get the live budget. The **edited scroll always** holds one, outside the
  ranking.
- **Detail up close** is handled more cheaply by re-rendering the snapshot at a higher
  resolution as the player approaches (one pooled browser, briefly), not by holding a live
  one.
- In-view checks: `VisibleOnScreenNotifier3D` (cheap, frustum only).

Damping, so a quick look around doesn't churn browsers (Source's grouper tools, aimed at the
view):

- a short **dwell time** before a scroll counts as looked at;
- **hysteresis** on the score (Source used 2 world units on distance);
- **batched loads** (Source: 2 per batch);
- the **warm-hidden LRU**, so looking away and back is free.

Loading lag: a scroll goes live a moment after it's looked at (spike 3 says how long). The
snapshot covers the gap; the swap waits until the live page has painted once, then crossfades.

### Browser budget

The number of live browsers is computed, in three layers:

1. **Start from total RAM.** `OS.GetMemoryInfo()` (Godot 4.1+, Neo is on 4.7) returns
   `physical`, `free`, `available` and `stack`, in bytes. Total physical RAM is a stable basis
   for the initial budget, as in Source's `BrowserBudget` (33% of RAM ÷ per-browser cost).
2. **Measure the per-browser cost instead of assuming it.** Source hardcoded 100 MB (from a
   ~75 MB soak). CEF browsers live in separate renderer processes, so Godot's own memory
   figures don't include them. On Linux, sum the RSS/PSS of the CEF child processes from
   `/proc` as browsers come and go, and keep a running average per browser. Until a
   measurement exists, start from a conservative default.
3. **Adapt at runtime.** Watch `available` memory periodically. When it falls below a
   threshold (other apps, image-heavy notes), lower the cap and evict the lowest-scored live
   browsers; raise it again slowly when memory recovers. Total RAM sets the ceiling; available
   RAM decides how much of it is used right now.

Bounds still apply: a minimum (the edited scroll plus a few) and a maximum (pool size, startup
time). An **override in settings** lets a user set the cap by hand.

VRAM matters less: a 1024² RGBA texture is 4 MB per live browser or snapshot. The snapshot
cache in VRAM is the bigger number and gets its own limit (see *Open*).

### Per note form

| Form | At rest | Editing |
|---|---|---|
| **Text scroll** | Snapshot; live browser when among the nearest | Live browser (TipTap), as today |
| **Image scroll** | Godot texture on a quad straight from the media file (mipmaps, crisp at a distance). No browser | Captions or controls open in the editor UI only while editing |
| **Inscription** | Native: 3D text, 3D label or decal. Always rendered, no orb, no browser | A simple Godot editor: text field + font dropdown (much later) |

### Inscriptions: native, always rendered

Inscriptions never use a browser and have **no orb state**: they are always rendered, handled
natively by their own type. Each inscription picks one of three types:

| Type | What it is | Good for |
|---|---|---|
| **3D text** (`TextMesh`) | Real geometry from glyph outlines. `depth` extrudes, `curve_step` sets curve smoothness. Lit, casts shadows, any material or shader | Carved, solid letters above or beside a surface |
| **3D label** (`Label3D`) | Textured glyph quads. Billboard or fixed, shaded or unshaded, outline. With MSDF on the font it stays sharp at any size | Light floating text, longer text |
| **Decal** (`Decal`) | Projects a texture onto the geometry under it, taking the surface's lighting | Graffiti, chalk: text *on* uneven surfaces |

- **3D text** limits: one font and style per mesh, no rich text, rebuilt when the text
  changes, triangle-heavy for long text, needs outline fonts (TTF/OTF/WOFF, not bitmap).
- **Decal** texture: the text is drawn once into a `SubViewport` (`RichTextLabel` or
  `Label`, update mode *Once*) and its texture handed to the decal. Re-drawn only when the
  text or font changes.
- Text shaping (ligatures, kerning, RTL) is Godot's text server, for all three types.
- Distance: no orb, but far inscriptions can still fade cheaply: `visibility_range_end` /
  `visibility_range_fade_mode` on `TextMesh` and `Label3D`, `distance_fade_*` on `Decal`.

**Fonts** come from two places: the game's built-in fonts, and the notebook's `mods/fonts/`,
loaded at runtime with `FontFile.LoadDynamicFont` (`.ttf`, `.otf`, `.woff`, `.woff2`). The inscription
stores its font by reference, with a fallback to a built-in font when the referenced one is
missing.

**Editing** (much later): a simple Godot UI per inscription, no browser.

- a text field (`LineEdit`, or `TextEdit` for multi-line);
- a font dropdown (`OptionButton`) listing built-in fonts plus the scanned `mods/fonts/`,
  each entry previewed in its own font;
- the inscription updates live while editing. The editor holds a `UI` input lease, like other
  UI.

## Spike before committing

In `sandbox/research_gdcef`:

1. **Snapshot readback.** Can a `CefTexture2D` be read back reliably (`get_image()`) with
   `enable_accelerated_osr = false`? How long does it take at note size? How do we know the
   page has finished rendering (fonts, images loaded) before capturing?
2. **Real memory in Neo.** RSS/PSS with 1, 5 and 20 browsers on gdcef. CEF may share renderer
   processes between same-site pages, so numbers may differ from Source's 75 MB. Also check
   that the CEF child processes can be found and measured from `/proc`, which the budget's
   measurement relies on.
3. **Startup time.** Time to boot a browser and render one note. Decides whether the pool is
   pre-booted (as in Source) or grows lazily.
4. **Accelerated OSR.** Does `enable_accelerated_osr = true` work on this machine (Wayland,
   Hyprland)? It would cut paint and upload cost for live browsers, though not memory.

## Spike results (run 1, 2026-11-02)

`sandbox/research_gdcef/spike_browser_budget.tscn`. Machine: 31.5 GB RAM, RTX 3080 Laptop,
Vulkan, Godot reporting display X11 (XWayland under Hyprland), notes at 800×1280.

**0. API.** gdcef has two browser classes, and they differ:

- `CefTexture2D` (a `Texture2D`, what Neo uses): `url`, `texture_size`,
  `enable_accelerated_osr`, `is_loading()`, `eval()`, `send_ipc_message()`, the `forward_*`
  input methods, `shutdown()`. Its **only signals are the permission ones**.
- `CefTexture` (a `TextureRect`, a 2D Control): everything above **plus** the signals
  `load_started`, `load_finished`, `load_error`, `ipc_message`, `console_message`,
  `render_process_terminated`, `title_changed`, …

So with `CefTexture2D`, Godot can send to the page but **cannot hear back**: no load events,
no page → Godot IPC.

**Upstream check (2026-11-03, github.com/dsh0416/godot-cef).** Our build predates v2.1.0 (it
has the v1.17 permission API but none of v2.1.0's additions); latest is **v2.1.3**
(2026-11-01). Newer versions give `CefTexture2D`:

- `loading_progress_changed(progress: float)` (0–1, CEF's estimate; v2.1.0, PR #262), plus
  tooltip / fullscreen / status / favicon signals. A ready-made progress source for the orb.
- `browser_hidden` (v2.1.0): stops begin-frame requests while "the latest texture remains
  available", resumes without reloading. Cuts paint cost for browsers that are alive but
  not shown; it does not free the browser's memory.
- `dialog_policy` and async file/JS dialogs (v2.1.0); keyboard fixes in v2.1.2–2.1.3 (key
  releases, Enter, editor shortcuts), relevant to note editing.
- **IPC from the page: still missing on `CefTexture2D`** (confirmed by the run 3 API dump on
  the upgraded addon). Its signals are the display five, the dialog three and the permission
  two; `ipc_*`, `load_*` and `console_message` remain `CefTexture`-only.
- **Accelerated OSR on NVIDIA/Linux is a known open bug** (issue #162, "renders nothing",
  shared-queue fallback, DMA-BUF memory type check); the maintainer calls NVIDIA "100% fails
  for now". Software OSR stays. This affects the loading stages (orb), knowing when a page is ready for
a snapshot, and the `scroll:leave` IPC option in the input notes. Options: a `CefTexture`
inside a `SubViewport` whose texture goes on the plane (has all signals); a newer gdcef or an
upstream request; or polling (`is_loading()`, readback) as the spike does.

**1. Readback works**, but not through `Texture2D.GetImage()` (always empty).
`RenderingServer.Texture2DGet(texture.GetRid())` returns the page: **1.3–2 ms** per 800×1280
RGBA8 readback when idle, up to ~7.6 ms while 20 browsers load. Fine for snapshots taken
once per note and spread over frames.

**First content ≠ ready.** One snapshot came out with layout and colours but no text: the
web fonts hadn't loaded yet. A snapshot must wait for the page to be ready: either a signal
from the page (needs IPC, see above) or "the image stopped changing" (run 2 measures this).

**Run 2 (16:04): settling works.** Each browser was probed every 250 ms after first content and
called settled once the image was unchanged for 1 s (`#debug` without `#editable`: no
toolbar, no caret, so the image can settle and shows the note as it looks at rest).

- **Order is always: `is_loading()` false → first content → settled.** `is_loading()` goes
  false 100–450 ms *before* the first painted content, so it is not a "ready" signal, but it
  is a usable earlier stage.
- Half the browsers changed **once** after first content (the font-less first frame), always
  within one probe (≤ 250 ms). None changed twice. Browser 2 in the earlier PNG run: first
  capture without text, settled capture complete.
- **Settled at:** 0.53–0.78 s with ≤ 5 browsers starting at once (CEF warm), 1.1–1.6 s with 20
  starting at once. Add the settle window (1 s here) before a snapshot is actually taken.
- **Readback** over 26 browsers: avg 2.1 ms (1.75–2.46), none empty or blank.

**Run 3 (2026-11-03, godot-cef upgraded to v2.1.x).** Same picture, slightly faster:
settled 0.3–0.56 s for 5 warm browsers, 1.15–1.43 s for 20 at once; readback 1.37 ms avg;
renderers still ~45 MB each, one per browser. New: `loading_progress_changed` fires on
`CefTexture2D` from ~10 ms after creation (first value 0.1), and `status_message_changed` /
`favicon_urls_changed` fire around the time `is_loading()` goes false. gdcef's start-up
summary now says "Vulkan backend supports accelerated OSR on x86_64 Linux" (was: "assumes
nvidia-drm.modeset"); accelerated OSR was not re-tested in this run.

**Caveat for the budget:** `OS.GetMemoryInfo()["available"]` reported 42.8 GB on a 31.5 GB
machine, so it counts swap (zram) too. The budget must use RAM only: `min(available,
physical)`, or `MemAvailable` from `/proc/meminfo` on Linux.

So the loading stages for the orb are all observable **without** page signals:
browser created → `is_loading()` true → `is_loading()` false → first content → settled →
snapshot captured. A page-ready signal over IPC would still be better (exact, no settle
window, robust to slow images), once there is a route for it.

**2. Memory** (PSS; RSS overcounts the shared libcef pages about 3×):

| | |
|---|---|
| Fixed, in Godot's process (libcef loaded, first browser) | ~+320 MB |
| Fixed, CEF helper processes (stay after all browsers close) | ~235 MB, 6 processes |
| **Per browser, steady, software** | **~51 MB** CEF + ~4.6 MB Godot (its texture) ≈ **55 MB** |
| Renderer processes | one per browser, ~45–47 MB each: **no sharing** between same-site pages |
| Transient while 20 load at once | CEF +250 MB and Godot +530 MB above steady |

Run 2 agrees: 26 browsers steady at ~1500 MB CEF PSS over 6 fixed processes (~229 MB), so
**~49 MB CEF per browser**, one renderer process each. (Godot's own PSS grew faster in run 2,
~15 MB per browser, but that is the spike's own readback garbage: 4 MB images read every
250 ms and not yet collected. Run 1's ~4.6 MB, the texture, is the real figure.)

Lower than Source's 75 MB, but the load spike is large: **batched loads are needed**. RAM
alone would allow far more browsers than we'd want on this machine (33% of 31.5 GB ÷ 55 MB
≈ 190); on an 8 GB machine it's ≈ 37 after the fixed cost. The cap will likely be set by
load spikes and CPU paint cost rather than RAM on big machines; keep the RAM formula as the
ceiling.

**3. Start time.** First content at **~1.1–1.2 s** for the very first browser (includes CEF
start-up), **~0.5 s** for 5 browsers once CEF is warm, **1.6–1.9 s** for 20 at once.

**4. Accelerated OSR: doesn't work here.** gdcef reports `accelerated_osr_supported=true`
(assuming `nvidia-drm.modeset`, which is on) and creates the browsers over Vulkan + DMA-BUF,
warning "using shared graphics queue - may have sync issues", but the texture stays
**black**. Memory is about the same as software. Decision for now: **software OSR**; revisit
only if live-browser CPU cost becomes a problem.

## Spike 5: `CefTexture` in a `SubViewport` (2026-11-03)

`sandbox/research_gdcef/spike_subviewport_cef.tscn`. The temporary route for page → Godot
messages until `CefTexture2D` gets the signals upstream (feature request drafted). Each note
is a `CefTexture` (Control) inside its own `SubViewport`; the viewport texture is the
albedo of a quad. Mouse events are ray-cast onto the quad and pushed into the SubViewport
at the hit pixel; keys are pushed while editing.

Page side: a **preload script** turns every `window.On…` callback the UI calls into a
forwarder to `window.sendIpcMessage(JSON {name, args})`, and answers pings through
`window.onIpcMessage`. `ui/src` was not touched.

Run 1 results:

- **Page → Godot works.** `ShimDomReady`, `OnNoteContentUpdated` (fires on edits and on
  `SetNoteEditable`), `load_started`, `load_finished`, `console_message` all arrive.
  `window.sendIpcMessage` exists by `DOMContentLoaded`.
- **Round trip:** `send_ipc_message` → `onIpcMessage` → `sendIpcMessage`: **2.0 ms**.
  Through `eval`: **16.8 ms** (about one frame), so `send_ipc_*` is the channel for data.
- **Input through the 3D mapping** works: click to focus, typing reached TipTap.
- `window.SetNoteEditable({noteEditable})` over `eval` toggles editing as before.
- Not yet measured: readback of the viewport texture (R), per-SubViewport GPU cost (HUD),
  sharpness in the pixel-perfect focused pose (needs `CameraPositioningSandbox` on this
  route).

## To confirm

Proposals to move to *Decided* once agreed:

- Live browsers are **budgeted**, not one per note. The budget is **computed from the
  machine**, never a hardcoded number (see *Browser budget*).
- Scrolls without a live browser show a **snapshot**, not a blank.
- Live browsers go by **view-weighted score** (view, centrality, distance, animated content),
  not by distance alone.
- Every scroll is in one **display state**: Unloaded (orb), Loading (orb shifting colour and
  intensity), Snapshot, Live, Editing.
- **Image scrolls don't use a browser.**

## Decided

- **Inscriptions are native and always rendered**: 3D text (`TextMesh`), 3D label
  (`Label3D`) or decal. No browser, no orb state. Edited (much later) with a simple Godot UI:
  a text field and a font dropdown over built-in fonts and the notebook's
  `mods/fonts/` (all mods live per notebook, see `note_persistence.md`).
- **One browser interface, swappable implementation** (2026-11-03). Page → Godot messages
  only exist on `CefTexture` today; an upstream fix for `CefTexture2D` is expected. Nothing
  above the interface knows which class is underneath.
- **No switching browser type mid-life.** Every live browser uses the same route. A switch
  (e.g. `CefTexture2D` at rest → SubViewport when editing) would mean a second browser and a
  page reload: half a second of delay, lost scroll/selection, and a blink unless the old
  frame is held. Not worth it for a temporary workaround.

### The browser interface

```csharp
interface INoteBrowser : IDisposable
{
    Texture2D Texture { get; }            // goes on the scroll's own material
    Vector2I Size { get; }                // browser pixels; fixed at creation (pixel-perfect size)
    bool Hidden { get; set; }             // browser_hidden: stop painting, keep last frame

    void Send(string message);            // send_ipc_message → window.onIpcMessage
    void Eval(string code);               // one-off calls only (~1 frame slower than Send)
    void PushInput(InputEvent atPixel);   // position already mapped to browser pixels
    Image? Readback();                    // snapshot of the current frame

    event Action<string> Message;         // window.sendIpcMessage
    event Action<string, int> LoadFinished;
    event Action<string, int, string> LoadError;
    event Action<int, string> Console;    // level, message
    event Action<float> LoadingProgress;  // orb stages
    event Action<int, string> Crashed;    // render_process_terminated
}
```

| Implementation | When | How |
|---|---|---|
| `SubViewportNoteBrowser` | now | `CefTexture` in its own `SubViewport` (spike 5); `Texture` is the viewport texture; `PushInput` → `SubViewport.PushInput`; `Readback` → `ViewportTexture.GetImage()` |
| `Texture2DNoteBrowser` | when upstream lands | `CefTexture2D` (today's `PlaneMeshGdcef`); `PushInput` → `forward_*`; `Readback` → `RenderingServer.Texture2DGet` |

Swapping is one registration in the scroll installer. The **page side is identical** for
both (`window.sendIpcMessage` / `window.onIpcMessage` / `eval` exist on both classes), so
the swap never touches `ui/`.

Page bridge: for now the preload shim from spike 5 (every `window.On…` forwards
`{name, args}` as JSON). Later it moves into `ui/src` as one `host.send(name, payload)` that
replaces the `window.On…` callbacks; independent of the swap. Messages are JSON
`{name, args}` both ways; their C# shapes are plain records parsed at the boundary, never
passed around as strings.

## Open

- Budget parameters: RAM fraction, the available-memory threshold, min/max bounds, the
  conservative default per-browser cost (after spike 2).
- Per-browser measurement on other platforms (macOS, Windows) if Neo ships there; `/proc` is
  Linux only.
- Snapshot cache limits: how many snapshots stay in VRAM, how many on disk. The orb as far
  level of detail makes the VRAM limit a distance/score threshold rather than a count.
- **Orb look**: does it carry anything of the note (theme colour, size by content length), or
  is every orb the same? Orbs are cheap VFX (particles or a shader on a quad); many in view
  at once must stay cheap.
- **Orbs for image scrolls**: an image scroll's texture is cheap but still VRAM. Does it get
  the orb state at a distance, or always render like inscriptions?
- **Page → Godot messages on `CefTexture2D`** (page ready, `scroll:leave`). Not needed for
  snapshots or the orb (polling + `loading_progress_changed` suffice). Routes: an upstream
  feature request for IPC/load signals on `CefTexture2D` (maintainer releases weekly); a
  `CefTexture` in a `SubViewport`; or a stopgap side channel through a signal `CefTexture2D`
  does have (e.g. the page setting its favicon to `data:,sanctuary:ready` →
  `favicon_urls_changed`). Hacky, but works with today's addon. **Spike 5: the SubViewport
  route works** (2 ms round trip); it is the temporary route, with the upstream request
  pending. Open: whether only the edited scroll uses the SubViewport route (the others stay
  `CefTexture2D`), or all live browsers do.
- **Display state vs river**: is the display state local to each scroll (set by the grouper,
  applied by the scroll), or `[HasState]` matter others react to? Settled with the scroll
  state matter.
- Snapshot resolution vs distance: one size, or re-render larger when the player comes close?
- Where the pool and the grouper live under Neo's layering. The pool hands out browsers to
  whoever asks synchronously, which may justify a fairy (`IBrowserPoolFairy`); the grouper
  probably stays a forest that talks through the river.
- **Decal atlas**: Godot packs decal textures into an atlas. Many unique inscription textures
  may need a larger atlas (project setting) or a lower texture size. Check with a dense test.
- Inscription styling beyond the font (colour, material, outline): which knobs the editor
  exposes, if any.
- How a scroll swaps between snapshot and live browser without a visible pop (crossfade, or
  wait until the live page has painted once).
- **Score weights**, dwell time and hysteresis values: tune in play.
- **Detecting animated content**: does the page report it (gdcef IPC), or does the scroll
  infer it from the note's elements and media types?
- **A crowded view**: many scrolls in view at once still exceed the budget; the score picks
  the most central and closest. Check it feels right.
- **Walls**: `VisibleOnScreenNotifier3D` ignores occlusion (to verify), so a scroll behind a
  wall counts as seen. Acceptable to start; a raycast for the top few candidates could fix it.
