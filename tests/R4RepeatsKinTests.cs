using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 4 of the playtests, the family player's and the veteran's reports: words that know who is kin, and lines that do not
/// come back the same. A deed of an office is written once in a life; a rival's notes go round; what is said of the dead is in the past;
/// kin do not slight kin as strangers, nor close kin at all; one who left the house is told in the year he went; a consul who knew you is
/// not said to have hardly known your name; the great who were friends are mourned as friends; the ward letters, the gallery and the
/// promotion asks vary; the tubes loaded load the fleets; and the orders say themselves in words.</summary>
public class R4RepeatsKinTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, House house, Character me) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static List<House> Others(World w, House mine) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, string sex = "male", int age = 40)
    {
        var c = new Character { Id = id, Name = (sex == "female" ? "Livia " : "Gaius ") + id.Replace("_", ""), HouseId = h.Id, Age = age, Sex = sex };
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Plain(string s)
    {
        Assert.DoesNotContain("—", s); Assert.DoesNotContain("–", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotContain("  ", s);
    }

    [Fact]
    public void R7_A_deed_of_an_office_is_written_once_in_a_life_even_when_the_life_had_no_record_yet()
    {
        var (w, _, house, _) = Start(); var kin = Person(w, house, "desk_kin"); kin.Life = null;
        Assert.True(LifeSystem.FirstTime(w, kin, "desk")); Assert.False(LifeSystem.FirstTime(w, kin, "desk"));
        var stranger = Person(w, Others(w, house)[0], "desk_stranger"); Assert.False(LifeSystem.FirstTime(w, stranger, "desk"));   // a life not kept is not marked
    }

    [Fact]
    public void R1_Another_houses_commander_changing_places_is_not_written_in_the_chronicle()
    {
        var (w, _, house, me) = Start(); var other = Others(w, house)[0]; var head = Economy.HeadOf(w, other)!;
        int before = w.History.Count; var ctx = new CommandContext(w, WorldBuilder.RngFor(w));
        new SetCommandStyleCommand(head.Id, head.Id, SetCommandStyleCommand.StyleOf(head) == "front" ? "none" : "front").Execute(ctx);
        Assert.Equal(before, w.History.Count);
        new SetCommandStyleCommand(me.Id, me.Id, SetCommandStyleCommand.StyleOf(me) == "front" ? "none" : "front").Execute(ctx);
        Assert.Equal(before + 1, w.History.Count);
    }

    [Fact]
    public void R8_A_rival_does_not_say_the_same_thing_twice_within_as_many_years_as_there_are_lines()
    {
        var (w, _, house, _) = Start(); var rival = Economy.HeadOf(w, Others(w, house)[0])!;
        foreach (var occasion in new[] { RivalWords.War, RivalWords.Censure, RivalWords.Suit })
        {
            int n = RivalWords.Lines[occasion].Length; var said = new List<string>();
            for (int y = 10; y < 10 + n; y++) { w.Turn = y; string s = RivalWords.Say(w, rival, occasion); Plain(s); said.Add(s); }
            Assert.Equal(n, said.Distinct().Count());
        }
    }

    [Fact]
    public void W34_What_is_said_of_the_dead_is_said_in_the_past()
    {
        Assert.Equal("Rowena Thalen wanted Highmarch for her house.", MomentWords.Past("Rowena Thalen wants Highmarch for her house."));
        Assert.Equal("Marcus never forgot your slight in year 4.", MomentWords.Past("Marcus has not forgotten your slight in year 4."));
        Assert.Equal("who resented your house's rise", MomentWords.Past("who resents your house's rise"));
        Assert.Equal("Hasan thought ill of his own house.", MomentWords.Past("Hasan thinks ill of his own house."));   // whole words only
    }

    [Fact]
    public void W14_W43_W35_Kin_do_not_slight_kin_as_strangers_and_close_kin_do_not_slight_at_all()
    {
        var (w, _, house, me) = Start(); var cousin = Person(w, house, "slight_cousin");
        int clerk = Enumerable.Range(0, RegardDeeds.Pool.Length).First(i => RegardDeeds.Pool[i].Deed.Contains("a clerk's child"));
        int games = Enumerable.Range(0, RegardDeeds.Pool.Length).First(i => RegardDeeds.Pool[i].Deed.Contains("cut {to} dead"));
        Assert.True(RegardDeeds.Kin(w, cousin, me)); Assert.False(RegardDeeds.Fits(w, clerk, cousin, me)); Assert.False(RegardDeeds.Fits(w, games, cousin, me));
        // one who left for another house is still of the blood: born of it
        var gone = Person(w, Others(w, house)[0], "slight_gone"); gone.BornHouseId = house.Id;
        Assert.True(RegardDeeds.Kin(w, gone, me)); Assert.False(RegardDeeds.Fits(w, clerk, gone, me));
        var stranger = Economy.HeadOf(w, Others(w, house)[1])!; Assert.False(RegardDeeds.Kin(w, stranger, me)); Assert.True(RegardDeeds.Fits(w, clerk, stranger, me));
        // a son does not slight his mother at all
        var son = Person(w, Others(w, house)[0], "slight_son"); son.MotherId = me.Sex == "female" ? me.Id : ""; son.FatherId = me.Sex == "female" ? "" : me.Id;
        Assert.True(RegardDeeds.CloseKin(w, son, me)); Assert.False(RegardDeeds.CloseKin(w, stranger, me));
    }

    [Fact]
    public void W25_W13_One_who_leaves_the_house_is_told_in_the_year_he_went_and_takes_no_mentor_card_with_him()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var bastien = w.Char("bastien_castellan")!; bastien.Flags.Add(HouseholdSystem.FoundMentorChar);
        var fam = new FamilySystem(); for (int i = 0; i < 31 && bastien.HouseId == "castellan"; i++) fam.Tick(w);
        Assert.Equal("oriel", bastien.HouseId);
        Assert.Contains(FamilySystem.LeftYourHouseChar, bastien.Flags); Assert.DoesNotContain(HouseholdSystem.FoundMentorChar, bastien.Flags);
        Assert.True(w.HasFlag(FamilySystem.KinDefectedFlag)); Assert.Equal(w.Turn, w.Counter("mark:" + FamilySystem.KinDefectedFlag));
        // the card binds the one who left this house, not anyone who ever left any house
        Assert.Contains(Content.Event("the_kin_who_left")!.Roles.Single(r => r.Name == "traitor").Constraints, c => c is CharFlagCondition f && f.Flag == FamilySystem.LeftYourHouseChar);
    }

    [Fact]
    public void R9_W32_A_consul_who_knew_you_is_not_said_to_have_hardly_known_your_name_and_a_friend_is_mourned_as_one()
    {
        var (w, _, house, me) = Start(); var other = Others(w, house)[0];
        var dead = Person(w, other, "fallen_knew"); var next = Person(w, other, "fallen_after", "female");
        string said = YearMoments.FallenWhy(w, dead, next, 5, 0, YearMoments.AsConsul); Plain(said);
        Assert.StartsWith("He knew you, and thought a little better of you than of most.", said); Assert.DoesNotContain("hardly knew", said);
        Assert.Contains($"{next.Name} hardly knows your name.", said);
    }

    [Fact]
    public void R12_R11_The_ward_letters_and_the_gallery_do_not_come_back_in_the_same_words()
    {
        var (w, _, house, me) = Start(); var other = Others(w, house)[0];
        var letters = Enumerable.Range(0, 12).Select(i => Questions.DoorSays(w, me, Person(w, other, "ward_" + i, i % 2 == 0 ? "male" : "female", 12), other, true, "ward")).ToList();
        foreach (var l in letters) { Plain(l); Assert.DoesNotContain("steward", l); }
        Assert.True(letters.Select(l => l[(l.IndexOf('“'))..l.IndexOf('”')]).Distinct().Count() >= 3);
        Assert.True(letters.Count(l => l.Contains("one trunk")) < letters.Count);
    }

    [Fact]
    public void W32_Loading_the_tubes_loads_the_fleets_at_home_and_says_so()
    {
        var (w, _, house, me) = Start();
        var home = w.Fleets.Values.Where(f => f.OwnerId == house.Id).ToList(); Assert.NotEmpty(home);
        foreach (var f in home) f.Loadout = "guns";
        var atHome = LoadTorpedoesEffect.Loads(w, house.Id); Assert.NotEmpty(atHome);
        var ctx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        new LoadTorpedoesEffect("self").Apply(ctx);
        Assert.All(atHome, f => Assert.Equal("torpedoes", f.Loadout));
        var load = Content.Event("the_torpedo_run")!.Choices.Single(c => c.Id == "load_the_tubes");
        Assert.Contains(load.Effects, e => e is LoadTorpedoesEffect); Assert.DoesNotContain(load.Effects, e => e is AdjustCounterEffect { Key: "war_score_bonus" });
    }

    [Fact]
    public void B2_I3_Orders_say_themselves_by_name()
    {
        var (w, _, house, me) = Start();
        var world = w.HoldingsOf(house.Id).First(x => x.IsPlanet); var kin = Person(w, house, "posted_kin");
        string said = new AppointGovernorCommand(me.Id, world.Id, kin.Id).Said(w);
        Assert.Equal($"name {kin.Name} governor of {world.Name}", said);
        var law = Content.Policies.Laws.First(l => l.Options.Count > 1); var opt = law.Options[1];
        Assert.Equal($"set {law.Name} to {opt.Name}", new EnactLawCommand(me.Id, law.Id, opt.Id, Content.Policies).Said(w));
    }

    [Fact]
    public void W40_The_elder_names_both_who_quarrelled_and_is_named_on_the_card()
    {
        var text = Content.Text("the_elder_makes_peace")!;
        Assert.Contains("{other.who}", text.Body); Assert.Contains("{elder.Who}", text.Body); Assert.DoesNotContain("The old head", text.Body);
        var roles = Content.Event("the_elder_makes_peace")!.Roles.Select(r => r.Name).ToList();
        Assert.Contains("elder", roles); Assert.Contains("other", roles);
    }

    [Fact]
    public void W25_A_friend_who_is_buried_is_named_on_the_card()
    {
        var (w, _, house, me) = Start(); var friend = Person(w, Others(w, house)[0], "buried_friend");
        me.Life ??= new Life(); me.Life.Friends[friend.Id] = w.Turn - LifeSystem.OldTieYears - 2;
        friend.Alive = false; LifeSystem.Died(w, friend);
        Assert.True(w.HasFlag(LifeSystem.FriendDiedFlag)); Assert.Contains(LifeSystem.FriendDiedFlag + ":" + friend.Id, w.WorldFlags);
        var def = Content.Event("a_friend_is_buried")!; var b = Binder.TryBind(def, w, TestContent.Rng());
        Assert.NotNull(b); Assert.Equal(friend.Id, b!.Resolve("friend"));
        var body = Content.Text("a_friend_is_buried")!.Body; Assert.Contains("{friend.name}", body); Assert.DoesNotContain("steward", body);
    }

    [Fact]
    public void W4_W29_W23_A_house_with_no_fleet_is_not_told_of_its_fleets_and_nothing_free_is_said_to_be_bought()
    {
        var (w, tc, house, _) = Start(); var other = Others(w, house)[0];
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id).ToList()) w.Fleets.Remove(f.Id);
        tc.Dealings.Threat(w, other, house);
        var told = w.News.Last(n => n.Text.Contains("lets you understand")).Text;
        Assert.Contains("a house with none", told); Assert.DoesNotContain("to yours", told);
        var envoy = Content.Text("the_envoy_of_peace")!.Body; Assert.DoesNotContain("aboard", envoy); Assert.DoesNotContain("cabin", envoy); Assert.DoesNotContain("hulls lost", envoy);
        var archive = Content.Events.Single(x => x.Choices.Any(c => c.Id == "take_the_archive"));
        var log = archive.Choices.Single(c => c.Id == "take_the_archive").Effects.OfType<LogEffect>().Single();
        Assert.DoesNotContain("bought", log.Text);
    }

    [Fact]
    public void W5_No_two_who_offer_for_the_court_share_a_given_name()
    {
        var (w, _, house, _) = Start();
        for (int year = 0; year < 3; year++)
        {
            w.Turn += CourtSystem.OffersChangeEvery;
            var given = CourtSystem.Positions.SelectMany(r => CourtSystem.Offers(w, Content.Names, house, r)).Select(o => o.Name[..o.Name.IndexOf(' ')]).ToList();
            Assert.Equal(CourtSystem.Positions.Length * CourtSystem.OffersEach, given.Count); Assert.Equal(given.Count, given.Distinct().Count());
        }
    }

    [Fact]
    public void R3_The_agents_kept_home_are_told_in_one_line_for_the_year()
    {
        var (w, tc, house, me) = Start(); w.PoolsFor(me.Id).Agents = 5; var ctx = new CommandContext(w, WorldBuilder.RngFor(w));
        for (int i = 0; i < 2; i++) Assert.True(tc.Executor.TryExecute(new SchemeCommand(me.Id, SchemeCommand.Guard, house.Id), ctx));
        var told = w.NewsNow().Where(n => n.Text.Contains("kept home this year")).ToList();
        Assert.Single(told); Assert.StartsWith("2 agents kept home", told[0].Text);
    }

    /// <summary>A capital token ("{speaker.Who}", "{kin.His}") opens a sentence or a title, never the middle of one (the Old Lion playthrough
    /// of 2026-12-17: "The wedding of Your son Pell is done, the guests have gone, and Your daughter and heir Tamsin has stayed behind").</summary>
    [Fact]
    public void No_capital_token_stands_in_the_middle_of_a_sentence()
    {
        var mid = new System.Text.RegularExpressions.Regex(@"[a-z,;:] \{[a-z_]+\.(Who|Rel|He|Him|His|Hers|Himself)\}");
        var found = new List<string>();
        foreach (var file in Directory.EnumerateFiles(ContentLocator.FindContentDir(), "*.json", SearchOption.AllDirectories))
            foreach (var line in File.ReadLines(file))
                if (!line.TrimStart().StartsWith("\"title\"", StringComparison.Ordinal) && mid.Match(line) is { Success: true } m)
                    found.Add($"{Path.GetFileName(file)}: …{m.Value}…");
        Assert.Empty(found);
    }
}
