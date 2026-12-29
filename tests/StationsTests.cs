using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The council that works together or does not, the estates' purses, the posting nobody wants, and the start aboard somebody else's ship (docs/CABINET.md, ESTATES.md, PICKET.md, RANKS.md).</summary>
public class StationsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc) Start(string start = "the_old_lion", ulong seed = 7, bool grown = false)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), seed); if (grown) GalaxyGrowth.Grow(w, Content, "", "");
        return (w, new TurnController(w, Content));
    }
    private static bool Try(World w, string of, string act, string target = "") => new CommandExecutor().TryExecute(new DeedCommand(w.ProtagonistId, of, act, target), new CommandContext(w, TestContent.Rng()));
    private static House Mine(World w) => w.House(w.Protagonist!.HouseId)!;
    private static (Character a, Character b) Seat(World w, string ra, string rb)
    {
        var h = Mine(w); h.Duties.Clear(); var who = w.LivingCharacters().Where(c => c.HouseId == h.Id && c.Id != w.ProtagonistId && c.Age >= 18).OrderBy(c => c.Id, StringComparer.Ordinal).Take(2).ToList();
        h.Duties.Add(new Duty { Role = ra, HolderId = who[0].Id, Since = 0 }); h.Duties.Add(new Duty { Role = rb, HolderId = who[1].Id, Since = 0 }); foreach (var c in who) c.NatureTraits.Clear(); Feel(w, who[0], who[1], 0); return (who[0], who[1]);
    }
    private static void Feel(World w, Character a, Character b, int d) { foreach (var (x, y) in new[] { (a, b), (b, a) }) { int now = w.GetRelationship(x.Id, y.Id)?.Disposition ?? 0; RegardBook.Move(w, x.Id, y.Id, d - now, RegardBook.Office); } }

    [Fact]
    public void Two_friends_on_the_council_do_their_posts_better_and_two_who_quarrel_do_them_worse()
    {
        var (w, _) = Start(); var (a, b) = Seat(w, "chancellor", "advocate"); Feel(w, a, b, 50); int alone = HouseholdSystem.Fit(a, "chancellor");
        Assert.True(CabinetSystem.Pairs(w, Mine(w)).Single().Good); Assert.Equal(alone + 1, CabinetSystem.Craft(w, a, "chancellor"));
        Feel(w, a, b, -50); Assert.True(CabinetSystem.Pairs(w, Mine(w)).Single().Bad); Assert.Equal(Math.Max(0, alone - 1), CabinetSystem.Craft(w, a, "chancellor"));
    }

    [Fact]
    public void A_quarrel_on_the_council_comes_to_the_head_and_a_word_settles_it()
    {
        var (w, _) = Start(); w.Turn = 5; var (a, b) = Seat(w, "steward", "marshal"); Feel(w, a, b, -30); CabinetSystem.Tick(w);
        Assert.Equal(CabinetSystem.KeyOf(a.Id, b.Id), w.CouncilQuarrel); Assert.Contains("stirs_council_row", w.WorldFlags); Assert.NotEqual("", Deeds.Fact(w, "council_why"));
        w.PoolsFor(w.ProtagonistId).Influence = 5; Assert.True(Try(w, "council", "apart")); Assert.Null(w.CouncilQuarrel); Assert.DoesNotContain("stirs_council_row", w.WorldFlags); Assert.False(CabinetSystem.Pairs(w, Mine(w)).Single().Bad);
        w.Turn += CabinetSystem.Lasts; Assert.True(CabinetSystem.Pairs(w, Mine(w)).Single().Bad);
    }

    [Fact]
    public void An_estate_that_hates_the_house_says_so_a_year_before_it_spends_and_may_be_talked_round()
    {
        var (w, _) = Start(); w.Turn = 6; Mine(w).Treasury.Credits = 100; EstatePurses.Tick(w); foreach (var p in w.EstatePurses.Values) p.Money = 10; w.EstateMeans = null; w.EstatePurses["merchants"].Money = 80; w.WorldCounters["estate_spent_last"] = 0;
        PolicySystem.Sway(w, Mine(w).Id, "merchants", -200); EstatePurses.Tick(w); Assert.Equal(("merchants", "against"), (w.EstateMeans!.Estate, w.EstateMeans.Way)); Assert.Contains("stirs_estate_against:merchants", w.WorldFlags);
        Assert.True(Try(w, "estate", "ease", "merchants")); Assert.Null(w.EstateMeans); Assert.False(Try(w, "estate", "ease", "merchants"));
    }

    [Fact]
    public void An_estate_left_alone_spends_what_it_said_and_its_purse_pays()
    {
        var (w, _) = Start(); w.Turn = 6; EstatePurses.Tick(w); w.EstatePurses["merchants"].Money = 80; w.EstateMeans = new EstateIntent { Estate = "merchants", Way = "for", Since = 6 }; int before = Mine(w).Treasury.Credits, had = w.EstatePurses["merchants"].Money;
        EstatePurses.Tick(w); Assert.Equal(before + 15, Mine(w).Treasury.Credits); Assert.True(w.EstatePurses["merchants"].Money < had); Assert.Contains("your treasury", w.EstatePurses["merchants"].Did); Assert.Contains("credits", w.EstatePurses["merchants"].Did);
    }

    [Fact]
    public void Only_one_estate_is_leaned_on_in_a_year()
    {
        var (w, _) = Start(); w.Turn = 6; EstatePurses.Tick(w); foreach (var p in w.EstatePurses.Values) p.Money = 80; w.EstateMeans = null;
        Assert.True(Try(w, "estate", "squeeze", "commons")); Assert.False(Try(w, "estate", "squeeze", "merchants")); w.Turn++; Assert.True(Try(w, "estate", "squeeze", "merchants"));
    }

    private static World Lamp()
    {
        for (ulong seed = 3; seed < 12; seed++) { var (w, tc) = Start("the_old_lion", seed, true); tc.BeginTurn(); w.Turn = 8; PicketSystem.Tick(w); if (w.Picket != null) { Mine(w).Treasury.Credits = 300; Mine(w).Treasury.Manpower = 60; return w; } }
        throw new Xunit.Sdk.XunitException("no game of nine had a station");
    }

    [Fact]
    public void The_station_that_is_sent_what_it_asked_for_holds_and_the_one_forgotten_goes_dark()
    {
        var w = Lamp(); var p = w.Picket!; p.Crew = 25; p.Stores = 15; p.Warned = true; p.Due = w.Turn; Assert.True(Try(w, "picket", "stores")); Assert.True(Try(w, "picket", "stores")); Assert.True(Try(w, "picket", "men")); Assert.True(PicketSystem.Strength(w) >= PicketSystem.Need(p));
        PicketSystem.Tick(w); Assert.Equal("standing", w.Picket!.State); Assert.Equal(1, w.Picket.Held); Assert.Contains("stirs_picket_held", w.WorldFlags);
        w = Lamp(); p = w.Picket!; var keeper = PicketSystem.Keeper(w)!; p.Crew = 10; p.Stores = 0; p.Due = w.Turn; PicketSystem.Tick(w); Assert.Equal("dark", p.State); Assert.False(keeper.Alive);
        Assert.True(Try(w, "picket", "relight")); Assert.Equal("standing", p.State); Assert.True(PicketSystem.Keeper(w)!.Alive);
    }

    [Fact]
    public void One_of_the_house_may_be_sent_to_keep_it_and_is_away()
    {
        var w = Lamp(); var could = PicketSystem.CouldGo(w).First(); Assert.True(Try(w, "picket", "send")); Assert.True(PicketSystem.Ours(w)); Assert.Equal(could.Id, w.Picket!.KeeperId); Assert.True(Try(w, "picket", "home")); Assert.False(PicketSystem.Ours(w));
    }

    [Fact]
    public void The_middle_watch_begins_aboard_somebody_elses_ship_with_an_order_to_answer()
    {
        var (w, tc) = Start("the_middle_watch"); Assert.Equal(1, w.Berth!.Rung); Assert.Equal("Anselm Rook", BerthSystem.Captain(w)!.Name); Assert.DoesNotContain(w.Fleets.Values, f => f.OwnerId == Mine(w).Id);
        var told = tc.BeginTurn(); Assert.Contains(told, b => b.Fired.Def.Conditions.OfType<Praetoria.Core.Events.WorldFlagCondition>().Any(c => c.Flag.StartsWith("stirs_berth:"))); Assert.NotNull(BerthSystem.Now(w));
        int noticed = w.Berth.Noticed; Assert.True(Try(w, "berth", "obey")); Assert.Equal(noticed + BerthSystem.ObeyNoticed, w.Berth.Noticed); Assert.False(Try(w, "berth", "refuse"));
    }

    [Fact]
    public void Those_who_are_noticed_rise_to_a_ship_of_their_own()
    {
        var (w, _) = Start("the_middle_watch"); var b = w.Berth!;
        for (w.Turn = 1; w.Turn < 40 && b.State == "serving"; w.Turn++) { BerthSystem.BeginYear(w); b.Noticed = Math.Min(100, b.Noticed + 10); BerthSystem.EndYear(w); }
        Assert.Equal((3, "offered"), (b.Rung, b.State)); Assert.True(w.Protagonist!.CareerRank >= 3); Assert.True(Try(w, "berth", "accept"));
        Assert.Equal("ashore", b.State); Assert.Contains(w.Fleets.Values, f => f.AdmiralId == w.ProtagonistId && f.Strength == BerthSystem.Hulls); Assert.False(BerthSystem.Serving(w)); Assert.Contains("berth_done", w.WorldFlags);
    }

    [Fact]
    public void An_order_left_unanswered_is_done_as_the_year_ends()
    {
        var (w, _) = Start("the_middle_watch"); w.Turn = 1; BerthSystem.BeginYear(w); var o = BerthSystem.Now(w)!; BerthSystem.EndYear(w); Assert.Equal("obey", w.Berth!.Did); Assert.Contains(o.Says, w.Berth.Record[0]);
        w.Turn = 2; BerthSystem.BeginYear(w); Assert.NotEqual(o.Id, BerthSystem.Now(w)!.Id);
    }

    [Fact]
    public void All_of_it_is_kept_in_a_save()
    {
        var (w, _) = Start("the_middle_watch"); w.Turn = 1; BerthSystem.BeginYear(w); w.Picket = new Picket { SystemId = "x", Name = "The Sill", Crew = 7 }; w.EstatePurses["commons"] = new EstatePurse { Money = 33 }; w.CouncilWords.Add(new CouncilWord { Key = "a|b", Kind = "apart", Until = 9 });
        string path = Path.GetTempFileName(); SaveSystem.Save(w, path); var back = SaveSystem.Load(path); File.Delete(path);
        Assert.Equal(w.Berth!.Order, back.Berth!.Order); Assert.Equal(7, back.Picket!.Crew); Assert.Equal(33, back.EstatePurses["commons"].Money); Assert.Equal("a|b", back.CouncilWords.Single().Key);
    }
}
