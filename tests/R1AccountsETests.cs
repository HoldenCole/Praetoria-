using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>Round 1 of the persona loop, brief E (accounts and the ledger): every sum closes. The year's book of the treasury and of the
/// head's purse adds up to the credit every year (open + your own acts + as foretold + every line of the turn besides = close), the close
/// is what the account held as the next year opened, and nothing moves outside every part of the turn without a name; court awards and
/// inheritances are named lines in the year they move; a venture of the head's own is the purse's and not the house's; and the figures one
/// thing is shown by on several screens are read from one source.</summary>
public class R1AccountsETests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private readonly ITestOutputHelper _out;
    public R1AccountsETests(ITestOutputHelper output) { _out = output; }
    private static (World w, TurnController tc) Start(string scenario, int seed)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        return (w, new TurnController(w, Content));
    }
    private static bool Do(World w, ICommand cmd) => new CommandExecutor().TryExecute(cmd, new CommandContext(w, TestContent.Rng()));
    private static void AnswerAll(TurnController tc, IEnumerable<BriefingItem> items) { foreach (var i in items) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id); }

    // ---------------- E-01, E-02, E-03: the soak: every year's book closes, for the treasury and for the purse ----------------

    [Theory]
    [InlineData("the_old_lion", 1)]
    [InlineData("the_new_man", 1)]
    [InlineData("the_fallen_house", 1)]
    [InlineData("the_circling_heir", 1)]
    [InlineData("the_risen_officer", 1)]
    [InlineData("the_imperial_court", 1)]
    public void Over_twenty_years_every_years_book_closes_to_the_credit(string scenario, int seed)
    {
        var (w, tc) = Start(scenario, seed); var reports = tc.BeginTurn();
        int treasuryYears = 0, purseYears = 0, named = 0;
        for (int y = 0; y < 20 && !w.IsDynastyDead; y++)
        {
            AnswerAll(tc, reports);
            tc.EndTurn(); if (w.IsDynastyDead) break;
            reports = tc.BeginTurn();
            if (YearInBrief.Closes(w) is { } check)
            {
                var acc = YearInBrief.Accounts(w, Resource.Credits)!; var lines = TurnStages.Besides(w, acc.Besides);
                Assert.Equal(acc.Besides, lines.Sum(l => l.By));   // the lines of the turn besides add up to it, to the single credit
                Assert.True(check.Closes, $"{scenario} year {w.Turn - 1}: {check.Says((w.Turn - 1).ToString(), w.Turn.ToString())}");
                Assert.Equal(acc.Close, w.House(w.Protagonist!.HouseId)!.Treasury.Total);   // and the close is what the top bar shows as the year opens
                treasuryYears++; named += lines.Count(l => TurnStages.Parts.All(p => !l.What.StartsWith(p.says, StringComparison.Ordinal)) && l.What != TurnStages.RestSays);
            }
            if (YearInBrief.PurseCloses(w) is { } purse)
            {
                var y2 = PurseBook.Accounts(w)!;
                Assert.Equal(y2.Besides, PurseBook.Besides(w, y2).Sum(l => l.By));
                Assert.True(purse.Closes, $"{scenario} year {w.Turn - 1}, the purse: {purse.Says((w.Turn - 1).ToString(), w.Turn.ToString())}");
                Assert.Equal(y2.Close, w.Protagonist!.Purse);
                purseYears++;
            }
        }
        _out.WriteLine($"{scenario}: {treasuryYears} years of the treasury and {purseYears} of the purse closed; {named} named lines");
        Assert.True(treasuryYears >= 10, $"only {treasuryYears} years were checked");
    }
}
