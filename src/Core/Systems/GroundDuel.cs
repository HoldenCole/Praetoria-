using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>One captain calls the other out between the lines (docs/MILITARY.md, "Blade to blade"), once in a battle. They come if they are losing, or if they are that sort; one who will not come is seen not
/// to. The one who falls takes a good part of their army's will with them. The fight is <see cref="DuelSystem"/>'s, the field <see cref="GroundSystem"/>'s.</summary>
public static class GroundDuel
{
    public const double Sooner = 25, WillShy = 6, WillLost = 14;
    public static string? Refusal(GroundBattle b)
    {
        if (b.Player < 0 || b.Over) return "it is over"; var me = b.Sides[b.Player]; var they = b.Sides[1 - b.Player];
        return b.Called ? "you have called them out once already today" : me.Fallen ? "your captain is down" : they.Fallen ? "their captain is down" : b.Time < Sooner ? "nobody would hear you yet: let it begin" : null;
    }
    public static bool Comes(GroundBattle b) => b.Sides[1 - b.Player].Will < b.Sides[b.Player].Will - 4 || DuelSystem.SeedOf(b.Id + b.Seed + b.Sides[1 - b.Player].Captain) / 7 % 100 < 70;
    /// <summary>The call is made. The two of them, or null where the other will not come.</summary>
    public static DuelFight? Call(GroundBattle b, string myId = "", string theirId = "", string nature = "")
    {
        if (Refusal(b) != null) return null; int me = b.Player; b.Called = true; var a = b.Sides[me]; var f = b.Sides[1 - me]; if (!Comes(b)) { f.Will -= WillShy; b.Events.Add(new(b.Time, "shy", 1 - me, X: f.X, Y: f.Y)); return null; }
        Duellist As(GroundSide s, string id) => new() { Id = id, Name = s.Captain, Sex = s.Sex == "female" ? "female" : "male", Age = s.Age, Colour = s.Colour, Skill = s.Hand };
        var foe = As(f, theirId); foe.Nature = nature; var d = DuelSystem.Draw($"{b.Id}:{(int)b.Time}", "gate", "", "yield", "ground", As(a, myId), foe, DuelKind.Battle); d.Ground = b.Kind; return d;
    }
    public static void Settle(GroundBattle b, DuelFight d) { if (!d.Over || b.Over) return; int lost = d.Winner == 0 ? 1 - b.Player : b.Player; b.Sides[lost].Yielded = d.Winner == 0 && d.End != "killed"; GroundSystem.Met(b, lost, d.End == "killed" ? "killed" : lost == b.Player ? "hit" : "taken", WillLost); }
}
