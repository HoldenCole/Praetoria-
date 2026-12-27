using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The playtest of 2026-12, brief C (the Senate ladder, the courts, agents and the war's bookkeeping): each rule changed has a test
/// here, or beside its fellows (DocketTests, YearMomentsTests, TriumphAtTheGateTests), that fails without it.</summary>
public class PlaytestPoliticsWarTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static string Src(string file) => File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", file));

    private static (TurnController tc, World w, Character me, House mine) Start(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!);
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && !w.AtWar(mine.Id, h.Id)
            && RegionSystem.CapitalHolder(w)?.Id != h.Id).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, params string[] natures)
    {
        if (h.HeadId.Length == 0 && Economy.HeadOf(w, h) is { } leads) h.HeadId = leads.Id;
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 40, Sex = "male", CareerTrack = "law", CareerRank = 2 }; foreach (var n in natures) c.NatureTraits.Add(n);
        w.Characters[id] = c; h.Members.Add(id); return c;
    }

    // ---------------- I11: "Dorn may stand for praetor", and nothing said he had been quaestor ----------------

    [Fact]
    public void One_who_may_stand_for_a_higher_rung_is_said_to_have_held_the_rung_below_it_and_whether_before_the_story_began()
    {
        var (_, w, me, mine) = Start(); var offices = Content.Offices; var praetor = offices.Rung(LadderSystem.Praetor)!; w.Counts.Clear();
        var dorn = Person(w, mine, "dorn"); dorn.Cursus.Add(LadderSystem.Quaestor);   // as LadderSystem.Seed gives one who opens the saga at 28 or more
        Assert.Equal("was quaestor before your story began", ElectionWatches.HeldBefore(w, offices, dorn, praetor));
        w.Counts.Add(new CountRecord { Turn = w.Turn, RungId = LadderSystem.Quaestor, Rung = "Quaestor", CharacterId = dorn.Id, Name = dorn.Name, HouseId = mine.Id, Votes = 30, Won = true });
        Assert.Equal("has been quaestor", ElectionWatches.HeldBefore(w, offices, dorn, praetor));
        if (!me.Cursus.Contains(LadderSystem.Quaestor)) me.Cursus.Add(LadderSystem.Quaestor);
        Assert.Equal("were quaestor before your story began", ElectionWatches.HeldBefore(w, offices, me, praetor));
        // the first rung asks none, and one who never held the rung below has nothing said of it
        Assert.Equal("", ElectionWatches.HeldBefore(w, offices, dorn, offices.Rung(LadderSystem.Quaestor)!));
        Assert.Equal("", ElectionWatches.HeldBefore(w, offices, Person(w, mine, "fresh"), praetor));
    }

    // ---------------- D1: the accident, "100 in 100 that it is traced" ----------------

    [Fact]
    public void An_accident_a_house_with_cause_lays_at_your_door_says_so_and_why_not_a_hundred_in_a_hundred()
    {
        var (_, w, me, mine) = Start(); var them = Others(w, mine)[0]; var t = Person(w, them, "mark");
        w.Relationship(Economy.HeadOf(w, them)!.Id, me.Id).Disposition = -100;
        Assert.Equal(100, AssassinateCommand.TracedIn100(w, me, t));
        string says = AssassinateCommand.OddsSays(w, me, t);
        Assert.Equal($"{SchemeSystem.In100(AssassinateCommand.DoneIn100(w, me, t))} that it is done, and it is traced to you whether it is done or not: {them.Name} has cause (its head thinks ill enough of you to look to you first)", says);
        Assert.DoesNotContain("100 in 100 that it is traced", says);
        w.Wars.Add(new War { HouseA = mine.Id, HouseB = them.Id, Since = w.Turn });
        if (!FeudSystem.Between(w, them.Id, mine.Id)) Assert.EndsWith("has cause (the houses are at war)", AssassinateCommand.OddsSays(w, me, t));
    }

    // ---------------- I16: one frigate scored 2, and a whole navy 2 ----------------

    [Fact]
    public void A_battle_scores_by_what_the_beaten_side_lost_and_every_screen_says_the_one_rule()
    {
        Assert.Equal(1, WarLedger.BattlePoints(drewOff: false, loserLost: 0));
        Assert.Equal(2, WarLedger.BattlePoints(false, 1));                                 // one frigate sunk
        Assert.Equal(WarLedger.BattleMost, WarLedger.BattlePoints(false, 9));              // a navy destroyed
        Assert.True(WarLedger.BattlePoints(false, 6) > WarLedger.BattlePoints(false, 1));
        Assert.Equal(WarLedger.DrawnOff, WarLedger.BattlePoints(true, 0));
        Assert.Equal("a battle won is 1, and 1 more for each hull the beaten side lost, to 4; drawn off from, 1; a world taken, 3, and 1 more if it is a key on the Great Road", WarLedger.ScoreRule);
        Assert.Equal((4, 1, 3), (WarLedger.BattleMost, WarLedger.DrawnOff, WarLedger.WorldTaken));
        foreach (var f in new[] { "WarPage.razor", "PeaceTerms.razor", "MilitaryScreen.razor" }) Assert.Contains("WarLedger.ScoreRule", Src(f));
        Assert.Contains("WarLedger.BattlePoints(drewOff", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "FleetSystem.Rounds.cs")));
    }

    // ---------------- W6: "The round went your way ... Neither had the edge", and the fallen admiral named after the command passed ----------------

    [Fact]
    public void A_round_with_no_edge_says_what_decided_it_and_the_window_names_who_commands_now()
    {
        string same = BattleProse.EdgeSays(BattleTactics.Line, BattleTactics.Line, 0);
        Assert.StartsWith("Both played ", same); Assert.EndsWith("neither card beat the other: the round went by the dice and the weight of fire.", same);
        Assert.StartsWith("Neither card beat the other: ", BattleProse.EdgeSays(BattleTactics.Line, BattleTactics.Press, 0));
        Assert.StartsWith("The edge was yours: ", BattleProse.EdgeSays(BattleTactics.Line, BattleTactics.Press, 1));
        Assert.StartsWith("The edge was theirs: ", BattleProse.EdgeSays(BattleTactics.Line, BattleTactics.Press, -1));
        string window = Src("BattleWindow.razor");
        Assert.Contains("BattleProse.EdgeSays", window); Assert.DoesNotContain("Neither had the edge", window); Assert.Contains("LeadsNowId", window);

        var side = new BattleSide { CommanderId = "juno" }; Assert.Equal("juno", side.LeadsNowId);
        side.FallenId = "juno"; side.NowId = "tiberius"; Assert.Equal("tiberius", side.LeadsNowId);
        side.NowId = ""; Assert.Equal("", side.LeadsNowId);   // the captains fight on without a commander

        var rec = new BattleRecord { AttackerId = "a", DefenderId = "d", AttackerCommanderId = "x" };
        Assert.Equal("x", rec.CommanderOf("a")); Assert.Equal("", rec.CommanderOf("d")); Assert.Equal("", rec.CommanderOf("z"));
    }

    // ---------------- W2: "+2 House Oriel" and "would follow you (regard −40 of 25)" ----------------

    [Fact]
    public void A_house_whose_head_thinks_ill_of_you_does_not_follow_you_out_for_what_it_owes_and_the_sway_says_its_head()
    {
        var (_, w, me, mine) = Start(); var o = Others(w, mine); var other = o.First(h => h.PatronId != mine.Id);
        var oh = Economy.HeadOf(w, other)!;
        other.PatronId = ""; other.Debt = 10; other.LenderId = mine.Id;   // in its debt: what it owes leans it your way
        Assert.True(OrderSystem.Sway(w, other, mine).lean >= 2);
        w.Relationship(oh.Id, me.Id).Disposition = -40;
        Assert.True(PolitySystem.Regard(w, other, mine) < 0);
        Assert.False(PolitySystem.Joins(w, other, mine)); Assert.Null(PolitySystem.JoinsWhy(w, other, mine));
        var (lean, why) = OrderSystem.Sway(w, other, mine);
        Assert.Equal($"{other.Name}: +{lean} ({string.Join(", ", why)}), though its head thinks {Counted.Figure(PolitySystem.Regard(w, other, mine))} of you", OrderSystem.SwaySays(w, other, mine, lean, why));
        // a head who does not think ill of you follows for what the house owes, and says so
        w.Relationship(oh.Id, me.Id).Disposition = 5;
        if (PolitySystem.Regard(w, other, mine) is >= 0 and < PolitySystem.JoinRegard)
        {
            Assert.True(PolitySystem.Joins(w, other, mine));
            Assert.Equal($"it depends on your house ({string.Join(", ", why)}), and its head thinks {Counted.Figure(PolitySystem.Regard(w, other, mine))} of you", PolitySystem.JoinsWhy(w, other, mine));
            Assert.DoesNotContain("though its head", OrderSystem.SwaySays(w, other, mine, lean, why));
        }
        string panel = Src("BreakawayPanel.razor"); Assert.Contains("PolitySystem.JoinsWhy", panel);
        Assert.Contains("OrderSystem.SwaySays", Src("OrdersPanel.razor"));
    }

    // ---------------- D5 and C5: every scheme "10 years", the same odds whoever the target, and the card silent ----------------

    [Fact]
    public void A_scheme_goes_by_who_its_target_is_and_its_kind_and_the_menu_says_the_years_to_its_end()
    {
        var (_, w, me, mine) = Start(); var them = Others(w, mine)[0];
        me.Skills["intrigue"] = 3; me.AptitudeTraits.Remove("Schemer");
        var sharp = Person(w, them, "sharp"); sharp.Skills["intrigue"] = 8; sharp.AptitudeTraits.Add("Paranoid");
        var dull = Person(w, them, "dull"); dull.Skills["intrigue"] = 0;
        Assert.Equal(8 / 2 + 2, SchemeSystem.Wary(sharp)); Assert.Equal(0, SchemeSystem.Wary(dull));
        Assert.True(SchemeSystem.Pace(w, me, sharp) < SchemeSystem.Pace(w, me, dull));
        Assert.True(SchemeSystem.Works(w, SchemeSystem.Steal, me, sharp) < SchemeSystem.Works(w, SchemeSystem.Steal, me, dull));
        // the kind: a spy is placed quicker than a friendship is made
        Assert.True(SchemeSystem.Pace(w, me, dull, SchemeSystem.Spy) > SchemeSystem.Pace(w, me, dull, SchemeSystem.Befriend));
        Assert.True(SchemeSystem.YearsTo(w, SchemeSystem.Spy, me, dull) <= SchemeSystem.YearsTo(w, SchemeSystem.Befriend, me, dull));
        // what the target is like: a story sticks less to one who speaks well; the ruthless have more to find than the honourable
        var speaker = Person(w, them, "speaker"); speaker.Skills["oratory"] = 8;
        Assert.True(SchemeSystem.Works(w, SchemeSystem.Discredit, me, speaker) < SchemeSystem.Works(w, SchemeSystem.Discredit, me, dull));
        var hard = Person(w, them, "hard", "Ruthless"); var good = Person(w, them, "good", "Honorable");
        Assert.True(SchemeSystem.Works(w, SchemeSystem.Secret, me, hard) > SchemeSystem.Works(w, SchemeSystem.Secret, me, good));
        // the years in the menu are the years to its end, not the years its news is known
        string note = SchemeSystem.NoteOf(w, SchemeSystem.Spy, me, dull);
        Assert.Contains($"{Counted.Years(SchemeSystem.YearsTo(w, SchemeSystem.Spy, me, dull))} to its end · ", note);
        // the card says when your agents are at work on someone
        Assert.Contains("data-scheme-note", Src("ProfileCard.razor")); Assert.Contains("A person's card says when your agents are at work on them", SchemeSystem.AgentsDo);
    }

    // ---------------- C3: a greyed "Declare war" offered while at war ----------------

    [Fact]
    public void A_system_of_a_house_you_are_at_war_with_says_so_and_where_its_taking_stands_and_offers_no_declaration()
    {
        var (_, w, _, mine) = Start(); var them = Others(w, mine)[0];
        var world = w.HoldingsOf(them.Id).First(h => h.IsPlanet && h.SystemId.Length > 0);
        foreach (var f in w.Fleets.Values.Where(f => f.SystemId == world.SystemId)) f.SystemId = "elsewhere";
        w.Sieges.Remove(world.Id);
        Assert.Equal("No fleet of yours is there.", FleetSystem.SiegeNow(w, world, mine.Id));
        string map = Src("GalaxyMap.razor");
        Assert.Contains("data-at-war-here", map); Assert.Contains("FleetSystem.SiegeNow(w, x, playerHouse)", map);
        Assert.Contains("@if (!atWar) { <Plate Label=\"@($\"Declare war on {owner.Name}\")\"", map);
        Assert.DoesNotContain("Already at war, or no influence", map);   // a greyed plate says its own refusal
    }

    // ---------------- C1: the box that moves a motion repeated the forecast ----------------

    [Fact]
    public void The_box_that_moves_a_motion_says_its_cost_of_what_you_have_and_not_the_forecast_again()
    {
        Assert.Equal("It costs 3 of your 7 influence, spent as it is moved, and leaves you 4. The vote is at the end of next year, year 12.", SenateSystem.MoveCostSays(3, 7, 12));
        string screen = Src("SenateScreen.razor");
        Assert.Contains("SenateSystem.MoveCostSays(pr.Influence", screen);
        Assert.DoesNotContain("spent as it is moved. \" + (f.Length > 0 ? f", screen);
    }

    // ================ the newcomer's and the family player's findings (the playtest of 2026-12) ================

    // ---------------- newcomer I27: the count landed far from the forecast the player last saw, and nothing said why ----------------

    [Fact]
    public void A_count_far_from_where_it_stood_as_the_session_opened_says_why_in_the_year_its_forecast_was_opened_too()
    {
        var (_, w, _, _) = Start(); var m = new Motion { Id = "m_test", Kind = "levy", ProposedTurn = w.Turn - 1, OpenTurn = w.Turn, ForecastFor = 72, ForecastAgainst = 101, Chair = 1 };
        // the chair spoke after the forecast the player saw: the count is told against it, though the year's own forecast was opened this year
        string said = SenateSystem.SessionMoved(w, m, 78, 74, purseOut: false);
        Assert.StartsWith("it had stood at 72 to 101: ", said); Assert.Contains("spoke for it from the chair", said);
        Assert.Equal("", SenateSystem.SessionMoved(w, m, 74, 99, purseOut: false));   // near it: nothing to say
    }

    // ---------------- dynast B8: the debtor sued its creditor over its own debt, and won ----------------

    [Fact]
    public void A_debt_is_sued_over_by_the_house_it_is_owed_to_and_the_law_leans_the_lenders_way()
    {
        var (_, w, me, mine) = Start(); var them = Others(w, mine)[0]; var head = Economy.HeadOf(w, them)!;
        w.Relationship(me.Id, head.Id).Disposition = -60; w.Relationship(head.Id, me.Id).Disposition = -60;
        w.HouseLoans.Add(new HouseLoan { LenderId = mine.Id, BorrowerId = them.Id, Lent = 1500, Owed = 1600, Since = 1 });
        Assert.Equal(mine.Id, LadderSystem.CreditorOf(w, mine, them)); Assert.Equal(mine.Id, LadderSystem.CreditorOf(w, them, mine));
        var debt = Assert.Single(LadderSystem.Grounds(w, mine, them), g => g.Matter == "debt"); Assert.Equal(mine.Id, debt.RightId);
        // the house that owes it has no suit over it, as a ground or as the standing quarrel
        Assert.DoesNotContain(LadderSystem.Grounds(w, them, mine), g => g.Matter == "debt");
        Assert.Null(LadderSystem.CreditorOf(w, them, Others(w, mine)[1]));
    }

    // ---------------- dynast I22 and W26: one count dated two ways; "what he did as praetor" before he sat ----------------

    [Fact]
    public void Votes_bought_are_dated_by_the_count_they_were_bought_for_and_said_as_a_candidates()
    {
        var offices = Content.Offices; int every = offices.LadderEvery;
        Assert.Equal(2 * every, LadderSystem.CountYearOf(offices, 2 * every - 1));   // the house that paid the year before the count
        Assert.Equal(2 * every, LadderSystem.CountYearOf(offices, 2 * every));       // and the one that paid in the count's own year
        Assert.Equal(3 * every, LadderSystem.CountYearOf(offices, 2 * every + 1));
        var (_, w, _, mine) = Start();
        var d = new OfficeDeed { Id = "deed_t", CharacterId = "x", HouseId = mine.Id, RungId = LadderSystem.Praetor, Turn = 2 * every - 1, What = LadderSystem.BoughtElection };
        Assert.Equal($"bought votes to be made praetor at the count of year {2 * every}", LadderSystem.DeedSays(w, offices, d));
        Assert.Contains("BoughtElection ? \"a candidate for \" : \"\"", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "LadderSystem.Courts.cs")));   // put out "as a candidate for praetor", W26
    }

    // ---------------- dynast W31: "Sef Ashkar of House Ashkar −4" ----------------

    [Fact]
    public void No_candidate_is_counted_fewer_votes_than_none()
    {
        var (_, w, _, mine) = Start(); var offices = Content.Offices; var rung = offices.Rung(LadderSystem.Praetor)!;
        var c = Person(w, mine, "tainted"); c.CareerRank = 0; w.WorldCounters[LadderSystem.ScandalKey(mine.Id)] = w.Turn; w.WorldCounters[LadderSystem.BarredKey(c.Id)] = w.Turn + 5;
        Assert.True(LadderSystem.Merit(c) + LadderSystem.TrustVotes(w, c, rung.Id) < 0);
        Assert.Equal(0, LadderSystem.Tally(w, offices, rung, new List<Character> { c }, _ => 0)[c.Id]);
    }

    // ---------------- dynast W28 and I25: another house's war told as "your war"; a life with "no wars" ----------------

    [Fact]
    public void The_house_s_own_war_is_one_it_is_a_party_to_and_the_levy_names_whom_it_sails_against()
    {
        var (_, w, me, mine) = Start(); var o = Others(w, mine);
        Assert.False(FleetSystem.OwnWar(w, mine.Id)); FleetSystem.RefreshWarFlags(w); Assert.DoesNotContain(FleetSystem.OwnWarFlag, w.WorldFlags);
        w.Wars.Add(new War { HouseA = mine.Id, HouseB = o[0].Id, Since = w.Turn });
        Assert.True(FleetSystem.OwnWar(w, mine.Id)); FleetSystem.RefreshWarFlags(w); Assert.Contains(FleetSystem.OwnWarFlag, w.WorldFlags);
        Assert.Contains("\"flag\": \"at_war_own\"", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "events", "offices.json")));   // the Admiral's temptation: the house's own war
        Assert.Equal($"{o[0].Name} and {o[1].Name}", ProvinceSystem.WarWith(w, new List<string> { o[0].Id, o[1].Id }));
        Assert.Equal($"{o[0].Name}, {o[1].Name} and 2 others", ProvinceSystem.WarWith(w, new List<string> { o[0].Id, o[1].Id, o[2].Id, o[3].Id }));
        Assert.Equal("the Reach's war with the Vashti Khanates, still being fought (from XVIII)", LifePage.BeyondSays(w, new BeyondWar { NationId = "vashti", Name = "The Vashti Khanates", Since = 18 }));
        Assert.Equal("a war of the house's own with the Vashti Khanates, won (XVIII to XX)", LifePage.BeyondSays(w, new BeyondWar { NationId = "vashti", Name = "The Vashti Khanates", Since = 18, Ended = 20, WarOf = mine.Id, ScoreReach = 5, ScoreNation = 1 }));
    }

    // ---------------- dynast I21: the canvass buttons said what a motion would do, not the law in force ----------------

    [Fact]
    public void The_canvass_law_in_force_is_said_as_it_stands()
    {
        var (_, w, _, _) = Start();
        Assert.Equal(0, SenateActs.Canvass(w));
        Assert.Equal("The custom stands on canvassing: a lavish canvass is written on the record as votes bought, and a handsome or modest one is not.", SenateActs.CanvassNowSays(w));
        Assert.Contains("SenateActs.CanvassNowSays(w)", Src("LadderPanel.razor"));
    }

    // ---------------- dynast D13: a crisis broke out and nothing told the house ----------------

    [Fact]
    public void A_crisis_that_broke_out_in_the_year_is_in_its_brief_with_who_set_it_going()
    {
        var (tc, w, me, mine) = Start(); var def = Content.Crises.First(d => d.Id == "coalition_war"); var author = Economy.HeadOf(w, Others(w, mine)[0])!;
        w.Crises[def.Id] = new ActiveCrisis { Id = def.Id, Severity = 1, TurnStarted = w.Turn - 1, AuthorId = author.Id };
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Text.Contains("broke out"));
        Assert.Equal($"The Coalition Against the House broke out, set going by {author.Name}: what it does and what would end it are under Crises, in the Senate's offices.", line.Text);
        w.Crises[def.Id].TurnStarted = w.Turn - 3; Assert.DoesNotContain(YearInBrief.For(w, Content), l => l.Text.Contains("broke out"));   // told once, in its year
    }

    // ---------------- dynast B9: a suit named for one praetor heard by the praetor-elect ----------------

    [Fact]
    public void The_count_of_the_magistrates_hears_what_is_due_before_it_replaces_the_praetors()
    {
        string src = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "LadderSystem.cs"));
        int hold = src.IndexOf("public static void Hold(World w, OfficeCatalog offices", StringComparison.Ordinal), hear = src.IndexOf("HearHeld(w, offices); HearCharges(w, offices);", hold, StringComparison.Ordinal), clear = src.IndexOf("w.Magistrates.Clear();", hold, StringComparison.Ordinal);
        Assert.True(hold > 0 && hear > hold && hear < clear);
    }

    // ---------------- newcomer W24: a repeal vetoed while it was failing 40 to 137 ----------------

    [Fact]
    public void A_consul_strikes_only_what_would_carry_never_a_motion_already_failing()
    {
        bool Vetoed(int side)
        {
            var (tc, w, _, mine) = Start(); w.Turn = 10; ElectionSystem.Hold(w, Content.Offices, id => tc.Senate.Weight(w, id));
            var seat = Content.Offices.Defs.Where(d => d.Veto && OfficeSystem.Holding(w, d.Id) is { } hd && hd.HouseId != mine.Id).Select(d => OfficeSystem.Holding(w, d.Id)!).First();
            var m = tc.Senate.Add(w, mine.Id, "censure", seat.HouseId); w.Turn++;
            foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != seat.HouseId)) m.Votes[h.Id] = side;
            ElectionSystem.RivalVetoes(w, Content.Offices, tc.Senate); return m.Vetoed;
        }
        Assert.True(Vetoed(1)); Assert.False(Vetoed(-1));
    }

    // ---------------- newcomer W15: "Talia Marren, praetor, lets Octavia Marrow go", a ruling made for the player ----------------

    [Fact]
    public void The_players_own_head_is_never_the_praetor_a_charge_between_other_houses_goes_to()
    {
        var (_, w, me, mine) = Start(); var o = Others(w, mine); w.Magistrates.RemoveAll(m => m.OfficeId == LadderSystem.Praetor);
        w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = mine.Id, CharacterId = me.Id, SinceTurn = 1 });
        var accused = Person(w, o[0], "accused"); var d = new OfficeDeed { Id = "deed_w15", CharacterId = accused.Id, HouseId = o[0].Id, RungId = LadderSystem.Aedile, Turn = w.Turn, What = LadderSystem.TookAccounts };
        Assert.Null(LadderSystem.Court(w, d, o[1].Id));
        var other = Person(w, o[2], "other_praetor"); w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = o[2].Id, CharacterId = other.Id, SinceTurn = 2 });
        Assert.Equal(other.Id, LadderSystem.Court(w, d, o[1].Id)?.Id);
    }

    // ---------------- newcomer W30: "Greer Marren commands away from the capital", a steward never given a fleet ----------------

    [Fact]
    public void The_officer_of_a_levy_is_not_held_to_command_away_from_the_capital()
    {
        var (_, w, _, mine) = Start(); var o = Others(w, mine); var officer = Person(w, o[0], "levy_officer");
        string far = w.Galaxy!.Systems.Keys.OrderBy(k => k, StringComparer.Ordinal).First(id => id != w.Galaxy.Capital);
        var levy = new Fleet { Id = "levy_t", Name = "The Test Levy", OwnerId = mine.Id, LevyOf = o[0].Id, AdmiralId = officer.Id, SystemId = far, HomeSystemId = far, Strength = 2 };
        w.Fleets[levy.Id] = levy; Assert.Null(TriumphSystem.AwayCommand(w, officer));
        levy.LevyOf = ""; Assert.Equal(levy.Id, TriumphSystem.AwayCommand(w, officer)?.Id);   // a fleet of the house's own, away, is
    }

    // ---------------- newcomer I28: an election year with no count, and no reason given ----------------

    [Fact]
    public void A_count_not_held_under_emergency_powers_is_said_in_its_year()
    {
        var (tc, w, me, mine) = Start(); w.Turn = ElectionSystem.Every;   // a year both counts fall due
        var holder = Economy.HeadOf(w, Others(w, mine)[0])!; w.Emergency = new EmergencyPowers { HolderId = holder.Id, HouseId = holder.HouseId, Since = w.Turn - 1, Until = w.Turn + 5 };
        tc.Senate.Tick(w);
        var said = w.NewsNow().Select(n => n.Text).ToList();
        Assert.Contains(said, t => t.StartsWith("No magistrates are elected this year: no election is held while") && t.Contains(holder.Name));
        Assert.Contains(said, t => t.StartsWith("No consuls are elected this year"));
    }

    // ---------------- veteran B8 and W31: a charge admitted and paid for came back in the same words, and was tried ----------------

    [Fact]
    public void A_wrong_the_record_holds_twice_in_the_same_words_is_answered_once()
    {
        var (_, w, me, mine) = Start(); var offices = Content.Offices; var other = Others(w, mine)[0]; var judge = Person(w, mine, "ysolde");
        OfficeDeed Deed(string id, int turn) => new() { Id = id, CharacterId = judge.Id, HouseId = mine.Id, RungId = LadderSystem.Praetor, Turn = turn, What = LadderSystem.BentRuling, AgainstId = other.Id };
        var a = Deed("deed_b8a", 16); var b = Deed("deed_b8b", 16); var c = Deed("deed_b8c", 17); w.OfficeRecord.AddRange(new[] { a, b, c });
        Assert.Equal(LadderSystem.DeedSays(w, offices, a), LadderSystem.DeedSays(w, offices, b));   // two rulings of one year against one house: the same words
        Indictment Charge(OfficeDeed d) => new() { Id = "charge_" + d.Id, DeedId = d.Id, AccuserId = other.Id, AccusedId = judge.Id, HouseId = mine.Id, Turn = w.Turn, HearTurn = w.Turn + 1 };
        var first = Charge(a); var twin = Charge(b); var later = Charge(c); w.Indictments.AddRange(new[] { first, twin, later });
        mine.Treasury.Credits = 10 * LadderSystem.FineCredits; w.News.Clear();
        LadderSystem.Admit(w, offices, me, first);
        Assert.Equal(LadderSystem.Admitted, first.Outcome);
        Assert.True(b.Answered); Assert.Equal(LadderSystem.Lapsed, twin.Outcome);   // answered with it, and the house told why
        Assert.False(c.Answered); Assert.Equal("", later.Outcome);                    // a wrong of another year is its own
        Assert.Contains(w.NewsNow(), n => n.Text == $"The charge against {judge.Name} has lapsed and will not be heard: what was done has been answered for already.");
        // a charge heard answers its twins the same way
        Assert.Contains("d.Answered = true; AnswerTwins(w, offices, d);", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "LadderSystem.Courts.cs")));
    }

    // ---------------- veteran D6/D12, politician D8/C7/I6/I23/I5, veteran B7: the courts' odds ----------------

    private static OfficeBusiness Suit(World w, House mine, House them, int weight, bool rightIsMine, int stake = 10) =>
        new() { Id = "case_pt_" + weight + rightIsMine + stake, RungId = LadderSystem.Praetor, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = them.Id, HouseB = mine.Id,
            RightId = rightIsMine ? mine.Id : them.Id, Matter = "contract", Weight = weight, Stake = stake, Held = true, PlaintiffId = them.Id };

    [Fact]
    public void Pleading_better_than_the_other_side_moves_the_reading_of_the_law_before_an_upright_praetor()
    {
        var (_, w, _, mine) = Start(); var them = Others(w, mine)[0]; var judge = Person(w, Others(w, mine)[1], "upright_judge", "Honorable");
        var b = Suit(w, mine, them, LadderSystem.Plain, rightIsMine: false); int theirs = LadderSystem.Craft(LadderSystem.Advocate(w, them.Id));
        Assert.Equal(10, LadderSystem.SuitOdds(w, b, mine.Id, judge).chance);   // nobody pleads: plain law against the house is read its way one time in ten
        Assert.Equal(LadderSystem.ReadOtherWay(b), LadderSystem.ReadOtherWay(w, b, mine.Id));
        b.Hired = theirs + 2;   // the house's side pleads two better than theirs: ten in a hundred its way
        Assert.Equal(2 * LadderSystem.PleadStep, LadderSystem.PleadShift(w, b, mine.Id));
        var (odds, why) = LadderSystem.SuitOdds(w, b, mine.Id, judge);
        Assert.Equal(10 + 2 * LadderSystem.PleadStep, odds); Assert.Contains($"your side pleads {theirs + 2} against {theirs}, which moves it {2 * LadderSystem.PleadStep} in 100 your way", why);
        b.Hired = theirs + 40; Assert.Equal(10 + LadderSystem.PleadMost, LadderSystem.SuitOdds(w, b, mine.Id, judge).chance);   // to the most it moves
        var with = Suit(w, mine, them, LadderSystem.Plain, rightIsMine: true); with.Hired = theirs + 40;
        Assert.Equal(LadderSystem.ReadMost, LadderSystem.SuitOdds(w, with, mine.Id, judge).chance);                         // never past 95: still a gamble
        if (theirs > 1) { b.Hired = theirs - 1; Assert.Equal(0, LadderSystem.PleadShift(w, b, mine.Id)); }                 // pleading worse moves nothing
        // what an advocate would do is said before it is paid for (politician C7)
        b.Hired = 0; int now = LadderSystem.SuitOdds(w, b, mine.Id).chance, hired = LadderSystem.SuitOddsWith(w, b, mine.Id, LadderSystem.Hire);
        Assert.Equal(0, b.Hired); Assert.Equal(now == hired ? $" It would not move the odds: {SchemeSystem.In100(now)} that it goes your way." : $" With it, {SchemeSystem.In100(hired)} that it goes your way, where it is {now} now.", LadderSystem.WithSays(now, hired, "that it goes your way"));
    }

    [Fact]
    public void Terms_are_said_as_about_half_where_the_hundreds_do_not_halve_and_doubtful_law_is_said_as_terms()
    {
        var (_, w, _, mine) = Start(); var them = Others(w, mine)[0];
        var odd = Suit(w, mine, them, LadderSystem.Arguable, rightIsMine: false, stake: 15);
        Assert.Contains("700 credits now and the suit is withdrawn: about half of the 1,500 credits a ruling on the law would cost", LadderSystem.TermsSays(w, odd, mine.Id));   // I23
        var doubtful = Suit(w, mine, them, LadderSystem.Doubtful, rightIsMine: true, stake: 5);
        Assert.Equal($"A praetor who goes by it gives neither house the whole, and splits it: {them.Name} pays you 200 credits, about half of the 500 credits.", LadderSystem.RuledSays(w, doubtful, mine.Id));   // I6
    }

    [Fact]
    public void A_praetor_for_sale_takes_no_gift_the_players_house_did_not_offer()
    {
        var (_, w, _, mine) = Start(); var them = Others(w, mine)[0]; var judge = Person(w, Others(w, mine)[1], "grasping_judge", "Ruthless");
        var b = Suit(w, mine, them, LadderSystem.Arguable, rightIsMine: true);
        mine.Treasury.Coin = 0; them.Treasury.Coin = 0; mine.Treasury.Credits = 500; them.Treasury.Credits = 100;   // your house the richer: no gift is offered, and the praetor goes by the law
        Assert.Null(LadderSystem.Giver(w, b));
        var (odds, why) = LadderSystem.SuitOdds(w, b, mine.Id, judge);
        Assert.Equal(LadderSystem.ReadChance(b), odds); Assert.Contains("takes no gift your house has not offered", why); Assert.Contains("50,000 credits against 10,000", why);
        mine.Treasury.Credits = 100; them.Treasury.Credits = 500;   // theirs the richer: its gift, one time in two
        Assert.Equal(them.Id, LadderSystem.Giver(w, b)); Assert.Equal(LadderSystem.ReadChance(b) / 2, LadderSystem.SuitOdds(w, b, mine.Id, judge).chance);
        Assert.Contains("if (choice == Gift && Giver(w, b) == null)", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "LadderSystem.Suits.cs")));   // the hearing goes the same way (B7)
    }

    [Fact]
    public void A_rivals_suit_waits_out_the_houses_rest_from_the_courts()
    {
        var src = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "Opposition.cs"));
        Assert.Contains("if (!LadderSystem.Rested(w, target.Id)) return null;", src);   // politician I18 and D8
        var (_, w, _, mine) = Start(); Assert.True(LadderSystem.Rested(w, mine.Id));
    }

    // ---------------- politician I17: the rank lost with the last world, and no warning ----------------

    [Fact]
    public void The_last_world_under_siege_says_the_rank_goes_with_it()
    {
        var (_, w, _, mine) = Start(); var worlds = w.HoldingsOf(mine.Id).ToList(); Assert.NotEmpty(worlds);
        foreach (var h in worlds.Skip(1)) h.OwnerId = "nobody"; w.HoldingsChanged(); var last = worlds[0];
        if (Praetoria.Core.Progression.Title.RankOf(mine.Title) == 0) mine.Title = Praetoria.Core.Progression.Title.Knight;
        Assert.Equal($". It is the last world your house holds: if it falls, the rank of {Content.Titles.NameOf(mine.Title, w.Era)} goes with it", Alerts.LastWorldSays(w, Content, last));
        worlds[1 % worlds.Count].OwnerId = mine.Id; w.HoldingsChanged();
        if (worlds.Count > 1) Assert.Equal("", Alerts.LastWorldSays(w, Content, last));   // not the last: nothing more is said
        Assert.Contains("\"The house holds no world\"", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Presentation", "YearMoments.cs")));
    }

    // ---------------- politician W11: a charter paid through a war ----------------

    [Fact]
    public void No_charter_is_paid_between_two_houses_at_war()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_new_man"), 1UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var eco = tc.Economy!; var house = w.House(w.Protagonist!.HouseId)!;
        var b = w.BusinessesOf(house.Id).Where(b => b.CompanyId.Length == 0).OrderBy(b => b.Id, StringComparer.Ordinal).First();
        var other = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && w.HoldingsOf(h.Id).Any(x => x.IsPlanet)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        if (eco.CharterPaid(w, b) == 0) b.SystemId = w.HoldingsOf(other.Id).Where(x => x.IsPlanet).OrderBy(x => x.Id, StringComparer.Ordinal).First().SystemId;
        Assert.True(eco.CharterPaid(w, b) > 0);
        var holder = w.House(w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId == b.SystemId).OrderBy(h => h.Id, StringComparer.Ordinal).First().OwnerId)!;
        w.Wars.Add(new War { HouseA = house.Id, HouseB = holder.Id, Since = w.Turn });
        Assert.Equal(0, eco.CharterPaid(w, b));
        Assert.DoesNotContain(eco.Compute(w, holder.Id).Lines, l => l.Source == $"charter · {b.Name}");   // nor taken by the other side
    }

    // ---------------- politician W6: "Petition the Senate" with no vote ----------------

    [Fact]
    public void A_rank_the_Senate_does_not_vote_on_is_not_asked_of_it_by_petition()
    {
        var src = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Presentation", "CourtProjection.cs"));
        Assert.Contains("voted ? \"Petition the Senate\" : w.IsImperium ? \"Petition the throne\" : \"Ask for it by merit\"", src);
        Assert.Contains("<Plate Label=\"@pp.Label\"", Src("SenateScreen.razor"));
    }
}
