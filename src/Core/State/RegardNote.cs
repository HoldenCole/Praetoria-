using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>
/// One cause of what one person thinks of another (docs/QOL_PLAYTEST.md, item 12: "a rival at −56 shows two reasons that make 6 of
/// it"). Kept by <see cref="Systems.RegardBook"/> for what anyone thinks of the people of the player's house: every rule that moves a
/// regard names its cause, and the notes of a pair with what came before them add up to the figure. One note a cause (and a detail,
/// such as the report or the old head it came from) for each pair: a cause met again moves the same note. The names in the save are
/// short, as there can be some hundreds of them.
/// </summary>
public sealed class RegardNote
{
    /// <summary>Who holds the regard.</summary>
    [JsonPropertyName("f")] public string FromId { get; set; } = "";
    /// <summary>Whom it is held of.</summary>
    [JsonPropertyName("t")] public string ToId { get; set; } = "";
    /// <summary>The kind of cause (<see cref="Systems.RegardBook"/>'s constants).</summary>
    [JsonPropertyName("c")] public string Cause { get; set; } = "";
    /// <summary>What the cause is about, where one kind of cause has many: the report's id for one answered, the old head's id for a
    /// regard handed down. Empty for most.</summary>
    [JsonPropertyName("d")] public string Detail { get; set; } = "";
    /// <summary>What of the regard this cause makes now.</summary>
    [JsonPropertyName("a")] public int Amount { get; set; }
    /// <summary>The year it first moved the regard, and the year it last did.</summary>
    [JsonPropertyName("s")] public int Since { get; set; }
    [JsonPropertyName("y")] public int Turn { get; set; }
    /// <summary>How many times it has moved it.</summary>
    [JsonPropertyName("n")] public int Times { get; set; }
    /// <summary>What was done, deed by deed, for a cause whose deeds are told one by one (a slight, a visit): the year and the words, the
    /// latest last, at most <see cref="Systems.RegardBook.DeedsKept"/> (docs/LIFE.md, "Why they think it"). Null for most.</summary>
    [JsonPropertyName("w")] public List<RegardDeed>? Deeds { get; set; }
}

/// <summary>One deed behind a note: the year it was done, and what it was in a sentence ("Lucius Aurelian had your name left off the
/// list for the consul's dinner.").</summary>
public sealed class RegardDeed
{
    [JsonPropertyName("y")] public int Turn { get; set; }
    [JsonPropertyName("x")] public string Text { get; set; } = "";
}
