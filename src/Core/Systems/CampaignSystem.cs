using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A campaign as it is told (docs/CAMPAIGNS.md): a saga begun from a campaign's start is given its chapters one at a time, each as the
/// year it is due in opens, beside the year's own reports and not in their place. What was chosen in one chapter decides whether a later
/// one comes and in which words. A chapter whose people are dead is passed over. The story belongs to the one it began with: when they
/// are no longer the player, no more of it comes, and the saga goes on as an open game. RNG-free. A saga from any open start has none.
/// </summary>
public static class CampaignSystem
{
    /// <summary>World counters: the next chapter's place in the story (from 0), and the year the last one came.</summary>
    public const string NextKey = "campaign_next", LastKey = "campaign_last";
    /// <summary>One of the story's people carries a flag that begins so, by which its chapters are cast.</summary>
    public const string CastPrefix = "cast_", LeadFlag = "cast_lead";

    /// <summary>The campaign this saga is a telling of, while there is more of it to come and its lead is the player; else null.</summary>
    public static Campaign? Running(World w, CampaignCatalog cat) =>
        cat.OfStart(w.Start) is { } c && w.Counter(NextKey) < c.Chapters.Count && w.Protagonist is { } p && p.Flags.Contains(LeadFlag) ? c : null;

    /// <summary>Whether what a chapter asks stands: a world flag, "!" before it for its want, alternatives split by "|", all of several
    /// split by "+"; "" always. "war:marrow" is a war with that house.</summary>
    public static bool Holds(World w, string when) =>
        when.Length == 0 || when.Split('|').Any(any => any.Split('+').All(f => f.StartsWith('!') ? !Is(w, f[1..]) : Is(w, f)));
    /// <summary>A flag of the world, or "war:marrow": the head's house is at war with that one.</summary>
    private static bool Is(World w, string f) => f.StartsWith("war:", StringComparison.Ordinal) ? w.AtWar(w.Protagonist?.HouseId ?? "", f[4..]) : w.HasFlag(f);

    /// <summary>The year has opened: draws the chapter that is due, if one is. The engine draws it, so it is cast, remembered and written
    /// down as any report is.</summary>
    public static FiredEvent? Open(World w, CampaignCatalog cat, EventEngine engine, FleetSystem fleets, IReadOnlyCollection<string> already)
    {
        if (Running(w, cat) is not { } story || w.InAcademy || (w.WorldCounters.TryGetValue(LastKey, out int last) && last >= w.Turn)) return null;
        // a scene that waits on a deed (the story's own yard taken: the fan's round, "not a word that I was born there") goes before the next chapter,
        // which waits a year for it
        foreach (var a in story.Asides.Where(a => !w.HasFlag(a.Flag) && Holds(w, a.If) && w.Holding(a.Holding)?.OwnerId == w.Protagonist!.HouseId))
        {
            w.WorldFlags.Add(a.Flag);
            if (engine.DrawMoment(w, new HashSet<string>(StringComparer.Ordinal) { a.Flag }, already) is { } scene) { w.WorldCounters[LastKey] = w.Turn; return scene; }
        }
        for (int i = w.Counter(NextKey); i < story.Chapters.Count; i++)
        {
            var ch = story.Chapters[i];
            if (w.Turn < ch.Year) return null;
            w.WorldCounters[NextKey] = i + 1;   // told or passed over, it is behind us
            if (!Holds(w, ch.If)) continue;
            w.WorldFlags.Add(ch.Flag);
            for (int v = 0; v < ch.Tellings.Count; v++) if (Holds(w, ch.Tellings[v].If)) { w.WorldCounters[EventEngine.VersionKey(ch.Event)] = v + 1; break; }
            if (!w.WorldCounters.ContainsKey(EventEngine.VersionKey(ch.Event))) w.WorldCounters[EventEngine.VersionKey(ch.Event)] = 0;
            if (engine.DrawMoment(w, new HashSet<string>(StringComparer.Ordinal) { ch.Flag }, already) is not { } told) continue;
            w.WorldCounters[LastKey] = w.Turn;
            // the war the chapter is told in: if the houses had made peace, the Senate sends the one against the other again
            if (ch.War.Count == 2 && w.House(ch.War[0]) != null && w.House(ch.War[1]) != null && !w.AtWar(ch.War[0], ch.War[1])) fleets.DeclareWar(w, ch.War[0], ch.War[1], sent: true);
            return told;
        }
        return null;
    }

    /// <summary>The people of a story still being told do not die of age before it is done with them. The dice are thrown all the same.</summary>
    public static bool Spared(World w, Character c) =>
        w.HasFlag("campaign_telling") && c.Flags.Any(f => f.StartsWith(CastPrefix, StringComparison.Ordinal)) && w.Protagonist is { } p && p.Flags.Contains(LeadFlag);
    /// <summary>One of a story's people, the player aside: while it is being told a battle wounds them and does not kill them. The story of the
    /// Long Command lost five of its eleven chapters to one lucky shot in year four (the suite of 2026-12-24).</summary>
    public static bool SparedInBattle(World w, Character c) => c.Id != w.ProtagonistId && Spared(w, c);
    /// <summary>Whether the story is still being told, kept as a flag for what has no catalogue to hand.</summary>
    public static void Mark(World w, CampaignCatalog cat)
    {
        var c = Running(w, cat); if (c != null) w.WorldFlags.Add("campaign_telling"); else w.WorldFlags.Remove("campaign_telling");
        foreach (var id in cat.OfStart(w.Start)?.Keep ?? Array.Empty<string>()) if (c != null) w.WorldFlags.Add(KeepFlag + id); else w.WorldFlags.Remove(KeepFlag + id);
    }
    /// <summary>A world that the story is told in (a campaign's "keep"): while it is being told no siege takes it. The siege that would have
    /// is drawn back, to begin again.</summary>
    public const string KeepFlag = "campaign_keep:";
    /// <summary>A house at war with the one that holds such a world does not sail against it: the story says who stands before it, and why
    /// they come no nearer. The player may sail out to them.</summary>
    public static bool LeftAlone(World w, string houseId, string systemId) =>
        w.HasFlag("campaign_telling") && w.Holdings.Values.Any(h => h.SystemId == systemId && Kept(w, h) && w.AtWar(h.OwnerId, houseId));
    /// <summary>A war between two houses over a world that the story keeps: the story ends it, so neither side sues for peace or goes to law
    /// about it meanwhile. (The forgotten captain of the Gallows had a writ and an envoy from the army that was besieging her.)</summary>
    public static bool StoryWar(World w, string a, string b) =>
        w.HasFlag("campaign_telling") && w.AtWar(a, b) && w.Holdings.Values.Any(h => (h.OwnerId == a || h.OwnerId == b) && Kept(w, h));
    /// <summary>One of the people of a story still being told, the player aside: nobody makes a match for them behind the story's back (the
    /// lord who had not written for five years came courting in the second).</summary>
    public static bool InCast(World w, Character c) => c.Id != w.ProtagonistId && Spared(w, c);
    public static bool Kept(World w, Holding h) => w.HasFlag(KeepFlag + h.Id);
}
