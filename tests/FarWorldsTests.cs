using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Worlds of more kinds, the right to pass, the companies of honour, the voice of the joined worlds and the work that divides the Reach (docs/WORLD_KINDS.md, PASSAGE.md, HALLS.md, SPEAKER.md, VAST_WORK.md).</summary>
public class FarWorldsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed); GalaxyGrowth.Grow(w, Content, "", ""); var tc = new TurnController(w, Content);
        var h = Mine(w); h.Treasury.Credits = 200; h.Treasury.Manpower = 20; w.PoolsFor(w.ProtagonistId).Influence = 9; return (w, tc);
    }
    private static House Mine(World w) => w.House(w.Protagonist!.HouseId)!;
    private static bool Try(World w, string of, string act, string target = "") => new CommandExecutor().TryExecute(new DeedCommand(w.ProtagonistId, of, act, target), new CommandContext(w, TestContent.Rng()));
    private static World Again(World w) => Kept(w);

    private static World Kept(World w) { string path = Path.GetTempFileName(); SaveSystem.Save(w, path); var back = SaveSystem.Load(path); File.Delete(path); return back; }

    // ---- worlds of more kinds
    private static Holding Odd(World w) { var h = w.Holdings.Values.Where(h => h.IsPlanet && !h.InRebellion && WorldKinds.Of(w, h.SystemId) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First(); h.OwnerId = Mine(w).Id; return h; }

    [Fact]
    public void About_a_third_of_the_worlds_are_of_an_uncommon_kind_and_every_kind_is_among_them()
    {
        var (w, _) = Start(); var kinds = w.Galaxy!.Systems.Keys.Select(s => WorldKinds.Of(w, s)).ToList(); int n = kinds.Count(k => k != null);
        Assert.InRange(n * 100 / kinds.Count, 18, 42); Assert.Equal(WorldKinds.All.Length, kinds.OfType<WorldKinds.Kind>().Select(k => k.Id).Distinct().Count()); Assert.Null(WorldKinds.Of(w, w.Galaxy.Capital));
    }

    [Fact]
    public void An_uncommon_world_pays_whoever_holds_it_until_something_goes_wrong_there()
    {
        var (w, _) = Start(); var h = Odd(w); int before = WorldKinds.Lines(w, h.OwnerId).Count(); Assert.True(before >= 1);
        w.WorldTroubles.Add(new WorldTrouble { HoldingId = h.Id, Kind = WorldKinds.Of(w, h.SystemId)!.Id, Since = w.Turn }); Assert.Equal(before - 1, WorldKinds.Lines(w, h.OwnerId).Count());
        int c = Mine(w).Treasury.Credits; Assert.True(Try(w, "world", "mend", h.Id)); Assert.Equal(c - WorldKinds.MendCost, Mine(w).Treasury.Credits); Assert.Empty(w.WorldTroubles); Assert.Equal(before, WorldKinds.Lines(w, h.OwnerId).Count());
    }

    [Fact]
    public void A_trouble_left_alone_passes_and_takes_one_in_ten_of_the_people()
    {
        var (w, _) = Start(); var h = Odd(w); h.Population = 50; w.WorldTroubles.Add(new WorldTrouble { HoldingId = h.Id, Kind = WorldKinds.Of(w, h.SystemId)!.Id, Since = w.Turn });
        w.Turn += WorldKinds.Lasts; WorldKinds.Tick(w); Assert.Equal(45, h.Population); Assert.DoesNotContain(w.WorldTroubles, t => t.HoldingId == h.Id && t.Since < w.Turn);
    }

    // ---- the right to pass
    private static (World w, Nation n, Fleet f) Trespass()
    {
        var (w, _) = Start(); var n = PassageSystem.Skies(w).First(n => !n.AtWar && !w.AtWar(Mine(w).Id, n.HouseId)); n.Disposition = 10; string at = w.HoldingsOf(n.HouseId).First(h => h.IsPlanet).SystemId;
        var f = new Fleet { Id = "f_far", Name = "The Third Line", OwnerId = Mine(w).Id, SystemId = at, Ships = new() { ["frigate"] = 3 } }; f.Recount(); w.Fleets[f.Id] = f; return (w, n, f);
    }

    [Fact]
    public void A_fleet_in_a_nations_sky_without_leave_gives_offence_and_the_second_time_more()
    {
        var (w, n, _) = Trespass(); PassageSystem.Tick(w); Assert.Equal(10 - PassageSystem.First, n.Disposition); Assert.True(w.HasFlag("stirs_pass_insult")); w.Turn++; PassageSystem.Tick(w); Assert.Equal(10 - PassageSystem.First - PassageSystem.After, n.Disposition); Assert.True(w.HasFlag("stirs_pass_again"));
    }

    [Fact]
    public void Leave_is_not_for_sale_unless_a_clerk_offers_it_or_the_law_does()
    {
        var (w, n, f) = Trespass(); Assert.False(Try(w, "pass", "buy", n.Id)); w.WorldCounters["pass_offer:" + n.Id] = w.Turn = 4; Assert.True(Try(w, "pass", "buy", n.Id)); Assert.True(PassageSystem.May(w, n)); Assert.Empty(PassageSystem.Crosses(w, f)); Assert.Single(PassageSystem.Lines(w, Mine(w).Id));
        int d = n.Disposition; PassageSystem.Tick(w); Assert.Equal(d, n.Disposition); w.Turn += PassageSystem.Years + 1; PassageSystem.Tick(w); Assert.False(PassageSystem.May(w, n));
    }

    [Fact]
    public void The_law_of_passage_sells_it_to_anybody_or_opens_the_skies_or_forbids_the_bargain()
    {
        var (w, n, _) = Trespass(); int custom = PassageSystem.Price(w, n); var law = Content.Policies.Law(PassageSystem.LawId)!; w.Laws[PolicySystem.SenateHolder] = new() { [law.Id] = "sold" };
        Assert.True(PassageSystem.Price(w, n) < custom); Assert.Null(Deeds.Refusal(w, "pass", "buy", n.Id)); w.Laws[PolicySystem.SenateHolder][law.Id] = "open"; Assert.True(PassageSystem.May(w, n)); n.Disposition = -5; Assert.False(PassageSystem.May(w, n));
        w.Laws[PolicySystem.SenateHolder][law.Id] = "forbidden"; w.WorldCounters["pass_offer:" + n.Id] = w.Turn; Assert.Contains("forbids", Deeds.Refusal(w, "pass", "buy", n.Id));
    }

    [Fact]
    public void Only_whoever_leads_the_Reach_may_make_a_treaty_of_it()
    {
        var (w, n, _) = Trespass(); var capital = w.PlanetOf(w.Galaxy!.Capital)!; if (Deeds.InTheChair(w)) capital.OwnerId = Deeds.Reach(w).First(h => h.Id != Mine(w).Id).Id;
        if (!Deeds.InTheChair(w)) Assert.False(Try(w, "pass", "treaty", n.Id));
        w.Offices.Clear(); capital.OwnerId = Mine(w).Id; Assert.True(Deeds.InTheChair(w)); Assert.True(Try(w, "pass", "treaty", n.Id)); Assert.Equal("treaty", PassageSystem.Leave(w, n.Id)!.Kind);
    }

    // ---- companies of honour
    private static Hall Hall(World w, string id) { if (w.Halls.Count == 0) HallSystem.Tick(w); return HallSystem.Get(w, id)!; }

    [Fact]
    public void There_are_three_halls_each_at_a_star_of_its_own_with_a_master()
    {
        var (w, _) = Start(); Hall(w, "bell"); Assert.Equal(3, w.Halls.Count); Assert.Equal(3, w.Halls.Select(h => h.SystemId).Distinct().Count()); Assert.All(w.Halls, h => Assert.NotNull(w.Char(h.MasterId)));
    }

    [Fact]
    public void One_of_the_house_is_taught_for_three_years_and_tested()
    {
        var (w, _) = Start(); var h = Hall(w, "bell"); var c = w.LivingCharacters().First(c => c.HouseId == Mine(w).Id && c.Id != w.ProtagonistId); c.Age = 18; c.Flags.Remove(HallSystem.PupilChar); foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId == c.Id || f.CaptainId == c.Id)) f.AdmiralId = f.CaptainId = "";
        c.Skills["discipline"] = 6; c.Skills["gunnery"] = 5; Assert.True(Try(w, "hall", "send", "bell:" + c.Id)); Assert.Equal(c.Id, h.PupilId); for (int i = 0; i < HallSystem.Term; i++) { w.Turn++; HallSystem.Tick(w); }
        Assert.Contains(c.Id, h.Members); Assert.Contains(HallSystem.MemberChar, c.Flags); Assert.True(c.Skills["discipline"] > 6); Assert.Equal("", h.PupilId); Assert.True(w.HasFlag("stirs_hall_passed"));
    }

    [Fact]
    public void A_company_comes_to_a_war_only_for_a_house_it_thinks_well_of_and_only_as_its_rule_allows()
    {
        var (w, _) = Start(); var h = Hall(w, "bell"); var foe = Deeds.Reach(w).First(x => x.Id != Mine(w).Id && !w.AtWar(x.Id, Mine(w).Id)); w.Wars.Clear(); var war = new War { HouseA = Mine(w).Id, HouseB = foe.Id, Since = w.Turn }; w.Wars.Add(war);
        Assert.Contains("well enough", Deeds.Refusal(w, "hall", "call", "bell")); h.Regard = 60; Assert.Contains("you began", Deeds.Refusal(w, "hall", "call", "bell")); (war.HouseA, war.HouseB) = (war.HouseB, war.HouseA);
        Assert.True(Try(w, "hall", "call", "bell")); Assert.True(HallSystem.With(w, h)); Assert.Equal(HallSystem.Storm, HallSystem.StormHelp(w, Mine(w).Id)); Assert.Equal(0, HallSystem.StormHelp(w, foe.Id)); w.Wars.Clear(); Assert.False(HallSystem.With(w, h));
        var table = Hall(w, "table"); Mine(w).Legitimacy = 20; Assert.NotNull(HallSystem.Refuses(w, table, Mine(w))); Mine(w).Legitimacy = 70; Assert.Null(HallSystem.Refuses(w, table, Mine(w)));
    }

    // ---- the voice of the joined worlds
    private static Speaker Voice(World w) { for (int i = 0; i < 40 && w.Speaker == null; i++) { w.Turn = SpeakerSystem.First + i; SpeakerSystem.Tick(w); } return w.Speaker!; }

    [Fact]
    public void The_joined_worlds_send_one_person_who_asks_for_one_thing()
    {
        var (w, _) = Start(); var s = Voice(w); Assert.NotNull(SpeakerSystem.Person(w)); Assert.Contains(s.Ask, SpeakerSystem.Asks); Assert.True(SpeakerSystem.Worlds(w, s).Count >= 2); Assert.NotEqual("reach", w.Galaxy!.Region(s.RegionId)!.Culture); Assert.True(w.HasFlag("stirs_speaker_comes"));
    }

    [Fact]
    public void Told_no_three_times_they_shut_their_doors_and_a_gift_opens_them()
    {
        var (w, _) = Start(); var s = Voice(w); w.Offices.Clear(); w.PlanetOf(w.Galaxy!.Capital)!.OwnerId = Mine(w).Id;
        for (int i = 0; i < SpeakerSystem.Patience; i++) { s.Ask = "seat"; Assert.True(Try(w, "speaker", "refuse")); } Assert.True(s.Shut); Assert.True(w.HasFlag("stirs_speaker_shut"));
        s.Ask = "seat"; Mine(w).Treasury.Credits = 100; w.PoolsFor(w.ProtagonistId).Influence = 9; Assert.True(Try(w, "speaker", "grant")); Assert.False(s.Shut); Assert.Equal(1, SpeakerSystem.Seat(w, Mine(w).Id));
    }

    [Fact]
    public void A_promise_not_kept_is_read_out()
    {
        var (w, _) = Start(); var s = Voice(w); int l = Mine(w).Legitimacy; Assert.True(Try(w, "speaker", "promise")); Assert.Equal(w.Turn + SpeakerSystem.Promise, s.Promised); w.Turn = s.Promised + 1; SpeakerSystem.Tick(w);
        Assert.True(w.HasFlag("stirs_speaker_broken")); Assert.Equal(l - 3, Mine(w).Legitimacy); Assert.Equal(0, s.Promised);
    }

    // ---- the work that divides the Reach
    private static VastWork Vast(World w) { for (int i = 0; i < 20 && w.Vast == null; i++) { w.Turn = VastSystem.First + i; VastSystem.Tick(w); } return w.Vast!; }

    [Fact]
    public void The_work_takes_twenty_years_in_five_stages_unless_the_Reach_has_had_enough()
    {
        var (w, _) = Start(); var v = Vast(w); for (int i = 0; i < 20; i++) { Assert.Equal("building", v.State); v.Feeling = 0; w.Turn++; VastSystem.Tick(w); } Assert.Equal("done", v.State);
        Assert.Contains(VastSystem.Lines(w, v.HouseId), x => x.Delta.Credits > 0); Assert.True(w.HasFlag("stirs_vast_done"));
    }

    [Fact]
    public void Spoken_against_enough_it_stops_and_stopped_long_enough_it_is_a_ruin_on_the_map()
    {
        var (w, _) = Start(); var v = Vast(w); v.HouseId = Deeds.Reach(w).First(h => h.Id != Mine(w).Id).Id; v.Feeling = -30; Assert.True(Try(w, "vast", "against")); Assert.False(Try(w, "vast", "pay")); w.Turn++; VastSystem.Tick(w); Assert.Equal("halted", v.State);
        for (int i = 0; i < VastSystem.RuinAfter + 1; i++) { v.Feeling = -90; w.Turn++; VastSystem.Tick(w); } Assert.Equal("ruin", v.State); Assert.Contains(MapLandmarks.For(w, Content.Holdings)[v.SystemId], m => m.Kind == MapLandmarks.VastRuin);
    }

    [Fact]
    public void Halted_it_may_be_taken_over_and_then_costs_its_house_every_year()
    {
        var (w, _) = Start(); var v = Vast(w); v.HouseId = Deeds.Reach(w).First(h => h.Id != Mine(w).Id && h.Id != Deeds.Chair(w)?.Id).Id; if (!Deeds.InTheChair(w)) Assert.False(Try(w, "vast", "take")); v.State = "halted"; v.Halted = w.Turn; Mine(w).Treasury.Credits = 60; w.PoolsFor(w.ProtagonistId).Influence = 9;
        Assert.True(Try(w, "vast", "take")); Assert.Equal(Mine(w).Id, v.HouseId); v.State = "building"; Assert.Equal(-VastSystem.Keep, VastSystem.Lines(w, Mine(w).Id).Single().Delta.Credits);
    }

    // ---- all of it
    [Fact]
    public void All_of_it_is_kept_in_a_save()
    {
        var (w, _) = Start(); Hall(w, "bell").Regard = 61; Voice(w).Regard = 44; Vast(w).Feeling = -7; w.Passages.Add(new Passage { NationId = "selkath", Until = 9 }); var h = Odd(w); w.WorldTroubles.Clear(); w.WorldTroubles.Add(new WorldTrouble { HoldingId = h.Id, Kind = "glass", Since = 3 });
        var r = Again(w); Assert.Equal(61, r.Halls[0].Regard); Assert.Equal(44, r.Speaker!.Regard); Assert.Equal(-7, r.Vast!.Feeling); Assert.Equal(9, r.Passages[0].Until); Assert.Equal("glass", r.WorldTroubles[0].Kind);
    }

    [Fact]
    public void The_reports_take_turns_so_that_no_kind_of_thing_crowds_out_another()
    {
        var (w, _) = Start(); w.Turn = 5; Deeds.LowerAll(w, "stirs_"); Deeds.Mark(w, "stirs_town_grows"); Deeds.Mark(w, "stirs_hall_asks:bell"); Assert.Equal(2, Deeds.Due(w).Count()); Deeds.Told(w, "stirs_hall_asks:bell"); w.Turn = 6; Deeds.Mark(w, "stirs_hall_asks:table"); Assert.Equal("stirs_town_grows", Deeds.Due(w).First());
        Deeds.Mark(w, "stirs_murmur_1"); Assert.Equal("stirs_murmur_1", Deeds.Due(w).First());
    }
}
