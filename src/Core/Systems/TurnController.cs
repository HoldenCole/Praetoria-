using Praetoria.Core.Diagnostics;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The three phases of a turn (GDD §9).</summary>
public enum TurnPhase { Idle, Briefing, Action, Resolve }

/// <summary>One report in the turn's briefing: a fired event plus whether the player has acted on it. Or a question the game is waiting
/// on (<see cref="Question"/>, docs/EVENTS.md, "Answers the game waits on"): something the world holds until the head answers it, whose
/// answers are commands. Its <see cref="Fired"/> is a stand-in that carries its painting and who it is about, so a question is drawn as a
/// report is; it has no choices of its own.</summary>
public sealed class BriefingItem
{
    public FiredEvent Fired { get; }
    public bool Resolved { get; internal set; }
    /// <summary>The choice that was taken, so a report opened again says how it was answered (docs/PLAYTHROUGH.md, reports).</summary>
    public string ChosenId { get; internal set; } = "";
    /// <summary>What somebody in the report said to the answer, and how their face was set (<see cref="Presentation.Replies"/>); null when nobody spoke.</summary>
    public Presentation.Reply? Reply { get; internal set; }
    /// <summary>The question, for one the game is waiting on; null for a report drawn from the deck. Its words are as the world stands now,
    /// and once it is answered, as they stood when it was.</summary>
    public Presentation.Question? Question { get; internal set; }
    public BriefingItem(FiredEvent fired) => Fired = fired;
    /// <summary>A question the game is waiting on, as an item of the year's reports.</summary>
    public BriefingItem(Presentation.Question question, string protagonistId)
    {
        Question = question;
        var binding = new Binding(protagonistId); foreach (var (role, id) in question.Cast) binding = binding.With(role, id);
        Fired = new FiredEvent(new EventDef { Id = QuestionPrefix + question.Kind, Tier = EventTier.Situation, Scene = question.Scene }, binding);
    }
    /// <summary>The stand-in event of a question is "question:" and its kind.</summary>
    public const string QuestionPrefix = "question:";
}

/// <summary>
/// Formalises the turn structure (GDD §9, BuildSpec §M2): <b>Briefing</b> (advisors present the
/// turn's reports — reading is free) → <b>Action</b> (the player spends finite pools answering
/// them, all via commands) → <b>Resolve</b> (pools regenerate, NPC houses act through the same
/// command bus, the turn advances). One shared RNG threads selection, binding, and AI, so a full
/// cycle reproduces exactly from a seed. Owns no Godot types — drives entirely from State.
/// </summary>
public sealed class TurnController
{
    public World World { get; }
    public EventEngine Engine { get; }
    public CommandExecutor Executor { get; } = new();
    public TurnPhase Phase { get; private set; } = TurnPhase.Idle;

    private readonly IRng _rng;
    private readonly ContentDatabase _content;
    private readonly NpcAi _npcAi;
    private readonly Economy? _economy;
    private readonly RegionSystem _regions;
    private readonly PirateSystem _pirates = new();
    private readonly CrisisEngine? _crises;
    private readonly SphereSystem? _spheres;
    private readonly ProgressionSystem? _progression;
    private readonly FleetSystem _fleets; private readonly NationSystem _nations; private readonly AcademySystem _academy; private readonly MarketSystem _market; private readonly VentureSystem? _ventures; private readonly CompanySystem? _companies; private readonly OrderSystem _orders;
    private readonly HonorSystem _honors;
    private readonly GreatCrisisSystem _greatCrisis;
    private readonly FamilySystem _family = new();
    private readonly AmbitionSystem _ambitions;        // what the people of the house are after, and what they ask of the head (docs/AMBITIONS.md)
    public AmbitionSystem Ambitions => _ambitions;
    public HouseholdSystem Household => _household;
    private readonly PolitySystem _polities;           // states that have broken away from the Reach (docs/BREAKAWAY.md)
    public PolitySystem Polities => _polities;
    private readonly CaesarSystem _caesar;             // generals, triumphs, recalls and the march on the capital (docs/CAESAR.md)
    public CaesarSystem Caesar => _caesar;
    private readonly ChargeSystem _charges;            // a charge against the powerful, exile, and the threat of a charge (docs/LADDER.md)
    public ChargeSystem Charges => _charges;
    private readonly HouseholdSystem _household;       // found family, and the duties the head hands out (docs/HOUSEHOLD.md)
    private readonly DynastySystem _dynasty;           // always-on — the dynasty IS the game (GDD §14)
    private readonly int _briefingBudget;
    /// <summary>How many reports the year brings by itself, unasked (docs/EVENTS.md, "Quiet by default"): one. The rest of what a year holds
    /// is told in the windows, the alerts and the chronicle, and the reports that answer the head's own acts come as those acts are done
    /// (<see cref="EventEngine.DrawMoment"/>), as many as the acts call for.</summary>
    public const int ReportsAYear = 1;
    private readonly List<BriefingItem> _briefing = new();
    /// <summary>The world flags marked this year that the year's reports have already been drawn on: a flag marked since, by the head's own
    /// act, is a moment of the year (docs/EVENTS.md, "Moments in the year").</summary>
    private readonly HashSet<string> _drawnOn = new(StringComparer.Ordinal);

    public IReadOnlyList<BriefingItem> Briefing => _briefing;

    // ---- the questions the game is waiting on (docs/EVENTS.md, "Answers the game waits on") ----
    // Apart from the deck's reports, so nothing that draws, answers or counts the deck's cards meets them. Gathered from the world as it
    // stands each time they are asked for (nothing that does not ask pays for them), and kept as one item a thing for the year: an answered
    // one stays, saying how it was answered; one answered another way, in its own window, leaves the list.
    private readonly List<BriefingItem> _questions = new();
    /// <summary>The questions waiting on the head this year, as items of the year's reports (each with its <see cref="BriefingItem.Question"/>):
    /// those still standing, and those answered this year in their report.</summary>
    public IReadOnlyList<BriefingItem> Questions { get { RefreshQuestions(); return _questions; } }
    /// <summary>The question of this key in this year's list, or null.</summary>
    public BriefingItem? QuestionOf(string key) => Questions.FirstOrDefault(q => q.Question!.Key == key);
    private void RefreshQuestions()
    {
        if (Phase != TurnPhase.Action || World.InAcademy) { _questions.Clear(); return; }
        var now = Presentation.Questions.Of(this, _content); var byKey = now.ToDictionary(q => q.Key, StringComparer.Ordinal);
        for (int i = _questions.Count - 1; i >= 0; i--)
        {
            var item = _questions[i]; if (item.Resolved) continue;
            if (byKey.TryGetValue(item.Question!.Key, out var q)) item.Question = q; else _questions.RemoveAt(i);
        }
        foreach (var q in now) if (!_questions.Any(x => x.Question!.Key == q.Key)) _questions.Add(new BriefingItem(q, World.ProtagonistId));
    }

    /// <summary>The head answers a question the game is waiting on: the answer's command is carried out through the command bus, as the
    /// window it belongs to would (the same command, on the same context), and the item says how it was answered for the rest of the year.
    /// The answers are taken as the world stands now. Returns false when that answer is not open, or the question has gone.</summary>
    public bool Answer(BriefingItem item, string answerId)
    {
        if (Phase != TurnPhase.Action || item.Question is not { } asked || item.Resolved) return false;
        var fresh = Presentation.Questions.Of(this, _content).FirstOrDefault(q => q.Key == asked.Key);
        var answer = fresh?.Answers.FirstOrDefault(a => a.Id == answerId);
        // a child's name written by the player's own hand (docs/LIFE.md, "A name for them")
        if (fresh is { Kind: Presentation.Questions.Naming } && answer == null && answerId.StartsWith(Presentation.Questions.OwnName, StringComparison.Ordinal) && World.Protagonist is { } parent)
        {
            var named = new Commands.NameChildCommand(parent.Id, fresh.Key[(Presentation.Questions.Naming.Length + 1)..], answerId[Presentation.Questions.OwnName.Length..], "own");
            answer = new Presentation.QuestionAnswer(answerId, "", named, named.Refusal(new CommandContext(World, WorldBuilder.RngFor(World))), Array.Empty<Presentation.StakeItem>());
        }
        if (fresh == null || answer == null || answer.Refusal != null) return false;
        bool ok = answer.Command == null || Executor.TryExecute(answer.Command, new CommandContext(World, WorldBuilder.RngFor(World)));
        if (ok) { item.Question = fresh; item.Resolved = true; item.ChosenId = answerId; }
        SyncRng();
        return ok;
    }

    /// <summary>The domain economy (GDD §17), or null when the content set defines no holdings catalog.</summary>
    public Economy? Economy => _economy;
    /// <summary>The rings of the galaxy as behaviour (GDD §19): allegiance, lawlessness, rebellion, secession.</summary>
    public RegionSystem Regions => _regions;

    /// <summary>The crisis system (GDD §16), or null when the content set defines no crises.</summary>
    public CrisisEngine? Crises => _crises;

    /// <summary>The power-balance system (GDD §7), or null when the content set defines no spheres.</summary>
    public SphereSystem? Spheres => _spheres;

    /// <summary>The progression system (GDD §13), or null when the content set defines no titles.</summary>
    public ProgressionSystem? Progression => _progression;

    /// <summary>The dynasty lifecycle (GDD §14) — always present (aging/death/birth/succession).</summary>
    public DynastySystem Dynasty => _dynasty;

    /// <summary>The fleet layer (GDD §6/§19): transit, upkeep, incursions, intel. A no-op without a galaxy.</summary>
    public FleetSystem Fleets => _fleets;
    public NationSystem Nations => _nations;
    public AcademySystem Academy => _academy;
    public MarketSystem Market => _market;
    public VentureSystem? Ventures => _ventures;
    /// <summary>The Exchange: companies, shares, the yearly share prices (docs/ECONOMY_MARKET.md stage C).</summary>
    public CompanySystem? Companies => _companies;
    /// <summary>The three orders of the Republic: standing, sway, patrons and clients (docs/REPUBLIC.md stage 3).</summary>
    public OrderSystem Orders => _orders;

    /// <summary>Honorifics & Orders (GDD §13).</summary>
    public HonorSystem Honors => _honors;

    /// <summary>The Great-Crisis framework (GDD §16, M6): clock, stages, blocs, resolution.</summary>
    public GreatCrisisSystem GreatCrisis => _greatCrisis;
    public SenateSystem Senate => _senate;
    /// <summary>Dealings between houses: gifts, favours, pledged votes, threats and loans (docs/WEALTH.md).</summary>
    public DealingsSystem Dealings => _dealings;
    private readonly DealingsSystem _dealings;
    /// <summary>Trade between houses: a lot out of a store, and standing deals (docs/WEALTH.md).</summary>
    public HouseTradeSystem HouseTrade => _houseTrade;
    private readonly HouseTradeSystem _houseTrade;
    private readonly SenateSystem _senate;

    public TurnController(World world, ContentDatabase content, Director? director = null, int briefingBudget = ReportsAYear)
    {
        World = world;
        _content = content;
        MoneySettings.Apply(content, world);   // what things cost at this game's setting for how easy money is (docs/MONEY.md, "Settings")
        RetiredContent.Apply(world, content);   // what an older save holds that the content no longer has (docs/CITIES.md, "Kinds taken out")
        _rng = WorldBuilder.RngFor(world);
        Engine = new EventEngine(content, _rng, director);
        _economy = content.Holdings.IsEmpty ? null : new Economy(content.Holdings, content.Businesses);
        _regions = new RegionSystem(content.Names);
        _crises = content.Crises.Count == 0 ? null : new CrisisEngine(content.Crises, content.Recovery);
        _spheres = content.Spheres.IsEmpty ? null : new SphereSystem(content.Spheres, world.Difficulty, content.Offices);
        _progression = content.Titles.IsEmpty ? null : new ProgressionSystem(content.Titles);
        _fleets = new FleetSystem(content.Fleets, content.Holdings, content.ShipClasses, content.Friction) { Landings = content.Landings, RuseTexts = content.Ruses }; _fleets.Bind(world); FreeCompanySystem.Ensure(world, content.Companies);
        _senate = new SenateSystem(content.Motions, content.Titles, _fleets, content.Offices) { Policies = content.Policies, Nations = content.Nations, Parties = content.Parties };
        if (world.Galaxy != null) { Praetoria.Core.Galaxy.SystemBodies.Furnish(world.Galaxy, content.Holdings); SystemWorks.Migrate(world, content.Holdings); }   // every system its sun, moons and features, once (docs/SYSTEMS.md): a save from before them gets them here
        _nations = new NationSystem(content.Nations, _fleets); if (world.Turn == 0) NationSystem.Seed(world, content.Nations); SystemWorks.SeedDevelopment(world, content.Holdings); ProvinceSystem.Seed(world, content.Holdings);   // the nations beyond the Reach (docs/FOREIGN_NATIONS.md)
        if (world.Turn == 0 && world.Laws.Count == 0) PolicySystem.ApplyCultures(world, content.Policies);   // every house begins with its culture's laws (GDD §19)
        FactionSystem.Use(world, content.Policies);   // this world's laws, not every world's (see FactionSystem.Policies)
        SenateActs.Use(world, content.Policies, content.Businesses);   // and for the rules that are handed no catalogue: the Acts of the Senate (docs/SENATE.md, "The Senate's law, enlarged")
        VoteMarks.Use(world, _senate);   // and a word given in a report says what it costs with the bench and the patron (docs/events/votes.md, "Promises", round 2)
        LocalLawSystem.Use(world, content.Policies);   // and the laws of single worlds (docs/POLITICS.md, "Local law")
        if (world.Turn == 0 && world.Factions.Count == 0) FactionSystem.Seed(world, content.Parties, id => _senate.Weight(world, id));   // the four parties of the Republic (docs/REPUBLIC.md)
        _fleets.Policies = content.Policies; _fleets.Trade = content.Trade; _regions.Policies = content.Policies; if (_economy != null) { _economy.Policies = content.Policies; _economy.Market = content.Trade.Market; _economy.Trade = content.Trade; }   // and the exchanges, for what a house's stores would fetch (Wealth.FetchOf)
        if (world.Market != null && !content.Trade.Market.IsEmpty) MarketSystem.Of(world, content.Trade.Market);   // each good's usual price kept on its state, for a save from before it was (one settled price, round 3)
        _academy = new AcademySystem(content.Academy, content.Names);
        _ventures = _economy != null ? new VentureSystem(_economy, content.Businesses) : null;   // ventures as assets: value, bids, asks, sales (stage B)
        _market = new MarketSystem(content.Trade, _economy, _fleets, content.Nations); _market.Seed(world);   // the Reach's exchanges open at base prices (docs/ECONOMY_MARKET.md)
        _companies = _economy != null && !content.Exchange.IsEmpty ? new CompanySystem(_economy, content.Businesses, content.Exchange, content.Trade) { Nations = content.Nations } : null;   // the Exchange (stage C)
        if (_companies != null && !world.InAcademy) _companies.Seed(world);
        LadderSystem.Seed(world); LadderSystem.Open(world, content.Offices);   // the bench is not empty when a saga opens (docs/LADDER.md); before the orders are first measured
        _orders = new OrderSystem(_economy, _fleets, content.Titles, content.Offices, content.Market); if (!world.InAcademy && world.Houses.Values.All(h => h.Orders.Count == 0)) _orders.Tick(world);
        _polities = new PolitySystem(_fleets, content.Offices, _economy, content.Holdings, content.Businesses);
        _caesar = new CaesarSystem(_fleets, content.Offices); _senate.Caesar = _caesar; _senate.Polities = _polities; _regions.Polities = _polities;
        _charges = new ChargeSystem(content.Nations, content.Offices, _caesar);
        _senate.TitleLadder = _progression; if (_progression != null) _progression.Senate = _senate;   // a petition for a rung above Prefect is the Senate's to vote (docs/TITLES.md)
        if (world.Turn == 0) LegitimacyBook.Open(world);   // where each house's legitimacy began (docs/TITLES.md, "What legitimacy is made of")
        if (world.Turn == 0) RegardBook.Open(world);   // and what everyone thought of the house as the story began (docs/LIFE.md, "Why they think it")
        _senate.Exchange = _companies; if (_companies != null) _companies.Offices = content.Offices;
        _npcAi = new NpcAi { ShipClasses = content.ShipClasses, Titles = content.Titles, Policies = content.Policies, Nations = content.Nations, Trade = content.Trade, VentureTrade = _ventures, Exchange = _companies, Orders = _orders, HoldingCatalogForFounding = content.Holdings, Progression = _progression };
        _dynasty = new DynastySystem { Content = content };
        _ambitions = new AmbitionSystem(content.Businesses, content.Holdings, content.Titles, content.Careers) { Ventures = _ventures };
        if (world.Counter("health_opened") == 0) { world.WorldCounters["health_opened"] = 1; foreach (var c in world.Characters.Values) c.Health = Math.Min(c.Health, LifeSystem.Cap(c)); }   // nobody opens a saga haler than their years allow
        WealthSystem.Seed(world);   // the old names come with something handed down, once
        _household = new HouseholdSystem(content.Holdings, content.Businesses, content.Titles, content.Trade, content.Fleets.FuelHullsPerUnit) { Policies = content.Policies, Lean = (lw, m, id) => _senate.Lean(lw, m, id) };
        // Every marriage the world opens with gets its record, without fanfare. Once only: a save resumed mid-year must not
        // quietly record a wedding the year's own reckoning would have announced.
        if (world.Counter(CourtshipSystem.OpenedCounter) == 0) { CourtshipSystem.Sync(world, announce: false); world.WorldCounters[CourtshipSystem.OpenedCounter] = 1; }
        _honors = new HonorSystem(content.Honors);
        _dealings = new DealingsSystem(_economy, _senate, content.Motions);
        _houseTrade = new HouseTradeSystem(content.Trade, _economy, _fleets); _npcAi.HouseTrade = _houseTrade; _npcAi.Staff = _fleets;   // the staff's odds before a fleet sails on an enemy (round 2, G-02)
        _greatCrisis = new GreatCrisisSystem(content.GreatCrisis, _fleets); _greatCrisis.Polities = _polities;
        _briefingBudget = briefingBudget;
        Deeds.Use(world, new Deeds.Engines(content, _senate, _caesar, _polities, _fleets));   // and the things that stir of themselves (docs/STIRRINGS.md)
        Executor.Executed += (command, _) => AfterAct(command);
    }

    /// <summary>The flags marked this year, as the year's reports stand drawn on them.</summary>
    private void NoteMoments()
    {
        _drawnOn.Clear();
        foreach (var f in World.WorldFlags) if (World.WorldCounters.TryGetValue("mark:" + f, out int at) && at == World.Turn) _drawnOn.Add(f);
    }

    /// <summary>After an act of the head's in the year (a command, or an answer to a report): a world flag it has marked is a moment of the
    /// year, and a report that answers it is drawn at once into the year's reports (docs/EVENTS.md, "Moments in the year"). So the wedding
    /// comes with the match agreed, in its year, and not as the next year opens after the year in brief has told it as done.</summary>
    private void AfterAct(ICommand command)
    {
        if (Phase != TurnPhase.Action || World.InAcademy || command.ActorId != World.ProtagonistId) return;
        var fresh = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in World.WorldFlags) if (!_drawnOn.Contains(f) && World.WorldCounters.TryGetValue("mark:" + f, out int at) && at == World.Turn) fresh.Add(f);
        if (fresh.Count == 0) return;
        _drawnOn.UnionWith(fresh);
        // what stirs of itself, moved on by the head's own act (a captain beaten, a sheet signed), is told in its own year and not again in the next (docs/STIRRINGS.md)
        foreach (var f in fresh.Where(f => f.StartsWith(Deeds.MomentPrefix, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).ToList())
        {
            fresh.Remove(f); if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { f }, _briefing.Select(b => b.Fired.Def.Id)) is { } stirs) { _briefing.Add(new BriefingItem(stirs)); Deeds.Told(World, f); }
        }
        if (fresh.Count == 0) { SyncRng(); return; }
        if (Engine.DrawMoment(World, fresh, _briefing.Select(b => b.Fired.Def.Id)) is { } fired) { _briefing.Add(new BriefingItem(fired)); TutorialSystem.Drew(World, _content.Tutorial, fired.Def.Id); }
        SyncRng();
    }

    /// <summary>The market's news that is told in its own year, the nearest to the house first.</summary>
    private static readonly string[] MarketMoments = { FuelWar.MineFlag, RushSystem.BrokeMineFlag, ConvoySystem.TakenFlag, FuelWar.Flag, RushSystem.BrokeFlag, LawLife.DefiedFlag, LawLife.FoundFlag, LawLife.GaveWayFlag, LawLife.SettledFlag };
    public ActionPools PlayerPools => World.PoolsFor(World.ProtagonistId);
    /// <summary>Whether the player's house has anything a treasury action pays for: a fleet of its own to sail, lay up, recommission
    /// or send abroad, which is also what seizing a rank or the throne needs. Building and the market never spend one.</summary>
    public bool TreasuryActionsOfUse => World.Protagonist is { } me && World.Fleets.Values.Any(f => f.OwnerId == me.HouseId);
    /// <summary>The player's pools that are full or nearly so, said in lines, leaving out treasury actions when nothing could spend
    /// them (docs/PERSONA_PLAYTEST.md B1). The top bar and End Year's tooltip read this.</summary>
    public List<string> PlayerFullLines() => PlayerPools.FullLines(TreasuryActionsOfUse);

    /// <summary>Snapshot the RNG position into the World (call before serialising a save).</summary>
    public void SyncRng() => World.RngState = _rng.State;

    /// <summary>Begin a turn: advance the counter, refill every actor's pools, and compile the
    /// briefing. Leaves the controller in the Action phase, ready for player choices.</summary>
    public IReadOnlyList<BriefingItem> BeginTurn()
    {
        World.MidYear = null;   // a year that begins is no longer the middle of one: whoever loaded a save made mid-year and did not Resume it starts the next
        if (World.InAcademy) return BeginTerm();
        Presentation.TheStart.Open(World);   // the treasury as the start left it, before the turn that opens year I (E-10)
        World.Turn++;
        MapMarks.Open(World);   // last year's marks on the map are struck out (docs/GALAXY.md, "The year played back")
        World.Turning = true;   // what happens as the year turns is the year that ended's, and the chronicle dates it so (World.YearOfRecord)
        Presentation.TurnStages.Resume(World);   // the second half of the year's turn is watched as the first was
        if (World.Turn == 1) { TableSystem.SetBefore(World); StartPlot.Open(World); }
        CaesarSystem.Open(World);   // once, at the start of the first year in the Reach: the same moment in an unbroken run and a resumed one
        LadderSystem.Handover(World);   // a head who died after the year's business was drawn: the seat's year is the new head's
        foreach (var pools in World.Pools.Values) pools.Regenerate();
        AnnalsSystem.Close(World, _content, _economy, h => _senate.Weight(World, h));   // the year that ended, into the books for the charts, before anything of this one is reckoned (docs/ECONOMY_MARKET.md, "Over time"), RNG-free
        GreatWorks.Year(World, _content.Holdings); Commands.SendVoyageCommand.Return(World, _content.Nations);   // what the houses' works do this year: a hub's spread, an academy's admirals, a bank failing in a crash (docs/BUILDINGS.md), RNG-free
        using (Perf.Time("begin:_economy.Accrue")) { _economy?.Accrue(World); }     // RNG-free, so determinism is preserved (GDD §17)
        AnnalsSystem.Booked(World, _economy, _fleets);   // and what the turn booked to the player's house, by source, with the fleets' bill that follows
        SystemWorks.Tick(World, _content.Holdings);
        ProvinceSystem.Tick(World, _content.Holdings);   // provinces: demands left unanswered, houses that are gone, and what rivals ask (docs/PROVINCES.md)   // last year's marks are cleared before this year's works are finished (docs/SYSTEMS.md)
        using (Perf.Time("begin:ProjectSystem.Tick")) { ProjectSystem.Tick(World, _content.Holdings, _content.Businesses); }   // a year passes on every building site (docs/ECONOMY_MARKET.md stage B)
        _ambitions.Stood(World);   // and a venture one of the house began that stands now is told as founded, this year (the Fallen House playthrough)
        using (Perf.Time("begin:_ventures.Tick")) { _ventures?.Tick(World); }      // last year's offers lapse
        using (Perf.Time("begin:_regions.Tick")) { _regions.Tick(World); }        // the rings: lawlessness, allegiance, risings and secessions (GDD §19) — seeded only for a new leader's name
        TutorialSystem.Setup(World, _content.Tutorial, _senate);   // the tutorial's raiders and motion, in its first year (docs/TUTORIAL.md), RNG-free
        using (Perf.Time("begin:_pirates.Tick")) { _pirates.Tick(World); }        // raiders gather where the lanes are lawless, roam and plunder (GAP §6) — RNG-free
        MercenarySystem.Tick(World);   // companies out on hire: the year's pay, and whether they come home
        FreeCompanySystem.Tick(World, _content.Companies);   // the free companies: losses, pay, the peace, rebuilding, and who else hires (docs/MILITARY.md, "Free companies")
        using (Perf.Time("begin:_nations.BeforeBattles")) { _nations.BeforeBattles(World); }   // the Senate's peace beyond the Reach, before a fleet moves: no battle is fought after it is made
        using (Perf.Time("begin:_fleets.Tick")) { _fleets.Tick(World); }         // fleets move, eat, arrive; the intel picture refreshes (GDD §19) — RNG-free
        using (Perf.Time("begin:_fleets.ResolveBattles")) { _fleets.ResolveBattles(World, _rng); }   // warring fleets that share a system fight (seeded roll)
        ReadinessBook.Settle(World, ReadinessBook.Battle);   // what the battles took from each fleet's readiness, put down to them (docs/MILITARY.md, "Readiness and its causes")
        using (Perf.Time("begin:PirateSystem.AfterBattles")) { PirateSystem.AfterBattles(World, _fleets.LastBattles); PirateSystem.WriteFlags(World); }
        using (Perf.Time("begin:_fleets.ResolveConquests")) { _fleets.ResolveConquests(World); }       // an unopposed fleet in enemy space takes its holdings
        using (Perf.Time("begin:_fleets.UpdateIntel")) { _fleets.UpdateIntel(World); }            // ...and the picture after the fighting
        using (Perf.Time("begin:_nations.Tick")) { _nations.Tick(World); }                  // beyond the Reach: raids, expeditions, the wars abroad (docs/FOREIGN_NATIONS.md) — RNG-free
        using (Perf.Time("begin:unlit")) { UnlitSystem.Tick(World); }   // what the house's ships saw of the empty country, and what saw them (docs/UNLIT.md) — RNG-free
        using (Perf.Time("begin:narrows")) { NarrowsSystem.Tick(World); }   // who holds the Narrows and keeps their lamps (docs/NARROWS.md) — RNG-free
        using (Perf.Time("begin:stirrings")) { Deeds.Begin(World); }   // guests, captains hired, the towns of the far country (docs/STIRRINGS.md) — RNG-free
        using (Perf.Time("begin:road")) { RoadSystem.Tick(World); }   // the Great Road: who keeps it, what the gates take, what the player is told of it (docs/GREAT_ROAD.md) — RNG-free
        _fleets.StandDownLandings(World);
        if (World.Joined.Count > 0) _fleets.MusterAll(World);   // a battle joined as the year turned is drawn as the year's turn left it: a war that ended stands it down, a company that left is out of its line (the playtest of 2026-12, B7)
        using (Perf.Time("begin:_market.Tick")) { _market.Tick(World); MarketSystem.Sweep(World); }   // the year's prices, from what the houses produced and consumed (docs/ECONOMY_MARKET.md) — RNG-free
        using (Perf.Time("begin:_houseTrade.Offer")) { _houseTrade.Offer(World); }   // a house's word of a bargain, at the prices just set: RNG-free
        using (Perf.Time("begin:_companies.Tick")) { _companies?.Tick(World); }   // then the Exchange: earnings at those prices, dividends declared, the year's share prices
        using (Perf.Time("begin:_orders.Tick")) { _orders.Tick(World); }       // where every house stands in the Senate, in Arms and in Commerce, and who is whose client
        using (Perf.Time("begin:_spheres.Recompute")) { _spheres?.Recompute(World); }  // power-balance projection + threat/coalition (GDD §7), also RNG-free
        using (Perf.Time("begin:_progression.Apply")) { _progression?.Apply(World); }  // title soft-lock instability (GDD §13), also RNG-free
        using (Perf.Time("begin:_honors.Apply")) { _honors.Apply(World, _rng); }  // investitures when a distinction's conditions first hold (GDD §13)
        using (Perf.Time("begin:_greatCrisis.Tick")) { _greatCrisis.Tick(World, _rng); }   // the great clock advances; stages fire (GDD §16, M6)
        HeadSystem.Succeed(World);   // a head who fell in the battles as the year turned is followed in the year that ended (round 2, B-02); RNG-free
        FallenHouse.NameLedger(World);
        FallenHouse.Check(World);   // the house's last world lost to the fleets this year is known this year, before its reports are drawn (docs/PERSONA_PLAYTEST.md, D2); RNG-free

        World.Turning = false;
        Phase = TurnPhase.Briefing;
        _briefing.Clear(); Presentation.AimPayoff.Lower(World);   // last year's offer of an aim is over
        DynastySystem.MarkRanks(World);   // how long each has held the rank they hold, before the year's reports are chosen
        AmbitionSystem.Outgrow(World, _content.Careers);   // and what each wants, where they have outgrown it: no Admiral still wants to earn a command (docs/AMBITIONS.md)
        AmbitionSystem.RichAgain(World);   // and no one of the house still wants to see it rich again once it is (docs/AMBITIONS.md, "Outgrown")
        AmbitionSystem.HeirGone(World);   // and an heir named who died as the year turned is named no longer, nor read out as named
        AmbitionSystem.LoveGone(World);   // and leave to court one who has wed since is asked no longer
        _senate.WithdrawGone(World);   // a motion whose subject went as the year turned is withdrawn now, and not in the chronicle of the first report answered (the Fallen House playthrough: "House Lucent withdraws the annulment of an edict" under the exiles taken in)
        _senate.OpenYear(World);   // the forecast of each motion to be counted this year, as the year opens: the count is set against it (C-02)
        VoteMarks.Leanings(World, _senate, World.Protagonist?.HouseId);   // who leans which way on the player's motion as the year opens, so a report that says so is right (docs/events/votes.md, "Promises")
        VoteMarks.Refresh(World, World.Protagonist?.HouseId);   // and the bargains and favours as they stand after the year's turn: a war or blood since the session closes a bargain with that house
        Presentation.Conduct.Settle(World, _content);   // what a dead head was to be called is not said to the heir — RNG-free
        Ruses.Tick(World);   // the ruses of war: ready, or found out — RNG-free
        SiegeScenes.Project(World);   // the siege the house presses, for its reports — RNG-free
        Presentation.Lore.Tick(World);   // the clock of the Reach's past: a report of it every five to seven years, in every start (round 2, B-13) — RNG-free
        using (Perf.Time("begin:events"))
        {
            // the house's last world lost is the year's report, and does not wait on the draw: it is drawn first, as a moment of the year,
            // and in its place among the year's reports (docs/PERSONA_PLAYTEST.md, D2: it never came, that year or the next)
            if (FallenHouse.Untold(World) && Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { FallenHouse.Flag }, Array.Empty<string>()) is { } fall)
            { _briefing.Add(new BriefingItem(fall)); FallenHouse.Told(World); World.WorldCounters[Director.LullCounter] = 0; }
            // the Fallen House's own fall, told in its first year beside the year's report and not in its place (docs/LORE.md)
            int told = 0;
            // the tutorial's first report, the mentor's own: it is the first year's report (docs/TUTORIAL.md)
            if (TutorialSystem.Opening(World))
            {
                World.WorldFlags.Add(TutorialSystem.OpeningFlag);
                if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { TutorialSystem.OpeningFlag }, _briefing.Select(b => b.Fired.Def.Id)) is { } first) _briefing.Add(new BriefingItem(first));
            }
            // and those after it, which tell the tutorial's affair as its years open
            foreach (var due in TutorialSystem.Due(World, _content.Tutorial).ToList())
                if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { due.Flag }, _briefing.Select(b => b.Fired.Def.Id)) is { } next) { _briefing.Add(new BriefingItem(next)); TutorialSystem.Drew(World, _content.Tutorial, next.Def.Id); }
            // a campaign's chapter, if this saga is the telling of one and its next is due (docs/CAMPAIGNS.md)
            if (CampaignSystem.Open(World, _content.Campaigns, Engine, _fleets, _briefing.Select(b => b.Fired.Def.Id).ToList()) is { } chapter) { _briefing.Add(new BriefingItem(chapter)); World.WorldCounters[Director.LullCounter] = 0; }
            CampaignSystem.Mark(World, _content.Campaigns);
            if (FallenHouse.Opening(World))
            {
                FallenHouse.Open(World);
                if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { FallenHouse.OpeningFlag }, _briefing.Select(b => b.Fired.Def.Id)) is { } how) { _briefing.Add(new BriefingItem(how)); told = 1; }
            }
            // the start's own plot, a step every other year whatever else the year holds (StartPlot; docs/EVENTS.md, "A plot for each start")
            if (StartPlot.Due(World) is { } plot && Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { plot }, _briefing.Select(b => b.Fired.Def.Id)) is { } step)
            { _briefing.Add(new BriefingItem(step)); StartPlot.Dealt(World); World.WorldCounters[Director.LullCounter] = 0; }
            // and in the years between, a scene of the household's own long stories (FamilyThread; docs/EVENTS.md, "Family threads")
            // a great turn of the saga, if one is under way or may begin: it takes the place of one of the year's own reports (Upheaval; docs/EVENTS.md, "Great turns")
            bool great = false;
            if (Upheaval.Open(World, Engine, _content, CampaignSystem.Running(World, _content.Campaigns) != null, _briefing.Select(b => b.Fired.Def.Id).ToList()) is { } turnOf)
            { _briefing.Add(new BriefingItem(turnOf)); World.WorldCounters[Director.LullCounter] = 0; great = true; }
            // the household's own story gives way to it, but not for more than a year or two: people do not stop having a private life because the sun is going out
            if ((!great || FamilyThread.Overdue(World)) && FamilyThread.Open(World, Engine, CampaignSystem.Running(World, _content.Campaigns) != null, _briefing.Select(b => b.Fired.Def.Id).ToList()) is { } home)
                { _briefing.Add(new BriefingItem(home)); told++; }   // beside the year's own reports, never in place of one: the lull is not over for it
            // an aim met as the last year closed: the scene of it, with what to set out for next (Presentation.AimPayoff)
            if (!EventEngine.BurialWaiting(World) && Presentation.AimPayoff.Due(World, _content) is { } met)   // never ahead of a funeral: it waits a year
            {
                Presentation.AimPayoff.Raise(World, _content, met.Kin, met.Foe);
                if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { Presentation.AimPayoff.Flag }, _briefing.Select(b => b.Fired.Def.Id)) is { } done) { _briefing.Add(new BriefingItem(done)); told++; World.WorldCounters[Director.LullCounter] = 0; }
                Presentation.AimPayoff.Dealt(World);
            }
            // a turning point in the family is always a scene, and does not wait on the draw (FamilySystem.Turnings; docs/EVENTS.md)
            foreach (var turning in FamilySystem.Turnings.Where(World.HasFlag))
                if (!_briefing.Any(b => b.Fired.Def.Conditions.OfType<WorldFlagCondition>().Any(c => c.Value && c.Flag == turning))
                    && Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { turning }, _briefing.Select(b => b.Fired.Def.Id)) is { } turned)
                { _briefing.Add(new BriefingItem(turned)); World.WorldCounters[Director.LullCounter] = 0; break; }
            // how a plot of the head's ended last year (SchemeEnds; docs/EVENTS.md, "How a plot ends"); it does not come ahead of a funeral
            if (World.HasFlag(SchemeEnds.Flag))
            {
                if (!EventEngine.BurialWaiting(World) && Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { SchemeEnds.Flag }, _briefing.Select(b => b.Fired.Def.Id)) is { } ended)
                { _briefing.Add(new BriefingItem(ended)); told++; World.WorldCounters[Director.LullCounter] = 0; }
                SchemeEnds.Lower(World);
            }
            // a ruse of war in place, or how the last one ended (Ruses; docs/MILITARY.md, "Ruses of war"); it does not come ahead of a funeral
            if (World.RuseTold.Length > 0 && !EventEngine.BurialWaiting(World))
                foreach (var flag in new[] { Ruses.ReadyFlag, Ruses.EndFlag }.Where(World.HasFlag))
                    if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { flag }, _briefing.Select(b => b.Fired.Def.Id)) is { } ruse) { _briefing.Add(new BriefingItem(ruse)); told++; World.WorldCounters[Director.LullCounter] = 0; break; }
            // what was found in the empty country, or found the ships that went there (UnlitSystem; docs/UNLIT.md); it does not come ahead of a funeral
            if (UnlitSystem.Due(World) is { } dark && !EventEngine.BurialWaiting(World))
            {
                if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { dark }, _briefing.Select(b => b.Fired.Def.Id)) is { } word) { _briefing.Add(new BriefingItem(word)); told++; World.WorldCounters[Director.LullCounter] = 0; }
                UnlitSystem.Dealt(World);
            }
            // what the market did to the house this year: a war for its wells, its own shares broken, a convoy taken (docs/BOOMS.md, docs/REGIONS_TRADE.md)
            if (!EventEngine.BurialWaiting(World))
                foreach (var flag in MarketMoments.Where(World.HasFlag))
                    if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { flag }, _briefing.Select(b => b.Fired.Def.Id)) is { } trade) { _briefing.Add(new BriefingItem(trade)); told++; World.WorldCounters[Director.LullCounter] = 0; break; }
            // what stirs of itself: one report of it a year, the most pressing, and the rest keep till the next (docs/STIRRINGS.md)
            if (!EventEngine.BurialWaiting(World))
                foreach (var flag in Deeds.Due(World))
                    if (Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { flag }, _briefing.Select(b => b.Fired.Def.Id)) is { } stirs) { _briefing.Add(new BriefingItem(stirs)); told++; Deeds.Told(World, flag); World.WorldCounters[Director.LullCounter] = 0; break; }
            // the capital of the Republic taken by the house's own fleet is always answered for (CapitalFall)
            if (World.HasFlag(CapitalFall.TakenFlag) && Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { CapitalFall.TakenFlag }, _briefing.Select(b => b.Fired.Def.Id)) is { } keys)
            { _briefing.Add(new BriefingItem(keys)); World.WorldCounters[Director.LullCounter] = 0; }
            // a siege the house presses has a scene from under its walls every other year, whatever else the year holds (SiegeScenes; docs/MILITARY.md)
            if (SiegeScenes.Due(World) && Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { SiegeScenes.PressedFlag }, _briefing.Select(b => b.Fired.Def.Id)) is { } walls)
            { _briefing.Add(new BriefingItem(walls)); told++; SiegeScenes.Told(World); World.WorldCounters[Director.LullCounter] = 0; }
            // the Imperial court's report of the year, if it has one, is the year's report (ImperialCourt; round 2, F-01 and F-05)
            if (ImperialCourt.Check(World) is { } court)
            {
                var heard = Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { court }, _briefing.Select(b => b.Fired.Def.Id));
                if (heard != null) _briefing.Add(new BriefingItem(heard));
                ImperialCourt.Drawn(World, court, heard != null);
            }
            // the household at your table: one of those closest to the head comes to the head about what the year did to them, ahead of
            // the year's other reports (TableSystem; docs/ALIVE_PLAN.md, item 1)
            TableSystem.Drift(World); TableSystem.DatePromises(World);
            // a burial of the nearest waiting comes first (EventEngine.BurialWaiting): only a scene about a death comes beside it, and does not
            // take its place, so the one who mourns at the table and the steward with the arrangements come the same year
            bool burial = EventEngine.BurialWaiting(World);
            foreach (var scene in TableSystem.Scenes(World).Where(s => !burial || s.DeadId.Length > 0))
            {
                TableSystem.Raise(World, scene);
                var heard = Engine.DrawMoment(World, new HashSet<string>(StringComparer.Ordinal) { scene.Flag }, _briefing.Select(b => b.Fired.Def.Id));
                TableSystem.Lower(World, scene);
                if (heard == null) continue;
                _briefing.Add(new BriefingItem(heard)); TableSystem.Heard(World, scene); World.WorldCounters[Director.LullCounter] = 0;
                if (burial) told++;
                break;
            }
            int left = _briefingBudget - _briefing.Count + told;
            if (left > 0)
                foreach (var fired in Engine.SelectBriefing(World, left))
                    _briefing.Add(new BriefingItem(fired));
        }
        NoteMoments();
        TutorialSystem.Settle(World, _content.Tutorial);   // the coach meets a player who ran ahead of him where they are (docs/TUTORIAL.md)

        Presentation.TurnStages.End(World);
        Presentation.YearInBrief.Mark(World, _content); Presentation.PurseBook.Mark(World);   // where the treasury and the purse stand as the year opens, and how they moved over the last (the year in brief)
        var aheadOpen = World.Protagonist is { } h && World.House(h.HouseId) is { } m ? Presentation.YearAhead.For(World, _content.Holdings, _economy, _fleets, m, _content.Trade, _household) : null;
        Presentation.YearInBrief.KeepAhead(World, aheadOpen);   // the year ahead the brief prints, kept as it was (J-09)
        Presentation.YearInBrief.Point(World, aheadOpen);   // and a part of the game never found, pointed at once (round 4, newcomer C11, C16, D16)
        TreasuryTrend.Record(World);   // and the same figure year on year, for the warning before ruin: the treasury the top bar shows as each year opens, its income in (docs/PERSONA_PLAYTEST.md B9) — RNG-free
        Presentation.TheStart.Opened(World);   // and what the turn that opened year I brought, all told (E-10)
        World.NewsYearFrom = World.ActionFrom; World.ActionFrom = World.NewsSeq;   // the news of the year just ended, its months and its turn (the year in brief)
        Phase = TurnPhase.Action;
        _questions.Clear();   // the year's questions are gathered when they are asked for
        SyncRng();
        // the reports as the year opens: a report a moment of the year brings on later joins Briefing, not this list, so a caller may
        // answer these in a loop over them (docs/EVENTS.md, "Moments in the year")
        return _briefing.ToArray();
    }

    /// <summary>The world as a save, in the middle of the year: what has been done this year is in it, and the year's reports with the
    /// answers already given. Between years it is the plain save. Loading it and calling <see cref="Resume"/> opens the same year where
    /// it was left; the year's turn afterwards is the same as if the game had never been closed.</summary>
    public string SaveMidYear()
    {
        SyncRng();
        if (Phase != TurnPhase.Action) return SaveSystem.Serialize(World);
        World.MidYear = new MidYear
        {
            Reports = _briefing.Select(b => new PendingReport { EventId = b.Fired.Def.Id, Roles = new Dictionary<string, string>(b.Fired.Binding.All), Resolved = b.Resolved, ChosenId = b.ChosenId, Version = b.Fired.Version, Reply = b.Reply }).ToList(),
            // the questions in their order: one still standing is gathered again from the world; one answered keeps what it said
            Questions = Questions.Select(q => PendingQuestion.Of(q.Question!, q.Resolved, q.ChosenId)).ToList()
        };
        try { return SaveSystem.Serialize(World); }
        finally { World.MidYear = null; }
    }

    /// <summary>Open the year a loaded world was saved in. A world saved between years begins its next year as always. A world saved in the
    /// middle of one is taken up where it was left: no year passes, nothing is drawn again, and the reports stand as they stood, answered
    /// or not. A report whose event is no longer in the content is left out.</summary>
    public IReadOnlyList<BriefingItem> Resume()
    {
        if (World.MidYear is not { } mid) return BeginTurn();
        World.MidYear = null;
        _briefing.Clear();
        foreach (var r in mid.Reports)
        {
            if (_content.Event(r.EventId) is not { } def) continue;
            _briefing.Add(new BriefingItem(new FiredEvent(def, Binding.From(r.Roles), r.Version)) { Resolved = r.Resolved, ChosenId = r.ChosenId, Reply = r.Reply });
        }
        NoteMoments();   // what was marked this year before the save has had its reports drawn already
        Phase = TurnPhase.Action;
        // the questions as they stood, in their order: an answered one as it was answered, a standing one as the world has it now
        _questions.Clear(); var standing = Presentation.Questions.Of(this, _content);
        foreach (var q in mid.Questions)
        {
            if (q.Resolved) _questions.Add(new BriefingItem(q.Asked(), World.ProtagonistId) { Resolved = true, ChosenId = q.ChosenId });
            else if (standing.FirstOrDefault(x => x.Key == q.Key) is { } still && !_questions.Any(x => x.Question!.Key == still.Key)) _questions.Add(new BriefingItem(still, World.ProtagonistId));
        }
        // and any that has come since is added when they are next asked for
        return _briefing.ToArray();
    }

    /// <summary>A term at the Academy opens in place of a turn (docs/ACADEMY.md): no world system runs and the year does not advance; the
    /// briefing carries the Academy's own events only (the event engine admits no others while it is in session).</summary>
    private IReadOnlyList<BriefingItem> BeginTerm()
    {
        _academy.BeginTerm(World);
        Phase = TurnPhase.Briefing;
        _briefing.Clear();
        foreach (var fired in Engine.SelectBriefing(World, AcademySystem.EventsPerTerm))
            _briefing.Add(new BriefingItem(fired));
        Phase = TurnPhase.Action;
        SyncRng();
        return _briefing.ToArray();
    }

    /// <summary>The choices for a briefing item, flagged Available only if requirements hold AND the
    /// player can afford the pool cost (GDD §9 — reading is free, acting costs).</summary>
    public List<OfferedChoice> Offer(BriefingItem item)
    {
        var pools = PlayerPools;
        var list = new List<OfferedChoice>(item.Fired.Def.Choices.Count);
        foreach (var choice in item.Fired.Def.Choices)
        {
            bool ok = Engine.IsChoiceAvailable(item.Fired, World, choice.Id) && pools.CanAfford(choice.Cost);
            list.Add(new OfferedChoice(choice, ok));
        }
        return list;
    }

    /// <summary>Player answers a briefing item. Routed through the command bus so the spend and the
    /// consequence-write happen atomically and get logged. Returns false if it wasn't affordable/legal.</summary>
    public bool Resolve(BriefingItem item, string choiceId)
    {
        if (Phase != TurnPhase.Action)
            throw new InvalidOperationException("Choices can only be resolved during the Action phase.");

        var cmd = new ResolveChoiceCommand(Engine, item.Fired, choiceId, World.ProtagonistId);
        bool ok = Executor.TryExecute(cmd, Context());
        if (ok) { Presentation.Recollection.Told(World, _content, item.Fired); Presentation.Recollection.Keep(World, _content, item.Fired, choiceId); item.Resolved = true; item.ChosenId = choiceId; item.Reply = Presentation.Replies.To(World, _content, item.Fired, choiceId); if (Presentation.Conduct.Given(World, _content, item.Fired, choiceId)) AfterAct(cmd); }
        SyncRng();
        return ok;
    }

    /// <summary>End the turn: NPC houses act (through commands), then return to Idle. Pools are NOT
    /// refilled here — that happens at the next BeginTurn, so a turn's spend is felt before relief.</summary>
    public void EndTurn()
    {
        if (World.InAcademy) { Phase = TurnPhase.Resolve; _academy.EndTerm(World); SyncRng(); Phase = TurnPhase.Idle; return; }   // the term closes; the world has not moved
        Phase = TurnPhase.Resolve; World.NewsFrom = World.NewsSeq; _questions.Clear(); World.Turning = false;   // what is told from here on is the coming year's news (docs/PLAYTHROUGH.md 14)
        // where the treasury stood when the head had done with the year, and what the top bar foretold the turn would bring: last year's
        // accounts split the head's own acts, the year's turn as foretold, and the turn besides (docs/MONEY.md, "Which year a figure belongs to")
        var ahead = World.Protagonist is { } head && World.House(head.HouseId) is { } mine ? Presentation.YearAhead.For(World, _content.Holdings, _economy, _fleets, mine, _content.Trade, _household) : null;
        Presentation.YearInBrief.MarkActed(World, ahead); Presentation.PurseBook.MarkActed(World, _content, _economy, ahead);   // the head's purse is reckoned with the treasury (docs/MONEY.md, "One ledger")
        Presentation.TurnStages.Begin(World, ahead, _economy, _fleets);   // and the turn's parts are watched, for the lines of the turn besides (docs/MONEY.md)
        using (Perf.Time("end:battles")) { _fleets.FightJoined(World); _fleets.LeaveLandings(World); }   // a battle the head did not fight is fought by the admiral, before the year's other business (docs/MILITARY.md, "A battle in three rounds")
        using (Perf.Time("end:orders")) { StandingOrders.Run(World, _content.Trade); }   // the standing orders on the Exchange, before the marshal buys fuel: he buys only what they left short (docs/ECONOMY_MARKET.md, "Standing orders") — RNG-free
        using (Perf.Time("end:sites")) { ProjectSystem.Restart(World); }   // a stalled site whose house now has the money starts again (docs/MONEY.md) — RNG-free
        using (Perf.Time("end:lapse")) { EdictSystem.Lapse(World); }   // edicts whose years are run lapse before the court is paid: an edict is read on as many paydays as it has years (docs/EDICTS.md); RNG-free
        using (Perf.Time("end:household")) { _household.Tick(World, Executor, Context()); CourtSystem.Tick(World, _content.Policies); PayrollSystem.Tick(World, _content.ShipClasses); }   // those the head has handed work to do it; the household's own lives go on (docs/HOUSEHOLD.md)
        using (Perf.Time("end:ambitions")) { _ambitions.Tick(World, Executor, Context()); using (Perf.Time("book:holders")) _ventures?.PayHolders(World); }   // the people of the house go after what they want (docs/AMBITIONS.md) — RNG-free
        using (Perf.Time("end:npc")) { _npcAi.Act(Executor, Context(), _crises, _economy == null ? null : _content.Holdings, _fleets.Rules, _content.Businesses); }   // NPCs act, invest, sail, and may author a crisis
        using (Perf.Time("end:edicts")) { EdictSystem.Tick(World, _content, Executor, Context()); }   // edicts lapse at the year's turn, and other houses and magistrates issue theirs (docs/EDICTS.md) — RNG-free
        using (Perf.Time("end:locallaw")) { LocalLawSystem.Tick(World, _content.Policies, Executor, Context(), _content.Holdings); }   // the other houses make law for single worlds (docs/POLITICS.md, "Local law") — RNG-free
        using (Perf.Time("end:senate")) { _senate.Tick(World); ForeignGoldSystem.Tick(World, _content.Nations, _senate, _content.Offices); }          // the Senate votes last session's motions and hears new ones (GDD §6.1); then gold from beyond the Reach for any war on the docket (docs/BEYOND.md) — RNG-free
        using (Perf.Time("end:policy")) { PolicySystem.Tick(World, _content.Policies); LawLife.Tick(World, _content.Policies, _content.Offices); }   // the estates weigh the laws (GDD §6.1) — RNG-free

        // Organic onset: the ripe-conditions roll (GDD §16 mixed origin). NPC-authored crises this
        // turn are already active, so they're excluded from the causable pool here.
        if (_crises != null)
        {
            var organic = _crises.RollOrganic(World, _rng, abstainWeight: 3.0 / Math.Max(0.25, World.Difficulty));
            if (organic != null) _crises.Trigger(organic, World, _rng);
            _crises.Decay(World, _rng);   // active crises wind down once their root cause eases (GDD §16)
            _crises.Recover(World);       // and with no crisis active, the realm's wounds close (data rules)
        }

        using (Perf.Time("end:stirrings")) { Deeds.End(World); }   // houses banded for an Act, trouble round one name, who is rubbing off on whom (docs/STIRRINGS.md) — RNG-free
        using (Perf.Time("end:service")) { ServiceSystem.Tick(World, _content.Offices); }   // commands by service: what has lapsed ends, and other houses name legates, borrow officers and seek commands (docs/MILITARY.md) — RNG-free
        using (Perf.Time("end:caesar")) { _caesar.Tick(World); TriumphSystem.Tick(World, _senate, _caesar); }   // and the triumph at the gate, and leave to stand in absence (docs/CAESAR.md) — RNG-free
        using (Perf.Time("end:charges")) { _charges.Tick(World); }   // the accused answer, after the generals and before the courts sit (docs/LADDER.md, "A charge against the powerful") — RNG-free
        using (Perf.Time("end:polities")) { _polities.Tick(World); }   // wars of independence won, lost or still fought; who may break away (docs/BREAKAWAY.md) — RNG-free   // crews and their commanders, recalls answered, the civil war if there is one (docs/CAESAR.md) — RNG-free
        using (Perf.Time("end:ladder")) { LadderSystem.Tick(World, _content.Offices, _content.Policies); LadderSystem.CommandYear(World, _content.Careers); }   // seats lapse, magistrates are paid, the house's people put their names down (docs/LADDER.md) — RNG-free
        using (Perf.Time("end:opposition")) { Opposition.Tick(World, _senate, _content.Offices); HousePacts.Tick(World); WarSides.Tick(World, _fleets, _content.ShipClasses.Words); }   // the houses that hate the player answer with the player's own tools, and the long reply; pacts lapse and are made (round 2, E-03, E-10, E-11); RNG-free
        using (Perf.Time("end:life")) { LifeSystem.Tick(World, _content); HeadSystem.Tick(World); Upheaval.Tick(World); }   // health, the record of each life, ties that have lasted (docs/LIFE.md) — RNG-free
        CapitalFall.Tick(World, _fleets);   // the league against one who kept the capital (docs/MILITARY.md, "The capital taken")
        using (Perf.Time("end:throne")) { ThroneSystem.Tick(World, _content.Titles, _fleets); ThroneWar.Tick(World); }   // the hold on a throne, and a pretender when it fails (docs/THRONE.md) — RNG-free
        using (Perf.Time("end:emergency")) { EmergencySystem.Tick(World, _content.Offices); }   // emergency powers: due, laid down, kept or taken away (docs/EMERGENCY.md) — RNG-free
        using (Perf.Time("end:feud")) { FeudSystem.Tick(World); }   // blood between houses: asked for, answered, or let lie (docs/FEUD.md) — RNG-free
        using (Perf.Time("end:wealth")) { WealthSystem.Tick(World); _dealings.Tick(World); _houseTrade.Tick(World); _companies?.PrivateHolders(World); }   // allowances are paid, and people do as they like with their own money (docs/WEALTH.md) — RNG-free
        using (Perf.Time("end:education")) { EducationSystem.Tick(World); }   // everyone learns by what they do and what they study; children are brought up (docs/EDUCATION.md) — RNG-free
        using (Perf.Time("end:courtship")) { CourtshipSystem.Tick(World); }   // suits advance, rivals press, marriages warm or cool (docs/MARRIAGE.md) — RNG-free
        using (Perf.Time("end:dynasty")) { _dynasty.Tick(World, _rng); OfficeSystem.Deaths(World, _content.Offices); LadderSystem.Deaths(World, _content.Offices); HeadSystem.Succeed(World); }   // age, deaths→succession, births (GDD §14). RNG only where life turns.
        using (Perf.Time("end:family")) { _family.Tick(World); }          // kin with wills of their own (GDD §18) — RNG-free
        using (Perf.Time("end:disown")) { DisownSystem.Tick(World); ElectionWatches.Warn(World, _content.Offices); }   // struck from the line, cast out, and the undutiful will (docs/HOUSEHOLD.md); then, after the year's deaths, the warning before a count: the living who may stand (docs/QOL_PLAYTEST.md, item 14) — RNG-free
        using (Perf.Time("end:houses")) { HouseSystem.Tick(World); }      // names that have lost everything pass out of the rolls (GDD §13) — RNG-free
        FallenHouse.Tick(World);   // the player's house: its last world lost, for the aim (docs/GOALS.md) — RNG-free
        Vacancies.Sweep(World); Presentation.HouseAims.Tick(World, _content); Presentation.SmallAsks.Tick(this, _content);   // empty posts filled or long empty are let go; a head's aim, chosen or the next given (docs/GOALS.md, "An aim for each head") — RNG-free
        EdictSystem.EndWithIssuers(World);   // an edict whose issuer has left the position this year (an election, a seat, the powers, a death) ends with it (docs/EDICTS.md); RNG-free
        LegitimacyBook.CloseYear(World);   // what moved each house's legitimacy this year is entered, and adds up (docs/TITLES.md) — RNG-free
        RegardBook.CloseYear(World);   // the causes of what the dead thought, or what was thought of them, are let go
        Presentation.TurnStages.Pause(World);

        SyncRng();
        Phase = TurnPhase.Idle;
    }

    private CommandContext Context() => new(World, _rng);
}
