using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The Old Lion playthrough of 2026-12-17: the start's head dead as year I turned, his funeral two years late behind a scene at
/// the table, and The Heir Is Named read out for an heir already buried.</summary>
public sealed class OldLionOpeningTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc, Character me) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
        return (w, new TurnController(w, Content), w.Protagonist!);
    }
    private static List<string> Year(TurnController tc) { var ids = tc.BeginTurn().Select(i => i.Fired.Def.Id).ToList(); tc.EndTurn(); return ids; }

    [Fact]
    public void The_starts_own_head_is_spared_a_death_of_age_in_its_first_years_and_not_after()
    {
        var (w, tc, me) = Start(); me.Age = 94;
        for (int y = 1; y <= DynastySystem.OpeningYears; y++) { Year(tc); Assert.True(me.Alive, $"year {y}"); Assert.Equal(me.Id, w.ProtagonistId); me.Age = 94; }
        for (int y = 0; y < 3 && me.Alive; y++) { Year(tc); me.Age = Math.Max(me.Age, 94); }
        Assert.False(me.Alive);   // at ninety-four, once the opening is out, the dice have their way
        // one who is not the start's head is not spared, nor is the head a deed kills
        var (w2, tc2, me2) = Start(); var brother = w2.Characters.Values.First(c => c.Alive && c.HouseId == me2.HouseId && c.Id != me2.Id && c.Age >= 50);
        brother.Age = 95; for (int y = 0; y < 3 && brother.Alive; y++) Year(tc2); Assert.False(brother.Alive);
        Assert.False(DynastySystem.OpeningSpared(w2, brother));
    }

    [Fact]
    public void The_old_heads_funeral_is_the_year_after_his_death_ahead_of_a_scene_at_the_table()
    {
        var (w, tc, me) = Start();
        tc.BeginTurn(); DynastySystem.Die(w, me.Id, "of a fever"); tc.EndTurn();
        Assert.NotEqual(me.Id, w.ProtagonistId);
        Assert.True(EventEngine.BurialWaiting(w));
        var reports = Year(tc);
        Assert.Contains("a_death_in_the_house", reports);
        Assert.Equal("a_death_in_the_house", reports[0]);
    }

    [Fact]
    public void The_heir_is_named_is_not_read_out_for_an_heir_who_has_died_since()
    {
        var (w, tc, me) = Start(); var house = w.House(me.HouseId)!;
        var other = w.Characters.Values.Where(c => c.Alive && c.HouseId == house.Id && c.Id != me.Id && c.Age >= 16).OrderByDescending(c => c.Age).First();
        tc.BeginTurn(); AmbitionSystem.NameHeir(w, me, other);
        Assert.Contains(AmbitionSystem.HeirNamedFlag, w.WorldFlags);
        DynastySystem.Die(w, other.Id, "of a fever"); tc.EndTurn();
        Assert.DoesNotContain("the_heir_is_named", Year(tc));
        Assert.DoesNotContain(AmbitionSystem.HeirNamedFlag, w.WorldFlags); Assert.Equal("", house.NamedHeirId);
    }

    [Fact]
    public void Leave_to_court_one_who_has_wed_since_is_asked_no_longer_and_the_chronicle_says_why()
    {
        var (w, tc, me) = Start(); var house = w.House(me.HouseId)!;
        var asker = w.Characters.Values.First(c => c.Alive && c.HouseId == house.Id && c.Id != me.Id && c.Age >= 18 && DynastySystem.Spouse(w, c) == null);
        var beloved = w.Characters.Values.First(c => c.Alive && c.HouseId != house.Id && c.HouseId.Length > 0 && !World.Outsider(c.HouseId) && c.Sex != asker.Sex && c.Sex != "" && c.Age >= 18 && DynastySystem.Spouse(w, c) == null);
        var other = w.Characters.Values.First(c => c.Alive && c.Id != beloved.Id && c.Id != asker.Id && c.Sex == asker.Sex && DynastySystem.Spouse(w, c) == null && c.HouseId != beloved.HouseId);
        asker.Pursuit = new Pursuit { Goal = "find_love", Request = AmbitionSystem.Love, RequestArg = beloved.Id };
        AmbitionSystem.LoveGone(w);
        bool barred = CourtshipSystem.Bar(w, asker, beloved) != null;
        Assert.Equal(barred ? "" : AmbitionSystem.Love, asker.Pursuit.Request);
        if (barred) return;
        w.Relationship(beloved.Id, other.Id).Bond = BondType.Marriage; w.Relationship(other.Id, beloved.Id).Bond = BondType.Marriage;
        AmbitionSystem.LoveGone(w);
        Assert.Equal("", asker.Pursuit.Request); Assert.Equal("", asker.Pursuit.RequestArg);
        Assert.Contains(w.History, h => h.Text == $"{asker.Name} no longer asked leave to court {beloved.Name}, who had married {other.Name}.");
    }
}
