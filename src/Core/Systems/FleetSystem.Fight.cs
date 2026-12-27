using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A joined battle fought ship by ship (docs/MILITARY.md, "The fleet in hand"). The same two lines that would be fought in rounds are put on the field as ships (<see cref="SkySystem"/>),
/// each worth there what it is worth in the line; and what is left when it is over is written back into the battle, which then ends as every battle does: the same losses to the same fleets,
/// the same prizes, wounds, retreat, record and score.
/// </summary>
public sealed partial class FleetSystem
{
    /// <summary>Why the head of a house may not take this battle in hand now, or null.</summary>
    public string? FightRefusal(World w, JoinedBattle b, string houseId)
    {
        if (!w.Joined.Contains(b)) return "the battle has been fought"; if (b.HandOf != houseId) return "it is not your battle to fight"; return b.Rounds.Count > 0 ? "it is half fought already, in rounds" : null;
    }

    /// <summary>The battle as a field of ships, for the player to command (<paramref name="player"/>, a house) or for both commanders ("").</summary>
    public SkyFight DrawFight(World w, JoinedBattle b, string player)
    {
        Muster(w, b); var sys = w.Galaxy?.System(b.SystemId); var f = new SkyFight { Id = b.Id, Seed = b.Seed ^ 0x5C1F1E1DUL, Place = b.Place, Ground = b.Ground, Planet = sys?.PlanetClass ?? "", Chance = b.Chance, Player = player.Length == 0 ? -1 : b.Attacker.HouseId == player ? 0 : 1 };
        if (b.Ground == LineOut.Belt) f.Rocks = SkySystem.Belt(b.Seed);
        for (int k = 0; k < 2; k++)
        {
            var s = k == 0 ? b.Attacker : b.Defender; var x = f.Sides[k]; var c = s.CommanderId.Length > 0 ? w.Char(s.CommanderId) : null; var house = w.House(s.HouseId);
            x.Name = NameOf(w, s); x.Colour = house?.AccentColor is { Length: > 0 } a ? a : k == 0 ? "#d9962a" : "#8f4bb0"; x.Captain = c != null && s.Style != "flag" ? c.Name : ""; x.Sex = c?.Sex ?? s.CaptainSex; x.Age = c?.Age ?? 45; x.Tactics = s.Tactics; x.Bold = s.Style == "front" || Bold(c); x.Hand = c != null ? FeudSystem.Prowess(c) : 5 + s.Tactics / 2;
            x.Spreads = s.CanTorpedo ? 2 : 0; x.Parties = s.CanBoard ? Math.Clamp(1 + s.Hulls / 7, 1, 3) : 0; x.Book = s.Book;
            for (int i = 0; i < s.Hulls && i < s.Worth.Count; i++) f.Ships.Add(new SkyShip { Id = (k == 0 ? "a" : "d") + i, Side = k, No = i, Class = s.ClassAt(i), Name = s.NameAt(i), Worth = s.Worth[i] });
            x.Weight = Math.Max(.1, f.Ships.Where(o => o.Side == k).Sum(o => o.Worth));
            int friends = s.Wings.Sum(o => o.Classes.Count), n = 0; foreach (var o in s.Wings) foreach (var cls in o.Classes) f.Ships.Add(new SkyShip { Id = (k == 0 ? "p" : "q") + n++, Side = k, No = -1, Class = cls, Name = w.House(o.HouseId)?.Name ?? "", Worth = Math.Max(.2, s.Support / friends) });
            // the commander's own ship: the best of the fleet they are with
            var theirs = Enumerable.Range(0, Math.Min(s.Hulls, s.Fleets.Count)).Where(i => c != null && w.Fleets.TryGetValue(s.Fleets[i], out var fl) && (fl.AdmiralId == c.Id || fl.CaptainId == c.Id)).ToList(); if (theirs.Count == 0) theirs = Enumerable.Range(0, Math.Min(s.Hulls, s.Worth.Count)).ToList();
            if (theirs.Count > 0) x.Flag = (k == 0 ? "a" : "d") + theirs.OrderByDescending(i => s.Worth[i]).ThenByDescending(i => i).First();
        }
        SkySystem.Form(f); Hearten(f, b); for (int k = 0; k < 2; k++) if ((k == 0 ? b.Attacker : b.Defender).Lured > 0) SkySystem.Lure(f, k); return f;
    }

    /// <summary>What makes the staff's chance of a battle its chance here: each side is so much the harder to beat as the field, by itself, would have been unfair to it (measured: tests/SkyFightTests.cs).</summary>
    private static void Hearten(SkyFight f, JoinedBattle b)
    {
        double p = Math.Clamp(b.Chance, 3, 97) / 100.0, h = Math.Clamp((Math.Log(p / (1 - p)) - Lean(f) - b.Tilt) / FieldHeart, -.9, .9); f.Sides[0].Heart = Math.Exp(h / 2); f.Sides[1].Heart = Math.Exp(-h / 2);
    }
    private const double FieldHeart = 5.46;
    /// <summary>How the field leans, by itself, to the one that attacks: by the weight and the number of the ships, by who leads them, by what they are made of and by what they carry.</summary>
    public static double Lean(SkyFight f)
    {
        double Side(int k)
        {
            var L = f.Ships.Where(s => s.Side == k).ToList(); var x = f.Sides[k]; double all = Math.Max(.1, L.Sum(s => s.Worth)); double Of(params string[] cls) => L.Where(s => cls.Contains(s.Class)).Sum(s => s.Worth) / all;
            double quick = Of("corvette", "frigate"), small = Of("corvette"), great = Of("battleship"), line = Of("cruiser"); var F = f.Ships.Where(s => s.Side != k).ToList(); double theirs = Math.Max(.1, F.Sum(s => s.Worth)); double Them(string cls) => F.Where(s => s.Class == cls).Sum(s => s.Worth) / theirs;
            return 6.69 * Math.Log(all) + 1.4 * Math.Log(Math.Max(1, L.Count)) + .24 * x.Tactics + (x.Spreads > 0 ? 1.15 : 0) + .17 * x.Parties + .19 * quick - .91 * small + (f.Ground == "giant" ? 1.73 : f.Ground == "belt" ? .85 : 1.25) * Of("carrier") + .65 * great + 1.03 * (quick - small) * Them("battleship") + 1.25 * quick * Them("cruiser");
        }
        return Side(0) - Side(1);
    }

    /// <summary>The battle has been fought: what is left of each line is written back into it, and it ends as a battle does.</summary>
    public BattleReport? EndFight(World w, JoinedBattle b, SkyFight f)
    {
        if (!w.Joined.Contains(b) || !f.Over || f.Id != b.Id) return null; int[] lost = { 0, 0 }, taken = { 0, 0 };
        for (int k = 0; k < 2; k++)
        {
            var s = k == 0 ? b.Attacker : b.Defender; var mine = f.Ships.Where(x => x.Side == k && !x.Friend).OrderBy(x => x.No).ToList(); if (mine.Count != s.Hulls) return null;
            var sunk = mine.Where(x => x.Sunk).ToList(); var gone = mine.Where(x => x.Taken).ToList(); var left = mine.Where(x => !x.Sunk && !x.Taken).OrderByDescending(x => !x.Away && x.Fire > 0 ? 1 : 0).ThenBy(x => x.Hull).ToList();
            var order = sunk.Concat(gone).Concat(left).Select(x => x.No).ToList(); lost[k] = sunk.Count + gone.Count; taken[k] = gone.Count;
            List<T> By<T>(List<T> L) => L.Count == s.Hulls ? order.Select(i => L[i]).ToList() : L;
            s.Worth = By(s.Worth); s.Classes = By(s.Classes); s.Names = By(s.Names); s.Fleets = By(s.Fleets); s.LaneOf = By(s.LaneOf); s.Places = By(s.Places); s.Left = s.Hulls - lost[k];
            s.Damage = left.FirstOrDefault() is { Away: false, Hull: < .22 } hurt && f.Winner != k && f.Ended != "off" ? s.Worth[lost[k]] * (1 - hurt.Hull) : 0;   // one that cannot get away is left behind, burning
            if (f.Sides[k].Fate.Length > 0 && s.CommanderId.Length > 0 && s.Style != "flag" && w.Char(s.CommanderId) is { Alive: true } c)
            {
                s.FallenId = c.Id; s.Killed = f.Sides[k].Fate == "killed" && !CampaignSystem.SparedInBattle(w, c); s.Captured = f.Sides[k].Fate == "taken" && f.Winner != k && c.Id != w.ProtagonistId && !CampaignSystem.InCast(w, c) && b.Other(s.HouseId).HouseId.Length > 0; var next = Lead(w, LineFleets(w, b, s), except: c.Id).C; if (next != null && (next.Id == c.Id || Captive(next))) next = null; s.NowId = next?.Id ?? ""; s.Unled = next == null;
            }
            var had = w.House(s.HouseId)?.Treasury; if (had != null) { if (f.Events.Any(e => e.What == "grapple" && e.Side == k)) had.Manpower = Math.Max(0, had.Manpower - _rules.BoardingManpower); if (f.Events.Any(e => e.What == "spread" && e.Side == k) && had.Isotopes > 0) had.Isotopes--; }
        }
        b.Attacker.Prizes = taken[1]; b.Defender.Prizes = taken[0]; b.WonBy = f.Winner == 0 ? b.Attacker.HouseId : b.Defender.HouseId; if (f.Ended == "off") b.Withdrew = f.Winner == 0 ? "defender" : "attacker";
        string Fell(BattleSide s) => s.FallenId.Length == 0 ? "" : $"{w.Char(s.FallenId)!.Name} is {(s.Killed ? "killed" : s.Captured ? "taken" : "wounded")}{(s.NowId.Length > 0 ? $", and {w.Char(s.NowId)?.Name} takes the command" : "")}.";
        b.Rounds.Add(new BattleRound
        {
            N = 1, AttackerLost = lost[0], DefenderLost = lost[1], AttackerLeft = b.Attacker.Left, DefenderLeft = b.Defender.Left, AttackerPrizes = taken[1], DefenderPrizes = taken[0], Prizes = taken[0] + taken[1], AttackerFell = b.Attacker.FallenId.Length > 0, DefenderFell = b.Defender.FallenId.Length > 0,
            Fell = string.Join(" ", new[] { Fell(b.Attacker), Fell(b.Defender) }.Where(x => x.Length > 0)), Told = Presentation.SkyFightProse.Account(f),
        });
        return Finish(w, b);
    }
}
