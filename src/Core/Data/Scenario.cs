using Praetoria.Core.State;

namespace Praetoria.Core.Data;

/// <summary>
/// A starting situation loaded from data (BuildSpec §2 — content-bearing setup is data-driven
/// from line one). For Milestone 1 this is the Academy Crucible cohort: the protagonist and the
/// rival-house heirs, with their seeded bonds. <see cref="WorldBuilder"/> turns it into a World.
/// </summary>
public sealed class Scenario
{
    public string Id { get; init; } = "";
    public string ProtagonistId { get; init; } = "";
    public string Era { get; init; } = "fractured_stars";
    /// <summary>The run opens with the Academy year (docs/ACADEMY.md): the protagonist is a cadet of sixteen and the world waits.</summary>
    public bool Academy { get; init; }
    /// <summary>A fixture for tests and tools, not offered on the title screen.</summary>
    public bool Hidden { get; init; }
    /// <summary>The start of a written story (docs/CAMPAIGNS.md): offered among the campaigns on the title, not among the open starts.</summary>
    public bool Campaign { get; init; }
    /// <summary>Houses at war as the start opens, in pairs, the one that declared it first.</summary>
    public IReadOnlyList<(string A, string B)> Wars { get; init; } = Array.Empty<(string, string)>();
    public IReadOnlyList<House> Houses { get; init; } = Array.Empty<House>();
    public IReadOnlyList<Character> Characters { get; init; } = Array.Empty<Character>();
    public IReadOnlyList<Relationship> Relationships { get; init; } = Array.Empty<Relationship>();

    /// <summary>Starting holdings (GDD §17 — "one barony = one modest holding"). Owned by houses.</summary>
    public IReadOnlyList<Holding> Holdings { get; init; } = Array.Empty<Holding>();

    /// <summary>Starting fleets (GDD §8 — a house fleet, or an office fleet the house commands by its post).</summary>
    public IReadOnlyList<Fleet> Fleets { get; init; } = Array.Empty<Fleet>();

    /// <summary>Starting ventures (GDD §17 businesses) — what a landless house lives on.</summary>
    public IReadOnlyList<Business> Businesses { get; init; } = Array.Empty<Business>();

    /// <summary>The galaxy this scenario is played on (GDD §19), resolved from its "galaxy" id at load; null = no map.</summary>
    public Galaxy.Galaxy? Galaxy { get; init; }

    /// <summary>How the protagonist came to where the start finds them, in a paragraph spoken to the player: "How you came here" on
    /// the You window (the persona playtest, B-17). "" for a start that writes none.</summary>
    public string Came { get; init; } = "";
    /// <summary>A start aboard somebody else's ship (docs/RANKS.md): the ship, and whose it is.</summary>
    public string BerthShip { get; init; } = ""; public string BerthCaptain { get; init; } = "";

    /// <summary>Why each opening regard stands where it does, keyed by <see cref="WhyKey"/>: the opening note's words in place of "where
    /// things stood when your story began" (B-17).</summary>
    public IReadOnlyDictionary<string, string> OpeningWhy { get; init; } = new Dictionary<string, string>();

    /// <summary>Whose child someone of the start is, in words, for a person whose parents the record does not hold (B-17): the kin word
    /// says it in place of "parentage unrecorded".</summary>
    public IReadOnlyDictionary<string, string> Parentage { get; init; } = new Dictionary<string, string>();

    /// <summary>How many years a head of the start has held the seat before it opens ("headSince"), so their life says when they took it,
    /// and the graveside how long they held it (the Old Lion playthrough, 2026-12-16: "dead at 72", and not "head for 49 years").</summary>
    public IReadOnlyDictionary<string, int> HeadSince { get; init; } = new Dictionary<string, int>();

    /// <summary>The key of an opening regard in <see cref="OpeningWhy"/>.</summary>
    public static string WhyKey(string fromId, string toId) => fromId + ">" + toId;

    /// <summary>The protagonist as the start writes them, or null.</summary>
    public Character? Protagonist => Characters.FirstOrDefault(c => c.Id == ProtagonistId);

    /// <summary>How old the protagonist is when the saga opens, as the world will have it: a start at the Academy enters its cadet at
    /// <see cref="Systems.AcademySystem.EntryAge"/>, whatever the file says. The title's start card, its words and the creator all read this,
    /// so they give the age the game then plays (docs/STEAM_REVIEW.md, item 8: the card said 17 and its words sixteen).</summary>
    public int AgeAtStart => Academy ? Systems.AcademySystem.EntryAge : Protagonist?.Age ?? 0;
}
