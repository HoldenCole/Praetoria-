using System.Reflection;
using System.Text.Json;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Each mark a page shows says what it means (docs/QOL_PLAYTEST.md, item 25: "opaque marks on house pages").</summary>
public class MarksTests
{
    /// <summary>Every person's mark the engine names (a constant ending in Char) and every one an event sets.</summary>
    private static IEnumerable<string> AllMarks()
    {
        foreach (var t in typeof(World).Assembly.GetTypes())
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.EndsWith("Char", StringComparison.Ordinal)))
                yield return (string)f.GetRawConstantValue()!;
        foreach (var file in Directory.EnumerateFiles(ContentLocator.FindContentDir(), "*.json", SearchOption.AllDirectories))
        {
            JsonDocument doc; try { doc = JsonDocument.Parse(File.ReadAllText(file)); } catch (JsonException) { continue; }
            using (doc) foreach (var flag in Set(doc.RootElement)) yield return flag;
        }
    }
    private static IEnumerable<string> Set(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            if (e.TryGetProperty("type", out var ty) && ty.ValueKind == JsonValueKind.String && ty.GetString() == "setCharFlag" && e.TryGetProperty("flag", out var fl) && fl.ValueKind == JsonValueKind.String
                && !(e.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.False))
                yield return fl.GetString()!;
            foreach (var p in e.EnumerateObject()) foreach (var x in Set(p.Value)) yield return x;
        }
        else if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) foreach (var y in Set(x)) yield return y;
    }

    [Fact]
    public void Every_mark_a_page_shows_has_a_sentence_of_its_own()
    {
        var missing = AllMarks().Distinct().Where(Marks.Shown).Where(f => !Marks.HasSentence(f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0, "marks with no sentence: " + string.Join(", ", missing));
        Assert.All(AllMarks().Distinct().Where(Marks.HasSentence), f => Assert.DoesNotContain("—", Marks.Tip(f)));
    }

    [Fact]
    public void Bookkeeping_is_not_shown_and_an_honour_is_said_in_words()
    {
        Assert.Equal(new[] { "feud", "wounded" }, Marks.Of(new[] { "wounded", "office:speaker", "command:front", "background:soldier", "standing_heard", "feud", "feud_asks_duel" }));
        Assert.Equal("honour: silver tongue", Marks.Label("honor:silver_tongue"));
        Assert.Contains("silver tongue", Marks.Tip("honor:silver_tongue"));
        Assert.StartsWith("Struck out of the line", Marks.Tip("struck_from_the_line"));
    }

    /// <summary>No tag of the engine's reaches a page as words made of itself ("tutorial rival" beside a senator's name, the price trend of
    /// 2026-12-24): after years of play, every mark anybody carries that is shown has a sentence somebody wrote.</summary>
    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_fallen_house")]
    [InlineData("the_borrowed_name")]
    public void Every_mark_shown_after_years_of_play_has_words_of_its_own(string start)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), 11UL); var c = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
        var tc = new Praetoria.Core.Systems.TurnController(w, c); var bare = new SortedSet<string>(StringComparer.Ordinal);
        for (int year = 0; year < 12 && !w.IsDynastyDead; year++)
        {
            foreach (var item in tc.BeginTurn().ToList()) if (tc.Offer(item).FirstOrDefault(o => o.Available) is { } pick) tc.Resolve(item, pick.Choice.Id);
            foreach (var p in w.Characters.Values) foreach (string f in Marks.Of(p.Flags)) if (!Marks.HasSentence(f)) bare.Add(f);
            tc.EndTurn();
        }
        Assert.Empty(bare);
    }
}
