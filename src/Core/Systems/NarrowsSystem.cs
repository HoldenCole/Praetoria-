using Praetoria.Core.Galaxy;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The Narrows (docs/NARROWS.md): the one key of the lanes with a life of its own. A single channel through a wall of dust, a keeper who serves whoever
/// holds it, and a story that is added to when something happens there. Whoever holds it fights there with an edge past what any other ground gives,
/// until a second channel is known to an enemy. Deterministic and RNG-free; a written chart has none.
/// </summary>
public static class NarrowsSystem
{
    public const string Name = "The Narrows";
    /// <summary>What the channel is worth to the holder's line, over and above its own ground (<see cref="FleetSystem.GroundBonus"/>); how long a keeper serves; how many lines of its story are kept.</summary>
    public const double Edge = 0.20;
    public const int Serves = 24, DeedsMost = 12, FoughtYears = 3;
    public const string OursFlag = "narrows_ours", OthersFlag = "narrows_others", OpenFlag = "narrows_known", FoughtFlag = "narrows_fought", HostileFlag = "narrows_hostile";
    /// <summary>On the head of the house that holds it, where that is not the player's.</summary>
    public const string HolderChar = "holds_the_narrows";
    /// <summary>What the reports leave behind them, each written into its story once: the flag, and the line.</summary>
    public const string ChartFlag = "narrows_chart_bought";
    private static readonly (string flag, string line)[] Told =
    {
        (ChartFlag, "A pilot sold {0} the way through a second channel."),
        ("narrows_post_relieved", "The nine at the far post were relieved after nineteen years, and {0} met their boat."),
        ("narrows_names_cut", "{0} had the forty names cut again, deep enough to last."),
        ("narrows_empty_ship", "A freighter came in from outside with her lamps lit and nobody aboard."),
    };
    private static readonly string[] Keepers = { "Hanno Crake", "Brida Sallow", "Corin Thrale", "Maud Pellet", "Tobin Arrack", "Greta Lorne", "Silas Quill", "Nessa Holt" };

    public static Narrows? Of(World w) => w.Narrows is { SystemId.Length: > 0 } n && w.Galaxy?.System(n.SystemId) != null ? n : null;
    public static bool At(World w, string systemId) => Of(w)?.SystemId == systemId;
    public static string Place(World w) => Of(w) is { } n ? w.Galaxy!.System(n.SystemId)!.Name : "";

    /// <summary>Which key it is, chosen once for a map: one of the Reach's own, not the capital, and near the player's worlds, so that it is a thing they can want. A door to
    /// the lands outside counts as two lanes nearer than it is, and one off the Great Road as a lane nearer; one that is the player's from the start as two lanes further, so that it is
    /// sooner won than given.</summary>
    public static void Open(World w)
    {
        if (w.Narrows != null || w.Galaxy is not { Shape.Length: > 0 } g) return; var mine = w.Protagonist?.HouseId ?? "";
        var home = w.Holdings.Values.Where(h => h.OwnerId == mine && h.IsPlanet && g.System(h.SystemId) != null).Select(h => h.SystemId).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList(); if (home.Count == 0) home.Add(g.Capital);
        var far = home.ToDictionary(s => s, _ => 0); var q = new Queue<string>(home); while (q.Count > 0) { var s = q.Dequeue(); foreach (var o in g.Neighbors(s)) if (far.TryAdd(o, far[s] + 1)) q.Enqueue(o); }
        int Rank(string s) => (far.TryGetValue(s, out var d) ? d == 0 ? 2 : d : 99) - (g.Neighbors(s).Any(x => g.RingOf(x) == Ring.Beyond) ? 2 : 0) - (g.OnRoad(s) ? 0 : 1);
        var at = g.Chokepoints().Where(s => g.RingOf(s) != Ring.Beyond && s != g.Capital).OrderBy(Rank).ThenBy(s => s, StringComparer.Ordinal).FirstOrDefault();
        if (at == null) return;
        w.Narrows = new Narrows { SystemId = at, Holder = w.PlanetHolder(at) ?? "", KeeperNo = (int)(Sum(at) % (uint)Keepers.Length), KeeperSince = w.Turn - 9 };
    }
    private static uint Sum(string s) { uint h = 2166136261; foreach (var c in s) h = (h ^ c) * 16777619; return h; }
    public static string Keeper(Narrows n) => Keepers[n.KeeperNo % Keepers.Length];

    /// <summary>What the channel adds to a house's line at the system: nothing where it does not hold it, or an enemy of it has bought the second channel.</summary>
    public static double EdgeOf(World w, string systemId, string houseId) =>
        At(w, systemId) && w.PlanetHolder(systemId) == houseId && !w.Narrows!.Charts.Any(h => h != houseId && w.AtWar(h, houseId)) ? Edge : 0;

    /// <summary>The year turns: a new holder, a new keeper, what the reports did there, and what the reports may read.</summary>
    public static void Tick(World w)
    {
        Open(w); if (Of(w) is not { } n) return; string now = w.PlanetHolder(n.SystemId) ?? "", mine = w.Protagonist?.HouseId ?? "";
        if (now != n.Holder)
        {
            Write(w, now.Length == 0 ? $"{Said(w, n.Holder)} lost it, and nobody took it up. {Keeper(n)} kept the lamps lit." : $"{Said(w, now)} took it{(n.Holder.Length > 0 ? " from " + Counted.Mid(Said(w, n.Holder)) : "")}. {Keeper(n)} handed over the keys.");
            if (now == mine && mine.Length > 0) w.Tell("good", $"The Narrows at {Place(w)} are yours: your line there fights with the channel at its back", "galaxy:" + n.SystemId);
            n.Holder = now;
        }
        if (w.Turn - n.KeeperSince >= Serves)
        {
            string old = Keeper(n); int served = w.Turn - n.KeeperSince; n.KeeperNo = (n.KeeperNo + 1) % Keepers.Length; n.KeeperSince = w.Turn;
            Write(w, $"{old} died after {served} years at the lamps. {Keeper(n)}, who had carried the oil, took up the keys.");
        }
        if (w.HasFlag(ChartFlag) && mine.Length > 0 && !n.Charts.Contains(mine)) n.Charts.Add(mine);
        foreach (var (flag, line) in Told) if (w.HasFlag(flag) && !n.Told.Contains(flag)) { n.Told.Add(flag); Write(w, string.Format(line, Said(w, mine))); }
        WriteFlags(w);
    }
    private static string Said(World w, string houseId) => w.House(houseId)?.Name ?? "Nobody";

    /// <summary>A battle fought there goes into its story, as the chronicle says it.</summary>
    public static void Fought(World w, string systemId, string text) { if (!At(w, systemId)) return; w.Narrows!.LastFought = w.Turn; Write(w, text.TrimEnd('.') + "."); }

    private static void Write(World w, string text)
    {
        var d = w.Narrows!.Deeds; d.Add(new NarrowsDeed { Turn = w.Turn, Text = text }); if (d.Count > DeedsMost) d.RemoveRange(0, d.Count - DeedsMost);
    }

    public static void WriteFlags(World w)
    {
        foreach (var f in new[] { OursFlag, OthersFlag, OpenFlag, FoughtFlag, HostileFlag }) w.WorldFlags.Remove(f); foreach (var c in w.Characters.Values) c.Flags.Remove(HolderChar);
        if (Of(w) is not { } n || w.Protagonist?.HouseId is not { } mine) return; string holder = w.PlanetHolder(n.SystemId) ?? "";
        w.WorldFlags.Add(OpenFlag); if (holder == mine) w.WorldFlags.Add(OursFlag);
        else if (holder.Length > 0 && !World.Outsider(holder) && w.House(holder) is { } h && Economy.HeadOf(w, h) is { } head) { w.WorldFlags.Add(OthersFlag); head.Flags.Add(HolderChar); if (w.AtWar(holder, mine)) w.WorldFlags.Add(HostileFlag); }
        if (holder == mine && n.LastFought > 0 && w.Turn - n.LastFought < FoughtYears) w.WorldFlags.Add(FoughtFlag);
    }
}
