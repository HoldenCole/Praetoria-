using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The looks on trial (docs/VISUAL_SYSTEM.md 2.9; docs/ART_DIRECTION.md, "The modelled heads"): every painted face has its picture
/// in every finish, so a finish never leaves a person without a face, and the page, Options and the switch name the same choices.</summary>
public class LooksTests
{
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content"))) d = d.Parent; return d!.FullName; }
    private static readonly string Www = Path.Combine(Root(), "src/Web/wwwroot");
    private static string Read(string p) => File.ReadAllText(Path.Combine(Root(), p));

    [Theory]
    [InlineData("engraved")]
    [InlineData("carved")]
    [InlineData("modelled")]
    public void EveryFaceIsThereInEveryFinish(string finish)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Www, "img/portraits/manifest.json")));
        var missing = doc.RootElement.GetProperty("faces").EnumerateObject()
            .SelectMany(f => f.Value.GetProperty("ages").EnumerateArray().Select(a => $"{f.Name}_{a.GetString()}.webp"))
            .Where(n => !File.Exists(Path.Combine(Www, "img/faces", finish, n))).ToList();
        Assert.True(missing.Count == 0, $"{finish}: {missing.Count} missing: {string.Join(", ", missing.Take(8))}");
    }

    [Fact]
    public void TheSwitchAndOptionsNameTheSameChoices()
    {
        string js = Read("src/Web/wwwroot/js/look.js"), set = Read("src/Web/Services/ClientSettings.cs"), lib = Read("src/Web/Services/PortraitLibrary.cs"), box = Read("src/Web/Components/SettingsBox.razor");
        string[] List(string s, string pattern) => Regex.Matches(Regex.Match(s, pattern).Groups[1].Value, "[\"']([a-z]+)[\"']").Select(m => m.Groups[1].Value).ToArray();
        var faces = List(lib, @"Finishes = \{([^}]*)\}"); var metals = List(set, @"Metals = \{([^}]*)\}");
        Assert.Equal(4, faces.Length); Assert.Equal(3, metals.Length);
        Assert.Equal(faces, List(js, @"FACES = \[([^\]]*)\]"));
        foreach (var m in metals) Assert.Matches($@"\n    {m}: ", js);
        foreach (var x in faces.Concat(metals)) Assert.Contains($"(\"{x}\", \"", box);
    }
}
