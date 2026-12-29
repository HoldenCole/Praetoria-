using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Law factions (docs/STIRRINGS.md, "Houses that band together"): houses that want the same Act sign for it under one name, and give whoever leads the Reach until the year's end. The demand is granted, and goes before
/// the Senate with the chair's leave; or paid off; or thinned, a signature at a time; or refused, and they walk out and leave their seats empty. Any house may be asked to sign, and the head may gather signatures of
/// their own. RNG-free: the other houses sign by how they lean on the Act (<see cref="SenateSystem.ActLean"/>).
/// </summary>
public static class BandSystem
{
    public const string LeaderChar = "stir_band", AsksFlag = "stirs_band_asks", DemandFlag = "stirs_band_demand", OutFlag = "stirs_band_out", BackFlag = "stirs_band_back", LastKey = "band_last", SnubKey = "band_refused:", CountKey = "bands";
    public static readonly string[] Acts = { "sign", "refuse", "sell", "grant", "payoff", "buy", "let", "found", "withdraw", "back" };
    public static readonly string[] Facts = { "band_act", "band_now", "band_houses", "band_seats", "band_chair", "band_count" };
    public const int First = 7, Every = 6, OutYears = 3, MostHouses = 6, Lean = 3, PayEach = 3, BuyCredits = 4, SellCredits = 4, OutLegitimacy = 3, GrantRegard = 12;

    private static SenateSystem? Senate(World w) => Deeds.Of(w)?.Senate;
    public static LawDef? Law(World w, Banding b) => SenateActs.Of(w).Law(b.LawId);
    public static LawOptionDef? Option(World w, Banding b) => Law(w, b)?.Option(b.OptionId);
    /// <summary>The Act as a sentence names it: "the corn law: free corn".</summary>
    /// <summary>The house that was asked, or whoever leads the Reach now if it is gone from it.</summary>
    public static House? Asked(World w) => w.Banding is { AskedId.Length: > 0 } b && PolitySystem.InReach(w, b.AskedId) ? w.House(b.AskedId) : Deeds.Chair(w);
    private static bool Ours(World w) => Asked(w)?.Id is { } a && a == w.Protagonist?.HouseId;
    public static string ActOf(World w, string lawId, string optionId) => SenateActs.Of(w).Law(lawId) is { } l ? $"{Counted.Mid(l.Name)}: {Counted.Lower(l.Option(optionId)?.Name ?? optionId)}" : "the Act";
    public static string ActOf(World w, Banding b) => ActOf(w, b.LawId, b.OptionId);
    /// <summary>Its seats have been left empty: the house's weight is not counted, and it moves nothing.</summary>
    public static bool Out(World w, string houseId) => w.Banding is { Stage: "out" } b && b.Members.Contains(houseId);
    /// <summary>What a house that signed for an Act makes of the motion for it.</summary>
    public static int LeanOn(World w, Motion m, string houseId) => w.Banding is { } b && b.LawId.Length > 0 && m.LawId == b.LawId && b.Members.Contains(houseId) ? m.LawOption == b.OptionId ? Lean : -Lean : 0;
    public static int Seats(World w, Banding b) => b.Stage == "out" ? b.SeatsLeft : Senate(w) is { } s ? b.Members.Sum(id => s.Weight(w, id)) : 0;
    /// <summary>A name comes off the sheet; if they had walked out, that house's seats are filled again.</summary>
    private static void Strike(World w, Banding b, House h) { b.Members.Remove(h.Id); if (b.Stage == "out") b.SeatsLeft = Math.Max(0, b.SeatsLeft - (Senate(w)?.Weight(w, h.Id) ?? 0)); }
    public static int Share(World w, Banding b) { if (Senate(w) is not { } s) return 0; int all = Deeds.Reach(w).Sum(h => s.Weight(w, h.Id)); return all == 0 ? 0 : Seats(w, b) * 100 / all; }

    /// <summary>The houses that would sign for an Act under a leader: those who want it, and those who like the leader and do not mind it.</summary>
    public static List<House> Signers(World w, string lawId, string optionId, House leader)
    {
        if (Senate(w) is not { } s) return new(); var lead = Economy.HeadOf(w, leader); var probe = new Motion { Id = "probe", Kind = "act", LawId = lawId, LawOption = optionId, ProposerHouseId = leader.Id }; var chair = Deeds.Chair(w);
        return Deeds.Reach(w).Where(h => h.Id != leader.Id && h.Id != chair?.Id && h.Id != w.Protagonist?.HouseId && s.HasVoice(w, h.Id) && !w.AtWar(h.Id, leader.Id))
            .Select(h => (h, lean: s.ActLean(w, h, probe), like: Opinion.OfHouse(w, h, leader))).Where(x => x.lean >= 1 && x.like > -40 || x.lean >= 0 && x.like >= 25)
            .OrderByDescending(x => x.lean).ThenByDescending(x => x.like).ThenBy(x => x.h.Id, StringComparer.Ordinal).Take(MostHouses - 1).Select(x => x.h).ToList();
    }
    /// <summary>The Acts there are signatures to be had for, if the head asked: the law, the option, and who would sign.</summary>
    public static List<(LawDef Law, LawOptionDef Option, List<House> Signers)> Open(World w, House leader)
    {
        var cat = SenateActs.Of(w); var list = new List<(LawDef, LawOptionDef, List<House>)>(); if (Senate(w) == null) return list;
        foreach (var l in cat.Laws.Where(l => l.Scope == "senate").OrderBy(l => l.Id, StringComparer.Ordinal))
        {
            if (PolicySystem.OnCooldown(w, PolicySystem.SenateHolder, l.Id) || w.Motions.Any(m => m.Open && m.LawId == l.Id) || SenateActs.Dormant(w, l.Id) != null) continue; var cur = PolicySystem.ReachOption(w, cat, l) ?? l.DefaultOption;
            foreach (var o in l.Options.Where(o => o.Id != cur.Id)) { var who = Signers(w, l.Id, o.Id, leader); if (who.Count > 0) list.Add((l, o, who)); }
        }
        return list.OrderByDescending(x => x.Item3.Count).ThenBy(x => x.Item1.Id, StringComparer.Ordinal).ThenBy(x => x.Item2.Id, StringComparer.Ordinal).ToList();
    }

    public static void Tick(World w)
    {
        if (Senate(w) is not { } s) return;
        if (w.Banding is { } b) { Go(w, s, b); return; }
        if (w.Turn < First || w.Counter(LastKey) > 0 && w.Turn - w.Counter(LastKey) < Every || GreatCrisisSystem.AtWar(w) || w.CivilWar != null) return;
        var want = new Dictionary<string, (string law, string option, List<House> who, int seats)>(StringComparer.Ordinal); var chair = Deeds.Chair(w); if (chair == null) return;
        foreach (var h in Deeds.Reach(w).Where(h => h.Id != chair.Id && h.Id != w.Protagonist?.HouseId && s.HasVoice(w, h.Id)))
            if (s.WantedAct(w, h) is { } a) { string k = a.law.Id + ":" + a.option.Id; if (!want.TryGetValue(k, out var x)) x = (a.law.Id, a.option.Id, new List<House>(), 0); x.who.Add(h); want[k] = (x.law, x.option, x.who, x.seats + s.Weight(w, h.Id)); }
        var best = want.Where(x => w.Counter("band_had:" + x.Key) == 0 || w.Turn - w.Counter("band_had:" + x.Key) > 20).OrderByDescending(x => x.Value.seats).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Value).FirstOrDefault(); if (best.who is not { Count: >= 2 }) return;
        var lead = best.who.OrderByDescending(h => s.Weight(w, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).First(); var others = best.who.Concat(Signers(w, best.law, best.option, lead)).Where(h => h.Id != lead.Id).DistinctBy(h => h.Id).Take(MostHouses - 1).ToList();
        if (others.Count >= 2) Sign(w, lead, others, best.law, best.option);
    }
    public static Banding Sign(World w, House lead, List<House> others, string law, string option)
    {
        var b = w.Banding = new Banding { LeaderId = lead.Id, AskedId = Deeds.Chair(w)?.Id ?? "", Members = others.Select(h => h.Id).Prepend(lead.Id).ToList(), LawId = law, OptionId = option, Since = w.Turn, Due = w.Turn + 1 }; w.WorldCounters[CountKey] = w.Counter(CountKey) + 1; w.WorldCounters[$"band_had:{law}:{option}"] = w.Turn;
        Lead(w, b); var chair = Asked(w); bool mine = lead.Id == w.Protagonist?.HouseId; if (mine) b.Said = "signed";
        w.Log($"{Counted.Cap(Counted.Word(b.Members.Count))} houses signed one sheet for {ActOf(w, b)}: {Deeds.List(b.Members.Select(id => w.House(id)!.Name))}. {chair?.Name ?? "The chair"} had until the end of the year.");
        if (!mine) { Deeds.Mark(w, Ours(w) ? DemandFlag : AsksFlag); w.Tell("warn", $"{lead.Name} and {Counted.Word(others.Count)} other houses have signed together for {ActOf(w, b)}, and {(Ours(w) ? "want your answer" : $"want {chair?.Name}'s answer")} by the end of the year", "laws:reach", lead.Id); }
        return b;
    }
    private static void Lead(World w, Banding b) { foreach (var c in w.Characters.Values) c.Flags.Remove(LeaderChar); if (w.House(b.LeaderId) is { } l) Economy.HeadOf(w, l)?.Flags.Add(LeaderChar); }

    private static void Go(World w, SenateSystem s, Banding b)
    {
        b.Members.RemoveAll(id => w.House(id) is not { } h || !PolitySystem.InReach(w, id) || !w.HoldingsOf(id).Any()); if (b.Members.Count < 2 || Law(w, b) == null || SenateActs.Dormant(w, b.LawId) != null) { Over(w, "It came apart of itself: there were not two houses left who had signed it."); return; }
        if (!b.Members.Contains(b.LeaderId)) b.LeaderId = b.Members.OrderByDescending(id => s.Weight(w, id)).ThenBy(id => id, StringComparer.Ordinal).First(); Lead(w, b); var chair = Asked(w); var mine = w.Protagonist?.HouseId; bool ours = chair?.Id == mine;
        bool law = PolicySystem.ReachOption(w, SenateActs.Of(w), Law(w, b)!)?.Id == b.OptionId;
        switch (b.Stage)
        {
            case "asking":
                if (law) { Over(w, "It was the law already, and they went home pleased."); return; } if (Deeds.Chair(w) is { } now && b.Members.Contains(now.Id)) { b.AskedId = now.Id; Grant(w, b); return; }   // one of themselves leads the Reach now
                if (w.Turn < b.Due) return;
                if (ours) { Walk(w, b); return; }   // the player's word was wanted, and none was given: that is a word
                int lean = chair == null ? 0 : s.ActLean(w, chair, new Motion { Id = "probe", Kind = "act", LawId = b.LawId, LawOption = b.OptionId }), share = Share(w, b);
                if (chair == null || share < 8) { Over(w, "Nobody of any weight had signed it, and nobody answered."); return; }
                if (lean > 0 || share >= 40 || chair.Legitimacy < 30 && share >= 25) Grant(w, b); else if (chair.Treasury.Credits >= 60 && share < 30 && Deeds.Roll(w, "band") % 3 == 0) { PayOff(w, b, chair); } else Walk(w, b); return;
            case "voting":
                if (w.Motions.FirstOrDefault(m => m.Id == b.MotionId) is { Resolved: false }) return;
                if (law) foreach (var id in b.Members) LegitimacyBook.Move(w, w.House(id), 1, LegitimacyBook.Laws, "Signed for an Act, and had it");
                Over(w, law ? $"{ActOf(w, b)} was the law, and the sheet was framed in {w.House(b.LeaderId)?.Name}'s hall." : "It went to the vote and was lost, and there was no more to be said."); return;
            default:   // out
                if (law) { Back(w, b, "They had what they had left for, and they came back for it."); return; } if (w.Turn >= b.Due) { Back(w, b, "They came back in ones and twos, and sat where they had always sat."); return; }
                if (chair != null) LegitimacyBook.Move(w, chair, -OutLegitimacy, LegitimacyBook.Senate, "A Senate with empty benches in it"); return;
        }
    }
    private static void Over(World w, string line) { if (w.Banding is { } b) w.Log($"The houses that had signed for {ActOf(w, b)} signed for nothing more. {line}"); w.Banding = null; w.WorldCounters[LastKey] = w.Turn; foreach (var c in w.Characters.Values) c.Flags.Remove(LeaderChar); Deeds.Lower(w, AsksFlag); Deeds.Lower(w, DemandFlag); Deeds.Lower(w, OutFlag); }
    private static void Move(World w, Banding b, int by, string why) { if (Asked(w) is { } chair && Economy.HeadOf(w, chair) is { } c) foreach (var id in b.Members.Where(id => id != chair.Id)) if (w.House(id) is { } h && Economy.HeadOf(w, h) is { } x) RegardBook.Move(w, x.Id, c.Id, by, RegardBook.Bench, why); }

    public static void Grant(World w, Banding b)
    {
        var s = Senate(w)!; var chair = Asked(w); var m = s.Add(w, b.LeaderId, "act", "", lawId: b.LawId, lawOption: b.OptionId, told: b.LeaderId == w.Protagonist?.HouseId); b.Stage = "voting"; b.MotionId = m.Id; Move(w, b, GrantRegard, "Let the Act go to the vote");
        w.Log($"{chair?.Name} let it go to the vote. {w.House(b.LeaderId)?.Name} moved it with the sheet of names in {Pronoun.His(Economy.HeadOf(w, w.House(b.LeaderId)!)!)} hand."); if (chair?.Id != w.Protagonist?.HouseId) w.Tell("info", $"{chair?.Name} has given way: {ActOf(w, b)} goes before the Senate", "senate:chamber", b.LeaderId);
        Deeds.Lower(w, AsksFlag); Deeds.Lower(w, DemandFlag);
    }
    private static void PayOff(World w, Banding b, House chair)
    {
        int each = PayEach; foreach (var id in b.Members.Where(id => id != chair.Id)) if (w.House(id) is { } h) { chair.Treasury.Credits -= each; h.Treasury.Credits += each; TurnStages.Note(w, chair, "Paid to houses that had signed together", -each); TurnStages.Note(w, h, "Paid to forget a signature", each); }
        Over(w, $"{chair.Name} had been round to each of them, one at a time, and each had been given a reason.");
    }
    public static void Walk(World w, Banding b)
    {
        var chair = Asked(w); b.SeatsLeft = Seats(w, b); b.Stage = "out"; b.Due = w.Turn + OutYears; Move(w, b, -GrantRegard, "Would not hear them"); w.WorldCounters[SnubKey + b.LeaderId] = w.Turn; if (chair != null) LegitimacyBook.Move(w, chair, -OutLegitimacy, LegitimacyBook.Senate, "Houses that walked out of the Senate");
        w.Log($"{Counted.Cap(Counted.Word(b.Members.Count))} houses stood up in the Senate and walked out of it: {Deeds.List(b.Members.Select(id => w.House(id)?.Name ?? ""))}. They left {ActOf(w, b)} on the floor where they had been sitting.");
        w.Tell("bad", $"{w.House(b.LeaderId)?.Name} has led {Counted.Word(b.Members.Count)} houses out of the Senate over {ActOf(w, b)}: their seats are not counted while they are gone", "laws:reach", b.LeaderId); Deeds.Lower(w, AsksFlag); Deeds.Lower(w, DemandFlag); Deeds.Mark(w, OutFlag);
    }
    private static void Back(World w, Banding b, string line) { w.Tell("good", $"{w.House(b.LeaderId)?.Name} and the houses that walked out have come back to the Senate", "laws:reach", b.LeaderId); Over(w, line); }

    public static Doing? Deed(World w, string act, string target)
    {
        if (Deeds.Mine(w) is not { } house || w.Protagonist is not { } me || Senate(w) is not { } s) return null;
        if (act == "found")
        {
            var parts = target.Split(':'); if (parts.Length != 2 || SenateActs.Of(w).Law(parts[0])?.Option(parts[1]) == null) return null; var who = Signers(w, parts[0], parts[1], house);
            return new Doing { Label = "Gather names", Words = $"{Deeds.List(who.Select(h => h.Name))} would sign with you", Chip = Counted.Of(who.Count, "house"), Icon = "scroll-quill", Influence = 2, Said = "gather signatures for " + ActOf(w, parts[0], parts[1]),
                No = w.Banding != null ? "another sheet is going round already" : Deeds.InTheChair(w) ? "you lead the Reach: move it yourself" : who.Count < 2 ? "it wants two houses besides your own" : null, Act = () => Sign(w, house, who, parts[0], parts[1]) };
        }
        if (w.Banding is not { } b || w.House(b.LeaderId) is not { } lead || Economy.HeadOf(w, lead) is not { } head) return null; bool chairs = Ours(w), asking = b.Stage == "asking", signed = b.Members.Contains(house.Id); string name = Deeds.First(head); var chair = Asked(w);
        void Regard(House? h, int by, string why) { if (h != null && Economy.HeadOf(w, h) is { } x && x.Id != me.Id) RegardBook.Move(w, x.Id, me.Id, by, RegardBook.Bench, why); }
        switch (act)
        {
            case "sign": return !asking || chairs || signed || lead.Id == house.Id ? null : new Doing { Label = "Sign it", Words = $"your name is on the sheet: {name} thinks 10 the better of you, and {chair?.Name} 8 the worse", Chip = "You sign", Icon = "scroll-quill", Influence = 1, Said = "sign with them", Act = () => { b.Members.Add(house.Id); b.Said = "signed"; Regard(lead, 10, "Signed with us"); Regard(chair, -8, "Signed against me"); w.Log($"{me.Name} signed the sheet under the other names, and wrote the date after it."); Deeds.Lower(w, AsksFlag); } };
            case "sell": return !asking || chairs || signed || lead.Id == house.Id ? null : new Doing { Label = "Sign it, for a price", Words = $"your name is on the sheet, for {Money.Credits(SellCredits)} out of {lead.Name}'s treasury; {chair?.Name} thinks 8 the worse of you", Chip = "+" + Money.Show(SellCredits), Icon = "coins-pile", Said = "sell a signature", No = lead.Treasury.Credits < SellCredits ? $"{lead.Name} has not the money" : null,
                Act = () => { lead.Treasury.Credits -= SellCredits; house.Treasury.Credits += SellCredits; b.Members.Add(house.Id); b.Said = "signed"; Regard(chair, -8, "Signed against me"); LegitimacyBook.Move(w, house, -1, LegitimacyBook.Senate, "Sold a signature"); w.Log($"{house.Name} signed too, and {lead.Name}'s steward was seen carrying something heavy the wrong way across the square."); Deeds.Lower(w, AsksFlag); } };
            case "refuse": return !asking || chairs || signed || lead.Id == house.Id ? null : new Doing { Label = "Leave it unsigned", Words = $"{name} thinks 4 the worse of you, and {chair?.Name} 4 the better", Chip = "Not signed", Icon = "anticlockwise-rotation", Good = false, Said = "leave it unsigned", No = b.Said == "refused" ? "you have said so" : null, Act = () => { b.Said = "refused"; Regard(lead, -4, "Would not sign"); Regard(chair, 4, "Would not sign against me"); Deeds.Lower(w, AsksFlag); } };
            case "withdraw": return !signed || b.Stage != "asking" && b.Stage != "out" ? null : new Doing { Label = b.Stage == "out" ? "Go back to your seat" : "Take your name off", Words = $"{name} thinks 12 the worse of you", Chip = "−12", Icon = "anticlockwise-rotation", Good = false, Said = "take the house's name off it", Act = () => { Strike(w, b, house); b.Said = "refused"; Regard(lead, -12, "Took the name off again"); if (b.LeaderId == house.Id) Over(w, $"{me.Name} had struck {Pronoun.His(me)} own name out, and nobody wished to be first after that."); } };
            case "grant": return !asking || !chairs ? null : new Doing { Label = "Let it go to the vote", Words = $"{ActOf(w, b)} goes before the Senate with {Counted.Word(b.Members.Count)} houses for it, and each thinks {GrantRegard} the better of you", Chip = "To the vote", Icon = "vote", Said = "let it go to the vote", Act = () => Grant(w, b) };
            case "payoff": { int sum = PayEach * b.Members.Count; return !asking || !chairs ? null : new Doing { Label = "Pay each of them to forget it", Words = "the sheet is torn up, and nobody mentions it", Chip = "Torn up", Icon = "coins-pile", Credits = sum, Said = "pay them to forget it", Act = () => { foreach (var id in b.Members) if (w.House(id) is { } h) h.Treasury.Credits += PayEach; LegitimacyBook.Move(w, house, -1, LegitimacyBook.Senate, "Paid houses to forget a signature"); Over(w, $"{house.Name} had been round to each of them, one at a time, and each had been given a reason."); } }; }
            case "buy":
            {
                var weak = w.House(target) is { } t && b.Members.Contains(t.Id) && t.Id != b.LeaderId ? t : b.Members.Where(id => id != b.LeaderId && id != house.Id).Select(id => w.House(id)!).OrderByDescending(h => Opinion.OfHouse(w, h, house)).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
                return weak == null || !asking && b.Stage != "out" ? null : new Doing { Label = "Buy a name off it", Words = $"{weak.Name} takes its name off, and {(b.Members.Count <= 2 ? "that is the end of it" : $"{Counted.Word(b.Members.Count - 1)} are left")}", Chip = "One fewer", Icon = "coins-pile", Credits = BuyCredits, Influence = 1, Said = $"buy {weak.Name} off it", No = signed ? "you have signed it yourself" : null,
                    Act = () => { weak.Treasury.Credits += BuyCredits; Strike(w, b, weak); Regard(lead, -6, "Bought a name off our sheet"); w.Log($"{weak.Name}'s name was struck off the sheet, with a ruler, in somebody else's ink."); if (b.Members.Count < 2) Over(w, "One name is not a sheet."); } };
            }
            case "let": return !asking || !chairs ? null : new Doing { Label = "Refuse them", Words = $"they walk out for {Counted.Word(OutYears)} years: {Seats(w, b)} seats empty, and {OutLegitimacy} of your legitimacy a year", Chip = "They walk out", Icon = "podium", Good = false, Said = "refuse them", Act = () => Walk(w, b) };
            case "back": return b.Stage != "out" || signed ? null : new Doing { Label = "Go and ask them back", Words = "they come back to their seats, and the matter is dropped", Chip = "They come back", Icon = "shaking-hands", Influence = 3, Said = "ask them back", No = !chairs && Opinion.OfHouse(w, lead, house) < 0 ? $"{name} would not see you" : null, Act = () => { Regard(lead, 8, "Came and asked us back"); LegitimacyBook.Move(w, house, 2, LegitimacyBook.Senate, "Brought the houses back to the Senate"); Back(w, b, $"{me.Name} had gone to each of them, and asked."); } };
        }
        return null;
    }
    public static string? Fact(World w, string key) => w.Banding is not { } b ? null : key switch
    {
        "band_act" => ActOf(w, b), "band_now" => Law(w, b) is { } l && PolicySystem.ReachOption(w, SenateActs.Of(w), l) is { } o ? Counted.Lower(o.Name) : null, "band_houses" => Deeds.List(b.Members.Where(id => id != b.LeaderId && id != w.Protagonist?.HouseId).Select(id => w.House(id)?.Name ?? "")),
        "band_seats" => Counted.Of(Seats(w, b), "seat"), "band_chair" => Asked(w)?.Name, "band_count" => Counted.Word(b.Members.Count), _ => null
    };
}
