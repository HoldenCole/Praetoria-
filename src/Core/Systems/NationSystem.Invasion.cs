using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Invasions from beyond the Reach (docs/BEYOND.md, "Invasions"; the war gamer of round 1, J-17: "Make invasions real on Hard and Often. At
/// least one host every few years should come through a march with a war aim, take a world and hold it, so the Reach has to answer"). On
/// Hard or harder with invasions Often, a nation on the map that comes out of its own space sends a great host through its march every three
/// to five years, with a stated aim: a world, a tribute or a march. The host is sized to the Reach's fleets near the world it comes for, so
/// that no one house's squadron turns it back alone; it makes war on the Reach as a nation that strikes does, sails for that world, besieges
/// it, takes it and holds it until it is beaten or paid, and the Senate is asked for the levy of the common defence. An invasion takes
/// worlds; it never ends the Republic, never comes for the capital, and never takes the last world a house holds. RNG-free: by the
/// nations' salts and the year.
/// </summary>
public sealed partial class NationSystem
{
    /// <summary>The year the next invasion may come, an invasion's count, the worlds the invasions took, and the years they held them.</summary>
    public const string InvasionNextKey = "invasion_next", InvasionsCounter = "invasions", InvasionWorldsCounter = "invasion_worlds_taken", InvasionYearsHeldCounter = "invasion_years_held";
    /// <summary>Raised when an invasion begins, for the Senate's levy (SenateSystem); a year's mark for the reports.</summary>
    public const string InvasionMotionFlag = "invasion_levy_wanted", InvasionFlag = "nation_invades";
    /// <summary>The first invasion comes this many years in and up to <see cref="InvasionSpread"/> − 1 more; the next this many after the last.</summary>
    public const int InvasionFirst = 3, InvasionGap = 3, InvasionSpread = 3;
    /// <summary>At most this many invasions at once: a second may come while the first holds what it took.</summary>
    public const int InvasionsAtOnce = 2;
    /// <summary>The most hulls a host of invasion has, and how far from the world it comes for the Reach's fleets are counted against it.</summary>
    public const int InvasionMost = 40, InvasionLeast = 8, InvasionNear = 2;
    /// <summary>An invasion that has not taken the world it came for in this many years has spent itself, and is beaten.</summary>
    public const int InvasionSpent = 6;
    public static readonly string[] InvasionAims = { "world", "tribute", "march" };

    /// <summary>Do invasions come in this game: Hard or harder, with invasions from beyond Often.</summary>
    public static bool InvasionsOn(World w) => w.BeyondAggression == "often" && w.Difficulty >= 1.5;

    /// <summary>The host of a nation's invasion under way, or null.</summary>
    public static Fleet? InvasionHost(World w, Nation n) => n.Invasion.Length > 0 && w.Fleets.TryGetValue(n.Invasion, out var f) ? f : null;
    /// <summary>The years past <see cref="InvasionSpent"/> a fleet of the Reach bound for the host, or for the world it came for, keeps an
    /// invasion in the field (docs/ALIVE_PLAN.md, item 3; the persona playtest, round 5: "the invasion ended on its timer with my fleet a
    /// month out"): the war ends in the battle, not before it.</summary>
    public const int ReliefYears = 1;
    /// <summary>A fleet of the Reach under way to the host's system or to the world the invasion came for, the nearest first; null if none.</summary>
    public static Fleet? Relief(World w, Nation n)
    {
        var host = InvasionHost(w, n); string hostAt = host?.SystemId ?? "", targetAt = w.Holding(n.InvasionTarget)?.SystemId ?? "";
        return w.Fleets.Values.Where(f => f.Moving && f.Strength > 0 && f.OwnerId != n.HouseId && w.OfTheReach(f.OwnerId) && f.DestinationId.Length > 0
                && (f.DestinationId == hostAt || f.DestinationId == targetAt))
            .OrderBy(f => f.Eta).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>"to take Greywater and hold it": what the invasion came for, as the chronicle and the alert say it.</summary>
    public static string AimSays(World w, Nation n)
    {
        var h = w.Holding(n.InvasionTarget); string world = h?.Name ?? "a world of the Reach", sys = w.Galaxy?.System(h?.SystemId ?? "")?.Name ?? world;
        return n.InvasionAim switch
        {
            "tribute" => $"for tribute: it will take {world} and hold it until the Reach pays",
            "march" => $"to make the march at {sys} its own, and {world} with it",
            _ => $"to take {world} and hold it"
        };
    }

    /// <summary>An invasion that is over is struck out: its host destroyed, or spent without taking the world it came for. The points of
    /// its beating go to the house that beat it (docs/BEYOND.md, "Whose triumph"). Run before the wars are reckoned, so the nation sues in
    /// the year it is beaten.</summary>
    private void Beaten(World w)
    {
        if (w.Galaxy == null) return;
        foreach (var n in w.Nations.Where(n => n.Invasion.Length > 0).OrderBy(n => n.Id, StringComparer.Ordinal))
        {
            var target = w.Holding(n.InvasionTarget);
            if (target != null && target.OwnerId == n.HouseId)
            {
                Bump(w, InvasionYearsHeldCounter, n);
                if (w.Counter("invasion_took:" + target.Id) == 0) { w.WorldCounters["invasion_took:" + target.Id] = w.Turn; Bump(w, InvasionWorldsCounter, n); }
            }
            bool held = target != null && target.OwnerId == n.HouseId;
            // a fleet of the Reach closing on the host keeps it in the field a year more: the war ends in the battle (ReliefYears)
            bool spent = !held && w.Turn - n.WarSince >= InvasionSpent;
            if (spent && w.Turn - n.WarSince < InvasionSpent + ReliefYears && InvasionHost(w, n) != null && Relief(w, n) is { } relief && _catalog.Def(n.Id) is { } nation)
            {
                spent = false; Bump(w, "invasion_kept_by_relief", n);
                w.Log($"The great host of {nation.Name} had spent {Counted.Years(w.Turn - n.WarSince)} in the Reach, but it would not leave with {relief.Name} closing on it: it waited for the battle.");
                if (w.Protagonist?.HouseId == relief.OwnerId) w.Tell("info", $"The great host of {nation.Name} has spent its years in the Reach, but it will not leave with {relief.Name} closing on it: it waits for the battle.", "military", n.HouseId);
            }
            if (n.AtWar && !n.Fallen && _catalog.Def(n.Id) is { } nd && (InvasionHost(w, n) == null || spent))
            {   // its host is destroyed, or has spent itself without taking the world it came for: the invasion is over. The tally is what the
                // fleets did, battle by battle and world by world, and moves no further for it (the playtest of 2026-12, D11: "4 to 4" became "14
                // to 4" with no battle fought, and a remnant of three hulls sunk won a war): far enough ahead, the nation sues as the war is
                // reckoned (ResolveWar); else it makes its peace on the tally as it stands
                var host = InvasionHost(w, n);
                string still = HeldSays(w, n);
                string how = host == null ? "its great host is no more" : $"its great host has spent {Counted.Years(w.Turn - n.WarSince)} in the Reach without taking {target?.Name ?? "the world it came for"}{(still.Length > 0 ? ", though it holds " + still : "")}";
                // the chronicle's telling of it, afterwards: "was no more", "had spent … though it held"
                string had = host == null ? "its great host was no more" : $"its great host had spent {Counted.Years(w.Turn - n.WarSince)} in the Reach without taking {target?.Name ?? "the world it came for"}{(still.Length > 0 ? ", though it held " + still : "")}";
                int lead = n.ScoreReach - n.ScoreNation; string? mine = w.Protagonist?.HouseId is { } m && w.OfTheReach(m) ? m : null;
                n.Invasion = "";
                if (lead >= SuesAt(n, nd))
                {
                    w.Log($"The invasion of {Counted.Mid(nd.Name)} was beaten: {had}.");
                    if (mine != null) w.Tell("good", $"The invasion of {Counted.Mid(nd.Name)} is beaten: {how}. The tally is {n.ScoreReach} to {n.ScoreNation}, and it will sue for peace", "military", n.HouseId);
                    continue;
                }
                string terms = Best(n, nd);
                w.Log($"The invasion of {nd.Name} was over: {had}. It made its peace on the tally as it stood, {n.ScoreReach} to {n.ScoreNation}: {Was(TermsName(terms))}.");
                if (mine != null) w.Tell(lead > 0 ? "good" : lead < 0 ? "warn" : "info", $"The invasion of {nd.Name} is over: {how}. It makes its peace on the tally as it stands, {n.ScoreReach} to {n.ScoreNation}: {TermsName(terms)}", "military", n.HouseId);
                w.WorldFlags.Add("foreign_peace"); Bump(w, "invasion_ended_on_tally", n);
                Unforced(w, n, nd); EndWar(w, n, nd);
            }
            if (!n.AtWar || n.Fallen || InvasionHost(w, n) == null) { n.Invasion = ""; n.InvasionTarget = ""; n.InvasionAim = ""; }
        }
    }

    /// <summary>The worlds of the Reach a nation holds now, in words ("Ironhold Mines", "Veil Relay and Ironhold Mines"), or "": an invasion
    /// that took a world it did not come for has not "taken nothing" (the playtest of 2026-12, I30).</summary>
    public static string HeldSays(World w, Nation n) =>
        SenateSystem.AndList(w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId == n.HouseId && h.FormerOwnerId.Length > 0 && w.OfTheReach(h.FormerOwnerId)).OrderBy(h => h.Name, StringComparer.Ordinal).Select(h => h.Name).ToList());

    /// <summary>The year's invasions: one whose war is over is struck out, and on Hard and Often a new one comes when its year has come.</summary>
    private void Invasions(World w)
    {
        if (w.Galaxy == null) return;
        foreach (var n in w.Nations.Where(n => n.Invasion.Length > 0 && (!n.AtWar || n.Fallen || InvasionHost(w, n) == null))) { n.Invasion = ""; n.InvasionTarget = ""; n.InvasionAim = ""; }   // beaten ones were struck out before the wars were reckoned (Beaten); a peace made this year ends the rest
        if (!InvasionsOn(w)) return;
        int next = w.Counter(InvasionNextKey);
        if (next == 0) { w.WorldCounters[InvasionNextKey] = w.Turn + InvasionFirst + (int)(Hash($"invasion_first:{Salts(w)}") % InvasionSpread); return; }
        if (w.Turn < next) return;
        var wars = w.Nations.Where(n => n.AtWar && !n.Fallen).ToList();
        if (wars.Count >= InvasionsAtOnce || wars.Any(n => w.Turn - n.WarSince < InvasionGap)) { w.WorldCounters[InvasionNextKey] = w.Turn + 1; return; }   // not on the heels of another war beyond: two at most, the second when the first is three years old
        var invader = w.Nations.Select(n => (n, d: _catalog.Def(n.Id))).Where(x => x.d != null && MayInvade(w, x.n, x.d))
            .OrderBy(x => Hash($"invader:{x.n.Salt}:{x.n.Id}:{w.Turn}")).ThenBy(x => x.n.Id, StringComparer.Ordinal).FirstOrDefault();
        if (invader.n == null || !Invade(w, invader.n, invader.d!)) { w.WorldCounters[InvasionNextKey] = w.Turn + 1; return; }
        w.WorldCounters[InvasionNextKey] = w.Turn + InvasionGap + (int)(Hash($"invasion_gap:{invader.n.Salt}:{w.Turn}") % InvasionSpread);   // every three to five years
    }

    private static ulong Salts(World w) { ulong s = 0; foreach (var n in w.Nations) s += n.Salt; return s; }

    /// <summary>A nation that may invade: on the map and standing, at peace and owed nothing, not paid off, one that comes out of its own
    /// space (not one that would rather buy, nor one that never leaves home, nor an empire in decay unless one of the great rules it),
    /// strong enough to send a host, with a march to come through.</summary>
    private static bool MayInvade(World w, Nation n, NationDef d) =>
        n.OnMap && !n.Fallen && !n.AtWar && !n.Subdued(w.Turn) && n.PaidUntil <= w.Turn && !Buys(d) && d.Sorties != "never" && (d.Temper != "decaying" || Great(n))
        && Cap(n, d) >= InvasionLeast && Marches(w, d).Count > 0 && w.House(n.HouseId) != null;

    /// <summary>The world an invasion comes for: of the worlds of the Reach within a host's reach of the nation's marches, the nearest by
    /// the lanes from where its host musters, on a way that does not pass through the capital; never the capital itself, nor the last world
    /// its house holds; the smallest first among equals.</summary>
    public static Holding? InvasionTargetFor(World w, NationDef d, string from)
    {
        var g = w.Galaxy; if (g == null) return null;
        var marches = Marches(w, d);
        int Dist(string sys) => marches.Select(m => g.Hops(m, sys)).Where(h => h >= 0).DefaultIfEmpty(99).Min();
        return w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && h.SystemId != g.Capital && w.OfTheReach(h.OwnerId) && Dist(h.SystemId) <= HostReach
                && w.Holdings.Values.Count(o => o.OwnerId == h.OwnerId && o.IsPlanet) > 1)
            .Select(h => (h, path: g.Path(from, h.SystemId))).Where(x => x.path.Count >= 2 && !x.path.Contains(g.Capital))
            .OrderBy(x => x.path.Count).ThenBy(x => x.h.Population).ThenBy(x => x.h.Id, StringComparer.Ordinal).Select(x => x.h).FirstOrDefault();
    }

    /// <summary>The hulls a host of invasion brings against a world: what the Reach could bring against it within a year (its fleets within
    /// <see cref="InvasionNear"/> lanes and the whole navy of the house that holds it) and a quarter more again and two, or two-thirds of the
    /// nation's full strength if that is more, for a nation that invades sends most of what it has; at least <see cref="InvasionLeast"/>, at
    /// most its full strength (<paramref name="full"/>) and <see cref="InvasionMost"/>. So no one house's squadron turns it back alone.</summary>
    public static int InvasionHulls(World w, Holding target, int full = InvasionMost)
    {
        var g = w.Galaxy!;
        var near = w.Fleets.Values.Where(f => !f.IsAway && f.Strength > 0 && w.OfTheReach(f.OwnerId) && (f.OwnerId == target.OwnerId || f.SystemId == target.SystemId || g.Hops(f.SystemId, target.SystemId) is > 0 and <= InvasionNear)).Sum(f => f.Strength);
        return Math.Clamp(Math.Max(near + near / 4 + 2, full * 2 / 3), InvasionLeast, Math.Max(InvasionLeast, Math.Min(full, InvasionMost)));
    }

    /// <summary>The nation invades: its host is raised at its border, it makes war on the Reach, and the host sails for the world it came for.</summary>
    private bool Invade(World w, Nation n, NationDef d)
    {
        string border = Border(w, n, d), id = $"{n.HouseId}_invasion_{w.Turn}";
        var target = InvasionTargetFor(w, d, border); if (target == null) return false;
        if (w.Fleets.ContainsKey(id)) return false;
        int hulls = InvasionHulls(w, target, Cap(n, d));   // no more than the nation musters at its full strength
        string name = "The Great Host";
        Raise(w, id, name, n.HouseId, border, hulls, n.Commander?.CharacterId ?? "", _fleets.Rules.DefaultClass);
        var host = w.Fleets[id];
        if (!FleetSystem.SetCourse(w, host, target.SystemId, _fleets.Rules)) { w.Fleets.Remove(id); return false; }
        n.Invasion = id; n.InvasionTarget = target.Id; n.InvasionAim = InvasionAims[(int)(Hash($"aim:{n.Salt}:{w.Turn}") % (uint)InvasionAims.Length)];
        // war, as a nation that strikes makes it (Strike)
        n.AtWar = true; n.BeganIt = true; n.WarOf = ""; n.Defied = false; n.PeaceVoted = 0; n.WarSince = w.Turn; n.ScoreReach = 0; n.ScoreNation = 0; n.LastBattleTurn = w.Turn; n.Wars += 1; n.Disposition = Math.Max(-100, n.Disposition - 10);
        w.WorldCounters[WarsCounter] = w.Counter(WarsCounter) + 1; Bump(w, StruckCounter, n); Bump(w, InvasionsCounter, n); Bump(w, HostsCounter, n);
        w.WorldFlags.Add("foreign_war"); w.WorldFlags.Add("foreign_war:" + n.Id); Mark(w, "nation_strikes", n); Mark(w, "nation_host_sails", n); Mark(w, InvasionFlag, n);
        w.WorldFlags.Add(InvasionMotionFlag);
        string march = Marches(w, d).OrderBy(m => w.Galaxy!.Hops(m, target.SystemId) is var h && h >= 0 ? h : 99).ThenBy(m => m, StringComparer.Ordinal).First();
        string marchName = w.Galaxy!.System(march)?.Name ?? march, when = FleetSystem.ThereIn(w, host, _fleets.Rules), owner = w.House(target.OwnerId)?.Name ?? target.OwnerId;
        string under = n.Commander != null ? $" under {Styled(d, n.Commander, false)}" : "";
        w.Log($"{d.Name} invaded the Reach {AimSays(w, n)}. {name}, {Counted.Hulls(hulls)}{under}, came through the march at {marchName}, bound for {target.Name}{(when.Length > 0 ? $", there in {when}" : "")}.");
        if (w.Protagonist?.HouseId is { } mine && w.OfTheReach(mine))
            w.Tell("warn", $"{d.Name} has invaded the Reach {AimSays(w, n)}. {name}, {Counted.Hulls(hulls)}, is through the march at {marchName} and bound for {target.Name}, "
                + (target.OwnerId == mine ? "your world" : $"a world of {owner}") + (when.Length > 0 ? $": there in {when}" : "") + ". It is more than any one squadron near it: gather the fleets, or ask the Senate for the levy",
                "galaxy:" + target.SystemId, n.HouseId);
        FleetSystem.RefreshWarFlags(w);
        return true;
    }

    /// <summary>Where an invasion's host goes this year: to the world it came for, and there it stays, through the siege and after the world
    /// is taken, until it is beaten or the war is over. Null where it is. It comes fit to fight (round 3, the war gamer's 4: "they marched
    /// five jumps into my fortress belt and arrived at readiness 10"): worn below <see cref="HostRested"/> it rests where it lies; where its
    /// crews would come to the world below <see cref="HostArrive"/> it goes as far on the way as they come fit, and rests there; and where
    /// the fleets of the Reach over the world give its staff less than <see cref="HostSeek"/> in 100, it waits, for the Reach to scatter or
    /// its years to run out (<see cref="InvasionSpent"/>).</summary>
    private string? InvasionOrder(World w, Nation n, Fleet host)
    {
        var target = w.Holding(n.InvasionTarget);
        if (target == null || target.SystemId.Length == 0 || host.SystemId == target.SystemId) return null;
        var g = w.Galaxy; if (g == null) return target.SystemId;
        if (host.Readiness < HostRested) return null;
        if (_fleets.OddsAt(w, n.HouseId, new[] { host }, target.SystemId, seeAll: true) is { } odds && odds.Chance < HostSeek)
        {
            if (w.Counter(HeldOffKey(host)) != w.Turn)
            {
                w.WorldCounters[HeldOffKey(host)] = w.Turn; Bump(w, "invasion_held_off", n);
                string text = $"{host.Name}, {Counted.Hulls(host.Strength)}, waited at {g.System(host.SystemId)?.Name ?? host.SystemId}: {Counted.Hulls(odds.TheirHulls)} of the Reach stood guard over {target.Name}: against them its staff gave it {odds.Chance} in 100, and it went at no less than {HostSeek}.";
                w.Log(text);
                if (w.Protagonist?.HouseId is { } mine && (target.OwnerId == mine || FleetSystem.StrengthAt(w, mine, target.SystemId) > 0)) w.Tell("info", text, "galaxy:" + target.SystemId, n.HouseId);
            }
            return null;
        }
        if (_fleets.ReadinessOnArrival(w, host, target.SystemId) >= HostArrive) return target.SystemId;
        // a stage on the way: the farthest system on the lanes to it that its crews reach fit to fight
        var path = g.Path(host.SystemId, target.SystemId); string? stage = null;
        for (int i = 1; i < path.Count - 1; i++) if (_fleets.ReadinessOnArrival(w, host, path[i]) >= HostArrive) stage = path[i];
        return stage;
    }
}
