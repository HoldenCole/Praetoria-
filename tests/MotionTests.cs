using System.Text.RegularExpressions;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Motion in the browser client (docs/STEAM_REVIEW.md 9, "Nothing moves"; docs/VISUAL_SYSTEM.md 2.8 and 3.12; docs/WEB_CLIENT.md,
/// "Settings" and "The loading screen"). The movement itself is checked in a browser by tools/browser/motion.js; these hold what can be
/// read from the client's own files: every button part of the shared parts presses (and lifts) in the one shared sheet, never when it is
/// disabled or locked; the motion sheet is linked last, so a part's pressed state wins over a window's own hover; the timings are tokens,
/// written once and the same in the visual system's document; Reduced turns them off; the ceremony's listeners can never refuse or stop
/// an event, so no key the game reads is lost to it; and a counting figure never has its own text written by the script.</summary>
public class MotionTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }
    private static string Read(string rel) => File.ReadAllText(Path.Combine(Root(), rel.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>The style rules of a sheet as (selector, declarations), the rules inside @media and @supports included.</summary>
    private static List<(string sel, string body)> Rules(string css)
    {
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        var rules = new List<(string, string)>();
        void Parse(string s)
        {
            int i = 0;
            while (i < s.Length)
            {
                int open = s.IndexOf('{', i); if (open < 0) break;
                int depth = 1, k = open + 1;
                while (k < s.Length && depth > 0) { if (s[k] == '{') depth++; else if (s[k] == '}') depth--; k++; }
                string prelude = s[i..open].Split(';', '}').Last().Trim(), body = s[(open + 1)..(k - 1)];
                if (prelude.StartsWith("@media") || prelude.StartsWith("@supports")) Parse(body);
                else if (!prelude.StartsWith("@")) rules.Add((prelude, body));
                i = k;
            }
        }
        Parse(css);
        return rules;
    }

    /// <summary>The selectors of a rule, split at its top-level commas (a comma inside :is() or :not() stays).</summary>
    private static IEnumerable<string> Selectors(string selector)
    {
        int depth = 0, start = 0;
        for (int i = 0; i < selector.Length; i++)
        {
            if (selector[i] == '(') depth++; else if (selector[i] == ')') depth--;
            else if (selector[i] == ',' && depth == 0) { yield return selector[start..i].Trim(); start = i + 1; }
        }
        yield return selector[start..].Trim();
    }

    // the button parts the review named (Plate, the roundel, the top bar's menu items, the rail's buttons, the tabs, PickTile and PickCard,
    // the Select part, the event window's answers, End Year), each with what makes it pressed and what keeps a part that cannot be used
    // from pressing (disabled, locked, full, the tab already chosen)
    public static IEnumerable<object[]> Parts() => new[]
    {
        new object[] { "Plate", ".ui-btn:active", new[] { ":not(:disabled)", ":not(.off)" } },
        new object[] { "the roundel", ".ui-round:active", new[] { ":not(:disabled)" } },
        new object[] { "the top bar's menu items", ".topbar .tb-item:active", Array.Empty<string>() },
        new object[] { "the rail's buttons", ".rail .sock:active", Array.Empty<string>() },
        new object[] { "the tabs", ".ui-tab:active", new[] { ":not(.on)" } },
        new object[] { "PickTile", ".ui-pick:active", new[] { ":not(.off)", ":not(.full)" } },
        new object[] { "PickCard", ".ui-card:active", new[] { ":not(.off)" } },
        new object[] { "the Select part", ".ui-select-btn:active", Array.Empty<string>() },
        new object[] { "the Select part's options", ".ui-menu button:active", Array.Empty<string>() },
        new object[] { "the event window's answers", ".ev-ch.choice:active", new[] { ":not(.locked)" } },
        new object[] { "End Year", ".endturn:active .med", Array.Empty<string>() },
    };

    /// <summary>Every button part presses in the shared motion sheet, not screen by screen: held, it goes down (a translate, or what is on it
    /// moved down inside it) into a deeper bevel (an inset shadow); and a part that cannot be used is kept out of it.</summary>
    [Theory]
    [MemberData(nameof(Parts))]
    public void EveryButtonPartPresses(string part, string pressed, string[] notWhen)
    {
        var rules = Rules(Read("src/Web/wwwroot/css/motion.css"));
        string Bare(string s) => Regex.Replace(s, @":not\((?:[^()]|\([^()]*\))*\)", "");
        var mine = rules.Where(r => Selectors(r.sel).Any(s => Bare(s).StartsWith(pressed, StringComparison.Ordinal))).ToList();
        Assert.True(mine.Count > 0, $"{part}: no pressed rule ({pressed}) in css/motion.css");
        string body = string.Join(";", mine.Select(r => r.body));
        Assert.True(Regex.IsMatch(body, @"\btranslate:|translateY\(|padding-top:"), $"{part}: held, it does not go down");
        Assert.True(Regex.IsMatch(body, @"inset 0 \d+px") || pressed.Contains(".rail .sock") && body.Contains("scale"), $"{part}: held, its bevel does not deepen");
        foreach (var not in notWhen)
            Assert.True(mine.Any(r => Selectors(r.sel).Any(s => Bare(s).StartsWith(pressed, StringComparison.Ordinal) && s.Contains(not))), $"{part}: its pressed rule does not leave out {not}");
    }

    /// <summary>Each of them lifts a little under the pointer (or lifts what is on it): the same sheet, the same token.</summary>
    [Theory]
    [InlineData(".ui-btn:hover")]
    [InlineData(".ui-round:hover")]
    [InlineData(".rail .sock:hover > .icon")]
    [InlineData(".ui-tab:hover")]
    [InlineData(".ui-pick:hover")]
    [InlineData(".ui-card:hover")]
    [InlineData(".ui-select-btn:hover")]
    [InlineData(".ev-ch.choice:hover")]
    [InlineData(".endturn:hover .med")]
    public void EveryButtonPartLifts(string hovered)
    {
        var rules = Rules(Read("src/Web/wwwroot/css/motion.css"));
        var lifts = rules.Where(r => r.body.Contains("var(--lift)") && Selectors(r.sel).Any(s => s.StartsWith(hovered, StringComparison.Ordinal))).ToList();
        Assert.True(lifts.Count > 0, $"{hovered}: no lift (var(--lift)) under the pointer in css/motion.css");
    }

    /// <summary>The motion sheet is the last sheet the page links (its pressed states win over a window's hover of the same weight), the loading
    /// screen's sheet is linked, and the motion script is loaded before Blazor starts.</summary>
    [Fact]
    public void TheMotionSheetIsLinkedLastAndItsScriptBeforeBlazor()
    {
        string html = Read("src/Web/wwwroot/index.html");
        var sheets = Regex.Matches(html, "<link href=\"(css/[^\"]+)\" rel=\"stylesheet\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal("css/motion.css", sheets.Last());
        Assert.Contains("css/win/loading.css", sheets);
        int motion = html.IndexOf("<script src=\"js/motion.js\"></script>", StringComparison.Ordinal), blazor = html.IndexOf("_framework/blazor.webassembly.js", StringComparison.Ordinal);
        Assert.True(motion > 0 && motion < blazor, "js/motion.js is loaded before Blazor");
    }

    /// <summary>The timings and the curves are tokens on :root, written once; docs/VISUAL_SYSTEM.md 2.8 gives each with the same value.</summary>
    [Fact]
    public void TheTokensAreWrittenOnceAndAsTheDocumentSays()
    {
        string css = Read("src/Web/wwwroot/css/motion.css"), doc = Read("docs/VISUAL_SYSTEM.md");
        var root = Rules(css).First(r => r.sel == ":root").body;
        var tokens = Regex.Matches(root, @"(--(?:mo|ease)-[a-z]+|--lift|--press):\s*([^;]+);").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());
        Assert.True(tokens.Count >= 10, "the motion tokens on :root");
        int at = doc.IndexOf("### 2.8 Motion", StringComparison.Ordinal);
        Assert.True(at > 0, "docs/VISUAL_SYSTEM.md has a section 2.8 Motion");
        string section = doc[at..doc.IndexOf("\n## ", at, StringComparison.Ordinal)];
        foreach (var (name, value) in tokens)
            Assert.True(section.Contains($"`{name}` | `{value}`"), $"docs/VISUAL_SYSTEM.md 2.8 does not give {name} as {value}");
        // nothing else in the sheets writes a motion timing of its own: the scripts read the same tokens
        foreach (var js in new[] { "src/Web/wwwroot/js/motion.js", "src/Web/wwwroot/js/space.js" })
            Assert.Contains("--mo-", Read(js));
    }

    /// <summary>Reduced (Options, or the system's own preference until the player chooses): every timing at once and no lift; the page sets it
    /// on &lt;html&gt; from the setting kept in this browser and from the system.</summary>
    [Fact]
    public void ReducedTurnsTheMotionOff()
    {
        string css = Read("src/Web/wwwroot/css/motion.css"), html = Read("src/Web/wwwroot/index.html");
        var reduced = Rules(css).First(r => r.sel == "html[data-motion=\"reduced\"]").body;
        var root = Rules(css).First(r => r.sel == ":root").body;
        foreach (Match m in Regex.Matches(root, @"(--mo-[a-z]+):")) Assert.Contains(m.Groups[1].Value + ": 0ms", reduced);
        Assert.Contains("--lift: 0px", reduced);
        Assert.Contains("prefers-reduced-motion: reduce", html);
        Assert.Contains("s.motion === 'reduced'", html);
        Assert.Contains("documentElement.dataset.motion", html);
        // the ceremony, the counting and the gliding each ask whether it is reduced
        Assert.Contains("reduced()", Read("src/Web/wwwroot/js/motion.js"));
        Assert.Contains("dataset.motion === 'reduced'", Read("src/Web/wwwroot/js/space.js"));
    }

    /// <summary>The ceremony never takes a key or a click from the game: its listeners are passive and nothing in the script refuses or stops
    /// an event. And a counting figure's own text is never written: the count is drawn over it from an attribute.</summary>
    [Fact]
    public void TheScriptNeverStopsAnEventNorWritesAFigure()
    {
        string js = Read("src/Web/wwwroot/js/motion.js");
        foreach (var never in new[] { "preventDefault", "stopPropagation", "stopImmediatePropagation", "nodeValue =", "innerText =", ".data =" })
            Assert.DoesNotContain(never, js);
        foreach (Match m in Regex.Matches(js, @"addEventListener\('(pointerdown|keydown)'[^\n]*"))
            Assert.Contains("passive: true", m.Value);
        // the one text it writes is its own: the two lines of the year rolling over on the date plate
        Assert.Single(Regex.Matches(js, @"\.textContent\s*=(?!=)"));
        Assert.Contains("dataset.count =", js);
        Assert.Contains("content: attr(data-count)", Read("src/Web/wwwroot/css/motion.css"));
    }

    /// <summary>The Options row for the motion: Full and Reduced, kept as `motion` in praetoria.settings (ClientSettings), and said in plain words.</summary>
    [Fact]
    public void OptionsHasTheMotionRow()
    {
        string box = Read("src/Web/Components/SettingsBox.razor"), settings = Read("src/Web/Services/ClientSettings.cs");
        Assert.Contains("data-set-motion", box);
        Assert.Contains("<b>Motion</b>", box);
        Assert.Contains("data-motion=\"full\"", box); Assert.Contains("data-motion=\"reduced\"", box);
        Assert.Contains(">Full</button>", box); Assert.Contains(">Reduced</button>", box);
        Assert.Contains("\"motion\"", settings);
        Assert.Contains("\"full\" or \"reduced\"", settings);
    }
}
