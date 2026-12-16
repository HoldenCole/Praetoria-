using System.Text;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Where each house's seats come from, kept as each year opens, so that a change in the player's seats or in the chamber's size is said
/// with its cause in the year in brief and on the seats figure (persona playtest, round 2, C-06; docs/SENATE.md, "Seats that change").
/// RNG-free.
/// </summary>
public sealed partial class SenateSystem
{
    /// <summary>Every house's seats and their parts as this year opened, and as the last one did; and the last change in the player's.</summary>
    public const string SeatsOpenFact = "senate_seats_open", SeatsLastFact = "senate_seats_last", SeatsChangeFact = "senate_seats_change";

    /// <summary>The parts of a house's seats, in the order <see cref="Weight"/> adds them: its influence in the Senate, its rank, a head on
    /// the bench, the offices it holds, its name in the orders, and the laws.</summary>
    public int[] SeatParts(World w, string houseId)
    {
        var h = w.House(houseId); if (h == null || World.Outsider(houseId) || !PolitySystem.InReach(w, houseId)) return new int[6];
        var head = Economy.HeadOf(w, h);
        return new[]
        {
            h.SphereInfluence.GetValueOrDefault("senate"), _titles.RankOf(h.Title), head is { CareerTrack: "law" } && head.CareerRank >= ProposerLawRank ? 1 : 0,
            OfficeSystem.HeldBy(w, houseId).Sum(o => _offices.Def(o.OfficeId)?.Weight ?? 0), OrderSystem.WeightOf(w, h), PolicySystem.Modifier(w, Policies, houseId, "senate_weight"),
        };
    }

    /// <summary>As the year opens: the snapshot of the year before becomes the last, and every house's seats are kept as they are now.
    /// The player's own change, if any, is kept to be said on the seats figure until the next.</summary>
    public void MarkSeats(World w)
    {
        if (ReadSeats(w, SeatsOpenFact) is { } was && was.turn == w.Turn) return;
        if (w.Facts.TryGetValue(SeatsOpenFact, out var open)) w.Facts[SeatsLastFact] = open;
        var sb = new StringBuilder().Append(w.Turn);
        foreach (var h in TheHouses.Of(w).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            sb.Append('|').Append(h.Id).Append('=').Append(Weight(w, h.Id));
            foreach (var part in SeatParts(w, h.Id)) sb.Append(',').Append(part);
            sb.Append(';').Append(h.Name.Replace('|', ' ').Replace(';', ' '));   // its name, said if it passes out of the rolls
        }
        w.Facts[SeatsOpenFact] = sb.ToString();
        if (w.Protagonist?.HouseId is { } mine && SeatsSay(w, mine).mine is { } said) w.Facts[SeatsChangeFact] = $"{w.Turn - 1}|{said.text}";
    }

    private static (int turn, Dictionary<string, int[]> houses, Dictionary<string, string> names)? ReadSeats(World w, string key)
    {
        if (!w.Facts.TryGetValue(key, out var s) || s.Length == 0) return null;
        var bits = s.Split('|'); if (!int.TryParse(bits[0], out int turn)) return null;
        var houses = new Dictionary<string, int[]>(StringComparer.Ordinal); var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var b in bits.Skip(1))
        {
            int eq = b.IndexOf('='); if (eq <= 0) continue;
            string id = b[..eq], rest = b[(eq + 1)..]; int semi = rest.IndexOf(';');
            if (semi >= 0) { names[id] = rest[(semi + 1)..]; rest = rest[..semi]; }
            houses[id] = rest.Split(',').Select(x => int.TryParse(x, out int v) ? v : 0).ToArray();
        }
        return (turn, houses, names);
    }

    /// <summary>Why a house's seats moved between two snapshots (seats first, then its parts), each part that moved with its figure.</summary>
    private string SeatWhy(World w, int[]? was, int[]? now, bool left)
    {
        if (was == null) return "new to the rolls";
        if (now == null) return "passed out of the rolls";
        if (left) return "gone out of the Reach, and out of its Senate";
        var parts = new List<string>();
        for (int i = 0; i < 6; i++)
        {
            int a = was.ElementAtOrDefault(i + 1), b = now.ElementAtOrDefault(i + 1), by = b - a; if (by == 0) continue;
            string rankName = _titles.ByRank.FirstOrDefault(t => t.Rank == b)?.NameIn(w.Era) ?? "rank " + b;
            parts.Add((i switch
            {
                0 => by > 0 ? "its influence in the Senate rose" : "its influence in the Senate fell",
                1 => by > 0 ? "raised to " + rankName : "lowered to " + rankName,
                2 => by > 0 ? "its head rose to the bench" : "its head sits on the bench no longer",
                3 => by > 0 ? "an office won" : "an office given up",
                4 => by > 0 ? "its name in arms or trade or its clients grew" : "its name in arms or trade or its clients fell",
                _ => by > 0 ? "the laws of the Reach weigh it more" : "the laws of the Reach weigh it less",
            }) + $" ({Counted.Signed(by)})");
        }
        // a house's causes are one list ("rose (+2), an office won (+3) and ..."); the chamber's line keeps its semicolons for the houses
        // (the Institute playthrough, 2026-12-16: one house's three causes and the next house all ran together on semicolons)
        return parts.Count switch { 0 => "its seats were at their floor of one", 1 => parts[0], _ => string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1] };
    }

    /// <summary>What moved over the year just ended: the player's seats, with the cause; and the chamber's size, with the houses that moved
    /// it most. Null for what did not move, or before two years have been kept.</summary>
    public ((string text, int by)? mine, (string text, int by)? chamber) SeatsSay(World w, string? mine)
    {
        if (ReadSeats(w, SeatsLastFact) is not { } last || ReadSeats(w, SeatsOpenFact) is not { } open) return (null, null);
        int Seats(int[]? x) => x?.ElementAtOrDefault(0) ?? 0;
        (string, int)? me = null;
        if (mine != null && (last.houses.GetValueOrDefault(mine), open.houses.GetValueOrDefault(mine)) is var (a, b) && Seats(a) != Seats(b) && a != null)
            me = ($"Your house sits {Seats(b)} now, from {Seats(a)}: {SeatWhy(w, a, b, Seats(b) == 0 && b != null)}.", Seats(b) - Seats(a));
        int was = last.houses.Values.Sum(Seats), now = open.houses.Values.Sum(Seats);
        (string, int)? chamber = null;
        if (was != now)
        {
            var moved = last.houses.Keys.Union(open.houses.Keys).Distinct()
                .Select(id => (id, a: last.houses.GetValueOrDefault(id), b: open.houses.GetValueOrDefault(id))).Select(x => (x.id, x.a, x.b, by: Seats(x.b) - Seats(x.a))).Where(x => x.by != 0)
                .OrderByDescending(x => Math.Abs(x.by)).ThenBy(x => x.id, StringComparer.Ordinal).ToList();
            string Name(string id) => w.House(id)?.Name ?? last.names.GetValueOrDefault(id) ?? id;
            var named = moved.Take(3).Select(x => $"{Name(x.id)} {Counted.Signed(x.by)}, {SeatWhy(w, x.a, x.b, Seats(x.b) == 0 && x.b != null)}").ToList();
            var rest = moved.Skip(3).ToList(); int restBy = rest.Sum(x => x.by);
            chamber = ($"The chamber sits {now}, from {was}: {string.Join("; ", named)}{(rest.Count == 0 ? "" : restBy == 0 ? $"; and {Counted.Houses(rest.Count)} more, whose gains and losses cancel out" : $"; and {Counted.Houses(rest.Count)} more, {Counted.Signed(restBy)} between them")}.", now - was);
        }
        return (me, chamber);
    }

    /// <summary>The last change in the player's seats, with its year and cause, for the seats figure; null if none has been kept.</summary>
    public static string? LastSeatChange(World w) =>
        w.Facts.TryGetValue(SeatsChangeFact, out var s) && s.IndexOf('|') is > 0 and var bar && int.TryParse(s[..bar], out int year) ? $"In year {year}: {s[(bar + 1)..]}" : null;
}
