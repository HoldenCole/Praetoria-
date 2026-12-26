using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A ground on which one house may sue another: the matter, what the world records that gives rise to it, how plain the
/// law is (3 plain, 2 arguable, 1 doubtful), what turns on it, and which of the two houses the law favours.</summary>
public sealed record Ground(string Matter, string Says, string Record, int Weight, int Stake, string RightId);

/// <summary>
/// The docket (docs/LADDER.md, "The docket"; docs/PLAYTHROUGH.md, Hard: "a docket: the suits for and against the house, with a
/// plea, an advocate, a settlement and a counter-suit; a notice and a defence when you are charged").
/// <para>A suit has a PLAINTIFF and a defendant. The head of a house may BRING one against a house it has a quarrel with, on a
/// ground the world records between the two; it is entered at the year's turn and heard at the end of the year after, exactly as
/// a suit the bench draws up is. A house that is sued may COUNTER-SUE once on the same matter, which doubles what turns on it.</para>
/// A CHARGE another house brings against one of the player's house is not heard the year it is brought: it waits a year, the
/// house is told, and in that year the head may send someone to plead, or admit it and pay the fine, or do nothing. RNG-free.
/// </summary>
public static partial class LadderSystem
{
    public const int BringFeeShare = 5, BringClout = 2, BringRegard = 10, CounterClout = 1, CounterRegard = 5, AdmitLegitimacy = 2, AdmitRegard = 10;
    public const string SuitWonFlag = "suit_brought_won", SuitLostFlag = "suit_brought_lost", ChargeAdmittedFlag = "charge_admitted";
    public const string SuedChar = "sued_by_the_house", AdmittedChar = "admitted_a_charge";
    /// <summary>The counter of what was paid on the last suit the player's house brought, as the books count it (persona playtest E1:
    /// "Send 300 credits of it back" offered when 0 had been paid).</summary>
    public const string SuitPaidKey = "suit_paid";
    public const string Admitted = "admitted", Proved = "proved", LetGo = "let_go";

    private static string SuedKey(string houseId) => "sued_in:" + houseId;
    private static string SuitId(World w, string plaintiffId, string defendantId, string matter) => $"suit_{w.Turn}_{plaintiffId}_{defendantId}_{matter}";

    /// <summary>The house that brought a suit. A case made before suits had a plaintiff was the other house's, where it names the
    /// player's.</summary>
    public static string PlaintiffOf(World w, OfficeBusiness b) =>
        b.PlaintiffId.Length > 0 ? b.PlaintiffId : w.Protagonist?.HouseId is { } mine && (b.HouseA == mine || b.HouseB == mine) ? OtherIn(b, mine) : b.HouseA;
    /// <summary>The filing fee on a suit for this much: a fifth of it, and never less than a hundred credits.</summary>
    public static int FeeOf(int stake) => Math.Max(1, stake / BringFeeShare);
    /// <summary>The year at whose end a suit or a charge is heard: the one after it was entered.</summary>
    public static string HeardSays(World w, int entered) => entered + 1 <= w.Turn ? "at the end of this year" : "at the end of next year";
    /// <summary>What a praetor is known for, in three words or so.</summary>
    public static string NatureOf(Character j) => j.NatureTraits.Contains("Honorable") || j.NatureTraits.Contains("Just") ? "upright"
        : j.NatureTraits.Contains("Ruthless") || j.NatureTraits.Contains("Cruel") || j.Ambition == "amass_a_fortune" ? "known to be for sale" : "neither upright nor for sale";

    /// <summary>A fee goes to the purse of the Reach, which the house that holds the capital keeps.</summary>
    private static void PayFee(World w, House payer, int fee)
    {
        payer.Treasury.Credits -= fee; Presentation.TurnStages.Note(w, payer, "A court's fee, to the purse of the Reach", -fee);
        if (RegionSystem.CapitalHolder(w) is { } chair && chair.Id != payer.Id) { chair.Treasury.Credits += fee; Presentation.TurnStages.Note(w, chair, $"A court's fee {payer.Name} paid, to the purse of the Reach", fee); }
    }

    // ---------------- the grounds of a suit ----------------

    private static string? SharedRegion(World w, string a, string b)
    {
        if (w.Galaxy == null) return null;
        HashSet<string> Of(string id) => w.HoldingsOf(id).Where(h => h.IsPlanet).Select(h => w.Galaxy.System(h.SystemId)?.RegionId ?? "").Where(r => r.Length > 0).ToHashSet();
        var theirs = Of(b); string? region = Of(a).Where(theirs.Contains).OrderBy(r => r, StringComparer.Ordinal).FirstOrDefault();
        return region == null ? null : w.Galaxy.Region(region)?.Name ?? region;
    }
    private static string? Tenure(World w, House a, House b)
    {
        foreach (var h in w.Holdings.Values.Where(h => h.OwnerId == a.Id || h.OwnerId == b.Id).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            string other = h.OwnerId == a.Id ? b.Id : a.Id; var p = h.Provinces.FirstOrDefault(p => p.HolderId == other);
            if (p != null) return $"{w.House(other)?.Name} holds {p.Name} on {w.House(h.OwnerId)?.Name}'s {h.Name}";
        }
        return null;
    }
    /// <summary>A real debt between two houses, in words, or null: a loan one made the other, or the bank of one holding the other's loan.
    /// A suit over a debt is brought only where there is one (persona playtest round 1, H-21: "a debt of long standing" that no screen explained).</summary>
    public static string? DebtBetween(World w, House a, House b)
    {
        var loan = w.HouseLoans.Where(l => l.Owed > 0 && ((l.LenderId == a.Id && l.BorrowerId == b.Id) || (l.LenderId == b.Id && l.BorrowerId == a.Id))).OrderBy(l => l.Since).ThenBy(l => l.LenderId, StringComparer.Ordinal).FirstOrDefault();
        if (loan != null) return $"{w.House(loan.BorrowerId)?.Name} borrowed {Money.Credits(loan.Lent)} of {w.House(loan.LenderId)?.Name} in year {loan.Since}, and owes {Money.Credits(loan.Owed)} still";
        if (a.Debt > 0 && a.LenderId == b.Id) return $"{a.Name} owes the bank of {b.Name} {Money.Credits(a.Debt)}";
        if (b.Debt > 0 && b.LenderId == a.Id) return $"{b.Name} owes the bank of {a.Name} {Money.Credits(b.Debt)}";
        return null;
    }
    /// <summary>The house a debt between two houses is owed to, or null where neither owes the other: the lender of the loan
    /// <see cref="DebtBetween"/> names. A suit over a debt is the lender's to bring, and the law leans its way (the playtest of 2026-12,
    /// B8: the house that borrowed sued the house it owed over its own debt, and won).</summary>
    public static string? CreditorOf(World w, House a, House b)
    {
        var loan = w.HouseLoans.Where(l => l.Owed > 0 && ((l.LenderId == a.Id && l.BorrowerId == b.Id) || (l.LenderId == b.Id && l.BorrowerId == a.Id))).OrderBy(l => l.Since).ThenBy(l => l.LenderId, StringComparer.Ordinal).FirstOrDefault();
        if (loan != null) return loan.LenderId;
        if (a.Debt > 0 && a.LenderId == b.Id) return b.Id;
        if (b.Debt > 0 && b.LenderId == a.Id) return a.Id;
        return null;
    }
    /// <summary>The fact on the record a matter between two houses rests on, in words, or "" where none is kept.</summary>
    public static string RecordOf(World w, House a, House b, string matter) => matter switch
    {
        "boundary" => SharedRegion(w, a.Id, b.Id) is { } region ? $"both houses hold worlds in {region}" : "",
        "debt" => DebtBetween(w, a, b) ?? "",
        "contract" => Tenure(w, a, b) ?? "",
        "inheritance" => Kinship(w, a, b) ?? "",
        Prize => Fought(w, a, b) ?? "",
        Charter => SharedRegion(w, a.Id, b.Id) is { } shared ? $"both houses hold worlds in {shared}, and each says the charter of its lanes is its own" : "",
        Violence => w.AtWar(a.Id, b.Id) ? "the two houses are at war" : "the two heads think ill enough of each other that their people have come to blows",
        AppealMatter => Governed(w, a, b) ?? "",
        _ => "",
    };
    /// <summary>The fight two houses have had, in words, or null: at war now, or the last battle between them.</summary>
    /// <summary>Whether a battle left a wreck to go to law over: a battle that cost neither side a hull did not.</summary>
    private static bool Wrecked(BattleRecord x) => x.AttackerLost + x.DefenderLost + x.Scattered > 0;
    private static string? Fought(World w, House a, House b) =>
        w.Battles.LastOrDefault(x => (x.AttackerId == a.Id && x.DefenderId == b.Id) || (x.AttackerId == b.Id && x.DefenderId == a.Id)) is { } fight ? $"the battle of {fight.Place} in year {fight.Year}" : null;
    /// <summary>A governor of one house whose ruling the other could appeal: one of the two governs a world, and both hold worlds. Null if none.</summary>
    private static string? Governed(World w, House a, House b) =>
        GovernedWorld(w, a, b) is { } h ? $"{w.Char(h.GovernorId)!.Name} governs {h.Name} for {w.House(h.OwnerId)?.Name}" : null;
    private static Holding? GovernedWorld(World w, House? a, House? b)
    {
        if (a == null || b == null || !w.HoldingsOf(a.Id).Any(h => h.IsPlanet) || !w.HoldingsOf(b.Id).Any(h => h.IsPlanet)) return null;
        return w.Holdings.Values.Where(h => h.IsPlanet && (h.OwnerId == a.Id || h.OwnerId == b.Id) && w.Char(h.GovernorId) is { Alive: true }).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
    }
    /// <summary>The house whose governor's ruling an appeal from a governor is over, as <see cref="Governed"/> names it; null if none now.</summary>
    public static string? GovernorHouse(World w, House? a, House? b) => GovernedWorld(w, a, b)?.OwnerId;
    /// <summary>The two houses' quarrel is hot enough for blood: a war, or heads who think very ill of each other.</summary>
    public const int ViolenceHeat = 60;
    private static string? Kinship(World w, House a, House b)
    {
        bool Of(Character c, string houseId) => c.BornHouseId == houseId || w.Char(c.MotherId)?.HouseId == houseId || w.Char(c.FatherId)?.HouseId == houseId;
        var kin = w.LivingCharacters().Where(c => (c.HouseId == a.Id && Of(c, b.Id)) || (c.HouseId == b.Id && Of(c, a.Id))).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        return kin == null ? null : $"{kin.Name} of {w.House(kin.HouseId)?.Name} is of {(kin.HouseId == a.Id ? b.Name : a.Name)}'s blood";
    }

    /// <summary>What one house could sue another over this year. There must be a quarrel between the two (a war, or heads who
    /// think ill of each other: <see cref="QuarrelHeat"/>); then every matter the world records between them is a ground, and the
    /// standing quarrel itself is one. Each ground has its own facts: how plain the law is, what turns on it, and whom it favours.</summary>
    public static List<Ground> Grounds(World w, House? plaintiff, House? defendant)
    {
        var list = new List<Ground>(); if (plaintiff == null || defendant == null || plaintiff.Id == defendant.Id || Heat(w, plaintiff, defendant) < QuarrelHeat) return list;
        // a debt is sued over only by the house it is owed to, and the law leans to the lender (B8)
        bool lends = CreditorOf(w, plaintiff, defendant) == plaintiff.Id;
        void Add(string matter, string record)
        {
            if (list.Any(g => g.Matter == matter)) return;
            string id = SuitId(w, plaintiff.Id, defendant.Id, matter); var (weight, stake) = Weigh(id);
            list.Add(new Ground(matter, Matters.First(m => m.id == matter).says, record, weight, stake, matter == "debt" ? plaintiff.Id : Hash(id + ":right") % 2 == 0 ? plaintiff.Id : defendant.Id));
        }
        if (SharedRegion(w, plaintiff.Id, defendant.Id) is { } region) Add("boundary", $"both houses hold worlds in {region}");
        if (lends && DebtBetween(w, plaintiff, defendant) is { } debt) Add("debt", debt);
        if (Tenure(w, plaintiff, defendant) is { } tenure) Add("contract", tenure);
        if (Kinship(w, plaintiff, defendant) is { } kin) Add("inheritance", kin);
        // only where a battle was fought between them: a war with no battle has no wreck and no prize (the playtest of 2026-12, politician W17:
        // "the salvage of a wreck (the two houses are at war, and ships have been lost)" against a house that never had a ship)
        if (w.Battles.LastOrDefault(x => (x.AttackerId == plaintiff.Id && x.DefenderId == defendant.Id) || (x.AttackerId == defendant.Id && x.DefenderId == plaintiff.Id)) is { } fight && Wrecked(fight))
            Add("salvage", $"the battle of {fight.Place} in year {fight.Year}");   // the year it was fought, as the chronicle dates it (docs/PERSONA_PLAYTEST.md, round 1, A-10)
        // the kinds of case round 2 added (D-14), on their own grounds
        if (Fought(w, plaintiff, defendant) is { } taken) Add(Prize, taken);
        if (RecordOf(w, plaintiff, defendant, Charter) is { Length: > 0 } charter) Add(Charter, charter);
        if (Heat(w, plaintiff, defendant) >= ViolenceHeat) Add(Violence, RecordOf(w, plaintiff, defendant, Violence));
        if (Governed(w, plaintiff, defendant) is { } governed) Add(AppealMatter, governed);
        // the standing quarrel is over something the two could quarrel over, and not what they went to law over lately (persona playtest E14)
        var open = Fitting(w, plaintiff, defendant).Where(m => list.All(g => g.Matter != m) && Fresh(w, plaintiff.Id, defendant.Id, m) && (m != "debt" || lends)).ToList();
        if (open.Count > 0) Add(open[(int)(Hash($"suit_{w.Turn}_{plaintiff.Id}_{defendant.Id}") % (uint)open.Count)], "the standing quarrel between the two heads");
        return list;
    }

    // ---------------- which matters fit two houses, and how lately they went to law over one (persona playtest E14) ----------------

    /// <summary>The years two houses do not go to law again over the same matter: a suit every year over the salvage of one wreck was
    /// the loudest repetition in the game (persona playtest E14).</summary>
    public const int SuitYears = 10;
    private static string SuitCooldownKey(string a, string b, string matter) => "suit_cd:" + (string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a) + ":" + matter;
    /// <summary>Whether two houses may go to law over a matter: not within <see cref="SuitYears"/> of the last suit between them over it.</summary>
    public static bool Fresh(World w, string a, string b, string matter) => w.Counter(SuitCooldownKey(a, b, matter)) <= w.Turn;
    /// <summary>The year two houses may go to law again over a matter, or 0 if they may now.</summary>
    public static int FreshFrom(World w, string a, string b, string matter) => Fresh(w, a, b, matter) ? 0 : w.Counter(SuitCooldownKey(a, b, matter));
    /// <summary>A suit between two houses over a matter is entered: not again for <see cref="SuitYears"/>. Where it names the player's
    /// house, the house rests from the bench for <see cref="SuitRestYears"/>, and the matter is marked for it whoever the other house is.</summary>
    private static void Sued(World w, string a, string b, string matter)
    {
        if (matter.Length > 0) w.WorldCounters[SuitCooldownKey(a, b, matter)] = w.Turn + SuitYears;
        if (w.Protagonist?.HouseId is { } mine && (a == mine || b == mine))
        {
            w.WorldCounters[AtLawKey(mine)] = w.Turn + SuitRestYears;
            if (matter.Length > 0) w.WorldCounters[LawMatterKey(mine, matter)] = w.Turn + SuitYears;
        }
    }
    /// <summary>The marks of suits long past are let go.</summary>
    private static void SuitsForgotten(World w)
    {
        foreach (var k in w.WorldCounters.Where(kv => (kv.Key.StartsWith("suit_cd:", StringComparison.Ordinal) || kv.Key.StartsWith("at_law:", StringComparison.Ordinal) || kv.Key.StartsWith("law_matter:", StringComparison.Ordinal)) && kv.Value <= w.Turn).Select(kv => kv.Key).ToList())
            w.WorldCounters.Remove(k);
    }

    // ---------------- how often the bench draws the player's house into a suit (docs/PERSONA_PLAYTEST.md, wish 7) ----------------

    /// <summary>The years after a suit that names the player's house (drawn up by the bench, or brought by the house) before the bench
    /// draws the house into another. It drew the house into one in a year of every three, in some games every year, and over the same
    /// matter again within five years: "a lawsuit every single year" (docs/LADDER.md, "The docket": at most two a decade).</summary>
    public const int SuitRestYears = 5;
    private static string AtLawKey(string houseId) => "at_law:" + houseId;
    private static string LawMatterKey(string houseId, string matter) => "law_matter:" + houseId + ":" + matter;
    /// <summary>Whether the bench may draw the house into a suit this year: not while it rests from the last one.</summary>
    public static bool Rested(World w, string houseId) => w.Counter(AtLawKey(houseId)) <= w.Turn;
    /// <summary>The year the bench may draw the house into a suit again, or 0 if it may now.</summary>
    public static int RestedFrom(World w, string houseId) => Rested(w, houseId) ? 0 : w.Counter(AtLawKey(houseId));
    /// <summary>Whether the house went to law over a matter, with any house, in the last <see cref="SuitYears"/>.</summary>
    public static bool LatelyOver(World w, string houseId, string matter) => w.Counter(LawMatterKey(houseId, matter)) > w.Turn;
    /// <summary>What two houses could go to law over at all, in the order of <see cref="Matters"/>: a boundary only between houses that
    /// hold worlds in one region, a debt only where one owes the other (<see cref="DebtBetween"/>), an inheritance only where one of the
    /// one house is of the other's blood, the salvage of a wreck and a prize only where the two have fought a battle; a contract between any two.</summary>
    public static List<string> Fitting(World w, House a, House b)
    {
        var list = new List<string>();
        if (SharedRegion(w, a.Id, b.Id) != null) list.Add("boundary");
        if (DebtBetween(w, a, b) != null) list.Add("debt");
        list.Add("contract");
        if (Kinship(w, a, b) != null) list.Add("inheritance");
        bool fought = w.Battles.Any(x => (x.AttackerId == a.Id && x.DefenderId == b.Id) || (x.AttackerId == b.Id && x.DefenderId == a.Id));
        if (w.Battles.Any(x => Wrecked(x) && ((x.AttackerId == a.Id && x.DefenderId == b.Id) || (x.AttackerId == b.Id && x.DefenderId == a.Id)))) list.Add("salvage");
        // the kinds round 2 added (D-14): a prize where they have fought, a charter where they share a region, violence where the quarrel
        // is hot enough for blood, an appeal where both hold worlds and one of them governs one
        if (fought) list.Add(Prize);
        if (SharedRegion(w, a.Id, b.Id) != null) list.Add(Charter);
        if (Heat(w, a, b) >= ViolenceHeat) list.Add(Violence);
        if (Governed(w, a, b) != null) list.Add(AppealMatter);
        return list;
    }
    /// <summary>The matters two houses could go to law over this year: what fits them, less what they went to law over lately.</summary>
    public static List<string> OpenMatters(World w, House a, House b) => Fitting(w, a, b).Where(m => Fresh(w, a.Id, b.Id, m)).ToList();
    /// <summary>How the law stands on a ground for the house that would bring it, in words.</summary>
    public static string LawOn(Ground g, string houseId) =>
        (g.Weight == Plain ? "The law, read plainly, is " : g.Weight == Arguable ? "The law is arguable, and leans " : "The law is doubtful, and if it leans at all it leans ") + (g.RightId == houseId ? "with you" : "against you") + ".";

    /// <summary>The praetor who would hear a suit between two houses: one of neither house, the one with the fewest suits waiting,
    /// then the longest sitting.</summary>
    public static Character? Bench(World w, string houseA, string houseB) =>
        w.Magistrates.Where(m => m.OfficeId == Praetor && m.HouseId != houseA && m.HouseId != houseB && w.Char(m.CharacterId) is { Alive: true } c && c.HouseId != houseA && c.HouseId != houseB)
            .OrderBy(m => w.OfficeWork.Count(x => x.Held && x.Choice.Length == 0 && x.HolderId == m.CharacterId)).ThenBy(m => m.SinceTurn).ThenBy(m => m.CharacterId, StringComparer.Ordinal)
            .Select(m => w.Char(m.CharacterId)).FirstOrDefault();

    // ---------------- bringing a suit ----------------

    public static string? BringRefusal(World w, Character? head, House? target, string matter)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house brings a suit for it";
        if (ChargeSystem.AbroadSays(w, head, head.Id == w.ProtagonistId) is { } away) return away;
        if (!PolitySystem.InReach(w, house.Id)) return "the courts of the Reach are not yours to use";
        if (target == null || target.Id == house.Id || World.Outsider(target.Id) || !PolitySystem.InReach(w, target.Id) || Economy.HeadOf(w, target) == null) return "there is no such house to bring before the courts of the Reach";
        if (w.Counter(SuedKey(house.Id)) == w.Turn + 1) return "your house has brought a suit this year";
        if (w.OfficeWork.Any(b => b.Kind == Case && b.Held && b.Choice.Length == 0 && ((b.HouseA == house.Id && b.HouseB == target.Id) || (b.HouseA == target.Id && b.HouseB == house.Id))))
            return $"a suit between your house and {target.Name} is already waiting to be heard";
        if (Heat(w, house, target) < QuarrelHeat)
            return $"you have no quarrel with {target.Name} that a court would hear: it takes a war, or two heads who think ill of each other (their regard and yours must come to {Counted.Figure(-QuarrelHeat)} or worse, and they come to {Counted.Figure(Regard(w, house, target) + Regard(w, target, house))})";
        var ground = Grounds(w, house, target).FirstOrDefault(g => g.Matter == matter); if (ground == null) return "there is no such ground between the two houses";
        if (FreshFrom(w, house.Id, target.Id, matter) is > 0 and var from) return $"your house and {target.Name} went to law over {ground.Says} lately: not again before year {from}";   // persona playtest E14
        if (Bench(w, house.Id, target.Id) == null) return "no praetor of a third house sits to hear it";
        // a suit that cannot go the house's way is not offered as one that might (the playtest of 2026-12, politician C14: "0 in 100" and a live "Bring it")
        if (SuitOdds(w, house, target, ground) is { chance: 0 } none) return $"as it stands it cannot go your way: the praetor is {none.why}";
        int fee = FeeOf(ground.Stake);
        if (house.Treasury.Credits < fee) return $"the filing fee is {Money.Credits(fee)} and the house has {Money.Held(house.Treasury)}";
        return house.Treasury.Influence >= BringClout ? null : $"needs {BringClout} clout and the house has {house.Treasury.Influence}";
    }

    /// <summary>The suit is brought: the fee and the clout are paid, the other head takes it ill, and it is entered to be heard at
    /// the end of next year.</summary>
    public static OfficeBusiness Bring(World w, Character head, House target, string matter)
    {
        var house = w.House(head.HouseId)!; var g = Grounds(w, house, target).First(x => x.Matter == matter); var judge = Bench(w, house.Id, target.Id)!;
        var b = new OfficeBusiness
        {
            Id = SuitId(w, house.Id, target.Id, matter), RungId = Praetor, HolderId = judge.Id, Kind = Case, Turn = w.Turn, HouseA = house.Id, HouseB = target.Id,
            RightId = g.RightId, Matter = g.Matter, Weight = g.Weight, Stake = g.Stake, Held = true, PlaintiffId = house.Id, Record = RecordOf(w, house, target, g.Matter)
        };
        w.OfficeWork.Add(b); PayFee(w, house, FeeOf(g.Stake)); house.Treasury.Influence -= BringClout; Sued(w, house.Id, target.Id, matter);
        Shift(w, target, house, -BringRegard, RegardBook.Suit); w.WorldCounters[SuedKey(house.Id)] = w.Turn + 1; w.WorldCounters["suits_brought"] = w.Counter("suits_brought") + 1;
        w.Log($"{house.Name} brought a suit against {target.Name} over {MatterOf(b)}: {Money.Credits(g.Stake)} turned on it. {judge.Name}, praetor, heard it at the end of next year. {LawFor(w, b, house.Id, chronicle: true)}");
        return b;
    }

    // ---------------- the counter-suit ----------------

    public static string? CounterRefusal(World w, Character? head, OfficeBusiness? b)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house brings a counter-suit";
        if (b == null || !b.Held || b.Kind != Case || b.Choice.Length > 0 || (b.HouseA != house.Id && b.HouseB != house.Id)) return "no such suit is waiting";
        if (PlaintiffOf(w, b) == house.Id) return "it is your own suit: there is nothing to counter";
        if (b.Countered) return "a counter-suit has been brought already";
        if (WeightOf(b) == Plain && b.RightId != house.Id) return "the law, read plainly, is against you: no advocate would put the house's name to a counter-suit";
        int fee = FeeOf(StakeOf(b));
        if (house.Treasury.Credits < fee) return $"the filing fee is {Money.Credits(fee)} and the house has {Money.Held(house.Treasury)}";
        return house.Treasury.Influence >= CounterClout ? null : $"needs {CounterClout} clout and the house has {house.Treasury.Influence}";
    }

    /// <summary>The defendant brings its own claim on the same matter: what turns on the suit is doubled, and whoever loses pays
    /// all of it. Terms out of court are half of the doubled sum.</summary>
    public static void Counter(World w, Character head, OfficeBusiness b)
    {
        var house = w.House(head.HouseId)!; var plaintiff = w.House(PlaintiffOf(w, b));
        PayFee(w, house, FeeOf(StakeOf(b))); house.Treasury.Influence -= CounterClout;
        b.PlaintiffId = plaintiff?.Id ?? b.PlaintiffId; b.Stake = StakeOf(b) * 2; b.Countered = true; Shift(w, plaintiff, house, -CounterRegard, RegardBook.Suit);
        w.WorldCounters["counter_suits"] = w.Counter("counter_suits") + 1;
        w.Log($"{house.Name} answered {plaintiff?.Name}'s suit with a counter-suit, over {MatterOf(b)}. {Money.Credits(StakeOf(b))} now turned on it, and whoever lost paid it.");
    }

    /// <summary>At the turn of the year in which the player's house brought a suit, the house it sued answers: with a counter-suit,
    /// if the law leans its way and is not doubtful, and it has the fee and the clout.</summary>
    private static void Answered(World w)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null) return;
        foreach (var b in w.OfficeWork.Where(b => b.Held && b.Choice.Length == 0 && b.Kind == Case && b.PlaintiffId == mine && b.Turn == w.Turn && !b.Countered).OrderBy(b => b.Id, StringComparer.Ordinal).ToList())
        {
            var defendant = w.House(OtherIn(b, mine)); var head = defendant != null ? Economy.HeadOf(w, defendant) : null;
            if (defendant == null || head == null || b.RightId != defendant.Id || WeightOf(b) == Doubtful || CounterRefusal(w, head, b) != null) continue;
            Counter(w, head, b);
            w.Tell("warn", $"{defendant.Name} answers your suit with a counter-suit, over {MatterOf(b)}: {Money.Credits(StakeOf(b))} now turn on it, and whoever loses pays it. {LawFor(w, b, mine)}", "senate:ladder");
        }
    }

    /// <summary>A suit that named the player's house is decided: one the house brought itself is marked apart, with the head it sued,
    /// and what was paid on it (<see cref="SuitPaidKey"/>), so that its report offers to send back only money that came.</summary>
    private static void Ruled(World w, OfficeBusiness b, bool won, int paid)
    {
        var mine = w.Protagonist?.HouseId;
        if (mine == null || b.PlaintiffId != mine) { w.WorldFlags.Add(won ? "case_won" : "case_lost"); return; }
        Mark(w, won ? SuitWonFlag : SuitLostFlag); w.WorldCounters[SuitPaidKey] = paid;
        foreach (var c in w.Characters.Values) c.Flags.Remove(SuedChar);   // one such report at a time: it is about the head last sued
        if (w.House(OtherIn(b, mine)) is { } defendant && Economy.HeadOf(w, defendant) is { } head) head.Flags.Add(SuedChar);
    }

    // ---------------- a charge against one of the player's house ----------------

    /// <summary>The charges against a house's people that wait to be heard.</summary>
    public static List<Indictment> ChargesOn(World w, string houseId) =>
        w.Indictments.Where(c => c.Outcome.Length == 0 && c.HouseId == houseId).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
    public static bool UnderCharge(World w, string deedId) => w.Indictments.Any(c => c.Outcome.Length == 0 && c.DeedId == deedId);
    public static OfficeDeed? DeedOf(World w, Indictment c) => w.OfficeRecord.FirstOrDefault(d => d.Id == c.DeedId);
    /// <summary>What a pleader brings to a defence: their law and oratory, and the bar retained behind the house's advocate.</summary>
    public static int DefenceOf(World w, Character? pleader) =>
        pleader is not { Alive: true } ? 0 : Craft(pleader) + (HouseholdSystem.IsAdvocateOf(w, pleader.HouseId, pleader.Id) ? w.Counter(HouseholdSystem.CounselEdgeKey(pleader.HouseId)) : 0);
    /// <summary>Who is to plead a charge, if they still live and are still of the house.</summary>
    public static Character? PleaderOf(World w, Indictment c) => w.Char(c.PleaderId) is { Alive: true } p && p.HouseId == c.HouseId && !ChargeSystem.Abroad(w, p) ? p : null;
    /// <summary>The praetor who is to hear a charge: the one named when it was brought while they sit, or whoever would hear it now.</summary>
    public static Character? JudgeOf(World w, Indictment c)
    {
        if (w.Char(c.JudgeId) is { Alive: true } j && Seat(w, j.Id)?.OfficeId == Praetor && j.HouseId != c.HouseId && j.HouseId != c.AccuserId) return j;
        return DeedOf(w, c) is { } d ? Court(w, d, c.AccuserId) : null;
    }
    /// <summary>In a hundred, how likely a charge is found proved before a praetor who goes by the pleading.</summary>
    public static int ProvedChance(World w, string accuserHouseId, int defence, int prosecution = 0) => Math.Clamp(40 + EdictSystem.CourtLean(w) + (Craft(Advocate(w, accuserHouseId)) + prosecution) * 6 - defence * 4, 0, 100);   // as the verdict reckons it, an edict on the courts with it
    /// <summary>What a conviction would cost the house, in words.</summary>
    public static string ConvictionSays(World w, Character who) =>
        $"If it is found proved, {who.Name} is put out of any office and may not stand for {BarYears} years, the house pays {Money.Credits(FineCredits)} and loses {ConvictLegitimacy} legitimacy, and its candidates lose votes for {ScandalYears} years.";
    /// <summary>What admitting it would cost, in words.</summary>
    public static string AdmitSays(World w, Character who) =>
        $"The house pays the fine of {Money.Credits(FineCredits)} now and loses {AdmitLegitimacy} legitimacy. There is no trial: {who.Name} keeps what {Pronoun.He(who)} {Pronoun.Verb(who, "hold", "holds")} and may stand, and no scandal is laid on the house's candidates.";

    /// <summary>Another house charges one of the player's house, or anybody charges one of the powerful (docs/LADDER.md, "A charge
    /// against the powerful"): it is not heard this year. It is written down, and the house is told; another house's accused is
    /// answered for by its best pleader.</summary>
    /// <param name="cause">Why the house brings it, said to the player when it is against the player's house (E-03: "with its cause").</param>
    public static Indictment Indict(World w, OfficeCatalog offices, Character head, OfficeDeed d, string cause = "")
    {
        var accuser = w.House(head.HouseId)!; var judge = Court(w, d, accuser.Id)!; var who = w.Char(d.CharacterId)!; var accused = w.House(d.HouseId);
        // a charge the player brings is a trial at the end of this year; one against the powerful, or one another house brings at the year's
        // turn, at the end of the next (the persona playtest, round 2, E-05: "a charge is decided the instant you click")
        bool byPlayer = accuser.Id == w.Protagonist?.HouseId, powerful = ChargeSystem.Powerful(w, d);
        var c = new Indictment { Id = "charge_" + d.Id, DeedId = d.Id, AccuserId = accuser.Id, AccusedId = who.Id, HouseId = d.HouseId, JudgeId = judge.Id, Turn = w.Turn, HearTurn = byPlayer && !powerful ? w.Turn : w.Turn + 1 };
        w.Indictments.Add(c);
        if (d.HouseId != w.Protagonist?.HouseId && Advocate(w, d.HouseId) is { } best) c.PleaderId = best.Id;   // another house sends its best, as it does to a charge heard at once
        w.WorldCounters[TriedKey(accuser.Id)] = w.Turn + 1;
        w.Log(byPlayer && !powerful ? $"{accuser.Name} charged {who.Name}{(accused == null || who.Name.EndsWith(" " + accused.Name, StringComparison.Ordinal) ? "" : " of " + accused.Name)}, who {DeedSays(w, offices, d)}. The trial was set for the year's end, before {judge.Name}, praetor."
            : $"{accuser.Name} charged {who.Name} of {accused?.Name}, who {DeedSays(w, offices, d)}. {judge.Name}, praetor, heard it {(byPlayer ? "at the end of next year" : "at the year's end")}.");   // the player brings it in the year, the others at its courts
        // the one charged is named by their part in the house, and the house answers for it (E-09: "the charge should say who")
        if (d.HouseId == w.Protagonist?.HouseId)
            w.Tell("warn", $"{accuser.Name} charges {SchemeSystem.NameOf(w, who)}, who {DeedSays(w, offices, d)}: the house answers for it. {judge.Name}, praetor, who is {Verdict(w, d, accuser.Id, judge, 0).why}, hears it at the end of the year.{RumourSays(d)} {ConvictionSays(w, who)} Until then you may send someone to plead, hire an advocate, gather witnesses, or admit it and pay the fine." + (cause.Length > 0 ? " " + cause : ""), "senate:ladder", who.Id);
        ChargeSystem.Brought(w, accuser.Id, d, c);
        AiTrial(w, c);   // a house of the Reach on either side does what its means allow, and it is said (E-05)
        return c;
    }

    /// <summary>The charges waiting against one person, while they are of the house that answers for them.</summary>
    public static List<Indictment> ChargesAgainst(World w, Character who) =>
        w.Indictments.Where(c => c.Outcome.Length == 0 && c.AccusedId == who.Id && c.HouseId == who.HouseId).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
    /// <summary>One cast out of their house leaves its charges behind: what waits against them lapses that day, and the house is told
    /// (persona playtest round 1, H-19: the charge window still said "the house pays" after the casting out).</summary>
    public static void LeftTheHouse(World w, Character who, House was)
    {
        foreach (var c in w.Indictments.Where(c => c.Outcome.Length == 0 && c.AccusedId == who.Id && c.HouseId == was.Id).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            c.Outcome = Lapsed; string why = $"{who.Name} is no longer of {was.Name}";
            w.Log($"The charge against {who.Name} lapsed: {why}.");
            if (was.Id == w.Protagonist?.HouseId) w.Tell("info", $"The charge against {who.Name} has lapsed and will not be heard: {why}.", "senate:ladder", who.Id);
        }
    }
    /// <summary>What becomes of the charges against one struck out or cast out, for the box that asks first: "" when none waits.</summary>
    public static string ChargesOnLeaving(World w, Character who, bool leaves)
    {
        var list = ChargesAgainst(w, who); if (list.Count == 0) return "";
        string by = string.Join(" and ", list.Select(c => w.House(c.AccuserId)?.Name ?? "a house").Distinct());
        bool one = list.Count == 1; string charge = $"The {(one ? "charge" : "charges")} {by} brought against {Pronoun.Him(who)}";
        return leaves ? $" {charge} {(one ? "lapses" : "lapse")} that day: {Pronoun.He(who)} {Pronoun.Is(who)} no longer of your house, and your house pays nothing for {(one ? "it" : "them")}."
            : $" {charge} still {(one ? "falls" : "fall")} on the house: {Pronoun.He(who)} {Pronoun.Verb(who, "stay", "stays")} of it.";
    }

    /// <summary>The charges held from last year are heard.</summary>
    private static void HearCharges(World w, OfficeCatalog offices)
    {
        w.Indictments.RemoveAll(c => c.Outcome.Length > 0 && c.Turn < w.Turn - 1);
        foreach (var c in w.Indictments.Where(c => Due(w, c)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            var d = DeedOf(w, c); var who = w.Char(c.AccusedId); var accuser = w.House(c.AccuserId); var head = accuser != null ? Economy.HeadOf(w, accuser) : null;
            var judge = d != null ? JudgeOf(w, c) : null;
            if (d == null || d.Answered || who is not { Alive: true } || who.HouseId != c.HouseId || head == null || judge == null)
            {
                c.Outcome = Lapsed; string name = who?.Name ?? "one of the house";
                // why it lapsed, said to the house as well as written down (persona playtest E6: answered, then lapsed with no reason)
                string why = who is not { Alive: true } ? $"{name} is dead" : who.HouseId != c.HouseId ? $"{name} is no longer of {w.House(c.HouseId)?.Name ?? "the house"}"
                    : d == null ? "the record of what was done is no longer kept" : d.Answered ? "what was done has been answered for already"
                    : head == null ? $"{accuser?.Name ?? "the house that brought it"} has no head to bring it" : "no praetor of a third house sits who could hear it";
                w.Log($"The charge against {name} lapsed: {why}.");
                if (c.HouseId == w.Protagonist?.HouseId) w.Tell("info", $"The charge against {name} has lapsed and will not be heard: {why}.", "senate:ladder");
                continue;
            }
            Prosecute(w, offices, head, d, judge, c);
        }
    }

    public static string? ChargePleadRefusal(World w, Character? head, Indictment? c, Character? pleader)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house sends its pleader";
        if (c == null || c.Outcome.Length > 0 || c.HouseId != house.Id) return "no such charge is waiting";
        if (pleader is not { Alive: true } || pleader.HouseId != house.Id || pleader.Age < DynastySystem.AgeOfMajority) return "there is no one of age in the house to send";
        if (ChargeSystem.AbroadSays(w, pleader, pleader.Id == w.ProtagonistId) is { } away) return away;   // an exile pleads in no court of the Reach
        return c.PleaderId == pleader.Id ? $"{Pronoun.He(pleader)} {Pronoun.Is(pleader)} already sent to plead it" : null;
    }
    public static void SendDefender(World w, Character head, Indictment c, Character pleader)
    {
        c.PleaderId = pleader.Id; var who = w.Char(c.AccusedId); Remember(w, head, pleader);
        w.Log($"{pleader.Name} was to answer the charge against {(who?.Id == pleader.Id ? Pronoun.Himself(pleader) : who?.Name)} for {CourtshipSystem.HouseSaid(w.House(head.HouseId))}. {MatchedSays(pleader, DefenceOf(w, pleader), Craft(Advocate(w, c.AccuserId)), CourtshipSystem.HouseSaid(w.House(c.AccuserId)) + "'s best pleader")}");
    }
    /// <summary>What sending this pleader would do, in words, for the docket.</summary>
    public static string ChargePleadSays(World w, Indictment c, Character pleader)
    {
        var d = DeedOf(w, c); var judge = JudgeOf(w, c); int ours = DefenceOf(w, pleader); if (d == null || judge == null) return $"law and oratory {ours}";
        string why = Verdict(w, d, c.AccuserId, judge, ours).why;
        int theirs = ProsecutionAt(w, c), with = ChargeChance(w, d, c.AccuserId, judge, ours + c.DefenceHired + c.DefenceWitnesses, ProsecutionEdge(c)), none = ChargeChance(w, d, c.AccuserId, judge, c.DefenceHired + c.DefenceWitnesses, ProsecutionEdge(c));
        return $"law and oratory {ours}: " + (why == UprightWhy ? $"the praetor is upright and goes by the record, {(SchemeSystem.Rumour(d) ? "where a rumour weighs little" : "which weighs")}, and by the pleading: against the prosecution's {theirs}, about {with} in a hundred that it is found proved ({none} with nobody to answer)"
            : why.StartsWith("bought", StringComparison.Ordinal) ? "the praetor has been bought, and pleading will not move it"
            : why.StartsWith("a friend", StringComparison.Ordinal) ? "the praetor is a friend of your house and will let them go, whoever pleads"
            : why.StartsWith("known", StringComparison.Ordinal) ? $"the praetor is for sale and will find for {RicherHouse(w.House(c.AccuserId), w.House(c.HouseId))}; it would take {AdvocateHolds} to keep the verdict from being sold"
            : $"against their {Craft(Advocate(w, c.AccuserId))}, about {PleadedChance(w, d, c.AccuserId, ours)} in a hundred that it is found proved ({PleadedChance(w, d, c.AccuserId, 0)} with nobody to answer)");
    }

    public static string? AdmitRefusal(World w, Character? head, Indictment? c)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house answers a charge for it";
        var who = c != null ? w.Char(c.AccusedId) : null;
        if (c == null || c.Outcome.Length > 0 || c.HouseId != house.Id || who is not { Alive: true } || DeedOf(w, c) == null) return "no such charge is waiting";
        if (who.Id != head.Id && CourtshipSystem.Wilful(who) && w.FamilyAutonomy > 0) return $"{who.Name} will not admit it: it is {Pronoun.His(who)} name, and {Pronoun.He(who)} {Pronoun.Verb(who, "mean", "means")} to be heard";
        return house.Treasury.Credits >= FineCredits ? null : $"the fine is {Money.Credits(FineCredits)} and the house has {Money.Held(house.Treasury)}";
    }

    /// <summary>A wrong the record holds twice, by the same person in the same words ("ruled against the law for a friend as praetor in year
    /// 16, against House Morrow"), is answered once: when one is admitted or heard, the other is answered with it, and a charge waiting on it
    /// lapses that day, the house told why (the playtest of 2026-12, veteran B8 and W31: a charge admitted and paid for in year 22 came back
    /// in year 23 in the same words at 90 in 100, with an advocate hired for it, and was tried and let go).</summary>
    public static void AnswerTwins(World w, OfficeCatalog offices, OfficeDeed d)
    {
        string says = DeedSays(w, offices, d);
        foreach (var twin in w.OfficeRecord.Where(x => x.Id != d.Id && !x.Answered && x.CharacterId == d.CharacterId && DeedSays(w, offices, x) == says).ToList())
        {
            twin.Answered = true;
            foreach (var open in w.Indictments.Where(x => x.DeedId == twin.Id && x.Outcome.Length == 0).ToList())
            {
                open.Outcome = Lapsed; string name = w.Char(open.AccusedId)?.Name ?? "one of the house";
                w.Log($"The charge against {name} lapsed: what was done had been answered for already.");
                if (open.HouseId == w.Protagonist?.HouseId) w.Tell("info", $"The charge against {name} has lapsed and will not be heard: what was done has been answered for already.", "senate:ladder");
            }
        }
    }
    /// <summary>The charge is admitted before it is heard: the fine is paid in full, the house loses less standing than a conviction
    /// would cost it, and there is no trial, no bar from office and no scandal.</summary>
    public static void Admit(World w, OfficeCatalog offices, Character head, Indictment c)
    {
        var d = DeedOf(w, c)!; _trustOffice = d.RungId; _trustRegion = HomeRegion(w, d.HouseId) ?? "";
        try
        {
            var house = w.House(head.HouseId)!; var who = w.Char(c.AccusedId)!; var accuser = w.House(c.AccuserId);
            // the fine goes to the house that brought the charge, as a conviction's does (E-06); with none, to the wronged house or the chair
            if (accuser != null && accuser.Id != house.Id) PayFine(w, house, accuser, who, FineCredits);
            else
            {
                house.Treasury.Credits -= FineCredits; Presentation.TurnStages.Note(w, house, $"The fine for what {who.Name} did in office, the charge admitted", -FineCredits);
                var finedTo = w.House(d.AgainstId) is { } wronged && wronged.Id != house.Id ? wronged : RegionSystem.CapitalHolder(w) is { } chair && chair.Id != house.Id ? chair : null;
                if (finedTo != null) { finedTo.Treasury.Credits += FineCredits; Presentation.TurnStages.Note(w, finedTo, $"The fine {house.Name} paid, the charge admitted", FineCredits); }
            }
            LegitimacyBook.Move(w, house, -AdmitLegitimacy, LegitimacyBook.Courts, "A charge admitted and the fine paid"); d.Answered = true; c.Outcome = Admitted; AnswerTwins(w, offices, d); MoveTrust(w, 1); Shift(w, house, accuser, -AdmitRegard, RegardBook.Suit);
            w.WorldCounters["charges_admitted"] = w.Counter("charges_admitted") + 1;
            LifeSystem.Note(w, who, LifeSystem.Disgrace, $"Admitted what {Pronoun.He(who)} did in office before it was heard, and the house paid for it.");
            Judged(w, "", c.AccuserId, house.Id, FineCredits, null, $"{who.Name} {DeedSays(w, offices, d)}: admitted before it was heard, and the fine paid", "charge");
            if (who.Id != head.Id) { foreach (var x in w.Characters.Values) x.Flags.Remove(AdmittedChar); who.Flags.Add(AdmittedChar); Mark(w, ChargeAdmittedFlag); }
            w.Log($"{house.Name} admitted the charge {accuser?.Name} brought: {who.Name} {DeedSays(w, offices, d)}. The fine of {Money.Credits(FineCredits)} was paid, and it was not heard.");
        }
        finally { TrustDone(); }
    }
}
