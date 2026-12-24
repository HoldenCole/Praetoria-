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
        foreach (var start in new[] { "the_borrowed_name", "the_long_command", "the_loving_cup", "nine_days_at_the_gallows" })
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

    private static World Borrowed() => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_borrowed_name"), 3);

    [Fact]
    public void Nobody_commands_the_fleet_of_a_house_at_war_with_the_house_they_married_into()
    {
        var w = Borrowed(); var me = w.Protagonist!; var isaura = w.Char("marrow_isaura")!; CourtshipSystem.Wed(w, me, isaura, CourtshipSystem.Love); isaura.HouseId = "marrow";
        var fleet = w.Fleets.Values.First(f => f.OwnerId == "marrow"); fleet.AdmiralId = isaura.Id;
        FleetSystem.StandDownTheMarried(w); Assert.Equal(isaura.Id, fleet.AdmiralId);   // at peace there is nothing to stand down from
        new FleetSystem(Content.Fleets).DeclareWar(w, "marrow", me.HouseId, Economy.HeadOf(w, w.House("marrow")!)?.Id);
        FleetSystem.StandDownTheMarried(w); Assert.NotEqual(isaura.Id, fleet.AdmiralId);
        Assert.Contains(w.History, h => h.Text.StartsWith("Isaura") && h.Text.Contains("laid down the command"));
    }

    [Fact]
    public void Whoever_was_in_the_room_when_war_was_chosen_does_not_ask_about_it_at_table()
    {
        var w = Borrowed(); var me = w.Protagonist!; var head = Economy.HeadOf(w, w.House("marrow")!)!; var isaura = w.Char("marrow_isaura")!;
        var b = Binding.From(new Dictionary<string, string> { ["self"] = me.Id, ["foe"] = head.Id, ["beside"] = isaura.Id });
        new DeclareWarEffect("foe").Apply(new EvalContext(w, b, WorldBuilder.RngFor(w), Content));
        var war = w.Wars.Single(x => x.Between(me.HouseId, "marrow")); string mark = TableSystem.WarSpokenOf("marrow", war.Since);
        Assert.Contains(mark, isaura.Flags); Assert.DoesNotContain(mark, head.Flags); Assert.DoesNotContain(mark, me.Flags);
    }

    [Fact]
    public void A_suit_offers_the_houses_Advocate_first_and_says_nobody_knows_the_law_who_does_not()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_old_lion"), 5); var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var kin = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != me.Id && c.Age >= 16).ToList(); var advocate = kin.OrderBy(LadderSystem.Craft).First();
        foreach (var c in kin) c.Skills["law"] = 0;
        house.Duties.Add(new Duty { Role = HouseholdSystem.Advocate, HolderId = advocate.Id });
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var others = w.Houses.Values.Where(h => h.Id != house.Id && Economy.HeadOf(w, h) != null).Take(2).ToList(); var judge = Economy.HeadOf(w, others[1])!;
        w.Magistrates.Clear(); w.OfficeWork.Clear(); w.Indictments.Clear();
        w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = judge.HouseId, CharacterId = judge.Id, SinceTurn = w.Turn });
        w.OfficeWork.Add(new OfficeBusiness { Id = "case_t", RungId = LadderSystem.Praetor, HolderId = judge.Id, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = others[0].Id, HouseB = house.Id,
            RightId = others[0].Id, Matter = "debt", Weight = LadderSystem.Arguable, Stake = 10, Held = true, PlaintiffId = others[0].Id });
        var suit = tc.QuestionOf("suit:case_t")!; Assert.NotNull(suit);
        var pleads = suit.Question!.Answers.Where(a => a.Id.StartsWith("plead:")).ToList();
        Assert.Equal("plead:" + advocate.Id, pleads[0].Id); Assert.All(pleads, a => Assert.DoesNotContain("knows the law", a.Label));
    }

    /// <summary>Three fleets were sent to a report a year old, the enemy's mark still stood beside them for two years, and nobody said why there
    /// was no battle (the war gamer, 2026-12-24).</summary>
    [Fact]
    public void An_enemy_gone_before_you_came_is_struck_off_the_map_and_said_to_have_gone()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 5UL); var c = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
        string me = w.Protagonist!.HouseId; var mine = w.Fleets.Values.First(f => f.OwnerId == me); var foe = w.Fleets.Values.First(f => f.OwnerId != me && !World.Outsider(f.OwnerId) && w.House(f.OwnerId) != null);
        w.Wars.Add(new War { HouseA = me, HouseB = foe.OwnerId, Since = w.Turn }); foe.DestinationId = ""; foe.Eta = 0;
        var far = w.Galaxy!.Systems.Keys.OrderByDescending(s => w.Galaxy.Hops(mine.SystemId, s)).ThenBy(s => s, StringComparer.Ordinal).First(); string near = foe.SystemId == far ? w.Galaxy.Neighbors(far).First() : foe.SystemId;
        w.Intel[foe.Id] = new FleetIntel { FleetId = foe.Id, SystemId = near, Strength = foe.Strength, Confidence = 60, TurnObserved = w.Turn - 1 };
        foe.SystemId = far; mine.SystemId = near; mine.DestinationId = ""; mine.Eta = 0; mine.ArrivedTurn = w.Turn;
        new FleetSystem(c.Fleets).UpdateIntel(w);
        Assert.NotEqual(near, w.Intel.GetValueOrDefault(foe.Id)?.SystemId);
        Assert.Single(w.News, n => n.Text.Contains("before you came, so there was no battle"));
        new FleetSystem(c.Fleets).UpdateIntel(w); Assert.Single(w.News, n => n.Text.Contains("before you came, so there was no battle"));   // said once
    }

    [Fact]
    public void Ending_the_year_says_what_is_still_waiting()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 5UL); string me = w.Protagonist!.HouseId, foe = w.Houses.Keys.First(h => h != me);
        var none = new List<(string, string)>();
        Assert.Null(YearEndCheck.Left(w, me, none, 0));
        Assert.EndsWith("is unanswered, and will be set aside.", YearEndCheck.Left(w, me, none, 1)!.Value.Body);
        var b = new JoinedBattle { Id = "b1", HandOf = me, Place = "Greywater", SystemId = "greywater" }; b.Attacker.HouseId = me; b.Attacker.Hulls = b.Attacker.Left = 3; b.Defender.HouseId = foe; b.Defender.Hulls = b.Defender.Left = 3; w.Joined.Add(b);
        var left = YearEndCheck.Left(w, me, new List<(string, string)> { ("The Envoy", "She goes home without an answer.") }, 0)!.Value;
        Assert.Equal("A battle is waiting", left.Title); Assert.Contains("The battle at Greywater has not been fought. End the year, and it waits", left.Body); Assert.Contains("The Envoy: She goes home", left.Body);
        b.Carried = true; Assert.Contains("your admiral fights it without you", YearEndCheck.Left(w, me, none, 0)!.Value.Body);
    }
}
