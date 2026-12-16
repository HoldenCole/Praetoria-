using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>
/// A scheme of another house against the player's found out (docs/LIFE.md, "Schemes"; the persona playtest, round 2, E-04): who set the
/// agents, at whom, what they were after and what they were near, and the year it was found. It waits a year on the player's answer (expose
/// it in the Senate, buy the witness, answer in kind, let it be known you know), as a question of the year.
/// </summary>
public sealed class SchemeFound
{
    [JsonPropertyName("i")] public string Id { get; set; } = "";
    [JsonPropertyName("o")] public string OwnerId { get; set; } = "";
    [JsonPropertyName("oh")] public string OwnerHouseId { get; set; } = "";
    [JsonPropertyName("t")] public string TargetId { get; set; } = "";
    [JsonPropertyName("k")] public string Kind { get; set; } = "";
    [JsonPropertyName("y")] public int Turn { get; set; }
    /// <summary>Found at its end, when it had done its work (a secret dug up, a story put about), or before it.</summary>
    [JsonPropertyName("w")] public bool Worked { get; set; }
    /// <summary>For a secret: the deed of the house it was near or found (an <see cref="OfficeDeed.Id"/>), or "".</summary>
    [JsonPropertyName("d")] public string DeedId { get; set; } = "";
    /// <summary>"" while it waits; then the answer given ("expose", "buy", "kind", "known") or "lapsed".</summary>
    [JsonPropertyName("a")] public string Answer { get; set; } = "";
}

/// <summary>
/// A slight dealt to the head, or to one of the head's close family, by one of another house, waiting a year on the answer (docs/ALIVE_PLAN.md,
/// item 1, "Answering a rival"): in kind, before the Senate, by a gift that shames, or let go, and each read by the rest of the Reach.
/// </summary>
public sealed class SlightDealt
{
    [JsonPropertyName("b")] public string ById { get; set; } = "";
    [JsonPropertyName("t")] public string ToId { get; set; } = "";
    [JsonPropertyName("y")] public int Turn { get; set; }
    /// <summary>The deed as the chronicle wrote it, in the third person.</summary>
    [JsonPropertyName("d")] public string Deed { get; set; } = "";
    /// <summary>"" while it waits; then the answer given ("kind", "senate", "gift", "let") or "lapsed".</summary>
    [JsonPropertyName("a")] public string Answer { get; set; } = "";
    /// <summary>The year the head answered it; 0 while it waits or when it lapsed. One slight is asked a year, so another waits no longer
    /// once one is answered (the playthrough, a new man's year 3: three slights were asked one after another).</summary>
    [JsonPropertyName("n")] public int AnsweredIn { get; set; }
}

/// <summary>
/// A defensive pact between two houses (docs/MILITARY.md, "Pacts between houses"; the persona playtest, round 2, E-11): for ten years, when
/// either is attacked, or asked to give up a world or a province, the other is asked to join. A refusal breaks it. One pact a house.
/// </summary>
public sealed class HousePact
{
    [JsonPropertyName("i")] public string Id { get; set; } = "";
    [JsonPropertyName("a")] public string A { get; set; } = "";
    [JsonPropertyName("b")] public string B { get; set; } = "";
    [JsonPropertyName("s")] public int Since { get; set; }
    [JsonPropertyName("u")] public int Until { get; set; }
    /// <summary>The year it ended before its time, and how ("refused", "war"); 0 and "" while it stands.</summary>
    [JsonPropertyName("e")] public int Ended { get; set; }
    [JsonPropertyName("h")] public string How { get; set; } = "";
    /// <summary>The call to arms waiting on the player's answer: the house attacked, the one that attacked it, and the year; "" when none.</summary>
    [JsonPropertyName("cd")] public string CallDefender { get; set; } = "";
    [JsonPropertyName("ca")] public string CallAggressor { get; set; } = "";
    [JsonPropertyName("cy")] public int CallTurn { get; set; }
    public bool Stands(int turn) => Ended == 0 && turn <= Until;
    public bool Has(string houseId) => A == houseId || B == houseId;
    public string Other(string houseId) => A == houseId ? B : A;
}
