using System.Text.RegularExpressions;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The question before a house asks its bench to choose between it and its leader (<see cref="FactionSystem.Challenge"/>), as the confirm
/// box shows it (the persona loop, round 2, N-08: "Thirty lines in one paragraph; the buttons sit below the frame"). The words keep what
/// it comes to (the two counts, what is won or lost, the cost); each house of the bench is a row of a table instead: its seats, which of
/// the two it would back, and why. The rows add up to the counts the words give: your own seats and those for you, the leader's own and
/// those for the leader. Read only.
/// </summary>
public static class BenchAsk
{
    /// <summary>A row of the table: the house, its seats, whether it would back you (else the leader, named), and why.</summary>
    public sealed record Backer(string HouseId, string House, int Seats, bool ForYou, string Leader, string Why);

    /// <summary>The words without the list of houses, and the table's rows: your house first, then the leader's, then the members by their
    /// seats. Empty rows where the house sits on no bench or leads it.</summary>
    public static (string text, List<Backer> rows) Of(World w, Func<string, int> weight, string houseId, string says)
    {
        var rows = new List<Backer>();
        var f = FactionSystem.Of(w, houseId); var backers = FactionSystem.LeadBackers(w, weight, houseId);
        if (f == null || backers == null) return (says, rows);
        string leader = w.House(f.LeaderHouseId)?.Name ?? f.LeaderHouseId;
        rows.Add(new Backer(houseId, w.House(houseId)?.Name ?? houseId, weight(houseId), true, leader, "your own house"));
        rows.Add(new Backer(f.LeaderHouseId, leader, weight(f.LeaderHouseId), false, leader, "its own house, which leads the bench"));
        rows.AddRange(backers.Select(b => new Backer(b.houseId, w.House(b.houseId)?.Name ?? b.houseId, b.seats, b.forMine, leader, b.why))
            .OrderByDescending(b => b.Seats).ThenBy(b => b.House, StringComparer.Ordinal));
        return (Plain(says), rows);
    }

    private static readonly Regex Lists = new(@" \((?:with [^()]*|its own seats only)\)", RegexOptions.Compiled);

    /// <summary>The words with the houses taken out, for the table says them: the "(with House Fane, House Garrick, ...)" after each count and
    /// the sentence "House by house: ...". What is left is the two counts, what comes of it, and the cost.</summary>
    public static string Plain(string says)
    {
        string s = says;
        int a = s.IndexOf(" House by house: ", StringComparison.Ordinal);
        if (a >= 0 && s.IndexOf(". You would ", a, StringComparison.Ordinal) is var b and >= 0) s = s[..a] + s[(b + 1)..];
        return Lists.Replace(s, "");
    }
}
