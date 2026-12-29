using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A council that works together, or does not (docs/CABINET.md). Every two who hold a post of the house's council help each other, hinder each other, or do neither, for reasons that can be read: what they
/// think of each other, what they are like, and whether their posts want the same thing. One who is helped does their post as if a step abler, one who is hindered a step less able. Two who get in each other's
/// way fall out for good unless the head does something: sits them down together, keeps them apart, or takes a side. RNG-free.
/// </summary>
public static class CabinetSystem
{
    public static readonly string[] Acts = { "together", "apart", "first", "second" };
    public static readonly string[] Facts = { "council_first", "council_second", "council_why", "council_posts" };
    /// <summary>At this many reasons to the good two people help, and at this many to the bad they hinder; the most the whole council can move one of them; how long a word of the head's lasts; how often one quarrel is brought to the head.</summary>
    public const int Helps = 2, Hinders = -1, Most = 2, Lasts = 5, Every = 4;
    public const int Together = 25, SideWith = 15, SideAgainst = -20, Drift = 3;
    private const string LastKey = "council_quarrel_last";

    public sealed record Pair(Character A, string RoleA, Character B, string RoleB, int Score, IReadOnlyList<(string Why, int By)> Why)
    {
        public bool Good => Score >= Helps; public bool Bad => Score <= Hinders; public string Key => KeyOf(A.Id, B.Id);
    }
    public static string KeyOf(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

    /// <summary>The posts whose work touches: those that want the same thing, and those that feed each other.</summary>
    private static readonly (string A, string B, int By, string Why)[] Work =
    {
        (HouseholdSystem.Steward, HouseholdSystem.Marshal, -1, "one treasury, and both of them want it"),
        (HouseholdSystem.Spymaster, HouseholdSystem.Envoy, -1, "one makes friends, and the other reads their letters"),
        (HouseholdSystem.Chancellor, HouseholdSystem.Advocate, 1, "the same shelf of law books"),
        (HouseholdSystem.Spymaster, HouseholdSystem.Marshal, 1, "one finds the ships that the other has to meet"),
        (HouseholdSystem.Envoy, HouseholdSystem.Chancellor, 1, "a call paid in the morning is a vote by the evening"),
    };

    /// <summary>What two people make of each other, before the head has said anything.</summary>
    private static List<(string, int)> Reasons(World w, Character a, string ra, Character b, string rb)
    {
        var why = new List<(string, int)>(); int regard = Between(w, a, b);
        if (regard >= 40) why.Add(("they are friends", 2)); else if (regard >= 15) why.Add(("they get on", 1)); else if (regard <= -40) why.Add(("they cannot stand each other", -2)); else if (regard <= -15) why.Add(("there is bad blood", -1));
        foreach (var t in a.NatureTraits.OrderBy(t => t, StringComparer.Ordinal)) foreach (var o in CompanyHabits.Opposites(t)) if (b.NatureTraits.Contains(o)) why.Add(($"{Deeds.First(a)} is {CompanyHabits.Word(w, t)} and {Deeds.First(b)} is {CompanyHabits.Word(w, o)}", -1));
        if (a.NatureTraits.Where(t => CompanyHabits.Known(t) && b.NatureTraits.Contains(t)).OrderBy(t => t, StringComparer.Ordinal).FirstOrDefault() is { } both) why.Add(($"both of them are {CompanyHabits.Word(w, both)}", 1));
        foreach (var x in Work) if (x.A == ra && x.B == rb || x.A == rb && x.B == ra) why.Add((x.Why, x.By));
        return why;
    }
    private static int Between(World w, Character a, Character b) => ((w.GetRelationship(a.Id, b.Id)?.Disposition ?? 0) + (w.GetRelationship(b.Id, a.Id)?.Disposition ?? 0)) / 2;

    public static List<(string Role, Character Who)> Seats(World w, House house) => HouseholdSystem.Roles.Select(r => (r, house.Duty(r) is { } d ? w.Char(d.HolderId) : null)).Where(x => x.Item2 is { Alive: true }).Select(x => (x.r, x.Item2!)).ToList();
    /// <summary>Every two of the council, as they stand.</summary>
    public static List<Pair> Pairs(World w, House house)
    {
        var seats = Seats(w, house); var list = new List<Pair>();
        for (int i = 0; i < seats.Count; i++) for (int j = i + 1; j < seats.Count; j++)
        {
            var (ra, a) = seats[i]; var (rb, b) = seats[j]; if (a.Id == b.Id) continue;
            if (w.CouncilWords.FirstOrDefault(x => x.Key == KeyOf(a.Id, b.Id) && x.Until > w.Turn) is { } said)
            {
                if (said.Kind == "apart") { list.Add(new Pair(a, ra, b, rb, 0, new[] { ("you keep them apart", 0) })); continue; }
            }
            var why = Reasons(w, a, ra, b, rb); list.Add(new Pair(a, ra, b, rb, why.Sum(x => x.Item2), why));
        }
        return list;
    }
    /// <summary>How much abler, or less able, the rest of the council makes one of them at their post.</summary>
    public static int Swing(World w, House house, string characterId) => house.Id != w.Protagonist?.HouseId ? 0 : Math.Clamp(Pairs(w, house).Where(p => p.A.Id == characterId || p.B.Id == characterId).Sum(p => p.Good ? 1 : p.Bad ? -1 : 0), -Most, Most);
    /// <summary>What one does their post at: their own skill, and what the rest of the council makes of it.</summary>
    public static int Craft(World w, Character c, string role) => w.House(c.HouseId) is { } h && h.Duty(role)?.HolderId == c.Id ? Math.Max(0, HouseholdSystem.Fit(c, role) + Swing(w, h, c.Id)) : HouseholdSystem.Fit(c, role);

    // ---- the year ----
    public static void Tick(World w)
    {
        if (w.InAcademy || Deeds.Mine(w) is not { } house) return; w.CouncilWords.RemoveAll(x => x.Until <= w.Turn);
        var pairs = Pairs(w, house);
        foreach (var p in pairs.Where(p => p.Good || p.Bad)) { int by = p.Good ? Drift : -Drift; if (p.Good && Between(w, p.A, p.B) >= 60 || p.Bad && Between(w, p.A, p.B) <= -60) continue; Move(w, p.A, p.B, by); Move(w, p.B, p.A, by); }
        if (w.CouncilQuarrel is { } q && !pairs.Any(p => p.Key == q && p.Bad)) { w.CouncilQuarrel = null; Deeds.LowerAll(w, "stirs_council_row"); }
        if (w.Counter(LastKey) > 0 && w.Turn - w.Counter(LastKey) < Every) return;
        if (pairs.Where(p => p.Bad).OrderBy(p => p.Score).ThenBy(p => p.Key, StringComparer.Ordinal).FirstOrDefault() is { } worst) { w.CouncilQuarrel = worst.Key; w.WorldCounters[LastKey] = w.Turn; Flag(w, worst); int n = w.Counter("council_rows"); w.WorldCounters["council_rows"] = n + 1; Deeds.Mark(w, n % 2 == 0 ? "stirs_council_row" : "stirs_council_row2"); }
        else if (pairs.Count(p => p.Good) >= 3 && w.WorldFlags.Add("council_at_its_best")) { w.WorldCounters[LastKey] = w.Turn; Flag(w, pairs.First(p => p.Good)); Deeds.Mark(w, "stirs_council_fine"); }
    }
    private static void Move(World w, Character from, Character to, int by) => RegardBook.Move(w, from.Id, to.Id, by, RegardBook.Office);
    /// <summary>The two a report is about are known in it by these.</summary>
    public const string FirstChar = "stir_council_first", SecondChar = "stir_council_second";
    private static void Flag(World w, Pair p) { foreach (var c in w.Characters.Values) { c.Flags.Remove(FirstChar); c.Flags.Remove(SecondChar); } p.A.Flags.Add(FirstChar); p.B.Flags.Add(SecondChar); }
    private static Pair? Of(World w, string target) => Deeds.Mine(w) is not { } h ? null : Pairs(w, h).FirstOrDefault(p => p.Key == (target.Contains('|') ? target : w.CouncilQuarrel ?? ""));

    // ---- what the head may do ----
    /// <summary>All are of a pair, by its key; the one that has quarrelled when none is given. "first" and "second" take the side of one of them.</summary>
    public static Doing? Deed(World w, string act, string target)
    {
        if (Of(w, target) is not { } p || w.Protagonist is not { } me) return null; string a = Deeds.First(p.A), b = Deeds.First(p.B); bool said = w.CouncilWords.Any(x => x.Key == p.Key && x.Until > w.Turn);
        string? no = said ? "you have said your word about those two, and it holds yet" : null;
        void Said(string kind) { w.CouncilWords.Add(new CouncilWord { Key = p.Key, Kind = kind, Until = w.Turn + Lasts }); if (w.CouncilQuarrel == p.Key) w.CouncilQuarrel = null; Deeds.LowerAll(w, "stirs_council_row"); }
        switch (act)
        {
            case "together":
                return new Doing { Label = "Sit them down together", Icon = "shaking-hands", Influence = 1, No = no, Words = $"{a} and {b} think {Together} the better of each other", Chip = $"+{Together} between them", Said = $"sit {a} and {b} down together",
                    Act = () => { Move(w, p.A, p.B, Together); Move(w, p.B, p.A, Together); Said("together"); w.Log($"{p.A.Name} and {p.B.Name} of the council were given one table, one lamp and one job, and came out of it speaking to each other."); } };
            case "apart":
                return new Doing { Label = "Keep them apart", Icon = "padlock", No = no, Words = $"they neither help nor hinder each other for {Counted.Of(Lasts, "year")}", Chip = $"Apart for {Counted.Of(Lasts, "year")}", Said = $"keep {a} and {b} apart",
                    Act = () => { Said("apart"); w.Log($"{p.A.Name} and {p.B.Name} were given rooms at opposite ends of the house, and a clerk to walk between them."); } };
            case "first": case "second":
                var win = act == "second" ? p.B : p.A; var lose = win == p.A ? p.B : p.A;
                return new Doing { Label = $"Side with {Deeds.First(win)}", Icon = "scales", Good = true, No = no, Words = $"{Deeds.First(win)} thinks {SideWith} the better of you, {Deeds.First(lose)} {-SideAgainst} the worse, and {Deeds.First(lose)} gives way for {Counted.Of(Lasts, "year")}", Chip = $"{Deeds.First(win)} +{SideWith}, {Deeds.First(lose)} −{-SideAgainst}", Said = $"side with {Deeds.First(win)}",
                    Act = () => { RegardBook.Move(w, win.Id, me.Id, SideWith, RegardBook.Office); RegardBook.Move(w, lose.Id, me.Id, SideAgainst, RegardBook.Office); Said("apart"); w.Log($"{me.Name} took {win.Name}'s side against {lose.Name}, in front of the whole council."); } };
        }
        return null;
    }
    public static string? Fact(World w, string key)
    {
        if (Deeds.Mine(w) is not { } house) return ""; var a = w.LivingCharacters().FirstOrDefault(c => c.Flags.Contains(FirstChar)); var b = w.LivingCharacters().FirstOrDefault(c => c.Flags.Contains(SecondChar)); if (a == null || b == null) return "";
        var p = Pairs(w, house).FirstOrDefault(x => x.Key == KeyOf(a.Id, b.Id));
        return key switch
        {
            "council_first" => Deeds.First(a), "council_second" => Deeds.First(b), "council_why" => p?.Why.Where(x => x.By < 0).OrderBy(x => x.By).Select(x => x.Why).FirstOrDefault() ?? "",
            "council_posts" => p == null ? "" : $"the {HouseholdSystem.RoleName(p.RoleA).ToLowerInvariant()} and the {HouseholdSystem.RoleName(p.RoleB).ToLowerInvariant()}", _ => ""
        };
    }
    /// <summary>Two of the council in a line: "They help each other: both of them are patient."</summary>
    public static string Says(Pair p) => (p.Good ? "They help each other" : p.Bad ? "They get in each other's way" : "They leave each other alone") + (p.Why.Count == 0 ? "" : ": " + string.Join("; ", p.Why.OrderByDescending(x => p.Bad ? -x.By : x.By).Select(x => x.Why)));
}
