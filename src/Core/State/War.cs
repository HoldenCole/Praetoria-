namespace Praetoria.Core.State;

/// <summary>A state of war between two houses (GDD §6 "the few real wars you fight"; §13 Military path).
/// Unordered pair, stored once. While it stands, their fleets fight where they meet and an unopposed fleet in
/// the other's space conquers its holdings.</summary>
public sealed class War
{
    public string HouseA { get; set; } = "";
    public string HouseB { get; set; } = "";
    public int Since { get; set; }
    /// <summary>The war was declared as the year turned (<see cref="Since"/> is then the year that opened): its declaration is the year
    /// that ended's, and its moment is shown as the next year opens, once (the persona playtest, B-04 and B-07).</summary>
    public bool BegunAtTurn { get; set; }
    /// <summary>The year the war's declaration is written under.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int SinceYear => BegunAtTurn ? Math.Max(1, Since - 1) : Since;
    public int ScoreA { get; set; }
    public int ScoreB { get; set; }
    /// <summary>Why the house that declared it did, as far as it can be said in a line: kept so the one it was declared on can be told
    /// (docs/PLAYTHROUGH.md, Medium: "a declaration of war on you is a report: who, why, what they want").</summary>
    public string Why { get; set; } = "";
    /// <summary>Who headed the house that declared it, the day it declared: a head who dies before the year is out is still the one who
    /// declared, and the card says so (The New Man playthrough: the old head's grudge, and his daughter's letter, with no word between).</summary>
    public string DeclaredBy { get; set; } = "";
    /// <summary>The house the first house (<see cref="HouseA"/>) took this war up for, by a defensive pact (docs/MILITARY.md, "Pacts between
    /// houses"); "" for a war of its own.</summary>
    public string ForAlly { get; set; } = "";
    /// <summary>The first house took the war up for <see cref="ForAlly"/>'s gold, not by a pact (docs/MILITARY.md, "A sword bought").</summary>
    public bool Paid { get; set; }
    /// <summary>The first house took <see cref="ForAlly"/>'s side of its own choice: its war ends with that one's (docs/MILITARY.md, "A war draws others in").</summary>
    public bool Side { get; set; }
    /// <summary>The last turn a battle was fought in this war (0 = none yet): a war with no battle for long is exhaustion, not war.</summary>
    public int LastBattleTurn { get; set; }
    /// <summary>The account of the war by year (docs/MILITARY.md, "Commanding a navy"), oldest first: one entry for each year's turn
    /// the war has stood through, and after the last of them the year now running. Kept by <see cref="Systems.WarLedger"/>.</summary>
    public List<WarYear> Years { get; set; } = new();
    /// <summary>The last year whose account is closed: what happens after it is written into the next year's.</summary>
    public int ClosedThrough { get; set; }
    /// <summary>The year the war ended (0 while it stands), and how, as a clause that follows the houses' names ("made peace").</summary>
    public int Ended { get; set; }
    public string Ending { get; set; } = "";
    /// <summary>The war ended as the year turned (<see cref="Ended"/> is then the year that opened): it is written under the year that
    /// ended, as the chronicle dates it (the playtest of 2026-12, C17).</summary>
    public bool EndedAtTurn { get; set; }
    /// <summary>The year the war's end is written under.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int EndedYear => EndedAtTurn ? Math.Max(1, Ended - 1) : Ended;
    /// <summary>The houses' names as they were when the war ended: a house that is no more is still named in the account.</summary>
    public string NameA { get; set; } = "";
    public string NameB { get; set; } = "";
    public int Score(string houseId) => HouseA == houseId ? ScoreA : HouseB == houseId ? ScoreB : 0;
    public void AddScore(string houseId, int delta) { if (HouseA == houseId) ScoreA += delta; else if (HouseB == houseId) ScoreB += delta; }
    /// <summary>How far ahead <paramref name="houseId"/> is (negative = behind).</summary>
    public int Lead(string houseId) => Score(houseId) - Score(Other(houseId));
    public bool Involves(string houseId) => HouseA == houseId || HouseB == houseId;
    public bool Between(string a, string b) => (HouseA == a && HouseB == b) || (HouseA == b && HouseB == a);
    public string Other(string houseId) => HouseA == houseId ? HouseB : HouseA;
    /// <summary>Each house's hulls in commission when the war was declared, before the levies were called out: every screen that says
    /// "with 6 hulls to your 0" says it of the day it was declared, and labels the count it gives now (the reader of science fiction's S-3,
    /// the economic player's E-14: "9 hulls to your 3, and two lines below 6 hulls to your 0").</summary>
    public int DeclaredHullsA { get; set; } = -1;   // −1: a war declared before the count was kept
    public int DeclaredHullsB { get; set; } = -1;
    /// <summary>The year to which the peace that ended it binds both houses to keep it (0 for none): a house breaks a truce only with a
    /// reason, at a cost, and it is written on the record (round 1, D-23; the Senate's record of it, C-15).</summary>
    public int TruceUntil { get; set; }
    /// <summary>The truce this war broke, if it broke one: the year it ran to (0 for none), and why it was broken.</summary>
    public int BrokeTruce { get; set; }
    public string BrokeTruceWhy { get; set; } = "";
    /// <summary>The house that broke the truce: the one that declared, or the one that took by force what a truce forbade ("" in a save from
    /// before: the declarer, <see cref="HouseA"/>).</summary>
    public string TruceBrokenBy { get; set; } = "";
    /// <summary>The terms the peace was made on ("white", "tribute", "cede"), and the house that set them; "" when it ended without terms
    /// (round 2, H-16: "the terms were yours to set" only when terms were set).</summary>
    public string Terms { get; set; } = "";
    public string TermsBy { get; set; } = "";
    /// <summary>A war of the march on the capital (docs/CAESAR.md): it ends with the civil war, and is told in its words.</summary>
    public bool Civil { get; set; }
    /// <summary><see cref="HouseA"/> did not declare it of its own will: the Reach, or the throne, sent its fleets against a region that
    /// left (docs/BREAKAWAY.md). No truce is broken by it, and the player is not told "you declared war" (round 2, F-08).</summary>
    public bool Sent { get; set; }
    /// <summary><see cref="HouseA"/> is in arms against the throne, which <see cref="HouseB"/> holds: it will not bend the knee (round 2, F-08).</summary>
    public bool Rebel { get; set; }
    /// <summary>A war of the blocs in the great war (docs: the War of the Reach): no house declared it of its own will, no truce is broken by
    /// it, and it is said as one war, however many houses stand in it (the persona round 5, the war gamer: "22 lines of 'You declared war
    /// on House X' that I never declared").</summary>
    public bool Great { get; set; }
}

/// <summary>One year of a war, as it is written down when the year turns: the battles and who won them, the hulls each side lost
/// and took as prizes, the worlds and stations that changed hands, the score as the year opened and as it closed, and what each
/// house's fleets in commission cost it in credits (hundreds, as the books keep them) and in helium-3.</summary>
public sealed class WarYear
{
    /// <summary>The year whose turn closed this account: its battles are dated with it.</summary>
    public int Turn { get; set; }
    /// <summary>The year the account is written under: the year that ended as it was closed, whose acts and whose turn it holds, as the
    /// chronicle dates them (the playtest of 2026-12, C17: "the war history puts the taking of Cinder Gate a year late").</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int Year => Math.Max(1, Turn - 1);
    public int Battles { get; set; }
    public int WonA { get; set; }
    public int WonB { get; set; }
    public int LostA { get; set; }
    public int LostB { get; set; }
    /// <summary>Hulls taken as prizes by boarding, by each side.</summary>
    public int TakenA { get; set; }
    public int TakenB { get; set; }
    public List<WarChange> Changed { get; set; } = new();
    public int OpenA { get; set; }
    public int OpenB { get; set; }
    public int CloseA { get; set; }
    public int CloseB { get; set; }
    public int CreditsA { get; set; }
    public int CreditsB { get; set; }
    public int FuelA { get; set; }
    public int FuelB { get; set; }
    /// <summary>Of <see cref="CreditsA"/> and <see cref="CreditsB"/>, the wages of the free companies hired for the war (round 3, the war
    /// gamer's 11: "It cost 800 credits" for a war that paid about 6,000 in company wages).</summary>
    public int WagesA { get; set; }
    public int WagesB { get; set; }
    /// <summary>The house bore the keep of its fleets for more than one war this year, and this is its share of it.</summary>
    public bool SharedA { get; set; }
    public bool SharedB { get; set; }
    /// <summary>People of other houses who commanded each side's fleets by service in a battle of the year (docs/MILITARY.md, "A command by service"): character ids.</summary>
    public List<string> ServedA { get; set; } = new();
    public List<string> ServedB { get; set; } = new();
    /// <summary>Storms of a world made by each side in the year, those carried, and the hulls each side lost under the walls (the war gamer's
    /// W-1: "You lost no hull" when storms had cost three). <see cref="LostA"/> is the battles' alone: <see cref="AllLostA"/> is the whole.</summary>
    public int StormsA { get; set; }
    public int StormsB { get; set; }
    public int CarriedA { get; set; }
    public int CarriedB { get; set; }
    public int StormLostA { get; set; }
    public int StormLostB { get; set; }
    /// <summary>The year's events in the order they happened (round 2, H-01: "one page per war listing every battle, storm, siege, ship lost
    /// by name, prize taken, credit and helium spent, and the score after each event").</summary>
    public List<WarEvent> Events { get; set; } = new();
    /// <summary>Every hull a side lost in the year: in battle (sunk, scattered and taken as prizes) and under the walls.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int AllLostA => LostA + StormLostA;
    [System.Text.Json.Serialization.JsonIgnore] public int AllLostB => LostB + StormLostB;
    /// <summary>A side's hulls lost in battle that the other's prize crews did not take: sunk (or scattered). Sunk and taken add up to the
    /// battles' loss (round 2, H-03: "Prizes are counted among the sunk").</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int SunkA => Math.Max(0, LostA - TakenB);
    [System.Text.Json.Serialization.JsonIgnore] public int SunkB => Math.Max(0, LostB - TakenA);
    public bool Empty() => Battles == 0 && Changed.Count == 0 && Events.Count == 0 && StormsA + StormsB == 0 && TakenA + TakenB + CreditsA + CreditsB + FuelA + FuelB == 0;
}

/// <summary>One event of a war, as the war's page lists it (round 2, H-01): a battle, a storm, a siege laid or lifted, a world that fell or
/// was ceded, a seat taken, the peace. Each says where, who did it, what each side lost (by name where the hull had one), what was taken
/// as prizes, what it cost, and the score after it. A and B are the war's two houses, as on <see cref="War"/>.</summary>
public sealed class WarEvent
{
    /// <summary>"battle", "storm", "siege" (laid), "lifted", "fell" (a world taken by siege, storm or purse), "ceded", "seat", "bribe" (a purse
    /// refused), "peace".</summary>
    public string Kind { get; set; } = "";
    /// <summary>The turn it is written under, as <see cref="WarYear.Turn"/> is.</summary>
    public int Turn { get; set; }
    public string Place { get; set; } = "";
    /// <summary>The house that did it: the attacker in a battle, the house that stormed or laid the siege, the house that took the world.</summary>
    public string By { get; set; } = "";
    /// <summary>A battle: the house that won it. A storm or a purse: <see cref="Carried"/> is whether it carried.</summary>
    public string Winner { get; set; } = "";
    public bool Carried { get; set; }
    /// <summary>The chance it was made at, in a hundred, or −1.</summary>
    public int Chance { get; set; } = -1;
    /// <summary>Each side's hulls lost in it, all told; of them, the sunk, the scattered, and those taken by the other's prize crews.</summary>
    public int LostA { get; set; }
    public int LostB { get; set; }
    public int SunkA { get; set; }
    public int SunkB { get; set; }
    public int ScatteredA { get; set; }
    public int ScatteredB { get; set; }
    /// <summary>Hulls each side's prize crews took from the other.</summary>
    public int TakenA { get; set; }
    public int TakenB { get; set; }
    /// <summary>The names of each side's hulls sunk or lost under the walls, and of its hulls the other's prize crews took.</summary>
    public List<string> NamesA { get; set; } = new();
    public List<string> NamesB { get; set; } = new();
    public List<string> PrizeNamesA { get; set; } = new();
    public List<string> PrizeNamesB { get; set; } = new();
    /// <summary>What it cost the house that did it: manpower, credits (the books' hundreds), helium-3.</summary>
    public int Manpower { get; set; }
    public int Credits { get; set; }
    public int Fuel { get; set; }
    /// <summary>The points it gave in the war's score, and the score after it.</summary>
    public int Points { get; set; }
    public int ScoreA { get; set; }
    public int ScoreB { get; set; }
    /// <summary>Words kept with it for what its figures cannot tell (the clock of a siege laid, why a storm was not made).</summary>
    public string Note { get; set; } = "";
}

/// <summary>A world or a station that changed hands in a war: which, from whom to whom, and how ("taken" by siege, "ceded" at the
/// peace, "freed" for the house it had been taken from).</summary>
public sealed class WarChange
{
    public string HoldingId { get; set; } = "";
    public string Name { get; set; } = "";
    public string FromId { get; set; } = "";
    public string ToId { get; set; } = "";
    public string How { get; set; } = "taken";
    public bool World { get; set; } = true;
    /// <summary>It was the losing house's seat: the world its head sat at (round 2, H-18: "It was House Harrow's seat").</summary>
    public bool Seat { get; set; }
    /// <summary>The losing house held no other world after it (round 2, H-18: "the last world it held" only when it held none).</summary>
    public bool Last { get; set; }
}

/// <summary>What happened in one battle — logged, and surfaced to the UI/chronicle.</summary>
public sealed record BattleReport(string SystemId, string Attacker, string Defender, string Winner,
    int AttackerLosses, int DefenderLosses, double AttackerPower, double DefenderPower, int Turn);
