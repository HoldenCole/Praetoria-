using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>
/// A scheme against one person (docs/LIFE.md, "Schemes"; the persona playtest, round 1, I-18): someone's agents at work on them, year by
/// year, as a courtship grows. <see cref="Progress"/> climbs each year toward 100, when it comes to its end: it works or it does not, and
/// it may be traced. Each year until then it may be found out. A befriending that works is kept as a hold (<see cref="Held"/>) until it is
/// called in, or one of the two dies.
/// </summary>
public sealed class Scheme
{
    [JsonPropertyName("i")] public string Id { get; set; } = "";
    /// <summary>What it is: <c>discredit</c>, <c>befriend</c> or <c>secret</c> (Systems.SchemeSystem).</summary>
    [JsonPropertyName("k")] public string Kind { get; set; } = "";
    /// <summary>Who schemes: the one whose agents do the work.</summary>
    [JsonPropertyName("o")] public string OwnerId { get; set; } = "";
    [JsonPropertyName("t")] public string TargetId { get; set; } = "";
    [JsonPropertyName("s")] public int Since { get; set; }
    /// <summary>How far it has gone, 0 to 100.</summary>
    [JsonPropertyName("p")] public int Progress { get; set; }
    /// <summary>A hold won by befriending them, in force until called in.</summary>
    [JsonPropertyName("h")] public bool Held { get; set; }
    /// <summary>The year the hold was won.</summary>
    [JsonPropertyName("y")] public int HeldSince { get; set; }
    /// <summary>What the agents were told as they went (Systems.SchemeSteps): the last year they wrote home, how many letters were answered, what the answers added to the chance that it works, and to the chance of being found out or traced.</summary>
    [JsonPropertyName("a")] public int Asked { get; set; }
    [JsonPropertyName("n")] public int Letters { get; set; }
    [JsonPropertyName("e")] public int Edge { get; set; }
    [JsonPropertyName("r")] public int Risk { get; set; }
}
