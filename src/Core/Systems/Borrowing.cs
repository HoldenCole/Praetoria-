using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>What a house would borrow now, and for what.</summary>
public sealed record LoanWant(string HouseId, string HouseName, int Amount, string For);

/// <summary>
/// Houses that want a loan (docs/WEALTH.md, "Who would borrow"; the persona playtest: "every house I tried was 'not short of coin'"). A
/// house wants to borrow when what it has begun outruns its coin: a work or a venture being built whose unpaid cost is more than its
/// treasury; a war with fleets to keep at sea and less than <see cref="WarChestYears"/> years of their keep in hand; the rest of a dowry its
/// contract promised. It wants the least of the offered sums that covers the gap. The Lend tab lists them, and a house that wants a loan
/// takes one whatever its treasury, at the rate it bears; another house's steward with coin to spare lends to it. RNG-free.
/// </summary>
public static class Borrowing
{
    public const int WarChestYears = 2, HullKeep = 1, LenderKeeps = 50;

    /// <summary>The least offered sum that covers a gap, or the largest.</summary>
    public static int SumFor(int gap) => DealingsSystem.LoanSizes.Where(s => s >= gap).DefaultIfEmpty(DealingsSystem.LoanSizes.Max()).Min();

    public static LoanWant? Want(World w, House h)
    {
        if (World.Outsider(h.Id)) return null;
        int have = Math.Max(0, h.Treasury.Credits);
        // a build: what is still to pay on the dearest thing it has begun
        var build = w.Projects.Where(p => p.OwnerId == h.Id && p.CompanyId.Length == 0 && !p.Paused)
            .Select(p => (p, left: Math.Max(0, p.Cost.Credits - p.Paid.Credits))).Where(x => x.left > have).OrderByDescending(x => x.left).ThenBy(x => x.p.Id, StringComparer.Ordinal).FirstOrDefault();
        if (build.p != null) return new LoanWant(h.Id, h.Name, SumFor(build.left - have), $"to finish its {Counted.Bare(Lower(build.p.Name))}");
        // a war: its fleets' keep for two years
        if (w.Wars.FirstOrDefault(x => x.Involves(h.Id)) is { } war)
        {
            int hulls = w.Fleets.Values.Where(f => f.OwnerId == h.Id).Sum(f => f.Strength), chest = hulls * HullKeep * WarChestYears;
            if (hulls > 0 && have < chest) { string foe = w.House(war.HouseA == h.Id ? war.HouseB : war.HouseA)?.Name ?? "its enemy"; return new LoanWant(h.Id, h.Name, SumFor(chest - have), $"to keep its fleets at sea in its war with {foe}"); }
        }
        // a dowry: the rest of what a contract promised
        if (w.Marriages.FirstOrDefault(m => m.DowryFrom == h.Id && m.DowryAgreed > m.Dowry && m.Since >= w.Turn - 3) is { } mar && mar.DowryAgreed - mar.Dowry > have)
            return new LoanWant(h.Id, h.Name, SumFor(mar.DowryAgreed - mar.Dowry - have), "to pay the rest of a dowry");
        return null;
    }

    /// <summary>Every house but the player's that wants a loan now, the largest first; and, asked for a lender, none at war with it (the persona
    /// loop, round 2, L-04: "House Harrow would borrow 2,000 to keep its fleets at sea in its war with House Voss", offered to House Voss).</summary>
    public static List<LoanWant> Borrowers(World w, string? lenderId = null) =>
        TheHouses.Of(w).Where(h => h.Id != w.Protagonist?.HouseId && (lenderId == null || (h.Id != lenderId && !w.AtWar(h.Id, lenderId)))).Select(h => Want(w, h)).Where(x => x != null).Select(x => x!)
            .OrderByDescending(x => x.Amount).ThenBy(x => x.HouseId, StringComparer.Ordinal).ToList();

    /// <summary>A line for the Lend tab: "House Pike would borrow 3,000 to finish its shipyard".</summary>
    public static string Says(LoanWant x) => $"{x.HouseName} would borrow {Money.Show(x.Amount)} {x.For}";

    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
}
