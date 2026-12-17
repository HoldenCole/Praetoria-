using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The consulship as an office the player holds (persona playtest, round 2, D-01: "The consulship, the prize of twenty years, is a duty
/// card with three choices like the quaestor's accounts. No screen of powers, no veto, no fleet."). The Senate window's Consul tab
/// gathers what a consul may do; the powers that were not there before are kept here (docs/REPUBLIC.md, "The consul's office"):
/// <list type="bullet">
/// <item>A motion of the consul's own, once a year: the first motion the player's house moves in a year while it holds a consulship is
/// moved from the chair. It takes no place on the docket and is heard first.</item>
/// <item>The veto costs regard: the head of the house whose motion is struck thinks <see cref="VetoRegard"/> of the consul (a colleague
/// who divided the year's business thinks the worse by the broken word instead).</item>
/// <item>The Reach's fleet in a crisis: while the Reach is in a danger that would move the Senate to emergency powers, a consul may take
/// command of the office hulls for a year, as the Admiral's office does.</item>
/// <item>The emergency's terms: while that danger lasts and no one holds the powers, the consul names the terms the Senate is asked for:
/// short, as the custom is, or wide. They set how long the powers run, who commands the office hulls, and what the Senate keeps, and the
/// houses lean on the grant by them.</item>
/// </list>
/// Not under a throne. The other houses' consuls are as they were. RNG-free.
/// </summary>
public static class ConsulSystem
{
    /// <summary>+ house id: the year (plus one) the consul's own motion was moved, so it is moved once a year.</summary>
    public const string MotionKey = "consul_motion:";
    /// <summary>+ house id: the house whose consul commands the office hulls; and the year (plus one) the command runs out at.</summary>
    public const string FleetFlag = "consul_fleet:", FleetUntilKey = "consul_fleet_until";
    /// <summary>+ house id: the terms the consul has named for emergency powers (1 short, 2 the custom, 3 wide).</summary>
    public const string TermsKey = "emergency_terms:";
    public const string Narrow = "narrow", Custom = "custom", Wide = "wide";
    public static readonly string[] AllTerms = { Narrow, Custom, Wide };
    /// <summary>What the head of a house thinks of the consul who strikes its motion with the veto.</summary>
    public const int VetoRegard = -6;
    /// <summary>The houses lean on a grant by the terms asked for: readier for short terms, slower for wide ones.</summary>
    public const int NarrowLean = 2, WideLean = -2, NarrowYears = 2, WideYears = 4;

    // ---- the term ----

    /// <summary>The consulship the house holds, if it holds one.</summary>
    public static OfficeHolding? Chair(World w, OfficeCatalog offices, string houseId) =>
        ElectionSystem.ConsulOffices(offices).Select(d => OfficeSystem.Holding(w, d.Id)).FirstOrDefault(h => h?.HouseId == houseId);

    /// <summary>The other consul, with the chair they hold, if one sits.</summary>
    public static (OfficeDef def, Character who)? Colleague(World w, OfficeCatalog offices, string houseId)
    {
        foreach (var d in ElectionSystem.ConsulOffices(offices))
            if (OfficeSystem.Holding(w, d.Id) is { } h && h.HouseId != houseId && w.Char(h.CharacterId) is { Alive: true } c) return (d, c);
        return null;
    }

    /// <summary>The year at whose end the term ends: the year of the next count of the consuls.</summary>
    public static int TermEnds(World w) => w.Turn + ElectionSystem.CountIn(w);

    // ---- the consul's own motion ----

    /// <summary>Would the next motion the house moves be moved from the chair: the player's house, holding a consulship, which has not
    /// moved one from the chair this year.</summary>
    public static bool FromChair(World w, OfficeCatalog offices, string houseId) =>
        !w.IsImperium && houseId.Length > 0 && houseId == w.Protagonist?.HouseId && ElectionSystem.IsConsul(w, offices, houseId) && w.Counter(MotionKey + houseId) != w.Turn + 1;

    /// <summary>The motion has been moved from the chair: no place on the docket, heard first, and the year's is spent.</summary>
    public static void MovedFromChair(World w, Motion m)
    {
        m.Consular = true; w.WorldCounters[MotionKey + m.ProposerHouseId] = w.Turn + 1;
        w.Log($"{w.House(m.ProposerHouseId)?.Name ?? "A consul's house"} moved a motion from the consul's chair: it was heard first, and took no place on the docket.");
    }

    /// <summary>The motion the house moved from the chair this year, if it has.</summary>
    public static Motion? ChairMotion(World w, string houseId) =>
        w.Counter(MotionKey + houseId) == w.Turn + 1 ? w.Motions.LastOrDefault(m => m.Consular && m.ProposerHouseId == houseId) : null;

    // ---- the veto ----

    /// <summary>The head of the house that moved the motion, who would think <see cref="VetoRegard"/> of the consul who struck it.</summary>
    public static Character? Mover(World w, Motion m) => w.House(m.ProposerHouseId) is { } h ? Economy.HeadOf(w, h) : null;

    /// <summary>What striking the motion would cost the player in regard, in words: "Ysolde Harrow would think −6 of you".</summary>
    public static string VetoSays(World w, Motion m)
    {
        var mover = Mover(w, m); var col = ElectionSystem.Divided(w, m);
        // a colleague who divided the business with you: the word broken is the cost, and it is the greater
        if (col != null) return $"the division of the consulship's business you made with {col.Name} would be broken, and {Pronoun.He(col)} would think {-ElectionSystem.DivisionBroken:+0;−0;0} of you";
        return mover != null && mover.Id != w.ProtagonistId ? $"{mover.Name} would think {VetoRegard:+0;−0;0} of you" : "";
    }

    /// <summary>The player's consul has struck the motion: its mover's head thinks the less of them.</summary>
    public static void Vetoed(World w, Motion m, Character consul)
    {
        if (consul.HouseId != w.Protagonist?.HouseId || Mover(w, m) is not { } mover || mover.Id == consul.Id || mover.HouseId == consul.HouseId) return;
        if (ElectionSystem.Divided(w, m) != null) return;   // the division broken costs its own regard (ElectionSystem.BreakDivision), the greater
        RegardBook.Move(w, mover.Id, consul.Id, VetoRegard, RegardBook.Election, "the veto");
    }

    // ---- the Reach's fleet ----

    /// <summary>The house whose consul commands the office hulls now: one that took the command for the year, or the holder of
    /// emergency powers voted on the wide terms, while they run.</summary>
    public static string? FleetHouse(World w)
    {
        if (w.Emergency is { Due: false, Terms: Wide } e) return e.HouseId;
        if (w.Counter(FleetUntilKey) <= w.Turn) return null;
        return w.WorldFlags.FirstOrDefault(f => f.StartsWith(FleetFlag, StringComparison.Ordinal)) is { } flag ? flag[FleetFlag.Length..] : null;
    }

    /// <summary>Why the consul may not take command of the office hulls now, or null.</summary>
    public static string? FleetRefusal(World w, OfficeCatalog offices, Character? me)
    {
        if (me?.Alive != true) return "no house";
        if (w.IsImperium) return "the throne commands the Reach's fleet";
        if (!ElectionSystem.IsConsul(w, offices, me.HouseId)) return "only a consul may take command of the Reach's fleet";
        if (w.CivilWar is { SwordHouseId.Length: > 0 }) return "the Senate's sword commands the office hulls while the civil war lasts";
        if (FleetHouse(w) == me.HouseId) return "you command the office hulls already";
        if (FleetHouse(w) is { } other) return $"{w.House(other)?.Name ?? "another house"}'s consul commands them";
        if (EmergencySystem.Danger(w) == null) return "the Reach is in no danger that would give a consul its fleet";
        return w.Fleets.Values.Any(f => f.Office) ? null : "the Reach has no office hulls";
    }

    /// <summary>The consul takes command of the office hulls, until the end of the next year's session of the Senate: they sail and
    /// fight in the coming year's battles under the consul's colours, as they would under the Admiral's.</summary>
    public static void TakeFleet(World w, Character consul)
    {
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(FleetFlag, StringComparison.Ordinal)).ToList()) w.WorldFlags.Remove(f);
        w.WorldFlags.Add(FleetFlag + consul.HouseId); w.WorldCounters[FleetUntilKey] = w.Turn + 1;
        int hulls = 0; foreach (var f in w.Fleets.Values.Where(f => f.Office)) { f.OwnerId = consul.HouseId; hulls += f.Strength; }
        w.Log($"{consul.Name}, as consul, took command of the Reach's fleet for the year: {Counted.OfficeHulls(hulls)} sail under the colours of {w.House(consul.HouseId)?.Name ?? consul.HouseId}.");
    }

    /// <summary>Each year, before the Admiral's colours are set: a command whose year is out, or whose consul has left the chair, ends,
    /// and the office hulls go back to the Admiral or the chair.</summary>
    public static void Lapse(World w, OfficeCatalog offices)
    {
        var flag = w.WorldFlags.FirstOrDefault(f => f.StartsWith(FleetFlag, StringComparison.Ordinal)); if (flag == null) return;
        string houseId = flag[FleetFlag.Length..];
        if (FleetHouse(w) == houseId && ElectionSystem.IsConsul(w, offices, houseId)) return;
        w.WorldFlags.Remove(flag); w.WorldCounters.Remove(FleetUntilKey);
        if (FleetHouse(w) == houseId) return;   // the wide terms of emergency powers hold them still
        var admiral = offices.Defs.FirstOrDefault(d => d.CommandsFleets) is { } ad ? OfficeSystem.Holding(w, ad.Id) : null;
        string? back = admiral?.HouseId ?? OfficeSystem.FleetsDefaultOwner(w);
        foreach (var f in w.Fleets.Values.Where(f => f.Office && f.OwnerId == houseId)) f.OwnerId = back ?? f.OwnerId;
        w.Log($"The consul's command of the Reach's fleet ended, and the office hulls return to {(back != null ? w.House(back)?.Name ?? back : "the chair")}.");
    }

    // ---- the emergency's terms ----

    /// <summary>The terms the house's consul has named for emergency powers: the custom if none.</summary>
    public static string TermsOf(World w, string houseId) => w.Counter(TermsKey + houseId) switch { 1 => Narrow, 3 => Wide, _ => Custom };
    public static bool Named(World w, string houseId) => w.Counter(TermsKey + houseId) > 0;
    public static int TermYears(string terms) => terms == Narrow ? NarrowYears : terms == Wide ? WideYears : EmergencySystem.Years;
    /// <summary>How the houses lean on the grant by the terms asked for, for a house that has named them.</summary>
    public static int TermsLean(World w, string houseId) => !Named(w, houseId) ? 0 : TermsOf(w, houseId) switch { Narrow => NarrowLean, Wide => WideLean, _ => 0 };

    /// <summary>The terms in words: how long, who commands the office hulls, and what the Senate keeps.</summary>
    public static string TermsSays(string terms) => terms switch
    {
        Narrow => $"{Counted.Years(NarrowYears)}; the Admiral keeps the fleet; the Senate keeps its elections and its purse (no levy without a vote). The houses grant these more readily ({NarrowLean:+0;−0;0} to each house's lean).",
        Wide => $"{Counted.Years(WideYears)}; you command the office hulls while they run; the Senate keeps nothing but its voice. The houses grant these less readily ({WideLean:+0;−0;0} to each house's lean).",
        _ => $"{Counted.Years(EmergencySystem.Years)}, as the custom is; the Admiral keeps the fleet; no election is held while they run, and you may levy on the houses without a vote."
    };
    public static string TermsName(string terms) => terms switch { Narrow => "Short terms", Wide => "Wide terms", _ => "The custom" };

    /// <summary>Why the consul may not name these terms now, or null.</summary>
    public static string? TermsRefusal(World w, OfficeCatalog offices, Character? me, string terms)
    {
        if (me?.Alive != true) return "no house";
        if (!AllTerms.Contains(terms)) return "no such terms";
        if (w.IsImperium) return "there is no Senate to vote them";
        if (!ElectionSystem.IsConsul(w, offices, me.HouseId)) return "only a consul names the terms of emergency powers";
        if (w.Emergency != null) return "the powers are held, on the terms they were voted";
        if (EmergencySystem.Danger(w) == null) return "the Reach is in no danger that calls for the powers";
        return Named(w, me.HouseId) && TermsOf(w, me.HouseId) == terms ? "those are the terms you have named" : null;
    }

    public static void NameTerms(World w, Character consul, string terms)
    {
        w.WorldCounters[TermsKey + consul.HouseId] = Array.IndexOf(AllTerms, terms) + 1;
        w.Log($"{consul.Name}, as consul, named the terms on which the Senate was to be asked for emergency powers: {TermsName(terms).ToLowerInvariant()}.");
    }
}
