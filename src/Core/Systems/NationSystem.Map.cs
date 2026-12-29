using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A nation on the map (docs/BEYOND.md, stages 1 and 2; the owner's word of 2026-11-18: "add in the khanate first"). A nation whose
/// worlds are on this map is given a house to hold them, its ruler and its commander become people of the Reach's world, and its strength
/// becomes real fleets. The Reach is at war with that house, every house of it, while the Senate's war with the nation lasts; fleets reach it
/// by the lanes and fight by the ordinary rules; what they win and lose moves the war's tally; and taking its capital ends the war. A
/// nation that is not on the map goes on as it did. RNG-free.</summary>
public sealed partial class NationSystem
{
    public const string RulerChar = "nation_ruler", CommanderChar = "nation_commander", ForeignChar = "foreign", OnMapFlag = "nation_on_the_map", CapitalTakenFlag = "nation_capital_taken", FallenFlag = "nation_fallen";
    public const string WorldsTakenCounter = "nation_worlds_taken", WorldsLostCounter = "reach_worlds_occupied", WorldsReturnedCounter = "reach_worlds_returned", WorldsCededCounter = "reach_worlds_ceded", MapBattlesCounter = "battles_with_nations", MapWinsCounter = "battles_won_against_nations", CapitalsCounter = "nation_capitals_taken", FallenCounter = "nations_fallen", HostsCounter = "nation_hosts_sailed";
    /// <summary>What a battle on the map the Reach wins counts in the tally, by the hulls of theirs it beat (<see cref="BattleOnMap"/>).</summary>
    public static int BeatenPoints(int beaten) => beaten < 0 ? ScorePerBattle : Math.Clamp(1 + beaten, ScorePerBattle, WarLedger.BattleMost);
    /// <summary>The tally's rule in words, the same on every screen that says it.</summary>
    public const string TallyRule = "a battle won is 1, and 1 more for each hull of theirs beaten, from 2 to 4; a squadron of the Reach beaten, 1 to them; a world taken or freed, 3";
    public const int ScorePerWorld = 3, HomeShare = 2, PurseFloor = 60, FuelFloor = 30, StoresFloor = 25, HostReach = 3, HostLeast = 3, HostRested = 60, HostSupplied = 70, HostSpent = 40, SiegeSlow = 2, ScoreSkirmish = 1;
    /// <summary>A host goes only where its crews come at this readiness or better, and meets a fleet only at this chance in 100 or better by
    /// its staff's reckoning (round 3, the war gamer's 4).</summary>
    public const int HostArrive = 50, HostSeek = 60;
    public const string FreedCounter = "reach_worlds_freed", RisenCounter = "steppe_worlds_risen", GivenUpCounter = "nation_worlds_given_up";
    public const int RiseYears = 3;
    public static string UnheldKey(string holdingId) => "unheld_years:" + holdingId;
    private static string SortieKey(Fleet f) => "host_goes_home:" + f.Id;
    /// <summary>What happened on the map this year, for the reports. Some of it is raised by the fleets before this system's own tick, so
    /// these are not cleared with <see cref="TurnFlags"/>: each is stamped with its year and struck out at the tick of the year after.</summary>
    public static readonly string[] MapFlags = { "nation_host_sails", "reach_world_occupied", "our_world_occupied", "world_freed_by_us", "world_freed_for_us", "reach_world_ceded", "steppe_world_restless", "steppe_world_lost", "steppe_world_rose", GivenUpFlag, CapitalTakenFlag, FallenFlag, "host_beaten_by_us",
        "peace_negotiated", "peace_negotiated_by_us", "nation_client", "client_breaks", "reach_pays_tribute", "white_peace", "great_ruler_raised", "great_ruler_dead", "great_ruler_strikes", "world_sacked", "world_sacked_by_us", "private_war", "private_war_by_us", "peace_awaits_us", "peace_defied", "peace_defied_by_us", "peace_made",
        "nation_hires", "ransom_offered", "city_ransomed", "tribute_stopped", "world_plundered_by_us", "nation_bought_peace", "nation_strikes", "nation_comes_back", "world_yields_to_us", "nation_decays", "treasure_taken", "treasure_taken_by_us", InvasionFlag, WarOverFlag, OurWarOverFlag };
    /// <summary>A war with a nation has ended this year, however it ended: won, lost, negotiated, voted or guttered out.</summary>
    public const string WarOverFlag = "nation_war_over";
    /// <summary>A world of the nation's that the player's house held was given up to it at the peace. Not "steppe_world_lost", which is
    /// a world that rose with no fleet over it, and whose reports say so (the playtest of 2026-12, C7: "The Camps Rise" for a world
    /// given up at the peace).</summary>
    public const string GivenUpFlag = "steppe_world_given_up";
    /// <summary>The same, for a war the player's house was in (<see cref="NationSystem.WasOurs"/>): what the reports of the house's own
    /// peace read (docs/events/war.md). A war the Reach fought without the house, or another house's own war, does not raise it.</summary>
    public const string OurWarOverFlag = "our_nation_war_over";
    /// <summary>Raise a year's flag, and the same flag for the nation it is about ("flag:nation"), so a report can be written for one nation.</summary>
    public static void Mark(World w, string flag, Nation? n = null)
    {
        w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn;
        if (n != null) { w.WorldFlags.Add(flag + ":" + n.Id); w.WorldCounters["mark:" + flag + ":" + n.Id] = w.Turn; }
    }
    private static void ClearMarks(World w)
    {
        // the end of a war is news for a year longer: a war that ends after the year's briefing (a peace the player makes, a vote of the
        // Senate) is read at the next one, not struck out before it (docs/events/war.md)
        static string Base(string f) => f.Contains(':') ? f[..f.IndexOf(':')] : f;
        foreach (var f in w.WorldFlags.Where(f => MapFlags.Contains(Base(f)) && w.Counter("mark:" + f) < w.Turn - (Base(f) is WarOverFlag or OurWarOverFlag ? 1 : 0)).ToList()) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        if (!w.HasFlag("world_sacked")) foreach (var c in w.Characters.Values.Where(c => c.Flags.Contains(SackerChar))) c.Flags.Remove(SackerChar);
    }
    /// <summary>Count something once for the Reach and once for the nation it concerns ("key:nation"), so each nation on the map can be measured.</summary>
    /// <summary>The years a nation's hosts came through the march (round 2, B-09: "came twice, ten years apart, word for word"): how many
    /// years a host came in, the first and the one before this, so the second is told as the second.</summary>
    public static string HostTimesKey(string nationId) => "host_times:" + nationId;
    public static string HostFirstKey(string nationId) => "host_first:" + nationId;
    public static string HostPrevKey(string nationId) => "host_prev:" + nationId;
    public static string HostLastKey(string nationId) => "host_last:" + nationId;
    private static void HostYear(World w, Nation n)
    {
        int year = w.YearOfRecord, last = w.Counter(HostLastKey(n.Id));
        if (last == year && w.WorldCounters.ContainsKey(HostLastKey(n.Id))) return;
        if (w.WorldCounters.ContainsKey(HostLastKey(n.Id))) w.WorldCounters[HostPrevKey(n.Id)] = last; else w.WorldCounters[HostFirstKey(n.Id)] = year;
        w.WorldCounters[HostLastKey(n.Id)] = year; w.WorldCounters[HostTimesKey(n.Id)] = w.Counter(HostTimesKey(n.Id)) + 1;
    }
    private static void Bump(World w, string key, Nation n, int by = 1) { w.WorldCounters[key] = w.Counter(key) + by; w.WorldCounters[key + ":" + n.Id] = w.Counter(key + ":" + n.Id) + by; }
    public const string PlunderCounter = "plunder_from_nations", HiredCounter = "nation_hulls_hired", RansomedCounter = "nation_worlds_ransomed", TributeStoppedCounter = "tribute_stopped_early", WonCounter = "wars_won_on_the_map", LostOnMapCounter = "wars_lost_on_the_map", GutteredCounter = "wars_guttered_on_the_map", SentCounter = "fleets_sent_against_nations";
    public const int PlunderPerWorld = 2, RansomPerWealth = 4, UnwatchedYears = 3, RansomWaits = 2, BuysPeaceAfter = 4, BoughtPeaceTributes = 4;
    public const string BoughtPeaceCounter = "wars_bought_off";
    /// <summary>Worlds of a nation's a house of the Reach kept at a peace that gave the rest up, because the Senate wrote it in on the mover's asking.</summary>
    public const string KeptAtPeaceCounter = "worlds_kept_at_peace";
    public static string RansomKey(string holdingId) => "ransom_offered:" + holdingId;
    private static string UnwatchedKey(Nation n) => "unwatched_years:" + n.Id;
    public static string UnwatchedKeyOf(Nation n) => UnwatchedKey(n);
    /// <summary>Whether a fleet of the Reach of three hulls or more stands at the nation's march or over one of its worlds.</summary>
    public static bool Watched(World w, NationDef d) { var own = Own(w, d); return Guard(w, d) != null || w.Fleets.Values.Any(f => !f.IsAway && !f.Moving && w.OfTheReach(f.OwnerId) && f.Strength >= MarchGuard && own.Contains(f.SystemId)); }
    private static string HiredKey(Nation n) => "hired_in_war:" + n.Id;
    /// <summary>A mercantile nation would rather buy than fight: it does not come through the march, it hires when attacked, it sues early and it buys its worlds back.</summary>
    public static bool Buys(NationDef d) => d.Temper == "mercantile";
    /// <summary>The lead at which the nation sues for peace: its threshold, or half of it for one that would rather buy than fight.</summary>
    public static int SuesAt(Nation n, NationDef d) => n.OnMap && Buys(d) ? (d.Threshold + 1) / 2 : d.Threshold;
    /// <summary>Whether its host comes through the march in a war: the aggressive always; any other only under a warlike ruler; and a
    /// nation whose definition says never, never.</summary>
    public static bool ComesOut(Nation n, NationDef d) => Great(n) || (d.Sorties != "never" && (d.Sorties == "always" || d.Temper == "aggressive" || n.Ruler?.Nature == "warlike"));   // (one of the great leads out even a nation that never leaves home)
    /// <summary>How a nation's fleets fight hull for hull, in hundredths: the same figures its temper gave it off the map.</summary>
    public static int MettleOf(NationDef d) => d.Mettle > 0 ? d.Mettle : d.Temper switch { "defensive" => 125, "mercantile" => 80, "decaying" => 85, _ => 100 };
    private static HashSet<string> Own(World w, NationDef d) => Worlds(w, d).Select(x => x.System).ToHashSet();

    /// <summary>A nation's own worlds in this game: those written for it and, where the game was begun on a larger map, a world on every
    /// system the map grew in its space (docs/GALAXY_SIZE.md). Nothing is stored: the list follows from the map.</summary>
    public static IReadOnlyList<NationWorld> Worlds(World w, NationDef d)
    {
        var written = Written(w, d); var g = w.Galaxy; if (g == null || w.GalaxyScale <= 100 || written.Count == 0) return written;
        var regions = written.Select(x => g.System(x.System)?.RegionId ?? "").Where(r => g.Region(r)?.Ring == Praetoria.Core.Galaxy.Ring.Beyond).ToHashSet();
        if (regions.Count == 0) return written;
        string hid = Nation.HouseIdFor(d.Id);
        var grown = g.Systems.Values.Where(s => s.Grown && regions.Contains(s.RegionId)).OrderBy(s => s.Id, StringComparer.Ordinal)
            .Select(s => new NationWorld($"{hid}_{s.Id}", s.Id, s.Name, s.PlanetClass switch { "terran" or "ocean" => "agri_world", "forge" => "forge_world", "gas" => "orbital_yard", "belt" => "mining_belt", "barren" => "fortress", _ => "frontier_colony" },
                14 + (int)(Hash("pop:" + s.Id) % 20), false)).ToList();
        return grown.Count == 0 ? written : written.Concat(grown).ToList();
    }

    /// <summary>The worlds written for a nation that this game's map has: all of them, except in a game begun before its lands were made wider,
    /// which keeps the map it was begun on (docs/GALAXY.md, "The whole map"). A map with none of them, or none at all, gives the full list.</summary>
    private static IReadOnlyList<NationWorld> Written(World w, NationDef d)
    {
        if (w.Galaxy is not { } g || d.Worlds.All(x => g.System(x.System) != null)) return d.Worlds;
        var here = d.Worlds.Where(x => g.System(x.System) != null).ToList(); return here.Count == 0 ? d.Worlds : here;
    }
    /// <summary>Whether this game's map has room for a nation: its capital is on it, or the map has no nation's worlds at all (the nations are
    /// then off the map together). A game begun before a nation was written is not given one with nowhere to stand.</summary>
    private static bool HasPlace(World w, NationCatalog cat, NationDef d) =>
        w.Galaxy is not { } g || Seat(d) is not { } seat || g.System(seat) != null || !cat.Defs.Any(x => Seat(x) is { } s && g.System(s) != null);
    private static string? Seat(NationDef d) => (d.Worlds.FirstOrDefault(x => x.Capital) ?? d.Worlds.FirstOrDefault())?.System;

    /// <summary>A system past the rim in a region where no nation holds a world: the wilds between the nations (docs/GALAXY.md, "The whole map").</summary>
    public static bool Wild(World w, string systemId) => w.Galaxy is { } g && g.RingOf(systemId) == Praetoria.Core.Galaxy.Ring.Beyond && g.System(systemId) is { } s && WildRegion(w, s.RegionId);
    private static bool WildRegion(World w, string regionId) => regionId == Praetoria.Core.Galaxy.OpenCountry.Unlit || !w.Galaxy!.Systems.Values.Any(x => x.RegionId == regionId && w.PlanetHolder(x.Id) is { } h && w.NationOfHouse(h) != null);
    /// <summary>Every system of the wilds, asked once for a whole map of them (docs/UNLIT.md).</summary>
    public static HashSet<string> Wilds(World w)
    {
        if (w.Galaxy is not { } g) return new(); var wild = g.Regions.Where(r => r.Ring == Praetoria.Core.Galaxy.Ring.Beyond && WildRegion(w, r.Id)).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        return g.Systems.Values.Where(s => wild.Contains(s.RegionId)).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
    }

    public static bool OnMap(World w, string nationId) => w.Nation(nationId)?.OnMap == true;
    private static string GuardId(Nation n) => n.HouseId + "_guard";
    private static bool IsGuard(Nation n, Fleet f) => f.Id.StartsWith(GuardId(n), StringComparison.Ordinal);

    /// <summary>Put a nation on the map, if this map has its worlds and nobody holds them: a house, its worlds, its ruler and commander as
    /// people, and its strength as two fleets, the guard of the capital and the host nearest the march. Any fleet that was on its way to
    /// the nation the old way, off the map, is called home.</summary>
    public static void Place(World w, Nation n, NationDef d, string defaultClass = "frigate")
    {
        if (n.OnMap || n.Fallen || d.House == null || d.Worlds.Count == 0 || w.Galaxy == null) return;
        string hid = Nation.HouseIdFor(n.Id);
        if (w.Houses.ContainsKey(hid) || w.Galaxy.System(Seat(d)!) == null || Written(w, d).Any(x => w.Holdings.ContainsKey(x.Id) || w.PlanetHolder(x.System) != null)) return;
        People(w, n, d);
        var house = new House { Id = hid, Name = d.House.Name, AccentColor = d.House.Accent, Title = d.House.Title, Legitimacy = d.House.Legitimacy, Culture = d.Culture.Length > 0 ? d.Culture : "reach" };
        house.Treasury.Credits = PurseFloor + 20; house.Treasury.Helium3 = FuelFloor + 10; house.Treasury.Materials = StoresFloor; house.Treasury.Manpower = StoresFloor;
        w.Houses[house.Id] = house; n.HouseId = house.Id; n.Wealth = d.Wealth; n.Mettle = MettleOf(d); n.Walls = d.Walls; n.Treasure = d.Treasure; n.Titles = d.Titles; n.Regalia = d.Regalia;
        var capital = d.Worlds.FirstOrDefault(x => x.Capital) ?? d.Worlds[0]; n.CapitalSystemId = capital.System;
        var ruler = Embody(w, n, d, n.Ruler!, ruler: true); var commander = Embody(w, n, d, n.Commander!, ruler: false);
        foreach (var x in Worlds(w, d))
        {
            if (w.Holdings.ContainsKey(x.Id) || w.PlanetHolder(x.System) != null) continue;   // (only a system the map grew can be taken already; the written ones were checked above)
            w.Holdings[x.Id] = new Holding { Id = x.Id, OwnerId = house.Id, Name = x.Name, Specialization = x.Specialization, SystemId = x.System, Population = x.Population, GovernorId = ruler.Id, Culture = house.Culture };
        }
        var marches = Marches(w, d); string border = Border(w, n, d);
        int total = Math.Max(2, n.Strength), home = GuardShare(d, total), afield = Math.Max(0, total - home);
        Raise(w, GuardId(n), GuardName(d, capital.Name), house.Id, capital.System, home, ruler.Id, defaultClass);
        for (int i = 0; i < d.Hosts; i++)
        {   // the hulls in the field are shared among its hosts; the first, the largest, is the commander's
            int share = afield / d.Hosts + (i < afield % d.Hosts ? 1 : 0); if (share <= 0) continue;
            Raise(w, house.Id + "_host" + (i == 0 ? "" : "_" + (i + 1)), HostName(d, i), house.Id, border, share, i == 0 ? commander.Id : "", defaultClass);
        }
        foreach (var f in Expeditions(w, n.Id).ToList()) GoHome(w, f, d, "is called home");
        w.WorldFlags.Add(OnMapFlag);
        w.Log($"Beyond {string.Join(" and ", marches.Select(m => w.Galaxy.System(m)?.Name ?? m))} lay the worlds of {Counted.Mid(d.Name)}: {string.Join(", ", Written(w, d).Take(4).Select(x => w.Galaxy.System(x.System)?.Name ?? x.System))}{(Worlds(w, d).Count > 4 ? $" and {Worlds(w, d).Count - 4} more" : "")}. {Styled(d, n.Ruler, true)} sat at {w.Galaxy.System(capital.System)?.Name}.");
    }

    private static string GuardName(NationDef d, string capital) => d.GuardName.Length > 0 ? d.GuardName : $"The Guard of {capital.Replace("The ", "")}";
    private static string HostName(NationDef d, int i = 0) => (d.HostName.Length > 0 ? d.HostName : $"The Host of {Counted.Mid(d.Name)}") + (d.Hosts > 1 ? i switch { 0 => ", First Division", 1 => ", Second Division", _ => ", Third Division" } : "");
    /// <summary>How many of its hulls stay with the ruler: half for a nation with one host, a third for one with two.</summary>
    public static int GuardShare(NationDef d, int total) => Math.Max(2, total / (d.Hosts + 1));

    /// <summary>The nation's world nearest its march that it still holds: where its host stands at peace. Its capital if it holds nothing else.</summary>
    public static string Border(World w, Nation n, NationDef d)
    {
        var marches = Marches(w, d);
        int Far(string sys) => marches.Select(m => w.Galaxy!.Hops(m, sys)).Where(h => h >= 0).DefaultIfEmpty(99).Min();
        var own = Own(w, d);
        return w.HoldingsOf(n.HouseId).Where(h => h.IsPlanet && own.Contains(h.SystemId)).Select(h => h.SystemId).Distinct()
            .OrderBy(Far).ThenBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? n.CapitalSystemId;
    }

    private static void Raise(World w, string id, string name, string houseId, string systemId, int hulls, string admiralId, string defaultClass)
    {
        var f = new Fleet { Id = id, Name = name, OwnerId = houseId, SystemId = systemId, AdmiralId = admiralId, Readiness = 90, Loyalty = 85, Supply = 100 };
        f.Ships[defaultClass] = hulls; f.Recount(); w.Fleets[id] = f;
    }

    /// <summary>A person of the nation becomes a person of the Reach's world: someone who can command a fleet, be met in battle, and be killed.</summary>
    private static Character Embody(World w, Nation n, NationDef d, NationPerson p, bool ruler)
    {
        string id = $"{n.HouseId}_{(ruler ? "ruler" : "commander")}_{n.NamesUsed}_{w.Turn}"; int k = 0; while (w.Characters.ContainsKey(id)) id = $"{n.HouseId}_{(ruler ? "ruler" : "commander")}_{n.NamesUsed}_{w.Turn}_{++k}";
        var c = new Character { Id = id, Name = p.Name, HouseId = n.HouseId, Age = p.Age, Sex = Hash("sex:" + p.Name) / 7 % 2 == 0 ? "male" : "female", CareerTrack = "military", CareerRank = ruler ? 4 : 3 };
        c.Skills["tactics"] = ruler ? 3 : Math.Clamp(p.Skill, 1, 9); c.Skills["gunnery"] = ruler ? 2 : Math.Max(1, p.Skill - 2); c.Skills["leadership"] = 3;
        c.NatureTraits.Add(ruler ? p.Nature switch { "warlike" => "Ruthless", "grasping" => "Ambitious", "mild" => "Honorable", _ => "Just" } : "Proud");
        c.Flags.Add(ForeignChar); c.Flags.Add(ruler ? RulerChar : CommanderChar);
        w.Characters[id] = c; w.Pools[id] = ActionPools.ForNpc(); w.House(n.HouseId)?.Members.Add(id); p.CharacterId = id;
        return c;
    }

    /// <summary>Once a year for a nation on the map: its people and the persons who stand for them are kept in step (a ruler or commander
    /// killed on the map is dead, and is followed); its fleets are led by them; its strength is what its fleets hold, and grows back at
    /// home; its house does not go hungry; its host is sent where it should be; a nation whose capital is taken while the war lasts is
    /// beaten, and one with no world left is no more.</summary>
    private void Keep(World w, Nation n, NationDef d, bool afterTheWar = false)
    {
        if (!n.OnMap || n.Fallen) return;
        var house = w.House(n.HouseId); if (house == null) { n.HouseId = ""; return; }
        People(w, n, d); n.Wealth = d.Wealth; n.Mettle = MettleOf(d); n.Walls = d.Walls;
        if (!w.HoldingsOf(house.Id).Any(h => h.IsPlanet)) { Fall(w, n, d); return; }
        // the ruler: dead on the map is dead; a new one needs a person
        if (n.Ruler!.CharacterId.Length > 0 && w.Char(n.Ruler.CharacterId) is not { Alive: true }) Succeed(w, n, d, killed: true);
        if (n.Ruler!.CharacterId.Length == 0)
        {
            var general = w.Foreigners().FirstOrDefault(c => c.HouseId == house.Id && c.Name == n.Ruler.Name);   // the commander who took the chair is the same person
            foreach (var old in w.Foreigners().Where(c => c.HouseId == house.Id && c.Flags.Contains(RulerChar) && c != general).ToList()) { old.Flags.Remove(RulerChar); old.Alive = false; }
            if (general != null) { general.Flags.Remove(CommanderChar); general.Flags.Add(RulerChar); general.CareerRank = 4; n.Ruler.CharacterId = general.Id; }
            else Embody(w, n, d, n.Ruler, ruler: true);
        }
        if (n.Commander!.CharacterId.Length > 0 && w.Char(n.Commander.CharacterId) is not { Alive: true })
        {
            Bump(w, CommandersFallenCounter, n);
            w.Log($"{Styled(d, n.Commander, false)} of {Counted.Mid(d.Name)} was dead. Someone new, and greener, had the command.");
            n.Commander = NewCommander(w, n, d);
        }
        if (n.Commander!.CharacterId.Length == 0)
        {
            foreach (var old in w.Foreigners().Where(c => c.HouseId == house.Id && c.Flags.Contains(CommanderChar)).ToList()) { old.Flags.Remove(CommanderChar); old.Alive = false; }
            Embody(w, n, d, n.Commander, ruler: false);
        }
        foreach (var (p, c) in new[] { (n.Ruler, w.Char(n.Ruler.CharacterId)), (n.Commander, w.Char(n.Commander.CharacterId)) }) if (c != null) c.Age = p.Age;
        foreach (var hd in w.HoldingsOf(house.Id)) hd.GovernorId = n.Ruler.CharacterId;

        // a world of its own that a house of the Reach holds does not stay held without a fleet over it: easy to take, impossible to hold.
        // While the nation pays tribute its people keep quiet, and while a ransom is on offer; after that, so many years without a garrison and they rise
        if (!afterTheWar) foreach (var x in Worlds(w, d))
        {
            if (w.Holding(x.Id) is not { } hw || hw.OwnerId == house.Id || !w.OfTheReach(hw.OwnerId)) { w.WorldCounters.Remove(UnheldKey(x.Id)); continue; }
            if (d.HoldYears <= 0 || n.Subdued(w.Turn) || w.Counter(RansomKey(x.Id)) > 0 || FleetSystem.StrengthAt(w, hw.OwnerId, hw.SystemId) >= MarchGuard) { w.WorldCounters.Remove(UnheldKey(x.Id)); continue; }   // a state's worlds do not rise of themselves: it comes back for them
            int years = w.Counter(UnheldKey(x.Id)) + 1; w.WorldCounters[UnheldKey(x.Id)] = years;
            if (years < d.HoldYears) { if (hw.OwnerId == w.Protagonist?.HouseId) Mark(w, "steppe_world_restless", n); continue; }
            string was = hw.OwnerId; hw.OwnerId = house.Id; hw.FormerOwnerId = ""; hw.GovernorId = n.Ruler.CharacterId; hw.Unrest = Math.Max(0, hw.Unrest - 20); w.WorldCounters.Remove(UnheldKey(x.Id)); w.Sieges.Remove(hw.Id);
            Bump(w, RisenCounter, n); Mark(w, "steppe_world_rose", n); if (was == w.Protagonist?.HouseId) Mark(w, "steppe_world_lost", n);
            w.Log($"{hw.Name} rose: no fleet of {w.House(was)?.Name ?? was} had stood over it in {d.HoldYears} years, and it was {Counted.Whose(d.Name)} again.");
        }
        if (!afterTheWar) Dealings(w, n, d);
        // what its worlds give a house of the Reach that holds them (the Compact's isotope fields), a year
        if (!afterTheWar && d.Yields.Count > 0) foreach (var x in Worlds(w, d))
        {
            if (w.Holding(x.Id) is not { } hw || hw.OwnerId == house.Id || !w.OfTheReach(hw.OwnerId) || w.House(hw.OwnerId) is not { } holder) { w.WorldCounters.Remove(YieldSinceKey(x.Id)); continue; }
            foreach (var (good, units) in d.Yields.OrderBy(k => k.Key, StringComparer.Ordinal)) { holder.Treasury.Add(good, units); Bump(w, YieldCounter, n, units); }
            if (w.Counter(YieldSinceKey(x.Id)) == 0)
            {
                w.WorldCounters[YieldSinceKey(x.Id)] = Math.Max(1, w.Turn); if (holder.Id == w.Protagonist?.HouseId) Mark(w, "world_yields_to_us", n);
                w.Log($"{hw.Name} worked for {holder.Name} now: {string.Join(", ", d.Yields.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{Money.Of(k.Key, k.Value)} {k.Key}"))} a year, for as long as it was held.");
            }
        }
        // an empire in decay strikes a hull from its lists every ten years, down to a remnant
        if (!afterTheWar && d.Temper == "decaying" && !Great(n) && w.Turn % (RegenEvery * 2) == 0)
        {
            var largest = w.Fleets.Values.Where(f => f.OwnerId == house.Id).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
            if (largest != null && w.Fleets.Values.Where(f => f.OwnerId == house.Id).Sum(f => f.Strength) > DecayFloor)
            {
                string cls = FleetSystem.ShedHull(w, largest); Bump(w, DecayedCounter, n); Mark(w, "nation_decays", n);
                Presentation.Said.Keep(w, Presentation.Said.HullsLeft, $"{d.Name} has {Counted.Hulls(w.Fleets.Values.Where(f => f.OwnerId == house.Id).Sum(f => f.Strength))} left");   // so the report of it is not word for word the last (B-21)
                // and which hull it was, of which fleet (round 4, the events audit: "another hull from the lists" named none)
                Presentation.Said.Keep(w, Presentation.Said.HullStruck, $"{Counted.A(cls.Length > 0 ? _fleets.Classes.Resolve(cls).Name.ToLowerInvariant() : "hull")} of {Counted.Mid(largest.Name)}");
                w.Log($"{d.Name} struck another hull from its lists. It was not lost in battle: there was nobody to pay for it.");
            }
        }

        // the capital: lost while the war lasts, the war is lost; lost and the war over, the ruler sits somewhere else
        if (w.PlanetHolder(n.CapitalSystemId) != house.Id)
        {
            if (n.AtWar) TallyTo(w, n, n.ScoreNation + d.Threshold, "capital", w.Galaxy?.System(n.CapitalSystemId)?.Name ?? n.CapitalSystemId, w.PlanetHolder(n.CapitalSystemId) ?? "");
            else
            {
                var seat = w.HoldingsOf(house.Id).Where(h => h.IsPlanet && h.SystemId.Length > 0).OrderByDescending(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).First();
                n.CapitalSystemId = seat.SystemId; w.Log($"{Styled(d, n.Ruler, true)} of {Counted.Mid(d.Name)} sat at {seat.Name} now.");
            }
        }

        var fleets = w.Fleets.Values.Where(f => f.OwnerId == house.Id).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
        var guard = fleets.FirstOrDefault(f => IsGuard(n, f)); var hosts = fleets.Where(f => !IsGuard(n, f)).ToList(); var host = hosts.FirstOrDefault();   // the largest host is the commander's
        foreach (var f in fleets) f.AdmiralId = f == guard ? n.Ruler.CharacterId : f == host ? n.Commander.CharacterId : "";
        // strength is hulls, and it grows back at home while the nation holds its capital
        int hulls = fleets.Sum(f => f.Strength);
        bool hires = Buys(d) && n.AtWar;   // attacked, it pays for hulls: one a year while the war lasts
        bool great = Great(n); int cap = Cap(n, d);   // one of the great musters every year, half as many hulls again, and an empire in decay stops decaying
        if (!afterTheWar && w.PlanetHolder(n.CapitalSystemId) == house.Id && (hires || great || w.Turn % RegenEvery == 0) && hulls < cap && (d.Temper != "decaying" || great))
        {
            int add = hires ? 1 : Math.Min(Math.Max(1, d.Regen), cap - hulls); string cls = _fleets.Rules.DefaultClass;
            if (hires) { Bump(w, HiredCounter, n); if (w.Counter(HiredKey(n)) != n.WarSince + 1) { w.WorldCounters[HiredKey(n)] = n.WarSince + 1; Mark(w, "nation_hires", n); w.Log($"{d.Name} was hiring: sellswords' hulls were coming into its harbours, and would for as long as the war lasted."); } }
            var refit = hosts.Where(f => !f.Moving && w.PlanetHolder(f.SystemId) == house.Id).OrderBy(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();   // the weakest host that is at home
            var to = guard == null ? null : refit != null && guard.Strength >= GuardShare(d, cap) ? refit : guard;
            if (to == null) Raise(w, GuardId(n), GuardName(d, w.Galaxy?.System(n.CapitalSystemId)?.Name ?? "the capital"), house.Id, n.CapitalSystemId, add, n.Ruler.CharacterId, cls);
            else { if (to.Ships.Count == 0) to.Ships[cls] = to.Strength; to.Ships[cls] = to.Ships.GetValueOrDefault(cls) + add; to.Recount(); }
            if (hosts.Count < d.Hosts && guard != null && guard.Strength > GuardShare(d, cap) + HostLeast)
            {   // a host was lost: when the guard has hulls to spare, a new one is raised from it
                int give = guard.Strength - GuardShare(d, cap); if (guard.Ships.Count == 0) guard.Ships[cls] = guard.Strength;
                guard.Ships[cls] = Math.Max(0, guard.Ships.GetValueOrDefault(cls) - give); guard.Recount();
                Raise(w, $"{house.Id}_host_{w.Turn}", HostName(d, hosts.Count), house.Id, guard.SystemId, give, hosts.Count == 0 ? n.Commander.CharacterId : "", cls);
            }
            hulls += add;
        }
        n.Strength = hulls;
        house.Treasury.Credits = Math.Max(house.Treasury.Credits, PurseFloor); house.Treasury.Helium3 = Math.Max(house.Treasury.Helium3, FuelFloor);
        house.Treasury.Materials = Math.Max(house.Treasury.Materials, StoresFloor); house.Treasury.Manpower = Math.Max(house.Treasury.Manpower, StoresFloor);

        // where its fleets should be
        var bound = new HashSet<string>();   // where its other hosts already are or are going, so two hosts do not make for the same world
        if (!afterTheWar) foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.Moving).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).ToList())
        {
            // a nation that never leaves home turns out everything it has when it is invaded: its guard meets an intruder in its own space
            // beside the militia, and goes back to the capital when there is none
            bool turnsOut = IsGuard(n, f) && d.Sorties == "never" && n.AtWar && !Great(n);
            string? to = f.Id == n.Invasion ? InvasionOrder(w, n, f)   // an invasion's host goes for its world and holds it (docs/BEYOND.md, "Invasions")
                : turnsOut ? HostOrder(w, n, d, f, null, n.CapitalSystemId, _fleets) : IsGuard(n, f) ? (f.SystemId == n.CapitalSystemId ? null : n.CapitalSystemId) : HostOrder(w, n, d, f, bound, staff: _fleets);
            if (!IsGuard(n, f)) bound.Add(to ?? f.SystemId);
            if (!IsGuard(n, f) && f.Id != n.Invasion) SayHeldOff(w, n, d, f, to, _fleets);   // a host that will not come on says why (round 2, H-12)
            if (to == null || to == f.SystemId) continue;
            if (!FleetSystem.SetCourse(w, f, to, _fleets.Rules)) continue;   // at the pace, as every fleet sails (docs/MILITARY.md, "Several jumps a year")
            if (!IsGuard(n, f) && !Own(w, d).Contains(to))
            {
                Bump(w, HostsCounter, n); Mark(w, "nation_host_sails", n); HostYear(w, n);
                w.Log($"{f.Name} was through the march and bound for {Counted.Mid(w.Galaxy.System(to)?.Name ?? to)}: {Counted.Hulls(f.Strength)}{(f.AdmiralId == n.Commander.CharacterId ? $" under {Styled(d, n.Commander, false)}" : "")}.");
            }
        }
    }

    public const string StruckCounter = "wars_begun_by_nations", RevancheCounter = "wars_begun_for_a_world", YieldCounter = "yield_from_nations", DecayedCounter = "nation_hulls_decayed", TreasureCounter = "nation_treasures_taken";
    public const int DecayFloor = 4;
    private static string YieldSinceKey(string holdingId) => "yields_since:" + holdingId;
    public const int StrikeRest = 25, StrikeOneIn = 3, StrikeFit = 75, StrikeRegard = -10;
    /// <summary>What divides the Reach, if anything does: the great war, a civil war, a state in arms against it, or a standard raised against a throne.</summary>
    public static string? Divided(World w) =>
        GreatCrisisSystem.AtWar(w) ? "the great war" : w.CivilWar != null ? "the civil war" : w.Polities.Any(p => p.Recognised == 0) ? "a state in arms against the Reach" : w.Rising != null ? "a standard raised against the throne" : null;

    /// <summary>A nation that begins wars itself (docs/BEYOND.md, the Ardent Concord). It strikes when the Reach is divided and it has no
    /// love for it; or to take back a world of its own that a house of the Reach holds. Never while it pays tribute, is short of its
    /// strength, has fought within twenty-five years (one invasion a generation), or another war beyond the Reach is being fought. One year in three when it may.</summary>
    private void Strike(World w, Nation n, NationDef d)
    {
        if (!Begins(n, d) || !n.OnMap || n.Fallen || n.AtWar || n.Subdued(w.Turn) || n.PaidUntil > w.Turn || AtWar(w) != null) return;
        bool great = Great(n);   // one of the great needs no quarrel in the Reach: three years to gather the host, eight between wars
        if (n.LastWarEnd > 0 && w.Turn - n.LastWarEnd < ByBoldness(n, great ? GreatRest : StrikeRest)) return;   // the bold rest less between their wars
        if (great && w.Turn - n.Ruler!.GreatSince < GreatGathers) return;
        if (n.Strength * 100 < Cap(n, d) * StrikeFit) return;
        var lost = Worlds(w, d).Select(x => w.Holding(x.Id)).FirstOrDefault(h => h != null && h.OwnerId != n.HouseId && w.OfTheReach(h.OwnerId));
        string? why = lost != null ? $"to take back {lost.Name}" : great ? "to take what it can hold" : n.Disposition <= StrikeRegard && Divided(w) is { } rift ? $"while the Reach is divided by {rift}" : null;
        if (why == null || Hash($"strike:{n.Salt}:{n.Id}:{w.Turn}") / 7 % (uint)(great ? 2 : StrikeOneIn) != 0) return;
        n.AtWar = true; n.BeganIt = true; n.WarOf = ""; n.Defied = false; n.PeaceVoted = 0; n.WarSince = w.Turn; n.ScoreReach = 0; n.ScoreNation = 0; n.LastBattleTurn = w.Turn; n.Wars += 1; n.Disposition = Math.Max(-100, n.Disposition - 10);
        w.WorldCounters[WarsCounter] = w.Counter(WarsCounter) + 1; Bump(w, StruckCounter, n); if (lost != null) Bump(w, RevancheCounter, n);
        w.WorldFlags.Add("foreign_war"); w.WorldFlags.Add("foreign_war:" + n.Id); Mark(w, lost != null ? "nation_comes_back" : "nation_strikes", n); if (great) Mark(w, "great_ruler_strikes", n);
        w.Log($"{d.Name} made war on the Reach, {why}. {Styled(d, n.Ruler, true)} had given the order, and its fleets were at {w.Galaxy?.System(Border(w, n, d))?.Name ?? "its border"}.");
    }

    /// <summary>The dealings of a nation that would rather buy than fight (docs/BEYOND.md, the Free Cities): the player's answer to a
    /// ransom offered for a world of the nation's that the player's house holds; and tribute that stops when the Reach's fleets go home.</summary>
    private void Dealings(World w, Nation n, NationDef d)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var x in Worlds(w, d))
        {
            int since = w.Counter(RansomKey(x.Id)); if (since == 0) continue;
            var hw = w.Holding(x.Id);
            if (hw == null || hw.OwnerId != mine || mine == null) { w.WorldCounters.Remove(RansomKey(x.Id)); continue; }
            if (w.HasFlag("ransom_answer_take")) { Ransom(w, n, d, hw); w.WorldCounters.Remove(RansomKey(x.Id)); }
            else if (w.HasFlag("ransom_answer_keep")) { w.WorldCounters.Remove(RansomKey(x.Id)); n.Disposition = Math.Max(-100, n.Disposition - 10); w.Log($"{w.House(mine)?.Name} would not sell {hw.Name} back. {d.Name} would remember the price that was refused."); }
            else if (w.Turn - since >= RansomWaits) { w.WorldCounters.Remove(RansomKey(x.Id)); w.Log($"{d.Name} withdrew its offer for {hw.Name}: {RansomWaits} years, and no answer."); }
            else Mark(w, "ransom_offered", n);   // still on the table
        }
        // quick to pay tribute, and quicker to stop when the fleets go home
        if (!Buys(d) || !n.Subdued(w.Turn)) { w.WorldCounters.Remove(UnwatchedKey(n)); return; }
        if (Watched(w, d)) { w.WorldCounters.Remove(UnwatchedKey(n)); return; }
        int years = w.Counter(UnwatchedKey(n)) + 1; w.WorldCounters[UnwatchedKey(n)] = years;
        if (years < UnwatchedYears) return;
        n.SubduedUntil = w.Turn; w.WorldCounters.Remove(UnwatchedKey(n)); Bump(w, TributeStoppedCounter, n); Mark(w, "tribute_stopped", n);
        w.Log($"{d.Name} stopped paying: no fleet of the Reach had stood at its march or over its worlds in {UnwatchedYears} years, and it had counted them.");
    }

    /// <summary>A world of the nation's own, held by a house of the Reach, is bought back: the house is paid and the world goes home.</summary>
    private static void Ransom(World w, Nation n, NationDef d, Holding hw)
    {
        int sum = RansomPerWealth * d.Wealth; string was = hw.OwnerId;
        if (w.House(was) is { } holder) { holder.Treasury.Credits += sum; Presentation.TurnStages.Note(w, holder, $"{d.Name} bought {hw.Name} back", sum); }
        hw.OwnerId = n.HouseId; hw.FormerOwnerId = ""; hw.GovernorId = n.Ruler?.CharacterId ?? ""; w.Sieges.Remove(hw.Id); w.WorldCounters.Remove(UnheldKey(hw.Id));
        Bump(w, RansomedCounter, n); Mark(w, "city_ransomed", n);
        w.Log($"{d.Name} bought {hw.Name} back from {w.House(was)?.Name ?? was} for {Money.Credits(sum)}.");
    }

    /// <summary>What a victory over a nation on the map pays the house that won it: the nation's wealth for a fleet beaten, twice that for a world taken.</summary>
    private static int Plunder(World w, string houseId, Nation n, int credits, string what)
    {
        if (credits <= 0 || w.House(houseId) is not { } h) return 0;
        h.Treasury.Credits += credits; Bump(w, PlunderCounter, n, credits); Presentation.TurnStages.Note(w, h, $"Plunder {what}", credits);
        w.Log($"{h.Name} took {Money.Credits(credits)} of plunder {what}.");
        return credits;
    }

    /// <summary>The nation's last world is taken: it is no more. What it took from the Reach goes back; its fleets scatter; its people are gone.</summary>
    private static void Fall(World w, Nation n, NationDef d)
    {
        if (n.AtWar) { PeaceOnMap(w, n, d, reachWon: true); EndWar(w, n, d); }
        n.Fallen = true; n.Strength = 0; n.SubduedUntil = 0;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == n.HouseId).ToList()) w.Fleets.Remove(f.Id);
        foreach (var c in w.Foreigners().Where(c => c.HouseId == n.HouseId).ToList()) c.Alive = false;
        Bump(w, FallenCounter, n); Mark(w, FallenFlag, n);
        w.Log($"{d.Name} was no more: its last world was held from the Reach, its fleets were scattered, and nobody answered to the name of {d.RulerTitle}.");
    }

    /// <summary>A battle on the map between a house of the Reach and a nation's: it counts in the war's tally as a battle in the nation's own
    /// space did, and toward whose triumph it will be. The credits of plunder the winner took from the wreck, for the battle's result (the war
    /// gamer's W-21: "400 credits appeared that year with no line").</summary>
    /// <para>A battle the Reach wins counts by the hulls it beat (<paramref name="beaten"/>, sunk, taken and scattered): 1 and 1 more a hull, at
    /// least <see cref="ScorePerBattle"/> and at most <see cref="WarLedger.BattleMost"/>, as a battle between houses counts (the playtest of
    /// 2026-12, D11: nineteen of a host of 22 sunk at Castrum counted 2, as a skirmish with a remnant of three did). -1: not known, 2.</para>
    public static int BattleOnMap(World w, string winner, string loser, string place = "", int beaten = -1)
    {
        int taken = 0;
        var lost = w.NationOfHouse(loser); var won = w.NationOfHouse(winner);
        if (lost is { AtWar: true } && w.OfTheReach(winner))
        {
            Tally(w, lost, BeatenPoints(beaten), 0, "battle", place, winner); lost.LastBattleTurn = w.Turn; w.WorldCounters[WinsKey(winner, lost.Id)] = w.Counter(WinsKey(winner, lost.Id)) + 1;
            Bump(w, MapBattlesCounter, lost); Bump(w, MapWinsCounter, lost); w.WorldCounters[BattlesCounter] = w.Counter(BattlesCounter) + 1;
            taken = Plunder(w, winner, lost, lost.Wealth, place.Length > 0 ? $"from the wreck of their fleet at {place}" : "from the wreck of their fleet");
            if (lost.Commander != null) lost.Commander.Defeats++;
            if (winner == w.Protagonist?.HouseId) Mark(w, "host_beaten_by_us", lost);
        }
        else if (won is { AtWar: true } && w.OfTheReach(loser))
        {
            Tally(w, won, 0, ScoreSkirmish, "battle", place, loser); won.LastBattleTurn = w.Turn;   // a squadron swatted counts for less than a host beaten
            Bump(w, MapBattlesCounter, won); w.WorldCounters[BattlesCounter] = w.Counter(BattlesCounter) + 1;
            if (won.Commander != null) { won.Commander.Victories++; won.Commander.Skill = Math.Min(9, won.Commander.Skill + 1); if (w.Char(won.Commander.CharacterId) is { } c) c.Skills["tactics"] = Math.Max(c.Skill("tactics"), won.Commander.Skill); }
        }
        return taken;
    }

    /// <summary>A world changes hands between the Reach and a nation. A world of theirs taken counts three in the tally (their capital
    /// ends the war: see Keep). A world of the Reach's that they take counts three the other way, is theirs until it is freed or the
    /// peace, and sends their host home with what it took. A world freed counts three for the Reach, and for the house that freed it.</summary>
    public static void WorldTaken(World w, Holding h, string conqueror, string old, string? freedFor)
    {
        if (w.NationOfHouse(old) is { } lost && w.OfTheReach(conqueror))
        {
            if (freedFor != null) { if (h.IsPlanet) Bump(w, FreedCounter, lost); if (w.House(conqueror) is { } liberator && freedFor != conqueror) LegitimacyBook.Move(w, liberator, 1, LegitimacyBook.Beyond, "A world of the Reach freed from a nation"); }
            else if (h.IsPlanet)
            {
                Bump(w, WorldsTakenCounter, lost);
                if (h.SystemId == lost.CapitalSystemId)
                {
                    Bump(w, CapitalsCounter, lost); Mark(w, CapitalTakenFlag, lost);
                    if ((lost.Treasure > 0 || lost.Titles > 0) && w.House(conqueror) is { } taker)
                    {   // what was in its vaults, and the name of having taken them: once, for whoever is first
                        taker.Treasury.Credits += lost.Treasure; Presentation.TurnStages.Note(w, taker, "The vaults of a nation's capital, taken", lost.Treasure); LegitimacyBook.Move(w, taker, lost.Titles, LegitimacyBook.Beyond, "A nation's capital taken, and what it held"); Bump(w, TreasureCounter, lost, Math.Max(1, lost.Treasure));
                        Mark(w, conqueror == w.Protagonist?.HouseId ? "treasure_taken_by_us" : "treasure_taken", lost);
                        var crowned = WealthSystem.TakeRegalia(w, taker, lost.Regalia, lost.Id);
                        w.Log($"{taker.Name} opened the vaults under {h.Name}: {Money.Credits(lost.Treasure)}{(crowned != null ? $", and {crowned.Name} carried home through the Reach" : "")}.");
                        lost.Treasure = 0; lost.Titles = 0; lost.Regalia = "";
                    }
                }
                Plunder(w, conqueror, lost, PlunderPerWorld * lost.Wealth, $"out of {h.Name}"); if (conqueror == w.Protagonist?.HouseId) Mark(w, "world_plundered_by_us", lost);
            }
            if (!lost.AtWar || !h.IsPlanet) return;
            Tally(w, lost, ScorePerWorld, 0, "world", h.Name, conqueror); lost.LastBattleTurn = w.Turn; w.WorldCounters[WinsKey(conqueror, lost.Id)] = w.Counter(WinsKey(conqueror, lost.Id)) + 2;
        }
        else if (h.IsPlanet && w.NationOfHouse(conqueror) is { AtWar: true } took && w.OfTheReach(old))
        {
            Tally(w, took, 0, ScorePerWorld, "world", h.Name, old); took.LastBattleTurn = w.Turn; Bump(w, WorldsLostCounter, took); Mark(w, old == w.Protagonist?.HouseId ? "our_world_occupied" : "reach_world_occupied", took);
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == conqueror && !f.Moving && f.SystemId == h.SystemId)) w.WorldCounters[SortieKey(f)] = 1;   // one world a season: the host that took it goes home with it (unless it campaigns)
        }
    }

    /// <summary>The war with a nation on the map is over. If the Reach won, the worlds the nation took go back to the houses they were taken
    /// from. If the nation won, it keeps them. What the Reach took of the nation's it keeps either way. The nation's fleets go home.</summary>
    /// <param name="allBack">Everything goes home, both ways: a white peace, or a client left what is its own.</param>
    private static void PeaceOnMap(World w, Nation n, NationDef d, bool reachWon, bool allBack = false)
    {
        if (!n.OnMap) return;
        var ceded = new List<(string world, string from)>();   // the report names the world ceded (persona round 3, paradox 40: "which world?")
        var returned = new List<(string world, string to)>();
        foreach (var h in w.Holdings.Values.Where(h => h.OwnerId == n.HouseId && h.FormerOwnerId.Length > 0 && w.OfTheReach(h.FormerOwnerId) && !Worlds(w, d).Any(x => x.Id == h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            if (!reachWon && !allBack) { w.Log($"{h.Name} was ceded to {Counted.Mid(d.Name)} at the peace."); if (h.IsPlanet) ceded.Add((h.Name, w.House(h.FormerOwnerId)?.Name ?? "")); h.FormerOwnerId = ""; if (h.IsPlanet) { Bump(w, WorldsCededCounter, n); Mark(w, "reach_world_ceded", n); } continue; }
            string back = h.FormerOwnerId; h.OwnerId = back; h.FormerOwnerId = ""; h.Unrest = Math.Min(100, h.Unrest + 5);
            if (h.IsPlanet) { Bump(w, WorldsReturnedCounter, n); returned.Add((h.Name, back)); } w.Log($"{h.Name} was given back to {w.House(back)?.Name} at the peace.");
        }
        if (ceded.Count > 0) Presentation.Said.Keep(w, Presentation.Said.CededWorld, Presentation.Said.CededSays(ceded, Counted.Mid(d.Name)));
        // the worlds that come back are said, to whoever they come back to (the playtest of 2026-12, W20: worlds "taken by them" were the old
        // houses' again after the peace, and no brief said so)
        if (returned.Count > 0 && w.Protagonist?.HouseId is { } me && w.OfTheReach(me))
        {
            var said = returned.GroupBy(x => x.to).OrderByDescending(g => g.Key == me).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => $"{SenateSystem.AndList(g.Select(x => x.world).ToList())} to {(g.Key == me ? "your house" : w.House(g.Key)?.Name ?? g.Key)}").ToList();
            w.Tell(returned.Any(x => x.to == me) ? "good" : "info", $"At the peace with {Counted.Mid(d.Name)} the worlds it held of the Reach's go back: {SenateSystem.AndList(said)}", "military", n.HouseId);
        }
        // a nation that would rather buy than fight buys its worlds back at a peace it lost: the houses that hold them are paid, and the
        // player is asked (the offer waits two years)
        if (reachWon && !allBack && Buys(d)) foreach (var x in Worlds(w, d))
            if (w.Holding(x.Id) is { } held && held.OwnerId != n.HouseId && w.OfTheReach(held.OwnerId))
            {
                if (held.OwnerId == w.Protagonist?.HouseId) { w.WorldCounters[RansomKey(x.Id)] = w.Turn; Mark(w, "ransom_offered", n); w.Log($"{d.Name} offered {Money.Credits(RansomPerWealth * d.Wealth)} for {held.Name}, to have it back."); }
                else Ransom(w, n, d, held);
            }
        // and if the nation won, what the Reach took of its own worlds is given up
        if (!reachWon || allBack) foreach (var x in Worlds(w, d))
            if (w.Holding(x.Id) is { } hw && hw.OwnerId != n.HouseId && w.OfTheReach(hw.OwnerId))
            {
                if (n.KeepFor.Length > 0 && hw.OwnerId == n.KeepFor) { Bump(w, KeptAtPeaceCounter, n); w.Log($"{hw.Name} stayed {w.House(hw.OwnerId)?.Name ?? hw.OwnerId}'s: the peace the Senate voted left it the worlds it took."); continue; }   // the mover's terms (SenatePeace)
                string was = hw.OwnerId; hw.OwnerId = n.HouseId; hw.FormerOwnerId = ""; hw.GovernorId = n.Ruler?.CharacterId ?? ""; Bump(w, GivenUpCounter, n);
                if (was == w.Protagonist?.HouseId) Mark(w, GivenUpFlag, n);
                w.Log($"{hw.Name} was given up to {Counted.Mid(d.Name)} at the peace by {w.House(was)?.Name ?? was}.");
            }
        foreach (var s in w.Sieges.Values.Where(s => s.BesiegerId == n.HouseId || w.Holding(s.HoldingId)?.OwnerId == n.HouseId).ToList()) w.Sieges.Remove(s.HoldingId);
    }

    /// <summary>Where a nation's host should be this year: against a world of the Reach near its march while the war lasts and it has the
    /// hulls for it; home otherwise. Null if it is where it should be. With its staff (<paramref name="staff"/>) it weighs a fight as the
    /// houses' admirals do (round 3, the war gamer's 4: "the AI marches into my fortress at readiness 10 and loses at 98 in 100"): it rests
    /// where it lies until its crews are fit (<see cref="HostRested"/>) before it goes for anything new, goes only where its crews come fit
    /// to fight (<see cref="HostArrive"/>), and meets a fleet only where its staff gives it <see cref="HostSeek"/> in 100 or better.</summary>
    public static string? HostOrder(World w, Nation n, NationDef d, Fleet host, ISet<string>? taken = null, string? homeAt = null, FleetSystem? staff = null)
    {
        if (w.Galaxy == null || host.Moving) return null;
        string home = homeAt ?? Border(w, n, d);
        bool atHome = host.SystemId == home;
        if (w.Counter(SortieKey(host)) > 0)
        {   // a raider goes home with what it took, and comes out again next year if it is fit to; a host on campaign stays in the field
            if (Stays(n, d) || atHome) w.WorldCounters.Remove(SortieKey(host)); else return home;
            if (!Stays(n, d)) return null;
        }
        // a season in the Reach is as long as it can stay: short of supply it goes home, and it does not come out again until it is rested and fed
        if (!n.AtWar || host.Strength < HostLeast || host.Supply < HostSpent || (atHome && (host.Readiness < HostRested || host.Supply < HostSupplied))) return host.SystemId == home ? null : home;
        // sitting over a world of the Reach it has not yet taken: it stays until the world falls or it is driven off
        var own = Own(w, d); bool comesOut = ComesOut(n, d);
        if (w.Holdings.Values.Any(h => h.IsPlanet && h.SystemId == host.SystemId && Foe(w, n, h.OwnerId) && (comesOut || own.Contains(h.SystemId)))) return null;
        // worn in the field, it goes for nothing new: it rests where it lies, as the year at anchor gives its crews back (round 3)
        if (staff != null && !atHome && host.Readiness < HostRested) return null;
        // its staff's chance against what stands in a system, and its crews as the voyage leaves them (null: no staff, the old reckoning)
        int? Chance(string sys) => staff?.OddsAt(w, n.HouseId, new[] { host }, sys, seeAll: true)?.Chance;
        bool Fit(string sys) => staff == null || staff.ReadinessOnArrival(w, host, sys) >= HostArrive;
        // an enemy fleet in its own space that it can beat is met first
        // (all of its fleets that are there or could come count: a nation that turns out its guard meets an invader with both)
        int together = d.Sorties == "never" ? w.Fleets.Values.Where(f => f.OwnerId == n.HouseId).Sum(f => f.Strength) : host.Strength;
        var intruder = w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && Foe(w, n, f.OwnerId) && own.Contains(f.SystemId)
                && (staff == null || d.Sorties == "never" ? FleetSystem.StrengthAt(w, f.OwnerId, f.SystemId) <= together : Fit(f.SystemId) && (Chance(f.SystemId) ?? 100) >= HostSeek))
            .OrderBy(f => w.Galaxy.Hops(host.SystemId, f.SystemId) is var hp && hp >= 0 ? hp : 99).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        if (intruder != null) return intruder.SystemId == host.SystemId ? null : intruder.SystemId;
        // else the nearest world held by the Reach, within reach of the march, whose defenders it outnumbers; the smallest first among equals.
        // A nation that does not come out goes only for worlds of its own
        var target = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && Foe(w, n, h.OwnerId) && (comesOut || own.Contains(h.SystemId)) && taken?.Contains(h.SystemId) != true && w.Galaxy.Hops(home, h.SystemId) is var reach && reach >= 0 && reach <= HostReach + (Great(n) ? GreatReach : 0)
                && (staff == null ? FleetSystem.StrengthAt(w, h.OwnerId, h.SystemId) < host.Strength : Fit(h.SystemId) && (Chance(h.SystemId) ?? 100) >= HostSeek))
            .OrderBy(h => w.Galaxy.Hops(host.SystemId, h.SystemId) is var hp && hp >= 0 ? hp : 99).ThenBy(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        return target == null ? (host.SystemId == home ? null : home) : target.SystemId == host.SystemId ? null : target.SystemId;
    }
}
