using System.Text.RegularExpressions;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The browser client's style sheets are whole: every block that opens closes, and none closes that never opened. A brace
/// lost in a merge does not break the build; it folds every rule after it into the query above, where it no longer applies (the battle
/// window and the shipyard once lost all their styles this way, under a container query of the Military window's).</summary>
public class StylesheetTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }

    public static IEnumerable<object[]> Sheets()
    {
        string css = Path.Combine(Root(), "src", "Web", "wwwroot", "css");
        return Directory.GetFiles(css, "*.css", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => new object[] { Path.GetRelativePath(css, f).Replace('\\', '/') });
    }

    [Theory]
    [MemberData(nameof(Sheets))]
    public void Every_block_in_the_sheet_closes(string sheet)
    {
        string path = Path.Combine(Root(), "src", "Web", "wwwroot", "css", sheet.Replace('/', Path.DirectorySeparatorChar));
        string text = File.ReadAllText(path);
        // comments and strings out, newlines kept so a line number points at the place
        text = Regex.Replace(text, @"/\*.*?\*/", m => new string('\n', m.Value.Count(c => c == '\n')), RegexOptions.Singleline);
        text = Regex.Replace(text, "\"[^\"\\n]*\"|'[^'\\n]*'", "\"\"");
        var open = new Stack<int>(); int line = 1;
        foreach (char ch in text)
        {
            if (ch == '\n') line++;
            else if (ch == '{') open.Push(line);
            else if (ch == '}')
            {
                Assert.True(open.Count > 0, $"{sheet}: a block closes at line {line} that never opened");
                open.Pop();
            }
        }
        Assert.True(open.Count == 0, $"{sheet}: {open.Count} block(s) never close; the last opens at line {(open.Count > 0 ? open.Peek() : 0)}");
    }
}
