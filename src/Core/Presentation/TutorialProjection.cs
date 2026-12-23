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
    bool AtEnd, string EndTitle, string EndSay, IReadOnlyList<string> Aims, string Sign)
{
    /// <summary>The step's number in its part, and the part's steps.</summary>
    public int InPart { get; init; }
    public int PartOf { get; init; }
    /// <summary>What the mentor says of what was just done, or "": the coach then waits to be read.</summary>
    public string After { get; init; } = "";
    /// <summary>The mentor's own face: an ancestry, and a face of it as a portrait's look says it ("face=1"); empty for one of the house's.</summary>
    public string MentorAncestry { get; init; } = "";
    public string? MentorLook { get; init; }
    /// <summary>On the closing card: what the player did, told back.</summary>
    public IReadOnlyList<string> Story { get; init; } = Array.Empty<string>();
}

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
                true, Fill(cat.Summary.Title), Fill(cat.Summary.Say), cat.Summary.Aims.Select(Fill).ToList(), Fill(cat.Summary.Sign.Length > 0 ? cat.Summary.Sign : m.Sign))
                { MentorAncestry = m.Ancestry, MentorLook = m.Face >= 0 ? "face=" + m.Face : null, Story = cat.Summary.Story.Select(l => TutorialSystem.Line(w, l)).Where(l => l is { Length: > 0 }).Select(l => Fill(l!)).ToList() };
        bool reading = TutorialSystem.Reading(step), done = TutorialSystem.IsDone(w, step);
        var part = cat.Steps.Where(s => s.Part == step.Part).ToList();
        return new CoachModel(m.Name, m.Title, m.Sex, m.Age, m.Career, t.Minimised, t.Step + 1, cat.Steps.Count, TutorialSystem.FinishedCount(w, cat), t.Skipped.Count,
            step.Id, step.Part, cat.PartName(step.Part), partAt, cat.Parts.Count,
            Fill(step.Title), Fill(TutorialSystem.Line(w, step.SayIf) ?? step.Say), Fill(TutorialSystem.Line(w, step.DoIf) ?? step.Do), reading, done, reading || done,
            Show(w, Fill(step.Show)), step.Ring.Select(Fill).ToList(), step.In, Fill(step.Hint),
            false, "", "", Array.Empty<string>(), "")
            { MentorAncestry = m.Ancestry, MentorLook = m.Face >= 0 ? "face=" + m.Face : null, InPart = part.IndexOf(step) + 1, PartOf = part.Count, After = done ? Fill(TutorialSystem.Line(w, step.After) ?? "") : "" };
    }

    /// <summary>Where Show me goes: "battle" is the battle the player's house has joined, if one is.</summary>
    private static string Show(World w, string show) =>
        show == "battle" ? (w.Joined.FirstOrDefault(b => b.HandOf == w.Protagonist?.HouseId) is { } b ? "battle:" + b.Id : "") : show;

    private static readonly System.Text.RegularExpressions.Regex Within = new(@"(?<=[a-z,] )\{(raiders|fleet)\}", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    /// <summary>The names of this saga in the mentor's words: {house}, {rank} (the head's, as the era styles it), {first} (the head's given
    /// name), {seat} and {seatAt}/{seatAtId} (the seat world and its system), {fleet}, {fleetAt}/{fleetAtId}/{fleetId}, {raiders}, {raidersAt}/{raidersAtId},
    /// {heir} and {heirFirst}, {heir.he}/{heir.him}/{heir.his}, {lawHeir} and
    /// {lawHeirFirst} (whoever the head has named), {struck} (the motion that carried against the house), {years} and {Years} (in words), {motionBy} (the house that moved the tutorial's motion), {motion} (its
    /// name), {motionId}, {mentor}, {year}.</summary>
    /// <summary>The house's seat as the map opens on it (GalaxyMap): the one seat of every screen (<see cref="WarLedger.SeatOf"/>).</summary>
    public static Holding? SeatOf(World w, House house) => WarLedger.SeatOf(w, house.Id);

    /// <summary>The key system the map lesson looks at: the content's, where this map makes a key of it; else the key nearest the seat.</summary>
    private static string GateOf(World w, TutorialCatalog cat, string seat)
    {
        if (w.Galaxy is not { } g) return "";
        var keys = g.Chokepoints();
        if (keys.Contains(cat.Gate) || keys.Count == 0 || seat.Length == 0) return cat.Gate;
        return keys.Where(k => k != seat).OrderBy(k => g.Path(seat, k)?.Count ?? int.MaxValue).ThenBy(k => k, StringComparer.Ordinal).FirstOrDefault() ?? cat.Gate;
    }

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
        var lawful = head != null ? DynastySystem.LawfulHeir(w, head) : null;
        var motion = w.Tutorial is { Motion.Length: > 0 } t ? w.Motions.FirstOrDefault(x => x.Id == t.Motion) : null;
        var threat = TutorialSystem.Threat(w); var gate = GateOf(w, cat, seat?.SystemId ?? "");
        var rivalHouse = w.House(cat.Rival); var rival = rivalHouse != null ? w.Char(rivalHouse.HeadId) : null; var kin = cat.Kin.Length > 0 ? w.Char(cat.Kin) : null;
        string gateBy = gate.Length > 0 && w.Holdings.Values.Where(h => h.SystemId == gate).OrderByDescending(h => h.Population).FirstOrDefault() is { } at && w.House(at.OwnerId) is { } keeps ? keeps.Name : "nobody";
        string motionKind = motion?.Kind ?? cat.MotionKind, motionBy = motion?.ProposerHouseId ?? cat.MotionBy;
        // a name that begins with "The" drops its capital inside a sentence ("You broke the Greywater Raiders")
        string band = raiders?.Name ?? (cat.RaidersName.Length > 0 ? cat.RaidersName : "the raiders"), ships = fleet?.Name ?? "your fleet";
        static string Low(string n) => n.StartsWith("The ") ? "the " + n[4..] : n;
        text = Within.Replace(text, m => Low(m.Value == "{raiders}" ? band : ships));
        return text
            .Replace("{house}", house?.Name ?? "the house")
            .Replace("{rank}", house != null ? Title.StyleOf(house.Title, w.Era) : "")
            .Replace("{first}", head != null ? Events.TextRenderer.First(head.Name) : "")
            .Replace("{seatAtId}", seat?.SystemId ?? "")
            .Replace("{seatAt}", seat != null ? Sys(seat.SystemId) : "")
            .Replace("{seat}", seat?.Name ?? "your seat")
            .Replace("{fleetId}", fleet?.Id ?? "")
            .Replace("{fleetAtId}", fleet?.SystemId ?? "")
            .Replace("{fleetAt}", fleet != null ? Sys(fleet.SystemId) : "")
            .Replace("{fleet}", ships)
            .Replace("{raidersAtId}", raidersAt)
            .Replace("{raidersAt}", Sys(raidersAt))
            .Replace("{raiders}", band)
            .Replace("{lawHeirFirst}", lawful != null ? Events.TextRenderer.First(lawful.Name) : "your heir").Replace("{lawHeir.him}", lawful != null ? Pronoun.Him(lawful) : "them").Replace("{lawHeir}", lawful?.Name ?? "your heir")
            .Replace("{struck}", content.Motions.Def(w.Tutorial?.Struck ?? "")?.Name ?? "a motion").Replace("{years}", Counted.Word(w.Turn)).Replace("{Years}", char.ToUpperInvariant(Counted.Word(w.Turn)[0]) + Counted.Word(w.Turn)[1..])
            .Replace("{heirFirst}", heir != null ? Events.TextRenderer.First(heir.Name) : "your heir")
            .Replace("{heir.he}", heir != null ? Pronoun.He(heir) : "they")
            .Replace("{heir.him}", heir != null ? Pronoun.Him(heir) : "them")
            .Replace("{heir.his}", heir != null ? Pronoun.His(heir) : "their")
            .Replace("{heir}", heir?.Name ?? "your heir")
            .Replace("{gateId}", gate).Replace("{gateBy}", gateBy).Replace("{gate}", Sys(gate))
            .Replace("{rivalHouse}", rivalHouse?.Name ?? "the other house").Replace("{rivalFirst}", rival != null ? Events.TextRenderer.First(rival.Name) : "they").Replace("{rival}", rival?.Name ?? "its head")
            .Replace("{kinFirst}", kin != null ? Events.TextRenderer.First(kin.Name) : "they").Replace("{kin}", kin?.Name ?? "one of the house")
            .Replace("{threatId}", threat?.Id ?? "").Replace("{threatBy}", w.House(threat?.ProposerHouseId ?? "")?.Name ?? "a house").Replace("{threat}", content.Motions.Def(threat?.Kind ?? "")?.Name ?? "a motion")
            .Replace("{motionId}", motion?.Id ?? "")
            .Replace("{motionBy}", w.House(motionBy)?.Name ?? "a house")
            .Replace("{motion}", content.Motions.Def(motionKind)?.Name ?? "a motion")
            .Replace("{mentor}", cat.Mentor.Name)
            .Replace("{year}", w.Turn.ToString());
    }
}
