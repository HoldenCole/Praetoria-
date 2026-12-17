using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Pacts between houses (docs/MILITARY.md, "Pacts between houses"; the persona playtest, round 2, E-11: "a defensive alliance with my in-laws,
/// so a demand for my province meets two houses, not one"; "the house I paid a 4,300 dowry to declared war the next year"). Two things:
/// <para>A marriage that binds: a house joined to the player's by the marriage of its head or the head's close kin (a child, a parent, a
/// brother or sister) does not declare war on the player's house while the marriage stands (<see cref="MarriageBar"/>).</para>
/// <para>A defensive pact: offered from a house's page to a house whose head thinks <see cref="RegardAt"/> or better of the player, for
/// <see cref="Influence"/> influence, for <see cref="Years"/> years. When either house is attacked, or stands against a demand for a province
/// and so goes to war, the other is asked to join: a house of the Reach joins by its regard and its means; the player answers in the year's
/// reports. A refusal breaks the pact, and the house refused thinks the worse of the one that refused. Houses of the Reach make pacts among
/// themselves the same way, so a war may draw in a third house. Two houses a pact, one pact a house. Deterministic and RNG-free.</para>
/// </summary>
public static class HousePacts
{
    public const int Influence = 1, Years = 10, RegardAt = 25, RefusedRegard = -30, JoinAt = 10, JoinMeansShare = 3, AiOneIn = 6;
    public const string Refused = "refused", AtWar = "war", Joined = "joined";

    /// <summary>The pact the house is in now, or null.</summary>
    public static HousePact? Of(World w, string houseId) => w.Pacts.FirstOrDefault(p => p.Has(houseId) && p.Stands(w.Turn));
    /// <summary>The pact between the two houses now, or null.</summary>
    public static HousePact? Between(World w, string a, string b) => Of(w, a) is { } p && p.Other(a) == b ? p : null;
    /// <summary>"House Thalen, to year 31", for a line on a page.</summary>
    public static string Says(World w, HousePact p, string houseId) => $"{w.House(p.Other(houseId))?.Name ?? "another house"}, to year {p.Until}";

    // ---------------- a marriage that binds ----------------

    /// <summary>The marriage that keeps a house from making war on the player's: one of the head's close kin (or the head) wed to one of the
    /// player's house, both living. Null when none.</summary>
    public static Marriage? MarriageBar(World w, string houseId)
    {
        if (w.House(houseId) is not { } h || Economy.HeadOf(w, h) is not { } head) return null;
        if (!LastingRegard.Kin(w).TryGetValue(houseId, out var list)) return null;
        foreach (var m in list)
        {
            var a = w.Char(m.A); var b = w.Char(m.B); if (a == null || b == null) continue;
            var theirs = a.HouseId == houseId || a.BornHouseId == houseId ? a : b;
            if (Close(theirs, head)) return m;
        }
        return null;
    }
    /// <summary>The marriage's bar, in words: "bound to your house by the marriage of Hanne Voss and Cassian Lyle".</summary>
    public static string BarSays(World w, Marriage m) => $"bound to your house by the marriage of {w.Char(m.A)?.Name ?? "one of yours"} and {w.Char(m.B)?.Name ?? "one of theirs"}: it will not make war on you while the marriage stands";
    /// <summary>What a marriage would bind, for its terms: "" when the one married is not of the head's close kin.</summary>
    public static string MarriageSays(World w, Character theirs)
    {
        if (w.House(theirs.HouseId) is not { } h || Economy.HeadOf(w, h) is not { } head || theirs.HouseId == w.Protagonist?.HouseId || !Close(theirs, head)) return "";
        return $" While the marriage stands, {h.Name} will not make war on your house: {(theirs.Id == head.Id ? $"{theirs.Name} is its head" : $"{theirs.Name} is close kin of its head")}.";
    }
    private static bool Close(Character a, Character head) =>
        a.Id == head.Id || a.FatherId == head.Id || a.MotherId == head.Id || head.FatherId == a.Id || head.MotherId == a.Id
        || a.FatherId.Length > 0 && a.FatherId == head.FatherId || a.MotherId.Length > 0 && a.MotherId == head.MotherId;

    // ---------------- the pact ----------------

    /// <summary>Why the house may not offer a pact to the other now, or null.</summary>
    public static string? OfferRefusal(World w, Character? me, House? target, ActionPools pools)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null || Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house makes a pact for it";
        if (target == null || target.Id == mine.Id || World.Outsider(target.Id) || Economy.HeadOf(w, target) is not { Alive: true } theirHead) return "there is no such house to make a pact with";
        if (Of(w, mine.Id) is { } ours) return $"your house has a pact already, with {Says(w, ours, mine.Id)}";
        if (Of(w, target.Id) is { } theirs) return $"{target.Name} has a pact already, with {Says(w, theirs, target.Id)}";
        if (w.AtWar(mine.Id, target.Id)) return $"you are at war with {target.Name}";
        int regard = Opinion.Of(w, theirHead, me);
        if (regard < RegardAt) return $"its head must think +{RegardAt} or better of you, and thinks {Counted.Figure(regard)}";
        return pools.Influence < Influence ? $"{Influence} influence this year ({pools.Influence} left)" : null;
    }

    /// <summary>A pact is made between the two houses, for <see cref="Years"/> years.</summary>
    public static HousePact Make(World w, House a, House b)
    {
        int n = w.Counter("pacts") + 1; w.WorldCounters["pacts"] = n;
        var p = new HousePact { Id = "pact_" + n, A = a.Id, B = b.Id, Since = w.Turn, Until = w.Turn + Years };
        w.Pacts.Add(p);
        w.Log($"{a.Name} and {b.Name} made a pact: for {Counted.Years(Years)}, when either was attacked, the other was asked to join.");
        string? mine = w.Protagonist?.HouseId;
        if (a.Id == mine || b.Id == mine)
            w.Tell("good", $"Your house and {w.House(p.Other(mine!))?.Name} have made a pact, to year {p.Until}: when either is attacked, or stands against a demand for a province, the other is asked to join the war. A refusal breaks it", "houses", p.Other(mine!));
        return p;
    }

    /// <summary>The defender is attacked, or went to war rather than give up a province: the house in pact with it is asked to join. A house of
    /// the Reach answers at once, by its regard for the defender and its means; the player is asked in the year's reports. A war on one's
    /// own pact partner ends the pact.</summary>
    public static void Attacked(World w, string aggressor, string defender)
    {
        if (Of(w, aggressor) is { } own && own.Other(aggressor) == defender) { own.Ended = w.Turn; own.How = AtWar; w.Log($"The pact between {w.House(aggressor)?.Name} and {w.House(defender)?.Name} ended in war."); return; }
        if (Of(w, defender) is not { } p) return;
        string ally = p.Other(defender); if (ally == aggressor || w.AtWar(ally, aggressor)) return;
        if (ally == w.Protagonist?.HouseId) { p.CallDefender = defender; p.CallAggressor = aggressor; p.CallTurn = w.Turn; return; }   // the player's answer, in the year's reports
        if (Joins(w, ally, aggressor, defender)) Join(w, p, ally, aggressor, defender); else Refuse(w, p, ally, defender, aggressor);
    }

    /// <summary>Would a house of the Reach keep its pact: its head thinks <see cref="JoinAt"/> or better of the defender's head, it has a
    /// third of the aggressor's hulls at least, and no truce binds it to the aggressor.</summary>
    public static bool Joins(World w, string ally, string aggressor, string defender)
    {
        if (FleetSystem.Truce(w, ally, aggressor) != null) return false;
        int regard = Opinion.OfHouse(w, w.House(ally), w.House(defender));
        int ours = FleetSystem.StrengthOf(w, ally), theirs = FleetSystem.StrengthOf(w, aggressor);
        return regard >= JoinAt && ours > 0 && ours * JoinMeansShare >= theirs;
    }

    /// <summary>The ally keeps the pact: it is at war with the aggressor, for the defender.</summary>
    public static void Join(World w, HousePact p, string ally, string aggressor, string defender)
    {
        p.CallDefender = p.CallAggressor = ""; p.CallTurn = 0; p.How = Joined;
        if (!w.AtWar(ally, aggressor))
        {
            w.Wars.Add(new War { HouseA = ally, HouseB = aggressor, Since = w.Turn, ClosedThrough = w.Turn, DeclaredHullsA = FleetSystem.StrengthOf(w, ally), DeclaredHullsB = FleetSystem.StrengthOf(w, aggressor), BegunAtTurn = w.Turning, ForAlly = defender, Why = $"its pact with {w.House(defender)?.Name}", DeclaredBy = FleetSystem.HeadIdOf(w, ally) });
            w.WorldCounters[FleetSystem.WarsDeclaredCounter] = w.Counter(FleetSystem.WarsDeclaredCounter) + 1;
            FleetSystem.RefreshWarFlags(w);
        }
        string an = w.House(ally)?.Name ?? "a house", gn = w.House(aggressor)?.Name ?? "a house", dn = w.House(defender)?.Name ?? "a house"; string? mine = w.Protagonist?.HouseId;
        w.Log($"{an} kept its pact with {dn}, and was at war with {gn}. It had signed, and it kept its word.");
        if (defender == mine) w.Tell("good", $"{an} keeps its pact with your house: it is at war with {gn}, for you", "military", ally);
        else if (aggressor == mine) w.Tell("warn", $"{an} keeps its pact with {dn}: it is at war with your house, for {dn}", "military", ally);
        else if (ally == mine) w.Tell("info", $"You keep your pact with {dn}: your house is at war with {gn}, for {dn}", "military", aggressor);
    }

    /// <summary>The ally will not fight: the pact is broken, and the defender's head thinks the worse of the ally's.</summary>
    public static void Refuse(World w, HousePact p, string ally, string defender, string aggressor)
    {
        p.Ended = w.Turn; p.How = Refused; p.CallDefender = p.CallAggressor = ""; p.CallTurn = 0;
        var allyHead = w.House(ally) is { } ah ? Economy.HeadOf(w, ah) : null; var defHead = w.House(defender) is { } dh ? Economy.HeadOf(w, dh) : null;
        if (allyHead != null && defHead != null) RegardBook.Move(w, defHead.Id, allyHead.Id, RefusedRegard, RegardBook.Word, "", $"{(ally == w.Protagonist?.HouseId ? "You" : w.House(ally)?.Name)} would not keep the pact when {w.House(aggressor)?.Name} attacked, in year {w.Turn}.");
        string an = w.House(ally)?.Name ?? "a house", dn = w.House(defender)?.Name ?? "a house", gn = w.House(aggressor)?.Name ?? "a house"; string? mine = w.Protagonist?.HouseId;
        w.Log($"{an} would not fight {gn} for {dn}, and the pact between them was broken. {dn} would not soon forget who had left it to fight alone.");
        if (defender == mine) w.Tell("warn", $"{an} will not keep its pact: it will not fight {gn} for you. The pact is broken, and you think {-RefusedRegard} worse of its head", "houses", ally);
        else if (ally == mine) w.Tell("warn", $"You did not keep your pact with {dn}. The pact is broken, and its head thinks {-RefusedRegard} worse of you", "houses", defender);
    }

    /// <summary>The year's turn: a call the player left unanswered is a refusal; then, one year in <see cref="AiOneIn"/>, two houses of the
    /// Reach with no pact whose heads think <see cref="RegardAt"/> or better of each other make one.</summary>
    public static void Tick(World w)
    {
        string? mine = w.Protagonist?.HouseId;
        foreach (var p in w.Pacts.Where(p => p.CallTurn > 0 && p.CallTurn < w.Turn && p.Stands(w.Turn)).ToList())
            Refuse(w, p, mine ?? p.Other(p.CallDefender), p.CallDefender, p.CallAggressor);
        w.Pacts.RemoveAll(p => !p.Stands(w.Turn) && Math.Max(p.Ended, p.Until) < w.Turn - Years);
        if (Hash($"pacts:{w.Turn}") % AiOneIn != 0) return;
        var free = w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id) && Of(w, h.Id) == null && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        foreach (var a in free)
            foreach (var b in free.Where(b => string.CompareOrdinal(a.Id, b.Id) < 0))
                if (!w.AtWar(a.Id, b.Id) && Opinion.OfHouse(w, a, b) >= RegardAt && Opinion.OfHouse(w, b, a) >= RegardAt) { Make(w, a, b); return; }
    }

    /// <summary>The call to arms waiting on the player, or null.</summary>
    public static HousePact? Call(World w) => w.Protagonist?.HouseId is { } mine ? w.Pacts.FirstOrDefault(p => p.Has(mine) && p.CallTurn > 0 && p.Stands(w.Turn)) : null;

    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }
}
