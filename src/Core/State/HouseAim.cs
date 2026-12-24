namespace Praetoria.Core.State;

/// <summary>
/// The aim of a head of the player's house once the start's own goal is over (docs/GOALS.md, "An aim for each head"), in the spirit of
/// Imperator's missions: chosen from the house as it stands when the head takes the seat (or when the last aim was met), read each year
/// from the world, and done when every step is. What the house stood at when it was chosen is kept (<see cref="Base"/>), so a step such as
/// "raise the house a rank" is measured from where this head began. Serialised with the World; it changes nothing the rules read.
/// </summary>
public sealed class HouseAim
{
    /// <summary>Which aim (<see cref="Presentation.HouseAims"/>): "line", "money", "land", "seat", "rank", "arms", "grow".</summary>
    public string Id { get; set; } = "";
    /// <summary>The head it was chosen for: a new head is given a new one.</summary>
    public string HeadId { get; set; } = "";
    /// <summary>The year it was chosen.</summary>
    public int Since { get; set; }
    /// <summary>What the house stood at when it was chosen: "worlds", "rank", "wealth", "legitimacy", "treasury".</summary>
    public Dictionary<string, int> Base { get; set; } = new();
    /// <summary>The aims this head has already met, so the next is another.</summary>
    public List<string> Done { get; set; } = new();
    /// <summary>The year the last aim was met, and what it was called, for the plate's line "done" in the year after.</summary>
    public int MetTurn { get; set; } = -1;
    public string MetTitle { get; set; } = "";
    /// <summary>The aim just met whose scene has not yet been told (<see cref="Presentation.AimPayoff"/>): it opens the next year. "" else.</summary>
    public string Untold { get; set; } = "";
}

/// <summary>A post of the player's house that a death or a succession emptied (docs/HOUSEHOLD.md, "Posts a death empties"): a seat of the
/// council, a world's governing, or a place in the house's court. Kept until it is filled or <see cref="Systems.Vacancies.Years"/> have gone.</summary>
public sealed class Vacancy
{
    /// <summary>"council" (a role of the council), "governor" (a world's id) or "court" (a position of the house's court).</summary>
    public string Kind { get; set; } = "";
    public string Id { get; set; } = "";
    public int Turn { get; set; }
    /// <summary>Who held it.</summary>
    public string LeftById { get; set; } = "";
    /// <summary>"death", or "seat" when the holder became head of the house.</summary>
    public string Why { get; set; } = "death";
}

/// <summary>What a house is known for since an aim was met (docs/GOALS.md, "When an aim is met"): it brings the house something every year
/// (<see cref="Presentation.AimPayoff.Gain"/>), whoever heads it.</summary>
public sealed class HouseHonour
{
    public string HouseId { get; set; } = "";
    /// <summary>The head who met it, and the year.</summary>
    public string HeadId { get; set; } = "";
    public int Turn { get; set; }
    /// <summary>Which aim (or the start whose own goal it was), and what it was called.</summary>
    public string Aim { get; set; } = "";
    public string Title { get; set; } = "";
}
