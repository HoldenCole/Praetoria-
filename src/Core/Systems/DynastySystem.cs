using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The dynasty lifecycle (GDD §14) — the loop that makes the <em>dynasty</em>, not the character, the
/// save-persistent entity. Each turn everyone ages; the old may die; fertile married couples may bear
/// children; and when the protagonist dies the seat passes to an heir (the House — its title,
/// legitimacy, holdings — endures), or the dynasty ends if no heir remains. Deterministic given the
/// RNG, and deliberately frugal with it: a death roll happens only at mortality age and a birth roll
/// only for an eligible couple, so a young, unmarried cast (the Academy) consumes no randomness at all.
/// </summary>
public sealed class DynastySystem
{
    /// <summary>Catalogs for naming and raising children (names, traits, careers). Optional: without them children
    /// are "Scion N" and come of age with only inherited traits.</summary>
    public ContentDatabase? Content { get; init; }

    public const string HiddenFlag = "hidden";          // fostered away: unreachable by events, still an heir
    public const string RegentFlag = "regent";          // the adult ruling in a child head's name
    public const string ParvenuFlag = "parvenu";        // the old blood looks down on this house
    public const string ComeOfAgeFlag = "came_of_age";  // set the turn a child turns 16 (content clears)
    /// <summary>One who comes of age bound for a service that neither parent was in: they chose their own road (a_life_of_their_own,
    /// docs/events/family.md). For the year they come of age; the next, they are of age like anyone.</summary>
    public const string OwnRoadChar = "chose_own_road";
    /// <summary>Marks of a year, for the player's house only (docs/events/family.md): a child is born to the house or to one of it, a
    /// child of the house is six and the schoolroom begins, one of the house is sixteen. Raised as the year turns and cleared the year
    /// after, like every other mark; the persons are found by their age.</summary>
    public const string BornFlag = "born_to_the_house", SchoolingFlag = "schooling_begins", KinOfAgeFlag = "kin_came_of_age";
    /// <summary>A child born to a child of the head (born or adopted), for as long as the birth is news: a sibling of the head bound by
    /// blood in a scenario is not a child of the head, and the parents' ids say which is which where a bond cannot.</summary>
    public const string GrandchildChar = "grandchild_of_the_head";
    private static readonly string[] DeedFlags = { BornFlag, SchoolingFlag, KinOfAgeFlag };
    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }
    public const int ElderAge = 60;                     // from here the body forgets: every fifth year the sharpest skill dulls

    public const int MortalityAge = 50;   // below this, natural death isn't rolled (no RNG drawn)
    public const int MaxAge = 95;          // death is near-certain approaching here
    public const int FertileMin = 16;
    public const int FertileMax = 45;
    public const double BirthChance = 0.30;

    /// <summary>Below this age a head of house rules through a regent (the <see cref="RegencyFlag"/> is up).</summary>
    public const int AgeOfMajority = 16;

    // GDD §18: stress is the price of acting against your nature. It bleeds off slowly each year; at the
    // ceiling the character BREAKS — a `broken` flag events can read, and the stress resets to a level
    // from which another break is possible but not immediate.
    public const int StressRelief = 1;
    public const int StressBreakPoint = 100;
    public const int StressAfterBreak = 50;
    public const string BrokenFlag = "broken";
    public const string RegencyFlag = "regency";

    /// <summary>Advance one year of life: age, stress, deaths (with succession), births, regency.
    /// Call once per turn. RNG is drawn only where a life actually turns (deaths, births).</summary>
    public void Tick(World world, IRng rng)
    {
        foreach (var f in DeedFlags) if (world.WorldFlags.Contains(f) && world.Counter("mark:" + f) < world.Turn - 1) { world.WorldFlags.Remove(f); world.WorldCounters.Remove("mark:" + f); }
        foreach (var c in world.Characters.Values) c.Flags.Remove(NamingSystem.ToName);   // a name nobody changed in the year is theirs
        if (!world.WorldFlags.Contains(BornFlag)) foreach (var c in world.Characters.Values) c.Flags.Remove(GrandchildChar);
        string ours = world.Protagonist?.HouseId ?? "";
        foreach (var c in world.Characters.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (!c.Alive) continue;
            c.Age++;
            // a year older, no better than the age allows: the cap the life panel gives falls with the birthday, not a year after it (docs/PERSONA_PLAYTEST.md, D7)
            if (c.Health > LifeSystem.Cap(c)) c.Health = LifeSystem.Cap(c);
            // the coming of age is this year's news or nobody's: a flag left over from a year no report took it up let "Coming of Age" find
            // a married daughter of twenty-six ten years later (the family player, year XXII)
            if (c.Age > AgeOfMajority) { c.Flags.Remove(OwnRoadChar); c.Flags.Remove(ComeOfAgeFlag); }
            if (c.Age == AgeOfMajority) { ComeOfAge(world, c, rng); if (c.HouseId == ours && c.Id != world.ProtagonistId) Mark(world, KinOfAgeFlag); }
            if (c.Age == EducationSystem.SchoolAge && c.HouseId == ours && c.Id != world.ProtagonistId) Mark(world, SchoolingFlag);
            if (c.Age >= ElderAge && c.Age % 5 == 0) Decline(world, c);
            TickStress(world, c);
        }

        AdvanceRivalCareers(world);
        RollDeaths(world, rng);
        RollBirths(world, rng);
        RaiseCousins(world, rng);
        UpdateRegency(world);
        Society(world);
    }

    /// <summary>A rival house whose last member has died does not vanish with its worlds rotting unheld (GDD §19 the galaxy stays
    /// peopled): a cousin from the provinces takes up the banner — an adult of the house's culture with a modest career, who
    /// governs what the house still holds. The player's house never gets this mercy; its ending is the saga's.</summary>
    private void RaiseCousins(World world, IRng rng)
    {
        var mine = world.Protagonist?.HouseId;
        foreach (var house in world.Houses.Values.OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (house.Id == mine || World.Outsider(house.Id)) continue;
            if (world.Characters.Values.Any(c => c.Alive && c.HouseId == house.Id)) continue;
            if (!world.HoldingsOf(house.Id).Any() && !world.BusinessesOf(house.Id).Any() && !world.Fleets.Values.Any(f => f.OwnerId == house.Id)) continue;   // a name with nothing left ends quietly
            int n = world.Counter("cousins") + 1; world.WorldCounters["cousins"] = n;
            string sex = rng.NextDouble() < 0.5 ? "male" : "female"; string surname = house.Name.Replace("House ", "");
            string given = Content is { Names.IsEmpty: false } ? Content.Names.PickFree(house.Culture, sex, rng, world) : $"Cousin {n}";
            var tracks = Content is { Careers.IsEmpty: false } ? Content.Careers.Defs.Select(t => t.Id).ToList() : new List<string> { "military", "stewardship", "law" };
            var cousin = new Character { Id = $"cousin_{house.Id}_{n}", Name = $"{given} {surname}", HouseId = house.Id, Age = 26 + rng.NextInt(0, 15), Sex = sex, CareerTrack = tracks[rng.NextInt(0, tracks.Count)], CareerRank = 1 };
            cousin.Skills["administration"] = 1 + rng.NextInt(0, 2);
            world.Characters[cousin.Id] = cousin; house.Members.Add(cousin.Id); world.Pools[cousin.Id] = ActionPools.ForNpc();
            foreach (var h in world.HoldingsOf(house.Id)) if (h.GovernorId.Length == 0 || world.Char(h.GovernorId)?.Alive != true) h.GovernorId = cousin.Id;
            world.Log($"{cousin.Name}, a cousin out of the provinces, raised the banner of {house.Name}.");
        }
    }

    public const int CareerStartAge = 20, HeadPromotionYears = 6, PromotionYears = 9, YearsPerRank = 6;

    /// <summary>Rival careers advance (GDD §5 "your career feeds your house's sphere-influence" — theirs too). Every adult outside the
    /// player's seat climbs a rung every <see cref="PromotionYears"/> turns (heads of houses every <see cref="HeadPromotionYears"/>), by a
    /// hash of their id so promotions spread across turns, never faster than a rung per <see cref="YearsPerRank"/> years of adult life and
    /// never past the track's top rung. Before this, three hundred rival adults sat at rank zero for sixty years and the spheres, the
    /// Senate's weights and the offices were the player's alone. RNG-free.</summary>
    private void AdvanceRivalCareers(World world)
    {
        var tracks = Content is { Careers.IsEmpty: false } ? Content.Careers : null;
        foreach (var c in world.Characters.Values.Where(c => c.Alive && c.Id != world.ProtagonistId && c.Age >= CareerStartAge && c.CareerTrack.Length > 0 && !c.Flags.Contains(LifeSystem.RetiredChar)).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            int top = tracks?.ById(c.CareerTrack)?.Ranks.Count - 1 ?? 4; if (c.CareerRank >= top) continue;
            if (c.CareerRank >= (c.Age - AgeOfMajority) / YearsPerRank + (AcademySystem.Laurels(c) >= 2 ? 1 : 0)) continue;   // no admirals at twenty-two; the best of a year are a rung ahead of it
            var house = world.House(c.HouseId); bool head = house != null && Economy.HeadOf(world, house)?.Id == c.Id;
            uint hash = 2166136261; foreach (var ch in c.Id) hash = (hash ^ ch) * 16777619;
            int period = head ? HeadPromotionYears : PromotionYears;
            if ((world.Turn + (int)(hash % (uint)period)) % period != 0) continue;
            c.CareerRank++;
            if (head && c.CareerRank >= 3 && house != null && house.Id != world.Protagonist?.HouseId) world.Log($"{c.Name} of {house.Name} was made {Content?.Careers.RankName(c.CareerTrack, c.CareerRank, world.Era) ?? $"rank {c.CareerRank}"}.");
        }
    }

    /// <summary>At sixteen a child becomes a person (GDD §5/§13 — each heir starts a fresh career): one nature trait
    /// inherited from a parent, an aptitude from the other if they have one, a career track (the parents' track if
    /// they share one, else drawn), baseline skills on that track, an ambition drawn from the catalog, and a return
    /// from fostering. Deterministic from the seed.</summary>
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
    /// <summary>What someone brought up as they were is likely to want when they come of age: the service they were raised toward
    /// gives it, and a poor house's steward wants to mend it. One who was set against their own bent wants something of their own.</summary>
    public static string RaisedToWant(World w, Character c, bool against)
    {
        if (against) return c.NatureTraits.Contains("Proud") || c.NatureTraits.Contains("Ambitious") ? "outshine_all_rivals" : "win_a_great_love";
        return c.CareerTrack switch
        {
            "military" => "earn_a_command",
            "law" => "master_the_senate",
            "stewardship" => w.House(c.HouseId) is { } h && h.Treasury.Credits < AmbitionSystem.PoorAt ? "restore_house_fortunes" : "amass_a_fortune",
            _ => ""
        };
    }

    private void ComeOfAge(World world, Character c, IRng rng)
    {
        HouseholdSystem.WardGrown(world, c);   // one asked for as a ward and grown while the letter waits asks for a place instead (dynast B7)
        // what they were set to as a child, and whether it went against their bent, before the upbringing is closed (docs/AMBITIONS.md)
        string raisedAs = c.Upbringing; bool against = raisedAs.Length > 0 && raisedAs != EducationSystem.BentGroup(c);
        var mother = world.Char(c.MotherId); var father = world.Char(c.FatherId);
        var parents = new[] { father, mother }.Where(p => p != null).Select(p => p!).ToList();
        if (c.NatureTraits.Count == 0)
        {
            var pool = parents.SelectMany(p => p.NatureTraits).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
            if (pool.Count == 0 && Content is { Traits.Nature.Count: > 0 }) pool = Content.Traits.Nature.Select(t => t.Id).ToList();
            if (pool.Count > 0) c.NatureTraits.Add(pool[rng.NextInt(0, pool.Count)]);
        }
        if (c.AptitudeTraits.Count == 0)
        {
            var pool = parents.SelectMany(p => p.AptitudeTraits).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
            if (pool.Count > 0 && rng.NextDouble() < 0.6) c.AptitudeTraits.Add(pool[rng.NextInt(0, pool.Count)]);
        }
        if (string.IsNullOrEmpty(c.CareerTrack) || c.CareerRank == 0 && c.Skills.Count == 0)
        {
            var tracks = Content is { Careers.IsEmpty: false } ? Content.Careers.Defs.Select(t => t.Id).ToList() : new List<string> { "military", "stewardship", "law" };
            var parentTracks = parents.Select(p => p.CareerTrack).Where(t => tracks.Contains(t)).Distinct().ToList();
            c.CareerTrack = parentTracks.Count == 1 ? parentTracks[0] : tracks[rng.NextInt(0, tracks.Count)];
            // what they were brought up to counts for more than what their parents did (docs/EDUCATION.md)
            if (c.Skills.Count > 0 && c.Skills.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).First() is { Value: >= 2 } best
                && EducationSystem.TrackFor(EducationSystem.GroupOf(best.Key)) is var raised && tracks.Contains(raised)) c.CareerTrack = raised;
            c.CareerRank = 0;
            foreach (var skill in TrackSkills(c.CareerTrack)) c.Skills[skill] = Math.Max(c.Skill(skill), 1);
            c.Skills["charisma"] = Math.Max(c.Skill("charisma"), 1);
            c.Upbringing = ""; c.Tutor = 0;
        }
        if (string.IsNullOrEmpty(c.Ambition) && Content is { Traits.Ambitions.Count: > 0 })
        {
            // The dice are still thrown (and the same number of times), but two in three want what they were brought up toward; one
            // set against their bent wants something that is nobody's plan but their own.
            string dice = Content.Traits.Ambitions[rng.NextInt(0, Content.Traits.Ambitions.Count)].Id, raised = RaisedToWant(world, c, against);
            c.Ambition = raised.Length > 0 && Content.Traits.Ambitions.Any(a => a.Id == raised) && Hash(c.Id + ":raised") % 3 != 0 ? raised : dice;
        }
        bool wasHidden = c.Flags.Remove(HiddenFlag);
        c.Flags.Add(ComeOfAgeFlag);
        if (c.CareerTrack.Length > 0 && parents.Any(p => p.CareerTrack.Length > 0) && parents.All(p => p.CareerTrack != c.CareerTrack)) c.Flags.Add(OwnRoadChar);
        world.Log($"{c.Name} came of age{(wasHidden ? ", home from fostering" : "")}: {string.Join("/", c.NatureTraits)}{(c.AptitudeTraits.Count > 0 ? $" ({string.Join("/", c.AptitudeTraits)})" : "")}, bound for {Content?.Careers.ById(c.CareerTrack)?.Name ?? c.CareerTrack}.");
    }

    /// <summary>Age takes the edge off: the highest skill loses a point (never below 1). The old lion is still a lion.</summary>
    private static void Decline(World world, Character c)
    {
        var top = c.Skills.Where(kv => kv.Value > 1).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).FirstOrDefault();
        if (top.Key == null) return;
        c.Skills[top.Key] = top.Value - 1; EducationSystem.FirstHad(world, c, top.Key, top.Value);   // the level lost was had: won back, it is not news
        if (c.Id == world.ProtagonistId) world.Log($"The years took their toll: {c.Name}'s {top.Key} dulled.");   // "his tactics dull", "his administration dulls"
    }

    private static IEnumerable<string> TrackSkills(string track) => track switch
    {
        "military" => new[] { "tactics", "discipline" },
        "stewardship" => new[] { "administration", "economics" },
        "law" => new[] { "law", "oratory" },
        _ => Array.Empty<string>()
    };

    /// <summary>GDD §13 "Resentment of the Risen": heads of houses whose legitimacy outstrips the protagonist's by a
    /// wide margin cool toward them a point a year (to a floor), and the house is marked <c>parvenu</c> while any such
    /// house exists. Earned standing erases it. Also refreshes the regent.</summary>
    public const int ParvenuGap = 30;
    /// <summary>The most the resentment of the risen takes from what one person thinks of the player (the persona playtest, round 1, I-01
    /// and I-07: "Resentment of the risen 10 times −10" swamped a marriage and a bench's loyalty, and a child of one held it).</summary>
    public const int RisenMost = 15;
    private static void Society(World world)
    {
        var p = world.Protagonist;
        var house = p != null ? world.House(p.HouseId) : null;
        if (p is not { Alive: true } || house == null) return;
        bool looked_down_on = false;
        foreach (var other in world.Houses.Values.Where(h => h.Id != house.Id && h.Legitimacy >= house.Legitimacy + ParvenuGap))
        {
            looked_down_on = true;
            // the grown of the house resent the risen, not its children; and the resentment has a floor of its own
            foreach (var head in world.LivingCharacters().Where(c => c.HouseId == other.Id && c.Age >= AgeOfMajority))
            {
                int held = RegardBook.Notes(world, head.Id, p.Id).Where(n => n.Cause == RegardBook.Risen).Sum(n => n.Amount);
                if ((world.GetRelationship(head.Id, p.Id)?.Disposition ?? 0) > -60 && held > -RisenMost) RegardBook.Move(world, head.Id, p.Id, -1, RegardBook.Risen);
            }
        }
        // an old name fallen low is not risen: the old blood may look down on it, but it is not a parvenu (docs/PERSONA_PLAYTEST.md, D4)
        if (looked_down_on && house.Origin != "old") p.Flags.Add(ParvenuFlag); else p.Flags.Remove(ParvenuFlag);
    }

    private static void TickStress(World world, Character c)
    {
        if (c.Stress >= StressBreakPoint)
        {
            c.Flags.Add(BrokenFlag);
            c.Stress = StressAfterBreak;
            world.WorldCounters["breakdowns"] = world.Counter("breakdowns") + 1;
            if (c.HouseId == world.Protagonist?.HouseId) world.WorldCounters[Presentation.Epilogue.BrokenKey] = world.Counter(Presentation.Epilogue.BrokenKey) + 1;   // the house's own (round 2, B-22)
            world.Log($"{c.Name} broke under the strain.");
        }
        else
        {
            c.Stress = Math.Max(0, c.Stress - StressRelief);
        }
    }

    /// <summary>A head of house below the age of majority rules through a regent (GDD §14 — a thin
    /// model for now: a world flag content can gate on; the regent is not yet a bound character).</summary>
    private static void UpdateRegency(World world)
    {
        var p = world.Protagonist;
        foreach (var c in world.Characters.Values) c.Flags.Remove(RegentFlag);
        if (p is { Alive: true } && p.Age < AgeOfMajority)
        {
            world.WorldFlags.Add(RegencyFlag);
            var regent = world.LivingCharacters().Where(c => c.HouseId == p.HouseId && c.Id != p.Id && c.Age >= AgeOfMajority)
                              .OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (regent != null) regent.Flags.Add(RegentFlag);
        }
        else world.WorldFlags.Remove(RegencyFlag);
    }

    private void RollDeaths(World world, IRng rng)
    {
        // Snapshot ids so a succession-driven mutation can't disturb iteration.
        foreach (var id in world.Characters.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            var c = world.Char(id);
            if (c is not { Alive: true }) continue;
            // health bears on it (docs/LIFE.md): the hale outlive their years, the frail do not, and the young die only of what ails them
            double chance = c.Age >= MortalityAge ? DeathProbability(c.Age) * LifeSystem.DeathFactor(c) : LifeSystem.EarlyDeath(c);
            if (chance <= 0) continue;   // young and well ⇒ no roll, no RNG
            if (rng.NextDouble() < chance && !TutorialSystem.Spared(world, c) && !CampaignSystem.Spared(world, c) && !OpeningSpared(world, c) && !StartPlot.Spared(world, c))   // (the tutorial's head is spared, and a start's first head in its first years: docs/TUTORIAL.md; the dice are thrown all the same)
                Die(world, id, NaturalCause(c, world.Turn));
        }
    }

    /// <summary>From this age a natural death is "of old age"; before it, an illness is named (the persona playtest, round 2, M-06: "aunt Vera
    /// died 'at 54, of old age'. That is young for old age").</summary>
    public const int OldAgeFrom = 70;
    private static readonly string[] Illnesses = { "of a wasting illness", "of a fever", "of a failing heart", "of a sickness of the lungs", "of a stroke" };
    /// <summary>How a natural death is said: "of old age" from <see cref="OldAgeFrom"/>; an illness named, the same for the same person in the
    /// same year (a hash, no draw), from <see cref="MortalityAge"/>; and "of what ailed her" for the young, whose deaths are of what ails them.</summary>
    public static string NaturalCause(Character c, int turn)
    {
        if (c.Age >= OldAgeFrom) return "of old age";
        if (c.Age >= MortalityAge) return Illnesses[Hash(c.Id + ":ill:" + turn) % (uint)Illnesses.Length];
        return c.Sex == "female" ? "of what ailed her" : c.Sex == "male" ? "of what ailed him" : "of what ailed them";
    }

    /// <summary>The years a start's own head is spared a death of age: the start is about them, and a story that loses its first head in its
    /// first year is not told (the Old Lion playthrough of 2026-12-17: Duke Aurel, sixty-eight, died as year I turned, before his brother,
    /// his heir's petition or the court of rivals had come to anything). Death by a deed, a battle or an assassin is not spared.</summary>
    public const int OpeningYears = 3;
    /// <summary>Whether <paramref name="c"/> is the start's own head, still the head, within <see cref="OpeningYears"/> of a game begun (a world
    /// at year nought is no game yet).</summary>
    public static bool OpeningSpared(World w, Character c) => c.Id == w.ProtagonistId && w.Turn is >= 1 and <= OpeningYears && w.Successions.Count == 0 && !w.InAcademy;

    /// <summary>Per-turn natural-death chance, 0 at <see cref="MortalityAge"/> rising to 1 by
    /// <see cref="MaxAge"/> (quadratic, so middle age is survivable and extreme age is not).</summary>
    public static double DeathProbability(int age)
    {
        if (age < MortalityAge) return 0;
        double t = Math.Min(1.0, (age - MortalityAge) / (double)(MaxAge - MortalityAge));
        return t * t;
    }

    private void RollBirths(World world, IRng rng)
    {
        foreach (var mother in world.Characters.Values
                     .Where(c => c.Alive && c.Sex == "female" && c.Age >= FertileMin && c.Age <= FertileMax)
                     .OrderBy(c => c.Id, StringComparer.Ordinal)
                     .ToList())
        {
            var father = Spouse(world, mother);
            if (father == null || father.Sex != "male") continue;   // births need a mother and a father
            if (world.MarriageOf(mother.Id) is { } wed && wed.Since >= world.Turn) continue;   // not in the year of the wedding (dynast W6)
            if (world.Characters.Values.Any(k => k.MotherId == mother.Id && k.Age < 2)) continue;   // a year between children
            if (rng.NextDouble() < BirthChance * CourtshipSystem.Fertility(world, mother, father) * (1 + CourtSystem.NursePerSkill * CourtSystem.Skill(world, mother.HouseId, CourtSystem.Nurse)))   // a warm marriage bears more, a cold one fewer, an estranged one none
                Bear(world, mother, father, rng);
        }
    }

    /// <summary>The living spouse a character is married to (a Marriage bond on <em>either</em> edge — a
    /// marriage authored from one side still counts), or null. Deterministic: edges are scanned in
    /// insertion order and the first living spouse wins.</summary>
    /// <summary>Blood too close to wed (GDD §14): parent and child, siblings and half-siblings, grandparent and grandchild,
    /// aunt or uncle and niece or nephew, first cousins — anyone who shares an ancestor within two generations. Kin of the start whose
    /// record holds no parent count as children of one family when the start binds them by blood (<see cref="World.StartBlood"/>), so
    /// an aunt and her nephew of the start cannot wed though neither has a recorded mother or father (dynast W18).</summary>
    public static bool AreKin(World world, Character a, Character b)
    {
        if (a.Id == b.Id) return true;
        var ka = Ancestry(world, a); var kb = Ancestry(world, b);
        return ka.Overlaps(kb);
    }

    private static HashSet<string> Ancestry(World world, Character c)
    {
        var set = new HashSet<string>();
        void Add(Character p, int depth)
        {
            set.Add(p.Id);
            if (depth >= 2) return;
            bool recorded = false;
            foreach (var pid in new[] { p.MotherId, p.FatherId })
            {
                if (pid.Length == 0) continue;
                recorded = true; set.Add(pid);
                if (world.Char(pid) is { } parent) Add(parent, depth + 1);
            }
            // no parent on record: the start's own family stands in for the parents they share
            if (!recorded && world.StartBlood.TryGetValue(p.Id, out var family)) set.Add("blood:" + family);
        }
        Add(c, 0);
        return set;
    }

    /// <summary>Gather the start's kin who have no recorded parent into families by the start's blood bonds (<see cref="World.StartBlood"/>):
    /// two bound by blood, neither with a mother or father on record, are of one family, and so is anyone bound to either. Called once,
    /// when the world is built, before play adds bonds of its own.</summary>
    public static void GatherStartBlood(World world)
    {
        static bool Unrecorded(Character c) => c.MotherId.Length == 0 && c.FatherId.Length == 0;
        var root = new Dictionary<string, string>();
        string Find(string id) { while (root.TryGetValue(id, out var up) && up != id) id = up; return id; }
        foreach (var r in world.Relationships)
        {
            if (r.Bond != BondType.Blood || world.Char(r.FromId) is not { } a || world.Char(r.ToId) is not { } b || !Unrecorded(a) || !Unrecorded(b)) continue;
            root.TryAdd(a.Id, a.Id); root.TryAdd(b.Id, b.Id);
            string ra = Find(a.Id), rb = Find(b.Id);
            if (ra != rb) root[string.CompareOrdinal(ra, rb) < 0 ? rb : ra] = string.CompareOrdinal(ra, rb) < 0 ? ra : rb;
        }
        foreach (var id in root.Keys.OrderBy(k => k, StringComparer.Ordinal)) world.StartBlood[id] = Find(id);
    }

    public static Character? Spouse(World world, Character c)
    {
        foreach (var r in world.Relationships)
        {
            if (r.Bond != BondType.Marriage) continue;
            string? otherId = r.FromId == c.Id ? r.ToId : r.ToId == c.Id ? r.FromId : null;
            if (otherId == null) continue;
            var other = world.Char(otherId);
            if (other is { Alive: true }) return other;
        }
        return null;
    }

    private void Bear(World world, Character mother, Character father, IRng rng)
    {
        int n = world.Counter("births") + 1;
        world.WorldCounters["births"] = n;

        // Whose name does the child carry (GDD §14 "bodies carrying your name")? The head of a house keeps the
        // seat's children; otherwise the greater house does; otherwise the father's. So a woman who rules, or who
        // married down, raises heirs to her own name — matrilineal where it matters, patrilineal by default.
        var houseFather = world.House(father.HouseId); var houseMother = world.House(mother.HouseId);
        bool motherKeeps = mother.Id == world.ProtagonistId
            || (father.Id != world.ProtagonistId && houseMother != null && houseFather != null && Content != null && Content.Titles.RankOf(houseMother.Title) > Content.Titles.RankOf(houseFather.Title));
        if (CourtshipSystem.ContractNameHouse(world, mother, father) is { } agreed) motherKeeps = agreed == mother.HouseId;   // what the marriage contract said
        var lineParent = motherKeeps ? mother : father;
        var house = world.House(lineParent.HouseId);
        if (lineParent.HouseId == world.Protagonist?.HouseId) world.WorldCounters["dynasty_births"] = world.Counter("dynasty_births") + 1;   // the saga's own count
        if (world.Protagonist is { } mine && (lineParent.HouseId == mine.HouseId || mother.HouseId == mine.HouseId || father.HouseId == mine.HouseId)) Mark(world, BornFlag);   // a grandchild born under another name is news too
        string sex = rng.NextDouble() < 0.5 ? "male" : "female";
        // someone taken into a house keeps their own name, and so do their children
        string surname = HouseholdSystem.IsFound(lineParent) && lineParent.Name.Contains(' ') ? lineParent.Name[(lineParent.Name.LastIndexOf(' ') + 1)..] : (house?.Name ?? lineParent.HouseId).Replace("House ", "");
        string given = $"Scion {n}";
        if (Content is { Names.IsEmpty: false })
        {
            // no two living kin share a given name — a house with two Dariuses reads like a bug, not a family
            var taken = world.Characters.Values.Where(k => k.Alive && k.HouseId == lineParent.HouseId).Select(k => k.Name.Split(' ')[0]).ToHashSet();
            taken.Add(surname);   // nor is anybody given their own surname: "Orrin Orrin" reads like a bug too
            for (int attempt = 0; attempt < 8; attempt++)
            {
                given = Content.Names.Pick(house?.Culture ?? "reach", sex, rng);
                if (!taken.Contains(given)) break;
            }
            // and nobody living anywhere in the Reach, where a name is free (the persona playtest, B-23); no more dice are drawn for it
            taken.UnionWith(Praetoria.Core.Creation.NameCatalog.InUse(world)); given = Content.Names.Free(house?.Culture ?? "reach", sex, given, taken);
        }
        var child = new Character
        {
            Id = $"scion_{n}",
            Name = $"{given} {surname}",
            HouseId = lineParent.HouseId,
            Age = 0,
            Sex = sex,
            MotherId = mother.Id,
            FatherId = father.Id,
            BornHouseId = HouseholdSystem.IsFound(lineParent) ? lineParent.BornHouseId : ""   // born into the household, not into the blood
        };
        world.Characters[child.Id] = child; CourtSystem.Born(world, child);
        if (child.HouseId == world.Protagonist?.HouseId && (mother.Id == world.ProtagonistId || father.Id == world.ProtagonistId)) child.Flags.Add(NamingSystem.ToName);   // the head is asked for a name (docs/LIFE.md)
        if (world.Protagonist is { } grand && new[] { mother, father }.Any(x => x.Id != grand.Id && (x.MotherId == grand.Id || x.FatherId == grand.Id || x.AdoptedById == grand.Id)))
        {
            // a head with a grandchild already is not told of "Your First Grandchild" at the fourth (the tutorial's proof, finding 3)
            bool Mine(string id) => world.Char(id) is { } p && (p.MotherId == grand.Id || p.FatherId == grand.Id || p.AdoptedById == grand.Id);
            if (world.Characters.Values.Any(c => c.Id != child.Id && (Mine(c.MotherId) || Mine(c.FatherId)))) grand.Flags.Add("had_a_grandchild");
            child.Flags.Add(GrandchildChar);
        }
        house?.Members.Add(child.Id);

        foreach (var parent in new[] { mother.Id, father.Id })
        {
            world.Relationship(parent, child.Id).Bond = BondType.Blood;
            world.Relationship(parent, child.Id).BondStrength = 100;
            world.Relationship(child.Id, parent).Bond = BondType.Blood;
            world.Relationship(child.Id, parent).BondStrength = 100;
        }
        world.Log($"A child, {child.Name}, was born to {father.Name} and {mother.Name}.");
        if (world.Protagonist is { } head && child.HouseId == head.HouseId)
        {
            int place = Line(world, head).FindIndex(x => x.Id == child.Id) + 1;
            world.Tell("good", $"A child is born to your house: {child.Name}, {(child.Sex == "female" ? "daughter" : "son")} of {father.Name} and {mother.Name}" + (place == 1 ? ", and now your heir" : place > 1 ? $", {Nth(place)} in the line" : ""), "dynasty", child.Id);
        }
        LifeSystem.Note(world, mother, "child", $"{given} was born."); LifeSystem.Note(world, father, "child", $"{given} was born.");
    }

    private static string Nth(int n) => n % 100 is 11 or 12 or 13 ? n + "th" : (n % 10) switch { 1 => n + "st", 2 => n + "nd", 3 => n + "rd", _ => n + "th" };

    /// <summary>Kill a character (natural death, assassination, Bloody Event). If it was the
    /// protagonist, pass the seat to an heir — or end the dynasty. No RNG (succession is deterministic).</summary>
    /// <param name="how">How they died, in a few words, where the caller knows ("in battle at Cinder Gate", "by a knife").</param>
    /// <summary>Someone already past the first rank and past this age when first seen has held the rank for years.</summary>
    public const int SettledAge = 26, SettledYears = 10;
    /// <summary>Notes, as each year opens, the year in which each of the living came to the rank they hold.</summary>
    public static void MarkRanks(World w)
    {
        foreach (var c in w.LivingCharacters())
        {
            if (c.RankSeen == c.CareerRank) continue;
            bool settled = c.RankSeen < 0 && c.CareerRank >= 2 && c.Age >= SettledAge;
            // nobody is older in a rank than their years allow (the price trend, 2026-12-23: a Judge of 28 "for 12 years"): the rungs up to it share the years since they came of age
            c.RankTurn = settled ? w.Turn - Math.Clamp((c.Age - AgeOfMajority) / c.CareerRank, 1, SettledYears) : w.Turn; c.RankSeen = c.CareerRank;
        }
    }
    /// <summary>The years someone has held their present rank. The first rung has a name of its own and a child is entered on it at birth, so
    /// it counts from the year they came of age (the family player: an Aspirant "in the Courts for 18 years" at eighteen).</summary>
    public static int YearsInRank(World w, Character c) => c.RankSeen != c.CareerRank ? 0
        : c.CareerRank == 0 ? Math.Max(0, Math.Min(w.Turn - c.RankTurn, c.Age - AgeOfMajority)) : w.Turn - c.RankTurn;

    public static void Die(World world, string id, string how = "")
    {
        var c = world.Char(id);
        if (c is not { Alive: true }) return;
        bool heir = world.Protagonist is { } head0 && head0.Id != c.Id && c.HouseId == head0.HouseId && FindHeir(world, head0)?.Id == c.Id;   // read while they still stand in the line
        c.Alive = false; world.DiedIn[c.Id] = world.Turn;   // the age stops here: the year keeps when they were born, for the line (BornIn)
        CourtshipSystem.Bereave(world, c);   // the marriage ends with the death, not at the year's turn (docs/QOL_PLAYTEST.md, B4), and the suits with it
        HouseholdSystem.Died(world, c);   // and what they asked at a house's door (docs/PERSONA_PLAYTEST.md, D1)
        world.Log($"{c.Name} died at {c.Age}.");
        DeathRecord? rec = null;
        if (world.Protagonist is { } mine && c.HouseId == mine.HouseId)
        {
            /* the death as a report: what it left empty, each with the place it is filled, and what they had and whose it is now; the head's
               own too, whose purse and goods go by the will once the seat has passed (below) */
            bool wasHead = c.Id == mine.Id;
            rec = new DeathRecord { Turn = world.YearOfRecord, PersonId = c.Id, Name = c.Name, Age = c.Age, How = how, Heir = heir, Head = wasHead };   // an unknown cause stays unsaid (a death by an event's hand is not "of old age")
            // only the house's own posts are left empty for you to fill: a world or a fleet of another house that they served names its own (the persona playtest, round 2, M-09)
            foreach (var h in world.Holdings.Values.Where(h => h.GovernorId == c.Id && h.OwnerId == mine.HouseId).OrderBy(h => h.Id, StringComparer.Ordinal)) rec.Posts.Add(new DeathPost { What = "the governing of " + h.Name, Target = "galaxy:" + h.SystemId, Kind = Vacancies.Governor, Id = h.Id });
            foreach (var f in world.Fleets.Values.Where(f => f.AdmiralId == c.Id && f.OwnerId == mine.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal)) rec.Posts.Add(new DeathPost { What = "the command of " + f.Name, Target = "military:deck", Kind = Vacancies.Admiral, Id = f.Id });
            foreach (var f in world.Fleets.Values.Where(f => f.CaptainId == c.Id && f.OwnerId == mine.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal)) rec.Posts.Add(new DeathPost { What = "the captaincy of " + f.Name, Target = "military:deck", Kind = Vacancies.Captain, Id = f.Id });
            if (world.House(mine.HouseId) is { } hh) foreach (var d in hh.Duties.Where(d => d.HolderId == c.Id)) rec.Posts.Add(new DeathPost { What = "the " + HouseholdSystem.RoleName(d.Role).ToLowerInvariant() + "'s seat on the council", Target = "house:council", Kind = Vacancies.Council, Id = d.Role });
            if (world.House(mine.HouseId) is { } hc) foreach (var r in hc.Court.Where(r => r.KinId == c.Id)) rec.Posts.Add(new DeathPost { What = "the place of " + CourtSystem.Name(r.Role).ToLowerInvariant() + " at court", Target = "house:court", Kind = Vacancies.Court, Id = r.Role });
            // said to the head who reads it, of a named person by their sex (docs/VISUAL_SYSTEM.md 1, rule 9): "her purse comes to you"
            string he = c.Sex == "female" ? "she" : c.Sex == "male" ? "he" : "they", him = c.Sex == "female" ? "her" : c.Sex == "male" ? "him" : "them", his = c.Sex == "female" ? "her" : c.Sex == "male" ? "his" : "their";
            string He = char.ToUpperInvariant(he[0]) + he[1..], His = char.ToUpperInvariant(his[0]) + his[1..];
            foreach (var m in world.Magistrates.Where(m => m.CharacterId == c.Id)) rec.Posts.Add(new DeathPost { What = $"an office of the Reach {he} held", Target = "senate:ladder" });
            if (!wasHead)
            {
                if (c.Purse > 0) rec.Passed.Add($"{His} purse of {Money.Credits(c.Purse)} comes to you."); else if (c.Purse < 0) rec.Passed.Add($"{He} owed {Money.Credits(-c.Purse)}, and the house's treasury pays it.");
                var things = WealthSystem.HeldBy(world, c.Id).Select(i => i.Name).ToList(); if (things.Count > 0) rec.Passed.Add($"{char.ToUpperInvariant(string.Join(", ", things)[0])}{string.Join(", ", things)[1..]} {(things.Count == 1 ? "comes" : "come")} to you.");
                var own = world.Businesses.Values.Where(b => b.HeldById == c.Id).Select(b => b.Name).ToList(); if (own.Count > 0) rec.Passed.Add($"What was {his} own is the house's again: {string.Join(", ", own)}.");
                if (c.LentHead > 0) rec.Passed.Add($"You owed {him} {Money.Credits(c.LentHead)}, which is paid out of your purse as far as it goes and then forgotten.");
            }
            world.Deaths.Add(rec); while (world.Deaths.Count > 20) world.Deaths.RemoveAt(0);
            // the head's death is told by the seat's passing (YearInBrief, YearMoments), not as one of the house's
            if (!wasHead) world.Tell("warn", $"{c.Name} of your house has died at {c.Age}{(rec.How.Length > 0 ? ", " + rec.How : "")}" + (rec.Posts.Count > 0 ? ". Left empty: " + string.Join(", ", rec.Posts.Select(x => x.What)) : ""), "dynasty", c.Id);
        }
        LifeSystem.Died(world, c);   // buried and spoken over, while the house still knows whose it is (docs/LIFE.md)
        Vacancies.Died(world, c);   // the posts of the dead are empty from today: a dead man governs nothing (docs/HOUSEHOLD.md, "Posts a death empties")

        if (id == world.ProtagonistId)
        {
            Succeed(world, c);
            // how the head died, kept with the seat's passing for the chronicle's book and the page of the life (docs/WRITING.md)
            if (how.Length > 0 && world.Successions.LastOrDefault() is { } passed && passed.DeceasedId == c.Id) passed.How = how;
            // and whose the seat is now, said to the one who reads it: the heir of the blood had the purse and goods by the will
            if (rec != null && world.Protagonist is { } now && now.Id != c.Id)
            {
                string his = c.Sex == "female" ? "her" : c.Sex == "male" ? "his" : "their", he = c.Sex == "female" ? "she" : c.Sex == "male" ? "he" : "they";
                rec.Passed.Add(now.HouseId == c.HouseId ? $"The seat came to you, and {his} purse and what {he} held went as {his} will said." : $"The blood ended with {(c.Sex == "female" ? "her" : c.Sex == "male" ? "him" : "them")}, and you took up the banner.");
            }
        }
        else WealthSystem.Lapse(world, c);   // what they had is the head's from the day they die, not a year later (the old soldier's E-01)
        ServiceSystem.Died(world, c);   // a command by service ends that day, and is told to the house that has the seat now (docs/MILITARY.md)
    }

    private static void Succeed(World world, Character deceased)
    {
        var heir = FindHeir(world, deceased);
        if (heir != null)
        {
            HandOver(world, heir);
            WealthSystem.Inherit(world, deceased, heir);   // the house went by the law; the purse and heirlooms go by the will (docs/WEALTH.md)
            return;
        }

        var house = world.House(deceased.HouseId);
        string houseName = house?.Name ?? deceased.HouseId;

        // GDD §14 continue mode: the bloodline is extinct, but a sworn house takes up the banner.
        var adoptee = world.Mode == World.ModeContinue ? FindSwornSuccessor(world, deceased) : null;
        if (adoptee != null)
        {
            world.WorldFlags.Add(DynastyAdoptedFlag);
            world.WorldCounters["adoptions"] = world.Counter("adoptions") + 1;
            world.Log($"The blood of {houseName} was ended. {adoptee.Name} of {world.House(adoptee.HouseId)?.Name ?? adoptee.HouseId}, sworn to the house, took up its banner.");
            HandOver(world, adoptee);
            return;
        }

        world.WorldFlags.Add(World.DynastyDeadFlag);
        world.Log($"{houseName} ended: no heir remained.");
    }

    /// <summary>Raised when continue mode handed the game to a sworn house (GDD §14 "adopt a surviving sworn cadet/vassal house").</summary>
    public const string DynastyAdoptedFlag = "dynasty_adopted";

    /// <summary>The sworn character who inherits the game in continue mode: a living non-house-member
    /// bound to the deceased by a sworn bond on either edge, strongest bond first. Null if none.</summary>
    public static Character? FindSwornSuccessor(World world, Character deceased)
    {
        Character? best = null; int bestStrength = -1;
        foreach (var r in world.Relationships)
        {
            if (r.Bond != BondType.Sworn) continue;
            string? otherId = r.FromId == deceased.Id ? r.ToId : r.ToId == deceased.Id ? r.FromId : null;
            if (otherId == null) continue;
            var other = world.Char(otherId);
            if (other is not { Alive: true } || other.HouseId == deceased.HouseId) continue;
            if (r.BondStrength > bestStrength ||
                (r.BondStrength == bestStrength && string.CompareOrdinal(other.Id, best!.Id) < 0))
            { best = other; bestStrength = r.BondStrength; }
        }
        return best;
    }

    /// <summary>Make <paramref name="heir"/> the protagonist: by death (succession) or by choice (the
    /// <c>succeed</c> effect — abdication). The House endures; the new head gets a player-scale economy (§9).</summary>
    /// <summary>What a grown brother or sister of the new head, a child of the old, thinks the less of the new head for the seat.</summary>
    public const int PassedOverRegard = 20;
    public static void HandOver(World world, Character heir)
    {
        var previous = world.Protagonist;
        // contested succession (GDD §14): adult blood siblings passed over resent the new head
        if (previous != null)
        {
            var passed = world.LivingCharacters().Where(c => c.Id != heir.Id && c.HouseId == heir.HouseId && c.Age >= AgeOfMajority && IsChildOf(c, previous)).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
            foreach (var sibling in passed)
            {
                sibling.Flags.Add("passed_over");
                RegardBook.Move(world, sibling.Id, heir.Id, -PassedOverRegard, RegardBook.PassedOver);
            }
            // said, with why, where the new head reads the family's news (dynast D14: the siblings soured, −20 and more, with no word why)
            if (passed.Count > 0 && previous.HouseId == heir.HouseId)
            {
                var firsts = passed.Select(c => c.Name.Split(' ')[0]).ToList();
                string names = firsts.Count == 1 ? firsts[0] : string.Join(", ", firsts.Take(firsts.Count - 1)) + " and " + firsts[^1];
                world.Log($"{names}, passed over for the seat, thought the worse of {heir.Name} for it.");
                world.Tell("warn", $"{names} {(passed.Count == 1 ? "was" : "were")} passed over for the seat, and {(passed.Count == 1 ? "thinks" : "think")} {Counted.Signed(-PassedOverRegard)} of you for it", "dynasty", heir.Id);
            }
        }
        world.ProtagonistId = heir.Id;
        CourtshipSystem.HeadChanged(world, heir);   // the old head's widowing is not the heir's (docs/QOL_PLAYTEST.md, B5)
        world.Pools[heir.Id] = ActionPools.ForPlayer();
        LifeSystem.Note(world, heir, "head", $"Became head of {world.House(heir.HouseId)?.Name}.");
        world.WorldCounters["generation"] = world.Counter("generation") + 1;
        world.Successions.Add(new SuccessionRecord
        {
            Turn = world.YearOfRecord, Generation = world.Counter("generation"),
            DeceasedId = previous?.Id ?? "", DeceasedName = previous?.Name ?? "", DeceasedAge = previous?.Age ?? 0,
            Cause = previous == null ? "death" : previous.Alive ? "abdication" : previous.HouseId != heir.HouseId ? "adoption" : "death",
            HeirId = heir.Id, HeirName = heir.Name, HeirAge = heir.Age,
            LostCareer = previous != null && previous.CareerRank > 0 ? $"{previous.CareerTrack} rank {previous.CareerRank}" : ""
        });
        var house = world.House(heir.HouseId);
        world.Log(previous is { Alive: true }
            ? $"{previous.Name} yielded the seat; {heir.Name} succeeded as head of {(house?.Name ?? heir.HouseId)}."
            : $"{heir.Name} succeeded as head of {(house?.Name ?? heir.HouseId)}.");
        InheritedRegard.Pass(world, previous, heir);   // the old head's friends and enemies come with the house (docs/LIFE.md)
        DisownSystem.SeatPassed(world, previous, heir);   // a child struck out with no cause may sue that the will was undutiful (docs/HOUSEHOLD.md)
        ServiceSystem.SeatPassed(world, previous);   // what was asked of the old head by name is not put to the heir (docs/MILITARY.md)
        Deeds.NewHead(world, heir);   // a habit half caught, a meeting agreed to, a post at the edge of the dark: the old head's, or no head's (docs/STIRRINGS.md)
        Vacancies.HandedOver(world, heir);   // a head holds no seat of the council and no place at court: the heir's lapse, for whoever is named
    }

    /// <summary>Does this person stand in the line to the head: of the house, and not struck from it unless nobody else is left to follow?
    /// (A report about an heir names only such a one, and the seat is handed in life only to such a one.)</summary>
    public static bool StandsInLine(World world, Character head, Character who) =>
        who.Alive && who.Id != head.Id && who.HouseId == head.HouseId && (!DisownSystem.IsStruck(who) || FindHeir(world, head)?.Id == who.Id);

    /// <summary>The successor the law alone gives, whoever the head has named.</summary>
    public static Character? LawfulHeir(World world, Character head) => Line(world, head, named: false).FirstOrDefault();
    /// <summary>The turn the head took the seat, where it was before the story began (0 or less): the scenario's "headSince". Null for one
    /// who took it in the story, or whose start does not say.</summary>
    public static int? SeatedBefore(Character? head) => head?.Life?.Deeds.FirstOrDefault(d => d.Kind == "head" && d.Turn < 1)?.Turn;
    /// <summary>The years the head has held the seat, counting those before the story, or null where those are not known.</summary>
    public static int? YearsSeated(World world, Character? head) => SeatedBefore(head) is { } since ? world.Turn - since - 1 : null;   // the start is written before the first year opens: forty-six years, in year 1
    /// <summary>Whether the house's line is older than the saga: its first head here took the seat before it began, so no head of it is
    /// "the first of your line" (the tutorial's proof, finding 5).</summary>
    public static bool OldLine(World world) => SeatedBefore(world.Successions.Count > 0 ? world.Char(world.Successions[0].DeceasedId) : world.Protagonist) != null;
    /// <summary>The successor to a head (GDD §14): the first of <see cref="Line"/>.</summary>
    public static Character? FindHeir(World world, Character deceased) => Line(world, deceased).FirstOrDefault();

    /// <summary>The line of succession to a head, in order (docs/PLAYTHROUGH.md 5: every screen that names an heir reads this, so
    /// that they agree). Someone the head named stands first, whatever the law says. Then the blood of the house in the order its
    /// law gives: under primogeniture the head's eldest child and that child's own line, then the next child and theirs, then
    /// the head's brothers and sisters and theirs, and so out (veteran W1: a brother of 64 stood before the heir's own daughter).
    /// Last, and only when no one of the blood is left, those who are of the house but not of its blood: someone who married in
    /// (a wife of the start too, <see cref="MarriedInChar"/>), someone taken in, and a head who has already laid the house down.</summary>
    /// <param name="lawAs">Reckon the line as it would stand under another law, to say who the heir would be before the law is changed.</param>
    /// <param name="named">Off: the line as the law alone has it, whoever the head has named.</param>
    public static List<Character> Line(World world, Character deceased, string? lawAs = null, bool named = true)
    {
        var house = world.House(deceased.HouseId); string law = lawAs ?? house?.SuccessionLaw ?? "primogeniture";
        var all = world.Characters.Values.Where(c => c.Alive && c.Id != deceased.Id && c.HouseId == deceased.HouseId).ToList();
        IEnumerable<Character> Order(IEnumerable<Character> members) => ByLaw(world, members, law, deceased);
        bool Outside(Character c) => OutsideTheBlood(c, deceased);
        // one struck from the line (docs/HOUSEHOLD.md, "Struck from the line") stands after everyone else, and has the house only when nobody else is left
        var line = Order(all.Where(c => !Outside(c) && !DisownSystem.IsStruck(c))).Concat(Order(all.Where(c => Outside(c) && !DisownSystem.IsStruck(c)))).Concat(Order(all.Where(DisownSystem.IsStruck))).ToList();
        if (named && house is { NamedHeirId.Length: > 0 } && world.Char(house.NamedHeirId) is { Alive: true } chosen && chosen.HouseId == deceased.HouseId && chosen.Id != deceased.Id && !DisownSystem.IsStruck(chosen)) { line.Remove(chosen); line.Insert(0, chosen); }
        return line;
    }
    /// <summary>Of the house but not of its blood, for the line: someone who married in, someone taken in, and a head who has laid the house
    /// down. One who was adopted is of the blood.</summary>
    private static bool OutsideTheBlood(Character c, Character deceased) =>
        HouseholdSystem.IsFound(c) || (c.BornHouseId.Length > 0 && c.BornHouseId != deceased.HouseId && c.AdoptedById.Length == 0) || c.Flags.Contains(LifeSystem.RetiredChar)
        || c.Flags.Contains(MarriedInChar) || c.Flags.Contains(SwornInChar);
    /// <summary>Of the blood of the head's house, for the line and the screens that count the blood: not married in, taken in, sworn to
    /// the house or laid down from its head.</summary>
    public static bool OfTheBlood(Character c, Character head) => c.HouseId == head.HouseId && !OutsideTheBlood(c, head);
    /// <summary>One of the start who lives in a house as its sworn man or woman, not of its blood: bound to someone of the house by an
    /// oath, and to nobody of it by blood or by a parent on record (dynast W3: Oren, "a steward's son, sworn to the house", stood
    /// before the head's own brothers and sisters). Set when the world is built.</summary>
    public const string SwornInChar = "sworn_in";
    /// <summary>A wife or husband of the start who lives in the house they married into, though the record says no other house was theirs
    /// (veteran W1: the Old Lion's wife and his son's wife stood in the line as if of the blood). Set when the world is built.</summary>
    public const string MarriedInChar = "married_in";

    /// <summary>Mark the start's husbands and wives who married into the house they live in (<see cref="MarriedInChar"/>): of a couple of one
    /// house, the one with no tie to its blood where the other has one. A tie is being the start's own person, a parent of the house on
    /// record, the start's words for whose child they are, or a bond of blood to someone of the house who is not their own child. And those
    /// sworn to the house they live in (<see cref="SwornInChar"/>).</summary>
    public static void MarkMarriedIn(World world)
    {
        bool Tied(Character c) =>
            c.Id == world.ProtagonistId || world.Parentage.ContainsKey(c.Id)
            || new[] { c.MotherId, c.FatherId }.Any(id => world.Char(id)?.HouseId == c.HouseId)
            || world.Relationships.Any(r => r.FromId == c.Id && r.Bond == BondType.Blood && world.Char(r.ToId) is { } k && k.HouseId == c.HouseId && !IsChildOf(k, c));
        foreach (var r in world.Relationships.Where(r => r.Bond == BondType.Marriage).ToList())
            if (world.Char(r.FromId) is { } a && world.Char(r.ToId) is { } b && a.HouseId == b.HouseId && a.BornHouseId.Length == 0 && b.BornHouseId.Length == 0 && !Tied(a) && Tied(b))
                a.Flags.Add(MarriedInChar);
        // sworn to the house, and not of its blood
        foreach (var c in world.Characters.Values.Where(c => c.Id != world.ProtagonistId && c.HouseId.Length > 0 && c.BornHouseId.Length == 0).ToList())
        {
            bool OfHouse(string id) => world.Char(id) is { } k && k.HouseId == c.HouseId && k.Id != c.Id;
            // the start's own words say it too: "a rigger's son from Drydock Nine, sworn to the house" (a surgeon was "your kinsman", 2026-12-24)
            if ((world.Relationships.Any(r => r.FromId == c.Id && r.Bond == BondType.Sworn && OfHouse(r.ToId))
                    || world.Parentage.TryGetValue(c.Id, out var said) && said.EndsWith("sworn to the house", StringComparison.Ordinal))
                && !world.Relationships.Any(r => (r.FromId == c.Id && OfHouse(r.ToId) || r.ToId == c.Id && OfHouse(r.FromId)) && r.Bond == BondType.Blood)
                && !new[] { c.MotherId, c.FatherId }.Any(OfHouse))
                c.Flags.Add(SwornInChar);
        }
    }

    /// <summary>People in the order a law of succession gives them.</summary>
    private static IEnumerable<Character> ByLaw(World world, IEnumerable<Character> members, string law, Character deceased) => law switch
    {
        "ultimogeniture" => ByBirth(world, members, deceased, youngest: true),
        "seniority" => members.OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal),
        "merit" => members.OrderByDescending(c => c.Age >= AgeOfMajority).ThenByDescending(c => c.Skills.Values.Sum() + c.CareerRank * 2).ThenByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal),
        _ => ByBirth(world, members, deceased, youngest: false)
    };

    /// <summary>A law that goes by birth: the head's own line first, each child followed by that child's own line, the eldest child first
    /// (the youngest, by ultimogeniture); then the lines of the head's brothers and sisters, then of the parents' brothers and sisters, and
    /// so out. Those of the blood the record cannot tie to the head come after, by age (by youth, by ultimogeniture).</summary>
    private static IEnumerable<Character> ByBirth(World world, IEnumerable<Character> members, Character head, bool youngest)
    {
        var list = members.ToList(); if (list.Count == 0) return list;
        var up = Forebears(world, head); var keyed = list.Select(c => (c, b: Branch(world, c, up, head.HouseId))).ToList();
        int Compare((Character c, (int up, List<int> born)? b) x, (Character c, (int up, List<int> born)? b) y)
        {
            if (x.b.HasValue != y.b.HasValue) return x.b.HasValue ? -1 : 1;
            if (x.b is { } bx && y.b is { } by)
            {
                if (bx.up != by.up) return bx.up.CompareTo(by.up);
                for (int i = 0; i < Math.Min(bx.born.Count, by.born.Count); i++)
                    if (bx.born[i] != by.born[i]) return youngest ? by.born[i].CompareTo(bx.born[i]) : bx.born[i].CompareTo(by.born[i]);
                if (bx.born.Count != by.born.Count) return bx.born.Count.CompareTo(by.born.Count);   // one before their own children
            }
            else if (x.c.Age != y.c.Age) return youngest ? x.c.Age.CompareTo(y.c.Age) : y.c.Age.CompareTo(x.c.Age);
            return string.CompareOrdinal(x.c.Id, y.c.Id);
        }
        keyed.Sort(Compare);
        return keyed.Select(x => x.c).ToList();
    }

    /// <summary>The year someone was born, as near as the record has it: their age now, or at their death (<see cref="World.DiedIn"/>).</summary>
    public static int BornIn(World world, Character c) => (c.Alive || !world.DiedIn.TryGetValue(c.Id, out var died) ? world.Turn : died) - c.Age;

    private static IEnumerable<string> ParentIds(Character c) => new[] { c.FatherId, c.MotherId, c.AdoptedById }.Where(id => id.Length > 0);

    /// <summary>A head and their forebears on record, each with how many generations up they stand (the head 0, a parent 1); and for a forebear
    /// with no parent on record, the start's family they are of (<see cref="World.StartBlood"/>), as "blood:key", one generation further up.</summary>
    private static Dictionary<string, int> Forebears(World world, Character head)
    {
        var up = new Dictionary<string, int>();
        void Walk(Character p, int n)
        {
            if (n > 8 || (up.TryGetValue(p.Id, out var had) && had <= n)) return;
            up[p.Id] = n;
            bool any = false;
            foreach (var pid in ParentIds(p)) if (world.Char(pid) is { } q) { any = true; Walk(q, n + 1); }
            if (!any && world.StartBlood.TryGetValue(p.Id, out var family) && (!up.TryGetValue("blood:" + family, out var f) || f > n + 1)) up["blood:" + family] = n + 1;
        }
        Walk(head, 0);
        return up;
    }

    /// <summary>Where someone's branch leaves the head's line: how many generations up from the head (0 for the head's own children and
    /// their issue, 1 for brothers and sisters and theirs), and the year of birth of each on the branch from there down to them. Null for
    /// one the record cannot tie to the head, and for one tied only through someone struck from the line or gone from the house.</summary>
    private static (int up, List<int> born)? Branch(World world, Character c, Dictionary<string, int> up, string houseId)
    {
        (int up, List<int> born)? best = null;
        void Climb(Character x, List<Character> below, int depth)
        {
            if (depth > 8) return;
            if (up.TryGetValue(x.Id, out var n) && below.Count > 0) { Keep(n, below); return; }
            bool any = false;
            foreach (var pid in ParentIds(x)) if (world.Char(pid) is { } p) { any = true; Climb(p, below.Prepend(x).ToList(), depth + 1); }
            // no parent on record: one of a family of the start stands beside its others, under the family as under a parent
            if (!any && world.StartBlood.TryGetValue(x.Id, out var family) && up.TryGetValue("blood:" + family, out var f)) Keep(f, below.Prepend(x).ToList());
        }
        void Keep(int n, List<Character> chain)
        {
            // one struck from the line, or gone from the house (cast out, say), keeps no place for their children: theirs stay in the
            // line, after the blood that is tied to the head
            if (chain.Take(chain.Count - 1).Any(k => DisownSystem.IsStruck(k) || k.HouseId != houseId)) return;
            var born = chain.Select(k => BornIn(world, k)).ToList();
            if (best is not { } b || n < b.up || (n == b.up && born.Count < b.born.Count)) best = (n, born);
        }
        Climb(c, new List<Character>(), 0);
        return best;
    }

    /// <summary>What a law of succession prefers, in a line.</summary>
    public static string LawSays(string law) => law switch
    {
        "ultimogeniture" => "your youngest child comes first and that child's own line after, then your next youngest and theirs, then your brothers and sisters and theirs, the youngest first; the rest of the house by youth",
        "seniority" => "the eldest of the house comes first, child of yours or not",
        "merit" => "the ablest grown member of the house comes first, by skill and rank in a service",
        _ => "your eldest child comes first and that child's own line after, then your next child and theirs, then your brothers and sisters and theirs; the rest of the house by age",
    };
    /// <summary>Why the first of the line stands first, in a few words, for the screens. When someone struck from the line would have stood
    /// before them, it says the heir is the first not struck out; when the heir is struck out themselves, that nobody else is left.</summary>
    public static string HeirBy(World world, Character head)
    {
        var house = world.House(head.HouseId); var heir = FindHeir(world, head); if (heir == null || house == null) return "";
        if (house.NamedHeirId == heir.Id) return "named by you";
        string law = house.SuccessionLaw.Replace('_', ' ');
        bool struck = DisownSystem.IsStruck(heir), outside = OutsideTheBlood(heir, head);
        // someone struck out who, but for it, would stand before the heir under the law
        bool passed = !struck && world.Characters.Values.Any(c => c.Alive && c.Id != head.Id && c.HouseId == head.HouseId && DisownSystem.IsStruck(c)
            && (outside && !OutsideTheBlood(c, head) || outside == OutsideTheBlood(c, head) && ByLaw(world, new[] { heir, c }, house.SuccessionLaw, head).First().Id == c.Id));
        string tail = struck ? ", though struck from the line, since nobody else is left" : passed ? " not struck from the line" : "";
        // one not of the blood stands first only when nobody of the blood is left: a wife married in is not "the eldest of the blood"
        // (docs/QOL_PLAYTEST.md, B9)
        if (outside && !struck)
        {
            string who = Presentation.Kinship.Of(world, head, heir) is { Length: > 0 } k ? (k is "married into the house" or "sworn to the house" ? "one " + k : k) : "one of the household";
            return passed ? $"by {law}: those of the blood are struck from the line, so {who}" : $"by {law}: nobody of the blood is left, so {who}";
        }
        if (law == "merit") return "by merit: the ablest grown member of the house" + tail;
        if (law == "seniority") return "by seniority: the eldest of the house" + tail;
        string first = law == "ultimogeniture" ? "youngest" : "eldest";
        if (IsChildOf(heir, head)) return $"by {law}: your {first} child" + tail;
        var branch = Branch(world, heir, Forebears(world, head), head.HouseId);
        // of the head's own line: a grandchild in the place of a child of the head's who is dead (veteran W1)
        if (branch is { up: 0 } && ChildOnTheWay(world, heir, head) is { } top)
        {
            string kin = Presentation.Kinship.Of(world, head, heir) is { Length: > 0 } k ? k : "the first of your own line";
            string child = top.Sex == "female" ? "daughter" : top.Sex == "male" ? "son" : "child";
            if (!top.Alive) return $"by {law}: {kin}, in the place of your late {child} {top.Name}" + tail;
            return $"by {law}: {kin}, the first of your own line" + tail;
        }
        bool children = world.Characters.Values.Any(c => c.Alive && c.HouseId == head.HouseId && IsChildOf(c, head));
        bool hadChild = children || world.Characters.Values.Any(c => IsChildOf(c, head));
        // a child who carries another house's name is not of this line, but is not "no child" (newcomer W14: "you have no child" beside a
        // marriage of one child, the child of the father's house)
        var away = world.Characters.Values.Where(c => c.Alive && c.HouseId != head.HouseId && IsChildOf(c, head)).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        string why = children && passed ? "your children are struck from the line"
            : !children && away.Count == 1 ? $"your {(away[0].Sex == "female" ? "daughter" : away[0].Sex == "male" ? "son" : "child")} {away[0].Name} is of {CourtshipSystem.HouseSaid(world.House(away[0].HouseId))}"
            : !children && away.Count > 1 ? "your children are of other houses"
            : hadChild && !children ? "you have no living child" : "you have no child";
        string nearest = branch != null ? "the nearest of the blood" : $"the {first} of the blood";
        return $"by {law}: {why}, so {nearest}" + (children && passed ? "" : tail);
    }

    /// <summary>The head's own child from whom someone of the head's line descends (or they themselves), or null.</summary>
    private static Character? ChildOnTheWay(World world, Character c, Character head)
    {
        var seen = new HashSet<string>(); var next = new List<Character> { c };
        for (int depth = 0; depth < 8 && next.Count > 0; depth++)
        {
            foreach (var x in next) if (IsChildOf(x, head)) return x;
            next = next.SelectMany(x => ParentIds(x)).Where(seen.Add).Select(world.Char).OfType<Character>().ToList();
        }
        return null;
    }

    /// <summary>A child of this parent, born or adopted.</summary>
    public static bool IsChildOf(Character c, Character parent) =>
        c.MotherId == parent.Id || c.FatherId == parent.Id || c.AdoptedById == parent.Id;
}
