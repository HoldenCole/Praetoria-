using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The start explained (the persona loop's E-10: "I started with 4,800 credits; the house page said 3,000 in hand and Merchant Scion
/// +1,000. The other 800 is not explained anywhere"). What the treasury held as the house was made, each thing the start gave it
/// besides (the background, a full treasury chosen as the game was begun), and what the turn that opened year I brought: the ledger
/// that turn booked, line by line, and the rest of that turn. The parts add up to the treasury as year I opened, to the credit.
/// RNG-free: it only reads the treasury and the ledger as they are booked.
/// </summary>
public static class TheStart
{
    /// <summary>The treasury before the turn that opened year I, and what that turn moved it by, in single credits.</summary>
    public const string OpenKey = "start_coin", TurnKey = "start_turn_coin";
    /// <summary>The book's account the start's lines are kept under (year 0's, so the first year's book does not read them).</summary>
    public const string Account = "start";
    /// <summary>The parts of the start: what was given as the house was made, and what the first turn's ledger booked.</summary>
    public const string GivenPart = "given", LedgerPart = "ledger";

    /// <summary>Something the start gave the treasury as the house was made, by name: "Merchant Scion, your background".</summary>
    public static void Gave(World w, string what, long credits)
    {
        if (w.Turn != 0 || credits == 0 || w.WorldCounters.ContainsKey(OpenKey)) return;
        Add(w, GivenPart, what, credits);
    }

    /// <summary>Called as the first year is about to open, before its turn: the treasury as the start left it.</summary>
    public static void Open(World w)
    {
        if (w.Turn != 0 || w.WorldCounters.ContainsKey(OpenKey) || House(w) is not { } house) return;
        w.WorldCounters[OpenKey] = Clamp(house.Treasury.Total);
        if (w.Protagonist is { } first) w.WorldCounters.TryAdd(Epilogue.FirstRankKey, first.CareerRank);   // the rank the saga opened on (round 2, B-22)
    }

    /// <summary>The first turn's ledger as the economy books it for the player's house, line by line in single credits.</summary>
    public static void Booked(World w, string houseId, Ledger ledger)
    {
        if (w.Turn != 1 || w.Protagonist?.HouseId != houseId || !w.WorldCounters.ContainsKey(OpenKey) || w.WorldCounters.ContainsKey(TurnKey)) return;
        foreach (var line in ledger.Lines) { long by = (long)line.Delta.Credits * Money.PerUnit + line.Delta.Coin; if (by != 0) Add(w, LedgerPart, line.Source, by); }
    }

    /// <summary>Called once the turn that opened year I is done: what it moved the treasury by, all told.</summary>
    public static void Opened(World w)
    {
        if (w.Turn != 1 || !w.WorldCounters.ContainsKey(OpenKey) || w.WorldCounters.ContainsKey(TurnKey) || House(w) is not { } house) return;
        w.WorldCounters[TurnKey] = Clamp(house.Treasury.Total - w.Counter(OpenKey));
    }

    /// <summary>One named sum of the start.</summary>
    public sealed record Line(string What, long By);
    /// <summary>The start as the house page tells it in year I: what the house was made with, what the start gave besides, the
    /// treasury before the first turn, what that turn's ledger booked line by line and the rest of it, and the treasury as year I
    /// opened. Made + the given lines = Before; Before + the ledger lines + Rest = Opened.</summary>
    public sealed record Story(long Made, IReadOnlyList<Line> Given, long Before, IReadOnlyList<Line> Ledger, long Rest, long Turn, long Opened)
    {
        /// <summary>The turn that opened year I, said: "+800 credits: Sorrow +100, the Varro Trading Company of Sorrow +200 and the rest +500".</summary>
        public string TurnSays => Money.SignedExact(Turn) + " credits" + (Ledger.Count == 0 && Rest == 0 ? "" : ": " + string.Join(", ", Ledger.Select(l => $"{l.What} {Money.SignedExact(l.By)}").Concat(Rest != 0 ? new[] { $"the rest of the turn {Money.SignedExact(Rest)}" } : Array.Empty<string>())));
    }

    /// <summary>The start's story, in the first year only (null after, or for a game begun before the start was kept).</summary>
    public static Story? Of(World w)
    {
        if (w.Turn != 1 || !w.WorldCounters.ContainsKey(OpenKey) || !w.WorldCounters.ContainsKey(TurnKey)) return null;
        var given = Lines(w, GivenPart); var ledger = Lines(w, LedgerPart);
        long before = w.Counter(OpenKey), turn = w.Counter(TurnKey);
        return new Story(before - given.Sum(l => l.By), given, before, ledger, turn - ledger.Sum(l => l.By), turn, before + turn);
    }

    private static List<Line> Lines(World w, string part) =>
        w.Book.Where(b => b.Turn == 0 && b.Account == Account && b.Part == part && b.By != 0).Select(b => new Line(b.What, b.By)).ToList();
    private static void Add(World w, string part, string what, long by)
    {
        var e = w.Book.FirstOrDefault(b => b.Turn == 0 && b.Account == Account && b.Part == part && b.What == what);
        if (e != null) e.By += by; else w.Book.Add(new BookEntry { Turn = 0, Account = Account, Part = part, What = what, By = by });
    }
    private static House? House(World w) => w.Protagonist is { } p ? w.House(p.HouseId) : null;
    private static int Clamp(long v) => (int)Math.Clamp(v, int.MinValue, int.MaxValue);
}
