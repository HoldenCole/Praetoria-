using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The rules of a war by itself (docs/CONQUEST.md). A season is one turn for each side. In a turn a side may send one fleet one lane, and may spend its supply. Where a fleet meets
/// another the sky is fought for, and then the ground, if anybody holds it. People, ships and companies go on to the next battle as the last one left them.</summary>
public sealed class ConquestSystem
{
    public const int MostShips = 8, MostCompanies = 6, MostGarrison = 6, Full = 100;
    public const string Open = "open", Fort = "fort", Seat = "seat";
    /// <summary>What can be bought: hulls and companies by kind, and one advantage of each sort for the next battle.</summary>
    public static readonly IReadOnlyDictionary<string, int> Price = new Dictionary<string, int> { ["corvette"] = 2, ["frigate"] = 4, ["cruiser"] = 7, ["carrier"] = 9, ["battleship"] = 13, ["line"] = 3, ["assault"] = 4, ["guns"] = 4, ["torpedoes"] = 3, ["boarders"] = 3, ["surgeons"] = 3, ["strike"] = 4 };
    public static readonly string[] Hulls = { "corvette", "frigate", "cruiser", "carrier", "battleship" }, Kinds = { "line", "assault", "guns" }, Edges = { "torpedoes", "boarders", "strike", "surgeons" };
    /// <summary>Men who come back to a company for each supply spent on it.</summary>
    /// <summary>Men each company loses in a season with an enemy fleet over its world.</summary>
    public const int Hunger = 15;
    internal const double HeartOf = 1.0;
    public const int MenForOne = 25;

    private readonly ContentDatabase _content;
    public WarDef Def { get; }
    public ConquestSystem(ContentDatabase content, WarDef def) { _content = content; Def = def; }

    // --- beginning ----------------------------------------------------------------------------------------------------------------------------
    public ConquestWar Begin(int player, ulong seed)
    {
        var c = new ConquestWar { Id = Def.Id, Seed = seed, Player = player, Turn = Def.First };
        foreach (var w in Def.Worlds) c.Worlds.Add(new WarWorld { Id = w.Id, Owner = w.Owner, Warden = w.Warden, Garrison = w.Garrison.Select(g => new WarCompany { Kind = g.Kind, Name = g.Name }).ToList() });
        foreach (var p in Def.People) c.People.Add(new WarPerson { Id = p.Id, Side = p.Side, Role = p.Role, Tactics = p.Tactics });
        for (int s = 0; s < 2; s++)
        {
            c.Sides[s].Supply = Def.Sides[s].Supply;
            foreach (var f in Def.Sides[s].Fleets) c.Fleets.Add(new WarFleet { Id = f.Id, Name = f.Name, Side = s, At = f.At, Came = f.At, Admiral = f.Admiral, Captain = f.Captain, Ships = f.Ships.Select(x => new WarShip { Class = x.Class, Name = x.Name }).ToList(), Companies = f.Companies.Select(x => new WarCompany { Kind = x.Kind, Name = x.Name }).ToList() });
        }
        Income(c, c.Turn); return c;
    }

    // --- reading it ---------------------------------------------------------------------------------------------------------------------------
    public static string In(string name) => name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name[4..] : name;
    public string World(string id) => Def.World(id).Name;
    public string House(int s) => Def.Sides[s].House;
    private string InH(int s) => In(House(s));
    public string Name(string person) => Def.Person(person)?.Name ?? "";
    public static bool Fit(ConquestWar c, string id) => c.Person(id) is { Fate: "" } p && p.Until <= c.Season;
    /// <summary>Worlds of a side joined to its seat by worlds it holds and no enemy lies over.</summary>
    public HashSet<string> Supplied(ConquestWar c, int side)
    {
        var got = new HashSet<string>(); string seat = Def.Sides[side].Seat; bool Good(string id) => c.World(id).Owner == side && c.FleetAt(id, 1 - side) == null; if (!Good(seat)) return got;
        var q = new Queue<string>(); got.Add(seat); q.Enqueue(seat); while (q.TryDequeue(out var at)) foreach (var n in Def.Next(at)) if (!got.Contains(n) && Good(n)) { got.Add(n); q.Enqueue(n); }
        return got;
    }
    /// <summary>What a side's worlds send it each season.</summary>
    public int Earns(ConquestWar c, int side) => Supplied(c, side).Sum(id => Def.World(id).Worth);
    /// <summary>A fleet at a world of its own that supply can reach: it rests there, and can be given ships and companies.</summary>
    public bool AtHome(ConquestWar c, WarFleet f) => f.At.Length > 0 && Supplied(c, f.Side).Contains(f.At);
    /// <summary>A fleet that supply reaches: at such a world, or a lane from one.</summary>
    public bool Reached(ConquestWar c, WarFleet f) { var s = Supplied(c, f.Side); return s.Contains(f.At) || Def.Next(f.At).Any(s.Contains); }
    /// <summary>Who would lead a side on the ground at a world: the fleet's captain for those who land; for those who hold it the one whose post it is, or whoever is free.</summary>
    public string Leader(ConquestWar c, int side, string world, WarFleet? landing)
    {
        if (landing != null) return Fit(c, landing.Captain) ? landing.Captain : Spare(c, side, "captain");
        var w = c.World(world); return w.Warden.Length > 0 && c.Person(w.Warden)?.Side == side && Fit(c, w.Warden) ? w.Warden : Spare(c, side, "captain");
    }
    /// <summary>Somebody of the kind with no post, the best of them, or "".</summary>
    public string Spare(ConquestWar c, int side, string role)
    {
        var busy = c.Fleets.SelectMany(f => new[] { f.Admiral, f.Captain }).Concat(c.Worlds.Where(w => w.Owner == side).Select(w => w.Warden)).ToHashSet(); return c.People.Where(p => p.Side == side && p.Role == role && Fit(c, p.Id) && !busy.Contains(p.Id)).OrderByDescending(p => p.Tactics).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault()?.Id ?? "";
    }
    public int Tactics(ConquestWar c, string person) => c.Person(person)?.Tactics ?? 3;

    /// <summary>The attacker's chance, in a hundred, in the sky over a world.</summary>
    public int SkyChance(ConquestWar c, WarFleet came, WarFleet there, string at) => came.Ships.Count == 0 ? 1 : there.Ships.Count == 0 ? 99 : SkyStage.Of(_content, c, Def, came, there, at, 1, -1).Chance(came.Side);

    /// <summary>What companies are worth in a fight, by their kinds, their men and what they have been through.</summary>
    public static double Strength(IEnumerable<WarCompany> L) => L.Sum(x => (x.Kind == "assault" ? 1.08 : x.Kind == "guns" ? .92 : 1) * Math.Pow(x.Men / 100.0, 1.1) * (1 + x.Grade * .12));
    /// <summary>The attacker's chance on the ground, in a hundred: read off some thousands of battles between two captains (tests/ConquestTests.cs keeps it true).</summary>
    public static int GroundChance(double attack, double defend, int ta, int td, string ground, string kind, bool strike)
    {
        if (defend <= 0) return 99; if (attack <= 0) return 1; double z = GroundEven.GetValueOrDefault(ground, .0) + GroundSteep * Math.Log(attack / defend) + (ta - td) * GroundTactics + (strike ? GroundStrike : 0) - Walls.GetValueOrDefault(kind); return (int)Math.Round(Math.Clamp(100 / (1 + Math.Exp(-z)), 2, 98));
    }
    public static readonly Dictionary<string, double> GroundEven = new() { ["forge"] = .9, ["farm"] = 1.5, ["ice"] = 1.15, ["city"] = 1.08 }; public const double GroundSteep = 6.0, GroundTactics = .09, GroundStrike = .35;
    /// <summary>What walls are worth to those behind them, on the same scale.</summary>
    public static readonly Dictionary<string, double> Walls = new() { [Open] = 0, [Fort] = .52, [Seat] = .95 };
    internal static readonly Dictionary<string, double> Steady = new() { [Open] = 1, [Fort] = .74, [Seat] = .46 };
    public int GroundChance(ConquestWar c, WarFleet f, string world)
    {
        var w = c.World(world); return w.Garrison.Count == 0 ? 100 : GroundChance(Strength(f.Companies), Strength(w.Garrison), Tactics(c, Leader(c, f.Side, world, f)), Tactics(c, Leader(c, 1 - f.Side, world, null)), Def.World(world).Ground, Def.World(world).Kind, c.Sides[f.Side].Edges.Contains("strike"));
    }

    // --- the turn -----------------------------------------------------------------------------------------------------------------------------
    /// <summary>Why a fleet may not go there now, or null.</summary>
    public string? MoveRefusal(ConquestWar c, WarFleet f, string to)
    {
        if (c.Over) return "the war is over"; if (c.Fight != null) return "there is a battle to be fought first"; if (f.Side != c.Turn) return "it is not your fleet"; if (c.Moved) return "one fleet has had its orders this season"; if (f.At.Length == 0 || f.Ships.Count == 0) return "it has no ship to go in";
        if (f.At == to) return c.World(to).Owner == f.Side ? "it is there" : f.Companies.Count == 0 ? "it has no company to land" : LandRefusal(c, f, to);
        if (!Def.Next(f.At).Contains(to)) return "no lane runs there from where it lies"; if (c.FleetAt(to, f.Side) is { Ships.Count: > 0 }) return "another fleet of yours lies there"; return null;
    }
    /// <summary>Where a war has no prize to be taken first, a seat is stormed only by a side that holds two of the worlds beside it.</summary>
    public bool SeatShut(string at, Func<string, int> owner, int side) => Def.Prize.Length == 0 && Def.World(at).Kind == Seat && Def.Next(at).Count(n => owner(n) == side) < 2;
    /// <summary>Why a fleet over a world may not land there, or null: an army ashore eats, so there must be a world of its own joined to its seat a lane away.</summary>
    public string? LandRefusal(ConquestWar c, WarFleet f, string at) { if (Def.World(at).Kind == Seat && Def.Prize.Length > 0 && c.World(Def.Prize).Owner != f.Side) return $"nobody will march on a seat with {World(Def.Prize)} still in the other side's hands"; if (SeatShut(at, id => c.World(id).Owner, f.Side)) return $"nobody can land at {In(World(at))} before two of the worlds beside it are theirs"; var s = Supplied(c, f.Side); return Def.Next(at).Any(s.Contains) ? null : "no world of its own that supply can reach is next to it, and an army ashore has to eat"; }
    /// <summary>Send a fleet along a lane, or, sent to the world it lies over, land its companies there.</summary>
    public bool Move(ConquestWar c, WarFleet f, string to)
    {
        if (MoveRefusal(c, f, to) != null) return false; c.Moved = true; f.Sailed = true; var w = c.World(to);
        if (f.At == to) { Landing(c, f, to); return true; }
        if (c.FleetAt(to, f.Side) is { } none) none.At = "";   // a fleet with no ship yet takes up no room: it can be raised again when the seat is free
        f.Came = f.At; f.At = to; f.Ready = Math.Max(0, f.Ready - 4); var foe = c.FleetAt(to, 1 - f.Side);
        if (foe != null && foe.Ships.Count > 0 && Runs(c, f, foe, to)) { Say(c, "move", $"{foe.Name} saw what was coming for it at {In(World(to))}, and did not wait.", to, f.Side); FallBack(c, foe, to, ""); foe = null; }
        if (foe != null && foe.Ships.Count > 0) { c.Fight = new WarFight { Stage = "sky", World = to, By = f.Side, Fleet = f.Id, Other = foe.Id, Seed = Roll(c), Chance = SkyChance(c, f, foe, to) }; return true; }
        if (w.Owner != f.Side) Over(c, f, w); return true;
    }
    /// <summary>Whether a fleet would leave a world before the one that is coming gets there: it has little hope, and somewhere to go. The player's is asked.</summary>
    public bool Runs(ConquestWar c, WarFleet f, WarFleet foe, string at) => foe.Side != c.Player && SkyChance(c, f, foe, at) >= Flees && Refuge(c, foe, at) != null;
    /// <summary>The odds at which a fleet does not wait to be fought.</summary>
    public const int Flees = 85;
    /// <summary>A fleet has the sky over a world that is not its own.</summary>
    private void Over(ConquestWar c, WarFleet f, WarWorld w)
    {
        if (w.Garrison.Count == 0) { Take(c, f, w, "took"); return; } if (f.Companies.Count == 0) { Say(c, "move", $"{f.Name} lay over {In(World(w.Id))}, with nobody to land.", w.Id); return; } if (LandRefusal(c, f, w.Id) is { } no) { Say(c, "move", $"{f.Name} lay over {In(World(w.Id))} and landed nobody: {no}.", w.Id); return; }
        if (Yielding(c, f, w)) { Yield(c, f, w); return; }
        c.Fight = new WarFight { Stage = "land", World = w.Id, By = f.Side, Fleet = f.Id, Seed = Roll(c), Chance = GroundChance(c, f, w.Id) };
    }
    /// <summary>Hold off, and lie over the world: nothing it makes gets out while the fleet is there, and the companies can land another season.</summary>
    public bool HoldOff(ConquestWar c)
    {
        if (c.Fight is not { Stage: "land" } x || c.Fleet(x.Fleet) is not { } f) return false; c.Fight = null; Say(c, "move", $"{f.Name} lay over {In(World(x.World))}, and landed nobody.", x.World); return true;
    }
    public bool Land(ConquestWar c) { if (c.Fight is not { Stage: "land" } x || c.Fleet(x.Fleet) is not { } f) return false; Landing(c, f, x.World); return true; }
    /// <summary>The odds at which those who hold a world march out of it and do not fight.</summary>
    public const int Yields = 93;
    /// <summary>Whether those who hold a world would go out of it before this fleet. Two companies or more of the player's are asked first.</summary>
    public bool Yielding(ConquestWar c, WarFleet f, WarWorld w) => GroundChance(c, f, w.Id) >= Yields && !(w.Owner == c.Player && w.Garrison.Count > 1);
    private void Yield(ConquestWar c, WarFleet f, WarWorld w) { string w0 = w.Warden; Take(c, f, w, "yield"); if (w0.Length > 0 && c.Person(w0) is { Fate: "" } p && p.Side != f.Side) p.Until = Math.Max(p.Until, c.Season + 2); }
    /// <summary>The player's garrison marches out and does not fight.</summary>
    public bool GiveUp(ConquestWar c) { if (c.Fight is not { Stage: "ground" } x || x.By == c.Player || c.Fleet(x.Fleet) is not { } f) return false; c.Fight = null; Yield(c, f, c.World(x.World)); return true; }
    /// <summary>The player's fleet does not wait for the one that has come for it.</summary>
    public bool Withdraw(ConquestWar c)
    {
        if (c.Fight is not { Stage: "sky" } x || x.By == c.Player || c.Fleet(x.Fleet) is not { } f || c.Fleet(x.Other) is not { } mine) return false; c.Fight = null; mine.Ready = Math.Max(20, mine.Ready - 6);
        Say(c, "move", $"{mine.Name} did not wait for {In(f.Name)} at {In(World(x.World))}.", x.World, f.Side); FallBack(c, mine, x.World, ""); if (c.World(x.World).Owner != f.Side) Over(c, f, c.World(x.World)); return true;
    }
    /// <summary>How those who would not fight for a world went out of it: a few words, not the same ones each time.</summary>
    private string WentOut(ConquestWar c, WarWorld w)
    {
        int n = w.Garrison.Count, k = (c.Log.Count(e => e.Kind == "took") + (int)(c.Seed % 4)) % 4; string who = n == 1 ? w.Garrison[0].Name : $"The {Words(n)} companies there";
        return k switch { 0 => $"{who} asked for terms, and got them.", 1 => n == 1 ? $"{who} had been left there alone, and marched out unhurt." : $"{who} could count, and marched out unhurt.", 2 => $"{who} went out by the back road with every flag they had.", _ => $"{who} would not fight at those odds, and nobody blamed them." };
    }
    private void Landing(ConquestWar c, WarFleet f, string at)
    {
        var w = c.World(at); if (w.Garrison.Count == 0) { c.Fight = null; Take(c, f, w, "took"); return; } if (Yielding(c, f, w)) { c.Fight = null; Yield(c, f, w); return; }
        c.Fight = new WarFight { Stage = "ground", World = at, By = f.Side, Fleet = f.Id, Seed = c.Fight?.Seed ?? Roll(c), Chance = GroundChance(c, f, at), Leads = f.Side == 0 ? new[] { Leader(c, 0, at, f), Leader(c, 1, at, null) } : new[] { Leader(c, 0, at, null), Leader(c, 1, at, f) } };
    }
    private void Take(ConquestWar c, WarFleet f, WarWorld w, string how)
    {
        string went = how == "yield" ? " " + WentOut(c, w) : ""; int was = w.Owner; w.Owner = f.Side; w.Taken = c.Season; w.Garrison.Clear(); if (c.Person(w.Warden)?.Side != f.Side) w.Warden = "";
        Say(c, how == "yield" ? "took" : how, how is "ground" or "yield" ? $"{House(f.Side)} took {In(World(w.Id))}{(was >= 0 ? " from " + In(Def.Sides[was].House) : "")}." + went : was < 0 ? Def.World(w.Id).Opens is { Length: > 0 } o ? o.Replace("{fleet}", In(f.Name)) : $"{World(w.Id)} let {In(f.Name)} in." : $"Nobody was holding {In(World(w.Id))}, and {In(f.Name)} took it.", w.Id, f.Side);
        if (w.Id == Def.Sides[1 - f.Side].Seat) Finish(c, f.Side, "seat"); else if (Def.Need > 0 && c.Held(f.Side) >= Def.Need && f.Side == 0) Finish(c, f.Side, "worlds");
    }

    /// <summary>The side is done with its season; the other's begins, or the next season does.</summary>
    public void EndTurn(ConquestWar c)
    {
        if (c.Over || c.Fight != null) return; c.Turn = 1 - c.Turn; c.Moved = false; if (c.Turn != Def.First) { Income(c, c.Turn); return; }
        if (c.Season >= Def.Seasons) { int w = Def.Prize.Length > 0 ? c.World(Def.Prize).Owner == 0 ? 0 : 1 : 1; Finish(c, w, Def.Prize.Length > 0 ? "prize" : "time"); return; }
        c.Season++; Rule(c); Income(c, c.Turn);
    }
    private void Income(ConquestWar c, int s)
    {
        c.Sides[s].Supply = Math.Min(40, c.Sides[s].Supply + Earns(c, s)); var home = Supplied(c, s);
        foreach (var f in c.Fleets.Where(f => f.Side == s && f.At.Length > 0))
        {
            f.Sailed = false; if (home.Contains(f.At)) { f.Ready = Math.Min(Full, f.Ready + 22); foreach (var x in f.Companies) x.Men = Math.Min(Full, x.Men + 10); } else if (Reached(c, f)) f.Ready = Math.Min(Full, f.Ready + 6); else f.Ready = Math.Max(20, f.Ready - 12);
            if (!Fit(c, f.Admiral)) Relieve(c, f, "admiral"); if (!Fit(c, f.Captain)) Relieve(c, f, "captain");
        }
        foreach (var id in home)
        {
            var g = c.World(id).Garrison; foreach (var x in g) x.Men = Math.Min(Full, x.Men + 20);
            if (Def.World(id).Kind != Open && g.Count < Def.World(id).Garrison.Count && c.World(id).Taken < c.Season - 1) { var n = Raise(c, s, "line"); n.Men = 60; g.Add(n); }   // walls are never left empty for long
        }
        // where an enemy lies over a world of theirs nothing gets in, and those who hold it go hungry
        foreach (var w in c.Worlds.Where(w => w.Owner == s && c.FleetAt(w.Id, 1 - s) != null)) foreach (var x in w.Garrison) x.Men = Math.Max(20, x.Men - Hunger);
        // a fleet with no ship left is raised again at the seat, as soon as somebody pays for a ship
        foreach (var f in c.Fleets.Where(f => f.Side == s && f.At.Length == 0)) if (home.Contains(Def.Sides[s].Seat) && c.FleetAt(Def.Sides[s].Seat, s) == null) { f.At = f.Came = Def.Sides[s].Seat; f.Ready = 80; if (!Fit(c, f.Admiral)) Relieve(c, f, "admiral"); if (!Fit(c, f.Captain)) Relieve(c, f, "captain"); }
    }
    private void Relieve(ConquestWar c, WarFleet f, string role)
    {
        string was = role == "admiral" ? f.Admiral : f.Captain, now = Spare(c, f.Side, role); if (now == was) return; if (role == "admiral") f.Admiral = now; else f.Captain = now; if (now.Length > 0) Say(c, "person", $"{Name(now)} took {(role == "admiral" ? "command of " + In(f.Name) : "over the companies of " + In(f.Name))}{(was.Length > 0 ? " from " + Name(was) : "")}.", f.At, -1);
    }
    private void Rule(ConquestWar c)
    {
        var r = Def.Rule; if (r.Every <= 0 || c.Season % r.Every != 0) return;
        if (r.Kind == "yard" && c.World(r.World).Owner is >= 0 and var o && c.FleetAt(r.World, 1 - o) == null)
        {
            var f = c.FleetAt(r.World, o) ?? c.Fleets.Where(f => f.Side == o && f.At.Length > 0 && f.Ships.Count < MostShips).OrderBy(f => f.Ships.Count).FirstOrDefault(); if (f == null || f.Ships.Count >= MostShips) return;
            var ship = Launch(c, o, r.Class); f.Ships.Add(ship); Say(c, "rule", r.Says.Replace("{ship}", ship.Name).Replace("{house}", InH(o)) + $" It joined {In(f.Name)}.", r.World, o);
        }
        if (r.Kind == "engines")
        {
            var f = c.Fleets.Where(f => f.Side == r.Side && f.Ships.Count > 1).OrderByDescending(f => f.Ships.Count).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault(); if (f == null) return;
            var ship = f.Ships.OrderBy(x => Price.GetValueOrDefault(x.Class)).ThenByDescending(x => x.Fights).First(); f.Ships.Remove(ship); var says = r.Says.Split('|'); Say(c, "rule", says[(c.Season / r.Every - 1) % says.Length].Replace("{ship}", ship.Name).Replace("{house}", InH(r.Side)).Replace("{fleet}", In(f.Name)), f.At, 1 - r.Side);
        }
    }

    // --- spending -----------------------------------------------------------------------------------------------------------------------------
    private WarShip Launch(ConquestWar c, int s, string cls) { var L = Def.Sides[s].Ships; int n = c.Sides[s].Ships++; return new WarShip { Class = cls, Name = Again(L[n % L.Count], n / L.Count) }; }
    private WarCompany Raise(ConquestWar c, int s, string kind) { var L = Def.Sides[s].Companies; int n = c.Sides[s].Companies++; return new WarCompany { Kind = kind, Name = Again(L[n % L.Count], n / L.Count) }; }
    /// <summary>A name used before: the new one of that name, and after that a number.</summary>
    private static string Again(string name, int n) => n == 0 ? name : (name.StartsWith("The ", StringComparison.Ordinal) ? "The New " + name[4..] : "New " + name) + (n > 1 ? $" {n}" : "");
    /// <summary>Why a side cannot buy a thing now, or null. A ship or a company goes to a fleet at a world supply can reach; a company may be raised to hold such a world.</summary>
    public string? BuyRefusal(ConquestWar c, int s, string what, WarFleet? f, string world = "")
    {
        if (c.Over) return "the war is over"; if (!Edges.Contains(what)) { if (c.Turn != s) return "it is not your turn"; if (c.Fight != null) return "there is a battle to be fought first"; } if (!Price.TryGetValue(what, out int cost)) return "nobody sells it"; if (Edges.Contains(what)) { if (c.Sides[s].Edges.Contains(what)) return "you have them already"; }
        else if (f != null) { if (!AtHome(c, f)) return "the fleet must lie at a world of yours that supply can reach"; if (Hulls.Contains(what) ? f.Ships.Count >= MostShips : f.Companies.Count >= MostCompanies) return Hulls.Contains(what) ? "a fleet is eight ships at most" : "a fleet carries six companies at most"; }
        else if (Hulls.Contains(what)) return "a ship must join a fleet"; else if (!Supplied(c, s).Contains(world)) return "supply does not reach that world"; else if (c.World(world).Garrison.Count >= MostGarrison) return "there is no room for more than six companies there";
        return c.Sides[s].Supply < cost ? $"it costs {cost} supply, and you have {c.Sides[s].Supply}" : null;
    }
    public bool Buy(ConquestWar c, int s, string what, WarFleet? f, string world = "")
    {
        if (BuyRefusal(c, s, what, f, world) != null) return false; c.Sides[s].Supply -= Price[what]; if (Edges.Contains(what)) c.Sides[s].Edges.Add(what); else if (Hulls.Contains(what)) f!.Ships.Add(Launch(c, s, what)); else (f?.Companies ?? c.World(world).Garrison).Add(Raise(c, s, what)); return true;
    }
    /// <summary>What it costs to bring a fleet's companies, or a garrison's, up to their full number.</summary>
    public static int FillCost(IEnumerable<WarCompany> L) => (int)Math.Ceiling(L.Sum(x => Full - x.Men) / (double)MenForOne);
    public bool Fill(ConquestWar c, int s, List<WarCompany> L, string at)
    {
        if (c.Turn != s || c.Fight != null || !Supplied(c, s).Contains(at)) return false; int can = Math.Min(c.Sides[s].Supply, FillCost(L)); if (can <= 0) return false; c.Sides[s].Supply -= can; int men = can * MenForOne;
        foreach (var x in L.OrderByDescending(x => x.Men)) { int n = Math.Min(men, Full - x.Men); x.Men += n; men -= n; if (men <= 0) break; } return true;
    }
    /// <summary>Leave a company of a fleet to hold the world it lies at, or take one of the garrison aboard.</summary>
    public bool Post(ConquestWar c, WarFleet f, WarCompany x, bool ashore)
    {
        if (c.Turn != f.Side || c.Fight != null || f.At.Length == 0 || c.World(f.At).Owner != f.Side) return false; var from = ashore ? f.Companies : c.World(f.At).Garrison; var to = ashore ? c.World(f.At).Garrison : f.Companies; if (to.Count >= (ashore ? MostGarrison : MostCompanies) || !from.Remove(x)) return false; to.Add(x); return true;
    }
    /// <summary>Move a ship from one fleet to another at the same world, or between fleets a lane apart that are both at home.</summary>
    public bool Transfer(ConquestWar c, WarFleet from, WarFleet to, WarShip x)
    {
        if (from.Side != to.Side || c.Turn != from.Side || c.Fight != null || !AtHome(c, from) || !AtHome(c, to) || from.At != to.At && !Def.Next(from.At).Contains(to.At) || to.Ships.Count >= MostShips || from.Ships.Count < 2 || !from.Ships.Remove(x)) return false; to.Ships.Add(x); return true;
    }

    // --- battles ------------------------------------------------------------------------------------------------------------------------------
    public SkyStage Stage(ConquestWar c, int player) { var x = c.Fight!; return SkyStage.Of(_content, c, Def, c.Fleet(x.Fleet)!, c.Fleet(x.Other)!, x.World, x.Seed, player); }
    /// <summary>The sky was fought for: ships are gone, somebody holds the field, and the beaten fall back.</summary>
    public void SkyDone(ConquestWar c, SkyResult r)
    {
        var x = c.Fight!; c.Fight = null; var f = c.Fleet(x.Fleet)!; var o = c.Fleet(x.Other)!; var win = r.Winner == f.Side ? f : o; var beaten = win == f ? o : f; string at = In(World(x.World));
        var prizes = beaten.Ships.Where(s => r.Taken.Contains(s.Name)).ToList();
        foreach (var fl in new[] { f, o })
        {
            foreach (var name in r.Lost[fl.Side]) if (fl.Ships.FirstOrDefault(s => s.Name == name) is { } gone) fl.Ships.Remove(gone); foreach (var s in fl.Ships) s.Fights++;
            fl.Ready = Math.Max(20, fl.Ready - (fl == win ? 8 : 22)); if (fl == win) fl.Veterans = Math.Min(4, fl.Veterans + 1); c.Sides[fl.Side].Edges.RemoveAll(e => e is "torpedoes" or "boarders");
            // companies go down with the ships that carry them
            int drown = beaten == fl && fl.Ships.Count == 0 ? fl.Companies.Count : 0; if (drown > 0) fl.Companies.Clear(); Credit(c, fl.Admiral, fl == win, $"{(fl == win ? "Won" : "Lost")} the sky over {at}");
        }
        int l0 = r.Lost[win.Side].Count, l1 = r.Lost[beaten.Side].Count - prizes.Count; Say(c, "sky", $"{win.Name} beat {In(beaten.Name)} over {at}. It lost {Ships(l0)}, and sank {(l1 == 0 ? "none" : l1 == 1 && l0 != 1 ? "one" : l1 == 1 ? "another" : Words(l1))}{(prizes.Count > 0 ? $", and took {(prizes.Count == 1 ? In("The " + prizes[0].Name) : Words(prizes.Count))}" : "")}.", x.World, win.Side);
        foreach (var p in prizes) if (win.Ships.Count < MostShips) win.Ships.Add(p);
        Meet(c, win.Admiral, beaten.Admiral, "over " + at);
        for (int s = 0; s < 2; s++) if (r.Fell[s].Length > 0) Fell(c, r.Fell[s], r.Killed[s] ? "killed" : r.Held[s] ? "taken" : "hit", "over " + at);
        FallBack(c, beaten, x.World, beaten == f ? f.Came : ""); if (win == f && c.World(x.World).Owner != f.Side) Over(c, f, c.World(x.World));
    }
    private static string Ships(int n) => n == 0 ? "no ship" : n == 1 ? "one ship" : Words(n) + " ships"; private static string Words(int n) => n switch { 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", _ => n.ToString() };
    private static bool Free(ConquestWar c, WarFleet f, string id) => c.FleetAt(id, f.Side) is not { Ships.Count: > 0 } && c.FleetAt(id, 1 - f.Side) == null;
    /// <summary>The nearest world of a fleet's own that is free and can be got to without passing the enemy, or an empty one a lane away; null for a fleet that is cornered.</summary>
    private string? Refuge(ConquestWar c, WarFleet f, string from)
    {
        var seen = new HashSet<string> { from }; var q = new Queue<string>(); q.Enqueue(from);
        while (q.TryDequeue(out var at)) foreach (var n in Def.Next(at).OrderBy(n => c.World(n).Owner == f.Side ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal)) if (seen.Add(n)) { if (c.World(n).Owner == f.Side && Free(c, f, n)) return n; if (c.World(n).Owner != 1 - f.Side && c.FleetAt(n, 1 - f.Side) == null) q.Enqueue(n); }
        return Def.Next(from).FirstOrDefault(n => Free(c, f, n) && c.World(n).Owner != 1 - f.Side);
    }
    /// <summary>A beaten fleet goes back the way it came, or to the nearest world of its own that is free; with nowhere to go, it is lost.</summary>
    private void FallBack(ConquestWar c, WarFleet f, string from, string came)
    {
        if (f.Ships.Count == 0) { f.At = ""; Say(c, "sky", $"{f.Name} was lost with every ship.", from, 1 - f.Side); return; }
        if (came.Length > 0 && came != from && Free(c, f, came)) { f.At = came; return; }
        if (Refuge(c, f, from) is { } n) { f.At = f.Came = n; Say(c, "move", $"{f.Name} fell back to {In(World(n))}.", n); return; }
        Say(c, "sky", $"{f.Name} had nowhere left to go. Its crews opened the valves and took to the boats.", from, 1 - f.Side); f.Ships.Clear(); f.Companies.Clear(); f.At = "";
    }

    /// <summary>The battle on the ground drawn up from the companies that are there. The one who lands is the attacker, whichever side of the war that is.</summary>
    public GroundBattle Draw(ConquestWar c, int player)
    {
        var x = c.Fight!; var f = c.Fleet(x.Fleet)!; var w = c.World(x.World); var d = Def.World(x.World); int by = f.Side; var field = _content.Ground.Fields[d.Ground]; if (d.Mirror) field = field.Mirror();
        GroundSide Of(int s, bool lands) { string id = x.Leads[s]; var p = Def.Person(id); return new() { Name = House(s), Colour = Def.Sides[s].Colour, Hand = 5 + (p?.Tactics ?? 2), Captain = p?.Name ?? "The senior officer", Sex = p?.Sex ?? "male", Age = p?.Age ?? 40, Tactics = Math.Clamp(Tactics(c, id), 1, 9), SkyStrike = lands && c.Sides[s].Edges.Contains("strike") }; }
        var b = GroundSystem.Draw(Def.Id + ":" + x.World, x.Seed, field, f.Companies.Select(k => k.Kind).ToList(), w.Garrison.Select(k => k.Kind).ToList(), Of(by, true), Of(1 - by, false)); var all = f.Companies.Concat(w.Garrison).ToList();
        for (int i = 0; i < all.Count; i++) { var o = b.Companies[i]; o.Name = all[i].Name; o.Men = o.Began = all[i].Men; o.Grade = all[i].Grade; o.Spirit = Math.Min(100, 30 + .7 * all[i].Men + 5 * all[i].Grade); }
        // the fewer they are, the less any of them thinks of giving way; the many expect to be home for supper
        double ratio = Strength(f.Companies) / Math.Max(.1, Strength(w.Garrison)); b.Sides[0].Heart = Math.Clamp(Math.Pow(ratio, HeartOf), .5, 1.7); b.Sides[1].Heart = Math.Clamp(Math.Pow(ratio, -HeartOf), .5, 1.7) * Steady[d.Kind];
        b.World = d.Name; b.Chance = x.Chance; b.Player = player < 0 ? -1 : player == by ? 0 : 1; return b;
    }
    /// <summary>The ground was fought for. Of the fallen some are only hurt, and come back: more of them to those who hold the field, and more again where there are surgeons.</summary>
    public void GroundDone(ConquestWar c, GroundBattle b)
    {
        var x = c.Fight!; c.Fight = null; var f = c.Fleet(x.Fleet)!; var w = c.World(x.World); int by = f.Side, won = b.Winner == 0 ? by : 1 - by; string at = In(World(x.World)); int fell0 = 0, fell1 = 0;
        for (int side = 0; side < 2; side++)
        {
            int s = side == 0 ? by : 1 - by; var L = side == 0 ? f.Companies : w.Garrison; var had = b.Companies.Where(k => k.Side == side).ToList(); bool good = s == won, help = c.Sides[s].Edges.Remove("surgeons"); if (side == 0) c.Sides[s].Edges.Remove("strike"); var gone = new List<WarCompany>();
            for (int i = 0; i < L.Count && i < had.Count; i++)
            {
                var k = L[i]; var o = had[i]; int left = (int)Math.Round(o.Men), lost = Math.Max(0, k.Men - left); if (side == 0) fell0 += lost; else fell1 += lost; k.Broke += o.Won; int back = (int)Math.Round(lost * ((good ? .4 : .2) + (help ? .25 : 0))); k.Men = left + back; k.Fights++;
                if (good) { k.Won++; if (o.Won > 0) k.Deeds.Add($"{at}: broke {(o.Won == 1 ? "a company" : Words(o.Won) + " companies")}"); else k.Deeds.Add($"{at}: held to the end"); if (k.Broke >= 4 && k.Honour.Length == 0) { k.Honour = at; Say(c, "company", $"{k.Name} had broken {Words(k.Broke)} companies by the end of it, and put {at} on its flag.", x.World, s); } }
                else k.Deeds.Add($"{at}: beaten");
                if (k.Men < 15) gone.Add(k);
            }
            foreach (var k in gone) { L.Remove(k); if (k.Won > 0 && !(side == 1 && !good)) Say(c, "company", $"{k.Name} was struck off after {at}. There were not enough left of it to go on.", x.World, 1 - s); }
        }
        var g = b.Winner == 0; string on = " on " + at; Say(c, g ? "ground" : "held", $"{(g ? "Landing at" : "At")} {at}, {(fell0 + fell1).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} fell in {(b.Time < 90 ? "a minute" : Words((int)Math.Round(b.Time / 60)) + " minutes")}. {(g ? House(by) + " had the field." : House(1 - by) + " held it.")}", x.World, won);
        Meet(c, x.Leads[won], x.Leads[1 - won], "at " + at);
        for (int side = 0; side < 2; side++) { int s = side == 0 ? by : 1 - by; string id = x.Leads[s]; if (id.Length == 0) continue; Credit(c, id, s == won, $"{(s == won ? side == 0 ? "Took" : "Held" : side == 0 ? "Was thrown back from" : "Lost")} {at}"); if (b.Sides[side].Fallen) Fell(c, id, b.Sides[side].Fate, "at " + at); else if (side == 1 && g) Fell(c, id, new SplitMix64Rng(x.Seed ^ 77).NextDouble() < .4 ? "taken" : "away", "at " + at); }
        if (g) Take(c, f, w, "ground"); else { if (f.Companies.Count == 0) Say(c, "ground", $"{f.Name} carried nobody home from {at}.", x.World, 1 - by); FallBackAfterLanding(c, f, x.World); }
    }
    private void FallBackAfterLanding(ConquestWar c, WarFleet f, string at) { if (f.Came.Length > 0 && f.Came != at && c.FleetAt(f.Came, f.Side) == null && c.FleetAt(f.Came, 1 - f.Side) == null) f.At = f.Came; }
    private static void Meet(ConquestWar c, string won, string lost, string place) { if (c.Person(won) is { } a && c.Person(lost) is { } b) { a.Met[lost] = new(place, true); b.Met[won] = new(place, false); } }
    private void Credit(ConquestWar c, string id, bool won, string deed) { if (c.Person(id) is not { Fate: "" } p) return; if (won) { p.Won++; if (p.Won % 2 == 0 && p.Tactics < 8) p.Tactics++; } else p.Lost++; p.Deeds.Add(deed); }
    private void Fell(ConquestWar c, string id, string fate, string where)
    {
        if (c.Person(id) is not { } p || p.Fate.Length > 0) return; string n = Name(id); if (fate == "away") { p.Until = c.Season + 2; Say(c, "person", $"{n} got away from {where[3..]} in the end, on foot.", "", p.Side); return; } if (fate == "hit") p.Until = c.Season + 2; else p.Fate = fate;
        p.Deeds.Add(fate == "hit" ? "Was hurt " + where : fate == "killed" ? "Was killed " + where : "Was taken " + where); Say(c, "person", fate == "hit" ? $"{n} was hurt {where}, and will be a season or two getting over it." : fate == "killed" ? $"{n} was killed {where}." : $"{n} was taken {where}.", "", 1 - p.Side);
        foreach (var w in c.Worlds.Where(w => w.Warden == id && fate != "hit")) w.Warden = "";
    }
    private void Finish(ConquestWar c, int side, string how) { c.Winner = side; c.Ended = how; c.Fight = null; Say(c, "end", how switch { "seat" => $"{World(Def.Sides[1 - side].Seat)} fell, and the war with it.", "worlds" => $"{House(side)} held {c.Held(side)} worlds, and the rest sent to ask for terms.", "prize" => $"The time ran out with {World(Def.Prize)} in the hands of {In(House(side))}.", _ => $"The time ran out, and {In(House(side))} was still standing." }, "", side); }

    public static ulong Roll(ConquestWar c) { c.Draws++; return new SplitMix64Rng(c.Seed ^ ((ulong)c.Draws * 0x9E3779B97F4A7C15UL)).State ^ (c.Seed * 31 + (ulong)c.Draws * 0xD1B54A32D192ED03UL); }
    private static void Say(ConquestWar c, string kind, string text, string world = "", int good = -1) => c.Log.Add(new(c.Season, kind, text, world, good));

    /// <summary>The fight that waits is left to those who command it on both sides.</summary>
    public void LeaveIt(ConquestWar c)
    {
        if (c.Fight is not { } x) return; if (x.Stage == "sky") { var s = Stage(c, -1); s.Leave(); SkyDone(c, s.Result()); } else if (x.Stage == "ground") { var b = Draw(c, -1); while (!b.Over) GroundSystem.Tick(b); GroundDone(c, b); }
    }
}
