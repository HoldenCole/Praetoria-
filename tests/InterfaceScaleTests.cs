using System.Text.RegularExpressions;
using Praetoria.Core.Presentation;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The interface's size (docs/WEB_CLIENT.md, "Settings"; Core's <see cref="InterfaceScale"/>): the size that fits each of the
/// common screens tools/browser/sizes.js checks, what a screen holds, a choice kept within it, the old text size read as a size, and
/// the page's own copy of the rule (<c>praetoriaScale</c> in src/Web/wwwroot/index.html), which sets the size before Blazor starts and
/// must agree with the Options that describe it.</summary>
public class InterfaceScaleTests
{
    [Theory]
    // the five screens of docs/STEAM_REVIEW.md item 12: 100 percent up to 1366 by 768 (smaller would put the text under its 12px floor,
    // and the layouts hold there), then the share of the screen the interface was drawn to take at 1600 by 1000
    [InlineData(1280, 720, 100)]
    [InlineData(1280, 800, 100)]
    [InlineData(1366, 768, 100)]
    [InlineData(1920, 1080, 110)]
    [InlineData(2560, 1440, 145)]
    // others: the drawn size itself, a tall 16:10, a 4K screen (at most 150), a laptop at 125 percent (1920 by 1080 seen as 1536 by 864),
    // a screen narrower than it is tall in proportion (the width decides), a small screen that holds only 80 or 90, a phone (100: the
    // narrow layouts take over)
    [InlineData(1600, 1000, 100)]
    [InlineData(1920, 1200, 120)]
    [InlineData(3840, 2160, 150)]
    [InlineData(1536, 864, 100)]
    [InlineData(1280, 1024, 100)]
    [InlineData(1024, 600, 80)]
    [InlineData(1200, 700, 90)]
    [InlineData(390, 844, 100)]
    public void FitsTheScreen(int width, int height, int percent) => Assert.Equal(percent, InterfaceScale.Fit(width, height));

    [Theory]
    [InlineData(1280, 720, 100)]
    [InlineData(1280, 800, 100)]
    [InlineData(1366, 768, 105)]
    [InlineData(1920, 1080, 150)]
    [InlineData(2560, 1440, 150)]
    [InlineData(1600, 900, 125)]
    [InlineData(1024, 600, 80)]
    public void HoldsWhatTheScreenHas(int width, int height, int percent)
    {
        Assert.Equal(percent, InterfaceScale.Hold(width, height));
        // at that size the screen, counted in the interface's own pixels, is still the least it is laid out for
        Assert.True(width * 100.0 / percent >= InterfaceScale.LeastWidth - 1e-6 && height * 100.0 / percent >= InterfaceScale.LeastHeight - 1e-6);
    }

    [Fact]
    public void TheFitNeverOutgrowsWhatTheScreenHolds()
    {
        for (int w = 800; w <= 3840; w += 40)
            for (int h = 480; h <= 2160; h += 30)
            {
                int fit = InterfaceScale.Fit(w, h), hold = InterfaceScale.Hold(w, h);
                Assert.InRange(fit, InterfaceScale.Min, InterfaceScale.Max);
                Assert.True(fit % 5 == 0, $"{w}x{h}: {fit} is not a step of 5");
                if (hold >= InterfaceScale.Min) Assert.True(fit <= hold, $"{w}x{h}: fits at {fit} but holds {hold}");
                else Assert.Equal(100, fit);
            }
    }

    [Theory]
    [InlineData(150, 1366, 768, 105)]   // a choice the screen cannot hold is shown as large as it can be
    [InlineData(80, 1920, 1080, 80)]
    [InlineData(125, 1920, 1080, 125)]
    [InlineData(125, 1280, 720, 100)]
    [InlineData(150, 390, 844, 150)]    // a phone holds less than 80 at any size: the choice stands and the narrow layouts take over
    public void AChoiceIsKeptWithinTheScreen(int chosen, int width, int height, int applied) => Assert.Equal(applied, InterfaceScale.Applied(chosen, width, height));

    [Fact]
    public void NoChoiceFitsTheScreen() => Assert.Equal(InterfaceScale.Fit(2560, 1440), InterfaceScale.Applied(null, 2560, 1440));

    [Theory]
    [InlineData("{\"scale\":125}", 125)]
    [InlineData("{\"scale\":110,\"text\":\"larger\"}", 110)]
    [InlineData("{\"scale\":null,\"text\":\"larger\"}", null)]   // fit the screen, chosen after the old text size: the old size is not read again
    [InlineData("{\"scale\":\"130\"}", 130)]
    [InlineData("{\"scale\":400}", null)]
    [InlineData("{\"scale\":60}", null)]
    [InlineData("{\"text\":\"small\",\"enterEnds\":true}", 90)]   // the old text size, kept by a browser that chose one
    [InlineData("{\"text\":\"large\"}", 110)]
    [InlineData("{\"text\":\"larger\"}", 120)]
    [InlineData("{\"text\":\"normal\",\"numberKeys\":false}", null)]   // Normal was the default: no choice
    [InlineData("{\"text\":\"huge\"}", null)]
    [InlineData("{}", null)]
    [InlineData("", null)]
    [InlineData("not json", null)]
    [InlineData("[1,2]", null)]
    public void TheChoiceIsReadFromTheSettings(string json, int? chosen) => Assert.Equal(chosen, InterfaceScale.Chosen(json));

    [Fact]
    public void TheStepsRunFrom80To150()
    {
        Assert.Equal(InterfaceScale.Min, InterfaceScale.Steps[0]);
        Assert.Equal(InterfaceScale.Max, InterfaceScale.Steps[^1]);
        Assert.Contains(100, InterfaceScale.Steps);
        Assert.Equal(InterfaceScale.Steps.OrderBy(s => s), InterfaceScale.Steps);
        Assert.Equal(15.0, InterfaceScale.RootAt(100));
        Assert.Equal(21.75, InterfaceScale.RootAt(145));
    }

    /// <summary>The page applies the size before Blazor starts (index.html, <c>praetoriaScale</c>): its numbers and its rounding are the
    /// rule's, and every breakpoint class the stylesheets read is one the page sets.</summary>
    [Fact]
    public void ThePageCarriesTheSameRule()
    {
        string root = Root(), html = File.ReadAllText(Path.Combine(root, "src/Web/wwwroot/index.html"));
        var s = Regex.Match(html, @"const S = \{ root: (\d+), min: (\d+), max: (\d+), drawn: \[(\d+), (\d+)\], least: \[(\d+), (\d+)\] \}");
        Assert.True(s.Success, "index.html: praetoriaScale's numbers not found");
        Assert.Equal(new[] { InterfaceScale.RootPx, InterfaceScale.Min, InterfaceScale.Max, InterfaceScale.DrawnWidth, InterfaceScale.DrawnHeight, InterfaceScale.LeastWidth, InterfaceScale.LeastHeight },
            Enumerable.Range(1, 7).Select(i => int.Parse(s.Groups[i].Value)).ToArray());
        var old = Regex.Match(html, @"OLD = \{ small: (\d+), large: (\d+), larger: (\d+) \}");
        Assert.True(old.Success, "index.html: the old text sizes not found");
        Assert.Equal(new[] { InterfaceScale.OldTextSizes["small"], InterfaceScale.OldTextSizes["large"], InterfaceScale.OldTextSizes["larger"] }, Enumerable.Range(1, 3).Select(i => int.Parse(old.Groups[i].Value)).ToArray());
        // the same rounding: to the nearest 5 with a half going up, and down to a 5 with a hair's grace
        Assert.Contains("near5 = x => Math.floor(x / 5 + 0.5) * 5", html);
        Assert.Contains("down5 = x => Math.floor(x / 5 + 1e-9) * 5", html);

        // the classes the stylesheets read are the classes the page sets
        var w = Regex.Match(html, @"const W = \[([\d, ]+)\], H = \[([\d, ]+)\]");
        Assert.True(w.Success, "index.html: the breakpoint lists not found");
        var set = w.Groups[1].Value.Split(',').Select(x => "ui-w" + x.Trim()).Concat(w.Groups[2].Value.Split(',').Select(x => "ui-h" + x.Trim())).ToHashSet();
        var sheets = Directory.GetFiles(Path.Combine(root, "src/Web/wwwroot/css"), "*.css", SearchOption.AllDirectories);
        var read = sheets.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\.(ui-[wh]\d+)\b").Select(m => (file: Path.GetFileName(f), cls: m.Groups[1].Value))).ToList();
        Assert.NotEmpty(read);
        foreach (var (file, cls) in read) Assert.True(set.Contains(cls), $"{file} reads {cls}, which index.html never sets");
    }

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }
}
