using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 3: words the engine writes that contradict the game, or themselves. The year in brief said a whip
/// "did not hold" and, in the same paragraph, "your whip turned it"; the war "with House Thorne", the player's own house, was over; "you was
/// where they dug"; "House Ferro moves that the Senate commission House Ferro". The guard at the end plays several starts for sixteen
/// years and reads every line of the brief, the year's moments and the chronicle for the seams the players found.</summary>
public class R3TruthWordsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (World w, TurnController tc, House house, Character me) Start(string start = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static void NextYear(World w) { w.Turn++; YearInBrief.Mark(w); }
    private static House Foe(World w, House mine, int nth = 0) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).Skip(nth).First();
    private static string Region(World w) => w.Galaxy!.Regions.OrderBy(r => r.Id, StringComparer.Ordinal).First().Id;

    // ---------------- the whip: one truth about what it did ----------------

    [Fact]
    public void A_whip_that_moved_a_house_only_to_stand_aside_is_said_so_in_both_places()
    {
        var (w, _, house, _) = Start();
        var mover = Foe(w, house); var whipped = Foe(w, house, 1);
        var m = new Motion { Id = "m_r3w", Kind = "relief", ProposerHouseId = mover.Id, TargetId = Region(w), ProposedTurn = w.Turn, Resolved = true, Passed = true, ForWeight = 90, AgainstWeight = 80, ResolvedTurn = w.Turn };
        m.Votes[house.Id] = -1; m.Votes[whipped.Id] = 0; m.Seats[whipped.Id] = 14;
        m.Lobby[whipped.Id] = -3; m.Lobbied.Add(house.Id + "→" + whipped.Id); m.Marks[whipped.Id] = SenateSystem.MarkWhipped;
        m.Swing = $"as the year opened it stood at 100 to 70. Who moved: {whipped.Name} (14 seats) went from for to standing aside: {SenateSystem.WhipMoved(m, whipped.Id)}";
        w.Motions.Add(m);
        NextYear(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.Votes).Text;
        Assert.Contains($"Your whip moved {whipped.Name} to stand aside, though not to vote your way.", line);
        Assert.Contains("your whip moved it to stand aside", line);
        Assert.DoesNotContain("did not hold", line); Assert.DoesNotContain("turned it", line);
        // a house whipped one way that voted the other: the whip did not hold, and nothing says it turned
        m.Votes[whipped.Id] = 1; m.Marks.Remove(whipped.Id); m.Swing = "";
        line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.Votes).Text;
        Assert.Contains($"Your whip on {whipped.Name} did not hold: it voted the other way.", line); Assert.DoesNotContain("turned", line);
        m.Votes[whipped.Id] = -1; m.Marks[whipped.Id] = SenateSystem.MarkWhipped;
        Assert.Equal("your whip turned it", SenateSystem.WhipMoved(m, whipped.Id));
    }

    // ---------------- the war that is over is with the other house ----------------

    [Fact]
    public void The_war_a_campaign_was_for_is_never_with_the_house_itself()
    {
        var (w, _, house, _) = Start();
        var foe = Foe(w, house);
        Assert.Equal("", FleetSystem.CampaignFoe(w, house.Id, house.Id));   // nothing to say: never the house's own name
        Assert.Equal(foe.Name, FleetSystem.CampaignFoe(w, house.Id, foe.Id));
        w.PastWars.Add(new War { HouseA = house.Id, HouseB = foe.Id, Since = 1, Ended = w.Turn });
        Assert.Equal(foe.Name, FleetSystem.CampaignFoe(w, house.Id, house.Id));   // the object taken: the war's other side
    }

    // ---------------- the slights: whose they were ----------------

    [Fact]
    public void Slights_he_dealt_you_are_said_as_his_and_counted_as_they_were_dealt()
    {
        var (w, _, house, me) = Start();
        var him = Economy.HeadOf(w, Foe(w, house))!;
        foreach (int year in new[] { 2, 3, 4 }) { w.Turn = year; RegardBook.Move(w, him.Id, me.Id, -6, RegardBook.Slight, him.Id, $"{him.Name} cut you dead at the games."); }
        string said = MomentWords.Grudge(w, him, me);
        Assert.Equal($"{him.Name} has slighted you three times, the last in year 4, and thinks the less of you for each.", said);
        Assert.DoesNotContain("your slights", said);
        // the chronicle has the deed with the player named, never "you"
        Assert.Equal($"{him.Name} cut {me.Name} dead at the games.", RegardDeeds.Named(w, $"{him.Name} cut you dead at the games."));
        Assert.Equal($"{him.Name} laughed aloud at {me.Name}'s speech in the chamber.", RegardDeeds.Named(w, $"{him.Name} laughed aloud at your speech in the chamber."));
    }

    // ---------------- the dead and the one after them ----------------

    [Fact]
    public void The_fallen_line_names_an_heir_the_pronoun_would_confuse_and_a_consul_elect_never_sat()
    {
        var (w, _, house, _) = Start();
        var foe = Foe(w, house); var dead = Economy.HeadOf(w, foe)!;
        var same = new Character { Id = "r3_heir_same", Name = "Tarren Vell", Sex = dead.Sex, HouseId = foe.Id, Age = 30 };
        var other = new Character { Id = "r3_heir_other", Name = "Ilse Vell", Sex = dead.Sex == "female" ? "male" : "female", HouseId = foe.Id, Age = 30 };
        string said = YearMoments.FallenWhy(w, dead, same, 30, 0, YearMoments.AsConsul);
        Assert.EndsWith($"{same.Name} never has.", said);   // not "He heard your name from the ivory chair. He never has."
        Assert.EndsWith($"{Pronoun.HeCap(other)} never has.", YearMoments.FallenWhy(w, dead, other, 30, 0, YearMoments.AsConsul));
        string elect = YearMoments.FallenWhy(w, dead, same, 30, 0, YearMoments.AsConsulElect);
        Assert.DoesNotContain("ivory chair", elect); Assert.Contains("from the benches", elect);
        // chosen at this year's count and dead before taking the chair: a consul-elect
        var chair = ElectionSystem.ConsulOffices(Content.Offices).First();
        w.Offices.Add(new OfficeHolding { OfficeId = chair.Id, HouseId = foe.Id, CharacterId = dead.Id, SinceTurn = w.Turn });
        DynastySystem.Die(w, dead.Id, "of a fever");
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Fallen);
        Assert.Equal($"{dead.Name}, consul-elect, is dead", card.Title); Assert.DoesNotContain("ivory chair", card.Why);
    }

    // ---------------- schemes: "you was where they dug" ----------------

    [Fact]
    public void A_scheme_on_you_is_said_in_plain_grammar_and_its_exposure_names_whose_legitimacy()
    {
        var (w, _, house, me) = Start();
        var them = Economy.HeadOf(w, Foe(w, house))!;
        Assert.Equal("spy on your house", SchemeSystem.Doing(SchemeSystem.Spy, "you", true));
        Assert.Equal("steal from your house", SchemeSystem.Doing(SchemeSystem.Steal, "you", true));
        Assert.Equal("discredit you", SchemeSystem.Doing(SchemeSystem.Discredit, "you", true));
        Assert.Equal($"spy on the house of {them.Name}", SchemeSystem.Doing(SchemeSystem.Spy, them.Name, false));
        var found = new SchemeFound { Id = "found_r3", OwnerId = them.Id, OwnerHouseId = them.HouseId, TargetId = me.Id, Kind = SchemeSystem.Secret, Turn = w.Turn };
        string after = SchemeSystem.AfterSays(w, found);
        Assert.Contains("it was you they dug into", after); Assert.DoesNotContain("you was", after);
        // the other house's legitimacy, which exposing it costs that house: named as theirs, and good for you
        var chip = new StakeItem("legitimacy:" + them.HouseId, "legitimacy", -3, "−3", $"{w.House(them.HouseId)!.Name}'s legitimacy −3", true);
        Assert.Equal($"{w.House(them.HouseId)!.Name}'s legitimacy", FigureWords.Of(chip));
        Assert.Equal("legitimacy", FigureWords.Of(new StakeItem("legitimacy", "legitimacy", -3, "−3", "Legitimacy −3", false)));
    }

    // ---------------- a house moving about itself ----------------

    [Fact]
    public void A_motion_a_house_moves_about_itself_names_it_once()
    {
        var (w, tc, house, _) = Start();
        var foe = Foe(w, house);
        Assert.Equal("{proposer} moves that the Senate commission one of its own to the office of {office}.", SenateSystem.Own("{proposer} moves that the Senate commission {target} to the office of {office}.", true));
        Assert.Equal("{proposer} petitions the Senate that it be raised to the rank of {rank}.", SenateSystem.Own("{proposer} petitions the Senate that {target} be raised to the rank of {rank}.", true));
        Assert.Equal("{proposer} moves that the Senate commission {target} to the office of {office}.", SenateSystem.Own("{proposer} moves that the Senate commission {target} to the office of {office}.", false));
        var m = new Motion { Id = "m_r3c", Kind = "commission", ProposerHouseId = foe.Id, TargetId = foe.Id, OfficeId = Content.Offices.Defs.First().Id, ProposedTurn = w.Turn, Resolved = true, Passed = true, ForWeight = 90, AgainstWeight = 40, ResolvedTurn = w.Turn };
        string said = tc.Senate.Describe(w, m);
        Assert.Single(Regex.Matches(said, Regex.Escape(foe.Name)));
        w.Motions.Add(m); NextYear(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.Votes).Text;
        Assert.StartsWith($"Commission: {foe.Name}, to the office of {Content.Offices.Defs.First().Name}, its own motion: carried 90 to 40.", line);
    }

    // ---------------- a war lost with nothing lost ----------------

    [Fact]
    public void A_war_lost_without_a_hull_lost_does_not_close_on_the_dead()
    {
        var (w, _, house, _) = Start();
        var foe = Foe(w, house);
        w.PastWars.Add(new War { HouseA = house.Id, HouseB = foe.Id, Since = 1, Ended = w.Turn, ScoreA = 0, ScoreB = 5, Ending = "made peace" });
        NextYear(w);
        var lost = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.WarLost);
        Assert.Equal(MomentWords.WarLostBloodless, lost.CloseFrom);
        foreach (var close in MomentWords.Pools[MomentWords.WarLostBloodless]) Assert.DoesNotMatch(@"\b(dead|fallen|hulls)\b", close.Replace("Not a hull was lost", ""));
    }

    // ---------------- seams: the year said twice, a name said twice ----------------

    [Fact]
    public void A_deed_under_its_year_does_not_say_the_year_again()
    {
        Assert.Equal("Voted down our grain dole.", RegardWhy.Undated(new RegardDeed { Turn = 2, Text = "Voted down our grain dole, year 2." }));
        Assert.Equal("Laughed at the speech.", RegardWhy.Undated(new RegardDeed { Turn = 2, Text = "Laughed at the speech." }));
        Assert.Equal("Voted down our grain dole, year 3.", RegardWhy.Undated(new RegardDeed { Turn = 2, Text = "Voted down our grain dole, year 3." }));
    }

    [Fact]
    public void A_verdict_between_two_houses_names_each_once()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        w.Judgments.Add(new JudgmentRecord { Turn = 3, Kind = "suit", WinnerId = foe.Id, LoserId = house.Id, Judge = "Cassia Sato" });   // a finding: with no praetor it was terms (round 3)
        string said = MomentWords.Thread(w, foeHead, me);
        Assert.Equal($"{foe.Name} had the better of {house.Name} when they last met in court, in year 3.", said);
        Assert.StartsWith("Before this, ", MomentWords.Thread(w, foeHead, me, courtBefore: 4));
    }

    [Fact]
    public void A_round_that_struck_nothing_says_no_hull_was_hit()
    {
        var words = Content.ShipClasses.Words;
        var mine = new List<string> { "Mine0", "Mine1" }; var theirs = new List<string> { "Theirs0", "Theirs1" };
        // the damage the hulls carry from the round before, and nothing struck in this one (round 3: "was hit again" for 0.0)
        var quiet = new BattleRound { N = 3, AttackerTactic = "press", DefenderTactic = "press", AttackerDamage = 0.6, DefenderDamage = 0.6, AttackerStruck = 0, DefenderStruck = 0 };
        string said = BattleProse.Round(words, "battle:quiet", quiet, true, mine, theirs, 0, 0, myDamageBefore: 0.6, theirDamageBefore: 0.6);
        Assert.DoesNotContain("Mine0", said); Assert.DoesNotContain("Theirs0", said);
        var struck = new BattleRound { N = 3, AttackerTactic = "press", DefenderTactic = "press", AttackerDamage = 0.6, DefenderDamage = 0.6, AttackerStruck = 0.3, DefenderStruck = 0.3 };
        Assert.Contains("Mine0", BattleProse.Round(words, "battle:quiet", struck, true, mine, theirs, 0, 0, myDamageBefore: 0.3, theirDamageBefore: 0.3));
    }

    [Fact]
    public void Terms_a_praetor_brought_name_the_praetor_once_and_say_about_half_where_it_is()
    {
        var j = new JudgmentRecord { Turn = 2, Kind = "suit", Judge = "Marcus Vega", How = LadderSystem.PraetorTermsHow, Stake = 5, Sum = 2, Set = 2 };
        string how = LadderSystem.HowSays(j);
        Assert.DoesNotContain("praetor", how);
        Assert.Contains("about half of the 500 credits", how);
        Assert.Contains(", at half of the 600 credits", LadderSystem.HowSays(new JudgmentRecord { Kind = "suit", Judge = "Marcus Vega", How = LadderSystem.PraetorTermsHow, Stake = 6 }));
        Assert.Equal("ruled on the law", LadderSystem.HowSays(new JudgmentRecord { Kind = "suit", Judge = "Marcus Vega", How = "ruled on the law", Stake = 5 }));
    }

    [Fact]
    public void A_birth_names_the_child_in_the_sentence()
    {
        var (w, _, house, me) = Start();
        var child = w.LivingCharacters().Where(c => c.HouseId == house.Id && (c.FatherId == me.Id || c.MotherId == me.Id)).OrderBy(c => c.Age).FirstOrDefault();
        if (child == null) return;
        var parents = new[] { w.Char(child.FatherId), w.Char(child.MotherId) }.Where(c => c != null).Select(c => c!).ToList();
        string why = YearMoments.BirthWhy(w, me, house, child, parents, own: true, place: 1);
        Assert.Contains(": " + child.Name.Split(' ')[0], why);
        if (w.Characters.Values.Count(x => x.HouseId == house.Id) < YearMoments.NewNameFrom) Assert.DoesNotContain("a name new to", why);
    }

    // ---------------- the Academy: one order of merit ----------------

    [Fact]
    public void The_order_of_merit_mid_term_is_the_one_posted_and_the_report_card_starts_from_it()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_academy"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var a = w.Academy!; Assert.True(a.Active); Assert.NotNull(a.Opening);
        int place = AcademyProjection.Build(tc, Content)!.Place, score = AcademyProjection.Build(tc, Content)!.Score;
        Assert.Equal(a.Opening!.Place, place); Assert.Equal(a.Opening.Score, score);
        // standing won in the term moves the live count at once, but not the order as posted: the classmates' term is not in yet
        w.WorldCounters[AcademySystem.StandingKey] = w.Counter(AcademySystem.StandingKey) + 12;
        Assert.True(AcademySystem.Place(w) <= place);
        var model = AcademyProjection.Build(tc, Content)!;
        Assert.Equal(place, model.Place); Assert.Equal(score, model.Score);
        Assert.Equal(score, Assert.Single(model.Cohort, c => c.You).Score);
    }

    // ---------------- the Debating Society: the rival on one side ----------------

    [Fact]
    public void The_debating_society_puts_the_rival_on_one_side_of_the_motion()
    {
        var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "text", "academy_republic.json")));
        var ev = doc.RootElement.EnumerateObject().SelectMany(p => p.Value.ValueKind == System.Text.Json.JsonValueKind.Array ? p.Value.EnumerateArray() : Enumerable.Empty<System.Text.Json.JsonElement>())
            .Single(e => e.TryGetProperty("id", out var id) && id.GetString() == "the_debating_society");
        Assert.Contains("down to speak against it", ev.GetProperty("body").GetString());
        var choices = ev.GetProperty("choices");
        Assert.Contains("against {rival.first}", choices.GetProperty("speak_for_the_motion").GetString());
        Assert.DoesNotContain("against {rival.first}", choices.GetProperty("speak_against_it").GetString());
    }

    // ---------------- the guard: sixteen years of several starts ----------------

    /// <summary>One line the player reads, with where it stands: "brief", "moment", "chronicle", "news" or "report".</summary>
    public sealed record Said(string Start, int Year, string Where, string Text);

    /// <summary>What a start writes over <paramref name="years"/> years: the year in brief and the year's moments as each year opens, the
    /// reports and their answers, the chronicle and the news. Each report is answered with one of its choices that can be taken, picked by a
    /// hash of the year and the report so the runs see more than the first choice.</summary>
    public static List<Said> Played(string start, int years = 16, ulong seed = 11, HashSet<string>? names = null)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), seed);
        var tc = new TurnController(w, Content); var said = new List<Said>();
        int hist = 0, news = 0;
        for (int y = 0; y < years && !w.IsDynastyDead; y++)
        {
            var items = tc.BeginTurn();
            if (w.Protagonist != null)
            {
                foreach (var b in YearInBrief.For(w, Content)) said.Add(new Said(start, w.Turn, "brief", b.Text));
                foreach (var m in YearMoments.For(w, Content))
                    foreach (var t in new[] { m.Title, m.Text, m.Why, m.Close, m.Line }.Where(t => t.Length > 0)) said.Add(new Said(start, w.Turn, "moment", t));
            }
            foreach (var i in items)
            {
                var choices = tc.Offer(i).Where(x => x.Available).ToList(); if (choices.Count == 0) continue;
                uint h = 2166136261; foreach (char ch in i.Fired.Def.Id + w.Turn) h = (h ^ ch) * 16777619;
                tc.Resolve(i, choices[(int)(h % (uint)choices.Count)].Choice.Id);
            }
            tc.EndTurn();
            for (; hist < w.History.Count; hist++) said.Add(new Said(start, w.History[hist].Turn, "chronicle", w.History[hist].Text));
            foreach (var n in w.News.Where(n => n.Seq > news)) said.Add(new Said(start, n.Turn, "news", n.Text));
            news = w.NewsSeq;
        }
        if (names != null) { names.UnionWith(w.Characters.Values.Select(c => c.Name)); names.UnionWith(w.Houses.Values.Select(h => h.Name)); }
        return said;
    }

    /// <summary>A person's or a house's name said twice within a few words of one sentence ("House Ferro moves that the Senate commission
    /// House Ferro"); the chronicle's rounds of a battle are a table of two houses, and are left out. <paramref name="names"/> are the names
    /// of the world's people and houses; without them, any "House X".</summary>
    public static string? TwiceNamed(string text, IReadOnlyCollection<string>? names = null)
    {
        if (text.StartsWith("The rounds at ", StringComparison.Ordinal)) return null;
        foreach (var sentence in Regex.Split(Regex.Replace(text, "“[^”]*”", ""), @"(?<=[.!?:;])\s+"))
        {
            var said = names != null ? names.Where(n => n.Contains(' ') && sentence.Contains(n, StringComparison.Ordinal)) : Regex.Matches(sentence, @"House [A-Z][a-z]+").Select(m => m.Value).Distinct();
            foreach (var n in said)
            {
                var at = Regex.Matches(sentence, @"(?<![\w'])" + Regex.Escape(n) + @"(?![\w])").Select(m => m.Index).ToList();
                for (int i = 1; i < at.Count; i++) if (at[i] - at[i - 1] < 60) return sentence;
            }
        }
        return null;
    }

    /// <summary>Everything the four reports found wrong in the engine's words, as patterns: "you" in the chronicle outside a quotation, a
    /// template seam (" ,", "..", a brace, "(s)", a dash), "turn" where a year is meant, a claim on the count, and a whip said both to have
    /// held and not.</summary>
    public static List<string> Faults(IEnumerable<Said> said, IReadOnlyCollection<string>? names = null)
    {
        var faults = new List<string>();
        foreach (var s in said)
        {
            string t = s.Text, bare = Regex.Replace(t, "“[^”]*”", "");
            void Fault(string why) => faults.Add($"{s.Start}, year {s.Year}, {s.Where}: {why}: {t}");
            if (s.Where == "chronicle" && Regex.IsMatch(bare, @"\b(you|your|yours|yourself|You|Your|Yours|Yourself)\b")) Fault("second person in the chronicle");
            if (t.Contains(" ,", StringComparison.Ordinal)) Fault("a space before a comma");
            if (Regex.IsMatch(t, @"(?<!\.)\.\.(?!\.)") || t.Contains(".,", StringComparison.Ordinal)) Fault("a doubled stop");
            if (t.Contains('{') || t.Contains('}')) Fault("a template brace");
            if (t.Contains("(s)", StringComparison.Ordinal)) Fault("(s)");
            if (t.Contains('\u2014') || t.Contains('\u2013')) Fault("a dash");
            if (Regex.IsMatch(t, @"\b(this|next|last|every|each|per) turn\b(?! of)")) Fault("turn for year");
            if (t.Contains("has the votes to say so", StringComparison.Ordinal)) Fault("a claim on the count");
            if (t.Contains("did not hold", StringComparison.Ordinal) && Regex.Matches(t, @"(House [A-Z][a-z]+) [^.]*did not hold").Select(m => m.Groups[1].Value).Any(h => t.Contains(h + " (", StringComparison.Ordinal) && Regex.IsMatch(t, Regex.Escape(h) + @" \([^)]*\)[^;.]*turned it"))) Fault("a whip both held and not");
            if (TwiceNamed(t, names) is { } sentence) Fault("a name twice in a few words (" + sentence + ")");
        }
        return faults;
    }

    [Theory]
    [InlineData("the_fallen_house")]
    [InlineData("the_old_lion")]
    [InlineData("the_imperial_court")]
    [InlineData("the_new_man")]
    public void Sixteen_years_of_a_start_say_nothing_the_reports_found_wrong(string start)
    {
        var names = new HashSet<string>(StringComparer.Ordinal); var said = Played(start, names: names);
        Assert.Contains(said, s => s.Where == "chronicle"); Assert.Contains(said, s => s.Where == "brief");
        var faults = Faults(said, names);
        Assert.True(faults.Count == 0, string.Join("\n", faults.Distinct().Take(30)));
    }

    [Fact]
    public void The_guard_finds_what_it_is_meant_to_find()
    {
        Said S(string where, string text) => new("test", 1, where, text);
        Assert.Single(Faults(new[] { S("chronicle", "Lucan Corwin cut you dead at the games.") }));
        Assert.Empty(Faults(new[] { S("chronicle", "Lucan Corwin sent word: “This house is with you.”") }));
        Assert.Empty(Faults(new[] { S("brief", "You lost no hull.") }));
        Assert.Single(Faults(new[] { S("brief", "House Ferro moves that the Senate commission House Ferro to the office of Speaker.") }));
        Assert.Single(Faults(new[] { S("brief", "Your vote for the motion, send it., year 2.") }));
        Assert.Single(Faults(new[] { S("brief", "+5 readiness every turn") }));
        Assert.Single(Faults(new[] { S("brief", "Your whips on House Thalen did not hold: it voted the other way. Who moved: House Thalen (14 seats) went from against to standing aside: your whip turned it.") }));
    }

    [Fact]
    public void Dump()
    {
        string? to = Environment.GetEnvironmentVariable("PRAETORIA_DUMP"); if (string.IsNullOrEmpty(to)) return;
        var all = new List<Said>();
        foreach (var s in new[] { "the_academy", "the_fallen_house", "the_imperial_court", "the_risen_officer", "the_old_lion", "the_new_man" }) all.AddRange(Played(s));
        File.WriteAllLines(to, all.Select(x => $"{x.Start}\t{x.Year}\t{x.Where}\t{x.Text.Replace("\n", " / ")}"));
    }
}
