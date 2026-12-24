using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// Every line of the turn besides by its cause (the persona loop, round 2, J-01 and J-02). A part of the turn the top bar foretells is a
/// difference between what was foretold and what was booked, and is said as one: "The fleets cost less than foretold +25", never "The
/// fleets' keep +25", which reads as income. Each such line opens into what is in it, one line for each thing that came out otherwise,
/// with how much and why: "The Skimmer Fleet brought 420 less than foretold: the Senate's embargo began", "The charter of the Varga
/// warehouse, to House Varga, cost 100 more than foretold: it was enlarged to level 2", "The Rare-Earth Refinery stalled, 3 materials
/// short: its share was not paid". The system that books a thing names it as it books it (<see cref="Otherwise"/>); the lines of a part add
/// up to it, and where they do not, what is left is said as unnamed, which the soak forbids above <see cref="Loose"/> credits.
/// </summary>
public static partial class TurnStages
{
    private const string Item_ = "item";
    /// <summary>The most a part of the turn may hold that no line names, in single credits: the soak's limit (R2LedgerJTests).</summary>
    public const long Loose = 50;
    /// <summary>How what is left of a part beside its named lines is said: it should never come to more than <see cref="Loose"/>.</summary>
    public const string UnnamedSays = "Besides these, unnamed";

    /// <summary>A thing in a part of the year's turn that came out otherwise than foretold, said with why, by how much it moved the
    /// treasury against the forecast (single credits): "The Rare-Earth Refinery stalled, 3 materials short: its share was not paid", +1,600.
    /// Kept only for the player's house and only while the year's turn is watched. Several told under the same words are added up.</summary>
    public static void Otherwise(World w, House? house, string part, string what, long credits)
    {
        if (credits == 0 || house == null || _on is not { } on || !ReferenceEquals(on.W, w) || on.HouseId != house.Id) return;
        Keep(w, Item_, part, Cap(what), credits);
    }

    /// <summary>What moved the treasury since <paramref name="before"/> (its total then, in single credits), named: for a step that moves it
    /// several ways at once (a purchase on the Exchange, a share with goods beside it).</summary>
    public static void NoteSince(World w, House? house, string what, long before)
    {
        if (house == null) return;
        NoteExact(w, house, what, house.Treasury.Total - before);
    }

    /// <summary>The lines of a part, from what its systems named as they booked it, the largest first; what they leave of the part's
    /// difference is the last line, unnamed. Empty when nothing was named and the part is small enough to say all by itself.</summary>
    private static IReadOnlyList<YearInBrief.AccountLine> PartsOf(IReadOnlyList<BookEntry> items, string part, long by)
    {
        var lines = items.Where(b => b.Part == part).OrderByDescending(b => Math.Abs(b.By)).ThenBy(b => b.What, StringComparer.Ordinal)
            .Select(b => new YearInBrief.AccountLine(b.What, b.By, "")).ToList();
        if (lines.Count == 0) return lines;
        long left = by - lines.Sum(l => l.By);
        if (left != 0) lines.Add(new YearInBrief.AccountLine(UnnamedSays, left, "What the systems of this part moved and did not name."));
        return lines;
    }

    /// <summary>A part the top bar foretold, as the difference it is, its sign said in words (J-02): above nought the year came out better
    /// than foretold, below it worse. "The fleets cost less than foretold", "The standing ledger brought less than foretold".</summary>
    public static string DiffSays(string key, long by)
    {
        bool better = by > 0;
        return key switch
        {
            "income" => better ? "The standing ledger brought more than foretold" : "The standing ledger brought less than foretold",
            "upkeep" => better ? "The fleets cost less than foretold" : "The fleets cost more than foretold",
            "orders" => better ? "Your standing orders came out better than foretold" : "Your standing orders came out worse than foretold",
            "sites" => better ? "The building sites took less than foretold" : "The building sites took more than foretold",
            "keep" => better ? "The household's keep, stipends and wages came to less than foretold" : "The household's keep, stipends and wages came to more than foretold",
            "tutors" => better ? "The tutors cost less than foretold" : "The tutors cost more than foretold",
            "allowances" => better ? "The allowances and your seat cost less than foretold" : "The allowances and your seat cost more than foretold",
            "holders" => better ? "Less of a relative's venture was paid over to them than foretold" : "More of a relative's venture was paid over to them than foretold",
            "stakes" => better ? "The founders' stakes came to less than foretold" : "The founders' stakes came to more than foretold",
            StewardPart => better ? "Your steward's works took less than foretold" : "Your steward's works took more than foretold",
            _ => Parts.FirstOrDefault(p => p.key == key).says ?? RestSays,
        };
    }

    /// <summary>Whether a line of the turn besides is one a part could not name: the part's own difference with nothing in it, or the
    /// unnamed rest of one, above <see cref="Loose"/> credits. The soak's test of "every credit named" (R2LedgerJTests).</summary>
    public static IEnumerable<(string What, long By)> Unnamed(IEnumerable<YearInBrief.AccountLine> besides)
    {
        foreach (var l in besides)
        {
            if (l.Parts.Count > 0) { foreach (var p in l.Parts.Where(p => p.What == UnnamedSays && Math.Abs(p.By) > Loose)) yield return ($"{l.What}: {p.What}", p.By); continue; }
            bool catchAll = l.What == RestSays || Parts.Any(p => l.What == p.says || l.What == p.says + ", besides the lines named") || Parts.Take(Foretold).Any(p => p.key != "holders" && l.What == DiffSays(p.key, l.By))   /* what a relative's venture was paid says whose and why in its own words */;
            if (catchAll && Math.Abs(l.By) > Loose) yield return (l.What, l.By);
        }
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
