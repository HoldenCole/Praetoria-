namespace Praetoria.Core.State;

/// <summary>The small thing somebody at the head's table asks for this year (Presentation.SmallAsks; docs/GOALS.md, "One small thing a year").</summary>
public sealed class SmallAsk
{
    /// <summary>What is asked: "company", "amends", "friend", "save", "post", "build".</summary>
    public string Kind { get; set; } = "";
    /// <summary>Who asks, and who it is about ("" for nobody).</summary>
    public string ById { get; set; } = "";
    public string AboutId { get; set; } = "";
    /// <summary>The year it is asked in.</summary>
    public int Turn { get; set; }
    /// <summary>Where the thing stood when it was asked, and where it has to come to; for a post, the post's key.</summary>
    public int Base { get; set; }
    public int Want { get; set; }
    public string Key { get; set; } = "";
    /// <summary>Which of the lines it is asked in.</summary>
    public int Line { get; set; }
    /// <summary>What was last asked, the newest last: "kind:line", so neither comes again soon.</summary>
    public List<string> Before { get; set; } = new();
    /// <summary>The year the last one was done, who asked it and what they said to it.</summary>
    public int DoneTurn { get; set; } = -1;
    public string DoneById { get; set; } = "";
    public string DoneSays { get; set; } = "";
    /// <summary>How many have been done in the saga.</summary>
    public int Done { get; set; }
}
