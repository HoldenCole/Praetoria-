using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The chores and the noise of a year (docs/QOL_PLAYTEST.md, items 1, 2, 3, 6 and 16, and B12): the yearly duty kept every year as
/// last year, the vote counted as the house leans or as the chancellor is told, one notice for one event, alerts that open what answers
/// them, the fuel warned of two years ahead, the reserve named when it stops a post, the pools that would lose their refill, and a no
/// that stands.</summary>
public class QolNoticesTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;
    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45); w.Protagonist.Health = 100;
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static List<Alert> Now(TurnController tc) => Alerts.For(tc.World, Content, CourtProjection.Build(tc, Content), tc.Progression);
    private static OfficeBusiness Seat(World w, Character me) { LadderSystem.Tick(w, Offices, Content.Policies); return LadderSystem.DutyOf(w, me.Id, LadderSystem.SeatKind)!; }
    private static House Third(World w, House mine) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
    private static Duty Give(TurnController tc, World w, House house, Character me, CommandContext ctx, string role, string instruction = "")
    {
        var k = HouseholdSystem.Eligible(w, house).FirstOrDefault(c => HouseholdSystem.AssignRefusal(w, me, role, c) == null);
        if (k == null)
        {
            k = new Character { Id = "kin_for_" + role, Name = "Test " + role, HouseId = house.Id, Age = 30, Sex = "female", CareerTrack = "law" }; w.Characters[k.Id] = k; house.Members.Add(k.Id); w.Pools[k.Id] = ActionPools.ForNpc();
            w.Relationship(k.Id, me.Id).Disposition = 40;
        }
        Assert.True(tc.Executor.TryExecute(new DelegateCommand(me.Id, role, k.Id, 0), ctx), new DelegateCommand(me.Id, role, k.Id, 0).Refusal(ctx));
        if (instruction.Length > 0) Assert.True(tc.Executor.TryExecute(new PostInstructionCommand(me.Id, role, instruction), ctx), new PostInstructionCommand(me.Id, role, instruction).Refusal(ctx));
        return house.Duty(role)!;
    }

    // ---------------- item 1: the Senate's year ----------------

    [Fact]
    public void A_duty_kept_every_year_as_last_year_is_done_at_the_year_end_and_asks_nothing()
    {
        var (tc, w, me, mine, ctx) = Start(); var seat = Seat(w, me);
        Assert.Equal("that duty is decided each year", LadderSystem.StandingRefusal(w, me, LadderSystem.Charge));
        var kin = w.LivingCharacters().First(c => c.HouseId == mine.Id && c.Id != me.Id);
        Assert.Equal("not yours to say", new StandingDutyCommand(kin.Id, LadderSystem.SeatKind, true).Refusal(ctx));
        // on before any choice: the plain work of the seat is kept until another choice is made (persona playtest round 1, H-01, which
        // changed these lines: it used to keep nothing and wait for the next choice, and the seat stood empty, and was scolded, meanwhile)
        Assert.True(tc.Executor.TryExecute(new StandingDutyCommand(me.Id, LadderSystem.SeatKind, true), ctx));
        Assert.Equal(LadderSystem.PlainChoice(LadderSystem.SeatKind), LadderSystem.Standing(mine, LadderSystem.SeatKind));
        Assert.DoesNotContain(Now(tc), a => a.Kind == Alerts.Duty && a.Text == "Your year in the Senate is not yet spent");   // kept: it waits on nobody
        Assert.True(tc.Executor.TryExecute(new DutyCommand(me.Id, LadderSystem.SeatKind, LadderSystem.CommitteeWork, Offices, Content.Policies), ctx));
        Assert.Equal(LadderSystem.CommitteeWork, LadderSystem.Standing(mine, LadderSystem.SeatKind));
        // the next year it waits on nobody: no alert, and at the year's end it is done as last year, not left
        w.Turn++; var next = Seat(w, me); Assert.NotSame(seat, next); Assert.Equal("", next.Choice);
        Assert.DoesNotContain(Now(tc), a => a.Kind == Alerts.Duty && (a.Text == "Your year in the Senate is not yet spent" || a.Text.StartsWith("You keep to", StringComparison.Ordinal)));
        int absent = w.Counter(LadderSystem.AbsentKey);
        w.Turn++; LadderSystem.Tick(w, Offices, Content.Policies);
        Assert.Equal(LadderSystem.CommitteeWork, next.Choice); Assert.Equal(1, w.Counter(LadderSystem.KeptCounter)); Assert.Equal(absent, w.Counter(LadderSystem.AbsentKey));
        // a choice kept that cannot be done this year asks for the head, with why
        var third = LadderSystem.DutyOf(w, me.Id, LadderSystem.SeatKind)!; third.RegionId = "";
        Assert.True(tc.Executor.TryExecute(new StandingDutyCommand(me.Id, LadderSystem.SeatKind, false), ctx)); Assert.Null(LadderSystem.Standing(mine, LadderSystem.SeatKind));
        mine.StandingDuties[LadderSystem.SeatKind] = LadderSystem.SpeakRegion;
        var cannot = Assert.Single(Now(tc), a => a.Kind == Alerts.Duty && a.Text.StartsWith("You keep to", StringComparison.Ordinal));
        Assert.Equal(Alerts.Decision, cannot.Severity); Assert.Contains("Speak for your region", cannot.Text); Assert.Contains("no worlds", cannot.Text);
        // turned off, the duty waits on you again
        Assert.True(tc.Executor.TryExecute(new StandingDutyCommand(me.Id, LadderSystem.SeatKind, false), ctx));
        Assert.Contains(Now(tc), a => a.Text == "Your year in the Senate is not yet spent");
    }

    [Fact]
    public void A_vote_left_alone_is_counted_as_the_house_leans_or_as_the_chancellor_is_told()
    {
        var (tc, w, me, mine, ctx) = Start(); var senate = tc.Senate; var third = Third(w, mine);
        w.Motions.RemoveAll(x => x.Open);
        var levy = new Motion { Id = "qol_levy", Kind = "levy", ProposerHouseId = third.Id, ProposedTurn = w.Turn - 1 }; w.Motions.Add(levy);
        var (stance, by) = senate.DefaultVote(w, levy, mine.Id);
        Assert.Equal(SenateSystem.ByLean, by); Assert.Equal(senate.Stance(w, levy, mine.Id), stance);
        // a chancellor told to stand aside: the house stands aside, and the chancellor does it at the year's end
        Give(tc, w, mine, me, ctx, HouseholdSystem.Chancellor, HouseholdSystem.Abstain);
        Assert.Equal((0, SenateSystem.ByChancellor), senate.DefaultVote(w, levy, mine.Id));
        // one the chancellor brought to you is yours: counted as it leans until you say
        w.WorldCounters[HouseholdSystem.UpstairsKey(levy.Id)] = w.Turn; Assert.Equal(SenateSystem.ByLean, senate.DefaultVote(w, levy, mine.Id).By); w.WorldCounters.Remove(HouseholdSystem.UpstairsKey(levy.Id));
        // declared, it is your own
        Assert.True(tc.Executor.TryExecute(new VoteCommand(me.Id, levy.Id, -1), ctx)); Assert.Equal((-1, SenateSystem.ByHead), senate.DefaultVote(w, levy, mine.Id));
        levy.Votes.Remove(mine.Id); levy.Declared.Remove(mine.Id);   // left alone after all, as if never declared (a declared vote is the head's own, round 2, C-01)
        tc.EndTurn();
        Assert.Equal(0, levy.Votes.GetValueOrDefault(mine.Id, 9)); Assert.Contains("aside", mine.Duty(HouseholdSystem.Chancellor)!.LastReport);
        // the chamber's card says how the house will be counted, and by whom
        tc.BeginTurn(); var other = new Motion { Id = "qol_other", Kind = "levy", ProposerHouseId = third.Id, ProposedTurn = w.Turn }; w.Motions.Add(other);
        var card = Assert.Single(CourtProjection.Build(tc, Content).Senate!.Docket, d => d.Id == other.Id);
        Assert.Equal((0, SenateSystem.ByChancellor), (card.Default, card.DefaultBy));
    }

    [Theory]
    [InlineData(50, 50, 1, true)]     // dead level
    [InlineData(60, 50, 5, true)]     // the house's own weight, moved from one side to the other, turns it
    [InlineData(60, 50, 4, true)]     // within a tenth of the votes cast
    [InlineData(103, 0, 6, false)]    // carried 103 to 0
    [InlineData(80, 40, 10, false)]
    [InlineData(50, 50, 0, false)]    // no vote in the chamber, no close vote
    public void A_close_vote_is_one_the_house_could_turn_or_within_a_tenth(int f, int a, int own, bool close) => Assert.Equal(close, SenateSystem.CloseRun(f, a, own));

    [Fact]
    public void A_vote_is_alerted_once_and_only_when_it_is_aimed_at_the_house_close_or_brought_to_you()
    {
        var (tc, w, me, mine, ctx) = Start(); var third = Third(w, mine);
        w.Motions.RemoveAll(x => x.Open);
        var censure = new Motion { Id = "qol_censure", Kind = "censure", ProposerHouseId = third.Id, TargetId = mine.Id, ProposedTurn = w.Turn - 1 }; w.Motions.Add(censure);
        var votes = Now(tc).Where(a => a.Kind == Alerts.Vote && a.Go == "senate:chamber").ToList();
        var line = Assert.Single(votes, a => a.Text.StartsWith("A motion against your house is before the Senate", StringComparison.Ordinal));
        Assert.Contains("counted at this year's end", line.Text); Assert.Contains("left alone, your house", line.Text);
        Assert.DoesNotContain(votes, a => a.Text.Contains("decided at the end of this turn"));
        // declared, it asks nothing more, but a motion that strikes at the house stays until it is counted, and says how the house is
        // declared (round 4, area G, C16: a recall carried with the chancellor's vote cast and nothing said; before, it left the alerts)
        Assert.True(tc.Executor.TryExecute(new VoteCommand(me.Id, censure.Id, -1), ctx));
        var still = Assert.Single(Now(tc), a => a.Kind == Alerts.Vote && a.Text.StartsWith("A motion against your house", StringComparison.Ordinal));
        Assert.Contains("you have declared your house against it", still.Text); Assert.DoesNotContain("left alone", still.Text);
        // a motion of no concern to the house is alerted only when it is close and nobody will declare it for you
        var levy = new Motion { Id = "qol_levy2", Kind = "levy", ProposerHouseId = third.Id, ProposedTurn = w.Turn - 1 }; w.Motions.Add(levy);
        bool close = tc.Senate.IsClose(w, levy, mine.Id);
        Assert.Equal(close, Now(tc).Any(a => a.Kind == Alerts.Vote && (a.Text.StartsWith("A close vote in the Senate", StringComparison.Ordinal) || a.Text.StartsWith("A vote your house could turn", StringComparison.Ordinal))));
        Give(tc, w, mine, me, ctx, HouseholdSystem.Chancellor);
        Assert.DoesNotContain(Now(tc), a => a.Kind == Alerts.Vote && (a.Text.StartsWith("A close vote in the Senate", StringComparison.Ordinal) || a.Text.StartsWith("A vote your house could turn", StringComparison.Ordinal)));   // the chancellor declares it
    }

    // ---------------- item 2 and 3: one notice for one event, and where each alert goes ----------------

    [Fact]
    public void A_death_in_the_family_is_told_on_its_card_an_illness_by_its_alert_and_the_rest_by_a_toast()
    {
        var (tc, w, me, mine, _) = Start(); tc.EndTurn(); tc.BeginTurn();
        var child = w.LivingCharacters().FirstOrDefault(c => c.FatherId == me.Id || c.MotherId == me.Id)
            ?? w.LivingCharacters().First(c => c.HouseId == mine.Id && c.Id != me.Id && w.GetRelationship(me.Id, c.Id)?.Bond == BondType.Blood);
        DynastySystem.Die(w, child.Id, "of a fever");
        w.Tell("warn", child.Name + " is dead.", "dynasty", child.Id);
        var death = w.NewsNow().Last(n => n.SubjectId == child.Id);
        Assert.Contains(child.Id, Notices.Carded(w, Content));
        Assert.Equal(Notices.OnCard, Notices.Of(w, Content, death));
        Assert.DoesNotContain(Notices.Toasted(w, Content), n => n.SubjectId == child.Id);
        // an illness of kin stands as the health alert, which opens the physicians, and is not toasted too
        var kin = w.LivingCharacters().First(c => c.HouseId == mine.Id && c.Id != me.Id); kin.Flags.Add(LifeSystem.IllChar);
        var ill = new NewsItem { Tone = "warn", Text = kin.Name + " is ill", Target = "dynasty", SubjectId = kin.Id };
        Assert.Equal(Notices.OnAlert, Notices.Of(w, Content, ill));
        var standing = Assert.Single(Now(tc), a => a.Text.StartsWith(kin.Name + " is ill", StringComparison.Ordinal));
        Assert.Equal((Alerts.Health, Alerts.Person(kin.Id)), (standing.Kind, standing.Go));
        // anything else is a toast, and news is not repeated as an alert
        w.Tell("warn", "A test of the news", "senate:chamber");
        var plain = w.NewsNow().Last(); Assert.Equal(Notices.OnToast, Notices.Of(w, Content, plain)); Assert.Contains(plain, Notices.Toasted(w, Content));
        Assert.DoesNotContain(Now(tc), a => a.Text.Contains("A test of the news"));
    }

    [Fact]
    public void Each_alert_opens_the_control_that_answers_it()
    {
        var (tc, w, me, mine, _) = Start();
        me.Health = LifeSystem.Frail - 1;
        Assert.Equal(Alerts.Physicians, Assert.Single(Now(tc), a => a.Text == "Your health is failing").Go);
        var world = w.HoldingsOf(mine.Id).First(h => h.IsPlanet); world.GovernorId = "";
        Assert.Equal("house:estate:" + world.Id, Assert.Single(Now(tc), a => a.Text.StartsWith(Places.Holding(w, world) + " has no governor", StringComparison.Ordinal)).Go);
        // round 2, I-01: the alert reads the tanks themselves (empty, short a year, a fleet of the house's own that burns), not the flag alone
        w.WorldFlags.Add("fuel_short"); w.WorldCounters[FleetSystem.FuelShortKey(mine.Id)] = 1; mine.Treasury.Helium3 = 0;
        Assert.Equal("exchange:goods:helium3", Assert.Single(Now(tc), a => a.Text.StartsWith("The tanks are dry", StringComparison.Ordinal)).Go);
        // every target names a screen the shell knows, and none is a bare screen where a tab answers it
        string[] screens = { "house", "you", "senate", "military", "exchange", "dynasty", "houses", "laws", "planets", "worlds", "galaxy", "fleet", "report", "character", "chronicle", "beyond" };
        foreach (var a in Now(tc)) Assert.Contains(a.Go.Split(':')[0], screens);
    }

    [Fact]
    public void A_vacant_office_is_said_only_when_the_house_could_fill_it_and_finished_works_are_not_fleets()
    {
        var (tc, w, _, mine, _) = Start();
        var def = Offices.Defs.First(d => !d.Elected); w.WorldFlags.Add("office_vacant:" + def.Id);
        var m = CourtProjection.Build(tc, Content);
        bool could = m.Senate is { MayPropose: true, Embargoed: false } && OfficeSystem.Candidate(w, def, mine.Id) != null;
        var said = Now(tc).Where(a => a.Kind == Alerts.Office && a.Text.Contains("stands vacant")).ToList();
        Assert.DoesNotContain(said, a => a.Text == "An office of the Reach stands vacant");
        if (could) { var a = Assert.Single(said); Assert.Equal("senate:move", a.Go); Assert.Contains(def.Name, a.Text); }
        else Assert.Empty(said);
        // B12: a work finished on a world, or a venture enlarged, is of the worlds and the Exchange, not of the fleets
        Assert.Equal(Alerts.Holdings, Alerts.FromNews(w, new NewsItem { Tone = "good", Text = "A foundry stands on Anvil's Rest", Target = "galaxy:anvils_rest" }).Kind);
        Assert.NotEqual(Alerts.Fleet, Alerts.FromNews(w, new NewsItem { Tone = "good", Text = "The yard is enlarged", Target = "exchange:ventures" }).Kind);
        Assert.Equal(Alerts.Fleet, Alerts.FromNews(w, new NewsItem { Tone = "warn", Text = "A fleet", Target = "military" }).Kind);
    }

    // ---------------- item 6: fuel, the reserve, and the pools ----------------

    [Fact]
    public void Fuel_is_warned_of_when_the_tanks_are_two_years_or_less_from_dry()
    {
        var (tc, w, _, mine, _) = Start();
        var home = w.HoldingsOf(mine.Id).First(h => h.IsPlanet);
        w.Fleets["qol_armada"] = new Fleet { Id = "qol_armada", Name = "the Test Armada", OwnerId = mine.Id, SystemId = home.SystemId, Strength = 90, Supply = 100, Readiness = 100, Loyalty = 80 };
        int net = CourtProjection.Build(tc, Content).Ledger!.Net.Helium3; Assert.True(net < 0, $"net {net}");
        string? Warned() => Now(tc).FirstOrDefault(a => a.Text.StartsWith("Fuel runs short", StringComparison.Ordinal))?.Text;
        mine.Treasury.Helium3 = 0; Assert.Contains("within the year", Warned());
        mine.Treasury.Helium3 = -net * Alerts.FuelWarnYears; Assert.Contains("in 2 years", Warned());
        Assert.Equal(Alerts.Fuel, Now(tc).First(a => a.Text.StartsWith("Fuel runs short", StringComparison.Ordinal)).Go);
        mine.Treasury.Helium3 = -net * (Alerts.FuelWarnYears + 1); Assert.Null(Warned());
        Assert.All(Now(tc), a => Assert.DoesNotContain("—", a.Text));
    }

    [Fact]
    public void The_marshal_and_the_steward_say_when_the_reserve_stopped_them()
    {
        var (tc, w, me, mine, ctx) = Start();
        var marshal = Give(tc, w, mine, me, ctx, HouseholdSystem.Marshal);
        var steward = Give(tc, w, mine, me, ctx, HouseholdSystem.Steward); var sh = w.Char(steward.HolderId)!; sh.Skills["administration"] = 4;
        mine.Treasury.Credits = 500; mine.Treasury.Materials = 500; mine.Treasury.RareEarths = 200; mine.Treasury.Isotopes = 200;
        steward.Reserve = mine.Treasury.Credits + 1; marshal.Reserve = 100000;   // above the treasury: nothing can be begun, though the treasury could pay
        var plan = tc.Household.StewardPlan(w, mine, ctx);
        Assert.Null(plan.next); Assert.Contains("you set", plan.says);
        mine.Treasury.Helium3 = 0;
        tc.EndTurn();
        Assert.Contains("ought no fuel", marshal.LastReport);
        if (!marshal.LastReport.Contains("Bought no fuel: it needed")) Assert.DoesNotContain("reserve", marshal.LastReport.Split(';')[0]);   // the market refused it, and says why
        else Assert.Contains("the reserve of " + Praetoria.Core.Money.Credits(100000) + " you set stopped me", marshal.LastReport);
        Assert.StartsWith("Began nothing: the", steward.LastReport); Assert.Contains("you set", steward.LastReport); Assert.Contains("stopped me", steward.LastReport);
    }

    [Fact]
    public void A_pool_that_would_lose_its_refill_says_so()
    {
        var p = ActionPools.ForPlayer();
        p.Influence = p.Cap; Assert.Equal("Influence is full: next year's refill is lost", p.FullLine(Pool.Influence));
        p.Influence = p.Cap - 1; Assert.Equal($"Influence is nearly full: 1 of next year's refill of {p.InfluenceRegen} is lost unless some is spent", p.FullLine(Pool.Influence));
        p.Influence = p.Cap - p.InfluenceRegen; Assert.Null(p.FullLine(Pool.Influence));
        p.Agents = p.Cap; Assert.Equal("Agents are full: next year's refill is lost", p.FullLine(Pool.Agents));
        Assert.Equal(new[] { "Agents are full: next year's refill is lost" }, p.FullLines());
        // what is said lost is what the refill loses
        int before = p.Agents, lost = p.LostAtRefill(Pool.Agents); p.Regenerate(); Assert.Equal(before + p.AgentsRegen - lost, p.Agents);
    }

    // ---------------- item 16: a no that stands ----------------

    [Fact]
    public void A_no_for_ten_years_or_for_good_keeps_kin_from_asking_until_it_is_lifted()
    {
        var (tc, w, me, mine, ctx) = Start();
        var c = new Character { Id = "asker", Name = "Test Asker", HouseId = mine.Id, Age = 30, Sex = "male", Ambition = "command_a_fleet", CareerTrack = "military", CareerRank = 1, FatherId = me.Sex == "female" ? "" : me.Id, MotherId = me.Sex == "female" ? me.Id : "" };
        w.Characters[c.Id] = c; mine.Members.Add(c.Id); w.Relationship(c.Id, me.Id).Disposition = 30; c.Skills["tactics"] = 9;
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).First(); fleet.AdmiralId = "";
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id != fleet.Id)) f.AdmiralId = me.Id;
        void Years(int n) { for (int i = 0; i < n; i++) { w.Turn++; tc.Ambitions.Tick(w, tc.Executor, ctx); } }
        // everyone else of the house told not to ask, so that the one under test is the only one who asks: a kin request is not made by another
        // of the house within ten years of the same request (the persona playtest, B-21), and Corvin Castellan, who wants a command, would ask first
        foreach (var o in w.Characters.Values.Where(o => o.HouseId == mine.Id && o.Id != c.Id)) w.WorldCounters[AmbitionSystem.HushKey(o.Id)] = int.MaxValue;
        Years(2); Assert.Equal(AmbitionSystem.Command, c.Pursuit!.Request);
        Assert.Equal($"{Pronoun.He(c)} {Pronoun.Is(c)} free to ask already", new AmbitionCommand(me.Id, AmbitionCommand.Hear, c.Id, tc.Ambitions).Refusal(ctx));
        int regard = w.Relationship(c.Id, me.Id).Disposition;
        Assert.True(tc.Executor.TryExecute(new AmbitionCommand(me.Id, AmbitionCommand.RefuseNever, c.Id, tc.Ambitions), ctx));
        Assert.Equal("", c.Pursuit.Request); Assert.Equal(int.MaxValue, AmbitionSystem.HushedUntil(w, c)); Assert.Equal("told never to ask again", AmbitionSystem.HushSays(w, c));
        Assert.Equal(regard - 8 - AmbitionSystem.NeverRegard, w.Relationship(c.Id, me.Id).Disposition);
        Years(AmbitionSystem.AskEvery * 3); Assert.Equal("", c.Pursuit!.Request);
        // lifted, they ask again when they next would
        Assert.True(tc.Executor.TryExecute(new AmbitionCommand(me.Id, AmbitionCommand.Hear, c.Id, tc.Ambitions), ctx)); Assert.Equal(0, AmbitionSystem.HushedUntil(w, c));
        Years(1); Assert.Equal(AmbitionSystem.Command, c.Pursuit!.Request);
        // for ten years: then it lapses by itself; the no is written once, with how long it stands (the Risen Officer run: "told Dorn no.
        // Kessa Vane told Dorn not to ask again for 10 years.")
        int logged = w.History.Count;
        Assert.True(tc.Executor.TryExecute(new AmbitionCommand(me.Id, AmbitionCommand.RefuseTen, c.Id, tc.Ambitions), ctx));
        var written = w.History.Skip(logged).Select(e => e.Text).Where(t => t.Contains($"told {c.Name}", StringComparison.Ordinal)).ToList();
        Assert.StartsWith($"{me.Name} told {c.Name} no on the command of ", Assert.Single(written));   // what was refused, said with the no
        Assert.Contains($", and to ask for nothing more for {Counted.Years(AmbitionSystem.HushYears)}.", written[0]);
        Assert.Equal(w.Turn + AmbitionSystem.HushYears, AmbitionSystem.HushedUntil(w, c)); Assert.Equal($"told not to ask before year {w.Turn + AmbitionSystem.HushYears}", AmbitionSystem.HushSays(w, c));
        Years(AmbitionSystem.HushYears - 1); Assert.Equal("", c.Pursuit!.Request);
        Years(1 + AmbitionSystem.AskEvery); Assert.Equal(0, AmbitionSystem.HushedUntil(w, c));
        // the report offers both
        var q = Questions.Of(tc, Content).FirstOrDefault(x => x.Key == Questions.Request + ":" + c.Id);
        if (q != null) { Assert.Contains(q.Answers, a => a.Id == "refuse_ten"); Assert.Contains(q.Answers, a => a.Id == "refuse_never"); }
    }

    [Fact]
    public void A_door_shut_for_good_brings_nobody_to_ask_until_it_is_opened()
    {
        var (tc, w, me, mine, ctx) = Start();
        var other = Third(w, mine); var p = new Character { Id = "door_asker", Name = "Test Asker", HouseId = other.Id, Age = 25, Sex = "female" }; w.Characters[p.Id] = p; other.Members.Add(p.Id);
        mine.Petitions.Add(new Petition { PersonId = p.Id, As = HouseholdSystem.Companion, Since = w.Turn });
        Assert.Equal("the door is open already", new HouseholdCommand(me.Id, HouseholdCommand.OpenDoor, "").Refusal(ctx));
        Assert.True(tc.Executor.TryExecute(new HouseholdCommand(me.Id, HouseholdCommand.DeclineNever, p.Id), ctx));
        Assert.Empty(mine.Petitions); Assert.Equal(int.MaxValue, HouseholdSystem.DoorShutUntil(w, mine)); Assert.NotNull(HouseholdSystem.DoorSays(w, mine));
        for (int y = 0; y < 12 && !w.IsDynastyDead && w.Protagonist?.HouseId == mine.Id; y++) { tc.EndTurn(); tc.BeginTurn(); Assert.Empty(mine.Petitions); }
        // the door is the house's: whoever heads it by then opens it (the Old Lion is 68, and may not live the twelve years; persona loop, round 1)
        var head = w.Protagonist!; Assert.Equal(mine.Id, head.HouseId);
        Assert.True(tc.Executor.TryExecute(new HouseholdCommand(head.Id, HouseholdCommand.OpenDoor, ""), ctx)); Assert.Equal(0, HouseholdSystem.DoorShutUntil(w, mine));
        HouseholdSystem.ShutDoor(w, mine, HouseholdSystem.DoorShutYears); Assert.Equal(w.Turn + HouseholdSystem.DoorShutYears, HouseholdSystem.DoorShutUntil(w, mine));
        w.Turn += HouseholdSystem.DoorShutYears; Assert.Equal(0, HouseholdSystem.DoorShutUntil(w, mine));
    }
}
