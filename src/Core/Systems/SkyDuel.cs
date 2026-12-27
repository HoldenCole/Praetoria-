using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The commander goes aboard (docs/MILITARY.md, "Blade to blade"): when a ship of the player's grapples an enemy, or the flagship is grappled, whoever commands may lead the fight on the decks
/// themselves. They meet whoever leads the other side's people there, one against one, and the ship goes to the winner. The fight is <see cref="DuelSystem"/>'s, the ships are <see cref="SkySystem"/>'s.</summary>
public static class SkyDuel
{
    /// <summary>With less blood in them than this, a commander has led all the boardings they are going to today.</summary>
    public const double Spent = 40;

    /// <summary>Whether the player's commander could take a hand in what has just happened: which ship boards, and which is boarded.</summary>
    public static (SkyShip Boarder, SkyShip Held)? Call(SkyFight b, SkyEvent e)
    {
        if (e.What != "grapple" || b.Player < 0 || b.Over || b.Of(e.Ship) is not { Fights: true } s || b.Of(e.By) is not { Fights: true } t || s.Held != t.Id) return null; var me = b.Sides[b.Player];
        if (me.Captain.Length == 0 || me.Fate.Length > 0 || me.Blood < Spent) return null; return s.Side == b.Player ? s.Friend ? null : (s, t) : me.Flag == t.Id ? (s, t) : null;
    }

    /// <summary>The two of them. Aboard a flagship it is the other commander who is waiting; aboard any other ship, her captain.</summary>
    public static DuelFight Draw(SkyFight b, SkyShip s, SkyShip t, string myId = "", string theirId = "")
    {
        bool mine = s.Side == b.Player; var me = b.Sides[b.Player]; var they = b.Sides[1 - b.Player]; var ship = mine ? t : s; bool chief = they.Flag == ship.Id && they.Captain.Length > 0 && they.Fate.Length == 0 && mine; ulong h = DuelSystem.SeedOf(b.Id + ship.Id) / 7; string at = Presentation.SkyFightProse.The(ship);
        var a = new Duellist { Id = myId, Name = me.Captain, Sex = me.Sex == "female" ? "female" : "male", Age = me.Age, Colour = me.Colour, Skill = me.Hand, Blood = me.Blood, Breath = 60 + me.Blood * .4 };
        var f = chief ? new Duellist { Id = theirId, Name = they.Captain, Sex = they.Sex == "female" ? "female" : "male", Age = they.Age, Colour = they.Colour, Skill = they.Hand, Nature = they.Bold ? "hot" : "" }
            : new Duellist { Name = (mine ? "The captain of " : "The boarders' leader, from ") + at, Sex = h % 2 == 0 ? "female" : "male", Age = 28 + (int)(h / 2 % 22), Colour = they.Colour, Skill = 5 + (int)(h / 3 % 5) + (ship.Class == "battleship" ? 1 : 0), Nature = h / 5 % 3 == 0 ? "hot" : h / 5 % 3 == 1 ? "cold" : "" };
        return DuelSystem.Draw($"{b.Id}:{s.Id}:{t.Id}:{(int)b.Time}", "deck", at, "yield", chief ? "flag" : "ship", a, f, DuelKind.Battle);
    }

    /// <summary>The ship goes to whoever won, and the commanders bear what they took.</summary>
    public static void Settle(SkyFight b, string boarder, DuelFight d)
    {
        if (!d.Over || b.Over || b.Of(boarder) is not { Held: not null } s || b.Of(s.Held) is not { } t) return; bool won = d.Winner == 0, mine = s.Side == b.Player; int me = b.Player; b.Sides[me].Blood = Math.Clamp(d.Me.Blood, 0, 100);
        if (won && d.Cause == "flag") SkySystem.Struck(b, 1 - me, d.End == "killed" ? "killed" : "taken", mine ? t : s); if (!won && (d.End == "killed" || d.Me.Blood < Spent)) SkySystem.Struck(b, me, d.End == "killed" ? "killed" : "hit", mine ? s : t);
        b.Events.Add(new(b.Time, "led", me, s.Id, t.Id, s.X, s.Y, won ? 1 : 0)); if (won == mine) SkySystem.Carry(b, s, t); else SkySystem.Throw(b, s, t);
    }
}
