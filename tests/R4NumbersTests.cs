using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The play-throughs, round 4: numbers and facts that disagree. The Dues said "changes no yield" and took 100 off the year; a
/// favour taken "as a vote" was called in for 1,500 credits; the steward stood 27th in wealth beside the header's 8th; "you can change
/// 8" laws with 1 influence; a free company's 400 a hull came to 1,200 against a price of 1,000; the first year of a war booked levies no
/// forecast had; a posting ashore was offered to one who had just taken a fleet; a want held was still wanted.</summary>
public class R4NumbersTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static string Razor(string name) => File.ReadAllText(Path.Combine(Root, "..", "src", "Web", "Components", name + ".razor"));

    private static (World w, TurnController tc, House house, Character me) Start(string start = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static bool Do(TurnController tc, World w, ICommand cmd) => tc.Executor.TryExecute(cmd, new CommandContext(w, WorldBuilder.RngFor(w)));

    // ---------------- the Dues: what they do to the year, in figures ----------------

    [Fact]
    public void The_Dues_say_what_each_posture_does_to_the_year_in_figures()
    {
        var law = Content.Policies.Laws.Single(l => l.TaxPolicy);
        string Says(string option) => CourtProjection.Effects(CourtProjection.OptionEffects(law, law.Option(option)!, Content.Holdings));
        var lenient = Content.Holdings.Tax("lenient")!; var harsh = Content.Holdings.Tax("harsh")!;
        Assert.Contains($"{Money.Signed(lenient.CreditsBonus)} credits a world and station", Says("lenient"));
        Assert.Contains($"{Counted.Signed(lenient.UnrestDrift)} unrest a year", Says("lenient"));
        Assert.Contains($"prosperity settles {-lenient.CreditsBonus * 4} higher", Says("lenient"));   // as Economy.ProsperityWhy counts the dues
        Assert.Contains($"{Money.Signed(harsh.CreditsBonus)} credits a world and station", Says("harsh"));
        Assert.Contains($"prosperity settles {harsh.CreditsBonus * 4} lower", Says("harsh"));
        Assert.StartsWith("changes no yield", Says("normal"));   // the custom is what the others are measured from

        // the Laws screen's own card says the same: no option of the Dues off the custom says it changes nothing
        var (_, tc, _, _) = Start();
        var card = CourtProjection.Build(tc, Content).Chancery!.Laws.Single(l => l.Id == law.Id);
        Assert.All(card.Options.Where(o => o.Id != law.DefaultOption.Id), o => Assert.DoesNotContain("changes no yield", o.Effects));
    }

    [Fact]
    public void The_laws_one_can_change_are_counted_together_not_one_at_a_time()
    {
        var (_, tc, _, _) = Start();
        var ch = CourtProjection.Build(tc, Content).Chancery!;
        var free = ch.Laws.Where(l => l.Held && l.CooldownLeft == 0).Select(l => l.Cost).OrderBy(c => c).ToList();
        Assert.True(free.Count >= 2, "the head holds laws to change");
        var one = ch with { InfluencePool = free[0] };
        Assert.Equal(1, one.Changeable);   // with the influence for the cheapest, one law, not every law that costs no more than the whole pool
        Assert.Equal(free.Count, (ch with { InfluencePool = free.Sum() }).Changeable);
        Assert.Equal(0, (ch with { InfluencePool = 0 }).Changeable);
        Assert.Contains("changeable = ch?.Changeable", Razor("LawsScreen"));
    }

    // ---------------- a favour: every way it is called in, said the same everywhere ----------------

    [Fact]
    public void A_favour_owed_says_every_way_it_is_called_in_where_it_is_taken_and_in_the_Promises()
    {
        var (w, _, house, _) = Start();
        var grantor = w.Houses.Values.Where(h => h.Id != house.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var world = w.HoldingsOf(house.Id).First(h => h.IsPlanet);
        string coin = WealthSystem.CoinCallSays(0);
        Assert.Contains(WealthSystem.CalledInSays(coin), Patronage.Says(w, grantor, world, Content.Holdings));
        Assert.Contains("short of coin", WealthSystem.CalledInSays(coin)); Assert.Contains("your vote on the next motion", WealthSystem.CalledInSays(coin));

        WealthSystem.OweFor(w, house.Id, grantor.Id);
        var owed = Obligations.Of(w, Content).Single(o => o.HouseId == grantor.Id && o.Kind == Obligations.YouOwe);
        Assert.Contains(WealthSystem.CalledInSays(Money.Credits(WealthSystem.CoinCall(w, house.Id, grantor.Id))), owed.Status);

        // called in for coin, the Promises say so, not "not called in yet"
        w.WorldCounters[DealingsSystem.CalledKey(house.Id, grantor.Id)] = w.Turn;
        var called = Obligations.Of(w, Content).Single(o => o.HouseId == grantor.Id && o.Kind == Obligations.YouOwe);
        Assert.StartsWith("Called in for coin", called.Status); Assert.Contains(Money.Credits(WealthSystem.CoinCall(w, house.Id, grantor.Id)), called.Status);
    }

    // ---------------- one word, one meaning ----------------

    [Fact]
    public void The_Military_window_calls_raiders_and_houses_at_war_foes_and_keeps_hostile_for_regard()
    {
        string mil = Razor("MilitaryScreen");
        Assert.DoesNotContain("none of them hostile", mil); Assert.DoesNotContain("Nothing hostile", mil); Assert.DoesNotContain("hostile sail", mil);
        Assert.Contains("none of them a foe", mil); Assert.Contains("No foe near", mil);
    }

    [Fact]
    public void A_house_without_a_voice_is_told_its_seats_vote_and_the_Orders_count_seats_not_voice()
    {
        var (w, _, house, me) = Start("the_new_man", 3);
        if (!OrderSystem.Seated(w, house))
        {
            var (says, state) = LadderSystem.SeatLine(w, Content.Titles, Content.Careers, me);
            Assert.Equal("unseated", state); Assert.Contains("votes with its seats", says); Assert.Contains("no voice in the Senate", says); Assert.DoesNotContain("no seat", says);
        }
        Assert.DoesNotContain("adds to the house's voice", Razor("OrdersPanel"));
    }

    [Fact]
    public void An_officer_who_takes_a_fleet_has_the_years_posting_ashore_struck()
    {
        var (w, tc, house, me) = Start();
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.Company.Length == 0 && !f.Office).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        var officer = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != me.Id && c.Age >= 18 && !w.Fleets.Values.Any(f => f.AdmiralId == c.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        officer.CareerTrack = "military"; officer.CareerRank = LadderSystem.PostingRank;
        Assert.True(LadderSystem.Ashore(w, officer));
        w.OfficeWork.Add(new OfficeBusiness { Id = $"{LadderSystem.Posting}_{w.Turn}_{officer.Id}", RungId = LadderSystem.Posting, HolderId = officer.Id, Kind = LadderSystem.Posting, Turn = w.Turn });
        house.Treasury.Credits = Math.Max(house.Treasury.Credits, 50); w.PoolsFor(me.Id).Agents = Math.Max(w.PoolsFor(me.Id).Agents, 3);
        var assign = new AssignAdmiralCommand(me.Id, fleet.Id, officer.Id);
        Assert.True(Do(tc, w, assign), assign.Refusal(new CommandContext(w, WorldBuilder.RngFor(w))) ?? "refused");
        Assert.Equal(officer.Id, fleet.AdmiralId);
        Assert.DoesNotContain(w.OfficeWork, b => b.Kind == LadderSystem.Posting && b.HolderId == officer.Id && b.Turn == w.Turn);
    }

    // ---------------- one price for a thing in one sum ----------------

    [Fact]
    public void Men_in_store_are_worth_what_hiring_them_out_fetches_glut_and_all()
    {
        var (w, _, house, _) = Start();
        w.WorldCounters[HireOut.GlutKey] = HireOut.Depth;   // the brokers have men on their hands: they pay half
        double fetch = Wealth.FetchOf(w, house.Id, Resource.Manpower, Content.Trade, Content.Holdings);
        Assert.Equal(HireOut.UnitPrice(w, Content.Trade.Market, 1), fetch, 6);
        Assert.True(fetch < Economy.WorthOf(w, Resource.Manpower) * Economy.HirePct / 100.0);
        string ledger = Razor("HouseScreen");
        Assert.Contains("at what they would fetch: @Money.Exact(storesWorth)", ledger); Assert.DoesNotContain("together, at this year's prices", ledger);
    }

    [Fact]
    public void The_steward_ranks_the_house_in_wealth_as_the_header_does()
    {
        var (w, tc, house, _) = Start();
        house.Treasury.Credits = Math.Max(house.Treasury.Credits, 100); house.Debt = 0; w.Sieges.Clear();
        foreach (var h in w.HoldingsOf(house.Id).Where(h => h.IsPlanet)) h.Prosperity = Math.Max(h.Prosperity, 60);
        house.Wealth = 0;   // the year-open reckoning, last of all: the header ranks the house as it stands now
        var steward = AdvisorReports.Build(w, Content, YearAhead.For(tc, Content), tc.Economy).Single(a => a.Seat == "Steward");
        int rank = OverTime.WorthNow(w, Content, tc.Economy).Rank;
        Assert.Contains($"stand {OverTime.Ordinal(rank)} in wealth among", steward.Line);
    }

    [Fact]
    public void A_cost_in_all_names_every_part_and_a_sale_says_the_keep_it_takes()
    {
        Assert.Equal("2,300 credits and 13 materials in all", CourtProjection.InAll(new Resources { Credits = 23, Materials = 13 }));
        Assert.Contains("CourtProjection.InAll(def.Cost)", Razor("ExchangeVentures"));

        var (w, _, house, _) = Start();
        var sale = HouseValue.Of(w, Content.Trade, house.Id, new Resources(), new Resources { Credits = -1, Helium3 = 3 }, Content.Holdings);
        Assert.EndsWith($"less the {Money.Credits(1)} it costs a year", sale.Says);
    }

    // ---------------- forecasts include what the game already knows will be spent ----------------

    [Fact]
    public void The_first_year_of_a_war_foretells_the_levies_the_provinces_will_send()
    {
        var (w, tc, house, me) = Start("the_old_lion", 11);
        var oriel = w.Houses.Values.First(h => h.Name == "House Oriel");
        Assert.True(Do(tc, w, new DeclareWarCommand(me.Id, oriel.Id, Content.Fleets)));
        var coming = ProvinceSystem.LeviesComing(w, Content.Holdings, house.Id);
        Assert.NotEmpty(coming);
        var ya = YearAhead.For(tc, Content)!;
        foreach (var (name, _, _) in coming) Assert.Contains(ya.Ledger.Lines, l => l.Kind == "fleet" && l.Source == name);
        tc.EndTurn(); tc.BeginTurn();
        var levies = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.LevyOf.Length > 0).Select(f => f.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.NotEmpty(levies);
        Assert.All(levies, n => Assert.Contains(n, coming.Select(c => c.Name)));   // each by the name the turn gave it (one may be lost in the turn's fighting)
        Assert.DoesNotContain(TurnStages.Besides(w, 0), l => l.What.StartsWith("The fleets cost more than foretold", StringComparison.Ordinal));
    }

    [Fact]
    public void A_work_the_steward_begins_has_its_second_share_foretold_with_the_sites()
    {
        var (w, tc, house, me) = Start();
        me.Age = Math.Min(me.Age, 45);
        var s = new Character { Id = "r4_steward", Name = "Able Steward", HouseId = house.Id, Age = 30, Sex = "female", CareerTrack = "stewardship" };
        w.Characters[s.Id] = s; house.Members.Add(s.Id); s.Skills["administration"] = 3; w.Relationship(s.Id, me.Id).Disposition = 40;
        // a deposit of helium-3 under the first world: a work on a deposit comes first, and takes two years
        house.Treasury.Credits = 400; house.Treasury.Materials = 200;
        var first = w.HoldingsOf(house.Id).OrderBy(h => h.Id, StringComparer.Ordinal).First(); w.Galaxy!.System(first.SystemId)!.Deposits[Resource.Helium3] = 2;
        first.Buildings.Remove("helium_skimmers");
        Assert.True(Do(tc, w, new DelegateCommand(me.Id, HouseholdSystem.Steward, s.Id, 50)));
        var ya = YearAhead.For(tc, Content)!;
        var means = ya.Works.Select(x => x.what).ToList();
        Assert.Contains(means, m => m.StartsWith(HouseholdSystem.StewardLead, StringComparison.Ordinal));
        int projects = w.Projects.Count;
        tc.EndTurn();
        Assert.Contains(w.Projects.Skip(projects), p => p.OwnerId == house.Id && p.TurnsTotal > 1);   // the steward began a work of more than a year
        // every work the steward began that takes more than a year had its next share foretold, among the sites
        foreach (var p in w.Projects.Skip(projects).Where(p => p.OwnerId == house.Id && p.TurnsTotal > 1))
            Assert.Contains(means, m => m.StartsWith("building ", StringComparison.Ordinal) && m.EndsWith("its second share as the year turns", StringComparison.Ordinal) && TurnStages.ForetoldPartOf(m) == "sites");
        tc.BeginTurn();
        Assert.DoesNotContain(TurnStages.Besides(w, 0), l => l.What.StartsWith("The building sites took more than foretold", StringComparison.Ordinal));
    }

    // ---------------- the Undo says a law by its name ----------------

    [Fact]
    public void The_Undo_says_a_law_and_its_setting_by_their_names()
    {
        var (w, _, house, me) = Start();
        Assert.Equal("set The Dues to Lenient dues", CommandWords.Of(w, Content, new EnactLawCommand(me.Id, "tithe", "lenient", Content.Policies)));
        Assert.Equal("set The Dues to Harsh dues", CommandWords.Of(w, Content, new SetTaxPolicyCommand(me.Id, "harsh", Content.Holdings)));
        var local = Content.Policies.Local.Laws.First(); var option = local.Options.First(o => !o.Default); var world = w.HoldingsOf(house.Id).First(h => h.IsPlanet);
        Assert.Equal($"set {local.Name} on {world.Name} to {option.Name}", CommandWords.Of(w, Content, new SetLocalLawCommand(me.Id, world.Id, local.Id, option.Id, Content.Policies)));
        var kin = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id);
        Assert.Equal($"buy a town house for {kin.Name}", CommandWords.Of(w, Content, new TownHouseCommand(me.Id, kin.Id, false)));
    }

    // ---------------- what the people of the house want ----------------

    [Fact]
    public void The_Ambitions_list_who_wants_something_before_they_set_out_as_the_Household_does()
    {
        var (w, _, house, _) = Start();
        var wanting = AmbitionSystem.Members(w, house).Where(c => c.Ambition.Length > 0).ToList();
        Assert.NotEmpty(wanting);
        var waiting = AmbitionSystem.Waiting(w, house);
        Assert.Equal(wanting.Where(c => c.Pursuit == null).Select(c => c.Id), waiting.Select(c => c.Id));
        Assert.All(waiting, c => Assert.Contains("year's end", AmbitionSystem.WaitingSays(w, c)));
        Assert.Contains("AmbitionSystem.Waiting(w, house)", Razor("AmbitionsPanel"));
    }

    [Fact]
    public void One_who_wants_a_command_and_holds_one_is_said_to_hold_it()
    {
        var (w, _, house, me) = Start();
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.Company.Length == 0 && !f.Office).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        var kin = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != me.Id && c.Age >= 18 && !w.Fleets.Values.Any(f => f.AdmiralId == c.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        kin.Ambition = "command_a_fleet";
        Assert.Equal("wants " + AmbitionSystem.Wants("command_a_fleet", kin), AmbitionSystem.WantsNow(w, kin, kin.Ambition));
        fleet.AdmiralId = kin.Id;
        string now = AmbitionSystem.WantsNow(w, kin, kin.Ambition);
        Assert.StartsWith($"{Pronoun.Verb(kin, "command", "commands")} {fleet.Name}", now); Assert.Contains("own after", now); Assert.DoesNotContain("wants", now);
        Assert.Contains("AmbitionSystem.WantsNow(w, pc, pc.Ambition)", Razor("HouseScreen"));
    }
}
