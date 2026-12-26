using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What is told of a battle fought ship by ship (docs/MILITARY.md, "The fleet in hand"): a line as a thing happens, from the side the player commands, and the account that is kept, in the third person, for the record and the Chronicle.</summary>
public static class SkyFightProse
{
    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h ^ (h >> 29); }
    /// <summary>One of several ways to say a thing, walked in turn through a battle so that no two of the same kind are said alike until all have been.</summary>
    private static string One(SkyFight b, SkyEvent e, params string[] ways) { int n = b.Events.TakeWhile(x => !ReferenceEquals(x, e)).Count(x => x.What == e.What); return ways[(int)((Hash(b.Id + e.What) + (ulong)n) % (ulong)ways.Length)]; }
    public static string The(SkyShip? s) => s == null ? "a ship" : s.Friend ? $"a ship of {s.Name}" : s.Name.Length > 0 ? "the " + s.Name : s.Class.Length > 0 ? "a " + s.Class : "a ship";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>One line for an event as it happens, or "" for one that is seen and need not be told.</summary>
    public static string Line(SkyFight b, SkyEvent e)
    {
        bool mine = e.Side == b.Player; var s = b.Of(e.Ship); var o = b.Of(e.By); string who = Cap(The(s)), by = The(o); bool by2 = o != null && o.Side != e.Side; var side = b.Sides[Math.Max(0, e.Side)];
        return e.What switch
        {
            "sunk" when s is { Friend: false } => (by2 ? One(b, e, $"{who} is gone. {Cap(by)} was the last to hit her.", $"{who} broke in two under the guns of {by}.", $"{Cap(by)} has finished {The(s)}.", $"{who} blew up, with {by} still firing into her.", $"{who} stopped answering. {Cap(by)} has turned to look for another.")
                : One(b, e, $"{who} burned out, and is gone.", $"The fires reached the magazines of {The(s)}.")),
            "taken" => mine ? $"They have {The(s)}. Her colours are down." : One(b, e, $"{Cap(by)} has taken {The(s)}. Her crew are coming out with their hands up.", $"{who} is yours, by way of {by}.", $"The boarders have the bridge of {The(s)}."),
            "repelled" => mine ? $"The boarders of {The(s)} were thrown back." : $"The crew of {The(o)} threw the boarders out, and cut loose.",
            "grapple" => mine ? $"{who} is alongside {The(o)}. The boarders are going over." : $"{who} has grappled {The(o)}. They are on her decks.",
            "rake" => mine ? One(b, e, $"{who} is being raked from astern.", $"Somebody is behind {The(s)}. She cannot turn in time.") : by2 && o!.Side == b.Player ? One(b, e, $"{Cap(by)} is behind {The(s)}, and pouring it in.", $"{Cap(by)} has got across the stern of {The(s)}.") : "",
            "fire" => mine ? One(b, e, $"{who} is on fire.", $"There is fire on the gun decks of {The(s)}.", $"{who} is burning, and still shooting.") : One(b, e, $"{who} has taken fire.", $"{who} is alight from end to end.", $"Something is burning in {The(s)}."),
            "flag" => side.Fate switch { "killed" => $"{side.Captain} was killed aboard {The(s)}.", "taken" => $"{side.Captain} was taken with {The(s)}.", _ => $"{side.Captain} was hit aboard {The(s)}, and carried below." },
            "gone" => s is { Friend: true } ? $"{who} has drawn out of it." : mine ? $"{who} is clear, and on her way home." : $"{who} has left the battle.",
            "off" => mine ? "You have broken off. Every ship is making for home." : $"{side.Name} is breaking off.",
            "spread" => mine ? $"{who} has let go a spread at {The(o)}." : $"Torpedoes in the water: {The(s)} has let go a spread at {The(o)}. Turn towards them, or away.",
            _ => ""
        };
    }

    /// <summary>The account that is kept of it: what each side did, in order, without a word of who is reading.</summary>
    public static List<string> Account(SkyFight b)
    {
        var L = new List<string>(); string A = b.Sides[0].Name, D = b.Sides[1].Name; string When(double t) => t < 60 ? "In the first minute" : t < 150 ? "Early on" : t < 300 ? "Later" : "Near the end"; string last = ""; string Now(SkyEvent e) { string x = When(e.Time); if (x == last) return ""; last = x; return x + ", "; }
        string Say(SkyEvent e, string what) { string t = Now(e); return t.Length > 0 ? t + what + "." : Cap(what) + "."; } string Of(SkyShip? s) => s == null ? "a ship" : $"{The(s)}"; string House(int s) => Counted.Mid(b.Sides[s].Name);
        int said = 0; foreach (var e in b.Events)
        {
            if (said >= 12 && e.What is not ("flag" or "off" or "taken")) continue; var s = b.Of(e.Ship); var o = b.Of(e.By); if (s is { Friend: true }) continue; string x = e.What switch
            {
                "sunk" => Say(e, o != null && o.Side != e.Side ? One(b, e, $"{Of(o)} sank {Of(s)} of {House(e.Side)}", $"{Of(s)} of {House(e.Side)} went down under the guns of {Of(o)}", $"{House(e.Side)} lost {Of(s)} to {Of(o)}") : $"{Of(s)} of {House(e.Side)} burned out and was lost"),
                "taken" => Say(e, $"{Of(o)} carried {Of(s)} of {House(e.Side)} by boarding"), "repelled" => Say(e, $"boarders from {Of(s)} were thrown back by the crew of {Of(o)}"),
                "flag" => Say(e, $"{b.Sides[e.Side].Captain} was {(b.Sides[e.Side].Fate switch { "killed" => "killed", "taken" => "taken", _ => "struck down" })} aboard {Of(s)}"), "off" => Say(e, $"{House(e.Side)} broke off, and made for home"), "gone" => said < 7 ? Say(e, $"{Of(s)} was sent home, badly hurt") : "", _ => ""
            };
            if (x.Length > 0) { L.Add(x); said++; }
        }
        if (L.Count == 0) L.Add($"{A} and {Counted.Mid(D)} stood off from one another and fired for {(int)Math.Max(1, b.Time / 60)} minutes, and not a ship was lost.");
        L.Add(b.Ended switch { "none" => $"There was nothing left of the line of {House(1 - b.Winner)}.", "time" => $"Neither side would give way, and at the end of it {House(b.Winner)} had the better of the field.", "off" => $"{Cap(House(b.Winner))} let them go, and kept the field.", _ => $"The line of {House(1 - b.Winner)} gave way, and {House(b.Winner)} held the field." }); return L;
    }

    /// <summary>What the ground does, in a line, for the one about to fight on it.</summary>
    public static string Ground(string ground) => ground switch { "giant" => "The haze of the giant is thick here. Nobody can shoot two thirds as far as they would like, so ships must close.", "belt" => "There are rocks. They stop fire, and a big ship goes round them slowly.", _ => "" };

    public static string Ending(SkyFight b)
    {
        bool won = b.Winner == b.Player; string them = b.Sides[1 - b.Player].Name;
        return b.Ended switch { "none" => won ? "There is nothing left of them to fight." : "There is nothing left to fight with.", "off" => won ? $"{them} broke off, and left you the field." : "You broke off, and brought away what you could.", "time" => won ? "Neither side would give way, but they had the worst of it, and have drawn back." : "Neither side would give way, and the field stays theirs.", _ => won ? $"The line of {Counted.Mid(them)} has given way. They are running." : "Your captains would bear no more. The line has given way." };
    }
}
