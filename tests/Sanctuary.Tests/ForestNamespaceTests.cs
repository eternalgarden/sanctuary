/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Text.RegularExpressions;

namespace Sanctuary.Tests;

// Forests talk only through the river, so each has one namespace, Sanctuary.Forest.<Forest>,
// whatever its sub-folders. Code inside a forest never needs to name its own forest, so any
// mention of Sanctuary.Forest elsewhere in fillory (a using, a qualified name) is a reference
// across forests. Reads the source files, since namespaces and usings aren't in the assembly.
// The sandbox and these tests may reach into forests; they aren't checked.
public sealed partial class ForestNamespaceTests
{
    static readonly string Fillory = Path.Combine(FindSrc(), "fillory");
    static readonly string Forests = Path.Combine(Fillory, "forest");

    [GeneratedRegex(@"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline)]
    private static partial Regex NamespaceLine();

    [GeneratedRegex(@"Sanctuary\.Forest\.(\w+)")]
    private static partial Regex ForestName();

    public static TheoryData<string> ForestFolders()
    {
        TheoryData<string> data = new();
        foreach (string dir in Directory.GetDirectories(Forests))
            data.Add(Path.GetFileName(dir));
        return data;
    }

    [Theory]
    [MemberData(nameof(ForestFolders))]
    public void Every_file_of_a_forest_uses_its_one_namespace(string folder)
    {
        string expected = "Sanctuary.Forest." + Pascal(folder);
        List<string> wrong = [];

        foreach (string file in SourceFiles(Path.Combine(Forests, folder)))
        {
            Match match = NamespaceLine().Match(File.ReadAllText(file));
            string found = match.Success ? match.Groups[1].Value : "(none)";
            if (found != expected)
                wrong.Add($"{Relative(file)}: {found}");
        }

        Assert.True(wrong.Count == 0, $"Expected {expected} in:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void Nothing_in_fillory_names_another_forest()
    {
        List<string> found = [];

        foreach (string file in SourceFiles(Fillory))
        {
            string? own = OwnForest(file);
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                if (NamespaceLine().IsMatch(lines[i]))
                    continue;
                foreach (Match m in ForestName().Matches(lines[i]))
                    if (m.Groups[1].Value != own)
                        found.Add($"{Relative(file)}:{i + 1}: {lines[i].Trim()}");
            }
        }

        Assert.True(found.Count == 0, "References across forests:\n" + string.Join("\n", found));
    }

    // input_arbiter -> InputArbiter
    static string Pascal(string folder) =>
        string.Concat(folder.Split('_').Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    // The forest a file belongs to (Pascal case), or null outside forest/.
    static string? OwnForest(string file)
    {
        string relative = Path.GetRelativePath(Forests, file);
        return relative.StartsWith("..") ? null : Pascal(relative.Split(Path.DirectorySeparatorChar)[0]);
    }

    static IEnumerable<string> SourceFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories);

    static string Relative(string file) => Path.GetRelativePath(Fillory, file);

    // Up from the test binary to the repo's src/ (which holds fillory/).
    static string FindSrc()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string src = Path.Combine(dir.FullName, "src");
            if (Directory.Exists(Path.Combine(src, "fillory")))
                return src;
        }
        throw new DirectoryNotFoundException("src/fillory not found above the test binary.");
    }
}

/* created at 2026-12-10, Thu, 15:50 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
