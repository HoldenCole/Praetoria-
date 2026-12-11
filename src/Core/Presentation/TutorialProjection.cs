using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>The coach of the tutorial as it stands (docs/TUTORIAL.md): the mentor who speaks; the step, its number of all and its part;
/// what the mentor says and the one thing to do, with the names of this saga in them; whether it is only read, whether its ask is done
/// and whether the coach may go on; where Show me goes and what is ringed; the window the step is done in, with the words for it there
/// (<see cref="In"/>, <see cref="Hint"/>); or, when every step is behind the player, the closing card.</summary>
public sealed record CoachModel(
    string MentorName, string MentorTitle, string MentorSex, int MentorAge, string MentorCareer,
    bool Minimised, int At, int Of, int Finished, int Skipped,
    string Id, string Part, string PartName, int PartAt, int Parts,
    string Title, string Say, string Do, bool Reading, bool Done, bool CanGoOn,
    string Show, IReadOnlyList<string> Ring, string In, string Hint,
    bool AtEnd, string EndTitle, string EndSay, IReadOnlyList<string> Aims, string Sign);

public static class TutorialProjection
{
    /// <summary>The coach, or null when no tutorial runs in this saga.</summary>
    public static CoachModel? Build(World w, ContentDatabase content)
    {
        var cat = content.Tutorial;
        if (!TutorialSystem.Running(w) || cat.IsEmpty || w.Tutorial is not { } t) return null;
        var m = cat.Mentor; var step = TutorialSystem.Current(w, cat);
        int partAt = step == null ? cat.Parts.Count : Math.Max(1, cat.Parts.Select((p, i) => (p, i)).FirstOrDefault(x => x.p.Id == step.Part).i + 1);
        string Fill(string s) => Words(w, content, s);
        if (step == null)
            return new CoachModel(m.Name, m.Title, m.Sex, m.Age, m.Career, t.Minimised, cat.Steps.Count, cat.Steps.Count, TutorialSystem.FinishedCount(w, cat), t.Skipped.Count,
                "", "", "", cat.Parts.Count, cat.Parts.Count, Fill(cat.Summary.Title), "", "", true, false, false, "", Array.Empty<string>(), "", "",
                true, Fill(cat.Summary.Title), Fill(cat.Summary.Say), cat.Summary.Aims.Select(Fill).ToList(), Fill(cat.Summary.Sign.Length > 0 ? cat.Summary.Sign : m.Sign));
        bool reading = TutorialSystem.Reading(step), done = TutorialSystem.IsDone(w, step);
        return new CoachModel(m.Name, m.Title, m.Sex, m.Age, m.Career, t.Minimised, t.Step + 1, cat.Steps.Count, TutorialSystem.FinishedCount(w, cat), t.Skipped.Count,
            step.Id, step.Part, cat.PartName(step.Part), partAt, cat.Parts.Count,
            Fill(step.Title), Fill(step.Say), Fill(step.Do), reading, done, reading || done,
            Show(w, Fill(step.Show)), step.Ring.Select(Fill).ToList(), step.In, Fill(step.Hint),
            false, "", "", Array.Empty<string>(), "");
    }

    /// <summary>Where Show me goes: "battle" is the battle the player's house has joined, if one is.</summary>
    private static string Show(World w, string show) =>
        show == "battle" ? (w.Joined.FirstOrDefault(b => b.HandOf == w.Protagonist?.HouseId) is { } b ? "battle:" + b.Id : "") : show;

    /// <summary>The names of this saga in the mentor's words: {house}, {rank} (the head's, as the era styles it), {first} (the head's given
    /// name), {seat} and {seatAt}/{seatAtId} (the seat world and its system), {fleet}, {fleetAt}/{fleetId}, {raiders}, {raidersAt}/{raidersAtId},
    /// {heir} and {heirFirst}, {heir.he}/{heir.him}/{heir.his}, {motionBy} (the house that moved the tutorial's motion), {motion} (its
    /// name), {motionId}, {mentor}, {year}.</summary>
    /// <summary>The house's seat as the map opens on it (GalaxyMap): the holding named its seat, else its world whose id says it is the
    /// seat, else its first world.</summary>
    public static Holding? SeatOf(World w, House house) =>
        (house.SeatHoldingId.Length > 0 ? w.Holding(house.SeatHoldingId) : null)
        ?? w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderByDescending(h => h.Id.EndsWith("_seat", StringComparison.Ordinal)).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();

    public static string Words(World w, ContentDatabase content, string text)
    {
        if (text.IndexOf('{') < 0) return text;
        var cat = content.Tutorial; var head = w.Protagonist; var house = head != null ? w.House(head.HouseId) : null;
        var seat = house != null ? SeatOf(w, house) : null;
        var fleet = house != null ? w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.IsAway).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault() : null;
        string Sys(string id) => w.Galaxy?.System(id)?.Name ?? id;
        var raiders = w.Fleets.TryGetValue(TutorialSystem.RaidersId, out var rf) ? rf : null;
        string raidersAt = raiders?.SystemId ?? cat.RaidersAt;
        var heir = house != null && head != null ? (house.NamedHeirId.Length > 0 ? w.Char(house.NamedHeirId) : null) ?? DynastySystem.FindHeir(w, head) : null;
        var motion = w.Tutorial is { Motion.Length: > 0 } t ? w.Motions.FirstOrDefault(x => x.Id == t.Motion) : null;
        string motionKind = motion?.Kind ?? cat.MotionKind, motionBy = motion?.ProposerHouseId ?? cat.MotionBy;
        return text
            .Replace("{house}", house?.Name ?? "the house")
            .Replace("{rank}", house != null ? Title.StyleOf(house.Title, w.Era) : "")
            .Replace("{first}", head != null ? Events.TextRenderer.First(head.Name) : "")
            .Replace("{seatAtId}", seat?.SystemId ?? "")
            .Replace("{seatAt}", seat != null ? Sys(seat.SystemId) : "")
            .Replace("{seat}", seat?.Name ?? "your seat")
            .Replace("{fleetId}", fleet?.Id ?? "")
            .Replace("{fleetAt}", fleet != null ? Sys(fleet.SystemId) : "")
            .Replace("{fleet}", fleet?.Name ?? "your fleet")
            .Replace("{raidersAtId}", raidersAt)
            .Replace("{raidersAt}", Sys(raidersAt))
            .Replace("{raiders}", raiders?.Name ?? (cat.RaidersName.Length > 0 ? cat.RaidersName : "the raiders"))
            .Replace("{heirFirst}", heir != null ? Events.TextRenderer.First(heir.Name) : "your heir")
            .Replace("{heir.he}", heir != null ? Pronoun.He(heir) : "they")
            .Replace("{heir.him}", heir != null ? Pronoun.Him(heir) : "them")
            .Replace("{heir.his}", heir != null ? Pronoun.His(heir) : "their")
            .Replace("{heir}", heir?.Name ?? "your heir")
            .Replace("{motionId}", motion?.Id ?? "")
            .Replace("{motionBy}", w.House(motionBy)?.Name ?? "a house")
            .Replace("{motion}", content.Motions.Def(motionKind)?.Name ?? "a motion")
            .Replace("{mentor}", cat.Mentor.Name)
            .Replace("{year}", w.Turn.ToString());
    }
}
