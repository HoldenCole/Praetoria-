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
            "left" => mine ? One(b, e, $"You went out of {The(s)} by the gun deck, with your coat on fire, and a boat had you.{(o != null ? $" Your flag is in {The(o)} now." : "")}", $"Four of your people carried you to the boats without asking. {who} went a minute after.{(o != null ? $" You have {The(o)}." : "")}", $"You were the last but two into the boat.{(o != null ? $" {Cap(The(o))} has hung a net over the side for you." : "")}")
                : $"{side.Captain} got off {The(s)} in a boat{(o != null ? $", and has gone aboard {The(o)}" : "")}.",
            "gone" => s is { Friend: true } ? $"{who} has drawn out of it." : mine ? $"{who} is clear, and on her way home." : $"{who} has left the battle.",
            "off" => mine ? "You have broken off. Every ship is making for home." : $"{side.Name} is breaking off.",
            "spread" => mine ? $"{who} has let go a spread at {The(o)}." : $"Torpedoes running: {The(s)} has let go a spread at {The(o)}. Turn towards them, or away.",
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
            if (said >= 12 && e.What is not ("flag" or "left" or "off" or "taken" or "led")) continue; var s = b.Of(e.Ship); var o = b.Of(e.By); if (s is { Friend: true }) continue; string x = e.What switch
            {
                "sunk" => Say(e, o != null && o.Side != e.Side ? One(b, e, $"{Of(o)} sank {Of(s)} of {House(e.Side)}", $"{Of(s)} of {House(e.Side)} went down under the guns of {Of(o)}", $"{House(e.Side)} lost {Of(s)} to {Of(o)}") : $"{Of(s)} of {House(e.Side)} burned out and was lost"),
                "taken" => Say(e, $"{Of(o)} carried {Of(s)} of {House(e.Side)} by boarding"), "repelled" => Say(e, $"boarders from {Of(s)} were thrown back by the crew of {Of(o)}"),
                "led" => Say(e, e.Count > 0 ? $"{b.Sides[e.Side].Captain} led the fight on the decks of {Of(o)} in person, blade in hand, and won it" : $"{b.Sides[e.Side].Captain} led the fight on the decks of {Of(o)} in person, and was beaten there"),
                "flag" => Say(e, $"{b.Sides[e.Side].Captain} was {(b.Sides[e.Side].Fate switch { "killed" => "killed", "taken" => "taken", _ => "struck down" })} aboard {Of(s)}"), "left" => Say(e, $"{b.Sides[e.Side].Captain} got off {Of(s)} in a boat before she went{(o != null ? $", and fought on from {Of(o)}" : "")}"), "off" => Say(e, $"{House(e.Side)} broke off, and made for home"), "gone" => said < 7 ? Say(e, $"{Of(s)} was sent home, badly hurt") : "", _ => ""
            };
            if (x.Length > 0) { L.Add(x); said++; }
        }
        if (L.Count == 0) L.Add($"{A} and {Counted.Mid(D)} stood off from one another and fired for {(int)Math.Max(1, b.Time / 60)} minutes, and not a ship was lost.");
        L.Add(b.Ended switch { "none" => $"There was nothing left of the line of {House(1 - b.Winner)}.", "time" => $"Neither side would give way, and at the end of it {House(b.Winner)} had the better of the field.", "off" => $"{Cap(House(b.Winner))} let them go, and kept the field.", _ => $"The line of {House(1 - b.Winner)} gave way, and {House(b.Winner)} held the field." }); return L;
    }

    /// <summary>The grapples are in, and the commander may go over with them: what it looks like, from the lock (Systems.SkyDuel).</summary>
    public static string AtTheLock(SkyFight b, SkyShip s, SkyShip t)
    {
        bool mine = s.Side == b.Player; var they = b.Sides[1 - b.Player]; bool chief = mine && they.Flag == t.Id && they.Captain.Length > 0 && they.Fate.Length == 0; ulong h = Systems.DuelSystem.SeedOf(b.Id + s.Id + t.Id) / 7 % 3;
        if (!mine) return h switch { 0 => $"The deck jumps, and then there is a sound like a great many people hammering on a door. {Cap(The(s))} has hold of you. Her people will come through the plates in about a minute.", 1 => $"“They're through at the second lock,” somebody says, much too calmly. The boarders from {The(s)} are inside, and the way to the bridge is one long passage.", _ => $"Every lamp aboard goes red. {Cap(The(s))} is alongside, and her boarding party is cutting. Your marines are already kneeling across the passage. They look round to see who is coming." };
        string who = chief ? $" {they.Captain} is aboard her, and will be waiting on the other side." : "";
        return (h switch { 0 => $"The boarding party is at the lock, helmets on, one hand each on the strap in front. Through the glass you can read the name on the side of {The(t)}. “Room for one more,” says the sergeant, and does not look round.", 1 => $"The two ships grind together, and hold. The cutters are lit. In about a minute there will be a hole in the side of {The(t)}, and somebody will have to be the first one through it.", _ => $"Your people are already stamping their boots on the deck, all together, the way they do. It goes through the hull and into {The(t)}, where they will be able to hear it." }) + who;
    }
    public static string OnTheDeck(SkyFight b, DuelFight d) => d.Cause == "flag" ? $"The smoke draws off down the passage. {d.Foe.Name} is standing at the end of it, with nobody in front, waiting for you to finish coming through the hole." : (Systems.DuelSystem.SeedOf(d.Id) / 7 % 3) switch
    {
        0 => "It is all noise and smoke, and then there is a space in it. Somebody in an officer's plate is standing in the space, and has seen you.", 1 => "Your sergeant goes left, the rest go right, and you go straight on. So does somebody else, from the other side.", _ => "The lamps are out. In the light from the cut plates you see one of theirs step over the wreckage and salute, quickly, as if there might not be time later."
    };

    /// <summary>What the ground does, in a line, for the one about to fight on it.</summary>
    public static string Ground(string ground) => ground switch { "giant" => "The haze of the giant is thick here. Nobody can shoot two thirds as far as they would like, so ships must close.", "belt" => "There are rocks. They stop fire, and a big ship goes round them slowly.", _ => "" };

    public static string Ending(SkyFight b)
    {
        bool won = b.Winner == b.Player; string them = b.Sides[1 - b.Player].Name;
        return b.Ended switch { "none" => won ? "There is nothing left of them to fight." : "There is nothing left to fight with.", "off" => won ? $"{them} broke off, and left you the field." : "You broke off, and brought away what you could.", "time" => won ? "Neither side would give way, but they had the worst of it, and have drawn back." : "Neither side would give way, and the field stays theirs.", _ => won ? $"The line of {Counted.Mid(them)} has given way. They are running." : "Your captains would bear no more. The line has given way." };
    }

    // --- what they say to one another ----------------------------------------------------------------------------------------------------------
    // a commander who goes in front talks one way, and one who stands behind the line another. Nothing is said twice in a battle.
    private static readonly Dictionary<string, (string[] Bold, string[] Plain)> Says = new()
    {
        ["took"] = (new[] { "That's one. Who's next to her?", "Don't stop to look at her. On to the next.", "She was a good ship. She was in my way.", "Now they know we came to work." },
                    new[] { "One down. Keep your distance from what's left of her.", "Good. Log her name, somebody. They'll want it at home.", "That opens a gap. Use it before they close it.", "Pass the word to the gun decks that I saw that." }),
        ["lost"] = (new[] { "They'll pay for her with two.", "I knew her captain. Give me their flagship.", "Close up. Close up! Nobody looks back.", "Hit them until I tell you to stop." },
                    new[] { "How many were aboard her? No. Tell me afterwards.", "Boats away, as soon as anybody can get near her.", "Close the gap. Slowly, and keep your sides to them.", "I put her there. Write that down as well." }),
        ["low"] = (new[] { "They're asking whether we go home. Tell them it's that way, through the enemy.", "I've had worse mornings. Not many." },
                   new[] { "We can't take much more of this. Neither can they, I hope.", "Every captain is looking at my signal lamps. Keep them lit." }),
        ["low2"] = (new[] { "I can see your captains counting the way home. Let them go!", "You're bleeding. Strike your colours and I'll send my surgeons." },
                    new[] { "You've done what honour asks. Break off, and I won't follow.", "This is finished. Don't make me sink the rest of them." }),
        ["board"] = (new[] { "Over the side with you! I want her in one piece.", "Take her bridge and hold the door." }, new[] { "Boarders away. Bring back as many as I sent.", "Cut her engines first. Then ask for her sword." }),
        ["boarded"] = (new[] { "Let them come aboard. Fewer to shoot at later.", "Arm the cooks!" }, new[] { "Seal the forward doors, and give the stokers rifles.", "They're through the hull. Everybody who can stand, to the main passage." }),
    };
    /// <summary>What one of the two commanders says to a thing that has happened, and which; null for nothing.</summary>
    public static (int Side, string Says)? Voice(SkyFight b, SkyEvent e, ISet<string> said)
    {
        if (b.Over || b.Player < 0) return null; (int, string)? Try(int side, string what) { var x = b.Sides[side]; if (x.Captain.Length == 0 || x.Fate.Length > 0) return null; var L = x.Bold ? Says[what].Bold : Says[what].Plain; int from = (int)(Hash(b.Id + what + side) % (ulong)L.Length); for (int i = 0; i < L.Length; i++) { string t = L[(from + i) % L.Length]; if (said.Add(t)) return (side, t); } return null; }
        if (e.What is "sunk" or "taken") { foreach (int s in new[] { b.Player, 1 - b.Player }) if (b.Sides[s].Will < 38 && said.Add("low" + s)) return Try(s, "low") ; if (b.Sides[1 - b.Player].Will < 25 && said.Add("low2")) return Try(b.Player, "low2"); return b.Events.Count(x => x.What == e.What && x.Side == e.Side) % 2 == 1 ? Try(e.Side, "lost") ?? Try(1 - e.Side, "took") : Try(1 - e.Side, "took"); }
        return e.What == "grapple" ? Try(e.Side == b.Player ? b.Player : e.Side, "board") ?? Try(1 - e.Side, "boarded") : null;
    }
    /// <summary>What became of a commander, for the end of it; "" where nothing did.</summary>
    public static string After(SkyFight b, int side) => b.Sides[side] is { Captain.Length: > 0, Fate.Length: > 0 } x ? x.Fate switch { "killed" => $"{x.Captain} was killed.", "taken" => $"{x.Captain} was taken with the ship.", _ => $"{x.Captain} was carried below, hurt, and heard the end of it from there." } : b.Sides[side] is { Captain.Length: > 0, Left.Length: > 0 } y && b.Of(y.Left) is { } lost ? $"{y.Captain} lost {The(lost)}, and got off her in a boat." : "";
    /// <summary>The ship that did most.</summary>
    public static string Best(SkyFight b) => b.Ships.Count(s => s.Side == b.Player && !s.Friend) < 2 ? "" : b.Ships.Where(s => s.Side == b.Player && !s.Friend && s.Harm > 0).OrderByDescending(s => s.Kills * 3 + s.Harm).FirstOrDefault() is { } s ? $"{Cap(The(s))} did the most of it{(s.Kills > 0 ? $", with {Counted.Of(s.Kills, "ship")} to her name" : "")}{(s.Sunk ? ", and did not come home" : "")}." : "";
}
