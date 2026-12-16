using Praetoria.Core.Events;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the New Man playthrough of 2026-12-16 found in its courts: the clerk said "It was not law" of a praetor who had ruled on the
/// law, as the report under it said.</summary>
public class NewManFindingsTests
{
    private static World Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_new_man"), 7);
        return w;
    }

    [Theory]
    [InlineData(LadderSystem.LawHow, "It was the law")]
    [InlineData(LadderSystem.DoubtfulHow, "The law could have gone either way")]
    [InlineData(LadderSystem.BentHow, "It was not law")]
    [InlineData(LadderSystem.PraetorTermsHow, "Half is not nothing")]
    public void A_suit_lost_is_said_by_how_the_praetor_ruled(string how, string said)
    {
        var w = Start(); var mine = w.Protagonist!.HouseId;
        var them = w.Houses.Values.First(h => h.Id != mine && !World.Outsider(h.Id)).Id;
        w.WorldFlags.Add("case_lost");
        w.Judgments.Add(new JudgmentRecord { Turn = w.Turn, Kind = "suit", WinnerId = them, LoserId = mine, Sum = 10, Set = 10, Matter = "debt", How = how, Judge = "Octavia Marrow" });
        var line = Said.CourtPleaderSays(w);
        Assert.Contains($"“{said},”", line);
        if (how != LadderSystem.BentHow) Assert.DoesNotContain("It was not law", line);
        Assert.EndsWith("”", line);
    }
}

public class PluralProvinceTests
{
    [Theory]
    [InlineData("The Aurelia Prime Ports", true)]
    [InlineData("The Kessar Diggings", true)]
    [InlineData("The Seat of Ares", false)]
    [InlineData("The Vell March", false)]
    [InlineData("The Thule Ice", false)]
    [InlineData("Aurelia Prime", false)]
    public void A_provinces_verbs_agree_with_its_name(string name, bool plural) => Assert.Equal(plural, ProvinceSystem.PluralName(name));
}

public class BierMournersTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    [Fact]
    public void One_at_the_bier_who_is_nothing_to_the_head_is_said_by_what_they_were_to_the_dead()
    {
        // the playthrough's own: the head's sister, married into House Brannock in the year she died
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_new_man"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!;
        var sister = w.LivingCharacters().First(c => c.HouseId == me.HouseId && c.Id != me.Id && c.Sex == "female" && DynastySystem.Spouse(w, c) == null && YearMoments.Tie(w, me, c) == "your sister");
        var other = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var husband = new Character { Id = "bier_husband", Name = "Darius " + other.Name.Replace("House ", ""), HouseId = other.Id, Age = 24, Sex = "male" };
        w.Characters[husband.Id] = husband; other.Members.Add(husband.Id);
        w.Marriages.Add(new Marriage { A = husband.Id, B = sister.Id, Since = w.Turn });
        w.Relationship(sister.Id, husband.Id).Bond = BondType.Marriage; w.Relationship(husband.Id, sister.Id).Bond = BondType.Marriage;
        DynastySystem.Die(w, sister.Id, "by a knife in the dark");
        w.Turn++; YearInBrief.Mark(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Death);
        var face = Assert.Single(m.Around, f => f.Id == husband.Id);
        Assert.Equal($"her husband · {other.Name}", face.Says);
    }
}

/// <summary>The hall asks what is to be done about blood owed (the New Man playthrough, 2026-12-16): a sister and heir knifed, the knife
/// traced to the chief enemy, and her funeral the year's report; the hall's year was gone after it, and nobody ever asked.</summary>
public class BloodOwedIsAskedTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    [Theory]
    [InlineData(3)] [InlineData(7)] [InlineData(11)]
    public void A_kinswoman_knifed_is_buried_first_and_the_hall_asks_the_year_after(int seed)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_new_man"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); tc.EndTurn(); tc.BeginTurn();
        var me = w.Protagonist!;
        var sister = w.LivingCharacters().First(c => c.HouseId == me.HouseId && c.Id != me.Id && YearMoments.Tie(w, me, c) == "your sister");
        var foe = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var killer = Economy.HeadOf(w, foe)!;
        DynastySystem.Die(w, sister.Id, "by a knife in the dark");
        FeudSystem.Blood(w, sister, foe.Id, killer.Id, "knife");
        w.Relationship(me.Id, killer.Id).Disposition = -40;
        var engine = new EventEngine(Content, WorldBuilder.RngFor(w));
        w.Turn++; FeudSystem.Tick(w);
        Assert.Equal("a_death_in_the_house", Assert.Single(engine.SelectBriefing(w, 1)).Def.Id);
        sister.Flags.Add("mourned");   // the funeral answered
        w.Turn++; FeudSystem.Tick(w);
        Assert.Contains(FeudSystem.BegunFlag, w.WorldFlags);
        var hall = Assert.Single(engine.SelectBriefing(w, 1));
        Assert.Equal(FeudSystem.HallReport, hall.Def.Id);
        // heard, it is not kept a third year
        w.Turn++; FeudSystem.Tick(w);
        Assert.DoesNotContain(FeudSystem.BegunFlag, w.WorldFlags);
    }
}
