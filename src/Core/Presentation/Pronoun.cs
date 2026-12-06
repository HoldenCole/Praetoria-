using Praetoria.Core.State;

namespace Praetoria.Core;

/// <summary>The words for a named person by their sex (docs/CONTENT_GUIDE.md, "People"): he or she, him or her, his or her. Only a
/// person whose sex is not known is "they", and then the verb agrees with it ("they are", not "they is").</summary>
public static class Pronoun
{
    private static bool F(Character c) => c.Sex == "female";
    private static bool M(Character c) => c.Sex == "male";
    public static string He(Character c) => F(c) ? "she" : M(c) ? "he" : "they";
    public static string Him(Character c) => F(c) ? "her" : M(c) ? "him" : "them";
    public static string His(Character c) => F(c) ? "her" : M(c) ? "his" : "their";
    /// <summary>"hers" or "his" standing alone ("it is hers"); "theirs" when the sex is not known.</summary>
    public static string Hers(Character c) => F(c) ? "hers" : M(c) ? "his" : "theirs";
    /// <summary>"himself" or "herself" ("answers it himself"); "themselves" when the sex is not known.</summary>
    public static string Himself(Character c) => F(c) ? "herself" : M(c) ? "himself" : "themselves";
    /// <summary>He or she with a capital, to open a sentence.</summary>
    public static string HeCap(Character c) => F(c) ? "She" : M(c) ? "He" : "They";
    public static string HisCap(Character c) => F(c) ? "Her" : M(c) ? "His" : "Their";
    /// <summary>"is" for he or she, "are" for they.</summary>
    public static string Is(Character c) => F(c) || M(c) ? "is" : "are";
    /// <summary>"was" for he or she, "were" for they.</summary>
    public static string Was(Character c) => F(c) || M(c) ? "was" : "were";
    /// <summary>The style of one who holds the throne, by sex: "Empress" for a woman, "Emperor" otherwise (round 2, F-03).</summary>
    public static string Monarch(Character c) => F(c) ? "Empress" : "Emperor";
    /// <summary>The one this person is married to, by the person's sex: a woman's husband, a man's wife.</summary>
    public static string Spouse(Character c) => F(c) ? "husband" : M(c) ? "wife" : "husband or wife";
    /// <summary>The subject of a line about a person and its verb: "you have" for the player, "he has" or "she has" by sex, "they have"
    /// only when the sex is not known. For the reasons a thing cannot be done (the persona loop, round 2, A-01: "cannot: They hold a duty
    /// already" of Hanne Kessler).</summary>
    public static string Says(World w, Character c, string plain, string withS) => c.Id == w.ProtagonistId ? "you " + plain : He(c) + " " + Verb(c, plain, withS);
    /// <summary>A verb in the present that agrees with the person: "studies" for he or she, "study" for they. Give the plain form and
    /// the form with an s.</summary>
    public static string Verb(Character c, string plain, string withS) => F(c) || M(c) ? withS : plain;

    /* the same by a sex alone, for one who is named but is not a Character of the world: a retainer of the commons, a candidate who
       offers (the persona loop, round 2, A-01: "Let them go" of a named servant) */
    private static Character Of(string sex) => sex == "female" ? Female : sex == "male" ? Male : Nobody;
    private static readonly Character Female = new() { Sex = "female" }, Male = new() { Sex = "male" }, Nobody = new() { Sex = "" };
    public static string He(string sex) => He(Of(sex));
    public static string Him(string sex) => Him(Of(sex));
    public static string His(string sex) => His(Of(sex));
    public static string HeCap(string sex) => HeCap(Of(sex));
    public static string HisCap(string sex) => HisCap(Of(sex));
    public static string Is(string sex) => Is(Of(sex));
    public static string Verb(string sex, string plain, string withS) => Verb(Of(sex), plain, withS);
}
