/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Collections;
using System.Collections.Immutable;

namespace Sanctuary.Blood.Notes;

// Elements keyed by kind, so "one per kind" holds by construction. Sorted by kind, so files
// are written in a stable order. Compares by value, so a Note record compares by value too.
public sealed class ElementSet : IEquatable<ElementSet>, IReadOnlyCollection<Element>
{
    public static readonly ElementSet Empty = new(ImmutableSortedDictionary<string, Element>.Empty);

    readonly ImmutableSortedDictionary<string, Element> _byKind;

    ElementSet(ImmutableSortedDictionary<string, Element> byKind) => _byKind = byKind;

    public static ElementSet Of(params Element[] elements) =>
        elements.Aggregate(Empty, (set, e) => set.Has(e.Kind)
            ? throw new ArgumentException($"Two elements of kind '{e.Kind}'.")
            : set.With(e));

    public int Count => _byKind.Count;

    public bool Has(string kind) => _byKind.ContainsKey(kind);

    public T? Get<T>() where T : Element => _byKind.Values.OfType<T>().FirstOrDefault();

    // Adds the element, or replaces the one of the same kind.
    public ElementSet With(Element element) => new(_byKind.SetItem(element.Kind, element));

    public ElementSet Without(string kind) => new(_byKind.Remove(kind));

    public IEnumerator<Element> GetEnumerator() => _byKind.Values.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(ElementSet? other) =>
        other is not null
        && Count == other.Count
        && _byKind.All(kv => other._byKind.TryGetValue(kv.Key, out Element? e) && kv.Value.Equals(e));

    public override bool Equals(object? obj) => Equals(obj as ElementSet);

    public override int GetHashCode() =>
        _byKind.Aggregate(Count, (hash, kv) => HashCode.Combine(hash, kv.Key, kv.Value));

    public override string ToString() => $"[{string.Join(", ", _byKind.Values)}]";
}

/* created at 2026-11-03, Tue, 11:51 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
