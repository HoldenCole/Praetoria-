using System.Text.Json.Nodes;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Why someone thinks of you as they do (docs/QOL_PLAYTEST.md, item 12): every rule that moves a regard notes its cause, the
/// notes of a pair add up to the figure, a save from before the notes says "Earlier, not recorded", and a regard handed down says when
/// it is gone.</summary>
public class RegardBookTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Lion(int seed = 7) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
    private static int Regard(World w, string from, string to) => w.GetRelationship(from, to)?.Disposition ?? 0;
    private static void Play(TurnController tc, int years)
    {
        for (int t = 0; t < years && !tc.World.IsDynastyDead; t++)
        {
            foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); }
            tc.EndTurn();
            AddsUp(tc.World, $"year {tc.World.Turn}");
        }
    }
    /// <summary>Every noted regard adds up to its figure, and every breakdown of a regard held of someone of the house does.</summary>
    private static void AddsUp(World w, string when)
    {
        foreach (var g in w.RegardNotes.GroupBy(n => (n.FromId, n.ToId)))
            Assert.True(RegardBook.Unnoted(w, g.Key.FromId, g.Key.ToId) == 0,
                $"{when}: {g.Key.FromId} of {g.Key.ToId} is {Regard(w, g.Key.FromId, g.Key.ToId)} but its notes make {g.Sum(n => n.Amount)} ({string.Join(", ", g.Select(n => n.Cause + " " + n.Amount))})");
        var home = w.Protagonist?.HouseId;
        foreach (var r in w.Relationships.Where(r => r.Disposition != 0 && w.Char(r.ToId) is { Alive: true } to && to.HouseId == home))
            Assert.Equal(r.Disposition, RegardWhy.Of(w, r.FromId, r.ToId, Content).Sum(l => l.Amount));
    }

    [Fact]
    public void Twenty_years_of_a_game_leave_every_noted_regard_adding_up_to_its_figure()
    {
        var w = Lion(); var tc = new TurnController(w, Content);
        Assert.Contains(w.RegardNotes, n => n.Cause == RegardBook.Start);
        Play(tc, 20);
        Assert.Contains(w.RegardNotes, n => n.Cause is not (RegardBook.Start or RegardBook.Earlier));
        // the notes go into a save and come out of it whole
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        Assert.Equal(w.RegardNotes.Count, back.RegardNotes.Count);
        AddsUp(back, "after loading");
        Assert.All(back.RegardNotes, n => Assert.True(back.Char(n.FromId)?.Alive == true && back.Char(n.ToId)?.Alive == true, "the notes of the dead are let go"));
    }

    [Fact]
    public void A_save_from_before_the_notes_loads_and_says_earlier_not_recorded()
    {
        var w = Lion(); var me = w.Protagonist!;
        var other = w.LivingCharacters().First(c => c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && c.HouseId.Length > 0);
        w.Relationship(other.Id, me.Id).Disposition = -40; w.Turn = 5;   // saved in the middle of a game
        // a save written before the book was kept has no notes at all
        var node = JsonNode.Parse(SaveSystem.Serialize(w))!; Strip(node, nameof(World.RegardNotes));
        Assert.DoesNotContain(nameof(World.RegardNotes), node.ToJsonString());
        var old = SaveSystem.Deserialize(node.ToJsonString());
        Assert.Empty(old.RegardNotes);
        var line = Assert.Single(RegardWhy.Of(old, other.Id, me.Id, Content));
        Assert.Equal(RegardBook.Earlier, line.Cause); Assert.Equal("Earlier, not recorded", line.Text); Assert.Equal(-40, line.Amount);
        Assert.Equal("−40 · Earlier, not recorded", RegardWhy.Tip(old, other.Id, me.Id, Content));
        // once something moves it, what stood before is kept as one note and the new cause beside it
        new TurnController(old, Content);   // a loaded game does not note the start again
        Assert.DoesNotContain(old.RegardNotes, n => n.Cause == RegardBook.Start);
        RegardBook.Move(old, other.Id, me.Id, 10, RegardBook.Visit);
        var lines = RegardWhy.Of(old, other.Id, me.Id, Content);
        Assert.Equal(new[] { ("Visits and amends", 10), ("Earlier, not recorded", -40) }, lines.Select(l => (l.Text, l.Amount)).ToArray());
        Assert.Equal(-30, Regard(old, other.Id, me.Id)); Assert.Equal(0, RegardBook.Unnoted(old, other.Id, me.Id));
    }
    private static void Strip(JsonNode node, string key)
    {
        if (node is JsonObject o) { o.Remove(key); foreach (var kv in o.ToList()) if (kv.Value != null) Strip(kv.Value, key); }
        else if (node is JsonArray a) foreach (var x in a) if (x != null) Strip(x, key);
    }

    [Fact]
    public void A_move_is_noted_at_what_it_actually_moved_and_the_same_cause_is_one_line_counted()
    {
        var w = Lion(); new TurnController(w, Content); var me = w.Protagonist!;
        var other = w.LivingCharacters().First(c => c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && c.HouseId.Length > 0 && Regard(w, c.Id, me.Id) == 0);
        Assert.Equal(25, RegardBook.Move(w, other.Id, me.Id, 25, RegardBook.Gift));
        Assert.Equal(75, RegardBook.Move(w, other.Id, me.Id, 90, RegardBook.Vote));   // held at a hundred
        Assert.Equal(-5, RegardBook.Move(w, other.Id, me.Id, -5, RegardBook.Vote)); w.Turn = 4; RegardBook.Move(w, other.Id, me.Id, -5, RegardBook.Vote);
        var vote = Assert.Single(RegardBook.Notes(w, other.Id, me.Id), n => n.Cause == RegardBook.Vote);
        Assert.Equal(65, vote.Amount); Assert.Equal(3, vote.Times); Assert.Equal(4, vote.Turn);
        var lines = RegardWhy.Of(w, other.Id, me.Id, Content);
        Assert.Equal(90, lines.Sum(l => l.Amount)); Assert.Equal(90, Regard(w, other.Id, me.Id));
        Assert.Equal("+65 · How you voted in the chamber, 3 times, the last in year 4 · lasting", RegardWhy.Row(lines[0]));
        // moved back to nothing, a cause leaves no line
        RegardBook.Move(w, other.Id, me.Id, -25, RegardBook.Gift);
        Assert.DoesNotContain(RegardWhy.Of(w, other.Id, me.Id, Content), l => l.Cause == RegardBook.Gift);
        // a regard of someone of another house, never noted, is not kept
        var third = w.LivingCharacters().First(c => c.HouseId != me.HouseId && c.HouseId != other.HouseId && !World.Outsider(c.HouseId) && c.HouseId.Length > 0);
        RegardBook.Move(w, other.Id, third.Id, 10, RegardBook.Gift);
        Assert.Empty(RegardBook.Notes(w, other.Id, third.Id)); Assert.Equal(10, Regard(w, other.Id, third.Id));
    }

    [Fact]
    public void A_long_breakdown_folds_its_smallest_causes_into_one_line_and_still_adds_up()
    {
        var w = Lion(); new TurnController(w, Content); var me = w.Protagonist!;
        var other = w.LivingCharacters().First(c => c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && c.HouseId.Length > 0 && Regard(w, c.Id, me.Id) == 0);
        var causes = new[] { RegardBook.Vote, RegardBook.Gift, RegardBook.Slight, RegardBook.Visit, RegardBook.Loan, RegardBook.Trade, RegardBook.Favour, RegardBook.Threat, RegardBook.Suit, RegardBook.Office };
        for (int i = 0; i < causes.Length; i++) RegardBook.Move(w, other.Id, me.Id, i % 2 == 0 ? i + 1 : -(i + 1), causes[i]);
        var lines = RegardWhy.Of(w, other.Id, me.Id, Content);
        Assert.Equal(RegardWhy.Shown, lines.Count);
        Assert.Equal("Four smaller things", lines[^1].Text);
        Assert.Equal(Regard(w, other.Id, me.Id), lines.Sum(l => l.Amount));
        Assert.Equal(10, Math.Abs(lines[0].Amount));
    }

    [Fact]
    public void A_regard_handed_down_says_from_whom_and_when_it_is_gone()
    {
        var w = Lion(); new TurnController(w, Content); var me = w.Protagonist!; var heir = DynastySystem.FindHeir(w, me)!;
        var friend = w.LivingCharacters().Where(c => c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && c.HouseId.Length > 0).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        friend.NatureTraits = new HashSet<string>();
        RegardBook.Set(w, friend.Id, me.Id, 50, RegardBook.Gift); int before = Regard(w, friend.Id, heir.Id);
        DynastySystem.Die(w, me.Id);
        var line = Assert.Single(RegardWhy.Of(w, friend.Id, heir.Id, Content), l => l.Cause == RegardBook.Inherited);
        Assert.Equal($"Handed down from {me.Name}", line.Text); Assert.Equal(InheritedRegard.Warmth, line.Amount);
        Assert.Equal(InheritedRegard.FadeYears, line.YearsLeft); Assert.Contains($"gone in year {w.Turn + InheritedRegard.FadeYears}", line.Lasts);
        for (int y = 1; y <= 3; y++) { w.Turn++; InheritedRegard.Tick(w); }
        line = Assert.Single(RegardWhy.Of(w, friend.Id, heir.Id, Content), l => l.Cause == RegardBook.Inherited);
        Assert.Equal(InheritedRegard.FadeYears - 3, line.YearsLeft);
        Assert.Equal(before + InheritedRegard.Warmth - InheritedRegard.Warmth * 3 / InheritedRegard.FadeYears, RegardWhy.Of(w, friend.Id, heir.Id, Content).Sum(l => l.Amount));
        Assert.Equal(Regard(w, friend.Id, heir.Id), RegardWhy.Of(w, friend.Id, heir.Id, Content).Sum(l => l.Amount));
    }

    [Fact]
    public void The_notes_of_the_dead_are_let_go_at_the_years_close()
    {
        var w = Lion(); new TurnController(w, Content); var me = w.Protagonist!;
        var other = w.LivingCharacters().First(c => c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && c.HouseId.Length > 0);
        RegardBook.Move(w, other.Id, me.Id, 10, RegardBook.Gift);
        Assert.NotEmpty(RegardBook.Notes(w, other.Id, me.Id));
        other.Alive = false; RegardBook.CloseYear(w);
        Assert.Empty(RegardBook.Notes(w, other.Id, me.Id)); Assert.DoesNotContain(w.RegardNotes, n => n.FromId == other.Id);
    }

    // ---------------------------------------------------------------- bugs of the people playtest (docs/QOL_PLAYTEST.md)

    [Fact]
    public void B4_a_marriage_ends_with_the_death_and_cannot_be_tended_after()
    {
        var w = Lion(); var me = w.Protagonist!; var wife = DynastySystem.Spouse(w, me)!;
        CourtshipSystem.Sync(w, announce: false); Assert.NotNull(w.MarriageOf(me.Id));
        var ctx = new CommandContext(w, TestContent.Rng()); ctx.PoolsOf(me.Id);
        DynastySystem.Die(w, wife.Id, "of a fever");
        Assert.Null(w.MarriageOf(me.Id));
        Assert.Contains(CourtshipSystem.WidowedChar, me.Flags); Assert.DoesNotContain("wed", me.Flags);
        Assert.True(w.HasFlag(CourtshipSystem.WidowedFlag));
        Assert.Equal("not married", new MarriageCommand(me.Id, me.Id, MarriageCommand.Tend).Refusal(ctx));
        Assert.NotNull(new MarriageCommand(me.Id, wife.Id, MarriageCommand.Tend).Refusal(ctx));
    }

    [Fact]
    public void B5_the_new_head_is_not_told_he_is_widowed_of_his_fathers_wife_but_is_of_his_own()
    {
        var w = Lion(); var me = w.Protagonist!; CourtshipSystem.Sync(w, announce: false);
        var heir = DynastySystem.FindHeir(w, me)!; var wife = DynastySystem.Spouse(w, me)!;
        DynastySystem.Die(w, wife.Id); Assert.True(w.HasFlag(CourtshipSystem.WidowedFlag));
        DynastySystem.Die(w, me.Id); Assert.Equal(heir.Id, w.ProtagonistId);
        Assert.False(w.HasFlag(CourtshipSystem.WidowedFlag));
        // the heir's own widowing in the same year is his news
        var w2 = Lion(); var me2 = w2.Protagonist!; CourtshipSystem.Sync(w2, announce: false);
        var heir2 = DynastySystem.FindHeir(w2, me2)!; var hisWife = DynastySystem.Spouse(w2, heir2)!;
        DynastySystem.Die(w2, hisWife.Id); Assert.False(w2.HasFlag(CourtshipSystem.WidowedFlag));
        DynastySystem.Die(w2, me2.Id); Assert.Equal(heir2.Id, w2.ProtagonistId);
        Assert.True(w2.HasFlag(CourtshipSystem.WidowedFlag));
    }

    [Fact]
    public void B7_one_who_came_to_the_door_asking_is_not_refused_as_unwilling()
    {
        var w = Lion(); var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var theirs = w.Houses.Values.Where(h => h.Id != mine.Id && h.Id != PirateSystem.HouseId && !w.AtWar(mine.Id, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var p = new Character { Id = "asker", Name = "Tomas Outsider", HouseId = theirs.Id, Age = 30, Sex = "male", CareerTrack = "stewardship" };
        w.Characters[p.Id] = p; theirs.Members.Add(p.Id); w.Relationship(p.Id, me.Id).Disposition = -60;
        Assert.StartsWith("they will not come", HouseholdSystem.TakeInRefusal(w, me, p, HouseholdSystem.Companion));
        mine.Petitions.Add(new Petition { PersonId = p.Id, As = HouseholdSystem.Companion, Since = w.Turn });
        Assert.Null(HouseholdSystem.TakeInRefusal(w, me, p, HouseholdSystem.Companion));
        // asking for one place is not asking for another
        Assert.StartsWith("they will not come", HouseholdSystem.TakeInRefusal(w, me, p, HouseholdSystem.Protege));
    }

    [Fact]
    public void B8_a_protege_taken_in_is_a_protege_and_not_married_into_the_house()
    {
        var w = Lion(); var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var theirs = w.Houses.Values.Where(h => h.Id != mine.Id && h.Id != PirateSystem.HouseId).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var p = new Character { Id = "pupil", Name = "Tomas Outsider", HouseId = theirs.Id, Age = 24, Sex = "male", CareerTrack = "stewardship" };
        w.Characters[p.Id] = p; theirs.Members.Add(p.Id);
        HouseholdSystem.TakeIn(w, me, p, HouseholdSystem.Protege);
        Assert.Equal("your protégé", Kinship.Of(w, me, p));
        Assert.Equal("Kinsman (parentage unrecorded)", Kinship.Kin(p));
        // a row of the house says it, not "kin"; one of another house with no tie stays unnamed
        var stray = new Character { Id = "stray_kin", Name = "Varro Castellan", HouseId = mine.Id, Age = 40, Sex = "male" };
        w.Characters[stray.Id] = stray; mine.Members.Add(stray.Id);
        Assert.Equal("kinsman (parentage unrecorded)", Kinship.OfOrKin(w, me, stray));
        var other = w.Characters.Values.First(c => c.Alive && c.HouseId == theirs.Id && c.Id != p.Id && Kinship.Of(w, me, c).Length == 0);
        Assert.Equal("", Kinship.OfOrKin(w, me, other));
        // and one who wed into the house is still said to have married in
        var heir = DynastySystem.FindHeir(w, me)!; var wife = DynastySystem.Spouse(w, heir);
        if (wife != null && wife.BornHouseId.Length > 0 && wife.BornHouseId != wife.HouseId) Assert.Equal("your son's wife", Kinship.Of(w, me, wife));
    }

    [Fact]
    public void B9_a_wife_who_is_heir_because_nobody_of_the_blood_is_left_is_not_the_eldest_of_the_blood()
    {
        var w = new World { ProtagonistId = "head", Turn = 10 };
        var h = new House { Id = "h", Name = "House Varro", Legitimacy = 50, SuccessionLaw = "primogeniture" }; w.Houses[h.Id] = h;
        var o = new House { Id = "o", Name = "House Oriel", Legitimacy = 40 }; w.Houses[o.Id] = o;
        var head = new Character { Id = "head", Name = "Marcus Varro", HouseId = h.Id, Age = 60, Sex = "male" };
        var wife = new Character { Id = "wife", Name = "Sabina Varro", HouseId = h.Id, BornHouseId = o.Id, Age = 50, Sex = "female" };
        foreach (var c in new[] { head, wife }) { w.Characters[c.Id] = c; h.Members.Add(c.Id); }
        w.Relationship(head.Id, wife.Id).Bond = BondType.Marriage; w.Relationship(wife.Id, head.Id).Bond = BondType.Marriage;
        w.Marriages.Add(new Marriage { A = head.Id, B = wife.Id });
        Assert.Equal(wife.Id, DynastySystem.FindHeir(w, head)?.Id);
        Assert.Equal("by primogeniture: nobody of the blood is left, so your wife", DynastySystem.HeirBy(w, head));
    }

    [Fact]
    public void A_widow_of_a_son_is_his_widow_once_the_marriage_has_ended()
    {
        var w = Lion(); var me = w.Protagonist!; CourtshipSystem.Sync(w, announce: false);
        var heir = DynastySystem.FindHeir(w, me)!; var wife = DynastySystem.Spouse(w, heir)!;
        Assert.Equal(wife.Sex == "female" ? "your son's wife" : "your daughter's husband", Kinship.Of(w, me, wife));
        DynastySystem.Die(w, heir.Id);
        Assert.Equal(wife.Sex == "female" ? "your son's widow" : "your daughter's widower", Kinship.Of(w, me, wife));
    }
}
