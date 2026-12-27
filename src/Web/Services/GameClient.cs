using Praetoria.Core.Diagnostics;
using System.Net.Http.Json;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Web.Services;

/// <summary>
/// The one object the browser UI talks to (the web twin of the Godot layer's GameState). Owns the loaded content and the
/// live <see cref="TurnController"/>; components read projections from Core and call the few verbs here. No rules live
/// in this class. Content is fetched over HTTP into the WASM in-memory file system so the ordinary loaders run unchanged.
/// </summary>
public sealed class GameClient
{
    public const string ContentRoot = "/content";
    public const string AutosaveKey = "praetoria.autosave";
    /// <summary>How many saves are kept beside the running one (docs/PLAYTHROUGH.md, a first game: "save slots").</summary>
    public const int Slots = 3;
    /// <summary>Where a save lives in the browser: 0 is the running saga, 1 to <see cref="Slots"/> the kept ones.</summary>
    public static string SlotKey(int slot) => slot <= 0 ? AutosaveKey : "praetoria.slot." + slot;
    /// <summary>How many earlier years are kept by themselves beside the running saga (js/saves.js: as each year opens, the running saga
    /// as it last stood moves down to the first of them).</summary>
    public const int Backs = 3;
    /// <summary>Where the earlier years live: 1 is the year before, <see cref="Backs"/> the oldest.</summary>
    public static string BackKey(int n) => "praetoria.back." + n;
    /// <summary>Counts every change to the world (each <see cref="Settled"/>): the page is saved as it is hidden or closed only when this
    /// has moved since the last save.</summary>
    public int Version { get; private set; }
    /// <summary>A saga has just been begun and not yet saved: the page saves it at once (docs/QOL_PLAYTEST.md, B1), and says it has.</summary>
    public bool Begun { get; private set; }
    public bool TakeBegun() { bool b = Begun; Begun = false; return b; }
    /// <summary>What a save of the game as it stands is called in a list: the house, its head, the year and whether the year is under way, and when.</summary>
    public string SaveLabel()
    {
        if (World?.Protagonist is not { } p) return "A saga";
        return (World.House(p.HouseId)?.Name ?? "a house") + ", " + p.Name + ", year " + World.Turn + (World.InAcademy ? " (at the Academy)" : ActedThisYear ? ", the year under way" : "") + " · saved " + DateTime.Now.ToString("d MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    }

    private readonly HttpClient _http;
    public GameClient(HttpClient http) => _http = http;

    public ContentDatabase? Content { get; private set; }
    public TurnController? Turn { get; private set; }
    public World? World => Turn?.World;
    public IReadOnlyList<string> ScenarioIds { get; private set; } = Array.Empty<string>();
    /// <summary>The starts of the written stories (docs/CAMPAIGNS.md), in the order of their files: offered apart from the open starts.</summary>
    public IReadOnlyList<string> StoryIds => Content?.Campaigns.All.Select(c => c.Start).ToList() ?? new List<string>();
    public string ScenarioId { get; private set; } = "";
    public ulong Seed { get; private set; }
    public string? LoadError { get; private set; }
    public string? LastNotice { get; private set; }
    public int LoadedFiles { get; private set; }
    public int TotalFiles { get; private set; }

    /// <summary>Raised after anything that changes what the views should show.</summary>
    public event Action? Changed;
    private void Notify() => Changed?.Invoke();
    /// <summary>A command has been carried out (<see cref="Execute"/>), told before the screens are: what it sounds like is the sound's own
    /// to choose (Services/Sound.cs; Core's Soundscape.ForAct).</summary>
    public event Action<ICommand>? Acted;

    /// <summary>Something that cannot be taken back is about to be done: the player is asked first (docs/PLAYTHROUGH.md 2, 7).</summary>
    public sealed record ConfirmAsk(string Title, string Text, string Yes, Action OnYes, string No)
    {
        /// <summary>A choice made in the same box, as the war's goal is chosen in its declaration (docs/QOL_PLAYTEST.md, item 21): the rows to
        /// pick from, what the pick is called, and what is done with the pick on yes (in place of <see cref="OnYes"/>).</summary>
        public IReadOnlyList<AskChoice>? Choices { get; init; }
        public string ChoiceLabel { get; init; } = "";
        public Action<string>? OnChoose { get; init; }
        /// <summary>The command a yes carries out, when it is one: the box asks it whether it can still be done when it is shown and when it
        /// is pressed, and greys with why when the deed was done another way meanwhile (the persona loop, round 2, N-09: "'Name Mira Voss?'
        /// stayed open after I appointed her from the House window. It then failed").</summary>
        public ICommand? Command { get; init; }
        /// <summary>A third answer that sees to what the question warns of and then goes on (the price trend, 2026-12-24: "your own purse holds
        /// enough to clear it", with no way there to do it).</summary>
        public (string Label, Action Do)? Also { get; init; }
        /// <summary>A table under the text, where a list of many would be a wall of words (the persona loop, round 2, N-08: the bench's
        /// houses, each with its seats, its side and why).</summary>
        public ConfirmTable? Table { get; init; }
    }
    /// <summary>A confirm's table: the column heads, the rows, and a line over it.</summary>
    public sealed record ConfirmTable(IReadOnlyList<string> Heads, IReadOnlyList<ConfirmRow> Rows, string Caption = "");
    /// <summary>A row of a confirm's table: its cells in the order of the heads, and its tone ("up" for, "down" against, "" neither).</summary>
    public sealed record ConfirmRow(IReadOnlyList<string> Cells, string Tone = "");
    /// <summary>A row of a choice in the box: its id, its line, a line under it, and why it cannot be picked (null when it can).</summary>
    public sealed record AskChoice(string Id, string Label, string Sub, string? Refusal = null);
    /// <summary>The row picked in the box's choice.</summary>
    public string AskPicked { get; private set; } = "";
    public void AskPick(string id) { AskPicked = id; Notify(); }
    public ConfirmAsk? Asking { get; private set; }
    /// <summary>Ask before something is done. With the command a yes carries out, the box checks it can still be done (<see cref="AskStale"/>).</summary>
    // a new question puts away what came of the last act (round 4, dynast B3 and newcomer W22: an outcome box hidden under a question
    // came back over another window once the question was answered, minutes after the act it told of).
    public void Ask(string title, string text, string yes, Action onYes, string no = "Leave it", ICommand? command = null, (string Label, Action Do)? also = null) { Told = null; Asking = new ConfirmAsk(title, text, yes, onYes, no) { Command = command, Also = also }; Notify(); }
    /// <summary>The third answer, where the question has one.</summary>
    public void AnswerAlso() { var also = Asking?.Also; Asking = null; also?.Do(); Notify(); }
    /// <summary>Ask, and on yes carry out one command: for the things that cannot be taken back (docs/PLAYTHROUGH.md, "Confirm before what cannot be undone").</summary>
    public void AskDo(string title, string text, string yes, ICommand command) => Ask(title, text, yes, () => Execute(command), command: command);
    public void Answer(bool yes)
    {
        var a = Asking; Asking = null;
        // pressed when it can no longer be done: nothing is tried, and the notice says why in plain words, not "Could not: ..."
        if (yes && a != null && StaleOf(a) is { } no) { LastNotice = "Not done: " + no; Notify(); return; }
        if (yes) { if (a?.OnChoose != null) a.OnChoose(AskPicked); else a?.OnYes(); }
        Notify();
    }
    /// <summary>Why the open confirm's command can no longer be done, in a sentence ("It is done already, or can no longer be done: she
    /// governs Greywater already."), or null when it can, or when the confirm carries no command.</summary>
    public string? AskStale() => Asking is { } a ? StaleOf(a) : null;
    private string? StaleOf(ConfirmAsk a)
    {
        if (a.Command is not { } c || World == null || Turn == null) return null;
        var ctx = Ctx; bool can; try { can = c.CanExecute(ctx); } catch { return null; }
        if (can) return null;
        string? why = RefusalOf(c, ctx);
        return why is { Length: > 0 } ? $"It is done already, or can no longer be done: {Plain(why).TrimEnd('.')}." : "It is done already, or can no longer be done.";
    }
    /// <summary>A command's own reason for refusing, where it gives one (most commands have a Refusal(ctx)); null otherwise.</summary>
    public static string? RefusalOf(ICommand c, CommandContext ctx)
    {
        try { return c.GetType().GetMethod("Refusal", new[] { typeof(CommandContext) })?.Invoke(c, new object[] { ctx }) as string; }
        catch { return null; }
    }
    /// <summary>Ask the bench to choose its leader (FactionSystem.Challenge): what it would come to in a few lines, and the bench's houses as a
    /// table, each with its seats, its side and why, in place of the paragraph of thirty houses (the persona loop, round 2, N-08).</summary>
    public void AskBench(ChallengeLeaderCommand cmd, string benchName)
    {
        if (World is not { } w || Turn is not { } tc || w.Protagonist is not { } me) return;
        var (text, rows) = BenchAsk.Of(w, id => tc.Senate.Weight(w, id), me.HouseId, cmd.Says(w));
        var table = rows.Count == 0 ? null : new ConfirmTable(new[] { "House", "Seats", "For", "Why" },
            rows.Select(r => new ConfirmRow(new[] { r.House, r.Seats.ToString(System.Globalization.CultureInfo.InvariantCulture), r.ForYou ? "you" : r.Leader, Cap(r.Why) }, r.ForYou ? "up" : "down")).ToList(),
            "House by house");
        Told = null; Asking = new ConfirmAsk("Ask " + benchName + " to choose its leader?", text, "Ask the bench", () => Execute(cmd), "Leave it") { Command = cmd, Table = table };
        Notify();
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    // ---- the questions asked before what starts a war or binds the house (docs/PLAYTHROUGH.md 7) ----

    /// <summary>War on a house: what it costs, what it has, who will send it ships.</summary>
    public void AskWar(string targetId, string? goal = null)
    {
        var w = World!; var me = w.Protagonist!; var t = w.House(targetId); if (t == null) return;
        int mine = FleetSystem.StrengthOf(w, me.HouseId), theirs = FleetSystem.StrengthOf(w, targetId), levies = 0, myLevies = 0;
        foreach (var h in w.Holdings.Values) { if (!h.IsPlanet) continue; for (int i = 1; i < h.Provinces.Count; i++) { string holder = ProvinceSystem.HolderOf(h, i); if (holder == h.OwnerId || ProvinceSystem.Dues(w, Content!.Holdings, h, i).IsEmpty() && !w.EnemiesOf(h.OwnerId).Any() && h.Provinces[i].Dues <= 0) continue; if (h.OwnerId == targetId && holder != me.HouseId) levies++; else if (h.OwnerId == me.HouseId && holder != targetId) myLevies++; } }
        string text = t.Name + " has about " + Praetoria.Core.Counted.Hulls(theirs) + " of its own to your " + mine + "."
            + (levies > 0 ? " The houses with provinces under it may send it as many as " + Praetoria.Core.Counted.Squadrons(levies) + "." : "") + (myLevies > 0 ? " Those under you may send you " + myLevies + "." : "")
            + " Its head will think far worse of you. The war ends when either side sues for peace and the other will have it, or when one cannot fight on. It costs " + Content!.Fleets.DeclareWarCost + " influence."
            + (FleetSystem.TruceCostSays(w, me.HouseId, targetId) is { Length: > 0 } truce ? " " + truce : "")   // the truce a peace left (round 1, D-23)
            // the staff's estimate (docs/MILITARY.md, "Readiness and its causes"): each fleet's readiness and what moved it, and what a year of war burns
            + " " + StaffEstimate.War(w, Content.Fleets, me.HouseId, AdvisorReports.Helium3Flow(w, Content, w.House(me.HouseId)!, YearAhead()))
            // the Senate's peace still standing between the two houses (persona playtest, round 1, C-15): breaking it is an offence
            + (ReachPeace.Stands(w, me.HouseId, targetId, w.Turn) is var laid and > 0 ? $" The Senate laid its peace on your two houses in year {laid}, and it stands to year {laid + ReachPeace.Years}: this war would break it, it would go on the courts' record, and any house could charge you with it before a praetor." : "");
        // the war's goal, named in the declaration as a casus belli is (docs/QOL_PLAYTEST.md, item 21): a world of theirs becomes the object of
        // a campaign at once, for the campaign's price besides; or none, and a campaign can be declared later on Military's Wars tab
        var rules = Content!.Fleets; var goals = DeclareWarCommand.Goals(w, me.HouseId, targetId); int both = DeclareWarCommand.Cost(rules, true);
        if (goals.Count == 0) { Ask("Declare war on " + t.Name + "?", text, "Declare war", () => Execute(new DeclareWarCommand(me.Id, targetId, rules))); return; }
        bool canBoth = Ctx.PoolsOf(me.Id).CanAfford(new Dictionary<string, int> { [Pool.Influence] = both });
        var seat = w.HoldingsOf(me.HouseId).Where(h => h.IsPlanet).Select(h => h.SystemId).FirstOrDefault();
        var rows = new List<AskChoice> { new("", "No goal yet", "Declare the war alone; a campaign can be named later, on Military's Wars tab") };
        foreach (var g in goals.Take(6))
        {
            int hops = seat != null ? w.Galaxy!.Hops(seat, g) : -1; var held = w.PlanetOf(g);
            rows.Add(new(g, held != null ? Places.Holding(w, held) : w.Galaxy!.System(g)?.Name ?? g, (hops > 0 ? Praetoria.Core.Counted.Lanes(hops) + " from your seat · " : "") + "a campaign for " + Praetoria.Core.Counted.Years(rules.CampaignTurns) + ", " + both + " influence in all",
                canBoth ? null : "needs " + both + " influence in all"));
        }
        AskPicked = !canBoth ? "" : goal != null && goals.Take(6).Contains(goal) ? goal : goals[0];   // from the map, the world looked at; else the nearest
        Told = null; Asking = new ConfirmAsk("Declare war on " + t.Name + "?", text + " Name its goal and the fleets within " + Praetoria.Core.Counted.Lanes(rules.CampaignRange) + " of it fight a tenth harder and are fed there, for " + rules.CampaignCost + " influence more.", "Declare war", () => { }, "Leave it")
        {
            Choices = rows, ChoiceLabel = "The war's goal",
            OnChoose = goal => Execute(new DeclareWarCommand(me.Id, targetId, rules, goal)),
        };
        Notify();
    }
    /// <summary>A holder asked to step down: whether it will go or fight is known before it is asked, and said.</summary>
    public void AskSeat(Holding planet, int index, string forId)
    {
        var w = World!; var me = w.Protagonist!; var cat = Content!.Holdings; string againstId = ProvinceSystem.HolderOf(planet, index); var against = w.House(againstId); if (against == null) return;
        bool yields = ProvinceSystem.WillYield(w, cat, me.HouseId, againstId); int mine = FleetSystem.StrengthOf(w, me.HouseId), theirs = FleetSystem.StrengthOf(w, againstId);
        string what = ProvinceSystem.What(planet, index), to = forId == me.HouseId ? "your own house" : w.House(forId)?.Name ?? "another house"; int cost = ProvinceSystem.DemandCost(cat, planet, index);
        string text = what + " was " + against.Name + "'s for life. You ask it to give it up to " + to + (cost > 0 ? ", for " + cost + " influence" : ", at no cost: it is withholding its dues") + ". "
            + (yields ? against.Name + " cannot hope to stand against you (" + Praetoria.Core.Counted.Hulls(theirs) + " to your " + mine + "): it will step down." + (index == 0 ? " It takes the province the new holder had, and is a rung the lower for it." : "")
                      : against.Name + " can hope to win (" + Praetoria.Core.Counted.Hulls(theirs) + " to your " + mine + "): it will not step down. Asking is war with " + against.Name + ".");
        Ask(yields ? "Ask " + against.Name + " to step down?" : "This means war with " + against.Name, text, yields ? "Ask" : "Ask, and go to war", () => Execute(new DemandSeatCommand(me.Id, planet.Id, index, forId, cat)));
    }
    /// <summary>A marriage by treaty is made at once, with no courtship and no terms.</summary>
    public void AskTreatyMarriage(string label, ICommand command) =>
        Ask("Marry by treaty?", label + ". The other family is asked today, as it would be on the first day of a courtship, and has said it would agree. The marriage is made at once on custom's terms: the customary dowry, and the children to carry the name custom gives them" + (command is ProposeMarriageCommand nm && World?.Char(nm.SuitorId) is { } ours0 && World.Char(nm.TargetId) is { } theirs0 ? ": " + CourtshipSystem.HouseSaid(World.House(CourtshipSystem.DefaultNameHouse(World, ours0, theirs0))) + "'s" : "") + ". One of your house who does not want the match will hold it against you, as in any marriage arranged for them. To offer other terms, or to bring round a family that would refuse, arrange the match in Dynasty, under Marriages."
            + (command is ProposeMarriageCommand pm && World?.Char(pm.TargetId) is { } theirs ? HousePacts.MarriageSays(World, theirs) : ""), "Make the marriage", () => Execute(command));   // what the marriage binds (round 2, E-11)
    public void AskAccident(string label, ICommand command)
    {
        // the odds in the confirm, as on the plate (the persona playtest, round 2, E-02), and what came of it told at once
        string head = label.Split("  (")[0], odds = command is AssassinateCommand k && World is { } w && w.Char(k.ActorId) is { } a && w.Char(k.TargetId) is { } t ? " Two agents: " + AssassinateCommand.OddsSays(w, a, t) + "." : "";
        Ask("Arrange an accident?", head + "." + odds + " Traced to you, it is a blood feud with that house, and the Senate hears of it. It cannot be called back once the order is given.", "Give the order", () => ExecuteTold(command, "Arrange an accident", head));
    }

    /// <summary>Whether anything has been done since this year began. A save is the start of the year (see <see cref="SaveJson"/>):
    /// what is done in a year is kept when the year is ended, and the screen says so.</summary>
    public bool ActedThisYear { get; private set; }

    /// <summary>The person whose profile is open over the screen, if any: any portrait opens it (docs/ART_DIRECTION.md).</summary>
    public string? ProfileId { get; private set; }
    /// <summary>The portraits, if the build ships any (tools/art/heads).</summary>
    public PortraitLibrary? Portraits { get; private set; }
    /// <summary>The things that have a painting (docs/BUILDINGS.md, tools/art/sets/works.py): the ids of buildings, great works and tracks of
    /// infrastructure with a picture in img/works. Empty when none was painted; a thing without one is shown without.</summary>
    public HashSet<string> WorkArt { get; private set; } = new();
    public string? WorkPicture(string id) => WorkArt.Contains(id) ? $"img/works/{id}.webp" : null;
    public void ShowProfile(string id) { if (World?.Char(id) == null || ProfileId == id) return; ProfileId = id; Notify(); }
    /// <summary>What came of a ruse of war, told over the whole page by the shell: a docked window would cut it at its edge (the playtest of 2026-12-26).</summary>
    // ---- the head's own duels (docs/MILITARY.md, "Blade to blade") ----
    private string _duel = "", _duelPut = "";
    /// <summary>The meeting whose window stands open, by its key (DuelCalls), or null: one that was opened, or one agreed to and not put off.</summary>
    public string? DuelKey => World == null || Turn == null ? null : _duel.Length > 0 ? _duel : Praetoria.Core.Systems.DuelCalls.Owed(World) is { } k && _duelPut != k + ":" + World.Turn ? k : null;
    public void OpenDuel(string key) { _duel = key; _duelPut = ""; Notify(); }
    /// <summary>The window closed with nothing fought: a meeting agreed to waits until the year's end.</summary>
    public void PutOffDuel() { _duelPut = DuelKey + ":" + (World?.Turn ?? 0); _duel = ""; Notify(); }
    public void DuelFought(Praetoria.Core.State.DuelFight d)
    {
        string? key = DuelKey; _duel = ""; if (key == null || World == null) return; var before = Changes.Take(World, Content);
        if (!Settle(new FoughtDuelCommand(World.ProtagonistId, key, d))) return;
        // the answer that agreed to it says what came of it: "nothing that can be counted" stood over a man cut twice (the fan's round)
        if (_duelFrom != null && _answered.TryGetValue(_duelFrom, out var o)) _answered[_duelFrom] = o with { Items = o.Items.Concat(Changes.Since(World, Content, before)).ToList(), Lines = o.Lines.Concat(Changes.Written(World, before)).ToList(), Later = false };
        _duelFrom = null; Notify();
    }
    private BriefingItem? _duelFrom;
    public Praetoria.Core.State.Ruse? RuseTold { get; private set; }
    private Func<Task>? _ruseThen;
    public void TellRuse(Praetoria.Core.State.Ruse? r, Func<Task>? then = null) { if (r == null) return; RuseTold = r; _ruseThen = then; Notify(); }
    public async Task CloseRuse() { if (RuseTold == null) return; RuseTold = null; var then = _ruseThen; _ruseThen = null; if (then != null) await then(); Notify(); }
    public void CloseProfile() { if (ProfileId == null) return; ProfileId = null; Notify(); }

    public bool Ready => Content != null;

    public async Task LoadAsync()
    {
        if (Content != null) return;
        try
        {
            var manifest = await _http.GetStringAsync("content/manifest.txt");
            var files = manifest.Split('\n').Select(l => l.Trim().Replace('\\', '/')).Where(l => l.Length > 0).ToList();
            TotalFiles = files.Count;
            foreach (var rel in files)
            {
                var text = await _http.GetStringAsync("content/" + rel);
                var path = Path.Combine(ContentRoot, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, text);
                LoadedFiles++;
                Notify();
            }
            try { Portraits = PortraitLibrary.Parse(await _http.GetStringAsync("img/people/people.json")); } catch { Portraits = null; }   // none painted: portraits are drawn
            try { using var wd = System.Text.Json.JsonDocument.Parse(await _http.GetStringAsync("img/works/manifest.json")); WorkArt = wd.RootElement.GetProperty("works").EnumerateArray().Select(x => x.GetString() ?? "").ToHashSet(); } catch { WorkArt = new(); }
            Content = ContentLoader.LoadFromDirectory(ContentRoot);
            ScenarioIds = Directory.EnumerateFiles(Path.Combine(ContentRoot, "scenarios"), "*.json")
                .Select(Path.GetFileNameWithoutExtension).Where(s => s != null).Select(s => s!).Where(s => ScenarioLoader.LoadFromContent(ContentRoot, s) is { Hidden: false, Campaign: false })   // fixtures are for tests and tools
                .OrderBy(s => s == "the_academy" ? "" : s, StringComparer.Ordinal).ToList();
        }
        catch (Exception ex) { LoadError = ex.Message; }
        Notify();
    }

    public Scenario Scenario(string id) => ScenarioLoader.LoadFromContent(ContentRoot, id);

    /// <summary>The reports of the first years of the last three sagas, by event id: kept by the page in the browser's own store, given to the next
    /// saga begun (World.SeenBefore).</summary>
    public HashSet<string> SeenBefore { get; } = new(StringComparer.Ordinal);

    /// <summary>A saga has just been begun from a written start, and its opening scenes have not been offered yet (Index.CheckPrologue).</summary>
    public bool Opening { get; set; }

    /// <summary>Start a run: build the world, apply character creation, open the first turn's briefing.</summary>
    public void Start(string scenarioId, ulong seed, CreationOptions creation, string mode, double difficulty, string intensity, double autonomy, string beyond = "default", string aggression = "default", string size = "small", string shape = Praetoria.Core.Galaxy.GalaxyLayout.Any, string ease = "standard", IEnumerable<string>? boosts = null, bool tutorial = false)
    {
        var content = Content ?? throw new InvalidOperationException("Content not loaded.");
        Changing();
        var world = WorldBuilder.FromScenario(Scenario(scenarioId), seed);
        world.Mode = mode; world.Difficulty = difficulty; world.CrisisIntensity = intensity; world.FamilyAutonomy = autonomy; world.Beyond = beyond; world.BeyondAggression = aggression; world.StewardKeeps = StewardKeeps;
        world.MoneyEase = ease; foreach (var ch in boosts ?? Array.Empty<string>()) world.Boosts.Add(ch);   // how easy money is, and what the game is begun with (docs/MONEY.md, "Settings")
        Praetoria.Core.Galaxy.GalaxyGrowth.Grow(world, content, size, tutorial ? (content.Tutorial.Shape.Length > 0 ? content.Tutorial.Shape : Praetoria.Core.Galaxy.GalaxyLayout.Written) : shape);   // a larger map, if one was asked for (docs/GALAXY_SIZE.md)
        if (!creation.IsEmpty) CharacterCreation.Apply(world, content, creation);
        ScenarioId = scenarioId; Seed = seed;
        MoneySettings.Begin(world);
        if (!tutorial) world.SeenBefore.UnionWith(SeenBefore);   // no two sagas open alike (docs/EVENTS.md)
        if (tutorial) TutorialSystem.Begin(world);   // the tutorial's coach takes the first years' place: never both (docs/TUTORIAL.md)
        else if ((FirstGame && Guided) || world.InAcademy) FirstStepsSystem.Begin(world, content.Academy.FirstYears, scenarioId);   // the first years (docs/ACADEMY.md); a sandbox begins without them
        Turn = new TurnController(world, content, briefingBudget: ReportsAYear); Turn.Fleets.HandBattles = HandBattles || tutorial;
        Turn.SyncRng();
        _base = null; _done.Clear(); _answered.Clear();
        Turn.BeginTurn();
        LastNotice = null; Begun = true; Opening = !tutorial;
        Settled(); Notify();
    }

    /// <summary>The blank world a character of the player's own making is laid over (docs/CHARACTER.md): for the workshop's lists of
    /// houses, worlds and systems. Built once per era.</summary>
    private readonly Dictionary<bool, World> _blank = new();
    public World BlankWorld(bool imperium)
    {
        if (!_blank.TryGetValue(imperium, out var w)) _blank[imperium] = w = WorldBuilder.FromScenario(Scenario(imperium ? CharacterWorkshop.ImperiumBase : CharacterWorkshop.RepublicBase), 1);
        return w;
    }
    /// <summary>A blank world of its own, to be changed: the start as the first day will find it (CharacterWorkshop.StartWorld).</summary>
    public World FreshBlank(bool imperium) => WorldBuilder.FromScenario(Scenario(imperium ? CharacterWorkshop.ImperiumBase : CharacterWorkshop.RepublicBase), 1);

    /// <summary>Start a run with a character of the player's own making.</summary>
    public void StartCustom(CustomCharacter spec, ulong seed, string mode, double difficulty, string intensity, double autonomy, string beyond = "default", string aggression = "default", string size = "small", string shape = Praetoria.Core.Galaxy.GalaxyLayout.Any, string ease = "standard", IEnumerable<string>? boosts = null)
    {
        var content = Content ?? throw new InvalidOperationException("Content not loaded.");
        Changing();
        var world = WorldBuilder.FromScenario(Scenario(CharacterWorkshop.BaseFor(spec)), seed);
        world.Mode = mode; world.Difficulty = difficulty; world.CrisisIntensity = intensity; world.FamilyAutonomy = autonomy; world.Beyond = beyond; world.BeyondAggression = aggression; world.StewardKeeps = StewardKeeps;
        world.MoneyEase = ease; foreach (var ch in boosts ?? Array.Empty<string>()) world.Boosts.Add(ch);   // how easy money is, and what the game is begun with (docs/MONEY.md, "Settings")
        Praetoria.Core.Galaxy.GalaxyGrowth.Grow(world, content, size, shape);   // a larger map, if one was asked for (docs/GALAXY_SIZE.md)
        CharacterWorkshop.Apply(world, content, spec);
        ScenarioId = "a character of your own"; Seed = seed;
        MoneySettings.Begin(world); world.SeenBefore.UnionWith(SeenBefore);
        if ((FirstGame && Guided) || world.InAcademy) FirstStepsSystem.Begin(world, content.Academy.FirstYears, "custom");   // the first years (docs/ACADEMY.md); a sandbox begins without them
        Turn = new TurnController(world, content, briefingBudget: ReportsAYear); Turn.Fleets.HandBattles = HandBattles;
        CharacterWorkshop.Finish(Turn, spec);
        Turn.SyncRng();
        _base = null; _done.Clear(); _answered.Clear();
        Turn.BeginTurn();
        LastNotice = null; Begun = true;
        Settled(); Notify();
    }

    // ---- undo (docs/PLAYTHROUGH.md, a first game: "undo the last action of the year") ----
    // A save takes too long in a browser to make one before every act. So the game keeps the year as it stood before anything was done
    // in it (_base: the save the autosave makes anyway, or the one that was loaded) and a list of what has been done since (_done). To
    // take the last act back it loads _base and does the others again, in order. Commands name things by id and take their dice from
    // the world's own state, so the same acts on the same world come out the same; nothing is rolled twice.
    private string? _base; private readonly List<(string what, Func<bool> again)> _done = new();
    public bool CanUndo => Turn != null && _done.Count > 0 && _base != null;
    /// <summary>The last act, in the words it was given as it was done: named then, while everything it names still stood (the persona
    /// round 5, the war gamer: Undo showed an internal id after a merge, the fleet merged away being gone by the time it was named).</summary>
    public string UndoWhat => _done.Count > 0 ? _done[^1].what : "";
    /// <summary>A command's own account of itself, with the names of things in place of their ids: for what the player is shown
    /// (<see cref="CommandWords"/>; docs/PERSONA_PLAYTEST.md, round 1, A-03).</summary>
    public string Plain(string what) => World is { } w ? CommandWords.Plain(w, Content, what) : what;
    /// <summary>How many things done this year can still be taken back, the last first.</summary>
    public int UndoSteps => _base != null ? _done.Count : 0;
    /// <summary>Before the first act of a year: the year as it stands, if no save of it has been made yet.</summary>
    private void Base() { if (_base == null && Turn != null) using (Perf.Time("client:undo base")) _base = Turn.SaveMidYear(); }
    /// <summary>Take the last thing done this year back: the game is as it was the moment before it.</summary>
    public void Undo()
    {
        if (!CanUndo) return;
        string json = _base!, scenario = ScenarioId, what = _done[^1].what; ulong seed = Seed;
        var keep = _done.Take(_done.Count - 1).ToList(); var learnt = World?.FirstSteps; var taught = World?.Tutorial;
        LoadJson(json);
        _base = json;
        bool whole = true;
        foreach (var step in keep) { Changing(); bool ok = step.again(); Turn!.SyncRng(); SettleFaces(); if (ok) _done.Add(step); else whole = false; }
        ScenarioId = scenario; Seed = seed; ActedThisYear = _done.Count > 0 || ActedThisYear; Told = null;   // the answers done again have told what came of them afresh (AnswerNow)
        if (World != null) FirstStepsSystem.Carry(learnt, World);   // the act is taken back; having found where it is done is not
        if (World != null) TutorialSystem.Carry(taught, World);   // nor the tutorial's steps: the coach does not go back with it
        LastNotice = whole ? "Taken back: " + what + "." : "Taken back: " + what + ". Something done before it could not be done again and is undone too.";
        Settled(); Notify();
    }

    /// <summary>Resolve phase, then the next Briefing — the End Turn button (GDD §9).</summary>
    public void EndTurn()
    {
        if (Turn == null || World == null) return;
        Asking = null; Told = null; _answered.Clear();   // a question or an outcome still open belongs to the year that is ending
        Changing();
        using (Perf.Time("client:resolve the year")) Turn.EndTurn();
        Turn.SyncRng();
        _base = null; _done.Clear();   // a year that has turned cannot be taken back
        ActedThisYear = false;
        if (!World.IsDynastyDead) using (Perf.Time("client:open the next year")) Turn.BeginTurn();
        LastNotice = null;
        Settled(); Notify();
    }

    /// <summary>What came of an answer or an act (docs/WEB_CLIENT.md, "What came of an answer"): what was asked, the answer given, what it
    /// really did as the chips a choice shows (Core's <see cref="Changes"/>: every store and pool, legitimacy, strain, skills, people, worlds,
    /// regard), and what the chronicle wrote.</summary>
    /// <param name="Later">Something was set that the rules act on at the year's turn (Changes.Pending): an answer that moved nothing a chip
    /// shows does not say "nothing changed" (docs/QOL_PLAYTEST.md, item 15).</param>
    public sealed record Outcome(string Title, string Chose, IReadOnlyList<StakeItem> Items, IReadOnlyList<string> Lines, bool Later = false);
    /// <summary>The words for an outcome with no chip: what is to come, or that nothing that can be counted moved.</summary>
    /// <param name="term">At the Academy a turn is a term, and its report card says what the term did.</param>
    public static string NothingYet(Outcome o, bool term = false) => o.Later
        ? term ? "Nothing that can be counted has moved yet: what it does comes at the term's end, and the report card will say it."
               : "Nothing that can be counted has moved yet: what it does comes at the year's end, and the year's news will say it."
        : "Nothing that can be counted changed by it.";   // quiet: the chronicle's line, where there is one, stands above it (Imperial Court playthrough, 2026-12-16)
    /// <summary>What came of an act from another window (<see cref="ExecuteTold"/>): said once in a box over the game, then dismissed. An
    /// answer to a report says what came of it inside its own window instead (<see cref="AnsweredOf"/>).</summary>
    public Outcome? Told { get; private set; }
    public void Dismiss() { Told = null; Notify(); }
    /// <summary>What came of each report answered this year, for its window: kept until the year ends, a save is loaded, or the answer is
    /// taken back (an answer done again by <see cref="Undo"/> tells it afresh).</summary>
    private readonly Dictionary<BriefingItem, Outcome> _answered = new(ReferenceEqualityComparer.Instance);
    public Outcome? AnsweredOf(BriefingItem item) => _answered.TryGetValue(item, out var o) ? o : null;

    /// <summary>Answer a report of the year, or a question the game is waiting on (a standing question: its answer is a command, docs/EVENTS.md,
    /// "Answers the game waits on"). What came of it is kept for the report's window.</summary>
    public bool Resolve(BriefingItem item, string choiceId, string title = "", string chose = "")
    {
        if (Turn == null || World == null) return false;
        Changing();
        Base();
        Told = null;   // what came of the last act goes when another is done (E-07)
        // a report is found again by its place in the year's list, a standing question by its key: the list a save is loaded with is in
        // the same order, and a question answered elsewhere since leaves the questions' list
        int at = Turn.Briefing.ToList().IndexOf(item); string key = item.Question?.Key ?? "";
        bool ok = AnswerNow(item, choiceId, title, chose);
        if (ok)
        {
            LastNotice = null;
            if (item.Question?.Kind == Questions.Battle || item.Question?.Kind == Questions.Landing && choiceId == "leave") Final();   // a battle left to the admiral is fought: it is final, as a round is
            else if (key.Length > 0) _done.Add(("your answer to " + Quoted(title), () => Turn != null && Turn.QuestionOf(key) is { } again && AnswerNow(again, choiceId, title, chose)));
            else if (at >= 0) _done.Add(("your answer to " + Quoted(title), () => Turn != null && at < Turn.Briefing.Count && AnswerNow(Turn.Briefing[at], choiceId, title, chose)));
            else { _base = null; _done.Clear(); }
            ActedThisYear = true;
        }
        Settled(); Notify();
        return ok;
    }
    private static string Quoted(string title) => title.Length > 0 ? "\u201c" + title + "\u201d" : "a report";
    /// <summary>The answer itself, between a picture of the house before and after: what came of it is what changed.</summary>
    private bool AnswerNow(BriefingItem item, string choiceId, string title, string chose)
    {
        var before = Changes.Take(World!, Content); string? owed = DuelKey;
        bool ok = item.Question != null ? Turn!.Answer(item, choiceId) : Turn!.Resolve(item, choiceId);
        if (ok) _answered[item] = new Outcome(title, chose, Changes.Since(World!, Content, before), Changes.Written(World!, before), Changes.Pending(World!, before));
        if (ok && DuelKey is { } now && now != owed) _duelFrom = item;
        return ok;
    }

    /// <summary>Carry out a command and say what came of it in the outcome box, as a report's answer does in its window: the same chips with
    /// the real figures (every store, the year's pools, legitimacy, strain, people, worlds, regard), and what the chronicle wrote. For acts
    /// whose whole result used to be one line in another window (docs/PLAYTHROUGH.md, Easy: "Read the accounts shows its finding where it
    /// was asked").</summary>
    public bool ExecuteTold(ICommand command, string title, string chose)
    {
        if (Turn == null || World == null) return false;
        var before = Changes.Take(World, Content);
        if (!Execute(command)) return false;
        Told = new Outcome(title, chose, Changes.Since(World, Content, before), Changes.Written(World, before), Changes.Pending(World, before));
        Notify();
        return true;
    }

    /// <summary>A context for asking a command whether it would be refused. Not for executing.</summary>
    public CommandContext Ctx => new(World!, WorldBuilder.RngFor(World!));

    public bool Execute(ICommand command)
    {
        if (Turn == null || World == null) return false;
        Changing();
        Base();
        Told = null;   // the last act's box goes when a new act is done (the persona playtest, round 2, E-07: a duty's answer stood over a charge's)
        string what = Plain(command.Said(World));   // in the player's words, said and named before it is done (docs/PERSONA_PLAYTEST.md, A5): a fleet merged away is gone after
        bool ok = Turn.Executor.TryExecute(command, new CommandContext(World, WorldBuilder.RngFor(World)));
        if (ok && World.Joined.Count > 0) Turn.Fleets.MusterAll(World);   // a company hired away, or a fleet that came, is in its battle's line, or out of it, at once (docs/MILITARY.md, "Reinforcements")
        Turn.SyncRng();
        LastNotice = ok ? null : $"Could not: {what}.";
        if (ok) { ActedThisYear = true; _done.Add((what, () => Turn != null && World != null && Turn.Executor.TryExecute(command, new CommandContext(World, WorldBuilder.RngFor(World))))); }
        Settled();
        if (ok) Acted?.Invoke(command);
        Notify();
        return ok;
    }

    // ---- a battle in three rounds (docs/MILITARY.md, "A battle in three rounds") ----
    private bool _handBattles = true;
    /// <summary>The player's battles are joined and fought by hand (Options, "Your battles"; <see cref="ClientSettings.HandBattles"/>), or
    /// fought at once by the admirals: set on the run's fleets, from the next year's battles.</summary>
    public bool HandBattles { get => _handBattles; set { _handBattles = value; if (Turn != null) Turn.Fleets.HandBattles = value || InTutorial; } }
    /// <summary>"What an answer will do", in Options: true when only its cost shows until it is given.</summary>
    public bool HideStakes { get; set; }
    private bool _stewardKeeps;
    /// <summary>The accounts are kept for the player (docs/HOUSEHOLD.md, "Kept by your steward"): written on the world, so the year turns by it.</summary>
    public bool StewardKeeps { get => _stewardKeeps; set { _stewardKeeps = value; if (World is { } w) w.StewardKeeps = value; } }
    /// <summary>Play a round of a joined battle by hand: the round fought, or null when it was refused. A round is final: Undo goes back no
    /// further than the year as it stands after it, so neither the round nor anything done before it this year can be taken back.</summary>
    public BattleRound? PlayTactic(string battleId, string tactic, string aim = "", bool send = false, IReadOnlyList<string>? orders = null, int flag = -1)
    {
        if (Turn == null || World == null) return null;
        Changing();
        var cmd = new PlayTacticCommand(World.ProtagonistId, battleId, tactic, Turn.Fleets, aim, send, orders, flag);
        bool ok = Turn.Executor.TryExecute(cmd, new CommandContext(World, WorldBuilder.RngFor(World)));
        Turn.SyncRng();
        LastNotice = ok ? null : $"Could not: {cmd.Said(World)}.";
        if (ok) { ActedThisYear = true; Final(); }
        Settled(); Notify();
        return ok ? cmd.Round : null;
    }
    /// <summary>The line of a joined battle drawn up before the first shot: a third kept back, or all of it forward.</summary>
    public void DrawUp(string battleId, bool hold) { if (Turn != null && World != null) Execute(new DrawUpCommand(World.ProtagonistId, battleId, hold, Turn.Fleets)); }
    /// <summary>"Leave it to the admiral": the rest of the battle fought at once. Final, as a round is.</summary>
    public bool LeaveToAdmiral(string battleId)
    {
        if (Turn == null || World == null) return false;
        Changing();
        var cmd = new LeaveToAdmiralCommand(World.ProtagonistId, battleId, Turn.Fleets);
        bool ok = Turn.Executor.TryExecute(cmd, new CommandContext(World, WorldBuilder.RngFor(World)));
        Turn.SyncRng();
        LastNotice = ok ? null : $"Could not: {cmd.Said(World)}.";
        if (ok) { ActedThisYear = true; Final(); }
        Settled(); Notify();
        return ok;
    }
    /// <summary>An order that is final, as a round is: a landing fought out, by hand or by whoever leads it.</summary>
    public bool Settle(ICommand cmd)
    {
        if (Turn == null || World == null) return false;
        Changing(); string said = cmd.Said(World);
        bool ok = Turn.Executor.TryExecute(cmd, new CommandContext(World, WorldBuilder.RngFor(World))); Turn.SyncRng();
        LastNotice = ok ? null : $"Could not: {said}."; if (ok) { ActedThisYear = true; Final(); }
        Settled(); Notify(); return ok;
    }
    /// <summary>What Undo goes back to is the year as it stands now: nothing done before this can be taken back.</summary>
    private void Final() { if (Turn == null) return; _base = Turn.SaveMidYear(); _done.Clear(); }

    public void Abandon() { Changing(); Turn = null; ActedThisYear = false; Begun = false; _base = null; _done.Clear(); Notify(); }

    // Between one action and the next the world does not change, so the projection is built once and pure questions the screens
    // ask (Senate weights, law tables) are memoised (ReadCache). Every method here that changes the world calls Changing() first
    // and Settled() after; nothing else in the client may change it.
    private CourtModel? _court; private AcademyModel? _academy; private bool _academyBuilt; private Goal? _goal; private bool _goalBuilt;
    private void Changing() { ReadCache.Close(); _coachBuilt = false; _court = null; _academy = null; _academyBuilt = false; _stepsBuilt = false; _goal = null; _goalBuilt = false; _ahead = null; _aheadBuilt = false; }
    private void Settled() { Version++; _coachBuilt = false; _court = null; _academy = null; _academyBuilt = false; _stepsBuilt = false; _goal = null; _goalBuilt = false; _ahead = null; _aheadBuilt = false; SettleFaces(); if (Turn != null) ReadCache.Open(); }
    /// <summary>Who wears which face (docs/ART_DIRECTION.md, "Who wears which face"), written down after every change: the player's face on
    /// nobody else, and a face of their own for each of those the player sees most, kept from year to year. Only the portraits read it.</summary>
    private void SettleFaces() { if (World != null && Portraits != null && Content != null) FaceCast.Settle(World, Content.Ancestries, Portraits.Book); }
    /// <summary>The goal under the top bar (docs/GOALS.md), built once for each state of the world.</summary>
    public Goal? Goal()
    {
        if (Turn == null || Content == null) return null;
        if (!_goalBuilt) { _goal = Goals.For(Turn, Content); _goalBuilt = true; }
        return _goal;
    }

    private YearAhead? _ahead; private bool _aheadBuilt;
    /// <summary>The year ahead of the player's house (docs/MONEY.md, "Which year a figure belongs to"): the top bar's small figures and
    /// every "the year ahead" of the windows, built once for each state of the world so that they are one figure.</summary>
    public YearAhead? YearAhead()
    {
        if (Turn == null || Content == null || World is not { InAcademy: false }) return null;
        if (!_aheadBuilt) { using (Perf.Time("client:the year ahead")) _ahead = Praetoria.Core.Presentation.YearAhead.For(Turn, Content); _aheadBuilt = true; }
        return _ahead;
    }

    public CourtModel Court()
    {
        if (_court != null) return _court;
        using (Perf.Time("client:build the projection")) _court = CourtProjection.Build(Turn ?? throw new InvalidOperationException("No run."), Content!);
        return _court;
    }
    /// <summary>The Academy year as the screen shows it, or null in a run that never went there (docs/ACADEMY.md).</summary>
    public AcademyModel? Academy()
    {
        if (Turn == null) return null;
        if (!_academyBuilt) { _academy = AcademyProjection.Build(Turn, Content!); _academyBuilt = true; }
        return _academy;
    }

    // ---- the first years (docs/ACADEMY.md, "The first years") ----
    /// <summary>This browser has not yet had its first game (the page reads it from what the browser keeps before a saga is begun): a saga
    /// begun now carries the first years' list, and shows the rail's labels by themselves. A saga that opens at the Academy carries the list
    /// whatever this says, for the cadet's choice of course decides it.</summary>
    public bool FirstGame { get; set; }
    /// <summary>The guidance this browser keeps (docs/GOALS.md, "Guided or sandbox"; <see cref="ClientSettings.Guided"/>), set by the page from
    /// its settings: guided, the map shows the player's aim; a sandbox shows only the warning before ruin, and a saga begun in one has no
    /// first years' list unless it opens at the Academy.</summary>
    public bool Guided { get; set; } = true;
    /// <summary>How many reports a year brings by itself (docs/WEB_CLIENT.md, "Quiet by default"): the engine's one, unless the address asks
    /// for more with <c>?reports=N</c> (1 to 5), as a browser script that reads the reports themselves does.</summary>
    public int ReportsAYear { get; set; } = TurnController.ReportsAYear;
    private FirstStepsModel? _steps; private bool _stepsBuilt;
    /// <summary>The first years' list as it stands, or null when it is not on the screen.</summary>
    public FirstStepsModel? FirstSteps()
    {
        if (World == null || Content == null) return null;
        if (!_stepsBuilt) { _steps = FirstStepsProjection.Build(World, Content); _stepsBuilt = true; }
        return _steps;
    }
    /// <summary>The player has opened a window or a tab ("house:ledger"), or picked a world on the map ("map"): a step may tick. Not an act
    /// of the game: nothing is changed that the rules read, and undo keeps it.</summary>
    public void Saw(string place)
    {
        if (World == null) return;
        bool steps = FirstStepsSystem.Saw(World, place), coach = TutorialSystem.Saw(World, place);
        if (!steps && !coach) return;
        _stepsBuilt = false; _coachBuilt = false; Notify();
    }
    /// <summary>The player puts the first years' list away.</summary>
    public void PutAwayFirstSteps() { if (World == null) return; FirstStepsSystem.Dismiss(World); _stepsBuilt = false; Notify(); }
    /// <summary>Whether the first years' list can be pinned now (the primer's last page): the saga's first three years are not over, and it
    /// has no list on the screen (none was begun, or it was put away).</summary>
    public bool CanPinFirstSteps => World is { InAcademy: false } w && !TutorialSystem.Running(w) && Content != null && w.Turn <= Content.Academy.FirstYears.Years && FirstSteps() == null
        && !(FirstStepsSystem.Active(w) && FirstStepsSystem.AllDone(w, Content.Academy.FirstYears));
    /// <summary>Pin the first years' list: one put away comes back as it was; a saga with none is given its start's (a saga begun in this
    /// session knows its start; a loaded one takes the list for a character of one's own, kept to what the house can do).</summary>
    public void PinFirstSteps()
    {
        if (!CanPinFirstSteps) return;
        var w = World!;
        if (FirstStepsSystem.Active(w)) w.FirstSteps!.Dismissed = false;
        else { var fs = FirstStepsSystem.Begin(w, Content!.Academy.FirstYears, Content.Academy.FirstYears.Starts.ContainsKey(ScenarioId) ? ScenarioId : "custom"); fs.Academy = false; }
        _stepsBuilt = false; Notify();
    }
    // ---- the tutorial (docs/TUTORIAL.md) ----
    /// <summary>A tutorial runs in this saga: its coach stands on the screen in the aim's place, and the first years' list does not.</summary>
    public bool InTutorial => World != null && TutorialSystem.Running(World);
    /// <summary>"Learn to play" on the title: the tutorial's own start and seed, the start's own character, the rules at their middle, and
    /// a line that goes on through a sworn house should it end (Continue): a first game is not lost on one death.</summary>
    public void StartTutorial()
    {
        var cat = (Content ?? throw new InvalidOperationException("Content not loaded.")).Tutorial;
        if (cat.IsEmpty) throw new InvalidOperationException("There is no tutorial in the content.");
        Start(cat.Start, cat.Seed, new CreationOptions(), World.ModeContinue, 1.0, "default", 1.0, tutorial: true);
    }
    private CoachModel? _coach; private bool _coachBuilt;
    /// <summary>The coach as it stands, built once for each state of the world; null when no tutorial runs.</summary>
    public CoachModel? Coach()
    {
        if (World == null || Content == null) return null;
        if (!_coachBuilt) { _coach = TutorialProjection.Build(World, Content); _coachBuilt = true; }
        return _coach;
    }
    private void Coached() { _coachBuilt = false; Version++; Notify(); }
    /// <summary>Next: on to the coach's next step, when this one is read or done.</summary>
    public void CoachNext() { if (World != null && Content != null && TutorialSystem.GoOn(World, Content.Tutorial)) Coached(); }
    /// <summary>Skip this step: the coach goes on without it, and counts it as skipped.</summary>
    public void CoachSkip() { if (World != null && Content != null && TutorialSystem.Skip(World, Content.Tutorial)) Coached(); }
    /// <summary>Back to the step before.</summary>
    public void CoachBack() { if (World != null && Content != null && TutorialSystem.Back(World, Content.Tutorial)) Coached(); }
    /// <summary>Fold the coach to a strip, or open it again.</summary>
    public void CoachFold(bool on) { if (World == null) return; TutorialSystem.Minimise(World, on); Coached(); }
    /// <summary>Quit the tutorial: the coach goes for good and the saga plays on as any other.</summary>
    public void CoachQuit() { if (World == null) return; TutorialSystem.Quit(World); Coached(); }
    /// <summary>The closing card is put away: the tutorial is over, and the saga plays on.</summary>
    public void CoachClose() { if (World == null) return; TutorialSystem.Close(World); Coached(); }
    /// <summary>Something the coach waits for that is done outside a command (the save).</summary>
    public void CoachDid(string act) { if (World != null && TutorialSystem.Did(World, act)) Coached(); }

    /// <summary>Whether this saga shows the rail's labels by themselves (a first game, for its first years), unless the player has chosen.</summary>
    public bool LabelsByThemselves => World != null && Content != null && FirstStepsSystem.Labels(World, Content.Academy.FirstYears);

    /// <summary>A save is the game as it stands now: in the middle of a year it holds what has been done this year and the year's
    /// reports with the answers given (<see cref="TurnController.SaveMidYear"/>), so loading it opens the same year where it was left.</summary>
    public string SaveJson()
    {
        if (Turn == null || World == null) throw new InvalidOperationException("No run.");
        string json = Turn.SaveMidYear();
        if (_done.Count == 0) _base = json;   // nothing done since: this is also what Undo would go back to
        return json;
    }

    /// <summary>Load a save: a year saved in its middle is taken up where it was left, and one saved between years begins.</summary>
    public void LoadJson(string json)
    {
        Changing();
        var world = SaveSystem.Deserialize(json); world.StewardKeeps = StewardKeeps;
        _base = json; _done.Clear(); ActedThisYear = world.MidYear != null; Begun = false;
        Turn = new TurnController(world, Content!, briefingBudget: ReportsAYear); Turn.Fleets.HandBattles = HandBattles || TutorialSystem.Running(world);   // the tutorial's battle is fought by hand
        ScenarioId = "(saved game)"; Seed = world.RngState;
        if (!world.IsDynastyDead) Turn.Resume(); else world.MidYear = null;
        Told = null; _answered.Clear();
        Settled(); Notify();
    }
}
