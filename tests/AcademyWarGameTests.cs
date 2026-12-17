using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The Republic's war game over three terms (docs/ACADEMY.md, "The war game"; docs/ALIVE_PLAN.md, item 6: "billed as a turning point,
/// is one click"): drawn in the second term with a second and a preparation, three engagements fought on odds of skill, a catch and the dice,
/// and a result the year remembers.</summary>
public class AcademyWarGameTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static (World w, TurnController tc) Start(string scenario, ulong seed = 1) { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, scenario), seed); return (w, new TurnController(w, Content)); }
    private static CommandContext Ctx(World w) => new(w, WorldBuilder.RngFor(w));
    private static void Term(TurnController tc, Action? during = null)
    {
        var briefing = tc.BeginTurn();
        foreach (var item in briefing) if (tc.Offer(item).FirstOrDefault(o => o.Available) is { } pick) tc.Resolve(item, pick.Choice.Id);
        during?.Invoke();
        tc.EndTurn();
    }

    [Fact]
    public void The_war_game_is_drawn_as_the_second_term_opens_with_the_front_runner_commanding_the_red_side()
    {
        var (w, tc) = Start("the_academy");
        Term(tc); Assert.Null(w.Academy!.Game);
        tc.BeginTurn();
        var a = w.Academy!; var g = a.Game!;
        Assert.Equal(2, a.Term);
        var best = a.Cohort.OrderByDescending(id => a.Scores.GetValueOrDefault(id)).ThenBy(id => id, StringComparer.Ordinal).First();
        Assert.Equal(best, g.RedLeader);
        Assert.Equal(a.Cohort.Count - 1, g.Blue.Count + g.Red.Count); Assert.InRange(g.Blue.Count - g.Red.Count, -1, 1);
        Assert.DoesNotContain(w.ProtagonistId, g.Blue); Assert.DoesNotContain(g.RedLeader, g.Red);
        Assert.Equal(AcademySystem.Engagements, g.RedOrders.Count);
        Assert.Contains(w.History, h => h.Text.Contains("The war game was drawn for the third term"));
        var view = AcademyProjection.WarGame(w)!;
        Assert.True(view.CanName); Assert.True(view.CanPrepare); Assert.Empty(view.Orders);
        Assert.Contains("Name your second", view.Lede);
        // the institute has its Standards and no war game
        var (wi, tci) = Start("the_institute"); Term(tci); tci.BeginTurn(); Assert.Null(wi.Academy!.Game);
    }

    [Fact]
    public void A_second_is_named_from_the_blue_side_and_the_preparation_is_the_second_terms_alone()
    {
        var (w, tc) = Start("the_academy");
        Term(tc); tc.BeginTurn();
        var g = w.Academy!.Game!; var ctx = Ctx(w);
        Assert.Equal("not of the Blue side", new WarGameSecondCommand(w.ProtagonistId, g.Red[0]).Refusal(ctx));
        Assert.True(tc.Executor.TryExecute(new WarGameSecondCommand(w.ProtagonistId, g.Blue[0]), ctx)); Assert.Equal(g.Blue[0], g.Second);
        Assert.Equal("no such preparation", new WarGamePrepareCommand(w.ProtagonistId, "bribe").Refusal(ctx));
        Assert.True(tc.Executor.TryExecute(new WarGamePrepareCommand(w.ProtagonistId, AcademySystem.Drill), ctx));
        Assert.Equal("the war game is fought in the third term", new WarGameOrderCommand(w.ProtagonistId, AcademySystem.Press).Refusal(ctx));
        tc.EndTurn();
        Assert.Equal("the side is prepared in the second term", new WarGamePrepareCommand(w.ProtagonistId, AcademySystem.ReadPlan).Refusal(Ctx(w)));
    }

    [Fact]
    public void An_engagement_is_skill_a_catch_and_the_drill_held_between_ten_and_ninety()
    {
        var (w, tc) = Start("the_academy");
        Term(tc); tc.BeginTurn();
        var a = w.Academy!; var g = a.Game!; var p = w.Protagonist!; var red = w.Char(g.RedLeader)!;
        foreach (var k in new[] { "tactics", "leadership", "intrigue" }) { p.Skills[k] = 2; red.Skills[k] = 2; }
        foreach (var id in g.Blue.Concat(g.Red)) foreach (var k in new[] { "tactics", "leadership", "intrigue" }) w.Char(id)!.Skills[k] = 1;
        Assert.Equal(50, AcademySystem.GameOdds(w, AcademySystem.Press, AcademySystem.Press));
        Assert.Equal(70, AcademySystem.GameOdds(w, AcademySystem.Hold, AcademySystem.Press));   // the reserve catches a van that presses
        Assert.Equal(30, AcademySystem.GameOdds(w, AcademySystem.Press, AcademySystem.Hold));
        Assert.Equal(70, AcademySystem.GameOdds(w, AcademySystem.Press, AcademySystem.DrawOn));   // a van breaks a feint
        Assert.Equal(70, AcademySystem.GameOdds(w, AcademySystem.DrawOn, AcademySystem.Hold));   // a feint draws out a reserve
        p.Skills["tactics"] = 4; Assert.Equal(62, AcademySystem.GameOdds(w, AcademySystem.Press, AcademySystem.Press));   // two points, counted twice: twelve more
        g.Prep = AcademySystem.Drill; Assert.Equal(70, AcademySystem.GameOdds(w, AcademySystem.Press, AcademySystem.Press));
        p.Skills["tactics"] = 20; Assert.Equal(90, AcademySystem.GameOdds(w, AcademySystem.Press, AcademySystem.Press));
        Assert.Equal(AcademySystem.Press, AcademySystem.Habit(new Character { Skills = { ["tactics"] = 1, ["leadership"] = 1 } }));
        Assert.Equal(AcademySystem.DrawOn, AcademySystem.Habit(new Character { Skills = { ["intrigue"] = 3, ["tactics"] = 1 } }));
    }

    [Fact]
    public void The_war_game_is_fought_over_the_third_and_fourth_terms_and_decided_by_two_engagements()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (w, tc) = Start("the_academy", seed);
            Term(tc); Term(tc);
            Term(tc, () =>
            {
                var ctx = Ctx(w); var a = w.Academy!;
                Assert.Equal(1, AcademySystem.NextEngagement(a));
                Assert.Equal(3, AcademyProjection.WarGame(w)!.Orders.Count);
                Assert.True(tc.Executor.TryExecute(new WarGameOrderCommand(w.ProtagonistId, AcademySystem.Press), ctx));
                Assert.True(tc.Executor.TryExecute(new WarGameOrderCommand(w.ProtagonistId, AcademySystem.Hold), ctx));
                Assert.NotNull(new WarGameOrderCommand(w.ProtagonistId, AcademySystem.Hold).Refusal(ctx));   // two a term: the third waits for the fourth, or the game is decided
            });
            var g = w.Academy!.Game!;
            Assert.Equal(2, g.Rounds.Count);
            Assert.Equal(g.Rounds.Count(r => r.Won), g.BlueWins);
            foreach (var r in g.Rounds) Assert.Equal(r.Roll < r.Odds, r.Won);
            Term(tc);   // the fourth term: the third engagement, if it is needed, ordered by the umpires
            Assert.True(g.Over); Assert.InRange(g.Rounds.Count, 2, 3);
            Assert.DoesNotContain(g.Rounds.Take(2), r => r.ByUmpires);
            Assert.Equal(g.Rounds.Count == 3, g.Rounds.Count == 3 && g.Rounds[2].ByUmpires);
            var p = w.Protagonist!; var second = w.Char(g.Second)!;
            // the second remembers standing second, won or lost, and says why (docs/LIFE.md, "Why they think it")
            Assert.Contains(w.RegardNotes, n => n.FromId == second.Id && n.ToId == p.Id && n.Deeds is { } d && d.Any(x => x.Text.Contains("as your second")));
            if (g.Result == "won")
            {
                Assert.Contains(AcademySystem.WonWarGameFlag, p.Flags); Assert.Equal(1 + (p.Flags.Contains(AcademySystem.FirstFlag) ? 2 : p.Flags.Contains(AcademySystem.HonoursFlag) ? 1 : 0), AcademySystem.Laurels(p));
                Assert.StartsWith("won the war game as a commander", AcademySystem.LaurelsName(p));
                Assert.Contains(w.History, h => h.Text.Contains("The war game was the Blue side's"));
            }
            else
            {
                Assert.Contains(AcademySystem.WonWarGameFlag, w.Char(g.RedLeader)!.Flags); Assert.DoesNotContain(AcademySystem.WonWarGameFlag, p.Flags);
                Assert.Contains(w.History, h => h.Text.Contains("The war game was the Red side's"));
            }
            Assert.False(w.InAcademy);
            // the passing-out card tells it, the score in words
            var view = AcademyProjection.WarGame(w)!; string red = w.Char(g.RedLeader)!.Name;
            string score = $"{(Math.Max(g.BlueWins, g.RedWins) == 2 ? "two engagements" : "")} to {(Math.Min(g.BlueWins, g.RedWins) == 0 ? "none" : "one")}";
            Assert.Equal($"In the war game you commanded the Blue side against {red} and {g.Result}, {score}.", view.Told);
            Assert.DoesNotMatch(@"\d engagement", view.Lede);
            // the report cards say what the war game did to standing, the term it was decided in with the result (the Academy playthrough)
            var cards = w.Academy!.Reports.Select(r => AcademyProjection.Card(w, Content.Academy, Content.Academy.Republic, p, r)).ToList();
            Assert.Single(cards, c => c.Moved.Any(l => l.Text.StartsWith($"The war game {g.Result}, ")));
            Assert.DoesNotContain(cards.SelectMany(c => c.Moved), l => System.Text.RegularExpressions.Regex.IsMatch(l.Text, @"\d engagement"));
        }
    }

    [Fact]
    public void A_plan_read_shows_the_red_orders_and_when_the_umpires_hear_of_it_costs_standing_and_the_red_commanders_regard()
    {
        bool sawCaught = false, sawKept = false;
        for (ulong seed = 1; seed <= 40 && !(sawCaught && sawKept); seed++)
        {
            var (w, tc) = Start("the_academy", seed);
            Term(tc);
            tc.BeginTurn();
            var g = w.Academy!.Game!; var p = w.Protagonist!; p.Skills["intrigue"] = 0;
            Assert.True(tc.Executor.TryExecute(new WarGamePrepareCommand(w.ProtagonistId, AcademySystem.ReadPlan), Ctx(w)));
            int standing = w.Counter(AcademySystem.StandingKey), regard = w.Relationship(g.RedLeader, p.Id).Disposition;
            tc.EndTurn();
            tc.BeginTurn();
            var view = AcademyProjection.WarGame(w)!;
            if (g.Caught)
            {
                sawCaught = true;
                Assert.Contains(AcademySystem.PlanCaughtFlag, p.Flags);
                Assert.True(w.Counter(AcademySystem.StandingKey) <= standing + AcademySystem.CaughtStanding + 3);   // the term's own events may move it too
                Assert.True(w.Relationship(g.RedLeader, p.Id).Disposition < regard);
                Assert.Equal("", AcademySystem.RedKnown(w, g, 1));
                Assert.Contains("by habit", view.HabitSays);
                // the term's report card says why its standing fell (the Academy playthrough, 2026-12-16)
                var report = w.Academy!.Reports.Single(r => r.Term == AcademySystem.GameDrawnTerm);
                var card = AcademyProjection.Card(w, Content.Academy, Content.Academy.Republic, p, report);
                Assert.Contains(card.Moved, l => l.Text == "The umpires heard you had the Red side's plan read: −3 standing.");
            }
            else
            {
                sawKept = true;
                Assert.Equal(g.RedOrders[0], AcademySystem.RedKnown(w, g, 1));
                Assert.StartsWith("You have the Red plan", view.HabitSays);
                // with the Red order known, the odds shown are the odds fought
                var order = AcademySystem.Orders.First(o => AcademySystem.Catches(o) == g.RedOrders[0]);   // the order that catches the Red one
                int shown = view.Orders.Single(o => o.Order == order).Odds;
                Assert.True(tc.Executor.TryExecute(new WarGameOrderCommand(w.ProtagonistId, order), Ctx(w)));
                Assert.Equal(shown, g.Rounds[0].Odds);
                Assert.Equal(g.RedOrders[0], g.Rounds[0].RedOrder);
            }
        }
        Assert.True(sawCaught && sawKept);
    }

    [Fact]
    public void Drilling_the_side_costs_marks_of_the_second_terms_reading()
    {
        var (w, tc) = Start("the_academy");
        Term(tc); tc.BeginTurn();
        var a = w.Academy!; var p = w.Protagonist!; var subject = Content.Academy.Subjects[0];
        Assert.True(tc.Executor.TryExecute(new ChooseStudyCommand(w.ProtagonistId, subject.Id, Content.Academy), Ctx(w)));
        int expect = AcademySystem.MarksFor(p, subject) - AcademySystem.DrillMarks, before = a.Marks.GetValueOrDefault(subject.Id);
        Assert.True(tc.Executor.TryExecute(new WarGamePrepareCommand(w.ProtagonistId, AcademySystem.Drill), Ctx(w)));
        tc.EndTurn();
        Assert.Equal(before + expect, a.Marks[subject.Id]);
        Assert.Contains(w.History, h => h.Text.Contains("drilled the Blue side"));
        Assert.NotEqual("", a.Game!.Second);   // the umpires name a second where the cadet named none
    }
    [Fact]
    public void The_friends_the_passing_out_card_names_are_the_games_own_friends_of_record_and_by_regard()
    {
        var (w, tc) = Start("the_academy", 2); Term(tc);
        var a = w.Academy!; var p = w.Protagonist!;
        var cohort = a.Cohort.Select(id => w.Char(id)!).Where(c => c.Alive).Take(3).ToList();
        foreach (var c in a.Cohort.Select(id => w.Char(id)!)) { p.Life?.Friends.Remove(c.Id); var r = w.GetRelationship(c.Id, p.Id); if (r != null) r.Disposition = 0; }
        (p.Life ??= new Life()).Friends[cohort[0].Id] = 0;                                   // a friend of record, whatever the number
        RegardBook.Move(w, cohort[1].Id, p.Id, Regard.Friend + 5, RegardBook.Academy, deed: "Stood by me.");   // a friend by the whole of the regard
        var friends = AcademyProjection.Build(tc, Content).Friends;
        Assert.Contains(friends, f => f.StartsWith(cohort[0].Name + " of "));
        Assert.Contains(friends, f => f.StartsWith(cohort[1].Name + " of "));
        Assert.DoesNotContain(friends, f => f.StartsWith(cohort[2].Name + " of "));
    }
}
