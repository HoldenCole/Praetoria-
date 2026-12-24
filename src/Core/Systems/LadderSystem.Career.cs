using Praetoria.Core.Careers;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Progression;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A service career that moves (docs/LADDER.md, "The next step in a service"; persona playtest round 1, H-24: "twenty years as a
/// Lieutenant ... no screen I could find saying what earns the next rung"). An officer of the Navy in command of a fleet has no watch to
/// stand and no posting ashore, so the years' work that raises a junior never counted for one; now a year in command is the year's work,
/// and a battle won in command raises the one who won it at the year's end, a rung ahead of their years, or says why not. What the next
/// step asks, and how far along the player is, is said for the You window. RNG-free.
/// </summary>
public static partial class LadderSystem
{
    /// <summary>Battles the player has won in command since the last step a victory gave.</summary>
    public static string WonInCommandKey(string characterId) => "won_in_command:" + characterId;
    /// <summary>Victories that raised the player a step, counted for the reports (docs/QA.md).</summary>
    public const string VictoryStepCounter = "steps_by_victory";

    /// <summary>One in command of a fleet: its admiral or its captain, or holding a command by service.</summary>
    public static bool InCommand(World w, Character c) => w.Fleets.Values.Any(f => f.AdmiralId == c.Id || f.CaptainId == c.Id) || ServiceSystem.Held(w, c) != null;
    /// <summary>A year in command in words, by what one holds now: "in command" for a fleet's admiral or one in a command by service, "as a
    /// fleet's captain" for a captain under an admiral. A captaincy counts toward the next step as a command does, but it is not called one
    /// (the QA pass of year 12: a flag captain's years were "in command" on the same tab whose ambition said "You command no fleet").</summary>
    public static string YearsAs(World w, Character c) =>
        !w.Fleets.Values.Any(f => f.AdmiralId == c.Id) && ServiceSystem.Held(w, c) == null && w.Fleets.Values.Any(f => f.CaptainId == c.Id) ? "as a fleet's captain" : "in command";
    /// <summary>The rank one's years allow: one rung for every <see cref="DynastySystem.YearsPerRank"/> years of grown life.</summary>
    public static int YearsAllow(Character c) => (c.Age - DynastySystem.AgeOfMajority) / DynastySystem.YearsPerRank;
    /// <summary>The age at which the years allow a rank.</summary>
    public static int AgeFor(int rank) => DynastySystem.AgeOfMajority + rank * DynastySystem.YearsPerRank;

    /// <summary>A victory won in command, written down for the player's next step (called by the fleets when a battle is won).</summary>
    public static void WonInCommand(World w, Character c) { if (c.Id == w.ProtagonistId) w.WorldCounters[WonInCommandKey(c.Id)] = w.Counter(WonInCommandKey(c.Id)) + 1; }

    /// <summary>The years' ends the head has seen with a squadron under their own flag, without a break.</summary>
    public static string SquadronYearsKey(string characterId) => "squadron_years:" + characterId;
    /// <summary>The largest fleet under this person's own flag that counts as a squadron, or null.</summary>
    public static Fleet? OwnSquadron(World w, Character c) =>
        w.Fleets.Values.Where(f => f.AdmiralId == c.Id && f.Strength >= Presentation.OwnAim.SquadronAt).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>The player's year in command, at the year's end: a victory raises them a step, one rung ahead of their years at most, and
    /// a year in command counts as a year's work at the rank (<see cref="ServedYears"/> of them and the years allowing, a step).</summary>
    public static void CommandYear(World w, CareerCatalog? careers)
    {
        // the years the head has had a squadron under their own flag, whatever their career: a command is theirs after some of them (OwnAim.Command)
        if (w.Protagonist is { Alive: true } head) { bool own = OwnSquadron(w, head) != null; if (own) w.WorldCounters[SquadronYearsKey(head.Id)] = w.Counter(SquadronYearsKey(head.Id)) + 1; else w.WorldCounters.Remove(SquadronYearsKey(head.Id)); }
        var p = w.Protagonist; if (p is not { Alive: true } || p.CareerTrack != "military" || p.Flags.Contains(LifeSystem.RetiredChar)) return;
        int top = careers?.ById(p.CareerTrack)?.MaxRank ?? int.MaxValue; if (p.CareerRank >= top) return;
        string Rank(int r) => careers?.RankName(p.CareerTrack, r, w.Era) ?? $"rank {r}";
        int won = w.Counter(WonInCommandKey(p.Id));
        if (won > 0)
        {
            if (p.CareerRank <= YearsAllow(p))
            {
                w.WorldCounters.Remove(WonInCommandKey(p.Id)); w.WorldCounters.Remove(ServedKey(p.Id, p.CareerRank)); p.CareerRank++; Bump(w, VictoryStepCounter);
                LifeSystem.Note(w, p, "office", $"Was made {Rank(p.CareerRank)} for a victory won in command.");
                w.Log($"{p.Name} was made {Rank(p.CareerRank)} for the victory won in command: the Admiralty promoted the officer who won.");
                return;
            }
            string sayKey = "won_in_command_said:" + p.Id;
            if (w.Counter(sayKey) != w.Turn)
            {
                w.WorldCounters[sayKey] = w.Turn;
                w.Log($"The Admiralty noted {p.Name}'s victory in command. At {p.Age} {Pronoun.He(p)} {Pronoun.Was(p)} as high in the Navy as anyone of {Pronoun.His(p)} years could be made; the victory would raise {Pronoun.Him(p)} to {Rank(p.CareerRank + 1)} at {AgeFor(p.CareerRank)}.");
            }
        }
        if (!InCommand(w, p) || w.OfficeWork.Any(b => b.HolderId == p.Id && b.Choice.Length > 0 && b.Choice != "left" && b.Kind is Watch or Posting && b.Turn == w.Turn - 1)) return;
        string key = ServedKey(p.Id, p.CareerRank); int years = w.Counter(key) + 1; w.WorldCounters[key] = years;
        if (years < ServedYears || p.CareerRank >= YearsAllow(p)) return;
        w.WorldCounters.Remove(key); p.CareerRank++; Bump(w, ServedCounter);
        string held = YearsAs(w, p);
        LifeSystem.Note(w, p, "office", $"Went up a step after {Counted.Years(years)} {held}.");
        w.Log($"{p.Name} had had {Counted.Years(years)} {held}, and was made {Rank(p.CareerRank)}: it was the years that did it.");
    }

    /// <summary>The highest office one holds now (persona playtest round 1, H-07: the You and Duties headers said "Governor in the
    /// Administration" while the player sat as Junior Consul): an office of the Reach, the greatest by weight, over a magistracy of the
    /// ladder; "" for none. The rank in a service is said beneath it.</summary>
    public static string OfficeNow(World w, OfficeCatalog offices, Character c)
    {
        var reach = w.Offices.Where(o => o.CharacterId == c.Id).Select(o => offices.Def(o.OfficeId)).OfType<OfficeDef>()
            .OrderByDescending(d => d.Weight).ThenBy(d => d.Id, StringComparer.Ordinal).FirstOrDefault();
        if (reach != null) return reach.Name;
        if (Seat(w, c.Id) is { } m) return offices.Rung(m.OfficeId)?.Name ?? "";
        // under a throne a place at court is the office one holds (the persona loop, round 3: "two different Speakers")
        return w.IsImperium && ImperialCourt.PlaceOf(w, c) is var place && place > 0 ? PurseBook.Cap(ImperialCourt.PlaceName(w, c, place)) : "";
    }

    /// <summary>What the Duties page says of the player's seat when no seat duty waits (persona playtest round 1, H-02: "The Senate has not
    /// yet sat" every year, for a house that had no seat at all): a house outside the Reach or with no seat owes no senator's year and is
    /// told how a seat comes; a seat's first year waits for the turn; a year spent says what it was spent on, and the attendance.
    /// State: "outside", "unseated", "first", "spent" or "waiting".</summary>
    public static (string Says, string State) SeatLine(World w, TitleCatalog titles, CareerCatalog careers, Character p)
    {
        var house = w.House(p.HouseId);
        if (house == null || !PolitySystem.InReach(w, house.Id)) return ("Your house is not of the Reach, so it has no seat in the Senate and owes it no senator's year.", "outside");
        if (!OrderSystem.Seated(w, house)) return ($"Your house votes with its seats, but has no voice in the Senate: it may not move a motion, and owes no senator's year. A voice comes by {SenateSystem.VoiceNeeds(w, titles, careers)} (Senate › Orders).", "unseated");   // its seats are counted in every vote; the voice is the door (round 4: "no seat" beside "1/108 Your seats")
        // under a throne no senator's year is asked: the seat votes, and the throne confirms or strikes what the chamber carries (round 3: "The
        // Senate has not yet sat" in year V)
        if (w.IsImperium) return ("Under the throne your seat owes no senator's year: it votes on the motions before the chamber, and the throne confirms or strikes what the chamber carries (Senate › Chamber).", "throne");
        string attendance = AttendanceSays(w, p);
        var done = w.OfficeWork.Where(b => b.HolderId == p.Id && b.Kind == SeatKind && b.Choice.Length > 0 && b.Choice != "left").OrderByDescending(b => b.Turn).FirstOrDefault();
        if (done != null && done.Turn == w.OfficeWork.Where(b => b.Kind == SeatKind).Max(b => b.Turn))
            return ($"Your year in the Senate is spent: {DutyLabel(done.Choice).ToLowerInvariant()}." + (attendance.Length > 0 ? " " + attendance : ""), "spent");
        var (sat, missed) = Attendance(w, p);
        if (sat + missed == 0) return ("You have not yet sat a year in the Senate. Your first begins at the turn of the year.", "first");   // the Senate has sat all along: it is you who have not (round 3: "has not yet sat" in year V)
        return ("Your next year in the Senate begins at the turn of the year." + (attendance.Length > 0 ? " " + attendance : ""), "waiting");
    }

    /// <summary>One thing the next step in a service asks: what it is, how far along, and whether it is met.</summary>
    public sealed record StepNeed(string Need, string Have, bool Met);

    /// <summary>What earns the player's next rung in the service, each thing with how far along they are; empty at the top or with no
    /// service. Any one road is enough: the years' work at the rank, a senior's word for a junior, a victory in command for an officer.</summary>
    public static List<StepNeed> NextStep(World w, CareerCatalog careers, Character p)
    {
        var list = new List<StepNeed>(); var track = careers.ById(p.CareerTrack); if (track == null || p.CareerRank >= track.MaxRank) return list;
        int allow = YearsAllow(p), served = w.Counter(ServedKey(p.Id, p.CareerRank));
        bool military = p.CareerTrack == "military", command = military && InCommand(w, p), junior = JuniorKind(w, p).Length > 0;
        if (military)
        {
            int won = w.Counter(WonInCommandKey(p.Id));
            list.Add(new StepNeed("a battle won in command", command ? $"{Math.Min(1, won)} of 1" + (p.CareerRank > allow ? "; " + AgeSays(AgeFor(p.CareerRank), p.Age) : "") : "you command no fleet", command && won > 0 && p.CareerRank <= allow));
        }
        if (command || junior)
            list.Add(new StepNeed(command ? $"{Counted.Years(ServedYears)} {YearsAs(w, p)} at this rank" : $"{Counted.Years(ServedYears)}' work at this rank", $"{Math.Min(served, ServedYears)} of {ServedYears}; {AgeSays(AgeFor(p.CareerRank + 1), p.Age)}", served + 1 >= ServedYears && p.CareerRank < allow));
        if (junior && !w.IsImperium && Above(w, p) is { } above)   // a senior's word is the Republic's road; under a throne the years count (ThroneYear)
        {
            int regard = w.GetRelationship(above.Id, p.Id)?.Disposition ?? 0, under = w.Counter(UnderKey(p.Id, above.Id));
            list.Add(new StepNeed($"{above.Name}'s word for you", $"regard {Counted.Figure(regard)} of the {StandingAt} it takes, and {Math.Min(under, SpokenAfter)} of the {SpokenAfter} good years under {Pronoun.Him(above)}", regard >= StandingAt && under >= SpokenAfter && p.CareerRank < allow));
        }
        if (list.Count == 0) list.Add(new StepNeed("the events of your service", "above this rank no years of work raise you by themselves: a step comes by what you do when the service asks it of you", false));
        return list;
    }
    /// <summary>The age a step asks, without a bracket inside the bracket the screens put it in (the QA pass of year 12: "(2 of 4, and the
    /// age of 46 (you are 48))"): "the age of 46 reached", or "the age of 34, and you are 30".</summary>
    public static string AgeSays(int age, int now) => now >= age ? $"the age of {age} reached" : $"the age of {age}, and you are {now}";
    /// <summary>The next step in words, for a tooltip: "Commander: a battle won in command (0 of 1); or 4 years in command at this rank (1 of 4; the age of 34, and you are 30)."</summary>
    public static string NextStepSays(World w, CareerCatalog careers, Character p)
    {
        var needs = NextStep(w, careers, p); if (needs.Count == 0) return "";
        string next = careers.RankName(p.CareerTrack, p.CareerRank + 1, w.Era) ?? "the next rank";
        return $"{next}: " + string.Join("; or ", needs.Select(n => $"{n.Need} ({n.Have})")) + ".";
    }
}
