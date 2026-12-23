using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The play-throughs, round 4, the veteran's and the politician's figures: a venture for sale listed at one figure and owned at a
/// range, with its inputs and its resale price unsaid; a skimmer founded with no range; a fall put down to fewer raiders; a company's venture
/// "wound up for 600" that its board sold for 1,300; a venture being founded gone from the tab; a share held at its book without a word; a
/// sell order with nothing held; "four-fifths (700 of 900)"; a spread that was half the laws of trade; an order's yearly figure from a
/// stock it would not hold again; an estate's +40 and the confirm's +20; a house "richest" by no named measure; the hire of men nobody
/// explained; a stake's payback of the venture's whole cost; a pool of actions for a house with no fleet; the
/// aedile's works of your own; a market offered to a house that had one; and, from the war-gamer, the laws of trade said one by one so
/// that their parts never gave the price paid, a dowry chip beside "cannot pay such a dowry", a laid-up keep "100 in place of 100", and a
/// licence "where now it costs 3".</summary>
public class R4NumbersPolTests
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

    // ---------------- ventures: for sale, founded, moved, failing ----------------

    [Fact]
    public void A_venture_for_sale_says_what_it_pays_and_takes_and_what_it_would_sell_for_before_it_is_bought()
    {
        var (w, tc, house, _) = Start();
        foreach (var id in w.Businesses.Keys.Where(k => w.Businesses[k].OwnerId != house.Id).ToList()) w.Businesses.Remove(id);
        var vs = tc.Ventures!;
        Business? b = null;
        foreach (var site in w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId.Length > 0 && h.OwnerId != house.Id && !World.Outsider(h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            foreach (var kind in new[] { "trading_company", "mercenary_company", "shipping_line", "commodity_warehouse", "skimmer_fleet", "mining_concern" })
            {
                var t = new Business { Id = "biz_r4_sale", Name = "R4 Venture", OwnerId = site.OwnerId, Kind = kind, SystemId = site.SystemId, Level = 1, Founded = w.Turn - 6 };
                var mine = new Business { Id = t.Id, OwnerId = house.Id, Kind = kind, SystemId = site.SystemId, Level = 1 };
                w.Businesses[t.Id] = t;
                if (vs.Ask(w, t, house.Id).refusal == null && Economy.WorthOf(w, tc.Economy!.VentureLine(w, mine)) > 0) { b = t; break; }
                w.Businesses.Remove(t.Id);
            }
            if (b != null) break;
        }
        Assert.NotNull(b);
        var card = Assert.Single(CourtProjection.Build(tc, Content).Assets!.ForSale, c => c.BusinessId == b!.Id);
        Assert.StartsWith("Bought, it would pay you ", card.Detail);
        Assert.Contains("a year at this year's prices", card.Detail);
        Assert.EndsWith($"It would sell on the open market for {Money.Show(vs.MarketPrice(w, b!))}.", card.Detail);
        // shown with the listing chosen, and its payback as a range where it moves
        Assert.Contains("data-sale-detail", Razor("ExchangeVentures")); Assert.Contains("f.Span.Length > 0 ? f.Span : f.Payback", Razor("ExchangeVentures"));
    }

    [Fact]
    public void A_venture_whose_goods_prices_move_it_shows_its_range_as_one_that_swings_does()
    {
        var skimmer = Content.Businesses.Def("skimmer_fleet")!; var trading = Content.Businesses.Def("trading_company")!; var guard = Content.Businesses.Def("mercenary_company")!;
        Assert.True(VentureSystem.Moves(skimmer, new Resources { Helium3 = 1 }));
        Assert.False(VentureSystem.Moves(trading, new Resources { Credits = 3 }));
        Assert.True(VentureSystem.Moves(guard, new Resources { Credits = 3 }));   // it swings with the wars
        Assert.True(VentureSystem.Moves(trading, new Resources { Credits = 3, Manpower = -3 }));   // what it takes, priced
    }

    [Fact]
    public void A_venture_that_fell_is_never_put_down_to_fewer_raiders()
    {
        var then = new Dictionary<string, int> { ["lawless"] = 30 }; var now = new Dictionary<string, int> { ["lawless"] = 10 };
        Assert.Equal("its trade and its neighbours on the world", VentureSystem.RestWhy(then, now, -1));
        Assert.Equal("the raiders on its lanes fewer", VentureSystem.RestWhy(then, now, 1));
        then["prosperity"] = 50; now["prosperity"] = 40;
        Assert.Equal("its world's prosperity down to 40, from 50", VentureSystem.RestWhy(then, now, -1));
    }

    [Fact]
    public void A_failing_venture_of_a_company_says_what_its_company_and_board_do_with_it()
    {
        var (w, tc, house, _) = Start(); var vs = tc.Ventures!;
        var sys = w.HoldingsOf(house.Id).First(h => h.IsPlanet).SystemId;
        var b = new Business { Id = "biz_r4_fail", Name = "R4 Trading Company", OwnerId = house.Id, Kind = "trading_company", SystemId = sys, Level = 1, Founded = w.Turn - 6, LosingYears = VentureSystem.FailsAfter - 1 };
        w.Businesses[b.Id] = b;
        Assert.Equal($"It will be wound up next year if it does not pay. Or sell it; wound up, it returns {Money.Show(vs.WoundUp(b))}.", vs.FailingSays(w, b));
        var co = new Company { Id = "co_r4", Name = "The R4 Company" }; w.Companies.Add(co); b.CompanyId = co.Id;
        string says = vs.FailingSays(w, b);
        Assert.StartsWith("If it does not pay next year, The R4 Company carries it out of its cash", says);
        Assert.Contains($"its board sells it on the open market for {Money.Show(vs.MarketPrice(w, b))}", says);
        Assert.Contains("vs.FailingSays(w, failing)", Razor("ExchangeVentures"));
        // and one being founded stays on the tab while it rises
        Assert.Contains("data-ventures-founding", Razor("ExchangeVentures"));
    }

    [Fact]
    public void The_open_markets_four_fifths_says_the_hundred_below()
    {
        Assert.Equal("four-fifths of its worth, to the hundred below", VentureSystem.ShareSays(9, VentureSystem.MarketPct));
        Assert.Equal("four-fifths of its worth", VentureSystem.ShareSays(10, VentureSystem.MarketPct));
    }

    [Fact]
    public void A_share_held_at_its_book_says_so()
    {
        Assert.StartsWith("steady", CompanySystem.SteadyAtBook);
        Assert.Contains("held at its book", CompanySystem.SteadyAtBook);
        var (w, tc, _, _) = Start(); var cs = tc.Companies!;
        foreach (var co in w.Companies.Where(c => cs.AtBook(w, c)))
            Assert.Equal(Math.Max(0.05, cs.Book(w, co) * cs.Rules.BookFloorPct / 100.0 / Math.Max(1, co.Shares)), cs.Fundamental(w, co), 6);   // its price is its book's
        Assert.Contains("AtBook(w, co))", File.ReadAllText(Path.Combine(Root, "..", "src", "Core", "Systems", "CompanySystem.cs")));
    }

    // ---------------- the Exchange: orders and terms ----------------

    [Fact]
    public void A_sell_order_with_nothing_held_says_what_comes_in_is_sold_the_year_after()
    {
        var (w, _, house, _) = Start();
        house.Treasury.Exotics = 0;
        var o = new StandingOrder { HouseId = house.Id, Good = Resource.Exotics, Sell = true, Units = 3 };
        string says = StandingOrders.PreviewSays(w, Content.Trade, o);
        Assert.Contains(StandingOrders.NoneHeld, says); Assert.EndsWith(StandingOrders.ComesLater, says);
        Assert.Contains("credits this year", Razor("ExchangeScreen"));   // its figure is this year's, of what is held now
    }

    [Fact]
    public void The_terms_say_the_spread_and_the_laws_of_trade_apart()
    {
        var tt = new TradeTerms(10, 5, new[] { new TariffPart("Protective tariffs", 5, "") }, true, "your market", "", false);
        Assert.Equal("You trade through your own market, at a 10% spread, half of it on each side: you pay 10% over the market's price (your spread +5%, then the laws of trade +5%) and get 5% under it.", tt.Line("through your own market"));
        var plain = new TradeTerms(10, 0, Array.Empty<TariffPart>(), true, "your market", "", false);
        Assert.Equal("You trade through your own market, at a 10% spread, half of it on each side: you pay 5% over the market's price and get 5% under it.", plain.Line("through your own market"));
    }

    [Fact]
    public void A_market_offered_to_a_house_with_one_says_it_adds_nothing()
    {
        var (w, _, house, _) = Start();
        if (!MarketSystem.HasMarket(w, house.Id, Content.Holdings))
        {
            Assert.StartsWith("opens your own market", TradeTermsOf.Opens(Content.Trade, "patronage_office", w, house.Id));
            w.HoldingsOf(house.Id).First(h => h.IsPlanet).Buildings.Add("market");
        }
        Assert.Equal("your house trades through its own market already: another adds nothing on the Exchange", TradeTermsOf.Opens(Content.Trade, "patronage_office", w, house.Id));
        Assert.StartsWith("opens your own market", TradeTermsOf.Opens(Content.Trade, "patronage_office"));   // a building's own card, built
        Assert.Contains("The works of its provinces are yours to order", HouseholdSystem.FavourDoes(""));
    }

    // ---------------- the house: its rank, its hire of men, a stake ----------------

    [Fact]
    public void The_hire_of_men_is_said_for_what_it_is_and_the_rank_by_its_measure()
    {
        var (w, tc, house, _) = Start();
        w.WorldCounters[Economy.HiredKey(house.Id)] = 3; w.WorldCounters[Economy.HiredFetchKey(house.Id)] = 5;
        var ledger = tc.Economy!.Compute(w, house.Id, tc.Fleets);
        Assert.Contains(ledger.Lines, l => l.Source == Economy.HireLine(3) && l.Kind == Economy.HireKind);
        Assert.Equal("the hire of 3 men raised last year past the muster cap, hired out to the brokers", Economy.HireLine(3));
        Assert.Contains("houses in wealth, its land, ventures and stores counted with its treasury", Razor("HouseScreen"));
        Assert.Contains("top.Kind == Economy.HireKind", Razor("HouseScreen"));
    }

    [Fact]
    public void A_stakes_payback_is_of_the_ventures_whole_cost()
    {
        var p = new VentureProspect("Skimmer Fleet", "The Spire", 330, 330, 13) { CostExact = 4300 };
        Assert.Equal("a Skimmer Fleet at The Spire, which would earn 330 credits a year at the price your house would get and pay back its whole cost of 4,300 credits in 13 years", p.Says);
    }

    // ---------------- the Senate's sums and the pools ----------------

    [Fact]
    public void The_aediles_works_say_where_the_coin_is_and_the_actions_what_they_buy()
    {
        var (w, _, _, me) = Start(); me.Purse = 2;
        Assert.Equal("it takes 600 credits of your own, and your purse holds 200: the House window's Wealth tab moves coin from the treasury into it", LadderSystem.OwnFundsSays(w, me, 6));
        Assert.Contains("only seizing a rank or the throne by force, or an answer that asks for one", Razor("TopBar"));
        Assert.Contains("under the option in force", Razor("LawsScreen"));   // the estate's +40 beside the confirm's +20
    }

    // ---------------- the war-gamer's nits: the laws of trade, a dowry, a laid-up keep, a licence ----------------

    [Fact]
    public void The_laws_of_trade_are_said_as_the_one_share_they_are_so_the_working_gives_the_price_paid()
    {
        var parts = new[] { new TariffPart("Open lanes", -10, ""), new TariffPart("The aedile's edict", -8, "") };
        var tt = new TradeTerms(30, -18, parts, false, "", "", false);
        Assert.Equal("220, +15% for your spread, then −18% by the laws of trade together (−10% open lanes, −8% the aedile's edict)", tt.BuyWorking(2.2));
        Assert.Equal("208", Money.Show(2.204 * tt.BuyFactor));   // 220 and its spread, less the 18 together: the 208 paid, not 213 or 209
        Assert.Contains("then 18% less by the laws of trade together", tt.Says());
        Assert.Contains("(your spread +15%, then the laws of trade −18%)", tt.Line("through the caravaneers"));
        var one = new TradeTerms(30, -10, new[] { parts[0] }, false, "", "", false);
        Assert.Equal("220, +15% for your spread, −10% open lanes", one.BuyWorking(2.2));
    }

    [Fact]
    public void A_suit_the_house_cannot_pay_the_dowry_of_shows_no_dowry_paid()
    {
        var (w, tc, house, me) = Start(); me.Age = Math.Min(me.Age, 45); me.Health = 100;
        var theirs = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var suitor = new Character { Id = "suitor_g", Name = "Test Suitor", HouseId = theirs.Id, Age = 26, Sex = "male" }; w.Characters[suitor.Id] = suitor; theirs.Members.Add(suitor.Id);
        var kin = new Character { Id = "kin_g", Name = "Test Kin", HouseId = house.Id, Age = 22, Sex = "female" }; w.Characters[kin.Id] = kin; house.Members.Add(kin.Id);
        Assert.True(CourtshipSystem.Intercept(w, suitor, kin));
        var s = w.Courtships.Single(x => x.SuitorId == suitor.Id && x.TargetId == kin.Id); Assert.True(s.DowrySum > 1);
        me.Purse = 0; house.Treasury.Credits = s.DowrySum - 1;   // it can raise all but a hundred of it
        var pay = CourtshipSystem.DowryPays(w, s, CourtshipSystem.Customary); Assert.True(pay.Short); Assert.True(pay.Treasury > 0);
        var accept = tc.QuestionOf(Questions.Suitor + ":" + s.Id)!.Question!.Answers.Single(a => a.Id == "accept");
        Assert.StartsWith("The house cannot pay such a dowry", accept.Refusal);
        Assert.DoesNotContain(accept.Items, i => i.Kind == "resource:credits");   // no "−1,800 credits" beside "cannot pay"
        house.Treasury.Credits = s.DowrySum + 10;
        Assert.Contains(tc.QuestionOf(Questions.Suitor + ":" + s.Id)!.Question!.Answers.Single(a => a.Id == "accept").Items, i => i.Kind == "resource:credits");
    }

    [Fact]
    public void A_dowry_the_house_cannot_raise_is_not_offered_and_is_never_told_as_the_other_familys_no()
    {
        var (w, tc, house, me) = Start(); me.Age = Math.Min(me.Age, 45); me.Health = 100;
        var theirs = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var kin = new Character { Id = "kin_d", Name = "Test Sister", HouseId = house.Id, Age = 22, Sex = "female" }; w.Characters[kin.Id] = kin; house.Members.Add(kin.Id);
        var groom = new Character { Id = "groom_d", Name = "Test Groom", HouseId = theirs.Id, Age = 24, Sex = "male" }; w.Characters[groom.Id] = groom; theirs.Members.Add(groom.Id);
        var ctx = new CommandContext(w, TestContent.Rng());
        Assert.True(tc.Executor.TryExecute(new CourtCommand(me.Id, kin.Id, groom.Id), ctx)); var c = w.Courtships.Single(x => x.SuitorId == kin.Id);
        int rich = CourtshipSystem.DowryAmount(w, c, CourtshipSystem.Rich); Assert.True(rich > 0);
        me.Purse = 0; house.Treasury.Credits = rich / 2;
        // the command refuses it, with what the house could raise, and the answer says the same: the match is not put to them
        var give = new SettleSuitCommand(me.Id, c.Id, SettleSuitCommand.Propose, CourtshipSystem.Rich);
        Assert.StartsWith("the house cannot pay such a dowry", give.Refusal(ctx));
        Assert.Equal(give.Refusal(ctx), CourtshipSystem.Answer(w, c, CourtshipSystem.Rich, "").why);
        int consent = c.Consent; Assert.False(tc.Executor.TryExecute(give, ctx));
        Assert.Equal(consent, c.Consent); Assert.DoesNotContain(w.History, h => h.Text.Contains("would not agree to the match"));
        // one the house can pay is put to them as before
        house.Treasury.Credits = rich * 2;
        Assert.Null(new SettleSuitCommand(me.Id, c.Id, SettleSuitCommand.Propose, CourtshipSystem.Rich).Refusal(ctx));
    }

    [Fact]
    public void A_bride_who_heads_her_own_house_answers_for_it_herself_and_is_not_said_to_argue_at_home()
    {
        // the Risen Officer run, 2026-12-16: "Zara is arguing for the match at home" of Zara Ashkar, head of House Ashkar
        var (w, tc, house, me) = Start(); me.Age = Math.Min(me.Age, 45); me.Health = 100;
        var theirs = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var bride = Economy.HeadOf(w, theirs)!; theirs.HeadId = bride.Id; bride.Sex = "female"; bride.Age = 30; foreach (var r in w.Relationships.Where(r => r.Bond == BondType.Marriage && (r.FromId == bride.Id || r.ToId == bride.Id))) r.Bond = BondType.None;
        var kin = new Character { Id = "kin_h", Name = "Test Brother", HouseId = house.Id, Age = Math.Max(18, bride.Age - 2), Sex = "male" }; w.Characters[kin.Id] = kin; house.Members.Add(kin.Id);
        var ctx = new CommandContext(w, TestContent.Rng());
        Assert.True(tc.Executor.TryExecute(new CourtCommand(me.Id, kin.Id, bride.Id), ctx), new CourtCommand(me.Id, kin.Id, bride.Id).Refusal(ctx));
        var c = w.Courtships.Single(x => x.SuitorId == kin.Id);
        c.Own = true; c.AskingSince = w.Turn; c.Favour = 70; c.Wish = 70; c.Consent = 0; c.ActedTurn = -1;
        string body = tc.QuestionOf(Questions.Leave + ":" + c.Id)!.Question!.Body;
        Assert.DoesNotContain("arguing for the match at home", body);
        Assert.Contains($"heads {theirs.Name} and answers for it herself: she wants the match", body);
    }

    [Fact]
    public void A_family_that_will_not_agree_to_a_match_kin_asked_leave_for_is_said_with_how_to_bring_them_round()
    {
        var (w, tc, house, me) = Start(); me.Age = Math.Min(me.Age, 45); me.Health = 100;
        var theirs = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var kin = new Character { Id = "kin_p", Name = "Test Brother", HouseId = house.Id, Age = 24, Sex = "male" }; w.Characters[kin.Id] = kin; house.Members.Add(kin.Id);
        var bride = new Character { Id = "bride_p", Name = "Test Bride", HouseId = theirs.Id, Age = 22, Sex = "female" }; w.Characters[bride.Id] = bride; theirs.Members.Add(bride.Id);
        var ctx = new CommandContext(w, TestContent.Rng());
        Assert.True(tc.Executor.TryExecute(new CourtCommand(me.Id, kin.Id, bride.Id), ctx)); var c = w.Courtships.Single(x => x.SuitorId == kin.Id);
        c.Own = true; c.AskingSince = w.Turn; c.Favour = 70; c.Wish = 70; c.Consent = 0; c.ActedTurn = -1;
        string facts = tc.QuestionOf(Questions.Leave + ":" + c.Id)!.Question!.Facts;
        Assert.Contains("they will refuse", facts);
        Assert.Contains($"You can speak for the match to {theirs.Name} yourself, once a year, in Dynasty, under Marriages: 2 influence, and their yes +{CourtshipSystem.FamilyGain(w, c)}.", facts);
        // and each leave they would refuse says so on the choice itself (the Fallen House playthrough, 2026-12-18: three leaves given with
        // nothing on them, year after year, each refused)
        var give = Assert.Single(tc.QuestionOf(Questions.Leave + ":" + c.Id)!.Question!.Answers, a => a.Id == "give");
        var no = Assert.Single(give.Items, i => i.Kind == "marriage");
        Assert.False(no.Good); Assert.StartsWith($"{CourtshipSystem.HouseSaid(theirs)} will refuse: the match stands at ", no.Words); Assert.EndsWith($"needs {CourtshipSystem.AcceptAt}", no.Words);
        // spoken for this year already: nothing more to say of it
        c.ActedTurn = w.Turn;
        Assert.DoesNotContain("You can speak for the match", tc.QuestionOf(Questions.Leave + ":" + c.Id)!.Question!.Facts);
    }

    [Fact]
    public void One_of_a_good_is_said_in_the_singular_and_a_plate_with_no_part_says_who_they_are_to_you()
    {
        // "+1 exotic", "+2 exotics", "−1 rare earth"; credits are counted in hundreds and keep their label (the Imperial Court playthrough)
        Assert.Equal("exotic", Resource.Label(Resource.Exotics, 1)); Assert.Equal("exotics", Resource.Label(Resource.Exotics, 2));
        Assert.Equal("rare earth", Resource.Label(Resource.RareEarths, -1)); Assert.Equal("credits", Resource.Label(Resource.Credits, 1));
        Assert.Equal("manpower", Resource.Label(Resource.Manpower, 1));
        // a report's own handle for somebody hides the part, not who they are: "your wife", "Empress" (the Empress selling plunder was "House Aurelian")
        string ew = Razor("EventWindow");
        Assert.Contains("if (Unsaid.Contains(role) || Named(role, who)) return Plain(w, who);", ew);
        Assert.Contains("if (Kinship.Of(w, me, who) is { Length: > 0 } tie) return tie;", ew);
        Assert.Contains("ImperialCourt.Monarch(w)?.Id == who.Id) return Pronoun.Monarch(who);", ew);
    }

    [Fact]
    public void A_venture_that_earns_nothing_this_year_says_nothing_and_how_its_earnings_move_with_war_and_peace()
    {
        Assert.StartsWith("an Insurance House at Lesser Marrow, which would earn nothing a year at the price your house would get and never pay back",
            new VentureProspect("Insurance House", "Lesser Marrow", 0, 0, int.MaxValue).Says);
        Assert.Equal("−100 a level for each war being fought; +300 a level while there is no war",
            CourtProjection.SwingOf(Content.Businesses.Def("insurance_house")!).Replace(" · ", "; "));
        Assert.Contains("What it earns moves with the times: {swing}.", File.ReadAllText(Path.Combine(Root, "..", "src", "Core", "Presentation", "Questions.cs")));
        // and in the report's own words, not the table's cells (the Old Lion playthrough of 2026-12-17: "+200 a level for each war being fought")
        Assert.Equal("100 credits less a year at each level for every war being fought, and 300 credits more a year at each level while there is no war",
            CourtProjection.SwingSaid(Content.Businesses.Def("insurance_house")!));
        Assert.Equal("an Insurance House at Lesser Marrow, which would lose 50 credits a year at the price your house would get (120 at the market's) and never pay back at these prices",
            new VentureProspect("Insurance House", "Lesser Marrow", -50, 120, int.MaxValue).Says);
    }

    [Fact]
    public void A_keep_that_laying_up_leaves_as_it_was_is_said_to_stay_and_the_licence_names_its_measure()
    {
        string mil = Razor("MilitaryScreen");
        Assert.Contains("{LaidKeepSays(keepNow, keepLaid)}", mil);
        Assert.Contains("Its keep stays at {SavedSays(now)} a year", mil);
        Assert.DoesNotContain("It costs {SavedSays(keepLaid)} a year in place of {SavedSays(keepNow)}, and burns no fuel. While", mil);
        var (w, _, house, _) = Start();
        var hc = Content.Policies.Law("hired_companies")!;
        string says = SenateActs.ToHouse(w, house, hc.DefaultOption, hc.Option("licensed")!, Content.Offices);
        Assert.Contains($"where now it costs {MercenarySystem.Legitimacy} legitimacy", says);
    }
}
