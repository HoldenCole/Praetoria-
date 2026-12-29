using Praetoria.Core.Events;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What an aim met is worth (docs/GOALS.md, "When an aim is met"). The buyers asked for "a pay-off when an aim is met: a full moment with
/// family and enemy reacting, a lasting bonus, then a choice of two or three harder aims that carry to the end of the reign" (docs/PRICE.md).
/// So: the house is known for it from then on, which brings something in every year for as long as the house stands (<see cref="HouseHonour"/>,
/// a line of the ledger); the next year opens on a scene of it, one of the family at the head's side and the head of the house that likes
/// them least at the door (events tagged by <see cref="Flag"/>, content/events/aims.json); and its answer takes up one of the great aims
/// (<see cref="Great"/>), which stand until they are met or the head is gone. RNG-free.
/// </summary>
public static class AimPayoff
{
    public const string Realm = "realm", Fortune = "fortune", Feared = "feared", Law = "law", Blood = "blood";
    /// <summary>The harder aims, chosen by the player and never for them.</summary>
    public static readonly string[] Great = { Realm, Fortune, Feared, Law, Blood };
    /// <summary>The flag the scene reads, the flag of what was met (its words), and those of what is offered (its choices).</summary>
    public const string Flag = "aim_met", MetPrefix = "aim_met:", OfferPrefix = "aim_offer:", KinFlag = "aim_kin", FoeFlag = "aim_foe";
    /// <summary>After an aim's own flag, and alone after <see cref="MetPrefix"/>: the one at the door is an enemy in the field.</summary>
    public const string AtWar = ":at_war";
    /// <summary>The ledger's kind for what an honour brings.</summary>
    public const string Kind = "honour";
    /// <summary>The standing a great aim met brings at once, beside its yearly gain.</summary>
    public const int GreatLegitimacy = 10;
    public static bool IsGreat(string id) => Great.Contains(id);

    /// <summary>What the house is known for once an aim is met, as the ledger's line says it.</summary>
    public static string KnownFor(string id) => id switch
    {
        HouseAims.Line => "known for a sure line", HouseAims.Mend => "known to pay what it owes", HouseAims.Land => "known as a house with land", HouseAims.Seat => "heard in the Senate",
        HouseAims.Rise => "known to be rising", HouseAims.Arms => "known in the fleets", HouseAims.Grow => "known to leave more than it found",
        Realm => "known for a realm of its own", Fortune => "known on every exchange", Feared => "feared in the fleets", Law => "known for its laws", Blood => "known for a line nobody can break",
        _ => "known to finish what it begins"
    };

    /// <summary>What it brings each year: clout to a house that is heard or sure of itself, men to one with land or a name in arms,
    /// credits to one that is trusted with money. A great aim brings about twice as much.</summary>
    public static Resources Gain(string id) => id switch
    {
        HouseAims.Mend or HouseAims.Grow => new Resources { Credits = 3 },
        HouseAims.Line or HouseAims.Seat or HouseAims.Rise => new Resources { Influence = 1, Credits = 1 },
        HouseAims.Land or HouseAims.Arms => new Resources { Manpower = 2, Credits = 1 },
        Fortune => new Resources { Credits = 7 },
        Realm => new Resources { Credits = 4, Manpower = 3 },
        Feared => new Resources { Manpower = 6, Credits = 2 },
        Law or Blood => new Resources { Influence = 3, Credits = 2 },
        _ => new Resources { Influence = 1, Credits = 1 }
    };
    /// <summary>The gain in words: "300 credits", "100 credits and 1 clout".</summary>
    public static string GainSays(string id)
    {
        var g = Gain(id); var parts = new List<string>();
        if (g.Credits > 0) parts.Add(Money.Credits(g.Credits));
        if (g.Manpower > 0) parts.Add(g.Manpower == 1 ? "1 man" : $"{g.Manpower} men");
        if (g.Influence > 0) parts.Add($"{g.Influence} clout");
        return SenateSystem.AndList(parts);
    }

    /// <summary>The ledger's lines for what the house is known for: the player's house only.</summary>
    public static IEnumerable<(string Source, Resources Delta)> Lines(World w, string houseId)
    {
        foreach (var h in w.Honours) if (h.HouseId == houseId) yield return (KnownFor(h.Aim), Gain(h.Aim));
    }

    /// <summary>An aim is met: the house is known for it from now on, and the next year opens on the scene of it.</summary>
    public static void Pay(World w, House house, Character head, string id, string title)
    {
        if (!w.Honours.Any(h => h.HouseId == house.Id && h.Aim == id && h.HeadId == head.Id))
            w.Honours.Add(new HouseHonour { HouseId = house.Id, HeadId = head.Id, Aim = id, Title = title, Turn = w.Turn });
        if (IsGreat(id)) LegitimacyBook.Move(w, house, GreatLegitimacy, LegitimacyBook.Events, "The house's aim met: " + title);
        if (w.Aim is { } aim) aim.Untold = id;
    }

    /// <summary>The great aims offered, those nearest what was met first; none this head has met, and none the house already
    /// answers to.</summary>
    public static List<string> Offers(World w, Data.ContentDatabase content, Character p, House house, string met, ICollection<string> done)
    {
        string[] order = met switch
        {
            HouseAims.Mend or HouseAims.Grow or "the_fallen_house" => new[] { Fortune, Realm, Blood, Law, Feared },
            HouseAims.Land => new[] { Realm, Feared, Fortune, Blood, Law },
            HouseAims.Seat or HouseAims.Rise or "the_new_man" or "the_imperial_court" => new[] { Law, Fortune, Realm, Blood, Feared },
            HouseAims.Arms or "the_risen_officer" or "the_middle_watch" or "the_academy" or "the_institute" => new[] { Feared, Realm, Law, Blood, Fortune },
            HouseAims.Line or "the_old_lion" or "the_circling_heir" => new[] { Blood, Law, Realm, Feared, Fortune },
            _ => new[] { Realm, Fortune, Law, Blood, Feared }
        };
        return order.Where(id => !done.Contains(id) && HouseAims.For(w, content, p, house, HouseAims.Fresh(w, p, house, id)) is { Reached: false }).ToList();   // all of them: "Make the house feared" was shut to a house with seventeen hulls, and nothing said why (the price trend, 2026-12-24)
    }

    /// <summary>The scene the year opens on, if an aim was met as the last one closed: who stands by the head, and who is at the door. Null
    /// when there is nothing to tell, or nobody to tell it with.</summary>
    public static (Character Kin, Character Foe)? Due(World w, Data.ContentDatabase content)
    {
        if (w.InAcademy || w.IsDynastyDead || w.Aim is not { Untold.Length: > 0 } aim || w.Protagonist is not { Alive: true } head || aim.HeadId != head.Id || w.House(head.HouseId) is not { } house) return null;
        var kin = DynastySystem.Spouse(w, head) is { Alive: true } s ? s : Near(w, head).FirstOrDefault();
        var foe = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id)).Select(h => Economy.HeadOf(w, h)).OfType<Character>().Where(c => c.Alive && c.Id != kin?.Id && c.Age >= DynastySystem.AgeOfMajority)
            .OrderBy(c => w.GetRelationship(c.Id, head.Id)?.Disposition ?? 0).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        if (kin == null || foe == null || Offers(w, content, head, house, aim.Untold, aim.Done).Count < 2) { aim.Untold = ""; return null; }
        return (kin, foe);
    }
    private static IEnumerable<Character> Near(World w, Character head) =>
        w.Characters.Values.Where(c => c.Alive && c.Id != head.Id && c.HouseId == head.HouseId && c.Age >= DynastySystem.AgeOfMajority)
            .OrderByDescending(c => c.FatherId == head.Id || c.MotherId == head.Id).ThenByDescending(c => w.GetRelationship(c.Id, head.Id)?.Disposition ?? 0).ThenBy(c => c.Id, StringComparer.Ordinal);

    /// <summary>Raise the flags the scene is drawn by, and those of its choices, which stand until it is answered or the year is over.</summary>
    public static void Raise(World w, Data.ContentDatabase content, Character kin, Character foe)
    {
        Lower(w); var head = w.Protagonist!; var aim = w.Aim!;
        w.WorldFlags.Add(Flag); w.WorldFlags.Add(MetPrefix + aim.Untold);
        // "every world passed with it" is not said to a house that has lost one since (the fan's round)
        if (aim.Untold == "the_old_lion" && Thinned(w, head.HouseId)) w.WorldFlags.Add(MetPrefix + aim.Untold + ":thinned");
        // an enemy in the field sends no clerks and pays no calls (the price trend, 2026-12-24: "four secretaries", in the second year of a war)
        if (w.AtWar(foe.HouseId, head.HouseId)) { w.WorldFlags.Add(MetPrefix + aim.Untold + AtWar); w.WorldFlags.Add(MetPrefix + AtWar[1..]); }
        foreach (string id in Offers(w, content, head, w.House(head.HouseId)!, aim.Untold, aim.Done)) w.WorldFlags.Add(OfferPrefix + id);
        kin.Flags.Add(KinFlag); foe.Flags.Add(FoeFlag);
    }
    /// <summary>Whether the house has lost a world in a war of this saga, and holds fewer than it lost it from, or has none left.</summary>
    private static bool Thinned(World w, string house) => Goals.WorldsHeld(w, house) == 0 || w.Wars.SelectMany(x => x.Years).SelectMany(y => y.Changed).Any(c => c.World && c.FromId == house && w.Holding(c.HoldingId) is { } h && h.OwnerId != house);
    /// <summary>The scene is dealt: what drew it is taken down, and what is offered stands for the year.</summary>
    public static void Dealt(World w)
    {
        w.WorldFlags.Remove(Flag); if (w.Aim is { } aim) aim.Untold = "";
        foreach (var c in w.Characters.Values) { c.Flags.Remove(KinFlag); c.Flags.Remove(FoeFlag); }
    }
    public static void Lower(World w)
    {
        w.WorldFlags.Remove(Flag); w.WorldFlags.RemoveWhere(f => f.StartsWith(OfferPrefix, StringComparison.Ordinal) || f.StartsWith(MetPrefix, StringComparison.Ordinal));
    }

    /// <summary>The head takes up a great aim: what the house stands at now is what it is measured from.</summary>
    public static void Take(World w, string id)
    {
        if (!IsGreat(id) || w.Protagonist is not { Alive: true } p || w.House(p.HouseId) is not { } house) return;
        var next = HouseAims.Fresh(w, p, house, id);
        if (w.Aim is { } was && was.HeadId == p.Id) { next.Done = was.Done; next.MetTurn = was.MetTurn; next.MetTitle = was.MetTitle; }
        if (id == Feared && p.Ambition != OwnAim.WinWar) w.WorldCounters[OwnAim.FromKey(p, OwnAim.WinWar)] = w.Turn;   // a war won counts from the year it was set out for
        w.Aim = next;
        w.WorldFlags.RemoveWhere(f => f.StartsWith(OfferPrefix, StringComparison.Ordinal));
    }

    public static string TitleOf(string id) => id switch
    {
        Realm => "Build a realm of the house's own", Fortune => "Make the house's fortune", Feared => "Make the house feared", Law => "Write the law of the Reach", Blood => "Leave a line nobody can break", _ => ""
    };

    /// <summary>The great aims as the plate shows them.</summary>
    internal static (string Title, string Why, List<GoalStep> Steps) Steps(World w, Data.ContentDatabase content, Character p, House house, HouseAim aim)
    {
        int Base(string k) => aim.Base.TryGetValue(k, out int v) ? v : 0;
        var steps = new List<GoalStep>(); string why;
        GoalStep Of(string text, string ambition, string target) => OwnAim.For(w, p, ambition) is { } a ? new GoalStep(text, a.Had, a.Stands, target) : new GoalStep(text, false, "", target);
        switch (aim.Id)
        {
            case Realm:
            {
                why = "Neighbours count worlds before they count anything else. Hold enough of them, held well, and nobody asks what your house was before.";
                var worlds = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).ToList(); int want = Math.Max(3, Base("worlds") + 2);
                int bare = worlds.Count(h => w.Char(h.GovernorId) is not { Alive: true }), restless = worlds.Count(h => h.Unrest >= 40);
                steps.Add(new GoalStep($"Hold {Counted.Worlds(want)}", worlds.Count >= want, $"The house holds {Counted.Worlds(worlds.Count)}.", "planets"));
                steps.Add(new GoalStep("Have a governor on every one", worlds.Count > 0 && bare == 0, worlds.Count == 0 ? "There is no world to govern." : bare == 0 ? "Every world has its governor." : $"{Counted.Worlds(bare)} without a governor.", "house:estate"));
                steps.Add(new GoalStep("Keep unrest under 40 on every one", worlds.Count > 0 && restless == 0, worlds.Count == 0 ? "There is no world to keep." : restless == 0 ? "All of them are quiet." : $"{Counted.Worlds(restless)} at 40 or over.", "house:estate"));
                break;
            }
            case Fortune:
            {
                why = "Money that answers to nobody is the one kind of freedom a house can store. The aim is enough of it that a bad year is only a bad year.";
                int worth = Math.Max(Base("wealth") * 2, Base("wealth") + 60), purse = Math.Max(100, Base("treasury") * 2), firms = Math.Max(3, Base("ventures") + 1), has = w.BusinessesOf(house.Id).Count();
                steps.Add(new GoalStep($"Raise the house's worth to {Money.Credits(worth)}", house.Wealth >= worth, $"The house was worth {Money.Credits(house.Wealth)} as the year opened, the figure the aim is judged on.", "house:ledger"));
                steps.Add(new GoalStep($"Hold {Money.Credits(purse)} in the treasury, with nothing owed", house.Treasury.Credits >= purse && house.Debt <= 0, $"The treasury holds {Money.HeldCredits(house.Treasury)}{(house.Debt > 0 ? $", and the house owes {Money.Credits(house.Debt)}" : "")}.", "house:purse"));
                steps.Add(new GoalStep($"Own {Counted.Of(firms, "venture")}", has >= firms, $"The house owns {Counted.Of(has, "venture")}.", "house:ventures"));
                break;
            }
            case Feared:
            {
                why = "Nobody sues, squeezes or insults a house they would have to fight. It takes ships, victories, and one war that ends as you said it would.";
                int hulls = HullsOf(w, house), want = Math.Max(10, Base("hulls") * 3 / 2), won = VictoriesOf(w, house), wins = Base("victories") + 3;
                steps.Add(new GoalStep($"Keep {Counted.Hulls(want)} of the house's own", hulls >= want, $"The house has {Counted.Hulls(hulls)}.", "military"));
                steps.Add(new GoalStep("Win three battles, you or your admirals", won >= wins, $"The house has won {Counted.Of(Math.Max(0, won - Base("victories")), "battle")} since you set out.", "military"));
                steps.Add(Of("Win a war", OwnAim.WinWar, "military:wars"));
                break;
            }
            case Law:
            {
                why = "Worlds change hands and money is spent. A law with your house's name on it is obeyed by people who were not born when it passed.";
                bool seated = OrderSystem.Seated(w, house);
                steps.Add(new GoalStep("Have a voice in the Senate", seated, seated ? "The house has a voice in the Senate." : $"A voice comes by {SenateSystem.VoiceNeeds(w, content.Titles, content.Careers)}.", "senate:orders"));
                steps.Add(Of($"See an Act of your own stand {OwnAim.ActYears} years", OwnAim.ActStands, "laws"));
                if (w.IsImperium) steps.Add(new GoalStep(ImperialCourt.OfficeStep(w), ImperialCourt.HoldsOffice(w, p), ImperialCourt.OfficeSays(w, p), "houses"));
                else steps.Add(Of("Hold the consulship", OwnAim.HoldConsulship, "senate:offices"));
                break;
            }
            default:
            {
                why = "Most great houses end in a bad year and a small family. The aim is a line so sure that no single death could end it.";
                var heir = DynastySystem.FindHeir(w, p); int line = DynastySystem.Line(w, p).Count;
                bool child = heir != null && w.Characters.Values.Any(c => c.Alive && (c.FatherId == heir.Id || c.MotherId == heir.Id));
                bool placed = heir != null && (heir.CareerRank >= 4 || w.Offices.Any(o => o.CharacterId == heir.Id) || w.Magistrates.Any(m => m.CharacterId == heir.Id));
                var cold = Near(w, p).Where(c => (w.GetRelationship(c.Id, p.Id)?.Disposition ?? 0) <= Goals.AgainstAt).ToList();
                steps.Add(new GoalStep("Have four in the line to follow you", line >= 4, $"{(line == 0 ? "Nobody" : line)} of the house {(line == 1 ? "stands" : "stand")} in the line.", "dynasty"));
                steps.Add(new GoalStep("See your heir's own child born", child, heir == null ? "There is no heir." : child ? $"{heir.Name} has a child living." : $"{heir.Name} has no child yet.", "dynasty:marriages"));
                steps.Add(new GoalStep("See your heir at rank 4 in a service, or in office", placed, heir == null ? "There is no heir." : $"{heir.Name} holds a rank of {heir.CareerRank}.", "dynasty"));
                steps.Add(new GoalStep("Have no grown relative set against you", cold.Count == 0, cold.Count == 0 ? "Nobody of the house is set against you." : $"{cold[0].Name} is set against you{(cold.Count > 1 ? $", and {Counted.Of(cold.Count - 1, "other")}" : "")}.", "dynasty"));
                break;
            }
        }
        return (TitleOf(aim.Id), why, steps);
    }
    public static int HullsOf(World w, House house) => w.Fleets.Values.Where(f => f.OwnerId == house.Id).Sum(f => f.Strength);
    public static int VictoriesOf(World w, House house) => w.Characters.Values.Where(c => c.HouseId == house.Id).Sum(OwnAim.WonInCommandCount);
}

/// <summary>Take up one of the harder aims offered when an aim is met. JSON: { "type": "takeAim", "aim": "realm" }.</summary>
public sealed class TakeAimEffect : IEffect
{
    public string Aim { get; }
    public TakeAimEffect(string aim) { Aim = aim; }
    public void Apply(EvalContext ctx) => AimPayoff.Take(ctx.World, Aim);
}
