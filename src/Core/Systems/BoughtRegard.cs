using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The regard clout buys of a person (docs/WEALTH.md, "What clout buys"; the persona playtest, round 3, the Imperial Court: "6 clout for
/// +20 regard, once a year, stacking, and the breakdown files it as 'Earlier, not recorded +40'. Twelve clout bought three rungs of the
/// court ladder").
/// <para>It is noted under its own cause, <see cref="RegardBook.Bought"/>, with the year and the price, so the breakdown names it. It does
/// not stack: what clout has bought of one person, of one kind, stands at most at the figure bought (a favour 20, a governor 25, a
/// praetor 20). Bought again, it is topped back up to that figure and no further, and it cannot be bought while it stands whole. It fades
/// evenly over <see cref="FadeYears"/> years from the year it was last bought: a favour of 20 is 16 a year on, and gone in five.</para>
/// What each purchase still holds is kept in world counters, so exactly that is taken away as it fades. RNG-free.
/// </summary>
public static class BoughtRegard
{
    public const int FadeYears = 5;
    private const string Prefix = "clout_bought:", YearPrefix = "clout_bought_year:";
    private static string Key(string kind, string fromId, string toId) => Prefix + kind + ":" + fromId + ">" + toId;
    private static string YearKey(string kind, string fromId, string toId) => YearPrefix + kind + ":" + fromId + ">" + toId;

    /// <summary>What a purchase of this kind is worth, whole.</summary>
    public static int Figure(string kind) => kind switch
    {
        Commands.SpendCloutCommand.Favour => Commands.SpendCloutCommand.FavourRegard,
        Commands.SpendCloutCommand.Governor => Commands.SpendCloutCommand.GovernorRegard,
        Commands.SpendCloutCommand.Court => Commands.SpendCloutCommand.CourtRegard,
        _ => 0
    };

    /// <summary>What it fades by in a year, about: a fifth of the figure.</summary>
    public static int Step(string kind) => Math.Max(1, Figure(kind) / FadeYears);

    /// <summary>What clout has bought of <paramref name="fromId"/>'s regard for <paramref name="toId"/>, of this kind, and still stands.</summary>
    public static int Held(World w, string kind, string fromId, string toId) => w.Counter(Key(kind, fromId, toId));

    /// <summary>The year it was last bought, or 0.</summary>
    public static int Bought(World w, string kind, string fromId, string toId) => w.Counter(YearKey(kind, fromId, toId));

    /// <summary>What buying it again would add now: the figure, less what still stands of the last.</summary>
    public static int Adds(World w, string kind, string fromId, string toId) => Math.Max(0, Figure(kind) - Held(w, kind, fromId, toId));

    /// <summary>The year what stands of it is gone.</summary>
    public static int GoneIn(World w, string kind, string fromId, string toId) => Bought(w, kind, fromId, toId) + FadeYears;

    /// <summary>Buy it: the regard is topped up to the figure, noted with the deed. Returns what it moved.</summary>
    public static int Buy(World w, string kind, string fromId, string toId, string deed)
    {
        int held = Held(w, kind, fromId, toId), by = Adds(w, kind, fromId, toId);
        int moved = RegardBook.Move(w, fromId, toId, by, RegardBook.Bought, kind, deed);
        w.WorldCounters[Key(kind, fromId, toId)] = held + moved; w.WorldCounters[YearKey(kind, fromId, toId)] = w.Turn;
        return moved;
    }

    /// <summary>The year's turn: each purchase fades to what its years leave of it; one gone, or whose people have died, is let go.</summary>
    public static void Tick(World w)
    {
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(Prefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            string rest = key[Prefix.Length..]; int colon = rest.IndexOf(':'); if (colon < 0) { w.WorldCounters.Remove(key); continue; }
            string kind = rest[..colon]; var ids = rest[(colon + 1)..].Split('>');
            string yearKey = YearPrefix + rest;
            if (ids.Length != 2 || w.Char(ids[0]) is not { Alive: true } || w.Char(ids[1]) is not { Alive: true }) { w.WorldCounters.Remove(key); w.WorldCounters.Remove(yearKey); continue; }
            int held = w.Counter(key), years = w.Turn - w.Counter(yearKey);
            int now = Math.Min(held, Figure(kind) * Math.Max(0, FadeYears - years) / FadeYears), gone = held - now;
            if (gone > 0) { RegardBook.Move(w, ids[0], ids[1], -gone, RegardBook.Bought, kind); held = now; w.WorldCounters[key] = held; }
            if (held <= 0) { w.WorldCounters.Remove(key); w.WorldCounters.Remove(yearKey); }
        }
    }

    /// <summary>How it fades, for the breakdown: "fades by 4 a year, gone in year 12".</summary>
    public static string Lasts(World w, string kind, string fromId, string toId) =>
        Held(w, kind, fromId, toId) > 0 ? $"fades by {Step(kind)} a year, gone in year {GoneIn(w, kind, fromId, toId)}" : "";
}
