using System.Text.RegularExpressions;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The portraits (docs/ART_DIRECTION.md, "The modelled heads") are cut out and large, and the trim is the
/// metal the owner's trial settled on (docs/VISUAL_SYSTEM.md 2.9).</summary>
public class LooksTests
{
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content"))) d = d.Parent; return d!.FullName; }
    private static readonly string Www = Path.Combine(Root(), "src/Web/wwwroot");

    /// <summary>A head is cut out (the plate puts the house's wall behind it) and large enough for the largest plate on a dense screen:
    /// read from the header of each WebP (the extended kind: a flag for the alpha, then the width and the height).</summary>
    [Fact]
    public void EveryPortraitIsCutOutAndLarge()
    {
        var bad = Directory.GetFiles(Path.Combine(Www, "img/portraits"), "*.webp").Where(p =>
        {
            var b = new byte[30]; using (var f = File.OpenRead(p)) f.ReadExactly(b);
            int w = 1 + b[24] + (b[25] << 8) + (b[26] << 16), h = 1 + b[27] + (b[28] << 8) + (b[29] << 16);
            return System.Text.Encoding.ASCII.GetString(b, 12, 4) != "VP8X" || (b[20] & 0x10) == 0 || w < 700 || h < 700;
        }).Select(Path.GetFileName).ToList();
        Assert.True(bad.Count == 0, $"{bad.Count}: {string.Join(", ", bad.Take(8))}");
    }

    /// <summary>The trim is steel (docs/VISUAL_SYSTEM.md 2.9): the old brass is on nothing but the one thing to press.</summary>
    [Fact]
    public void TheOldBrassIsOnlyOnWhatIsPressed()
    {
        var css = Directory.GetFiles(Path.Combine(Www, "css"), "*.css", SearchOption.AllDirectories);
        var bad = css.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"([^{}]*)\{([^{}]*)\}").Where(m => Regex.IsMatch(m.Groups[2].Value, "#(c9a24a|a5813a|6f5020|dcbd72)", RegexOptions.IgnoreCase) && !Regex.IsMatch(m.Groups[1].Value, @"\.endturn|\.primary|\.begin\b|\.ac-end"))
            .Select(m => Path.GetFileName(f) + ": " + m.Groups[1].Value.Trim())).ToList();
        Assert.True(bad.Count == 0, string.Join("; ", bad.Take(8)));
    }
}
