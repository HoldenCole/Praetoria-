using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The ties that politics and marriage make between two people, held while their cause stands (docs/LIFE.md, "Kin by marriage, and loyalty
/// to the bench"; the persona playtest, round 1, I-01: "I married my heir into House Harker, voted with my bench every time but one, and in
/// year 11 the bench leader thinks −8 of me. Loyalty earns nothing; marriage earns +2").
/// <para><b>Kin by marriage.</b> A marriage between someone of the player's house (by blood or by birth) and someone of another house makes
/// the head of that house and the player kin: each thinks <see cref="KinBase"/> the better of the other, <see cref="KinCustomary"/> more for
/// a customary dowry and <see cref="KinRich"/> more for a rich one, half of it while the couple live apart, and <see cref="KinMore"/> more
/// for each further marriage between the houses, to <see cref="KinMost"/>. It is held while the marriage stands: reckoned again at the
/// wedding, at a divorce and a death, and every year, so a new head of either house is kin at once and a marriage ended takes it away. A
/// head who is one of the married pair has the marriage's own regard and no more.</para>
/// <para><b>Loyal to the bench.</b> Each vote the player casts with the line of their bench's leader makes the leader's head think a point
/// the better of the player, to <see cref="BenchMost"/>; each against takes <see cref="BenchBroken"/> of it away (the whip's own cost,
/// FactionSystem.BreakWhip, stands besides). It is the leader's person who remembers it.</para>
/// What each tie has moved is kept in a world counter, so the regard it adds is taken away exactly when the cause goes. RNG-free.
/// </summary>
public static class LastingRegard
{
    public const int KinBase = 20, KinCustomary = 5, KinRich = 10, KinMore = 5, KinMost = 30;
    public const int BenchMost = 15, BenchGain = 1, BenchBroken = 3;
    private const string KinPrefix = "kin_bond:", BenchPrefix = "bench_loyal:";
    private static string KinKey(string fromId, string toId) => KinPrefix + fromId + ">" + toId;
    private static string BenchKey(string fromId, string toId) => BenchPrefix + fromId + ">" + toId;

    /// <summary>The houses a person belongs to for a marriage: the house they live in, and the house they were born to.</summary>
    private static IEnumerable<string> HousesOf(Character c) => c.BornHouseId.Length > 0 && c.BornHouseId != c.HouseId ? new[] { c.HouseId, c.BornHouseId } : new[] { c.HouseId };

    /// <summary>What one marriage is worth as a tie between the houses: the base, the dowry, and half while the couple live apart.</summary>
    public static int Worth(Marriage m)
    {
        int v = KinBase + (m.DowryLevel == CourtshipSystem.Rich ? KinRich : m.DowryLevel == CourtshipSystem.Customary && m.Dowry > 0 ? KinCustomary : 0);
        return m.Estranged ? v / 2 : v;
    }

    /// <summary>The houses the player's is bound to by marriage, each with the marriages that bind them, the warmest first.</summary>
    public static Dictionary<string, List<Marriage>> Kin(World w)
    {
        var map = new Dictionary<string, List<Marriage>>();
        string? mine = w.Protagonist?.HouseId; if (mine == null) return map;
        foreach (var m in w.Marriages.OrderBy(m => m.A, StringComparer.Ordinal).ThenBy(m => m.B, StringComparer.Ordinal))
        {
            if (w.Char(m.A) is not { Alive: true } a || w.Char(m.B) is not { Alive: true } b) continue;
            foreach (var (ours, theirs) in new[] { (a, b), (b, a) })
            {
                if (!HousesOf(ours).Contains(mine)) continue;
                foreach (var h in HousesOf(theirs).Where(h => h != mine && !World.Outsider(h) && !Nation.IsHouse(h) && w.House(h) != null))
                {
                    if (!map.TryGetValue(h, out var list)) map[h] = list = new List<Marriage>();
                    if (!list.Contains(m)) list.Add(m);
                }
            }
        }
        foreach (var list in map.Values) list.Sort((x, y) => Worth(y).CompareTo(Worth(x)));
        return map;
    }

    /// <summary>What the tie between the player and the head of a house bound to theirs is worth, from its marriages.</summary>
    public static int KinWorth(IReadOnlyList<Marriage> marriages) => marriages.Count == 0 ? 0 : Math.Min(KinMost, Worth(marriages[0]) + KinMore * (marriages.Count - 1));

    /// <summary>The tie held now between two people, as a world counter keeps it.</summary>
    public static int KinHeld(World w, string fromId, string toId) => w.Counter(KinKey(fromId, toId));
    public static int BenchHeld(World w, string fromId, string toId) => w.Counter(BenchKey(fromId, toId));

    /// <summary>What the tie of kin with a house's head is, in words, for a house's page or a match: "", or "Kin by marriage: +25 (Livia
    /// Harker wed to Marcus Crane, a customary dowry)".</summary>
    public static string KinSays(World w, House house)
    {
        if (!Kin(w).TryGetValue(house.Id, out var list) || list.Count == 0) return "";
        var m = list[0]; var a = w.Char(m.A); var b = w.Char(m.B);
        string dowry = m.DowryLevel == CourtshipSystem.Rich ? $", a rich dowry +{KinRich}" : m.DowryLevel == CourtshipSystem.Customary && m.Dowry > 0 ? $", a customary dowry +{KinCustomary}" : "";
        string more = list.Count > 1 ? $", and {Counted.Word(list.Count - 1)} more {(list.Count == 2 ? "marriage" : "marriages")} +{KinMore * (list.Count - 1)}" : "";
        return $"Kin by marriage: {Presentation.Regard.Signed(KinWorth(list))} ({a?.Name} wed to {b?.Name}, +{KinBase}{dowry}{(m.Estranged ? ", halved while they live apart" : "")}{more}; at most +{KinMost})";
    }

    /// <summary>Reckon the ties of kin again: the head of every house bound to the player's by a marriage and the player think the better of
    /// each other by what the marriages are worth, and a tie whose cause has gone is taken away. Called at a wedding, a divorce, a death and
    /// every year.</summary>
    public static void SyncKin(World w)
    {
        var p = w.Protagonist; var want = new Dictionary<(string, string), (int worth, string detail)>();
        if (p is { Alive: true })
            foreach (var (houseId, list) in Kin(w).OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                if (w.House(houseId) is not { } h || Economy.HeadOf(w, h) is not { Alive: true } head || head.Id == p.Id) continue;
                // the head wed to the player: the marriage's own regard is theirs. One wed to the player's daughter or son is kin like any
                // other head (veteran B3: the son-in-law who came to head his house stood at 0)
                if (list.Any(m => m.Has(head.Id) && m.Has(p.Id))) continue;
                int worth = KinWorth(list); var m0 = list[0]; string spouse = w.Char(m0.A)?.HouseId == houseId || w.Char(m0.A)?.BornHouseId == houseId ? m0.A : m0.B;
                want[(head.Id, p.Id)] = (worth, spouse); want[(p.Id, head.Id)] = (worth, spouse);
            }
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(KinPrefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            var ids = key[KinPrefix.Length..].Split('>'); if (ids.Length != 2) { w.WorldCounters.Remove(key); continue; }
            if (want.ContainsKey((ids[0], ids[1]))) continue;
            int held = w.Counter(key); w.WorldCounters.Remove(key);
            if (held != 0 && w.Char(ids[0]) is { Alive: true } && w.Char(ids[1]) is { Alive: true }) Remove(w, ids[0], ids[1], held);
        }
        foreach (var ((from, to), (worth, detail)) in want.OrderBy(kv => kv.Key.Item1, StringComparer.Ordinal).ThenBy(kv => kv.Key.Item2, StringComparer.Ordinal))
        {
            string key = KinKey(from, to); int held = w.Counter(key); if (held == worth) continue;
            int moved = RegardBook.Move(w, from, to, worth - held, RegardBook.Kin, detail);
            if (held + moved == 0) w.WorldCounters.Remove(key); else w.WorldCounters[key] = held + moved;
        }
    }

    /// <summary>A tie of kin taken away: under whichever note of kin holds it (the spouse who made it may have changed).</summary>
    private static void Remove(World w, string from, string to, int held)
    {
        var note = RegardBook.Notes(w, from, to).FirstOrDefault(n => n.Cause == RegardBook.Kin);
        RegardBook.Move(w, from, to, -held, RegardBook.Kin, note?.Detail ?? "");
    }

    /// <summary>A vote the player cast at a count where their bench's leader stood one way: <paramref name="with"/> it or against it. The
    /// leader's head thinks a point the better of the player for one with it, to <see cref="BenchMost"/>, and <see cref="BenchBroken"/> the
    /// worse of what loyalty had earned for one against it.</summary>
    public static void BenchVote(World w, Faction bench, bool with)
    {
        var p = w.Protagonist; if (p is not { Alive: true } || bench.LeaderHouseId == p.HouseId) return;
        if (w.House(bench.LeaderHouseId) is not { } lh || Economy.HeadOf(w, lh) is not { Alive: true } leader || leader.Id == p.Id) return;
        string key = BenchKey(leader.Id, p.Id); int held = w.Counter(key);
        int by = with ? Math.Min(BenchGain, BenchMost - held) : -Math.Min(BenchBroken, held);
        if (by == 0) return;
        int moved = RegardBook.Move(w, leader.Id, p.Id, by, RegardBook.BenchLoyal, bench.Id);
        if (held + moved == 0) w.WorldCounters.Remove(key); else w.WorldCounters[key] = held + moved;
    }

    /// <summary>What a vote with the bench, or against it, does to its leader's regard now, in words for the vote's buttons.</summary>
    public static string BenchSays(World w, Faction bench)
    {
        var p = w.Protagonist; if (p == null || bench.LeaderHouseId == p.HouseId || w.House(bench.LeaderHouseId) is not { } lh || Economy.HeadOf(w, lh) is not { } leader) return "";
        int held = BenchHeld(w, leader.Id, p.Id);
        return $"Loyal to the bench: {leader.Name} thinks {Presentation.Regard.Signed(held)} of you for your votes with {Counted.Mid(bench.Name)} (a point for each, to {BenchMost}; {BenchBroken} less for each against).";
    }

    /// <summary>The year's turn: the ties of kin reckoned again, and the counters of those who have died let go.</summary>
    public static void Tick(World w)
    {
        SyncKin(w);
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(BenchPrefix, StringComparison.Ordinal)).ToList())
        {
            var ids = key[BenchPrefix.Length..].Split('>');
            if (ids.Length != 2 || w.Char(ids[0]) is not { Alive: true } || w.Char(ids[1]) is not { Alive: true }) w.WorldCounters.Remove(key);
        }
        BoughtRegard.Tick(w);   // what clout bought fades (docs/WEALTH.md, "What clout buys")
        RegardDeeds.Sweep(w);
    }
}
