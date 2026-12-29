using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Rivals sent after you by name (docs/STIRRINGS.md). A house that hates the head's hires a captain against it: somebody with a ship, a face and a record, who takes its cargoes until something is done. Met blade to
/// blade, trapped or paid off; and once beaten, let go, hired, handed over or killed. One let go comes back, marked by it, and sometimes on the other side. RNG-free.
/// </summary>
public static class HunterSystem
{
    public const string WhoChar = "stir_hunter", HiredFlag = "stirs_hunter_hired", StrikesFlag = "stirs_hunter_strikes", BeatenFlag = "stirs_hunter_beaten", BackFlag = "stirs_hunter_returns", LastKey = "hunter_last", DuelKey = "hunter";
    public static readonly string[] Acts = { "write", "outbid", "guard", "duel", "trap", "payoff", "nothing", "spare", "hire", "hand", "kill", "welcome", "away" };
    public static readonly string[] Facts = { "hunter_ship", "hunter_look", "hunter_seen", "hunter_scar", "hunter_employer", "hunter_took", "hunter_record", "hunter_world" };
    public const int First = 6, Every = 6, HatedAt = -25, StrikeEvery = 2, PayCredits = 6, HireCredits = 5, GuardCredits = 3, TrapHulls = 5, QuietYears = 3, MostTaken = 8, MostRaids = 4;

    private static readonly string[] Ships = { "Latecomer", "Second Opinion", "Hard Winter", "Nobody's Daughter", "Fair Warning", "The Long Memory", "Quiet Word", "Small Print", "Last Tenant", "Ready Money" };
    private static readonly string[] Looks = { "a grey plait and a burned left hand", "a grocer's face and very steady eyes", "a coat with somebody else's buttons on it", "a shaved head and a voice like a schoolroom", "white eyebrows and no other hair at all", "one brown eye, and one that cost a good deal of money", "a slight limp, and a habit of arriving early" };
    private static readonly string[] Scars = { "a new scar from the ear to the chin", "two fingers fewer on the right hand", "a left arm that does not bend", "a patch, and a way of turning the whole head to look" };
    private static readonly string[] Pasts = { "took a tax ship inside sight of the customs house", "outran three frigates by turning round", "held a governor for a month, and was asked to the wedding afterwards", "has never fired first, and never needed to fire twice", "sank a friend, on contract, and paid for the stone", "gave back a cargo of medicine, and sent a bill for the carriage" };

    public static Character? Who(World w) => w.Hunter is { } h && w.Char(h.PersonId) is { Alive: true } c ? c : null;
    public static House? Employer(World w) => w.Hunter is { } h ? w.House(h.EmployerId) : null;
    /// <summary>In words, for the window: what they are about.</summary>
    public static string StateSays(World w, Hunter h) => h.State switch { "beaten" => "at your mercy", "quiet" => $"paid to stay away until year {h.Next}", "loose" => "let go, and not heard of since", _ => w.Turn >= h.Next ? "out there now" : $"expected in year {h.Next}" };

    public static void Tick(World w)
    {
        if (w.Hunter is { } h) { Go(w, h); return; }
        foreach (var c in w.Characters.Values) c.Flags.Remove(WhoChar);
        if (w.Turn < First || w.Counter(LastKey) > 0 && w.Turn - w.Counter(LastKey) < Every || Deeds.Mine(w) is not { } mine || !w.HoldingsOf(mine.Id).Any()) return;
        var by = Deeds.Reach(w).Where(x => x.Id != mine.Id && x.Treasury.Credits >= 25).Select(x => (x, like: Opinion.OfHouse(w, x, mine) - (w.AtWar(x.Id, mine.Id) ? 25 : 0) - (FeudSystem.Between(w, x.Id, mine.Id) ? 25 : 0))).Where(x => x.like <= HatedAt).OrderBy(x => x.like).ThenBy(x => x.x.Id, StringComparer.Ordinal).Select(x => x.x).FirstOrDefault();
        if (by != null) Hire(w, by);
    }
    public static Hunter Hire(World w, House by)
    {
        int n = w.Counter("hunters") + 1; w.WorldCounters["hunters"] = n; uint r = Deeds.Hash(Deeds.Salt(w) + "hunter" + n); string[] nature = r % 3 == 0 ? new[] { "Honorable", "Calm" } : r % 3 == 1 ? new[] { "Ruthless", "Patient" } : new[] { "Proud", "Brave" };
        var c = Deeds.Make(w, "hunter_" + n, WhoChar, 30, "military", 3, new() { ["tactics"] = 6, ["leadership"] = 5, ["gunnery"] = 5, ["discipline"] = 6 }, nature); by.Treasury.Credits -= 6; TurnStages.Note(w, by, "A captain hired for private work", -6);
        var h = w.Hunter = new Hunter { PersonId = c.Id, EmployerId = by.Id, Ship = Ships[(n + r / 5) % Ships.Length], Look = Looks[r / 7 % Looks.Length], Since = w.Turn, Next = w.Turn + 1, SystemId = Where(w) }; int p = (int)(r / 13 % Pasts.Length); h.Record.Add($"{Counted.Cap(Pasts[p])}."); h.Record.Add($"{Counted.Cap(Pasts[(p + 2) % Pasts.Length])}.");
        Deeds.Mark(w, HiredFlag); w.Log($"{by.Name} hired a captain. {c.Name} of the {Bare(h.Ship)} was given a purse, a chart and one name, and the name was {w.Protagonist!.Name}."); w.Tell("warn", $"{by.Name} has hired {c.Name} of the {Bare(h.Ship)} to go after your cargoes", "character:life", c.Id); return h;
    }
    public static string Bare(string ship) => ship.StartsWith("The ", StringComparison.Ordinal) ? ship[4..] : ship;
    private static string Where(World w) { var at = w.HoldingsOf(w.Protagonist!.HouseId).Select(x => x.SystemId).Where(s => s.Length > 0).OrderBy(s => Deeds.Roll(w, "where" + s)).FirstOrDefault(); return at ?? w.Galaxy?.Capital ?? ""; }

    private static void Go(World w, Hunter h)
    {
        if (Who(w) is not { } c) { Over(w); return; } var mine = Deeds.Mine(w); var by = Employer(w); if (mine == null) return; c.Flags.Add(WhoChar);
        if (h.State == "beaten") { if (!w.WorldFlags.Contains(BeatenFlag)) LetGo(w, h, c); return; }
        if (h.State == "loose") { if (w.Turn >= h.Next) { Deeds.Mark(w, BackFlag); w.Log($"The {Bare(h.Ship)} was seen again. {c.Name} was aboard it, with {h.Scar}."); h.Next = w.Turn + 3; h.State = "back"; } return; }
        if (h.State == "back") { if (!w.WorldFlags.Contains(BackFlag)) Over(w); return; }
        if (by == null || !PolitySystem.InReach(w, by.Id) || Opinion.OfHouse(w, by, mine) >= 10) { w.Log($"Nobody was paying {c.Name} any longer, and the {Bare(h.Ship)} went to look for somebody who would."); w.Tell("good", $"{c.Name} is no longer being paid to hunt you, and has gone", "character:life", c.Id); Over(w); return; }
        if (w.Turn < h.Next) return; h.State = "hunting";
        if (h.Won >= MostRaids) { w.Log($"{c.Name} sent {by.Name} a last account, was paid, and took the {Bare(h.Ship)} somewhere warmer. {mine.Name} had never once laid a hand on {Pronoun.Him(c)}."); w.Tell("info", $"{c.Name} has had all that {by.Name} paid for, and has left your convoys alone", "character:life", c.Id); Over(w); return; }
        if (w.Counter("hunter_guard") >= w.Turn && w.Counter("hunter_guard") > 0) { w.WorldCounters.Remove("hunter_guard"); h.Next = w.Turn + StrikeEvery; h.Lost++; h.Record.Add($"Year {w.Turn}: found your convoy under guard, and went home hungry."); w.Log($"The {Bare(h.Ship)} looked at {mine.Name}'s convoy for a whole day, counted the escorts, and went away."); w.Tell("good", $"{c.Name} came for your convoy, saw the guard on it, and left", "character:life", c.Id); return; }
        h.SystemId = Where(w); int took = (int)Math.Clamp(mine.Treasury.Credits / 6, 0, MostTaken); mine.Treasury.Credits -= took; if (took > 0) TurnStages.Note(w, mine, $"Cargoes taken by the {Bare(h.Ship)}", -took); h.Took += took; h.Won++; h.Next = w.Turn + StrikeEvery; string at = w.Galaxy?.System(h.SystemId)?.Name ?? "the crossing";
        h.Record.Add(took > 0 ? $"Year {w.Turn}: took {Money.Credits(took)} of yours at {at}." : $"Year {w.Turn}: stopped a convoy of yours at {at}, and found it empty."); Deeds.Mark(w, StrikesFlag); w.Log($"{c.Name} took a convoy of {mine.Name}'s at {at}, and left the crews in their boats with water, a compass and the captain's regards."); w.Tell("bad", took > 0 ? $"{c.Name} of the {Bare(h.Ship)} has taken {Money.Credits(took)} of yours at {at}" : $"{c.Name} of the {Bare(h.Ship)} has stopped a convoy of yours at {at}, and found nothing in it worth the taking", "character:life", c.Id); if (h.SystemId.Length > 0) MapMarks.Add(w, MapMarks.Raid, h.SystemId, MapMarks.Sometime(w, h.SystemId), h.EmployerId, mine.Id, $"{c.Name} takes a convoy at {at}");
    }
    private static void Over(World w) { if (w.Hunter is { } h) { h.State = "gone"; w.Char(h.PersonId)?.Flags.Remove(WhoChar); } w.Hunter = null; w.WorldCounters[LastKey] = w.Turn; w.WorldCounters.Remove("hunter_guard"); NoDuel(w); Deeds.LowerAll(w, "stirs_hunter"); }
    /// <summary>A meeting agreed to is off: the captain is gone, or the one who agreed to it is.</summary>
    public static void NoDuel(World w) => w.WorldFlags.RemoveWhere(f => f.StartsWith(DuelCalls.Agreed + DuelKey + ":", StringComparison.Ordinal));
    private static void LetGo(World w, Hunter h, Character c) { h.State = "loose"; h.Next = w.Turn + QuietYears; RegardBook.Move(w, c.Id, w.ProtagonistId, 25, RegardBook.Answered, $"Had me, and let me go"); Deeds.LowerAll(w, "stirs_hunter"); w.Log($"{c.Name} was given back {Pronoun.His(c)} coat and put ashore. {Pronoun.HeCap(c)} did not say thank you. {Pronoun.HeCap(c)} stood on the quay until the boat was out of sight."); }

    /// <summary>Beaten, one way or another: the captain is in the head's hands.</summary>
    public static void Beaten(World w, string how)
    {
        if (w.Hunter is not { } h || Who(w) is not { } c) return; h.State = "beaten"; h.Lost++; h.Scar = Scars[Deeds.Hash(c.Id) % (uint)Scars.Length]; h.Record.Add($"Year {w.Turn}: beaten {how}, and in your hands."); LifeSystem.Wound(w, c, how); Deeds.LowerAll(w, "stirs_hunter"); Deeds.Mark(w, BeatenFlag);
        if (Deeds.Mine(w) is { } house) LegitimacyBook.Move(w, house, 2, LegitimacyBook.War, $"Beat {c.Name} of the {Bare(h.Ship)}"); w.Tell("good", $"{c.Name} is beaten, and in your hands: say what is to be done", "character:life", c.Id);
    }
    /// <summary>How a meeting blade to blade with them ended (<see cref="DuelCalls.Settle"/>).</summary>
    public static void Fought(World w, Character me, Character foe, bool won, bool killed, string tally)
    {
        if (w.Hunter is not { } h) return;
        if (killed && won) { w.Log($"{me.Name} met {foe.Name} on the deck of the {Bare(h.Ship)}. {tally} {foe.Name} was killed, and the crew asked if there was any work going."); LegitimacyBook.Move(w, w.House(me.HouseId), 3, LegitimacyBook.War, $"Killed {foe.Name} of the {Bare(h.Ship)}"); DynastySystem.Die(w, foe.Id, "in a duel"); Over(w); return; }
        if (killed) { w.Log($"{me.Name} met {foe.Name} on the deck of the {Bare(h.Ship)}. {tally} {me.Name} was killed. {foe.Name} brought the body home under a flag of truce, and would not take the rest of the fee."); Over(w); DynastySystem.Die(w, me.Id, "in a duel"); return; }
        if (won) { w.Log($"{me.Name} met {foe.Name} on the deck of the {Bare(h.Ship)}. {tally} {foe.Name} went down, and did not get up."); Beaten(w, "in a duel"); return; }
        w.Log($"{me.Name} met {foe.Name} on the deck of the {Bare(h.Ship)}. {tally} {foe.Name} had the better of it, and rowed {me.Name} back {Pronoun.Himself(me)}."); h.Won++; h.Record.Add($"Year {w.Turn}: beat you blade to blade, and let you live."); LegitimacyBook.Move(w, w.House(me.HouseId), -2, LegitimacyBook.War, $"Beaten by {foe.Name} of the {Bare(h.Ship)}"); LifeSystem.Wound(w, me, $"in a duel with {foe.Name}");
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Hunter is not { } h || Who(w) is not { } c || Deeds.Mine(w) is not { } house || w.Protagonist is not { } me) return null; string him = Pronoun.Him(c), he = Pronoun.He(c), first = Deeds.First(c), ship = Bare(h.Ship); var by = Employer(w); bool hunting = h.State is "hunting" or "quiet", beaten = h.State == "beaten", back = h.State == "back";
        void Join(int regard) { c.Flags.Remove(WhoChar); HouseholdSystem.TakeIn(w, me, c, HouseholdSystem.Companion); RegardBook.Move(w, c.Id, me.Id, regard, RegardBook.Household, "Took me on"); w.Log($"{c.Name} came to {house.Name} with one trunk, and hung {Pronoun.His(c)} coat on a hook as if {he} had always hung it there."); Over(w); }
        string? full = HouseholdSystem.Found(w, house.Id).Count >= HouseholdSystem.Room(house) ? "the house keeps as many as it can" : null;
        switch (act)
        {
            case "write": { int like = by == null ? 0 : Opinion.OfHouse(w, by, house); bool yes = like >= -45 || me.Skill("diplomacy") >= 6; return !hunting ? null : new Doing { Label = $"Write to {by?.Name}", Words = yes ? $"{by?.Name} calls {him} off, and thinks 6 the better of you for asking" : $"{by?.Name} hates you too well ({like}) to call {him} off", Chip = yes ? "Called off" : "No use", Icon = "scroll-quill", Good = yes, Influence = 2, Said = $"write to {by?.Name}", No = yes ? null : $"{by?.Name} thinks too ill of you to listen ({like})",
                Act = () => { if (by != null && Economy.HeadOf(w, by) is { } bh) RegardBook.Move(w, bh.Id, me.Id, 6, RegardBook.Answered, "Wrote to me about it, plainly"); LegitimacyBook.Move(w, house, -1, LegitimacyBook.Family, $"Asked {by?.Name} to call off a captain"); w.Log($"{me.Name} wrote to {by?.Name}, and the word “please” was in it. {c.Name} was paid to the end of the month."); Over(w); } }; }
            case "outbid": { int cost = PayCredits + HireCredits; return !hunting ? null : new Doing { Label = "Pay " + him + " double to change sides", Words = $"{c.Name} comes into your household as a companion (tactics {c.Skill("tactics")})", Chip = "Changes sides", Icon = "shaking-hands", Credits = cost, Said = $"outbid {by?.Name} for {c.Name}", No = c.NatureTraits.Contains("Honorable") ? $"{first} has taken somebody's money, and {Pronoun.Verb(c, "do", "does")} not take two" : full, Act = () => Join(5) }; }
            case "guard": return !hunting ? null : new Doing { Label = "Put a guard on the convoys", Words = "the next raid finds nothing it can take", Chip = "Guarded", Icon = "checked-shield", Credits = GuardCredits, Said = "put a guard on the convoys", No = w.Counter("hunter_guard") >= w.Turn && w.Turn > 0 ? "there is one already" : null, Act = () => { w.WorldCounters["hunter_guard"] = w.Turn + 9; Deeds.LowerAll(w, "stirs_hunter"); w.Log($"{house.Name}'s convoys sailed that year with four escorts and no lights."); } };
            case "duel": return !hunting ? null : new Doing { Label = "Call " + him + " out", Words = $"you meet {him} blade to blade on {Pronoun.His(c)} own deck ({FeudSystem.DuelOdds(me, c)} in a hundred for you)", Chip = "You meet", Icon = "crossed-sabres", Good = true, Said = $"call {c.Name} out", No = me.Health < LifeSystem.Frail || me.Age > 65 ? "you are in no state to take the field" : w.WorldFlags.Contains(DuelCalls.Agreed + DuelKey + ":" + c.Id) ? "you are to meet already" : null, Act = () => { w.WorldFlags.Add(DuelCalls.Agreed + DuelKey + ":" + c.Id); Deeds.LowerAll(w, "stirs_hunter"); } };
            case "trap": { int hulls = w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.IsAway && !f.LaidUp).Select(f => f.Strength).DefaultIfEmpty(0).Max(); return !hunting ? null : new Doing { Label = "Set a trap for " + him, Words = $"a fat convoy with a fleet behind it: {first} is taken", Chip = "Taken", Icon = "fleet", Manpower = 3, Said = $"set a trap for {c.Name}", No = hulls < TrapHulls ? $"it wants {Counted.Hulls(TrapHulls)} together in one fleet, and your largest has {hulls}" : w.Turn - h.Since < 1 && h.Won == 0 ? "nobody knows yet where they will come" : null,
                Act = () => { w.Log($"The {ship} came down on a slow grain ship with one lamp out. The grain ship had {Counted.Hulls(Math.Min(hulls, 12))} behind it."); Beaten(w, "in a trap"); } }; }
            case "payoff": return !hunting ? null : new Doing { Label = "Pay " + him + " to stay away", Words = $"nothing more is heard of {him} for {Counted.Word(QuietYears)} years", Chip = "Stays away", Icon = "coins-pile", Credits = PayCredits, Said = $"pay {c.Name} to stay away", No = h.State == "quiet" ? "that has been paid" : null, Act = () => { h.State = "quiet"; h.Next = w.Turn + QuietYears + 1; h.Record.Add($"Year {w.Turn}: took {Money.Credits(PayCredits)} of you to stay away."); Deeds.LowerAll(w, "stirs_hunter"); w.Log($"{house.Name} paid {c.Name} to be somewhere else. {Pronoun.HeCap(c)} sent a receipt."); } };
            case "nothing": return !hunting ? null : new Doing { Label = "Do nothing", Words = $"{first} comes again in year {h.Next}", Chip = "Not yet", Icon = "hourglass", Good = false, Said = "do nothing about it", Act = () => Deeds.LowerAll(w, "stirs_hunter") };
            case "spare": return !beaten ? null : new Doing { Label = "Let " + him + " go", Words = $"{first} thinks 25 the better of you, and will be back some day", Chip = "Let go", Icon = "dove", Said = $"let {c.Name} go", Act = () => LetGo(w, h, c) };
            case "hire": return !beaten ? null : new Doing { Label = "Offer " + him + " a place", Words = $"{c.Name} comes into your household as a companion (tactics {c.Skill("tactics")})", Chip = "A place with you", Icon = "shaking-hands", Credits = HireCredits, Said = $"offer {c.Name} a place", No = full, Act = () => Join(15) };
            case "hand": return !beaten ? null : new Doing { Label = "Hand " + him + " to the courts", Words = $"{first} says who paid, aloud: {by?.Name} loses 6 legitimacy, and you gain 2", Chip = "Who paid", Icon = "scales", Said = $"hand {c.Name} to the courts", Act = () => { LegitimacyBook.Move(w, by, -6, LegitimacyBook.Courts, $"Named in court as the one who hired {c.Name}"); LegitimacyBook.Move(w, house, 2, LegitimacyBook.Courts, $"Brought {c.Name} to court"); if (by != null && Economy.HeadOf(w, by) is { } bh) RegardBook.Move(w, bh.Id, me.Id, -12, RegardBook.Answered, "Had it said in open court"); w.Log($"{c.Name} was asked in open court who had paid {him}. {Pronoun.HeCap(c)} named {by?.Name}, spelled it, and was sent to the mines for ten years."); Over(w); } };
            case "kill": return !beaten ? null : new Doing { Label = "Have " + him + " shot", Words = $"it ends there; 3 legitimacy goes with it, and strain", Chip = "−3", Icon = "threat", Good = false, Said = $"have {c.Name} shot", Act = () => { LegitimacyBook.Move(w, house, -3, LegitimacyBook.War, $"Had {c.Name} shot, who had given up {Pronoun.His(c)} blade"); me.Stress = Math.Min(100, me.Stress + 8); w.Log($"{c.Name} was shot on the quay, facing the water. {Pronoun.HeCap(c)} had asked for that, and it was the only thing {he} asked for."); DynastySystem.Die(w, c.Id, "shot"); Over(w); } };
            case "welcome": return !back ? null : new Doing { Label = "Ask " + him + " in", Words = $"{c.Name} comes into your household as a companion (tactics {c.Skill("tactics")}), for nothing", Chip = "On your side", Icon = "three-friends", Said = $"ask {c.Name} in", No = full, Act = () => Join(20) };
            case "away": return !back ? null : new Doing { Label = "Thank " + him + ", and no more", Words = $"{first} tells you what {by?.Name ?? "the other side"} is about, and goes ({Counted.Signed(2)} legitimacy)", Chip = "+2", Icon = "spyglass", Said = $"send {c.Name} on", Act = () => { LegitimacyBook.Move(w, house, 2, LegitimacyBook.War, $"Even {c.Name} speaks well of it"); w.Log($"{c.Name} drank one glass in {house.Name}'s hall, standing, and went back to {Pronoun.His(c)} ship."); Over(w); } };
        }
        return null;
    }
    public static string? Fact(World w, string key) => w.Hunter is not { } h ? null : key switch { "hunter_ship" => Bare(h.Ship), "hunter_look" => h.Look, "hunter_seen" => Counted.Cap(h.Look), "hunter_scar" => h.Scar.Length > 0 ? h.Scar : null, "hunter_employer" => Employer(w)?.Name, "hunter_took" => h.Took <= 0 ? "nothing at all" : Money.Credits(h.Took), "hunter_record" => h.Record.Count > 0 ? h.Record[0].TrimEnd('.').ToLowerInvariant()[..1] + h.Record[0].TrimEnd('.')[1..] : null, "hunter_world" => w.Galaxy?.System(h.SystemId)?.Name, _ => null };
}
