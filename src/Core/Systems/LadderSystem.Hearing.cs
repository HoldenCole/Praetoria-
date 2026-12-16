using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

// The hearing before a judge's bench, in words (the persona loop, round 3, the reader of science fiction: "the hearing before my bench,
// about eighteen times in nineteen years, always 'The X have brought House Y before your bench. The law, read plainly, is with ...'").
// Each estate brings one of six cases, each with the people who bring it, what it is about, a thing on the table and the two verdicts a
// judge could speak; the card is told in one of six tellings (the clerk of the court, either advocate, the claimants' own speaker, the
// usher late in the session, the judge's own reading), and says who in the gallery has a tie to the judge (Ties). The case and the
// telling are drawn as the hearing is (DrawHearing) and kept on it: a case the house's bench has heard is not drawn again for
// CaseRestYears while another is left, nor a telling within TellingRestYears (round 4, dynast R2: "The Prospectors Against House Harker"
// in year 9 was year 7's case word for word, and "The Townsfolk Against House Holloway" came in years 8 and 10). By a hash among those
// left, never by chance: a reloaded game says the same. The rules of the hearing (who is in the right, what each finding moves) are
// LadderSystem.Duties.cs's, unchanged.
public static partial class LadderSystem
{
    /// <summary>One case an estate brings before a judge: the claimants, what it is about ({house} is the house before the bench), the same
    /// in a few words for the chronicle, a thing on the table, and the verdict a judge would speak for the claimants and for the house.</summary>
    public sealed record HearingCase(string Claimants, string Matter, string Short, string Thing, string ForClaimants, string ForHouse);

    /// <summary>The cases each estate brings, six apiece.</summary>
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
            new("the insurers", "a hull {house} let founder for the sake of the policy on it", "a hull lost, the insurers say, for its policy",
                "the policy itself, with the hull's name underlined twice, lies open on the table", "“A hull let go pays nothing. Return the money.”", "“Ships are lost. The policy pays.”"),
            new("the counting-houses", "a bill of exchange {house} drew on a bank it knew was empty", "a bill drawn on an empty bank",
                "the bill is passed up to the bench on a tray, held at arm's length, as if it might bite", "“A bill is a promise. Honour it.”", "“The bank failed after. Nobody could know.”"),
            new("the chandlers", "a year's stores {house}'s quartermasters ordered and then would not take", "stores ordered and then refused",
                "a crate of the stores in question sits in the aisle, stencilled with the house's mark", "“Ordered is bought. Take the stores and pay.”", "“They came late and short. No order binds that.”"),
        },
        ["commons"] = new HearingCase[]
        {
            new("the dock crews", "a season's wages owed to the crews who loaded {house}'s hulls", "a season's wages owed to the dock crews",
                "a crew's tally-board, chalked by forty hands, leans against the clerk's desk", "“The work was done. Pay the crews.”", "“They struck for a month. Strikes are not paid.”"),
            new("the tenant farmers", "a field boundary {house}'s surveyors moved in the night", "a boundary stone moved in the night",
                "the old boundary stone itself, brought in on a cart, stands by the door", "“The stone goes back where it stood.”", "“The old line was wrong. The survey stands.”"),
            new("the townsfolk", "a levy {house} collected after it had been forgiven", "a levy collected after it was forgiven",
                "a receipt for the levy, dated a month after the forgiving, is passed along the front bench", "“A forgiven levy is not owed. Pay it back.”", "“It fell due before it was forgiven. It stands.”"),
            new("the miners", "a shaft on one of {house}'s worlds that was shored with cheap props, and fell in", "a shaft shored with cheap props",
                "one of the props, split along its length, lies across the clerk's desk", "“Cheap props were a choice. Pay the families.”", "“Every shaft is a risk. They knew it going down.”"),
            new("the water-carriers", "a town well that {house}'s factor fenced, and began to charge for", "a town well fenced and charged for",
                "the padlock from the fence, cut through, lies in front of the bench", "“A town's well is the town's. Take the fence down.”", "“The house dug it. The house may charge.”"),
            new("the market traders", "stalls {house}'s wardens cleared from a market square to make room for a parade", "market stalls cleared for a parade",
                "a trader's awning, torn down the middle, has been folded on the table", "“A pitch is a trader's living. Pay for the day.”", "“The square is the house's to clear.”"),
        },
        ["officers"] = new HearingCase[]
        {
            new("the frigate's crew", "three months' pay held back from the crew of a frigate {house} laid up", "pay held back from a laid-up frigate's crew",
                "the frigate's last pay-book lies open at the page where the entries stop", "“They stood by the ship. Pay them.”", "“A ship laid up has no crew to pay.”"),
            new("the officers", "a captain {house} put ashore without a board of inquiry", "a captain put ashore without a board",
                "the captain's commission, cut through with one line of red ink, lies on the table", "“No officer goes ashore without a board.”", "“A house chooses who commands its ships.”"),
            new("the transport crews", "rations short-weighed aboard one of {house}'s transports", "rations short-weighed aboard a transport",
                "a sack of hard biscuit is weighed in front of the court, and comes up light", "“The scales do not lie. Make it good.”", "“Biscuit dries on passage. It weighed true at loading.”"),
            new("the families of a lost crew", "a pension {house} promised the families of a crew lost with their ship, and has stopped paying", "a lost crew's pension stopped",
                "the roll of the crew, with a name on every line and a sum beside each, is read into the record", "“A promise to the dead is owed to the living. Pay it.”", "“It was for ten years. Ten years are past.”"),
            new("the boarding party", "prize money {house} kept back from the crew that took a ship", "prize money kept back from a crew",
                "the taken ship's nameplate, prised off its bulkhead, leans against the clerk's desk", "“They took the prize. The prize money is theirs.”", "“The house's hull, the house's prize.”"),
            new("the crew's children", "places at the Academy that {house} promised a crew's children and gave to its own", "Academy places promised and not given",
                "the letter of promise, under the house's seal, is read out by the youngest of the claimants", "“A promise under seal is kept. Give them the places.”", "“Places go to the able. The house chose the able.”"),
        },
        ["old_blood"] = new HearingCase[]
        {
            new("the old families of the valley", "a right of way across {house}'s land that the valley has walked for two centuries", "an old right of way across the house's land",
                "a map older than the Senate, drawn on vellum, is unrolled under two paperweights", "“Two centuries of walking make a road.”", "“A map is not a deed. Shut the gate.”"),
            new("the founder's descendants", "the portrait of an old family's founder, which {house} bought at auction and will not give back", "an old family's portrait, bought at auction",
                "the portrait itself leans against the clerk's desk with its face to the wall", "“Some things are not for sale. It goes home.”", "“It was sold and paid for. It stays.”"),
            new("the old families", "the place in the Landing Day procession that {house} has taken from an older name", "a place in the Landing Day procession",
                "the order of the procession, in the marshal's own hand, is read aloud twice", "“The older name walks first, as it always has.”", "“The order goes by rank now. Keep your place.”"),
            new("the old families of the hill", "an avenue of old trees on {house}'s land, planted by an older house, which it has cut for timber", "an old avenue cut for timber",
                "a slice of one of the trees, every ring of it, is carried in and laid on the table", "“Some things are planted for the ages. Replant, and pay.”", "“Trees on the house's land are the house's to fell.”"),
            new("the keepers of the rolls", "arms {house} has taken up that an old family bore before it died out", "an old family's arms taken up",
                "the old arms, painted on a board, stand beside the house's new ones, and are the same", "“Old arms are not for the taking. Strike them.”", "“The line is gone. The arms are free.”"),
            new("the families of the founding", "the name of one of the seven ships, which {house} has given to a new world of its own", "a seven ships' name given to a new world",
                "a model of the old ship, a thousand years out of date, is set on the clerk's desk", "“The name was theirs a thousand years. Give it back.”", "“Names are not owned. The charter stands.”"),
        },
        ["magistrates"] = new HearingCase[]
        {
            new("the collectors", "dues {house}'s factors kept back from the Reach's treasury", "dues kept back from the treasury",
                "a ledger with two pages glued together is held up to the light", "“Pages are not glued by accident. Pay the dues.”", "“A ledger badly kept is not a theft.”"),
            new("the assessors", "a ledger {house} would not open to the Reach's assessors", "a ledger kept from the assessors",
                "the ledger is on the table, its seals unbroken", "“The assessors may read any book. Open it.”", "“They came without a warrant. The seals stay.”"),
            new("the magistrates", "a debtor {house}'s people took out of the magistrates' custody", "a debtor taken from custody",
                "the warrant lies on the table, with the house's seal pressed across the magistrate's", "“No house takes a prisoner from the court.”", "“The debt was paid that morning. Nobody was held.”"),
            new("the clerks of the mint", "coin {house}'s mint struck light, a grain short in every piece", "coin struck light at the house's mint",
                "a single coin is laid on the assay scales, and the needle stops short of the mark", "“Light coin is theft by the handful. Make it good.”", "“Dies wear. No mint strikes true for ever.”"),
            new("the bailiffs", "a bailiff {house}'s people turned away at the gate of its yards, writ in hand", "a bailiff turned away at a gate",
                "the writ, with a boot-print across it, lies flat on the table", "“A writ is the court's own hand. Nobody turns it away.”", "“The writ named the wrong yard. The gate was right.”"),
            new("the registrars", "a birth {house} entered in the rolls a year late, to bring an heir of age for an office", "a birth entered a year late",
                "the register lies open at the page, and the ink of one line is plainly newer than the rest", "“The roll is the law's memory. Strike the false line.”", "“A clerk's slip, a year ago, mended now.”"),
        },
        ["frontier"] = new HearingCase[]
        {
            new("the homesteaders", "a homestead claim that {house}'s survey took inside its own lines", "a homestead claim taken inside the house's lines",
                "a homesteader's claim-stake, bent nearly double, lies on the table", "“The claim was filed first. The homestead stays.”", "“The survey was filed first. The lines stand.”"),
            new("the prospectors", "salvage in the belt that {house}'s tugs towed off before the finders could", "salvage towed off in the belt",
                "a hull-plate with a prospector's mark burnt into it has been carried in by two porters", "“The mark came first. It goes to the finder.”", "“A mark is not a tow. The tugs keep it.”"),
            new("the settlers", "water on a moon where {house} has begun to sell what the settlers drink", "water rights on a settled moon",
                "a flask of the water in dispute stands on the clerk's desk, and nobody has touched it", "“The settlers came first. The water is theirs.”", "“The house's pumps, the house's water.”"),
            new("the free company", "a contract {house} hired a free company on, and paid in scrip nobody on the rim will take", "a free company paid in scrip",
                "a fistful of the scrip is dropped on the table, and nobody picks it up", "“Pay in coin, as the contract says.”", "“Scrip is coin. The contract says no more.”"),
            new("the beacon-keepers", "a beacon on the rim whose keepers {house} stopped paying", "a rim beacon left unpaid",
                "the beacon's lamp, dark and dented, stands on the floor before the bench", "“A beacon unpaid is a wreck waiting. Pay the keepers.”", "“The beacon was the Senate's to keep, not the house's.”"),
            new("the rim settlers", "papers {house}'s patrols took from settlers at a checkpoint and never gave back", "settlers' papers taken at a checkpoint",
                "a settler's empty case for papers, its clasp broken, is held up for the bench", "“Papers taken are papers owed. Give them back.”", "“Forged papers are taken. These were forged.”"),
        },
    };
    private static readonly HearingCase[] AnyCase =
    {
        new("the petitioners", "a debt {house} says it does not owe", "a debt the house says it does not owe",
            "a sheaf of receipts, tied with string, lies on the table", "“The receipts are plain. The debt is owed.”", "“Receipts can be written by anyone. Nothing is owed.”"),
    };

    /// <summary>The case a hearing is: the one drawn for it (<see cref="DrawHearing"/>), or on a hearing drawn before cases were kept, one
    /// by a hash of the hearing.</summary>
    public static HearingCase CaseOf(OfficeBusiness b)
    {
        var cases = HearingCases.TryGetValue(b.EstateId, out var c) ? c : AnyCase;
        return cases[b.CaseNo >= 0 && b.CaseNo < cases.Length ? b.CaseNo : (int)(Hash(b.Id + ":case") % (uint)cases.Length)];
    }

    /// <summary>Which case a hearing is, as "estate:number" ("frontier:1"): what the house's bench remembers it heard.</summary>
    public static string CaseKey(OfficeBusiness b)
    {
        var cases = HearingCases.TryGetValue(b.EstateId, out var c) ? c : AnyCase;
        return b.EstateId + ":" + Array.IndexOf(cases, CaseOf(b));
    }

    /// <summary>Which telling tells a hearing: the one drawn for it, or on a hearing drawn before tellings were kept, one of the first three
    /// by a hash, as it was told then.</summary>
    public static int TellingOf(OfficeBusiness b) => b.Telling >= 0 && b.Telling < Tellings ? b.Telling : (int)(Hash(b.Id + ":telling") % 3);

    /// <summary>The tellings of a hearing.</summary>
    public const int Tellings = 12;
    /// <summary>Years before the house's bench is given a case it has heard, while another is left: in a judge's life, never.</summary>
    public const int CaseRestYears = 30;
    /// <summary>Years before a telling tells the house's bench a case again, while another is left.</summary>
    public const int TellingRestYears = 8;
    private const string HeardCaseKey = "heard_case:", ToldHearingKey = "hearing_told:";

    /// <summary>A case and a telling for a hearing before one of the house's judges, from <paramref name="estates"/>: one the house's bench
    /// has never heard, else one it has not heard in <see cref="CaseRestYears"/>, else the one heard longest ago, told in a telling it has not
    /// read in <see cref="TellingRestYears"/> (or the one read longest ago), each by a hash of <paramref name="id"/> among those; both are
    /// remembered.</summary>
    public static (string estate, int caseNo, int telling) DrawHearing(World w, IReadOnlyList<string> estates, string id)
    {
        int Rest(string key) => w.WorldCounters.TryGetValue(key, out int y) ? w.Turn - y : int.MaxValue;
        var all = estates.SelectMany(e => Enumerable.Range(0, (HearingCases.TryGetValue(e, out var c) ? c : AnyCase).Length).Select(i => (e, i))).ToList();
        var rested = all.Where(x => Rest(HeardCaseKey + x.e + ":" + x.i) == int.MaxValue).ToList();   // never heard first
        if (rested.Count == 0) rested = all.Where(x => Rest(HeardCaseKey + x.e + ":" + x.i) >= CaseRestYears).ToList();
        if (rested.Count == 0) { int most = all.Max(x => Rest(HeardCaseKey + x.e + ":" + x.i)); rested = all.Where(x => Rest(HeardCaseKey + x.e + ":" + x.i) == most).ToList(); }
        var (estate, no) = rested[(int)(Hash(id + ":case") % (uint)rested.Count)];
        var tellings = Enumerable.Range(0, Tellings).ToList();
        var fresh = tellings.Where(t => Rest(ToldHearingKey + t) >= TellingRestYears).ToList();
        if (fresh.Count == 0) { int most = tellings.Max(t => Rest(ToldHearingKey + t)); fresh = tellings.Where(t => Rest(ToldHearingKey + t) == most).ToList(); }
        int telling = fresh[(int)(Hash(id + ":telling") % (uint)fresh.Count)];
        w.WorldCounters[HeardCaseKey + estate + ":" + no] = w.Turn; w.WorldCounters[ToldHearingKey + telling] = w.Turn;
        return (estate, no, telling);
    }

    /// <summary>Who stands on which side: the claimants as they are named, the house, and the side the plain law is with.</summary>
    private static (string claimants, string house, string right) Sides(World w, OfficeBusiness b)
    {
        var k = CaseOf(b); string house = w.House(b.HouseA)?.Name ?? "the house";
        return (k.Claimants, house, b.RightId == Estate ? k.Claimants : house);
    }

    /// <summary>The hearing as it stands before the judge, 60 to 140 words: one of twelve tellings, the case, the thing on the table, the
    /// plain law, who in the gallery has a tie to the judge, and the turn.</summary>
    public static string HearingSays(World w, PolicyCatalog? policy, OfficeBusiness b)
    {
        var k = CaseOf(b); var (claimants, house, right) = Sides(w, b);
        string matter = k.Matter.Replace("{house}", house), thing = Cap(k.Thing);
        string gallery = Gallery(w, b), law = $"The law, read plainly, is with {right}.", addr = w.Char(b.HolderId) is { CareerRank: >= JusticeRank } ? "Justice" : "Judge";
        return TellingOf(b) switch
        {
            0 => $"“{Cap(claimants)} against {house},” the clerk of the court reads, without looking up. “Over {matter}.” {thing}. {house}'s advocate has brought three juniors and a trunk of paper; the other side has brought what is on the table. "
                 + $"“The law reads plainly, {addr},” the clerk says, a little too quietly. “It is with {right}.” {gallery}The room waits to see whether you agree.",
            1 => $"The advocate for {claimants} is young, and has rehearsed this in front of a mirror. “We are here, {addr}, over {matter},” the advocate says, “and here is the proof.” {thing}. "
                 + $"Across the aisle, {house}'s people study the ceiling, as people do who expect to win anyway. {law} {gallery}Whatever you find, someone in this room will remember it at the next count.",
            2 => $"{house}'s advocate is an old hand, unhurried and polite, who has argued before better judges and would like you to know it. “A small matter, {addr}: {matter}, or so they say. We will not keep you long.” "
                 + $"{thing}, and {claimants} have filled the public benches to watch. {law} {gallery}Behind you the clerk has stopped writing, to hear what you will say.",
            3 => $"{Cap(claimants)} could not run to an advocate, and have sent one of their own to speak, in a borrowed coat. “It is about {matter}, {addr},” the speaker begins, and stops, and begins again. {thing}. "
                 + $"{house} has sent its steward, who sits by the window with the look of someone due elsewhere. {law} {gallery}The clerk dips a pen, and waits on you.",
            4 => $"It is late in the session, and the lamps are lit. “{Cap(claimants)} against {house},” the usher calls to a half-empty room, “over {matter}.” {thing}. "
                 + $"Neither side has much argument left, and each has brought its friends, who do not look at one another. {law} {gallery}You have the last word, and the room would like its supper.",
            5 => $"You read the papers last night, and the room says what they said: {claimants} against {house}, over {matter}, and a year of letters spent on it already. {thing}. "
                 + $"“If it please the bench,” both advocates begin at once, and stop. {law} {gallery}Whatever you find, one side will tell the Concourse that you were bought.",
            // six more (the Circling Heir playthrough of 2026-12-16: a judge of twelve years read the same three tellings word for word, every fourth year)
            6 => $"The court is full for once: somebody has told the Concourse there will be a scene. “{Cap(claimants)} against {house},” the clerk announces, “over {matter}.” {thing}. "
                 + $"Nobody makes a scene. Both advocates are perfectly civil, which is worse. {law} {gallery}The benches lean forward when you pick up the pen.",
            7 => $"{house} has sent no advocate, only a letter, which the clerk reads aloud in a flat voice: the house regrets that pressing business keeps it away, and trusts the bench to see the matter for what it is. "
                 + $"The matter is {matter}. {thing}. {Cap(claimants)} listen to the letter with their arms folded. {law} {gallery}The letter goes on the pile, and the room looks at you.",
            8 => $"Rain on the court's high windows, and wet coats steaming on every bench. “{Cap(claimants)} against {house},” the clerk reads. “Over {matter}.” {thing}. "
                 + $"{house}'s advocate argues for an hour from a book of precedents; the speaker for {claimants} argues for five minutes from memory. {law} {gallery}A coat drips onto the floor while the court waits on you.",
            9 => $"The case has been put off twice already, once for a fever and once for a wedding, and the clerk reads its name with feeling: {claimants} against {house}, over {matter}. {thing}. "
                 + $"Both sides look as though they would settle for anything that ended it, and neither will say so first. {law} {gallery}A third delay, the clerk's face says, will not be granted.",
            10 => $"“{addr}, I will be brief,” says {house}'s advocate, and is not. The case is over {matter}, and by the time the advocate sits down it has a history going back three generations. {thing}. "
                 + $"The speaker for {claimants} stands, says one sentence, and sits again. {law} {gallery}The court goes quiet, and the quiet is yours.",
            _ => $"The first case of the morning, and the court is still cold. {Cap(claimants)} came early and took the front benches; {house} came late and took the rest. “Over {matter},” the clerk reads, blowing on cold fingers. {thing}. "
                 + $"Nobody wants to be the first to raise a voice so early. {law} {gallery}The clerk looks up from the roll, and waits on you.",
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
                // a spouse and kin each have a few ways of sitting there, by the case, so two hearings in a life do not read alike
                // (round 4, the family player, R11: the kin line came back word for word)
                : t.Tie.Kind == Ties.Spouse ? (Hash(b.Id + ":gallery") % 3) switch
                {
                    0 => "sits in the gallery, and has been careful all week not to ask you about it",
                    1 => $"sits in the gallery, near the back, where {he} can leave without being seen to",
                    _ => $"sits in the gallery, and gave you a look over breakfast that meant {he} would",
                }
                : t.Tie.Kin ? (Hash(b.Id + ":gallery") % 4) switch
                {
                    0 => $"sits in the gallery, and has been careful all week not to ask you about it. Nobody has asked {him} either",
                    1 => $"sits in the gallery in {his} best coat, which the whole court notices and nobody mentions",
                    2 => $"sits in the gallery, and has brought nobody with {him}, which is its own kind of message",
                    _ => $"sits in the gallery, and wrote to you on Tuesday about something else entirely",
                }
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
        return string.Join(' ', claimants.Split(' ').Select((x, i) => i > 0 && x is "of" or "the" or "and" or "a" or "an" or "in" or "on" or "to" or "for" ? x : Cap(x))) + " Against " + house;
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
