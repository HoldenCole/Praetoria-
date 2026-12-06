namespace Praetoria.Core.State;

/// <summary>One named sum the year's turn moved in the player's treasury or the head's purse (docs/MONEY.md, "Every credit named"):
/// a court's award, an inheritance, tribute, prizes, what one of the house put in or took out of their own will. The system that moves
/// the money names it as it does so, while the year's turn is watched (Presentation.TurnStages.Note), so last year's turn besides opens
/// into who and what, not only into the part of the turn. The year's entries are kept until the next but one year opens.</summary>
public sealed class BookEntry
{
    /// <summary>The year whose turn moved it (the year the head ended).</summary>
    public int Turn { get; set; }
    /// <summary>"treasury" or "purse".</summary>
    public string Account { get; set; } = "";
    /// <summary>The part of the turn it was moved in (Presentation.TurnStages.Parts, or "rest").</summary>
    public string Part { get; set; } = "";
    /// <summary>What it was, in words, with who: "By order of the court, from House Thalen".</summary>
    public string What { get; set; } = "";
    /// <summary>By how much: single credits for the treasury, the books' hundreds for the purse (as each is kept).</summary>
    public long By { get; set; }
}
