using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>A landing in the war in words (docs/GROUND.md, "A landing in the war"): the letter that brings it, what the ground is called, and what is said on it.</summary>
public static class LandingProse
{
    private static int Pick(Landing l, string of, int n) { uint x = 2166136261; foreach (char ch in l.Id + of) x = (x ^ ch) * 16777619; x ^= x >> 15; return (int)(x % (uint)n); }
    private static string First(string name) => name.Split(' ')[0];

    /// <summary>The player's chance in a hundred, with who is named to lead or with <paramref name="lead"/>.</summary>
    public static int Mine(World w, Landing l, string? lead = null) { int c = FleetSystem.LandingChance(w, l, lead); return l.Mine == 0 ? c : 100 - c; }

    /// <summary>The letter: whoever leads the player's side says how it stands.</summary>
    public static string Body(World w, Landing l)
    {
        var lead = w.Char(l.Leads[l.Mine]); bool me = lead != null && lead.Id == w.ProtagonistId; string foe = Counted.Mid(w.House(l.House(1 - l.Mine))?.Name ?? "the enemy"); var foeLead = w.Char(l.Leads[1 - l.Mine]);
        string many = Counted.Word(l.Of(l.Mine).Count), theirs = Counted.Word(l.Of(1 - l.Mine).Count), who = lead == null || me ? "the senior officer ashore" : lead.Name;
        string against = foeLead != null ? $" {foeLead.Name} commands on the other side." : "";
        if (l.Mine == 0)
        {
            string said = Pick(l, "said", 4) switch
            {
                0 => $"“{Cap(many)} companies down, and dry. They have {theirs}, and the walls. We can go at first light if you say so.”",
                1 => $"“We are on the ground. {Cap(theirs)} companies are in front of us, by the smoke of their kitchens. Tell me how you want it done.”",
                2 => $"“The boats came down in the right place, which I did not expect. {Cap(many)} companies of ours, {theirs} of theirs. I am ready.”",
                _ => $"“{Cap(many)} companies are forming up. I have walked as far forward as was sensible, and counted {theirs} of theirs. It can be done today.”"
            };
            return $"The boats went down to {l.Place} in the dark, and {who} writes from the edge of the landing field. {said}{against}";
        }
        string holds = Pick(l, "said", 4) switch
        {
            0 => $"“They are down, {theirs} companies of them. I have {many} and the walls. I mean to keep the place until dark, and see if they want it as much tomorrow.”",
            1 => $"“I can see their boats from the roof. {Cap(theirs)} companies, and more noise than that needs. We have {many}. Send me your orders, or let me get on with it.”",
            2 => $"“They have landed. The town has shut its doors and is handing bread out of the windows to our people. {Cap(many)} companies of ours, {theirs} of theirs.”",
            _ => $"“{Cap(theirs)} companies ashore. I have put {many} between them and the gate. If there is anything you want tried, say it quickly.”"
        };
        return $"{Cap(foe)} has landed on {l.Place}, and {(lead == null || me ? "the commander of the garrison" : who)} sends a runner from the citadel. {holds}{against}";
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Why the head is not among those who may lead it, in a line; null when they are (the fan's round: "I could not pick myself to lead,
    /// and nothing said why").</summary>
    public static string? WhyNotYou(World w, Landing l)
    {
        if (w.Protagonist is not { } me || FleetSystem.LandingLeaders(w, l, l.Mine).Any(c => c.Id == me.Id)) return null;
        if (me.Flags.Contains(LifeSystem.WoundedChar)) return "You cannot lead it yourself: your wound has not closed.";
        if (me.Flags.Contains(LifeSystem.IllChar)) return "You cannot lead it yourself: you are ill, and the physician has your boots.";
        if (FleetSystem.Captive(me)) return "You cannot lead it yourself: you are held by the enemy.";
        if (l.Mine == 1 && w.Fleets.Values.FirstOrDefault(f => f.OwnerId == me.HouseId && (f.AdmiralId == me.Id || f.CaptainId == me.Id)) is { } f) return $"You cannot lead it yourself: you are with {Counted.Mid(f.Name)}, and it is not here.";
        return "You cannot lead it yourself.";
    }

    /// <summary>Who will fight it if the player does not: "Corin Dace", or "the senior officer ashore".</summary>
    public static string LeaveTo(World w, Landing l) => w.Char(l.Leads[l.Mine]) is { } c && c.Id != w.ProtagonistId ? c.Name : l.Mine == 0 ? "the senior officer ashore" : "the commander of the garrison";

    /// <summary>What a stratagem or a purse has done for the player's side, a line each.</summary>
    public static string Edge(string id) => id switch { "surgeons" => "Surgeons are with the companies: more of those who fall will only be hurt.", "gate" => "Somebody inside has drawn a company of theirs off the wall.", _ => "" };

    /// <summary>What the ground window wants to know of it.</summary>
    public static GroundBattleDef Written(World w, Landing l, GroundBattle b, LandingCatalog cat)
    {
        var marks = cat.Ground.Battles.FirstOrDefault(g => g.World == l.Ground)?.Places ?? Array.Empty<GroundPlace>(); var sets = cat.Places[l.Ground]; var names = sets[Pick(new Landing { Id = l.HoldingId }, "places", sets.Count)];
        var places = marks.Select((p, i) => new GroundPlace(i < names.Count ? names[i] : p.Name, l.Mirror ? -p.X : p.X, p.Y)).ToList(); var open = cat.Openings[l.Mine == 0 ? "attack" : "defend"];
        int first = Pick(l, "voice", cat.Voices.Count);
        GroundSideDef Side(int s)
        {
            var g = b.Sides[s]; var v = cat.Voices[(first + s) % cat.Voices.Count]; string n = g.Captain;
            return new(g.Name, g.Colour, g.Captain, g.Sex, g.Age, g.Tactics, "", Array.Empty<(string, string)>(), v with { Won = Cap(v.Won.Replace("{name}", Mid(n, false))), Fell = Cap(v.Fell.Replace("{name}", Mid(n, false))) });
        }
        return new("landing:" + l.Id, l.Ground, l.Place, "", "", open[Pick(l, "open", open.Count)].Replace("{world}", l.Place), places, 0, b.Chance, Side(0), Side(1));
    }
    private static string Mid(string n, bool start) => n.StartsWith("The ", StringComparison.Ordinal) && !start ? "the " + n[4..] : n;

    /// <summary>What a company has been through, for its tooltip.</summary>
    public static string Life(WarCompany c) => ConquestProse.Life(c);
}
