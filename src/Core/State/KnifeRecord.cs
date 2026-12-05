namespace Praetoria.Core.State;

/// <summary>A knife sent, where it touched the player's house: the head's own order, or one sent at someone of the house (docs/EVENTS.md,
/// "The big moments"). The chronicle says it in a line; the year's moments read it from here to give it a card with faces: an attempt on
/// the head's wife, the head's own knife finding its mark or traced home. <see cref="Systems.Knives.Note"/> writes it; the last twenty
/// are kept.</summary>
public sealed class KnifeRecord
{
    /// <summary>The year it is written under: the year that ended as the year turned (<see cref="World.YearOfRecord"/>).</summary>
    public int Year { get; set; }
    /// <summary>Who sent it, and their house as it was then.</summary>
    public string ActorId { get; set; } = "";
    public string ActorHouseId { get; set; } = "";
    /// <summary>At whom, and their house as it was then.</summary>
    public string TargetId { get; set; } = "";
    public string TargetHouseId { get; set; } = "";
    /// <summary>It was the player's own order.</summary>
    public bool ByPlayer { get; set; }
    public bool Killed { get; set; }
    /// <summary>The trail led back to who sent it (a knife that misses always does).</summary>
    public bool Traced { get; set; }
    /// <summary>The one it was sent at was the head of their house when it came.</summary>
    public bool TargetWasHead { get; set; }
    /// <summary>The dead it was sent for, when it was sent for blood owed between the houses (docs/FEUD.md); "" otherwise.</summary>
    public string For { get; set; } = "";
}
