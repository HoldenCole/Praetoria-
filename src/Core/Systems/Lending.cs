using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>What one lender would lend a house, and on what terms (docs/PLAYTHROUGH.md, Medium, Money: "borrow an amount you
/// choose, from a lender you can see"). <see cref="LenderId"/> is "" for the caravaneers' counting-houses.</summary>
public sealed record LoanTerms(string LenderId, string Lender, int Limit, int RatePct, string Why, string? Refusal);

/// <summary>
/// Borrowing by choice. A house may borrow from the caravaneers' counting-houses, who lend to anyone, or from any house that
/// keeps a bank. Each names a limit and a rate: the counting-houses lend on the worlds a house holds; a bank lends by its
/// size and those worlds, at a rate that follows what its head thinks of the borrower. One lender at a time: the lender a
/// house already owes will lend more, up to its limit; another wants the first paid. The standing loan the stewards of other
/// houses take (<see cref="Commands.TakeLoanCommand"/> with no lender named) is the same thing at the counting-houses' terms.
/// </summary>
public static class Lending
{
    public const string CountingHouses = "";
    /// <summary>What paying a loan sooner does, said plainly where it is paid (the persona loop, round 2, J-11): what is owed is the sum and
    /// its interest together, fixed when the loan was taken, so paying it sooner saves no interest.</summary>
    public const string EarlyRepaySays = "Repaying now saves nothing: the interest was fixed when the loan was taken and is part of what is owed. It ends the instalments sooner.";
    /// <summary>Amounts are offered in steps of this many credits.</summary>
    public const int Step = 5;
    /// <summary>What a lender adds to its limit for each world the borrower holds, and how many worlds it counts.</summary>
    public const int PerWorld = 10, WorldsCounted = 4;
    /// <summary>What a bank will lend for each level it has.</summary>
    public const int PerBankLevel = 20;
    /// <summary>A banker who thinks this well of you takes <see cref="RegardPct"/> off the rate; this ill, adds it; at <see cref="WontAt"/> lends nothing.</summary>
    public const int GoodRegard = 20, IllRegard = -10, WontAt = -30, RegardPct = 10;
    /// <summary>What a patron takes off for a client, and what a house known for bad business pays more everywhere.</summary>
    public const int PatronPct = 10, BadNamePct = 10;
    public const int LeastRate = 5;

    /// <summary>The counting-houses' rate: what the standing loan has always cost (20 for 26 is 30 in the hundred).</summary>
    public static int BaseRate(FinanceRules f) => (f.LoanRepay - f.LoanPrincipal) * 100 / Math.Max(1, f.LoanPrincipal);
    /// <summary>What is owed on an amount borrowed at a rate: the whole of it, interest and all, is owed from the day.</summary>
    public static int Owed(int amount, int ratePct) => amount + (amount * ratePct + 99) / 100;
    /// <summary>The same as the law of the Reach has it: under the Usury Law no loan's interest passes the cap, so the interest is
    /// rounded down to it where rounding up would pass it (500 lent at 10 in the hundred owe 500, not 600). Where contract is free,
    /// or the cap does not bind this lender (<see cref="SenateActs.LoanCap(World, string, string)"/>), it is rounded up, as it always was.</summary>
    public static int Owed(World w, int amount, int ratePct, string lenderId, string borrowerId) =>
        SenateActs.LoanCap(w, lenderId, borrowerId) is > 0 and var cap ? amount + Math.Min((amount * ratePct + 99) / 100, amount * cap / 100) : Owed(amount, ratePct);
    /// <summary>The yearly instalment on what is owed, in the proportion the standing loan has always been paid.</summary>
    public static int Instalment(FinanceRules f, int owed) => owed <= 0 ? 0 : Math.Max(1, (owed * f.LoanInstalment + f.LoanRepay - 1) / Math.Max(1, f.LoanRepay));
    public static int Years(int owed, int instalment) => owed <= 0 || instalment <= 0 ? 0 : (owed + instalment - 1) / instalment;
    /// <summary>How what is owed is paid off, year by year, in words whose sums add up to it: "400 a year for 6 years, then 200 the
    /// year after" for 2,600 at 400 (not "400 a year for 7 years", which is 2,800: docs/PERSONA_PLAYTEST.md B4); "400 a year for 6
    /// years" when it divides; "200 this year clears it" when one payment does. Every screen that says how a loan is paid says this.</summary>
    public static string Schedule(int owed, int instalment, int coin = 0)
    {
        if (owed <= 0) return coin > 0 ? $"{Money.Exact(coin)} this year clears it" : "nothing is owed";
        if (instalment <= 0) return "nothing falls due";
        long Last(int hundreds) => (long)hundreds * Money.PerUnit + coin;   // the odd single credits of the interest ride on the last payment (K-14)
        if (owed <= instalment) return $"{Money.Exact(Last(owed))} this year clears it";
        int full = owed / instalment, rest = owed % instalment;
        if (rest == 0 && coin > 0) return full - 1 <= 0 ? $"{Money.Exact(Last(instalment))} this year clears it" : $"{Money.Show(instalment)} a year for {Counted.Years(full - 1)}, then {Money.Exact(Last(instalment))} the year after";
        string each = $"{Money.Show(instalment)} a year for {Counted.Years(full)}";
        return rest == 0 ? each : $"{each}, then {Money.Exact(Last(rest))} the year after";
    }
    /// <summary>What is owed on an amount lent between houses, to the single credit: the amount and its interest at the rate, exactly
    /// (500 at 10 in the hundred owe 550, not 600: docs/PERSONA_PLAYTEST.md, round 1, K-14). Under the Usury Law no more than the cap.</summary>
    public static long OwedExact(int amount, int ratePct) => (long)amount * Money.PerUnit + (long)amount * ratePct;
    public static long OwedExact(World w, int amount, int ratePct, string lenderId, string borrowerId) =>
        SenateActs.LoanCap(w, lenderId, borrowerId) is > 0 and var cap ? (long)amount * Money.PerUnit + Math.Min((long)amount * ratePct, (long)amount * cap) : OwedExact(amount, ratePct);
    /// <summary>What a house pays this year on what it owes.</summary>
    public static int InstalmentOf(House h, FinanceRules f) => h.Debt <= 0 ? 0 : Math.Min(h.Debt, h.LoanInstalment > 0 ? h.LoanInstalment : f.LoanInstalment);
    /// <summary>What a house pays this year on what it owes, in the world as it stands: nothing while a moratorium on debts is in force (docs/EDICTS.md).</summary>
    public static int InstalmentOf(World w, House h, FinanceRules f) => EdictSystem.DebtsAreStayed(w) ? 0 : InstalmentOf(h, f);

    private static int Worlds(World w, string houseId) => Math.Min(WorldsCounted, w.HoldingsOf(houseId).Count(h => h.IsPlanet));

    /// <summary>Every lender there is for this house, the counting-houses first, then the banks by what they would lend.</summary>
    public static List<LoanTerms> Lenders(World w, string borrowerId, BusinessCatalog ventures)
    {
        var list = new List<LoanTerms>(); var house = w.House(borrowerId); if (house == null) return list;
        var f = ventures.Finance; int baseRate = BaseRate(f), worlds = Worlds(w, borrowerId); bool bad = VentureSystem.BadName(w, borrowerId);
        string? Elsewhere(string lenderId) => house.Debt > 0 && house.LenderId != lenderId
            ? $"you owe {Money.Show(house.Debt)} to {LenderName(w, house.LenderId)}: a second lender wants the first paid" : null;
        {
            int limit = f.LoanPrincipal + PerWorld * worlds, rate = baseRate + (bad ? BadNamePct : 0);
            string why = $"They lend to anyone: {Money.Show(f.LoanPrincipal)}, and {Money.Show(PerWorld)} more for each world held (they count {WorldsCounted} at most), at {baseRate} in the hundred"
                + (bad ? $", and {BadNamePct} more to a house known for bad business" : "") + ".";
            list.Add(new LoanTerms(CountingHouses, "the counting-houses", limit, rate, why, Elsewhere(CountingHouses)));
        }
        var me = Economy.HeadOf(w, house);
        foreach (var bank in w.Businesses.Values.Where(b => b.OwnerId != borrowerId && !World.Outsider(b.OwnerId) && ventures.Def(b.Kind)?.Lender == true)
                     .GroupBy(b => b.OwnerId).Select(g => (owner: g.Key, level: g.Max(b => b.Level))).OrderByDescending(x => x.level).ThenBy(x => x.owner, StringComparer.Ordinal))
        {
            var owner = w.House(bank.owner); var head = owner != null ? Economy.HeadOf(w, owner) : null; if (owner == null) continue;
            int regard = head != null && me != null ? w.GetRelationship(head.Id, me.Id)?.Disposition ?? 0 : 0;
            int limit = PerBankLevel * bank.level + PerWorld * worlds, rate = baseRate; var because = new List<string>();
            if (regard >= GoodRegard) { rate -= RegardPct; because.Add($"{RegardPct} off, for {head!.Name} thinks well of you ({regard:+0;−0;0})"); }
            else if (regard <= IllRegard) { rate += RegardPct; because.Add($"{RegardPct} more, for {head!.Name} thinks ill of you ({regard:+0;−0;0})"); }
            if (house.PatronId == owner.Id) { rate -= PatronPct; because.Add($"{PatronPct} off for a client"); }
            if (bad) { rate += BadNamePct; because.Add($"{BadNamePct} more to a house known for bad business"); }
            rate = Math.Max(LeastRate, rate);
            string? no = w.AtWar(owner.Id, borrowerId) ? "you are at war with them"
                : regard <= WontAt ? $"{head?.Name ?? owner.Name} will not lend to you: {(head != null ? Pronoun.He(head) + " " + Pronoun.Verb(head, "think", "thinks") : "it thinks")} {regard:+0;−0;0} of you, and {Counted.Figure(WontAt)} is where a banker stops"
                : Elsewhere(owner.Id);
            string why = $"A bank of level {bank.level} lends {Money.Show(PerBankLevel)} for each level, and {Money.Show(PerWorld)} more for each world you hold. The rate is {baseRate} in the hundred"
                + (because.Count > 0 ? "; " + string.Join("; ", because) : "") + ".";
            list.Add(new LoanTerms(owner.Id, $"the bank of {owner.Name}", limit, rate, why, no));
        }
        return SenateActs.CapLoans(w, list, borrowerId);   // the Usury Law, where the Senate has carried one and it binds the lender
    }

    public static string LenderName(World w, string lenderId) => lenderId.Length > 0 && w.House(lenderId) is { } h ? $"the bank of {h.Name}" : "the counting-houses";

    /// <summary>The most this house may still borrow of a lender: its limit, less what is already owed it.</summary>
    public static int Room(World w, House house, LoanTerms t) => Math.Max(0, (t.Limit - (house.LenderId == t.LenderId ? house.Debt : 0)) / Step * Step);
}
