using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>A house's lean on a motion broken into its parts (persona playtest, round 1, C-03: "Before the vote, a hover on each house's
/// lean that breaks it into parts: bench +1, estate it courts +2, regard toward the mover −1, pledge, whip"). The parts are the count's
/// own (<see cref="SenateSystem.Why"/>), so they sum to the lean the count reads: the bench's line and its leader, the estates it
/// courts, what its head thinks of the mover, its coin, a bought vote, a favour owed, a whip, what the motion does to its own holdings.
/// A vote declared, owed or pledged is said over the lean, since it is counted as declared whatever the lean.</summary>
public static class LeanParts
{
    /// <summary>The parts, heaviest first, and their sum.</summary>
    public static (List<(string why, int by)> parts, int lean) Of(World w, SenateSystem senate, Motion m, string houseId)
    {
        // parts in the same words are one line, their sum (persona playtest, round 2, C-20: "+2 It depends on House Serval" twice)
        var parts = senate.Why(w, m, houseId).GroupBy(x => x.why, StringComparer.Ordinal).Select(g => (why: g.Key, by: g.Sum(x => x.by))).ToList();
        return (parts, parts.Sum(x => x.by));
    }

    /// <summary>The tooltip: a line for each part with its sign and size, the sum, and how the house is counted.</summary>
    public static string Tip(World w, SenateSystem senate, Motion m, string houseId)
    {
        var (parts, lean) = Of(w, senate, m, houseId); string name = w.House(houseId)?.Name ?? houseId;
        var lines = new List<string> { $"{name} leans {Signed(lean)}, part by part:" };
        lines.AddRange(parts.Select(x => $"{Signed(x.by)}  {Cap(x.why)}"));
        if (parts.Count == 0) lines.Add("nothing moves it either way");
        lines.Add($"= {Signed(lean)}: {(lean > 0 ? "for it" : lean < 0 ? "against it" : "it abstains")}, above nought for and below it against.");
        if (m.Votes.TryGetValue(houseId, out int cast))
        {
            var pledge = DealingsSystem.PledgeOn(w, houseId, m.Id); string to = pledge != null ? w.House(pledge.ToHouseId)?.Name ?? pledge.ToHouseId : "";
            lines.Add($"It has declared {(cast > 0 ? "for it" : cast < 0 ? "against it" : "that it abstains")}{(pledge != null ? $", {(pledge.Paid ? "its vote bought by" : "its word given to")} {to}" : "")}: it is counted so, whatever it leans.");
        }
        else if (senate.Owes(w, m, houseId)) lines.Add("It owes your house a favour, and votes for your motion whatever it leans.");
        return string.Join("\n", lines);
    }

    public static string Signed(int n) => n > 0 ? "+" + n : n < 0 ? "−" + (-n) : "0";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
