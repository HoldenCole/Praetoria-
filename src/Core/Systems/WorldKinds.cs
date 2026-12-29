using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Worlds of more kinds (docs/WORLD_KINDS.md). One world in three or so is not like the others: it keeps one face to its sun, or wears a ring, or has no dry land, or is hollow, or takes thirty years to go through
/// one of its own, or is glass from pole to pole. Each has a look on the map, a thing that it makes well for whoever holds it, and a thing that goes wrong there, once in a while, and waits to be seen to.
/// Which a world is follows from its name on the charts alone, so it is the same in every saga on the same map. RNG-free.
/// </summary>
public static class WorldKinds
{
    /// <summary>A kind: what it is called, what is said of it, what it yields a year, and what goes wrong there.</summary>
    public sealed record Kind(string Id, string Name, string Icon, string Says, string Makes, Resources Yield, string Wrong, string WrongSays, string Mend, string Use, string[] Classes);
    public static readonly Kind[] All =
    {
        new("tidelocked", "One face to the sun", "sundial", "It has never turned. One side is always noon and the other always midnight, and everybody lives in the ring of evening between them.", "The noon side smelts for nothing", new Resources { Materials = 2 },
            "The evening is moving", "The ring of evening has begun to creep towards the noon side, and streets that were cool are not.", "Move the streets after it", "Sell the hot ground to the smelters", new[] { "terran", "arid", "barren", "forge" }),
        new("ringed", "A ringed world", "ringed-planet", "There is a ring round it, of ice and broken moons, and on a clear night one can read by it.", "The ring is ore that nobody has to dig", new Resources { RareEarths = 1 },
            "The ring is coming down", "Pieces of the ring have begun to fall, small ones so far, and mostly at night.", "Put guns up, and break them small", "Pay by the ton for whatever lands", new[] { "terran", "ocean", "frozen", "gas" }),
        new("drowned", "A drowned world", "cargo-crate", "There is no dry land on it at all. The towns stand on legs or hang from floats, and nobody there has ever seen a hill.", "What grows in it cures a dozen things", new Resources { Credits = 3 },
            "The tide has not gone out", "The tide came in at the usual hour a month ago, and has not gone out.", "Lengthen the legs of the towns", "Farm the new water while it is there", new[] { "ocean" }),
        new("hollowed", "A hollow world", "mining_belt", "It was mined for so long, by people nobody remembers, that there is more of it inside than out. Some of it has streets.", "The old workings are roofed already", new Resources { Materials = 3 },
            "The deep levels have gone quiet", "Nothing has been heard for a month from the lowest levels, and the lift comes up empty.", "Send a party down with a long rope", "Seal the levels, and sell what is above them", new[] { "forge", "barren", "gas" }),
        new("slow", "A world of long years", "hourglass", "Its year is thirty of ours. Someone born there in the spring may be old before the leaves fall.", "It can keep seed that nowhere else can", new Resources { Credits = 2, Manpower = 1 },
            "The long winter has begun", "The leaves have started to come down, and nobody alive there has seen that before.", "Fill the barns, and teach them to skate", "Let the young ones go for soldiers", new[] { "terran", "frozen" }),
        new("glass", "A glass world", "exotics", "Something burned it, a long time ago, all at once. The deserts are glass from one pole to the other, and they ring when the wind is up.", "Every lens in the Reach begins there", new Resources { Credits = 3 },
            "The glass has begun to break", "A crack has started at one of the poles. It is as wide as a street, and it can be heard three days before it arrives.", "Cut a trench across its path", "Sell the pieces, which are very fine", new[] { "arid", "barren" }),
    };
    public static readonly string[] Acts = { "mend", "move", "use", "leave" }, Facts = { "world_name", "world_kind", "world_wrong", "world_years" };
    /// <summary>Of a hundred worlds, how many are of an uncommon kind; how long one is quiet after a trouble; how often one comes after that; how long it lasts if nobody does anything.</summary>
    public const int InHundred = 33, Quiet = 8, OneIn = 5, Lasts = 4, MendCost = 8, MoveMen = 2, UseCredits = 6;
    private static readonly Dictionary<string, Kind> ById = All.ToDictionary(k => k.Id);

    /// <summary>What kind of world a system's is, or null for one like the rest. Never the capital's, and none on the small map as it was first drawn, before the open country is laid round it for a saga (UnlitSystem.Open).</summary>
    public static Kind? Of(World w, string systemId) => w.Galaxy is { } g && g.System(systemId) is { } s && systemId != g.Capital && w.Unlit != null ? Of(s) : null;
    public static Kind? Of(StarSystem s)
    {
        uint h = Deeds.Hash("kind:" + s.Id); if (h % 100 >= InHundred) return null; var fit = All.Where(k => k.Classes.Contains(s.PlanetClass)).ToArray(); return fit.Length == 0 ? null : fit[h / 100 % (uint)fit.Length];
    }
    public static WorldTrouble? Trouble(World w, string holdingId) => w.WorldTroubles.FirstOrDefault(t => t.HoldingId == holdingId && Ours(w, t));
    /// <summary>A world sold or lost since is somebody else's trouble.</summary>
    private static bool Ours(World w, WorldTrouble t) => w.Protagonist is { } p && w.Holding(t.HoldingId)?.OwnerId == p.HouseId;
    /// <summary>The trouble a report is of: the newest of the player's.</summary>
    private static WorldTrouble? Asked(World w, string target = "") => target.Length > 0 ? Trouble(w, target) : w.WorldTroubles.Where(t => Ours(w, t)).OrderByDescending(t => t.Since).ThenBy(t => t.HoldingId, StringComparer.Ordinal).FirstOrDefault();

    public static void Tick(World w)
    {
        if (Deeds.Mine(w) is not { } mine) return;
        foreach (var t in w.WorldTroubles.ToList())
        {
            if (w.Holding(t.HoldingId) is not { } h || h.OwnerId != mine.Id) { End(w, t); continue; }
            if (w.Turn <= t.Since) continue;
            h.Prosperity = Math.Max(0, h.Prosperity - 5); h.Unrest = Math.Min(100, h.Unrest + 3);
            if (w.Turn - t.Since < Lasts) continue;
            h.Population = Math.Max(1, h.Population * 9 / 10); End(w, t); w.Log($"The trouble on {h.Name} went on for {Counted.Of(Lasts, "year")}, and nobody came. Then it was over, and one in ten of its people had gone."); w.Tell("warn", $"One in ten has left {h.Name}, where nothing was done", "galaxy:" + h.SystemId);
        }
        if (w.Turn < 3 || w.WorldTroubles.Count > 0) return;
        foreach (var h in w.HoldingsOf(mine.Id).Where(h => h.IsPlanet && !h.InRebellion).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (Of(w, h.SystemId) is not { } k || w.Counter("kind_last:" + h.Id) is > 0 and var last && w.Turn - last < Quiet || Deeds.Roll(w, "wrong" + h.Id) % OneIn != 0) continue;
            w.WorldCounters["kind_last:" + h.Id] = w.Turn; w.WorldTroubles.Add(new WorldTrouble { HoldingId = h.Id, Kind = k.Id, Since = w.Turn }); Deeds.LowerAll(w, "stirs_world"); Deeds.Mark(w, "stirs_world:" + k.Id);
            w.Log($"{k.Wrong} on {h.Name}. {k.WrongSays}"); w.Tell("warn", $"{h.Name}: {Low(k.Wrong)}", "galaxy:" + h.SystemId); return;
        }
    }
    private static string Low(string s) => char.ToLowerInvariant(s[0]) + s[1..];
    private static void End(World w, WorldTrouble t) { w.WorldTroubles.Remove(t); Deeds.LowerAll(w, "stirs_world:" + t.Kind); }

    /// <summary>What the uncommon worlds of a house bring it a year, a line for each. Nothing from one with a trouble on it.</summary>
    public static IEnumerable<(string Source, Resources Delta)> Lines(World w, string houseId)
    {
        foreach (var h in w.HoldingsOf(houseId).Where(h => h.IsPlanet && !h.InRebellion).OrderBy(h => h.Id, StringComparer.Ordinal))
            if (Of(w, h.SystemId) is { } k && Trouble(w, h.Id) == null) yield return ($"{h.Name}, {Low(k.Name)}", k.Yield.Clone());
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (Asked(w, target) is not { } t || w.Holding(t.HoldingId) is not { } h || Deeds.Mine(w) is not { } house || h.OwnerId != house.Id) return null; var k = ById[t.Kind]; string line = Low(k.Wrong);
        switch (act)
        {
            case "mend": return new Doing { Label = k.Mend, Icon = "gears", Credits = MendCost, Words = "it is over, the world yields again, and its prosperity rises by 5", Chip = "Seen to", Said = $"see to {h.Name}",
                Act = () => { End(w, t); h.Prosperity = Math.Min(100, h.Prosperity + 5); h.Unrest = Math.Max(0, h.Unrest - 5); w.Log($"{house.Name} spent {Money.Credits(MendCost)} on {h.Name}, where {line}, and it was put right."); } };
            case "move": return new Doing { Label = "Move the people for a while", Icon = "population", Manpower = MoveMen, Words = "it is over, nobody is lost, and its prosperity falls by 8", Chip = "−8 prosperity", Good = false, Said = $"move the people of {h.Name}",
                Act = () => { End(w, t); h.Prosperity = Math.Max(0, h.Prosperity - 8); w.Log($"The people of {h.Name}, where {line}, were moved until it had passed. Most of them went back."); } };
            case "use": return new Doing { Label = k.Use, Icon = "coins-pile", Good = false, Words = $"{Money.Credits(UseCredits)}, and its unrest rises by 12", Chip = "+" + Money.Show(UseCredits), Said = $"make what can be made of it on {h.Name}",
                Act = () => { End(w, t); house.Treasury.Credits += UseCredits; TurnStages.Note(w, house, $"Made out of the trouble on {h.Name}", UseCredits); h.Unrest = Math.Min(100, h.Unrest + 12); w.Log($"{house.Name} made {Money.Credits(UseCredits)} out of the trouble on {h.Name}. The people there were asked what they thought of that, afterwards."); } };
            case "leave": return new Doing { Label = "Leave it to pass", Icon = "hourglass", Good = false, Words = $"it goes on for {Counted.Of(Math.Max(1, Lasts - (w.Turn - t.Since)), "year")}, and one in ten of the people leave at the end of it", Chip = "It goes on", Said = "leave it to pass" };
        }
        return null;
    }
    public static string? Fact(World w, string key)
    {
        if (Asked(w) is not { } t || w.Holding(t.HoldingId) is not { } h) return ""; var k = ById[t.Kind];
        return key switch { "world_name" => h.Name, "world_kind" => Low(k.Name), "world_wrong" => k.WrongSays, "world_years" => Counted.Of(Lasts, "year"), _ => "" };
    }
}
