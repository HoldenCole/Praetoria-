using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The short word beside a figure (the persona playtest, wish 11, P4: "a column of +2 −1 +4 +4 with icons only"; CK3 always puts the word
/// next to the icon). A figure the player is shown with a glyph also carries a word or two in small muted letters beside it ("+12
/// legitimacy", "2 influence", "−300 credits"); the tooltip stays and says the whole of it. One table of words for every screen, so a
/// store reads the same on the top bar, a plate's cost, an answer's chips and a background card (docs/VISUAL_SYSTEM.md, "A word beside
/// every figure"). Read only.
/// </summary>
public static class FigureWords
{
    /// <summary>The word for a store, a pool, a standing or a skill, by its key or by the glyph the screens draw it with ("credits",
    /// "public-speaker", "rare_earths", "tactics"); the count nouns in the singular when the figure is one ("1 agent", "2 agents"). Empty
    /// for a glyph that names nothing counted (a padlock, an hourglass).</summary>
    public static string Of(string keyOrGlyph, string figure = "")
    {
        bool one = IsOne(figure);
        return keyOrGlyph switch
        {
            Resource.Credits or Resource.Coin or "receive-money" => one ? "credit" : "credits",
            Resource.Materials => Resource.Label(Resource.Materials), Resource.Manpower => Resource.Label(Resource.Manpower),
            Resource.Exotics => Resource.Label(Resource.Exotics), Resource.Helium3 => Resource.Label(Resource.Helium3),
            Resource.RareEarths => Resource.Label(Resource.RareEarths), Resource.Isotopes => Resource.Label(Resource.Isotopes),
            Resource.Influence or "laurels" => "clout",
            "public-speaker" or "influence_pool" or "pool:" + Pool.Influence => "influence",
            "scroll-quill" or "treasury_pool" or Pool.Treasury or "pool:" + Pool.Treasury => one ? "action" : "actions",
            "cowled" or "agents_pool" or Pool.Agents or "pool:" + Pool.Agents => one ? "agent" : "agents",
            "swap-bag" or "coins-pile" or "purse" => "purse",
            "legitimacy" => "legitimacy",
            "brain" or "stress" => "strain",
            "heart-organ" or "health" => "health",
            "sprout" or "prosperity" => "prosperity",
            "population" => "citizens",
            "money-stack" or "wealth" => "wealth",
            "fleet" or "ship" => one ? "hull" : "hulls",
            "ringed-planet" or "world" => one ? "world" : "worlds",
            "planet" or "province" => one ? "province" : "provinces",
            "vote" => one ? "vote" : "votes",
            "tied-scroll" or "trust" => "trust",
            "threat" or "lawlessness" => "lawlessness",
            "flying-flag" => "allegiance",
            "rally-the-troops" or "loyalty" => "loyalty",
            "open-book" => one ? "mark" : "marks",
            _ when Skills.Contains(keyOrGlyph) => keyOrGlyph,
            _ => "",
        };
    }

    /// <summary>The word beside an effect chip (an answer's stakes, what came of it): "credits", "influence", "legitimacy", "tactics",
    /// "trust", "loyalty", the estate's name; empty where the chip's figure is a word already ("Step up", "War", "Weds", "Claim").</summary>
    public static string Of(StakeItem it)
    {
        if (!Numeric(it.Figure)) return "";
        string kind = it.Kind; int colon = kind.IndexOf(':'); string head = colon < 0 ? kind : kind[..colon], tail = colon < 0 ? "" : kind[(colon + 1)..];
        switch (head)
        {
            case "resource": return Of(tail, it.Figure);
            case "pool": return Of("pool:" + tail, it.Figure);
            case "skill": return tail.Replace('_', ' ');
            case "learning": return "learning in " + tail.Replace('_', ' ');
            case "allegiance": return "allegiance";
            case "estate": return EstateWord(it);
            case "loyalty": return "loyalty";
            case "lawlessness": return "lawlessness";
            case "goodwill": case "unrest": case "corruption": return head;   // the realm's slow counters (the card audit of 2026-12-17)
            case "regard": case "regard_of": return "regard";
            case "nation":   // "+12 with the Veyran Regency": whose regard it is, as an estate's chip says it
            { int at = it.Words.IndexOf(" thinks ", StringComparison.Ordinal); string who = at > 0 ? it.Words[..at] : "them"; return "with " + (who.StartsWith("The ", StringComparison.Ordinal) ? "the " + who[4..] : who); }
            case "up_muster": return Of("fleet", it.Figure);   // the Seventh Fleet (the great turns)
            case "warmth": return "warmth";
            case "venture": return "a year";
            case "front": return tail == "power" ? "power in battle" : tail == "risk" ? "risk of dying in battle" : "";
            case "legitimacy" when tail.Length > 0:   // another house's ("legitimacy:house_x"): the chip names whose, as its words do
                return it.Words.EndsWith(" " + it.Figure, StringComparison.Ordinal) ? it.Words[..^(it.Figure.Length + 1)] : "legitimacy";
            case "purse": case "legitimacy": case "stress": case "health": case "trust": case "world": case "province":
                return Of(head, it.Figure);
        }
        // a kind this table does not know: the chip's own words less its figure ("Lawlessness in the Verge +2" says "lawlessness in the verge")
        string w = it.Words.Replace(it.Figure, "").Trim().TrimEnd(':', ',').Trim();
        return w.Length is > 0 and <= 24 ? char.ToLowerInvariant(w[0]) + w[1..] : "";
    }

    /// <summary>An estate's chip says whose regard it is: "+2 with the commons", not "+2 commons", which reads as two more of them
    /// (docs/PERSONA_PLAYTEST.md, round 1, A-09: "+2 magistrates").</summary>
    private static string EstateWord(StakeItem it)
    {
        string w = it.Words.EndsWith(" " + it.Figure, StringComparison.Ordinal) ? it.Words[..^(it.Figure.Length + 1)] : it.Words;
        if (w.StartsWith("The ", StringComparison.Ordinal) || w.StartsWith("the ", StringComparison.Ordinal)) w = w[4..];
        return "with the " + w.ToLowerInvariant();
    }

    /// <summary>A figure that is a number, signed or not, with its thousands and an optional per cent: "+12", "−1,200", "3", "+10%".</summary>
    public static bool Numeric(string figure)
    {
        if (string.IsNullOrWhiteSpace(figure)) return false;
        string f = figure.Trim().TrimStart('+', '−', '-', '×').TrimEnd('%');
        return f.Length > 0 && f.All(ch => char.IsDigit(ch) || ch is ',' or '.');
    }

    /// <summary>The figure and its word, as a plate's cost or a line says it: "2 influence", "−300 credits", "12 manpower a year". A figure
    /// followed by words of its own takes the word after its number ("12 a year" with manpower reads "12 manpower a year"); a figure with
    /// no number, or a glyph with no word, is given back as it was.</summary>
    public static string With(string keyOrGlyph, string figure)
    {
        if (string.IsNullOrWhiteSpace(figure)) return figure;
        int cut = figure.IndexOf(' '); string number = cut < 0 ? figure : figure[..cut], rest = cut < 0 ? "" : figure[cut..];
        if (!Numeric(number)) return figure;
        string word = CostWord(keyOrGlyph, number);
        return word.Length == 0 || rest.TrimStart().StartsWith(word, StringComparison.Ordinal) || rest.TrimStart().StartsWith(Of(keyOrGlyph, number), StringComparison.Ordinal) ? figure : number + " " + word + rest;
    }
    /// <summary>The word after a cost's number: the store it counts, and for the bag of the head's own purse where it is paid from ("300
    /// from the purse", not "300 purse").</summary>
    public static string CostWord(string keyOrGlyph, string number) => keyOrGlyph is "swap-bag" or "purse" ? "from the purse" : Of(keyOrGlyph, number);

    private static bool IsOne(string figure) => figure.Trim().TrimStart('+', '−', '-') == "1";
    private static readonly HashSet<string> Skills = new(StringComparer.Ordinal)
        { "tactics", "gunnery", "leadership", "logistics", "discipline", "law", "oratory", "diplomacy", "charisma", "intrigue", "administration", "economics", "engineering" };
}
