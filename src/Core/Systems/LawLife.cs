using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What becomes of a law once it is made (docs/LAW_AND_OFFICE.md). A law of the house, its worlds or its regions is weighed against the
/// estate it galls most: where that estate is stronger than the house's grip the law is <b>defied</b>. It stands on the books, its effects
/// do not run, and every world of the house grows a little less quiet each year until the head answers: by force, by a bargain, by
/// striking the law, or by waiting until the house's grip has grown. Nothing in it is drawn by lot, so the answer is known, and shown,
/// before a law is made. A law kept for ten years is <b>settled</b>: whoever minded it minds it half as much, and it costs more to move.
/// An Act of the Senate can be <b>kept or broken</b> by one house on its own worlds and in its own dealings, at the risk of being found out.
/// Everything here is kept in the world's counters, and RNG-free.
/// </summary>
public static class LawLife
{
    /// <summary>A house's grip: this, and one for every <see cref="PerLegitimacy"/> of its legitimacy, and what the law on the head's word gives.</summary>
    public const int BaseGrip = 20, PerLegitimacy = 5;
    /// <summary>An estate that minds a law less than this never defies it; a law moved two steps at once is minded this much more.</summary>
    public const int Minds = 10, TwoSteps = 10;
    /// <summary>A law in force that was kept is defied only when the estate is this much stronger than the grip: a house does not swing in and out of it.</summary>
    public const int Slack = 6;
    /// <summary>The fewest years an estate holds out, whatever the house's grip has become: waiting is never quicker than answering.</summary>
    public const int HoldsOut = 3;
    public const int SettledAfter = 10, ForcedFor = 6, UnrestEach = 1;
    public const int ForceInfluence = 1, ForceUnrest = 6, ForceSway = -8, BargainSway = 6, StrikeSway = 4, StrikeLegitimacy = 2;
    /// <summary>Breaking an Act: the chance a year of being found, in the hundred; the legitimacy it costs; the years before it may be broken again.</summary>
    public const int FoundPct = 8, FoundLegitimacy = 3, FoundSway = -8, BarredFor = 8;
    public const string Grip = "law_grip", EdictLimit = "edict_limit";
    public const string DefiedFlag = "law_defied", GaveWayFlag = "law_gave_way", FoundFlag = "act_broken_found", SettledFlag = "law_settled";
    public const string DefiedCounter = "laws_defied", ForcedCounter = "laws_forced", BargainedCounter = "laws_bargained", StruckCounter = "laws_struck", BrokenCounter = "acts_broken", FoundCounter = "acts_broken_found";
    public const string Force = "force", Bargain = "bargain", Strike = "strike";
    public static readonly string[] Answers = { Force, Bargain, Strike };

    public static string SinceKey(string house, string law) => $"law_since:{house}:{law}";
    private static string DefiedKey(string house, string law) => $"law_defied:{house}:{law}";
    private static string ByKey(string house, string law) => $"law_defied_by:{house}:{law}";
    private static string ForcedKey(string house, string law) => $"law_forced:{house}:{law}";
    private static string BreaksKey(string house, string law) => $"act_broken:{house}:{law}";
    private static string BarredKey(string house, string law) => $"act_barred:{house}:{law}";
    private const string Defying = "laws_defied_now", Breaking = "acts_broken_now";
    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }
    private static void Bump(World w, string key, int by = 1) => w.WorldCounters[key] = w.Counter(key) + by;
    /// <summary>A law in the middle of a sentence: "the Usury Law"; "the law on the dues" for one of the house's own.</summary>
    public static string Named(LawDef law) => law.Scope == "senate" ? SenateActs.InASentence(law.Name) : law.Id == "march_law" ? "march law" : "the law on " + Counted.Lower(law.Name);
    /// <summary>The player's deed about a law, and which law it was, for the year's reports.</summary>
    private static void Mark(World w, PolicyCatalog cat, string flag, LawDef law) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; w.WorldCounters["law_last:" + flag] = 1 + cat.Laws.ToList().FindIndex(l => l.Id == law.Id); }
    /// <summary>The law one of those deeds was last about.</summary>
    public static LawDef? Last(World w, PolicyCatalog cat, string flag) => w.Counter("law_last:" + flag) is var n && n > 0 && n <= cat.Laws.Count ? cat.Laws[n - 1] : null;
    public static string EstateName(PolicyCatalog cat, string id) => cat.Estate(id)?.Name ?? id;
    private static string Mid(string name) => name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name[4..] : name;

    // ---------------------------------------------------------------- the weighing

    /// <summary>Laws an estate can defy: those of the house, its worlds and its regions. A bench's, a post's and an office's are not the estates' to keep or break.</summary>
    public static bool CanBeDefied(LawDef law) => !law.Reach && law.Scope is "house" or "world" or "region";
    /// <summary>How strongly a house's laws are kept on its worlds.</summary>
    public static int GripOf(World w, PolicyCatalog cat, string houseId) => BaseGrip + (w.House(houseId)?.Legitimacy ?? 0) / PerLegitimacy + PolicySystem.Modifier(w, cat, houseId, Grip);

    /// <summary>What stands against an option: the estate that would fight it hardest, and how hard, with each part said. Null when none minds it enough.</summary>
    public sealed record Weighed(string Estate, int Against, int Grip, IReadOnlyList<(string what, int by)> Why) { public bool Defied => Against > Grip; }
    public static Weighed? Weigh(World w, PolicyCatalog cat, string houseId, LawDef law, LawOptionDef option, LawOptionDef? from = null)
    {
        if (!CanBeDefied(law) || option.Id == law.DefaultOption.Id || Worlds(w, houseId) == 0) return null; Weighed? worst = null;
        int grip = GripOf(w, cat, houseId) - (Defied(w, houseId, law.Id) ? 0 : PolicySystem.Option(w, cat, houseId, law.Id)?.Effects.GetValueOrDefault(Grip) ?? 0);   // a law does not hold itself up: the head's word is not kept by the head's word
        bool leap = from != null && Math.Abs(Place(law, option) - Place(law, from)) >= 2;
        foreach (var e in cat.Estates)
        {
            int mind = -option.Opinions.GetValueOrDefault(e.Id); if (mind < Minds) continue;
            var why = new List<(string, int)> { ($"what {Mid(e.Name)} think of it", mind) }; int regard = -PolicySystem.Approval(w, houseId, e.Id) / 2;
            if (regard != 0) why.Add(($"what they think of the house", regard)); if (leap) why.Add(("two steps taken at once", TwoSteps));
            int against = why.Sum(x => x.Item2); if (worst == null || against > worst.Against) worst = new Weighed(e.Id, against, grip, why);
        }
        return worst;
    }
    private static int Place(LawDef law, LawOptionDef o) { for (int i = 0; i < law.Options.Count; i++) if (law.Options[i].Id == o.Id) return i; return 0; }
    /// <summary>What a law costs to move: its own cost, and one more where it has settled.</summary>
    public static int CostOf(World w, PolicyCatalog cat, string houseId, LawDef law) => law.Cost + (Settled(w, houseId, law.Id) && PolicySystem.OptionId(w, cat, houseId, law.Id) != law.DefaultOption.Id && CanBeDefied(law) ? 1 : 0);

    // ---------------------------------------------------------------- the years

    /// <summary>Years a law has stood as it is. A law nobody has changed is as old as the game.</summary>
    public static int YearsKept(World w, string houseId, string lawId) => w.Turn - Math.Max(0, w.Counter(SinceKey(houseId, lawId)) - 1);
    public static bool Settled(World w, string houseId, string lawId) => YearsKept(w, houseId, lawId) >= SettledAfter && !Defied(w, houseId, lawId);
    /// <summary>What an estate makes of a law as it stands: those who minded it mind it half as much once it has settled.</summary>
    public static int Opinion(World w, string houseId, LawDef law, LawOptionDef? option, string estateId)
    {
        int o = option?.Opinions.GetValueOrDefault(estateId) ?? 0; return o < 0 && CanBeDefied(law) && Settled(w, houseId, law.Id) ? (o - 1) / 2 : o;
    }

    // ---------------------------------------------------------------- defied

    public static bool Defied(World w, string houseId, string lawId) => w.Counter(Defying) > 0 && w.Counter(DefiedKey(houseId, lawId)) > 0;
    public static string? DefiedBy(World w, PolicyCatalog cat, string houseId, string lawId) => Defied(w, houseId, lawId) && w.Counter(ByKey(houseId, lawId)) is var n && n > 0 && n <= cat.Estates.Count ? cat.Estates[n - 1].Id : null;
    public static int DefiedYears(World w, string houseId, string lawId) => Math.Max(0, w.Turn - (w.Counter(DefiedKey(houseId, lawId)) - 1));
    public static List<LawDef> DefiedLaws(World w, PolicyCatalog cat, string houseId) => w.Counter(Defying) <= 0 ? new() : cat.Laws.Where(l => Defied(w, houseId, l.Id)).ToList();
    /// <summary>The law the player's reports speak of: the one defied latest.</summary>
    public static LawDef? Pressing(World w, PolicyCatalog cat) => w.Protagonist?.HouseId is not { } mine ? null : DefiedLaws(w, cat, mine).OrderByDescending(l => w.Counter(DefiedKey(mine, l.Id))).ThenBy(l => l.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>A law has been set (<see cref="PolicySystem.Enact"/>): its years begin again, and an estate stronger than the house's grip defies it from the day it is read out.</summary>
    public static void Made(World w, PolicyCatalog cat, string houseId, LawDef law, LawOptionDef from, LawOptionDef to)
    {
        Clear(w, cat, houseId, law); w.WorldCounters[SinceKey(houseId, law.Id)] = w.Turn + 1; w.WorldCounters.Remove(ForcedKey(houseId, law.Id));
        if (Weigh(w, cat, houseId, law, to, from) is { Defied: true } x) Begin(w, cat, houseId, law, to, x);
    }
    private static void Begin(World w, PolicyCatalog cat, string houseId, LawDef law, LawOptionDef option, Weighed x)
    {
        w.WorldCounters[DefiedKey(houseId, law.Id)] = w.Turn + 1; w.WorldCounters[ByKey(houseId, law.Id)] = 1 + cat.Estates.ToList().FindIndex(e => e.Id == x.Estate); Bump(w, Defying); Bump(w, DefiedCounter);
        var house = w.House(houseId); if (house == null) return; if (law.TaxPolicy) house.TaxPolicy = law.DefaultOption.Id;
        string who = Mid(EstateName(cat, x.Estate)); w.Log($"{char.ToUpperInvariant(who[0])}{who[1..]} of {house.Name}'s worlds would not keep {Named(law)} as it was read out to them, and it went undone.");
        if (houseId != w.Protagonist?.HouseId) return;
        Mark(w, cat, DefiedFlag, law);
        w.Tell("warn", $"{char.ToUpperInvariant(who[0])}{who[1..]} defy {Named(law)}: {Counted.Lower(option.Name)} is on the books, and nobody on your worlds keeps it. Force it, strike a bargain, or strike the law, from Laws", "laws:yours", law.Id);
    }
    private static void Clear(World w, PolicyCatalog cat, string houseId, LawDef law)
    {
        if (w.Counter(DefiedKey(houseId, law.Id)) <= 0) return; w.WorldCounters.Remove(DefiedKey(houseId, law.Id)); w.WorldCounters.Remove(ByKey(houseId, law.Id)); Bump(w, Defying, -1);
        if (houseId == w.Protagonist?.HouseId && DefiedLaws(w, cat, houseId).Count == 0) { w.WorldFlags.Remove(DefiedFlag); w.WorldCounters.Remove("mark:" + DefiedFlag); }   // answered: no report asks what to do about it
        if (law.TaxPolicy && w.House(houseId) is { } h) h.TaxPolicy = PolicySystem.OptionId(w, cat, houseId, law.Id);
    }

    // ---------------------------------------------------------------- the answers

    private static int Worlds(World w, string houseId) => w.HoldingsOf(houseId).Count(h => h.IsPlanet);
    /// <summary>What an answer costs: manpower to hold the squares, or credits to buy the estate's peace (in the books' hundreds).</summary>
    public static int ForceManpower(World w, string houseId) => 4 + 2 * Worlds(w, houseId);
    public static int BargainCredits(World w, PolicyCatalog cat, string houseId, LawDef law)
    {
        var o = PolicySystem.Option(w, cat, houseId, law.Id); var x = o == null ? null : Weigh(w, cat, houseId, law, o); return 4 + 2 * Worlds(w, houseId) + (x == null ? 0 : Math.Max(0, x.Against - x.Grip) / 2);
    }
    public static string? AnswerRefusal(World w, PolicyCatalog cat, string houseId, string lawId, string how)
    {
        var law = cat.Law(lawId); if (law == null || w.House(houseId) is not { } house) return "no such law"; if (!Answers.Contains(how)) return "no such answer";
        if (!Defied(w, houseId, lawId)) return "nobody defies it";
        if (how == Force && house.Treasury.Manpower < ForceManpower(w, houseId)) return $"needs {ForceManpower(w, houseId)} manpower, and the house has {house.Treasury.Manpower}";
        if (how == Bargain && BargainCredits(w, cat, houseId, law) is var c && house.Treasury.Credits < c) return $"needs {Money.Credits(c)}, and the house has {Money.Show(Math.Max(0, house.Treasury.Credits))}";
        return null;
    }
    /// <param name="withWhatThereIs">A report's answer: what the house has, where that is less than the price.</param>
    public static void Answer(World w, PolicyCatalog cat, string houseId, string lawId, string how, bool withWhatThereIs = false)
    {
        if (withWhatThereIs ? !Defied(w, houseId, lawId) || cat.Law(lawId) == null || w.House(houseId) == null : AnswerRefusal(w, cat, houseId, lawId, how) != null) return; var law = cat.Law(lawId)!; var house = w.House(houseId)!; string estate = DefiedBy(w, cat, houseId, lawId) ?? "commons", who = Mid(EstateName(cat, estate)), named = Named(law);
        int price = how == Bargain ? Math.Min(BargainCredits(w, cat, houseId, law), Math.Max(0, house.Treasury.Credits)) : 0;
        if (how == Strike)
        {
            PolicySystem.Enact(w, cat, houseId, lawId, law.DefaultOption.Id); LegitimacyBook.Move(w, house, -StrikeLegitimacy, LegitimacyBook.Laws, law.Name + ", struck down when it was defied"); PolicySystem.Sway(w, houseId, estate, StrikeSway);
            Bump(w, StruckCounter); w.Log($"{house.Name} took back {named}, which {who} had never kept."); return;
        }
        Clear(w, cat, houseId, law); w.WorldCounters[ForcedKey(houseId, lawId)] = w.Turn + ForcedFor;
        if (how == Force)
        {
            house.Treasury.Manpower -= Math.Min(ForceManpower(w, houseId), house.Treasury.Manpower); foreach (var h in w.HoldingsOf(houseId).Where(h => h.IsPlanet)) h.Unrest = Math.Clamp(h.Unrest + ForceUnrest, 0, 100);
            PolicySystem.Sway(w, houseId, estate, ForceSway); Bump(w, ForcedCounter); w.Log($"{house.Name} put men in the squares of its worlds to see {named} kept, and it was kept. {char.ToUpperInvariant(who[0])}{who[1..]} did not forgive it soon.");
        }
        else
        {
            house.Treasury.Credits -= price; PolicySystem.Sway(w, houseId, estate, BargainSway); Bump(w, BargainedCounter); w.Log($"{house.Name} sat down with {who} over {named}. It cost {Money.Credits(price)}, and the law was kept.");
        }
    }

    // ---------------------------------------------------------------- an Act kept or broken

    /// <summary>The Acts one house can quietly break: those it keeps, or does not, on its own worlds and in its own dealings.</summary>
    public static bool CanBeBroken(LawDef law) => law.Scope == "senate" && law.Breaking.Length > 0;
    public static bool Breaks(World w, string houseId, string lawId) => w.Counter(Breaking) > 0 && w.Counter(BreaksKey(houseId, lawId)) > 0;
    /// <summary>Does the house break the law of the Reach that has this effect? Asked wherever the law of the Reach falls on one house.</summary>
    public static bool BreaksEffect(World w, string houseId, string key)
    {
        if (w.Counter(Breaking) <= 0) return false; var cat = SenateActs.Of(w); if (cat.IsEmpty) return false;
        foreach (var law in cat.Laws) if (law.Breaking.Length > 0 && w.Counter(BreaksKey(houseId, law.Id)) > 0 && (PolicySystem.ReachOption(w, cat, law)?.Effects.ContainsKey(key) ?? false)) return true;
        return false;
    }
    /// <summary>What a house does not feel of the law of the Reach, because it breaks it.</summary>
    public static int Unfelt(World w, PolicyCatalog cat, string key, string houseId)
    {
        if (w.Counter(Breaking) <= 0) return 0; int sum = 0;
        foreach (var law in cat.Laws) if (law.Breaking.Length > 0 && w.Counter(BreaksKey(houseId, law.Id)) > 0) sum += PolicySystem.ReachOption(w, cat, law)?.Effects.GetValueOrDefault(key) ?? 0;
        return sum;
    }
    public static string? BreakRefusal(World w, PolicyCatalog cat, string houseId, string lawId)
    {
        var law = cat.Law(lawId); if (law == null || !CanBeBroken(law)) return "it is not a law one house can break"; if (!w.OfTheReach(houseId)) return "your house has broken away, and no Act binds it"; if (Breaks(w, houseId, lawId)) return null;
        if (PolicySystem.ReachOption(w, cat, law) is not { } o || o.Id == law.DefaultOption.Id) return "no Act stands to be broken: the custom is in force";
        return w.Counter(BarredKey(houseId, lawId)) > w.Turn ? $"your house was found breaking it, and is watched until year {w.Counter(BarredKey(houseId, lawId))}" : null;
    }
    /// <summary>A house begins to break an Act, or goes back to keeping it.</summary>
    public static void SetBreaking(World w, string houseId, string lawId, bool breaking)
    {
        string k = BreaksKey(houseId, lawId); bool was = w.Counter(k) > 0; if (was == breaking) return;
        if (breaking) { w.WorldCounters[k] = w.Turn + 1; Bump(w, BrokenCounter); } else w.WorldCounters.Remove(k); Bump(w, Breaking, breaking ? 1 : -1);
    }
    /// <summary>The chance in the hundred, this year, that a house which breaks an Act is found: more under an upright praetor or a trusted bench of magistrates, less with a spymaster on the house's council.</summary>
    public static int ChanceFound(World w, string houseId)
    {
        int pct = FoundPct + LadderSystem.Trust(w) / 10; if (w.Magistrates.Any(m => m.OfficeId == LadderSystem.Praetor && w.Char(m.CharacterId) is { Alive: true } c && (c.NatureTraits.Contains("Honorable") || c.NatureTraits.Contains("Just")))) pct += 6;
        if (w.House(houseId)?.Duty(HouseholdSystem.Spymaster) != null) pct -= 5; return Math.Clamp(pct, 3, 40);
    }
    public static int FineOf(World w, string houseId) => Math.Max(0, Math.Min(4 + 2 * Worlds(w, houseId), w.House(houseId)?.Treasury.Credits ?? 0));
    /// <summary>A house is found breaking an Act: it pays a fine to the holder of the capital, loses legitimacy, and keeps the law.</summary>
    public static void Found(World w, PolicyCatalog cat, string houseId, LawDef law, string by)
    {
        if (!Breaks(w, houseId, law.Id) || w.House(houseId) is not { } house) return; int fine = FineOf(w, houseId); SetBreaking(w, houseId, law.Id, false); w.WorldCounters[BarredKey(houseId, law.Id)] = w.Turn + BarredFor; Bump(w, FoundCounter);
        house.Treasury.Credits -= fine; Presentation.TurnStages.Note(w, house, $"The fine for breaking {Named(law)}", -fine); var chair = RegionSystem.CapitalHolder(w); if (chair != null && chair.Id != houseId) { chair.Treasury.Credits += fine; Presentation.TurnStages.Note(w, chair, $"The fine of {house.Name}", fine); }
        LegitimacyBook.Move(w, house, -FoundLegitimacy, LegitimacyBook.Laws, "Found breaking " + Named(law)); PolicySystem.Sway(w, houseId, "magistrates", FoundSway);
        w.Log($"{by} found that {house.Name} had been breaking {Named(law)}. It paid {Money.Credits(fine)}, and was thought the less of.");
        if (houseId == w.Protagonist?.HouseId)
        {
            Mark(w, cat, FoundFlag, law);
            w.Tell("bad", $"{by} found your house breaking {Named(law)}: a fine of {Money.Credits(fine)}, and {FoundLegitimacy} legitimacy lost", "laws:reach", law.Id);
        }
    }
    /// <summary>The Act the player's house was last found breaking, for its report.</summary>
    public static LawDef? LastFound(World w, PolicyCatalog cat) => Last(w, cat, FoundFlag);
    /// <summary>Every house that breaks an Act now, and which.</summary>
    public static List<(House house, LawDef law)> Breakers(World w, PolicyCatalog cat) =>
        w.Counter(Breaking) <= 0 ? new() : w.Houses.Values.OrderBy(h => h.Id, StringComparer.Ordinal).SelectMany(h => cat.Laws.Where(l => l.Breaking.Length > 0 && Breaks(w, h.Id, l.Id)).Select(l => (h, l))).ToList();

    // ---------------------------------------------------------------- the year

    /// <summary>Each year: what was defied may give way, what was kept may be defied, other heads answer, and houses that break an Act may be found.</summary>
    public static void Tick(World w, PolicyCatalog cat, OfficeCatalog offices)
    {
        if (cat.IsEmpty) return; string mine = w.Protagonist?.HouseId ?? "";
        foreach (var f in new[] { DefiedFlag, GaveWayFlag, FoundFlag, SettledFlag }) if (w.HasFlag(f) && w.Counter("mark:" + f) < w.Turn - 1) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
            foreach (var law in cat.Laws.Where(CanBeDefied))
            {
                bool defied = Defied(w, h.Id, law.Id); if (!w.Laws.TryGetValue(h.Id, out var set) || !set.TryGetValue(law.Id, out var oid) || law.Option(oid) is not { } o || o.Id == law.DefaultOption.Id) { if (defied) Clear(w, cat, h.Id, law); continue; }
                if (!PolicySystem.HoldsScope(w, h.Id, law.Scope)) { if (defied) Clear(w, cat, h.Id, law); continue; }
                var x = Weigh(w, cat, h.Id, law, o);
                if (defied)
                {
                    if ((x == null || !x.Defied) && DefiedYears(w, h.Id, law.Id) >= HoldsOut)
                    {
                        Clear(w, cat, h.Id, law); w.Log($"{h.Name} waited, and {Named(law)} came to be kept on its worlds after all.");
                        if (h.Id == mine) { Mark(w, cat, GaveWayFlag, law); w.Tell("good", $"{EstateName(cat, x?.Estate ?? "commons")} keep {Named(law)} now: your house's grip is the stronger", "laws:yours", law.Id); }
                    }
                    else if (h.Id != mine && DefiedYears(w, h.Id, law.Id) >= 1) Reply(w, cat, h, law);
                }
                else if (x is { } y && y.Against > y.Grip + Slack && !Settled(w, h.Id, law.Id) && w.Counter(ForcedKey(h.Id, law.Id)) <= w.Turn && w.Counter(SinceKey(h.Id, law.Id)) > 0) Begin(w, cat, h.Id, law, o, y);
                else if (h.Id == mine && YearsKept(w, h.Id, law.Id) == SettledAfter && w.Counter(SinceKey(h.Id, law.Id)) > 0) { Mark(w, cat, SettledFlag, law); w.Tell("good", $"{law.Name}: {Counted.Lower(o.Name)}, ten years kept, is the custom of your worlds now. Whoever minded it minds it half as much", "laws:yours", law.Id); }
            }
        foreach (var law in cat.Laws.Where(CanBeBroken))
        {
            var act = PolicySystem.ReachOption(w, cat, law); bool stands = act != null && act.Id != law.DefaultOption.Id;
            foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
            {
                bool breaks = Breaks(w, h.Id, law.Id); if (breaks && (!stands || !w.OfTheReach(h.Id))) { SetBreaking(w, h.Id, law.Id, false); continue; } if (!stands || !w.OfTheReach(h.Id)) continue;
                if (breaks) { if (Hash($"found:{h.Id}:{law.Id}:{w.Turn}") / 7 % 100 < ChanceFound(w, h.Id)) Found(w, cat, h.Id, law, "The magistrates' clerks"); continue; }
                if (h.Id == mine || Hash($"break:{h.Id}:{law.Id}:{w.Turn}") / 7 % 12 != 0 || BreakRefusal(w, cat, h.Id, law.Id) != null) continue;
                var head = Economy.HeadOf(w, h); if (head == null || head.NatureTraits.Contains("Honorable") || head.NatureTraits.Contains("Just")) continue;
                if (SenateActs.Interest(w, h, law.DefaultOption, act!, offices) <= -2) SetBreaking(w, h.Id, law.Id, true);
            }
        }
    }
    /// <summary>Another head answers those who defy a law: by force with men to spare, by a bargain with coin to spare, else the law is struck.</summary>
    private static void Reply(World w, PolicyCatalog cat, House h, LawDef law)
    {
        var head = Economy.HeadOf(w, h); bool gentle = head != null && (head.NatureTraits.Contains("Compassionate") || head.NatureTraits.Contains("Just")); bool restless = w.HoldingsOf(h.Id).Any(x => x.IsPlanet && x.Unrest >= 40);
        if (!gentle && !restless && h.Treasury.Manpower >= ForceManpower(w, h.Id) + 10) Answer(w, cat, h.Id, law.Id, Force);
        else if (h.Treasury.Credits >= BargainCredits(w, cat, h.Id, law) + 20) Answer(w, cat, h.Id, law.Id, Bargain);
        else Answer(w, cat, h.Id, law.Id, Strike);
    }
}
