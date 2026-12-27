using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Ruses of war (docs/MILITARY.md, "Ruses of war"): tricks the player devises against a house it is at war with, and springs at a moment of their choosing. One is laid with an agent and some money, by
/// someone of the house who goes to see to it; a year later it is ready, unless it is found out; and it waits until the player springs it, on the map's fleets, in a battle, or under a wall. What each does
/// is in FleetSystem.Ruses.cs; the words are in content/war/ruses.json. Every draw is a hash of the ruse, so no die of the world's own is thrown.
/// </summary>
public static class Ruses
{
    public const string Signals = "signals", Feint = "feint", Gate = "gate", Yard = "yard", Orders = "orders", Colours = "colours", Lanterns = "lanterns", Purse = "purse", Lamp = "lamp";
    public static readonly string[] Kinds = { Signals, Feint, Gate, Yard, Orders, Colours, Lanterns, Purse, Lamp };
    /// <summary>Those that are sprung in the middle of a battle.</summary>
    public static bool InBattle(string kind) => kind is Signals or Feint;
    public const int AgentCost = 1, AtOnce = 2, Lasts = 4, Kept = 16;
    public const string Worked = "worked", Failed = "failed", Found = "found", Dropped = "dropped";
    // the odds, in hundredths
    public const int WorkBase = 52, WorkPerSkill = 5, WorkPerWatch = 4, WorkLeast = 10, WorkMost = 92, TraceBase = 34, TracePerSkill = 3, TracePerWatch = 3, FoundBase = 8, FoundPerWatch = 2, HiredSkill = 2;
    // what comes of them
    public const int GateChance = 25, YardReady = 25, OrdersReady = 10, BlameRegard = 45, BlameWarOneIn = 2, RobbedShare = 8, RobbedMost = 15, TracedRegard = 20, TracedLegitimacy = 3, LampLegitimacy = 8, LampRegard = 12, LampScore = 4, TakenOneIn = 3;
    /// <summary>What it costs to lay, in hundreds of credits.</summary>
    public static int Cost(string kind) => kind switch { Signals => 4, Feint => 2, Gate => 5, Yard => 4, Orders => 3, Colours => 3, Lanterns => 3, Purse => 2, _ => 1 };

    /// <summary>The marks and the facts the reports of it read: a ruse is in place, or has come to its end; who saw to it, and who it was done to.</summary>
    public const string ReadyFlag = "ruse_ready", EndFlag = "ruse_ended", LeadChar = "ruse_lead", MarkChar = "ruse_mark", BlameChar = "ruse_blamed", PlaceFact = "ruse_place", FoeFact = "ruse_foe";

    public static Ruse? Of(World w, string id) => w.Ruses.FirstOrDefault(r => r.Id == id);
    public static IEnumerable<Ruse> Standing(World w) => w.Ruses.Where(r => r.Over == 0);
    /// <summary>The ruse the letters are about.</summary>
    public static Ruse? Told(World w) => Of(w, w.RuseTold);

    private static uint Draw(Ruse r, string what) { uint h = 2166136261; foreach (var ch in r.Id + ":" + r.LeadId + ":" + what) h = (h ^ ch) * 16777619; h ^= h >> 15; h *= 2246822519; h ^= h >> 13; return h % 100; }

    // ---------------- who, and at what odds ----------------

    /// <summary>Those of the house who might see to it: grown, free, well, not the head, and not aboard a fleet; the best at such work first.</summary>
    public static List<Character> Leads(World w, string houseId)
    {
        var aboard = w.Fleets.Values.Where(f => f.OwnerId == houseId).SelectMany(f => new[] { f.AdmiralId, f.CaptainId }).ToHashSet(); var busy = Standing(w).Select(r => r.LeadId).ToHashSet();
        return w.LivingCharacters().Where(c => c.HouseId == houseId && c.Id != w.ProtagonistId && c.Age is >= HouseholdSystem.Adult and < 72 && !FleetSystem.Captive(c) && !c.Flags.Contains(LifeSystem.WoundedChar) && !c.Flags.Contains(LifeSystem.IllChar) && !c.Flags.Contains(DynastySystem.HiddenFlag) && !aboard.Contains(c.Id) && !busy.Contains(c.Id))
            .OrderByDescending(c => c.Skill("intrigue")).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    }
    private static int Skill(World w, string lead) => w.Char(lead) is { Alive: true } c ? c.Skill("intrigue") : HiredSkill;
    private static int Watch(World w, string foe) => w.House(foe) is { } h && Economy.HeadOf(w, h) is { } head ? SchemeSystem.WatchOn(w, head) : 0;
    /// <summary>The chance that it works when it is sprung. A feint is judged by the admiral it is played on, and the bold are easier; a commander with a name for honour comes to a white lamp.</summary>
    public static int WorksAt(World w, Ruse r) => WorksAt(w, r.Kind, r.FoeId, r.TargetId, r.LeadId, r.Works);
    public static int WorksAt(World w, string kind, string foe, string target, string lead, int more = 0)
    {
        int kindly = kind switch { Feint => 14, Purse => 18, Lamp => 16, Gate => -6, Yard => -2, Orders => -4, _ => 4 };
        return Math.Clamp(WorkBase + kindly + WorkPerSkill * Skill(w, lead) - WorkPerWatch * Watch(w, foe) + more, WorkLeast, WorkMost);
    }
    public static int TracedAt(World w, Ruse r) => TracedAt(w, r.Kind, r.FoeId, r.LeadId, r.Traced);
    /// <summary>The chance that it is put down to your house. A battle's tricks are nobody's crime, and a lamp put out is known to everyone.</summary>
    public static int TracedAt(World w, string kind, string foe, string lead, int more = 0) => InBattle(kind) || kind == Lanterns ? 0 : kind == Lamp ? 100 : Math.Clamp(TraceBase - TracePerSkill * Skill(w, lead) + TracePerWatch * Watch(w, foe) + more, 5, 80);
    public static int FoundAt(World w, string foe) => Math.Clamp(FoundBase + FoundPerWatch * Watch(w, foe), 5, 35);
    public static bool RollWorks(World w, Ruse r) => Draw(r, "works") < WorksAt(w, r);
    public static bool RollTraced(World w, Ruse r) => Draw(r, "traced") < TracedAt(w, r);
    public static bool Roll(Ruse r, string what, int oneIn) => Draw(r, what) % (uint)oneIn == 0;

    // ---------------- against whom, and what ----------------

    /// <summary>The houses of the Reach the house is at war with.</summary>
    public static List<string> Foes(World w, string houseId) => w.EnemiesOf(houseId).Where(id => w.OfTheReach(id) && w.House(id) != null).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
    /// <summary>What a ruse of a kind may be laid against: the id, and its name. A kind laid against the whole house has one, with no id.</summary>
    public static List<(string Id, string Name)> Targets(World w, string kind, string foe)
    {
        string At(Fleet f) => w.Galaxy?.System(f.SystemId)?.Name is { Length: > 0 } n ? $"{f.Name}, {Counted.Hulls(f.Strength)}, {(f.Moving ? "last seen at" : "at")} {n}" : $"{f.Name}, {Counted.Hulls(f.Strength)}"; var none = new List<(string, string)>();
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == foe && f.Strength > 0 && !f.IsAway).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
        return kind switch
        {
            Gate => w.Holdings.Values.Where(h => h.OwnerId == foe && h.IsPlanet).OrderByDescending(h => w.Sieges.TryGetValue(h.Id, out var s) && s.BesiegerId == w.Protagonist?.HouseId).ThenBy(h => h.Name, StringComparer.Ordinal).Select(h => (h.Id, h.Name)).ToList(),
            Yard or Orders => fleets.Where(f => f.Company.Length == 0 && !(kind == Orders && HeadAboard(w, f))).Select(f => (f.Id, At(f))).ToList(),
            Lamp => fleets.Where(f => Commander(w, f) != null).Select(f => (f.Id, $"{Commander(w, f)!.Name}, who has {f.Name}")).ToList(),
            Purse => fleets.Where(f => f.Company.Length > 0 && w.FreeCompanies.ContainsKey(f.Company)).Select(f => (f.Id, At(f))).ToList(),
            _ => fleets.Count > 0 || kind is Colours or Lanterns ? new() { ("", w.House(foe)?.Name ?? foe) } : none
        };
    }
    /// <summary>Whether the head of its house has the fleet in person: a letter in their hand would be read by the one who did not write it.</summary>
    public static bool HeadAboard(World w, Fleet f) => w.House(f.OwnerId)?.HeadId is { Length: > 0 } head && (f.AdmiralId == head || f.CaptainId == head) && w.Char(head) is { Alive: true };
    /// <summary>Who commands a fleet of the enemy's and could be asked to a parley: never the head of the house, whom nobody would let go.</summary>
    public static Character? Commander(World w, Fleet f) => new[] { f.AdmiralId, f.CaptainId }.Select(w.Char).FirstOrDefault(c => c is { Alive: true } && c.HouseId == f.OwnerId && !FleetSystem.Captive(c) && w.House(f.OwnerId)?.HeadId != c.Id);
    /// <summary>The houses that might be blamed: of the Reach, at peace with the enemy, and not your own.</summary>
    public static List<House> Blamed(World w, string foe) => w.Houses.Values.Where(h => w.OfTheReach(h.Id) && h.Id != foe && h.Id != w.Protagonist?.HouseId && !w.AtWar(h.Id, foe) && Economy.HeadOf(w, h) is { Alive: true } && w.Holdings.Values.Any(x => x.OwnerId == h.Id)).OrderByDescending(h => FleetSystem.StrengthOf(w, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).ToList();

    public static string? LayRefusal(World w, string houseId, string kind, string foe, string target, string blame, string lead)
    {
        if (!Kinds.Contains(kind)) return "there is no such ruse"; if (TutorialSystem.Running(w)) return "it is not a thing to try in your first years"; if (!Foes(w, houseId).Contains(foe)) return "your house is not at war with them";
        if (Standing(w).Count() >= AtOnce) return $"{AtOnce} are in hand already: nobody can keep more secrets than that"; if (Standing(w).Any(r => r.Kind == kind && r.FoeId == foe)) return "one like it is laid against them already";
        if (kind == Lamp && w.Counter("lamp_broken") > 0) return "no commander in the Reach would come to a lamp of yours again";
        var targets = Targets(w, kind, foe); if (targets.Count == 0) return kind switch { Purse => "they have no hired captains", Gate => "they hold no world with a gate", Lamp => w.Fleets.Values.Any(f => f.OwnerId == foe && f.AdmiralId.Length > 0 && f.AdmiralId == w.House(foe)?.HeadId) ? "the head of their house has the fleet in person, and would not come to a lamp" : "none of their fleets has a commander who could be asked", _ => "they have no fleet to try it on" }; if (targets.All(t => t.Id != target)) return "there is nothing there to lay it against";
        if (kind == Colours && Blamed(w, foe).All(h => h.Id != blame)) return "there is nobody it could be put on"; if (lead.Length > 0 && Leads(w, houseId).All(c => c.Id != lead)) return "they cannot be sent";
        return w.House(houseId)!.Treasury.Credits < Cost(kind) ? $"it wants {Money.Credits(Cost(kind))}, and the treasury holds {Money.Held(w.House(houseId)!.Treasury)}" : null;
    }
    public static Ruse Lay(World w, string houseId, string kind, string foe, string target, string blame, string lead)
    {
        w.House(houseId)!.Treasury.Credits -= Cost(kind); var r = new Ruse { Id = $"{w.Turn}:{kind}:{foe}:{w.Ruses.Count}", Kind = kind, FoeId = foe, TargetId = target, BlameId = kind == Colours ? blame : "", LeadId = lead, Since = w.Turn }; r.Where = Place(w, r); w.Ruses.Add(r); return r;
    }
    /// <summary>What it is laid against, by name.</summary>
    public static string Place(World w, Ruse r) => w.Holding(r.TargetId)?.Name ?? (w.Fleets.TryGetValue(r.TargetId, out var f) ? f.Name : r.Where.Length > 0 ? r.Where : w.House(r.FoeId)?.Name ?? "");

    // ---------------- the year ----------------

    /// <summary>As the year opens: those laid last year are ready, or are found out; one whose war is over, whose mark is gone, or that has waited too long, comes to nothing.</summary>
    public static void Tick(World w)
    {
        Lower(w); string me = w.Protagonist?.HouseId ?? ""; if (w.Ruses.Count == 0) return;
        foreach (var r in Standing(w).ToList())
        {
            if (!w.AtWar(me, r.FoeId)) { End(w, r, Dropped); w.Tell("info", $"The war with {w.House(r.FoeId)?.Name ?? "them"} is over, and what you had laid against them was quietly taken up again", "military:ruses"); continue; }
            if (r.LeadId.Length > 0 && w.Char(r.LeadId) is not { Alive: true }) r.LeadId = "";
            if (Targets(w, r.Kind, r.FoeId).All(t => t.Id != r.TargetId)) { End(w, r, Dropped); w.Tell("info", $"{(r.Where.Length > 0 ? r.Where : "What it was laid against")} is out of reach now, and the ruse laid there came to nothing", "military:ruses"); continue; }
            if (r.Ready > 0 && w.Turn - r.Ready >= Lasts) { End(w, r, Dropped); w.Tell("info", "A ruse of yours waited too long to be sprung: those who were in it have gone home", "military:ruses"); continue; }
            if (r.Ready == 0 && r.Since < w.Turn)
            {
                if (Draw(r, "found") < FoundAt(w, r.FoeId)) { End(w, r, Found); r.Known = true; Caught(w, r); Blame(w, r, half: true); w.Tell("bad", $"A ruse of yours was found out before it was ready: {w.House(r.FoeId)?.Name} knows what you had laid, and who laid it", "military:ruses"); Raise(w, r, EndFlag); continue; }
                r.Ready = w.Turn; w.Tell("good", $"A ruse is ready: it waits for your word", "military:ruses"); Raise(w, r, ReadyFlag);
            }
        }
        if (w.Ruses.Count > Kept) w.Ruses.RemoveAll(r => r.Over > 0 && w.Ruses.Count(x => x.Over > r.Over) >= Kept - AtOnce);
        /* one sprung last year is written of this year, if nothing nearer is */
        if (w.RuseTold.Length == 0 && w.Ruses.LastOrDefault(r => r.Over == w.Turn - 1 && r.End is Worked or Failed && r.Over == w.Turn - 1) is { } last) Raise(w, last, EndFlag);
    }
    private static void Raise(World w, Ruse r, string flag)
    {
        if (w.RuseTold.Length > 0) return; w.RuseTold = r.Id; w.WorldFlags.Add(flag); w.WorldFlags.Add(flag + ":" + r.Kind); if (flag == EndFlag) { w.WorldFlags.Add(EndFlag + ":" + r.End); if (r.Known) w.WorldFlags.Add(EndFlag + ":known"); }
        w.Char(r.LeadId)?.Flags.Add(LeadChar); if (w.House(r.FoeId) is { } foe && Economy.HeadOf(w, foe) is { } head) head.Flags.Add(MarkChar); if (w.House(r.BlameId) is { } bl && Economy.HeadOf(w, bl) is { } bh) bh.Flags.Add(BlameChar);
    }
    private static void Lower(World w)
    {
        if (w.RuseTold.Length == 0) return; w.RuseTold = ""; w.WorldFlags.RemoveWhere(f => f.StartsWith(ReadyFlag, StringComparison.Ordinal) || f.StartsWith(EndFlag, StringComparison.Ordinal));
        foreach (var c in w.Characters.Values) { c.Flags.Remove(LeadChar); c.Flags.Remove(MarkChar); c.Flags.Remove(BlameChar); }
    }
    public static void End(World w, Ruse r, string how) { r.Over = w.Turn; r.End = how; }

    /// <summary>What it costs the house when it is known whose work it was.</summary>
    public static void Blame(World w, Ruse r, bool half = false)
    {
        var me = w.Protagonist; if (me == null || w.House(me.HouseId) is not { } house) return; int by = half ? TracedRegard / 2 : TracedRegard;
        foreach (var id in new[] { r.FoeId, half ? "" : r.BlameId }) if (w.House(id) is { } h && Economy.HeadOf(w, h) is { } head) RegardBook.Move(w, head.Id, me.Id, -(id == r.BlameId ? 2 * by : by), RegardBook.Scheme, me.Id, $"Your house was found to be behind a ruse of the war, in year {w.Turn}.");
        if (!half) LegitimacyBook.Move(w, house, -TracedLegitimacy, LegitimacyBook.Scandal, "A ruse of the war, traced to the house");
    }
    /// <summary>The one who was there when it went wrong: one time in <see cref="TakenOneIn"/> they are taken, and else they get away.</summary>
    public static bool Caught(World w, Ruse r)
    {
        if (w.Char(r.LeadId) is not { Alive: true } c || !Roll(r, "taken", TakenOneIn)) return false;
        foreach (var f in w.Fleets.Values) { if (f.CaptainId == c.Id) f.CaptainId = ""; if (f.AdmiralId == c.Id) f.AdmiralId = ""; }
        FleetSystem.Hold(w, c, r.FoeId); w.Log($"{c.Name} was taken by {w.House(r.FoeId)?.Name ?? "the enemy"} in a coat that did not belong to {Pronoun.Him(c)}, and was held."); return true;
    }
}
