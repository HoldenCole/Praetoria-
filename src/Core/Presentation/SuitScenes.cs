using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The suit as a scene (the persona loop, round 3, family: "the proposal and its answer read as a scene with a speaking person, drawing on
/// what the courtship did"). A courtship keeps the year's acts it was given (<see cref="Courtship.Acts"/>: the act, the year, and which of
/// its tellings the chronicle used), so the one who answers can remember them in their own words: "the star charts in the cedar case,
/// which hang in our hall". Three places say it: the confirm before a match is made (<see cref="Asking"/>), the answer in the chronicle
/// (<see cref="Answered"/>), and the wedding's card (<see cref="OnTheDay"/>). Read only; no dice.
/// </summary>
public static class SuitScenes
{
    /// <summary>One act of a courtship as the suit keeps it ("gift:12:2"): the act, the year it was done in, and which of its tellings
    /// the chronicle used (for a rival undercut, 1 where it was traced).</summary>
    public readonly record struct Done(string Act, int Turn, int Telling);

    /// <summary>The kept acts, in the order done; an entry that cannot be read is passed over.</summary>
    public static List<Done> Read(IEnumerable<string> acts)
    {
        var done = new List<Done>();
        foreach (var a in acts)
            if (a.Split(':') is [var act, var turn, var telling] && int.TryParse(turn, out int t) && int.TryParse(telling, out int n)) done.Add(new Done(act, t, n));
        return done;
    }

    /// <summary>The acts as the wedding's fact keeps them: "time:3:1;gift:4:2".</summary>
    public static string Keep(IEnumerable<string> acts) => string.Join(";", acts);
    /// <summary>The acts back from the wedding's fact.</summary>
    public static List<Done> Unkeep(string kept) => Read(kept.Split(';', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Who answers for the other side: the head of the courted one's house, or the courted one where they head it (or it has no
    /// head). For a suit another house brought, the suitor's own head, who has come for the answer.</summary>
    public static Character? Speaker(World w, Courtship c)
    {
        var them = w.Char(c.Incoming ? c.SuitorId : c.TargetId); if (them == null) return null;
        return w.House(them.HouseId) is { } h && Economy.HeadOf(w, h) is { Alive: true } head && head.Id != w.ProtagonistId ? head : them;
    }

    // ---------------- the asking ----------------

    /// <summary>The scene the confirm opens with, before the terms (the match will be agreed when it is shown): where the one who answers
    /// hears it, and what they say, remembering what the suit did and for how long. "" where the suit cannot be read.</summary>
    public static string Asking(World w, Courtship c)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId); var sp = Speaker(w, c); var me = w.Protagonist;
        if (s == null || t == null || sp == null || me == null) return "";
        int years = Math.Max(0, w.Turn - c.Since); bool child = CourtshipSystem.IsChildMatch(w, c); uint h = Hash(c.Id + ":asking:" + w.Turn);
        string he = Pronoun.He(sp), his = Pronoun.His(sp), first = First(sp);
        if (c.Incoming)
        {
            // they asked for one of yours, or for you: their head, or the suitor, has come for the answer
            string whom = t.Id == me.Id ? "you" : First(t);
            string asked = sp.Id == s.Id
                ? (years >= 1 ? $"“I have asked for {whom} for {Span(years)},” {first} says. “I would like this to be the last time I ask.”" : $"“I would like an answer I can take home,” {first} says.")
                : (years >= 1 ? $"“{First(s)} has asked for {whom} for {Span(years)},” {first} says. “We would like an answer we can take home.”" : $"“{First(s)} would like an answer,” {first} says, “and so would I.”");
            string waiting = t.Id != me.Id && c.Favour >= CourtshipSystem.LoveAt ? $" {First(t)} has been at the window since {Pronoun.He(sp)} came." : "";
            return $"{sp.Name} has come in person for the answer. {asked}{waiting}";
        }
        var th = w.House(t.HouseId); string house = CourtshipSystem.HouseSaid(th);
        string setting = sp.Id == t.Id
            ? (h % 2 == 0 ? $"{sp.Name} hears the terms out at the window of {his} own study." : $"{sp.Name} reads the terms through once, standing, and puts them down.")
            : (h % 3) switch
            {
                0 => $"{sp.Name} receives you in the long room of {house}{(child ? "" : $", with {First(t)} at the window")}.",
                1 => $"{sp.Name} hears the terms out walking in the garden of {house}.",
                _ => $"{sp.Name} has the terms read twice at the table of {house}, and sends the clerk away.",
            };
        string rival = c.RivalId.Length > 0 && w.Char(c.RivalId) is { } r ? First(r) : "";
        bool traced = rival.Length > 0 && Read(c.Acts).Any(d => d.Act == CourtshipSystem.ActRival && d.Telling == 1);
        var things = Remembered(w, c, s, t, sp, me).Where(x => !(traced && x.StartsWith("the stories about", StringComparison.Ordinal))).Take(2).ToList();   // a traced undercut is the closing's
        string span = years >= 2 ? Cap(Span(years)) : years == 1 ? "A year" : "";
        string opening = things.Count > 0
            ? span.Length > 0 ? $"“{span},” {first} says. “{Cap(And(things))}." : $"“{Cap(And(things))}: I have heard about all of it,” {first} says. “"
            : years >= 1 ? $"“{span}, and not a word until now,” {first} says. “" : $"“You have not wasted any time,” {first} says. “";
        string closing = child ? "They are children yet. We will be good to them, and they can find out the rest."
            : traced ? $"I did not like the stories about {rival}. I like the match better than I disliked them."
            : CourtshipSystem.TimesRefused(w, c.SuitorId, c.TargetId) > 0 ? "You asked once before, and were told no. You have asked better this time."
            : sp.Id == t.Id ? (c.Favour >= CourtshipSystem.LoveAt ? "Ask me properly, and the answer is yes." : "It is a sensible match. I have decided to like it.")
            : c.Favour >= CourtshipSystem.LoveAt ? $"{First(t)} made up {Pronoun.His(t)} mind some time ago. I am only the last to be asked."
            : Agreeing(w, c, sp, t, me);
        // the opening ends inside the speech or after a full sentence of it: the closing finishes the speech either way
        return opening.EndsWith("“", StringComparison.Ordinal) ? $"{setting} {opening}{closing}”" : $"{setting} {opening} {closing}”";
    }

    /// <summary>What the suit did, as the one who answers remembers it, the most telling first: "the evenings in the long gallery", "the
    /// star charts in the cedar case, which hang in our hall". Spoken to the head of the asking house: "you" is the head, the suitor
    /// is named where the suitor is someone else. A rival undercut that was never traced is not known to them.</summary>
    public static IEnumerable<string> Remembered(World w, Courtship c, Character s, Character t, Character sp, Character me)
    {
        bool mine = s.Id == me.Id, theyAnswer = sp.Id == t.Id; string your = mine ? "your" : First(s) + "'s", you = mine ? "you" : First(s);
        string withThem = theyAnswer ? "with me" : $"with {First(t)}";
        var said = new List<(int rank, string words)>();
        foreach (var d in Read(c.Acts).GroupBy(d => (d.Act, d.Telling)).Select(g => g.Last()))
        {
            switch (d.Act)
            {
                case CourtshipSystem.ActGift:
                    said.Add(d.Telling switch
                    {
                        2 => (0, "the star charts in the cedar case, which hang in our hall"),
                        1 => (4, $"the plate, and the letter in {your} own hand"),
                        _ => (6, $"{your} gift, which was noticed"),
                    }); break;
                case CourtshipSystem.ActTime:
                    said.Add(d.Telling switch
                    {
                        1 => (1, "the evenings in the long gallery"),
                        2 => (5, "three dinners running that none of the hosts arranged"),
                        3 => (2, "the letters, at length, both ways"),
                        _ => (7, $"all the time {you} spent {withThem}"),
                    }); break;
                case CourtshipSystem.ActFamily:
                    var head = w.House(s.HouseId) is { } sh ? Economy.HeadOf(w, sh) : null;
                    bool own = head == null || head.Id == s.Id;
                    string who = head?.Id == me.Id ? "you" : head != null ? First(head) : you;
                    said.Add((3, theyAnswer ? $"the case {who} made to my family" : own ? $"{your} own case, made in my study over a long afternoon" : $"the afternoon {who} spent in my study, speaking for {First(s)}"));
                    break;
                case CourtshipSystem.ActRival when d.Telling == 1 && w.Char(c.RivalId) is { } r:
                    said.Add((8, $"the stories about {First(r)}, which came back with your house's name on them")); break;
            }
        }
        return said.OrderBy(x => x.rank).Select(x => x.words).Distinct();
    }

    // ---------------- the answer ----------------

    /// <summary>The answer, as the chronicle tells it (third person, said by the one who answered): the yes before the wedding line, or the
    /// no after the refusal. "" where the suit cannot be read.</summary>
    /// <param name="terms">Whether better terms could have changed the answer; if not, the no is not said to be the terms'.</param>
    public static string Answered(World w, Courtship c, bool yes, bool terms = true)
    {
        var s = w.Char(c.SuitorId); var t = w.Char(c.TargetId); var sp = Speaker(w, c);
        if (s == null || t == null || sp == null) return "";
        uint h = Hash(c.Id + ":answer:" + w.Turn); string first = First(sp);
        if (!yes && !terms)
            return sp.Id == t.Id && c.Favour >= CourtshipSystem.LoveAt ? (h % 3) switch
                {
                    0 => $"“I would,” {sp.Name} said, “and my house will not. Not yet.”",
                    1 => $"“It is not you,” {sp.Name} said. “It has never been you. It is the name.”",
                    _ => $"{sp.Name} said yes, and {Pronoun.His(sp)} house said no, and {Pronoun.He(sp)} did not pretend it was the other way round.",
                }
                : sp.Id != t.Id && c.Favour >= CourtshipSystem.LoveAt ? $"{t.Name} said nothing in the room, and wrote that evening that {Pronoun.He(t)} was sorry."
                : h % 2 == 0 ? $"“It is not the terms,” {sp.Name} said. “It is the houses. Mine is not ready to say yes to yours.”"
                : $"{sp.Name} did not read the terms through. “Not this year,” {Pronoun.He(sp)} said, “and not for want of a better offer.”";
        if (!yes)
            return sp.Id != t.Id && c.Favour >= CourtshipSystem.LoveAt
                ? $"{t.Name} said nothing in the room, and wrote that evening that {Pronoun.He(t)} was sorry."
                : (h % 3) switch
                {
                    0 => $"“Not on these terms,” {sp.Name} said, and had the door held.",
                    1 => $"{sp.Name} heard the terms out, folded them once, and handed them back.",
                    _ => $"“Ask again in a year,” {sp.Name} said, “and ask better.”",
                };
        if (CourtshipSystem.IsChildMatch(w, c)) return $"{sp.Name} drank to the promise, and to two children who were not in the room.";
        if (c.Incoming) return Settled(w, c, sp, t, h);
        if (sp.Id == t.Id) return h % 2 == 0 ? $"“Yes,” {t.Name} said, and then, because it seemed too short, said it again." : $"{t.Name} said yes before the terms were finished, and let them be finished anyway.";
        if (c.Favour >= CourtshipSystem.LoveAt) return $"{t.Name} said yes before {first} could.";
        string to = First(t);
        return Why(w, c, sp, w.Protagonist) switch
        {
            Cold => $"“Agreed,” {sp.Name} said, and nothing warmer, and sent for {to}.",
            Kin => $"“Another wedding between our houses, then,” {sp.Name} said, and sent for {to}.",
            "Greedy" => $"{sp.Name} had the terms read twice and the sums three times, and then sent for {to}.",
            "Ambitious" => $"“Then we are agreed,” {sp.Name} said, “and the chamber will notice it.” {Cap(Pronoun.He(sp))} sent for {to}.",
            "Proud" => $"“Then it is done,” {sp.Name} said, as though the match had been {Pronoun.His(sp)} own idea, and sent for {to}.",
            "Honorable" => $"{sp.Name} gave {Pronoun.His(sp)} hand on it across the table, and sent for {to}.",
            "Kind" => $"{sp.Name} went to tell {to} {Pronoun.Himself(sp)}, and came back smiling.",
            "Paranoid" => $"{sp.Name} read the terms once more, signed them, and only then sent for {to}.",
            "Cruel" => $"“Done,” {sp.Name} said, and did not call for wine.",
            "Calm" => $"{sp.Name} let the silence run a long minute, said yes, and sent for {to}.",
            _ => h % 2 == 0 ? $"“Then we are agreed,” {sp.Name} said, and sent for {to}." : $"{sp.Name} called for wine, and for {to}, in that order.",
        };
    }

    /// <summary>The close of a match another house asked for and the player's house granted, by what colours the asker (round 4, the family
    /// player, R5: "“Then it is settled,” X said, and stayed to dinner" for every match asked of the house).</summary>
    private static string Settled(World w, Courtship c, Character sp, Character t, uint h) => Why(w, c, sp, w.Protagonist) switch
    {
        Cold => $"“Settled, then,” {sp.Name} said, and left before the wine came.",
        Kin => $"“Another wedding between our houses,” {sp.Name} said, and stayed to dinner as though {Pronoun.He(sp)} had always meant to.",
        "Greedy" => $"{sp.Name} had the clerk read the sums back once more, and only then stayed to dinner.",
        "Ambitious" => $"“Then it is settled,” {sp.Name} said, “and the chamber will hear of it by morning.”",
        "Proud" => $"“Then it is settled,” {sp.Name} said, as though {Pronoun.He(sp)} had granted it rather than asked it.",
        "Honorable" => $"{sp.Name} gave {Pronoun.His(sp)} hand on it across the table, and stayed to dinner.",
        "Kind" => $"{sp.Name} asked to meet {First(t)} before {Pronoun.He(sp)} left, and did, and was late home.",
        "Paranoid" => $"{sp.Name} read the terms once more, signed them, and only then took a glass.",
        "Cruel" => $"“Done,” {sp.Name} said, and did not stay to dinner.",
        "Calm" => $"{sp.Name} heard the yes without a word, nodded once, and stayed to dinner.",
        _ => (h % 3) switch
        {
            0 => $"“Then it is settled,” {sp.Name} said, and stayed to dinner.",
            1 => $"{sp.Name} shook hands on it at the door, and sent word home that night.",
            _ => $"“Good,” {sp.Name} said. “Then both our houses have done well today.”",
        },
    };

    // ---------------- who agrees, and how ----------------

    private const string Cold = "cold", Kin = "kin";
    /// <summary>What colours a head's yes to a match the head is not in (round 4, dynast R5: "It is a good match for both houses. I have known
    /// worse reasons" from two heads in two years, word for word): one who thinks ill of the house that asks, houses already joined by a
    /// marriage, and else the head's nature, the first of these it has; "" for none of them.</summary>
    private static string Why(World w, Courtship c, Character sp, Character? me)
    {
        if (me != null && sp.Id != me.Id && Opinion.Of(w, sp.Id, me.Id) <= -20) return Cold;
        var ours = w.Char(c.Incoming ? c.TargetId : c.SuitorId)?.HouseId; var theirs = sp.HouseId;
        if (ours != null && w.Marriages.Any(m => w.Char(m.A) is { Alive: true } a && w.Char(m.B) is { Alive: true } b && (a.HouseId == ours && b.HouseId == theirs || a.HouseId == theirs && b.HouseId == ours))) return Kin;
        foreach (var (trait, says) in Natures) if (sp.NatureTraits.Contains(trait)) return says;
        return "";
    }
    private static readonly (string trait, string says)[] Natures =
    {
        ("Greedy", "Greedy"), ("Ambitious", "Ambitious"), ("Proud", "Proud"), ("Arrogant", "Proud"), ("Honorable", "Honorable"), ("Just", "Honorable"), ("Honest", "Honorable"),
        ("Kind", "Kind"), ("Generous", "Kind"), ("Forgiving", "Kind"), ("Paranoid", "Paranoid"), ("Schemer", "Paranoid"), ("Deceitful", "Paranoid"),
        ("Cruel", "Cruel"), ("Ruthless", "Cruel"), ("Vengeful", "Cruel"), ("Calm", "Calm"), ("Patient", "Calm"),
    };

    /// <summary>The close of the head's words as the match is agreed, by what colours the yes (<see cref="Why"/>).</summary>
    private static string Agreeing(World w, Courtship c, Character sp, Character t, Character me) => Why(w, c, sp, me) switch
    {
        Cold => "I will not pretend to like your house. I like the match, which is a different thing.",
        Kin => "Our houses have married before, and nobody has regretted it yet. We may as well make a habit of it.",
        "Greedy" => "I have looked at what your house is worth, and at what mine is. It will do.",
        "Ambitious" => "Two houses together count for more in the chamber than either alone. I can count.",
        "Proud" => "My family does not marry beneath it. I have decided that this is not beneath it.",
        "Honorable" => "The terms were fairly put, which is rarer than you would think. I will keep them as fairly.",
        "Kind" => $"{First(t)} will be happy, I think, and that is not nothing.",
        "Paranoid" => "I have read the terms three times for the trap in them, and found none. I shall read them again tonight.",
        "Cruel" => "Do not mistake this for affection. It is a sum, and it comes out.",
        "Calm" => "I do not hurry a marriage, and I have not hurried this one. The answer is yes.",
        _ => Hash(c.Id + ":agree") % 2 == 0 ? "It is a good match for both houses. I have known worse reasons." : "Both houses do well by it. I looked hard for an objection, and found none.",
    };

    // ---------------- the day ----------------

    /// <summary>The wedding day remembering the suit (round 3: "the wedding moment remembers the courtship when there was one"): the one
    /// married, speaking of the thing the suit did that they kept, or of the Academy year they shared. "" where there is nothing to remember.
    /// <paramref name="you"/> is the head's own wedding; else the words are said to the one of the house who is wed.</summary>
    public static string OnTheDay(World w, IReadOnlyList<Done> acts, int years, Character ours, Character theirs, bool you, string rivalId)
    {
        string who = First(theirs), day = you ? "on the day" : $"to {First(ours)} on the day", breakfast = you ? "at the wedding breakfast" : $"to {First(ours)} at the wedding breakfast";
        bool kept(string act, int telling) => acts.Any(d => d.Act == act && d.Telling == telling);
        var them = w.House(theirs.HouseId) is { } th ? Economy.HeadOf(w, th) : null;
        if (kept(CourtshipSystem.ActGift, 2) && them != null && them.Id != theirs.Id)
            return $"“Our hall still has your star charts in it,” {who} says {breakfast}. “My {(them.Sex == "female" ? "mother" : "father")} thinks they were for {Pronoun.Him(them)}.”";
        if (kept(CourtshipSystem.ActTime, 1)) return $"“We walked that gallery every evening for a season,” {who} says {day}, “and I never once looked at the pictures.”";
        if (kept(CourtshipSystem.ActTime, 3)) return $"“I have kept every one of your letters,” {who} says {day}. “You are not to read them again.”";
        if (acts.Any(d => d.Act == CourtshipSystem.ActFamily)) return $"“Somebody made your case to my family better than you would have,” {who} says {day}. “I listened at the door.”";
        if (kept(CourtshipSystem.ActGift, 1)) return $"“I have kept the letter that came with the plate,” {who} says {day}. “Not the plate.”";
        if (kept(CourtshipSystem.ActTime, 2)) return $"“Three hosts are telling the room they made this match,” {who} says {breakfast}. “Let them.”";
        if (acts.Any(d => d.Act == CourtshipSystem.ActRival && d.Telling == 1) && w.Char(rivalId) is { } r) return $"“{First(r)} is not here,” {who} says {day}. “I cannot think why.”";
        if (you && w.Protagonist is { } me && Ties.YearMates(w, me, theirs))
            return $"“We were cadets of the same year,” {who} says {day}. “Nobody at the Academy would have put money on this.”";
        if (acts.Count > 0 && years >= 1) return $"“You took your time,” {who} says {day}, “and I let you.”";
        return "";
    }

    private static string Span(int years) => years == 1 ? "a year" : Counted.Word(years) + " years";
    private static string And(List<string> xs) => xs.Count switch { 0 => "", 1 => xs[0], _ => string.Join(", ", xs.Take(xs.Count - 1)) + ", and " + xs[^1] };
    private static string First(Character c) => Events.TextRenderer.First(c.Name);
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static uint Hash(string s) => FaceCast.Hash(s);
}
