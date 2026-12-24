using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A life of one's own (docs/LIFE.md). HEALTH: everyone has it; age lowers what it can be, wounds, illness and strain lower it,
/// rest restores it, and it bears on how long they live. A RECORD: what a person of the house has done is written down as they do
/// it, and their renown and the name they are known by come from that record, not from the house's. TIES THAT LAST: someone who
/// has thought well of you for eight years is an old friend, someone who has thought ill of you that long an old enemy, and their
/// deaths are felt. RETIREMENT: a head may lay the house down in life and stay on as its elder. And a FUNERAL, at which what is
/// said is made from the record.
/// The record, ties and funerals are kept for the player's house. RNG-free; death itself is still the dynasty's dice.
/// </summary>
public static class LifeSystem
{
    public const int Adult = DynastySystem.AgeOfMajority, OldTieYears = 8, FriendAt = 45, EnemyAt = -40, Sound = 55, Frail = 35, RestInfluence = 2, PhysicianCredits = 6, RetireAge = 50, KinRetireAge = 70, MaxDeeds = 40;
    public const string IllChar = "ill", FrailChar = "frail", RetiredChar = "retired", OldFriendChar = "old_friend", OldEnemyChar = "old_enemy", WoundedChar = "wounded";
    // each year
    public const string AilingFlag = "head_ailing", FrailFlag = "head_frail", IllFlag = "head_ill", OldFriendFlag = "has_old_friend", OldEnemyFlag = "has_old_enemy", ElderFlag = "elder_in_the_house";
    // deeds
    public const string WoundedNowFlag = "wounded_now", FriendDiedFlag = "old_friend_died", EnemyDiedFlag = "old_enemy_died", FuneralFlag = "funeral_held", RetiredNowFlag = "head_retired";
    /// <summary>The old enemy who died was of the family of the player's own spouse (the persona playtest, round 1, I-03: "The family of
    /// the dead is my wife's, and she now leads it"): the_enemy_is_dead_in_the_family is told in place of the_enemy_is_dead.</summary>
    public const string EnemyInLawFlag = "old_enemy_was_family";
    /// <summary>The spouse's parent, sibling or grandparent has died (the persona loop, round 3: "her mother's death is a footnote"): with
    /// "in_law_died:{id}" for whose death it was, read by a_death_in_their_family (content/events/in_laws.json) through the outlived
    /// condition's mark, and kept through the next events phase.</summary>
    public const string InLawDiedFlag = "in_law_died";
    private static readonly string[] TickFlags = { AilingFlag, FrailFlag, IllFlag, OldFriendFlag, OldEnemyFlag, ElderFlag };
    private static readonly string[] DeedFlags = { WoundedNowFlag, FriendDiedFlag, EnemyDiedFlag, FuneralFlag, RetiredNowFlag, ElderPeaceFlag, EnemyInLawFlag, InLawDiedFlag };

    private static readonly HashSet<string> DeathNews = new(StringComparer.Ordinal) { FriendDiedFlag, EnemyDiedFlag, EnemyInLawFlag, InLawDiedFlag };
    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }
    /// <summary>How many times this elder has sat these two down: the second time is told as again (docs/EVENTS.md, fewer repeats).</summary>
    public static string SatDownKey(string elderId, string a, string b) => "sat_down:" + elderId + ":" + a + ":" + b;
    private static void SatDown(World w, Character e, Character a, Character b)
    {
        string key = SatDownKey(e.Id, a.Id, b.Id); int times = w.Counter(key) + 1; w.WorldCounters[key] = times;
        w.Log(times == 1 ? $"{e.Name} sat {a.Name} and {b.Name} down together, and it was better between them than it was."
            : $"{e.Name} sat {a.Name} and {b.Name} down together again, the {Counted.Nth(times)} time. It was a little better between them.");
    }
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
    /// <summary>Is this one of the people whose lives are written down: the player's house, the player's own character included?</summary>
    public static bool Followed(World w, Character c) => w.Protagonist is { } p && c.HouseId == p.HouseId;

    // ---------------- health ----------------

    /// <summary>As well as someone of this age can be.</summary>
    public static int Cap(int age) => age <= 40 ? 100 : Math.Max(30, 100 - (age - 40) * 3 / 2);
    /// <summary>The most health this person's age allows, with what their Vigour does to it (docs/CHARACTER.md, "Mind and body").</summary>
    public static int Cap(Character c) => AttributeSystem.HealthCap(c, Cap(c.Age));
    public static string HealthName(int health) => health >= 80 ? "hale" : health >= Sound ? "sound" : health >= Frail ? "ailing" : "frail";
    /// <summary>How a person is, in a word: one who is ill is "ill", not "hale" or "sound" (docs/PERSONA_PLAYTEST.md, A8); the frail are
    /// frail, ill or not, and the illness is said after it (<see cref="IllBesides"/>).</summary>
    public static string HealthName(Character c) => c.Flags.Contains(IllChar) && c.Health >= Frail ? "ill" : HealthName(c.Health);
    /// <summary>Ill, where <see cref="HealthName(Character)"/> has not said so: "frail, and ill".</summary>
    public static bool IllBesides(Character c) => c.Flags.Contains(IllChar) && HealthName(c) != "ill";
    /// <summary>How health bears on the year's chance of death for someone old enough to be at risk.</summary>
    public static double DeathFactor(Character c) => c.Health >= 80 ? 0.75 : c.Health >= Sound ? 1.0 : c.Health >= Frail ? 1.5 : 2.4;
    /// <summary>The chance that someone not yet old dies of what ails them.</summary>
    public static double EarlyDeath(Character c) => c.Health < 25 ? 0.12 : 0.0;

    /// <summary>A wound: in battle, in a duel, by a knife that missed its mark.</summary>
    public static void Wound(World w, Character c, string how)
    {
        c.Health = Math.Max(5, c.Health - 20); c.Flags.Add(WoundedChar);
        if (!Followed(w, c)) return;
        c.Life ??= new Life(); c.Life.Wounds++;
        Note(w, c, "wound", $"Wounded {how}.");
        // it shows
        string key = "look:" + c.Id; string look = w.Cosmetics.TryGetValue(key, out var have) ? have : "";
        if (!look.Contains("scar=1")) w.Cosmetics[key] = look.Contains("scar=") ? look.Replace("scar=0", "scar=1").Replace("scar=-1", "scar=1") : look.Length > 0 ? look + ",scar=1" : "scar=1";
        if (c.Id == w.ProtagonistId) Mark(w, WoundedNowFlag);
    }

    public static string? RestRefusal(World w, Character? who)
    {
        if (who?.Alive != true) return "no such person";
        if ((who.Life?.RestedTurn ?? -1) >= w.Turn) return "once a year";
        return who.Health >= Cap(who) && who.Stress == 0 ? "you are as well as you can be" : null;
    }
    /// <summary>A season away from it all.</summary>
    public static void Rest(World w, Character who)
    {
        who.Life ??= new Life(); who.Life.RestedTurn = w.Turn;
        who.Health = Math.Min(Cap(who), who.Health + 8); who.Stress = Math.Max(0, who.Stress - 10);
        w.Log($"{who.Name} took a season away from it all.");
    }
    public static string? PhysicianRefusal(World w, Character? who) =>
        who?.Alive != true ? "no such person" : who.Purse < PhysicianCredits ? $"a physician is paid {Money.Show(PhysicianCredits)} from a purse, and this one holds {Money.Show(who.Purse)}: move coin in House, under Purses and the will" : who.Health >= Cap(who) && !who.Flags.Contains(IllChar) ? "there is nothing for them to treat" : null;
    /// <summary>The head sends their own physicians to someone of the house, and pays for it out of their own purse.</summary>
    public static string? SendRefusal(World w, Character? head, Character? who) =>
        head?.Alive != true || who?.Alive != true ? "no such person" : who.Id == head.Id ? "see your own physicians" : who.HouseId != head.HouseId ? "not of your house"
        : head.Purse < PhysicianCredits ? "your purse does not hold it" : who.Health >= Cap(who) && !who.Flags.Contains(IllChar) ? "there is nothing for them to treat" : null;
    public static void Send(World w, Character head, Character who)
    {
        head.Purse -= PhysicianCredits; who.Health = Math.Min(Cap(who), who.Health + 6); bool was = who.Flags.Remove(IllChar);
        RegardBook.Move(w, who.Id, head.Id, 8, RegardBook.Life);
        w.Log(was ? $"{head.Name} sent {Pronoun.His(head)} own physicians to {who.Name}, who was well again and did not forget it." : $"{head.Name} sent {Pronoun.His(head)} own physicians to {who.Name}, who was the better for it.");
    }
    public static void Physicians(World w, Character who)
    {
        who.Purse -= PhysicianCredits; who.Health = Math.Min(Cap(who), who.Health + 6);
        if (who.Flags.Remove(IllChar) && Followed(w, who)) w.Log($"{who.Name} was well again, under the physicians.");
    }

    // ---------------- the record ----------------

    /// <summary>A deed that shames: removed from office, convicted, a charge admitted. It costs renown, where an office held adds to it
    /// (persona playtest E15: "Was removed from office for taking money" was written as an office, and made its man the better known).</summary>
    public const string Disgrace = "disgrace";
    /// <summary>The house's last world lost (<see cref="FallenHouse"/>), and a death the head had arranged (docs/PERSONA_PLAYTEST.md, D10).</summary>
    public const string FallKind = "fall", BloodKind = "blood";

    private static int Weight(string kind) => kind switch
    {
        "head" => 10, "victory" => 8, "office" => 8, "fulfilled" => 6, "mastery" => 5, "adopted" => 5, "love" => 5, "wound" => 4, "venture" => 4, "retired" => 4,
        "rank" => 3, "wed" => 3, "took_in" => 3, "child" => 2, "friend" => 2, "failure" => -3, FallKind => -3, Disgrace => -5,
        "primus" or "banner" or "laurel" or "honours" or "passed" => 0,   // the Academy counts through AcademySystem.Laurels, for those whose lives are not written down too
        BloodKind => 0,   // known or not, a killing is no renown
        _ => 1
    };
    /// <summary>How much a deed matters to the record, good or ill: a full record lets go of the least of them first, so a fall or a
    /// failure is kept as long as a rise, and a killing as long as a victory (docs/PERSONA_PLAYTEST.md, D10).</summary>
    private static int Matters(string kind) => kind is BloodKind or FallKind ? 8 : Math.Abs(Weight(kind));

    /// <summary>Write something into the record of a life, if it is one of the lives that are kept.</summary>
    public static void Note(World w, Character? c, string kind, string text, string about = "")
    {
        if (c == null || !Followed(w, c)) return;
        c.Life ??= new Life(); c.Life.Deeds.Add(new Deed { Turn = w.YearOfRecord, Age = c.Age, Kind = kind, Text = text, About = about });   // a deed as the year turns is the year that ended's (round 2, B-02)
        if (c.Life.Deeds.Count > MaxDeeds) c.Life.Deeds.Remove(c.Life.Deeds.OrderBy(d => Matters(d.Kind)).ThenBy(d => d.Turn).First());
    }
    /// <summary>The record of a life, the newest first: by the year, then by the age it was done at (a birthday falls in the middle of a
    /// year's turn), then by the order it was written (docs/PERSONA_PLAYTEST.md, D10: the deeds stood 36, 36, 36, 37).</summary>
    public static List<Deed> Newest(Life? l) => l == null ? new List<Deed>()
        : l.Deeds.Select((d, i) => (d, i)).OrderByDescending(x => x.d.Turn).ThenByDescending(x => x.d.Age).ThenByDescending(x => x.i).Select(x => x.d).ToList();
    private static bool Once(Character c, string mark) { c.Life ??= new Life(); return c.Life.Marks.Add(mark); }
    /// <summary>Whether a kept life has not been marked with this yet, marking it now: a deed of its kind is written once. A life not yet
    /// begun is begun here, so the mark holds from the first time (round 4, the family player, R7: "At 51: had the year's returns across
    /// her desk. At 52: had the year's returns across her desk", the first year's mark lost with no record to keep it in).</summary>
    public static bool FirstTime(World w, Character? c, string mark) => c != null && Followed(w, c) && Once(c, mark);

    /// <summary>What a person is, apart from their house: how far they rose and what they did. 0 to 100.</summary>
    public static int Renown(Character c) => Math.Clamp(c.CareerRank * 5 + Math.Max(c.Life?.Deeds.Sum(d => Math.Max(0, Weight(d.Kind))) ?? 0, Known(c)) + (c.Life?.Deeds.Sum(d => Math.Min(0, Weight(d.Kind))) ?? 0)
        + AcademySystem.Laurels(c) * AcademySystem.RenownPerLaurel, 0, 100);
    /// <summary>What the Reach knows of a life whether or not it was written down: only the lives of the player's house are (<see cref="Followed"/>),
    /// so one of another house was "unknown" though consul twice, and their merit at a count the less (docs/LADDER.md, "Merit, and the abler
    /// candidate"). Each rung of the ladder and office of state held, each step of rank above the first, and each mastery of a skill (5, 7
    /// and 9), weighed as the record weighs them. A written life counts whichever is the more, its good deeds or this, and its failures
    /// and disgraces always (round 2, E15: a conviction costs renown).</summary>
    public static int Known(Character c)
    {
        int held = c.Cursus.Count + c.Flags.Count(f => f.StartsWith(AmbitionSystem.HeldPrefix, StringComparison.Ordinal) && !c.Cursus.Contains(f[AmbitionSystem.HeldPrefix.Length..]));
        int mastered = c.Skills.Values.Sum(v => (v >= 5 ? 1 : 0) + (v >= 7 ? 1 : 0) + (v >= 9 ? 1 : 0));
        return held * Weight("office") + Math.Max(0, c.CareerRank - 1) * Weight("rank") + mastered * Weight("mastery");
    }
    /// <summary>Renown in words, said of the person it belongs to: "known in his own circle", "known in her own circle", and "known in
    /// your own circle" of the player (docs/PERSONA_PLAYTEST.md, round 1, A-01: it said "their own" of every named man and woman).</summary>
    public static string RenownName(int renown, Character c, bool you = false) => RenownName(renown, you ? "your" : Pronoun.His(c));
    /// <summary>The same with the possessive given: "his", "her", "your", or "their" for no one in particular.</summary>
    public static string RenownName(int renown, string his) => renown >= 70 ? "known across the Reach" : renown >= 45 ? "a name people know" : renown >= 25 ? $"known in {his} own circle" : renown >= 10 ? "little known" : "unknown";

    /// <summary>The name they are known by, if their life has earned one. Given the world, "the Great" reads the present too: it is not
    /// said of the head of a house that holds no world (docs/PERSONA_PLAYTEST.md, D3).</summary>
    public static string Epithet(Character c, World? w = null)
    {
        var l = c.Life; if (l == null) return "";
        int victories = l.Deeds.Count(d => d.Kind == "victory"), ventures = l.Deeds.Count(d => d.Kind == "venture");
        if (victories >= 3) return "the Victorious";
        if (l.Wounds >= 2) return "the Scarred";
        if (c.NatureTraits.Contains("Just") && l.Deeds.Any(d => d.Kind == "office")) return "the Just";
        if (ventures >= 2) return "the Builder";
        if (l.Deeds.Count(d => d.Kind is "took_in" or "adopted") >= 2) return "the Open-Handed";
        if (Renown(c) >= 70 && !Fallen(w, c)) return "the Great";
        if (c.NatureTraits.Contains("Cruel") && Renown(c) >= 30) return "the Hard";
        if (c.Age >= 78) return "the Old";
        return "";
    }

    private static bool Fallen(World? w, Character c) => w != null && w.House(c.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == c.Id && Goals.WorldsHeld(w, h.Id) == 0;

    /// <summary>A step in the service said once: "went up a step after 4 years in command" and "rose to Fleet Admiral" written in the same
    /// year are one line, "rose to Fleet Admiral after 4 years in command" (the Old Lion playthrough, 2026-12-16: the graveside said both).</summary>
    public static List<Deed> OneLinePerStep(IEnumerable<Deed> deeds)
    {
        var list = deeds.ToList();
        foreach (var step in list.Where(d => d.Kind == "office" && d.Text.Contains("ent up a step", StringComparison.Ordinal)).ToList())
        {
            if (list.FirstOrDefault(r => r.Kind == "rank" && r.Age == step.Age && Math.Abs(r.Turn - step.Turn) <= 1 && r.Text.StartsWith("Rose to ", StringComparison.Ordinal)) is not { } rose) continue;
            string rank = rose.Text["Rose to ".Length..].TrimEnd('.');
            list.Remove(step);
            list[list.IndexOf(rose)] = new Deed { Turn = rose.Turn, Age = rose.Age, Kind = rose.Kind, About = rose.About,
                Text = step.Text.Replace("Went up a step", "Rose to " + rank, StringComparison.Ordinal).Replace("went up a step", "rose to " + rank, StringComparison.Ordinal) };
        }
        return list;
    }

    /// <summary>What is said over them, made from what they did.</summary>
    public static Funeral Eulogy(World w, Character c)
    {
        var house = w.House(c.HouseId); string epithet = Epithet(c, w); var lines = new List<string>(); var l = c.Life;
        int headed = l?.Deeds.Where(d => d.Kind == "head").Select(d => w.Turn - d.Turn).DefaultIfEmpty(-1).Max() ?? -1;
        lines.Add($"{c.Name}{(epithet.Length > 0 ? $", called {epithet}," : "")} is dead at {c.Age}{(headed > 0 ? $", head of {house?.Name} for {headed} year{(headed == 1 ? "" : "s")}" : "")}.");
        if (l != null)
            // deeds of the same age in one line ("At 61: sat as a judge. At 61: rose to Justice.", the Old Lion playthrough of 2026-12-17)
            foreach (var at in OneLinePerStep(l.Deeds.Where(d => d.Kind != "head")).OrderByDescending(d => Weight(d.Kind)).ThenBy(d => d.Turn).Take(3).OrderBy(d => d.Turn).GroupBy(d => d.Age))
                lines.Add($"At {at.Key}: {string.Join(", and ", at.Select(d => char.ToLowerInvariant(d.Text[0]) + d.Text[1..].TrimEnd('.')))}.");
        var spouse = DynastySystem.Spouse(w, c); var m = w.MarriageOf(c.Id);
        int children = w.Characters.Values.Count(k => k.Alive && (k.MotherId == c.Id || k.FatherId == c.Id || k.AdoptedById == c.Id));
        if (spouse != null && m != null) lines.Add(m.Warmth >= CourtshipSystem.WarmAt ? $"{spouse.Name} does not leave the grave until dark." : m.Estranged ? $"{spouse.Name} attends, and stands apart." : $"{spouse.Name} stands with the family.");
        if (children > 0) lines.Add(children == 1 ? "One child follows the bier." : $"{children} children follow the bier.");
        int renown = Renown(c);
        // a named person is he or she (docs/VISUAL_SYSTEM.md 1, rule 9): "they" only where the record does not say
        string he = c.Sex == "female" ? "she" : c.Sex == "male" ? "he" : "they", him = c.Sex == "female" ? "her" : c.Sex == "male" ? "him" : "them", his = c.Sex == "female" ? "hers" : c.Sex == "male" ? "his" : "theirs";
        lines.Add(c.NatureTraits.Contains("Honorable") ? $"Nobody present can remember a promise of {his} broken."
            : c.NatureTraits.Contains("Cruel") ? "Few weep, and those few carefully."
            : c.NatureTraits.Contains("Loyal") ? $"{char.ToUpperInvariant(he[0]) + he[1..]} never once left the house's side, and the house knows it."
            : c.NatureTraits.Contains("Just") ? $"People {he} ruled against have come to stand in the rain."
            : renown >= 45 ? "The street outside is full." : renown >= 15 ? $"The family is there, and some who served with {him}." : "It is a small funeral.");
        return new Funeral { Turn = w.Turn, PersonId = c.Id, Name = c.Name, Age = c.Age, Epithet = epithet, Lines = lines };
    }

    /// <summary>Someone has died. If they were of the house they are buried and spoken over; if they were an old friend or an old
    /// enemy of the head, that is felt. Called before the seat passes, while the house still knows whose it is.</summary>
    public static void Died(World w, Character c)
    {
        var p = w.Protagonist; if (p == null) return;
        if (c.HouseId == p.HouseId)
        {
            var f = Eulogy(w, c); w.Funerals.Add(f); while (w.Funerals.Count > 12) w.Funerals.RemoveAt(0);
            Mark(w, FuneralFlag); w.Log($"At the funeral of {c.Name}: {string.Join(" ", f.Lines.Skip(1).Take(2))}");
        }
        Presentation.YearMoments.NoteFoe(w, c);   // the head's chief enemy dead is a moment of the year (the persona playtest, B-04)
        Presentation.YearMoments.NoteFallen(w, c);   // a death that changes the player's world, or of one the head had a tie with, and why (round 2, B-01)
        // the head's mentor: the wing is gone with them, now, not at the next year's household (the family player: a dead mentor "has you
        // under his wing" for a year after)
        if (p.MentorId == c.Id && c.Id != p.Id)
        {
            p.MentorId = ""; Mark(w, HouseholdSystem.MentorDiedFlag);
            w.Log($"{c.Name}, who took {p.Name} under {Pronoun.His(c)} wing, was dead.");
        }
        // the spouse's parent, sibling or grandparent: told as the spouse takes it, under the family's news and opening the spouse on the
        // tree; a moment of the year when the head was close to the dead, and a report with a choice as the next year opens (round 3:
        // "kin deaths as moments for the spouse"). A head of a house is told the same, and the house's new head after (HeadSystem.Passed)
        if (c.Id != p.Id && Presentation.Ties.Grief(w, p, c) is { Length: > 0 } grief && DynastySystem.Spouse(w, p) is { } mourner)
        {
            w.Tell("info", grief, "dynasty:tree:" + mourner.Id, c.Id);
            Presentation.YearMoments.NoteMourned(w, p, mourner, c, grief);
            Mark(w, InLawDiedFlag); w.WorldFlags.Add(InLawDiedFlag + ":" + c.Id);
        }
        if (c.Id == p.Id || p.Life == null) return;
        // an old friend lost is written into the life with whom it was, for the year's moments (docs/EVENTS.md, "The big moments")
        if (p.Life.Friends.TryGetValue(c.Id, out int since) && w.Turn - since >= OldTieYears)
        { Mark(w, FriendDiedFlag); w.WorldFlags.Add(FriendDiedFlag + ":" + c.Id); p.Stress += 8; Note(w, p, "friend", $"Lost {c.Name}, a friend of {Counted.Years(w.Turn - since)}.", c.Id); }
        if (p.Life.Enemies.TryGetValue(c.Id, out int hated) && w.Turn - hated >= OldTieYears)
        {
            Mark(w, EnemyDiedFlag); w.WorldFlags.Add(EnemyDiedFlag + ":" + c.Id); Note(w, p, "friend", $"Outlived {c.Name}, an enemy of {Counted.Years(w.Turn - hated)}.", c.Id);   // with whom, for the life page's enemies
            // the dead was of the family of the player's own spouse: the news is told as that
            if (DynastySystem.Spouse(w, p) is { Alive: true } spouse && spouse.Id != c.Id && (spouse.HouseId == c.HouseId || spouse.BornHouseId == c.HouseId)) Mark(w, EnemyInLawFlag);
        }
        p.Life.Friends.Remove(c.Id); p.Life.Enemies.Remove(c.Id);
    }

    // ---------------- retirement ----------------

    public static string? RetireRefusal(World w, Character? head)
    {
        if (head?.Alive != true || head.Id != w.ProtagonistId) return "not yours to lay down";
        if (head.Age < RetireAge && head.Health >= Frail) return $"not before {RetireAge}, unless your health fails";
        var heir = DynastySystem.FindHeir(w, head);
        return heir == null ? "there is nobody to hand it to" : heir.Age < Adult ? $"{heir.Name} is not of age" : null;
    }

    /// <summary>Lay the house down in life. The heir has it; the old head stays on as its elder, and teaches the new one.</summary>
    public static void Retire(World w, Character head)
    {
        var heir = DynastySystem.FindHeir(w, head)!; var house = w.House(head.HouseId);
        Note(w, head, "retired", $"Laid down the headship of {house?.Name} in life, to {heir.Name}.");
        DynastySystem.HandOver(w, heir);
        head.Flags.Add(RetiredChar); heir.MentorId = head.Id; heir.JoinedTurn = w.Turn; if (house != null) { LegitimacyBook.Move(w, house, 2, LegitimacyBook.Family, "The head laid the house down in life"); if (house.NamedHeirId == heir.Id) house.NamedHeirId = ""; }
        foreach (var (a, b) in new[] { (heir.Id, head.Id), (head.Id, heir.Id) }) { RegardBook.Move(w, a, b, 10, RegardBook.Life); }
        Mark(w, RetiredNowFlag);
    }

    // ---------------- the year ----------------

    public static void Tick(World w, Data.ContentDatabase? content = null)
    {
        foreach (var f in TickFlags) w.WorldFlags.Remove(f);
        // news of a death is news for the one year after it, when the year's moments have told it: a report of it two years on brings in
        // "the notice" of a death the house has long known (the Imperial Court playthrough, 2026-12-17: "The Enemy Is Dead" in year 18, of
        // an enemy whose death was told in year 16)
        foreach (var f in DeedFlags) if (w.WorldFlags.Contains(f) && w.Counter("mark:" + f) < w.Turn - (DeathNews.Contains(f) ? 0 : 1)) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        if (!w.WorldFlags.Contains(EnemyDiedFlag)) w.WorldFlags.RemoveWhere(f => f.StartsWith(EnemyDiedFlag + ":", StringComparison.Ordinal));   // whose death it was goes with the news of it
        if (!w.WorldFlags.Contains(InLawDiedFlag)) w.WorldFlags.RemoveWhere(f => f.StartsWith(InLawDiedFlag + ":", StringComparison.Ordinal));
        if (!w.WorldFlags.Contains(FriendDiedFlag)) w.WorldFlags.RemoveWhere(f => f.StartsWith(FriendDiedFlag + ":", StringComparison.Ordinal));
        var p = w.Protagonist; var house = p != null ? w.House(p.HouseId) : null;
        var officers = w.Offices.Select(o => o.CharacterId).ToHashSet();

        foreach (var c in w.LivingCharacters().Where(c => c.Age >= Adult).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            bool ours = house != null && c.HouseId == house.Id; int cap = Cap(c); bool wasIll = c.Flags.Contains(IllChar);
            if (c.Health > cap) c.Health = cap;
            if (c.Stress >= 70) c.Health -= 3;
            // illness comes more often with age and to those already low
            int chance = Math.Max(1, (c.Age - 30) / 4 + AttributeSystem.IllnessShift(c)) + (c.Health < 50 ? 6 : 0);
            if (!wasIll && Hash(c.Id + ":ill:" + w.Turn) % 100 < chance)
            {
                c.Flags.Add(IllChar); c.Health -= 12; if (ours) CourtSystem.Eases(w, c); if (ours) { w.Log($"{c.Name} was ill."); w.Tell("warn", $"{c.Name} is ill. A physician can be sent for from your own purse", "dynasty", c.Id); }
            }
            else if (wasIll)
            {
                // one of the house with money of their own sends for the physicians without being told
                if (ours && CourtSystem.Treats(w, c)) { }   // the house's own physician, who is paid by the year and not by the visit
                else if (ours && c.Id != p!.Id && c.Purse >= PhysicianCredits) Physicians(w, c);
                else if (c.Health >= 45 || Hash(c.Id + ":mend:" + w.Turn) % 3 == 0) { c.Flags.Remove(IllChar); if (ours) w.Log($"{c.Name} was well again."); }
                else c.Health -= 4;
            }
            else if (c.Stress < 50) c.Health = Math.Min(cap, c.Health + 3);
            c.Health = Math.Clamp(c.Health, 1, cap);   // the house's physician heals no one past what the age allows
            if (c.Health >= Math.Min(cap, 70)) c.Flags.Remove(WoundedChar);

            // the frail, and the old of the house, lay their work down
            bool frail = c.Health < Frail; if (frail) c.Flags.Add(FrailChar); else c.Flags.Remove(FrailChar);
            if (frail || (ours && c.Id != p!.Id && c.Age >= KinRetireAge))
            {
                bool laidDown = false;
                if (ServiceSystem.Held(w, c) != null) { ServiceSystem.Leave(w, c, frail ? $"{c.Name} was too frail for the sea" : $"{c.Name} had laid down {Pronoun.His(c)} work, full of years"); laidDown = true; }   // a command by service ends with its reason told (docs/MILITARY.md)
                foreach (var fl in w.Fleets.Values.Where(x => x.AdmiralId == c.Id).OrderBy(x => x.Id, StringComparer.Ordinal))
                {
                    fl.AdmiralId = ""; laidDown = true;
                    // the head's own command is never let go without a word (persona playtest, round 2, F-12: "No line said why")
                    if (c.Id == p?.Id && fl.OwnerId == c.HouseId) w.Tell("warn", $"Your health will not bear the sea: you lay down the command of {fl.Name}, which has no admiral until you name one.", "military", fl.Id);
                }
                foreach (var fl in w.Fleets.Values.Where(x => x.CaptainId == c.Id)) { fl.CaptainId = ""; laidDown = true; }   // and a captaincy with it
                if (ours && c.Id != p!.Id)
                {
                    foreach (var d in house!.Duties.Where(d => d.HolderId == c.Id).ToList()) { house.Duties.Remove(d); laidDown = true; }
                    foreach (var h in w.Holdings.Values.Where(h => h.OwnerId == house.Id && h.GovernorId == c.Id))
                    {
                        h.GovernorId = ""; laidDown = true;
                        // a seat is not let go without a word (the price trend, 2026-12-24: "seat vacated silently, no word why")
                        w.Tell("info", $"{c.Name} has given up the government of {h.Name}, {(frail ? $"{Pronoun.His(c)} health gone" : "full of years")}. It has no governor until you name one", "planets", c.Id);
                    }
                    if (laidDown || !frail) { if (c.Flags.Add(RetiredChar)) { Note(w, c, "retired", frail ? $"Laid down {Pronoun.His(c)} work, {Pronoun.His(c)} health gone." : $"Laid down {Pronoun.His(c)} work, full of years."); w.Log($"{c.Name} laid down {Pronoun.His(c)} work."); } }
                }
            }

            if (!ours) continue;
            // the record: what can be seen to have changed since last year
            if (c.CareerTrack.Length > 0 && c.CareerRank > 0 && Once(c, "rank:" + c.CareerRank) && c.Life!.Marks.Count(m => !m.StartsWith("level:", StringComparison.Ordinal)) > 1)   // a level of a skill had is not a look at the life (EducationSystem.LevelMark)
                Note(w, c, "rank", $"Rose to {content?.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era) ?? $"rank {c.CareerRank}"}.");
            if (officers.Contains(c.Id) && Once(c, "office:" + w.Offices.First(o => o.CharacterId == c.Id).OfficeId)) Note(w, c, "office", "Took an office of state.");
            foreach (int at in new[] { 5, 7, 9 })
                foreach (var kv in c.Skills.Where(kv => kv.Value >= at).OrderBy(kv => kv.Key, StringComparer.Ordinal))
                    if (Once(c, $"skill:{kv.Key}:{at}")) Note(w, c, "mastery", $"Became {EducationSystem.LevelName(at)} in {kv.Key}.");
        }

        if (p is not { Alive: true } || house == null) return;
        p.Life ??= new Life();
        // ties that last: who has thought well, or ill, of the head for years. Only the grown are entered on the record by what they think;
        // one under age already on it (an enmity handed down to a child who leads another house, docs/LIFE.md) is let go by the same rule
        // the spouse is the spouse, not an old friend, though of another house (the Institute playthrough of 2026-12-17: the Empress the head
        // had married was "your friend" on a card)
        string spouseId = DynastySystem.Spouse(w, p)?.Id ?? "";
        foreach (var o in w.LivingCharacters().Where(o => o.Id != p.Id && (o.Age >= Adult || p.Life.Friends.ContainsKey(o.Id) || p.Life.Enemies.ContainsKey(o.Id))).OrderBy(o => o.Id, StringComparer.Ordinal))
        {
            int d = w.GetRelationship(o.Id, p.Id)?.Disposition ?? 0; bool kin = o.HouseId == p.HouseId || o.Id == spouseId;
            if (o.Id == spouseId) p.Life.Friends.Remove(o.Id);
            if (o.Age < Adult) { if (d < FriendAt - 15) p.Life.Friends.Remove(o.Id); if (d > EnemyAt + 15) p.Life.Enemies.Remove(o.Id); }
            else if (d >= FriendAt && !kin) { p.Life.Friends.TryAdd(o.Id, w.Turn); p.Life.Enemies.Remove(o.Id); }
            else if (d <= EnemyAt) { p.Life.Enemies.TryAdd(o.Id, w.Turn); p.Life.Friends.Remove(o.Id); }
            else { if (d < FriendAt - 15) p.Life.Friends.Remove(o.Id); if (d > EnemyAt + 15) p.Life.Enemies.Remove(o.Id); }
            o.Flags.Remove(OldFriendChar); o.Flags.Remove(OldEnemyChar);
        }
        foreach (var id in p.Life.Friends.Keys.Concat(p.Life.Enemies.Keys).Where(id => w.Char(id) is not { Alive: true }).ToList()) { p.Life.Friends.Remove(id); p.Life.Enemies.Remove(id); }
        foreach (var (id, since) in p.Life.Friends.Where(kv => w.Turn - kv.Value >= OldTieYears).OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var o = w.Char(id)!; o.Flags.Add(OldFriendChar); w.WorldFlags.Add(OldFriendFlag);
            if ((w.GetRelationship(id, p.Id)?.Disposition ?? 0) < 80) RegardBook.Move(w, id, p.Id, 1, RegardBook.OldFriend);   // it deepens
            if (Once(p, "friend:" + id)) Note(w, p, "friend", $"Had been friends with {o.Name} of {w.House(o.HouseId)?.Name} for {Counted.Word(OldTieYears)} years.");   // begun with its verb, for the chronicle to put the name before (round 4)
            _ = since;
        }
        foreach (var (id, _) in p.Life.Enemies.Where(kv => w.Turn - kv.Value >= OldTieYears).OrderBy(kv => kv.Key, StringComparer.Ordinal)) { w.Char(id)!.Flags.Add(OldEnemyChar); w.WorldFlags.Add(OldEnemyFlag); }

        if (p.Flags.Contains(IllChar)) w.WorldFlags.Add(IllFlag);
        if (p.Health < Frail) w.WorldFlags.Add(FrailFlag); else if (p.Health < Sound) w.WorldFlags.Add(AilingFlag);
        if (w.LivingCharacters().Any(c => c.HouseId == house.Id && c.Id != p.Id && c.Flags.Contains(RetiredChar) && p.MentorId == c.Id)) w.WorldFlags.Add(ElderFlag);
        Elder(w, p, house);
    }

    // ---------------- the elder's year, and what old ties are worth at the count ----------------

    public const string ElderPeaceFlag = "elder_made_peace", PeaceMadeChar = "reconciled_by_the_elder", PeacemakerChar = "made_the_peace";
    public const int ElderPeace = 6, ElderEases = 6, ElderSpeaks = 3, QuarrelAt = -20, TieVoteHead = 2, TieVoteOther = 1, TieVotesMax = 6;

    /// <summary>The one who laid the house down in life and is still of it.</summary>
    public static Character? ElderOf(World w, House house) =>
        w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Flags.Contains(RetiredChar) && c.Id != w.ProtagonistId).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>An elder is not idle (docs/LIFE.md). Those who were their friends for years are still the house's friends while
    /// they live. And each year, unless they are too unwell, they do one thing nobody asked for: sit two of the house down who are
    /// at odds; or take some of the weight off a head who is carrying too much; or speak for the new head to someone who still
    /// thinks well of the old one.</summary>
    private static void Elder(World w, Character p, House house)
    {
        if (!w.HasFlag(ElderPeaceFlag)) foreach (var c in w.Characters.Values) { c.Flags.Remove(PeaceMadeChar); c.Flags.Remove(PeacemakerChar); }
        var e = ElderOf(w, house); if (e == null) return;
        e.Life ??= new Life();
        foreach (var id in e.Life.Friends.Keys.Where(id => w.Char(id) is not { Alive: true }).ToList()) e.Life.Friends.Remove(id);
        foreach (var (id, since) in e.Life.Friends.Where(kv => w.Turn - kv.Value >= OldTieYears).OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var o = w.Char(id)!; if (o.HouseId == house.Id || p.Life!.Enemies.ContainsKey(id)) continue;
            o.Flags.Add(OldFriendChar); w.WorldFlags.Add(OldFriendFlag); _ = since;
        }
        string asked = e.Life.Asked; e.Life.Asked = "";
        if (e.Flags.Contains(IllChar) || e.Health < Frail) { e.Life.Counsel = "Too unwell this year to do more than be there."; return; }
        int Reg(Character a, Character b) => w.GetRelationship(a.Id, b.Id)?.Disposition ?? 0;
        // what was asked is done first, and done with a will; then whatever else most wants doing
        bool Peace(int more)
        {
            // two of the house besides the head: a quarrel of the head's own is the head's to mend, and the head is asked after what the
            // elder made of two others (round 4, the family player, W40: the card names both, and the elder by what they are to you)
            var grown = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= Adult && c.Id != e.Id && c.Id != p.Id).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
            foreach (var a in grown)
                foreach (var b in grown.Where(b => string.CompareOrdinal(a.Id, b.Id) < 0))
                {
                    if (Math.Min(Reg(a, b), Reg(b, a)) > QuarrelAt) continue;
                    foreach (var (x, y) in new[] { (a, b), (b, a) }) { RegardBook.Move(w, x.Id, y.Id, ElderPeace + more, RegardBook.Life); }
                    a.Flags.Add(PeaceMadeChar); b.Flags.Add(PeaceMadeChar); e.Flags.Add(PeacemakerChar); Mark(w, ElderPeaceFlag);
                    e.Life!.Counsel = $"Sat {a.Name} and {b.Name} down together. It is better between them than it was."; SatDown(w, e, a, b); return true;
                }
            return false;
        }
        bool Ease(int more, int from)
        {
            if (p.Stress < from) return false;
            p.Stress = Math.Max(0, p.Stress - ElderEases - more); e.Life!.Counsel = $"Took some of the work off {p.Name}'s desk."; return true;
        }
        bool Speak(int more)
        {
            var friend = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => Economy.HeadOf(w, h))
                .Where(o => o is { Alive: true } && Reg(o, e) >= 30 && Reg(o, p) < 60).OrderByDescending(o => Reg(o!, e)).ThenBy(o => o!.Id, StringComparer.Ordinal).FirstOrDefault();
            if (friend == null) return false;
            RegardBook.Move(w, friend.Id, p.Id, ElderSpeaks + more, RegardBook.Life);
            e.Life!.Counsel = $"Spoke for {p.Name} to {friend.Name} of {w.House(friend.HouseId)?.Name}, who still thinks well of the old head."; return true;
        }
        if (asked == AskPeace && Peace(AskedMore) || asked == AskEase && Ease(AskedMore, 1) || asked == AskSpeak && Speak(AskedMore)) { e.Life.Counsel += " You had asked it."; return; }
        if (Peace(0) || Ease(0, 50) || Speak(0)) { if (asked.Length > 0) e.Life.Counsel += " What you asked could not be done this year."; return; }
        e.Life.Counsel = asked.Length > 0 ? "What you asked could not be done this year, and nothing else wanted doing." : $"Kept {Pronoun.His(e)} own counsel this year.";
    }

    public const string AskPeace = "peace", AskEase = "ease", AskSpeak = "speak"; public const int AskedMore = 2;
    /// <summary>The head asks the elder for one thing this year. It is the elder's to do, and one who thinks ill of the head
    /// keeps their own counsel.</summary>
    public static string? AskElderRefusal(World w, Character? head, string what)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of the house asks it";
        if (what is not (AskPeace or AskEase or AskSpeak)) return "no such thing to ask";
        var e = ElderOf(w, house); if (e == null) return "the house has no elder";
        if (e.Flags.Contains(IllChar) || e.Health < Frail) return $"{e.Name} is too unwell to be asked";
        if ((w.GetRelationship(e.Id, head.Id)?.Disposition ?? 0) < 0) return $"{e.Name} {Pronoun.Verb(e, "keep", "keeps")} {Pronoun.His(e)} own counsel where you are concerned";
        return e.Life?.Asked == what ? "you have asked it" : null;
    }
    public static void AskElder(World w, Character head, string what)
    {
        var e = ElderOf(w, w.House(head.HouseId)!)!; e.Life ??= new Life(); e.Life.Asked = what;
        w.Log($"{head.Name} asked {e.Name} to {(what == AskPeace ? "make peace in the house" : what == AskEase ? "take some of the work" : "speak for the house where the old name still counts")}.");
    }

    /// <summary>Old ties at the count (docs/LIFE.md): those who have been the head's friends for years canvass for the people of
    /// the house, and old enemies against them. A head of a house counts for two.</summary>
    public static int TieVotes(World w, string houseId)
    {
        var p = w.Protagonist; if (p is not { Alive: true } || p.HouseId != houseId) return 0;
        int v = 0;
        foreach (var c in w.LivingCharacters())
        {
            int tie = c.Flags.Contains(OldFriendChar) ? 1 : c.Flags.Contains(OldEnemyChar) ? -1 : 0; if (tie == 0 || c.HouseId == houseId) continue;
            v += tie * (w.House(c.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == c.Id ? TieVoteHead : TieVoteOther);
        }
        return Math.Clamp(v, -TieVotesMax, TieVotesMax);
    }
}
