using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>A fleet as a row of the outliner says it: what it is doing in a line ("To Greywater, there in the summer of year 13", "In battle at
/// Castrum", "Besieging Oriel's Rest · Cinder Gate, 1 of 4 years"), its readiness and supply with whether each is low, and the year it
/// arrives (0 when it lies where it is).</summary>
public sealed record FleetNote(string Line, string Tip, int ArrivesYear, bool InBattle, bool Besieging, bool LaidUp, int Readiness, bool ReadinessLow, int Supply, bool SupplyLow, bool InSupply);

/// <summary>A work rising for the house, as the outliner's "Under construction" lists it: its name, where (a holding with its system),
/// the years left, a word on its state (paused, stalled, hastened, or none), and where a click goes.</summary>
public sealed record RisingRow(string Id, string Name, string Where, string SystemId, int YearsLeft, string State, string Go);

/// <summary>
/// What the outliner's rows say (docs/QOL_PLAYTEST.md, item 10): a fleet's errand, the year it arrives, its readiness and its supply, a
/// battle about to be fought or a siege being laid and how far it has gone; and what the house has under construction, with the years
/// left, read from the engine's own state (<see cref="World.Projects"/>, <see cref="World.Sieges"/>, the fleets where they lie).
/// </summary>
public static class Outline
{
    /// <summary>Readiness under this is low: a fleet at it fights at well under its weight.</summary>
    public const int ReadinessLow = 50;

    /// <summary>A siege's progress in years, as every screen says it (round 2, H-06): "1 of 4 years spent, falls at the end of year 7".</summary>
    public static string Siege(World w, Siege s) => FleetSystem.ClockShort(w, s);

    /// <summary>Whether a fleet will fight at the year's end where it lies: an enemy's fleet (or raiders) lies in the same system.</summary>
    public static Fleet? Enemy(World w, Fleet f) => f.Moving || f.IsAway || f.SystemId.Length == 0 ? null
        : w.Fleets.Values.Where(e => e.Id != f.Id && !e.Moving && !e.IsAway && e.SystemId == f.SystemId && e.OwnerId != f.OwnerId && w.AtWar(f.OwnerId, e.OwnerId))
            .OrderByDescending(e => e.Strength).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>The siege a fleet's house lays on a world of the system where the fleet lies, if any.</summary>
    public static Siege? Laying(World w, Fleet f) => f.Moving || f.IsAway ? null
        : w.Sieges.Values.Where(s => s.BesiegerId == f.OwnerId && w.Holding(s.HoldingId)?.SystemId == f.SystemId).OrderBy(s => s.HoldingId, StringComparer.Ordinal).FirstOrDefault();

    public static FleetNote Fleet(World w, Fleet f, FleetSystem fs)
    {
        string Sys(string id) => w.Galaxy?.System(id)?.Name ?? id;
        var enemy = Enemy(w, f); var siege = enemy == null ? Laying(w, f) : null;
        int arrives = f.Moving && !f.IsAway ? w.Turn + Math.Max(1, f.Eta) : 0;
        string line = f.IsAway ? (f.AwayPhase == "home" ? "Sailing home from beyond the Reach" : "Beyond the Reach")
            : enemy != null ? $"In battle at {Sys(f.SystemId)}"
            : siege != null ? $"Besieging {Places.Holding(w, siege.HoldingId)}, {Siege(w, siege)}"
            : f.Moving ? $"To {Sys(f.DestinationId)}, there in {(FleetSystem.ThereIn(w, f, fs.Rules) is { Length: > 0 } when ? when : "year " + arrives)}"   // the season it comes, as the fleet bar and the map say it (the row read "year 2" beside the bar's "summer of year 1")
            : f.LaidUp ? $"Laid up at {Sys(f.SystemId)}"
            : $"At {Sys(f.SystemId)}";
        bool inSupply = f.IsAway || w.Galaxy == null || fs.Fed(w, f, f.Moving ? f.DestinationId : f.SystemId);
        bool rLow = !f.LaidUp && f.Readiness < ReadinessLow, sLow = f.Supply < fs.Rules.SupplyLow;
        string tip = $"{f.Name}: {Counted.Hulls(f.Strength)}. {line}."
            + (enemy != null ? $" {FleetSystem.NameOf(w, enemy)} {(Counted.Was(FleetSystem.NameOf(w, enemy)) == "were" ? "lie" : "lies")} there with {Counted.Hulls(enemy.Strength)}: the battle is fought at the year's end." : "")
            + (siege != null && w.Holding(siege.HoldingId) is { } sh ? " " + FleetSystem.ClockSays(w, sh, siege, f.OwnerId) : "")
            + (f.LaidUp ? " Laid up, it has no readiness and takes no order to sail." : $" Readiness {f.Readiness} of 100{(rLow ? ": it fights at well under its weight" : "")}.")
            + $" Supply {f.Supply} of 100{(f.IsAway ? "" : inSupply ? (f.Moving ? ", and in supply where it is bound" : ", in supply") : (f.Moving ? ", and out of supply where it is bound" : ", out of supply"))}{(sLow ? $": under {fs.Rules.SupplyLow} it fights at four fifths" : "")}.";
        return new FleetNote(line, tip, arrives, enemy != null, siege != null, f.LaidUp, f.Readiness, rLow, f.Supply, sLow, inSupply);
    }

    /// <summary>The system a project is in, or null for one that is not in a system (the enlargement of a business).</summary>
    public static string? SystemOf(World w, Project p) => p.Kind switch
    {
        Project.Building => w.Holding(p.TargetId)?.SystemId,
        Project.Venture or Project.Colony or Project.Infrastructure => p.TargetId,
        Project.Work or Project.Upgrade => p.TargetId.Split('#')[0],
        Project.ProvinceWork => w.Holding(p.TargetId.Split('@')[0])?.SystemId,
        _ => null
    };

    /// <summary>Where a project rises, in words: the holding with its system, a world of a system ("Cinder Gate IV · Cinder Gate"), a
    /// province of a world, or the system.</summary>
    public static string WhereOf(World w, Project p)
    {
        string Sys(string id) => w.Galaxy?.System(id)?.Name ?? id;
        switch (p.Kind)
        {
            case Project.Building: return w.Holding(p.TargetId) is { } bh ? Places.Holding(w, bh) : p.TargetId;
            case Project.Work: case Project.Upgrade:
            {
                var parts = p.TargetId.Split('#'); var sys = w.Galaxy?.System(parts[0]);
                if (sys != null && parts.Length > 1 && int.TryParse(parts[1], out var bi) && bi >= 0 && bi < sys.Bodies.Count)
                {
                    var b = sys.Bodies[bi]; return b.Name.Length == 0 || b.Name == sys.Name ? sys.Name : b.Name + Places.Joint + sys.Name;
                }
                return Sys(parts[0]);
            }
            case Project.ProvinceWork:
            {
                var parts = p.TargetId.Split('@'); var h = w.Holding(parts[0]);
                if (h != null && parts.Length > 1 && int.TryParse(parts[1], out var pi) && pi >= 0 && pi < h.Provinces.Count) return h.Provinces[pi].Name + Places.Joint + Sys(h.SystemId);
                return h != null ? Places.Holding(w, h) : p.TargetId;
            }
            case Project.Venture: case Project.Colony: case Project.Infrastructure: return Sys(p.TargetId);
            default: return "";
        }
    }

    /// <summary>What the house has under construction: every work it is paying for, the nearest done first.</summary>
    public static IReadOnlyList<RisingRow> Rising(World w, string houseId) =>
        w.Projects.Where(p => p.OwnerId == houseId).OrderBy(p => p.TurnsLeft).ThenBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Id, StringComparer.Ordinal)
            .Select(p =>
            {
                string? sys = SystemOf(w, p);
                string state = p.Paused ? "paused" : p.Stalled ? "stalled: last year's instalment was not met" : p.Hastened || p.Gang ? "hastened" : "";
                return new RisingRow(p.Id, Head(p.Name.Length > 0 ? p.Name : p.DefId), WhereOf(w, p), sys ?? "", Math.Max(1, p.TurnsLeft), state, sys != null ? "galaxy:" + sys : "exchange");
            }).ToList();
    /// <summary>A work's name as a row's title: with a capital, which the name a sentence carries ("a commodity warehouse at Anvil's
    /// Reach") has not (the persona loop, round 2, A-15).</summary>
    private static string Head(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
}
