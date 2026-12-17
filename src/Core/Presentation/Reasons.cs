using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The biggest recorded reason between someone and the head, as a short clause that follows their name (the persona loop, round 2,
/// B-08: "where a moment or report concerns someone with a recorded reason, print the biggest reason in words: 'Quintus Harker, whom you
/// convicted in year 8'; 'Vibia Severin, who called you a clerk's child, commands their line'"). Read from what the Relations tab reads:
/// the regard book's notes both ways and the deeds kept under them, a verdict the head gave, and the friends and enemies of the head's
/// life. <see cref="Station"/> says who someone is to a person the player cares about ("the Emperor's husband"). Beside RegardWhy, which
/// gives every reason as a line of a breakdown; this gives the one that matters as words in a sentence. Read only; no dice.
/// </summary>
public static class Reasons
{
    /// <summary>The clause, without its comma: "whom you convicted in year 8", "who called you a clerk's child in the hearing of the
    /// Senate's ushers, in year 4", "who took up Valerian Severin's quarrel with you". "" when nothing between them is recorded.</summary>
    /// <param name="grievance">Only what <paramref name="who"/> holds against the head: their own slights of the head are left out, so a reason
    /// for a deed of theirs is never their own insult (the persona loop, round 3: the war's stated reason "was the rival's own insult at the
    /// baths").</param>
    public static string Clause(World w, Character who, Character head, ContentDatabase? content = null, bool grievance = false)
    {
        if (who.Id == head.Id) return "";
        // a verdict the head gave against them, or one they gave against the head: the record of the court outweighs a regard
        var judged = w.Indictments.LastOrDefault(c => c.AccusedId == who.Id && c.JudgeId == head.Id && c.Outcome == LadderSystem.Proved);
        if (judged != null) return $"whom you convicted in year {Year(judged)}";
        var judgedYou = w.Indictments.LastOrDefault(c => c.AccusedId == head.Id && c.JudgeId == who.Id && c.Outcome == LadderSystem.Proved);
        if (judgedYou != null) return $"who convicted you in year {Year(judgedYou)}";
        // the weightiest note, theirs of you first, then yours of them (a slight you suffered is kept on both sides)
        var notes = RegardBook.Notes(w, who.Id, head.Id).Where(n => n.Cause != RegardBook.Earlier).Select(n => (n, theirs: true))
            .Concat(RegardBook.Notes(w, head.Id, who.Id).Where(n => n.Cause != RegardBook.Earlier && n.Cause is RegardBook.Slight or RegardBook.Report or RegardBook.Start).Select(n => (n, theirs: false)))
            .Where(x => Math.Abs(x.n.Amount) >= 5 || x.n.Deeds is { Count: > 0 })
            .Where(x => !grievance || !(x.n.Cause == RegardBook.Slight && x.n.Detail == who.Id))
            .OrderByDescending(x => Math.Abs(x.n.Amount) + (x.n.Deeds is { Count: > 0 } ? 5 : 0)).ThenBy(x => x.theirs ? 0 : 1).ThenByDescending(x => x.n.Turn).ToList();
        foreach (var (n, theirs) in notes)
            if (Of(w, n, who, head, theirs, content) is { Length: > 0 } said) return said;
        // the friends and enemies of the head's own life (docs/LIFE.md)
        if (head.Life != null && head.Life.Enemies.TryGetValue(who.Id, out int hated)) return $"your enemy since year {hated}";
        if (head.Life != null && head.Life.Friends.TryGetValue(who.Id, out int since)) return $"your friend since year {since}";
        return "";
    }

    /// <summary>Someone named with the clause, for a sentence: "Quintus Harker, whom you convicted in year 8," (with the closing comma
    /// when <paramref name="more"/> follows), or the name alone where nothing is recorded.</summary>
    public static string Named(World w, Character who, Character head, bool more = true, ContentDatabase? content = null) =>
        Clause(w, who, head, content) is { Length: > 0 } c ? $"{who.Name}, {c}{(more ? "," : "")}" : who.Name;

    /// <summary>Who someone is to the head, as a sentence of its own (the persona loop, round 2, B-10: "my sworn man Oren is the defendant, and
    /// the card does not say so"): sworn to you, your kin, of your own house, or the biggest recorded reason between you ("Marcus Vey called you
    /// a clerk's child, in year 4."). "" for one the head has never had to do with.</summary>
    public static string Sentence(World w, Character who, Character head, ContentDatabase? content = null)
    {
        if (who.Id == head.Id) return "";
        string first = who.Name.Split(' ')[0];
        if (w.GetRelationship(who.Id, head.Id)?.Bond == BondType.Sworn || w.GetRelationship(head.Id, who.Id)?.Bond == BondType.Sworn) return $"{first} is sworn to you.";
        if (Kinship.Of(w, head, who) is { Length: > 0 } kin && kin.StartsWith("your ", StringComparison.Ordinal)) return $"{first} is {kin}.";
        string c = Clause(w, who, head, content);
        if (c.Length == 0) return who.HouseId == head.HouseId ? $"{first} is of your own house." : "";
        if (c.StartsWith("who ", StringComparison.Ordinal)) return $"{who.Name} {c[4..]}.";
        if (c.StartsWith("whom you ", StringComparison.Ordinal)) { string rest = c["whom you ".Length..]; int sp = rest.IndexOf(' '); return sp < 0 ? $"You {rest} {who.Name}." : $"You {rest[..sp]} {who.Name}{rest[sp..]}."; }
        if (c.StartsWith("whose ", StringComparison.Ordinal)) return $"{who.Name}'s {c[6..]}.";
        if (c.StartsWith("to whom you ", StringComparison.Ordinal)) { string rest = c["to whom you ".Length..]; int sp = rest.IndexOf(' '); return sp < 0 ? $"You {rest} to {who.Name}." : $"You {rest[..sp]}{rest[sp..]} to {who.Name}."; }
        if (c.StartsWith("of a house with blood", StringComparison.Ordinal)) return $"There is blood between {who.Name}'s house and yours.";
        if (c.StartsWith("your ", StringComparison.Ordinal)) return $"{who.Name} has been {c}.";
        return $"{who.Name}: {c}.";
    }

    /// <summary>Why someone thinks ill of the head, as a clause that stands as the reason for a deed of theirs (the persona loop, round 2,
    /// B-08: the war declared "still gives the cause as 'Marcella Severin thinks ill of you (−28)'"): "Marcella Severin took up Valerian
    /// Severin's quarrel with you", "you convicted Quintus Harker in year 8", "Vibia Severin, whose gift you sent back in year 3, thinks ill
    /// of you". No figure: the figure is the Relations tab's.</summary>
    public static string IllOfYou(World w, Character who, Character head, ContentDatabase? content = null)
    {
        string c = Clause(w, who, head, content, grievance: true);
        // nothing held against the head but the slights they dealt the head: said as theirs, with no reason (round 3)
        if (c.Length == 0 && OwnSlights(w, who, head) is { Times: > 0 } own)
            return $"{who.Name} has slighted you {(own.Times == 1 ? "once" : own.Times == 2 ? "twice" : Counted.Word(own.Times) + " times")}, and has never once said why";
        if (c.StartsWith("who ", StringComparison.Ordinal) && !c.StartsWith("who has ", StringComparison.Ordinal)) return $"{who.Name} {c[4..]}";
        if (c.StartsWith("whom you ", StringComparison.Ordinal))
        {
            string rest = c["whom you ".Length..]; int sp = rest.IndexOf(' ');
            return sp < 0 ? $"you {rest} {who.Name}" : $"you {rest[..sp]} {who.Name}{rest[sp..]}";
        }
        if (c.StartsWith("your enemy since ", StringComparison.Ordinal)) return $"{who.Name} has been {c}";
        return c.Length > 0 ? $"{who.Name}, {c}, thinks ill of you" : $"{who.Name} thinks ill of you";
    }

    /// <summary>The note of the slights <paramref name="who"/> dealt the head, as kept on their side, or null.</summary>
    public static RegardNote? OwnSlights(World w, Character who, Character head) =>
        RegardBook.Notes(w, who.Id, head.Id).FirstOrDefault(n => n.Cause == RegardBook.Slight && n.Detail == who.Id);

    /// <summary>Who someone is to a person the player cares about, in a few words: "the Emperor's husband", "the Emperor's heir", "a
    /// sitting consul", "head of House Vey"; "" for nobody in particular.</summary>
    public static string Station(World w, Character c)
    {
        if (ThroneSystem.Emperor(w) is { } throne && throne.HeadId is { Length: > 0 } eid && w.Char(eid) is { Alive: true } emperor && emperor.Id != c.Id)
        {
            string title = emperor.Sex == "female" ? "the Empress" : "the Emperor";
            if (w.MarriageOf(emperor.Id)?.Has(c.Id) == true) return $"{title}'s {(c.Sex == "female" ? "wife" : c.Sex == "male" ? "husband" : "spouse")}";
            if (DynastySystem.FindHeir(w, emperor)?.Id == c.Id) return $"{title}'s heir";
        }
        if (ThroneSystem.Emperor(w) is { } t2 && t2.HeadId == c.Id && c.Alive) return c.Sex == "female" ? "the Empress" : "the Emperor";
        if (w.Offices.Any(o => o.CharacterId == c.Id && o.OfficeId.StartsWith("consul", StringComparison.Ordinal))) return "a sitting consul";
        return "";
    }

    private static int Year(Indictment c) => c.HeardTurn > 0 ? c.HeardTurn : c.Turn;

    /// <summary>A start's words for an opening regard (B-17) in brief, for a reason said in passing: the first clause of them, without its
    /// stop ("Her father lost the Lion's March to you in the Senate thirty years ago, and her house has waited ..." is "Her father lost the
    /// Lion's March to you in the Senate thirty years ago"). The whole is said where the regard is broken down (<see cref="RegardWhy"/>).</summary>
    public static string Brief(string why)
    {
        int cut = why.Length;
        foreach (var stop in new[] { ", and ", "; ", ". ", ": " }) { int at = why.IndexOf(stop, StringComparison.Ordinal); if (at > 0 && at < cut) cut = at; }
        return why[..cut].TrimEnd('.', ' ');
    }

    /// <summary>One note as a clause about <paramref name="who"/>; <paramref name="theirs"/> is a note of what they think of the head.</summary>
    private static string Of(World w, RegardNote n, Character who, Character head, bool theirs, ContentDatabase? content)
    {
        string when = n.Turn > 0 ? $" in year {n.Turn}" : "", his = Pronoun.His(who);
        // a deed told one by one: the latest, in its own words, turned to follow the name
        if (n.Deeds is { Count: > 0 } deeds)
        {
            var d = deeds[^1];
            string deed = RegardDeeds.Deed(d.Text);   // the deed, without the words that went with it
            if (deed.StartsWith(who.Name + " ", StringComparison.Ordinal)) return $"who {deed[(who.Name.Length + 1)..]}, in year {d.Turn}";
            if (d.Text.StartsWith("You ", StringComparison.Ordinal) && n.Cause == RegardBook.Slight) return $"whom you slighted in year {d.Turn}";
            if (d.Text.StartsWith("You ", StringComparison.Ordinal) && n.Cause == RegardBook.Visit) return $"whom you visited in year {d.Turn}";
        }
        if (!theirs && n.Cause != RegardBook.Start) return "";
        bool ill = n.Amount < 0;
        switch (n.Cause)
        {
            case RegardBook.Start:
                if (n.Detail.Length == 0) return "";
                // the start's words in brief, the first clause of them: the whole is said once, on the regard's breakdown (round 4,
                // veteran R2: "whose father lost the Lion's March to you ..., and her house has waited for yours to stumble ever since,
                // head of House Oriel")
                string brief = Brief(n.Detail);
                foreach (var (word, by) in new[] { ("He ", "who "), ("She ", "who "), ("They ", "who "), ("His ", "whose "), ("Her ", "whose "), ("Their ", "whose ") })
                    if (brief.StartsWith(word, StringComparison.Ordinal)) return by + brief[word.Length..];
                return ill ? "who has thought ill of you since before your story began" : "who has thought well of you since before your story began";
            case RegardBook.Inherited:
                // handed down with your house: their quarrel, or their good opinion, was of the head before you (the Old Lion playthrough)
                return w.Char(n.Detail) is not { } old ? ""
                    : old.HouseId == head.HouseId ? (ill ? $"whose quarrel with {old.Name} passed to you with the house" : $"who thought well of {old.Name}, and so of you")
                    : ill ? $"who took up {old.Name}'s quarrel with you" : $"who took up {old.Name}'s good opinion of you";
            case RegardBook.Report:
                // a report the head answered about them, by what it was (the persona playtest, round 2, S-log XXI: "neither card says I
                // convicted him twelve years ago")
                if (n.Detail == "the_great_trial") return ill ? $"whom you prosecuted{when}" : $"whose trial you heard{when}";
                if (n.Detail == "first_case") return $"whose case you heard{when}";
                if (n.Detail is "the_whip" or "an_invitation_to_the_benches") return ill ? $"whose whip you showed the door{when}" : $"whose whip you took{when}";
                if (n.Detail is "a_gift_to_mend_a_quarrel" or "a_gift_that_asks_a_favour") return ill ? $"whose gift you sent back{when}" : $"whose gift you took{when}";
                return content?.Text(n.Detail)?.Title is { Length: > 0 } title && !title.Contains('{') ? $"who has not forgotten “{title}”{when}" : "";
            case RegardBook.Charge: return ill ? $"whose house yours brought to court{when}" : "";
            case RegardBook.Suit: return $"whose house met yours in court{when}";
            case RegardBook.Censure: return ill ? $"whose house you moved against in the Senate{when}" : "";
            case RegardBook.Whip: return ill ? $"whom you whipped against {his} own vote{when}" : "";
            case RegardBook.Vote: return ill ? $"who has not forgotten how you voted{when}" : $"who liked how you voted{when}";
            case RegardBook.Election: return ill ? $"who stood against you at the count{when}" : "";
            case RegardBook.War: return ill ? "whose house fought yours" : "";
            case RegardBook.Feud: return "of a house with blood between it and yours";
            case RegardBook.Risen: return "who resents your house's rise";
            case RegardBook.Threat: return n.Detail == DealingsSystem.DefiedDetail ? $"who had warned you off voting against {his} motion, and saw you do it{when}"
                : n.Detail == DealingsSystem.ClientDetail ? $"whose client you threatened{when}" : $"whom you threatened{when}";
            // their regard moves with a favour your house owed them: one asked with a gift, kept with a vote, or paid (the playtest of 2026-12,
            // newcomer I22: "who owes your house a favour in year 3" of one the house owed, and had paid)
            case RegardBook.Favour: return ill ? $"who is owed a favour you did not keep{when}" : $"to whom your house owed a favour{when}";
            case RegardBook.Pledge or RegardBook.Word: return ill ? $"who has not forgotten a word of yours that was not kept{when}" : $"to whom you kept your word{when}";
            case RegardBook.Marriage: return "whose house is bound to yours by a marriage";
            case RegardBook.Courtship: return ill ? $"whose offer of a match was turned down{when}" : "";
            case RegardBook.Bench: return ill ? $"whom you crossed on the bench{when}" : $"who sits with you on the bench";
            case RegardBook.Gift or RegardBook.Purse: return ill ? $"whose gift went back{when}" : $"who took your gift{when}";
            default: return "";
        }
    }
}
