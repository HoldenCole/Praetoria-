using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The browser client needs nothing from the internet (docs/WEB_CLIENT.md, "Offline"; docs/STEAM_REVIEW.md 11). Offline, the
/// map was black (three.js came from jsDelivr) and the words were in the browser's plain faces (the fonts came from Google Fonts).
/// Both are now kept beside the game: these hold that the page loads nothing from another host, that the import map names files that
/// are there, with every file the game's scripts import and those import in turn, that every face the stylesheets name is declared
/// from a file that is there, and that each licence sits beside its files. tools/browser/offline.js checks the same in a browser with
/// every request to another host refused.</summary>
public class OfflineTests
{
    private static string Www()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory), "src", "Web", "wwwroot");
    }

    private static string Read(string rel) => File.ReadAllText(Path.Combine(Www(), rel));

    /// <summary>The page and its sheets and scripts name no resource on another host. (SVG's namespace is a name, not a request.)</summary>
    [Fact]
    public void ThePageLoadsNothingFromAnotherHost()
    {
        var www = Www();
        var html = Read("index.html");
        foreach (Match m in Regex.Matches(html, "<(?:link|script|img|iframe|source)\\b[^>]*\\b(?:href|src)=\"([^\"]+)\""))
            Assert.False(Regex.IsMatch(m.Groups[1].Value, "^(?:[a-z]+:)?//", RegexOptions.IgnoreCase), "index.html loads " + m.Groups[1].Value + " from another host");
        foreach (var css in Directory.GetFiles(Path.Combine(www, "css"), "*.css", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(css), name = Path.GetRelativePath(www, css);
            Assert.DoesNotMatch("@import", text);
            foreach (Match m in Regex.Matches(text, "url\\(\\s*['\"]?([^'\")]+)"))
                Assert.False(Regex.IsMatch(m.Groups[1].Value, "^(?:https?:)?//", RegexOptions.IgnoreCase), name + " loads " + m.Groups[1].Value + " from another host");
        }
        foreach (var js in Directory.GetFiles(Path.Combine(www, "js"), "*.js", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(js), name = Path.GetRelativePath(www, js);
            Assert.False(Regex.IsMatch(text, "(?:\\bfrom\\s*|\\bimport\\s*\\(\\s*|\\bfetch\\s*\\(\\s*)['\"`](?:https?:)?//"), name + " imports or fetches from another host");
        }
    }

    /// <summary>The import map points three and its addons at the files kept in js/vendor/three, and every module the game's scripts
    /// import from them is there, with every module those import in turn.</summary>
    [Fact]
    public void EveryModuleTheMapsAndRoomsImportIsKeptInTheGame()
    {
        var www = Www();
        var html = Read("index.html");
        var map = Regex.Match(html, "<script type=\"importmap\">(.*?)</script>", RegexOptions.Singleline);
        Assert.True(map.Success, "index.html has an import map");
        var imports = JsonDocument.Parse(map.Groups[1].Value).RootElement.GetProperty("imports");
        string Local(string name)
        {
            string url = imports.GetProperty(name).GetString()!;
            Assert.StartsWith("./", url);   // a URL-like address, resolved against the page's base (GitHub Pages rewrites <base href>)
            return Path.Combine(www, url[2..].Replace('/', Path.DirectorySeparatorChar));
        }
        string three = Local("three"), addons = Local("three/addons/");
        Assert.True(File.Exists(three), "three is at " + three);
        Assert.True(Directory.Exists(addons), "the addons are at " + addons);

        var queue = new Queue<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var js in Directory.GetFiles(Path.Combine(www, "js"), "*.js"))
            foreach (Match m in Regex.Matches(File.ReadAllText(js), "from\\s+'three/addons/([^']+)'"))
                queue.Enqueue(Path.GetFullPath(Path.Combine(addons, m.Groups[1].Value)));
        Assert.True(queue.Count >= 6, "the game's scripts import " + queue.Count + " addons");
        while (queue.Count > 0)
        {
            var file = queue.Dequeue();
            if (!seen.Add(file)) continue;
            Assert.True(File.Exists(file), "an addon the game needs is missing: " + Path.GetRelativePath(www, file));
            foreach (Match m in Regex.Matches(File.ReadAllText(file), "(?:from|import)\\s+'([^']+)'"))
            {
                string spec = m.Groups[1].Value;
                if (spec == "three") continue;
                Assert.True(spec.StartsWith("./", StringComparison.Ordinal) || spec.StartsWith("../", StringComparison.Ordinal), Path.GetFileName(file) + " imports " + spec + ", which the import map does not name");
                queue.Enqueue(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, spec)));
            }
        }
        Assert.True(File.Exists(Path.Combine(www, "js", "vendor", "three", "LICENSE")), "three.js's licence is beside it");
    }

    /// <summary>The page links the local font sheet; each of the three faces the tokens name is declared there, at each weight and
    /// style the game asks for, from a file that is there; and each family's licence is beside the files.</summary>
    [Fact]
    public void EveryFaceIsDeclaredFromAFileKeptInTheGame()
    {
        var www = Www();
        Assert.Contains("href=\"css/fonts.css\"", Read("index.html"));
        var sheet = Read("css/fonts.css");
        var faces = Regex.Matches(sheet, "@font-face\\s*\\{([^}]*)\\}").Select(m => m.Groups[1].Value).ToList();
        var declared = new HashSet<string>();
        foreach (var f in faces)
        {
            string family = Regex.Match(f, "font-family:\\s*'([^']+)'").Groups[1].Value, style = Regex.Match(f, "font-style:\\s*(\\w+)").Groups[1].Value,
                   weight = Regex.Match(f, "font-weight:\\s*(\\d+)").Groups[1].Value, src = Regex.Match(f, "url\\(([^)]+)\\)").Groups[1].Value;
            Assert.True(File.Exists(Path.GetFullPath(Path.Combine(www, "css", src))), $"{family} {weight} {style} is declared from {src}, which is not there");
            Assert.EndsWith(".woff2", src);
            declared.Add($"{family} {weight} {style}");
        }
        // what the Google Fonts link this replaces asked for (docs/VISUAL_SYSTEM.md 2.3)
        foreach (var want in new[] { "Alegreya 400 normal", "Alegreya 500 normal", "Alegreya 700 normal", "Alegreya 400 italic", "Cinzel 500 normal", "Cinzel 600 normal",
                                     "Cinzel 700 normal", "IBM Plex Sans 400 normal", "IBM Plex Sans 500 normal", "IBM Plex Sans 600 normal", "IBM Plex Sans 400 italic" })
            Assert.Contains(want, declared);
        // the tokens name these three families first, and the digits of Cinzel come from a file that is there too (app.css)
        var app = Read("css/app.css");
        Assert.Matches("--f-display:\\s*'Cinzel Figures', 'Cinzel'", app);
        Assert.Matches("--f-prose:\\s*'Alegreya'", app);
        Assert.Matches("--f-ui:\\s*'IBM Plex Sans'", app);
        foreach (Match m in Regex.Matches(app, "url\\((\\.\\./fonts/[^)]+)\\)"))
            Assert.True(File.Exists(Path.GetFullPath(Path.Combine(www, "css", m.Groups[1].Value))), "app.css names " + m.Groups[1].Value + ", which is not there");
        foreach (var licence in new[] { "OFL-Alegreya.txt", "OFL-Cinzel.txt", "OFL-IBMPlexSans.txt" })
            Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", File.ReadAllText(Path.Combine(www, "fonts", licence)));
    }
}
