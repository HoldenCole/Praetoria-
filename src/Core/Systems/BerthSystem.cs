using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A place aboard somebody else's ship (docs/RANKS.md): the start in which the head of the house is a junior officer. Each year the captain gives an order. It can be done, done better than it was asked, or refused,
/// and each is noticed: by those who hand out ships, by the crew and by the captain. There are three rungs, the junior officer, a watch of one's own and the first officer, and at the end of them a ship. Whether a
/// thing is done better turns on a skill, and the odds are said beforehand. RNG-free: the same year of the same save falls the same way.
/// </summary>
public static class BerthSystem
{
    public static readonly string[] Acts = { "obey", "better", "refuse", "crew", "captain", "study", "transfer", "accept", "wait", "take_chair", "send_below" };
    public static readonly string[] Facts = { "berth_ship", "berth_rung", "berth_captain", "berth_crew" };
    public const string CaptainChar = "stir_captain", OrderFlag = "stirs_berth:", RungFlag = "stirs_berth_rung:", OfferFlag = "stirs_berth_offer", ChairFlag = "stirs_berth_chair";
    public const int ToWatch = 25, ToFirst = 55, ToShip = 85, ObeyNoticed = 5, BetterNoticed = 14, WorseNoticed = -6, RefuseNoticed = -5, Hulls = 2, OfferWaits = 3;
    public static readonly string[] RungNames = { "", "Junior officer", "Officer of the watch", "First officer" };

    /// <summary>An order: its name, the first rung it is given to, the skill that does it better and how hard that is, what refusing it does to the crew, and it in words for the window.</summary>
    public sealed record Order(string Id, int From, string Skill, int Hard, int CrewIfObeyed, int CrewIfRefused, string Says);
    public static readonly Order[] Orders =
    {
        new("watch", 1, "discipline", 5, 0, 0, "keep the middle watch, and wake nobody"), new("boxes", 1, "logistics", 5, -3, 3, "sign for forty boxes that are not there"),
        new("helmsman", 1, "charisma", 5, -12, 14, "write in the log that it was the helmsman"), new("second_boat", 1, "tactics", 6, 0, -10, "go across in the second boat"),
        new("bread", 1, "leadership", 5, -10, 14, "put a stoker on bread and water for ten days"), new("table", 1, "charisma", 5, 0, 4, "wait at the admiral's table, and say nothing"),
        new("pumps", 1, "gunnery", 5, 4, -8, "keep the pumps going until the yard can be reached"), new("short_cut", 2, "tactics", 6, -5, 8, "take the short way, through the old wrecks"),
        new("below", 2, "leadership", 6, -14, 10, "bring up the names of whoever is talking below"), new("light", 2, "leadership", 6, -10, 12, "steer past a light that is asking for help"),
        new("line", 3, "tactics", 7, -4, 2, "hold the line while the next ship in it burns"), new("door", 3, "charisma", 6, 0, 6, "tell the crew that the captain has a cold"),
    };
    public static Order? Now(World w) => w.Berth is { State: "serving" } b ? Orders.FirstOrDefault(o => o.Id == b.Order) : null;
    public static Character? Captain(World w) => w.Berth is { } b && w.Char(b.CaptainId) is { Alive: true } c ? c : null;
    public static bool Serving(World w) => w.Berth is { State: not "ashore" } b && b.PersonId == w.ProtagonistId;
    /// <summary>The chance in a hundred of doing an order better than it was asked.</summary>
    public static int Odds(World w, Order o) => Math.Clamp(50 + 12 * ((w.Protagonist?.Skill(o.Skill) ?? 0) - o.Hard + 2 + ((w.Berth?.Crew ?? 0) >= 60 ? 1 : 0)), 10, 95);
    public static int Next(Berth b) => b.Rung == 1 ? ToWatch : b.Rung == 2 ? ToFirst : ToShip;

    public static void Begin(World w, string ship, string captainId)
    {
        if (w.Protagonist is not { } me) return; w.Berth = new Berth { Ship = ship, CaptainId = captainId, PersonId = me.Id, Crew = 40, Noticed = 5 }; w.Char(captainId)?.Flags.Add(CaptainChar);
    }

    public static void BeginYear(World w)
    {
        if (w.Berth is not { } b || b.State == "ashore") return; if (w.Protagonist is not { Alive: true } me || me.Id != b.PersonId) { Ashore(w, b, ""); return; }
        if (w.InAcademy || w.Turn < 1) return;
        if (w.Service.Any(s => s.CommanderId == me.Id) || w.Fleets.Values.Any(f => f.AdmiralId == me.Id)) { w.WorldFlags.Add("berth_done"); w.Log($"{me.Name} left {b.Ship} for a command of {Pronoun.His(me)} own."); Ashore(w, b, "left for a command of your own."); return; }
        Hand(w, b);
        if (b.State == "offered") { if (!w.WorldFlags.Contains(OfferFlag) && w.Turn >= b.RungSince) Deeds.Mark(w, OfferFlag); return; }
        // the captain is hit: once, in the third year or after, when there is a watch of one's own to be standing
        if (b.Rung >= 2 && !b.Had.Contains("chair") && w.Turn - b.Since >= 4 && Deeds.Roll(w, "chair") % 3 == 0) { b.Had.Add("chair"); b.Order = "chair"; b.Did = ""; Deeds.LowerAll(w, "stirs_berth"); Deeds.Mark(w, ChairFlag); return; }
        var next = Orders.Where(o => o.From <= b.Rung && !b.Had.Contains(o.Id)).OrderByDescending(o => o.From == b.Rung && b.Rung > 1).ThenBy(o => Deeds.Hash(Deeds.Salt(w) + "order" + o.Id)).FirstOrDefault(); if (next == null) { string was = b.Had.LastOrDefault(x => x != "chair") ?? ""; b.Had.RemoveAll(x => x != "chair"); next = Orders.Where(o => o.From <= b.Rung && o.Id != was).OrderBy(o => Deeds.Roll(w, "order" + o.Id)).First(); }
        b.Had.Add(next.Id); b.Order = next.Id; b.Did = ""; Deeds.LowerAll(w, "stirs_berth:"); Deeds.Mark(w, OrderFlag + next.Id);
    }
    /// <summary>A ship always has a captain: when one dies or goes, another is piped aboard.</summary>
    private static Character Hand(World w, Berth b)
    {
        if (Captain(w) is { } c) { c.Flags.Add(CaptainChar); return c; } int n = w.Counter("berth_captains") + 1; w.WorldCounters["berth_captains"] = n; uint r = Deeds.Hash(Deeds.Salt(w) + "captain" + n);
        c = Deeds.Make(w, "ships_captain_" + n, CaptainChar, 40, "military", 4, new() { ["tactics"] = 3, ["discipline"] = 5, ["leadership"] = 3 }, r % 2 == 0 ? new[] { "Honorable", "Calm" } : new[] { "Proud", "Wrathful" }); b.CaptainId = c.Id;
        if (b.Record.Count > 0) { b.Record.Add($"Year {w.Turn}: {c.Name} took command of {b.Ship}."); w.Tell("info", $"{c.Name} has taken command of {b.Ship}", "character:life", c.Id); } return c;
    }

    public static void EndYear(World w)
    {
        if (w.Berth is not { } b || b.State == "ashore" || w.InAcademy) return; if (w.Protagonist is not { Alive: true } me || me.Id != b.PersonId || Deeds.Mine(w) is not { } house) { Ashore(w, b, ""); return; } var cap = Hand(w, b);
        int pay = 1 + b.Rung; house.Treasury.Credits += pay; TurnStages.Note(w, house, $"Your pay aboard {b.Ship}", pay);
        if (b.State == "serving" && b.Order.Length > 0 && b.Did.Length == 0) { if (b.Order == "chair") Chair(w, b, me, cap, false); else if (Now(w) is { } o) Obey(w, b, me, cap, o); }
        if (b.State != "serving") return; int quiet = (Regard(w, cap, me) >= 30 ? 2 : Regard(w, cap, me) <= -30 ? -2 : 0) + (b.Crew >= 70 ? 3 : b.Crew < 20 ? -2 : 0); Notice(b, quiet); if (b.Crew > 45) b.Crew--; b.Order = "";
        if (b.Noticed >= Next(b) && w.Turn - b.RungSince >= 2)
        {
            if (b.Rung >= 3) { b.State = "offered"; b.RungSince = w.Turn; Deeds.LowerAll(w, "stirs_berth"); Deeds.Mark(w, OfferFlag); w.Tell("good", "There is a ship with nobody to command it, and your name is on the paper", "character:life"); return; }
            b.Rung++; b.RungSince = w.Turn; if (me.CareerRank < b.Rung) me.CareerRank = b.Rung; string what = Counted.Lower(RungNames[b.Rung]); b.Record.Add($"Year {w.Turn}: made {what}."); LifeSystem.Note(w, me, "rank", $"Made {what} of {b.Ship}.");
            w.Log($"{me.Name} was made {what} of {b.Ship}."); Deeds.LowerAll(w, "stirs_berth"); Deeds.Mark(w, RungFlag + b.Rung);
        }
    }
    private static int Regard(World w, Character from, Character to) => w.GetRelationship(from.Id, to.Id)?.Disposition ?? 0;
    private static void Notice(Berth b, int by) => b.Noticed = Math.Clamp(b.Noticed + by, 0, 100);
    private static void Like(Berth b, int by) => b.Crew = Math.Clamp(b.Crew + by, 0, 100);
    private static void Ashore(World w, Berth b, string line) { b.State = "ashore"; Captain(w)?.Flags.Remove(CaptainChar); Deeds.LowerAll(w, "stirs_berth"); if (line.Length > 0) b.Record.Add($"Year {w.Turn}: {line}"); }

    private static void Obey(World w, Berth b, Character me, Character cap, Order o)
    {
        b.Did = "obey"; Notice(b, ObeyNoticed); Like(b, o.CrewIfObeyed); RegardBook.Move(w, cap.Id, me.Id, 5, RegardBook.Office, "Did as they were told"); b.Record.Add($"Year {w.Turn}: told to {o.Says}, and did."); w.Log($"{me.Name} was told to {o.Says}, and did as {Pronoun.He(me)} was told."); Deeds.LowerAll(w, "stirs_berth");
    }
    private static void Chair(World w, Berth b, Character me, Character cap, bool took)
    {
        b.Did = took ? "take_chair" : "send_below"; Deeds.LowerAll(w, "stirs_berth");
        if (!took) { Notice(b, -4); b.Record.Add($"Year {w.Turn}: {cap.Name} was hit, and you sent below for somebody else."); w.Log($"{cap.Name} was hit on the bridge of {b.Ship}. {me.Name} sent below for somebody to take the chair, and it was a long nine minutes."); return; }
        bool well = Deeds.Roll(w, "chair_went") % 100 < ChairOdds(w); LifeSystem.Wound(w, cap, "on the bridge");
        if (well) { Notice(b, 25); Like(b, 20); RegardBook.Move(w, cap.Id, me.Id, 20, RegardBook.Office, "Brought my ship home"); b.Record.Add($"Year {w.Turn}: {cap.Name} was hit. You took the chair, and brought {b.Ship} home."); LifeSystem.Note(w, me, "battle", $"Took the chair of {b.Ship}, and brought the ship home."); w.Log($"{cap.Name} was hit on the bridge of {b.Ship}. {me.Name} took the chair, and brought the ship home."); w.Tell("good", $"You brought {b.Ship} home, and it is being talked about", "character:life"); return; }
        Notice(b, 8); Like(b, 5); LifeSystem.Wound(w, me, "on the bridge"); b.Record.Add($"Year {w.Turn}: {cap.Name} was hit. You took the chair, and were hit in it."); w.Log($"{cap.Name} was hit on the bridge of {b.Ship}. {me.Name} took the chair, and was hit in it, and the ship was towed home."); w.Tell("warn", $"You took the chair of {b.Ship}, and were hurt in it. The ship was towed home", "character:life");
    }
    public static int ChairOdds(World w) => Math.Clamp(35 + 7 * (w.Protagonist?.Skill("tactics") ?? 0) + ((w.Berth?.Crew ?? 0) >= 60 ? 15 : 0), 10, 95);

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Berth is not { } b || !Serving(w) || w.Protagonist is not { } me || Captain(w) is not { } cap) return null; var o = Now(w); string said = b.Did.Length > 0 ? "this year's order has been answered" : "", capn = Deeds.First(cap);
        string? spare = w.Counter("berth_spare") == w.Turn && w.Turn > 0 ? "there are only so many hours off watch, and this year's are spent" : null; void Spent() => w.WorldCounters["berth_spare"] = w.Turn;
        switch (act)
        {
            case "obey": return o == null ? null : new Doing { Label = "Do as you are told", Icon = "scroll-quill", No = said.Length > 0 ? said : null, Words = $"you are noticed a little (+{ObeyNoticed}), {capn} thinks 5 the better of you" + (o.CrewIfObeyed != 0 ? $", and the crew {Math.Abs(o.CrewIfObeyed)} the {(o.CrewIfObeyed > 0 ? "better" : "worse")}" : ""), Chip = $"+{ObeyNoticed} noticed", Said = "do as you are told", Act = () => Obey(w, b, me, cap, o) };
            case "better":
                if (o == null) return null; int odds = Odds(w, o);
                return new Doing { Label = "Do it better", Icon = "laurels", No = said.Length > 0 ? said : null, Words = $"{odds} in 100, by your {o.Skill}, that it comes off and you are noticed (+{BetterNoticed}); if it does not, you are noticed for that ({Counted.Signed(WorseNoticed)})", Chip = $"{odds} in 100", Said = "do it better than you were told",
                    Act = () =>
                    {
                        b.Did = "better"; Deeds.LowerAll(w, "stirs_berth"); bool well = Deeds.Roll(w, "better" + o.Id) % 100 < odds;
                        if (well) { Notice(b, BetterNoticed); Like(b, 6); RegardBook.Move(w, cap.Id, me.Id, cap.NatureTraits.Any(t => t is "Proud" or "Arrogant") ? -5 : 8, RegardBook.Office, "Did more than they were told"); me.Skills[o.Skill] = Math.Min(10, me.Skill(o.Skill) + (me.Skill(o.Skill) < 6 ? 1 : 0)); b.Record.Add($"Year {w.Turn}: told to {o.Says}. Did it better, and it was noticed."); w.Log($"{me.Name} was told to {o.Says}, and found a better way of doing it."); w.Tell("good", "It came off, and somebody wrote your name down", "character:life"); }
                        else { Notice(b, WorseNoticed); RegardBook.Move(w, cap.Id, me.Id, -8, RegardBook.Office, "Knew better, and did not"); b.Record.Add($"Year {w.Turn}: told to {o.Says}. Knew better, and did not."); w.Log($"{me.Name} was told to {o.Says}, thought of a better way, and was wrong."); w.Tell("warn", "It did not come off, and somebody wrote your name down", "character:life"); }
                    } };
            case "refuse": return o == null ? null : new Doing { Label = "Refuse", Icon = "padlock", Good = false, No = said.Length > 0 ? said : null, Words = $"{capn} thinks 15 the worse of you, you are noticed for it ({Counted.Signed(RefuseNoticed)})" + (o.CrewIfRefused != 0 ? $", and the crew thinks {Math.Abs(o.CrewIfRefused)} the {(o.CrewIfRefused > 0 ? "better" : "worse")} of you" : ""), Chip = o.CrewIfRefused > 0 ? $"Crew +{o.CrewIfRefused}" : $"{Counted.Signed(RefuseNoticed)} noticed", Said = "refuse the order",
                Act = () => { b.Did = "refuse"; Deeds.LowerAll(w, "stirs_berth"); Notice(b, RefuseNoticed); Like(b, o.CrewIfRefused); RegardBook.Move(w, cap.Id, me.Id, -15, RegardBook.Office, "Refused an order"); b.Record.Add($"Year {w.Turn}: told to {o.Says}, and would not."); w.Log($"{me.Name} was told to {o.Says}, and would not."); } };
            case "crew": return b.State != "serving" ? null : new Doing { Label = "Eat with the crew", Icon = "three-friends", No = spare, Words = "the crew thinks 12 the better of you", Chip = "Crew +12", Said = "eat with the crew", Act = () => { Like(b, 12); Spent(); w.Log($"{me.Name} ate below with the crew of {b.Ship} for a year, and learned all their names."); } };
            case "captain": return b.State != "serving" ? null : new Doing { Label = "Dine with the captain", Icon = "office-chair", No = spare, Words = $"{capn} thinks 12 the better of you", Chip = $"{capn} +12", Said = "dine with the captain", Act = () => { RegardBook.Move(w, cap.Id, me.Id, 12, RegardBook.Office, "Listened to the story about the comet"); Spent(); w.Log($"{me.Name} dined with {cap.Name} every week for a year, and heard the story about the comet eleven times."); } };
            case "study":
                string sk = me.Skill("tactics") <= me.Skill("leadership") ? "tactics" : "leadership"; return b.State != "serving" ? null : new Doing { Label = "Read, off watch", Icon = "open-book", No = spare ?? (me.Skill(sk) >= 7 ? "there is nothing left in the ship's library" : null), Words = $"your {sk} rises by a step", Chip = $"+1 {sk}", Said = "read off watch", Act = () => { me.Skills[sk] = me.Skill(sk) + 1; Spent(); w.Log($"{me.Name} read the whole of the ship's library, which was nineteen books and a pump manual."); } };
            case "transfer": return b.State != "serving" ? null : new Doing { Label = "Ask for another ship", Icon = "ship", Influence = 1, No = w.Turn - b.Since < 3 && b.Since > 0 ? "you have not been aboard three years" : w.Turn < 3 ? "you have not been aboard three years" : null, Words = "another captain and another crew, who know nothing about you, good or bad", Chip = "A new captain", Said = "ask for another ship",
                Act = () => { cap.Flags.Remove(CaptainChar); string was = b.Ship; b.Ship = Ships[Deeds.Roll(w, "ship") % (uint)Ships.Length] is var s && s == was ? Ships[(Array.IndexOf(Ships, s) + 1) % Ships.Length] : s; b.CaptainId = ""; b.Crew = 40; b.Since = w.Turn; b.Record.Add($"Year {w.Turn}: left {was} for {b.Ship}."); Hand(w, b); w.Log($"{me.Name} left {was} with one bag, and went aboard {b.Ship}."); } };
            case "accept": return b.State != "offered" ? null : new Doing { Label = "Take the ship", Icon = "flying-flag", Words = $"{Counted.Hulls(Hulls)} under your own flag, and you go aboard as their captain", Chip = $"{Counted.Hulls(Hulls)} of your own", Said = "take the ship", Act = () => Own(w, b, me) };
            case "wait": return b.State != "offered" ? null : new Doing { Label = "Not yet", Icon = "hourglass", Words = $"it is offered again in {Counted.Of(OfferWaits, "year")}", Chip = "Asked again", Said = "stay where you are", Act = () => { b.RungSince = w.Turn + OfferWaits; Deeds.LowerAll(w, "stirs_berth"); w.Log($"{me.Name} was offered a ship, and asked for a little longer in {b.Ship}."); } };
            case "take_chair": return b.Order != "chair" ? null : new Doing { Label = "Take the chair", Icon = "throne-king", No = said.Length > 0 ? said : null, Words = $"{ChairOdds(w)} in 100 that you bring the ship home, and everybody hears of it; if not, you are hurt", Chip = $"{ChairOdds(w)} in 100", Said = "take the chair", Act = () => Chair(w, b, me, cap, true) };
            case "send_below": return b.Order != "chair" ? null : new Doing { Label = "Send below for somebody", Icon = "hourglass", Good = false, No = said.Length > 0 ? said : null, Words = "somebody older takes it, and you are noticed for that", Chip = "−4 noticed", Said = "send below", Act = () => Chair(w, b, me, cap, false) };
        }
        return null;
    }
    public static readonly string[] Ships = { "the Constant Rain", "the Second Best Bed", "the Plain Speaker", "the Long Division", "the Honest Mistake" };
    private static void Own(World w, Berth b, Character me)
    {
        string at = w.HoldingsOf(me.HouseId).Select(h => h.SystemId).FirstOrDefault(s => s.Length > 0) ?? w.Galaxy?.Capital ?? ""; if (at.Length == 0 && w.Galaxy is { } g) at = g.Systems.Keys.OrderBy(k => k, StringComparer.Ordinal).First(); int n = 1; while (w.Fleets.ContainsKey($"fleet_{me.HouseId}_own{n}")) n++;
        if (at.Length > 0) { var f = new Fleet { Id = $"fleet_{me.HouseId}_own{n}", Name = "The First Command", OwnerId = me.HouseId, SystemId = at, AdmiralId = me.Id, Readiness = 90, Veterancy = 1, Ships = new Dictionary<string, int> { ["frigate"] = Hulls } }; f.Strength = Hulls; w.Fleets[f.Id] = f; }
        if (me.CareerRank < 4) me.CareerRank = 4; w.WorldFlags.Add("berth_done"); LifeSystem.Note(w, me, "command", $"Left {b.Ship}, and was given a ship."); w.Log($"{me.Name} went down the side of {b.Ship} for the last time, and up the side of a ship of {Pronoun.His(me)} own. The crew of the first stood along the rail to see it."); w.Tell("good", "You have a ship of your own", "military:deck");
        if (Deeds.Mine(w) is { } h) LegitimacyBook.Move(w, h, 5, LegitimacyBook.War, "Given a ship of your own"); Ashore(w, b, "given a ship of your own.");
    }
    public static string? Fact(World w, string key) => w.Berth is not { } b ? "" : key switch { "berth_ship" => b.Ship, "berth_rung" => Counted.Lower(RungNames[b.Rung]), "berth_captain" => Captain(w)?.Name ?? "the captain", "berth_crew" => b.Crew >= 70 ? "would follow you into a furnace" : b.Crew >= 45 ? "have no complaints about you" : b.Crew >= 20 ? "are waiting to see about you" : "do not look at you", _ => "" };
}
