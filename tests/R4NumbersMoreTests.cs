using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The play-throughs, round 4, the newcomer's and the family player's money: a steward's work foretold at half its cost and a
/// leave to draw on the purse that stood for ten years; a charge left undone with "Every year as last year" on; a budget's surplus beside a
/// purse that could not pay 600; manpower dear at one price and shown at another; a world with nobody on it told it musters nobody and
/// grows; a cost of exotics none were held of; a house's worth that counted a venture of the head's own; dowries short of a purse nobody
/// named; and a pool of actions full for thirty years with no word of what one buys.</summary>
public class R4NumbersMoreTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static string Razor(string name) => File.ReadAllText(Path.Combine(Root, "..", "src", "Web", "Components", name + ".razor"));
    private static string Source(string path) => File.ReadAllText(Path.Combine(Root, "..", "src", "Core", path));

    private static (World w, TurnController tc, House house, Character me) Start(string start = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static bool Do(TurnController tc, World w, ICommand cmd) => tc.Executor.TryExecute(cmd, new CommandContext(w, WorldBuilder.RngFor(w)));
    /// <summary>A steward who will begin a work on a helium-3 deposit, which takes two years, with the treasury as given.</summary>
    private static Character Steward(World w, TurnController tc, House house, Character me, int credits, int reserve = 0)
    {
        me.Age = Math.Min(me.Age, 45);
        var s = new Character { Id = "r4_steward2", Name = "Able Steward", HouseId = house.Id, Age = 30, Sex = "female", CareerTrack = "stewardship" };
        w.Characters[s.Id] = s; house.Members.Add(s.Id); s.Skills["administration"] = 3; w.Relationship(s.Id, me.Id).Disposition = 40;
        house.Treasury.Credits = credits; house.Treasury.Materials = 200;
        var first = w.HoldingsOf(house.Id).OrderBy(h => h.Id, StringComparer.Ordinal).First(); w.Galaxy!.System(first.SystemId)!.Deposits[Resource.Helium3] = 2;
        first.Buildings.Remove("helium_skimmers");
        Assert.True(Do(tc, w, new DelegateCommand(me.Id, HouseholdSystem.Steward, s.Id, reserve)));
        return s;
    }

    // ---------------- the steward's works: both shares, the goods, and the brief ----------------

    [Fact]
    public void The_stewards_report_says_both_shares_and_the_goods_and_the_brief_what_the_steward_means_to_spend()
    {
        Assert.Equal(" (5,000 credits now and 5,000 more as the year turns, of 10,000 in all)", HouseholdSystem.StewardTook(5_000, Array.Empty<string>(), new Resources { Credits = 50 }, new Resources { Credits = 100 }));
        Assert.Equal(" (600 credits and 4 materials now)", HouseholdSystem.StewardTook(600, new[] { "4 materials" }, new Resources { Credits = 6 }, new Resources { Credits = 6 }));

        var (w, tc, house, me) = Start(); var s = Steward(w, tc, house, me, 400);
        var ya = YearAhead.For(tc, Content)!;
        string? means = YearInBrief.StewardMeans(ya.Lines(Resource.Credits).Select(l => (l.What, l.Exact)));
        Assert.NotNull(means); Assert.StartsWith("Of it, your steward means to begin ", means);
        long foretold = ya.Lines(Resource.Credits).Where(l => l.What.StartsWith(HouseholdSystem.StewardLead, StringComparison.Ordinal) || l.What.EndsWith(HouseholdSystem.SecondShareTail, StringComparison.Ordinal)).Sum(l => l.Exact);
        Assert.Contains(Money.SignedExact(foretold), means);   // the steward's work and its second share, together
        Assert.Contains("data-brief-steward", Razor("YearBrief"));
        int projects = w.Projects.Count; long had = house.Treasury.Total;
        tc.EndTurn();
        var begun = w.Projects.Skip(projects).First(p => p.OwnerId == house.Id && p.TurnsTotal > 1);
        string report = house.Duty(HouseholdSystem.Steward)!.LastReport;
        Assert.Contains("more as the year turns", report);
        Assert.Contains("in all", report);
        // the Council's plan says both shares, not "paid by the year as it rises" of a work the year pays in full
        Assert.Contains("HouseholdSystem.StewardSays", Razor("CouncilPanel"));
    }

    // ---------------- the steward and your purse: a leave for one work ----------------

    [Fact]
    public void A_leave_given_for_one_work_is_spent_on_it_its_draw_is_foretold_with_the_purse_and_moved_once()
    {
        var (w, tc, house, me) = Start(); Steward(w, tc, house, me, 10, reserve: 10);   // the treasury at the reserve: nothing begun without the purse
        house.Treasury.Materials = 12;   // enough for the skimmers, not for a power plant, which takes no credits
        me.Purse = 3000;
        string? work = tc.Household.PurseWouldHelpFor(w, house, new CommandContext(w, WorldBuilder.RngFor(w)));
        Assert.NotNull(work);
        Assert.True(Do(tc, w, new WealthCommand(me.Id, WealthCommand.PurseLeave, work!, "on")));
        Assert.Equal(me.Id, house.PurseLeaveOf); Assert.Equal(work, house.PurseLeaveFor);
        var ya = YearAhead.For(tc, Content)!;
        var (what, draw) = Assert.Single(ya.PurseDraws);
        Assert.Contains(PurseBook.Ahead(w, me, Content, tc.Economy, ya), l => l.What.StartsWith(PurseBook.StewardDrawLead, StringComparison.Ordinal) && l.By == -draw && l.Part == TurnStages.StewardPart);
        // the year ahead names the draw with the work, which the purse more than pays for in its first year
        Assert.Contains(ya.Works, x => x.what.StartsWith(HouseholdSystem.StewardLead, StringComparison.Ordinal) && x.what.EndsWith($", drawing {Money.Show(draw)} from your purse toward it", StringComparison.Ordinal));
        Assert.Contains(HouseholdSystem.StewardSays(ya.Works, null).says, l => l.Contains("which leaves the treasury"));
        int foretoldWorks = ya.Works.Count(x => x.what.StartsWith(HouseholdSystem.StewardLead, StringComparison.Ordinal)), projects = w.Projects.Count;
        int purse = me.Purse;
        tc.EndTurn();
        // and only what the steward truly begins is foretold: a second work on materials the first one's site will want was not begun
        Assert.Equal(foretoldWorks, w.Projects.Skip(projects).Count(p => p.OwnerId == house.Id));
        Assert.Contains($"drew {Money.Show(draw)} from your purse toward it", house.Duty(HouseholdSystem.Steward)!.LastReport);   // what was foretold is what was drawn
        Assert.True(me.Purse <= purse - draw + 50, "the purse paid the draw");
        Assert.Equal("", house.PurseLeaveOf); Assert.Equal("", house.PurseLeaveFor);   // spent on the work it was given for
        Assert.Contains("which is spent", house.Duty(HouseholdSystem.Steward)!.LastReport);
        tc.BeginTurn();
        var year = PurseBook.Accounts(w);
        if (year != null) { Assert.Equal(draw, year.IntoTreasury); Assert.Equal(0, year.FromTreasury); Assert.Equal(0, year.Besides); }   // moved once, and foretold
        // a standing leave is the Purse tab's, and says it stands
        Assert.Contains("every year until you take the leave back here", Razor("WealthPanel"));
    }

    [Fact]
    public void Under_a_leave_for_one_work_the_steward_draws_nothing_toward_another()
    {
        var house = new House { Id = "h", PurseLeaveFor = "began Patronage Office on The Spire" };
        Assert.Equal(0, HouseholdSystem.PurseFor(house, "began Bank on The Spire", 50));
        Assert.Equal(50, HouseholdSystem.PurseFor(house, "began Patronage Office on The Spire", 50));
        house.PurseLeaveFor = ""; Assert.Equal(50, HouseholdSystem.PurseFor(house, "began Bank on The Spire", 50));
    }

    // ---------------- the household unpaid, and the keep's name ----------------

    [Fact]
    public void The_household_unpaid_is_said_to_be_the_treasurys_with_what_it_held_and_the_purse_tab_names_the_keep()
    {
        var (w, tc, house, me) = Start();
        string says = HouseholdSystem.UnpaidSays(w, house);
        Assert.Contains("paid from the treasury as the year turns", says); Assert.Contains("before the year's income comes in", says);
        Assert.Contains("HouseholdSystem.UnpaidSays", File.ReadAllText(Path.Combine(Root, "..", "src", "Web", "Components", "HouseholdPanel.razor")));
        string purse = Razor("WealthPanel");
        Assert.Contains("TurnStages.StipendsLead", purse); Assert.Contains("paid from the treasury, not the purse", purse);
    }

    // ---------------- a great office's charge ----------------

    [Fact]
    public void A_charge_left_undone_is_told_with_why_every_year_as_last_year_did_not_carry_it()
    {
        var (w, tc, house, me) = Start();
        w.Offices.RemoveAll(o => o.OfficeId == "treasurer" || o.CharacterId == me.Id);
        w.Offices.Add(new OfficeHolding { OfficeId = "treasurer", HouseId = me.HouseId, CharacterId = me.Id, SinceTurn = w.Turn });
        w.OfficeWork.RemoveAll(b => b.Kind == LadderSystem.Charge); LadderSystem.Tick(w, Content.Offices, Content.Policies);
        Assert.NotNull(LadderSystem.DutyOf(w, me.Id, LadderSystem.Charge));
        Assert.False(LadderSystem.Standable(LadderSystem.Charge));
        int legit = house.Legitimacy;
        tc.EndTurn();
        Assert.Contains(w.News, n => n.Text.StartsWith("Your charge as ", StringComparison.Ordinal) && n.Text.Contains("went undone last year") && n.Text.Contains("does not carry it"));
        Assert.Contains("@LadderSystem.ChargeEachYear", Razor("DutiesPanel"));
        Assert.Contains("Every year as last year", LadderSystem.ChargeEachYear);
    }

    // ---------------- the Treasurer and the capital's purse ----------------

    [Fact]
    public void The_capitals_purse_is_named_with_whose_it_is_and_the_surplus_is_a_reckoning()
    {
        var (w, _, _, _) = Start(); var chair = RegionSystem.CapitalHolder(w)!;
        string short_ = LadderSystem.PurseShort(w, 6);
        Assert.Contains(chair.Name, short_); Assert.Contains("does not hold 600 credits", short_); Assert.Contains("a reckoning", short_);
        var b = new OfficeBusiness { Matter = "budget:30|0|0|0|0|4" };
        Assert.Contains("over on the books, which is a reckoning, not coin in the capital's purse", LadderSystem.BudgetSays(b));
    }

    // ---------------- dear on the Exchange, at the price the Exchange shows ----------------

    [Fact]
    public void A_good_dear_on_the_exchange_is_said_at_the_price_shown_and_men_with_what_hiring_one_out_fetches()
    {
        var (w, _, _, _) = Start();
        var gd = Content.Market.Good(Resource.Manpower)!; var gs = w.Market!.Good(gd.Id)!;
        gs.Price = gd.Base * 3;
        string says = Alerts.PriceSpikeSays(w, Content.Market, gd, gs);
        Assert.Contains($"at {Math.Round(MarketSystem.PriceOf(w, Content.Market, gd.Id) / gd.Base * 100):0}% of its usual price", says);
        Assert.Contains("Hired out, a man fetches", says);
    }

    // ---------------- worlds with nobody on them ----------------

    [Fact]
    public void Worlds_with_no_citizens_are_not_called_no_world_and_are_not_told_they_grow()
    {
        var (w, _, house, _) = Start();
        foreach (var h in w.HoldingsOf(house.Id)) h.Population = 0;
        Assert.StartsWith("Your worlds have no citizens to muster from", Economy.MusterSays(w, house.Id, 20));
        var law = Content.Policies.Laws.First(l => l.Options.Any(o => o.Id == "homesteads"));
        var homesteads = law.Option("homesteads")!; var cur = law.Options.First(o => o.Effects.GetValueOrDefault("pop_growth") == 0);
        Assert.DoesNotContain("would grow", SenateActs.ToHouse(w, house, cur, homesteads, Content.Offices));
        w.HoldingsOf(house.Id).First(h => h.IsPlanet).Population = 5;
        Assert.Contains("the people of your one world would grow", SenateActs.ToHouse(w, house, cur, homesteads, Content.Offices));
        Assert.Contains("clears nothing once its dues are paid", Razor("HouseScreen"));
    }

    // ---------------- a cost of goods none are held of ----------------

    [Fact]
    public void A_good_a_choice_takes_is_said_as_far_as_the_stores_hold_it()
    {
        Assert.Equal("exotics 0, none to take", ChoiceStakes.GoodSays(Resource.Exotics, -2, 0));
        Assert.Equal("exotics −1, all you have", ChoiceStakes.GoodSays(Resource.Exotics, -2, 1));
        Assert.Equal("−2 exotics", ChoiceStakes.GoodSays(Resource.Exotics, -2, 5));
        Assert.Equal("+2 exotics", ChoiceStakes.GoodSays(Resource.Exotics, 2, 0));
        // the find is sold, not the house's own exotics with it
        var find = Content.Events.Single(e => e.Id == "the_exotic_find").Choices.Single(c => c.Id == "sell_to_collector");
        Assert.DoesNotContain(find.Effects, e => e is Praetoria.Core.Events.AdjustResourceEffect r && r.ResourceKey == Resource.Exotics);
    }

    // ---------------- what the next rank asks, and what a building does ----------------

    [Fact]
    public void The_legitimacy_tooltip_says_what_else_the_rank_asks_and_a_building_says_what_it_does_on_the_estate()
    {
        Assert.Contains("It is asked for on Senate, Offices", Razor("HouseScreen"));
        Assert.Contains("BuildYields.Does(bdef, c.Trade", Razor("HouseScreen"));
        var office = Content.Holdings.Building("patronage_office")!;
        Assert.StartsWith("Opens your own market", BuildYields.Does(office, Content.Trade));
        Assert.Contains("BuildYields.Does(d, G.Content!.Trade, level)", File.ReadAllText(Path.Combine(Root, "..", "src", "Web", "Components", "SystemPanel.razor")));
    }

    // ---------------- a venture of one's own is not the house's worth ----------------

    [Fact]
    public void A_venture_settled_on_one_of_the_house_is_not_counted_in_the_houses_worth()
    {
        var (w, tc, house, me) = Start();
        var b = w.BusinessesOf(house.Id).FirstOrDefault(x => x.CompanyId.Length == 0);
        if (b == null) { b = FoundBusinessCommand.Open(w, house, Content.Businesses.Def("trading_company")!, w.Galaxy!.System(w.HoldingsOf(house.Id).First().SystemId)!); b.Founded = w.Turn - 1; }
        int before = Wealth.Of(w, house, Content.Holdings, Content.Businesses, tc.Economy);
        int worth = tc.Economy.VentureWorth(w, b);
        b.HeldById = me.Id;
        Assert.Same(me, VentureSystem.HolderOf(w, b));
        Assert.Equal(before - worth, Wealth.Of(w, house, Content.Holdings, Content.Businesses, tc.Economy));
    }

    // ---------------- the ranks say their measure ----------------

    [Fact]
    public void The_chronicle_says_its_rank_is_in_wealth()
    {
        string src = Source(Path.Combine("Presentation", "ChronicleBook.Chapters.cs"));
        Assert.Contains("of the houses in wealth", src);
        Assert.DoesNotContain("of the houses, as it did", src);
    }

    // ---------------- dowries ----------------

    [Fact]
    public void A_dowry_short_says_whose_purse_and_what_each_put_and_a_refusal_says_what_the_house_can_raise()
    {
        var bride = new Character { Id = "b", Name = "Dorrit Serval", Sex = "female" };
        Assert.Equal("Dorrit Serval 300 of her own, your purse 1,000 and the treasury 1,100, all it held then", CourtshipSystem.DowryFound(bride, new CourtshipSystem.DowryPay(32, 3, 10, 11)));
        Assert.Equal("the treasury nothing, for it held nothing then", CourtshipSystem.DowryFound(bride, new CourtshipSystem.DowryPay(32, 0, 0, 0)));
        string src = Source(Path.Combine("Systems", "CourtshipSystem.cs"));
        Assert.Contains("the house cannot pay such a dowry: {Money.Credits(asked)}, and it can raise {Money.Show(raise.Paid)} of it now", src);
    }

    // ---------------- a treasury action, and what it buys ----------------

    [Fact]
    public void A_full_pool_of_treasury_actions_says_what_one_buys()
    {
        var p = new ActionPools { Treasury = 6, TreasuryRegen = 2 };
        string line = p.FullLine(Pool.Treasury)!;
        Assert.StartsWith("Treasury actions are full: next year's refill is lost", line);
        Assert.Contains("fleet order", line); Assert.Contains("building and the market never spend one", line);
        Assert.Equal("Influence is full: next year's refill is lost", new ActionPools { Influence = 6, InfluenceRegen = 2 }.FullLine(Pool.Influence));
    }
}
