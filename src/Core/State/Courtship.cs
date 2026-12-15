namespace Praetoria.Core.State;

/// <summary>
/// A courtship in progress (docs/MARRIAGE.md). Outgoing: someone of the player's house is courting someone of another. Incoming:
/// another house has asked for one of the player's kin and the head has not answered. Two numbers decide it: what the courted
/// person feels (<see cref="Favour"/>) and what their family thinks of the match (<see cref="Consent"/>). Plain data, saved with the world.
/// </summary>
public sealed class Courtship
{
    public string Id { get; set; } = "";
    /// <summary>The one who asks. Of the player's house unless <see cref="Incoming"/>.</summary>
    public string SuitorId { get; set; } = "";
    /// <summary>The one asked for.</summary>
    public string TargetId { get; set; } = "";
    /// <summary>A suit from another house for one of the player's kin. The head accepts or refuses it.</summary>
    public bool Incoming { get; set; }
    public int Since { get; set; }
    /// <summary>0..100: what the courted person feels for the suitor.</summary>
    public int Favour { get; set; }
    /// <summary>0..100: how willing the courted person's family is.</summary>
    public int Consent { get; set; }
    /// <summary>Another suitor for the same hand, or empty.</summary>
    public string RivalId { get; set; } = "";
    /// <summary>0..100: how far the rival's suit has got. At <c>RivalWinsAt</c>, and ahead of yours, the rival is accepted.</summary>
    public int RivalStanding { get; set; }
    /// <summary>The suitor's own doing: the protagonist's suit, or one of the house who chose for themselves. A suit that is not
    /// their own was arranged for them by the head.</summary>
    public bool Own { get; set; } = true;
    /// <summary>0..100: what the house's own member thinks of a match the head arranged for them. 100 where it is their own.</summary>
    public int Wish { get; set; } = 100;
    /// <summary>The turn one of the house asked the head's leave to marry, or -1.</summary>
    public int AskingSince { get; set; } = -1;
    /// <summary>The head has told the one who asked leave to marry to wait: it can be said once, and the wait begins again.</summary>
    public bool ToldToWait { get; set; }
    /// <summary>The head forbade it, and they have not given it up.</summary>
    public bool Forbidden { get; set; }
    /// <summary>The turn the rival appeared. Their suit does not advance in that same year.</summary>
    public int RivalSince { get; set; } = -1;
    /// <summary>The turn something was last done for this courtship. One act a year.</summary>
    public int ActedTurn { get; set; } = -1;
    /// <summary>The turn the match was last put to the family and refused. They answer once a year.</summary>
    public int AskedTurn { get; set; } = -1;
    /// <summary>The families have agreed; one of the two is still a child. They wed when both are of age.</summary>
    public bool Betrothed { get; set; }
    /// <summary>The terms agreed at a betrothal: "none", "customary" or "rich".</summary>
    public string Dowry { get; set; } = "customary";
    /// <summary>The terms agreed at a betrothal: the house whose name the children carry, or empty for custom.</summary>
    public string ChildrenTo { get; set; } = "";
    /// <summary>The customary dowry of this match, in the books' hundreds, set once on the day the match was first offered and held to
    /// the wedding, so the offer, the terms, the payment and the chronicle say one figure (the persona playtest, round 2, M-01: "2,200 /
    /// 2,300", "3,800 / 3,900 / 4,300"). 0 until it is set (a save from before it was kept sets it at the next year's turn).</summary>
    public int DowrySum { get; set; }
    /// <summary>The year <see cref="DowrySum"/> was set.</summary>
    public int DowrySetIn { get; set; }
    /// <summary>The year's acts given to the suit, in the order done: "act:year:telling" ("gift:12:2"), the telling being which of the
    /// act's lines the chronicle used (1 for a rival undercut that was traced). Read by the proposal and the wedding day, which remember
    /// them (Presentation.SuitScenes). Empty in a save from before they were kept.</summary>
    public List<string> Acts { get; set; } = new();
    /// <summary>How the family first weighed the match, as last counted (CourtshipSystem.StartConsent): when what it is made of moves (a
    /// house risen in rank, the suitor's own rank, what the two heads think of each other), the family's yes moves by as much (the
    /// politician's D4: "rank and a seat never moved the family's yes"). -1 in a save from before it was kept: set at the next turn.</summary>
    public int Weighed { get; set; } = -1;
}

/// <summary>
/// A marriage as something that goes on (docs/MARRIAGE.md): how it was made, what was agreed, and how warm it is now. The bond
/// itself is still the pair of Marriage edges in the relationship graph; this record is made for every such pair, however the
/// marriage came about.
/// </summary>
public sealed class Marriage
{
    public string A { get; set; } = "";
    public string B { get; set; } = "";
    public int Since { get; set; }
    /// <summary>0..100. Warm marriages bear more children and ease their partners; cold ones do the opposite; at the bottom the couple live apart.</summary>
    public int Warmth { get; set; } = 50;
    /// <summary>"love", "advantage" (courted, but the family's choice more than the person's) or "arranged".</summary>
    public string Kind { get; set; } = "arranged";
    /// <summary>The house whose name the children carry by the contract, or empty for custom.</summary>
    public string ChildrenTo { get; set; } = "";
    /// <summary>Credits that passed with the bride, and the house that paid them.</summary>
    public int Dowry { get; set; }
    /// <summary>What the contract said the dowry was to be. More than <see cref="Dowry"/> when the bride's house could not raise it all.</summary>
    public int DowryAgreed { get; set; }
    public string DowryFrom { get; set; } = "";
    /// <summary>The terms the dowry was agreed on: "none", "customary" or "rich" ("" in a save from before they were kept). A rich dowry makes
    /// the houses closer kin (Systems.LastingRegard).</summary>
    public string DowryLevel { get; set; } = "";
    /// <summary>They live apart. No children come of it until they are reconciled.</summary>
    public bool Estranged { get; set; }
    /// <summary>The turn the marriage was last tended by the player.</summary>
    public int TendedTurn { get; set; } = -1;
    public bool Has(string id) => A == id || B == id;
    public string Other(string id) => A == id ? B : A;
}
