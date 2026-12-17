using System.Reflection;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 3 (the Senate, votes, the courts and the opposition): each rule built has a test here that fails
/// without it, played the way the game plays it (docs/SENATE.md and docs/LADDER.md, "round 3").</summary>
public class R3SenateCourtsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;

    private sealed class G
    {
        public TurnController Tc = null!; public World W = null!; public Character Me = null!; public House Mine = null!;
        public CommandContext Ctx => new(W, WorldBuilder.RngFor(W));
        public SenateSystem Senate => Tc.Senate;
        public bool Do(ICommand c) => Tc.Executor.TryExecute(c, Ctx);
    }

    /// <summary>The Old Lion in year four, with an empty docket, an empty court and no war of the house standing.</summary>
    private static G Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Turn = 4;
        w.Motions.Clear(); w.VotePledges.Clear(); w.News.Clear();
        w.Magistrates.Clear(); w.OfficeWork.Clear(); w.OfficeRecord.Clear(); w.Indictments.Clear(); w.Judgments.Clear();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; mine.Treasury.Credits = 200; w.PoolsFor(me.Id).Influence = 30;
        w.Wars.RemoveAll(x => x.Involves(mine.Id));
        return new G { Tc = tc, W = w, Me = me, Mine = mine };
    }
    private static List<House> Others(G g) => g.W.Houses.Values.Where(h => h.Id != g.Mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(g.W, h) != null && PolitySystem.InReach(g.W, h.Id)
        && g.W.Wars.All(x => !x.Between(g.Mine.Id, h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, params string[] natures)
    {
        if (h.HeadId.Length == 0 && Economy.HeadOf(w, h) is { } leads) h.HeadId = leads.Id;   // whoever led the house still leads it
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 40, Sex = "male", CareerTrack = "law", CareerRank = 2 }; foreach (var n in natures) c.NatureTraits.Add(n);
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Sit(World w, Character c) { w.Magistrates.RemoveAll(m => m.CharacterId == c.Id); w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = c.HouseId, CharacterId = c.Id, SinceTurn = w.Turn - 3 }); }
    private static OfficeDeed Deed(World w, Character who, string what = LadderSystem.TookGift, string against = "")
    {
        var d = new OfficeDeed { Id = "deed_" + who.Id + "_" + w.OfficeRecord.Count, CharacterId = who.Id, HouseId = who.HouseId, RungId = LadderSystem.Praetor, Turn = w.Turn, What = what, AgainstId = against }; w.OfficeRecord.Add(d); return d;
    }
    private static void Unskilled(World w, House h) { foreach (var c in w.LivingCharacters().Where(c => c.HouseId == h.Id)) { c.Skills["law"] = 0; c.Skills["oratory"] = 0; } }

    // ------------------------------------------------------------------ the Senate

    [Fact]
    public void A_censured_house_moves_no_motion_whoever_would_move_it_and_the_refusal_says_so()
    {
        var g = Start(); var o = Others(g);
        // the player's own house: refused in so many words, with the year the censure runs out
        g.W.WorldCounters[SenateSystem.CensuredKey(g.Mine.Id)] = g.W.Turn + 3;
        Assert.False(g.Senate.MayPropose(g.W, g.Mine.Id)); Assert.True(g.Senate.HasVoice(g.W, g.Mine.Id));
        var levy = new ProposeMotionCommand(g.Me.Id, "levy", "", g.Senate);
        Assert.Equal($"your house is under the Senate's censure until year {g.W.Turn + 3}, and moves no motion until then", levy.Refusal(g.Ctx)); Assert.False(g.Do(levy));
        Assert.Equal(levy.Refusal(g.Ctx), ProposeMotionCommand.Barred(g.W, g.Mine, g.Senate));   // what the chamber's line says is what the command says
        Assert.True(CourtProjection.Build(g.Tc, Content).Senate!.MayPropose);   // the house keeps its voice: the line says why it moves nothing
        g.W.WorldCounters.Remove(SenateSystem.CensuredKey(g.Mine.Id));
        // the other houses: censure all but one for five years and let three years of the Reach's business run; none of them moves anything
        var censured = o.Skip(1).Select(h => h.Id).ToHashSet(); foreach (var id in censured) g.W.WorldCounters[SenateSystem.CensuredKey(id)] = g.W.Turn + 5;
        int from = g.W.Turn;
        for (int i = 0; i < 3; i++) { g.Tc.EndTurn(); g.Tc.BeginTurn(); }
        Assert.Equal(0, g.W.Counter(SenateSystem.CensuredMovedKey));
        Assert.DoesNotContain(g.W.Motions, m => m.ProposedTurn >= from && censured.Contains(m.ProposerHouseId) && m.ProposedTurn < g.W.Counter(SenateSystem.CensuredKey(m.ProposerHouseId)));
        // and the counter that would catch it is bumped by anything that slips past
        g.Senate.Add(g.W, o[1].Id, "levy", ""); Assert.Equal(1, g.W.Counter(SenateSystem.CensuredMovedKey));
    }

    [Fact]
    public void A_petition_for_a_rank_takes_no_place_on_the_docket_and_a_full_docket_says_when_its_first_place_opens()
    {
        var g = Start(); var o = Others(g);
        var first = g.Senate.Add(g.W, o[0].Id, "levy", ""); g.W.Turn++; g.Senate.Add(g.W, o[1].Id, "levy", "");
        Assert.Equal(2, SenateSystem.Places(g.W));
        var petition = g.Senate.Add(g.W, o[2].Id, ProgressionSystem.PetitionKind, o[2].Id);
        Assert.False(SenateSystem.TakesAPlace(petition)); Assert.Equal(2, SenateSystem.Places(g.W));
        // the first place opens when the oldest is counted: at the end of the year after it was moved, here this year
        Assert.StartsWith($"the docket is full: the Senate hears two matters at a time, and the first place opens at the end of this year", SenateSystem.FullSays(g.W));
        Assert.EndsWith("a petition for the house's own rank takes no place, and waits for none", SenateSystem.FullSays(g.W));
        g.W.Motions.Remove(first);
        g.Senate.Add(g.W, o[3].Id, "levy", "");
        Assert.StartsWith($"the docket is full: the Senate hears two matters at a time, and the first place opens at the end of year {g.W.Turn + 1}", SenateSystem.FullSays(g.W));
    }

    [Fact]
    public void Whether_a_whip_held_is_read_from_the_roll_call()
    {
        var m = new Motion { Id = "m" }; m.Marks["turned"] = SenateSystem.MarkWhipped; m.Marks["came"] = "own"; m.Seats["came"] = 5; m.Seats["turned"] = 5;
        Assert.Equal(YearInBrief.Held.Turned, YearInBrief.WhipHeld(m, "turned", 1, 1));          // voted the whip's way, and the roll says the whip did it
        Assert.Equal(YearInBrief.Held.Anyway, YearInBrief.WhipHeld(m, "came", 1, 1));            // voted the whip's way of its own accord
        Assert.Equal(YearInBrief.Held.Aside, YearInBrief.WhipHeld(m, "turned", 1, 0));           // turned from against to standing aside: it held as far as it would go
        Assert.Equal(YearInBrief.Held.Not, YearInBrief.WhipHeld(m, "turned", 1, -1));            // voted the other way: it did not hold
        Assert.Equal(YearInBrief.Held.Not, YearInBrief.WhipHeld(m, "came", 1, 0));               // stood aside where it would have anyway
        Assert.Equal(YearInBrief.Held.Turned, YearInBrief.WhipHeld(new Motion(), "x", -1, -1));  // a roll from before the marks: the whip is given the vote
    }

    [Fact]
    public void A_whip_that_may_not_hold_is_said_before_the_count_and_the_whip_button_says_one_reckoning()
    {
        var g = Start(); var o = Others(g);
        var m = g.Senate.Add(g.W, o[0].Id, "levy", ""); g.Senate.Tick(g.W);
        // the whip's words agree with its figure on every house of the chamber
        foreach (var h in o.Skip(1))
        {
            int swing = g.Senate.WhipSwing(g.W, m, h.Id, 1); string says = g.Senate.WhipSays(g.W, m, h.Id, 1);
            Assert.StartsWith(swing > 0 ? $"A whip moves the count {swing} toward carrying it." : "A whip would change nothing in the count", says);
            if (says.Contains(": it goes from ") && !says.Contains(" It leads ")) Assert.True(swing > 0, says);   // a vote that turns moves the count, but for a leader's bench
        }
        // a house the player whipped that leans only a point its way after the whip is named on the motion card, with its seats
        string mine = g.Mine.Id; House? soft = null;
        foreach (var h in o.Skip(1).Where(h => g.Senate.Weight(g.W, h.Id) > 0 && (FactionSystem.Of(g.W, h.Id) == null || FactionSystem.Of(g.W, h.Id)!.LeaderHouseId != h.Id)))
        {
            m.Lobbied.Add(mine + "→" + h.Id); m.Lobby[h.Id] = 3;
            for (int i = 0; i < 6 && g.Senate.Lean(g.W, m, h.Id) != 1; i++) m.Lobby[h.Id] += 1 - g.Senate.Lean(g.W, m, h.Id);
            if (g.Senate.Lean(g.W, m, h.Id) == 1 && m.Lobby[h.Id] > 0) { soft = h; break; }
            m.Lobbied.Remove(mine + "→" + h.Id); m.Lobby.Remove(h.Id);
        }
        Assert.NotNull(soft);
        var (id, lean, side, seats) = Assert.Single(g.Senate.SoftWhips(g.W, m, mine)); Assert.Equal(soft!.Id, id); Assert.Equal(1, lean); Assert.Equal(1, side); Assert.True(seats > 0);
        Assert.StartsWith($"Your whip on {soft.Name} may not hold: it leans only +1 your way after it", g.Senate.SoftWhipsSays(g.W, m, mine));
        Assert.Equal(g.Senate.SoftWhipsSays(g.W, m, mine), CourtProjection.Build(g.Tc, Content).Senate!.Docket.Single(c => c.Id == m.Id).SoftWhips);
        // whipped hard, it holds, and nothing is said
        m.Lobby[soft.Id] += 6; Assert.Empty(g.Senate.SoftWhips(g.W, m, mine)); Assert.Equal("", g.Senate.SoftWhipsSays(g.W, m, mine));
    }

    [Fact]
    public void A_house_that_depends_on_a_mover_naming_itself_says_so_on_one_line()
    {
        var g = Start(); var o = Others(g); var mover = o[0]; var client = o[1]; client.PatronId = mover.Id;
        var office = Offices.Defs.First(d => !d.Elected);
        var m = g.Senate.Add(g.W, mover.Id, "commission", mover.Id, office.Id);
        var depends = g.Senate.Why(g.W, m, client.Id).Where(x => x.why.StartsWith("it depends on", StringComparison.Ordinal)).ToList();
        var line = Assert.Single(depends);   // was the same words twice: "it depends on House Voss (+2); it depends on House Voss (+2)"
        Assert.Equal("it depends on " + mover.Name, line.why);
        int sway = OrderSystem.Sway(g.W, client, mover).lean; Assert.Equal(Math.Min(2, sway) + sway, line.by);   // both parts, summed
    }

    [Fact]
    public void Asking_a_house_above_to_move_a_motion_shows_both_forecasts()
    {
        var g = Start(); var o = Others(g); var above = o[0];
        var (yf, ya) = g.Senate.Forecast(g.W, g.Mine.Id, "levy", ""); var (tf, ta) = g.Senate.Forecast(g.W, above.Id, "levy", "");
        string says = g.Senate.AskForecastsSays(g.W, g.Mine.Id, above.Id, "levy", "");
        Assert.StartsWith("Moved in your name now, it would ", says); Assert.Contains($", {yf} to {ya}; moved by {above.Name} in its own, it would ", says); Assert.EndsWith($", {tf} to {ta}.", says);
        Assert.Contains(yf > ya ? $"carry by {yf - ya}" : yf < ya ? $"fail by {ya - yf}" : "be tied", says);
        string razor = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "SenateScreen.razor"));
        Assert.Contains("senate.AskForecastsSays(", razor); Assert.Contains("data-ask-forecast", razor);   // on the button, its question, and beside it
    }

    [Fact]
    public void A_motion_that_would_put_your_house_out_of_an_office_says_so_in_red_and_the_loss_is_told_the_year_it_happens()
    {
        var g = Start(); var o = Others(g); var office = Offices.Defs.First(d => !d.Elected);
        OfficeSystem.Grant(g.W, office, g.Mine.Id, g.Me);
        var m = g.Senate.Add(g.W, o[0].Id, "commission", o[0].Id, office.Id);
        string takes = $"If it carries, you are put out of the office of {office.Name}.";
        Assert.Equal(takes, g.Senate.TakesOfficeSays(g.W, m, g.Mine.Id));
        var card = CourtProjection.Build(g.Tc, Content).Senate!.Docket.Single(c => c.Id == m.Id); Assert.Equal(takes, card.TakesOffice);
        string razor = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "SenateScreen.razor"));
        Assert.Contains("TakesOffice", razor);
        // a commission of the house's own to another office takes nothing
        var own = g.Senate.Add(g.W, g.Mine.Id, "commission", g.Mine.Id, Offices.Defs.First(d => !d.Elected && d.Id != office.Id).Id); Assert.Equal("", g.Senate.TakesOfficeSays(g.W, own, g.Mine.Id));
        // the office lost to a court is a line in the year's news, with why; one undone by a commission is told once
        g.W.News.Clear(); OfficeSystem.Strip(g.W, office, "a court has barred you from office", false);
        Assert.Contains(g.W.News, n => n.Tone == "warn" && n.Text == $"You are put out of the office of {office.Name}: a court has barred you from office.");
        OfficeSystem.Grant(g.W, office, g.Mine.Id, g.Me); g.W.News.Clear();
        OfficeSystem.Grant(g.W, office, o[0].Id, Economy.HeadOf(g.W, o[0])!);
        Assert.Single(g.W.News, n => n.Text.Contains(office.Name) && n.Tone == "warn");
    }

    [Fact]
    public void A_suffect_election_to_one_empty_chair_chooses_one_and_a_censure_ground_says_nothing_of_the_count()
    {
        var g = Start(); var w = g.W; var o = Others(g);
        while (ElectionSystem.Due(w)) w.Turn++;
        // one chosen at a suffect count for one empty chair: Consulship.Chances (R3InterfaceTests, politics 14)
        string razor = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "SenateScreen.razor"));
        Assert.Contains("Consulship.Chances(", razor);
        // the ground of a censure names the ill will, not a count it may not have
        var a = Economy.HeadOf(w, o[0])!; var b = Economy.HeadOf(w, o[1])!; w.Relationship(a.Id, b.Id).Disposition = -50;
        var m = g.Senate.Add(w, o[0].Id, "censure", o[1].Id); string ground = g.Senate.Ground(w, m);
        Assert.DoesNotContain("has the votes", ground);
        if (!FeudSystem.Between(w, o[0].Id, o[1].Id) && !w.AtWar(o[0].Id, o[1].Id)) Assert.Equal($"The ground: {a.Name} thinks ill of {b.Name} (−50), and means the chamber to hear it.", ground);
    }

    [Fact]
    public void A_commission_of_your_house_to_another_office_is_another_motion_and_the_composer_offers_no_office_held()
    {
        var g = Start(); var o = Others(g);
        var offices = Offices.Defs.Where(d => !d.Elected && !OfficeSystem.Holds(g.W, g.Mine.Id, d.Id) && OfficeSystem.Candidate(g.W, d, g.Mine.Id) != null).ToList();
        Assert.True(offices.Count >= 2);
        g.Senate.Add(g.W, o[0].Id, "commission", g.Mine.Id, offices[0].Id);
        var second = new ProposeMotionCommand(g.Me.Id, "commission", g.Mine.Id, g.Senate, officeId: offices[1].Id);
        Assert.NotEqual("already before the Senate", second.Refusal(g.Ctx));   // was refused so, for a commission of the house to another office
        Assert.Equal("a commission to that office is before the Senate already: vote on it", new ProposeMotionCommand(g.Me.Id, "commission", g.Mine.Id, g.Senate, officeId: offices[0].Id).Refusal(g.Ctx));
        // a censure of the same house is still one at a time
        g.W.Motions.Clear(); g.Senate.Add(g.W, o[0].Id, "censure", o[1].Id);
        Assert.Equal("already before the Senate", new ProposeMotionCommand(g.Me.Id, "censure", o[1].Id, g.Senate).Refusal(g.Ctx));
        string razor = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "SenateScreen.razor"));
        Assert.Contains("!OfficeSystem.Holds(w, houseId, o.Id)", razor); Assert.Contains("\"holds it already\" : \"no one could take it\"", razor);
        Assert.Contains("Cap(leadNo.TrimEnd('.')) + \". \" + askLead.Says(w)", razor);   // the bench's count whatever the influence
    }

    [Fact]
    public void A_vote_for_a_vote_is_not_done_both_ways_while_the_other_half_waits()
    {
        var g = Start(); var w = g.W; var o = Others(g); var thalen = o[0];
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(WealthSystem.FavourPrefix, StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k);
        var mine = g.Senate.Add(w, g.Mine.Id, "levy", ""); var theirs = g.Senate.Add(w, thalen.Id, "levy", ""); theirs.ProposedTurn = w.Turn - 1;
        w.VotePledges.Add(new VotePledge { ByHouseId = thalen.Id, ToHouseId = g.Mine.Id, MotionId = mine.Id, Side = 1, Turn = w.Turn, Bargain = true });
        w.VotePledges.Add(new VotePledge { ByHouseId = g.Mine.Id, ToHouseId = thalen.Id, MotionId = theirs.Id, Side = 1, Turn = w.Turn, Bargain = true });
        theirs.Votes[g.Mine.Id] = 1; w.News.Clear();
        DealingsSystem.MotionCounted(w, theirs);
        var told = Assert.Single(w.News, n => n.Text.StartsWith("You voted as you gave " + thalen.Name + " your word", StringComparison.Ordinal));
        Assert.Contains($"its own half, its word on your motion, is kept or broken at that motion's count at the end of year {w.Turn + 1}", told.Text);
        Assert.DoesNotContain("done both ways", told.Text);   // was said before the other house's half was kept
    }

    [Fact]
    public void A_house_fallen_since_the_roll_was_called_is_named_as_a_house()
    {
        var g = Start(); var m = new Motion { Id = "gone" }; m.Seats["kessler"] = 4; m.Seats["old_vey"] = 2; m.Votes["kessler"] = 1;
        var roll = CourtProjection.RollOf(g.W, m, g.Mine.Id);
        Assert.Equal(new[] { "House Kessler", "House Old Vey" }, roll.Select(r => r.HouseName).ToArray());   // was "kessler"
    }

    // ------------------------------------------------------------------ the courts

    [Fact]
    public void Before_an_upright_praetor_the_pleading_moves_the_odds_and_the_verdict_reads_the_same_figure()
    {
        Assert.Equal(LadderSystem.UprightBase, LadderSystem.UprightChance(3, 3));
        Assert.Equal(70, LadderSystem.UprightChance(0, 2)); Assert.Equal(90, LadderSystem.UprightChance(2, 0)); Assert.Equal(100, LadderSystem.UprightChance(4, 0)); Assert.Equal(LadderSystem.UprightLeast, LadderSystem.UprightChance(0, 40));
        var g = Start(); var o = Others(g); var w = g.W; var accuser = o[0]; Unskilled(w, accuser);
        var judge = Person(w, o[1], "upright_judge", "Just"); Sit(w, judge);
        var kin = Person(w, g.Mine, "r3_kin"); var pleader = Person(w, g.Mine, "r3_pleader"); pleader.Skills["law"] = 1; pleader.Skills["oratory"] = 1;
        var d = Deed(w, kin, against: o[2].Id);
        var c = LadderSystem.Indict(w, Offices, Economy.HeadOf(w, accuser)!, d); c.ProsecutionHired = 0; c.Witnesses = 0;
        // nobody to answer: the record weighs
        Assert.Equal(LadderSystem.UprightChance(LadderSystem.ProsecutionAt(w, c), LadderSystem.DefenceAt(w, c)), LadderSystem.TrialOdds(w, c).chance);
        // a defence that out-pleads the prosecution lowers it: not "100 in 100" with the defence ahead (the persona loop, round 3)
        c.PleaderId = pleader.Id; Assert.True(LadderSystem.DefenceAt(w, c) > LadderSystem.ProsecutionAt(w, c));
        Assert.True(LadderSystem.TrialOdds(w, c).chance < LadderSystem.UprightBase);
        Assert.Equal(LadderSystem.UprightChance(LadderSystem.ProsecutionAt(w, c), LadderSystem.DefenceAt(w, c)), LadderSystem.TrialOdds(w, c).chance);
        Assert.Contains($"about {LadderSystem.TrialOdds(w, c).chance} in a hundred", LadderSystem.ChargePleadSays(w, c, pleader));
        // the verdict rolls on that figure: sure at four points up, and some go free at the floor
        var deeds = Enumerable.Range(0, 12).Select(_ => Deed(w, kin, against: o[2].Id)).ToList();
        Assert.All(deeds, x => Assert.True(LadderSystem.Verdict(w, x, accuser.Id, judge, 0, 4).guilty));
        Assert.Contains(deeds, x => !LadderSystem.Verdict(w, x, accuser.Id, judge, 40, 0).guilty);
        Assert.Contains(deeds, x => LadderSystem.Verdict(w, x, accuser.Id, judge, 40, 0).guilty == false && LadderSystem.Verdict(w, x, accuser.Id, judge, 0, 4).guilty);
        // whether one of the powerful flees reads the same figure (ChargeSystem.WouldFlee asks ChargeChance)
        Assert.Equal(LadderSystem.UprightChance(0, 2), LadderSystem.ChargeChance(w, d, accuser.Id, judge, 2, 0));
    }

    [Fact]
    public void The_verdict_card_names_the_praetor_who_heard_it_and_how_the_trial_stood()
    {
        var g = Start(); var o = Others(g); var w = g.W;
        var them = o.First(h => !ChargeSystem.Powerful(w, Economy.HeadOf(w, h))); var head = Economy.HeadOf(w, them)!; head.NatureTraits.Add("Honorable");
        var bench = o.Where(h => h.Id != them.Id).ToList();
        var first = Person(w, bench[0], "first_judge", "Just"); Sit(w, first);
        var d = Deed(w, head, against: bench[2].Id); them.Treasury.Credits = Math.Max(them.Treasury.Credits, 200);
        var trial = LadderSystem.Indict(w, Offices, g.Me, d); Assert.Equal(first.Id, trial.JudgeId);
        // the praetor it was given to no longer sits; another hears it
        w.Magistrates.RemoveAll(x => x.CharacterId == first.Id); var second = Person(w, bench[1], "second_judge", "Just"); Sit(w, second);
        trial.ProsecutionHired = 30;   // sure, before an upright praetor
        LadderSystem.HearDue(w, Offices); Assert.Equal(LadderSystem.Proved, trial.Outcome);
        Assert.Equal(second.Id, trial.JudgeId); Assert.Equal(100, trial.HeardAt); Assert.True(trial.HeardProsecution >= 30);
        Assert.Contains(w.News, n => n.Text.StartsWith(second.Name + ", praetor, finds your charge", StringComparison.Ordinal));
        w.Turn++;
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Key == "prosecuted:" + trial.Id);
        Assert.Contains(m.Around, f => f.Id == second.Id); Assert.DoesNotContain(m.Around, f => f.Id == first.Id);
        Assert.Contains($"It was heard at {SchemeSystem.In100(100)}, the prosecution pleading with law and oratory {trial.HeardProsecution} against the defence's {trial.HeardDefence}.", m.Why);
    }

    [Fact]
    public void A_suit_says_its_odds_and_the_other_sides_pleader_and_your_side_may_hire_an_advocate_or_gather_witnesses()
    {
        var g = Start(); var o = Others(g); var w = g.W; var them = o[0];
        var judge = Person(w, o[2], "suit_judge", "Ruthless"); Sit(w, judge);
        var b = new OfficeBusiness { Id = "case_r3", RungId = LadderSystem.Praetor, HolderId = judge.Id, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = them.Id, HouseB = g.Mine.Id,
            RightId = g.Mine.Id, Matter = "debt", Weight = LadderSystem.Arguable, Stake = 10, Held = true, PlaintiffId = them.Id };
        w.OfficeWork.Add(b);
        // the odds before anything is done, as the court would rule: one for sale finds for the richer house one time in two
        var (before, why) = LadderSystem.SuitOdds(w, b, g.Mine.Id); Assert.InRange(before, 0, 100); Assert.StartsWith("for sale", why);
        Assert.Equal($"{SchemeSystem.In100(before)} that it goes your way", LadderSystem.SuitOddsSays(before));
        Assert.StartsWith(them.Name + "'s best pleader is ", LadderSystem.OpposingSays(w, them.Id));
        // hire an advocate: 500 credits, once; the odds as they now stand are told
        g.Mine.Treasury.Credits = LadderSystem.HireCredits - 1;
        Assert.Equal($"needs {Money.Credits(LadderSystem.HireCredits)} in the treasury", new SuitCommand(g.Me.Id, SuitCommand.Hire, b.Id).Refusal(g.Ctx));
        g.Mine.Treasury.Credits = 100; int pleads = LadderSystem.SuitPleading(w, b, g.Mine.Id);
        Assert.True(g.Do(new SuitCommand(g.Me.Id, SuitCommand.Hire, b.Id)));
        Assert.Equal(100 - LadderSystem.HireCredits, g.Mine.Treasury.Credits); Assert.Equal(pleads + LadderSystem.HireEdge, LadderSystem.SuitPleading(w, b, g.Mine.Id));
        Assert.Equal("an advocate is hired already", new SuitCommand(g.Me.Id, SuitCommand.Hire, b.Id).Refusal(g.Ctx));
        Assert.Contains(w.News, n => n.Text.StartsWith("An advocate is hired for your side of the suit with " + them.Name, StringComparison.Ordinal) && n.Text.Contains("that it goes your way"));
        // gather witnesses: an agent this year, once
        int agents = g.Ctx.PoolsOf(g.Me.Id).Agents;
        if (agents >= LadderSystem.WitnessAgents)
        {
            Assert.True(g.Do(new SuitCommand(g.Me.Id, SuitCommand.Witnesses, b.Id)));
            Assert.Equal(agents - LadderSystem.WitnessAgents, g.Ctx.PoolsOf(g.Me.Id).Agents); Assert.Equal(pleads + LadderSystem.HireEdge + LadderSystem.WitnessEdge, LadderSystem.SuitPleading(w, b, g.Mine.Id));
            Assert.Equal("witnesses are gathered already", new SuitCommand(g.Me.Id, SuitCommand.Witnesses, b.Id).Refusal(g.Ctx));
        }
        // pleading enough keeps one for sale to the law, and the law is with the house here: the odds say so
        b.Hired = LadderSystem.AdvocateHolds + 10; var (after, afterWhy) = LadderSystem.SuitOdds(w, b, g.Mine.Id);
        Assert.Equal(LadderSystem.LawChance(w, b, g.Mine.Id, b.RightId), after); Assert.True(after >= LadderSystem.ReadChance(b)); Assert.Contains("kept to the law by your pleader", afterWhy);   // kept to the law, and the law read as it leans as often as its weight says, more often for the better pleading (the playtest of 2026-12, politician D6)
        // not a suit of another two houses', nor one decided
        b.Choice = LadderSystem.Law; Assert.Equal("no such suit is waiting", new SuitCommand(g.Me.Id, SuitCommand.Hire, b.Id).Refusal(g.Ctx));
        string panel = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "CourtsPanel.razor"));
        foreach (var hook in new[] { "data-suit-odds", "data-suit-hire", "data-suit-witnesses", "data-suit-lean", "data-charge-odds", "data-ground-odds" }) Assert.Contains(hook, panel);
        Assert.Contains("noLeanSuit = leanSuit == null ? \"no praetor sits to hear it\" : leanSuit.Refusal(G.Ctx)", panel);   // the plate is refused only for its own reason
        // the richer house is the player's own: it offers no gift unless it leans on the praetor, so the gift is not counted (veteran B7)
        g.Mine.Treasury.Credits = them.Treasury.Credits + 1000; b.Hired = 0; b.Choice = "";
        Assert.Contains("takes no gift your house has not offered, and yours has more in its treasury", LadderSystem.SuitOdds(w, b, g.Mine.Id).why);
        // two treasuries alike are said alike: neither has "more" (a Fallen House playthrough, "500 credits against 500")
        g.Mine.Treasury.Credits = them.Treasury.Credits;
        string even = LadderSystem.SuitOdds(w, b, g.Mine.Id).why;
        Assert.DoesNotContain(" against ", even); Assert.DoesNotContain("has more in its treasury", even); Assert.DoesNotContain("with more in its treasury", even);
        Assert.Contains($"{Money.HeldCredits(g.Mine.Treasury)} each", even);
    }

    [Fact]
    public void An_appeal_pays_back_what_was_paid_and_the_court_record_says_it_was_overturned()
    {
        var g = Start(); var w = g.W; var me = g.Me; me.CareerTrack = "law"; me.CareerRank = LadderSystem.JusticeRank;
        var o = Others(g); var wronged = o[0]; var winner = o[1]; var praetor = w.Characters.Values.First(c => c.Alive && c.HouseId == o[2].Id);
        var bent = new OfficeBusiness { Id = "bent_r3", RungId = "praetor", HolderId = praetor.Id, Kind = LadderSystem.Case, Turn = w.Turn, HouseA = wronged.Id, HouseB = winner.Id, RightId = wronged.Id, Choice = LadderSystem.Gift, WinnerId = winner.Id, Stake = 30, Paid = 13 };
        w.OfficeWork.Add(bent);
        var ruled = new JudgmentRecord { Turn = w.Turn, Judge = praetor.Name, WinnerId = winner.Id, LoserId = wronged.Id, Sum = 13, Set = 30, Stake = 30, Matter = "debt", How = "gift", Kind = "suit" };
        w.Judgments.Add(ruled);
        w.Turn++; LadderSystem.Tick(w, Offices, Content.Policies);
        var appeal = w.OfficeWork.Single(x => x.Kind == LadderSystem.Appeal && x.HolderId == me.Id && x.Turn == w.Turn); Assert.Equal(13, appeal.Paid);
        Assert.Contains($"pays back the {Money.Credits(13)} {wronged.Name} paid", LadderSystem.DutyChoiceSays(w, Content.Policies, appeal, LadderSystem.Overturn));
        wronged.Treasury.Credits = 20; winner.Treasury.Credits = 40;
        Assert.True(g.Do(new DutyCommand(me.Id, LadderSystem.Appeal, LadderSystem.Overturn, Offices, Content.Policies)));
        Assert.Equal(20 + 13, wronged.Treasury.Credits); Assert.Equal(40 - 13, winner.Treasury.Credits);   // what was paid, not twice the stake
        Assert.Equal(w.Turn, ruled.Overturned); Assert.Equal(13, ruled.Repaid);
        Assert.Equal($"{winner.Name} won it, until it was overturned on appeal in year {w.Turn}", LadderSystem.WentSays(w, ruled));
    }

    [Fact]
    public void A_suit_ended_in_terms_is_told_as_terms_and_who_paid_them_everywhere()
    {
        var g = Start(); var w = g.W; var o = Others(g);
        var terms = new JudgmentRecord { Turn = 9, Judge = "", WinnerId = g.Mine.Id, LoserId = o[0].Id, Sum = 5, Matter = "debt", Kind = "suit" };
        Assert.True(LadderSystem.OnTerms(terms));
        Assert.Equal($"it ended in terms, and {o[0].Name} paid", LadderSystem.WentSays(w, terms, g.Mine.Id));
        Assert.Equal($"they came to terms, which {o[0].Name} paid", LadderSystem.WentAfterAnd(w, terms));
        var lost = new JudgmentRecord { Turn = 9, Judge = "Test judge", WinnerId = o[0].Id, LoserId = g.Mine.Id, Sum = 5, Matter = "debt", Kind = "suit", How = "law" };
        Assert.Equal("your house lost it", LadderSystem.WentSays(w, lost, g.Mine.Id));
        Assert.Equal($"{o[0].Name} won it", LadderSystem.WentSays(w, lost));
    }

    [Fact]
    public void A_fine_on_a_charge_is_in_the_year_in_brief_once()
    {
        string brief = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Presentation", "YearInBrief.cs"));
        Assert.Contains("if (j.Kind == \"charge\" && !j.How.Contains(\"fled the Reach\", StringComparison.Ordinal)) continue;", brief);
        // the court's own line is the one that says it, the year it is heard, for a charge heard the year it is brought as for one held
        var g = Start(); var o = Others(g); var w = g.W; var accuser = o[0];
        var judge = Person(w, o[1], "fine_judge", "Just"); Sit(w, judge); var kin = Person(w, g.Mine, "fined_kin");
        var d = Deed(w, kin, against: o[2].Id); g.Mine.Treasury.Credits = 100; w.News.Clear();
        var c = LadderSystem.Indict(w, Offices, Economy.HeadOf(w, accuser)!, d); c.ProsecutionHired = 10; c.HearTurn = w.Turn;
        LadderSystem.HearDue(w, Offices); Assert.Equal(LadderSystem.Proved, c.Outcome);
        Assert.Single(w.News, n => n.Text.Contains(judge.Name + ", praetor, finds") && n.Text.Contains(kin.Name));
    }

    [Fact]
    public void Reading_the_accounts_says_what_it_found_the_year_it_is_done()
    {
        var g = Start(); var w = g.W; var me = g.Me; me.CareerTrack = "law"; me.CareerRank = LadderSystem.JusticeRank;
        var duties = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "LadderSystem.Duties.cs"));
        // found, and not found, each a line in the year's news as well as the chronicle
        Assert.Contains("w.Tell(\"good\", CaughtSays(w, offices, who, thief, found, \"reads the year's accounts in the Senate\", 15)", duties);
        Assert.Contains("the year's accounts and {finds} them in order.", duties);
        Assert.Contains("the magistrates to account. Nothing is proved against any of them, and all of them resent being asked.\", \"senate:ladder\"", duties);
    }

    // ------------------------------------------------------------------ the opposition

    [Fact]
    public void A_slight_is_one_that_could_be_true_and_not_the_same_one_again()
    {
        var g = Start(); var w = g.W; var o = Others(g); var by = Economy.HeadOf(w, o[0])!; var to = g.Me;
        g.Mine.Debt = 0; g.Mine.Treasury.Credits = 500; w.HouseLoans.RemoveAll(l => l.BorrowerId == g.Mine.Id); w.Offices.RemoveAll(x => x.HouseId == o[0].Id && x.OfficeId.StartsWith("consul", StringComparison.Ordinal));
        w.WorldCounters.Remove(RegardDeeds.SpokeKey(to.Id));
        int speech = Array.FindIndex(RegardDeeds.Slights, s => s.Contains("speech")), debts = Array.FindIndex(RegardDeeds.Slights, s => s.Contains("debts")), seats = Array.FindIndex(RegardDeeds.Slights, s => s.Contains("bought its seats"));
        Assert.False(RegardDeeds.Fits(w, speech, by, to)); Assert.False(RegardDeeds.Fits(w, debts, by, to)); Assert.False(RegardDeeds.Fits(w, seats, by, to));
        // over many years no slight names a speech never made, debts the house does not owe, or seats it did not buy
        for (int i = 0; i < 40; i++)
        {
            string s = RegardDeeds.Slight(w, by, to);
            Assert.DoesNotContain("speech", s); Assert.DoesNotContain("debts", s); Assert.DoesNotContain("bought its seats", s); Assert.DoesNotContain("consul's dinner", s);
        }
        // one who spoke in the chamber this year or last may be laughed at for it; and a house in debt has its debts spread
        w.WorldCounters[RegardDeeds.SpokeKey(to.Id)] = w.Turn + 1; Assert.True(RegardDeeds.Fits(w, speech, by, to));
        w.Turn += 3; Assert.False(RegardDeeds.Fits(w, speech, by, to)); w.Turn -= 3;
        g.Mine.Debt = 10; Assert.True(RegardDeeds.Fits(w, debts, by, to)); g.Mine.Debt = 0;
        // a slight dealt in the last three years is not dealt again while another fits
        var needle = new NeedleRivalCommand(by.Id, to.Id); var said = new List<string>();
        for (int i = 0; i < 4; i++) { needle.Execute(new CommandContext(w, TestContent.Rng())); said.Add(RegardBook.Notes(w, by.Id, to.Id).Last(n => n.Cause == RegardBook.Slight).Deeds!.Last().Text); }
        Assert.Equal(said.Count, said.Distinct().Count());
    }

    [Fact]
    public void Slights_dealt_to_you_are_said_as_his_and_counted_by_who_dealt_them()
    {
        var g = Start(); var w = g.W; var me = g.Me;
        var heads = Others(g).Select(h => Economy.HeadOf(w, h)!).Where(c => RegardBook.Notes(w, c.Id, me.Id).Count == 0).ToList(); var him = heads[0]; var other = heads[1];   // nothing else held against you
        for (int i = 0; i < 3; i++) { w.Turn++; new NeedleRivalCommand(him.Id, me.Id).Execute(new CommandContext(w, TestContent.Rng())); }
        string grudge = MomentWords.Grudge(w, him, me);
        Assert.StartsWith($"{him.Name} has slighted you three times, the last in year {w.Turn}", grudge);   // was "counts your slights against him: three times"
        Assert.DoesNotContain("your slights", grudge);
        // and the slights you dealt him are yours, counted as such
        for (int i = 0; i < 2; i++) { w.Turn++; new NeedleRivalCommand(me.Id, other.Id).Execute(new CommandContext(w, TestContent.Rng())); }
        Assert.Equal($"{other.Name} counts your slights against {Pronoun.Him(other)}: two times, the last in year {w.Turn}.", MomentWords.Grudge(w, other, me));
    }

    [Fact]
    public void A_client_does_not_needle_its_patron()
    {
        var g = Start(); var w = g.W; var o = Others(g); var client = o[0]; var npc = Economy.HeadOf(w, client)!;
        npc.NatureTraits.Clear(); npc.NatureTraits.Add("Arrogant");
        foreach (var c in w.LivingCharacters().Where(c => c.Id != npc.Id)) w.Relationship(npc.Id, c.Id).Disposition = 0;
        w.Relationship(npc.Id, g.Me.Id).Disposition = -90;   // the one it likes least
        var choose = typeof(NpcAi).GetMethod("ChooseAction", BindingFlags.NonPublic | BindingFlags.Static, new[] { typeof(Character), typeof(World) })!;
        string Target() => choose.Invoke(null, new object[] { npc, w }) is NeedleRivalCommand n ? n.Describe() : "";
        Assert.Equal("needle " + g.Me.Id, Target());
        client.PatronId = g.Mine.Id;
        Assert.StartsWith("needle ", Target());   // it needles somebody still, only not its patron's people
        Assert.DoesNotContain(w.LivingCharacters().Where(c => c.HouseId == g.Mine.Id), c => Target() == "needle " + c.Id);
    }

    [Fact]
    public void A_grudge_keeps_its_own_time_not_a_slight_at_the_same_door_every_year()
    {
        // the Imperial Court playthrough, 2026-12-17: one head slighted the player three times in five years, a card each time
        var g = Start(); var w = g.W; var npc = Economy.HeadOf(w, Others(g)[0])!;
        npc.NatureTraits.Clear(); npc.NatureTraits.Add("Arrogant");
        foreach (var c in w.LivingCharacters().Where(c => c.Id != npc.Id)) w.Relationship(npc.Id, c.Id).Disposition = 0;
        w.Relationship(npc.Id, g.Me.Id).Disposition = -90;
        var choose = typeof(NpcAi).GetMethod("ChooseAction", BindingFlags.NonPublic | BindingFlags.Static, new[] { typeof(Character), typeof(World) })!;
        var dealt = new List<int>();
        for (int y = 0; y < 7; y++)
        {
            if (choose.Invoke(null, new object[] { npc, w }) is NeedleRivalCommand n && n.Describe() == "needle " + g.Me.Id)
            { n.Execute(new CommandContext(w, TestContent.Rng())); dealt.Add(w.Turn); }
            w.Turn++; RegardDeeds.Sweep(w);
        }
        Assert.Equal(3, dealt.Count);   // years 0, 3 and 6 of the seven, not all seven
        Assert.All(dealt.Zip(dealt.Skip(1)), p => Assert.True(p.Second - p.First >= RegardDeeds.NeedleGap));
        // and one who has just sent the head a gift to mend it does not slight the head the same year (the Fallen House playthrough)
        w.Turn += RegardDeeds.VisitSpan; RegardDeeds.Sweep(w); npc.Flags.Add(WealthSystem.MendChar);
        Assert.NotEqual("needle " + g.Me.Id, (choose.Invoke(null, new object[] { npc, w }) as NeedleRivalCommand)?.Describe());
    }

    [Fact]
    public void A_scheme_found_says_whose_legitimacy_and_what_regard_the_exposing_costs_in_plain_grammar()
    {
        var g = Start(); var w = g.W; var o = Others(g); var oh = o[0]; var owner = Economy.HeadOf(w, oh)!;
        var f = new SchemeFound { Id = "found_r3", OwnerId = owner.Id, OwnerHouseId = oh.Id, TargetId = g.Me.Id, Kind = SchemeSystem.Steal, Turn = w.Turn }; w.SchemesFound.Add(f);
        var q = Assert.Single(Questions.Of(g.Tc, Content), x => x.Key == Questions.Scheme + ":" + f.Id);
        Assert.Contains("set agents to steal from your house. They were found in year", q.Body);
        Assert.Equal($"at the end of year {w.Turn - 1}", Questions.FoundSays(w, w.Turn - 1));   // read the year after, found as the year ended (the New Man run)
        Assert.DoesNotContain("They meant to take", q.Body);   // what they were after is said once, in the sentence that names them (the Circling Heir run)
        Assert.DoesNotContain("house of you", q.Body);   // was "steal from the house of you"
        Assert.EndsWith(", before anything was taken.", q.Body);   // was "before it was done", with no "it" to be done (the Academy playthrough)
        var expose = q.Answers.Single(a => a.Id == SchemeSystem.Expose);
        Assert.Contains(expose.Items, i => i.Words == $"{oh.Name}'s legitimacy −{SchemeSystem.ExposeLegitimacy}");   // was "−3 legitimacy", read as the player's own
        Assert.Contains(expose.Items, i => i.Kind == "regard" && i.PersonId == owner.Id || i.Words.Contains(owner.Name));
        var secret = new SchemeFound { Id = "found_r3b", OwnerId = owner.Id, OwnerHouseId = oh.Id, TargetId = g.Me.Id, Kind = SchemeSystem.Secret, Turn = w.Turn };
        Assert.EndsWith("They were found before they had dug anything up.", SchemeSystem.AfterSays(w, secret));
        Assert.Contains("and it was you they dug into", SchemeSystem.AfterSays(w, secret)); Assert.DoesNotContain("you was", SchemeSystem.AfterSays(w, secret));   // was "you was"
    }

    [Fact]
    public void A_head_who_fell_is_followed_by_the_heir_named()
    {
        var g = Start(); var w = g.W; var o = Others(g); var dead = Economy.HeadOf(w, o[0])!; var next = Person(w, o[0], "heir_r3");
        string why = YearMoments.FallenWhy(w, dead, next, 15, 0, YearMoments.AsConsul);
        Assert.Contains($"from the ivory chair. {next.Name} never has.", why);   // was "He heard your name from the ivory chair. He never has."
        Assert.Contains($"{next.Name} has nothing yet to forgive.", YearMoments.FallenWhy(w, dead, next, -20, 0, YearMoments.AsConsul));
    }
}
