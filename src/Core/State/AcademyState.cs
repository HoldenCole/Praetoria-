namespace Praetoria.Core.State;

/// <summary>
/// The Academy year (docs/ACADEMY.md; the owner's direction): a prologue apart from the world. A cadet enters at sixteen, spends a year
/// of four terms among the cohort, and graduates into the Reach at seventeen. While <see cref="Active"/> the world does not turn: no
/// Senate, no fleets, no economy, no world commands — only the Academy's own events, studies and lessons. The register is fixed at
/// entry: the Republic's Academy (academics, friendly competition, war games, nobody hurt) or the Imperium's Institute (the Standards
/// at war, and cadets who do not come back). Serialised with the World.
/// </summary>
public sealed class AcademyState
{
    public bool Active { get; set; }
    /// <summary>"republic" or "imperium", fixed when the cadet enters.</summary>
    public string Register { get; set; } = "republic";
    /// <summary>0 before the first term opens; 1..<see cref="Terms"/> in the year.</summary>
    public int Term { get; set; }
    public int Terms { get; set; } = 4;
    /// <summary>The subject the cadet is reading this term (a subject id), or "" for the house's habit.</summary>
    public string Focus { get; set; } = "";
    /// <summary>Marks earned by subject across the year.</summary>
    public Dictionary<string, int> Marks { get; set; } = new();
    /// <summary>The cadets of the year: real people of the Reach's houses, fixed at muster.</summary>
    public List<string> Cohort { get; set; } = new();
    /// <summary>Each classmate's running score for the year's order of merit.</summary>
    public Dictionary<string, int> Scores { get; set; } = new();
    public string InstructorId { get; set; } = "";
    /// <summary>"full" (every lesson, for a first run), "brief" (the state of the Reach only) or "" (not yet asked).</summary>
    public string Tutorial { get; set; } = "";
    /// <summary>The service the cadet has asked to be commissioned into (a career track id), or "" to let the board decide.</summary>
    public string Service { get; set; } = "";

    // ---- the Institute (imperium register) ----
    /// <summary>The cadet's Standard (a standard id), or "" in the Republic.</summary>
    public string Standard { get; set; } = "";
    /// <summary>Cadet id → standard id.</summary>
    public Dictionary<string, string> StandardOf { get; set; } = new();
    /// <summary>Standard id → strength in the war of the Standards.</summary>
    public Dictionary<string, int> StandardStrength { get; set; } = new();
    /// <summary>Standards whose banners have been taken, in order.</summary>
    public List<string> Fallen { get; set; } = new();
    /// <summary>The Standard that held the last banner, set when the war ends.</summary>
    public string Victor { get; set; } = "";
    /// <summary>Fixed at muster from the world's own dice, so no two years are the same year.</summary>
    public ulong Salt { get; set; }

    // ---- the war game (the Republic's Academy; docs/ACADEMY.md, "The war game") ----
    /// <summary>The war game on the tactical table, drawn as the second term opens and played over the third and fourth, or null before it
    /// is drawn and always under the Imperium, whose Standards are its war.</summary>
    public WarGame? Game { get; set; }

    // ---- the outcome ----
    public bool Graduated { get; set; }
    public int Place { get; set; }
    public int Of { get; set; }
    public bool IsImperium => Register == "imperium";

    // ---- the report cards (docs/ACADEMY.md, "The report card") ----
    /// <summary>Where the cadet and the year stood as this term opened: what its report card is measured from.</summary>
    public TermOpening? Opening { get; set; }
    /// <summary>A report card for each term, written as it closes: what moved the cadet's place in the order of merit.</summary>
    public List<TermReport> Reports { get; set; } = new();
}

/// <summary>The order of merit as a term opened: the cadet's score, place and standing, and every classmate's score.</summary>
public sealed class TermOpening
{
    public int Score { get; set; }
    public int Place { get; set; }
    public int Standing { get; set; }
    /// <summary>The cadet's Standard as the term opened (the Institute), to say whether the banner taken that term was theirs.</summary>
    public string Standard { get; set; } = "";
    public Dictionary<string, int> Scores { get; set; } = new();
    /// <summary>The classmates alive as the term opened, to say who did not live to its close.</summary>
    public List<string> Living { get; set; } = new();
}

/// <summary>A term's report card: what the cadet read and what it gave, how their standing moved, the score and the place before and after,
/// what the rest of the year gained, who passed whom, and under the Imperium the banner taken that term.</summary>
public sealed class TermReport
{
    public int Term { get; set; }
    /// <summary>The subject read (a subject id) and the marks it gave.</summary>
    public string Subject { get; set; } = "";
    public int Marks { get; set; }
    public int StandingFrom { get; set; }
    public int StandingTo { get; set; }
    public int ScoreFrom { get; set; }
    public int ScoreTo { get; set; }
    public int PlaceFrom { get; set; }
    public int PlaceTo { get; set; }
    public int Of { get; set; }
    /// <summary>What the other cadets of the year gained this term: the least, the most, and on average.</summary>
    public int YearLow { get; set; }
    public int YearHigh { get; set; }
    public int YearMean { get; set; }
    /// <summary>Classmates who were ahead and are now behind, and those who were behind (or level) and are now ahead.</summary>
    public int Passed { get; set; }
    public int PassedBy { get; set; }
    /// <summary>The Standard that took a banner this term and the one that lost it (the Institute), or empty.</summary>
    public string BannerTaker { get; set; } = "";
    public string BannerLost { get; set; } = "";
    /// <summary>The banner was taken by the cadet's own Standard.</summary>
    public bool BannerOurs { get; set; }
    /// <summary>The classmates who were alive as the term opened and are dead at its close (the Institute's night exercise).</summary>
    public List<string> Lost { get; set; } = new();
    /// <summary>The banner taken was the cadet's own.</summary>
    public bool BannerYours { get; set; }
}

/// <summary>The Republic's war game (docs/ACADEMY.md, "The war game"; docs/ALIVE_PLAN.md, item 6): two sides of the year on the great
/// table, the cadet commanding the Blue and the year's front-runner the Red. Drawn as the second term opens; the cadet names a second
/// and prepares in the second term; three engagements are fought, two in the third term and the last in the fourth if it is needed.</summary>
public sealed class WarGame
{
    /// <summary>The Red side's commander: the cadet of the year with the best score as the second term opened.</summary>
    public string RedLeader { get; set; } = "";
    /// <summary>The cadets under the player (Blue) and under the Red commander, the commander not among them.</summary>
    public List<string> Blue { get; set; } = new();
    public List<string> Red { get; set; } = new();
    /// <summary>The cadet's second, from the Blue side, or "" (the umpires name the side's best at the third term).</summary>
    public string Second { get; set; } = "";
    /// <summary>The Red side's second: its best at the table after its commander.</summary>
    public string RedSecond { get; set; } = "";
    /// <summary>How the cadet prepared in the second term: "drill", "plan" (the Red side's plan read), or "" for nothing.</summary>
    public string Prep { get; set; } = "";
    /// <summary>The second term has closed and the preparation is paid for: it can no longer be changed.</summary>
    public bool Readied { get; set; }
    /// <summary>The Red side's plan was read and the umpires heard of it: the edge is gone and the Red commander knows.</summary>
    public bool Caught { get; set; }
    /// <summary>What the Red commander will order in each engagement, fixed when the sides are drawn ("press", "hold", "draw").</summary>
    public List<string> RedOrders { get; set; } = new();
    /// <summary>The engagements fought, in order.</summary>
    public List<WarGameRound> Rounds { get; set; } = new();
    /// <summary>"won" or "lost" once two engagements have gone one way; "" while it is still on.</summary>
    public string Result { get; set; } = "";
    public int BlueWins => Rounds.Count(r => r.Won);
    public int RedWins => Rounds.Count(r => !r.Won);
    public bool Over => Result.Length > 0;
}

/// <summary>One engagement of the war game: the cadet's order and the Red commander's, the odds as they stood, the roll and who won it.</summary>
public sealed class WarGameRound
{
    public int N { get; set; }
    public string Order { get; set; } = "";
    public string RedOrder { get; set; } = "";
    public int Odds { get; set; }
    public int Roll { get; set; }
    public bool Won { get; set; }
    /// <summary>Ordered by the umpires: the cadet gave no order before the term closed, and the reserve was held.</summary>
    public bool ByUmpires { get; set; }
}
