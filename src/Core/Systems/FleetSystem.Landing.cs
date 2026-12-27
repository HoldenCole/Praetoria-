using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A storm fought on the ground (docs/GROUND.md, "A landing in the war"). A storm of a world that the player's house makes, or has made against it, is drawn up as the year turns and
/// waits: the player may lead it, company by company, or leave it to whoever has been named to. Both are the same battle (<see cref="GroundSystem"/>), and its odds are the storm's
/// own: the garrison is made as strong as the walls were reckoned to be, and who leads, and what the companies have been through, move the figure from there. Between two other houses, and
/// where the player has their battles fought for them, a storm is a roll, as it always was.
/// </summary>
public sealed partial class FleetSystem
{
    /// <summary>What is written for landings, and the ground they are fought over. Empty, no storm waits.</summary>
    public LandingCatalog Landings { get; set; } = LandingCatalog.Empty;

    /// <summary>What a surgeon's party costs (in the books' hundreds), and the shares of the fallen who are only hurt: as in a war by itself (ConquestSystem.GroundDone).</summary>
    public const int SurgeonsCost = 3; private const double HurtWon = .4, HurtLost = .2, HurtSurgeons = .25;
    /// <summary>A company under this many men is struck off.</summary>
    private const int LeastCompany = 15;

    public static Landing? LandingAt(World w, string holdingId) => w.Landings.FirstOrDefault(l => l.HoldingId == holdingId);
    public static Landing? LandingOf(World w, string id) => w.Landings.FirstOrDefault(l => l.Id == id);

    private bool LandingWaits(World w, Holding h, Siege s, string? player) =>
        HandBattles && Landings.Ready && player != null && h.IsPlanet && (s.BesiegerId == player || h.OwnerId == player) && !TutorialSystem.Running(w);

    /// <summary>The kind of ground a world is fought over.</summary>
    public static string GroundOf(Holding h) => h.Specialization switch
    {
        "forge_world" or "mining_belt" or "orbital_yard" or "belt_claim" => "forge", "agri_world" or "frontier_colony" => "farm", "research_station" or "fortress" => "ice", _ => "city"
    };

    private static ulong SeedOf(string of) { ulong x = 14695981039346656037; foreach (char ch in of) x = (x ^ ch) * 1099511628211; x ^= x >> 31; return x * 0x9E3779B97F4A7C15UL; }

    // ---------------- drawn up ----------------

    private void DrawLanding(World w, Holding h, Siege s, int walls, int chance, int hulls, int men, string changed, string player)
    {
        ulong seed = SeedOf($"landing:{h.Id}:{s.BesiegerId}:{w.Turn}:{w.RngState}");
        var l = new Landing
        {
            Id = $"{w.Turn}:{h.Id}", Turn = w.Turn, HoldingId = h.Id, Place = h.Name, BesiegerId = s.BesiegerId, HolderId = h.OwnerId, HandOf = player, Seed = seed, Chance = chance, Walls = walls, Hulls = hulls,
            Manpower = men, Changed = changed, Ground = GroundOf(h), Mirror = SeedOf("mirror:" + h.Id) % 2 == 0, Walled = h.Specialization == "fortress" || GreatWorks.FortressPct(w, h.SystemId) > 0 ? ConquestSystem.Fort : ConquestSystem.Open,
        };
        l.Leads[0] = Leader(w, l, 0); l.Leads[1] = Leader(w, l, 1);
        Raise(w, l); w.Landings.Add(l);
        string bn = w.House(s.BesiegerId)?.Name ?? s.BesiegerId; w.Log($"{bn} put its companies down on {h.Name}, before its walls.");
    }

    /// <summary>The companies of both sides. Those that land are as many as the hulls can carry; those that hold the world are made as strong as gives the storm its chance, between two captains alike.</summary>
    private void Raise(World w, Landing l)
    {
        string[] kinds = { "line", "assault", "line", "guns", "line", "assault" }; int n = Math.Clamp(3 + l.Hulls / 3, 4, 6);
        var ours = kinds.Take(n).Select(k => new WarCompany { Kind = k }).ToList(); double attack = ConquestSystem.Strength(ours);
        double p = Math.Clamp(l.Chance, StormMin, StormMax) / 100.0, z = Math.Log(p / (1 - p)), ratio = Math.Exp((z - Even[l.Ground] - ConquestSystem.GroundStrike + ConquestSystem.Walls[l.Walled]) / ConquestSystem.GroundSteep);
        string[] hold = { "line", "line", "guns", "line", "assault", "line", "line" }; double want = attack / ratio; int m = Math.Clamp((int)Math.Round(want / .95), 3, hold.Length);
        var theirs = hold.Take(m).Select(k => new WarCompany { Kind = k }).ToList(); double full = ConquestSystem.Strength(theirs);
        int each = (int)Math.Round(100 * Math.Pow(Math.Min(1, want / full), 1 / 1.1)), cap = (int)Math.Round(100 * Math.Pow(Math.Min(1, full / want), 1 / 1.1));   // where the walls want more men than seven companies have, the boats come down short
        foreach (var c in theirs) c.Men = each;
        if (l.BesiegerId == w.Protagonist?.HouseId) l.Attack = Muster(w, l, kinds.Take(n).ToList(), cap);
        else { foreach (var c in ours) c.Men = cap; Name(ours, Landings.Companies, l.BesiegerId, "", new HashSet<string>()); l.Attack = ours; }
        Name(theirs, Landings.Garrison, l.HoldingId, l.Place, new HashSet<string>()); l.Defend = theirs;
    }

    /// <summary>The house's own companies, for a landing: the old ones first, filled up again to strength, and new ones raised where there are too few.</summary>
    private List<WarCompany> Muster(World w, Landing l, List<string> kinds, int cap)
    {
        var take = new List<WarCompany>();
        foreach (var k in kinds)
        {
            var c = w.LandCompanies.Where(x => x.Kind == k && !take.Contains(x)).OrderByDescending(x => x.Won).ThenByDescending(x => x.Fights).ThenBy(x => x.Name, StringComparer.Ordinal).FirstOrDefault();
            if (c == null) { c = new WarCompany { Kind = k }; Name(new List<WarCompany> { c }, Landings.Companies, l.BesiegerId + ":" + w.Counter("land_companies_raised"), "", w.LandCompanies.Select(x => x.Name).ToHashSet()); w.LandCompanies.Add(c); w.WorldCounters["land_companies_raised"] = w.Counter("land_companies_raised") + 1; }
            c.Men = cap; take.Add(c);
        }
        return take;
    }
    private static void Name(List<WarCompany> companies, IReadOnlyDictionary<string, List<string>> names, string of, string world, HashSet<string> used)
    {
        foreach (var c in companies)
        {
            var pool = names[c.Kind].Select(x => x.Replace("{world}", world)).OrderBy(x => x == $"The {world} Foot" ? 0 : SeedOf(of + x) | 1).ToList();
            c.Name = pool.FirstOrDefault(x => !used.Contains(x)) ?? pool[0] + " again"; used.Add(c.Name);
        }
    }

    // ---------------- who leads it ----------------

    /// <summary>Those of the player's house who may lead its side: grown, free and on their feet, the best captain first.</summary>
    public static List<Character> LandingLeaders(World w, Landing l, int side)
    {
        string house = l.House(side), here = w.Holding(l.HoldingId)?.SystemId ?? ""; var away = side == 1 ? w.Fleets.Values.Where(f => f.OwnerId == house && f.Strength > 0 && (f.Moving || f.SystemId != here)).SelectMany(f => new[] { f.AdmiralId, f.CaptainId }).ToHashSet() : new HashSet<string>();
        return w.LivingCharacters().Where(c => c.HouseId == house && c.Age is >= HouseholdSystem.Adult and < 70 && !Captive(c) && !c.Flags.Contains(ParoleChar) && !c.Flags.Contains(LifeSystem.WoundedChar) && !c.Flags.Contains(LifeSystem.IllChar) && !c.Flags.Contains(DynastySystem.HiddenFlag) && !away.Contains(c.Id))
            .OrderByDescending(c => c.Skill("tactics")).ThenByDescending(c => c.Skill("leadership")).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    }
    /// <summary>Who leads a side until the player says otherwise: for those who land, the captain of a fleet there, or its admiral; for those who hold the world, its governor; else the best there is who is not the head of the house.</summary>
    private static string Leader(World w, Landing l, int side)
    {
        string house = l.House(side), head = w.House(house) is { } o ? Economy.HeadOf(w, o)?.Id ?? "" : ""; var can = LandingLeaders(w, l, side); bool Can(string id) => id.Length > 0 && id != head && can.Any(c => c.Id == id);
        if (side == 0 && w.Holding(l.HoldingId) is { } h) { var here = Stormers(w, h, house).ToList(); foreach (var id in here.Select(f => f.CaptainId).Concat(here.Select(f => f.AdmiralId))) if (Can(id)) return id; }
        if (side == 1 && Can(w.Holding(l.HoldingId)?.GovernorId ?? "")) return w.Holding(l.HoldingId)!.GovernorId;
        return can.FirstOrDefault(c => c.Id != head && c.Skill("tactics") >= 2)?.Id ?? "";
    }
    /// <summary>What an officer nobody has named is worth.</summary>
    public const int NobodysTactics = 3;
    private static int LandTactics(World w, string id) => Math.Clamp(w.Char(id) is { } c ? c.Skill("tactics") : NobodysTactics, 1, 9);
    /// <summary>The attacker's chance, in a hundred, as things stand: with who leads, and with what the companies have been through.</summary>
    public static int LandingChance(World w, Landing l, string? lead = null)
    {
        int ta = LandTactics(w, l.Mine == 0 && lead != null ? lead : l.Leads[0]), td = LandTactics(w, l.Mine == 1 && lead != null ? lead : l.Leads[1]);
        double z = Even[l.Ground] + ConquestSystem.GroundSteep * Math.Log(ConquestSystem.Strength(l.Attack) / Math.Max(.01, ConquestSystem.Strength(l.Defend))) + (ta - td) * ConquestSystem.GroundTactics + ConquestSystem.GroundStrike - ConquestSystem.Walls[l.Walled];
        return (int)Math.Round(Math.Clamp(100 / (1 + Math.Exp(-z)), 2, 98));
    }
    /// <summary>What each kind of ground is worth to those who land on it, on the scale of <see cref="ConquestSystem.GroundChance(double, double, int, int, string, string, bool)"/>, measured with the companies a
    /// landing has (tests/LandingTests.cs): a forge's sheds are hard on them.</summary>
    private static readonly Dictionary<string, double> Even = new() { ["forge"] = 0, ["farm"] = 1.5, ["ice"] = 1.05, ["city"] = 1.0 };

    // ---------------- fought ----------------

    /// <summary>The landing as a battle on the ground: for the player to fight (<paramref name="byHand"/>), or for the two who lead it.</summary>
    public GroundBattle LandingBattle(World w, Landing l, bool byHand)
    {
        var field = Landings.Ground.Fields[l.Ground]; if (l.Mirror) field = field.Mirror();
        GroundSide Of(int s)
        {
            var c = w.Char(l.Leads[s]); var house = w.House(l.House(s));
            return new() { Name = house?.Name ?? l.House(s), Colour = house?.AccentColor is { Length: > 0 } a ? a : s == l.Mine ? "#d9962a" : "#8f4bb0", Hand = c != null ? FeudSystem.Prowess(c) : 7, Captain = c?.Name ?? (s == 0 ? "The senior officer" : "The commander of the garrison"), Sex = c?.Sex ?? "male", Age = c?.Age ?? 46, Tactics = LandTactics(w, l.Leads[s]), SkyStrike = s == 0 };
        }
        var b = GroundSystem.Draw("landing:" + l.Id, l.Seed, field, l.Attack.Select(c => c.Kind).ToList(), l.Defend.Select(c => c.Kind).ToList(), Of(0), Of(1)); var all = l.Attack.Concat(l.Defend).ToList();
        for (int i = 0; i < all.Count; i++) { var o = b.Companies[i]; o.Name = all[i].Name; o.Men = o.Began = all[i].Men; o.Grade = all[i].Grade; o.Spirit = Math.Min(100, 30 + .7 * all[i].Men + 5 * all[i].Grade); }
        double ratio = ConquestSystem.Strength(l.Attack) / Math.Max(.1, ConquestSystem.Strength(l.Defend));
        b.Sides[0].Heart = Math.Clamp(Math.Pow(ratio, ConquestSystem.HeartOf), .5, 1.7); b.Sides[1].Heart = Math.Clamp(Math.Pow(ratio, -ConquestSystem.HeartOf), .5, 1.7) * ConquestSystem.Steady[l.Walled];
        b.World = l.Place; b.Chance = LandingChance(w, l); b.Player = byHand ? l.Mine : -1; return b;
    }

    /// <summary>Why the player may not settle this landing now, or null.</summary>
    public string? LandingRefusal(World w, Landing? l, string house)
    {
        if (l == null || !w.Landings.Contains(l)) return "that landing has been fought"; if (l.HandOf != house) return "it is not your landing to order"; return Off(w, l);
    }
    /// <summary>Why there is no landing to fight any more, or null.</summary>
    private static string? Off(World w, Landing l)
    {
        if (w.Holding(l.HoldingId) is not { } h || !w.Sieges.TryGetValue(l.HoldingId, out var s) || s.BesiegerId != l.BesiegerId || h.OwnerId != l.HolderId) return "the siege was over first";
        if (!w.AtWar(l.BesiegerId, l.HolderId)) return "the peace was made first"; if (!Stormers(w, h, l.BesiegerId).Any()) return "the fleet that was to land them has gone"; return null;
    }
    /// <summary>Those landings that have lost their reason are stood down, and their men go home.</summary>
    public void StandDownLandings(World w) { foreach (var l in w.Landings.ToList()) if (Off(w, l) is { } why) StandDown(w, l, why); }
    private void StandDown(World w, Landing l, string why)
    {
        w.Landings.Remove(l); if (w.House(l.BesiegerId) is { } b) b.Treasury.Manpower += l.Manpower;
        w.Log($"The landing at {l.Place} was not fought: {why}."); w.Tell("info", $"The landing at {l.Place} will not be fought: {why}." + (l.Mine == 0 ? $" The {l.Manpower} manpower for it is home again." : ""), "galaxy:" + (w.Holding(l.HoldingId)?.SystemId ?? ""), l.HoldingId);
    }
    /// <summary>The player calls their own landing off: the companies go back aboard, and the siege goes on.</summary>
    public void CallOffLanding(World w, Landing l) => StandDown(w, l, "it was called off, and the companies went back aboard");

    /// <summary>Those the player has not fought by the year's end are fought by whoever leads them.</summary>
    public void LeaveLandings(World w) { StandDownLandings(w); foreach (var l in w.Landings.OrderBy(l => l.Id, StringComparer.Ordinal).ToList()) LeaveLanding(w, l); }
    public void LeaveLanding(World w, Landing l) { var b = LandingBattle(w, l, false); while (!b.Over) GroundSystem.Tick(b); EndLanding(w, l, b); }

    /// <summary>The landing has been fought, by hand or not. What it cost is taken from those who were in it, and the storm ends as a storm does.</summary>
    public void EndLanding(World w, Landing l, GroundBattle b)
    {
        if (!w.Landings.Contains(l) || !b.Over || Off(w, l) != null) return;
        w.Landings.Remove(l); var h = w.Holding(l.HoldingId)!; var s = w.Sieges[l.HoldingId]; string? player = w.Protagonist?.HouseId; bool carried = b.Winner == 0; l.Fought = true; l.Carried = carried;
        if (l.Mine == 0 ? carried : !carried) w.WorldCounters["landings_won"] = w.Counter("landings_won") + 1;
        int[] went = { l.Attack.Sum(c => c.Men), l.Defend.Sum(c => c.Men) }, back = { 0, 0 };
        for (int side = 0; side < 2; side++) back[side] = Reckon(w, l, b, side, (side == 0) == carried);
        // the manpower a landing takes comes home with the men who do
        if (w.House(l.BesiegerId) is { } besieger) besieger.Treasury.Manpower += (int)Math.Round(l.Manpower * (double)back[0] / Math.Max(1, went[0]));
        int mine = l.Mine, fell = went[mine] - back[mine], theirs = went[1 - mine] - back[1 - mine];
        l.Told.Insert(0, $"Of the {went[mine]:N0} you had on the ground, {(back[mine] == went[mine] ? "every one" : back[mine] == 0 ? "nobody" : back[mine].ToString("N0", System.Globalization.CultureInfo.InvariantCulture))} came back to the colours, the walking wounded with them. They lost {theirs:N0}.");
        w.Log($"The fight for {l.Place} cost {w.House(l.BesiegerId)?.Name ?? l.BesiegerId} {went[0] - back[0]:N0} men and {w.House(l.HolderId)?.Name ?? l.HolderId} {went[1] - back[1]:N0}.");
        Fates(w, l, b, carried);
        if (!b.Sides[0].SkyStrike) Scar(w, l, h);
        string? told = StormEnds(w, h, s, player, carried, l.Chance, l.Walls, l.Hulls, l.Manpower, l.Changed, went[0] - back[0]);
        if (carried) { Falls(w, h, s, player, "stormed"); if (l.Leads[0].Length > 0) w.WorldFlags.Add($"{LedPrefix}{h.Id}:{l.Leads[0]}"); l.Told.Add(l.Mine == 0 ? $"{l.Place} is yours." : $"{l.Place} is lost."); }
        else
        {
            if (l.Mine == 1) { h.Unrest = Math.Max(0, h.Unrest - 5); l.Told.Add($"{l.Place} is still yours, and proud of it: its unrest falls by 5. The siege goes on."); } else l.Told.Add($"The siege of {l.Place} goes on, and its years are kept.");
            if (Yields(w, h, s, player, told)) { Falls(w, h, s, player, "starved out"); l.Told.Add($"The blockade did what the storm did not: {l.Place} opened its gates the same night."); }
        }
        RefreshSiegeFlag(w); EndBeatenWars(w); UpdateIntel(w);
    }

    /// <summary>One side's companies after the fight: the dead gone from them, some of the hurt back, and what each did written down. The men who came back.</summary>
    private static int Reckon(World w, Landing l, GroundBattle b, int side, bool won)
    {
        var L = l.Of(side); var had = b.Companies.Where(c => c.Side == side).ToList(); int back = 0; bool ours = side == l.Mine, surgeons = ours && l.Edges.Contains("surgeons");
        for (int i = 0; i < L.Count && i < had.Count; i++)
        {
            var c = L[i]; var o = had[i]; int left = (int)Math.Round(o.Men), lost = Math.Max(0, c.Men - left); c.Men = left + (int)Math.Round(lost * ((won ? HurtWon : HurtLost) + (surgeons ? HurtSurgeons : 0))); back += c.Men;
            if (!ours || side == 1) continue;   // the house's own companies are kept from one landing to the next; a garrison goes home
            c.Fights++; c.Broke += o.Won; if (won) c.Won++;
            c.Deeds.Add(!won ? $"{l.Place}: beaten" : o.Won > 0 ? $"{l.Place}: broke {(o.Won == 1 ? "a company" : Counted.Word(o.Won) + " companies")}" : $"{l.Place}: held to the end");
            if (c.Broke >= 4 && c.Honour.Length == 0) { c.Honour = l.Place; l.Told.Add($"{c.Name} may put {l.Place} on its flag: it has broken {Counted.Word(c.Broke)} companies in its time."); w.Log($"{c.Name} put {l.Place} on its flag."); }
            if (c.Men < LeastCompany) { w.LandCompanies.Remove(c); l.Told.Add($"{c.Name} is struck off. There are not enough left of it to go on."); w.Log($"{c.Name} was struck off after {l.Place}."); }
        }
        return back;
    }

    /// <summary>What became of the two who led it, and what they learned by it.</summary>
    private void Fates(World w, Landing l, GroundBattle b, bool carried)
    {
        for (int side = 0; side < 2; side++)
        {
            if (w.Char(l.Leads[side]) is not { Alive: true } c) continue; bool won = (side == 0) == carried, head = c.Id == w.ProtagonistId; string fate = b.Sides[side].Fate, foe = l.House(1 - side);
            if (l.House(side) == l.HandOf && !head) { c.Flags.Add(InTheBattleChar); c.Flags.Add(won ? InAWonBattleChar : InALostBattleChar); }
            if (fate == "killed" && CampaignSystem.SparedInBattle(w, c)) fate = "hit"; if (fate == "taken" && (won || head || !w.OfTheReach(foe))) fate = "hit";   // those who win the field find their own again
            if (fate == "killed")
            {
                w.Log($"{c.Name} was killed on the ground at {l.Place}."); l.Told.Add($"{c.Name} was killed leading {(side == l.Mine ? "your" : "their")} companies."); if (FeudSystem.BattleDeathBinds(w, c)) FeudSystem.Blood(w, c, foe, w.Char(l.Leads[1 - side]) is { Alive: true } k ? k.Id : null, "battle");
                DynastySystem.Die(w, c.Id, "in battle"); continue;
            }
            if (fate == "hit") { LifeSystem.Wound(w, c, "on the ground at " + l.Place); c.Stress = Math.Min(100, c.Stress + 10); l.Told.Add($"{c.Name} was hurt, and will be a while mending."); }
            if (fate == "taken")
            {
                foreach (var f in w.Fleets.Values.Where(f => f.CaptainId == c.Id)) f.CaptainId = ""; foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId == c.Id)) f.AdmiralId = "";
                if (c.HouseId == w.Protagonist?.HouseId) Hold(w, c, foe); else { c.Flags.Add(PrisonerChar); c.Flags.Remove(ParoleChar); } c.Flags.Remove(AdmiralFlag); w.Log($"{c.Name} was taken on the ground at {l.Place}."); l.Told.Add($"{c.Name} was taken, and {(w.House(foe)?.Name ?? foe)} holds {Pronoun.Him(c)} until the war ends, or until prisoners are exchanged.");
            }
            else if (won) { Learn(w, c, credited: true, from: carried ? "the landing at " + l.Place : "the defence of " + l.Place); }
            else { c.Stress = Math.Min(100, c.Stress + 6); AmbitionSystem.Setback(w, c, carried ? $"Lost {l.Place} to a storm." : $"Was thrown back from {l.Place}."); }
        }
    }

    /// <summary>A strike from orbit falls on a world where people live: it loses some of its prosperity, and the best built of its works a level.</summary>
    private static void Scar(World w, Landing l, Holding h)
    {
        h.Prosperity = Math.Max(5, h.Prosperity - ScarProsperity); var up = h.Upgrades.Where(k => k.Value > 1 && h.Buildings.Contains(k.Key)).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key).FirstOrDefault(); if (up != null) h.Upgrades[up] -= 1;
        l.Told.Add($"The strike from orbit fell on houses as well: the prosperity of {l.Place} is down by {ScarProsperity}{(up != null ? ", and one of its works must be built up again" : "")}."); w.Log($"The strike from orbit left {l.Place} the poorer.");
    }
    public const int ScarProsperity = 6;

    /// <summary>Who led the landing that carried a world, kept until the world changes hands again: the year's card names them, and not whoever has the
    /// fleet over it (the fan's play of 26 December: a landing the head led was "took it for you", of a stranger).</summary>
    public static string LandingLed(World w, string holdingId) => w.WorldFlags.FirstOrDefault(f => f.StartsWith(LedPrefix + holdingId + ":", StringComparison.Ordinal)) is { } f ? f[(LedPrefix.Length + holdingId.Length + 1)..] : "";
    private const string LedPrefix = "landing_led:";
}
