using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>What a round on the ground is told as (docs/GROUND.md): a line for each thing that happened, from the side the player commands.</summary>
public static class GroundProse
{
    private static string Join(IReadOnlyList<string> xs) => xs.Count switch { 0 => "", 1 => xs[0], _ => string.Join(", ", xs.Take(xs.Count - 1)) + " and " + xs[^1] };
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Low(string s) => s.StartsWith("The ") ? "the " + s[4..] : s;
    public static string Names(GroundBattle b, IEnumerable<string> ids, int side) => Join(b.Companies.Where(c => c.Side == side && ids.Contains(c.Id)).Select(c => Low(c.Name)).ToList());

    /// <summary>One line for an act, or "" for one that needs none (a march with nothing met is seen and not told).</summary>
    public static string Line(GroundBattle b, GroundAct a, IReadOnlyList<string> posts, IReadOnlyList<GroundAct>? round = null)
    {
        int me = b.Player; bool mine = a.Side == me; string at = a.Post >= 0 ? Low(posts[a.Post]) : ""; int ours = me == 0 ? a.CostA : a.CostD, theirs = me == 0 ? a.CostD : a.CostA;
        string cost = $"{(ours == 0 ? "None of yours fell" : $"You lost {ours} men")}, they lost {(theirs == 0 ? "nobody" : theirs.ToString())}.";
        switch (a.What)
        {
            case "sky": return a.CostA + a.CostD == 0 ? $"{(mine ? "Your" : "Their")} strike from the sky fell on {at}, and nobody was there." : mine ? $"Your ships struck {at} from the sky: {theirs} of theirs fell, and their works are gone." : $"Their ships struck {at} from the sky: {ours} of yours fell, and your works are gone.";
            case "strike": return $"{Cap(Names(b, a.Companies, a.Side))} fired on {at}: {(mine ? theirs : ours)} of {(mine ? "theirs" : "yours")} fell.";
            case "meet": return $"{Cap(Names(b, a.Companies, me))} met {Names(b, a.Companies, 1 - me)} on the road between {Low(posts[a.From])} and {at}, and {(mine ? "drove them back" : "were driven back")}. {cost}";
            case "fight":
                string us = Cap(Names(b, a.Companies, me)); bool one = b.Companies.Count(c => c.Side == me && a.Companies.Contains(c.Id)) == 1 && !us.EndsWith('s');
                return (mine ? a.Yes ? $"{us} took {at}." : $"{us} went for {at} and {(one ? "was" : "were")} thrown back." : a.Yes ? $"{us} lost {at}." : $"{us} held {at}.") + " " + cost;
            case "lost": return a.Yes ? $"{Cap(Names(b, a.Companies, a.Side))} had no road left to fall back by, and laid down their arms." : $"Nobody is left standing of {Names(b, a.Companies, a.Side)}.";
            case "captain": return a.Yes ? $"{b.Sides[a.Side].Captain} was killed at {at}." : $"{b.Sides[a.Side].Captain} was hit at {at}, and carried from the field.";
            case "take": return round != null && round.Any(x => x.What == "fight" && x.Post == a.Post) ? "" : mine ? $"You hold {at} now. Nobody disputed it." : $"They hold {at} now. Nobody disputed it.";
            default: return "";
        }
    }

    /// <summary>What the round did to both sides' will.</summary>
    public static string Will(GroundBattle b, GroundRound r, int[] before)
    {
        int me = b.Player; string One(int s, string who, string whose) { int d = before[s] - r.Will[s]; return d == 0 ? $"{who} is unshaken" : $"{who} fell by {d}" + (r.WillForGround[s] > 0 ? $", {r.WillForGround[s]} of it for the ground {whose}" : ""); }
        return One(me, "Your will", "they hold") + ". " + One(1 - me, "Theirs", "you hold") + ".";
    }

    /// <summary>How it ended, and which round turned it: the one in which the two wills moved furthest toward the winner.</summary>
    public static string Ending(GroundBattle b, IReadOnlyList<string> posts)
    {
        bool won = b.Winner == b.Player; int w = b.Winner; string them = b.Sides[1 - b.Player].Name;
        string how = b.Ended switch
        {
            "will" => won ? $"{Cap(them)} had no heart left for it, and their captains asked for terms." : "Your companies had no heart left for it, and the officers came to say so.",
            "none" => won ? "They have no company left on the field." : "You have no company left on the field.",
            _ => won ? "It grew dark with the field yours: their will had gone further than your own." : "It grew dark with the field theirs: your will had gone further than their own."
        };
        int[] will = { 100, 100 }; int best = 0, top = int.MinValue; string why = "";
        foreach (var r in b.Rounds)
        {
            int swing = (will[1 - w] - r.Will[1 - w]) - (will[w] - r.Will[w]); will = r.Will;
            if (swing <= top) continue;
            top = swing; best = r.N; var fight = r.Acts.Where(a => a.What == "fight" && (a.Yes ? a.Side == w : a.Side != w)).OrderByDescending(a => a.CostA + a.CostD).FirstOrDefault();
            why = fight == null ? r.WillForGround[1 - w] > 0 ? "for the ground alone" : "" : fight.Yes ? $"when {(won ? "you" : "they")} took {Low(posts[fight.Post])}" : $"when {(won ? "they" : "you")} broke on {Low(posts[fight.Post])}";
        }
        return how + (best > 0 && top > 0 ? $" It was {(won ? "won" : "lost")} in round {best}{(why.Length > 0 ? ", " + why : "")}." : "");
    }
}
