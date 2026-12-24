using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The tutorial (docs/TUTORIAL.md). A saga begun from "Learn to play" carries a coach: one step at a time, an old servant of the house says
/// what to do and why, rings the control that does it, and waits until the player has really done it. A step is finished by what the
/// player did by their own hand (each act the command bus carried out in the player's name, as the first years read them, and a battle
/// fought, a house whipped, the game saved), by a window, tab or place opened (the client tells it), by a year reached, or, for a step
/// that is only read, by pressing on. The player can fold the coach away, skip a step or quit, and the place is kept with the saga.
///
/// So that what the tutorial teaches happens, it sets up three things, the same in every tutorial game: the mentor's own report in the
/// first year (a moment drawn by its world flag), a motion before the Senate to be counted in the second, and a band of raiders a lane
/// from the house's fleet, held where they are while the tutorial runs, for a first battle the house can win. While the tutorial runs the
/// head does not die of age. RNG-free, apart from the report's draw, which is the year's own.
/// </summary>
public static class TutorialSystem
{
    /// <summary>The acts the tutorial reads besides the first years' own: a battle fought (a round played or left to the admiral), a house
    /// whipped (or bought) on a motion, the game saved (the client tells it), an heir named or confirmed.</summary>
    public const string Battle = "battle", Whip = "whip", Save = "save", Heir = "heir", Post = "post", Dealing = "dealing";
    /// <summary>What finishes a step that is only read: pressing on.</summary>
    public const string Next = "next";
    /// <summary>The raiders' fleet id, and the world flag that draws the mentor's report in the first year.</summary>
    public const string RaidersId = "raiders_tutorial", OpeningFlag = "tutorial_opening";

    /// <summary>Begin the tutorial for a saga: called once, as it is made, before its first year opens.</summary>
    public static Tutorial Begin(World w) { var t = new Tutorial(); w.Tutorial = t; return t; }

    /// <summary>Whether the tutorial is running: begun, and neither quit nor closed.</summary>
    public static bool Running(World w) => w.Tutorial is { Quit: false, Closed: false } && !w.InAcademy;

    /// <summary>The step the coach is on, or null when none is (not running, or every step is behind the player).</summary>
    public static TutorialStep? Current(World w, TutorialCatalog cat) => Running(w) && w.Tutorial!.Step >= 0 && w.Tutorial.Step < cat.Steps.Count ? cat.Steps[w.Tutorial.Step] : null;

    /// <summary>Whether every step is behind the player and the closing card stands.</summary>
    public static bool AtEnd(World w, TutorialCatalog cat) => Running(w) && w.Tutorial!.Step >= cat.Steps.Count;

    /// <summary>The act a command is, for the tutorial: the first years' acts, a battle fought, a house whipped.</summary>
    public static string? KindOf(ICommand c) => c switch
    {
        PlayTacticCommand or LeaveToAdmiralCommand => Battle,
        LobbyCommand => Whip,
        DelegateCommand => Post,
        DealingsCommand => Dealing,
        AmbitionCommand { What: AmbitionCommand.NameHeir } => Heir,
        _ => FirstStepsSystem.KindOf(c)
    };

    /// <summary>A command has been carried out (the command bus calls this for every one): if it was the player's own and the tutorial is
    /// running, the act is written down.</summary>
    public static void Acted(World w, ICommand command)
    {
        if (!Running(w) || command.ActorId != w.ProtagonistId) return;
        if (KindOf(command) is not { } kind) return;
        // a battle is fought when it is over, not at its first round: the coach stays with the player through the three
        if (kind == Battle && w.Joined.Any(b => b.HandOf == w.Protagonist?.HouseId)) return;
        var did = w.Tutorial!.Did; did.Add(kind);
        // and how it was done, where the mentor has a word for it afterwards
        switch (command)
        {
            case ResolveChoiceCommand r: did.Add("answered:" + r.EventId); did.Add("answer:" + r.ChoiceId); break;
            case VoteCommand v when v.MotionId == w.Tutorial.Motion: did.Remove("vote:for"); did.Remove("vote:against"); if (v.Stance != 0) did.Add(v.Stance > 0 ? "vote:for" : "vote:against"); break;
            case VoteCommand v when v.Stance < 0 && w.Motions.Any(m => m.Id == v.MotionId && m.TargetId == w.Protagonist?.HouseId): did.Add("defended"); break;
            case PlayTacticCommand: did.Add("fought"); break;
        }
        // the raiders beaten: the report that comes of it is drawn at once, in the year (TurnController's moments)
        if (kind == Battle && Won(w)) foreach (var (flag, _) in w.Tutorial.Waiting) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }
    }

    /// <summary>The tutorial's raiders were set and are gone: the house has beaten them.</summary>
    public static bool Won(World w) => w.Tutorial is { Raiders.Length: > 0 } t && !w.Fleets.ContainsKey(t.Raiders) && t.Did.Contains(Battle);

    /// <summary>The motion now before the Senate that is moved against the player's house, if one is.</summary>
    public static Motion? Threat(World w) => w.Motions.FirstOrDefault(m => m.Open && m.TargetId.Length > 0 && m.TargetId == w.Protagonist?.HouseId && m.Id != w.Tutorial?.Motion);

    /// <summary>Whether the saga stands as a line or a step of the tutorial asks: alternatives split by "|", each a set of words that must
    /// all hold, "!" before one that must not. "did:x" (an act, "did:vote:for", "did:answer:choice"), "report:event" (drawn, and answered or
    /// still to be answered this year), "drawn:event", "motion" (the tutorial's, still open), "motion:carried", "motion:failed", "motion:safe" (three to one or more, either way), "threat" (a
    /// motion against the house), "raiders", "battle" (joined, the player's to fight), "waited" (that battle was left a year already), "won", "rival:there" (the rival's fleet lies by the
    /// raiders), "sent" (a fleet of the house is bound for the raiders, or lies by them), "struck" and "struck:recall" (a motion carried against
    /// the house), "heir:law" (the heir is the one the law gives), "heir:kin" (it is the one who helped the raiders), "kin" (the one of the house who helped is alive and in it), "year:n".</summary>
    public static bool Holds(World w, string condition)
    {
        if (condition.Length == 0) return true;
        return condition.Split('|', StringSplitOptions.TrimEntries).Any(all => all.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(x => x[0] == '!' ? !One(w, x[1..]) : One(w, x)));
    }
    /// <summary>The words <see cref="Holds(World, string)"/> reads, for the content's check: those that stand alone, and those with a name after a colon.</summary>
    public static readonly string[] Words = { "motion", "motion:carried", "motion:failed", "motion:safe", "threat", "raiders", "battle", "waited", "won", "rival:there", "kin", "sent", "poor", "struck", "heir:law", "heir:kin" }, Named = { "struck:", "did:", "report:", "drawn:", "year:" };
    private static bool One(World w, string x)
    {
        if (w.Tutorial is not { } t) return false;
        string mine = w.Protagonist?.HouseId ?? ""; var motion = w.Motions.FirstOrDefault(m => m.Id == t.Motion && t.Motion.Length > 0);
        if (x.StartsWith("did:", StringComparison.Ordinal)) return t.Did.Contains(x[4..]);
        if (x.StartsWith("struck:", StringComparison.Ordinal)) return t.Struck == x[7..];
        if (x.StartsWith("drawn:", StringComparison.Ordinal)) return t.Drawn.ContainsKey(x[6..]);
        if (x.StartsWith("report:", StringComparison.Ordinal)) return t.Drawn.TryGetValue(x[7..], out int at) && (at == w.Turn || t.Did.Contains("answered:" + x[7..]));
        if (x.StartsWith("year:", StringComparison.Ordinal)) return int.TryParse(x[5..], out int y) && w.Turn >= y;
        return x switch
        {
            "motion" => motion is { Open: true },
            "motion:carried" => t.Outcome > 0 || motion is { Resolved: true, Passed: true },
            "motion:failed" => t.Outcome < 0 || motion is { Resolved: true, Passed: false },
            "motion:safe" => motion is { Open: true } sure && Math.Max(sure.ForecastFor, sure.ForecastAgainst) >= 3 * Math.Max(1, Math.Min(sure.ForecastFor, sure.ForecastAgainst))
                || motion is { Resolved: true } done && Math.Max(done.ForWeight, done.AgainstWeight) >= 3 * Math.Max(1, Math.Min(done.ForWeight, done.AgainstWeight)),
            "threat" => Threat(w) != null,
            "raiders" => HeldRaiders(w) != null,
            "battle" => w.Joined.Any(b => b.HandOf == mine),
            "waited" => w.Joined.Any(b => b.HandOf == mine && b.Carried),
            "won" => Won(w),
            "poor" => Poor(w),
            "rival:there" => HeldRaiders(w) is { } band && w.Fleets.Values.Any(f => f.SystemId == band.SystemId && !f.Moving && f.OwnerId.Length > 0 && f.OwnerId == t.Rival),
            "struck" => t.Struck.Length > 0,
            "sent" => HeldRaiders(w) is { } prey && w.Fleets.Values.Any(f => f.OwnerId == mine && f.Strength > 0 && (f.DestinationId == prey.SystemId || f.Waypoints.Contains(prey.SystemId) || (!f.Moving && f.SystemId == prey.SystemId))),
            "heir:law" => w.Protagonist is { } head && DynastySystem.FindHeir(w, head) is { } next && next.Id == DynastySystem.LawfulHeir(w, head)?.Id,
            "heir:kin" => w.Protagonist is { } seat && t.Kin.Length > 0 && DynastySystem.FindHeir(w, seat)?.Id == t.Kin,
            "kin" => t.Kin.Length > 0 && w.Char(t.Kin) is { Alive: true } k && k.HouseId == mine,
            _ => false
        };
    }
    /// <summary>The first of some lines that holds, or null.</summary>
    public static string? Line(World w, IReadOnlyList<TutorialLine> lines) => lines.FirstOrDefault(l => Holds(w, l.If))?.Say;

    /// <summary>Pass over the steps that cannot be asked as the saga stands (<see cref="TutorialStep.Needs"/>), and the turns of the year already
    /// made: a player who ran ahead of the coach is met where they are.</summary>
    public static void Settle(World w, TutorialCatalog cat)
    {
        while (Current(w, cat) is { } s)
        {
            if (!Holds(w, s.Needs)) { if (IsDone(w, s)) w.Tutorial!.Finished.Add(s.Id); w.Tutorial!.Step++; continue; }
            if (Turning(s) && IsDone(w, s)) { w.Tutorial!.Finished.Add(s.Id); w.Tutorial.Step++; continue; }
            return;
        }
    }
    /// <summary>Whether a step waits only on the year being ended.</summary>
    public static bool Turning(TutorialStep s) => s.Done.StartsWith("year:", StringComparison.Ordinal) || s.Done.StartsWith("past:", StringComparison.Ordinal);

    /// <summary>The player has opened a window or tab, or the client has seen them do something it alone sees ("map", "fleet", "odds",
    /// "brief"). True when it is the first time.</summary>
    public static bool Saw(World w, string place) => Running(w) && place.Length > 0 && w.Tutorial!.Seen.Add(place);

    /// <summary>The player has done what only the client sees them do ("save"). True when it is the first time.</summary>
    public static bool Did(World w, string act) => Running(w) && act.Length > 0 && w.Tutorial!.Did.Add(act);

    /// <summary>Whether a step is only read: it is finished by pressing on.</summary>
    public static bool Reading(TutorialStep s) => s.Done.Length == 0 || s.Done == Next;

    /// <summary>Whether what a step asks has been done: one of its alternatives is an act the player has done, a place they have seen, or
    /// a year the saga has reached ("year:2"). A step that is only read is never done by itself.</summary>
    public static bool IsDone(World w, TutorialStep s)
    {
        if (w.Tutorial is not { } t || Reading(s)) return false;
        foreach (var d in s.Done.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (d == FirstStepsSystem.Report ? t.Did.Contains(FirstStepsSystem.Report)
                : d.StartsWith("did:", StringComparison.Ordinal) ? t.Did.Contains(d[4..])
                : d.StartsWith("seen:", StringComparison.Ordinal) ? t.Seen.Contains(d[5..])
                : d.StartsWith("poor:", StringComparison.Ordinal) ? Poor(w) && t.Seen.Contains(d[5..])   // looked at, with nothing left this year to do it with
                : d.StartsWith("past:", StringComparison.Ordinal) ? t.Drawn.TryGetValue(d[5..], out int came) && w.Turn > came
                : d.StartsWith("year:", StringComparison.Ordinal) && int.TryParse(d[5..], out var y) && w.Turn >= y) return true;
        }
        return false;
    }

    /// <summary>The head has no influence left this year ("change a law" asked for what the lessons before it had spent: the price trend, 2026-12-24).</summary>
    private static bool Poor(World w) => w.Protagonist is { } me && w.PoolsFor(me.Id).Influence < 1;

    /// <summary>Whether the coach may go on from the step it is on: a step that is only read, or one whose ask is done.</summary>
    public static bool CanGoOn(World w, TutorialCatalog cat) => Current(w, cat) is { } s && (Reading(s) || IsDone(w, s));

    /// <summary>On to the next step, when the one the coach is on is read or done. True when it moved.</summary>
    public static bool GoOn(World w, TutorialCatalog cat)
    {
        if (Current(w, cat) is not { } s || !(Reading(s) || IsDone(w, s))) return false;
        w.Tutorial!.Finished.Add(s.Id); w.Tutorial.Skipped.Remove(s.Id); w.Tutorial.Step++; Settle(w, cat);
        return true;
    }

    /// <summary>Skip the step the coach is on: it is left undone, and the coach goes on to the next.</summary>
    public static bool Skip(World w, TutorialCatalog cat)
    {
        if (Current(w, cat) is not { } s) return false;
        w.Tutorial!.Skipped.Add(s.Id); w.Tutorial.Step++; Settle(w, cat);
        return true;
    }

    /// <summary>Back to the step before, to read it again.</summary>
    public static bool Back(World w, TutorialCatalog cat)
    {
        if (!Running(w) || w.Tutorial!.Step <= 0) return false;
        int back = Math.Min(w.Tutorial.Step, cat.Steps.Count) - 1;
        while (back > 0 && (!Holds(w, cat.Steps[back].Needs) || (Turning(cat.Steps[back]) && IsDone(w, cat.Steps[back])))) back--;
        w.Tutorial.Step = back;
        return true;
    }

    /// <summary>Fold the coach to a small plate, or open it again.</summary>
    public static void Minimise(World w, bool on) { if (w.Tutorial is { } t) t.Minimised = on; }

    /// <summary>Quit the tutorial: the coach goes and the saga goes on as any other.</summary>
    public static void Quit(World w) { if (w.Tutorial is { } t) { t.Quit = true; t.Minimised = false; } }

    /// <summary>Close the closing card: the tutorial is over.</summary>
    public static void Close(World w) { if (w.Tutorial is { } t) t.Closed = true; }

    /// <summary>Where the player is in the tutorial goes on with them when the year is loaded again to take an act back: undo takes back
    /// the act, not the step read or the place found.</summary>
    public static void Carry(Tutorial? from, World to)
    {
        if (from == null || to.Tutorial is not { } t) return;
        var had = t.Did.ToHashSet(StringComparer.Ordinal);
        t.Did.UnionWith(from.Did); t.Seen.UnionWith(from.Seen); t.Finished.UnionWith(from.Finished); t.Skipped.UnionWith(from.Skipped);
        t.Step = from.Step; t.Minimised = from.Minimised; t.Quit |= from.Quit; t.Closed |= from.Closed;
        if (t.Raiders.Length == 0) t.Raiders = from.Raiders;
        if (t.Motion.Length == 0) t.Motion = from.Motion;
        // an answer taken back is not an answer the mentor may speak of: the report stands to be answered again
        if (!had.Contains(FirstStepsSystem.Report)) t.Did.Remove(FirstStepsSystem.Report);   // nor is it a report answered: the step stands again
        t.Did.RemoveWhere(d => (d.StartsWith("answered:", StringComparison.Ordinal) || d.StartsWith("answer:", StringComparison.Ordinal)) && !had.Contains(d));
    }

    /// <summary>The steps finished, of all.</summary>
    public static int FinishedCount(World w, TutorialCatalog cat) => w.Tutorial is { } t ? cat.Steps.Count(s => t.Finished.Contains(s.Id)) : 0;

    // ---------------- what is set up, so that what the tutorial teaches happens ----------------

    /// <summary>As each year opens (TurnController.BeginTurn): in the first, the raiders are set on the lanes and the motion is moved, so
    /// both are in the year as it is saved and as Undo finds it again. Each is done once.</summary>
    public static void Setup(World w, TutorialCatalog cat, SenateSystem senate)
    {
        if (w.Tutorial is not { } t || !Running(w) || w.Galaxy == null) return;
        t.Rival = cat.Rival; t.Kin = cat.Kin;
        t.Waiting = cat.Reports.Where(r => r.On == "won" && !t.Drawn.ContainsKey(r.Event)).ToDictionary(r => r.Flag, r => r.Event, StringComparer.Ordinal);
        if (t.Outcome == 0 && t.Motion.Length > 0 && w.Motions.FirstOrDefault(m => m.Id == t.Motion) is { Resolved: true } counted) t.Outcome = counted.Passed ? 1 : -1;
        if (w.Motions.LastOrDefault(m => m.Resolved && m.Passed && !m.Vetoed && m.Id != t.Motion && m.TargetId.Length > 0 && m.TargetId == w.Protagonist?.HouseId && Systems.SenateSystem.StrikesKinds.Contains(m.Kind)) is { } struck) t.Struck = struck.Kind;
        Cast(w, RivalFlag, w.House(cat.Rival)?.HeadId ?? ""); Cast(w, KinFlag, Holds(w, "kin") ? cat.Kin : "");
        if (t.Raiders.Length == 0 && cat.RaidersAt.Length > 0 && w.Galaxy.System(cat.RaidersAt) is { } at && !w.Fleets.ContainsKey(RaidersId))
        {
            PirateSystem.Ensure(w);
            var band = w.Fleets[RaidersId] = new Fleet { Id = RaidersId, Name = cat.RaidersName.Length > 0 ? cat.RaidersName : at.Name + " Raiders", OwnerId = PirateSystem.HouseId, SystemId = at.Id, Strength = 1, Readiness = 70 };
            t.Raiders = RaidersId;
            // the chronicle's line names the band and the house it preys on, so it stands under Your house, where the coach's chronicle
            // step sends the player to find it (docs/TUTORIAL.md)
            string prey = w.House(w.Protagonist?.HouseId ?? "")?.Name is { Length: > 0 } hn ? "by the worlds of " + hn : "by the worlds of the Reach";
            w.Log($"{band.Name} came into the lanes at {at.Name}, {prey}: a single hull, and someone was making a living off it.");
        }
        if (t.Motion.Length == 0 && cat.MotionKind.Length > 0 && w.House(cat.MotionBy) != null && w.Protagonist?.HouseId != cat.MotionBy)
            t.Motion = senate.Add(w, cat.MotionBy, cat.MotionKind, cat.MotionTarget).Id;
    }

    /// <summary>The flags the tutorial's reports are cast by: the head of the house behind the raiders, and the one who helped it.</summary>
    public const string RivalFlag = "tutorial_rival", KinFlag = "tutorial_kin";
    private static void Cast(World w, string flag, string id)
    {
        foreach (var c in w.Characters.Values) if (c.Id != id) c.Flags.Remove(flag);
        if (id.Length > 0 && w.Char(id) is { Alive: true } who) who.Flags.Add(flag);
    }

    /// <summary>The tutorial's reports due as this year opens, each once: its flag is raised, and the telling it comes in is named.</summary>
    public static IEnumerable<TutorialReport> Due(World w, TutorialCatalog cat)
    {
        if (!Running(w) || w.Tutorial is not { } t) yield break;
        // the captains fought it as the year turned (left two years, or the Options leave battles to them): no act of the player's says so
        if (w.Battles.Any(b => b.SystemId == cat.RaidersAt && !w.Joined.Any(j => j.SystemId == b.SystemId) && ((b.AttackerId == PirateSystem.HouseId && b.DefenderId == w.Protagonist?.HouseId) || (b.DefenderId == PirateSystem.HouseId && b.AttackerId == w.Protagonist?.HouseId))))
            t.Did.Add(Battle);
        foreach (var r in cat.Reports)
        {
            if (t.Drawn.ContainsKey(r.Event)) continue;
            bool due = r.On.StartsWith("year:", StringComparison.Ordinal) ? int.TryParse(r.On[5..], out int y) && w.Turn == y
                : r.On == "won" ? Won(w)   // won as the year turned: the report opens the year instead of coming in it
                : r.On.StartsWith("after:", StringComparison.Ordinal) && t.Drawn.TryGetValue(r.On[6..], out int at) && w.Turn > at;
            if (!due) continue;
            w.WorldFlags.Add(r.Flag);
            for (int i = 0; i < r.Versions.Count; i++) if (Holds(w, r.Versions[i].If)) { w.WorldCounters[Events.EventEngine.VersionKey(r.Event)] = i; break; }
            yield return r;
        }
    }
    /// <summary>A report has been drawn into the year: if it is the tutorial's own, the year is written down.</summary>
    public static void Drew(World w, TutorialCatalog cat, string eventId)
    { if (Running(w) && cat.Reports.Any(r => r.Event == eventId)) w.Tutorial!.Drawn.TryAdd(eventId, w.Turn); }

    /// <summary>Whether the raiders are the tutorial's own, held where they were set while it runs: they neither roam nor melt away, and
    /// they fight the house's fleet when it comes, though no war stands.</summary>
    public static bool Holds(World w, Fleet f) => f.Id == RaidersId && w.Tutorial is { Quit: false, Closed: false };

    /// <summary>The tutorial's raiders, while they are held.</summary>
    public static Fleet? HeldRaiders(World w) => w.Tutorial is { Quit: false, Closed: false } && w.Fleets.TryGetValue(RaidersId, out var f) && f.Strength > 0 ? f : null;

    /// <summary>Whether the mentor's report is drawn as this year opens: the first year of a tutorial, once.</summary>
    public static bool Opening(World w) => w.Turn == 1 && Running(w) && !w.HasFlag(OpeningFlag);

    /// <summary>The head is spared a death of age while the tutorial runs: a tutorial that loses its player in year two teaches nothing.
    /// The dice are still thrown, so the years after go as they would.</summary>
    public static bool Spared(World w, Character c) => Running(w) && (c.Id == w.ProtagonistId || c.Flags.Contains(RivalFlag) || c.Flags.Contains(KinFlag));
}
