using Praetoria.Core;
using Praetoria.Core.Creation;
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
        Assert.StartsWith($"You are elected Senior Consul with 61 votes, to sit until the count of year {w.Turn - 1 - (w.Turn - 1) % ElectionSystem.Every + ElectionSystem.Every}.", card.Text);   // round 3: the term and what the chair brings
        Assert.Contains("From the chair you move a motion of your own each year, heard first and taking no place on the docket", card.Text);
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
        Assert.True(votes[0].Bold); Assert.Contains("moved by your house: carried 95 to 79.", votes[0].Text); Assert.Contains($"Your whip turned {whipped.Name}.", votes[0].Text);   // one whip, said as one (round 3)
        Assert.True(votes[1].Bold); Assert.Contains($"Censure: {house.Name}", votes[1].Text); Assert.Contains("thrown out, 60 to 80. Your house voted against it.", votes[1].Text);
        Assert.All(votes, l => { Assert.Equal("senate:chamber", l.Target); Plain(l.Text); });
    }

    [Fact]
    public void A_censure_carried_against_the_house_is_a_card_with_its_mover_its_cost_and_who_stood_with_you()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var friend = Foe(w, house, 1); var mover = Economy.HeadOf(w, foe)!;
        var m = new Motion { Id = "m_c1", Kind = "censure", ProposerHouseId = foe.Id, TargetId = house.Id, ProposedTurn = w.Turn, Resolved = true, Passed = true, ForWeight = 88, AgainstWeight = 71, ResolvedTurn = w.Turn };
        m.Votes[house.Id] = -1; m.Votes[friend.Id] = -1; m.Votes[foe.Id] = 1;
        w.Motions.Add(m); w.WorldCounters[SenateSystem.CensuredKey(house.Id)] = w.Turn + SenateSystem.CensureYears;
        RegardBook.Set(w, mover.Id, me.Id, -30, RegardBook.Suit);   // what the mover holds against you is the card's reason
        int until = w.Turn + SenateSystem.CensureYears;
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), x => x.Key == "against:" + m.Id);
        Assert.Equal("The Senate censures your house", card.Title); Assert.Equal("warn", card.Tone); Assert.Contains(card.Scene, SceneArt.Scenes);
        Assert.Contains("carried 88 to 71", card.Text); Assert.Contains($"moved by {foe.Name}", card.Text);
        Assert.Contains($"Until year {until} the house moves no motion", card.Why); Assert.Contains($"oratory counts {SenateSystem.CensureOratory} the less", card.Why);
        Assert.Equal(mover.Id, card.Lead[0].Id); Assert.Contains("moved it", card.Lead[0].Says);
        Assert.Contains(card.Around, f => f.Id == me.Id); Assert.Contains(card.Around, f => f.Id == Economy.HeadOf(w, friend)!.Id);
        Assert.Contains($"{friend.Name} voted with you, and nobody else of weight.", card.Why);
        Assert.Contains($"{mover.Name} has not forgotten the suit between your houses", card.Why);
        Assert.Equal("senate:chamber", card.Target); Assert.NotEmpty(card.Close);
        Plain(card.Text); Plain(card.Why);
        // one the house moved against itself, or one thrown out, is no such card
        m.Passed = false; Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Key == "against:" + m.Id);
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
        // the rung's true seats, and those the count left empty (persona playtest, round 2, D-04: "Quaestor, 2 seats" for a four-seat rung)
        Assert.Equal("Quaestor, 4 seats, two of them left empty for want of candidates: Gaius Ahead 30, Livia Second 28. The last seat went at 28; Vibia Severin, with 12, was third of four. " + me.Name + " of your house had 9, fourth.", line.Text);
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
        w.History.Add(new HistoryEntry { Turn = w.Turn, Text = $"The Reach is at war with {Counted.Mid(d.Name)}, on the motion of House Aurelian. The fleets that sail against it must beat 40 hulls; a score of 6 subdues it." });
        NextYear(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.Beyond);
        Assert.Equal($"The Reach is at war with {Counted.Mid(d.Name)}, on the motion of House Aurelian.", line.Text); Assert.Equal(YearInBrief.War, line.Kind);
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
            if (plate != null) Assert.DoesNotContain(w.History, h => h.Text.StartsWith($"{bride.Name} of {foe.Name} sent plate"));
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

    // ---------------- B-15: the Reach's past in the reports, paced through a life ----------------

    private static readonly string[] LoreReports = { "the_unsigned_ledger", "a_letter_from_the_spire", "under_the_terraces", "the_keels_captain", "the_engine_in_the_wall",
        "a_deed_from_porphyra", "word_of_the_outrider", "landing_day", "a_hand_that_was_not_there", "a_crown_hull_in_the_belts" };

    private static bool Eligible(World w, string eventId) =>
        new Praetoria.Core.Events.EventEngine(Content, WorldBuilder.RngFor(w)).GatherEligible(w, d => d.Id == eventId).Any(e => e.def.Id == eventId);

    [Fact]
    public void The_lore_reports_come_one_every_few_years_and_each_counts_itself()
    {
        var (w, _, _, _) = Start();
        w.Turn = 6;
        Assert.True(Eligible(w, "under_the_terraces"));
        w.WorldCounters["lore_seen"] = 2; Assert.False(Eligible(w, "under_the_terraces"));   // two by year 8 is enough: the next waits
        w.Turn = 13; w.WorldCounters["lore_seen"] = 3; Assert.True(Eligible(w, "under_the_terraces"));   // a fourth by year 16
        w.WorldCounters["lore_seen"] = 4; Assert.False(Eligible(w, "under_the_terraces"));
        foreach (var id in LoreReports)
        {
            var def = Content.Events.Single(e => e.Id == id);
            Assert.False(def.Repeatable);
            foreach (var ch in def.Choices) Assert.Contains(ch.Effects, ef => ef is Praetoria.Core.Events.AdjustCounterEffect { Key: "lore_seen", Delta: 1 });   // however it is answered
            var text = Content.Texts[id]; Plain(text.Body); Assert.False(string.IsNullOrEmpty(text.Title));
            foreach (var word in new[] { "god", "temple", "priest", "prayer", "holy", "sacred", "faith", "worship", "divine" })
                Assert.DoesNotMatch(@"(?i)\b" + word + @"s?\b", text.Body);   // the engine is a machine, the ruins are archaeology
        }
    }

    // ---------------- B-16: the two standing laws ----------------

    [Fact]
    public void The_signed_hand_and_the_clause_of_the_answer_stand_with_a_history_and_what_they_do()
    {
        Assert.Equal(new[] { "signed_hand", "clause_of_the_answer" }, Lore.Standing.Select(l => l.Id));
        foreach (var l in Lore.Standing)
        {
            Plain(l.Rule); Plain(l.History); Plain(l.InPlay);
            Assert.True(l.History.Length > 200); Assert.NotEmpty(l.InPlay); Assert.NotEmpty(l.Icon);
        }
        // the report a law turns on is said in the world's words, when the courts last read it (round 2, B-13), not as a note in its text
        Assert.DoesNotContain("The Unsigned Ledger", Lore.Standing[0].InPlay);
        Assert.Contains("engine may not sign", Lore.Standing[0].InPlay);
    }

    // ---------------- B-17: each start's past written into the opening ----------------

    private static readonly string[] Starts = { "the_fallen_house", "the_old_lion", "the_circling_heir", "the_new_man", "the_risen_officer", "the_academy", "the_imperial_court", "the_institute", "academy_crucible" };

    [Fact]
    public void Every_start_says_how_you_came_here_and_why_each_opening_regard_stands()
    {
        foreach (var id in Starts)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, id), 7);
            Assert.True(w.Came.Length > 200, id); Plain(w.Came); Assert.Equal(w.ProtagonistId, w.CameOf);
            Assert.Contains("you", w.Came, StringComparison.OrdinalIgnoreCase);
            _ = new TurnController(w, Content);   // the regards are noted as the saga opens
            Assert.Empty(w.OpeningWhy);   // and the start's words let go once noted
            var home = w.Protagonist!.HouseId;
            var starts = w.RegardNotes.Where(n => n.Cause == RegardBook.Start && w.Char(n.ToId)!.HouseId == home).ToList();
            Assert.NotEmpty(starts);
            foreach (var n in starts)
            {
                Assert.True(n.Detail.Length > 0, $"{id}: {n.FromId} of {n.ToId} has no reason");   // never only "where things stood"
                Plain(n.Detail); Assert.EndsWith(".", n.Detail);
                var line = RegardWhy.Of(w, n.FromId, n.ToId, Content).Single(l => l.Cause == RegardBook.Start);
                Assert.Equal(n.Detail.TrimEnd('.'), line.Text); Assert.Equal(n.Amount, line.Amount);   // the stop goes, as "before your story began" follows it (round 2, A-12)
                // so it ends on a word that can stand before it, never a verb left hanging (general W1: "...an upstart since the day you were
                // before your story began")
                foreach (var hanging in new[] { " were", " was", " is", " are", " had", " has", " did", " does", " could", " would" })
                    Assert.False(line.Text.EndsWith(hanging, StringComparison.Ordinal), $"{id}: \"{line.Text}\" ends on \"{hanging.Trim()}\"");
            }
        }
    }

    [Fact]
    public void The_risen_officer_knows_why_the_admiral_hates_her_and_whose_son_her_heir_is()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_risen_officer"), 7);
        _ = new TurnController(w, Content);
        var line = RegardWhy.Of(w, "calderon_duke", "kessa_vane", Content).Single(l => l.Cause == RegardBook.Start);
        Assert.StartsWith("He commanded the squadron you were promoted out of", line.Text); Assert.Equal(-35, line.Amount);
        Assert.Contains("Drydock Nine", w.Came); Assert.Contains("Tiberius Calderon", w.Came);
        var me = w.Protagonist!; var dorn = w.Characters["vane_dorn"];
        Assert.Equal("kinsman (a deckhand's son, sworn to the house)", Kinship.OfOrKin(w, me, dorn));
        Assert.DoesNotContain("unrecorded", Kinship.OfOrKin(w, me, dorn));
        Assert.Equal("a deckhand's son, sworn to the house", Kinship.ChildOfSays(w, dorn));
        // a war's grudge says it by name
        Assert.StartsWith("Tiberius Calderon commanded the squadron", MomentWords.Grudge(w, w.Characters["calderon_duke"], me));
    }

    [Fact]
    public void How_you_came_here_is_shown_only_while_its_person_is_the_player()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 7);
        Assert.Equal("aurel_castellan", w.CameOf);
        Assert.Equal("Kinsman (Aurel Castellan's younger brother)", Kinship.Kin(w, w.Characters["bastien_castellan"]));
        Assert.Equal("Kinsman (parentage unrecorded)", Kinship.Kin(new Character { Id = "x", Name = "X", Sex = "male" }));   // a stray of no start stays unrecorded
    }

    // ---------------- B-19: every subject named in the prose ----------------

    private static string Render(World w, string template, Dictionary<string, string>? roles = null) =>
        Praetoria.Core.Events.TextRenderer.Substitute(template, new Praetoria.Core.Events.EvalContext(w,
            Praetoria.Core.Events.Binding.From(roles ?? new Dictionary<string, string> { ["self"] = w.ProtagonistId }), WorldBuilder.RngFor(w), Content));

    [Fact]
    public void A_charge_proved_names_who_and_the_house_and_says_its_words_where_nothing_is_kept()
    {
        var (w, _, _, _) = Start();
        string body = Content.Texts["the_charge_is_proved"].Body;
        string bare = Render(w, body);
        Assert.Contains("found the charge against the accused proved", bare); Assert.DoesNotContain("{fact", bare);   // an old save: the words after the bar
        Said.Keep(w, Said.ChargeProved, "Rook Dreyer of House Dreyer"); Said.Keep(w, Said.ChargeProvedWho, "Rook Dreyer"); Said.Keep(w, Said.ChargeProvedHouse, "House Dreyer");
        string told = Render(w, body);
        Assert.Contains("the charge against Rook Dreyer of House Dreyer proved", told); Assert.Contains("Rook Dreyer may not stand", told); Assert.Contains("House Dreyer has paid", told);
        Plain(told);
    }

    [Fact]
    public void The_thing_made_and_the_want_had_are_named_for_the_kinsman_of_the_report()
    {
        var (w, _, _, me) = Start();
        var kin = w.Characters["corvin_castellan"]; var roles = new Dictionary<string, string> { ["self"] = me.Id, ["kin"] = kin.Id };
        Said.Keep(w, Said.KinMade, "the Castellan library", kin.Id);
        Assert.StartsWith("Corvin Castellan has had the Castellan library made for the house", Render(w, Content.Texts["one_of_yours_has_a_thing_made"].Body, roles));
        Assert.Contains("something made", Render(w, Content.Texts["one_of_yours_has_a_thing_made"].Body, new() { ["self"] = me.Id, ["kin"] = "helene_castellan" }));   // only the maker's own
        kin.Pursuit = new Pursuit { Goal = "command_a_fleet" };
        Assert.StartsWith("Corvin Castellan has what he has wanted for years: a command of his own.", Render(w, Content.Texts["what_they_wanted"].Body, roles));
    }

    [Fact]
    public void The_corner_names_its_good_and_says_nothing_of_rare_earths_for_helium()
    {
        var (w, _, house, _) = Start();
        house.Corners.Add(Resource.Helium3);
        string said = Render(w, Content.Texts["the_corner"].Body);
        Assert.StartsWith("A quarter or more of the helium-3 the Reach brings up", said); Assert.Contains("burns it", said); Assert.DoesNotContain("Rare earths", said);
        house.Corners.Add(Resource.RareEarths);
        Assert.Contains("the rare earths the Reach brings up", Render(w, Content.Texts["the_corner"].Body));
    }

    [Fact]
    public void The_crash_names_the_good_that_fell_and_the_gas_giant_its_world()
    {
        var (w, _, house, _) = Start();
        var good = w.Market!.Goods.Values.OrderBy(g => g.Id, StringComparer.Ordinal).First();
        foreach (var g in w.Market.Goods.Values) { g.History = new List<double> { g.Price, g.Price }; }
        good.History = new List<double> { good.Price * 4, good.Price * 4 };   // fallen to a quarter of its best
        string name = Counted.Lower(Content.Market.Good(good.Id)!.Name);
        Assert.StartsWith($"The price of {name} has broken", Render(w, Content.Texts["the_market_crash"].Body));
        var holding = w.HoldingsOf(house.Id).First(h => h.IsPlanet); holding.SystemId = "drake_crossing";   // a world with helium-3 in its clouds
        string giant = Render(w, Content.Texts["the_skimmer_barons"].Body);
        Assert.Contains("the gas giant at Drake Crossing", giant, StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("a system of", giant);
    }

    [Fact]
    public void The_doorkeeper_names_a_seated_friend_and_the_word_in_the_dark_who_fears_you()
    {
        var (w, _, house, me) = Start();
        var friend = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && OrderSystem.Seated(w, h) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        foreach (var h in w.Houses.Values.Where(h => h.Id != house.Id && Economy.HeadOf(w, h) != null)) w.Relationship(Economy.HeadOf(w, h)!.Id, me.Id).Disposition = 0;
        w.Relationship(Economy.HeadOf(w, friend)!.Id, me.Id).Disposition = 60;
        Assert.Equal($"Ask {friend.Name} to speak for you.", Render(w, Content.Texts["the_doorkeeper"].Choices["ask_a_seated_friend"]));
        var fears = Economy.HeadOf(w, Foe(w, house, 1))!; w.Relationship(fears.Id, me.Id).Disposition = -60;
        string word = Render(w, Content.Texts["the_whisper_of_fear"].Body, new() { ["self"] = me.Id, ["informant"] = "helene_castellan" });
        Assert.Contains($"{fears.Name} of {w.House(fears.HouseId)!.Name} has begun to say your name in rooms you are not in", word); Plain(word);
        Assert.DoesNotContain("storm", word); Assert.DoesNotContain("weather", word);   // B-20: one image, not three
    }

    [Fact]
    public void A_fact_named_in_content_must_be_one_the_game_keeps_and_carry_its_own_words()
    {
        var card = new Praetoria.Core.Events.EventDef { Id = "factful", Choices = new[] { new Praetoria.Core.Events.Choice { Id = "a" }, new Praetoria.Core.Events.Choice { Id = "b" } } };
        var text = new Praetoria.Core.Events.EventText { Id = "factful", Title = "t", Body = "Of {fact:no_such_thing|something} and {fact:charge_proved}.", Choices = new Dictionary<string, string> { ["a"] = "A", ["b"] = "B" } };
        var issues = ContentValidator.Validate(TestContent.Db(new[] { card }, new[] { text }));
        Assert.Contains(issues, i => i.Severity == "error" && i.Message.Contains("no_such_thing"));
        Assert.Contains(issues, i => i.Severity == "error" && i.Message.Contains("{fact:charge_proved}") && i.Message.Contains("no words"));
        Assert.DoesNotContain(ContentValidator.Validate(Content), i => i.Severity == "error" && i.Message.Contains("fact"));
    }

    // ---------------- B-21: no word-for-word repeats ----------------

    [Fact]
    public void The_whip_and_the_hull_from_the_lists_come_in_three_versions_and_the_whip_always_names_the_motion()
    {
        var whip = Content.Texts["the_whip"]; Assert.Equal(3, whip.VersionCount);
        for (int v = 0; v < whip.VersionCount; v++) { Assert.Contains("{fact:whip_motion@whip|", whip.BodyOf(v));   /* the whip's own motion (round 2, B-10) */ Plain(whip.BodyOf(v)); }
        Assert.Equal(3, Enumerable.Range(0, 3).Select(whip.BodyOf).Distinct().Count());
        var hull = Content.Texts["another_hull_from_the_lists"]; Assert.Equal(3, hull.VersionCount);
        Assert.Equal(3, Enumerable.Range(0, 3).Select(hull.BodyOf).Distinct().Count());
    }

    [Fact]
    public void A_kinsman_does_not_ask_what_another_of_the_house_asked_within_ten_years()
    {
        var (w, _, house, _) = Start();
        var a = w.Characters["corvin_castellan"]; var b = w.Characters["ysolde_castellan"];
        a.Pursuit = new Pursuit { Goal = "amass_a_fortune" }; b.Pursuit = new Pursuit { Goal = "amass_a_fortune" };
        w.Turn = 20; w.WorldCounters[AmbitionSystem.AskedKey(house.Id, AmbitionSystem.Stake)] = 17; w.WorldCounters[AmbitionSystem.AskedByKey(house.Id, AmbitionSystem.Stake, a.Id)] = 17;   // Corvin asked a stake three years ago
        Assert.False(AmbitionSystem.AskedLately(w, a, AmbitionSystem.Stake));   // he may ask again in his own time
        Assert.True(AmbitionSystem.AskedLately(w, b, AmbitionSystem.Stake));    // nobody else asks the same
        Assert.False(AmbitionSystem.AskedLately(w, b, AmbitionSystem.Word));    // a word for one's own promotion is one's own
        w.Turn = 27; Assert.False(AmbitionSystem.AskedLately(w, b, AmbitionSystem.Stake));   // ten years on
    }

    [Fact]
    public void Suits_from_one_house_open_differently_and_say_the_suits_before()
    {
        var (w, _, house, _) = Start();
        var foe = Foe(w, house);
        var opens = Enumerable.Range(0, 30).Select(i => Questions.SuitOpens(w, "suit_" + i, foe.Name, "the March", "1,000 credits")).Distinct().ToList();
        Assert.Equal(3, opens.Count); foreach (var o in opens) { Assert.Contains(foe.Name, o); Assert.Contains("the March", o); Plain(o); }
        Assert.Equal("", Questions.SuitBefore(w, foe.Id, house.Id));
        // a finding has a praetor; a record with none is terms out of court, and is said as terms (round 3: one story of the last suit;
        // these records had no praetor until then)
        w.Judgments.Add(new JudgmentRecord { Turn = 4, Kind = "suit", WinnerId = foe.Id, LoserId = house.Id, Judge = "Cassia Sato" });
        Assert.Equal(" It is the second suit between your houses. The first was in year 4, and your house lost it.", Questions.SuitBefore(w, foe.Id, house.Id));
        w.Judgments.Add(new JudgmentRecord { Turn = 9, Kind = "suit", WinnerId = house.Id, LoserId = foe.Id, Judge = "Cassia Sato" });
        Assert.Equal(" It is the third suit between your houses. The last was in year 9, and your house won it.", Questions.SuitBefore(w, foe.Id, house.Id));
        w.Judgments.Add(new JudgmentRecord { Turn = 11, Kind = "suit", WinnerId = house.Id, LoserId = foe.Id });
        Assert.Equal($" It is the fourth suit between your houses. The last was in year 11, and it ended in terms, and {foe.Name} paid.", Questions.SuitBefore(w, foe.Id, house.Id));
    }

    // ---------------- B-23: a name pool with no clashes among the living ----------------

    [Fact]
    public void A_name_given_walks_on_to_one_nobody_living_has_and_draws_no_more_dice()
    {
        var names = Content.Names;
        var taken = new HashSet<string> { "Livia", "Mira" };
        string free = names.Free("reach", "female", "Livia", taken);
        Assert.NotEqual("Livia", free); Assert.DoesNotContain(free, taken);
        Assert.Equal("Petra", names.Free("reach", "female", "Petra", taken));   // a name nobody has is kept as picked
        var (w, _, _, _) = Start();
        var r1 = new Praetoria.Core.Rng.SplitMix64Rng(99); var r2 = new Praetoria.Core.Rng.SplitMix64Rng(99);
        names.Pick("reach", "male", r1); names.PickFree("reach", "male", r2, w);
        Assert.Equal(r1.NextInt(0, 1000), r2.NextInt(0, 1000));   // the world's dice fall as they did
        var inUse = NameCatalog.InUse(w);
        for (int i = 0; i < 20; i++)
        {
            string given = names.PickFree("reach", i % 2 == 0 ? "male" : "female", new Praetoria.Core.Rng.SplitMix64Rng((ulong)i), w);
            Assert.DoesNotContain(given, inUse);
            var c = new Character { Id = "t_named_" + i, Name = given + " Test", HouseId = w.Protagonist!.HouseId, Age = 20 }; w.Characters[c.Id] = c; inUse.Add(given);
        }
    }

    [Fact]
    public void No_captain_for_hire_bears_a_house_name_and_no_house_raised_takes_the_new_mans()
    {
        var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "fleets", "companies.json")), new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var captains = doc.RootElement.GetProperty("companies").EnumerateArray().Select(c => c.GetProperty("captain").GetProperty("name").GetString()!).ToList();
        Assert.NotEmpty(captains);
        foreach (var id in Starts)
        {
            var sc = ScenarioLoader.LoadFromContent(Root, id);
            var surnames = sc.Houses.Select(h => h.Name.Replace("House ", "")).ToHashSet();
            foreach (var cap in captains) Assert.DoesNotContain(cap[(cap.LastIndexOf(' ') + 1)..], surnames);
        }
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_new_man"), 7); _ = new TurnController(w, Content);
        Assert.Single(w.Houses.Values, h => h.Name.Replace("House ", "") == "Crane");
    }

    // ---------------- B-24: result lines in the scene's voice ----------------

    [Fact]
    public void The_naming_of_a_child_ends_in_the_voice_it_was_written_in()
    {
        var naming = Content.Events.Single(e => e.Id == "the_naming_of_a_child");
        var lines = naming.Choices.SelectMany(c => c.Effects.OfType<Praetoria.Core.Events.LogEffect>()).Select(l => l.Text).ToList();
        Assert.Equal(4, lines.Count);
        foreach (var l in lines) { Assert.DoesNotContain("was named for", l); Plain(l); }
        Assert.Contains("{self.name} gave {child.name} a name from {spouse.first}'s family, and said so before everyone. {spouse.first} said nothing, and was pleased.", lines);
    }

    // ---------------- B-18: the thread the game knows ----------------

    [Fact]
    public void A_sitting_praetor_who_is_a_party_is_said_aloud()
    {
        var (w, _, house, me) = Start();
        var foeHead = Economy.HeadOf(w, Foe(w, house))!;
        Assert.Equal("", MomentWords.Praetor(w, foeHead));
        w.Magistrates.RemoveAll(m => m.CharacterId == foeHead.Id);
        w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = foeHead.HouseId, CharacterId = foeHead.Id, SinceTurn = 1 });
        Assert.Equal($"{foeHead.Name} is {Pronoun.Himself(foeHead)} a sitting praetor.", MomentWords.Praetor(w, foeHead));
        Assert.Equal("", MomentWords.Praetor(w, null));
    }

    [Fact]
    public void The_thread_names_a_whip_refused_a_gift_sent_back_a_suit_turned_down_and_a_marriage_between_the_houses()
    {
        var (w, _, house, me) = Start();
        Character HeadOf(int nth) => Economy.HeadOf(w, Foe(w, house, nth))!;
        // the whip shown the door (the_whip's "show them the door" moves the whip's regard by −10, noted as that report)
        var whip = HeadOf(0); w.Turn = 3;
        Assert.Equal("", MomentWords.Thread(w, whip, me));
        RegardBook.Move(w, whip.Id, me.Id, -10, RegardBook.Report, "the_whip");
        Assert.Equal($"{whip.Name} is the whip you refused in year 3.", MomentWords.Thread(w, whip, me));
        // a gift sent back
        var giver = HeadOf(1); w.Turn = 4;
        RegardBook.Move(w, giver.Id, me.Id, -6, RegardBook.Purse, RegardBook.Refused);
        Assert.Equal($"{giver.Name} has not forgotten the gift you sent back in year 4.", MomentWords.Thread(w, giver, me));
        // a suit for one of the house turned down, by the real refusal
        var suitorHouse = Foe(w, house, 2); var suitorHead = Economy.HeadOf(w, suitorHouse)!; w.Turn = 5;
        var suitor = w.Characters.Values.First(c => c.Alive && c.HouseId == suitorHouse.Id);
        var corvin = w.Characters["corvin_castellan"];
        var suit = new Courtship { Id = "suit_b18", SuitorId = suitor.Id, TargetId = corvin.Id, Incoming = true, Since = 4, Own = false };
        w.Courtships.Add(suit); CourtshipSystem.RefuseSuit(w, suit);
        Assert.Equal($"{suitorHead.Name} has not forgotten the match you turned down in year 5.", MomentWords.Thread(w, suitorHead, me));
        // a verdict between the houses comes first, but a moment about a matter in court does not tell its own verdict back
        w.Judgments.Add(new JudgmentRecord { Turn = 5, Kind = "suit", WinnerId = suitorHouse.Id, LoserId = house.Id, Judge = "Cassia Sato" });   // a finding, with its praetor (round 3)
        Assert.Equal($"{suitorHouse.Name} had the better of {house.Name} when they last met in court, in year 5.", MomentWords.Thread(w, suitorHead, me));   // both houses named (round 2, A-01), each once (round 3)
        // terms are said as terms, with who paid them (round 3: terms House Harrow paid were said as "House Harrow won")
        w.Judgments[^1].Judge = "";
        Assert.Equal($"When they last met in court, in year 5, {house.Name} came to terms and paid {suitorHouse.Name}.", MomentWords.Thread(w, suitorHead, me));
        w.Judgments[^1].Judge = "Cassia Sato";
        Assert.Equal($"{suitorHead.Name} has not forgotten the match you turned down in year 5.", MomentWords.Thread(w, suitorHead, me, courtBefore: 5));
        // a marriage that binds the two houses; the pair's own marriage is not a thread between them
        var other = Foe(w, house, 3); var otherHead = Economy.HeadOf(w, other)!;
        var bride = w.Characters.Values.First(c => c.Alive && c.HouseId == other.Id && c.Id != otherHead.Id);
        w.Marriages.Add(new Marriage { A = otherHead.Id, B = me.Id, Since = 2 });
        Assert.Equal("", MomentWords.Thread(w, otherHead, me));
        w.Marriages.Add(new Marriage { A = corvin.Id, B = bride.Id, Since = 4 });
        Assert.Equal($"{other.Name} and {house.Name} are bound by the marriage of {corvin.Name} and {bride.Name}.", MomentWords.Thread(w, otherHead, me));
        // a gift to mend a quarrel sent back unopened (that report's "send it back" moves the giver's regard by −14): the latest refusal is the one said
        w.Turn = 6; RegardBook.Move(w, whip.Id, me.Id, -14, RegardBook.Report, "a_gift_to_mend_a_quarrel");
        Assert.Equal($"{whip.Name} has not forgotten the gift you sent back in year 6.", MomentWords.Thread(w, whip, me));
        // and the regard's own line says what moved it
        Assert.Contains(RegardWhy.Of(w, giver.Id, me.Id, Content), l => l.Text == "A gift sent back");
        Assert.Contains(RegardWhy.Of(w, suitorHead.Id, me.Id, Content), l => l.Text == "A match turned down");
    }

    [Fact]
    public void A_whip_refused_is_the_grudge_and_the_war_card_says_it_once()
    {
        var (w, tc, house, me) = Start();
        var foe = Foe(w, house); w.Turn = 3;
        // one with no other cause to think ill of you: the whip refused is the grudge, said as such, and in the past once they are dead
        var whip = new Character { Id = "b18_whip", Name = "Marcella Severin", Sex = "female", HouseId = foe.Id, Age = 50 }; w.Characters[whip.Id] = whip;
        RegardBook.Move(w, whip.Id, me.Id, -10, RegardBook.Report, "the_whip");
        Assert.Equal("Marcella Severin is the whip you refused in year 3.", MomentWords.Grudge(w, whip, me));
        Assert.StartsWith("Marcella Severin is the whip you refused in year 3. ", MomentWords.WarWhy(w, foe, whip, me));
        // the head of the house that declares war, with the whip refused among their reasons: the card says it once, as the grudge or as the thread
        var foeHead = Economy.HeadOf(w, foe)!;
        RegardBook.Move(w, foeHead.Id, me.Id, -10, RegardBook.Report, "the_whip");
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.War);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(card.Why, "the whip you refused"));
        Plain(card.Why);
    }

    [Fact]
    public void A_verdict_moment_carries_the_thread_and_not_its_own_ruling()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        w.Magistrates.RemoveAll(m => m.CharacterId == foeHead.Id);
        w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = foe.Id, CharacterId = foeHead.Id, SinceTurn = 1 });
        w.Turn = 6;
        w.Judgments.Add(new JudgmentRecord { Turn = 2, Kind = "suit", WinnerId = house.Id, LoserId = foe.Id, Judge = "A Praetor", How = "ruled" });
        w.Judgments.Add(new JudgmentRecord { Turn = 5, Kind = "suit", WinnerId = foe.Id, LoserId = house.Id, Judge = "A Praetor", How = "ruled", Matter = "the March" });
        var ruling = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.Verdict);
        Assert.Equal($"{foeHead.Name} is {Pronoun.Himself(foeHead)} a sitting praetor. Before this, {house.Name} had the better of {foe.Name} in court, in year 2.", ruling.Why);   // said as before this year's (round 3)
        Plain(ruling.Why);
    }
}
