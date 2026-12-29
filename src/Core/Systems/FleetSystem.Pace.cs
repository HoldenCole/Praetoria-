using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The pace of the fleets (docs/MILITARY.md, "Several jumps a year"; the war gamer of round 1: "One jump a year is far too slow ... Make a war
/// fit in two or three years"; of round 2, I-07: "Four jumps to The Long Grass took a whole year"). A jump takes months by the lane, reckoned
/// to the half month: one on a main lane of the core and middle rings, one and a half on a common lane (the rim, beyond the Reach, or into a
/// world an enemy holds), four on a hard one, into a system where an enemy fleet lies or through a lawless region; half as long again for a
/// fleet worn under fifty readiness or short of supply. Four jumps take a season or two, and the Reach's width of about ten is crossed in a
/// year. The year's turn sails every fleet under way half a month at a time, together, so that a fleet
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
        private readonly HashSet<string>? _wild; private readonly World _w; private readonly FleetRules _r; private readonly string _house; private readonly HashSet<string> _held = new(StringComparer.Ordinal), _guarded = new(StringComparer.Ordinal);
        public PaceView(World w, FleetRules r, string houseId)
        {
            _w = w; _r = r; _house = houseId; _wild = w.Unlit != null ? NationSystem.Wilds(w) : null;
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
            if (_wild != null && _wild.Contains(to) && !_guarded.Contains(to)) return g.IsRoad(from, to) ? MainLane : CommonLane;   // the empty country (docs/UNLIT.md): there is nobody there to be lawless
            if (_guarded.Contains(to) || Lawless(to)) return HardLane;   // contested or lawless: one a year
            if (g.IsRoad(from, to) && !_held.Contains(to)) return MainLane;   // the Great Road, whoever's space it runs through (docs/GALAXY_SHAPES.md)
            if (rf == Galaxy.Ring.Beyond || rt == Galaxy.Ring.Beyond || _held.Contains(to)) return CommonLane;   // foreign space, or a world held against it
            return rf is Galaxy.Ring.Core or Galaxy.Ring.Middle && rt is Galaxy.Ring.Core or Galaxy.Ring.Middle ? MainLane : CommonLane;
        }
        public double LaneMonths(string kind) => kind switch { MainLane => _r.MonthsMainLane, CommonLane => _r.MonthsCommonLane, _ => _r.MonthsHardLane };
        /// <summary>The half-months a lane of the kind takes a fleet at its best pace.</summary>
        public int LaneHalves(string kind) => Math.Max(1, (int)Math.Round(2 * LaneMonths(kind)));
        /// <summary>Whether a fleet goes slowly: worn under the rule's readiness, or short of supply. A free company keeps itself, and is never short.</summary>
        public bool Slow(Fleet f) => f.Readiness < _r.SlowReadiness || (f.Supply < _r.SupplyLow && !KeepsItself(f));
        /// <summary>The half-months a jump takes this fleet (the pace's unit: <see cref="Fleet.Months"/> counts them).</summary>
        public int Halves(Fleet f, string from, string to) { int h = LaneHalves(Kind(from, to)) ; if (f.Dark && _wild != null && (_wild.Contains(from) || _wild.Contains(to))) h = (h * (_w.HasFlag(UnlitSystem.ShutterFlag) ? UnlitSystem.ShutterPct : UnlitSystem.DarkPct) + 99) / 100; return Slow(f) ? Math.Max(1, (h * _r.SlowPct + 99) / 100) : Math.Max(1, h); }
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
    /// round a gate held against it, as the order does. A fleet under way that is given a new course finishes the jump it is making first:
    /// the route runs from its next stop (round 2, I-06: "allow 'Move' on a fleet that is already moving, with a new route from its next stop").</summary>
    public static List<Leg> Plan(World w, FleetRules r, Fleet f, string destinationId, IReadOnlyList<string>? stops = null, PaceView? view = null)
    {
        var legs = new List<Leg>(); var g = w.Galaxy; if (g == null) return legs;
        view ??= new PaceView(w, r, f.OwnerId);
        var targets = new List<string> { destinationId }; if (stops != null) targets.AddRange(stops);
        string from = f.SystemId; int halves = 0; bool first = true;
        int year0 = w.YearOfRecord;
        void Add(string to, string lane, bool stop)
        {
            string holder = w.PlanetHolder(to) is { Length: > 0 } hid ? w.House(hid)?.Name ?? hid : "";
            int at = Math.Max(0, halves - 1) / 2;
            legs.Add(new Leg(to, f.OwnerId == w.Protagonist?.HouseId ? UnlitSystem.Name(w, to) : g.System(to)?.Name ?? to, holder, view.DangerAt(to), lane, at, year0 + at / 12, stop));
        }
        if (f.Moving && f.Route.Count > 0)
        {
            if (f.Route[^1] == destinationId) halves = -f.Months;   // its own course, with what it has sailed of the jump it is making
            else
            {   // a new course: the jump it is making is finished first, and the new route runs on from that next stop
                string next = f.Route[0];
                halves = view.Halves(f, from, next) - f.Months; Add(next, view.Kind(from, next), next == destinationId && targets.Count == 1);
                from = next; first = false;
                if (next == destinationId) targets.RemoveAt(0);
            }
        }
        var unknown = UnlitSystem.Unknown(w, f.OwnerId);
        foreach (var t in targets)
        {
            var path = g.Path(from, t, first ? Commands.MoveFleetCommand.Barred(w, f.OwnerId) : unknown != null ? unknown.Contains : null); if (path.Count < 2) return new List<Leg>();
            for (int i = 1; i < path.Count; i++)
            {
                string lane = view.Kind(path[i - 1], path[i]); halves += view.Halves(f, path[i - 1], path[i]);
                Add(path[i], lane, i == path.Count - 1);
            }
            from = t; first = false;
        }
        return legs;
    }

    /// <summary>The system a fleet under way plans a new course from: the next system on its route, which it reaches before it turns (round
    /// 2, I-06). Its own system for a fleet at rest, or one on the old reckoning of a year a jump.</summary>
    public static string PlansFrom(Fleet f) => f.Moving && f.Route.Count > 0 ? f.Route[0] : f.SystemId;

    /// <summary>"a month", "a season", "half a year", "about a year": how long a voyage of so many months takes, said without the year it
    /// ends in, which does not drift as the years pass (round 2, I-05: "The Iron Lanterns company was due in the 'summer of year 3' (in year
    /// I), then year 9, 11 and 12 as the years passed").</summary>
    public static string SailSays(int months) => months <= 1 ? "a month's sail" : months <= 2 ? "two months' sail" : months <= 3 ? "a season's sail" : months <= 6 ? "two seasons' sail"
        : months <= 9 ? "three seasons' sail" : months <= 12 ? "a year's sail" : months <= 18 ? "a year and a half's sail" : $"{(months + 11) / 12} years' sail";
    /// <summary>The months a route takes from now, at least one.</summary>
    public static int MonthsOf(IReadOnlyList<Leg> legs) => legs.Count == 0 ? 0 : legs[^1].Month + 1;

    /// <summary>The whole years a route takes: the year it comes there counted from this one, at least one.</summary>
    public static int YearsOf(IReadOnlyList<Leg> legs) => legs.Count == 0 ? 0 : legs[^1].Month / 12 + 1;

    /// <summary>The jumps of a route made in each year of it, this year first.</summary>
    public static int[] JumpsByYear(IReadOnlyList<Leg> legs)
    {
        var by = new int[YearsOf(legs)]; foreach (var l in legs) by[l.Month / 12]++;
        return by;
    }

    /// <summary>What a jump takes from a fleet's readiness: less what its captain keeps back, and less in the empty country, where there is no one to be ready for (docs/UNLIT.md).</summary>
    public const int EmptyFall = 2;
    public static int FallOf(World w, FleetRules r, Fleet f, string to) { int fall = Math.Max(0, r.ReadinessDecayMoving - CaptainHolds(w, f)); return fall > 1 && w.Unlit != null && (NationSystem.Wild(w, f.SystemId) || (to.Length > 0 && NationSystem.Wild(w, to))) ? Math.Min(fall, EmptyFall) : fall; }

    /// <summary>What a route takes from a fleet's readiness, as the year's turn charges it: the fall a jump for each jump of a year, and
    /// one at least for a year spent on a long jump, halved with a supply ship aboard, less what its captain keeps back.</summary>
    public static int WearOf(World w, FleetRules r, Fleet f, IReadOnlyList<Leg> legs)
    {
        int fall = FallOf(w, r, f, legs.Count > 0 ? legs[^1].SystemId : "");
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
        Promise(w, rules ?? FleetRules.Default, f);
        return true;
    }

    /// <summary>A fleet under way is given a new course (round 2, I-06): it finishes the jump it is making, keeping what it has sailed of it,
    /// and sails on from that next stop to <paramref name="destinationId"/>. A fleet at rest sets its course as ever. False when there is no
    /// way on from the next stop.</summary>
    public static bool Redirect(World w, Fleet f, string destinationId, FleetRules? rules = null, string orders = "")
    {
        if (!f.Moving || f.Route.Count == 0) return SetCourse(w, f, destinationId, rules, orders);
        var g = w.Galaxy; if (g == null) return false;
        string next = f.Route[0];
        List<string> route;
        if (next == destinationId) route = new List<string> { next };
        else { var path = g.Path(next, destinationId, Commands.MoveFleetCommand.Barred(w, f.OwnerId)); if (path.Count < 2) return false; route = path.ToList(); }
        f.DestinationId = destinationId; f.Route = route; f.Orders = orders;   // f.Months: what it has sailed of the jump to the next stop stands
        if (f.From.Length == 0) f.From = f.SystemId;
        Reckon(w, rules ?? FleetRules.Default, f); f.Voyage = f.Eta;
        Promise(w, rules ?? FleetRules.Default, f);
        return true;
    }

    /// <summary>The arrival a course is given with (round 2, I-05): the month of it counted from year 0, kept so the card can say when
    /// something named has moved it since, and what.</summary>
    public static void Promise(World w, FleetRules r, Fleet f)
    {
        var legs = Plan(w, r, f, f.DestinationId);
        f.Promised = legs.Count == 0 ? 0 : legs[^1].Year * 12 + legs[^1].Month % 12; f.Delay = "";
    }

    /// <summary>When a fleet under way comes to where it is bound, as a month counted from year 0, at its pace now; 0 when it is not under way.</summary>
    public static int DueMonth(World w, FleetRules r, Fleet f)
    {
        if (!f.Moving || f.Route.Count == 0) return 0;
        var legs = Plan(w, r, f, f.DestinationId); return legs.Count == 0 ? 0 : legs[^1].Year * 12 + legs[^1].Month % 12;
    }

    /// <summary>Why a fleet under way will come later (or sooner) than it was first promised, in words, or "" when it is on time (round 2,
    /// I-05: "an arrival given is kept unless something named changes it, and then the card says what"): worn under fifty readiness, short of
    /// supply, an enemy fleet or lawless space on the way, a course changed, or a merge. The season it is due now and the one first given.</summary>
    public static string DelaySays(World w, FleetRules r, Fleet f)
    {
        if (!f.Moving || f.Route.Count == 0 || f.Promised <= 0) return "";
        int due = DueMonth(w, r, f); if (due == 0 || due == f.Promised) return "";
        string Then(int m) => $"the {Season(m % 12)} of year {m / 12}";
        var view = new PaceView(w, r, f.OwnerId); var why = new List<string>();
        if (f.Delay.Length > 0) why.Add(f.Delay);
        if (f.Readiness < r.SlowReadiness) why.Add($"worn to readiness {f.Readiness}, under {r.SlowReadiness}, it sails half as slow again");
        else if (view.Slow(f)) why.Add($"short of supply ({f.Supply}), it sails half as slow again");
        string at = f.SystemId; foreach (var s in f.Route) { var d = view.DangerAt(s); if (view.Kind(at, s) == HardLane) { why.Add($"{UnlitSystem.Name(w, s)} lies on its way, {(d.EnemyFleet ? "an enemy fleet there" : d.Lawless ? "lawless space" : "held against it")}: a hard lane"); break; } at = s; }
        if (why.Count == 0) why.Add(due > f.Promised ? "the lanes ahead are slower than when it sailed" : "the lanes ahead are quicker than when it sailed");
        return $"{(due > f.Promised ? "Delayed" : "Early")}: there in {Then(due)}, not {Then(f.Promised)} as first given. {Cap1(string.Join("; ", why))}.";
    }
    private static string Cap1(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>A fleet under way: the years until it comes to its destination, and the jumps it makes in the coming year, at its pace now.</summary>
    public static void Reckon(World w, FleetRules r, Fleet f)
    {
        if (!f.Moving || f.Route.Count == 0) { f.JumpsNext = f.Moving ? 1 : 0; return; }
        var view = new PaceView(w, r, f.OwnerId); int halves = -f.Months, jumps = 0; string from = f.SystemId;
        foreach (var s in f.Route) { halves += view.Halves(f, from, s); if (halves <= 24) jumps++; from = s; }
        f.Eta = Math.Max(1, (Math.Max(1, halves) + 23) / 24); f.JumpsNext = jumps;
    }

    /// <summary>"arriving at Greywater in the summer of year 9", for a fleet under way; "" for one that is not.</summary>
    public static string ArrivalSays(World w, Fleet f, FleetRules? rules = null)
    {
        if (!f.Moving || w.Galaxy == null) return "";
        string where = f.OwnerId == w.Protagonist?.HouseId ? UnlitSystem.Mid(w, f.DestinationId) : w.Galaxy.System(f.DestinationId)?.Name ?? f.DestinationId;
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
        foreach (var f in w.Fleets.Values) { f.Jumps = 0; f.CameMonth = -1; f.Track.Clear(); if (!f.Moving && f.Route.Count > 0) { f.Route.Clear(); f.Months = 0; } }
        var movers = w.Fleets.Values.Where(f => f.Moving && !f.IsAway && f.Route.Count > 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        foreach (var f in movers.Where(f => f.Route[^1] != f.DestinationId || f.Route[0] == f.SystemId).ToList()) { f.Route.Clear(); f.Months = 0; movers.Remove(f); }   // a route the fleet was taken off by hand: the old reckoning
        if (movers.Count == 0 && !w.Fleets.Values.Any(f => f.Patrol.Length > 0 || f.Hunts.Length > 0)) return;
        for (int t = 0; t < 24; t++)   // half a month at a time (round 2, I-07)
        {
            int m = t / 2;
            var views = new Dictionary<string, PaceView>(StringComparer.Ordinal);
            PaceView ViewOf(string house) => views.TryGetValue(house, out var v) ? v : views[house] = new PaceView(w, _rules, house);
            // a fleet on patrol that has held one end of it a season sails for the other (round 2, I-06)
            foreach (var f in w.Fleets.Values.Where(f => f.Patrol.Length > 0 && !f.Moving).OrderBy(f => f.Id, StringComparer.Ordinal).ToList())
            {
                var ends = f.Patrol.Split('|');
                if (ends.Length != 2 || f.IsAway || f.LaidUp || !ends.Contains(f.SystemId)) { EndPatrol(w, f, "it was taken off its beat"); continue; }
                if (--f.PatrolWait > 0) continue;
                string other = ends[0] == f.SystemId ? ends[1] : ends[0];
                if (Unfuelled(w, f.OwnerId) && Burns(f)) { f.PatrolWait = 1; continue; }   // dry tanks: it holds where it is until helium-3 is found
                if (!SetCourse(w, f, other, _rules)) { EndPatrol(w, f, $"no way lies open to {w.Galaxy?.System(other)?.Name ?? other}"); continue; }
                f.PatrolWait = PatrolHold;   // counted down again once it lies at the other end
                if (!movers.Contains(f)) movers.Add(f);
            }
            foreach (var f in w.Fleets.Values.Where(f => f.Hunts.Length > 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList()) if (HuntOn(w, f) && !movers.Contains(f)) movers.Add(f);
            MeetOnTheLane(w, movers, ViewOf, m);
            foreach (var f in movers)
            {
                if (!f.Moving || f.Route.Count == 0 || !w.Fleets.ContainsKey(f.Id)) continue;
                f.Months += 1;
                if (f.Months < ViewOf(f.OwnerId).Halves(f, f.SystemId, f.Route[0])) continue;
                MapMarks.Step(f, f.SystemId, f.Route[0], t + 1);   // its way, for the map's playback of the year (docs/GALAXY.md)
                f.Months = 0; f.SystemId = f.Route[0]; f.Route.RemoveAt(0); f.Jumps++; f.CameMonth = m; views.Clear();
                if (f.Route.Count == 0)
                {
                    string target = f.Orders.StartsWith("intercept:", StringComparison.Ordinal) || f.Orders == "guard" ? f.Orders : "";   // (a company hired to guard a system holds it when it comes there)
                    f.DestinationId = ""; f.Eta = 0; f.Voyage = 0; f.From = ""; f.Promised = 0; f.Delay = "";
                    if (target.Length > 0) f.Orders = "hold";   // come to where it meant to meet them: it holds there
                    else if (f.Orders == "home") f.Orders = "";
                    Arrive(w, f, Season(m)); SailOn(w, f); ThenOn(w, f);
                    if (f.Patrol.Length > 0 && !f.Moving) f.Orders = "hold";   // on its beat it holds each end it lies at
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
                string text = $"{f.Name} of {w.House(f.OwnerId)?.Name ?? f.OwnerId}, bound for {bound}, was stopped at {at} in the {Season(m)} by {by.Name} of {w.House(by.OwnerId)?.Name ?? by.OwnerId}, which held the system. They had to fight.";
                w.Log(text);
                var mine = w.Protagonist?.HouseId;
                if (mine != null && (f.OwnerId == mine || by.OwnerId == mine)) w.Tell(f.OwnerId == mine ? "warn" : "good", $"{f.Name} of {w.House(f.OwnerId)?.Name ?? f.OwnerId}, bound for {bound}, is stopped at {at} in the {Season(m)} by {by.Name} of {w.House(by.OwnerId)?.Name ?? by.OwnerId}, which holds the system. They must fight.", "galaxy:" + f.SystemId, f.OwnerId == mine ? by.OwnerId : f.OwnerId);
                w.WorldCounters[InterceptedCounter] = w.Counter(InterceptedCounter) + 1;
            }
        }
        foreach (var f in movers.Where(f => f.Moving && w.Fleets.ContainsKey(f.Id))) Reckon(w, _rules, f);
    }

    /// <summary>Two fleets at war on one lane, each sailing for where the other left, meet on it, and fight at the end nearer to where they met
    /// (the price trend's war gamer, 2026-12-24: "my 4 passed the Concord's 21 on the same single lane going the other way, no meeting").</summary>
    private static void MeetOnTheLane(World w, List<Fleet> movers, Func<string, PaceView> viewOf, int month)
    {
        bool Under(Fleet f) => f.Moving && f.Route.Count > 0 && w.Fleets.ContainsKey(f.Id);
        foreach (var a in movers)
        {
            if (!Under(a)) continue;
            var b = movers.Where(x => string.CompareOrdinal(x.Id, a.Id) > 0 && Under(x) && x.SystemId == a.Route[0] && x.Route[0] == a.SystemId && w.AtWar(a.OwnerId, x.OwnerId))
                .OrderByDescending(x => x.Strength).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
            if (b == null) continue;
            double ca = (a.Months + 1.0) / Math.Max(1, viewOf(a.OwnerId).Halves(a, a.SystemId, a.Route[0])), cb = (b.Months + 1.0) / Math.Max(1, viewOf(b.OwnerId).Halves(b, b.SystemId, b.Route[0]));
            if (ca + cb < 1) continue;   // the lane is still long between them
            string from = a.SystemId, to = a.Route[0], at = ca >= cb ? to : from;
            string Named(string id) => w.Galaxy?.System(id)?.Name ?? id; string Of(Fleet f) => $"{f.Name} of {w.House(f.OwnerId)?.Name ?? f.OwnerId}";
            foreach (var f in new[] { a, b })
            {
                if (f.SystemId != at) { MapMarks.Step(f, f.SystemId, at, month * 2 + 1); f.SystemId = at; f.Jumps++; }
                f.DestinationId = ""; f.Route.Clear(); f.Waypoints.Clear(); f.Months = 0; f.Eta = 0; f.Voyage = 0; f.From = ""; f.Orders = ""; f.CameMonth = month; f.ArrivedTurn = w.Turn;
            }
            w.Log($"{Of(a)} and {Of(b)} met on the lane between {Named(from)} and {Named(to)} in the {Season(month)}, each bound for where the other had come from. They fought at {Named(at)}.");
            if (w.Protagonist?.HouseId is { } mine && (a.OwnerId == mine || b.OwnerId == mine))
            {
                var (ours, theirs) = a.OwnerId == mine ? (a, b) : (b, a);
                w.Tell("warn", $"{ours.Name} met {Of(theirs)}, {Counted.Hulls(theirs.Strength)}, head on in the lane between {Named(from)} and {Named(to)} in the {Season(month)}. Neither could pass the other. They fight at {Named(at)}.", "military:near", ours.Id);
            }
            w.WorldCounters[InterceptedCounter] = w.Counter(InterceptedCounter) + 1;
        }
    }

    /// <summary>The half-months a fleet on patrol holds each end of its beat before it sails for the other: a season.</summary>
    public const int PatrolHold = 6;

    /// <summary>A fleet's order of what comes after its course, and its patrol, struck out: any new order to sail or hold does this.</summary>
    public static void ClearPlans(Fleet f) { f.Then = ""; f.Patrol = ""; f.PatrolWait = 0; f.Hunts = ""; }

    /// <summary>The order to hunt an enemy's fleet, before its id (<see cref="Fleet.Hunts"/>).</summary>
    public const string Hunt = "hunt:";
    /// <summary>The order to go on from one uncharted star to the next (docs/UNLIT.md), and the readiness a fleet turns for home at.</summary>
    public const string Explore = "explore"; public const int ExploreTurns = 50;
    /// <summary>How far a hunter sees for itself what its house has no word of: the jumps round it.</summary>
    public const int HuntSees = 2;
    /// <summary>A fleet on the hunt, a half-month at a time (docs/MILITARY.md, "The hunt"; the price trend's war gamer, 2026-12-24: "Grey Wake chased:
    /// they slip off each year to the next system ... no battle was fought ... turn wasted"): it sails for where its quarry lies or is bound, turns
    /// after it when it moves, and holds where it has come up with it. It gives up when the quarry is gone, at peace, or out of all knowledge.
    /// True when it has set out from where it lay.</summary>
    private bool HuntOn(World w, Fleet f)
    {
        if (f.Hunts.Length == 0 || f.IsAway || f.Strength <= 0 || w.Galaxy == null) return false;
        string N(string id) => w.Galaxy.System(id)?.Name ?? id; bool ours = f.OwnerId == w.Protagonist?.HouseId;
        void GiveUp(string why)
        {
            f.Hunts = ""; if (!f.Moving) f.Orders = "hold"; string text = $"{f.Name} gave up the hunt{(f.Moving ? "" : " at " + N(f.SystemId))}: {why}.";
            w.Log(text); if (ours) w.Tell("info", text, "military:near", f.Id);
        }
        if (!w.Fleets.TryGetValue(f.Hunts, out var t) || t.Strength <= 0 || t.IsAway) { GiveUp("the fleet it was after is no more"); return false; }
        if (!w.AtWar(t.OwnerId, f.OwnerId)) { GiveUp($"the war with {w.House(t.OwnerId)?.Name ?? t.OwnerId} was over"); return false; }
        if (!f.Moving && !t.Moving && t.SystemId == f.SystemId) { f.Orders = "hold"; return false; }   // come up with it: they fight at the year's end
        string goal = t.Moving && t.DestinationId.Length > 0 ? t.DestinationId : t.SystemId;
        if (f.Moving && f.Waypoints.Count > 0 && f.Waypoints[^1] == goal) return false;   // on its way there by the stops it was given
        if (f.Moving ? f.DestinationId == goal : f.SystemId == goal) { if (!f.Moving) f.Orders = "hold"; return false; }
        if (!Commands.InterceptFleetCommand.Known(w, f.OwnerId, t) && w.Galaxy.Hops(f.SystemId, t.SystemId) is var far && (far < 0 || far > HuntSees))
        {
            if (!f.Moving) GiveUp($"nobody there knew where {t.Name} had gone");
            return false;   // under way, it sails on for the last place it had word of
        }
        if (!f.Moving && Unfuelled(w, f.OwnerId) && Burns(f)) { GiveUp("its tanks were dry"); return false; }
        string was = f.Moving ? f.DestinationId : f.SystemId; bool rested = !f.Moving;
        if (!(rested ? SetCourse(w, f, goal, _rules) : Redirect(w, f, goal, _rules))) { if (rested) GiveUp($"no way lay open to {N(goal)}, where {t.Name} had gone"); return false; }
        f.Waypoints.Clear();
        string turned = $"{f.Name} {(rested ? $"found {t.Name} gone from {N(was)}, and went after it" : $"heard that {t.Name} had moved, and turned after it")}: to {N(goal)}.";
        w.Log(turned); if (ours) w.Tell("info", turned, "military:near", f.Id);
        return rested;
    }
    /// <summary>A fleet on the hunt, in words: "hunting The Grey Wake".</summary>
    public static string HuntSays(World w, Fleet f) => f.Hunts.Length > 0 && w.Fleets.TryGetValue(f.Hunts, out var t) ? "hunting " + t.Name : "";

    private static void EndPatrol(World w, Fleet f, string why)
    {
        f.Patrol = ""; f.PatrolWait = 0;
        w.Log($"{f.Name} gave up its patrol: {why}.");
    }

    /// <summary>The system a fleet's "return home" sails for: its house's seat, or the nearest world of its house.</summary>
    public static string? HomeOf(World w, Fleet f)
    {
        var house = w.House(f.OwnerId); if (house == null || w.Galaxy == null) return null;
        if (w.Holding(house.SeatHoldingId) is { SystemId.Length: > 0 } seat && seat.OwnerId == house.Id) return seat.SystemId;
        return w.HoldingsOf(house.Id).Where(h => h.IsPlanet && h.SystemId.Length > 0).Select(h => (h.SystemId, d: h.SystemId == f.SystemId ? 0 : w.Galaxy.Hops(f.SystemId, h.SystemId)))
            .Where(x => x.d >= 0).OrderBy(x => x.d).ThenBy(x => x.SystemId, StringComparer.Ordinal).Select(x => x.SystemId).FirstOrDefault();
    }

    /// <summary>What a fleet's queued order says, for its card and the Move drawer: "then holds there", "then sails home to Greywater",
    /// "then patrols between Tessaly and Midway, a season at each", "then sails to meet the Cinder Squadron" (round 2, I-06).</summary>
    public static string ThenSays(World w, Fleet f) => ThenSays(w, f.Then, f.Waypoints.Count > 0 ? f.Waypoints[^1] : f.DestinationId.Length > 0 ? f.DestinationId : f.SystemId, f);
    public static string ThenSays(World w, string then, string at, Fleet? f = null)
    {
        string N(string id) => UnlitSystem.Mid(w, id);
        if (then == "hold") return $"then holds {N(at)}";
        if (then == Explore) return "then goes on into the dark, star by star, and turns for home when it is worn";
        if (then == "home") return f != null && HomeOf(w, f) is { } home ? $"then sails home to {N(home)}" : "then sails home";
        if (then.StartsWith("patrol:", StringComparison.Ordinal)) return $"then patrols between {N(at)} and {N(then["patrol:".Length..])}, a season at each";
        if (then.StartsWith(Hunt, StringComparison.Ordinal)) return w.Fleets.TryGetValue(then[Hunt.Length..], out var q) ? $"and hunts {q.Name} on from there if it has gone" : "";
        if (then.StartsWith("intercept:", StringComparison.Ordinal)) return $"then sails to meet {(w.Fleets.TryGetValue(then["intercept:".Length..], out var t) ? t.Name : "the enemy")}";
        return "";
    }
    /// <summary>A fleet on patrol, in words: "on patrol between Tessaly and Midway".</summary>
    public static string PatrolSays(World w, Fleet f) => f.Patrol.Split('|') is { Length: 2 } e ? $"on patrol between {w.Galaxy?.System(e[0])?.Name ?? e[0]} and {w.Galaxy?.System(e[1])?.Name ?? e[1]}" : "";

    /// <summary>A fleet has come to the end of its course: what it was ordered to do then (round 2, I-06), done now. Hold there; sail home;
    /// patrol between here and another system; or sail on to meet an enemy fleet, on its way where it can be caught, or where it lies.</summary>
    private void ThenOn(World w, Fleet f)
    {
        if (f.Moving || f.IsAway || f.Then.Length == 0) return;
        string then = f.Then; f.Then = ""; string here = w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId;
        if (then == Explore)
        {
            UnlitSystem.See(w, f.SystemId); string? next = f.Readiness <= ExploreTurns ? null : UnlitSystem.Next(w, f);
            if (next != null && SetCourse(w, f, next, _rules)) { f.Then = Explore; return; }
            if (HomeOf(w, f) is { } back && back != f.SystemId && SetCourse(w, f, back, _rules, "home")) w.Log($"{f.Name} went no further than {here}, {(next == null && f.Readiness > ExploreTurns ? "with nothing left there to chart" : "with its crews worn")}, and turned for home.");
            return;
        }
        if (then == "hold") { f.Orders = "hold"; w.Log($"{f.Name} came to {here} and held it, as ordered."); return; }
        if (then == "home")
        {
            var home = HomeOf(w, f);
            if (home != null && home != f.SystemId && SetCourse(w, f, home, _rules, "home")) w.Log($"{f.Name} came to {here} and turned for home, {w.Galaxy?.System(home)?.Name ?? home}.");
            return;
        }
        if (then.StartsWith("patrol:", StringComparison.Ordinal))
        {
            string other = then["patrol:".Length..];
            if (other == f.SystemId || w.Galaxy == null || w.Galaxy.Hops(f.SystemId, other) <= 0) { w.Log($"{f.Name} came to {here}: no lane ran on to begin its patrol, and it lay there."); return; }
            f.Patrol = f.SystemId + "|" + other; f.PatrolWait = PatrolHold; f.Orders = "hold";
            w.Log($"{f.Name} came to {here} and began its patrol between {here} and {w.Galaxy.System(other)?.Name ?? other}.");
            return;
        }
        if (then.StartsWith("intercept:", StringComparison.Ordinal))
        {
            string id = then["intercept:".Length..];
            if (!w.Fleets.TryGetValue(id, out var target) || target.IsAway || !w.AtWar(target.OwnerId, f.OwnerId)) { f.Orders = "hold"; w.Log($"{f.Name} came to {here}: the fleet it was to meet was gone, and it held there."); return; }
            if (target.Moving && MeetingWith(w, _rules, f, target) is { } meet)
            {
                if (meet.SystemId == f.SystemId) f.Orders = "hold"; else SetCourse(w, f, meet.SystemId, _rules, "intercept:" + target.Id);
                w.Log($"{f.Name} came to {here} and sailed on to meet {target.Name} at {meet.Name}.");
            }
            else if (!target.Moving && target.SystemId != f.SystemId && SetCourse(w, f, target.SystemId, _rules, "intercept:" + target.Id)) w.Log($"{f.Name} came to {here} and sailed on for {target.Name}, which lay at {w.Galaxy?.System(target.SystemId)?.Name ?? target.SystemId}.");
            else { f.Orders = "hold"; w.Log($"{f.Name} came to {here}: {target.Name} could not be caught from there, and it held."); }
        }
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
