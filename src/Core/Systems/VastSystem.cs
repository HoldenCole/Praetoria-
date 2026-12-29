using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A great work that divides people (docs/VAST_WORK.md). Once in a saga the house at the head of the Reach begins something that cannot be finished in its time: twenty years, in five stages, and it goes from hand
/// to hand as the Reach does. At every stage there is somebody who wants it stopped, and they are not a fool. What the Reach thinks of it carries it, or halts it; halted too long, it is a ruin that can be seen from
/// four worlds. A house may pay for it, speak against it, have it looked into, take it over, or let it go by. RNG-free.
/// </summary>
public static class VastSystem
{
    public sealed record Plan(string Id, string Name, string Picture, string Says, string Does, string[] Stages, Resources Yield);
    public static readonly Plan[] Plans =
    {
        new("harbour", "The Long Harbour", "long_cylinder", "a harbour as long as a small moon is wide, with a berth in it for every ship that the Reach has", "every ship of the Reach may lie up in it", new[] { "the clearing of the ground", "the spine", "the ribs", "the great doors", "the water and the lamps" }, new Resources { Credits = 10, Materials = 3 }),
        new("lantern", "The Second Sun", "sun_foundry", "a dead giant, set alight, to warm four worlds that have never had a summer", "four cold worlds have a summer", new[] { "the clearing of the ground", "the cage", "the wells", "the match", "the first morning" }, new Resources { Credits = 7, Helium3 = 4 }),
        new("stair", "The Bridge of Hours", "gate_anchor", "a road of gates, each in sight of the next, that would bring the edge of the Reach within a week of the capital", "the edge is a week from the capital", new[] { "the clearing of the ground", "the near gate", "the far gate", "the joining of the two", "the first crossing" }, new Resources { Credits = 9, Influence = 1 }),
    };
    public const string MasterChar = "stir_vast_master", AgainstChar = "stir_vast_against";
    public static readonly string[] Acts = { "pay", "against", "inquiry", "take", "leave" }, Facts = { "vast_name", "vast_says", "vast_at", "vast_house", "vast_stage", "vast_years", "vast_feeling" };
    /// <summary>The year it may first be begun, and up to seven after; the years of work in a stage; what a gift buys; below what it halts, above what it goes on; how long halted before it is a ruin; what taking it over costs; what it costs its house a year.</summary>
    public const int First = 7, PerStage = 4, PayCost = 10, PayWarms = 12, HaltsAt = -40, GoesOnAt = -20, RuinAfter = 6, TakeCost = 15, Keep = 4, HandYears = 9;

    public static Plan? PlanOf(World w) => w.Vast is { } v ? Plans.FirstOrDefault(p => p.Id == v.Id) : null;
    public static int YearsLeft(VastWork v) => (5 - v.Stage) * PerStage + PerStage - v.Done;
    public static string StageSays(World w) => w.Vast is { } v && PlanOf(w) is { } p ? p.Stages[Math.Clamp(v.Stage, 1, 5) - 1] : "";
    public static string FeelingSays(int f) => f switch { <= HaltsAt => "most of the Reach wants it stopped", < -10 => "more people are against it than for it", < 15 => "people are divided about it", < 45 => "more people are for it than against it", _ => "most of the Reach wants to see it finished" };
    /// <summary>Whether the star it stands at is still held by somebody of the Reach: nobody builds in another's sky.</summary>
    public static bool Held(World w) => w.Vast is { } v && w.PlanetHolder(v.SystemId) is { } id && w.OfTheReach(id) && PolitySystem.InReach(w, id);
    private static bool Mine(World w) => w.Vast is { } v && v.HouseId == w.Protagonist?.HouseId;

    public static void Tick(World w)
    {
        if (w.Galaxy is not { } g || Deeds.Mine(w) is not { } mine) return;
        if (w.Vast == null) { if (w.Turn >= First + (int)(Deeds.Hash(Deeds.Salt(w) + "vast year") % 8)) Open(w, g); return; }
        var v = w.Vast; var plan = PlanOf(w)!; if (v.State is "done" or "ruin") return;
        if (w.Char(v.MasterId) is not { Alive: true }) v.MasterId = Person(w, MasterChar, "vast_master_", "stewardship", "engineering", "Patient").Id;
        if (w.Char(v.AgainstId) is not { Alive: true }) v.AgainstId = Person(w, AgainstChar, "vast_against_", "law", "oratory", "Just").Id;
        // the Reach changes hands, and so does the work
        bool gone = w.House(v.HouseId) is not { } holder || Economy.HeadOf(w, holder) is not { Alive: true } || !PolitySystem.InReach(w, holder.Id);
        if ((gone || w.Turn - v.Taken >= HandYears) && Deeds.Chair(w) is { } chair && chair.Id != v.HouseId && (gone || v.HouseId != mine.Id)) { Hand(w, v, chair); Deeds.Mark(w, "stirs_vast_hands"); }
        bool held = Held(w); if (v.State == "building" && !held)
        {
            v.State = "halted"; v.Halted = w.Turn; v.Log.Add($"Year {w.Turn}: the star was lost, and the work with it."); Deeds.LowerAll(w, "stirs_vast"); string at = g.System(v.SystemId)?.Name ?? ""; w.Log($"{at} was no longer the Reach's, and the crews on {Counted.Mid(plan.Name)} came away in what they had on."); w.Tell("warn", $"The work on {Counted.Mid(plan.Name)} has stopped: {at} is not the Reach's now", "galaxy:" + v.SystemId); return;
        }
        if (v.State == "building")
        {
            if (Mine(w)) v.Given += Keep;
            v.Done++; v.Feeling += (v.Feeling > 5 ? -3 : v.Feeling < -5 ? 1 : 0) + (int)(Deeds.Roll(w, "talk") % 9) - 4;   // people change their minds about it, a little, every year
            if (v.Feeling <= HaltsAt) { v.State = "halted"; v.Halted = w.Turn; v.Log.Add($"Year {w.Turn}: the work stopped at {StageSays(w)}."); w.Log($"The work on {Counted.Mid(plan.Name)} was stopped, by a vote, a strike and a locked gate, in that order. The cranes were left standing."); w.Tell("warn", $"The work on {Counted.Mid(plan.Name)} has stopped", "galaxy:" + v.SystemId); Deeds.LowerAll(w, "stirs_vast"); Deeds.Mark(w, "stirs_vast_halted"); return; }
            if (v.Done < PerStage) return; v.Done = 0;
            if (v.Stage == 5) { Finish(w, v, plan); return; }
            v.Stage++; v.Feeling -= v.Stage is 3 or 4 ? 14 : 8; v.Log.Add($"Year {w.Turn}: they began on {StageSays(w)}."); w.Log($"At {g.System(v.SystemId)?.Name} they began on {StageSays(w)} of {Counted.Mid(plan.Name)}, and {w.Char(v.AgainstId)!.Name} said that it must stop."); Deeds.LowerAll(w, "stirs_vast_stage"); Deeds.Mark(w, "stirs_vast_stage:" + v.Stage);
        }
        else
        {
            v.Feeling += 3;
            if (v.Feeling > GoesOnAt && held) { v.State = "building"; v.Log.Add($"Year {w.Turn}: the gate was unlocked."); w.Log($"The work on {Counted.Mid(plan.Name)} began again. It took them a month to find who had the key."); w.Tell("note", $"The work on {Counted.Mid(plan.Name)} goes on", "galaxy:" + v.SystemId); Deeds.LowerAll(w, "stirs_vast"); }
            else if (w.Turn - v.Halted >= RuinAfter) { v.State = "ruin"; v.Log.Add($"Year {w.Turn}: the last crane fell."); w.Log($"The last of the cranes at {g.System(v.SystemId)?.Name} fell down in the night. Nobody spoke again of finishing {Counted.Mid(plan.Name)}. On a clear evening one could see it from four worlds."); w.Tell("bad", $"{plan.Name} will not be finished", "galaxy:" + v.SystemId); Deeds.LowerAll(w, "stirs_vast"); Deeds.Mark(w, "stirs_vast_ruin"); if (Mine(w)) LegitimacyBook.Move(w, mine, -5, LegitimacyBook.Works, $"Left {Counted.Mid(plan.Name)} unfinished"); }
        }
    }
    private static Character Person(World w, string flag, string id, string track, string skill, string nature) { foreach (var x in w.Characters.Values) x.Flags.Remove(flag); int n = w.Counter(id) + 1; w.WorldCounters[id] = n; return Deeds.Make(w, id + n, flag, 46, track, 3, new() { [skill] = 7, ["administration"] = 4 }, new[] { nature, "Honest" }); }
    private static void Open(World w, Praetoria.Core.Galaxy.Galaxy g)
    {
        if (Deeds.Chair(w) is not { } chair) return; var plan = Plans[Deeds.Hash(Deeds.Salt(w) + "vast") % (uint)Plans.Length];
        // at a star of the Reach a little way out, with no great work of another kind at it
        var at = g.Systems.Keys.Where(s => s != g.Capital && w.PlanetHolder(s) is { } id && w.OfTheReach(id) && w.BodyWorks.All(b => b.SystemId != s)).Select(s => (s, n: g.Capital.Length > 0 ? g.Hops(s, g.Capital) : 2)).Where(x => x.n >= 1).OrderBy(x => Math.Abs(x.n - 3)).ThenBy(x => Deeds.Hash(Deeds.Salt(w) + x.s)).Select(x => x.s).FirstOrDefault(); if (at == null) return;
        var v = w.Vast = new VastWork { Id = plan.Id, SystemId = at, HouseId = chair.Id, Since = w.Turn, Taken = w.Turn, Hands = new() { chair.Id } }; v.MasterId = Person(w, MasterChar, "vast_master_", "stewardship", "engineering", "Patient").Id; v.AgainstId = Person(w, AgainstChar, "vast_against_", "law", "oratory", "Just").Id;
        v.Log.Add($"Year {w.Turn}: begun by {chair.Name}."); w.Log($"{chair.Name} announced {Counted.Mid(plan.Name)}, at {g.System(at)?.Name}: {plan.Says}. It would take twenty years. Everybody in the room worked out how old they would be."); w.Tell("note", $"{chair.Name} has begun {Counted.Mid(plan.Name)}", "galaxy:" + at); Deeds.Mark(w, "stirs_vast_stage:1");
    }
    private static void Hand(World w, VastWork v, House to) { v.HouseId = to.Id; v.Taken = w.Turn; if (!v.Hands.Contains(to.Id)) v.Hands.Add(to.Id); v.Log.Add($"Year {w.Turn}: it passed to {to.Name}."); w.Log($"{Counted.Cap(PlanOf(w)!.Name)} passed to {to.Name}, with the drawings, the debts and a box of keys."); Deeds.LowerAll(w, "stirs_vast_hands"); }
    private static void Finish(World w, VastWork v, Plan plan)
    {
        v.State = "done"; v.Log.Add($"Year {w.Turn}: finished."); var holder = w.House(v.HouseId); string at = w.Galaxy!.System(v.SystemId)?.Name ?? "";
        foreach (var r in w.Galaxy.ReachRegions) { var st = RegionSystem.StateOf(w, r.Id); st.Allegiance = Math.Min(100, st.Allegiance + 6); }
        if (holder != null) LegitimacyBook.Move(w, holder, 8, LegitimacyBook.Works, $"Finished {Counted.Mid(plan.Name)}"); if (!Mine(w) && v.Given >= 2 * PayCost) LegitimacyBook.Move(w, Deeds.Mine(w)!, 4, LegitimacyBook.Works, $"Paid towards {Counted.Mid(plan.Name)}");
        w.Log($"{plan.Name} at {at} was finished, {Counted.Of(w.Turn - v.Since, "year")} after it was begun{(v.Hands.Count > 1 ? $", by the {Counted.Nth(v.Hands.Count)} house to have it" : "")}. {Counted.Cap(plan.Does)}. {w.Char(v.AgainstId)?.Name} came to the opening, and stood at the back."); w.Tell("good", $"{plan.Name} is finished", "galaxy:" + v.SystemId); Deeds.LowerAll(w, "stirs_vast"); Deeds.Mark(w, "stirs_vast_done"); MapMarks.Add(w, MapMarks.Work, v.SystemId, 12, v.HouseId, "", $"{plan.Name} was finished");
    }
    public static IEnumerable<(string Source, Resources Delta)> Lines(World w, string houseId) 
    {
        if (w.Vast is not { } v || v.HouseId != houseId || PlanOf(w) is not { } p) yield break;
        if (v.State == "done" && Held(w)) yield return (p.Name, p.Yield.Clone()); else if (v.State == "building" && houseId == w.Protagonist?.HouseId) yield return ($"the year's work on {Counted.Mid(p.Name)}", new Resources { Credits = -Keep });
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Vast is not { } v || PlanOf(w) is not { } plan || Deeds.Mine(w) is not { } house || v.State is "done" or "ruin") return null; string name = Counted.Mid(plan.Name); var against = w.Char(v.AgainstId); string? twice = !Held(w) ? $"{w.Galaxy?.System(v.SystemId)?.Name} is not the Reach's now, and nobody can build there" : v.Acted == w.Turn && w.Turn > 0 ? "you have had your say about it this year" : null;
        void Done(int by) { v.Acted = w.Turn; v.Feeling = Math.Clamp(v.Feeling + by, -100, 100); Deeds.LowerAll(w, "stirs_vast"); }
        switch (act)
        {
            case "pay": return new Doing { Label = "Pay towards it", Icon = "coins-pile", Credits = PayCost, Words = $"the Reach warms to it by {PayWarms}{(v.State == "building" && v.Done < PerStage - 1 ? ", and a year is saved" : "")}", Chip = $"+{PayWarms} for it", Said = $"pay towards {name}", No = twice,
                    Act = () => { v.Given += PayCost; if (v.State == "building" && v.Done < PerStage - 1) v.Done++; Done(PayWarms); if (against != null) RegardBook.Move(w, against.Id, w.ProtagonistId, -10, RegardBook.Office); w.Log($"{house.Name} paid {Money.Credits(PayCost)} towards {name}."); } };
            case "against": return new Doing { Label = $"Stand with {Deeds.First(against)}", Icon = "public-speaker", Good = false, Influence = 1, Words = $"the Reach cools to it by 15; at {Counted.Signed(HaltsAt)} the work stops", Chip = "−15 against it", Said = $"speak against {name}", No = twice ?? (Mine(w) ? "it is yours: you would be speaking against yourself" : null),
                    Act = () => { Done(-15); if (against != null) RegardBook.Move(w, against.Id, w.ProtagonistId, 15, RegardBook.Office); if (w.House(v.HouseId) is { } h && Economy.HeadOf(w, h) is { } head) RegardBook.Move(w, head.Id, w.ProtagonistId, -10, RegardBook.Office); w.Log($"{house.Name} stood with {against?.Name}, and said that {name} should stop."); } };
            case "inquiry": return new Doing { Label = "Have it looked into", Icon = "spyglass", Influence = 2, Words = "a year is lost, and the Reach warms to it by 8, whatever is found", Chip = "A year lost", Said = $"have {name} looked into", No = twice ?? (v.State == "halted" ? "it has stopped, and there is nothing to look into but a gate" : w.Counter("vast_inquiry") is > 0 and var q && w.Turn - q < 6 ? "it was looked into very lately" : null),
                    Act = () => { w.WorldCounters["vast_inquiry"] = w.Turn; v.Done = Math.Max(0, v.Done - 1); Done(8); if (against != null) RegardBook.Move(w, against.Id, w.ProtagonistId, 8, RegardBook.Office); w.Log($"There was an inquiry into {name}, at the asking of {house.Name}. It ran to nine volumes, and both sides quoted from it."); } };
            case "take":
                if (Mine(w)) return null; bool chair = Deeds.InTheChair(w);
                return new Doing { Label = "Take it on yourself", Icon = "castle", Influence = 3, Credits = TakeCost, Words = $"it is your house's, with its cost of {Money.Credits(Keep)} a year, and what it brings when it is finished", Chip = "It is yours", Said = $"take on {name}",
                    No = !Held(w) ? twice : !chair && v.State != "halted" ? $"{w.House(v.HouseId)?.Name} has it, and will not give it up while the work goes on" : null, Act = () => { Hand(w, v, house); v.Given += TakeCost; Done(10); LegitimacyBook.Move(w, house, 2, LegitimacyBook.Works, $"Took on {name}"); } };
            case "leave": return new Doing { Label = "Let them argue", Icon = "hourglass", Good = false, Words = "nothing is said for your house", Chip = "Nothing said", Said = "let them argue", Act = () => Deeds.LowerAll(w, "stirs_vast") };
        }
        return null;
    }
    public static string? Fact(World w, string key) => w.Vast is not { } v || PlanOf(w) is not { } p ? "" : key switch
    {
        "vast_name" => Counted.Mid(p.Name), "vast_says" => p.Says, "vast_at" => w.Galaxy?.System(v.SystemId)?.Name, "vast_house" => w.House(v.HouseId)?.Name, "vast_stage" => StageSays(w), "vast_years" => v.State is "done" or "ruin" ? Counted.Word(Math.Max(2, w.Turn - v.Since)) + " years" : Counted.Of(Math.Max(1, YearsLeft(v)), "year"), "vast_feeling" => FeelingSays(v.Feeling), _ => ""
    };
}
