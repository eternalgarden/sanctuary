/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Text.Json;

namespace Sanctuary.Common.Browser;

// A call from Godot into a page: the type's name is the page's window function, its
// properties are the one argument object. Ported from Source's IWebMethod, so callers never
// build JavaScript strings.
//
//   record SetNoteEditable(bool NoteEditable) : IWebMethod;
//   browser.Call(new SetNoteEditable(true));   // window.SetNoteEditable({"noteEditable":true})
//
// Each method lives with whoever owns the page (the scroll forest for the note page); one
// that several pages understand goes here in common.
public interface IWebMethod;

public static class WebMethodExtensions
{
    // Our UI's argument objects use JavaScript's camelCase.
    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    // A call before the page has loaded is lost; callers that care wait for LoadFinished.
    public static void Call(this IBrowser browser, IWebMethod method)
    {
        string json = JsonSerializer.Serialize(method, method.GetType(), Options);
        browser.Eval($"window.{method.GetType().Name}?.({json})");
    }
}

/* created at 2026-11-11, Wed, 07:23 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
