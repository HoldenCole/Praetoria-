using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Family autonomy (GDD §18 "people, not puppets"): the player's own kin have ambitions and loyalties of their own.
/// Each turn an adult member who is ambitious or arrogant and ill-disposed toward the head becomes <c>defiant</c>
/// (content answers it); a defiant member whose disposition sinks further courts the house's rivals, and one who
/// despises the head may <em>leave</em> — taking their name to a rival house, which gains a claim on yours. Loyal
/// kin never defy. The intensity is the §20 "family autonomy" knob (0 = deferential).
/// </summary>
public sealed class FamilySystem
{
    public const string DefiantFlag = "defiant";
    public const string DefectedFlag = "defected";
    /// <summary>The world flag of a kinsman gone from the player's own house this year, and the mark on the one who went.</summary>
    public const string KinDefectedFlag = "kin_defected", LeftYourHouseChar = "left_your_house";
    public const int DefyBelow = -20;
    public const int DefectBelow = -60;
    /// <summary>What is always told as a scene the year after it happens, one a year, the first of them first: one of the house gone over to
    /// another, a kinsman or the head put out of office, an attempt on the family, a plot of the head's own come out (the price trend,
    /// 2026-12-23: "in A he deserted to our enemy and I found out from a log").</summary>
    internal static readonly string[] Turnings = { KinDefectedFlag, LadderSystem.KinExposedFlag, LadderSystem.ExposedFlag, "knife_turned", "plot_exposed" };

    public void Tick(World w)
    {
        var p = w.Protagonist;
        var house = p != null ? w.House(p.HouseId) : null;
        if (p is not { Alive: true } || house == null || w.FamilyAutonomy <= 0) return;

        foreach (var kin in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != p.Id && c.Age >= DynastySystem.AgeOfMajority).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            if (kin.NatureTraits.Contains("Loyal")) { kin.Flags.Remove(DefiantFlag); continue; }
            var rel = w.Relationship(kin.Id, p.Id);
            bool willful = kin.NatureTraits.Contains("Ambitious") || kin.NatureTraits.Contains("Arrogant") || kin.NatureTraits.Contains("Proud") || kin.Ambition == "seize_the_throne" || kin.Ambition == "outshine_all_rivals";
            int threshold = (int)Math.Round(DefyBelow / w.FamilyAutonomy);

            if (willful && rel.Disposition < threshold)
            {
                if (kin.Flags.Add(DefiantFlag)) w.Log($"{kin.Name} grew defiant of {p.Name}'s rule of the house.");
                // courting the rivals: a defiant kinsman warms toward whoever dislikes the head most
                var rival = w.LivingCharacters().Where(c => c.HouseId != house.Id).OrderBy(c => w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
                if (rival != null) { RegardBook.Move(w, kin.Id, rival.Id, 5, RegardBook.Family); }
                RegardBook.Move(w, kin.Id, p.Id, -2, RegardBook.Family);

                if (rel.Disposition < (int)Math.Round(DefectBelow / w.FamilyAutonomy) && rival != null && !kin.Flags.Contains(DynastySystem.HiddenFlag))
                    Defect(w, kin, rival, house);
            }
            else if (rel.Disposition >= 0) kin.Flags.Remove(DefiantFlag);
        }
        StepUp(w, p, house);
    }

    /// <summary>A post of the house that has stood empty for a year is taken up by whoever of the family is fit for it and
    /// willing: nobody has to be assigned for the house's work to be done. The head can always put someone else in.</summary>
    private static void StepUp(World w, Character p, House house)
    {
        var posted = w.Fleets.Values.Select(f => f.AdmiralId).Concat(w.Holdings.Values.Select(h => h.GovernorId)).Where(id => id.Length > 0).ToHashSet();
        List<Character> Willing() => w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != p.Id && c.Age >= DynastySystem.CareerStartAge && !posted.Contains(c.Id)
            && !c.Flags.Contains(DynastySystem.HiddenFlag) && !c.Flags.Contains(DefiantFlag) && !FleetSystem.Captive(c) && !ChargeSystem.Abroad(w, c) && Deeds.Away(w, c) == null && (w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0) >= DefyBelow).ToList();   // a prisoner of war takes up no post
        bool Waited(string key, bool vacant)
        {
            key = "vacant:" + key;
            if (!vacant) { w.WorldCounters.Remove(key); return false; }
            if (!w.WorldCounters.TryGetValue(key, out int since)) { w.WorldCounters[key] = w.Turn; return false; }
            return w.Turn > since;
        }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.LevyOf.Length == 0).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal))   // a levy, or a company on hire, keeps the officers its own house gave it (C9)
        {
            if (!Waited(f.Id, f.AdmiralId.Length == 0 && !TriumphSystem.Held(w, f))) continue;   // a fleet whose general is home for a triumph is not vacant
            var best = Willing().Where(c => (c.CareerTrack == "military" || c.Skill("tactics") > 0) && !CaesarSystem.Barred(w, c)).OrderByDescending(c => c.Skill("tactics") * 5 + c.Skill("gunnery") * 3 + c.Skill("leadership") * 2 + (c.CareerTrack == "military" ? 5 : 0))
                .ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (best == null) continue;
            f.AdmiralId = best.Id; posted.Add(best.Id); w.WorldCounters.Remove("vacant:" + f.Id); AmbitionSystem.Given(best, f);
            w.Log($"{best.Name} had taken command of {f.Name}, which had no admiral.");
        }
        foreach (var h in w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            bool vacant = h.GovernorId.Length == 0 || w.Char(h.GovernorId)?.Alive != true;
            if (!Waited(h.Id, vacant)) continue;
            var best = Willing().Where(c => c.CareerTrack == "stewardship" || c.Skill("administration") > 0).OrderByDescending(c => c.Skill("administration") * 5 + c.Skill("economics") * 2 + (c.CareerTrack == "stewardship" ? 5 : 0))
                .ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (best == null) continue;
            h.GovernorId = best.Id; posted.Add(best.Id); w.WorldCounters.Remove("vacant:" + h.Id);
            w.Log($"{best.Name} had taken up the governing of {h.Name}, which had no governor.");
        }
    }

    /// <summary>The kinsman leaves for a rival house, carrying your blood (and so a claim on your title) with them. They lay down what
    /// they held of yours that day (posts, commands, a name put down for office, matches the head was making for them), and live in the
    /// new house as one taken in, under their own name, outside its line. The head is told in order, among the family's news (the persona
    /// playtest, round 2, M-07: "Your cousin Castor Serval has left House Serval for House Thalen, your enemy's house. Rowena Thalen has
    /// taken him in.").</summary>
    public static void Defect(World w, Character kin, Character patron, House from)
    {
        var to = w.House(patron.HouseId);
        if (to == null) return;
        var p = w.Protagonist; bool ours = p != null && from.Id == p.HouseId;
        string who = ours ? Presentation.Kinship.Said(w, kin) : kin.Name;   // said before they go: "your cousin"
        from.Members.Remove(kin.Id);
        DisownSystem.LayDown(w, from, kin);
        if (ours) w.Courtships.RemoveAll(c => c.SuitorId == kin.Id || c.TargetId == kin.Id);   // their matches are no longer the head's to make
        to.Members.Add(kin.Id);
        kin.HouseId = to.Id;
        kin.BornHouseId = from.Id;   // taken in under their own name: not of the new house's blood, nor in its line
        LadderSystem.LeftTheHouse(w, kin, from);
        ServiceSystem.HouseChanged(w, kin, $"{kin.Name} left {from.Name} for {to.Name}");
        kin.Flags.Remove(DefiantFlag);
        kin.Flags.Add(DefectedFlag);
        kin.Flags.Add("feud");
        if (from.Title != "landless") to.Claims.Add(from.Title);
        w.WorldCounters["defections"] = w.Counter("defections") + 1;
        kin.Flags.Remove(HouseholdSystem.FoundMentorChar);   // the mentor found this year is another house's news now (round 4, the family player, W13)
        // the head's own house is the one told, in the year it happens, of the one who left (round 4, the family player, W25: "The Kin Who
        // Left" came twelve years late, when any house's defection had set the flag and it stood until the card fired)
        if (ours)
        {
            foreach (var c in w.Characters.Values) c.Flags.Remove(LeftYourHouseChar);
            kin.Flags.Add(LeftYourHouseChar);
            w.WorldFlags.Add(KinDefectedFlag); w.WorldCounters["mark:" + KinDefectedFlag] = w.Turn;   // let go after the next year's events (HouseholdSystem.DeedFlags)
        }
        w.Log($"{kin.Name} abandoned {from.Name} for {to.Name}, and took the old house's blood, and a claim to its rank of {Progression.Title.StyleOf(from.Title, w.Era)}, with {Pronoun.Him(kin)}.");   // each house named once (R3TruthWords)
        if (ours) w.Tell("warn", DefectedSays(w, kin, who, patron, from, to), "dynasty", kin.Id);
    }

    /// <summary>The line the head is told when one of the house leaves it for a rival: who, from which house to which, whose house that is
    /// to you, and who took them in.</summary>
    public static string DefectedSays(World w, Character kin, string who, Character patron, House from, House to)
    {
        var p = w.Protagonist; var head = Economy.HeadOf(w, to);
        int Thinks(Character? c) => c != null && p != null ? w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0 : 0;
        int worst = Math.Min(Thinks(head), Thinks(patron));
        string whose = worst <= -Presentation.Regard.Devoted ? ", your enemy's house" : worst <= -Presentation.Regard.Friend ? ", a house hostile to you" : "";
        string named = who == kin.Name ? kin.Name : $"{who} {kin.Name}";
        var taker = head is { Alive: true } ? head : patron;
        return $"{Presentation.PurseBook.Cap(named)} has left {from.Name} for {to.Name}{whose}. {taker.Name} has taken {Pronoun.Him(kin)} in.";
    }
}
