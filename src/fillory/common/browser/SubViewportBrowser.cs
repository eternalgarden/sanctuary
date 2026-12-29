/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Common.Browser;

// The workaround route from spike 5 (sandbox/research_gdcef/SubViewportCefSpike): CefTexture2D
// can't send messages to Godot, but the Control-based CefTexture can, so the browser is a
// CefTexture inside its own SubViewport, and the viewport's texture is what gets shown.
// It's a node: add it to whatever shows it, and freeing that frees the browser.
public partial class SubViewportBrowser : SubViewport, IBrowser
{
    const string CefClass = "CefTexture";

    Control? _browser;

    public event Action<string>? Message;
    public event Action<string, int>? LoadFinished;
    public event Action<string, int, string>? LoadError;
    public event Action<int, string>? Console;
    public event Action<int, string>? Crashed;

    public Texture2D Texture => GetTexture();

    // Size is SubViewport's own property, which also fulfils IBrowser.Size.

    // Null when the godot_cef addon isn't loaded.
    public static SubViewportBrowser? Create(Vector2I size, string url, string preloadScript)
    {
        if (!ClassDB.ClassExists(CefClass))
        {
            PushError($"🌐 {CefClass} isn't registered: is the godot_cef addon loaded?");
            return null;
        }

        SubViewportBrowser viewport = new()
        {
            Name = "browser",
            Size = size,
            RenderTargetUpdateMode = UpdateMode.Always,
            // Input only arrives through ForwardInput, never from the window.
            HandleInputLocally = true,
            // Keeps the page's own transparency (soft, semi-transparent note backgrounds)
            // instead of filling behind it with an opaque colour.
            TransparentBg = true,
        };

        // Properties first: the addon creates the browser when the node enters the tree.
        Control browser =
            ClassDB.Instantiate(CefClass).AsGodotObject() as Control
            ?? throw new InvalidOperationException($"{CefClass} didn't instantiate as a Control");
        browser.Name = "cef";
        browser.Size = size;
        browser.FocusMode = Control.FocusModeEnum.All;
        browser.Set("enable_accelerated_osr", false);
        browser.Set("preload_script", preloadScript);
        browser.Set("url", url);
        viewport.AddChild(browser);
        browser.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        viewport._browser = browser;
        viewport.ConnectBrowserSignals();
        return viewport;
    }

    // The addon's signals, turned into the plain C# events of IBrowser.
    void ConnectBrowserSignals()
    {
        _browser!.Connect("ipc_message", Callable.From<string>(m => Message?.Invoke(m)));
        _browser.Connect(
            "console_message",
            Callable.From<int, string, string, int>(
                (level, message, _, _) => Console?.Invoke(level, message)
            )
        );
        _browser.Connect(
            "load_finished",
            Callable.From<string, int>(
                (url, status) =>
                {
                    // Chromium saves its page zoom and shares it between all our pages. We
                    // never want one: it breaks the layout (see ForwardInput).
                    _browser?.Call("set_zoom_level", 0.0);
                    LoadFinished?.Invoke(url, status);
                }
            )
        );
        _browser.Connect(
            "load_error",
            Callable.From<string, int, string>(
                (url, code, text) => LoadError?.Invoke(url, code, text)
            )
        );
        _browser.Connect(
            "render_process_terminated",
            Callable.From<int, string>((status, message) => Crashed?.Invoke(status, message))
        );
    }

    public void Send(string message) => _browser?.Call("send_ipc_message", message);

    public void Eval(string code) => _browser?.Call("eval", code);

    // Viewport already has a PushInput, hence the different name.
    // Fallback if a SubViewport ever can't deliver something: gdcef also takes input on the
    // texture itself (CefTexture2D forward_mouse_button_event / forward_mouse_motion_event /
    // forward_key_event, positions in browser pixels), see git history of PlaneMeshGdcef.
    public void ForwardInput(InputEvent atPixel)
    {
        // Ctrl+wheel is Chromium's page zoom, which would rescale every page, for good.
        if (
            atPixel is InputEventMouseButton
            {
                CtrlPressed: true,
                ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown,
            }
        )
            return;
        PushInput(atPixel, true);
    }

    // Focus inside this SubViewport only: it doesn't take focus from the game's own UI.
    public void SetFocused(bool focused)
    {
        if (focused)
            _browser?.GrabFocus();
        else
            _browser?.ReleaseFocus();
    }
}

/* created at 2026-11-11, Wed, 06:45 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
