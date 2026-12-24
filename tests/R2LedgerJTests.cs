using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 2, brief J (the ledger and the accounts): every credit that moves between the year's start and its end
/// is a named line of the book, with its cause; the charters, the loans owed to the house, the purse's half, the year-end check and the
/// stalled site, the kept year ahead, the charts' one worth, early repayment and the steward's theft.</summary>
public class R2LedgerJTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc) Start(string scenario, ulong seed = 1)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        return (w, new TurnController(w, Content));
    }
    private static void AnswerAll(TurnController tc, IEnumerable<BriefingItem> items) { foreach (var i in items) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id); }
    /// <summary>Opens the first year and plays so many whole years, the first choice taken at every event; the turn is left open.</summary>
    private static (World w, TurnController tc) Play(string scenario, int years, ulong seed = 1)
    {
        var (w, tc) = Start(scenario, seed); var reports = tc.BeginTurn();
        for (int y = 0; y < years && !w.IsDynastyDead; y++) { AnswerAll(tc, reports); tc.EndTurn(); if (w.IsDynastyDead) break; reports = tc.BeginTurn(); }
        AnswerAll(tc, reports);
        return (w, tc);
    }
    private static House Mine(World w) => w.House(w.Protagonist!.HouseId)!;
    private static CommandContext Ctx(World w) => new(w, WorldBuilder.RngFor(w));

    // ---------------------------------------------------------------- J-01, J-02: every besides line by its cause

    /// <summary>The soak: six starts, twenty years each, and no line of the year's turn besides is a catch-all above 50 credits without its
    /// parts; every part the top bar foretold that came out otherwise says why, line by line, adding up to its row; the purse's besides are
    /// named too (a step in the service, a legacy).</summary>
    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_new_man")]
    [InlineData("the_fallen_house")]
    [InlineData("the_circling_heir")]
    [InlineData("the_risen_officer")]
    [InlineData("the_imperial_court")]
    public void EveryCreditOfTheTurn_IsANamedLine(string scenario)
    {
        var (w, tc) = Start(scenario); var reports = tc.BeginTurn(); int checkedYears = 0;
        for (int y = 0; y < 20 && !w.IsDynastyDead; y++)
        {
            AnswerAll(tc, reports); tc.EndTurn(); if (w.IsDynastyDead) break; reports = tc.BeginTurn();
            var acc = YearInBrief.Accounts(w, Resource.Credits); if (acc == null) continue;
            var besides = TurnStages.Besides(w, acc.Besides);
            Assert.Equal(acc.Besides, besides.Sum(l => l.By));
            var loose = TurnStages.Unnamed(besides).ToList();
            Assert.True(loose.Count == 0, $"{scenario}, year {w.Turn - 1}: " + string.Join("; ", loose.Select(u => $"{u.What} {u.By}")));
            foreach (var l in besides.Where(l => l.Parts.Count > 0)) Assert.Equal(l.By, l.Parts.Sum(p => p.By));
            foreach (var it in TurnStages.Items(w).Where(i => i.Changes.Count > 0))
            {
                Assert.Equal(it.Off, it.Changes.Sum(c => c.By));
                Assert.DoesNotContain(it.Changes, c => c.What == TurnStages.UnnamedSays && Math.Abs(c.By) > TurnStages.Loose);
            }
            if (PurseBook.Accounts(w) is { } p) Assert.DoesNotContain(TurnStages.PurseBesides(w, p.Besides), l => l.What == TurnStages.RestSays);
            checkedYears++;
        }
        Assert.True(checkedYears >= 10, $"{scenario}: only {checkedYears} years were checked");
    }

    /// <summary>Two things change between the forecast and the booking (a world's prosperity falls and a venture is enlarged): the standing
    /// ledger's row has two named items, each with why, and they add up to the row (J-01).</summary>
    [Fact]
    public void TwoChanges_AreTwoNamedItems_ThatSumToTheRow()
    {
        var (w, tc) = Play("the_old_lion", 1); var house = Mine(w);
        var world = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        // a trading company of the house on another house's world, so the two changes are two lines of the ledger
        var site = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != house.Id && h.OwnerId.Length > 0 && !w.AtWar(house.Id, h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var venture = new Business { Id = "biz_j01", Name = "J-01 Trading Company", OwnerId = house.Id, Kind = "trading_company", SystemId = site.SystemId, Level = 1, Founded = w.Turn };
        w.Businesses[venture.Id] = venture;
        tc.EndTurn();
        world!.Prosperity = Math.Max(0, world.Prosperity - 40); venture!.Level += 1;   // after the forecast, before the booking
        tc.BeginTurn();
        var income = TurnStages.Items(w).Single(i => i.Key == "income");
        Assert.Contains(income.Changes, c => c.What.StartsWith(world.Name, StringComparison.Ordinal) && c.What.Contains("prosperity of its world went from") && c.By < 0);
        Assert.Contains(income.Changes, c => c.What.StartsWith(venture.Name, StringComparison.Ordinal) && c.What.Contains($"enlarged to level {venture.Level}") && c.By > 0);
        Assert.Equal(income.Off, income.Changes.Sum(c => c.By));
        // the besides row of the year's book has the same items as its parts
        var acc = YearInBrief.Accounts(w, Resource.Credits)!;
        var row = TurnStages.Besides(w, acc.Besides).Single(l => l.What == TurnStages.DiffSays("income", l.By));
        Assert.Equal(income.Changes.Select(c => c.What).OrderBy(s => s), row.Parts.Select(p => p.What).OrderBy(s => s));
    }

    /// <summary>A difference of a cost is said as one, its sign in words: "The fleets cost less than foretold", never "The fleets' keep +200" (J-02).</summary>
    [Fact]
    public void ACostsDifference_SaysWhichWay()
    {
        Assert.Equal("The fleets cost less than foretold", TurnStages.DiffSays("upkeep", 200));
        Assert.Equal("The fleets cost more than foretold", TurnStages.DiffSays("upkeep", -200));
        Assert.Equal("The standing ledger brought less than foretold", TurnStages.DiffSays("income", -980));
        Assert.Equal("The Dorne Levy cost 25 less than foretold: the laws on the fleets' keep went from 0% to −25%",
            BookCauses.Says("The Dorne Levy", -100, -75, 25, false, false, new[] { "the laws on the fleets' keep went from 0% to −25%" }));
    }

    // ---------------------------------------------------------------- J-03: one figure for a post's pay

    [Fact]
    public void APostsPay_IsOneFigure_OnTheCardAndInTheBook()
    {
        var (w, _) = Play("the_old_lion", 1); var house = Mine(w);
        if (!house.Duties.Any())
        {
            var who = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != w.ProtagonistId && c.Age >= HouseholdSystem.Adult);
            house.Duties.Add(new Duty { Role = "steward", HolderId = who.Id, Since = w.Turn });
        }
        var keeps = HouseAccounts.Keeps(w, house);
        int posts = HouseholdSystem.PostsHeld(w, house);
        Assert.True(posts > 0, "the old lion's house has no post held");
        var stipends = keeps.Single(k => k.what.StartsWith(TurnStages.StipendsLead, StringComparison.Ordinal));
        Assert.Equal(posts * HouseholdSystem.PostPay(house), stipends.cost.Credits);
        Assert.Contains($"at {Money.Show(HouseholdSystem.PostPay(house))}", stipends.what);
        int kept = keeps.Where(k => k.what == TurnStages.HouseholdKeepLead || k.what.StartsWith(TurnStages.StipendsLead, StringComparison.Ordinal)).Sum(k => k.cost.Credits);
        Assert.Equal(HouseholdSystem.Keep(w, house), kept);
        Assert.Equal(HouseholdSystem.Keep(w, house), HouseholdSystem.TakenInKeep(w, house) + posts * HouseholdSystem.PostPay(house));
    }

    // ---------------------------------------------------------------- J-04: a charter paid is its own line

    [Fact]
    public void ACharterPaid_IsItsOwnLine_InTheLedgerAndTheYearAhead()
    {
        var (w, tc) = Play("the_new_man", 1); var house = Mine(w); var eco = tc.Economy!;
        // a venture of the house on a world another house holds pays that house its charter
        var b = w.BusinessesOf(house.Id).Where(b => b.CompanyId.Length == 0).OrderBy(b => b.Id, StringComparer.Ordinal).First();
        var other = TheHouses.Of(w).First(h => h.Id != house.Id && w.HoldingsOf(h.Id).Any(x => x.IsPlanet));
        if (eco.CharterPaid(w, b) == 0) b.SystemId = w.HoldingsOf(other.Id).Where(x => x.IsPlanet).OrderBy(x => x.Id, StringComparer.Ordinal).First().SystemId;
        int paid = eco.CharterPaid(w, b); Assert.True(paid > 0);
        var holder = w.House(w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId == b.SystemId).OrderBy(h => h.Id, StringComparer.Ordinal).First().OwnerId)!;
        var lg = eco.Compute(w, house.Id);
        var charter = lg.Lines.Single(l => l.Kind == Economy.CharterPaidKind && l.Source.Contains(b.Name));
        Assert.Equal($"{BookCauses.PaidCharterLead}{b.Name}, to {holder.Name}", charter.Source);
        Assert.Equal(-paid, charter.Delta.Credits);
        // the venture's line is what it earns before the charter: the two together are what it nets, as before
        var line = lg.Lines.Single(l => l.Kind == "venture" && l.Source == b.Name);
        var net = eco.VentureLine(w, b);
        Assert.Equal(net.Credits, line.Delta.Credits + charter.Delta.Credits);
        var ahead = YearAhead.For(tc, Content)!;
        Assert.Contains(ahead.Ledger.Lines, l => l.Kind == Economy.CharterPaidKind && l.Source == charter.Source);
    }

    // ---------------------------------------------------------------- J-05: loans owed to the house

    [Fact]
    public void ALoanOnTerms_IsRecorded_AndListedAsOwedToYou()
    {
        var (w, tc) = Play("the_old_lion", 1); var house = Mine(w);
        var other = TheHouses.Of(w).First(h => h.Id != house.Id && !w.AtWar(house.Id, h.Id) && w.HouseLoans.All(l => l.BorrowerId != h.Id || l.LenderId != house.Id));
        var them = w.LivingCharacters().First(c => c.HouseId == other.Id);
        house.Treasury.Credits += 20; long before = house.Treasury.Total;
        var lend = new LendEffect("spouse", 15, 10); var ctx = new EvalContext(w, new Binding(w.ProtagonistId).With("spouse", them.Id), TestContent.Rng(), Content);
        Assert.Equal(other.Id, lend.Borrower(ctx)!.Id);
        lend.Apply(ctx);
        Assert.Equal(before - 15 * Money.PerUnit, house.Treasury.Total);
        var loan = w.HouseLoans.Single(l => l.LenderId == house.Id && l.BorrowerId == other.Id);
        Assert.Equal(15, loan.Lent); Assert.Equal(10, loan.RatePct);
        var owed = OwedToYou.Of(w, house).Single(o => o.Kind == OwedToYou.LoanKind && o.WhoId == other.Id);
        Assert.Equal(DealingsSystem.OwedExact(loan), owed.Owed);
        Assert.True(owed.Owed > 15 * Money.PerUnit, "the loan is repaid with its interest");
        Assert.True(owed.DueNext > 0);
        // the choice says what it is before it is taken
        var stakes = ChoiceStakes.Items(new Choice { Id = "lend_it_on_terms", Effects = new IEffect[] { lend } }, ctx, w.Protagonist!);
        Assert.Contains(stakes, s => s.Words.Contains("Owed to you by " + other.Name));
        // and it is parsed from content
        Assert.IsType<LendEffect>(EffectParser.Parse(System.Text.Json.JsonDocument.Parse("{\"type\":\"lend\",\"role\":\"spouse\",\"amount\":15,\"rate\":10}").RootElement));
    }

    // ---------------------------------------------------------------- J-06: half of the purse

    [Fact]
    public void HalfOfAnOddPurse_IsSaidAsAboutHalf()
    {
        var (w, _) = Play("the_old_lion", 0); var head = w.Protagonist!;
        head.Purse = 9;
        var half = WealthSystem.MoveChoices(w, head).Single(m => m.Id == WealthSystem.PutHalf);
        Assert.Equal("About half of your purse", half.Label); Assert.Equal(-4, half.Amount);
        Assert.Contains("about half", half.Says);
        head.Purse = 8;
        half = WealthSystem.MoveChoices(w, head).Single(m => m.Id == WealthSystem.PutHalf);
        Assert.Equal("Half of your purse", half.Label); Assert.Equal(-4, half.Amount);
    }

    // ---------------------------------------------------------------- J-07: the year-end check and a stalled site

    [Fact]
    public void ASiteThatWillStall_IsWarned_AndNamedInTheYearItStalls()
    {
        var (w, tc) = Play("the_old_lion", 1); var house = Mine(w);
        var at = w.HoldingsOf(house.Id).First(h => h.IsPlanet);
        var p = new Project { Id = "j07-site", OwnerId = house.Id, Kind = Project.Building, DefId = Content.Holdings.Buildings.First().Id, Name = "the J-07 refinery", TargetId = at.Id, TurnsTotal = 3, TurnsLeft = 3, Started = w.Turn,
            Cost = new Resources { Credits = 30, Materials = 30_000 } };
        w.Projects.Add(p);
        house.Treasury.Credits += 100; house.Treasury.Materials = 0;
        var ahead = YearAhead.For(tc, Content)!;
        var stall = YearEndCheck.Stalls(w, Content.Holdings, house, ahead).Single(s => s.Site == p.Name);
        Assert.Contains(stall.Shorts, s => s.Resource == Resource.Materials && s.Short > 9_000);
        Assert.StartsWith("The J-07 refinery stalls: ", stall.Says);
        var warn = YearEndCheck.Warning(w, Content.Holdings, house, w.Protagonist!, ahead);
        Assert.NotNull(warn); Assert.Equal("The J-07 refinery will stall", warn!.Value.Title); Assert.Contains("materials short", warn.Value.Body);
        Assert.Equal(10 * Money.PerUnit, stall.Unpaid);   // its share of the year is not taken from where the treasury will stand

        tc.EndTurn(); tc.BeginTurn();
        Assert.True(p.Stalled);
        Assert.Contains(w.NewsNow(), n => n.Text.StartsWith("The J-07 refinery stalled: ", StringComparison.Ordinal) && n.Text.Contains("materials short"));
        var sites = TurnStages.Items(w).Single(i => i.Key == "sites");
        Assert.Contains(sites.Changes, c => c.What.StartsWith("The J-07 refinery stalled", StringComparison.Ordinal) && c.By == 10 * Money.PerUnit);
    }

    // ---------------------------------------------------------------- J-09: the year ahead as the year opened

    [Fact]
    public void TheYearAheadAsItOpened_IsKept_WhateverIsDoneAfter()
    {
        var (w, tc) = Play("the_new_man", 1); var house = Mine(w);
        var kept = YearInBrief.AheadAtOpening(w);
        Assert.NotNull(kept);
        var live = YearAhead.For(tc, Content)!;
        Assert.Equal(live.Exact, kept!.Value.Exact);
        Assert.Equal(live.Lines(Resource.Credits).Sum(l => l.Exact), kept.Value.Lines.Sum(l => l.By));
        // an act in the year changes the live figure, not the kept one
        house.Allowance = house.Allowance == WealthSystem.Mean ? WealthSystem.Generous : WealthSystem.Mean;
        Assert.NotEqual(kept.Value.Exact, YearAhead.For(tc, Content)!.Exact);
        Assert.Equal(kept.Value.Exact, YearInBrief.AheadAtOpening(w)!.Value.Exact);
        // and a save keeps it
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        Assert.Equal(kept.Value.Exact, YearInBrief.AheadAtOpening(back)!.Value.Exact);
    }

    // ---------------------------------------------------------------- J-10: the charts' cost of keeping and one worth

    [Fact]
    public void TheCharts_CountTheFleets_AndGiveOneWorth()
    {
        var (w, tc) = Play("the_fallen_house", 2); var house = Mine(w);
        var fleets = Economy.FleetLines(w, house.Id, tc.Fleets);
        Assert.NotEmpty(fleets);
        var inc = OverTime.Income(w, Content, tc.Economy, tc.Fleets);
        var (_, cost, _) = AnnalsSystem.Sums(w, tc.Economy!.Compute(w, house.Id, tc.Fleets).Lines);
        Assert.Equal(cost, inc.Lines.Single(l => l.Key == "costs").Values[^1]!.Value);
        Assert.True(cost >= (int)Math.Round(fleets.Sum(l => -Economy.WorthOf(w, l.Delta))), "the fleets are among what it costs to keep");
        // the books kept as the year turned have the fleets' bill too
        var booked = w.Annals.Line(AnnalsSystem.House(house.Id, AnnalsSystem.Costs))!.At(w.Turn - 1)!.Value;
        Assert.True(booked > 0, "what it cost to keep last year was booked as nought");
        // one worth: the Ledger's, to the credit, on the worth chart and against the richest houses, and the rank the table gives
        var (exact, rank) = OverTime.WorthNow(w, Content, tc.Economy);
        Assert.Equal(Wealth.Exact(w, house, Content.Holdings, Content.Businesses, tc.Economy), exact);
        Assert.Equal(exact, (long)Math.Round(OverTime.Worth(w, Content, tc.Economy).Lines.Single(l => l.Key == "worth").Values[^1]!.Value * Money.PerUnit));
        Assert.Equal(exact, (long)Math.Round(OverTime.Ranking(w, Content, economy: tc.Economy).Lines.Single(l => l.Key == house.Id).Values[^1]!.Value * Money.PerUnit));
        Assert.Equal(Wealth.RankNow(w, house.Id, exact), rank);
    }

    // ---------------------------------------------------------------- J-11: early repayment

    [Fact]
    public void RepayingEarly_SavesNoInterest_AndSaysSo()
    {
        Assert.Contains("saves nothing", Lending.EarlyRepaySays);
        var (w, tc) = Play("the_old_lion", 1); var house = Mine(w);
        var t = Lending.Lenders(w, house.Id, Content.Businesses).First(x => x.LenderId.Length == 0 || x.Limit > 0);
        int owed = Lending.Owed(w, 10, t.RatePct, t.LenderId, house.Id);
        Assert.True(owed > 10, "a loan is owed with its interest");
        house.Debt = owed; house.LenderId = t.LenderId; house.Treasury.Credits += owed;
        long before = house.Treasury.Total;
        Assert.True(tc.Executor.TryExecute(new RepayLoanCommand(w.ProtagonistId), Ctx(w)));
        Assert.Equal(0, house.Debt);
        Assert.Equal(before - (long)owed * Money.PerUnit, house.Treasury.Total);   // the whole of it, interest and all, as the button says
    }

    // ---------------------------------------------------------------- J-12: the steward's theft is a line of the book

    [Fact]
    public void AStewardsTheft_IsBooked_AndComesBackAsALine()
    {
        var (w, tc) = Play("the_old_lion", 1); var house = Mine(w);
        var d = house.Duties.FirstOrDefault(x => x.Role == "steward");
        if (d == null)
        {
            var who = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != w.ProtagonistId && c.Age >= HouseholdSystem.Adult);
            d = new Duty { Role = "steward", HolderId = who.Id, Since = w.Turn }; house.Duties.Add(d);
        }
        var steward = w.Char(d.HolderId)!;
        steward.AptitudeTraits.Add("Greedy"); steward.NatureTraits.Remove("Honorable"); steward.NatureTraits.Remove("Loyal");
        w.Relationship(steward.Id, w.ProtagonistId).Disposition = 0;   // owes the head nothing, and does not lay the post down
        house.Treasury.Credits += 50;
        tc.EndTurn(); tc.BeginTurn();
        Assert.Equal(HouseholdSystem.SkimEach, d.Skimmed);
        var acc = YearInBrief.Accounts(w, Resource.Credits)!;
        var line = TurnStages.Besides(w, acc.Besides).SelectMany(l => l.Parts.Count > 0 ? l.Parts : new[] { l }).Single(l => l.What == HouseholdSystem.NotAccountedFor);
        Assert.Equal(-HouseholdSystem.SkimEach * Money.PerUnit, line.By);
        // the report names the sum, and returning the coin returns it as a line
        var ctx = new EvalContext(w, new Binding(w.ProtagonistId).With("steward", steward.Id), TestContent.Rng(), Content);
        Assert.Equal($"{Money.Credits(HouseholdSystem.SkimEach)} in {Counted.Years(1)}", Said.Of(ctx, Said.Skimmed, "steward"));
        var back = new ReturnTheftEffect("steward"); Assert.Equal(HouseholdSystem.SkimEach, back.Sum(ctx));
        long before = house.Treasury.Total; back.Apply(ctx);
        Assert.Equal(before + HouseholdSystem.SkimEach * Money.PerUnit, house.Treasury.Total);
        Assert.Equal(0, d.Skimmed); Assert.DoesNotContain(HouseholdSystem.SkimmingChar, steward.Flags);
        Assert.IsType<ReturnTheftEffect>(EffectParser.Parse(System.Text.Json.JsonDocument.Parse("{\"type\":\"returnTheft\",\"role\":\"steward\"}").RootElement));
    }
}
