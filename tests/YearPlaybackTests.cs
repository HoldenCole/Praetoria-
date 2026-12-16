using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The year played back on the map (docs/GALAXY.md, "The year played back"): each fleet keeps its way through the year, the
/// systems that do things mark where they did them, and the map is given the player's own ways in full and another house's only where
/// the player could see it.</summary>
public class YearPlaybackTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    /// <summary>Four systems in a row, prime (core, House Aurelian's) to mid1 (middle, House Corwin's) to tessaly (rim, the player's House
    /// Vega's barony) to empty (rim).</summary>
    private static World Rings()
    {
        var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var w = (World)m.Invoke(null, new object[] { 0 })!;
        var vega = w.House("vega")!; vega.Treasury.Credits = 900; vega.Treasury.Helium3 = 80; vega.Treasury.Materials = 400; vega.Treasury.Manpower = 200;
        return w;
    }
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses);
    private static Fleet At(World w, string id, string owner, string sys, int hulls)
    {
        var f = new Fleet { Id = id, Name = "The " + id, OwnerId = owner, SystemId = sys, Ships = new() { ["frigate"] = hulls }, Strength = hulls, Readiness = 100, Supply = 100 };
        w.Fleets[id] = f; return f;
    }

    [Fact]
    public void A_fleet_that_sails_keeps_its_way_through_the_year_and_one_that_lies_still_keeps_none()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng());
        var f = At(w, "first", "vega", "tessaly", 4);
        new MoveFleetCommand("self", f.Id, "prime", Content.Fleets).Execute(ctx);
        w.Turn++; fs.Tick(w);
        Assert.Equal("prime", f.SystemId);
        Assert.Equal(new[] { "tessaly", "mid1", "prime" }, f.Track.Select(s => s.SystemId));
        Assert.Equal(0, f.Track[0].Half);   // where it lay as the year began
        for (int i = 1; i < f.Track.Count; i++) Assert.True(f.Track[i].Half > f.Track[i - 1].Half);   // each system later in the year than the last
        Assert.All(f.Track, s => Assert.InRange(s.Half, 0, 24));
        // a year spent at anchor: no way at all
        w.Turn++; fs.Tick(w);
        Assert.Empty(f.Track);
    }

    [Fact]
    public void The_map_is_given_the_players_ways_in_full_and_anothers_only_where_the_player_could_see_it()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng());
        var mine = At(w, "mine", "vega", "tessaly", 3);
        new MoveFleetCommand("self", mine.Id, "empty", Content.Fleets).Execute(ctx);
        // Corwin's fleet sails from Prime (out of the player's sight: two jumps from Tessaly) through Midway (next to it) to Tessaly
        var seen = At(w, "seen", "corwin", "prime", 2); Assert.True(FleetSystem.SetCourse(w, seen, "tessaly", Content.Fleets));
        // Aurelian's sails from Midway only as far as Prime: one end in sight, the other not, so no lane of it is seen
        var unseen = At(w, "unseen", "aurelian", "mid1", 2); Assert.True(FleetSystem.SetCourse(w, unseen, "prime", Content.Fleets));
        w.Turn++; fs.Tick(w);
        var y = YearPlayback.For(w);
        var ours = Assert.Single(y.Tracks, t => t.FleetId == "mine");
        Assert.True(ours.IsPlayer); Assert.Equal("mine", ours.Side); Assert.All(ours.Steps, s => Assert.True(s.Seen));
        var theirs = Assert.Single(y.Tracks, t => t.FleetId == "seen");
        Assert.False(theirs.IsPlayer);
        Assert.False(theirs.Steps.First(s => s.SystemId == "prime").Seen);   // Prime is out of sight
        Assert.True(theirs.Steps.First(s => s.SystemId == "mid1").Seen);
        Assert.True(theirs.Steps.First(s => s.SystemId == "tessaly").Seen);
        Assert.DoesNotContain(y.Tracks, t => t.FleetId == "unseen");
        Assert.Equal(YearPlayback.Played(w), y.Year);
    }

    [Fact]
    public void A_battle_is_marked_where_and_when_it_was_fought_and_the_marks_are_struck_out_as_the_next_year_turns()
    {
        var w = Rings(); var fs = Fleets();
        fs.DeclareWar(w, "vega", "corwin");
        At(w, "ours", "vega", "mid1", 6); At(w, "theirs", "corwin", "mid1", 2);
        w.Turn++; fs.Tick(w); fs.ResolveBattles(w, TestContent.Rng());
        var mark = Assert.Single(w.MapMarks, m => m.Kind == MapMarks.Battle);
        Assert.Equal("mid1", mark.SystemId);
        Assert.Equal(24, mark.Half);   // both lay there all year: it is fought as the year turns
        Assert.Contains("Battle of Midway", mark.Text);
        Assert.Contains(mark.HouseId, new[] { "vega", "corwin" });
        var shown = Assert.Single(YearPlayback.For(w).Marks, m => m.Kind == MapMarks.Battle);
        Assert.True(shown.Ours);   // the player's house fought it
        MapMarks.Open(w);
        Assert.Empty(w.MapMarks);
    }

    [Fact]
    public void One_mark_of_a_kind_stands_at_a_place_a_year_and_a_year_keeps_no_more_than_its_most()
    {
        var w = Rings();
        MapMarks.Add(w, MapMarks.Raid, "tessaly", 5, "pirates", "vega", "Raiders plunder Tessaly");
        MapMarks.Add(w, MapMarks.Raid, "tessaly", 9, "pirates", "vega", "Raiders plunder Tessaly again");
        var raid = Assert.Single(w.MapMarks);
        Assert.Equal("Raiders plunder Tessaly again", raid.Text); Assert.Equal(5, raid.Half);   // the words, not the time, of the first
        MapMarks.Add(w, MapMarks.Rising, "tessaly", 40, "", "vega", "Tessaly rises");
        Assert.Equal(24, w.MapMarks.Single(m => m.Kind == MapMarks.Rising).Half);   // held within the year
        for (int i = 0; i < MapMarks.MostAYear + 10; i++) MapMarks.Add(w, MapMarks.Colony, "s" + i, 3, "vega", "", "A colony");
        Assert.Equal(MapMarks.MostAYear, w.MapMarks.Count);
        MapMarks.Add(w, MapMarks.Battle, "nowhere", 3, "vega", "corwin", "A battle at no system");
        Assert.DoesNotContain(YearPlayback.For(w).Marks, m => m.SystemId == "nowhere");   // a place not on the map is not shown
    }

    [Fact]
    public void The_way_and_the_marks_are_kept_in_a_save()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng());
        var f = At(w, "first", "vega", "tessaly", 4);
        new MoveFleetCommand("self", f.Id, "prime", Content.Fleets).Execute(ctx);
        w.Turn++; fs.Tick(w);
        MapMarks.Add(w, MapMarks.Colony, "empty", 7, "vega", "", "House Vega plants a colony at Empty");
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        Assert.Equal(f.Track.Select(s => (s.SystemId, s.Half)), back.Fleets["first"].Track.Select(s => (s.SystemId, s.Half)));
        var m = Assert.Single(back.MapMarks); Assert.Equal(("colony", "empty", 7), (m.Kind, m.SystemId, m.Half));
    }
}
