using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>A class of hull as the shipyard shows it (persona playtest, wish 11): what one costs, what it brings to a fight, what it
/// costs to keep a year, and what a house needs to lay one down (<see cref="Needs"/>, "" when anyone may). <see cref="RankBars"/> is true
/// when the house's rank is short of it, wherever the yard.</summary>
public sealed record YardClass(string Id, string Name, int Attack, int Defense, Resources Cost, Resources Upkeep, string Needs, bool RankBars)
{
    /// <summary>How long a hull takes and how it is paid, said for the yard ("half a year to build: ready in the summer of year 9, paid now"),
    /// and the months it takes (0: it joins at once).</summary>
    public string Build { get; init; } = "";
    public int Months { get; init; }
}

/// <summary>Hulls on the slips (docs/MILITARY.md, "The shipyard"): what they are, at which yard, when they will be ready if the yard works
/// on, the yearly shares paid of all, what the next share is, and why the yard did no work last year ("" when it worked).</summary>
public sealed record YardSlip(string Id, string What, string YardName, string Ready, int Paid, int Instalments, Resources Next, string Stopped);

/// <summary>One class at one yard: why a hull of it cannot be laid down there now (null when it can, said as the order would say it),
/// and how many the treasury pays for now, up to <see cref="Shipyard.MostInOneOrder"/>. <see cref="Unmet"/> is what of the class's
/// <see cref="YardClass.Needs"/> this yard and this house lack ("" when they have it all), and <see cref="Why"/> the one line the
/// shipyard prints for a class it cannot lay down: every need it lacks at once, said once (the persona loop, G-09: the class's needs and
/// then the order's refusal of the first of them said the same thing twice), or the order's own refusal when the needs are all met.</summary>
public sealed record YardBerth(string ClassId, string? Refusal, int Affordable, string Unmet = "")
{
    public string? Why => Refusal == null ? null : Unmet.Length > 0 ? "needs " + Unmet : Refusal;
}

/// <summary>A world or station of the house where hulls are laid down: its system, what it is given over to, whether it is under siege,
/// where the new hulls go (<see cref="Joins"/>: the squadron lying there, or a new one) and each class's berth there.</summary>
public sealed record Yard(string HoldingId, string Name, string SystemId, string SystemName, string Kind, string Spec, bool Besieged, string? JoinsFleetId, string Joins, IReadOnlyList<YardBerth> Berths)
{
    /// <summary>Some class can be laid down here now.</summary>
    public bool CanLay => Berths.Any(b => b.Refusal == null);
    /// <summary>The classes this yard builds: those whose needs of rank and kind of world it meets, whatever the treasury holds now. The
    /// yard's row counts these, the list under it (the persona loop, round 3, war 20: "0 classes" stood over a corvette and a frigate the
    /// yard builds, because the count was of what the treasury paid for that day).</summary>
    public int Builds => Berths.Count(b => b.Unmet.Length == 0);
    /// <summary>Of <see cref="Builds"/>, those that can be laid down now.</summary>
    public int LaysNow => Berths.Count(b => b.Refusal == null);
    public YardBerth? Berth(string classId) => Berths.FirstOrDefault(b => b.ClassId == classId);
}

/// <summary>A fleet of the house as the yards see it: where it lies, whether that is at a yard of the house (only there is a fleet
/// refitted), its readiness, what a refit costs in materials and why it would be refused (null when it can be refitted now).</summary>
public sealed record YardFleet(string FleetId, string Name, int Hulls, int Readiness, string SystemId, string Where, bool AtYard, int RefitMaterials, string? RefitRefusal);

/// <summary>The shipyard (persona playtest, wish 11: "a real shipyard reached from the fleet"): where the house can lay hulls down, what
/// each class costs and gives, how long it takes, what has been laid down and refitted this year, and the fleets that can be refitted.
/// Read only; the orders are the engine's own (<see cref="RaiseFleetCommand"/>, <see cref="RefitFleetCommand"/>).</summary>
public sealed record ShipyardView(IReadOnlyList<Yard> Yards, IReadOnlyList<YardClass> Classes, IReadOnlyList<YardFleet> Fleets, IReadOnlyList<string> ThisYear, int ShipwrightPct, int FuelHullsPerUnit)
{
    /// <summary>The hulls on the house's slips, oldest first.</summary>
    public IReadOnlyList<YardSlip> Slips { get; init; } = Array.Empty<YardSlip>();
    /// <summary>The yard to open on: the one in <paramref name="systemId"/> (the fleet's own system, when the shipyard is opened from a
    /// fleet), else the first where some class can be laid down now, else the first.</summary>
    public Yard? Pick(string? systemId) =>
        Yards.FirstOrDefault(y => !string.IsNullOrEmpty(systemId) && y.SystemId == systemId) ?? Yards.FirstOrDefault(y => y.CanLay) ?? Yards.FirstOrDefault();
    public Yard? ById(string holdingId) => Yards.FirstOrDefault(y => y.HoldingId == holdingId);
    public YardClass? Class(string id) => Classes.FirstOrDefault(c => c.Id == id);
}

public static class Shipyard
{
    /// <summary>The most hulls of a class one order lays down (the House window's shipyard had the same cap).</summary>
    public const int MostInOneOrder = 20;

    /// <summary>How long a hull takes, said once (round 1, J-05): each class its months on the slips, worked as the year turns.</summary>
    public const string HowLong = "Each class takes its time on the slips: a corvette a season, a frigate half a year, a cruiser a year, a carrier a year and a half, a battleship two. Hulls laid down this year are built as the year turns and join the squadron in that system in the season they are done; a build of more than a year is paid in yearly shares. No hull is laid down at a yard under an enemy's guns.";

    /// <summary>What a squadron founded by the order starts at (RaiseFleetCommand).</summary>
    public const int NewSquadronReadiness = 60;

    public static ShipyardView Of(World w, ContentDatabase content, CommandContext ctx)
    {
        var p = w.Protagonist; var house = p == null ? null : w.House(p.HouseId);
        if (p == null || house == null) return new ShipyardView(Array.Empty<Yard>(), Array.Empty<YardClass>(), Array.Empty<YardFleet>(), Array.Empty<string>(), 0, content.Fleets.FuelHullsPerUnit);
        int rank = content.Titles.RankOf(house.Title);
        var defs = content.ShipClasses.Defs.Count > 0 ? content.ShipClasses.Defs.ToList() : new List<ShipClassDef> { content.ShipClasses.Resolve(content.Fleets.DefaultClass) };

        var classes = defs.Select(cls =>
        {
            var needs = new List<string>();
            if (cls.MinTitleRank > 0) needs.Add(RankNeed(w, cls));
            if (cls.Requires != null) needs.Add(SpecNeed(content, cls));
            return new YardClass(cls.Id, cls.Name, cls.Attack, cls.Defense, cls.Cost, cls.Upkeep, string.Join(" and ", needs), cls.MinTitleRank > 0 && rank < cls.MinTitleRank) { Build = RaiseFleetCommand.BuildSays(w, cls), Months = cls.BuildMonths };
        }).ToList();

        var yards = new List<Yard>();
        foreach (var h in w.HoldingsOf(house.Id).Where(h => h.SystemId.Length > 0).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var berths = defs.Select(cls =>
            {
                string? no = new RaiseFleetCommand(p.Id, h.Id, content.Fleets, content.ShipClasses, cls.Id, content.Titles).Refusal(ctx);
                var unmet = new List<string>();   // in the order the class's Needs says them: the rank, then the kind of world
                if (cls.MinTitleRank > 0 && rank < cls.MinTitleRank) unmet.Add(RankNeed(w, cls));
                if (!cls.BuiltAt(h.Specialization)) unmet.Add(SpecNeed(content, cls));
                return new YardBerth(cls.Id, no, no == null ? RaiseFleetCommand.Affordable(house.Treasury, cls, MostInOneOrder) : 0, string.Join(" and ", unmet));
            }).ToList();
            var into = RaiseFleetCommand.Receiving(w, house.Id, h.SystemId);
            string joins = into == null ? $"found a new squadron there, at readiness {NewSquadronReadiness}"
                : $"join {Counted.Mid(into.Name)}" + (into.LaidUp ? ", which is laid up there" : $", which lies there at readiness {into.Readiness}");
            yards.Add(new Yard(h.Id, h.Name, h.SystemId, w.Galaxy?.System(h.SystemId)?.Name ?? h.SystemId, h.Kind,
                content.Holdings.Spec(h.Specialization)?.Name ?? h.Specialization.Replace('_', ' '), w.Sieges.ContainsKey(h.Id), into?.Id, joins, berths));
        }

        var yardSystems = yards.Select(y => y.SystemId).ToHashSet();
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.IsAway)
            .Select(f =>
            {
                bool atYard = !f.Moving && yardSystems.Contains(f.SystemId);
                string where = f.Moving ? "under way to " + (w.Galaxy?.System(f.DestinationId)?.Name ?? f.DestinationId) : "at " + (w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId);
                return new YardFleet(f.Id, f.Name, f.Strength, f.Readiness, f.SystemId, where, atYard, Math.Max(RefitFleetCommand.Terms(w, f).Materials, RefitFleetCommand.MaterialsPerHull * f.Strength), new RefitFleetCommand(p.Id, f.Id).Refusal(ctx));
            })
            .OrderBy(f => f.AtYard ? 0 : 1).ThenBy(f => f.Name, StringComparer.Ordinal).ToList();

        var slips = FleetSystem.OnSlips(w, house.Id).Select(o => new YardSlip(o.Id, o.Count == 1 ? "a " + o.ClassName.ToLowerInvariant() : Counted.Of(o.Count, o.ClassName.ToLowerInvariant()),
            w.Holding(o.HoldingId)?.Name ?? o.HoldingId, FleetSystem.ReadyWhen(w, o), o.Paid, o.Instalments, o.Paid < o.Instalments ? o.Instalment : new Resources(), o.Stopped)).ToList();
        return new ShipyardView(yards, classes, fleets, ThisYear(w, house), CourtSystem.ShipwrightPct(w, house.Id), content.Fleets.FuelHullsPerUnit) { Slips = slips };
    }

    /// <summary>A class's need of rank, in words: "the rank of Legate".</summary>
    private static string RankNeed(World w, ShipClassDef cls) => "the rank of " + Progression.Title.StyleOf(Progression.Title.OfRank(cls.MinTitleRank), w.Era);
    /// <summary>A class's need of a kind of world, in words: "a shipyard world".</summary>
    private static string SpecNeed(ContentDatabase content, ShipClassDef cls) => cls.NeedSays(id => content.Holdings.Spec(id)?.Name);

    /// <summary>What the house's yards have done this year, from the chronicle: the squadrons founded, the hulls laid down and the fleets
    /// refitted, in the order they were done.</summary>
    public static IReadOnlyList<string> ThisYear(World w, House house)
    {
        var names = w.Fleets.Values.Where(f => f.OwnerId == house.Id).Select(f => f.Name).Distinct().ToList();
        // the chronicle in the past ("laid down", "took on", "was refitted"), or an old save's in the present
        bool Ours(string t) => t.StartsWith(house.Name + " laid down ", StringComparison.Ordinal) || t.StartsWith(house.Name + " lays down ", StringComparison.Ordinal)
            || names.Any(n => t.StartsWith(n + " took on ", StringComparison.Ordinal) || t.StartsWith(n + " was refitted at ", StringComparison.Ordinal)
                || t.StartsWith(n + " takes on ", StringComparison.Ordinal) || t.StartsWith(n + " is refitted at ", StringComparison.Ordinal));
        return w.History.Where(e => e.Turn == w.Turn && Ours(e.Text)).Select(e => e.Text).ToList();
    }
}
