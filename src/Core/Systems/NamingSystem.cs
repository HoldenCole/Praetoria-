using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The naming of a child of the head's (docs/LIFE.md, "A name for them"). A child came into the house with a name out of a list, and the
/// parent was never asked ("I wasn't asked to name either child": the price trend, 2026-12-24). The name the dice gave is what the nurse calls
/// them until the year turns; the head may keep it, take the one the other parent wants, take one from the house's own dead, or write another.
/// Whatever is chosen, the record is written again with it, so the year the child was born never names someone else.
/// </summary>
public static class NamingSystem
{
    /// <summary>A child of the head's born as the last year turned, and not named by them yet.</summary>
    public const string ToName = "to_be_named";
    /// <summary>The most letters a name of the player's own may have.</summary>
    public const int Longest = 16;
    /// <summary>How the other parent takes it when the name they wanted is given, and what a name out of the house's book is worth to it.</summary>
    public const int Pleased = 8, BookLegitimacy = 1;

    /// <summary>One of the names offered: the name, whose wish it is, and the words it is offered in.</summary>
    public sealed record Offer(string Id, string Given, string Says);

    public static Character? Waiting(World w) => w.Protagonist is { Alive: true } me
        ? w.Characters.Values.Where(c => c.Alive && c.HouseId == me.HouseId && c.Flags.Contains(ToName) && (c.MotherId == me.Id || c.FatherId == me.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() : null;
    public static string Given(Character c) { int sp = c.Name.IndexOf(' '); return sp < 0 ? c.Name : c.Name[..sp]; }
    /// <summary>The child's other parent, alive or not, or null where the record has none.</summary>
    public static Character? Other(World w, Character child) => w.Char(child.MotherId == w.ProtagonistId ? child.FatherId : child.MotherId);

    /// <summary>The names to choose from: the nurse's, the other parent's wish, and one of the house's own: its dead first, else its book.</summary>
    public static List<Offer> Offers(World w, NameCatalog names, Character child)
    {
        var me = w.Protagonist!; bool girl = child.Sex == "female"; var list = new List<Offer> { new("keep", Given(child), "") };
        var used = NameCatalog.InUse(w); used.Add(Given(child));
        uint h = FaceCast.Hash(child.Id + ":named:" + w.Seed());
        string Free(string culture, uint at)
        {
            var pool = names.Pool(culture, child.Sex); if (pool.Count == 0) return "";
            for (int i = 0; i < pool.Count; i++) { string n = pool[(int)((at + (uint)i) % (uint)pool.Count)]; if (used.Add(n)) return n; }
            return "";
        }
        if (Other(w, child) is { Alive: true } other)
        {
            string culture = w.House(other.BornHouseId.Length > 0 ? other.BornHouseId : other.HouseId)?.Culture ?? "reach", n = Free(culture, h);
            if (n.Length > 0) list.Add(new Offer("theirs", n, Pick(h, girl
                ? new[] { $"“I had an aunt called {n},” {{0}} says. “She was the only one of them who laughed at table.”", $"“{n},” {{0}} says, to the child and not to you, and then again, to hear whether it holds.", $"“There was a {n} who taught me to swim,” {{0}} says. “I have never been afraid of anything since that she told me not to be.”" }
                : new[] { $"“There was a {n} at our gate when I was small,” {{0}} says. “He let everyone in. I used to think that was the job.”", $"“{n},” {{0}} says, to the child and not to you, and then again, to hear whether it holds.", $"“I had an uncle {n},” {{0}} says. “He lost everything twice and was never once unkind about it.”" })));
        }
        // the house's own dead, where the record has one of the right sort; else a line in its book
        var dead = w.Characters.Values.Where(c => !c.Alive && c.Sex == child.Sex && c.Id != child.Id && c.HouseId == me.HouseId && c.Name.Contains(' ') && !used.Contains(Given(c)) && Kinship.Of(w, me, c) is { Length: > 0 } k && k != "sworn to the house")
            .OrderByDescending(c => c.Id == me.FatherId || c.Id == me.MotherId).ThenByDescending(c => w.Relationships.Any(r => r.FromId == me.Id && r.ToId == c.Id && r.Disposition > 0)).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        if (dead != null) list.Add(new Offer("ours", Given(dead), $"{Given(dead)} was the name of {Kinship.Of(w, me, dead)}, and nobody has been called to supper by it since."));
        else if (Free(w.House(me.HouseId)?.Culture ?? "reach", h / 7 + 3) is { Length: > 0 } book)
            list.Add(new Offer("ours", book, Pick(h / 3, girl
                ? new[] { $"The house's book has {Counted.A(book)}, five lives back: one line, “kept the accounts and the peace.”", $"The house's book has {Counted.A(book)} who held the north dock for nine days with a crew of cooks.", $"There is {Counted.A(book)} in the house's book with no dates and no husband, only: “She would not sell.”" }
                : new[] { $"The house's book has {Counted.A(book)}, five lives back: one line, “mended what he broke.”", $"The house's book has {Counted.A(book)} who held the north dock for nine days with a crew of cooks.", $"There is {Counted.A(book)} in the house's book with no dates and no office, only: “He would not sell.”" })));
        return list;
    }
    private static string Pick(uint h, string[] lines) => lines[h % (uint)lines.Length];
    private static string Seed(this World w) => w.Start + ":" + w.ProtagonistId;

    /// <summary>A name as it is written: its letters, a hyphen or an apostrophe, with a capital; "" for what is no name.</summary>
    public static string Tidy(string? given)
    {
        string s = new((given ?? "").Trim().Where(ch => char.IsLetter(ch) || ch is '-' or '\'' or '’').ToArray());
        return s.Length is 0 or > Longest || !char.IsLetter(s[0]) ? "" : char.ToUpper(s[0], System.Globalization.CultureInfo.InvariantCulture) + s[1..];
    }
    public static string? Refusal(World w, string childId, string given)
    {
        if (Waiting(w)?.Id != childId) return "the child has a name already";
        if (Tidy(given).Length == 0) return $"a name is letters, {Longest} at most";
        var child = w.Char(childId)!; string surname = child.Name.Contains(' ') ? child.Name[(child.Name.IndexOf(' ') + 1)..] : "";
        return w.LivingCharacters().Any(c => c.Id != childId && c.Name == $"{Tidy(given)} {surname}".Trim()) ? $"there is a {Tidy(given)} in the house already" : null;
    }

    /// <summary>The child is named: the record of the birth is written again with the name, and whoever wanted it is glad.</summary>
    public static void Name(World w, string childId, string given, string whose)
    {
        var child = w.Char(childId)!; string was = child.Name, short_ = Given(child), now = Tidy(given); child.Flags.Remove(ToName);
        string full = was.Contains(' ') ? now + was[was.IndexOf(' ')..] : now; child.Name = full;
        if (now != short_)
        {
            foreach (var e in w.History.Where(e => e.Turn >= w.Turn - 1)) e.Text = e.Text.Replace(was, full, StringComparison.Ordinal);
            foreach (var n in w.News.Where(n => n.Turn >= w.Turn - 1)) n.Text = n.Text.Replace(was, full, StringComparison.Ordinal);
            foreach (var parent in new[] { child.MotherId, child.FatherId }) foreach (var d in w.Char(parent)?.Life?.Deeds ?? new List<Deed>()) if (d.Kind == "child" && d.Turn >= w.Turn - 1) d.Text = d.Text.Replace(short_ + " was born", now + " was born", StringComparison.Ordinal);
        }
        var me = w.Protagonist!;
        w.Log(whose switch
        {
            "theirs" when Other(w, child) is { } o => $"{me.Name} named the child {full}, as {o.Name} had asked.",
            "ours" => $"{me.Name} named the child {full}, after one of the house's own dead.",
            "keep" => $"{me.Name} let the child's name stand: {full}.",
            _ => $"{me.Name} named the child {full}, and gave no reason for it.",
        });
        if (whose == "theirs" && Other(w, child) is { Alive: true } glad) RegardBook.Move(w, glad.Id, me.Id, Pleased, RegardBook.Household);
        if (whose == "ours" && w.House(me.HouseId) is { } house) LegitimacyBook.Move(w, house, BookLegitimacy, LegitimacyBook.Family, $"A name out of the house's book for {full}");
    }
}
