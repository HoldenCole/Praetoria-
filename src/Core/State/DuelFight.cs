namespace Praetoria.Core.State;

/// <summary>What one of the two may do in a beat of a duel (docs/MILITARY.md, "Blade to blade").</summary>
public static class Blow
{
    public const string Cut = "cut", Thrust = "thrust", Feint = "feint", Guard = "guard", Back = "back", Close = "close";
    public static readonly string[] All = { Cut, Thrust, Feint, Guard, Back, Close };
}

/// <summary>The kinds of duel there are, each with its own place, its own end and its own stake.</summary>
public static class DuelKind
{
    public const string Training = "training", Honour = "honour", Battle = "battle", Dispute = "dispute", War = "war";
    public static string Name(string kind) => kind switch { Training => "Training", Honour => "A matter of honour", Battle => "On the field of battle", Dispute => "A dispute, settled by the blade", War => "A war hangs on it", _ => "" };
}

/// <summary>One of the two in a duel: who they are, and what they have left.</summary>
public sealed class Duellist
{
    public string Id = "", Name = "", Sex = "male", Colour = "#c9c9c9", Nature = "";
    public int Age = 30, Skill;
    /// <summary>Breath, and blood: a hundred of each to begin with. At no blood they are down.</summary>
    public double Breath = 100, Blood = 100;
    /// <summary>How far off balance they are, 0 to 2: a blow goes home far oftener on somebody who is.</summary>
    public int Open;
    /// <summary>Steps left behind them before the wall.</summary>
    public int Ground = 3;
    public int Arm, Leg, Body, Face;
    /// <summary>What they did in the beats before, the latest last.</summary>
    public List<string> Did = new();
    public int Hits, Turned;
    public bool Down => Blood <= 0;
    public string First => Name.Split(' ')[0];
}

/// <summary>What happened in one beat: what each did, who was touched, where and how badly (0 none), and who was thrown off balance.</summary>
public sealed record DuelBeat(int N, string A, string B, int HurtA, int HurtB, string WhereA, string WhereB, int OpenA, int OpenB, string Said);

/// <summary>A duel while it is fought: held by the window and never saved. Side 0 is the player's.</summary>
public sealed class DuelFight
{
    public string Id = "", Place = "", Cause = "";
    /// <summary>What sort of duel it is, for whoever draws it and tells it (docs/MILITARY.md, "Kinds of duel"): one of <see cref="DuelKind"/>.</summary>
    public string Kind = "";
    /// <summary>For a meeting between two armies, the kind of world it is on ("city", "farm", "forge", "ice"): the picture is of that ground.</summary>
    public string Ground = "";
    /// <summary>Where: "deck", "gate" or "yard"; and to what: "blood" (the first wound that counts), "yield" or "death".</summary>
    public string Scene = "yard", Terms = "yield";
    public Duellist[] Sides = { new(), new() };
    /// <summary>What the other is about to do, what else it might be, and how sure the reading is (1 when there is no doubt).</summary>
    public string Tell = Blow.Guard, Doubt = ""; public double Sure = 1;
    /// <summary>What they will do in truth: one of the two the player is shown.</summary>
    public string Will = Blow.Guard;
    public List<DuelBeat> Beats = new();
    /// <summary>-1 while it is fought; and how it ended: "blood", "yield", "down", "killed", "spared", "parted", "out" (driven over the line).</summary>
    public int Winner = -1; public string End = "";
    /// <summary>The loser is down or has yielded, and the winner has yet to say what becomes of them.</summary>
    public bool Mercy;
    /// <summary>One side has asked for quarter: -1 nobody.</summary>
    public int Asks = -1;
    public ulong Seed = 1;
    public bool Over => Winner >= 0 && !Mercy;
    public Duellist Me => Sides[0];
    public Duellist Foe => Sides[1];
}
