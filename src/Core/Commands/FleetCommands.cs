using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

// Fleet intents (GDD §6 military pillar, §9 Action phase "fleet orders"). Like every intent they are
// cost-gated and flow through the shared bus, so NPC houses move fleets exactly as the player does.

/// <summary>Order a fleet along the lanes to a system. Legal when the actor's house commands the fleet, the
/// target is reachable, and the Treasury pool covers the order. Several jumps a year at the lanes' pace (docs/MILITARY.md, "Several jumps a year"); readiness erodes by the jump.
/// A fleet under way may be given a new course (round 2, I-06): it finishes the jump it is making and sails on from that next stop. The
/// order may say what the fleet does when it comes to the end of the course: hold there, sail home, patrol between there and another
/// system, or sail on to meet a named enemy fleet (<see cref="Fleet.Then"/>).</summary>
public sealed class MoveFleetCommand : ICommand
{
    private readonly string _fleetId, _targetSystemId, _after;
    private readonly FleetRules _rules;
    private readonly IReadOnlyList<string> _then, _with;

    /// <param name="then">The stops after <paramref name="targetSystemId"/> (docs/MILITARY.md, "Orders and waypoints"): on arriving at
    /// each the fleet sails on to the next, if it may.</param>
    /// <param name="after">What it does at the end of the course: "" (nothing more), "hold", "home", "patrol:&lt;system&gt;",
    /// "intercept:&lt;fleet&gt;" or "hunt:&lt;fleet&gt;".</param>
    /// <param name="with">The house's other fleets that sail the same course in the same order: one order, one treasury action, however many
    /// sail (the price trend, 2026-12-24: "three fleets sent are three actions, and that is the whole year").</param>
    public MoveFleetCommand(string actorId, string fleetId, string targetSystemId, FleetRules rules, IReadOnlyList<string>? then = null, string after = "", IReadOnlyList<string>? with = null)
    {
        _with = with?.Where(x => x != fleetId).Distinct().ToList() ?? new List<string>(); ActorId = actorId; _fleetId = fleetId; _targetSystemId = targetSystemId; _rules = rules; _then = then ?? Array.Empty<string>(); _after = after ?? "";
    }

    public string ActorId { get; }
    public string Describe() => $"move {_fleetId} → {_targetSystemId}" + string.Concat(_then.Select(s => " → " + s)) + (_after.Length > 0 ? " then " + _after : "");
    public string Said(World w) => $"send {SenateSystem.AndList(new[] { _fleetId }.Concat(_with).Select(x => w.Fleets.TryGetValue(x, out var g) ? g.Name : x).ToList())} to {UnlitSystem.Mid(w, _targetSystemId)}"
        + (_then.Count == 0 ? "" : ", then " + string.Join(", then ", _then.Select(s => UnlitSystem.Mid(w, s))))
        + (FleetSystem.ThenSays(w, _after, Last, w.Fleets.GetValueOrDefault(_fleetId)) is { Length: > 0 } next ? ", " + next : "");

    /// <summary>The last stop of the course: where its order of what comes after is carried out.</summary>
    private string Last => _then.Count > 0 ? _then[^1] : _targetSystemId;

    /// <summary>The stop that cannot be reached from the one before it, or null when every leg has a lane.</summary>
    private string? BrokenLeg(World w)
    {
        string from = _targetSystemId;
        foreach (var s in _then) { if (s == from || w.Galaxy!.Hops(from, s) <= 0) return s; from = s; }
        return null;
    }

    /// <summary>Why the order of what comes after the course cannot stand, or null.</summary>
    private string? AfterRefusal(World w, Fleet f)
    {
        if (_after.Length == 0 || _after is "hold" or "home") return null;
        if (_after == FleetSystem.Explore) return NationSystem.Wild(w, Last) && UnlitSystem.Of(w) != null ? null : "there is nothing uncharted there to go on into";
        if (_after.StartsWith("patrol:", StringComparison.Ordinal))
        {
            string other = _after["patrol:".Length..];
            if (w.Galaxy!.System(other) == null) return "choose the other end of its patrol";
            if (other == Last || w.Galaxy.Hops(Last, other) <= 0) return $"no lane runs from {w.Galaxy.System(Last)?.Name ?? Last} to {w.Galaxy.System(other)?.Name ?? other} to patrol";
            return null;
        }
        if (_after.StartsWith("intercept:", StringComparison.Ordinal) || _after.StartsWith(FleetSystem.Hunt, StringComparison.Ordinal))
        {
            if (!w.Fleets.TryGetValue(_after[(_after.IndexOf(':') + 1)..], out var t) || !InterceptFleetCommand.Known(w, f.OwnerId, t)) return "no word of where the fleet it is to meet is";
            if (!w.AtWar(t.OwnerId, f.OwnerId)) return $"you are not at war with {w.House(t.OwnerId)?.Name ?? t.OwnerId}";
            return null;
        }
        return "no such order";
    }

    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    /// <summary>Why the order would be refused, for the screens.</summary>
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true || w.Galaxy == null) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.IsAway) return "it is beyond the Reach";
        if (f.Moving && f.Route.Count == 0) return "it is under way on a long voyage that cannot be turned: recall it, or let it come there";
        string from = FleetSystem.PlansFrom(f);
        if (f.Moving && f.DestinationId == _targetSystemId && _then.SequenceEqual(f.Waypoints.Skip(1)) && _after == f.Then) return "it is bound there already";
        if (!f.Moving && f.SystemId == _targetSystemId) return "already there";
        if (FleetSystem.LaidUpRefusal(f) is { } laid) return laid;
        if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;   // a battle is joined: it is fought first (docs/MILITARY.md, "A battle in three rounds")
        if (UnlitSystem.Unknown(w, f.OwnerId) is { } dark && new[] { _targetSystemId }.Concat(_then).FirstOrDefault(s => dark.Contains(s) && !UnlitSystem.Edge(w, s)) != null) return "no chart of yours shows the way: a fleet goes one lane into the dark at a time";
        if (from != _targetSystemId && w.Galaxy.Hops(from, _targetSystemId, Barred(w, f.OwnerId)) <= 0)
            return w.Galaxy.Hops(from, _targetSystemId) > 0 ? "no way through: an enemy's fleet holds a gate on the road, and a gate that is held must be taken first" : f.Moving ? "no lane runs there from the next system on its way" : "no lane runs there from where the fleet lies";
        if (FleetSystem.Unfuelled(w, f.OwnerId) && FleetSystem.Burns(f)) return "the tanks are dry: helium-3 is bought on the Exchange, and no fleet of the house sails without it";   // a free company or the Reach's squadron is fuelled from elsewhere
        if (f.Loyalty < _rules.LoyaltyRefuse) return "the crews will not sail: loyalty " + f.Loyalty;   // (docs/MILITARY.md loyalty)
        if (BrokenLeg(w) is { } broken) return $"no lane runs on to {w.Galaxy.System(broken)?.Name ?? broken} from the stop before it";
        if (AfterRefusal(w, f) is { } after) return after;
        string? spent = ctx.PoolsOf(ActorId).Short(new Dictionary<string, int> { [Pool.Treasury] = _rules.MovePoolCost });
        foreach (var id in _with)
            if (Alone(id).Refusal(ctx) is { } no && no != spent) return $"{(w.Fleets.TryGetValue(id, out var g) ? g.Name : id)} cannot sail with it: {no}";
        return spent;
    }
    private MoveFleetCommand Alone(string fleetId) => new(ActorId, fleetId, _targetSystemId, _rules, _then, _after);

    /// <summary>A chokepoint whose world is held by a house at war with the mover, with that house's fleet sitting there, cannot be
    /// passed through (GDD §19 chokepoints): the route must go round, or there is no route.</summary>
    public static Func<string, bool> Barred(World w, string moverHouse) { var unknown = UnlitSystem.Unknown(w, moverHouse); return sys => unknown?.Contains(sys) == true || Held(w, moverHouse, sys); }   // nor through a star that is on no chart of the house's (docs/UNLIT.md)
    private static bool Held(World w, string moverHouse, string sys) =>
        w.Galaxy != null && w.Galaxy.IsChokepoint(sys) && w.PlanetHolder(sys) is { } holder && holder != moverHouse && w.AtWar(holder, moverHouse)
        && w.Fleets.Values.Any(x => x.OwnerId == holder && !x.Moving && x.SystemId == sys);

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Treasury] = _rules.MovePoolCost });
        Sail(w); foreach (var id in _with) Alone(id).Sail(w);
    }
    private void Sail(World w)
    {
        var f = w.Fleets[_fleetId]; bool under = f.Moving;
        FleetSystem.ClearPlans(f);
        if (under) FleetSystem.Redirect(w, f, _targetSystemId, _rules);   // under way: it finishes the jump it is making and sails on from there (round 2, I-06)
        else FleetSystem.SetCourse(w, f, _targetSystemId, _rules);   // several jumps a year, by the lanes' pace (docs/MILITARY.md, "Several jumps a year")
        f.Errand = ""; bool hunts = _after.StartsWith(FleetSystem.Hunt, StringComparison.Ordinal); f.Then = hunts ? "" : _after; f.Hunts = hunts ? _after[FleetSystem.Hunt.Length..] : "";
        f.Waypoints = _then.Count == 0 ? new() : new List<string> { _targetSystemId }.Concat(_then).ToList();   // the route, the leg now sailed first
        string next = hunts ? FleetSystem.HuntSays(w, f) : FleetSystem.ThenSays(w, f);
        w.Log($"{f.Name} {(under ? "changed course" : "set course")} for {UnlitSystem.Mid(w, _targetSystemId)} ({Counted.Jumps(f.Route.Count)}, {(f.DestinationId == _targetSystemId && FleetSystem.ThereIn(w, f, _rules) is { Length: > 0 } when ? "arriving in " + when : FleetSystem.ArrivalSays(w, f, _rules))})"   // the place named once (round 3)
            + (_then.Count == 0 ? "" : ", then " + string.Join(", then ", _then.Select(s => w.Galaxy.System(s)?.Name ?? s))) + (next.Length > 0 ? ", " + next : "") + ".");
    }
}

public static class FleetNames
{
    /// <summary>The words a new squadron is named by: a name of its own, without the house's, which every screen says beside it (round 1,
    /// D-07: "nobody else's squadron is more than 'House Severin 3rd Squadron of House Severin'").</summary>
    public static readonly string[] Epithets =
    {
        "Vanguard", "Ironside", "Ardent", "Steadfast", "Lantern", "Tempest", "Meridian", "Bulwark", "Halberd", "Sable",
        "Aurora", "Gale", "Cinder", "Granite", "Talon", "Spearhead", "Watchful", "Northern", "Lodestar", "Rampart",
    };
    /// <summary>A name no other fleet of the house has: an epithet and "Squadron" ("Halberd Squadron"), each house starting at its own place
    /// in the list (by a hash of its id, so two houses' first squadrons are not named alike); once the list is spent, "Halberd Squadron II".</summary>
    public static string Squadron(World w, House house)
    {
        bool Taken(string name) => w.Fleets.Values.Any(f => f.OwnerId == house.Id && f.Name == name);
        uint x = 2166136261; foreach (var ch in house.Id) x = (x ^ ch) * 16777619;
        int start = (int)(x % (uint)Epithets.Length);
        for (int lap = 1; ; lap++)
            for (int i = 0; i < Epithets.Length; i++)
            {
                string name = $"{Epithets[(start + i) % Epithets.Length]} Squadron" + (lap > 1 ? " " + Roman(lap) : "");
                if (!Taken(name)) return name;
            }
    }
    /// <summary>A house's name without its "House": "Severin".</summary>
    public static string Surname(House house) => house.Name.StartsWith("House ", StringComparison.Ordinal) ? house.Name[6..] : house.Name.StartsWith("The ", StringComparison.Ordinal) ? house.Name[4..] : house.Name;
    /// <summary>A fleet with its house: "the Lion's Pride of House Vega", or the fleet's name alone where it says the house already
    /// ("the Severin Squadron", not "the Severin Squadron of House Severin").</summary>
    public static string Whose(World w, Fleet f) => Whose(w, f.Name, f.OwnerId);
    public static string Whose(World w, string fleetName, string ownerId)
    {
        var house = w.House(ownerId); if (house == null) return fleetName;
        return (" " + fleetName + " ").Contains(" " + Surname(house) + " ", StringComparison.Ordinal) ? fleetName : $"{fleetName} of {house.Name}";
    }
    private static string Roman(int n) => n switch { 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", _ => n.ToString() };
}

/// <summary>Give a fleet a name of the house's choosing (docs/PLAYTHROUGH.md: two squadrons with one name, and no way to tell them
/// apart). Free. A levy keeps the name of the house that sent it, and an office fleet the Reach's.</summary>
public sealed class RenameFleetCommand : ICommand
{
    private readonly string _fleetId, _name;
    public RenameFleetCommand(string actorId, string fleetId, string name) { ActorId = actorId; _fleetId = fleetId; _name = (name ?? "").Trim(); }
    public string ActorId { get; }
    public string Describe() => $"rename {_fleetId} to {_name}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true || !w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn; if (f.LevyOf.Length > 0) return "a levy keeps the name of the house that sent it"; if (f.Office) return "it is the Reach's fleet, and keeps the Reach's name";
        if (_name.Length < 2 || _name.Length > 40) return "a name of two to forty letters";
        if (_name.Any(ch => char.IsControl(ch) || ch is '<' or '>' or '{' or '}')) return "letters, numbers and plain marks only";
        return w.Fleets.Values.Any(x => x.Id != f.Id && x.OwnerId == f.OwnerId && string.Equals(x.Name, _name, StringComparison.OrdinalIgnoreCase)) ? "another of your fleets has that name" : f.Name == _name ? "it has that name" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var f = ctx.World.Fleets[_fleetId]; ctx.World.Log($"{f.Name} was to be called {_name}."); f.Name = _name; }
}

/// <summary>Call a fleet under way back (docs/PLAYTHROUGH.md 11: "a fleet's order cannot be taken back": one squadron left on a
/// six-year voyage that could not be recalled). An order given this year is simply struck out; a fleet that has sailed some years
/// takes as many to come home. It costs nothing but the time.</summary>
public sealed class RecallFleetCommand : ICommand
{
    private readonly string _fleetId;
    public RecallFleetCommand(string actorId, string fleetId) { ActorId = actorId; _fleetId = fleetId; }
    public string ActorId { get; }
    public string Describe() => $"recall {_fleetId}";
    /// <summary>The years it would take to be home again: what it has sailed. A fleet under way at the pace turns back from the system it
    /// has come to, to where the leg began, and takes as long as that way takes (<see cref="YearsBack(World, Fleet)"/>).</summary>
    public static int YearsBack(Fleet f) => f.Voyage > 0 ? Math.Max(0, f.Voyage - f.Eta) : 0;
    public static int YearsBack(World w, Fleet f)
    {
        if (f.Route.Count == 0) return YearsBack(f);
        if (f.From.Length == 0 || f.From == f.SystemId || w.Galaxy == null) return 0;
        var legs = FleetSystem.Plan(w, FleetRules.Default, new Fleet { OwnerId = f.OwnerId, SystemId = f.SystemId, Readiness = f.Readiness, Supply = f.Supply }, f.From);
        return FleetSystem.YearsOf(legs);
    }
    /// <summary>Has it left where its order found it: then it is called back, else the order is struck out.</summary>
    public static bool HasLeft(Fleet f) => f.Route.Count > 0 ? f.From.Length > 0 && f.From != f.SystemId : YearsBack(f) > 0;
    /// <summary>What calling it back does, for the order's tooltip: "It turns back at Midway for Tessaly, 1 lane, there in the summer of year 9."</summary>
    public static string Says(World w, Fleet f)
    {
        if (!HasLeft(f)) return "The order was given this year: it is struck out and the fleet stays.";
        if (f.Route.Count == 0) { int back = YearsBack(f); return $"It has sailed {Counted.Years(back)}: it takes as long to come back."; }
        string Name(string id) => w.Galaxy?.System(id)?.Name ?? id;
        var legs = w.Galaxy == null ? new List<FleetSystem.Leg>() : FleetSystem.Plan(w, FleetRules.Default, new Fleet { OwnerId = f.OwnerId, SystemId = f.SystemId, Readiness = f.Readiness, Supply = f.Supply }, f.From);
        return legs.Count == 0 ? $"It turns back at {Name(f.SystemId)} for {Name(f.From)}." : $"It turns back at {Name(f.SystemId)} for {Name(f.From)}, {Counted.Lanes(legs.Count)}, there in {legs[^1].When}.";
    }
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.IsAway) return "it is beyond the Reach: recall the expedition";
        if (!f.Moving) return "it is not under way";
        if (f.DestinationId == f.SystemId || f.Orders == "home") return "it is already coming home";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; int back = YearsBack(w, f); string home = w.Galaxy?.System(f.Route.Count > 0 && f.From.Length > 0 ? f.From : f.SystemId)?.Name ?? f.SystemId;
        f.Waypoints.Clear(); FleetSystem.ClearPlans(f);   // the rest of its route goes with the order, and what it was to do after (round 2, I-06)
        if (f.Route.Count > 0)
        {   // under way at the pace: it stands at the last system it came to, and turns back from there
            if (f.From.Length == 0 || f.From == f.SystemId) { f.DestinationId = ""; f.Route.Clear(); f.Months = 0; f.Eta = 0; f.Voyage = 0; f.From = ""; w.Log($"{f.Name}'s orders were struck out before it had left {home}."); return; }
            string from = f.From, at = w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId; f.DestinationId = ""; f.Route.Clear(); f.Months = 0;
            FleetSystem.SetCourse(w, f, from, orders: "home"); w.Log($"{f.Name} was called back to {home} from {at} ({Counted.Years(Math.Max(1, back))} to come about and return)."); return;
        }
        if (back <= 0) { f.DestinationId = ""; f.Eta = 0; f.Voyage = 0; w.Log($"{f.Name}'s orders were struck out before it had left {home}."); }
        else { f.DestinationId = f.SystemId; f.Eta = back; f.Voyage = back; w.Log($"{f.Name} was called back to {home} ({back} year{(back == 1 ? "" : "s")} to come about and return)."); }
    }
}

/// <summary>Lay down ships at one of the actor's holdings (GDD §17 Materials → shipyard → fleet). Spends the
/// house treasury; reinforces the house fleet already in that system or founds one. Office fleets are never
/// raised this way — they come with the post.</summary>
public sealed class RaiseFleetCommand : ICommand
{
    private readonly string _holdingId;
    private readonly FleetRules _rules;
    private readonly ShipClassCatalog _classes;
    private readonly string _classId;
    private readonly TitleCatalog? _titles;
    private readonly int _count;

    /// <summary>Lay down <paramref name="count"/> hulls of <paramref name="classId"/> (null ⇒ the rules' default class) at once: one
    /// order, one price for them all (docs/QOL_PLAYTEST.md, item 20: the shipyard's quantity).</summary>
    public RaiseFleetCommand(string actorId, string holdingId, FleetRules rules, ShipClassCatalog? classes = null, string? classId = null, TitleCatalog? titles = null, int count = 1)
    {
        ActorId = actorId; _holdingId = holdingId; _rules = rules;
        _classes = classes ?? ShipClassCatalog.Empty; _classId = classId ?? rules.DefaultClass; _titles = titles; _count = Math.Max(1, count);
    }

    public string ActorId { get; }
    public string ClassId => _classId;
    public int Count => _count;
    public string Describe() => _count == 1 ? $"raise {_classId} at {_holdingId}" : $"raise {_count} {_classId} at {_holdingId}";

    /// <summary>The price of <paramref name="count"/> hulls of a class.</summary>
    public static Resources PriceOf(ShipClassDef cls, int count)
    {
        var total = new Resources();
        foreach (var r in Resource.All) total.Set(r, cls.Cost.Get(r) * Math.Max(1, count));
        return total;
    }

    /// <summary>How many hulls of a class the house's treasury can pay for now, up to <paramref name="cap"/>.</summary>
    public static int Affordable(Resources treasury, ShipClassDef cls, int cap)
    {
        int n = 0; while (n < cap && treasury.CanAfford(DueNow(cls, n + 1))) n++;
        return n;
    }

    /// <summary>The fleet of the house that new hulls laid down in a system join: its own squadron lying there (not a levy, a hired
    /// company or the Reach's), or null when a new squadron is founded. The shipyard says it before the order (persona playtest, wish 11).
    /// Of several, one in commission before one laid up, then the greatest (the persona playtest, round 5: "new hulls sat as squadrons of
    /// one beside my fleet"); a squadron founded while the fleet was away joins it when it comes back (FleetSystem.GatherNew).</summary>
    public static Fleet? Receiving(World w, string houseId, string systemId) => w.Fleets.Values
        .Where(f => f.OwnerId == houseId && !f.Office && f.LevyOf.Length == 0 && f.Company.Length == 0 && !f.Moving && f.SystemId == systemId)   // new hulls are not laid into a levy or a hired company
        .OrderBy(f => f.LaidUp).ThenByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();

    private ShipClassDef Cls => _classes.Resolve(_classId);

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId);
        if (actor?.Alive != true || w.Galaxy == null) return "no actor";
        var h = w.Holding(_holdingId);
        if (h == null || h.OwnerId != actor.HouseId || h.SystemId == "") return "not your holding";
        var cls = Cls;
        if (_classes.ById(_classId) == null && _classId != _rules.DefaultClass) return $"unknown class {_classId}";
        if (!cls.BuiltAt(h.Specialization)) return "needs " + cls.NeedSays();   // every kind of world that lays it down (round 2, I-08)
        var house = w.House(actor.HouseId);
        if (house == null) return "no house";
        if (cls.MinTitleRank > 0 && (_titles?.RankOf(house.Title) ?? 0) < cls.MinTitleRank) return $"needs the rank of {Progression.Title.StyleOf(Progression.Title.OfRank(cls.MinTitleRank), ctx.World.Era)}";
        if (FleetSystem.UnderGuns(w, h) is { } guns) return guns;   // round 1, J-05: no hull is laid down into a besieged yard
        var price = DueNow(cls, _count);
        return house.Treasury.CanAfford(price) ? null : house.Treasury.Short(price);
    }

    /// <summary>What an order pays as it is laid down: the whole price for a build of a year or less, else the first year's share of it
    /// (docs/MILITARY.md, "The shipyard").</summary>
    public static Resources DueNow(ShipClassDef cls, int count) => FleetSystem.Share(PriceOf(cls, count), FleetSystem.InstalmentsFor(cls.BuildMonths));

    /// <summary>How long a class takes to build and how it is paid, said for the shipyard: "half a year: ready in the summer of year 9, paid
    /// now", "two years: ready in the winter of year 10, paid in 2 yearly shares". A class with no build time joins at once.</summary>
    public static string BuildSays(World w, ShipClassDef cls)
    {
        if (cls.BuildMonths <= 0) return "joins at once";
        int m = cls.BuildMonths, at = m - 1, n = FleetSystem.InstalmentsFor(m);
        string takes = m switch { 3 => "a season", 6 => "half a year", 9 => "three seasons", 12 => "a year", 18 => "a year and a half", 24 => "two years", _ => m % 12 == 0 ? Counted.Years(m / 12) : Counted.Of(m, "month") };
        return $"{takes} to build: ready in the {FleetSystem.Season(at % 12)} of year {w.Turn + at / 12}, " + (n == 1 ? "paid now" : $"paid in {n} yearly shares, the first now");
    }

    /// <summary>Put <paramref name="count"/> hulls of a class into the house's squadron lying in the holding's system, or found one there:
    /// the hulls an order lays down at once, and those the yard has built (<see cref="FleetSystem"/>, the yards' year).</summary>
    public static Fleet Join(World w, House house, Holding h, string classId, int count, string defaultClass)
    {
        var fleet = Receiving(w, house.Id, h.SystemId);
        if (fleet == null)
        {
            int n = w.Counter("fleets_raised") + 1;
            w.WorldCounters["fleets_raised"] = n;
            fleet = new Fleet { Id = $"fleet_{house.Id}_{n}", Name = FleetNames.Squadron(w, house), OwnerId = house.Id, Strength = 0, SystemId = h.SystemId, Readiness = 60 };
            w.Fleets[fleet.Id] = fleet; w.WorldFlags.Add(FleetSystem.NewSquadronFlag + fleet.Id + "@" + h.SystemId);   // to join the house's fleet when it lies here (FleetSystem.GatherNew)
            w.Log($"{house.Name} laid down a squadron at {h.Name}.");
        }
        if (fleet.Ships.Count == 0 && fleet.Strength > 0) fleet.Ships[defaultClass] = fleet.Strength;   // materialise the default composition
        fleet.Ships[classId] = fleet.Ships.GetValueOrDefault(classId) + count;
        fleet.Recount();
        w.WorldCounters["ships_raised"] = w.Counter("ships_raised") + count;
        return fleet;
    }

    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId)!;
        var house = w.House(actor.HouseId)!;
        var h = w.Holding(_holdingId)!;
        var cls = Cls;
        if (cls.BuildMonths > 0)   // to the slips: built through the year's months as it turns, and paid by the year (docs/MILITARY.md, "The shipyard")
        {
            int n = w.Counter(FleetSystem.YardOrdersCounter) + 1; w.WorldCounters[FleetSystem.YardOrdersCounter] = n;
            int shares = FleetSystem.InstalmentsFor(cls.BuildMonths);
            var o = new YardOrder { Id = $"yard_{n}", HouseId = house.Id, HoldingId = h.Id, SystemId = h.SystemId, ClassId = cls.Id, ClassName = cls.Name, Count = _count,
                Months = cls.BuildMonths, Laid = w.Turn, Instalments = shares, Paid = 1, Instalment = FleetSystem.Share(PriceOf(cls, _count), shares) };
            FleetSystem.PayShare(w, house, o);
            w.YardOrders.Add(o);
            string what = _count == 1 ? $"a {cls.Name.ToLowerInvariant()}" : Counted.Of(_count, cls.Name.ToLowerInvariant());
            w.Log($"{house.Name} laid down {what} at {h.Name}: ready in {FleetSystem.ReadyWhen(w, o)}.");
            return;
        }
        for (int i = 0; i < _count; i++)   // hull by hull, so that the shipwright's saving is the same for three hulls at once as for three orders
        {
            house.Treasury.Spend(cls.Cost);
            // the house's own shipwright: some of what the hull was to cost in materials is not needed after all (docs/COURT.md)
            house.Treasury.Materials += cls.Cost.Materials * CourtSystem.ShipwrightPct(w, house.Id) / 100;
            house.Treasury.ClampNonCredit();
        }

        var fleet = Join(w, house, h, cls.Id, _count, _rules.DefaultClass);
        w.Log(_count == 1 ? $"{fleet.Name} took on {Counted.A(cls.Name.ToLowerInvariant())} at {h.Name} ({Counted.Hulls(fleet.Strength)})."
            : $"{fleet.Name} took on {Counted.Of(_count, cls.Name.ToLowerInvariant())} at {h.Name} ({Counted.Hulls(fleet.Strength)}).");
    }
}

/// <summary>Give a fleet an admiral (GDD §6 "the admiral's skill"). The character must be a living member of the
/// owning house, present in or bound for the fleet's system is NOT required (command is a commission); one
/// command per character. Costs 1 Agent.</summary>
public sealed class AssignAdmiralCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = 1 };
    private readonly string _fleetId, _characterId;
    public AssignAdmiralCommand(string actorId, string fleetId, string characterId) { ActorId = actorId; _fleetId = fleetId; _characterId = characterId; }
    public string ActorId { get; }
    public string Describe() => $"appoint {_characterId} to {_fleetId}";
    public string Said(World w) => $"give {w.Char(_characterId)?.Name ?? "someone"} the command of {(w.Fleets.TryGetValue(_fleetId, out var f) ? f.Name : "a fleet")}";

    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId); var c = w.Char(_characterId);
        return Refusal(ctx) == null;
    }
    /// <summary>One of another house who already commands a fleet of the house by service (docs/MILITARY.md, "A command by service"): the owner may
    /// shift their flag to another of its fleets, and the service goes with them.</summary>
    private static ServiceCommand? Serving(World w, Character c, string houseId) => ServiceSystem.Held(w, c) is { } s && s.OwnerId == houseId ? s : null;
    /// <summary>Why the appointment would be refused, said singly.</summary>
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var c = w.Char(_characterId);
        if (actor?.Alive != true || c?.Alive != true) return "no one to appoint";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not of your house";
        if (c.HouseId != actor.HouseId && Serving(w, c, actor.HouseId) == null) return $"{c.Name} is not of your house: one of another house commands a fleet of yours only by service, as a legate or an officer lent";
        if (f.AdmiralId == _characterId) return "already commands it"; if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn; if (f.LevyOf.Length > 0) return "a levy keeps the officer its own house gave it";
        if (c.HouseId != actor.HouseId && (f.Office || !ServiceSystem.Serviceable(f))) return $"{c.Name} serves by service, and may be given only a fleet of the house's own that is in commission";
        if (Praetoria.Core.Systems.ChargeSystem.NoCommandSays(w, c, c.Id == ActorId) is { } away) return away;   // in exile, or a court's order, said before a year at home
        if (TriumphSystem.HomeRefusal(w, c) is { } home) return home;   // home for a triumph (docs/CAESAR.md), not the Senate's order
        if (Praetoria.Core.Systems.CaesarSystem.Barred(w, c)) return "the Senate had them lay a command down";
        return ctx.PoolsOf(ActorId).Short(CostMap);
    }

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var f = w.Fleets[_fleetId]; var c = w.Char(_characterId)!;
        if (ServiceSystem.Of(w, f) is { } displaced && displaced.CommanderId != c.Id) ServiceSystem.End(w, displaced, $"relieved by {w.Char(ActorId)?.Name}, who gave the command to {c.Name}");
        var serving = c.HouseId != w.Char(ActorId)!.HouseId ? Serving(w, c, w.Char(ActorId)!.HouseId) : null;
        if (serving == null) ServiceSystem.Leave(w, c, $"{c.Name} was given the command of {f.Name}, of {w.House(f.OwnerId)?.Name ?? f.OwnerId}");   // one of the house who commanded another's fleet by service lays it down first
        // one command to a person: whoever had another shifts their flag, and the fleet they leave has no admiral until one is named
        var left = w.Fleets.Values.FirstOrDefault(x => x.Id != _fleetId && x.AdmiralId == _characterId);
        if (left != null) left.AdmiralId = "";
        if (serving != null) { serving.FleetId = f.Id; serving.FleetName = f.Name; }   // a commander by service shifts their flag between the owner's fleets, and the service goes with them
        // nobody is admiral and captain at once: a captain given a flag leaves the captaincy, of this fleet or another
        var ship = w.Fleets.Values.Where(x => x.CaptainId == c.Id).OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
        foreach (var x in w.Fleets.Values.Where(x => x.CaptainId == c.Id)) x.CaptainId = "";
        f.AdmiralId = c.Id; AmbitionSystem.Given(c, f);   // one who had asked for it has it (C16)
        FleetSystem.RefreshAdmiralFlags(w);
        w.Log(left != null ? $"{c.Name} shifted {(c.Sex == "female" ? "her" : "his")} flag from {left.Name} to {f.Name}; {left.Name} was without an admiral." : $"{c.Name} took command of {f.Name}.");
        if (ship != null) w.Log($"{c.Name} was captain of {ship.Name}, which was without a captain now.");
    }
}

/// <summary>Take the flag from a fleet's admiral, so its captain commands it (round 2, I-11: "No admiral: its captain commands" as a choice
/// in the admiral picker). Free: nothing is spent to lay a command down. One who commanded by service ends the service. The admiral is free
/// for another command, or to stand for an office at home.</summary>
public sealed class RelieveAdmiralCommand : ICommand
{
    private readonly string _fleetId;
    public RelieveAdmiralCommand(string actorId, string fleetId) { ActorId = actorId; _fleetId = fleetId; }
    public string ActorId { get; }
    public string Describe() => $"relieve the admiral of {_fleetId}";
    public string Said(World w) => $"relieve the admiral of {(w.Fleets.TryGetValue(_fleetId, out var f) ? f.Name : _fleetId)}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn;
        if (f.LevyOf.Length > 0) return "a levy keeps the officer its own house gave it";
        if (f.AdmiralId.Length == 0) return "it has no admiral";
        if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; var admiral = w.Char(f.AdmiralId);
        if (ServiceSystem.Of(w, f) is { } served) ServiceSystem.End(w, served, $"relieved by {w.Char(ActorId)?.Name}");
        f.AdmiralId = "";
        FleetSystem.RefreshAdmiralFlags(w);
        var captain = w.Char(f.CaptainId) is { Alive: true } c ? c : null;
        w.Log($"{admiral?.Name ?? "The admiral"} laid down the command of {f.Name}. " + (captain != null ? $"Its captain, {captain.Name}, commanded it." : "It had no captain, and fought without a commander."));
    }
}

/// <summary>Give a fleet a flag captain under its admiral (docs/MILITARY.md, "Commanding a navy"; docs/PLAYTHROUGH.md, Hard: "captains
/// to appoint from the service"). The captain is a living, grown member of the house in the naval service, a Lieutenant or above
/// (<see cref="FleetSystem.CaptainRefusal"/>); nobody is admiral and captain at once, nor captain of two fleets, so a captain named
/// to a second fleet leaves the first. The captain keeps the crews to their work (readiness), adds a little by gunnery while the
/// admiral commands, and commands when the fleet has no admiral or its admiral is dead or wounded. Costs 1 Agent.</summary>
public sealed class AppointCaptainCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = 1 };
    private readonly string _fleetId, _characterId;
    public AppointCaptainCommand(string actorId, string fleetId, string characterId) { ActorId = actorId; _fleetId = fleetId; _characterId = characterId; }
    public string ActorId { get; }
    public string Describe() => $"make {_characterId} captain of {_fleetId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f)) return "not your fleet";
        // a legate's own house may give the fleet they command a captain of its own (docs/MILITARY.md, "A command by service")
        bool served = f.OwnerId != actor.HouseId && ServiceSystem.CommandedBy(w, f, actor.HouseId);
        if (f.OwnerId != actor.HouseId && !served) return "not your fleet";
        if (served && w.Char(_characterId) is { } who && who.HouseId != actor.HouseId) return $"{who.Name} is not of your house: the captain you give a fleet commanded by one of yours is one of yours";
        return FleetSystem.CaptainRefusal(w, f, w.Char(_characterId)) ?? ctx.PoolsOf(ActorId).Short(CostMap);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; ctx.PoolsOf(ActorId).Spend(CostMap);
        var f = w.Fleets[_fleetId]; var c = w.Char(_characterId)!;
        var left = w.Fleets.Values.Where(x => x.Id != _fleetId && x.CaptainId == c.Id).OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
        foreach (var x in w.Fleets.Values.Where(x => x.CaptainId == c.Id)) x.CaptainId = "";
        var was = FleetSystem.CaptainOf(w, f);
        f.CaptainId = c.Id;
        LifeSystem.Note(w, c, "post", $"Made captain of {f.Name}.");
        w.Log($"{c.Name} was made captain of {f.Name}" + (left != null ? $", and left {left.Name} without one" : "") + (was != null ? $"; {was.Name} gave up the post" : "") + ".");
    }
}

/// <summary>Take a fleet's captain off it (docs/MILITARY.md, "Commanding a navy"). Free: the post is simply empty until another is named.</summary>
public sealed class RelieveCaptainCommand : ICommand
{
    private readonly string _fleetId;
    public RelieveCaptainCommand(string actorId, string fleetId) { ActorId = actorId; _fleetId = fleetId; }
    public string ActorId { get; }
    public string Describe() => $"relieve the captain of {_fleetId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn; if (f.LevyOf.Length > 0) return "a levy keeps the officers its own house gave it";
        return FleetSystem.CaptainOf(w, f) == null ? "it has no captain" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; var c = FleetSystem.CaptainOf(w, f)!;
        f.CaptainId = "";
        w.Log($"{c.Name} was relieved as captain of {f.Name}" + (FleetSystem.AdmiralOf(w, f) == null ? ", which had now neither admiral nor captain." : "."));
    }
}

/// <summary>Ask another house to take its fleet out of your space (docs/PLAYTHROUGH.md, War and peace: "a way to ask them to go").
/// One influence. Its head obliges when they think no worse of you than <see cref="FleetSystem.ObligesAt"/>, or when you have at
/// least as many hulls there as they: otherwise the answer is no, and the refusal says which. The fleet goes home, and its house
/// does not send one to stand over you again for <see cref="FleetSystem.AskedOffYears"/> years.</summary>
public sealed class AskFleetToLeaveCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = 1 };
    private readonly string _fleetId;
    public AskFleetToLeaveCommand(string actorId, string fleetId) { ActorId = actorId; _fleetId = fleetId; }
    public string ActorId { get; }
    public string Describe() => $"ask {_fleetId} to leave";
    private static string? Home(World w, Fleet f) => w.Holdings.Values.Where(h => h.OwnerId == f.OwnerId && h.SystemId.Length > 0 && h.SystemId != f.SystemId)
        .Select(h => (s: h.SystemId, hops: w.Galaxy!.Hops(f.SystemId, h.SystemId))).Where(x => x.hops > 0).OrderBy(x => x.hops).ThenBy(x => x.s, StringComparer.Ordinal).Select(x => x.s).FirstOrDefault();
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true || w.Galaxy == null) return "no one to ask";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId == actor.HouseId) return "not another house's fleet";
        if (f.Moving || f.IsAway) return "it is under way";
        if (FleetSystem.TerritoryOwner(w, f.SystemId) != actor.HouseId) return "this is not your space: you have no standing to ask";
        if (f.OwnerId == PirateSystem.HouseId) return "raiders are not asked: they are driven off";
        if (w.AtWar(actor.HouseId, f.OwnerId)) return "you are at war with it: it is driven off, or peace is made";
        string them = w.House(f.OwnerId)?.Name ?? f.OwnerId;
        if (f.Office) return $"it is the Reach's squadron, not {them}'s own: the Senate's commission sends it where it goes";
        if (Home(w, f) == null) return $"{them} has no port of its own for it to go to";
        var head = w.House(f.OwnerId) is { } h ? Economy.HeadOf(w, h) : null;
        int regard = head != null ? w.GetRelationship(head.Id, ActorId)?.Disposition ?? 0 : 0, mine = (int)w.Fleets.Values.Where(x => x.OwnerId == actor.HouseId && !x.Moving && x.SystemId == f.SystemId).Sum(x => (double)x.Strength), theirs = w.Fleets.Values.Where(x => x.OwnerId == f.OwnerId && !x.Moving && x.SystemId == f.SystemId).Sum(x => x.Strength);
        if (regard < FleetSystem.ObligesAt && mine < theirs)
            return $"{them} would refuse: {head?.Name ?? "its head"} thinks too ill of you to oblige (regard {Counted.Figure(regard)}; {Counted.Figure(FleetSystem.ObligesAt)} or better would do), and you have {(mine == 0 ? "no hull" : Counted.Hulls(mine))} here to its {theirs} (as many as it has would do)";
        return ctx.PoolsOf(ActorId).Short(CostMap);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var f = w.Fleets[_fleetId]; ctx.PoolsOf(ActorId).Spend(CostMap);
        string home = Home(w, f)!; string them = w.House(f.OwnerId)?.Name ?? f.OwnerId, where = w.Galaxy!.System(f.SystemId)?.Name ?? f.SystemId, to = w.Galaxy.System(home)?.Name ?? home;
        foreach (var x in w.Fleets.Values.Where(x => x.OwnerId == f.OwnerId && !x.Moving && !x.Office && x.SystemId == f.SystemId).ToList())
        { FleetSystem.SetCourse(w, x, home); x.Errand = "home, asked out of " + (w.House(actor.HouseId)?.Name ?? actor.HouseId) + "'s space"; }
        w.WorldCounters[FleetSystem.AskedOffKey(f.OwnerId, actor.HouseId)] = w.Turn + FleetSystem.AskedOffYears;
        w.Log($"{actor.Name} asked {them} to take its fleet out of {where}, and it went: it sailed for {to}.");
        w.Tell("good", $"{them} takes its fleet out of {where} as you asked. It sails for {to}, and {them} will not send one to stand over you for {FleetSystem.AskedOffYears} years.", "galaxy:" + f.SystemId, f.OwnerId);
    }
}

/// <summary>Hire a fleet out to a house that is at war, as a company of mercenaries (<see cref="MercenarySystem"/>). It costs
/// nothing to do; what it costs is the house's name.</summary>
public sealed class HireOutFleetCommand : ICommand
{
    private readonly string _fleetId, _employerId;
    public HireOutFleetCommand(string actorId, string fleetId, string employerId) { ActorId = actorId; _fleetId = fleetId; _employerId = employerId; }
    public string ActorId { get; }
    public string Describe() => $"hire {_fleetId} out to {_employerId}";
    public string? Refusal(CommandContext ctx) => ctx.World.Fleets.TryGetValue(_fleetId, out var lf) && (FleetSystem.LaidUpRefusal(lf) ?? FleetSystem.InBattleRefusal(ctx.World, lf)) is { } laid ? laid : MercenarySystem.Refusal(ctx.World, ctx.World.Char(ActorId), _fleetId, _employerId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; MercenarySystem.Hire(w, w.Char(ActorId)!, w.Fleets[_fleetId], w.House(_employerId)!); }
}

/// <summary>Call a company back from hire before its term: the contract is broken, and the employer remembers it.</summary>
public sealed class RecallHiredFleetCommand : ICommand
{
    private readonly string _fleetId;
    public RecallHiredFleetCommand(string actorId, string fleetId) { ActorId = actorId; _fleetId = fleetId; }
    public string ActorId { get; }
    public string Describe() => $"call {_fleetId} back from hire";
    public string? Refusal(CommandContext ctx) => MercenarySystem.RecallRefusal(ctx.World, ctx.World.Char(ActorId), _fleetId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; MercenarySystem.Recall(w, w.Char(ActorId)!, w.Fleets[_fleetId]); }
}

/// <summary>Keep a fleet at drill, or end it (the owner, 2026-11-21: a smaller force that is better trained). Each year it lies at a
/// world of the house's own it takes manpower by its hulls and gains a step of veterancy, as far as <see cref="FleetRules.DrillCap"/>.
/// Setting it costs nothing; a year it cannot drill, it does not, and the house is told why.</summary>
public sealed class DrillFleetCommand : ICommand
{
    private readonly string _fleetId; private readonly bool _on; private readonly FleetSystem _fleets;
    public DrillFleetCommand(string actorId, string fleetId, bool on, FleetSystem fleets) { ActorId = actorId; _fleetId = fleetId; _on = on; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"{(_on ? "drill" : "end the drill of")} {_fleetId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Office) return "it is the Reach's squadron: the Reach sees to its training"; if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn; if (f.LevyOf.Length > 0) return "a levy is drilled by its own house";
        if (_on && FleetSystem.LaidUpRefusal(f) is { } laid) return laid;
        if (f.Drilling == _on) return _on ? "it is at drill" : "it is not at drill";
        return _on && f.Veterancy >= _fleets.Rules.DrillCap ? $"it is as well drilled as drill makes a fleet (veterancy {f.Veterancy}): the rest is learnt in battle" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; var f = w.Fleets[_fleetId]; f.Drilling = _on; w.Log(_on ? $"{f.Name} was put to drill." : $"{f.Name}'s drill was ended."); }
}

/// <summary>Hulls taken out of a fleet, the lightest first (the cheapest to build), as a guard left behind or a squadron paid off would be.</summary>
public static class FleetHulls
{
    public static List<(ShipClassDef cls, int n)> Lightest(Fleet f, int hulls, ShipClassCatalog classes, FleetRules rules)
    {
        var have = f.Ships.Count > 0 ? f.Ships.Where(kv => kv.Value > 0).Select(kv => (cls: classes.Resolve(kv.Key), n: kv.Value)).ToList() : new() { (classes.Resolve(rules.DefaultClass), f.Strength) };
        var took = new List<(ShipClassDef, int)>();
        foreach (var (cls, n) in have.OrderBy(x => x.cls.Cost.Materials + x.cls.Cost.Credits).ThenBy(x => x.cls.Attack + x.cls.Defense).ThenBy(x => x.cls.Id, StringComparer.Ordinal))
        { if (hulls <= 0) break; int t = Math.Min(n, hulls); took.Add((cls, t)); hulls -= t; }
        return took;
    }
    public static string Say(List<(ShipClassDef cls, int n)> hulls) => string.Join(", ", hulls.Select(x => $"{x.n} {x.cls.Name.ToLowerInvariant()}{(x.n == 1 ? "" : "s")}"));
    /// <summary>Strike them from the fleet's composition.</summary>
    public static void Take(Fleet f, List<(ShipClassDef cls, int n)> hulls, FleetRules rules)
    {
        if (f.Ships.Count == 0 && f.Strength > 0) f.Ships[rules.DefaultClass] = f.Strength;
        foreach (var (cls, n) in hulls) { string key = f.Ships.ContainsKey(cls.Id) ? cls.Id : rules.DefaultClass; int left = f.Ships.GetValueOrDefault(key) - n; if (left > 0) f.Ships[key] = left; else f.Ships.Remove(key); }
        if (f.Ships.Count == 0) f.Strength = 0; else f.Recount();
    }
}

/// <summary>Detach hulls from a fleet where it lies, as a squadron of their own: a guard left over a world while the rest sails on
/// (docs/PLAYTHROUGH.md, War and peace: "detach hulls to leave a guard"). The lightest hulls go, or hulls of the class named
/// (<c>classId</c>). The admiral stays with the fleet; the detachment has none until one is named, unless the fleet's captain is
/// sent with it (<c>withCaptain</c>): then the captain commands the new squadron as its admiral, and the fleet is without a
/// captain (docs/MILITARY.md, "Commanding a navy"). It costs nothing.</summary>
public sealed class DetachHullsCommand : ICommand
{
    private readonly string _fleetId; private readonly int _hulls; private readonly FleetRules _rules; private readonly ShipClassCatalog _classes;
    private readonly string? _classId; private readonly bool _withCaptain;
    public DetachHullsCommand(string actorId, string fleetId, int hulls, FleetRules rules, ShipClassCatalog? classes = null, string? classId = null, bool withCaptain = false)
    { ActorId = actorId; _fleetId = fleetId; _hulls = hulls; _rules = rules; _classes = classes ?? ShipClassCatalog.Empty; _classId = string.IsNullOrEmpty(classId) ? null : classId; _withCaptain = withCaptain; }
    public string ActorId { get; }
    public string Describe() => $"detach {Counted.Hulls(_hulls)}{(_classId != null ? " (" + _classId + ")" : "")} from {_fleetId}{(_withCaptain ? " under its captain" : "")}";
    public List<(ShipClassDef cls, int n)> Which(World w) => !w.Fleets.TryGetValue(_fleetId, out var f) ? new()
        : _classId != null ? new() { (_classes.Resolve(_classId), Math.Min(_hulls, f.Of(_classId, _rules.DefaultClass))) } : FleetHulls.Lightest(f, _hulls, _classes, _rules);
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn; if (f.LevyOf.Length > 0) return "a levy sails under its own house's officers and goes home whole";
        if (f.IsAway) return "it is beyond the Reach"; if (f.Moving) return "it is under way: hulls are detached where a fleet lies";
        if (FleetSystem.LaidUpRefusal(f) is { } laid) return laid;
        if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;
        if (f.Strength < 2) return "it is one hull: there is nothing to detach";
        if (_hulls < 1 || _hulls >= f.Strength) return $"a detachment is at least one hull and leaves at least one: {f.Name} has {f.Strength}";
        if (_classId != null)
        {
            int have = f.Of(_classId, _rules.DefaultClass); string name = _classes.Resolve(_classId).Name.ToLowerInvariant();
            if (have <= 0) return $"{f.Name} has no {name}";
            if (_hulls > have) return $"{f.Name} has {Counted.Of(have, name)}, not {_hulls}";
        }
        if (_withCaptain && FleetSystem.CaptainOf(w, f) == null) return "it has no captain to send with them";
        // a captain of another house came aboard with a commander by service, and serves with them: they are not given a squadron of yours
        if (_withCaptain && FleetSystem.CaptainOf(w, f) is { } other && other.HouseId != f.OwnerId)
            return $"{other.Name}, the captain, is of {w.House(other.HouseId)?.Name ?? other.HouseId} and serves with the commander of that house: a detachment goes under a captain of your own house, or under none";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; var house = w.House(f.OwnerId)!; var took = Which(w);
        FleetHulls.Take(f, took, _rules);
        int n = w.Counter("fleets_raised") + 1; w.WorldCounters["fleets_raised"] = n;
        var d = new Fleet { Id = $"fleet_{house.Id}_{n}", Name = FleetNames.Squadron(w, house), OwnerId = f.OwnerId, SystemId = f.SystemId, HomeSystemId = f.HomeSystemId, Office = f.Office,
            Readiness = f.Readiness, Veterancy = f.Veterancy, Supply = f.Supply, Loyalty = f.Loyalty, Stance = f.Stance, Loadout = f.Loadout, ArrivedTurn = f.ArrivedTurn, Strength = 0 };
        foreach (var (cls, k) in took) d.Ships[cls.Id] = d.Ships.GetValueOrDefault(cls.Id) + k;
        d.Recount(); w.Fleets[d.Id] = d;
        var captain = _withCaptain ? FleetSystem.CaptainOf(w, f) : null;
        if (captain != null)
        {
            // the captain goes with the squadron as its commander: an admiral's place, so the captaincy of the fleet is empty
            f.CaptainId = ""; d.AdmiralId = captain.Id; FleetSystem.RefreshAdmiralFlags(w);
            LifeSystem.Note(w, captain, "post", $"Given the command of {Counted.Mid(d.Name)}, detached from {f.Name}.");
        }
        w.Log($"{FleetHulls.Say(took)} of {f.Name} {(took.Sum(x => x.n) == 1 ? "was" : "were")} detached at {w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId} as {Counted.Mid(d.Name)}{(captain != null ? $", under {captain.Name}, who was the fleet's captain" : "")}; {f.Name} kept {Counted.Hulls(f.Strength)}.");
    }
}

/// <summary>Pay hulls off: break them up at a world or station of the house's own, to cut what the fleet costs each year
/// (docs/PLAYTHROUGH.md, War and peace: "lay up or pay off hulls to cut the cost"). The lightest go first. A part of what they cost
/// to build comes back as materials (<see cref="ScrapPct"/>). An office fleet is the Reach's and is not broken up by its commander.</summary>
/// <summary>Lay a fleet up, or put it back in commission (docs/MILITARY.md, "Laid up"). Laid up at a world or station of the house, its
/// hulls are kept and its crews paid off: it costs <see cref="FleetRules.LaidUpUpkeepPct"/> of a hundred of its keep, burns no fuel,
/// has no readiness, takes no order that needs crews, and is not counted in the house's strength. Put back in commission it starts
/// with no readiness and gains it by the year, as any fleet at anchor does. One treasury action either way. Nothing is broken up.</summary>
public sealed class LayUpFleetCommand : ICommand
{
    private readonly string _fleetId; private readonly bool _on; private readonly FleetSystem _fleets;
    public LayUpFleetCommand(string actorId, string fleetId, bool on, FleetSystem fleets) { ActorId = actorId; _fleetId = fleetId; _on = on; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => _on ? $"lay up {_fleetId}" : $"put {_fleetId} back in commission";
    private Dictionary<string, int> Cost => new() { [Pool.Treasury] = _fleets.Rules.MovePoolCost };
    /// <summary>What it costs a year as it is, and what it would cost laid up.</summary>
    public (Resources now, Resources laidUp) Keep(World w)
    {
        if (!w.Fleets.TryGetValue(_fleetId, out var f)) return (new Resources(), new Resources());
        bool was = f.LaidUp; f.LaidUp = false; var now = _fleets.Upkeep(f); f.LaidUp = true; var laid = _fleets.Upkeep(f); f.LaidUp = was;
        return (now, laid);
    }
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Office) return "it is held by office and is the Reach's: it is not yours to lay up";
        if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn; if (f.LevyOf.Length > 0) return "a levy is its own house's: send it home instead";
        if (f.LaidUp == _on) return _on ? "it is laid up already" : "it is in commission";
        if (_on)
        {
            if (f.IsAway) return "it is beyond the Reach"; if (f.Moving) return "it is under way: a fleet is laid up in port";
            if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;
            if (!w.Holdings.Values.Any(h => h.OwnerId == actor.HouseId && h.SystemId == f.SystemId)) return $"only at a world or station of your own: {w.Galaxy?.System(f.SystemId)?.Name ?? "this system"} is not";
        }
        return ctx.PoolsOf(ActorId).Short(Cost);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; ctx.PoolsOf(ActorId).Spend(Cost);
        string where = w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId;
        int was = f.Readiness;
        if (_on) { f.LaidUp = true; f.Readiness = 0; f.Drilling = false; ReadinessBook.Note(w, f, ReadinessBook.LaidUp, was); w.Log($"{f.Name} was laid up at {where}: its crews were paid off and its {Counted.Hulls(f.Strength)} kept, at {_fleets.Rules.LaidUpUpkeepPct} in a hundred of their keep."); }
        else { f.LaidUp = false; f.Readiness = 0; ReadinessBook.Note(w, f, ReadinessBook.Commission, was); w.Log($"{f.Name} was put back in commission at {where}. Its crews were new to it: it had no readiness, and gained {_fleets.Rules.ReadinessRecovery} a year at anchor."); }
    }
}

public sealed class PayOffHullsCommand : ICommand
{
    public const int ScrapPct = 25;
    private readonly string _fleetId; private readonly int _hulls; private readonly FleetRules _rules; private readonly ShipClassCatalog _classes;
    public PayOffHullsCommand(string actorId, string fleetId, int hulls, FleetRules rules, ShipClassCatalog? classes = null) { ActorId = actorId; _fleetId = fleetId; _hulls = hulls; _rules = rules; _classes = classes ?? ShipClassCatalog.Empty; }
    public string ActorId { get; }
    public string Describe() => $"pay off {Counted.Hulls(_hulls)} of {_fleetId}";
    public List<(ShipClassDef cls, int n)> Which(World w) => w.Fleets.TryGetValue(_fleetId, out var f) ? FleetHulls.Lightest(f, _hulls, _classes, _rules) : new();
    /// <summary>The materials the breakers give back for them.</summary>
    public int Scrap(World w) => Which(w).Sum(x => x.cls.Cost.Materials * x.n) * ScrapPct / 100;
    /// <summary>What they cost each year, which is what is saved.</summary>
    public Resources Saved(World w) { var r = new Resources(); foreach (var (cls, n) in Which(w)) foreach (var k in Resource.All) r.Add(k, cls.Upkeep.Get(k) * n); return r; }
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Office) return "it is held by office and is the Reach's: it is not yours to break up";
        if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn; if (f.LevyOf.Length > 0) return "a levy is its own house's: send it home instead";
        if (f.IsAway) return "it is beyond the Reach"; if (f.Moving) return "it is under way: hulls are paid off in port";
        if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;
        if (!w.Holdings.Values.Any(h => h.OwnerId == actor.HouseId && h.SystemId == f.SystemId)) return $"only at a world or station of your own: {w.Galaxy?.System(f.SystemId)?.Name ?? "this system"} is not";
        return _hulls >= 1 && _hulls <= f.Strength ? null : $"{f.Name} has {Counted.Hulls(f.Strength)}";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; var house = w.House(f.OwnerId)!; var took = Which(w); int scrap = Scrap(w);
        FleetHulls.Take(f, took, _rules); house.Treasury.Add(Resource.Materials, scrap);
        string where = w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId;
        if (f.Strength <= 0) { w.Fleets.Remove(f.Id); w.Intel.Remove(f.Id); FleetSystem.RefreshAdmiralFlags(w); w.Log($"{f.Name} was paid off at {where} ({FleetHulls.Say(took)}); the breakers gave back {scrap} materials."); }
        else w.Log($"{FleetHulls.Say(took)} of {f.Name} {(took.Sum(x => x.n) == 1 ? "was" : "were")} paid off at {where}; the breakers give back {scrap} materials, and {f.Name} kept {Counted.Hulls(f.Strength)}.");
    }
}

/// <summary>Refit a fleet (GDD §6 readiness; docs/MILITARY.md, "A refit away from home"): at any world, claim, station or captured yard of
/// the house's own, materials by the hull bring it to full readiness; anywhere else, a fleet with a supply ship aboard refits in the field,
/// to <see cref="FieldReadiness"/>, at a materials more a hull. A free company in the house's pay is refitted as the house's own fleets are.
/// Not under way, laid up or in a battle joined.</summary>
public sealed class RefitFleetCommand : ICommand
{
    public const int MaterialsPerHull = 2, FieldMaterialsPerHull = 3, FieldReadiness = 80;
    private readonly string _fleetId;
    public RefitFleetCommand(string actorId, string fleetId) { ActorId = actorId; _fleetId = fleetId; }
    public string ActorId { get; }
    public string Describe() => $"refit {_fleetId}";

    /// <summary>Whether the fleet lies at a holding of its house's own (a port), and so refits to full.</summary>
    public static bool InPort(World w, Fleet f) => w.Holdings.Values.Any(h => h.OwnerId == f.OwnerId && h.SystemId == f.SystemId);
    /// <summary>The readiness a refit where it lies brings it to, and what it costs in materials; (0, 0) when it may not refit there.</summary>
    public static (int To, int Materials) Terms(World w, Fleet f) =>
        InPort(w, f) ? (100, MaterialsPerHull * f.Strength) : FleetSystem.Tender(f) ? (FieldReadiness, FieldMaterialsPerHull * f.Strength) : (0, 0);

    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    /// <summary>Why a refit would be refused: the one thing that is in the way (docs/PLAYTHROUGH.md, "Refusals that say the wrong thing").</summary>
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true || !w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Moving) return "it is under way: a fleet is refitted where it lies"; if (f.IsAway) return "it is beyond the Reach"; if (FleetSystem.LaidUpRefusal(f) is { } laid) return laid;
        if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;
        var (to, need) = Terms(w, f);
        if (to == 0) return $"only at a world, claim or station of your own, or with a supply ship aboard: {w.Galaxy?.System(f.SystemId)?.Name ?? "this system"} is none of yours, and it has none";
        if (f.Readiness >= to) return to == 100 ? "already at full readiness" : $"a refit in the field brings a fleet to {FieldReadiness}, and it is at {f.Readiness}: bring it to a port of yours for more";
        int have = w.House(actor.HouseId)?.Treasury.Materials ?? 0;
        return have >= need ? null : $"{need - have} materials short (it takes {need}, the house has {have})";
    }
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; var house = w.House(w.Char(ActorId)!.HouseId)!; var (to, need) = Terms(w, f);
        house.Treasury.Materials -= need;
        int was = f.Readiness; f.Readiness = Math.Max(f.Readiness, to); ReadinessBook.Note(w, f, ReadinessBook.Refit, was);
        w.Log(to == 100 ? $"{f.Name} was refitted at {w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId}." : $"{f.Name} was refitted in the field at {w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId} from its supply ship, to readiness {to}.");
    }
}

/// <summary>Fold one fleet into another in the same system (same house). The receiving fleet keeps its admiral.</summary>
public sealed class MergeFleetsCommand : ICommand
{
    private readonly string _fromId, _intoId;
    public MergeFleetsCommand(string actorId, string fromFleetId, string intoFleetId) { ActorId = actorId; _fromId = fromFleetId; _intoId = intoFleetId; }
    public string ActorId { get; }
    public string Describe() => $"merge {_fromId} into {_intoId}";
    /// <summary>Said by the fleets' names as they were when it was given: the fleet folded away is gone once it is done, and its id would be
    /// all that was left to say in Undo (the persona round, the war gamer: "merge fleet castellan 3").</summary>
    private string _fromName = "", _intoName = "";
    public string Said(World w) => _fromName.Length > 0 ? $"merge {_fromName} into {(_intoName.Length > 0 ? _intoName : _intoId)}"
        : w.Fleets.TryGetValue(_fromId, out var a) ? $"merge {a.Name} into {(w.Fleets.TryGetValue(_intoId, out var b) ? b.Name : _intoId)}" : Describe();

    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId);
        if (actor?.Alive != true || _fromId == _intoId) return false;
        if (!w.Fleets.TryGetValue(_fromId, out var a) || !w.Fleets.TryGetValue(_intoId, out var b)) return false;
        if (a.LevyOf.Length > 0 || b.LevyOf.Length > 0) return false;   // a levy sails under its own house's officers, and goes home whole (docs/PROVINCES.md)
        if (a.LaidUp != b.LaidUp) return false;   // a fleet with crews and one without are not one fleet
        if (FleetSystem.InBattle(w, a) != null) return false;   // a battle is joined: the line stands as it is until it is fought
        return a.OwnerId == actor.HouseId && b.OwnerId == actor.HouseId && !a.Moving && !b.Moving && a.SystemId == b.SystemId && a.Office == b.Office;
    }
    /// <summary>Why two fleets cannot be folded together, said singly.</summary>
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true || _fromId == _intoId || !w.Fleets.TryGetValue(_fromId, out var a) || !w.Fleets.TryGetValue(_intoId, out var b)) return "no such fleets";
        if (a.Company.Length > 0 || b.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn;
        if (a.LevyOf.Length > 0 || b.LevyOf.Length > 0) return "a levy sails under its own house's officers and goes home whole: it is not folded into yours";
        if (a.OwnerId != actor.HouseId || b.OwnerId != actor.HouseId) return "not both yours";
        if (a.Office != b.Office) return "one is held by office and is the Reach's, not the house's: they are kept apart";
        if (a.LaidUp != b.LaidUp) { var laid = a.LaidUp ? a : b; var crewed = a.LaidUp ? b : a; return $"{laid.Name} is laid up, with no crews aboard, and {crewed.Name} is in commission: put {laid.Name} back in commission first, or lay {crewed.Name} up"; }
        if (a.Moving || b.Moving) return "one of them is under way";
        if (FleetSystem.InBattleRefusal(w, a) is { } fighting) return fighting;
        return a.SystemId == b.SystemId ? null : "not in the same system";
    }

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        var a = w.Fleets[_fromId]; var b = w.Fleets[_intoId]; _fromName = a.Name; _intoName = b.Name;
        Fold(w, a, b);
    }

    /// <summary>Fold one fleet into another: its hulls, its tender, readiness by the hulls, the better veterancy, its admiral where the other
    /// has none, and its captain; said in the chronicle. The command's work, and the new squadron's (FleetSystem.GatherNew).</summary>
    public static void Fold(World w, Fleet a, Fleet b)
    {
        const string def = "frigate";
        if (a.Ships.Count == 0 && a.Strength > 0) a.Ships[def] = a.Strength;
        if (b.Ships.Count == 0 && b.Strength > 0) b.Ships[def] = b.Strength;
        foreach (var kv in a.Ships) b.Ships[kv.Key] = b.Ships.GetValueOrDefault(kv.Key) + kv.Value;
        b.Tender |= a.Tender;   // a supply ship goes with the hulls
        b.Recount();
        int was = b.Readiness; b.Readiness = (a.Readiness * a.Strength + b.Readiness * (b.Strength - a.Strength)) / Math.Max(1, b.Strength); ReadinessBook.Note(w, b, ReadinessBook.Merged, was);
        b.Veterancy = Math.Max(a.Veterancy, b.Veterancy);
        var served = ServiceSystem.Of(w, a);   // a commander by service of the folded fleet (docs/MILITARY.md, "A command by service")
        if (b.AdmiralId == "" && a.AdmiralId != "") b.AdmiralId = a.AdmiralId;
        if (served != null)
        {
            if (b.AdmiralId == served.CommanderId) { served.FleetId = b.Id; served.FleetName = b.Name; }   // they take the folded hulls into the fleet they now command, and the service goes with them
            else ServiceSystem.End(w, served, $"{a.Name} was folded into {b.Name}, which had a commander of its own");   // and a captain of their house leaves with them
        }
        // the receiving fleet keeps its captain too; one that has none takes the other's, unless that officer now has the flag
        if (b.CaptainId == "" && a.CaptainId != "" && a.CaptainId != b.AdmiralId) b.CaptainId = a.CaptainId;
        w.Fleets.Remove(a.Id); w.Intel.Remove(a.Id);
        FleetSystem.RefreshAdmiralFlags(w);
        string commands = FleetSystem.AdmiralOf(w, b) is { } adm ? $"; {adm.Name} commanded it" : FleetSystem.CaptainOf(w, b) is { } cap ? $"; its captain, {cap.Name}, commanded it" : "";
        w.Log($"{a.Name} was folded into {b.Name} ({Counted.Hulls(b.Strength)}){commands}.");
    }
}


/// <summary>Set how a fleet fights (docs/MILITARY.md tactics): line, press, skirmish or boarding. Free; a fleet under way keeps its stance until it arrives.</summary>
public sealed class SetStanceCommand : ICommand
{
    private readonly string _fleetId, _stance;
    public SetStanceCommand(string actorId, string fleetId, string stance) { ActorId = actorId; _fleetId = fleetId; _stance = stance; }
    public string ActorId { get; }
    public string Describe() => $"{_fleetId}: stance {_stance}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (!FleetSystem.Stances.Contains(_stance)) return "no such stance";
        if (f.Stance == _stance) return "already so";
        if (_stance == "boarding" && (w.House(f.OwnerId)?.Treasury.Manpower ?? 0) < 2) return "boarding wants prize crews: 2 manpower in hand";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; var f = w.Fleets[_fleetId]; if (f.Stance == _stance) return; f.Stance = _stance; w.Log($"{f.Name} would fight in {(_stance == "line" ? "the line" : _stance == "press" ? "the press" : _stance == "skirmish" ? "skirmish order" : "boarding order")}."); }
}

/// <summary>Set what a fleet fights with: guns, or torpedoes that burn an isotope a battle for a quarter more power. Loading torpedoes is a
/// refit at one of the house's own systems with an isotope in store; guns may be run out anywhere.</summary>
public sealed class SetLoadoutCommand : ICommand
{
    private readonly string _fleetId, _loadout;
    public SetLoadoutCommand(string actorId, string fleetId, string loadout) { ActorId = actorId; _fleetId = fleetId; _loadout = loadout; }
    public string ActorId { get; }
    public string Describe() => $"{_fleetId}: load {_loadout}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (!FleetSystem.Loadouts.Contains(_loadout)) return "no such loadout";
        if (f.Loadout == _loadout) return "already so";
        if (_loadout == "torpedoes")
        {
            if (f.Moving || !w.Holdings.Values.Any(h => h.OwnerId == actor.HouseId && h.SystemId == f.SystemId)) return "torpedoes are loaded at a world of your own";
            if ((w.House(f.OwnerId)?.Treasury.Isotopes ?? 0) < 1) return "no isotopes in store";
        }
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; var f = w.Fleets[_fleetId]; f.Loadout = _loadout; w.Log($"{f.Name} {(_loadout == "torpedoes" ? "loaded torpedoes" : "ran out its guns")}."); }
}

/// <summary>Where a commander stands (docs/MILITARY.md command): at the FRONT — the fleet fights harder, the crews love it, the commander may
/// die, and victories build valour toward the Achilles name — or at the FLAG, lending every fleet of the house a share of their tactics and
/// never going down with the line. "none" is the default. Free; the actor sets their own style, or a kinsman's.</summary>
public sealed class SetCommandStyleCommand : ICommand
{
    private readonly string _characterId, _style;
    public SetCommandStyleCommand(string actorId, string characterId, string style) { ActorId = actorId; _characterId = characterId; _style = style; }
    public string ActorId { get; }
    public string Describe() => $"{_characterId}: command from the {_style}";
    public static string StyleOf(Character c) => c.Flags.Contains(FleetSystem.FrontFlag) ? "front" : c.Flags.Contains(FleetSystem.FlagFlag) ? "flag" : "none";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var c = w.Char(_characterId);
        if (actor?.Alive != true || c?.Alive != true || c.HouseId != actor.HouseId) return "not of your house";
        if (_style is not ("front" or "flag" or "none")) return "front, flag, or none";
        if (StyleOf(c) == _style) return "already so";
        if (_style == "flag" && c.CareerTrack == "military" && c.CareerRank < 3) return "the flag is for a Commander or better";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var c = w.Char(_characterId)!;
        c.Flags.Remove(FleetSystem.FrontFlag); c.Flags.Remove(FleetSystem.FlagFlag);
        if (_style == "front") c.Flags.Add(FleetSystem.FrontFlag); else if (_style == "flag") c.Flags.Add(FleetSystem.FlagFlag);
        // the player's own house is told; another house's commander changing places is no news for the year's chronicle (round 4, the
        // family player, R1: thirteen lines of "X will command from the flag" in the first year, one for every soldier head of the Reach)
        if (LifeSystem.Followed(w, c)) w.Log(_style == "front" ? $"{c.Name} would lead from the front." : _style == "flag" ? $"{c.Name} would command from the flag." : $"{c.Name} left the line to the captains.");
    }
}

/// <summary>Declare a campaign (docs/MILITARY.md): name an enemy's system as the house's war aim for a season. Fleets within reach of it fight
/// harder and count as supplied. Costs influence; one campaign at a time; the target's holder must be at war with you.</summary>
public sealed class DeclareCampaignCommand : ICommand
{
    private readonly string _systemId; private readonly FleetRules _rules;
    public DeclareCampaignCommand(string actorId, string systemId, FleetRules rules) { ActorId = actorId; _systemId = systemId; _rules = rules; }
    public string ActorId { get; }
    public string Describe() => $"campaign on {_systemId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true || w.Galaxy == null) return "no one to give the order";
        if (w.Galaxy.System(_systemId) == null) return "no such system";
        var holder = w.PlanetHolder(_systemId); if (holder == null) return "no one holds it";
        if (holder == actor.HouseId) return "your own world";
        if (!w.AtWar(actor.HouseId, holder)) return $"you are not at war with {w.House(holder)?.Name ?? holder}";
        if (FleetSystem.CampaignTarget(w, actor.HouseId) is { } under) return under == _systemId ? "it is already the campaign's object" : "a campaign is already under way";
        if (!w.Fleets.Values.Any(f => f.OwnerId == actor.HouseId && !f.Office)) return "no fleet to campaign with";
        return ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = _rules.CampaignCost }) ? null : $"needs {_rules.CampaignCost} influence";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = _rules.CampaignCost });
        Begin(w, actor.HouseId, _systemId, _rules);
    }

    /// <summary>Opens a campaign of a house on a system: the order itself, and the war's goal when one is named in the declaration
    /// (<see cref="DeclareWarCommand"/>). The price is the caller's to take.</summary>
    public static void Begin(World w, string houseId, string systemId, FleetRules rules)
    {
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(FleetSystem.CampaignPrefix(houseId))).ToList()) w.WorldFlags.Remove(f);
        w.WorldFlags.Add(FleetSystem.CampaignPrefix(houseId) + systemId);
        w.WorldCounters[FleetSystem.CampaignUntilKey(houseId)] = w.Turn + rules.CampaignTurns;
        w.WorldCounters["campaigns"] = w.Counter("campaigns") + 1;
        if (houseId == w.Protagonist?.HouseId) { w.WorldFlags.Add(FleetSystem.CampaignDeclaredFlag); w.WorldCounters["mark:" + FleetSystem.CampaignDeclaredFlag] = w.Turn; }
        w.Log($"{w.House(houseId)?.Name} declared a campaign: {w.Galaxy?.System(systemId)?.Name ?? systemId} was the war's object for {rules.CampaignTurns} years.");
    }
}