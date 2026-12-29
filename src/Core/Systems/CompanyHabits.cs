using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The people round you rub off on you (docs/STIRRINGS.md). Those the head and the children of the house live with, year in and year out, have habits, and a habit is catching: a wife or husband, a mentor, the holders
/// of the council's posts, a guest at one's elbow, one's parents. Two with opposite habits undo each other. A child takes on what comes off on them; a head is told, and may keep it or shake it off. RNG-free.
/// </summary>
public static class CompanyHabits
{
    public const int HeadNeeds = 30, ChildNeeds = 18, HeadGap = 6, Most = 2, SchoolAge = 6, Away = 30;
    public const string Flag = "stirs_habit", FromChar = "stir_habit_from", CaughtKey = "habits_caught:", LastKey = "habit_last";
    public static readonly string[] Acts = { "keep", "shake" };
    public static readonly string[] Facts = { "habit_word", "habit_shows" };
    /// <summary>The traits that are habits: the temperaments, and those of the natures that show at a table.</summary>
    public static readonly (string Trait, string Word, string Shows)[] Habits =
    {
        ("Brave", "brave", "walk toward a noise instead of away from it"), ("Craven", "craven", "sit where the door can be seen"), ("Calm", "calm", "wait a breath before answering"), ("Wrathful", "wrathful", "shout first, and find out afterwards"),
        ("Diligent", "diligent", "read the last page as closely as the first"), ("Lazy", "lazy", "leave the letters until the afternoon, and then until tomorrow"), ("Gregarious", "gregarious", "know the name of everybody in the room"), ("Shy", "shy", "find a reason to be by the window"),
        ("Honest", "honest", "say the awkward thing first and have it over"), ("Deceitful", "deceitful", "tell each person the part that suits"), ("Patient", "patient", "let the other one fill the silence"), ("Impulsive", "impulsive", "say yes before the end of the question"),
        ("Generous", "generous", "leave more on the table than was asked"), ("Frugal", "frugal", "turn down the lamps on the way out"), ("Forgiving", "forgiving", "forget what the quarrel was about"), ("Kind", "kind", "ask the servants how their children are"), ("Humble", "humble", "take the chair nearest the door"),
        ("Ambitious", "ambitious", "look at who is sitting higher up"), ("Arrogant", "arrogant", "talk across people"), ("Cruel", "cruel", "watch to see whether it hurt"), ("Honorable", "honourable", "keep a promise nobody else remembers"), ("Just", "just", "ask what the other side would say"),
        ("Loyal", "loyal", "speak up for people who are not in the room"), ("Proud", "proud", "stand until somebody notices"), ("Ruthless", "ruthless", "count what a thing costs, and never whom"), ("Vengeful", "vengeful", "remember the date of it"),
    };
    private static readonly string[][] Against = { new[] { "Brave", "Craven" }, new[] { "Calm", "Wrathful" }, new[] { "Diligent", "Lazy" }, new[] { "Gregarious", "Shy" }, new[] { "Honest", "Deceitful" }, new[] { "Patient", "Impulsive" }, new[] { "Generous", "Frugal" }, new[] { "Forgiving", "Vengeful" }, new[] { "Kind", "Cruel" }, new[] { "Humble", "Arrogant" }, new[] { "Humble", "Proud" }, new[] { "Kind", "Ruthless" }, new[] { "Honorable", "Deceitful" } };
    public static IEnumerable<string> Opposites(string trait) => Against.Where(p => p.Contains(trait)).Select(p => p[0] == trait ? p[1] : p[0]);
    public static string Word(World w, string trait) => Habits.FirstOrDefault(h => h.Trait == trait).Word ?? Counted.Lower(trait);
    public static string Shows(string trait) => Habits.FirstOrDefault(h => h.Trait == trait).Shows ?? "";
    public static bool Known(string t) => Is(t);
    private static bool Is(string t) => Habits.Any(h => h.Trait == t);

    /// <summary>Those whose habits are being told on: the head, and the children of the house from the schoolroom until they are thirty.</summary>
    public static List<Character> Pupils(World w)
    {
        if (w.Protagonist is not { Alive: true } me) return new(); var list = new List<Character> { me };
        list.AddRange(w.LivingCharacters().Where(c => c.HouseId == me.HouseId && c.Id != me.Id && c.Age is >= SchoolAge and < Away && Deeds.Away(w, c) == null && (c.MotherId.Length > 0 || c.FatherId.Length > 0) && (c.MotherId == me.Id || c.FatherId == me.Id || c.Age < DynastySystem.AgeOfMajority)).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).Take(6)); return list;
    }
    /// <summary>Who one of them lives with, how near, and what they are to them.</summary>
    public static List<(Character Who, int Near, string As)> Near(World w, Character c)
    {
        var list = new List<(Character, int, string)>(); void Put(string id, int n, string how) { if (id != c.Id && w.Char(id) is { Alive: true } x && !list.Any(y => y.Item1.Id == id) && !ChargeSystem.Abroad(w, x) && Deeds.Away(w, x) == null) list.Add((x, n, how)); }
        if (w.Guest is { } g && g.BesideId == c.Id && g.Leaves.Length == 0) Put(g.PersonId, 4, "your guest");
        if (c.MotherId.Length > 0) Put(c.MotherId, 3, "mother"); if (c.FatherId.Length > 0) Put(c.FatherId, 3, "father");
        if (DynastySystem.Spouse(w, c) is { } sp) Put(sp.Id, 3, sp.Sex == "female" ? "wife" : sp.Sex == "male" ? "husband" : "married"); if (c.MentorId.Length > 0) Put(c.MentorId, 3, "mentor");
        if (c.Id == w.ProtagonistId && w.House(c.HouseId) is { } h) foreach (var d in h.Duties) Put(d.HolderId, 1, "of your council");
        return list;
    }
    /// <summary>The habits coming off on one of them this year, the strongest first: the points a year, and from whom the most of it.</summary>
    public static List<(string Trait, int ByYear, Character From)> Coming(World w, Character c)
    {
        var near = Near(w, c); var sum = new Dictionary<string, (int n, Character from, int most)>(StringComparer.Ordinal);
        foreach (var (who, n, _) in near) foreach (var t in who.NatureTraits.Where(Is)) { var was = sum.GetValueOrDefault(t); sum[t] = (was.n + n, was.from == null || n > was.most ? who : was.from, Math.Max(was.most, n)); }
        return sum.Where(kv => !c.NatureTraits.Contains(kv.Key)).Select(kv => (kv.Key, kv.Value.n - Opposites(kv.Key).Sum(o => sum.GetValueOrDefault(o).n) - (Opposites(kv.Key).Any(c.NatureTraits.Contains) ? 1 : 0), kv.Value.from))
            .Where(x => x.Item2 > 0).OrderByDescending(x => x.Item2).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }
    public static int Needs(World w, Character c) => c.Id == w.ProtagonistId ? HeadNeeds : ChildNeeds;
    public static int Points(World w, Character c, string trait) => w.RubbingOff.TryGetValue(c.Id, out var m) ? m.GetValueOrDefault(trait) : 0;
    public static int Caught(World w, Character c) => w.Counter(CaughtKey + c.Id);
    public static void Add(World w, Character c, string trait, int by)
    {
        if (!Is(trait) || c.NatureTraits.Contains(trait) || Caught(w, c) >= Most || !Pupils(w).Any(p => p.Id == c.Id)) return;
        if (!w.RubbingOff.TryGetValue(c.Id, out var m)) w.RubbingOff[c.Id] = m = new(); m[trait] = Math.Clamp(m.GetValueOrDefault(trait) + by, 0, Needs(w, c));
        foreach (var o in Opposites(trait)) if (m.GetValueOrDefault(o) > 0) m[o] = Math.Max(0, m[o] - by);
    }

    public static void Tick(World w)
    {
        if (w.Habit is { } waiting) { if (w.Turn - waiting.Turn >= Deeds.Keeps) { Clear(w); w.WorldCounters[LastKey] = w.Turn; } }   // never answered: it wears off
        var pupils = Pupils(w); foreach (var gone in w.RubbingOff.Keys.Where(id => !pupils.Any(p => p.Id == id)).ToList()) w.RubbingOff.Remove(gone);
        foreach (var c in pupils)
        {
            foreach (var (who, _, _) in Near(w, c)) Known(w, who);
            if (Caught(w, c) >= Most) { w.RubbingOff.Remove(c.Id); continue; }
            var coming = Coming(w, c); if (w.RubbingOff.TryGetValue(c.Id, out var m)) foreach (var t in m.Keys.ToList()) if (!coming.Any(x => x.Trait == t)) { m[t]--; if (m[t] <= 0) m.Remove(t); }
            foreach (var (t, by, _) in coming) Add(w, c, t, Math.Min(6, by));
            if (coming.FirstOrDefault(x => Points(w, c, x.Trait) >= Needs(w, c)) is not { Trait.Length: > 0 } full) continue;
            if (c.Id != w.ProtagonistId) { Take(w, c, full.Trait, full.From); continue; }
            if (w.Habit != null || w.Counter(LastKey) > 0 && w.Turn - w.Counter(LastKey) < HeadGap) continue;
            w.Habit = new HabitCaught { Trait = full.Trait, FromId = full.From.Id, Turn = w.Turn }; full.From.Flags.Add(FromChar); Deeds.Mark(w, Flag);
        }
    }
    /// <summary>One comes to know the temper of people one lives with: somebody near the house of whom nothing of the sort was ever said is found to have one.</summary>
    private static void Known(World w, Character c)
    {
        var cat = Deeds.Of(w)?.Content.Traits; if (c.Age < DynastySystem.AgeOfMajority || c.Id == w.ProtagonistId || cat == null || cat.Temperament.Count == 0 || c.NatureTraits.Any(cat.IsTemperament)) return;
        var free = cat.Temperament.Where(t => !Opposites(t.Id).Any(c.NatureTraits.Contains)).ToList(); if (free.Count > 0) c.NatureTraits.Add(free[(int)(Deeds.Hash("temper:" + c.Id + c.Name) % (uint)free.Count)].Id);
    }
    public static void Clear(World w) { w.Habit = null; foreach (var c in w.Characters.Values) c.Flags.Remove(FromChar); Deeds.Lower(w, Flag); }

    /// <summary>A habit of another's becomes theirs: what stands against it goes, and the attributes move with it.</summary>
    private static void Take(World w, Character c, string trait, Character from)
    {
        var cat = Deeds.Of(w)?.Content.Traits; void Shift(string t, int sign) { if (cat?.Personality(t) is { } d) foreach (var (a, v) in d.Mods) c.Attributes[a] = Math.Clamp(AttributeSystem.Of(c, a) + sign * v, AttributeSystem.Lowest, AttributeSystem.Highest); }
        foreach (var o in Opposites(trait).Where(c.NatureTraits.Contains).ToList()) { c.NatureTraits.Remove(o); Shift(o, -1); }
        c.NatureTraits.Add(trait); Shift(trait, 1); w.WorldCounters[CaughtKey + c.Id] = Caught(w, c) + 1; w.RubbingOff.Remove(c.Id);
        string by = from.Id == w.ProtagonistId ? "you" : from.Name; LifeSystem.Note(w, c, "own", $"Had it from {from.Name}: grew {Word(w, trait)}.");
        w.Log($"{c.Name} had begun to {Shows(trait)}. Everybody knew where it came from: {from.Name} did the same.");
        if (c.Id != w.ProtagonistId) w.Tell("info", $"{c.Name} has caught a habit from {by}, and grown {Word(w, trait)}: {Pronoun.He(c)} {Pronoun.Verb(c, "have", "has")} begun to {Shows(trait)}", "house:household", c.Id);
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Habit is not { } h || w.Protagonist is not { } me || w.Char(h.FromId) is not { } from) return null; string word = Word(w, h.Trait), first = Deeds.First(from); var gone = Opposites(h.Trait).Where(me.NatureTraits.Contains).Select(t => Word(w, t)).ToList();
        return act == "keep" ? new Doing { Label = "Keep it", Words = $"you are {word} from now on{(gone.Count > 0 ? ", and no longer " + string.Join(" or ", gone) : "")}{ModsSay(w, h.Trait)}", Chip = Counted.Cap(word), Icon = "brain", Said = "keep the habit", Act = () => { Take(w, me, h.Trait, from); if (from.Alive) RegardBook.Move(w, from.Id, me.Id, 5, RegardBook.Household); w.WorldCounters[LastKey] = w.Turn; Clear(w); } }
            : new Doing { Label = "Shake it off", Words = $"you stay as you are{(from.Alive ? $", and {first} notices (−3)" : "")}", Chip = "As you were", Icon = "anticlockwise-rotation", Good = false, Said = "shake the habit off", Act = () => { w.RubbingOff.Remove(me.Id); if (from.Alive) RegardBook.Move(w, from.Id, me.Id, -3, RegardBook.Household); w.WorldCounters[LastKey] = w.Turn; Clear(w); } };
    }
    /// <summary>What a habit does to the attributes, in brackets: " (valour +2)".</summary>
    public static string ModsSay(World w, string trait) => Deeds.Of(w)?.Content.Traits.Personality(trait) is { Mods.Count: > 0 } d ? $" ({string.Join(", ", d.Mods.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => $"{m.Key} {Counted.Signed(m.Value)}"))})" : "";
    public static string? Fact(World w, string key) => w.Habit is not { } h ? null : key switch { "habit_word" => Word(w, h.Trait), "habit_shows" => Shows(h.Trait), _ => null };
}
