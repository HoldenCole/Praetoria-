using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the buyers of the price trend found wrong on 2026-12-24 (docs/PRICE.md), kept right.</summary>
public class BuyersFaultsTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent;
        return Path.Combine(d!.FullName, "content");
    }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root());
    private static World New(string start, ulong seed = 7) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), start), seed);

    [Fact]
    public void Who_somebody_is_in_a_written_story_is_never_shown_as_a_mark()
    {
        var w = New("the_borrowed_name");
        foreach (var c in w.Characters.Values) Assert.DoesNotContain(Marks.Of(c.Flags), f => f.StartsWith(CampaignSystem.CastPrefix, StringComparison.Ordinal));
    }

    [Fact]
    public void The_lead_of_a_story_does_not_begin_with_the_ambition_won()
    {
        foreach (var start in new[] { "the_borrowed_name", "the_long_command" })
        {
            var w = New(start); var tc = new TurnController(w, Content); tc.BeginTurn();
            Assert.False(OwnAim.For(w, w.Protagonist!)!.Had, start);
        }
    }

    [Fact]
    public void An_answer_in_kind_before_people_is_never_a_letter()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var w = New("the_old_lion", seed); var me = w.Protagonist!;
            var them = w.LivingCharacters().Where(c => c.HouseId != me.HouseId && c.Age >= 18).OrderBy(c => c.Id, StringComparer.Ordinal).Skip((int)seed).First();
            var (deed, _) = RegardDeeds.SlightTold(w, me, them, true);
            Assert.DoesNotContain("sent word", deed); Assert.DoesNotContain("unopened", deed); Assert.DoesNotContain("the next morning", deed);
        }
    }

    [Fact]
    public void A_couple_who_ran_away_are_not_asked_about_their_guests()
    {
        var day = Content.Events.Single(e => e.Id == "the_wedding_day");
        Assert.Contains(day.Conditions, c => c is WorldFlagCondition);
        Assert.True(Content.Events.Single(e => e.Id == "the_elopement_is_answered").Moment);
    }

    [Fact]
    public void A_fleet_last_seen_at_a_world_is_said_where_the_map_shows_it()
    {
        var w = New("the_old_lion"); var me = w.Protagonist!;
        var foe = w.Fleets.Values.Where(f => f.OwnerId != me.HouseId && !f.IsAway && w.House(f.OwnerId) != null && f.OwnerId != "pirates").OrderBy(f => f.Id, StringComparer.Ordinal).First();
        w.Wars.Add(new War { HouseA = me.HouseId, HouseB = foe.OwnerId, Since = 1 });
        string at = w.Galaxy!.Systems.Keys.Where(s => s != foe.SystemId).OrderBy(s => s, StringComparer.Ordinal).First();
        Assert.Equal("No enemy fleet is known to be there.", FleetSystem.NoneThere(w, me.HouseId, at));
        w.Intel[foe.Id] = new FleetIntel { FleetId = foe.Id, SystemId = at, Strength = 3, Confidence = 60, TurnObserved = 1 };
        string said = FleetSystem.NoneThere(w, me.HouseId, at);
        Assert.Contains("about 3 hulls", said); Assert.Contains("year 1", said);
    }

    [Fact]
    public void A_chapters_answers_say_who_will_remember_and_not_how()
    {
        var w = New("the_borrowed_name"); string id = w.LivingCharacters().First(c => c.Id != w.ProtagonistId).Id;
        var shown = ChipLines.Untold(w, new[] { new StakeItem("regard", "shaking-hands", 25, "+25", "thinks better of you", true, "0", "25", id), new StakeItem("credits", "credits", -8, "−800", "credits", false) });
        Assert.Equal("will remember", shown[0].Figure); Assert.DoesNotContain("25", shown[0].Words + shown[0].Figure + shown[0].Before + shown[0].After); Assert.Equal("−800", shown[1].Figure);
    }

    [Fact]
    public void A_favour_called_in_for_coin_is_put_to_the_player_and_can_be_paid()
    {
        var w = New("the_old_lion"); var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var theirs = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h)?.Alive == true).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        w.WorldCounters[WealthSystem.FavourKey(house.Id, theirs.Id)] = 1; w.WorldCounters[DealingsSystem.CalledKey(house.Id, theirs.Id)] = 1; house.Treasury.Credits = 500;
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Favour);
        Assert.InRange(q.Body.Split(' ').Length, 45, 130); Assert.Null(q.Answers[0].Refusal);
        Assert.DoesNotContain("{", q.Body);
    }

    [Fact]
    public void The_years_before_the_story_count_in_a_heads_life_and_his_brother_has_kin()
    {
        var w = New("the_old_lion"); var tc = new TurnController(w, Content); tc.BeginTurn();
        Assert.Contains("forty-six years", LifePage.For(w, Content, w.ProtagonistId)!.Opening);
        var bastien = ProfileProjection.Build(w, Content, "bastien_castellan")!; Assert.Contains(bastien.Kin, k => k.Id == w.ProtagonistId && k.Relation == "brother");
        Assert.Contains(ProfileProjection.Build(w, Content, w.ProtagonistId)!.Kin, k => k.Id == "bastien_castellan" && k.Relation.EndsWith("brother", StringComparison.Ordinal));
    }

    // ---------------- 2026-12-24, the second list ----------------

    [Fact]
    public void A_promotion_of_the_heads_is_a_card_once()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_old_lion"), 5); var me = w.Protagonist!; me.CareerTrack = "military"; me.CareerRank = 5;
        LifeSystem.Note(w, me, "rank", $"Rose to {Content.Careers.RankName("military", 5, w.Era)}."); w.Turn++;
        if (w.Turn < 2) { w.Turn = 2; me.Life!.Deeds.Last().Turn = 1; }
        var card = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.Promoted);
        Assert.Contains("Admiral", card.Title); Assert.True(card.Weight >= YearMoments.CardAt);
        w.Turn++; Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind == YearMoments.Promoted);
    }

    [Fact]
    public void A_right_call_sinks_a_hull_even_in_a_small_battle()
    {
        BattleSide Side() => new() { Hulls = 3, Left = 3, Worth = new() { 1, 1, 1 } };
        Assert.Equal(0, FleetSystem.Struck(Side(), 0.4, out _)); Assert.Equal(1, FleetSystem.Struck(Side(), 0.4, out _, outplayed: true));
        Assert.Equal(0, FleetSystem.Struck(Side(), 0.2, out _, outplayed: true));   // a glancing blow is a glancing blow
    }

    [Fact]
    public void Nobody_sworn_to_the_house_has_held_an_office_before_the_story()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_borrowed_name"), 3); LadderSystem.Seed(w);
        Assert.Empty(w.Char("corvane_bess")!.Cursus);
    }

    [Fact]
    public void The_years_first_visit_at_home_and_an_evening_with_a_husband_or_wife_ask_no_influence()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_borrowed_name"), 3); var me = w.Protagonist!; var ctx = new CommandContext(w, WorldBuilder.RngFor(w));
        w.Turn = 1; w.PoolsFor(me.Id).Influence = 0; var visit = new SeekAllyCommand(me.Id, "corvane_honora");
        Assert.True(visit.CanExecute(ctx)); visit.Execute(ctx); Assert.False(visit.CanExecute(ctx)); Assert.False(new SeekAllyCommand(me.Id, "marrow_vespasian").CanExecute(ctx));
        CourtshipSystem.Wed(w, me, w.Char("marrow_isaura")!, CourtshipSystem.Love); Assert.Null(new MarriageCommand(me.Id, me.Id, MarriageCommand.Tend).Refusal(ctx));
        w.Turn++; Assert.True(visit.CanExecute(ctx));
    }
}
