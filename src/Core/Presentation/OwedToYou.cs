using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What is owed to the house and its head, from one list (the persona loop, round 2, J-05: "after 'Lend it, on proper terms' the ledger says
/// 'Nothing owed' and no loan owed to me appears anywhere"): what other houses owe on loans the house made them, what the houses that
/// borrowed of its bank owe it, the war bonds of the Reach it holds, and what the head's own kin owe the head's purse. Each with what is
/// owed, on what terms, what has been paid, what falls due next year and whether it is late. Read only. RNG-free.
/// </summary>
public static class OwedToYou
{
    /// <summary>One thing owed: who owes it, what it is, what is still owed (single credits), the terms in words, what has been paid of it
    /// (single credits), what falls due next year (single credits), and whether it is late, in words ("" when it is not).</summary>
    public sealed record Line(string Who, string WhoId, string What, long Owed, string Terms, long Paid, long DueNext, string Late, string Kind);

    public const string LoanKind = "loan", BankKind = "bank", BondKind = "bond", KinKind = "kin";

    public static IReadOnlyList<Line> Of(World w, House house)
    {
        var list = new List<Line>();
        // loans the house made another house, on terms (the Houses window, a report's choice, the in-laws' loan "on proper terms")
        foreach (var l in w.HouseLoans.Where(l => l.LenderId == house.Id && l.Owed > 0).OrderBy(l => l.BorrowerId, StringComparer.Ordinal))
        {
            var b = w.House(l.BorrowerId); if (b == null) continue;
            long owed = DealingsSystem.OwedExact(l), at = Lending.OwedExact(w, l.Lent, l.RatePct, l.LenderId, l.BorrowerId);
            int due = Math.Min(l.Instalment, l.Owed);
            string late = l.Missed > 0 ? $"{Counted.Years(l.Missed)} short{(l.Pressed ? ", and you have pressed for it" : "")}" : w.AtWar(house.Id, b.Id) ? "nothing passes while you are at war" : "";
            list.Add(new Line(b.Name, b.Id, $"lent in year {l.Since}: {Money.Credits(l.Lent)} at {l.RatePct} in the hundred", owed,
                $"{Money.Exact(at)} owed in all, {Lending.Schedule(l.Owed, l.Instalment, l.OwedCoin)}", Math.Max(0, at - owed), Math.Min((long)due * Money.PerUnit + (l.Owed <= l.Instalment ? l.OwedCoin : 0), owed), late, LoanKind));
        }
        // what the houses that borrowed of the house's bank owe it
        foreach (var b in w.Houses.Values.Where(h => h.Id != house.Id && h.LenderId == house.Id && h.Debt > 0).OrderBy(h => h.Id, StringComparer.Ordinal))
            list.Add(new Line(b.Name, b.Id, "borrowed of your bank", (long)b.Debt * Money.PerUnit, b.LoanInstalment > 0 ? Lending.Schedule(b.Debt, b.LoanInstalment) : "nothing falls due yet", 0,
                (long)Math.Min(b.Debt, b.LoanInstalment) * Money.PerUnit, EdictSystem.DebtsAreStayed(w) ? "stayed by the Senate's edict" : "", BankKind));
        // the war bonds of the Reach the house holds: the chair owes their face, repaid when the war abroad ends
        foreach (var bd in w.Bonds.Where(b => b.HolderId == house.Id && b.Repaid < 0).OrderBy(b => b.Id, StringComparer.Ordinal))
            list.Add(new Line("The Reach", "", bd.NationId.Length == 0 ? $"lent to the Senate in year {bd.Bought}" : $"a war bond bought in year {bd.Bought}", (long)bd.Face * Money.PerUnit,
                $"{bd.YieldPct} in the hundred a year ({Money.Exact(CompanySystem.Coupon(bd))} a year), the face repaid {(bd.NationId.Length == 0 ? $"in year {bd.Bought + LateSinks.LoanYears}" : "when the war abroad ends")}",
                0, CompanySystem.Coupon(bd), "", BondKind));
        // what the head's own kin owe the head's purse
        if (Economy.HeadOf(w, house) is { } head)
            foreach (var c in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != head.Id && c.OwesHead > 0).OrderBy(c => c.Id, StringComparer.Ordinal))
                list.Add(new Line(c.Name, c.Id, $"lent from your purse{(c.OwesSince >= 0 ? $" in year {c.OwesSince}" : "")}", (long)c.OwesHead * Money.PerUnit, "paid back into your purse as they can", 0, 0,
                    c.OwesSince >= 0 && w.Turn - c.OwesSince >= WealthSystem.LoanSoursAfter ? $"owed {Counted.Years(w.Turn - c.OwesSince)}" : "", KinKind));
        return list;
    }
}
