using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The lives of commanders (docs/MILITARY.md; the price trend, 2026-12-23: "ships and captains with histories and honours"). Who led each line is
/// in a battle's record, so where somebody has led, and against whom, is read back from the records. Once in a life the crews give a commander a
/// by-name, for the first deed that earns one; that is kept, as a mark, since the records are not kept for ever. Before the first shot the other
/// commander sends a word across, and it knows whether the two have met. Nothing here moves the fight.
/// </summary>
public static class CommandLives
{
    /// <summary>The mark that keeps a by-name: "byname:Short-Handed".</summary>
    public const string Prefix = "byname:";

    /// <summary>A battle somebody led a line in: where, in what year, who led the other line, and how it went.</summary>
    public sealed record Led(string Place, int Year, bool Won, string AgainstId, int Hulls, int Theirs, int Lost);

    /// <summary>The battles in the records that a commander has led a line in, the oldest first, before <paramref name="beforeTurn"/>.</summary>
    public static List<Led> Of(World w, string id, int beforeTurn = int.MaxValue) => id.Length == 0 ? new()
        : w.Battles.Where(b => b.Turn < beforeTurn && (b.AttackerCommanderId == id || b.DefenderCommanderId == id)).Select(b =>
        {
            bool att = b.AttackerCommanderId == id; string house = att ? b.AttackerId : b.DefenderId;
            return new Led(b.Place, b.Year, b.WinnerId == house, att ? b.DefenderCommanderId : b.AttackerCommanderId, att ? b.AttackerHulls : b.DefenderHulls, att ? b.DefenderHulls : b.AttackerHulls, att ? b.AttackerLost : b.DefenderLost);
        }).ToList();

    /// <summary>What the crews call them, or "".</summary>
    public static string ByName(Character? c) => c?.Flags.FirstOrDefault(f => f.StartsWith(Prefix, StringComparison.Ordinal))?[Prefix.Length..] ?? "";

    /// <summary>"He has led a line three times and held the field twice: at Sorrow in year 2 and at Greywater in year 5." "" for one who never has.</summary>
    public static string Record(World w, Character c, bool you = false)
    {
        var l = Of(w, c.Id); if (l.Count == 0) return "";
        string who = you ? "You have" : Pronoun.HeCap(c) + " " + Pronoun.Verb(c, "have", "has"); var won = l.Where(x => x.Won).ToList();
        string led = $"{who} led a line {Times(l.Count)}";
        if (won.Count == 0) return led + (l.Count == 1 ? $", at {l[0].Place} in year {l[0].Year}, and lost the field." : " and never yet held the field.");
        if (l.Count == 1) return led + $", at {l[0].Place} in year {l[0].Year}, and held the field.";
        var said = won.TakeLast(3).Select(x => $"at {x.Place} in year {x.Year}").ToList();
        return led + $" and held the field {(won.Count == l.Count ? "every time" : Times(won.Count))}: {(won.Count > 3 ? "lately " : "")}" + (said.Count == 1 ? said[0] : string.Join(", ", said.Take(said.Count - 1)) + " and " + said[^1]) + ".";
    }

    /// <summary>What two commanders have between them, said to the one who leads your line; "" where they have not met.</summary>
    public static string Met(World w, string yours, string theirs, int beforeTurn = int.MaxValue)
    {
        var l = yours.Length == 0 || theirs.Length == 0 ? new List<Led>() : Of(w, yours, beforeTurn).Where(x => x.AgainstId == theirs).ToList(); if (l.Count == 0) return "";
        int won = l.Count(x => x.Won); var last = l[^1];
        string mine = w.ProtagonistId == yours ? "you" : w.Char(yours) is { } y ? Events.TextRenderer.First(y.Name) : "your commander";
        string t = w.Char(theirs) is { } o ? Events.TextRenderer.First(o.Name) : "the other";
        return $"The two have met {(l.Count == 1 ? "before" : Times(l.Count) + " before")}: {(l.Count == 1 ? "" : "last ")}at {last.Place} in year {last.Year}, where {(last.Won ? mine : t)} held the field"
            + (l.Count > 1 ? $". {(won * 2 == l.Count ? "They are even" : won * 2 > l.Count ? $"{Cap(mine)} {(mine == "you" ? "have" : "has")} had the better of it" : $"{Cap(t)} has had the better of it")}." : ".");
    }

    /// <summary>The word the other commander sends across before the first shot, without its quotation marks; "" where nobody leads their line.</summary>
    public static string Word(World w, BattleWords words, JoinedBattle b, string viewer)
    {
        var us = b.Side(viewer); var them = b.Other(viewer); var c = them.CommanderId.Length > 0 ? w.Char(them.CommanderId) : null;
        bool raiders = them.HouseId == PirateSystem.HouseId; if (c == null && !raiders && them.CaptainName.Length == 0) return "";
        var met = c == null || us.CommanderId.Length == 0 ? null : Of(w, us.CommanderId).LastOrDefault(x => x.AgainstId == c.Id);
        double odds = them.Hulls / (double)Math.Max(1, us.Hulls);
        string key = raiders ? "raiders" : c == null ? "hired" : met != null ? (met.Won ? "lost_to_you" : "beat_you") : FeudSystem.Between(w, them.HouseId, viewer) ? "feud" : Wed(w, them.HouseId, viewer) ? "kin"
            : odds <= .67 ? "fewer" : odds >= 1.5 ? "more" : FleetSystem.Bold(c) ? "bold" : FleetSystem.Careful(c) ? "careful" : "first";
        return Pick(words, "word." + key, $"{b.SystemId}|{b.Turn}|{them.HouseId}", Walk(w, b.Turn)).Replace("{place}", met?.Place ?? "");
    }

    /// <summary>Somebody living of one house is married to somebody living who was born to the other.</summary>
    private static bool Wed(World w, string a, string b) => w.Relationships.Any(r => r.Bond == BondType.Marriage && w.Char(r.FromId) is { Alive: true } x && w.Char(r.ToId) is { Alive: true } y && From(x, a) && From(y, b));
    private static bool From(Character c, string house) => c.HouseId == house || c.BornHouseId == house;

    /// <summary>The deed a commander's battles have earned a by-name for, the first of them in the order they were fought; "" for none yet.</summary>
    public static (string Deed, string Place, int Year) Deed(IReadOnlyList<Led> all)
    {
        for (int n = 1; n <= all.Count; n++)
        {
            var l = all.Take(n).ToList(); var x = l[^1]; int won = l.Count(y => y.Won), lost = n - won;
            (string, string, int) Is(string d) => (d, x.Place, x.Year);
            if (x.Won && x.Hulls >= 1 && x.Hulls * 3 <= x.Theirs * 2) return Is("against_odds");
            if (x.Won && l.Count(y => y.Won && y.Place == x.Place) >= 2) return Is("same_ground");
            if (x.Won && lost >= 2) return Is("came_back");
            if (x.Won && won >= 2 && l.Where(y => y.Won).All(y => y.Lost * 2 >= y.Hulls)) return Is("dear");
            if (won >= 3 && lost == 0) return Is(l.Sum(y => y.Lost) == 0 ? "all_home" : "unbeaten");
            if (won == 0 && lost >= 3) return Is("beaten");
        }
        return ("", "", 0);
    }

    /// <summary>Gives those who led a line in a battle just fought their by-name, if it has earned them one. The chronicle keeps it for the
    /// player's house and for whoever fought it.</summary>
    public static void Earn(World w, BattleWords words, BattleRecord rec)
    {
        foreach (var id in new[] { rec.AttackerCommanderId, rec.DefenderCommanderId })
        {
            if (id.Length == 0 || w.Char(id) is not { Alive: true } c || ByName(c).Length > 0) continue;
            var (deed, place, _) = Deed(Of(w, id)); if (deed.Length == 0) continue;
            string name = Pick(words, "by_name." + deed, id + "|" + deed).Replace("{place}", Counted.Bare(place)); if (name.Length == 0) continue;
            c.Flags.Add(Prefix + name); string mine = w.Protagonist?.HouseId ?? "";
            if (rec.AttackerId == mine || rec.DefenderId == mine) w.Log($"The crews have begun to call {c.Name} “{name}”, after {Counted.Mid(place)}: {Why(deed, c)}.");
        }
    }

    /// <summary>What the by-name was given for, in a few words.</summary>
    public static string Why(string deed, Character c) => deed switch
    {
        "against_odds" => $"{Pronoun.He(c)} held the field there with two ships to every three of theirs, or fewer",
        "same_ground" => $"it was the second time {Pronoun.He(c)} had won there",
        "came_back" => $"{Pronoun.He(c)} had been beaten twice, and came again",
        "dear" => $"{Pronoun.He(c)} had won twice, and left half the line behind each time",
        "all_home" => $"{Pronoun.He(c)} had won three times and not lost a ship",
        "unbeaten" => $"{Pronoun.He(c)} had not lost a field in three",
        "beaten" => $"it was the third field {Pronoun.He(c)} had lost, and {Pronoun.He(c)} had won none",
        _ => "",
    };

    /// <summary>A by-name given in the battle just shown, said under its result; "" for none. It reads the chronicle's own line.</summary>
    public static string Given(World w, BattleRecord rec) =>
        w.History.LastOrDefault(h => h.Turn == rec.Turn && h.Text.StartsWith("The crews have begun to call ", StringComparison.Ordinal) && h.Text.Contains(", after " + Counted.Mid(rec.Place) + ":", StringComparison.Ordinal))?.Text ?? "";

    /// <summary>What became of the one who led the other line, said with the result (the price trend, 2026-12-24: "sank four of her four ... the
    /// win ends in a plain box: no word of what became of Maren, who was aboard"). "" where nobody known led it, or you withdrew.</summary>
    public static string After(World w, BattleWords words, BattleRecord rec, string viewer)
    {
        string them = rec.AttackerId == viewer ? rec.DefenderId : rec.AttackerId; if (w.Char(rec.CommanderOf(them)) is not { } c || rec.ResultFor(viewer) == "withdrew") return "";
        string fell = string.Join(" ", rec.Rounds.Select(r => r.Fell)); int left = (rec.AttackerId == them ? rec.AttackerHulls : rec.DefenderHulls) - rec.LostBy(them);
        bool killed = fell.Contains(c.Name + " is killed", StringComparison.Ordinal), hurt = fell.Contains(c.Name + " is wounded", StringComparison.Ordinal);
        string key = killed ? "killed" : rec.WinnerId == them ? (hurt ? "" : "won") : hurt ? "hurt" : left <= 0 ? "adrift" : "away";
        return key.Length == 0 ? "" : Pick(words, "after." + key, $"{rec.SystemId}|{rec.Turn}|{c.Id}", Walk(w, rec.Turn) + w.Battles.TakeWhile(b => b != rec).Count(b => b.Turn == rec.Turn))
            .Replace(left == 1 ? "{His} ships went out past the wrecks slowly, all of them, with the lamps down." : "{none}", "{His} last ship went out past the wrecks slowly, with her lamps down.").Replace("{c}", c.Name).Replace("{he}", Pronoun.He(c)).Replace("{He}", Pronoun.HeCap(c)).Replace("{him}", Pronoun.Him(c)).Replace("{his}", Pronoun.His(c)).Replace("{His}", Cap(Pronoun.His(c)));
    }

    /// <summary>A commander in a tooltip or on a card: the by-name, then the record.</summary>
    public static string Says(World w, Character c, bool you = false)
    {
        string n = ByName(c), r = Record(w, c, you);
        return (n.Length > 0 ? $"The crews call {(you ? "you" : Pronoun.Him(c))} “{n}”. " : "") + r;
    }

    /// <summary>Where the pools stand in a year of this game: a year on for each year, and begun somewhere else in every game (the same word came in year 5 of two sagas).</summary>
    public static int Walk(World w, int turn) => turn + MomentWords.Salt(w) % 60;
    private static string Pick(BattleWords words, string pool, string key, int turn = -1) => turn >= 0 && words.Commanders.TryGetValue(pool, out var w) && w.Count > 0 ? w[(int)((Hash(pool) % 97 + (ulong)turn) % (ulong)w.Count)] :   /* the pool is walked by the year, so that a line comes back only when the rest have been said */
         words.Commanders.TryGetValue(pool, out var l) && l.Count > 0 ? l[(int)(Hash(key) % (ulong)l.Count)] : "";
    private static string Times(int n) => n switch { 1 => "once", 2 => "twice", _ => Counted.Word(n) + " times" };
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h; }
}
