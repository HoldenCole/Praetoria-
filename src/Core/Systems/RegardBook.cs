using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Why someone thinks of you as they do (docs/QOL_PLAYTEST.md, item 12; docs/LIFE.md, "Why they think it"). Every rule that moves what one
/// person thinks of another does it through <see cref="Move"/>, naming a kind of cause. For what anyone thinks of the people of the
/// player's house, the book keeps a note a cause (<see cref="RegardNote"/>): what of the figure it makes, since when, and how often. A
/// note is entered at what the regard actually moved (it is held between −100 and +100), and what stood before the first note of a pair
/// is entered as <see cref="Earlier"/> (or, as a game begins, <see cref="Start"/>), so the notes of a pair always add up to the figure.
/// A save from before the book was kept has no notes, and all of its figure is earlier and not recorded.
/// <para>It changes nothing any rule gives: the regard moves as it always did. Most causes last, as regard has always lasted in the
/// game; a regard handed down at a succession fades over ten years (<see cref="InheritedRegard"/>), the resentment of the risen grows a
/// point a year while the cause stands, and an old friendship deepens a point a year. Deterministic and RNG-free.</para>
/// </summary>
public static class RegardBook
{
    // what came before the notes
    public const string Start = "start", Earlier = "earlier";
    /// <summary>A note's detail when what moved it was an offer refused: a gift sent back, a suit turned down (the thread a moment can name, B-18).</summary>
    public const string Refused = "refused";
    // the Senate and the courts
    public const string Vote = "vote", Whip = "whip", Pledge = "pledge", Censure = "censure", Suit = "suit", Charge = "charge", Election = "election", Bench = "bench",
        Word = "word", Ladder = "ladder", Patron = "patron", Duty = "duty", Emergency = "emergency", Edict = "edict", Orders = "orders", Chair = "chair", Feast = "feast";
    // between houses
    public const string Visit = "visit", Slight = "slight", Answered = "answered", Gift = "gift", Favour = "favour", Threat = "threat", Loan = "loan", Trade = "trade", War = "war", Peace = "peace",
        Hire = "hire", Road = "road", Purse = "purse", Venture = "venture", Exchange = "exchange", Province = "province", Breakaway = "breakaway", Throne = "throne", General = "general", Ring = "ring";
    // the house and its people
    public const string Inherited = "inherited", PassedOver = "passed_over", Marriage = "marriage", Courtship = "courtship", Household = "household", Mentor = "mentor",
        Schooling = "schooling", Office = "office", Feud = "feud", Family = "family", Ambition = "ambition", Disowned = "disowned", Court = "court", Academy = "academy",
        Life = "life", OldFriend = "old_friend", Risen = "risen", Report = "report",
        // the lasting ties (docs/LIFE.md, "Kin by marriage, and loyalty to the bench"): held while their cause stands
        Kin = "kin", BenchLoyal = "bench_loyal",
        // schemes against a person (docs/LIFE.md, "Schemes"): one found out or traced, and a hold won by befriending them
        Scheme = "scheme", Hold = "hold",
        // regard bought with clout (BoughtRegard): noted with the year and the price, and fading
        Bought = "bought";

    /// <summary>The deeds told one by one under a note (a slight, a visit): the latest this many.</summary>
    public const int DeedsKept = 6;

    /// <summary>Notes of a pair whose cause last moved them more than this long ago, and that are worth less than <see cref="SmallNote"/>,
    /// are folded into one line, so a long life does not leave a long tail of ones and twos.</summary>
    public const int SmallNote = 3;

    /// <summary>A cause in a few words, as a line of the breakdown reads ("Your votes in the chamber").</summary>
    public static string CauseName(string cause) => cause switch
    {
        Start => "Where things stood when your story began",
        Earlier => "Earlier, not recorded",
        Vote => "How you voted in the chamber",
        Whip => "Whipped for a vote",
        Pledge => "Votes pledged, kept or broken",
        Censure => "A censure or a motion against them",
        Suit => "A suit in the courts",
        Charge => "A charge against the powerful",
        Election => "The elections",
        Bench => "The benches of the Senate",
        Word => "Your word, kept or broken",
        Ladder => "The ladder of offices",
        Patron => "A patron and a client",
        Duty => "The duties of office",
        Emergency => "Emergency powers",
        Edict => "Edicts",
        Orders => "The orders",
        Chair => "The Speaker's chair",
        Feast => "Dined at your table",
        Purse => "Gifts, plate and the purse",
        Visit => "Visits and amends",
        Slight => "Slights",
        Answered => "How a slight was answered",
        Gift => "Gifts",
        Favour => "Favours asked, kept or broken",
        Threat => "Threats",
        Loan => "Loans",
        Trade => "Trade between your houses",
        Road => "The Great Road",
        War => "War between your houses",
        Peace => "A peace made",
        Hire => "Fleets on hire",
        Venture => "Ventures bought and sold",
        Exchange => "The Exchange",
        Province => "The provinces",
        Breakaway => "A state broken away",
        Throne => "The throne",
        General => "The generals and the Senate",
        Ring => "The rings and their governors",
        Inherited => "Handed down at a succession",
        PassedOver => "Passed over for the seat",
        Marriage => "A marriage",
        Courtship => "A courtship",
        Household => "The household",
        Mentor => "A mentor and a pupil",
        Schooling => "Schooling and study",
        Office => "Posts given and taken away",
        Feud => "A blood feud",
        Family => "Quarrels in the family",
        Ambition => "What they want, helped or crossed",
        Disowned => "Struck from the line or cast out",
        Court => "The court",
        Academy => "The Academy",
        Life => "A life shared",
        OldFriend => "An old friendship, deepening",
        Risen => "Resentment of the risen",
        Report => "A report answered",
        Kin => "Kin by marriage",
        Scheme => "Schemes against them, found out",
        Hold => "Befriended, and held",
        BenchLoyal => "Loyal to the bench",
        Bought => "Bought with clout",
        _ => "Other things",
    };

    /// <summary>How a cause fades, in a few words: most last.</summary>
    public static string Lasts(string cause) => cause switch
    {
        Inherited => $"fades over {InheritedRegard.FadeYears} years",
        Bought => $"fades over {BoughtRegard.FadeYears} years",
        OldFriend => "a point better each year you stay friends, to 80",
        Risen => $"a point worse each year their house stands far above yours, to {DynastySystem.RisenMost}",
        Kin => "held while the marriage stands",
        BenchLoyal => $"a point for each vote you cast with the bench, to {LastingRegard.BenchMost}; {LastingRegard.BenchBroken} less for each against",
        Start or Earlier => "",
        _ => "lasting",
    };

    // ---------------------------------------------------------------- moving a regard

    /// <summary>Move what <paramref name="fromId"/> thinks of <paramref name="toId"/> by <paramref name="by"/>, held between −100 and +100,
    /// and note it under <paramref name="cause"/>. Returns what it actually moved by. <paramref name="deed"/>, when given, is what was done
    /// in a sentence, kept under the note with its year (a slight, a visit: docs/LIFE.md, "Why they think it").</summary>
    public static int Move(World w, string fromId, string toId, int by, string cause, string detail = "", string deed = "")
    {
        if (fromId.Length == 0 || toId.Length == 0) return 0;
        var r = w.Relationship(fromId, toId); int before = r.Disposition; r.Disposition = Math.Clamp(before + by, -100, 100);
        int moved = r.Disposition - before; if (moved != 0 || deed.Length > 0) Enter(w, fromId, toId, before, moved, cause, detail, deed);
        return moved;
    }
    /// <summary>The same between two people, either of whom may be missing or the same person: then nothing moves.</summary>
    public static int Move(World w, Character? from, Character? to, int by, string cause, string detail = "", string deed = "") =>
        from == null || to == null || from.Id == to.Id ? 0 : Move(w, from.Id, to.Id, by, cause, detail, deed);
    /// <summary>Set a regard outright (one deposed hates the one who deposed them), noting the move under the cause.</summary>
    public static int Set(World w, string fromId, string toId, int value, string cause, string detail = "") =>
        Move(w, fromId, toId, value - (w.GetRelationship(fromId, toId)?.Disposition ?? 0), cause, detail);

    /// <summary>Whether a regard is noted: one held of someone of the player's house, or one noted already.</summary>
    public static bool Kept(World w, string fromId, string toId)
    {
        if (Index(w).ContainsKey((fromId, toId))) return true;
        var home = w.Protagonist?.HouseId; return home != null && w.Char(toId) is { Alive: true } to && to.HouseId == home && fromId != toId;
    }

    private static void Enter(World w, string fromId, string toId, int before, int moved, string cause, string detail, string deed = "")
    {
        if (!Kept(w, fromId, toId)) return;
        var index = Index(w);
        if (!index.TryGetValue((fromId, toId), out var notes)) { notes = new List<RegardNote>(2); index[(fromId, toId)] = notes; }
        if (notes.Count == 0 && before != 0) Add(w, notes, fromId, toId, Earlier, "", before);
        var note = notes.FirstOrDefault(n => n.Cause == cause && n.Detail == detail);
        if (note == null) { note = Add(w, notes, fromId, toId, cause, detail, moved, deed.Length > 0); if (note != null) Told(w, note, deed); return; }
        note.Amount += moved; note.Turn = w.Turn; note.Times++; Told(w, note, deed);
        // a note that comes to nothing goes, unless it keeps the deeds behind it (a regard at the floor still remembers the slight)
        if (note.Amount == 0 && note.Deeds is not { Count: > 0 }) { notes.Remove(note); w.RegardNotes.Remove(note); }
    }

    private static void Told(World w, RegardNote note, string deed)
    {
        if (deed.Length == 0) return;
        note.Deeds ??= new List<RegardDeed>(1); note.Deeds.Add(new RegardDeed { Turn = w.Turn, Text = deed });
        while (note.Deeds.Count > DeedsKept) note.Deeds.RemoveAt(0);
    }

    private static RegardNote? Add(World w, List<RegardNote> notes, string fromId, string toId, string cause, string detail, int amount, bool deed = false)
    {
        if (amount == 0 && !deed) return null;
        var n = new RegardNote { FromId = fromId, ToId = toId, Cause = cause, Detail = detail, Amount = amount, Since = w.Turn, Turn = w.Turn, Times = cause is Start or Earlier ? 0 : 1 };
        notes.Add(n); w.RegardNotes.Add(n); return n;
    }

    private static Dictionary<(string, string), List<RegardNote>> Index(World w)
    {
        if (w.RegardIndex != null) return w.RegardIndex;
        var index = new Dictionary<(string, string), List<RegardNote>>();
        foreach (var n in w.RegardNotes)
        {
            if (!index.TryGetValue((n.FromId, n.ToId), out var list)) { list = new List<RegardNote>(2); index[(n.FromId, n.ToId)] = list; }
            list.Add(n);
        }
        return w.RegardIndex = index;
    }

    /// <summary>The notes of one regard, as they stand (none for a pair never noted).</summary>
    public static IReadOnlyList<RegardNote> Notes(World w, string fromId, string toId) =>
        Index(w).TryGetValue((fromId, toId), out var list) ? list : Array.Empty<RegardNote>();

    /// <summary>What of a regard no note accounts for: all of it in a save from before the book, and nothing once the pair is noted.</summary>
    public static int Unnoted(World w, string fromId, string toId) =>
        (w.GetRelationship(fromId, toId)?.Disposition ?? 0) - Notes(w, fromId, toId).Sum(n => n.Amount);

    // ---------------------------------------------------------------- the year

    /// <summary>As a game begins: what everyone thinks of the people of the player's house is noted as where things stood, each with the
    /// start's own words for why where it writes them (the persona playtest, B-17: "He commanded the squadron you were promoted out of").
    /// The words are let go once noted.</summary>
    public static void Open(World w)
    {
        var home = w.Protagonist?.HouseId; if (home == null || w.RegardNotes.Count > 0) { w.OpeningWhy.Clear(); return; }
        var index = Index(w);
        foreach (var r in w.Relationships.Where(r => r.Disposition != 0 && r.FromId != r.ToId && w.Char(r.ToId) is { Alive: true } to && to.HouseId == home).ToList())
        {
            if (!index.TryGetValue((r.FromId, r.ToId), out var notes)) { notes = new List<RegardNote>(1); index[(r.FromId, r.ToId)] = notes; }
            Add(w, notes, r.FromId, r.ToId, Start, w.OpeningWhy.GetValueOrDefault(Data.Scenario.WhyKey(r.FromId, r.ToId), ""), r.Disposition);
        }
        w.OpeningWhy.Clear();
    }

    /// <summary>The year's turn: notes of anyone who has died are let go.</summary>
    public static void CloseYear(World w)
    {
        if (w.RegardNotes.Count == 0) return;
        int before = w.RegardNotes.Count;
        w.RegardNotes.RemoveAll(n => w.Char(n.FromId) is not { Alive: true } || w.Char(n.ToId) is not { Alive: true });
        if (w.RegardNotes.Count != before) w.RegardIndex = null;
    }
}
