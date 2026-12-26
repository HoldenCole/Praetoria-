using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>Fleet battles by themselves, long battles and what each ship is for (docs/MILITARY.md).</summary>
public class SkyBattleTests
{
    private static readonly ContentDatabase C = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private readonly ITestOutputHelper _out; public SkyBattleTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void EachBattle_IsAFight_AndTheStaffIsRightAboutIt()
    {
        foreach (var d in C.Sky.Battles)
        {
            int won = 0, said = 0; const int N = 160;
            for (ulong k = 1; k <= N; k++) { var s = SkyStage.By(C, d, k * 7919, -1); said = s.Chance(0); Assert.Equal(d.Sides[0].Hulls, s.Battle.Attacker.Hulls); s.Leave(); Assert.True(s.Done); if (s.Result().Winner == 0) won++; }
            int got = 100 * won / N; _out.WriteLine($"{d.Id}: {s0(d)} the staff says {said}, the admirals fight it to {got}, {JoinedBattle.LengthFor(d.Sides[0].Hulls, d.Sides[1].Hulls)} rounds");
            Assert.InRange(got, 22, 78); Assert.InRange(got - said, -22, 22);
        }
        static string s0(SkyBattleDef d) => $"{d.Sides[0].Hulls} on {d.Sides[1].Hulls},";
    }

    [Fact]
    public void ABattle_IsAsLongAsItsLines()
    {
        Assert.Equal(3, JoinedBattle.LengthFor(20, 5)); Assert.Equal(4, JoinedBattle.LengthFor(9, 6)); Assert.Equal(5, JoinedBattle.LengthFor(10, 14));
        var fs = new FleetSystem(FleetRules.Default); var b = fs.Sample(12, 1, 12, 1, "line", "press", 4); Assert.Contains(BattleTactics.Dress, fs.Hand(null, b.Attacker)); Assert.DoesNotContain(BattleTactics.Dress, fs.Hand(null, fs.Sample(5, 1, 5, 1, "line", "press", 4).Attacker));
        fs.SampleRound(b, BattleTactics.Line); Assert.DoesNotContain(BattleTactics.Line, fs.Hand(null, b.Attacker));
        fs.SampleRound(b, BattleTactics.Press); Assert.DoesNotContain(BattleTactics.Line, fs.Hand(null, b.Attacker));
        fs.SampleRound(b, BattleTactics.Press); Assert.Contains(BattleTactics.Line, fs.Hand(null, b.Attacker));   // two rounds after it was played
    }

    [Fact]
    public void DressingTheLine_MendsIt()
    {
        var fs = new FleetSystem(FleetRules.Default); var b = fs.Sample(12, 1, 12, 1, "line", "line", 9); b.Attacker.Shaken.Add(0); b.Attacker.GunsHit = true; b.Attacker.Spent.Add(BattleTactics.Line);
        fs.SampleRound(b, BattleTactics.Dress); Assert.Empty(b.Attacker.Shaken); Assert.False(b.Attacker.GunsHit); Assert.DoesNotContain(BattleTactics.Line, b.Attacker.Spent); Assert.Contains(BattleTactics.Dress, b.Attacker.Spent);
        Assert.Equal(1, BattleTactics.Edge(BattleTactics.Press, BattleTactics.Dress)); Assert.Equal(-1, BattleTactics.Edge(BattleTactics.Dress, BattleTactics.Boarding)); Assert.Equal(0, BattleTactics.Edge(BattleTactics.Dress, BattleTactics.Torpedoes));
    }

    [Fact]
    public void EachShip_HasWhatItIsFor()
    {
        BattleSide Of(params string[] cls) => new() { Hulls = cls.Length, Left = cls.Length, Worth = cls.Select(_ => 1.0).ToList(), Classes = cls.ToList() };
        Assert.True(ShipRoles.Of(Of("corvette"), BattleTactics.Skirmish) > 1.2); Assert.True(ShipRoles.Of(Of("battleship"), BattleTactics.Skirmish) < 0.8); Assert.True(ShipRoles.Of(Of("carrier"), BattleTactics.Torpedoes) > 1.3); Assert.Equal(1, ShipRoles.Of(Of(""), BattleTactics.Press));
        Assert.Equal(1, ShipRoles.Screen(Of("cruiser", "carrier"))); Assert.Equal(0.6, ShipRoles.Screen(Of("cruiser", "corvette")), 3);
        foreach (var c in C.ShipClasses.Defs) { Assert.True(ShipRoles.Says(c.Id).Length > 20, c.Id); Assert.Contains(ShipRoles.Order(c.Id), Lanes.Orders); }
    }

    [Fact]
    public void TwoShipsAgainstMany_StillHaveWings()
    {
        var b = new JoinedBattle { HandOf = "a", Attacker = new() { HouseId = "a", Hulls = 9, Left = 9 }, Defender = new() { HouseId = "d", Hulls = 2, Left = 2 } }; Assert.True(FleetSystem.InWings(b)); b.Defender.Hulls = 1; Assert.False(FleetSystem.InWings(b));
    }
}
