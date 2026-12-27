using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A battle in the sky for a war by itself (docs/CONQUEST.md): a small world made for the one battle, with two houses, their admirals and their named ships in it, and the
/// saga's own rules for the fight. Nothing in it is kept but what came of it.</summary>
public sealed class SkyStage
{
    public World World { get; }
    public FleetSystem Fleets { get; }
    public JoinedBattle Battle { get; }
    private readonly string[] _fleet; private readonly WarDef? _def; private readonly Dictionary<string, string> _bloods = new();
    public static string House(int side) => "side" + side;

    private SkyStage(World w, FleetSystem fs, JoinedBattle b, string[] fleet, WarDef? d) { _def = d; World = w; Fleets = fs; Battle = b; _fleet = fleet; }

    public static SkyStage Of(ContentDatabase content, ConquestWar c, WarDef d, WarFleet came, WarFleet there, string at, ulong seed, int player)
    {
        var w = new World { Turn = c.Season + 1 }; var g = new Galaxy.Galaxy { Id = d.Id, Name = d.Name };
        foreach (var x in d.Worlds)
        {
            var s = new StarSystem { Id = x.Id, Name = x.Name, X = x.X, Y = x.Y, PlanetClass = x.Planet, Belt = x.Belt }; s.Bodies.Add(new Body { Name = x.Name, Class = x.Planet, Size = 3, IsPrimary = true }); if (x.Giant && x.Planet != "gas") s.Bodies.Add(new Body { Name = x.Name + " Major", Class = "gas", Size = 3 }); g.Systems[x.Id] = s;
            int o = c.World(x.Id).Owner; if (o >= 0) w.Holdings[x.Id] = new Holding { Id = x.Id, Name = x.Name, OwnerId = House(o), SystemId = x.Id, Specialization = "forge_world", Population = 5 };
        }
        foreach (var (a, b) in d.Lanes) g.Lanes.Add(new Hyperlane { A = a, B = b }); w.Galaxy = g;
        for (int s = 0; s < 2; s++) w.Houses[House(s)] = new House { Id = House(s), Name = d.Sides[s].House, AccentColor = d.Sides[s].Colour, Ancestry = d.Sides[s].Blood };
        foreach (var f in new[] { came, there })
        {
            string h = House(f.Side); var house = w.Houses[h]; var edges = c.Sides[f.Side].Edges; house.Treasury.Manpower = edges.Contains("boarders") ? 40 : 0; house.Treasury.Isotopes = edges.Contains("torpedoes") ? 1 : 0;
            if (d.Person(f.Admiral) is { } p && c.Person(p.Id) is { Fate: "" } now && now.Until <= c.Season)
            {
                w.Characters[p.Id] = new Character { Id = p.Id, Name = p.Name, Sex = p.Sex, Age = p.Age, HouseId = h, CareerTrack = "naval", CareerRank = 5, Skills = new() { ["tactics"] = now.Tactics, ["gunnery"] = 3, ["leadership"] = 3 } }; house.Members.Add(p.Id); house.HeadId = p.Id; if (f.Side == player) w.ProtagonistId = p.Id;
            }
            var fl = new Fleet { Id = f.Id, Name = f.Name, OwnerId = h, SystemId = at, Readiness = f.Ready, Veterancy = f.Veterans, AdmiralId = w.Characters.ContainsKey(f.Admiral) ? f.Admiral : "", Loadout = edges.Contains("torpedoes") ? "torpedoes" : "guns", ArrivedTurn = f == came ? c.Season + 1 : 0, Ships = f.Ships.GroupBy(x => x.Class).ToDictionary(k => k.Key, k => k.Count()) };
            fl.Recount(); w.Fleets[f.Id] = fl; w.HullRolls[f.Id] = new HullRoll { Owner = h, Names = f.Ships.GroupBy(x => x.Class).ToDictionary(k => k.Key, k => k.Select(x => x.Name).ToList()) };
        }
        // a line with nobody left to command it is still somebody's: the window looks for its house by the one who plays it
        if (player >= 0 && w.ProtagonistId.Length == 0) { w.ProtagonistId = "nobody"; w.Characters["nobody"] = new Character { Id = "nobody", Name = "The senior captain", Sex = "male", Age = 45, HouseId = House(player) }; }
        w.Wars.Add(new War { HouseA = House(0), HouseB = House(1), Since = 1 });
        var fs = new FleetSystem(content.Fleets, content.Holdings, content.ShipClasses) { HandBattles = true }; var j = fs.Engage(w, at, House(came.Side), House(there.Side), seed); if (player >= 0) j.HandOf = House(player); w.Joined.Add(j);
        return new(w, fs, j, new[] { came.Side == 0 ? came.Id : there.Id, came.Side == 1 ? came.Id : there.Id }, d);
    }

    /// <summary>A fleet battle by itself (docs/MILITARY.md, "A battle by itself"): the first side attacks, the second holds. <paramref name="player"/> -1: the admirals fight it. The year is made up from the seed: the captains' lines are walked by it, and one line must not open every battle.</summary>
    public static SkyStage By(ContentDatabase content, SkyBattleDef d, ulong seed, int player)
    {
        var w = new World { Turn = 2 + (int)(seed % 60) }; var g = new Galaxy.Galaxy { Id = d.Id, Name = d.Name }; var s = new StarSystem { Id = "field", Name = d.Place, PlanetClass = d.Planet, Belt = d.Belt ? 1 : 0 }; s.Bodies.Add(new Body { Name = d.Place, Class = d.Planet, Size = 3, IsPrimary = true });
        if (d.Planet == "gas") s.Bodies.Add(new Body { Name = d.Place, Class = "gas", Size = 4 }); g.Systems["field"] = s; w.Galaxy = g; var bloods = new Dictionary<string, string>();
        for (int k = 0; k < 2; k++)
        {
            var x = d.Sides[k]; string h = House(k), id = $"sky:{d.Id}:{k}"; bloods[id] = x.Blood;
            var house = w.Houses[h] = new House { Id = h, Name = x.House, AccentColor = x.Colour, Ancestry = x.Blood, HeadId = id }; house.Members.Add(id); house.Treasury.Manpower = x.Edges.Contains("boarders") ? 40 : 0; house.Treasury.Isotopes = x.Edges.Contains("torpedoes") ? 1 : 0;
            w.Characters[id] = new Character { Id = id, Name = x.Admiral, Sex = x.Sex, Age = x.Age, HouseId = h, CareerTrack = "naval", CareerRank = 5, Skills = new() { ["tactics"] = x.Tactics, ["gunnery"] = 3, ["leadership"] = 6 } }; if (x.Nature.Length > 0) w.Characters[id].NatureTraits.Add(x.Nature);
            var f = new Fleet { Id = "fleet" + k, Name = x.Fleet, OwnerId = h, SystemId = "field", Readiness = 95, AdmiralId = id, Loadout = x.Edges.Contains("torpedoes") ? "torpedoes" : "guns", ArrivedTurn = k == 0 ? 2 : 0, Ships = x.Ships.ToDictionary(p => p.Key, p => p.Value) }; f.Recount(); w.Fleets[f.Id] = f;
        }
        if (player >= 0) w.ProtagonistId = $"sky:{d.Id}:{player}"; w.Wars.Add(new War { HouseA = House(0), HouseB = House(1), Since = 1 });
        var fs = new FleetSystem(content.Fleets, content.Holdings, content.ShipClasses) { HandBattles = true }; var j = fs.Engage(w, "field", House(0), House(1), seed); j.Ground = d.Planet == "gas" ? LineOut.Giant : d.Belt ? LineOut.Belt : LineOut.Open; j.Tilt = d.Tilt; if (player >= 0) j.HandOf = House(player); w.Joined.Add(j);
        var st = new SkyStage(w, fs, j, new[] { "fleet0", "fleet1" }, null); foreach (var (k, v) in bloods) st._bloods[k] = v; return st;
    }

    /// <summary>The blood a commander's face is painted from.</summary>
    public string Blood(string person) => _def?.Blood(person) ?? _bloods.GetValueOrDefault(person, "");
    /// <summary>A battle by itself, not one of a war: chosen from the title page.</summary>
    public bool Alone => _def == null;
    /// <summary>The chance of the side that came, in a hundred. The battle calls the one whose world it is the defender, so a fleet that comes back to a world of its own is that.</summary>
    public int Chance(int came) => Battle.Attacker.HouseId == House(came) ? Battle.Chance : 100 - Battle.Chance;
    public bool Done => !World.Joined.Contains(Battle);
    private string Mine => World.Protagonist?.HouseId ?? "";
    /// <summary>A round played by hand.</summary>
    public bool Play(string tactic, string aim = "", bool send = false, IReadOnlyList<string>? orders = null, int flag = -1) => Fleets.PlayRound(World, Battle, Mine, tactic, aim, send, orders, flag) != null;
    public void DrawUp(bool hold) => Fleets.DrawUp(World, Battle, Mine, hold);
    /// <summary>The admirals fight out what is left of it.</summary>
    public void Leave() { if (!Done) Fleets.LeaveToAdmiral(World, Battle); }
    /// <summary>What came of it, once it is done.</summary>
    public SkyResult Result()
    {
        var rec = World.Battles[^1]; int won = rec.WinnerId == House(0) ? 0 : 1; var lost = new List<string>[2]; var fell = new string[2]; var killed = new bool[2];
        for (int s = 0; s < 2; s++) { var x = Battle.Side(House(s)); lost[s] = x.Names.Take(x.Lost).ToList(); fell[s] = x.FallenId; killed[s] = x.Killed; }
        return new(won, lost, fell, killed, Battle.Side(House(1 - won)).Prizes, Battle.Withdrew.Length > 0, rec.TakenNames(House(1 - won))) { Held = new[] { Battle.Side(House(0)).Captured, Battle.Side(House(1)).Captured } };
    }
}

/// <summary>What came of a battle in the sky: who held the field, the ships each lost by name, who fell and whether it killed them, and which of the beaten side's ships the winner took and did not sink.</summary>
public sealed record SkyResult(int Winner, List<string>[] Lost, string[] Fell, bool[] Killed, int PrizesOfBeaten, bool Withdrew, List<string> Taken)
{
    /// <summary>For each side, whether its commander was taken with the ship, and the field was lost with them.</summary>
    public bool[] Held { get; init; } = { false, false };
}
