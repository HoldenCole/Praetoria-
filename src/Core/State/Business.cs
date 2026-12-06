namespace Praetoria.Core.State;

/// <summary>
/// A venture a house owns that is not land (GDD §17, §19 "smaller houses that control smaller things"): a trading
/// company, a mining concern, a shipping line, a bank. It sits in a system, pays its owner by its <see cref="Kind"/>'s
/// definition and its <see cref="Level"/>, and pays a charter to whoever holds the planet there. Landless houses live
/// on these; great houses stack them on their worlds. Plain data; the World is the save.
/// </summary>
public sealed class Business
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>Owning house id.</summary>
    public string OwnerId { get; set; } = "";

    /// <summary>Definition id in the business catalog (trading_company, mining_concern, …).</summary>
    public string Kind { get; set; } = "";

    /// <summary>The system it operates in.</summary>
    public string SystemId { get; set; } = "";

    /// <summary>1..the definition's max level. Yield, upkeep and charter scale with it.</summary>
    public int Level { get; set; } = 1;

    /// <summary>Turn it was founded (0 for seeded ventures).</summary>
    public int Founded { get; set; }

    /// <summary>The company it has been incorporated into (docs/ECONOMY_MARKET.md stage C), or "" while a house owns it outright.
    /// A company's venture pays the company, not the house; <see cref="OwnerId"/> is then the house that controls the company.</summary>
    public string CompanyId { get; set; } = "";

    /// <summary>The turn until which an offer of it stands (0 = never offered): a steward waits for the answer, and does not offer the same house twice.</summary>
    /// <summary>The member of the house who founded it with their own money, or a stake they asked for (docs/AMBITIONS.md).</summary>
    public string FounderId { get; set; } = "";
    /// <summary>The member of the owning house whose own it is (docs/WEALTH.md "A venture of one's own"): what it earns is theirs,
    /// it is not sold without them, and it goes as they leave it. "" while it is simply the house's.</summary>
    public string HeldById { get; set; } = "";

    public int OfferedUntil { get; set; }

    /// <summary>The years running in which it has earned nothing or lost money (docs/ECONOMY_MARKET.md, "A venture can fail").
    /// Three, and it is wound up.</summary>
    public int LosingYears { get; set; }
    /// <summary>What it earned when it was last judged, as the year turned, at that year's prices (in the books' hundreds), and the turn it
    /// was judged in (-1 = never): the record the card sets beside this year's earnings, so "+700 a year" and "2 years without a profit"
    /// are told apart (docs/PERSONA_PLAYTEST.md, round 1, K-05).</summary>
    public int LastEarned { get; set; }
    public int LastJudged { get; set; } = -1;
    /// <summary>What its line stood on when it was last judged: its level, the wars and the spiking goods of the Reach, its world's
    /// prosperity, a war over its world, the embargo, its charter and the raiders on its lanes (Economy.VentureFacts): so the card says
    /// why it earns otherwise now (the persona loop, round 2, K-03). Empty before it has been judged.</summary>
    public Dictionary<string, int> LastFacts { get; set; } = new();
}
