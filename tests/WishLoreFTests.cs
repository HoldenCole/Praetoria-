using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The setting's past (the players' wishes 6 and 15; docs/LORE.md): the old kings, the Republic after them, the Fallen House's
/// fall, the map's hints, the Signed Hand and the Clause of the Answer, put where a player meets them (the starts, the glossary, the map,
/// a few reports); no religion in any of it; and no region of Earth in the house's header or in the names of the ancestries.</summary>
public class WishLoreFTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }

    /// <summary>Words of religion: none of them in the setting's past, as the owner asked.</summary>
    private static readonly Regex Religion = new(@"\b(gods?|goddess|temples?|priests?|priestess|pray|prayers?|worship|faith|holy|sacred|divine|prophets?|prophecy|church|heaven|hell|blessed|pilgrims?|creed|clergy|shrines?|saints?)\b", RegexOptions.IgnoreCase);
    /// <summary>The regions and peoples of Earth the ancestries were named by: kept in the ids and the art's tags only.</summary>
    private static readonly Regex Earth = new(@"\b(Mediterranean|Northern|Levantine|African|Asian|Steppe|Earth|Europe\w*)\b");

    private static IEnumerable<string> Shown()
    {
        foreach (var id in Lore.Written) yield return Lore.PastOf(id);
        yield return Lore.Reach;
        foreach (var t in Content.Academy.Glossary.Where(t => t.Group == "The Reach's past")) { yield return t.Term; yield return t.Means; }
        foreach (var id in new[] { "how_the_house_fell", "the_unsigned_ledger", "a_letter_from_the_spire" })
        {
            var text = Content.Text(id)!; yield return text.Title; yield return text.Body; foreach (var c in text.Choices.Values) yield return c;
            foreach (var e in Content.Events.Single(x => x.Id == id).Choices.SelectMany(c => c.Effects)) if (e is Praetoria.Core.Events.LogEffect log) yield return log.Text;
        }
        foreach (var f in new[] { "old_capital", "deep_vaults", "old_ruins", "wreck_field" }) yield return Content.Holdings.Feature(f)!.Description;
        foreach (var a in Content.Ancestries.Defs) { yield return a.Name; yield return a.Note; }
    }

    [Fact]
    public void Every_written_start_has_a_past_and_the_Fallen_House_says_how_it_fell()
    {
        var starts = Directory.EnumerateFiles(Path.Combine(Root(), "content", "scenarios"), "*.json").Select(Path.GetFileNameWithoutExtension).ToHashSet();
        Assert.All(Lore.Written, id => Assert.Contains(id, starts));
        foreach (var id in starts.Where(id => !File.ReadAllText(Path.Combine(Root(), "content", "scenarios", id + ".json")).Contains("\"hidden\": true")))
            Assert.NotEqual(Lore.Reach, Lore.PastOf(id!));   // every start a player can choose has its own
        Assert.Equal(Lore.Reach, Lore.PastOf("custom_republic"));
        string fell = Lore.PastOf("the_fallen_house");
        foreach (var part in new[] { "Anvil's Rest", "Signed Hand", "Harrow", "Edric Voss", "two hundred" }) Assert.Contains(part, fell);
        Assert.Equal("House Voss held Anvil's Rest, the forge world, for four generations.", Lore.FirstOf("the_fallen_house"));
    }

    [Fact]
    public void The_Fallen_Houses_first_year_tells_how_it_fell_once_beside_the_years_report()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 7);
        Assert.Contains(FallenHouse.FellFlag, w.Protagonist!.Flags);
        var tc = new TurnController(w, Content, briefingBudget: 1);
        var first = tc.BeginTurn();
        Assert.Single(first, b => b.Fired.Def.Id == "how_the_house_fell");
        // beside the year's report, not in its place: the same start without the fall draws one report fewer
        var plain = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 7);
        plain.Protagonist!.Flags.Remove(FallenHouse.FellFlag);
        var without = new TurnController(plain, Content, briefingBudget: 1).BeginTurn();
        Assert.DoesNotContain(without, b => b.Fired.Def.Id == "how_the_house_fell");
        Assert.Equal(without.Count + 1, first.Count);
        var text = Content.Text("how_the_house_fell")!;
        Assert.Equal("How the House Fell", text.Title);
        Assert.Contains("Under the Signed Hand an order nobody signed is the head's own", text.Body);
        Assert.Equal(3, text.Choices.Count);
        // told once: the next year does not tell it again
        tc.EndTurn(); var second = tc.BeginTurn();
        Assert.DoesNotContain(second, b => b.Fired.Def.Id == "how_the_house_fell");
        // and another start never hears it
        var lion = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        Assert.DoesNotContain(new TurnController(lion, Content, briefingBudget: 1).BeginTurn(), b => b.Fired.Def.Id == "how_the_house_fell");
    }

    [Fact]
    public void The_glossary_and_the_map_carry_the_past()
    {
        var past = Content.Academy.Glossary.Where(t => t.Group == "The Reach's past").ToList();
        foreach (var term in new[] { "The seven ships", "The old kings", "A capital of the old kings", "The Ledger", "The Republic", "The Signed Hand", "The Clause of the Answer" })
            Assert.Contains(past, t => t.Term == term);
        Assert.Equal("The Signed Hand", Content.Academy.Find("signed hand")[0].Term);
        Assert.Contains("old kings", Content.Holdings.Feature("old_capital")!.Description);
        Assert.Contains("Ledger", Content.Holdings.Feature("deep_vaults")!.Description);
        Assert.Contains("Clause of the Answer", Content.Holdings.Feature("old_ruins")!.Description);
        Assert.Contains("Crown", Content.Holdings.Feature("wreck_field")!.Description);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        Assert.Contains("old kings", w.Galaxy!.Region("imperial_core")!.Description);
    }

    [Fact]
    public void The_past_has_no_religion_in_it_and_no_region_of_Earth()
    {
        foreach (var s in Shown())
        {
            Assert.False(Religion.IsMatch(s), "a word of religion in: " + s);
            Assert.False(Earth.IsMatch(s), "a word of Earth in: " + s);
            Assert.DoesNotContain("—", s);
        }
        string doc = File.ReadAllText(Path.Combine(Root(), "docs", "LORE.md"));
        // the doc names the Earth words only as the code's ids, in backticks; it names religion only to rule it out
        foreach (var line in doc.Split('\n').Where(l => !l.Contains('`') && !l.Contains("No religion") && !l.Contains("no religion") && !l.Contains("No Earth") && !l.Contains("Earth is never named")))
        {
            Assert.False(Religion.IsMatch(line), "a word of religion in docs/LORE.md: " + line);
            Assert.DoesNotContain("—", line);
        }
    }

    [Fact]
    public void The_ancestries_are_named_by_the_ships_and_the_header_names_none()
    {
        var ships = new[] { "Keel", "Constant", "Lodestar", "Tally", "Assay", "Wayfarer", "Outrider" };
        Assert.Equal(ships.OrderBy(x => x), Content.Ancestries.Defs.Select(a => a.Name).OrderBy(x => x));
        // the ids and the houses they are given stay as they were: the painter's tags
        Assert.Equal("Constant", Content.Ancestries.Name("mediterranean")); Assert.Equal("Lodestar", Content.Ancestries.Name("northern"));
        Assert.Equal("Outrider", Content.Ancestries.Name("steppe"));
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 7);
        Assert.Equal("northern", Lineage.Of(w, Content.Ancestries, w.Protagonist!));
        // the doc says which ship is which, and the header says none of it
        string doc = File.ReadAllText(Path.Combine(Root(), "docs", "LORE.md"));
        foreach (var ship in ships) Assert.Contains($"| The {ship} |", doc);
        string you = File.ReadAllText(Path.Combine(Root(), "src", "Web", "Components", "CharacterScreen.razor"));
        string card = File.ReadAllText(Path.Combine(Root(), "src", "Web", "Components", "ProfileCard.razor"));
        Assert.DoesNotContain("Ancestries.Name(", you); Assert.DoesNotContain("p.Ancestry", card);
    }
}
