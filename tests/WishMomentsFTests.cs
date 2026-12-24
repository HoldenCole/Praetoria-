using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The big moments (the players' wish 1; docs/EVENTS.md, "The big moments"): the attempt on a wife, the head's own knife
/// finding its mark or missing, a friend lost, a rank won, an election won or lost, a verdict, a war won or lost. Each is a moment with
/// faces; only the gravest are cards (quiet by default: the rest stay lines), each is said once in the year in brief, and the year's
/// greatest stands at the head of the brief as its banner.</summary>
public class WishMomentsFTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private sealed class Fixed : IRng { private readonly double _d; public Fixed(double d) => _d = d; public ulong State => 0; public double NextDouble() => _d; public int NextInt(int lo, int hi) => hi <= lo ? lo : lo + (int)(_d * (hi - lo)); }

    /// <summary>The Old Lion in its first year: Aurel, head at 68; Helene his wife; Corvin their son and heir.</summary>
    private static (World w, TurnController tc, House house, Character me) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static void NextYear(World w) { w.Turn++; YearInBrief.Mark(w); }
    private static House Foe(World w, House mine) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
    private static bool Knife(World w, string actor, string target, double dice)
    {
        w.PoolsFor(actor).Agents = 9;
        return new CommandExecutor().TryExecute(new AssassinateCommand(actor, target), new CommandContext(w, new Fixed(dice)));
    }
    /// <summary>The rules for anything a player reads: no em dash, never "(s)", the true minus, short kickers and buttons.</summary>
    private static void Plain(Moment m)
    {
        foreach (var s in new[] { m.Kicker, m.Title, m.Text, m.Button, m.Line }.Concat(m.Lead.Concat(m.Around).Select(f => f.Says)))
        {
            Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotMatch(@"\(-\d", s); Assert.DoesNotContain("  ", s);
        }
        Assert.Contains(m.Scene, SceneArt.Scenes);
        Assert.Contains(m.Kind, YearMoments.Kinds);
        Assert.True(m.Button.Split(' ').Length <= 3, m.Button);
        Assert.True((m.Kicker + " year XII").Split(' ').Length <= 4, m.Kicker);
        Assert.NotEmpty(m.Lead.Concat(m.Around));   // a moment with faces
    }

    // ---------------- the knives ----------------

    [Fact]
    public void An_attempt_on_the_wife_is_a_card_with_her_face_and_the_one_who_sent_the_knife()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        Assert.True(Knife(w, foeHead.Id, "helene_castellan", 0.99));   // it misses, and a knife that misses is traced
        var k = Assert.Single(w.Knives);
        Assert.False(k.Killed); Assert.True(k.Traced); Assert.False(k.ByPlayer); Assert.Equal(foe.Id, k.ActorHouseId); Assert.Equal(1, k.Year);
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Knife);
        Assert.Equal("An attempt on your wife", m.Title); Assert.Equal(YearMoments.KnifeAtKin, m.Weight); Assert.Equal("intrigue", m.Scene);
        Assert.Equal("helene_castellan", m.Lead[0].Id); Assert.Equal("your wife · unhurt", m.Lead[0].Says);
        Assert.Contains(m.Around, f => f.Id == foeHead.Id && f.Says == $"head of {foe.Name} · sent the knife");
        Assert.Contains(m.Around, f => f.Id == me.Id && f.Says == "you");
        Assert.Contains($"The trail leads to {foeHead.Name} of {foe.Name}.", m.Text);
        Assert.Equal(foe.Id, m.House); Assert.True(m.Bad);
        Assert.Contains(YearMoments.Cards(w, Content), c => c.Key == m.Key);   // a card: it stands in front after End Year
        Plain(m);
        // the house was told of it as it happened: the brief says it once, on that line, grave by the moment
        var brief = YearInBrief.For(w, Content);
        var line = Assert.Single(brief, l => l.Text.Contains("Helene Castellan") && l.Text.Contains("attempt", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(YearMoments.KnifeAtKin, line.Grave);
    }

    [Fact]
    public void The_heads_own_knife_that_kills_is_a_card_with_the_dead_those_left_and_the_one_who_gave_the_order()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        Assert.True(Knife(w, me.Id, foeHead.Id, 0.0)); Assert.False(foeHead.Alive);
        var k = Assert.Single(w.Knives); Assert.True(k.ByPlayer); Assert.True(k.Killed); Assert.True(k.TargetWasHead);
        NextYear(w);
        var moments = YearMoments.For(w, Content);
        var m = Assert.Single(moments, x => x.Kind == YearMoments.Knife);
        Assert.Equal($"{foeHead.Name} is dead", m.Title); Assert.Equal(YearMoments.YourKnifeKilled, m.Weight);
        Assert.Equal(k.Traced ? "Blood" : "A knife", m.Kicker);
        Assert.Equal(foeHead.Id, m.Lead[0].Id); Assert.StartsWith($"head of {foe.Name} · died at", m.Lead[0].Says);
        Assert.Contains("as you ordered", m.Text);
        Assert.Contains(k.Traced ? $"{foe.Name} knows whose hand it was" : "Nothing is proven.", m.Text);
        Assert.Contains(m.Around, f => f.Id == me.Id && f.Says == "you · gave the order");
        if (Economy.HeadOf(w, foe) is { } next) Assert.Contains(m.Around, f => f.Id == next.Id);   // "head of the house now", or the widow who is
        Assert.DoesNotContain(moments, x => x.Kind == YearMoments.Death);   // the death of another house is not one of the house's deaths
        Assert.Contains(YearMoments.Cards(w, Content), c => c.Key == m.Key);
        Plain(m);
        Assert.Single(YearInBrief.For(w, Content), l => l.PersonId == foeHead.Id && l.Kind == YearInBrief.War);
    }

    [Fact]
    public void The_heads_own_knife_that_misses_is_a_card_and_a_death_by_a_knife_in_the_house_says_whose_it_was()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        Assert.True(Knife(w, me.Id, foeHead.Id, 0.99)); Assert.True(foeHead.Alive);
        // and a knife of theirs at the heir, which finds him
        Assert.True(Knife(w, foeHead.Id, "corvin_castellan", 0.0)); Assert.False(w.Char("corvin_castellan")!.Alive);
        NextYear(w);
        var moments = YearMoments.For(w, Content);
        var missed = Assert.Single(moments, x => x.Kind == YearMoments.Knife);
        Assert.Equal("The knife missed", missed.Title); Assert.Equal(YearMoments.YourKnifeMissed, missed.Weight); Assert.True(missed.Bad);
        Assert.Contains($"Your attempt on {foeHead.Name} of {foe.Name} failed, and the trail leads to you.", missed.Text);
        Plain(missed);
        // the heir's death is the death's own card, and it says whose knife it was, or that nothing is proven
        var death = Assert.Single(moments, x => x.Kind == YearMoments.Death);
        var k = w.Knives.Last(); Assert.False(k.ByPlayer);
        Assert.EndsWith(k.Traced ? $"The trail leads to {foeHead.Name} of {foe.Name}." : "Nothing is proven.", death.Text);
        Plain(death);
        Assert.DoesNotContain(moments, x => x.Kind == YearMoments.Knife && x.Lead[0].Id == "corvin_castellan");   // said once, on the death's card
    }

    [Fact]
    public void Only_the_knives_that_touch_the_house_are_kept_and_no_more_than_twenty()
    {
        var (w, _, house, me) = Start();
        var houses = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).Take(2).ToList();
        var a = Economy.HeadOf(w, houses[0])!; var b = Economy.HeadOf(w, houses[1])!;
        Knives.Note(w, a, b, killed: false, traced: true);   // between two other houses: not the player's
        Assert.Empty(w.Knives);
        for (int i = 0; i < Knives.Kept + 5; i++) Knives.Note(w, a, me, killed: false, traced: false);
        Assert.Equal(Knives.Kept, w.Knives.Count);
        Assert.All(w.Knives, k => Assert.True(k.Traced));   // a knife that misses is always traced
    }

    // ---------------- a friend lost ----------------

    [Fact]
    public void An_old_friends_death_is_a_card_with_their_face_and_how_long()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house);
        var friend = w.LivingCharacters().Where(c => c.HouseId == foe.Id && c.Age >= 30 && Economy.HeadOf(w, foe)?.Id != c.Id).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        me.Life ??= new Life(); me.Life.Friends[friend.Id] = w.Turn - 12;
        DynastySystem.Die(w, friend.Id, "of a fever");
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Friend);
        Assert.Equal($"{friend.Name} is dead", m.Title); Assert.Equal(YearMoments.FriendDies, m.Weight); Assert.Equal("funeral", m.Scene);
        Assert.Contains("had been your friend for 12 years", m.Text);
        Assert.Equal(friend.Sex == "female" ? "Mourn her" : "Mourn him", m.Button);
        Assert.Equal(friend.Id, m.Lead[0].Id); Assert.StartsWith("your friend · " + foe.Name, m.Lead[0].Says);
        Assert.Contains(YearMoments.Cards(w, Content), c => c.Key == m.Key);   // a card, as an old enemy's death is (the persona round, the family player)
        Plain(m);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.PersonId == friend.Id);
        Assert.Equal(YearInBrief.People, line.Kind); Assert.Equal(YearMoments.FriendDies, line.Grave);   // a death beyond the house is told under The people (round 2, B-01)
        // a friend of a year or two is not one of the year's moments
        var (w2, _, house2, me2) = Start();
        var brief = w2.LivingCharacters().Where(c => c.HouseId == Foe(w2, house2).Id && c.Age >= 30).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        me2.Life ??= new Life(); me2.Life.Friends[brief.Id] = w2.Turn - 1;
        DynastySystem.Die(w2, brief.Id); NextYear(w2);
        Assert.DoesNotContain(YearMoments.For(w2, Content), x => x.Kind == YearMoments.Friend);
    }

    // ---------------- a rank won ----------------

    [Fact]
    public void A_rank_won_is_a_moment_of_the_house_said_once_in_the_brief()
    {
        var (w, _, house, me) = Start();
        string was = house.Title; int rank = Praetoria.Core.Progression.Title.RankOf(was);
        house.Title = Praetoria.Core.Progression.Title.OfRank(rank - 1); YearInBrief.Mark(w);   // the year opened a rank lower
        house.Title = was;
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.RankWon);
        string name = Content.Titles.NameOf(was, w.Era), lower = Content.Titles.NameOf(Praetoria.Core.Progression.Title.OfRank(rank - 1), w.Era);
        // the rank's own painting (the triumph is a war won's), and what the rank gives said after it (the persona playtest, B-04)
        Assert.Equal($"The house rises to {name}", m.Title); Assert.Equal(YearMoments.RankRises, m.Weight); Assert.Equal("honours", m.Scene);
        Assert.StartsWith($"Your house held the rank of {lower} as the year opened, and holds the rank of {name} at its end.", m.Text);
        Assert.EndsWith(YearMoments.RankGifts(rank), m.Text); Assert.True(m.Arms); Assert.Equal(house.Id, m.House);
        Assert.False(m.Bad); Assert.Equal("Mark the day", m.Button); Assert.Equal(me.Id, m.Lead[0].Id);
        Plain(m);
        Assert.Single(YearInBrief.For(w, Content), l => l.Text == $"Your house rose from the rank of {lower} to {name}.");
        Assert.Equal(m.Key, YearInBrief.Greatest(w, Content)!.Key);   // the year's greatest: the banner of the brief
    }

    // ---------------- the count ----------------

    [Fact]
    public void An_election_won_or_lost_by_the_head_is_a_moment_with_the_rivals_and_the_votes()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var rival = Economy.HeadOf(w, foe)!;
        w.Counts.Add(new CountRecord { Turn = w.Turn, RungId = "praetor", Rung = "Praetor", CharacterId = me.Id, Name = me.Name, HouseId = house.Id, Votes = 14, Won = true });
        w.Counts.Add(new CountRecord { Turn = w.Turn, RungId = "praetor", Rung = "Praetor", CharacterId = rival.Id, Name = rival.Name, HouseId = foe.Id, Votes = 9, Won = false });
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Election);
        Assert.Equal("You are elected praetor", m.Title); Assert.Equal(YearMoments.HeadElected, m.Weight); Assert.Equal("senate-dome", m.Scene);   // the Senate under its dome of stars (the persona loop, round 2, N-15)
        // the first left out is said as that, never as one the chosen stood "ahead of" (the persona playtest, B-02)
        Assert.Equal($"The count is in: you were chosen praetor with 14 votes; the first left out was {rival.Name}, with 9.", m.Text);
        Assert.Contains(m.Around, f => f.Id == rival.Id && f.Says == $"{foe.Name} · not chosen");
        Assert.Equal("you · elected praetor", m.Lead[0].Says);
        Plain(m);
        Assert.Single(YearInBrief.For(w, Content), l => l.PersonId == me.Id && l.Text.Contains("was elected praetor"));   // said once

        // and lost
        var (w2, _, house2, me2) = Start();
        var foe2 = Foe(w2, house2); var rival2 = Economy.HeadOf(w2, foe2)!;
        w2.Counts.Add(new CountRecord { Turn = w2.Turn, RungId = "praetor", Rung = "Praetor", CharacterId = me2.Id, Name = me2.Name, HouseId = house2.Id, Votes = 1, Won = false });
        w2.Counts.Add(new CountRecord { Turn = w2.Turn, RungId = "praetor", Rung = "Praetor", CharacterId = rival2.Id, Name = rival2.Name, HouseId = foe2.Id, Votes = 11, Won = true });
        NextYear(w2);
        var lost = Assert.Single(YearMoments.For(w2, Content), x => x.Kind == YearMoments.Election);
        Assert.Equal("The count goes against you", lost.Title); Assert.Equal(YearMoments.HeadNotElected, lost.Weight); Assert.False(lost.Bad);
        Assert.Equal($"You stood for praetor and were not chosen, with 1 vote. Chosen: {rival2.Name} with 11.", lost.Text);
        Assert.Contains(lost.Around, f => f.Id == rival2.Id && f.Says == $"{foe2.Name} · elected praetor");
        Plain(lost);
        Assert.Single(YearInBrief.For(w2, Content), l => l.PersonId == me2.Id && l.Text.Contains("stood for praetor"));
    }

    // ---------------- the verdicts ----------------

    [Fact]
    public void A_verdict_on_the_head_or_the_heir_is_a_moment_with_the_praetor_and_the_accuser()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        var judge = w.LivingCharacters().First(c => c.HouseId != house.Id && c.HouseId != foe.Id && c.Age >= 30);
        w.Indictments.Add(new Indictment { Id = "t_proved", AccuserId = foe.Id, AccusedId = me.Id, HouseId = house.Id, JudgeId = judge.Id, Turn = 0, Outcome = LadderSystem.Proved, HeardTurn = w.Turn });
        w.Indictments.Add(new Indictment { Id = "t_let_go", AccuserId = foe.Id, AccusedId = "corvin_castellan", HouseId = house.Id, JudgeId = judge.Id, Turn = 0, Outcome = LadderSystem.LetGo, HeardTurn = w.Turn });
        NextYear(w);
        var moments = YearMoments.For(w, Content).Where(x => x.Kind == YearMoments.Verdict).ToList();
        var proved = Assert.Single(moments, x => x.Lead[0].Id == me.Id);
        Assert.Equal("You are convicted", proved.Title); Assert.Equal(YearMoments.HeadConvicted, proved.Weight); Assert.True(proved.Bad); Assert.Equal("court", proved.Scene);
        Assert.Equal($"{judge.Name}, praetor, found the charge {foe.Name} brought against you proved. You may not stand for office for 5 years. The house was fined, and loses {LadderSystem.ConvictLegitimacy} legitimacy.", proved.Text);   // round 3: what it cost, said
        Assert.Contains(proved.Around, f => f.Id == judge.Id && f.Says == "praetor");
        Assert.Contains(proved.Around, f => f.Id == foeHead.Id && f.Says == "brought the charge");
        var letGo = Assert.Single(moments, x => x.Lead[0].Id == "corvin_castellan");
        Assert.Equal("The court lets Corvin Castellan go", letGo.Title); Assert.Equal(YearMoments.KinAcquitted, letGo.Weight); Assert.Equal("good", letGo.Tone);
        foreach (var m in moments) Plain(m);
        var brief = YearInBrief.For(w, Content);
        Assert.Contains(brief, l => l.PersonId == me.Id && l.Kind == YearInBrief.Senate && l.Grave == YearMoments.HeadConvicted);
        Assert.Contains(YearInBrief.Worst(brief), l => l.PersonId == me.Id);   // a conviction of the head is among the worst of the year
        Assert.DoesNotContain(YearMoments.Cards(w, Content), c => c.Kind == YearMoments.Verdict);   // a line, not a card
    }

    // ---------------- a war ended ----------------

    [Fact]
    public void A_war_won_is_a_card_with_its_whole_account_and_the_brief_says_it_once()
    {
        var (w, tc, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        var war = w.Wars.Single(x => x.Between(house.Id, foe.Id));
        war.AddScore(house.Id, 5); war.AddScore(foe.Id, 1);
        bool first = war.HouseA == house.Id;
        war.Years.Add(new WarYear { Turn = w.Turn, Battles = 2, WonA = first ? 2 : 0, WonB = first ? 0 : 2 });
        w.Wars.Remove(war); WarLedger.Finish(w, war, "the houses made peace");
        Assert.Contains(w.News, n => n.Tone == "good" && n.Target == WarLedger.Target && n.SubjectId == foe.Id);   // told as good news
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.WarWon);
        Assert.Equal($"The war with {foe.Name} is won", m.Title); Assert.Equal("Victory", m.Kicker); Assert.Equal(YearMoments.WarEnded, m.Weight);
        Assert.Equal("triumph", m.Scene); Assert.Equal(me.Id, m.Lead[0].Id); Assert.Equal(foeHead.Id, m.Around[0].Id);   // the winner in the large plate
        Assert.StartsWith("The houses made peace in year 1", m.Text); Assert.Contains("In all: ", m.Text); Assert.Contains("The score stood 5 to 1.", m.Text);
        Assert.Contains(YearMoments.Cards(w, Content), c => c.Key == m.Key);
        Plain(m);
        Assert.Single(YearInBrief.For(w, Content), l => l.PersonId == foe.Id && l.Text.StartsWith($"The war with {foe.Name} is over"));

        // a war lost, and one never fought, which is a line
        var (w2, tc2, house2, _) = Start();
        var foe2 = Foe(w2, house2);
        tc2.Fleets.DeclareWar(w2, foe2.Id, house2.Id);
        var war2 = w2.Wars.Single(x => x.Between(house2.Id, foe2.Id)); war2.AddScore(foe2.Id, 3);
        w2.Wars.Remove(war2); WarLedger.Finish(w2, war2, "the houses made peace");
        NextYear(w2);
        var lost = Assert.Single(YearMoments.For(w2, Content), x => x.Kind == YearMoments.WarLost);
        Assert.Equal($"The war with {foe2.Name} is lost", lost.Title); Assert.True(lost.Bad); Assert.Equal(YearMoments.WarUnfought, lost.Weight);
        Assert.DoesNotContain(YearMoments.Cards(w2, Content), c => c.Key == lost.Key);
        Plain(lost);
    }

    // ---------------- the weights, and the banner ----------------

    [Fact]
    public void Only_the_gravest_are_cards_and_the_rest_stay_lines()
    {
        // quiet by default: a card for a knife at the head or the main line, the head's own knife, and a war that was fought ending
        // and the real moments of the persona playtest (B-04): a rank risen, the consulship, the head's own motion carried, an enemy dead, an
        // ambition won
        foreach (int card in new[] { YearMoments.KnifeAtYou, YearMoments.KnifeAtKin, YearMoments.YourKnifeKilled, YearMoments.YourKnifeMissed, YearMoments.WarEnded,
                     YearMoments.RankRises, YearMoments.ConsulElected, YearMoments.ActCarried, YearMoments.EnemyDies, YearMoments.AmbitionWon, YearMoments.HeadWeds, YearMoments.FriendDies })
            Assert.True(card >= YearMoments.CardAt);
        foreach (int line in new[] { YearMoments.HeadElected, YearMoments.HeadConvicted, YearMoments.KinConvicted,
                     YearMoments.HeadAcquitted, YearMoments.HeadNotElected, YearMoments.KinAcquitted, YearMoments.KinElected, YearMoments.Ruled, YearMoments.Prosecuted,
                     YearMoments.KnifeAtHouse, YearMoments.ChargeLapsed, YearMoments.WarUnfought })
            Assert.True(line < YearMoments.CardAt);
        // and never above a death in the main line
        Assert.True(YearMoments.KnifeAtYou < YearMoments.SiblingDies);
        Assert.All(new[] { YearMoments.Knife, YearMoments.Friend, YearMoments.RankWon, YearMoments.Election, YearMoments.Verdict, YearMoments.WarWon, YearMoments.WarLost, YearMoments.WarOver },
            k => { Assert.Contains(k, YearMoments.Kinds); Assert.Contains(SceneArt.ForMoment(k), SceneArt.Scenes); });
    }

    [Fact]
    public void The_banner_of_the_brief_is_the_years_greatest_moment_and_a_quiet_year_has_none()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        Assert.True(Knife(w, foeHead.Id, me.Id, 0.99));   // an attempt on the head, which fails
        NextYear(w);
        var top = YearInBrief.Greatest(w, Content)!;
        Assert.Equal(YearMoments.For(w, Content)[0].Key, top.Key);
        Assert.Equal("An attempt on your life", top.Title); Assert.Equal(YearMoments.KnifeAtYou, top.Weight);
        Assert.Equal("you · unhurt", top.Lead[0].Says);
        // a year with nothing in it has no banner
        var (w2, _, _, _) = Start(); w2.Turn = 1;
        Assert.Null(YearInBrief.Greatest(w2, Content));   // the first year opens with no year behind it
    }

    [Fact]
    public void Played_years_open_their_moments_plainly()
    {
        // the whole turn as the client plays it, for a few years: every moment is plain, the cards are at most three and all of weight
        var (w, tc, _, _) = Start(11);
        for (int i = 0; i < 4 && !w.IsDynastyDead; i++)
        {
            tc.EndTurn(); if (w.IsDynastyDead) break; tc.BeginTurn();
            var moments = YearMoments.For(w, Content);
            foreach (var m in moments) { Assert.Contains(m.Scene, SceneArt.Scenes); Assert.DoesNotContain("—", m.Text); Assert.DoesNotContain("(s)", m.Text); }
            var cards = YearMoments.Cards(w, Content);
            Assert.True(cards.Count <= YearMoments.MaxCards); Assert.All(cards, c => Assert.True(c.Weight >= YearMoments.CardAt));
            Assert.Equal(moments.FirstOrDefault()?.Key, YearInBrief.Greatest(w, Content)?.Key);
        }
    }
}
