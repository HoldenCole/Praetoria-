using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What a round on the ground is told as (docs/GROUND.md): a line for each thing that happened, from the side the player commands.</summary>
public static class GroundProse
{
    private static string Join(IReadOnlyList<string> xs) => xs.Count switch { 0 => "", 1 => xs[0], _ => string.Join(", ", xs.Take(xs.Count - 1)) + " and " + xs[^1] };
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Low(string s) => s.StartsWith("The ") ? "the " + s[4..] : s;
    public static string Names(GroundBattle b, IEnumerable<string> ids, int side) => Join(b.Companies.Where(c => c.Side == side && ids.Contains(c.Id)).Select(c => Low(c.Name)).ToList());

    private static string Fewer(GroundBattle b, GroundAct a) => a.Side == b.Player ? " Only two of your orders will reach the companies in a round now." : " Only two of their orders will reach a company in a round now.";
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
                string us = Cap(Names(b, a.Companies, me)); bool all = b.Companies.Where(c => c.Side == me && a.Companies.Contains(c.Id)).All(c => a.Left.TryGetValue(c.Id, out int n) && n == 0); bool one = b.Companies.Count(c => c.Side == me && a.Companies.Contains(c.Id)) == 1 && !us.EndsWith('s');
                return (mine ? a.Yes ? $"{us} took {at}." : $"{us} went for {at} and {(one ? "was" : "were")} thrown back." : a.Yes ? $"{us} lost {at}." : all ? $"{us} held {at} to the last of them." : $"{us} held {at}.") + " " + cost;
            case "lost": return a.Yes ? $"{Cap(Names(b, a.Companies, a.Side))} had nowhere to fall back to, and laid down their arms." : mine ? $"You have lost {Names(b, a.Companies, a.Side)}." : $"{Cap(Names(b, a.Companies, a.Side))} {(a.Companies.Count == 1 && !b.Companies.First(c => c.Id == a.Companies[0]).Name.EndsWith('s') ? "is" : "are")} no more.";
            case "idle": return !mine ? "" : a.Yes ? $"{Cap(Names(b, a.Companies, a.Side))} had the enemy among them, and could not fire." : $"{Cap(Names(b, a.Companies, a.Side))} found nobody at {at} to fire on.";
            case "taken": return $"{b.Sides[a.Side].Captain} stood alone at {at}, and was taken.{Fewer(b, a)}";
            case "away": return $"{b.Sides[a.Side].Captain} stood alone at {Low(posts[a.From])}, and got away to {at}.";
            case "captain": return a.Yes ? $"{b.Sides[a.Side].Captain} was killed at {at}.{Fewer(b, a)}" : $"{b.Sides[a.Side].Captain} was hit at {at}, and carried from the field.{Fewer(b, a)}";
            case "take": return round != null && round.Any(x => x.What == "fight" && x.Post == a.Post) ? "" : mine ? $"You hold {at} now. Nobody disputed it." : $"They hold {at} now. Nobody disputed it.";
            default: return "";
        }
    }

    /// <summary>What the round did to both sides' will, and why.</summary>
    public static string Will(GroundBattle b, GroundRound r, int[] before)
    {
        int me = b.Player, cold = GroundSystem.Of(b.Kind).Wears;
        string One(int s, string who, string whose)
        {
            int d = before[s] - r.Will[s], ground = r.WillForGround[s], men = d - ground - cold; if (r.Will[s] == 0) return $"{who} is gone"; if (d == 0) return $"{who} is unshaken";
            var why = new List<string>(); if (men > 0) why.Add($"{men} for those lost"); if (ground > 0) why.Add($"{ground} for the ground {whose}"); if (cold > 0) why.Add($"{cold} for the cold");
            return $"{who} fell by {d}" + (why.Count == 1 ? ", " + why[0][(why[0].IndexOf(' ') + 1)..] : ": " + Join(why));
        }
        return One(me, "Your will", "they hold") + ". " + One(1 - me, "Theirs", "you hold") + ".";
    }

    /// <summary>What a world does to a battle on it, in a line.</summary>
    public static string World(string kind) => kind switch
    {
        "forge" => "There are two ways in: by the mill, or over the cooling floor and round by the bridge. Works stand better here, and guns do less to them.",
        "farm" => "Three lanes climb from the field, and only the seed tower joins them. There is little cover, and guns do a quarter more.",
        "ice" => "No road joins the two near posts. The cold takes 4 will from both sides each round.",
        _ => "There are three ways off the field and a street from nearly every post to the next, so nothing here is safe for long."
    };

    /// <summary>What one of the captains says at a round's end, and which: the first time their will runs low, or of a post taken or lost. The two take turns,
    /// nothing is said twice, and one struck down says nothing.</summary>
    public static (int Side, string Says)? Voice(GroundBattle b, GroundRound r, IReadOnlyList<GroundVoice> voices, ISet<string> said)
    {
        int first = r.N % 2 == 1 ? b.Player : 1 - b.Player; if (b.Over) return null;
        foreach (int s in new[] { first, 1 - first }) if (!b.Sides[s].Fallen && b.Sides[s].Will < 40 && said.Add(voices[s].Low)) return (s, voices[s].Low);
        foreach (int s in new[] { first, 1 - first })
        {
            if (b.Sides[s].Fallen) continue; var fights = r.Acts.Where(a => a.What == "fight" && a.Yes).ToList();
            foreach (var x in fights.Any(a => a.Side == s) ? voices[s].Took : fights.Any(a => a.Side != s) ? voices[s].Lost : Array.Empty<string>()) if (said.Add(x)) return (s, x);
        }
        return null;
    }

    /// <summary>What became of a captain, and of the company of the player's that won the most.</summary>
    public static string After(GroundBattle b, int side, GroundVoice v) => b.Sides[side].Fate switch
    {
        "killed" => $"{b.Sides[side].Captain} did not live to see it.", "hit" => $"{b.Sides[side].Captain} was told of it on a stretcher.", "taken" => $"{b.Sides[side].Captain} was a prisoner by then, and heard it through a door.",
        _ => b.Winner == side ? v.Won : v.Fell
    };
    public static string Best(GroundBattle b)
    {
        var c = b.Companies.Where(c => c.Side == b.Player && c.Won >= 2).OrderByDescending(c => c.Won).ThenByDescending(c => c.Men).FirstOrDefault();
        return c == null ? "" : $"{c.Name} won {Counted.Word(c.Won)} fights{(c.Alive ? $", with {c.Men} of a hundred still standing" : ", and none of them came back")}.";
    }

    /// <summary>How it ended, and which round turned it: the one in which the two wills moved furthest toward the winner.</summary>
    public static string Ending(GroundBattle b, IReadOnlyList<string> posts)
    {
        bool won = b.Winner == b.Player; int w = b.Winner; string them = b.Sides[1 - b.Player].Name;
        string how = b.Ended switch
        {
            "will" when b.Sides[w].Will <= 1 => won ? "Both sides broke in the same hour, and yours held out a moment the longer." : "Both sides broke in the same hour, and theirs held out a moment the longer.",
            "will" => won ? $"{Cap(them)} had no heart left for it, and their captains asked for terms." : "Your companies had no heart left for it, and the officers came to say so.",
            "citadel" => won ? "Both posts before the citadel were yours, and it opened its gates." : "Both posts before the citadel were theirs, and it opened its gates.",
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
