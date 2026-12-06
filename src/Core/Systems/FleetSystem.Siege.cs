using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>One way to press a siege, as the besieger is shown it (docs/MILITARY.md, "Storm, starve or bribe"): the chance the world falls
/// at the next turn of the year, the sum it comes from in words, what it costs, and why it may not be ordered now (null when it may).</summary>
public sealed record SiegeChoice(string Way, string Label, int Chance, string Sums, string Cost, string? Refusal, bool Ordered, int Manpower = 0, int Credits = 0);

/// <summary>
/// Sieges with choices (docs/MILITARY.md, "Storm, starve or bribe"; the war gamer's W8: "four years of siege, then a single report").
/// A siege is laid as before: a fleet over a world of a house it is at war with, and none of the holder's there; the blockade halves what
/// the world yields and its clock runs to the years its walls are worth. Once it has stood a year, the besieger chooses, each year, how to
/// press it at the next turn of the year:
/// <list type="bullet">
/// <item><b>Starve</b> (the order a siege stands under unless another is given): slow and cheap. The world falls for certain when the clock
/// runs out, and each year before that it may yield sooner: <see cref="StarveYieldPerYear"/> in a hundred for each year the blockade has
/// stood after the first.</item>
/// <item><b>Storm</b>: fast and dear. The fleets over it (hulls × readiness) against its walls (<see cref="StormWallWeight"/> for each year
/// of siege left); manpower for the landings and hulls lost whether it carries or not. A storm thrown back leaves the siege standing.</item>
/// <item><b>Bribe</b>: credits to the holder's governor, by the governor's loyalty and greed and how long the blockade has stood. One
/// purse a siege: refused, it is lost, and talked about.</item>
/// </list>
/// Other houses of the Reach choose by a simple rule (<see cref="NpcSiegeWay"/>); nations beyond the rim starve. A sack (a house raiding a
/// nation) is a season's work and has no choice. The rolls are by hash of the world, the besieger and the year, so a game reloaded agrees.
/// </summary>
public sealed partial class FleetSystem
{
    public const string Starve = "starve", Storm = "storm", Bribe = "bribe";
    public static readonly string[] SiegeWays = { Starve, Storm, Bribe };
    /// <summary>Starving: the chance a year that the world yields before its clock runs out, for each year the blockade has stood after the first.</summary>
    public const int StarveYieldPerYear = 15;
    /// <summary>Storming: what a year of siege left counts as in the walls; the manpower a year of walls asks; readiness a storm costs;
    /// the odds are never under or over these.</summary>
    public const int StormWallWeight = 2, StormManpowerPerWall = 2, StormReadiness = 15, StormMin = 5, StormMax = 95;
    /// <summary>Bribing: the purse (in the books' hundreds) is <see cref="BribeBase"/> and <see cref="BribePerWall"/> for each year of siege
    /// left; the chance is <see cref="BribeStart"/>, half of what the governor's loyalty falls short of a hundred, <see cref="BribePerYear"/>
    /// for each year of blockade, and <see cref="BribeGreed"/> for a grasping governor; never under <see cref="BribeMin"/> or over
    /// <see cref="BribeMax"/>. A governor's loyalty is 50, and half what the governor thinks of the head of the house, and
    /// <see cref="BribeOfTheHouse"/> for one of the house's own. Refused, it costs the besieger <see cref="BribeTalk"/> legitimacy and
    /// <see cref="BribeRegard"/> in what the holder's head thinks of the besieger's.</summary>
    public const int BribeBase = 5, BribePerWall = 3, BribeStart = 20, BribePerYear = 5, BribeGreed = 25, BribeMin = 5, BribeMax = 90, BribeOfTheHouse = 15, BribeTalk = 3, BribeRegard = 10;
    /// <summary>Other houses storm at these odds or better, and buy a governor at these, keeping this much in the treasury after.</summary>
    public const int NpcStormAt = 60, NpcBribeAt = 50, NpcBribeReserve = 10;

    /// <summary>The years of siege left after the next turn of the year has been counted: what a storm or a purse would save.</summary>
    public static int WallsLeft(Siege s) => Math.Max(0, s.Required - s.Turns - 1);

    // ---------------- the reckoning, by the walls left and the years stood, so the step and the screen read the same sums ----------------

    /// <summary>The fleets of the besieger over the world that could storm it: in commission, not under way.</summary>
    private static IEnumerable<Fleet> Stormers(World w, Holding h, string besieger) =>
        w.Fleets.Values.Where(f => f.OwnerId == besieger && !f.Moving && !f.LaidUp && !f.IsAway && f.SystemId == h.SystemId && f.Strength > 0).OrderBy(f => f.Id, StringComparer.Ordinal);
    /// <summary>The storm's odds: the fleets' weight (hulls × readiness) against the walls'. Its parts, for the sum shown.</summary>
    public static (int hulls, int readiness, double attack, int guard, int chance) StormOdds(World w, Holding h, string besieger, int walls)
    {
        var fleets = Stormers(w, h, besieger).ToList(); int hulls = fleets.Sum(f => f.Strength);
        double attack = fleets.Sum(f => f.Strength * f.Readiness / 100.0); int guard = (int)Math.Round(StormWallWeight * Math.Max(1, walls) * (1 + GreatWorks.FortressPct(w, h.SystemId) / 100.0));   // a fortress's walls count more (GreatWorks)
        int readiness = hulls == 0 ? 0 : (int)Math.Round(100 * attack / hulls);
        int chance = attack <= 0 ? 0 : Math.Clamp((int)Math.Round(100 * attack / (attack + guard)), StormMin, StormMax);
        return (hulls, readiness, attack, guard, chance);
    }
    public static int StormManpower(int walls) => StormManpowerPerWall * Math.Max(1, walls);
    /// <summary>Hulls a storm costs: one for every two years of walls if it carries, one for every year if it is thrown back; never the last hull.</summary>
    public static int StormLoss(int walls, bool carried, int hulls) => Math.Min(Math.Max(0, hulls - 1), carried ? walls / 2 : Math.Max(1, walls));

    /// <summary>Who holds the world for its house, as a bribe sees it: its governor, or (with none) the commander of its garrison, nobody
    /// named. <c>never</c> says why no purse would be taken, or is null.</summary>
    public static (Character? who, int loyalty, bool greedy, string? never) Governor(World w, Holding h)
    {
        var holder = w.House(h.OwnerId); var head = holder != null ? Economy.HeadOf(w, holder) : null;
        var gov = w.Char(h.GovernorId) is { Alive: true } g ? g : null;
        if (gov == null) return (null, 50, false, null);
        if (head != null && gov.Id == head.Id) return (gov, 100, false, $"{gov.Name} governs it in person, as head of {holder!.Name}, and will not sell {Pronoun.His(gov)} own house's world");
        if (gov.NatureTraits.Contains("Honorable") || gov.NatureTraits.Contains("Just")) return (gov, 100, false, $"{gov.Name}, its governor, is upright and would not take a purse");
        int disp = head != null ? w.GetRelationship(gov.Id, head.Id)?.Disposition ?? 0 : 0;
        int loyalty = Math.Clamp(50 + disp / 2 + (gov.HouseId == h.OwnerId ? BribeOfTheHouse : 0), 0, 100);
        bool greedy = gov.AptitudeTraits.Contains("Greedy") || gov.Ambition == "amass_a_fortune" || ForeignGoldSystem.ForSale(gov);
        return (gov, loyalty, greedy, null);
    }
    public static int BribePrice(int walls) => BribeBase + BribePerWall * Math.Max(1, walls);
    public static int BribeChance(int loyalty, bool greedy, int yearsStood) => Math.Clamp(BribeStart + (100 - loyalty) / 2 + BribePerYear * yearsStood + (greedy ? BribeGreed : 0), BribeMin, BribeMax);
    /// <summary>The chance a starved world yields at a turn of the year on which the blockade has stood <paramref name="yearsStood"/> years.</summary>
    public static int StarveChance(Siege s, int yearsStood) => yearsStood >= s.Required ? 100 : Math.Clamp(StarveYieldPerYear * (yearsStood - 1), 0, 100);

    // ---------------- what the besieger is shown ----------------

    /// <summary>The three ways to press a siege the house lays, as the world's card and the fleet card show them: the chance at the next turn
    /// of the year, the sum in words, the cost, and why one may not be ordered. Empty when the house is not besieging the world.</summary>
    public List<SiegeChoice> SiegeChoices(World w, Holding h, string houseId)
    {
        var list = new List<SiegeChoice>();
        if (!w.Sieges.TryGetValue(h.Id, out var s) || s.BesiegerId != houseId || NationSystem.Sacks(w, h, houseId)) return list;
        var house = w.House(houseId); if (house == null) return list;
        int walls = WallsLeft(s), stood = s.Turns + 1; string way = s.Way.Length == 0 ? Starve : s.Way;
        bool falls = walls <= 0; string fallsSays = $"it falls to the blockade when the year turns: {s.Turns} of {s.Required} years are spent";
        // starve
        int starve = StarveChance(s, stood);
        string starveSums = falls ? $"Its stores are spent: {s.Turns} of {s.Required} years are counted, and the next is the last. It falls when the year turns."
            : $"The clock: {s.Turns} of {s.Required} years spent, and it falls for certain in {Counted.Years(s.Required - s.Turns)}. Before that it may yield: {StarveYieldPerYear} in 100 for each year the blockade has stood after the first, so {starve} in 100 at the next turn of the year ({stood} {(stood == 1 ? "year" : "years")} stood).";
        list.Add(new SiegeChoice(Starve, "Starve it", starve, starveSums, "Nothing but the fleet's keep. The world sends out half its yield while the blockade holds.", null, way == Starve));
        // storm
        var (hulls, ready, attack, guard, storm) = StormOdds(w, h, houseId, walls);
        int men = StormManpower(walls), won = StormLoss(walls, true, hulls), lost = StormLoss(walls, false, hulls);
        string? stormNo = falls ? fallsSays : hulls == 0 ? "no fleet of yours over it has crews to land" : house.Treasury.Manpower < men ? $"a storm wants {men} manpower for the landings, and the house has {house.Treasury.Manpower}" : null;
        // the last storm, and what it left: the sums below are of the fleets as they stand after it (round 1, D-25)
        string last = s.LastStormTurn > 0 ? $"The last storm, in year {Math.Max(1, s.LastStormTurn - 1)}, was thrown back at {s.LastStormChance} in 100: {Counted.Hulls(s.LastStormHulls)} made it, {s.LastStormLost} {(s.LastStormLost == 1 ? "was" : "were")} lost, and the rest came back {StormReadiness} the less ready. Now: " : "";
        string stormSums = last + $"Your fleets over it: {Counted.Hulls(hulls)} at readiness {ready}, counting {attack:0.#}. Its walls: {Counted.Years(Math.Max(1, walls))} of siege left, at {StormWallWeight} each, {guard}. "
            + $"{attack:0.#} against {guard}: {storm} in 100 (never under {StormMin} or over {StormMax}). Thrown back, the siege stands, its years are kept, and the blockade's own chance still holds.";
        string stormCost = $"{men} manpower ({StormManpowerPerWall} for each year of walls); {Counted.Hulls(won)} if it carries, {Counted.Hulls(lost)} if it is thrown back; readiness −{StormReadiness}.";
        list.Add(new SiegeChoice(Storm, "Storm it", stormNo == null && !falls ? storm : 0, stormSums, stormCost, stormNo, way == Storm, Manpower: men));
        // bribe
        var (gov, loyalty, greedy, never) = Governor(w, h); int price = BribePrice(walls), bribe = BribeChance(loyalty, greedy, stood);
        string whom = gov != null ? $"{gov.Name}, its governor" : "the commander of its garrison (it has no governor)";
        string? bribeNo = falls ? fallsSays : never ?? (s.BribeRefused ? "its governor has refused one purse in this siege: nobody will carry another" : house.Treasury.Credits < price ? $"the purse is {Money.Credits(price)}, and the treasury holds {Money.Held(house.Treasury)}" : null);
        string bribeSums = never != null ? Cap(never) + "." : $"{Cap(whom)}: loyalty {loyalty} (50, and half what {(gov != null ? Pronoun.He(gov) : "they")} {(gov != null ? Pronoun.Verb(gov, "think", "thinks") : "think")} of the head of the house{(gov != null && gov.HouseId == h.OwnerId ? $", and {BribeOfTheHouse} for one of the house" : "")}). "
            + $"{BribeStart}, and half of {100 - loyalty} for what the loyalty falls short of 100, and {BribePerYear} for each of {Counted.Years(stood)} of blockade{(greedy ? $", and {BribeGreed} for a grasping nature" : "")}: {bribe} in 100 (never over {BribeMax}).";
        string bribeCost = $"{Money.Credits(price)} ({Money.Show(BribeBase)}, and {Money.Show(BribePerWall)} for each year of walls), paid whether it is taken or not. Refused, it is talked about: legitimacy −{BribeTalk}, and the holder's head thinks −{BribeRegard} of you.";
        list.Add(new SiegeChoice(Bribe, "Buy the governor", bribeNo == null ? bribe : 0, bribeSums, bribeCost, bribeNo, way == Bribe, Credits: price));
        return list;
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Why the house may not order this way for the siege of this world now, or null.</summary>
    public string? SiegeOrderRefusal(World w, Holding? h, string houseId, string way)
    {
        if (h == null) return "no such world";
        if (!SiegeWays.Contains(way)) return "no such way";
        if (!w.Sieges.TryGetValue(h.Id, out var s) || s.BesiegerId != houseId) return $"your house is not besieging {h.Name}";
        if (NationSystem.Sacks(w, h, houseId)) return "a sack is a season's work: the fleet takes what it can carry and goes home";
        if (w.Joined.FirstOrDefault(b => b.SystemId == h.SystemId) is { } joined) return $"a battle is joined at {joined.Place}: fight it first";   // no siege moves where a battle waits (docs/MILITARY.md, "A battle in three rounds")
        var choice = SiegeChoices(w, h, houseId).FirstOrDefault(c => c.Way == way);
        if (choice == null) return "no such way";
        if ((s.Way.Length == 0 ? Starve : s.Way) == way) return way == Starve ? "the blockade is already the order" : "that is already the order for the turn of the year";
        return choice.Refusal;
    }

    // ---------------- the year: called from ResolveConquests once the siege's year is counted ----------------

    /// <summary>The siege's year, once its clock is moved: the way it is pressed this year (the order the player gave, or the rule for other
    /// houses), tried. True if the world falls now; the caller then takes it as it takes one starved out. The order is spent.</summary>
    private bool SiegeYear(World w, Holding h, Siege s, string? player)
    {
        string way = s.BesiegerId == player ? (s.Way.Length == 0 ? Starve : s.Way) : NpcSiegeWay(w, h, s);
        int ordered = s.BesiegerId == player ? s.OrderedChance : 0, orderedHulls = s.OrderedHulls;
        s.Way = ""; s.OrderedChance = 0; s.OrderedHulls = 0;
        int walls = Math.Max(0, s.Required - s.Turns), stood = s.Turns;
        if (walls <= 0) return true;   // the clock ran out: the caller takes it
        var besieger = w.House(s.BesiegerId); string bn = besieger?.Name ?? s.BesiegerId, holder = w.House(h.OwnerId)?.Name ?? h.OwnerId;
        bool mine = s.BesiegerId == player, theirs = h.OwnerId == player;
        // what the order came to, told once with what the blockade did after it (round 1, D-26: "I ordered Storm it; the world yielded to
        // your blockade, at 30 in 100")
        string? told = null; string toldTone = "warn";
        if (way == Storm && besieger != null)
        {
            var (hulls, _, _, _, now) = StormOdds(w, h, s.BesiegerId, walls); int men = StormManpower(walls);
            // the figure shown when the order was given is the figure rolled, while the same hulls make the storm; if hulls were lost or
            // came since, the figure is reckoned again and the report says why it changed (round 1, D-24)
            int chance = ordered > 0 && hulls == orderedHulls ? ordered : now;
            string changed = ordered > 0 && chance != ordered ? $" (it was {ordered} in 100 when the order was given, with {Counted.Hulls(orderedHulls)} over it; {hulls} made it)" : "";
            if (hulls == 0 || besieger.Treasury.Manpower < men)
            {
                if (mine) told = $"The storm of {h.Name} was not made: {(hulls == 0 ? "no fleet of yours over it had crews to land" : $"it wanted {men} manpower and the house had {besieger.Treasury.Manpower}")}.";
            }
            else
            {
                besieger.Treasury.Manpower -= men;
                int roll = SiegeRoll(w, h, s, Storm); bool carried = roll < chance;
                int loss = StormLoss(walls, carried, hulls); LoseHulls(w, s.BesiegerId, h.SystemId, loss);
                foreach (var f in Stormers(w, h, s.BesiegerId)) { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - StormReadiness); ReadinessBook.Note(w, f, ReadinessBook.StormOf(h.Name), was); }
                w.WorldCounters[carried ? StormsCarriedCounter : StormsFailedCounter] = w.Counter(carried ? StormsCarriedCounter : StormsFailedCounter) + 1;
                if (carried)
                {
                    w.Log($"{bn} storms {h.Name} and carries it, for {men} manpower and {Counted.HullsLost(loss)}.");
                    if (mine) w.Tell("good", $"{h.Name} is stormed and carried, at {chance} in 100{changed}: it cost {men} manpower and {Counted.HullsLost(loss)}.", "galaxy:" + h.SystemId, h.Id);
                    else if (theirs) w.Tell("warn", $"{bn} has stormed {h.Name} and carried it.", "galaxy:" + h.SystemId, h.Id);
                    return true;
                }
                s.StormsFailed += 1;
                s.LastStormTurn = w.Turn; s.LastStormChance = chance; s.LastStormHulls = hulls; s.LastStormLost = loss;   // what the sums say after it (D-25)
                w.Log($"{bn} storms {h.Name} and is thrown back from its walls, with {Counted.Hulls(loss)} lost. The blockade goes on.");
                if (mine) told = $"The storm of {h.Name} is thrown back, at {chance} in 100{changed}: it cost {men} manpower and {Counted.Hulls(loss)}, and the rest are {StormReadiness} the less ready.";
                else if (theirs) w.Tell("good", $"{bn} stormed {h.Name}, and was thrown back from its walls with {Counted.Hulls(loss)} lost. The siege goes on.", "galaxy:" + h.SystemId, h.Id);
            }
        }
        else if (way == Bribe && besieger != null)
        {
            var (gov, loyalty, greedy, never) = Governor(w, h); int price = BribePrice(walls);
            if (never != null || s.BribeRefused || besieger.Treasury.Credits < price)
            {
                if (mine) told = $"No purse went to {h.Name}: {(never ?? (s.BribeRefused ? "its governor has refused one already" : $"it was {Money.Credits(price)}, and the treasury could not pay it"))}.";
            }
            else
            {
                besieger.Treasury.Credits -= price;
                int chance = ordered > 0 ? ordered : BribeChance(loyalty, greedy, stood), roll = SiegeRoll(w, h, s, Bribe); bool taken = roll < chance;   // the figure shown is the figure rolled (D-24)
                string whom = gov != null ? gov.Name : "the commander of its garrison";
                w.WorldCounters[taken ? BribesTakenCounter : BribesRefusedCounter] = w.Counter(taken ? BribesTakenCounter : BribesRefusedCounter) + 1;
                if (taken)
                {
                    if (gov != null) h.GovernorId = "";   // the governor goes with the purse
                    w.Log($"{whom} takes {Counted.Whose(bn)} purse and opens {h.Name} to it.");
                    if (mine) w.Tell("good", $"{Cap(whom)} took your purse of {Money.Credits(price)}, at {chance} in 100, and has opened {h.Name} to your fleet.", "galaxy:" + h.SystemId, h.Id);
                    else if (theirs) w.Tell("warn", $"{Cap(whom)} has sold {h.Name} to {bn} and opened it to {Counted.Whose(bn)} fleet.", "galaxy:" + h.SystemId, h.Id);
                    return true;
                }
                s.BribeRefused = true;
                LegitimacyBook.Move(w, besieger, -BribeTalk, LegitimacyBook.Scandal, $"A purse offered to the governor of {h.Name}, and refused");
                if (Economy.HeadOf(w, besieger) is { } bh && w.House(h.OwnerId) is { } hh && Economy.HeadOf(w, hh) is { } holderHead) RegardBook.Move(w, holderHead.Id, bh.Id, -BribeRegard, RegardBook.War);
                w.Log($"{bn} offers {whom} a purse to open {h.Name}, and it is refused. It is talked about.");
                if (mine) told = $"{Cap(whom)} refused your purse of {Money.Credits(price)} (it was {chance} in 100), and has let it be known. Legitimacy −{BribeTalk}; the head of {holder} thinks −{BribeRegard} of you.";
                else if (theirs) w.Tell("good", $"{bn} offered {whom} a purse to open {h.Name}, and was refused. The siege goes on.", "galaxy:" + h.SystemId, h.Id);
            }
        }
        // the blockade: it may yield before the clock runs out
        int starve = StarveChance(s, stood);
        if (starve > 0 && SiegeRoll(w, h, s, Starve) < starve)
        {
            w.WorldCounters[StarvedOutCounter] = w.Counter(StarvedOutCounter) + 1;
            w.Log($"{h.Name}, starved by {Counted.Whose(bn)} blockade, yields before its stores are spent.");
            if (mine) w.Tell("good", (told != null ? told + " But the blockade held: " : "") + $"{h.Name} has yielded to your blockade, at {starve} in 100, with {Counted.Years(walls)} of siege still to run.", "galaxy:" + h.SystemId, h.Id);
            return true;
        }
        if (told != null) w.Tell(toldTone, told + $" The blockade goes on: the siege stands at {s.Turns} of {s.Required} years.", "galaxy:" + h.SystemId, h.Id);
        return false;
    }
    public const string StormsCarriedCounter = "storms_carried", StormsFailedCounter = "storms_failed", BribesTakenCounter = "siege_bribes_taken", BribesRefusedCounter = "siege_bribes_refused", StarvedOutCounter = "sieges_starved_out";

    /// <summary>How another house presses a siege it has laid a year (the rule of docs/MILITARY.md): it storms at <see cref="NpcStormAt"/> in a
    /// hundred or better with the manpower in hand; else it buys the governor at <see cref="NpcBribeAt"/> or better if the purse leaves it
    /// <see cref="NpcBribeReserve"/> in hand; else it starves the world. A nation beyond the rim starves it.</summary>
    public static string NpcSiegeWay(World w, Holding h, Siege s)
    {
        var house = w.House(s.BesiegerId); if (house == null || s.Turns < 2) return Starve;
        if (!w.OfTheReach(s.BesiegerId) && w.NationOfHouse(s.BesiegerId)?.InvasionTarget != h.Id) return Starve;   // a host from beyond starves a world out, but an invasion's host storms the world it came for (docs/BEYOND.md, "Invasions")
        int walls = Math.Max(0, s.Required - s.Turns); if (walls <= 0) return Starve;
        var (hulls, _, _, _, storm) = StormOdds(w, h, s.BesiegerId, walls);
        if (hulls >= 3 && storm >= NpcStormAt && house.Treasury.Manpower >= StormManpower(walls)) return Storm;
        var (_, loyalty, greedy, never) = Governor(w, h);
        if (never == null && !s.BribeRefused && BribeChance(loyalty, greedy, s.Turns) >= NpcBribeAt && house.Treasury.Credits >= BribePrice(walls) + NpcBribeReserve) return Bribe;
        return Starve;
    }

    /// <summary>A roll of 0 to 99 for this siege's year and way, by hash: the same world, besieger and year give the same roll.</summary>
    private static int SiegeRoll(World w, Holding h, Siege s, string way)
    {
        uint x = 2166136261; foreach (var ch in $"siege:{way}:{h.Id}:{s.BesiegerId}:{w.Turn}:{s.Required}") x = (x ^ ch) * 16777619;
        x ^= x >> 15; x *= 2246822519; x ^= x >> 13;
        return (int)(x % 100);
    }

    /// <summary>Hulls lost under the walls: screen-first, the most numerous class of the largest fleet over the world first.</summary>
    private static void LoseHulls(World w, string houseId, string systemId, int losses)
    {
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && !f.LaidUp && f.SystemId == systemId).ToList();
        while (losses > 0 && fleets.Any(f => f.Strength > 0))
        {
            var f = fleets.Where(f => f.Strength > 0).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
            if (f.Ships.Count > 0)
            {
                var cls = f.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key;
                f.Ships[cls] -= 1; if (f.Ships[cls] == 0) f.Ships.Remove(cls); f.Recount(); if (f.Ships.Count == 0) f.Strength = 0;
            }
            else f.Strength -= 1;
            losses -= 1;
        }
        foreach (var f in fleets.Where(f => f.Strength <= 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList()) { w.Fleets.Remove(f.Id); w.Intel.Remove(f.Id); w.Log($"{f.Name} is lost under the walls."); }
    }
}
