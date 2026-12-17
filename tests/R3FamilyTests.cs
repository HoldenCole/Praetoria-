using Praetoria.Core;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 3 of the persona loop, the family: the game remembering who people are. The closest true tie said where a generated card
/// names a person or a house (the bench, the count, the war, the vote), quiet for a stranger; a death in the spouse's family as the spouse's
/// moment, with a report to answer and a card only where the head was close; the proposal and its answer as a scene that remembers what the
/// suit did, and the wedding day remembering it; and a cadet of the player's own making given a reason for the empty tree.</summary>
public class R3FamilyTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, House house, Character me) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static House Other(World w, House mine, int nth = 0) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).Skip(nth).First();
    private static Character Person(World w, House h, string id, string sex = "male", int age = 40)
    {
        var c = new Character { Id = id, Name = (sex == "female" ? "Livia " : "Gaius ") + id.Replace("_", ""), HouseId = h.Id, Age = age, Sex = sex };
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static int Words(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
    private static void Plain(string s)
    {
        Assert.DoesNotContain("—", s); Assert.DoesNotContain("–", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotContain("  ", s);
        Assert.DoesNotMatch(@"\(-\d", s); Assert.DoesNotContain("{", s);
    }
    /// <summary>A chronicle line: third person, never "you" or "your" outside nothing at all.</summary>
    private static void Third(string s)
    {
        Plain(s); Assert.DoesNotMatch(@"\b[Yy]ou(r|rs)?\b", s);
    }
    /// <summary>The head with no spouse, for a suit of the head's own.</summary>
    private static void Unwed(World w, Character me)
    {
        foreach (var m0 in w.Marriages.Where(m => m.Has(me.Id)).ToList()) { var sp = w.Char(m0.Other(me.Id)); if (sp != null) sp.Alive = false; }
        w.Marriages.RemoveAll(m => m.Has(me.Id));
        foreach (var r in w.Relationships.Where(r => r.Bond == BondType.Marriage && (r.FromId == me.Id || r.ToId == me.Id))) r.Bond = BondType.None;
    }

    // ---------------- the tie, by name ----------------

    [Fact]
    public void The_helper_names_each_tie_from_a_built_world_and_says_nothing_for_a_stranger()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!; Assert.Equal("female", wife.Sex);
        var other = Other(w, house); var third = Other(w, house, 1); var fourth = Other(w, house, 2);
        wife.BornHouseId = other.Id;
        var mother = Person(w, other, "f_wifes_mother", "female", 68); wife.MotherId = mother.Id;
        var brother = Person(w, other, "f_wifes_brother", "male", 38); brother.MotherId = mother.Id;
        var son = Person(w, house, "f_son", "male", 20); son.FatherId = me.Id;
        var daughter = Person(w, house, "f_daughter", "female", 18); daughter.FatherId = me.Id;
        var friend = Person(w, third, "f_friend"); var foe = Person(w, fourth, "f_foe"); var stranger = Person(w, Other(w, house, 3), "f_stranger");
        me.Life ??= new Life(); me.Life.Friends[friend.Id] = w.Turn - 2; me.Life.Enemies[foe.Id] = w.Turn - LifeSystem.OldTieYears - 1;

        Assert.Equal("your wife", Ties.Closest(w, me, wife));
        Assert.Equal("your son", Ties.Closest(w, me, son));
        Assert.Equal("your daughter", Ties.Closest(w, me, daughter));
        Assert.Equal("your wife's mother", Ties.Closest(w, me, mother));
        Assert.Equal("your wife's brother", Ties.Closest(w, me, brother));
        Assert.Equal($"your friend since year {w.Turn - 2}", Ties.Closest(w, me, friend));
        Assert.Equal("your old enemy", Ties.Closest(w, me, foe));
        Assert.Equal("", Ties.Closest(w, me, stranger)); Assert.Equal(stranger.Name, Ties.Named(w, me, stranger));

        // the ward taken into the household
        var ward = Person(w, Other(w, house, 3), "f_ward", "male", 12);
        HouseholdSystem.TakeIn(w, me, ward, HouseholdSystem.Ward);
        Assert.Equal("your ward", Ties.Closest(w, me, ward));

        // a house, by what it is to you; nothing for your own house or a stranger's
        Assert.Equal("your wife's family", Ties.HouseWords(w, me, other));
        Assert.Equal($"{other.Name}, your wife's family,", Ties.HouseNamed(w, me, other));
        Assert.Equal("your friend " + friend.Name.Split(' ')[0] + "'s house", Ties.HouseWords(w, me, third));
        Assert.Equal("your old enemy's house", Ties.HouseWords(w, me, fourth));
        Assert.Equal("", Ties.HouseWords(w, me, house));
        Assert.Equal("", Ties.HouseWords(w, me, Other(w, house, 4)));

        // said of the head in the third person for the chronicle, he or she by the head's sex
        string his = Pronoun.His(me);
        Assert.Equal($"{his} wife's family", Ties.Third("your wife's family", me));
        Assert.Equal($"of {his} year at the Academy", Ties.Third("of your year at the Academy", me));
    }

    [Fact]
    public void A_year_mate_of_the_Academy_is_said_as_one()
    {
        var (w, tc, _, me) = Start("the_academy");
        var mate = w.Academy!.Cohort.Select(w.Char).OfType<Character>().First(c => c.Id != me.Id);
        Assert.Equal("of your year at the Academy", Ties.Closest(w, me, mate));
    }

    [Fact]
    public void The_bench_says_the_house_is_the_judges_wifes_family_in_the_third_person()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!; var other = Other(w, house); wife.BornHouseId = other.Id;
        var b = new OfficeBusiness { Id = "f_hear", Kind = LadderSystem.Hearing, HolderId = me.Id, HouseA = other.Id, EstateId = "merchants", RightId = other.Id, Turn = w.Turn };
        string line = LadderSystem.HearingLine(w, b, me, true, false);
        Assert.Contains($"{Pronoun.His(me)} wife's family", line); Assert.Contains("found for " + other.Name, line); Third(line);
        // a stranger's house is named alone
        var stranger = Other(w, house, 3);
        var s = new OfficeBusiness { Id = "f_hear_s", Kind = LadderSystem.Hearing, HolderId = me.Id, HouseA = stranger.Id, EstateId = "merchants", RightId = stranger.Id, Turn = w.Turn };
        Assert.DoesNotContain("family", LadderSystem.HearingLine(w, s, me, true, false));
    }

    [Fact]
    public void The_count_the_war_and_the_vote_say_the_tie_and_are_quiet_for_strangers()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!; var other = Other(w, house); wife.BornHouseId = other.Id;
        var stranger = Other(w, house, 3);

        // the count: the wife stood, and lost by one
        CountRecord R(Character c, int votes, bool won) => new() { Turn = w.Turn, Rung = "Quaestor", RungId = "quaestor", CharacterId = c.Id, Name = c.Name, HouseId = c.HouseId, Votes = votes, Won = won };
        var mine = R(me, 30, true); var cut = R(Person(w, stranger, "f_seat", "male"), 15, true);
        var hers = R(wife, 14, false);
        string count = Callbacks.InTheCount(w, me, mine, new[] { cut, hers });
        Assert.StartsWith("Your wife stood in the same count and came third, with 14: one vote short of the last seat.", count); Plain(count);
        Assert.Equal("", Callbacks.InTheCount(w, me, mine, new[] { cut }));

        // the war: declared by the wife's family, and by a stranger
        string war = Callbacks.War(w, me, other, Economy.HeadOf(w, other));
        Assert.StartsWith($"{other.Name} is your wife's family.", war); Assert.Contains(wife.Name.Split(' ')[0], war); Plain(war);
        Assert.Equal("", Callbacks.War(w, me, stranger, Economy.HeadOf(w, stranger)));

        // the vote on a house
        Assert.Equal($"{other.Name} is your wife's family. You voted against it all the same, and the family will hear of it before the chamber empties.", Callbacks.Vote(w, me, other, -1));
        Assert.Equal("", Callbacks.Vote(w, me, stranger, -1));

        // the face under a card: the tie first
        Assert.Equal("your wife · head of the house", Callbacks.Face(w, me, wife, "head of the house"));
        var sh = Economy.HeadOf(w, stranger)!; Assert.Equal("head of " + stranger.Name, Callbacks.Face(w, me, sh, "head of " + stranger.Name));
    }

    // ---------------- a death in the spouse's family ----------------

    [Fact]
    public void A_death_in_the_spouses_family_is_a_moment_for_the_spouse_and_a_strangers_is_not()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!; var other = Other(w, house); wife.BornHouseId = other.Id;
        var father = Person(w, other, "f_wifes_father", "male", 74); wife.FatherId = father.Id;
        var stranger = Person(w, other, "f_not_kin", "male", 74);

        int told = w.News.Count;
        stranger.Alive = false; LifeSystem.Died(w, stranger);
        Assert.False(YearMoments.WasMourned(w, stranger.Id)); Assert.DoesNotContain(w.News.Skip(told), n => n.Target.StartsWith("dynasty:tree:", StringComparison.Ordinal));
        Assert.False(w.HasFlag(LifeSystem.InLawDiedFlag));

        father.Alive = false; LifeSystem.Died(w, father);
        Assert.True(YearMoments.WasMourned(w, father.Id)); Assert.True(w.HasFlag(LifeSystem.InLawDiedFlag));
        var news = Assert.Single(w.News.Skip(told), n => n.SubjectId == father.Id);
        Assert.Equal("dynasty:tree:" + wife.Id, news.Target); Assert.Contains("has lost her father", news.Text); Plain(news.Text);

        // the report the next year opens on: the spouse and the dead bound, the dead said as the wife's father
        var def = Content.Events.First(e => e.Id == "a_death_in_their_family");
        var binding = Binder.TryBind(def, w, TestContent.Rng())!; Assert.NotNull(binding);
        Assert.True(binding.TryGet("dead", out var dead)); Assert.Equal(father.Id, dead);
        Assert.True(binding.TryGet("spouse", out var sp)); Assert.Equal(wife.Id, sp);
        var text = Content.Text(def.Id)!; var ctx = new EvalContext(w, binding, TestContent.Rng(), Content);
        string body = TextRenderer.Substitute(text.Body, ctx);
        Assert.Contains($"{wife.Name.Split(' ')[0]}'s father", body); Assert.InRange(Words(body), 50, 110); Plain(body);
        foreach (var v in text.Versions) { string vb = TextRenderer.Substitute(v.Body, ctx); Assert.Contains($"{wife.Name.Split(' ')[0]}'s father", vb); Plain(vb); Assert.InRange(Words(vb), 50, 110); }
        foreach (var (id, label) in text.Choices) { string l = TextRenderer.Substitute(label, ctx); Assert.InRange(Words(l), 4, 16); Plain(l); }
        foreach (var choice in def.Choices)
            foreach (var log in choice.Effects.OfType<Praetoria.Core.Events.LogEffect>()) Third(TextRenderer.Substitute(log.Text, ctx));

        // not close to him: no card of its own, and the year in brief still has the line
        w.Turn++; YearInBrief.Mark(w);
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind == YearMoments.Mourned);
    }

    [Fact]
    public void A_death_in_the_spouses_family_of_one_the_head_was_close_to_is_a_card()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!; var other = Other(w, house); wife.BornHouseId = other.Id;
        var mother = Person(w, other, "f_wifes_mother_c", "female", 70); wife.MotherId = mother.Id;
        me.Life ??= new Life(); me.Life.Friends[mother.Id] = w.Turn - 9;
        mother.Alive = false; LifeSystem.Died(w, mother);
        w.Turn++; YearInBrief.Mark(w);
        var card = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.Mourned);
        Assert.Equal($"{wife.Name.Split(' ')[0]} has lost her mother", card.Title);
        Assert.StartsWith("She had been your friend for nine years, and not only as your wife's mother", card.Why);
        Assert.True(card.Weight >= YearMoments.CardAt); Plain(card.Text); Plain(card.Why); Assert.NotEmpty(card.Close);
    }

    // ---------------- the proposal as a scene ----------------

    [Fact]
    public void The_proposal_is_a_scene_that_remembers_the_suit_and_the_answer_is_spoken()
    {
        var (w, _, house, me) = Start();
        Unwed(w, me);
        var theirs = Other(w, house); var head = Economy.HeadOf(w, theirs)!;
        var them = Person(w, theirs, "f_intended", me.Sex == "male" ? "female" : "male", 27);
        var c = CourtshipSystem.Begin(w, me, them, own: true); c.Since = w.Turn - 3;
        // the year's acts are kept on the suit, with the telling the chronicle used
        int before = c.Acts.Count; c.ActedTurn = -1; CourtshipSystem.Act(w, c, CourtshipSystem.ActTime);
        Assert.Single(c.Acts.Skip(before)); Assert.StartsWith($"time:{w.Turn}:", c.Acts.Last());
        c.Acts.Clear(); c.Acts.Add($"gift:{w.Turn - 2}:2"); c.Acts.Add($"time:{w.Turn - 1}:1");

        var (title, body, yes) = CourtshipSystem.WeddingConfirm(w, c, CourtshipSystem.None, "");
        Assert.Equal($"Marry {them.Name}?", title);
        Assert.StartsWith(head.Name, body); Assert.Contains("“Three years,”", body);
        Assert.Contains("he star charts in the cedar case", body); Assert.Contains("the evenings in the long gallery", body);
        Assert.Contains("The dowry: none.", body); Plain(body);

        // the answer, spoken, before the wedding line; and the wedding day remembers the suit
        c.Consent = 100; c.Favour = 100; int h = w.History.Count;
        Assert.True(CourtshipSystem.Propose(w, c, CourtshipSystem.None, ""));
        var lines = w.History.Skip(h).Select(x => x.Text).ToList();
        int yesAt = lines.FindIndex(l => l.Contains(" said ") || l.Contains("said yes")), wedAt = lines.FindIndex(l => l.Contains(" wed "));
        Assert.True(yesAt >= 0 && wedAt > yesAt, string.Join(" | ", lines)); Third(lines[yesAt]);
        var m = w.Marriages.Single(x => x.Has(me.Id));
        string why = MomentWords.WeddingWhy(w, m, me, them, true, house);
        Assert.Contains("star charts", why); Assert.Contains($"{them.Name.Split(' ')[0]} says", why); Plain(why);
    }

    [Fact]
    public void A_refusal_is_spoken_by_the_one_who_gives_it_and_an_incoming_suit_has_its_envoy()
    {
        var (w, _, house, me) = Start();
        Unwed(w, me);
        var theirs = Other(w, house); var them = Person(w, theirs, "f_refuser", me.Sex == "male" ? "female" : "male", 27);
        // a no that better terms would have turned is said to be the terms'
        var c = CourtshipSystem.Begin(w, me, them, own: true); c.Consent = 40; c.Favour = 40;
        Assert.False(CourtshipSystem.BestTermsRefused(w, c));
        int h = w.History.Count;
        Assert.False(CourtshipSystem.Propose(w, c, CourtshipSystem.None, ""));
        string no = w.History.Skip(h).Single().Text;
        Assert.Contains("on the terms offered.", no); Assert.True(Words(no) > 20, no); Third(no);
        // one no terms could have bought is not (the Risen Officer playthrough of 2026-12-17: "ask better", of a house asked for no dowry)
        var cold = Person(w, theirs, "f_refuser2", them.Sex, 26);
        var c2 = CourtshipSystem.Begin(w, me, cold, own: true); c2.Consent = 0; c2.Favour = 0;
        Assert.True(CourtshipSystem.BestTermsRefused(w, c2));
        h = w.History.Count;
        Assert.False(CourtshipSystem.Propose(w, c2, CourtshipSystem.None, ""));
        string no2 = w.History.Skip(h).Single().Text;
        Assert.Contains("it was not the terms: none better could have been offered.", no2); Assert.DoesNotContain("ask better", no2);
        Assert.DoesNotContain("on the terms offered", no2); Third(no2);
        // asked again another year, it is said as again, not word for word as the year before (the Risen Officer playthrough of 2026-12-17)
        c2.AskedTurn = w.Turn; w.Turn++; c2.Consent = 0; c2.Favour = 0;
        h = w.History.Count;
        Assert.False(CourtshipSystem.Propose(w, c2, CourtshipSystem.None, ""));
        string again = w.History.Skip(h).Single().Text;
        Assert.Contains($"refused the match between {me.Name} and {cold.Name} again.", again); Assert.NotEqual(no2, again); Third(again);

        // another house asks for a daughter of yours: their head, or the suitor, has come for the answer
        var daughter = Person(w, house, "f_asked_for", "female", 20); daughter.FatherId = me.Id;
        var suitor = Person(w, Other(w, house, 1), "f_suitor", "male", 24);
        var inc = new Courtship { Id = "f_incoming", SuitorId = suitor.Id, TargetId = daughter.Id, Incoming = true, Since = w.Turn - 2, Favour = 80, Consent = 80 };
        w.Courtships.Add(inc);
        string asking = SuitScenes.Asking(w, inc);
        Assert.Contains("has come in person for the answer", asking); Assert.Contains("for two years", asking); Plain(asking);
    }

    [Fact]
    public void The_kept_suit_of_an_old_save_still_reads()
    {
        var (w, _, house, me) = Start();
        var other = Other(w, house); var son = Person(w, house, "f_old_son", "male", 24); son.FatherId = me.Id; var bride = Person(w, other, "f_old_bride", "female", 22);
        var m = new Marriage { A = son.Id, B = bride.Id, Since = w.Turn, Kind = CourtshipSystem.Arranged };
        w.Facts[CourtshipSystem.CourtedFact + m.A + ":" + m.B] = $"{w.Turn - 2}|{son.Id}|0";   // three fields, as before acts were kept
        Assert.StartsWith(son.Name + " first asked", MomentWords.CourtedWhy(w, m, son, bride, false));
        Assert.Equal("", MomentWords.OnTheDay(w, m, son, bride, false));
        Assert.Empty(SuitScenes.Read(new[] { "not an act", "gift:x:1" }));
    }

    // ---------------- the cadet's empty tree ----------------

    [Fact]
    public void A_cadet_of_your_own_making_with_no_parents_is_given_who_keeps_the_house()
    {
        var c = CharacterWorkshop.Presets(Content).Single(p => p.name == "The Heir").spec.Clone();
        c.Academy = true; c.Father = null; c.Mother = null; c.Siblings.Clear(); c.Children.Clear(); c.Spouse = null;
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), CharacterWorkshop.BaseFor(c)), 3);
        CharacterWorkshop.Apply(w, Content, c);
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        Assert.Equal(me.Id, w.CameOf); Assert.Contains("Your parents died when you were small", w.Came);
        Assert.True(w.Came.Contains("old steward") || w.Came.Contains("places for the heirs"));
        Assert.Equal($"the last of {CourtshipSystem.HouseSaid(house)}, orphaned young", Kinship.ChildOfSays(w, me));
        foreach (var para in w.Came.Split("\n\n")) Plain(para);

        // with a brother made, the parents are on the tree as the dead, and named
        var s = CharacterWorkshop.Presets(Content).Single(p => p.name == "The Heir").spec.Clone();
        s.Academy = true; s.Father = null; s.Mother = null; s.Children.Clear(); s.Spouse = null; s.Siblings.Clear(); s.Siblings.Add(new KinSpec { Age = 14, Sex = "male" });
        var w2 = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), CharacterWorkshop.BaseFor(s)), 3);
        CharacterWorkshop.Apply(w2, Content, s);
        var father = w2.Char(w2.Protagonist!.FatherId)!; Assert.False(father.Alive);
        Assert.Contains($"Your father, {father.Name},", w2.Came); Assert.Contains("steward", w2.Came);
    }
}
