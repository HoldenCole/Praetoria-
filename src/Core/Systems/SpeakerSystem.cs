using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Member worlds with a voice (docs/SPEAKER.md). The Reach has peoples in it who were not always of it. In time those of one region put their names together and send somebody to the capital to speak for them all, who
/// asks for things: a seat, a road, judges of their own, lighter dues. Whoever leads the Reach may give them. Anybody else may speak for them in the Senate, or promise to, or tell them no. What they are given they
/// remember, and the house that gave it; told no often enough, they shut their doors. RNG-free.
/// </summary>
public static class SpeakerSystem
{
    public const string SpeakerChar = "stir_speaker";
    public static readonly string[] Acts = { "grant", "speak", "promise", "refuse", "dine" }, Facts = { "speaker_worlds", "speaker_region", "speaker_ask", "speaker_got", "speaker_count", "speaker_due" };
    public static readonly string[] Asks = { "road", "judges", "seat", "dues" };
    /// <summary>The year the first may come; how often they ask; how long a promise may wait; how many times they are told no before they shut their doors; what each thing costs the one who gives it.</summary>
    public const int First = 6, Every = 4, Promise = 3, Patience = 3, RoadCost = 10, DuesCost = 6, SeatRegard = 55;

    public static string AskSays(string ask) => ask switch { "road" => "a road of their own to the capital", "judges" => "judges of their own, who speak as they do", "seat" => "a seat in the Senate, with a name on it", "dues" => "ten years of lighter dues", _ => "" };
    private static string GotSays(string ask) => ask switch { "road" => "a road", "judges" => "judges of their own", "seat" => "a seat in the Senate", "dues" => "lighter dues", _ => "" };
    public static Character? Person(World w) => w.Speaker is { } s && w.Char(s.PersonId) is { Alive: true } c ? c : null;
    public static List<Holding> Worlds(World w, Speaker s) => w.Holdings.Values.Where(h => h.IsPlanet && w.OfTheReach(h.OwnerId) && w.Galaxy?.System(h.SystemId)?.RegionId == s.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    public static string RegionName(World w, Speaker s) => Counted.Mid(w.Galaxy?.Region(s.RegionId)?.Name ?? "");
    /// <summary>What their seat adds to a house's weight in the Senate.</summary>
    public static int Seat(World w, string houseId) => w.Speaker is { Shut: false } s && s.SeatWith == houseId && s.Got.Contains("seat") ? 1 : 0;
    /// <summary>The chance in a hundred that a house which speaks for them carries it.</summary>
    public static int Chance(World w, House house, Speaker s) => Math.Clamp(25 + house.Legitimacy / 3 + (Deeds.Of(w)?.Senate.Weight(w, house.Id) ?? 1) * 3 + (s.Ask == "dues" ? -10 : s.Ask == "seat" ? -5 : 5), 10, 90);

    public static void Tick(World w)
    {
        if (w.Galaxy is not { } g || Deeds.Mine(w) is not { } mine) return;
        if (w.Speaker == null)
        {
            if (w.Turn < First || Deeds.Roll(w, "speaker") % 3 != 0) return;
            // the region of another people that holds least by the capital
            var at = g.ReachRegions.Where(r => r.Culture != "reach" && r.Ring != Ring.Core).Select(r => (r, s: new Speaker { RegionId = r.Id })).Where(x => Worlds(w, x.s).Count >= 2).OrderBy(x => RegionSystem.StateOf(w, x.r.Id).Allegiance).ThenBy(x => x.r.Id, StringComparer.Ordinal).FirstOrDefault().s;
            if (at == null) return; at.Since = w.Turn; w.Speaker = at; Send(w, at); Next(w, at); Deeds.Mark(w, "stirs_speaker_comes");
            w.Log($"{Counted.Cap(Deeds.List(Worlds(w, at).Take(4).Select(h => h.Name)))} put their names to one letter, and sent {Person(w)!.Name} to the capital with it, to speak for all of {RegionName(w, at)}."); w.Tell("note", $"{RegionName(w, at)} has sent somebody to speak for it", "senate:chamber"); return;
        }
        var sp = w.Speaker;
        if (Worlds(w, sp).Count == 0)   // the region has gone out of the Reach, or been taken from it: there is nobody left to speak for
        {
            w.Log($"{Person(w)?.Name ?? "Whoever spoke for it"} was called home to {RegionName(w, sp)}, which had no world left in the Reach to be spoken for. {Counted.Cap(RegionName(w, sp))}'s seat was carried out of the chamber the same day."); w.Tell("note", $"Nobody speaks for {RegionName(w, sp)} any longer: it has no world left in the Reach", "senate:chamber");
            foreach (var x in w.Characters.Values) x.Flags.Remove(SpeakerChar); Deeds.LowerAll(w, "stirs_speaker"); w.Speaker = null; return;
        }
        if (sp.SeatWith.Length > 0 && (w.House(sp.SeatWith) == null || !PolitySystem.InReach(w, sp.SeatWith))) sp.SeatWith = Deeds.Chair(w)?.Id ?? "";
        if (Person(w) == null) { Send(w, sp); w.Log($"{Counted.Cap(RegionName(w, sp))} sent {Person(w)!.Name} to speak for it, in place of the last."); }
        if (sp.Promised > 0 && w.Turn > sp.Promised)
        {
            sp.Promised = 0; sp.Regard = Math.Max(0, sp.Regard - 25); LegitimacyBook.Move(w, mine, -3, LegitimacyBook.Land, $"A promise to {RegionName(w, sp)}, not kept"); w.Log($"{Person(w)!.Name} stood up in the public gallery and read out a promise of {mine.Name}'s, with the date."); Deeds.LowerAll(w, "stirs_speaker"); Deeds.Mark(w, "stirs_speaker_broken"); return;
        }
        if (sp.Shut) foreach (var h in Worlds(w, sp)) { h.Unrest = Math.Min(100, h.Unrest + 3); RegionSystem.StateOf(w, sp.RegionId).Lawlessness = Math.Min(100, RegionSystem.StateOf(w, sp.RegionId).Lawlessness + 1); }
        if (sp.Ask.Length > 0)
        {
            if (sp.Promised > 0 || w.Turn - sp.AskedIn < 2) return;
            // nobody has answered: the one who leads the Reach does, by its own lights, and says no as often as yes
            if (Deeds.Chair(w) is { } chair && chair.Id != mine.Id) { if (Deeds.Roll(w, "chair_answers") % 2 == 0) Give(w, sp, chair, false); else No(w, sp, null); } else No(w, sp, Deeds.InTheChair(w) ? mine : null);
        }
        else if (w.Turn - sp.AskedIn >= Every && Asks.Any(a => !sp.Got.Contains(a))) { Next(w, sp); Deeds.Mark(w, "stirs_speaker_asks:" + sp.Ask); }
    }
    private static void Send(World w, Speaker s)
    {
        int n = w.Counter("speakers") + 1; w.WorldCounters["speakers"] = n; foreach (var x in w.Characters.Values) x.Flags.Remove(SpeakerChar);
        s.PersonId = Deeds.Make(w, "speaker_" + n, SpeakerChar, 44, "law", 3, new() { ["oratory"] = 6, ["diplomacy"] = 4 }, new[] { "Just", "Proud" }).Id;
    }
    private static void Next(World w, Speaker s) { var left = Asks.Where(a => !s.Got.Contains(a)).ToArray(); if (left.Length == 0) return; s.Ask = left[Deeds.Roll(w, "ask") % (uint)left.Length]; s.AskedIn = w.Turn; Deeds.LowerAll(w, "stirs_speaker"); }

    private static void Give(World w, Speaker s, House by, bool forMine)
    {
        string ask = s.Ask; var worlds = Worlds(w, s); var region = RegionSystem.StateOf(w, s.RegionId); s.Got.Add(ask); s.Ask = ""; s.AskedIn = w.Turn; s.Promised = 0; s.Refused = 0; bool opened = s.Shut; s.Shut = false;
        region.Allegiance = Math.Min(100, region.Allegiance + 10);
        switch (ask)
        {
            case "road": foreach (var h in worlds) h.Prosperity = Math.Min(100, h.Prosperity + 8); break;
            case "judges": foreach (var h in worlds) h.Unrest = Math.Max(0, h.Unrest - 12); region.Lawlessness = Math.Max(0, region.Lawlessness - 12); break;
            case "seat": s.SeatWith = by.Id; break;
            case "dues": foreach (var h in worlds) { h.Prosperity = Math.Min(100, h.Prosperity + 5); h.Unrest = Math.Max(0, h.Unrest - 6); } break;
        }
        bool mine = by.Id == w.Protagonist?.HouseId; if (mine) { s.Regard = Math.Min(100, s.Regard + 25); LegitimacyBook.Move(w, by, 3, LegitimacyBook.Land, $"Won {GotSays(ask)} for {RegionName(w, s)}"); RegardBook.Move(w, s.PersonId, w.ProtagonistId, 20, RegardBook.Office, $"Won {GotSays(ask)} for their people"); }
        w.Log($"{Counted.Cap(RegionName(w, s))} was given {GotSays(ask)}. {(mine && forMine ? $"It was {by.Name} that spoke for it." : $"It was {by.Name} that gave it.")}{(opened ? " The doors there were opened again the same week." : "")}"); w.Tell("good", $"{Counted.Cap(RegionName(w, s))} has {GotSays(ask)}", "senate:chamber"); Deeds.LowerAll(w, "stirs_speaker"); if (mine) Deeds.Mark(w, "stirs_speaker_given");
    }
    private static void No(World w, Speaker s, House? by)
    {
        if (by != null && by.Id == w.Protagonist?.HouseId && s.Promised > 0) { s.Regard = Math.Max(0, s.Regard - 13); LegitimacyBook.Move(w, by, -3, LegitimacyBook.Land, $"Took back a promise to {RegionName(w, s)}"); }   // no cheaper than letting it lapse
        string ask = s.Ask; s.Ask = ""; s.AskedIn = w.Turn; s.Promised = 0; s.Refused++; var region = RegionSystem.StateOf(w, s.RegionId); region.Allegiance = Math.Max(0, region.Allegiance - 6); if (by != null && by.Id == w.Protagonist?.HouseId) s.Regard = Math.Max(0, s.Regard - 12);
        w.Log($"{Counted.Cap(RegionName(w, s))} asked for {GotSays(ask)}, and was told {(by == null ? "that it would be looked into" : "no")}."); Deeds.LowerAll(w, "stirs_speaker");
        if (s.Refused < Patience || s.Shut) return;
        s.Shut = true; w.Log($"Every office of the Reach's in {RegionName(w, s)} had its door shut on the same morning, from the outside. There was no fighting. Somebody had oiled the hinges."); w.Tell("bad", $"{Counted.Cap(RegionName(w, s))} has shut its doors to the Reach", "senate:chamber"); Deeds.Mark(w, "stirs_speaker_shut");
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Speaker is not { } s || Person(w) is not { } c || Deeds.Mine(w) is not { } house) return null; string ask = AskSays(s.Ask), where = RegionName(w, s); bool chair = Deeds.InTheChair(w), asks = s.Ask.Length > 0;
        if (act != "dine" && !asks && !s.Shut) return null; string? none = asks ? null : "they are not asking for anything now";
        switch (act)
        {
            case "grant":
                if (!chair) return null; int cost = s.Ask == "road" ? RoadCost : s.Ask == "dues" ? DuesCost : 0;
                return new Doing { Label = "Give it to them", Icon = "wax-seal", Influence = 2, Credits = cost, Words = $"{where} has {ask}; 3 legitimacy, 10 allegiance there, and they think the better of you by 25", Chip = "It is theirs", Said = $"give {where} what it asks", No = none, Act = () => Give(w, s, house, false) };
            case "speak":
                if (chair) return null; int chance = asks ? Chance(w, house, s) : 0;
                return new Doing { Label = "Speak for them in the Senate", Icon = "public-speaker", Influence = 2, Words = $"{chance} in 100 that they get {ask}; 3 legitimacy if they do, and they think the better of you either way", Chip = $"{chance} in 100", Said = $"speak for {where}",
                    No = none ?? (w.Counter("speaker_spoke") == w.Turn && w.Turn > 0 ? "you have spoken for them this year" : null), Act = () => { w.WorldCounters["speaker_spoke"] = w.Turn; if (Deeds.Roll(w, "speak" + s.Ask) % 100 < chance) Give(w, s, house, true); else { s.Regard = Math.Min(100, s.Regard + 8); s.AskedIn = w.Turn; Deeds.LowerAll(w, "stirs_speaker"); w.Log($"{house.Name} spoke for {where} in the Senate, and the Senate listened, and then had lunch."); } } };
            case "promise": return new Doing { Label = "Promise it, and mean it", Icon = "tied-scroll", Words = $"they think the better of you by 10; if they have not got it by the end of year {w.Turn + Promise}, 3 legitimacy and 25 of that is lost", Chip = $"By year {w.Turn + Promise}", Said = $"promise {where} what it asks",
                    No = none ?? (s.Promised > 0 ? $"you have promised it already, by year {s.Promised}" : null), Act = () => { s.Promised = w.Turn + Promise; s.Regard = Math.Min(100, s.Regard + 10); Deeds.LowerAll(w, "stirs_speaker"); w.Log($"{house.Name} promised {where} {ask}. {c.Name} wrote down the date."); } };
            case "refuse": return new Doing { Label = "Tell them no", Icon = "padlock", Good = false, Words = $"6 allegiance lost in {where}, and they think the less of you by {(s.Promised > 0 ? "25, and 3 legitimacy with it, because you promised" : "12")}{(s.Refused + 1 >= Patience && !s.Shut ? "; they have been told so twice, and will shut their doors" : "")}", Chip = "−6 allegiance", Said = $"tell {where} no", No = none, Act = () => No(w, s, house) };
            case "dine": return new Doing { Label = $"Have {Deeds.First(c)} to dinner", Icon = "wooden-chair", Influence = 1, Words = "they think the better of you by 6", Chip = "+6 regard", Said = $"have {Deeds.First(c)} to dinner", No = w.Counter("speaker_dined") is > 0 and var d && w.Turn - d < 2 ? "you have dined together very lately" : null,
                    Act = () => { w.WorldCounters["speaker_dined"] = w.Turn; s.Regard = Math.Min(100, s.Regard + 6); RegardBook.Move(w, c.Id, w.ProtagonistId, 5, RegardBook.Visit); w.Log($"{c.Name} dined with {house.Name}, and ate everything, and talked about home."); } };
        }
        return null;
    }
    public static string? Fact(World w, string key) => w.Speaker is not { } s ? "" : key switch
    {
        "speaker_worlds" => Deeds.List(Worlds(w, s).Take(3).Select(h => h.Name)), "speaker_region" => RegionName(w, s), "speaker_ask" => AskSays(s.Ask.Length > 0 ? s.Ask : s.Got.LastOrDefault() ?? ""), "speaker_got" => s.Got.Count == 0 ? "nothing yet" : GotSays(s.Got[^1]),
        "speaker_count" => Counted.Word(Math.Max(2, Worlds(w, s).Count)), "speaker_due" => "the promise you made", _ => ""
    };
}
