using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// <c>praetoria fuel</c>: what a war costs in helium-3 (docs/MILITARY.md, "A fuel planner"). The player's house declares war on the nearest
/// house of the Reach with a world in the first year, sends its fleets at it, and buys on the Exchange what fuel the tanks lack each year,
/// for ten years (or <c>--turns</c>). Each year: the hulls in commission, what they burn, the price of a unit, what the year's fuel cost
/// against the house's income and the fleets' keep, and how many houses of the Reach rode dry. A passive player otherwise: the first
/// answer of every report.
/// </summary>
internal static class FuelProbe
{
    public static int Run(Options o)
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var scenarios = o.Scenario is "academy_crucible" or "all" ? new List<string> { "the_old_lion", "the_fallen_house", "the_circling_heir" } : new List<string> { o.Scenario };
        int seeds = Math.Max(1, Math.Min(o.Seeds, 10)), turns = o.Turns > 6 ? o.Turns : 10;
        Console.WriteLine($"=== Fuel at war · {Counted.Starts(scenarios.Count)} × {Counted.Seeds(seeds)} × {turns} years ===");
        double sumShare = 0, sumUnit = 0, sumKeepShare = 0; int years = 0, dryYears = 0, npcDry = 0, npcYears = 0;
        foreach (var sid in scenarios)
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, sid), seed); var tc = new TurnController(w, content);
                var ctx = new CommandContext(w, new Praetoria.Core.Rng.SplitMix64Rng(seed));
                Console.WriteLine($"-- {sid} seed {seed}");
                string? foe = null;
                for (int t = 0; t < turns && !w.IsDynastyDead; t++)
                {
                    foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
                    var me = w.Protagonist; if (me == null) break; var house = w.House(me.HouseId)!;
                    if (foe == null || !w.AtWar(house.Id, foe))
                    {
                        var seat = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).Select(h => h.SystemId).FirstOrDefault();
                        foe = w.Houses.Values.Where(h => h.Id != house.Id && w.OfTheReach(h.Id) && w.HoldingsOf(h.Id).Any(x => x.IsPlanet) && !w.AtWar(house.Id, h.Id))
                            .OrderBy(h => seat == null ? 0 : w.HoldingsOf(h.Id).Where(x => x.IsPlanet).Select(x => Math.Max(0, w.Galaxy!.Hops(seat, x.SystemId))).DefaultIfEmpty(99).Min()).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault()?.Id;
                        if (foe != null) tc.Fleets.DeclareWar(w, house.Id, foe);
                    }
                    // the fleets sail at the enemy's nearest world
                    if (foe != null && w.HoldingsOf(foe).FirstOrDefault(h => h.IsPlanet) is { } goal)
                        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.Moving && !f.IsAway && !f.Office && f.SystemId != goal.SystemId).OrderBy(f => f.Id, StringComparer.Ordinal).ToList())
                        { ctx.PoolsOf(me.Id).Treasury = Math.Max(ctx.PoolsOf(me.Id).Treasury, 1); var mv = new MoveFleetCommand(me.Id, f.Id, goal.SystemId, content.Fleets); if (mv.CanExecute(ctx)) mv.Execute(ctx); }
                    int burn = tc.Fleets.FuelBill(w, house.Id), hulls = FleetSystem.StrengthOf(w, house.Id), paid = 0;
                    double price = w.Market?.Good(Resource.Helium3)?.Price ?? 6;
                    int need = burn - house.Treasury.Helium3;
                    if (need > 0) { var buy = new BuyGoodCommand(me.Id, Resource.Helium3, need, content.Trade); paid = buy.Cost(w); if (buy.Refusal(ctx) == null) buy.Execute(ctx); else paid = 0; }
                    var fc = tc.Economy?.Forecast(w, house.Id, tc.Fleets); int net = fc?.Credits ?? 0;
                    int keep = w.Fleets.Values.Where(f => FleetSystem.BilledTo(f, RegionSystem.CapitalHolder(w)?.Id) == house.Id).Sum(f => tc.Fleets.Upkeep(f).Credits);
                    int gross = Math.Max(1, net + keep + (int)Math.Round(burn * price));
                    double fuelCost = burn * price; bool dry = w.HasFlag("fuel_short");
                    int npcAtWar = w.Houses.Values.Count(h => h.Id != house.Id && w.OfTheReach(h.Id) && w.EnemiesOf(h.Id).Any() && tc.Fleets.FuelBill(w, h.Id) > 0);
                    int npcDryNow = w.Houses.Values.Count(h => h.Id != house.Id && w.OfTheReach(h.Id) && tc.Fleets.FuelBill(w, h.Id) > 0 && FleetSystem.Unfuelled(w, h.Id));
                    int npcFleets = w.Houses.Values.Count(h => h.Id != house.Id && w.OfTheReach(h.Id) && tc.Fleets.FuelBill(w, h.Id) > 0);
                    npcDry += npcDryNow; npcYears += npcFleets;
                    Console.WriteLine($"   y{w.Turn,-3} hulls {hulls,3} · burn {burn,2} · tanks {house.Treasury.Helium3,3} · unit {price,5:F1} (base {content.Market.Goods.First(g => g.Id == Resource.Helium3).Base}) · bought {Math.Max(0, need)} for {paid,4} · fuel {fuelCost,5:F0} = {100 * fuelCost / gross,3:F0}% of income {gross,5} · keep {keep,4} ({100.0 * keep / gross,3:F0}%) · {(dry ? "DRY" : "fuelled")} · npc at war {npcAtWar}, dry {npcDryNow}/{npcFleets} · Reach made/used {w.Market?.Good(Resource.Helium3)?.LastProduction:F0}/{w.Market?.Good(Resource.Helium3)?.LastConsumption:F0} deficit {w.Market?.Good(Resource.Helium3)?.Deficit:F2} stock {w.Market?.Good(Resource.Helium3)?.Stock:F0}");
                    if (burn > 0) { sumShare += fuelCost / gross; sumKeepShare += (double)keep / gross; sumUnit += price; years++; if (dry) dryYears++; }
                    tc.EndTurn();
                }
            }
        if (years > 0) Console.WriteLine($"   mean over {years} years at war with a navy: a unit {Money.Show(sumUnit / years)} as the screen shows it · fuel {100 * sumShare / years:F0}% of income · keep {100 * sumKeepShare / years:F0}% · the player dry {dryYears} years · other houses with a navy dry {npcDry} of {npcYears} house-years");
        return 0;
    }
}
