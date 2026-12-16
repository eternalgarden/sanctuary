/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Net;
using System.Net.Sockets;

namespace Sanctuary.Common.Browser;

// Where our browser UI pages live, and the preload shim that lets a page talk to Godot. Each
// user of a page (the scroll's NotePage, …) supplies the page path and its callbacks.
public static class UiPages
{
    // The UI is built by ui/ (npm run build) into res://moon/browser/dist, which isn't
    // tracked in git. In debug runs a live `npm run dev` in ui/ takes precedence, so UI edits
    // show up without a rebuild.
    const string BuiltUi = "res://moon/browser/dist/";
    const int UiDevServerPort = 9001;

    // page: relative to the UI root, e.g. "components/note/note.html".
    // fragment: e.g. "#debug".
    public static string Url(string page, string fragment = "") =>
        ResolveUiRoot(page) + page + fragment;

    // Runs before the page's own scripts. Our UI calls window.On… functions (Source's browser
    // defined them); here each named one forwards to window.sendIpcMessage as JSON
    // {name, args}, so ui/src stays untouched. Later this moves into ui/src as one host.send
    // (scroll_rendering.md).
    public static string PreloadShim(IEnumerable<string> pageCallbacks)
    {
        string names = string.Join(", ", pageCallbacks.Select(n => $"'{n}'"));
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
            })();
            """;
    }

    static string ResolveUiRoot(string page)
    {
        if (OS.IsDebugBuild() && IsUiDevServerUp())
            return $"http://127.0.0.1:{UiDevServerPort}/";

        // Still hand out the url, so the browser shows its 404 page rather than failing
        // somewhere further away.
        if (!Godot.FileAccess.FileExists(BuiltUi + page))
            PushError(
                $"🌐 Browser UI isn't built, {BuiltUi + page} is missing. "
                    + "Run `npm run build` in ui/, or `npm run dev` for a debug run."
            );
        return BuiltUi;
    }

    // A closed localhost port refuses at once, so this only waits when something is
    // listening but slow to accept.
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
}

/* created at 2026-11-11, Wed, 07:12 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
