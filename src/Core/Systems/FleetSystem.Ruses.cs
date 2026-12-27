using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>What springing a ruse of war does (docs/MILITARY.md, "Ruses of war"): to the fleets on the map, to a battle that is joined, or under the wall of a world. Systems/Ruses.cs has who, when and at what odds.</summary>
public sealed partial class FleetSystem
{
    /// <summary>The battle of the player's against this house that is waiting to be fought, or null.</summary>
    public static JoinedBattle? BattleWith(World w, string foe) => w.Joined.Where(b => b.HandOf.Length > 0 && b.HandOf == w.Protagonist?.HouseId && b.Involves(foe) && !b.Over).OrderBy(b => b.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>The landing of the player's that waits at this world, or null.</summary>
    private static Landing? OurLanding(World w, string holdingId) => LandingAt(w, holdingId) is { } l && l.BesiegerId == w.Protagonist?.HouseId ? l : null;

    /// <summary>Why a feigned retreat would be thrown away this round: the one card that beats a line that comes on cannot be played now. "" when it can.</summary>
    public string LureWasted(World w, Ruse r) => r.Kind == Ruses.Feint && w.Protagonist is { } p && BattleWith(w, r.FoeId) is { } b && TacticRefusal(w, b.Side(p.HouseId), BattleTactics.Line) is { } no ? $"you cannot play it this round: {no}" : "";

    /// <summary>Why a ruse cannot be sprung now, or null.</summary>
    public string? RuseRefusal(World w, Ruse? r)
    {
        if (r == null || r.Over > 0) return "it is over and done with"; if (!w.AtWar(w.Protagonist?.HouseId ?? "", r.FoeId)) return "the war is over"; if (r.Ready == 0) return $"it will be ready in year {r.Since + 1}";
        if (Ruses.InBattle(r.Kind)) { if (BattleWith(w, r.FoeId) is not { } b) return "it is for a battle with them, and none is joined"; return r.Kind == Ruses.Feint && b.Other(b.HandOf).Unled && b.Other(b.HandOf).Left < 2 ? "there is nobody left to follow you" : null; }
        if (r.Kind == Ruses.Gate && OurLanding(w, r.TargetId) == null && w.Sieges.TryGetValue(r.TargetId, out var spent) && WallsLeft(spent) <= 0) return $"{Ruses.Place(w, r)} falls to the blockade when the year turns, gate or no gate";
        if (r.Kind == Ruses.Gate) return OurLanding(w, r.TargetId) != null || w.Sieges.TryGetValue(r.TargetId, out var s) && s.BesiegerId == w.Protagonist?.HouseId && LandingAt(w, r.TargetId) == null ? null : $"your fleets must be laying siege to {Ruses.Place(w, r)}";
        if (r.Kind == Ruses.Lanterns) return Weakest(w, r.FoeId) == null ? "none of their fleets is standing anywhere it could be frightened from" : null;
        if (r.Kind == Ruses.Colours) return Ruses.Blamed(w, r.FoeId).Any(h => h.Id == r.BlameId) ? null : $"{w.House(r.BlameId)?.Name ?? "the house you meant to blame"} could not be blamed for it now";
        if (!w.Fleets.TryGetValue(r.TargetId, out var f)) return "the fleet is gone"; if (r.Kind == Ruses.Purse) return PursePrice(w, f) > w.House(w.Protagonist!.HouseId)!.Treasury.Credits ? $"the captain wants {Money.Credits(PursePrice(w, f))}, and the treasury holds {Money.Held(w.House(w.Protagonist.HouseId)!.Treasury)}" : null;
        if (InBattle(w, f) is { } on) return $"it is in the line at {on.Place}: too late for that"; if (r.Kind == Ruses.Orders && Ruses.HeadAboard(w, f)) return $"{w.Char(w.House(f.OwnerId)?.HeadId ?? "")?.Name} is aboard it, and would know what orders {Pronoun.He(w.Char(w.House(f.OwnerId)?.HeadId ?? "")!)} had given"; if (f.Moving) return "it is under way: wait until it lies somewhere"; if (r.Kind == Ruses.Orders && FarFrom(w, f) == null) return "there is nowhere of theirs to send it";
        return r.Kind == Ruses.Lamp && Ruses.Commander(w, f) == null ? "nobody commands it who could be asked" : null;
    }

    /// <summary>What a hired captain asks to go home: more for a bigger company.</summary>
    public static int PursePrice(World w, Fleet f) => 3 + 2 * f.Strength;
    /// <summary>The world of its own farthest from where a fleet lies, by the lanes, that it can sail to.</summary>
    private static string? FarFrom(World w, Fleet f)
    {
        var g = w.Galaxy; if (g == null) return null; var barred = Commands.MoveFleetCommand.Barred(w, f.OwnerId);
        return w.Holdings.Values.Where(h => h.OwnerId == f.OwnerId && h.SystemId != f.SystemId).Select(h => h.SystemId).Distinct().Select(s => (s, n: g.Path(f.SystemId, s, barred).Count)).Where(x => x.n >= 2).OrderByDescending(x => x.n).ThenBy(x => x.s, StringComparer.Ordinal).Select(x => x.s).FirstOrDefault();
    }
    /// <summary>The enemy's fleet that a show of lights is aimed at: one that lies over a world of yours or lays siege, or the one nearest your own.</summary>
    private static Fleet? Weakest(World w, string foe)
    {
        string me = w.Protagonist?.HouseId ?? "";
        return w.Fleets.Values.Where(f => f.OwnerId == foe && !f.Moving && !f.IsAway && f.Strength > 0 && InBattle(w, f) == null && FarFrom(w, f) != null).OrderByDescending(f => Besieging(w, f) && w.Sieges.Values.Any(s => s.BesiegerId == foe && w.Holding(s.HoldingId) is { } h && h.OwnerId == me && h.SystemId == f.SystemId))
            .ThenByDescending(f => TerritoryOwner(w, f.SystemId) == me).ThenByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>The word is given. What comes of it is told in <see cref="Ruse.Told"/>: the scene first, then what it did.</summary>
    public void Spring(World w, Ruse r)
    {
        if (RuseRefusal(w, r) != null) return; string mine = w.Protagonist!.HouseId; var me = w.House(mine)!; var foe = w.House(r.FoeId)!; var did = new List<string>();
        bool works = Ruses.RollWorks(w, r); r.Where = Ruses.Place(w, r); var war = w.Wars.FirstOrDefault(x => x.Between(mine, r.FoeId)); w.Fleets.TryGetValue(r.TargetId, out var f);
        var scene = RuseTexts.Def(r.Kind) is { } d ? Presentation.RuseProse.Fill(w, r, Presentation.RuseProse.Scene(w, r, d, works)) : "";   // before anything moves: the scene names who is there
        switch (r.Kind)
        {
            case Ruses.Signals:
                if (BattleWith(w, r.FoeId) is { } sb) { r.Where = sb.Place; if (works) { sb.Side(mine).Book = true; did.Add("For the rest of the battle you know the card that they will play, and they cannot read yours."); } else did.Add("Their flags mean something else this month. The battle goes on as it was."); }
                break;
            case Ruses.Feint:
                if (BattleWith(w, r.FoeId) is { } fb) { r.Where = fb.Place; if (works) { fb.Other(mine).Lured = fb.Rounds.Count + 1; did.Add($"They will press this round, whatever they had meant to do. {BattleTactics.Card(BattleTactics.Line).Name} beats it{(LureWasted(w, r) is { Length: > 0 } late ? ", but " + late : "")}."); } else did.Add("They are holding where they are. The battle goes on as it was."); }
                break;
            case Ruses.Gate:
                if (!works) { did.Add("The gate is shut, and they are looking for whoever had the key."); break; }
                if (OurLanding(w, r.TargetId) is { } l)
                {
                    int was = LandingChance(w, l); foreach (var c in l.Defend) c.Men = Math.Max(20, (int)Math.Round(c.Men * .78)); l.Edges.Add("gate"); did.Add($"A good part of the garrison is drawn off to the wrong side of the town. The landing stood at {was} in 100, and it stands at {LandingChance(w, l)} now.");
                }
                else if (w.Sieges.TryGetValue(r.TargetId, out var s)) { s.Gate = true; did.Add($"The next storm of {r.Where} has {Ruses.GateChance} in 100 more to it. The gate will not stay open for ever: order it before the year ends."); }
                break;
            case Ruses.Yard when f != null:
                if (!works) { did.Add($"{f.Name} was not touched."); break; }
                int lose = Math.Clamp((f.Strength + 2) / 4, 1, 3); lose = Math.Min(lose, Math.Max(0, f.Strength - 1)); string place = w.Galaxy?.System(f.SystemId)?.Name ?? "its berth"; var names = new List<string>();
                for (int k = 0; k < lose; k++) names.AddRange(LoseOne(w, f)); f.Readiness = Math.Max(10, f.Readiness - Ruses.YardReady);
                w.Log($"A fire at {place} burned for two nights among the ships of {foe.Name}.{(names.Count > 0 ? $" {SenateSystem.AndList(names.Select(n => "the " + n).ToList())} {(names.Count == 1 ? "was" : "were")} lost." : "")}");
                did.Add($"{(lose == 0 ? f.Name + " lost no hull" : $"{f.Name} lost {Counted.Hulls(lose)}{(names.Count == 0 ? "" : (names.Count < lose ? ", among them " : ": ") + SenateSystem.AndList(names.Select(n => "the " + n).ToList()))}")}, and is {Ruses.YardReady} the less ready to fight.");
                break;
            case Ruses.Orders when f != null: if (works) SendOff(w, f, did); else did.Add($"{f.Name} is where it was, and its captains are asking each other for the countersign."); break;
            case Ruses.Lanterns:
                var gone = Weakest(w, r.FoeId)!; r.Where = gone.Name; if (works) SendOff(w, gone, did); else did.Add($"{gone.Name} is where it was."); break;
            case Ruses.Colours:
                var bl = w.House(r.BlameId)!; var fh = Economy.HeadOf(w, foe); var bh = Economy.HeadOf(w, bl); int took = Math.Clamp(foe.Treasury.Credits / Ruses.RobbedShare, 0, Ruses.RobbedMost); foe.Treasury.Credits -= took; me.Treasury.Credits += took;
                Presentation.TurnStages.Note(w, me, $"Taken from the convoys of {foe.Name}", took); Presentation.TurnStages.Note(w, foe, "Taken from its convoys", -took); if (took > 0) did.Add($"What the convoy carried is yours: {Money.Credits(took)}.");
                if (!works) { did.Add($"Nobody believes that it was {bl.Name}."); break; }
                if (fh != null && bh != null) RegardBook.Move(w, fh.Id, bh.Id, -Ruses.BlameRegard, RegardBook.War, bh.Id, $"{bl.Name} was seen to rob the convoys of {foe.Name}, in year {w.Turn}."); w.Log($"Ships in the colours of {bl.Name} robbed a convoy of {foe.Name}. {bl.Name} denied it.");
                if (Ruses.Roll(r, "war", Ruses.BlameWarOneIn) && !w.AtWar(foe.Id, bl.Id) && HousePacts.Between(w, foe.Id, bl.Id) == null) { DeclareWar(w, foe.Id, bl.Id, fh?.Id); did.Add($"{foe.Name} has declared war on {bl.Name}, and has two wars to fight."); }
                else did.Add($"{fh?.Name ?? foe.Name} thinks {Ruses.BlameRegard} worse of {bl.Name}, and has said so in public.");
                break;
            case Ruses.Purse when f != null:
                if (!works) { did.Add($"{f.Name} stands where it stood, and the captain has told everybody what you offered."); break; }
                int price = PursePrice(w, f); me.Treasury.Credits -= price; Presentation.TurnStages.Note(w, me, "Paid to a hired captain to go home", -price); string who = f.Name, at = InBattle(w, f)?.Place ?? "";
                FreeCompanySystem.BoughtOff(w, f, $"{me.Name} had made them a better offer"); did.Add($"You paid {Money.Credits(price)}. {who} has gone home{(at.Length > 0 ? $", out of the line at {at}, before the first shot" : "")}."); if (at.Length > 0) MusterAll(w);
                break;
            case Ruses.Lamp when f != null:
                w.WorldCounters["lamp_broken"] = 1; LegitimacyBook.Move(w, me, -Ruses.LampLegitimacy, LegitimacyBook.Scandal, "A white lamp broken");
                foreach (var h in w.Houses.Values.Where(h => h.Id != mine && w.OfTheReach(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal)) if (Economy.HeadOf(w, h) is { Alive: true } head) RegardBook.Move(w, head.Id, w.ProtagonistId, h.Id == r.FoeId ? -3 * Ruses.LampRegard : -Ruses.LampRegard, RegardBook.War, w.ProtagonistId, $"You took a commander who had come to you under a white lamp, in year {w.Turn}.");
                if (works && Ruses.Commander(w, f) is { } held)
                {
                    foreach (var x in w.Fleets.Values) { if (x.AdmiralId == held.Id) x.AdmiralId = ""; if (x.CaptainId == held.Id) x.CaptainId = ""; } Taken(w, held); held.Flags.Add(PrisonerChar); held.Flags.Remove(ParoleChar); held.Flags.Remove(AdmiralFlag); war?.AddScore(mine, Ruses.LampScore); RefreshAdmiralFlags(w);
                    w.Log($"{held.Name} of {foe.Name} came to a white lamp of {me.Name}, and was taken under it."); did.Add($"{held.Name} is your prisoner, and {f.Name} has nobody to command it. The war's score is {Ruses.LampScore} the better for you.");
                }
                else did.Add($"{f.Name} still has its commander.");
                did.Add($"Every house in the Reach thinks {Ruses.LampRegard} worse of you, theirs three times as much, and your legitimacy is {Ruses.LampLegitimacy} the less. No commander will come to a lamp of yours again.");
                break;
        }
        Ruses.End(w, r, works ? Ruses.Worked : Ruses.Failed);
        if (!Ruses.InBattle(r.Kind) && r.Kind is not (Ruses.Lamp or Ruses.Lanterns))
        {
            if (Ruses.RollTraced(w, r)) { r.Known = true; Ruses.Blame(w, r); if (RuseTexts.Def(r.Kind) is { } t) did.Add(Presentation.RuseProse.Fill(w, r, t.Traced)); did.Add($"It is known whose work it was: {(r.BlameId.Length > 0 ? $"{w.House(r.BlameId)?.Name} thinks {2 * Ruses.TracedRegard} worse of you, " : "")}{foe.Name} thinks {Ruses.TracedRegard} worse, and your legitimacy is {Ruses.TracedLegitimacy} the less."); }
            bool taken = !works && r.Kind != Ruses.Purse && Ruses.Caught(w, r);   // they hold one of yours by name: nobody says that it is not known whose work it was
            if (!r.Known) did.Add(taken ? "They cannot prove whose idea it was. They have a very good guess, and it is sitting in a cell." : "Nobody can put your name to it.");
            if (!works && r.Kind != Ruses.Purse && w.Char(r.LeadId) is { } lead) did.Add(taken ? $"{lead.Name} did not come home. {foe.Name} holds {Pronoun.Him(lead)} until the war ends, or until prisoners are exchanged." : $"{lead.Name} came home by the long way round, and has not wanted to talk about it.");
        }
        r.Told = new List<string> { scene }; r.Told.AddRange(did); w.WorldCounters["ruses_sprung"] = w.Counter("ruses_sprung") + 1; if (works) w.WorldCounters["ruses_worked"] = w.Counter("ruses_worked") + 1; UpdateIntel(w);
    }

    /// <summary>A fleet of the enemy's leaves for the farthest of its own worlds, and lifts whatever siege it was laying.</summary>
    private void SendOff(World w, Fleet f, List<string> did)
    {
        string to = FarFrom(w, f)!, from = f.SystemId, was = w.Galaxy?.System(from)?.Name ?? from; bool siege = Besieging(w, f); f.Readiness = Math.Max(10, f.Readiness - Ruses.OrdersReady); SetCourse(w, f, to, _rules);
        var lifted = siege ? w.Sieges.Values.Where(s => s.BesiegerId == f.OwnerId && w.Holding(s.HoldingId) is { } h && h.SystemId == from && !w.Fleets.Values.Any(x => x.OwnerId == f.OwnerId && !x.Moving && x.SystemId == from && x.Strength > 0)).ToList() : new();
        foreach (var s in lifted) { if (LandingAt(w, s.HoldingId) is { } l) StandDown(w, l, "the fleet that had carried it sailed away"); w.Sieges.Remove(s.HoldingId); }
        w.Log($"{f.Name} of {w.House(f.OwnerId)?.Name} left {was} in some haste, for {w.Galaxy?.System(to)?.Name ?? to}."); did.Add($"{f.Name} has left {was} for {w.Galaxy?.System(to)?.Name ?? to}, {Counted.Of(f.Route.Count, "jump")} away.{(lifted.Count > 0 ? $" The siege of {SenateSystem.AndList(lifted.Select(s => w.Holding(s.HoldingId)?.Name ?? "the world").ToList())} is lifted." : "")}");
    }
    private List<string> LoseOne(World w, Fleet f)
    {
        var names = new List<string>(); if (f.Ships.Count == 0) { f.Strength -= 1; return names; }
        var cls = f.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key; string name = HullBook.Name(w, f.Id, cls, f.Ships[cls] - 1); if (name.Length > 0) names.Add(name);
        f.Ships[cls] -= 1; if (f.Ships[cls] == 0) f.Ships.Remove(cls); f.Recount(); HullBook.Retire(w, f.OwnerId, names, w.Turn); return names;
    }
    /// <summary>The words of the ruses (content/war/ruses.json).</summary>
    public Data.RuseCatalog RuseTexts { get; set; } = Data.RuseCatalog.Empty;
}
