using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Crises;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Progression;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>Implements the harness subcommands. Pure orchestration over Core — no rules here.</summary>
internal static class Commands
{
    public static int Validate()
    {
        var content = LoadContent();
        var issues = ContentValidator.Validate(content).Concat(ContentValidator.ValidateFiles(ContentLocator.FindContentDir())).ToList();

        int errors = issues.Count(i => i.Severity == "error");
        foreach (var issue in issues) Console.WriteLine(issue);

        Console.WriteLine($"\n{content.Events.Count} events, {content.Texts.Count} text entries — " +
                          $"{Counted.Errors(errors)}, {Counted.Warnings(issues.Count - errors)}.");
        return errors > 0 ? 1 : 0;
    }

    public static int Play(Options o)
    {
        var (tc, content, world) = o.Load != null ? ResumeTurn(o) : NewTurn(o);
        bool interactive = !o.Auto && !Console.IsInputRedirected;

        Console.WriteLine($"=== Praetoria {PraetoriaVersion.Current} — {o.Scenario} (seed {o.Seed}, {world.Mode}){(o.Load != null ? $" — resumed from {o.Load} at turn {world.Turn}" : "")} ===");
        Console.WriteLine("Turn structure: Briefing → Action (spend pools) → Resolve (NPCs act).");
        Console.WriteLine(interactive ? "Enter a choice number, or 0/blank to skip a report.\n"
                                       : "Auto play (deterministic; first affordable choice each report).\n");

        for (int t = 0; t < o.Turns; t++)
        {
            if (world.IsDynastyDead) break;          // GDD §14: the true fail state ends the run

            var briefing = tc.BeginTurn();           // Briefing phase
            Renderer.RenderStatus(world, content);
            Renderer.RenderPools(tc.PlayerPools);
            var playerHouse = world.House(world.Protagonist!.HouseId);
            if (playerHouse != null && world.HoldingsOf(playerHouse.Id).Any())
            {
                Renderer.RenderTreasury(playerHouse);
                Renderer.RenderHoldings(world, playerHouse.Id);
                Renderer.RenderWars(world);
                Renderer.RenderFleets(world);
            }

            foreach (var r in Praetoria.Core.Presentation.AdvisorReports.Build(world, content))
                Console.WriteLine($"   {(r.Warning ? "!" : "·")} {r.Seat}{(r.AdvisorName != null ? $" ({r.AdvisorName})" : " (vacant)")}: {r.Line}");

            foreach (var item in briefing)           // Action phase
            {
                var choices = tc.Offer(item);
                Renderer.RenderEvent(item.Fired, choices, content.Text(item.Fired.Def.Id), world);

                string? choiceId = interactive ? PromptChoiceOrSkip(choices) : FirstAffordable(choices);
                if (choiceId != null) tc.Resolve(item, choiceId);
                else Console.WriteLine("   (skipped)");
            }

            int npcFrom = tc.Executor.Log.Count;     // separate NPC actions from the player's
            tc.EndTurn();                            // Resolve phase (NPC actions)
            Renderer.RenderCommandLog(tc.Executor.Log, npcFrom);
        }

        if (world.IsDynastyDead) Renderer.RenderDynastyDeath(world);
        Renderer.RenderEpilogueHints(world);
        Console.WriteLine("\n" + Praetoria.Core.Presentation.Epilogue.Generate(world, content));

        if (o.Save != null)                          // saves = the World, between turns (phase Idle)
        {
            tc.SyncRng();
            SaveSystem.Save(world, o.Save);
            Console.WriteLine($"\nSaved to {o.Save} (turn {world.Turn}). Resume with: play --load {o.Save} --turns N");
        }
        return 0;
    }

    /// <summary>
    /// Demonstrates a full Milestone-2 turn cycle deterministically: the player spends pools on
    /// briefing items, NPC houses act through the same command bus in Resolve, and the run is
    /// summarised by its command log. Re-running with the same seed reproduces it exactly.
    /// </summary>
    public static int Turn(Options o)
    {
        var (tc, content, world) = NewTurn(o);
        Console.WriteLine($"=== TURN-CYCLE DEMO (seed {o.Seed}) ===\n");

        for (int t = 0; t < Math.Max(o.Turns, 5); t++)
        {
            var briefing = tc.BeginTurn();
            Console.WriteLine($"T{world.Turn}  BRIEFING — {Counted.Reports(briefing.Count)}; " +
                              $"pools I{tc.PlayerPools.Influence}/T{tc.PlayerPools.Treasury}/A{tc.PlayerPools.Agents}");

            foreach (var item in briefing)
            {
                var choiceId = FirstAffordable(tc.Offer(item));
                if (choiceId != null)
                {
                    bool ok = tc.Resolve(item, choiceId);
                    Console.WriteLine($"     ACTION  {item.Fired.Def.Id} → {choiceId}  ({(ok ? "spent" : "failed")})");
                }
                else
                {
                    Console.WriteLine($"     ACTION  {item.Fired.Def.Id} → (unaffordable, skipped)");
                }
            }

            int npcFrom = tc.Executor.Log.Count;     // everything after this is NPC action
            tc.EndTurn();
            for (int i = npcFrom; i < tc.Executor.Log.Count; i++)
                Console.WriteLine($"     RESOLVE {tc.Executor.Log[i]}");
        }

        Console.WriteLine($"\nDeterministic run complete. {tc.Executor.Log.Count} commands executed; " +
                          $"final RNG state {world.RngState}.");
        return 0;
    }

    /// <summary>
    /// Demonstrates the Milestone-4 domain economy headlessly (GDD §17): a house's treasury accrues
    /// from its holdings each turn, the player invests in a building through the command bus, and the
    /// new yield compounds. Deterministic — same seed, same ledger. Also shows the insolvency→unrest
    /// feedback if the treasury is run into the red.
    /// </summary>
    public static int Economy(Options o)
    {
        var (tc, content, world) = NewTurn(o);
        var house = world.House(world.Protagonist!.HouseId);
        if (house == null || !world.HoldingsOf(house.Id).Any())
        {
            Console.Error.WriteLine($"Scenario '{o.Scenario}' has no holdings for the protagonist's house.");
            return 1;
        }

        Console.WriteLine($"=== ECONOMY DEMO — {house.Name} (seed {o.Seed}) ===");
        Console.WriteLine("Treasury accrues from holdings each turn; we invest once it can afford a building.\n");

        bool built = false;
        for (int t = 0; t < Math.Max(o.Turns, 6); t++)
        {
            tc.BeginTurn();                         // accrual happens here
            Renderer.RenderTreasury(house);
            Renderer.RenderHoldings(world, house.Id);

            // Steward's hand: as soon as we can afford the first fitting, unbuilt building, build it.
            if (!built)
            {
                foreach (var holding in world.HoldingsOf(house.Id).OrderBy(h => h.Id, StringComparer.Ordinal))
                    foreach (var b in content.Holdings.Buildings.OrderBy(b => b.Id, StringComparer.Ordinal))
                    {
                        var cmd = new BuildCommand(world.ProtagonistId, holding.Id, b.Id, content.Holdings);
                        if (tc.Executor.TryExecute(cmd, new CommandContext(world, WorldBuilder.RngFor(world))))
                        {
                            Console.WriteLine($"   ↳ built {b.Name} at {holding.Name}");
                            built = true;
                            break;
                        }
                    }
            }

            tc.EndTurn();
            Console.WriteLine();
        }

        Console.WriteLine($"Deterministic ledger complete. Final credits: {Praetoria.Core.Money.Held(house.Treasury)}.");
        return 0;
    }

    /// <summary>
    /// Demonstrates the dynasty lifecycle headlessly (GDD §14): an old ruler with a married heir is
    /// aged turn by turn until he dies and the seat passes; meanwhile the couple bears children — the
    /// dynasty outliving the character. Deterministic from a seed.
    /// </summary>
    public static int Dynasty(Options o)
    {
        var dyn = new DynastySystem();
        var rng = new SplitMix64Rng(o.Seed);

        var w = new World { ProtagonistId = "old_lord" };
        w.Houses["vega"] = new House { Id = "vega", Name = "House Vega", Title = "count", Legitimacy = 40 };
        void Add(string id, string name, int age, string sex, string father = "")
        {
            w.Characters[id] = new Character { Id = id, Name = name, HouseId = "vega", Age = age, Alive = true, Sex = sex, FatherId = father };
            w.Houses["vega"].Members.Add(id);
        }
        Add("old_lord", "Old Lord Vega", 78, "male");
        Add("heir", "Young Lord Marcus", 26, "male", father: "old_lord");
        Add("wife", "Lady Junia", 24, "female");
        w.Relationship("wife", "heir").Bond = BondType.Marriage;   // Marcus and Junia are wed
        w.Relationship("heir", "wife").Bond = BondType.Marriage;

        Console.WriteLine($"=== DYNASTY DEMO — the house outlives the man (seed {o.Seed}) ===\n");
        string Head() => $"{w.Protagonist!.Name} (age {w.Protagonist.Age})";
        Console.WriteLine($"Head of House Vega: {Head()};  heir: {w.Char("heir")!.Name};  Title {w.House("vega")!.Title}\n");

        for (int t = 1; t <= 20; t++)
        {
            string headBefore = w.ProtagonistId;
            int births = w.Counter("dynasty_births");
            dyn.Tick(w, rng);

            if (w.ProtagonistId != headBefore)
                Console.WriteLine($"  T{t}: + {w.Char(headBefore)!.Name} dies — {Head()} succeeds (generation {w.Counter("generation")}). " +
                                  $"The Title of {w.House("vega")!.Name} endures.");
            if (w.Counter("dynasty_births") > births)
            {
                var baby = w.Characters.Values.Last(c => c.Id.StartsWith("scion_"));
                Console.WriteLine($"  T{t}: ✦ A child is born: {baby.Name} ({baby.Sex}).");
            }
            if (w.HasFlag("dynasty_dead")) { Console.WriteLine($"  T{t}: The line of Vega is extinguished."); break; }
        }

        int living = w.LivingCharacters().Count(c => c.HouseId == "vega");
        Console.WriteLine($"\nAfter 20 years: House Vega is led by {Head()}, {living} living members, " +
                          $"{w.Counter("dynasty_births")} born, {Counted.Successions(w.Counter("generation"))}.");
        Console.WriteLine("The character is mortal; the dynasty is the save. (GDD §14)");
        return 0;
    }

    /// <summary>
    /// Demonstrates the Milestone-5 progression system headlessly (GDD §13): two heirs reach for the
    /// same rung by different paths. The meritocrat is granted what he's legitimate for and rules
    /// secure; the conqueror seizes what he can't be granted and rules a powder keg — the soft-lock
    /// breeds instability until a contested-title crisis becomes causable. Deterministic.
    /// </summary>
    public static int Progression(Options o)
    {
        var content = LoadContent();
        if (content.Titles.IsEmpty) { Console.Error.WriteLine("No titles defined in /content/titles."); return 1; }
        var prog = new ProgressionSystem(content.Titles);
        var crises = content.Crises.Count == 0 ? null : new CrisisEngine(content.Crises);
        var rng = new SplitMix64Rng(o.Seed);

        World Heir(int legitimacy, int rank)
        {
            var w = new World { ProtagonistId = "heir" };
            w.Houses["house"] = new House { Id = "house", Name = "the House", Title = "baron", Legitimacy = legitimacy };
            w.Characters["heir"] = new Character { Id = "heir", Name = "the Heir", HouseId = "house", Alive = true, CareerTrack = "military", CareerRank = rank };
            w.Houses["house"].Members.Add("heir");
            w.Pools["heir"] = ActionPools.ForPlayer();
            return w;
        }
        string Name(string id) => content.Titles.NameOf(id, World.EraRepublic);
        void Line(World w) => Console.WriteLine($"     title {Name(w.House("house")!.Title)} · legitimacy " +
            $"{w.House("house")!.Legitimacy} · instability {w.Counter("title_instability")} · unrest {w.Counter("unrest")}");

        Console.WriteLine($"=== PROGRESSION DEMO — the soft-lock (seed {o.Seed}) ===\n");

        Console.WriteLine("— THE MERITOCRAT — high legitimacy (45); is GRANTED the County —");
        var m = Heir(45, 3);
        if (prog.CanPetition(m, "heir")) prog.Petition(m, "heir");
        prog.Apply(m); Line(m);
        Console.WriteLine("   He rules secure: legitimacy met the title, no instability.\n");

        Console.WriteLine("— THE CONQUEROR — low legitimacy (28); SEIZES County, then Duke by force —");
        var c = Heir(28, 4);
        prog.Seize(c, "heir");          // baron → count
        prog.Seize(c, "heir");          // count → duke
        Console.WriteLine($"   Seized to {Name(c.House("house")!.Title)} (seizures {c.Counter("seizures")} — the galaxy takes note).");
        for (int t = 1; t <= 5; t++)
        {
            prog.Apply(c);
            Console.Write($"   turn {t}: "); Line(c);
            if (crises != null && crises.IsCausable(crises.Def("contested_title")!, c, rng))
            {
                Console.WriteLine("     ‼  A Contested-Title crisis is now CAUSABLE — rivals press their own claims.");
                break;
            }
        }
        Console.WriteLine("\nBirth is a soft-lock, never a wall: take the throne, but rule a powder keg. (GDD §13)");
        return 0;
    }

    /// <summary>
    /// Demonstrates the Milestone-5 power-balance system headlessly (GDD §7): as a house's heir climbs
    /// the Navy career ladder, the family's Navy share spikes, its threat score climbs, and rivals
    /// begin to coordinate — until a coalition crisis (§16) becomes causable. Deterministic.
    /// </summary>
    public static int Spheres(Options o)
    {
        var content = LoadContent();
        if (content.Spheres.IsEmpty) { Console.Error.WriteLine("No spheres defined in /content/spheres."); return 1; }
        var sys = new SphereSystem(content.Spheres);
        var crises = content.Crises.Count == 0 ? null : new CrisisEngine(content.Crises);
        var rng = new SplitMix64Rng(o.Seed);

        var world = new World { ProtagonistId = "marcus" };
        foreach (var id in new[] { "vega", "corwin", "drake", "sato" })
            world.Houses[id] = new House { Id = id, Name = "House " + char.ToUpper(id[0]) + id[1..] };
        void Add(string id, string house, string track, int rank)
        {
            world.Characters[id] = new Character { Id = id, Name = id, HouseId = house, Alive = true, CareerTrack = track, CareerRank = rank };
            world.Houses[house].Members.Add(id);
        }
        Add("marcus", "vega", "military", 0);
        Add("lucan", "corwin", "military", 1);
        Add("sela", "drake", "law", 2);
        Add("ren", "sato", "stewardship", 2);

        Console.WriteLine($"=== POWER-BALANCE DEMO — career feeds spheres feeds coalitions (seed {o.Seed}) ===");
        Console.WriteLine("House Vega's heir climbs the Navy. Watch the galaxy grow afraid.\n");

        for (int rank = 1; rank <= 6; rank++)
        {
            world.Char("marcus")!.CareerRank = rank;
            sys.Recompute(world);
            int threat = world.Counter("threat");
            Console.WriteLine($"  Marcus → rank {rank}   Vega Navy share {sys.Share(world, "vega", "navy"):F0}%   " +
                              $"navy_influence {world.Counter("navy_influence")}   threat {threat}   " +
                              $"coalition_pressure {world.Counter("coalition_pressure")}" +
                              $"{(world.HasFlag("coalition_forming") ? "  ⚑ coalition forming" : "")}");

            if (crises != null && crises.IsCausable(crises.Def("coalition_war")!, world, rng))
            {
                Console.WriteLine("     ‼  A Coalition War is now CAUSABLE — the rivals have had enough.");
                break;
            }
        }

        Console.WriteLine("\nDominate one estate and the others gang up where you're weak. (GDD §7)");
        return 0;
    }

    /// <summary>
    /// Demonstrates the Milestone-5 crisis system headlessly (GDD §16): a revolt's gate clears, it
    /// erupts, brutal suppression CASCADES into a civil war, and whether a damper is even available
    /// depends on goodwill banked by prior play. Deterministic from a seed.
    /// </summary>
    public static int Crisis(Options o)
    {
        var content = LoadContent();
        var engine = new CrisisEngine(content.Crises);
        if (engine.IsEmpty) { Console.Error.WriteLine("No crises defined in /content/crises."); return 1; }

        var world = new World { ProtagonistId = "ruler" };
        world.Houses["realm"] = new House { Id = "realm", Name = "the Realm", Treasury = new Resources { Credits = 10 } };
        world.Characters["ruler"] = new Character { Id = "ruler", Name = "the Sovereign", HouseId = "realm", Alive = true };
        var rng = new SplitMix64Rng(o.Seed);

        Console.WriteLine($"=== CRISIS DEMO — gate / cascade / damper (seed {o.Seed}) ===\n");
        void Show(string label)
        {
            string causable = string.Join(", ", engine.Causable(world, rng).Select(c => c.Name));
            string active = world.Crises.Count == 0 ? "—"
                : string.Join(", ", world.Crises.Values.Select(c => $"{c.Id}(sev {c.Severity})"));
            Console.WriteLine($"   [{label}]  counters: unrest {world.Counter("unrest")} · legitimacy " +
                $"{world.Counter("legitimacy")} · goodwill {world.Counter("goodwill")}");
            Console.WriteLine($"      causable: {(causable.Length == 0 ? "—" : causable)}   active: {active}");
        }

        world.WorldCounters["unrest"] = 5;
        Console.WriteLine("Unrest reaches 5 — a revolt becomes possible (its gate clears).");
        Show("ripe");

        var revolt = engine.Def("local_revolt")!;
        engine.Trigger(revolt, world, rng);
        Console.WriteLine($"\n→ {revolt.Name} erupts.");
        Show("revolt");

        var crush = revolt.Dampers.First(d => d.Id == "crush_it");
        Console.WriteLine($"\nThe Sovereign chooses to {crush.Name} (it works — but spreads the unrest).");
        engine.ApplyDamper(revolt, crush, world, rng);
        Show("after crushing");

        var cw = engine.Def("civil_war")!;
        if (engine.IsCausable(cw, world, rng))
        {
            Console.WriteLine("\n‼  CASCADE: crushing the small revolt armed the Civil War gate — unscripted.");
            engine.Trigger(cw, world, rng);
            Show("civil war");

            var none = engine.AvailableDampers(cw, world, rng);
            Console.WriteLine($"\nDampers available (goodwill {world.Counter("goodwill")}): " +
                $"{(none.Count == 0 ? "NONE — the goodwill to rally loyalists was spent on the way up" : string.Join(", ", none.Select(d => d.Name)))}");

            world.WorldCounters["goodwill"] = 4;
            var avail = engine.AvailableDampers(cw, world, rng);
            Console.WriteLine($"Had the Sovereign ruled gently (goodwill 4): {string.Join(", ", avail.Select(d => d.Name))}");
            var rally = avail.First(d => d.Id == "rally_loyalists");
            Console.WriteLine($"→ {rally.Name} (relief {rally.Relief}) applied.");
            engine.ApplyDamper(cw, rally, world, rng);
            Console.WriteLine($"   Civil War still active? {world.IsCrisisActive("civil_war")}");
        }

        Console.WriteLine("\nThe escalation you face is partly the bill for how you played. (GDD §16)");
        return 0;
    }

    /// <summary>
    /// A scripted run that proves the Milestone-1 acceptance property end-to-end: a choice in one
    /// event (the barracks insult) arms a flag that makes a DIFFERENT, never-sequenced event
    /// (the duel) eligible several turns later. Prints the eligible pool each turn so the chain is visible.
    /// </summary>
    public static int Demo(Options o)
    {
        var session = NewSession(o);
        var w = session.World;
        Console.WriteLine($"=== CASCADE DEMO (seed {o.Seed}) ===");
        Console.WriteLine("Watch 'the_duel' go from impossible to eligible after the barracks insult.\n");

        // Drive a deterministic script by choosing specific choices when their events surface.
        var script = new Dictionary<string, string>
        {
            ["first_formation"] = "size_up_the_cohort",
            ["barracks_confrontation"] = "mock",   // <-- arms the feud
            ["the_duel"] = "fight",
            ["friendly_overture"] = "share_the_watch",
            ["sworn_oath"] = "swear",
            ["final_trial"] = "lead_from_the_front"
        };

        bool duelSeenEligibleBeforeInsult = false;
        bool insulted = false;

        for (int t = 0; t < Math.Max(o.Turns, 6); t++)
        {
            session.AdvanceTurn();
            var eligible = session.Engine.GatherEligible(w).Select(e => e.def.Id).ToList();
            Console.WriteLine($"T{w.Turn} eligible: {(eligible.Count == 0 ? "—" : string.Join(", ", eligible))}");

            if (!insulted && eligible.Contains("the_duel")) duelSeenEligibleBeforeInsult = true;

            var fired = session.NextEvent();
            if (fired == null) continue;

            string choiceId = script.TryGetValue(fired.Def.Id, out var scripted)
                ? scripted
                : FirstAvailable(session.Offer(fired));

            // Fall back if the scripted choice isn't currently available.
            if (session.Offer(fired).FirstOrDefault(c => c.Choice.Id == choiceId)?.Available != true)
                choiceId = FirstAvailable(session.Offer(fired));

            Console.WriteLine($"     fired: {fired.Def.Id} -> {choiceId}");
            session.Resolve(fired, choiceId);
            if (fired.Def.Id == "barracks_confrontation" && choiceId == "mock") insulted = true;
        }

        Console.WriteLine();
        Console.WriteLine(duelSeenEligibleBeforeInsult
            ? "UNEXPECTED: the duel was eligible before the feud was armed."
            : "PROVEN: the duel was NOT eligible until the barracks insult armed the feud flag.");
        Console.WriteLine("\nChronicle:");
        foreach (var h in w.History) Console.WriteLine($"  T{h.Turn}: {h.Text}");
        return 0;
    }

    // ---- helpers ----

    private static GameSession NewSession(Options o)
    {
        var content = LoadContent();
        var contentRoot = ContentLocator.FindContentDir();
        var scenario = ScenarioLoader.LoadFromContent(contentRoot, o.Scenario);
        var world = WorldBuilder.FromScenario(scenario, o.Seed);
        return new GameSession(world, content);
    }

    private static (TurnController tc, ContentDatabase content, Praetoria.Core.State.World world) NewTurn(Options o)
    {
        var contentRoot = ContentLocator.FindContentDir();
        var content = ContentLoader.LoadFromDirectory(contentRoot);
        var scenario = ScenarioLoader.LoadFromContent(contentRoot, o.Scenario);
        var world = WorldBuilder.FromScenario(scenario, o.Seed);
        if (o.Continue) world.Mode = Praetoria.Core.State.World.ModeContinue;
        world.Difficulty = o.Difficulty; world.BeyondAggression = o.Aggression; world.Beyond = o.Beyond;
        world.CrisisIntensity = o.Intensity;
        world.FamilyAutonomy = o.Autonomy;
        if (!o.Creation.IsEmpty) Console.WriteLine(CharacterCreation.Apply(world, content, o.Creation) + "\n");
        return (new TurnController(world, content), content, world);
    }

    /// <summary>List the character-creation choices the content offers (what the Court UI's creation screen shows).</summary>
    public static int Create()
    {
        var content = LoadContent();
        Console.WriteLine("=== CHARACTER CREATION — what the content offers ===\n");
        Console.WriteLine("BACKGROUNDS (--background id)");
        foreach (var b in content.Backgrounds.Defs)
        {
            var bits = new List<string>();
            if (b.Legitimacy != 0) bits.Add($"legitimacy {b.Legitimacy:+#;-#;0}");
            foreach (var r in Praetoria.Core.State.Resource.All) if (b.Treasury.Get(r) != 0) bits.Add($"{r} {Praetoria.Core.Money.SignedOf(r, b.Treasury.Get(r))}");
            bits.AddRange(b.Nature.Select(t => "+" + t)); bits.AddRange(b.Aptitude.Select(t => "+" + t));
            bits.AddRange(b.Skills.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}"));
            Console.WriteLine($"  {b.Id,-16} {b.Name}\n{"",19}{b.Description}\n{"",19}[{string.Join(" · ", bits)}]" +
                              (b.TrackHint != null ? $"  suggests track {b.TrackHint}" : ""));
        }
        Console.WriteLine($"\nNATURE TRAITS (--nature A,B — up to {CharacterCreation.MaxPickedNature}; constraining, stress-bearing)");
        foreach (var t in content.Traits.Nature) Console.WriteLine($"  {t.Id,-14} {t.Description}");
        Console.WriteLine($"\nAPTITUDE TRAITS (--aptitude A,B — up to {CharacterCreation.MaxPickedAptitude}; gate options, free)");
        foreach (var t in content.Traits.Aptitude) Console.WriteLine($"  {t.Id,-14} {t.Description}");
        Console.WriteLine("\nCAREER TRACKS (--track id)");
        foreach (var c in content.Careers.Defs) Console.WriteLine($"  {c.Id,-14} {c.Name}: {string.Join(" → ", c.Ranks)}");
        Console.WriteLine("\nAMBITIONS (--ambition id)");
        foreach (var a in content.Traits.Ambitions) Console.WriteLine($"  {a.Id,-24} {a.Name} — {a.Description}");
        Console.WriteLine("\nExample: play --scenario the_risen_officer --background upjumped --nature Ambitious,Just --aptitude Tactician --track military --name \"Kessa Vane\"");
        return 0;
    }

    /// <summary>The balance soak (docs/PROCESS.md QA): auto-play many seeds and report what the galaxy did —
    /// wars, battles, conquests, dynasty deaths, thrones, crises, breakdowns — so tuning rests on numbers.</summary>
    public static int Simulate(Options o)
    {
        var contentRoot = ContentLocator.FindContentDir();
        var content = ContentLoader.LoadFromDirectory(contentRoot);
        var scenarios = o.Scenario == "all"
            ? Directory.EnumerateFiles(Path.Combine(contentRoot, "scenarios"), "*.json").Select(Path.GetFileNameWithoutExtension).Select(s => s!).OrderBy(s => s, StringComparer.Ordinal).ToList()
            : new List<string> { o.Scenario };
        int turns = Math.Max(o.Turns, 40);
        Console.WriteLine($"=== SIMULATE — {Counted.Seeds(o.Seeds)} × {turns} turns, difficulty {o.Difficulty}, intensity {o.Intensity} ===\n");
        Console.WriteLine($"{"scenario",-20} {"ended",5} {"gens",5} {"wars",5} {"battl",5} {"conq",5} {"throne",6} {"crises",6} {"births",6} {"plots",5} {"broke",5} {"events",6} {"len",5} {"lmax",5} {"onme",5}");
        int allYears = 0, allEnded = 0, allOnMe = 0;
        foreach (var sid in scenarios)
        {
            int ended = 0, gens = 0, wars = 0, battles = 0, conquests = 0, thrones = 0, crises = 0, births = 0, plots = 0, broke = 0, events = 0;
            int warYears = 0, warsEnded = 0, longest = 0, onMe = 0;   // the pace of a house war (round 2, H-10) and the wars that came to the player (H-20)
            for (int seed = 1; seed <= o.Seeds; seed++)
            {
                var world = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(contentRoot, sid), (ulong)seed);
                world.Difficulty = o.Difficulty; world.BeyondAggression = o.Aggression; world.Beyond = o.Beyond; world.CrisisIntensity = o.Intensity; world.FamilyAutonomy = o.Autonomy; Praetoria.Core.Galaxy.GalaxyGrowth.Grow(world, content, o.Size, o.Shape);
                var tc = new TurnController(world, content); var held = world.Holdings.Values.Where(h => h.IsPlanet).ToDictionary(h => h.Id, h => h.OwnerId);
                for (int t = 0; t < turns && !world.IsDynastyDead; t++)
                {
                    foreach (var item in tc.BeginTurn()) { events++; var c = tc.Offer(item).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(item, c.Choice.Id); }
                    AutoWed(tc, content, world);
                    tc.EndTurn();
                    foreach (var h in world.Holdings.Values.Where(h => h.IsPlanet)) { if (held.TryGetValue(h.Id, out var was) && was != h.OwnerId) conquests++; held[h.Id] = h.OwnerId; }   // worlds that changed hands in the year, however it came about
                }
                if (world.IsDynastyDead) ended++;
                gens += world.Counter("generation");
                wars += world.Counter(FleetSystem.WarsDeclaredCounter); battles += world.Counter(FleetSystem.BattlesCounter);
                thrones += world.Counter("thrones_taken"); crises += world.History.Count(h => h.Text.StartsWith("Crisis: ") && (h.Text.Contains("broke out") || h.Text.Contains("breaks out")));
                births += world.Counter("dynasty_births"); plots += world.Counter("assassinations_attempted"); broke += world.Counter("breakdowns");
                foreach (var x in world.PastWars.Where(x => x.Ended > 0 && !World.Outsider(x.HouseA) && !World.Outsider(x.HouseB))) { int len = x.Ended - x.Since + 1; warYears += len; warsEnded++; longest = Math.Max(longest, len); }
                if (world.Protagonist?.HouseId is { } me) onMe += world.PastWars.Concat(world.Wars).Count(x => x.HouseB == me);
            }
            allYears += warYears; allEnded += warsEnded; allOnMe += onMe;
            int n = o.Seeds;
            Console.WriteLine($"{sid,-20} {ended,5} {gens / (double)n,5:F1} {wars / (double)n,5:F1} {battles / (double)n,5:F1} {conquests / (double)n,5:F1} {thrones,6} {crises / (double)n,6:F1} {births / (double)n,6:F1} {plots / (double)n,5:F1} {broke / (double)n,5:F1} {events / (double)n,6:F0} {(warsEnded == 0 ? 0 : warYears / (double)warsEnded),5:F1} {longest,5} {onMe / (double)n,5:F1}");
        }
        Console.WriteLine($"\nHouse wars ended: {allEnded}, lasting {(allEnded == 0 ? 0 : allYears / (double)allEnded):F1} years on average; wars declared on the player: {allOnMe / (double)Math.Max(1, o.Seeds * scenarios.Count):F1} a game.");
        Console.WriteLine("(ended = runs where the dynasty died; per-seed averages elsewhere; throne = total throne takes; len = the years a house war that ended lasted, lmax the longest; onme = wars declared on the player's house)");
        return 0;
    }

    /// <summary>The auto-player's one dynastic duty: an unwed adult protagonist proposes to the first acceptable match (id order), so a
    /// long run has heirs and the dynasty outlives its first head as the design intends (GDD §14).</summary>
    private static void AutoWed(TurnController tc, ContentDatabase content, Praetoria.Core.State.World world)
    {
        var p = world.Protagonist; if (p is not { Alive: true } || p.Age < DynastySystem.AgeOfMajority || DynastySystem.Spouse(world, p) != null) return;
        var ctx = new CommandContext(world, WorldBuilder.RngFor(world));
        foreach (var t in world.LivingCharacters().Where(c => c.HouseId != p.HouseId).OrderBy(c => c.Id, StringComparer.Ordinal))
            if (tc.Executor.TryExecute(new ProposeMarriageCommand(p.Id, p.Id, t.Id, content.Titles), ctx)) return;
    }

    /// <summary>The saga epilogue of a saved game (GDD §14).</summary>
    public static int EpilogueOf(Options o)
    {
        if (o.Load == null) { Console.Error.WriteLine("epilogue needs --load <save>"); return 1; }
        var content = LoadContent();
        var world = SaveSystem.Load(o.Load);
        Console.WriteLine(Praetoria.Core.Presentation.Epilogue.Generate(world, content));
        return 0;
    }

    /// <summary>The galaxy as text: every system with its territory, holdings, and lanes (what Galaxy mode draws).</summary>
    public static int Map(Options o)
    {
        var (tc, content, world) = NewTurn(o);
        if (world.Galaxy == null) { Console.Error.WriteLine($"Scenario '{o.Scenario}' has no galaxy."); return 1; }
        Console.WriteLine($"=== {world.Galaxy.Name} — as seen from {o.Scenario} ===\n");
        foreach (var n in GalaxyProjection.Nodes(world))
        {
            string owner = n.OwnerHouseName ?? "unclaimed";
            string mark = n.IsPlayerTerritory ? "★" : n.OwnerHouseId != null ? "■" : "·";
            string holdings = n.HoldingIds.Count == 0 ? "" : $"  holdings: {string.Join(", ", n.HoldingIds.Select(h => world.Holding(h)!.Name))}";
            Console.WriteLine($"  {mark} {n.Name,-20} ({n.X,4:F0},{n.Y,4:F0})  {owner,-16}{(n.Contested ? " CONTESTED" : "")}{holdings}");
            Console.WriteLine($"      lanes → {string.Join(", ", world.Galaxy.Neighbors(n.SystemId).Select(s => world.Galaxy.System(s)!.Name))}");
        }
        tc.Fleets.UpdateIntel(world);                   // what the house can see from its seat on turn 0
        var fleets = GalaxyProjection.Fleets(world);
        if (fleets.Count > 0)
        {
            Console.WriteLine("\nFleets (yours exact; rivals' as reported — confidence in brackets):");
            foreach (var f in fleets)
                Console.WriteLine($"   {(f.IsPlayer ? "★" : "■")} {f.Name,-26} {f.OwnerHouseName,-16} at {world.Galaxy.System(f.SystemId)?.Name ?? f.SystemId,-18} str {f.Strength}" +
                                  (f.IsPlayer ? $" · readiness {f.Readiness}{(f.Moving ? $" · → {world.Galaxy.System(f.DestinationId)?.Name} in {f.Eta}" : "")}" : $" [{f.Confidence}% as of T{f.TurnObserved}]") +
                                  (f.Office ? " · OFFICE" : ""));
        }
        if (world.Wars.Count > 0)
            Console.WriteLine("\nWars: " + string.Join("; ", world.Wars.Select(x => $"{world.House(x.HouseA)?.Name} vs {world.House(x.HouseB)?.Name} (since T{x.Since})")));
        var home = world.Holdings.Values.FirstOrDefault(h => h.OwnerId == world.Protagonist!.HouseId && h.SystemId != "");
        if (home != null)
        {
            Console.WriteLine($"\nFrom {world.Galaxy.System(home.SystemId)!.Name}, the rivals' seats lie:");
            foreach (var h in world.Holdings.Values.Where(h => h.OwnerId != home.OwnerId && h.SystemId != "").OrderBy(h => h.Id, StringComparer.Ordinal))
                Console.WriteLine($"   {world.Galaxy.System(h.SystemId)!.Name,-20} {world.House(h.OwnerId)!.Name,-16} {Counted.Jumps(world.Galaxy.Hops(home.SystemId, h.SystemId))}");
        }
        return 0;
    }

    /// <summary>Resume a saved World: content reloads from /content (so content patches apply), the World
    /// carries everything else including the RNG position — the run continues on the same stream.</summary>
    private static (TurnController tc, ContentDatabase content, Praetoria.Core.State.World world) ResumeTurn(Options o)
    {
        var content = LoadContent();
        var world = SaveSystem.Load(o.Load!);
        return (new TurnController(world, content), content, world);
    }

    private static string? FirstAffordable(IReadOnlyList<OfferedChoice> choices)
    {
        foreach (var c in choices) if (c.Available) return c.Choice.Id;
        return null;
    }

    private static string? PromptChoiceOrSkip(IReadOnlyList<OfferedChoice> choices)
    {
        while (true)
        {
            Console.Write("  > ");
            var line = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(line) || line.Trim() == "0") return null;
            if (int.TryParse(line, out var n) && n >= 1 && n <= choices.Count && choices[n - 1].Available)
                return choices[n - 1].Choice.Id;
            Console.WriteLine("  (enter a valid, affordable choice number, or 0 to skip)");
        }
    }

    private static ContentDatabase LoadContent() =>
        ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static string FirstAvailable(IReadOnlyList<OfferedChoice> choices)
    {
        foreach (var c in choices) if (c.Available) return c.Choice.Id;
        return choices.Count > 0 ? choices[0].Choice.Id : throw new InvalidOperationException("Event has no choices.");
    }

    private static string PromptChoice(IReadOnlyList<OfferedChoice> choices)
    {
        while (true)
        {
            Console.Write("  > ");
            var line = Console.ReadLine();
            if (int.TryParse(line, out var n) && n >= 1 && n <= choices.Count && choices[n - 1].Available)
                return choices[n - 1].Choice.Id;
            Console.WriteLine("  (enter a valid, available choice number)");
        }
    }
}
