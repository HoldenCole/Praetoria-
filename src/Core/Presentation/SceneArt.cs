using Praetoria.Core.Events;

namespace Praetoria.Core.Presentation;

/// <summary>Which painting an occasion opens on (docs/ART_DIRECTION.md, "The event window"; the pictures are made by
/// tools/art/sets/scenes.py and live in the client's img/scenes). An event may name its painting in content ("scene"); otherwise
/// it is chosen by what the event is about, read from its id and its title; the hall with a window on a ringed world when nothing
/// else fits, and the audience hall for clients, gifts, favours and visitors. tests/SceneArtTests.cs keeps the two halls under a sixth of
/// the events. Half the reports of the Senate, of the dispatches and of the intrigues open on the painting's twin that looks out on space
/// (<see cref="Twins"/>, the persona loop, round 2, N-15: "colonnades everywhere").</summary>
public static class SceneArt
{
    /// <summary>The paintings there are (img/scenes/&lt;name&gt;.webp).</summary>
    public static readonly IReadOnlyList<string> Scenes = new[]
    {
        "audience", "battle", "bridge", "own", "court", "dispatch", "family", "feast", "funeral", "intrigue", "market", "senate",
        "shipyard", "steppe", "triumph", "unrest", "world",
        // the moments' own (SceneArt.Variants): no kind of moment shows the same painting twice running
        "battle-2", "battle-3", "broken-peace", "victory-2", "victory-3", "birth-2", "birth-3", "funeral-2", "funeral-3",
        "wedding-2", "wedding-3", "election-2", "election-3", "consuls", "honours", "honours-2", "ambition",
        // rooms that look out on space (the persona loop, round 2, N-15): a hall on a ringed world, the Senate under a dome of stars, an
        // office over a dock, a treaty room over a planet's limb, a gallery on a moon
        "hall-ring", "senate-dome", "dock-office", "treaty-room", "gallery-moon",
        // the openings' own (content/prologue.json): a chair too large, an audience, a boy's coins, a hall with everything sold, a guard at a door
        "first-chair", "petition", "coin-piles", "cold-hall", "night-door",
        // where an evening for two is spent (Evenings): nobody is drawn in them, since anyone may be there
        "garden-fountain", "moth-room", "rain-window", "two-chairs", "city-roof", "theatre-box",
        // the campaign Nine Days at the Gallows: the wall and the army before it, two chairs between the lines, and what grew there
        "dead-ground", "quiet-yard", "lost-fleet", "dark-table", "ramp", "white-noon", "folding-chairs", "apple-tree", "crate-ship", "bed-row", "light-across", "light-out", "light-asks",
    };

    /// <summary>The painting a report opens on when nothing in it chooses one: the hall with a great window on a ringed world.</summary>
    public const string Fallback = "hall-ring";

    /// <summary>The paintings with a twin that looks out on space, which half the reports of their kind open on instead (chosen by the
    /// report's id, so one report always opens on the same painting).</summary>
    public static readonly IReadOnlyDictionary<string, string> Twins = new Dictionary<string, string>
    {
        ["senate"] = "senate-dome", ["dispatch"] = "dock-office", ["intrigue"] = "gallery-moon",
    };

    // The first rules, in their order: what an event's id or title says outright.
    private static readonly (string scene, string[] words)[] Rules =
    {
        ("funeral", new[] { "funeral", "death", "dies", "mourn", "grief", "pall", "last rites", "tomb", "buried", "burial" }),
        ("triumph", new[] { "triumph", "laurel", "ovation", "acclaim" }),
        ("feast", new[] { "wedding", "betroth", "courtship", "suitor", "feast", "match", "dowry", "bride" }),
        ("battle", new[] { "battle", "siege", "broadside", "line_holds", "line_breaks", "the line", "sack", "raid" }),
        ("treaty-room", new[] { "peace", "treaty", "truce", "armistice" }),
        ("court", new[] { "trial", "prosecut", "judge", "justice", "verdict", "case_", "tribunal", "accus" }),
        ("senate", new[] { "senate", "motion", "vote", "consul", "election", "censure", "faction", "party", "tribune", "bench", "emergency", "ladder", "office", "orders", "republic" }),
        ("market", new[] { "exchange", "market", "crash", "broker", "venture", "company", "share", "bond", "debt", "loan", "creditor", "dividend", "trade" }),
        ("steppe", new[] { "nation", "khan", "steppe", "envoy", "tribute", "compact", "hollow", "concord", "thessar", "beyond" }),
        ("intrigue", new[] { "spy", "plot", "intrigue", "blackmail", "secret", "accident", "assassin", "whisper", "scandal", "feud", "poison" }),
        ("unrest", new[] { "unrest", "riot", "plague", "famine", "strike", "estate", "petition", "revolt", "breakaway", "secession" }),
        ("bridge", new[] { "fleet", "mutiny", "admiral", "navy", "campaign", "supply", "command", "caesar", "recall", "legion", "military", "general" }),
        ("shipyard", new[] { "shipyard", "hull", "foundry", "refit", "reactor", "forge" }),
        ("family", new[] { "child", "heir", "ward", "tutor", "household", "family", "kin", "mentor", "education", "ambition", "son", "daughter", "life", "wealth", "will" }),
        ("world", new[] { "world", "colony", "governor", "prosperity", "harvest", "mine", "resource", "helium" }),
        ("dispatch", new[] { "courier", "dispatch", "coalition", "crisis", "news" }),
    };

    // Then the weaker words, read only when none of the first matched; the hall last of all, for visitors, clients, gifts
    // and favours.
    private static readonly (string scene, string[] words)[] More =
    {
        ("audience", new[] { "client", "patron", "gift", "favour", "favor", "visitor", "the door" }),
        ("funeral", new[] { "widow", "the dead", "butcher" }),
        ("triumph", new[] { "victory", "banner", "games" }),
        ("feast", new[] { "the hand", "mess", "invitation" }),
        ("battle", new[] { "war_", "war of", "duel", "torpedo", "plunder", "standard", "blood" }),
        ("court", new[] { "suit_", "charge", "advocate", "praetor", "appeal", "audit", "claim", "lecture", "library" }),
        ("senate", new[] { "whip", "act_", "hustings", "canvass", "veto", "elected", "committee", "aisle", "powers", "count_" }),
        ("market", new[] { "treasury", "levy", "contract", "embargo", "merchant", "accounts", "purse", "richest" }),
        ("steppe", new[] { "abroad", "frontier", "the march", "camps", "city", "cities" }),
        ("intrigue", new[] { "informer", "knife", "sabotage", "affair", "rival", "prank", "the hour" }),
        ("unrest", new[] { "dole", "commons", "restless", "squares", "gates", "exiles" }),
        ("shipyard", new[] { "dock", "tanks", "regatta", "prize" }),
        ("bridge", new[] { "crews", "captain", "marches", "drill", "watch", "press_gang", "arms" }),
        ("family", new[] { "elder", "cradle", "physician", "protege", "coming of age", "regent", "nurse", "portrait", "retainer", "home" }),
        ("world", new[] { "vein", "seam", "comet", "province", "isotope", "skimmer", "anomaly", "the long dark" }),
        ("dispatch", new[] { "letter", "word of", "sends word", "rumbling", "partition" }),
    };

    /// <summary>The painting behind a moment of the year (<see cref="YearMoments"/>, docs/VISUAL_SYSTEM.md, "The year's moments"): the
    /// funeral for a death and the seat passing, the family for a birth and for one come of age, the feast for a wedding, the battle
    /// for a war declared and a siege, the world for one lost, the square in unrest for the seat, the Senate for a rank, the court
    /// for a suit or a charge; and for the big moments (docs/EVENTS.md, "The big moments"): the dark corridor for a knife, the funeral
    /// for a friend, the triumph for a war won, the honours for a rank won, the battle for a war lost, the treaty room for a peace, the Senate
    /// under its dome of stars for a count, an act and an election, and the court for a verdict.</summary>
    public static string ForMoment(string kind) => kind switch
    {
        YearMoments.Succession or YearMoments.Death or YearMoments.Friend or YearMoments.Mourned => "funeral",
        YearMoments.Birth or YearMoments.OfAge => "family",
        YearMoments.Marriage => "feast",
        YearMoments.War or YearMoments.Battle or YearMoments.Siege or YearMoments.WarLost => "battle",
        YearMoments.WorldLost => "world",
        YearMoments.WorldWon => "victory-2",
        YearMoments.SeatLost => "unrest",
        YearMoments.RankLost or YearMoments.Election or YearMoments.Act => "senate-dome",
        YearMoments.WarOver => "treaty-room",
        YearMoments.Suit or YearMoments.Verdict => "court",
        YearMoments.Knife => "intrigue",
        YearMoments.WarWon => "triumph",
        YearMoments.RankWon => "honours",
        YearMoments.PeaceBroken => "broken-peace",
        YearMoments.Consul => "consuls",
        YearMoments.Enemy => "funeral-3",
        YearMoments.Fallen => "funeral-2",   // a death that changes your world (round 2, B-01)
        YearMoments.BenchLed => "senate-dome",   // the lead of a bench won (round 2, B-17)
        YearMoments.Ambition => "ambition",
        YearMoments.Promoted => "honours-2",
        YearMoments.Reign => "audience",
        _ => "dispatch",
    };

    /// <summary>The paintings of a kind of moment, in the order the game shows them (docs/EVENTS.md, "Paintings for the moments"): the
    /// first is <see cref="ForMoment"/>, and the kinds that come again and again (a war declared, a war won, a birth, a death, a wedding,
    /// an election, a rank risen) have three or more, so the same one never stands twice running (YearMoments.Dress). The rooms that look out
    /// on space stand among the colonnades, so most of the Senate's, the peace's and the ambition's cards are not columns.</summary>
    public static IReadOnlyList<string> Variants(string kind) => kind switch
    {
        YearMoments.War or YearMoments.Battle or YearMoments.Siege => new[] { "battle", "battle-2", "battle-3" },
        YearMoments.PeaceBroken => new[] { "broken-peace", "battle-2", "battle-3" },
        YearMoments.WarWon => new[] { "triumph", "victory-2", "victory-3" },
        YearMoments.WarLost => new[] { "battle", "battle-3", "funeral-2" },
        YearMoments.WarOver => new[] { "treaty-room", "victory-3", "gallery-moon" },
        YearMoments.Birth or YearMoments.OfAge => new[] { "family", "birth-2", "birth-3" },
        YearMoments.Death or YearMoments.Succession or YearMoments.Friend or YearMoments.Mourned => new[] { "funeral", "funeral-2", "funeral-3" },
        YearMoments.Marriage => new[] { "feast", "wedding-2", "wedding-3" },
        YearMoments.Election or YearMoments.RankLost => new[] { "senate-dome", "election-2", "hall-ring" },
        YearMoments.RankWon => new[] { "honours", "hall-ring", "honours-2" },
        YearMoments.Consul => new[] { "consuls", "senate-dome", "hall-ring" },
        YearMoments.Act => new[] { "senate-dome", "election-2", "hall-ring" },
        YearMoments.Enemy => new[] { "funeral-3", "gallery-moon", "funeral-2" },
        YearMoments.Fallen => new[] { "funeral-2", "gallery-moon", "funeral-3" },
        YearMoments.BenchLed => new[] { "senate-dome", "election-2", "hall-ring" },
        YearMoments.Promoted => new[] { "honours-2", "honours", "gallery-moon" },
        YearMoments.Ambition => new[] { "ambition", "gallery-moon", "honours-2" },
        _ => new[] { ForMoment(kind) },
    };

    /// <summary>The painting for an event: the one its author named (or its twin on space, for half), else by the words of its id and title.</summary>
    public static string For(EventDef def, string title) =>
        !string.IsNullOrEmpty(def.Scene) ? Twin(def.Scene, def.Id) : For(def.Id, title);

    public static string For(string eventId, string title)
    {
        string hay = (eventId + " " + title).ToLowerInvariant();
        foreach (var (scene, words) in Rules) foreach (var word in words) if (hay.Contains(word)) return Twin(scene, eventId);
        foreach (var (scene, words) in More) foreach (var word in words) if (hay.Contains(word)) return Twin(scene, eventId);
        return Fallback;
    }

    /// <summary>A painting or, for half the reports by their id, its twin that looks out on space.</summary>
    private static string Twin(string scene, string id)
    {
        if (!Twins.TryGetValue(scene, out var twin)) return scene;
        uint h = 2166136261; foreach (char c in id) h = (h ^ c) * 16777619;   // FNV-1a: the same in every run, unlike string.GetHashCode
        return (h >> 16 & 1) == 1 ? twin : scene;
    }
}
