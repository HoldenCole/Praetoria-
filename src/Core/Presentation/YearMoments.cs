using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>Somebody in a moment of the year: whose face it is, and what is said under it ("your wife", "head of House Vey").</summary>
public sealed record MomentFace(string Id, string Says);

/// <summary>
/// One moment of the year for the player's line (<see cref="YearMoments"/>): what kind it is and how much it weighs, the words of its
/// card (a kicker, a title, one line of prose, one button and its glyph), who stands in it (the large plate, or the couple, in
/// <see cref="Lead"/>; the family around in <see cref="Around"/>), the house on the other side of it when there is one (its arms
/// stand in where it has no face), and the line the year in brief keeps of it: the subject that line is about, its section, its
/// tone and where it opens. The painting behind it is the kind's (<see cref="SceneArt.ForMoment"/>).
/// </summary>
public sealed record Moment(string Kind, string Key, int Weight, string Kicker, string Title, string Text, string Button, string Icon,
    IReadOnlyList<MomentFace> Lead, IReadOnlyList<MomentFace> Around, string House, string Subject, string Section, string Tone, string Line, string Target)
{
    private readonly string? _scene;
    /// <summary>The painting the card stands on: one of <see cref="SceneArt.Scenes"/>, the kind's first unless the year's moments chose
    /// another of its variants (<see cref="SceneArt.Variants"/>), so no kind shows the same painting twice running.</summary>
    public string Scene { get => _scene ?? SceneArt.ForMoment(Kind); init => _scene = value; }
    /// <summary>Why it happened, in a written sentence or two drawn from what the game knows (the regard book's biggest reason, the
    /// war's cause, the vote): the card's main words, before the figures of <see cref="Text"/> (docs/EVENTS.md, "The moments' words").</summary>
    public string Why { get; init; } = "";
    /// <summary>The closing line, from the kind's pool (<see cref="MomentWords"/>), never the same twice in a game while the pool lasts.</summary>
    public string Close { get; init; } = "";
    /// <summary>The pool the closing line is drawn from, where it is not the kind's own: a war won cheaply or dearly, the march on the
    /// capital (round 2, H-16: "It was a costly one" for a war that cost 600 credits).</summary>
    public string CloseFrom { get; init; } = "";
    /// <summary>Which moment of its kind this is in the game, from nought: it picks the painting and the closing line.</summary>
    public int Nth { get; init; }
    /// <summary>When it happened, for the order of the cards within one story (a war won before the war that follows it): the turn
    /// times ten and a step within it; nought where it does not matter.</summary>
    public int When { get; init; }
    /// <summary>Where the deed stands in the chronicle (its line's place in <see cref="World.History"/>, from one), for the cards of a year in
    /// the order their deeds happened (the persona loop, round 2, B-03); nought where it is not known.</summary>
    public int Seq { get; init; }
    /// <summary>The colours the card stands in where they are not the player's house's (a bench's, B-17); "" for the house's own.</summary>
    public string Accent { get; init; } = "";
    /// <summary>The figures under the card's words, as a small row (B-04: "the stat line becomes a small row of figures"); the sentence of
    /// <see cref="Text"/> opens from an (i) beside it. Empty where the card has none.</summary>
    public IReadOnlyList<MomentFigure> Figures { get; init; } = Array.Empty<MomentFigure>();
    /// <summary>The arms of <see cref="House"/> stand beside the one it is about (a rank risen: the head and the house's arms).</summary>
    public bool Arms { get; init; }
    /// <summary>Ill news: the line of it in the year in brief is grave by the moment's weight, and may stand in the red band.</summary>
    public bool Bad => Tone == "warn";
    /// <summary>The seat passing at a head's death is staged by the succession screen, not by a card of its own.</summary>
    public bool Staged => Kind == YearMoments.Succession;
}

/// <summary>
/// The biggest moments of a year in the life of the player's line, made a moment on the screen instead of a line in a list
/// (docs/VISUAL_SYSTEM.md, "The year's moments"; docs/WEB_CLIENT.md, "After End Year"). Read as a year opens, from what the year
/// that has just ended recorded, the way the year in brief finds it: the deaths of the house (and the seat passing), the newborn,
/// the weddings, the young come of age, the wars declared, the sieges laid, the worlds and the seat lost, the rank, the suits and
/// the charges. Only those of the main line are moments: the head, the spouse, the heir, the children, the parents and the
/// siblings, and the house itself; the rest stay lines. The heaviest first, a death in the main line before anything else; the
/// client opens <see cref="MaxCards"/> of them at most, one at a time, before the year in brief. Read only; no dice.
/// </summary>
public static partial class YearMoments
{
    public const string Succession = "succession", Death = "death", Birth = "birth", Marriage = "marriage", OfAge = "of_age",
        War = "war", Battle = "battle", Siege = "siege", WorldLost = "world_lost", SeatLost = "seat_lost", RankLost = "rank_lost", Suit = "suit",
        PeaceBroken = "peace_broken", WorldWon = "world_won", HouseAim = "house_aim";
    /// <summary>Every kind, in the order a tie in weight is broken (the big moments of YearMoments.Big.cs among them).</summary>
    public static readonly string[] Kinds = { Succession, Death, Mourned, Reign, Knife, War, PeaceBroken, WarLost, WarWon, WarOver, Battle, SeatLost, WorldWon, Fallen, Consul, RankWon, BenchLed, Promoted, Act, Marriage, Enemy, Ambition,
        Birth, RankLost, WorldLost, Friend, Election, Verdict, Siege, Suit, OfAge };
    /// <summary>At most this many moments of a year are opened as cards; the rest stay lines in the year in brief.</summary>
    public const int MaxCards = 3;

    /// <summary>What each moment weighs: a death in the main line first, then the house's own ill fortune and its births and weddings. A child
    /// of your own is a card, as your own wedding is (the persona round, the strategy veteran: "I opened the Dynasty tree and found I have a
    /// SON ... born in year 4, and nothing told me"); a grandchild stays a notice and a line in the year in brief.</summary>
    public const int HeadDies = 100, SpouseDies = 96, HeirDies = 95, ChildDies = 94, ParentDies = 92, SiblingDies = 88,
        WarDeclared = 84, GreatSeatLost = 82, LastWorldLost = 82, ChildBorn = 82, RankFalls = 78, WorldTaken = 76, HeadWeds = 82, WorldGained = 86, StationGained = 74,
        GrandchildBorn = 72, BattleLost = 70, ProvinceLost = 68, ChildWeds = 66, Besieged = 64, BattleWon = 62, HeadCharged = 60, Sued = 58,
        HeadOfAge = 56, HeirOfAge = 54, ChildOfAge = 50;

    /// <summary>The moments of the year that has just ended (the world is at the start of the next), the heaviest first.</summary>
    public static List<Moment> For(World w, ContentDatabase content)
    {
        var list = new List<Moment>();
        var head = w.Protagonist; var house = head != null ? w.House(head.HouseId) : null;
        if (head == null || house == null || w.InAcademy || w.IsDynastyDead || w.Turn <= 1) return list;
        int year = w.Turn - 1;
        Deaths(w, head, house, year, list);
        Court(w, head, house, year, list);   // the new reign, after the death that made it (YearMoments.Court.cs; round 2, F-06)
        Births(w, head, house, list);
        Weddings(w, head, house, year, list);
        OfAgeNow(w, content, head, house, list);
        Wars(w, head, house, year, list);
        Battles(w, head, house, list);
        Sieges(w, head, house, list);
        Losses(w, head, house, list);
        Gains(w, head, house, list);
        Rank(w, content, head, house, year, list);
        Courts(w, head, house, year, list);
        Big(w, content, head, house, year, list);   // the knives, a friend lost, the count, the verdicts, a war ended (YearMoments.Big.cs)
        Real(w, content, head, house, year, list);   // the consulship, your own motion carried, your chief enemy dead, your ambition won (YearMoments.Real.cs)
        People(w, content, head, house, year, list);   // a death that changes your world, a bench's lead won (YearMoments.People.cs)
        var ordered = list.DistinctBy(m => m.Key).OrderByDescending(m => m.Weight).ThenBy(m => Array.IndexOf(Kinds, m.Kind)).ThenBy(m => m.Key, StringComparer.Ordinal).ToList();
        return Dress(w, InStoryOrder(ordered));   // one story's cards in the order it happened; each its painting and its closing line
    }

    /// <summary>The moments the client opens as cards: the heaviest <see cref="MaxCards"/>. The seat passing is among them when it
    /// is one, and the succession screen stages it.</summary>
    /// <summary>The weight from which a moment is a card that stands in front after End Year (docs/WEB_CLIENT.md, "After End Year"): a death
    /// in the close family, war declared on the house, the great seat or the last world lost. Anything lighter (a birth, a wedding, coming of
    /// age, a battle, a charge) is a notice in the corner and a line in the year in brief: the game does not stop the player for it.</summary>
    public const int CardAt = LastWorldLost;   // not WarDeclared, which left the great seat and the last world lost as lines (docs/PERSONA_PLAYTEST.md, D2)
    public static List<Moment> Cards(World w, ContentDatabase content) => FamilyFirst(InDeedOrder(For(w, content).Where(m => m.Weight >= CardAt).Take(MaxCards).ToList()));

    /// <summary>The family's cards before the rest (round 4, dynast C8: "Vera's death came second, behind the death of a consul who hardly
    /// knew your name"): the seat passing, then a death in the family or among those the head mourns with, then the others, each part
    /// in the order <see cref="InDeedOrder"/> gave it.</summary>
    public static List<Moment> FamilyFirst(List<Moment> cards) =>
        cards.OrderBy(m => m.Kind == Succession ? 0 : m.Kind is Death or Mourned ? 1 : 2).ToList();

    /// <summary>The cards of a year in the order their deeds happened (the persona loop, round 2, B-03: "the vengeance was shown before the
    /// murder it avenged"): those whose deed the chronicle dates (<see cref="Moment.Seq"/>) take the places they hold among the heaviest in the
    /// order of the chronicle, so a deed that answers another comes after it; the rest keep their places.</summary>
    public static List<Moment> InDeedOrder(List<Moment> cards)
    {
        var at = cards.Select((m, i) => (m, i)).Where(x => x.m.Seq > 0).Select(x => x.i).ToList();
        var told = cards.Where(m => m.Seq > 0).OrderBy(m => m.Seq).ToList();
        for (int i = 0; i < at.Count; i++) cards[at[i]] = told[i];
        return cards;
    }

    // ---------------- the deaths ----------------

    /// <summary>The people whose deaths in the year still running will stand on a card when it is told (Notices.Carded: one notice for one
    /// event). A death is dated with the year it is written under and told once, then (round 2, B-02).</summary>
    public static IEnumerable<string> CardedToCome(World w)
    {
        if (w.Protagonist is not { } head || w.House(head.HouseId) is not { } house) return Array.Empty<string>();
        var list = new List<Moment>(); Deaths(w, head, house, w.YearOfRecord, list);
        return list.Where(m => m.Weight >= CardAt && m.Subject.Length > 0).Select(m => m.Subject).ToList();
    }

    private static void Deaths(World w, Character head, House house, int year, List<Moment> list)
    {
        // the head who died in the year: the succession screen is this moment's card
        foreach (var s in w.Successions.Where(s => s.Turn == year && s.HeirId == head.Id && s.Cause == "death"))
        {
            if (w.Char(s.DeceasedId) is not { } old) continue;
            list.Add(new Moment(Succession, "succession:" + old.Id, HeadDies, "In mourning", "The seat passes",
                $"{old.Name} died at {s.DeceasedAge}, head of {house.Name}. You are head of the house now.", "Take up the name", "laurels",
                new[] { new MomentFace(old.Id, Join(Tie(w, head, old), "head of the house", $"died at {s.DeceasedAge}")) }, new[] { new MomentFace(head.Id, "you · head now") }, "",
                old.Id, YearInBrief.Family, "warn", $"{old.Name}, head of the house, died at {s.DeceasedAge}. You are head now.", "dynasty:tree"));
        }
        foreach (var d in w.Deaths.Where(d => d.Turn == year && !d.Head))   // dated with the year it is written under: told once, in its year (round 2, B-02); the head's is the seat's passing above
        {
            if (w.Char(d.PersonId) is not { Alive: false } c) continue;
            bool spouse = Wed(w, head, c), child = ChildOf(c, head), parent = ChildOf(head, c), sibling = Siblings(head, c), elder = FormerHead(c);
            // kin a start wrote down only as of the head's blood (a brother with no parents on the record): as close as a sibling
            bool blood = !spouse && !child && !parent && !sibling && w.GetRelationship(head.Id, c.Id)?.Bond == BondType.Blood;
            int weight = spouse ? SpouseDies : d.Heir ? HeirDies : child ? ChildDies : parent || elder ? ParentDies : sibling || blood ? SiblingDies : 0;
            if (weight == 0) continue;   // a cousin, a niece, one married into a son's family: a line in the year in brief
            string tie = Tie(w, head, c), how = Gendered(d.How, c);
            string title = spouse ? $"Your {(F(c) ? "wife" : "husband")} is dead"
                : child && d.Heir ? $"Your {(F(c) ? "daughter" : "son")} and heir is dead"
                : d.Heir ? "Your heir is dead"
                : tie.StartsWith("your ", StringComparison.Ordinal) ? $"{Cap(tie)} is dead"
                : elder ? "The old head is dead"
                : $"{c.Name} is dead";
            var next = DynastySystem.FindHeir(w, head);
            // the years of a marriage are known: one the world opened with is dated from before their children (CourtshipSystem.WedBefore);
            // a save from before that dated it the year the world opened (0), and it is not counted from there
            // the record of a marriage goes with the death, as the year turns, and the year it was made is kept (the Old Lion playthrough
            // of 2026-12-17, where the card fell through to the graveside's last line, and the funeral's report said it again)
            int wed = w.Marriages.FirstOrDefault(m => m.Has(c.Id) && m.Has(head.Id) && m.Since != 0)?.Since
                ?? w.Counter(CourtshipSystem.WedSinceKey(c.Id));
            string more = d.Heir ? (next != null ? $" {Cap(He(c))} was your heir, and {next.Name} is now." : $" {Cap(He(c))} was your heir, and nobody stands after {Him(c)}.")
                : spouse && wed != 0 ? (year - wed > 0 ? $" You were married {Counted.Years(year - wed)}." : " You were married this year.")
                : elder ? $" {Cap(He(c))} was head of the house before you."
                : w.Funerals.LastOrDefault(f => f.PersonId == c.Id)?.Lines.LastOrDefault() is { Length: > 0 } last ? " " + last : "";
            more += KnifeSays(w, c, year);   // a death by a knife says whose it was, or that nothing is proven
            // the family around the bier: you, then their husband or wife, their parents and their children, those living
            var around = new List<Character> { head };
            if (DynastySystem.Spouse(w, c) is { } theirs) around.Add(theirs);
            around.AddRange(Parents(c).Select(w.Char).Where(x => x is { Alive: true }).Select(x => x!));
            around.AddRange(w.LivingCharacters().Where(k => ChildOf(k, c)).OrderByDescending(k => k.Age).ThenBy(k => k.Id, StringComparer.Ordinal));
            list.Add(new Moment(Death, "death:" + c.Id, weight, "In mourning", title,
                $"{c.Name} died at {d.Age}{(how.Length > 0 ? ", " + how : "")}.{more}", "Mourn " + Him(c), "candle-light",
                new[] { new MomentFace(c.Id, Join(tie, $"died at {d.Age}")) }, Mourners(w, head, around, c), "",
                c.Id, YearInBrief.Family, "warn", $"{c.Name} died at {d.Age}.", "dynasty:dead") { Seq = DiedSeq(w, c) });
        }
    }

    // ---------------- the newborn ----------------

    private static void Births(World w, Character head, House house, List<Moment> list)
    {
        var heir = DynastySystem.FindHeir(w, head); var line = DynastySystem.Line(w, head);
        // your own child is told whichever house it is born into: a child of a marriage into another house takes that house (the persona round,
        // the Paradox player: "Two of my children were never announced when they were born; I discovered them years later")
        foreach (var c in w.LivingCharacters().Where(c => c.Age == 0 && (c.HouseId == house.Id || c.FatherId == head.Id || c.MotherId == head.Id) && c.Id != head.Id).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            var parents = new[] { w.Char(c.FatherId), w.Char(c.MotherId) }.Where(x => x != null).Select(x => x!).ToList();
            bool own = parents.Any(x => x.Id == head.Id), grand = parents.Any(x => ChildOf(x, head)), heirs = heir != null && heir.Id != c.Id && parents.Any(x => x.Id == heir.Id);
            if (!own && !grand && !heirs) continue;   // born to a cousin of the house: a line in the year in brief
            string tie = Tie(w, head, c), noun = tie.StartsWith("your ", StringComparison.Ordinal) && tie.IndexOf(' ', 5) < 0 ? tie[5..] : "child";
            int place = line.FindIndex(x => x.Id == c.Id) + 1;
            string where = place == 1 ? ", and is your heir" : place > 1 ? $", and stands {WarLedger.Nth(place)} in the line" : "";
            if (c.HouseId != house.Id && w.House(c.HouseId) is { } theirs) where += $", and is of {theirs.Name}";
            var other = parents.FirstOrDefault(x => x.Id != head.Id);
            string to = own ? "you" + (other != null ? " and " + other.Name : "") : string.Join(" and ", parents.Select(x => x.Name));
            list.Add(new Moment(Birth, "birth:" + c.Id, own ? ChildBorn : GrandchildBorn, "A birth", $"A {noun} is born",
                $"{c.Name} is born to {to}{where}.", "Welcome " + Him(c), "sprout",
                new[] { new MomentFace(c.Id, Join(tie, "newborn")) }, Faces(w, head, parents, c.Id), "",
                c.Id, YearInBrief.Family, "good", $"{c.Name} was born to {to}{where}.", "dynasty") { Why = BirthWhy(w, head, house, c, parents, own, place) });
        }
    }

    /// <summary>A birth in words (the persona loop, round 2, B-04: "a banner with a swaddled stand-in portrait, one sentence"): whose child it
    /// is and how many came before, whose name it carries (an ancestor of the same first name, or a name new to the house), and the line
    /// it stands in.</summary>
    /// <summary>How many of a house, living and dead, before a child's name can be "new to the house".</summary>
    public const int NewNameFrom = 12;
    public static string BirthWhy(World w, Character head, House house, Character c, List<Character> parents, bool own, int place)
    {
        string he = Cap(He(c)), his = Pronoun.His(c);
        // how many children the same parents have had, this one with them
        var father = parents.FirstOrDefault(x => x.Sex != "female") ?? parents.FirstOrDefault(); var mother = parents.FirstOrDefault(x => x != father);
        int nth = w.Characters.Values.Count(k => (father != null && (k.FatherId == father.Id || k.MotherId == father.Id)) && (mother == null || k.FatherId == mother.Id || k.MotherId == mother.Id));
        string whose = own ? (mother != null && father != null ? $"Your {WarLedger.Nth(Math.Max(1, nth))} child with {(father.Id == head.Id ? mother : father).Name}" : $"Your {WarLedger.Nth(Math.Max(1, nth))} child")
            : father != null ? $"The {WarLedger.Nth(Math.Max(1, nth))} child of {father.Name}{(mother != null ? " and " + mother.Name : "")}" : "A child of the house";
        // the name: an ancestor's, up to the great-grandparents, or one the house has never had
        string first = c.Name.Split(' ')[0], named = "";
        var gen = new List<Character> { c };
        string[] words = { "", "father", "grandfather", "great-grandfather" };
        for (int g = 1; g <= 3 && named.Length == 0; g++)
        {
            gen = gen.SelectMany(x => new[] { w.Char(x.FatherId), w.Char(x.MotherId) }).Where(x => x != null).Select(x => x!).ToList();
            var same = gen.FirstOrDefault(x => x.Name.Split(' ')[0] == first);
            if (same != null) named = $", named for {his} {(same.Sex == "female" ? words[g].Replace("father", "mother") : words[g])}, {same.Name}{(same.Alive ? "" : ", who is dead")}";
        }
        // the child's name is in the sentence, not only under the picture; and "a name new to the house" only where the house has had
        // names enough for that to mean something (the persona playtest, round 3: "a name new to House Vega" of a house three people old)
        if (named.Length == 0 && w.Characters.Values.Count(x => x.HouseId == house.Id) >= NewNameFrom && !w.Characters.Values.Any(x => x.Id != c.Id && x.HouseId == house.Id && x.Name.Split(' ')[0] == first)) named = $", a name new to {house.Name}";
        string line = place == 1 ? $" {he} is your heir from the day {He(c)} was born." : place > 1 ? $" {he} stands {WarLedger.Nth(place)} in the line of {house.Name}." : "";
        return $"{whose}: {first}{named}.{line}";
    }

    // ---------------- the weddings ----------------

    private static void Weddings(World w, Character head, House house, int year, List<Moment> list)
    {
        foreach (var m in w.Marriages.Where(m => m.Since == year).OrderBy(m => m.A, StringComparer.Ordinal))
        {
            if (w.Char(m.A) is not { } a || w.Char(m.B) is not { } b) continue;
            var ours = a.Id == head.Id || b.Id == head.Id ? (a.Id == head.Id ? a : b) : ChildOf(a, head) ? a : ChildOf(b, head) ? b : null;
            if (ours == null) continue;   // a cousin's wedding: a line in the year in brief
            var theirs = ours == a ? b : a; bool you = ours.Id == head.Id;
            var listed = a.HouseId == house.Id ? a : b;   // the one the year in brief's line is about
            string of = theirs.HouseId != house.Id && w.House(theirs.HouseId) is { } th ? " of " + th.Name : "";
            string terms = (m.Kind == CourtshipSystem.Love ? ", for love" : "") + DowrySays(w, m, house.Id);
            var parents = you ? new List<Character>() : Parents(ours).Select(w.Char).Where(x => x is { Alive: true }).Select(x => x!).ToList();
            list.Add(new Moment(Marriage, "marriage:" + m.A + ":" + m.B, you ? HeadWeds : ChildWeds, "A wedding",
                you ? "You are married" : $"Your {(F(ours) ? "daughter" : "son")} is married",
                you ? $"You wed {theirs.Name}{of}{terms}." : $"{ours.Name} weds {theirs.Name}{of}{terms}.", "Raise a glass", "crowned-heart",
                new[] { new MomentFace(ours.Id, Tie(w, head, ours)), new MomentFace(theirs.Id, Tie(w, head, theirs) is { Length: > 0 } t ? t : of.Trim()) }, Faces(w, head, parents, ""), theirs.HouseId != house.Id ? theirs.HouseId : "",
                listed.Id, YearInBrief.Family, "good", $"{ours.Name} married {theirs.Name}{of}{terms}.", "dynasty:marriages")
            { Why = MomentWords.WeddingWhy(w, m, ours, theirs, you, house), CloseFrom = MomentWords.WeddingPool(m) });   // a line that knows the dowry (round 2, B-07)
        }
    }

    /// <summary>A wedding's dowry as the wedding's card and the year in brief say it: what was paid or received, and where less came than
    /// was agreed, the sum agreed and that no more could be found, so the wedding is told in one line with all of it (round 4, dynast R6:
    /// one wedding told three times, the dowry's shortfall on a line of its own). "" for a match with no dowry.</summary>
    public static string DowrySays(World w, Marriage m, string mine)
    {
        if (m.Dowry <= 0) return m.DowryAgreed > 0 ? $": the dowry of {Money.Credits(m.DowryAgreed)} agreed could not be raised" : "";
        bool ours = m.DowryFrom == mine;
        string said = $", with a dowry of {Money.Credits(m.Dowry)} {(ours ? "paid" : "received")}";
        if (m.DowryAgreed <= m.Dowry) return said;
        return said + (ours ? $": your house agreed {Money.Show(m.DowryAgreed)} and could find no more"
            : $": {w.House(m.DowryFrom)?.Name ?? "the other house"} agreed {Money.Show(m.DowryAgreed)} and could raise no more");
    }

    // ---------------- of age ----------------

    private static void OfAgeNow(World w, ContentDatabase content, Character head, House house, List<Moment> list)
    {
        var heir = DynastySystem.FindHeir(w, head);
        foreach (var c in w.LivingCharacters().Where(c => c.Age == DynastySystem.AgeOfMajority && c.HouseId == house.Id).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            bool you = c.Id == head.Id, isHeir = heir?.Id == c.Id, child = ChildOf(c, head);
            if (!you && !isHeir && !child) continue;
            string tie = Tie(w, head, c), track = content.Careers.ById(c.CareerTrack)?.NameIn(w.Era) ?? "";
            string goes = track.Length > 0 ? ", and is to go into " + track : "";
            var parents = Parents(c).Select(w.Char).Where(x => x is { Alive: true }).Select(x => x!).ToList();
            list.Add(new Moment(OfAge, "of_age:" + c.Id, you ? HeadOfAge : isHeir ? HeirOfAge : ChildOfAge, "Of age",
                you ? "You come of age" : isHeir ? "Your heir comes of age" : $"Your {(F(c) ? "daughter" : "son")} comes of age",
                you ? $"You are {Counted.Word(c.Age)}. The regency is over, and the house is yours to rule." : $"{c.Name} is {Counted.Word(c.Age)} and of age today{goes}.", "Mark the day", "laurels",
                new[] { new MomentFace(c.Id, Join(tie, Counted.Word(c.Age))) }, Faces(w, head, parents, c.Id), "",
                c.Id, YearInBrief.Family, "good", you ? "You came of age, and the regency is over." : $"{c.Name} came of age{goes}.", "dynasty"));
        }
    }

    // ---------------- war, siege, and what is lost ----------------

    private static void Wars(World w, Character head, House house, int year, List<Moment> list)
    {
        // the year the declaration is written under: one declared as the year turned is the year that ended's, and is shown once, as
        // the next year opens (the persona playtest, B-04: a war declared on you is a card every time, in its year)
        // not a war of the march on the capital, which is one card however many houses stood in it (round 2, F-08)
        foreach (var war in w.Wars.Concat(w.PastWars).Where(x => x.SinceYear == year && x.HouseB == house.Id && x.HouseA != house.Id && !x.Civil && !x.Great))
        {
            if (w.House(war.HouseA) is not { } foe) continue;
            var foeHead = Economy.HeadOf(w, foe);
            if (war.Rebel)   // a house in arms against the player's throne is a rebel: it declared nothing at the door
            {
                list.Add(new Moment(War, "war:" + foe.Id + ":" + war.Since, WarDeclared, "In arms against the throne", $"{foe.Name} will not bend the knee",
                    $"{(foeHead != null ? foeHead.Name + " of " + foe.Name : foe.Name)} will not bend the knee: the house is in arms against the throne, with {FleetSystem.DeclaredSays(w, war, house.Id)}.{HeadNowSays(w, foe)}",
                    "War, then", "crossed-sabres", Lead(foeHead, "head of " + foe.Name), new[] { new MomentFace(head.Id, "you") }, foe.Id,
                    foe.Id, YearInBrief.War, "warn", $"{foe.Name} will not bend the knee: it is in arms against the throne.", "military")
                { When = war.Since * 10 + 5 });
                continue;
            }
            // a war from the same house within ten years of a peace with it is not a fresh declaration: the peace did not hold (B-08)
            var broken = w.PastWars.Where(x => x != war && x.Between(house.Id, foe.Id) && x.Ended > 0 && x.Ended <= war.Since && war.SinceYear - x.EndedYear <= PeaceHeldYears)
                .OrderByDescending(x => x.Ended).FirstOrDefault();
            // the cause the declaration gave is said once, on the moment's why, as the report said it (round 4, politician W15: "one war, two reasons")
            string why = "";
            // the head who declared it, if another leads the house now (The New Man playthrough: the old head's grudge and his daughter's letter)
            var by = w.Char(war.DeclaredBy) is { } d && d.Id != foeHead?.Id ? d : null;
            string figures = $"{((by ?? foeHead) is { } signed ? signed.Name + " of " + foe.Name : foe.Name)} has declared war on your house, with {FleetSystem.DeclaredSays(w, war, house.Id)}.";   // each count labelled (round 1, D-11)
            // said once a card: a war that gave its cause says it on the why, with the cause (MomentWords.WarWhy)
            string stood = by != null && foeHead != null ? (broken == null && war.Why.Length > 0 ? "" : DeclaredThenSays(by, foeHead, foe)) : HeadNowSays(w, foe);
            if (broken != null)
            {
                int after = Math.Max(0, war.SinceYear - broken.EndedYear);
                list.Add(new Moment(PeaceBroken, "war:" + foe.Id + ":" + war.Since, WarDeclared, "Peace broken", "The peace did not hold",
                    $"{figures} It breaks the peace made in year {broken.EndedYear}{(after == 0 ? ", the same year" : after == 1 ? ", a year before" : $", {Counted.Years(after)} before")}.{why}{stood}", "War again", "crossed-sabres",
                    Lead(foeHead, Callbacks.Face(w, head, foeHead, "head of " + foe.Name)), new[] { new MomentFace(head.Id, "you") }, foe.Id,
                    foe.Id, YearInBrief.War, "warn", $"{foe.Name} broke the peace of year {broken.EndedYear} and declared war on your house again.", "military")
                { Why = MomentWords.PeaceBrokenWhy(w, foe, foeHead, head, broken, war), When = war.Since * 10 + 5 });
                continue;
            }
            list.Add(new Moment(War, "war:" + foe.Id + ":" + war.Since, WarDeclared, "War declared", $"{foe.Name} declares war",
                figures + why + stood, "War, then", "crossed-sabres",
                Lead(foeHead, Callbacks.Face(w, head, foeHead, "head of " + foe.Name)), new[] { new MomentFace(head.Id, "you") }, foe.Id,
                foe.Id, YearInBrief.War, "warn", $"{foe.Name} declared war on your house.", "military")
            { Why = WarWhy(w, foe, foeHead, head, war), When = war.Since * 10 + 5 });
        }
    }
    /// <summary>A war from a house within this many years of a peace with it is told as the peace broken, not as a fresh war.</summary>
    public const int PeaceHeldYears = 10;

    /// <summary>Why a house declared war, and the thread between its head and yours where it is not the reason said already (B-18).</summary>
    private static string WarWhy(World w, House foe, Character? foeHead, Character head, Praetoria.Core.State.War war)
    {
        string why = MomentWords.WarWhy(w, foe, foeHead, head, war), thread = foeHead != null ? MomentWords.Thread(w, foeHead, head) : "";
        why = thread.Length > 0 && !why.Contains(thread, StringComparison.Ordinal) ? why + " " + thread : why;
        return Callbacks.War(w, head, foe, foeHead) is { Length: > 0 } tie ? why + " " + tie : why;   // who they are to you (round 3)
    }

    /// <summary>A house whose head has died or stood aside since the house's record last named one: the card says who leads it now, so the
    /// people on it are as they stand and the succession is told before them (B-07: the card showed the new head, and the brief told the
    /// death a year later).</summary>
    /// <summary>The head who declared a war, and the one who leads the house now: said once, so a grudge in the one's name and a letter
    /// in the other's read as one war (The New Man playthrough).</summary>
    public static string DeclaredThenSays(Character by, Character now, House h) =>
        by.Alive ? $" {now.Name} leads {h.Name} now, in place of {by.Name}, and keeps the war." : $" {by.Name} did not live to see it fought: {now.Name} leads {h.Name} now, and keeps the war.";

    private static string HeadNowSays(World w, House h)
    {
        if (h.HeadId.Length == 0 || Economy.HeadOf(w, h) is not { } now || now.Id == h.HeadId || w.Char(h.HeadId) is not { } old) return "";
        return old.Alive ? $" {now.Name} leads {h.Name} now, in place of {old.Name}." : $" {old.Name} is dead, and {now.Name} leads {h.Name} now.";
    }

    /// <summary>The battles the house fought as the year turned (dated with the year that opens, as the year in brief reads them): one card
    /// for them all (docs/STEAM_REVIEW.md, item 13: "a battle report card when the score moves"), led by the greatest, saying the hulls
    /// on each side, what each lost, and how the war stands now. Lost or no better than even, it is ill news; won, good. Its subject is
    /// blank, as the year in brief's battle lines are, so the brief says the battle once.</summary>
    private static void Battles(World w, Character head, House house, List<Moment> list)
    {
        // a battle the house drew off from with nothing lost is not a defeat, and not a moment: quiet by default (round 1, D-05)
        var fought = w.Battles.Where(b => b.Turn == w.Turn && b.Involves(house.Id) && !b.DrewOff(house.Id)).ToList(); if (fought.Count == 0) return;
        int won = fought.Count(b => b.WinnerId == house.Id), lost = fought.Count - won;
        // one count of hulls lost on every screen: sunk and scattered (round 1, D-03)
        int ours(BattleRecord b, bool hulls) => hulls ? (b.AttackerId == house.Id ? b.AttackerHulls : b.DefenderHulls) : b.LostBy(house.Id);
        int theirs(BattleRecord b, bool hulls) => hulls ? (b.AttackerId == house.Id ? b.DefenderHulls : b.AttackerHulls) : b.LostBy(b.AttackerId == house.Id ? b.DefenderId : b.AttackerId);
        var big = fought.OrderByDescending(b => b.AttackerHulls + b.DefenderHulls).ThenBy(b => b.Place, StringComparer.Ordinal).First();
        string foeId = big.AttackerId == house.Id ? big.DefenderId : big.AttackerId; var foe = w.House(foeId); string foeName = foe?.Name ?? "the enemy";
        bool good = won > lost; int ourLost = fought.Sum(b => ours(b, false)), theirLost = fought.Sum(b => theirs(b, false));
        var war = w.Wars.Concat(w.PastWars).Where(x => x.Between(house.Id, foeId)).OrderByDescending(x => x.Since).FirstOrDefault();
        string stands = war == null ? "" : war.Ended > 0 ? $" The war is over: it ended {war.Score(house.Id)} to {war.Score(foeId)}." : $" The war stands {war.Score(house.Id)} to {war.Score(foeId)}.";
        string tally = won == fought.Count ? (fought.Count == 2 ? "both won" : "all won") : lost == fought.Count ? (fought.Count == 2 ? "both lost" : "all lost")
            : $"{WarLedger.Words(won)} won and {WarLedger.Words(lost)} lost";
        string title = fought.Count == 1 ? (good ? $"Victory at {big.Place}" : $"Defeat at {big.Place}") : $"{Cap(WarLedger.Words(fought.Count))} battles, {tally}";
        string text = fought.Count == 1
            ? $"Your {Counted.Hulls(ours(big, true))} met {theirs(big, true)} of {foeName} at {big.Place}, and {(good ? "carried the day" : "were beaten")}. You lost {Counted.NoneOr(ours(big, false))}, they lost {Counted.NoneOr(theirs(big, false))}.{stands}"
            : $"At {string.Join(", ", fought.Select(b => b.Place).Distinct().Take(3))}: {tally}. You lost {Counted.HullsLost(ourLost)} and sank {Counted.NoneOr(theirLost)}.{stands}";
        // who led each line into it, as the battle wrote it down: a levy's own commander, whose fleet may be sunk by now (the playtest of
        // 2026-12, I13: "You commanded your line" of a battle the head was a world away from); else whoever commands there now
        bool recorded = big.AttackerCommanderId.Length + big.DefenderCommanderId.Length > 0;   // a record that says who led: with nobody for the house, its captains fought it
        Character? Led(string houseId) => recorded ? (big.CommanderOf(houseId) is { Length: > 0 } id ? w.Char(id) : null)
            : w.Fleets.Values.Where(f => f.OwnerId == houseId && f.SystemId == big.SystemId).Select(f => w.Char(f.AdmiralId)).FirstOrDefault(c => c is { Alive: true });
        var admiral = Led(house.Id);
        var foeLead = Led(foeId) ?? (foe != null ? Economy.HeadOf(w, foe) : null);
        var lead = admiral != null && admiral.Id != head.Id ? Lead(admiral, Join(Tie(w, head, admiral), admiral.HouseId == house.Id ? "your admiral" : "of " + (w.House(admiral.HouseId)?.Name ?? "another house") + ", in command of your line")) : Lead(head, "you");
        var around = foeLead != null ? new[] { new MomentFace(foeLead.Id, foe != null && Economy.HeadOf(w, foe)?.Id == foeLead.Id ? "head of " + foeName : "admiral of " + foeName) } : Array.Empty<MomentFace>();
        list.Add(new Moment(Battle, "battle:" + w.Turn, good ? BattleWon : BattleLost, good ? "A victory" : "A defeat", title, text, good ? "Well fought" : "Bear it", "crossed-sabres",
            lead, around, foeId, "", YearInBrief.War, good ? "good" : "warn",
            $"The battle of {big.Place}: {(good ? "won against" : "lost to")} {foeName}.", "military:battles")
        {
            Why = BattleWhy(w, head, big, house.Id, admiral, foeLead, foe != null && Economy.HeadOf(w, foe)?.Id == foeLead?.Id, unled: admiral == null && recorded),
            Figures = Figs(("your hulls", ours(big, true).ToString()), ("theirs", theirs(big, true).ToString()), ("you lost", ourLost.ToString()), ("they lost", theirLost.ToString())),
        });
    }

    /// <summary>A battle in words (round 2, B-04: "the battle's prose (the Bold burning) does not reach the banner"; B-08: "their admiral
    /// Vibia Severin (the woman who called me a clerk's child; the game does not say so)"): who led each line, the enemy's with the biggest
    /// reason between you, and the line that told: the hull left burning, a commander struck down, where the beaten went.</summary>
    public static string BattleWhy(World w, Character head, BattleRecord b, string mine, Character? admiral, Character? foeLead, bool foeIsHead, bool unled = false)
    {
        string ours = admiral != null && admiral.Id != head.Id ? $"{admiral.Name}{(admiral.HouseId != mine ? " of " + (w.House(admiral.HouseId)?.Name ?? "another house") : "")} commanded your line"
            : unled ? "Your captains fought your line with no admiral" : "You commanded your line";
        // the enemy's office before the reason, so the reason's clause closes the sentence (round 4, veteran R2: "against Maren Oriel, whose
        // father lost ..., head of House Oriel")
        string clause = foeLead == null ? "" : Reasons.Clause(w, foeLead, head);
        string theirs = foeLead == null ? "" : $" against {foeLead.Name}{(foeIsHead ? $", head of {w.House(foeLead.HouseId)?.Name}" : "")}{(clause.Length > 0 ? ", " + clause : "")}";
        string told = BattleProse.Burning(b, mine);
        if (told.Length == 0) told = b.Rounds.Select(r => r.Fell).LastOrDefault(f => f.Length > 0) ?? "";
        if (told.Length == 0) told = BattleProse.FallBack(b, mine);
        return $"{ours}{theirs}.{(told.Length > 0 ? " " + told : "")}";
    }

    private static void Sieges(World w, Character head, House house, List<Moment> list)
    {
        foreach (var s in w.Sieges.Values.Where(s => s.Turns == 1).OrderBy(s => s.HoldingId, StringComparer.Ordinal))
        {
            if (w.Holding(s.HoldingId) is not { } h || h.OwnerId != house.Id) continue;
            var foe = w.House(s.BesiegerId); string foeName = foe?.Name ?? "an enemy";
            var admiral = w.Fleets.Values.Where(f => f.OwnerId == s.BesiegerId && f.SystemId == h.SystemId).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal)
                .Select(f => w.Char(f.AdmiralId)).FirstOrDefault(c => c is { Alive: true });
            var lead = admiral ?? (foe != null ? Economy.HeadOf(w, foe) : null);
            var gov = w.Char(h.GovernorId) is { Alive: true } g && g.HouseId == house.Id && g.Id != head.Id ? g : null;
            string clock = FleetSystem.ClockSays(w, h, s, house.Id);   // the one clock, with the storm that could cut it short and help on its way (round 2, H-06)
            var around = new List<MomentFace>(); if (gov != null) around.Add(new MomentFace(gov.Id, Join(Tie(w, head, gov), "governor of " + h.Name))); around.Add(new MomentFace(head.Id, "you"));
            list.Add(new Moment(Siege, "siege:" + h.Id, Besieged, "Under siege", $"{h.Name} is under siege",
                $"The fleet of {foeName} lies over {h.Name}{(admiral != null ? ", under " + admiral.Name : "")}. {clock}", "Let them try", "checked-shield",
                Lead(lead, admiral != null ? "admiral of " + foeName : "head of " + foeName), around, s.BesiegerId,
                h.Id, YearInBrief.War, "warn", $"{Cap(foeName)} laid siege to {h.Name}: {clock}", "galaxy:" + h.SystemId));
        }
    }

    /// <summary>A world won in a war: by siege or at the peace, or won back (the price trend, 2026-12-24: "Anvil's Rest is mine again ... but NO
    /// full screen moment, only a corner toast; the biggest missed beat"). The card says whose it was, how it fell, and what it had been to the
    /// house. More than one in a year is one card, the seat of its house first, and the others are named on it.</summary>
    private static void Gains(World w, Character head, House house, List<Moment> list)
    {
        var won = w.Wars.Concat(w.PastWars).SelectMany(x => x.Years.Where(y => y.Turn == w.Turn)).SelectMany(y => y.Changed)
            .Where(c => c.ToId == house.Id && c.World && w.Holding(c.HoldingId) is { IsPlanet: true } h && h.OwnerId == house.Id)
            .GroupBy(c => c.HoldingId).Select(g => g.Last()).OrderByDescending(c => c.Seat).ThenByDescending(c => w.Holding(c.HoldingId)!.Population).ThenBy(c => c.HoldingId, StringComparer.Ordinal).ToList();
        if (won.Count == 0) return;
        var c0 = won[0]; var world = w.Holding(c0.HoldingId)!; var foe = w.House(c0.FromId); string foeName = foe?.Name ?? "its old masters"; var foeHead = foe != null ? Economy.HeadOf(w, foe) : null;
        var admiral = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.SystemId == world.SystemId && f.AdmiralId.Length > 0 && f.AdmiralId != head.Id).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).Select(f => w.Char(f.AdmiralId)).FirstOrDefault(a => a is { Alive: true });
        string ledBy = Systems.FleetSystem.LandingLed(w, world.Id); bool byHead = ledBy == head.Id; if (byHead) admiral = null; else if (ledBy.Length > 0) admiral = w.Char(ledBy) is { Alive: true } led ? led : null;   // the one who led the landing took it
        var around = new List<MomentFace>(); if (admiral != null) around.Add(new MomentFace(admiral.Id, "took it for you")); if (foeHead is { Alive: true }) around.Add(new MomentFace(foeHead.Id, "head of " + foeName));
        string how = c0.How == "ceded" ? $"{foeName} gave up {c0.Name} at the peace." : $"{c0.Name} is taken from {foeName}.", more = won.Count > 1 ? $" So {(won.Count == 2 ? "is" : "are")} {Systems.ImperialCourt.And(won.Skip(1).Select(x => x.Name).ToList())}." : "";
        long people = Census.Citizens(w, world);
        list.Add(new Moment(WorldWon, "world_won:" + world.Id, WorldGained, "A world won", $"{c0.Name} is yours",
            $"{how}{more} {(people > 0 ? $"{Census.Say(people)} citizens, and unrest at {world.Unrest}." : "Nobody lives there yet.")}", "Send for a governor", "ringed-planet",
            new[] { new MomentFace(head.Id, byHead ? "you, who led the landing" : "you") }, around, c0.FromId, world.Id, YearInBrief.War, "good", how, "galaxy:" + world.SystemId)
        { Why = MomentWords.WorldWonWhy(w, head, house, world, c0, foe, foeHead) + more });
    }

    private static void Losses(World w, Character head, House house, List<Moment> list)
    {
        // what changed hands in the wars' accounts for the year: the account dated with the year that opens is the year just ended's
        var changes = w.Wars.Concat(w.PastWars).SelectMany(x => x.Years.Where(y => y.Turn == w.Turn)).SelectMany(y => y.Changed).Where(c => c.FromId == house.Id).ToList();
        foreach (var c in changes)
        {
            if (w.Holding(c.HoldingId) is not { } h || h.OwnerId == house.Id) continue;
            var foe = w.House(c.ToId); string foeName = foe?.Name ?? "another house"; var foeHead = foe != null ? Economy.HeadOf(w, foe) : null;
            if (c.World)
                list.Add(new Moment(WorldLost, "world_lost:" + h.Id, c.Seat ? LastWorldLost : WorldTaken, "World lost", $"{c.Name} is lost",
                    (c.How == "ceded" ? $"{c.Name} was given up to {foeName} at the peace." : $"{(foeHead != null ? foeHead.Name + " of " + foeName : Cap(foeName))} has taken {c.Name} from your house.") + (c.Last ? " It was the last world your house held." : c.Seat ? " It was the seat of your house." : ""), "Bear it", "ringed-planet",
                    Lead(foeHead, "head of " + foeName), new[] { new MomentFace(head.Id, "you") }, c.ToId,
                    h.Id, YearInBrief.War, "warn", c.How == "ceded" ? $"{c.Name} was given up to {foeName} at the peace." : $"{c.Name} is lost: {foeName} has taken it.", WarLedger.Target));
            else if (h.IsPlanet && c.Name != h.Name)
                list.Add(new Moment(SeatLost, "seat_lost:" + h.Id + ":" + c.Name, ProvinceLost, "Seat lost", $"{c.Name} is lost",
                    $"Your house had no fleet to keep {c.Name}, its seat on {h.Name}, and {foeName} has taken it.", "Bear it", "castle",
                    Lead(foeHead, "head of " + foeName), new[] { new MomentFace(head.Id, "you") }, c.ToId,
                    h.Id, YearInBrief.Works, "warn", $"{c.Name} is lost: {foeName} has taken it.", "galaxy:" + h.SystemId));
        }
        foreach (var n in w.NewsNow().Where(n => n.Tone == "warn" && n.SubjectId.Length > 0))
        {
            if (w.Holding(n.SubjectId) is not { } h || h.OwnerId == house.Id) continue;
            var holder = w.House(h.OwnerId); var holderHead = holder != null ? Economy.HeadOf(w, holder) : null;
            // a world taken by a power the wars' accounts do not keep (a nation beyond the Reach): told, and so a moment
            if (n.Target == WarLedger.Target && h.IsPlanet && !changes.Any(c => c.HoldingId == h.Id))
                list.Add(new Moment(WorldLost, "world_lost:" + h.Id, Goals.WorldsHeld(w, house.Id) == 0 ? LastWorldLost : WorldTaken, "World lost", $"{h.Name} is lost",
                    $"{(holder != null ? holder.Name : "Another power")} has taken {h.Name} from your house.{(Goals.WorldsHeld(w, house.Id) == 0 ? " It was the last world your house held." : "")}", "Bear it", "ringed-planet",
                    Lead(holderHead, holder != null ? "head of " + holder.Name : ""), new[] { new MomentFace(head.Id, "you") }, h.OwnerId,
                    h.Id, YearInBrief.War, "warn", n.Text, WarLedger.Target));
            // the house's own seat, the manor or the great house or the palace, lost with the world it stood on (docs/WEALTH.md)
            else if (n.Target == "house:purse")
                list.Add(new Moment(SeatLost, "seat_lost:" + h.Id, GreatSeatLost, "Seat lost", "The seat is lost",
                    $"{n.Text.TrimEnd('.')}. The house is thought the less of for it.", "Bear it", "castle",
                    Lead(holderHead, holder != null ? "head of " + holder.Name : ""), new[] { new MomentFace(head.Id, "you") }, h.OwnerId,
                    h.Id, YearInBrief.Money, "warn", n.Text, "house:purse"));
        }
    }

    private static void Rank(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        if (!w.WorldCounters.TryGetValue(YearInBrief.LastKey("open", YearInBrief.RankKey), out int was) || !w.WorldCounters.TryGetValue(YearInBrief.OpenKey(YearInBrief.RankKey), out int now) || now == was) return;
        if (w.Successions.Any(s => s.Turn >= year && s.Cause == "adoption")) return;   // another house took up the banner: its rank was never this one's
        if (now > was) { RankRose(w, content, head, house, year, was, now, list); return; }   // a rank won (YearMoments.Big.cs)
        string wasName = content.Titles.NameOf(Progression.Title.OfRank(was), w.Era), nowName = now > 0 ? content.Titles.NameOf(Progression.Title.OfRank(now), w.Era) : "";
        // why: a house that holds no world holds no rank (FleetSystem, a world taken), and the world is named; the estates it holds on other
        // houses' worlds are not worlds of its own (the playtest of 2026-12, politician I17: "The house is landless" over two estates "Yours for life")
        bool last = now == 0 && !w.HoldingsOf(house.Id).Any();
        string lostWorld = w.Wars.Concat(w.PastWars).SelectMany(x => x.Years.Where(y => y.Turn == w.Turn)).SelectMany(y => y.Changed).LastOrDefault(c => c.FromId == house.Id && c.World)?.Name ?? "";
        string fell = now > 0 ? $"holds the rank of {nowName} at its end" : "holds no rank at its end";
        string why = !last ? "" : $" It lost {(lostWorld.Length > 0 ? lostWorld + ", " : "")}the last world it held, and the rank with it: a house that holds no world holds no rank{(w.ProvincesOf(house.Id).Any() ? ", and the estates it holds on other houses' worlds do not keep one" : "")}.";
        list.Add(new Moment(RankLost, "rank_lost:" + was + ":" + now, RankFalls, "Rank lost", now > 0 ? $"The house falls to {nowName}" : last ? "The house holds no world" : "The house holds no rank",
            $"Your house held the rank of {wasName} as the year opened, and {fell}.{why}", "Bear it", "crown",
            new[] { new MomentFace(head.Id, "you · head of " + house.Name) }, Array.Empty<MomentFace>(), "",
            house.Id, YearInBrief.Senate, "warn", now > 0 ? $"Your house fell from the rank of {wasName} to {nowName}." : $"Your house lost the rank of {wasName}, and holds none now.", "senate"));
    }

    private static void Courts(World w, Character head, House house, int year, List<Moment> list)
    {
        // a suit brought against the house by another (docs/LADDER.md, "The docket"): heard at the end of the next year
        foreach (var b in LadderSystem.SuitsNaming(w, house.Id).Where(b => b.Turn >= year && LadderSystem.PlaintiffOf(w, b) != house.Id))
        {
            var foe = w.House(LadderSystem.OtherIn(b, house.Id)); string foeName = foe?.Name ?? "A house"; var foeHead = foe != null ? Economy.HeadOf(w, foe) : null; var judge = LadderSystem.JudgeOf(w, b);
            string heard = HeardIn(b.Turn + 1), stake = Money.Credits(LadderSystem.StakeOf(b));
            var around = new List<MomentFace>(); if (judge is { Alive: true }) around.Add(new MomentFace(judge.Id, "praetor · to hear it")); around.Add(new MomentFace(head.Id, "you"));
            list.Add(new Moment(Suit, "suit:" + b.Id, Sued, "The courts", $"{foeName} sues your house",
                $"{foeName} has brought a suit against your house over {LadderSystem.MatterOf(b)}: {stake} turn on it, and {(judge != null ? judge.Name + ", praetor, hears it" : "it is heard")} {heard}. {LadderSystem.LawFor(w, b, house.Id)}", "Until the hearing", "scales",
                Lead(foeHead, "head of " + foeName), around, foe?.Id ?? "",
                foe?.Id ?? b.Id, YearInBrief.Courts, "warn", $"{foeName} brought a suit against your house over {LadderSystem.MatterOf(b)}: {stake} turn on it, heard {heard}.", "senate:ladder")
                { Why = string.Join(" ", new[] { Questions.SuitBefore(w, foe?.Id ?? "", house.Id).Trim(), MomentWords.Praetor(w, foeHead), foeHead != null ? MomentWords.Thread(w, foeHead, head, courtBefore: 0) : "" }.Where(x => x.Length > 0)) });   // the thread the game knows (B-18); the suits before are said already
        }
        // a charge brought against one of the house
        foreach (var ch in LadderSystem.ChargesOn(w, house.Id).Where(c => c.Turn >= year && c.AccuserId != house.Id))
        {
            if (w.Char(ch.AccusedId) is not { } who) continue;
            var accuser = w.House(ch.AccuserId); string accuserName = accuser?.Name ?? "A house"; var accuserHead = accuser != null ? Economy.HeadOf(w, accuser) : null; var judge = LadderSystem.JudgeOf(w, ch);
            bool you = who.Id == head.Id; string tie = Tie(w, head, who), heard = HeardIn(LadderSystem.HearsIn(ch));
            var around = new List<MomentFace>(); if (accuserHead != null) around.Add(new MomentFace(accuserHead.Id, "brings the charge")); if (judge is { Alive: true }) around.Add(new MomentFace(judge.Id, "praetor · to hear it"));
            list.Add(new Moment(Suit, "charge:" + ch.Id, you ? HeadCharged : Sued, "The courts",
                you ? "You are charged" : tie.StartsWith("your ", StringComparison.Ordinal) ? $"{Cap(tie)} is charged" : $"{who.Name} is charged",
                $"{accuserName} has charged {(you ? "you" : who.Name)}{(judge != null ? " before " + judge.Name + ", praetor" : "")}. It is heard {heard}.", "Until the hearing", "scales",
                new[] { new MomentFace(who.Id, Join(tie, "charged")) }, around, ch.AccuserId,
                who.Id, YearInBrief.Senate, "warn", $"{accuserName} charged {(you ? "you" : who.Name)}: it is heard {heard}.", "senate:ladder"));
        }
    }

    // ---------------- words and faces ----------------

    /// <summary>When a hearing is, by the year's number: a year's moments are read as the next year opens, under the year they tell, so
    /// "at the end of this year" read as the year just gone (the Risen Officer run: "YEAR XII IN BRIEF ... heard at the end of this year",
    /// of a suit heard at the end of year 13).</summary>
    private static string HeardIn(int year) => $"at the end of year {year.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>How somebody stands to the head, in a card's words: "you", "your wife", "your son"; "of your blood" for kin a start
    /// wrote down only by a bond of blood (a brother with no parents on the record); "" when nothing ties them. A husband or wife who
    /// died this year is still named so, though the marriage's record has gone with them.</summary>
    public static string Tie(World w, Character head, Character c) =>
        c.Id == head.Id ? "you" : Wed(w, head, c) ? (F(c) ? "your wife" : "your husband")
        : Kinship.Of(w, head, c) is { Length: > 0 } kin ? kin.Replace("your spouse's", "your " + Pronoun.Spouse(head) + "'s")   // "your wife's mother" (round 3)
        : Kinship.StartSays(w, head, c) is { } rel ? "your " + rel   // "your brother" on the mourning card, not "of your blood" (the price trend, 2026-12-23)
        : w.GetRelationship(head.Id, c.Id)?.Bond == BondType.Blood ? "of your blood" : "";

    private static IReadOnlyList<MomentFace> Lead(Character? c, string says) => c == null ? Array.Empty<MomentFace>() : new[] { new MomentFace(c.Id, says) };
    /// <summary>The family around the one a card is about: up to four, each once, never the one it is about, each with their tie to you.</summary>
    private static IReadOnlyList<MomentFace> Faces(World w, Character head, IEnumerable<Character> people, string but) =>
        people.Where(x => x.Id != but).DistinctBy(x => x.Id).Take(4).Select(x => new MomentFace(x.Id, Tie(w, head, x) is { Length: > 0 } t ? t : w.House(x.HouseId)?.Name ?? "")).ToList();
    /// <summary>The family around a bier: one who is nothing to the head by blood or marriage is said by what they were to the dead, "her
    /// husband · House Brannock" (the New Man playthrough, 2026-12-16: a sister's husband of a few months stood at her bier as "House
    /// Brannock" alone).</summary>
    private static IReadOnlyList<MomentFace> Mourners(World w, Character head, IEnumerable<Character> people, Character dead) =>
        people.Where(x => x.Id != dead.Id).DistinctBy(x => x.Id).Take(4).Select(x =>
        {
            if (Tie(w, head, x) is { Length: > 0 } t) return new MomentFace(x.Id, t);
            string his = F(dead) ? "her" : dead.Sex == "male" ? "his" : "their";
            string to = Wed(w, x, dead) ? (F(x) ? "wife" : x.Sex == "male" ? "husband" : "spouse") : ChildOf(x, dead) ? (F(x) ? "daughter" : x.Sex == "male" ? "son" : "child")
                : ChildOf(dead, x) ? (F(x) ? "mother" : x.Sex == "male" ? "father" : "parent") : "";
            string house = x.HouseId != head.HouseId ? w.House(x.HouseId)?.Name ?? "" : "";
            return new MomentFace(x.Id, Join(to.Length > 0 ? his + " " + to : "", house));
        }).ToList();
    private static string Join(params string[] parts) => string.Join(" · ", parts.Where(p => p.Length > 0));
    private static bool F(Character c) => c.Sex == "female";
    private static string He(Character c) => c.Sex == "female" ? "she" : c.Sex == "male" ? "he" : "they";
    private static string Him(Character c) => c.Sex == "female" ? "her" : c.Sex == "male" ? "him" : "them";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>How someone died, said of them: "of what ailed them" of a named girl is "of what ailed her".</summary>
    private static string Gendered(string how, Character c) => c.Sex is "female" or "male"
        ? how.Replace("ailed them", "ailed " + Him(c)).Replace("their own", (F(c) ? "her" : "his") + " own") : how;
    private static IEnumerable<string> Parents(Character c) => new[] { c.FatherId, c.MotherId, c.AdoptedById }.Where(x => x.Length > 0).Distinct();
    private static bool ChildOf(Character child, Character parent) => child.MotherId == parent.Id || child.FatherId == parent.Id || child.AdoptedById == parent.Id;
    private static bool Siblings(Character a, Character b) => a.Id != b.Id && new[] { a.MotherId, a.FatherId }.Where(x => x.Length > 0).Intersect(new[] { b.MotherId, b.FatherId }.Where(x => x.Length > 0)).Any();
    private static bool Wed(World w, Character a, Character b) => w.MarriageOf(a.Id)?.Has(b.Id) == true || w.GetRelationship(a.Id, b.Id)?.Bond == BondType.Marriage;
    /// <summary>A head who laid the house down and lived on as its elder (docs/LIFE.md).</summary>
    private static bool FormerHead(Character c) => c.Flags.Contains(LifeSystem.RetiredChar) && c.Life?.Deeds.Any(d => d.Kind == "head") == true;
}
