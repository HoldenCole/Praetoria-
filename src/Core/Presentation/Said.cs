using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What a report is about, said by name in its own prose (the persona playtest, B-19, "name every subject in the prose"): the person and
/// house a charge was proved against, the thing a kinsman had made, the motion a whip wants your vote on, the good the house has cornered,
/// the world its gas giant turns at. Authored as <c>{fact:key|words}</c>, or <c>{fact:key@role|words}</c> for a fact of one of the
/// report's people; the words after the bar stand where the fact is not to be had (an old save, a world that has moved on).
/// A fact is either kept by the system that raised the report (<see cref="World.Facts"/>, written with <see cref="Keep"/>) or read live
/// from the world and the report's binding. docs/CONTENT_GUIDE.md, "Facts", lists the keys.
/// </summary>
public static class Said
{
    public const string ChargeProved = "charge_proved", ChargeProvedWho = "charge_proved_who", ChargeProvedHouse = "charge_proved_house", KinMade = "kin_made",
        Wants = "wants", WhipMotion = "whip_motion", Corner = "corner_good", CornerUse = "corner_use", Skimmer = "skimmer_world", Crash = "crash_good",
        SeatedFriend = "seated_friend", WhoFears = "who_fears", HullsLeft = "hulls_left", Skimmed = "skimmed", DamagesPaid = "damages_paid",
        // the persona loop, round 2, B-10 ("name every subject") and B-08 (the reason on every report about a person)
        Tie = "tie", ChargeSmall = "charge_small", ChargeGrave = "charge_grave", Besieged = "besieged", Steward = "steward", FallenHouse = "fallen_house",
        ActFell = "act_fell", EnemyDead = "enemy_dead", VentureHow = "venture_how", CrashOurs = "crash_ours",
        // round 3: who stood for the house at the hearing of the suit it won or lost
        CourtPleader = "court_pleader",
        // round 3 (persona, paradox 40, reports that do not name their subject): the world ceded at a peace, kept; one of the house's
        // worlds, by name, read live ("on one of your worlds" when the house had one)
        CededWorld = "ceded_world", OurWorld = "our_world", SiegeWorld = "siege_world", RusePlace = Systems.Ruses.PlaceFact, RuseFoe = Systems.Ruses.FoeFact, CapitalSides = Systems.CapitalFall.SidesFact,
        SchemeLoot = Systems.SchemeEnds.LootFact, SchemeDeed = Systems.SchemeEnds.DeedFact,
        // round 4 (the events audit: reports raised by a happening that named nothing of it): the hull a nation struck from its lists; the
        // appeal won, who struck the ruling and what came back; the venture wound up and what was left of it; the match the house lost and to
        // whom; the Reach's capital, where the count is held; where the house stands as the great war begins
        HullStruck = "hull_struck", AppealStruck = "appeal_struck", AppealRepaid = "appeal_repaid", VentureWoundUp = "venture_wound_up", VentureRest = "venture_rest",
        Jilted = "jilted", Capital = "capital", GreatWarSide = "great_war_side",
        // what an envoy who sues says of going on, by the two houses' hulls (with @role, the envoy)
        EnvoyCan = "envoy_can",
        // the great turns (Systems.Upheaval): the sign of what is behind one, the world it happens to, why somebody of the house did it
        UpSign = Systems.Upheaval.SignFact, UpWorld = Systems.Upheaval.WorldFact, UpWhy = Systems.Upheaval.WhyFact, UpSaved = Systems.Upheaval.SavedFact;
    /// <summary>The Great Road (Systems.RoadSystem, docs/GREAT_ROAD.md): where it is closed to the house and why ("closed at Veyra, where raiders lie across it"), the house's key on it, its world on it, the
    /// station whose lamp went out last or would go next, the house that has barred it, and the house that keeps it.</summary>
    public const string RoadCut = "road_cut", RoadKey = "road_key", RoadWorld = "road_world", RoadEnd = "road_end", RoadBarrer = "road_barrer", RoadKeeper = "road_keeper",
        Narrows = "narrows", NarrowsKeeper = "narrows_keeper";   // the system the Narrows are in, and who keeps their lamps (docs/NARROWS.md)
    /// <summary>The empty country (Systems.UnlitSystem, docs/UNLIT.md): the fleet the report is of, who commands it, the star it is at, its hulls ("4 hulls"), how long it has been in ("3 years"),
    /// the ship lost last, how many have been, and the held world the uncharted lane comes out at.</summary>
    public const string UnlitFleet = "unlit_fleet", UnlitCaptain = "unlit_captain", UnlitStar = "unlit_star", UnlitHulls = "unlit_hulls", UnlitYears = "unlit_years", UnlitShip = "unlit_ship", UnlitLost = "unlit_lost", UnlitBack = "unlit_back";
    /// <summary>Booms and the trade between regions (docs/BOOMS.md, docs/REGIONS_TRADE.md): where the newest rush is; the rush the house has money in and what its shares stand at; the rush that broke last, and from
    /// what to what; a good there is a glut of; the wells a war for fuel is over; the house's region and what shuts it in; a good it holds that is dearer elsewhere, where, and the two prices.</summary>
    /// <summary>A law the house's worlds defy, what it says and who defies it; the law that gave way, settled, or was found broken (docs/LAW_AND_OFFICE.md).</summary>
    public const string LawDefied = "law_defied", LawSays = "law_says", LawBy = "law_by", LawGaveWay = "law_gave_way", LawSettled = "law_settled", ActBroken = "act_broken";
    public const string RushPlace = "rush_place", RushMine = "rush_mine", RushWorth = "rush_worth", BrokeName = "broke_name", BrokeFrom = "broke_from", BrokeTo = "broke_to", GlutGood = "glut_good", FuelPlace = "fuel_place",
        HomeRegion = "home_region", HomeWhy = "home_why", GapGood = "gap_good", GapRegion = "gap_region", GapHere = "gap_here", GapThere = "gap_there";
    private static State.Rush? Last(EvalContext x) => x.World.Market?.Rushes.Where(r => r.Broke).OrderByDescending(r => r.Ended).ThenBy(r => r.Id, StringComparer.Ordinal).FirstOrDefault();
    private static State.Rush? Held(EvalContext x) => Systems.RushSystem.Running(x.World).Where(r => r.Shares.GetValueOrDefault(Mine(x)) > 0).OrderByDescending(r => r.Worth).FirstOrDefault();
    /// <summary>What one who has died was to the player's spouse, in a word: "mother", "brother", "grandfather" (with @role, the dead; the
    /// persona loop, round 3: a death in the spouse's family, a_death_in_their_family).</summary>
    public const string MournedKin = "mourned_kin";
    /// <summary>The Imperial court's reports (ImperialCourt, round 2, F-01 and F-05): the consort at the monarch's shoulder, the monarch's
    /// regard of you, the place at court offered and the one after it, the rival's whisper, the proscription's list and your tie to the name on it.</summary>
    public const string CourtConsort = "court_consort", CourtRegard = "court_regard", CourtPlace = "court_place", CourtNext = "court_next",
        CourtRival = "court_rival", CourtList = "court_list", CourtTie = "court_tie",
        // round 3: the place risen to, for the chronicle ("rose to be first of the council"), and the place offered as a thing one declines ("the office of Lord Chief Justice")
        CourtRose = "court_rose", CourtOffer = "court_offer",
        // who brings the commission and what is said with it: a page with the throne's letter, or, to the monarch's own consort, the monarch
        CourtBearer = "court_bearer", CourtWait = "court_wait";

    /// <summary>Every key a report may name: the kept and the live. The content validator reads it.</summary>
    public static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
        { ChargeProved, ChargeProvedWho, ChargeProvedHouse, KinMade, Wants, WhipMotion, Corner, CornerUse, Skimmer, Crash, SeatedFriend, WhoFears, HullsLeft, Skimmed, DamagesPaid,
          Tie, ChargeSmall, ChargeGrave, Besieged, Steward, FallenHouse, ActFell, EnemyDead, VentureHow, CrashOurs, CourtPleader, CededWorld, OurWorld, SiegeWorld, RusePlace, RuseFoe, CapitalSides, SchemeLoot, SchemeDeed,
          CourtConsort, CourtRegard, CourtPlace, CourtNext, CourtRival, CourtList, CourtTie, CourtRose, CourtOffer, CourtBearer, CourtWait, MournedKin,
          HullStruck, AppealStruck, AppealRepaid, VentureWoundUp, VentureRest, Jilted, Capital, GreatWarSide, RoadCut, RoadKey, RoadWorld, RoadEnd, RoadBarrer, RoadKeeper, Narrows, NarrowsKeeper, UnlitFleet, UnlitCaptain, UnlitStar, UnlitHulls, UnlitYears, UnlitShip, UnlitLost, UnlitBack, EnvoyCan, UpSign, UpWorld, UpWhy, UpSaved,
          RushPlace, RushMine, RushWorth, BrokeName, BrokeFrom, BrokeTo, GlutGood, FuelPlace, HomeRegion, HomeWhy, GapGood, GapRegion, GapHere, GapThere,
          LawDefied, LawSays, LawBy, LawGaveWay, LawSettled, ActBroken };
    // what stirs of itself (docs/STIRRINGS.md): each system says its own
    static Said() { foreach (var k in Systems.Deeds.Facts) { Keys.Add(k); Live[k] = (x, _) => Systems.Deeds.Fact(x.World, k); } }

    /// <summary>The charges a magistrate hears, small and grave (B-10: "it never says what he is accused of"), one chosen for the accused by a
    /// hash of who they are, so the same person is always charged with the same thing.</summary>
    public static readonly string[] SmallCharges =
    {
        "with selling grain short-weighted at the Exchange", "with forging the seal on a lease of mining rights", "with keeping back the harbour dues of a world",
        "with striking a magistrate's clerk in the street", "with trading in a good the Senate has embargoed", "with letting a ship sail on a false manifest",
    };
    public static readonly string[] GraveCharges =
    {
        "with taking the Senate's grain money into a private treasury", "with selling the command of a squadron", "with buying the count of an election",
        "with letting a world go hungry to keep its revenues", "with treating with a power beyond the Reach without the Senate's leave", "with buying the verdict of a praetor",
    };
    private static string ChargeOf(Character c, string[] pool)
    {
        uint h = 2166136261; foreach (char ch in c.Id) h = (h ^ ch) * 16777619;
        return pool[h % (uint)pool.Length];
    }

    private static Data.LawDef? Pressed(EvalContext x) => Systems.LawLife.Pressing(x.World, Systems.SenateActs.Of(x.World));
    private static string Told(EvalContext x, string flag) => Systems.LawLife.Last(x.World, Systems.SenateActs.Of(x.World), flag) is { } l ? Systems.LawLife.Named(l) : "";
    private static string Mine(EvalContext x) => x.World.Protagonist?.HouseId ?? "";
    private static readonly Dictionary<string, Func<EvalContext, Character?, string>> Live = new(StringComparer.Ordinal)
    {
        [LawDefied] = (x, _) => Pressed(x) is { } l ? Systems.LawLife.Named(l) : "",
        [LawSays] = (x, _) => Pressed(x) is { } l && Systems.PolicySystem.Option(x.World, Systems.SenateActs.Of(x.World), Mine(x), l.Id) is { } o ? Counted.Lower(o.Name) : "",
        [LawBy] = (x, _) => Pressed(x) is { } l && Systems.LawLife.DefiedBy(x.World, Systems.SenateActs.Of(x.World), Mine(x), l.Id) is { } e ? Counted.Mid(Systems.LawLife.EstateName(Systems.SenateActs.Of(x.World), e)) : "",
        [LawGaveWay] = (x, _) => Told(x, Systems.LawLife.GaveWayFlag), [LawSettled] = (x, _) => Told(x, Systems.LawLife.SettledFlag), [ActBroken] = (x, _) => Told(x, Systems.LawLife.FoundFlag),
        [RushPlace] = (x, _) => Systems.RushSystem.Newest(x.World) is { } r ? Systems.RushSystem.PlaceOf(x.World, r) : "",
        [RushMine] = (x, _) => Held(x) is { } r ? Systems.RushSystem.NameOf(x.World, r) : "", [RushWorth] = (x, _) => Held(x) is { } r ? $"{Money.Exact((int)Math.Round(100 * r.Worth))} credits" : "",
        [BrokeName] = (x, _) => Last(x) is { } r ? Systems.RushSystem.NameOf(x.World, r) : "", [BrokeFrom] = (x, _) => Last(x) is { } r ? $"{Math.Round(100 * r.Peak):0}" : "", [BrokeTo] = (x, _) => Last(x) is { } r ? $"{Math.Round(100 * r.Worth):0}" : "",
        [GlutGood] = (x, _) => Systems.RushSystem.Glut(x.World) is { Length: > 0 } g ? Resource.Label(g) : "", [FuelPlace] = (x, _) => x.World.Galaxy?.System(Systems.FuelWar.Where(x.World))?.Name ?? "",
        [HomeRegion] = (x, _) => x.World.Galaxy?.Region(Systems.RegionMarket.HomeOf(x.World, Mine(x))) is { } h ? Counted.Mid(h.Name) : "", [HomeWhy] = (x, _) => string.Join(", and ", Systems.RegionMarket.Lanes(x.World, Systems.RegionMarket.HomeOf(x.World, Mine(x))).why.Take(2)),
        [GapGood] = (x, _) => Systems.ConvoySystem.Gap(x.World) is { } g ? Resource.Label(g.good) : "", [GapRegion] = (x, _) => Systems.ConvoySystem.Gap(x.World) is { } g ? Counted.Mid(x.World.Galaxy?.Region(g.region)?.Name ?? "") : "",
        [GapHere] = (x, _) => Systems.ConvoySystem.Gap(x.World) is { } g ? $"{Money.Show(g.here)} credits" : "", [GapThere] = (x, _) => Systems.ConvoySystem.Gap(x.World) is { } g ? Money.Show(g.there) : "",
        [RoadCut] = (x, _) => Systems.RoadSystem.FirstStop(x.World, Mine(x)) is { } s ? $"closed at {Systems.RoadSystem.NameOf(x.World, s.at)}, where {s.why}" : "",
        [RoadKey] = (x, _) => Systems.RoadSystem.Line(x.World).FirstOrDefault(s => Systems.RoadSystem.IsKey(x.World, s) && x.World.PlanetHolder(s) == Mine(x)) is { } k ? Systems.RoadSystem.NameOf(x.World, k) : "",
        [RoadWorld] = (x, _) => Systems.RoadSystem.WorldsOn(x.World, Mine(x)).FirstOrDefault()?.Name ?? "",
        [RoadEnd] = (x, _) => Systems.RoadSystem.Line(x.World).Where(s => x.World.Counter(Systems.RoadSystem.DarkCounter + s) > x.World.Turn).DefaultIfEmpty(Systems.RoadSystem.Dimmed(x.World).FirstOrDefault() ?? "").First() is { Length: > 0 } e ? Systems.RoadSystem.NameOf(x.World, e) : "",
        [RoadBarrer] = (x, _) => x.World.RoadBars.Keys.Where(k => k.EndsWith(">" + Mine(x), StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault() is { } b ? x.World.House(b.Split('>')[0])?.Name ?? "" : "",
        [Narrows] = (x, _) => Systems.NarrowsSystem.Place(x.World), [NarrowsKeeper] = (x, _) => Systems.NarrowsSystem.Of(x.World) is { } nk ? Systems.NarrowsSystem.Keeper(nk) : "",
        [RoadKeeper] = (x, _) => x.World.House(x.World.RoadKeeper)?.Name ?? "",
        // what one of the household has kept of the accounts, and over how long: "1,200 credits in four years" (J-12)
        [Skimmed] = (ctx, c) => c != null && ctx.World.House(c.HouseId) is { } h && HouseholdSystem.SkimmedBy(h, c.Id) is > 0 and var sum
            ? $"{Money.Credits(sum)} in {Counted.Years(Math.Max(1, sum / HouseholdSystem.SkimEach))}" : "",
        // what a person of the house wanted from life, now had ("a command of his own")
        [Wants] = (_, c) => c?.Pursuit is { } u ? AmbitionSystem.Wants(u.Goal, c) : "",
        // the motion the whip's house has before the Senate, by its title
        [WhipMotion] = (ctx, c) =>
        {
            if (c == null || ctx.Content == null) return "";
            var m = SenateSystem.Docket(ctx.World).FirstOrDefault(m => m.ProposerHouseId == c.HouseId && !SenateSystem.IsPetition(m));
            return m == null ? "" : $"“{YearMoments.MotionTitle(ctx.World, ctx.Content, YearMoments.SenateFor(ctx.Content), m)}”";
        },
        [Corner] = (ctx, _) => CornerOf(ctx.World) is { Length: > 0 } r ? Resource.Label(r) : "",
        [UpSign] = (ctx, _) => Systems.Upheaval.Sign(ctx.World, ctx.EventId ?? ""), [UpWhy] = (ctx, _) => Systems.Upheaval.Why(ctx.World), [UpSaved] = (ctx, _) => Systems.Upheaval.Saved(ctx.World),
        // one of the house's worlds, by name: the only one, or one chosen by the report, so the same report always names the same world
        [OurWorld] = (ctx, _) =>
        {
            var mine = ctx.World.Protagonist?.HouseId; if (mine == null) return "";
            var worlds = ctx.World.Holdings.Values.Where(h => h.OwnerId == mine && h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
            if (worlds.Count == 0) return "";
            if (worlds.Any(h => h.Population > 0)) worlds = worlds.Where(h => h.Population > 0).ToList();   // a world with people on it, where there is one (W11)
            uint hash = 2166136261; foreach (char ch in ctx.EventId ?? "") hash = (hash ^ ch) * 16777619;
            return worlds[(int)(hash % (uint)worlds.Count)].Name;
        },
        // the Reach's capital by name: the world the Senate sits on, where the magistrates' count is held
        [Capital] = (ctx, _) => ctx.World.Galaxy is { Capital.Length: > 0 } g && g.System(g.Capital)?.Name is { Length: > 0 } name ? name : "",
        // where the player's house stands as the great war of the Reach begins: the two sides, and which it is on and what it brings
        [GreatWarSide] = (ctx, _) => GreatCrisisSystem.SideSays(ctx.World),
        [CornerUse] = (ctx, _) => CornerOf(ctx.World) switch
        {
            Resource.Helium3 => "Every fleet that burns it depends on the house a little",
            Resource.Isotopes => "Every fleet that loads its warheads from it depends on the house a little",
            Resource.RareEarths => "Every yard that lays down a heavy hull depends on the house a little, for they go into a hull as it is built",
            _ => "",
        },
        // the house's gas giant, by name, and the world it turns at
        [Skimmer] = (ctx, _) =>
        {
            var w = ctx.World; var mine = w.Protagonist?.HouseId; if (mine == null || w.Galaxy == null) return "";
            // the one nobody skims yet, as the report's condition asks (round 2, K-13); any of the house's giants in an older save
            var sys = Economy.UnskimmedGiant(w, mine, ctx.Content?.Businesses, ctx.Content?.Holdings)
                ?? w.HoldingsOf(mine).Where(h => h.IsPlanet || h.IsClaim).Select(h => w.Galaxy.System(h.SystemId)).Where(s => s != null && s.Deposit(Resource.Helium3) > 0)
                .OrderBy(s => s!.Id, StringComparer.Ordinal).FirstOrDefault();
            if (sys == null) return "";
            var giant = sys.Bodies.FirstOrDefault(b => b.Class.Contains("gas", StringComparison.OrdinalIgnoreCase));
            return giant != null && giant.Name != sys.Name ? $"{giant.Name}, the gas giant at {sys.Name}," : $"The gas giant at {sys.Name}";
        },
        // the good whose price has fallen furthest from its recent best
        [Crash] = (ctx, _) =>
        {
            if (ctx.Content == null || CrashGood(ctx.World) is not { } fell) return "";
            return ctx.Content.Market.Good(fell.Id)?.Name is { Length: > 0 } name ? Counted.Lower(name) : "";
        },
        // the house among the losers of a crash only when it holds the good or brings it up (round 2, B-12: "I am 'among' the poorer,
        // though I never held a unit of it"); "" otherwise, and the report says the other houses lose
        [CrashOurs] = (ctx, _) =>
        {
            var w = ctx.World; var mine = w.Protagonist?.HouseId; if (mine == null || w.House(mine) is not { } house || CrashGood(w) is not { } fell) return "";
            bool holds = house.Treasury.Get(fell.Id) > 0 || (w.Galaxy != null && w.HoldingsOf(mine).Any(h => w.Galaxy.System(h.SystemId)?.Deposit(fell.Id) > 0));
            return holds ? "every house with holdings that sell into it is poorer this morning, yours among them" : "";
        },
        // the seated house whose head thinks best of yours
        [SeatedFriend] = (ctx, _) =>
        {
            var w = ctx.World; var me = w.Protagonist; if (me == null) return "";
            var best = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && OrderSystem.Seated(w, h) && Economy.HeadOf(w, h) != null)
                .Select(h => (h, regard: w.GetRelationship(Economy.HeadOf(w, h)!.Id, me.Id)?.Disposition ?? 0))
                .OrderByDescending(x => x.regard).ThenBy(x => x.h.Id, StringComparer.Ordinal).FirstOrDefault();
            return best.h != null && best.regard > 0 ? best.h.Name : "";
        },
        // what a suit the house won or lost paid, by what was paid: all, part or nothing (persona playtest, round 2, D-24: "Damages have
        // been paid over" while "House Harrow paid nothing of the 1,500 credits owed")
        [DamagesPaid] = (ctx, _) => DamagesPaidSays(ctx.World),
        // who pleaded the suit the house won or lost, and so who brings the ruling home or gathers up the papers (round 3)
        [CourtPleader] = (ctx, _) => CourtPleaderSays(ctx.World),
        // an envoy whose house far outnumbers yours in hulls does not say it cannot go on for long (the New Man playthrough, 2026-12-16: a
        // house of eight hulls to none, level at nought by the score, sued with "Not for long, and not well"); "" otherwise, and it says so
        [EnvoyCan] = (ctx, c) => c != null && ctx.World.Protagonist?.HouseId is { } mine && FleetSystem.StrengthOf(ctx.World, c.HouseId) is var theirs
            && theirs >= 2 && theirs > 2 * FleetSystem.StrengthOf(ctx.World, mine)
            ? "“I am told to say that we can go on, and you can count our hulls as well as we can. But nobody has won anything by this war in years, and my house has better uses for its fleet.”" : "",
        // who someone is to the head, as a sentence: "Oren is sworn to you.", "Marcus Vey called you a clerk's child, in year 4." (B-10, B-08)
        [Tie] = (ctx, c) => c != null && ctx.World.Protagonist is { } me ? Reasons.Sentence(ctx.World, c, me, ctx.Content) : "",
        [MournedKin] = (ctx, c) => c != null && ctx.World.Protagonist is { } me && Ties.Mourned(ctx.World, me, c) is { } m ? TextRenderer.First(m.Spouse.Name) + "'s " + m.Rel : "",
        [ChargeSmall] = (_, c) => c != null ? ChargeOf(c, SmallCharges) : "",
        [ChargeGrave] = (_, c) => c != null ? ChargeOf(c, GraveCharges) : "",
        // the house's world under siege, by name: "Sorrow, the only world your house holds," (B-10: "my only world, unnamed")
        // the world the player's house is besieging, the nearest its end of them (SiegeScenes)
        [RusePlace] = (ctx, _) => Systems.Ruses.Told(ctx.World) is { } r ? Systems.Ruses.Place(ctx.World, r) : "",
        [RuseFoe] = (ctx, _) => Systems.Ruses.Told(ctx.World) is { } r ? ctx.World.House(r.FoeId)?.Name ?? "" : "",
        [SiegeWorld] = (ctx, _) => Systems.SiegeScenes.Pressed(ctx.World) is { } s ? ctx.World.Holding(s.HoldingId)?.Name ?? "" : "",
        [Besieged] = (ctx, _) =>
        {
            var w = ctx.World; var mine = w.Protagonist?.HouseId; if (mine == null) return "";
            var held = w.Sieges.Values.Select(s => w.Holding(s.HoldingId)).Where(h => h != null && h.OwnerId == mine).OrderBy(h => h!.Id, StringComparer.Ordinal).FirstOrDefault();
            if (held == null) return "";
            bool only = w.HoldingsOf(mine).Count(h => h.IsPlanet) <= 1;
            return $"{held.Name}, {(only ? "the only world your house holds" : "a world of your house's")},";
        },
        // the house's steward by name, and who they are to you: "Elara Thorne, your wife and your steward," (B-10)
        [Steward] = (ctx, _) =>
        {
            var w = ctx.World; var me = w.Protagonist; if (me == null || w.House(me.HouseId) is not { } h) return "";
            var d = h.Duties.FirstOrDefault(x => x.Role == HouseholdSystem.Steward); if (d == null || w.Char(d.HolderId) is not { Alive: true } s) return "";
            string kin = s.Id == me.Id ? "" : Kinship.Of(w, me, s);
            return s.Id == me.Id ? "" : kin.StartsWith("your ", StringComparison.Ordinal) ? $"{s.Name}, {kin} and your steward," : $"{s.Name}, your steward,";
        },
        // the Act thrown out, by its title (B-10: "does not name which Act fell")
        [ActFell] = (ctx, _) =>
        {
            var w = ctx.World; if (ctx.Content == null) return "";
            var m = w.Motions.Where(m => m.Resolved && (!m.Passed || m.Vetoed) && ctx.Content.Motions.Def(m.Kind) is { Law: true })
                .OrderByDescending(m => m.ResolvedTurn).ThenByDescending(m => m.Id, StringComparer.Ordinal).FirstOrDefault();
            return m == null ? "" : $"An Act of the Senate, “{YearMoments.MotionTitle(w, ctx.Content, YearMoments.SenateFor(ctx.Content), m)}”,";
        },
        // the enemy who has died, by name and with the reason between you: "Quintus Harker of House Harker, whom you convicted in year 8," (B-08)
        [EnemyDead] = (ctx, _) =>
        {
            var w = ctx.World; var me = w.Protagonist; if (me == null) return "";
            string prefix = LifeSystem.EnemyDiedFlag + ":";
            var dead = w.WorldFlags.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).Select(f => w.Char(f[prefix.Length..])).Where(c => c != null).Select(c => c!)
                .OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (dead == null) return "";
            string of = w.House(dead.HouseId) is { } h ? " of " + h.Name : "", why = YearMoments.DiedWhy(w, dead, me);
            return why.Length > 0 ? $"{dead.Name}{of}, {why}," : $"{dead.Name}{of}";
        },
        // the head who fears the house most: who thinks worst of you, by name
        [WhoFears] = (ctx, _) =>
        {
            var w = ctx.World; var me = w.Protagonist; if (me == null) return "";
            var worst = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id)).Select(h => Economy.HeadOf(w, h)).Where(c => c is { Alive: true }).Select(c => c!)
                .Select(c => (c, regard: w.GetRelationship(c.Id, me.Id)?.Disposition ?? 0)).Where(x => x.regard < 0)
                .OrderBy(x => x.regard).ThenBy(x => x.c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (worst.c == null) return "";
            var c = worst.c;
            return $"{c.Name} of {w.House(c.HouseId)!.Name} has begun to say your name in rooms you are not in, and to lower {Pronoun.His(c)} voice when {Pronoun.He(c)} does";
        },
    };

    /// <summary>The fact named, of the report's person in <paramref name="role"/> where one is given; "" where it is not to be had.</summary>
    public static string Of(EvalContext ctx, string key, string role = "")
    {
        var who = role.Length > 0 ? ctx.Actor(role) : null;
        if (role.Length > 0 && who == null) return "";
        if (ctx.World.Facts.TryGetValue(who != null ? key + ":" + who.Id : key, out var kept) && kept.Length > 0) return kept;
        return Live.TryGetValue(key, out var live) ? live(ctx, who) : "";
    }

    /// <summary>The worlds ceded at a peace, as the report says them: "Castrum, a world of House Voss," or "Castrum and Vell, worlds of the
    /// Reach,". The comma after closes the clause in the report's sentence.</summary>
    public static string CededSays(IReadOnlyList<(string world, string from)> ceded, string keeper)
    {
        // who keeps it is said: "it stays in their hands" left the reader to work out whose (the Imperial Court playthrough)
        if (ceded.Count == 1) return (ceded[0].from.Length > 0 ? $"{ceded[0].world}, a world of {ceded[0].from}," : $"{ceded[0].world}, a world of the Reach,") + $" and it stays in the hands of {keeper}";
        var names = ceded.Select(x => x.world).ToList();
        return string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1] + $", worlds of the Reach, and they stay in the hands of {keeper}";
    }
    /// <summary>Keeps a fact for the report the system is raising: of the house, or of one person (<paramref name="personId"/>).</summary>
    public static void Keep(World w, string key, string words, string? personId = null) => w.Facts[personId != null ? key + ":" + personId : key] = words;

    /// <summary>Lets go the facts of one key kept of people the <paramref name="still"/> test no longer holds for.</summary>
    public static void LetGo(World w, string key, Func<string, bool> still)
    {
        string prefix = key + ":";
        foreach (var k in w.Facts.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal) && !still(k[prefix.Length..])).ToList()) w.Facts.Remove(k);
    }

    /// <summary>The damages of the last suit the player's house won (case_won) or lost (case_lost), as a sentence without its stop; "" when
    /// there is none to say.</summary>
    public static string DamagesPaidSays(World w)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null) return "";
        bool won = w.HasFlag("case_won") || w.HasFlag(LadderSystem.SuitWonFlag), lost = w.HasFlag("case_lost") || w.HasFlag(LadderSystem.SuitLostFlag); if (won == lost) return "";
        var j = w.Judgments.LastOrDefault(x => x.Kind == "suit" && (won ? x.WinnerId == mine : x.LoserId == mine)); if (j == null || j.Owed <= 0) return "";
        string owed = Money.Credits(j.Owed), payer = w.House(j.LoserId)?.Name ?? "the other house";
        if (won)
            return j.Sum >= j.Owed ? $"Damages of {owed} have been paid over"
                : j.Sum > 0 ? $"{payer} has paid {Money.Credits(j.Sum)} of the {owed} owed, for its treasury held no more"
                : $"{payer} has paid nothing of the {owed} owed, for its treasury was empty";
        return j.Sum >= j.Owed ? $"Damages of {owed} have been paid out of the treasury"
            : j.Sum > 0 ? $"{Money.Credits(j.Sum)} of the {owed} owed have been paid out of the treasury, which held no more"
            : $"Nothing of the {owed} owed could be paid, for the treasury was empty";
    }

    /// <summary>Who stood for the house at the hearing of the last suit it won or lost, as the opening of the verdict's scene up to the
    /// words its speaker begins with: one of the house by name, the head in person (the clerk of the court speaks then), or nobody. The
    /// persona playtest, round 3: "Your advocate gathers up the papers" when the head had pleaded the suit in person. "" when there is
    /// no such suit to say.</summary>
    public static string CourtPleaderSays(World w)
    {
        var me = w.Protagonist; if (me == null) return "";
        bool won = w.HasFlag("case_won") || w.HasFlag(LadderSystem.SuitWonFlag), lost = w.HasFlag("case_lost") || w.HasFlag(LadderSystem.SuitLostFlag); if (won == lost) return "";
        var j = w.Judgments.LastOrDefault(x => x.Kind == "suit" && (won ? x.WinnerId == me.HouseId : x.LoserId == me.HouseId)); if (j == null) return "";
        var p = w.Char(j.Pleader);
        if (won)
            return p == null || p.Id == me.Id
                ? $"The clerk of the court brings the sealed copy across the city {(p == null ? "in person" : "after you")}, and lays it on your table. “The other house will remember who sat on that bench,” the clerk says,"
                : $"{p.Name} brings the sealed copy across the city in person, still in court robes, and lays it on your table. “The other house will remember who sat on that bench,” {Pronoun.He(p)} says,";
        var (open, rest) = LostSays(j);
        return p == null ? $"Nobody of the house stood up to plead it. The clerk of the court gathers up the papers slowly and does not look up. “{open},” the clerk says, low. “{rest}”"
            : p.Id == me.Id ? $"You gather up your papers slowly. The clerk of the court waits until the room has emptied. “{open},” the clerk says, low. “{rest}”"
            : $"{p.Name} gathers up the papers slowly and does not look up. “{open},” {Pronoun.He(p)} says, low. “{rest}”";
    }

    /// <summary>What is said of a suit lost, by how the praetor ruled: only a ruling against the plain reading of the law was "not law" (the
    /// New Man playthrough, 2026-12-16: the clerk said "It was not law" of a praetor who was neither upright nor for sale and had ruled on
    /// the law, as the report said under it).</summary>
    private static (string open, string rest) LostSays(JudgmentRecord j) => j.How switch
    {
        LadderSystem.LawHow => ("It was the law", "It was against us, and the praetor read it straight. There is no grievance in it, only the bill."),
        LadderSystem.DoubtfulHow => ("The law could have gone either way", "It went the way that suited somebody. I cannot prove that, and neither can you."),
        LadderSystem.PraetorTermsHow or LadderSystem.HousesTermsHow => ("Half is not nothing", "It was terms, not a finding. They will call it a win in every room in the city all the same."),
        _ => ("It was not law", "It was a reading of law that suited somebody. I cannot prove that, and neither can you."),
    };

    /// <summary>The good whose price has fallen furthest from its recent best, or null.</summary>
    private static GoodState? CrashGood(World w) => w.Market?.Goods.Values.Where(g => g.History.Count > 0 && g.History.Max() > 0)
        .OrderBy(g => g.Price / g.History.Max()).ThenBy(g => g.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>The good the player's house has cornered most lately, or "".</summary>
    private static string CornerOf(World w) => w.Protagonist is { } me && w.House(me.HouseId) is { Corners.Count: > 0 } h ? h.Corners[^1] : "";
}
