using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>A say in the Senate's peace for the house that moved its war (docs/BEYOND.md, "The mover's say in the peace"; the players' wish
/// 9, the war gamer's W9: "I moved the war and took the only world, and the terms gave it back with no voice for me"). The mover is asked
/// before the vote: support the peace, ask to keep what it took or the tribute, or speak against it, a vote turning on it and a cost in
/// standing if it fails. A world taken may be kept if the mover asks and the Senate agrees.</summary>
public class WishPeaceCTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private const string Khans = "nation_vashti", Camps = "long_grass_camp";

    private static (World w, NationSystem ns, SenateSystem senate, Character me, House mine, House other) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); w.BeyondVaries = false; w.Beyond = "default";
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations); w.Turn = 3;
        foreach (var x in w.Nations) { x.Disposition = 50; if (x.Ruler != null) { x.Ruler.Nature = "mild"; x.Ruler.Age = 30; } }
        var senate = new SenateSystem(Content.Motions, Content.Titles, fs, Content.Offices) { Policies = Content.Policies, Nations = Content.Nations };
        var mine = w.House(w.Protagonist!.HouseId)!; var other = w.Houses.Values.Where(h => w.OfTheReach(h.Id) && h.Id != mine.Id && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == Khans)) { f.SystemId = "khal_orda"; f.DestinationId = ""; f.Eta = 0; }
        foreach (var f in w.Fleets.Values.Where(f => w.OfTheReach(f.OwnerId) && NationSystem.Worlds(w, Content.Nations.Def("vashti")!).Any(x => x.System == f.SystemId)).ToList()) w.Fleets.Remove(f.Id);   // nobody of the Reach carries the war in their space
        return (w, ns, senate, w.Protagonist!, mine, other);
    }
    /// <summary>The house takes the Long Grass Camps from the Khanates.</summary>
    private static Holding Take(World w, string houseId) { var h = w.Holding(Camps)!; h.OwnerId = houseId; h.FormerOwnerId = Khans; return h; }
    private static void Losing(Nation n) { n.ScoreReach = 0; n.ScoreNation = 2; }     // −33: the peace would be "ceded", giving up what the Reach took
    private static void MakeThePeace(World w, NationSystem ns, Nation n) { for (int y = 0; y < 4 && n.AtWar; y++) { w.Turn++; ns.Tick(w); } }

    [Fact]
    public void TheSenatesWar_RemembersWhoMovedIt_AndThePlayerIsAskedBeforeThePeaceIsVoted()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); w.BeyondVaries = false; var tc = new TurnController(w, Content);
        tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; var other = w.Houses.Values.Where(h => w.OfTheReach(h.Id) && h.Id != mine.Id && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        var n = w.Nation("vashti")!; Assert.Equal(mine.Id, n.MovedBy);
        var m = tc.Senate.Add(w, other.Id, "foreign_peace", "vashti");
        Assert.Equal(mine.Id, SenatePeace.Mover(w, m)!.Id);
        Assert.Equal("", m.Say);                                                         // the player answers; nobody answers for them
        Assert.Contains(w.News, x => x.Text.Contains("your house moved that war"));
        var q = Questions.Of(tc, Content).Single(x => x.Kind == Questions.PeaceSay);
        Assert.Equal(new[] { SenatePeace.Support, SenatePeace.Keep, SenatePeace.Tribute, SenatePeace.Against }, q.Answers.Select(a => a.Id));
        Assert.Null(q.Answers.Single(a => a.Id == SenatePeace.Support).Refusal);
        Assert.Contains("holds none", q.Answers.Single(a => a.Id == SenatePeace.Keep).Refusal);      // nothing taken, nothing to keep
        Assert.Contains("would not pay tribute", q.Answers.Single(a => a.Id == SenatePeace.Tribute).Refusal);
        Assert.Contains("The count as it stands", q.Facts);
        Assert.Contains("Your house moved this war", tc.Senate.Ground(w, m));             // the docket's card says it waits on you
        Assert.Contains("Your house moved this war", CourtProjection.Build(tc, Content).Senate!.Docket.Single(c => c.Id == m.Id).Text);
        Assert.Contains(Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression), a => a.Severity == Alerts.Decision && a.Text.Contains("your house moved that war"));
        // answered: the question is gone, and the say is the motion's
        var ctx = new CommandContext(w, TestContent.Rng());
        new CommandExecutor().TryExecute(q.Answers.Single(a => a.Id == SenatePeace.Support).Command!, ctx);
        Assert.Equal(SenatePeace.Support, m.Say);
        Assert.Equal("Your house, which moved the war, speaks for the peace.", tc.Senate.Ground(w, m));
        Assert.DoesNotContain(Questions.Of(tc, Content), x => x.Kind == Questions.PeaceSay);
        Assert.Contains("has said its say", new PeaceSayCommand(me.Id, m.Id, SenatePeace.Against, Content.Nations).Refusal(ctx));
        // a house that did not move the war is not asked
        Assert.Contains("did not move this war", SenatePeace.Refusal(w, Content.Nations, m, other.Id, SenatePeace.Support));
    }

    [Fact]
    public void AWorldTaken_IsKept_WhenTheMoverAsks_AndTheSenateAgrees()
    {
        // without the say: the Senate's peace, the war going badly, gives the Camps back (the war gamer's year 14)
        var (w0, ns0, senate0, _, mine0, other0) = Start(); var n0 = w0.Nation("vashti")!;
        NationSystem.DeclareWar(w0, Content.Nations, "vashti", mine0.Id); var camps0 = Take(w0, mine0.Id); Losing(n0);
        var m0 = senate0.Add(w0, other0.Id, "foreign_peace", "vashti");
        foreach (var h in w0.Houses.Keys) m0.Votes[h] = 1;
        w0.Turn++; senate0.Tick(w0); Assert.True(m0.Passed); Assert.Equal("", n0.KeepFor);
        MakeThePeace(w0, ns0, n0); Assert.False(n0.AtWar);
        Assert.Equal(Khans, camps0.OwnerId);

        // with it: the mover asks to keep what it took, the Senate carries the peace so written, and the Camps stay the house's
        var (w, ns, senate, me, mine, other) = Start(); var n = w.Nation("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id); var camps = Take(w, mine.Id); Losing(n);
        Assert.True(SenatePeace.GivesUp(n, Content.Nations.Def("vashti")!));
        var m = senate.Add(w, other.Id, "foreign_peace", "vashti");
        var ctx = new CommandContext(w, TestContent.Rng());
        var keep = new PeaceSayCommand(me.Id, m.Id, SenatePeace.Keep, Content.Nations); Assert.Null(keep.Refusal(ctx));
        new CommandExecutor().TryExecute(keep, ctx);
        Assert.Contains(senate.Why(w, m, mine.Id), x => x.why.Contains("moved the war") && x.by == 3);   // the roll call names it
        Assert.Contains("asks that the peace leave it The Long Grass Camps: carried, they stay yours", senate.Ground(w, m));
        foreach (var h in w.Houses.Keys) m.Votes[h] = 1;
        w.Turn++; senate.Tick(w); Assert.True(m.Passed); Assert.Equal(mine.Id, n.KeepFor);
        MakeThePeace(w, ns, n); Assert.False(n.AtWar);
        Assert.Equal(mine.Id, camps.OwnerId);
        Assert.Equal(1, w.Counter(NationSystem.KeptAtPeaceCounter));
        Assert.Equal("", n.KeepFor);                                                     // the term was the peace's, and the peace is made

        // and if the Senate does not agree, the peace is not made on it: nothing is kept
        var (w2, _, senate2, me2, mine2, other2) = Start(); var n2 = w2.Nation("vashti")!;
        NationSystem.DeclareWar(w2, Content.Nations, "vashti", mine2.Id); Take(w2, mine2.Id); Losing(n2);
        var m2 = senate2.Add(w2, other2.Id, "foreign_peace", "vashti"); SenatePeace.Say(w2, Content.Nations, m2, mine2.Id, SenatePeace.Keep);
        foreach (var h in w2.Houses.Keys) m2.Votes[h] = -1;
        w2.Turn++; senate2.Tick(w2); Assert.False(m2.Passed); Assert.Equal("", n2.KeepFor); Assert.Equal(0, n2.PeaceVoted);
    }

    [Fact]
    public void SpeakingAgainst_TurnsEveryHouse_AndCostsTheMoverWhenItFails()
    {
        var (w, _, senate, _, mine, other) = Start();
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        var m = senate.Add(w, other.Id, "foreign_peace", "vashti");
        var others = w.Houses.Values.Where(h => w.OfTheReach(h.Id) && h.Id != mine.Id && h.Id != other.Id && Economy.HeadOf(w, h) != null).ToList();
        var before = others.ToDictionary(h => h.Id, h => senate.RawLean(w, m, h.Id));
        SenatePeace.Say(w, Content.Nations, m, mine.Id, SenatePeace.Against);
        foreach (var h in others)
        {
            int by = SenatePeace.Lean(w, m, h, out var why);
            Assert.True(by <= -1, h.Id); Assert.Contains("speaks against the peace", why);
            Assert.Equal(before[h.Id] + by, senate.RawLean(w, m, h.Id));                // its own lean moves by just that much
            Assert.Contains(senate.Why(w, m, h.Id), x => x.why == why && x.by == by);    // and the roll call names it
        }
        Assert.Equal(-4, SenatePeace.Lean(w, m, mine, out _));
        // the Senate carries it all the same: the mover pays in name and standing
        int legit = mine.Legitimacy; w.WorldCounters["senate_standing:" + mine.Id] = 2;
        foreach (var h in w.Houses.Keys) m.Votes[h] = 1;
        w.Turn++; senate.Tick(w);
        Assert.True(m.Passed);
        Assert.Equal(Math.Max(0, legit - SenatePeace.AgainstLostLegitimacy), mine.Legitimacy);
        Assert.Equal(1, w.Counter("senate_standing:" + mine.Id));

        // thrown out: the mover was heard, and its standing rises
        var (w2, _, senate2, _, mine2, other2) = Start();
        NationSystem.DeclareWar(w2, Content.Nations, "vashti", mine2.Id);
        var m2 = senate2.Add(w2, other2.Id, "foreign_peace", "vashti"); SenatePeace.Say(w2, Content.Nations, m2, mine2.Id, SenatePeace.Against);
        foreach (var h in w2.Houses.Keys) m2.Votes[h] = -1;
        w2.Turn++; senate2.Tick(w2);
        Assert.False(m2.Passed); Assert.Equal(1, w2.Counter("senate_standing:" + mine2.Id));
    }

    [Fact]
    public void TheTribute_GoesToTheMover_WhenItAskedAndTheScoreWinsIt()
    {
        var (w, ns, senate, _, mine, other) = Start(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id); n.ScoreReach = 4; n.ScoreNation = 0;   // 66: they would pay
        Assert.Equal("tribute", NationSystem.Best(n, d));
        var m = senate.Add(w, other.Id, "foreign_peace", "vashti");
        SenatePeace.Say(w, Content.Nations, m, mine.Id, SenatePeace.Tribute); Assert.Equal(SenatePeace.Tribute, m.Say);
        foreach (var h in w.Houses.Keys) m.Votes[h] = 1;
        w.Turn++; senate.Tick(w); Assert.Equal(mine.Id, n.TributeFor);
        MakeThePeace(w, ns, n);
        Assert.Equal("tribute", n.LastPeace); Assert.Equal(mine.Id, n.TreatyWith);       // paid to the house that moved and carried the war
    }

    [Fact]
    public void AnotherHouseThatMovedTheWar_AnswersByARule()
    {
        var (w, _, senate, _, mine, other) = Start(); var n = w.Nation("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", other.Id);
        // it took the Camps, and the peace as the war stands would give them up: it asks to keep them
        Take(w, other.Id); Losing(n);
        var m = senate.Add(w, mine.Id, "foreign_peace", "vashti");
        Assert.Equal(SenatePeace.Keep, m.Say);
        Assert.Contains(w.History, x => x.Text.Contains("asked that the peace leave it The Long Grass Camps"));
        // the score wins tribute: it asks the tribute; well ahead, but not so far: it speaks against; else it supports
        var probe = new Motion { Id = "probe", Kind = "foreign_peace", ProposerHouseId = mine.Id, TargetId = "vashti" };
        n.ScoreReach = 4; n.ScoreNation = 0; Assert.Equal(SenatePeace.Tribute, SenatePeace.NpcSay(w, Content.Nations, probe, other));
        n.ScoreReach = 3; Assert.Equal(SenatePeace.Against, SenatePeace.NpcSay(w, Content.Nations, probe, other));
        n.ScoreReach = 1; Assert.Equal(SenatePeace.Keep, SenatePeace.NpcSay(w, Content.Nations, probe, other));        // a peace near even gives up what it took
        w.Holding(Camps)!.OwnerId = Khans; Assert.Equal(SenatePeace.Support, SenatePeace.NpcSay(w, Content.Nations, probe, other));   // holding nothing of theirs, it lets it be
        // the house that moves the peace itself is not asked about it
        var (w2, _, senate2, _, _, other2) = Start();
        NationSystem.DeclareWar(w2, Content.Nations, "vashti", other2.Id);
        var own = senate2.Add(w2, other2.Id, "foreign_peace", "vashti");
        Assert.Null(SenatePeace.Mover(w2, own)); Assert.Equal("", own.Say);
    }
}
