using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The head's own purse, reckoned with the treasury (docs/MONEY.md, "One ledger", the Paradox player's P1: "the purse with it"): what
/// it takes in as the year turns, line by line (<see cref="Ahead"/>), and how it moved over the year just ended, in the three parts the
/// treasury's accounts are kept in (your own acts, as foretold, besides; <see cref="Accounts"/>), with what passed between the purse and
/// the treasury over the year, by your hand or the steward's (<see cref="Moved"/>). The purse is kept in the books' hundreds, as it
/// always was. Read only, but for its own counters, which are written over and never removed.
/// </summary>
public static class PurseBook
{
    /// <summary>One thing the purse takes in as the year turns: what it is, by how much, in the books' hundreds, and the part of the turn
    /// that pays it (<see cref="TurnStages.Parts"/>), so what the year booked of it is laid against it and not called the turn besides.</summary>
    public sealed record Line(string What, int By, string Part = "");

    /// <summary>The purse's year just ended (in the books' hundreds): where it stood as the year opened and as it closed; what you did with
    /// it in the year; what the top bar's tooltip foretold it would take in as the year turned; and what the turn did besides (a gift, a
    /// bribe, the steward's draw, an inheritance). The three add up to the change. <see cref="IntoTreasury"/> and
    /// <see cref="FromTreasury"/> are what passed between the purse and the treasury over the whole year, whoever moved it.</summary>
    public sealed record Year(long Open, long Close, long Acts, long AsForetold, long Besides, long IntoTreasury, long FromTreasury)
    {
        public long Change => Close - Open;
    }

    /// <summary>What the head's purse takes in as the year turns, before anything done in the year: the pay of a career (the allowance
    /// step pays it), the estates held, the stipend of an office, the stake in a venture founded, a venture of one's own paid over, and the
    /// dividends declared on shares held in one's own name. Each is what the system that pays it will pay, read the same way; a stake or a
    /// venture's earnings the treasury cannot then pay is paid in part, and is said in the accounts as besides.</summary>
    public static List<Line> Ahead(World w, Character head, ContentDatabase content, Economy? economy = null, YearAhead? ahead = null)
    {
        var lines = new List<Line>(); void Add(string what, int by, string part) { if (by != 0) lines.Add(new Line(what, by, part)); }
        var house = w.House(head.HouseId); if (!head.Alive || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return lines;
        Add(PayLine, WealthSystem.Pay(head), "wealth");
        Add(EstatesLine, WealthSystem.EstateIncome(w, head.Id), "wealth");
        if (LadderSystem.Active(w, content.Offices) && !head.Flags.Contains(LifeSystem.FrailChar))
            foreach (var m in w.Magistrates.Where(m => m.CharacterId == head.Id).OrderBy(m => m.OfficeId, StringComparer.Ordinal))
                if (content.Offices.Rung(m.OfficeId) is { Stipend: > 0 } rung) Add($"your stipend as {rung.Name}", rung.Stipend, "offices");
        foreach (var (b, stake) in AmbitionSystem.StakesOf(w, head)) Add($"your stake in the {b.Name}, which you founded", stake, "stakes");
        // a venture of your own, apart from the house, is paid into the purse and never through the treasury (docs/WEALTH.md, W10)
        if (economy != null)
            foreach (var b in w.Businesses.Values.Where(b => b.HeldById == head.Id && b.OwnerId == house.Id && b.CompanyId.Length == 0).OrderBy(b => b.Id, StringComparer.Ordinal))
                Add($"the earnings of the {b.Name}, your own", VentureSystem.OwnEarnings(economy.VentureEarnings(w, b), head.Purse), "holders");
        foreach (var (co, n) in CompanySystem.HeldPersonally(w, head.Id))
            if (co.LastDividend > 0 && co.Shares > 0) Add($"the dividend on your shares in {co.Name}", co.LastDividend * n / co.Shares, "wealth");
        // what the steward means to draw on it, with your leave, toward what they begin (round 4, the dynast, I9 and C13)
        if (ahead != null) foreach (var (what, draw) in ahead.PurseDraws) Add($"{StewardDrawLead}{what}, with your leave", -draw, TurnStages.StewardPart);
        return lines;
    }

    /// <summary>How the steward's draw on the purse is named on its year ahead.</summary>
    public const string StewardDrawLead = "drawn by your steward toward ";
    /// <summary>How the head's pay and estates are named on the purse's year ahead.</summary>
    public const string PayLine = "the pay of your service", EstatesLine = "your estates";
    /// <summary>For a tooltip: the purse's year ahead, line by line, ending with its sum.</summary>
    public static string AheadSays(IReadOnlyList<Line> lines) => lines.Count == 0 ? "\nThe year ahead: it takes in nothing of its own."
        : "\nThe year ahead, as the year turns:" + string.Concat(lines.Select(l => $"\n{Cap(l.What)} = {Money.Signed(l.By)}")) + $"\nThe year ahead: {Money.Signed(lines.Sum(l => l.By))}";

    public static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    // ---------------- the year's accounts ----------------

    private const string OpenKey = "purse:open", ActedKey = "purse:acted", ForetoldKey = "purse:foretold", ActedAtKey = "purse:acted_at",
        GenKey = "purse:generation", InKey = "purse:into_treasury", OutKey = "purse:from_treasury";
    private static string LastKey(string key) => "purse_last:" + key[(key.IndexOf(':') + 1)..];
    private const string LastKeptKey = "purse_last:kept", LastCloseKey = "purse_last:close";

    /// <summary>Credits passed between the head's purse and the treasury (more than nought: out of the purse into the treasury), by the
    /// head's hand or the steward's draw; counted over the year for its accounts.</summary>
    public static void Moved(World w, int intoTreasury)
    {
        if (intoTreasury > 0) w.WorldCounters[InKey] = w.Counter(InKey) + intoTreasury;
        else if (intoTreasury < 0) w.WorldCounters[OutKey] = w.Counter(OutKey) - intoTreasury;
    }

    /// <summary>Called as the head ends the year, after what they did in it: where the purse stands, and what it is foretold to take in.</summary>
    public static void MarkActed(World w, ContentDatabase content, Economy? economy, YearAhead? year = null)
    {
        var p = w.Protagonist; if (p is not { Alive: true } || w.House(p.HouseId) == null) return;
        var ahead = Ahead(w, p, content, economy, year);
        w.WorldCounters[ActedKey] = p.Purse; w.WorldCounters[ForetoldKey] = ahead.Sum(l => l.By); w.WorldCounters[ActedAtKey] = w.Turn;
        TurnStages.ForetellPurse(w, ahead);   // and part by part, so the turn besides of the purse opens into lines as the treasury's does
    }

    /// <summary>Called as the year opens: the year just ended is kept as last year's, if one head held the purse through it and the year
    /// was ended in this game; and the new year opens where the purse stands.</summary>
    public static void Mark(World w)
    {
        var p = w.Protagonist;
        bool kept = p != null && w.WorldCounters.ContainsKey(OpenKey) && w.Counter(ActedAtKey) == w.Turn - 1 && w.Counter(GenKey) == w.Counter("generation");
        w.WorldCounters[LastKeptKey] = kept ? 1 : 0;
        foreach (var k in new[] { OpenKey, ActedKey, ForetoldKey, InKey, OutKey }) w.WorldCounters[LastKey(k)] = kept ? w.Counter(k) : 0;
        w.WorldCounters[LastCloseKey] = kept ? p!.Purse : 0;
        w.WorldCounters[OpenKey] = p?.Purse ?? 0; w.WorldCounters[GenKey] = w.Counter("generation"); w.WorldCounters[InKey] = 0; w.WorldCounters[OutKey] = 0;
    }

    /// <summary>What the purse held as this year opened (the close of last year's accounts, when one head held it through).</summary>
    public static long OpenedAt(World w) => w.Counter(OpenKey);

    /// <summary>The purse's year just ended, or null when it was not kept (the first year, a new head, an older save).</summary>
    public static Year? Accounts(World w)
    {
        if (w.Counter(LastKeptKey) != 1) return null;
        long open = w.Counter(LastKey(OpenKey)), close = w.Counter(LastCloseKey), acted = w.Counter(LastKey(ActedKey)), foretold = w.Counter(LastKey(ForetoldKey));
        return new Year(open, close, acted - open, foretold, close - acted - foretold, w.Counter(LastKey(InKey)), w.Counter(LastKey(OutKey)));
    }

    /// <summary>The purse's year just ended, in a sentence whose parts add up to the change.</summary>
    public static string Says(Year y, string when = "Last year")
    {
        string moved = y.IntoTreasury == 0 && y.FromTreasury == 0 ? ""
            : $" Between the purse and the treasury: {(y.IntoTreasury > 0 ? Money.Show(y.IntoTreasury) + " put into the treasury" : "")}{(y.IntoTreasury > 0 && y.FromTreasury > 0 ? ", " : "")}{(y.FromTreasury > 0 ? Money.Show(y.FromTreasury) + " taken from it" : "")}.";
        return $"{when} your purse went from {Money.Show(y.Open)} to {Money.Show(y.Close)}: your own acts {Money.Signed(y.Acts)}, as foretold {Money.Signed(y.AsForetold)}, the turn besides {Money.Signed(y.Besides)}.{moved}";
    }

    /// <summary>The purse's turn besides last year, line by line, in the books' hundreds: what was named (an inheritance, a debt repaid to
    /// you, a gift), and each part of the turn's change less what the purse was foretold of it. They add up to <see cref="Year.Besides"/>.</summary>
    public static IReadOnlyList<YearInBrief.AccountLine> Besides(World w, Year y) => TurnStages.PurseBesides(w, y.Besides);
}
