using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>
/// An expedition beyond the Reach in a time of peace (docs/MILITARY.md, "Expeditions"; the persona playtest: "Some military use for
/// 15,000 credits at peace"). The house fits out ships and sends them past the marches for a year: <see cref="Credits"/> and
/// <see cref="Fuel"/> helium-3 now. They come home as the next year opens with one of three things, by a hash of the house and the year:
/// a find (<see cref="FindExotics"/> exotics and <see cref="FindRareEarths"/> rare earths, and glory), a client (the nation they reached
/// thinks <see cref="ClientRegard"/> better of the Reach, and its ruler of the house), or charts and nothing else (a little glory). Only
/// while the Reach is at peace abroad and the house at war with no one; one at a time.
/// </summary>
public sealed class SendVoyageCommand : ICommand
{
    public const int Credits = 60, Fuel = 10, FindExotics = 4, FindRareEarths = 6, ClientRegard = 15, FindPct = 40, ClientPct = 30;
    public static string Key(string houseId) => "voyage:" + houseId;
    public SendVoyageCommand(string actorId) => ActorId = actorId;
    public string ActorId { get; }
    public string Describe() => "send an expedition beyond the Reach";
    public string Said(World w) => "Send an expedition beyond the Reach";
    public static int Away(World w, string houseId) => w.Counter(Key(houseId));
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null || World.Outsider(house.Id)) return "no house to send it";
        if (Away(w, house.Id) > w.Turn) return $"one is away already: it comes home in year {Away(w, house.Id)}";
        if (w.Nations.Any(n => n.AtWar)) return "only in a time of peace beyond the Reach";
        if (w.Wars.Any(x => x.Involves(house.Id))) return "only while your house is at war with no one";
        if (house.Treasury.Credits < Credits || house.Treasury.Helium3 < Fuel) return $"needs {Money.Credits(Credits)} and {Fuel} helium-3";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var house = w.House(w.Char(ActorId)!.HouseId)!;
        house.Treasury.Credits -= Credits; house.Treasury.Helium3 -= Fuel; w.WorldCounters[Key(house.Id)] = w.Turn + 1;
        w.Log($"{house.Name} sends an expedition beyond the Reach.");
    }

    /// <summary>What comes home this year: "find", "client" or "charts", by a hash of the house and the year it sailed.</summary>
    public static string Outcome(string houseId, int sailed)
    {
        uint h = 2166136261; foreach (var ch in $"{houseId}:voyage:{sailed}") h = (h ^ ch) * 16777619;
        int roll = (int)(h % 100); return roll < FindPct ? "find" : roll < FindPct + ClientPct ? "client" : "charts";
    }

    /// <summary>As each year opens: the expeditions due home come home, and what they found is the house's.</summary>
    public static void Return(World w, NationCatalog nations)
    {
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith("voyage:")).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            if (w.WorldCounters[key] != w.Turn) continue;
            string houseId = key["voyage:".Length..]; var house = w.House(houseId); w.WorldCounters.Remove(key); if (house == null) continue;
            string what = Outcome(houseId, w.Turn - 1); bool mine = houseId == w.Protagonist?.HouseId; string said;
            var open = w.Nations.Where(n => !n.AtWar).OrderBy(n => n.Id, StringComparer.Ordinal).ToList();
            uint nh = 2166136261; foreach (var ch in $"{houseId}:landfall:{w.Turn}") nh = (nh ^ ch) * 16777619;
            var nation = open.Count == 0 ? null : open[(int)(nh % (uint)open.Count)];
            if (what == "find")
            {
                house.Treasury.Exotics += FindExotics; house.Treasury.RareEarths += FindRareEarths; house.Glory += 2;
                said = $"comes home with a find: {FindExotics} exotics and {FindRareEarths} rare earths from a world nobody holds";
            }
            else if (what == "client" && nation != null)
            {
                nation.Disposition = Math.Clamp(nation.Disposition + ClientRegard, -100, 100); house.Glory += 1;
                said = $"comes home from {Counted.Mid(nations.Def(nation.Id)?.Name ?? nation.Id)} with its goodwill: it thinks {ClientRegard} better of the Reach";
            }
            else { house.Glory += 1; said = "comes home with charts of the dark past the marches, and nothing else"; }
            w.Log($"{house.Name}'s expedition {said}.");
            if (mine) w.Tell(what == "charts" ? "info" : "good", $"Your expedition {said}.", "house:ledger");
        }
    }
}
