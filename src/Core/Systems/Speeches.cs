using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Speaking to a motion (persona playtest, round 1, C-21: "oratory in the chamber as an act, Cicero's Catilinarians"). Once a year on a
/// motion before the Senate, for one influence, a head speaks for it or against it: their oratory against the best orator among the
/// heads of the houses that lean the other way. Won, the speech moves the WAVERING houses (those counted by their lean, leaning the
/// other way by one or abstaining) by one toward the speaker's side, or by two for a great speech (a margin of <see cref="GreatMargin"/>
/// or more), which also gives the speaker's house <see cref="GreatLegitimacy"/> legitimacy. Lost or level, nobody is moved. The shift
/// is a part of each house's lean (Motion.Speech), said in the roll call's reasons. RNG-free: the forecast is the outcome.
/// </summary>
public static class Speeches
{
    public const int Influence = 1, GreatMargin = 4, GreatLegitimacy = 1;
    public static string SpokeKey(string motionId, string houseId) => $"spoke:{motionId}:{houseId}";
    /// <summary>The side a house spoke on a motion (+1, −1), for the count's line of what the speech did (persona playtest, round 2, C-15).</summary>
    public static string SideKey(string motionId, string houseId) => $"spoke_side:{motionId}:{houseId}";

    /// <summary>The best orator among the heads of the houses that lean against <paramref name="side"/> on the motion, or null.</summary>
    public static Character? BestAgainst(World w, SenateSystem senate, Motion m, int side, string speakerHouseId) =>
        w.Houses.Values.Where(h => h.Id != speakerHouseId && !World.Outsider(h.Id) && senate.Weight(w, h.Id) > 0 && Math.Sign(Cast(w, senate, m, h.Id)) == -side)
            .Select(h => Economy.HeadOf(w, h)).OfType<Character>().Where(c => c.Alive)
            .OrderByDescending(c => c.Skill("oratory")).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>How a house stands on the motion: its declared vote, else its lean.</summary>
    private static int Cast(World w, SenateSystem senate, Motion m, string houseId) => m.Votes.TryGetValue(houseId, out var v) ? v : senate.Lean(w, m, houseId);

    /// <summary>What a speech would do, worked out before it is given: the margin of oratory, the shift, and each house it would move
    /// with its seats and its stand before and after (+1 for, −1 against, 0 abstaining). Houses with a declared vote, a bought vote, or
    /// that moved or are named by the motion are not moved by words.</summary>
    public static (int mine, int theirs, Character? rival, int shift, List<(string houseId, int seats, int before, int after)> moved) Forecast(World w, SenateSystem senate, Motion m, Character speaker, int side)
    {
        var rival = BestAgainst(w, senate, m, side, speaker.HouseId);
        int mine = SenateSystem.Oratory(w, speaker), theirs = rival != null ? SenateSystem.Oratory(w, rival) : 0, margin = mine - theirs;   // the less under censure (C-18)
        int shift = margin <= 0 ? 0 : margin >= GreatMargin ? 2 : 1;
        var moved = new List<(string, int, int, int)>();
        if (shift == 0) return (mine, theirs, rival, 0, moved);
        foreach (var h in w.Houses.Values.Where(h => h.Id != speaker.HouseId && !World.Outsider(h.Id) && h.Id != m.ProposerHouseId && h.Id != m.TargetId && !m.Votes.ContainsKey(h.Id) && !m.Bought.ContainsKey(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            int seats = senate.Weight(w, h.Id); if (seats <= 0) continue;
            int lean = senate.Lean(w, m, h.Id); if (lean * side < -1 || lean * side > 0) continue;   // wavering: against by one, or abstaining
            int after = lean + side * shift; if (Math.Sign(after) == Math.Sign(lean)) continue;
            moved.Add((h.Id, seats, Math.Sign(lean), Math.Sign(after)));
        }
        return (mine, theirs, rival, shift, moved);
    }

    /// <summary>The speech in words, before it is given: whom it is matched against, and what it would move.</summary>
    public static string Says(World w, SenateSystem senate, Motion m, Character speaker, int side)
    {
        var (mine, theirs, rival, shift, moved) = Forecast(w, senate, m, speaker, side);
        var (f, a) = senate.Tally(w, m);
        int nf = f, na = a; foreach (var x in moved) { if (x.before > 0) nf -= x.seats; else if (x.before < 0) na -= x.seats; if (x.after > 0) nf += x.seats; else if (x.after < 0) na += x.seats; }
        string against = rival != null ? $"{rival.Name} of {w.House(rival.HouseId)?.Name}, the best speaker of those {(side > 0 ? "against" : "for")} it (oratory {theirs})" : $"nobody of note, since no house {(side > 0 ? "leans against" : "leans for")} it";
        string head = $"You speak {(side > 0 ? "for" : "against")} it, with oratory {mine}, against {against}. ";
        if (shift == 0) return head + (rival != null ? $"{Pronoun.HeCap(rival)} would be heard the better" : "Without oratory you would not be heard") + ": the speech would move no one. It costs 1 influence, once a year on a motion.";
        string who = moved.Count == 0 ? "no house wavers on it today, so it would turn no vote" : "it would turn " + SenateSystem.AndList(moved.Select(x => $"{w.House(x.houseId)?.Name} ({Counted.Seats(x.seats)})").ToList()) + $": the forecast would go from {f} for and {a} against to {nf} for and {na} against";
        return head + $"{(shift >= 2 ? "A great speech: the wavering houses lean two your way, and your house gains " + GreatLegitimacy + " legitimacy" : "The wavering houses lean one your way")}, and {who}. It costs 1 influence, once a year on a motion.";
    }

    /// <summary>The speech given: the shift written into the motion for each house moved, the chronicle line, and a great speech's legitimacy.</summary>
    public static void Give(World w, SenateSystem senate, Motion m, Character speaker, int side, string motionName)
    {
        var (_, _, _, shift, moved) = Forecast(w, senate, m, speaker, side);
        w.WorldCounters[SpokeKey(m.Id, speaker.HouseId)] = w.Turn + 1; w.WorldCounters[RegardDeeds.SpokeKey(speaker.Id)] = w.Turn + 1;   // one who spoke can be laughed at for it (round 3)
        foreach (var x in moved) m.Speech[x.houseId] = m.Speech.GetValueOrDefault(x.houseId) + side * shift;
        if (moved.Count > 0) m.SpeechSaid = $"it heard {speaker.Name} speak {(side > 0 ? "for" : "against")} it";
        w.WorldCounters[SideKey(m.Id, speaker.HouseId)] = side;
        var house = w.House(speaker.HouseId);
        if (shift >= 2 && house != null) LegitimacyBook.Move(w, house, GreatLegitimacy, LegitimacyBook.Senate, "A great speech in the Senate");
        var rival = BestAgainst(w, senate, m, side, speaker.HouseId);
        // one sentence from a pool kept by the outcome, naming the motion and the one who answered (persona playtest, round 2, C-15: "a
        // speech produces no line anywhere"): in the chronicle by name, and to you in the alerts. Quiet: no pop-up
        string movedNames = SenateSystem.AndList(moved.Select(x => w.House(x.houseId)?.Name ?? x.houseId).ToList());
        // and the speech itself, a sentence or two in the speaker's own voice (round 3: "'Rise to speak against it' produced no speech, not
        // one line"), kept by the motion and the house so the year's card quotes the same words
        string words = Words(w, m, speaker.HouseId, side);
        string Line(bool you) => Said(Pool(shift, moved.Count, rival), Pick(w, m, speaker), you ? "You" : speaker.Name, you ? "you" : speaker.Name, side, motionName, rival?.Name ?? "", movedNames) + " " + Quoted(words, you ? "you" : speaker.Name);
        w.Log(Line(false));
        w.WorldCounters["speeches"] = w.Counter("speeches") + 1;
        if (speaker.Id == w.ProtagonistId) w.Tell(moved.Count > 0 ? "good" : "info", Line(true) + (shift >= 2 ? $" A great speech: your house gains {GreatLegitimacy} legitimacy." : ""), "senate:chamber", rival?.HouseId ?? "");
    }

    /// <summary>The lines a speech is told in, six or more for each outcome: it moved many houses, it moved one, it moved none, or a better
    /// orator answered it. {S} opens a sentence with the speaker ("You", or the speaker's name), {s} is the speaker in the middle of one,
    /// {side} "for" or "against", {motion} the motion, {rival} the one who answered, {moved} the houses moved.</summary>
    public static readonly string[] MovedMany =
    {
        "{S} rose {side} {motion}, and the benches moved: {moved} were seen to listen.",
        "{S} spoke {side} {motion} to a full chamber, and by the end {moved} had been won over.",
        "{S} took the floor {side} {motion} and held it: {moved} came over.",
        "It was a speech the chamber will remember. {S} spoke {side} {motion}, and {moved} turned in their seats.",
        "{S} spoke {side} {motion}; heads nodded along the benches, and {moved} were won.",
        "{S} answered every doubt about {motion} in turn, and {moved} were persuaded.",
    };
    public static readonly string[] MovedOne =
    {
        "{S} spoke {side} {motion}, and {moved} was seen to listen.",
        "{S} rose {side} {motion}. Most of the chamber had made up its mind, but {moved} was won over.",
        "{S} spoke {side} {motion}, and one house came over: {moved}.",
        "A short speech {side} {motion} from {s} turned {moved}, and no one else.",
        "{S} argued {side} {motion} to a thin chamber, and {moved} was persuaded.",
        "{S} spoke {side} {motion}, and caught the ear of {moved}.",
    };
    public static readonly string[] MovedNone =
    {
        "{S} spoke well {side} {motion}, but every house had made up its mind already.",
        "{S} rose {side} {motion} to polite attention; no house was moved.",
        "{S} spoke {side} {motion}. The chamber listened, and nobody changed sides.",
        "A fine speech {side} {motion} from {s}, to benches whose minds were made up.",
        "{S} spoke {side} {motion}, and the count stands where it stood.",
        "{S} argued {side} {motion}; the houses heard it out, and stayed where they were.",
    };
    public static readonly string[] Answered =
    {
        "{S} spoke {side} {motion}, and {rival} answered, the better heard of the two; the benches did not move.",
        "{S} rose {side} {motion}; {rival} rose after, and the chamber went with the answer: no house was moved.",
        "{rival} answered {s} on {motion} point by point, and the speech moved no one.",
        "{S} spoke {side} {motion}, but {rival} had the last word, and the better one.",
        "The chamber heard {s} speak {side} {motion}, then heard {rival}, and was moved by neither.",
        "{S} spoke {side} {motion}; {rival} answered, and the benches stayed as they were.",
    };
    /// <summary>The pool for a speech's outcome.</summary>
    public static string[] Pool(int shift, int moved, Character? rival) => shift == 0 && rival != null ? Answered : moved >= 2 ? MovedMany : moved == 1 ? MovedOne : MovedNone;
    /// <summary>Which line of the pool: a hash of the motion, the speaker and the year, so a speech is told the same way after a load.</summary>
    private static int Pick(World w, Motion m, Character speaker) => (int)(Presentation.FaceCast.Hash(m.Id + "|" + speaker.Id + "|" + w.Turn) % 6);
    public static string Said(string[] pool, int pick, string speakerStart, string speakerMid, int side, string motion, string rival, string moved) =>
        pool[pick % pool.Length].Replace("{S}", speakerStart).Replace("{s}", speakerMid).Replace("{side}", side > 0 ? "for" : "against").Replace("{motion}", motion).Replace("{rival}", rival).Replace("{moved}", moved);

    /// <summary>The words of a speech (round 3), by what the motion is and the side it is spoken on: a hash of the motion and the house, so a
    /// speech is quoted the same way in the alert, the chronicle and the year's card. {target} is the house the motion names.</summary>
    public static string Words(World w, Motion m, string houseId, int side)
    {
        var pool = WordsFor(w, m, side);
        string target = w.House(m.TargetId)?.Name ?? "the house it names";
        return pool[(int)(Presentation.FaceCast.Hash(m.Id + "|" + houseId + "|words") % (uint)pool.Length)].Replace("{target}", target);
    }

    /// <summary>Words as the one who spoke them said them: "“The case is plain,” you told the chamber."</summary>
    public static string Quoted(string words, string who)
    {
        string said = words.EndsWith('.') ? words[..^1] + "," : words;
        return $"“{said}” {who} told the chamber.";
    }

    /// <summary>The pool of a speech's words, by the motion's kind and the side: a rank for a house (the first of the Republic apart), a
    /// blow at a house, a war, a peace, a grant of power or a command, a law, and the rest.</summary>
    public static string[] WordsFor(World w, Motion m, int side)
    {
        bool top = m.Kind == "elevation" && Progression.Title.RankOf(m.TitleId) >= AmbitionSystem.FirstCitizenRank;
        return m.Kind switch
        {
            "elevation" when top => side > 0 ? FirstCitizenFor : FirstCitizenAgainst,
            "elevation" or "recognition" => side > 0 ? RankFor : RankAgainst,
            "censure" or "embargo" or "breakup" or "recall" or SenateSystem.RecallConsulKind => side > 0 ? StrikeFor : StrikeAgainst,
            "foreign_war" or "reconquest" => side > 0 ? WarFor : WarAgainst,
            "peace" or "foreign_peace" => side > 0 ? PeaceFor : PeaceAgainst,
            "commission" or "triumph" or "emergency" or "for_life" or TriumphSystem.LeaveKind or ChargeSystem.HomeKind => side > 0 ? PowersFor : PowersAgainst,
            "act" or "annul" or "levy" or "relief" or "rescue" or "petition" or SenateSystem.LiftKind => side > 0 ? LawFor : LawAgainst,
            _ => side > 0 ? PlainFor : PlainAgainst,
        };
    }

    public static readonly string[] FirstCitizenFor =
    {
        "{target} has carried the Reach's fleets and its debts. Let the roll say what everyone in this chamber already knows.",
        "A republic may honour its best house without kneeling to it. I trust this chamber to know the difference.",
        "Somebody will be first. Better a house that has earned it than one that means to take it.",
        "The rank asks a great deal of the house that holds it. {target} has given more.",
    };
    public static readonly string[] FirstCitizenAgainst =
    {
        "Every republic that has fallen to one ruler fell to a general first. I do not mean to watch ours learn it.",
        "The old kings left us a Senate and no king. Let us not make one tonight and call it a rank.",
        "No house in this chamber is first. That was the whole point of the chamber.",
        "{target} has served the Reach well. That is a reason to thank it, not to put it above us.",
    };
    public static readonly string[] RankFor =
    {
        "{target} has the worlds and the name for it. The roll should catch up.",
        "I have watched {target} earn this for years. Vote it through.",
        "Rank is this chamber's to give. Give it where it has been earned.",
    };
    public static readonly string[] RankAgainst =
    {
        "A rank is earned slowly. {target} is in a hurry.",
        "Raise every house that asks, and the roll means nothing.",
        "I would see {target} raised in time. Not this year.",
    };
    public static readonly string[] StrikeFor =
    {
        "A house that breaks the Reach's peace answers to the Reach. That is what this chamber is for.",
        "{target} has had every warning. This is the last.",
        "If we let this pass, every house will know the price of doing it again: nothing.",
    };
    public static readonly string[] StrikeAgainst =
    {
        "A censure is a blade. Draw it for every quarrel and it is blunt when we need it.",
        "Today it is {target}. Ask yourselves whose name is on the next motion.",
        "This is a quarrel between two houses. The chamber should not be anyone's second.",
    };
    public static readonly string[] WarFor =
    {
        "They have taken our ships and laughed at our letters. Let them read this one.",
        "A frontier that is not held is a frontier that moves.",
        "We can fight them on their lanes this year or on ours the next.",
    };
    public static readonly string[] WarAgainst =
    {
        "War is cheap in this chamber. It is paid for on the lanes.",
        "Count the hulls before you count the glory.",
        "Every house that votes for this should say how many of its own ships it will send.",
    };
    public static readonly string[] PeaceFor =
    {
        "We have proved what we came to prove. Let the yards build for trade again.",
        "The dead do not vote. If they did, they would vote for this.",
        "A peace is not a defeat. It is the end of paying for one.",
    };
    public static readonly string[] PeaceAgainst =
    {
        "A peace signed now is a war put off for our children to fight.",
        "They will sign anything this year, and keep none of it the next.",
        "We are winning. Let us finish it, so nobody has to begin it again.",
    };
    public static readonly string[] PowersFor =
    {
        "Give the work to the one who can do it, and judge them by it after.",
        "The Reach asked for a steady hand. Here is one.",
        "We can debate it until the danger is past, or we can vote.",
    };
    public static readonly string[] PowersAgainst =
    {
        "Powers given in a crisis are hard to take back when it ends.",
        "I have nothing against the one it names. I have a great deal against the habit.",
        "The chamber gives too easily what it cannot recall.",
    };
    public static readonly string[] LawFor =
    {
        "Every house in this room will be glad of this law the day it needs it.",
        "The law as it stands serves the few who wrote it. This serves the Reach.",
        "It is a small change on paper. It will not be small on the worlds.",
    };
    public static readonly string[] LawAgainst =
    {
        "The law is good enough as it stands. Most of us have done well under it.",
        "Read the third clause again, and ask who wrote it.",
        "A law made in a hurry is mended at leisure, and at great cost.",
    };
    public static readonly string[] PlainFor =
    {
        "The case is plain, and I will not keep the chamber long. Vote for it.",
        "I have read it twice. It is sound.",
        "Nobody has said a word against it that survives a second reading.",
    };
    public static readonly string[] PlainAgainst =
    {
        "Look at who gains by it, and vote accordingly.",
        "It sounds well. So did the last one.",
        "If it is so good, why is it in such a hurry?",
    };

    /// <summary>What the player's speech on a motion did, said at its count (C-15): "Your speech turned House Cask"; "House Vey heard your
    /// speech and voted the other way all the same"; "Your speech moved no house". "" where the player's house did not speak to it.</summary>
    public static string AtTheCount(World w, Motion m, string mine)
    {
        if (!w.WorldCounters.ContainsKey(SpokeKey(m.Id, mine))) return "";
        int side = Math.Sign(w.Counter(SideKey(m.Id, mine)));
        var heard = m.Speech.Where(kv => side == 0 || Math.Sign(kv.Value) == side).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToList();
        if (heard.Count == 0) return "Your speech moved no house.";
        var turned = heard.Where(id => m.Votes.GetValueOrDefault(id) == Math.Sign(m.Speech[id])).Select(id => w.House(id)?.Name ?? id).ToList();
        var not = heard.Where(id => m.Votes.GetValueOrDefault(id) != Math.Sign(m.Speech[id])).Select(id => w.House(id)?.Name ?? id).ToList();
        return (turned.Count > 0 ? $"Your speech turned {SenateSystem.AndList(turned)}." : "") + (not.Count > 0 ? $"{(turned.Count > 0 ? " " : "")}{SenateSystem.AndList(not)} heard your speech and voted the other way all the same." : "");
    }
}
