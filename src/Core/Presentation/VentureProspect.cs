using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What one venture founded in one place would earn the house a year and when it would pay back, reckoned as the venture table
/// reckons a row (CourtProjection's "Found a venture": the ledger's line for it, valued at the price the house would get after its spread
/// and its own weight on the market, beside the market's own price). A kinsman's request for a stake shows it next to the cost (the
/// persona playtest, round 2, M-02: "the yield of a relative's venture in the request, next to its cost").</summary>
public sealed record VentureProspect(string Name, string SystemName, long EarnsExact, long MarketExact, int PaybackYears)
{
    /// <summary>"9 years", or "never, at these prices", as the venture table writes it.</summary>
    public string PaysBack => PaybackYears == int.MaxValue ? "never, at these prices" : Counted.Years(PaybackYears);

    /// <summary>"a Shipyard Company at Sorrow, which would earn 847 credits a year at the price your house would get (800 at the market's)
    /// and pay back in 5 years": a sentence, not the venture table's signed cells (the Old Lion playthrough of 2026-12-17: "would earn
    /// +110 a year").</summary>
    public string Says =>
        $"{Counted.A(Name)} at {SystemName}, which would {(EarnsExact < 0 ? "lose" : "earn")} {(EarnsExact == 0 ? "nothing" : Money.Exact(Math.Abs(EarnsExact)) + " credits")} a year at the price your house would get"
        + (MarketExact != EarnsExact ? $" ({(MarketExact == 0 ? "nothing" : MarketExact < 0 ? "a loss of " + Money.Exact(-MarketExact) : Money.Exact(MarketExact))} at the market's)" : "")
        + (PaybackYears == int.MaxValue ? " and never pay back at these prices" : $" and pay back {(CostExact > 0 ? $"its whole cost of {Money.Exact(CostExact)} credits " : "")}in {Counted.Years(PaybackYears)}");
    /// <summary>What founding it costs in all, at this year's prices, in single credits: what the payback is of, which a stake asked for
    /// toward it is not (round 4, the veteran, I30: "+330 a year ... and pay back in 13 years" beside a stake of 2,000).</summary>
    public long CostExact { get; init; }

    public static VentureProspect? Of(TurnController tc, ContentDatabase content, House house, BusinessDef def, string systemId)
    {
        var w = tc.World; var vs = tc.Ventures; if (vs == null || tc.Economy is not { } eco) return null;
        var ahead = YearAhead.For(w, content.Holdings, eco, tc.Fleets, house, content.Trade, tc.Household);
        var net = (ahead?.Ledger ?? eco.Compute(w, house.Id, tc.Fleets)).Net;
        var line = vs.ProspectLine(w, house.Id, def, systemId);
        var sale = HouseValue.Of(w, content.Trade, house.Id, net, line, content.Holdings);
        double payback = sale.PerYear > 0 ? Economy.WorthOf(w, def.Cost) / sale.Worth : double.PositiveInfinity;
        return new VentureProspect(def.Name, w.Galaxy?.System(systemId)?.Name ?? systemId, (long)Math.Round(sale.Worth * Money.PerUnit), (long)Math.Round(Economy.WorthOf(w, line) * Money.PerUnit),
            double.IsInfinity(payback) ? int.MaxValue : (int)Math.Min(int.MaxValue - 1, Math.Ceiling(payback))) { CostExact = (long)Math.Round(Economy.WorthOf(w, def.Cost) * Money.PerUnit) };
    }
}
