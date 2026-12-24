using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>The reserve, the target and the ground (docs/MILITARY.md).</summary>
public class LineOutTests
{
    private readonly ITestOutputHelper _out; public LineOutTests(ITestOutputHelper o) => _out = o;
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static readonly FleetSystem Fs = new(Content.Fleets, Content.Holdings, Content.ShipClasses);

    private static double Wins(int n, Action<JoinedBattle> set, int att = 8, int def = 8)
    {
        int won = 0;
        for (int k = 0; k < n; k++)
        {
            var b = Fs.Sample(att, 1, def, 1, "press", "line", (ulong)(k * 7919 + 13)); set(b); Fs.FightOutAlone(b);
            if (FleetSystem.WinnerOf(b) == "a") won++;
        }
        return won / (double)n;
    }

    [Fact]
    public void AReserve_LeftToTheAdmiral_IsWorthLittle_EitherWay()
    {
        double all = Wins(3000, _ => { }), held = Wins(3000, b => b.Attacker.Reserve = LineOut.Held), both = Wins(3000, b => { b.Attacker.Reserve = LineOut.Held; b.Defender.Reserve = LineOut.Held; });
        _out.WriteLine($"all {all:0.000} held {held:0.000} both {both:0.000}");
        Assert.InRange(held - all, -0.06, 0.07); Assert.InRange(both - all, -0.05, 0.05);
    }

    [Fact]
    public void SentIn_OnARoundItWins_TheReserveTells()
    {
        // the same round, the press on skirmish, with the reserve and with a whole line
        double Hurt(bool held) { double t = 0; for (int k = 0; k < 400; k++) { var b = Fs.Sample(8, 1, 8, 1, "press", "skirmish", (ulong)k + 5); if (held) { b.Attacker.Reserve = LineOut.Held; b.Attacker.SendNow = true; } var r = Fs.SampleRound(b, "press"); t += r.DefenderStruck; } return t; }
        Assert.InRange(Hurt(true) / Hurt(false), 1.3, 1.4);
    }

    [Fact]
    public void TheGround_FavoursACard_ForBothSides()
    {
        Assert.Equal(1.25, LineOut.On(LineOut.Giant, "press")); Assert.Equal(1.35, LineOut.On(LineOut.Belt, "skirmish")); Assert.Equal(1.0, LineOut.On("", "press"));
        double open = Wins(3000, _ => { }), belt = Wins(3000, b => b.Ground = LineOut.Belt), giant = Wins(3000, b => b.Ground = LineOut.Giant);
        _out.WriteLine($"open {open:0.000} belt {belt:0.000} giant {giant:0.000}"); Assert.InRange(belt - open, -0.12, 0.12); Assert.InRange(giant - open, -0.12, 0.12);
        Assert.Contains("rocks", LineOut.GroundSays(LineOut.Belt)); Assert.Equal("", LineOut.GroundSays(LineOut.Open));
    }

    [Fact]
    public void GunDecksHit_AreSlowerTheRoundAfter_AndOnlyThen()
    {
        var b = Fs.Sample(9, 1, 9, 1, "press", "press", 77); b.Attacker.Aim = LineOut.Guns;
        var one = Fs.SampleRound(b, "press"); Assert.Equal(LineOut.Guns, one.AttackerAim); Assert.Contains("gun decks", one.AttackerHow); Assert.True(b.Defender.GunsHit); Assert.Equal("", b.Attacker.Aim);
        var two = Fs.SampleRound(b, "press"); Assert.Contains("hit the round before", two.DefenderHow); Assert.False(b.Defender.GunsHit);
    }

    /// <summary>A joined battle of the player's in a real game, by hand: drawn up, fought with orders, and said in words.</summary>
    [Fact]
    public void APlayersBattle_IsDrawnUp_AndFoughtWithOrders()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); var me = w.Protagonist!; var foe = w.Houses.Values.First(h => h.Id != me.HouseId && w.Fleets.Values.Any(f => f.OwnerId == h.Id));
        var mine = w.Fleets.Values.First(f => f.OwnerId == me.HouseId); var theirs = w.Fleets.Values.First(f => f.OwnerId == foe.Id);
        theirs.SystemId = mine.SystemId; theirs.DestinationId = ""; mine.Strength = 6; theirs.Strength = 6; w.Wars.Add(new War { HouseA = me.HouseId, HouseB = foe.Id });
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses) { HandBattles = true };
        var b = fs.Engage(w, mine.SystemId, me.HouseId, foe.Id, 99); b.HandOf = me.HouseId; w.Joined.Add(b);
        Assert.Equal(FleetSystem.GroundOf(w, mine.SystemId, b.Id), b.Ground);
        var ctx = new CommandContext(w, WorldBuilder.RngFor(w)); var ex = new CommandExecutor();
        Assert.True(ex.TryExecute(new DrawUpCommand(me.Id, b.Id, true, fs), ctx)); Assert.Equal(LineOut.Held, b.Side(me.HouseId).Reserve);
        fs.Muster(w, b); Assert.Equal(LineOut.Held, b.Side(me.HouseId).Reserve);
        Assert.True(ex.TryExecute(new PlayTacticCommand(me.Id, b.Id, "press", fs, LineOut.Guns), ctx));
        var r1 = b.Rounds[0]; bool att = b.Attacker.HouseId == me.HouseId; Assert.Contains("a third held back", att ? r1.AttackerHow : r1.DefenderHow); Assert.Contains("gun decks", BattleProse.OrdersSay(r1, att));
        Assert.NotNull(new DrawUpCommand(me.Id, b.Id, false, fs).Refusal(ctx));
        if (b.Over) return;
        Assert.True(ex.TryExecute(new PlayTacticCommand(me.Id, b.Id, "line", fs, "", true), ctx)); Assert.Equal(LineOut.Sent, b.Side(me.HouseId).Reserve); Assert.Contains("reserve", BattleProse.OrdersSay(b.Rounds[1], att));
        if (!b.Over) Assert.NotNull(new PlayTacticCommand(me.Id, b.Id, "press", fs, "", true).Refusal(ctx));
    }

    [Fact]
    public void TheirFlagship_FiredOn_FallsFarMoreOften()
    {
        int Falls(string aim)
        {
            int n = 0;
            for (int k = 0; k < 300; k++)
            {
                var w = _world ??= WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); var c = w.Characters.Values.First(x => x.Alive && x.HouseId != w.Protagonist!.HouseId);
                var b = Fs.Sample(6, 1, 6, 1, "press", "press", (ulong)k * 31 + 7); b.Attacker.HouseId = w.Protagonist!.HouseId; b.Defender.HouseId = c.HouseId; b.Defender.CommanderId = c.Id; b.HandOf = b.Attacker.HouseId; w.Joined.Clear(); w.Joined.Add(b); b.SystemId = "nowhere";
                b.Attacker.Aim = aim; Fs.SampleRound(b, "press", w); if (b.Defender.FallenId.Length > 0) n++;
            }
            return n;
        }
        int plain = Falls(""), aimed = Falls(LineOut.Flagship); _out.WriteLine($"plain {plain} aimed {aimed}"); Assert.True(aimed > plain * 2 + 15, $"{plain} {aimed}");
        Assert.NotNull(FleetSystem.AimRefusal(null, new BattleSide { CommanderId = "x", Style = "flag" }, LineOut.Flagship)); Assert.NotNull(FleetSystem.AimRefusal(null, new BattleSide(), LineOut.Flagship));
    }
    private World? _world;
}
