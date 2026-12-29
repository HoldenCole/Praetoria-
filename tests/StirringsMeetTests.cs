using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What stirs of itself, where it meets the older game: a seat that passes, posts handed out at home, stars taken and given up, people of no house (docs/STIRRINGS.md, "How it is checked").</summary>
public class StirringsMeetTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed); GalaxyGrowth.Grow(w, Content, "", ""); _ = new TurnController(w, Content); w.Turn = 8;
        var h = Mine(w); h.Treasury.Credits = 300; h.Treasury.Manpower = 60; w.PoolsFor(w.ProtagonistId).Influence = 12; return w;
    }
    private static House Mine(World w) => w.House(w.Protagonist!.HouseId)!;
    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());
    private static bool Try(World w, string of, string act, string target = "") => new CommandExecutor().TryExecute(new DeedCommand(w.ProtagonistId, of, act, target), Ctx(w));
    /// <summary>One of the house with nothing to hold them, grown and thought well of.</summary>
    private static Character Idle(World w)
    {
        var c = w.LivingCharacters().Where(c => c.HouseId == Mine(w).Id && c.Id != w.ProtagonistId && c.Age >= 18).OrderBy(c => c.Id, StringComparer.Ordinal).First(); c.Age = 22; c.CareerTrack = "military"; c.CareerRank = 5; c.Flags.Remove(DynastySystem.HiddenFlag);
        foreach (var f in w.Fleets.Values) { if (f.AdmiralId == c.Id) f.AdmiralId = ""; if (f.CaptainId == c.Id) f.CaptainId = ""; } foreach (var h in w.Holdings.Values.Where(h => h.GovernorId == c.Id)) h.GovernorId = ""; Mine(w).Duties.RemoveAll(d => d.HolderId == c.Id); Mine(w).Court.RemoveAll(r => r.KinId == c.Id);
        w.Magistrates.RemoveAll(m => m.CharacterId == c.Id); w.Offices.RemoveAll(m => m.CharacterId == c.Id); return c;
    }
    private static Character AtStation(World w)
    {
        if (w.Picket == null) PicketSystem.Tick(w); if (w.Picket == null) w.Picket = new Picket { SystemId = w.Galaxy!.Capital, Name = "The Sill", Crew = 50, Stores = 50, Due = 40 };
        var c = Idle(w); w.Picket.State = "standing"; w.Picket.Due = w.Turn + 20; Assert.True(Try(w, "picket", "send", c.Id)); return c;
    }
    private static Character AtHall(World w) { if (w.Halls.Count == 0) HallSystem.Tick(w); var c = Idle(w); Assert.True(Try(w, "hall", "send", w.Halls[0].Id + ":" + c.Id)); return c; }

    [Fact]
    public void Whoever_is_away_is_given_no_post_at_home()
    {
        foreach (var send in new Func<World, Character>[] { AtStation, AtHall })
        {
            var w = Start(); var c = send(w); var me = w.ProtagonistId; string away = Deeds.Away(w, c)!; Assert.Contains("away", away);
            var fleet = w.Fleets.Values.First(f => f.OwnerId == Mine(w).Id && f.AdmiralId != c.Id); Assert.Equal(away, new AssignAdmiralCommand(me, fleet.Id, c.Id).Refusal(Ctx(w))); Assert.Equal(away, FleetSystem.CaptainRefusal(w, fleet, c));
            var world = w.HoldingsOf(Mine(w).Id).First(h => h.IsPlanet); Assert.Equal(away, new AppointGovernorCommand(me, world.Id, c.Id).Refusal(Ctx(w))); Assert.Equal(away, HouseholdSystem.AssignRefusal(w, w.Protagonist, "steward", c)); Assert.DoesNotContain(c, HouseholdSystem.Eligible(w, Mine(w)));
            Assert.Equal(away, LadderSystem.Bar(w, Content.Offices, c, Content.Offices.Rungs[0])); Assert.DoesNotContain(c, GuestSystem.Table(w)); Assert.DoesNotContain(c, PicketSystem.CouldGo(w)); Assert.DoesNotContain(c, HallSystem.CouldGo(w));
        }
    }

    [Fact]
    public void Nobody_with_a_post_at_home_is_sent_away()
    {
        var w = Start(); var c = Idle(w); Assert.True(Deeds.Free(w, c)); var world = w.HoldingsOf(Mine(w).Id).First(h => h.IsPlanet); string was = world.GovernorId;
        world.GovernorId = c.Id; Assert.False(Deeds.Free(w, c)); world.GovernorId = was; Mine(w).Duties.Add(new Duty { Role = "advocate", HolderId = c.Id }); Assert.False(Deeds.Free(w, c)); Assert.DoesNotContain(c, HallSystem.CouldGo(w));
        Mine(w).Duties.RemoveAll(d => d.HolderId == c.Id); var f = w.Fleets.Values.First(f => f.OwnerId == Mine(w).Id); f.CaptainId = c.Id; Assert.False(Deeds.Free(w, c));
    }

    [Fact]
    public void An_heir_who_is_away_comes_home_to_be_the_head()
    {
        var w = Start(); var c = AtStation(w); DynastySystem.HandOver(w, c); Assert.NotEqual(c.Id, w.Picket!.KeeperId); Assert.NotNull(PicketSystem.Keeper(w)); Assert.DoesNotContain(PicketSystem.KeeperChar, c.Flags);
        w = Start(); c = AtHall(w); DynastySystem.HandOver(w, c); Assert.Equal("", w.Halls[0].PupilId); Assert.DoesNotContain(HallSystem.PupilChar, c.Flags);
    }

    [Fact]
    public void What_was_the_old_heads_own_goes_with_the_old_head()
    {
        var w = Start(); var heir = Idle(w); w.Habit = new HabitCaught { Trait = "Calm", FromId = heir.Id, Turn = w.Turn }; Deeds.Mark(w, CompanyHabits.Flag); GuestSystem.Comes(w, "judge"); var by = Deeds.Reach(w).First(h => h.Id != Mine(w).Id); HunterSystem.Hire(w, by);
        w.Protagonist!.Age = 40; w.Protagonist.Health = 90; Assert.True(Try(w, "hunter", "duel")); Assert.Contains(w.WorldFlags, f => f.StartsWith(DuelCalls.Agreed)); DynastySystem.HandOver(w, heir);
        Assert.Null(w.Habit); Assert.DoesNotContain(CompanyHabits.Flag, w.WorldFlags); Assert.Equal(heir.Id, w.Guest!.BesideId); Assert.DoesNotContain(w.WorldFlags, f => f.StartsWith(DuelCalls.Agreed));
    }

    [Fact]
    public void People_of_no_house_are_not_married_off()
    {
        var w = Start(); var guest = GuestSystem.Comes(w, "surgeon"); var other = w.LivingCharacters().First(c => c.HouseId.Length > 0 && c.HouseId != Mine(w).Id && c.Sex != guest.Sex && c.Age >= 18);
        Assert.Contains("of no house", new ProposeMarriageCommand(Economy.HeadOf(w, w.House(other.HouseId)!)!.Id, other.Id, guest.Id).Refusal(Ctx(w)));
    }

    [Fact]
    public void Only_one_person_at_a_time_is_the_keeper_of_the_reports()
    {
        var w = Start(); var c = AtStation(w); w.Turn += PicketSystem.Term; PicketSystem.Tick(w); Assert.Contains(PicketSystem.HomeFlag, w.WorldFlags); Assert.Equal(c.Id, Assert.Single(w.Characters.Values, x => x.Flags.Contains(PicketSystem.KeeperChar)).Id);
        w.Turn = w.Picket!.Due - 1; w.Picket.Warned = false; PicketSystem.Tick(w); Assert.Equal(w.Picket.KeeperId, Assert.Single(w.Characters.Values, x => x.Flags.Contains(PicketSystem.KeeperChar)).Id);
    }

    private static World Spoken() { for (ulong s = 7; s < 14; s++) { var w = Start(s); for (int i = 0; i < 40 && w.Speaker == null; i++) { w.Turn++; SpeakerSystem.Tick(w); } if (w.Speaker != null) return w; } throw new Xunit.Sdk.XunitException("nobody was sent"); }
    [Fact]
    public void A_promise_taken_back_costs_what_a_promise_broken_does()
    {
        var w = Spoken(); var s = w.Speaker!; s.Regard = 80; Assert.True(Try(w, "speaker", "promise")); int kept = s.Regard, stood = Mine(w).Legitimacy; Assert.Contains("because you promised", Deeds.Get(w, "speaker", "refuse")!.Words); Assert.True(Try(w, "speaker", "refuse")); Assert.Equal(kept - 25, s.Regard); Assert.Equal(stood - 3, Mine(w).Legitimacy);
    }
    [Fact]
    public void Nobody_speaks_for_a_region_that_has_left()
    {
        var w = Spoken(); string nation = w.Nations.First(n => n.OnMap).HouseId; foreach (var h in SpeakerSystem.Worlds(w, w.Speaker!)) h.OwnerId = nation; w.HoldingsChanged(); w.Turn++; SpeakerSystem.Tick(w); Assert.Null(w.Speaker); Assert.DoesNotContain(w.WorldFlags, f => f.StartsWith("stirs_speaker"));
    }

    [Fact]
    public void The_great_work_stops_when_its_star_is_lost_and_says_only_what_it_does()
    {
        var w = Start(); for (int i = 0; i < 30 && w.Vast == null; i++) { w.Turn++; VastSystem.Tick(w); } var v = w.Vast!; v.Feeling = 40; v.Done = VastSystem.PerStage - 1; Assert.DoesNotContain("a year is saved", Deeds.Get(w, "vast", "pay")!.Words); v.Done = 0; Assert.Contains("a year is saved", Deeds.Get(w, "vast", "pay")!.Words);
        var at = w.PlanetOf(v.SystemId)!; string had = at.OwnerId; at.OwnerId = w.Nations.First(n => n.OnMap).HouseId; w.HoldingsChanged(); w.Turn++; VastSystem.Tick(w); Assert.Equal("halted", v.State); Assert.False(Try(w, "vast", "pay")); w.Turn++; VastSystem.Tick(w); Assert.Equal("halted", v.State);
        at.OwnerId = had; w.HoldingsChanged(); w.Turn++; VastSystem.Tick(w); Assert.Equal("building", v.State);
    }

    [Fact]
    public void A_guard_on_the_convoys_lapses_with_the_captain_it_was_set_against()
    {
        var w = Start(); var by = Deeds.Reach(w).First(h => h.Id != Mine(w).Id); HunterSystem.Hire(w, by); Assert.True(Try(w, "hunter", "guard")); Assert.False(Try(w, "hunter", "guard")); Assert.True(Try(w, "hunter", "payoff")); DynastySystem.Die(w, w.Hunter!.PersonId, "of a fever"); w.Turn++; HunterSystem.Tick(w); Assert.Null(w.Hunter); Assert.Equal(0, w.Counter("hunter_guard"));
        HunterSystem.Hire(w, by); Assert.True(Try(w, "hunter", "guard")); w.Turn += 10; Assert.Null(Deeds.Get(w, "hunter", "guard")!.No);
    }

    [Fact]
    public void Nobody_is_sworn_to_march_on_themselves()
    {
        var w = Start(); var chair = Deeds.Chair(w)!; var h = Deeds.Reach(w).First(x => x.Id != chair.Id && x.Id != Mine(w).Id); MurmurSystem.Begin(w, h, Economy.HeadOf(w, h)!, "sword", ""); w.Murmur!.Friends.Add(chair.Id); w.Murmur.Friends.Add("a_house_that_is_gone"); MurmurSystem.Tidy(w); Assert.Empty(w.Murmur.Friends);
    }

    [Fact]
    public void A_house_that_goes_back_to_its_seat_is_counted_again()
    {
        var w = Start(); var s = Deeds.Of(w)!.Senate; var houses = Deeds.Reach(w).Where(h => h.Id != Deeds.Chair(w)?.Id && h.Id != Mine(w).Id && s.Weight(w, h.Id) > 0).Take(3).ToList(); var law = Content.Policies.Laws.First(l => l.Scope == "senate"); var b = BandSystem.Sign(w, houses[0], houses.Skip(1).ToList(), law.Id, law.Options[^1].Id);
        BandSystem.Walk(w, b); int gone = b.SeatsLeft; Assert.True(gone > 0); Assert.True(Try(w, "band", "buy", houses[2].Id)); Assert.Equal(gone - s.Weight(w, houses[2].Id), b.SeatsLeft);
    }

    [Fact]
    public void A_colony_at_a_town_takes_the_town_in_and_keeps_its_name()
    {
        var w = Start(); TownSystem.Tick(w); var t = w.Towns.First(); t.Trades = true; w.Unlit?.Dark.Remove(t.SystemId); int told = w.News.Count; var h = SystemWorks.Settle(w, Content.Holdings, Mine(w), t.SystemId)!; Assert.Equal(t.Name, h.Name); Assert.DoesNotContain(t, w.Towns); Assert.Contains(w.News.Skip(told), n => n.Text.Contains(t.Name)); Assert.Contains(t.Name, w.History[^1].Text);
    }

    [Fact]
    public void Officers_do_not_offer_to_refit_ships_that_there_are_not()
    {
        var w = Start(); EstatePurses.Tick(w); w.EstatePurses["officers"].Money = 90; PolicySystem.Sway(w, Mine(w).Id, "officers", 200); Assert.Null(Deeds.Get(w, "estate", "ask", "officers")!.No);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == Mine(w).Id).ToList()) w.Fleets.Remove(f.Id); Assert.Contains("no ships", Deeds.Get(w, "estate", "ask", "officers")!.No);
    }

    [Fact]
    public void Ships_whose_leave_runs_out_are_told_and_have_a_year_to_come_away()
    {
        var w = Start(); var n = PassageSystem.Skies(w).First(n => !n.AtWar && !w.AtWar(Mine(w).Id, n.HouseId)); n.Disposition = 10; string at = w.HoldingsOf(n.HouseId).First(h => h.IsPlanet).SystemId;
        var f = new Fleet { Id = "f_far", Name = "The Third Line", OwnerId = Mine(w).Id, SystemId = at, Ships = new() { ["frigate"] = 3 } }; f.Recount(); w.Fleets[f.Id] = f; w.Passages.Add(new Passage { NationId = n.Id, Until = w.Turn });
        PassageSystem.Tick(w); Assert.Equal(10, n.Disposition); int told = w.News.Count; w.Turn++; PassageSystem.Tick(w); Assert.Equal(10, n.Disposition); Assert.Contains(w.News.Skip(told), x => x.Text.Contains("within the year")); w.Turn++; PassageSystem.Tick(w); Assert.Equal(10 - PassageSystem.First, n.Disposition);
    }

    [Fact]
    public void A_fleet_at_the_edge_of_the_dark_charts_it_without_going_in()
    {
        // the year once would not open: stars two lanes off were charted, and the fleet that had done it was looked for among those in the wilds
        var w = Start(); var g = w.Galaxy!; var wild = NationSystem.Wilds(w); var edge = g.Systems.Keys.OrderBy(s => s, StringComparer.Ordinal).First(s => !wild.Contains(s) && g.Neighbors(s).Any(wild.Contains)); w.Unlit!.Dark.Add(g.Neighbors(edge).First(wild.Contains));
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == Mine(w).Id)) { f.SystemId = edge; f.Track.Clear(); } UnlitSystem.Tick(w); Assert.Contains(w.News, n => n.Text.Contains("on your charts"));
    }

    [Fact]
    public void An_edict_that_does_its_work_at_once_says_what_it_did()
    {
        var d = Content.Edicts.Defs.First(d => d.Id == "collectors_early"); Assert.Empty(d.Effects); Assert.Contains("credits", EdictSystem.NowSays(d, "every world"));
    }
}
