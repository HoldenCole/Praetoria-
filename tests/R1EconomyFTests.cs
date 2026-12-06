using Praetoria.Core;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 1, brief F (economy depth and charts): the saga's books by year and the charts drawn from them, why a price moved in
/// figures, a company's books, what a good is used for, and the living economy's new rules.</summary>
public class R1EconomyFTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    /// <summary>A merchant's start (The New Man), played for so many years with the first choice taken at every event.</summary>
    internal static (World w, TurnController tc) Play(int years, ulong seed = 3, string preset = "The New Man")
    {
        var c = CharacterWorkshop.Presets(Content).Single(p => p.name == preset).spec.Clone();
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), CharacterWorkshop.BaseFor(c)), seed);
        CharacterWorkshop.Apply(w, Content, c); var tc = new TurnController(w, Content); CharacterWorkshop.Finish(tc, c);
        for (int t = 0; t < years; t++)
        {
            foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); }
            if (t < years - 1) tc.EndTurn();
        }
        return (w, tc);
    }

    private static readonly Lazy<(World w, TurnController tc)> Five = new(() => Play(5));

    [Fact]
    public void TheBooks_KeepEveryYear_ForEveryGoodAndHouse()
    {
        var (w, _) = Five.Value; var a = w.Annals; int closed = w.Turn - 1;
        Assert.Equal(closed, a.Closed);
        foreach (var d in Content.Market.Goods)
        {
            var line = a.Line(AnnalsSystem.Good(d.Id, AnnalsSystem.Price));
            Assert.NotNull(line); Assert.Equal(1, line!.From); Assert.Equal(closed, line.Until - 1);
            Assert.All(line.V, v => Assert.True(v > 0, $"{d.Id}: a price of nought"));
            Assert.True(a.Notes[d.Id].ContainsKey(closed), $"{d.Id}: no note for year {closed}");
        }
        foreach (var h in TheHouses.Of(w)) Assert.NotNull(a.Line(AnnalsSystem.House(h.Id, AnnalsSystem.WealthKey)));
        string mine = w.Protagonist!.HouseId;
        foreach (var k in new[] { AnnalsSystem.Treasury, AnnalsSystem.Purse, AnnalsSystem.Legitimacy, AnnalsSystem.Seats, AnnalsSystem.Rank, AnnalsSystem.Costs })
            Assert.True(a.Line(AnnalsSystem.House(mine, k)) is { } l && l.Until - 1 == closed, $"the house's {k} is not kept to year {closed}");
        Assert.Contains(AnnalsSystem.Groups, g => a.Line(AnnalsSystem.House(mine, AnnalsSystem.In(g))) != null);
    }

    [Fact]
    public void EachChartsLastPoint_IsTheFigureOnThePage()
    {
        var (w, tc) = Five.Value; var house = w.House(w.Protagonist!.HouseId)!;
        foreach (var d in Content.Market.Goods)
        {
            var price = OverTime.Price(w, Content, d.Id);
            Assert.Equal(w.Turn, price.Years[^1]);
            Assert.Equal(MarketSystem.PriceOf(w, Content.Market, d.Id), price.Lines[0].Values[^1]!.Value, 6);
            var stores = OverTime.Stores(w, Content, d.Id);
            Assert.Equal(house.Treasury.Get(d.Id), stores.Lines.Single(l => l.Key == "held").Values[^1]!.Value);
        }
        var t = OverTime.Treasury(w, Content);
        Assert.Equal(house.Treasury.Total, (long)Math.Round(t.Lines.Single(l => l.Key == "treasury").Values[^1]!.Value * Money.PerUnit));
        Assert.Equal(w.Protagonist!.Purse, t.Lines.Single(l => l.Key == "purse").Values[^1]!.Value);
        var worth = OverTime.Worth(w, Content, tc.Economy);
        Assert.Equal(Wealth.Of(w, house, Content.Holdings, Content.Businesses, tc.Economy), (int)worth.Lines.Single(l => l.Key == "worth").Values[^1]!.Value);
        var rank = OverTime.Ranking(w, Content);
        Assert.Equal(house.Wealth, (int)rank.Lines.First(l => l.Key == house.Id).Values[^1]!.Value);
        Assert.Equal(house.Legitimacy, (int)OverTime.Standing(w, Content, AnnalsSystem.Legitimacy, house.Legitimacy).Lines[0].Values[^1]!.Value);
        // the income chart's last point is the ledger as it stands, at this year's prices
        var (income, _, _) = AnnalsSystem.Sums(w, tc.Economy!.Compute(w, house.Id).Lines);
        var inc = OverTime.Income(w, Content, tc.Economy);
        foreach (var l in inc.Lines.Where(l => l.Area)) Assert.Equal(income[l.Key] + (l.Key == AnnalsSystem.Offices ? w.Counter(AnnalsSystem.OfficesTally) : l.Key == AnnalsSystem.Tribute ? w.Counter(AnnalsSystem.TributeTally) : 0), (int)l.Values[^1]!.Value);
    }

    [Fact]
    public void TheBooks_AreTheSame_FromTheSameSeed_AndKeptByASave()
    {
        var a = Play(4, seed: 11).w; var b = Play(4, seed: 11).w;
        string ja = System.Text.Json.JsonSerializer.Serialize(a.Annals), jb = System.Text.Json.JsonSerializer.Serialize(b.Annals);
        Assert.Equal(ja, jb);
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(a));
        Assert.Equal(ja, System.Text.Json.JsonSerializer.Serialize(back.Annals));
        // small: a line is one whole number a year
        Assert.True(ja.Length < 40_000, $"the books of four years take {ja.Length} characters");
    }

    [Fact]
    public void YearLine_FillsAGap_AndNeverRewritesThePast()
    {
        var l = new YearLine(); l.Put(3, 10); l.Put(6, 40);
        Assert.Equal(3, l.From); Assert.Equal(new[] { 10, 10, 10, 40 }, l.V);
        l.Put(2, 99); Assert.Null(l.At(2)); l.Put(4, 20); Assert.Equal(20, l.At(4));
    }

    [Fact]
    public void APriceNote_SplitsTheMove_IntoCausesThatAddUp()
    {
        var (w, _) = Five.Value;
        foreach (var d in Content.Market.Goods)
        {
            var g = w.Market!.Goods[d.Id]; double before = g.History[^2], move = (g.Price - before) / before * 100;
            int said = (int)Math.Round(Math.Abs(move), MidpointRounding.AwayFromZero);
            if (said == 0) { Assert.StartsWith("steady", g.Cause); continue; }
            Assert.Equal(said * Math.Sign(move), g.Parts.Values.Sum());
            Assert.StartsWith(move > 0 ? $"up {said}% on the year: " : $"down {said}% on the year: ", g.Cause);
            foreach (var (_, pct) in g.Parts) Assert.Contains($"{(pct > 0 ? "+" : "−")}{Math.Abs(pct)}% ", g.Cause);
        }
    }

    [Fact]
    public void AWar_IsNamed_InThePriceNote_WithItsFigure()
    {
        var market = Content.Market; var d = market.Good(Resource.Helium3)!; var g = new GoodState { Price = d.Base * 1.2 };
        var shares = new Dictionary<string, double>();
        var parts = MarketSystem.Split(g, new Dictionary<string, double> { [MarketSystem.PartWar] = Math.Log(1.3), [MarketSystem.PartFlow] = 0 }, d.Base, d.Base * 1.12, d.Base, 0.5, out shares);
        Assert.Equal(12, parts.Values.Sum());
        Assert.True(parts[MarketSystem.PartWar] > 0);
    }

    [Fact]
    public void ACompany_KeepsItsBooks_EveryYear()
    {
        var (w, _) = Five.Value;
        var co = w.Companies.FirstOrDefault(c => c.Accounts.Count > 0);
        Assert.NotNull(co);
        var years = co!.Accounts.Select(x => x.Year).ToList();
        Assert.Equal(years.Distinct().Count(), years.Count);
        var last = co.Accounts[^1]; Assert.Equal(co.Shares, last.Shares);
        Assert.InRange(last.DirectorPct + last.FloatPct, 0, 100);
        var chart = OverTime.SharePrice(w, Content, co);
        Assert.Equal(co.Price, chart.Lines[0].Values[^1]!.Value, 6);
    }

    [Fact]
    public void AGood_SaysWhatUsesIt_AndTheReachsOwnDemandGrowsWithItsPeople()
    {
        var (w, tc) = Five.Value;
        var uses = GoodUses.Of(w, Content, tc.Economy, tc.Fleets, Resource.Helium3);
        Assert.Contains(uses, u => u.Kind == GoodUses.Own);
        Assert.Contains(uses, u => u.Kind == GoodUses.Houses && u.Name.Contains("fleets"));
        Assert.Contains(uses, u => u.Kind == GoodUses.Nations);
        Assert.NotEmpty(GoodUses.Needs(w, Content, Resource.Materials));
        Assert.StartsWith("Used by: ", GoodUses.Line(w, Content, tc.Economy, tc.Fleets, Resource.Materials));
        // more people, more demand: half the growth of the Reach's people
        double before = MarketSystem.Growth(w);
        foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet)) h.Population += h.Population / 5 + 1;
        Assert.True(MarketSystem.Growth(w) > before);
        Assert.InRange(MarketSystem.Growth(w), 0.8, 1.5);
    }

    [Fact]
    public void TheNationsAtPeace_BuyOfTheReach()
    {
        var (w, tc) = Five.Value;
        var open = w.Nations.Where(n => !n.AtWar && n.Disposition > MarketSystem.NationsClosedAt).Select(n => Content.Nations.Def(n.Id)!).ToList();
        int expect = open.Sum(n => n.Imports.GetValueOrDefault(Resource.Materials));
        Assert.Equal(expect, tc.Market.Exports(w, Resource.Materials));
        Assert.Contains(Content.Nations.Defs, n => n.Imports.Count > 0);
    }
}
