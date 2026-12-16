/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Common.Browser;

// A browser showing one of our UI pages (a note, later settings, Eris, …), so the route
// underneath can change (SubViewport now, CefTexture2D once it gets IPC upstream) without
// touching whoever shows it. See scroll_rendering.md, "The browser interface". Hidden,
// Readback and loading progress come when snapshots and the browser pool do.
public interface IBrowser
{
    // Goes on a material (a scroll's own) or a TextureRect.
    Texture2D Texture { get; }

    // Browser pixels, fixed at creation (resizing a live software-rendered browser crashes CEF).
    Vector2I Size { get; }

    // send_ipc_message → window.onIpcMessage on the page.
    void Send(string message);

    // For one-off calls (window.Set…); about a frame slower than Send.
    void Eval(string code);

    // An event whose Position is already in browser pixels.
    void ForwardInput(InputEvent atPixel);

    // Forwarded keys reach the page only while it has focus.
    void SetFocused(bool focused);

    // window.sendIpcMessage on the page: JSON {name, args} from the preload shim.
    event Action<string>? Message;

    // url, http status
    event Action<string, int>? LoadFinished;

    // url, error code, error text
    event Action<string, int, string>? LoadError;

    // level, message
    event Action<int, string>? Console;

    // status, message (render_process_terminated)
    event Action<int, string>? Crashed;
}

/* created at 2026-11-11, Wed, 06:45 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
