using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>A war by itself in words (docs/CONQUEST.md): its battles handed to the ground window, what decided it, and what became of the people, the companies and the ships that were in it.</summary>
public static class ConquestProse
{
    /// <summary>For an officer nobody has written lines for.</summary>
    public static readonly GroundVoice Nobody = new(new[] { "They are running. Keep the line and let them.", "That is one. Dress the ranks." }, new[] { "Fall back on me.", "We have lost that one. Close up." }, "There are not many of us left, and I can count.",
        "The officer in command wrote it up in half a page, and slept for a day.", "The officer in command wrote it up in half a page. Nobody asked for more.", "Take the others back. That is an order.");

    /// <summary>What the ground window wants to know of a battle that the war has drawn up: whose it is, what the places are called and what the captains say.</summary>
    public static GroundBattleDef Written(WarDef d, ConquestWar c, GroundBattle b, GroundCatalog ground)
    {
        var x = c.Fight!; var w = d.World(x.World); int by = x.By; GroundSideDef Of(int side)
        {
            int s = side == 0 ? by : 1 - by; var p = d.Person(x.Leads[s]); var g = b.Sides[side];
            return new(g.Name, g.Colour, g.Captain, g.Sex, g.Age, g.Tactics, p != null ? d.Blood(p.Id) : d.Sides[s].Blood, Array.Empty<(string, string)>(), With(p, x.Seed, side));
        }
        string open = c.Player == by ? $"The companies are down, and {w.Name} is in front of you. {w.Line}" : $"They came down out of the smoke, and you have {w.Name} to hold. {w.Line}";
        return new("war:" + x.World, w.Ground, w.Name, "", w.Line, open, Places(w, ground), b.Sides[0].SkyStrike ? 0 : -1, b.Chance, Of(0), Of(1));
    }

    /// <summary>What a person says in a battle of a war, with a closing word for the battle and not for the war: what became of them is told once, on the last page.</summary>
    private static GroundVoice With(WarPersonDef? p, ulong seed, int side)
    {
        var v = p?.Voice ?? Nobody; string n = p?.Name ?? "The officer in command"; int k = (int)((seed >> 7) % 4) + side;
        return v with
        {
            Won = (k % 5) switch { 0 => $"{n} went round the companies before eating anything.", 1 => $"{n} had the names of the dead written down that night, while people still knew them.", 2 => $"{n} slept for four hours, and was asked for orders in three of them.", 3 => $"{n} sent one line to the fleet, and it was a list of what was needed.", _ => $"{n} walked back over the ground by daylight, and said very little." },
            Fell = (k % 5) switch { 0 => $"{n} was the last to come away.", 1 => $"{n} counted those who had come back, and then counted again.", 2 => $"{n} wrote it up in half a page and blamed nobody in it.", 3 => $"{n} asked for the wounded to be let through, and they were.", _ => $"{n} would not talk about it, and was not asked twice." }
        };
    }
    private static IReadOnlyList<GroundPlace> Places(WarWorldDef w, GroundCatalog ground)
    {
        var L = ground.Battles.FirstOrDefault(g => g.World == w.Ground)?.Places ?? Array.Empty<GroundPlace>(); return L.Select((p, i) => new GroundPlace(i < w.Places.Count ? w.Places[i] : p.Name, w.Mirror ? -p.X : p.X, p.Y)).ToList();
    }
    /// <summary>What two commanders have to do with one another already, or "".</summary>
    public static string Before(ConquestWar c, WarDef d, string mine, string foe) => c.Person(mine)?.Met.GetValueOrDefault(foe) is { } m && d.Person(mine) is { } a && d.Person(foe) is { } b ? m.Won ? $"{b.Name} lost to {a.Name} {m.Place}, and has not forgotten it." : $"{b.Name} had the better of {a.Name} {m.Place}." : "";
    public static string Season(int n) => Counted.Nth(n);
    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>What the war turned on, read back from its log.</summary>
    public static string Decided(WarDef d, ConquestWar c)
    {
        int won = c.Winner; if (won < 0) return ""; string name(int s) => d.Sides[s].House; var parts = new List<string>();
        if (c.Ended == "seat")
        {
            var seat = d.World(d.Sides[1 - won].Seat); parts.Add($"{seat.Name} fell in the {Season(c.Season)} season, and after that there was nobody to send supply and nobody to ask for it.");
        }
        else if (d.Prize.Length > 0)
        {
            string prize = d.World(d.Prize).Name; var turns = c.Log.Where(e => e.World == d.Prize && e.Kind is "took" or "ground" && e.World == d.Prize && e.Text.Contains(" took ", StringComparison.Ordinal)).ToList();
            parts.Add(turns.Count == 0 ? $"{prize} never changed hands." : turns.Count == 1 ? $"{prize} changed hands once, in the {Season(turns[0].Season)} season, and never again." : $"{prize} changed hands {(turns.Count < 3 ? "twice" : Counted.Word(turns.Count) + " times")}. The last time was in the {Season(turns[^1].Season)} season, and it was {ConquestSystem.In(name(won))} who had it then.");
        }
        var sky = new[] { c.Log.Count(e => e.Kind == "sky" && e.Good == 0 && e.Text.Contains(" beat ", StringComparison.Ordinal)), c.Log.Count(e => e.Kind == "sky" && e.Good == 1 && e.Text.Contains(" beat ", StringComparison.Ordinal)) };
        if (sky[0] + sky[1] > 0) { int up = sky[0] == sky[1] ? -1 : sky[0] > sky[1] ? 0 : 1; parts.Add(up < 0 ? $"In the sky the two came out level, {Counted.Word(sky[0])} each." : $"{name(up)} won {(sky[1 - up] > 0 ? Counted.Word(sky[up]) + " of the " + Counted.Word(sky[0] + sky[1]) + " battles" : sky[up] == 1 ? "the one battle there was" : sky[up] == 2 ? "both battles" : "all " + Counted.Word(sky[up]) + " battles")} in the sky{(up != won ? ", and it did not save them" : "")}."); }
        var held = c.Log.Where(e => e.Kind == "held" && e.Good == won).ToList(); if (held.Count > 0) parts.Add($"{(held.Count == 1 ? "One landing was" : Cap(Counted.Word(held.Count)) + " landings were")} thrown back{(held.Count == 1 ? $", at {d.World(held[0].World).Name} in the {Season(held[0].Season)} season" : "")}.");
        return string.Join(" ", parts);
    }

    /// <summary>What a person did in the war, in one line.</summary>
    public static string Did(WarPerson p)
    {
        if (p.Deeds.Count == 0) return "Was never called on."; var L = p.Deeds.TakeLast(4).ToList(); string s = string.Join(". ", L) + "."; int n = p.Deeds.SkipLast(4).Count(x => !x.StartsWith("Was ", StringComparison.Ordinal)); return n > 0 ? $"{Cap(Counted.Word(n))} other {(n == 1 ? "battle" : "battles")}, and then: {char.ToLowerInvariant(s[0]) + s[1..]}" : s;
    }
    /// <summary>What became of them afterwards, for those who have it written.</summary>
    public static string After(WarDef d, ConquestWar c, WarPerson p) => p.Fate == "killed" ? "" : p.Fate == "taken" ? c.Winner == p.Side ? "Came home when the prisoners were exchanged." : "Was sent home in the spring, on foot from the port." : d.Person(p.Id) is { } w ? c.Winner == p.Side ? w.Won : w.Lost : "";
    public static string Grade(WarCompany k) => k.Grade == 0 ? k.Fights > 0 ? "blooded" : "untried" : k.Grade == 1 ? "seasoned" : "old soldiers";
    public static string Kind(string k) => k switch { "assault" => "Assault companies", "guns" => "Guns", _ => "Line" };
    /// <summary>A company's story, for its hover.</summary>
    public static string Life(WarCompany k) => $"{k.Name}, {Kind(k.Kind).ToLowerInvariant()}, {k.Men} men, {Grade(k)}.{(k.Honour.Length > 0 ? $" {k.Honour} is on its flag." : "")}{(k.Deeds.Count > 0 ? "\n" + string.Join("\n", k.Deeds) : "\nIt has not fought yet.")}";
    /// <summary>What a thing that can be bought does.</summary>
    public static string Buys(string what) => what switch
    {
        "corvette" => "A corvette: quick, cheap and thin.", "frigate" => "A frigate: the ordinary ship of a line.", "cruiser" => "A cruiser: worth two frigates to stand behind.", "carrier" => "A carrier: its craft strike before the guns can.", "battleship" => "A battleship: slow to pay for and hard to stop.",
        "line" => "A line company: shoots far and straight when it stands still.", "assault" => "Assault companies: quick, and deadly close to.", "guns" => "Guns: they shell whoever they can see, and cannot fire on the move.",
        "torpedoes" => "Torpedoes for the next battle in the sky. They are at their best in the first round.", "boarders" => "Boarders for the next battle in the sky. They can take a hull and bring it home.", "strike" => "One strike from orbit in the next landing, wherever you point.", "surgeons" => "Surgeons for the next battle on the ground. Far more of the hurt come back.", _ => ""
    };
    public static string Called(string what) => what switch { "assault" => "Assault companies", "strike" => "Strike from orbit", _ => char.ToUpperInvariant(what[0]) + what[1..] };
}
