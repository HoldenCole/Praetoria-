namespace Praetoria.Tests;

/// <summary>
/// What a Razor file puts on the screen as text, read the way Razor reads it closely enough to find developer text left in the markup (the
/// persona loop, round 2, N-01; tests/R2InterfaceNTests.cs). It walks the file in two modes. In markup, a tag is skipped whole (its attributes
/// are not text), the text between tags is kept with its line, and a Razor transition is stepped over: a comment, a directive line, an
/// expression (implicit or in parentheses), a code block, a control statement with its block and its else. In code (a block's body), C# is
/// skipped (its strings, comments and braces), and an element or an @: line in it is markup again. The text kept is what a player would read,
/// less the expressions, which stand as one space each.
/// Not a full Razor parser: it is written for this project's files, and the test that uses it is proved on the leaks it was written for.
/// </summary>
public sealed class RazorText
{
    /// <summary>A run of markup text and the line it starts on.</summary>
    public sealed record Run(int Line, string Text);
    /// <summary>Where a letter or digit of the text runs straight into a Razor transition by a name ("belt@if", "100@if", "x@Name"): Razor
    /// reads it as an e-mail address and prints it. One into an expression in parentheses ("entr@(...)") is read rightly.</summary>
    public sealed record Glue(int Line, string What);

    public List<Run> Runs { get; } = new();
    public List<Glue> Glued { get; } = new();

    private readonly string s; private int i;
    private readonly int[] lineStarts;
    private readonly System.Text.StringBuilder run = new(); private int runAt = -1;
    private char prevText = '\n';   // the last character of the text before a transition; '\n' when the last thing was not text

    private static readonly HashSet<string> Void = new(StringComparer.OrdinalIgnoreCase) { "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr" };
    private static readonly HashSet<string> Directives = new(StringComparer.Ordinal) { "page", "inject", "using", "implements", "inherits", "namespace", "attribute", "layout", "typeparam", "rendermode", "preservewhitespace", "model" };
    private static readonly HashSet<string> Statements = new(StringComparer.Ordinal) { "if", "foreach", "for", "while", "switch", "using", "lock", "do", "try" };

    private RazorText(string source)
    {
        s = source.Replace("\r\n", "\n");
        var starts = new List<int> { 0 }; for (int k = 0; k < s.Length; k++) if (s[k] == '\n') starts.Add(k + 1);
        lineStarts = starts.ToArray();
    }

    /// <summary>Read a Razor file's text.</summary>
    public static RazorText Read(string source) { var r = new RazorText(source); r.Markup(null); r.Flush(); return r; }

    public int LineOf(int at) { int lo = 0, hi = lineStarts.Length - 1; while (lo < hi) { int mid = (lo + hi + 1) / 2; if (lineStarts[mid] <= at) lo = mid; else hi = mid - 1; } return lo + 1; }

    private char At(int k) => k < s.Length ? s[k] : '\0';
    private bool Starts(string t) => string.CompareOrdinal(s, i, t, 0, t.Length) == 0;
    private void Text(char c) { if (run.Length == 0) runAt = i; run.Append(c); prevText = c; }
    private void Flush() { if (run.Length > 0) Runs.Add(new Run(LineOf(runAt), run.ToString())); run.Clear(); }
    /// <summary>An expression stands in the text as a space, so "Year @n · against" reads "Year · against".</summary>
    private void Expr() { if (run.Length == 0) runAt = i; run.Append(' '); prevText = '\n'; }

    // ---------------- markup ----------------

    /// <summary>Markup until the close tag of <paramref name="tag"/> (consumed) or the end of the file.</summary>
    private void Markup(string? tag)
    {
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '@') { Transition(); continue; }
            if (c == '<')
            {
                if (Starts("<!--")) { Flush(); int e = s.IndexOf("-->", i + 4, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 3; prevText = '\n'; continue; }
                if (At(i + 1) == '/')
                {
                    Flush(); int e = s.IndexOf('>', i); i = e < 0 ? s.Length : e + 1; prevText = '\n';
                    if (tag != null) return;   // its own close tag, or one out of order: the element is over either way
                    continue;
                }
                if (char.IsLetter(At(i + 1)) || At(i + 1) == '!') { Element(); continue; }
            }
            Text(c); i++;
        }
    }

    /// <summary>An element: its tag (attributes skipped, the expressions in them stepped over), then its content as markup, unless it is
    /// void or closes itself; a script's or a style's content is skipped.</summary>
    private void Element()
    {
        Flush(); i++;   // '<'
        int n = i; while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] is '-' or ':' or '.' or '!')) i++;
        string name = s[n..i];
        bool closes = false;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '>') { i++; break; }
            if (c == '/' && At(i + 1) == '>') { i += 2; closes = true; break; }
            if (c is '"' or '\'') { Attribute(c); continue; }
            if (c == '@') { i++; if (At(i) == '(') Parens('(', ')'); else if (At(i) == '*') { int e = s.IndexOf("*@", i, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 2; } continue; }
            i++;
        }
        prevText = '\n';
        if (closes || Void.Contains(name) || name.StartsWith('!')) return;
        if (name is "script" or "style") { int e = s.IndexOf("</" + name, i, StringComparison.OrdinalIgnoreCase); i = e < 0 ? s.Length : s.IndexOf('>', e) + 1; return; }
        Markup(name);
    }

    /// <summary>A quoted attribute value: to its closing quote, stepping over the expressions in it, whose strings may hold the quote.</summary>
    private void Attribute(char q)
    {
        i++;
        while (i < s.Length && s[i] != q)
        {
            if (s[i] == '@' && At(i + 1) == '(') { i++; Parens('(', ')'); continue; }
            if (s[i] == '@' && (char.IsLetter(At(i + 1)) || At(i + 1) == '_')) { i++; Implicit(); continue; }
            i++;
        }
        i++;
    }

    /// <summary>What follows an @ in markup.</summary>
    private void Transition()
    {
        int at = i; char before = prevText;
        if (At(i + 1) == '@') { Text('@'); i += 2; return; }
        if (At(i + 1) == '*') { Flush(); int e = s.IndexOf("*@", i + 2, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 2; prevText = '\n'; return; }
        if (At(i + 1) == ':') { i += 2; return; }   // "@:" in markup: text follows
        if (At(i + 1) == '<') { i++; Element(); return; }
        if (At(i + 1) == '{') { Flush(); i++; Block(); prevText = '\n'; return; }
        // "entr@(n == 1 ? "y" : "ies")" is read rightly: Razor takes an @ for an e-mail's only with a letter or digit on both sides of it
        if (At(i + 1) == '(') { Flush(); i++; Parens('(', ')'); Expr(); return; }
        if (char.IsLetter(At(i + 1)) || At(i + 1) == '_')
        {
            int k = i + 1; while (k < s.Length && (char.IsLetterOrDigit(s[k]) || s[k] == '_')) k++;
            string word = s[(i + 1)..k];
            // @code and @functions: C#, read for the markup of its render fragments ("=> __builder => { <div>...</div> }", "@<span>")
            if (word is "code" or "functions") { Flush(); i = k; while (i < s.Length && s[i] != '{') i++; if (i < s.Length) Block(); prevText = '\n'; return; }
            if (Directives.Contains(word) && !(word == "using" && NextIs(k, '('))) { Flush(); int e = s.IndexOf('\n', k); i = e < 0 ? s.Length : e + 1; prevText = '\n'; return; }
            if (Statements.Contains(word)) { Mark(before, at, "@" + word); Flush(); i = k; Statement(word); prevText = '\n'; return; }
            Mark(before, at, "@" + word);
            Flush(); i++; Implicit(); Expr(); return;
        }
        Text('@'); i++;
    }

    private void Mark(char before, int at, string what) { if (char.IsLetterOrDigit(before)) Glued.Add(new Glue(LineOf(at), Context(at) + "  (" + what + ")")); }
    private string Context(int at) { int a = Math.Max(0, at - 20), b = Math.Min(s.Length, at + 20); return s[a..b].Replace('\n', ' '); }
    private bool NextIs(int k, char c) { while (k < s.Length && s[k] is ' ' or '\t') k++; return At(k) == c; }

    /// <summary>An implicit expression: a name, then members, calls and indexes ("@a.b(c)[d]"); "@await" takes the expression after it.</summary>
    private void Implicit()
    {
        while (true)
        {
            int k = i; while (k < s.Length && (char.IsLetterOrDigit(s[k]) || s[k] == '_')) k++;
            bool wasAwait = s[i..k] == "await"; i = k;
            if (wasAwait && At(i) == ' ') { i++; continue; }
            if (At(i) == '(') { Parens('(', ')'); }
            while (At(i) == '[') Parens('[', ']');
            while (At(i) == '(') Parens('(', ')');
            if (At(i) == '.' && (char.IsLetter(At(i + 1)) || At(i + 1) == '_')) { i++; continue; }
            if (At(i) == '?' && At(i + 1) == '.' && char.IsLetter(At(i + 2))) { i += 2; continue; }
            if (At(i) == '!' && At(i + 1) == '.' ) { i += 2; continue; }
            return;
        }
    }

    /// <summary>A control statement after its keyword: the condition, the block, and the else, else if, catch or finally after it.</summary>
    private void Statement(string word)
    {
        while (true)
        {
            Ws(); if (At(i) == '(') Parens('(', ')');
            Ws(); if (At(i) == '{') Block();
            int save = i; Ws();
            if (Word("else")) { i += 4; Ws(); if (Word("if")) i += 2; continue; }
            if (Word("catch")) { i += 5; continue; }
            if (Word("finally")) { i += 7; continue; }
            if (word == "do" && Starts("while")) { i += 5; Ws(); if (At(i) == '(') Parens('(', ')'); Ws(); if (At(i) == ';') i++; return; }
            i = save; return;
        }
    }
    private void Ws() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
    private bool Word(string w) => Starts(w) && !char.IsLetterOrDigit(At(i + w.Length));

    // ---------------- code ----------------

    /// <summary>A code block from its opening brace to the closing one: C# skipped, an element in it read as markup, an @: line as text.</summary>
    private void Block()
    {
        int depth = 0; char sig = '{';   // the last significant character of the code: an element may start after { } ; or >
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '"' || (c == '$' && At(i + 1) is '"' or '@') || (c == '@' && At(i + 1) is '"' or '$')) { CSharpString(); sig = '"'; continue; }
            if (c == '\'') { CharLiteral(); sig = '\''; continue; }
            if (c == '/' && At(i + 1) == '/') { int e = s.IndexOf('\n', i); i = e < 0 ? s.Length : e; continue; }
            if (c == '/' && At(i + 1) == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 2; continue; }
            if (c == '@' && At(i + 1) == '*') { int e = s.IndexOf("*@", i + 2, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 2; continue; }
            if (c == '@' && At(i + 1) == ':') { i += 2; prevText = '\n'; while (i < s.Length && s[i] != '\n') { if (s[i] == '@') { Transition(); continue; } Text(s[i]); i++; } Flush(); sig = ';'; continue; }
            if (c == '@' && At(i + 1) == '<') { i++; Element(); sig = '>'; continue; }
            if (c == '<' && (char.IsLetter(At(i + 1))) && sig is '{' or '}' or ';' or '>' or ':') { Element(); sig = '>'; continue; }
            if (c == '{') { depth++; }
            else if (c == '}') { depth--; if (depth == 0) { i++; return; } }
            if (!char.IsWhiteSpace(c)) sig = c;
            i++;
        }
    }

    /// <summary>Balanced brackets of C#, with the strings and characters in them.</summary>
    private void Parens(char open, char close)
    {
        int depth = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '"' || (c == '$' && At(i + 1) is '"' or '@') || (c == '@' && At(i + 1) is '"' or '$')) { CSharpString(); continue; }
            if (c == '\'') { CharLiteral(); continue; }
            if (c == open) depth++;
            else if (c == close) { depth--; if (depth == 0) { i++; return; } }
            i++;
        }
    }

    private void CharLiteral()
    {
        // 'x', '\n', '\'': or an apostrophe that is no character literal at all (it cannot be one in code), taken as one character
        if (At(i + 1) == '\\' && At(i + 3) == '\'') { i += 4; return; }
        if (At(i + 2) == '\'') { i += 3; return; }
        if (At(i + 1) == '\\') { int e = s.IndexOf('\'', i + 2); i = e < 0 ? s.Length : e + 1; return; }
        i++;
    }

    /// <summary>A C# string: plain, verbatim (@"..."), interpolated ($"..." with its holes read as code, whose own strings may hold quotes),
    /// or both.</summary>
    private void CSharpString()
    {
        bool interp = false, verbatim = false;
        while (s[i] is '$' or '@') { if (s[i] == '$') interp = true; else verbatim = true; i++; }
        i++;   // the opening quote
        while (i < s.Length)
        {
            char c = s[i];
            if (!verbatim && c == '\\') { i += 2; continue; }
            if (c == '"') { if (verbatim && At(i + 1) == '"') { i += 2; continue; } i++; return; }
            if (interp && c == '{') { if (At(i + 1) == '{') { i += 2; continue; } Parens('{', '}'); continue; }
            i++;
        }
    }
}
