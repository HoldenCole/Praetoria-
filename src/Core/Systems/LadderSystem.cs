using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The ladder of offices (docs/LADDER.md): the magistracies below the consulship. A rung is held by a PERSON, not a house, for a
/// term; it is filled by election every fifth year; it asks an age and, above the first, a rung already held. Nobody stands for
/// consul who has not been praetor. Every house puts forward whoever of its people is qualified and best; in the player's house a
/// person stands for themselves if it is what they want, the head may stand, and the head may put weight behind any of them.
/// <para>The houses vote with their weight in the chamber, for their own, then their patron's, then their party's candidate,
/// then whoever their head likes best; and a candidate carries something of their own besides: how they speak, how they are
/// liked, how far they have risen.</para>
/// Holding a rung pays a little, teaches the work, is written into the life, and adds to the house's standing in the Senate for
/// good. There is no ladder under a throne. RNG-free.
/// </summary>
public static partial class LadderSystem
{
    public const string Quaestor = "quaestor", Aedile = "aedile", Praetor = "praetor";
    public const int StandInfluence = 2, BackInfluence = 2, BackVotes = 6, Adult = DynastySystem.AgeOfMajority;
    // deeds
    public const string HeldFlag = "ladder_election_held", ElectedFlag = "ladder_elected", LostFlag = "ladder_lost", KinElectedFlag = "kin_elected", GamesFlag = "games_given";
    // each year
    public const string StandingFlag = "standing_for_office", MagistrateFlag = "is_magistrate", AedileFlag = "is_aedile";
    public const string ElectedChar = "newly_elected", StandingChar = "standing_for_office";
    public const string BlamedFlag = "kin_blames_the_head", BlamesChar = "blames_the_head"; public const int BlameRegard = 10;
    private static readonly string[] DeedFlags = { PatronFlag, FellOutFlag, TakenAlongFlag, HeldMineFlag, CastingFlag, HeldFlag, ElectedFlag, LostFlag, KinElectedFlag, GamesFlag, ExposedFlag, KinExposedFlag, BlamedFlag, AuditFoundFlag, OverturnedForUsFlag, AbsentFlag, RemittedFlag, SilencedFlag, DeskExposedFlag, TrustFellFlag, TrustRestoredFlag, JuniorCaughtFlag, SpokenForFlag, ChairFlag, ProsecutionWonFlag, ProsecutionLostFlag, BribeRefusedFlag, BribeOutFlag, KinAcquittedFlag, SuitWonFlag, SuitLostFlag, ChargeAdmittedFlag };

    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }

    public static bool Active(World w, OfficeCatalog offices) => !w.IsImperium && offices.Rungs.Count > 0;
    /// <summary>Every fifth year, or the year after emergency powers under which one fell due are laid down. Never while they run: no
    /// election is held under them (docs/EMERGENCY.md), and the magistrates sit on until it is.</summary>
    public static bool Due(World w, OfficeCatalog offices)
    {
        if (!Active(w, offices) || w.Turn <= 0) return false;
        if (w.Emergency is { } e && e.Terms != ConsulSystem.Narrow) { if (w.Turn % offices.LadderEvery == 0) e.SkippedLadder = true; return false; }   // on the short terms the Senate keeps its elections (D-01)
        return w.Turn % offices.LadderEvery == 0 || w.Counter(OwedKey) > 0;
    }
    public const string OwedKey = "ladder_election_owed";
    /// <summary>For a screen, in the year being played: how many years until the count. Nought in the year it is held at the end of
    /// (docs/PLAYTHROUGH.md: the election year itself read "in 5 years", and the alert came a year early and not in the year).</summary>
    public static int CountIn(World w, OfficeCatalog offices) => (offices.LadderEvery - w.Turn % offices.LadderEvery) % offices.LadderEvery;
    public static int NextIn(World w, OfficeCatalog offices) => w.Turn % offices.LadderEvery == 0 ? offices.LadderEvery : offices.LadderEvery - w.Turn % offices.LadderEvery;
    public static OfficeHolding? Seat(World w, string characterId) => w.Magistrates.FirstOrDefault(m => m.CharacterId == characterId);
    public static List<OfficeHolding> Holders(World w, string rungId) => w.Magistrates.Where(m => m.OfficeId == rungId && w.Char(m.CharacterId) is { Alive: true }).OrderBy(m => m.CharacterId, StringComparer.Ordinal).ToList();   // never the dead (round 4, politician B1)

    /// <summary>The year's deaths, at once (round 4, politician B1: "dead magistrates still sit", a praetor dead in the Chronicle still
    /// sitting on the Ladder until the next year's turn): a magistrate who has died gives up the seat the day of it. Run after the
    /// year's deaths, as <see cref="OfficeSystem.Deaths"/>; the yearly tick does the same for a death at any other step.</summary>
    public static void Deaths(World w, OfficeCatalog offices)
    {
        foreach (var m in w.Magistrates.Where(m => w.Char(m.CharacterId) is not { Alive: true }).ToList())
        {
            Unseat(w, m.CharacterId);
            if (w.Char(m.CharacterId) is { } dead) w.Log($"The seat of {offices.Rung(m.OfficeId)?.Name.ToLowerInvariant() ?? "a magistrate"} that {dead.Name} held is empty at {Pronoun.His(dead)} death.");
        }
    }

    /// <summary>Someone who opens a saga already of an age and a rank to have climbed some of the ladder has climbed it. Once.</summary>
    public static void Seed(World w)
    {
        // the Reach's trust in its magistrates is written down from the first, so that a report which moves it by a point moves it from
        // where it stands (60) and not from nought: the count read again cost the squares their whole trust in a game where nothing had moved it yet
        w.WorldCounters.TryAdd(TrustKey, TrustStart);
        if (w.Counter("cursus_seeded") != 0) return; w.WorldCounters["cursus_seeded"] = 1;
        foreach (var c in w.Characters.Values.Where(c => c.Cursus.Count == 0 && c.CareerRank >= 1))
        {
            if (c.Age >= 28) c.Cursus.Add(Quaestor);
            if (c.Age >= 36 && c.CareerRank >= 2) c.Cursus.Add(Praetor);
        }
    }

    /// <summary>A saga does not open on an empty bench: the seats are filled from those who have already climbed, one of a house to
    /// a rung, the best first. The player's house is left to win its own. Once; they sit until the first election.</summary>
    public static void Open(World w, OfficeCatalog offices)
    {
        if (w.Counter("magistrates_seated") != 0) return; w.WorldCounters["magistrates_seated"] = 1;
        if (!Active(w, offices) || w.Magistrates.Count > 0) return;
        var mine = w.Protagonist?.HouseId; var taken = new HashSet<string>();
        foreach (var rung in offices.Rungs.Reverse())
        {
            var houses = new HashSet<string>();
            var fit = w.LivingCharacters().Where(c => c.HouseId != mine && !World.Outsider(c.HouseId) && !taken.Contains(c.Id) && c.Age >= rung.MinAge && c.CareerRank >= rung.MinRank && c.CareerTrack.Length > 0
                    && (rung.Requires.Length == 0 || c.Cursus.Contains(rung.Requires)) && (rung.Id == Praetor ? c.Cursus.Contains(Praetor) : !c.Cursus.Contains(Praetor))
                    && !c.Flags.Contains(LifeSystem.RetiredChar) && !c.Flags.Contains(DynastySystem.HiddenFlag))
                .OrderByDescending(Merit).ThenBy(c => c.Id, StringComparer.Ordinal);
            foreach (var c in fit)
            {
                if (houses.Count >= rung.Seats) break; if (!houses.Add(c.HouseId)) continue;
                taken.Add(c.Id); if (!c.Cursus.Contains(rung.Id)) c.Cursus.Add(rung.Id);
                w.Magistrates.Add(new OfficeHolding { OfficeId = rung.Id, HouseId = c.HouseId, CharacterId = c.Id, SinceTurn = w.Turn });
            }
        }
    }

    /// <summary>Why this person may not stand for this rung, or null.</summary>
    public static string? Bar(World w, OfficeCatalog offices, Character? c, RungDef? rung)
    {
        if (c?.Alive != true || rung == null) return "no such office";
        if (!Active(w, offices)) return "there are no elections under a throne";
        if (!PolitySystem.InReach(w, c.HouseId)) return "the house has left the Reach";
        if (ChargeSystem.AbroadSays(w, c, c.Id == w.ProtagonistId) is { } away) return away;
        if (w.Counter(BarredKey(c.Id)) > w.Turn) return $"{Pronoun.Says(w, c, "were", "was")} {(w.OfficeRecord.Any(d => d.CharacterId == c.Id && d.What == BoughtElection && d.Answered) ? "convicted of buying an election" : "removed from office for taking money")}, and may not stand until year {w.Counter(BarredKey(c.Id))}";
        if (SenateActs.AgeFor(w, rung.MinAge) is var asked && c.Age < asked) return asked == rung.MinAge ? $"not before {asked}" : $"not before {asked}: {SenateActs.LawName(w, SenateActs.OfficeAge)} asks {asked} where the custom asked {rung.MinAge}";
        if (c.CareerRank < rung.MinRank || c.CareerTrack.Length == 0) return $"{Pronoun.Says(w, c, "must", "must")} first have a place in a service";
        if (rung.Requires.Length > 0 && !c.Cursus.Contains(rung.Requires)) return $"{Pronoun.Says(w, c, "must", "must")} first have been {offices.Rung(rung.Requires)?.Name.ToLowerInvariant() ?? rung.Requires}";
        if (c.Cursus.Contains(rung.Id)) return $"{Pronoun.Says(w, c, "have", "has")} held it";
        int at = IndexOf(offices, rung.Id); if (c.Cursus.Any(id => IndexOf(offices, id) > at)) return $"{Pronoun.Says(w, c, "have", "has")} already gone higher";
        if (c.Flags.Contains(LifeSystem.RetiredChar) || c.Flags.Contains(DynastySystem.HiddenFlag)) return $"{Pronoun.Says(w, c, "have", "has")} laid {(c.Id == w.ProtagonistId ? "your" : Pronoun.His(c))} work down";
        if (c.Flags.Contains(LifeSystem.FrailChar)) return $"{Pronoun.Says(w, c, "are", "is")} too frail to sit";   // a frail magistrate's seat lapses at once, so one elected frail would never sit (persona playtest, round 2, D-04)
        return TriumphSystem.AwayRefusal(w, c);   // one who commands away from the capital stands only by the Senate's leave (docs/LADDER.md)
    }

    /// <summary>Those chosen at the last count of a rung who do not sit in it now, and why (persona playtest, round 2, D-04: "the count
    /// elected four; the Ladder shows three and 1 seat empty"): died, too frail, removed for taking money or convicted, in exile, gone
    /// from the Reach. Nothing when every one chosen sits.</summary>
    public static List<(CountRecord who, string why)> EmptySeats(World w, string rungId)
    {
        var list = new List<(CountRecord, string)>();
        if (w.Counts.Where(r => r.RungId == rungId).Select(r => r.Turn).DefaultIfEmpty(-1).Max() is var last && last < 0) return list;
        foreach (var r in w.Counts.Where(r => r.RungId == rungId && r.Turn == last && r.Won).OrderByDescending(r => r.Votes).ThenBy(r => r.CharacterId, StringComparer.Ordinal))
        {
            if (w.Magistrates.Any(m => m.CharacterId == r.CharacterId && m.OfficeId == rungId)) continue;
            var c = w.Char(r.CharacterId);
            string why = c is not { Alive: true } ? $"{(c != null ? Pronoun.He(c) : "they")} died"
                : c.Flags.Contains(LifeSystem.FrailChar) ? $"{Pronoun.He(c)} {Pronoun.Was(c)} too frail to sit"
                : ChargeSystem.Abroad(w, c) ? $"{Pronoun.He(c)} went into exile"
                : w.Counter(BarredKey(c.Id)) > w.Turn ? $"{Pronoun.He(c)} {Pronoun.Was(c)} put out of office, and may not sit until year {w.Counter(BarredKey(c.Id))}"
                : !PolitySystem.InReach(w, c.HouseId) ? $"{Pronoun.His(c)} house left the Reach"
                : $"{Pronoun.He(c)} gave the seat up";
            list.Add((r, why));
        }
        return list;
    }

    private static int IndexOf(OfficeCatalog offices, string rungId) { for (int i = 0; i < offices.Rungs.Count; i++) if (offices.Rungs[i].Id == rungId) return i; return -1; }

    /// <summary>The highest rung this person could stand for now.</summary>
    public static RungDef? Next(World w, OfficeCatalog offices, Character c) => offices.Rungs.Reverse().FirstOrDefault(r => Bar(w, offices, c, r) == null);

    /// <summary>What a candidate brings of their own: how they speak, how they are liked, how far they have risen, what they have done.</summary>
    public static int Merit(Character c) => c.Skill("oratory") * 2 + c.Skill("charisma") * 2 + c.CareerRank * 2 + LifeSystem.Renown(c) / 6 + AcademySystem.Laurels(c);

    /// <summary>Everyone standing for a rung: from each other house its best qualified person, about two houses in three; from the
    /// player's house those who have said they will stand. At the count, <paramref name="stood"/> is everyone who stood for a higher
    /// rung this year: a person stands for one rung at a count (persona playtest, round 2, D-03: "third in both the praetor and the
    /// aedile counts"), so they are not put up again for a lower one, and their house puts up the best of those whose rung it is.</summary>
    public static List<Character> Candidates(World w, OfficeCatalog offices, RungDef rung, ISet<string>? stood = null)
    {
        var mine = w.Protagonist?.HouseId; var list = new List<Character>();
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != mine).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (SitsOut(h, rung, ComingTerm(w, offices))) continue;
            // a person stands for the highest rung open to them, so a house's best is not wasted on a lower one; at the count, one the
            // house did not put up for a higher rung may stand for this, if the house has nobody whose rung it is. One who stood higher
            // this year, chosen or not, is not put up for this as well: one person, one rung at a count
            var best = w.LivingCharacters().Where(c => c.HouseId == h.Id && Bar(w, offices, c, rung) == null && (stood == null ? Next(w, offices, c)?.Id == rung.Id : !stood.Contains(c.Id)))
                .OrderByDescending(c => Next(w, offices, c)?.Id == rung.Id).ThenByDescending(Merit).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (best != null) list.Add(best);
        }
        foreach (var cd in w.Candidacies.Where(cd => cd.RungId == rung.Id))
            if (w.Char(cd.CharacterId) is { } c && c.HouseId == mine && Bar(w, offices, c, rung) == null && (stood == null || !stood.Contains(c.Id))) list.Add(c);
        return list;
    }

    // ---------------- what a candidate did for the count in a report (docs/events/votes.md, "Promises", the office group) ----------------
    /// <summary>The Canvass: went to every door (two votes), or spent a little where it would be remembered (three, as a modest
    /// canvass buys for less). The Count Goes Against You: congratulated the winner (two at the next count). Each is read at the next
    /// count of the ladder and goes with it.</summary>
    public const string DoorsChar = "canvassed_every_door", CoinChar = "canvassed_with_coin", GraceChar = "lost_with_grace";
    public const int DoorsVotes = 2, CoinVotes = 3, GraceVotes = 2;
    public static int ReportVotes(Character c) => (c.Flags.Contains(DoorsChar) ? DoorsVotes : 0) + (c.Flags.Contains(CoinChar) ? CoinVotes : 0) + (c.Flags.Contains(GraceChar) ? GraceVotes : 0);

    /// <summary>The count: each house's weight to a candidate (its own, its patron's, its bench's, the one its head likes best, or, bound only
    /// by its bench or its liking, one much the abler: <see cref="AblerThan"/>), and each candidate's own merit, backing and canvass.</summary>
    public static Dictionary<string, int> Tally(World w, OfficeCatalog offices, RungDef rung, List<Character> candidates, Func<string, int> weight)
    {
        var tally = candidates.ToDictionary(c => c.Id, c => Merit(c) + TrustVotes(w, c, rung.Id) + LifeSystem.TieVotes(w, c.HouseId) + AttendanceVotes(w, c) + (w.Candidacies.FirstOrDefault(cd => cd.CharacterId == c.Id && cd.RungId == rung.Id)?.Backing ?? 0) + w.Counter(OrderSystem.CanvassKey(c.HouseId))
            + CampaignVotesFor(w, c, rung.Id) + (WealthSystem.AtTheCapital(w, c.Id) ? WealthSystem.TownHouseVotes : 0) + ReportVotes(c));   // coin behind their canvass, and a house at the capital to canvass from (docs/WEALTH.md); what they did for it in a report
        if (candidates.Count == 0) return tally;
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var party = FactionSystem.Of(w, h.Id); var head = Economy.HeadOf(w, h);
            int Liking(Character c) => head != null && w.House(c.HouseId) is { } ch && Economy.HeadOf(w, ch) is { } chead ? w.GetRelationship(head.Id, chead.Id)?.Disposition ?? 0 : 0;
            var vote = candidates.Where(c => c.HouseId == h.Id).OrderByDescending(Merit).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault()
                ?? (h.PatronId.Length > 0 ? candidates.Where(c => c.HouseId == h.PatronId).OrderByDescending(Merit).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() : null);
            if (vote == null)
            {
                // bound only by its bench (not leading it) or by liking, a house goes to one much the abler (docs/LADDER.md, "Merit, and the abler candidate")
                var bound = (party != null ? candidates.Where(c => party.Members.Contains(c.HouseId)).OrderByDescending(Merit).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() : null)
                    ?? candidates.OrderByDescending(Liking).ThenByDescending(Merit).ThenBy(c => c.Id, StringComparer.Ordinal).First();
                bool leads = party != null && party.LeaderHouseId == h.Id && party.Members.Contains(bound.HouseId);
                vote = (leads ? null : AblerThan(w, h, bound, candidates)) ?? bound;
            }
            tally[vote.Id] += weight(h.Id);
        }
        // a candidate a scandal costs more votes than they had is counted none, never fewer (the playtest of 2026-12, W31: "−4")
        foreach (var id in tally.Keys.ToList()) tally[id] = Math.Max(0, tally[id]);
        return tally;
    }

    /// <summary>The election: every rung's term ends, and every rung is filled from those standing.</summary>
    public static void Hold(World w, OfficeCatalog offices, Func<string, int> weight)
    {
        if (!Active(w, offices)) return;
        // the suits and charges due before the bench this year are heard by the praetors who sit this year, before the count replaces
        // them (the playtest of 2026-12, B9: a suit named for one praetor was heard by the praetor-elect; W26: one convicted at the year's
        // end could be elected first): the year's business after the count finds them heard
        HearHeld(w, offices); HearCharges(w, offices);
        var p = w.Protagonist; var mine = p?.HouseId; var taken = new HashSet<string>(); var stood = new HashSet<string>(); var lines = new List<string>(); var empty = new List<string>();
        var sat = w.Magistrates.Where(m => mine != null && m.HouseId == mine).Select(m => (m.CharacterId, m.OfficeId)).ToList();   // whose term ends now, to be told (persona playtest E5)
        w.Magistrates.Clear(); w.Counts.Clear(); w.WorldCounters.Remove(OwedKey);
        foreach (var rung in offices.Rungs.Reverse())   // the highest first: someone who could have a greater rung is not also given a lesser
        {
            var candidates = Candidates(w, offices, rung, stood).Where(c => !taken.Contains(c.Id)).ToList(); stood.UnionWith(candidates.Select(c => c.Id));
            var tally = Tally(w, offices, rung, candidates, weight);
            var winners = candidates.OrderByDescending(c => tally[c.Id]).ThenBy(c => c.Id, StringComparer.Ordinal).Take(rung.Seats).ToList();
            foreach (var c in candidates) w.Counts.Add(new CountRecord { Turn = w.Turn, RungId = rung.Id, Rung = rung.Name, CharacterId = c.Id, Name = c.Name, HouseId = c.HouseId, Votes = tally[c.Id], Won = winners.Contains(c) });
            foreach (var c in winners)
            {
                taken.Add(c.Id); w.Magistrates.Add(new OfficeHolding { OfficeId = rung.Id, HouseId = c.HouseId, CharacterId = c.Id, SinceTurn = w.Turn });
                if (!c.Cursus.Contains(rung.Id)) c.Cursus.Add(rung.Id);
                LifeSystem.Note(w, c, "office", $"Elected {rung.Name.ToLowerInvariant()}.");
                if (c.HouseId == mine) { c.Flags.Add(ElectedChar); if (c.Id == p!.Id) Mark(w, ElectedFlag); else Mark(w, KinElectedFlag); }
            }
            VoteMarks.LadderCounted(w, candidates, winners, mine, tally);   // who beat one of the house, and who one of the house beat (docs/events/votes.md)
            var wordBroken = candidates.Where(c => c.HouseId == mine && SpeakJudged(w, offices, c, rung.Id)).Select(c => c.Id).ToHashSet();   // the head's word to speak for them this time (LadderSystem.Word.cs)
            foreach (var c in winners.Where(c => c.HouseId == mine && c.Id != p!.Id && (w.Candidacies.FirstOrDefault(cd => cd.CharacterId == c.Id)?.Backing ?? 0) > 0))
            { RegardBook.Move(w, c.Id, p!.Id, 6, RegardBook.Ladder); }   // one who was spoken for and won knows what they owe
            foreach (var c in candidates.Where(c => c.HouseId == mine && !winners.Contains(c)))
            {
                AmbitionSystem.Setback(w, c, $"Stood for {rung.Name.ToLowerInvariant()} and was not chosen.");   // written into their life; it costs them, and counts against what they want
                if (c.Id == p!.Id) Mark(w, LostFlag);
                else if ((w.Candidacies.FirstOrDefault(cd => cd.CharacterId == c.Id)?.Backing ?? 0) == 0 && CampaignOf(w, c.Id) == null && w.Candidacies.Any(cd => cd.CharacterId == c.Id))
                {
                    // they stood, the head said nothing for them, and they lost: it is the head they blame (a word broken to them is that blame, counted once)
                    if (!wordBroken.Contains(c.Id)) { RegardBook.Move(w, c.Id, p.Id, -BlameRegard, RegardBook.Ladder); }
                    c.Flags.Add(BlamesChar); Mark(w, BlamedFlag);
                    w.Log($"{c.Name} stood alone and lost, and says so: {p.Name} did not speak one word for {Pronoun.Him(c)}.");
                }
                w.Log($"{c.Name} stood for {rung.Name.ToLowerInvariant()} and was not chosen ({Counted.Figure(tally[c.Id])} against {Counted.Figure(winners.Count > 0 ? tally[winners[^1].Id] : 0)}).");
            }
            // a count's figure with the true minus: one who stood with nobody's weight behind them and a poor name may count below nought,
            // and with too few standing still sits (THE COUNT says the same figure)
            if (winners.Count > 0) lines.Add($"{rung.Name.ToLowerInvariant()}s {string.Join(", ", winners.Select(c => $"{c.Name} ({Counted.Figure(tally[c.Id])})"))}");
            int unfilled = rung.Seats - winners.Count;
            if (unfilled > 0) empty.Add($"too few stood for {rung.Name.ToLowerInvariant()}: {Counted.Of(unfilled, "seat")} {(unfilled == 1 ? "stands" : "stand")} empty");
        }
        CampaignsCounted(w, taken); w.Candidacies.Clear(); Mark(w, HeldFlag);
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith("backed_in:", StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k);
        foreach (var c in w.Characters.Values) { c.Flags.Remove(DoorsChar); c.Flags.Remove(CoinChar); c.Flags.Remove(GraceChar); }   // a canvass and a good grace count at the one count
        if (lines.Count > 0) w.Log($"The Reach elects its magistrates: {string.Join("; ", Enumerable.Reverse(lines))}.");
        if (p == null) return;
        // the house is told of the election, of a seat left empty, and of each of its own whose term ended and who sits no more (persona
        // playtest E5: "the magistrate election is never reported; Ysolde loses her praetor seat silently")
        string elected = lines.Count > 0 ? $"The Reach has elected its magistrates: {string.Join("; ", Enumerable.Reverse(lines))}." : "The Reach has held its election, and nobody stood.";
        if (empty.Count > 0) { string left = string.Join("; ", Enumerable.Reverse(empty)); elected += $" {char.ToUpperInvariant(left[0])}{left[1..]}."; }
        w.Tell("info", elected, CountGo);
        foreach (var (id, office) in sat)
        {
            if (w.Magistrates.Any(m => m.CharacterId == id) || w.Char(id) is not { Alive: true } c) continue;
            string rung = offices.Rung(office)?.Name.ToLowerInvariant() ?? "magistrate";
            w.Tell("info", c.Id == p.Id ? $"Your term as {rung} is over, and you sit no more." : $"{c.Name}'s term as {rung} is over, and {Pronoun.He(c)} {Pronoun.Verb(c, "sit", "sits")} no more.", CountGo, c.Id);
        }
    }

    // ---------------- what the head and their own can do ----------------

    public static string? StandRefusal(World w, OfficeCatalog offices, Character? head, Character? who, string rungId)
    {
        if (head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId) return "not of your house";
        if (who.Id != head.Id) return $"whether {Pronoun.He(who)} {Pronoun.Verb(who, "stand", "stands")} is {Pronoun.His(who)} own affair";
        if (w.Candidacies.Any(c => c.CharacterId == who.Id)) return "you are standing already";
        return Bar(w, offices, who, offices.Rung(rungId)) ?? ConsulClash(w, offices, who);   // one stands at one count a year (LadderSystem.Merit.cs)
    }
    public static void Stand(World w, OfficeCatalog offices, Character who, string rungId)
    {
        w.Candidacies.Add(new Candidacy { RungId = rungId, CharacterId = who.Id }); who.Flags.Add(StandingChar);
        w.Log($"{who.Name} will stand for {offices.Rung(rungId)?.Name.ToLowerInvariant()} at the next election.");
    }
    public static string? BackRefusal(World w, Character? head, Character? who)
    {
        if (head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId) return "not of your house";
        var cd = w.Candidacies.FirstOrDefault(c => c.CharacterId == who.Id); if (cd == null) return $"{Pronoun.Says(w, who, "are", "is")} not standing";
        if (cd.Backing >= BackVotes * 2) return who.Id == head.Id ? "you have done what can be done for yourself" : $"you have done what can be done for {Pronoun.Him(who)}";
        // once a year (persona playtest, round 2, D-10: "after one click my influence went from 5 to 1"): the plate greys when it is used
        return w.Counter(BackedKey(who.Id)) == w.Turn && w.Turn > 0 ? (who.Id == head.Id ? CalledIn : $"you have spoken for {Pronoun.Him(who)} this year") : null;
    }
    /// <summary>The refusal of a second calling in in one year, as the plate says it.</summary>
    public const string CalledIn = "called in this year";
    private static string BackedKey(string id) => "backed_in:" + id;
    /// <summary>The head puts their weight behind someone of the house who is standing: once a year, up to twice before a count.</summary>
    public static void Back(World w, Character head, Character who)
    {
        var cd = w.Candidacies.First(c => c.CharacterId == who.Id); cd.Backing += BackVotes; w.WorldCounters[BackedKey(who.Id)] = w.Turn;
        if (who.Id != head.Id) { RegardBook.Move(w, who.Id, head.Id, 6, RegardBook.Ladder); }
        w.Log(who.Id == head.Id ? $"{head.Name} calls in what is owed for the election." : $"{head.Name} speaks for {who.Name} among the houses.");
    }

    private static string AskedKey(string id) => "asked_down:" + id;
    private static int Term(World w, OfficeCatalog offices) => w.Turn / Math.Max(1, offices.LadderEvery) + 1;
    public static string? DissuadeRefusal(World w, OfficeCatalog offices, Character? head, Character? who)
    {
        if (head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId || who.Id == head.Id) return "not one of your house";
        if (!w.Candidacies.Any(c => c.CharacterId == who.Id)) return $"{Pronoun.Says(w, who, "are", "is")} not standing";
        if (SpeakPromised(w, who.Id)) return $"you told {Pronoun.Him(who)} you would speak for {Pronoun.Him(who)} the next time {Pronoun.He(who)} stood: asking {Pronoun.Him(who)} not to stand would break that";
        return w.Counter(AskedKey(who.Id)) == Term(w, offices) ? $"you have asked {Pronoun.Him(who)} once" : null;
    }
    /// <summary>The head asks one of the house not to stand. It is their name and their choice: the loyal withdraw, the wilful
    /// stay in and remember being asked. True if they stood down.</summary>
    public static bool Dissuade(World w, OfficeCatalog offices, Character head, Character who)
    {
        w.WorldCounters[AskedKey(who.Id)] = Term(w, offices); var r = w.Relationship(who.Id, head.Id);
        if (CourtshipSystem.Wilful(who) && w.FamilyAutonomy > 0)
        {
            RegardBook.Move(w, who.Id, head.Id, -5, RegardBook.Ladder);
            w.Log($"{head.Name} asks {who.Name} not to stand. {who.Name} hears it out, and leaves {Pronoun.His(who)} name where it is."); return false;
        }
        w.Candidacies.RemoveAll(c => c.CharacterId == who.Id); who.Flags.Remove(StandingChar); RegardBook.Move(w, who.Id, head.Id, -8, RegardBook.Ladder);
        w.Log($"{head.Name} asks {who.Name} not to stand. {who.Name} takes {Pronoun.His(who)} name down, and does not pretend to be glad of it."); return true;
    }

    public static string? GamesRefusal(World w, OfficeCatalog offices, Character? who)
    {
        var seat = who != null ? Seat(w, who.Id) : null; var rung = seat != null ? offices.Rung(seat.OfficeId) : null;
        if (who?.Alive != true || rung == null || rung.Games <= 0) return "only an aedile gives games";
        if (w.Counter("games:" + who.Id) == seat!.SinceTurn + 1) return "you have given your games";
        return who.Purse >= rung.Games ? null : $"it takes {Money.Credits(rung.Games)} of your own";
    }
    /// <summary>An aedile gives games out of their own purse: the house is talked of, and it is written into their life.</summary>
    public static void Games(World w, OfficeCatalog offices, Character who)
    {
        var seat = Seat(w, who.Id)!; var rung = offices.Rung(seat.OfficeId)!; who.Purse -= rung.Games; w.WorldCounters["games:" + who.Id] = seat.SinceTurn + 1;
        if (w.House(who.HouseId) is { } h) LegitimacyBook.Move(w, h, 2, LegitimacyBook.Offices, "Games given by an aedile of the house");
        LifeSystem.Note(w, who, "office", "Gave games as aedile that the city remembered."); if (who.HouseId == w.Protagonist?.HouseId) Mark(w, GamesFlag);
        w.Log($"{who.Name}, aedile, gives games at {Pronoun.His(who)} own cost. The city talks of nothing else for a month.");
    }

    /// <summary>What the rungs its people have climbed add to a house's standing in the Senate.</summary>
    public static int SenateStanding(World w, OfficeCatalog offices, House h)
    {
        // the highest rung anyone living of the house has reached, and one more for each other who has climbed at all
        var climbed = w.LivingCharacters().Where(c => c.HouseId == h.Id && c.Cursus.Count > 0).Select(c => c.Cursus.Max(id => offices.Rung(id)?.Standing ?? 0)).ToList();
        return climbed.Count == 0 ? 0 : Math.Min(14, climbed.Max() + climbed.Count - 1);
    }

    // ---------------- the work of office ----------------
    // The owner's rule (docs/PROCESS.md): every position has work. A quaestor keeps the Reach's accounts, an aedile sees to its works,
    // a praetor hears a case. Each year, each of them. The player decides the business of an office the player holds; everyone else
    // decides their own by their nature. What they decide moves the public's trust in the magistrates, and that is one of the things
    // that can be wrong with the Reach.

    public const string Accounts = "accounts", Works = "works", Case = "case";
    public const string Straight = "straight", Favour = "favour", Relief = "relief", Lanes = "lanes", Grain = "grain", Nothing = "nothing", Law = "law", Friend = "friend", Gift = "gift";
    public const string TrustKey = "public_trust", ExposedFlag = "office_exposed", KinExposedFlag = "kin_office_exposed", BusinessFlag = "office_business", ExposedChar = "removed_from_office";
    public const int TrustStart = 60, TrustLow = 35, FavourCredits = 8, WorksCredits = 6, GiftCredits = 10, Damages = 5, BarYears = 5, ReliefBy = 2, ReliefCredits = 4, TrustCeiling = 85;
    public static string BarredKey(string characterId) => "barred_office:" + characterId;
    /// <summary>Where the news of a count goes: the ladder of offices, filed with the Senate and the offices, not "In the courts" (persona
    /// playtest, round 2, D-26). It opens the Senate on the Ladder tab.</summary>
    public const string CountGo = "senate:ladder:count";
    /// <summary>One put out of office: barred from standing for <see cref="BarYears"/>, with the office the deed was done in and its year
    /// written down, so that what is said of it later names that office and not one held since (persona playtest round 1, H-13: "elected
    /// quaestor, and the same brief says she was put out of office for what she did in it").</summary>
    public static void PutOut(World w, Character who, string office, int deedTurn)
    {
        w.WorldCounters[BarredKey(who.Id)] = w.Turn + BarYears; w.WorldCounters[ScandalKey(who.HouseId)] = w.Turn;
        string prefix = BarredAsPrefix(who.Id); w.WorldFlags.RemoveWhere(f => f.StartsWith(prefix, StringComparison.Ordinal));
        if (office.Length > 0) w.WorldFlags.Add(prefix + deedTurn.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + office);
    }
    private static string BarredAsPrefix(string characterId) => "barred_as:" + characterId + ":";
    /// <summary>The office one was put out of for what they did in it, and the year of the deed; null when nothing is written.</summary>
    public static (string Office, int Turn)? BarredAs(World w, string characterId)
    {
        string prefix = BarredAsPrefix(characterId);
        foreach (var f in w.WorldFlags)
        {
            if (!f.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var rest = f[prefix.Length..]; int at = rest.IndexOf(':');
            if (at > 0 && int.TryParse(rest[..at], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int turn)) return (rest[(at + 1)..], turn);
        }
        return null;
    }

    /// <summary>What the Reach thinks of its magistrates, 0 to 100. Low, and they are known to be for sale.</summary>
    public static int Trust(World w) => w.WorldCounters.TryGetValue(TrustKey, out int v) ? Math.Clamp(v, 0, 100) : TrustStart;
    /// <summary>Straight dealing is what is expected: it mends trust, slowly, and never past the point where people stop looking.</summary>
    /// Ordinary honest dealing (a single point) only mends trust back to where it starts: nobody is admired for doing the job. Something
    /// notable (two points or more: a thief caught, a bent ruling overturned, a region relieved) can lift it past that.
    /// And it mends by one point a year at the most, however many of them deal straight: a year of honest magistrates is a year.
    private static void MoveTrust(World w, int by)
    {
        SetAgainst(w, by);   // and against the office whose business it was, and the region where it was felt (docs/LADDER.md, "Whose name it is")
        int t = Trust(w);
        if (by <= 0) { w.WorldCounters[TrustKey] = Math.Max(0, t + by); return; }
        if (by == 1) { if (t >= TrustStart || w.Counter(MendedKey) == w.Turn + 1) return; w.WorldCounters[MendedKey] = w.Turn + 1; w.WorldCounters[TrustKey] = t + 1; return; }
        w.WorldCounters[TrustKey] = Math.Max(t, Math.Min(TrustCeiling, t + by));
    }
    private const string MendedKey = "trust_mended_in";
    public static string KindOf(RungDef rung) => rung.Id == Praetor ? Case : rung.Games > 0 ? Works : Accounts;
    public static string[] ChoicesFor(string kind) => kind == Case ? new[] { Law, Settle, Friend, Gift } : kind == Works ? new[] { Lanes, Grain, Both, Nothing } : new[] { Straight, Relief, Favour };

    // ---------------- the facts of the year's business (docs/LADDER.md, "The facts") ----------------

    public const string Settle = "settle", Both = "both"; public const int Plain = 3, Arguable = 2, Doubtful = 1;
    private static readonly (string id, string says)[] Matters =
    {
        ("boundary", "a boundary between two estates"), ("debt", "a debt of long standing"), ("contract", "a contract that was not honoured"), ("inheritance", "a contested inheritance"), ("salvage", "the salvage of a wreck"),
        // more kinds of case, so a praetor does not hear the same contract every year (persona playtest, round 2, D-14)
        (Prize, "a prize a fleet took, which both claim"), (Charter, "a charter to a world's lanes, which both hold to be theirs"),
        (Violence, "a charge of violence: the people of the one set upon the people of the other"), (AppealMatter, "an appeal from a governor's ruling"),
    };
    public const string Prize = "prize", Charter = "charter", Violence = "violence", AppealMatter = "appeal";
    /// <summary>The kinds of case there were before round 2's (D-14): a case made before there were facts takes one of these, as it did.</summary>
    private const int OlderMatters = 5;
    /// <summary>The years a praetor is not given the same kind of case again, where another fits: a term of the ladder.</summary>
    public const int CaseKindYears = 5;
    private static string HeardKindKey(string judgeId, string matter) => "heard_kind:" + judgeId + ":" + matter;
    /// <summary>How the stake of a case is said, by its kind: blood money, a prize's worth, a charter's dues, a governor's award.</summary>
    private static string StakeLine(OfficeBusiness b) => b.Matter switch
    {
        Violence => $"{Money.Credits(StakeOf(b))} turn on it, as blood money.",
        Prize => $"{Money.Credits(StakeOf(b))} turn on it, the prize's worth.",
        Charter => $"{Money.Credits(StakeOf(b))} turn on it, the charter's dues for some years.",
        AppealMatter => $"{Money.Credits(StakeOf(b))} turn on it, as the governor awarded them.",
        _ => $"{Money.Credits(StakeOf(b))} turn on it.",
    };
    private static readonly (string id, string says)[] Surpluses =
    {
        ("dues", "harbour dues that came in over the estimate"), ("fines", "fines the courts collected"), ("levy", "a levy that was overcollected"), ("escheat", "an estate that fell to the Reach for want of an heir")
    };
    /// <summary>What turns on it: a case's damages, the accounts' surplus. Five where the business was made before there were facts.</summary>
    public static int StakeOf(OfficeBusiness b) => b.Stake > 0 ? b.Stake : Damages;
    /// <summary>What an overturned ruling pays back: what the loser paid of it, and no more (persona round 3, politics 18 and war 13:
    /// "+3,000" back for 300 paid); the stake where what was paid was not written down.</summary>
    public static int PaidBack(OfficeBusiness b) => b.Paid >= 0 ? b.Paid : StakeOf(b);
    /// <summary>How plain the law is in a case. Plain, where it was made before there were facts.</summary>
    public static int WeightOf(OfficeBusiness b) => b.Weight > 0 ? b.Weight : Plain;
    public static string WeightSays(OfficeBusiness b) => WeightOf(b) == Plain ? "The law, read plainly, is with" : WeightOf(b) == Arguable ? "The law is arguable, and leans to" : "The law is doubtful. If anything it leans to";
    private static string MatterSays(OfficeBusiness b) => b.Matter == "contract" && b.Kind == Case ? ContractWords[(int)(Hash(b.Id + ":contract") % (uint)ContractWords.Length)]
        : Matters.Concat(Surpluses).FirstOrDefault(m => m.id == b.Matter).says ?? "";
    /// <summary>What the contract was for: the one kind of case that fits any two houses is not one sentence every year (round 4, the
    /// newcomer, R6: "A Case for Your Ruling" five years running, "nearly always a contract that was not honoured").</summary>
    private static readonly string[] ContractWords =
    {
        "a contract that was not honoured", "a contract for hulls, delivered late and short", "a carrying contract broken off halfway",
        "a contract for grain that was paid for and never shipped", "a contract for ore, weighed one way at the mine and another at the yard",
        "a contract to refit a fleet, whose bill came to twice the estimate",
    };
    /// <summary>The title of a praetor's case, by what it is over.</summary>
    public static string CaseTitle(OfficeBusiness b) => b.Matter switch
    {
        "boundary" => "A Boundary Before Your Court", "debt" => "A Debt Before Your Court", "contract" => "A Broken Contract", "inheritance" => "An Inheritance Contested",
        "salvage" => "A Wreck and Its Salvage", Prize => "A Prize in Dispute", Charter => "A Charter in Dispute", Violence => "Blood Before Your Court",
        AppealMatter => "An Appeal From a Governor", _ => "A Case for Your Ruling",
    };
    /// <summary>What a ruling against the law costs the Reach's trust: the plainer the law, the more.</summary>
    public static int BentCost(OfficeBusiness b) => WeightOf(b) == Plain ? 4 : WeightOf(b) == Arguable ? 3 : 1;
    private static void Facts(World w, OfficeBusiness b)
    {
        if (b.Kind == Case && b.HouseA.Length > 0)
        {
            if (b.Matter.Length == 0) b.Matter = Matters[(int)(Hash(b.Id + ":matter") % (uint)OlderMatters)].id;   // the bench chose one that fits the two (Make)
            (b.Weight, b.Stake) = Weigh(b.Id, b.Matter);
        }
        else if (b.Kind == Accounts)
        {
            b.Matter = Surpluses[(int)(Hash(b.Id + ":matter") % (uint)Surpluses.Length)].id;
            b.Stake = Math.Min(4 + (int)(Hash(b.Id + ":stake") % 9), Math.Max(0, RegionSystem.CapitalHolder(w)?.Treasury.Credits ?? 0));
        }
    }
    /// <summary>How plain the law is in a case and what turns on it, from the case's own id: four in ten plain, four arguable, two
    /// doubtful; five, ten or fifteen hundred credits.</summary>
    private static (int weight, int stake) Weigh(string id, string matter = "")
    {
        uint x = Hash(id + ":weight") % 10; uint s = Hash(id + ":stake");
        // each kind of case its own stakes (D-14): a prize is worth more than a brawl; the older kinds as they were
        int stake = matter switch { Prize => Damages * (2 + (int)(s % 3)), Charter => Damages * (2 + (int)(s % 2)), Violence or AppealMatter => Damages * (1 + (int)(s % 2)), _ => Damages * (1 + (int)(s % 3)) };
        return (x < 4 ? Plain : x < 8 ? Arguable : Doubtful, stake);
    }
    /// <summary>The year's business that waits on its holder. A suit held over for a year is not it: that is heard when its year comes.</summary>
    public static OfficeBusiness? BusinessOf(World w, string characterId) => w.OfficeWork.FirstOrDefault(b => b.HolderId == characterId && b.Choice.Length == 0 && !b.Held && b.Kind is Accounts or Works or Case);
    /// <summary>A magistrate is put out of the seat: the year's business of it that waits goes with the seat, so one removed is not sent
    /// the office's accounts, nor called by its title for closing them (persona playtest E3).</summary>
    public static void Unseat(World w, string characterId)
    {
        w.Magistrates.RemoveAll(m => m.CharacterId == characterId);
        w.OfficeWork.RemoveAll(b => b.HolderId == characterId && b.Choice.Length == 0 && !b.Held && b.Kind is Accounts or Works or Case);
    }

    /// <summary>What the head of one house thinks of the head of another: the one figure the Houses window shows (persona playtest E10).</summary>
    public static int HeadRegard(World w, House? of, House? toward) => Regard(w, of, toward);
    private static int Regard(World w, House? of, House? toward) => Opinion.OfHouse(w, of, toward);
    private static void Shift(World w, House? of, House? toward, int by, string cause)
    {
        var a = of != null ? Economy.HeadOf(w, of) : null; var b = toward != null ? Economy.HeadOf(w, toward) : null;
        if (a == null || b == null || a.Id == b.Id) return; RegardBook.Move(w, a.Id, b.Id, by, cause);
    }
    /// <summary>How lawless a region's lanes must be for the aedile's repair of them to be worth the money.</summary>
    public const int LanesLawless = 10;
    /// <summary>Why the quaestor has no region to send the surplus to, kept on the year's accounts (D-17).</summary>
    public const string NoLawlessRegion = "no_lawless_region", PurseEmpty = "capital_purse_empty";
    private static string? WorstRegion(World w, HashSet<string> taken) => w.Regions.Where(kv => kv.Value.Lawlessness >= 30 && !taken.Contains("region:" + kv.Key)).OrderByDescending(kv => kv.Value.Lawlessness).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).FirstOrDefault();
    private static string? HomeRegion(World w, string houseId) => w.Galaxy == null ? null : w.HoldingsOf(houseId).Where(h => h.IsPlanet).Select(h => w.Galaxy.System(h.SystemId)?.RegionId ?? "").Where(r => r.Length > 0)
        .GroupBy(r => r).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();

    /// <summary>This year's business for a sitting magistrate.</summary>
    /// <summary>The year's quarrels, worked out once for every bench: the houses a case may be between, and every pair of them with a
    /// quarrel worth hearing (at war, or their heads thinking ill of each other), hottest first; a quarrel heard last year is left out.
    /// Each bench used to work this out for itself, which on a large map (docs/GALAXY_SIZE.md) was a fifth of the year.</summary>
    public const int QuarrelHeat = 30;
    /// <summary>How hot the quarrel between two houses is: a hundred for a war, and what each head thinks ill of the other.</summary>
    public static int Heat(World w, House a, House b) => (w.AtWar(a.Id, b.Id) ? 100 : 0) - Regard(w, a, b) - Regard(w, b, a);
    private static (List<House> houses, List<(House a, House b, int heat)> pairs) Quarrels(World w)
    {
        var houses = w.Houses.Values.Where(h => !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        // and a pair with a suit still waiting to be heard is not given a second (docs/LADDER.md, "The docket")
        var last = w.OfficeWork.Where(x => x.Kind == Case && (x.Turn == w.Turn - 1 || (x.Held && x.Choice.Length == 0)) && x.HouseA.Length > 0).Select(x => string.CompareOrdinal(x.HouseA, x.HouseB) < 0 ? x.HouseA + "|" + x.HouseB : x.HouseB + "|" + x.HouseA).ToHashSet();
        var pairs = new List<(House a, House b, int heat)>();
        for (int i = 0; i < houses.Count; i++) for (int j = i + 1; j < houses.Count; j++)
        {
            int heat = Heat(w, houses[i], houses[j]);
            if (heat >= QuarrelHeat && !last.Contains(houses[i].Id + "|" + houses[j].Id)) pairs.Add((houses[i], houses[j], heat));
        }
        return (houses, pairs.OrderByDescending(x => x.heat).ThenBy(x => x.a.Id, StringComparer.Ordinal).ThenBy(x => x.b.Id, StringComparer.Ordinal).ToList());
    }

    private static OfficeBusiness Make(World w, OfficeHolding seat, RungDef rung, HashSet<string> taken, ref (List<House> houses, List<(House a, House b, int heat)> pairs)? docket)
    {
        var b = new OfficeBusiness { Id = $"biz_{w.Turn}_{seat.CharacterId}", RungId = rung.Id, HolderId = seat.CharacterId, Kind = KindOf(rung), Turn = w.Turn };
        if (b.Kind == Accounts)
        {
            // one quaestor to a region, and only if the purse has it; which of the two it was is kept, so a refusal says the one that is true (D-17)
            bool purse = (RegionSystem.CapitalHolder(w)?.Treasury.Credits ?? 0) >= ReliefCredits; string? worst = WorstRegion(w, taken);
            b.RegionId = purse ? worst ?? "" : ""; if (b.RegionId.Length > 0) taken.Add("region:" + b.RegionId);
            else b.Record = worst == null ? NoLawlessRegion : PurseEmpty;
        }
        else if (b.Kind == Works)
        {
            // the lanes of the house's own region where they want repair, else the Reach's most lawless; none at all where nowhere is
            // lawless, and then the repair is not offered (persona playtest, round 2, D-18: "0 in a hundred lawless", "so the choice is always grain")
            string? home = HomeRegion(w, seat.HouseId);
            b.RegionId = home != null && RegionSystem.StateOf(w, home).Lawlessness >= LanesLawless ? home : w.Regions.Where(kv => kv.Value.Lawlessness >= LanesLawless).OrderByDescending(kv => kv.Value.Lawlessness).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).FirstOrDefault() ?? "";
        }
        else
        {
            // two houses with a quarrel, neither the judge's own: those at war first, then those whose heads think worst of each other
            docket ??= Quarrels(w);
            // only over a matter the two could go to law over, and not one they went to law over lately; a house with no quarrel with
            // anybody is not drawn into the player's (persona playtest E14: a suit every year, and one over a boundary against a house with no estates)
            string? mine = w.Protagonist?.HouseId;
            // nor is the player's house drawn into one while it rests from the last (docs/LADDER.md, "The docket": wish 7, a suit every year)
            bool rests = mine != null && !Rested(w, mine);
            var houses = docket.Value.houses.Where(h => h.Id != seat.HouseId && h.Id != mine && !taken.Contains(h.Id)).ToList();
            var eligible = docket.Value.pairs.Where(x => x.a.Id != seat.HouseId && x.b.Id != seat.HouseId && !taken.Contains(x.a.Id) && !taken.Contains(x.b.Id) && !(rests && (x.a.Id == mine || x.b.Id == mine)) && OpenMatters(w, x.a, x.b).Count > 0).ToList();
            // two who could go to law over a kind of case this praetor has not heard in the term, where any could: the hottest of those
            // (round 4, the newcomer, R6: the same contract five years running, when the quarrel that came first only ever fitted a contract)
            bool Unheard(string m) => w.Counter(HeardKindKey(seat.CharacterId, m)) is var at && (at == 0 || w.Turn - at >= CaseKindYears);
            var pick = eligible.Where(x => OpenMatters(w, x.a, x.b).Any(Unheard)).Take(6).ToList(); if (pick.Count == 0) pick = eligible.Take(6).ToList();
            if (pick.Count > 0) { var x = pick[(int)(Hash(b.Id) % (uint)pick.Count)]; b.HouseA = x.a.Id; b.HouseB = x.b.Id; }
            else if (houses.Count >= 2) { int i = (int)(Hash(b.Id) % (uint)houses.Count); b.HouseA = houses[i].Id; b.HouseB = houses[(i + 1) % houses.Count].Id; }
            var ha = w.House(b.HouseA); var hb = w.House(b.HouseB);
            var open = ha != null && hb != null ? OpenMatters(w, ha, hb) : new List<string>();
            // against the player's house, only a matter it has not gone to law over lately with anybody: a debt fits only where there
            // is one now (persona playtest round 1, H-21), so the house that has gone to law over all its matters lately is let be
            // nor over a debt the player's house is owed: the house that owes it does not sue over it (the playtest of 2026-12, B8)
            if (mine != null && (b.HouseA == mine || b.HouseB == mine)) open = open.Where(m => !LatelyOver(w, mine, m) && (m != "debt" || CreditorOf(w, ha!, hb!) != mine)).ToList();
            if (open.Count == 0) { b.HouseA = ""; b.HouseB = ""; }   // nothing they could go to law over: the bench sits, and rises
            if (b.HouseA.Length > 0)
            {
                // a kind of case this praetor has not heard in the term, where one fits (D-14: "by year XV it is the same contract case every year")
                var fresh = open.Where(Unheard).ToList(); if (fresh.Count == 0) fresh = open;
                b.Matter = fresh[(int)(Hash(b.Id + ":matter") % (uint)fresh.Count)]; b.Record = RecordOf(w, ha!, hb!, b.Matter);   // the debt, the boundary or the blood it is over, named (H-21)
                b.RightId = Hash(b.Id + ":right") % 2 == 0 ? b.HouseA : b.HouseB;
                // who brought it (docs/LADDER.md, "The docket"): the house whose head thinks worse of the other. The player's house
                // brings a suit only when its head says so, so a case the bench draws up that names it is the other house's.
                b.PlaintiffId = b.HouseA == mine ? b.HouseB : b.HouseB == mine ? b.HouseA : Regard(w, ha, hb) <= Regard(w, hb, ha) ? b.HouseA : b.HouseB;
                // a debt is the lender's suit, and the law leans its way (the playtest of 2026-12, B8)
                if (b.Matter == "debt" && CreditorOf(w, ha!, hb!) is { } lender) { b.PlaintiffId = lender; b.RightId = lender; }
                // and that house brings it only when it stands to win it, before this praetor, more often than not (the playtest of 2026-12,
                // D5: "the rival AI brings suits it cannot win", and paid the player to drop its own)
                if (mine != null && (b.HouseA == mine || b.HouseB == mine))
                {
                    (b.Weight, b.Stake) = Weigh(b.Id, b.Matter);
                    if (w.Char(seat.CharacterId) is not { } bench || SuitOdds(w, b, b.PlaintiffId, bench).chance < 50) { b.HouseA = ""; b.HouseB = ""; b.RightId = ""; b.PlaintiffId = ""; b.Matter = ""; b.Record = ""; b.Weight = 0; b.Stake = 0; }
                }
                if (b.HouseA.Length > 0)
                {
                    taken.Add(b.HouseA); taken.Add(b.HouseB); w.WorldCounters[HeardKindKey(seat.CharacterId, b.Matter)] = w.Turn;
                    Sued(w, b.HouseA, b.HouseB, b.Matter);   // the two are not before a court over it again for a while, whoever they are (D-14: never the same parties and kind twice in a term); the player's house rests besides
                }
            }
        }
        Facts(w, b);
        return b;
    }

    // ---------------- what the Reach's trust in its magistrates does (docs/LADDER.md) ----------------

    public const int TrustHigh = 75, ScandalYears = 10, TaintVotes = 6, TaintVotesLow = 12, RemovedVotes = 8;
    public const string TrustFellFlag = "trust_collapsed", TrustRestoredFlag = "trust_restored", TrustLowKey = "trust_is_low";
    public static string ScandalKey(string houseId) => "office_scandal:" + houseId;
    /// <summary>A house one of whose people was removed from office for taking money, inside the last ten years.</summary>
    public static bool Tainted(World w, string houseId) => w.WorldCounters.TryGetValue(ScandalKey(houseId), out int t) && w.Turn - t < ScandalYears;
    /// <summary>What a house's scandal costs it at a count: more when the magistrates are little trusted and the Reach wants clean hands.</summary>
    public static int TaintCost(World w, string houseId, string office = "") => !Tainted(w, houseId) ? 0 : OfficeTrust(w, office) < 50 ? TaintVotesLow : TaintVotes;
    /// <summary>The votes a candidate loses for their house's scandal, and for having been removed from office themselves.</summary>
    public static int TrustVotes(World w, Character c, string office = "") => -TaintCost(w, c.HouseId, office) - (w.WorldCounters.ContainsKey(BarredKey(c.Id)) ? RemovedVotes : 0);

    /// <summary>What the state of the magistrates' name is doing this year, said plainly.</summary>
    public static string TrustSays(World w)
    {
        int t = Trust(w);
        return t < TrustLow ? "The squares blame whoever is in office: the commons think worse of every house that holds one, every year, and the house that holds the capital loses standing with them. A house with a scandal to its name loses twice the votes at a count."
            : t < 50 ? "A house with a scandal to its name loses twice the votes at a count, because the Reach wants clean hands."
            : t >= TrustHigh ? "Office is honoured: every house that holds one gains standing, and the commons think the better of it."
            : "It does nothing either way while it stands here.";
    }

    /// <summary>The year's consequences of that trust: for the houses in office, for the commons, and for the house that holds the capital.</summary>
    public const int TrustEstates = 2;
    private static void TrustYear(World w)
    {
        int t = Trust(w); var chair = RegionSystem.CapitalHolder(w); bool was = w.Counter(TrustLowKey) > 0;
        var inOffice = w.Magistrates.Select(m => m.HouseId).Concat(w.Offices.Select(o => o.HouseId)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
        if (t < TrustLow)
        {
            if (chair is { Legitimacy: > 20 }) LegitimacyBook.Move(w, chair, -1, LegitimacyBook.Offices, "The magistrates are not believed, and the chair is blamed");             // it is the chair that is blamed for what sits under it
            // the commons most; the merchants, who must go to those courts and deal with those desks; and the magistrates' own
            // order, whose name it is
            foreach (var id in inOffice) { PolicySystem.Sway(w, id, "commons", -3); PolicySystem.Sway(w, id, "merchants", -TrustEstates); PolicySystem.Sway(w, id, "magistrates", -TrustEstates); }
            if (!was) { w.WorldCounters[TrustLowKey] = 1; Mark(w, TrustFellFlag); w.Log("The Reach no longer believes its magistrates can be had for less than money. It is said openly in the squares, and the houses in office are the ones it is said about."); }
            return;
        }
        if (t >= TrustHigh) foreach (var id in inOffice) { PolicySystem.Sway(w, id, "commons", 1); PolicySystem.Sway(w, id, "merchants", 1); PolicySystem.Sway(w, id, "magistrates", 1); if (w.House(id) is { Legitimacy: < 70 } h) LegitimacyBook.Move(w, h, 1, LegitimacyBook.Offices, "In office while the magistrates were believed again"); }
        if (was && t >= 50) { w.WorldCounters.Remove(TrustLowKey); Mark(w, TrustRestoredFlag); w.Log("The magistrates of the Reach are believed again, more or less. It took years, and it was done by people who could have taken the money."); }
    }

    /// <summary>What it is, said to the one who must decide it.</summary>
    public static string Says(World w, OfficeCatalog offices, OfficeBusiness b)
    {
        string region = w.Galaxy?.Region(b.RegionId)?.Name ?? "";
        return b.Kind switch
        {
            Accounts => "The year's accounts of the Reach are yours to close." + (b.Stake > 0 ? $" They show {Money.Credits(b.Stake)} over, from {MatterSays(b)}." : " They balance to the credit: there is nothing over.")
                + (region.Length > 0 ? $" {region} is lawless ({RegionSystem.StateOf(w, b.RegionId).Lawlessness} in a hundred), and what is over could go to it." : ""),
            // "where your house's worlds are" only while they are there (persona playtest, round 2, D-20: said to a house that held no world)
            Works => "The city's works and the lanes are yours to see to this year, out of your own purse." + (region.Length > 0
                ? $" The lanes of {region}{(w.Char(b.HolderId) is { } aed && HomeRegion(w, aed.HouseId) == b.RegionId ? ", where your house's worlds are," : "")} want repair ({RegionSystem.StateOf(w, b.RegionId).Lawlessness} in a hundred lawless): repaired, lawlessness there falls by {ReliefBy}."
                : " No lanes of the Reach are lawless enough to want repair this year."),
            // the plaintiff first (D-22), the kind of case in its own words, and the side the law is on (D-14)
            _ => b.HouseA.Length == 0 ? "No case of weight has come before you this year."
                : $"{CaseLead(w, b)}{(b.Record.Length > 0 ? $" ({b.Record})" : "")}. {StakeLine(b)} {WeightSays(b)} {w.House(b.RightId)?.Name}."
        };
    }
    /// <summary>Who brings whom before the court, and over what, the plaintiff first: "House Thalen brings House Corvan before your court over
    /// a prize a fleet took, which both claim"; an appeal in its own words.</summary>
    public static string CaseLead(World w, OfficeBusiness b)
    {
        string p = PlaintiffOf(w, b), d = OtherIn(b, p); string pn = w.House(p)?.Name ?? "a house", dn = w.House(d)?.Name ?? "another house";
        return b.Matter switch
        {
            AppealMatter => $"{pn} appeals to your court over a governor's ruling, against {dn}",
            _ => $"{pn} brings {dn} before your court{(MatterSays(b).Length > 0 ? " over " + MatterSays(b) : "")}",
        };
    }
    public static string ChoiceSays(World w, OfficeBusiness b, string choice)
    {
        var holder = w.Char(b.HolderId); var mine = holder != null ? w.House(holder.HouseId) : null;
        string friend = b.Kind == Case && b.HouseA.Length > 0 ? (w.House(FriendOf(w, b, mine))?.Name ?? "") : "";
        string richer = b.Kind == Case && b.HouseA.Length > 0 ? (w.House(RicherOf(w, b))?.Name ?? "") : "";
        return choice switch
        {
            Straight => "Close them as they stand. The magistrates are trusted a little more, and so is your house.",
            Relief => b.RegionId.Length > 0 ? $"Send the {Money.Credits(ReliefSum(b))} to {w.Galaxy?.Region(b.RegionId)?.Name}: its lanes are safer by {ReliefFor(b)}, and its houses remember who did it." : "There is nowhere that needs it this year: close them as they stand.",
            Favour => FavourSum(b) <= 0 ? "The accounts balance to the credit: there is nothing over to take." : $"Let {Money.Credits(FavourSum(b))} find their way to your house. The magistrates are trusted less, and one time in {(FavourSum(b) >= BigSum ? "three" : "four")} it comes out{(FavourSum(b) >= BigSum ? ": it is a large sum to lose" : "")}.",
            Both => b.RegionId.Length > 0 ? $"Lanes and grain both, for {Money.Credits(WorksCredits * 2)} of your own: lawlessness in {w.Galaxy?.Region(b.RegionId)?.Name} falls by {ReliefBy}, your house is thought the better of, and it is remembered as a generous year." : "No lanes are lawless enough to want repair this year.",
            Settle => b.HouseA.Length == 0 ? "Sit, and rise." : WeightOf(b) == Doubtful ? $"Bring them to terms: {w.House(b.RightId)?.Name} takes {HalfSays(b)} it asked. Where the law is doubtful this is what an honest court does, and both houses think the better of yours."
                : $"Bring them to terms: {w.House(b.RightId)?.Name} takes {HalfSays(b)} the law gives it. The other house thinks the better of yours; {w.House(b.RightId)?.Name} had the law, and knows it.",
            Lanes => b.RegionId.Length > 0 ? $"Repair the lanes of {w.Galaxy?.Region(b.RegionId)?.Name} for {Money.Credits(WorksCredits)} of your own: lawlessness there falls by {ReliefBy}, and the magistrates are trusted a little more." : "No lanes are lawless enough to want repair this year.",
            Grain => $"Grain for the squares, for {Money.Credits(WorksCredits)} of your own: your house is thought the better of.",
            Nothing => "Do nothing. Nothing is spent, and if you could have paid it is noticed.",
            Law => b.HouseA.Length == 0 ? "Sit, and rise." : $"Rule on the law, for {w.House(b.RightId)?.Name}. The loser pays {Money.Credits(StakeOf(b))} and thinks the less of you; the winner the better.",
            Friend => b.HouseA.Length == 0 ? "Sit, and rise." : FriendIsRight(w, b) ? $"Rule on the law, for {friend}, and let it be known it was a favour: {friend} thinks 12 the better of your house where the law alone would give 6, the other house 12 the worse, and the magistrates are trusted a little less for a court that does favours."
                : $"Rule for {friend}, which thinks the better of your house." + (FriendOf(w, b, mine) == b.RightId ? " As it happens the law is with them."
                : WeightOf(b) == Doubtful ? " The law leans the other way, but it is doubtful enough that the ruling can be defended: it will not be appealed or held against you." : $" The law is not with them, and it will be seen: it may be appealed, and it stays on the record."),
            Gift => b.HouseA.Length == 0 ? "Sit, and rise." : $"Take {Money.Credits(GiftCredits)} from {richer}, and rule for them. One time in three it comes out.",
            _ => ""
        };
    }
    /// <summary>Old ties in a court (docs/LIFE.md): a magistrate who has been the player's friend for years finds for the player's
    /// house when it is before them, and an old enemy for the other side. The upright rule on the law, whoever is before them.</summary>
    public static string? TieWinner(World w, OfficeBusiness b, Character judge)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null || judge.HouseId == mine || (b.HouseA != mine && b.HouseB != mine)) return null;
        return judge.Flags.Contains(LifeSystem.OldFriendChar) ? mine : judge.Flags.Contains(LifeSystem.OldEnemyChar) ? (b.HouseA == mine ? b.HouseB : b.HouseA) : null;
    }
    /// <summary>Whether the friend a praetor would rule for has the law with them: then "Rule for a friend" is a ruling on the law made
    /// known as a favour (persona playtest, round 2, D-15: it gave the same verdict as the law, with more regard and no cost).</summary>
    public static bool FriendIsRight(World w, OfficeBusiness b) =>
        b.Kind == Case && b.HouseA.Length > 0 && w.Char(b.HolderId) is { } judge && (TieWinner(w, b, judge) ?? FriendOf(w, b, w.House(judge.HouseId))) == b.RightId;
    private static string FriendOf(World w, OfficeBusiness b, House? judge) => Regard(w, w.House(b.HouseA), judge) >= Regard(w, w.House(b.HouseB), judge) ? b.HouseA : b.HouseB;
    private static string RicherOf(World w, OfficeBusiness b) => (w.House(b.HouseA)?.Treasury.Credits ?? 0) >= (w.House(b.HouseB)?.Treasury.Credits ?? 0) ? b.HouseA : b.HouseB;

    public static string? DecideRefusal(World w, Character? who, string choice)
    {
        var b = who != null ? BusinessOf(w, who.Id) : null; if (who?.Alive != true || b == null) return "your office has no business waiting";
        if (!ChoicesFor(b.Kind).Contains(choice)) return "not a thing this office can do";
        if (choice == Relief && b.RegionId.Length == 0) return b.Record == PurseEmpty ? $"the capital's purse holds less than {Money.Credits(ReliefCredits)}, so there is nothing to send" : "no region is lawless enough to need it this year";   // the true one of the two (D-17)
        if (choice is Lanes or Both && b.RegionId.Length == 0) return "no lanes of the Reach are lawless enough to want repair this year";   // D-18
        if (choice == Settle && b.HouseA.Length == 0) return "there is nobody before you to bring to terms";
        // nothing over, nothing to take: the favour is the year's surplus or nothing (persona round 3, politics 33: "they balance to the
        // credit: there is nothing over", and "Favour your own house: +800 credits" beside it)
        if (choice == Favour && b.Kind == Accounts && FavourSum(b) <= 0) return "the accounts balance to the credit: there is nothing over to take";
        if (choice == Both && Funds(w, who) < WorksCredits * 2) return OwnFundsSays(w, who!, WorksCredits * 2);
        return choice is Lanes or Grain && Funds(w, who) < WorksCredits ? OwnFundsSays(w, who!, WorksCredits) : null;
    }
    public const int BigSum = 9;
    /// <summary>What the quaestor can send to a region: the year's surplus, or the old fixed sum where there are no figures.</summary>
    public static int ReliefSum(OfficeBusiness b) => b.Stake > 0 ? b.Stake : ReliefCredits;
    public static int ReliefFor(OfficeBusiness b) => Math.Max(1, ReliefSum(b) / 2);
    /// <summary>What a quaestor's favour takes: the year's surplus the accounts show, and nothing where they balance.</summary>
    public static int FavourSum(OfficeBusiness b) => Math.Max(0, b.Stake);
    /// <summary>A sum paid of your own that your purse does not hold, with what it holds and where the treasury can fill it (round 4, the
    /// politician, C12: "It takes 600 credits of your own", and the Purse tab three clicks away).</summary>
    public static string OwnFundsSays(World w, Character who, int need) =>
        who.HouseId == w.Protagonist?.HouseId
            ? $"it takes {Money.Credits(need)} of your own, and your purse holds {Money.Show(Math.Max(0, who.Purse))}: the House window's Wealth tab moves coin from the treasury into it"
            : $"it takes {Money.Credits(need)} of your own";
    private static int Funds(World w, Character who) => who.HouseId == w.Protagonist?.HouseId ? who.Purse : w.House(who.HouseId)?.Treasury.Credits ?? 0;
    private static void Pay(World w, Character who, int credits)
    {
        if (who.HouseId == w.Protagonist?.HouseId) who.Purse += credits; else if (w.House(who.HouseId) is { } h) h.Treasury.Credits += credits;
    }

    /// <summary>The holder decides the year's business.</summary>
    /// <param name="business">The business decided: the holder's waiting business of the year, unless a held suit is named.</param>
    public static void Decide(World w, OfficeCatalog offices, Character who, string choice, OfficeBusiness? business = null)
    {
        var b = business ?? BusinessOf(w, who.Id)!;
        TrustOf(w, b, who); try { DecideIt(w, offices, who, choice, b); } finally { TrustDone(); }
        if (who.Id == w.ProtagonistId && w.House(who.HouseId) is { } house && house.StandingDuties.ContainsKey(b.Kind)) house.StandingDuties[b.Kind] = choice;   // a new choice becomes the one kept
    }
    private static void DecideIt(World w, OfficeCatalog offices, Character who, string choice, OfficeBusiness b)
    {
        b.Choice = choice; var house = w.House(who.HouseId); var mine = w.Protagonist?.HouseId; var chair = RegionSystem.CapitalHolder(w);
        string office = offices.Rung(b.RungId)?.Name.ToLowerInvariant() ?? b.RungId; bool ours = who.HouseId == mine; bool exposed = false;
        void Region(int by) { if (b.RegionId.Length > 0) { var rs = RegionSystem.StateOf(w, b.RegionId); rs.Lawlessness = Math.Clamp(rs.Lawlessness + by, 0, 100); } }
        void Legit(int by) { if (house != null) LegitimacyBook.Move(w, house, by, LegitimacyBook.Offices, "The year's business in office"); }
        switch (choice)
        {
            case Straight: MoveTrust(w, 1); if (house is { Legitimacy: < 80 }) Legit(1); break;
            case Relief:
                if (b.RegionId.Length == 0) { MoveTrust(w, 1); break; }
                Region(-ReliefFor(b)); MoveTrust(w, 1);
                if (chair != null) { int relief = Math.Min(ReliefSum(b), Math.Max(0, chair.Treasury.Credits)); chair.Treasury.Credits -= relief; Presentation.TurnStages.Note(w, chair, $"The Reach's purse: the relief of {w.Galaxy?.Region(b.RegionId)?.Name ?? "a region"}, found by {who.Name}, {office}", -relief); }
                foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) Shift(w, h, house, 6, RegardBook.Duty);
                if (ours) w.Log($"{who.Name}, {office}, finds the money for {w.Galaxy?.Region(b.RegionId)?.Name}. Its lanes are the safer for it.");
                break;
            case Favour:
                if (house != null) { house.Treasury.Credits += FavourSum(b); Presentation.TurnStages.Note(w, house, $"What {who.Name}, {office}, did your house a favour with", FavourSum(b)); }
                if (b.Stake > 0 && chair != null && chair.Id != who.HouseId) { int lost = Math.Min(b.Stake, Math.Max(0, chair.Treasury.Credits)); chair.Treasury.Credits -= lost; Presentation.TurnStages.Note(w, chair, $"The Reach's purse: a favour {who.Name}, {office}, did {house?.Name}", -lost); }
                MoveTrust(w, -3); exposed = Hash(b.Id + ":exposed") % (FavourSum(b) >= BigSum ? 3 : 4) == 0;
                break;
            case Both: Pay(w, who, -WorksCredits * 2); Region(-ReliefBy); Legit(3); MoveTrust(w, 1); break;   // good work, as either alone is: it mends a poor name, and does not gild a good one
            case Lanes: Pay(w, who, -WorksCredits); Region(-ReliefBy); MoveTrust(w, 1); break;
            case Grain: Pay(w, who, -WorksCredits); Legit(2); MoveTrust(w, 1); break;
            case Nothing: if (Funds(w, who) >= WorksCredits) MoveTrust(w, -1); break;   // one who could have paid and did not is noticed; one who could not is merely poor
            case Settle:
            {
                if (b.HouseA.Length == 0) break;
                var right = w.House(b.RightId); var other = w.House(b.RightId == b.HouseA ? b.HouseB : b.HouseA); b.WinnerId = b.RightId;
                int asked = TermsAsked(b), half = Payable(other, asked);   // what is paid is what is reported (persona playtest E1)
                if (right != null && other != null) { other.Treasury.Credits -= half; right.Treasury.Credits += half; Judged(w, who.Name, right.Id, other.Id, half, b, PraetorTermsHow, set: asked); }
                Shift(w, other, house, 4, RegardBook.Duty); Shift(w, right, house, WeightOf(b) == Doubtful ? 4 : -3, RegardBook.Duty);
                if (WeightOf(b) == Doubtful) { MoveTrust(w, 1); if (house is { Legitimacy: < 80 }) Legit(1); }
                if (ours || b.HouseA == mine || b.HouseB == mine) w.Log($"{who.Name}, praetor, brings {right?.Name} and {other?.Name} to terms, at {HalfWord(StakeOf(b))} of the {Money.Credits(StakeOf(b))} that turned on the suit. {other?.Name} pays {PaidOf(half, asked)}.");
                if (b.HouseA == mine || b.HouseB == mine) Ruled(w, b, b.RightId == mine, half);
                break;
            }
            case Law: case Friend: case Gift:
                if (b.HouseA.Length == 0) break;
                string winner = choice == Law ? b.RightId : choice == Friend ? TieWinner(w, b, who) ?? FriendOf(w, b, house) : BoughtWinner(w, b, who) ?? RicherOf(w, b), loser = winner == b.HouseA ? b.HouseB : b.HouseA;
                var win = w.House(winner); var lose = w.House(loser); bool just = winner == b.RightId; b.WinnerId = winner;
                int paid = Payable(lose, StakeOf(b)); b.Paid = paid;   // what is paid is what is reported (persona playtest E1: "paid 0 credits" under "has paid what the court set"), and what an appeal pays back
                if (win != null && lose != null) { lose.Treasury.Credits -= paid; win.Treasury.Credits += paid; Judged(w, who.Name, win.Id, lose.Id, paid, b, just ? "ruled on the law" : WeightOf(b) == Doubtful ? "ruled where the law was doubtful" : "ruled against the plain reading of the law", set: StakeOf(b)); }
                Shift(w, win, house, choice == Law ? 6 : choice == Friend ? 12 : 4, RegardBook.Duty); Shift(w, lose, house, choice == Law ? -6 : -12, RegardBook.Duty);
                if (choice == Law) { MoveTrust(w, 1); if (house is { Legitimacy: < 80 }) Legit(1); }
                else if (choice == Friend) { if (!just) { MoveTrust(w, -BentCost(b)); if (WeightOf(b) != Doubtful) Legit(-1); } else MoveTrust(w, -1); }   // a favour made known costs the court a little (D-15)
                else
                {
                    string? buyer = BoughtWinner(w, b, who);   // one already paid is not paid again
                    if (buyer == null)
                    {
                        Pay(w, who, GiftCredits); if (who.HouseId != mine) Presentation.TurnStages.Note(w, house, $"The gift {who.Name}, praetor, took for finding for {win?.Name}", GiftCredits);
                        if (win != null) { int gave = Math.Min(GiftCredits, Math.Max(0, win.Treasury.Credits)); win.Treasury.Credits -= gave; Presentation.TurnStages.Note(w, win, $"The gift {who.Name}, praetor, took of you for finding for you", -gave); }
                    }
                    MoveTrust(w, -4); exposed = Hash(b.Id + ":exposed") % 3 == 0;
                    if (buyer != null && exposed) BribeOut(w, buyer, who);
                }
                if (ours || winner == mine || loser == mine)
                    w.Log($"{who.Name}, praetor, finds for {win?.Name} against {lose?.Name}{(just ? "" : WeightOf(b) == Doubtful ? ", where the law was doubtful" : ", against the plain reading of the law")}. {lose?.Name} pays {PaidOf(paid, StakeOf(b))}.");
                if (winner == mine || loser == mine) Ruled(w, b, winner == mine, paid);
                break;
        }
        string what = b.Kind == Case ? (choice == Law ? "Sat as praetor and ruled on the law." : choice == Settle ? "Sat as praetor and brought two houses to terms." : choice == Friend ? "Sat as praetor and found for a friend." : "Sat as praetor and took a gift.")
            : b.Kind == Works ? (choice == Nothing ? "" : choice == Both ? "Gave the Reach lanes and grain in one year as aedile." : "Saw to the Reach's works as aedile.") : choice == Favour ? "" : "Kept the Reach's accounts as quaestor.";
        if (what.Length > 0 && LifeSystem.FirstTime(w, who, "business:" + b.RungId + ":" + (choice is Friend or Gift ? choice : "done"))) LifeSystem.Note(w, who, "office", what);
        if (choice == Favour || choice == Gift || (choice == Friend && b.WinnerId.Length > 0 && b.WinnerId != b.RightId && WeightOf(b) != Doubtful)) Record(w, who, b, choice, exposed);
        if (exposed) Expose(w, offices, who, b);
    }

    /// <summary>It comes out. The magistrate is removed, may not stand again for five years, and the house is thought the less of.</summary>
    private static void Expose(World w, OfficeCatalog offices, Character who, OfficeBusiness b)
    {
        var mine = w.Protagonist; var house = w.House(who.HouseId);
        Unseat(w, who.Id); PutOut(w, who, offices.Rung(b.RungId)?.Name.ToLowerInvariant() ?? "", b.Turn); OfficeSystem.Barred(w, offices, who); MoveTrust(w, -3);   // and any commission held goes the same day (D-05)
        if (house != null) LegitimacyBook.Move(w, house, -5, LegitimacyBook.Scandal, "What one of the house did in office came out");
        who.Flags.Add(ExposedChar); LifeSystem.Note(w, who, LifeSystem.Disgrace, "Was removed from office for taking money.");
        if (mine != null && who.HouseId == mine.HouseId) Mark(w, who.Id == mine.Id ? ExposedFlag : KinExposedFlag);
        w.Log($"It comes out that {who.Name} of {house?.Name}, {offices.Rung(b.RungId)?.Name.ToLowerInvariant()}, took money in office. {who.Name} is removed and may not stand again for {BarYears} years.");
    }

    /// <summary>What someone other than the player does with their year's business: by their nature.</summary>
    public static string Inclination(World w, Character c, OfficeBusiness b)
    {
        bool honest = c.NatureTraits.Contains("Honorable") || c.NatureTraits.Contains("Just");
        bool grasping = !honest && (c.NatureTraits.Contains("Ruthless") || c.NatureTraits.Contains("Cruel") || c.Ambition == "amass_a_fortune");
        // the loyal and the vengeful find for a friend three times in four, not always (the playtest of 2026-12, D1: a suit before one was
        // "100 in 100"); one in three of the rest is partial
        bool keen = c.NatureTraits.Contains("Loyal") || c.NatureTraits.Contains("Vengeful");
        bool partial = !honest && (keen ? Hash(b.Id + ":friend") % 100 < FriendOftenIn100 : Hash(c.Id + ":partial") % 3 == 0);
        if (b.Kind == Case && BoughtWinner(w, b, c) != null) return Gift;             // bought, and the buyer is before them
        if (b.Kind == Case && !honest && TieWinner(w, b, c) != null) return Friend;   // an old friend, or an old enemy, of one of the parties
        if (b.Kind == Case) return grasping && Hash(b.Id + ":take") % 2 == 0 ? Gift : partial && !grasping ? Friend : b.HouseA.Length > 0 && WeightOf(b) == Doubtful ? Settle : Law;
        if (b.Kind == Works) return Funds(w, c) < WorksCredits ? Nothing
            : Funds(w, c) >= WorksCredits * 6 && (c.NatureTraits.Contains("Proud") || c.Ambition is "master_the_senate" or "outshine_all_rivals") ? Both
            : b.RegionId.Length > 0 && Hash(b.Id + ":works") % 2 == 0 ? Lanes : Grain;
        return grasping && FavourSum(b) > 0 && Hash(b.Id + ":take") % 2 == 0 ? Favour : b.RegionId.Length > 0 && (honest || Hash(b.Id + ":relief") % 3 == 0) ? Relief : Straight;
    }

    /// <summary>The year's business: last year's that the player left undone is closed by the clerks; every sitting magistrate has new
    /// business; all but the player decide their own at once.</summary>
    private static void Business(World w, OfficeCatalog offices, PolicyCatalog? policy)
    {
        var p = w.Protagonist; w.WorldCounters.TryAdd(TrustKey, TrustStart);   // written down, so that what content does to it starts from where it stands
        using (Diagnostics.Perf.Time("ladder:close")) CloseDuties(w, offices, policy);
        HearHeld(w, offices);   // the suits naming the player's house that waited a year (docs/PLAYTHROUGH.md 12)
        Answered(w);    // a house the player sued this year answers it: with a counter-suit, if the law leans its way
        // the year's business of the player's office kept every year as last year, while it is routine: done, and one line in the brief
        // (persona playtest round 1, H-03)
        if (p is { Alive: true } && BusinessOf(w, p.Id) is { } kept && KeptFor(w, offices, p, kept) is { choice: { } choice, refusal: null })
        {
            string said = StakesSay(StakesOf(w, policy, null, kept, choice)); var keptHouse = w.House(p.HouseId); string? standing = keptHouse != null ? Standing(keptHouse, kept.Kind) : null;
            Decide(w, offices, p, choice, kept); Bump(w, KeptCounter);
            if (keptHouse != null && standing is { Length: > 0 }) keptHouse.StandingDuties[kept.Kind] = standing;   // a year that could not do what is kept did the next best, and the choice kept stays (D-19)
            string what = kept.Kind == Case ? "You ruled on the year's case as last year" : kept.Kind == Works ? "You saw to the year's works as last year" : "You kept the year's accounts as last year";
            w.Log($"{what}: {BusinessLabel(w, kept, choice).ToLowerInvariant()}{(said.Length > 0 ? " (" + said + ")" : "")}.");
        }
        foreach (var b in w.OfficeWork.Where(b => b.Choice.Length == 0 && !b.Held).ToList())   // a held suit waits for its hearing
        {
            b.Choice = "left"; MoveTrust(w, -1);
            if (p != null && b.HolderId == p.Id) Undone(w, p);
        }
        w.OfficeWork.RemoveAll(b => b.Turn < w.Turn - 1); SuitsForgotten(w);
        var taken = new HashSet<string>(); (List<House> houses, List<(House a, House b, int heat)> pairs)? docket = null;
        foreach (var seat in w.Magistrates.OrderBy(m => m.OfficeId, StringComparer.Ordinal).ThenBy(m => m.CharacterId, StringComparer.Ordinal).ToList())
        {
            var rung = offices.Rung(seat.OfficeId); var who = w.Char(seat.CharacterId); if (rung == null || who is not { Alive: true }) continue;
            OfficeBusiness b; using (Diagnostics.Perf.Time("ladder:make")) { b = Make(w, seat, rung, taken, ref docket); w.OfficeWork.Add(b); }
            using (Diagnostics.Perf.Time("ladder:decide")) if (p == null || who.Id != p.Id)
            {
                if (p != null && b.Kind == Case && (b.HouseA == p.HouseId || b.HouseB == p.HouseId)) HoldOver(w, who, b, p.HouseId);   // it waits a year, and the house is told
                else Decide(w, offices, who, Inclination(w, who, b), b);
            }
        }
        // above where it starts, a good name fades a point a year; below it, nothing mends it but honest dealing (a point a year, above)
        int t = Trust(w); if (t > TrustStart) w.WorldCounters[TrustKey] = t - 1;
        using (Diagnostics.Perf.Time("ladder:trust")) { TrustYear(w); TrustApart(w); }
    }

    // ---------------- the year ----------------

    public static void Tick(World w, OfficeCatalog offices, PolicyCatalog? policy = null)
    {
        w.WorldFlags.Remove(BenchFlag); w.WorldFlags.Remove(SeatFlag); w.WorldFlags.Remove(ChargeFlag); w.WorldFlags.Remove(DeskFlag);
        w.WorldFlags.Remove(StandingFlag); w.WorldFlags.Remove(MagistrateFlag); w.WorldFlags.Remove(AedileFlag); w.WorldFlags.Remove(BusinessFlag); w.WorldFlags.Remove("case_won"); w.WorldFlags.Remove("case_lost");
        foreach (var f in DeedFlags) if (w.WorldFlags.Contains(f) && w.Counter("mark:" + f) < w.Turn - 1) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        foreach (var c in w.Characters.Values) { if (!w.HasFlag(ElectedFlag) && !w.HasFlag(KinElectedFlag)) c.Flags.Remove(ElectedChar); c.Flags.Remove(StandingChar); }
        if (!w.HasFlag(ExposedFlag) && !w.HasFlag(KinExposedFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(ExposedChar);
        VoteMarks.ClearLadder(w);
        if (!w.HasFlag(SpokenForFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(SpokenForChar);
        if (!w.HasFlag(PatronFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(PatronChar);
        if (!w.HasFlag(FellOutFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(FellOutChar);
        if (!w.HasFlag(TakenAlongFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(TakenAlongChar);
        if (!w.HasFlag(BlamedFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(BlamesChar);
        if (!w.HasFlag(SuitWonFlag) && !w.HasFlag(SuitLostFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(SuedChar);
        if (!w.HasFlag(ChargeAdmittedFlag)) foreach (var c in w.Characters.Values) c.Flags.Remove(AdmittedChar);
        if (!Active(w, offices)) { LadderEnds(w, offices); w.Magistrates.Clear(); w.Candidacies.Clear(); w.OfficeWork.Clear(); w.OfficeRecord.Clear(); w.Indictments.Clear(); w.Campaigns.RemoveAll(f => !f.Counted); ThroneYear(w); return; }
        var p = w.Protagonist; var house = p != null ? w.House(p.HouseId) : null;

        // a seat lapses with its holder; a holder is paid
        foreach (var m in w.Magistrates.ToList())
        {
            var c = w.Char(m.CharacterId);
            if (c is not { Alive: true } || c.Flags.Contains(LifeSystem.FrailChar))
            {
                w.Magistrates.Remove(m);
                if (c is { Alive: true }) w.Log($"{c.Name} is too frail to sit, and gives up the seat of {offices.Rung(m.OfficeId)?.Name.ToLowerInvariant() ?? "a magistrate"}.");
                continue;
            }
            m.HouseId = c.HouseId;
            if (offices.Rung(m.OfficeId) is { Stipend: > 0 } rung && house != null && c.HouseId == house.Id) { c.Purse += rung.Stipend; AnnalsSystem.Earned(w, house.Id, AnnalsSystem.OfficesTally, rung.Stipend); }
        }
        using (Diagnostics.Perf.Time("ladder:business")) Business(w, offices, policy); using (Diagnostics.Perf.Time("ladder:duties")) Duties(w, offices, policy); using (Diagnostics.Perf.Time("ladder:courts")) Courts(w, offices); using (Diagnostics.Perf.Time("ladder:patrons")) Patrons(w); OthersCampaign(w, offices);
        if (p is not { Alive: true } || house == null) return;
        if (BusinessOf(w, p.Id) != null) w.WorldFlags.Add(BusinessFlag);
        if (DutyOf(w, p.Id, Hearing, Appeal) != null) w.WorldFlags.Add(BenchFlag);
        if (DutyOf(w, p.Id, SeatKind) != null) w.WorldFlags.Add(SeatFlag);
        if (DutyOf(w, p.Id, Charge) != null) w.WorldFlags.Add(ChargeFlag);
        if (DutyOf(w, p.Id, Desk, Posting, Brief, Ledgers, Watch) != null) w.WorldFlags.Add(DeskFlag);
        w.Candidacies.RemoveAll(cd => w.Char(cd.CharacterId) is not { Alive: true } c || c.HouseId != house.Id || Bar(w, offices, c, offices.Rung(cd.RungId)) != null);

        // The people of the house stand for themselves (docs/PROCESS.md): one who wants to rise and be heard, or to be first, puts
        // their name down two years before the count for the highest rung open to them.
        if (w.FamilyAutonomy > 0 && NextIn(w, offices) <= 2)
            foreach (var c in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != p.Id && c.Age >= Adult && c.Ambition is "master_the_senate" or "outshine_all_rivals" or "seize_the_throne").OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
            {
                if (c.HouseId != house.Id || c.Id == p.Id || w.Candidacies.Any(cd => cd.CharacterId == c.Id) || w.Counter(AskedKey(c.Id)) == Term(w, offices)) continue;
                var rung = Next(w, offices, c); if (rung == null) continue;
                w.Candidacies.Add(new Candidacy { RungId = rung.Id, CharacterId = c.Id });
                w.Log($"{c.Name} has put {Pronoun.His(c)} name down for {rung.Name.ToLowerInvariant()}.");
            }
        // an aedile of the house with the money gives their games without being told
        foreach (var m in w.Magistrates.Where(m => m.HouseId == house.Id && m.CharacterId != p.Id).ToList())
            if (w.Char(m.CharacterId) is { } kin && GamesRefusal(w, offices, kin) == null && kin.Purse >= (offices.Rung(m.OfficeId)?.Games ?? 0) + 5) Games(w, offices, kin);

        foreach (var cd in w.Candidacies) w.Char(cd.CharacterId)?.Flags.Add(StandingChar);
        SpeakDue(w, offices, p);   // the head's word to speak for one of the house at their next election: reminded once they stand, or lapsed (LadderSystem.Word.cs)
        foreach (var c in w.Characters.Values.Where(c => !c.Flags.Contains(StandingChar))) c.Flags.Remove(VoteMarks.StandingHeardChar);   // counted or withdrawn: the next candidacy is news again
        if (w.Candidacies.Any(cd => cd.CharacterId == p.Id)) w.WorldFlags.Add(StandingFlag);
        if (Seat(w, p.Id) is { } mine) { w.WorldFlags.Add(MagistrateFlag); if ((offices.Rung(mine.OfficeId)?.Games ?? 0) > 0) w.WorldFlags.Add(AedileFlag); }
        // the warning a year before the year of a count is told after the year's deaths (TurnController, ElectionWatches.Warn)
    }
}
