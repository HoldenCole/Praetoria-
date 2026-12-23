using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Rivals that fight back (docs/MILITARY.md, "Rivals that fight back"; the price trend, 2026-12-23: "Harrow had 3 hulls and was finished
/// after one battle; most houses have 0 to 2"). Two things the other houses now do by the player's own commands and out of their own
/// treasuries. A house keeps a navy in keeping with its worlds and its rank (<see cref="NavyWanted"/>): under it, it buys what the hull
/// lacks and lays one down each year, and two in a war or after a beating (<see cref="Arm"/>). And neighbours fall out: every few years a
/// house goes to war with one near it, for blood, for ill will or for a world it wants (<see cref="Neighbours"/>). RNG-free.
/// </summary>
public sealed partial class NpcAi
{
    /// <summary>Hulls a house wants for each world it holds, over a first squadron of two; and what a war adds.</summary>
    public const int HullsAWorld = 2, FirstSquadron = 2, WarHulls = 3;
    /// <summary>Years after a lost battle that a house builds as if still at war.</summary>
    public const int RearmYears = 5;
    /// <summary>The Reach's neighbour wars: the years between two, how many may burn at once, and how far apart the two seats may lie.</summary>
    public const int QuarrelYears = 3, QuarrelsAtOnce = 3, QuarrelHops = 4;
    /// <summary>The regard under which a head will fight a neighbour, and the hulls it must have.</summary>
    public const int QuarrelRegard = -10, QuarrelHulls = 4;
    /// <summary>Fuel this many times its usual price is dear (the market stops at twice it): a house at peace lays no more hulls until it falls.</summary>
    public const double DearFuel = 1.5;
    public const string QuarrelKey = "neighbour_war_turn", QuarrelsKey = "neighbour_wars", LastHullsKey = "navy_was:", BeatenKey = "navy_beaten:";

    /// <summary>The navy a house of the Reach would keep: two hulls, two for each world, its rank, and three more at war.</summary>
    public static int NavyWanted(World w, House h, TitleCatalog? titles)
    {
        int worlds = w.HoldingsOf(h.Id).Count(x => x.IsPlanet);
        return worlds == 0 ? 0 : FirstSquadron + HullsAWorld * worlds + (titles?.RankOf(h.Title) ?? 0) + (Rearming(w, h) ? WarHulls : 0);
    }
    private static bool Rearming(World w, House h) => w.EnemiesOf(h.Id).Any() || w.Counter(BeatenKey + h.Id) is var y && y > 0 && w.Turn - y < RearmYears;

    /// <summary>The hulls of each house, counted every year: one that has lost two or more, and half of what it had, was beaten.</summary>
    private static void CountHulls(World w)
    {
        foreach (var id in w.Houses.Keys.Where(id => !World.Outsider(id)).OrderBy(id => id, StringComparer.Ordinal))
        {
            int have = FleetSystem.StrengthOf(w, id), was = w.Counter(LastHullsKey + id);
            if (was - have >= 2 && have * 2 <= was) w.WorldCounters[BeatenKey + id] = w.Turn;
            if (have > 0 || was > 0) w.WorldCounters[LastHullsKey + id] = have;
        }
    }

    /// <summary>Lay hulls until the house has the navy it wants: the heaviest it can pay for of the lighter classes, buying the materials
    /// and metals it lacks. The coin comes from above half its reserve; at war or after a beating, from the whole treasury.</summary>
    private bool Arm(World world, House house, Character head, FleetRules rules, CommandExecutor executor, CommandContext ctx)
    {
        int have = FleetSystem.StrengthOf(world, house.Id), want = NavyWanted(world, house, Titles); if (have >= want) return false;
        var yard = world.HoldingsOf(house.Id).Where(h => h.IsPlanet && h.SystemId != "" && FleetSystem.UnderGuns(world, h) == null).OrderByDescending(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        if (yard == null) return false;
        bool war = Rearming(world, house);
        // in peace a keel every other year, so the worlds are built up as well, and none while fuel is dear across the Reach
        if (!war && have >= FirstSquadron && ((world.Turn + (int)(FeudHash(house.Id) % 2)) % 2 != 0 || MarketSystem.PriceOf(world, Trade.Market, Resource.Helium3) >= DearFuel * (Trade.Market.Good(Resource.Helium3)?.Base ?? 1))) return false;
        var classes = ShipClasses ?? ShipClassCatalog.Empty; bool laid = false;
        int purse() => war ? house.Treasury.Credits : Paper(house);
        for (int n = 0; n < Math.Min(war ? 2 : 1, want - have); n++)
        {
            bool one = false;
            foreach (var cid in classes.IsEmpty ? new[] { rules.DefaultClass } : classes.Defs.OrderByDescending(c => c.Attack + c.Defense).Select(c => c.Id).ToArray())
            {
                var cls = classes.Resolve(cid); if (cls.Requires is { Length: > 0 } || cls.MinTitleRank > (Titles?.RankOf(house.Title) ?? 0)) continue;
                var due = RaiseFleetCommand.DueNow(cls, 1); int coin = due.Credits; var buys = new List<BuyGoodCommand>(); bool can = due.Manpower <= house.Treasury.Manpower;
                foreach (var r in new[] { Resource.Materials, Resource.RareEarths, Resource.Exotics, Resource.Isotopes })
                {
                    int lack = due.Get(r) - house.Treasury.Get(r); if (lack <= 0) continue;
                    var buy = new BuyGoodCommand(head.Id, r, lack, Trade); if (buy.Refusal(ctx) != null) { can = false; break; }
                    buys.Add(buy); coin += buy.Cost(world);
                }
                if (!can || coin > purse()) continue;
                foreach (var b in buys) executor.TryExecute(b, ctx);
                if (executor.TryExecute(new RaiseFleetCommand(head.Id, yard.Id, rules, classes, cid, Titles), ctx)) { one = laid = true; break; }
            }
            if (!one) break;
        }
        return laid;
    }

    /// <summary>Neighbours fall out: at most one new war between other houses in <see cref="QuarrelYears"/> years and
    /// <see cref="QuarrelsAtOnce"/> at once. The house with the best cause goes: blood owed first, then the worst regard, then a grasping
    /// head that outguns a neighbour by half and wants its nearest world. Never on the player's house, whose wars have causes of their own.</summary>
    private void Neighbours(List<Character> npcs, FleetRules rules, CommandExecutor executor, CommandContext ctx)
    {
        var w = ctx.World; var mine = w.Protagonist?.HouseId;
        if (w.Galaxy == null || w.Turn < 2 || TutorialSystem.Running(w) || w.CivilWar != null || w.Turn - w.Counter(QuarrelKey) < QuarrelYears) return;
        if (w.Wars.Count(x => !x.Involves(mine ?? "") && !World.Outsider(x.HouseA) && !World.Outsider(x.HouseB)) >= QuarrelsAtOnce) return;
        string? Seat(string id) => w.HoldingsOf(id).Where(h => h.IsPlanet && h.SystemId.Length > 0).OrderByDescending(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault()?.SystemId;
        var able = w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id) && h.Id != PirateSystem.HouseId && h.Bloc != RegionSystem.FreeholdsBloc && !w.EnemiesOf(h.Id).Any())
            .Select(h => (h, head: npcs.FirstOrDefault(c => c.HouseId == h.Id), seat: Seat(h.Id), n: FleetSystem.StrengthOf(w, h.Id))).Where(x => x.head != null && x.seat != null).OrderBy(x => x.h.Id, StringComparer.Ordinal).ToList();
        var best = (score: 0, from: able.FirstOrDefault(), to: able.FirstOrDefault(), why: "");
        foreach (var a in able.Where(x => x.n >= QuarrelHulls)) foreach (var b in able.Where(x => x.h.Id != a.h.Id))
        {
            int hops = w.Galaxy.Hops(a.seat!, b.seat!); if (hops <= 0 || hops > QuarrelHops || a.n < b.n) continue;
            if (FleetSystem.Truce(w, a.h.Id, b.h.Id) != null || FleetSystem.Spent(w, b.h.Id)) continue;
            int regard = w.GetRelationship(a.head!.Id, b.head!.Id)?.Disposition ?? 0; bool blood = FeudSystem.Between(w, a.h.Id, b.h.Id);
            bool grasping = a.head.NatureTraits.Any(t => t is "Ambitious" or "Ruthless" or "Proud" or "Arrogant" or "Cruel" or "Vengeful");
            var (score, why) = blood ? (300, "for the blood between them") : regard <= QuarrelRegard ? (100 - regard, "over an old quarrel") : grasping && a.n * 2 >= b.n * 3 && regard < 25 ? (50, "for a world it wants") : (0, "");
            if (score == 0) continue;
            score += (QuarrelHops - hops) * 8 + (int)(FeudHash(a.h.Id + b.h.Id + w.Turn / QuarrelYears) % 20);
            if (score > best.score) best = (score, a, b, why);
        }
        if (best.score == 0 || !executor.TryExecute(new DeclareWarCommand(best.from.head!.Id, best.to.h.Id, rules), ctx)) return;
        w.WorldCounters[QuarrelKey] = w.Turn; w.WorldCounters[QuarrelsKey] = w.Counter(QuarrelsKey) + 1;
        w.Log($"{best.from.h.Name} went to war with {best.to.h.Name} {best.why}.");
    }
    private static uint FeudHash(string s) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } h ^= h >> 15; h *= 2246822519; return h ^ h >> 13; }
}
