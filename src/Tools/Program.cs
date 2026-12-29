using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Tools;

// Praetoria headless console harness (BuildSpec §2 /src/Tools, §M1 acceptance).
// Subcommands:
//   play      [--seed N] [--turns N] [--auto] [--scenario id] [--save f] [--load f]   interactive (or auto) playthrough
//   demo      [--seed N]                                         scripted run that proves the cascade
//   validate                                                     lint the content set (CI gate)
//   qa        [--scenario id|all] [--seeds N] [--turns N]        soak with a randomised player: invariants, save/load, coverage
//   drift     --scenario id --seed N [--turns N]                 one game straight and once saved and resumed: the first year they differ, and how
//   roads     [--scenario id|all] [--seeds N] [--turns N]        three players with an end in view: how far each gets, what refuses them
//   upstart   [--seeds N] [--turns N]                            a new house from nothing, in each service: how far it climbs, and what stops it
//   perf      [--scenario id|all] [--turns N]                    where a turn's milliseconds go
//   caesar    [--scenario id|all] [--seeds N]                    how far generals get on the Caesar road in sixty years
//   service   [--scenario id|all] [--seeds N] [--turns N]        commands by service with a passive player: who held them, and how they ended
//   triumph   [--scenario id|all] [--seeds N] [--turns N]        the triumph at the gate and leave to stand in absence with a passive player
//   throne    [--scenario id|all] [--seeds N]                    how a throne is held: the hold, pretenders, and how often it changes houses
//   survive   [--scenario id|all] [--seeds N]                    how often a passive player's line ends, and when it weds
//   balance   [--scenario id|all] [--seeds N]                    prices, production, the Exchange and the orders after sixty years
//   heirs     [--scenario id] [--seeds N]                        friends and enemies handed down at a succession, with the rule and without
//   disown    [--scenario id] [--seeds N]                        who other houses strike from their lines or cast out, and why (DISOWN_PLAYER=1: the head strikes a child out)
//   charges   [--scenario id|all] [--seeds N] [--turns N]        a charge against the powerful: how the accused answer, exiles called home, threats (docs/LADDER.md)
//   gold      [--scenario id|all] [--seeds N] [--turns N]          foreign gold before a war vote: offers made, taken, refused, exposed, votes turned, charges (GOLD_WAR=thessar:8, GOLD_PLAYER=take)
//   events    [--scenario id|all] [--years N] [--seeds N] [--act]  each start played by a stand-in who answers reports: how often each card came, repeats for one head, misfires (docs/TOOLS.md)
//   senate    [--scenario id|all] [--seeds N] [--years N]       how often the Senate is of one mind: unanimous, near-unanimous and contested votes (docs/SENATE.md, "A Senate less unanimous")
//   fuel      [--scenario id|all] [--seeds N] [--turns N]        the player's house at war ten years, buying its fuel: what helium-3 costs against its income (docs/MILITARY.md)
//   battles   [--scenario id|all] [--seeds N] [--turns N] [--act]  every battle of a passive run by the favourite's chance before a shot: how many are real (docs/MILITARY.md)
//   purses    [--scenario id|all] [--seeds N] [--size s]         the other houses' treasuries and incomes over twenty years against the player's (docs/WEALTH.md)
// The whole simulation runs here without Godot — the Milestone-1 rule.

var (command, opts) = ParseArgs(args);

try
{
    return command switch
    {
        "validate" => Commands.Validate(),
        "demo"     => Commands.Demo(opts),
        "turn"     => Commands.Turn(opts),
        "economy"  => Commands.Economy(opts),
        "crisis"   => Commands.Crisis(opts),
        "spheres"  => Commands.Spheres(opts),
        "progression" => Commands.Progression(opts),
        "dynasty"  => Commands.Dynasty(opts),
        "play"     => Commands.Play(opts),
        "help" or "--help" or "-h" => Help(),
        "version" or "--version" => Version(),
        "create"   => Commands.Create(),
        "map"      => Commands.Map(opts),
        "epilogue" => Commands.EpilogueOf(opts),
        "simulate" => Commands.Simulate(opts),
        "qa"       => Qa.Run(opts),
        "drift"    => Qa.Drift(opts),
        "roads"    => Scripted.Run(opts),
        "upstart"  => Scripted.RunUpstart(opts),
        "perf"     => Probes.PerfRun(opts),
        "unlit"    => UnlitProbe.Run(opts, args.Contains("--dark")),
        "landscape" => LandscapeProbe.Run(opts),
        "survive"  => Probes.Survive(opts),
        "balance"  => Probes.Balance(opts),
        "econ"     => Probes.Econ(opts),
        "scale"    => ScaleProbe.Run(opts),
        "navies"   => NavyProbe.Run(opts),
        "laws"     => LawsProbe.Run(opts),
        "stirrings" => StirringsProbe.Run(opts),
        "stirsoak" => StirSoak.Run(opts),
        "edicts"   => EdictsProbe.Run(opts),
        "caesar"   => Probes.Caesar(opts),
        "charges"  => ChargeProbe.Run(opts),
        "service"  => ServiceProbe.Run(opts),
        "triumph"  => TriumphProbe.Run(opts),
        "locallaws" => LocalLawsProbe.Run(opts),
        "throne"   => Probes.Throne(opts),
        "heirs"    => HeirsProbe.Run(opts),
        "disown"   => DisownProbe.Run(opts),
        "gold"     => GoldProbe.Run(opts),
        "events"   => EventsAudit.Run(opts),
        "senate"   => SenateProbe.Run(opts),
        "rise"     => RiseProbe.Run(opts),
        "fuel"     => FuelProbe.Run(opts),
        "battles"  => BattlesProbe.Run(opts),
        "warsave"  => WarSave.Run(opts),
        "maps"     => MapSketch.Run(Praetoria.Core.Data.ContentLocator.FindContentDir(), opts.Scenario, opts.Shape, opts.Seeds, opts.Size, opts.Save),
        "purses"   => PursesProbe.Run(opts),
        _ => Unknown(command)
    };
}
catch (ContentException ex)
{
    Console.Error.WriteLine($"Content error: {ex.Message}");
    return 2;
}

static (string, Options) ParseArgs(string[] args)
{
    string command = args.Length > 0 && !args[0].StartsWith('-') ? args[0] : "play";
    var o = new Options();
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--seed" when i + 1 < args.Length: o.Seed = ulong.Parse(args[++i]); break;
            case "--turns" when i + 1 < args.Length: o.Turns = int.Parse(args[++i]); break;
            case "--scenario" when i + 1 < args.Length: o.Scenario = args[++i]; break;
            case "--auto": o.Auto = true; break;
            case "--continue": o.Continue = true; break;
            case "--intensity" when i + 1 < args.Length: o.Intensity = args[++i]; break;
            case "--shape" when i + 1 < args.Length: o.Shape = args[++i]; break;
            case "--size" when i + 1 < args.Length: o.Size = args[++i]; break;
            case "--autonomy" when i + 1 < args.Length: o.Autonomy = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
            case "--seeds" when i + 1 < args.Length: o.Seeds = int.Parse(args[++i]); break;
            case "--years" when i + 1 < args.Length: o.Years = int.Parse(args[++i]); break;
            case "--act": o.Act = true; break;
            case "--difficulty" when i + 1 < args.Length: o.Difficulty = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
            case "--aggression" when i + 1 < args.Length: o.Aggression = args[++i]; break;
            case "--beyond" when i + 1 < args.Length: o.Beyond = args[++i]; break;
            case "--name" when i + 1 < args.Length: o.Creation.Name = args[++i]; break;
            case "--sex" when i + 1 < args.Length: o.Creation.Sex = args[++i]; break;
            case "--background" when i + 1 < args.Length: o.Creation.BackgroundId = args[++i]; break;
            case "--nature" when i + 1 < args.Length: o.Creation.Nature = Split(args[++i]); break;
            case "--aptitude" when i + 1 < args.Length: o.Creation.Aptitude = Split(args[++i]); break;
            case "--track" when i + 1 < args.Length: o.Creation.CareerTrack = args[++i]; break;
            case "--ambition" when i + 1 < args.Length: o.Creation.Ambition = args[++i]; break;
            case "--save" when i + 1 < args.Length: o.Save = args[++i]; break;
            case "--load" when i + 1 < args.Length: o.Load = args[++i]; break;
        }
    }
    return (command, o);
}

static int Help()
{
    Console.WriteLine($"praetoria {Praetoria.Core.PraetoriaVersion.Current} — <command> [options]");
    Console.WriteLine("  play [--seed N] [--turns N] [--auto] [--scenario id] [--save file] [--load file] [--continue]");
    Console.WriteLine("       [--name N] [--sex male|female] [--background id] [--nature A,B] [--aptitude A,B] [--track t] [--ambition a] [--difficulty 0.5..2] [--aggression seldom|often] [--beyond gentle|harsh]");
    Console.WriteLine("  create                         list character-creation choices (backgrounds, traits, tracks, ambitions)");
    Console.WriteLine("  map [--scenario id]            the galaxy: systems, lanes, and who holds what");
    Console.WriteLine("  epilogue --load file           the saga epilogue of a saved game");
    Console.WriteLine("  simulate [--scenario id|all] [--seeds N] [--turns N]   balance soak: aggregate stats over many seeds");
    Console.WriteLine("  qa       [--scenario id|all] [--seeds N] [--turns N]   QA soak: randomised play, determinism, save/load, coverage");
    Console.WriteLine("  drift    --scenario id --seed N [--turns N]            one game straight and once saved and resumed: the first year they differ");
    Console.WriteLine("  roads    [--scenario id|all] [--seeds N] [--turns N]   three players with an end in view (general, seceder, courtier): how far each gets, and what refuses them");
    Console.WriteLine("  events   [--scenario id|all] [--years N] [--seeds N] [--act]   each start played by a stand-in who answers reports: repeats, waiting times and misfires");
    Console.WriteLine("  fuel     [--scenario id|all] [--seeds N] [--turns N]   the player's house at war ten years, buying its fuel: what helium-3 costs against its income");
    Console.WriteLine("  battles  [--scenario id|all] [--seeds N] [--turns N] [--act]   every battle of a passive run, by the favourite's chance before a shot: how many are real");
    Console.WriteLine("  scale    [--scenario id|all] [--years N] [--seeds N]   what a hull costs against a building, and the people of the Reach over thirty years");
    Console.WriteLine("  turn [--seed N] [--turns N]   full Briefing→Action→Resolve cycle with pools + NPCs");
    Console.WriteLine("  economy [--seed N] [--turns N] domain economy: holdings accrue, invest in buildings");
    Console.WriteLine("  crisis [--seed N]              crisis gate/cascade/damper demonstration");
    Console.WriteLine("  spheres [--seed N]             power-balance: career feeds spheres feeds coalitions");
    Console.WriteLine("  progression [--seed N]         title ladder + legitimacy soft-lock (merit vs seize)");
    Console.WriteLine("  dynasty [--seed N]             aging, death, birth, succession (the dynasty outlives the man)");
    Console.WriteLine("  demo [--seed N]               cascade demonstration");
    Console.WriteLine("  validate");
    Console.WriteLine("  version");
    return 0;
}

static List<string> Split(string csv) =>
    csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

static int Version()
{
    Console.WriteLine($"Praetoria {Praetoria.Core.PraetoriaVersion.Current} — \"{Praetoria.Core.PraetoriaVersion.Codename}\" (headless core)");
    return 0;
}

static int Unknown(string c)
{
    Console.Error.WriteLine($"Unknown command '{c}'. Try 'help'.");
    return 1;
}

sealed class Options
{
    public ulong Seed = 1;
    public int Turns = 6;
    public bool Auto;
    public string Scenario = "academy_crucible";
    public string? Save;    // write the World here when the run ends (between turns)
    public string? Load;    // resume from a save instead of a fresh scenario
    public bool Continue;   // GDD §14 continue mode: a sworn house takes up the banner on dynasty death
    public double Difficulty = 1.0;   // GDD §14 one knob
    public string Aggression = "default";   // invasions from beyond: seldom | default | often (docs/BEYOND.md)
    public string Beyond = "default";       // the powers beyond: gentle | default | harsh
    public string Shape = "random";   // docs/GALAXY_SHAPES.md: random | spiral | ring | road | islands | rifts | written
    public string Size = "small";   // docs/GALAXY_SIZE.md: small | medium | large | extra_large
    public string Intensity = "default";   // GDD §20 crisis intensity: off | low | default | dominant
    public double Autonomy = 1.0;          // GDD §20 family autonomy
    public int Seeds = 10;                 // simulate: how many seeds
    public int Years;                      // events: how many years each start is played (0: twenty)
    public bool Act;                       // events: the stand-in gives the soak's random commands as well as answering reports
    public Praetoria.Core.Creation.CreationOptions Creation = new();   // character customisation at start
}
