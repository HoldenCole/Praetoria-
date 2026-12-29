using Praetoria.Core.Progression;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Love, courting and marriage (docs/MARRIAGE.md). A match can still be struck in a season by treaty (the old proposal), but it
/// can also be <em>courted</em> over years: the courted person's <see cref="Courtship.Favour"/> and their family's
/// <see cref="Courtship.Consent"/> are won separately, a rival may press the same suit, and the contract (the dowry, whose name
/// the children carry) is bargained when the match is proposed. A courtship lets a house marry above its station, because a
/// person who wants the match argues for it at home. Afterwards every marriage has a <see cref="Marriage.Warmth"/> that moves
/// with the years: warm marriages bear more children and ease their partners, cold ones the opposite, and the coldest live apart.
/// <para>RNG-free: chance is an FNV hash of ids and the year, so a save replays exactly.</para>
/// </summary>
public static class CourtshipSystem
{
    public const int MaxCourtships = 3, AcceptAt = 50, LoveAt = 60, ElopeAt = 75, UnwillingBelow = 15, RivalWinsAt = 60, LapseYears = 4, SuitLapseYears = 2,
        GiftCredits = 12, WarmAt = 65, ColdAt = 30, EstrangedAt = 15, ReconciledAt = 30, BetrothalAge = 6, Adult = DynastySystem.AgeOfMajority;
    /// <summary>The most years there may be between two who wed, and between two of whom one is a child still (a promise): a girl of eleven is
    /// not promised to a man of thirty-five (veteran W7).</summary>
    public const int MostYearsApart = 30, MostYearsApartChild = 15;
    public const string None = "none", Customary = "customary", Rich = "rich";
    public const string Love = "love", Advantage = "advantage", Arranged = "arranged";
    public const string ActTime = "time", ActGift = "gift", ActFamily = "family", ActRival = "rival";

    // world flags re-reckoned every year (content reads them)
    public const string CourtingFlag = "courting", RivalFlag = "courtship_rival", SuitFlag = "suit_received", BetrothedFlag = "child_betrothed", MarriedFlag = "married",
        WarmFlag = "marriage_warm", ColdFlag = "marriage_cold", EstrangedFlag = "estranged";
    // world flags raised by a deed, kept through the next events phase
    public const string JustWedFlag = "just_wed", LoveMatchFlag = "love_match", JiltedFlag = "jilted", ElopedFlag = "eloped", DivorcedFlag = "divorced",
        BetrothalBrokenFlag = "betrothal_broken", ExposedFlag = "undermining_exposed", WidowedFlag = "widowed_now", SuitRefusedFlag = "suit_refused",
        KinAsksFlag = "kin_asks_leave", KinElopedFlag = "kin_eloped", ForbiddenFlag = "match_forbidden", RememberedFlag = "wedding_remembered";
    /// <summary>The head of the player's spouse's family (the house the spouse was born to, if they live in the player's), re-reckoned
    /// every year so that a report can bind them (docs/events/family.md); and how often a marriage is remembered.</summary>
    public const string InLawChar = "in_law"; public const int RememberEvery = 5, RememberFrom = 10;
    /// <summary>The years the marriage will have stood in the year its day is remembered ({years:wedding_years} in the report).</summary>
    public const string WeddingYearsKey = "wedding_years";
    /// <summary>Whether a marriage of so many years keeps its day: the tenth, and every fifth after it.</summary>
    public static bool RoundYear(int years) => years >= RememberFrom && years % RememberEvery == 0;
    // character flags re-reckoned every year, so an event can bind the person
    public const string CourtedChar = "courted", RivalChar = "rival_suitor", WidowedChar = "widowed", ElopedChar = "eloped_kin";
    public const int KinAdult = 18, LeaveWaitYears = 3, WillNotBelow = 15, UnwillingWish = 25;
    public const string WarmthCounter = "marriage_warmth", StandingCounter = "courtship_standing", OpenedCounter = "marriages_opened";
    private static readonly string[] TickFlags = { CourtingFlag, RivalFlag, SuitFlag, BetrothedFlag, MarriedFlag, WarmFlag, ColdFlag, EstrangedFlag, RememberedFlag };
    private static readonly string[] DeedFlags = { JustWedFlag, LoveMatchFlag, JiltedFlag, ElopedFlag, DivorcedFlag, BetrothalBrokenFlag, ExposedFlag, WidowedFlag, SuitRefusedFlag, KinAsksFlag, KinElopedFlag, ForbiddenFlag };

    /// <summary>What telling one of the house who has asked your leave to wait costs with them.</summary>
    public const int WaitRegard = 3;
    /// <summary>A rival suit at one of the house's weddings: "rival_suit:{the one sued for}:{the rival}" (YearMoments, the wedding's words).</summary>
    public const string RivalSuitPrefix = "rival_suit:";
    /// <summary>The courtship a wedding of the house ended, kept for the wedding's card (round 3): "since|suitor|promised as children".</summary>
    public const string CourtedFact = "courted:";
    /// <summary>How the chronicle says a love match was glad, in one of several ways, the same for the same couple (the persona playtest,
    /// B-21: "and by every account gladly" came at every love match in the same words).</summary>
    public static string Gladly(string a, string b, bool slow = false)
    {
        uint h = 2166136261; foreach (char ch in a + "|" + b) h = (h ^ ch) * 16777619;
        // a suit of some years is not one "in a hurry" (the politician's W10: "in a hurry to be about it, seven years after he first asked")
        var words = slow ? GladWords.Where(x => !x.Contains("hurry", StringComparison.Ordinal)).ToArray() : GladWords;
        return words[(int)((h >> 16) % (uint)words.Length)];
    }
    private static readonly string[] GladWords =
    {
        ", and by every account gladly", ", and both of them meant it", ", for love, and the whole hall could see it",
        ", for love, which neither family had planned", ", and the two of them were seen laughing through the vows", ", for love, and in a hurry to be about it",
    };

    /// <summary>Why the head may not tell one of the house who has asked leave to marry to wait, or null: only one who has asked, and once.</summary>
    public static string? WaitRefusal(World w, Courtship c)
    {
        if (!c.Own || c.AskingSince < 0) return "nobody has asked your leave for it";
        if (c.Forbidden) return "you forbade it";
        return c.ToldToWait ? "you have told them to wait once: it is yes or no now" : null;
    }
    /// <summary>Wait: the question stands, and the years they will wait for an answer begin again. It can be said once.</summary>
    public static void TellToWait(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId); var p = w.Protagonist; var t = w.Char(c.TargetId);
        c.ToldToWait = true; c.AskingSince = w.Turn;
        if (s != null && p != null) { RegardBook.Move(w, s.Id, p.Id, -WaitRegard, RegardBook.Courtship); }
        w.Log($"{p?.Name ?? "The head"} told {s?.Name ?? "the suitor"} to wait a while over {t?.Name ?? "the match"}. It was not a no.");   // the chronicle tells what was done, in the past (the persona loop, round 2, A-15)
    }

    /// <summary>One of the house with a will of their own (GDD §18): not Loyal, and ambitious, proud, or set on a great love.</summary>
    public static bool Wilful(Character c) => !c.NatureTraits.Contains("Loyal") && (c.NatureTraits.Contains("Ambitious") || c.NatureTraits.Contains("Arrogant") || c.NatureTraits.Contains("Proud")
        || c.Ambition is "win_a_great_love" or "seize_the_throne" or "outshine_all_rivals");
    /// <summary>Is this suit the business of one of the house other than the player's own character?</summary>
    public static bool IsKinSuit(World w, Courtship c) => !c.Incoming && c.SuitorId != w.ProtagonistId;

    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
    private static int Rank(World w, string houseId) => Title.RankOf(w.House(houseId)?.Title ?? "");
    private static void Sour(World w, Character? from, Character? to, int delta)
    {
        if (from == null || to == null || from.Id == to.Id) return;
        RegardBook.Move(w, from.Id, to.Id, delta, RegardBook.Courtship);
    }
    private static Character? Head(World w, string houseId) => w.House(houseId) is { } h ? Economy.HeadOf(w, h) : null;

    public static string KindName(string kind) => kind switch { Love => "a match for love", Advantage => "a match of advantage", _ => "an arranged match" };
    public static string WarmthName(Marriage m) => m.Estranged ? "living apart" : m.Warmth >= 80 ? "devoted" : m.Warmth >= WarmAt ? "warm" : m.Warmth > ColdAt ? "settled" : m.Warmth > EstrangedAt ? "cold" : "bitter";

    // ---------------- who may be matched ----------------

    public static bool Promised(World w, string id) => w.Courtships.Any(c => c.Betrothed && (c.SuitorId == id || c.TargetId == id));
    /// <summary>The betrothal someone is promised in, or null.</summary>
    public static Courtship? BetrothalOf(World w, string id) => w.Courtships.FirstOrDefault(c => c.Betrothed && (c.SuitorId == id || c.TargetId == id));
    /// <summary>The year a betrothal is to be a wedding: the courtships are seen to before the year's birthdays, so the pair are wed at the
    /// close of the year in which the younger is of age at its start.</summary>
    public static int WedsIn(World w, Courtship c) => w.Turn + Math.Max(0, Adult - Math.Min(w.Char(c.SuitorId)?.Age ?? Adult, w.Char(c.TargetId)?.Age ?? Adult));
    /// <summary>"Promised to Livia Oriel, weds in year 14" (docs/QOL_PLAYTEST.md, item 13: a betrothal showed only on the Marriages tab), or "".</summary>
    public static string PromisedSays(World w, string id)
    {
        if (BetrothalOf(w, id) is not { } c || w.Char(c.SuitorId == id ? c.TargetId : c.SuitorId) is not { } other) return "";
        int year = WedsIn(w, c); return $"Promised to {other.Name}, weds {(year <= w.Turn ? "at this year's end" : $"in year {year}")}";
    }
    public static bool IsChildMatch(World w, Courtship c) => (w.Char(c.SuitorId)?.Age ?? 0) < Adult || (w.Char(c.TargetId)?.Age ?? 0) < Adult;

    /// <summary>Why these two cannot be courted or promised to each other, or null. Children of six and over may be promised.</summary>
    public static string? Bar(World w, Character? s, Character? t)
    {
        if (s?.Alive != true || t?.Alive != true) return "no such person";
        if (s.HouseId.Length == 0 || t.HouseId.Length == 0) return "of no house, and not to be asked for through one";   // a guest, a captain, a master of a hall: people the stirrings make (Deeds.Make)
        if (s.Id == t.Id || s.HouseId == t.HouseId) return "too close";
        if (DynastySystem.AreKin(w, s, t)) return "too close in blood";
        if (s.Sex == "" || t.Sex == "" || s.Sex == t.Sex) return "no heirs could come of it";
        if (s.Age < BetrothalAge || t.Age < BetrothalAge) { var young = s.Age < BetrothalAge ? s : t; return $"{young.Name} is {young.Age}: a child may be promised from {BetrothalAge}, and wed from {DynastySystem.AgeOfMajority}"; }
        if (DynastySystem.Spouse(w, s) != null || DynastySystem.Spouse(w, t) != null) return "already wed";
        if (w.AtWar(s.HouseId, t.HouseId)) return "not while your houses are at war";
        if (FeudSystem.Between(w, s.HouseId, t.HouseId)) return "there is blood between your houses";
        if (s.Flags.Contains(DynastySystem.HiddenFlag) || t.Flags.Contains(DynastySystem.HiddenFlag)) return "they cannot be found";
        if (Promised(w, s.Id) || Promised(w, t.Id)) return "already promised";
        if (Math.Abs(s.Age - t.Age) > YearsApartMost(s, t)) return "too many years between them";
        return null;
    }
    /// <summary>The most years there may be between these two: fewer while either is a child (<see cref="MostYearsApartChild"/>).</summary>
    public static int YearsApartMost(Character a, Character b) => a.Age < Adult || b.Age < Adult ? MostYearsApartChild : MostYearsApart;

    /// <summary>What there is between these two before anything is done about it: fixed for the pair, −10 to +20.</summary>
    public static int Spark(string a, string b) => (int)(Hash(string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a) % 31) - 10;

    /// <summary>What the courted person feels for the suitor on the first day.</summary>
    public static int StartFavour(World w, Character s, Character t)
    {
        int v = 25 + Spark(s.Id, t.Id) + (w.GetRelationship(t.Id, s.Id)?.Disposition ?? 0) / 3 + s.Skill("charisma") * 3;
        if (w.House(s.HouseId)?.Culture == w.House(t.HouseId)?.Culture) v += 5;
        v -= Math.Max(0, Math.Abs(s.Age - t.Age) - 8);
        if (t.Ambition == "win_a_great_love") v += 6;
        if (s.NatureTraits.Contains("Honorable")) v += 3;
        if (s.NatureTraits.Contains("Cruel")) v -= 8;
        if (s.NatureTraits.Contains("Arrogant")) v -= 4;
        return Math.Clamp(v, 0, 70);
    }

    /// <summary>What the courted person's family thinks of the suitor's house on the first day.</summary>
    public static int StartConsent(World w, Character s, Character t) => Math.Clamp(ConsentMade(w, s, t).Sum(x => x.by), 0, 80);

    /// <summary>What the family's first weighing of a match is made of, part by part, as the Marriages page says it (the politician's C4:
    /// "The family 19" with nothing to say what moves it): a base of 30, then their head's regard for yours, the two houses' standing,
    /// rank and wealth, a patron or a bloc between them, and the suitor's own place and name.</summary>
    public static List<(string what, int by)> ConsentMade(World w, Character s, Character t)
    {
        var list = new List<(string, int)>();
        var ours = w.House(s.HouseId); var theirs = w.House(t.HouseId); if (ours == null || theirs == null) return list;
        var ourHead = Economy.HeadOf(w, ours); var theirHead = Economy.HeadOf(w, theirs);
        void Add(string what, int by) { if (by != 0 || list.Count == 0) list.Add((what, by)); }
        Add("to begin", 30);
        if (ourHead != null && theirHead != null) Add($"what {(theirHead.Id == t.Id ? Events.TextRenderer.First(t.Name) : "their head")} thinks of {(ourHead.Id == w.ProtagonistId ? "you" : "your head")}", (w.GetRelationship(theirHead.Id, ourHead.Id)?.Disposition ?? 0) / 3);
        Add("your house's legitimacy against theirs", Math.Clamp((ours.Legitimacy - theirs.Legitimacy) / 2, -20, 20));
        Add("your house's rank against theirs", Math.Clamp((Rank(w, ours.Id) - Rank(w, theirs.Id)) * 6, -18, 18));
        Add(ours.Wealth >= theirs.Wealth ? "your house is as rich or richer" : "their house is far the richer", ours.Wealth >= theirs.Wealth ? 8 : ours.Wealth * 2 < theirs.Wealth ? -8 : 0);
        if (ours.PatronId == theirs.Id || theirs.PatronId == ours.Id) Add("a patron and its client", 15);
        if (ours.Bloc.Length > 0 && ours.Bloc == theirs.Bloc) Add("one bloc", 5);
        if (ourHead?.Id == s.Id) Add("the suitor heads the house", 6);
        Add("the suitor's rank in service", Math.Min(10, s.CareerRank * 2));
        Add("the suitor's own name", Math.Min(8, LifeSystem.Renown(s) / 10));   // a name of their own counts with a family
        if (ours.Origin == "new" && theirs.Origin == "old") Add("a new house asking of an old one", -8);
        return list;
    }

    /// <summary>The family's yes, part by part, for the Marriages page: what it is weighed on now, and what the suit's own years have
    /// done to it since (acts, gifts, a rival's doing, a match put too soon, a year let go).</summary>
    public static string ConsentSays(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId); if (s == null || t == null) return "";
        var parts = ConsentMade(w, s, t); int weighed = StartConsent(w, s, t), since = c.Consent - weighed;
        string sign(int v) => Counted.Signed(v);
        return $"Weighed on: {string.Join(", ", parts.Select((x, i) => i == 0 ? $"{x.by} {x.what}" : $"{x.what} {sign(x.by)}"))}{(weighed != parts.Sum(x => x.by) ? $", held to {weighed}" : $", {weighed} in all")}. "
            + (since == 0 ? "The suit's own years have not moved it." : $"The suit's own years have moved it {sign(since)}, to {c.Consent}: acts and gifts raise it, a year let go or a match put too soon lowers it.")
            + " When the houses' rank or standing, the suitor's own rank or name, or what the heads think of each other moves, it moves with them.";
    }

    /// <summary>The family's yes moves as what it was first weighed on moves (the politician's D4): the difference since it was last
    /// counted. Read at each year's turn.</summary>
    public static void Reweigh(World w, Courtship c, Character s, Character t)
    {
        int now = StartConsent(w, s, t);
        if (c.Weighed >= 0 && now != c.Weighed) c.Consent = Math.Clamp(c.Consent + now - c.Weighed, 0, 100);
        c.Weighed = now;
    }

    /// <summary>How far a suit has got: the person and the family together, or the family alone where a child is promised.</summary>
    public static int Standing(World w, Courtship c) => IsChildMatch(w, c) ? c.Consent : (c.Favour + c.Consent) / 2;

    /// <summary>How a suit's standing is made, from the figures the page shows: "half of Flavia's favour (63) and the family's yes (26)
    /// together", or "the family's yes" where a child is promised (the persona playtest, round 1, I-12: "the 44 appears nowhere on the page").</summary>
    public static string StandingMade(World w, Courtship c) =>
        IsChildMatch(w, c) ? $"the family's yes ({c.Consent})" : $"half of {(w.Char(c.TargetId)?.Name.Split(' ')[0] ?? "their")}'s favour ({c.Favour}) and the family's yes ({c.Consent}) together";

    /// <summary>A rival's suit against one of the house's, in words: whose suit it is, his and theirs, and how the suit's own figure is made
    /// ("A rival: Tiberius Calderon of House Calderon. His suit stands at 33 against Dorn's 32, which is half of Fenna's favour (38) and the
    /// family's yes (26) together."). "" with no rival.</summary>
    public static string RivalSays(World w, Courtship c)
    {
        if (w.Char(c.RivalId) is not { } r || w.Char(c.SuitorId) is not { } s) return "";
        int standing = Standing(w, c); string whose = s.Id == w.ProtagonistId ? "your" : s.Name.Split(' ')[0] + "'s";
        return $"A rival: {r.Name} of {w.House(r.HouseId)?.Name ?? "another house"}. {Pronoun.HisCap(r)} suit stands at {c.RivalStanding} against {whose} {standing}, which is {StandingMade(w, c)}"
            + (c.RivalStanding > standing ? $", and {Pronoun.Hers(r)} is ahead." : ".") + $" At {RivalWinsAt}, and ahead, {Pronoun.Hers(r)} is accepted.";   // "hers is accepted", never "her is" (round 2, A-02)
    }

    /// <summary>Everyone the suitor could court or be promised to, with where the suit would start. Best first: those who can bear heirs
    /// ahead; for a child, or a child prospect, those nearest in years ahead of the rest, five years at a time (veteran W7: a girl of eleven
    /// was offered a man of thirty-five first, for his family's yes); then favour and family together. One another of the suitor's house
    /// courts already is not offered (dynast W5: the aunt's list offered the man the head was courting).</summary>
    public static List<(Character person, int favour, int consent)> Prospects(World w, Character suitor) =>
        w.LivingCharacters().Where(t => t.HouseId != suitor.HouseId && !World.Outsider(t.HouseId) && Bar(w, suitor, t) == null && !w.Courtships.Any(c => c.SuitorId == suitor.Id && c.TargetId == t.Id) && CourtedByKin(w, suitor, t) == null)
            .Select(t => (t, f: t.Age < Adult || suitor.Age < Adult ? 0 : StartFavour(w, suitor, t), k: StartConsent(w, suitor, t)))
            .OrderByDescending(x => CanBear(suitor, x.t)).ThenBy(x => x.t.Age < Adult || suitor.Age < Adult ? Math.Abs(x.t.Age - suitor.Age) / 5 : 0)
            .ThenByDescending(x => x.f + x.k).ThenBy(x => x.t.Id, StringComparer.Ordinal).Select(x => (x.t, x.f, x.k)).ToList();

    /// <summary>Another of the suitor's house who courts this person already, or null.</summary>
    public static Character? CourtedByKin(World w, Character suitor, Character t) =>
        w.Courtships.Where(c => !c.Incoming && c.TargetId == t.Id && c.SuitorId != suitor.Id).Select(c => w.Char(c.SuitorId)).FirstOrDefault(k => k is { Alive: true } && k.HouseId == suitor.HouseId);

    /// <summary>Who of the Reach of the other sex is not among the suitor's prospects now, and why, the most first (the persona playtest, round
    /// 1, I-10: "the match list fell from 11 names in year 1 to 3 in year 4 with no word why"): each reason with how many it shuts out.</summary>
    public static List<(string why, int count)> Shut(World w, Character suitor)
    {
        var counts = new Dictionary<string, int>();
        foreach (var t in w.LivingCharacters().Where(t => t.HouseId != suitor.HouseId && !World.Outsider(t.HouseId) && t.Sex != "" && suitor.Sex != "" && t.Sex != suitor.Sex))
        {
            string? bar = Bar(w, suitor, t);
            string? why = bar == null ? (w.Courtships.Any(c => c.SuitorId == suitor.Id && c.TargetId == t.Id) ? "courted already" : CourtedByKin(w, suitor, t) != null ? "courted by another of your house" : null)
                : bar == "already wed" ? "wed already" : bar == "already promised" ? "promised to another" : bar.Contains("may be promised from") ? $"too young to be promised (from {BetrothalAge})"
                : bar.Contains("at war") ? "of a house at war with yours" : bar.Contains("blood between") ? "of a house in blood with yours" : bar == "too close in blood" ? "too close in blood"
                : bar == "too many years between them" ? "too far apart in years" : bar == "they cannot be found" ? "fostered away" : "barred for another reason";
            if (why != null) counts[why] = counts.GetValueOrDefault(why) + 1;
        }
        return counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => (kv.Key, kv.Value)).ToList();
    }

    /// <summary>How many of the other sex in the Reach reach the age to be promised in the next <paramref name="years"/> years: the field widens
    /// again as they do.</summary>
    public static int Coming(World w, Character suitor, int years = 5) =>
        w.LivingCharacters().Count(t => t.HouseId != suitor.HouseId && !World.Outsider(t.HouseId) && t.Sex != "" && t.Sex != suitor.Sex && t.Age < BetrothalAge && t.Age + years >= BetrothalAge && Math.Abs(suitor.Age - t.Age) <= MostYearsApartChild);

    /// <summary>The field in a sentence, for the foot of the match list: who is not in it and why, and how many come into it soon.</summary>
    public static string ShutSays(World w, Character suitor)
    {
        var shut = Shut(w, suitor); int coming = Coming(w, suitor);
        string not = shut.Count == 0 ? "" : "Not in the list: " + string.Join(", ", shut.Select(x => $"{x.count} {x.why}")) + ".";
        string more = coming > 0 ? $" {coming} more {(coming == 1 ? "reaches" : "reach")} the age to be promised in the next {Counted.Years(5)}." : "";
        return (not + more).Trim();
    }

    // ---------------- a wider field (docs/PLAYTHROUGH.md, Medium, Family, F37) ----------------
    // When nearly everyone who could be matched with one of the house is wed already, the head may send word further afield: a
    // house at peace with theirs brings forward someone of a lesser branch of its name, of an age to marry. They are a person
    // like any other from then on, and are courted or matched as anyone is.

    /// <summary>With fewer grown prospects than this the head may look further; what it costs; and the years before the same
    /// person can be looked for again.</summary>
    public const int AfieldBelow = 3, AfieldInfluence = 2, AfieldEvery = 3;
    public const string LesserChar = "lesser_branch", AfieldCounter = "matches_found_afield";
    public static string AfieldKey(string suitorId) => "afield:" + suitorId;
    /// <summary>How many grown people one of the house could be matched with now.</summary>
    /// <summary>Those one of the house could fall for: grown, unwed, of another house of the Reach, near in years (fifteen) and not barred.
    /// Nobody else is courted by one choosing for themselves (the kin's own suits, below in Tick).</summary>
    public const int FallForYears = 15;
    public static IEnumerable<Character> Free(World w, Character k) =>
        w.LivingCharacters().Where(t => t.HouseId != k.HouseId && !World.Outsider(t.HouseId) && t.Age >= Adult && Math.Abs(t.Age - k.Age) <= FallForYears && Bar(w, k, t) == null);
    public static int GrownProspects(World w, Character s) => Prospects(w, s).Count(x => x.person.Age >= Adult);
    /// <summary>The house that would bring someone forward: at peace with the suitor's, no blood between them, and the one whose
    /// head thinks best of the suitor's head.</summary>
    public static House? AfieldHost(World w, Character s)
    {
        var ours = w.House(s.HouseId); var ourHead = ours != null ? Economy.HeadOf(w, ours) : null; if (ours == null) return null;
        return w.Houses.Values.Where(h => h.Id != ours.Id && !World.Outsider(h.Id) && !w.AtWar(h.Id, ours.Id) && !FeudSystem.Between(w, h.Id, ours.Id) && Economy.HeadOf(w, h) != null)
            .OrderByDescending(h => ourHead != null ? w.GetRelationship(Economy.HeadOf(w, h)!.Id, ourHead.Id)?.Disposition ?? 0 : 0).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
    }
    public static string? AfieldRefusal(World w, Character? head, Character? s, ActionPools? pools)
    {
        var house = head != null ? w.House(head.HouseId) : null;
        if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of the house can";
        if (s?.Alive != true || s.HouseId != house.Id) return "not of your house";
        if (s.Age < Adult) return $"{Pronoun.He(s)} {Pronoun.Is(s)} a child: a promise is sounded out among the children there are";   // he or she (round 2, A-01)
        if (s.Sex.Length == 0) return "no heirs could come of it";
        if (DynastySystem.Spouse(w, s) != null) return "already wed"; if (Promised(w, s.Id)) return "already promised";
        int have = GrownProspects(w, s);
        if (have >= AfieldBelow) return $"there are {have} who could be matched with them already";
        int last = w.Counter(AfieldKey(s.Id));
        if (last > 0 && w.Turn - last < AfieldEvery) return $"word went out for them in year {last}: it is {AfieldEvery} years before another can be found";
        if (AfieldHost(w, s) == null) return "no house at peace with yours has anyone to bring forward";
        return (pools?.Influence ?? 0) >= AfieldInfluence ? null : $"needs {AfieldInfluence} influence";
    }
    /// <summary>Word goes out, and a house brings forward someone of a lesser branch of its name for the one of yours. Returns them.</summary>
    public static Character FindAfield(World w, Character head, Character s, Creation.NameCatalog names, Rng.IRng rng)
    {
        var host = AfieldHost(w, s)!; int n = w.Counter(AfieldCounter) + 1; w.WorldCounters[AfieldCounter] = n; w.WorldCounters[AfieldKey(s.Id)] = w.Turn;
        string sex = s.Sex == "female" ? "male" : "female"; int age = Math.Clamp(s.Age + rng.NextInt(-6, 4), Adult, 60);
        if (sex == "female") age = Math.Min(age, DynastySystem.FertileMax - 8); if (Math.Abs(s.Age - age) > MostYearsApart) age = s.Age > age ? s.Age - MostYearsApart : s.Age + MostYearsApart;
        string given = names.IsEmpty ? $"Cousin {n}" : names.PickFree(host.Culture, sex, rng, w); string[] tracks = { "military", "stewardship", "law" };
        var found = new Character { Id = $"lesser_{host.Id}_{n}", Name = $"{given} {host.Name.Replace("House ", "")}", HouseId = host.Id, Age = age, Sex = sex, CareerTrack = tracks[rng.NextInt(0, tracks.Length)], CareerRank = age >= 26 ? 1 : 0 };
        found.Skills[found.CareerTrack == "military" ? "tactics" : found.CareerTrack == "law" ? "oratory" : "administration"] = 1 + rng.NextInt(0, 3);
        found.Flags.Add(LesserChar);
        w.Characters[found.Id] = found; host.Members.Add(found.Id); w.Pools[found.Id] = ActionPools.ForNpc();
        w.Log($"{head.Name} sent word further afield for a match for {s.Name}. {host.Name} brought forward {found.Name}, {age}, of a lesser branch of the name.");
        return found;
    }

    /// <summary>Are children likely of this match? Not when the woman is within five years of the end of her bearing years, or past them.</summary>
    public static bool CanBear(Character a, Character b) => (a.Sex == "female" ? a : b).Age <= DynastySystem.FertileMax - 5;

    // ---------------- courting ----------------

    public static string? BeginRefusal(World w, Character? head, Character? s, Character? t)
    {
        if (head?.Alive != true || s == null || s.HouseId != head.HouseId) return "not of your house";
        if (w.Courtships.Any(c => c.SuitorId == s.Id && !c.Incoming)) return $"{s.Name} is already paying court to someone";
        if (w.Courtships.Count(c => !c.Incoming && (!c.Own || c.SuitorId == w.ProtagonistId)) >= MaxCourtships) return "you have as many matches in hand as you can manage";
        return Bar(w, s, t);
    }

    /// <summary>Begin a suit. <paramref name="own"/>: the suitor chose for themselves (always so for the player's own character).
    /// Otherwise the head is arranging a match for one of the house, who has a view of it (<see cref="Courtship.Wish"/>).</summary>
    public static Courtship Begin(World w, Character s, Character t, int favourBonus = 0, bool own = false, string? said = null)
    {
        int n = w.Counter("courtships") + 1; w.WorldCounters["courtships"] = n;
        bool child = s.Age < Adult || t.Age < Adult; own = own || s.Id == w.ProtagonistId;
        var c = new Courtship { Id = "court_" + n, SuitorId = s.Id, TargetId = t.Id, Since = w.Turn, Favour = child ? 0 : Math.Clamp(StartFavour(w, s, t) + favourBonus, 0, 100), Consent = StartConsent(w, s, t), Weighed = StartConsent(w, s, t),
            Own = own, Wish = own ? 100 : child ? 50 : StartFavour(w, t, s) };
        SetDowry(w, c); w.Courtships.Add(c);
        // leave asked to court is asked no longer once a suit is begun (the Old Lion playthrough, 2026-12-16: the head was asked leave by one
        // already "paying court to someone", and could not grant it)
        if (s.Pursuit is { Request: AmbitionSystem.Love } asked) { asked.Request = ""; asked.RequestArg = ""; s.Flags.Remove(AmbitionSystem.AskingChar); }
        w.Log(said ?? (child ? $"{w.House(s.HouseId)?.Name} sounded out {w.House(t.HouseId)?.Name} about promising {s.Name} to {t.Name}."
            : s.Id == w.ProtagonistId ? $"{s.Name} began to pay court to {t.Name} of {w.House(t.HouseId)?.Name}."
            : own ? $"{s.Name} had begun, of {Pronoun.His(s)} own accord, to pay court to {t.Name} of {w.House(t.HouseId)?.Name}."
            : $"{w.House(s.HouseId)?.Name} looked to arrange a match between {s.Name} and {t.Name} of {w.House(t.HouseId)?.Name}."));
        return c;
    }

    public static string? ActRefusal(World w, Courtship? c, string act)
    {
        if (c == null || c.Incoming) return "no such suit";
        if (c.Betrothed) return "the match is agreed";
        if (c.ActedTurn >= w.Turn) return "one thing a year; let it rest until the next";
        bool child = IsChildMatch(w, c);
        return act switch
        {
            ActTime => child ? "they are a child; this is for the families" : IsKinSuit(w, c) ? "their courting is their own affair; you can help with the family" : null,
            ActGift => (w.TreasuryOf(c.SuitorId)?.Credits ?? 0) >= GiftCredits ? null : "the house cannot spare the credits",
            ActFamily => null,
            ActRival => c.RivalId.Length > 0 ? null : "no rival presses the suit",
            _ => "no such thing to do"
        };
    }

    /// <summary>What putting the case to the other family moves their yes by: 6, and 2 for each point of the better of the oratory and
    /// diplomacy of the head of the suitor's house, who speaks.</summary>
    public static int FamilyGain(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId); var head = s == null ? null : Head(w, s.HouseId) ?? s;
        return head == null ? 0 : 6 + Math.Max(head.Skill("oratory"), head.Skill("diplomacy")) * 2;
    }

    /// <summary>What a year's act is worth, said before it is done, from the same sums <see cref="Act"/> uses (docs/PLAYTHROUGH.md,
    /// Easy: "what a courtship lever is worth before pulling it").</summary>
    public static string ActSays(World w, Courtship c, string act)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId); if (s == null || t == null) return "";
        var head = Head(w, s.HouseId) ?? s;
        switch (act)
        {
            case ActTime: return $"Their favour +{6 + s.Skill("charisma") * 2 + (Spark(s.Id, t.Id) > 8 ? 3 : 0)} (now {c.Favour}).";
            case ActGift: return $"{(IsChildMatch(w, c) ? "" : "Their favour +5, and the ")}{(IsChildMatch(w, c) ? "The " : "")}family's yes +4 (now {c.Consent}, and they agree at {AcceptAt}).";
            case ActFamily: return $"The family's yes +{FamilyGain(w, c)} (now {c.Consent}, and they agree at {AcceptAt}): {head.Name} speaks, and it is the better of their oratory and diplomacy that counts.";
            default: return $"The rival's standing −{10 + head.Skill("intrigue") * 3} (now {Counted.Figure(c.RivalStanding)}; the rival carries the match at {RivalWinsAt}). {Math.Max(5, 35 - head.Skill("intrigue") * 6)} times in 100 it is traced to you, and then the family's yes falls by 10.";
        }
    }

    /// <summary>The courtship a wedding ends, as the chronicle remembers it (round 3: "the wedding chronicle line lists the dowry like a
    /// receipt"): how long the suit ran, or that the two were promised as children, and whose suit it beat. "" where there was no suit.</summary>
    /// <summary>The year a suit was first heard of: a suit for a hand of the player's house is asked as the year ends (the houses make their
    /// matches then), and heard in the year that follows, so "a year after he first asked" was said of a suit asked for and taken in the
    /// one year the player knew of it (the Circling Heir playthrough, 2026-12-16).</summary>
    public static int HeardIn(Courtship c) => c.Incoming ? c.Since + 1 : c.Since;

    /// <summary>A suit the head made for one of the house: not their own choosing, nor another house's suit for them.</summary>
    public static bool ArrangedByHead(Courtship c) => !c.Own && !c.Incoming;
    public static string CourtedSays(World w, Character a, Character b)
    {
        var c = w.Courtships.Where(x => x.SuitorId == a.Id && x.TargetId == b.Id || x.SuitorId == b.Id && x.TargetId == a.Id).OrderBy(x => x.Since).FirstOrDefault();
        if (c == null || w.Char(c.SuitorId) is not { } s) return "";
        int years = Math.Max(0, w.Turn - HeardIn(c));
        // the one who asked is one of the two the line has just named: "she", not the name a third time (the Academy playthrough, 2026-12-16)
        string asker = (s.Id == a.Id || s.Id == b.Id) && Pronoun.He(s) != "they" ? Pronoun.He(s) : s.Name;
        // a match the head arranged was sought by the head, not asked for by the one who weds (dynast I10: "two years after Oren first
        // asked", of a match Oren did not want)
        string span = c.Betrothed ? ", as they were promised as children"
            : ArrangedByHead(c) ? (years == 0 ? ", the same year the match was sought" : years == 1 ? ", a year after the match was first sought" : $", {Counted.Word(years)} years after the match was first sought")
            : years == 0 ? $", the same year {asker} first asked" : years == 1 ? $", a year after {asker} first asked" : $", {Counted.Word(years)} years after {asker} first asked";
        var rival = w.Char(c.RivalId) ?? w.Courtships.Where(x => x.TargetId == c.TargetId && x.SuitorId != c.SuitorId).OrderBy(x => x.Id, StringComparer.Ordinal).Select(x => w.Char(x.SuitorId)).FirstOrDefault();
        return rival != null && rival.Id != a.Id && rival.Id != b.Id ? $"{span}, over {rival.Name}'s suit" : span;
    }

    /// <summary>The ways a year's act for a courtship is told (round 3: a scene, not a figure): by the act, a hash of the suit and the year.
    /// {S} the suitor, {T} the one courted, {TH} the courted one's house, {SH} the suitor's house, {R} a rival, {his} the suitor's.</summary>
    private static readonly string[] TimeSays =
    {
        "{S} spent what time the year allowed with {T}.",
        "{S} and {T} walked the long gallery together most evenings of the season, and were seen to.",
        "{S} sat beside {T} at three dinners running, which none of the hosts had arranged.",
        "{S} wrote to {T} through the year, and {T} wrote back, at length.",
    };
    private static readonly string[] GiftSays =
    {
        "A gift went from {SH} to {T}'s family, and was noticed.",
        "A gift of plate went from {SH} to {TH}, with a letter in {S}'s own hand.",
        "{SH} sent old star charts in a cedar case to {T}'s family. They were hung in the hall.",
    };
    private static readonly string[] HiddenSays =
    {
        "Word was put about against {R}'s suit. It did the suit no good.",
        "A story about {R} went round the dinners of the season. Nobody could say where it began.",
    };
    private static readonly string[] TracedSays =
    {
        "Word was put about against {R}'s suit, and it was traced to {SH}. {T}'s family did not like it.",
        "A story about {R} went round the dinners of the season, and came back with {SH}'s name on it. {T}'s family did not like it.",
    };
    private static int Telling(Courtship c, string act, int turn, int n) => (int)(Hash(c.Id + ":" + act + ":" + turn) % (uint)n);
    private static string ActSays(World w, Courtship c, string act, string[] pool, Character s, Character t, Character? rival) =>
        pool[Telling(c, act, w.Turn, pool.Length)]
            .Replace("{SH}", w.House(s.HouseId)?.Name ?? s.Name).Replace("{TH}", w.House(t.HouseId)?.Name ?? "their house")
            .Replace("{S}", s.Name).Replace("{T}", t.Name).Replace("{R}", rival?.Name ?? "the other").Replace("{his}", Pronoun.His(s));

    /// <summary>The year's one act for a courtship. Returns a line saying what came of it.</summary>
    public static string Act(World w, Courtship c, string act)
    {
        var s = w.Char(c.SuitorId)!; var t = w.Char(c.TargetId)!; c.ActedTurn = w.Turn; string line;
        switch (act)
        {
            case ActTime:
                int gain = 6 + s.Skill("charisma") * 2 + (Spark(s.Id, t.Id) > 8 ? 3 : 0);
                c.Favour = Math.Min(100, c.Favour + gain);
                line = ActSays(w, c, act, TimeSays, s, t, null); c.Acts.Add($"{act}:{w.Turn}:{Telling(c, act, w.Turn, TimeSays.Length)}"); break;
            case ActGift:
                w.TreasuryOf(s.Id)!.Credits -= GiftCredits;
                if (!IsChildMatch(w, c)) c.Favour = Math.Min(100, c.Favour + 5);
                c.Consent = Math.Min(100, c.Consent + 4);
                line = ActSays(w, c, act, GiftSays, s, t, null); c.Acts.Add($"{act}:{w.Turn}:{Telling(c, act, w.Turn, GiftSays.Length)}"); break;
            case ActFamily:
                var head = Head(w, s.HouseId) ?? s;
                c.Consent = Math.Min(100, c.Consent + FamilyGain(w, c));
                // whose match it was, named (the persona playtest, B-22: "made the case for the match to House Ashkar" named nobody)
                bool sat = Hash(c.Id + ":family:" + w.Turn) % 2 == 1; c.Acts.Add($"{act}:{w.Turn}:{(sat ? 1 : 0)}");
                line = head.Id == s.Id
                    ? (sat ? $"{head.Name} called on {w.House(t.HouseId)?.Name} in person and made {Pronoun.His(head)} own case for the match with {t.Name}, over a long afternoon." : $"{head.Name} made {Pronoun.His(head)} own case to {w.House(t.HouseId)?.Name} for the match with {t.Name}.")
                    : (sat ? $"{head.Name} dined with the head of {w.House(t.HouseId)?.Name} and spoke for {s.Name}'s match with {t.Name} between the courses." : $"{head.Name} made the case to {w.House(t.HouseId)?.Name} for {s.Name}'s match with {t.Name}."); break;
            default:
                var actor = Head(w, s.HouseId) ?? s; var rival = w.Char(c.RivalId);
                c.RivalStanding = Math.Max(0, c.RivalStanding - 10 - actor.Skill("intrigue") * 3);
                bool exposed = Hash(c.Id + ":undermine:" + w.Turn) % 100 < Math.Max(5, 35 - actor.Skill("intrigue") * 6); c.Acts.Add($"{act}:{w.Turn}:{(exposed ? 1 : 0)}");
                if (exposed)
                {
                    c.Consent = Math.Max(0, c.Consent - 10); Sour(w, rival, s, -25); Mark(w, ExposedFlag);
                    line = ActSays(w, c, act, TracedSays, s, t, rival);
                }
                else line = ActSays(w, c, act, HiddenSays, s, t, rival);
                break;
        }
        w.Log(line); return line;
    }

    // ---------------- the contract ----------------

    // The customary dowry is set by the match (docs/MARRIAGE.md, "The contract"; the persona playtest, round 1, I-08: "every candidate asks
    // the same dowry", and it "follows my wealth, which is all in goods"): the rank of both houses, what the bride's house has in coin and
    // in land that pays, never its goods at the market's price, and the groom's own standing, so two suitors ask two sums.
    public const int DowryLeast = 6, DowryMost = 60, DowryPerRank = 3, DowryCoinPer = 20, DowryCoinMost = 15, DowryPerWorld = 2, DowryLandMost = 8, DowryGroomMost = 10, DowryHead = 4;

    /// <summary>What custom expects to pass with this bride to this groom, in the parts it is made of, which add up to it (before it is held
    /// between <see cref="DowryLeast"/> and <see cref="DowryMost"/>).</summary>
    public static List<(string what, int worth)> DowryParts(World w, Character bride, Character? groom)
    {
        var bh = w.House(bride.HouseId); string gh = groom?.HouseId ?? bride.HouseId;
        int coin = Math.Clamp(Math.Max(0, bh?.Treasury.Credits ?? 0) / DowryCoinPer, 0, DowryCoinMost);
        int land = Math.Min(DowryLandMost, (bh == null ? 0 : w.HoldingsOf(bh.Id).Count(h => h.IsPlanet)) * DowryPerWorld);
        int standing = groom == null ? 0 : Math.Min(DowryGroomMost, groom.CareerRank * 2 + LifeSystem.Renown(groom) / 10) + (w.House(groom.HouseId) is { } hg && Economy.HeadOf(w, hg)?.Id == groom.Id ? DowryHead : 0);
        var parts = new List<(string, int)> { ("custom's least", DowryLeast), ("the rank of the two houses", (Rank(w, bride.HouseId) + Rank(w, gh)) * DowryPerRank) };
        if (coin > 0) parts.Add(("the coin in the bride's house's treasury", coin));
        if (land > 0) parts.Add(("the worlds that pay it", land));
        if (standing > 0) parts.Add((groom != null && groom.Id == w.ProtagonistId ? "your own standing as the groom" : $"the groom's own standing", standing));
        return parts;
    }
    /// <summary>What custom expects to pass with this bride to this groom: set by the match, so it differs from suitor to suitor.</summary>
    public static int CustomaryDowry(World w, Character bride, Character? groom) => Math.Clamp(DowryParts(w, bride, groom).Sum(p => p.worth), DowryLeast, DowryMost);
    /// <summary>The customary dowry in words, with its parts: "2,400: custom's least 600, the rank of the two houses 900, ...".</summary>
    public static string DowrySays(World w, Character bride, Character? groom) =>
        $"Custom asks {Money.Credits(CustomaryDowry(w, bride, groom))} with {bride.Name}, set by the match: " + string.Join(", ", DowryParts(w, bride, groom).Select(p => $"{p.what} {Money.Show(p.worth)}"))
        + $". Goods in store do not count, only coin and worlds that pay; it is never less than {Money.Show(DowryLeast)} nor more than {Money.Show(DowryMost)}.";
    /// <summary>What custom expects with a bride of this house when no groom is in view: her house's part alone (the first of its people of
    /// marrying age stands for her).</summary>
    public static int CustomaryDowry(World w, string brideHouseId)
    {
        var bride = w.LivingCharacters().Where(c => c.HouseId == brideHouseId).OrderByDescending(c => c.Sex == "female").ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        return bride == null ? DowryLeast : CustomaryDowry(w, bride, null);
    }
    /// <summary>What the house of one of yours can put to a dowry: its treasury, and the head's purse where the house pays dowries out of
    /// it. A match whose customary dowry is more is marked in the table before a suit is begun (docs/QOL_PLAYTEST.md, item 13).</summary>
    public static long DowryMeans(World w, Character ours) =>
        (w.TreasuryOf(ours.Id)?.Credits ?? 0) + (w.House(ours.HouseId) is { DowryFromPurse: true } oh && oh.Id == w.Protagonist?.HouseId ? Math.Max(0, w.Protagonist!.Purse) : 0);
    public static int DowryAmount(World w, string brideHouseId, string level) => level == Rich ? CustomaryDowry(w, brideHouseId) * 2 : level == Customary ? CustomaryDowry(w, brideHouseId) : 0;
    /// <summary>The dowry of these terms for this match: nothing, the customary sum, or twice it.</summary>
    public static int DowryAmount(World w, Character bride, Character? groom, string level) => level == Rich ? CustomaryDowry(w, bride, groom) * 2 : level == Customary ? CustomaryDowry(w, bride, groom) : 0;
    /// <summary>The dowry of these terms for a suit: nothing, the suit's customary sum (<see cref="SuitDowry"/>), or twice it.</summary>
    public static int DowryAmount(World w, Courtship c, string level)
    {
        int sum = SuitDowry(w, c); return level == Rich ? sum * 2 : level == Customary ? sum : 0;
    }
    /// <summary>The bride and the groom of a suit: the bride is whichever of the two is a woman. Null when either is gone.</summary>
    public static (Character bride, Character groom)? BrideOf(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId); if (s == null || t == null) return null;
        var bride = s.Sex == "female" ? s : t; return (bride, bride == s ? t : s);
    }
    /// <summary>The customary dowry of a suit: the sum set on the day the match was first offered (<see cref="Courtship.DowrySum"/>), held
    /// to the wedding, so the offer, the terms, the payment and the chronicle say one figure (the persona playtest, round 2, M-01). A suit
    /// not yet set (a match by treaty, asked and made the same day) reckons it now.</summary>
    public static int SuitDowry(World w, Courtship c)
    {
        if (c.DowrySum > 0) return c.DowrySum;
        return BrideOf(w, c) is { } p ? CustomaryDowry(w, p.bride, p.groom) : 0;
    }
    /// <summary>Set a suit's customary dowry, once: on the day it is begun or brought, or (a save from before it was kept) at the year's turn.</summary>
    public static void SetDowry(World w, Courtship c)
    {
        if (c.DowrySum > 0) return;
        int sum = SuitDowry(w, c); if (sum > 0) { c.DowrySum = sum; c.DowrySetIn = w.Turn; }
    }
    /// <summary>The suit's customary dowry in words: the sum, the day it was set, and its parts while they still add up to it.</summary>
    public static string DowrySays(World w, Courtship c)
    {
        if (BrideOf(w, c) is not { } p) return "";
        if (c.DowrySum <= 0) return DowrySays(w, p.bride, p.groom);
        bool same = CustomaryDowry(w, p.bride, p.groom) == c.DowrySum;
        return $"Custom asks {Money.Credits(c.DowrySum)} with {p.bride.Name}. It was set on the day the match was first put, in year {c.DowrySetIn}, and holds to the wedding, "
            + (same ? "from " + string.Join(", ", DowryParts(w, p.bride, p.groom).Select(x => $"{x.what} {Money.Show(x.worth)}"))
                    : "from the rank of the two houses, the coin and paying worlds of the bride's house and the groom's own standing as they stood that day")
            + $". Goods in store do not count, only coin and worlds that pay; it is never less than {Money.Show(DowryLeast)} nor more than {Money.Show(DowryMost)}.";
    }

    /// <summary>Who would pay a dowry, and how much would come: the bride's own half of her purse toward her portion (a bride of the
    /// player's house, up to half the sum), the head's purse where the house pays dowries out of it, then the treasury, to what it holds.
    /// The one reckoning the wedding pays by and every offer shows (M-01: "the suit box said +3,300 credits and the result was +1,400").</summary>
    public readonly record struct DowryPay(int Due, int Hers, int Purse, int Treasury)
    {
        /// <summary>What would pass with the bride: never more than <see cref="Due"/>.</summary>
        public int Paid => Hers + Purse + Treasury;
        /// <summary>The bride's house cannot raise all of it now.</summary>
        public bool Short => Paid < Due;
    }
    public static DowryPay DowryPays(World w, Character bride, int due)
    {
        var from = w.House(bride.HouseId); if (due <= 0 || from == null) return new DowryPay(Math.Max(0, due), 0, 0, 0);
        string? mine = w.Protagonist?.HouseId; var giver = from.DowryFromPurse && from.Id == mine ? w.Protagonist : null;
        int hers = from.Id == mine && bride.Id != w.ProtagonistId ? Math.Clamp(bride.Purse / 2, 0, due / 2) : 0;
        int own = giver is { Alive: true } ? Math.Clamp(giver.Purse, 0, due - hers) : 0;
        return new DowryPay(due, hers, own, Math.Min(due - hers - own, Math.Max(0, from.Treasury.Credits)));
    }
    /// <summary>What a suit's dowry on these terms would bring or cost, as it would be paid today.</summary>
    public static DowryPay DowryPays(World w, Courtship c, string level) => BrideOf(w, c) is { } p ? DowryPays(w, p.bride, DowryAmount(w, c, level)) : default;
    /// <summary>The line the bride's house books its dowry under: "The dowry of Mira Voss, to House Thalen". A bride of the player's house
    /// whose purse is empty or in debt when the wedding comes puts nothing toward her portion, whatever the offer said while her purse held
    /// something, and the line says so: "..., all from the treasury: her own purse is in debt" (the political player's round 3, bug 32: "the
    /// report said Mira Voss puts 300 of her own toward it, the treasury 2,200; the treasury paid 2,500", her purse lost at the tables between).</summary>
    public static string DowryBooked(World w, Character bride, House from, House to, DowryPay pay) =>
        $"The dowry of {bride.Name}, to {to.Name}" + (from.Id == w.Protagonist?.HouseId && bride.Id != w.ProtagonistId && pay.Hers == 0 && bride.Purse <= 0 && pay.Treasury > 0
            ? $", all from the treasury: {bride.Name}'s own purse is {(bride.Purse < 0 ? "in debt" : "empty")}" : "");   // by name, not "her": the head may be a woman too (round 4, the dynast, I17)
    /// <summary>Where what was raised of a dowry came from, every part named, the treasury with what it held then: "Dorrit puts 300 of her
    /// own, your purse 1,000, the treasury 1,100, all it held" (round 4, the dynast, I17: "the treasury could find 2,400", and the treasury
    /// holding 4,772 when the brief was read).</summary>
    public static string DowryFound(Character bride, DowryPay pay)
    {
        var parts = new List<string>();
        if (pay.Hers > 0) parts.Add($"{bride.Name} {Money.Show(pay.Hers)} of {Pronoun.His(bride)} own");
        if (pay.Purse > 0) parts.Add($"your purse {Money.Show(pay.Purse)}");
        parts.Add(pay.Treasury > 0 ? $"the treasury {Money.Show(pay.Treasury)}, all it held then" : "the treasury nothing, for it held nothing then");
        return SenateSystem.AndList(parts);
    }
    /// <summary>The dowry of an offer in words, as it would be paid, and why (newcomer W8: "he proposes and I pay him?"): "3,800 credits, yours to pay as the bride's house (Hanne puts 400 of her own toward it, the
    /// treasury 3,400)", or "3,300 credits, theirs to pay, of which House Severin can raise 1,400 now". Empty for no dowry.</summary>
    public static string DowryOffer(World w, Courtship c, string level)
    {
        if (BrideOf(w, c) is not { } p) return "";
        var pay = DowryPays(w, c, level); if (pay.Due <= 0) return "";
        bool wePay = p.bride.HouseId == w.Protagonist?.HouseId; var from = w.House(p.bride.HouseId);
        var parts = new List<string>();
        if (pay.Hers > 0) parts.Add($"{p.bride.Name} puts {Money.Show(pay.Hers)} of her own toward it, as her purse stands now");
        if (pay.Purse > 0) parts.Add($"your purse {Money.Show(pay.Purse)}");
        if (wePay && parts.Count > 0) parts.Add($"the treasury {Money.Show(pay.Treasury)}");
        string said = $"{Money.Credits(pay.Due)}, {(wePay ? "yours to pay as the bride's house" : "theirs to pay as the bride's house")}" + (parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "");
        // "of which", not ", and": the offer is said in a list of terms, where a second "and" read as another term (the Risen Officer run)
        if (pay.Short) said += wePay ? $", of which your house can raise {Money.Show(pay.Paid)} now" : $", of which {HouseSaid(from)} can raise {Money.Show(pay.Paid)} now";
        return said;
    }
    /// <summary>A house named as a house: "House Vane", "The Crown's Own"; "no house".</summary>
    public static string HouseSaid(House? h) => h == null ? "no house" : h.Name.StartsWith("House ", StringComparison.Ordinal) || h.Name.StartsWith("The ", StringComparison.Ordinal) ? h.Name : "House " + h.Name;

    /// <summary>Whose name the children would carry with nothing agreed: the head of a house keeps the seat's children, otherwise the
    /// greater house does, otherwise the father's.</summary>
    public static string DefaultNameHouse(World w, Character x, Character y)
    {
        var mother = x.Sex == "female" ? x : y; var father = x.Sex == "female" ? y : x;
        bool motherKeeps = mother.Id == w.ProtagonistId || (father.Id != w.ProtagonistId && Rank(w, mother.HouseId) > Rank(w, father.HouseId));
        return motherKeeps ? mother.HouseId : father.HouseId;
    }

    private static (Character ours, Character theirs) Sides(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId)!; var t = w.Char(c.TargetId)!; return c.Incoming ? (t, s) : (s, t);
    }

    /// <summary>What offering no dowry with a bride of yours costs with the other family: <see cref="NoDowryCost"/> for a match of equals,
    /// <see cref="NoDowryPerRank"/> less for each step their house stands below yours and more for each above (the persona playtest, round 1,
    /// I-08: "'None' costs only −8 of the family's yes").</summary>
    public const int NoDowryCost = 16, NoDowryPerRank = 4, NoDowryLeast = 6, NoDowryMost = 28;
    public static int NoDowry(World w, Character ours, Character theirs) => Math.Clamp(NoDowryCost + (Rank(w, theirs.HouseId) - Rank(w, ours.HouseId)) * NoDowryPerRank, NoDowryLeast, NoDowryMost);

    /// <summary>What the terms asked add to or take from the other family's willingness.</summary>
    public static int Terms(World w, Courtship c, string dowry, string childrenTo)
    {
        var (ours, theirs) = Sides(w, c); bool weReceive = theirs.Sex == "female"; int v = 0;
        v += weReceive ? dowry switch { None => 8, Rich => -14, _ => 0 } : dowry switch { None => -NoDowry(w, ours, theirs), Rich => 12, _ => 0 };
        string custom = DefaultNameHouse(w, ours, theirs);
        if (childrenTo == ours.HouseId && custom != ours.HouseId) v -= 15;
        if (childrenTo == theirs.HouseId && custom == ours.HouseId) v += 15;
        return v;
    }

    public const int OldFriendMatch = 10, OldEnemyMatch = -15, ApartYears = 3, DivorceRegard = -20, WarStrain = 8, FeudStrain = 5;
    /// <summary>Old ties in a match (docs/LIFE.md): a family whose head has been the player's friend for years is the readier to
    /// marry into the player's house; one whose head is an old enemy is not.</summary>
    public static int OldTie(World w, Character theirs)
    {
        var p = w.Protagonist; var head = Head(w, theirs.HouseId); if (p == null || head == null || theirs.HouseId == p.HouseId) return 0;
        return head.Flags.Contains(LifeSystem.OldFriendChar) ? OldFriendMatch : head.Flags.Contains(LifeSystem.OldEnemyChar) ? OldEnemyMatch : 0;
    }

    /// <summary>Why the match cannot be put on these terms at all: the dowry is the house's to pay and it cannot raise it. Asking anyway
    /// would read as the other family's no (a Fallen House playthrough: a rich dowry of 5,000 offered with 4,600 to hand, and "House
    /// Thalen would not agree to the match on the terms offered"), so it is not asked.</summary>
    public static string? DowryRefusal(World w, Courtship c, string dowry)
    {
        var (ours, theirs) = Sides(w, c);
        return theirs.Sex != "female" && DowryAmount(w, c, dowry) is > 0 and var asked && DowryPays(w, ours, asked) is { Short: true } raise
            ? $"the house cannot pay such a dowry: {Money.Credits(asked)}, and it can raise {Money.Show(raise.Paid)} of it now" : null;
    }

    /// <summary>Would the other family agree to the match on these terms? With the reckoning and, if not, why.</summary>
    public static (bool ok, int score, string why) Answer(World w, Courtship c, string dowry, string childrenTo)
    {
        var (ours, theirs) = Sides(w, c); bool child = IsChildMatch(w, c); bool weReceive = theirs.Sex == "female";
        // what the house could raise, as the wedding would pay it and the offer says it (round 4, the dynast, I24: "The house cannot pay
        // such a dowry" of 4,200, with no word of what it could)
        if (DowryRefusal(w, c, dowry) is { } unpaid) return (false, 0, unpaid);
        // the reckoning, each part named, so the refusal adds up from figures the page shows (dynast I4: "family 57, their yes −16 for no
        // dowry", yet "the match stands at 45": the children's name and the old tie were in it, unsaid)
        var parts = new List<(string what, int by)>();
        if (c.Incoming)
            parts.Add(("their asking, and the houses' standing", 62 + Math.Clamp(((w.House(ours.HouseId)?.Legitimacy ?? 0) - (w.House(theirs.HouseId)?.Legitimacy ?? 0)) / 2, -10, 15)));   // they asked: custom's terms are always enough
        else
        {
            if (!child && c.Favour < UnwillingBelow) return (false, 0, $"{theirs.Name} will not have it, whatever the family says");
            if (!child && !c.Own && c.Wish < WillNotBelow && Wilful(ours)) return (false, 0, $"{ours.Name} will not be married to {theirs.Name}, whatever you say");
            parts.Add(("the family's yes", c.Consent));
            if (!child) parts.Add(($"{theirs.Name.Split(' ')[0]}'s favour", c.Favour >= LoveAt ? 15 : c.Favour < 25 ? -10 : 0));
        }
        int dowryBy = Terms(w, c, dowry, ""), nameBy = Terms(w, c, dowry, childrenTo) - dowryBy;
        parts.Add(("the dowry", dowryBy)); parts.Add(("the children's name", nameBy));
        parts.Add((OldTie(w, theirs) > 0 ? "an old friend at their head" : "an old enemy at their head", OldTie(w, theirs)));
        parts.Add(("land settled on " + ours.Name.Split(' ')[0], WealthSystem.EstateMatchOf(w, ours)));   // and land settled on our own counts with their family (docs/WEALTH.md, "Things worth a rich house's money")
        int score = parts.Sum(x => x.by);
        string made = string.Join(", ", parts.Where((x, i) => i == 0 || x.by != 0).Select((x, i) => i == 0 ? $"{x.what} {Counted.Figure(x.by)}" : $"{x.what} {Counted.Signed(x.by)}"));
        return score >= AcceptAt ? (true, score, "they will agree") : (false, score, $"they will refuse: the match stands at {Counted.Figure(score)} with them ({made}) and needs {AcceptAt}");
    }

    /// <summary>Whether the other family would refuse even the best terms the house could offer: no dowry asked of a bride's house (or a
    /// rich one paid, if the house can raise it), and the children to carry their name.</summary>
    public static bool BestTermsRefused(World w, Courtship c)
    {
        var (_, theirs) = Sides(w, c);
        string dowry = theirs.Sex == "female" ? None : DowryRefusal(w, c, Rich) == null ? Rich : DowryRefusal(w, c, Customary) == null ? Customary : None;
        return !Answer(w, c, dowry, theirs.HouseId).ok;
    }

    /// <summary>A courtship as it would stand on its first day, not yet begun: what a match by treaty is judged on
    /// (docs/PLAYTHROUGH.md, Medium, Family, F10, F11 and P18).</summary>
    public static Courtship FirstDay(World w, Character s, Character t)
    {
        bool child = s.Age < Adult || t.Age < Adult, own = s.Id == w.ProtagonistId;
        return new Courtship { Id = "", SuitorId = s.Id, TargetId = t.Id, Since = w.Turn, Favour = child ? 0 : StartFavour(w, s, t), Consent = StartConsent(w, s, t), Own = own, Wish = own ? 100 : child ? 50 : StartFavour(w, t, s) };
    }
    /// <summary>Would the other family agree to a match by treaty, on these terms? A treaty is the question put on the first day:
    /// it is answered by the same reckoning as a courtship, with nothing yet done to move it.</summary>
    public static (bool ok, int score, string why) TreatyAnswer(World w, Character s, Character t, string dowry = Customary, string childrenTo = "") => Answer(w, FirstDay(w, s, t), dowry, childrenTo);

    /// <summary>What kind of marriage a suit agreed now would make: for love, for advantage, or arranged.</summary>
    public static string KindOf(Courtship c) => c.Incoming ? (c.Favour >= LoveAt ? Love : Arranged) : !c.Own && c.Wish < 40 ? Arranged : c.Favour >= LoveAt ? Love : Advantage;

    /// <summary>The confirm before a match is made (the persona playtest, round 2, M-17: "accepting a marriage has no confirmation box, though
    /// taking a client does"): "Marry Kael Rourke?", and what it does, each in one plain sentence: the dowry as it would be paid, the regard the
    /// other house's head would hold while the marriage stands, whose name the children carry, and the heir.</summary>
    public static (string title, string body, string yes) WeddingConfirm(World w, Courtship c, string dowry, string childrenTo)
    {
        var (ours, theirs) = Sides(w, c); if (ours == null || theirs == null) return ("", "", "");
        var p = w.Protagonist; bool you = p != null && ours.Id == p.Id; bool child = IsChildMatch(w, c); var th = w.House(theirs.HouseId);
        string title = child ? $"Promise {ours.Name} to {theirs.Name}?" : you ? $"Marry {theirs.Name}?" : $"Marry {ours.Name} to {theirs.Name}?";
        var said = new List<string>();
        string offer = DowryOffer(w, c, dowry);
        said.Add(offer.Length == 0 ? "The dowry: none." : $"The dowry: {offer}.");
        // the tie of kin with the other house's head, as LastingRegard will hold it (its worth, with the marriages there already)
        if (p != null && th != null && Economy.HeadOf(w, th) is { Alive: true } head && head.Id != p.Id)
        {
            if (head.Id == theirs.Id)
                said.Add($"{theirs.Name} heads {HouseSaid(th)}: {(you ? "you will think" : $"{ours.Name} and {theirs.Name} will think")} {(KindOf(c) == Love ? 30 : 20)} the better of each other as husband and wife.");
            else
            {
                int worth = LastingRegard.KinBase + (dowry == Rich ? LastingRegard.KinRich : dowry == Customary && DowryPays(w, c, dowry).Paid > 0 ? LastingRegard.KinCustomary : 0);
                var there = LastingRegard.Kin(w).TryGetValue(th.Id, out var list) ? list : new List<Marriage>();
                int best = there.Select(LastingRegard.Worth).DefaultIfEmpty(0).Max();
                int tie = Math.Min(LastingRegard.KinMost, Math.Max(worth, best) + LastingRegard.KinMore * there.Count), now = LastingRegard.KinHeld(w, head.Id, p.Id);
                said.Add($"{head.Name}, who heads {HouseSaid(th)}, will think {Presentation.Regard.Signed(tie)} of you {(child ? "once they are wed, and " : "")}while the marriage stands, as kin by marriage{(now > 0 ? $" ({Presentation.Regard.Signed(tie - now)} on the {Presentation.Regard.Signed(now)} held now)" : "")}.");
            }
        }
        string names = childrenTo.Length > 0 ? childrenTo : DefaultNameHouse(w, ours, theirs);
        said.Add($"The children will carry the name of {HouseSaid(w.House(names))}{(childrenTo.Length > 0 ? ", as the contract says" : ", as custom gives it")}.");
        if (you && p != null)
        {
            var heir = DynastySystem.FindHeir(w, p);
            said.Add(heir == null ? "You have no heir: a child of this marriage would be the first."
                : heir.FatherId == p.Id || heir.MotherId == p.Id ? $"Your heir is {heir.Name}, and stays so."
                : w.House(p.HouseId)?.NamedHeirId == heir.Id ? $"Your heir is {heir.Name}, {Presentation.Kinship.Said(w, heir)}, whom you named, and stays so when a child of yours is born."   // dynast I5: the named heir held
                : $"Your heir is {heir.Name}, {Presentation.Kinship.Said(w, heir)}, until a child of yours is born.");
        }
        if (child) said.Add("They wed when both are of age.");
        // the asking as a scene, before the terms: who answers, and what they remember of the suit (round 3, family)
        string scene = Presentation.SuitScenes.Asking(w, c);
        return (title, (scene.Length > 0 ? scene + " " : "") + string.Join(" ", said), child ? "Make the promise" : you ? "Marry" : "Make the marriage");
    }

    /// <summary>Put the match to the other family. Agreed: a wedding, or a betrothal if either is a child. Refused: it costs a little
    /// of their goodwill to have been asked too soon.</summary>
    public static bool Propose(World w, Courtship c, string dowry, string childrenTo)
    {
        var (ok, _, _) = Answer(w, c, dowry, childrenTo); var s = w.Char(c.SuitorId)!; var t = w.Char(c.TargetId)!;
        if (!ok)
        {
            // the terms were the best that could be offered, so it was not the terms (the Risen Officer playthrough of 2026-12-17: no dowry
            // asked of the bride's house, and "on the terms offered" and "ask better" for a no that was the houses' standing)
            bool terms = !BestTermsRefused(w, c);
            c.Consent = Math.Max(0, c.Consent - 5);
            // the answer as a scene, said by the one who gave it (round 3, family)
            string no = Presentation.SuitScenes.Answered(w, c, false, terms);
            // asked again and refused again, it is said as again, not in the words of the year before (the Risen Officer playthrough of
            // 2026-12-17: the same refusal, word for word, four years running)
            bool again = c.AskedTurn >= 0 && c.AskedTurn < w.Turn;
            w.Log(terms ? $"{HouseSaid(w.House(t.HouseId))} would not agree to the match between {s.Name} and {t.Name} on the terms offered{(again ? ", any more than the last time" : "")}.{(no.Length > 0 ? " " + no : "")}"
                : again ? $"{HouseSaid(w.House(t.HouseId))} refused the match between {s.Name} and {t.Name} again. It had never been the terms.{(no.Length > 0 ? " " + no : "")}"
                : $"{HouseSaid(w.House(t.HouseId))} would not agree to the match between {s.Name} and {t.Name}, and it was not the terms: none better could have been offered.{(no.Length > 0 ? " " + no : "")}");
            return false;
        }
        if (Presentation.SuitScenes.Answered(w, c, true) is { Length: > 0 } yes) w.Log(yes);   // the yes, before the wedding line (round 3)
        if (IsChildMatch(w, c))
        {
            c.Betrothed = true; c.Dowry = dowry; c.ChildrenTo = childrenTo; c.RivalId = ""; c.RivalStanding = 0;
            w.Log($"{s.Name} of {w.House(s.HouseId)?.Name} was promised to {t.Name} of {w.House(t.HouseId)?.Name}. They would wed when both were of age.");
            return true;
        }
        string kind = KindOf(c);
        // what the house's own member thinks of having it settled for them
        var head = w.Protagonist; var member = c.Incoming ? t : s; int wish = c.Incoming ? c.Favour : c.Wish; bool theirOwn = !c.Incoming && c.Own;
        if (head != null && member.Id != head.Id)
        {
            if (theirOwn) Sour(w, member, head, 10);
            else if (wish < UnwillingWish) { Sour(w, member, head, member.NatureTraits.Contains("Loyal") ? -8 : -20); w.Log($"{member.Name} did not want the match, and would remember who made it."); }
            else if (wish >= LoveAt) Sour(w, member, head, 6);
        }
        Wed(w, s, t, kind, dowry, childrenTo, favour: c.Incoming ? c.Favour : Math.Min(c.Favour, c.Own ? 100 : c.Wish + 20), due: DowryAmount(w, c, dowry));
        return true;
    }

    /// <summary>A suitor refused, or whose suit went unanswered, does not ask for the same hand again for this many years, and then says
    /// so (docs/PERSONA_PLAYTEST.md, D13: the same suitor came three times in four years with the same words).</summary>
    public const int RefusedYears = 10;
    public static string RefusedKey(string suitorId, string targetId) => "suit_refused:" + suitorId + ":" + targetId;
    /// <summary>The year this suitor was last refused this hand, or 0 if never.</summary>
    public static int RefusedIn(World w, string suitorId, string targetId) => w.WorldCounters.TryGetValue(RefusedKey(suitorId, targetId), out int y) ? y : 0;
    /// <summary>The times a suitor has been refused this hand (or let go unanswered). Refused twice, he does not ask for it again
    /// (docs/MARRIAGE.md, "Suitors"; docs/PERSONA_PLAYTEST.md, wish 7: the same suitor three times).</summary>
    public static int TimesRefused(World w, string suitorId, string targetId) => w.Counter("suit_refused_n:" + suitorId + ":" + targetId);
    /// <summary>The year a suitor was last refused a hand of this house, whichever hand, or 0 if never: within <see cref="RefusedYears"/>
    /// he asks for no other hand of it either.</summary>
    public static int RefusedByHouseIn(World w, string suitorId, string houseId) => w.Counter("suit_refused_house:" + suitorId + ":" + houseId);
    public const int RefusedTimes = 2;
    /// <summary>A suit refused, or let go unanswered: the suitor waits, and twice refused does not ask for that hand again.</summary>
    private static void Refused(World w, string suitorId, Character? target)
    {
        if (target == null) return;
        w.WorldCounters[RefusedKey(suitorId, target.Id)] = Math.Max(1, w.Turn);
        w.WorldCounters["suit_refused_n:" + suitorId + ":" + target.Id] = TimesRefused(w, suitorId, target.Id) + 1;
        if (target.HouseId.Length > 0) w.WorldCounters["suit_refused_house:" + suitorId + ":" + target.HouseId] = Math.Max(1, w.Turn);
    }

    /// <summary>Refuse a suit another house brought for one of your kin.</summary>
    public static void RefuseSuit(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId); w.Courtships.Remove(c);
        if (t != null) Refused(w, c.SuitorId, t); else w.WorldCounters[RefusedKey(c.SuitorId, c.TargetId)] = Math.Max(1, w.Turn);
        RegardBook.Move(w, Head(w, s?.HouseId ?? ""), Head(w, t?.HouseId ?? ""), -8, RegardBook.Courtship, RegardBook.Refused);   // noted as a suit turned down (B-18)
        if (t != null && c.Favour >= LoveAt) { Sour(w, t, Head(w, t.HouseId), -15); Mark(w, SuitRefusedFlag); }
        // how it was taken, and by whom (the owner's playtest of 2026-12-17: the refusal was a line and nothing after it)
        var sh = w.House(s?.HouseId ?? ""); string sFirst = s?.Name.Split(' ')[0] ?? "The suitor", tFirst = t?.Name.Split(' ')[0] ?? "";
        uint h = 2166136261; foreach (char ch in c.SuitorId + ":" + c.TargetId + ":refused:" + w.Turn) h = (h ^ ch) * 16777619;
        string after = t != null && TimesRefused(w, c.SuitorId, t.Id) >= RefusedTimes ? $" It was the second time of asking. {sFirst} would not ask a third."
            : h % 2 == 0 ? $" {(sh != null ? HouseSaid(sh) : sFirst)} took the answer home, and did not forget it."
            : $" {sFirst} bowed, and went, and said nothing about it to anyone who might repeat it.";
        w.Log($"{HouseSaid(w.House(t?.HouseId ?? ""))} declined {s?.Name}'s suit for {t?.Name}.{after}{(c.Favour >= LoveAt && tFirst.Length > 0 ? $" {tFirst} had wanted it, and said so." : "")}");
    }

    public static string? ElopeRefusal(World w, Courtship? c)
    {
        if (c == null || c.Incoming || c.Betrothed) return "no such suit";
        if (IsChildMatch(w, c)) return "they are a child";
        return c.Favour >= ElopeAt ? null : $"{w.Char(c.TargetId)?.Name} would not leave {(w.Char(c.TargetId) is { } leaves ? Pronoun.His(leaves) : "their")} family for it (favour {c.Favour} of {ElopeAt})";
    }

    /// <summary>Marry without the family's leave: no dowry, the children yours, their house's anger and some of your standing.</summary>
    public static void Elope(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId)!; var t = w.Char(c.TargetId)!; var ours = w.House(s.HouseId)!;
        Wed(w, s, t, Love, None, s.HouseId, favour: c.Favour);
        Sour(w, Head(w, t.HouseId), Head(w, s.HouseId), -40); LegitimacyBook.Move(w, ours, -4, LegitimacyBook.Family, "A marriage without the other family's leave"); Mark(w, ElopedFlag);
        w.Log($"{s.Name} and {t.Name} married without {w.House(t.HouseId)?.Name}'s leave. It would not be forgotten there.");
    }

    public static void BreakOff(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId); w.Courtships.Remove(c); if (s == null || t == null) return;
        if (c.Betrothed)
        {
            string? mine = w.Protagonist?.HouseId; var breaker = s.HouseId == mine ? s : t; var other = breaker == s ? t : s;
            if (w.House(breaker.HouseId) is { } bh) LegitimacyBook.Move(w, bh, -3, LegitimacyBook.Family, "A promise of marriage broken");
            Sour(w, Head(w, other.HouseId), Head(w, breaker.HouseId), -20); Mark(w, BetrothalBrokenFlag);
            w.Log($"{w.House(breaker.HouseId)?.Name} broke the promise between {s.Name} and {t.Name}.");
            return;
        }
        if (c.Own && s.Id != w.ProtagonistId && w.Protagonist is { } head)
        {
            // the head forbids what one of the house chose for themselves
            Sour(w, s, head, s.NatureTraits.Contains("Loyal") ? -8 : -20); Mark(w, ForbiddenFlag);
            if (Wilful(s) && c.Favour >= ElopeAt && w.FamilyAutonomy >= 1) { c.Forbidden = true; w.Courtships.Add(c); w.Log($"{head.Name} forbade {s.Name}'s match with {t.Name}. {s.Name} said nothing, which was not the same as agreeing."); return; }
            w.Log($"{head.Name} forbade {s.Name}'s match with {t.Name}. {Events.TextRenderer.First(s.Name)} gave it up, and did not thank {Pronoun.Him(head)} for it.");
            return;
        }
        if (c.Favour >= 50) Sour(w, t, s, -10);
        w.Log(c.Own ? $"{s.Name} let the suit for {t.Name} drop." : $"{HouseSaid(w.House(s.HouseId))} let the match between {s.Name} and {t.Name} drop.");
    }

    /// <summary>One of the house marries without anyone's leave: theirs, or the head's.</summary>
    private static void KinElopes(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId)!; var t = w.Char(c.TargetId)!; var ours = w.House(s.HouseId)!;
        Wed(w, s, t, Love, None, "", favour: c.Favour, log: false);
        Sour(w, Head(w, t.HouseId), Head(w, s.HouseId), -25); LegitimacyBook.Move(w, ours, -2, LegitimacyBook.Family, "One of the house married without anyone's leave"); Mark(w, KinElopedFlag); s.Flags.Add(ElopedChar);
        w.Log($"{s.Name} of {ours.Name} and {t.Name} of {w.House(t.HouseId)?.Name} had married without anyone's leave.");
    }

    // ---------------- weddings ----------------

    private static int StartWarmth(World w, Character a, Character b, string kind, int favour) =>
        Math.Clamp(kind switch
        {
            Love => 62 + Spark(a.Id, b.Id) / 2 + Math.Max(0, favour - LoveAt) / 4,
            Advantage => 46 + Spark(a.Id, b.Id) / 2 + favour / 8,
            _ => 40 + Spark(a.Id, b.Id) / 2 + ((w.GetRelationship(a.Id, b.Id)?.Disposition ?? 0) + (w.GetRelationship(b.Id, a.Id)?.Disposition ?? 0)) / 8
        }, 5, 95);

    /// <summary>The one place a marriage is made: the bond both ways, what rank brings each house, the dowry, and the record.</summary>
    /// <param name="due">The dowry the suit set (<see cref="DowryAmount(World, Courtship, string)"/>); null reckons it today, for a match
    /// asked and made the same day.</param>
    public static Marriage Wed(World w, Character a, Character b, string kind, string dowry = None, string childrenTo = "", int favour = 0, bool log = true, int? due = null)
    {
        foreach (var (x, y) in new[] { (a.Id, b.Id), (b.Id, a.Id) })
        {
            var rel = w.Relationship(x, y); rel.Bond = BondType.Marriage; rel.BondStrength = kind == Love ? 80 : 60;
            RegardBook.Move(w, x, y, kind == Love ? 30 : 20, RegardBook.Marriage);
        }
        a.Flags.Add("wed"); b.Flags.Add("wed"); a.Flags.Remove(WidowedChar); b.Flags.Remove(WidowedChar);
        var ha = w.House(a.HouseId); var hb = w.House(b.HouseId);
        if (ha != null && hb != null && ha.Id != hb.Id)
        {
            int ra = Title.RankOf(ha.Title), rb = Title.RankOf(hb.Title);
            if (rb > ra) { ha.Claims.Add(hb.Title); LegitimacyBook.Move(w, ha, 5, LegitimacyBook.Family, "A marriage into a house of higher rank"); }
            else if (ra > rb) { hb.Claims.Add(ha.Title); LegitimacyBook.Move(w, hb, 5, LegitimacyBook.Family, "A marriage into a house of higher rank"); }
            else { LegitimacyBook.Move(w, ha, 2, LegitimacyBook.Family, "A marriage between houses of the same rank"); LegitimacyBook.Move(w, hb, 2, LegitimacyBook.Family, "A marriage between houses of the same rank"); }
        }
        string? mine = w.Protagonist?.HouseId; bool ourWedding = mine != null && (a.HouseId == mine || b.HouseId == mine);
        if (ourWedding && w.House(mine!) is { } ourHouse) CourtSystem.Wedding(w, ourHouse);
        // the counter is the player's own house's matches: an honour and the epilogue read it as "bound to yours"
        if (ourWedding) w.WorldCounters["marriages"] = w.Counter("marriages") + 1;

        var bride = a.Sex == "female" ? a : b; var groom = bride == a ? b : a; int paid = 0, agreed = 0;
        if (dowry != None && w.House(bride.HouseId) is { } from && w.House(groom.HouseId) is { } to && from.Id != to.Id)
        {
            // the head who has said so pays out of their own purse first (docs/WEALTH.md), and the bride knows whose money it was; a bride
            // with a purse of her own puts half of it toward her portion, up to half of what is due (DowryPays, the reckoning every offer shows)
            int sum = due ?? DowryAmount(w, bride, groom, dowry); agreed = sum; var giver = from.DowryFromPurse && from.Id == mine ? w.Protagonist : null;
            var pay = DowryPays(w, bride, sum); int hers = pay.Hers, own = pay.Purse; paid = pay.Paid;
            bride.Purse -= hers; if (giver != null) giver.Purse -= own;
            if (hers > 0 && log) w.Log($"{bride.Name} put {Money.Credits(hers)} of her own toward her portion.");
            from.Treasury.Credits -= pay.Treasury; to.Treasury.Credits += paid;
            Presentation.TurnStages.Note(w, from, DowryBooked(w, bride, from, to, pay), -pay.Treasury); Presentation.TurnStages.Note(w, to, $"The dowry of {bride.Name}, from {from.Name}", paid);
            if (paid < sum)
            {
                /* what was agreed and what could be found are two sums, and both are said (docs/PLAYTHROUGH.md, Easy, F9 and F82) */
                if (log) w.Log($"{from.Name} agreed a dowry of {Money.Credits(sum)} with {bride.Name} and could raise {Money.Show(paid)}.");
                if (log && (from.Id == mine || to.Id == mine)) w.Tell("warn", from.Id == mine ? $"Your house agreed a dowry of {Money.Credits(sum)} with {bride.Name} and could raise {Money.Show(paid)} of it at the wedding: {DowryFound(bride, pay)}." : $"{from.Name} agreed a dowry of {Money.Credits(sum)} with {bride.Name} and could raise only {Money.Show(paid)}: that is all that came.", "dynasty:marriages", bride.Id);   // the bride: the year in brief tells it in the wedding's line (round 4, dynast R6)
            }
            if (giver != null && own > 0 && own * 2 >= paid && bride.Id != giver.Id)
            {
                RegardBook.Move(w, bride.Id, giver.Id, WealthSystem.DowryRegard, RegardBook.Marriage);
                if (log) w.Log($"{giver.Name} paid {Money.Credits(own)} of {bride.Name}'s dowry out of {Pronoun.His(giver)} own purse.");
            }
        }
        bool first = string.CompareOrdinal(a.Id, b.Id) < 0;
        var m = new Marriage { A = first ? a.Id : b.Id, B = first ? b.Id : a.Id, Since = w.Turn, Kind = kind, ChildrenTo = childrenTo, Dowry = paid, DowryAgreed = agreed, DowryFrom = paid > 0 ? bride.HouseId : "", DowryLevel = dowry, Warmth = StartWarmth(w, a, b, kind, favour) };
        w.Marriages.RemoveAll(x => x.Has(a.Id) || x.Has(b.Id)); w.Marriages.Add(m);
        if (ourWedding) LastingRegard.SyncKin(w);   // the two heads are kin from the wedding day (docs/LIFE.md, "Kin by marriage")
        if (log) WealthSystem.WeddingGift(w, bride, groom, paid);   // the other house sometimes sends plate (docs/WEALTH.md)
        // a rival who sued for the same hand at one of the house's weddings is remembered, for the year's moments (B-18)
        if (ourWedding) foreach (var c in w.Courtships.Where(c => (c.TargetId == a.Id || c.TargetId == b.Id) && c.SuitorId != a.Id && c.SuitorId != b.Id).OrderBy(c => c.Id, StringComparer.Ordinal).Take(1))
            w.WorldFlags.Add(RivalSuitPrefix + c.TargetId + ":" + c.SuitorId);
        // the suit is won: what the reports read of it goes the day the match is made, not at the year's turn (the persona playtest, round 2,
        // M-10: "A Rival for the Hand" arrived after the wedding)
        a.Flags.Remove(CourtedChar); b.Flags.Remove(CourtedChar);
        if (w.Protagonist is { } pw && (a.Id == pw.Id || b.Id == pw.Id) && !w.Courtships.Any(c => !c.Incoming && !c.Betrothed && c.SuitorId == pw.Id && c.RivalId.Length > 0 && c.TargetId != a.Id && c.TargetId != b.Id))
        {
            w.WorldFlags.Remove(RivalFlag); foreach (var ch in w.Characters.Values) ch.Flags.Remove(RivalChar);
        }
        string courted = log ? CourtedSays(w, a, b) : "";   // the courtship the wedding ends, before its suits go (round 3)
        bool slow = w.Courtships.Where(x => x.SuitorId == a.Id && x.TargetId == b.Id || x.SuitorId == b.Id && x.TargetId == a.Id).Select(x => w.Turn - x.Since).DefaultIfEmpty(0).Max() >= 2;
        if (ourWedding && w.Courtships.Where(x => x.SuitorId == a.Id && x.TargetId == b.Id || x.SuitorId == b.Id && x.TargetId == a.Id).OrderBy(x => x.Since).FirstOrDefault() is { } suit)
            w.Facts[CourtedFact + m.A + ":" + m.B] = $"{HeardIn(suit)}|{suit.SuitorId}|{(suit.Betrothed ? 1 : 0)}|{Presentation.SuitScenes.Keep(suit.Acts)}|{suit.RivalId}|{(ArrangedByHead(suit) ? 1 : 0)}";   // for the wedding's card, with what the suit did (round 3) and whether the head arranged it (dynast I10)
        // every other suit for either hand is over
        w.Courtships.RemoveAll(c => c.SuitorId == a.Id || c.SuitorId == b.Id || c.TargetId == a.Id || c.TargetId == b.Id);
        foreach (var c in w.Courtships.Where(c => c.RivalId == a.Id || c.RivalId == b.Id)) { c.RivalId = ""; c.RivalStanding = 0; }
        // who pays the dowry, and to whom: "House Vane pays a dowry of 4,200 credits", not "4,200 credits pass with the bride", which read
        // as though she were paid (docs/PERSONA_PLAYTEST.md, round 1, A-21); a house is named as a house
        if (log) w.Log($"{a.Name} of {HouseSaid(ha)} wed {b.Name} of {HouseSaid(hb)}{(kind == Love ? Gladly(a.Id, b.Id, slow) : "")}{courted}{(paid > 0 ? $"; {HouseSaid(w.House(bride.HouseId))} paid a dowry of {Money.Credits(paid)} to {HouseSaid(w.House(groom.HouseId))}" : "")}.");
        LifeSystem.Note(w, a, kind == Love ? "love" : "wed", $"Married {b.Name} of {hb?.Name}{(kind == Love ? ", for love" : "")}."); LifeSystem.Note(w, b, kind == Love ? "love" : "wed", $"Married {a.Name} of {ha?.Name}{(kind == Love ? ", for love" : "")}.");
        if (ourWedding)
        {
            var p = w.Protagonist;
            /* the wedding card is about the head's own wedding: a relative's is told, and is in the year in brief (it used to raise the card, which then spoke of the head's spouse of nineteen years) */
            if (p != null && (p.Id == a.Id || p.Id == b.Id)) Mark(w, JustWedFlag);
            else if (log) { var ours = a.HouseId == mine ? a : b; var theirs = ours == a ? b : a; w.Tell("good", $"{ours.Name} of your house has married {theirs.Name}{(theirs.HouseId != mine ? " of " + w.House(theirs.HouseId)?.Name : "")}.", "dynasty:marriages", ours.Id); }
            if (kind == Love) { Mark(w, LoveMatchFlag); w.WorldCounters["love_matches"] = w.Counter("love_matches") + 1; }
            if (p != null && (p.Id == a.Id || p.Id == b.Id) && kind == Love && p.Ambition == "win_a_great_love") p.Stress = Math.Max(0, p.Stress - 15);
        }
        return m;
    }

    // ---------------- the marriage afterwards ----------------

    public static string? TendRefusal(World w, Character? who)
    {
        var m = who == null ? null : w.MarriageOf(who.Id); if (m == null) return "not married";
        return m.TendedTurn >= w.Turn ? "once a year" : null;
    }

    /// <summary>Give the marriage a season of attention.</summary>
    public static void Tend(World w, Character who)
    {
        var m = w.MarriageOf(who.Id)!; var spouse = w.Char(m.Other(who.Id)); m.TendedTurn = w.Turn;
        m.Warmth = Math.Min(100, m.Warmth + 6 + who.Skill("charisma"));
        Sour(w, spouse, who, 5);
        if (m.Estranged && m.Warmth >= ReconciledAt) { m.Estranged = false; w.Log($"{who.Name} and {spouse?.Name} were under one roof again."); }
        else w.Log($"{who.Name} gave the year's quiet months to {spouse?.Name}.");
    }

    public static string? DivorceRefusal(World w, Character? head, Character? who)
    {
        if (head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId) return "not of your house";
        return w.MarriageOf(who.Id) == null || DynastySystem.Spouse(w, who) == null ? "not married" : null;
    }

    /// <summary>End a marriage. The children stay where they are; a dowry received goes back; the other house takes it as an insult
    /// unless the two were already living apart.</summary>
    public static void Divorce(World w, Character who, bool deed = true)
    {
        var m = w.MarriageOf(who.Id)!; var spouse = w.Char(m.Other(who.Id))!; var ours = w.House(who.HouseId)!; var theirs = w.House(spouse.HouseId);
        foreach (var (x, y) in new[] { (who.Id, spouse.Id), (spouse.Id, who.Id) })
        {
            var rel = w.Relationship(x, y); rel.Bond = BondType.None; rel.BondStrength = 0; RegardBook.Move(w, x, y, -30, RegardBook.Marriage);
        }
        who.Flags.Remove("wed"); spouse.Flags.Remove("wed"); w.Marriages.Remove(m);
        LegitimacyBook.Move(w, ours, -((w.IsImperium ? 8 : 4) - (m.Estranged ? 2 : 0)), LegitimacyBook.Family, "A marriage ended");
        if (theirs != null && theirs.Id != ours.Id)
        {
            Sour(w, Head(w, theirs.Id), Head(w, ours.Id), m.Estranged ? -10 : -25);
            if (m.Dowry > 0 && m.DowryFrom == theirs.Id) { int back = Math.Min(m.Dowry, Math.Max(0, ours.Treasury.Credits)); ours.Treasury.Credits -= back; theirs.Treasury.Credits += back; Presentation.TurnStages.Note(w, ours, $"A dowry given back to {theirs.Name}, the marriage ended", -back); }
        }
        if (deed) Mark(w, DivorcedFlag);
        LastingRegard.SyncKin(w);   // kin no longer
        w.Log($"{who.Name} of {ours.Name} and {spouse.Name} were divorced.{(m.Dowry > 0 && m.DowryFrom == theirs?.Id ? " The dowry went back." : "")}");
    }

    /// <summary>How a marriage's warmth bears on children: none while the couple live apart, fewer in a cold house, more in a warm one.</summary>
    public static double Fertility(World w, Character mother, Character father)
    {
        var m = w.MarriageOf(mother.Id); if (m == null || !m.Has(father.Id)) return 1.0;
        return m.Estranged ? 0.0 : 0.7 + m.Warmth * 0.006;
    }

    /// <summary>The house the contract gives the children to, if the contract said.</summary>
    public static string? ContractNameHouse(World w, Character mother, Character father)
    {
        var m = w.MarriageOf(mother.Id); if (m == null || !m.Has(father.Id) || m.ChildrenTo.Length == 0) return null;
        return m.ChildrenTo == mother.HouseId || m.ChildrenTo == father.HouseId ? m.ChildrenTo : null;
    }

    // ---------------- what the stewards' proposals run into ----------------

    /// <summary>A steward's proposal that touches the player's house or its suits is not a wedding in a season: it becomes a rival
    /// suit, or a suit the head must answer, or is turned away because the person is promised. True when it was dealt with here.</summary>
    public static bool Intercept(World w, Character s, Character t)
    {
        string? mine = w.Protagonist?.HouseId; if (mine == null || s.HouseId == mine) return false;
        if (s.HouseId.Length == 0 || t.HouseId.Length == 0) return true;   // a guest or a hired captain is nobody's rival, and nobody is asked for through a house they have not got
        if (Promised(w, s.Id) || Promised(w, t.Id)) return true;
        foreach (var c in w.Courtships.Where(c => !c.Incoming))
        {
            string? other = c.TargetId == t.Id ? s.Id : c.TargetId == s.Id ? t.Id : null;
            if (other == null) continue;
            // the other family proposing the very match being courted is no rival: it is their yes coming nearer (the suitor was once named as her own rival)
            if (other == c.SuitorId) { c.Consent = Math.Clamp(c.Consent + 10, 0, 100); return true; }
            if (c.RivalId.Length == 0) AddRival(w, c, w.Char(other)!);
            return true;
        }
        if (t.HouseId == mine && (t.Id != w.ProtagonistId || DynastySystem.Spouse(w, t) == null))
        {
            int refused = RefusedIn(w, s.Id, t.Id);
            if (refused > 0 && w.Turn - refused < RefusedYears) return true;   // refused not long ago: he does not ask again so soon
            if (TimesRefused(w, s.Id, t.Id) >= RefusedTimes) return true;      // refused twice: he does not ask for that hand again
            int byHouse = RefusedByHouseIn(w, s.Id, mine);
            if (byHouse > 0 && w.Turn - byHouse < RefusedYears) return true;   // nor, refused one hand of the house, for another of it soon after
            if (!w.Courtships.Any(c => c.Incoming && c.TargetId == t.Id))
            {
                int n = w.Counter("courtships") + 1; w.WorldCounters["courtships"] = n;
                var suit = new Courtship { Id = "court_" + n, SuitorId = s.Id, TargetId = t.Id, Incoming = true, Since = w.Turn, Favour = StartFavour(w, s, t), Consent = 100 };
                SetDowry(w, suit); w.Courtships.Add(suit); Presentation.Questions.TellSuit(w, suit);   // told in the telling least lately read
                w.Log(refused > 0 ? $"{s.Name} of {w.House(s.HouseId)?.Name} asked again for the hand of {t.Name}, refused {Counted.Years(w.Turn - refused)} ago. The head of the house must answer."
                    : $"{s.Name} of {w.House(s.HouseId)?.Name} asked for the hand of {t.Name}. The head of the house must answer.");
                // the head's own hand: an alert as well as the question, so it is seen before it lapses
                if (t.Id == w.ProtagonistId) w.Tell("info", $"{s.Name} of {w.House(s.HouseId)?.Name} asks for your hand. Answer it in your reports or under Dynasty, Marriages: left unanswered, the suit is withdrawn at the end of year {w.Turn + SuitLapseYears}.", "dynasty:marriages", s.Id);
            }
            return true;
        }
        return false;
    }

    private static void AddRival(World w, Courtship c, Character rival)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId);
        c.RivalId = rival.Id; c.RivalSince = w.Turn;
        // a rival begins well short of the family's yes and takes some years to reach it: time enough to answer them
        c.RivalStanding = Math.Clamp(15 + ((w.House(rival.HouseId)?.Legitimacy ?? 0) - (w.House(s?.HouseId ?? "")?.Legitimacy ?? 0)) / 4 + (int)(Hash(c.Id + rival.Id) % 8), 10, 35);
        w.Log($"{rival.Name} of {w.House(rival.HouseId)?.Name} was also seeking {t?.Name}'s hand.");
    }

    // ---------------- the year ----------------

    /// <summary>Make a record for every marriage that has none (authored in a scenario, made by an event) and drop the records of
    /// marriages that have ended. Called when a world is opened, without fanfare, and every year after. A marriage the world opens with
    /// was made before it (<see cref="WedBefore"/>); one an event makes later is made that year.</summary>
    public static void Sync(World w, bool announce)
    {
        string? mine = w.Protagonist?.HouseId;
        foreach (var r in w.Relationships.Where(r => r.Bond == BondType.Marriage).ToList())
        {
            var a = w.Char(r.FromId); var b = w.Char(r.ToId);
            if (a?.Alive != true || b?.Alive != true || w.Marriages.Any(m => m.Has(a.Id) && m.Has(b.Id))) continue;
            if (w.Marriages.Any(m => m.Has(a.Id) || m.Has(b.Id))) continue;   // one living spouse each; the first written stands
            bool first = string.CompareOrdinal(a.Id, b.Id) < 0;
            w.Marriages.Add(new Marriage { A = first ? a.Id : b.Id, B = first ? b.Id : a.Id, Since = announce ? w.Turn : w.Turn - WedBefore(w, a, b), Kind = Arranged, Warmth = StartWarmth(w, a, b, Arranged, 0) });
            a.Flags.Add("wed"); b.Flags.Add("wed");
            w.Courtships.RemoveAll(c => c.SuitorId == a.Id || c.SuitorId == b.Id || c.TargetId == a.Id || c.TargetId == b.Id);
            if (announce && mine != null && (a.Id == w.ProtagonistId || b.Id == w.ProtagonistId)) Mark(w, JustWedFlag);
        }
        foreach (var m in w.Marriages.ToList())
        {
            var a = w.Char(m.A); var b = w.Char(m.B);
            bool bonded = w.GetRelationship(m.A, m.B)?.Bond == BondType.Marriage || w.GetRelationship(m.B, m.A)?.Bond == BondType.Marriage;
            if (a?.Alive == true && b?.Alive == true && bonded) continue;
            w.Marriages.Remove(m);
            var survivor = a?.Alive == true && b?.Alive != true ? a : b?.Alive == true && a?.Alive != true ? b : null;
            if (survivor != null)
            {
                if (survivor.Id == w.ProtagonistId && m.Since != 0) w.WorldCounters[WedSinceKey(survivor == a ? m.B : m.A)] = m.Since;   // the card of the death says how long it stood
                survivor.Flags.Remove("wed"); survivor.Flags.Add(WidowedChar);
                if (survivor.HouseId == w.Protagonist?.HouseId) w.WorldCounters[WidowedKey(survivor.Id)] = w.Turn;
                if (survivor.Id == w.ProtagonistId) Mark(w, WidowedFlag);
            }
        }
    }

    /// <summary>How many years before the world opened a marriage it opens with was made: the year before their eldest child together
    /// was born, else when the younger of the two came of age. The QA pass of the Dynasty window: it was dated the year the world opened,
    /// so a marriage of "13 years" had a daughter of 21.</summary>
    public static int WedBefore(World w, Character a, Character b)
    {
        if (w.Start == "the_loving_cup" && (a.HouseId == w.Protagonist?.HouseId && a.Id == w.ProtagonistId || b.Id == w.ProtagonistId)) return 0;   // that story opens on the wedding morning
        var eldest = w.Characters.Values.Where(k => (k.MotherId == a.Id && k.FatherId == b.Id) || (k.MotherId == b.Id && k.FatherId == a.Id)).Select(k => k.Age).DefaultIfEmpty(-1).Max();
        return eldest >= 0 ? eldest + 1 : Math.Max(0, Math.Min(a.Age, b.Age) - DynastySystem.AgeOfMajority);
    }

    /// <summary>How long a marriage has stood, for a line about it: "since year 4", or, for one made before the first year, "for 23 years".</summary>
    public static string WedSays(World w, Marriage m) => m.Since > 0 ? $"since year {m.Since}" : w.Turn - m.Since > 0 ? $"for {Counted.Years(w.Turn - m.Since)}" : "since this year";

    /// <summary>The year the head's marriage to one now dead was made, kept when its record goes with the death (the Old Lion playthrough of
    /// 2026-12-17: the card of a wife's death could not say how long they were married, the record being gone by the time it was read).</summary>
    public static string WedSinceKey(string deadId) => "wed_since:" + deadId;

    /// <summary>The year in which someone of the player's house was widowed, while it is still news: the widowing of the head is a report
    /// of the year (<see cref="WidowedFlag"/>), and it is the head's own, not the head before.</summary>
    public static string WidowedKey(string id) => "widowed_in:" + id;

    /// <summary>A death ends a marriage that day (docs/QOL_PLAYTEST.md, B4): the record goes, so a dead wife's marriage cannot be tended for
    /// the rest of the year, and the one left is widowed at once. Called by <see cref="DynastySystem.Die"/>; the year's
    /// <see cref="Sync"/> still sweeps any marriage ended some other way.</summary>
    public static void Bereave(World w, Character dead)
    {
        // a suit by or for the dead comes to nothing the day they die, not at the year's turn, so no question to answer it stands open
        // (docs/PERSONA_PLAYTEST.md, D1); a rival who has died presses nobody's suit
        foreach (var c in w.Courtships.Where(c => c.SuitorId == dead.Id || c.TargetId == dead.Id).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            w.Courtships.Remove(c);
            if (w.Char(c.SuitorId) is { } s && w.Char(c.TargetId) is { } t) w.Log($"The match between {s.Name} and {t.Name} had come to nothing.");
        }
        foreach (var c in w.Courtships.Where(c => c.RivalId == dead.Id)) { c.RivalId = ""; c.RivalStanding = 0; }
        var m = w.MarriageOf(dead.Id); if (m == null) return;
        w.Marriages.Remove(m); LastingRegard.SyncKin(w);
        var survivor = w.Char(m.Other(dead.Id)); if (survivor is not { Alive: true }) return;
        survivor.Flags.Remove("wed"); survivor.Flags.Add(WidowedChar);
        if (survivor.HouseId == w.Protagonist?.HouseId) w.WorldCounters[WidowedKey(survivor.Id)] = w.Turn;
        if (survivor.Id == w.ProtagonistId) { Mark(w, WidowedFlag); if (m.Since != 0) w.WorldCounters[WedSinceKey(dead.Id)] = m.Since; }   // the card of the death says how long it stood
    }

    /// <summary>The seat has passed (docs/QOL_PLAYTEST.md, B5): the report of a widowing is the new head's only if it was the new head who
    /// was widowed this year. The old head's widowing goes with the old head.</summary>
    public static void HeadChanged(World w, Character heir)
    {
        bool theirs = w.WorldCounters.TryGetValue(WidowedKey(heir.Id), out int when) && when >= w.Turn - 1 && !heir.Flags.Contains("wed");
        if (theirs) { w.WorldFlags.Add(WidowedFlag); w.WorldCounters["mark:" + WidowedFlag] = when; }
        else { w.WorldFlags.Remove(WidowedFlag); w.WorldCounters.Remove("mark:" + WidowedFlag); }
    }

    public static void Tick(World w)
    {
        foreach (var f in TickFlags) w.WorldFlags.Remove(f);
        foreach (var key in w.WorldCounters.Where(kv => kv.Key.StartsWith("widowed_in:", StringComparison.Ordinal) && kv.Value < w.Turn - 1).Select(kv => kv.Key).ToList()) w.WorldCounters.Remove(key);
        foreach (var f in DeedFlags) if (w.WorldFlags.Contains(f) && w.Counter("mark:" + f) < w.Turn - 1) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        foreach (var ch in w.Characters.Values) { ch.Flags.Remove(CourtedChar); ch.Flags.Remove(RivalChar); ch.Flags.Remove(InLawChar); if (!w.HasFlag(KinElopedFlag)) ch.Flags.Remove(ElopedChar); }
        Sync(w, announce: true);
        var p = w.Protagonist; string? mine = p?.HouseId;

        foreach (var c in w.Courtships.OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            if (!w.Courtships.Contains(c)) continue;   // a wedding earlier in this pass ended it
            SetDowry(w, c);   // a suit from a save made before the dowry was kept on it is set now, and held from here (M-01)
            var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId);
            if (s?.Alive != true || t?.Alive != true || DynastySystem.Spouse(w, s) != null || DynastySystem.Spouse(w, t) != null || s.HouseId == t.HouseId
                || w.AtWar(s.HouseId, t.HouseId) || (mine != null && s.HouseId != mine && t.HouseId != mine))
            {
                w.Courtships.Remove(c);
                if (s != null && t != null) w.Log($"The match between {s.Name} and {t.Name} had come to nothing.");
                continue;
            }
            if (c.Incoming)
            {
                if (w.Turn - c.Since >= SuitLapseYears)
                {
                    w.Courtships.Remove(c); Sour(w, Head(w, s.HouseId), Head(w, t.HouseId), -5); Refused(w, s.Id, t);   // silence is a no
                    w.Log($"{s.Name} of {HouseSaid(w.House(s.HouseId))} withdrew the suit for {t.Name}; it had gone unanswered.");
                }
                continue;
            }
            if (c.Betrothed)
            {
                if (s.Age >= Adult && t.Age >= Adult) Wed(w, s, t, Arranged, c.Dowry, c.ChildrenTo, due: DowryAmount(w, c, c.Dowry));
                continue;
            }
            bool child = IsChildMatch(w, c);
            Reweigh(w, c, s, t);
            if (!child && c.Favour == 0 && w.Turn > c.Since) c.Favour = StartFavour(w, s, t);   // promised as children, never agreed, now grown
            bool kin = s.Id != p?.Id;
            if (kin && !child)
            {
                // one of the house sees to their own courting: nobody has to do it for them
                if (w.Turn > c.Since && (c.Own || c.Wish >= 40)) c.Favour = Math.Min(100, c.Favour + 4 + s.Skill("charisma") * 2);
                if (c.Own && p != null)
                {
                    if (c.Forbidden) { KinElopes(w, c); continue; }
                    if (c.AskingSince < 0 && c.Favour >= LoveAt)
                    {
                        c.AskingSince = w.Turn; Mark(w, KinAsksFlag);
                        w.Log($"{s.Name} asked {p.Name}'s leave to marry {t.Name} of {w.House(t.HouseId)?.Name}.");
                    }
                    else if (c.AskingSince >= 0 && w.Turn - c.AskingSince >= LeaveWaitYears)
                    {
                        if (Wilful(s) && c.Favour >= ElopeAt && w.FamilyAutonomy >= 1) { KinElopes(w, c); continue; }
                        w.Courtships.Remove(c); Sour(w, s, p, -10);
                        w.Log($"{s.Name} waited {LeaveWaitYears} years for an answer about {t.Name} and had given it up.");
                        continue;
                    }
                }
            }

            if (c.RivalId.Length > 0)
            {
                var r = w.Char(c.RivalId);
                if (r?.Alive != true || DynastySystem.Spouse(w, r) != null || w.AtWar(r.HouseId, t.HouseId) || r.HouseId == t.HouseId)
                {
                    if (r != null) w.Log($"{r.Name} had given up the suit for {t.Name}.");
                    c.RivalId = ""; c.RivalStanding = 0;
                }
                else
                {
                    if (c.RivalSince < w.Turn) c.RivalStanding = Math.Min(100, c.RivalStanding + 5 + (int)(Hash(c.Id + ":press:" + w.Turn) % 5));
                    if (c.RivalStanding >= RivalWinsAt && c.RivalStanding > Standing(w, c))
                    {
                        w.Log($"{t.Name} of {w.House(t.HouseId)?.Name} was to marry {r.Name}. {s.Name}'s suit was at an end.");
                        Sour(w, s, r, -30); if (s.Id == p?.Id) s.Stress += 10;
                        Wed(w, r, t, Advantage);
                        Mark(w, JiltedFlag);
                        // the report says whose hand it was and who won it (round 4, the events audit: "Chosen Against" named nobody)
                        Presentation.Said.Keep(w, Presentation.Said.Jilted, $"{t.Name}{(w.House(t.HouseId) is { } th ? " of " + th.Name : "")} is to marry {r.Name}{(w.House(r.HouseId) is { } rh ? " of " + rh.Name : "")}{(s.Id == p?.Id ? "" : ", and not " + s.Name)}");
                        continue;
                    }
                }
            }
            else if (!child && w.Turn > c.Since && Standing(w, c) < 70 && Hash(c.Id + ":rival:" + w.Turn) % 100 < 22)
            {
                var rival = w.LivingCharacters().Where(x => x.HouseId != s.HouseId && x.HouseId != t.HouseId && !World.Outsider(x.HouseId) && x.Age >= Adult && Bar(w, x, t) == null && Math.Abs(x.Age - t.Age) <= 20)
                    .OrderByDescending(x => w.House(x.HouseId)?.Legitimacy ?? 0).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
                if (rival != null) AddRival(w, c, rival);
            }

            if (c.ActedTurn < w.Turn && w.Turn > c.Since && !(kin && c.Own))   // a suit of one's own choosing does not wait on the head
            {
                if (!child && !kin) c.Favour = Math.Max(0, c.Favour - 3);
                if (!kin) c.Consent = Math.Max(0, c.Consent - 1);
                if (w.Turn - Math.Max(c.ActedTurn, c.Since) >= LapseYears)
                {
                    w.Courtships.Remove(c); w.Log($"Nothing had been done about {s.Name}'s suit for {t.Name} in years. It was over.");
                    continue;
                }
            }
        }

        // The house's own people fall for whom they fall for (GDD §18 "people, not puppets"). Nobody assigns them a courtship.
        if (p != null && mine != null && w.FamilyAutonomy > 0)
            foreach (var k in w.LivingCharacters().Where(k => k.HouseId == mine && k.Id != p.Id && k.Age >= KinAdult && k.Sex != "" && DynastySystem.Spouse(w, k) == null
                         && !k.Flags.Contains(DynastySystem.HiddenFlag) && !Promised(w, k.Id) && !w.Courtships.Any(c => c.SuitorId == k.Id || c.TargetId == k.Id)
                         && k.Pursuit?.Request != AmbitionSystem.Love)   // one who has asked the head's leave to court waits on the answer
                         .OrderBy(k => k.Id, StringComparer.Ordinal).ToList())
            {
                int chance = (int)((k.Ambition == "win_a_great_love" ? 45 : 22) * w.FamilyAutonomy);
                if (Hash(k.Id + ":heart:" + w.Turn) % 100 >= chance) continue;
                var pick = Free(w, k).Where(t => !w.Courtships.Any(c => c.SuitorId == p.Id && c.TargetId == t.Id))   // not whoever the head is courting: that would be a story, and nobody would tell it (the price trend, 2026-12-24)
                    .Select(t => (t, liking: StartFavour(w, t, k), liked: StartFavour(w, k, t))).Where(x => x.liking >= 40 && x.liked >= 30)
                    .OrderByDescending(x => x.liking + x.liked).ThenBy(x => x.t.Id, StringComparer.Ordinal).Select(x => x.t).FirstOrDefault();
                if (pick != null) Begin(w, k, pick, own: true);
            }

        foreach (var m in w.Marriages.OrderBy(m => m.A, StringComparer.Ordinal).ToList())
        {
            var a = w.Char(m.A); var b = w.Char(m.B); if (a == null || b == null) continue;
            int children = w.Characters.Values.Count(k => (k.MotherId == a.Id && k.FatherId == b.Id) || (k.MotherId == b.Id && k.FatherId == a.Id));
            int target = 50 + Spark(a.Id, b.Id) / 2 + Math.Min(9, children * 3) + (m.Kind == Love ? 10 : m.Kind == Arranged ? -4 : 0);
            foreach (var x in new[] { a, b })
            {
                foreach (var good in new[] { "Honorable", "Loyal", "Just" }) if (x.NatureTraits.Contains(good)) target += 4;
                foreach (var bad in new[] { "Cruel", "Arrogant" }) if (x.NatureTraits.Contains(bad)) target -= 6;
                if (x.NatureTraits.Contains("Vengeful")) target -= 3;
            }
            if (m.Warmth < target) m.Warmth = Math.Min(target, m.Warmth + 2);
            else if (m.Warmth > target && m.TendedTurn < w.Turn) m.Warmth = Math.Max(target, m.Warmth - 2);
            if ((a.Stress >= 60 || b.Stress >= 60) && m.TendedTurn < w.Turn) m.Warmth -= 2;
            bool ours = mine != null && (a.HouseId == mine || b.HouseId == mine);
            // A marriage made between two houses is strained when the houses fall out, and more when they are at war: it was made
            // for the alliance, and the alliance is gone. A love match bears it better. (Other houses only: the player's own
            // marriages are theirs to tend.)
            if (!ours && a.HouseId != b.HouseId && a.Alive && b.Alive)
            {
                var ha0 = Head(w, a.HouseId); var hb0 = Head(w, b.HouseId);
                int between = ha0 != null && hb0 != null ? Math.Min(w.GetRelationship(ha0.Id, hb0.Id)?.Disposition ?? 0, w.GetRelationship(hb0.Id, ha0.Id)?.Disposition ?? 0) : 0;
                int strain = w.AtWar(a.HouseId, b.HouseId) ? WarStrain : between <= DivorceRegard - 10 ? FeudStrain : 0;
                if (strain > 0) m.Warmth -= m.Kind == Love ? strain / 2 : strain;
            }
            m.Warmth = Math.Clamp(m.Warmth, 0, 100);
            if (!m.Estranged && m.Warmth <= EstrangedAt) { m.Estranged = true; if (ours) w.Log($"{a.Name} and {b.Name} no longer live under one roof."); }
            else if (m.Estranged && m.Warmth >= ReconciledAt) { m.Estranged = false; if (ours) w.Log($"{a.Name} and {b.Name} were reconciled."); }
            // Other houses end marriages too, and somebody chooses it (docs/MARRIAGE.md): when a couple has lived apart three years,
            // and there is no child of the two or the two houses have fallen out, the head of the house that took the dowry ends
            // it and gives the dowry back. An upright head does not.
            string apart = $"apart:{m.A}:{m.B}";
            if (!m.Estranged) w.WorldCounters.Remove(apart);
            else if (!ours && a.Alive && b.Alive)
            {
                int years = w.Counter(apart) + 1; w.WorldCounters[apart] = years;
                var who = m.DowryFrom == a.HouseId ? b : a; var chooser = Head(w, who.HouseId); var theirHead = Head(w, (who == a ? b : a).HouseId);
                bool fallenOut = w.AtWar(a.HouseId, b.HouseId) || (chooser != null && theirHead != null && chooser.Id != theirHead.Id && (w.GetRelationship(chooser.Id, theirHead.Id)?.Disposition ?? 0) <= DivorceRegard);
                bool upright = chooser == null || chooser.NatureTraits.Contains("Honorable") || chooser.NatureTraits.Contains("Loyal");
                if (years >= ApartYears && !upright && (children == 0 || fallenOut))
                {
                    w.WorldCounters.Remove(apart); Divorce(w, who, deed: false); w.WorldCounters["divorces_in_the_reach"] = w.Counter("divorces_in_the_reach") + 1; continue;
                }
            }
            if (a.HouseId != b.HouseId)
            {
                var ha = Head(w, a.HouseId); var hb = Head(w, b.HouseId); int tie = m.Estranged ? -2 : m.Warmth >= WarmAt ? 1 : 0;
                if (tie != 0 && ha != null && hb != null && (tie < 0 || (w.GetRelationship(ha.Id, hb.Id)?.Disposition ?? 0) < 50)) { Sour(w, ha, hb, tie); Sour(w, hb, ha, tie); }
            }
            if (p != null && m.Has(p.Id))
            {
                if (m.Warmth >= WarmAt) p.Stress = Math.Max(0, p.Stress - 2); else if (m.Warmth <= 20) p.Stress += 2;
            }
        }

        LastingRegard.Tick(w);   // kin by marriage reckoned again for the year, and loyalty to the bench kept (docs/LIFE.md)
        SchemeSystem.Tick(w);   // schemes against a person go a year further (docs/LIFE.md, "Schemes")

        // what content may read
        if (p == null) return;
        var own = w.Courtships.Where(c => !c.Incoming && !c.Betrothed).ToList();
        if (own.Any(c => c.SuitorId == p.Id)) w.WorldFlags.Add(CourtingFlag);
        foreach (var c in own.Where(c => c.SuitorId == p.Id)) { w.Char(c.TargetId)?.Flags.Add(CourtedChar); if (c.RivalId.Length > 0) w.Char(c.RivalId)?.Flags.Add(RivalChar); }
        if (own.Any(c => c.SuitorId == p.Id && c.RivalId.Length > 0)) w.WorldFlags.Add(RivalFlag);
        if (w.Courtships.Any(c => c.Incoming)) w.WorldFlags.Add(SuitFlag);
        if (w.Courtships.Any(c => c.Betrothed)) w.WorldFlags.Add(BetrothedFlag);
        var pm = w.MarriageOf(p.Id);
        w.WorldCounters[WarmthCounter] = pm?.Warmth ?? 0;
        w.WorldCounters[StandingCounter] = own.Where(c => c.SuitorId == p.Id).Select(c => Standing(w, c)).DefaultIfEmpty(0).Max();
        if (pm != null)
        {
            // the year now opening is a round year of the marriage (10, 15, 20...): the day is remembered in that year and no other (the
            // persona playtest, round 2, M-14: it came "a round number of years" on the eleventh)
            if (RoundYear(w.Turn + 1 - pm.Since)) { w.WorldFlags.Add(RememberedFlag); w.WorldCounters[WeddingYearsKey] = w.Turn + 1 - pm.Since; }
            if (DynastySystem.Spouse(w, p) is { } spouse)
            {
                string theirs = spouse.HouseId == p.HouseId && spouse.BornHouseId.Length > 0 ? spouse.BornHouseId : spouse.HouseId;
                if (theirs != p.HouseId && w.House(theirs) is { } family && Economy.HeadOf(w, family) is { Alive: true } head && head.Id != spouse.Id && head.HouseId != p.HouseId) head.Flags.Add(InLawChar);
            }
            w.WorldFlags.Add(MarriedFlag);
            if (pm.Estranged) w.WorldFlags.Add(EstrangedFlag);
            if (pm.Warmth >= WarmAt) w.WorldFlags.Add(WarmFlag); else if (pm.Warmth <= ColdAt) w.WorldFlags.Add(ColdFlag);
        }
    }
}
