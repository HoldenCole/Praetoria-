using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The nations beyond the Reach (docs/FOREIGN_NATIONS.md; the owner's direction: one playable nation, the others off the map as the targets of
/// its wars, in the mould of LOTGH's single strong neighbour and Rome's many). RNG-free: every roll is a hash of the turn and the parties.
/// Each turn, after the fleets at home have moved and fought: nations regain strength and drift in their regard for the Reach; the aggressive
/// and the decaying raid the rim when their regard is low; expeditions sail, fight the real battle math against the nation's committed strength,
/// and come home with plunder, valour and fewer hulls; a war ends when either side's score passes the nation's threshold (the Reach subdues it
/// and takes tribute for twenty turns, or the chair buys peace), or when twelve turns pass without a battle.
/// </summary>
public sealed partial class NationSystem
{
    public const int SubduedTurns = 20, FightTurns = 4, ExhaustionTurns = 12, RegenEvery = 5, RaidEvery = 6, RaidUnrest = 8, RaidCredits = 5, RaidMinGap = 4;
    public const double NationPowerPerStrength = 1.0, NationReserve = 1.25, WinStrengthLoss = 0.4, WinHullLoss = 0.15, LossHullLoss = 0.3;
    public const int ScorePerBattle = 2, ExpeditionSupplyDrain = 10, ReadinessWin = 15, ReadinessLoss = 30, LegitimacyTriumph = 8, InfluenceTriumph = 4, LegitimacyDefeat = 6;
    /// <summary>One-turn flags this system raises in BeginTurn, cleared at the top of its next Tick.</summary>
    public static readonly string[] TurnFlags = { "fleet_sailed_abroad", "expedition_returned", "expedition_lost", "expedition_victory", "expedition_defeat", "nation_subdued", "triumph", "war_lost_abroad", "raided_by_nation", "foreign_peace", "nation_freed" , "raid_met_at_the_march", SuccessionFlag, "nation_commander_fallen" };
    public const string SuccessionFlag = "nation_succession";
    /// <summary>One-turn flags raised in EndTurn (by the Senate's vote or the player's order), cleared with the Senate's at the top of the next EndTurn so the next turn's events see them.</summary>
    public static readonly string[] SenateTurnFlags = { "foreign_war_declared", "peace_voted", "peace_voted_on_us" };
    public const string WarsCounter = "foreign_wars", ExpeditionsCounter = "expeditions", BattlesCounter = "foreign_battles", SubduedCounter = "nations_subdued", TributeCounter = "tribute_received", RaidsCounter = "foreign_raids", LostCounter = "foreign_wars_lost";
    public const string RaidsMetCounter = "raids_met_at_the_march", RaidsRepelledCounter = "raids_turned_back", CommandersFallenCounter = "nation_commanders_fallen", SuccessionsCounter = "nation_rulers_succeeded";
    public const int RaidReach = 2, MarchGuard = 3, HopsPerYear = 3, CommanderDeathPct = 25, RulerOldAge = 58;
    public const double PerSkill = 0.06;
    public static readonly string[] Natures = { "warlike", "wary", "grasping", "mild" };
    public static string WinsKey(string houseId, string nationId) => $"expedition_wins:{houseId}:{nationId}";
    public static string RaidedKey(string houseId) => "raided_turn:" + houseId;
    public static string RaidedByKey(string houseId) => "raided_by:" + houseId;
    /// <summary>The nation that last raided a world of the house within the turns given, or null.</summary>
    public static string? RaiderOf(World w, string houseId, int withinTurns) =>
        w.WorldCounters.TryGetValue(RaidedKey(houseId), out var t) && w.Turn - t <= withinTurns && w.WorldCounters.TryGetValue(RaidedByKey(houseId), out var i) && i >= 0 && i < w.Nations.Count ? w.Nations[i].Id : null;

    private readonly NationCatalog _catalog; private readonly FleetSystem _fleets;
    public NationSystem(NationCatalog catalog, FleetSystem fleets) { _catalog = catalog; _fleets = fleets; }
    public NationCatalog Catalog => _catalog;

    /// <summary>Create the nations from content at the start of a run (idempotent: a nation already in the World is kept).</summary>
    public static void Seed(World w, NationCatalog catalog)
    {
        foreach (var d in catalog.Defs.OrderBy(d => d.Id, StringComparer.Ordinal))
            if (w.Nation(d.Id) == null && HasPlace(w, catalog, d))
            {   // how strong it is in this game is fixed here, once: by the game's dice and by the setting chosen at the start
                var made = new Nation { Id = d.Id, Strength = d.Strength, Disposition = d.Disposition }; w.Nations.Add(made);
                People(w, made, d); made.Might = MightFor(w, made); made.Boldness = BoldnessFor(w, made); made.Strength = Full(made, d);
            }
        foreach (var n in w.Nations) if (catalog.Def(n.Id) is { } def) { People(w, n, def); Place(w, n, def); }
    }

    // ---- a face (docs/BEYOND.md, stage 0): a ruler and a commander of the fleets, with names of the nation's own ----

    public const int MightSpread = 20, GreatGathers = 3, GreatRest = 8, GreatMight = 150, GreatReach = 2;
    public const string GreatCounter = "great_rulers_raised", GreatAcclaimedCounter = "great_rulers_acclaimed";
    /// <summary>A nation's strength in this game, in a hundred of what is written: the setting (gentle 80, harsh 125) and, where games vary, twenty either way by the nation's own dice.</summary>
    /// <summary>Of what a larger map adds to the Reach, the share it adds to a nation's strength, in hundredths.</summary>
    public const int SizeShare = 60;
    public static int MightFor(World w, Nation n)
    {
        int scale = w.Beyond switch { "gentle" => 80, "harsh" => 125, _ => 100 };
        int vary = w.BeyondVaries ? 100 - MightSpread + (int)(Hash($"might:{n.Salt}:{n.Id}") / 7 % (uint)(2 * MightSpread + 1)) : 100;   // (hashed: two games a seed apart are not neighbours a hull apart)
        int size = 100 + (Math.Max(100, w.GalaxyScale) - 100) * SizeShare / 100;   // a larger map has larger neighbours (docs/GALAXY_SIZE.md)
        return Math.Max(40, scale * vary / 100 * size / 100);
    }
    public const int BoldSpreadLow = 70, BoldSpreadHigh = 140;
    /// <summary>How readily a nation attacks in this game, in a hundred: the setting (seldom 60, often 160) and, where games vary, between
    /// seven-tenths and seven-fifths by the nation's own dice. So a Great Khan is likelier in one game than the next.</summary>
    public static int BoldnessFor(World w, Nation n)
    {
        int scale = w.BeyondAggression switch { "seldom" => 60, "often" => 160, _ => 100 };
        int vary = w.BeyondVaries ? BoldSpreadLow + (int)(Hash($"bold:{n.Salt}:{n.Id}") / 7 % (uint)(BoldSpreadHigh - BoldSpreadLow + 1)) : 100;
        return Math.Max(30, scale * vary / 100);
    }
    public static int Bold(Nation n) => n.Boldness > 0 ? n.Boldness : 100;
    /// <summary>A number of years, or the long side of some odds, as this nation's boldness makes it: shorter for the bold, never under one.</summary>
    public static int ByBoldness(Nation n, int years) => Math.Max(1, (years * 100 + Bold(n) / 2) / Bold(n));
    /// <summary>The hulls it has now. A nation on the map has its fleets, and they are counted as they stand, so the Beyond tab, The Navies and the
    /// Command Deck give the same number after a battle (playtest I21); one off the map has the strength it keeps.</summary>
    public static int Hulls(World w, Nation n) => n.OnMap && !n.Fallen ? FleetSystem.StrengthOf(w, n.HouseId) : n.Strength;
    /// <summary>Its full strength in this game, in hulls.</summary>
    public static int Full(Nation n, NationDef d) => Math.Max(2, (d.Strength * (n.Might > 0 ? n.Might : 100) + 50) / 100);
    /// <summary>Whether one of the great rules it: the nation is one host, begins wars itself, and comes to conquer (docs/BEYOND.md).</summary>
    public static bool Great(Nation n) => n.Ruler?.Great == true;
    /// <summary>The hulls it musters: its full strength, and half as much again under one of the great.</summary>
    public static int Cap(Nation n, NationDef d) => Great(n) ? Full(n, d) * GreatMight / 100 : Full(n, d);
    public static bool Begins(Nation n, NationDef d) => d.Strikes || Great(n);
    public static bool Stays(Nation n, NationDef d) => d.Campaigns || Great(n);
    /// <summary>A ruler becomes one of the great: by birth to the chair (a roll at the accession) or by acclamation after a war won.</summary>
    private static void MakeGreat(World w, Nation n, NationDef d, NationPerson ruler, bool acclaimed)
    {
        ruler.Great = true; ruler.GreatSince = w.Turn; ruler.Nature = "warlike";
        Bump(w, GreatCounter, n); if (acclaimed) Bump(w, GreatAcclaimedCounter, n); Mark(w, "great_ruler_raised", n);
        w.Log($"{d.Name} had a {d.GreatTitle}: {ruler.Name}{(acclaimed ? ", acclaimed after the war" : "")}. What had been raiders and rivals were one host now, and it would not go home with one world.");
    }

    private static string NextName(Nation n, NationDef d) => d.Names.Count == 0 ? $"the {d.RulerTitle} of {Counted.Mid(d.Name)}" : d.Names[n.NamesUsed++ % d.Names.Count];
    private static NationPerson NewRuler(World w, Nation n, NationDef d, string? nature = null)
    {
        uint h = Hash($"ruler:{n.Salt}:{n.Id}:{n.NamesUsed}:{w.Turn}");
        // half the time the kind of ruler its temper makes; otherwise anyone
        string given = nature ?? (h / 7 % 2 == 0 ? d.Temper switch { "aggressive" => "warlike", "mercantile" => "grasping", "decaying" => "mild", _ => "wary" } : Natures[(int)(h / 31 % (uint)Natures.Length)]);
        return new NationPerson { Name = NextName(n, d), Age = 36 + (int)(h / 101 % 20), Nature = given, Since = w.Turn };
    }
    private static NationPerson NewCommander(World w, Nation n, NationDef d)
    {
        uint h = Hash($"commander:{n.Salt}:{n.Id}:{n.NamesUsed}:{w.Turn}");
        return new NationPerson { Name = NextName(n, d), Age = 28 + (int)(h / 101 % 22), Skill = 2 + (int)(h / 7 % 5) + (d.Temper == "defensive" ? 1 : 0), Since = w.Turn };
    }
    /// <summary>Make sure the nation has a ruler and a commander: at the start of a run, and for a save made before they had any.</summary>
    public static void People(World w, Nation n, NationDef d)
    {
        if (n.Salt == 0) { n.Salt = (w.RngState ^ Hash("salt:" + n.Id)) | 1; n.NamesUsed = (int)(n.Salt / 7 % (ulong)Math.Max(1, d.Names.Count)); }
        n.Ruler ??= NewRuler(w, n, d); n.Commander ??= NewCommander(w, n, d);
    }
    /// <summary>What the commander of a nation's fleets is worth to them in a battle: six in a hundred for every point of skill over four, and as much less under it.</summary>
    public static double CommanderFactor(NationPerson? c) => c == null ? 1.0 : 1 + (c.Skill - 4) * PerSkill;
    public static string Styled(NationDef d, NationPerson? person, bool ruler) => person == null ? "" : $"{(ruler ? (person.Great && d.GreatTitle.Length > 0 ? d.GreatTitle : d.RulerTitle) : d.CommanderTitle)} {person.Name}";

    /// <summary>Rulers age and die. The commander of the fleets takes the chair one time in three, if they are any good; otherwise someone new.
    /// A new ruler has a nature of their own, and the nation's regard for the Reach moves with it at once.</summary>
    private static void Reign(World w, Nation n, NationDef d, string? mine)
    {
        People(w, n, d); var r = n.Ruler!; r.Age++; if (n.Commander is { } c) c.Age++;
        if (n.Commander is { Age: >= 66 } old) { w.Log($"{Styled(d, old, false)} of {Counted.Mid(d.Name)} laid down the command, old."); n.Commander = NewCommander(w, n, d); }
        if (r.Age < RulerOldAge || Hash($"reign:{n.Salt}:{n.Id}:{w.Turn}") / 7 % (uint)Math.Max(2, 80 - r.Age) != 0) return;
        Succeed(w, n, d, killed: false);
    }

    /// <summary>The ruler is dead, of age or by someone's hand, and is followed.</summary>
    private static void Succeed(World w, Nation n, NationDef d, bool killed)
    {
        var r = n.Ruler!;
        uint hh = Hash($"heir:{n.Salt}:{n.Id}:{w.Turn}");
        bool general = n.Commander is { Skill: >= 5 } && hh / 7 % 3 == 0; var next = general ? n.Commander! : null;
        // a general who takes the chair is never mild, and is warlike as often as not
        var ruler = NewRuler(w, n, d, general ? (hh / 31 % 2 == 0 ? "warlike" : hh / 101 % 2 == 0 ? "wary" : "grasping") : null); if (next != null) { n.NamesUsed--; ruler.Name = next.Name; ruler.Age = next.Age; n.Commander = NewCommander(w, n, d); }
        bool great = d.GreatOneIn > 0 && d.GreatTitle.Length > 0 && hh / 211 % (uint)Math.Max(2, ByBoldness(n, d.GreatOneIn)) == 0;
        if (r.Great) Mark(w, "great_ruler_dead", n);
        n.Ruler = ruler; if (great) MakeGreat(w, n, d, ruler, acclaimed: false);
        int shift = ruler.Nature switch { "warlike" => -10, "mild" => 10, "grasping" => 4, _ => 0 };
        if (!n.Subdued(w.Turn)) n.Disposition = Math.Clamp(n.Disposition + shift, -100, 100);
        w.WorldCounters[SuccessionsCounter] = w.Counter(SuccessionsCounter) + 1; w.WorldFlags.Add(SuccessionFlag); w.WorldFlags.Add(SuccessionFlag + ":" + n.Id);   // which nation, for the report (ReportFacts)
        w.Log($"{Styled(d, r, true)} of {Counted.Mid(d.Name)} was dead{(killed ? "" : $" at {r.Age}")}. {(general ? $"The commander of its fleets took the chair: {Styled(d, ruler, true)}" : $"{Styled(d, ruler, true)} followed")}, {ruler.Nature} by nature{(shift < 0 ? ", and no friend to the Reach" : shift > 0 ? ", and easier to deal with" : "")}.");
    }

    // ---- a door (docs/BEYOND.md, stage 0): the systems of the rim that face a nation ----

    /// <summary>The nation's march: the rim systems that face it, as far as they are on this map.</summary>
    public static List<string> Marches(World w, NationDef d) => w.Galaxy == null ? new List<string>() : (w.Galaxy.Marches.TryGetValue(d.Id, out var laid) ? (IReadOnlyList<string>)laid : d.Marches).Where(id => w.Galaxy.System(id) != null).ToList();
    /// <summary>Lanes from a system to the nearest of the nation's march systems; 0 with no map or no march.</summary>
    public static int HopsToMarch(World w, NationDef d, string fromSystemId)
    {
        var marches = Marches(w, d); if (marches.Count == 0 || w.Galaxy == null || fromSystemId.Length == 0) return 0;
        return marches.Select(m => w.Galaxy.Hops(fromSystemId, m)).Where(h => h >= 0).DefaultIfEmpty(0).Min();
    }
    /// <summary>Years an expedition sails before it fights: the nation's depth beyond its march, and a year for every three lanes between
    /// where the fleet lies and the march. A fleet posted at the march is nearest. With no march on the map, the old figure.</summary>
    public static int OutTurns(World w, NationDef d, string fromSystemId) => Marches(w, d).Count == 0 ? d.Distance : d.Depth + (HopsToMarch(w, d, fromSystemId) + HopsPerYear - 1) / HopsPerYear;
    /// <summary>A fleet of the Reach standing guard at the nation's march: three hulls at least, in port and not the raiders'.</summary>
    public static Fleet? Guard(World w, NationDef d)
    {
        var marches = Marches(w, d);
        return w.Fleets.Values.Where(f => !f.IsAway && !f.Moving && !World.Outsider(f.OwnerId) && f.Strength >= MarchGuard && marches.Contains(f.SystemId))
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    public static Nation? AtWar(World w) => w.Nations.Where(n => n.AtWar).OrderBy(n => n.Id, StringComparer.Ordinal).FirstOrDefault();
    public static bool Raided(World w, string nationId, int withinTurns) => w.Nation(nationId) is { } n && n.LastRaidTurn > 0 && w.Turn - n.LastRaidTurn <= withinTurns;
    public static IEnumerable<Fleet> Expeditions(World w, string? nationId = null) =>
        w.Fleets.Values.Where(f => f.IsAway && (nationId == null || f.Away == nationId)).OrderBy(f => f.Id, StringComparer.Ordinal);

    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }
    private static double Roll(string key) => (Hash(key) % 10000) / 10000.0;

    /// <summary>The Senate has voted war (SenateSystem.Apply) — or a test has. One war abroad at a time.</summary>
    public static void DeclareWar(World w, NationCatalog catalog, string nationId, string proposerHouseId, string? by = null)
    {
        // by: how it was declared when it was not the Senate's motion: the throne's word (round 2, F-14)
        var n = w.Nation(nationId); var d = catalog.Def(nationId); if (n == null || d == null || n.Fallen || n.Subdued(w.Turn)) return;
        if (n.AtWar)
        {   // a war one house was fighting on its own account becomes the Reach's: every house is at war with the nation now
            if (n.WarOf.Length == 0) return;
            string was = n.WarOf; n.WarOf = ""; n.Defied = false; n.PeaceVoted = 0; n.MovedBy = proposerHouseId;
            w.WorldFlags.Add("foreign_war"); w.WorldFlags.Add("foreign_war_declared"); w.WorldFlags.Add("foreign_war:" + nationId);
            w.Log(by != null ? $"The war with {Counted.Mid(d.Name)} was the Reach's now, {by}. It was {w.House(was)?.Name ?? was}'s war."
                : $"The Senate made the war with {Counted.Mid(d.Name)} its own, on the motion of {w.House(proposerHouseId)?.Name ?? proposerHouseId}. It was {w.House(was)?.Name ?? was}'s war; it was the Reach's now.");
            FleetSystem.RefreshWarFlags(w);
            return;
        }
        if (AtWar(w) != null) return;
        n.PaidUntil = 0;   // a war voted on a nation the Reach was paying ends the payments
        n.AtWar = true; n.BeganIt = false; n.WarOf = ""; n.Defied = false; n.PeaceVoted = 0; n.WarSince = w.Turn; n.ScoreReach = 0; n.ScoreNation = 0; n.LastBattleTurn = w.Turn; n.Wars += 1; n.Disposition = Math.Max(-100, n.Disposition - 20);
        n.MovedBy = proposerHouseId; n.KeepFor = ""; n.TributeFor = "";   // the house asked before the Senate votes this war's peace (docs/BEYOND.md, "The mover's say in the peace")
        w.WorldCounters[WarsCounter] = w.Counter(WarsCounter) + 1;
        w.WorldFlags.Add("foreign_war"); w.WorldFlags.Add("foreign_war_declared"); w.WorldFlags.Add("foreign_war:" + nationId);
        w.Log($"The Reach was at war with {Counted.Mid(d.Name)}, {by ?? "on the motion of " + (w.House(proposerHouseId)?.Name ?? proposerHouseId)}. The fleets that sail against it must beat {Counted.Hulls(n.Strength)}; a score of {SuesAt(n, d)} subdued it.");
        FleetSystem.RefreshWarFlags(w);   // a nation on the map is every house's enemy now (World.EnemiesOf): at_war_any follows
    }

    // the turn the Senate's peace was reckoned in, before the fleets moved (BeforeBattles), and the nations it was reckoned for: the rest
    // of the year's turn does not reckon it again, nor clear what it marked
    private World? _heardIn; private int _heardTurn = -1; private readonly HashSet<string> _heard = new(StringComparer.Ordinal);
    private bool Heard(World w) => ReferenceEquals(_heardIn, w) && _heardTurn == w.Turn;

    /// <summary>The Senate's peace is reckoned as the year turns, before any fleet moves or any battle is fought (TurnController.BeginTurn):
    /// a peace made then is made before its war's last battles, so none is fought after it (the playtest of 2026-12, C2: "a battle was
    /// fought after the peace was made"). The rest of the war is reckoned in <see cref="Tick"/>, after the battles.</summary>
    public void BeforeBattles(World w)
    {
        Open(w);
        _heardIn = w; _heardTurn = w.Turn; _heard.Clear();
        if (_catalog.IsEmpty) return;
        var mine = w.Protagonist?.HouseId;
        foreach (var n in w.Nations.OrderBy(n => n.Id, StringComparer.Ordinal))
        {
            var d = _catalog.Def(n.Id); if (d == null || n.Fallen || !n.AtWar) continue;
            _heard.Add(n.Id);
            Peace(w, n, d, mine);
        }
        FleetSystem.RefreshWarFlags(w);   // a war the peace ended has no enemies left to fight as the fleets arrive
    }

    /// <summary>The year's one-turn flags and last year's marks are cleared once, at the first of BeforeBattles and Tick to run in a turn.</summary>
    private static void Open(World w)
    {
        foreach (var f in TurnFlags) w.WorldFlags.Remove(f);
        w.WorldFlags.RemoveWhere(f => f.StartsWith(SuccessionFlag + ":", StringComparison.Ordinal));
        ClearMarks(w);
    }

    /// <summary>"nation_quiet:id", standing while a nation is at peace, unbeaten and has a world left (docs/BEYOND.md, "The far neighbours").</summary>
    public const string QuietFlag = "nation_quiet:";
    public void Tick(World w)
    {
        var endedBefore = w.BeyondWars.Where(r => r.Ended > 0).ToHashSet();   // a war beyond that ends in this tick ends as the year turns (D-12)
        bool heard = Heard(w);
        if (!heard) { Open(w); _heard.Clear(); }
        if (w.WorldFlags.Remove("expedition_sent")) w.WorldFlags.Add("fleet_sailed_abroad");   // the player's order last turn becomes this turn's news
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("nation_subdued:") || f.StartsWith("raided_by:")).ToList()) w.WorldFlags.Remove(f);
        if (_catalog.IsEmpty) return;
        Seed(w, _catalog);
        var mine = w.Protagonist?.HouseId;
        Beaten(w);   // an invasion beaten this year is written before its war is reckoned, so the nation sues in the same year (round 3, the war gamer's 3)
        foreach (var n in w.Nations.OrderBy(n => n.Id, StringComparer.Ordinal))
        {
            var d = _catalog.Def(n.Id); if (d == null || n.Fallen) continue;
            Reign(w, n, d, mine);
            Keep(w, n, d);
            Drift(w, n, d);
            Raid(w, n, d, mine);
            foreach (var f in Expeditions(w, n.Id).ToList()) Sail(w, n, d, f, mine);
            Chronicle(w, n, d);   // the war's year, written on its record before it is resolved (docs/BEYOND.md, "Wars beyond in the record")
            ResolveWar(w, n, d, mine);
            Keep(w, n, d, afterTheWar: true);   // the peace may have moved its capital and its people
            Strike(w, n, d);                       // a nation that begins wars may begin one (docs/BEYOND.md, the Ardent Concord)
            Tribute(w, n, d, mine);
        }
        Invasions(w);   // on Hard and Often, a great host comes through a march every few years (docs/BEYOND.md, "Invasions")
        w.WorldFlags.Remove("ransom_answer_take"); w.WorldFlags.Remove("ransom_answer_keep"); w.WorldFlags.Remove(PeaceObeyFlag); w.WorldFlags.Remove(PeaceDefyFlag);   // the player's answer to a ransom has been read by whichever nation offered it
        _heardIn = null; _heardTurn = -1; _heard.Clear();
        // standing flags
        foreach (var f in new[] { "foreign_war", "expedition_away", "nation_tributary" }) w.WorldFlags.Remove(f);
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("foreign_war:")).ToList()) w.WorldFlags.Remove(f);
        if (AtWar(w) is { } war) { w.WorldFlags.Add("foreign_war"); w.WorldFlags.Add("foreign_war:" + war.Id); }
        if (mine != null && Expeditions(w).Any(f => f.OwnerId == mine)) w.WorldFlags.Add("expedition_away");
        if (w.Nations.Any(n => n.Subdued(w.Turn))) w.WorldFlags.Add("nation_tributary");
        // each nation that stands on the map at peace and is nobody's client: the far neighbours' own cards come only from such a one
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(QuietFlag, StringComparison.Ordinal)).ToList()) w.WorldFlags.Remove(f);
        foreach (var n in w.Nations) if (n.OnMap && !n.Fallen && !n.AtWar && !n.Subdued(w.Turn) && n.PaidUntil <= w.Turn && w.HoldingsOf(n.HouseId).Any()) w.WorldFlags.Add(QuietFlag + n.Id);
        FleetSystem.RefreshWarFlags(w);   // a nation that struck, a war one house fights on against the Senate's peace: the house's enemies may have changed
        foreach (var r in w.BeyondWars.Where(r => r.Ended == w.Turn && !endedBefore.Contains(r))) r.EndedAtTurn = true;
    }

    /// <summary>Strength regrows toward the content figure (decaying nations lose a hull every ten turns instead); regard drifts by temper, and sours at war.</summary>
    private static void Drift(World w, Nation n, NationDef d)
    {
        if (w.Turn % RegenEvery == 0)
        {
            if (d.Temper == "decaying") { if (w.Turn % (RegenEvery * 2) == 0 && n.Strength > 4 && !n.OnMap) n.Strength -= 1; }
            else if (n.Strength < Full(n, d) && !n.OnMap) n.Strength = Math.Min(Full(n, d), n.Strength + Math.Max(1, d.Regen));
        }
        if (n.AtWar) n.Disposition = Math.Max(-80, n.Disposition - 2);
        else if (n.Subdued(w.Turn)) { }
        else if (w.Turn % 3 == 0)
        {
            if (d.Temper == "aggressive" && n.Disposition > -60) n.Disposition -= 1;
            else if (d.Temper == "mercantile" && n.Disposition < 30) n.Disposition += 1;
            else if (d.Temper != "aggressive" && n.Disposition < d.Disposition) n.Disposition += 1;
            // and the one who rules it leans on the scale: the warlike sour it, the mild sweeten it
            if (n.Ruler?.Nature == "warlike" && n.Disposition > -60) n.Disposition -= 1; else if (n.Ruler?.Nature == "mild" && n.Disposition < 30) n.Disposition += 1;
        }
    }

    /// <summary>An aggressive or decaying nation whose regard has fallen raids a rim world about one turn in six: unrest there, credits from its
    /// holder; at war the raid also scores against the Reach.</summary>
    private static void Raid(World w, Nation n, NationDef d, string? mine)
    {
        if (d.Temper is not ("aggressive" or "decaying") || n.Disposition > -20 || n.Subdued(w.Turn) || n.PaidUntil > w.Turn || w.Galaxy == null) return;
        if (w.Turn - n.LastRaidTurn < RaidMinGap || Hash($"raid:{n.Id}:{w.Turn}:{n.Disposition}:{w.Holdings.Count}") % (uint)ByBoldness(n, RaidEvery) != 0) return;
        if (n.Ruler?.Nature == "wary" && n.Disposition > -40) return;   // a wary ruler raids only when the quarrel is real
        var marches = Marches(w, d); var leader = n.Commander; string led = leader != null ? $" under {Styled(d, leader, false)}" : "";
        // they come through their march, and a fleet standing there meets them before they reach a world (docs/BEYOND.md)
        if (marches.Count > 0 && Guard(w, d) is { } guard)
        {
            n.LastRaidTurn = w.Turn; w.WorldCounters[RaidsMetCounter] = w.Counter(RaidsMetCounter) + 1; if (leader != null) leader.Defeats++;
            string at = w.Galaxy.System(guard.SystemId)?.Name ?? guard.SystemId;
            w.Log($"Raiders of {Counted.Mid(d.Name)}{led} came through {at} and found {guard.Name} waiting. They were turned back at the march.");
            if (guard.AdmiralId.Length > 0 && w.Char(guard.AdmiralId) is { Alive: true } warden) LifeSystem.Note(w, warden, "victory", $"Turned back raiders of {Counted.Mid(d.Name)} at {at}.");
            if (guard.OwnerId == mine) w.WorldFlags.Add("raid_met_at_the_march");
            return;
        }
        var rim = marches.Count > 0
            ? w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && !World.Outsider(h.OwnerId) && marches.Select(m => w.Galaxy.Hops(m, h.SystemId)).Where(x => x >= 0).DefaultIfEmpty(99).Min() <= RaidReach)
                .OrderBy(h => marches.Select(m => w.Galaxy.Hops(m, h.SystemId)).Where(x => x >= 0).DefaultIfEmpty(99).Min()).ThenBy(h => h.Id, StringComparer.Ordinal).Take(5).ToList()
            : new List<Holding>();
        if (rim.Count == 0) rim = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && !World.Outsider(h.OwnerId) && w.Galaxy.RingOf(h.SystemId) == Galaxy.Ring.Rim).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        if (rim.Count == 0) rim = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && !World.Outsider(h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        if (rim.Count == 0) return;
        var target = rim[(int)(Hash($"raidat:{n.Id}:{w.Turn}") % (uint)rim.Count)];
        if (FleetSystem.StrengthAt(w, target.OwnerId, target.SystemId) >= 3) { n.LastRaidTurn = w.Turn; w.WorldCounters[RaidsRepelledCounter] = w.Counter(RaidsRepelledCounter) + 1; w.Log($"Raiders of {Counted.Mid(d.Name)}{led} came for {target.Name} and found the fleet of {w.House(target.OwnerId)?.Name} in orbit; they turned back."); return; }
        n.LastRaidTurn = w.Turn;
        target.Unrest = Math.Min(100, target.Unrest + RaidUnrest);
        int take = RaidCredits * (n.Ruler?.Nature == "grasping" ? 2 : 1);   // a grasping ruler's raiders come for the cargo
        if (w.House(target.OwnerId) is { } owner) { int took = Math.Min(take, Math.Max(0, owner.Treasury.Credits)); owner.Treasury.Credits -= took; Presentation.TurnStages.Note(w, owner, $"Taken by raiders of {Counted.Mid(d.Name)} at {target.Name}", -took); }
        w.WorldCounters[RaidsCounter] = w.Counter(RaidsCounter) + 1;
        if (n.AtWar) Tally(w, n, 0, 1, "raid", target.Name, target.OwnerId);
        w.WorldCounters[RaidedKey(target.OwnerId)] = w.Turn; w.WorldCounters[RaidedByKey(target.OwnerId)] = w.Nations.IndexOf(n);
        if (target.OwnerId == mine) { w.WorldFlags.Add("raided_by_nation"); w.WorldFlags.Add("raided_by:" + n.Id); }
        if (leader != null) leader.Victories++;
        w.Log($"Raiders of {Counted.Mid(d.Name)} fell on {target.Name}{led}: cargo and crews taken, the world in uproar.{(n.AtWar ? " The war's tally turned a point their way." : "")}");
    }

    /// <summary>One turn of an expedition: sailing out, fighting in the nation's space, or sailing home.</summary>
    private void Sail(World w, Nation n, NationDef d, Fleet f, string? mine)
    {
        var house = w.House(f.OwnerId);
        if (house == null) { w.Fleets.Remove(f.Id); return; }
        switch (f.AwayPhase)
        {
            case "out":
                f.AwayTurns -= 1; f.Supply = Math.Max(0, f.Supply - ExpeditionSupplyDrain / 2);
                if (f.AwayTurns <= 0)
                {
                    if (!n.AtWar) { GoHome(w, f, d, "finds the war over and turns for home"); break; }
                    f.AwayPhase = "fighting"; f.AwayTurns = FightTurns; w.Log($"{f.Name} reached the space of {Counted.Mid(d.Name)}.");
                }
                break;
            case "fighting":
                if (!n.AtWar) { GoHome(w, f, d, "is recalled: the war is over"); break; }
                f.Supply = Math.Max(0, f.Supply - ExpeditionSupplyDrain);
                if (n.Strength <= 0) { Tally(w, n, 1, 0, "sweep", $"the space of {Counted.Mid(d.Name)}", f.OwnerId); w.Log($"{f.Name} found nothing left of {Counted.Whose(d.Name)} fleets to fight, and swept its lanes unopposed."); }
                else Fight(w, n, d, f, house, mine);
                if (f.AwayPhase != "fighting") break;   // broken in the fight: already turned for home with the full distance to sail
                f.AwayTurns -= 1;
                if (f.AwayTurns <= 0) GoHome(w, f, d, "has done its season and turns for home");
                break;
            case "home":
                f.AwayTurns -= 1;
                if (f.AwayTurns <= 0)
                {
                    f.SystemId = f.HomeSystemId.Length > 0 ? f.HomeSystemId : w.HoldingsOf(f.OwnerId).FirstOrDefault(h => h.IsPlanet && h.SystemId.Length > 0)?.SystemId ?? "";
                    house.Treasury.Credits += f.Plunder; Presentation.TurnStages.Note(w, house, $"Plunder {f.Name} brought home from {Counted.Mid(d.Name)}", f.Plunder);
                    w.Log($"{f.Name} came home from {Counted.Mid(d.Name)}{(f.Plunder > 0 ? $" with {Money.Credits(f.Plunder)} of plunder" : "")}{(f.ExpeditionWins > 0 ? $" and {f.ExpeditionWins} victor{(f.ExpeditionWins == 1 ? "y" : "ies")}" : "")}.");
                    if (f.OwnerId == mine) w.WorldFlags.Add("expedition_returned");
                    f.Away = ""; f.AwayPhase = ""; f.AwayTurns = 0; f.HomeSystemId = ""; f.Plunder = 0; f.ExpeditionWins = 0;
                    if (f.SystemId.Length == 0) { w.Fleets.Remove(f.Id); w.Log($"{f.Name} had no port left to come home to; its crews scattered."); }
                }
                break;
            default:
                f.AwayPhase = "out"; f.AwayTurns = OutTurns(w, d, f.HomeSystemId); break;
        }
    }

    private static void GoHome(World w, Fleet f, NationDef d, string why)
    {
        if (f.AwayPhase == "home") return;
        int back = OutTurns(w, d, f.HomeSystemId);
        f.AwayPhase = "home"; f.AwayTurns = back; w.Log($"{f.Name} {why}: {back} year{(back == 1 ? "" : "s")} out from the Reach.");
    }

    /// <summary>The abstract battle: the fleet's own power (the real math — hulls, readiness, admiral, veterancy, stance, supply, the flag) against
    /// the strength the nation commits — it matches the force sent and a quarter more, up to all it has — a power a hull, by temper (the defensive
    /// fight hardest at home, the mercantile and the decaying softest). A hash decides it in proportion: an even fleet with a plain admiral wins a
    /// little under half its battles; a veteran fleet under a good one, more.</summary>
    private void Fight(World w, Nation n, NationDef d, Fleet f, House house, string? mine)
    {
        double pw = _fleets.PowerOf(w, f, defending: false) * (1 + _fleets.FlagFactor(w, f.OwnerId));
        int committed = Math.Min(n.Strength, Math.Max(2, (int)Math.Ceiling(f.Strength * NationReserve)));
        double temper = d.Temper switch { "defensive" => 1.25, "mercantile" => 0.8, "decaying" => 0.85, _ => 1.0 };
        var theirs = n.Commander; string under = theirs != null ? $" under {Styled(d, theirs, false)}" : "";
        double pn = committed * NationPowerPerStrength * temper * CommanderFactor(theirs);   // who leads them counts
        double pWin = pw / Math.Max(0.001, pw + pn);
        bool win = Roll($"abroad:{n.Id}:{f.Id}:{w.Turn}") < pWin;
        n.LastBattleTurn = w.Turn; w.WorldCounters[BattlesCounter] = w.Counter(BattlesCounter) + 1; w.WorldCounters[FoughtKey(house.Id, n.Id)] = w.Counter(FoughtKey(house.Id, n.Id)) + 1;
        FleetSystem.MarkTheBattleAbroad(w, f, win, d.Name);   // who of the house was in it, for the reports of the front (docs/events/war.md)
        var commander = f.AdmiralId.Length > 0 ? w.Char(f.AdmiralId) : null; if (commander is { Alive: false }) commander = null;
        if (win)
        {
            int lost = Math.Clamp((int)Math.Floor(f.Strength * WinHullLoss * Math.Min(2.0, pn / Math.Max(0.001, pw))), 0, Math.Max(0, f.Strength - 1));
            for (int i = 0; i < lost; i++) FleetSystem.ShedHull(w, f);
            n.Strength = Math.Max(0, n.Strength - Math.Max(1, (int)Math.Ceiling(committed * WinStrengthLoss)));
            Tally(w, n, ScorePerBattle, 0, "battle", $"the space of {Counted.Mid(d.Name)}", house.Id); f.Plunder += d.Wealth; f.ExpeditionWins += 1;
            w.WorldCounters[WinsKey(house.Id, n.Id)] = w.Counter(WinsKey(house.Id, n.Id)) + 1;
            { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - ReadinessWin); ReadinessBook.Note(w, f, ReadinessBook.AbroadAgainst(d.Name), was); } f.Veterancy = Math.Min(_fleets.Rules.VeterancyMax, f.Veterancy + 1); f.Loyalty = Math.Min(100, f.Loyalty + _fleets.Rules.LoyaltyWin);
            if (theirs != null)
            {
                theirs.Defeats++;
                if ((int)(Hash($"theirfall:{n.Id}:{f.Id}:{w.Turn}") / 7 % 100) < CommanderDeathPct)
                {
                    w.Log($"{Styled(d, theirs, false)} of {Counted.Mid(d.Name)} was killed in the rout.{(commander != null ? $" {commander.Name} had the name of it." : "")}");
                    if (commander != null) LifeSystem.Note(w, commander, "victory", $"Beat {Styled(d, theirs, false)} of {Counted.Mid(d.Name)} beyond the Reach, who died in the rout.");
                    w.WorldCounters[CommandersFallenCounter] = w.Counter(CommandersFallenCounter) + 1; if (f.OwnerId == mine) w.WorldFlags.Add("nation_commander_fallen");
                    n.Commander = NewCommander(w, n, d);
                }
            }
            w.Log($"{f.Name} beat the fleets of {Counted.Mid(d.Name)}{under} in their own space: {Counted.Hulls(committed)} met, {lost} of ours lost, {Money.Credits(d.Wealth)} taken. The tally stood {n.ScoreReach} to {n.ScoreNation}.");
            if (f.OwnerId == mine) w.WorldFlags.Add("expedition_victory");
            CaesarSystem.ExpeditionVictory(w, f, commander);
            if (commander != null)
            {
                string skill = commander.Skill("tactics") <= commander.Skill("gunnery") ? "tactics" : "gunnery"; if (commander.Skill(skill) < EducationSystem.Ceiling(commander, skill)) commander.Skills[skill] = commander.Skill(skill) + 1;
                if (commander.Flags.Contains(FleetSystem.FrontFlag))
                {
                    int v = w.Counter(FleetSystem.ValourKey(commander.Id)) + 1; w.WorldCounters[FleetSystem.ValourKey(commander.Id)] = v;
                    if (v >= _fleets.Rules.AchillesValour && !commander.Flags.Contains(FleetSystem.AchillesFlag))
                    {
                        commander.Flags.Add(FleetSystem.AchillesFlag); w.Log($"{commander.Name} had led from the front through {v} victories, the last beyond the Reach; the Reach spoke the name as it spoke of the Outrider's captain.");
                        if (commander.Id == w.ProtagonistId) w.WorldFlags.Add("became_achilles");
                        LegitimacyBook.Move(w, house, 2, LegitimacyBook.Beyond, "A commander of the house whose name the Reach speaks");
                    }
                }
            }
        }
        else
        {
            int lost = Math.Max(1, (int)Math.Ceiling(f.Strength * LossHullLoss));
            for (int i = 0; i < lost && f.Strength > 1; i++) FleetSystem.ShedHull(w, f);
            Tally(w, n, 0, ScorePerBattle, "battle", $"the space of {Counted.Mid(d.Name)}", house.Id);
            { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - ReadinessLoss); ReadinessBook.Note(w, f, ReadinessBook.AbroadAgainst(d.Name), was); } f.Loyalty = Math.Max(0, f.Loyalty - _fleets.Rules.LoyaltyLoss);
            if (theirs != null) { theirs.Victories++; theirs.Skill = Math.Min(9, theirs.Skill + 1); }
            w.Log($"{f.Name} was beaten in the space of {Counted.Mid(d.Name)}{(theirs != null ? $" by {Styled(d, theirs, false)}" : "")}: {lost} hull{(lost == 1 ? "" : "s")} lost against {committed}. The tally stood {n.ScoreReach} to {n.ScoreNation}.");
            if (f.OwnerId == mine) w.WorldFlags.Add("expedition_defeat");
            if (commander != null)
            {
                if (commander.Flags.Contains(FleetSystem.FlagFlag)) commander.Stress = Math.Min(100, commander.Stress + 6);
                else
                {
                    double death = _fleets.Rules.AdmiralDeathChance * (commander.Flags.Contains(FleetSystem.FrontFlag) ? _fleets.Rules.FrontDeathMult : 1.0);
                    if (Roll($"fall:{n.Id}:{commander.Id}:{w.Turn}") < death) { w.Log($"{commander.Name} fell far from home, in the space of {Counted.Mid(d.Name)}."); DynastySystem.Die(w, commander.Id); }
                    else { commander.Flags.Add("wounded"); commander.Stress = Math.Min(100, commander.Stress + 10); }
                }
            }
            if (f.Strength <= 1) { GoHome(w, f, d, "is broken and limps for home"); if (f.OwnerId == mine) w.WorldFlags.Add("expedition_lost"); }
        }
    }

    /// <summary>The war's end: the Reach's score past the threshold (or the nation's fleets gone) subdues it; the nation's past it, the chair buys
    /// peace at thrice the tribute; twelve turns without a battle, both sides tire.</summary>
    private void ResolveWar(World w, Nation n, NationDef d, string? mine)
    {
        if (!n.AtWar) return;
        if (!_heard.Contains(n.Id) && Peace(w, n, d, mine)) return;   // the Senate's peace, if one is voted (docs/BEYOND.md, "Whose war"), unless it was reckoned as the year turned
        if (Parley(w, n, d, mine)) return;   // a house in a war of its own makes its own peace
        var chair = RegionSystem.CapitalHolder(w);
        if (ChairAsked(w, n.Id) > 0 && n.ScoreNation - n.ScoreReach < d.Threshold)
        {   // the tally turned in the year the mover asked for: the chair buys no peace, and the war goes on (D-21)
            w.WorldCounters.Remove(ChairAskKey + n.Id); w.WorldCounters.Remove(ChairYearKey + n.Id);
            w.Log($"The tally with {Counted.Mid(d.Name)} had turned: {n.ScoreReach} to {n.ScoreNation}. The chair bought no peace, and the war went on.");
        }
        if (n.ScoreReach - n.ScoreNation >= SuesAt(n, d) || n.Strength <= 0)
        {
            var top = Victor(w, n) is { } vid ? w.House(vid) : null;   // the house whose fleets won it by the war's own tally (round 3: the war gamer's triumphs given to a house with one battle)
            // what kind of peace it is depends on what the war achieved (docs/BEYOND.md, "Kinds of peace"): beaten decisively, it is made a
            // client; otherwise it pays tribute for twenty years, and the houses keep what they took of it
            bool client = Client(w, n, d, top, mine);
            if (client) { n.Vassal = true; n.PatronId = top?.Id ?? ""; n.SubduedUntil = 0; Bump(w, ClientCounter, n); Mark(w, "nation_client", n); }
            else n.SubduedUntil = w.Turn + SubduedTurns;
            n.TreatyWith = n.WarOf;   // a house that won its own war is the one that is paid
            n.LastPeace = client ? "client" : n.OnMap && Worlds(w, d).Any(x => w.Holding(x.Id) is { } hx && hx.OwnerId != n.HouseId) ? "territory" : "tribute"; Bump(w, PeaceKindCounter + ":" + n.LastPeace, n);
            n.Disposition = Math.Min(100, n.Disposition + 10); if (!n.OnMap) n.Strength = Math.Max(2, n.Strength);
            w.WorldCounters[SubduedCounter] = w.Counter(SubduedCounter) + 1; w.WorldFlags.Add("nation_subdued"); w.WorldFlags.Add("nation_subdued:" + n.Id);
            // the house that won it (or whose own war it was) is told the terms it set, and what they give (round 1, D-19)
            if (mine != null && (top?.Id == mine || n.WarOf == mine))
                w.Tell("good", $"{d.Name} sues, and takes the terms you set: " + (client ? $"a client of the Reach and of your house, paying {Money.Credits(d.Tribute)} a year to {(n.WarOf == mine ? "your house" : "the chair")} and {Money.Credits(ClientShare(d))} to yours while the treaty holds; its worlds go back to it." : $"tribute of {Money.Credits(d.Tribute)} a year for {SubduedTurns} years to {(n.WarOf == mine ? "your house" : "the chair")}, {Money.Credits(d.Tribute * SubduedTurns)} in all, and your house keeps what it took.") + (w.HasFlag(PlayerClientsFlag) && !client ? " You had set a client; it was not beaten decisively, so it pays tribute." : ""), "military:abroad", n.HouseId);
            if (top != null)
            {
top.Glory = Math.Min(12, top.Glory + 4); LegitimacyBook.Move(w, top, LegitimacyTriumph, LegitimacyBook.Beyond, "A war beyond the Reach won"); top.SphereInfluence["senate"] = top.SphereInfluence.GetValueOrDefault("senate") + InfluenceTriumph;
                if (top.Id == mine) w.WorldFlags.Add("triumph");
                // no victory to the general's name for it: the victories are the battles, each to the one who commanded the line (CaesarSystem.Victory)
                w.Log(client ? $"{d.Name} was beaten, and was made a client of the Reach: its ruler kept the chair and its worlds, and paid {Money.Credits(d.Tribute)} a year to the Reach and {Money.Show(ClientShare(d))} to {top.Name}, whose fleets won it, for as long as the treaty held. The laurel of the war was {top.Name}'s."
                    : $"{d.Name} sued for peace and would pay the Reach {Money.Credits(d.Tribute)} a year for {SubduedTurns} years. The laurel of the war was {top.Name}'s, whose fleets won it.");
            }
            else w.Log(client ? $"{d.Name} was beaten, and was made a client of the Reach: it paid {Money.Credits(d.Tribute)} a year for as long as the treaty held." : $"{d.Name} sued for peace and would pay the Reach {Money.Credits(d.Tribute)} a year for {SubduedTurns} years.");
            if (n.OnMap) Bump(w, WonCounter, n);
            PeaceOnMap(w, n, d, reachWon: true, allBack: client);   // a client is left what is its own
            EndWar(w, n, d);
        }
        else if (n.ScoreNation - n.ScoreReach >= d.Threshold)
        {
            // before the chair buys peace in a war a house moved, the mover is heard (round 1, D-21); then the war is lost, and the line
            // says who paid, how much, and why it counted as lost
            if (WaitsOnMover(w, n, d, mine)) return;
            LoseWar(w, n, d);
        }
        else if (n.OnMap && Buys(d) && !Great(n) && BuysOff(w, n, d))
        {
            // a nation that would rather buy than fight does not let a war lie: four years with nobody pressing it, or twelve with no
            // battle, and it buys its peace. The house that holds the capital is paid; what each side took goes home (their cities for a
            // ransom); no tribute follows
            int sum = d.Tribute * BoughtPeaceTributes; if (chair != null) { chair.Treasury.Credits += sum; Presentation.TurnStages.Note(w, chair, $"{d.Name} bought its peace", sum); }
            n.Disposition = Math.Min(100, n.Disposition + 5); Bump(w, BoughtPeaceCounter, n); Mark(w, "nation_bought_peace", n); n.LastPeace = "bought";
            w.Log($"{d.Name} bought its peace: {Money.Credits(sum)} to {(chair != null ? chair.Name : "the Reach")}, and a war that nobody was fighting was over.");
            PeaceOnMap(w, n, d, reachWon: true);
            EndWar(w, n, d);
        }
        else if (w.Turn - Math.Max(n.WarSince, n.LastBattleTurn) >= ExhaustionTurns)
        {
            w.WorldFlags.Add("foreign_peace");
            w.Log($"The war with {Counted.Mid(d.Name)} guttered out: no fleet had met theirs in {ExhaustionTurns} years, and both sides let it lie.");
            if (n.OnMap) Bump(w, GutteredCounter, n);
            Unforced(w, n, d, negotiated: false);   // nobody won it and nobody negotiated: each side keeps what the score gives it, and nobody pays
            EndWar(w, n, d);
        }
    }

    /// <summary>The house of the Reach whose fleets won this war, by its own tally (docs/BEYOND.md, "Whose triumph"): the house with the most
    /// points to the Reach written against its name, from its battles, the worlds it took or freed, its sacks and the host it beat. A tie
    /// goes to the house with more battles and worlds won, then to the one whose points came last. Null when no house scored.</summary>
    public static string? Victor(World w, Nation n)
    {
        var r = w.BeyondWars.LastOrDefault(x => x.NationId == n.Id && x.Ended == 0);
        var points = new Dictionary<string, (int pts, int last)>(StringComparer.Ordinal);
        if (r != null)
            for (int i = 0; i < r.Events.Count; i++)
            {
                var e = r.Events[i];
                if (e.Reach <= 0 || e.By.Length == 0 || World.Outsider(e.By) || e.By == n.HouseId || w.House(e.By) == null) continue;
                var was = points.GetValueOrDefault(e.By);
                points[e.By] = (was.pts + e.Reach, i);
            }
        if (points.Count > 0)
            return points.OrderByDescending(p => p.Value.pts).ThenByDescending(p => w.Counter(WinsKey(p.Key, n.Id))).ThenByDescending(p => p.Value.last).ThenBy(p => p.Key, StringComparer.Ordinal).First().Key;
        return w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderByDescending(h => w.Counter(WinsKey(h.Id, n.Id))).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault(h => w.Counter(WinsKey(h.Id, n.Id)) > 0)?.Id;
    }

    /// <summary>Whether a nation that buys ends this war for money this year. It does when no battle has been fought in twelve years; or
    /// when, for four years running, there has been no battle and nobody has pressed it: no fleet of the Reach of three hulls or more at
    /// its march, over its worlds, or on its way to either. A fleet standing at the march keeps the war alive.</summary>
    private static bool BuysOff(World w, Nation n, NationDef d)
    {
        int quiet = w.Turn - Math.Max(n.WarSince, n.LastBattleTurn); string key = UnpressedKey(n);
        if (quiet >= ExhaustionTurns) return true;
        var own = Own(w, d); var marches = Marches(w, d);
        bool pressed = Watched(w, d) || w.Fleets.Values.Any(f => f.Moving && !f.IsAway && w.OfTheReach(f.OwnerId) && f.Strength >= MarchGuard && (own.Contains(f.DestinationId) || marches.Contains(f.DestinationId)));
        if (pressed || quiet == 0) { w.WorldCounters.Remove(key); return false; }
        int years = w.Counter(key) + 1; w.WorldCounters[key] = years;
        return years >= BuysPeaceAfter;
    }
    private static string UnpressedKey(Nation n) => "unpressed_years:" + n.Id;

    /// <summary>The war is over, however it ended: the scores are struck and every expedition against the nation turns for home.</summary>
    private static void EndWar(World w, Nation n, NationDef d)
    {
        bool ours = WasOurs(w, n);   // read before the war's counters are struck
        CloseRecord(w, n, d);          // and its record closed with them (D-12)
        w.WorldFlags.Remove("peace_awaits_us"); w.WorldFlags.Remove("peace_awaits_us:" + n.Id);   // a war won in the year its peace was put to you leaves nothing to answer (it left an alert with no question behind it)
        n.AtWar = false; n.BeganIt = false; n.LastWarEnd = w.Turn; w.WorldCounters.Remove(UnpressedKey(n));
        Mark(w, WarOverFlag, n);   // however it ended, it is over: for the reports of what the war left behind (docs/events/war.md)
        if (ours) Mark(w, OurWarOverFlag, n);   // and it was the player's house's war: for the reports of its own peace
        if (n.WarOf.Length > 0) w.WorldCounters.Remove(DefiedSinceKey(n.WarOf)); n.WarOf = ""; n.Defied = false; n.PeaceVoted = 0; w.WorldCounters.Remove(ComeHomeKey(n));
        n.MovedBy = ""; n.KeepFor = ""; n.TributeFor = ""; w.WorldCounters.Remove(ChairAskKey + n.Id); w.WorldCounters.Remove(ChairYearKey + n.Id);
        foreach (var h in w.Houses.Keys.ToList()) { w.WorldCounters.Remove(WinsKey(h, n.Id)); w.WorldCounters.Remove(FoughtKey(h, n.Id)); }
        foreach (var f in Expeditions(w, n.Id).ToList()) GoHome(w, f, d, "is recalled: the war is over");
        FleetSystem.RefreshWarFlags(w);   // a war with a nation on the map ends the house's enmity with it (World.EnemiesOf)
        FleetSystem.StandDown(w);   // and a battle joined with its fleets is not fought (the playtest of 2026-12, B7)
        FreeCompanySystem.Released(w);   // and a free company hired for it leaves at its peace (round 1, J-11)
    }

    /// <summary>Was this war the player's house's own, for the reports of its peace (docs/events/war.md)? It was if it was the house's
    /// private war; or if it was the Reach's and the house was in it: the nation is on the map (every house of the Reach is its enemy,
    /// World.EnemiesOf), or a fleet of the house sailed against it beyond the Reach (one still away, or one that fought there).</summary>
    public static bool WasOurs(World w, Nation n)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null || !w.OfTheReach(mine)) return false;
        if (n.WarOf.Length > 0) return n.WarOf == mine;
        return n.OnMap || Expeditions(w, n.Id).Any(f => f.OwnerId == mine) || w.Counter(FoughtKey(mine, n.Id)) > 0 || w.Counter(WinsKey(mine, n.Id)) > 0;
    }
    /// <summary>The battles a house's fleets have fought beyond the Reach in this war with a nation, won or lost: struck with the war.</summary>
    public static string FoughtKey(string houseId, string nationId) => $"expedition_fought:{houseId}:{nationId}";

    private static void Tribute(World w, Nation n, NationDef d, string? mine)
    {
        var with = n.TreatyWith.Length > 0 && w.OfTheReach(n.TreatyWith) ? w.House(n.TreatyWith) : null;   // the house whose own war it was, if it was one's
        var payer = with ?? RegionSystem.CapitalHolder(w);
        if (n.PaidUntil > 0 && !n.AtWar)
        {   // the Reach pays this nation: what a lost war cost when there was nothing to cede
            if (n.PaidUntil <= w.Turn) { n.PaidUntil = 0; w.Log($"The Reach paid {Counted.Mid(d.Name)} its last tribute. The treaty was done."); }
            else if (payer != null) { payer.Treasury.Credits -= d.Tribute; Bump(w, PaidCounter, n, d.Tribute); Presentation.TurnStages.Note(w, payer, $"Tribute paid to {Counted.Mid(d.Name)}", -d.Tribute); }
        }
        if (n.Vassal) { Clientage(w, n, d); return; }
        if (n.SubduedUntil == w.Turn) { n.Disposition = d.Disposition; w.WorldFlags.Add("nation_freed"); w.Log($"{d.Name} paid its last tribute; the treaty was done and its envoys went home."); return; }
        if (!n.Subdued(w.Turn)) return;
        var chair = with ?? RegionSystem.CapitalHolder(w); if (chair == null) return;
        chair.Treasury.Credits += d.Tribute; w.WorldCounters[TributeCounter] = w.Counter(TributeCounter) + d.Tribute; Presentation.TurnStages.Note(w, chair, $"Tribute from {Counted.Mid(d.Name)}", d.Tribute);
    }
}
