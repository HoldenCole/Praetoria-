using Praetoria.Core.State;

namespace Praetoria.Core.Creation;

/// <summary>
/// Who keeps the house while its head is a cadet (the persona loop, round 3, family: "a cadet with no father, mother or kin on the tree:
/// give the start a reason in its text that matches the tree"). The two Academy starts say it themselves (the old steward of Tessaly, the
/// steward of Lesser Marrow); a cadet of the player's own making, with no living parent of the house, is given the same in a paragraph of
/// how they came: the parents named where the tree has them, the house's old steward who signed what a child could not, or one of the
/// Academy's places for the heirs of houses with nobody left to pay. The person's words for where they come from are set as well, so the
/// tree says "the last of House Vey, orphaned young" where it has no parents to name. The steward is never named or given a sex.
/// </summary>
public static class CadetKin
{
    /// <summary>The paragraph for a cadet of sixteen with no living parent of the house, or "" where a parent of the house is living.</summary>
    public static string Says(World w, Character p, House house)
    {
        var father = p.FatherId.Length > 0 ? w.Char(p.FatherId) : null; var mother = p.MotherId.Length > 0 ? w.Char(p.MotherId) : null;
        if (father?.Alive == true || mother?.Alive == true) return "";
        string name = Systems.CourtshipSystem.HouseSaid(house);
        if (father != null && mother != null)
            return $"Your father, {father.Name}, and your mother, {mother.Name}, are both dead, and {name} has been yours since you were a child. "
                + "The house's old steward has kept it for you since, signed what a child could not, and found the Academy's fees. The keys are yours the day you pass out.";
        return Hash(p.Id + ":" + house.Id) % 2 == 0
            ? $"Your parents died when you were small, and you hardly remember them. {name} has been kept for you since by the house's old steward, who signed what a child could not and found the Academy's fees. The keys are yours the day you pass out."
            : $"Your parents died when you were small, and left {name} more name than money. The Academy keeps a few places for the heirs of houses with nobody left to pay, and you hold one of them. The house's old steward keeps {name} until you pass out, and writes once a term.";
    }

    /// <summary>Give a cadet of the player's own making the paragraph, after the background's own words, and the words for where they come
    /// from where the tree has no parents to name.</summary>
    public static void Give(World w, Character p, House house)
    {
        if (w.Academy is not { Active: true } || Says(w, p, house) is not { Length: > 0 } said) return;
        w.Came = w.Came.Length > 0 && w.CameOf == p.Id ? w.Came + "\n\n" + said : said; w.CameOf = p.Id;
        if (p.FatherId.Length == 0 && p.MotherId.Length == 0 && !w.Parentage.ContainsKey(p.Id)) w.Parentage[p.Id] = $"the last of {Systems.CourtshipSystem.HouseSaid(house)}, orphaned young";
    }

    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
}
