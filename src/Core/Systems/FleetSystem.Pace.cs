using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The pace of the fleets (docs/MILITARY.md, "Several jumps a year"; the war gamer of round 1: "One jump a year is far too slow ... Make a war
/// fit in two or three years"). A jump takes months by the lane: four on a main lane of the core and middle rings, six on a common lane (the
/// rim, beyond the Reach, or into a world an enemy holds), twelve on a hard one, into a system where an enemy fleet lies or through a lawless
/// region; half as long again for a
/// fleet worn under fifty readiness or short of supply. The year's turn sails every fleet under way month by month, together, so that a fleet
/// coming into a system held against it is stopped there in the month it comes (<see cref="Holds"/>), and the year's battles are fought in
/// the order the fleets met. A fleet stands at the last system it came to; the months toward the next are carried into the next year.
/// Readiness and fuel are charged by the jump. RNG-free.
/// </summary>
public sealed partial class FleetSystem
{
    public const string MainLane = "main", CommonLane = "common", HardLane = "hard";
    public static readonly string[] SeasonNames = { "spring", "summer", "autumn", "winter" };
    /// <summary>The season of a month of the year, 0 to 11.</summary>
    public static string Season(int month) => SeasonNames[Math.Clamp(month, 0, 11) / 3];

    /// <summary>The ways a system on a route is dangerous to a house, for the Move drawer and the route on the map.</summary>
    public sealed record Danger(bool Hostile, bool EnemyFleet, bool Lawless, bool March, bool Beyond)
    {
        public bool Any => Hostile || EnemyFleet || Lawless || March || Beyond;
        public string Says => string.Join(", ", new[] { Hostile ? "held by an enemy" : null, EnemyFleet ? "an enemy fleet lies there" : null, Lawless ? "lawless" : null, March ? "a march" : null, Beyond ? "beyond the Reach" : null }.Where(s => s != null));
    }

    /// <summary>What a house's fleets meet on the lanes this year: the systems held or guarded against it, asked once for a whole route or
    /// a whole list of them.</summary>
    public sealed class PaceView
    {
        private readonly World _w; private readonly FleetRules _r; private readonly string _house; private readonly HashSet<string> _held = new(StringComparer.Ordinal), _guarded = new(StringComparer.Ordinal);
        public PaceView(World w, FleetRules r, string houseId)
        {
            _w = w; _r = r; _house = houseId;
            foreach (var h in w.Holdings.Values) if (h.IsPlanet && h.SystemId.Length > 0 && h.OwnerId != houseId && h.OwnerId != PirateSystem.HouseId && w.AtWar(h.OwnerId, houseId)) _held.Add(h.SystemId);
            foreach (var f in w.Fleets.Values) if (!f.Moving && !f.IsAway && f.Strength > 0 && f.OwnerId != houseId && w.AtWar(f.OwnerId, houseId)) _guarded.Add(f.SystemId);
        }
        public FleetRules Rules => _r;

        public Danger DangerAt(string systemId)
        {
            var g = _w.Galaxy!;
            return new Danger(_held.Contains(systemId), _guarded.Contains(systemId), Lawless(systemId), IsMarch(g, systemId), g.RingOf(systemId) == Galaxy.Ring.Beyond);
        }
        private bool Lawless(string systemId) => _w.Galaxy!.System(systemId) is { RegionId.Length: > 0 } s && RegionSystem.StateOf(_w, s.RegionId).Lawlessness >= _r.LawlessPassage;

        /// <summary>Main, common or hard: the kind of the lane from one system into the next.</summary>
        public string Kind(string from, string to)
        {
            var g = _w.Galaxy!; string rf = g.RingOf(from), rt = g.RingOf(to);
            if (_guarded.Contains(to) || Lawless(to)) return HardLane;   // contested or lawless: one a year
            if (rf == Galaxy.Ring.Beyond || rt == Galaxy.Ring.Beyond || _held.Contains(to)) return CommonLane;   // foreign space, or a world held against it
            return rf is Galaxy.Ring.Core or Galaxy.Ring.Middle && rt is Galaxy.Ring.Core or Galaxy.Ring.Middle ? MainLane : CommonLane;
        }
        public int LaneMonths(string kind) => kind switch { MainLane => _r.MonthsMainLane, CommonLane => _r.MonthsCommonLane, _ => _r.MonthsHardLane };
        /// <summary>Whether a fleet goes slowly: worn under the rule's readiness, or short of supply.</summary>
        public bool Slow(Fleet f) => f.Readiness < _r.SlowReadiness || f.Supply < _r.SupplyLow;
        /// <summary>The months a jump takes this fleet.</summary>
        public int Months(Fleet f, string from, string to) { int m = LaneMonths(Kind(from, to)); return Slow(f) ? Math.Max(1, (m * _r.SlowPct + 99) / 100) : Math.Max(1, m); }
    }

    /// <summary>A march: a system of the rim with a lane into the space beyond the Reach.</summary>
    public static bool IsMarch(Galaxy.Galaxy g, string systemId) => g.RingOf(systemId) == Galaxy.Ring.Rim && g.Neighbors(systemId).Any(n => g.RingOf(n) == Galaxy.Ring.Beyond);

    /// <summary>One system on a route as the staff reckons it: who holds it, what danger lies there, the kind of lane into it, and the month
    /// it is reached counted from the start of this year (0 to 11 this year, 12 to 23 the next), whether it is one of the stops ordered.</summary>
    public sealed record Leg(string SystemId, string Name, string Holder, Danger Danger, string Lane, int Month, int Year, bool Stop)
    {
        public string Season => FleetSystem.Season(Month % 12);
        /// <summary>"the summer of year 9".</summary>
        public string When => $"the {Season} of year {Year}";
    }

    /// <summary>The route a fleet would sail from where it lies to <paramref name="destinationId"/> and then each stop, system by system, at
    /// the pace it has now, with the months it has sailed toward its next system already. Empty when there is no way. The first leg goes
    /// round a gate held against it, as the order does.</summary>
    public static List<Leg> Plan(World w, FleetRules r, Fleet f, string destinationId, IReadOnlyList<string>? stops = null, PaceView? view = null)
    {
        var legs = new List<Leg>(); var g = w.Galaxy; if (g == null) return legs;
        view ??= new PaceView(w, r, f.OwnerId);
        var targets = new List<string> { destinationId }; if (stops != null) targets.AddRange(stops);
        string from = f.SystemId; int months = -(f.Moving && f.Route.Count > 0 && f.Route[^1] == destinationId ? f.Months : 0); bool first = true;
        int year0 = w.YearOfRecord;
        foreach (var t in targets)
        {
            var path = g.Path(from, t, first ? Commands.MoveFleetCommand.Barred(w, f.OwnerId) : null); if (path.Count < 2) return new List<Leg>();
            for (int i = 1; i < path.Count; i++)
            {
                string lane = view.Kind(path[i - 1], path[i]); months += view.Months(f, path[i - 1], path[i]);
                string holder = w.PlanetHolder(path[i]) is { Length: > 0 } hid ? w.House(hid)?.Name ?? hid : "";
                int at = Math.Max(0, months - 1);
                legs.Add(new Leg(path[i], g.System(path[i])?.Name ?? path[i], holder, view.DangerAt(path[i]), lane, at, year0 + at / 12, i == path.Count - 1));
            }
            from = t; first = false;
        }
        return legs;
    }

    /// <summary>The whole years a route takes: the year it comes there counted from this one, at least one.</summary>
    public static int YearsOf(IReadOnlyList<Leg> legs) => legs.Count == 0 ? 0 : legs[^1].Month / 12 + 1;

    /// <summary>The jumps of a route made in each year of it, this year first.</summary>
    public static int[] JumpsByYear(IReadOnlyList<Leg> legs)
    {
        var by = new int[YearsOf(legs)]; foreach (var l in legs) by[l.Month / 12]++;
        return by;
    }

    /// <summary>What a route takes from a fleet's readiness, as the year's turn charges it: the fall a jump for each jump of a year, and
    /// one at least for a year spent on a long jump, halved with a supply ship aboard, less what its captain keeps back.</summary>
    public static int WearOf(World w, FleetRules r, Fleet f, IReadOnlyList<Leg> legs)
    {
        int fall = Math.Max(0, r.ReadinessDecayMoving - CaptainHolds(w, f));
        return JumpsByYear(legs).Sum(j => Math.Max(1, j) * fall / (Tender(f) ? 2 : 1));
    }

    /// <summary>Set a fleet under way to a system along the lanes, at the pace (several jumps a year): its route is the shortest way round
    /// a gate held against it. Its standing order is struck out unless <paramref name="orders"/> gives one. False when there is no way.</summary>
    public static bool SetCourse(World w, Fleet f, string destinationId, FleetRules? rules = null, string orders = "")
    {
        var g = w.Galaxy; if (g == null || f.SystemId == destinationId) return false;
        var path = g.Path(f.SystemId, destinationId, Commands.MoveFleetCommand.Barred(w, f.OwnerId)); if (path.Count < 2) return false;
        f.DestinationId = destinationId; f.Route = path.Skip(1).ToList(); f.Months = 0; f.From = f.SystemId; f.Orders = orders;
        Reckon(w, rules ?? FleetRules.Default, f); f.Voyage = f.Eta;
        return true;
    }

    /// <summary>A fleet under way: the years until it comes to its destination, and the jumps it makes in the coming year, at its pace now.</summary>
    public static void Reckon(World w, FleetRules r, Fleet f)
    {
        if (!f.Moving || f.Route.Count == 0) { f.JumpsNext = f.Moving ? 1 : 0; return; }
        var view = new PaceView(w, r, f.OwnerId); int months = -f.Months, jumps = 0; string from = f.SystemId;
        foreach (var s in f.Route) { months += view.Months(f, from, s); if (months <= 12) jumps++; from = s; }
        f.Eta = Math.Max(1, (Math.Max(1, months) + 11) / 12); f.JumpsNext = jumps;
    }

    /// <summary>"arriving at Greywater in the summer of year 9", for a fleet under way; "" for one that is not.</summary>
    public static string ArrivalSays(World w, Fleet f, FleetRules? rules = null)
    {
        if (!f.Moving || w.Galaxy == null) return "";
        string where = w.Galaxy.System(f.DestinationId)?.Name ?? f.DestinationId;
        if (f.Route.Count == 0) return $"arriving at {where} in year {w.Turn + Math.Max(1, f.Eta) - 1}";
        var legs = Plan(w, rules ?? FleetRules.Default, f, f.DestinationId);
        return legs.Count == 0 ? $"bound for {where}" : $"arriving at {where} in {legs[^1].When}";
    }

    /// <summary>When a fleet under way comes to where it is bound, for a line on a card: "the summer of year 9" ("" when it is not under way).</summary>
    public static string ThereIn(World w, Fleet f, FleetRules? rules = null)
    {
        if (!f.Moving || w.Galaxy == null) return "";
        if (f.Route.Count == 0) return $"year {w.Turn + Math.Max(1, f.Eta) - 1}";
        var legs = Plan(w, rules ?? FleetRules.Default, f, f.DestinationId);
        return legs.Count == 0 ? "" : legs[^1].When;
    }

    /// <summary>The jumps a fleet under way has still to make.</summary>
    public static int JumpsLeft(Fleet f) => !f.Moving ? 0 : f.Route.Count > 0 ? f.Route.Count : Math.Max(1, f.Eta);

    /// <summary>Whether a fleet holds the system it lies in against an enemy passing through: one given "Hold here", one that has come to
    /// the place it was sent to intercept, and any fleet lying over a world of its own house. Raiders hold nothing: they roam.</summary>
    public static bool Holds(World w, Fleet f) =>
        !f.Moving && !f.IsAway && !f.LaidUp && f.Strength > 0 && f.OwnerId != PirateSystem.HouseId
        && (f.Orders == "hold" || f.Orders.StartsWith("intercept:", StringComparison.Ordinal) || w.PlanetHolder(f.SystemId) == f.OwnerId);

    /// <summary>The fleet that stops this one where it now stands, or null: a fleet at war with it that holds the system.</summary>
    public static Fleet? CaughtBy(World w, Fleet f) =>
        w.Fleets.Values.Where(x => x.Id != f.Id && x.SystemId == f.SystemId && x.OwnerId != f.OwnerId && w.AtWar(x.OwnerId, f.OwnerId) && Holds(w, x))
            .OrderByDescending(x => x.Strength).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>The year's sailing: every fleet under way at the pace makes its jumps month by month, all together. A fleet that comes to its
    /// destination arrives (and sails on to its next stop, if it has one); a fleet that comes into a system held against it is stopped there,
    /// to fight at the year's turn.</summary>
    private void Advance(World w)
    {
        foreach (var f in w.Fleets.Values) { f.Jumps = 0; f.CameMonth = -1; if (!f.Moving && f.Route.Count > 0) { f.Route.Clear(); f.Months = 0; } }
        var movers = w.Fleets.Values.Where(f => f.Moving && !f.IsAway && f.Route.Count > 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        foreach (var f in movers.Where(f => f.Route[^1] != f.DestinationId || f.Route[0] == f.SystemId).ToList()) { f.Route.Clear(); f.Months = 0; movers.Remove(f); }   // a route the fleet was taken off by hand: the old reckoning
        if (movers.Count == 0) return;
        for (int m = 0; m < 12; m++)
        {
            var views = new Dictionary<string, PaceView>(StringComparer.Ordinal);
            PaceView ViewOf(string house) => views.TryGetValue(house, out var v) ? v : views[house] = new PaceView(w, _rules, house);
            foreach (var f in movers)
            {
                if (!f.Moving || f.Route.Count == 0 || !w.Fleets.ContainsKey(f.Id)) continue;
                f.Months += 1;
                if (f.Months < ViewOf(f.OwnerId).Months(f, f.SystemId, f.Route[0])) continue;
                f.Months = 0; f.SystemId = f.Route[0]; f.Route.RemoveAt(0); f.Jumps++; f.CameMonth = m; views.Clear();
                if (f.Route.Count == 0)
                {
                    string target = f.Orders.StartsWith("intercept:", StringComparison.Ordinal) || f.Orders == "guard" ? f.Orders : "";   // (a company hired to guard a system holds it when it comes there)
                    f.DestinationId = ""; f.Eta = 0; f.Voyage = 0; f.From = "";
                    if (target.Length > 0) f.Orders = "hold";   // come to where it meant to meet them: it holds there
                    else if (f.Orders == "home") f.Orders = "";
                    Arrive(w, f, Season(m)); SailOn(w, f);
                    continue;
                }
            }
            // a fleet that stands in a system held against it, having come into it this year, is stopped there
            foreach (var f in movers.Where(f => f.Moving && f.Jumps > 0 && w.Fleets.ContainsKey(f.Id)))
            {
                if (CaughtBy(w, f) is not { } by) continue;
                string at = w.Galaxy!.System(f.SystemId)?.Name ?? f.SystemId, bound = w.Galaxy.System(f.DestinationId)?.Name ?? f.DestinationId;
                f.DestinationId = ""; f.Route.Clear(); f.Waypoints.Clear(); f.Months = 0; f.Eta = 0; f.Voyage = 0; f.From = ""; f.Orders = ""; f.CameMonth = m;
                f.ArrivedTurn = w.Turn;
                string text = $"{f.Name} of {w.House(f.OwnerId)?.Name ?? f.OwnerId}, bound for {bound}, is stopped at {at} in the {Season(m)} by {by.Name} of {w.House(by.OwnerId)?.Name ?? by.OwnerId}, which holds the system. They must fight.";
                w.Log(text);
                var mine = w.Protagonist?.HouseId;
                if (mine != null && (f.OwnerId == mine || by.OwnerId == mine)) w.Tell(f.OwnerId == mine ? "warn" : "good", text, "galaxy:" + f.SystemId, f.OwnerId == mine ? by.OwnerId : f.OwnerId);
                w.WorldCounters[InterceptedCounter] = w.Counter(InterceptedCounter) + 1;
            }
        }
        foreach (var f in movers.Where(f => f.Moving && w.Fleets.ContainsKey(f.Id))) Reckon(w, _rules, f);
    }

    /// <summary>Fleets stopped on their way by a fleet holding a system against them: counted for the soak (docs/MILITARY.md).</summary>
    public const string InterceptedCounter = "fleets_intercepted";

    /// <summary>The month the last fleet came into a system this year, -1 when every fleet there lay there all year: the year's battles are
    /// fought in the order the fleets met.</summary>
    public static int MetMonth(World w, string systemId) =>
        w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && f.SystemId == systemId && f.ArrivedTurn == w.Turn).Select(f => f.CameMonth).DefaultIfEmpty(-1).Max();

    /// <summary>Where and when a fleet could meet an enemy fleet under way (docs/MILITARY.md, "Hold and intercept"): the first system on that
    /// fleet's route this one can reach no later than it does, and the season each comes there. Null when it cannot be caught on its way.</summary>
    public sealed record Meeting(string SystemId, string Name, Leg Ours, Leg Theirs);
    public static Meeting? MeetingWith(World w, FleetRules r, Fleet f, Fleet target)
    {
        if (w.Galaxy == null || !target.Moving || f.Moving || f.IsAway || target.IsAway) return null;
        var theirs = target.Route.Count > 0 ? Plan(w, r, target, target.DestinationId) : new List<Leg>();
        if (theirs.Count == 0) return null;
        var view = new PaceView(w, r, f.OwnerId);
        foreach (var t in theirs)
        {
            if (t.SystemId == f.SystemId) return new Meeting(t.SystemId, t.Name, new Leg(f.SystemId, t.Name, t.Holder, t.Danger, MainLane, 0, w.YearOfRecord, true), t);
            var ours = Plan(w, r, f, t.SystemId, null, view); if (ours.Count == 0) continue;
            if (ours[^1].Month <= t.Month) return new Meeting(t.SystemId, t.Name, ours[^1], t);
        }
        return null;
    }
}
