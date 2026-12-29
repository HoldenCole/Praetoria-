using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Companies of honour (docs/HALLS.md). There are three, and everybody has heard of them. Each has a hall, a rule that it does not break for anybody, and a test that most people fail. They cannot be hired. One of
/// the house may be sent to be tested; and a company that thinks well of the house may be asked to its war, and comes, or says why its rule will not let it. RNG-free.
/// </summary>
public static class HallSystem
{
    public sealed record Order(string Id, string Name, string Icon, string Says, string Rule, string Test, string Skill, string Second, string Master);
    public static readonly Order[] Orders =
    {
        new("bell", "The Ninth Bell", "bell", "They board ships. There have never been more than nine hundred of them, and the bell in their hall is rung once for each who does not come back.", "They will not come to a war that you began.", "Nine nights awake beside the bell, alone, with nothing to do.", "discipline", "gunnery", "keeper of the bell"),
        new("table", "The Empty Chair", "wooden-chair", "Duellists, once. They have a table with one chair that nobody sits in, and they fight for whoever has been wronged, if they can be made to believe it.", "They will not stand beside a house whose name is not good.", "To dine with somebody who has beaten you, and mean it when you drink to them.", "leadership", "tactics", "head of the table"),
        new("stair", "The Unpaid", "stairs-goal", "They carry the hurt off other people's battlefields, under fire, and hold the ground while they do it. They have never taken a coin.", "They will not serve a house whose own people are in revolt.", "Up nine hundred steps with somebody on your back, and then to go down for the next.", "leadership", "discipline", "eldest of the stair"),
    };
    public static readonly string[] Acts = { "send", "gift", "call", "home", "leave" }, Facts = { "hall_name", "hall_rule", "hall_test", "hall_at" };
    public const string PupilChar = "stir_pupil", MasterChar = "stir_hall_master", MemberChar = "stir_hall_member";
    /// <summary>How well a company must think of a house to come; what a gift is and brings; how long one of the house is there; how old they may be; how long a company stays; what it is worth in a storm, and on the house's own walls.</summary>
    public const int Comes = 45, GiftCost = 5, GiftBrings = 8, GiftEvery = 2, Term = 3, Youngest = 14, Oldest = 26, Stays = 3, Storm = 14, Walls = 30, PassAt = 5;

    public static Order? OrderOf(string id) => Orders.FirstOrDefault(o => o.Id == id);
    public static Hall? Get(World w, string id) => w.Halls.FirstOrDefault(h => h.Id == id);
    public static bool With(World w, Hall h) => h.With > 0 && h.With >= w.Turn && w.Protagonist is { } p && w.EnemiesOf(p.HouseId).Any(e => e != "pirates");
    /// <summary>What a company that has come adds to a storm by the player's house, in points of the chance; and to the walls of its worlds, in the hundred.</summary>
    public static int StormHelp(World w, string houseId) => houseId == w.Protagonist?.HouseId && w.Halls.Any(h => With(w, h)) ? Storm : 0;
    public static int WallHelp(World w, string houseId) => houseId == w.Protagonist?.HouseId && w.Halls.Any(h => With(w, h)) ? Walls : 0;
    public static int Skill(Order o, Character c) => c.Skill(o.Skill) + c.Skill(o.Second);

    public static void Tick(World w)
    {
        if (w.Galaxy is not { } g || Deeds.Mine(w) is not { } mine) return;
        if (w.Halls.Count == 0) Open(w, g);
        foreach (var h in w.Halls)
        {
            var o = OrderOf(h.Id)!; if (w.Char(h.MasterId) is not { Alive: true }) h.MasterId = Master(w, h, o).Id;
            h.Members.RemoveAll(id => w.Char(id) is not { Alive: true });
            if (h.With > 0 && !With(w, h)) { h.With = 0; w.Log($"{o.Name} went home, and would not be thanked."); }
            if (h.PupilId.Length == 0) continue;
            if (w.Char(h.PupilId) is not { Alive: true } c || c.HouseId != mine.Id || c.Id == w.ProtagonistId || ChargeSystem.Abroad(w, c)) { if (w.Char(h.PupilId) is { } gone) gone.Flags.Remove(PupilChar); h.PupilId = ""; continue; }
            if (w.Turn > h.PupilSince) c.Skills[o.Skill] = Math.Min(10, c.Skill(o.Skill) + 1);
            if (w.Turn - h.PupilSince >= Term) Test(w, h, o, c, mine);
        }
        // a war, and one of them that would come to it: they say so once
        if (w.EnemiesOf(mine.Id).Any(e => e != "pirates") && w.Halls.FirstOrDefault(h => !With(w, h) && h.Regard >= Comes && Refuses(w, h, mine) == null && w.Counter("hall_word:" + h.Id) is var said && (said == 0 || w.Turn - said > 6)) is { } ready)
        { w.WorldCounters["hall_word:" + ready.Id] = w.Turn; w.WorldCounters["hall_of"] = w.Halls.IndexOf(ready) + 1; Flag(w, MasterChar, w.Char(ready.MasterId)); Deeds.Mark(w, "stirs_hall_war"); return; }
        // word comes from one of them: there is somebody of an age, and nobody has been sent
        if (w.Turn < 5 || w.Counter("hall_asked") is > 0 and var last && w.Turn - last < 9 || w.Halls.Any(h => h.PupilId.Length > 0) || CouldGo(w).Count == 0 || Deeds.Roll(w, "hall") % 4 != 0) return;
        var ask = w.Halls.Where(h => h.Members.Count == 0).OrderBy(h => Deeds.Roll(w, "hall" + h.Id)).FirstOrDefault(); if (ask == null) return;
        w.WorldCounters["hall_asked"] = w.Turn; w.WorldCounters["hall_of"] = w.Halls.IndexOf(ask) + 1; Flag(w, "stir_hall_young", CouldGo(w)[0]); Flag(w, MasterChar, w.Char(ask.MasterId)); Deeds.Mark(w, "stirs_hall_asks:" + ask.Id);
    }
    /// <summary>A pupil who is wanted at home, to be the head of it: the company lets them go, and thinks none the worse.</summary>
    public static void Recall(World w, Character c)
    {
        if (w.Halls.FirstOrDefault(h => h.PupilId == c.Id) is not { } h) return; h.PupilId = ""; c.Flags.Remove(PupilChar); w.Log($"{c.Name} was let go from {Counted.Mid(OrderOf(h.Id)!.Name)} before the test, having a house to lead.");
    }
    private static void Flag(World w, string flag, Character? c) { foreach (var x in w.Characters.Values) x.Flags.Remove(flag); c?.Flags.Add(flag); }
    private static void Open(World w, Praetoria.Core.Galaxy.Galaxy g)
    {
        // each at a star of the Reach that somebody holds, well away from the others
        var at = g.Systems.Keys.Where(s => s != g.Capital && g.RingOf(s) != Ring.Beyond && w.PlanetHolder(s) is { } id && w.OfTheReach(id)).OrderBy(s => Deeds.Hash(Deeds.Salt(w) + "hall" + s)).ThenBy(s => s, StringComparer.Ordinal).ToList(); var used = new List<string>();
        foreach (var o in Orders)
        {
            var s = at.FirstOrDefault(x => used.All(u => g.Hops(x, u) is < 0 or > 4)) ?? at.FirstOrDefault(x => !used.Contains(x)); if (s == null) return; used.Add(s);
            var h = new Hall { Id = o.Id, SystemId = s, Regard = 20 + (int)(Deeds.Hash(Deeds.Salt(w) + o.Id) % 11) }; h.MasterId = Master(w, h, o).Id; w.Halls.Add(h);
        }
    }
    private static Character Master(World w, Hall h, Order o) { int n = w.Counter("hall_masters") + 1; w.WorldCounters["hall_masters"] = n; return Deeds.Make(w, "hall_master_" + n, "", 52, "military", 4, new() { [o.Skill] = 7, [o.Second] = 6 }, new[] { "Honorable", o.Id == "table" ? "Proud" : "Just" }); }
    public static List<Character> CouldGo(World w) => Deeds.Mine(w) is not { } m ? new() : w.LivingCharacters().Where(c => c.HouseId == m.Id && c.Id != w.ProtagonistId && c.Age is >= Youngest and <= Oldest && !c.Flags.Contains(PupilChar) && !c.Flags.Contains(MemberChar) && Deeds.Free(w, c)).OrderBy(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();

    private static void Test(World w, Hall h, Order o, Character c, House mine)
    {
        c.Flags.Remove(PupilChar); h.PupilId = ""; w.WorldCounters["hall_of"] = w.Halls.IndexOf(h) + 1; Flag(w, "stir_hall_young", c); Flag(w, MasterChar, w.Char(h.MasterId));
        bool passed = Skill(o, c) + (int)(Deeds.Roll(w, "test" + c.Id) % 5) >= PassAt + 2;
        if (passed) { c.Flags.Add(MemberChar); h.Members.Add(c.Id); h.Regard = Math.Min(100, h.Regard + 25); c.Skills[o.Second] = Math.Min(10, c.Skill(o.Second) + 1); LifeSystem.Note(w, c, "hall", $"Passed the test of {Counted.Mid(o.Name)}."); LegitimacyBook.Move(w, mine, 3, LegitimacyBook.War, $"{c.Name} is of {Counted.Mid(o.Name)}"); w.Log($"{c.Name} passed the test of {Counted.Mid(o.Name)}, which most people fail."); }
        else { h.Regard = Math.Min(100, h.Regard + 6); LifeSystem.Note(w, c, "hall", $"Three years with {Counted.Mid(o.Name)}, who did not keep {Pronoun.Him(c)}."); w.Log($"{c.Name} came home from {Counted.Mid(o.Name)}. {Counted.Cap(Pronoun.He(c))} had not passed the test, and would not say at what hour of it {Pronoun.He(c)} had stopped."); }
        Deeds.LowerAll(w, "stirs_hall"); Deeds.Mark(w, passed ? "stirs_hall_passed" : "stirs_hall_failed");
    }
    /// <summary>Why a company's own rule keeps it from the house's war, or null.</summary>
    public static string? Refuses(World w, Hall h, House house) => h.Id switch
    {
        "bell" => w.Wars.Any(x => x.HouseA == house.Id && x.ForAlly.Length == 0) ? "their rule is that they come to no war of the side that began it, and you began this one" : null,
        "table" => house.Legitimacy < 45 ? $"their rule is that the name must be good, and yours stands at {house.Legitimacy} of 45" : null,
        _ => w.HoldingsOf(house.Id).Where(x => x.InRebellion || x.Unrest >= 60).OrderByDescending(x => x.Unrest).FirstOrDefault() is { } sore ? $"their rule is that they serve nobody whose own people are in revolt, and there is {sore.Name}" : null
    };

    public static Doing? Deed(World w, string act, string target)
    {
        var t = target.Split(':'); var h = t[0].Length > 0 ? Get(w, t[0]) : w.Counter("hall_of") is > 0 and var i && i <= w.Halls.Count ? w.Halls[i - 1] : null; if (h == null || Deeds.Mine(w) is not { } house) return null;
        var o = OrderOf(h.Id)!; string name = Counted.Mid(o.Name); void Done() { h.Acted = w.Turn; Deeds.LowerAll(w, "stirs_hall"); }
        switch (act)
        {
            case "send":
                var go = CouldGo(w); var who = t.Length > 1 ? go.FirstOrDefault(c => c.Id == t[1]) : go.FirstOrDefault(c => c.Flags.Contains("stir_hall_young")) ?? go.FirstOrDefault(); if (who == null && t.Length > 1) return null;
                return new Doing { Label = who == null ? "Send one of yours" : $"Send {Deeds.First(who)}", Icon = "stairs-goal", Words = who == null ? "" : $"{who.Name} is with {name} for {Counted.Of(Term, "year")}, learns {o.Skill}, and is tested at the end of it", Chip = Counted.Of(Term, "year") + " away", Said = $"send {(who == null ? "one of yours" : Deeds.First(who))} to {name}",
                    No = who == null ? $"nobody of your house is between {Youngest} and {Oldest} and free to go" : h.PupilId.Length > 0 ? $"{w.Char(h.PupilId)?.Name} is there already" : w.Halls.Any(x => x.PupilId.Length > 0) ? "one of yours is with another of the companies" : null,
                    Act = () => { if (who == null) return; h.PupilId = who.Id; h.PupilSince = w.Turn; who.Flags.Add(PupilChar); Done(); w.Log($"{who.Name} went to {name} at {w.Galaxy?.System(h.SystemId)?.Name}, with one bag, which was the most that {Pronoun.He(who)} was allowed."); } };
            case "gift": return new Doing { Label = o.Id == "stair" ? "Send blankets, not money" : o.Id == "bell" ? "Send rope for the bell" : "Send wine for the table", Icon = "trade", Credits = GiftCost, Words = $"{name} think the better of you by {GiftBrings}", Chip = $"+{GiftBrings} regard", Said = $"send a present to {name}",
                    No = h.Acted > 0 && w.Turn - h.Acted < GiftEvery && w.Counter("hall_gift:" + h.Id) == h.Acted ? "they have had something from you very lately, and would wonder why" : h.Regard >= 100 ? "they could not think better of you" : null, Act = () => { h.Regard = Math.Min(100, h.Regard + GiftBrings); Done(); w.WorldCounters["hall_gift:" + h.Id] = w.Turn; w.Log($"{house.Name} sent something useful to {name}. They wrote back one line, which was a good deal for them."); } };
            case "call":
                bool war = w.EnemiesOf(house.Id).Any(e => e != "pirates"); if (!war && t[0].Length == 0) return null;
                return new Doing { Label = "Ask them to your war", Icon = "flag-objective", Influence = 2, Words = $"they stand with you for as much as {Counted.Of(Stays, "year")} of it: {Storm} in 100 more to any storm of yours, and {Walls} in 100 more to your walls", Chip = "They come", Said = $"ask {name} to your war",
                    No = !war ? "you have no war to ask them to" : With(w, h) ? "they are with you already" : h.Regard < Comes ? $"they do not think well enough of you ({h.Regard} of {Comes})" : Refuses(w, h, house), Act = () => { h.With = w.Turn + Stays; h.Regard = Math.Max(0, h.Regard - 20); Done(); w.Log($"{o.Name} came to {house.Name}'s war. They arrived at night, asked where they were to stand, and stood there."); w.Tell("good", $"{o.Name} have come to your war", "house:household"); } };
            case "home": return h.PupilId.Length == 0 ? null : new Doing { Label = $"Bring {Deeds.First(w.Char(h.PupilId))} home", Icon = "castle", Good = false, Words = $"{name} think the less of you by 10", Chip = "−10 regard", Said = "bring them home", Act = () => { w.Char(h.PupilId)?.Flags.Remove(PupilChar); w.Log($"{w.Char(h.PupilId)?.Name} was called home from {name} before the test."); h.PupilId = ""; h.Regard = Math.Max(0, h.Regard - 10); Done(); } };
            case "leave": return new Doing { Label = "Let it be", Icon = "hourglass", Good = false, Words = "nobody goes", Chip = "Nobody goes", Said = "let it be", Act = Done };
        }
        return null;
    }
    public static string? Fact(World w, string key)
    {
        if (w.Counter("hall_of") is not (> 0 and var i) || i > w.Halls.Count) return ""; var h = w.Halls[i - 1]; var o = OrderOf(h.Id)!;
        return key switch { "hall_name" => Counted.Mid(o.Name), "hall_rule" => o.Rule, "hall_test" => o.Test, "hall_at" => w.Galaxy?.System(h.SystemId)?.Name, _ => "" };
    }
}
