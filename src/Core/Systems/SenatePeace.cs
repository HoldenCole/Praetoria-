using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The mover's say in the Senate's peace (docs/BEYOND.md, "The mover's say in the peace"; the war gamer's W9: "I moved the war and took
/// the only world, and the terms gave it back with no voice for me"). When a peace with a nation is moved in the Senate, the house that
/// moved that war in the Senate is asked before the vote. It may:
/// <list type="bullet">
/// <item><b>support</b> the peace: its friends lean a point for it;</item>
/// <item><b>ask to keep</b> the worlds of the nation's it took in the war: written into the peace, so that if the Senate carries it, those
/// worlds stay the house's whatever else the peace gives up. Its friends lean for it, its enemies against;</item>
/// <item><b>ask the tribute</b>, where the war score wins one: paid to the house that carried the war, not to the chair;</item>
/// <item><b>speak against</b> it: every house leans a point against, its friends two. If the Senate carries the peace all the same, the
/// house's name and standing pay for it; if it is thrown out, its standing rises.</item>
/// </list>
/// The mover's own vote follows what it said. The player's house is asked as a question of the year; another house answers by a rule
/// (<see cref="NpcSay"/>). Every lean is named on the roll call.
/// </summary>
public static class SenatePeace
{
    public const string Support = "support", Keep = "keep", Tribute = "tribute", Against = "against";
    public static readonly string[] Says = { Support, Keep, Tribute, Against };
    /// <summary>What speaking against a peace that carries costs the mover: legitimacy and a step of standing in the Senate.</summary>
    public const int AgainstLostLegitimacy = 3, FriendAt = 20, FoeAt = -20;

    /// <summary>The war a peace motion would end, and its nation's definition.</summary>
    private static (Nation? n, NationDef? d) WarOf(World w, NationCatalog nations, Motion m) =>
        m.Kind == "foreign_peace" && w.Nation(m.TargetId) is { } n ? (n, nations.Def(n.Id)) : (null, null);

    /// <summary>The house that moved the war this peace would end, when it is a house of the Reach other than the one moving the peace; else null.</summary>
    public static House? Mover(World w, Motion m)
    {
        if (m.Kind != "foreign_peace" || w.Nation(m.TargetId) is not { AtWar: true } n || n.MovedBy.Length == 0 || n.MovedBy == m.ProposerHouseId) return null;
        return w.OfTheReach(n.MovedBy) && w.House(n.MovedBy) is { } h && Economy.HeadOf(w, h) != null ? h : null;
    }

    /// <summary>The worlds of the nation's the house holds: what it took in the war, which a peace the nation wins would give up.</summary>
    public static List<Holding> Taken(World w, NationDef d, string houseId) =>
        NationSystem.Worlds(w, d).Select(x => w.Holding(x.Id)).Where(h => h != null && h.OwnerId == houseId).Select(h => h!).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();

    /// <summary>Whether the peace as the war stands would give up what the Reach took of the nation's: a peace the nation wins, or a white one.</summary>
    public static bool GivesUp(Nation n, NationDef d) => NationSystem.Best(n, d) is "ceded" or "paid" or "white";

    /// <summary>Why the house may not say this on the peace motion now, or null.</summary>
    public static string? Refusal(World w, NationCatalog nations, Motion? m, string houseId, string say)
    {
        if (m == null || !m.Open || m.Kind != "foreign_peace") return "no peace beyond the Reach is before the Senate";
        if (!Says.Contains(say)) return "no such answer";
        if (Mover(w, m)?.Id != houseId) return "your house did not move this war";
        if (m.Say.Length > 0) return "your house has said its say on this peace";
        var (n, d) = WarOf(w, nations, m); if (n == null || d == null) return "no such war";
        if (say == Keep && Taken(w, d, houseId).Count == 0) return $"your house holds none of {Praetoria.Core.Counted.Whose(d.Name)} worlds";
        if (say == Tribute && NationSystem.Best(n, d) != "tribute") return $"{d.Name} would not pay tribute as the tally stands ({NationSystem.Ahead(n.ScoreReach - n.ScoreNation)}; that wants {NationSystem.Ahead(NationSystem.LeadFor(n, d, "tribute"))})";
        return null;
    }

    /// <summary>The house says it: written on the motion, and the chamber hears it.</summary>
    public static void Say(World w, NationCatalog nations, Motion m, string houseId, string say)
    {
        if (Refusal(w, nations, m, houseId, say) != null) return;
        m.Say = say; var (_, d) = WarOf(w, nations, m); var mover = w.House(houseId)!; string nation = d?.Name ?? m.TargetId;
        w.WorldCounters["peace_say:" + say] = w.Counter("peace_say:" + say) + 1;
        w.Log(say switch
        {
            Support => $"{mover.Name}, which moved the war with {nation}, speaks for the peace.",
            Keep => $"{mover.Name}, which moved the war with {nation}, asks that the peace leave it {string.Join(" and ", Taken(w, d!, houseId).Select(h => h.Name))}.",
            Tribute => $"{mover.Name}, which moved the war with {nation}, asks that the tribute be paid to it, which carried the war.",
            _ => $"{mover.Name}, which moved the war with {nation}, speaks against the peace.",
        });
    }

    /// <summary>Another house that moved the war answers at once, by a rule: it asks to keep what it took if the peace as it stands would
    /// give it up; it asks the tribute if the score wins one; it speaks against a peace while the war goes well for the Reach (a lead of
    /// three or more); else it supports it.</summary>
    public static string NpcSay(World w, NationCatalog nations, Motion m, House mover)
    {
        var (n, d) = WarOf(w, nations, m); if (n == null || d == null) return Support;
        if (GivesUp(n, d) && Taken(w, d, mover.Id).Count > 0) return Keep;
        if (NationSystem.Best(n, d) == "tribute") return Tribute;
        if (n.ScoreReach - n.ScoreNation >= 3) return Against;
        return Support;
    }

    /// <summary>A peace motion has been moved (SenateSystem.Add): the house that moved the war is asked. Another house answers at once;
    /// the player's waits on its answer (a question of the year: <see cref="Presentation.Questions"/>).</summary>
    public static void Moved(World w, NationCatalog nations, Motion m)
    {
        if (Mover(w, m) is not { } mover) return;
        if (mover.Id == w.Protagonist?.HouseId) { w.Tell("warn", $"A peace with {(global::Praetoria.Core.Counted.Mid(nations.Def(m.TargetId)?.Name ?? m.TargetId))} is moved in the Senate, and your house moved that war: you are asked before the vote. Support it, ask to keep what you took or the tribute, or speak against it.", "senate:chamber", m.TargetId); return; }
        Say(w, nations, m, mover.Id, NpcSay(w, nations, m, mover));
    }

    /// <summary>How the mover's say moves a house's lean on the peace, and why, for the roll call. Zero when the mover has said nothing.</summary>
    public static int Lean(World w, Motion m, House h, out string because)
    {
        because = ""; if (m.Say.Length == 0 || Mover(w, m) is not { } mover) return 0;
        if (h.Id == mover.Id) { because = m.Say == Against ? "it moved the war, and speaks against the peace" : "it moved the war, and has said its say for the peace"; return m.Say == Against ? -4 : 3; }
        var head = Economy.HeadOf(w, h); var mh = Economy.HeadOf(w, mover);
        int disp = head != null && mh != null ? w.GetRelationship(head.Id, mh.Id)?.Disposition ?? 0 : 0;
        bool friend = disp >= FriendAt, foe = disp <= FoeAt || w.AtWar(h.Id, mover.Id);
        switch (m.Say)
        {
            case Support:
                if (friend) { because = $"{mover.Name}, which moved the war, speaks for the peace, and its head is a friend"; return 1; }
                return 0;
            case Keep:
            case Tribute:
                string what = m.Say == Keep ? "to keep what it took" : "the tribute for itself";
                if (friend) { because = $"{mover.Name} asks {what}, and its head is a friend"; return 1; }
                if (foe) { because = $"{mover.Name} asks {what}, and its head is no friend"; return -1; }
                return 0;
            default:
                because = $"{mover.Name}, which moved the war, speaks against the peace{(friend ? ", and its head is a friend" : "")}";
                return friend ? -2 : -1;
        }
    }

    /// <summary>The peace is carried (SenateSystem.Apply, after NationSystem.VotePeace): the mover's terms are written into it.</summary>
    public static void Carried(World w, NationCatalog nations, Motion m)
    {
        if (Mover(w, m) is not { } mover || w.Nation(m.TargetId) is not { } n) return;
        if (m.Say == Keep) { n.KeepFor = mover.Id; w.Log($"The peace the Senate voted leaves {mover.Name} what it took."); }
        if (m.Say == Tribute) { n.TributeFor = mover.Id; w.Log($"The peace the Senate voted pays its tribute to {mover.Name}, which carried the war."); }
    }

    /// <summary>The count is in: a mover who spoke against a peace the Senate carried pays for it in name and standing; one who spoke
    /// against a peace thrown out has been heard, and its standing rises. Called for every peace motion, after the count.</summary>
    public static void Counted(World w, Motion m)
    {
        if (m.Say != Against || Mover(w, m) is not { } mover) return;
        string key = "senate_standing:" + mover.Id;
        if (m.Passed)
        {
            LegitimacyBook.Move(w, mover, -AgainstLostLegitimacy, LegitimacyBook.Senate, "Spoke against the Senate's peace, and the Senate carried it");
            w.WorldCounters[key] = Math.Max(0, w.Counter(key) - 1);
            if (mover.Id == w.Protagonist?.HouseId) w.Tell("warn", $"You spoke against the peace, and the Senate carried it all the same: legitimacy −{AgainstLostLegitimacy}, and a step of standing in the Senate lost.", "senate:chamber", m.TargetId);
        }
        else
        {
            w.WorldCounters[key] = w.Counter(key) + 1;
            if (mover.Id == w.Protagonist?.HouseId) w.Tell("good", "You spoke against the peace, and the Senate threw it out: your house's standing in the Senate rises a step.", "senate:chamber", m.TargetId);
        }
    }

    /// <summary>The docket card's line (SenateSystem.Ground): what the house that moved the war said of this peace, or that the player's
    /// house is asked and has not answered. Empty when no house of the Reach moved the war, or the peace is its own.</summary>
    public static string Ground(World w, NationCatalog nations, Motion m)
    {
        if (Mover(w, m) is not { } mover || WarOf(w, nations, m) is not ({ } n, { } d)) return "";
        bool mine = mover.Id == w.Protagonist?.HouseId; string who = mine ? "Your house" : mover.Name;
        if (m.Say.Length == 0) return mine ? "Your house moved this war, and the chamber will hear you before it votes: answer it among the year's questions." : "";
        return m.Say switch
        {
            Support => $"{who}, which moved the war, speaks for the peace.",
            Keep => $"{who}, which moved the war, asks that the peace leave it {string.Join(" and ", Taken(w, d, mover.Id).Select(h => h.Name).DefaultIfEmpty("what it took"))}: carried, {(mine ? "they stay yours" : "they stay its")} whatever else the peace gives up.",
            Tribute => $"{who}, which moved the war, asks that the tribute be paid to {(mine ? "your house" : "it")}: {Money.Credits(d.Tribute)} a year for {NationSystem.TermsYears} years.",
            _ => $"{who}, which moved the war, speaks against the peace: if it carries all the same, {(mine ? "your house loses" : "it loses")} {AgainstLostLegitimacy} legitimacy and a step of standing.",
        };
    }

    /// <summary>What the mover's say would do, in words, for the question and the docket's card.</summary>
    public static string SaysOf(World w, NationCatalog nations, Motion m, string say)
    {
        var (n, d) = WarOf(w, nations, m); if (n == null || d == null) return "";
        var mover = Mover(w, m); string you = mover?.Id == w.Protagonist?.HouseId ? "your house" : mover?.Name ?? "the mover";
        return say switch
        {
            Support => $"The houses whose heads think well of {you} lean a point for the peace, and {you} votes for it.",
            Keep => $"The peace is moved as leaving {you} {string.Join(" and ", Taken(w, d, mover?.Id ?? "").Select(h => h.Name))}, whatever else it gives up. Friends of {you} lean a point for it, its enemies a point against.",
            Tribute => $"The peace is moved as paying its tribute ({Money.Credits(d.Tribute)} a year for {NationSystem.TermsYears} years) to {you}, not the chair. Friends lean a point for it, enemies a point against.",
            _ => $"Every house leans a point against the peace, and a friend of {you} two. If the Senate carries it all the same, {you} loses {AgainstLostLegitimacy} legitimacy and a step of standing; if it is thrown out, its standing rises a step.",
        };
    }
}
