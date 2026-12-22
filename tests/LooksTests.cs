using System.Text.RegularExpressions;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The portraits (docs/ART_DIRECTION.md, "The modelled heads") are cut out and large, and the metal on trial (docs/VISUAL_SYSTEM.md
/// 2.9) is named the same by the page, by Options and by the switch.</summary>
public class LooksTests
{
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content"))) d = d.Parent; return d!.FullName; }
    private static readonly string Www = Path.Combine(Root(), "src/Web/wwwroot");
    private static string Read(string p) => File.ReadAllText(Path.Combine(Root(), p));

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

    [Fact]
    public void TheSwitchAndOptionsNameTheSameChoices()
    {
        string js = Read("src/Web/wwwroot/js/look.js"), set = Read("src/Web/Services/ClientSettings.cs"), box = Read("src/Web/Components/SettingsBox.razor");
        string[] List(string s, string pattern) => Regex.Matches(Regex.Match(s, pattern).Groups[1].Value, "[\"']([a-z]+)[\"']").Select(m => m.Groups[1].Value).ToArray();
        var metals = List(set, @"Metals = \{([^}]*)\}");
        Assert.Equal(3, metals.Length);
        foreach (var m in metals) Assert.Matches($@"\n    {m}: ", js);
        foreach (var x in metals) Assert.Contains($"(\"{x}\", \"", box);
    }
}
