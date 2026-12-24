using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The words of a fleet's card beyond its plain figures (the persona loop, round 2, wave 2, fix agent I): who commands a free company
/// (I-02: "its captain is named in the company list and the card says it has none"), what the fleet costs in credits and fuel by the
/// figure the ledger books (I-10: "the header says 0 upkeep and the ledger −75"), whether its arrival has moved and why (I-05), what it
/// does when it comes there (I-06), and the choice of no admiral at all (I-11). Read only; RNG-free.
/// </summary>
public sealed record FleetCard
{
    public static readonly FleetCard None = new();

    /// <summary>A free company's own captain, who commands it ("" for a fleet of the house's own): name, sex for the portrait, and what
    /// they bring.</summary>
    public string CompanyCaptain { get; init; } = "";
    public string CompanyCaptainSex { get; init; } = "";
    public string CompanyCaptainSays { get; init; } = "";
    /// <summary>The fleet's keep a year to the single credit, as the ledger books it (0 for a free company or an office fleet another pays).</summary>
    public long Keep { get; init; }
    /// <summary>Its keep and its share of the fuel, in words, for the card's line and tooltip.</summary>
    public string KeepSays { get; init; } = "";
    /// <summary>Its shares of the house's fuel bill, and the house's whole shares and bill.</summary>
    public int FuelShares { get; init; }
    public string FuelSays { get; init; } = "";
    /// <summary>Why its arrival is later or sooner than first given, or "".</summary>
    public string Delay { get; init; } = "";
    /// <summary>What it does when it comes to the end of its course, or its patrol, in words; "".</summary>
    public string Then { get; init; } = "";
    /// <summary>"No admiral: its captain commands", the free choice in the admiral picker, or null when it has no admiral to relieve.</summary>
    public Option? NoAdmiral { get; init; }

    public static FleetCard Of(World w, House house, Fleet f, FleetSystem fs, ContentDatabase content, Character p, CommandContext ctx)
    {
        var card = new FleetCard();
        if (f.Company.Length > 0 && w.FreeCompanies.TryGetValue(f.Company, out var fc) && fc.CaptainName.Length > 0)
            card = card with
            {
                CompanyCaptain = fc.CaptainName, CompanyCaptainSex = fc.CaptainSex,
                CompanyCaptainSays = content.Companies.Def(f.Company) is { } d
                    ? $"{FreeCompanySystem.CaptainSays(d)}: the company's own captain commands it, at {fc.CaptainFactor * 100:0} in a hundred in a fight, and keeps and fuels it out of its pay."
                    : $"Captain {fc.CaptainName}: the company's own captain commands it, and keeps and fuels it out of its pay."
            };
        // the keep, read from the ledger's own line for the fleet (Economy.FleetLines), to the single credit
        var chair = RegionSystem.CapitalHolder(w)?.Id;
        bool billed = FleetSystem.BilledTo(f, chair) == house.Id;
        var up = billed ? fs.Upkeep(f) : new Resources();
        long keep = (long)up.Credits * Money.PerUnit + up.Coin;
        int shares = FleetSystem.Burns(f) && !FleetSystem.OnTheRation(w, f) ? FleetSystem.Shares(w, f) : 0;
        int all = w.Fleets.Values.Where(x => x.OwnerId == house.Id && FleetSystem.Burns(x) && !FleetSystem.OnTheRation(w, x)).Sum(x => FleetSystem.Shares(w, x));
        int bill = fs.FuelBill(w, house.Id);
        string keepSays = f.Company.Length > 0 ? "No keep: a free company is paid by the year, and keeps itself out of its pay."
            : !billed ? (f.Office ? "The chair pays its keep, and the state fuels it." : "Another pays its keep.")
            : keep == 0 ? "No keep in credits." : $"Its keep: {Money.Exact(keep)} a year in credits, a line of its own in the ledger.";
        string fuelSays = f.Company.Length > 0 ? "It fuels itself."
            : f.Office || FleetSystem.OnTheRation(w, f) ? "The state fuels it."
            : f.LaidUp ? "Laid up, it burns no fuel."
            : shares == 0 ? "It burns no fuel this year."
            : $"Its fuel: {Counted.Of(shares, "share")} of the house's {all}, which come to {Counted.Of(bill, "unit")} of helium-3 a year, one for every {content.Fleets.FuelHullsPerUnit}.";
        card = card with { Keep = keep, KeepSays = keepSays, FuelShares = shares, FuelSays = fuelSays };
        if (f.Moving) card = card with { Delay = FleetSystem.DelaySays(w, content.Fleets, f) };
        card = card with { Then = f.Hunts.Length > 0 ? FleetSystem.HuntSays(w, f) : f.Patrol.Length > 0 ? FleetSystem.PatrolSays(w, f) : f.Moving ? FleetSystem.ThenSays(w, f) : "" };
        if (f.AdmiralId.Length > 0 && f.Company.Length == 0 && f.LevyOf.Length == 0)
        {
            var captain = FleetSystem.CaptainOf(w, f);
            card = card with
            {
                NoAdmiral = new Option("none", captain != null ? $"No admiral: its captain, {captain.Name}, commands · free" : "No admiral and no captain: it fights at 85 in a hundred · free",
                    new RelieveAdmiralCommand(p.Id, f.Id).Refusal(ctx))
            };
        }
        return card;
    }

    /// <summary>Whether the Military window shows its Service tab (docs/VISUAL_SYSTEM.md 4.4: a tab with nothing in it is hidden): a command
    /// by service is asked of the house this year, held by one of it, given by it or named by the head, was held or given before, may be
    /// sought of someone who gives commands, or the house is at war. The aim points at the tab only when it stands (the persona loop, round
    /// 3, war 20: "the aim points at a door that doesn't exist").</summary>
    public static bool ServiceShown(World w, ContentDatabase content, House house, Character p) =>
        ServiceSystem.Standing(w).Any() || ServiceSystem.OfHouse(w, house.Id).Count > 0 || w.Service.Any(s => s.OwnerId == house.Id || s.NamedById == p.Id)
        || w.PastService.Any(s => s.CommanderHouseId == house.Id || s.OwnerId == house.Id) || ServiceSystem.Seekers(w, p).Any(k => ServiceSystem.TakersFor(w, content.Offices, k).Count > 0)
        || ServiceSystem.EnemyOf(w, house.Id) != null;

    /// <summary>The fleets of the house the head could be named admiral of: its own, not a free company, a levy or a fleet the Reach gives
    /// an office.</summary>
    public static IEnumerable<Fleet> Commandable(World w, string houseId) =>
        w.Fleets.Values.Where(f => f.OwnerId == houseId && f.Company.Length == 0 && f.LevyOf.Length == 0 && !f.Office);

    /// <summary>The fleets the Merge drawer offers to fold into this one (the persona loop, round 3, war 27: "every levy and company listed,
    /// and every one disabled"): the house's own, kept by the house as this one is (no free company, which keeps its own hulls, no levy,
    /// which sails under its own house's officers, and on the same side of an office), lying where this one lies or bound there. One that
    /// could never be folded in is not offered; one that cannot be yet (laid up, in a battle, still under way) is, with its reason. None
    /// while this one is a company, a levy or under way.</summary>
    public static IEnumerable<Fleet> MergeCandidates(World w, Fleet f)
    {
        if (f.Company.Length > 0 || f.LevyOf.Length > 0 || f.Moving || f.IsAway) return Enumerable.Empty<Fleet>();
        return w.Fleets.Values.Where(o => o.Id != f.Id && o.OwnerId == f.OwnerId && o.Company.Length == 0 && o.LevyOf.Length == 0 && o.Office == f.Office && !o.IsAway
            && (o.Moving ? o.DestinationId == f.SystemId : o.SystemId == f.SystemId));
    }

    /// <summary>The admiral picker (round 2, I-11): every grown person of the house (its household too, who are of it), each with their
    /// tactics and age, whether they leave another command or a captaincy for it, and whether the command would keep them from standing for
    /// office: a fleet away from the capital is a command away (<see cref="TriumphSystem.AwayCommand"/>). Those who may take it first.</summary>
    public static IReadOnlyList<Option> Admirals(World w, House house, Fleet f, Character p, CommandContext ctx)
    {
        var cap = w.Galaxy?.Capital ?? "";
        bool away = cap.Length > 0 && (f.IsAway || f.Moving || f.SystemId != cap) && !TriumphSystem.HasLeave(w, house.Id);
        return w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= DynastySystem.AgeOfMajority)   // no child is offered a fleet
            .Select(c => (c, no: new AssignAdmiralCommand(p.Id, f.Id, c.Id).Refusal(ctx)))
            .OrderBy(x => x.no == null ? 0 : 1).ThenByDescending(x => x.c.Skill("tactics")).ThenBy(x => x.c.Id, StringComparer.Ordinal)
            .Select(x =>
            {
                var c = x.c; var parts = new List<string> { $"tactics {c.Skill("tactics")}", $"{c.Age}" };
                if (w.Fleets.Values.FirstOrDefault(o => o.Id != f.Id && o.AdmiralId == c.Id) is { } has) parts.Add($"shifts flag from {has.Name} and leaves it without an admiral");
                if (w.Fleets.Values.FirstOrDefault(o => o.CaptainId == c.Id) is { } ship) parts.Add($"leaves the captaincy of {ship.Name}");
                if (away) parts.Add($"commands away: may not stand for office while {f.Name} lies off the capital");
                return new Option(c.Id, $"Give {f.Name} to {c.Name} ({string.Join(", ", parts)}) · 1 agent", x.no);
            }).ToList();
    }
}
