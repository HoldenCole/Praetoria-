namespace Praetoria.Core.State;

/// <summary>
/// A fleet (BuildSpec §3; GDD §8 the office/house split; GDD §19 fleets as map markers). Strength is an
/// abstract ship count — the military layer stays at "curated scale" (no hull classes yet). A fleet sits in a
/// system or is in transit along lanes (several jumps a year, by the lanes' pace). <see cref="Office"/> marks an Imperial-office
/// fleet the owner commands but does not own (lose the post, lose the fleet); a house fleet is the dynasty's
/// own and survives any office. Serialised with the World.
/// </summary>
public sealed class Fleet
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>The house that commands it (the office holder's house for an office fleet).</summary>
    public string OwnerId { get; set; } = "";

    /// <summary>True for an Imperial/state fleet held by office (GDD §8 treasury 1); false for a house fleet (treasury 2).</summary>
    public bool Office { get; set; }

    /// <summary>Hull count — the quick measure intel, threat and content read. Kept in step with <see cref="Ships"/>.</summary>
    public int Strength { get; set; } = 1;

    /// <summary>Composition by ship class (class id → hulls). Empty ⇒ <see cref="Strength"/> hulls of the rules' default class.</summary>
    public Dictionary<string, int> Ships { get; set; } = new();

    /// <summary>The character commanding it, or "" for an unled fleet (GDD §6 "the admiral's skill").</summary>
    public string AdmiralId { get; set; } = "";
    /// <summary>The flag captain under the admiral, or "" (docs/MILITARY.md, "Commanding a navy"): an officer of the house in the naval
    /// service, a Lieutenant or above. The captain keeps the crews to their work, adds a little by gunnery, and commands when the
    /// fleet has no admiral or its admiral is dead or wounded. Nobody is admiral and captain at once, nor captain of two fleets.</summary>
    public string CaptainId { get; set; } = "";
    /// <summary>Its fires are let down (docs/UNLIT.md): it goes at half its pace, and what is drawn to heat goes by it.</summary>
    public bool Dark { get; set; }
    /// <summary>A levy squadron (docs/PROVINCES.md): the house that sent it. It sails under the house that holds the world until the peace.</summary>
    public string LevyOf { get; set; } = "";
    /// <summary>The fleet is kept at drill (the owner, 2026-11-21: "you can have maybe smaller forces but ... you train them better"):
    /// each year it lies at a world of its house's own it takes manpower and gains a step of veterancy, as far as drill can take it.</summary>
    public bool Drilling { get; set; }
    /// <summary>Laid up at a world of its house (docs/MILITARY.md, "Laid up"): the hulls are kept and the crews paid off. It costs a part
    /// of its keep, burns no fuel, has no readiness, takes no orders to sail, and is not counted in the house's strength.</summary>
    public bool LaidUp { get; set; }
    /// <summary>The house that hired this fleet out as a company of mercenaries, or "" (docs/PLAYTHROUGH.md, Money; MercenarySystem).
    /// While it is set the fleet sails under its employer (<see cref="OwnerId"/>) and <see cref="LevyOf"/> names the same house, so
    /// everything that keeps a levy whole keeps a hired company whole. <see cref="HireTurn"/> is the year it was hired.</summary>
    public string HiredFrom { get; set; } = "";
    public int HireTurn { get; set; }

    /// <summary>Battles survived, 0..veterancyMax; each adds veterancyBonus to power.</summary>
    public int Veterancy { get; set; }

    /// <summary>Hulls of a class, or all of <see cref="Strength"/> for the default class when no composition is recorded.</summary>
    public int Of(string classId, string defaultClass) =>
        Ships.Count == 0 ? (classId == defaultClass ? Strength : 0) : Ships.GetValueOrDefault(classId);

    /// <summary>Make <see cref="Strength"/> agree with the composition (call after changing <see cref="Ships"/>).</summary>
    public void Recount() { if (Ships.Count > 0) Strength = Ships.Values.Sum(); }

    /// <summary>0..100. Recovers while holding, erodes in transit; a worn fleet is a liability.</summary>
    public int Readiness { get; set; } = 100;

    /// <summary>How it fights (docs/MILITARY.md): "line" (default), "press", "skirmish" or "boarding".</summary>
    public string Stance { get; set; } = "line";
    /// <summary>What it fights with: "guns" (default) or "torpedoes" (burns an isotope a battle for more power).</summary>
    public string Loadout { get; set; } = "guns";
    /// <summary>0..100 loyalty of the crews to the house: pay, fuel, victories and the officers' regard move it; low, they will not sail; lower, they desert.</summary>
    public int Loyalty { get; set; } = 70;
    /// <summary>0..100 supply: full within reach of a world or depot of the house, draining beyond; low, the fleet fights worse; nought, hulls desert.</summary>
    public int Supply { get; set; } = 100;
    /// <summary>The commander the crews have come to follow (docs/CAESAR.md), and how far (0..100): victories under him raise it, a new
    /// commander starts again. At fifty the crews follow the commander before the house.</summary>
    public string DevotedTo { get; set; } = "";
    public int Devotion { get; set; }

    public string SystemId { get; set; } = "";

    /// <summary>The foreign nation this fleet has sailed against (docs/FOREIGN_NATIONS.md), or "" when it is in the Reach. An away fleet has no
    /// <see cref="SystemId"/>: it is off the map, out of every battle and siege at home, and comes back to <see cref="HomeSystemId"/>.</summary>
    public string Away { get; set; } = "";
    /// <summary>"out" (sailing to the nation), "fighting" (in its space), "home" (sailing back).</summary>
    public string AwayPhase { get; set; } = "";
    /// <summary>Turns left in the current phase of the expedition.</summary>
    public int AwayTurns { get; set; }
    /// <summary>The system the expedition sailed from and returns to.</summary>
    public string HomeSystemId { get; set; } = "";
    /// <summary>Credits taken abroad, paid into the house treasury when the fleet comes home.</summary>
    public int Plunder { get; set; }
    /// <summary>Battles won on this expedition.</summary>
    public int ExpeditionWins { get; set; }
    public bool IsAway => Away.Length > 0;

    /// <summary>Where it is going, or "" when holding. Arrival after <see cref="Eta"/> turns.</summary>
    public string DestinationId { get; set; } = "";
    public int Eta { get; set; }
    /// <summary>How many years the whole voyage under way was to take when it was ordered: what has been sailed is this less
    /// <see cref="Eta"/>, which is how long turning back takes (docs/PLAYTHROUGH.md 11).</summary>
    public int Voyage { get; set; }
    /// <summary>The year this fleet came to where it lies: in space that is neither side's, the one who came later is the attacker.</summary>
    public int ArrivedTurn { get; set; }

    /// <summary>Why another house's head sent it where it is or is going, as a clause that follows "It came " ("to hunt raiders"), or ""
    /// when nothing is known. Set when a house that is not the player's orders it; struck out by any later order.</summary>
    public string Errand { get; set; } = "";

    public bool Moving => DestinationId.Length > 0;

    /// <summary>The systems still to be entered on the leg now sailed, in order, the last of them <see cref="DestinationId"/>
    /// (docs/MILITARY.md, "Several jumps a year"). A fleet under way stands at the last system it came to, and makes jumps through the
    /// year by the lanes' pace (FleetSystem.MonthsPerJump). Empty for a fleet on the old reckoning of one jump a year (a save from
    /// before the seasons, or a fleet set under way by hand), which counts <see cref="Eta"/> down a year at a time.</summary>
    public List<string> Route { get; set; } = new();
    /// <summary>The half-months already sailed toward the next system of <see cref="Route"/>, carried from one year into the next (the pace is
    /// reckoned to the half month: round 2, I-07).</summary>
    public int Months { get; set; }
    /// <summary>When the course was first given to arrive, as a month counted from year 0 (round 2, I-05), and why it has been moved since by
    /// something the fleet's order did ("merged with the slower Cinder Squadron"), or "". The card says the arrival kept, or what moved it.</summary>
    public int Promised { get; set; }
    public string Delay { get; set; } = "";
    /// <summary>What the fleet does when it comes to the end of its course (round 2, I-06): "" for nothing more, "hold" to hold there, "home"
    /// to sail back to its house's seat, "intercept:&lt;fleet id&gt;" to sail on to meet that enemy fleet, or "patrol:&lt;system id&gt;" to
    /// patrol between where it came and that system.</summary>
    public string Then { get; set; } = "";
    /// <summary>A patrol between two systems ("a|b"), or "" (round 2, I-06): the fleet holds one end a season, then sails to the other and holds
    /// that, stopping what comes into either while it lies there, until it is given another order. <see cref="PatrolWait"/> counts the
    /// half-months it has still to hold the end it lies at.</summary>
    public string Patrol { get; set; } = "";
    public int PatrolWait { get; set; }
    /// <summary>The enemy's fleet it hunts, by id, or "" (docs/MILITARY.md, "The hunt"): it goes where that fleet goes until they have fought.</summary>
    public string Hunts { get; set; } = "";
    /// <summary>Where the leg now sailed began: what a recall turns back to.</summary>
    public string From { get; set; } = "";
    /// <summary>The jumps it made at the last turn of the year, and the month (0 to 11) it came to where it lies (-1 when it lay there
    /// all year): what the year's readiness and fuel are charged by, and the order the year's battles are fought in.</summary>
    public int Jumps { get; set; }
    public int CameMonth { get; set; } = -1;
    /// <summary>Its way through the year that ended, for the map's playback of it (docs/GALAXY.md, "The year played back"): the system it
    /// lay in as the year began and each it came to, with the half-month it came there. Empty when it lay still all year.</summary>
    public List<TrackStep> Track { get; set; } = new();
    /// <summary>The jumps it will make in the coming year at the pace it has now: what the fuel forecast and the year's bill count.</summary>
    public int JumpsNext { get; set; }
    /// <summary>Its standing order (docs/MILITARY.md, "Hold and intercept"): "" for none, "hold" to hold the system it lies in (an enemy
    /// fleet that comes into it is stopped there and must fight), or "intercept:&lt;fleet id&gt;" while it sails to meet an enemy fleet on
    /// that fleet's route, which becomes "hold" when it comes there.</summary>
    public string Orders { get; set; } = "";
    /// <summary>A supply ship sails with the fleet (docs/MILITARY.md, "A refit away from home"; round 1, J-12): it is no hull of the line and
    /// does not fight, but under way and out of supply the fleet's readiness falls half as fast, and it can be refitted where it lies.</summary>
    public bool Tender { get; set; }

    /// <summary>The stops still to come after <see cref="DestinationId"/> (docs/MILITARY.md, "Orders and waypoints"): system ids, in order.
    /// On arrival the fleet sails on to the first of them if it may, and the route is struck out when it may not.</summary>
    public List<string> Waypoints { get; set; } = new();

    /// <summary>What moved its readiness and by how much (docs/MILITARY.md, "Readiness and its causes"): the last years' moves, kept by
    /// <see cref="Systems.ReadinessBook"/> for the fleets of the player's house, the oldest first.</summary>
    public List<ReadinessMove> ReadinessLog { get; set; } = new();
    /// <summary>The readiness the book last saw, or -1 when it has not begun to keep this fleet's account.</summary>
    public int ReadinessKnown { get; set; } = -1;

    /// <summary>The free company this fleet is (docs/MILITARY.md, "Free companies"), or "": hired by <see cref="OwnerId"/> for its war,
    /// commanded by the company's own captain, paid by the year and gone at the peace.</summary>
    public string Company { get; set; } = "";
}

/// <summary>One move of a fleet's readiness: the year, the cause (a key of <see cref="Systems.ReadinessBook"/>), by how much it moved, and
/// where it stood after.</summary>
public sealed class ReadinessMove
{
    public int Turn { get; set; }
    public string Cause { get; set; } = "";
    public int Delta { get; set; }
    public int After { get; set; }
}

/// <summary>A free company of the Reach (docs/MILITARY.md, "Free companies"): hulls and a captain for hire. The content gives what it is;
/// this is how it stands: who has hired it, since when, what it asks now, and the hulls it has.</summary>
public sealed class FreeCompany
{
    public string Id { get; set; } = "";
    /// <summary>The house that has hired it, or "" while it waits at its harbour.</summary>
    public string HiredBy { get; set; } = "";
    public int Since { get; set; }
    /// <summary>The fleet it sails as while hired ("" while it waits).</summary>
    public string FleetId { get; set; } = "";
    /// <summary>Its hulls by class while it waits (a hired company's are in its fleet).</summary>
    public Dictionary<string, int> Ships { get; set; } = new();
    /// <summary>Hulls lost in its employers' wars: each puts its price up.</summary>
    public int Scars { get; set; }
    /// <summary>What its employer pays it a year (the price when it was hired, or the bid that took it from another house).</summary>
    public int Pay { get; set; }
    /// <summary>Its hulls when the year was last reckoned: fewer now, and the difference was lost in its employer's battles.</summary>
    public int HullsKnown { get; set; }
    /// <summary>What its captain is worth to it in battle (FreeCompanySystem.CaptainFactor), kept here so the battle reads it as it
    /// reads an admiral's.</summary>
    public double CaptainFactor { get; set; } = 1.0;
    /// <summary>The house that left it unpaid last: it will not serve that house again.</summary>
    public string Spurned { get; set; } = "";
    /// <summary>Its captain as the fleet card names them ("Captain Bryn Ashe (tactics 6, gunnery 3, leadership 2)"), and its harbour's
    /// system: kept with its state, so the card and the peace can say them without the content at hand.</summary>
    public string Captain { get; set; } = "";
    public string Harbour { get; set; } = "";
    /// <summary>The company's name ("The Free Lances"), kept with its state like its captain, so a line written as it leaves with no fleet
    /// of its own to name it never prints its id (round 2: "free_lances leave House Ashgrove's service").</summary>
    public string Name { get; set; } = "";
    /// <summary>The captain's own name, sex and tactics (round 2, I-02): the company's captain commands it in battle as an admiral would,
    /// and the fleet card, the battle window and the staff's chance name and count them.</summary>
    public string CaptainName { get; set; } = "";
    public string CaptainSex { get; set; } = "";
    public int CaptainTactics { get; set; }
    /// <summary>What it was hired for (docs/MILITARY.md, "Free companies"): the enemies of its employer when it was hired, for a war (it
    /// leaves at the peace with them); or, hired at peace, the year its term ends (<see cref="Term"/>) and the system it guards.</summary>
    public List<string> Against { get; set; } = new();
    public int Term { get; set; }
    public string Guards { get; set; } = "";
}

/// <summary>
/// What the protagonist's house <em>believes</em> about a rival fleet (GDD §19 mixed visibility: territory is
/// public, fleets are reported intel with a confidence). Refreshed when the fleet is seen in or beside your
/// territory; otherwise the report ages and its confidence decays while the last-known position stands.
/// </summary>
public sealed class FleetIntel
{
    public string FleetId { get; set; } = "";
    /// <summary>How it fights (docs/MILITARY.md): "line" (default), "press", "skirmish" or "boarding".</summary>
    public string Stance { get; set; } = "line";
    /// <summary>What it fights with: "guns" (default) or "torpedoes" (burns an isotope a battle for more power).</summary>
    public string Loadout { get; set; } = "guns";
    /// <summary>0..100 loyalty of the crews to the house: pay, fuel, victories and the officers' regard move it; low, they will not sail; lower, they desert.</summary>
    public int Loyalty { get; set; } = 70;
    /// <summary>0..100 supply: full within reach of a world or depot of the house, draining beyond; low, the fleet fights worse; nought, hulls desert.</summary>
    public int Supply { get; set; } = 100;

    public string SystemId { get; set; } = "";
    public int Strength { get; set; }
    public int Confidence { get; set; }
    public int TurnObserved { get; set; }
    /// <summary>Where it was seen to be bound, when it was seen under way, and how many turns off it was; "" when it was seen lying still.
    /// The map draws its course while the report is the year's own (docs/ALIVE_PLAN.md, item 5: "enemy fleets ... drawn").</summary>
    public string BoundFor { get; set; } = "";
    public int Eta { get; set; }
}

/// <summary>Hulls laid down at a yard and not yet built (docs/MILITARY.md, "The shipyard"; round 1, J-05). Each class takes its
/// <see cref="Months"/> to build; a build of more than a year is paid by the year, one <see cref="Instalment"/> as it is laid down and one
/// as each year of work begins. The yard works only while the holding is the house's and no enemy's guns are on it.</summary>
public sealed class YardOrder
{
    public string Id { get; set; } = "";
    public string HouseId { get; set; } = "";
    public string HoldingId { get; set; } = "";
    public string SystemId { get; set; } = "";
    public string ClassId { get; set; } = "";
    public string ClassName { get; set; } = "";
    public int Count { get; set; }
    /// <summary>The months the hulls take to build, and the months of work done on them.</summary>
    public int Months { get; set; }
    public int Done { get; set; }
    /// <summary>The year they were laid down.</summary>
    public int Laid { get; set; }
    /// <summary>The yearly payments the order is paid in, and how many are paid.</summary>
    public int Instalments { get; set; } = 1;
    public int Paid { get; set; }
    /// <summary>What one year's payment is.</summary>
    public Resources Instalment { get; set; } = new();
    /// <summary>Why the yard did no work in the year just gone ("" when it worked): an unpaid instalment or the enemy's guns.</summary>
    public string Stopped { get; set; } = "";
}
