using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>One of the house before a count: whether they stand, may stand, may stand in time, or may not, in words, with the one thing
/// that can be done about it before the count when there is one. <see cref="Status"/>: "stands", "can", "in_time" (barred now, but not
/// at the count, or barred by something the house can mend before it) or "barred". <see cref="Action"/>: "stand" (the head puts a name
/// down for <see cref="RungId"/>), "stand_consul", "military" (bring the fleet home), "move" (move a return from exile), or "".</summary>
public sealed record StandLine(string CharacterId, string Name, string Office, string Status, string Says, string Action = "", string RungId = "");

/// <summary>A count coming: the magistrates' ("ladder") or the consuls' ("consul"), the year it is held at the end of, how many years
/// off it is, and the house's people before it.</summary>
public sealed record ElectionWatch(string Kind, string Title, int Year, int In, IReadOnlyList<StandLine> Lines)
{
    public string When => In <= 0 ? "at the end of this year" : In == 1 ? $"at the end of next year, year {Year}" : $"at the end of year {Year}";
    /// <summary>The warning in a sentence or three: when, who may stand, and what bars the rest.</summary>
    public string Says => $"{Title} are elected {When}. " + (Lines.Count == 0 ? "Nobody of the house is of an age to stand." : string.Join(" ", Lines.Select(l => l.Says)));
}

/// <summary>The warning before each election (docs/QOL_PLAYTEST.md, item 14: "an election comes without warning, and the remedies offered
/// cannot be used in time"). A year before the year of the count, the head is told who of the house may stand and what bars the rest;
/// a remedy is offered only where it works before the count: an age reached in time, a bar that runs out in time, a fleet brought home,
/// a rung below stood for at an earlier count. The Senate window shows the same lines with a button for each remedy.</summary>
public static class ElectionWatches
{
    /// <summary>The count is this many years off, or fewer, when the window shows the warning; the news comes when it is two years off
    /// at the year's end, so that it is read at the start of the year before the count's.</summary>
    public const int Ahead = 2, MostLines = 6;

    public static List<ElectionWatch> Of(World w, OfficeCatalog offices, int within = Ahead)
    {
        var list = new List<ElectionWatch>(); var me = w.Protagonist; var house = me != null ? w.House(me.HouseId) : null;
        if (me is not { Alive: true } || house == null || w.IsImperium || w.Emergency != null || !PolitySystem.InReach(w, house.Id)) return list;
        if (LadderSystem.Active(w, offices) && offices.Rungs.Count > 0 && LadderSystem.CountIn(w, offices) is var lin && lin <= within) list.Add(Ladder(w, offices, me, house, lin));
        if (ElectionSystem.ConsulOffices(offices).FirstOrDefault() is { } consul && ElectionSystem.CountIn(w) is var cin && cin <= within) list.Add(Consul(w, offices, consul, me, house, cin));
        return list;
    }

    /// <summary>At the year's end, after the year's deaths (TurnController, persona playtest round 1, H-12: the brief put forward for consul a
    /// man who had died the same night): the news of a count that is two years off, read at the start of the year before it.</summary>
    public static void Warn(World w, OfficeCatalog offices)
    {
        Struck(w, offices);
        foreach (var watch in Of(w, offices).Where(x => x.In == Ahead))
            w.Tell(watch.Lines.Any(l => l.Status is "can" or "in_time") ? "info" : "warn", watch.Says, watch.Kind == "consul" ? "senate:offices" : "senate:ladder");
    }

    /// <summary>The one the house put forward for consul, written down when the house declares (StandForConsulCommand).</summary>
    public static string NomineeFlag(string houseId, string characterId) => $"consul_nominee:{houseId}:{characterId}";
    public static void Named(World w, string houseId, string? characterId)
    {
        w.WorldFlags.RemoveWhere(f => f.StartsWith($"consul_nominee:{houseId}:", StringComparison.Ordinal));
        if (!string.IsNullOrEmpty(characterId)) w.WorldFlags.Add(NomineeFlag(houseId, characterId));
    }
    /// <summary>A nominee for consul who has died is struck from the list, and the brief says so, with who stands for the house now.</summary>
    public static void Struck(World w, OfficeCatalog offices)
    {
        var me = w.Protagonist; if (me == null) return; string prefix = $"consul_nominee:{me.HouseId}:";
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).ToList())
        {
            var dead = w.Char(f[prefix.Length..]); if (dead is { Alive: true } && dead.HouseId == me.HouseId) continue;
            w.WorldFlags.Remove(f); if (dead == null) continue;
            var consul = ElectionSystem.ConsulOffices(offices).FirstOrDefault(); var now = consul != null && w.HasFlag(ElectionSystem.StandFlag(me.HouseId)) ? OfficeSystem.Candidate(w, consul, me.HouseId) : null;
            if (now != null) Named(w, me.HouseId, now.Id);
            string why = dead.Alive ? $"{Pronoun.He(dead)} is no longer of the house" : $"{Pronoun.He(dead)} is dead";
            w.Log($"{dead.Name}'s name is struck from the consular list: {why}." + (now != null ? $" {(now.Id == me.Id ? "You stand" : now.Name + " stands")} for the house in {Pronoun.His(dead)} place." : " Nobody of the house can stand in " + Pronoun.His(dead) + " place."));
        }
    }

    private static IEnumerable<Character> People(World w, House house, Character me) =>
        w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= LadderSystem.Adult && !c.Flags.Contains(LifeSystem.RetiredChar) && !c.Flags.Contains(DynastySystem.HiddenFlag))
            .OrderByDescending(c => c.Id == me.Id).ThenByDescending(c => c.CareerRank).ThenBy(c => c.Id, StringComparer.Ordinal);

    private static ElectionWatch Ladder(World w, OfficeCatalog offices, Character me, House house, int ahead)
    {
        int year = w.Turn + ahead; var lines = new List<StandLine>();
        foreach (var c in People(w, house, me))
        {
            bool you = c.Id == me.Id; string name = you ? "You" : c.Name;
            if (w.Candidacies.FirstOrDefault(x => x.CharacterId == c.Id) is { } cd && offices.Rung(cd.RungId) is { } standing)
            { lines.Add(new StandLine(c.Id, c.Name, standing.Name, "stands", $"{name} {(you ? "stand" : "stands")} for {Lower(standing.Name)}.")); continue; }
            if (LadderSystem.Next(w, offices, c) is { } next)
            {
                lines.Add(new StandLine(c.Id, c.Name, next.Name, "can", you ? $"You may stand for {Lower(next.Name)}." : $"{c.Name} may stand for {Lower(next.Name)}: it is for {Pronoun.Him(c)} to put {Pronoun.His(c)} name down, and you may speak for {Pronoun.Him(c)} once {Pronoun.He(c)} has.", you ? "stand" : "", next.Id));
                continue;
            }
            int at = c.Cursus.Select(id => IndexOf(offices, id)).DefaultIfEmpty(-1).Max() + 1; if (at >= offices.Rungs.Count) continue;   // the top of the ladder: the consulship is its own count
            var aim = offices.Rungs[at]; string? bar = LadderSystem.Bar(w, offices, c, aim); if (bar == null) continue;
            if (Barred(w, offices, c, aim, bar, year, you) is { } line) lines.Add(line);
        }
        // every one who stands or may, then those a remedy reaches in time, then the rest: the head is always said
        var said = lines.Where(l => l.CharacterId == me.Id).Concat(lines.Where(l => l.CharacterId != me.Id && l.Status is "stands" or "can"))
            .Concat(lines.Where(l => l.CharacterId != me.Id && l.Status == "in_time")).Concat(lines.Where(l => l.CharacterId != me.Id && l.Status == "barred").Take(2)).Take(MostLines).ToList();
        return new ElectionWatch("ladder", "The magistrates", year, ahead, said);
    }

    /// <summary>What bars one of the house from the next rung, and whether anything mends it before the count.</summary>
    private static StandLine? Barred(World w, OfficeCatalog offices, Character c, RungDef aim, string bar, int year, bool you)
    {
        string name = you ? "You" : c.Name, rung = Lower(aim.Name);
        int asked = SenateActs.AgeFor(w, aim.MinAge);
        bool service = c.CareerRank >= aim.MinRank && c.CareerTrack.Length > 0, below = aim.Requires.Length == 0 || c.Cursus.Contains(aim.Requires);
        if (!service)
            return you ? new StandLine(c.Id, c.Name, aim.Name, "barred", $"You have no place in a service, and nothing gives you one before the count.") : null;   // one of the house with no service is no candidate: said for the head alone
        if (!below)
            return new StandLine(c.Id, c.Name, aim.Name, "barred", $"{name} must first have been {Lower(offices.Rung(aim.Requires)?.Name ?? aim.Requires)} to stand for {rung}, and that is filled at this same count.");
        if (bar.StartsWith("not before ", StringComparison.Ordinal))
        {
            int then = w.Turn + (asked - c.Age);
            return then <= year
                ? new StandLine(c.Id, c.Name, aim.Name, "in_time", $"{name} {(you ? "are" : "is")} {asked} in year {then}, in time to stand for {rung} before the count.")
                : new StandLine(c.Id, c.Name, aim.Name, "barred", $"{name} {(you ? "are" : "is")} not {asked} until year {then}, too late to stand for {rung} at this count.");
        }
        if (w.Counter(LadderSystem.BarredKey(c.Id)) is var until && until > w.Turn)
            return until <= year
                ? new StandLine(c.Id, c.Name, aim.Name, "in_time", $"{name} may stand again from year {until}, in time for this count.")
                : new StandLine(c.Id, c.Name, aim.Name, "barred", $"{name} may not stand until year {until}, after this count.");
        if (TriumphSystem.AwayRefusal(w, c) is { } away && away == bar)
            return new StandLine(c.Id, c.Name, aim.Name, "in_time", $"{name} {(you ? "command" : "commands")} away from the capital: bring the fleet to the capital, or give up the command, before the count, and {(you ? "you" : Pronoun.He(c))} may stand for {rung}.", "military");
        if (ChargeSystem.Abroad(w, c))
            return w.Turn + 1 < year
                ? new StandLine(c.Id, c.Name, aim.Name, "in_time", $"{name} {(you ? "are" : "is")} in exile: a return moved this year is voted at the end of next year, in time to stand for {rung}.", "move")
                : new StandLine(c.Id, c.Name, aim.Name, "barred", $"{name} {(you ? "are" : "is")} in exile, and a return moved now is voted too late for this count.");
        return null;
    }

    private static ElectionWatch Consul(World w, OfficeCatalog offices, OfficeDef consul, Character me, House house, int ahead)
    {
        int year = w.Turn + ahead; var lines = new List<StandLine>(); string Name(Character c) => c.Id == me.Id ? "You" : c.Name;
        var who = OfficeSystem.Candidate(w, consul, house.Id);
        if (ElectionSystem.IsConsul(w, offices, house.Id)) lines.Add(new StandLine("", house.Name, consul.Name, "barred", "Your house holds the consulship, and a consul may not stand again at the next count."));
        else if (w.HasFlag(ElectionSystem.StandFlag(house.Id)) && who != null) lines.Add(new StandLine(who.Id, who.Name, consul.Name, "stands", $"{(who.Id == me.Id ? "You stand" : who.Name + " stands")} for consul for the house."));
        else if (ElectionSystem.Eligible(w, offices, house.Id) && who != null)
            lines.Add(new StandLine(who.Id, who.Name, consul.Name, "can", who.Id == me.Id ? "You may stand for consul." : $"{who.Name} may stand for consul for the house, if you put {Pronoun.Him(who)} forward.", "stand_consul"));
        else if (CaesarSystem.Enemy(w, house.Id) is true && w.Counter(CaesarSystem.EnemyKey(house.Id)) is var enemyTill)
            lines.Add(new StandLine("", house.Name, consul.Name, enemyTill <= year ? "in_time" : "barred", $"Your house is an enemy of the Reach until year {enemyTill}{(enemyTill <= year ? ", in time to stand at this count" : ", after this count")}."));
        else if (TriumphSystem.ConsulAwayOne(w, offices, house.Id) is { } away)
            lines.Add(new StandLine(away.Id, away.Name, consul.Name, "in_time", $"{Name(away)} {(away.Id == me.Id ? "command" : "commands")} away from the capital: bring the fleet to the capital, or give up the command, before the count, and the house may stand for consul.", "military"));
        else if (OfficeSystem.Candidate(w, consul, house.Id, evenAway: true) != null)
            lines.Add(new StandLine("", house.Name, consul.Name, "barred", "Your house held the consulship at the last count, and may not stand again at this one."));
        else
        {
            // nobody qualified: one who has the rung below and comes of age in time, or one who may win that rung at an earlier count
            int asked = SenateActs.AgeFor(w, consul.MinAge); var ladderAt = LadderSystem.Active(w, offices) ? w.Turn + LadderSystem.CountIn(w, offices) : int.MaxValue;
            var req = consul.Requires.Length > 0 ? offices.Rung(consul.Requires) : null;
            foreach (var c in People(w, house, me).Where(c => (consul.Track.Length == 0 || c.CareerTrack == consul.Track) && c.CareerRank >= consul.MinRank))
            {
                if (lines.Count >= 3) break;
                int then = w.Turn + Math.Max(0, asked - c.Age);
                if (req == null || c.Cursus.Contains(req.Id))
                { if (then <= year) lines.Add(new StandLine(c.Id, c.Name, consul.Name, "in_time", $"{Name(c)} {(c.Id == me.Id ? "are" : "is")} {asked} in year {then}, in time to stand for consul.")); continue; }
                if (ladderAt < year && then <= year && LadderSystem.Bar(w, offices, c, req) == null)
                    lines.Add(new StandLine(c.Id, c.Name, req.Name, "in_time", $"{Name(c)} may stand for {Lower(req.Name)} at the count at the end of year {ladderAt}; elected, {(c.Id == me.Id ? "you" : Pronoun.He(c))} may stand for consul at this one.", c.Id == me.Id ? "stand" : "", req.Id));
            }
            if (lines.Count == 0) lines.Add(new StandLine("", house.Name, consul.Name, "barred", $"Nobody of the house may stand: a consul must be {OfficeSystem.Wants(offices, consul, w)}, and nobody of the house will be before the count."));
        }
        return new ElectionWatch("consul", "The consuls", year, ahead, lines);
    }

    private static int IndexOf(OfficeCatalog offices, string rungId) { for (int i = 0; i < offices.Rungs.Count; i++) if (offices.Rungs[i].Id == rungId) return i; return -1; }
    private static string Lower(string s) => s.ToLowerInvariant();
}
