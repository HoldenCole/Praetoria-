namespace Praetoria.Web.Services;

/// <summary>A paragraph set with a drop capital: one that opens with a word of one letter ("A son, ...") has the space after it made a
/// fixed one, so the space beside the raised capital is kept in copied text and read aloud, not dropped as the start of a line ("Ason",
/// "Adaughter", the persona round).</summary>
public static class DropCap
{
    public static string Spaced(string text) => text.Length > 2 && text[1] == ' ' && char.IsLetter(text[0]) ? text[0] + " " + text[2..] : text;
}
