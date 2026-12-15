using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest's bugs of the Senate, the offices and the courts (docs/PERSONA_PLAYTEST.md, section E): what a ruling
/// offers, pays and reports is one figure; a suit is heard by a praetor who sits; one removed from office has no office's business; the
/// election is told; a charge that lapses says why; a duty's result counts what it moved; "close" means close; a house barred from moving
/// is told before it writes; one standing in every screen; a province named the right way round; who lost to the house's nominee; no
/// vacancy alert for a post already before the chamber; no suit over a matter that does not fit, nor the same one every year; and a
/// disgrace is not written as an office.</summary>
public class PersonaCourtsETests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        w.Magistrates.Clear(); w.OfficeWork.Clear(); w.OfficeRecord.Clear(); w.Candidacies.Clear(); w.Indictments.Clear(); w.Judgments.Clear();
        mine.Treasury.Credits = 100; mine.Treasury.Influence = 5; w.PoolsFor(me.Id).Influence = 5;
        return (tc, w, me, mine, new CommandContext(w, TestContent.Rng()));
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && w.Wars.All(x => !x.Between(mine.Id, h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, params string[] natures)
    {
        if (h.HeadId.Length == 0 && Economy.HeadOf(w, h) is { } leads) h.HeadId = leads.Id;
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 40, Sex = "male", CareerTrack = "law", CareerRank = 2 }; foreach (var n in natures) c.NatureTraits.Add(n);
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Sit(World w, Character c, string rung = LadderSystem.Praetor) { w.Magistrates.RemoveAll(m => m.CharacterId == c.Id); w.Magistrates.Add(new OfficeHolding { OfficeId = rung, HouseId = c.HouseId, CharacterId = c.Id, SinceTurn = w.Turn }); }
    private static void Calm(World w)
    {
        var heads = w.Houses.Values.Select(h => Economy.HeadOf(w, h)).Where(c => c != null).Select(c => c!).ToList();
        foreach (var a in heads) foreach (var b in heads) if (a.Id != b.Id) w.Relationship(a.Id, b.Id).Disposition = 20;
    }
    private static void Hate(World w, House of, House toward, int by = -50) => w.Relationship(Economy.HeadOf(w, of)!.Id, Economy.HeadOf(w, toward)!.Id).Disposition = by;
    private static void Year(World w) { LadderSystem.Tick(w, Offices, Content.Policies); w.Turn++; }

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx, House them, Character judge) Quarrel()
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine); Calm(w); Hate(w, others[0], mine);
        var judge = Person(w, others[2], "judge", "Just"); Sit(w, judge);
        others[0].Treasury.Credits = 100; others[0].Treasury.Influence = 5;
        return (tc, w, me, mine, ctx, others[0], judge);
    }
    private static OfficeBusiness Against(World w, House mine, House them, Character judge, int weight = LadderSystem.Arguable, bool rightIsMine = true, int stake = 10)
    {
        var b = new OfficeBusiness { Id = "case_against_" + w.OfficeWork.Count, RungId = LadderSystem.Praetor, HolderId = judge.Id, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = them.Id, HouseB = mine.Id,
            RightId = rightIsMine ? mine.Id : them.Id, Matter = "debt", Weight = weight, Stake = stake, Held = true, PlaintiffId = them.Id };
        w.OfficeWork.Add(b); return b;
    }
    private static (TurnController tc, World w, Character me, House mine, House accuser, Character judge, Character kin, Indictment charge) Charged()
    {
        var (tc, w, me, mine, _) = Start(); var others = Others(w, mine); Calm(w); Hate(w, others[0], mine);
        var judge = Person(w, others[2], "judge", "Just"); Sit(w, judge); var kin = Person(w, mine, "kin"); kin.Ambition = "";
        w.OfficeRecord.Add(new OfficeDeed { Id = "deed_kin", CharacterId = kin.Id, HouseId = mine.Id, RungId = LadderSystem.Praetor, Turn = w.Turn, What = LadderSystem.TookGift, AgainstId = others[3].Id });
        LadderSystem.Tick(w, Offices, Content.Policies); w.Turn++; Sit(w, judge);
        w.OfficeWork.Clear(); w.Judgments.Clear();
        return (tc, w, me, mine, others[0], judge, kin, w.Indictments.Single());
    }

    // ---------------- E1: what is offered, paid and reported is one figure ----------------

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void E1_a_ruling_the_loser_cannot_meet_reports_what_was_paid_what_was_owed_and_why(int theyHold)
    {
        var (tc, w, me, mine, ctx, them, judge) = Quarrel(); var g = LadderSystem.Grounds(w, mine, them)[0];
        Assert.True(tc.Executor.TryExecute(new BringSuitCommand(me.Id, them.Id, g.Matter, Offices), ctx));
        var suit = LadderSystem.SuitsNaming(w, mine.Id).Single(); suit.Weight = LadderSystem.Arguable; suit.RightId = mine.Id; them.Treasury.Influence = 0;
        int stake = LadderSystem.StakeOf(suit); Assert.True(stake > theyHold);
        Year(w); them.Treasury.Credits = theyHold;
        LadderSystem.Tick(w, Offices, Content.Policies);
        var ruling = Assert.Single(w.Judgments, j => j.Matter == LadderSystem.MatterOf(suit));
        Assert.Equal(theyHold, ruling.Sum); Assert.Equal(stake, ruling.Set); Assert.Equal(stake, ruling.Owed); Assert.Equal(judge.Name, ruling.Judge);
        Assert.False(LadderSystem.OnTerms(ruling));
        string paid = LadderSystem.PaidOf(theyHold, stake); Assert.Contains("owed", paid); Assert.Contains(Money.Credits(stake), paid);
        Assert.Contains(theyHold == 0 ? "nothing of the" : Money.Credits(theyHold) + " of the", paid);
        // the chronicle, the alert, the report and the year in brief all say the one sum, and why it fell short
        Assert.Contains(w.History, h => h.Text.Contains(them.Name + " pays " + paid));
        Assert.StartsWith("The court found for you: " + them.Name + " paid " + paid, LadderSystem.RulingSays(w, ruling, mine.Id));
        Assert.Contains(paid, ReportFacts.For(w, Content.Events.First(e => e.Id == "your_suit_is_upheld"), Content));
        // what came in is what the report may offer to send back
        Assert.Equal(theyHold, w.Counter(LadderSystem.SuitPaidKey));
        // and it survives a save
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); var kept = back.Judgments.Single(j => j.Matter == ruling.Matter && j.Turn == ruling.Turn);
        Assert.Equal(theyHold, kept.Sum); Assert.Equal(stake, kept.Owed);
    }

    [Fact]
    public void E1_terms_offered_are_the_terms_paid_terms_of_nothing_are_refused_and_terms_are_not_a_finding()
    {
        var (tc, w, me, mine, ctx, them, judge) = Quarrel();
        var suit = Against(w, mine, them, judge, LadderSystem.Arguable, rightIsMine: true, stake: 10);
        Assert.Equal(5, LadderSystem.TermsAsked(suit));
        // they hold less than half: the offer is what they hold, and says so
        them.Treasury.Credits = 2;
        Assert.Equal(2, LadderSystem.TermsOf(w, suit));
        string says = LadderSystem.TermsSays(w, suit, mine.Id); Assert.Contains(Money.Credits(2), says); Assert.Contains($"half of the {Money.Credits(LadderSystem.StakeOf(suit))} would be {Money.Credits(5)}", says);   // half of what, said (the playtest of 2026-12, politician I23)
        var q = Questions.Of(tc, Content).FirstOrDefault(x => x.Key == Questions.Suit + ":" + suit.Id);
        if (q != null) { var take = q.Answers.Single(a => a.Id == "settle"); Assert.Equal(says, take.Says); }
        // they hold nothing: there are no terms to take
        them.Treasury.Credits = 0;
        Assert.Contains("has nothing in its treasury to pay terms with", new SuitCommand(me.Id, SuitCommand.Settle, suit.Id).Refusal(ctx));
        // they hold two: two is paid, two is reported, and it is reported as terms
        them.Treasury.Credits = 2; int had = mine.Treasury.Credits;
        Assert.True(tc.Executor.TryExecute(new SuitCommand(me.Id, SuitCommand.Settle, suit.Id), ctx));
        Assert.Equal(had + 2, mine.Treasury.Credits); Assert.Equal(0, them.Treasury.Credits);
        var j = w.Judgments.Last(); Assert.Equal(2, j.Sum); Assert.Equal(5, j.Owed); Assert.True(LadderSystem.OnTerms(j));
        Assert.StartsWith("You came to terms with " + them.Name, LadderSystem.RulingSays(w, j, mine.Id));
        Assert.Contains(w.History, h => h.Text.Contains(them.Name + " pays " + LadderSystem.PaidOf(2, 5)));
        // the house that pays on terms is not told the court found against it
        var (tc2, w2, me2, mine2, ctx2, them2, judge2) = Quarrel();
        var lost = Against(w2, mine2, them2, judge2, LadderSystem.Arguable, rightIsMine: false, stake: 10); mine2.Treasury.Credits = 100;
        Assert.True(tc2.Executor.TryExecute(new SuitCommand(me2.Id, SuitCommand.Settle, lost.Id), ctx2));
        var paid = w2.Judgments.Last(); Assert.Equal(mine2.Id, paid.LoserId);
        string said = LadderSystem.RulingSays(w2, paid, mine2.Id); Assert.DoesNotContain("found against you", said); Assert.Contains("you paid " + them2.Name + " " + Money.Credits(5), said);
    }

    [Fact]
    public void E1_a_fine_the_house_cannot_meet_is_reported_as_what_was_paid_of_what_was_set()
    {
        var (_, w, _, mine, _, _, kin, charge) = Charged(); mine.Treasury.Credits = 2;
        LadderSystem.Tick(w, Offices, Content.Policies);
        Assert.Equal(LadderSystem.Proved, charge.Outcome);
        var j = Assert.Single(w.Judgments, x => x.Kind == "charge"); Assert.Equal(2, j.Sum); Assert.Equal(LadderSystem.FineCredits, j.Owed);
        string pays = LadderSystem.PaidOf(2, LadderSystem.FineCredits);
        Assert.Contains(w.News, n => n.Text.Contains("finds the charge against " + kin.Name + " proved") && n.Text.Contains("the house pays " + pays));
        Assert.Contains(w.History, h => h.Text.Contains("pays " + pays));
    }

    // ---------------- E2: a suit is heard by a praetor who sits ----------------

    [Fact]
    public void E2_a_suit_whose_praetor_no_longer_sits_is_taken_up_by_one_who_does_and_the_docket_names_them()
    {
        var (_, w, _, mine, _, them, judge) = Quarrel(); var others = Others(w, mine);
        var suit = Against(w, mine, them, judge);
        var next = Person(w, others[3], "judge_next", "Just"); Sit(w, next);
        w.Magistrates.RemoveAll(m => m.CharacterId == judge.Id);   // the term ended: alive, but off the bench
        Assert.Equal(next.Id, LadderSystem.JudgeOf(w, suit)?.Id);
        Assert.Equal(next.Name, Docket.Of(w, Offices, mine.Id).Single(e => e.Id == suit.Id).Judge);
        LadderSystem.Tick(w, Offices, Content.Policies);
        Assert.Equal(next.Id, suit.HolderId); Assert.NotEqual("", suit.Choice);
        Assert.Contains(w.History, h => h.Text.Contains(next.Name + ", praetor, takes up the suit") && h.Text.Contains(judge.Name + " no longer sits on the bench"));
        Assert.DoesNotContain(w.Judgments, x => x.Judge == judge.Name);
    }

    // ---------------- E3: one removed from office has no office's business ----------------

    [Fact]
    public void E3_one_put_out_of_office_is_sent_no_business_of_it_and_an_audit_says_what_it_did_not_look_into()
    {
        var (_, w, _, mine, _) = Start(); var kin = Person(w, mine, "kin"); Sit(w, kin, LadderSystem.Quaestor);
        var b = new OfficeBusiness { Id = "kin_accounts", RungId = LadderSystem.Quaestor, HolderId = kin.Id, Kind = LadderSystem.Accounts, Turn = w.Turn };
        w.OfficeWork.Add(b); Assert.Same(b, LadderSystem.BusinessOf(w, kin.Id));
        LadderSystem.Unseat(w, kin.Id);
        Assert.Null(LadderSystem.Seat(w, kin.Id)); Assert.Null(LadderSystem.BusinessOf(w, kin.Id)); Assert.DoesNotContain(b, w.OfficeWork);
        // convicted while sitting: the seat and the year's business go together
        var (_, w2, _, mine2, _, _, kin2, _) = Charged(); Sit(w2, kin2, LadderSystem.Quaestor);
        LadderSystem.Tick(w2, Offices, Content.Policies);
        Assert.Null(LadderSystem.Seat(w2, kin2.Id)); Assert.Null(LadderSystem.BusinessOf(w2, kin2.Id));
        Assert.DoesNotContain(w2.OfficeWork, x => x.HolderId == kin2.Id && x.Choice.Length == 0 && !x.Held);

        // the head reads the accounts in a year one of the house took money: the accounts are not called in order
        var (tc3, w3, me3, mine3, ctx3) = Start(); w3.Turn++;
        LadderSystem.Tick(w3, Offices, Content.Policies); var seat = LadderSystem.DutyOf(w3, me3.Id, LadderSystem.SeatKind);
        Assert.NotNull(seat);
        var thief = Person(w3, mine3, "kin_thief"); Sit(w3, thief, LadderSystem.Quaestor);
        w3.OfficeWork.Add(new OfficeBusiness { Id = "thief_accounts", RungId = LadderSystem.Quaestor, HolderId = thief.Id, Kind = LadderSystem.Accounts, Turn = seat.Turn, Choice = LadderSystem.Favour });
        foreach (var x in w3.OfficeWork.Where(x => x.Turn == seat.Turn)) x.Seen = true;
        Assert.True(tc3.Executor.TryExecute(new DutyCommand(me3.Id, LadderSystem.SeatKind, LadderSystem.Audit, Offices, Content.Policies), ctx3));
        Assert.DoesNotContain(w3.History, h => h.Turn == w3.Turn && h.Text.Contains("finds them in order"));
        Assert.Contains(w3.History, h => h.Text.Contains("does not look into the money " + thief.Name + " of the house took"));
    }

    // ---------------- E5: the election is told, and a seat that ends ----------------

    [Fact]
    public void E5_the_house_is_told_of_the_election_and_of_each_of_its_own_whose_term_ended()
    {
        var (tc, w, me, mine, _) = Start(); var kin = Person(w, mine, "kin"); Sit(w, kin, LadderSystem.Praetor); Sit(w, me, LadderSystem.Quaestor);
        int news = w.News.Count;
        LadderSystem.Hold(w, Offices, id => tc.Senate.Weight(w, id));
        var told = w.News.Skip(news).ToList();
        Assert.Contains(told, n => n.Text.StartsWith("The Reach has elected its magistrates:", StringComparison.Ordinal) || n.Text.StartsWith("The Reach has held its election", StringComparison.Ordinal));
        Assert.Null(LadderSystem.Seat(w, kin.Id)); Assert.Null(LadderSystem.Seat(w, me.Id));   // neither stood
        Assert.Contains(told, n => n.Text == "Test kin's term as praetor is over, and he sits no more." && n.Target == LadderSystem.CountGo);   // the news of a count is filed with the offices, not the courts (round 2, D-26)
        Assert.Contains(told, n => n.Text == "Your term as quaestor is over, and you sit no more.");
        Assert.All(told, n => Assert.DoesNotContain("1 seats", n.Text));
    }

    // ---------------- E6: a charge that lapses says why ----------------

    [Fact]
    public void E6_a_charge_that_lapses_tells_the_house_why()
    {
        var (_, w, _, _, _, _, kin, charge) = Charged(); w.Magistrates.Clear();
        LadderSystem.Tick(w, Offices, Content.Policies);
        Assert.Equal(LadderSystem.Lapsed, charge.Outcome);
        Assert.Contains(w.News, n => n.Text == $"The charge against {kin.Name} has lapsed and will not be heard: no praetor of a third house sits who could hear it.");
        var (_, w2, _, _, _, _, kin2, charge2) = Charged(); kin2.Alive = false;
        LadderSystem.Tick(w2, Offices, Content.Policies);
        Assert.Equal(LadderSystem.Lapsed, charge2.Outcome);
        Assert.Contains(w2.News, n => n.Text == $"The charge against {kin2.Name} has lapsed and will not be heard: {kin2.Name} is dead.");
    }

    // ---------------- E7: a duty's result counts what it moved ----------------

    [Fact]
    public void E7_what_a_drill_or_a_patrol_moves_is_counted_in_what_changed()
    {
        var (_, w, _, mine, _) = Start();
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        if (fleet == null) { fleet = new Fleet { Id = "test_fleet", Name = "Test Squadron", OwnerId = mine.Id, Strength = 2 }; w.Fleets[fleet.Id] = fleet; }
        string region = w.Galaxy!.ReachRegions.OrderBy(r => r.Id, StringComparer.Ordinal).First().Id; var rs = RegionSystem.StateOf(w, region);
        var before = Changes.Take(w, Content);
        Assert.Empty(Changes.Since(w, Content, before).Where(i => i.Kind.StartsWith("loyalty:") || i.Kind.StartsWith("lawlessness:")));
        fleet.Loyalty = Math.Min(100, fleet.Loyalty) - 3; rs.Lawlessness -= 2;
        var moved = Changes.Since(w, Content, before);
        var loyal = Assert.Single(moved, i => i.Kind == "loyalty:" + fleet.Id); Assert.Equal(-3, loyal.Amount); Assert.Contains("loyalty −3", loyal.Words);
        var lawless = Assert.Single(moved, i => i.Kind == "lawlessness:" + region); Assert.Equal(-2, lawless.Amount); Assert.True(lawless.Good); Assert.Contains("−2", lawless.Words);
    }

    // ---------------- E8: "close" means close ----------------

    [Theory]
    [InlineData(91, 50, false)]
    [InlineData(51, 50, true)]
    [InlineData(55, 50, true)]
    [InlineData(70, 50, false)]
    [InlineData(0, 0, false)]
    public void E8_a_count_is_narrow_only_within_a_tenth_of_the_votes_cast(int f, int a, bool narrow) => Assert.Equal(narrow, SenateSystem.Narrow(f, a));

    [Fact]
    public void E8_the_house_decides_a_motion_only_when_its_own_vote_turns_it()
    {
        var (tc, w, _, mine, _) = Start(); var third = Others(w, mine)[0]; int own = tc.Senate.Weight(w, mine.Id); Assert.True(own > 0);
        w.Motions.RemoveAll(x => x.Open);
        var m = new Motion { Id = "e8_levy", Kind = "levy", ProposerHouseId = third.Id, ProposedTurn = w.Turn - 1 }; w.Motions.Add(m);
        var others = w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != mine.Id).ToList();
        // every other house for it, and they outweigh the house: it carries whatever the house does
        foreach (var h in others) m.Votes[h.Id] = 1;
        if (others.Sum(h => tc.Senate.Weight(w, h.Id)) > own) Assert.False(tc.Senate.Decides(w, m, mine.Id));
        var card = CourtProjection.Build(tc, Content).Senate!.Docket.Single(c => c.Id == m.Id);
        Assert.Equal(SenateSystem.Narrow(card.ForWeight, card.AgainstWeight), card.Narrow);
        Assert.DoesNotContain("It is close", card.NearSays);
        // every other house aside: the house's vote is the count
        foreach (var h in others) m.Votes[h.Id] = 0;
        Assert.True(tc.Senate.Decides(w, m, mine.Id));
        card = CourtProjection.Build(tc, Content).Senate!.Docket.Single(c => c.Id == m.Id);
        Assert.True(card.Decides); Assert.Equal(card.Narrow ? "It is close: your vote may decide it." : "It is not close, but your house's weight could still turn it.", card.NearSays);
    }

    // ---------------- E9: a house that may move nothing is told before it writes ----------------

    [Fact]
    public void E9_a_house_with_a_motion_before_the_chamber_is_barred_from_moving_before_it_writes_one()
    {
        var (tc, w, _, mine, _) = Start(); w.Motions.RemoveAll(x => x.Open);
        Assert.Null(ProposeMotionCommand.Barred(w, mine)); Assert.Null(CourtProjection.Build(tc, Content).Senate!.MoveBarred);
        w.Motions.Add(new Motion { Id = "e9_own", Kind = "levy", ProposerHouseId = mine.Id, ProposedTurn = w.Turn });
        Assert.StartsWith("your house has a motion before the Senate already", ProposeMotionCommand.Barred(w, mine));
        Assert.StartsWith("your house has a motion before the Senate already: ", CourtProjection.Build(tc, Content).Senate!.MoveBarred);   // the motion named (round 2, C-08)
    }

    // ---------------- E10: one standing on every screen; no lean toward an enemy ----------------

    [Fact]
    public void E10_where_a_house_stands_is_its_row_in_the_list_and_a_house_at_war_leans_no_way_of_its_enemy()
    {
        var (_, w, _, mine, _) = Start(); var list = TheHouses.ByStanding(w, Content.Titles.RankOf);
        foreach (var h in list) Assert.Equal(list.IndexOf(h) + 1, TheHouses.Standing(w, h, Content.Titles.RankOf));
        Assert.Equal(list.Count, TheHouses.Count(w));
        // a client leans its patron's way, but not while the two are at war
        var client = Others(w, mine).First(h => h.PatronId.Length == 0); client.PatronId = mine.Id;
        Assert.True(OrderSystem.Sway(w, client, mine).lean > 0);
        w.Wars.Add(new War { HouseA = client.Id, HouseB = mine.Id, Since = w.Turn });
        var (lean, why) = OrderSystem.Sway(w, client, mine); Assert.Equal(0, lean); Assert.Empty(why);
    }

    // ---------------- E11: a province named, the right way round ----------------

    [Fact]
    public void E11_a_province_held_under_a_house_is_said_of_the_house_that_holds_it_and_named()
    {
        Assert.Equal("it holds the Diggings on Cinder Gate under you", SenateSystem.YouSay("holds the Diggings on Cinder Gate under it"));
        Assert.Equal("it holds a province under you", SenateSystem.YouSay("holds a province under it"));
        var (_, w, _, mine, _) = Start();
        var seat = w.HoldingsOf(mine.Id).First(h => h.IsPlanet); Assert.True(seat.Provinces.Count >= 2);
        var under = w.House(ProvinceSystem.HolderOf(seat, 1))!; Assert.NotEqual(mine.Id, under.Id);
        // the house that holds a province on the player's world holds it under the player, and not the other way about
        string says = ProvinceSystem.HeldUnderSays(w, under.Id, mine.Id); var held = w.ProvincesOf(under.Id).Where(x => x.h.OwnerId == mine.Id).ToList();
        Assert.Contains(held, x => says == $"holds {x.h.Provinces[x.i].Name} on {x.h.Name} under it");
        if (!w.ProvincesOf(mine.Id).Any(x => x.h.OwnerId == under.Id)) Assert.Equal(0, ProvinceSystem.LeanUnder(w, mine.Id, under.Id));
        // given back, they are held under nobody, whatever the list of who holds what read before
        foreach (var (h, i) in held) h.Provinces[i].HolderId = mine.Id;
        Assert.Equal(0, ProvinceSystem.LeanUnder(w, under.Id, mine.Id)); Assert.Equal("holds a province under it", ProvinceSystem.HeldUnderSays(w, under.Id, mine.Id));
    }

    // ---------------- E12: who lost to the house's nominee ----------------

    [Fact]
    public void E12_only_the_one_the_house_took_the_seat_from_is_said_to_have_lost_to_it()
    {
        var (_, w, _, mine, _) = Start(); var others = Others(w, mine);
        var ours = Person(w, mine, "e12_ours"); var near = Person(w, others[0], "e12_near"); var far = Person(w, others[1], "e12_far"); var won = Person(w, others[2], "e12_won");
        var tally = new Dictionary<string, int> { [won.Id] = 90, [ours.Id] = 60, [near.Id] = 55, [far.Id] = 10 };
        VoteMarks.LadderCounted(w, new[] { far, near, ours, won }, new[] { won, ours }, mine.Id, tally);
        Assert.Contains(VoteMarks.LostToYoursChar, near.Flags); Assert.DoesNotContain(VoteMarks.LostToYoursChar, far.Flags);
        Assert.DoesNotContain(VoteMarks.LostToYoursChar, won.Flags); Assert.DoesNotContain(VoteMarks.BeatYoursChar, won.Flags);
    }

    // ---------------- E13: no vacancy alert for a post already before the chamber ----------------

    [Fact]
    public void E13_a_vacant_office_whose_commission_is_before_the_chamber_is_not_alerted_as_one_to_move()
    {
        var (tc, w, _, mine, _) = Start(); w.Motions.RemoveAll(x => x.Open);
        var def = Offices.Defs.First(d => !d.Elected && OfficeSystem.Candidate(w, d, mine.Id) != null); w.WorldFlags.Add("office_vacant:" + def.Id);
        var m = CourtProjection.Build(tc, Content); Assert.True(m.Senate is { MayPropose: true, Embargoed: false, MoveBarred: null });
        Assert.NotNull(Alerts.OfficeToFill(w, Content, mine, m));
        var third = Others(w, mine)[0];
        w.Motions.Add(new Motion { Id = "e13_commission", Kind = "commission", ProposerHouseId = third.Id, TargetId = third.Id, OfficeId = def.Id, ProposedTurn = w.Turn });
        Assert.Null(Alerts.OfficeToFill(w, Content, mine, CourtProjection.Build(tc, Content)));
    }

    // ---------------- E14: a suit fits the two houses, and not the same one every year ----------------

    [Fact]
    public void E14_a_suit_is_over_a_matter_that_fits_the_two_houses_and_not_again_within_ten_years()
    {
        var (tc, w, me, mine, ctx, them, _) = Quarrel();
        // a house with no worlds has no boundary with anybody; nor is there salvage between houses that never fought
        var landless = Others(w, mine).FirstOrDefault(h => !w.HoldingsOf(h.Id).Any(x => x.IsPlanet));
        Assert.DoesNotContain("boundary", LadderSystem.Fitting(w, mine, new House { Id = "e14_landless", Name = "House Landless" }));
        // a debt fits only where one house owes the other (persona playtest round 1, H-21, which changed this line: it used to fit any two houses)
        Assert.Equal(new[] { "contract" }, LadderSystem.Fitting(w, mine, new House { Id = "e14_landless", Name = "House Landless" }));
        if (landless != null) { Assert.DoesNotContain("boundary", LadderSystem.Fitting(w, mine, landless)); Hate(w, landless, mine, -90); Assert.DoesNotContain(LadderSystem.Grounds(w, mine, landless), g => g.Matter == "boundary"); }
        foreach (var g in LadderSystem.Grounds(w, mine, them)) Assert.Contains(g.Matter, LadderSystem.Fitting(w, mine, them));
        // brought once: not again over that matter for ten years, and the refusal says until when
        var ground = LadderSystem.Grounds(w, mine, them)[0]; int brought = w.Turn;
        Assert.True(tc.Executor.TryExecute(new BringSuitCommand(me.Id, them.Id, ground.Matter, Offices), ctx));
        w.OfficeWork.RemoveAll(b => b.PlaintiffId == mine.Id); w.Turn += 2;
        Assert.False(LadderSystem.Fresh(w, mine.Id, them.Id, ground.Matter)); Assert.False(LadderSystem.Fresh(w, them.Id, mine.Id, ground.Matter));
        var no = new BringSuitCommand(me.Id, them.Id, ground.Matter, Offices).Refusal(ctx);
        if (LadderSystem.Grounds(w, mine, them).Any(g => g.Matter == ground.Matter)) Assert.Equal($"your house and {them.Name} went to law over {ground.Says} lately: not again before year {brought + LadderSystem.SuitYears}", no);
        Assert.DoesNotContain(ground.Matter, LadderSystem.OpenMatters(w, mine, them));
        w.Turn = brought + LadderSystem.SuitYears; Assert.True(LadderSystem.Fresh(w, mine.Id, them.Id, ground.Matter));

        // the bench, year on year: every suit it draws up is over a matter that fits, and the player's house is not sued over one twice in ten years
        var (_, w2, _, mine2, _, _, _) = Quarrel(); var seen = new Dictionary<string, OfficeBusiness>(); var last = new Dictionary<string, int>();
        for (int y = 0; y < 15; y++)
        {
            LadderSystem.Tick(w2, Offices, Content.Policies);
            foreach (var b in w2.OfficeWork.Where(b => b.Kind == LadderSystem.Case && b.HouseA.Length > 0 && !b.Held && !seen.ContainsKey(b.Id)).ToList())
            {
                seen[b.Id] = b;
                Assert.Contains(b.Matter, LadderSystem.Fitting(w2, w2.House(b.HouseA)!, w2.House(b.HouseB)!));
                if (b.HouseA != mine2.Id && b.HouseB != mine2.Id) continue;
                string key = string.Join("|", new[] { b.HouseA, b.HouseB }.OrderBy(x => x, StringComparer.Ordinal)) + ":" + b.Matter;
                if (last.TryGetValue(key, out int at)) Assert.True(b.Turn - at >= LadderSystem.SuitYears, $"{key} again after {b.Turn - at} years");
                last[key] = b.Turn;
            }
            w2.Turn++;
        }
        // the marks of suits long past are let go
        w2.Turn += LadderSystem.SuitYears + 1; LadderSystem.Tick(w2, Offices, Content.Policies);
        Assert.DoesNotContain(w2.WorldCounters.Keys, k => k.StartsWith("suit_cd:", StringComparison.Ordinal) && w2.WorldCounters[k] <= w2.Turn);
    }

    // ---------------- E15: a disgrace is not an office ----------------

    [Fact]
    public void E15_a_conviction_is_written_as_a_disgrace_and_costs_renown()
    {
        var (_, w, _, _, _, _, kin, charge) = Charged(); kin.CareerRank = 4;
        LadderSystem.Tick(w, Offices, Content.Policies);
        Assert.Equal(LadderSystem.Proved, charge.Outcome);
        var deed = Assert.Single(kin.Life!.Deeds, d => d.Text.StartsWith("Was convicted", StringComparison.Ordinal));
        Assert.Equal(LifeSystem.Disgrace, deed.Kind); Assert.DoesNotContain(kin.Life.Deeds, d => d.Kind == "office" && d.Text.Contains("convicted"));
        int with = LifeSystem.Renown(kin); kin.Life.Deeds.Remove(deed); Assert.True(with < LifeSystem.Renown(kin), $"the conviction left renown at {with}, against {LifeSystem.Renown(kin)} without it"); kin.Life.Deeds.Add(deed);
        // a charge admitted is one too
        var (tc2, w2, me2, _, _, _, kin2, charge2) = Charged();
        Assert.True(tc2.Executor.TryExecute(new ChargeCommand(me2.Id, ChargeCommand.Admit, charge2.Id, Offices), new CommandContext(w2, TestContent.Rng())));
        Assert.Contains(kin2.Life!.Deeds, d => d.Kind == LifeSystem.Disgrace && d.Text.StartsWith($"Admitted what {Pronoun.He(kin2)} did", StringComparison.Ordinal));
    }
}
