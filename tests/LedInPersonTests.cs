using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Commanders who go aboard, and captains who are called out between the lines (docs/MILITARY.md, "Blade to blade").</summary>
public class LedInPersonTests
{
    private static readonly ContentDatabase C = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static SkyFight Alongside(ulong seed, int boards, out SkyEvent grapple)
    {
        var s = SkyStage.By(C, C.Sky.Battles.First(b => b.Id == "salt_gate"), seed, 0); var f = s.Fleets.DrawFight(s.World, s.Battle, "side0"); int them = 1 - boards; var a = f.Ships.First(x => x.Side == boards && !x.Friend); var t = f.Of(f.Sides[them].Flag)!;
        f.Sides[boards].Parties = 2; for (int i = 0; i < 400 && a.Held == null; i++) { a.X = t.X + 8; a.Y = t.Y; a.Target = t.Id; a.Board = true; SkySystem.Tick(f); } Assert.Equal(t.Id, a.Held); grapple = f.Events.Last(e => e.What == "grapple"); return f;
    }
    private static DuelFight Fought(DuelFight d, bool win, bool kill)
    {
        for (int i = 0; i < 4000 && d.Winner < 0; i++) { if (win) { d.Foe.Blood = Math.Min(d.Foe.Blood, 5); d.Me.Blood = 90; } else { d.Me.Blood = 5; d.Foe.Blood = 90; } DuelSystem.Play(d, win ? DuelSystem.Best(d) : Blow.Cut); } if (d.Mercy) DuelSystem.Decide(d, kill); Assert.Equal(win, d.Winner == 0); return d;
    }

    [Fact]
    public void ACommanderWhoWinsOnTheirFlagship_HasTheShipAndTheCommander()
    {
        var f = Alongside(3, 0, out var e); var call = SkyDuel.Call(f, e); Assert.NotNull(call); var (s, t) = call!.Value; var d = SkyDuel.Draw(f, s, t); Assert.Equal("deck", d.Scene); Assert.Equal("flag", d.Cause); Assert.Equal(f.Sides[1].Captain, d.Foe.Name); Assert.NotEmpty(SkyFightProse.AtTheLock(f, s, t)); Assert.NotEmpty(SkyFightProse.OnTheDeck(f, d));
        SkyDuel.Settle(f, s.Id, Fought(d, true, false)); Assert.True(t.Taken); Assert.Equal("taken", f.Sides[1].Fate); Assert.Equal("", f.Sides[0].Fate); SkySystem.Finish(f); Assert.True(f.Over); Assert.Contains(SkyFightProse.Account(f), x => x.Contains("in person"));
    }

    [Fact]
    public void ACommanderWhoIsBeatenThere_IsStruckDown_AndTheBoardersAreThrownBack()
    {
        var f = Alongside(5, 0, out var e); var (s, t) = SkyDuel.Call(f, e)!.Value; SkyDuel.Settle(f, s.Id, Fought(SkyDuel.Draw(f, s, t), false, false)); Assert.False(t.Taken); Assert.Null(s.Held); Assert.Contains(f.Sides[0].Fate, new[] { "hit", "killed" }); Assert.Null(SkyDuel.Call(f, e));
    }

    [Fact]
    public void AFlagshipThatIsBoarded_IsHeldByWhoeverHoldsThePassage()
    {
        var f = Alongside(7, 1, out var e); var call = SkyDuel.Call(f, e); Assert.NotNull(call); var (s, t) = call!.Value; Assert.Equal(0, t.Side); var d = SkyDuel.Draw(f, s, t); Assert.Equal("ship", d.Cause); SkyDuel.Settle(f, s.Id, Fought(d, true, true)); Assert.False(t.Taken); Assert.Null(t.Held); Assert.Equal("", f.Sides[0].Fate);
    }

    [Fact]
    public void ACaptainCalledOut_ComesOrIsSeenNotTo_AndTheOneWhoFallsTakesTheWillWithThem()
    {
        var cat = C.Ground; bool came = false, shy = false; foreach (var def in cat.Battles) for (int side = 0; side < 2; side++) foreach (bool win in new[] { true, false })
        {
            var b = cat.Start(def, side, 77); Assert.NotNull(GroundDuel.Refusal(b)); GroundSystem.Run(b, 26); if (b.Sides[0].Fallen || b.Sides[1].Fallen) continue; Assert.Null(GroundDuel.Refusal(b)); double theirs = b.Sides[1 - side].Will, ours = b.Sides[side].Will; var d = GroundDuel.Call(b); Assert.NotNull(GroundDuel.Refusal(b));
            if (d == null) { shy = true; Assert.True(b.Sides[1 - side].Will < theirs); Assert.Equal("shy", b.Events[^1].What); Assert.NotEmpty(GroundProse.Line(b, b.Events[^1], def.Places)); continue; }
            came = true; Assert.Equal("gate", d.Scene); Assert.False(string.IsNullOrEmpty(d.Ground)); Assert.Equal(b.Kind, d.Ground); Assert.NotEmpty(GroundProse.BetweenTheLines(b)); GroundDuel.Settle(b, Fought(d, win, false)); Assert.True(b.Sides[win ? 1 - side : side].Fallen); Assert.False(b.Sides[win ? side : 1 - side].Fallen); Assert.True(win ? b.Sides[1 - side].Will < theirs - 10 : b.Sides[side].Will < ours - 10);
        }
        Assert.True(came); Assert.True(shy);
    }
}
