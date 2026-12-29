using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The household (docs/HOUSEHOLD.md): the people of a house who were not born to it, and the work the head may hand to any of its
/// members.
/// <para><b>Found family.</b> A person can be taken into the house: a child as a WARD, a grown person as a PROTÉGÉ the head brings
/// on, or as a COMPANION who simply belongs there. They keep their own name, live and work as members of the house, and stand in the
/// line only after everyone of the blood. A head may ADOPT one of them, who then carries the name and stands as a child. People also
/// come to the door and ask. The protagonist may likewise be taken under the wing of a senior in their own service.</para>
/// <para><b>Delegation.</b> The head may hand the routine of the estates and ventures to a STEWARD, and the upkeep of the fleets to a
/// MARSHAL: any grown member of the house, blood or found. They act once a year by their own skill, spend only what is above the
/// reserve the head sets, learn the work, and may not be honest. Nothing has to be delegated.</para>
/// Only the player's house is run by it. RNG-free.
/// </summary>
public sealed partial class HouseholdSystem
{
    public const string Ward = "ward", Protege = "protege", Companion = "companion";
    public const string Steward = "steward", Marshal = "marshal";
    /// <summary>The posts of a house's council (docs/HOUSEHOLD.md, "The council"): the two that were there first, and four more in HouseholdSystem.Posts.cs.</summary>
    public static readonly string[] Roles = { Steward, Marshal, Chancellor, Spymaster, Envoy, Advocate };
    /// <summary>One who asked at the door and was not answered (or was refused) does not ask again for this long.</summary>
    public const int AskAgainYears = 12;
    public static string AskedKey(string personId) => "door_asked:" + personId;
    /// <summary>The door shut to those who ask for a place (docs/QOL_PLAYTEST.md, item 16): the year it opens again, int.MaxValue for good.</summary>
    public static string DoorShutKey(string houseId) => "door_shut:" + houseId;
    public const int DoorShutYears = 10;
    /// <summary>The year the door opens again (int.MaxValue: never), or 0 while it is open.</summary>
    public static int DoorShutUntil(World w, House house) => w.WorldCounters.TryGetValue(DoorShutKey(house.Id), out int until) && w.Turn < until ? until : 0;
    /// <summary>Shut the door for <paramref name="years"/> years, or for good when it is 0.</summary>
    public static void ShutDoor(World w, House house, int years) => w.WorldCounters[DoorShutKey(house.Id)] = years > 0 ? w.Turn + years : int.MaxValue;
    /// <summary>The shut door in a line, for the panel; null while it is open.</summary>
    public static string? DoorSays(World w, House house) => DoorShutUntil(w, house) switch { 0 => null, int.MaxValue => "The door is shut: nobody is to ask for a place in the household.", int y => $"The door is shut: nobody is to ask for a place in the household before year {y}." };
    public const int WillingAt = 50, PetitionYears = 2, MentorEvery = 3, PostYearsPerSkill = 4, SkillFromPostCap = 4, SkimAt = 9, Adult = DynastySystem.AgeOfMajority, TakeInInfluence = 2, AdoptInfluence = 3;

    public const string FoundChar = "taken_in", AdoptedChar = "adopted", SkimmingChar = "skimming", WardOfAgeChar = "ward_of_age";
    // world flags re-reckoned every year
    public const string FoundFamilyFlag = "found_family", HasMentorFlag = "has_mentor", HasProtegeFlag = "has_protege", HasWardFlag = "has_ward", PetitionFlag = "petition_at_the_door", DelegatedFlag = "duties_delegated", UnpaidFlag = "household_unpaid";
    // world flags raised by a deed, kept through the next events phase
    public const string TookInFlag = "took_someone_in", AdoptedFlag = "adopted_an_heir", WardStayedFlag = "ward_stayed", WardLeftFlag = "ward_went_home", SkimsFlag = "steward_skims", MentorLostFlag = "mentor_lost", MentorTaughtFlag = "mentor_taught";
    /// <summary>The head's mentor died this year: a card in the year's moments (YearMoments.AsMentor), not the letter of one who withdraws.</summary>
    public const string MentorDiedFlag = "mentor_died";
    private static readonly string[] TickFlags = { FoundFamilyFlag, HasMentorFlag, HasProtegeFlag, HasWardFlag, PetitionFlag, DelegatedFlag, UnpaidFlag };
    private static readonly string[] DeedFlags = { TookInFlag, AdoptedFlag, WardStayedFlag, WardLeftFlag, SkimsFlag, MentorLostFlag, MentorDiedFlag, MentorTaughtFlag, "kin_found_a_mentor", FamilySystem.KinDefectedFlag, LeftUnpaidFlag,
        SpyReportFlag, SpyCaughtFlag, EnvoyWarmFlag, EnvoyColdFlag, AdvocateWonFlag, AdvocateLostFlag, ChancellorVotedFlag };

    // ---- a theft found out (the persona playtest, round 2, M-03: "'Mira ... is just' in the same year she was caught keeping two sets of books") ----
    /// <summary>Whoever is caught stealing from the house carries the mark for good, as their record says, and for <see cref="CaughtYears"/>
    /// years nobody speaks of them as just, honourable or loyal (<see cref="NatureSaid"/>).</summary>
    public const int CaughtYears = 10;
    public const string CaughtPrefix = "caught:";
    /// <summary>The traits a theft gives the lie to, while the mark is fresh.</summary>
    public static readonly string[] HonestTraits = { "Just", "Honorable", "Loyal" };
    /// <summary>The year they were caught, or 0.</summary>
    public static int CaughtIn(World w, Character c) => w.Counter(CaughtPrefix + c.Id);
    /// <summary>The mark in words: "caught keeping two sets of books, year 14"; null for none.</summary>
    public static string? CaughtSays(World w, Character c) => CaughtIn(w, c) is > 0 and var y ? $"caught {CaughtDeed}, year {y}" : null;
    /// <summary>What a steward is caught at: the one theft from within the house the game has.</summary>
    public const string CaughtDeed = "keeping two sets of books";
    /// <summary>The nature traits that may be said of someone: all of them, but those a theft gives the lie to while the mark is fresh.</summary>
    public static IEnumerable<string> NatureSaid(World w, Character c) =>
        CaughtIn(w, c) is > 0 and var y && w.Turn - y < CaughtYears ? c.NatureTraits.Where(t => !HonestTraits.Contains(t, StringComparer.Ordinal)) : c.NatureTraits;
    /// <summary>Someone of the house is caught keeping two sets of books: the mark, a line in their own record, and with
    /// <paramref name="leave"/> out of every post they hold, the posts empty with a line (<see cref="Vacancies.Dismissed"/>).</summary>
    public static void Caught(World w, Character c, bool leave)
    {
        w.WorldCounters[CaughtPrefix + c.Id] = Math.Max(1, w.Turn); c.Flags.Remove(SkimmingChar);
        LifeSystem.Note(w, c, LifeSystem.Disgrace, $"Caught {CaughtDeed}{(leave ? ", and left the house's service" : "")}.");
        if (leave) Vacancies.Dismissed(w, c, $"caught {CaughtDeed}");
    }

    private readonly HoldingCatalog _holdings; private readonly BusinessCatalog _ventures; private readonly TitleCatalog? _titles; private readonly TradeRules _trade; private readonly int _fuelHullsPerUnit;
    public HouseholdSystem(HoldingCatalog holdings, BusinessCatalog ventures, TitleCatalog? titles, TradeRules trade, int fuelHullsPerUnit = 3)
    { _holdings = holdings; _ventures = ventures; _titles = titles; _trade = trade; _fuelHullsPerUnit = fuelHullsPerUnit; }

    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
    private static void Regard(World w, Character? from, Character? to, int delta)
    {
        if (from == null || to == null || from.Id == to.Id) return;
        RegardBook.Move(w, from.Id, to.Id, delta, RegardBook.Household);
    }
    private static Character? Head(World w, string houseId) => w.House(houseId) is { } h ? Economy.HeadOf(w, h) : null;
    private static string Surname(string name) => name.Contains(' ') ? name[(name.LastIndexOf(' ') + 1)..] : name;
    private static string Given(string name) => name.Contains(' ') ? name[..name.LastIndexOf(' ')] : name;

    // ---------------- found family ----------------

    /// <summary>The house of birth of one taken in who came of none: without it they would pass for blood of the house, and stand in its line.</summary>
    public const string NoHouse = "none";
    /// <summary>Of the house, and not born to it or adopted into it.</summary>
    public static bool IsFound(Character c) => c.BornHouseId.Length > 0 && c.AdoptedById.Length == 0;
    public static string KindOf(Character c) => c.Flags.Contains(Ward) ? Ward : c.Flags.Contains(Protege) ? Protege : c.Flags.Contains(Companion) ? Companion : "";
    public static string KindName(string kind) => kind switch { Ward => "ward", Protege => "protégé", Companion => "companion", _ => "of the household" };
    public static List<Character> Found(World w, string houseId) =>
        w.LivingCharacters().Where(c => c.HouseId == houseId && IsFound(c)).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    public const int KeepEach = 1, KeepOfStanding = 2, StandingRank = 3, Stipend = 2, LeavesAfter = 2, StaysAtRegard = 20; public const string LeftUnpaidFlag = "household_left_unpaid", LeftUnpaidChar = "left_unpaid";
    /// <summary>What one who was taken in costs a year: a credit, and two for a grown person of standing, who is kept as one.</summary>
    public static int KeepOf(Character c) => c.Age >= Adult && c.CareerRank >= StandingRank ? KeepOfStanding : KeepEach;
    private static string UnpaidKey(string id) => "unpaid_years:" + id;
    /// <summary>What a greedy steward keeps of the accounts a year, in the books' hundreds; and how the year's book says it, before anyone
    /// has found out (J-12).</summary>
    public const int SkimEach = 3; public const string NotAccountedFor = "Not accounted for";
    /// <summary>What one of the household has kept of the accounts over the years, in the books' hundreds: the sum "return the coin" gives back.</summary>
    public static int SkimmedBy(House house, string holderId) => house.Duties.Where(d => d.HolderId == holderId).Sum(d => d.Skimmed);
    /// <summary>What the household costs the treasury a year: the keep of those taken in, and the stipends of those who do the head's work.</summary>
    public static int Keep(World w, House house) => TakenInKeep(w, house) + PostsHeld(w, house) * PostPay(house);
    /// <summary>What a post on the council is paid a year, from the treasury into its holder's purse: the one figure the council card, the
    /// year ahead and the book all read (the persona loop, round 2, J-03: "the same wage on both").</summary>
    public static int PostPay(House house) => Stipend;
    /// <summary>The keep of those taken in, a year.</summary>
    public static int TakenInKeep(World w, House house) => Found(w, house.Id).Sum(KeepOf);
    /// <summary>The posts on the council held by someone living, each paid <see cref="PostPay"/> a year.</summary>
    public static int PostsHeld(World w, House house) => house.Duties.Count(d => w.Char(d.HolderId) is { Alive: true });
    /// <summary>How many the house can keep who are not of its blood: two, one more for each step of rank, and one more for each
    /// grade of its seat (docs/WEALTH.md, "Things worth a rich house's money").</summary>
    public static int Room(House h) => 2 + Title.RankOf(h.Title) + h.SeatGrade;

    /// <summary>How willing this person (or, for a child, their family) is to come. Fifty and they come.</summary>
    public static (int score, List<string> why) Willing(World w, Character head, Character person, string kind)
    {
        var ours = w.House(head.HouseId); var theirs = w.House(person.HouseId); var why = new List<string>(); int v = 30;
        void Add(int d, string what) { if (d != 0) { v += d; why.Add($"{what} {Counted.Signed(d)}"); } }
        if (ours == null || theirs == null) return (0, why);
        var theirHead = Economy.HeadOf(w, theirs); bool child = person.Age < Adult;
        var speaker = child && theirHead != null && theirHead.Id != person.Id ? theirHead : person;
        Add((w.GetRelationship(speaker.Id, head.Id)?.Disposition ?? 0) / 2, child ? "what their family thinks of you" : "what they think of you");
        Add(Math.Clamp((ours.Legitimacy - theirs.Legitimacy) / 2, -20, 20), "your house's standing against theirs");
        if (ours.Wealth > theirs.Wealth * 2) Add(10, "your house is far the richer");
        if (theirs.PatronId == ours.Id) Add(15, "their house is your client");
        var bond = w.GetRelationship(person.Id, head.Id)?.Bond; if (bond == BondType.Sworn) Add(25, "sworn to you already");
        int living = w.LivingCharacters().Count(c => c.HouseId == theirs.Id);
        if (living <= 1) Add(20, "the last of their house");
        else if (theirHead?.Id == person.Id) Add(-100, "the head of a house does not leave it");
        if (!child && theirHead != null && (person.MotherId == theirHead.Id || person.FatherId == theirHead.Id) && Title.RankOf(theirs.Title) >= Title.RankOf(ours.Title)) Add(-30, "a child of a house as great as yours");
        bool orphan = child && (person.MotherId.Length == 0 || w.Char(person.MotherId)?.Alive != true) && (person.FatherId.Length == 0 || w.Char(person.FatherId)?.Alive != true);
        if (orphan) Add(30, "an orphan");
        if (LifeSystem.Renown(head) >= 25) Add(Math.Min(10, LifeSystem.Renown(head) / 8), "your own name");
        if (kind == Protege && head.CareerTrack.Length > 0 && person.CareerTrack == head.CareerTrack && head.CareerRank > person.CareerRank) Add(10, "you are senior in their own service");
        if (DynastySystem.Spouse(w, person) is { } sp && sp.HouseId != ours.Id) Add(-25, "married elsewhere");
        return (v, why);
    }

    /// <summary>Why someone cannot be brought into the household at all, whatever they think of it, or null: the head of a house does
    /// not leave it, one married into another house goes with that marriage, and nobody comes from a house at war with yours or into a
    /// household with no room. A report that offers a place (the takeIn effect) is bound by these; the asking, by <see cref="TakeInRefusal"/>.</summary>
    public static string? HardRefusal(World w, Character? head, Character? person)
    {
        if (head?.Alive != true || person?.Alive != true) return "no such person";
        var ours = w.House(head.HouseId); if (ours == null) return "no house";
        if (person.HouseId == ours.Id) return "already of your house";
        if (World.Outsider(person.HouseId)) return "not from among the raiders";
        if (w.House(person.HouseId) is { } theirs && Economy.HeadOf(w, theirs)?.Id == person.Id) return "the head of a house does not leave it";
        if (DynastySystem.Spouse(w, person) is { } sp && sp.HouseId != ours.Id) return "they are married into another house";
        if (w.AtWar(ours.Id, person.HouseId)) return "not while your houses are at war";
        if (Found(w, ours.Id).Count >= Room(ours)) return $"the house cannot keep more than {Room(ours)} who are not of its blood";
        return null;
    }

    public static string? TakeInRefusal(World w, Character? head, Character? person, string kind)
    {
        if (head?.Alive != true || person?.Alive != true) return "no such person";
        var ours = w.House(head.HouseId); if (ours == null) return "no house";
        if (person.HouseId == ours.Id) return "already of your house";
        if (World.Outsider(person.HouseId)) return "not from among the raiders";
        if (person.Flags.Contains(DynastySystem.HiddenFlag)) return "they cannot be found";
        // the head of a house does not leave it, for a place in yours or at your door (the persona playtest, round 2, M-05: "Urban Ashgrove of
        // House Ashgrove asks for a place in your household, as a companion. He leads House Ashgrove")
        if (w.House(person.HouseId) is { } theirs && Economy.HeadOf(w, theirs)?.Id == person.Id) return "the head of a house does not leave it";
        if (w.AtWar(ours.Id, person.HouseId)) return "not while your houses are at war";
        if (kind == Ward ? person.Age >= Adult : person.Age < Adult) return kind == Ward ? "a ward is a child" : "they are a child: take them as a ward";
        if (kind is not (Ward or Protege or Companion)) return "no such place in a household";
        if (kind == Ward && person.Age < 6) return "too young to leave home";
        if (Found(w, ours.Id).Count >= Room(ours)) return $"the house cannot keep more than {Room(ours)} who are not of its blood";
        if (Asked(ours, person, kind)) return null;   // one who came to the door and asked is willing (docs/QOL_PLAYTEST.md, B7)
        var (score, _) = Willing(w, head, person, kind);
        return score >= WillingAt ? null : $"they will not come (willing {score} of {WillingAt})";
    }

    /// <summary>One the household's search may show: who could be taken in if they were willing enough, not one the rules refuse
    /// whatever they think (the politician's W16: "Someone grown" listed only heads of houses, each refused "the head of a house does
    /// not leave it").</summary>
    public static bool MightCome(World w, Character head, Character person, string kind) =>
        TakeInRefusal(w, head, person, kind) is not { } no || no.StartsWith("they will not come", StringComparison.Ordinal);

    /// <summary>One asked for at a house's door as a ward who comes of age before the answer: a ward is a child, so the asking stands as one
    /// for a place as a protégé or a companion, as one grown would ask (dynast B7: "A Ward for the House" for a man of 16, its only yes
    /// locked, "a ward is a child").</summary>
    public static void WardGrown(World w, Character person)
    {
        if (person.Age < Adult) return;
        foreach (var house in w.Houses.Values)
            foreach (var pe in house.Petitions.Where(pe => pe.PersonId == person.Id && pe.As == Ward))
                pe.As = Economy.HeadOf(w, house) is { } head && person.CareerTrack == head.CareerTrack && head.CareerRank > person.CareerRank ? Protege : Companion;
    }

    /// <summary>Whether this person stands at the house's door asking for this place.</summary>
    public static bool Asked(House house, Character person, string kind) => house.Petitions.Any(pe => pe.PersonId == person.Id && pe.As == kind);

    /// <summary>Someone has died (called from <see cref="DynastySystem.Die"/>): what they asked at any house's door is asked no longer, from
    /// the day of the death and not at the year's turn, so that no question to take in the dead stands open (docs/PERSONA_PLAYTEST.md, D1).</summary>
    public static void Died(World w, Character dead)
    {
        foreach (var h in w.Houses.Values) h.Petitions.RemoveAll(pe => pe.PersonId == dead.Id);
    }

    /// <summary>Bring someone into the house. They keep their name. The head stands as their mentor.</summary>
    public static void TakeIn(World w, Character head, Character person, string kind)
    {
        var ours = w.House(head.HouseId)!; var theirs = w.House(person.HouseId); var theirHead = theirs != null ? Economy.HeadOf(w, theirs) : null;
        if (theirHead != null && theirHead.Id != person.Id) Regard(w, theirHead, head, kind == Ward ? 10 : theirs!.PatronId == ours.Id ? 5 : -5);
        if (theirs != null) DisownSystem.LayDown(w, theirs, person);   // what they held of their own house stays there: no council seat of yours while commanding its fleet (dynast W22)
        person.BornHouseId = person.HouseId.Length > 0 ? person.HouseId : NoHouse; theirs?.Members.Remove(person.Id);
        person.HouseId = ours.Id; if (!ours.Members.Contains(person.Id)) ours.Members.Add(person.Id);
        person.Flags.Remove(Ward); person.Flags.Remove(Protege); person.Flags.Remove(Companion); person.Flags.Add(kind); person.Flags.Add(FoundChar);
        person.JoinedTurn = w.Turn; if (kind != Companion) person.MentorId = head.Id;
        foreach (var (a, b) in new[] { (person.Id, head.Id), (head.Id, person.Id) })
        {
            var r = w.Relationship(a, b); if (r.Bond == BondType.None) { r.Bond = BondType.Sworn; r.BondStrength = kind == Ward ? 40 : 50; }
            RegardBook.Move(w, a, b, 15, RegardBook.Household);
        }
        ours.Petitions.RemoveAll(p => p.PersonId == person.Id);
        w.Courtships.RemoveAll(c => c.Incoming && c.TargetId == person.Id);
        if (ours.Id == w.Protagonist?.HouseId) Mark(w, TookInFlag);
        LifeSystem.Note(w, head, "took_in", $"Took {person.Name} into the house."); LifeSystem.Note(w, person, "took_in", $"Was taken into {ours.Name} by {head.Name}.");
        w.Log(kind switch
        {
            Ward => $"{person.Name} came to {ours.Name} as {head.Name}'s ward.",
            Protege => $"{head.Name} took {person.Name} into {ours.Name} as a protégé.",
            _ => $"{person.Name} joined the household of {ours.Name}."
        });
    }

    public static string? AdoptRefusal(World w, Character? head, Character? person)
    {
        if (head?.Alive != true || person?.Alive != true || person.HouseId != head.HouseId) return "not of your household";
        if (!IsFound(person)) return "already of the blood";
        if (person.Age < Adult) return "wait until they are of age";
        if (head.Age < person.Age + 10) return "an heir is adopted by someone at least ten years their elder";
        if ((w.GetRelationship(person.Id, head.Id)?.Disposition ?? 0) < 20) return "they do not think well enough of you to take your name";
        return null;
    }

    /// <summary>Adoption as the Romans did it: a grown, able person takes the name and stands as the head's child.</summary>
    public static void Adopt(World w, Character head, Character person)
    {
        var house = w.House(head.HouseId)!;
        foreach (var blood in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != person.Id && (c.MotherId == head.Id || c.FatherId == head.Id) && c.Age >= Adult))
        { Regard(w, blood, head, -15); Regard(w, blood, person, -15); }
        person.AdoptedById = head.Id; person.Flags.Add(AdoptedChar); person.Flags.Remove(Ward); person.Flags.Remove(Protege); person.Flags.Remove(Companion);
        string old = person.Name; person.Name = Given(person.Name) + " " + house.Name.Replace("House ", "");
        foreach (var (a, b) in new[] { (person.Id, head.Id), (head.Id, person.Id) }) { var r = w.Relationship(a, b); r.Bond = BondType.Blood; r.BondStrength = 80; RegardBook.Move(w, a, b, 20, RegardBook.Household); }
        Mark(w, AdoptedFlag);
        LifeSystem.Note(w, head, "adopted", $"Adopted {person.Name} as an heir."); LifeSystem.Note(w, person, "adopted", $"Was adopted by {head.Name} and took the name.");
        w.Log($"{head.Name} adopted {old}, who was {person.Name} from this day and stood in the line of {house.Name}.");
    }

    /// <summary>The house someone taken in would go home to: the house of their birth, if it stands and did not cast them out
    /// (docs/HOUSEHOLD.md, "Cast out"). One cast out to a husband or wife here has nowhere else.</summary>
    public static House? HomeOf(World w, Character person) =>
        person.BornHouseId.Length == 0 || DisownSystem.Standing(w, person, DisownSystem.CastOut)?.HouseId == person.BornHouseId ? null : w.House(person.BornHouseId);
    /// <summary>Send someone of the household away. They go back to the house of their birth if it stands.</summary>
    public static void Release(World w, Character head, Character person, bool theirChoice = false)
    {
        var ours = w.House(head.HouseId)!; var home = HomeOf(w, person);
        ours.Members.Remove(person.Id); foreach (var d in ours.Duties.Where(d => d.HolderId == person.Id).ToList()) ours.Duties.Remove(d);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == ours.Id && f.AdmiralId == person.Id)) f.AdmiralId = "";
        foreach (var h in w.Holdings.Values.Where(h => h.OwnerId == ours.Id && h.GovernorId == person.Id)) h.GovernorId = "";
        if (home != null) { person.HouseId = home.Id; if (!home.Members.Contains(person.Id)) home.Members.Add(person.Id); person.BornHouseId = ""; }
        else { ours.Members.Add(person.Id); return; }   // nowhere to go: they stay
        person.Flags.Remove(Ward); person.Flags.Remove(Protege); person.Flags.Remove(Companion); person.Flags.Remove(FoundChar); person.MentorId = "";
        if (!theirChoice) Regard(w, person, head, -20);
        w.Log(theirChoice ? $"{person.Name} went home to {home.Name}, and did not forget {ours.Name}." : $"{head.Name} sent {person.Name} back to {home.Name}.");
    }

    // ---------------- under someone's wing ----------------

    public static string? MentorRefusal(World w, Character? me, Character? mentor)
    {
        if (me?.Alive != true || mentor?.Alive != true || me.Id == mentor.Id) return "no such person";
        if (me.CareerTrack.Length == 0 || mentor.CareerTrack != me.CareerTrack) return "not of your service";
        if (mentor.CareerRank <= me.CareerRank) return "not senior to you";
        if (mentor.Age < me.Age + 8) return "too near your own age to be a mentor";
        if (w.AtWar(me.HouseId, mentor.HouseId)) return "your houses are at war";
        int regard = w.GetRelationship(mentor.Id, me.Id)?.Disposition ?? 0;
        return regard >= 10 ? null : $"{Pronoun.He(mentor)} {Pronoun.Verb(mentor, "do", "does")} not think enough of you (regard {Counted.Figure(regard)}, needs 10)";
    }

    public static void TakeMentor(World w, Character me, Character mentor)
    {
        me.MentorId = mentor.Id; me.JoinedTurn = w.Turn;
        foreach (var (a, b) in new[] { (me.Id, mentor.Id), (mentor.Id, me.Id) })
        { var r = w.Relationship(a, b); if (r.Bond == BondType.None) { r.Bond = BondType.Sworn; r.BondStrength = 30; } RegardBook.Move(w, a, b, 10, RegardBook.Mentor); }
        w.Log($"{mentor.Name} of {w.House(mentor.HouseId)?.Name} took {me.Name} under {Pronoun.His(mentor)} wing.");
    }

    public const int SeeksMentorUntil = 32; public const string KinMentorFlag = "kin_found_a_mentor", FoundMentorChar = "found_a_mentor";
    /// <summary>A relative's mentor teaches as the head's does: every third year, a step in what they are furthest ahead in.</summary>
    private static void TeachKin(World w, Character pupil, Character mentor)
    {
        if (w.Turn <= pupil.JoinedTurn || (w.Turn - pupil.JoinedTurn) % MentorEvery != 0) return;
        string skill = EducationSystem.Lesson(mentor, pupil); if (skill.Length == 0) skill = mentor.Skills.Where(kv => kv.Value > pupil.Skill(kv.Key) && pupil.Skill(kv.Key) < EducationSystem.Ceiling(pupil, kv.Key)).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).FirstOrDefault() ?? "";
        if (skill.Length == 0) { pupil.MentorId = ""; w.Log($"{mentor.Name} had taught {pupil.Name} what {Pronoun.He(mentor)} had to teach."); return; }
        if (!EducationSystem.Step(w, pupil, skill)) return;
        Regard(w, pupil, mentor, 3); w.Log($"{pupil.Name} had learned something of {skill} from {mentor.Name}.");
        // one of the house bringing on another of it is the head's to notice, or not
        if (mentor.HouseId == pupil.HouseId && mentor.Id != w.ProtagonistId) { mentor.Flags.Add(EducationSystem.TaughtKinChar); EducationSystem.Mark(w, EducationSystem.KinTaughtFlag); }
    }

    /// <summary>What a mentor passes on: every third year, a step in the skill they are best at, while the pupil is behind them.</summary>
    private static void Teach(World w, Character pupil, Character mentor)
    {
        if (w.Turn <= pupil.JoinedTurn || (w.Turn - pupil.JoinedTurn) % MentorEvery != 0) return;
        var best = mentor.Skills.Where(kv => kv.Value > pupil.Skill(kv.Key) && pupil.Skill(kv.Key) < EducationSystem.Ceiling(pupil, kv.Key)).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).FirstOrDefault();
        if (best.Key == null || !EducationSystem.Step(w, pupil, best.Key)) return;
        Regard(w, pupil, mentor, 3);
        if (pupil.Id == w.ProtagonistId) Mark(w, MentorTaughtFlag);
        w.Log($"{pupil.Name} had learned something of {best.Key} from {mentor.Name}.");
    }

    // ---------------- delegation ----------------

    /// <summary>How good this person is at a duty: their best relevant skill.</summary>
    public static int Fit(Character c, string role) => role switch
    {
        Steward => Math.Max(c.Skill("administration"), c.Skill("economics")),
        Chancellor => Math.Max(c.Skill("oratory"), Math.Max(c.Skill("law"), c.Skill("charisma"))),
        Spymaster => c.Skill("intrigue"),
        Envoy => Math.Max(c.Skill("diplomacy"), c.Skill("charisma")),
        Advocate => Math.Max(c.Skill("law"), c.Skill("oratory")),
        _ => Math.Max(c.Skill("logistics"), Math.Max(c.Skill("leadership"), c.Skill("tactics")))
    };
    public static string RoleName(string role) => role switch { Steward => "Steward", Chancellor => "Chancellor", Spymaster => "Spymaster", Envoy => "Envoy", Advocate => "Advocate", _ => "Marshal" };
    public static string RoleDoes(string role) => role switch
    {
        Steward => "builds on the house's worlds and enlarges its ventures",
        Chancellor => "declares the house's vote on what the Senate decides this year, where you have not",
        Spymaster => "keeps the house's reports on other houses' fleets fresh, watches one house closely, or watches your own",
        Envoy => "calls on a house or a nation with gifts, and leaves it thinking better of you",
        Advocate => "pleads every suit that names the house, and comes to terms where you have said so",
        _ => "keeps the fleets fuelled and in repair"
    };
    /// <summary>The skill a post teaches whoever holds it, one step every few years.</summary>
    private static string Learns(Character c, string role) => role switch
    {
        Steward => c.Skill("administration") >= c.Skill("economics") ? "administration" : "economics",
        Chancellor => c.Skill("oratory") >= c.Skill("law") ? "oratory" : "law",
        Spymaster => "intrigue",
        Envoy => c.Skill("diplomacy") >= c.Skill("charisma") ? "diplomacy" : "charisma",
        Advocate => c.Skill("law") >= c.Skill("oratory") ? "law" : "oratory",
        _ => c.Skill("logistics") >= c.Skill("leadership") ? "logistics" : "leadership"
    };

    public static List<Character> Eligible(World w, House house) =>
        w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != w.ProtagonistId && c.Age >= Adult && !c.Flags.Contains(DynastySystem.HiddenFlag) && Deeds.Away(w, c) == null)
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

    public static string? AssignRefusal(World w, Character? head, string role, Character? holder)
    {
        if (head?.Alive != true || w.House(head.HouseId) is not { } house) return "no house";
        if (!Roles.Contains(role)) return "no such duty";
        if (holder == null) return house.Duty(role) != null ? null : "nobody holds it";
        if (holder.HouseId != house.Id || !holder.Alive || holder.Id == head.Id) return "not someone of your house";
        if (holder.Age < Adult) return "not of age";
        if (Deeds.Away(w, holder) is { } away) return away;
        if (holder.Flags.Contains(FamilySystem.DefiantFlag) || (w.GetRelationship(holder.Id, head.Id)?.Disposition ?? 0) < FamilySystem.DefyBelow) return $"{Pronoun.He(holder)} will not serve you";
        return house.Duties.Any(d => d.HolderId == holder.Id && d.Role != role) ? $"{Pronoun.He(holder)} {Pronoun.Verb(holder, "hold", "holds")} a duty already" : null;
    }

    /// <summary>Hand a duty to someone, change its reserve, or (holder null) take it back. The post's standing orders go with the post
    /// (<see cref="House.PostOrders"/>): one named to it is told what the last holder was told.</summary>
    public static void Assign(World w, Character head, string role, Character? holder, int reserve)
    {
        var house = w.House(head.HouseId)!; var d = house.Duty(role);
        if (holder == null) { if (d != null) { KeepOrders(house, d); house.Duties.Remove(d); w.Log($"{head.Name} took the {RoleName(role).ToLowerInvariant()}'s work back into {Pronoun.His(head)} own hands."); } return; }
        if (d != null && d.HolderId == holder.Id) { d.Reserve = Math.Max(0, reserve); KeepOrders(house, d); return; }
        if (d != null) { KeepOrders(house, d); house.Duties.Remove(d); }
        string favour = OrdersOf(house, role).Favour; if (!Instructions(w, house, role).Contains(favour)) favour = AsTheyJudge;   // a house told of that is gone
        var nd = new Duty { Role = role, HolderId = holder.Id, Since = w.Turn, Reserve = Math.Max(0, reserve), Favour = favour };
        house.Duties.Add(nd); KeepOrders(house, nd);
        Regard(w, holder, head, 5);
        w.Log($"{head.Name} made {holder.Name} {RoleName(role).ToLowerInvariant()} of {house.Name}.");
    }

    /// <summary>A post's standing orders, as the house keeps them: what the head told it and the reserve it keeps, whoever holds it or
    /// nobody (docs/HOUSEHOLD.md, "Posts a death empties").</summary>
    public static PostOrder OrdersOf(House house, string role) => house.Duty(role) is { } d ? new PostOrder { Favour = d.Favour, Reserve = d.Reserve }
        : house.PostOrders.TryGetValue(role, out var o) ? o : new PostOrder();
    /// <summary>The orders of a post as they stand now, kept with the house so they outlast the holder.</summary>
    public static void KeepOrders(House house, Duty d) => house.PostOrders[d.Role] = new PostOrder { Favour = d.Favour, Reserve = d.Reserve };
    /// <summary>A post's orders in a few words, for what is said when it is empty: "favour credits, leave 5,000 credits in the treasury".</summary>
    public static string OrdersSay(World w, House house, string role)
    {
        var o = OrdersOf(house, role); string told = role == Marshal ? "" : InstructionName(w, role, o.Favour);
        return (told.Length > 0 ? $"\u201c{told}\u201d, " : "") + $"leave {Money.Credits(o.Reserve)} in the treasury";
    }

    /* ---- what a steward is told to favour, and what they would do next (docs/PLAYTHROUGH.md, Medium, Money) ---- */
    public const string FavourVentures = "ventures", FavourHold = "hold";
    /// <summary>What a steward can be told to favour: their own judgment, a thing the house is short of, its ventures, or nothing new.</summary>
    public static readonly string[] Favours = { "", Resource.Credits, Resource.Materials, Resource.Manpower, Resource.Helium3, FavourVentures, FavourHold };
    public static string FavourName(string f, Character? holder = null) => f switch { "" => holder != null ? $"As {Pronoun.He(holder)} {Pronoun.Verb(holder, "judge", "judges")}" : "As they judge", FavourVentures => "The ventures", FavourHold => "Begin nothing new", Resource.Helium3 => "Helium-3", _ => char.ToUpperInvariant(f[0]) + f[1..] };
    public static string FavourDoes(string f) => f switch
    {
        "" => "On each world in turn, the buildings it lacks: a deposit worked first, then the cheapest. The works of its provinces are yours to order, not the steward's. When no building can be begun, a venture is enlarged.",
        FavourVentures => "A venture is enlarged before anything is built; a building only when no venture can be.",
        FavourHold => "Nothing new is begun. What is already rising is still paid for, and the reserve is not touched.",
        Resource.Credits => "What pays best is begun before any other, on whichever world can take one: a building's goods are reckoned at the price the house would get for them, as the build list reckons them. Then the rest as they judge.",
        _ => $"Buildings that yield {(f == Resource.Helium3 ? "helium-3" : f)} are begun before any other, on whichever world can take one; then the rest as they judge.",
    };
    /// <summary>How many things the steward does this year: two with a skill of three, one below it, and with no skill at all nothing one year in two.</summary>
    public static int StewardActsThisYear(World w, Character holder) { int skill = CabinetSystem.Craft(w, holder, Steward); return skill >= 3 ? 2 : skill == 0 && Hash(holder.Id + ":idle:" + w.Turn) % 2 == 0 ? 0 : 1; }

    /// <summary>What of the head's own purse the steward may draw on (docs/QOL_PLAYTEST.md 18; docs/MONEY.md, "The steward and your
    /// purse"): all of it while the head who holds it has given leave, nothing otherwise. The purse is the head's own and no creditor of the
    /// house may touch it (docs/WEALTH.md), so it is never drawn on unasked: the leave is the head's to give, and lapses with them.</summary>
    public static int PurseOpen(World w, House house) => Economy.HeadOf(w, house) is { Alive: true } head && house.PurseLeaveOf == head.Id ? Math.Max(0, head.Purse) : 0;
    /// <summary>What the steward draws on the purse to begin a thing that costs <paramref name="cost"/> and still leave the reserve in
    /// the treasury: nothing while the treasury can pay it and keep the reserve, never more than <paramref name="purse"/>.</summary>
    public static int DrawFor(House house, Duty d, Resources cost, int purse) => Math.Clamp(d.Reserve + cost.Credits - house.Treasury.Credits, 0, Math.Max(0, purse));
    /// <summary>What of the purse the leave opens to one work the steward might begin: all of <paramref name="purse"/> under a standing
    /// leave, and under a leave given for one work (<see cref="House.PurseLeaveFor"/>) that work's alone (round 4, the dynast, C13: a leave
    /// given for one building in year 17 emptied the purse into another in year 27).</summary>
    public static int PurseFor(House house, string did, int purse) => house.PurseLeaveFor.Length > 0 && house.PurseLeaveFor != did ? 0 : purse;
    /// <summary>The thing the steward would begin with leave to draw on the purse, which the treasury alone cannot pay for: what a leave
    /// given from <see cref="PurseWouldHelp"/> is for. Null when there is none.</summary>
    public string? PurseWouldHelpFor(World w, House house, CommandContext ctx) => PurseWouldHelp(w, house, ctx) != null ? StewardPlan(w, house, ctx, asIfLeave: true).next : null;
    /// <summary>A test with the treasury as it would stand with <paramref name="draw"/> in it, and put back as it was.</summary>
    private static bool WithDraw(House house, int draw, Func<bool> test)
    {
        if (draw <= 0) return test();
        house.Treasury.Credits += draw; try { return test(); } finally { house.Treasury.Credits -= draw; }
    }
    /// <summary>The draw itself: credits out of the head's purse into the treasury, or (a negative draw) back again. Booked (in the purse's
    /// book and as what the head has put back from the purse, WealthSystem.Took) only when <paramref name="booked"/>: a draw tried and put
    /// back is not a move.</summary>
    private static void Draw(World w, House house, int amount, bool booked = true) { if (amount == 0 || Economy.HeadOf(w, house) is not { } head) return; head.Purse -= amount; house.Treasury.Credits += amount; if (booked) Booked(w, house, head, amount); }
    private static void Booked(World w, House house, Character head, int amount) { if (house.Id == w.Protagonist?.HouseId) Presentation.PurseBook.Moved(w, amount); WealthSystem.Took(w, head, -amount); }

    /// <summary>Everything the steward might begin, in the order they would try it. Each is tried only if it leaves the reserve and
    /// the materials the sites already rising will want this year (docs/PLAYTHROUGH.md, Easy, F41). <paramref name="purse"/> is what of
    /// the head's purse they may draw on toward it (<see cref="PurseOpen"/>).</summary>
    private IEnumerable<(ICommand cmd, string did, Resources cost, bool favoured, Resources first)> StewardChoices(World w, House house, Character holder, Duty d, int purse = 0) => StewardChoices(w, house, holder, d, (long)d.Reserve, purse);
    private IEnumerable<(ICommand cmd, string did, Resources cost, bool favoured, Resources first)> StewardChoices(World w, House house, Character holder, Duty d, long reserve, int purse)
    {
        if (d.Favour == FavourHold) yield break;
        var owed = HouseAccounts.Total(HouseAccounts.Outgoings(w, _holdings, house));
        bool Spare(Resources first)
        {
            foreach (var r in Resource.All) if (r != Resource.Credits && first.Get(r) > 0 && house.Treasury.Get(r) - first.Get(r) < owed.Get(r)) return false;
            return true;
        }
        bool favours = d.Favour.Length > 0 && d.Favour != FavourVentures, byWorth = d.Favour == Resource.Credits;
        // what a world lacks: the favoured yield first, then world by world, the deposit worked before the rest, cheapest first. Told to
        // favour credits, a building yields credits when the build list says it pays: what it brings a year, its goods at the price the house
        // would get for them, less its keep (BuildYields, HouseValue). The best return comes first. (The persona playtest, round 2, M-16: "Nothing
        // that yields credits can be begun", beside a refinery of rare earths at "+2,835 a year, pays back in 3 years".)
        var buildings = w.HoldingsOf(house.Id).OrderBy(h => h.Id, StringComparer.Ordinal)
            .SelectMany(h => _holdings.Buildings.Where(b => !b.Megastructure && !h.Buildings.Contains(b.Id)).Select(b => (h, b)))
            .Where(x => house.Treasury.Credits + purse - x.b.Cost.Credits >= reserve && Spare(ProjectSystem.Split(x.b.Cost, x.b.BuildTurns).First))
            .Select(x => { double ret = byWorth ? StewardReturn(w, house, x.h, x.b) : 0; return (x.h, x.b, ret, fav: favours && (byWorth ? ret > 0 : x.b.Yield.Get(d.Favour) > 0)); })
            .OrderByDescending(x => x.fav).ThenByDescending(x => x.fav ? x.ret : 0)
            .ThenBy(x => x.h.Id, StringComparer.Ordinal).ThenByDescending(x => x.b.RequiresDeposit != null).ThenBy(x => x.b.Cost.Credits).ThenBy(x => x.b.Id, StringComparer.Ordinal)
            .Select(x => ((ICommand)new BuildCommand(holder.Id, x.h.Id, x.b.Id, _holdings, _titles), $"began {x.b.Name} on {x.h.Name}", x.b.Cost, x.fav, ProjectSystem.Split(x.b.Cost, x.b.BuildTurns).First));
        var ventures = w.BusinessesOf(house.Id).Where(b => b.CompanyId.Length == 0).Select(b => (b, def: _ventures.Def(b.Kind)))
            .Where(x => x.def != null && house.Treasury.Credits + purse - x.def.ExpandCost.Credits >= reserve && Spare(ProjectSystem.Split(x.def.ExpandCost, x.def.BuildTurns).First))
            .Select(x => ((ICommand)new ExpandBusinessCommand(holder.Id, x.b.Id, _ventures), $"enlarged {x.def!.Name}", x.def.ExpandCost, d.Favour == FavourVentures, ProjectSystem.Split(x.def.ExpandCost, Math.Max(1, x.def.BuildTurns)).First));
        foreach (var c in d.Favour == FavourVentures ? ventures.Concat(buildings) : buildings.Concat(ventures)) yield return c;
    }

    /// <summary>What a building would return a year on what it costs, as the build list reckons it: its worth a year at the price the house
    /// would get for its goods, over its cost at this year's prices. Above nought it pays; the higher, the sooner it has paid for itself. The
    /// house's own surplus is not weighed here (the build list weighs it against the year ahead's net), so each good is reckoned as sold.</summary>
    public double StewardReturn(World w, House house, Holding h, BuildingDef b) { var (worth, cost) = StewardWorth(w, house, h, b); return worth * Money.PerUnit < 1 ? 0 : worth / Math.Max(1.0, cost); }
    /// <summary>A building's worth a year at the price the house would get, and its cost at this year's prices, in the books' hundreds.</summary>
    private (double worth, double cost) StewardWorth(World w, House house, Holding h, BuildingDef b)
    {
        var at = Presentation.BuildYields.OfBuilding(w, h, b);
        return (Presentation.HouseValue.Of(w, _trade, house.Id, new Resources(), at.Net, _holdings).Worth, at.CostWorth);
    }

    /// <summary>The building the steward is told to favour that would come first but for the reserve the head set or the materials the
    /// sites already rising will want, and what holds it back: so the card does not say that nothing of the kind can be begun while the
    /// build list offers it (the persona playtest, round 2, M-16: the refinery was three materials short). Null when none is held back so.</summary>
    private string? FavouredHeldBack(World w, House house, Character holder, Duty d, CommandContext ctx, int purse)
    {
        if (d.Favour.Length == 0 || d.Favour is FavourVentures or FavourHold) return null;
        bool byWorth = d.Favour == Resource.Credits; var owed = HouseAccounts.Total(HouseAccounts.Outgoings(w, _holdings, house));
        var ranked = w.HoldingsOf(house.Id).OrderBy(h => h.Id, StringComparer.Ordinal)
            .SelectMany(h => _holdings.Buildings.Where(b => !b.Megastructure && !h.Buildings.Contains(b.Id)).Select(b => (h, b)))
            .Select(x => (x.h, x.b, ret: byWorth ? StewardReturn(w, house, x.h, x.b) : x.b.Yield.Get(d.Favour)))
            .Where(x => x.ret > 0).OrderByDescending(x => x.ret).ThenBy(x => x.h.Id, StringComparer.Ordinal).ThenBy(x => x.b.Id, StringComparer.Ordinal).ToList();
        foreach (var (h, b, _) in ranked)
        {
            var first = ProjectSystem.Split(b.Cost, b.BuildTurns).First;
            // one the house could begin at all, were the money and the goods there (a free slot, the deposit, the rank)
            foreach (var r in Resource.All) house.Treasury.Add(r, first.Get(r));
            bool could; try { could = new BuildCommand(holder.Id, h.Id, b.Id, _holdings, _titles).CanExecute(ctx); } finally { foreach (var r in Resource.All) house.Treasury.Add(r, -first.Get(r)); }
            if (!could) continue;
            string why = "";
            foreach (var r in Resource.All)
                if (r != Resource.Credits && first.Get(r) > 0 && house.Treasury.Get(r) - first.Get(r) < owed.Get(r))
                { why = $"its first share wants {first.Get(r)} {Resource.Label(r)}, and the house has {house.Treasury.Get(r)}{(owed.Get(r) > 0 ? $", of which the sites already rising want {owed.Get(r)}" : "")}"; break; }
            if (why.Length == 0 && house.Treasury.Credits + purse - b.Cost.Credits < d.Reserve)
                why = $"it costs {Money.Credits(b.Cost.Credits)}, which would leave the treasury below the reserve of {Money.Credits(d.Reserve)} you set";
            if (why.Length == 0 && !house.Treasury.CanAfford(first)) why = $"the treasury is {house.Treasury.Short(first)} of its first share";
            if (why.Length == 0) return null;   // it is not held back: the steward will begin it
            string pays = byWorth ? $" would pay best, {Money.SignedExact((long)Math.Round(StewardWorth(w, house, h, b).worth * Money.PerUnit))} a year," : $" would yield {(d.Favour == Resource.Helium3 ? "helium-3" : Resource.Label(d.Favour))},";
            return $"The {b.Name} on {h.Name}{pays} but {why}";
        }
        return null;
    }

    /// <summary>What the steward would do when this year turns, as things stand now: the first thing they would begin and what it
    /// costs, or why nothing, and what they would draw on the head's purse toward it. It is the same list the year's turn works down, so
    /// the two cannot part. <paramref name="asIfLeave"/> reckons it as though the head had given leave to draw on the purse.</summary>
    public (string? next, Resources? cost, int acts, string says, int draw) StewardPlan(World w, House house, CommandContext ctx, bool asIfLeave = false)
    {
        var (d, holder) = StewardOf(w, house); if (d == null || holder == null) return (null, null, 0, "Nobody holds the post.", 0);
        int acts = ActsOf(w, house, holder, d);
        if (d.Favour == FavourHold) return (null, null, acts, "Told to begin nothing new, and will not.", 0);
        if (acts == 0) return (null, null, 0, "Will do nothing this year: one with no skill for the work idles one year in two.", 0);
        int purse = asIfLeave && Economy.HeadOf(w, house) is { Alive: true } head ? Math.Max(0, head.Purse) : PurseOpen(w, house);
        foreach (var (cmd, did, cost, favoured, _) in StewardChoices(w, house, holder, d, purse))
        {
            int draw = DrawFor(house, d, cost, asIfLeave ? purse : PurseFor(house, did, purse));
            if (!WithDraw(house, draw, () => cmd.CanExecute(ctx))) continue;
            // the best of the kind held back is named with what holds it, whether the next of the kind or something else is begun instead
            string unmet = FavouredHeldBack(w, house, holder, d, ctx, purse) is { } heldBack
                    ? $"{heldBack}, so {Pronoun.He(holder)} {(favoured ? Pronoun.Verb(holder, "begin", "begins") + " the next best" : Pronoun.Verb(holder, "do", "does") + " as " + Pronoun.He(holder) + " " + Pronoun.Verb(holder, "judge", "judges"))}. "
                : d.Favour.Length == 0 || favoured ? ""
                : d.Favour == FavourVentures ? $"No venture of the house can be enlarged now, so {Pronoun.He(holder)} {Pronoun.Verb(holder, "build", "builds")}. "
                : d.Favour == Resource.Credits ? $"Nothing that would pay its way in credits can be begun on your worlds now, so {Pronoun.He(holder)} {Pronoun.Verb(holder, "do", "does")} as {Pronoun.He(holder)} {Pronoun.Verb(holder, "judge", "judges")}. "
                : $"Nothing that yields {(d.Favour == Resource.Helium3 ? "helium-3" : d.Favour)} can be begun on your worlds now, so {Pronoun.He(holder)} {Pronoun.Verb(holder, "do", "does")} as {Pronoun.He(holder)} {Pronoun.Verb(holder, "judge", "judges")}. ";
            string drawn = draw > 0 ? $"{Money.Show(draw)} of it is drawn from your purse, so that the treasury keeps the reserve of {Money.Show(d.Reserve)}. " : "";
            return (did, cost, acts, drawn + unmet + (acts > 1 ? "Skilled enough for two things a year: a second follows if the treasury still stands above the reserve after the first." : $"One thing a year, at {Pronoun.His(holder)} skill."), draw);
        }
        if (StewardHeldBack(w, house, holder, d, ctx) is { } held) return (null, null, acts, held.cost.Credits <= 0 ? $"Will begin nothing: the treasury is below the reserve of {Money.Credits(d.Reserve)} you set." : $"Will begin nothing: the cheapest work, {Work(held.did)}, needs {Money.Credits(held.cost.Credits)}, and that would leave the treasury below the reserve of {Money.Credits(d.Reserve)} you set.", 0);
        string favouredHeld = FavouredHeldBack(w, house, holder, d, ctx, purse) is { } fh ? " " + fh + "." : "";
        return (null, null, acts, $"Finds nothing to begin that leaves {Money.Credits(d.Reserve)} in the treasury and the materials the sites already rising will want{(purse > 0 ? ", even with your purse" : "")}.{favouredHeld}", 0);
    }

    /// <summary>How the year ahead names what the steward means to begin: "your steward means to begin the Power Plant on Sorrow".</summary>
    public const string StewardLead = "your steward means to ";
    /// <summary>What the steward means to begin, read from the year ahead's lines, each with what it takes from the treasury then and the
    /// second share it pays as the year turns (round 4, the dynast, I9: "paid by the year as it rises", and the year took both shares),
    /// and whether the first is paid in full by them.</summary>
    public static (List<string> says, bool firstWhole) StewardSays(IReadOnlyList<(string what, Resources cost)> works, Resources? firstCost)
    {
        var says = new List<string>(); bool whole = false;
        for (int i = 0; i < works.Count; i++)
        {
            var (what, cost) = works[i]; if (!what.StartsWith(StewardLead, StringComparison.Ordinal)) continue;
            long net = cost.Credits * (long)Money.PerUnit + cost.Coin;
            string line = what[StewardLead.Length..]; line = char.ToUpperInvariant(line[0]) + line[1..] + (net >= 0 ? $", {Money.Exact(net)} credits from the treasury then" : $", which leaves the treasury {Money.Exact(-net)} credits the richer then");
            int second = i + 1 < works.Count && works[i + 1].what.EndsWith(SecondShareTail, StringComparison.Ordinal) ? works[i + 1].cost.Credits : 0;
            if (second > 0) line += $" and {Money.Show(second)} more as the year turns, its second share";
            if (says.Count == 0 && firstCost != null) whole = cost.Credits + second >= firstCost.Credits;
            says.Add(line);
        }
        return (says, whole);
    }
    /// <summary>How the line of the year ahead for the second share of a work the steward begins ends.</summary>
    public const string SecondShareTail = ", its second share as the year turns";
    /// <summary>What the steward means to begin when this year turns, as things stand (the economic player's E-13: "an economic player
    /// needs to know what automation will spend before it spends it, in the year ahead line, not after"): each thing, in the order they
    /// would begin it, with what it takes from the treasury then, the first year's share of its cost less what they would draw from your
    /// purse toward it. <paramref name="before"/> is what the turn does to the treasury before the steward acts (the works' shares, the
    /// standing orders), reckoned as done. The same list the year's turn works down (<see cref="StewardActs"/>), so the two agree while
    /// nothing changes in the year. Read only: the treasury is put back as it was.</summary>
    public IReadOnlyList<(string what, Resources cost)> StewardAhead(World w, House house, Resources? before = null, List<(string what, int draw)>? draws = null)
    {
        var list = new List<(string what, Resources cost)>();
        var (d, holder) = StewardOf(w, house);
        if (d == null || holder?.Alive != true || d.Favour == FavourHold || (!ReferenceEquals(d, house.Kept) && holder.Id == Economy.HeadOf(w, house)?.Id)) return list;
        int acts = ActsOf(w, house, holder, d); if (acts == 0) return list;
        var ctx = new CommandContext(w, new Praetoria.Core.Rng.SplitMix64Rng(0));
        var shift = new Resources(); if (before != null) foreach (var r in Resource.All) shift.Set(r, before.Get(r));
        int purse = PurseOpen(w, house); var done = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < acts; i++)
        {
            var applied = shift.Clone(); foreach (var r in Resource.All) house.Treasury.Add(r, applied.Get(r));
            bool found = false;
            try
            {
                foreach (var (cmd, did, cost, _, first) in StewardChoices(w, house, holder, d, purse))
                {
                    if (done.Contains(did)) continue;
                    int draw = DrawFor(house, d, cost, PurseFor(house, did, purse));
                    if (!WithDraw(house, draw, () => cmd.CanExecute(ctx))) continue;
                    var line = first.Clone(); line.Credits -= draw;
                    // the draw is named with the work, so a line the purse more than pays reads as what it is (round 4: "your steward means
                    // to begin Helium Skimmers +800")
                    list.Add(($"{StewardLead}{NextVerb(did)}{(draw > 0 ? $", drawing {Money.Show(draw)} from your purse toward it" : "")}", line)); done.Add(did); purse -= draw;
                    if (draw > 0) draws?.Add((Work(did), draw));   // what it draws on the purse, foretold with the purse (I9: "the turn besides −4,000")
                    foreach (var r in Resource.All) shift.Add(r, -line.Get(r));
                    // a work begun as the year ends pays its next share as the new year opens, with every other site's (ProjectSystem.Tick):
                    // foretold with the sites, after the steward has acted (round 4, the dynast: "begin Helium Skimmers on The Spire −800",
                    // and then "the building sites took more than foretold −800")
                    var second = new Resources(); foreach (var r in Resource.All) second.Set(r, Math.Max(0, Math.Min(first.Get(r), cost.Get(r) - first.Get(r))));
                    if (!second.IsEmpty()) list.Add(($"{SecondShare(did)}{SecondShareTail}", second));
                    // and the goods that share will want are held back from the next thing, as the sites' are in the turn (StewardChoices'
                    // owed): a second work foretold on materials the first one's site will want was not begun
                    foreach (var r in Resource.All) if (r != Resource.Credits) shift.Add(r, -second.Get(r));
                    found = true; break;
                }
            }
            finally { foreach (var r in Resource.All) house.Treasury.Add(r, -applied.Get(r)); }
            if (!found) break;
        }
        return list;
    }

    /// <summary>The money trap (docs/QOL_PLAYTEST.md 18: "the steward keeps a 2,000 reserve while the treasury is short and the head's
    /// purse grows"): when the steward would begin nothing for want of money in the treasury and would begin something with leave to
    /// draw on the head's purse, which the head has not given, the line that says so; null otherwise.</summary>
    public string? PurseWouldHelp(World w, House house, CommandContext ctx)
    {
        var (d, holder) = StewardOf(w, house); var head = Economy.HeadOf(w, house);
        if (d == null || holder == null || head == null || head.Purse <= 0 || house.PurseLeaveOf == head.Id || d.Favour == FavourHold) return null;
        if (StewardPlan(w, house, ctx).next != null) return null;
        var with = StewardPlan(w, house, ctx, asIfLeave: true); if (with.next == null || with.draw <= 0) return null;
        return $"The treasury holds {Money.Held(house.Treasury)}, too little to begin anything and keep the steward's reserve of {Money.Show(d.Reserve)}, so {(ReferenceEquals(d, house.Kept) ? "your steward" : holder.Name)} begins nothing. "
             + $"Your own purse holds {Money.Show(head.Purse)}. With leave to draw on it, {Pronoun.He(holder)} would {NextVerb(with.next)}, drawing {Money.Show(with.draw)} from it.";
    }
    /// <summary>How the second share of a work the steward begins is named among the year's outgoings: with the building sites
    /// (TurnStages.ForetoldPartOf).</summary>
    private static string SecondShare(string did) => did.StartsWith("began ", StringComparison.Ordinal) ? "building " + did[6..] : did.StartsWith("enlarged ", StringComparison.Ordinal) ? "building the enlargement of " + did[9..] : "building " + did;
    /// <summary>What a work the steward began took, for the report: the credits and goods now, the second share it pays as the year
    /// turns (as <see cref="StewardAhead"/> foretells it), and the whole: " (5,000 credits now and 5,000 more as the year turns, of
    /// 10,000 in all)", " (600 credits and 4 materials now)".</summary>
    public static string StewardTook(long took, IReadOnlyList<string> goods, Resources first, Resources cost)
    {
        if (took <= 0 && goods.Count == 0) return "";
        var now = new List<string>(); if (took > 0) now.Add($"{Money.Exact(took)} credits"); now.AddRange(goods);
        int second = Math.Max(0, Math.Min(first.Credits, cost.Credits - first.Credits));
        string more = second > 0 ? $" and {Money.Show(second)} more as the year turns" : "";
        string all = first.Credits < cost.Credits ? $", of {Money.Show(cost.Credits)} in all" : "";
        return $" ({SenateSystem.AndList(now)} now{more}{all})";
    }
    private static string NextVerb(string did) => did.StartsWith("began ", StringComparison.Ordinal) ? "begin " + did[6..] : did.StartsWith("enlarged ", StringComparison.Ordinal) ? "enlarge " + did[9..] : did;

    /// <summary>The cheapest thing the steward could begin but for the reserve: the treasury could pay for it, and only the reserve the
    /// head set stops it. Null when the reserve is not what stands in the way.</summary>
    private static string UnpaidHeldKey(string houseId) => "unpaid_held:" + houseId;
    /// <summary>Why the household went unpaid, for the House window's warning: the keep and stipends are the treasury's, paid as the year
    /// turns after the steward's works and before the year's income comes in, and what it held then (round 4, the dynast, I27: "The
    /// treasury could not pay for the household this year" beside a treasury of 3,653; the purse, which was empty, was thought to blame).</summary>
    public static string UnpaidSays(World w, House house) =>
        $"The household's keep and the council's stipends are paid from the treasury as the year turns, after the steward's works and before the year's income comes in. It held {Money.Credits(Math.Max(0, w.Counter(UnpaidHeldKey(house.Id))))} then, too little for all of them. Those unpaid stay, and think the worse of it.";
    /// <summary>A thing the steward did, as the work it is: "Patronage Office on The Spire", "enlarging the Bank".</summary>
    public static string WorkOf(string did) => Work(did);
    private static string Work(string did) => did.StartsWith("began ", StringComparison.Ordinal) ? did[6..] : did.StartsWith("enlarged ", StringComparison.Ordinal) ? "enlarging " + did[9..] : did;
    private (string did, Resources cost)? StewardHeldBack(World w, House house, Character holder, Duty d, CommandContext ctx)
    {
        if (d.Favour == FavourHold || d.Reserve <= 0) return null;
        foreach (var (cmd, did, cost, _, _) in StewardChoices(w, house, holder, d, 0L, 0).Where(x => house.Treasury.Credits - x.cost.Credits < d.Reserve).OrderBy(x => x.cost.Credits).ToList())
            if (cmd.CanExecute(ctx)) return (did, cost);
        return null;
    }

    private void StewardActs(World w, House house, Character holder, Duty d, CommandExecutor executor, CommandContext ctx)
    {
        var done = new List<string>(); int acts = ActsOf(w, house, holder, d), drawn = 0; string? spent = null; bool standing = house.PurseLeaveFor.Length == 0;
        // what the steward begins is foretold in the year ahead (StewardAhead) and booked as their own part of the turn, each thing named
        // with what it took (the economic player's E-13: "the steward finished the Public Granary, which I do not remember choosing")
        using (Praetoria.Core.Diagnostics.Perf.Time("book:steward"))
        for (int i = 0; i < acts; i++)
        {
            bool did = false; int purse = PurseOpen(w, house);
            foreach (var (cmd, said, cost, _, first) in StewardChoices(w, house, holder, d, purse).ToList())
            {
                // with the head's leave, what the treasury lacks to begin it and keep the reserve comes out of the purse; put back if it is not begun
                // drawn as the work is tried, and counted as moved between the purse and the treasury only once it is begun (round 4, the
                // dynast, I14: "32,900 put into the treasury, 32,900 taken from it" of draws tried and put back)
                int draw = DrawFor(house, d, cost, PurseFor(house, said, purse)); Draw(w, house, draw, booked: false);
                long was = house.Treasury.Total; var had = house.Treasury.Clone();
                if (executor.TryExecute(cmd, ctx))
                {
                    long took = was - house.Treasury.Total;
                    // the goods it took are said with the credits (round 4, the newcomer: "+4 materials" promised, and eaten by the steward's
                    // granary unsaid); and the second share the work pays as the year turns, with the sites, is said with the first (I23: "5,000
                    // credits now, of 10,000 in all", and the year took 10,000)
                    var goods = Resource.All.Where(r => r != Resource.Credits && had.Get(r) > house.Treasury.Get(r)).Select(r => $"{Money.Of(r, had.Get(r) - house.Treasury.Get(r))} {Resource.Label(r)}").ToList();
                    done.Add(said + StewardTook(took, goods, first, cost));
                    Presentation.TurnStages.Did(w, house, Presentation.TurnStages.StewardPart, $"{(ReferenceEquals(d, house.Kept) ? "Your steward" : holder.Name)} {said}{(goods.Count > 0 ? $", with {SenateSystem.AndList(goods)} from the stores" : "")}", -took);
                    drawn += draw; did = true;
                    if (draw > 0 && Economy.HeadOf(w, house) is { } drawnFrom) Booked(w, house, drawnFrom, draw);
                    if (draw > 0 && house.PurseLeaveFor == said) { house.PurseLeaveOf = ""; house.PurseLeaveFor = ""; spent = Work(said); }   // a leave given for this work is spent on it
                    break;
                }
                Draw(w, house, -draw, booked: false);
            }
            if (!did) break;
        }
        if (drawn > 0)
        {
            done.Add(spent != null ? $"drew {Money.Show(drawn)} from your purse toward it, with the leave you gave for {spent}, which is spent"
                : standing ? $"drew {Money.Show(drawn)} from your purse toward it, with your standing leave, which you may take back on the Purse tab" : $"drew {Money.Show(drawn)} from your purse toward it, with your leave");
            w.Log($"{(ReferenceEquals(d, house.Kept) ? "The" : holder.Name + ",")} steward of {house.Name}{(ReferenceEquals(d, house.Kept) ? "" : ",")} draws {Money.Credits(drawn)} from the head's own purse, with leave, to keep the reserve.");
        }
        // a steward who is greedy and owes the head nothing helps themselves
        if (!ReferenceEquals(d, house.Kept) && holder.AptitudeTraits.Contains("Greedy") && !holder.NatureTraits.Contains("Honorable") && !holder.NatureTraits.Contains("Loyal") && (w.GetRelationship(holder.Id, w.ProtagonistId)?.Disposition ?? 0) < 10 && house.Treasury.Credits >= 6)
        {
            // taken from the treasury, and said in the year's book as it is taken, without a name: a careful head sees it before anyone
            // reports it (the persona loop, round 2, J-12)
            house.Treasury.Credits -= SkimEach; d.Skimmed += SkimEach; Presentation.TurnStages.Note(w, house, NotAccountedFor, -SkimEach);
            if (d.Skimmed >= SkimAt && d.Skimmed - SkimEach < SkimAt) { Mark(w, SkimsFlag); holder.Flags.Add(SkimmingChar); w.Log($"The accounts of {house.Name} do not add up. {holder.Name} kept them."); }
        }
        d.LastReport = done.Count > 0 ? Cap(string.Join("; ", done)) + "." : d.Favour == FavourHold ? "Began nothing new, as told." : acts == 0 ? "Did little this year."
            : StewardHeldBack(w, house, holder, d, ctx) is { } held ? (held.cost.Credits <= 0 ? $"Began nothing: the treasury is below the reserve of {Money.Credits(d.Reserve)} you set, and that stopped me."
                : $"Began nothing: the cheapest work, {Work(held.did)}, needed {Money.Credits(held.cost.Credits)}, and the reserve of {Money.Credits(d.Reserve)} you set stopped me.")
            : $"Found nothing worth doing with what is above the reserve of {Money.Show(d.Reserve)}.";
    }

    private void MarshalActs(World w, House house, Character holder, Duty d, CommandExecutor executor, CommandContext ctx)
    {
        var done = new List<string>(); var held = new List<string>();
        int hulls = w.Fleets.Values.Where(f => f.OwnerId == house.Id).Sum(f => f.Strength);
        if (hulls > 0)
        {
            int need = Math.Max(1, FleetSystem.FuelBillFor(w, house.Id, _fuelHullsPerUnit));
            if (house.Treasury.Helium3 < need)
            {
                // a skilled marshal buys two years' worth; when the reserve stops that, the year's own is still bought
                var buys = new[] { need - house.Treasury.Helium3 + (CabinetSystem.Craft(w, holder, Marshal) >= 3 ? need : 0), need - house.Treasury.Helium3 }.Distinct()
                    .Select(n => new BuyGoodCommand(holder.Id, Resource.Helium3, n, _trade)).ToList();
                var buy = buys.FirstOrDefault(b => b.Refusal(ctx) == null && house.Treasury.Credits - b.Cost(w) >= d.Reserve);
                if (buy != null && executor.TryExecute(buy, ctx)) done.Add("bought fuel for the year");
                else if (buys[^1].Refusal(ctx) is { } no) held.Add($"bought no fuel: {no}");
                else held.Add($"bought no fuel: it needed {Money.Credits(buys[^1].Cost(w))}, and the reserve of {Money.Credits(d.Reserve)} you set stopped me");
            }
        }
        int refits = 0, unrefitted = 0; string? why = null;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.Moving && !f.LaidUp && f.Readiness < 100).OrderBy(f => f.Readiness).ThenBy(f => f.Id, StringComparer.Ordinal))
        {
            var refit = new RefitFleetCommand(holder.Id, f.Id);
            if (!w.Holdings.Values.Any(h => h.OwnerId == house.Id && h.SystemId == f.SystemId)) continue;   // refitted only in port: away, it is not the marshal's to do
            if (house.Treasury.Credits <= d.Reserve) { unrefitted++; why ??= $"the treasury stands at the reserve of {Money.Credits(d.Reserve)} you set"; continue; }
            if (refit.Refusal(ctx) is { } no) { unrefitted++; why ??= no; continue; }
            if (executor.TryExecute(refit, ctx)) refits++;
        }
        if (refits > 0) done.Add(refits == 1 ? "put a fleet into refit" : $"put {Counted.Fleets(refits)} into refit");
        if (unrefitted > 0) held.Add($"left {(unrefitted == 1 ? "a fleet" : $"{Counted.Fleets(unrefitted)}")} unrefitted: {why}");
        var said = done.Concat(held).ToList();
        d.LastReport = said.Count > 0 ? Cap(string.Join("; ", said)) + "." : hulls == 0 ? "There were no ships of the house to keep last year." : "The fleets wanted nothing this year.";
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    // ---------------- the year ----------------

    public void Tick(World w, CommandExecutor executor, CommandContext ctx)
    {
        foreach (var f in TickFlags) w.WorldFlags.Remove(f);
        foreach (var f in DeedFlags) if (w.WorldFlags.Contains(f) && w.Counter("mark:" + f) < w.Turn - 1) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        var p = w.Protagonist; var house = p != null ? w.House(p.HouseId) : null; if (p is not { Alive: true } || house == null) return;
        foreach (var c in w.Characters.Values) if (!w.HasFlag(WardStayedFlag) && !w.HasFlag(WardLeftFlag)) c.Flags.Remove(WardOfAgeChar);
        if (!w.HasFlag(LeftUnpaidFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(LeftUnpaidChar);   // who left unpaid, for a report to name (docs/events/family.md)

        // the household's own people
        foreach (var c in Found(w, house.Id))
        {
            if (c.Flags.Contains(Ward) && c.Age >= Adult)
            {
                // a ward of age chooses for themselves: to stay, if the house has been good to them
                c.Flags.Remove(Ward); c.Flags.Add(WardOfAgeChar);
                if ((w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0) >= 30 || HomeOf(w, c) == null)
                { c.Flags.Add(Companion); Mark(w, WardStayedFlag); w.Log($"{c.Name}, of age now, chose to stay with {house.Name}."); }
                else { Mark(w, WardLeftFlag); Release(w, p, c, theirChoice: true); if (w.House(c.HouseId) is { } home && Economy.HeadOf(w, home) is { } hh) Regard(w, hh, p, 15); continue; }
            }
            if (c.MentorId == p.Id) Teach(w, c, p);
            if (w.Turn > c.JoinedTurn && (w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0) < 60) Regard(w, c, p, 1);   // a house that keeps you is one you come to think well of
        }

        // Relatives under one another's wing, or under somebody's of another house: the same teaching. And one of the house who has
        // nobody finds a mentor for themselves (docs/HOUSEHOLD.md): of their own service, senior, older, and well disposed.
        var taken = Found(w, house.Id).Select(x => x.Id).ToHashSet();   // those the head took in are the head's to teach, above
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != p.Id && !taken.Contains(c.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            if (c.MentorId.Length > 0 && c.MentorId != p.Id)
            {
                var m = w.Char(c.MentorId);
                if (m?.Alive != true || w.AtWar(c.HouseId, m.HouseId)) { c.MentorId = ""; continue; }
                TeachKin(w, c, m); continue;
            }
            if (c.MentorId.Length > 0 || w.FamilyAutonomy <= 0 || c.Age < Adult || c.Age > SeeksMentorUntil || c.CareerTrack.Length == 0 || Hash(c.Id + ":seeks:" + w.Turn) % 3 != 0) continue;
            var mentor = w.LivingCharacters().Where(m => m.Id != p.Id && MentorRefusal(w, c, m) == null)
                .OrderByDescending(m => m.HouseId == house.Id).ThenByDescending(m => w.GetRelationship(m.Id, c.Id)?.Disposition ?? 0).ThenByDescending(m => m.CareerRank).ThenBy(m => m.Id, StringComparer.Ordinal).FirstOrDefault();
            if (mentor == null) continue;
            TakeMentor(w, c, mentor); Mark(w, KinMentorFlag); c.Flags.Add(FoundMentorChar);
        }
        if (!w.HasFlag(KinMentorFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(FoundMentorChar);

        // whoever has the protagonist under their wing
        if (p.MentorId.Length > 0)
        {
            var m = w.Char(p.MentorId);
            if (m?.Alive != true || w.AtWar(p.HouseId, m.HouseId) || (w.GetRelationship(m.Id, p.Id)?.Disposition ?? 0) < -10)
            {
                w.Log(m?.Alive != true ? $"{m?.Name}, who took {p.Name} under {(m != null ? Pronoun.His(m) : "their")} wing, was dead." : $"{m.Name} would have no more to do with {p.Name}.");
                p.MentorId = ""; Mark(w, m?.Alive != true ? MentorDiedFlag : MentorLostFlag);   // "The Wing Withdrawn" is a letter from the living
            }
            else Teach(w, p, m);
        }

        // people at the door. One left unanswered goes away and says so, and does not come back to the same door for years
        // (docs/PLAYTHROUGH.md, Easy, P103: the same man asked for sixteen years, always "1 more year")
        foreach (var pe in house.Petitions.Where(pe => w.Turn - pe.Since >= PetitionYears && w.Char(pe.PersonId) is { Alive: true }))
        {
            var gone = w.Char(pe.PersonId)!; w.WorldCounters[AskedKey(gone.Id)] = w.Turn;
            w.Log($"{gone.Name}, unanswered at the door of {house.Name}, looks elsewhere.");
            if (house.Id == w.Protagonist?.HouseId) w.Tell("info", $"{gone.Name} waited {PetitionYears} years for an answer and has gone to look elsewhere.", "house:household");
        }
        house.Petitions.RemoveAll(pe => w.Char(pe.PersonId) is not { Alive: true } c || c.HouseId == house.Id || w.Turn - pe.Since >= PetitionYears || TakeInRefusal(w, p, c, pe.As) != null);
        if (house.Petitions.Count == 0 && DoorShutUntil(w, house) == 0 && Found(w, house.Id).Count < Room(house) && Hash(house.Id + ":door:" + w.Turn) % 100 < 14)
        {
            var asker = w.LivingCharacters().Where(c => c.HouseId != house.Id && !World.Outsider(c.HouseId) && c.Age >= 6 && DynastySystem.Spouse(w, c) == null)
                .Select(c => (c, kind: c.Age < Adult ? Ward : c.CareerTrack == p.CareerTrack && p.CareerRank > c.CareerRank ? Protege : Companion))
                .Where(x => (!w.WorldCounters.TryGetValue(AskedKey(x.c.Id), out int asked) || w.Turn - asked >= AskAgainYears) && TakeInRefusal(w, p, x.c, x.kind) == null && Willing(w, p, x.c, x.kind).score >= WillingAt + 10)
                .OrderByDescending(x => Willing(w, p, x.c, x.kind).score + x.c.Skills.Values.Sum()).ThenBy(x => x.c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (asker.c != null)
            {
                house.Petitions.Add(new Petition { PersonId = asker.c.Id, As = asker.kind, Since = w.Turn }); w.WorldCounters[AskedKey(asker.c.Id)] = w.Turn;
                w.Log(asker.kind == Ward ? $"{w.House(asker.c.HouseId)?.Name} asked whether {house.Name} would take {asker.c.Name} as a ward." : $"{asker.c.Name} of {w.House(asker.c.HouseId)?.Name} asked for a place in the household of {house.Name}.");
                // the head is told, so the year in brief says it with how long the asking stands (round 4, veteran C13)
                if (house.Id == w.Protagonist?.HouseId)
                    w.Tell("info", $"{(asker.kind == Ward ? $"{w.House(asker.c.HouseId)?.Name} asks whether your house would take {asker.c.Name} as a ward" : $"{asker.c.Name} of {w.House(asker.c.HouseId)?.Name} asks for a place in your household")}, and will wait for an answer to the end of year {w.Turn + PetitionYears}.", "house:household", asker.c.Id);
            }
        }

        KeepAccounts(w, house, p, executor, ctx);

        // the duties the head has handed out. Whoever holds one carries its mark, so that what is written for a post can find them
        foreach (var c in w.Characters.Values) if (c.HouseId == house.Id) foreach (var role in Roles) c.Flags.Remove(PostFlag(role));
        foreach (var d in house.Duties) KeepOrders(house, d);   // the orders are the post's: whatever takes the holder away below, they stay
        foreach (var d in house.Duties.OrderBy(d => d.Role, StringComparer.Ordinal).ToList())
        {
            var holder = w.Char(d.HolderId);
            if (holder?.Id == p.Id) { house.Duties.Remove(d); w.Log($"{p.Name} was head of {house.Name} now, and the {RoleName(d.Role).ToLowerInvariant()}'s work wanted someone else or {Pronoun.His(p)} own hand."); continue; }
            if (holder?.Alive != true || holder.HouseId != house.Id || holder.Flags.Contains(DynastySystem.HiddenFlag))
            { house.Duties.Remove(d); w.Log($"{house.Name} had no {RoleName(d.Role).ToLowerInvariant()}: the work was the head's again."); continue; }
            if (holder.Flags.Contains(FamilySystem.DefiantFlag) || (w.GetRelationship(holder.Id, p.Id)?.Disposition ?? 0) < FamilySystem.DefyBelow)
            { house.Duties.Remove(d); w.Log($"{holder.Name} laid down the {RoleName(d.Role).ToLowerInvariant()}'s work and would not serve {p.Name}."); continue; }
            holder.Flags.Add(PostFlag(d.Role));
            switch (d.Role)
            {
                case Steward: StewardActs(w, house, holder, d, executor, ctx); break;
                case Chancellor: ChancellorActs(w, house, holder, d); break;
                case Spymaster: SpymasterActs(w, house, p, holder, d); break;
                case Envoy: EnvoyActs(w, house, p, holder, d); break;
                case Advocate: AdvocateActs(w, house, p, holder, d); break;
                default: MarshalActs(w, house, holder, d, executor, ctx); break;
            }
            // they learn the work, and being trusted with it counts for something
            if (w.Turn > d.Since && (w.Turn - d.Since) % PostYearsPerSkill == 0)
            {
                string key = Learns(holder, d.Role);
                if (holder.Skill(key) < Math.Min(SkillFromPostCap, EducationSystem.Ceiling(holder, key))) { holder.Skills[key] = holder.Skill(key) + 1; w.Log($"{holder.Name} had grown into the {RoleName(d.Role).ToLowerInvariant()}'s work."); }
            }
            if ((w.GetRelationship(holder.Id, p.Id)?.Disposition ?? 0) < 60) Regard(w, holder, p, 1);
        }

        // Keeping them (docs/HOUSEHOLD.md): a credit a year for each who is not of the blood, and a stipend into the purse of whoever
        // does the head's work. A house that cannot pay keeps them anyway, and they notice.
        int unpaid = 0;
        // the keep the top bar foretells, booked apart from the rest of the household's step (docs/MONEY.md, "One ledger")
        using (Praetoria.Core.Diagnostics.Perf.Time("book:keep"))
        {
        // One who goes unpaid two years running, and does not think well enough of the head to bear it, goes: a grown person
        // taken in goes home, if there is a home; one doing the head's work lays it down. A child stays where they were put.
        foreach (var c in Found(w, house.Id))
        {
            int keep = KeepOf(c); Presentation.TurnStages.Settled(w, house, "keep", c, -(long)keep * Money.PerUnit);
            if (house.Treasury.Credits >= keep) { house.Treasury.Credits -= keep; w.WorldCounters.Remove(UnpaidKey(c.Id)); continue; }
            unpaid++; Presentation.TurnStages.Unpaid(w, "keep", (long)keep * Money.PerUnit); Presentation.TurnStages.Otherwise(w, house, "keep", $"The keep of {c.Name}, unpaid: the treasury was short", (long)keep * Money.PerUnit); if ((w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0) > -20) Regard(w, c, p, -2);
            int years = w.Counter(UnpaidKey(c.Id)) + 1; w.WorldCounters[UnpaidKey(c.Id)] = years;
            if (years >= LeavesAfter && c.Age >= Adult && (w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0) < StaysAtRegard && HomeOf(w, c) != null)
            {
                w.WorldCounters.Remove(UnpaidKey(c.Id)); Mark(w, LeftUnpaidFlag); c.Flags.Add(LeftUnpaidChar); w.Log($"{c.Name} had gone unpaid in {house.Name} for {Counted.Years(years)}, and went."); Release(w, p, c, theirChoice: true);
            }
        }
        foreach (var d in house.Duties.OrderBy(d => d.Role, StringComparer.Ordinal).ToList())
        {
            if (w.Char(d.HolderId) is not { Alive: true } holder) continue;
            int stipend = PostPay(house);
            if (house.Treasury.Credits >= stipend) { house.Treasury.Credits -= stipend; holder.Purse += stipend; w.WorldCounters.Remove(UnpaidKey(holder.Id)); continue; }
            Presentation.TurnStages.Unpaid(w, "keep", (long)stipend * Money.PerUnit);
            Presentation.TurnStages.Otherwise(w, house, "keep", $"The stipend of {holder.Name}, the {RoleName(d.Role).ToLowerInvariant()}, unpaid: the treasury was short", (long)stipend * Money.PerUnit);
            unpaid++; if ((w.GetRelationship(holder.Id, p.Id)?.Disposition ?? 0) > -20) Regard(w, holder, p, -2);
            int years = w.Counter(UnpaidKey(holder.Id)) + 1; w.WorldCounters[UnpaidKey(holder.Id)] = years;
            if (years >= LeavesAfter && (w.GetRelationship(holder.Id, p.Id)?.Disposition ?? 0) < StaysAtRegard)
            {
                house.Duties.Remove(d); w.WorldCounters.Remove(UnpaidKey(holder.Id)); Mark(w, LeftUnpaidFlag); holder.Flags.Add(LeftUnpaidChar);
                w.Log($"{holder.Name} had done the {RoleName(d.Role).ToLowerInvariant()}'s work unpaid for {Counted.Years(years)}, and laid it down.");
            }
        }
        }
        if (unpaid > 0)
        {
            // a second year running is said as one (docs/PERSONA_PLAYTEST.md, wish 7: the same line year on year)
            int run = w.Counter("unpaid_last:" + house.Id) == w.Turn - 1 ? w.Counter("unpaid_run:" + house.Id) + 1 : 1;
            w.WorldCounters["unpaid_run:" + house.Id] = run; w.WorldCounters["unpaid_last:" + house.Id] = w.Turn;
            w.WorldCounters[UnpaidHeldKey(house.Id)] = house.Treasury.Credits;   // what the treasury held when it fell short, for the warning (I27)
            w.WorldFlags.Add(UnpaidFlag);
            w.Log(run == 1 ? $"{house.Name} could not pay for its household this year. {unpaid} of its people went without, and knew it."
                : $"{house.Name} could not pay for its household again, the {Counted.Nth(run)} year running: {unpaid} of its people went without.");
        }

        var found = Found(w, house.Id);
        if (found.Count > 0) w.WorldFlags.Add(FoundFamilyFlag);
        if (found.Any(c => c.Flags.Contains(Ward))) w.WorldFlags.Add(HasWardFlag);
        if (found.Any(c => c.Flags.Contains(Protege))) w.WorldFlags.Add(HasProtegeFlag);
        if (p.MentorId.Length > 0) w.WorldFlags.Add(HasMentorFlag);
        if (house.Petitions.Count > 0) w.WorldFlags.Add(PetitionFlag);
        if (house.Duties.Count > 0) w.WorldFlags.Add(DelegatedFlag);
    }
}
