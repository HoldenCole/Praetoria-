using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The offices of the Reach (GDD §8 "the gap between office-power and house-power"). An office is the state's: granted by a Commission
/// motion (<see cref="SenateSystem"/>) to a house whose member has the rank on the office's track, held until the Senate commissions
/// another, the holder dies without a qualified kinsman, the house falls, or — for the Admiralty — the holder's house makes war on the
/// chair (treason). The Emperor holds every office by the throne. The Admiralty commands the <b>office fleets</b> (<see cref="Fleet.Office"/>):
/// they sail under the holder's colours and fight its wars, but the chair pays their upkeep and the state's bunkers their fuel; stripped,
/// they return to the chair. Flags for the player: <c>holds_office:&lt;id&gt;</c>, <c>office_granted</c>, <c>office_lost</c>,
/// <c>office_vacant:&lt;id&gt;</c>, <c>treason</c>.
/// </summary>
public static class OfficeSystem
{
    public const int TreasonLegitimacy = 6, GrantLegitimacy = 2;
    public static readonly string[] TurnFlags = { "office_granted", "office_lost", "treason" };

    public static OfficeHolding? Holding(World w, string officeId) => w.Offices.FirstOrDefault(o => o.OfficeId == officeId);
    public static string? HolderHouse(World w, string officeId) => Holding(w, officeId)?.HouseId;
    public static bool Holds(World w, string houseId, string officeId) => HolderHouse(w, officeId) == houseId;
    public static IEnumerable<OfficeHolding> HeldBy(World w, string houseId) => w.Offices.Where(o => o.HouseId == houseId);

    /// <summary>The best-qualified living member of a house for an office: the office's track, at least its rank; highest rank, then id. Null if none.</summary>
    /// <summary>What an office asks of the one who would hold it, in the words the ladder uses: one rule, said one way wherever it is refused.</summary>
    public static string Wants(OfficeCatalog offices, OfficeDef def, World? w = null)
    {
        var parts = new List<string>();
        int age = w != null && def.Elected ? SenateActs.AgeFor(w, def.MinAge) : def.MinAge;
        if (def.MinAge > 0) parts.Add($"{age} or older");
        if (def.MinRank > 0) parts.Add(def.Track.Length > 0 ? $"of rank {def.MinRank} or higher in {def.Track}" : $"of rank {def.MinRank} or higher in a service");
        string req = def.Requires.Length > 0 ? (offices.Rung(def.Requires)?.Name ?? offices.Def(def.Requires)?.Name ?? def.Requires).ToLowerInvariant() : "";
        if (req.Length > 0) parts.Add($"to have been {req}");
        string said = parts.Count == 0 ? "anyone of the house" : string.Join(", ", parts);
        // one of great merit stands sooner, and without the rung below (docs/LADDER.md, "Merit, and the abler candidate")
        if (def.Elected && (def.MinAge > 0 || req.Length > 0))
            said += $"; or, of merit {LadderSystem.GreatMerit} or more, " + string.Join(" and ", new[] { def.MinAge > 0 ? $"{Math.Max(SenateActs.YoungestOffice, age - LadderSystem.GreatYounger)} or older" : "", req.Length > 0 ? $"without having been {req}" : "" }.Where(x => x.Length > 0));
        return said;
    }

    /// <summary>The age an office asks of this person: for an elected office the law's (<see cref="SenateActs.AgeFor"/>), and
    /// <see cref="LadderSystem.GreatYounger"/> years less of one of great merit (<see cref="LadderSystem.Great"/>), never under the youngest
    /// any office is held at.</summary>
    public static int AgeAsked(World w, OfficeDef def, Character c) =>
        def.MinAge <= 0 || !def.Elected ? def.MinAge : Math.Max(SenateActs.YoungestOffice, SenateActs.AgeFor(w, def.MinAge) - (LadderSystem.Great(c) ? LadderSystem.GreatYounger : 0));
    /// <summary>Whether this person has the rung an office asks: held it, or, for an elected office, of great merit, who need not have.</summary>
    public static bool HasRung(OfficeDef def, Character c) => def.Requires.Length == 0 || c.Cursus.Contains(def.Requires) || def.Elected && LadderSystem.Great(c);
    /// <summary>Who of a house would hold the office. The player is one person: when the head of the player's house is
    /// qualified it is the head who stands, whatever a relative's rank; otherwise the highest in rank who is. For an elected office, nobody
    /// who commands a fleet away from the capital without the Senate's leave to stand in absence (<see cref="TriumphSystem.MayStand"/>),
    /// unless <paramref name="evenAway"/>.</summary>
    public static Character? Candidate(World w, OfficeDef def, string houseId, bool evenAway = false) =>
        w.LivingCharacters().Where(c => c.HouseId == houseId && (def.Track.Length == 0 || c.CareerTrack == def.Track) && c.CareerRank >= def.MinRank
                && c.Age >= AgeAsked(w, def, c) && HasRung(def, c)   // the ladder: an age, and a rung already held, but less of one of great merit (docs/LADDER.md)
                && w.Counter(LadderSystem.BarredKey(c.Id)) <= w.Turn && (!def.Elected || evenAway || TriumphSystem.MayStand(w, c)) && !ChargeSystem.Abroad(w, c) && Deeds.Away(w, c) == null
                && (!def.Elected || w.Counter(ChargeSystem.CourtBarKey(c.Id)) <= w.Turn)   // one a court convicted is not elected to the chair that commands the office hulls while the bar runs (round 2, F-09)
                && (!def.Elected || !w.Counts.Any(r => r.Turn == w.Turn && r.CharacterId == c.Id)))   // one who stood at this year's count of the ladder does not stand for consul as well (persona playtest, round 2, D-03: "elected both Junior Consul and praetor")   // nor one in exile (docs/LADDER.md, "A charge against the powerful")   // one removed from office for taking money holds no office of the Reach until the bar is out (docs/PLAYTHROUGH.md: a convicted man was elected consul, a banned man commissioned)
            .OrderByDescending(c => c.Id == w.ProtagonistId).ThenByDescending(c => c.CareerRank).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>What a fleet held by office may be used for, by whom and for how long, as these rules have it
    /// (docs/PLAYTHROUGH.md, War and peace: "an office with a fleet says what the fleet may be used for and for how long").</summary>
    public static string FleetTerms(World w, OfficeCatalog offices, Fleet f)
    {
        if (!f.Office) return "";
        var def = offices.Defs.FirstOrDefault(d => d.CommandsFleets); var held = def != null ? Holding(w, def.Id) : null; var chair = RegionSystem.CapitalHolder(w);
        string pays = chair != null ? $"{(chair.Id == f.OwnerId ? "Your house, which holds the capital, pays" : chair.Name + ", which holds the capital, pays")} its upkeep, and the state's bunkers fuel it." : "No house holds the capital, so its upkeep falls on the house that sails it.";
        if (w.CivilWar is { SwordHouseId.Length: > 0 } cw && cw.SwordHouseId == f.OwnerId) return $"The Reach's squadron, under the Senate's sword while the civil war lasts. {pays}";
        if (ConsulSystem.FleetHouse(w) is { } consul && consul == f.OwnerId)
            return w.Emergency is { Terms: ConsulSystem.Wide } em && em.HouseId == consul ? $"The Reach's squadron, under the consul's command while the emergency powers run (to year {em.Until}). {pays}"
                : $"The Reach's squadron, under the consul's command for the year: it returns to the Admiral or the chair at the end of next year's session. {pays}";
        if (def == null || held == null || held.HouseId != f.OwnerId) return $"The Reach's squadron. No house holds the office that commands it, so it sails under the colours of the house that holds the capital. {pays}";
        string who = w.Char(held.CharacterId)?.Name ?? "one of the house", treason = chair != null && chair.Id != f.OwnerId ? $", or the house makes war on {chair.Name}, which is treason and strips the office" : "";
        return $"The Reach's squadron, under your colours while {who} is {def.Name} (since year {held.SinceTurn}). There is no term: it is the house's until the Senate commissions another, no one of the house has the rank to hold the office{treason}. "
            + $"It sails and fights where you send it, in your own wars as well. {pays} It is kept apart from your own fleets, and it is not yours to pay off.";
    }

    /// <summary>The house the office fleets belong to when no Admiral holds them: the chair, else no one.</summary>
    public static string? FleetsDefaultOwner(World w) => RegionSystem.CapitalHolder(w)?.Id;

    public static void Grant(World w, OfficeDef def, string houseId, Character who)
    {
        var mine = w.Protagonist?.HouseId;
        var old = Holding(w, def.Id);
        // a commission carried that undoes the player's own: the player is told (persona playtest, round 2, C-07)
        if (old != null && old.HouseId == mine && houseId != mine) w.Tell("warn", $"The Senate commissions {w.House(houseId)?.Name ?? "another house"} as {def.Name}, and that undoes yours: {w.Char(old.CharacterId)?.Name ?? "your holder"} is relieved of the office{(w.Turn - old.SinceTurn < 1 ? ", held for less than a year, and not counted as held" : "")}.", "senate:offices", houseId);
        if (old != null) Strip(w, def, "the Senate commissions another", false, told: old.HouseId == mine && houseId != mine);
        w.Offices.Add(new OfficeHolding { OfficeId = def.Id, HouseId = houseId, CharacterId = who.Id, SinceTurn = w.Turn, FirstHeld = !who.Flags.Contains(AmbitionSystem.HeldPrefix + def.Id) });
        var house = w.House(houseId); if (house != null) LegitimacyBook.Move(w, house, GrantLegitimacy, LegitimacyBook.Offices, "An office granted: " + def.Name);
        who.Flags.Add("office:" + def.Id); who.Flags.Add(AmbitionSystem.HeldPrefix + def.Id);   // kept when the office is gone: the ladder of an ambition counts it (C-16)
        if (def.CommandsFleets && ConsulSystem.FleetHouse(w) == null) foreach (var f in w.Fleets.Values.Where(f => f.Office)) f.OwnerId = houseId;   // not while a consul commands them (D-01)
        w.WorldCounters["offices_granted"] = w.Counter("offices_granted") + 1;
        if (houseId == mine) w.WorldFlags.Add("office_granted");
        w.Log($"{who.Name} was commissioned {def.Name}{(def.CommandsFleets ? "; the office fleets sail under the colours of " + (house?.Name ?? houseId) : "")}.");
    }

    /// <summary>Vacate an office. The fleets go back to the chair; the holder's house loses the grant's legitimacy, and more for treason.
    /// An office the player's house loses is said in the year's brief the year it goes, with why (persona playtest, round 3: "a sister's
    /// loss of the Treasury was never reported"), unless the caller has said it already (<paramref name="told"/>).</summary>
    public static void Strip(World w, OfficeDef def, string reason, bool treason, bool told = false)
    {
        var mine = w.Protagonist?.HouseId; var h = Holding(w, def.Id); if (h == null) return;
        w.Offices.Remove(h);
        var house = w.House(h.HouseId); var who = w.Char(h.CharacterId); who?.Flags.Remove("office:" + def.Id);
        if (h.FirstHeld && w.Turn - h.SinceTurn < 1) who?.Flags.Remove(AmbitionSystem.HeldPrefix + def.Id);   // held less than a year: not counted to an ambition (C-07)
        if (house != null) LegitimacyBook.Move(w, house, -(treason ? TreasonLegitimacy : GrantLegitimacy), LegitimacyBook.Offices, (treason ? "An office taken away for treason: " : "An office lost: ") + def.Name);
        if (def.CommandsFleets) { var back = FleetsDefaultOwner(w); foreach (var f in w.Fleets.Values.Where(f => f.Office && f.OwnerId == h.HouseId)) f.OwnerId = back ?? f.OwnerId; }
        if (h.HouseId == mine) { w.WorldFlags.Add("office_lost"); if (treason) w.WorldFlags.Add("treason"); }
        if (h.HouseId == mine && !told) w.Tell("warn", LostSays(w, def, h, reason, treason), "senate:offices", h.CharacterId);
        w.Log(treason
            ? $"{house?.Name ?? h.HouseId} turned the Reach's guns on the chair: {who?.Name ?? "its admiral"} was stripped of the {def.Name} for treason, and the office fleets return to the chair."
            : $"{who?.Name ?? "The holder"} was relieved of the {def.Name}: {reason}.");
    }

    /// <summary>An office the player's house has lost, in a sentence: "Mira Voss of your house is put out of the office of Treasurer of the
    /// Reach: a court has barred her from office until year 24, and the office falls vacant."</summary>
    public static string LostSays(World w, OfficeDef def, OfficeHolding h, string reason, bool treason)
    {
        var who = w.Char(h.CharacterId); string name = who?.Name ?? "the holder";
        string whose = who?.Id == w.Protagonist?.Id ? "You are" : $"{name} of your house is";
        string office = def.Elected ? $"the {def.Name}'s chair" : $"the office of {def.Name}";
        return treason ? $"{whose} stripped of {office} for treason: the house is at war with the chair, and the office fleets return to it."
            : $"{whose} put out of {office}: {reason}.";
    }

    /// <summary>The flag of a consul's chair whose holder died in the term: a suffect is elected at the year's end
    /// (<see cref="ElectionSystem.HoldSuffect"/>).</summary>
    public const string SuffectPrefix = "suffect_due:";

    /// <summary>The year's deaths, at once (persona playtest, round 2, D-02): every office whose holder has died falls vacant the day
    /// the holder dies, so no chair is shown held by the dead for a year. Run after the year's deaths; the yearly <see cref="Tick"/>
    /// does the same for a death at any other step. Not under a throne, where the Emperor's house holds every office.</summary>
    public static void Deaths(World w, OfficeCatalog offices)
    {
        if (offices.IsEmpty || w.Era == "imperium") return;
        foreach (var def in offices.Defs)
            if (Holding(w, def.Id) is { } h && w.Char(h.CharacterId) is not { Alive: true } && w.House(h.HouseId) != null) Fell(w, def, h, w.Char(h.CharacterId));
    }

    /// <summary>A holder has died: the office falls vacant. Not a loss the house is blamed for, so no legitimacy goes and the player is
    /// not told they were relieved of it. A commission is the Senate's to give again; a consul's chair is filled by a suffect, elected
    /// at the year's end for the rest of the term.</summary>
    private static void Fell(World w, OfficeDef def, OfficeHolding h, Character? who)
    {
        var mine = w.Protagonist?.HouseId; var house = w.House(h.HouseId);
        w.Offices.Remove(h); who?.Flags.Remove("office:" + def.Id);
        // the office says why it is vacant, and since when (round 4, politician I7: the commission carried, the Speaker "vacant", and only the Chronicle said he died)
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(FellPrefix + def.Id + ":", StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k);
        if (who != null) w.WorldCounters[FellPrefix + def.Id + ":" + who.Id] = w.Turn;
        if (def.CommandsFleets) { var back = FleetsDefaultOwner(w); foreach (var f in w.Fleets.Values.Where(f => f.Office && f.OwnerId == h.HouseId)) f.OwnerId = back ?? f.OwnerId; }
        string name = who?.Name ?? "the holder";
        if (def.Elected)
        {
            w.WorldFlags.Add(SuffectPrefix + def.Id);
            string when = w.Emergency != null ? "when the emergency powers are laid down" : "at the year's end";
            w.Tell(h.HouseId == mine ? "warn" : "info", $"{name} died {Article(def.Name)} {def.Name}, and the chair is empty: the Senate will elect a suffect consul {when}, to sit out the term.", "senate:offices", who?.Id ?? "");
        }
        else
        {
            w.Log($"The {def.Name} fell vacant at the death of {name}{(house != null ? " of " + house.Name : "")}: the Senate would commission another{(def.CommandsFleets ? ", and the office fleets return to the chair" : "")}.");
            if (h.HouseId == mine) w.Tell("info", $"{name} died {Article(def.Name)} {def.Name}, and the office falls vacant: it does not pass to the house, and the Senate will commission another.", "senate:offices", who?.Id ?? "");
        }
    }
    /// <summary>The counter that keeps the year an office's holder died in it: <c>office_fell:&lt;office&gt;:&lt;character&gt;</c>.</summary>
    public const string FellPrefix = "office_fell:";
    /// <summary>Why an office stands vacant, where its holder died in it: "vacant since year 3, when Ulric Ferro of House Ferro, who held it,
    /// died", or "" (round 4, politician I7).</summary>
    public static string FellSays(World w, string officeId)
    {
        if (Holding(w, officeId) != null) return "";
        var k = w.WorldCounters.Where(kv => kv.Key.StartsWith(FellPrefix + officeId + ":", StringComparison.Ordinal)).OrderByDescending(kv => kv.Value).Select(kv => kv).FirstOrDefault();
        if (k.Key == null || w.Char(k.Key[(FellPrefix.Length + officeId.Length + 1)..]) is not { } dead) return "";
        return $"vacant since year {k.Value}, when {dead.Name}{(w.House(dead.HouseId) is { } dh ? " of " + dh.Name : "")}, who held it, died";
    }
    private static string Article(string office) => office.Length > 0 && "AEIOU".Contains(char.ToUpperInvariant(office[0])) ? "an" : "a";

    /// <summary>One a court or a reading of the accounts has put out of office and barred (persona playtest, round 2, D-05: "Ulric Ferro
    /// is removed and may not stand again for 5 years, and the Offices tab kept him as Speaker"): every commission he holds goes at
    /// once, the same day. A consulship runs its term.</summary>
    public static void Barred(World w, OfficeCatalog offices, Character who)
    {
        if (offices.IsEmpty) return;
        int until = w.Counter(LadderSystem.BarredKey(who.Id)); if (until <= w.Turn) return;
        foreach (var def in offices.Defs.Where(d => !d.Elected).ToList())
            if (Holding(w, def.Id) is { } h && h.CharacterId == who.Id)
                Strip(w, def, $"a court has barred {Pronoun.Him(who)} from office until year {until}, and the office falls vacant", false);
    }

    /// <summary>The Emperor holds every office by the throne (GDD §8).</summary>
    public static void TakeAll(World w, OfficeCatalog offices, string houseId)
    {
        var house = w.House(houseId); var head = house != null ? Economy.HeadOf(w, house) : null; if (head == null) return;
        EndConsulships(w, offices);   // the consuls are the Republic's: no consulship under a throne, held by the throne or by anyone (round 2, F-09)
        foreach (var def in offices.Defs.Where(d => !d.Elected))
        {
            var h = Holding(w, def.Id); if (h?.HouseId == houseId && h.CharacterId == head.Id) continue;
            if (h?.HouseId == houseId) { w.Char(h.CharacterId)?.Flags.Remove("office:" + def.Id); h.CharacterId = head.Id; h.SinceTurn = w.Turn; head.Flags.Add("office:" + def.Id); continue; }   // the living Emperor, never the dead one (persona playtest, round 2, C-16)
            if (h != null) { w.Offices.Remove(h); w.Char(h.CharacterId)?.Flags.Remove("office:" + def.Id); }
            w.Offices.Add(new OfficeHolding { OfficeId = def.Id, HouseId = houseId, CharacterId = head.Id, SinceTurn = w.Turn });
            head.Flags.Add("office:" + def.Id);
        }
    }

    /// <summary>The consuls' terms end at the throne (persona playtest, round 2, F-09: "You are elected Junior Consul. Aldric Voss of House
    /// Voss sits beside you as Senior Consul", under the throne of Aldric Voss): every elected chair is left, with no standing lost for it,
    /// and a chair owed a suffect is owed none. Under a throne only; each chair once.</summary>
    public static void EndConsulships(World w, OfficeCatalog offices)
    {
        if (!w.IsImperium) return;
        foreach (var def in offices.Defs.Where(d => d.Elected))
        {
            w.WorldFlags.Remove(SuffectPrefix + def.Id);
            if (Holding(w, def.Id) is not { } h) continue;
            w.Offices.Remove(h); var who = w.Char(h.CharacterId); who?.Flags.Remove("office:" + def.Id);
            w.Log($"{who?.Name ?? "The consul"} left the {def.Name}'s chair: a throne stood, and the Reach had no consuls.");
        }
    }

    /// <summary>A fallen house's offices are vacated.</summary>
    public static void Vacate(World w, OfficeCatalog offices, string houseId)
    {
        foreach (var h in w.Offices.Where(o => o.HouseId == houseId).ToList()) { var def = offices.Def(h.OfficeId); if (def != null) Strip(w, def, "the house is no more", false); else w.Offices.Remove(h); }
    }

    /// <summary>Each turn: a dead holder's office passes within the house or falls vacant, treason is punished, stipends are paid, flags are written.</summary>
    public static void Tick(World w, OfficeCatalog offices)
    {
        if (offices.IsEmpty) return;
        var mine = w.Protagonist?.HouseId; var chair = RegionSystem.CapitalHolder(w);   // turn flags are cleared by SenateSystem.Tick before motions resolve
        if (w.Era == "imperium" && ThroneSystem.Emperor(w) is { } emperor) TakeAll(w, offices, emperor.Id);   // the Emperor holds every office by the throne
        ConsulSystem.Lapse(w, offices);   // a consul's command of the office hulls whose year is out (D-01)
        foreach (var def in offices.Defs)
        {
            var h = Holding(w, def.Id); if (h == null) continue;
            var house = w.House(h.HouseId); var who = w.Char(h.CharacterId);
            if (house == null) { w.Offices.Remove(h); continue; }
            if (who is not { Alive: true })
            {
                // an office is the person's, not the house's (persona playtest, round 2, D-02): a dead holder's chair falls vacant, a
                // commission to be given again and a consulship to a suffect elected at the year's end. Under a throne the Emperor's
                // house holds every office by the throne, and it passes with the throne as before
                if (w.Era != "imperium") { Fell(w, def, h, who); continue; }
                var next = Candidate(w, def, house.Id, evenAway: true);   // succeeding to a seat is not standing for it: one who commands away may take it up (docs/LADDER.md)
                if (next != null) { h.CharacterId = next.Id; h.SinceTurn = w.Turn; next.Flags.Add("office:" + def.Id); w.Log($"{next.Name} took up the {def.Name} for {house.Name}."); }
                else { Strip(w, def, "no one of the house has the rank to hold it", false); continue; }
            }
            // a holder a court has barred from office gives a commission up (persona playtest, round 1, C-12: "Ulric Ferro, convicted and barred,
            // is still at the rostrum as Speaker"): the office falls vacant, to be commissioned again. Not a consulship, which runs its term
            if (!def.Elected && w.Char(h.CharacterId) is { } barred && w.Counter(LadderSystem.BarredKey(barred.Id)) > w.Turn)
            { Strip(w, def, $"a court has barred {Pronoun.Him(barred)} from office until year {w.Counter(LadderSystem.BarredKey(barred.Id))}, and the office falls vacant", false); continue; }
            if (def.CommandsFleets && chair != null && chair.Id != house.Id && w.AtWar(house.Id, chair.Id)) { Strip(w, def, "treason", true); continue; }
            // the stipend comes from the chair; under a throne from the throne's house, which pays nothing to itself (round 2, F-09:
            // "The stipends come 'from House Aurelian'" to an Emperor who had cast it down)
            var payer = w.IsImperium && ThroneSystem.Emperor(w) is { } throne ? throne : chair;
            if (def.Stipend > 0 && payer != null && payer.Id != house.Id) { int paid = Math.Min(def.Stipend, Math.Max(0, payer.Treasury.Credits)); payer.Treasury.Credits -= paid; house.Treasury.Credits += paid; Presentation.TurnStages.Note(w, house, $"The stipend of the {def.Name}, from {payer.Name}", paid); Presentation.TurnStages.Note(w, payer, $"The stipend of the {def.Name}, to {house.Name}", -paid); AnnalsSystem.Earned(w, house.Id, AnnalsSystem.OfficesTally, paid); }
            if (def.CommandsFleets && w.CivilWar is not { SwordHouseId.Length: > 0 } && ConsulSystem.FleetHouse(w) == null)
            {
                foreach (var f in w.Fleets.Values.Where(f => f.Office && f.OwnerId != house.Id)) f.OwnerId = house.Id;   // the Admiral's colours on every office hull
                Rebuild(w, house);   // and an Admiralty with no squadron left is given one again (round 3, the war gamer's 17: "the Admiral of the Reach commands nothing")
            }
        }
        if (w.CivilWar is { SwordHouseId.Length: > 0 } cw) CaesarSystem.ArmTheSword(w, cw);   // the Senate's sword commands them while the war lasts
        else if (!offices.Defs.Any(d => d.CommandsFleets && Holding(w, d.Id) != null) && FleetsDefaultOwner(w) is { } chairId)
            foreach (var f in w.Fleets.Values.Where(f => f.Office && f.OwnerId != chairId && w.Counter(CaesarSystem.SwordHeldKey) > 0)) f.OwnerId = chairId;   // and they go home when it is over
        if (w.CivilWar == null) w.WorldCounters.Remove(CaesarSystem.SwordHeldKey);
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("holds_office:") || f.StartsWith("office_vacant:")).ToList()) w.WorldFlags.Remove(f);
        foreach (var def in offices.Defs)
        {
            var h = Holding(w, def.Id);
            if (h == null) w.WorldFlags.Add("office_vacant:" + def.Id);
            else if (h.HouseId == mine) w.WorldFlags.Add("holds_office:" + def.Id);
        }
    }

    /// <summary>The counter of the turn the office fleets were found gone, and the years the state's yards take to launch them again.</summary>
    public const string OfficeFleetGoneKey = "office_fleet_gone";
    public const int OfficeFleetRebuildYears = 2;

    /// <summary>The office fleets lost to the last hull: two years on, the state's yards launch the squadron again at the capital, three frigates
    /// and a cruiser under the Admiral's colours (docs/SENATE.md, "The offices of the Reach"). The Admiralty is a command, not a title.</summary>
    private static void Rebuild(World w, House house)
    {
        if (w.Fleets.Values.Any(f => f.Office)) { w.WorldCounters.Remove(OfficeFleetGoneKey); return; }
        if (w.Galaxy is not { Capital.Length: > 0 } g) return;
        if (!w.WorldCounters.TryGetValue(OfficeFleetGoneKey, out int gone)) { w.WorldCounters[OfficeFleetGoneKey] = w.Turn; return; }
        if (w.Turn < gone + OfficeFleetRebuildYears) return;
        w.WorldCounters.Remove(OfficeFleetGoneKey);
        string name = w.IsImperium ? "The Imperial Home Fleet" : "The Reach Squadron", place = g.System(g.Capital)?.Name ?? g.Capital;
        var f = new Fleet { Id = $"fleet_office_{w.Turn}", Name = name, OwnerId = house.Id, SystemId = g.Capital, Office = true, Readiness = 50, Loyalty = 70, Supply = 100, ArrivedTurn = w.Turn,
            Ships = new Dictionary<string, int> { ["frigate"] = 3, ["cruiser"] = 1 } };
        f.Recount(); w.Fleets[f.Id] = f;
        ReadinessBook.Begin(w, f, ReadinessBook.Raised, f.Readiness);
        string text = $"The state's yards launched {name} again at {place}: three frigates and a cruiser, under the colours of {house.Name} by the Admiralty.";
        w.Log(text);
        if (house.Id == w.Protagonist?.HouseId) w.Tell("good", text, "military", f.Id);
    }

    /// <summary>The office fleets a house commands by the Admiralty, for the Service tab: "The Reach Squadron, 4 hulls at Aurelia Prime".</summary>
    public static List<Fleet> OfficeFleetsOf(World w, string houseId) => w.Fleets.Values.Where(f => f.Office && f.OwnerId == houseId).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();

    /// <summary>Sphere influence an office confers on a house.</summary>
    public static int SphereBonus(World w, OfficeCatalog offices, string houseId, string sphereId) =>
        HeldBy(w, houseId).Sum(h => offices.Def(h.OfficeId) is { } d && d.Sphere == sphereId ? d.SphereBonus : 0);
}
