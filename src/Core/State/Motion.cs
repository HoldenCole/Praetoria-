namespace Praetoria.Core.State;

/// <summary>
/// A motion before the Senate (GDD §6.1 "the Senate... voting blocs"; GAP §10 item 2). Proposed by a house, it sits on the docket for a
/// turn — long enough for every house to be lobbied — and is voted on at the end of the next turn by weight (Senate influence, title
/// rank, the chair). Resolved motions stay as history so the chronicle and the screen can show who stood where.
/// </summary>
public sealed class Motion
{
    public string Id { get; set; } = "";
    /// <summary>The motion kind (content/senate/motions.json).</summary>
    public string Kind { get; set; } = "";
    public string ProposerHouseId { get; set; } = "";
    /// <summary>A house id, a region id, or empty — by the kind's target type.</summary>
    public string TargetId { get; set; } = "";
    /// <summary>For a Commission: the office named.</summary>
    public string OfficeId { get; set; } = "";
    /// <summary>For an Act of the Senate: the law and the option moved.</summary>
    public string LawId { get; set; } = "";
    public string LawOption { get; set; } = "";
    /// <summary>For a petition for a rank (docs/TITLES.md, "Rungs that are earned"): the rung asked for.</summary>
    public string TitleId { get; set; } = "";
    public int ProposedTurn { get; set; }
    /// <summary>Struck from the docket by a consul's veto before the vote (ElectionSystem).</summary>
    public bool Vetoed { get; set; }
    /// <summary>Put off a year by the Speaker (docs/LADDER.md, "The chair"). A motion can be held over once.</summary>
    public bool HeldOver { get; set; }
    /// <summary>Moved by a consul from the chair (ConsulSystem; persona playtest, round 2, D-01): it takes no place on the docket and is
    /// heard first.</summary>
    public bool Consular { get; set; }
    /// <summary>What the presiding consul said of it from the chair: +1 for, −1 against, 0 nothing.</summary>
    public int Chair { get; set; }
    public string VetoedBy { get; set; } = "";
    /// <summary>The house at whose asking the proposer moved it (AskAbove.Move), or "". The favour that asking leaves owed is not called
    /// in at this motion's count, since the asker is for it already: it waits for the proposer's own next motion (docs/WEALTH.md).</summary>
    public string MovedFor { get; set; } = "";
    /// <summary>Declared votes: house id → +1 for, −1 against, 0 abstain. Rival houses declare at the vote; the player may declare early.</summary>
    public Dictionary<string, int> Votes { get; set; } = new();
    /// <summary>Lobbying pressure on a house: house id → signed weight added to its lean (positive toward passing).</summary>
    public Dictionary<string, int> Lobby { get; set; } = new();
    /// <summary>What a speech to the motion moved (Speeches, persona playtest, round 1, C-21): house id → signed shift in its lean, and the
    /// reason as the roll call says it ("it heard Marcus Crane speak against it").</summary>
    public Dictionary<string, int> Speech { get; set; } = new();
    public string SpeechSaid { get; set; } = "";
    /// <summary>Votes that were paid for: house id → signed weight added to that house's own lean. A bench does not follow a leader
    /// who was bought, since it was not the bench that was paid (docs/PLAYTHROUGH.md 13).</summary>
    public Dictionary<string, int> Bought { get; set; } = new();
    /// <summary>Who paid: bought house id → the house that paid it.</summary>
    public Dictionary<string, string> BoughtBy { get; set; } = new();
    /// <summary>How the count stood when the year opened, before the chair spoke and the favours were called: what the player was shown.</summary>
    public int ForecastFor { get; set; }
    public int ForecastAgainst { get; set; }
    /// <summary>Why the count came in far from where it stood, in words, or "".</summary>
    public string Swing { get; set; } = "";
    /// <summary>Who has already spent influence lobbying whom this motion: "lobbyist→target".</summary>
    public HashSet<string> Lobbied { get; set; } = new();
    /// <summary>The throne's word on a motion the Senate carried under it (round 2, F-10): "" in the Republic, else "confirmed", "struck",
    /// or "awaits" while the player on the throne has not answered (SenateSystem.ThroneWord).</summary>
    public string Throne { get; set; } = "";
    public bool Resolved { get; set; }
    public bool Passed { get; set; }
    public int ForWeight { get; set; }
    public int AgainstWeight { get; set; }
    public int ResolvedTurn { get; set; }
    /// <summary>On a peace beyond the Reach: what the house that moved the war said before the vote (SenatePeace): "support", "keep" (the
    /// worlds it took kept), "tribute" (the tribute paid to it), "against", or "" (it has said nothing, or was not asked).</summary>
    public string Say { get; set; } = "";
    /// <summary>The motion in words as it stood when it was decided or struck (persona playtest, round 1, C-07): an annulment keeps the
    /// name of the edict it struck, which is gone from the world once it is struck. "" for a motion still open, or one decided before.</summary>
    public string Said { get; set; } = "";
    /// <summary>The roll call (persona playtest, round 1, C-04): each house's seats when it was counted, house id → seats; its vote is in
    /// <see cref="Votes"/>. Empty for a motion still open, or one decided before.</summary>
    public Dictionary<string, int> Seats { get; set; } = new();
    /// <summary>What lay behind a house's vote, for the player's house, written at the count: <see cref="Systems.SenateSystem.MarkKept"/> (its
    /// word, kept), <see cref="Systems.SenateSystem.MarkBroke"/> (its word, broken), <see cref="Systems.SenateSystem.MarkWhipped"/> (turned by
    /// your whip), <see cref="Systems.SenateSystem.MarkBought"/> (its vote bought by you), <see cref="Systems.SenateSystem.MarkStruck"/>
    /// (bought, and the purse came out), <see cref="Systems.SenateSystem.MarkOwed"/> (a favour owed your house), <see cref="Systems.SenateSystem.MarkTraded"/>
    /// (a vote for a vote).</summary>
    public Dictionary<string, string> Marks { get; set; } = new();
    /// <summary>The votes the player's house declared by the head's own act (persona playtest, round 2, C-01): house id → +1, −1, 0. Nothing
    /// but the head changes one: the count, and every command, put it back if anything else moved it (Systems.SenateSystem.KeepDeclared).</summary>
    public Dictionary<string, int> Declared { get; set; } = new();
    /// <summary>The forecast made when the year of the count opened (C-02): the year (0 for none yet), the weight for and against as the
    /// houses leaned then, and each house's stance then (+1, −1, 0). The count is set against it, and the movers named.</summary>
    public int OpenTurn { get; set; }
    public int OpenFor { get; set; }
    public int OpenAgainst { get; set; }
    public Dictionary<string, int> OpenStances { get; set; } = new();
    /// <summary>The leader of a bench set the bench's line on it (C-24): bench id → +1 for, −1 against.</summary>
    public Dictionary<string, int> Lines { get; set; } = new();
    /// <summary>Brought on first by a committee's chair (C-26): counted before the other motions of its session.</summary>
    public bool First { get; set; }
    /// <summary>Withdrawn before the count, its subject gone (C-13): why, in words, or "".</summary>
    public string Withdrawn { get; set; } = "";
    /// <summary>The influence the mover paid to move it, given back if it is withdrawn (C-13).</summary>
    public int Paid { get; set; }
    public bool Open => !Resolved;
}
