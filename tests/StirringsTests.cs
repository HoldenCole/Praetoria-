using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What stirs of itself (docs/STIRRINGS.md): guests, habits caught, houses banded for an Act, trouble in three stages, captains hired by name, and the towns of the far country.</summary>
public class StirringsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc) Start(bool grown = false)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); if (grown) GalaxyGrowth.Grow(w, Content, "", "");
        return (w, new TurnController(w, Content));
    }
    private static bool Try(World w, string of, string act, string target = "") => new CommandExecutor().TryExecute(new DeedCommand(w.ProtagonistId, of, act, target), new CommandContext(w, TestContent.Rng()));
    private static House Mine(World w) => w.House(w.Protagonist!.HouseId)!;
    private static void Rich(World w) { Mine(w).Treasury.Credits = 200; Mine(w).Treasury.Manpower = 50; }

    [Fact]
    public void A_guest_well_lodged_leaves_warm_and_something_is_left_behind()
    {
        var (w, _) = Start(); Rich(w); var who = GuestSystem.Comes(w, "banker"); var k = GuestSystem.KindOf(w)!;
        Assert.True(Try(w, "guest", k.Likes)); Assert.True(Try(w, "guest", "dine")); Assert.False(Try(w, "guest", "dine"));
        Assert.True(GuestSystem.Score(w) >= 3); int before = Mine(w).Treasury.Credits;
        w.Turn++; for (int i = 0; i < 3 && w.Guest!.Leaves.Length == 0; i++) { GuestSystem.Tick(w); if (w.Guest!.Leaves.Length == 0) w.Turn++; }
        Assert.Equal("warm", w.Guest!.Leaves); Assert.True(Try(w, "guest", "gift")); Assert.Equal(before + 9, Mine(w).Treasury.Credits); Assert.Null(w.Guest); Assert.True(who.Alive);
    }

    [Fact]
    public void A_guest_put_in_the_wrong_room_and_forgotten_leaves_cold()
    {
        var (w, _) = Start(); Rich(w); GuestSystem.Comes(w, "banker"); Assert.True(Try(w, "guest", GuestSystem.KindOf(w)!.Hates)); w.Guest!.BesideId = "";
        Assert.True(GuestSystem.Score(w) < 0); w.Turn++; for (int i = 0; i < 3 && w.Guest!.Leaves.Length == 0; i++) { GuestSystem.Tick(w); if (w.Guest!.Leaves.Length == 0) w.Turn++; }
        Assert.Equal("cold", w.Guest!.Leaves); Assert.False(Try(w, "guest", "gift")); Assert.True(Try(w, "guest", "part"));
    }

    [Fact]
    public void A_habit_gathers_by_the_year_and_may_be_kept_or_shaken_off()
    {
        var (w, _) = Start(); var me = w.Protagonist!; var from = w.LivingCharacters().First(c => c.Id != me.Id); me.NatureTraits.Clear();
        w.Habit = new HabitCaught { Trait = "Brave", FromId = from.Id, Turn = w.Turn }; Assert.True(Try(w, "company", "keep")); Assert.Contains("Brave", me.NatureTraits); Assert.Null(w.Habit);
        me.NatureTraits.Clear(); w.Habit = new HabitCaught { Trait = "Brave", FromId = from.Id, Turn = w.Turn }; Assert.True(Try(w, "company", "shake")); Assert.DoesNotContain("Brave", me.NatureTraits);
    }

    private static Banding Sheet(World w)
    {
        foreach (var lead in Deeds.Reach(w).Where(h => h.Id != Deeds.Chair(w)?.Id && h.Id != Mine(w).Id))
            if (BandSystem.Open(w, lead).FirstOrDefault(o => o.Signers.Count >= 2) is { Signers: not null } o) return BandSystem.Sign(w, lead, o.Signers, o.Law.Id, o.Option.Id);
        throw new Xunit.Sdk.XunitException("no houses want the same Act");
    }

    [Fact]
    public void Houses_refused_their_Act_walk_out_and_their_votes_go_with_them()
    {
        var (w, tc) = Start(); tc.BeginTurn(); var b = Sheet(w); var senate = Deeds.Of(w)!.Senate; string one = b.Members[0]; Assert.True(senate.Weight(w, one) > 0);
        BandSystem.Walk(w, b); Assert.Equal("out", b.Stage); Assert.Equal(0, senate.Weight(w, one)); Assert.True(BandSystem.Seats(w, b) > 0);
        Rich(w); w.PoolsFor(w.ProtagonistId).Influence = 9; if (!b.Members.Contains(Mine(w).Id)) { Assert.True(Try(w, "band", "back")); Assert.True(senate.Weight(w, one) > 0); }
    }

    [Fact]
    public void A_granted_demand_goes_to_the_vote_with_its_signers_behind_it()
    {
        var (w, tc) = Start(); tc.BeginTurn(); var b = Sheet(w); BandSystem.Grant(w, b); Assert.Equal("voting", b.Stage); var m = Assert.Single(w.Motions, m => m.Id == b.MotionId); Assert.Equal(b.LawId, m.LawId);
        Assert.Equal(BandSystem.Lean, BandSystem.LeanOn(w, m, b.Members[0]));
    }

    [Fact]
    public void Trouble_cools_when_it_is_paid_and_breaks_when_it_is_left()
    {
        var (w, tc) = Start(); tc.BeginTurn(); Rich(w); var h = Deeds.Reach(w).First(x => x.Id != Deeds.Chair(w)!.Id && x.Id != Mine(w).Id);
        var m = MurmurSystem.Begin(w, h, Economy.HeadOf(w, h)!, "sword", ""); int hot = m.Heat; Assert.True(Try(w, "murmur", "buy")); Assert.Equal(hot - MurmurSystem.BuyHeat, m.Heat);
        m.Heat = 60; m.Stage = 1; m.StageSince = w.Turn - 2; m.Acted = 0; MurmurSystem.Tick(w); Assert.True(w.Murmur == null || w.Murmur.Stage == 2);
    }

    [Fact]
    public void A_captain_beaten_is_yours_to_judge_and_let_go_is_heard_of_again()
    {
        var (w, tc) = Start(); tc.BeginTurn(); Rich(w); var by = Deeds.Reach(w).First(x => x.Id != Mine(w).Id); var h = HunterSystem.Hire(w, by); var c = HunterSystem.Who(w)!;
        Assert.False(Try(w, "hunter", "spare")); HunterSystem.Beaten(w, "in a trap"); Assert.Equal("beaten", h.State); Assert.True(h.Scar.Length > 0);
        Assert.True(Try(w, "hunter", "spare")); Assert.Equal("loose", h.State); Assert.True(c.Alive); Assert.True(Opinion.Of(w, c.Id, w.ProtagonistId) > 0);
    }

    [Fact]
    public void A_captain_outbid_comes_into_the_household()
    {
        var (w, tc) = Start(); tc.BeginTurn(); Rich(w); var by = Deeds.Reach(w).First(x => x.Id != Mine(w).Id); HunterSystem.Hire(w, by); var c = HunterSystem.Who(w)!;
        Assert.True(Try(w, "hunter", "outbid")); Assert.Contains(c, HouseholdSystem.Found(w, Mine(w).Id));
    }

    [Fact]
    public void The_empty_half_fills_with_towns_and_they_trade()
    {
        var (w, _) = Start(true); for (int i = 0; i < 14; i++) { TownSystem.Tick(w); w.Turn++; }
        Assert.True(w.Towns.Count >= TownSystem.Seeds); Assert.All(w.Towns, t => Assert.True(NationSystem.Wild(w, t.SystemId)));
        var town = w.Towns.OrderByDescending(t => t.Stage).First(); w.Unlit?.Dark.Remove(town.SystemId); Assert.True(town.Stage >= 2); Rich(w);
        Assert.True(Try(w, "town", "trade", town.Id)); Assert.True(town.Trades); Assert.False(Try(w, "town", "trade", town.Id));
        Assert.Contains(MapLandmarks.For(w, Content.Holdings)[town.SystemId], m => m.Name == town.Name);
        town.Regard = 80; w.PoolsFor(w.ProtagonistId).Influence = 9; int worlds = w.HoldingsOf(Mine(w).Id).Count(); Assert.True(Try(w, "town", "citizens", town.Id)); Assert.Equal(worlds + 1, w.HoldingsOf(Mine(w).Id).Count());
    }

    [Fact]
    public void Every_deed_says_what_it_does_and_every_report_of_them_can_be_answered()
    {
        var (w, tc) = Start(true); tc.BeginTurn(); Rich(w); GuestSystem.Comes(w, "admiral"); Sheet(w); var by = Deeds.Reach(w).First(x => x.Id != Mine(w).Id && x.Id != Deeds.Chair(w)!.Id); HunterSystem.Hire(w, by); MurmurSystem.Begin(w, by, Economy.HeadOf(w, by)!, "sword", "");
        int seen = 0; foreach (var (of, acts) in Deeds.Every) foreach (var a in acts) if (Deeds.Get(w, of, a) is { } d) { seen++; Assert.False(string.IsNullOrWhiteSpace(d.Label), of + ":" + a); Assert.False(string.IsNullOrWhiteSpace(d.Said), of + ":" + a); }
        Assert.True(seen >= 15, seen.ToString());
    }

    [Fact]
    public void What_has_stirred_is_kept_in_a_save()
    {
        var (w, tc) = Start(true); tc.BeginTurn(); GuestSystem.Comes(w, "singer"); var b = Sheet(w); HunterSystem.Hire(w, Deeds.Reach(w).First(x => x.Id != Mine(w).Id)); TownSystem.Tick(w);
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"); SaveSystem.Save(w, path); var back = SaveSystem.Load(path); File.Delete(path); Assert.Equal("singer", back.Guest!.Kind); Assert.Equal(b.LawId, back.Banding!.LawId); Assert.Equal(w.Hunter!.Ship, back.Hunter!.Ship); Assert.Equal(w.Towns.Count, back.Towns.Count);
    }
}
