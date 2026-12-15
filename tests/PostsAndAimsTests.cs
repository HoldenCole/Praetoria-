using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What a death leaves, and what a head is after (docs/QOL_PLAYTEST.md, items 11 and 19, bugs B3 and B6; docs/HOUSEHOLD.md,
/// "Posts a death empties"; docs/GOALS.md, "An aim for each head"): the posts of the dead are empty at once, a post's orders stay with
/// the post, each post so emptied is one alert offering the best of the house in one click, the heir the law gives can be named, and each
/// head after the start's is given an aim fitting the house.</summary>
public class PostsAndAimsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static TurnController Start(string scenario, ulong seed = 1)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, scenario), seed);
        var tc = new TurnController(w, Content);
        tc.BeginTurn();
        return tc;
    }
    private static bool Run(TurnController tc, ICommand c) => tc.Executor.TryExecute(c, new CommandContext(tc.World, WorldBuilder.RngFor(tc.World)));
    private static List<Alert> AlertsNow(TurnController tc) => Alerts.For(tc.World, Content, CourtProjection.Build(tc, Content), tc.Progression);
    /// <summary>The grown of the house other than the head, who would serve: in a fixed order.</summary>
    private static List<Character> Grown(World w, Character head) => w.LivingCharacters()
        .Where(c => c.HouseId == head.HouseId && c.Id != head.Id && c.Age >= DynastySystem.AgeOfMajority && !c.Flags.Contains(DynastySystem.HiddenFlag))
        .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

    /// <summary>The Old Lion's house with a steward told to favour materials and keep 5,000 credits, who also governs one of its worlds,
    /// and a physician of the family at court.</summary>
    private static (TurnController tc, World w, Character head, House house, Character steward, Character physician, Holding planet) Staffed()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var head = w.Protagonist!; var house = w.House(head.HouseId)!;
        head.Flags.Remove(DynastySystem.HiddenFlag);
        foreach (var d in house.Duties.ToList()) Run(tc, new DelegateCommand(head.Id, d.Role, null, d.Reserve));   // a clean council
        var grown = Grown(w, head);
        foreach (var k in grown) w.Relationship(k.Id, head.Id).Disposition = 50;   // all of them willing
        var steward = grown.First(k => HouseholdSystem.AssignRefusal(w, head, HouseholdSystem.Steward, k) == null);
        Assert.True(Run(tc, new DelegateCommand(head.Id, HouseholdSystem.Steward, steward.Id, 50)));
        Assert.True(Run(tc, new StewardFavourCommand(head.Id, Resource.Materials)));
        var planet = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        Assert.True(Run(tc, new AppointGovernorCommand(head.Id, planet.Id, steward.Id)));
        foreach (var r in house.Court.Where(r => r.Role == CourtSystem.Physician).ToList()) house.Court.Remove(r);
        var physician = grown.First(k => k.Id != steward.Id && CourtSystem.AppointRefusal(w, head, CourtSystem.Physician, k) == null);
        Assert.True(Run(tc, new RetainerCommand(head.Id, RetainerCommand.Appoint, CourtSystem.Physician, physician.Id, Content.Names)));
        return (tc, w, head, house, steward, physician, planet);
    }

    /// <summary>The keys of the squadron commands of the house the given people hold, which their deaths empty.</summary>
    private static List<string> Commanded(World w, House house, params Character[] who) =>
        w.Fleets.Values.Where(f => f.OwnerId == house.Id && who.Any(c => c.Id == f.AdmiralId)).Select(f => Vacancies.Admiral + ":" + f.Id).ToList();

    [Fact]
    public void The_posts_of_the_dead_are_empty_the_day_they_die_in_every_house()
    {
        var (tc, w, head, house, steward, physician, planet) = Staffed();
        Assert.Equal(steward.Id, house.Duty(HouseholdSystem.Steward)!.HolderId); Assert.Equal(steward.Id, planet.GovernorId); Assert.NotNull(house.Position(CourtSystem.Physician));
        // a world of another house, governed by one of that house who is not its only grown member
        var theirs = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != house.Id && w.House(h.OwnerId) != null && w.Char(h.GovernorId) is { Alive: true } g && g.HouseId == h.OwnerId
                && w.LivingCharacters().Count(c => c.HouseId == h.OwnerId && c.Id != g.Id && c.Age >= DynastySystem.AgeOfMajority && !c.Flags.Contains(DynastySystem.HiddenFlag)) > 0)
            .OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var theirGovernor = w.Char(theirs.GovernorId)!;
        // the world changed (round 1, people and marriage, I-15): a squadron of the house whose admiral dies has its command empty too
        var commands = Commanded(w, house, steward, physician);

        DynastySystem.Die(w, steward.Id); DynastySystem.Die(w, physician.Id); DynastySystem.Die(w, theirGovernor.Id);

        Assert.Equal("", planet.GovernorId);   // B6: a dead man governs nothing
        Assert.Null(house.Duty(HouseholdSystem.Steward));
        Assert.Null(house.Position(CourtSystem.Physician));
        Assert.NotEqual(theirGovernor.Id, theirs.GovernorId);   // another house names its next at once
        Assert.True(w.Char(theirs.GovernorId) is { Alive: true } next && next.HouseId == theirs.OwnerId);
        Assert.DoesNotContain(w.Holdings.Values, h => h.GovernorId.Length > 0 && w.Char(h.GovernorId) is { Alive: false });
        var open = Vacancies.Open(w).Select(EmptyPosts.KeyOf).OrderBy(k => k, StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { "council:steward", "court:physician", "governor:" + planet.Id }.Concat(commands).OrderBy(k => k, StringComparer.Ordinal), open);
        // and the death report names the seat and the place as what they are
        var rec = w.Deaths.Last(d => d.PersonId == physician.Id);
        Assert.Contains(rec.Posts, p => p.What.Contains("physician") && p.Target == "house:court");
        Assert.Contains(w.Deaths.Last(d => d.PersonId == steward.Id).Posts, p => p.What == "the steward's seat on the council" && p.Target == "house:council");
        // dynast B5: "3 posts stand empty", fourteen years after all three were filled. The report knows which post each was, and a
        // window calls it empty only while it is
        var seat = w.Deaths.Last(d => d.PersonId == steward.Id).Posts.Single(p => p.Target == "house:council");
        var world = w.Deaths.Last(d => d.PersonId == steward.Id).Posts.Single(p => p.Target.StartsWith("galaxy:", StringComparison.Ordinal));
        Assert.True(Vacancies.Empty(w, seat, w.Turn)); Assert.True(Vacancies.Empty(w, world, w.Turn));
        var named = Grown(w, head).First(k => k.Alive && HouseholdSystem.AssignRefusal(w, head, HouseholdSystem.Steward, k) == null);
        Assert.True(Run(tc, new DelegateCommand(head.Id, HouseholdSystem.Steward, named.Id, 50)));
        Assert.False(Vacancies.Empty(w, seat, w.Turn)); Assert.True(Vacancies.Empty(w, world, w.Turn));
        Assert.True(Run(tc, new AppointGovernorCommand(head.Id, planet.Id, named.Id)));
        Assert.False(Vacancies.Empty(w, world, w.Turn));
        Assert.False(Vacancies.Empty(w, new DeathPost { What = "an office of the Reach he held", Target = "senate:ladder" }, w.Turn - 3));   // one that says not which: the year of the death only
    }

    [Fact]
    public void A_posts_orders_stay_with_the_post_when_its_holder_dies_or_is_replaced()
    {
        var (tc, w, head, house, steward, _, _) = Staffed();
        DynastySystem.Die(w, steward.Id);
        var kept = HouseholdSystem.OrdersOf(house, HouseholdSystem.Steward);
        Assert.Equal(Resource.Materials, kept.Favour); Assert.Equal(50, kept.Reserve);
        Assert.Contains("leave 5,000 credits in the treasury", HouseholdSystem.OrdersSay(w, house, HouseholdSystem.Steward));

        // the one offered is named with the orders the post had
        var post = EmptyPosts.Find(w, Content, "council:steward")!;
        Assert.NotNull(post.Best); Assert.NotNull(post.Fill);
        Assert.True(Run(tc, post.Fill!));
        var d = house.Duty(HouseholdSystem.Steward)!;
        Assert.Equal(post.Best!.Id, d.HolderId); Assert.Equal(Resource.Materials, d.Favour); Assert.Equal(50, d.Reserve);

        // and one put in another's place is told the same
        var other = Grown(w, head).First(k => k.Id != d.HolderId && HouseholdSystem.AssignRefusal(w, head, HouseholdSystem.Steward, k) == null);
        Assert.True(Run(tc, new DelegateCommand(head.Id, HouseholdSystem.Steward, other.Id, 50)));
        Assert.Equal(Resource.Materials, house.Duty(HouseholdSystem.Steward)!.Favour);
        // the orders outlast a year's end, a save and its loading
        tc.EndTurn(); tc.BeginTurn();
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        Assert.Equal(Resource.Materials, back.House(house.Id)!.PostOrders[HouseholdSystem.Steward].Favour);
    }

    [Fact]
    public void Each_post_a_death_empties_is_one_alert_offering_the_best_in_one_click()
    {
        var (tc, w, head, house, steward, physician, planet) = Staffed();
        // the world changed (round 1, people and marriage, I-15): a squadron of the house whose admiral dies has its command empty too,
        // one alert and one click like the rest
        var keys = new[] { "council:steward", "court:physician", "governor:" + planet.Id }.Concat(Commanded(w, house, steward, physician)).ToList();
        DynastySystem.Die(w, steward.Id); DynastySystem.Die(w, physician.Id);
        var alerts = AlertsNow(tc);
        foreach (var key in keys)
        {
            var a = Assert.Single(alerts, x => x.Go == EmptyPosts.Go + key);
            var post = EmptyPosts.Find(w, Content, key)!;
            Assert.Contains(post.Best!.Name + " is the best of the house to take it", a.Text);
            Assert.DoesNotContain("—", a.Text);
        }
        Assert.DoesNotContain(alerts, a => a.Text.StartsWith(planet.Name + " has no governor", StringComparison.Ordinal));   // said once, with who should take it
        Assert.Equal(Alerts.Danger, alerts.Single(x => x.Go == EmptyPosts.Go + "governor:" + planet.Id).Severity);

        // one click names them, and the alert goes
        foreach (var key in keys)
        {
            var post = EmptyPosts.Find(w, Content, key)!;
            Assert.True(Run(tc, post.Fill!), key);
            Assert.True(EmptyPosts.Find(w, Content, key)!.Filled);
        }
        Assert.DoesNotContain(AlertsNow(tc), a => a.Go.StartsWith(EmptyPosts.Go, StringComparison.Ordinal));
        Assert.True(w.Char(planet.GovernorId) is { Alive: true });
        // the succession's checklist still lists them, ticked, for the year they were emptied
        Assert.Equal(keys.Count, EmptyPosts.Of(w, Content, filled: true, turn: w.Turn).Count(p => p.Filled));
        // the world changed (round 1, people and marriage): the year's draws moved, and on this seed the Old Lion (68) died at this
        // year's end, emptying his own posts, and so did one just named; a house that sees the year out, as the test is about filled
        // posts being let go
        foreach (var k in w.LivingCharacters().Where(c => c.HouseId == house.Id)) { k.Age = Math.Min(k.Age, 50); k.Health = 100; }
        tc.EndTurn(); tc.BeginTurn();
        Assert.Empty(w.Vacancies);   // filled posts are let go at the year's end
    }

    [Fact]
    public void A_post_empty_for_three_years_is_called_no_longer()
    {
        var (tc, w, _, _, steward, _, _) = Staffed();
        DynastySystem.Die(w, steward.Id);
        w.Turn += Vacancies.Years;
        Vacancies.Sweep(w);
        Assert.Empty(w.Vacancies);
    }

    [Fact]
    public void The_seat_passing_lapses_what_the_heir_held()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var head = w.Protagonist!; var house = w.House(head.HouseId)!;
        var heir = DynastySystem.FindHeir(w, head)!;
        foreach (var d in house.Duties.Where(d => d.HolderId == heir.Id || d.Role == HouseholdSystem.Envoy).ToList()) house.Duties.Remove(d);
        house.Duties.Add(new Duty { Role = HouseholdSystem.Envoy, HolderId = heir.Id, Since = w.Turn, Reserve = 20 });
        DynastySystem.Die(w, head.Id);
        Assert.Equal(heir.Id, w.ProtagonistId);
        Assert.Null(house.Duty(HouseholdSystem.Envoy));   // a head holds no seat of the council
        var v = Assert.Single(w.Vacancies, x => x.Kind == Vacancies.Council && x.Id == HouseholdSystem.Envoy);
        Assert.Equal("seat", v.Why);
        Assert.Contains("since " + heir.Name + " took the seat", EmptyPosts.Find(w, Content, "council:" + HouseholdSystem.Envoy)!.Was);
    }

    [Fact]
    public void The_heir_the_law_gives_can_be_named_and_it_costs_nothing()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var head = w.Protagonist!; var house = w.House(head.HouseId)!;
        house.NamedHeirId = "";
        var lawful = DynastySystem.FindHeir(w, head)!;
        var choices = AmbitionSystem.HeirChoices(w, head);
        Assert.Equal(lawful.Id, choices[0].Who.Id); Assert.Null(choices[0].No);   // B3: the lawful heir was left out, so the step could never be done
        Assert.True(AmbitionSystem.IsLawfulHeir(w, head, lawful));
        var step = Goals.NameHeirStep(w, house, lawful);
        Assert.False(step.Done); Assert.Equal("dynasty:ambitions", step.Target);   // Go there opens Dynasty, Ambitions, where it is done
        Assert.Contains(Goals.For(tc, Content)!.Steps, s => s.Text == "Name your heir" && s.Target == "dynasty:ambitions");

        int legitimacy = house.Legitimacy, regard = w.GetRelationship(lawful.Id, head.Id)?.Disposition ?? 0;
        Assert.True(Run(tc, new AmbitionCommand(head.Id, AmbitionCommand.NameHeir, lawful.Id, new AmbitionSystem(Content.Businesses, Content.Holdings, Content.Titles, Content.Careers))));
        Assert.Equal(lawful.Id, house.NamedHeirId);
        Assert.Equal(legitimacy, house.Legitimacy);
        Assert.True((w.GetRelationship(lawful.Id, head.Id)?.Disposition ?? 0) >= regard);
        Assert.True(Goals.NameHeirStep(w, house, lawful).Done);
        Assert.Contains(w.History, h => h.Text.Contains("as the law would have it"));
    }

    [Fact]
    public void A_new_head_is_given_an_aim_fitting_the_house_once_the_starts_is_over()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var old = w.Protagonist!;
        Assert.Null(w.Aim);
        DynastySystem.Die(w, old.Id);
        var heir = w.Protagonist!; Assert.NotEqual(old.Id, heir.Id);
        tc.EndTurn(); tc.BeginTurn();
        Assert.NotNull(w.Aim); Assert.Equal(heir.Id, w.Aim!.HeadId);
        var g = Goals.For(tc, Content)!;
        Assert.Equal("aim", g.Kind); Assert.Equal(1, g.AimYear);
        Assert.InRange(g.Steps.Count, 3, 4);
        Assert.All(g.Steps, s => { Assert.False(string.IsNullOrWhiteSpace(s.Target)); Assert.DoesNotContain("—", s.Text + s.Stands); Assert.DoesNotContain("(s)", s.Text + s.Stands); });
        Assert.Equal(HouseAims.Order.First(a => HouseAims.Fits(w, heir, w.House(heir.HouseId)!, a)), w.Aim.Id);   // the first that fits, in order
        tc.EndTurn(); tc.BeginTurn();
        Assert.Equal(2, Goals.For(tc, Content)!.AimYear);
    }

    [Fact]
    public void An_aim_met_gives_the_next_and_says_so()
    {
        var tc = Start("the_old_lion"); var w = tc.World;
        DynastySystem.Die(w, w.Protagonist!.Id);
        var p = w.Protagonist!; var house = w.House(p.HouseId)!;
        // money mended: no debt, and the treasury and worth well above what they were
        w.Aim = new HouseAim { Id = HouseAims.Mend, HeadId = p.Id, Since = w.Turn, Base = new() { ["treasury"] = 0, ["wealth"] = 0 } };
        house.Debt = 0; house.Treasury.Credits = Math.Max(house.Treasury.Credits, 100); house.Wealth = Math.Max(house.Wealth, 40);
        Assert.True(HouseAims.For(w, Content, p, house, w.Aim)!.Reached);
        HouseAims.Tick(w, Content);
        Assert.NotEqual(HouseAims.Mend, w.Aim!.Id);
        Assert.Contains(HouseAims.Mend, w.Aim.Done);
        Assert.Equal("Mend the house's money", w.Aim.MetTitle);
        Assert.Contains(w.History, h => h.Text.Contains("mend the house's money"));
        tc.EndTurn(); tc.BeginTurn();
        Assert.Equal("Mend the house's money: done.", Goals.For(tc, Content)!.Was);
        // and an aim the head has met is not given again while another fits
        Assert.NotEqual(HouseAims.Mend, HouseAims.Choose(w, p, house, w.Aim.Done).Id);
    }

    [Fact]
    public void The_aim_that_fits_is_read_from_the_house()
    {
        var man = Start("the_new_man").World; var mp = man.Protagonist!; var mh = man.House(mp.HouseId)!;
        Assert.Equal(HouseAims.Land, HouseAims.Choose(man, mp, mh, Array.Empty<string>()).Id);   // no world of its own
        var lion = Start("the_old_lion").World; var lp = lion.Protagonist!; var lh = lion.House(lp.HouseId)!;
        Assert.False(HouseAims.Fits(lion, lp, lh, HouseAims.Land));
        lh.Debt = 50;
        Assert.Equal(HouseAims.Mend, HouseAims.Choose(lion, lp, lh, Array.Empty<string>()).Id);   // in debt: money first
        Assert.Equal(HouseAims.Grow, HouseAims.Choose(lion, lp, lh, HouseAims.Order.Where(a => a != HouseAims.Grow)).Id);   // and, failing all, a house left greater
    }

    [Fact]
    public void The_ambition_waits_where_it_would_pull_against_the_aim()
    {
        Assert.True(HouseAims.PullsAgainst("amass_a_fortune", "the_new_man"));
        Assert.True(HouseAims.PullsAgainst("amass_a_fortune", HouseAims.Mend));
        Assert.False(HouseAims.PullsAgainst("master_the_senate", "the_new_man"));
        var tc = Start("the_new_man"); var p = tc.World.Protagonist!;
        p.Ambition = "amass_a_fortune";
        var own = Goals.For(tc, Content)!.Own;
        if (own != null) Assert.Contains("waits", own.Stands);   // said as one list: the ambition after the house's steps, waiting on them
    }

    [Fact]
    public void A_save_made_before_posts_and_aims_were_kept_still_loads()
    {
        var tc = Start("the_old_lion"); var w = tc.World; tc.SyncRng();
        var file = System.Text.Json.Nodes.JsonNode.Parse(SaveSystem.Serialize(w))!.AsObject(); var node = file["World"]!.AsObject();
        node.Remove("Aim"); node.Remove("Vacancies");
        foreach (var h in node["Houses"]!.AsObject()) h.Value!.AsObject().Remove("PostOrders");
        var back = SaveSystem.Deserialize(file.ToJsonString());
        Assert.Null(back.Aim); Assert.Empty(back.Vacancies);
        Assert.All(back.Houses.Values, h => Assert.NotNull(h.PostOrders));
    }
}
