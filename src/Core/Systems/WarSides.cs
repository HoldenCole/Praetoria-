using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Taking a side (docs/MILITARY.md, "A war draws others in"; the war buyer, 2026-12-24: "actions of 15 to 40 hulls, with allied houses' ships in
/// the line"; in six games of 25 years one war in 68 had a third house in it). A war between two houses of the Reach that has stood a year draws
/// in a house at peace that thinks ill of one side and a good deal better of the other, and only on the side with not many more ships than the other
/// (<see cref="Lesser"/>): the strong find the rest of the Reach in their road, and the days are fought nearer to even. One house a year at the
/// most in a war, two on a side. It goes to war as a house in pact would (<see cref="War.ForAlly"/>), by its own choice (<see cref="War.Side"/>),
/// and lays down its arms the year the one it fought for has peace. Deterministic and RNG-free.
/// </summary>
public static class WarSides
{
    /// <summary>What a house must think of the foe at the most, how much better it must think of the one it joins, how many on a side,
    /// in how many years a war that could draw a house in does so once, and how far past the other's strength the side it joins may already be (hundredths).</summary>
    public const int Ill = -5, Better = 20, Most = 2, OneIn = 1, Lesser = 125;
    public const string Counter = "sides_taken";

    public static void Tick(World w, FleetSystem fleets, BattleWords? words)
    {
        // peace for the one it fought for is peace for the one that took its side
        foreach (var x in w.Wars.Where(x => x.Side && !w.AtWar(x.ForAlly, x.Other(x.HouseA))).OrderBy(x => x.HouseA, StringComparer.Ordinal).ToList())
            fleets.MakePeace(w, x.HouseA, x.HouseB, true, $"ended with the war of {w.House(x.ForAlly)?.Name ?? "the house it fought for"}");
        if (TutorialSystem.Running(w)) return;
        foreach (var war in w.Wars.Where(x => x.ForAlly.Length == 0 && !x.Great && x.Since < w.Turn && !World.Outsider(x.HouseA) && !World.Outsider(x.HouseB) && !ThroneSystem.ForTheThrone(w, x.HouseA, x.HouseB))
                     .OrderBy(x => x.HouseA, StringComparer.Ordinal).ThenBy(x => x.HouseB, StringComparer.Ordinal).ToList())
        {
            if (Hash($"side:{war.HouseA}:{war.HouseB}:{w.Turn}") % OneIn != 0) continue;
            var best = new[] { (side: war.HouseA, foe: war.HouseB), (side: war.HouseB, foe: war.HouseA) }.SelectMany(s => Would(w, s.side, s.foe).Select(h => (s.side, s.foe, h.house, h.margin)))
                .OrderByDescending(x => x.margin).ThenBy(x => x.house, StringComparer.Ordinal).FirstOrDefault();
            if (best.house != null) Take(w, best.house, best.side, best.foe, words);
        }
    }

    /// <summary>The houses whose wars with yours end with this one, because they took a side in it and for no other reason; "" for none. (A buyer hired
    /// ships against a house that had only taken another's part, and its war was over the same winter with no word of why.)</summary>
    public static string EndToo(World w, string me, string foe)
    {
        var names = w.Wars.Where(x => x.Side && x.ForAlly == foe && x.Involves(me)).Select(x => w.House(x.Other(me))?.Name ?? "").Where(n => n.Length > 0).OrderBy(n => n, StringComparer.Ordinal).ToList();
        return names.Count == 0 ? "" : $"{(names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1])} took {w.House(foe)?.Name}'s side, and will lay down {(names.Count == 1 ? "its" : "their")} arms when this war ends.";
    }

    /// <summary>The houses that would take a side in a war now, and by how much each thinks the better of it.</summary>
    public static List<(string house, int margin)> Would(World w, string side, string foe)
    {
        var none = new List<(string, int)>(); if (w.House(side) is not { } sh || w.House(foe) is not { } fh) return none;
        if (FleetSystem.Allies(w, side, foe).Count >= Most || FleetSystem.SideOf(w, side, foe) * 100 > FleetSystem.SideOf(w, foe, side) * Lesser || FleetSystem.StrengthOf(w, side) == 0) return none;
        string? mine = w.Protagonist?.HouseId; int theirs = FleetSystem.StrengthOf(w, foe); var found = new List<(string, int)>();
        foreach (var h in w.Houses.Values.Where(h => h.Id != side && h.Id != foe && h.Id != mine && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (Economy.HeadOf(w, h) is not { Alive: true } || w.Wars.Any(x => x.Involves(h.Id)) || FleetSystem.Truce(w, h.Id, foe) != null || HousePacts.Between(w, h.Id, foe) != null || foe == mine && HousePacts.MarriageBar(w, h.Id) != null) continue;
            int ours = FleetSystem.StrengthOf(w, h.Id); if (ours < 2 || ours * HousePacts.JoinMeansShare < theirs) continue;
            int ofFoe = Opinion.OfHouse(w, h, fh), ofSide = Opinion.OfHouse(w, h, sh);
            if (ofFoe <= Ill && ofSide - ofFoe >= Better && ofSide > -20) found.Add((h.Id, ofSide - ofFoe));
        }
        return found;
    }

    /// <summary>The house takes the side: it is at war with the foe, and says why.</summary>
    public static void Take(World w, string house, string side, string foe, BattleWords? words)
    {
        var h = w.House(house)!; string sn = w.House(side)!.Name, fn = w.House(foe)!.Name; string? mine = w.Protagonist?.HouseId; int regard = Opinion.OfHouse(w, h, w.House(foe)!);
        w.Wars.Add(new War { HouseA = house, HouseB = foe, Since = w.Turn, ClosedThrough = w.Turn, DeclaredHullsA = FleetSystem.StrengthOf(w, house), DeclaredHullsB = FleetSystem.StrengthOf(w, foe),
                             BegunAtTurn = w.Turning, ForAlly = side, Side = true, Why = $"it took the side of {sn}", DeclaredBy = FleetSystem.HeadIdOf(w, house) });
        w.WorldCounters[FleetSystem.WarsDeclaredCounter] = w.Counter(FleetSystem.WarsDeclaredCounter) + 1; w.WorldCounters[Counter] = w.Counter(Counter) + 1;
        FleetSystem.RefreshWarFlags(w);
        w.Log($"{h.Name} took the side of {sn} in its war with {fn}, and went to war.");
        var head = Economy.HeadOf(w, h); string hulls = Counted.Hulls(FleetSystem.StrengthOf(w, house));
        string line = words != null && (side == mine || foe == mine) && words.Commanders.TryGetValue(side == mine ? "side.with" : "side.against", out var pool) && pool.Count > 0 ? pool[(int)(Hash($"line:{house}:{foe}:{w.Turn}") % (uint)pool.Count)] : "";
        if (line.Length > 0 && head != null) line = $". {head.Name} writes: “{line.Replace("{foe}", fn).Replace("{side}", sn)}”";
        if (side == mine) w.Tell("good", $"{h.Name} takes your side against {fn}, with {hulls}{line}", "military", house);
        else if (foe == mine) w.Tell("warn", $"{h.Name} takes the side of {sn} against you, with {hulls}. Its head thinks {Counted.Signed(regard)} of you{line}", "military", house);
        else w.Tell("info", $"{h.Name} takes the side of {sn} against {fn}, with {hulls}", "military", house);
    }

    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }
}
