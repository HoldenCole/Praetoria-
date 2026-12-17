using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The owner's playtest of 2026-12-16, on "An Appeal Before Your Bench": "The lines are weak, no context, no content, just a flat
/// line. It's telling you what to do." The card said who appealed against whom and who was in the right, and offered three bare verbs. It
/// tells the quarrel now, in one of six tellings: what was paid, why the praetor is thought to have ruled so, each side's case and what the
/// houses are to you; the verdicts are spoken; the card says what each house's head thinks of you; and "Send it back" really sends it back.</summary>
public class AppealCardTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (World w, TurnController tc, Character me, House house) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_circling_heir"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, me, w.House(me.HouseId)!);
    }

    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();

    private static OfficeBusiness Appeal(World w, Character me, House house, string id, string why, int weight = LadderSystem.Plain, int paid = 9)
    {
        var others = Others(w, house); var praetor = w.LivingCharacters().First(c => c.HouseId == others[2].Id && c.Age >= 25);
        return new OfficeBusiness { Id = id, Kind = LadderSystem.Appeal, RungId = "bench", HolderId = me.Id, Turn = w.Turn, HouseA = others[0].Id, HouseB = others[1].Id, RightId = others[0].Id,
            SubjectId = praetor.Id, Stake = 12, Paid = paid, Matter = "debt", Weight = weight, Why = why,
            Record = $"{others[0].Name} borrowed 3,000 credits of {others[1].Name} in year 4, and owes 2,100 credits still" };   // the longest a matter is said
    }

    private static int Words(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    [Fact]
    public void Each_telling_tells_the_quarrel_the_money_the_praetor_and_both_sides_without_giving_the_verdict()
    {
        var (w, _, me, house) = Start();
        foreach (var why in new[] { LadderSystem.Gift, LadderSystem.Friend, "" })
            for (int t = 0; t < LadderSystem.AppealTellings; t++)
            {
                var b = Appeal(w, me, house, $"ac_{why}_{t}", why); b.Telling = t;
                var (a, bh, pr) = (w.House(b.HouseA)!, w.House(b.HouseB)!, w.Char(b.SubjectId)!);
                string says = LadderSystem.DutySays(w, Content.Policies, b);
                Assert.InRange(Words(says), 60, 140);
                Assert.Contains(a.Name, says); Assert.Contains(bh.Name, says); Assert.Contains(pr.Name, says);
                Assert.Contains(LadderSystem.MatterOf(b), says); Assert.Contains(Money.Credits(12), says);
                Assert.Contains(LadderSystem.AppealWhy(w, b), says);
                Assert.DoesNotContain("was in the right", says); Assert.DoesNotContain("—", says); Assert.DoesNotContain("→", says);
                Assert.DoesNotContain(",,", says); Assert.DoesNotContain("  ", says);
            }
    }

    [Fact]
    public void Why_the_praetor_ruled_so_is_said_by_how_the_case_was_decided()
    {
        var (w, _, me, house) = Start();
        var gift = Appeal(w, me, house, "ac_gift", LadderSystem.Gift);
        Assert.Contains($"says {w.House(gift.HouseB)!.Name} paid for it", LadderSystem.AppealWhy(w, gift));
        var friend = Appeal(w, me, house, "ac_friend", LadderSystem.Friend);
        Assert.Matches("is (his|her|their) .+|the better friend to House .+, the praetor's own", LadderSystem.AppealWhy(w, friend));
        var old = Appeal(w, me, house, "ac_old", "");
        Assert.Contains("has not said", LadderSystem.AppealWhy(w, old));
        w.Char(gift.SubjectId)!.Flags.Add(LadderSystem.ExposedChar);
        Assert.Contains("put out of office for taking money", LadderSystem.AppealWhy(w, gift));
    }

    [Fact]
    public void The_verdicts_are_spoken_and_named_in_sixteen_words_or_fewer()
    {
        var (w, _, me, house) = Start();
        for (int i = 0; i < 12; i++)
            foreach (var weight in new[] { LadderSystem.Plain, LadderSystem.Arguable })
            {
                var b = Appeal(w, me, house, "ac_label_" + i, i % 2 == 0 ? LadderSystem.Gift : LadderSystem.Friend, weight, paid: i % 3 == 0 ? 0 : 9);
                var labels = LadderSystem.DutyChoices(LadderSystem.Appeal).Select(ch => LadderSystem.AppealLabel(w, b, ch)).ToList();
                Assert.All(labels, l => { Assert.StartsWith("“", l); Assert.InRange(Words(l), 4, LadderSystem.LabelWords); });
                Assert.EndsWith("Overturn it.", labels[0].Replace("Overturn the ruling.", "Overturn it."));
                Assert.EndsWith("Send it back.", labels[1]); Assert.EndsWith("Uphold the ruling.", labels[2]);
                if (PaidOf(b) == 0) Assert.DoesNotContain("paid", labels[2]);
            }
    }
    private static int PaidOf(OfficeBusiness b) => LadderSystem.PaidBack(b);

    [Fact]
    public void The_card_says_what_each_head_and_the_praetor_think_of_you_and_what_is_lost_by_leaving_it()
    {
        var (w, tc, me, house) = Start();
        var b = Appeal(w, me, house, "ac_card", LadderSystem.Friend);
        w.OfficeWork.RemoveAll(x => x.HolderId == me.Id); w.OfficeWork.Add(b);
        var q = tc.QuestionOf(Questions.Bench + ":" + b.Id)!.Question!;
        var (ah, bh, pr) = (Economy.HeadOf(w, w.House(b.HouseA)!)!, Economy.HeadOf(w, w.House(b.HouseB)!)!, w.Char(b.SubjectId)!);
        Assert.Contains($"{ah.Name} of {w.House(b.HouseA)!.Name}, who appeals, {Regard.Thinks(Opinion.Of(w, ah, me))} ({Regard.Signed(Opinion.Of(w, ah, me))})", q.Facts);
        Assert.Contains($"{bh.Name} of {w.House(b.HouseB)!.Name}, who won, ", q.Facts);
        Assert.Contains($"{pr.Name} of {w.House(pr.HouseId)!.Name}, the praetor, ", q.Facts);
        Assert.Contains($"the ruling stands as {pr.Name} gave it", q.Lapse);
        Assert.All(q.Answers, a => Assert.StartsWith("“", a.Label));
    }

    [Fact]
    public void Sent_back_the_praetor_may_turn_it_and_then_it_is_paid_back()
    {
        var (w, tc, me, house) = Start();
        var probe = Appeal(w, me, house, "probe", LadderSystem.Friend);
        Assert.InRange(LadderSystem.RemandChance(w, probe), 1, 90);
        // an appeal the praetor turns, and one the praetor lets stand, found by their ids
        string turnsId = Enumerable.Range(0, 500).Select(i => "ac_turns_" + i).First(id => { probe.Id = id; return LadderSystem.Remanded(w, probe); });
        string standsId = Enumerable.Range(0, 500).Select(i => "ac_stands_" + i).First(id => { probe.Id = id; return !LadderSystem.Remanded(w, probe); });
        foreach (var (id, turns) in new[] { (turnsId, true), (standsId, false) })
        {
            var b = Appeal(w, me, house, id, LadderSystem.Friend);
            var (a, bh) = (w.House(b.HouseA)!, w.House(b.HouseB)!); bh.Treasury.Credits = 50;
            int aWas = a.Treasury.Credits, bWas = bh.Treasury.Credits;
            w.OfficeWork.RemoveAll(x => x.HolderId == me.Id); w.OfficeWork.Add(b);
            Assert.True(tc.Executor.TryExecute(new DutyCommand(me.Id, LadderSystem.Appeal, LadderSystem.SendBack, Content.Offices, Content.Policies), new CommandContext(w, TestContent.Rng())));
            var pr = w.Char(b.SubjectId)!;
            if (turns)
            {
                Assert.Equal(aWas + 9, a.Treasury.Credits); Assert.Equal(bWas - 9, bh.Treasury.Credits);
                Assert.Contains(w.History, e => e.Text.Contains($"and {pr.Name} turned it") && e.Text.Contains("paid"));
            }
            else
            {
                Assert.Equal(aWas, a.Treasury.Credits); Assert.Equal(bWas, bh.Treasury.Credits);
                Assert.Contains(w.History, e => e.Text.Contains($"{pr.Name} looked, and let it stand."));
            }
        }
        // a praetor who is dead cannot look again: the choice says so, and the label does not name them
        var gone = Appeal(w, me, house, "ac_gone", LadderSystem.Friend); w.Char(gone.SubjectId)!.Alive = false;
        Assert.Equal(0, LadderSystem.RemandChance(w, gone));
        Assert.Contains("is dead, and nobody else will turn it", LadderSystem.DutyChoiceSays(w, Content.Policies, gone, LadderSystem.SendBack));
        Assert.Equal("“Let the praetors' court look at it again.” Send it back.", LadderSystem.AppealLabel(w, gone, LadderSystem.SendBack));
    }

    [Fact]
    public void Upholding_it_is_written_in_the_chronicle()
    {
        var (w, tc, me, house) = Start();
        var b = Appeal(w, me, house, "ac_uphold", LadderSystem.Gift);
        w.OfficeWork.RemoveAll(x => x.HolderId == me.Id); w.OfficeWork.Add(b);
        Assert.True(tc.Executor.TryExecute(new DutyCommand(me.Id, LadderSystem.Appeal, LadderSystem.Uphold, Content.Offices, Content.Policies), new CommandContext(w, TestContent.Rng())));
        Assert.Contains(w.History, e => e.Text.Contains($"upheld {w.Char(b.SubjectId)!.Name}'s ruling for {w.House(b.HouseB)!.Name}"));
    }

    [Fact]
    public void Appeals_before_you_are_told_in_every_telling_before_one_comes_again()
    {
        var (w, _, _, _) = Start();
        var told = Enumerable.Range(0, LadderSystem.AppealTellings).Select(i => { w.Turn++; return LadderSystem.DrawAppealTelling(w, "ac_draw_" + i); }).ToList();
        Assert.Equal(LadderSystem.AppealTellings, told.Distinct().Count());
    }

    // ---------------- the praetor's own suit, told the same way ----------------

    private static OfficeBusiness Suit(World w, Character me, House house, string id, string matter, int weight)
    {
        var others = Others(w, house);
        return new OfficeBusiness { Id = id, Kind = LadderSystem.Case, RungId = LadderSystem.Praetor, HolderId = me.Id, Turn = w.Turn, HouseA = others[0].Id, HouseB = others[1].Id, RightId = others[1].Id,
            PlaintiffId = others[0].Id, Matter = matter, Weight = weight, Stake = 10,
            Record = matter == "debt" ? $"{others[0].Name} lent 3,000 credits to {others[1].Name} in year 4, and is owed 2,100 credits still" : "" };
    }

    [Fact]
    public void A_suit_before_your_court_sets_the_room_with_each_sides_case_and_who_has_leaned_on_you()
    {
        var (w, _, me, house) = Start();
        var openings = new HashSet<string>();
        string[] matters = { "boundary", "debt", "contract", "inheritance", "salvage", LadderSystem.Prize, LadderSystem.Charter, LadderSystem.Violence, LadderSystem.AppealMatter };
        for (int i = 0; i < 60; i++)
        {
            var b = Suit(w, me, house, "ac_suit_" + i, matters[i % matters.Length], 1 + i % 3);
            var (pn, dn) = (w.House(b.HouseA)!.Name, w.House(b.HouseB)!.Name);
            string says = LadderSystem.Says(w, Content.Offices, b);
            Assert.InRange(Words(says), 60, 150);
            Assert.True(says.IndexOf(pn, StringComparison.Ordinal) is >= 0 and var at && at < says.IndexOf(dn, StringComparison.Ordinal), says);   // the plaintiff first
            Assert.Contains(Money.Credits(10) + " turn on it", says); Assert.Contains("Your clerk has marked the statute", says);
            Assert.Contains("was told to wait in the hall", says);   // the gift that waits on the choice to take it
            Assert.Equal(2, Regex.Matches(says, "“").Count);   // each side's case, in its own words
            Assert.DoesNotContain("—", says); Assert.DoesNotContain(",,", says); Assert.DoesNotContain("  ", says);
            openings.Add(string.Join(' ', says.Split(' ').Take(3)));
            foreach (var ch in LadderSystem.ChoicesFor(LadderSystem.Case))
            {
                string label = LadderSystem.CaseLabel(w, b, ch);
                Assert.StartsWith("“", label); Assert.InRange(Words(label), 4, LadderSystem.LabelWords);
            }
            Assert.Contains("who brings it", LadderSystem.CaseFacts(w, b, me)); Assert.Contains("who answers it", LadderSystem.CaseFacts(w, b, me));
        }
        Assert.True(openings.Count >= LadderSystem.CaseTellings - 1, string.Join(" | ", openings));
    }
}
