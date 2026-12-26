using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What is told of a battle on the ground (docs/GROUND.md): a line for a thing worth telling, from the side the player commands, and how it ended.</summary>
public static class GroundProse
{
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Low(string s) => s.StartsWith("The ") ? "the " + s[4..] : s;
    private static string Name(GroundBattle b, string id) => b.Of(id) is { } c ? Low(c.Name) : "";
    /// <summary>Where that was, as the people there would say it: "near the seed tower", or nothing if it was near nothing.</summary>
    public static string Where(IReadOnlyList<GroundPlace> places, double x, double y)
    {
        var p = places.OrderBy(p => new GroundPoint(p.X, p.Y).To(new(x, y))).FirstOrDefault(); return p == null || new GroundPoint(p.X, p.Y).To(new(x, y)) > 42 ? "" : " near " + p.Name;
    }

    /// <summary>One line for an event, or "" for one that is seen and need not be told.</summary>
    public static string Line(GroundBattle b, GroundEvent e, IReadOnlyList<GroundPlace> places)
    {
        bool mine = e.Side == b.Player; string who = Name(b, e.Company), at = Where(places, e.X, e.Y), by = e.By.Length > 0 && b.Of(e.By) is { } f && f.Side != e.Side ? Low(f.Name) : "", captain = b.Sides[e.Side].Captain;
        return e.What switch
        {
            "broke" => $"{Cap(who)} broke{at}{(by.Length > 0 ? " under the fire of " + by : "")}.{(mine ? " They may rally if they are let alone." : "")}",
            "lost" => $"{Cap(who)} broke{at}, and will not be back.",
            "rally" => mine ? $"{Cap(who)} rallied and wait for orders." : $"{Cap(who)} rallied{at}.",
            "flank" => mine ? $"{Cap(who)} are taken in the flank{at}." : by.Length > 0 ? $"{Cap(by)} have {who} in the flank{at}." : "",
            "shy" => $"{captain} was called out in front of both armies, and would not come.",
            "captain" => b.Sides[e.Side].Fate switch { "killed" => $"{captain} was killed{at}.", "taken" when b.Sides[e.Side].Yielded => $"{captain} gave up the blade to {b.Sides[1 - e.Side].Captain} in front of both armies, and is a prisoner.", "taken" => $"{captain} was caught alone{at}, and taken.", _ => $"{captain} was hit{at}, and carried from the field." },
            "sky" => e.Men < 1 ? $"{(mine ? "Your" : "Their")} ships struck{(at.Length > 0 ? at : " the open ground")}, and nobody was there." : $"{(mine ? "Your" : "Their")} ships struck{(at.Length > 0 ? at : " the open ground")}. {e.Men} men fell.",
            "gate" => b.Player == 0 ? "Your men are at the citadel's gate. Hold it fifteen seconds." : "They are at the citadel's gate. Get somebody to it.",
            "off" => b.Player == 0 ? "The gate is held against you again." : "The gate is safe again.",
            _ => ""
        };
    }

    /// <summary>What a world does to a battle on it, in a line.</summary>
    public static string World(string kind) => kind switch
    {
        "forge" => "Sheds and tanks hide what is behind them. Slag and plate stop more than they do elsewhere, and guns do a little less.",
        "farm" => "Open fields, with woods and hedges between them. Whoever crosses in the open will be seen, and guns do a fifth more.",
        "ice" => "Ridges of broken ice that nobody can climb, and little else to hide behind. The cold wears both sides alike.",
        _ => "Short streets and burnt houses. Nobody sees far, and a company can be on your flank before you hear it."
    };

    /// <summary>What one of the captains says to an event, and which: the first time their will runs low, or of a company broken. Nothing is said twice, and one struck down says nothing.</summary>
    public static (int Side, string Says)? Voice(GroundBattle b, GroundEvent e, IReadOnlyList<GroundVoice> voices, ISet<string> said)
    {
        if (b.Over || e.What is not ("broke" or "lost")) return null;
        foreach (int s in new[] { b.Player, 1 - b.Player }) if (!b.Sides[s].Fallen && b.Sides[s].Will < 40 && said.Add(voices[s].Low)) return (s, voices[s].Low);
        foreach (int s in new[] { 1 - e.Side, e.Side }) if (!b.Sides[s].Fallen) foreach (var x in s == e.Side ? voices[s].Lost : voices[s].Took) if (said.Add(x)) return (s, x);
        return null;
    }

    /// <summary>What became of a captain.</summary>
    public static string After(GroundBattle b, int side, GroundVoice v) => b.Sides[side].Fate switch
    {
        "killed" => $"{b.Sides[side].Captain} did not live to see it.", "hit" => $"{b.Sides[side].Captain} was told of it on a stretcher.", "taken" => (Systems.DuelSystem.SeedOf(b.Id + b.Seed + b.Sides[side].Captain) / 7 % 3) switch { 0 => $"{b.Sides[side].Captain} was a prisoner by then, and heard it through a door.", 1 => $"{b.Sides[side].Captain} was in a tent behind the other lines by then, and had to ask the sentry who had won.", _ => $"{b.Sides[side].Captain} was given a chair and a cup of something hot by the people who had taken {Pronoun.Him(b.Sides[side].Sex)}, and listened to the end of it from there." },
        _ => b.Winner == side ? v.Won : v.Fell
    };
    /// <summary>The company of the player's that did the most.</summary>
    public static string Best(GroundBattle b)
    {
        var c = b.Companies.Where(c => c.Side == b.Player && c.Won >= 1).OrderByDescending(c => c.Won).ThenByDescending(c => c.Men).FirstOrDefault(); if (c == null) return ""; int men = (int)Math.Round(c.Men);
        return $"{c.Name} broke {(c.Won == 1 ? "a company" : Counted.Word(c.Won) + " companies")} of theirs{(c.Lost || men < 1 ? ", and did not come back" : men >= (int)Math.Round(c.Began) ? ", and did not lose a man" : $", with {men} of its {(int)Math.Round(c.Began)} still standing")}.";
    }
    public static int Fell(GroundBattle b, int side) => (int)Math.Round(b.Companies.Where(c => c.Side == side).Sum(c => c.Began - c.Men));

    /// <summary>How it ended, and what turned it: the three quarters of a minute in which the most went wrong for the side that lost.</summary>
    public static string Ending(GroundBattle b, IReadOnlyList<GroundPlace> places)
    {
        bool won = b.Winner == b.Player; int l = 1 - b.Winner; string them = Low(b.Sides[1 - b.Player].Name);
        string how = b.Ended switch
        {
            "citadel" => won ? "Your men stood at the gate with nobody left to stop them, and it was opened." : "They stood at the gate with nobody left to stop them, and it was opened.",
            "dark" => won ? "It grew dark, and the citadel was still yours." : "It grew dark, and you had not reached the gate.",
            _ => won ? $"{Cap(them)} had no heart left for it, and their captains asked for terms." : "Your companies had no heart left for it, and the officers came to say so."
        };
        double Weight(GroundEvent e) => e.Side != l ? 0 : e.What switch { "lost" => 8, "captain" => 9, "broke" => 4, _ => 0 };
        var heavy = b.Events.Where(e => Weight(e) > 0).ToList(); if (heavy.Count == 0) return how;
        var start = heavy.OrderByDescending(e => heavy.Where(x => x.Time >= e.Time && x.Time < e.Time + 45).Sum(Weight)).ThenBy(e => e.Time).First(); var turn = heavy.Where(x => x.Time >= start.Time && x.Time < start.Time + 45).OrderByDescending(Weight).ThenBy(e => e.Time).First();
        string what = turn.What == "captain" ? $"{b.Sides[l].Captain} was {(b.Sides[l].Fate == "taken" ? "taken" : "struck down")}" : $"{Name(b, turn.Company)} broke"; return $"{how} It turned in the {Nth((int)(turn.Time / 60) + 1)} minute, when {what}{Where(places, turn.X, turn.Y)}.";
    }
    private static string Nth(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", 6 => "sixth", 7 => "seventh", _ => "eighth" };
    /// <summary>The two captains walk out (Systems.GroundDuel).</summary>
    public static string BetweenTheLines(GroundBattle b)
    {
        var f = b.Sides[1 - b.Player]; return (Systems.DuelSystem.SeedOf(b.Id + (int)b.Time) / 7 % 3) switch
        {
            0 => $"The firing slows, and then stops, a company at a time. {f.Captain} is walking out across the broken ground, not hurrying, and pulling on a glove.", 1 => $"Somebody on their side is waving a shirt on a pole. Behind it comes {f.Captain}, on foot, testing the edge of a blade on one thumb.",
            _ => $"For a while nothing happens, and your people begin to jeer. Then the smoke over their line thins, and {f.Captain} steps out of it."
        };
    }
}
