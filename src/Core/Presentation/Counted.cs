namespace Praetoria.Core;

/// <summary>A number and what it counts, said as a person would say it: "1 hull", "4 hulls", and never the plural in brackets. Everything the game
/// writes for the player that counts something goes through here (docs/WEB_CLIENT.md, "Words"). A method for each thing counted, so
/// that a line built inside a quoted attribute of a page needs no quotation marks of its own.</summary>
public static class Counted
{
    /// <summary>A figure as it is written for the reader, with a true minus sign when it is below nothing: "−40", "0", "15".</summary>
    public static string Figure(long n) => n < 0 ? "−" + (-n) : n.ToString();
    /// <summary>A change with its sign, the true minus below nought: "+5", "−5", "0" (docs/PERSONA_PLAYTEST.md, round 1, A-02: a hyphen stood
    /// for the minus in about forty lines).</summary>
    public static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    public static string Signed(long n) => n > 0 ? "+" + n : Figure(n);
    /// <summary>A name lowered for the middle of a sentence: "The Citizenship of the Reach" reads "the citizenship of the Reach",
    /// "Citizenship for the whole Reach" reads "citizenship for the whole Reach". The setting's proper nouns keep their capital.</summary>
    public static string Lower(string name) => string.Join(' ', name.Split(' ').Select(w => Proper.Contains(w.TrimEnd(',', '.', ':', ';', ')')) ? w : w.ToLowerInvariant()));
    private static readonly HashSet<string> Proper = new(StringComparer.Ordinal) { "Reach", "Reach's", "Senate", "Senate's", "Republic", "Republic's", "Imperium", "Imperium's" };
    /// <summary>"the" before a name in the middle of a sentence, unless the name carries its own: "the Anvil belt", but "The Kilns belt",
    /// never "the The Kilns belt" (docs/PERSONA_PLAYTEST.md, round 1, A-06).</summary>
    public static string The(string name) => name.StartsWith("The ", StringComparison.Ordinal) ? name : "the " + name;
    /// <summary>A line ended with one full stop: "It is done." from "It is done" or "It is done.", never "It is done.." (the persona loop,
    /// round 2, A-10 and A-11: lines of the brief and the chronicle with none, a tooltip with two).</summary>
    public static string Stop(string line)
    {
        string t = line.TrimEnd(); if (t.Length == 0) return t;
        char last = t[^1]; if (last is '.' or '!' or '?' or ':') return t;
        if (last is '\u201d' or '"' or ')' && t.Length > 1 && t[^2] is '.' or '!' or '?') return t;
        return t + ".";
    }
    /// <summary>A name that carries its own "The" in the middle of a sentence, the article lowered and kept: "the Vashti Khanates", so a
    /// title made from it reads "The Host of the Vashti Khanates", never "The Host of Vashti Khanates" (the persona loop, round 2, A-08).</summary>
    public static string Mid(string name) => name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name[4..] : name;
    /// <summary>A name after a possessive ("its", "your", "House Oriel's"), its own "the" dropped: "its Patronage Office", never "its the
    /// Patronage Office"; "your Orbital Ring", never "your The Orbital Ring" (the persona loop, round 2, A-06).</summary>
    public static string Bare(string name) => name.StartsWith("The ", StringComparison.Ordinal) || name.StartsWith("the ", StringComparison.Ordinal) ? name[4..] : name;
    /// <summary>A name made possessive: "House Oriel's", "House Graves's", but "The Vashti Khanates'" and "The Lawless'" for a name that is a
    /// plural of its own, a "The" before a name ending in s (docs/PERSONA_PLAYTEST.md, round 1, A-09: "The Vashti Khanates's 5").</summary>
    public static string Whose(string name) => name.StartsWith("The ", StringComparison.Ordinal) && name.EndsWith("s", StringComparison.Ordinal) ? name + "'" : name + "'s";
    /// <summary>"was", or "were" after a name that is a plural of its own: "The Greywater Raiders were destroyed", "The Lion's Fleet was".</summary>
    public static string Was(string name) => name.StartsWith("The ", StringComparison.Ordinal) && name.EndsWith("s", StringComparison.Ordinal) || name.EndsWith("Raiders", StringComparison.Ordinal) ? "were" : "was";
    /// <summary>A name with its article, "a" or "an" by how it sounds: "an insurance house", "a shipyard", "an heir", "a union" (docs/PERSONA_PLAYTEST.md,
    /// round 1, A-05: "founds a insurance house").</summary>
    public static string A(string noun) => noun.Length == 0 ? noun : (An(noun) ? "an " : "a ") + noun;
    /// <summary>The same to open a sentence: "An enrichment concern", "A shipyard".</summary>
    public static string ACap(string noun) => noun.Length == 0 ? noun : (An(noun) ? "An " : "A ") + noun;
    /// <summary>Whether a word takes "an": a vowel sound, so a silent h ("an heir", "an hour", "an honour") but not a u or o said
    /// as y or w ("a union", "a usurer", "a one-off").</summary>
    public static bool An(string noun)
    {
        string l = noun.TrimStart().ToLowerInvariant(); if (l.Length == 0) return false;
        foreach (var h in new[] { "heir", "hour", "honour", "honest" }) if (l.StartsWith(h, StringComparison.Ordinal)) return true;
        foreach (var y in new[] { "uni", "use", "usu", "usur", "ure", "uti", "one", "once", "eu", "ewe" }) if (l.StartsWith(y, StringComparison.Ordinal)) return false;
        return "aeiou".IndexOf(l[0]) >= 0;
    }
    public static string Of(long n, string one) => n == 1 ? $"1 {one}" : $"{Figure(n)} {one}s";
    /// <summary>With a word before the thing: "3 more years", "1 office hull".</summary>
    public static string Of(long n, string before, string one) => n == 1 ? $"1 {before} {one}" : $"{Figure(n)} {before} {one}s";
    public static string Agents(long n) => Of(n, "agent");
    public static string Buildings(long n) => Of(n, "building");
    public static string Claims(long n) => Of(n, "claim");
    public static string Clients(long n) => Of(n, "client");
    public static string Errors(long n) => Of(n, "error");
    public static string Failures(long n) => Of(n, "failure");
    public static string Fleets(long n) => Of(n, "fleet");
    public static string Holdings(long n) => Of(n, "holding");
    public static string Houses(long n) => Of(n, "house");
    public static string Hulls(long n) => Of(n, "hull");
    /// <summary>Hulls lost or taken, with nought said in words: "no hull", "1 hull", "3 hulls" (persona loop, round 1, A-08).</summary>
    public static string HullsLost(long n) => n == 0 ? "no hull" : Hulls(n);
    /// <summary>A bare count after a verb, with nought said in words: "none", "1", "3" ("they lost none").</summary>
    public static string NoneOr(long n) => n == 0 ? "none" : Figure(n);
    /// <summary>A place in a ranking as a figure with its ending: "1st", "3rd", "12th", "22nd".</summary>
    public static string Place(int n) => Figure(n) + (n % 100 is 11 or 12 or 13 ? "th" : Math.Abs(n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    /// <summary>A house's place among the richest, as a sentence says it: "the richest" at the top, never "the 1st richest"; "the 3rd
    /// richest" below it (the QA review of the House window).</summary>
    public static string Richest(int rank) => rank <= 1 ? "the richest" : $"the {Place(rank)} richest";
    public static string Jumps(long n) => Of(n, "jump");
    public static string Lanes(long n) => Of(n, "lane");
    public static string Laws(long n) => Of(n, "law");
    public static string Matters(long n) => Of(n, "matter");
    public static string Motions(long n) => Of(n, "motion");
    public static string Names(long n) => Of(n, "name");
    public static string Nations(long n) => Of(n, "nation");
    public static string Regions(long n) => Of(n, "region");
    public static string Reports(long n) => Of(n, "report");
    public static string Scenarios(long n) => Of(n, "scenario");
    public static string Seats(long n) => Of(n, "seat");
    public static string Seeds(long n) => Of(n, "seed");
    public static string Sites(long n) => Of(n, "site");
    public static string Squadrons(long n) => Of(n, "squadron");
    public static string Starts(long n) => Of(n, "start");
    public static string Stations(long n) => Of(n, "station");
    public static string Successions(long n) => Of(n, "succession");
    public static string Systems(long n) => Of(n, "system");
    public static string Takeovers(long n) => Of(n, "takeover");
    public static string Terms(long n) => Of(n, "term");
    public static string Things(long n) => Of(n, "thing");
    public static string Times(long n) => Of(n, "time");
    public static string Turns(long n) => Of(n, "turn");
    public static string Triumphs(long n) => Of(n, "triumph");
    public static string Ventures(long n) => Of(n, "venture");
    public static string Wars(long n) => Of(n, "war");
    public static string Warnings(long n) => Of(n, "warning");
    public static string Worlds(long n) => Of(n, "world");
    public static string Years(long n) => Of(n, "year");
    // the verb that follows a count agrees with it: "1 seat is counted", "4 seats are counted"
    /// <summary>How often, as a person says it: "never", "once", "twice", then "3 times" (the QA pass of the Dynasty window: "the seat
    /// has passed 1 time", "you have helped 0 times").</summary>
    public static string Often(long n) => n <= 0 ? "never" : n == 1 ? "once" : n == 2 ? "twice" : Times(n);

    public static string Are(long n) => n == 1 ? "is" : "are";
    public static string Were(long n) => n == 1 ? "was" : "were";
    public static string Come(long n) => n == 1 ? "comes" : "come";
    public static string Go(long n) => n == 1 ? "goes" : "go";
    public static string Sail(long n) => n == 1 ? "sails" : "sail";
    public static string Remain(long n) => n == 1 ? "remains" : "remain";
    public static string MoreYears(long n) => Of(n, "more", "year");
    public static string OfficeHulls(long n) => Of(n, "office", "hull");
    public static string OtherWars(long n) => Of(n, "other", "war");
    public static string LesserThings(long n) => Of(n, "lesser", "thing");
    public static string TreasuryActions(long n) => Of(n, "treasury", "action");
    public static string TokenIssues(long n) => Of(n, "token", "issue");

    // ---- a number in words, where the text spells it ("Marcus Vega, sixteen"; "every tenth year"), so that the words are made from the
    // figure and cannot say another (docs/STEAM_REVIEW.md, item 8: the Academy's card said 17 and its text sixteen)
    private static readonly string[] Ones = { "nought", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
    private static readonly string[] Tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
    private static readonly string[] Nths = { "nought", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth",
        "eleventh", "twelfth", "thirteenth", "fourteenth", "fifteenth", "sixteenth", "seventeenth", "eighteenth", "nineteenth" };
    /// <summary>A whole number from nought to a hundred in words, British style: "sixteen", "sixty-eight", "a hundred". Others as figures.</summary>
    public static string Word(int n) => n < 0 || n > 100 ? Figure(n) : n == 100 ? "a hundred" : n < 20 ? Ones[n] : n % 10 == 0 ? Tens[n / 10] : Tens[n / 10] + "-" + Ones[n % 10];
    /// <summary>The same as a place in a series: "first", "tenth", "twenty-first". From a hundred, the figure with its ending ("101st").</summary>
    public static string Nth(int n) => n >= 0 && n < 20 ? Nths[n] : n > 0 && n < 100 && n % 10 == 0 ? Tens[n / 10][..^1] + "ieth" : n > 20 && n < 100 ? Tens[n / 10] + "-" + Nths[n % 10]
        : Figure(n) + (n % 100 is 11 or 12 or 13 ? "th" : Math.Abs(n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
