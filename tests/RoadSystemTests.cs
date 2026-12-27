using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The Great Road (docs/GREAT_ROAD.md): what it earns, what shuts it, who sets its tolls, what it does in a war and who keeps it.</summary>
public class RoadSystemTests
{
    private static readonly string Root = ContentLocator.FindContentDir(); private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World Laid(ulong seed = 1, string shape = "ring") { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), seed); GalaxyGrowth.Grow(w, Content, "small", shape); return w; }
    private static CommandContext Ctx(World w) => new(w, new SplitMix64Rng(1));
    /// <summary>A world where the player's house has its first world moved to a key of the Road inside the Reach, in place of whoever held it.</summary>
    private static (World w, string mine, Holding world) OnKey()
    {
        var w = Laid(); string mine = w.Protagonist!.HouseId; var key = RoadSystem.Line(w).First(s => RoadSystem.IsKey(w, s) && w.Galaxy!.RingOf(s) != Ring.Beyond && s != w.Galaxy.Capital && w.PlanetOf(s) != null);
        var h = w.PlanetOf(key)!; h.OwnerId = mine; w.Fleets.Clear(); w.Sieges.Clear(); return (w, mine, h);
    }

    [Fact]
    public void The_road_is_one_line_with_a_lane_between_each_station_and_the_next()
    {
        foreach (var shape in GalaxyLayout.Shapes)
        {
            var w = Laid(2, shape); var line = RoadSystem.Line(w); Assert.True(line.Count > 15); Assert.Equal(line.Count, line.Distinct().Count()); Assert.Contains(w.Galaxy!.Capital, line);
            for (int i = 1; i < line.Count; i++) Assert.Contains(line[i], w.Galaxy.Neighbors(line[i - 1]));
        }
    }

    [Fact]
    public void A_map_with_no_road_has_none_of_it()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1); Assert.False(RoadSystem.Any(w)); string mine = w.Protagonist!.HouseId;
        RoadSystem.Tick(w); Assert.Empty(RoadSystem.Lines(w, mine)); Assert.Empty(RoadSystem.Cuts(w)); Assert.Equal("", w.RoadKeeper); Assert.DoesNotContain("on_road", w.WorldFlags);
    }

    [Fact]
    public void A_cut_on_each_side_of_a_world_takes_its_trade_and_the_road_open_gives_it_back()
    {
        var (w, mine, h) = OnKey(); var line = RoadSystem.Line(w).ToList(); int at = line.IndexOf(h.SystemId); foreach (var war in w.Wars.ToList()) w.Wars.Remove(war);
        int open = RoadSystem.TradeAt(w, h).Credits; Assert.Equal(RoadSystem.TradeMost, open);
        foreach (int i in new[] { at - 1, at + 1 }.Where(i => i >= 0 && i < line.Count)) w.WorldCounters[RoadSystem.DarkCounter + line[i]] = w.Turn + 3;
        var t = RoadSystem.TradeAt(w, h); Assert.Equal(0, t.Credits); Assert.All(t.Stops, s => Assert.Contains("lamps", s.why)); Assert.True(RoadSystem.Prosperity(w, h).by < 0);
        RoadSystem.Act(w, mine, "lit", 1, "", ""); Assert.Equal(open, RoadSystem.TradeAt(w, h).Credits); Assert.True(RoadSystem.Prosperity(w, h).by > 0);
    }

    [Fact]
    public void The_head_sets_the_toll_and_not_again_for_two_years()
    {
        var (w, mine, h) = OnKey(); string me = w.ProtagonistId; var heavy = new RoadRateCommand(me, RoadSystem.Heavy); w.Turn = 5;
        int Toll() => new Economy(Content.Holdings).Compute(w, mine).Lines.Where(l => l.Source.StartsWith("tolls at " + RoadSystem.NameOf(w, h.SystemId))).Sum(l => l.Delta.Credits); int was = Toll();
        Assert.Null(heavy.Refusal(Ctx(w))); heavy.Execute(Ctx(w)); Assert.Equal(was + RoadSystem.RateStep, Toll());
        Assert.NotNull(new RoadRateCommand(me, RoadSystem.Light).Refusal(Ctx(w))); w.Turn += RoadSystem.RateYears; Assert.Null(new RoadRateCommand(me, RoadSystem.Light).Refusal(Ctx(w)));
        h.OwnerId = w.Houses.Keys.First(x => x != mine && !World.Outsider(x)); foreach (var o in w.HoldingsOf(mine).Where(o => RoadSystem.IsKey(w, o.SystemId)).ToList()) o.OwnerId = h.OwnerId;
        Assert.Contains("no key", new RoadRateCommand(me, RoadSystem.Light).Refusal(Ctx(w)));
    }

    [Fact]
    public void A_gate_barred_to_a_house_stops_its_ships_and_costs_its_regard_and_opens_again()
    {
        var (w, mine, h) = OnKey(); foreach (var war in w.Wars.ToList()) w.Wars.Remove(war); var other = w.Houses.Keys.Where(x => x != mine && !World.Outsider(x)).OrderBy(x => x, StringComparer.Ordinal).First(x => RoadSystem.WorldsOn(w, x).Count > 0);
        var cuts = RoadSystem.Cuts(w); Assert.Null(RoadSystem.ClosedTo(w, h.SystemId, other, cuts)); var head = Economy.HeadOf(w, w.House(other)!)!; int regard = (w.GetRelationship(head.Id, w.ProtagonistId)?.Disposition ?? 0);
        var bar = new RoadBarCommand(w.ProtagonistId, other, true); Assert.Null(bar.Refusal(Ctx(w))); bar.Execute(Ctx(w));
        Assert.Contains("barred", RoadSystem.ClosedTo(w, h.SystemId, other, cuts)); Assert.True((w.GetRelationship(head.Id, w.ProtagonistId)?.Disposition ?? 0) < regard); Assert.NotNull(bar.Refusal(Ctx(w))); Assert.Contains("road_we_bar", w.WorldFlags);
        new RoadBarCommand(w.ProtagonistId, other, false).Execute(Ctx(w)); Assert.Null(RoadSystem.ClosedTo(w, h.SystemId, other, cuts)); Assert.DoesNotContain("road_we_bar", w.WorldFlags);
    }

    [Fact]
    public void The_road_feeds_a_fleet_beside_a_world_of_its_house_until_it_is_cut_between()
    {
        var (w, mine, h) = OnKey(); foreach (var war in w.Wars.ToList()) w.Wars.Remove(war); var line = RoadSystem.Line(w).ToList(); int at = line.IndexOf(h.SystemId), step = at + 3 < line.Count ? 1 : -1;
        foreach (var o in w.HoldingsOf(mine).Where(o => o.Id != h.Id).ToList()) o.OwnerId = w.Houses.Keys.First(x => x != mine);
        Assert.Equal(h.Id, RoadSystem.Feeds(w, mine, line[at + 3 * step])?.Id); w.WorldCounters[RoadSystem.DarkCounter + line[at + step]] = w.Turn + 2; Assert.Null(RoadSystem.Feeds(w, mine, line[at + 3 * step]));
    }

    [Fact]
    public void A_region_cut_off_from_the_capital_is_the_less_loyal_for_it()
    {
        var (w, _, _) = OnKey(); foreach (var war in w.Wars.ToList()) w.Wars.Remove(war); w.RoadBars.Clear(); var g = w.Galaxy!; var line = RoadSystem.Line(w).ToList(); int cap = line.IndexOf(g.Capital); string home = g.System(g.Capital)!.RegionId;
        string far = line.Select(s => g.System(s)!.RegionId).First(r => r != home && g.RingOf(line.First(s => g.System(s)!.RegionId == r)) != Ring.Beyond); Assert.Equal(RoadSystem.LoyalJoined, RoadSystem.Loyalty(w, far));
        foreach (int i in new[] { cap - 1, cap + 1 }) w.WorldCounters[RoadSystem.DarkCounter + line[i]] = w.Turn + 2; Assert.Equal(-RoadSystem.LoyalCut, RoadSystem.Loyalty(w, far));
    }

    [Fact]
    public void The_house_that_holds_the_most_of_it_is_its_keeper()
    {
        var (w, mine, _) = OnKey(); foreach (var h in RoadSystem.Line(w).Where(s => w.Galaxy!.RingOf(s) != Ring.Beyond && s != w.Galaxy.Capital).Select(w.PlanetOf).Where(h => h != null).Take(5)) h!.OwnerId = mine;
        RoadSystem.Tick(w); Assert.Equal(mine, w.RoadKeeper); Assert.Contains("road_keeper_ours", w.WorldFlags); Assert.Contains(RoadSystem.Lines(w, mine), l => l.source.Contains("Keeper") && l.delta.Influence == 1);
    }

    [Fact]
    public void Wreckers_shut_a_station_until_a_fleet_comes_to_it()
    {
        var (w, mine, h) = OnKey(); var line = RoadSystem.Line(w).ToList(); string at = line[line.IndexOf(h.SystemId) + 1]; w.Turn = 3; w.WorldCounters[RoadSystem.WreckCounter + at] = w.Turn; Assert.Equal("wreckers", RoadSystem.Cuts(w)[at].Kind);
        var src = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1).Fleets.Values.First(f => f.OwnerId == mine); src.SystemId = at; w.Fleets[src.Id] = src;
        w.WorldCounters[RoadSystem.LastWreck] = w.Turn; int legit = w.House(mine)!.Legitimacy; RoadSystem.Tick(w); Assert.False(RoadSystem.Cuts(w).ContainsKey(at)); Assert.True(w.House(mine)!.Legitimacy > legit); Assert.Contains(w.History, e => e.Text.Contains("cleared the wreckers"));
    }

    [Fact]
    public void A_key_on_the_road_taken_is_worth_more_to_a_wars_score() => Assert.Contains("key on the Great Road", WarLedger.ScoreRule);

    [Fact]
    public void Tolls_bars_and_the_keeper_are_kept_in_a_save()
    {
        var (w, mine, _) = OnKey(); string other = w.Houses.Keys.First(x => x != mine); RoadSystem.Set(w, mine, RoadSystem.Light); w.RoadBars[mine + ">" + other] = 1; w.RoadKeeper = mine; w.RoadKeptSince = 1;
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Assert.Equal(RoadSystem.Light, RoadSystem.Rate(back, mine)); Assert.True(RoadSystem.Barred(back, mine, other)); Assert.Equal(mine, back.RoadKeeper); Assert.Equal(RoadSystem.Line(w), RoadSystem.Line(back));
    }

    /// <summary>Every report of the Road can be drawn: its flags and its people are ones the engine writes.</summary>
    [Fact]
    public void Every_flag_the_roads_reports_read_is_written()
    {
        string json = File.ReadAllText(Path.Combine(Root, "events", "road.json")); var set = RoadSystem.Flags.Concat(new[] { RoadSystem.BarsChar, RoadSystem.KeeperChar, RoadSystem.FoeChar, RoadSystem.HostChar, RoadSystem.HostFoeChar }).ToHashSet();
        var doc = System.Text.Json.JsonDocument.Parse(json, new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip }); var written = System.Text.RegularExpressions.Regex.Matches(json, "\"setWorldFlag\",\\s*\"flag\": \"(\\w+)\"").Select(m => m.Groups[1].Value).ToHashSet(); int n = 0;
        foreach (var e in doc.RootElement.GetProperty("events").EnumerateArray()) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(e.GetRawText(), "\"(?:worldFlag|charFlag)\",[^}]*?\"flag\": \"(\\w+)\"")) { n++; Assert.True(set.Contains(m.Groups[1].Value) || written.Contains(m.Groups[1].Value), $"{e.GetProperty("id")}: {m.Groups[1].Value}"); }
        Assert.True(n > 20);
    }
}
