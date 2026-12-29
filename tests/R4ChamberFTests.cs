using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The round-4 play-throughs, area F (the Chamber's count, peace that holds, crimes nobody did): each rule built has a test here
/// that fails without it, played the way the game plays it. The finding each test answers is in its summary (player:number).</summary>
public class R4ChamberFTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private sealed class G
    {
        public TurnController Tc = null!; public World W = null!; public Character Me = null!; public House Mine = null!;
        public CommandContext Ctx => new(W, WorldBuilder.RngFor(W));
        public SenateSystem Senate => Tc.Senate;
        public bool Do(ICommand c) => Tc.Executor.TryExecute(c, Ctx);
    }
    private static G Start(ulong seed = 7, string scenario = "the_old_lion")
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Turn = 4;
        w.Motions.Clear(); w.VotePledges.Clear(); w.News.Clear(); w.Offices.RemoveAll(o => o.OfficeId is "consul_senior" or "consul_junior" or "speaker");
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; mine.Treasury.Credits = 5000; w.PoolsFor(me.Id).Influence = 30;
        w.Wars.RemoveAll(x => x.Involves(mine.Id));
        return new G { Tc = tc, W = w, Me = me, Mine = mine };
    }
    private static List<House> Others(G g) => g.W.Houses.Values.Where(h => h.Id != g.Mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(g.W, h) != null && PolitySystem.InReach(g.W, h.Id))
        .OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static void Seat(World w, Character who, string office)
    {
        w.Offices.RemoveAll(o => o.OfficeId == office || o.CharacterId == who.Id);
        w.Offices.Add(new OfficeHolding { OfficeId = office, HouseId = who.HouseId, CharacterId = who.Id, SinceTurn = w.Turn });
    }
    /// <summary>A motion to be counted at the end of this year.</summary>
    private static Motion Due(G g, string by, string kind, string target = "") { var m = g.Senate.Add(g.W, by, kind, target); m.ProposedTurn = g.W.Turn - 1; return m; }
    /// <summary>A house's own reasons on a motion (its bench's platform counted, its leader not) brought to <paramref name="to"/>.</summary>
    private static void Own(G g, Motion m, House h, int to)
    {
        int own = g.Senate.RawLean(g.W, m, h.Id) + (FactionSystem.Of(g.W, h.Id) is { } f && Content.Motions.Def(m.Kind) is { } d ? SenateSystem.PlatformLean(f, d) : 0);
        m.Lobby[h.Id] = m.Lobby.GetValueOrDefault(h.Id) + to - own;
    }

    // ------------------------------------------------------------------ politician:I26, the chair's word counted before the count

    /// <summary>politician:I26: four counts landed 30 to 50 seats from the Chamber's last figure, each time because another house's presiding
    /// consul spoke from the chair at the count. The chair's coming word is now in every house's lean and in the forecast, said on the
    /// card, and the forecast is the count: the chair speaking moves nothing that was not already counted.</summary>
    [Fact]
    public void The_chairs_word_to_come_is_counted_in_the_forecast_and_said_on_the_motion()
    {
        var g = Start(); var o = Others(g);
        var consulHouse = o[1]; var consul = Economy.HeadOf(g.W, consulHouse)!; Seat(g.W, consul, "consul_senior");
        var m = Due(g, o[0].Id, "censure", consulHouse.Id);   // aimed at the presiding consul's own house: the chair speaks against it
        Assert.Equal(-1, LadderSystem.ChairSide(g.W, g.Senate, m)); Assert.Equal(0, m.Chair);
        var says = LadderSystem.ChairSays(g.W, g.Senate, m);
        Assert.Contains($"{consul.Name}, presiding, will speak against it from the chair at the count", says); Assert.Contains("The count above reckons it.", says);
        // every house that neither moved it nor is named leans with the chair already, and says why
        var bystander = o.First(h => h.Id != o[0].Id && h.Id != consulHouse.Id);
        Assert.Contains(g.Senate.Why(g.W, m, bystander.Id), x => x.why == "the chair will speak against it at the count" && x.by < 0);
        var before = g.Senate.Tally(g.W, m);
        LadderSystem.ChairActs(g.W, g.Senate);
        Assert.Equal(-1, m.Chair);                                         // the plan is what the chair did
        Assert.Equal(before, g.Senate.Tally(g.W, m));                      // and the forecast had it already
        Assert.Contains(g.Senate.Why(g.W, m, bystander.Id), x => x.why == "the chair's word");
        Assert.Contains("has spoken against it from the chair", LadderSystem.ChairSays(g.W, g.Senate, m));
        // the Speaker's hold to come is said on the motion it falls on
        g.W.Motions.Clear(); var speaker = Economy.HeadOf(g.W, o[2])!; Seat(g.W, speaker, "speaker"); g.W.WorldCounters.Remove("chair_spoke_in");
        var held = Due(g, o[0].Id, "censure", o[2].Id);
        Assert.Contains($"{speaker.Name}, Speaker, will hold it over at the year's end", LadderSystem.ChairSays(g.W, g.Senate, held));
        var card = CourtProjection.Build(g.Tc, Content).Senate!.Docket.Single(x => x.Id == held.Id); Assert.Equal(LadderSystem.ChairSays(g.W, g.Senate, held), card.ChairSays);
    }

    /// <summary>politician:I26 with the playtest of 2026-12, newcomer W24: a consul strikes only what would carry, and what would carry is
    /// counted with the chair's word to come. A presiding consul whose own speech will sink a motion aimed at their house keeps the veto, and
    /// the motion fails at the count as the Chamber said it would; one that carries in spite of the speech is struck.</summary>
    [Fact]
    public void A_consul_whose_word_from_the_chair_will_sink_a_motion_keeps_the_veto()
    {
        var g = Start(); var o = Others(g);
        var consulHouse = o[1]; var consul = Economy.HeadOf(g.W, consulHouse)!; Seat(g.W, consul, "consul_senior");
        var m = Due(g, o[0].Id, "censure", consulHouse.Id); m.Votes[g.Mine.Id] = -1;   // your house against it
        g.W.WorldCounters["chair_spoke_in"] = g.W.Turn;   // the chair's word out of it for a moment: as if spoken elsewhere this year
        foreach (var h in o.Where(h => h.Id != o[0].Id && h.Id != consulHouse.Id)) Own(g, m, h, 1);   // the bystanders lean 1 for it of their own
        var (yesBare, noBare) = g.Senate.Tally(g.W, m); g.W.WorldCounters.Remove("chair_spoke_in");
        Assert.Equal(-1, LadderSystem.ChairSide(g.W, g.Senate, m));
        var (yes, no) = g.Senate.Tally(g.W, m);
        Assert.True(yesBare > noBare, $"carries without the chair's word: {yesBare} to {noBare}"); Assert.True(yes <= no, $"fails with it: {yes} to {no}");
        g.Senate.Tick(g.W);
        Assert.False(m.Vetoed); Assert.True(ElectionSystem.MayVeto(g.W, Content.Offices, consulHouse.Id));   // the veto kept
        Assert.True(m.Resolved); Assert.False(m.Passed); Assert.Equal(-1, m.Chair);                           // the chair's word sank it, as said
        // carrying however the chair speaks: struck
        var g2 = Start(); var o2 = Others(g2); Seat(g2.W, Economy.HeadOf(g2.W, o2[1])!, "consul_senior");
        var struck = Due(g2, o2[0].Id, "censure", o2[1].Id); foreach (var h in g2.W.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != o2[1].Id)) struck.Votes[h.Id] = 1;
        g2.Senate.Tick(g2.W);
        Assert.True(struck.Vetoed); Assert.Equal(o2[1].Id, struck.VetoedBy);
    }

    /// <summary>politician:I26, what the forecast cannot know: an act counted before a motion at the year's end changes a law if it carries,
    /// and the leans that turn on that law with it. The later motion says so; the act itself, counted first, does not.</summary>
    [Fact]
    public void A_motion_counted_after_an_act_says_the_act_may_move_it()
    {
        var g = Start(); var o = Others(g);
        var act = g.Senate.Add(g.W, o[0].Id, "act", "", lawId: "corn_law", lawOption: "free_corn"); act.ProposedTurn = g.W.Turn - 1; act.First = true;
        var censure = Due(g, o[1].Id, "censure", o[2].Id);
        Assert.Equal(act.Id, g.Senate.CountOrder(g.W, g.Mine.Id)[0].Id);
        Assert.Equal("", g.Senate.AheadSays(g.W, act));
        Assert.Equal("An act on the corn law is counted before this motion: if it carries, the law changes, and a lean here that turns on that law moves with it. The count above cannot reckon that.", g.Senate.AheadSays(g.W, censure));
        var card = CourtProjection.Build(g.Tc, Content).Senate!.Docket.Single(x => x.Id == censure.Id); Assert.Contains("An act on the corn law is counted before this motion", card.ChairSays);
    }

    /// <summary>politician:I26 played through: The New Man, three games, whipping every house a whip would move on every motion, as the politician
    /// did. The figure on the Chamber as the player ends the year is the count, within ten, on every motion but at most five in the three.</summary>
    [Fact]
    public void The_chambers_last_figure_is_the_count_through_years_of_whipping()
    {
        int off = 0, all = 0; var said = new List<string>();
        foreach (var seed in new ulong[] { 15, 16, 17 })   // three games: one alone turns on a single hard year
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_new_man"), seed);
            var tc = new TurnController(w, Content); var s = tc.Senate; string mine = w.Protagonist!.HouseId; 
            for (int y = 0; y < 15; y++)
            {
                tc.BeginTurn();
                foreach (var b in tc.Briefing.Where(b => b.Fired != null).ToList()) { var ch = tc.Offer(b).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(b, ch.Choice.Id); }
                var ctx = new CommandContext(w, WorldBuilder.RngFor(w)); var due = SenateSystem.Docket(w).Where(m => m.ProposedTurn < w.Turn).ToList();
                foreach (var m in due)
                {
                    int side = s.WhipSide(w, m, mine); w.PoolsFor(w.ProtagonistId).Influence = 20;
                    foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != mine).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
                        if (s.WhipSwing(w, m, h.Id, side) > 0) tc.Executor.TryExecute(new LobbyCommand(w.ProtagonistId, m.Id, h.Id, side), ctx);
                }
                var forecast = due.ToDictionary(m => m.Id, m => s.Tally(w, m));
                var wars = w.Wars.Select(x => (x.HouseA, x.HouseB)).ToHashSet();
                tc.EndTurn();
                foreach (var m in due.Where(m => m.Resolved && m.Withdrawn.Length == 0 && !m.Vetoed))
                {
                    // a house that asks for something and is at war as the year ends is another question than the one forecast (seed 15, year 3: Aurelian on
                    // Severin, whose elevation it was, and 54 seats turned with it)
                    if (w.Wars.Any(x => x.Since >= w.Turn - 1 && !wars.Contains((x.HouseA, x.HouseB)) && (x.Involves(m.ProposerHouseId) || x.Involves(m.TargetId)))) continue;
                    all++; var (f, a) = forecast[m.Id];
                    if (Math.Abs(f - m.ForWeight) + Math.Abs(a - m.AgainstWeight) > 10) { off++; said.Add($"year {w.Turn} {m.Kind}: {f} to {a}, counted {m.ForWeight} to {m.AgainstWeight}, wars begun {string.Join(",", w.Wars.Where(x => x.Since >= w.Turn - 1).Select(x => x.HouseA + "-" + x.HouseB))}"); }
                }
            }
        }
        Assert.True(all >= 30, $"only {all} counts");
        // (two since the houses fight their neighbours: a war begun as the year ends moves the leans it touches, and no forecast can know it)
        Assert.True(off <= 5, string.Join("; ", said));   // under two a game
    }

    // ------------------------------------------------------------------ politician:W12, a truce binds to its year

    /// <summary>politician:W12: seven peaces, bought, paid in tribute or imposed by the Senate, and every one broken within a year by a house
    /// that hated the player past bearing, for 3 legitimacy. A truce now binds every other house to its year however its head thinks;
    /// only blood shed since the peace frees the house it is owed to. Played across seeds: the strongest rival, made to hate the player as
    /// much as a head can, keeps the truce to its last year, and no truce between any two houses is broken without that cause.</summary>
    [Theory]
    [InlineData("the_old_lion", 7UL)]
    [InlineData("the_old_lion", 21UL)]
    [InlineData("the_new_man", 15UL)]
    [InlineData("the_new_man", 4UL)]
    public void A_truce_made_holds_to_its_year(string scenario, ulong seed)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); var fs = new FleetSystem(Content.Fleets, Content.Holdings); string mine = w.Protagonist!.HouseId;
        tc.BeginTurn();
        var rival = w.Houses.Values.Where(h => h.Id != mine && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null && !w.AtWar(h.Id, mine))
            .OrderByDescending(h => FleetSystem.StrengthOf(w, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).First();
        fs.DeclareWar(w, rival.Id, mine); fs.MakePeace(w, rival.Id, mine, terms: false);
        var truce = FleetSystem.Truce(w, rival.Id, mine)!; Assert.NotNull(truce);
        var head = Economy.HeadOf(w, rival)!;
        for (int y = 0; w.Turn <= truce.TruceUntil && y < FleetSystem.TruceYears + 1; y++)
        {
            w.Relationship(head.Id, w.ProtagonistId).Disposition = -100;   // hates you past bearing, every year of it
            foreach (var b in tc.Briefing.Where(b => b.Fired != null).ToList()) { var ch = tc.Offer(b).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(b, ch.Choice.Id); }
            tc.EndTurn(); tc.BeginTurn();
            var war = w.Wars.FirstOrDefault(x => x.Between(rival.Id, mine) && x.Since <= truce.TruceUntil);
            Assert.True(war == null || war.BrokeTruceWhy.StartsWith("for the blood of", StringComparison.Ordinal), $"year {w.Turn}: {rival.Name} broke the truce to year {truce.TruceUntil}: {war?.BrokeTruceWhy}");
        }
        // and no truce between any two houses was broken in those years but for blood shed since the peace, or by a house sent or risen
        foreach (var x in w.Wars.Concat(w.PastWars).Where(x => x.BrokeTruce > 0 && !x.Sent && !x.Rebel && !x.Civil))
            Assert.True(x.BrokeTruceWhy.StartsWith("for the blood of", StringComparison.Ordinal) || x.TruceBrokenBy == mine, $"{x.HouseA} on {x.HouseB} in year {x.Since}: {x.BrokeTruceWhy}");
    }

    // ------------------------------------------------------------------ politician:W9, W8, W15: crimes nobody did, and one war, one cause

    /// <summary>politician:W9: "you forged a seal on a grant of land in year 3", a misdeed the game drew because no deed of the house was
    /// there to find, came to trial "100 in 100 proved". A secret no deed bears out is a rumour: said as one, and weighed as one before a
    /// praetor, never more than 60 in 100 however it is pleaded. A deed of the house found is still said and weighed as fact.</summary>
    [Fact]
    public void A_secret_no_deed_bears_out_is_said_as_a_rumour_and_never_tried_as_sure()
    {
        var g = Start(); var o = Others(g); int t = g.W.Turn;
        var judge = Economy.HeadOf(g.W, o[1])!; judge.NatureTraits.Add("Honorable");
        var rumour = new OfficeDeed { Id = "deed_rumour", CharacterId = g.Me.Id, HouseId = g.Mine.Id, Turn = t, What = SchemeSystem.SecretDeed, Done = t - 2 };
        var deed = new OfficeDeed { Id = "deed_fact", CharacterId = g.Me.Id, HouseId = g.Mine.Id, Turn = t, What = SchemeSystem.SecretDeed, Done = t - 2, Says = "had a clerk of another house beaten in a lane" };
        Assert.True(SchemeSystem.Rumour(rumour)); Assert.False(SchemeSystem.Rumour(deed));
        Assert.EndsWith($" in year {t - 2}, or so it is said: a rumour dug up in year {t}", SchemeSystem.SecretSays(g.W, rumour));
        Assert.Equal($"had a clerk of another house beaten in a lane in year {t - 2}, dug up in year {t}", SchemeSystem.SecretSays(g.W, deed));
        for (int p = 0; p <= 8; p++) Assert.InRange(LadderSystem.ChargeChance(g.W, rumour, o[0].Id, judge, 0, p), 0, LadderSystem.RumourMost);
        Assert.True(LadderSystem.ChargeChance(g.W, deed, o[0].Id, judge, 0, 0) >= LadderSystem.UprightBase);
        Assert.Contains($"It is a rumour: nothing on the record bears it out", LadderSystem.BringSays(g.W, rumour, o[0].Id).text);
        Assert.DoesNotContain("rumour", LadderSystem.BringSays(g.W, deed, o[0].Id).text);
    }

    /// <summary>politician:W8: "Why: you threatened Lucius Aurelian in year 6", and nothing in year 6 but a vote against a motion of the house
    /// that had threatened the player. Its head's note of it says what it was: the threat was its own, and the player defied it.</summary>
    [Fact]
    public void A_house_whose_threat_you_defied_is_not_said_to_have_been_threatened_by_you()
    {
        var g = Start(); var mover = Others(g)[0]; var mh = Economy.HeadOf(g.W, mover)!;
        g.W.WorldCounters[PolitySystem.CowedKey(g.Mine.Id, mover.Id)] = g.W.Turn;   // it told you what its fleets could do
        var m = Due(g, mover.Id, "levy"); m.Votes[g.Mine.Id] = -1;
        DealingsSystem.MotionCounted(g.W, m);
        Assert.Contains(RegardBook.Notes(g.W, mh.Id, g.Me.Id), n => n.Cause == RegardBook.Threat && n.Detail == DealingsSystem.DefiedDetail);
        Assert.DoesNotContain("threatened", Reasons.IllOfYou(g.W, mh, g.Me));
    }

    /// <summary>politician:W15: one war, two reasons: the moment said "has not forgotten how you answered a matter between you in year 2",
    /// the report "Why: Pell Ferro resents your house's rise". The moment gives the cause the declaration gave, once; a peace broken says
    /// the cause the breach was made for.</summary>
    [Fact]
    public void A_war_declared_on_you_gives_one_cause_on_the_report_and_on_the_moment()
    {
        var g = Start(); var foe = Others(g)[0];
        g.Tc.Fleets.DeclareWar(g.W, foe.Id, g.Mine.Id);
        var war = g.W.Wars.Single(x => x.Between(foe.Id, g.Mine.Id)); Assert.NotEqual("", war.Why);
        Assert.Contains(g.W.News, n => n.Text.Contains($"Why: {war.Why}."));
        g.W.Turn++; YearInBrief.Mark(g.W);
        var card = YearMoments.For(g.W, Content).Single(x => x.Kind == YearMoments.War && x.House == foe.Id);
        string cause = char.ToUpperInvariant(war.Why[0]) + war.Why[1..] + ".";
        Assert.StartsWith(cause, card.Why); Assert.DoesNotContain(war.Why, card.Text);
        // made peace, and broken: the moment says the breach's cause, not another grudge
        g.Tc.Fleets.MakePeace(g.W, foe.Id, g.Mine.Id, terms: false); g.W.Turn++;
        g.Tc.Fleets.DeclareWar(g.W, foe.Id, g.Mine.Id);
        var again = g.W.Wars.Single(x => x.Between(foe.Id, g.Mine.Id)); Assert.True(again.BrokeTruce > 0);
        g.W.Turn++; YearInBrief.Mark(g.W);
        var broke = YearMoments.For(g.W, Content).Single(x => x.Kind == YearMoments.PeaceBroken && x.House == foe.Id);
        Assert.Equal($"The peace of year {g.W.PastWars.Last(x => x.Between(foe.Id, g.Mine.Id)).EndedYear} is torn up. {char.ToUpperInvariant(again.BrokeTruceWhy[0])}{again.BrokeTruceWhy[1..]}.", broke.Why);
    }

    // ------------------------------------------------------------------ politician:I32, C17: the consulship's bars and its counts

    /// <summary>politician:I32: "Your house held the consulship at the last count, and may not stand again at this one", said of a house never
    /// consul, which was under the Senate's censure. Each bar is said by its own cause.</summary>
    [Fact]
    public void A_house_barred_from_the_consulship_is_told_the_bar_it_is_under()
    {
        var g = Start(); g.W.Turn = 9; g.W.WorldCounters.Remove("consul_term:" + g.Mine.Id);
        g.W.WorldCounters[SenateSystem.CensuredKey(g.Mine.Id)] = 12;
        var says = ElectionWatches.Of(g.W, Content.Offices).Single(x => x.Kind == "consul").Lines.Select(l => l.Says).ToList();
        Assert.Contains("Your house is under the Senate's censure until year 12, and a censured house may not stand for consul: it runs past this count.", says);
        Assert.DoesNotContain(says, x => x.Contains("held the consulship"));
        g.W.WorldCounters.Remove(SenateSystem.CensuredKey(g.Mine.Id)); g.W.Turn = 19; g.W.WorldCounters["consul_term:" + g.Mine.Id] = 10;
        says = ElectionWatches.Of(g.W, Content.Offices).Single(x => x.Kind == "consul").Lines.Select(l => l.Says).ToList();
        Assert.Contains("Your house was elected to the consulship at the count of year 10, and may not stand again until the count of year 30.", says);
    }

    /// <summary>politician:C17: a suffect count for an empty chair stood above "Stand for consul", whose confirm said only "the count is at the
    /// end of year 30". Standing now stands the house at both counts, and the confirm says so.</summary>
    [Fact]
    public void Standing_for_consul_while_a_chair_waits_for_a_suffect_says_both_counts()
    {
        var g = Start(); g.W.Turn = 21;
        Assert.Equal("The count is at the end of year 30", StandAsk.WhichCount(g.W, Content.Offices));
        g.W.WorldFlags.Add(OfficeSystem.SuffectPrefix + "consul_junior");
        Assert.Equal("It stands the house at two counts: the suffect count at the end of this year, year 21, for the empty chair of junior consul, and, not seated there, the consuls' count at the end of year 30", StandAsk.WhichCount(g.W, Content.Offices));
        Assert.Contains(StandAsk.WhichCount(g.W, Content.Offices), StandAsk.Consul(g.W, Content.Offices, id => g.Senate.Weight(g.W, id)));
    }

    // ------------------------------------------------------------------ politician:B1, I7: the dead do not sit, and an office says why it is empty

    /// <summary>politician:B1: "Praetor ... SITTING Ulric Ferro" while the Chronicle had him dead. politician:I7: the Speaker "vacant" after a
    /// commission carried, and only the Chronicle said the one commissioned had died. A magistrate's seat is empty the day of the death, and
    /// an office empty by a death says whose and when.</summary>
    [Fact]
    public void The_dead_give_up_their_seats_at_once_and_an_office_says_why_it_is_empty()
    {
        var g = Start(); var o = Others(g);
        var head = Economy.HeadOf(g.W, o[0])!;
        var praetor = g.W.LivingCharacters().Where(c => c.HouseId == o[0].Id && c.Id != head.Id && c.Age >= 30).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        g.W.Magistrates.RemoveAll(x => x.CharacterId == praetor.Id);
        g.W.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = o[0].Id, CharacterId = praetor.Id, SinceTurn = g.W.Turn });
        var speaker = g.W.LivingCharacters().Where(c => c.HouseId == o[1].Id && c.Age >= 30).OrderBy(c => c.Id, StringComparer.Ordinal).First(); Seat(g.W, speaker, "speaker");
        Assert.Contains(LadderSystem.Holders(g.W, LadderSystem.Praetor), x => x.CharacterId == praetor.Id); Assert.Equal("", OfficeSystem.FellSays(g.W, "speaker"));
        DynastySystem.Die(g.W, praetor.Id); DynastySystem.Die(g.W, speaker.Id);
        Assert.DoesNotContain(LadderSystem.Holders(g.W, LadderSystem.Praetor), x => x.CharacterId == praetor.Id);   // not shown sitting, the same day
        LadderSystem.Deaths(g.W, Content.Offices); OfficeSystem.Deaths(g.W, Content.Offices);
        Assert.DoesNotContain(g.W.Magistrates, x => x.CharacterId == praetor.Id);
        Assert.Equal($"vacant since year {g.W.Turn}, when {speaker.Name} of {o[1].Name}, who held it, died", OfficeSystem.FellSays(g.W, "speaker"));
        Assert.Equal(OfficeSystem.FellSays(g.W, "speaker"), CourtProjection.Build(g.Tc, Content).Senate!.Offices!.Single(x => x.Id == "speaker").Fell);
    }

    // ------------------------------------------------------------------ politician:W27, W22: a second censure, and a censure of one's own

    /// <summary>politician:W22: the leader of a bench moved a second censure of its own member while the first still ran, and the motion
    /// never said what a second adds. Another house moves no censure of a house of its own bench, nor of one under censure already; and a
    /// second censure, moved by the player or carried over, says on the motion what it does.</summary>
    [Fact]
    public void A_second_censure_says_what_it_adds_and_no_house_censures_its_own_bench()
    {
        var g = Start(); var o = Others(g); int t = g.W.Turn;
        g.W.WorldCounters[SenateSystem.CensuredKey(o[1].Id)] = t + 2;
        var m = Due(g, o[0].Id, "censure", o[1].Id);
        Assert.Equal($" {o[1].Name} is under the Senate's censure already, until year {t + 2}. A second censure bars nothing the first does not: carried, it runs the censure on to year {t + SenateSystem.CensureYears}, {Counted.Years(SenateSystem.CensureYears - 2)} more, and costs {o[1].Name} 6 legitimacy again.", g.Senate.AgainSays(g.W, m));
        Assert.Contains(g.Senate.AgainSays(g.W, m).Trim(), CourtProjection.Build(g.Tc, Content).Senate!.Docket.Single(x => x.Id == m.Id).Text);
        Assert.False(SenateSystem.MayCensure(g.W, o[0].Id, o[1].Id));
        g.W.WorldCounters.Remove(SenateSystem.CensuredKey(o[1].Id)); Assert.Equal("", g.Senate.AgainSays(g.W, m));
        var bench = g.W.Factions.OrderBy(f => f.Id, StringComparer.Ordinal).First(); var other = g.W.Factions.First(f => f.Id != bench.Id);
        foreach (var f in g.W.Factions) { f.Members.Remove(o[0].Id); f.Members.Remove(o[1].Id); f.Members.Remove(o[2].Id); }
        bench.Members.Add(o[0].Id); bench.Members.Add(o[1].Id); other.Members.Add(o[2].Id);
        Assert.False(SenateSystem.MayCensure(g.W, o[0].Id, o[1].Id));   // its own bench
        Assert.True(SenateSystem.MayCensure(g.W, o[0].Id, o[2].Id));
    }

    // ------------------------------------------------------------------ veteran:W30, dynast:I12, your own vote and who follows it

    /// <summary>veteran:W30, dynast:I12: the player's own vote moved a bench of fifteen houses, and the forecast jumped when it was cast with
    /// nothing said. Before the vote the card names who follows it and gives the count each way, and the count each way is what voting does.</summary>
    [Fact]
    public void Who_follows_your_vote_and_the_count_each_way_are_said_before_you_cast_it()
    {
        var g = Start(); var bench = FactionSystem.Of(g.W, g.Mine.Id) ?? g.W.Factions.OrderByDescending(f => f.Members.Count).First();
        if (!bench.Members.Contains(g.Mine.Id)) bench.Members.Add(g.Mine.Id);
        bench.LeaderHouseId = g.Mine.Id;
        var mover = Others(g).First(h => !bench.Members.Contains(h.Id));
        var m = Due(g, mover.Id, "levy");
        var members = bench.Members.Where(x => x != g.Mine.Id && g.W.House(x) != null && g.Senate.Weight(g.W, x) > 0).ToList(); Assert.NotEmpty(members);
        foreach (var id in members) Own(g, m, g.W.House(id)!, 0);   // each member's own reasons at nought: it follows its leader's vote
        Own(g, m, g.Mine, 0);
        var says = g.Senate.IfYouVoteSays(g.W, m, g.Mine.Id);
        Assert.Contains("Your vote moves more than your own", says); Assert.Contains($"of {bench.Name}, which you lead, follow your vote", says);
        var ifFor = g.Senate.CountIf(g.W, m, g.Mine.Id, 1); var ifAgainst = g.Senate.CountIf(g.W, m, g.Mine.Id, -1);
        Assert.Contains($"Vote for it and it {(ifFor.forWeight > ifFor.againstWeight ? "carries" : "fails")}, {ifFor.forWeight} to {ifFor.againstWeight}", says);
        Assert.True(ifFor.forWeight > ifAgainst.forWeight + 2 * g.Senate.Weight(g.W, g.Mine.Id));   // more than the house's own seats move
        Assert.True(g.Do(new VoteCommand(g.Me.Id, m.Id, 1)));
        Assert.Equal(ifFor, g.Senate.Tally(g.W, m));
        Assert.Equal(says, CourtProjection.Build(g.Tc, Content).Senate!.Docket.Single(x => x.Id == m.Id).VoteSays);
    }

    // ------------------------------------------------------------------ politician:I30, I36, a purse and a whip say what they do

    /// <summary>politician:I30, I36: a purse "worth 3" moved House Orlov by 2, the house then following its leader; a whip "worth 2" moved
    /// three houses by 1. The purse's and the whip's words give the lean before and after, and why it moves other than by its worth.</summary>
    [Fact]
    public void A_purse_or_a_whip_that_moves_a_lean_less_than_its_worth_says_why()
    {
        var g = Start(); var o = Others(g);
        var bench = g.W.Factions.Where(f => f.Members.Count >= 3 && !f.Members.Contains(g.Mine.Id)).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        var mover = o.First(h => !bench.Members.Contains(h.Id));
        var m = Due(g, mover.Id, "levy");
        var leader = g.W.House(bench.LeaderHouseId)!; Own(g, m, leader, 3);   // the leader is for it, firmly
        var member = g.W.House(bench.Members.First(x => x != bench.LeaderHouseId && g.W.House(x) != null && g.Senate.Weight(g.W, x) > 0))!;
        Own(g, m, member, 2);                                                    // its own reasons +2: too far from nought to follow
        var says = g.Senate.BribeSays(g.W, m, member.Id, -1, 100);
        Assert.Contains($"for its vote against {g.Senate.MotionName(g.W, m)}", says);
        Assert.Contains("The purse is worth −3, but its lean moves", says); Assert.Contains($"it follows {leader.Name}", says);
        var whip = g.Senate.WhipSays(g.W, m, member.Id, -1);
        var (before, after) = g.Senate.WhipLeans(g.W, m, member.Id, -1);
        if (after - before != -2) Assert.Contains("The whip is worth −2, but its lean moves", whip); else Assert.DoesNotContain("The whip is worth", whip);
        // the notice after a whip names the motion and where the lean now stands
        Assert.True(g.Do(new LobbyCommand(g.Me.Id, m.Id, member.Id, -1)));
        Assert.Contains(g.W.News, n => n.Text.Contains($"has heard you on {g.Senate.MotionName(g.W, m)}") && n.Text.Contains("It leans "));
    }

    /// <summary>politician:I30: 1,400 paid to House Lucent, which stayed at nought: it was afraid of House Aurelian, which moved the censure.
    /// A purse that cannot move a house is refused with the reason, and says what fear does.</summary>
    [Fact]
    public void A_purse_on_a_house_held_by_fear_buys_nothing_and_is_refused_with_the_reason()
    {
        var g = Start(); var o = Others(g);
        var mover = o.OrderByDescending(h => FleetSystem.StrengthOf(g.W, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).First();
        var afraid = o.Where(h => h.Id != mover.Id && FleetSystem.StrengthOf(g.W, mover.Id) >= 2 * Math.Max(1, FleetSystem.StrengthOf(g.W, h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        g.W.WorldCounters[PolitySystem.CowedKey(afraid.Id, mover.Id)] = g.W.Turn; Assert.True(PolitySystem.Cowed(g.W, afraid, mover));
        FactionSystem.Of(g.W, afraid.Id)?.Members.Remove(afraid.Id);   // on no bench, so nothing but its own reasons and its fear move it
        var m = Due(g, mover.Id, "censure", g.Mine.Id);
        Own(g, m, afraid, 0);   // standing aside; a purse against would take it below nought, where its fear holds it
        var no = g.Senate.BribeIdle(g.W, m, afraid.Id, -1);
        Assert.NotNull(no); Assert.Contains("a purse would buy nothing", no); Assert.Contains($"it is afraid of {mover.Name}", no);
        Assert.Contains("A house afraid of another does not vote against what that house moves", no);
    }

    /// <summary>politician:C16, I31, I40: a whip that would change nothing in the count on a house your way already took 1 influence with no
    /// grey-out; the tooltip said "It moves 12 seats" for 6 seats, and "would lean +3 ... only +1". The idle whip says why; the words agree.</summary>
    [Fact]
    public void A_whip_that_would_change_nothing_is_refused_and_a_whips_words_agree_with_its_figure()
    {
        var g = Start(); var o = Others(g); var mover = o[0];
        var m = Due(g, mover.Id, "censure", g.Mine.Id);
        var firm = o.First(h => h.Id != mover.Id && FactionSystem.Of(g.W, h.Id)?.LeaderHouseId != h.Id && g.Senate.Weight(g.W, h.Id) > 0);
        Own(g, m, firm, -4);   // against the censure, firmly: the player's way
        Assert.Equal(0, g.Senate.WhipSwing(g.W, m, firm.Id, -1));
        var idle = g.Senate.WhipIdle(g.W, m, firm.Id, -1); Assert.NotNull(idle); Assert.Contains("your way already", idle);
        // a soft house a whip turns: not idle, and the words say the count moved, not seats, with the lean the figure reckons
        var soft = o.First(h => h.Id != mover.Id && h.Id != firm.Id && FactionSystem.Of(g.W, h.Id)?.LeaderHouseId != h.Id && g.Senate.Weight(g.W, h.Id) > 0);
        FactionSystem.Of(g.W, soft.Id)?.Members.Remove(soft.Id);   // on no bench: its own reasons only
        Own(g, m, soft, 1);
        int swing = g.Senate.WhipSwing(g.W, m, soft.Id, -1); Assert.True(swing > 0);
        Assert.Null(g.Senate.WhipIdle(g.W, m, soft.Id, -1));
        var holds = g.Senate.WhipHolds(g.W, m, soft.Id, -1);
        Assert.Contains($"It moves the count {swing}", holds); Assert.DoesNotContain("It moves " + Counted.Seats(swing), holds);
        var (_, after) = g.Senate.WhipLeans(g.W, m, soft.Id, -1);
        if (holds.Contains("would lean only")) Assert.Contains($"would lean only {Counted.Signed(after)}", holds);
    }

    // ------------------------------------------------------------------ politician:I27, I39, the whip's story at the count

    /// <summary>politician:I27: "its bench followed the whip ... came your way", of houses that went from against to standing aside, the whip
    /// being against. A member held only to standing aside is said so.</summary>
    [Fact]
    public void A_bench_that_followed_the_whip_only_to_stand_aside_is_not_said_to_have_come_your_way()
    {
        var g = Start(); var w = g.W;
        var bench = w.Factions.Where(f => f.Members.Count(x => x != f.LeaderHouseId && w.House(x) != null) >= 2 && !f.Members.Contains(g.Mine.Id)).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        var leader = w.House(bench.LeaderHouseId)!; var ms = bench.Members.Where(x => x != leader.Id && w.House(x) != null).OrderBy(x => x, StringComparer.Ordinal).Take(2).ToList();
        var mover = Others(g).First(h => !bench.Members.Contains(h.Id));
        var m = new Motion { Id = "m_r4f", Kind = "censure", ProposerHouseId = mover.Id, TargetId = g.Mine.Id, ProposedTurn = w.Turn, Resolved = true, Passed = true, ForWeight = 90, AgainstWeight = 80, ResolvedTurn = w.Turn };
        m.Votes[g.Mine.Id] = -1; m.Votes[leader.Id] = 1; m.Lobby[leader.Id] = -2; m.Lobbied.Add(g.Mine.Id + "→" + leader.Id);
        m.Votes[ms[0]] = -1; m.Votes[ms[1]] = 0; foreach (var x in ms) { m.Marks[x] = SenateSystem.MarkWhipped; m.Seats[x] = 5; } m.Seats[leader.Id] = 10;
        w.Motions.Add(m); w.Turn++; YearInBrief.Mark(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.Votes).Text;
        Assert.Contains($"its bench followed the whip: {w.House(ms[0])!.Name} (5 seats) came your way, and {w.House(ms[1])!.Name} (5 seats) only as far as standing aside", line);
    }

    // ------------------------------------------------------------------ the war-gamer's report: general:W9, W22, W24

    /// <summary>general:W9: a Commission of the war-gamer's was "held over by the Speaker" with no word of it. A motion of the player's held
    /// over is told: who held it, why, and the year it is voted. So is a year with no day in the Senate, from another house's Speaker.</summary>
    [Fact]
    public void A_motion_of_yours_held_over_is_told_with_who_why_and_when()
    {
        var g = Start(); var o = Others(g);
        var speaker = Economy.HeadOf(g.W, o[1])!; Seat(g.W, speaker, "speaker");
        var m = Due(g, g.Mine.Id, "censure", o[1].Id);   // aimed at the Speaker's own house: held over
        LadderSystem.ChairActs(g.W, g.Senate);
        Assert.True(m.HeldOver);
        Assert.Contains(g.W.News, n => n.Text.StartsWith($"{speaker.Name}, Speaker, holds your motion over a year, since it aims at {Pronoun.His(speaker)} own house. ")
            && n.Text.EndsWith($"It is voted at the end of year {g.W.Turn + 1}, and may not be held over again."));
        // the Speaker's charge: no day in the Senate for the house, and what it moved waits
        var h = Start(); var foe = Others(h)[0]; var fh = Economy.HeadOf(h.W, foe)!; fh.NatureTraits.Clear(); fh.NatureTraits.Add("Ruthless");
        foreach (var x in Others(h).Skip(1)) { h.W.Relationship(fh.Id, Economy.HeadOf(h.W, x)!.Id).Disposition = 20; h.W.Relationship(Economy.HeadOf(h.W, x)!.Id, fh.Id).Disposition = 20; }
        Motion? mine = null; bool silenced = false;
        for (int y = 0; y < 12 && !silenced; y++)
        {
            h.W.Turn++; h.W.News.Clear(); h.W.Motions.Clear(); mine = h.Senate.Add(h.W, h.Mine.Id, "levy", "");
            h.W.Relationship(h.Me.Id, fh.Id).Disposition = -60; h.W.Relationship(fh.Id, h.Me.Id).Disposition = -60;
            Seat(h.W, fh, "speaker"); h.W.OfficeWork.RemoveAll(b => b.Kind == LadderSystem.Charge); LadderSystem.Tick(h.W, Content.Offices, Content.Policies);
            silenced = h.W.HasFlag(LadderSystem.SilencedFlag);
        }
        Assert.True(silenced); Assert.True(mine!.HeldOver);
        Assert.True(h.W.News.Any(n => n.Text.StartsWith($"{fh.Name}, Speaker of the Senate, gives your house no day in the Senate")
            && n.Text.EndsWith($"Your motion is not reached. It is voted at the end of year {mine.ProposedTurn + 1}, and may not be held over again.")), string.Join(" | ", h.W.News.Select(n => n.Text)));
    }

    /// <summary>general:W22: a recall of the war-gamer's general carried 113 to 24, "as the year opened it stood at 49 to 111", the chair's
    /// speech for it the swing; and the Committee of the Fleet, whose "houses lean your way on its business", did nothing. The figure kept
    /// as the year opens counts the chair's word to come, and the committee says the lean is on what the house moves.</summary>
    [Fact]
    public void The_year_opens_on_the_chairs_word_and_a_committee_says_whose_motions_it_leans_on()
    {
        var g = Start(); var o = Others(g);
        // the presiding consul's bench moves against the player's house: the chair speaks for it at the count
        var consulHouse = o.First(x => FactionSystem.Of(g.W, x.Id) is { } b && o.Any(y => y.Id != x.Id && b.Members.Contains(y.Id)));
        var mover = o.First(y => y.Id != consulHouse.Id && FactionSystem.Of(g.W, consulHouse.Id)!.Members.Contains(y.Id));
        Seat(g.W, Economy.HeadOf(g.W, consulHouse)!, "consul_senior");
        var moved = Due(g, mover.Id, "censure", g.Mine.Id); moved.Votes[g.Mine.Id] = -1;
        Assert.Equal(1, LadderSystem.ChairSide(g.W, g.Senate, moved));
        var bystanders = o.Where(x => x.Id != mover.Id && x.Id != consulHouse.Id).ToList();
        g.Senate.OpenYear(g.W);
        Assert.All(bystanders, x => Assert.Contains(g.Senate.Why(g.W, moved, x.Id), r => r.why == "the chair will speak for it at the count"));
        LadderSystem.ChairActs(g.W, g.Senate); Assert.Equal(1, moved.Chair);
        Assert.All(bystanders, x => Assert.Equal(moved.OpenStances[x.Id], g.Senate.Stance(g.W, moved, x.Id)));   // the chair's speech moved nothing the year's figure had not
        // the committee's lean is on what the house moves, and said so
        var says = LadderSystem.CommitteeSays(g.W, g.Mine);
        Assert.Contains("when your house moves it", says); Assert.Contains("On a motion another house moves, one against yours too, they vote as they would.", says);
        var fellow = LadderSystem.CommitteeMembers(g.W, LadderSystem.CommitteeOf(g.W, g.Mine)).First(x => x.Id != g.Mine.Id);
        g.W.WorldCounters[LadderSystem.StandingKey(g.Mine.Id)] = LadderSystem.StandingMax;
        Assert.Equal(0, LadderSystem.CommitteeLean(g.W, "censure", mover.Id, fellow.Id));
    }

    /// <summary>general:W24: Lucius Lucent "is upright and would not take it" on the Senate screen, and offered six hundred credits in The
    /// Whip. One too upright to take a purse (Honorable or Just, as <see cref="SenateSystem.BribeRefused"/> reads) does not carry one.</summary>
    [Fact]
    public void One_too_upright_to_take_a_purse_does_not_offer_one()
    {
        var g = Start(); var o = Others(g); Due(g, o[0].Id, "levy");
        VoteMarks.Docket(g.W, g.Senate, g.Mine.Id); g.W.WorldFlags.Add("motion_open");
        var wanting = g.W.LivingCharacters().Where(c => c.Flags.Contains(VoteMarks.VoteWantedChar)).ToList(); Assert.NotEmpty(wanting);
        bool Offered() => new EventEngine(Content, WorldBuilder.RngFor(g.W)).GatherEligible(g.W).Any(e => e.def.Id == "the_whip");
        foreach (var c in wanting) { c.NatureTraits.Remove("Honorable"); c.NatureTraits.Remove("Just"); }
        Assert.True(Offered());
        for (int i = 0; i < wanting.Count; i++) wanting[i].NatureTraits.Add(i % 2 == 0 ? "Honorable" : "Just");
        Assert.False(Offered());
        var head = Economy.HeadOf(g.W, o[0])!; Assert.Equal($"{head.Name} is upright and would not take it", SenateSystem.BribeRefused(g.W, o[0], g.Me));
    }
}
