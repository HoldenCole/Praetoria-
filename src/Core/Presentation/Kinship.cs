using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// A word for how someone stands to the head: "your brother", "your niece", "married in" (docs/PLAYTHROUGH.md, the family: rows
/// and profiles did not say whose child each was, and a niece was taken for a daughter). Read only.
/// </summary>
public static class Kinship
{
    private static bool F(Character c) => c.Sex == "female";
    private static IEnumerable<string> Parents(Character c) => new[] { c.MotherId, c.FatherId }.Where(x => x.Length > 0);
    private static bool ChildOf(Character child, Character parent) => child.MotherId == parent.Id || child.FatherId == parent.Id;
    private static bool Siblings(Character a, Character b) => a.Id != b.Id && Parents(a).Intersect(Parents(b)).Any();

    /// <summary>How <paramref name="other"/> stands to <paramref name="me"/>, or "" when nothing ties them by blood or marriage.</summary>
    public static string Of(World w, Character me, Character other)
    {
        if (me.Id == other.Id) return "you";
        if (w.MarriageOf(me.Id) is { } m && m.Has(other.Id)) return F(other) ? "your wife" : "your husband";
        if (ChildOf(other, me)) return F(other) ? "your daughter" : "your son";
        if (ChildOf(me, other)) return F(other) ? "your mother" : "your father";
        if (Siblings(me, other)) return F(other) ? "your sister" : "your brother";
        var theirParents = Parents(other).Select(w.Char).Where(p => p != null).Select(p => p!).ToList(); var myParents = Parents(me).Select(w.Char).Where(p => p != null).Select(p => p!).ToList();
        if (theirParents.Any(p => ChildOf(p, me))) return F(other) ? "your granddaughter" : "your grandson";
        if (myParents.Any(p => ChildOf(p, other))) return F(other) ? "your grandmother" : "your grandfather";
        if (theirParents.Any(p => Siblings(p, me))) return F(other) ? "your niece" : "your nephew";
        if (myParents.Any(p => Siblings(p, other))) return F(other) ? "your aunt" : "your uncle";
        if (theirParents.Any(tp => myParents.Any(mp => Siblings(tp, mp)))) return "your cousin";
        // the start's own words, where the record has no parents to go by: "Aurel Castellan's younger brother" is the Lion's younger brother,
        // and his son's uncle (the Old Lion playthrough, 2026-12-16: the plate said "your kin" of the brother the report called "your younger brother")
        if (StartSays(w, me, other) is { } said) return "your " + said;
        // by marriage: the spouse of a child or a sibling, and a spouse's kin
        if (w.MarriageOf(other.Id) is { } om && w.Char(om.A == other.Id ? om.B : om.A) is { } theirSpouse)
        {
            if (ChildOf(theirSpouse, me)) return F(other) ? "your son's wife" : "your daughter's husband";
            if (Siblings(theirSpouse, me)) return F(other) ? "your brother's wife" : "your sister's husband";
        }
        // a widow of a child or a sibling is still theirs: the marriage ends with the death, the bond is remembered
        if (w.MarriageOf(other.Id) == null && other.Flags.Contains(Systems.CourtshipSystem.WidowedChar)
            && w.ConnectionsOf(other.Id).Where(r => r.Bond == BondType.Marriage).Select(r => w.Char(r.ToId)).FirstOrDefault(s => s is { Alive: false }) is { } late)
        {
            if (ChildOf(late, me)) return F(other) ? "your son's widow" : "your daughter's widower";
            if (Siblings(late, me)) return F(other) ? "your brother's widow" : "your sister's widower";
        }
        if (w.MarriageOf(me.Id) is { } mm && w.Char(mm.A == me.Id ? mm.B : mm.A) is { } mine)
        {
            if (ChildOf(other, mine)) return F(other) ? "your stepdaughter" : "your stepson";
            if (ChildOf(mine, other)) return F(other) ? "your spouse's mother" : "your spouse's father";
            if (Siblings(mine, other)) return F(other) ? "your spouse's sister" : "your spouse's brother";
        }
        if (other.AdoptedById == me.Id) return "adopted by you";
        // the family by adoption: the one who gave you their name, and a sister or brother taken in by a parent of yours, or born to the one
        // who took you in (the family player: the adopted girl was "kinswoman by marriage" to her own sister)
        if (me.AdoptedById.Length > 0 && me.AdoptedById == other.Id) return F(other) ? "your adoptive mother" : "your adoptive father";
        if (other.AdoptedById.Length > 0 && (Parents(me).Contains(other.AdoptedById) || other.AdoptedById == me.AdoptedById)
            || me.AdoptedById.Length > 0 && Parents(other).Contains(me.AdoptedById))
            return F(other) ? "your sister by adoption" : "your brother by adoption";
        if (other.HouseId == me.HouseId && other.Flags.Contains(Systems.DynastySystem.SwornInChar)) return "sworn to the house";   // dynast W3
        if (other.HouseId != me.HouseId || other.BornHouseId.Length == 0 || other.BornHouseId == other.HouseId) return "";
        // one taken into the household is of it, not married into it (docs/QOL_PLAYTEST.md, B8)
        if (Systems.HouseholdSystem.IsFound(other) && (other.Flags.Contains(Systems.HouseholdSystem.FoundChar) || Systems.HouseholdSystem.KindOf(other).Length > 0) && !MarriedIn(w, me, other))
            return Systems.HouseholdSystem.KindOf(other) switch
            {
                Systems.HouseholdSystem.Ward => other.MentorId == me.Id ? "your ward" : "a ward of the house",
                Systems.HouseholdSystem.Protege => other.MentorId == me.Id ? "your protégé" : "a protégé of the house",
                Systems.HouseholdSystem.Companion => "a companion of the household",
                _ => "one of your household",
            };
        return "married into the house";
    }

    /// <summary>Whether someone of the house came to it by a marriage to one of its people.</summary>
    private static bool MarriedIn(World w, Character me, Character other) =>
        w.MarriageOf(other.Id) is { } m && w.Char(m.Other(other.Id)) is { } spouse && spouse.HouseId == me.HouseId;

    /// <summary>"Kinsman (parentage unrecorded)": someone of your house or blood with no nearer word, whose parents the record does not know
    /// (docs/QOL_PLAYTEST.md, item 25). With parents known, "kinsman" or "kinswoman" alone.</summary>
    public static string Kin(Character other) =>
        (F(other) ? "Kinswoman" : "Kinsman") + (other.FatherId.Length == 0 && other.MotherId.Length == 0 ? " (parentage unrecorded)" : "");

    /// <summary><see cref="Kin"/>, with the start's words for whose child they are where it wrote them (the persona playtest, B-17):
    /// "Kinsman (Aurel Castellan's younger brother)" in place of "parentage unrecorded".</summary>
    public static string Kin(World w, Character other) =>
        other.FatherId.Length == 0 && other.MotherId.Length == 0 && w.Parentage.TryGetValue(other.Id, out var words) && words.Length > 0
            ? (F(other) ? "Kinswoman" : "Kinsman") + " (" + words + ")" : Kin(other);

    /// <summary><see cref="Of"/>, and for one of <paramref name="me"/>'s own house with no nearer word, <see cref="Kin"/> in lower case
    /// ("kinsman (parentage unrecorded)"), so a row of the house never says only "kin" or "of the house". "" for someone of another house
    /// who is no kin.</summary>
    public static string OfOrKin(World w, Character me, Character other) =>
        Of(w, me, other) is { Length: > 0 } word && word != "sworn to the house" ? word : other.HouseId == me.HouseId ? LowerFirst(Kin(w, other)) : "";   // the sworn say whose child they are
    private static string LowerFirst(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    /// <summary>How <paramref name="other"/> stands to the player, as words a sentence can carry where the name would stand ({role.rel} in
    /// prose): "your son and heir", "your daughter's husband", "your cousin". Someone of the player's house or blood with no nearer word is
    /// "your kinsman" or "your kinswoman"; someone who is no kin at all is named, so the sentence still says who.</summary>
    public static string Said(World w, Character other)
    {
        var me = w.Protagonist;
        if (me == null) return other.Name;
        if (me.Id == other.Id) return "you";
        string word = Of(w, me, other);
        if (word == "adopted by you") word = F(other) ? "your adopted daughter" : "your adopted son";
        else if (word == "married into the house") word = F(other) ? "your kinswoman by marriage" : "your kinsman by marriage";
        else if (word == "sworn to the house") word = F(other) ? "your sworn woman" : "your sworn man";
        else if (word.Length == 0)
        {
            bool blood = w.GetRelationship(me.Id, other.Id)?.Bond == BondType.Blood || w.GetRelationship(other.Id, me.Id)?.Bond == BondType.Blood;
            if (other.HouseId != me.HouseId && !blood) return other.Name;
            word = StartSays(w, me, other) is { } rel ? "your " + rel : F(other) ? "your kinswoman" : "your kinsman";
        }
        return Systems.DynastySystem.FindHeir(w, me)?.Id == other.Id ? word + " and heir" : word;
    }

    /// <summary>The start's own word for how someone with no recorded parents stands to <paramref name="me"/>, where it names them: "cousin" from
    /// "Lucia Serval's cousin, son of the late count's brother" (the persona playtest, round 2, M-07: "Your cousin Castor Serval"); and
    /// "uncle" or "aunt" where it names a parent of <paramref name="me"/>'s brother or sister. Null otherwise.</summary>
    internal static string? StartSays(World w, Character me, Character other)
    {
        if (other.FatherId.Length > 0 || other.MotherId.Length > 0 || !w.Parentage.TryGetValue(other.Id, out var words)) return null;
        const string Late = "the late "; if (words.StartsWith(Late, StringComparison.Ordinal)) words = words[Late.Length..];
        string? Rel(string name)
        {
            if (!words.StartsWith(name + "'s ", StringComparison.Ordinal)) return null;
            string rel = words[(name.Length + 3)..].Split(',')[0].Trim();
            return rel.Length > 0 && rel.Split(' ').Length <= 3 ? rel : null;
        }
        if (Rel(me.Name) is { } mine) return mine;
        // the brother or sister of a parent of yours is your uncle or aunt
        foreach (var parent in Parents(me).Select(w.Char))
            if (parent != null && Rel(parent.Name) is { } theirs)
                return theirs.EndsWith("brother", StringComparison.Ordinal) ? "uncle" : theirs.EndsWith("sister", StringComparison.Ordinal) ? "aunt" : null;
        return null;
    }

    /// <summary>"child of X and Y", from whoever of the two is known.</summary>
    public static string ChildOfSays(World w, Character c)
    {
        var names = new[] { c.FatherId, c.MotherId }.Select(w.Char).Where(p => p != null).Select(p => p!.Name).ToList();
        if (names.Count == 0) return c.FatherId.Length == 0 && c.MotherId.Length == 0 && w.Parentage.TryGetValue(c.Id, out var words) ? words : "";   // the start's words (B-17)
        return (F(c) ? "daughter of " : "son of ") + string.Join(" and ", names);
    }
}
