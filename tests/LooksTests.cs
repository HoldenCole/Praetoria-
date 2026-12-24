using System.Text.RegularExpressions;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The parts people are put together from (docs/ART_DIRECTION.md, "People in parts") are all there and fit, and the trim is the
/// metal the owner's trial settled on (docs/VISUAL_SYSTEM.md 2.9).</summary>
public class LooksTests
{
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content"))) d = d.Parent; return d!.FullName; }
    private static readonly string Www = Path.Combine(Root(), "src/Web/wwwroot");

    private static readonly string People = Path.Combine(Www, "img/people");
    private static readonly System.Text.Json.JsonDocument Parts = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(People, "people.json")));
    private static readonly FaceBook Book = FaceBook.Parse(File.ReadAllText(Path.Combine(People, "people.json")));
    private static bool Drawn(string part) => Parts.RootElement.GetProperty("at").TryGetProperty(part, out _);
    private static readonly string[] Bloods = { "african", "east_asian", "levantine", "mediterranean", "northern", "south_asian", "steppe" };

    /// <summary>Each part's picture is as large as its boxes say, read from the header of the WebP; a face has under it the eye, the iris and two pairs
    /// of brows; and the heads are drawn large enough for the largest plate on a dense screen.</summary>
    [Fact]
    public void EveryPartIsAsLargeAsItsBoxesSay()
    {
        var bad = new List<string>(); Assert.True(Parts.RootElement.GetProperty("size").GetInt32() >= 700);
        foreach (var p in Parts.RootElement.GetProperty("at").EnumerateObject())
        {
            var boxes = p.Value.EnumerateArray().Select(b => b.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList(); double k = p.Name.StartsWith("shade_") ? .5 : 1;
            int w = boxes.Max(b => b[2]), h = boxes.Max(b => b[4] + b[3]); var (pw, ph) = SizeOf(File.ReadAllBytes(Path.Combine(People, p.Name + ".webp")));
            if (pw != (int)(w * k) || ph != (int)(h * k)) bad.Add($"{p.Name}: {pw} by {ph}, not {w * k} by {h * k}");
            if (Regex.IsMatch(p.Name, "^[fm][a-z]{2}[0-9]_") && boxes.Count != 5) bad.Add(p.Name + ": " + boxes.Count + " pieces");
        }
        Assert.True(bad.Count == 0, $"{bad.Count}: {string.Join("; ", bad.Take(8))}");
    }
    private static (int, int) SizeOf(byte[] b)
    {
        string kind = System.Text.Encoding.ASCII.GetString(b, 12, 4);
        if (kind == "VP8X") return (1 + b[24] + (b[25] << 8) + (b[26] << 16), 1 + b[27] + (b[28] << 8) + (b[29] << 16));
        if (kind == "VP8L") { uint v = BitConverter.ToUInt32(b, 21); return ((int)(v & 0x3FFF) + 1, (int)(v >> 14 & 0x3FFF) + 1); }
        return ((b[26] | b[27] << 8) & 0x3FFF, (b[28] | b[29] << 8) & 0x3FFF);
    }

    /// <summary>Whatever the dice or the player choose, there is a picture of it: every person of every people at every age, and every choice the creator
    /// offers.</summary>
    [Fact]
    public void EveryLookIsDrawn()
    {
        var bad = new HashSet<string>(); void Need(string part) { if (!Drawn(part)) bad.Add(part); }
        void Check(Appearance l)
        {
            string k = l.Band == "child" ? "child" : l.Sex; Need(l.Face + "_" + l.Band); if (l.Mood != "calm") Need($"{l.Face}_{l.Band}_{l.Mood}");
            Need($"dress_{k}_{l.Dress}"); if (l.Rank > 0) Need($"rank_{k}_{l.Dress}_{l.Rank}"); if (l.Beard.Length > 0) Need("beard_" + l.Beard); if (l.Worn.Length > 0) Need($"worn_{k}_{l.Worn}"); if (l.Ears.Length > 0) Need($"worn_{k}_{l.Ears}");
            if (l.Hair != "bald") { Need($"hair_{k}_{l.Hair}"); Need($"shade_{k}_{l.Hair}"); } if (l.Scar) Need("scar_" + k);
        }
        foreach (var blood in Bloods) foreach (var sex in new[] { "female", "male" })
        {
            for (int i = 0; i < 60; i++) for (int age = 3; age < 95; age += 4)
                Check(Looks.Of(null, null, Book, $"p{i}{blood}", sex, age, blood, station: new Station(new[] { "none", "military", "law", "stewardship" }[i % 4], i % 7, i % 5 == 0))!);
            void Try(string key, int of) { for (int i = 0; i < of; i++) Check(Looks.Of(null, null, Book, "p", sex, 60, blood, $"{key}={i}")!); }
            Try("style", Looks.Hair(sex).Count); Try("beard", Looks.Beards.Length); Try("mood", Looks.Moods.Length); Try("dress", Looks.Dresses.Length); Try("ears", Looks.Ears.Length); Try("scar", 2); Try("shape", Looks.Shapes.Length);
        }
        foreach (var blood in Bloods.Append("")) foreach (var sex in new[] { "female", "male" }) foreach (int age in new[] { 0, 2 }) Need(Looks.Of(null, null, Book, "babe", sex, age, blood)!.Face);
        foreach (var sex in new[] { "female", "male" }) { Need($"worn_{sex}_laurel"); Need($"worn_{sex}_circlet"); Need($"dress_{sex}_furs"); }
        Assert.True(bad.Count == 0, $"{bad.Count}: {string.Join(", ", bad.OrderBy(x => x).Take(12))}");
    }

    /// <summary>Two brothers of a start share a painted face at the worst (there are three to a people), and are still not the same person twice:
    /// the Old Lion and Bastien (the price trend, 2026-12-24: "Aurel and Bastien are twins").</summary>
    [Fact]
    public void WhoSharesAFace_HasAHeadOfAnotherShape_OrOtherHair()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL); var cat = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir()).Ancestries; FaceCast.Settle(w, cat, Book);
        Appearance Of(string id) { var c = w.Char(id)!; return Looks.Of(w, cat, Book, c.Id, c.Sex, c.Age, Lineage.Of(w, cat, c))!; }
        var (aurel, bastien) = (Of("aurel_castellan"), Of("bastien_castellan"));
        Assert.True(aurel.Face != bastien.Face || aurel.Shape != bastien.Shape && aurel.Hair != bastien.Hair, $"{aurel} and {bastien}");
        var seen = FaceCast.Circle(w, cat).Where(m => m.Age >= FaceCast.ChildUntil).Select(m => Of(m.Id)).ToList(); int twins = seen.GroupBy(a => (a.Face, a.Shape, a.Hair, a.Band)).Sum(g => g.Count() - 1);
        Assert.True(twins * 20 <= seen.Count, $"{twins} of {seen.Count} are somebody else over again");
    }

    /// <summary>What the player chose is what is shown, at every age it can be: the hair is a grown person's, and a beard a man's.</summary>
    [Fact]
    public void AChoiceIsKept()
    {
        var face = new FaceSpec { Portrait = 1, Skin = 4, Hair = 4, Style = 3, Beard = 4, Eyes = 5, Brow = 1, Mood = 3, Dress = 2, Scar = true };
        foreach (int age in new[] { 24, 40, 58, 80 })
        {
            var l = Looks.Of(null, null, Book, "x", "male", age, "northern", face.Encode())!;
            Assert.Equal((Book.Painted("male", "northern")[1].Name, 4, "copper", Looks.Hair("male")[3].Key, "full", "blue", 2, "proud", "mantle", true), (l.Face, l.Tone, l.Hue, l.Hair, l.Beard, l.Eyes, l.Brow, l.Mood, l.Dress, l.Scar));
        }
        Assert.Equal("", Looks.Of(null, null, Book, "x", "male", 8, "northern", face.Encode())!.Beard);
        Assert.True(Looks.GreyAt("x", 39) == 0 && Looks.GreyAt("x", 62) > 0 && Looks.GreyAt("x", 95) == 2);
        // a look saved before the parts (a painted face by number, hair and beard by the old lists) still gives a person
        Assert.NotNull(Looks.Of(null, null, Book, "x", "female", 30, "levantine", "skin=6,hair=8,style=4,beard=1,scar=0,face=5"));
    }

    /// <summary>Clothes tell the service and the rank, and a child has its colouring from its parents.</summary>
    [Fact]
    public void ClothesTellTheService_AndChildrenTakeAfterTheirParents()
    {
        Appearance Of(string career, int rank, bool head = false) => Looks.Of(null, null, Book, "x", "male", 40, "northern", station: new Station(career, rank, head))!;
        Assert.Equal(("uniform", 3), (Of("military", 3).Dress, Of("military", 3).Rank)); Assert.Equal("armour", Of("military", 5).Dress); Assert.Equal("robe", Of("law", 1).Dress);
        Assert.Equal(("coat", 2), (Of("stewardship", 2).Dress, Of("stewardship", 2).Rank)); Assert.Equal("mantle", Of("stewardship", 3).Dress); Assert.Equal("head", Of("none", 0, true).Dress);
        var content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
        int same = 0, all = 0;
        foreach (var start in new[] { "the_old_lion", "the_imperial_court", "the_fallen_house" })
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), 7); FaceCast.Settle(w, content.Ancestries, Book);
            Appearance? At(Character c) => Looks.Of(w, content.Ancestries, Book, c.Id, c.Sex, Math.Max(c.Age, 20), Lineage.Of(w, content.Ancestries, c));
            foreach (var c in w.LivingCharacters().Where(c => c.Sex.Length > 0))
            {
                var parents = new[] { c.FatherId, c.MotherId }.Where(p => p.Length > 0).Select(w.Char).Where(p => p is { Sex.Length: > 0 }).Select(p => At(p!)!).ToList(); if (parents.Count == 0) continue;
                var l = At(c)!; all++; if (parents.Any(p => p.Eyes == l.Eyes) && parents.Any(p => p.Hue == l.Hue)) same++;
            }
        }
        Assert.True(all > 5); Assert.Equal(all, same);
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
