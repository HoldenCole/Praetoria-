using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The check as the head ends the year (the persona loop, round 2, J-07: "It warned I would end 500 credits short, but not that I was 3
/// materials short of the refinery's instalment. The site stalled"). The treasury's year ahead below nought is one warning; a building
/// site whose share the stores will not meet when the year comes to it is another, named with the site and each good it lacks. The
/// stores are taken as the turn takes them: what is held now, what the standing orders buy and sell, what the worlds and ventures bring
/// in, and for credits what the household takes; the sites then pay their shares in the order the year pays them, and one that cannot
/// pays nothing and stalls. Read only. RNG-free.
/// </summary>
public static class YearEndCheck
{
    /// <summary>A site that will stall, and what it will lack: each good and by how much (credits to the single credit, a good in units); and the
    /// credits of its share, which the year ahead counts and a stalled site does not pay.</summary>
    public sealed record Stall(string Site, IReadOnlyList<(string Resource, long Short)> Shorts, long Unpaid = 0)
    {
        /// <summary>"3 materials and 200 credits short".</summary>
        public string ShortSays => string.Join(" and ", Shorts.Select(s => s.Resource == Resource.Credits ? $"{Money.Exact(s.Short)} credits" : Money.Of(s.Resource, (int)s.Short) + " " + Resource.Label(s.Resource).ToLowerInvariant())) + " short";
        /// <summary>"The Rare-Earth Refinery stalls: 3 materials short".</summary>
        public string Says => $"{Cap(Site)} stalls: {ShortSays}";
    }

    /// <summary>The sites of the house that will stall when the year comes to them, if nothing else is done.</summary>
    public static IReadOnlyList<Stall> Stalls(World w, HoldingCatalog cat, House house, YearAhead ahead)
    {
        var have = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var r in Resource.All) have[r] = r == Resource.Credits ? house.Treasury.Total : house.Treasury.Get(r);
        void Add(Resources d, int sign) { foreach (var r in Resource.All) have[r] += sign * (r == Resource.Credits ? (long)d.Credits * Money.PerUnit + d.Coin : d.Get(r)); }
        foreach (var (_, d) in ahead.Orders) Add(d, 1);                                                   // the orders are filled as the year ends
        foreach (var l in ahead.Ledger.Lines.Where(l => l.Kind is not ("fleet" or "fuel"))) Add(l.Delta, 1);   // the year's income, before the sites (the fleets are billed after)
        foreach (var (_, c) in ahead.Keeps) Add(c, -1);                                                    // the household is paid as the year ends
        var stalls = new List<Stall>();
        foreach (var p in w.ProjectsOf(house.Id).Where(p => !p.Paused && p.TurnsLeft > 1 && p.CompanyId.Length == 0).OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            var due = ProjectSystem.NextInstalment(p);
            if (ProjectSystem.Ganged(p) || p.Hastened && SystemWorks.IsGreat(cat, p))
            {
                // a work sped two years in one pays both shares and the speed when the stores hold them; else it goes at its own pace
                var (d, extra) = ProjectSystem.SpeedDue(p, cat.Rules); var sped = d.Clone(); foreach (var r in Resource.All) sped.Add(r, extra.Get(r));
                if (Resource.All.All(r => have[r] >= Need(sped, r))) due = sped;
            }
            var shorts = Resource.All.Where(r => Need(due, r) > have[r]).Select(r => (r, Need(due, r) - have[r])).ToList();
            if (shorts.Count > 0) { stalls.Add(new Stall(p.Name, shorts, Need(due, Resource.Credits))); continue; }   // it pays nothing, and the stores stay for the next
            foreach (var r in Resource.All) have[r] -= Need(due, r);
        }
        return stalls;
    }
    private static long Need(Resources d, string r) => r == Resource.Credits ? (long)d.Credits * Money.PerUnit + d.Coin : d.Get(r);

    /// <summary>What the check says as the head ends the year, or null: the title and the words of the question, the treasury's shortfall
    /// first and then each site that stalls. The purse is named where it could cover the treasury.</summary>
    public static (string Title, string Body)? Warning(World w, HoldingCatalog cat, House house, Character head, YearAhead ahead)
    {
        var stalls = Stalls(w, cat, house, ahead);
        // a site that stalls pays nothing, so its share is not taken from where the treasury will stand (the price trend, 2026-12-23: warned
        // of 600 below nought, the year opened on 700, for the site had paid nothing)
        long net = ahead.Exact + stalls.Sum(s => s.Unpaid), end = house.Treasury.Total + net; bool broke = end < 0 && house.Treasury.Total >= 0;
        long fleets = -ahead.Ledger.Lines.Where(l => l.Kind == "fleet").Sum(l => (long)l.Delta.Credits * Money.PerUnit + l.Delta.Coin);
        var unpaid = Unpaid(w, house, end, Math.Max(0, fleets));
        if (!broke && stalls.Count == 0 && unpaid.Count == 0) return null;
        var says = new List<string>();
        if (broke)
            says.Add("With what the house takes in and what it has promised to pay this year (the year ahead, " + Money.SignedExact(net) + (net != ahead.Exact ? ", with nothing paid to a site that stalls" : "") + "), the treasury will stand at " + Money.Exact(end) + ". A house below nought is insolvent: unrest climbs on its worlds, unpaid crews desert, and building stops."
                + (head.Purse > 0 ? " Your own purse holds " + Money.Credits(head.Purse) + (head.Purse * (long)Money.PerUnit >= -end ? ", enough to clear it" : "") + ": it can be put into the treasury in House, under Purses and the will." : ""));
        if (stalls.Count > 0)
            says.Add((stalls.Count == 1 ? "A building site will stall when the year comes to it, for the stores will not meet its share: " : "Building sites will stall when the year comes to them, for the stores will not meet their shares: ")
                + string.Join("; ", stalls.Select(s => s.Says)) + ". A stalled site pays nothing this year and is a year later finishing. Buy what it lacks on the Exchange, or pause it.");
        if (unpaid.Count > 0)
            says.Add(string.Join(" ", unpaid.Select(u => $"{u.Name} may leave your service as the year turns: their pay of {Money.Credits(u.Pay)} falls due then, and the treasury may not hold it. A company left unpaid never serves your house again.")));
        string title = broke ? "The year will end " + Money.Coin(-end) + " short" : unpaid.Count > 0 ? $"{unpaid[0].Name} may leave unpaid" : stalls.Count == 1 ? $"{Cap(stalls[0].Site)} will stall" : $"{Counted.Of(stalls.Count, "building site")} will stall";
        return (title, string.Join(" ", says));
    }
    /// <summary>What the head's own purse would have to put into the treasury for the year to end at nought or better; null where the year ends
    /// well enough, or the purse does not hold it.</summary>
    public static int? FromPurse(World w, HoldingCatalog cat, House house, Character head, YearAhead ahead)
    {
        long end = house.Treasury.Total + ahead.Exact + Stalls(w, cat, house, ahead).Sum(s => s.Unpaid); if (end >= 0 || house.Treasury.Total < 0) return null;
        int sum = (int)((-end + Money.PerUnit - 1) / Money.PerUnit); return head.Purse >= sum ? sum : null;
    }
    /// <summary>What is still waiting for the head as the year is ended, or null: a battle of the house's not fought, the questions that lapse with
    /// the year and what comes of each, and how many reports are not read (the price trend, 2026-12-24: "End Year runs past an unfought
    /// battle", "no stop for reports unanswered").</summary>
    public static (string Title, string Body)? Left(World w, string houseId, IReadOnlyList<(string Title, string Lapse)> due, int reports)
    {
        var battles = w.Joined.Where(b => b.HandOf == houseId && b.Involves(houseId) && !b.Over).OrderBy(b => b.Id, StringComparer.Ordinal).ToList();
        var landings = w.Landings.Where(l => l.HandOf == houseId).OrderBy(l => l.Id, StringComparer.Ordinal).ToList();
        due = due.Where(d => !landings.Any(l => d.Title == "The landing at " + l.Place)).ToList();
        if (battles.Count == 0 && landings.Count == 0 && due.Count == 0 && reports <= 0) return null;
        var says = new List<string>();
        foreach (var b in battles)
            says.Add($"The battle at {b.Place} has not been fought. " + (b.Carried ? "It has waited a year already: end this one, and your admiral fights it without you." : "End the year, and it waits until the next one opens."));
        foreach (var l in landings) says.Add($"The landing at {l.Place} has not been fought. End the year, and {LandingProse.LeaveTo(w, l)} fights it without you.");
        foreach (var d in due) says.Add($"{d.Title}: {d.Lapse}");
        if (reports > 0) says.Add($"{Cap(Counted.Reports(reports))} {(reports == 1 ? "is" : "are")} unanswered, and will be set aside.");
        string title = battles.Count > 0 ? "A battle is waiting" : landings.Count > 0 ? "A landing is waiting" : due.Count + reports == 1 ? "One matter is still waiting" : "Some matters are still waiting";
        return (title, string.Join(" ", says));
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>The free companies of the house whose pay falls due as the year turns and will not be found (round 2, I-03: "warn me before
    /// they leave"). The pay is charged after the year's income and before the fleets' keep, one company after another, so a company leaves
    /// unpaid when what is left as its turn comes does not hold its pay (the price trend, 2026-12-24: warned twice that both would go, for a
    /// shortfall that was the fleets', and both stayed).</summary>
    public static IReadOnlyList<(string Name, int Pay)> Unpaid(World w, House house, long end, long fleetKeep = 0)
    {
        var due = w.FreeCompanies.Where(x => x.Value.HiredBy == house.Id && FreeCompanySystem.PayDue(w, x.Value)).OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
        long have = end + fleetKeep + due.Sum(x => (long)x.Value.Pay * Money.PerUnit); var left = new List<(string, int)>();
        foreach (var (id, c) in due)
            if (have < (long)c.Pay * Money.PerUnit) left.Add((w.Fleets.TryGetValue(c.FleetId, out var f) ? f.Name : id, c.Pay)); else have -= (long)c.Pay * Money.PerUnit;
        return left;
    }
}
