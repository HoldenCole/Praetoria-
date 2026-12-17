using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The moments of the year about people beyond the house (the persona loop, round 2, B-01 and B-17; docs/EVENTS.md, "Deaths that change your
/// world"): a death that changes the player's world (the Emperor, a sitting consul, the leader of the player's own bench) is a card in the year
/// it happens, the dead in grey and the one who leads after them beside; the leadership of a bench won is a card ranked with a rank won. What
/// the dead thought of the head, and the biggest reason between them, is kept as they die (<see cref="NoteFallen"/>): the regard book lets
/// the notes of the dead go as the next year opens, before the year in brief is read. Read only; no dice.
/// </summary>
public static partial class YearMoments
{
    public const string Fallen = "fallen", BenchLed = "bench_led";
    /// <summary>A death that changes the player's world, and the bench's leadership won, weigh as a card: the Emperor's with the consulship,
    /// the rest with an enemy dead; the bench with a rank won (B-17).</summary>
    public const int EmperorDies = 84, GreatDies = 82, BenchWon = 83;

    /// <summary>Who the dead were to the player's world: the head of state, a sitting consul, the leader of the player's own bench.</summary>
    public const int AsEmperor = 1, AsConsul = 2, AsBenchLeader = 3, AsConsulElect = 4;
    /// <summary>The one who had the head under their wing (the persona round, the strategy veteran: "Ulric Ferro, my mentor, died at 68. One
    /// line in the brief, after the dinner-party slights").</summary>
    public const int AsMentor = 5;
    /// <summary>The keys a death beyond the house is kept under, each with the year it is written under (<see cref="World.YearOfRecord"/>):
    /// one that changes the player's world (<see cref="FallenPrefix"/>, with its role and the dead's regard of the head), and one the head
    /// had a recorded tie with (<see cref="TieDiedPrefix"/>). The reason between them is kept in <see cref="World.Facts"/>.</summary>
    public const string FallenPrefix = "fallen:", FallenAsPrefix = "fallen_as:", FallenRegardPrefix = "fallen_regard:", TieDiedPrefix = "tie_died:", DiedWhyFact = "died_why:", DiedGrudgeFact = "died_grudge:", DiedTieFact = "died_tie:";

    /// <summary>Called as anyone dies (LifeSystem.Died), before the house lets their posts go: one who changes the player's world is kept for
    /// the year's moments, and one the head had a recorded tie with for a line under The people; for both, the reason between them in words.</summary>
    public static void NoteFallen(World w, Character dead)
    {
        var p = w.Protagonist; if (p == null || dead.Id == p.Id || dead.HouseId == p.HouseId) return;
        int year = w.YearOfRecord; var house = w.House(dead.HouseId);
        bool heads = house != null && (house.HeadId == dead.Id || house.HeadId.Length == 0 && !w.LivingCharacters().Any(c => c.HouseId == house.Id && c.Age > dead.Age));
        int role = heads && ThroneSystem.Emperor(w)?.Id == house!.Id ? AsEmperor
            : w.Offices.FirstOrDefault(o => o.CharacterId == dead.Id && o.OfficeId.StartsWith("consul", StringComparison.Ordinal)) is { } chair ? (chair.SinceTurn >= w.Turn ? AsConsulElect : AsConsul)   // chosen at the count they died at: never sat (round 3)
            : heads && FactionSystem.Of(w, p.HouseId) is { } f && f.LeaderHouseId == house!.Id ? AsBenchLeader
            : p.MentorId == dead.Id ? AsMentor : 0;
        string why = Reasons.Clause(w, dead, p), grudge = MomentWords.Grudge(w, dead, p), tie = Ties.Worth(w, p, dead);
        bool tied = why.Length > 0 || tie.Length > 0 || (p.Life != null && (p.Life.Friends.ContainsKey(dead.Id) || p.Life.Enemies.ContainsKey(dead.Id)));
        if (tie.Length > 0) w.Facts[DiedTieFact + dead.Id] = tie;   // who they were to you, kept as they die (round 3: the Academy year, kin by marriage)
        if (role > 0)
        {
            w.WorldCounters[FallenPrefix + dead.Id] = year; w.WorldCounters[FallenAsPrefix + dead.Id] = role;
            w.WorldCounters[FallenRegardPrefix + dead.Id] = w.GetRelationship(dead.Id, p.Id)?.Disposition ?? 0;
        }
        else if (tied) w.WorldCounters[TieDiedPrefix + dead.Id] = year;
        if (why.Length > 0) w.Facts[DiedWhyFact + dead.Id] = why;
        if (grudge.Length > 0) w.Facts[DiedGrudgeFact + dead.Id] = grudge;
    }

    /// <summary>The reason between the head and one who has died, as it was kept when they died (or read now, for one still noted).</summary>
    public static string DiedWhy(World w, Character dead, Character head) =>
        MomentWords.Past(w.Facts.TryGetValue(DiedWhyFact + dead.Id, out var kept) && kept.Length > 0 ? kept : Reasons.Clause(w, dead, head));
    /// <summary>The biggest grudge the dead held against the head, as it was kept when they died.</summary>
    public static string DiedGrudge(World w, Character dead, Character head) =>
        MomentWords.Past(w.Facts.TryGetValue(DiedGrudgeFact + dead.Id, out var kept) && kept.Length > 0 ? kept : MomentWords.Grudge(w, dead, head));

    /// <summary>Lets go what was kept of the deaths beyond the house, once the year they were told in is past.</summary>
    private static void LetGoDeaths(World w)
    {
        foreach (var key in w.WorldCounters.Where(kv => (kv.Key.StartsWith(FallenPrefix, StringComparison.Ordinal) || kv.Key.StartsWith(TieDiedPrefix, StringComparison.Ordinal)) && kv.Value < w.Turn - 2).Select(kv => kv.Key).ToList())
        {
            string id = key[(key.IndexOf(':') + 1)..];
            w.WorldCounters.Remove(key); w.WorldCounters.Remove(FallenAsPrefix + id); w.WorldCounters.Remove(FallenRegardPrefix + id);
            w.Facts.Remove(DiedWhyFact + id); w.Facts.Remove(DiedGrudgeFact + id); w.Facts.Remove(DiedTieFact + id);
        }
    }

    // ---------------- a death that changes your world ----------------

    /// <summary>The Emperor, a sitting consul or the leader of the player's own bench died in the year (B-01): a card in that year, the dead in
    /// grey with the ribbon, the one who leads their house now beside, and one line from what the game knows: the dead's regard of you
    /// against the heir's ("He heard your name from his bench. She never has.").</summary>
    private static void FallenGreat(World w, Character head, House house, int year, List<Moment> list)
    {
        foreach (var (key, at) in w.WorldCounters.Where(kv => kv.Key.StartsWith(FallenPrefix, StringComparison.Ordinal) && kv.Value == year).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList())
        {
            if (w.Char(key[FallenPrefix.Length..]) is not { Alive: false } dead) continue;
            int role = w.Counter(FallenAsPrefix + dead.Id), was = w.Counter(FallenRegardPrefix + dead.Id);
            if (role == AsEmperor && ReignCarded(w, head, house) is { } reign && reign.old.Id == dead.Id) continue;   // the new reign's card tells it
            var theirs = w.House(dead.HouseId); var next = theirs != null && role != AsMentor ? Economy.HeadOf(w, theirs) : null; if (next?.Id == dead.Id) next = null;
            int now = next != null ? Opinion.Of(w, next.Id, head.Id) : 0;
            string emperor = F(dead) ? "Empress" : "Emperor", bench = FactionSystem.Of(w, house.Id)?.Name is { } fn ? Counted.Mid(fn) : "your bench";   // "leader of the Optimates", not "of The Optimates"
            string what = role switch { AsEmperor => $"the {emperor}", AsConsul => "consul", AsConsulElect => "consul-elect", AsMentor => "who had you under " + Pronoun.His(dead) + " wing", _ => $"leader of {bench}" };
            // named, as every other death is: the brief shows the why under the title, and "He knew you" had nobody before it (the playthrough)
            string title = role switch { AsEmperor => $"The {emperor} is dead", AsConsul => $"Consul {dead.Name} is dead", AsConsulElect => $"{dead.Name}, consul-elect, is dead", AsMentor => $"Your mentor {dead.Name} is dead", _ => $"{dead.Name}, who led your bench, is dead" };
            // an heir of the same name is named by what they were to the dead (newcomer, round 4, B5: "Varro Quill leads House Quill now")
            string rel = next != null ? Heir(w, dead, next) : "", call = next == null ? "" : rel.Length > 0 ? rel : next.Name;
            string leads = next != null && theirs != null ? $" {(rel.Length == 0 ? next.Name : rel.EndsWith(next.Name, StringComparison.Ordinal) ? Cap(rel) : $"{Cap(rel)}, {next.Name},")} leads {theirs.Name} now{(role == AsEmperor ? $", and the throne is {Pronoun.Hers(next)}" : "")}." : "";
            string stood = $" {Cap(He(dead))} stood at {Counted.Figure(was)} toward you{(next != null ? $"; {call} stands at {Counted.Figure(now)}" : "")}.";
            var around = new List<MomentFace>();
            if (next != null && theirs != null) around.Add(new MomentFace(next.Id, Join(role == AsEmperor ? (F(next) ? "Empress now" : "Emperor now") : "head of " + theirs.Name + " now", rel.Length > 0 ? rel : Kin(w, dead, next))));
            around.Add(new MomentFace(head.Id, "you"));
            string ofHouse = theirs != null ? " of " + theirs.Name : "";
            list.Add(new Moment(Fallen, "fallen:" + dead.Id, role == AsEmperor ? EmperorDies : GreatDies, "A death in the Reach", title,
                $"{dead.Name}{ofHouse}, {what}, died at {dead.Age}.{leads}{stood}", role == AsMentor ? "Remember " + Him(dead) : "Let it pass", "candle-light",
                new[] { new MomentFace(dead.Id, Callbacks.Face(w, head, dead, Join(role == AsEmperor ? emperor : role == AsConsul ? "consul" : role == AsConsulElect ? "consul-elect" : role == AsMentor ? "your mentor" : "leader of " + bench, $"died at {dead.Age}"))) }, around, dead.HouseId,
                dead.Id, YearInBrief.People, "warn", $"{dead.Name}{ofHouse}, {what}, died at {dead.Age}.{leads}", "person:" + dead.Id)
            { Why = (role == AsMentor ? MentorWhy(w, head, dead) : FallenWhy(w, dead, next, was, now, role)) + FriendLost(w, head, dead) + (MournedSays(w, head, dead) is { Length: > 0 } grief ? " " + grief : ""), Seq = DiedSeq(w, dead) });   // and the spouse's loss, where it was the spouse's kin (round 3)
        }
    }

    /// <summary>The line of a death that changes your world, from the dead's regard of you and the heir's (B-01): what the dead knew of you,
    /// and what the one after them does not. The heir is "she" after "he" (or "he" after "she"), and named where the two would be the same
    /// word (persona playtest, round 3: "He heard your name from the ivory chair. He never has."); a consul chosen at the count they died at
    /// never sat in the ivory chair, and is not said to have.</summary>
    public static string FallenWhy(World w, Character dead, Character? next, int was, int now, int role)
    {
        string seat = role switch { AsEmperor => "the throne", AsConsul => "the ivory chair", AsConsulElect => "the benches", _ => $"{Pronoun.His(dead)} bench" };
        string name = next == null ? "" : Heir(w, dead, next) is { Length: > 0 } rel ? rel : next.Name, Name = Cap(name);   // "his son" where the two share a name (B5)
        string He_ = Cap(He(dead)), nextHe = next == null ? "" : Pronoun.He(next) != He(dead) && Pronoun.He(next) != "they" ? Cap(Pronoun.He(next)) : Name;
        // with no house to lead after them, what they thought of you goes with them, said by what it was: "heard your name" was said of
        // one who never had a word for you, and "nobody stands where she stood" of a consul whose chair was filled (the Old Lion playthrough)
        string said = next == null ? (was >= 10 ? $"{He_} thought well of you from {seat}, and left no house to carry it on."
                : was <= -10 ? $"{He_} never forgave you anything from {seat}, and left no house to carry the grudge."
                : $"{He_} hardly knew your name, and left no house behind {Pronoun.Him(dead)}.")
            : was >= 10 && now <= -10 ? $"{He_} thought well of you from {seat}. {Name} does not."
            : was >= 10 && now < 10 ? $"{He_} heard your name from {seat}. {nextHe} never has."
            : was >= 10 ? $"{He_} thought well of you from {seat}, and so, it seems, does {name}."
            : was <= -10 && now > was + 10 ? $"{He_} never forgave you anything from {seat}. {Name} has nothing yet to forgive."
            : was <= -10 ? $"{He_} did not like you, and left the dislike to {name} with the rest."
            : w.Protagonist is { } you && Knew(w, dead, was, you) ? $"{He_} knew you, and thought {(was > 0 ? "a little better of you than of most" : was < 0 ? "a little the worse of you" : "neither well nor ill of you")}. "
                + (Knew(w, next, now, you) ? $"{Name} knows you as well, and has not yet made up {Pronoun.His(next)} mind." : $"{Name} hardly knows your name.")
            : w.Protagonist is { } you2 && Knew(w, next, now, you2) ? $"{He_} hardly knew your name. {Name} knows it well enough, and has not yet made up {Pronoun.His(next)} mind about you."
            : (FaceCast.Hash(dead.Id + ":fallen") % 3) switch
            {
                0 => $"{He_} hardly knew your name. Nor does {name}.",
                1 => $"You were nothing to {Pronoun.Him(dead)} either way, and {name} has no more reason to think of you.",
                _ => $"{He_} never said a word of you, for or against, and nor has {name}.",
            };
        // the step of the start's aim that was this head's favour goes with them (Goals.FavourStep)
        if (role == AsEmperor && Goals.FavourStep(w) is { } step && was >= Goals.FavourAt && now < Goals.FavourAt) said += $" The favour you won is to be won again: {step} is undone.";
        return said;
    }

    /// <summary>The line of a mentor's death: what they were to the head, and what is left of it. Read from the regard they held and the
    /// skill the head has; no dice.</summary>
    public static string MentorWhy(World w, Character head, Character dead)
    {
        string He_ = Cap(He(dead)), his = Pronoun.His(dead);
        int was = w.Counter(FallenRegardPrefix + dead.Id);
        string held = was >= 40 ? $"{He_} spoke for you in rooms you were never in, and asked nothing back but to be listened to."
            : was >= 10 ? $"{He_} answered your questions for years, and corrected you less often towards the end."
            : $"{He_} kept you under {his} wing out of duty more than fondness, and taught you all the same.";
        return held + " Nobody now will tell you when you are wrong before the Senate does.";
    }

    /// <summary>The great who die are friends too, and the card that tells the death says so (round 4, the family player, W32: a bench
    /// leader who was "my only Old friend · 10 years", and the moment never said it): " He had been your friend for ten years, the only
    /// old friend you had." "" for one who was not.</summary>
    private static string FriendLost(World w, Character head, Character dead)
    {
        const string Lost = ", a friend of ";
        if (head.Life?.Deeds.FirstOrDefault(d => d.Kind == "friend" && d.About == dead.Id && d.Text.StartsWith("Lost ", StringComparison.Ordinal)) is not { } deed) return "";
        int at = deed.Text.IndexOf(Lost, StringComparison.Ordinal); string span = at >= 0 ? deed.Text[(at + Lost.Length)..].TrimEnd('.') : "";
        bool only = !head.Life.Friends.Any(kv => kv.Key != dead.Id && w.Turn - kv.Value >= LifeSystem.OldTieYears && w.Char(kv.Key) is { Alive: true });
        return $" {Cap(He(dead))} had been your friend{(span.Length > 0 ? " for " + span : "")}{(only ? ", the only old friend you had" : "")}.";
    }

    /// <summary>Whether one knew the player: some regard either way, or acquaintance (round 4, the family player, R9: "He hardly knew your
    /// name" of a consul at +5 toward the player).</summary>
    private static bool Knew(World w, Character who, int regard, Character you) => Math.Abs(regard) >= KnewAt || Acquainted(w, who, you);
    private const int KnewAt = 3;
    private static bool Acquainted(World w, Character next, Character you) =>
        RegardBook.Notes(w, next.Id, you.Id).Count > 0 || RegardBook.Notes(w, you.Id, next.Id).Count > 0
        || (w.GetRelationship(next.Id, you.Id)?.Bond ?? BondType.None) != BondType.None || (w.GetRelationship(you.Id, next.Id)?.Bond ?? BondType.None) != BondType.None
        || Kinship.Of(w, you, next).Length > 0
        || (w.Magistrates.Any(m => m.CharacterId == next.Id) && w.Magistrates.Any(m => m.CharacterId == you.Id));

    /// <summary>How the one after the dead stands to them, in a few words ("his daughter"), or "".</summary>
    private static string Kin(World w, Character dead, Character next) =>
        Kinship.Of(w, dead, next) is { Length: > 5 } k && k.StartsWith("your ", StringComparison.Ordinal) ? Pronoun.His(dead) + " " + k[5..] : "";

    /// <summary>What to call an heir who bears the dead's own name, so the dead does not seem to follow himself (newcomer, round 4, B5:
    /// "Varro Quill / head of House Quill now · Varro Quill / consul · died at 73"): the kinship where the record has it ("his son"), else
    /// "his kinsman" for one of the same house, else "the younger" or "the elder". "" where the names differ: the name says who.</summary>
    public static string Heir(World w, Character dead, Character next)
    {
        if (next.Id == dead.Id || !string.Equals(next.Name, dead.Name, StringComparison.Ordinal)) return "";
        if (Kin(w, dead, next) is { Length: > 0 } kin) return kin;
        if (next.HouseId == dead.HouseId) return Pronoun.His(dead) + (F(next) ? " kinswoman" : " kinsman");
        return next.Age <= dead.Age ? "the younger " + next.Name : "the elder " + next.Name;
    }

    /// <summary>Where a death stands in the chronicle: the order the deeds of a year happened in (B-03).</summary>
    private static int DiedSeq(World w, Character dead)
    {
        for (int i = w.History.Count - 1; i >= 0; i--) if (w.History[i].Text.StartsWith(dead.Name + " died at ", StringComparison.Ordinal) || w.History[i].Text.StartsWith(dead.Name + " dies at ", StringComparison.Ordinal)) return i + 1;
        return 0;
    }

    // ---------------- the leadership of a bench won ----------------

    /// <summary>The keys the leadership of a bench won is kept under (FactionSystem.Challenge, and the lead taken when the leader is gone): the
    /// year, keyed by the bench and the house displaced; the count for and against.</summary>
    public const string BenchWonPrefix = "bench_won:", BenchWonFor = "bench_won_for", BenchWonAgainst = "bench_won_against";
    public static void NoteBenchWon(World w, Faction bench, string displacedHouseId, int seatsFor, int seatsAgainst)
    {
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(BenchWonPrefix, StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k);
        w.WorldCounters[BenchWonPrefix + bench.Id + ":" + displacedHouseId] = w.YearOfRecord;
        w.WorldCounters[BenchWonFor] = seatsFor; w.WorldCounters[BenchWonAgainst] = seatsAgainst;
    }

    /// <summary>The head's house chosen to lead its bench in the year (B-17): the bench's colours, its seats, the leader displaced and what
    /// he thinks of you now, and a line of its own. Its line stands in The Senate.</summary>
    private static void BenchWonCard(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        var at = w.WorldCounters.FirstOrDefault(kv => kv.Key.StartsWith(BenchWonPrefix, StringComparison.Ordinal) && kv.Value == year);
        if (at.Key == null) return;
        string[] parts = at.Key[BenchWonPrefix.Length..].Split(':');
        var bench = w.Factions.FirstOrDefault(f => f.Id == parts[0]); if (bench == null || bench.LeaderHouseId != house.Id) return;
        var displaced = parts.Length > 1 ? w.House(parts[1]) : null; var was = displaced != null ? Economy.HeadOf(w, displaced) : null;
        int yes = w.Counter(BenchWonFor), no = w.Counter(BenchWonAgainst);
        var senate = SenateFor(content);
        int seats = bench.Members.Where(id => w.House(id) != null).Sum(id => senate.Weight(w, id));
        bool largest = w.Factions.Where(f => f != bench).All(f => f.Members.Where(id => w.House(id) != null).Sum(id => senate.Weight(w, id)) < seats);
        int houses = bench.Members.Count(id => id != house.Id && w.House(id) != null);
        string count = yes + no > 0 ? $", {Counted.Seats(yes)} to {no}" : "";
        string over = displaced != null ? $" over {displaced.Name}" : "";
        string regard = was != null ? $" {was.Name} thinks of you at {Counted.Figure(Opinion.Of(w, was.Id, head.Id))} now." : "";
        string text = $"{bench.Name} chose your house to lead it{over}{count}. It sits {Counted.Seats(seats)} in the chamber{(largest ? ", the largest bench in the Republic" : "")}.{regard}";
        string why = displaced != null
            ? $"{Cap(Counted.Word(houses))} {(houses == 1 ? "house looks" : "houses look")} to you now. One of them used to be looked to."
            : $"{Cap(Counted.Word(houses))} {(houses == 1 ? "house looks" : "houses look")} to you now, and the bench will vote as you lead it.";
        var around = new List<MomentFace>(); if (was != null && displaced != null) around.Add(new MomentFace(was.Id, $"head of {displaced.Name}, which led it until now"));   // the house led it: its head now may not have (round 4, dynast I20)
        list.Add(new Moment(BenchLed, "bench_led:" + bench.Id + ":" + year, BenchWon, "The bench", $"You lead {Counted.Mid(bench.Name)}",
            text, "Take the lead", "columns",
            new[] { new MomentFace(head.Id, $"you · leader of {Counted.Mid(bench.Name)}") }, around, displaced?.Id ?? "",
            house.Id, YearInBrief.Senate, "good", displaced != null ? $"{bench.Name} has chosen you to lead it, over {displaced.Name}." : $"Your house leads {bench.Name} now.", "senate:offices")
        { Why = why, Accent = bench.Accent, Figures = Figs(("seats", seats.ToString()), ("for you", yes > 0 ? yes.ToString() : ""), ("for " + (displaced?.Name ?? "the leader"), no > 0 ? no.ToString() : "")) });
    }

    /// <summary>The small row of figures under a moment's words (B-04): label and figure, those with no figure left out.</summary>
    private static IReadOnlyList<MomentFigure> Figs(params (string label, string value)[] figs) =>
        figs.Where(f => f.value.Length > 0).Select(f => new MomentFigure(f.label, f.value)).ToList();

    private static void People(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        FallenGreat(w, head, house, year, list);
        BenchWonCard(w, content, head, house, year, list);
        MournedCards(w, head, house, year, list);   // a death in the spouse's family, of one the head was close to (YearMoments.Kin.cs; round 3)
    }
}

/// <summary>One figure under a moment's words, in its small row (B-04): what it counts, and the figure.</summary>
public sealed record MomentFigure(string Label, string Value);
