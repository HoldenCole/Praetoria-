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
    public const string Battle = "battle", Whip = "whip", Save = "save", Heir = "heir";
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
        w.Tutorial!.Did.Add(kind);
    }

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
                : d.StartsWith("year:", StringComparison.Ordinal) && int.TryParse(d[5..], out var y) && w.Turn >= y) return true;
        }
        return false;
    }

    /// <summary>Whether the coach may go on from the step it is on: a step that is only read, or one whose ask is done.</summary>
    public static bool CanGoOn(World w, TutorialCatalog cat) => Current(w, cat) is { } s && (Reading(s) || IsDone(w, s));

    /// <summary>On to the next step, when the one the coach is on is read or done. True when it moved.</summary>
    public static bool GoOn(World w, TutorialCatalog cat)
    {
        if (Current(w, cat) is not { } s || !(Reading(s) || IsDone(w, s))) return false;
        w.Tutorial!.Finished.Add(s.Id); w.Tutorial.Skipped.Remove(s.Id); w.Tutorial.Step++;
        return true;
    }

    /// <summary>Skip the step the coach is on: it is left undone, and the coach goes on to the next.</summary>
    public static bool Skip(World w, TutorialCatalog cat)
    {
        if (Current(w, cat) is not { } s) return false;
        w.Tutorial!.Skipped.Add(s.Id); w.Tutorial.Step++;
        return true;
    }

    /// <summary>Back to the step before, to read it again.</summary>
    public static bool Back(World w, TutorialCatalog cat)
    {
        if (!Running(w) || w.Tutorial!.Step <= 0) return false;
        w.Tutorial.Step = Math.Min(w.Tutorial.Step, cat.Steps.Count) - 1;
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
        t.Did.UnionWith(from.Did); t.Seen.UnionWith(from.Seen); t.Finished.UnionWith(from.Finished); t.Skipped.UnionWith(from.Skipped);
        t.Step = from.Step; t.Minimised = from.Minimised; t.Quit |= from.Quit; t.Closed |= from.Closed;
        if (t.Raiders.Length == 0) t.Raiders = from.Raiders;
        if (t.Motion.Length == 0) t.Motion = from.Motion;
    }

    /// <summary>The steps finished, of all.</summary>
    public static int FinishedCount(World w, TutorialCatalog cat) => w.Tutorial is { } t ? cat.Steps.Count(s => t.Finished.Contains(s.Id)) : 0;

    // ---------------- what is set up, so that what the tutorial teaches happens ----------------

    /// <summary>As each year opens (TurnController.BeginTurn): in the first, the raiders are set on the lanes and the motion is moved, so
    /// both are in the year as it is saved and as Undo finds it again. Each is done once.</summary>
    public static void Setup(World w, TutorialCatalog cat, SenateSystem senate)
    {
        if (w.Tutorial is not { } t || !Running(w) || w.Galaxy == null) return;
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

    /// <summary>Whether the raiders are the tutorial's own, held where they were set while it runs: they neither roam nor melt away, and
    /// they fight the house's fleet when it comes, though no war stands.</summary>
    public static bool Holds(World w, Fleet f) => f.Id == RaidersId && w.Tutorial is { Quit: false, Closed: false };

    /// <summary>The tutorial's raiders, while they are held.</summary>
    public static Fleet? HeldRaiders(World w) => w.Tutorial is { Quit: false, Closed: false } && w.Fleets.TryGetValue(RaidersId, out var f) && f.Strength > 0 ? f : null;

    /// <summary>Whether the mentor's report is drawn as this year opens: the first year of a tutorial, once.</summary>
    public static bool Opening(World w) => w.Turn == 1 && Running(w) && !w.HasFlag(OpeningFlag);

    /// <summary>The head is spared a death of age while the tutorial runs: a tutorial that loses its player in year two teaches nothing.
    /// The dice are still thrown, so the years after go as they would.</summary>
    public static bool Spared(World w, Character c) => Running(w) && c.Id == w.ProtagonistId;
}
