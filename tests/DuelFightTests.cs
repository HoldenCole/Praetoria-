using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

public class DuelFightTests
{
    private readonly ITestOutputHelper _o; public DuelFightTests(ITestOutputHelper o) => _o = o;
    private static DuelFight New(int i, int mine, int theirs, string terms = "yield", string nature = "") => DuelSystem.Draw($"t{i}:{mine}:{theirs}:{terms}{nature}", "yard", "the yard", terms, "", new() { Name = "A B", Skill = mine }, new() { Name = "C D", Skill = theirs, Nature = nature });
    private static (double Won, double Beats, double Killed, double Blood) Many(int mine, int theirs, bool well, string terms = "yield", int n = 600)
    {
        int won = 0, beats = 0, killed = 0; double blood = 0; for (int i = 0; i < n; i++) { var d = New(i, mine, theirs, terms, i % 3 == 0 ? "hot" : i % 3 == 1 ? "cold" : ""); if (well) while (d.Winner < 0) DuelSystem.Play(d, DuelSystem.Best(d)); else DuelSystem.Finish(d); if (d.Mercy) DuelSystem.Decide(d, false); if (d.Winner == 0) won++; else if (d.End == "killed") killed++; beats += d.Beats.Count; blood += d.Me.Blood; }
        return (won * 100.0 / n, beats / (double)n, killed * 100.0 / Math.Max(1, n - won), blood / n);
    }

    [Fact]
    public void Mercy_IsMercy_HoweverHurtTheyAre()
    {
        var d = new DuelFight { Winner = 0, Mercy = true, End = "down" }; d.Foe.Blood = -60; DuelSystem.Decide(d, false); Assert.Equal("spared", d.End);
        d = new DuelFight { Winner = 0, Mercy = true, End = "yield" }; DuelSystem.Decide(d, true); Assert.Equal("killed", d.End);
    }

    [Fact] public void TheBetterHand_WinsOftener_AndSoDoesTheCarefulPlayer()
    {
        var even = Many(6, 6, false); var good = Many(11, 6, false); var poor = Many(2, 8, false); var well = Many(6, 6, true); var up = Many(3, 9, true); var first = Many(6, 6, true, "blood");
        foreach (var (n, r) in new[] { ("even, left alone", even), ("five better", good), ("six worse", poor), ("even, played well", well), ("six worse, played well", up), ("first blood, well", first) }) _o.WriteLine($"{n}: won {r.Won:0}, {r.Beats:0.0} beats, killed when beaten {r.Killed:0}, blood left {r.Blood:0}");
        Assert.InRange(even.Won, 38, 60); Assert.True(good.Won > even.Won + 15); Assert.True(poor.Won < even.Won - 15); Assert.InRange(well.Won, 65, 93); Assert.True(up.Won < well.Won - 10); Assert.InRange(well.Beats, 5, 16);
    }
    /// <summary>What the player is told is what happens: the readings come true as often as is said, and so do the chances.</summary>
    [Fact] public void TheReading_IsHonest()
    {
        double said = 0, was = 0, told = 0, hit = 0; int n = 0, doubted = 0; for (int i = 0; i < 900; i++) { var d = New(i, 6, 7); while (d.Winner < 0) { if (d.Doubt.Length > 0) { doubted++; said += d.Sure; if (d.Will == d.Tell) was++; } Assert.True(d.Will == d.Tell || d.Will == d.Doubt); string m = DuelSystem.Own(d); told += DuelSystem.Odds(d, m).Touch / 100.0; var b = DuelSystem.Play(d, m); n++; if (b.HurtB > 0) hit++; } }
        _o.WriteLine($"doubted {doubted} of {n}; said {said / doubted:0.00} was {was / doubted:0.00}; told {told / n:0.000} hit {hit / n:0.000}"); Assert.InRange(was / doubted, said / doubted - .03, said / doubted + .03); Assert.InRange(hit / n, told / n - .02, told / n + .02);
    }
    [Fact] public void AnyoneWhoLoses_CanAskForQuarter_AndTheWinnerSays()
    {
        var d = New(1, 5, 5); DuelSystem.Yield(d); Assert.True(d.Over); Assert.Equal(1, d.Winner); Assert.Equal("spared", d.End);
        for (int i = 0; i < 40; i++) { d = New(i, 14, 2); DuelSystem.Play(d, DuelSystem.Best(d)); while (d.Winner < 0) DuelSystem.Play(d, DuelSystem.Best(d)); if (d.Winner != 0) continue; Assert.True(d.Mercy); Assert.False(d.Over); DuelSystem.Decide(d, true); Assert.Equal("killed", d.End); Assert.True(d.Over); }
    }
    // nobody gives up a fight on a beat in which nothing touched them: it is a wound that asks for quarter
    [Fact] public void TheyAskForQuarter_OnlyWhenTheyHaveJustBeenHit()
    {
        int asked = 0;
        for (int i = 0; i < 300; i++) { var d = New(i, 12, 4); while (d.Winner < 0) DuelSystem.Play(d, DuelSystem.Best(d)); if (d.Winner == 0 && d.Asks == 1) { asked++; Assert.True(d.Beats[^1].HurtB > 0); } }
        Assert.True(asked > 40, asked.ToString());
    }
    [Fact] public void NoGroundBehind_IsNoStepBack() { var d = New(3, 6, 6); d.Me.Ground = 0; Assert.NotNull(DuelSystem.Cannot(d, 0, Blow.Back)); d.Me.Breath = 2; Assert.NotNull(DuelSystem.Cannot(d, 0, Blow.Cut)); Assert.Null(DuelSystem.Cannot(d, 0, Blow.Guard)); }
}
