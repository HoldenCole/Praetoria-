using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The household at your table (docs/ALIVE_PLAN.md, item 1; docs/HOUSEHOLD.md, "At your table"): what the year did to the spouse,
/// to those taken in and to the head's grown children brings one of them to the head as the year opens, a scene with a choice, and the
/// answer is remembered: a promise is kept or broken by what the house does after, and the one it was made to comes back to say which.</summary>
public class TableTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static TurnController Start(ulong seed = 2)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); return tc;
    }

    /// <summary>A house of the Reach other than the head's, whose head is somebody else.</summary>
    private static House Other(World w, Character me, string not = "") =>
        w.Houses.Values.Where(h => h.Id != me.HouseId && h.Id != not && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { Alive: true } && Goals.WorldsHeld(w, h.Id) > 0)
            .OrderBy(h => h.Id, StringComparer.Ordinal).First();

    /// <summary>The head's spouse, born to another house whose head is not the spouse: the head is married to one if not married already.</summary>
    private static (Character spouse, House home) Spouse(World w, Character me)
    {
        if (DynastySystem.Spouse(w, me) is { } s && TableSystem.HomeId(w, me, s) is { Length: > 0 } hid && w.House(hid) is { } h && Economy.HeadOf(w, h)?.Id != s.Id) return (s, h);
        if (DynastySystem.Spouse(w, me) is { } s2) { var h2 = Other(w, me); s2.BornHouseId = h2.Id; if (s2.HouseId != me.HouseId) s2.HouseId = me.HouseId; return (s2, h2); }
        var home = Other(w, me);
        var match = w.LivingCharacters().Where(c => c.HouseId == home.Id && c.Age >= 18 && c.Sex != me.Sex && w.MarriageOf(c.Id) == null && Economy.HeadOf(w, home)?.Id != c.Id)
            .OrderBy(c => c.Id, StringComparer.Ordinal).First();
        CourtshipSystem.Wed(w, me, match, CourtshipSystem.Arranged, log: false);
        return (match, home);
    }

    /// <summary>A person made for the test, in a house, with a parent if one is named.</summary>
    private static Character Person(World w, string id, House house, int age, string sex = "female", string fatherId = "")
    {
        var c = new Character { Id = id, Name = char.ToUpperInvariant(id[0]) + id[1..].Replace('_', ' ') + " " + house.Name.Replace("House ", ""), HouseId = house.Id, Age = age, Sex = sex, FatherId = fatherId };
        w.Characters[id] = c; if (!house.Members.Contains(id)) house.Members.Add(id); return c;
    }

    private static BriefingItem? Table(IEnumerable<BriefingItem> reports, string id) => reports.FirstOrDefault(b => b.Fired.Def.Id == id);
    private static int Regard(World w, Character from, Character to) => Opinion.Of(w, from.Id, to.Id);

    [Fact]
    public void A_war_on_the_spouses_family_brings_the_spouse_to_the_table_as_the_year_opens()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var (spouse, home) = Spouse(w, me);
        tc.EndTurn();
        w.Wars.RemoveAll(x => x.Between(me.HouseId, home.Id));
        var war = new War { HouseA = me.HouseId, HouseB = home.Id, Since = w.Turn }; w.Wars.Add(war);
        var reports = tc.BeginTurn();
        var scene = Table(reports, "your_war_on_my_family");
        Assert.NotNull(scene);
        Assert.Equal(spouse.Id, scene!.Fired.Binding.All["speaker"]);
        Assert.Equal(Economy.HeadOf(w, home)!.Id, scene.Fired.Binding.All["kin_head"]);
        // the flags it was drawn by are down again: nothing else binds by them
        Assert.DoesNotContain(TableSystem.SpeakerFlag, spouse.Flags);
        Assert.False(w.HasFlag(TableSystem.WarOnTheirs));
        // and the words name the spouse's own family
        string body = Content.Text(scene.Fired.Def.Id)!.BodyOf(scene.Fired.Version);
        Assert.Contains("{speaker.home}", body);
        // it comes once for the war: not again the next year
        tc.Resolve(scene, "the_house_comes_first");
        tc.EndTurn();
        w.PastWars.Remove(war); if (!w.Wars.Contains(war)) w.Wars.Add(war); war.Ended = 0;   // the same war, standing still
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.WarOnTheirs && s.SpeakerId == spouse.Id);
    }

    [Fact]
    public void Blood_shed_by_the_house_in_the_spouses_family_moves_the_spouse_and_brings_them_to_the_table()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var (spouse, home) = Spouse(w, me);
        tc.EndTurn();
        var theirs = Economy.HeadOf(w, home)!;
        var victim = Person(w, "blood_victim", home, 40, "male");
        int before = Regard(w, spouse, me);
        FeudSystem.Blood(w, victim, me.HouseId, me.Id, "battle"); DynastySystem.Die(w, victim.Id, "in battle");
        // the spouse, born to the house, thinks the worse of the head who is held to blame, by half what its own people do
        Assert.Equal(FeudSystem.KinRegard / 2, Regard(w, spouse, me) - before);
        var reports = tc.BeginTurn();
        var scene = Table(reports, "blood_between_your_houses");
        Assert.NotNull(scene);
        Assert.Equal(spouse.Id, scene!.Fired.Binding.All["speaker"]);
        Assert.Equal(victim.Id, scene.Fired.Binding.All["dead"]);
        Assert.Equal(theirs.Id, scene.Fired.Binding.All["kin_head"]);
        tc.Resolve(scene, "sit_with_them");
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.OurBlood);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_promise_made_at_the_table_is_kept_or_broken_by_what_the_war_takes(bool taken)
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var (spouse, home) = Spouse(w, me);
        tc.EndTurn();
        w.Wars.RemoveAll(x => x.Between(me.HouseId, home.Id));
        var war = new War { HouseA = me.HouseId, HouseB = home.Id, Since = w.Turn }; w.Wars.Add(war);
        var scene = Table(tc.BeginTurn(), "your_war_on_my_family")!;
        int before = Regard(w, spouse, me);
        Assert.True(tc.Resolve(scene, "promise_they_lose_nothing"));
        Assert.Contains(TableSystem.PromisedFlag, spouse.Flags);
        Assert.True(Regard(w, spouse, me) > before);
        Assert.Contains(w.History, l => l.Text.Contains("promised", StringComparison.Ordinal) && l.Text.Contains(home.Name, StringComparison.Ordinal));
        // the war ends, with or without a world of theirs taken
        tc.EndTurn();
        var ended = w.Wars.Concat(w.PastWars).Last(x => x.Between(me.HouseId, home.Id) && x.Since == war.Since);
        if (w.Wars.Remove(ended)) w.PastWars.Add(ended);
        ended.Ended = w.Turn; ended.Ending = "made peace";
        if (taken) ended.Years.Add(new WarYear { Turn = w.Turn, Changed = { new WarChange { HoldingId = "h", Name = "Somewhere", FromId = home.Id, ToId = me.HouseId } } });
        var next = tc.BeginTurn();
        var settled = Table(next, taken ? "the_promise_broken" : "the_promise_kept");
        Assert.NotNull(settled);
        Assert.Null(Table(next, taken ? "the_promise_kept" : "the_promise_broken"));
        Assert.Equal(spouse.Id, settled!.Fired.Binding.All["speaker"]);
        Assert.DoesNotContain(TableSystem.PromisedFlag, spouse.Flags);   // settled: it does not come again
        Assert.True(taken || Regard(w, spouse, me) > 80, $"{Regard(w, spouse, me)}"); w.Relationship(spouse.Id, me.Id).Disposition = 40;   // a promise kept can bring a regard to its height, where nothing more shows
        int now = Regard(w, spouse, me);
        Assert.True(tc.Resolve(settled, taken ? "own_it" : "it_was_for_you"));
        Assert.True(taken ? Regard(w, spouse, me) < now : Regard(w, spouse, me) > now);
        tc.EndTurn(); Assert.Null(Table(tc.BeginTurn(), taken ? "the_promise_broken" : "the_promise_kept"));
    }

    [Fact]
    public void A_wards_father_dead_far_away_brings_the_ward_to_the_table()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!;
        var from = Other(w, me);
        var father = Person(w, "table_father", from, 50, "male");
        var ward = Person(w, "table_ward", from, 12, "female", father.Id);
        HouseholdSystem.TakeIn(w, me, ward, HouseholdSystem.Ward);
        Assert.True(HouseholdSystem.IsFound(ward));
        tc.EndTurn();
        DynastySystem.Die(w, father.Id);
        var reports = tc.BeginTurn();
        var scene = Table(reports, "a_parent_lost_far_from_home");
        Assert.NotNull(scene);
        Assert.Equal(ward.Id, scene!.Fired.Binding.All["speaker"]);
        Assert.Equal(father.Id, scene.Fired.Binding.All["dead"]);
        Assert.False(w.HasFlag(TableSystem.DeadMark + ":" + father.Id));
        int before = Regard(w, ward, me);
        Assert.True(tc.Resolve(scene, "keep_them_here"));
        Assert.True(Regard(w, ward, me) < before);
        tc.EndTurn(); Assert.Null(Table(tc.BeginTurn(), "a_parent_lost_far_from_home"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_house_a_companion_came_from_losing_its_last_world_brings_them_to_the_table(bool byUs)
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!;
        var home = Other(w, me);
        var companion = Person(w, "table_companion", home, 30);
        HouseholdSystem.TakeIn(w, me, companion, HouseholdSystem.Companion);
        var taker = byUs ? w.House(me.HouseId)! : Other(w, me, home.Id);
        tc.EndTurn();
        var holdings = w.HoldingsOf(home.Id).ToList();
        foreach (var h in holdings) { h.FormerOwnerId = home.Id; h.OwnerId = taker.Id; }
        var war = new War { HouseA = taker.Id, HouseB = home.Id, Since = w.Turn - 1 };
        war.Years.Add(new WarYear { Turn = w.Turn, Changed = { new WarChange { HoldingId = holdings.Last().Id, Name = holdings.Last().Name, FromId = home.Id, ToId = taker.Id, Last = true } } });
        w.PastWars.Add(war); war.Ended = w.Turn;
        var reports = tc.BeginTurn();
        var scene = Table(reports, byUs ? "we_took_their_last_world" : "the_house_they_came_from_falls");
        Assert.NotNull(scene);
        Assert.Equal(companion.Id, scene!.Fired.Binding.All["speaker"]);
        if (!byUs) Assert.Equal(Economy.HeadOf(w, taker)!.Id, scene.Fired.Binding.All["taker"]);
        tc.EndTurn(); Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag is TableSystem.TheirsFell or TableSystem.WeTookTheirLast);
    }

    [Fact]
    public void A_grown_child_passed_over_at_a_younger_ones_wedding_comes_and_a_promised_match_is_remembered()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        Character Child(string id, int age) { var c = new Character { Id = id, Name = id + " " + house.Name.Replace("House ", ""), HouseId = house.Id, Age = age, Sex = "female", FatherId = me.Sex == "male" ? me.Id : "", MotherId = me.Sex == "male" ? "" : me.Id }; w.Characters[id] = c; house.Members.Add(id); return c; }
        var elder = Child("table_elder", 24); var younger = Child("table_younger", 20);
        tc.EndTurn();
        var groom = w.LivingCharacters().Where(c => c.HouseId != house.Id && !World.Outsider(c.HouseId) && c.Sex == "male" && c.Age >= 18 && w.MarriageOf(c.Id) == null).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        CourtshipSystem.Wed(w, younger, groom, CourtshipSystem.Arranged, log: false);
        w.Turn++;   // as the next year opens
        var scenes = TableSystem.Scenes(w);
        var s = scenes.Single(x => x.Flag == TableSystem.SiblingWed && x.SpeakerId == elder.Id);
        Assert.Equal(younger.Id, s.AboutId);
        Assert.DoesNotContain(scenes, x => x.Flag == TableSystem.SiblingWed && x.SpeakerId == younger.Id);   // the married one is not passed over
        // a match promised: dated as the next year opens, and overdue after three years unmade
        elder.Flags.Add(TableSystem.MatchPromisedFlag); elder.Flags.Add(s.Mark);
        TableSystem.DatePromises(w);
        Assert.Contains("table_match_since:" + w.Turn, elder.Flags);
        Assert.DoesNotContain(TableSystem.Scenes(w), x => x.Flag == TableSystem.MatchNeverMade);
        w.Turn += TableSystem.MatchYears;
        Assert.Contains(TableSystem.Scenes(w), x => x.Flag == TableSystem.MatchNeverMade && x.SpeakerId == elder.Id);
        // and a match made is the promise kept: let go, and remembered kindly
        var other = w.LivingCharacters().Where(c => c.HouseId != house.Id && !World.Outsider(c.HouseId) && c.Sex == "male" && c.Age >= 18 && w.MarriageOf(c.Id) == null).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        int before = Regard(w, elder, me);
        CourtshipSystem.Wed(w, elder, other, CourtshipSystem.Arranged, log: false);
        TableSystem.DatePromises(w);
        Assert.DoesNotContain(TableSystem.MatchPromisedFlag, elder.Flags);
        Assert.True(Regard(w, elder, me) > before);
    }

    [Fact]
    public void The_spouse_thinks_less_of_the_head_each_year_of_war_on_their_family_and_only_once_a_year()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var (spouse, home) = Spouse(w, me);
        w.Wars.RemoveAll(x => x.Between(me.HouseId, home.Id));
        w.Wars.Add(new War { HouseA = me.HouseId, HouseB = home.Id, Since = w.Turn });
        w.WorldCounters.Remove("table:drift");
        int before = Regard(w, spouse, me);
        TableSystem.Drift(w); TableSystem.Drift(w);
        Assert.Equal(before - TableSystem.DriftAtWar, Regard(w, spouse, me));
        w.Turn++; TableSystem.Drift(w);
        Assert.Equal(before - 2 * TableSystem.DriftAtWar, Regard(w, spouse, me));
        // at peace, nothing
        w.Wars.RemoveAll(x => x.Between(me.HouseId, home.Id)); w.Turn++; TableSystem.Drift(w);
        Assert.Equal(before - 2 * TableSystem.DriftAtWar, Regard(w, spouse, me));
    }

    [Fact]
    public void One_scene_a_year_at_most_and_none_in_the_first()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var (spouse, home) = Spouse(w, me);
        tc.EndTurn();
        w.Wars.RemoveAll(x => x.Between(me.HouseId, home.Id));
        w.Wars.Add(new War { HouseA = me.HouseId, HouseB = home.Id, Since = w.Turn });
        var from = Other(w, me, home.Id);
        var father = Person(w, "table_father", from, 50, "male");
        var ward = Person(w, "table_ward", from, 12, "female", father.Id);
        HouseholdSystem.TakeIn(w, me, ward, HouseholdSystem.Ward);
        DynastySystem.Die(w, father.Id);
        w.Turn++; Assert.True(TableSystem.Scenes(w).Count >= 2); w.Turn--;
        var reports = tc.BeginTurn();
        var table = Content.Events.Where(e => e.Conditions.OfType<Praetoria.Core.Events.WorldFlagCondition>().Any(c => c.Flag.StartsWith("table_", StringComparison.Ordinal))).Select(e => e.Id).ToHashSet();
        Assert.Single(reports, b => table.Contains(b.Fired.Def.Id));
        // the first year has none
        var w1 = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 3);
        Assert.Empty(TableSystem.Scenes(w1));
    }

    [Fact]
    public void A_war_the_house_begins_brings_the_spouse_to_the_table_once()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var (spouse, home) = Spouse(w, me);
        var foe = Other(w, me, home.Id);
        tc.EndTurn();
        w.Wars.RemoveAll(x => x.Involves(me.HouseId));
        w.Wars.Add(new War { HouseA = me.HouseId, HouseB = foe.Id, Since = w.Turn + 1, BegunAtTurn = true });
        var scene = Table(tc.BeginTurn(), "the_war_at_table");
        Assert.NotNull(scene);
        Assert.Equal(spouse.Id, scene!.Fired.Binding.All["speaker"]);
        Assert.Equal(Economy.HeadOf(w, foe)!.Id, scene.Fired.Binding.All["foe_head"]);
        tc.EndTurn(); w.Turn++;
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.WarBegun);
        w.Turn--;
        // a war the Reach sent the house to is not a war it chose: nobody asks why at the table
        var w2 = Start(4).World; var me2 = w2.Protagonist!; Spouse(w2, me2);
        w2.Wars.RemoveAll(x => x.Involves(me2.HouseId));
        w2.Wars.Add(new War { HouseA = me2.HouseId, HouseB = Other(w2, me2).Id, Since = 2, Sent = true }); w2.Turn = 2;
        Assert.DoesNotContain(TableSystem.Scenes(w2), s => s.Flag == TableSystem.WarBegun);
    }

    [Fact]
    public void A_child_of_the_head_dead_brings_the_other_parent_to_the_table_before_anything_else()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!; var (spouse, home) = Spouse(w, me);
        var child = Person(w, "table_child", house, 19, "male");
        if (me.Sex == "male") { child.FatherId = me.Id; child.MotherId = spouse.Id; } else { child.MotherId = me.Id; child.FatherId = spouse.Id; }
        tc.EndTurn();
        w.Wars.RemoveAll(x => x.Between(me.HouseId, home.Id));
        w.Wars.Add(new War { HouseA = me.HouseId, HouseB = home.Id, Since = w.Turn });   // the war on the spouse's family waits a year
        DynastySystem.Die(w, child.Id);
        var reports = tc.BeginTurn();
        Assert.Contains(reports, r => r.Fired.Def.Id == Praetoria.Core.Events.EventEngine.FuneralReport);   // and the burial beside it, the same year (the Old Lion playthrough of 2026-12-17)
        var scene = Table(reports, "the_empty_chair");
        Assert.NotNull(scene);
        Assert.Equal(spouse.Id, scene!.Fired.Binding.All["speaker"]);
        Assert.Equal(child.Id, scene.Fired.Binding.All["dead"]);
        Assert.Null(Table(reports, "your_war_on_my_family"));
        // and the war on the family comes the year after
        tc.EndTurn(); Assert.NotNull(Table(tc.BeginTurn(), "your_war_on_my_family"));
    }

    [Fact]
    public void One_of_the_household_gone_cold_comes_to_have_it_out_and_names_the_cause_and_not_again_for_years()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var kin = Person(w, "table_kin", house, 30, "male");
        foreach (var c in TableSystem.Household(w, me).Where(c => c.Id != kin.Id)) RegardBook.Set(w, c.Id, me.Id, 0, RegardBook.Family);   // nobody else cold, or warm
        RegardBook.Move(w, kin, me, -40, RegardBook.PassedOver, "the seat");
        tc.EndTurn();
        var scene = Table(tc.BeginTurn(), "something_between_you");
        Assert.NotNull(scene);
        Assert.Equal(kin.Id, scene!.Fired.Binding.All["speaker"]);
        Assert.Equal("the line, and where you put it", TableSystem.Why(w, kin.Id, me.Id, true));
        Assert.True(tc.Resolve(scene, "who_is_head"));
        tc.EndTurn(); w.Turn++;
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.Cold && s.SpeakerId == kin.Id);
        // nor anyone else of the house for a few years: then another may come
        var other = Person(w, "table_other", house, 28, "female");
        RegardBook.Move(w, other, w.Protagonist!, -60, RegardBook.Household, "wages");
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.Cold);
        w.Turn += TableSystem.Spacing;
        Assert.Contains(TableSystem.Scenes(w), s => s.Flag == TableSystem.Cold && s.SpeakerId == other.Id);
        w.Turn += TableSystem.ColdYears;
        other.Flags.Add("table_cold:" + w.Turn);
        Assert.Contains(TableSystem.Scenes(w), s => s.Flag == TableSystem.Cold && s.SpeakerId == kin.Id);
    }

    [Fact]
    public void One_of_the_household_grown_warm_comes_once_in_a_life_and_the_war_on_a_spouses_family_is_named()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var kin = Person(w, "table_kin", house, 30, "male");
        foreach (var c in TableSystem.Household(w, me).Where(c => c.Id != kin.Id)) RegardBook.Set(w, c.Id, me.Id, 0, RegardBook.Family);
        RegardBook.Move(w, kin, me, 70, RegardBook.Ambition, "a word spoken");
        tc.EndTurn();
        var scene = Table(tc.BeginTurn(), "one_who_stands_by_you");
        Assert.NotNull(scene);
        Assert.Equal("what was wanted, and how you helped", TableSystem.Why(w, kin.Id, me.Id, false));
        tc.EndTurn(); w.Turn++;
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.Warm && s.SpeakerId == kin.Id);
        // the spouse's grievance, while the house makes war on the spouse's family, is that war by name
        var head = w.Protagonist!; var (spouse, home) = Spouse(w, head);
        RegardBook.Move(w, spouse, head, -80, RegardBook.Kin, "the war with " + home.Name);   // the spouse's largest grievance (the start's head lives on now: DynastySystem.OpeningSpared)
        Assert.Equal("the war with " + home.Name, TableSystem.Why(w, spouse.Id, head.Id, true));
        // and the warmth from before the story began, said for who the spouse is (the Fallen House run: "the years before you were head")
        RegardBook.Set(w, spouse.Id, head.Id, 60, RegardBook.Start);
        Assert.Equal("what the two of you have been to each other since the day you married", TableSystem.Why(w, spouse.Id, head.Id, false));
        // one sworn to the house is grateful for the oath and the service before it (the Risen Officer run)
        var sworn = new Character { Id = "t_sworn", Name = "Dorn Test", HouseId = head.HouseId, Age = 30, Sex = "male" };
        sworn.Flags.Add(DynastySystem.SwornInChar); w.Characters[sworn.Id] = sworn; w.House(head.HouseId)!.Members.Add(sworn.Id);
        RegardBook.Set(w, sworn.Id, head.Id, 60, RegardBook.Start);
        Assert.Equal("the oath he swore to your name after years of service at your side", TableSystem.Why(w, sworn.Id, head.Id, false));
        // kin with no parents on record are grateful for what they are to the head, not for "the years before you were head" (the Fallen
        // House and Circling Heir playthroughs, 2026-12-18: a younger sister, and a kinswoman of the house)
        var cousin = new Character { Id = "t_cousin", Name = "Vera Test", HouseId = head.HouseId, Age = 30, Sex = "female" };
        w.Characters[cousin.Id] = cousin; w.House(head.HouseId)!.Members.Add(cousin.Id);
        RegardBook.Set(w, cousin.Id, head.Id, 60, RegardBook.Start);
        Assert.Equal("being of your blood and your house, and how you have carried both since they came to you", TableSystem.Why(w, cousin.Id, head.Id, false));
        var stranger = new Character { Id = "t_stranger", Name = "Odo Test", HouseId = "nowhere", Age = 40, Sex = "male" }; w.Characters[stranger.Id] = stranger;
        RegardBook.Set(w, stranger.Id, head.Id, 60, RegardBook.Start);
        Assert.Equal("the years he has given the house, before you were head and since", TableSystem.Why(w, stranger.Id, head.Id, false));
    }

    [Fact]
    public void A_year_at_war_with_no_battle_is_not_a_quiet_year_and_a_merge_is_said_by_the_fleets_names()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var foe = Other(w, me);
        tc.EndTurn(); tc.BeginTurn(); tc.EndTurn(); tc.BeginTurn();   // year 3 is running: year 2 is written
        w.Wars.RemoveAll(x => x.Involves(me.HouseId));
        var war = new War { HouseA = me.HouseId, HouseB = foe.Id, Since = 1 }; war.Years.Add(new WarYear { Turn = 3 }); w.Wars.Add(war);
        var page = ChronicleBook.Year(w, Content, 2);
        Assert.NotEqual(ChronicleBook.Quiet, page.Text);
        Assert.Contains("at war with " + foe.Name, page.Text);
        // a storm is told as a storm
        war.Years[0].Events.Add(new WarEvent { Kind = "storm", Turn = 3, Place = "Cinder Gate", By = me.HouseId, Carried = true });
        Assert.Contains("stormed Cinder Gate, and carried it", ChronicleBook.Year(w, Content, 2).Text);
        // the fleet folded away is said by its name, before and after
        var mine = w.Fleets.Values.Where(f => f.OwnerId == me.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        if (mine.Count >= 2)
        {
            var cmd = new Praetoria.Core.Commands.MergeFleetsCommand(me.Id, mine[1].Id, mine[0].Id);
            Assert.Equal($"merge {mine[1].Name} into {mine[0].Name}", cmd.Said(w));
        }
    }

    [Fact]
    public void Every_table_scene_is_drawn_as_a_moment_has_words_and_offers_at_least_two_answers()
    {
        var flags = new[] { TableSystem.Cold, TableSystem.Warm, TableSystem.ChildDied, TableSystem.WarBegun, TableSystem.WarOnTheirs, TableSystem.PromiseBroken, TableSystem.PromiseKept, TableSystem.TheirsFell, TableSystem.WeTookTheirLast, TableSystem.ParentDied, TableSystem.SiblingWed, TableSystem.MatchNeverMade };
        foreach (var flag in flags)
        {
            var def = Content.Events.Single(e => e.Conditions.OfType<Praetoria.Core.Events.WorldFlagCondition>().Any(c => c.Flag == flag && c.Value));
            Assert.True(def.Moment, def.Id);
            Assert.Equal(0, def.WaitYears);
            Assert.True(def.Choices.Count >= 2, def.Id);
            var text = Content.Text(def.Id); Assert.NotNull(text);
            foreach (var c in def.Choices) Assert.False(string.IsNullOrEmpty(text!.ChoiceOf(c.Id, 0)), def.Id + ":" + c.Id);
        }
    }
}
