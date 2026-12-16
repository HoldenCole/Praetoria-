namespace Praetoria.Core.State;

/// <summary>
/// A war with a nation beyond the Reach, kept as a record once it is begun and after it ends (docs/BEYOND.md, "Wars beyond in the record";
/// round 1, D-12): whose war it was, who moved it, the tally each year, the battles, the worlds taken and held, and how it ended. The
/// house's "Your wars" lists these beside its wars with other houses (the war gamer's W-13: "neither the Senate's war beyond nor my own war
/// on the Vashti is listed once it ended").
/// </summary>
public sealed class BeyondWar
{
    public string NationId { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>The turn it began, as the nation's war is dated ("since year 6").</summary>
    public int Since { get; set; }
    /// <summary>The turn it ended; 0 while it stands. <see cref="EndedAtTurn"/>: it ended as the year turned, and is written under the year that closed.</summary>
    public int Ended { get; set; }
    public bool EndedAtTurn { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int EndedYear => EndedAtTurn ? Math.Max(1, Ended - 1) : Ended;
    /// <summary>Whose war it was: "" the Reach's (voted, or begun by the nation), or the id of the house whose own war it was.</summary>
    public string WarOf { get; set; } = "";
    /// <summary>The house that moved it in the Senate; "" if none did.</summary>
    public string MovedBy { get; set; } = "";
    /// <summary>The nation held worlds on the map: every house of the Reach was its enemy.</summary>
    public bool OnMap { get; set; }
    /// <summary>The houses whose fleets fought it, in order of their battles: each house's battles fought and won.</summary>
    public Dictionary<string, int> Fought { get; set; } = new();
    public Dictionary<string, int> Won { get; set; } = new();
    /// <summary>How it ended: the nation's peace in a word ("client", "tribute", "territory", "white", "ceded", "paid", "bought"), the
    /// tally at the end, and the chronicle's line of it (which names any sum paid).</summary>
    public string Peace { get; set; } = "";
    public int ScoreReach { get; set; }
    public int ScoreNation { get; set; }
    public string Ending { get; set; } = "";
    /// <summary>Its account by year, written as each year turns.</summary>
    public List<BeyondYear> Years { get; set; } = new();
    /// <summary>Every change of its tally, in order (round 2, H-11).</summary>
    public List<TallyEvent> Events { get; set; } = new();

    public bool Standing => Ended == 0;
    /// <summary>How it went for the Reach: 1 won (the nation made a client, paying tribute, or the Reach's own taken back), −1 lost (the
    /// Reach paid, or the nation kept what it took), 0 a white peace; a peace bought, by either side, and one with no terms recorded, by
    /// the tally at the end.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Outcome => Peace switch { "client" or "tribute" or "territory" => 1, "paid" or "ceded" => -1, "white" => 0, _ => Math.Sign(ScoreReach - ScoreNation) };
    /// <summary>Was this war the house's: its own war, or the Reach's when the house was in it (the nation on the map, the house's fleets
    /// fought it, or the house moved it).</summary>
    public bool Of(string houseId) => WarOf.Length > 0 ? WarOf == houseId : OnMap || Fought.ContainsKey(houseId) || MovedBy == houseId;
}

/// <summary>One year of a war beyond: the tally at its close, the battles fought on the map that year, and the worlds each side held of
/// the other's; and, as they stood, each house's battles fought and won in the war so far (so a year's own can be told).</summary>
public sealed class BeyondYear
{
    public int Turn { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int Year => Math.Max(1, Turn - 1);
    public int ScoreReach { get; set; }
    public int ScoreNation { get; set; }
    public int Battles { get; set; }
    public int WonByReach { get; set; }
    /// <summary>Worlds of the nation's held by houses of the Reach, and worlds of the Reach held by the nation.</summary>
    public int Taken { get; set; }
    public int Held { get; set; }
    public Dictionary<string, int> Fought { get; set; } = new();
    public Dictionary<string, int> Won { get; set; } = new();
}

/// <summary>One change of a war's tally beyond the Reach, where it happened (round 2, H-11: "give one line per change in the tally: 'Raid on
/// Cinderfall, 2 to them', 'Battle at The Veil, 3 to them'"): what it was, where, by whom, the points each way, and the tally after it. The
/// tally's change in a year is the sum of its events.</summary>
public sealed class TallyEvent
{
    /// <summary>The year it is written under, as the chronicle dates it.</summary>
    public int Year { get; set; }
    /// <summary>"battle", "raid", "sack", "world", "capital", "sweep", "beaten" (an invasion's host gone or spent).</summary>
    public string What { get; set; } = "";
    public string Place { get; set; } = "";
    /// <summary>The house of the Reach whose fleets did it or suffered it; "" for none named.</summary>
    public string By { get; set; } = "";
    public int Reach { get; set; }
    public int Nation { get; set; }
    public int ReachAfter { get; set; }
    public int NationAfter { get; set; }
    /// <summary>The Reach's side won it (a battle, a world): it scored for the Reach.</summary>
    public bool ForReach => Reach > 0;
}
