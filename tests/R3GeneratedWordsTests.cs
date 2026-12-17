using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 3 of the persona loop, the writing pass brought to the generated cards (docs/WRITING.md): the hearing before the bench
/// as a case with facts, a teller and short spoken choices; the closest true tie between two people in words (Ties), said in the gallery,
/// the count and the death of an in-law; the rival's slights with the rival's own words, never twice in ten years, and reasons that are
/// the rival's real grievance, never the rival's own insult; the speech in the chamber in the speaker's words, and the vote on the first
/// rung as a card; the courtship remembered at the wedding; the Academy's start with its parents and its past on the first screen; the
/// agents' report with a speaker; and the chronicle's headline as the year's weightiest line.</summary>
public class R3GeneratedWordsTests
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
    /// <summary>House rules for player-facing text: no em or en dash, no "(s)", no doubled space, no hyphen for a minus.</summary>
    private static void Plain(string s)
    {
        Assert.DoesNotContain("—", s); Assert.DoesNotContain("–", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotContain("  ", s);
        Assert.DoesNotMatch(@"\(-\d", s); Assert.DoesNotContain("{", s);
    }

    // ---------------- the closest true tie ----------------

    [Fact]
    public void Ties_say_a_spouses_kin_as_the_wifes_an_enemy_of_record_and_never_a_bare_dislike_in_a_list()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!; Assert.Equal("female", wife.Sex);
        var other = Other(w, house); var mother = Person(w, other, "t_wifes_mother", "female", 70); wife.MotherId = mother.Id;
        Assert.Equal("your wife", Ties.Closest(w, me, wife));
        Assert.Equal("your wife's mother", Ties.Closest(w, me, mother));
        Assert.True(Ties.Of(w, me, mother).Kin);

        var foe = Person(w, other, "t_old_foe"); me.Life ??= new Life();
        me.Life.Enemies[foe.Id] = w.Turn - LifeSystem.OldTieYears - 1;
        Assert.Equal("your old enemy", Ties.Closest(w, me, foe)); Assert.True(Ties.Of(w, me, foe).Hostile);
        Assert.Equal("your old enemy", Ties.Worth(w, me, foe));

        // one who only dislikes you, with someone else worse: "no friend of yours" on a card, nothing in a list of names
        var cold = Person(w, other, "t_cold"); var worse = Person(w, other, "t_worse");
        w.Relationship(cold.Id, me.Id).Disposition = LifeSystem.EnemyAt - 20; w.Relationship(worse.Id, me.Id).Disposition = -100;
        Assert.Equal("no friend of yours", Ties.Closest(w, me, cold)); Assert.Equal("", Ties.Worth(w, me, cold));
        Assert.Equal($"{mother.Name}, your wife's mother,", Ties.Named(w, me, mother));
    }

    [Fact]
    public void The_death_of_a_spouses_mother_is_told_as_the_spouse_takes_it_not_as_a_figure()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!; var other = Other(w, house);
        var mother = Person(w, other, "t_mother_dies", "female", 71); wife.MotherId = mother.Id;
        mother.Alive = false;
        string grief = Ties.Grief(w, me, mother);
        Assert.StartsWith($"{mother.Name}, your wife's mother, is dead at 71. {wife.Name.Split(' ')[0]} has lost her mother. ", grief);
        Assert.True(Words(grief) > 20); Plain(grief);
        Assert.Equal("", Ties.Grief(w, me, Person(w, other, "t_stranger")));   // no kin of the wife: nothing

        // told to the player as she dies, about the one who died, and it opens the wife on the tree (round 3, family: the news is the
        // dead sister's, so the year in brief and the kin-death card are one thing)
        int told = w.News.Count; var sister = Person(w, other, "t_wife_sister", "female", 40); sister.MotherId = mother.Id;
        sister.Alive = false; LifeSystem.Died(w, sister);
        var line = Assert.Single(w.News.Skip(told), n => n.SubjectId == sister.Id && n.Target == "dynasty:tree:" + wife.Id);
        Assert.Contains("your wife's sister", line.Text); Assert.Contains("has lost her sister", line.Text);
    }

    // ---------------- the hearing before the bench ----------------

    [Fact]
    public void A_hearing_is_a_case_with_facts_a_teller_the_plain_law_and_choices_of_four_to_sixteen_words()
    {
        var (w, _, house, me) = Start();
        var other = Other(w, house); int tellings = 0; var seen = new HashSet<string>();
        foreach (var estate in LadderSystem.HearingCases.Keys)
            for (int i = 0; i < 12; i++)
            {
                var b = new OfficeBusiness { Id = $"t_hear_{estate}_{i}", Kind = LadderSystem.Hearing, HolderId = me.Id, HouseA = other.Id, EstateId = estate,
                    RightId = i % 2 == 0 ? LadderSystem.Estate : other.Id, Turn = w.Turn };
                var k = LadderSystem.CaseOf(b); seen.Add(k.Matter);
                string says = LadderSystem.HearingSays(w, Content.Policies, b);
                Assert.Contains("plainly", says); Assert.Contains(other.Name, says); Assert.Contains(k.Matter.Replace("{house}", other.Name), says);
                Assert.DoesNotContain("have brought", says);   // the old form: "The X have brought House Y before your bench"
                Assert.InRange(Words(says), 60, 140); Plain(says);
                if (says.Contains("the clerk of the court reads")) tellings |= 1; else if (says.Contains("is young, and has rehearsed")) tellings |= 2; else tellings |= 4;
                foreach (var choice in LadderSystem.ChoicesOf(Content.Offices, b))
                {
                    string label = LadderSystem.HearingLabel(w, b, choice);
                    Assert.InRange(Words(label), 4, LadderSystem.LabelWords); Plain(label);
                    Assert.Contains("“", label);   // the verdict, spoken
                }
                string title = LadderSystem.HearingTitle(w, b); Assert.EndsWith(" Against " + other.Name, title);
                string line = LadderSystem.HearingLine(w, b, me, true, b.RightId == LadderSystem.Estate);
                Assert.Contains("finds for " + other.Name, line); Assert.DoesNotContain(" you", " " + line); Plain(line);
            }
        Assert.Equal(7, tellings);   // the clerk, the claimants' advocate and the house's advocate all tell one
        Assert.True(seen.Count >= 15);
    }

    [Fact]
    public void A_hearing_says_who_in_the_gallery_has_a_tie_to_the_judge()
    {
        var (w, _, house, me) = Start();
        var other = Other(w, house); var foe = Person(w, other, "t_gallery_foe"); me.Life ??= new Life();
        me.Life.Enemies[foe.Id] = w.Turn - LifeSystem.OldTieYears - 1;
        var b = new OfficeBusiness { Id = "t_hear_gallery", Kind = LadderSystem.Hearing, HolderId = me.Id, HouseA = other.Id, EstateId = "merchants", RightId = LadderSystem.Estate, Turn = w.Turn };
        string says = LadderSystem.HearingSays(w, Content.Policies, b);
        Assert.Contains("sits in the gallery", says);
        Assert.Contains(", your ", says);
    }

    // ---------------- the rival's voice ----------------

    [Fact]
    public void A_slight_speaks_in_the_rivals_own_words_never_twice_in_ten_years_and_the_chronicle_keeps_it_in_the_third_person()
    {
        var (w, _, house, me) = Start();
        var rival = Economy.HeadOf(w, Other(w, house))!;
        Assert.True(RegardDeeds.Slights.Length >= 20); Assert.Equal(RegardDeeds.Slights.Length, RegardDeeds.Slights.Distinct().Count());
        foreach (var s in RegardDeeds.Slights) { Assert.Contains("“", s); Assert.Contains("{By}", s); Plain(s.Replace("{", "").Replace("}", "")); }
        var said = new List<(int turn, string deed)>();
        for (int y = 0; y < RegardDeeds.SlightRestYears; y++)
        {
            for (int n = 0; n < 2; n++)
            {
                var (deed, record) = RegardDeeds.SlightTold(w, rival, me);
                Assert.StartsWith(rival.Name, deed); Assert.Contains("“", deed);
                Assert.Contains(me.Name, record); Assert.DoesNotContain(" you ", " " + record.Split('“')[0] + " ");   // the chronicle's own words are in the third person
                Plain(deed); Plain(record);
                said.Add((w.Turn, deed));
            }
            w.Turn++;
        }
        Assert.Equal(said.Count, said.Select(x => x.deed).Distinct().Count());   // twenty slights in ten years, no two alike
        Assert.Equal("Gaius cut you dead at the games", RegardDeeds.Deed("Gaius cut you dead at the games. “I don't believe we have met,” he said."));
    }

    [Fact]
    public void A_reason_for_ill_will_is_the_rivals_grievance_never_the_rivals_own_slight()
    {
        var (w, _, house, me) = Start();
        var other = Other(w, house); var rival = Person(w, other, "t_slighter");
        // the rival slighted you three times: their regard of you moves, noted as their own slight
        for (int i = 0; i < 3; i++) RegardBook.Move(w, rival.Id, me.Id, -10, RegardBook.Slight, rival.Id, $"{rival.Name} cut you dead at the games");
        string ill = Reasons.IllOfYou(w, rival, me);
        Assert.Equal($"{rival.Name} has slighted you three times, and has never once said why", ill);
        Assert.DoesNotContain("cut you dead", MomentWords.Grudge(w, rival, me));
        // a slight you dealt them is their grievance, and is said
        RegardBook.Move(w, rival.Id, me.Id, -15, RegardBook.Slight, me.Id, $"You laughed aloud at {rival.Name}'s speech in the chamber");
        Assert.Equal($"you slighted {rival.Name} in year {w.YearOfRecord}", Reasons.IllOfYou(w, rival, me));
    }

    [Fact]
    public void The_rival_speaks_at_a_war_a_censure_and_a_suit_in_plain_words()
    {
        var (w, _, house, _) = Start();
        var rival = Economy.HeadOf(w, Other(w, house))!;
        foreach (var occasion in new[] { RivalWords.War, RivalWords.Censure, RivalWords.Suit })
        {
            string said = RivalWords.Say(w, rival, occasion); Assert.Contains("“", said); Plain(said);
            Assert.Contains(rival.Name, said);
            Assert.Contains(rival.Name.Split(' ')[0], RivalWords.Say(w, rival, occasion, named: false));
        }
    }

    // ---------------- the speech and the first rung ----------------

    [Fact]
    public void A_speech_is_quoted_in_the_speakers_words_and_a_vote_on_the_first_rung_is_a_card_with_your_part_in_it()
    {
        var (w, _, house, me) = Start();
        var other = Other(w, house);
        var m = new Motion { Id = "t_first_citizen", Kind = "elevation", TargetId = other.Id, TitleId = "archduke", ProposerHouseId = other.Id, ProposedTurn = w.Turn };
        Assert.Same(Speeches.FirstCitizenAgainst, Speeches.WordsFor(w, m, -1)); Assert.Same(Speeches.FirstCitizenFor, Speeches.WordsFor(w, m, 1));
        string words = Speeches.Words(w, m, house.Id, -1);
        Assert.Contains(words.Replace(other.Name, "{target}"), Speeches.FirstCitizenAgainst);
        Assert.Equal("“It is plain,” you told the chamber.", Speeches.Quoted("It is plain.", "you"));
        foreach (var pool in new[] { Speeches.FirstCitizenFor, Speeches.FirstCitizenAgainst, Speeches.RankFor, Speeches.RankAgainst, Speeches.StrikeFor, Speeches.StrikeAgainst,
                     Speeches.WarFor, Speeches.WarAgainst, Speeches.PeaceFor, Speeches.PeaceAgainst, Speeches.PowersFor, Speeches.PowersAgainst, Speeches.LawFor, Speeches.LawAgainst, Speeches.PlainFor, Speeches.PlainAgainst })
            foreach (var line in pool) { Plain(line.Replace("{target}", "House Test")); Assert.InRange(Words(line), 4, 30); }

        // you voted against your bench and spoke against it, and the Republic held
        m.Votes[house.Id] = -1; m.Resolved = true; m.Passed = false; m.ResolvedTurn = w.Turn; m.ForWeight = 79; m.AgainstWeight = 86;
        w.WorldCounters[Speeches.SpokeKey(m.Id, house.Id)] = w.Turn + 1; w.WorldCounters[Speeches.SideKey(m.Id, house.Id)] = -1;
        w.Motions.Add(m);
        w.Turn++; YearInBrief.Mark(w);
        var card = Assert.Single(YearMoments.For(w, Content), x => x.Key == "act:" + m.Id);
        Assert.Equal("The Republic holds", card.Title); Assert.Equal(YearMoments.GreatVote, card.Weight); Assert.True(card.Weight >= YearMoments.CardAt);
        Assert.Contains("thrown out 79 to 86", card.Text);
        Assert.StartsWith($"The Senate was asked to make {other.Name} ", card.Why); Assert.Contains(". You voted against", card.Why); Assert.Contains("rose to speak against it", card.Why); Assert.Contains("held by 7 seats", card.Why);
        Assert.Contains(Speeches.Quoted(words, "you"), card.Why);
        Plain(card.Why); Assert.NotEmpty(card.Close);
    }

    // ---------------- the courtship and the wedding ----------------

    [Fact]
    public void A_wedding_remembers_the_courtship_and_keeps_the_dowry_said()
    {
        var (w, _, house, me) = Start();
        var other = Other(w, house);
        var son = Person(w, house, "t_suitor", "male", 24); son.FatherId = me.Id;
        var bride = Person(w, other, "t_bride", "female", 22);
        var c = new Courtship { Id = "t_court", SuitorId = son.Id, TargetId = bride.Id, Since = w.Turn - 3, Favour = 90, Consent = 90 };
        w.Courtships.Add(c);
        Assert.Equal($", three years after {Pronoun.He(son)} first asked", CourtshipSystem.CourtedSays(w, son, bride));
        // the year's acts are told as scenes, in plain words, and vary
        var acts = new HashSet<string>();
        for (int y = 0; y < 8; y++) { w.Turn++; c.ActedTurn = -1; acts.Add(CourtshipSystem.Act(w, c, CourtshipSystem.ActTime)); }
        Assert.True(acts.Count >= 2); foreach (var a in acts) { Plain(a); Assert.Contains(son.Name, a); }
        c.Since = w.Turn - 3;
        int before = w.History.Count;
        var m = CourtshipSystem.Wed(w, son, bride, CourtshipSystem.Arranged);
        var line = Assert.Single(w.History.Skip(before), h => h.Text.Contains(" weds "));
        Assert.Contains($"three years after {Pronoun.He(son)} first asked", line.Text); Plain(line.Text);
        Assert.Equal($"{son.Name} first asked for {bride.Name} in year {w.Turn - 3}, three years before, and kept asking.", MomentWords.CourtedWhy(w, m, son, bride, false));
    }

    // ---------------- the suitor and the door ----------------

    [Fact]
    public void A_suitor_and_one_at_the_door_are_scenes_with_speech_and_the_figures_stay_in_the_facts()
    {
        var (w, _, house, me) = Start();
        var other = Other(w, house); other.Legitimacy = 76;
        var daughter = Person(w, house, "t_daughter", "female", 19); daughter.FatherId = me.Id;
        var suitor = Person(w, other, "t_suitor_b", "male", 23);
        var tellings = new HashSet<string>();
        for (int i = 0; i < 12; i++)
        {
            var c = new Courtship { Id = "t_suit_" + i, SuitorId = suitor.Id, TargetId = daughter.Id, Incoming = true, Since = w.Turn };
            string said = Questions.SuitorSays(w, c, me, suitor, daughter, false);
            Assert.Contains(suitor.Name, said); Assert.Contains("\u201c", said); Assert.Contains("whose name nobody questions", said);
            Assert.DoesNotContain("legitimacy", said); Plain(said);
            tellings.Add(said.Contains("comes to your door") ? "door" : said.Contains("A letter comes") ? "letter" : "envoy");
        }
        Assert.True(tellings.Count >= 2);
        // a head who shares a first name with the one asked for speaks under the full name (the playthrough: "“Orrin talks of Livia more
        // than is quite proper,” Livia says", the suitor's head and your sister both Livia)
        var head = Economy.HeadOf(w, other)!; string was = head.Name; head.Name = "Livia " + was.Split(' ')[^1];
        int doors = 0;
        for (int i = 0; i < 12; i++)
        {
            string said = Questions.SuitorSays(w, new Courtship { Id = "t_suit_" + i, SuitorId = suitor.Id, TargetId = daughter.Id, Incoming = true, Since = w.Turn }, me, suitor, daughter, false);
            if (!said.Contains("comes to your door")) continue;
            doors++; Assert.Contains($"” {head.Name} says", said); Assert.DoesNotContain("” Livia says", said);
        }
        Assert.True(doors > 0); head.Name = was;
        var ward = Person(w, other, "t_ward", "male", 12);
        string asks = Questions.DoorSays(w, me, ward, other, true, "ward");
        Assert.Contains("as a ward", asks); Assert.Contains("is 12", asks); Assert.Contains("\u201c", asks); Plain(asks);
        string place = Questions.DoorSays(w, me, Person(w, other, "t_place", "female", 30), other, false, "steward");
        Assert.Contains("ask for a place in your household, as a steward", place); Plain(place);
    }

    // ---------------- the Academy's start ----------------

    [Fact]
    public void The_Academy_start_names_the_parents_and_who_keeps_the_house()
    {
        var (w, _, _, me) = Start("the_academy");
        Assert.Equal(me.Id, w.CameOf);
        Assert.Contains("Your father, Aulus Vega", w.Came); Assert.Contains("your mother, Livia", w.Came); Assert.Contains("steward", w.Came);
        Assert.Equal("the only child of the late Aulus and Livia Vega", Kinship.ChildOfSays(w, me));
        Plain(w.Came);
    }

    // ---------------- the agents ----------------

    [Fact]
    public void The_agents_report_has_a_speaker_and_a_line_of_speech()
    {
        var (w, _, house, me) = Start();
        var owner = Economy.HeadOf(w, Other(w, house))!;
        var f = new SchemeFound { Id = "t_found", OwnerId = owner.Id, OwnerHouseId = owner.HouseId, TargetId = me.Id, Kind = SchemeSystem.Discredit, Turn = w.Turn };
        string said = Questions.AgentsSay(w, me, house, owner, f);
        Assert.Contains("“", said); Plain(said);
        Assert.True(said.Contains("your spymaster") || said.StartsWith("A clerk of the household"), said);
    }

    // ---------------- the chronicle's headline ----------------

    [Fact]
    public void The_years_headline_is_its_weightiest_line_not_its_last()
    {
        var lines = new List<HistoryEntry>
        {
            new() { Turn = 18, Text = "Octavia Lucent dies at 71." },
            new() { Turn = 18, Text = "Knowing a thing and being known to know it are different kinds of wealth.", EventId = "the_work_of_years" },
            new() { Turn = 18, Text = "Marcus Vega finds for House Orlov." },
        };
        Assert.Equal("Octavia Lucent dies at 71.", ChronicleNotable.Headline(lines)!.Text);
        lines.RemoveAt(0);
        Assert.Equal("Knowing a thing and being known to know it are different kinds of wealth.", ChronicleNotable.Headline(lines)!.Text);   // a report's line over a routine verdict
        Assert.True(ChronicleNotable.Weight("House Vey declares war on House Harrow.") > ChronicleNotable.Weight("Marcus Vega weds Valeria Lucent of House Lucent."));
        Assert.True(ChronicleNotable.Weight("Lucan Corwin is convicted, and holds a command.") > ChronicleNotable.Weight("The Senate elects its consuls: Gaius and Livia."));
        Assert.Equal(ChronicleNotable.RoutineWeight, ChronicleNotable.Weight("Marcus Vega finds for House Orlov."));
        Assert.Equal(ChronicleNotable.SmallWeight, ChronicleNotable.Weight("Bulwark Squadron will fight in skirmish order."));
        Assert.Equal(ChronicleNotable.WarWeight, ChronicleNotable.Weight("House Corwin takes Vesta from House Vega."));
        Assert.Null(ChronicleNotable.Headline(new List<HistoryEntry>()));
    }
}
