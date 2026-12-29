using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>How a line is drawn up, what it fires at and the ground it fights on (docs/MILITARY.md, "The reserve, the target and the ground"; the
/// price trend, 2026-12-23: "I won nearly all by numbers"). All of it is on top of the cards: a battle where nobody holds a reserve or picks a
/// target, on open ground, is fought as it always was.</summary>
public static class LineOut
{
    // ---- the reserve: a third of the line kept out of the opening, and sent in when its admiral chooses ----
    public const string Held = "held", Sent = "sent";
    /// <summary>A line this long can keep a third back. With it back the line strikes softer and is struck less; the round it goes in strikes harder.</summary>
    public const int ReserveFrom = 3;
    public const double HeldStrikes = 0.62, HeldTakes = 0.84, SentStrikes = 1.35;

    // ---- the target ----
    public const string Hulls = "", Flagship = "flagship", Guns = "guns";
    /// <summary>Fire kept for one ship, or for the gun decks, sinks less; a side whose guns were hit strikes softer the round after.</summary>
    public const double PickedStrikes = 0.8, GunsStrikes = 0.75, GunsHit = 0.72;
    /// <summary>Fire on the flagship: the chance that its commander falls is this much likelier, and it needs no hull lost.</summary>
    public const double FlagshipMult = 2.5, FlagshipBase = 0.16;

    // ---- the ground ----
    public const string Giant = "giant", Belt = "belt", Open = "";
    /// <summary>What the ground does to a card's strike, whoever plays it.</summary>
    public static double On(string ground, string tactic) => (ground, tactic) switch
    {
        (Giant, BattleTactics.Press) => 1.25, (Giant, BattleTactics.Torpedoes) => 0.7,
        (Belt, BattleTactics.Skirmish) => 1.35, (Belt, BattleTactics.Line) => 0.8,
        _ => 1.0,
    };
    public static string Favoured(string ground) => ground switch { Giant => BattleTactics.Press, Belt => BattleTactics.Skirmish, _ => "" };

    public static string GroundSays(string ground, string giantName = "") => ground switch
    {
        Giant => $"Close in to {(giantName.Length > 0 ? giantName : "a gas giant")}: nobody sees far in its haze. The press strikes a quarter harder, and torpedoes lose their way (three tenths softer).",
        Belt => "In among the rocks of the belt: skirmishers have cover at every turn and strike a third harder, and no line can keep its order (a fifth softer).",
        _ => "",
    };

    /// <summary>What multiplies a side's fire this round besides its card, the edge and the dice, and the words for it.</summary>
    internal static double Strikes(BattleSide s, string ground, string tactic, List<string> how)
    {
        double x = On(ground, tactic); if (x != 1) how.Add($"the ground ×{x:0.##}");
        if (tactic == BattleTactics.Withdraw) return x;
        if (s.Reserve == Held && s.SendNow) { x *= SentStrikes; how.Add($"the reserve goes in ×{SentStrikes}"); }
        else if (s.Reserve == Held) { x *= HeldStrikes; how.Add($"a third held back ×{HeldStrikes}"); }
        if (s.Aim == Flagship) { x *= PickedStrikes; how.Add($"fire kept for the flagship ×{PickedStrikes}"); }
        else if (s.Aim == Guns) { x *= GunsStrikes; how.Add($"fire kept for the gun decks ×{GunsStrikes}"); }
        if (s.GunsHit) { x *= GunsHit; how.Add($"gun decks hit the round before ×{GunsHit}"); }
        return x;
    }
    /// <summary>What a side with its reserve out of the fight takes of the other's fire.</summary>
    internal static double Takes(BattleSide s) => s.Reserve == Held && !s.SendNow ? HeldTakes : 1.0;
}

public sealed partial class FleetSystem
{
    /// <summary>The ground a battle is fought on: the haze of a gas giant, the rocks of a belt, or open space. The same choice the field's opening
    /// words are drawn by (<see cref="Presentation.BattleProse.Field"/>).</summary>
    public static string GroundOf(World w, string systemId, string seed)
    {
        string k = Presentation.BattleProse.FieldKey(w, systemId, seed); if (k == Presentation.BattleProse.NarrowsField) return LineOut.Belt;   // the dust and stones of the channel
        return k is LineOut.Giant or LineOut.Belt ? k : LineOut.Open;
    }

    /// <summary>Why the house may not keep a third of its line back in a joined battle, or null.</summary>
    public string? ReserveRefusal(World w, JoinedBattle b, string houseId)
    {
        if (!w.Joined.Contains(b)) return "the battle has been fought";
        if (b.HandOf != houseId) return "it is not your battle to fight";
        if (b.Rounds.Count > 0) return "the line was drawn up before the first shot";
        return b.Side(houseId).Hulls < LineOut.ReserveFrom ? $"a line of {Counted.Hulls(b.Side(houseId).Hulls)} is too short to keep any back" : null;
    }
    /// <summary>The line drawn up with a third back, or with all of it forward.</summary>
    public void DrawUp(World w, JoinedBattle b, string houseId, bool hold) { if (ReserveRefusal(w, b, houseId) == null) b.Side(houseId).Reserve = hold ? LineOut.Held : ""; }

    /// <summary>Why the house's guns may not be laid on <paramref name="aim"/>, or null.</summary>
    public static string? AimRefusal(World? w, BattleSide them, string aim) => aim switch
    {
        LineOut.Hulls or LineOut.Guns => null,
        LineOut.Flagship when them.CommanderId.Length == 0 => "nobody commands their line: there is no flagship in it",
        LineOut.Flagship when them.FallenId.Length > 0 => "their commander has fallen already",
        LineOut.Flagship when them.Style == "flag" => "their commander fights from well behind the line, out of reach",
        LineOut.Flagship => null,
        _ => "there is no such target",
    };

    /// <summary>The admirals' own way with a reserve: it goes in at the second round, or in the first if a line has none to spare.</summary>
    private static void AdmiralsSend(JoinedBattle b) { foreach (var s in new[] { b.Attacker, b.Defender }) s.SendNow = s.Reserve == LineOut.Held && b.Rounds.Count >= 1; }

    /// <summary>The other admiral of a battle the player fights by hand may keep a third back: one with tactics to know when to use it.</summary>
    private static void TheirReserve(JoinedBattle b)
    {
        if (b.HandOf.Length == 0 || b.Rounds.Count > 0) return;
        var them = b.Other(b.HandOf);
        them.Reserve = them.Hulls >= LineOut.ReserveFrom && !them.Unled && them.Tactics >= 4 && Hash(b.Id + "|reserve|" + them.CommanderId) % 2 == 0 ? LineOut.Held : "";
    }
}
