using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Guests at the house (docs/STIRRINGS.md): every few years somebody with a past comes to stay the year. The head gives them one of three rooms, says who is to sit beside them at table, and may make an evening
/// of it. When the year is out they go, with an opinion of the house, and those who go warmly leave something behind. Whoever sat beside them has had a year of them. RNG-free.
/// </summary>
public static class GuestSystem
{
    /// <summary>One sort of guest: what they are, in what room they are easy and in what room they are not, what they can teach, the habit that comes off on others, and what they leave behind them.</summary>
    public sealed record Kind(string Id, string Title, int Age, string Track, int Rank, string Skill, int Level, string Habit, string Likes, string Hates, string Gift, string Icon);
    public static readonly Kind[] Kinds =
    {
        new("admiral", "a retired admiral", 66, "military", 6, "tactics", 9, "Calm", "yard", "best", "ten points of readiness for every fleet of the house", "fleet"),
        new("judge", "a judge struck from the bench", 58, "law", 4, "law", 8, "Honest", "quiet", "yard", "a word with the magistrates, who think 8 the better of the house", "scales"),
        new("cousin", "a cousin with debts", 31, "stewardship", 1, "charisma", 7, "Generous", "best", "yard", "an old share in a mine, worth 600 credits", "coins-pile"),
        new("singer", "a singer the whole Reach has heard", 38, "", 0, "oratory", 8, "Gregarious", "best", "quiet", "a song about the house, worth 3 legitimacy", "public-speaker"),
        new("surveyor", "an old maker of charts", 71, "stewardship", 3, "engineering", 8, "Patient", "quiet", "best", "charts of the empty country, a dozen stars of it", "compass"),
        new("banker", "a banker who has lost a bank", 54, "stewardship", 4, "economics", 9, "Frugal", "yard", "best", "a debt called in somewhere, worth 900 credits", "scales"),
        new("surgeon", "a surgeon of the fleets", 49, "military", 3, "discipline", 7, "Kind", "quiet", "yard", "a month's care: the least well of your family mends by 20", "candle-light"),
        new("master", "a duel master with one good eye", 60, "military", 2, "leadership", 7, "Brave", "yard", "quiet", "a morning's drill every day for a year: a step in discipline for you", "crossed-sabres"),
    };
    public static readonly (string Id, string Name, string Says)[] Rooms =
    {
        ("best", "the great chamber", "The best the house has: the high bed, the good silver, the window on the square."),
        ("quiet", "the room over the library", "Two hundred steps from anybody. Books, a lamp, and a door that shuts."),
        ("yard", "the room by the yard", "Plain, warm, and over the gate. Whoever sleeps there hears everything that comes in or goes out."),
    };
    public const string GuestChar = "stir_guest", ComesFlag = "stirs_guest_comes:", GoesFlag = "stirs_guest_goes:", CoolFlag = "stirs_guest_cool", ColdFlag = "stirs_guest_cold", StayedChar = "came_as_a_guest";
    public static readonly string[] Acts = { "best", "quiet", "yard", "away", "beside", "dine", "gift", "stay", "purse", "part" };
    public static readonly string[] Facts = { "guest_beside", "guest_gift", "guest_room", "guest_teaches" };
    public const int First = 4, Every = 3, StayInfluence = 2, PurseCredits = 3, DineCredits = 1;

    public static Character? Of(World w) => w.Guest is { } g && w.Char(g.PersonId) is { Alive: true } c ? c : null;
    public static Kind? KindOf(World w) => w.Guest is { } g ? Kinds.FirstOrDefault(k => k.Id == g.Kind) : null;
    public static string RoomName(string id) => Rooms.FirstOrDefault(r => r.Id == id).Name ?? "";
    public static string TitleOf(string kind) => Kinds.FirstOrDefault(k => k.Id == kind)?.Title ?? "a guest";

    public static void Tick(World w)
    {
        if (w.Guest is { } g)
        {
            if (Of(w) is not { } who || g.Leaves.Length > 0) { Gone(w); return; }
            if (!Table(w).Any(c => c.Id == g.BesideId)) g.BesideId = w.ProtagonistId;   // whoever sat there is dead, wed into another house or gone away
            if (w.Turn <= g.Since) return;
            int s = Score(w); g.Leaves = s >= 2 ? "warm" : s < 0 ? "cold" : "cool"; var k = KindOf(w)!; Deeds.LowerAll(w, ComesFlag);
            if (g.Leaves == "warm") Taught(w, who, k, 4);
            Deeds.Mark(w, g.Leaves == "warm" ? GoesFlag + k.Id : g.Leaves == "cold" ? ColdFlag : CoolFlag);
            return;
        }
        if (w.Turn < First || w.Turn - w.Counter("guest_last") < Every + (int)(Deeds.Hash(Deeds.Salt(w) + "gap" + w.Counter("guests")) % 2) && w.Counter("guest_last") > 0 || Deeds.Mine(w) is not { } house || ChargeSystem.HeadAbroad(w, house)) return;
        var next = Kinds.Where(k => w.Counter("guest_had:" + k.Id) == 0).OrderBy(k => Deeds.Hash(Deeds.Salt(w) + "guest" + k.Id)).FirstOrDefault(); if (next != null) Comes(w, next.Id);
    }
    public static Character Comes(World w, string kind)
    {
        var k = Kinds.First(x => x.Id == kind); var house = Deeds.Mine(w)!; int n = w.Counter("guests") + 1; w.WorldCounters["guests"] = n; w.WorldCounters["guest_last"] = w.Turn; w.WorldCounters["guest_had:" + kind] = w.Turn;
        var c = Deeds.Make(w, "guest_" + n, GuestChar, k.Age, k.Track, k.Rank, new() { [k.Skill] = k.Level }, new[] { k.Habit }, kind == "cousin" ? house.Name.Replace("House ", "") : "");
        w.Guest = new Guest { PersonId = c.Id, Kind = kind, Since = w.Turn, BesideId = w.ProtagonistId }; Deeds.Mark(w, ComesFlag + kind);
        w.Tell("info", $"{c.Name}, {k.Title}, has come to stay the year", "house:household", c.Id); return c;
    }
    private static void Gone(World w)
    {
        foreach (var c in w.Characters.Values) c.Flags.Remove(GuestChar);
        foreach (var f in new[] { ComesFlag, GoesFlag, CoolFlag, ColdFlag }) Deeds.LowerAll(w, f);
        w.Guest = null; w.WorldCounters["guest_last"] = w.Turn;
    }

    /// <summary>How the year is going for them, cause by cause: the room, who sits beside them, and the evening made of it.</summary>
    public static List<(string Why, int By)> Causes(World w)
    {
        var list = new List<(string, int)>(); if (w.Guest is not { } g || KindOf(w) is not { } k || Of(w) is not { } who) return list; string he = Pronoun.He(who);
        if (g.Room == k.Likes) list.Add(($"{he} {Pronoun.Verb(who, "sleep", "sleeps")} well in {RoomName(g.Room)}", 2)); else if (g.Room == k.Hates) list.Add(($"{he} {Pronoun.Verb(who, "lie", "lies")} awake in {RoomName(g.Room)}", -1));
        if (w.Char(g.BesideId) is { Alive: true } by)
        {
            string name = by.Id == w.ProtagonistId ? "you" : Deeds.First(by); var against = CompanyHabits.Opposites(k.Habit).FirstOrDefault(by.NatureTraits.Contains);
            if (against != null) list.Add(($"{he} cannot abide {(name == "you" ? "your being" : name + ", who is")} {CompanyHabits.Word(w, against)}", -1));
            else if (by.Skill(k.Skill) >= 3 || by.Age < DynastySystem.AgeOfMajority) list.Add((by.Age < DynastySystem.AgeOfMajority ? $"{he} {Pronoun.Verb(who, "like", "likes")} having {name} to teach" : $"{he} and {name} have {k.Skill} to talk about", 1));
        }
        if (g.Dined) list.Add(("the evening you made of it", 1)); return list;
    }
    public static int Score(World w) => Causes(w).Sum(c => c.By);
    /// <summary>Who may sit beside them: anybody of the household old enough for the table.</summary>
    public static List<Character> Table(World w) => w.LivingCharacters().Where(c => c.HouseId == w.Protagonist?.HouseId && c.Age >= 7 && !ChargeSystem.Abroad(w, c) && Deeds.Away(w, c) == null).OrderByDescending(c => c.Id == w.ProtagonistId).ThenBy(c => c.Age < DynastySystem.AgeOfMajority).ThenByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();

    private static void Taught(World w, Character who, Kind k, int rub)
    {
        if (w.Guest is not { } g || w.Char(g.BesideId) is not { Alive: true } by) return;
        if (EducationSystem.Step(w, by, k.Skill)) w.Log($"{by.Name} had sat beside {who.Name} for a year, and learned something of {k.Skill} by it.");
        CompanyHabits.Add(w, by, k.Habit, rub);
    }
    private static void Leave(World w, Character who, int regard, string line) { if (w.Protagonist is { } me) RegardBook.Move(w, who.Id, me.Id, regard, RegardBook.Visit); w.Log(line); Gone(w); }

    private static void Give(World w, Kind k, Character who)
    {
        var house = Deeds.Mine(w)!; var me = w.Protagonist!;
        switch (k.Id)
        {
            case "admiral": foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id)) f.Readiness = Math.Min(100, f.Readiness + 10); break;
            case "judge": PolicySystem.Sway(w, house.Id, "magistrates", 8); break;
            case "cousin": house.Treasury.Credits += 6; break;
            case "banker": house.Treasury.Credits += 9; break;
            case "singer": LegitimacyBook.Move(w, house, 3, LegitimacyBook.Family, $"A song {who.Name} made about the house"); break;
            case "surveyor": Chart(w); break;
            case "surgeon": if (Table(w).OrderBy(c => c.Health).FirstOrDefault() is { } ill) ill.Health = Math.Min(LifeSystem.Cap(ill), ill.Health + 20); break;
            case "master": EducationSystem.Step(w, me, "discipline"); break;
        }
    }
    private static void Chart(World w)
    {
        if (w.Unlit is not { } u || w.Galaxy is not { } g) return; var home = w.HoldingsOf(w.Protagonist!.HouseId).Select(h => h.SystemId).FirstOrDefault(s => s.Length > 0) ?? g.Capital;
        foreach (var s in u.Dark.OrderBy(s => { int h = g.Hops(home, s); return h < 0 ? 999 : h; }).ThenBy(s => s, StringComparer.Ordinal).Take(12).ToList()) u.Dark.Remove(s);
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Guest is not { } g || Of(w) is not { } who || KindOf(w) is not { } k || Deeds.Mine(w) is not { } house) return null; string him = Pronoun.Him(who), he = Pronoun.He(who), first = Deeds.First(who); bool here = g.Leaves.Length == 0;
        switch (act)
        {
            case "best" or "quiet" or "yard":
                return !here ? null : new Doing { Label = Counted.Cap(RoomName(act)), Words = $"{first} stays the year in {RoomName(act)}", Chip = "Stays", Icon = act == "best" ? "crown" : act == "quiet" ? "open-book" : "gears", Said = $"give {who.Name} {RoomName(act)}",
                    No = g.Room == act ? $"{he} {Pronoun.Verb(who, "have", "has")} that room" : null, Act = () => g.Room = act };
            case "away":
                return !here || w.Turn > g.Since ? null : new Doing { Label = "Turn " + him + " away", Words = $"{first} goes on to another house, and thinks 8 the worse of you", Chip = "Sent on", Icon = "anticlockwise-rotation", Good = false, Said = "turn a guest away", Act = () => Leave(w, who, -8, $"{who.Name} came to the door of {house.Name}, and was not asked in.") };
            case "beside":
                var by = w.Char(target); return !here ? null : new Doing { Label = "Sit here", Words = "sits beside " + him, Icon = "three-friends", Said = $"put somebody beside {who.Name}", No = by == null || !Table(w).Contains(by) ? "nobody of the household" : g.BesideId == target ? "sits there already" : null, Act = () => g.BesideId = target };
            case "dine":
                return !here ? null : new Doing { Label = "Make an evening of it", Words = $"{first} is easier in the house (+1)", Chip = "+1", Icon = "candle-light", Credits = DineCredits, Influence = 1, Said = $"make an evening of it for {who.Name}", No = g.Dined ? "it has been done this year" : null, Act = () => { g.Dined = true; w.Log($"{house.Name} lit every lamp in the hall for {who.Name}, {k.Title}, and the neighbours came to see why."); } };
            case "gift":
                return g.Leaves != "warm" ? null : new Doing { Label = "Take what is left", Words = $"left behind: {k.Gift}", Chip = "Left behind", Icon = k.Icon, Said = $"take what {who.Name} left", Act = () => { Give(w, k, who); if (k.Id is "cousin" or "banker") { } Leave(w, who, 10, $"{who.Name} left {house.Name} as {he} had come, with one bag, and left something behind."); } };
            case "stay":
                return g.Leaves != "warm" ? null : new Doing { Label = $"Ask {him} to stay", Words = $"{who.Name} joins the household as a companion ({k.Skill} {who.Skill(k.Skill)})", Chip = "Stays for good", Icon = "three-friends", Influence = StayInfluence, Said = $"ask {who.Name} to stay",
                    No = HouseholdSystem.Found(w, house.Id).Count >= HouseholdSystem.Room(house) ? "the house keeps as many as it can" : null, Act = () => { HouseholdSystem.TakeIn(w, w.Protagonist!, who, HouseholdSystem.Companion); who.Flags.Add(StayedChar); Gone(w); } };
            case "purse":
                return g.Leaves is "" or "cold" ? null : new Doing { Label = "A purse for the road", Words = $"{first} speaks well of the house wherever {he} {Pronoun.Verb(who, "go", "goes")} (+2 legitimacy)", Chip = "+2", Icon = "laurels", Credits = PurseCredits, Said = $"send {who.Name} on with a purse",
                    Act = () => { LegitimacyBook.Move(w, house, 2, LegitimacyBook.Family, $"What {who.Name} said of the house, up and down the Reach"); Leave(w, who, 15, $"{who.Name} left {house.Name} with a full purse, and talked about it at every table for a year."); } };
            case "part":
                return here ? null : new Doing { Label = "See " + him + " off", Words = g.Leaves == "cold" ? $"{first} tells it at other tables (−2 legitimacy)" : "", Chip = g.Leaves == "cold" ? "−2" : "", Icon = "columns", Good = g.Leaves != "cold", Said = $"see {who.Name} off",
                    Act = () => { if (g.Leaves == "cold") LegitimacyBook.Move(w, house, -2, LegitimacyBook.Family, $"What {who.Name} said of a year under its roof"); Leave(w, who, g.Leaves == "cold" ? -10 : 3, g.Leaves == "cold" ? $"{who.Name} left {house.Name} before the breakfast things were out, and had a good deal to say about it." : $"{who.Name} thanked {house.Name}, and went on to somebody else."); } };
        }
        return null;
    }
    public static string? Fact(World w, string key) => w.Guest is not { } g || KindOf(w) is not { } k ? null : key switch
    {
        "guest_beside" => w.Char(g.BesideId) is { Alive: true } c ? c.Id == w.ProtagonistId ? "you" : Deeds.First(c) : null, "guest_gift" => k.Gift, "guest_room" => g.Room.Length > 0 ? RoomName(g.Room) : null, "guest_teaches" => k.Skill, _ => null
    };
}
