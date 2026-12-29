using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The estates keep their own purses (docs/ESTATES.md). Each of the six has money of its own on the worlds of the player's house, and it grows and shrinks by what the house does and by what befalls it: a war pays
/// the officers and starves the merchants, harsh dues fill the magistrates' ledgers and empty the commons' jars. An estate with enough put by means to spend it: for the house if it is well thought of, against it if
/// it is hated, and on itself if it is neither. It is seen coming a year ahead, and can be answered. Only the player's house has them. RNG-free.
/// </summary>
public static class EstatePurses
{
    public static readonly string[] Acts = { "ease", "squeeze", "ask", "leave" };
    public static readonly string[] Facts = { "estate_name", "estate_purse", "estate_means", "estate_why" };
    /// <summary>All in hundreds of credits: what each begins with and can hold; what it needs before it spends; what a thing costs it; and the first year.</summary>
    public const int Begins = 15, Holds = 150, Enough = 40, Spends = 25, First = 5, Every = 3, Warm = 15, Cold = -15;
    public const int EaseCost = 8, EaseRegard = 12, EaseGives = 5, SqueezeRegard = -20, SqueezeMost = 15, AskAt = 15, AskRegard = -5;
    private const string LastKey = "estate_spent_last", SqueezedKey = "estate_squeezed";

    public static EstatePurse? Of(World w, string id) => w.EstatePurses.GetValueOrDefault(id);
    private static PolicyCatalog? Cat(World w) => Deeds.Of(w)?.Content.Policies;
    public static string Name(World w, string id) => Counted.Lower(Cat(w)?.Estate(id)?.Name ?? id.Replace('_', ' '));

    /// <summary>What comes into an estate's purse in a year, and what goes out, each with its cause.</summary>
    public static List<(string Why, int By)> Year(World w, House house, string id)
    {
        var l = new List<(string, int)>(); void Add(string why, int by) { if (by != 0) l.Add((why, by)); }
        var worlds = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).ToList(); bool war = w.EnemiesOf(house.Id).Any(x => x != "pirates"); int rich = worlds.Count == 0 ? 50 : (int)worlds.Average(h => h.Prosperity), restless = worlds.Count(h => h.Unrest >= 50);
        int ventures = w.Businesses.Values.Count(b => b.OwnerId == house.Id), hulls = w.Fleets.Values.Where(f => f.OwnerId == house.Id).Sum(f => f.Strength); string dues = house.TaxPolicy;
        switch (id)
        {
            case "commons": Add("wages", 5); Add("harsh dues", dues == "harsh" ? -4 : 0); Add("lenient dues", dues == "lenient" ? 3 : 0); Add("good years", rich >= 60 ? 3 : 0); Add("bad years", rich < 35 ? -3 : 0); Add("the war", war ? -2 : 0); break;
            case "merchants": Add("the year's trade", 5); Add($"dealings with your {Counted.Of(ventures, "venture")}", Math.Min(4, ventures)); Add("the towns of the far country", Math.Min(3, w.Towns.Count(t => t.Trades))); Add("the war, and the insurance", war ? -5 : 0); Add("convoys lost to a hired captain", w.Hunter is { State: "hunting" } ? -2 : 0); break;
            case "officers": Add("pay", 3); Add($"{Counted.Hulls(hulls)} to crew", Math.Min(5, hulls / 3)); Add("war pay and prizes", war ? 5 : 0); Add("no ships to serve in", hulls == 0 ? -3 : 0); break;
            case "old_blood": Add("rents", 5); Add("the standing of your house", house.Legitimacy >= 60 ? 3 : house.Legitimacy >= 40 ? 1 : 0); Add("harsh dues", dues == "harsh" ? -3 : 0); Add("worlds that are restless", -Math.Min(4, restless * 2)); break;
            case "magistrates": Add("fees", 4); Add("harsh dues, and a share of them", dues == "harsh" ? 5 : 0); Add("lenient dues", dues == "lenient" ? -2 : 0); Add("laws for them to read", Math.Min(3, w.Edicts.Count(e => e.IssuerHouseId == house.Id))); break;
            default: Add("odd jobs", 3); Add("the towns of the far country", Math.Min(5, w.Towns.Count)); Add("patrols, with the war on", war ? 2 : 0); Add("worlds that are restless", Math.Min(3, restless)); break;
        }
        Add("what they live on", -(Of(w, id)?.Money ?? 0) / 12); return l;
    }

    public static void Tick(World w)
    {
        if (w.InAcademy || Deeds.Mine(w) is not { } house || Cat(w) is not { Estates.Count: > 0 } cat || !w.HoldingsOf(house.Id).Any(h => h.IsPlanet)) return;
        foreach (var e in cat.Estates)
        {
            if (!w.EstatePurses.TryGetValue(e.Id, out var p)) w.EstatePurses[e.Id] = p = new EstatePurse { Money = Begins };
            int by = Year(w, house, e.Id).Sum(x => x.By); p.Money = Math.Clamp(p.Money + by, 0, Holds); p.Last = by;
        }
        if (w.EstateMeans is { } m) { Do(w, house, cat, m); w.EstateMeans = null; Deeds.LowerAll(w, "stirs_estate"); w.WorldCounters[LastKey] = w.Turn; return; }
        if (w.Turn < First || w.Counter(LastKey) > 0 && w.Turn - w.Counter(LastKey) < Every) return;
        // whoever feels most strongly and can pay for it; one that feels nothing builds something for itself, and says so
        var next = cat.Estates.Where(e => w.EstatePurses[e.Id].Money >= Enough).Select(e => (e, a: PolicySystem.Approval(w, house.Id, e.Id), last: w.EstatePurses[e.Id].Spent)).OrderByDescending(x => Math.Abs(x.a) + (w.Turn - x.last) * 3).ThenBy(x => x.e.Id, StringComparer.Ordinal).FirstOrDefault(); if (next.e == null) return;
        string way = NoUse(w, house, next.e.Id) != null ? "self" : next.a >= Warm ? "for" : next.a <= Cold ? "against" : "self";
        if (way == "self") { Do(w, house, cat, new EstateIntent { Estate = next.e.Id, Way = way }); w.WorldCounters[LastKey] = w.Turn; return; }
        w.EstateMeans = new EstateIntent { Estate = next.e.Id, Way = way, Since = w.Turn }; Deeds.Mark(w, $"stirs_estate_{way}:{next.e.Id}");
        w.Tell(way == "for" ? "info" : "warn", $"{next.e.Name} have {Money.Credits(w.EstatePurses[next.e.Id].Money)} put by, and mean to spend it {(way == "for" ? "for" : "against")} you", "laws:estates");
    }

    /// <summary>Why there is nothing for an estate to spend its money on for the house, or against it: no ships to refit, no worlds at all. Null where there is.</summary>
    private static string? NoUse(World w, House house, string id) => !w.HoldingsOf(house.Id).Any(h => h.IsPlanet) ? "you have no world for them to do anything on" : id == "officers" && !w.Fleets.Values.Any(f => f.OwnerId == house.Id && f.Strength > 0) ? "you have no ships for them to refit" : null;
    /// <summary>What an estate buys with its money when it is for the house and when it is against it, in the middle of a sentence.</summary>
    public static string Buys(string id, string way) => (id, way) switch
    {
        ("commons", "for") => "send three hundred of their own to crew your ships", ("commons", "against") => "pay for a strike on your richest world",
        ("merchants", "for") => "pay 1,500 credits into your treasury, and call it a loan they have forgotten", ("merchants", "against") => "buy up what your yards need, and sit on it",
        ("officers", "for") => "refit your ships at their own cost", ("officers", "against") => "pay your crews to work slowly",
        ("old_blood", "for") => "give a season of dinners in your honour", ("old_blood", "against") => "give a season of dinners about you",
        ("magistrates", "for") => "find a number of old papers that oblige people to you", ("magistrates", "against") => "bring eleven small suits against you at once",
        ("frontier", "for") => "bring in something rare, and not ask what it is worth", ("frontier", "against") => "arm whoever will make trouble on your worlds", _ => "build something for themselves"
    };
    private static readonly string[] Built = { "a covered market", "a school with a clock", "a bath-house", "a hall to hold meetings in", "a row of almshouses", "a very large weighing machine" };

    /// <summary>What they did, told to the head of the house and not in the chronicle.</summary>
    private static string Yours(string did) => (" " + did).Replace(" its ", " your ").Replace(" to it", " to you").Replace(" against it", " against you").TrimStart();
    private static void Do(World w, House house, PolicyCatalog cat, EstateIntent m)
    {
        var e = cat.Estate(m.Estate); if (e == null || !w.EstatePurses.TryGetValue(m.Estate, out var p) || p.Money < Spends) return; var t = house.Treasury; var worlds = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderByDescending(h => h.Prosperity).ThenBy(h => h.Id, StringComparer.Ordinal).ToList(); if (worlds.Count == 0) return;
        var ships = w.Fleets.Values.Where(f => f.OwnerId == house.Id).ToList(); p.Money -= Spends; p.Spent = w.Turn; string did;
        switch (m.Estate + ":" + (NoUse(w, house, m.Estate) != null ? "self" : m.Way))   // the ships there were when they made up their minds may be gone
        {
            case "commons:for": t.Manpower += 3; did = "sent three hundred of their own to crew its ships"; break;
            case "commons:against": worlds[0].Unrest = Math.Min(100, worlds[0].Unrest + 15); worlds[0].Prosperity = Math.Max(0, worlds[0].Prosperity - 6); did = $"kept {worlds[0].Name} out on strike for a month, and paid every striker"; break;
            case "merchants:for": t.Credits += 15; TurnStages.Note(w, house, "A gift of the merchants", 15); did = "paid 1,500 credits into its treasury, and lost the receipt"; break;
            case "merchants:against": int took = (int)Math.Min(t.Materials, 6); t.Materials -= took; did = "bought up what its yards were waiting for, and sat on it"; break;
            case "officers:for": foreach (var f in ships) f.Readiness = Math.Min(100, f.Readiness + 15); did = "refitted its ships at their own cost"; break;
            case "officers:against": foreach (var f in ships) f.Readiness = Math.Max(5, f.Readiness - 15); did = "paid its crews to work slowly, and they did"; break;
            case "old_blood:for": LegitimacyBook.Move(w, house, 4, LegitimacyBook.Laws, "Dinners the Old Blood gave in your honour"); did = "gave a season of dinners in its honour"; break;
            case "old_blood:against": LegitimacyBook.Move(w, house, -4, LegitimacyBook.Laws, "Dinners the Old Blood gave about you"); did = "gave a season of dinners, and it was all that anybody talked about"; break;
            case "magistrates:for": w.PoolsFor(w.ProtagonistId).Influence += 2; did = "found a number of old papers that obliged people to it"; break;
            case "magistrates:against": int cost = (int)Math.Clamp(t.Credits / 6, 0, 15); t.Credits -= cost; TurnStages.Note(w, house, "Eleven small suits, and the lawyers", -cost); did = "brought eleven small suits against it on one morning"; break;
            case "frontier:for": t.Exotics += 2; did = "brought in something rare in a feed sack, and would not say where it had been"; break;
            case "frontier:against": foreach (var h in worlds.Take(2)) h.Unrest = Math.Min(100, h.Unrest + 10); did = "armed whoever would make trouble on its worlds"; break;
            default: var at = worlds.OrderBy(h => h.Prosperity).ThenBy(h => h.Id, StringComparer.Ordinal).First(); at.Prosperity = Math.Min(100, at.Prosperity + 4); string what = Built[Deeds.Roll(w, "built" + m.Estate) % (uint)Built.Length]; p.Did = $"Year {w.Turn}: built {what} on {at.Name}."; w.Log($"{e.Name} built {what} on {at.Name} with their own money, and put their own name over the door."); return;
        }
        p.Did = $"Year {w.Turn}: {Yours(did)}."; w.Log($"{e.Name} spent what they had put by {(m.Way == "for" ? "for" : "against")} {house.Name}: they {did}."); w.Tell(m.Way == "for" ? "good" : "bad", $"{e.Name} have spent what they had put by: they {Yours(did)}", "laws:estates");
    }

    // ---- what the head may do ----
    public static Doing? Deed(World w, string act, string target)
    {
        string id = target.Length > 0 ? target : w.EstateMeans?.Estate ?? ""; if (Deeds.Mine(w) is not { } house || Cat(w)?.Estate(id) is not { } e || Of(w, id) is not { } p) return null; string who = Name(w, id); int a = PolicySystem.Approval(w, house.Id, id); bool means = w.EstateMeans?.Estate == id;
        string? once = p.Acted == w.Turn && w.Turn > 0 ? "you have had dealings with them this year already" : null; void Done() { p.Acted = w.Turn; }
        void Calmed() { if (means && w.EstateMeans!.Way == "against") { w.EstateMeans = null; w.WorldCounters[LastKey] = w.Turn; } Deeds.LowerAll(w, "stirs_estate"); }
        switch (act)
        {
            case "ease":
                return new Doing { Label = "Give them something", Icon = "shaking-hands", Credits = EaseCost, No = once, Words = $"{who} think {EaseRegard} the better of you{(means && w.EstateMeans!.Way == "against" ? ", and keep their money in their pocket" : "")}", Chip = $"{e.Name} +{EaseRegard}", Said = $"give {who} something",
                    Act = () => { PolicySystem.Sway(w, house.Id, id, EaseRegard); p.Money = Math.Min(Holds, p.Money + EaseGives); Done(); Calmed(); w.Log($"{house.Name} found something to give {who} before they asked twice."); } };
            case "squeeze":
                int take = Math.Min(SqueezeMost, p.Money / 2);
                return new Doing { Label = "Lean on them", Icon = "coins-pile", Good = false, No = once ?? (w.Counter(SqueezedKey) == w.Turn && w.Turn > 0 ? "you have leaned on one of the estates this year already" : take < 5 ? "there is hardly anything in their purse" : null), Words = $"{Money.Credits(take)} out of their purse and into your treasury, and {who} think {-SqueezeRegard} the worse of you", Chip = $"+{Money.Show(take)}, {e.Name} −{-SqueezeRegard}", Said = $"lean on {who}",
                    Act = () => { w.WorldCounters[SqueezedKey] = w.Turn; p.Money -= take; house.Treasury.Credits += take; TurnStages.Note(w, house, $"Taken from {who}", take); PolicySystem.Sway(w, house.Id, id, SqueezeRegard); Done(); if (means && p.Money < Spends) { w.EstateMeans = null; w.WorldCounters[LastKey] = w.Turn; } Deeds.LowerAll(w, "stirs_estate"); w.Log($"{house.Name} sent for the books of {who}, and kept them until it had been paid {Money.Credits(take)}."); } };
            case "ask":
                return new Doing { Label = "Call on them", Icon = "public-speaker", Influence = 1, No = once ?? NoUse(w, house, id) ?? (a < AskAt ? $"they think {Counted.Signed(a)} of you, and want {Counted.Signed(AskAt)} before they put a hand in their pocket" : p.Money < Spends ? $"they have {Money.Credits(p.Money)}, and it would take {Money.Credits(Spends)}" : null), Words = $"they {Buys(id, "for")}, and think {-AskRegard} the less of you for asking", Chip = "They spend it for you", Said = $"call on {who}",
                    Act = () => { Do(w, house, Cat(w)!, new EstateIntent { Estate = id, Way = "for" }); PolicySystem.Sway(w, house.Id, id, AskRegard); Done(); if (means) w.EstateMeans = null; w.WorldCounters[LastKey] = w.Turn; Deeds.LowerAll(w, "stirs_estate"); } };
            case "leave": return !means ? null : new Doing { Label = "Let them", Icon = "hourglass", Good = w.EstateMeans!.Way == "for", Words = $"at the year's end they {Buys(id, w.EstateMeans.Way)}", Chip = w.EstateMeans.Way == "for" ? "They spend it for you" : "They spend it against you", Said = $"let {who} do as they mean to", Act = () => Deeds.LowerAll(w, "stirs_estate") };
        }
        return null;
    }
    public static string? Fact(World w, string key)
    {
        if (w.EstateMeans is not { } m || Of(w, m.Estate) is not { } p || Deeds.Mine(w) is not { } h) return "";
        return key switch { "estate_name" => Name(w, m.Estate), "estate_purse" => Money.Credits(p.Money), "estate_means" => Buys(m.Estate, m.Way), "estate_why" => Year(w, h, m.Estate).Where(x => x.By > 0).OrderByDescending(x => x.By).Select(x => x.Why).FirstOrDefault() ?? "", _ => "" };
    }
}
