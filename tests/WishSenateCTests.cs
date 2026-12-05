using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>A Senate less unanimous (docs/SENATE.md, "A Senate less unanimous"; the reader of science fiction's S5: "107 to 0, 133 to 0,
/// 139 to 0 is not a Senate"). The houses vote by interest: each party has a rival, and leans against what a house of the rival party
/// moves; a bench's record on Acts at large no longer leans it for every Act (an Act is judged by its law); the estate at the door has
/// its own bench; and a bench moves the Act it wants most of those it can carry, not the safest. Every one of these is a named line of
/// the whip count. Measured with the senate probe (src/Tools/SenateProbe.cs): unanimous votes 33 in the hundred before, 9 after.</summary>
public class WishSenateCTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); var tc = new TurnController(w, Content);
        w.Motions.Clear();
        return (tc, w);
    }
    private static Faction Bench(World w, string party) => w.Factions.Single(f => f.PartyId == party && f.Members.Count > 0);
    private static string Member(World w, Faction f, params string[] not) => f.Members.Where(id => !not.Contains(id) && w.House(id) is { } h && Economy.HeadOf(w, h) != null).OrderBy(id => id, StringComparer.Ordinal).First();

    [Fact]
    public void EachPartyHasARival_InTheContent()
    {
        Assert.Equal("populares", Content.Parties.Def("optimates")!.Rival); Assert.Equal("optimates", Content.Parties.Def("populares")!.Rival);
        Assert.Equal("factors", Content.Parties.Def("sword")!.Rival); Assert.Equal("sword", Content.Parties.Def("factors")!.Rival);
    }

    [Fact]
    public void AHouseLeansAgainst_WhatTheRivalPartyMoves_AndTheWhipCountSaysSo()
    {
        var (tc, w) = Start(); var senate = tc.Senate; var act = Content.Motions.Def("act")!;
        var opt = Bench(w, "optimates"); var pop = Bench(w, "populares"); var sword = Bench(w, "sword"); var fac = Bench(w, "factors");
        string mover = Member(w, opt), rival = Member(w, pop), friend = Member(w, opt, mover), neither = Member(w, fac);
        var m = senate.Add(w, mover, "act", "", lawId: "corn_law", lawOption: "cheap_corn");
        Assert.Equal(-SenateSystem.RivalLean, senate.RivalBench(w, act, m, rival, out var why));
        Assert.Contains("The Populares", why); Assert.Contains("The Optimates, their rivals", why);
        Assert.Contains(senate.Why(w, m, rival), x => x.why == why && x.by == -SenateSystem.RivalLean);    // a line of the whip count
        Assert.Equal(0, senate.RivalBench(w, act, m, friend, out _));                                     // its own bench
        Assert.Equal(0, senate.RivalBench(w, act, m, neither, out _));                                    // a bench that is no rival of it
        Assert.Equal(0, senate.RivalBench(w, act, m, mover, out _));
        // the Sword and the Factors likewise
        var levy = senate.Add(w, Member(w, sword), "levy", "");
        Assert.Equal(-SenateSystem.RivalLean, senate.RivalBench(w, Content.Motions.Def("levy")!, levy, Member(w, fac), out _));
        // the forecast and the count read the same lean (docs/PLAYTHROUGH.md 13): what the forecast says is what is counted
        w.Motions.Clear();
        var (f0, a0) = senate.Forecast(w, mover, "act", "", lawId: "corn_law", lawOption: "cheap_corn");
        var again = senate.Add(w, mover, "act", "", lawId: "corn_law", lawOption: "cheap_corn");
        Assert.Equal((f0, a0), senate.Tally(w, again));
    }

    [Fact]
    public void TheRivalryLeavesAlone_AMotionAimedAtTheHouse_ARankAndTheGeneralsMotions()
    {
        var (tc, w) = Start(); var senate = tc.Senate;
        var opt = Bench(w, "optimates"); var pop = Bench(w, "populares");
        string mover = Member(w, opt), rival = Member(w, pop), other = Member(w, pop, rival);
        // a motion aimed at the house: it has its own reasons
        var censure = senate.Add(w, mover, "censure", rival);
        Assert.Equal(0, senate.RivalBench(w, Content.Motions.Def("censure")!, censure, rival, out _));
        Assert.Equal(-SenateSystem.RivalLean, senate.RivalBench(w, Content.Motions.Def("censure")!, censure, other, out _));
        // a petition for a rank is a judgment of one house; the generals' motions hold each party's line already
        var rank = new Motion { Id = "probe_rank", Kind = ProgressionSystem.PetitionKind, ProposerHouseId = mover, TargetId = mover };
        Assert.True(Content.Motions.Def(ProgressionSystem.PetitionKind)!.Rank);
        Assert.Equal(0, senate.RivalBench(w, Content.Motions.Def(ProgressionSystem.PetitionKind)!, rank, rival, out _));
        foreach (var kind in SenateSystem.PartyLineKinds)
        {
            var def = Content.Motions.Def(kind)!; var probe = new Motion { Id = "probe_" + kind, Kind = kind, ProposerHouseId = mover, TargetId = mover };
            Assert.Equal(0, senate.RivalBench(w, def, probe, rival, out _));
        }
        // a bench the player founded has no rival
        var founded = new Faction { Id = "f_test", Name = "The Test Bench", LeaderHouseId = rival, PartyId = "" };
        pop.Members.Remove(rival); founded.Members.Add(rival); w.Factions.Add(founded);
        var act = senate.Add(w, mover, "act", "", lawId: "corn_law", lawOption: "cheap_corn");
        Assert.Equal(0, senate.RivalBench(w, Content.Motions.Def("act")!, act, rival, out _));
    }

    [Fact]
    public void ABenchsRecordOnActsAtLarge_NoLongerLeansItForEveryAct_ButItsLineOnTheKindStill()
    {
        var (tc, w) = Start(); var senate = tc.Senate;
        foreach (var f in w.Factions) { f.Platform["act"] = 9; f.Platform["levy"] = 9; }
        var pop = Bench(w, "populares"); string voter = Member(w, pop, pop.LeaderHouseId), mover = Member(w, Bench(w, "factors"));
        var act = senate.Add(w, mover, "act", "", lawId: "corn_law", lawOption: "cheap_corn");
        Assert.DoesNotContain(senate.Why(w, act, voter), x => x.why.StartsWith("the platform of"));
        Assert.Equal(0, SenateSystem.PlatformLean(pop, Content.Motions.Def("act")!));
        Assert.Equal(0, SenateSystem.PlatformLean(pop, Content.Motions.Def("petition")!));
        var levy = senate.Add(w, mover, "levy", "");
        Assert.Contains(senate.Why(w, levy, voter), x => x.why == "the platform of " + pop.Name && x.by == 1);
        // and an Act decided does not write a record on Acts at large
        foreach (var f in w.Factions) f.Platform.Remove("act");
        foreach (var h in w.Houses.Keys) act.Votes[h] = 1;
        act.ProposedTurn = w.Turn - 1; senate.Tick(w);
        Assert.True(act.Resolved);
        Assert.All(w.Factions, f => Assert.False(f.Platform.ContainsKey("act")));
    }

    [Fact]
    public void AnEstatesPetition_IsHeardBestByTheBenchThatCourtsIt()
    {
        var (tc, w) = Start(); var senate = tc.Senate;
        var pop = Bench(w, "populares"); Assert.Contains("commons", pop.Estates);
        string courts = Member(w, pop), other = Member(w, Bench(w, "optimates"));
        var m = senate.Add(w, SenateSystem.EstatePrefix + "commons", "petition", "", lawId: "corn_law", lawOption: "cheap_corn");
        Assert.Equal(SenateSystem.PetitionHeard + SenateSystem.CourtedPetition, senate.PetitionBench(w, m, courts, out var why));
        Assert.Contains("courts The Commons", why); Assert.Contains(senate.Why(w, m, courts), x => x.why == why);
        Assert.Equal(SenateSystem.PetitionHeard, senate.PetitionBench(w, m, other, out var said)); Assert.Contains("a refusal costs every house the regard of The Commons", said);
        // not on an Act a house moves
        var act = senate.Add(w, courts, "act", "", lawId: "usury", lawOption: "tenth");
        Assert.Equal(0, senate.PetitionBench(w, act, other, out _));
    }

    [Fact]
    public void ABenchMovesTheActItWantsMost_OfThoseItCanCarry()
    {
        var (tc, w) = Start(); var senate = tc.Senate; var cat = Content.Policies; string mine = w.Protagonist!.HouseId;
        var benches = w.Factions.Where(f => f.Members.Count > 0 && f.Laws.Count > 0 && f.LeaderHouseId != mine).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        int i = benches.FindIndex(f => f.Laws.Count(k => cat.Law(k.Key)?.Scope == "senate" && (PolicySystem.ReachOption(w, cat, cat.Law(k.Key)!) ?? cat.Law(k.Key)!.DefaultOption).Id != k.Value) >= 2);
        Assert.True(i >= 0, "no bench wants two Acts");
        var bench = benches[i]; w.Turn = 100 * benches.Count + i;   // its year: it is asked first
        foreach (var h in w.Houses.Values) h.SphereInfluence["senate"] = bench.Members.Contains(h.Id) ? 400 : 0;   // it carries whatever it moves
        foreach (var id in bench.Members) if (!senate.MayPropose(w, id)) w.House(id)!.Title = "baron";
        var moved = SenateActs.Legislate(w, senate, mine);
        Assert.NotNull(moved);
        var mover = w.House(moved!.ProposerHouseId)!;
        int Keen(string law, string option) => senate.ActLean(w, mover, new Motion { Id = "probe", Kind = "act", ProposerHouseId = mover.Id, LawId = law, LawOption = option });
        int best = bench.Laws.Where(k => cat.Law(k.Key) is { Scope: "senate" } l && (PolicySystem.ReachOption(w, cat, l) ?? l.DefaultOption).Id != k.Value && !PolicySystem.OnCooldown(w, PolicySystem.SenateHolder, k.Key))
            .Max(k => Keen(k.Key, k.Value));
        Assert.Equal(best, Keen(moved.LawId, moved.LawOption));
    }
}
