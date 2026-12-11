using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

// The hearing before a judge's bench, in words (the persona loop, round 3, the reader of science fiction: "the hearing before my bench,
// about eighteen times in nineteen years, always 'The X have brought House Y before your bench. The law, read plainly, is with ...'").
// Each estate brings one of three cases, each with the people who bring it, what it is about, a thing on the table and the two verdicts a
// judge could speak; the card is told by one of three people in the room (the clerk of the court, the claimants' advocate, the house's
// advocate), and says who in the gallery has a tie to the judge (Ties). Which case and which telling is a hash of the hearing: a reloaded
// game says the same. The rules of the hearing (who is in the right, what each finding moves) are LadderSystem.Duties.cs's, unchanged.
public static partial class LadderSystem
{
    /// <summary>One case an estate brings before a judge: the claimants, what it is about ({house} is the house before the bench), the same
    /// in a few words for the chronicle, a thing on the table, and the verdict a judge would speak for the claimants and for the house.</summary>
    public sealed record HearingCase(string Claimants, string Matter, string Short, string Thing, string ForClaimants, string ForHouse);

    /// <summary>The cases each estate brings, three apiece.</summary>
    public static readonly IReadOnlyDictionary<string, HearingCase[]> HearingCases = new Dictionary<string, HearingCase[]>(StringComparer.Ordinal)
    {
        ["merchants"] = new HearingCase[]
        {
            new("the grain factors", "a cargo of grain {house}'s factor took off the quay and never paid for", "a cargo of grain taken off the quay and never paid for",
                "a bill of lading, with the factor's seal on it, lies on the table between them", "“The grain was taken. It will be paid for.”", "“Half the sacks were wet. Nothing is owed.”"),
            new("the warehouse owners", "a warehouse lease {house} broke two years early", "a warehouse lease broken two years early",
                "the lease itself lies on the table, a corner torn where somebody once tried to take it back", "“A lease is a promise. The rent is owed.”", "“The roof fell in. No lease binds a ruin.”"),
            new("the shipping lines", "tolls {house}'s lane-wardens charged twice on the same hulls", "tolls charged twice on the same hulls",
                "two toll-chits for one hull, a day apart, lie side by side on the table", "“One hull, one toll. The second goes back.”", "“Two passages, two tolls. The chits stand.”"),
        },
        ["commons"] = new HearingCase[]
        {
            new("the dock crews", "a season's wages owed to the crews who loaded {house}'s hulls", "a season's wages owed to the dock crews",
                "a crew's tally-board, chalked by forty hands, leans against the clerk's desk", "“The work was done. Pay the crews.”", "“They struck for a month. Strikes are not paid.”"),
            new("the tenant farmers", "a field boundary {house}'s surveyors moved in the night", "a boundary stone moved in the night",
                "the old boundary stone itself, brought in on a cart, stands by the door", "“The stone goes back where it stood.”", "“The old line was wrong. The survey stands.”"),
            new("the townsfolk", "a levy {house} collected after it had been forgiven", "a levy collected after it was forgiven",
                "a receipt for the levy, dated a month after the forgiving, is passed along the front bench", "“A forgiven levy is not owed. Pay it back.”", "“It fell due before it was forgiven. It stands.”"),
        },
        ["officers"] = new HearingCase[]
        {
            new("the frigate's crew", "three months' pay held back from the crew of a frigate {house} laid up", "pay held back from a laid-up frigate's crew",
                "the frigate's last pay-book lies open at the page where the entries stop", "“They stood by the ship. Pay them.”", "“A ship laid up has no crew to pay.”"),
            new("the officers", "a captain {house} put ashore without a board of inquiry", "a captain put ashore without a board",
                "the captain's commission, cut through with one line of red ink, lies on the table", "“No officer goes ashore without a board.”", "“A house chooses who commands its ships.”"),
            new("the transport crews", "rations short-weighed aboard one of {house}'s transports", "rations short-weighed aboard a transport",
                "a sack of hard biscuit is weighed in front of the court, and comes up light", "“The scales do not lie. Make it good.”", "“Biscuit dries on passage. It weighed true at loading.”"),
        },
        ["old_blood"] = new HearingCase[]
        {
            new("the old families of the valley", "a right of way across {house}'s land that the valley has walked for two centuries", "an old right of way across the house's land",
                "a map older than the Senate, drawn on vellum, is unrolled under two paperweights", "“Two centuries of walking make a road.”", "“A map is not a deed. Shut the gate.”"),
            new("the founder's descendants", "the portrait of an old family's founder, which {house} bought at auction and will not give back", "an old family's portrait, bought at auction",
                "the portrait itself leans against the clerk's desk with its face to the wall", "“Some things are not for sale. It goes home.”", "“It was sold and paid for. It stays.”"),
            new("the old families", "the place in the Landing Day procession that {house} has taken from an older name", "a place in the Landing Day procession",
                "the order of the procession, in the marshal's own hand, is read aloud twice", "“The older name walks first, as it always has.”", "“The order goes by rank now. Keep your place.”"),
        },
        ["magistrates"] = new HearingCase[]
        {
            new("the collectors", "dues {house}'s factors kept back from the Reach's treasury", "dues kept back from the treasury",
                "a ledger with two pages glued together is held up to the light", "“Pages are not glued by accident. Pay the dues.”", "“A ledger badly kept is not a theft.”"),
            new("the assessors", "a ledger {house} would not open to the Reach's assessors", "a ledger kept from the assessors",
                "the ledger is on the table, its seals unbroken", "“The assessors may read any book. Open it.”", "“They came without a warrant. The seals stay.”"),
            new("the magistrates", "a debtor {house}'s people took out of the magistrates' custody", "a debtor taken from custody",
                "the warrant lies on the table, with the house's seal pressed across the magistrate's", "“No house takes a prisoner from the court.”", "“The debt was paid that morning. Nobody was held.”"),
        },
        ["frontier"] = new HearingCase[]
        {
            new("the homesteaders", "a homestead claim that {house}'s survey took inside its own lines", "a homestead claim taken inside the house's lines",
                "a homesteader's claim-stake, bent nearly double, lies on the table", "“The claim was filed first. The homestead stays.”", "“The survey was filed first. The lines stand.”"),
            new("the prospectors", "salvage in the belt that {house}'s tugs towed off before the finders could", "salvage towed off in the belt",
                "a hull-plate with a prospector's mark burnt into it has been carried in by two porters", "“The mark came first. It goes to the finder.”", "“A mark is not a tow. The tugs keep it.”"),
            new("the settlers", "water on a moon where {house} has begun to sell what the settlers drink", "water rights on a settled moon",
                "a flask of the water in dispute stands on the clerk's desk, and nobody has touched it", "“The settlers came first. The water is theirs.”", "“The house's pumps, the house's water.”"),
        },
    };
    private static readonly HearingCase[] AnyCase =
    {
        new("the petitioners", "a debt {house} says it does not owe", "a debt the house says it does not owe",
            "a sheaf of receipts, tied with string, lies on the table", "“The receipts are plain. The debt is owed.”", "“Receipts can be written by anyone. Nothing is owed.”"),
    };

    /// <summary>The case a hearing is: drawn by a hash of the hearing from its estate's three.</summary>
    public static HearingCase CaseOf(OfficeBusiness b)
    {
        var cases = HearingCases.TryGetValue(b.EstateId, out var c) ? c : AnyCase;
        return cases[(int)(Hash(b.Id + ":case") % (uint)cases.Length)];
    }

    /// <summary>Who stands on which side: the claimants as they are named, the house, and the side the plain law is with.</summary>
    private static (string claimants, string house, string right) Sides(World w, OfficeBusiness b)
    {
        var k = CaseOf(b); string house = w.House(b.HouseA)?.Name ?? "the house";
        return (k.Claimants, house, b.RightId == Estate ? k.Claimants : house);
    }

    /// <summary>The hearing as it stands before the judge, 60 to 110 words: one of three tellings, the case, the thing on the table, the
    /// plain law, who in the gallery has a tie to the judge, and the turn.</summary>
    public static string HearingSays(World w, PolicyCatalog? policy, OfficeBusiness b)
    {
        var k = CaseOf(b); var (claimants, house, right) = Sides(w, b);
        string matter = k.Matter.Replace("{house}", house), thing = Cap(k.Thing);
        string gallery = Gallery(w, b), law = $"The law, read plainly, is with {right}.", addr = w.Char(b.HolderId) is { CareerRank: >= JusticeRank } ? "Justice" : "Judge";
        return (Hash(b.Id + ":telling") % 3) switch
        {
            0 => $"“{Cap(claimants)} against {house},” the clerk of the court reads, without looking up. “Over {matter}.” {thing}. {house}'s advocate has brought three juniors and a trunk of paper; the other side has brought what is on the table. "
                 + $"“The law reads plainly, {addr},” the clerk says, a little too quietly. “It is with {right}.” {gallery}The room waits to see whether you agree.",
            1 => $"The advocate for {claimants} is young, and has rehearsed this in front of a mirror. “We are here, {addr}, over {matter},” the advocate says, “and here is the proof.” {thing}. "
                 + $"Across the aisle, {house}'s people study the ceiling, as people do who expect to win anyway. {law} {gallery}Whatever you find, someone in this room will remember it at the next count.",
            _ => $"{house}'s advocate is an old hand, unhurried and polite, who has argued before better judges and would like you to know it. “A small matter, {addr}: {matter}, or so they say. We will not keep you long.” "
                 + $"{thing}, and {claimants} have filled the public benches to watch. {law} {gallery}Behind you the clerk has stopped writing, to hear what you will say.",
        };
    }

    /// <summary>Who in the gallery has a tie to the judge, in a sentence that ends with a space; "" for nobody (the persona loop, round 3:
    /// "House Corwin is before your bench. Lucan sits in the gallery.").</summary>
    private static string Gallery(World w, OfficeBusiness b)
    {
        if (w.Char(b.HolderId) is not { } judge || w.House(b.HouseA) is not { } h) return "";
        if (Ties.OfHouse(w, judge, h) is { } t)
        {
            var c = t.Who; string named = $"{c.Name}, {t.Tie.Words},", he = Pronoun.He(c), him = Pronoun.Him(c), his = Pronoun.His(c);
            string sits = t.Tie.Hostile ? $"sits in the gallery, and does not look away when you take your seat"
                : t.Tie.Kind == Ties.YearMate ? $"sits in the gallery, and lifts a hand to you as if this were the mess"
                : t.Tie.Kind == Ties.Sworn ? "sits in the gallery, to see what an oath weighs on a bench"
                : t.Tie.Kind == Ties.Friend ? $"sits in the gallery, and has found something in {his} lap to read"
                : t.Tie.Kind == Ties.Mentor ? $"sits in the gallery, as if this were an examination and {he} had set it"
                : t.Tie.Kind == Ties.Spouse ? "sits in the gallery, and has been careful all week not to ask you about it"
                : t.Tie.Kin ? $"sits in the gallery, and has been careful all week not to ask you about it. Nobody has asked {him} either"
                : "sits in the gallery";
            return $"{named} {sits}. ";
        }
        return Ties.FamilyOf(w, judge, h.Id) is { Length: > 0 } fam ? $"{h.Name} is {fam}, and the gallery knows it. " : "";
    }

    /// <summary>A finding on the hearing's card, 4 to 16 words: the verdict the judge would speak, and what it is ("Rule on the law"; "Find
    /// for House Varga, against the law"). The panel's short words are <see cref="DutyLabel"/>.</summary>
    public static string HearingLabel(World w, OfficeBusiness b, string choice)
    {
        var k = CaseOf(b); var (claimants, house, _) = Sides(w, b); bool rightIsHouse = b.RightId != Estate;
        // a choice is said in sixteen words at most (round 3): the verdict, then the finding; a finding against the law that would run
        // longer names no side, since the verdict before it says which
        static string Short(string verdict, string side) =>
            $"{verdict} Find for {side}, against the law." is var full && full.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= LabelWords ? full : $"{verdict} Set the law aside.";
        return choice switch
        {
            Law => $"{(rightIsHouse ? k.ForHouse : k.ForClaimants)} Rule on the law.",
            ForHouse => Short(k.ForHouse, house),
            ForEstate => Short(k.ForClaimants, claimants),
            _ => DutyLabel(choice),
        };
    }

    /// <summary>The most words a hearing's choice is said in.</summary>
    public const int LabelWords = 16;

    /// <summary>The title of the hearing's card: "The Grain Factors Against House Varga".</summary>
    public static string HearingTitle(World w, OfficeBusiness b)
    {
        var (claimants, house, _) = Sides(w, b);
        return string.Join(' ', claimants.Split(' ').Select((x, i) => i > 0 && x is "of" or "the" or "and" ? x : Cap(x))) + " Against " + house;
    }

    /// <summary>The chronicle's line of a hearing decided, in the third person and in one of three tellings: who heard whom, over what, and
    /// for whom it was found.</summary>
    public static string HearingLine(World w, OfficeBusiness b, Character judge, bool forHouse, bool bent)
    {
        var k = CaseOf(b); var (claimants, house, _) = Sides(w, b);
        string winner = forHouse ? house : claimants, against = bent ? ", against the plain reading of the law" : "";
        // what the house is to the judge, where it is anything, in the third person (round 3: "Ruled against House Lucent, my wife's
        // mother's house, on the bench; the card did not know")
        string tie = w.House(b.HouseA) is { } h ? Ties.Third(Ties.HouseWords(w, judge, h), judge) : "", named = tie.Length > 0 ? $"{house}, {tie}," : house;
        return (Hash(b.Id + ":line") % 3) switch
        {
            0 => $"{judge.Name}, on the bench, hears {claimants} against {named} over {k.Short}, and finds for {winner}{against}.",
            1 => $"{Cap(claimants)} bring {named} before {judge.Name} over {k.Short}; {Pronoun.He(judge)} finds for {winner}{against}.",
            _ => $"{judge.Name} finds for {winner}{against}, in the matter of {claimants} against {house}{(tie.Length > 0 ? ", " + tie : "")}: {k.Short}.",
        };
    }

    /// <summary>A house on one side of an appeal, as the judge reads it: its name, and what it is to the judge where it is anything ("House
    /// Lucent, your wife's family,").</summary>
    private static string AppealSide(World w, OfficeBusiness b, string houseId, string name) =>
        w.Char(b.HolderId) is { } judge && w.House(houseId) is { } h && Ties.HouseWords(w, judge, h) is { Length: > 0 } t ? $"{name}, {t}," : name;

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
