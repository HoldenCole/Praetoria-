namespace Praetoria.Core.State;

/// <summary>The Narrows as they stand (Systems.NarrowsSystem, docs/NARROWS.md): where they are, who held them last, who keeps the lamps, who has the chart of the second channel, and what has happened there.</summary>
public sealed class Narrows
{
    public string SystemId { get; set; } = "";
    public string Holder { get; set; } = "";
    public int KeeperNo { get; set; }
    public int KeeperSince { get; set; }
    public int LastFought { get; set; }
    /// <summary>The houses that know the second channel.</summary>
    public List<string> Charts { get; set; } = new();
    /// <summary>What the reports did there that is in its story already.</summary>
    public List<string> Told { get; set; } = new();
    public List<NarrowsDeed> Deeds { get; set; } = new();
}
public sealed class NarrowsDeed { public int Turn { get; set; } public string Text { get; set; } = ""; }
