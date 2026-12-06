using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The year's story (the persona loop, round 1, area B; docs/EVENTS.md, "The year's story", "The real moments", "The moments'
/// words", "Paintings for the moments"): the year in brief tells every vote, the count of every office, the wars beyond and the levies;
/// the real moments are cards; the banner goes to the heaviest; one story's cards stand in the order it happened; no kind shows the same
/// painting twice running; every card has words of its own and a closing line that does not come again.</summary>
public class R1StoryBTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    /// <summary>The Old Lion in its first year: Aurel, head at 68; Helene his wife; Corvin their son and heir.</summary>
    private static (World w, TurnController tc, House house, Character me) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static void NextYear(World w) { w.Turn++; YearInBrief.Mark(w); }
    private static House Foe(World w, House mine, int nth = 0) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).Skip(nth).First();
    private static void Plain(string s) { Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotMatch(@"\(-\d", s); Assert.DoesNotContain("  ", s); }

    // ---------------- B-04, B-07: a war declared as the year turned is shown once, in its year ----------------

    [Fact]
    public void A_war_declared_as_the_year_turned_is_a_card_once_and_in_its_year()
    {
        var (w, tc, house, _) = Start();
        var foe = Foe(w, house);
        NextYear(w); w.Turning = true;   // the turn of the year: the war is declared as the year opens, and is the year that ended's
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        var war = w.Wars.Single(x => x.Between(house.Id, foe.Id));
        Assert.True(war.BegunAtTurn); Assert.Equal(w.Turn - 1, war.SinceYear);
        w.Turning = false;
        var card = Assert.Single(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.War);
        Assert.Equal($"{foe.Name} declares war", card.Title); Assert.NotEmpty(card.Why); Assert.NotEmpty(card.Close);
        Assert.Single(YearInBrief.For(w, Content), l => l.Kind == YearInBrief.War && l.Text.Contains("declared war on your house"));   // told once
        NextYear(w);   // and not again a year later
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind is YearMoments.War or YearMoments.PeaceBroken);
    }

    // ---------------- B-08: the peace did not hold ----------------

    [Fact]
    public void A_war_from_the_same_house_within_ten_years_of_a_peace_is_the_peace_broken()
    {
        var (w, tc, house, _) = Start();
        var foe = Foe(w, house);
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        NextYear(w); NextYear(w);
        tc.Fleets.MakePeace(w, foe.Id, house.Id, terms: false);
        var peace = w.PastWars.Single(x => x.Between(house.Id, foe.Id)); int made = peace.EndedYear;
        NextYear(w); NextYear(w);
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.PeaceBroken);
        Assert.Equal("The peace did not hold", m.Title); Assert.True(m.Weight >= YearMoments.CardAt);
        Assert.Contains($"It breaks the peace made in year {made}", m.Text);
        Assert.StartsWith($"The peace of year {made} is torn up.", m.Why);
        Assert.Equal("broken-peace", m.Scene); Plain(m.Text); Plain(m.Why);
        Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Kind == YearMoments.War);
    }

    // ---------------- B-05: the banner goes to the heaviest ----------------

    [Fact]
    public void A_year_with_a_birth_and_a_rank_risen_puts_the_rank_in_the_banner()
    {
        var (w, _, house, me) = Start();
        string was = house.Title; int rank = Praetoria.Core.Progression.Title.RankOf(was);
        house.Title = Praetoria.Core.Progression.Title.OfRank(rank - 1); YearInBrief.Mark(w);   // the year opened a rank lower
        house.Title = was;
        var helene = w.Characters["helene_castellan"];
        var kid = new Character { Id = "t_kid", Name = "Marcus Castellan", HouseId = house.Id, Age = 0, Sex = "male", FatherId = me.Id, MotherId = helene.Id };
        w.Characters[kid.Id] = kid; house.Members.Add(kid.Id);
        NextYear(w);
        var all = YearMoments.For(w, Content);
        Assert.Contains(all, m => m.Kind == YearMoments.Birth); Assert.Contains(all, m => m.Kind == YearMoments.RankWon);
        Assert.True(YearMoments.RankRises > YearMoments.ChildBorn);
        Assert.Equal(YearMoments.RankWon, YearInBrief.Greatest(w, Content)!.Kind);
        // and it is a card, before the birth
        var cards = YearMoments.Cards(w, Content);
        Assert.True(cards.FindIndex(c => c.Kind == YearMoments.RankWon) < Math.Max(0, cards.FindIndex(c => c.Kind == YearMoments.Birth)) || cards.All(c => c.Kind != YearMoments.Birth));
    }

    // ---------------- B-04: the consulship, your motion carried, your enemy dead, your ambition won ----------------

    [Fact]
    public void The_head_elected_consul_is_a_card_with_both_consuls_and_the_count()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var other = Economy.HeadOf(w, foe)!;
        var third = Foe(w, house, 1);
        w.Offices.RemoveAll(o => o.OfficeId.StartsWith("consul", StringComparison.Ordinal));
        w.Offices.Add(new OfficeHolding { OfficeId = "consul_senior", HouseId = house.Id, CharacterId = me.Id, SinceTurn = w.Turn });
        w.Offices.Add(new OfficeHolding { OfficeId = "consul_junior", HouseId = foe.Id, CharacterId = other.Id, SinceTurn = w.Turn });
        w.ConsulCounts.Add(new CountRecord { Turn = w.Turn, RungId = "consul_senior", Rung = "Senior Consul", CharacterId = me.Id, Name = me.Name, HouseId = house.Id, Votes = 61, Won = true });
        w.ConsulCounts.Add(new CountRecord { Turn = w.Turn, RungId = "consul_junior", Rung = "Junior Consul", CharacterId = other.Id, Name = other.Name, HouseId = foe.Id, Votes = 40, Won = true });
        w.ConsulCounts.Add(new CountRecord { Turn = w.Turn, Name = third.Name, HouseId = third.Id, Votes = 22 });
        NextYear(w);
        var card = Assert.Single(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.Consul);
        Assert.Equal("You are consul", card.Title); Assert.Equal("The consulship", card.Kicker); Assert.Equal(YearMoments.ConsulElected, card.Weight);
        Assert.StartsWith("You are elected Senior Consul with 61 votes.", card.Text);
        Assert.Contains($"{other.Name} of {foe.Name} sits beside you as Junior Consul, with 40.", card.Text);
        Assert.Contains($"The first left out was {third.Name}", card.Text);
        Assert.Contains(card.Around, f => f.Id == other.Id); Assert.Equal("consuls", card.Scene); Plain(card.Text);
        // the count in the brief, under the Senate, the house's own set forward
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.TheCount && l.Text.StartsWith("The consuls:"));
        Assert.True(line.Bold); Assert.Contains("the first left out was", line.Text); Assert.Contains("18 votes short", line.Text);
    }

    [Fact]
    public void The_heads_own_motion_carried_is_a_card_and_the_first_bold_line_of_the_senate()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var whipped = Foe(w, house, 1);
        var mine = new Motion { Id = "m_t1", Kind = "relief", ProposerHouseId = house.Id, TargetId = w.Galaxy!.Regions.OrderBy(r => r.Id, StringComparer.Ordinal).First().Id, ProposedTurn = w.Turn,
            Resolved = true, Passed = true, ForWeight = 95, AgainstWeight = 79, ResolvedTurn = w.Turn };
        mine.Votes[foe.Id] = -1; mine.Votes[whipped.Id] = 1; mine.Lobby[whipped.Id] = 2; mine.Lobbied.Add(house.Id + "→" + whipped.Id);
        var theirs = new Motion { Id = "m_t2", Kind = "censure", ProposerHouseId = foe.Id, TargetId = house.Id, ProposedTurn = w.Turn, Resolved = true, Passed = false, ForWeight = 60, AgainstWeight = 80, ResolvedTurn = w.Turn };
        theirs.Votes[house.Id] = -1;
        w.Motions.Add(theirs); w.Motions.Add(mine);
        NextYear(w);
        var card = Assert.Single(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.Act);
        Assert.Equal("Your motion carries", card.Title); Assert.Contains("carried 95 to 79", card.Text); Assert.Contains(foe.Name, card.Why);
        var votes = YearInBrief.For(w, Content).Where(l => l.Part == YearInBrief.Votes).ToList();
        Assert.Equal(2, votes.Count);
        Assert.True(votes[0].Bold); Assert.Contains("moved by your house: carried 95 to 79.", votes[0].Text); Assert.Contains($"Your whips turned {whipped.Name}.", votes[0].Text);
        Assert.True(votes[1].Bold); Assert.Contains($"Censure: {house.Name}", votes[1].Text); Assert.Contains("thrown out, 60 to 80. Your house voted against it.", votes[1].Text);
        Assert.All(votes, l => { Assert.Equal("senate:chamber", l.Target); Plain(l.Text); });
    }

    [Fact]
    public void The_death_of_the_heads_chief_enemy_is_a_quiet_card_in_grey()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var enemy = Economy.HeadOf(w, foe)!;
        RegardBook.Move(w, enemy.Id, me.Id, -60, RegardBook.Slight);
        foreach (var r in w.Relationships.Where(r => r.ToId == me.Id && r.FromId != enemy.Id && r.Disposition < -60)) r.Disposition = 0;
        DynastySystem.Die(w, enemy.Id, "of a fever");
        Assert.True(w.WorldCounters.ContainsKey(YearMoments.ChiefFoeDiedPrefix + enemy.Id));
        NextYear(w);
        var card = Assert.Single(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.Enemy);
        Assert.Equal($"{enemy.Name} is dead", card.Title); Assert.Equal("Let it pass", card.Button); Assert.Equal("funeral-3", card.Scene);
        Assert.Contains("never forgot your slight", card.Why);
    }

    [Fact]
    public void The_heads_ambition_won_in_the_year_is_a_card()
    {
        var (w, _, _, me) = Start();
        me.Ambition = "amass_a_fortune"; me.Purse = 0; YearInBrief.Mark(w);
        me.Purse = AmbitionSystem.FortuneAt + 1;
        NextYear(w);
        var card = Assert.Single(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.Ambition);
        Assert.Equal("What you wanted", card.Title); Assert.Equal(YearMoments.AmbitionWon, card.Weight);
        NextYear(w);   // won once is told once
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind == YearMoments.Ambition);
    }

    // ---------------- B-07: one story in the order it happened ----------------

    [Fact]
    public void A_war_won_and_the_war_that_follows_it_stand_in_the_order_they_happened()
    {
        var (w, tc, house, _) = Start();
        var foe = Foe(w, house);
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        var first = w.Wars.Single(x => x.Between(house.Id, foe.Id)); first.AddScore(house.Id, 3);
        NextYear(w); NextYear(w);
        tc.Fleets.MakePeace(w, house.Id, foe.Id, terms: false);   // the war won, this year
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);                 // and the same house declares again, the same year
        NextYear(w);
        var story = YearMoments.For(w, Content).Where(m => m.House == foe.Id && m.Kind is YearMoments.WarWon or YearMoments.WarOver or YearMoments.WarLost or YearMoments.PeaceBroken or YearMoments.War).ToList();
        Assert.Equal(2, story.Count);
        Assert.True(story[0].Kind is YearMoments.WarWon or YearMoments.WarOver, story[0].Kind);
        Assert.Equal(YearMoments.PeaceBroken, story[1].Kind);
        Assert.Contains("the same year", story[1].Text);
    }

    // ---------------- B-08, B-09: the paintings and the closing lines ----------------

    [Fact]
    public void Every_kind_that_comes_again_has_three_paintings_and_each_exists()
    {
        string scenes = Path.Combine(Path.GetDirectoryName(Root)!, "src", "Web", "wwwroot", "img", "scenes");
        foreach (var kind in new[] { YearMoments.War, YearMoments.WarWon, YearMoments.Birth, YearMoments.Death, YearMoments.Marriage, YearMoments.Election, YearMoments.RankWon })
        {
            var v = SceneArt.Variants(kind);
            Assert.True(v.Count >= 3, kind); Assert.Equal(v.Count, v.Distinct().Count()); Assert.Equal(SceneArt.ForMoment(kind), v[0]);
        }
        foreach (var kind in YearMoments.Kinds)
            foreach (var scene in SceneArt.Variants(kind)) { Assert.Contains(scene, SceneArt.Scenes); Assert.True(File.Exists(Path.Combine(scenes, scene + ".webp")), scene); }
    }

    [Fact]
    public void Two_moments_of_one_kind_in_a_year_never_stand_on_the_same_painting()
    {
        var (w, _, house, me) = Start();
        var helene = w.Characters["helene_castellan"]; var corvin = w.Characters["corvin_castellan"];
        foreach (var (id, father) in new[] { ("t_a", me), ("t_b", corvin) })
        {
            var kid = new Character { Id = id, Name = "Child " + id, HouseId = house.Id, Age = 0, Sex = "female", FatherId = father.Id, MotherId = father == me ? helene.Id : "" };
            w.Characters[kid.Id] = kid; house.Members.Add(kid.Id);
        }
        NextYear(w);
        var all = YearMoments.For(w, Content);
        for (int i = 1; i < all.Count; i++) Assert.NotEqual(all[i - 1].Scene, all[i].Scene);
        var births = all.Where(m => m.Kind == YearMoments.Birth).ToList();
        Assert.Equal(2, births.Count); Assert.NotEqual(births[0].Scene, births[1].Scene); Assert.Equal(new[] { 0, 1 }, births.Select(b => b.Nth).ToArray());
    }

    [Fact]
    public void Each_kind_has_six_closing_lines_none_said_twice_while_the_pool_lasts()
    {
        foreach (var (kind, pool) in MomentWords.Pools)
        {
            Assert.True(pool.Length >= 6, kind); Assert.Equal(pool.Length, pool.Distinct().Count());
            foreach (var line in pool) { Plain(line); Assert.DoesNotContain("god", line.ToLowerInvariant().Split(' ', ',', '.')); }
            var said = Enumerable.Range(0, pool.Length).Select(n => MomentWords.Close(kind, n, 12345)).ToList();
            Assert.Equal(pool.Length, said.Distinct().Count());
        }
        foreach (var kind in YearMoments.Kinds) Assert.NotEmpty(MomentWords.Close(kind, 0, 0));
    }

    [Fact]
    public void The_moments_seen_are_counted_as_each_year_opens_so_the_next_one_moves_on()
    {
        var (w, _, house, me) = Start();
        var helene = w.Characters["helene_castellan"];
        var kid = new Character { Id = "t_one", Name = "Lucia Castellan", HouseId = house.Id, Age = 0, Sex = "female", FatherId = me.Id, MotherId = helene.Id };
        w.Characters[kid.Id] = kid; house.Members.Add(kid.Id);
        w.Turn++; YearInBrief.Mark(w, Content);
        var first = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.Birth);
        Assert.Equal(0, first.Nth); Assert.Equal(1, w.Counter(YearMoments.SeenKey(YearMoments.Birth)));
        kid.Age = 1;
        var next = new Character { Id = "t_two", Name = "Tiberia Castellan", HouseId = house.Id, Age = 0, Sex = "female", FatherId = me.Id, MotherId = helene.Id };
        w.Characters[next.Id] = next; house.Members.Add(next.Id);
        w.Turn++; YearInBrief.Mark(w, Content);
        var second = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.Birth);
        Assert.Equal(1, second.Nth); Assert.NotEqual(first.Scene, second.Scene); Assert.NotEqual(first.Close, second.Close);
    }

    // ---------------- B-01, B-02, B-03, B-11: the brief's sections ----------------

    [Fact]
    public void The_count_names_every_office_filled_where_the_last_seat_went_and_the_house_marked()
    {
        var (w, _, house, me) = Start();
        var a = Foe(w, house); var b = Foe(w, house, 1); var c = Foe(w, house, 2);
        void Stood(House h, string name, int votes, bool won) => w.Counts.Add(new CountRecord { Turn = w.Turn, RungId = "quaestor", Rung = "Quaestor", CharacterId = Economy.HeadOf(w, h)!.Id, Name = name, HouseId = h.Id, Votes = votes, Won = won });
        Stood(a, "Gaius Ahead", 30, true); Stood(b, "Livia Second", 28, true); Stood(house, me.Name, 9, false); Stood(c, "Vibia Severin", 12, false);
        NextYear(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.TheCount && l.Text.StartsWith("Quaestor"));
        Assert.Equal("Quaestor, 2 seats: Gaius Ahead 30, Livia Second 28. The last seat went at 28; Vibia Severin, with 12, was third of four. " + me.Name + " of your house had 9, fourth.", line.Text);
        Assert.True(line.Bold); Assert.Equal(YearInBrief.Senate, line.Kind); Plain(line.Text);
    }

    [Fact]
    public void A_house_with_no_worlds_is_never_told_its_worlds_can_muster_no_more_and_the_line_is_under_works()
    {
        var (w, _, house, _) = Start();
        string says = Economy.MusterSays(w, house.Id, 20);
        Assert.StartsWith("Your worlds can muster no more", says);
        foreach (var h in w.HoldingsOf(house.Id).ToList()) h.OwnerId = "";
        string none = Economy.MusterSays(w, house.Id, 20);
        Assert.StartsWith("Your house holds no world to muster from", none); Assert.DoesNotContain(" 0 ", none);
        Assert.Contains("no manpower at all", Economy.MusterSays(w, house.Id, 0));
        w.Tell("info", none, "planets", house.Id);
        NextYear(w); w.ActionFrom = w.NewsSeq;
        Assert.Contains(YearInBrief.For(w, Content), l => l.Text == none && l.Kind == YearInBrief.Works);
    }

    [Fact]
    public void What_the_house_was_told_in_the_months_of_the_year_comes_into_its_brief()
    {
        var (w, tc, _, _) = Start();
        w.Tell("info", "The Iron Wolves have left your service: their year is up. They sail for Drydock Nine", "military");
        tc.EndTurn(); tc.BeginTurn();
        Assert.Contains(YearInBrief.For(w, Content), l => l.Kind == YearInBrief.War && l.Text.StartsWith("The Iron Wolves have left your service"));
        tc.EndTurn(); tc.BeginTurn();   // and a year later it is gone
        Assert.DoesNotContain(YearInBrief.For(w, Content), l => l.Text.StartsWith("The Iron Wolves have left your service"));
    }

    [Fact]
    public void A_war_beyond_the_reach_begun_by_the_senate_is_in_the_war_section()
    {
        var (w, _, _, _) = Start();
        var d = Content.Nations.Defs.First(x => x.Name.Length > 0);
        w.History.Add(new HistoryEntry { Turn = w.Turn, Text = $"The Reach is at war with {d.Name}, on the motion of House Aurelian. The fleets that sail against it must beat 40 hulls; a score of 6 subdues it." });
        NextYear(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.Beyond);
        Assert.Equal($"The Reach is at war with {d.Name}, on the motion of House Aurelian.", line.Text); Assert.Equal(YearInBrief.War, line.Kind);
    }

    [Fact]
    public void The_banners_line_is_not_said_again_under_its_section()
    {
        var (w, _, house, me) = Start();
        string was = house.Title; int rank = Praetoria.Core.Progression.Title.RankOf(was);
        house.Title = Praetoria.Core.Progression.Title.OfRank(rank - 1); YearInBrief.Mark(w); house.Title = was;
        NextYear(w);
        var lines = YearInBrief.For(w, Content); var top = YearInBrief.Greatest(w, Content);
        var told = YearInBrief.LineOf(lines, top);
        Assert.NotNull(told); Assert.Equal(top!.Line, told!.Text);
    }

    // ---------------- B-22: the plate is not the bride's to her own wedding ----------------

    [Fact]
    public void A_head_who_is_the_bride_sends_no_plate_to_her_own_wedding()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var head = Economy.HeadOf(w, foe)!;
        var groom = w.Characters["corvin_castellan"];
        for (int i = 0; i < 400; i++)
        {
            var bride = new Character { Id = "t_bride" + i, Name = "Bride " + i, HouseId = foe.Id, Age = 24, Sex = "female" };
            w.Characters[bride.Id] = bride; foe.HeadId = bride.Id;
            var plate = WealthSystem.WeddingGift(w, bride, groom, 0);
            if (plate != null) Assert.DoesNotContain(w.History, h => h.Text.StartsWith($"{bride.Name} of {foe.Name} sends plate"));
        }
        foe.HeadId = head.Id;
    }

    // ---------------- B-21: the love match said in more than one way ----------------

    [Fact]
    public void A_love_match_is_not_always_by_every_account_gladly()
    {
        var said = Enumerable.Range(0, 40).Select(i => CourtshipSystem.Gladly("a" + i, "b" + i)).Distinct().ToList();
        Assert.True(said.Count >= 4);
        Assert.Equal(CourtshipSystem.Gladly("x", "y"), CourtshipSystem.Gladly("x", "y"));
    }
}
