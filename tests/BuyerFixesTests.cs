using Praetoria.Core.Presentation;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the buyers of the price trend named as wrong (docs/PRICE.md, 2026-12-23).</summary>
public class BuyerFixesTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent;
        return Path.Combine(d!.FullName, "content");
    }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root());
    private static World Begin(string start) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), start), 1);

    [Theory] [InlineData("the_fallen_house", 1)] [InlineData("the_old_lion", 0)]
    public void The_unsigned_ledger_knows_the_house_it_ruined(string start, int version)
    {
        var w = Begin(start); var t = new TurnController(w, Content); t.BeginTurn(); t.EndTurn(); t.BeginTurn();
        Assert.Equal(version, w.Counter(EventEngine.VersionKey(FallenHouse.LedgerReport)));
        Assert.Equal(2, Content.Text(FallenHouse.LedgerReport)!.VersionCount);
    }

    [Fact]
    public void Nobody_has_held_a_rank_longer_than_their_years_allow()
    {
        foreach (var start in new[] { "the_old_lion", "the_fallen_house", "the_circling_heir", "the_new_man" })
        {
            var w = Begin(start); DynastySystem.MarkRanks(w);
            Assert.All(w.LivingCharacters().Where(c => c.CareerRank >= 2 && c.Age >= DynastySystem.SettledAge), c => Assert.True(DynastySystem.YearsInRank(w, c) * c.CareerRank <= c.Age - DynastySystem.AgeOfMajority, $"{c.Name}, {c.Age}"));
        }
    }

    [Fact]
    public void A_likely_card_that_is_no_habit_is_said_as_this_rounds()
    {
        var says = new FleetSystem.BattleRead("skirmish", 8, 0.9, new(), Likeliest: false).Says;
        Assert.DoesNotContain("no settled habit", says); Assert.Contains("this round (about 8 in 10)", says);
    }

    [Fact]
    public void The_heads_wife_is_not_told_to_go_courting()
    {
        var w = Begin("the_old_lion"); var t = new TurnController(w, Content); t.BeginTurn();
        var wife = DynastySystem.Spouse(w, w.Protagonist!)!; Assert.Equal("win_a_great_love", wife.Ambition);
        wife.Pursuit ??= new Pursuit { Goal = wife.Ambition, Since = w.Turn };
        var says = AmbitionSystem.HelpSays(w, wife); Assert.DoesNotContain("court whom", says); Assert.StartsWith("It is you", says);
    }

    [Fact]
    public void A_fleet_under_way_is_reckoned_as_it_will_arrive()
    {
        var w = Begin("the_old_lion"); var fs = new FleetSystem(Content.Fleets); string me = w.Protagonist!.HouseId;
        var f = w.Fleets.Values.First(x => x.OwnerId == me); f.Readiness = 90;
        var foe = w.Fleets.Values.Where(x => x.OwnerId != me && !World.Outsider(x.OwnerId) && !x.IsAway && x.SystemId != f.SystemId).OrderByDescending(x => w.Galaxy!.Hops(f.SystemId, x.SystemId)).First();
        w.Wars.Add(new War { HouseA = me, HouseB = foe.OwnerId, Since = w.Turn });
        int before = fs.OddsAt(w, me, new[] { f }, foe.SystemId, seeAll: true)!.Chance;
        f.DestinationId = foe.SystemId; f.Eta = 1;
        Assert.Equal(before, fs.OddsAt(w, me, new[] { f }, foe.SystemId, seeAll: true)!.Chance);
    }

    // The Fallen House's second act (content/events/fallen_truth.json): each road through it comes to its end, one step at a time.
    [Theory]
    [InlineData("bring_them_in", "tell_all_of_it", "", "what_the_clerk_says", "the_yard_downs_tools")]
    [InlineData("bring_them_in", "tell_half_of_it", "both_houses_pay", "the_other_letter", "the_yard_downs_tools")]
    [InlineData("tell_harrow_where", "burn_the_parcel", "", "what_harrow_bought", "the_box_under_the_bed")]
    [InlineData("let_them_be", "", "", "the_clerk_who_kept_the_book", "the_box_under_the_bed")]
    public void The_fall_is_told_to_its_end(string clerk, string letters, string answer, string first, string then)
    {
        var picks = new HashSet<string> { clerk, letters, answer }; var w = Begin("the_fallen_house"); var t = new TurnController(w, Content); var seen = new Dictionary<string, int>();
        for (int y = 0; y < 26 && !w.IsDynastyDead && !seen.ContainsKey("a_name_for_the_hull"); y++)
        {
            foreach (var i in t.BeginTurn())
            {
                seen.TryAdd(i.Fired.Def.Id, w.Turn);
                var open = t.Offer(i).Where(x => x.Available).ToList(); var c = open.FirstOrDefault(x => picks.Contains(x.Choice.Id)) ?? open.FirstOrDefault(); if (c != null) t.Resolve(i, c.Choice.Id);
            }
            t.EndTurn();
        }
        string all = string.Join(", ", seen.Where(k => Second.Contains(k.Key)).Select(k => $"{k.Key} {k.Value}"));
        Assert.True(seen.ContainsKey("two_hundred_names") && seen.ContainsKey(first) && seen.ContainsKey(then) && seen.ContainsKey("a_name_for_the_hull"), all);
        Assert.True(seen["two_hundred_names"] < seen[first] && seen[first] < seen[then] && seen[then] < seen["a_name_for_the_hull"], all);
    }
    private static readonly HashSet<string> Second = new() { "two_hundred_names", "the_clerk_who_kept_the_book", "what_the_clerk_says", "the_other_letter", "what_harrow_bought", "the_box_under_the_bed", "the_yard_downs_tools", "a_name_for_the_hull" };

    // Two fleets at war in one system fight as the year turns (the war buyer: "my 7 hulls sat beside Aurelian's 4 at war for two years").
    [Theory] [InlineData("the_old_lion")] [InlineData("the_circling_heir")] [InlineData("the_fallen_house")]
    public void Fleets_at_war_never_lie_side_by_side_unfought(string start)
    {
        var w = Begin(start); var t = new TurnController(w, Content); t.Fleets.HandBattles = true; string me = w.Protagonist!.HouseId; int fought = 0; var idle = new List<string>();
        for (int y = 0; y < 12 && !w.IsDynastyDead && w.Protagonist!.HouseId == me; y++)
        {
            foreach (var i in t.BeginTurn()) { var c = t.Offer(i).FirstOrDefault(x => x.Available); if (c != null) t.Resolve(i, c.Choice.Id); }
            var house = w.House(me)!; house.Treasury.Credits = Math.Max(house.Treasury.Credits, 60); house.Treasury.Helium3 = Math.Max(house.Treasury.Helium3, 30);
            foreach (var g in w.Fleets.Values.Where(f => !f.Moving && !f.IsAway).GroupBy(f => f.SystemId))
                foreach (var a in g) foreach (var b in g)
                    if (string.CompareOrdinal(a.OwnerId, b.OwnerId) < 0 && w.AtWar(a.OwnerId, b.OwnerId) && FleetSystem.BattleAt(w, g.Key) == null && FleetSystem.StrengthAt(w, a.OwnerId, g.Key) > 0 && FleetSystem.StrengthAt(w, b.OwnerId, g.Key) > 0 && (a.OwnerId == me || b.OwnerId == me))
                        idle.Add($"year {w.Turn}: {a.Name} ({a.OwnerId}, {a.Strength}, {a.Orders}) by {b.Name} ({b.OwnerId}, {b.Strength}, {b.Orders}) at {g.Key}; last: {(w.Battles.LastOrDefault(x => x.SystemId == g.Key) is { } l ? $"turn {l.Turn}, won by {l.WinnerId}, withdrew '{l.Withdrew}', sheltered '{l.Sheltered}', back to '{l.FellBackPlace}'" : "none")}");
            foreach (var b in w.Joined.Where(b => b.HandOf == me).ToList()) { fought++; if (y % 3 != 2) while (w.Joined.Contains(b) && t.Fleets.PlayRound(w, b, me, y % 2 == 0 ? BattleTactics.Withdraw : BattleTactics.Line) != null) { } }
            var foe = w.Fleets.Values.Where(f => f.OwnerId != me && !World.Outsider(f.OwnerId) && !f.Moving && !f.IsAway && f.SystemId.Length > 0).OrderByDescending(f => w.AtWar(me, f.OwnerId)).ThenBy(f => f.Strength).FirstOrDefault(); if (foe == null) continue;
            if (!w.AtWar(me, foe.OwnerId)) w.Wars.Add(new War { HouseA = me, HouseB = foe.OwnerId, Since = w.Turn });
            if (!w.Fleets.Values.Any(f => f.OwnerId == me)) { var h = w.HoldingsOf(me).FirstOrDefault(x => x.IsPlanet); if (h != null) w.Fleets["again" + y] = new Fleet { Id = "again" + y, Name = "Again", OwnerId = me, Strength = 4, SystemId = h.SystemId }; }
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == me && !f.Moving).ToList()) { f.Strength = Math.Max(f.Strength, 3); t.Executor.TryExecute(new Praetoria.Core.Commands.MoveFleetCommand(w.ProtagonistId!, f.Id, foe.SystemId, Content.Fleets), new Praetoria.Core.Commands.CommandContext(w, WorldBuilder.RngFor(w))); }
            t.EndTurn();
        }
        Assert.True(idle.Count == 0, string.Join("\n", idle)); Assert.True(fought > 0, "nothing was fought");
    }

    // A later scene of a plot is told in the words for what was answered before (TextVersion.If).
    [Fact]
    public void A_later_scene_remembers_an_earlier_answer()
    {
        string Told(string? flag)
        {
            var w = Begin("the_new_man"); var t = new TurnController(w, Content); t.BeginTurn(); w.Turn = 12; w.WorldFlags.Add(StartPlot.FlagOf("the_new_man")); if (flag != null) w.WorldFlags.Add(flag);
            foreach (var id in new[] { "the_name_under_the_paint", "one_of_four_hundred", "the_nail_by_the_door" }) { w.WorldFlags.Add(EventFlags.Fired(id)); w.WorldCounters[Director.LastFiredCounter(id)] = 11; }
            var step = t.Engine.DrawMoment(w, new HashSet<string> { StartPlot.FlagOf("the_new_man") }, Array.Empty<string>())!;
            return Content.Text(step.Def.Id)!.BodyOf(step.Version);
        }
        Assert.Contains("a third of the company", Told("orrell_share")); Assert.Contains("have been reading", Told(null));
    }

    // Each start's own plot (StartPlot) keeps its appointments and comes to an end, whichever way it is answered.
    [Theory]
    [InlineData("the_old_lion", 0, "the_lions_mouth", 22)] [InlineData("the_old_lion", 1, "the_lions_mouth", 22)] [InlineData("the_old_lion", 2, "the_lions_mouth", 22)]
    [InlineData("the_new_man", 0, "the_name_under_the_paint", 22)] [InlineData("the_new_man", 1, "the_name_under_the_paint", 22)] [InlineData("the_new_man", 2, "the_name_under_the_paint", 22)]
    [InlineData("the_risen_officer", 0, "three_glasses", 22)] [InlineData("the_risen_officer", 1, "three_glasses", 22)] [InlineData("the_risen_officer", 2, "three_glasses", 22)]
    [InlineData("the_circling_heir", 0, "the_wrong_cup", 20)] [InlineData("the_circling_heir", 1, "the_wrong_cup", 20)] [InlineData("the_circling_heir", 2, "the_wrong_cup", 20)]
    [InlineData("the_academy", 0, "the_tessaly_problem", 22)] [InlineData("the_academy", 1, "the_tessaly_problem", 22)] [InlineData("the_academy", 2, "the_tessaly_problem", 22)]
    [InlineData("the_institute", 0, "the_second_book", 24)] [InlineData("the_institute", 1, "the_second_book", 24)] [InlineData("the_institute", 2, "the_second_book", 24)]
    [InlineData("the_imperial_court", 0, "a_client_with_no_name", 22)] [InlineData("the_imperial_court", 1, "a_client_with_no_name", 22)] [InlineData("the_imperial_court", 2, "a_client_with_no_name", 22)]
    public void A_starts_plot_is_told_to_an_end(string start, int pick, string first, int years)
    {
        var w = Begin(start); var t = new TurnController(w, Content); var seen = new List<string>(); var ends = new[] { "would_i_have_been_good", "the_brothers_ledger", "who_pours", "an_empty_place", "what_goes_on_the_board", "still_wet", "a_name_for_the_bow", "the_glass_you_fill", "full_marks", "an_empty_drawer", "thirty_at_the_gate" }; int last = 0;
        for (int y = 0; y < years && !w.IsDynastyDead && !seen.Any(s => ends.Contains(s.Split(' ')[0])); y++)
        {
            foreach (var i in t.BeginTurn())
            {
                bool plot = i.Fired.Def.Conditions.OfType<WorldFlagCondition>().Any(c => c.Flag == StartPlot.FlagOf(start)); var open = t.Offer(i).Where(x => x.Available).ToList(); if (open.Count == 0) continue;
                if (plot) { seen.Add(i.Fired.Def.Id + " " + w.Turn); Assert.True(w.Turn > last); last = w.Turn; }
                t.Resolve(i, open[plot ? Math.Min(pick, open.Count - 1) : 0].Choice.Id);
            }
            t.EndTurn();
        }
        string all = string.Join(", ", seen) + "; dead: " + string.Join(", ", w.Characters.Values.Where(c => !c.Alive && c.HouseId == w.Protagonist?.HouseId).Select(c => c.Name)) + $"; turn {w.Turn}; kin: " + string.Join(", ", w.Characters.Values.Where(c => c.Flags.Contains("the_lions_brother") || c.Flags.Contains("the_passed_over_cousin")).Select(c => $"{c.Name} of {c.HouseId} {c.Alive} {c.Age}")) + $" head {w.Protagonist?.Name}";
        Assert.True(seen.Count > 0 && seen[0].StartsWith(first), all); Assert.True(seen.Count >= 4, all); Assert.True(ends.Contains(seen[^1].Split(' ')[0]), all);
    }

    [Fact]
    public void Whatever_the_game_waits_on_has_an_alert_that_opens_it()
    {
        var w = Begin("the_old_lion"); var t = new TurnController(w, Content); var kinds = new HashSet<string>();
        for (int y = 0; y < 14 && !w.IsDynastyDead; y++)
        {
            t.BeginTurn(); var court = CourtProjection.Build(t, Content); var alerts = Alerts.For(w, Content, court, t.Progression);
            foreach (var q in court.Briefing.Where(b => !b.Resolved && b.Item.Question != null).Select(b => b.Item.Question!))
            { kinds.Add(q.Kind); if (q.Kind is Questions.Slight or Questions.Pact or Questions.Scheme or Questions.Battle) Assert.Contains(alerts, a => a.Go == Alerts.Report + q.Key); }
            t.EndTurn();
        }
        Assert.Contains(Questions.Slight, kinds);
    }
}
