namespace Praetoria.Core.State;

/// <summary>Somebody staying under the house's roof (docs/STIRRINGS.md, "Guests at the house"): what they are, the room they were given, who sits beside them at table, and whether the head has made an evening of it.</summary>
public sealed class Guest
{
    public string PersonId { get; set; } = "";
    public string Kind { get; set; } = "";
    public int Since { get; set; }
    /// <summary>"best", "quiet" or "yard"; "" while nobody has said.</summary>
    public string Room { get; set; } = "";
    public string BesideId { get; set; } = "";
    public bool Dined { get; set; }
    /// <summary>What they made of it, once they are going: "warm", "cool" or "cold"; "" while they stay.</summary>
    public string Leaves { get; set; } = "";
}

/// <summary>A habit of somebody near the head that has become the head's own, waiting to be kept or shaken off.</summary>
public sealed class HabitCaught { public string Trait { get; set; } = ""; public string FromId { get; set; } = ""; public int Turn { get; set; } }

/// <summary>Houses that have signed together for an Act (docs/STIRRINGS.md, "Law factions").</summary>
public sealed class Banding
{
    public string LeaderId { get; set; } = "";
    /// <summary>The house at the head of the Reach when they signed: it is asked, and answers, whoever is chosen after it.</summary>
    public string AskedId { get; set; } = "";
    public List<string> Members { get; set; } = new();
    public string LawId { get; set; } = "";
    public string OptionId { get; set; } = "";
    public int Since { get; set; }
    /// <summary>The year at whose end they must have their answer; once they have walked out, the year at whose end they come back.</summary>
    public int Due { get; set; }
    /// <summary>"asking", "voting" (it is before the Senate) or "out".</summary>
    public string Stage { get; set; } = "asking";
    public string MotionId { get; set; } = "";
    /// <summary>The seats they left empty when they walked out.</summary>
    public int SeatsLeft { get; set; }
    /// <summary>What the player said when asked to sign: "" for nothing yet, "signed", "refused".</summary>
    public string Said { get; set; } = "";
}

/// <summary>Trouble gathering round one named person (docs/STIRRINGS.md, "A civil war you can see coming").</summary>
public sealed class Murmur
{
    public string PersonId { get; set; } = "";
    public string HouseId { get; set; } = "";
    /// <summary>"sword" for one with fleets, who would march on the capital; "land" for one with worlds, who would take them out.</summary>
    public string Kind { get; set; } = "sword";
    public string RegionId { get; set; } = "";
    public string Why { get; set; } = "";
    /// <summary>1 the grumbling, 2 the letters, 3 the oath.</summary>
    public int Stage { get; set; } = 1;
    public int Since { get; set; }
    public int StageSince { get; set; }
    /// <summary>How hot it is, 0 to 100: at nothing it dies away, and it goes on to the next stage only while it is hot enough.</summary>
    public int Heat { get; set; }
    public List<string> Friends { get; set; } = new();
    /// <summary>The year the player last did something about it.</summary>
    public int Acted { get; set; }
}

/// <summary>A captain hired against the player's house (docs/STIRRINGS.md, "Rivals sent after you by name").</summary>
public sealed class Hunter
{
    public string PersonId { get; set; } = "";
    public string EmployerId { get; set; } = "";
    public string Ship { get; set; } = "";
    public string Look { get; set; } = "";
    public string Scar { get; set; } = "";
    public int Since { get; set; }
    /// <summary>The year they come next.</summary>
    public int Next { get; set; }
    public int Won { get; set; }
    public int Lost { get; set; }
    public int Took { get; set; }
    public string SystemId { get; set; } = "";
    /// <summary>"hunting", "beaten" (at the player's mercy), "quiet", "ours", "gone".</summary>
    public string State { get; set; } = "hunting";
    public List<string> Record { get; set; } = new();
}

/// <summary>A place people have made for themselves in the empty country (docs/STIRRINGS.md, "The far country wakes up").</summary>
public sealed class Town
{
    public string Id { get; set; } = "";
    public string SystemId { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>What they came for, in words: "ice", "scrap from the old hulls".</summary>
    public string Trade { get; set; } = "";
    /// <summary>1 a camp, 2 a town, 3 a free town.</summary>
    public int Stage { get; set; } = 1;
    /// <summary>In hundreds of people.</summary>
    public int People { get; set; }
    public int Since { get; set; }
    public int StageSince { get; set; }
    public bool League { get; set; }
    /// <summary>The house it is a client of, or "".</summary>
    public string PatronId { get; set; } = "";
    /// <summary>What it thinks of the player's house, −100 to 100.</summary>
    public int Regard { get; set; }
    public bool Trades { get; set; }
    public int Helped { get; set; }
    public int Raided { get; set; }
}

/// <summary>The league of the free towns: what it is called, when it was made, and what became of it.</summary>
public sealed class TownLeague
{
    public string Name { get; set; } = "";
    public int Since { get; set; }
    /// <summary>"" while nobody has decided; "citizens", "clients", "free" or "foes".</summary>
    public string Settled { get; set; } = "";
    public int SettledIn { get; set; }
}

/// <summary>What the head has said about two of the council (docs/CABINET.md): "together" or "apart", and the year it stops holding.</summary>
public sealed class CouncilWord { public string Key { get; set; } = ""; public string Kind { get; set; } = ""; public int Until { get; set; } }

/// <summary>What one of the estates has put by, in hundreds of credits (docs/ESTATES.md), how it moved last year, and what it last did with it.</summary>
public sealed class EstatePurse { public int Money { get; set; } public int Last { get; set; } public int Spent { get; set; } public int Acted { get; set; } public string Did { get; set; } = ""; }

/// <summary>What an estate means to do with its money as this year ends: "for" the house or "against" it.</summary>
public sealed class EstateIntent { public string Estate { get; set; } = ""; public string Way { get; set; } = ""; public int Since { get; set; } }

/// <summary>The posting nobody wants (docs/PICKET.md): a station at the edge of the dark, who keeps it, and how it is found when the year comes.</summary>
public sealed class Picket
{
    public string SystemId { get; set; } = "";
    public string Name { get; set; } = "";
    public string KeeperId { get; set; } = "";
    public int KeeperSince { get; set; }
    /// <summary>What the keeper is there for, in words: "said the wrong thing to a consul".</summary>
    public string For { get; set; } = "";
    /// <summary>0 to 100 each: the crew, and what is in the stores.</summary>
    public int Crew { get; set; }
    public int Stores { get; set; }
    /// <summary>The year it matters, and whether the keeper has written to say that it is coming.</summary>
    public int Due { get; set; }
    public bool Warned { get; set; }
    /// <summary>"standing" or "dark".</summary>
    public string State { get; set; } = "standing";
    public int Held { get; set; }
    /// <summary>The year the head last did something about it.</summary>
    public int Acted { get; set; }
    public List<string> Log { get; set; } = new();
}

/// <summary>A place aboard somebody else's ship (docs/RANKS.md): the head of the house serves in it, and does not command it.</summary>
public sealed class Berth
{
    public string Ship { get; set; } = "";
    public string CaptainId { get; set; } = "";
    /// <summary>Whose place it is: it ends with them.</summary>
    public string PersonId { get; set; } = "";
    /// <summary>1 the junior officer, 2 a watch of their own, 3 the first officer.</summary>
    public int Rung { get; set; } = 1;
    public int Since { get; set; }
    public int RungSince { get; set; }
    /// <summary>How far they have been noticed, 0 to 100, by those who hand out ships; and what the crew makes of them, 0 to 100.</summary>
    public int Noticed { get; set; }
    public int Crew { get; set; } = 40;
    /// <summary>This year's order, by its name, and what was done about it: "" until it is answered.</summary>
    public string Order { get; set; } = "";
    public string Did { get; set; } = "";
    public List<string> Had { get; set; } = new();
    public List<string> Record { get; set; } = new();
    /// <summary>"serving", "offered" (a ship of their own is on the table) or "ashore".</summary>
    public string State { get; set; } = "serving";
}

/// <summary>Something that has gone wrong on a world of an uncommon kind (docs/WORLD_KINDS.md): it waits on whoever holds the world.</summary>
public sealed class WorldTrouble { public string HoldingId { get; set; } = ""; public string Kind { get; set; } = ""; public int Since { get; set; } }

/// <summary>Leave for the house's ships to cross a nation's sky (docs/PASSAGE.md): "bought" by a private bargain, or "treaty" for every house of the Reach.</summary>
public sealed class Passage { public string NationId { get; set; } = ""; public string Kind { get; set; } = "bought"; public int Until { get; set; } }

/// <summary>A company of honour (docs/HALLS.md): how it thinks of the player's house, who leads it, whom it is training for the house, and whether it has come to its war.</summary>
public sealed class Hall
{
    public string Id { get; set; } = "";
    public string SystemId { get; set; } = "";
    public string MasterId { get; set; } = "";
    /// <summary>0 to 100.</summary>
    public int Regard { get; set; } = 20;
    /// <summary>One of the house under its roof, and since when; "" for nobody.</summary>
    public string PupilId { get; set; } = "";
    public int PupilSince { get; set; }
    /// <summary>The last year it stands with the house in its war; 0 when it does not.</summary>
    public int With { get; set; }
    public int Acted { get; set; }
    public List<string> Members { get; set; } = new();
}

/// <summary>The one the joined worlds have sent to speak for them all (docs/SPEAKER.md): what they ask for now, what they were given, and how they think of the player's house.</summary>
public sealed class Speaker
{
    public string PersonId { get; set; } = "";
    public string RegionId { get; set; } = "";
    /// <summary>"seat", "road", "judges" or "dues"; "" while they ask for nothing.</summary>
    public string Ask { get; set; } = "";
    public int AskedIn { get; set; }
    public int Since { get; set; }
    /// <summary>0 to 100: what they think of the player's house.</summary>
    public int Regard { get; set; } = 30;
    public List<string> Got { get; set; } = new();
    public int Refused { get; set; }
    /// <summary>The year a promise of the player's falls due; 0 for none.</summary>
    public int Promised { get; set; }
    /// <summary>They have shut their doors to the Reach, until something is given.</summary>
    public bool Shut { get; set; }
    /// <summary>The house their seat in the Senate votes with; "" for none.</summary>
    public string SeatWith { get; set; } = "";
}

/// <summary>A work so large that it divides the Reach (docs/VAST_WORK.md): twenty years in five stages, from hand to hand, with somebody at each who wants it stopped.</summary>
public sealed class VastWork
{
    public string Id { get; set; } = "";
    public string SystemId { get; set; } = "";
    public string HouseId { get; set; } = "";
    public string MasterId { get; set; } = "";
    public string AgainstId { get; set; } = "";
    public int Since { get; set; }
    /// <summary>1 to 5.</summary>
    public int Stage { get; set; } = 1;
    /// <summary>Years of work done towards the next stage.</summary>
    public int Done { get; set; }
    /// <summary>What the Reach thinks of it, −100 (stop it) to 100 (finish it).</summary>
    public int Feeling { get; set; } = 10;
    /// <summary>"building", "halted", "done" or "ruin".</summary>
    public string State { get; set; } = "building";
    public int Halted { get; set; }
    /// <summary>What the player's house has put in, in hundreds of credits, and the year it last did anything about it.</summary>
    public int Given { get; set; }
    public int Acted { get; set; }
    public int Taken { get; set; }
    public List<string> Hands { get; set; } = new();
    public List<string> Log { get; set; } = new();
}
