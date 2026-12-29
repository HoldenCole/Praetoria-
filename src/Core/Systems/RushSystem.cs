using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Booms and their ends (docs/BOOMS.md). When a good has stood dear for some years, works are opened to bring up more of it. They take years to
/// open, and nobody waits to see what the others are opening, so in time there is too much and the price falls; then they close, and it begins again.
/// The money that goes after the works is a <see cref="Rush"/>: shares in new diggings, which climb while the good is dear. Now and then one goes too
/// far and breaks, and takes the Exchange down with it and a house. Deterministic and RNG-free.
/// </summary>
public static class RushSystem
{
    /// <summary>How many rushes run at once; how far a share must have climbed for its end to be a break; what a share is worth after a break, and after a quiet end.</summary>
    public const int AtOnce = 2, KeptYears = 6, BrokeYears = 2;
    public const double TooFar = 1.75, AfterBreak = 0.3, AfterEnd = 0.85, Most = 4;
    /// <summary>What the player may put into one, in hundreds of credits; what is kept back when shares are sold.</summary>
    public const int StakeMost = 40, StakeLeast = 2; public const int SaleCutPct = 5;
    public const string RunsFlag = "rush_runs", NewFlag = "rush_new", MineFlag = "rush_mine", BrokeFlag = "rush_broke", BrokeMineFlag = "rush_broke_mine", MadeFlag = "rush_made", GlutFlag = "goods_glut", RuinFlag = "rush_ruin", HighFlag = "rush_high";
    /// <summary>On the head of the house that leads the newest rush, and of the one the last break ruined.</summary>
    public const string LeaderChar = "leads_a_rush", RuinedChar = "ruined_by_a_rush";
    public static readonly string[] Acts = { "stake", "sell", "warn", "cargo", "captain" };

    private static uint Hash(string s) { uint h = 2166136261; foreach (var c in s) h = (h ^ c) * 16777619; h ^= h >> 13; h *= 0x5bd1e995; return h ^ (h >> 15); }
    private static double Part(string s) => Hash(s) % 10000 / 10000.0;

    // ---- the works ----

    /// <summary>The works ordered in the dear years that come into their own this year, and those that close because it does not pay to keep them.</summary>
    public static void Works(World w, MarketRules r, GoodDef d, GoodState g)
    {
        if (r.WorksPct <= 0) return;
        foreach (var o in g.Opening.Where(o => o.Due <= w.Turn)) g.Works += o.Units;
        g.Opening.RemoveAll(o => o.Due <= w.Turn);
        double at = 100 * g.Price / Math.Max(0.01, d.Base);
        g.Works *= at <= r.CheapPct ? 1 - r.ClosePct / 100.0 * (1 + Math.Clamp((r.CheapPct - at) / 25, 0, 1.6)) : at < r.DearPct ? 0.96 : 1;
        if (g.Works < 0.5) g.Works = 0;
    }

    /// <summary>Another dear year, and more works are ordered: by how dear it is, and without a thought for what is being opened already.</summary>
    public static void Answer(World w, MarketRules r, GoodDef d, GoodState g, double need)
    {
        if (r.WorksPct <= 0) return; double at = g.Price / Math.Max(0.01, d.Base);
        g.DearYears = at * 100 >= r.DearPct ? g.DearYears + 1 : 0; if (g.DearYears < r.DearYears) return;
        double coming = g.Opening.Sum(o => o.Units), room = need * 1.1 - coming, units = Math.Min(room, need * r.WorksPct / 100.0 * Math.Clamp(at - 0.75, 0.4, 1.6)); if (units < 1) return;
        g.Opening.Add(new WorksOrder { Due = w.Turn + r.WorksYears + (int)(Hash($"{d.Id}:{w.Turn}:years") % 2), Units = units });
    }

    // ---- the money ----

    public static IEnumerable<Rush> Running(World w) => w.Market?.Rushes.Where(x => x.Runs) ?? Enumerable.Empty<Rush>();
    public static Rush? Find(World w, string id) => w.Market?.Rushes.FirstOrDefault(x => x.Id == id);
    /// <summary>What a house's shares are worth now, in single credits.</summary>
    public static int Value(Rush x, string houseId) => (int)Math.Round(x.Shares.GetValueOrDefault(houseId) * x.Worth * Money.PerUnit);
    public static string PlaceOf(World w, Rush x) => w.Galaxy?.System(x.SystemId)?.Name ?? "";
    /// <summary>What a rush is called: "the rush for helium-3 at Calder".</summary>
    public static string NameOf(World w, Rush x) => $"the rush for {Resource.Label(x.Good)}" + (PlaceOf(w, x) is { Length: > 0 } p ? " at " + p : "");
    /// <summary>How likely one is to break this year, in the hundred: more, the higher it stands.</summary>
    public static int BreakPct(Rush x) => (int)Math.Round(100 * Math.Clamp(0.05 + 0.13 * (x.Worth - 1), 0.05, 0.6));

    /// <summary>The year of every rush, and new ones where a good has begun to be dear.</summary>
    public static void Tick(World w, TradeRules t)
    {
        var r = t.Market.Rules; if (r.WorksPct <= 0 || w.Market is not { } m) return; string mine = w.Protagonist?.HouseId ?? "";
        foreach (var f in new[] { RunsFlag, NewFlag, MineFlag, BrokeFlag, BrokeMineFlag, MadeFlag, GlutFlag, RuinFlag, HighFlag }) w.WorldFlags.Remove(f);
        w.WorldFlags.RemoveWhere(f => f.StartsWith("rush_new:", StringComparison.Ordinal)); foreach (var c in w.Characters.Values) { c.Flags.Remove(LeaderChar); c.Flags.Remove(RuinedChar); }
        m.Rushes.RemoveAll(x => !x.Runs && w.Turn - x.Ended > KeptYears);
        foreach (var x in m.Rushes.Where(x => x.Runs).ToList()) Year(w, t, x, mine);
        foreach (var d in t.Market.Goods)
        {
            if (!Digs(d.Id) || m.Goods[d.Id] is not { } g || g.DearYears < r.DearYears || g.DearYears > r.DearYears + 2 || g.Opening.Count == 0 || g.History.Count > 1 && g.History[^1] < g.History[^2] || m.Rushes.Count(x => x.Runs) >= AtOnce || m.Rushes.Any(x => x.Good == d.Id && (x.Runs || w.Turn - x.Ended < 4))) continue;
            Begin(w, d, mine);
        }
        foreach (var d in t.Market.Goods) if (m.Goods[d.Id] is { Works: > 0 } g && g.Price <= d.Base * r.SlumpPct / 100.0) { w.WorldFlags.Add(GlutFlag); w.WorldFlags.Add(GlutFlag + ":" + d.Id); } else w.WorldFlags.Remove(GlutFlag + ":" + d.Id);
        var runs = m.Rushes.Where(x => x.Runs).ToList(); if (runs.Count > 0) w.WorldFlags.Add(RunsFlag); if (runs.Any(x => x.Shares.GetValueOrDefault(mine) > 0)) w.WorldFlags.Add(MineFlag); if (runs.Any(x => x.Worth >= 1.5)) w.WorldFlags.Add(HighFlag);
        if (Newest(w) is { } n && Economy.HeadOf(w, w.House(n.LeaderId)!) is { } head) head.Flags.Add(LeaderChar);
    }
    /// <summary>The rush the reports speak of: the last that began, while it runs.</summary>
    public static Rush? Newest(World w) => Running(w).Where(x => w.House(x.LeaderId) != null).OrderByDescending(x => x.Started).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>What is dug for: men are not, and nobody knows where to dig for exotics.</summary>
    public static bool Digs(string good) => good is Resource.Materials or Resource.Helium3 or Resource.RareEarths or Resource.Isotopes;

    private static void Begin(World w, GoodDef d, string mine)
    {
        if (w.Galaxy is not { } gx) return; var m = w.Market!;
        double Rich(StarSystem s) => (d.Id == Resource.Materials ? s.Belt : s.Deposit(d.Id)) + Part(s.Id + d.Id + w.Turn);
        var at = gx.ReachRegions.SelectMany(r => gx.SystemsIn(r.Id)).Where(s => s.Id != gx.Capital && !m.Rushes.Any(x => x.SystemId == s.Id)).OrderByDescending(Rich).ThenBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault(); if (at == null) return;
        // whoever holds the ground leads it if it has the money; else the boldest purse
        var able = w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != mine && h.Treasury.Credits >= 25 && Economy.HeadOf(w, h) != null && !w.Wars.Any(x => x.Involves(h.Id))).ToList(); if (able.Count == 0) return;
        var lead = able.OrderByDescending(h => w.PlanetHolder(at.Id) == h.Id).ThenByDescending(h => Part(h.Id + d.Id + w.Turn) * Math.Min(400, h.Treasury.Credits)).ThenBy(h => h.Id, StringComparer.Ordinal).First();
        var x = new Rush { Id = $"rush_{++m.TradeSeq}", Good = d.Id, SystemId = at.Id, LeaderId = lead.Id, Started = w.Turn, History = { 1 } }; m.Rushes.Add(x);
        Put(w, x, lead, Math.Min(60, lead.Treasury.Credits * 2 / 5));
        foreach (var h in able.Where(h => h != lead && Part(h.Id + x.Id) < 0.4).OrderBy(h => h.Id, StringComparer.Ordinal).Take(5)) Put(w, x, h, Math.Min(30, h.Treasury.Credits / 6));
        w.WorldFlags.Add(NewFlag); w.WorldFlags.Add("rush_new:" + d.Id);
        w.Log($"{lead.Name} opened new diggings for {Resource.Label(d.Id)} at {at.Name}, and other houses followed the money in."); w.Tell("info", $"A rush has begun: {lead.Name} is digging for {Resource.Label(d.Id)} at {at.Name}, and shares in it are sold on the Exchange", "exchange:goods:" + d.Id);
    }
    private static void Put(World w, Rush x, House h, int hundreds)
    {
        if (hundreds <= 0) return; h.Treasury.Credits -= hundreds; x.Shares[h.Id] = x.Shares.GetValueOrDefault(h.Id) + hundreds / x.Worth; x.Paid[h.Id] = x.Paid.GetValueOrDefault(h.Id) + hundreds * Money.PerUnit;
    }

    private static void Year(World w, TradeRules t, Rush x, string mine)
    {
        var g = w.Market!.Goods.GetValueOrDefault(x.Good); if (g == null) { x.Ended = w.Turn; return; }
        foreach (var gone in x.Shares.Keys.Where(k => w.House(k) == null).ToList()) x.Shares.Remove(gone);
        double at = g.Price / Math.Max(0.01, g.Base); bool dear = at >= 1.12; double was = x.Worth;
        if (x.Started == w.Turn) return;
        bool nerve = Part($"{x.Id}:{w.Turn}:nerve") * 100 < BreakPct(x);
        if (dear && !nerve)
        {
            x.Worth = Math.Min(Most, x.Worth * (1.07 + 0.2 * Math.Clamp(at - 1, 0, 1))); x.History.Add(x.Worth);
            // the wise get out, and there are never many
            foreach (var h in x.Shares.Keys.Where(k => k != mine && k != x.LeaderId && x.Worth >= 1.35 && Part($"{k}:{x.Id}:{w.Turn}") < 0.18).ToList()) Sell(w, x, h);
            return;
        }
        x.Peak = was; x.Ended = w.Turn; x.Broke = was >= TooFar; x.Worth = was * (x.Broke ? AfterBreak : AfterEnd); x.History.Add(x.Worth);
        double myPart = x.Shares.GetValueOrDefault(mine); int myPaid = x.Paid.GetValueOrDefault(mine), back = Value(x, mine); string what = NameOf(w, x);
        foreach (var h in x.Shares.Keys.ToList()) if (w.House(h) is { } house) { long had = house.Treasury.Total; house.Treasury.AddCoin(Value(x, h)); Presentation.TurnStages.NoteSince(w, house, $"What your shares in {what} came to when it {(x.Broke ? "broke" : "ended")}", had); }
        x.Shares.Clear();
        if (!x.Broke)
        {
            w.Log($"{Cap(what)} came to a quiet end. Its shares were bought in at {(int)Math.Round(100 * x.Worth)} for every 100 they had been sold at.");
            if (myPart > 0) w.Tell("info", $"{Cap(what)} is over. Your shares, which cost you {Money.Exact(myPaid)} credits, were bought in for {Money.Exact(back)}", "exchange:goods:" + x.Good);
            return;
        }
        Break(w, x, what, was); w.WorldFlags.Add(BrokeFlag); if (myPart > 0) w.WorldFlags.Add(BrokeMineFlag);
        w.Tell("bad", $"{Cap(what)} has broken. Shares that stood at {(int)Math.Round(100 * was)} are worth {(int)Math.Round(100 * x.Worth)}{(myPart > 0 ? $": yours, which cost you {Money.Exact(myPaid)} credits, came to {Money.Exact(back)}" : "")}", "exchange:goods:" + x.Good);
    }

    /// <summary>What a break does: every share on the Exchange is sold into, and confidence with it; the house that led it had borrowed on it, and is ruined.</summary>
    private static void Break(World w, Rush x, string what, double peak)
    {
        var m = w.Market!; m.BrokeTurn = w.Turn; double hard = Math.Clamp((peak - 1) * 0.35, 0.12, 0.35);
        m.Confidence = Math.Max(0.6, m.Confidence - hard); foreach (var co in w.Companies) co.Flow -= co.Shares * hard;
        w.Log($"{Cap(what)} broke. Shares that had stood at {(int)Math.Round(100 * peak)} were offered at {(int)Math.Round(100 * x.Worth)}, and then not offered.");
        if (w.House(x.LeaderId) is not { } lead || World.Outsider(lead.Id)) return;
        int owed = Math.Max(20, x.Paid.GetValueOrDefault(lead.Id) / Money.PerUnit); lead.Treasury.Credits = Math.Min(lead.Treasury.Credits, lead.Treasury.Credits / 3); lead.Debt += owed; lead.LoanInstalment = Math.Max(lead.LoanInstalment, Math.Max(1, lead.Debt / 10)); lead.Legitimacy = Math.Max(0, lead.Legitimacy - 8);
        x.RuinedId = lead.Id; w.WorldFlags.Add(RuinFlag); Economy.HeadOf(w, lead)?.Flags.Add(RuinedChar);
        w.Log($"{lead.Name} had borrowed on its shares in {what}, and owed {Money.Credits(owed)} it could not find.");
    }
    /// <summary>What a break in these years takes off confidence, for the Exchange (<see cref="CompanySystem.ConfidenceTarget"/>).</summary>
    public static double Shaken(World w) => w.Market is { BrokeTurn: > 0 } m && w.Turn - m.BrokeTurn is >= 0 and < BrokeYears and var n ? (n == 0 ? 0.25 : 0.12) : 0;

    // ---- the player's part ----

    public static string? BuyRefusal(World w, string houseId, string id, int hundreds)
    {
        if (w.House(houseId) is not { } h || Find(w, id) is not { Runs: true } x) return "it is over";
        if (hundreds < StakeLeast) return $"no less than {Money.Credits(StakeLeast)}";
        if (x.Paid.GetValueOrDefault(houseId) + hundreds * Money.PerUnit > StakeMost * Money.PerUnit) return $"no house is sold more than {Money.Credits(StakeMost)} of it";
        if (SenateSystem.Embargoed(w, houseId)) return "the Senate's embargo closes the exchanges to you";
        return h.Treasury.Credits < hundreds ? $"needs {Money.Credits(hundreds)}" : null;
    }
    public static bool Buy(World w, string houseId, string id, int hundreds)
    {
        if (BuyRefusal(w, houseId, id, hundreds) != null) return false; Put(w, Find(w, id)!, w.House(houseId)!, hundreds);
        if (houseId == w.Protagonist?.HouseId) w.WorldFlags.Add(MineFlag); return true;
    }
    /// <summary>What a sale of all of a house's shares brings, less what the brokers keep, in single credits.</summary>
    public static int Fetch(Rush x, string houseId) => (int)((long)Value(x, houseId) * (100 - SaleCutPct) / 100);
    public static bool Sell(World w, Rush x, string houseId)
    {
        if (!x.Runs || x.Shares.GetValueOrDefault(houseId) <= 0 || w.House(houseId) is not { } h) return false; int got = Fetch(x, houseId), paid = x.Paid.GetValueOrDefault(houseId);
        h.Treasury.AddCoin(got); x.Shares.Remove(houseId); x.Paid.Remove(houseId);
        if (houseId == w.Protagonist?.HouseId) { w.WorldFlags.Remove(MineFlag); if (got > paid) w.WorldFlags.Add(MadeFlag); w.Log($"{h.Name} sold out of {NameOf(w, x)} for {Money.Exact(got)} credits, having put in {Money.Exact(paid)}."); }
        return true;
    }
    /// <summary>What the answer to a report does: puts hundreds into the newest rush, sells out of it, or warns the Exchange of it.</summary>
    public static void Act(World w, string act, int n)
    {
        if (w.Protagonist?.HouseId is not { } mine) return;
        if (act == "stake" && Newest(w) is { } x) Buy(w, mine, x.Id, Math.Min(n, w.House(mine)!.Treasury.Credits));
        else if (act == "sell") foreach (var y in Running(w).Where(y => y.Shares.GetValueOrDefault(mine) > 0).ToList()) Sell(w, y, mine);
        else if (act == "cargo" && Glut(w) is { Length: > 0 } good) w.House(mine)!.Treasury.Add(good, n);
        else if (act == "captain") ConvoySystem.First(w, mine);
        else if (act == "warn" && Newest(w) is { } z) z.Worth = Math.Max(1, z.Worth * 0.9);
    }
    /// <summary>The good there is the worst glut of, or "".</summary>
    public static string Glut(World w) => w.Market?.Goods.Values.Where(g => g.Works > 0 && w.HasFlag(GlutFlag + ":" + g.Id)).OrderBy(g => g.Price / Math.Max(0.01, g.Base)).ThenBy(g => g.Id, StringComparer.Ordinal).FirstOrDefault()?.Id ?? "";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
