using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The war powers of the throne (the persona playtest, round 2, F-14: "After the throne I expected to declare war and make peace for the
/// Reach, command the levies, and name the admirals of the Reach's squadrons. Instead nothing military changed"). The player who sits on the
/// throne, as head of the Emperor's house, may: declare war for the Reach on a power beyond, without the Senate's vote; make peace for the
/// Reach, on the terms the war allows (a war lost on the terms the chair's box shows, <see cref="NationSystem.LossTerms"/>); call the
/// levies of the great houses, each sending one squadron under the throne's flag until the peace, at a cost in their regard; and name an
/// admiral for each of the Reach's office squadrons (<see cref="ServiceSystem.ByThrone"/>). Each is a command with a cost; no dice.
/// docs/THRONE.md, "The throne's war powers".
/// </summary>
public static class ThroneWar
{
    /// <summary>What each power costs the throne's head, in influence.</summary>
    public const int DeclareCost = 3, PeaceCost = 1, LevyCost = 2;
    /// <summary>What a house thinks of the throne for a squadron called out (<see cref="LevyRegard"/>), and for one lost in the throne's war.</summary>
    public const int LevyRegard = -6, LevyLostRegard = -10;
    /// <summary>The facts kept for each levy under the throne's flag: the house that sent it ("throne_levy:" + fleet id), and its hulls.</summary>
    public const string LevyKey = "throne_levy:";
    /// <summary>The year the levies were last called: once a war, until they have gone home.</summary>
    public const string CalledKey = "throne_levies_called";

    /// <summary>The house on the throne, if this person is its head and a throne stands; else null.</summary>
    public static House? Throne(World w, Character? c) =>
        c is { Alive: true } && w.IsImperium && ThroneSystem.Emperor(w) is { } t && t.Id == c.HouseId && Economy.HeadOf(w, t)?.Id == c.Id ? t : null;
    /// <summary>Why this person has no war powers: no throne stands, or another sits on it.</summary>
    public static string? NotTheThrone(World w, Character? c) =>
        c is not { Alive: true } ? "no one to give the word"
        : !w.IsImperium ? "only a throne declares war without the Senate, and the Republic has none"
        : Throne(w, c) == null ? (ImperialCourt.Monarch(w) is { } m ? $"the war powers belong to {ImperialCourt.Styled(w, m)}" : "no one sits on the throne") : null;

    // ---------------- war and peace for the Reach ----------------

    public static string? DeclareRefusal(World w, NationCatalog nations, Character? c, string nationId)
    {
        if (NotTheThrone(w, c) is { } no) return no;
        var n = w.Nation(nationId); var d = nations.Def(nationId); if (n == null || d == null) return "no such nation";
        if (n.Fallen) return $"{d.Name} is no more";
        if (n.Subdued(w.Turn)) return $"{d.Name} pays tribute to the Reach";
        if (n.AtWar && n.WarOf.Length == 0) return $"the Reach is at war with {Counted.Mid(d.Name)} already";
        if (!n.AtWar && NationSystem.AtWar(w) is { } other && other.Id != n.Id) return $"the Reach is at war with {Counted.Mid(nations.Def(other.Id)?.Name ?? other.Id)} already: one war beyond at a time";
        return null;
    }
    /// <summary>What the word does, in the confirm box's words.</summary>
    public static string DeclareSays(World w, NationCatalog nations, string nationId)
    {
        var n = w.Nation(nationId); var d = nations.Def(nationId); if (n == null || d == null) return "";
        if (n.AtWar && n.WarOf.Length > 0) return $"{w.House(n.WarOf)?.Name ?? "A house"}'s own war with {Counted.Mid(d.Name)} becomes the Reach's: every house is at war with it. Costs {DeclareCost} influence.";
        return $"The Reach is at war with {Counted.Mid(d.Name)}, which can put {Counted.Hulls(n.Strength)} in the field, from the year's turn. No vote is taken: the Senate is told. Every house is at war with it; {NationSystem.SuesAt(n, d)} ahead in the tally makes it sue, and {d.Threshold} behind loses it. Costs {DeclareCost} influence.";
    }
    public static void Declare(World w, NationCatalog nations, Character c, string nationId)
    {
        var throne = Throne(w, c)!; var d = nations.Def(nationId)!;
        NationSystem.DeclareWar(w, nations, nationId, throne.Id, by: $"by the word of {ImperialCourt.Styled(w, c)}");
        w.WorldCounters["throne_wars"] = w.Counter("throne_wars") + 1;
        w.Tell("warn", $"You declare war for the Reach on {Counted.Mid(d.Name)}, from the throne. The Senate is told; every house is at war with it.", "military:abroad");
    }

    /// <summary>Whether a war beyond is lost: the nation the threshold ahead.</summary>
    public static bool Lost(Nation n, NationDef d) => n.ScoreNation - n.ScoreReach >= d.Threshold;
    public static string? PeaceRefusal(World w, NationCatalog nations, Character? c, string nationId)
    {
        if (NotTheThrone(w, c) is { } no) return no;
        var n = w.Nation(nationId); var d = nations.Def(nationId); if (n == null || d == null) return "no such nation";
        if (!n.AtWar) return $"the Reach is at peace with {Counted.Mid(d.Name)}";
        if (n.WarOf.Length > 0) return n.WarOf == c!.HouseId ? "it is your house's own war: make its peace on the nation's row" : $"it is {w.House(n.WarOf)?.Name ?? "another house"}'s own war, not the Reach's";
        return null;
    }
    /// <summary>The terms the throne's peace is made on now: a war lost, on the chair's terms (one reckoning with the Beyond tab and the
    /// chair's box); any other, on the best terms the tally allows.</summary>
    public static string PeaceTerms(World w, Nation n, NationDef d) => Lost(n, d) ? NationSystem.LossTerms(w, n, d).Says : NationSystem.TermsName(NationSystem.Best(n, d));
    public static string PeaceSays(World w, NationCatalog nations, string nationId)
    {
        var n = w.Nation(nationId); var d = nations.Def(nationId); if (n == null || d == null) return "";
        string stands = $"The tally stands {n.ScoreReach} to {n.ScoreNation}, {NationSystem.Ahead(n.ScoreReach - n.ScoreNation)}.";
        return $"{stands} The peace is made now, with no vote, on these terms: {PeaceTerms(w, n, d)}.{(Lost(n, d) ? " The war counts as lost, and the throne is blamed for it." : "")} Costs {PeaceCost} influence.";
    }
    public static void MakePeace(World w, NationCatalog nations, Character c, string nationId)
    {
        var d = nations.Def(nationId)!;
        NationSystem.ThronePeace(w, nations, nationId, $"{ImperialCourt.StyledThen(w, c)} made the peace from the throne");
        w.WorldCounters["throne_peaces"] = w.Counter("throne_peaces") + 1;
        w.Tell("info", $"You make peace with {Counted.Mid(d.Name)} from the throne.", "military:abroad");
    }

    // ---------------- the levies ----------------

    /// <summary>Whether the throne's house is at war, or the Reach is at war beyond: the levies are called for a war.</summary>
    public static bool AtWar(World w, House throne) => w.EnemiesOf(throne.Id).Any() || w.Nations.Any(n => n.AtWar && (n.WarOf.Length == 0 || n.WarOf == throne.Id));
    /// <summary>The levy each house would send: one squadron of two hulls or more that is free (at anchor, at home, not laid up, not
    /// besieging, not held to fight), and never the house's strongest fleet, which keeps its worlds. Not from a house at war with the
    /// throne, or in a war of its own.</summary>
    public static List<(House from, Fleet fleet)> Levy(World w, House throne)
    {
        var list = new List<(House, Fleet)>();
        foreach (var h in w.Houses.Values.Where(h => h.Id != throne.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) is { Alive: true }).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (w.AtWar(h.Id, throne.Id) || w.Wars.Any(x => x.Involves(h.Id))) continue;
            var own = w.Fleets.Values.Where(f => f.OwnerId == h.Id && !f.Office && f.LevyOf.Length == 0 && f.HiredFrom.Length == 0 && f.Company.Length == 0 && !f.LaidUp && f.Strength > 0)
                .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
            var sent = own.Skip(1).FirstOrDefault(f => !f.Moving && !f.IsAway && f.Strength >= 2 && !FleetSystem.HoldsToFight(w, f) && !FleetSystem.Besieging(w, f));
            if (sent != null) list.Add((h, sent));
        }
        return list;
    }
    /// <summary>The levies under the throne's flag now: each fleet, and the house that sent it.</summary>
    public static List<(Fleet fleet, string fromId)> Called(World w) =>
        w.Facts.Where(kv => kv.Key.StartsWith(LevyKey, StringComparison.Ordinal)).Select(kv => (id: kv.Key[LevyKey.Length..], from: kv.Value))
            .Where(x => w.Fleets.ContainsKey(x.id)).Select(x => (w.Fleets[x.id], x.from)).OrderBy(x => x.Item1.Id, StringComparer.Ordinal).ToList();
    public static string? LevyRefusal(World w, Character? c)
    {
        if (NotTheThrone(w, c) is { } no) return no;
        var throne = Throne(w, c)!;
        if (!AtWar(w, throne)) return "the levies are called for a war, and the throne is at war with nobody";
        if (w.Facts.Keys.Any(k => k.StartsWith(LevyKey, StringComparison.Ordinal))) return "the levies are under your flag already, until the peace";
        if (Levy(w, throne).Count == 0) return "no house has a squadron free to send: each keeps its strongest fleet at home, and a house at war keeps them all";
        return null;
    }
    public static string LevySays(World w, Character c)
    {
        if (Throne(w, c) is not { } throne) return "";
        var levy = Levy(w, throne); if (levy.Count == 0) return "";
        string each = string.Join("; ", levy.Select(x => $"{x.from.Name}, {x.fleet.Name} ({Counted.Hulls(x.fleet.Strength)})"));
        return $"Each great house sends one squadron, and keeps its strongest fleet at home: {each}. {Counted.Hulls(levy.Sum(x => x.fleet.Strength))} in all, under your flag until the peace, and under their own officers. "
            + $"Each head thinks {Counted.Signed(LevyRegard)} of you for it, and {Counted.Signed(LevyLostRegard)} more for a squadron lost in your war. Costs {LevyCost} influence.";
    }
    public static void CallLevies(World w, Character c)
    {
        var throne = Throne(w, c)!; var levy = Levy(w, throne); int hulls = 0;
        foreach (var (from, f) in levy)
        {
            w.Facts[LevyKey + f.Id] = from.Id; hulls += f.Strength;
            f.OwnerId = throne.Id; f.LevyOf = from.Id; f.Errand = ""; f.Orders = ""; f.Waypoints.Clear(); f.Drilling = false; w.Intel.Remove(f.Id);
            if (Economy.HeadOf(w, from) is { } head) RegardBook.Move(w, head.Id, c.Id, LevyRegard, RegardBook.Court, deed: $"Called our squadron out under the throne's flag, year {w.Turn}.");
        }
        w.WorldCounters[CalledKey] = w.Turn; w.WorldCounters["throne_levies"] = w.Counter("throne_levies") + 1;
        w.Log($"{ImperialCourt.StyledThen(w, c)} calls the levies of the Reach: {string.Join(", ", levy.Select(x => x.from.Name))} {(levy.Count == 1 ? "sends" : "send")} {Counted.Hulls(hulls)} under the throne's flag until the peace.");
        w.Tell("info", $"The great houses send their levies: {Counted.Hulls(hulls)} under your flag until the peace, in {Counted.Of(levy.Count, "squadron")} under their own officers.", "military");
    }

    /// <summary>The year's end: a levy whose war is over goes home to its house, whole; one lost in the war is mourned by the house that
    /// sent it; one whose house is gone stays under the throne's flag; and one whose house is at war with the throne, or whose throne has
    /// passed, goes home at once. RNG-free.</summary>
    public static void Tick(World w)
    {
        var keys = w.Facts.Keys.Where(k => k.StartsWith(LevyKey, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        if (keys.Count == 0) return;
        var throne = w.IsImperium ? ThroneSystem.Emperor(w) : null; var monarch = throne != null ? Economy.HeadOf(w, throne) : null;
        bool war = throne != null && AtWar(w, throne); var home = new List<string>(); int homeHulls = 0; string? mine = w.Protagonist?.HouseId;
        foreach (var key in keys)
        {
            string id = key[LevyKey.Length..], fromId = w.Facts[key]; var from = w.House(fromId);
            if (!w.Fleets.TryGetValue(id, out var f))
            {
                w.Facts.Remove(key);
                if (from != null && Economy.HeadOf(w, from) is { } head && monarch != null) RegardBook.Move(w, head.Id, monarch.Id, LevyLostRegard, RegardBook.Court, deed: $"Our squadron was lost in the throne's war, year {w.Turn}.");
                w.Log($"The levy {from?.Name ?? "a house"} sent is lost in the throne's war. {from?.Name ?? "Its house"} counts its dead, and remembers whose war it was.");
                continue;
            }
            if (from == null || !w.OfTheReach(fromId)) { w.Facts.Remove(key); f.LevyOf = ""; continue; }   // its house is gone: it stays under the flag it sails under
            bool passed = throne == null || f.OwnerId != throne.Id, rebel = throne != null && w.AtWar(fromId, throne.Id);
            if (war && !passed && !rebel) continue;
            w.Facts.Remove(key); f.OwnerId = fromId; f.LevyOf = ""; f.Errand = ""; f.Orders = ""; f.Waypoints.Clear(); w.Intel.Remove(f.Id);
            home.Add(from.Name); homeHulls += f.Strength;
        }
        if (home.Count == 0) return;
        w.Log($"The levies of the Reach go home, {Counted.Hulls(homeHulls)} in all: {string.Join(", ", home)}.");
        if (throne != null && throne.Id == mine) w.Tell("info", $"The levies the houses sent go home, {Counted.Hulls(homeHulls)} in all: the throne's war is over.", "military");
    }
}
