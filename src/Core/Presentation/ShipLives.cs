using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The lives of ships (docs/MILITARY.md; the price trend, 2026-12-23: "The Indomitable II went down and I felt it for a second; nothing had told
/// me who she was"). A ship keeps her name for life (<see cref="HullBook"/>), and each battle's record keeps the names of both lines, so where
/// she has fought is read back from the records and nothing more is kept. What her crew say of her is one line of a pool, by her name and house.
/// </summary>
public static class ShipLives
{
    /// <summary>A battle a ship came through: where, in what year, and whether her side held the field.</summary>
    public sealed record Fight(string Place, int Year, bool Won);

    /// <summary>The battles a ship of a house has fought in, the oldest first, before <paramref name="beforeTurn"/>.</summary>
    public static List<Fight> Fought(World w, string houseId, string name, int beforeTurn = int.MaxValue) => name.Length == 0 ? new()
        : w.Battles.Where(b => b.Turn < beforeTurn && (b.AttackerId == houseId ? b.AttackerNames : b.DefenderId == houseId ? b.DefenderNames : Empty).Contains(name))
            .Select(b => new Fight(b.Place, b.Year, b.WinnerId == houseId)).ToList();
    private static readonly List<string> Empty = new();

    /// <summary>What her crew would tell you of her; "" where there are no words for it.</summary>
    public static string KnownFor(BattleWords words, string houseId, string name) => Line(words, "known_for", houseId + "|" + name);
    private static string Line(BattleWords words, string pool, string key, int turn = 0) => words.Ships.TryGetValue(pool, out var l) && l.Count > 0 ? l[(int)((Hash(turn > 0 ? pool : key) % 9973 + (ulong)turn) % (ulong)l.Count)] : "";   // with a year given the pool is walked by it, and no line comes back until all have been said

    /// <summary>"She fought at Cinder Gate in year 2, and twice at Oriel." "" for one that has not been in a battle.</summary>
    public static string Honours(IReadOnlyList<Fight> f)
    {
        if (f.Count == 0) return "";
        var said = f.GroupBy(x => x.Place).Select(g => g.Count() == 1 ? $"at {g.Key} in year {g.First().Year}" : $"{(g.Count() == 2 ? "twice" : Counted.Word(g.Count()) + " times")} at {g.Key}").ToList();
        if (said.Count > 4) said = said.Take(3).Append($"in {Counted.Word(said.Count - 3)} other places").ToList();
        return "She has fought " + (said.Count == 1 ? said[0] : string.Join(", ", said.Take(said.Count - 1)) + " and " + said[^1]) + ".";
    }

    /// <summary>A ship in a tooltip, after her name: her battles, then what she is known for.</summary>
    public static string Says(World w, BattleWords words, string houseId, string name, int beforeTurn = int.MaxValue)
    {
        string h = Honours(Fought(w, houseId, name, beforeTurn)), k = KnownFor(words, houseId, name);
        return h.Length > 0 && k.Length > 0 ? h + " " + k : h + k;
    }

    /// <summary>The ships of a fleet by name, the most fought first: its class and how many battles she has come through.</summary>
    public static List<(string Name, string Class, int Fights)> Aboard(World w, Fleet f, IEnumerable<(string Id, string Name, int Count)> classes) =>
        classes.SelectMany(c => Enumerable.Range(0, c.Count).Select(k => (Name: HullBook.Name(w, f.Id, c.Id, k), Class: c.Name))).Where(x => x.Name.Length > 0)
            .Select(x => (x.Name, x.Class, Fights: Fought(w, f.OwnerId, x.Name).Count)).OrderByDescending(x => x.Fights).ToList();

    /// <summary>The ship of a line with the most battles behind her, and how many; none where no ship of it has fought.</summary>
    public static (string Name, List<Fight> Fights)? Oldest(World w, string houseId, IEnumerable<string> names, int beforeTurn = int.MaxValue)
    {
        var best = names.Where(n => n.Length > 0).Select(n => (n, f: Fought(w, houseId, n, beforeTurn))).OrderByDescending(x => x.f.Count).ThenBy(x => x.n, StringComparer.Ordinal).FirstOrDefault();
        return best.f is { Count: > 0 } ? (best.n, best.f) : null;
    }

    /// <summary>What is said of a ship lost in a battle: how she went, and where she had fought before it. Of several lost, the one that had fought
    /// the most.</summary>
    public static string Farewell(World w, BattleWords words, string houseId, IReadOnlyList<string> lost, int turn)
    {
        if (lost.Count == 0) return "";
        var old = Oldest(w, houseId, lost, turn); string name = old?.Name ?? lost[0]; if (name.Length == 0) return "";
        string went = Line(words, "lost", "", CommandLives.Walk(w, turn)).Replace("{ship}", name); if (went.Length == 0) return "";
        return old is { } o ? went + " " + Honours(o.Fights).Replace("She has fought", "She had fought") : went;
    }

    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h; }
}
