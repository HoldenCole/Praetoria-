using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What becomes of a law once it is made (docs/LAW_AND_OFFICE.md): kept or defied by the house's grip, answered three ways, settled
/// after ten years; an Act of the Senate kept or broken by one house; and every position with its place in the list the window reads.</summary>
public class LawLifeTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static PolicyCatalog Cat => Content.Policies;
    private static (TurnController tc, World w, Character me, House mine) Start(int legitimacy = 50)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; w.Turn = Math.Max(w.Turn, 5); mine.Legitimacy = legitimacy; w.Laws.Remove(mine.Id);
        foreach (var e in Cat.Estates) { w.WorldCounters[PolicySystem.ApprovalKey(w, mine.Id, e.Id)] = 0; w.WorldCounters["estate_offset:" + e.Id] = 0; }
        w.PoolsFor(me.Id).Influence = 20; mine.Treasury.Credits = 300; mine.Treasury.Manpower = 100; return (tc, w, me, mine);
    }
    private static bool Do(World w, ICommand cmd) => new CommandExecutor().TryExecute(cmd, new CommandContext(w, TestContent.Rng()));
    private static LawLife.Weighed? Weigh(World w, House h, string law, string option) => LawLife.Weigh(w, Cat, h.Id, Cat.Law(law)!, Cat.Law(law)!.Option(option)!, PolicySystem.Option(w, Cat, h.Id, law));
    private static void Tick(World w) => LawLife.Tick(w, Cat, Content.Offices);

    [Fact]
    public void A_law_is_kept_or_defied_by_the_house_s_grip_and_the_answer_is_known_before()
    {
        var (_, w, me, mine) = Start(50); int worlds = w.HoldingsOf(mine.Id).Count(h => h.IsPlanet); Assert.True(worlds > 0);
        Assert.Equal(LawLife.BaseGrip + 10, LawLife.GripOf(w, Cat, mine.Id));
        var x = Weigh(w, mine, "tithe", "harsh")!; Assert.Equal("commons", x.Estate); Assert.Equal(25, x.Against); Assert.False(x.Defied);
        Assert.Null(Weigh(w, mine, "tithe", "normal")); Assert.Null(Weigh(w, mine, "tithe", "lenient"));   // the custom, and one nobody minds enough
        Assert.True(Do(w, new EnactLawCommand(me.Id, "tithe", "harsh", Cat))); Assert.False(LawLife.Defied(w, mine.Id, "tithe")); Assert.Equal("harsh", mine.TaxPolicy);
        // the same law under a weak house: on the books, and undone
        (_, w, me, mine) = Start(10); Assert.True(Weigh(w, mine, "tithe", "harsh")!.Defied);
        Assert.True(Do(w, new EnactLawCommand(me.Id, "tithe", "harsh", Cat)));
        Assert.True(LawLife.Defied(w, mine.Id, "tithe")); Assert.Equal("commons", LawLife.DefiedBy(w, Cat, mine.Id, "tithe")); Assert.Equal("harsh", PolicySystem.OptionId(w, Cat, mine.Id, "tithe")); Assert.Equal("normal", mine.TaxPolicy);
        Assert.Contains(w.News, n => n.Text.Contains("defy") && n.Target == "laws:yours"); Assert.True(w.HasFlag(LawLife.DefiedFlag));
        // two steps at once is minded the more
        (_, w, me, mine) = Start(50); PolicySystem.Enact(w, Cat, mine.Id, "tithe", "lenient"); Assert.Equal(35, Weigh(w, mine, "tithe", "harsh")!.Against); Assert.True(Weigh(w, mine, "tithe", "harsh")!.Defied);
        // and what the estate thinks of the house counts by half
        (_, w, me, mine) = Start(50); w.WorldCounters[PolicySystem.ApprovalKey(w, mine.Id, "commons")] = -20; Assert.Equal(35, Weigh(w, mine, "tithe", "harsh")!.Against); w.WorldCounters[PolicySystem.ApprovalKey(w, mine.Id, "commons")] = 40; Assert.NotEqual("commons", Weigh(w, mine, "tithe", "harsh")!.Estate);   // they stand 5 against it now, and another estate minds it more
    }

    [Fact]
    public void A_law_defied_does_nothing_and_the_worlds_grow_restless()
    {
        var (tc, w, _, mine) = Start(100); PolicySystem.Enact(w, Cat, mine.Id, "labour", "bonded"); int credits = PolicySystem.Modifier(w, Cat, mine.Id, "credits_per_world"); int before = tc.Economy.Compute(w, mine.Id, tc.Fleets).Net.Credits;
        var (tc2, w2, _, mine2) = Start(0); PolicySystem.Enact(w2, Cat, mine2.Id, "labour", "bonded"); Assert.True(LawLife.Defied(w2, mine2.Id, "labour"));
        Assert.Equal(credits - 1, PolicySystem.Modifier(w2, Cat, mine2.Id, "credits_per_world")); Assert.True(tc2.Economy.Compute(w2, mine2.Id, tc2.Fleets).Net.Credits < before);
        var world = w2.HoldingsOf(mine2.Id).First(h => h.IsPlanet && !h.InRebellion); Assert.Contains(tc2.Economy.UnrestWhy(w2, world), c => c.what.Contains("defied") && c.by == LawLife.UnrestEach);
    }

    [Theory]
    [InlineData(LawLife.Force)]
    [InlineData(LawLife.Bargain)]
    [InlineData(LawLife.Strike)]
    public void It_is_answered_by_force_by_a_bargain_or_by_striking_it(string how)
    {
        var (_, w, me, mine) = Start(0); PolicySystem.Enact(w, Cat, mine.Id, "tithe", "harsh"); Assert.True(LawLife.Defied(w, mine.Id, "tithe")); mine.Legitimacy = 10; foreach (var h in w.HoldingsOf(mine.Id)) h.Unrest = 10;
        int men = mine.Treasury.Manpower, coin = mine.Treasury.Credits, price = LawLife.BargainCredits(w, Cat, mine.Id, Cat.Law("tithe")!), regard = PolicySystem.Approval(w, mine.Id, "commons");
        Assert.True(Do(w, new AnswerDefianceCommand(me.Id, "tithe", how, Cat))); Assert.False(LawLife.Defied(w, mine.Id, "tithe"));
        Assert.Equal(how == LawLife.Force ? men - LawLife.ForceManpower(w, mine.Id) : men, mine.Treasury.Manpower); Assert.Equal(how == LawLife.Bargain ? coin - price : coin, mine.Treasury.Credits);
        Assert.Equal(how == LawLife.Strike ? "normal" : "harsh", mine.TaxPolicy); Assert.Equal(how == LawLife.Strike ? 8 : 10, mine.Legitimacy);
        Assert.All(w.HoldingsOf(mine.Id).Where(h => h.IsPlanet), h => Assert.Equal(how == LawLife.Force ? 16 : 10, h.Unrest));
        Assert.Equal(regard + (how == LawLife.Force ? LawLife.ForceSway : how == LawLife.Bargain ? LawLife.BargainSway : LawLife.StrikeSway), PolicySystem.Approval(w, mine.Id, "commons"));
        Tick(w); Assert.False(LawLife.Defied(w, mine.Id, "tithe"));   // and it is not defied again next year
        Assert.False(Do(w, new AnswerDefianceCommand(me.Id, "tithe", how, Cat)));
    }

    [Fact]
    public void The_player_is_told_of_it_in_a_scene_and_may_answer_there()
    {
        var (tc, w, me, mine) = Start(0); foreach (var h in w.HoldingsOf(mine.Id)) h.Unrest = 10; Assert.True(Do(w, new EnactLawCommand(me.Id, "tithe", "harsh", Cat)));
        var def = tc.Engine.DrawMoment(w, new HashSet<string> { LawLife.DefiedFlag }, Array.Empty<string>()); Assert.NotNull(def); Assert.Equal("the_notice_with_no_reader", def!.Def.Id);
        var ctx = new EvalContext(w, def.Binding, TestContent.Rng(), Content); Assert.Equal("the law on the dues", Said.Of(ctx, Said.LawDefied)); Assert.Equal("the commons", Said.Of(ctx, Said.LawBy).ToLowerInvariant());
        int men = mine.Treasury.Manpower; new LawEffect(LawLife.Force).Apply(ctx); Assert.False(LawLife.Defied(w, mine.Id, "tithe")); Assert.Equal(men - LawLife.ForceManpower(w, mine.Id), mine.Treasury.Manpower); Assert.False(w.HasFlag(LawLife.DefiedFlag));
    }

    [Fact]
    public void A_law_does_not_hold_itself_up_and_what_is_forecast_is_what_comes()
    {
        var (_, w, me, mine) = Start(65); w.WorldCounters[PolicySystem.ApprovalKey(w, mine.Id, "old_blood")] = -20; int grip = LawLife.GripOf(w, Cat, mine.Id);
        var said = Weigh(w, mine, "authority", "sole_word")!; Assert.True(said.Defied); Assert.Equal(grip, said.Grip); Assert.True(Do(w, new EnactLawCommand(me.Id, "authority", "sole_word", Cat)));
        Assert.True(LawLife.Defied(w, mine.Id, "authority")); LawLife.Answer(w, Cat, mine.Id, "authority", LawLife.Force);   // kept by force, it holds up the other laws, and not itself
        Assert.Equal(grip + 16, LawLife.GripOf(w, Cat, mine.Id)); Assert.Equal(grip, Weigh(w, mine, "authority", "sole_word")!.Grip); Assert.Equal(grip + 16, Weigh(w, mine, "tithe", "harsh")!.Grip);
    }

    [Fact]
    public void A_house_that_grows_stronger_is_obeyed_and_one_that_grows_weaker_may_not_be()
    {
        var (_, w, _, mine) = Start(0); PolicySystem.Enact(w, Cat, mine.Id, "tithe", "harsh"); Tick(w); Assert.True(LawLife.Defied(w, mine.Id, "tithe"));
        mine.Legitimacy = 60; Tick(w); Assert.True(LawLife.Defied(w, mine.Id, "tithe")); w.Turn += LawLife.HoldsOut; Tick(w); Assert.False(LawLife.Defied(w, mine.Id, "tithe")); Assert.True(w.HasFlag(LawLife.GaveWayFlag));
        mine.Legitimacy = 0; Tick(w); Assert.False(LawLife.Defied(w, mine.Id, "tithe"));   // not at once: there is slack
        w.WorldCounters[PolicySystem.ApprovalKey(w, mine.Id, "commons")] = -30; Tick(w); Assert.True(LawLife.Defied(w, mine.Id, "tithe"));
        // a house begun with its people's own laws is not defied for them
        var (_, w3, _, m3) = Start(0); w3.Laws[m3.Id] = new Dictionary<string, string> { ["labour"] = "bonded" }; w3.WorldCounters[PolicySystem.ApprovalKey(w3, m3.Id, "commons")] = -60; Tick(w3); Assert.False(LawLife.Defied(w3, m3.Id, "labour"));
    }

    [Fact]
    public void A_law_kept_ten_years_is_settled_minded_half_as_much_and_dearer_to_move()
    {
        var (_, w, _, mine) = Start(100); PolicySystem.Enact(w, Cat, mine.Id, "labour", "bonded"); var law = Cat.Law("labour")!; var o = law.Option("bonded")!; int full = o.Opinions["commons"];
        Assert.Equal(full, LawLife.Opinion(w, mine.Id, law, o, "commons")); Assert.Equal(law.Cost, LawLife.CostOf(w, Cat, mine.Id, law));
        for (int i = 0; i < LawLife.SettledAfter; i++) { w.Turn++; Tick(w); }
        Assert.True(LawLife.Settled(w, mine.Id, "labour")); Assert.Equal((full - 1) / 2, LawLife.Opinion(w, mine.Id, law, o, "commons")); Assert.Equal(o.Opinions["merchants"], LawLife.Opinion(w, mine.Id, law, o, "merchants"));
        Assert.Equal(law.Cost + 1, LawLife.CostOf(w, Cat, mine.Id, law)); Assert.True(w.HasFlag(LawLife.SettledFlag)); w.WorldCounters[PolicySystem.ApprovalKey(w, mine.Id, "commons")] = -80; mine.Legitimacy = 0; Tick(w); Assert.False(LawLife.Defied(w, mine.Id, "labour"));
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Assert.True(LawLife.Settled(back, mine.Id, "labour"));
    }

    [Fact]
    public void An_Act_may_be_broken_by_one_house_and_found_out()
    {
        var (_, w, me, mine) = Start(50); var levy = Cat.Law("levy_of_the_reach")!; Assert.True(LawLife.CanBeBroken(levy));
        Assert.Contains("no Act stands", new BreakActCommand(me.Id, levy.Id, true, Cat).Refusal(new CommandContext(w, TestContent.Rng())));
        var act = levy.Options.First(o => !o.Default && o.Effects.Count > 0); var (key, by) = act.Effects.First(); int before = PolicySystem.ReachModifierFor(w, Cat, key, mine.Id);
        PolicySystem.Enact(w, Cat, PolicySystem.SenateHolder, levy.Id, act.Id); var other = w.Houses.Values.First(h => h.Id != mine.Id && w.OfTheReach(h.Id)); Assert.Equal(before + by, PolicySystem.ReachModifierFor(w, Cat, key, mine.Id));
        Assert.True(Do(w, new BreakActCommand(me.Id, levy.Id, true, Cat))); Assert.Equal(before, PolicySystem.ReachModifierFor(w, Cat, key, mine.Id)); Assert.Equal(before + by, PolicySystem.ReachModifierFor(w, Cat, key, other.Id));
        int coin = mine.Treasury.Credits, fine = LawLife.FineOf(w, mine.Id); Assert.True(fine > 0); LawLife.Found(w, Cat, mine.Id, levy, "The clerks");
        Assert.False(LawLife.Breaks(w, mine.Id, levy.Id)); Assert.Equal(coin - fine, mine.Treasury.Credits); Assert.Equal(50 - LawLife.FoundLegitimacy, mine.Legitimacy); Assert.Same(levy, LawLife.LastFound(w, Cat));
        Assert.Contains("watched until", new BreakActCommand(me.Id, levy.Id, true, Cat).Refusal(new CommandContext(w, TestContent.Rng())));
        // over the years somebody who breaks one is found: the chance is a real one
        w.Turn += LawLife.BarredFor + 1; Assert.True(Do(w, new BreakActCommand(me.Id, levy.Id, true, Cat))); int years = 0; while (LawLife.Breaks(w, mine.Id, levy.Id) && years < 80) { w.Turn++; years++; Tick(w); } Assert.InRange(years, 1, 79);
    }

    [Fact]
    public void Every_law_and_every_decree_has_its_place_among_the_positions()
    {
        var scopes = Positions.All.Select(p => p.Scope).ToHashSet(); var issuers = Positions.All.Select(p => p.Issuer).ToHashSet();
        Assert.All(Cat.Laws, l => Assert.Contains(l.Scope, scopes)); Assert.All(EdictSystem.Issuers, k => Assert.Contains(k, issuers)); Assert.All(Content.Edicts.Defs, d => Assert.Contains(d.Issuer, issuers));
        Assert.Equal(Positions.All.Count, Positions.All.Select(p => p.Id).Distinct().Count()); Assert.All(Positions.All, p => Assert.Contains(p.Level, Positions.Levels));
        var (_, w, _, mine) = Start(); var cards = Positions.Of(w, Content); Assert.DoesNotContain(cards, x => x.Def.Id == "throne"); Assert.Contains(cards, x => x.Def.Id == "head" && x.Mine); Assert.All(cards, x => Assert.NotEmpty(x.Who));
        Assert.All(cards.Where(x => x.Def.Id != "chair"), x => Assert.True(x.Laws.Count + x.Decrees.Count > 0, x.Def.Id + " makes no law and decrees nothing"));
        mine.Title = Praetoria.Core.Progression.Title.Emperor; w.Era = World.EraImperium; cards = Positions.Of(w, Content); Assert.DoesNotContain(cards, x => x.Def.Id is "consul" or "praetor" or "powers"); Assert.Contains(cards, x => x.Def.Id == "throne" && x.Mine && x.Decrees.Any(d => d.Issuer == EdictSystem.State));
    }

    [Fact]
    public void A_decree_of_a_region_falls_on_every_house_s_worlds_there_and_nowhere_else()
    {
        var (_, w, me, mine) = Start(60); var seat = w.HoldingsOf(mine.Id).First(h => h.IsPlanet); string r = w.Galaxy!.System(seat.SystemId)!.RegionId; me.CareerTrack = "stewardship"; me.CareerRank = 3; w.Edicts.Clear();
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith("edict_again:")).ToList()) w.WorldCounters.Remove(k); foreach (var h in w.Holdings.Values) { h.Unrest = 20; h.Prosperity = 50; }
        var neighbour = w.Holdings.Values.First(h => h.IsPlanet && h.OwnerId != mine.Id && w.OfTheReach(h.OwnerId)); neighbour.SystemId = seat.SystemId;
        Assert.True(Do(w, new IssueEdictCommand(me.Id, "works_begun", Content))); var e = w.Edicts.Single(x => x.DefId == "works_begun"); Assert.Equal(r, EdictSystem.RegionIn(e)); Assert.Equal(52, neighbour.Prosperity); Assert.Equal(18, neighbour.Unrest);
        Assert.All(w.Holdings.Values.Where(h => h.IsPlanet && w.Galaxy.System(h.SystemId)?.RegionId is { } o && o != r), h => Assert.Equal(20, h.Unrest));
        Assert.Equal(2, EdictSystem.InRegion(w, r, "prosperity_drift")); Assert.True(EdictSystem.Touches(w, e, neighbour.OwnerId));
    }
}
