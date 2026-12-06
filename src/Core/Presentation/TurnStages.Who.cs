using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The allowances and the keep of those taken in, person by person (round 2's merge, J-01's "every credit named"). The top bar foretells
/// them as sums, an allowance for each grown relative and a keep for each one taken in; as the year turns someone dies, comes of age,
/// marries out, takes up a post or goes home, and the sum booked is not the sum foretold. Whom each sum was foretold for is kept as the head
/// ends the year; the booking says whom it paid; and each one foretold and not paid, or paid and not foretold, is a line of the part, with
/// why: "The allowance of Alma Crane, not paid: she came of age into the service", "The keep of Tiberius Wren, not paid: he went home to
/// House Wren".
/// </summary>
public static partial class TurnStages
{
    private const string Who_ = "who", Settled_ = "settled";
    /// <summary>The two parts kept person by person.</summary>
    private static readonly string[] ByPerson = { "allowances", "keep" };

    /// <summary>Whom the top bar foretold an allowance or a keep for, as the head ends the year, in single credits (below nought: it goes out).</summary>
    private static void ForetellWho(World w, House house)
    {
        if (house.Id != w.Protagonist?.HouseId) return;
        var head = Systems.Economy.HeadOf(w, house); int give = Systems.WealthSystem.AllowanceOf(house.Allowance);
        if (head != null && give > 0) foreach (var c in Systems.WealthSystem.Members(w, house).Where(c => c.Id != head.Id)) Keep(w, Who_, "allowances", c.Id, -(long)give * Money.PerUnit);
        foreach (var c in Systems.HouseholdSystem.Found(w, house.Id)) Keep(w, Who_, "keep", c.Id, -(long)Systems.HouseholdSystem.KeepOf(c) * Money.PerUnit);
    }

    /// <summary>The booking of a person's allowance or keep, paid or not (what the treasury could not pay is said apart, by <see cref="Unpaid(World, string, long)"/>):
    /// kept only for the player's house and only while the year's turn is watched.</summary>
    public static void Settled(World w, House? house, string part, Character c, long credits)
    {
        if (credits == 0 || house == null || _on is not { } on || !ReferenceEquals(on.W, w) || on.HouseId != house.Id) return;
        Keep(w, Settled_, part, c.Id, credits);
    }

    /// <summary>As the year's turn ends: each one foretold and not paid, paid and not foretold, or paid otherwise than foretold, is a line of the
    /// part with why. The lines go where <see cref="Otherwise"/>'s go.</summary>
    private static void NameWho(World w)
    {
        if (_on is not { } on || !ReferenceEquals(on.W, w) || w.House(on.HouseId) is not { } house) return;
        int year = w.Counter(AtKey);
        foreach (var part in ByPerson)
        {
            var foretold = w.Book.Where(b => b.Turn == year && b.Account == Who_ && b.Part == part).ToDictionary(b => b.What, b => b.By, StringComparer.Ordinal);
            var settled = w.Book.Where(b => b.Turn == year && b.Account == Settled_ && b.Part == part).ToDictionary(b => b.What, b => b.By, StringComparer.Ordinal);
            foreach (var id in foretold.Keys.Union(settled.Keys).OrderBy(x => x, StringComparer.Ordinal))
            {
                long was = foretold.GetValueOrDefault(id), now = settled.GetValueOrDefault(id);
                if (was == now || w.Char(id) is not { } c) continue;
                string whose = part == "keep" ? $"The keep of {c.Name}" : $"The allowance of {c.Name}";
                string says = now == 0 ? $"{whose}, not paid: {Gone(w, house, c, part)}"
                    : was == 0 ? $"{whose}, not foretold: {Came(w, house, c, part)}"
                    : $"{whose} came to {(now < was ? "more" : "less")} than foretold: {(part == "keep" ? $"{Pronoun.He(c)} {Pronoun.Verb(c, "are", "is")} kept as one of standing now" : "the allowance was changed")}";
                Keep(w, Item_, part, says, now - was);
            }
        }
    }

    /// <summary>Why one foretold an allowance or a keep was not paid it.</summary>
    private static string Gone(World w, House house, Character c, string part)
    {
        if (!c.Alive) return $"{Pronoun.He(c)} died";
        if (c.HouseId != house.Id) return $"{Pronoun.He(c)} {(c.BornHouseId == c.HouseId ? "went home to" : "left for")} {w.House(c.HouseId)?.Name ?? "another house"}";
        if (c.Id == w.ProtagonistId) return $"{Pronoun.He(c)} heads the house now";
        if (part == "keep" && !Systems.HouseholdSystem.IsFound(c)) return $"{Pronoun.He(c)} {Pronoun.Verb(c, "were", "was")} adopted into the house";
        return $"{Pronoun.He(c)} {Pronoun.Verb(c, "are", "is")} not one the house pays now";
    }

    /// <summary>Why one paid an allowance or a keep was not foretold it.</summary>
    private static string Came(World w, House house, Character c, string part)
    {
        if (part == "keep") return $"{Pronoun.He(c)} {Pronoun.Verb(c, "were", "was")} taken in";
        if (c.Age == Systems.WealthSystem.Adult) return $"{Pronoun.He(c)} came of age";
        return $"{Pronoun.He(c)} joined the house";
    }
}
