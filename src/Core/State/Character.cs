namespace Praetoria.Core.State;

/// <summary>
/// A person in the world (BuildSpec §3). Entities are plain data with composed fields —
/// "composition over deep inheritance". Traits are split per GDD §18 into Nature
/// (constraining, stress-bearing) and Aptitude (gating/flavour). Skills crystallise in the
/// Academy Crucible (§13). Everything here is serialisable; the World is the save.
/// </summary>
public sealed class Character
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string HouseId { get; set; } = "";
    public int Age { get; set; }
    public bool Alive { get; set; } = true;

    /// <summary>"male" / "female" (or "" if unspecified). Used by the dynasty layer for births and
    /// matrilineal/patrilineal succession (GDD §14/§18).</summary>
    public string Sex { get; set; } = "";

    /// <summary>Blood parents, "" if unknown/founder. Carry succession rights (GDD §14 blood ties).</summary>
    public string MotherId { get; set; } = "";
    public string FatherId { get; set; } = "";

    // Career ladder (GDD §13) — resets each generation. V1 tracks: military / stewardship / law.
    public string CareerTrack { get; set; } = "";
    public int CareerRank { get; set; }
    /// <summary>The rank last seen at a year's opening (-1: never seen), and the year it was first seen at it: how long
    /// someone has stood where they stand, so a report about a new robe does not come in its thirteenth year.</summary>
    public int RankSeen { get; set; } = -1;
    public int RankTurn { get; set; }

    // GDD §18 two trait classes.
    public HashSet<string> NatureTraits { get; set; } = new();
    public HashSet<string> AptitudeTraits { get; set; } = new();

    public Dictionary<string, int> Skills { get; set; } = new();

    /// <summary>The six attributes (docs/CHARACTER.md, "Mind and body"), as made in the creator. One not set stands at 5, as every
    /// person of the houses does; <see cref="Systems.AttributeSystem"/> adds what temperament and gifts of birth do to them.</summary>
    public Dictionary<string, int> Attributes { get; set; } = new();
    /// <summary>Gifts of birth, good or ill: Genius, Strong, Sickly and the rest (content/traits, "gifts").</summary>
    public HashSet<string> Gifts { get; set; } = new();

    /// <summary>What the head did that they have not forgotten, and will bring up (docs/EVENTS.md, "They remember").</summary>
    public List<Recalled> Recalls { get; set; } = new();
    public int Stress { get; set; }
    public string Ambition { get; set; } = "";

    /// <summary>
    /// Per-character status flags / armed gates (e.g. "feud", "humiliated"). The engine
    /// arms and clears these via consequences — this is how unscripted storylines chain.
    /// </summary>
    public HashSet<string> Flags { get; set; } = new();

    /// <summary>The rungs of the ladder of offices this person has held, in the order they held them (docs/LADDER.md).</summary>
    public List<string> Cursus { get; set; } = new();

    // ---- a life of one's own (docs/LIFE.md)
    /// <summary>0..100. Age lowers what it can be; wounds, illness and strain lower it; rest restores it. It bears on how long they live.</summary>
    public int Health { get; set; } = 100;
    /// <summary>What this person has done, who has been their friend and their enemy. Kept for the people of the player's house.</summary>
    public Life? Life { get; set; }

    /// <summary>The answers of the head's that showed a nature, oldest first (docs/EVENTS.md, "What they say of you").</summary>
    public List<Acted> Conduct { get; set; } = new();

    /// <summary>What this person is doing about their ambition (docs/AMBITIONS.md). Kept for the people of the player's house.</summary>
    public Pursuit? Pursuit { get; set; }

    /// <summary>The senior who has taken this person up (docs/LADDER.md, "A patron, and a falling out"), or "" if nobody has.</summary>
    public string PatronId { get; set; } = "";

    // ---- personal wealth (docs/WEALTH.md)
    /// <summary>This person's own money, apart from their house's treasury. Negative is debt.</summary>
    public int Purse { get; set; }
    /// <summary>What they did with their money last year, in a line.</summary>
    public string LastSpend { get; set; } = "";
    /// <summary>What they owe the head of their house, lent from the head's own purse (docs/WEALTH.md), and since when.</summary>
    public int OwesHead { get; set; }
    public int OwesSince { get; set; } = -1;
    /// <summary>What the head of the house owes this person, who lent it out of their own purse (docs/WEALTH.md), and since when.</summary>
    public int LentHead { get; set; }
    public int LentSince { get; set; } = -1;
    /// <summary>What this person owes another of the house, who helped them out of a debt.</summary>
    public string OwesKinId { get; set; } = "";
    public int OwesKin { get; set; }
    /// <summary>What they have said shall be done with what is theirs when they die. Null: all of it to the heir.</summary>
    public Will? Will { get; set; }

    // ---- education (docs/EDUCATION.md)
    /// <summary>Learning banked toward the next step in each skill.</summary>
    public Dictionary<string, int> Learning { get; set; } = new();
    /// <summary>The skill this person has set themselves to study. Their own choice; the player chooses only their own.</summary>
    public string Study { get; set; } = "";
    /// <summary>For a child: the course the head has set (arms, forum, counting), or empty to follow their own bent.</summary>
    public string Upbringing { get; set; } = "";
    /// <summary>A paid teacher: 0 none, 1 a good one, 2 the best.</summary>
    public int Tutor { get; set; }

    // ---- found family (docs/HOUSEHOLD.md): people taken into a house they were not born to
    /// <summary>The house this person was born to, when they now live in another. Empty for someone in the house of their birth.</summary>
    public string BornHouseId { get; set; } = "";
    /// <summary>The head who adopted them. An adopted person carries the name and stands in the line as a child of that head.</summary>
    public string AdoptedById { get; set; } = "";
    /// <summary>Whoever has this person under their wing: a mentor, or the head who took them in.</summary>
    public string MentorId { get; set; } = "";
    /// <summary>The turn they joined the house they now live in, or took their mentor.</summary>
    public int JoinedTurn { get; set; }

    public int Skill(string key) => Skills.TryGetValue(key, out var v) ? v : 0;
}

/// <summary>An answer that showed a nature: when, which, and to which report.</summary>
public sealed class Acted
{
    public int Turn { get; set; }
    public string Way { get; set; } = "";
    public string Event { get; set; } = "";
}

/// <summary>An answer of the head's that somebody keeps: when, in which report, how far it moved them, what the chronicle wrote of it, the line
/// they will bring it up with, and the report and year they did ("" for not yet).</summary>
public sealed class Recalled
{
    public int Turn { get; set; }
    public string Event { get; set; } = "";
    public int By { get; set; }
    public string Line { get; set; } = "";
    public string Says { get; set; } = "";
    public string Told { get; set; } = "";
}
