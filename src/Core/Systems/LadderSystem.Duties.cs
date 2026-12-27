using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

// The bench and the seat (docs/LADDER.md, "The bench and the seat"). The owner's rule is that every position has work
// (docs/PROCESS.md): a Judge hears a dispute, a Justice hears the appeal against a praetor's bent ruling, and a senator
// spends the year's attention on the audit, on their region or on their bench. Each is one decision a year with consequences
// in regard, the estates' approval, legitimacy and the public's trust in the magistrates.
public static partial class LadderSystem
{
    public const string Hearing = "hearing", Appeal = "appeal", SeatKind = "seat";
    public const string ForHouse = "for_house", ForEstate = "for_estate", Overturn = "overturn", Uphold = "uphold", SendBack = "send_back", Audit = "audit", SpeakRegion = "region", Whip = "whip";
    public const string BenchFlag = "bench_business", SeatFlag = "seat_business", AuditFoundFlag = "audit_found", OverturnedForUsFlag = "ruling_overturned_for_us", AbsentFlag = "not_seen_in_the_senate";
    public const string AbsentKey = "senate_absent_years", AbsentRunKey = "senate_absent_run", ChargeIdleKey = "charge_idle:", Estate = "estate";
    public const int JudgeRank = 2, JusticeRank = 3, AbsentYears = 3;

    // the charge of an office of the Reach: a consul's year, the Treasurer's budget, the Speaker's order of business
    public const string Charge = "charge", Consul = "consul", Treasurer = "treasurer", Speaker = "speaker";
    /// <summary>What a great office's charge left undone costs the house that holds it, in legitimacy; and how the charge is said to be
    /// decided each year, not kept as last year (round 4, the newcomer, B3: "Every year as last year" was on, the Treasurer's charge went
    /// undone, and the brief never said).</summary>
    public const int ChargeLeftLegitimacy = 1;
    public static readonly string ChargeEachYear = $"A great office's charge is decided each year: \u201cEvery year as last year\u201d does not carry it. Left undone, it costs the house {ChargeLeftLegitimacy} legitimacy, and it is noticed.";
    public const string Account = "account", Sweep = "sweep", Party = "party", Balance = "balance", Remit = "remit", Contracts = "contracts", Fair = "fair", Own = "own", Silence = "silence";
    public const string ChargeFlag = "charge_business", RemittedFlag = "levy_remitted_for_us", SilencedFlag = "no_day_in_the_senate";
    public const int SweepBy = 4, SweepCredits = 4, RemitBy = 4, RemitCredits = 5, ContractCredits = 10, BalanceCredits = 5;

    // the desk and the posting: what a rank in the administration or the navy asks of one who holds it and has no command
    public const string Desk = "desk", Posting = "posting";
    public const string Assess = "assess", Press = "press", Skim = "skim", Drill = "drill", Patrol = "patrol", Board = "board";
    /// <summary>A Minister's or a High Treasurer's desk has the governors' returns as well as the house's region's, and a choice of its
    /// own (round 4, the newcomer, D9: "The Minister's desk is word for word the Governor's desk, so the promotion changed nothing I do"):
    /// to send inspectors round the governors, at the house's cost.</summary>
    public const string Inspect = "inspect", HighDesk = "high";
    public const int HighDeskRank = 3, InspectCredits = 3, InspectBy = 2;
    /// <summary>Where the inspectors go: the region that holds loosest, or the house's own where none is loose.</summary>
    public static string InspectRegion(World w, OfficeBusiness b) => Loosest(w) ?? b.RegionId;
    public const string DeskFlag = "desk_business", DeskExposedFlag = "desk_exposed";
    public const int DeskRank = 2, PostingRank = 3, PressCredits = 6, SkimCredits = 6, DrillBy = 4;
    /// <summary>A Governor, a Minister or a High Treasurer: the administration's work is theirs.</summary>
    public static bool AtADesk(Character c) => c.Alive && c.CareerTrack == "stewardship" && c.CareerRank >= DeskRank && !c.Flags.Contains(LifeSystem.RetiredChar) && !c.Flags.Contains(DynastySystem.HiddenFlag);
    /// <summary>A Commander or above with no fleet under them this year.</summary>
    public static bool Ashore(World w, Character c) => c.Alive && c.CareerTrack == "military" && c.CareerRank >= PostingRank && !c.Flags.Contains(LifeSystem.RetiredChar) && !c.Flags.Contains(DynastySystem.HiddenFlag)
        && !w.Fleets.Values.Any(f => f.AdmiralId == c.Id);
    /// <summary>An officer who takes a fleet in the year is no longer ashore: the year's posting, not yet chosen, is struck. Run after
    /// every command (CommandExecutor), so the Duties never offer "a year ashore" to one who has just taken command (round 4, the general:
    /// Tempest Squadron taken, and the posting still said "no fleet under you this year").</summary>
    public static void TookCommand(World w)
    {
        if (!w.OfficeWork.Any(b => b.Kind == Posting && b.Turn == w.Turn && b.Choice.Length == 0)) return;
        w.OfficeWork.RemoveAll(b => b.Kind == Posting && b.Turn == w.Turn && b.Choice.Length == 0 && w.Fleets.Values.Any(f => f.AdmiralId == b.HolderId));
    }

    // the lowest ranks (docs/LADDER.md): a brief for an Aspirant or an Advocate, the ledgers for a Clerk or an Administrator, the
    // watches for a Cadet, an Ensign or a Lieutenant with no command. Small work, and how it is done is the junior's own.
    public const string Brief = "brief", Ledgers = "ledgers", Watch = "watch";
    public const string Plead = "plead", RichClient = "client", PoorClient = "poor", Diligent = "diligent", Useful = "useful", Pad = "pad", Watches = "watches", Volunteer = "volunteer", Mess = "mess";
    public const string JuniorCaughtFlag = "padded_account_found"; public const int ClientCredits = 4, PadCredits = 3;
    private static bool AtWork(Character c) => c.Alive && c.Age >= LifeSystem.Adult && !c.Flags.Contains(LifeSystem.RetiredChar) && !c.Flags.Contains(DynastySystem.HiddenFlag);
    /// <summary>The work a junior's rank gives them this year, or "" if they have none (no service, or a rank with work of its own).</summary>
    public static string JuniorKind(World w, Character c) => !AtWork(c) ? "" : c.CareerTrack switch
    {
        "law" when c.CareerRank < JudgeRank => Brief,
        "stewardship" when c.CareerRank < DeskRank => Ledgers,
        "military" when c.CareerRank < PostingRank && !w.Fleets.Values.Any(f => f.AdmiralId == c.Id) => Watch,
        _ => ""
    };
    public static bool Junior(string kind) => kind is Brief or Ledgers or Watch;

    // ---------------- the thread from year to year: who is above a junior (docs/LADDER.md) ----------------

    public const int StandingAt = 20, StandingOdds = 8, KinBenchOdds = 15, SpokenAfter = 3; public const string SpokenForFlag = "kin_spoken_for", SpokenForChar = "spoken_for";
    /// <summary>The ship a junior officer serves in: a fleet of their own house that somebody else commands; failing that one of
    /// their patron's; failing that one of the house that holds the capital, which is the Reach's own. One with a living
    /// commander before one without.</summary>
    public static Fleet? ShipOf(World w, Character c)
    {
        var house = w.House(c.HouseId); string patron = house?.PatronId ?? "", chair = RegionSystem.CapitalHolder(w)?.Id ?? "";
        int Near(Fleet f) => f.OwnerId == c.HouseId ? 0 : f.OwnerId == patron ? 1 : 2;
        string taken = PatronOf(w, c)?.Id ?? "";   // one who has been taken up serves where their patron commands
        return w.Fleets.Values.Where(f => f.AdmiralId != c.Id && f.Strength > 0 && (f.OwnerId == c.HouseId || (patron.Length > 0 && f.OwnerId == patron) || (chair.Length > 0 && f.OwnerId == chair && PolitySystem.InReach(w, c.HouseId)) || (taken.Length > 0 && f.AdmiralId == taken)))
            .OrderByDescending(f => taken.Length > 0 && f.AdmiralId == taken).ThenBy(Near).ThenByDescending(f => w.Char(f.AdmiralId) is { Alive: true }).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    }
    /// <summary>The one above a junior, by name, and the same one year after year while they live and keep their place: the judge
    /// an advocate appears before, a clerk's senior, a junior officer's captain. One of their own house if it has one.</summary>
    public static Character? Above(World w, Character c)
    {
        string kind = JuniorKind(w, c); if (kind.Length == 0) return null;
        if (PatronOf(w, c) is { } patron) return patron;   // a patron is above them wherever either is posted
        if (kind == Watch) return ShipOf(w, c) is { } ship && w.Char(ship.AdmiralId) is { Alive: true } captain ? captain : null;
        return w.LivingCharacters().Where(x => x.Id != c.Id && (kind == Brief ? OnTheBench(x) : AtADesk(x)) && PolitySystem.InReach(w, x.HouseId) && !FellOut(c, x))
            .OrderByDescending(x => x.HouseId == c.HouseId).ThenBy(x => Hash(c.Id + ":above:" + x.Id)).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
    }
    /// <summary>What the one above them thinks of them: the whole of a junior's standing.</summary>
    public static int Standing(World w, Character junior) => Above(w, junior) is { } above ? w.GetRelationship(above.Id, junior.Id)?.Disposition ?? 0 : 0;
    private static void Noticed(World w, OfficeBusiness b, Character who, int by)
    {
        if (w.Char(b.SubjectId) is not { Alive: true } above || above.Id == who.Id) return;
        RegardBook.Move(w, above.Id, who.Id, by, RegardBook.Duty);
        if (by > 0) w.WorldCounters[UnderKey(who.Id, above.Id)] = w.Counter(UnderKey(who.Id, above.Id)) + 1;   // a year's work under them that they had no fault to find with
    }
    public static string UnderKey(string juniorId, string aboveId) => $"served_under:{juniorId}:{aboveId}";
    /// <summary>One whose senior has come to think well of them, and has had three good years' work of them, is spoken for, once at
    /// each rank, and goes up a step sooner than the years alone would have taken them: never faster than the service allows anybody.</summary>
    private static void SpokenFor(World w, OfficeBusiness b, Character who, bool honest = true)
    {
        int was = who.CareerRank;
        if (w.Char(b.SubjectId) is { Alive: true } above && above.Id != who.Id) { Patronage(w, above, who); Speak(w, above, who); }
        if (honest && who.CareerRank == was) Served(w, who);   // a year of padded accounts is not a year's work
    }
    /// <summary>Years of the year's work done at a step, for the one the player is (docs/UPSTART.md, "The service").</summary>
    public static string ServedKey(string characterId, int rank) => $"served_at:{characterId}:{rank}";
    public const int ServedYears = 4; public const string ServedCounter = "juniors_risen_by_years";
    /// <summary>The years alone: everybody else in a service goes up a step every so often whatever they do
    /// (<see cref="DynastySystem"/>), and the player's own person was the one exception, so that one who began at the bottom and was
    /// never spoken for stayed a cadet for life and could stand for nothing. A junior who does the year's work goes up after
    /// <see cref="ServedYears"/> years of it at a step, never faster than the service allows anybody.</summary>
    private static void Served(World w, Character who)
    {
        if (who.Id != w.ProtagonistId) return;
        string key = ServedKey(who.Id, who.CareerRank); int years = w.Counter(key) + 1; w.WorldCounters[key] = years;
        if (years < ServedYears || who.CareerRank >= (who.Age - DynastySystem.AgeOfMajority) / DynastySystem.YearsPerRank) return;
        w.WorldCounters.Remove(key); who.CareerRank++; Bump(w, ServedCounter);
        LifeSystem.Note(w, who, "office", $"Went up a step after {Counted.Years(years)}{(years == 1 ? "'s" : "'")} work.");
        w.Log($"{who.Name} had done {Counted.Years(years)}{(years == 1 ? "'s" : "'")} work at the bottom of the table, and went up a step in the service: it was the years that did it, and nobody's word.");
    }
    /// <summary>Under a throne no duty of the year is raised (the ladder of elections does not run), and the junior's year at their
    /// service counted for nothing: the persona playtest, round 3, the Imperial Court: "4 years' work at this rank (0 of 4 ...)" in year V
    /// and still in year XVII. Under a throne the year's work at the rank is counted at the year's turn for one who is at it, and the years
    /// raise them a step as they would anybody (<see cref="Served"/>). A senior's word is a Republic's road, and is not offered.</summary>
    public static void ThroneYear(World w)
    {
        if (!w.IsImperium || w.Protagonist is not { Alive: true } p || JuniorKind(w, p).Length == 0) return;
        if (!PolitySystem.InReach(w, p.HouseId)) return;
        Served(w, p);
    }
    private static void Speak(World w, Character above, Character who)
    {
        if ((w.GetRelationship(above.Id, who.Id)?.Disposition ?? 0) < StandingAt) return;
        if (w.Counter(UnderKey(who.Id, above.Id)) < SpokenAfter) return;   // it is the work they have seen, not the name
        if (who.CareerRank >= (who.Age - DynastySystem.AgeOfMajority) / DynastySystem.YearsPerRank) return;
        who.Life ??= new Life(); if (!who.Life.Marks.Add("spoken_for:" + who.CareerRank)) return;
        who.CareerRank++; Bump(w, SpokenCounter); LifeSystem.Note(w, who, "office", $"Was spoken for by {above.Name}, and went up a step.");
        if (who.HouseId == w.Protagonist?.HouseId)
        {
            w.Log($"{above.Name} spoke for {who.Name}, who went up a step in the service sooner than the years alone would have taken {Pronoun.Him(who)}.");
            if (who.Id != w.ProtagonistId) { who.Flags.Add(SpokenForChar); Mark(w, SpokenForFlag); }
        }
    }

    /// <summary>Which kind of charge an office of the Reach carries, or "" if it carries none (the Admiral has the fleets).</summary>
    public static string ChargeOf(OfficeDef? def) => def == null ? "" : def.Elected ? Consul : def.Sphere == "treasury" ? Treasurer : def.Sphere == "senate" ? Speaker : "";
    /// <summary>The choices of a duty as this one stands. A hearing offers "whatever the law says" only for the side the law is against
    /// (persona playtest, round 2, D-15: "The law, read plainly, is with the merchants", yet "Find for the merchants, whatever the law says").</summary>
    public static string[] ChoicesOf(OfficeCatalog offices, OfficeBusiness b) => b.Kind == Hearing ? (b.RightId == Estate ? new[] { Law, ForHouse } : new[] { Law, ForEstate })
        : b.Kind == Desk && b.Matter == HighDesk ? new[] { Assess, Press, Inspect, Skim }
        : b.Kind != Charge ? DutyChoices(b.Kind) : ChargeOf(offices.Def(b.RungId)) switch
    {
        Consul => new[] { Account, Sweep, Party }, Treasurer => new[] { Balance, Remit, Contracts }, _ => new[] { Fair, Own, Silence }
    };
    private static string? Loosest(World w) => w.Regions.Where(kv => kv.Value.Allegiance < 60).OrderBy(kv => kv.Value.Allegiance).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).FirstOrDefault();
    private static string? MostLawless(World w) => w.Regions.Where(kv => kv.Value.Lawlessness >= 20).OrderByDescending(kv => kv.Value.Lawlessness).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).FirstOrDefault();
    /// <summary>The house a Speaker would keep off the floor: the one whose head and the Speaker's think worst of each other.</summary>
    private static House? Enemy(World w, House? of) => of == null ? null : w.Houses.Values.Where(h => h.Id != of.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null)
        .Select(h => (h, bad: Regard(w, of, h) + Regard(w, h, of))).Where(x => x.bad <= -30).OrderBy(x => x.bad).ThenBy(x => x.h.Id, StringComparer.Ordinal).Select(x => x.h).FirstOrDefault();

    /// <summary>One who sits on the bench by their career: a Judge, a Justice, a High Justice.</summary>
    public static bool OnTheBench(Character c) => c.Alive && c.CareerTrack == "law" && c.CareerRank >= JudgeRank && !c.Flags.Contains(LifeSystem.RetiredChar) && !c.Flags.Contains(DynastySystem.HiddenFlag);
    public static OfficeBusiness? DutyOf(World w, string characterId, params string[] kinds) => w.OfficeWork.FirstOrDefault(b => b.HolderId == characterId && b.Choice.Length == 0 && kinds.Contains(b.Kind));
    public static string[] DutyChoices(string kind) => kind == Hearing ? new[] { Law, ForHouse, ForEstate } : kind == Appeal ? new[] { Overturn, SendBack, Uphold } : kind == Desk ? new[] { Assess, Press, Skim }
        : kind == Posting ? new[] { Drill, Patrol, Board } : kind == Brief ? new[] { Plead, RichClient, PoorClient } : kind == Ledgers ? new[] { Diligent, Useful, Pad }
        : kind == Watch ? new[] { Watches, Volunteer, Mess } : new[] { Audit, SpeakRegion, Whip, CommitteeWork };
    private static bool Took(OfficeBusiness b) => b.Choice is Favour or Gift;
    private static string EstateName(PolicyCatalog? policy, string id) => policy?.Estates.FirstOrDefault(e => e.Id == id)?.Name ?? "the petitioners";

    /// <summary>The year's duties: bent rulings go to appeal, the judges of the player's house are given hearings, the player's seat
    /// in the Senate has its year, and one senator of another house audits the accounts.</summary>
    private static void Duties(World w, OfficeCatalog offices, PolicyCatalog? policy)
    {
        var p = w.Protagonist; var mine = p != null ? w.House(p.HouseId) : null; var busy = new HashSet<string>();

        // 1. the appeal: a ruling that went against the plain law last year goes before a Justice who is of none of the houses in it
        foreach (var bent in w.OfficeWork.Where(b => b.Kind == Case && b.Turn == w.Turn - 1 && b.WinnerId.Length > 0 && b.WinnerId != b.RightId && !b.Seen && WeightOf(b) != Doubtful).OrderBy(b => b.Id, StringComparer.Ordinal).ToList())
        {
            bent.Seen = true; var praetor = w.Char(bent.HolderId); if (praetor == null) continue;
            var involved = new[] { bent.HouseA, bent.HouseB, praetor.HouseId };
            var justices = w.LivingCharacters().Where(c => OnTheBench(c) && c.CareerRank >= JusticeRank && !involved.Contains(c.HouseId) && !busy.Contains(c.Id) && PolitySystem.InReach(w, c.HouseId)).ToList();
            var justice = justices.Where(c => c.HouseId == mine?.Id).OrderByDescending(c => c.Id == p?.Id).ThenByDescending(c => c.CareerRank).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault()
                ?? justices.OrderBy(c => Hash(c.Id + ":appeal:" + bent.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (justice == null) continue;
            busy.Add(justice.Id);
            var a = new OfficeBusiness { Id = $"appeal_{w.Turn}_{justice.Id}", RungId = "bench", HolderId = justice.Id, Kind = Appeal, Turn = w.Turn, HouseA = bent.RightId, HouseB = bent.WinnerId, RightId = bent.RightId, SubjectId = praetor.Id, Stake = bent.Stake, Paid = bent.Paid, Matter = bent.Matter, Weight = bent.Weight, Record = bent.Record, Why = bent.Choice };
            if (p != null && justice.Id == p.Id) a.Telling = DrawAppealTelling(w, a.Id);   // told in a telling the player has not read lately
            w.OfficeWork.Add(a);
            if (p == null || justice.Id != p.Id) DecideDuty(w, offices, policy, justice, Appeal, DutyInclination(w, justice, a));
        }
        // 1b. the charge of each office of the Reach: its holder's own to decide, the player's left open
        foreach (var held in w.Offices.OrderBy(o => o.OfficeId, StringComparer.Ordinal).ToList())
        {
            var def = offices.Def(held.OfficeId); var holder = w.Char(held.CharacterId); if (ChargeOf(def).Length == 0 || holder is not { Alive: true } || w.IsImperium) continue;
            var c = new OfficeBusiness { Id = $"charge_{w.Turn}_{held.OfficeId}", RungId = held.OfficeId, HolderId = holder.Id, Kind = Charge, Turn = w.Turn };
            c.RegionId = ChargeOf(def) == Consul ? MostLawless(w) ?? "" : ChargeOf(def) == Treasurer ? Loosest(w) ?? "" : "";
            if (ChargeOf(def) == Speaker) c.HouseA = Enemy(w, w.House(holder.HouseId))?.Id ?? "";
            if (ChargeOf(def) == Treasurer) DrawBudget(w, c);
            w.OfficeWork.Add(c);
            if (p == null || holder.Id != p.Id) DecideDuty(w, offices, policy, holder, Charge, ChargeInclination(w, offices, holder, c));
        }
        if (p is not { Alive: true } || mine == null) return;

        // 2. a hearing for each of the house's people on the bench who has no appeal before them and is not a sitting praetor
        var estates = policy?.Estates.OrderBy(e => e.Id, StringComparer.Ordinal).ToList() ?? new();
        var others = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        if (estates.Count > 0 && others.Count > 0 && PolitySystem.InReach(w, mine.Id))
            foreach (var j in w.LivingCharacters().Where(c => c.HouseId == mine.Id && OnTheBench(c) && !busy.Contains(c.Id) && Seat(w, c.Id)?.OfficeId != Praetor).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
            {
                // the case and its telling: one the house's bench has not heard, told as it has not lately read (round 4, dynast R2)
                string id = $"hearing_{w.Turn}_{j.Id}"; var house = others[(int)(Hash(id) % (uint)others.Count)]; var (estate, caseNo, telling) = DrawHearing(w, estates.Select(e => e.Id).ToList(), id);
                var h = new OfficeBusiness { Id = id, RungId = "bench", HolderId = j.Id, Kind = Hearing, Turn = w.Turn, HouseA = house.Id, EstateId = estate, CaseNo = caseNo, Telling = telling, RightId = Hash(id + ":right") % 2 == 0 ? house.Id : Estate };
                w.OfficeWork.Add(h);
                if (j.Id != p.Id) DecideDuty(w, offices, policy, j, Hearing, DutyInclination(w, j, h));
            }

        // 2b. a desk for each of the house's people who has a rank in the administration, and a posting for each officer of rank
        //     who has no fleet under them this year
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == mine.Id && (AtADesk(c) || Ashore(w, c) || JuniorKind(w, c).Length > 0)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            string kind = AtADesk(c) ? Desk : Ashore(w, c) ? Posting : JuniorKind(w, c);
            var d = new OfficeBusiness { Id = $"{kind}_{w.Turn}_{c.Id}", RungId = kind, HolderId = c.Id, Kind = kind, Turn = w.Turn, RegionId = HomeRegion(w, mine.Id) ?? "" };
            if (kind == Desk && c.CareerRank >= HighDeskRank) d.Matter = HighDesk;   // the higher desk, with its own choice
            if (kind == Brief && others.Count >= 2) { int i = (int)(Hash(d.Id) % (uint)others.Count); d.HouseA = others[i].Id; d.HouseB = others[(i + 1) % others.Count].Id; }   // the client, and the other side
            if (Junior(kind)) { d.SubjectId = Above(w, c)?.Id ?? ""; if (kind == Watch) d.RightId = ShipOf(w, c)?.Id ?? ""; }
            w.OfficeWork.Add(d);
            if (c.Id != p.Id) DecideDuty(w, offices, policy, c, kind, DeskInclination(w, offices, c, d));
        }

        // 3. the seat: the head's year in the Senate
        //    a house with no seat has no senator's year: its head's year is the work of their service (docs/UPSTART.md)
        if (PolitySystem.InReach(w, mine.Id) && OrderSystem.Seated(w, mine) && DutyOf(w, p.Id, Charge) == null)   // one who holds an office of the Reach spends the year on its charge
            w.OfficeWork.Add(new OfficeBusiness { Id = $"seat_{w.Turn}_{p.Id}", RungId = "senate", HolderId = p.Id, Kind = SeatKind, Turn = w.Turn, RegionId = HomeRegion(w, mine.Id) ?? "" });

        // 4. somebody else reads the accounts too: one upright senator a year, and what was taken last year may come out through them
        var auditors = others.Where(h => Economy.HeadOf(w, h) is { } head && (head.NatureTraits.Contains("Honorable") || head.NatureTraits.Contains("Just"))).ToList();
        if (auditors.Count > 0)
        {
            var auditor = auditors[(int)(Hash("auditor:" + w.Turn) % (uint)auditors.Count)];
            var found = w.OfficeWork.Where(b => b.Turn == w.Turn - 1 && Took(b) && !b.Seen && Seat(w, b.HolderId) != null && w.Char(b.HolderId) is { } t && t.HouseId != auditor.Id).OrderBy(b => b.Id, StringComparer.Ordinal).FirstOrDefault();
            if (found != null)
            {
                found.Seen = true;
                if (Hash(found.Id + ":audit") % 2 == 0)
                {
                    var thief = w.Char(found.HolderId)!;
                    w.Log($"{Economy.HeadOf(w, auditor)?.Name} of {auditor.Name}, reading the year's accounts in the Senate, followed the money to {thief.Name}.");
                    Expose(w, offices, thief, found); MoveTrust(w, 2);
                }
            }
        }
    }

    /// <summary>What it is, said to the one who must decide it.</summary>
    public static string DutySays(World w, PolicyCatalog? policy, OfficeBusiness b)
    {
        string a = w.House(b.HouseA)?.Name ?? "a house", bn = w.House(b.HouseB)?.Name ?? "a house";
        return b.Kind switch
        {
            Hearing => HearingSays(w, policy, b),   // a case, a telling and the gallery (LadderSystem.Hearing.cs; the persona loop, round 3)
            // what the case was, and what turned on it (the Circling Heir playthrough, 2026-12-16: the appeal named two houses and a praetor, and
            // never said what the quarrel had been about)
            Appeal => AppealSays(w, b),   // the quarrel, the money, why the praetor ruled so, each side's case (LadderSystem.Appeal.cs)
            Charge => ChargeSays(w, b),
            Desk => b.Matter == HighDesk ? "The returns of the house's region cross your desk, and behind them the governors' own, bound in grey: what each world was assessed, what came in, and what each governor says became of the rest. A Governor answers for a region. You answer for the Governors."
                : "The year's returns from the house's region cross your desk. How they are assessed, and how hard they are collected, is the administration's to say, and this year the administration is you.",
            Posting => "You have a rank and no fleet under you this year. The service finds work for officers ashore, and lets one of your standing choose it.",
            Brief => (b.HouseA.Length > 0 ? $"A brief has come to you: {a} against {bn}, before a lesser court. It is small, and it is yours." : "A brief has come to you, before a lesser court. It is small, and it is yours.") + AboveSays(w, b),
            Ledgers => "A year of the administration's ledgers is yours to keep. Nobody above you reads them unless something is wrong." + AboveSays(w, b),
            Watch => "You are a junior officer with no command. The year is watches, drills, and whatever you make of them." + AboveSays(w, b),
            _ => "The Senate sits, and a year of it is yours to spend. The motions are the chamber's business; this is your own."
        };
    }
    private static string ChargeSays(World w, OfficeBusiness b) => b.RungId.StartsWith("consul")
        ? "The year is in your name. The magistrates answer to you, the Reach's own fleet sails on your word, and your bench expects something of it."
        : b.RungId == "treasurer" ? "The Reach's budget for the year is yours to draw up: what is saved, what is forgiven, and who is given the work." + BudgetSays(b)
        : "The order of business is yours: what the Senate hears, when, and what it never reaches.";
    /// <summary>What a relative does with a desk or a posting: by their nature.</summary>
    public static string DeskInclination(World w, OfficeCatalog offices, Character c, OfficeBusiness b)
    {
        bool honest = c.NatureTraits.Contains("Honorable") || c.NatureTraits.Contains("Just") || c.NatureTraits.Contains("Loyal");
        bool grasping = !honest && (c.NatureTraits.Contains("Ruthless") || c.NatureTraits.Contains("Cruel") || c.Ambition == "amass_a_fortune");
        var choices = DutyChoices(b.Kind);
        if (b.Kind == Brief) return grasping || c.Ambition == "amass_a_fortune" ? RichClient : !honest && Hash(b.Id + ":poor") % 3 == 0 ? PoorClient : Plead;
        if (b.Kind == Ledgers) return grasping && Hash(b.Id + ":take") % 2 == 0 ? Pad : c.NatureTraits.Contains("Ambitious") || c.Ambition == "master_the_senate" ? Useful : Diligent;
        if (b.Kind == Watch) return c.NatureTraits.Contains("Proud") || c.Ambition is "command_a_fleet" or "earn_a_command" ? Volunteer : choices[(int)(Hash(b.Id + ":watch") % 3)];
        if (b.Kind == Desk) return grasping && Hash(b.Id + ":take") % 2 == 0 ? Skim : honest || Hash(b.Id + ":press") % 2 == 0 ? Assess : Press;
        foreach (var ch in new[] { choices[(int)(Hash(b.Id + ":posting") % 3)], Drill, Board }) if (DutyRefusal(w, offices, c, Posting, ch) == null) return ch;
        return Board;
    }

    /// <summary>What an office-holder other than the player does with the year's charge: by their nature.</summary>
    public static string ChargeInclination(World w, OfficeCatalog offices, Character c, OfficeBusiness b)
    {
        bool honest = c.NatureTraits.Contains("Honorable") || c.NatureTraits.Contains("Just");
        bool grasping = !honest && (c.NatureTraits.Contains("Ruthless") || c.NatureTraits.Contains("Cruel") || c.NatureTraits.Contains("Ambitious") || c.Ambition == "amass_a_fortune");
        var choices = ChoicesOf(offices, b); bool second = DutyRefusal(w, offices, c, Charge, choices[1]) == null, third = DutyRefusal(w, offices, c, Charge, choices[2]) == null;
        if (grasping && third && Hash(b.Id + ":take") % 2 == 0) return choices[2];
        if (second && (honest ? Hash(b.Id + ":second") % 2 == 0 : Hash(b.Id + ":second") % 3 != 0)) return choices[1];
        return choices[0];
    }
    public static string DutyChoiceSays(World w, PolicyCatalog? policy, OfficeBusiness b, string choice)
    {
        string a = w.House(b.HouseA)?.Name ?? "the house", bn = w.House(b.HouseB)?.Name ?? "the house", estate = EstateName(policy, b.EstateId).ToLowerInvariant();
        var f = b.Kind == SeatKind && w.Char(b.HolderId) is { } me ? FactionSystem.Of(w, me.HouseId) : null;
        return choice switch
        {
            Law => b.RightId == Estate ? $"Rule on the law, for {estate}. They think the better of your house; {a} thinks the less." : $"Rule on the law, for {a}. It thinks the better of your house; {estate} think the less.",
            ForHouse => $"Find for {a}, whatever the law says. It will remember it, and so will {estate}." + (b.RightId == Estate ? " The law is not with them, and it will be seen." : ""),
            ForEstate => $"Find for {estate}, whatever the law says. The squares like a judge who does." + (b.RightId == Estate ? "" : " The law is not with them; nobody in the squares will mind."),
            Overturn => $"Overturn it. {bn} pays back {(PaidBack(b) > 0 ? $"the {Money.Credits(PaidBack(b))} {a} paid" : "nothing, as nothing was paid")}{(PaidBack(b) < StakeOf(b) ? $" of the {Money.Credits(StakeOf(b))} it was ordered to pay" : "")}; {a} will not forget it, and neither will {bn} or the praetor's house. The magistrates are trusted more.",
            SendBack => RemandChance(w, b) is var turns && turns > 0
                ? $"Send it back to {w.Char(b.SubjectId)?.Name ?? "the praetor"} to look at again. {turns} in 100 the ruling is turned, and {bn} pays back as if it were overturned; otherwise it stands. {a} is at least heard, and the magistrates are trusted a little more."
                : $"Send it back. {w.Char(b.SubjectId)?.Name ?? "The praetor"} {(w.Char(b.SubjectId) is { Alive: true } ? "is out of office" : "is dead")}, and nobody else will turn it: the ruling stands, though {a} is heard, and the magistrates are trusted a little more.",
            Uphold => $"Uphold the praetor. {(w.Char(b.SubjectId) is { } up ? Pronoun.HisCap(up) : "The praetor's")} house and {bn} are obliged to you; {a} is not, and the magistrates are trusted less.",
            Audit => "Read the year's accounts. If a magistrate took money this year you may follow it to them: they are removed, and their house will hate you for it.",
            SpeakRegion => b.RegionId.Length > 0 ? $"Speak for {w.Galaxy?.Region(b.RegionId)?.Name}: it holds a little closer to the Reach, its houses think the better of you, and your house is thought the better of." : "Your house has no worlds to speak for.",
            Plead => "Plead it on the law. You learn the law and something of speaking; if you win, your client's house thinks the better of yours.",
            RichClient => $"Take the side that pays: {Money.Credits(ClientCredits)} to your own purse, and the other house thinks the less of yours.",
            PoorClient => "Plead for somebody who cannot pay. Nothing in it but practice at speaking, and the commons think the better of your house.",
            Diligent => "Keep them exactly. You learn the administration, and the house is a hundred credits the better for it.",
            Useful => "Make yourself useful to those above you. A little influence, a little of how money moves, and less time on the ledgers.",
            Pad => $"Pad an account: {Money.Credits(PadCredits)} to your own purse. One time in five it is found, and it is written against you.",
            Watches => "Stand your watches. You learn your trade.",
            Volunteer => "Volunteer for the patrol. You learn gunnery, the home lanes are a little safer, and one time in ten you come back hurt.",
            Mess => "Make friends in the mess. The officers think the better of your house, the crew you serve with is a little steadier, and you learn something of leading.",
            Assess => "Assess it fairly. The merchants think the better of your house" + (b.RegionId.Length > 0 ? $", {w.Galaxy?.Region(b.RegionId)?.Name} holds a little closer" : "") + ", and the magistrates are trusted a little more.",
            Press => $"Press the collection: {Money.Credits(PressCredits)} more for the house. The commons think the less of it" + (b.RegionId.Length > 0 ? $", and {w.Galaxy?.Region(b.RegionId)?.Name} holds a little less closely." : "."),
            Skim => $"Keep a share: {Money.Credits(SkimCredits)} to your own purse. One time in four the returns are reopened, and you are broken a grade.",
            Inspect => $"Send inspectors round the governors, at {Money.Credits(InspectCredits)} of the house's. The magistrates are trusted more, {w.Galaxy?.Region(InspectRegion(w, b))?.Name ?? "the region they visit"} holds closer to the Reach, and the commons think the better of your house.",
            Drill => $"Drill the house's crews. Every fleet of the house is {DrillBy} the more loyal.",
            Patrol => b.RegionId.Length > 0 ? $"Take a squadron of the house's round the lanes of {w.Galaxy?.Region(b.RegionId)?.Name}: lawlessness there falls by {ReliefBy}." : "The house has no home lanes to patrol.",
            Board => "Sit on a board of inquiry. The officers think the better of your house, the magistrates are trusted a little more, and you gain a little influence.",
            Account => "Call the magistrates to account. Whatever was taken this year is looked for, and what is found is punished. The magistrates are trusted more, and nobody who sits thanks you.",
            Sweep => b.RegionId.Length > 0 ? $"Send the Reach's fleet onto the lanes of {w.Galaxy?.Region(b.RegionId)?.Name}: lawlessness there falls by {SweepBy}, for {Money.Credits(SweepCredits)} of the capital's, and its houses remember it." : "No region is lawless enough to need the fleet.",
            Party => "Spend the year on your bench. Its houses are obliged to you and you gain influence; the magistrates are trusted a little less for it.",
            Balance => BudgetOf(b) is { Surplus: <= 0 } ? $"Balance the books: spend only what came in. Nothing is banked, and the Reach's own fleets go short ({FleetShort} readiness each). Your house is thought the better of."
                : $"Balance the books. {Money.Credits(BalanceSum(b))} are banked in {CapitalPurse(w)}, and your house is thought the better of.",
            Remit => b.RegionId.Length > 0 ? $"Forgive {w.Galaxy?.Region(b.RegionId)?.Name} its levy for the year: it holds closer to the Reach (allegiance +{RemitBy}) for the {Money.Credits(RemitSum(b))} its houses would have paid, out of {CapitalPurse(w)}, and its houses remember it." : "No region holds loosely enough to need it.",
            Contracts => $"Let the Reach's contracts to your own house: {Money.Credits(ContractSum(b))}. The magistrates are trusted less, and one time in four it comes out and the office is taken away.",
            Fair => "Keep the order of business fair. Every bench's leader thinks a little better of you, and so does the Reach.",
            Own => "Bring your own bench's business forward. You gain influence and its leader is obliged; the other benches' leaders are not pleased.",
            Silence => b.HouseA.Length > 0 ? $"Give {w.House(b.HouseA)?.Name} no day in the Senate: whatever they have moved is held over a year. They will hate you for it; those who hate them will not." : "You have no enemy worth the trouble.",
            CommitteeWork => w.Char(b.HolderId) is { } sen && w.House(sen.HouseId) is { } senHouse ? $"Do the work of {CommitteeName(CommitteeOf(w, senHouse))}. Your standing with it rises a point; you learn its business, and it does the Reach a little good."
                : "Do the committee's work.",
            Whip => f == null ? "Your house sits on no bench." : f.LeaderHouseId == w.Char(b.HolderId)?.HouseId ? $"Hold {Counted.Mid(f.Name)} together: every house on your bench thinks a little better of you." : $"Work for {Counted.Mid(f.Name)}: its leader is obliged to you, and you gain a little influence.",
            _ => ""
        };
    }

    /// <summary>The capital's purse, named with whose it is: the treasury of the house that holds the capital, which pays what the Reach's
    /// officers spend and keeps what they bank (round 4, the newcomer, I13: "That leaves 2,600 over" beside "the capital's purse does not
    /// hold it", for 600).</summary>
    public static string CapitalPurse(World w) => RegionSystem.CapitalHolder(w) is { } chair ? $"the capital's purse, which {chair.Name} keeps as holder of the capital" : "the capital's purse";
    /// <summary>Why the capital's purse cannot pay a sum: whose it is, and that the budget's surplus is a reckoning, not coin in it.</summary>
    public static string PurseShort(World w, int need) => RegionSystem.CapitalHolder(w) is null ? "nobody holds the capital, so there is no purse to pay it from"
        : $"{CapitalPurse(w)}, does not hold {Money.Credits(need)}: the year's surplus is a reckoning of the books, not coin in the purse";

    public static string? DutyRefusal(World w, OfficeCatalog offices, Character? who, string kind, string choice)
    {
        var b = who != null ? DutyOf(w, who.Id, kind) : null; if (who?.Alive != true || b == null) return "nothing of the kind is waiting";
        if (!ChoicesOf(offices, b).Contains(choice)) return "not a thing to be done with it";
        if (choice is Sweep or Remit && b.RegionId.Length == 0) return choice == Sweep ? "no region is lawless enough to need the fleet" : "no region holds loosely enough to need it";
        if (choice is Sweep or Remit && (RegionSystem.CapitalHolder(w)?.Treasury.Credits ?? 0) < (choice == Sweep ? SweepCredits : RemitSum(b))) return PurseShort(w, choice == Sweep ? SweepCredits : RemitSum(b));
        if (choice == Patrol && b.RegionId.Length == 0) return "the house has no home lanes to patrol";
        if (choice == Inspect && (w.House(who.HouseId)?.Treasury.Credits ?? 0) < InspectCredits) return $"the inspectors' wages are {Money.Credits(InspectCredits)}, and the house has not got them";
        if (choice is Patrol or Drill && FleetSystem.StrengthOf(w, who.HouseId) <= 0) return "the house has no fleet";
        if (choice == Party && FactionSystem.Of(w, who.HouseId) == null) return "your house sits on no bench";
        if (choice == Silence && b.HouseA.Length == 0) return "you have no enemy worth the trouble";
        if (choice == SpeakRegion && b.RegionId.Length == 0) return "your house has no worlds to speak for";
        if (choice == Whip && FactionSystem.Of(w, who.HouseId) == null) return "your house sits on no bench";
        return null;
    }

    /// <summary>The holder decides. The head's choice of a kind kept "every year as last year" becomes the choice kept.</summary>
    public static void DecideDuty(World w, OfficeCatalog offices, PolicyCatalog? policy, Character who, string kind, string choice)
    {
        TrustOf(w, DutyOf(w, who.Id, kind)!, who); try { DecideDutyIt(w, offices, policy, who, kind, choice); } finally { TrustDone(); }
        if (who.Id == w.ProtagonistId && w.House(who.HouseId) is { } house && house.StandingDuties.ContainsKey(kind)) house.StandingDuties[kind] = choice;
    }

    // ---------------- every year as last year (docs/LADDER.md; docs/QOL_PLAYTEST.md, item 1) ----------------

    /// <summary>The duties the head may leave standing: the same work every year, the seat's year and the work of a rank, and the chores of
    /// a bench and an office (the hearing, the accounts, the works, the praetor's case: persona playtest round 1, H-03), which are kept only
    /// while they are routine (<see cref="Routine"/>). An appeal and a great office's charge differ from year to year and are decided each year.</summary>
    public static bool Standable(string kind) => kind is SeatKind or Desk or Posting or Brief or Ledgers or Watch or Hearing or Accounts or Works or Case;
    /// <summary>Whether a hearing or a year's business is the usual thing, and may be done as last year without asking: not when it is
    /// between the player's own house and another, nor when a party is a house the player's thinks ill of or is thought ill of by
    /// (a rival), at war with, tied to as patron or client, or led by one of the player's blood, nor when one of them has paid the bench.
    /// The accounts and the works always are.</summary>
    public static bool Routine(World w, OfficeBusiness b) => b.Kind is not (Hearing or Case) || NewIn(w, b) == null;
    /// <summary>What makes a hearing or a case more than routine, in a few words; null when nothing does.</summary>
    public static string? NewIn(World w, OfficeBusiness b)
    {
        var p = w.Protagonist; var mine = p != null ? w.House(p.HouseId) : null; if (p == null || mine == null) return "there is nobody to keep it";
        foreach (var id in new[] { b.HouseA, b.HouseB }.Where(id => id.Length > 0 && id != Estate))
        {
            var h = w.House(id); if (h == null) continue;
            if (id == mine.Id) return "your own house is a party to it";
            if (w.Wars.Any(x => x.Between(mine.Id, id))) return $"you are at war with {h.Name}";
            if (mine.PatronId == id || h.PatronId == mine.Id) return $"{h.Name} is your {(mine.PatronId == id ? "patron" : "client")}";
            if (Economy.HeadOf(w, h) is { } head && DynastySystem.AreKin(w, p, head)) return $"{head.Name}, of your own blood, is a party to it";
            if (Regard(w, mine, h) <= -20 || Regard(w, h, mine) <= -20) return $"{h.Name} is a rival of your house";
        }
        if (b.Kind == Case && (BoughtWinner(w, b, p) != null || TieWinner(w, b, p) != null)) return "one of the parties has paid you, or is an old friend or enemy of yours";
        return null;
    }
    /// <summary>The years' duties done as last year, counted for the reports (docs/QA.md).</summary>
    public const string KeptCounter = "duties_kept";
    /// <summary>Whether the head does a kind of duty every year as last year, and with what: null when not; "" while it waits for the
    /// head's first choice; else the choice.</summary>
    public static string? Standing(House house, string kind) => house.StandingDuties.TryGetValue(kind, out var c) ? c : null;
    /// <summary>The head's last choice for a kind of duty, this year's or last year's, or "".</summary>
    public static string LastChoice(World w, string characterId, string kind) =>
        w.OfficeWork.Where(b => b.HolderId == characterId && b.Kind == kind && b.Choice.Length > 0 && b.Choice != "left").OrderByDescending(b => b.Turn).Select(b => b.Choice).FirstOrDefault() ?? "";
    public static string? StandingRefusal(World w, Character? head, string kind)
    {
        if (head?.Alive != true || w.House(head.HouseId) is not { } house || Economy.HeadOf(w, house)?.Id != head.Id) return "not yours to say";
        return Standable(kind) ? null : "that duty is decided each year";
    }
    /// <summary>"Every year as last year", on or off. On, it keeps the last choice made, or waits for the next.</summary>
    public static void SetStanding(World w, Character head, string kind, bool on)
    {
        var house = w.House(head.HouseId)!;
        if (!on) { house.StandingDuties.Remove(kind); return; }
        house.StandingDuties[kind] = LastChoice(w, head.Id, kind) is { Length: > 0 } last ? last : PlainChoice(kind);
    }
    /// <summary>The choice kept when "Every year as last year" is turned on before any choice was made: the plain, honest work of the
    /// duty, said on the switch, so the switch never waits in silence while the year is left (persona playtest round 1, H-01: "the
    /// convenience toggle set the trap").</summary>
    public static string PlainChoice(string kind) => kind switch
    {
        Desk => Assess, Posting => Drill, Brief => Plead, Ledgers => Diligent, Watch => Watches, Hearing => Law, Accounts => Straight, Works => Grain, Case => Law,
        _ => CommitteeWork
    };
    /// <summary>The kept choice for the head's duty of this year, and why it cannot be done now if it cannot: (null, null) when nothing
    /// is kept or nothing waits.</summary>
    public static (string? choice, string? refusal) KeptFor(World w, OfficeCatalog offices, Character head, OfficeBusiness duty)
    {
        if (w.House(head.HouseId) is not { } house || Standing(house, duty.Kind) is not { } kept) return (null, null);
        if (kept.Length == 0) kept = PlainChoice(duty.Kind);   // kept before any choice was made, in a game saved so: the plain work
        if (duty.Kind == Hearing && !ChoicesOf(offices, duty).Contains(kept)) kept = Law;   // a finding "whatever the law says" for the side the law is with this year is a ruling on the law
        if (duty.Kind == Works && DecideRefusal(w, head, kept) != null)   // the works kept: the lanes where none want repair are grain, and grain the purse cannot pay for is nothing (D-19)
            kept = new[] { kept, Grain, Nothing }.First(c => c == Nothing || DecideRefusal(w, head, c) == null);
        if (duty.Kind == Accounts && kept is Relief or Favour && DecideRefusal(w, head, kept) != null) kept = Straight;   // nowhere to send it, or nothing over to take: closed as they stand
        if (NewIn(w, duty) is { } fresh && duty.Kind is Hearing or Case) return (kept, "there is something new in this one: " + fresh);   // a chore with a kinsman, a rival or a bribe in it still asks
        return (kept, duty.Kind is Accounts or Works or Case ? DecideRefusal(w, head, kept) : DutyRefusal(w, offices, head, duty.Kind, kept));
    }
    /// <summary>A choice in the words the duties panel gives it.</summary>
    public static string DutyLabel(string choice) => choice switch
    {
        Law => "Rule on the law", ForHouse => "Find for the house", ForEstate => "Find for the petitioners",
        Overturn => "Overturn the ruling", SendBack => "Send it back", Uphold => "Uphold the praetor",
        Account => "Call the magistrates to account", Sweep => "Send the fleet onto the lanes", Party => "Spend the year on your bench",
        Balance => "Balance the books", Remit => "Forgive a region its levy", Contracts => "Let the contracts to your own house",
        Fair => "Keep the order fair", Own => "Bring your own business forward", Silence => "Give an enemy no day",
        Plead => "Plead it on the law", RichClient => "Take the side that pays", PoorClient => "Plead for one who cannot pay",
        Diligent => "Keep them exactly", Useful => "Make yourself useful", Pad => "Pad an account",
        Watches => "Stand your watches", Volunteer => "Volunteer for the patrol", Mess => "Make friends in the mess",
        Assess => "Assess it fairly", Press => "Press the collection", Skim => "Keep a share", Inspect => "Send inspectors round the governors",
        Drill => "Drill the crews", Patrol => "Patrol the home lanes", Board => "Sit on a board of inquiry",
        Audit => "Read the accounts", SpeakRegion => "Speak for your region", Whip => "Work your bench", CommitteeWork => "Do the committee's work",
        _ => choice.Length == 0 ? choice : char.ToUpperInvariant(choice[0]) + choice[1..].Replace('_', ' '),
    };
    /// <summary>The appeal the player's house won, kept for its report (the events audit, round 4: "The Appeal Goes Your Way" named neither
    /// the suit nor the house it was against, and said every credit had come back when the other house could pay back only part of it): who
    /// struck the ruling, whose ruling it was, for whom and over what; and what came back of what the house had paid.</summary>
    private static void KeepAppeal(World w, OfficeBusiness b, Character justice, string asJustice, Character? praetor, House? winner, int owed, int back)
    {
        string by = asJustice == "justice" ? $"the justice {justice.Name}" : $"{justice.Name}, {asJustice},", them = winner?.Name ?? "The other house";
        Presentation.Said.Keep(w, Presentation.Said.AppealStruck, $"{by} struck from the rolls, in four lines, {(praetor != null ? $"the ruling {praetor.Name} gave" : "the praetor's ruling")} for {winner?.Name ?? "the other house"} over {MatterOf(b)}");
        Presentation.Said.Keep(w, Presentation.Said.AppealRepaid, owed <= 0 ? "nothing comes back with it, for the house had paid nothing"
            : back >= owed ? $"the money has come back, every credit of the {Money.Credits(owed)} the house paid, carried up your steps in the same strongbox it went out in"
            : back > 0 ? $"{them} has sent back {Money.Credits(back)} of the {Money.Credits(owed)} the house paid, for its treasury held no more"
            : $"{them} has sent back nothing of the {Money.Credits(owed)} the house paid, for its treasury was empty");
    }
    private static void DecideDutyIt(World w, OfficeCatalog offices, PolicyCatalog? policy, Character who, string kind, string choice)
    {
        var b = DutyOf(w, who.Id, kind)!; b.Choice = choice; var house = w.House(who.HouseId); var p = w.Protagonist; var mine = p?.HouseId; bool ours = who.HouseId == mine;
        void Legit(int by) { if (house != null && (by < 0 || house.Legitimacy < 80)) LegitimacyBook.Move(w, house, by, LegitimacyBook.Offices, "A duty of office decided"); }
        void Approve(int by) => PolicySystem.Sway(w, who.HouseId, b.EstateId, by);
        switch (kind)
        {
            case Hearing:
            {
                var other = w.House(b.HouseA); bool lawForHouse = b.RightId != Estate; bool forHouse = choice == ForHouse || (choice == Law && lawForHouse);
                Shift(w, other, house, choice == Law ? (forHouse ? 5 : -5) : forHouse ? 8 : -8, RegardBook.Duty);
                Approve(choice == Law ? (forHouse ? -3 : 4) : forHouse ? -6 : 6);
                if (choice == Law) MoveTrust(w, 1); else if (forHouse != lawForHouse && forHouse) MoveTrust(w, -1);   // a lesser court: a ruling bent for a great house is talked of; one bent for the squares is cheered
                if (LifeSystem.FirstTime(w, who, "bench:" + (choice == Law ? "law" : "bent"))) LifeSystem.Note(w, who, "office", choice == Law ? "Sat as a judge and ruled on the law." : "Sat as a judge and ruled as it suited.");
                if (ours && who.Id == p!.Id) w.Log(HearingLine(w, b, who, forHouse, forHouse != lawForHouse));
                break;
            }
            case Appeal:
            {
                var wronged = w.House(b.HouseA); var winner = w.House(b.HouseB); var praetor = w.Char(b.SubjectId); var bench = praetor != null ? w.House(praetor.HouseId) : null;
                // one who holds a magistracy is named by it as well as by the bench, so the chronicle never calls her praetor and justice by turns (round 1, A-11)
                string asJustice = Seat(w, who.Id) is { } held && offices.Rung(held.OfficeId) is { } heldRung ? heldRung.Name.ToLowerInvariant() + ", sitting as a justice" : "justice";
                if (choice == Overturn)
                {
                    int owed = PaidBack(b), back = 0;   // and the house is told what came back of what (round 3)
                    if (wronged != null && winner != null)
                    {
                        back = Math.Min(PaidBack(b), Math.Max(0, winner.Treasury.Credits)); winner.Treasury.Credits -= back; wronged.Treasury.Credits += back;
                        if (back > 0) Presentation.TurnStages.Note(w, winner, $"Paid back to {wronged.Name}, the ruling you won overturned on appeal", -back);
                        if (back > 0) Presentation.TurnStages.Note(w, wronged, $"Paid back by {winner.Name}, the ruling against you overturned on appeal", back);
                        // the ruling on the record says so (persona round 3, politics 19)
                        if (w.Judgments.LastOrDefault(j => j.Kind == "suit" && j.WinnerId == winner.Id && j.LoserId == wronged.Id && j.Turn < b.Turn && j.Overturned == 0) is { } ruled) { ruled.Overturned = w.Turn; ruled.Repaid = back; }
                    }
                    Shift(w, wronged, house, 10, RegardBook.Duty); Shift(w, winner, house, -8, RegardBook.Duty); Shift(w, bench, house, -8, RegardBook.Duty); MoveTrust(w, 3); Legit(1);
                    if (b.HouseA == mine && !ours) { Mark(w, OverturnedForUsFlag); KeepAppeal(w, b, who, asJustice, praetor, winner, owed, back); }
                    if (ours || b.HouseA == mine || b.HouseB == mine || praetor?.HouseId == mine)
                    {
                        w.Log($"{who.Name}, {asJustice}, overturned {praetor?.Name ?? "the praetor"}'s ruling for {winner?.Name}. {(owed > 0 && back == 0 ? $"{winner?.Name} had nothing to pay {wronged?.Name} back with" : back > 0 && back < owed ? $"{winner?.Name} paid {wronged?.Name} back what it could" : $"{winner?.Name} paid {wronged?.Name} back")}, and the ruling was struck from the rolls.");   // and not "pays back" when nothing came back (round 4)
                        if (b.HouseA == mine || b.HouseB == mine) w.Tell(b.HouseA == mine ? "good" : "warn", b.HouseA == mine ? $"{who.Name}, {asJustice}, has overturned the ruling against you: {winner?.Name} pays you back {(owed <= 0 ? "nothing, for nothing was paid" : PaidOf(back, owed))}" : $"{who.Name}, {asJustice}, has overturned the ruling you won: you pay {wronged?.Name} back {(owed <= 0 ? "nothing, for nothing was paid" : PaidOf(back, owed, "your"))}", "senate:ladder");
                    }
                    if (LifeSystem.FirstTime(w, who, "bench:overturn")) LifeSystem.Note(w, who, "office", "Sat as a justice and overturned a bent ruling.");
                }
                else if (choice == Uphold)
                {
                    Shift(w, bench, house, 8, RegardBook.Duty); Shift(w, winner, house, 4, RegardBook.Duty); Shift(w, wronged, house, -10, RegardBook.Duty); MoveTrust(w, -2);
                    // said in the chronicle, as an overturning is (the owner's playtest of 2026-12-16: the appeal's answers wrote nothing)
                    if (ours || b.HouseA == mine || b.HouseB == mine || praetor?.HouseId == mine)
                        w.Log($"{who.Name}, {asJustice}, upheld {praetor?.Name ?? "the praetor"}'s ruling for {winner?.Name} over {MatterOf(b)}. {wronged?.Name} had two courts against it now, and nothing back.");
                }
                else
                {
                    // sent back to the praetor, who may turn it (the owner's playtest of 2026-12-16: "Send it back" promised a hearing that never came)
                    Shift(w, wronged, house, 3, RegardBook.Duty); MoveTrust(w, 1);
                    bool turned = Remanded(w, b); int owed = PaidBack(b), back = 0;
                    if (turned && wronged != null && winner != null)
                    {
                        back = Math.Min(owed, Math.Max(0, winner.Treasury.Credits)); winner.Treasury.Credits -= back; wronged.Treasury.Credits += back;
                        if (back > 0) Presentation.TurnStages.Note(w, winner, $"Paid back to {wronged.Name}, the ruling you won turned by the praetor who gave it", -back);
                        if (back > 0) Presentation.TurnStages.Note(w, wronged, $"Paid back by {winner.Name}, the ruling against you turned by the praetor who gave it", back);
                        if (w.Judgments.LastOrDefault(j => j.Kind == "suit" && j.WinnerId == winner.Id && j.LoserId == wronged.Id && j.Turn < b.Turn && j.Overturned == 0) is { } ruled) { ruled.Overturned = w.Turn; ruled.Repaid = back; }
                        Shift(w, winner, house, -4, RegardBook.Duty);
                    }
                    if (ours || b.HouseA == mine || b.HouseB == mine || praetor?.HouseId == mine)
                    {
                        string prn = praetor?.Name ?? "the praetor";
                        w.Log(turned
                            ? $"{who.Name}, {asJustice}, sent {prn}'s ruling for {winner?.Name} back to be looked at again, and {prn} turned it. {(owed > 0 && back == 0 ? $"{winner?.Name} had nothing to pay {wronged?.Name} back with" : back > 0 ? $"{winner?.Name} paid {wronged?.Name} back {PaidOf(back, owed)}" : "Nothing had been paid, and nothing was owed")}."
                            : $"{who.Name}, {asJustice}, sent {prn}'s ruling for {winner?.Name} back to be looked at again. {Cap(prn)} looked, and let it stand.");
                        if (turned && (b.HouseA == mine || b.HouseB == mine))
                            w.Tell(b.HouseA == mine ? "good" : "warn", b.HouseA == mine ? $"{prn}, asked by the justices to look again, has turned the ruling against you: {winner?.Name} pays you back {(owed <= 0 ? "nothing, for nothing was paid" : PaidOf(back, owed))}"
                                : $"{prn}, asked by the justices to look again, has turned the ruling you won: you pay {wronged?.Name} back {(owed <= 0 ? "nothing, for nothing was paid" : PaidOf(back, owed, "your"))}", "senate:ladder");
                    }
                }
                break;
            }
            case Desk:
            {
                void Estate_(string id, int by) => PolicySystem.Sway(w, who.HouseId, id, by);
                if (choice == Assess) { Estate_("merchants", 2); MoveTrust(w, 1); if (b.RegionId.Length > 0) { var rs = RegionSystem.StateOf(w, b.RegionId); rs.Allegiance = Math.Clamp(rs.Allegiance + 1, 0, 100); } }
                else if (choice == Inspect)
                {
                    string region = InspectRegion(w, b);
                    if (house != null) { house.Treasury.Credits -= InspectCredits; Presentation.TurnStages.Note(w, house, $"Inspectors sent round the governors by {who.Name}", -InspectCredits); }
                    MoveTrust(w, InspectBy); Estate_("commons", 1);
                    if (region.Length > 0) { var rs = RegionSystem.StateOf(w, region); rs.Allegiance = Math.Clamp(rs.Allegiance + InspectBy, 0, 100); }
                    w.Log($"{who.Name} of {house?.Name} sent inspectors round the governors{(w.Galaxy?.Region(region)?.Name is { } rn ? " of " + rn : "")}. Two of them found their accounts read aloud in their own halls.");
                }
                else if (choice == Press)
                {
                    if (house != null) { house.Treasury.Credits += PressCredits; Presentation.TurnStages.Note(w, house, $"The year's collection, pressed by {who.Name} at the desk", PressCredits); }
                    Estate_("commons", -4);
                    if (b.RegionId.Length > 0) { var rs = RegionSystem.StateOf(w, b.RegionId); rs.Allegiance = Math.Clamp(rs.Allegiance - 1, 0, 100); }
                }
                else
                {
                    who.Purse += SkimCredits; MoveTrust(w, -2);
                    if (Hash(b.Id + ":exposed") % 4 == 0)
                    {
                        who.CareerRank = Math.Max(0, who.CareerRank - 1); if (house != null) LegitimacyBook.Move(w, house, -3, LegitimacyBook.Scandal, "Found to have kept a share of the year's returns");
                        LifeSystem.Note(w, who, "office", "Was broken a grade for keeping a share of the returns.");
                        w.Log($"The year's returns were reopened, and {who.Name} of {house?.Name} was found to have kept a share. {who.Name} was broken a grade.");
                        if (ours && who.Id == p!.Id) Mark(w, DeskExposedFlag);
                    }
                }
                if (choice != Skim && LifeSystem.FirstTime(w, who, "desk")) LifeSystem.Note(w, who, "office", $"Had the year's returns across {Pronoun.His(who)} desk.");
                break;
            }
            case Brief:
            {
                if (choice == Plead)
                {
                    EducationSystem.Gain(w, who, "law", 2); EducationSystem.Gain(w, who, "oratory", 1);
                    // the judge they appear before: one who thinks well of them hears them the more readily, and one of their own
                    // house who is not upright more readily still, which is seen
                    var judge = w.Char(b.SubjectId); int standing = judge is { Alive: true } ? Math.Clamp((w.GetRelationship(judge.Id, who.Id)?.Disposition ?? 0) / 5, -StandingOdds, StandingOdds) : 0;
                    bool partial = judge is { Alive: true } && judge.HouseId == who.HouseId && !judge.NatureTraits.Contains("Honorable") && !judge.NatureTraits.Contains("Just");
                    int roll = (int)(Hash(b.Id + ":won") % 100), plain = (who.Skill("oratory") + who.Skill("law")) * 8 + 30 + standing;
                    bool won = plain + (partial ? KinBenchOdds : 0) > roll;
                    if (won && plain <= roll) { MoveTrust(w, -1); if (ours) w.Log($"{who.Name} won a case before {judge!.Name}, of the same house. It was remarked on."); }
                    Noticed(w, b, who, won ? 2 : 1);
                    if (won) { Shift(w, w.House(b.HouseA), house, 4, RegardBook.Duty); if (LifeSystem.FirstTime(w, who, "brief:won")) LifeSystem.Note(w, who, "office", "Won a case as an advocate."); }
                    else who.Stress = Math.Min(100, who.Stress + 2);
                    if (ours && who.Id == p!.Id) w.Log(won ? $"{who.Name} pleaded for {w.House(b.HouseA)?.Name} and won." : $"{who.Name} pleaded for {w.House(b.HouseA)?.Name} and lost. It was well argued.");
                }
                else if (choice == RichClient) { who.Purse += ClientCredits; EducationSystem.Gain(w, who, "oratory", 1); Shift(w, w.House(b.HouseB), house, -3, RegardBook.Duty); Noticed(w, b, who, -2); }
                else { PolicySystem.Sway(w, who.HouseId, "commons", 2); EducationSystem.Gain(w, who, "oratory", 2); Noticed(w, b, who, 1); }
                SpokenFor(w, b, who);
                break;
            }
            case Ledgers:
            {
                if (choice == Diligent) { EducationSystem.Gain(w, who, "administration", 2); if (house != null) { house.Treasury.Credits += 1; Presentation.TurnStages.Note(w, house, $"What {who.Name} saved by keeping the ledgers exactly", 1); } Noticed(w, b, who, 2); }
                else if (choice == Useful) { Noticed(w, b, who, 4); EducationSystem.Gain(w, who, "economics", 1); if (who.Id == p?.Id) w.PoolsFor(who.Id).Influence += 1; else if (p != null) { RegardBook.Move(w, p.Id, who.Id, 2, RegardBook.Duty); } }
                else
                {
                    who.Purse += PadCredits;
                    if (Hash(b.Id + ":found") % 5 == 0)
                    {
                        AmbitionSystem.Setback(w, who, "Was reprimanded for a padded account."); if (ours && who.Id == p!.Id) Mark(w, JuniorCaughtFlag);
                        Noticed(w, b, who, -8);
                        if (ours) w.Log($"{who.Name}'s ledgers were gone through, and an account was found padded. It was written against {Pronoun.Him(who)}.");
                    }
                }
                SpokenFor(w, b, who, choice != Pad);
                break;
            }
            case Watch:
            {
                Noticed(w, b, who, choice == Watches ? 2 : choice == Volunteer ? 3 : 1);
                if (choice == Watches) EducationSystem.Gain(w, who, "tactics", 2);
                else if (choice == Volunteer)
                {
                    EducationSystem.Gain(w, who, "gunnery", 2);
                    if (b.RegionId.Length > 0) { var rs = RegionSystem.StateOf(w, b.RegionId); rs.Lawlessness = Math.Clamp(rs.Lawlessness - 1, 0, 100); }
                    if (Hash(b.Id + ":hurt") % 10 == 0) {
                        LifeSystem.Wound(w, who, "on patrol in the home lanes");
                        // said where it is seen: a wound in space, and the report had two numbers for it (the fan's round)
                        if (ours) w.Log($"{who.Name} volunteered for the patrol, and in the ninth week a hauler that had not answered her lamp opened fire from two hundred yards. A plate came off the bulkhead behind the gunnery seat. {who.Name} finished the watch in the seat, and was carried out of it.");
                    }
                }
                else
                {
                    PolicySystem.Sway(w, who.HouseId, "officers", 1); EducationSystem.Gain(w, who, "leadership", 1);
                    if ((w.Fleets.GetValueOrDefault(b.RightId) ?? w.Fleets.Values.Where(f => f.OwnerId == who.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault()) is { } crew) crew.Loyalty = Math.Min(100, crew.Loyalty + 2);
                }
                SpokenFor(w, b, who);
                break;
            }
            case Posting:
            {
                if (choice == Drill) foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == who.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal)) f.Loyalty = Math.Min(100, f.Loyalty + DrillBy);
                else if (choice == Patrol) { var rs = RegionSystem.StateOf(w, b.RegionId); rs.Lawlessness = Math.Clamp(rs.Lawlessness - ReliefBy, 0, 100); }
                else { PolicySystem.Sway(w, who.HouseId, "officers", 2); MoveTrust(w, 1); w.PoolsFor(who.Id).Influence += 1; }
                if (ours && who.Id == p!.Id) w.Log(choice == Drill ? $"{who.Name} spent the year drilling the house's crews." : choice == Patrol ? $"{who.Name} took a squadron round the lanes of {w.Galaxy?.Region(b.RegionId)?.Name}." : $"{who.Name} sat on a board of inquiry.");
                break;
            }
            case Charge:
            {
                var chair = RegionSystem.CapitalHolder(w); var def = offices.Def(b.RungId); var bench = FactionSystem.Of(w, who.HouseId); string title = def?.Name ?? "the office";
                void Purse(int by)
                {
                    if (chair == null) return; long was = chair.Treasury.Total; chair.Treasury.Credits = Math.Max(0, chair.Treasury.Credits + by);
                    Presentation.TurnStages.NoteSince(w, chair, $"The Reach's purse, as {who.Name}, {Counted.Lower(title)}, decided: {DutyLabel(choice).ToLowerInvariant()}", was);
                }
                void Leaders(int own, int rest) { foreach (var f in w.Factions.Where(f => f.LeaderHouseId != who.HouseId)) Shift(w, w.House(f.LeaderHouseId), house, f.Id == bench?.Id ? own : rest, RegardBook.Duty); }
                switch (choice)
                {
                    case Account:
                        MoveTrust(w, 2); Legit(1); int caught = 0;
                        foreach (var x in w.OfficeWork.Where(x => x.Turn == b.Turn && Took(x) && !x.Seen && Seat(w, x.HolderId) != null && w.Char(x.HolderId) is { } t && t.HouseId != who.HouseId).OrderBy(x => x.Id, StringComparer.Ordinal).Take(2).ToList())
                        {
                            x.Seen = true; if (Hash(x.Id + ":account") % 2 != 0) continue;
                            var thief = w.Char(x.HolderId)!; w.Log($"{who.Name}, {Counted.Lower(title)}, called the magistrates to account, and {thief.Name} could not answer.");
                            Expose(w, offices, thief, x); MoveTrust(w, 2); Shift(w, w.House(thief.HouseId), house, -10, RegardBook.Duty); caught++;
                            if (ours) w.Tell("good", CaughtSays(w, offices, who, thief, x, "calls the magistrates to account", 10), "person:" + thief.Id, thief.Id);   // what the player's own hand did, the year it did it (round 3)
                        }
                        foreach (var m in w.Magistrates.Where(m => m.HouseId != who.HouseId).Select(m => m.HouseId).Distinct().ToList()) Shift(w, w.House(m), house, -2, RegardBook.Duty);
                        if (ours && caught > 0) Mark(w, AuditFoundFlag);
                        if (ours && caught == 0) w.Log($"{who.Name} called the magistrates to account. Nothing was proved against any of them, and all of them resent being asked.");
                        if (ours && caught == 0) w.Tell("info", $"{(who.Id == w.ProtagonistId ? "You call" : who.Name + " calls")} the magistrates to account. Nothing is proved against any of them, and all of them resent being asked.", "senate:ladder", who.Id);   // said in the year's brief (round 3)
                        break;
                    case Sweep:
                    {
                        var rs = RegionSystem.StateOf(w, b.RegionId); rs.Lawlessness = Math.Clamp(rs.Lawlessness - SweepBy, 0, 100); Purse(-SweepCredits);
                        foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) Shift(w, h, house, 4, RegardBook.Duty);
                        if (ours || HomeRegion(w, mine ?? "") == b.RegionId) w.Log($"{who.Name}, {Counted.Lower(title)}, sent the Reach's fleet onto the lanes of {w.Galaxy?.Region(b.RegionId)?.Name}.");
                        break;
                    }
                    case Party:
                        foreach (var id in bench!.Members.Where(id => id != who.HouseId)) Shift(w, w.House(id), house, 4, RegardBook.Duty);
                        w.PoolsFor(who.Id).Influence += 2; MoveTrust(w, -1); break;
                    case Balance:
                        Purse(BalanceSum(b)); MoveTrust(w, 1); Legit(1);
                        if (BudgetOf(b) is { Surplus: < 0 }) foreach (var f in w.Fleets.Values.Where(f => f.Office).OrderBy(f => f.Id, StringComparer.Ordinal)) { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - FleetShort); ReadinessBook.Note(w, f, ReadinessBook.Office, was); }   // a year of shortfall, and the books square: the fleet goes short
                        break;
                    case Remit:
                    {
                        var rs = RegionSystem.StateOf(w, b.RegionId); rs.Allegiance = Math.Clamp(rs.Allegiance + RemitBy, 0, 100); Purse(-RemitSum(b));
                        foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) Shift(w, h, house, 4, RegardBook.Duty);
                        if (!ours && mine != null && HomeRegion(w, mine) == b.RegionId) Mark(w, RemittedFlag);
                        if (ours || HomeRegion(w, mine ?? "") == b.RegionId) w.Log($"{who.Name}, {Counted.Lower(title)}, forgave {w.Galaxy?.Region(b.RegionId)?.Name} its levy for the year.");
                        break;
                    }
                    case Contracts:
                        if (house != null) { house.Treasury.Credits += ContractSum(b); Presentation.TurnStages.Note(w, house, $"The Reach's contracts, let to your own house by {who.Name}", ContractSum(b)); }
                        MoveTrust(w, -3);
                        if (Hash(b.Id + ":exposed") % 4 == 0 && def != null)
                        {
                            OfficeSystem.Strip(w, def, "the Reach's contracts were let to their own house", false);
                            PutOut(w, who, def.Name, b.Turn); OfficeSystem.Barred(w, offices, who); MoveTrust(w, -2); if (house != null) LegitimacyBook.Move(w, house, -5, LegitimacyBook.Scandal, "The Reach's contracts were let to the house itself");
                            who.Flags.Add(ExposedChar); LifeSystem.Note(w, who, LifeSystem.Disgrace, "Was removed from office for taking money.");
                            if (ours) Mark(w, who.Id == p!.Id ? ExposedFlag : KinExposedFlag);
                        }
                        break;
                    case Fair: MoveTrust(w, 1); Legit(1); Leaders(2, 2); break;
                    case Own: w.PoolsFor(who.Id).Influence += 2; Leaders(4, -3); break;
                    case Silence:
                    {
                        var foe = w.House(b.HouseA); Shift(w, foe, house, -10, RegardBook.Duty); MoveTrust(w, -1);
                        var notReached = w.Motions.Where(x => x.Open && !x.HeldOver && x.ProposerHouseId == b.HouseA).OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
                        foreach (var held in notReached) HoldOver(w, held, null);   // what they moved is not reached
                        foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && h.Id != b.HouseA && Regard(w, h, foe) <= -20).OrderBy(h => h.Id, StringComparer.Ordinal)) Shift(w, h, house, 5, RegardBook.Duty);
                        // a house shut out before is said to be shut out again, and how many times (wish 7: the same line year on year)
                        int times = w.Counter("no_day:" + b.HouseA) + 1; w.WorldCounters["no_day:" + b.HouseA] = times;
                        string year = times > 1 ? $"again this year, for the {Counted.Nth(times)} time" : "this year";
                        if (b.HouseA == mine)
                        {
                            Mark(w, SilencedFlag); w.Log($"{who.Name}, {Counted.Lower(title)}, gave {foe?.Name} no day in the Senate {year}.");
                            // and the house is told, with what waits and until when (the war-gamer's playtest, round 4, W9)
                            string waits = notReached.Count == 0 ? "Your house has nothing before the Senate for it to wait on."
                                : $"{(notReached.Count == 1 ? "Your motion is" : $"Your {Counted.Word(notReached.Count)} motions are")} not reached. {HeldUntil(notReached.OrderByDescending(x => x.ProposedTurn).First(), notReached.Count > 1)}";
                            w.Tell("bad", $"{who.Name}, {title}, gives your house no day in the Senate {year}. {waits}", "senate:chamber", who.HouseId);
                        }
                        else if (ours) w.Log($"{who.Name} gave {foe?.Name} no day in the Senate {year}.");
                        break;
                    }
                }
                if (LifeSystem.FirstTime(w, who, "charge:" + b.RungId)) LifeSystem.Note(w, who, "office", $"Carried the year's charge as {title}.");
                break;
            }
            default:
            {
                w.WorldCounters.Remove(AbsentKey); w.WorldCounters.Remove(AbsentRunKey); Sat(w, who); if (ours) Seen(w);
                if (choice == CommitteeWork) { if (house != null) CommitteeYear(w, who, house); }
                else if (choice == Audit)
                {
                    var found = w.OfficeWork.Where(x => x.Turn == b.Turn && Took(x) && !x.Seen && Seat(w, x.HolderId) != null && w.Char(x.HolderId) is { } t && t.HouseId != who.HouseId).OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (found != null && Hash(found.Id + ":audit:" + who.Id) % 2 == 0)
                    {
                        found.Seen = true; var thief = w.Char(found.HolderId)!; var theirs = w.House(thief.HouseId);
                        w.Log($"{who.Name}, reading the year's accounts in the Senate, followed the money to {thief.Name} of {theirs?.Name}.");
                        Expose(w, offices, thief, found); MoveTrust(w, 2); Shift(w, theirs, house, -15, RegardBook.Duty); w.PoolsFor(who.Id).Influence += 1; Legit(1);
                        if (ours) { Mark(w, AuditFoundFlag); w.Tell("good", CaughtSays(w, offices, who, thief, found, "reads the year's accounts in the Senate", 15), "person:" + thief.Id, thief.Id); }   // the audit's catch, said the year it is made (round 3, bug 7)
                        if (LifeSystem.FirstTime(w, who, "audit:found")) LifeSystem.Note(w, who, "office", "Followed stolen money to a magistrate, in the Senate.");
                    }
                    else
                    {
                        if (found != null) found.Seen = true; MoveTrust(w, 1);
                        // what one's own house took is not looked for, and the accounts are not called in order over it (persona playtest E3)
                        var own = w.OfficeWork.Where(x => x.Turn == b.Turn && Took(x) && w.Char(x.HolderId) is { } t && t.HouseId == who.HouseId).OrderBy(x => x.Id, StringComparer.Ordinal).Select(x => w.Char(x.HolderId)!).FirstOrDefault();
                        string blind = own == null ? "" : own.Id == who.Id ? $", and does not look into the money {Pronoun.He(who)} took" : $", and does not look into the money {own.Name} of the house took";
                        if (ours) w.Log(found != null ? $"{who.Name} read the year's accounts and found something that smelled, and nothing that could be proved{blind}." : own != null ? $"{who.Name} read the year's accounts and found nothing against the magistrates of other houses{blind}." : $"{who.Name} read the year's accounts and found them in order.");
                        // and said in the year's brief, found or not (round 3: "a duty that silently does nothing")
                        bool you = who.Id == w.ProtagonistId; string reader = you ? "You read" : who.Name + " reads", finds = you ? "find" : "finds";
                        string blindTold = own == null ? "" : own.Id == who.Id ? (you ? ", and do not look into the money you took" : blind) : (you ? $", and do not look into the money {own.Name} of the house took" : blind);
                        if (ours) w.Tell("info", found != null ? $"{reader} the year's accounts and {finds} something that smells, and nothing that can be proved{blindTold}." : own != null ? $"{reader} the year's accounts and {finds} nothing against the magistrates of other houses{blindTold}." : $"{reader} the year's accounts and {finds} them in order.", "senate:ladder", who.Id);
                    }
                }
                else if (choice == SpeakRegion)
                {
                    var rs = RegionSystem.StateOf(w, b.RegionId); rs.Allegiance = Math.Clamp(rs.Allegiance + 2, 0, 100); Legit(1);
                    foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) Shift(w, h, house, 3, RegardBook.Duty);
                    if (ours) w.Log($"{who.Name} spoke for {w.Galaxy?.Region(b.RegionId)?.Name} in the Senate. It was noticed there.");
                }
                else
                {
                    var f = FactionSystem.Of(w, who.HouseId)!;
                    if (f.LeaderHouseId == who.HouseId) foreach (var id in f.Members.Where(id => id != who.HouseId)) Shift(w, w.House(id), house, 3, RegardBook.Duty);
                    else { Shift(w, w.House(f.LeaderHouseId), house, 6, RegardBook.Duty); w.PoolsFor(who.Id).Influence += 1; }
                    if (ours) w.Log(f.LeaderHouseId == who.HouseId ? $"{who.Name} spent the year holding {Counted.Mid(f.Name)} together." : $"{who.Name} spent the year at the service of {Counted.Mid(f.Name)}.");
                }
                break;
            }
        }
    }

    /// <summary>A magistrate of another house caught by the hand of one of the player's house, in a sentence for the year's brief (persona
    /// playtest, round 3: "Read the accounts" removed Sef Ashkar and nothing said so until a disinheritance a year later): who read what,
    /// who it led to and in which office, what it cost them, and that their house will not forgive it.</summary>
    public static string CaughtSays(World w, OfficeCatalog offices, Character who, Character thief, OfficeBusiness work, string did, int regard)
    {
        var p = w.Protagonist; string reader = who.Id == p?.Id ? "You" : who.Name, verb = who.Id == p?.Id ? did.Replace("reads ", "read ").Replace("calls ", "call ") : did;
        string rung = offices.Rung(work.RungId)?.Name.ToLowerInvariant() ?? "magistrate"; var theirs = w.House(thief.HouseId);
        return $"{reader} {verb}, and the money leads to {thief.Name} of {theirs?.Name ?? "another house"}, {rung}, who took it this year. {Pronoun.HeCap(thief)} {Pronoun.Is(thief)} put out of office and may not stand for {BarYears} years; {theirs?.Name ?? "the house"} loses 5 legitimacy, and its head thinks {regard} the worse of your house for it.";
    }

    /// <summary>What someone other than the player does with a hearing or an appeal: by their nature.</summary>
    /// <summary>Who is above them this year, and what that one thinks of them so far.</summary>
    public static string AboveSays(World w, OfficeBusiness b)
    {
        var who = w.Char(b.HolderId); var above = w.Char(b.SubjectId); if (who == null || above is not { Alive: true }) return b.Kind != Watch ? "" : w.Fleets.GetValueOrDefault(b.RightId) is { } idle ? $" You serve in {idle.Name}, which has nobody in command this year." : " There is no ship for you to serve in.";
        int regard = w.GetRelationship(above.Id, who.Id)?.Disposition ?? 0; bool kin = above.HouseId == who.HouseId;
        // one with any regard of you, or a year of you under them already, knows your name (round 4, the politician, R2: "who does not yet
        // know your name" two years running, after +4)
        string thinks = regard >= StandingAt ? "thinks well of you" : regard >= 5 ? "has begun to notice you" : regard <= -10 ? "thinks little of you"
            : regard != 0 || w.Counter(UnderKey(who.Id, above.Id)) > 0 ? $"knows your name, and has not yet made up {Pronoun.His(above)} mind about you" : "does not yet know your name";
        string whose = kin ? "of your own house" : "of " + (w.House(above.HouseId)?.Name ?? "another house");
        if (who.PatronId == above.Id) thinks = $"has taken you up: where {Pronoun.He(above)} {Pronoun.Verb(above, "go", "goes")}, you go, and when {Pronoun.He(above)} {Pronoun.Verb(above, "rise", "rises")} you are taken along";
        else if (regard >= StandingAt && above.CareerRank > who.CareerRank) thinks += $" ({Math.Min(SpokenAfter, w.Counter(UnderKey(who.Id, above.Id)))} of the {SpokenAfter} good years it takes to be taken up)";
        else if (regard <= FallOutAt + 8 && regard > FallOutAt) thinks += ", and is close to having done with you";
        return b.Kind switch
        {
            Brief => $" It will be heard by {above.Name}, {whose}, who {thinks}.",
            Ledgers => $" Your senior is {above.Name}, {whose}, who {thinks}.",
            _ => $" You serve in {w.Fleets.GetValueOrDefault(b.RightId)?.Name ?? "the house's ships"}{(w.Fleets.GetValueOrDefault(b.RightId) is { } ship && ship.OwnerId != who.HouseId ? " of " + (w.House(ship.OwnerId)?.Name ?? "the Reach") : "")} under {above.Name}, who {thinks}."
        };
    }

    public static string DutyInclination(World w, Character c, OfficeBusiness b)
    {
        bool honest = c.NatureTraits.Contains("Honorable") || c.NatureTraits.Contains("Just"); var own = w.House(c.HouseId);
        if (b.Kind == Appeal)
        {
            if (honest) return Overturn;
            var praetor = w.Char(b.SubjectId); var bench = praetor != null ? w.House(praetor.HouseId) : null;
            if (Regard(w, own, bench) >= 20 || Regard(w, own, w.House(b.HouseB)) >= 30) return Uphold;
            return Hash(b.Id + ":appeal") % 3 == 0 ? SendBack : Overturn;
        }
        if (honest) return Law;
        if (Regard(w, own, w.House(b.HouseA)) >= 30) return ForHouse;
        return c.Ambition == "master_the_senate" && Hash(b.Id + ":squares") % 2 == 0 ? ForEstate : Law;
    }

    /// <summary>The seat is the house's, not the person's: if the head died or laid the house down after the year's business was
    /// drawn up, the one who has the house now has the year. Called as each year opens.</summary>
    public static void Handover(World w)
    {
        var p = w.Protagonist; if (p is not { Alive: true } || DutyOf(w, p.Id, SeatKind, Charge) != null) return;
        var seat = w.OfficeWork.Where(b => b.Kind == SeatKind && b.Choice.Length == 0 && b.HolderId != p.Id && w.Char(b.HolderId) is var old && (old == null || !old.Alive || old.HouseId == p.HouseId)).OrderBy(b => b.Id, StringComparer.Ordinal).FirstOrDefault();
        if (seat != null) { seat.HolderId = p.Id; w.WorldFlags.Add(SeatFlag); }
    }

    /// <summary>Duties the player left undone when the year turned. One the head does every year as last year is done so first, if it
    /// can be (docs/LADDER.md, "Every year as last year"); one that cannot be done this year is left as any other.</summary>
    private static void CloseDuties(World w, OfficeCatalog offices, PolicyCatalog? policy)
    {
        var p = w.Protagonist; var house = p != null ? w.House(p.HouseId) : null;
        // a year spent on a great office's charge is a year in the Senate: the absence does not run on through it
        if (p is { Alive: true } && w.OfficeWork.Any(b => b.HolderId == p.Id && b.Kind == Charge && b.Turn == w.Turn - 1)) { w.WorldCounters.Remove(AbsentKey); w.WorldCounters.Remove(AbsentRunKey); Seen(w); }
        if (p is { Alive: true } && house != null)
            foreach (var b in w.OfficeWork.Where(b => b.Choice.Length == 0 && b.HolderId == p.Id && Standable(b.Kind) && b.Kind is not (Accounts or Works or Case)).ToList())
                if (KeptFor(w, offices, p, b) is { choice: { } kept, refusal: null })
                {
                    string said = b.Kind == Hearing ? StakesSay(StakesOf(w, policy, null, b, kept)) : "";
                    string? standing = house != null ? Standing(house, b.Kind) : null;
                    DecideDuty(w, offices, policy, p, b.Kind, kept); Bump(w, KeptCounter);
                    if (house != null && standing is { Length: > 0 }) house.StandingDuties[b.Kind] = standing;   // the choice kept stays, whatever this year's case made of it (D-15)
                    if (b.Kind == Hearing) w.Log($"{p.Name} heard the case before {Pronoun.His(p)} bench as the year before: {DutyLabel(kept).ToLowerInvariant()}{(said.Length > 0 ? " (" + said + ")" : "")}.");   // the chronicle is in the third person (round 3)   // quiet: one line in the brief
                }
        foreach (var b in w.OfficeWork.Where(b => b.Choice.Length == 0 && b.Kind is Hearing or Appeal or SeatKind or Charge or Desk or Posting or Brief or Ledgers or Watch).ToList())
        {
            b.Choice = "left";
            if (b.Kind == SeatKind)
            {
                // a seat used is a seat sat in, however it was used: a vote declared, a bench whipped, a motion moved or asked of a patron,
                // or a magistracy or an office held (persona playtest round 1, H-01)
                if (w.Char(b.HolderId) is { } user && UsedSeat(w, user)) { w.WorldCounters.Remove(AbsentKey); w.WorldCounters.Remove(AbsentRunKey); Sat(w, user); if (user.HouseId == p?.HouseId) Seen(w); continue; }
                if (w.Char(b.HolderId) is { } absentee) Missed(w, absentee);
                int years = w.Counter(AbsentKey) + 1; w.WorldCounters[AbsentKey] = years;
                int run = w.Counter(AbsentRunKey) + 1; w.WorldCounters[AbsentRunKey] = run;   // the whole of the absence, said when it is said again (wish 7)
                if (years >= AbsentYears && house != null)
                {
                    w.WorldCounters.Remove(AbsentKey); LegitimacyBook.Move(w, house, -2, LegitimacyBook.Senate, "Not seen in the Senate for years"); Mark(w, AbsentFlag);
                    w.Log(run <= AbsentYears ? $"{p?.Name} had not been seen in the Senate for {AbsentYears} years. It was remarked on, and the house was thought the less of."
                        : $"{p?.Name} had still not been seen in the Senate: {Counted.Word(run)} years now. It was remarked on again, and the house was thought the less of again.");
                }
            }
            else if (Junior(b.Kind)) { if (p != null && b.HolderId == p.Id) RankLeft(w, p, b.Kind); }   // a junior who lets the year go by has only failed to learn: said in the brief, once
            else if (b.Kind is Desk or Posting) { if (b.Kind == Desk && house != null) PolicySystem.Sway(w, house.Id, "merchants", -1); if (p != null && b.HolderId == p.Id) RankLeft(w, p, b.Kind); }   // the clerks see to it, and the merchants notice who was not at the desk; an officer ashore who does nothing is merely ashore
            else if (b.Kind == Charge)
            {
                MoveTrust(w, -1);
                if (house != null && p != null && b.HolderId == p.Id)
                {
                    LegitimacyBook.Move(w, house, -ChargeLeftLegitimacy, LegitimacyBook.Offices, "A great office held and nothing done with it"); int idle = w.WorldCounters[ChargeIdleKey + b.RungId] = w.Counter(ChargeIdleKey + b.RungId) + 1; string post = offices.Def(b.RungId)?.Name.ToLowerInvariant() ?? "officer";   // said once as news, then as a count (it stood seven times over, word for word)
                    w.Log(idle == 1 ? $"{p.Name} held a great office of the Reach last year and did nothing with it. It was noticed, and said."
                        : $"{p.Name} left the work of the {post} undone again, for the {Counted.Nth(idle)} year.");
                    // told to the house, for the brief, with why it was not done as last year (round 4, the newcomer, B3)
                    string office = offices.Def(b.RungId)?.Name ?? "an office of the Reach";
                    w.Tell("warn", $"Your charge as {office} went undone last year, and the house lost {ChargeLeftLegitimacy} legitimacy for it. A charge is decided each year: \u201cEvery year as last year\u201d does not carry it.", "senate:duties", p.Id);
                }
            }
            else { if (house != null) PolicySystem.Sway(w, house.Id, "commons", -1); if (p != null && b.HolderId == p.Id) Unheard(w, p); }   // one bench left empty costs its own house, not the Reach's name
        }
    }

    // ---------------- the seat used (persona playtest round 1, H-01) ----------------

    /// <summary>The year the player's house last used its seat other than by the year's seat duty: a vote declared, a bench whipped, a
    /// motion moved or asked of a patron.</summary>
    public static string SeatUsedKey(string houseId) => "seat_used:" + houseId;
    /// <summary>The house of the one acting used its seat this year: called by the Senate's own acts. The scolding for an empty seat,
    /// if it was still to come, does not come.</summary>
    public static void UseSeat(World w, string actorId)
    {
        if (w.Char(actorId) is not { } a || a.HouseId != w.Protagonist?.HouseId) return;
        w.WorldCounters[SeatUsedKey(a.HouseId)] = w.Turn; Seen(w);
    }
    /// <summary>Whether the one who has the seat used it this year in any way the Senate notices: a vote, a whip, a motion, a magistracy
    /// or an office of the Reach held.</summary>
    public static bool UsedSeat(World w, Character who) =>
        w.Counter(SeatUsedKey(who.HouseId)) == w.Turn && w.WorldCounters.ContainsKey(SeatUsedKey(who.HouseId))
        || Seat(w, who.Id) != null || w.Offices.Any(o => o.CharacterId == who.Id);
    /// <summary>The house has been seen in the Senate: the remark about an empty seat, if it is still to be made, is not.</summary>
    private static void Seen(World w) { w.WorldFlags.Remove(AbsentFlag); w.WorldCounters.Remove("mark:" + AbsentFlag); }

    /// <summary>The bench left empty a year, said; left empty the year after too, said with how many years running (docs/PERSONA_PLAYTEST.md,
    /// wish 7: the same line came every year).</summary>
    private static void Unheard(World w, Character p)
    {
        string runKey = "bench_unheard:" + p.Id, lastKey = "bench_unheard_last:" + p.Id;
        int run = w.Counter(lastKey) == w.Turn - 1 ? w.Counter(runKey) + 1 : 1; w.WorldCounters[runKey] = run; w.WorldCounters[lastKey] = w.Turn;
        w.Log(run == 1 ? $"The matter before {p.Name}'s bench went unheard last year. It was noticed, and held against the house."
            : $"The matter before {p.Name}'s bench went unheard again last year, the {Counted.Nth(run)} year running. It was held against the house.");
    }

    /// <summary>The work of the player's rank left undone and closed by the clerks (persona playtest round 1, H-06: "the ledgers duty went
    /// undone for years with nothing in the brief"): one line in the brief, with how many years running.</summary>
    public static string RankLeftKey(string characterId) => "rank_left:" + characterId;
    private static void RankLeft(World w, Character p, string kind)
    {
        string runKey = RankLeftKey(p.Id), lastKey = "rank_left_last:" + p.Id;
        int run = w.Counter(lastKey) == w.Turn - 1 ? w.Counter(runKey) + 1 : 1; w.WorldCounters[runKey] = run; w.WorldCounters[lastKey] = w.Turn;
        // the chronicle is in the third person: the head by name (persona playtest, round 3: "Your watches went undone" in the record)
        string what = kind switch { Desk => $"The returns on {p.Name}'s desk", Posting => $"{p.Name}'s year ashore", Brief => $"The brief that came to {p.Name}", Ledgers => $"The ledgers of {p.Name}'s office", _ => $"{p.Name}'s watches" };
        string how = kind switch { Desk => "the clerks closed them", Posting => "nothing came of it", Brief => "another advocate took it", Ledgers => "the clerks closed them", _ => "others stood them" };
        w.Log(run == 1 ? $"{what} went undone last year: {how}. It counted for nothing toward {Pronoun.His(p)} next step."
            : $"{what} went undone again last year, the {Counted.Nth(run)} year running: {how}.");
    }
    /// <summary>Whether the player left the work of the rank undone last year: the alert for this year's is louder for it.</summary>
    public static bool RankLeftLastYear(World w, Character p) => w.Counter("rank_left_last:" + p.Id) is var last && last > 0 && last >= w.Turn - 1;

    /// <summary>The player's office business left undone and closed by the clerks: told plainly the first year, and as a run after.</summary>
    private static void Undone(World w, Character p)
    {
        string runKey = "business_undone:" + p.Id, lastKey = "business_undone_last:" + p.Id;
        if (w.Counter(lastKey) == w.Turn && w.Counter(runKey) > 0) return;   // told once a year
        int run = w.Counter(lastKey) == w.Turn - 1 ? w.Counter(runKey) + 1 : 1; w.WorldCounters[runKey] = run; w.WorldCounters[lastKey] = w.Turn;
        w.Log(run == 1 ? $"The business of {p.Name}'s office went undone last year, and the clerks closed it. It was noticed."
            : $"The business of {p.Name}'s office went undone again last year, the {Counted.Nth(run)} year running, and the clerks closed it.");
    }
}
