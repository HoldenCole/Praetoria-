using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What a house will pay out in the coming year that its ledger of standing income and upkeep does not show (docs/PLAYTHROUGH.md 6:
/// two players went insolvent with a positive forecast, because the shares of buildings, the price of hastening, the tutors, the
/// allowances and the household's keep were in neither the top bar nor the ledger). Read only: every figure here is reckoned the way
/// the system that charges it reckons it, so the forecast and the charge agree.
/// </summary>
public static class HouseAccounts
{
    /// <summary>The year's known outgoings, one line each: what is being built (the next share, or the hastened one), tutors,
    /// allowances, and the keep and stipends of the household. <see cref="Works"/> then <see cref="Keeps"/>.</summary>
    /// <param name="economy">Given, the earnings of a venture that is a relative's own are counted as paid over to them: the ledger
    /// shows them coming in to the house, and they go out again to the one whose venture it is (docs/PLAYTHROUGH.md, Easy, F90).</param>
    public static List<(string what, Resources cost)> Outgoings(World w, HoldingCatalog cat, House house, Economy? economy = null) =>
        Works(w, cat, house).Concat(Keeps(w, house, economy)).ToList();

    /// <summary>What goes out this year as the next share of what is being built, or of what is hastened: a share goes out each year until the work is done.</summary>
    public static List<(string what, Resources cost)> Works(World w, HoldingCatalog cat, House house)
    {
        var lines = new List<(string, Resources)>();
        foreach (var p in w.ProjectsOf(house.Id).OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            if (p.Paused || p.TurnsLeft <= 1 || p.CompanyId.Length > 0) continue;
            if (!ProjectSystem.StillPossible(w, p)) continue;   // a site on a world lost is cleared as the year turns, and pays nothing more (round 2, K-10)
            Resources due;
            bool sped = ProjectSystem.Ganged(p) || p.Hastened && SystemWorks.IsGreat(cat, p);
            if (sped) { var (d, extra) = ProjectSystem.SpeedDue(p, cat.Rules); due = d.Clone(); foreach (var r in Resource.All) due.Add(r, extra.Get(r)); }
            else due = ProjectSystem.NextInstalment(p);
            if (!due.IsEmpty()) lines.Add(((ProjectSystem.Ganged(p) ? "a gang hastening " : sped ? "hastening " : "building ") + p.Name, due));
        }
        return lines;
    }

    /// <summary>What goes out every year while the house keeps it so: tutors, allowances, the household's keep and stipends, the keep of
    /// the seat, and a relative's own earnings paid over. They come back each year until they are changed, so they are never said to be
    /// "this year only" (docs/PERSONA_PLAYTEST.md B3).</summary>
    public static List<(string what, Resources cost)> Keeps(World w, House house, Economy? economy = null)
    {
        var lines = new List<(string, Resources)>();
        bool mine = house.Id == w.Protagonist?.HouseId;
        int tutors = mine ? w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Tutor > 0).Sum(c => EducationSystem.TutorCost(c.Tutor)) : 0;
        if (tutors > 0) lines.Add(("tutors", new Resources { Credits = tutors }));
        var head = Economy.HeadOf(w, house); int give = WealthSystem.AllowanceOf(house.Allowance);
        int allowances = mine && head != null && give > 0 ? WealthSystem.Members(w, house).Count(c => c.Id != head.Id) * give : 0;
        if (allowances > 0) lines.Add(("allowances to the family", new Resources { Credits = allowances }));
        // the household, each thing by its own name, at the figure the council card and the book read (J-03)
        int taken = mine ? HouseholdSystem.TakenInKeep(w, house) : 0;
        if (taken > 0) lines.Add((Presentation.TurnStages.HouseholdKeepLead, new Resources { Credits = taken }));
        int posts = mine ? HouseholdSystem.PostsHeld(w, house) : 0;
        if (posts > 0) lines.Add(($"{Presentation.TurnStages.StipendsLead}, {Counted.Of(posts, "post")} at {Money.Show(HouseholdSystem.PostPay(house))}", new Resources { Credits = posts * HouseholdSystem.PostPay(house) }));
        long wages = mine && house.Court.Count > 0 && Economy.HeadOf(w, house) is { Alive: true } ? CourtSystem.WagesDue(w, house, economy?.Policies) : 0;
        if (wages > 0) lines.Add((Presentation.TurnStages.CourtWagesLead, new Resources { Credits = (int)(wages / Money.PerUnit), Coin = (int)(wages % Money.PerUnit) }));
        if (WealthSystem.SeatKeep(house.SeatGrade) is > 0 and var seat) lines.Add(($"the keep of the {WealthSystem.SeatName(house.SeatGrade)}", new Resources { Credits = seat }));
        // a free company's pay, found each year while it serves (docs/MILITARY.md, "Free companies")
        foreach (var (_, fc) in w.FreeCompanies.Where(x => x.Value.HiredBy == house.Id && FreeCompanySystem.PayDue(w, x.Value)).OrderBy(x => x.Key, StringComparer.Ordinal))   // not the year it was hired (round 2, I-03)
            lines.Add(($"the pay of {(w.Fleets.TryGetValue(fc.FleetId, out var cf) ? cf.Name : "a free company")}", new Resources { Credits = fc.Pay }));
        // a founder's stake in what they founded, paid each year (docs/WEALTH.md; the Paradox player's E-02: "your people's own pursuits +600",
        // with nothing to say whose): foretold, so it is never the turn besides
        if (mine) foreach (var (b, founder) in AmbitionSystem.Founders(w, house))
            lines.Add(($"{Presentation.TurnStages.FounderStakeLead}{b.Name}, paid to {(founder.Id == head?.Id ? "you" : founder.Name)}", new Resources { Credits = AmbitionSystem.FounderStake(b) }));
        if (economy != null)
            foreach (var b in w.BusinessesOf(house.Id).OrderBy(b => b.Id, StringComparer.Ordinal))
                if (VentureSystem.HolderOf(w, b) is { } holder && holder.Id != head?.Id && economy.VentureEarnings(w, b) is > 0 and var earns)
                    lines.Add(($"the earnings of the {b.Name}, which are {holder.Name}'s own", new Resources { Credits = earns }));
        return lines;
    }
    public static Resources Total(IEnumerable<(string what, Resources cost)> lines) { var t = new Resources(); foreach (var (_, c) in lines) foreach (var r in Resource.All) t.Add(r, c.Get(r)); return t; }
    /// <summary>What a good will stand at when the year ends if nothing else is done: what is in hand, what the ledger brings, less the outgoings.</summary>
    public static int YearEnd(World w, HoldingCatalog cat, House house, Resources ledgerNet, string resource, Economy? economy = null) => house.Treasury.Get(resource) + ledgerNet.Get(resource) - Total(Outgoings(w, cat, house, economy)).Get(resource);
}
