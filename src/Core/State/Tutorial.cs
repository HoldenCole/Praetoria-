namespace Praetoria.Core.State;

/// <summary>
/// The tutorial (docs/TUTORIAL.md): a saga begun from "Learn to play" on the title screen, with a coach on the real screen who takes the
/// player through the game one step at a time. What is kept here is where the player is and what they have really done since it began:
/// the acts done by their own hand (<see cref="Did"/>) and the windows, tabs and places they have opened (<see cref="Seen"/>). Which step
/// those finish is read from the content each time (<see cref="Systems.TutorialSystem"/>), so a loaded game goes on where it was.
/// Serialised with the World; null in every other saga.
/// </summary>
public sealed class Tutorial
{
    /// <summary>The step the coach is on, from 0; the count of steps when every step is behind the player (the closing card).</summary>
    public int Step { get; set; }
    /// <summary>What the player has done by their own hand since the tutorial began: "report", "vote", "fleet", "buy", "build", "law",
    /// "venture", "battle", "whip", "save".</summary>
    public HashSet<string> Did { get; set; } = new();
    /// <summary>The windows and tabs the player has opened ("character", "house:ledger"), and the places the client marks: "map" (a world
    /// picked on the map), "fleet" (a fleet of the house picked), "odds" (a fleet's odds read in its order bar), "brief" (the year in brief).</summary>
    public HashSet<string> Seen { get; set; } = new();
    /// <summary>The steps the player has finished, by id, whether by doing what they asked or by pressing on.</summary>
    public HashSet<string> Finished { get; set; } = new();
    /// <summary>The steps the player skipped, by id.</summary>
    public HashSet<string> Skipped { get; set; } = new();
    /// <summary>The coach is folded to a small plate; it keeps its place and opens again at a click.</summary>
    public bool Minimised { get; set; }
    /// <summary>The player quit the tutorial: the coach is gone and the saga goes on as any other.</summary>
    public bool Quit { get; set; }
    /// <summary>The player closed the closing card: the tutorial is over and the saga goes on as any other.</summary>
    public bool Closed { get; set; }
    /// <summary>The raiders the tutorial set on the lanes for the player's first battle (their fleet id), once placed.</summary>
    public string Raiders { get; set; } = "";
    /// <summary>The tutorial's own reports that have been drawn, by event id, and the year each came.</summary>
    public Dictionary<string, int> Drawn { get; set; } = new();
    /// <summary>The reports that wait on the raiders being beaten: the world flag that draws each, and its event.</summary>
    public Dictionary<string, string> Waiting { get; set; } = new();
    /// <summary>How the tutorial's motion was counted: 1 carried, -1 lost, 0 not yet.</summary>
    public int Outcome { get; set; }
    /// <summary>The kind of the last motion that carried against the player's house while the tutorial ran ("recall"), or "".</summary>
    public string Struck { get; set; } = "";
    /// <summary>The house behind the raiders, and the one of the player's house who helped it (docs/TUTORIAL.md, "The affair").</summary>
    public string Rival { get; set; } = "";
    public string Kin { get; set; } = "";
    /// <summary>The motion the tutorial put before the Senate for the player's first vote, once moved.</summary>
    public string Motion { get; set; } = "";
}
