using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// Whose a chip is and what it went from and to, where the figure alone does not say (persona playtest round 1, H-22: "'+4 regard −3
/// regard'. Whose?", "'+1 tactics' with no name; it was mine (0 to 1)", "'Step up' with no explanation"). The word beside a chip says a
/// skill's step ("tactics, 0 to 1") and a step in the service ("to Governor"); a face chip carries the person's name before its figure;
/// and many people of one house moved alike stand in one chip ("−2 regard each, 4 of House Rourke") whose tooltip names them. Read only.
/// </summary>
public static class ChipLines
{
    /// <summary>The kind a group of regard chips takes: "regard:kin:{house id}:{how many}".</summary>
    public const string KinPrefix = "regard:kin:";
    /// <summary>What a capped figure's words end with (<see cref="ChoiceStakes.Capped"/>).</summary>
    private static readonly string[] CapNotes = { ", all you have", ", to the most", ", none to take", ", at the most already" };

    /// <summary>The word beside a chip's figure: <see cref="FigureWords.Of(StakeItem)"/>, with a skill's before and after, the rank a
    /// step reaches, and how many of which house a group is.</summary>
    public static string Beside(World? w, StakeItem it)
    {
        if (it.Kind.StartsWith(KinPrefix, StringComparison.Ordinal) && Kin(it) is var (houseId, count))
            return $"regard each, {count} of {w?.House(houseId)?.Name ?? "one house"}";
        string word = FigureWords.Of(it);
        bool moved = it.Before.Length > 0 && it.After.Length > 0 && it.Before != it.After;
        if (it.Kind.StartsWith("skill:", StringComparison.Ordinal) && moved) return $"{word}, {it.Before} to {it.After}";
        if (it.Kind == "career" && moved) return "to " + it.After;
        // what one person thinks of another: "−6 regard of Tarquin Serval" (the persona playtest, round 2, M-19)
        if (it.Kind.StartsWith(ChoiceStakes.RegardOf, StringComparison.Ordinal) && word.Length > 0) return $"{word} of {w?.Char(it.Kind[ChoiceStakes.RegardOf.Length..])?.Name ?? "another"}";
        // a figure held at its floor or its top says so beside it: "−7 strain, all you have" (the persona playtest, round 2, M-13)
        foreach (var note in CapNotes) if (it.Words.EndsWith(note, StringComparison.Ordinal)) return word + note;
        return word;
    }

    /// <summary>A chip that would change nothing: its figure is a number and the number is nought ("Rowena Thalen 0 regard", someone already
    /// at +100). It is not drawn as a chip (the persona loop, round 2, N-16); the choice's words still say "so nothing more". A chip whose
    /// figure is a word ("Step up", "War") is never nothing.</summary>
    public static bool Nothing(StakeItem it)
    {
        string f = it.Figure.Trim().TrimStart('+', '−', '-');
        return f.Length > 0 && f.All(ch => ch == '0' || ch == ',' || ch == '.');
    }

    /// <summary>The chips as they are drawn: those that change nothing left out, then many of one house folded (<see cref="Grouped"/>).</summary>
    public static List<StakeItem> Shown(World? w, IReadOnlyList<StakeItem> items) => Grouped(w, items.Where(i => !Nothing(i)).ToList());

    /// <summary>What one person makes of an answer, in a chapter of a written story: only that they will remember it.</summary>
    public const string Remembered = "remembered";
    /// <summary>What an answer shows before it is given where Options hides the rest ("What an answer will do"): what it takes from the stores,
    /// a war it begins, and a death.</summary>
    public static IReadOnlyList<StakeItem> Costs(IReadOnlyList<StakeItem> items) => items.Where(i => i.Kind.StartsWith("resource:", StringComparison.Ordinal) && i.Amount < 0 || i.Kind is "war" or "death").ToList();
    /// <summary>The chips of a chapter's answers: money, strain and law are said as ever, but not what the people in the room will think of
    /// you for it, which is what the chapter asks (the price trend, 2026-12-24: "telling the truth is +25 regard, always the obvious best. The
    /// numbers defuse the danger"). What came of the answer shows the figures once it is given.</summary>
    public static IReadOnlyList<StakeItem> Untold(World? w, IReadOnlyList<StakeItem> items) => items.Select(i =>
        i.Kind != "regard" || i.PersonId.Length == 0 || Nothing(i) ? i
        : i with { Kind = Remembered, Figure = "will remember", Words = $"{w?.Char(i.PersonId)?.Name ?? "They"} will remember it. How, you will find out.", Good = true, Before = "", After = "" }).ToList();

    /// <summary>The overflow chip's words for the chips it stands for: "3 more", never "+3", which reads as three of something.</summary>
    public static string More(int count) => count + " more";

    /// <summary>The house and the number a group chip stands for, or null for any other chip.</summary>
    public static (string houseId, int count)? Kin(StakeItem it)
    {
        if (!it.Kind.StartsWith(KinPrefix, StringComparison.Ordinal)) return null;
        string rest = it.Kind[KinPrefix.Length..]; int cut = rest.LastIndexOf(':');
        return cut > 0 && int.TryParse(rest[(cut + 1)..], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) ? (rest[..cut], n) : null;
    }

    /// <summary>The chips with the regard of many people of one house, moved by the same figure, as one chip: three or more of a house
    /// moved alike become "−2 regard each, 4 of House Rourke", in the place of the first of them, whose tooltip names them all. The head
    /// of a house moved by another figure keeps a chip of their own. Other chips are as they were, in their order.</summary>
    public static List<StakeItem> Grouped(World? w, IReadOnlyList<StakeItem> items, int least = 3)
    {
        if (w == null || items.Count < least) return items.ToList();
        var groups = items.Where(i => i.Kind == "regard" && i.PersonId.Length > 0 && w.Char(i.PersonId) is not null)
            .GroupBy(i => (house: w.Char(i.PersonId)!.HouseId, i.Amount)).Where(g => g.Count() >= least).ToDictionary(g => g.First(), g => g.ToList());
        if (groups.Count == 0) return items.ToList();
        var folded = groups.Values.SelectMany(g => g).ToHashSet();
        var list = new List<StakeItem>();
        foreach (var it in items)
        {
            if (groups.TryGetValue(it, out var g))
            {
                string house = w.Char(it.PersonId)!.HouseId; string houseName = w.House(house)?.Name ?? "one house";
                string names = string.Join(", ", g.Select(x => w.Char(x.PersonId)!.Name));
                list.Add(new StakeItem(KinPrefix + house + ":" + g.Count, it.Icon, it.Amount, it.Figure,
                    $"{g.Count} of {houseName} think {(it.Amount > 0 ? "better" : "worse")} of you, {it.Figure} each: {names}", it.Good));
            }
            else if (!folded.Contains(it)) list.Add(it);
        }
        return list;
    }
}
