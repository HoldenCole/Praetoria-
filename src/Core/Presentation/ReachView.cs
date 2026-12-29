using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>A house that is rising or falling: its place now and some years ago, what it is worth, by how much that has moved, and why as far as it shows.</summary>
public sealed record HouseMove(House House, Character? Head, int Place, int Was, long Worth, int Pct, string Why);
/// <summary>A party as the landscape sees it: its colour, who leads it, its seats, its houses and the worlds that follow it.</summary>
public sealed record PartyStand(Faction Party, House? Leader, Character? Head, int Seats, int Houses, int Worlds, int SeatsPct, bool Mine);
/// <summary>What the Reach is talking about: the matter, why it is so, whose faces are on it, and where to go for it.</summary>
public sealed record ReachIssue(string Id, int Weight, string Title, string Why, IReadOnlyList<string> Faces, string Go, string GoLabel);

/// <summary>
/// The State of the Reach (docs/LANDSCAPE.md, step 3): who is rising and who is falling, the parties by seats and by worlds, and the issue of the year with why it is
/// one. Everything is read from what stands; nothing here is kept. Deterministic and RNG-free.
/// </summary>
public static class ReachView
{
    public const int Back = 5;

    private static Character? Head(World w, House? h) => h == null ? null : Economy.HeadOf(w, h);

    /// <summary>Every house of the Reach by worth, with its place and worth some years ago.</summary>
    public static List<HouseMove> Moves(World w, MarketCatalog cat)
    {
        var houses = TheHouses.Of(w).ToList(); int then = Math.Max(1, w.Turn - Back);
        long? Then(House h) => w.Annals.Line(AnnalsSystem.House(h.Id, AnnalsSystem.WealthKey))?.At(then);
        var now = houses.OrderByDescending(h => h.Wealth).ThenBy(h => h.Id, StringComparer.Ordinal).Select((h, i) => (h.Id, at: i + 1)).ToDictionary(x => x.Id, x => x.at);
        var was = houses.Where(h => Then(h) != null).OrderByDescending(h => Then(h)).ThenBy(h => h.Id, StringComparer.Ordinal).Select((h, i) => (h.Id, at: i + 1)).ToDictionary(x => x.Id, x => x.at);
        return houses.Where(h => was.ContainsKey(h.Id)).Select(h => { long t = Then(h)!.Value; int pct = (int)Math.Clamp(Math.Round(100.0 * (h.Wealth - t) / Math.Max(20, Math.Abs(t))), -99, 999); return new HouseMove(h, Head(w, h), now[h.Id], was[h.Id], h.Wealth, pct, pct >= 0 && now[h.Id] > was[h.Id] + 2 ? "it has gained less than the houses round it" : Why(w, cat, h, pct >= 0)); }).ToList();
    }
    public static List<HouseMove> Rising(World w, MarketCatalog cat, int most = 4) => Moves(w, cat).Where(m => m.Pct > 4).OrderByDescending(m => (m.Was - m.Place) * 12 + m.Pct).ThenBy(m => m.House.Id, StringComparer.Ordinal).Take(most).ToList();
    public static List<HouseMove> Falling(World w, MarketCatalog cat, int most = 4) { var up = Rising(w, cat, most).Select(m => m.House.Id).ToHashSet(); return Moves(w, cat).Where(m => !up.Contains(m.House.Id) && (m.Pct < -4 || m.Place > m.Was + 2)).OrderBy(m => (m.Was - m.Place) * 12 + m.Pct).ThenBy(m => m.House.Id, StringComparer.Ordinal).Take(most).ToList(); }

    /// <summary>Why a house rises or falls, as far as it shows from outside: the one thing that says most.</summary>
    private static string Why(World w, MarketCatalog cat, House h, bool up)
    {
        if (!up)
        {
            if (w.Market?.Rushes.Where(r => r.RuinedId == h.Id && w.Turn - r.Ended <= Back).OrderByDescending(r => r.Ended).FirstOrDefault() is { } broke) return $"ruined when {RushSystem.NameOf(w, broke)} broke in year {broke.Ended}";
            if (w.Wars.Where(x => x.Involves(h.Id)).OrderBy(x => x.Lead(h.Id)).FirstOrDefault() is { } lost && lost.Lead(h.Id) < 0) return $"losing a war to {Foe(w, lost, h.Id)}";
            if (w.Sieges.Values.Any(s => w.Holding(s.HoldingId)?.OwnerId == h.Id)) return "a world of its own under siege";
            if (h.Debt > 0) return $"{Money.Credits(h.Debt)} in debt";
            if (w.Wars.FirstOrDefault(x => x.Involves(h.Id)) is { } dear) return $"paying for a war with {Foe(w, dear, h.Id)}";
            return "its worlds bring in less than they did";
        }
        if (RushSystem.Running(w).FirstOrDefault(r => r.LeaderId == h.Id && r.Worth > 1.1) is { } rush) return $"made by {RushSystem.NameOf(w, rush)}, which it leads";
        if (w.Market is { } m) foreach (var g in m.Goods.Values.OrderBy(g => g.Id, StringComparer.Ordinal)) { var s = CornerSystem.Standing(w, cat, g.Id); if (s.Top is { } t && t.HouseId == h.Id && CornerSystem.Cornered(t.Units, s.All)) return $"holding half of all the {Resource.Label(g.Id)} there is"; }
        if (w.Wars.Where(x => x.Involves(h.Id)).OrderByDescending(x => x.Lead(h.Id)).FirstOrDefault() is { } won && won.Lead(h.Id) > 0) return $"winning a war against {Foe(w, won, h.Id)}";
        if (w.Companies.Where(c => c.ControllerId == h.Id).OrderByDescending(c => c.Price * c.Shares).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() is { } firm) return $"directing {Counted.Mid(firm.Name)}";
        if (w.Businesses.Values.Count(b => b.OwnerId == h.Id) is > 1 and var v) return $"{v} ventures bringing money in";
        return "its worlds are well kept";
    }
    private static string Foe(World w, War x, string id) => w.House(x.HouseA == id ? x.HouseB : x.HouseA)?.Name ?? "a house that is gone";

    /// <summary>The parties, the largest first: the seats, the houses, and the worlds held by the houses that follow each.</summary>
    public static List<PartyStand> Parties(World w, Func<string, int> weight)
    {
        int all = Math.Max(1, TheHouses.Sitting(w).Sum(h => weight(h.Id))); string mine = w.Protagonist?.HouseId ?? "";
        return w.Factions.Select(f => { var lead = w.House(f.LeaderHouseId); int seats = f.Members.Sum(weight); return new PartyStand(f, lead, Head(w, lead), seats, f.Members.Count, f.Members.Sum(id => w.HoldingsOf(id).Count(x => x.IsPlanet)), (int)Math.Round(100.0 * seats / all), f.Members.Contains(mine)); })
            .OrderByDescending(p => p.Seats).ThenBy(p => p.Party.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>What the Reach is talking about, the weightiest first.</summary>
    public static List<ReachIssue> Issues(World w, ContentDatabase c, SenateSystem? senate = null)
    {
        var list = new List<ReachIssue>(); string mine = w.Protagonist?.HouseId ?? ""; IReadOnlyList<string> Of(params string?[] houses) => houses.Select(h => Head(w, w.House(h ?? ""))?.Id).Where(x => x != null).Select(x => x!).Distinct().ToList();
        if (w.Market is { } m)
        {
            foreach (var r in m.Rushes.Where(r => r.Broke && w.Turn - r.Ended <= 1))
                list.Add(new("broke", 92, $"{Cap(RushSystem.NameOf(w, r))} has broken", $"Shares that stood at {100 * r.Peak:0} are worth {100 * r.Worth:0}. {(w.House(r.RuinedId ?? "") is { } ruined ? $"{ruined.Name} led it, had borrowed on it, and is ruined. " : "")}Every company on the Exchange was sold to pay for it.", Of(r.RuinedId ?? r.LeaderId), "exchange:shares", "The Exchange"));
            foreach (var r in RushSystem.Running(w).Where(r => r.Worth >= 1.3))
                list.Add(new("rush", 48 + (int)Math.Min(34, 18 * (r.Worth - 1)), Cap(RushSystem.NameOf(w, r)), $"What was sold at 100 stands at {100 * r.Worth:0}, {Counted.Years(Math.Max(1, w.Turn - r.Started))} after {w.House(r.LeaderId)?.Name ?? "a house"} began to dig. Nobody knows when it stops: the chance that it breaks this year is about {RushSystem.BreakPct(r)} in the hundred, if the price of the good gives way.", Of(r.LeaderId), "exchange:shares", "The shares"));
            foreach (var d in c.Market.Goods)
            {
                var g = m.Good(d.Id); if (g == null || d.Base <= 0) continue; double at = g.Price / d.Base; string name = d.Name.ToLowerInvariant();
                if (at >= 1.6 && g.DearYears >= 2) list.Add(new("dear:" + d.Id, 40 + (int)Math.Min(24, 3 * g.DearYears + 10 * (at - 1.6)), $"The price of {name}", $"{d.Name} has stood dear for {Counted.Years(g.DearYears)}: {Money.Show(g.Price)} a unit against a usual {Money.Show(d.Base)}. {(g.Opening.Count > 0 ? $"New works are being dug, and begin to bring it up in year {g.Opening.Min(o => o.Due)}." : "Nobody is digging for more yet.")}", Of(CornerSystem.Standing(w, c.Market, d.Id).Top?.HouseId), "exchange:goods:" + d.Id, "The Exchange"));
                else if (at <= 0.62 && g.Works > 0) list.Add(new("glut:" + d.Id, 36, $"Too much {name}", $"Everyone who opened works while it was dear is digging now, and {name} fetches {Money.Show(g.Price)} against a usual {Money.Show(d.Base)}. The works will close until the price comes back.", Array.Empty<string>(), "exchange:goods:" + d.Id, "The Exchange"));
            }
            foreach (var r in w.Galaxy?.ReachRegions ?? new List<Galaxy.Region>())
                if (RegionMarket.Lanes(w, r.Id) is { shut: >= 0.4, why.Count: > 0 } lanes)
                    list.Add(new("shut:" + r.Id, r.Id == RegionMarket.HomeOf(w, mine) ? 74 : 52, $"{Cap(Counted.Mid(r.Name))} is shut in", $"{Cap(string.Join(", and ", lanes.why.Take(2)))}. Little comes in, and what it does not dig for itself is dear there.", Array.Empty<string>(), "exchange:regions", "Prices by region"));
        }
        if (w.HasFlag(FuelWar.Flag) && w.Wars.OrderByDescending(x => x.Since).FirstOrDefault(x => w.Characters.Values.Any(p => p.Flags.Contains(FuelWar.HouseChar) && x.Involves(p.HouseId))) is { } fuel)
            list.Add(new("fuel", 86, "A war for fuel", $"{w.House(fuel.HouseA)?.Name} and {w.House(fuel.HouseB)?.Name} are at war for the gas giants of {w.Galaxy?.System(FuelWar.Where(w))?.Name}. Helium-3 has been dear for years, and one of them had empty tanks.", Of(fuel.HouseA, fuel.HouseB), "galaxy:" + FuelWar.Where(w), "The place"));
        foreach (var n in w.Nations.Where(n => n.AtWar)) list.Add(new("beyond:" + n.Id, 80, $"War with {Counted.Mid(c.Nations.Def(n.Id)?.Name ?? n.Id)}", "The Reach is at war beyond its borders: fuel, crews and materials are bought ahead of need, and the Senate votes for the war's chest before anything else.", Array.Empty<string>(), "military:abroad", "The war"));
        if (w.Wars.Count > 0)
        {
            var big = w.Wars.OrderByDescending(x => FleetSystem.StrengthOf(w, x.HouseA) + FleetSystem.StrengthOf(w, x.HouseB)).ThenBy(x => x.HouseA, StringComparer.Ordinal).First(); bool ours = big.Involves(mine);
            list.Add(new("war", 42 + Math.Min(20, 5 * w.Wars.Count) + (ours ? 14 : 0), w.Wars.Count == 1 ? $"{w.House(big.HouseA)?.Name} against {w.House(big.HouseB)?.Name}" : $"{Cap(Counted.Word(w.Wars.Count))} wars at once",
                (w.Wars.Count > 1 ? $"The greatest is {w.House(big.HouseA)?.Name} against {w.House(big.HouseB)?.Name}, " : "It has gone on ") + $"since year {big.SinceYear}{(big.Why.Length > 0 ? ": " + big.Why.TrimEnd('.') : "")}.", Of(big.HouseA, big.HouseB), "military:wars", "The wars"));
        }
        if (senate != null && SenateSystem.Docket(w).FirstOrDefault(x => x.LawId.Length > 0) is { } act)
            list.Add(new("law", 56, "A law before the Senate", $"{w.House(act.ProposerHouseId)?.Name ?? "The Senate"} moves it: {senate.Describe(w, act).TrimEnd('.')}. The parties have positions on it, and are counting.", Of(act.ProposerHouseId), "senate:chamber", "The docket"));
        var worst = (w.Galaxy?.ReachRegions ?? new List<Galaxy.Region>()).Select(r => (r, law: RegionSystem.StateOf(w, r.Id).Lawlessness)).OrderByDescending(x => x.law).ThenBy(x => x.r.Id, StringComparer.Ordinal).FirstOrDefault();
        if (worst.r != null && worst.law >= 60) list.Add(new("raiders", 38, $"Raiders in {Counted.Mid(worst.r.Name)}", "They take a part of everything that travels its lanes. A fleet that lay there would bring them down, and nobody's fleet does.", Array.Empty<string>(), "galaxy", "The map"));
        if (list.Count == 0) list.Add(new("quiet", 0, "Nothing in particular", "No war of any size, no good that is hard to come by, and nothing before the Senate that anyone raises a voice for. It is the kind of year people miss afterwards.", Array.Empty<string>(), "", ""));
        return list.OrderByDescending(i => i.Weight).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>What a map of the parties says of a system: the party its holder follows, in its colour, and its note.</summary>
    public static (string accent, string says) PartyOf(World w, string? holder)
    {
        if (holder == null || w.House(holder) is not { } h || World.Outsider(holder)) return ("", ""); if (!PolitySystem.InReach(w, holder)) return ("", $"{h.Name} has left the Reach, and its parties with it");
        return FactionSystem.Of(w, holder) is { } f ? (f.Accent, f.LeaderHouseId == holder ? $"{Counted.Mid(f.Name)}, which {h.Name} leads" : Counted.Mid(f.Name)) : ("#8b8f9b", $"{h.Name} sits with no party");
    }

    /// <summary>What a map of trade says of a region for one good: its price there against the Reach's, in the hundred, what it digs and what it uses.</summary>
    public static (int pct, string says) TradeIn(World w, GoodDef d, string regionId)
    {
        if (w.Market?.Good(d.Id) is not { } g || regionId.Length == 0) return (100, ""); double here = RegionMarket.PriceIn(w, d, regionId); int pct = (int)Math.Round(100 * RegionMarket.Factor(w, d.Id, regionId));
        return (pct, $"{Money.Show(here)} a unit here{(pct == 100 ? "" : pct > 100 ? $", {pct - 100}% above the Reach's price" : $", {100 - pct}% below the Reach's price")}. The region brings up {g.LocalMade.GetValueOrDefault(regionId):0} and uses {g.LocalNeed.GetValueOrDefault(regionId):0}");
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
