using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Talent that climbs (docs/LADDER.md, "Merit, and the abler candidate"; the owner, 2026-12-15: "If you have a player that is
/// really good and their character is really good then they shouldn't be held back by some arbitrary rules"): merit counts at the consuls'
/// count, a candidate much the abler draws the houses held only by their bench or their liking, one of great merit stands for consul
/// younger and without the praetorship, the chamber favours them for an office of the Reach, and renown is what the Reach knows of anyone.</summary>
public class MeritRiseTests
{
    private static World Rings(int unrest) { var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!; return (World)m.Invoke(null, new object[] { unrest })!; }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeDef Consul => ElectionSystem.ConsulOffices(Content.Offices).First();

    /// <summary>The chamber of the consulship's tests: the player's House Vega and six more, every head forty, of rank 2 and once praetor.</summary>
    private static (World w, SenateSystem senate, Func<string, int> wt) Chamber()
    {
        var w = Rings(0); w.Turn = 9; w.House("vega")!.Title = "baron"; w.Pools["self"].Influence = 6;
        foreach (var (id, name) in new[] { ("drake", "House Drake"), ("sato", "House Sato"), ("ferro", "House Ferro"), ("pike", "House Pike"), ("wren", "House Wren") })
        {
            w.Houses[id] = new House { Id = id, Name = name, Title = "baron", Legitimacy = 30, Treasury = new Resources { Credits = 30 } };
            w.Characters[id + "_head"] = new Character { Id = id + "_head", Name = name.Replace("House ", "") + " Head", HouseId = id, Age = 40, CareerTrack = "law", CareerRank = 2 }; w.Houses[id].Members.Add(id + "_head");
        }
        w.Char("aurelian_head")!.CareerTrack = "military"; w.Char("aurelian_head")!.CareerRank = 3;
        w.Char("self")!.CareerTrack = "law"; w.Char("self")!.CareerRank = 2;
        var senate = new SenateSystem(Content.Motions, Content.Titles, null, Content.Offices) { Policies = Content.Policies };
        foreach (var c in w.Characters.Values.Where(c => c.CareerRank >= 2)) c.Age = Math.Max(c.Age, 40);
        LadderSystem.Seed(w);
        // every head plain, so that only what a test gives makes one abler
        foreach (var c in w.Characters.Values) { c.Skills["oratory"] = 1; c.Skills["charisma"] = 1; }
        return (w, senate, id => senate.Weight(w, id));
    }
    private static void Gift(Character c, int talk) { c.Skills["oratory"] = talk; c.Skills["charisma"] = talk; }
    private static Faction Bench(World w, string id, string leader, params string[] members)
    {
        foreach (var f in w.Factions) f.Members.RemoveAll(members.Contains);
        var bench = new Faction { Id = id, Name = "The " + id, LeaderHouseId = leader, PartyId = id }; bench.Members.AddRange(members); w.Factions.Add(bench); return bench;
    }

    [Fact]
    public void A_candidates_merit_counts_at_the_consuls_count_as_at_the_ladders()
    {
        var (w, _, wt) = Chamber(); var me = w.Char("self")!;
        w.WorldFlags.Add(ElectionSystem.StandFlag("vega")); var noms = ElectionSystem.Nominees(w, Content.Offices, wt);
        Assert.Contains(noms, n => n.houseId == "vega");
        int merit = LadderSystem.Merit(me), before = ElectionSystem.Tally(w, Content.Offices, wt, noms)["vega"];
        me.Skills["oratory"] = 3;   // two more points of oratory, no mastery crossed: four more of merit
        int gained = LadderSystem.Merit(me) - merit, after = ElectionSystem.Tally(w, Content.Offices, wt, ElectionSystem.Nominees(w, Content.Offices, wt))["vega"];
        Assert.Equal(4, gained); Assert.Equal(before + gained, after);
    }

    [Fact]
    public void A_candidate_much_the_abler_draws_a_house_held_only_by_its_bench_but_not_one_bound_otherwise()
    {
        var (w, _, wt) = Chamber(); var me = w.Char("self")!;
        var bench = Bench(w, "optimates", "drake", "drake", "sato", "ferro");
        w.WorldFlags.Add(ElectionSystem.StandFlag("vega"));
        var noms = new List<(string houseId, string? partyId)> { ("vega", null), ("drake", bench.Id) };
        var who = ElectionSystem.StandsFor(w, Content.Offices, noms);
        Assert.Equal("self", who["vega"]!.Id); Assert.Equal("drake_head", who["drake"]!.Id);
        var sato = w.House("sato")!;

        // plain against plain: the house goes with its bench
        Assert.Equal(("drake", (string?)null), ElectionSystem.VoteOf(w, wt, noms, who, sato));

        int plain = ElectionSystem.Tally(w, Content.Offices, wt, noms)["vega"] - LadderSystem.Merit(me);
        // much the abler: it comes over, and says why
        Gift(me, 9); Assert.True(LadderSystem.Merit(me) - LadderSystem.Merit(who["drake"]!) >= LadderSystem.CrossMargin + LadderSystem.CrossMarginOld);
        var (vote, why) = ElectionSystem.VoteOf(w, wt, noms, who, sato);
        Assert.Equal("vega", vote); Assert.Contains("much the abler", why);
        Assert.True(ElectionSystem.Tally(w, Content.Offices, wt, noms)["vega"] - LadderSystem.Merit(me) >= plain + wt("sato") + wt("ferro"));   // the bench's two who do not lead it

        // but not where its head thinks ill of the house, nor the bench's leader, nor a client of the bench's nominee, nor one pledged
        var satoHead = Economy.HeadOf(w, sato)!; w.Relationship(satoHead.Id, "self").Disposition = LadderSystem.CrossRegard;
        Assert.Equal("drake", ElectionSystem.VoteOf(w, wt, noms, who, sato).vote);
        w.Relationship(satoHead.Id, "self").Disposition = 0;
        Assert.Equal("drake", ElectionSystem.VoteOf(w, wt, noms, who, w.House("drake")!).vote);   // its own nominee
        bench.LeaderHouseId = "ferro"; Assert.Equal("drake", ElectionSystem.VoteOf(w, wt, noms, who, w.House("ferro")!).vote); bench.LeaderHouseId = "drake";
        sato.PatronId = "drake"; Assert.Equal("drake", ElectionSystem.VoteOf(w, wt, noms, who, sato).vote); sato.PatronId = "";
        w.WorldFlags.Add(ElectionSystem.PledgePrefix + "sato>drake"); Assert.Equal("drake", ElectionSystem.VoteOf(w, wt, noms, who, sato).vote);
        w.WorldFlags.Remove(ElectionSystem.PledgePrefix + "sato>drake");

        // a Loyal head wants more; a Just one less; and the screen's list names the house that comes over
        Assert.Contains(ElectionSystem.DrawnBy(w, Content.Offices, wt, "vega"), x => x.houseId == "sato");
        int margin = LadderSystem.Merit(me) - LadderSystem.Merit(who["drake"]!);
        satoHead.NatureTraits.Add("Loyal"); Assert.Equal(LadderSystem.CrossMarginLoyal, LadderSystem.CrossAt(w, sato, me));
        Assert.Equal(margin >= LadderSystem.CrossMarginLoyal ? "vega" : "drake", ElectionSystem.VoteOf(w, wt, noms, who, sato).vote);
        satoHead.NatureTraits.Remove("Loyal"); satoHead.NatureTraits.Add("Just"); Assert.Equal(LadderSystem.CrossMarginFair, LadderSystem.CrossAt(w, sato, me));
        sato.Origin = "old"; w.House("vega")!.Origin = "new"; Assert.Equal(LadderSystem.CrossMarginFair + LadderSystem.CrossMarginOld, LadderSystem.CrossAt(w, sato, me));
    }

    [Fact]
    public void A_bench_backs_the_much_abler_of_its_two_for_its_nomination()
    {
        var (w, _, wt) = Chamber(); var me = w.Char("self")!;
        var bench = Bench(w, "optimates", "drake", "vega", "drake", "sato", "ferro");
        w.House("sato")!.SphereInfluence["senate"] = 2; w.House("ferro")!.SphereInfluence["senate"] = 2; w.House("drake")!.SphereInfluence["senate"] = 6;
        w.WorldFlags.Add(ElectionSystem.StandFlag("vega"));
        string rival = ElectionSystem.BenchContest(w, Content.Offices, wt, bench)!.Value.rivalId; Assert.Equal("drake", rival);
        var rivalHead = Economy.HeadOf(w, w.House(rival)!)!;
        foreach (var m in new[] { "sato", "ferro" }) { var head = Economy.HeadOf(w, w.House(m)!)!; w.Relationship(head.Id, "self").Disposition = -10; w.Relationship(head.Id, rivalHead.Id).Disposition = 20; }
        Assert.False(ElectionSystem.BenchContest(w, Content.Offices, wt, bench)!.Value.won);

        Gift(me, 9);
        var backers = ElectionSystem.BenchBackers(w, bench, "vega", rival, wt, Content.Offices);
        Assert.All(backers, b => { Assert.True(b.ForMine); Assert.True(b.Abler); Assert.Contains("much the abler", b.Why); });
        Assert.True(ElectionSystem.BenchContest(w, Content.Offices, wt, bench)!.Value.won);
        Assert.Contains(ElectionSystem.Nominees(w, Content.Offices, wt), n => n.houseId == "vega" && n.partyId == bench.Id);
    }

    [Fact]
    public void One_of_great_merit_may_stand_for_consul_ten_years_sooner_and_without_the_praetorship()
    {
        var (w, _, _) = Chamber(); var me = w.Char("self")!;
        me.Age = SenateActs.AgeFor(w, Consul.MinAge) - LadderSystem.GreatYounger; me.Cursus.Remove(LadderSystem.Praetor);
        Assert.NotEqual("self", OfficeSystem.Candidate(w, Consul, "vega")?.Id);   // plain: too young, and never praetor
        Gift(me, 10); Assert.True(LadderSystem.Great(me), $"merit {LadderSystem.Merit(me)}");
        Assert.Equal("self", OfficeSystem.Candidate(w, Consul, "vega")?.Id);
        Assert.Equal(me.Age, OfficeSystem.AgeAsked(w, Consul, me)); Assert.True(OfficeSystem.HasRung(Consul, me));
        me.Age--; Assert.NotEqual("self", OfficeSystem.Candidate(w, Consul, "vega")?.Id);   // not younger than that
        // said where the bars are said
        string wants = OfficeSystem.Wants(Content.Offices, Consul, w);
        Assert.Contains($"or, of merit {LadderSystem.GreatMerit} or more, {SenateActs.AgeFor(w, Consul.MinAge) - LadderSystem.GreatYounger} or older and without having been praetor", wants);
        me.Age++; Assert.Contains("may stand for consul from", LadderSystem.GreatSays(w, Content.Offices, me));
    }

    [Fact]
    public void One_of_great_merit_stands_at_one_count_a_year_and_is_told_so_when_the_name_goes_down()
    {
        var (w, _, _) = Chamber(); var me = w.Char("self")!; var ctx = new CommandContext(w, TestContent.Rng());
        me.Age = 34; me.Cursus.Remove(LadderSystem.Praetor); Gift(me, 10); Assert.True(LadderSystem.Great(me));
        Assert.Equal(w.Turn + 1, LadderSystem.BothCountsIn(w, Content.Offices));   // both counts at the end of next year
        Assert.Null(LadderSystem.StandRefusal(w, Content.Offices, me, me, LadderSystem.Praetor));
        // declared for consul: the praetorship at the same year's count is refused, with the reason
        var stand = new StandForConsulCommand("self", Content.Offices); Assert.Null(stand.Refusal(ctx)); Assert.True(new CommandExecutor().TryExecute(stand, ctx));
        Assert.Contains("one person stands at one count a year", LadderSystem.StandRefusal(w, Content.Offices, me, me, LadderSystem.Praetor));
        // the other way about: down for praetor, the house may not stand for consul in that name until it is withdrawn
        w.WorldFlags.Remove(ElectionSystem.StandFlag("vega")); w.Pools["self"].Influence = 6;
        LadderSystem.Stand(w, Content.Offices, me, LadderSystem.Praetor);
        Assert.Contains("withdraw that name first", new StandForConsulCommand("self", Content.Offices).Refusal(ctx));
        // a year whose two counts fall apart asks nothing of the kind
        w.Turn += 2; Assert.Null(LadderSystem.BothCountsIn(w, Content.Offices)); Assert.Null(LadderSystem.RungClash(w, Content.Offices, me));
    }

    [Fact]
    public void The_chamber_favours_one_of_great_merit_for_an_office_of_the_Reach()
    {
        var (w, senate, _) = Chamber(); var me = w.Char("self")!;
        var office = Content.Offices.Defs.First(d => !d.Elected && d.Track == "law");
        var m = new Motion { Id = "m1", Kind = "commission", ProposerHouseId = "vega", TargetId = "vega", OfficeId = office.Id, ProposedTurn = w.Turn };
        var why = new List<(string why, int by)>(); senate.RawLean(w, m, "sato", false, why);
        Assert.DoesNotContain(why, x => x.why.Contains("ablest of the age"));
        Gift(me, 10); Assert.True(LadderSystem.Great(me));
        var why2 = new List<(string why, int by)>(); int lean = senate.RawLean(w, m, "sato", false, why2);
        Assert.Contains(why2, x => x.why.Contains("among the ablest of the age") && x.by == 1);
        w.Relationship(Economy.HeadOf(w, w.House("sato")!)!.Id, "self").Disposition = LadderSystem.CrossRegard;   // a head who thinks ill of the house is not moved by it
        var why3 = new List<(string why, int by)>(); senate.RawLean(w, m, "sato", false, why3);
        Assert.DoesNotContain(why3, x => x.why.Contains("ablest of the age"));
    }

    [Fact]
    public void The_chamber_is_slow_to_censure_a_house_led_by_one_of_great_merit()
    {
        var (w, senate, _) = Chamber(); var me = w.Char("self")!;
        var m = new Motion { Id = "m1", Kind = "censure", ProposerHouseId = "drake", TargetId = "vega", ProposedTurn = w.Turn };
        var why = new List<(string why, int by)>(); senate.RawLean(w, m, "sato", false, why);
        Assert.DoesNotContain(why, x => x.why.Contains("ablest of the age"));
        Gift(me, 10); Assert.True(LadderSystem.Great(me));
        var why2 = new List<(string why, int by)>(); senate.RawLean(w, m, "sato", false, why2);
        Assert.Contains(why2, x => x.why.Contains("among the ablest of the age") && x.why.Contains("slow to censure") && x.by == -1);
        w.Relationship(Economy.HeadOf(w, w.House("sato")!)!.Id, "self").Disposition = LadderSystem.CrossRegard;   // a head who thinks ill of the house is not moved by it
        var why3 = new List<(string why, int by)>(); senate.RawLean(w, m, "sato", false, why3);
        Assert.DoesNotContain(why3, x => x.why.Contains("ablest of the age"));
    }

    [Fact]
    public void One_who_slights_the_same_person_again_soon_thinks_the_less_the_worse_of_them_each_time()
    {
        // the rise probe: an aggressive head slights whoever it likes least, and liking them the less for each slight, slighted the same
        // new man every year from −20 to −100 with nothing else between them
        var (w, _, _) = Chamber(); var me = w.Char("self")!; var by = w.Char("drake_head")!;
        w.PoolsFor(by.Id).Influence = 20; w.PoolsFor(by.Id).Agents = 20;
        var costs = new List<int>(); var felt = new List<int>();
        for (int i = 0; i < 5; i++)
        {
            int his = Opinion.Of(w, by, me), mine = Opinion.Of(w, me, by);
            Assert.Equal(RegardDeeds.NeedleCost(w, by.Id, me.Id), RegardDeeds.NeedleCosts[Math.Min(i, RegardDeeds.NeedleCosts.Length - 1)]);
            new NeedleRivalCommand(by.Id, me.Id).Execute(new CommandContext(w, TestContent.Rng()));
            costs.Add(his - Opinion.Of(w, by, me)); felt.Add(mine - Opinion.Of(w, me, by)); w.Turn++; RegardDeeds.Sweep(w);
        }
        Assert.Equal(new[] { 5, 3, 1, 0, 0 }, costs);
        Assert.All(felt, f => Assert.Equal(NeedleRivalCommand.TheyThink, f));   // the one slighted minds every one as much
        Assert.Equal(5, RegardBook.Notes(w, by.Id, me.Id).Single(n => n.Cause == RegardBook.Slight).Times);   // and every one is still counted
        // five years with none, and the next costs the whole again
        w.Turn += RegardDeeds.VisitSpan; RegardDeeds.Sweep(w);
        Assert.Equal(0, RegardDeeds.RecentNeedles(w, by.Id, me.Id)); Assert.Equal(RegardDeeds.NeedleCosts[0], RegardDeeds.NeedleCost(w, by.Id, me.Id));
    }

    [Fact]
    public void Renown_is_what_the_Reach_knows_of_a_life_written_down_or_not()
    {
        var (w, _, _) = Chamber();
        var old = w.Char("sato_head")!; old.Cursus.Clear(); old.Flags.RemoveWhere(f => f.StartsWith(AmbitionSystem.HeldPrefix, StringComparison.Ordinal));
        old.CareerRank = 3; old.Skills.Clear(); old.Skills["tactics"] = 7;
        Assert.Equal(3 * 5 + 2 * 3 + 2 * 5, LifeSystem.Renown(old));   // rank, two steps above the first, two masteries of tactics
        old.Cursus.Add(LadderSystem.Quaestor); old.Cursus.Add(LadderSystem.Praetor); old.Flags.Add(AmbitionSystem.HeldPrefix + Consul.Id); old.Flags.Add(AmbitionSystem.HeldPrefix + LadderSystem.Praetor);
        Assert.Equal(3 * 5 + 3 * 8 + 2 * 3 + 2 * 5, LifeSystem.Renown(old));   // and two rungs and the consulship held (the praetorship once)
        Assert.Null(old.Life);
        // a written life counts whichever is the more, its deeds or what is known
        old.Life = new Life(); old.Life.Deeds.Add(new Deed { Kind = "wed", Text = "Wed." });
        Assert.Equal(3 * 5 + 3 * 8 + 2 * 3 + 2 * 5, LifeSystem.Renown(old));
        for (int i = 0; i < 12; i++) old.Life.Deeds.Add(new Deed { Kind = "victory", Text = "Won." });
        Assert.Equal(100, LifeSystem.Renown(old));
    }

    [Fact]
    public void At_the_ladders_count_a_house_held_only_by_its_bench_votes_for_one_much_the_abler()
    {
        var (w, _, wt) = Chamber(); var me = w.Char("self")!;
        Bench(w, "optimates", "drake", "drake", "sato", "ferro");
        var rung = Content.Offices.Rung(LadderSystem.Quaestor)!;
        var mate = w.Char("drake_head")!; mate.Cursus.Clear(); me.Cursus.Clear();
        var both = new List<Character> { me, mate };
        int drakeHad = LadderSystem.Tally(w, Content.Offices, rung, both, wt)["drake_head"];
        Gift(me, 9);
        var tally = LadderSystem.Tally(w, Content.Offices, rung, both, wt);
        // Sato and Ferro, held only by the bench, come over (and any house that went by liking may too); Drake votes for its own
        Assert.True(tally["drake_head"] <= drakeHad - wt("sato") - wt("ferro"), $"{tally["drake_head"]} of {drakeHad}");
        Assert.True(tally["drake_head"] >= wt("drake") + LadderSystem.Merit(mate) - 10);
    }
}
