using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What a peace between two houses may ask, by how the war stands (docs/PLAYTHROUGH.md 9: "Sue for peace" was instant, showed no
/// terms, and at five to nought paid a credit or nothing; a world could not be asked for). A war's score is what each battle did and three for a world
/// taken (<see cref="WarLedger.ScoreRule"/>). The side ahead may ask nothing, ask tribute by the lead, or, ahead by <see cref="WorldLead"/>,
/// name a world; the side behind may pay tribute or give a world to be let go. Read only, apart from <see cref="Conclude"/>.
/// </summary>
public static class HousePeace
{
    public const string White = "white", Tribute = "tribute", Cede = "world";
    /// <summary>A peace carried by a friend of both houses (docs/MILITARY.md, "Peace through a friend"; the economic player, round 5: "buying
    /// peace through Senate allies"): a house whose head thinks <see cref="MediatorFriend"/> or better of yours and
    /// <see cref="MediatorHeard"/> or better of the enemy's carries your peace to a house that will not hear of one, for its fee
    /// (<see cref="Fee"/>). Behind, you pay the tribute the score asks as well; level or ahead, it is a white peace. The term's
    /// <see cref="Term.HoldingId"/> is the house that carries it.</summary>
    public const string Mediated = "mediated";
    public const int MediatorFriend = 25, MediatorHeard = 10, FeePerHull = 15, FeeLeast = 50;
    /// <summary>What the friend asks for carrying the peace: the enemy's hulls in commission at <see cref="FeePerHull"/>, never under
    /// <see cref="FeeLeast"/>. The greater the house it must face down, the more it asks.</summary>
    public static int Fee(World w, string other) => Math.Max(FeeLeast, FleetSystem.StrengthOf(w, other) * FeePerHull);
    /// <summary>The house that would carry <paramref name="asker"/>'s peace to <paramref name="other"/>, or null: a house of the Reach at war
    /// with neither, whose head thinks <see cref="MediatorFriend"/> or better of the asker's head and <see cref="MediatorHeard"/> or better of
    /// the other's. The one the other thinks best of first.</summary>
    public static House? Mediator(World w, string asker, string other)
    {
        if (w.House(asker) is not { } a || Economy.HeadOf(w, a) is not { } askerHead || w.House(other) is not { } o) return null;
        return w.Houses.Values.Where(h => h.Id != asker && h.Id != other && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && !w.AtWar(h.Id, asker) && !w.AtWar(h.Id, other))
            .Select(h => (h, head: Economy.HeadOf(w, h))).Where(x => x.head is { Alive: true })
            .Select(x => (x.h, toYou: Opinion.Of(w, x.head, askerHead), toThem: Opinion.OfHouse(w, x.h, o)))
            .Where(x => x.toYou >= MediatorFriend && x.toThem >= MediatorHeard)
            .OrderByDescending(x => x.toThem).ThenBy(x => x.h.Id, StringComparer.Ordinal).Select(x => x.h).FirstOrDefault();
    }
    /// <summary>Ahead by this, a world may be asked for at the peace. (At <see cref="FleetSystem.CessionLead"/> one is given whatever the house behind would like.)</summary>
    public const int WorldLead = 5;
    /// <summary>What a house that has nothing in its treasury pays tribute in, in order, each at its market price.</summary>
    private static readonly string[] InLieu = { Resource.Materials, Resource.Helium3, Resource.RareEarths, Resource.Isotopes, Resource.Exotics };

    public sealed record Term(string Kind, string HoldingId, string Label, string What, bool Accepted, string Why);

    public static int TributeOwed(World w, FleetRules rules, string asker, string other) =>
        w.Wars.FirstOrDefault(x => x.Between(asker, other)) is { } war ? Math.Abs(war.Lead(asker)) * rules.TributePerScore : 0;

    /// <summary>What <paramref name="payer"/> could actually hand over of a tribute: credits first, then goods, each counted at what it
    /// is worth on the market this year (<see cref="Economy.WorthOf(World, string)"/>), not at a hundred credits a unit: a helium-3 at
    /// 775 pays 775 of what is owed (docs/PERSONA_PLAYTEST.md B5 and B12).</summary>
    /// <param name="spent">Credits paid out of the treasury first, in the same peace (a friend's fee for carrying it).</param>
    public static (int credits, List<(string good, int n)> goods, int unpaid) Payable(World w, string payer, int owed, int spent = 0)
    {
        var t = w.House(payer)?.Treasury; var goods = new List<(string, int)>(); if (t == null) return (0, goods, owed);
        int credits = Math.Clamp(t.Credits - spent, 0, owed), left = owed - credits;
        foreach (var g in InLieu)
        {
            if (left <= 0) break;
            double each = UnitWorth(w, g); int need = (int)Math.Ceiling(left / each - 1e-9), n = Math.Clamp(t.Get(g), 0, need);
            if (n <= 0) continue;
            goods.Add((g, n)); left = n >= need ? 0 : Math.Max(0, left - (int)Math.Round(n * each));
        }
        return (credits, goods, left);
    }
    /// <summary>What one unit of a good counts for in a tribute, in the books' hundreds: its market price this year.</summary>
    public static double UnitWorth(World w, string good) => Math.Max(0.01, Economy.WorthOf(w, good));
    /// <summary>What a tribute's goods are worth together, in the books' hundreds.</summary>
    public static double GoodsWorth(World w, IEnumerable<(string good, int n)> goods) => goods.Sum(g => g.n * UnitWorth(w, g.good));
    /// <summary>What is handed over, said: "300 credits and 1 helium-3 (worth 775 at this year's price)".</summary>
    private static string Paid(World w, (int credits, List<(string good, int n)> goods, int unpaid) p)
    {
        var parts = new[] { p.credits > 0 ? Money.Credits(p.credits) : "" }.Concat(p.goods.Select(g => g.n + " " + Resource.Label(g.good))).Where(x => x.Length > 0).ToList();
        string said = parts.Count <= 1 ? string.Join("", parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
        return said + (p.goods.Count > 0 ? $" ({(p.goods.Count == 1 ? "worth" : "the goods worth")} {Money.Show(GoodsWorth(w, p.goods))} at this year's {(p.goods.Count == 1 ? "price" : "prices")})" : "");
    }

    /// <summary>The worlds of <paramref name="loser"/> that could change hands at a peace: never the capital of the Reach, never its last.</summary>
    public static List<Holding> Cedable(World w, string loser)
    {
        var worlds = w.HoldingsOf(loser).Where(h => h.IsPlanet).ToList(); if (worlds.Count <= 1) return new();
        return worlds.Where(h => !(w.Galaxy is { Capital.Length: > 0 } g && g.Capital == h.SystemId)).OrderByDescending(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Why a house has no world to give at a peace, as it stands (the playtest of 2026-12, C6: "has only its last world" said of a
    /// house that had none left).</summary>
    public static string WhyNoWorld(World w, string houseId)
    {
        string them = w.House(houseId)?.Name ?? houseId; int worlds = w.HoldingsOf(houseId).Count(h => h.IsPlanet);
        return worlds == 0 ? them + " holds no world: there is none it can give" : worlds == 1 ? them + " has only its last world: there is none it can give" : them + "'s worlds are all at the capital, which is never given: there is none it can give";
    }

    /// <summary>Every peace <paramref name="asker"/> could put to <paramref name="other"/> now, with what each would do and whether it would be taken.</summary>
    public static List<Term> Terms(World w, FleetSystem fleets, FleetRules rules, string asker, string other)
    {
        var terms = new List<Term>(); var war = w.Wars.FirstOrDefault(x => x.Between(asker, other)); if (war == null) return terms;
        if (ThroneSystem.ForTheThrone(w, asker, other)) { terms.Add(new Term(White, "", "Peace", "", false, "a war for a throne is not ended by treaty: one of the two sits on it at the end")); return terms; }
        string them = w.House(other)?.Name ?? other; int lead = war.Lead(asker), mine = FleetSystem.StrengthOf(w, asker), theirs = FleetSystem.StrengthOf(w, other);
        bool suing = w.LivingCharacters().Any(c => c.HouseId == other && c.Flags.Contains(FleetSystem.SuingForPeaceFlag));
        // a house that has sent its terms hears a peace that pays them, but not one that asks nothing (docs/MILITARY.md, "A decided war ends")
        bool offering = w.LivingCharacters().Any(c => c.HouseId == other && c.Flags.Contains(FleetSystem.OfferingTermsFlag));
        bool listens = suing || offering || fleets.WouldAcceptPeace(w, other, asker);
        string why = fleets.DeafWhy(w, other, asker);   // the reason said (round 2, H-21)
        string deaf = $"{them} smells victory ({(why.Length > 0 ? why : $"{Counted.Hulls(theirs)} to your {mine}{(war.Lead(other) > 0 ? ", and ahead by " + war.Lead(other) : "")}")}): it will not hear of peace yet";
        // a war worn past the weariness threshold: the side ahead takes the price of a peace from the side behind, though it still asks
        // something for stopping (docs/MILITARY.md, "A decided war ends")
        bool weary = fleets.Weary(w, war);
        string deafPrice = deaf + $". A war wears both sides down, and from year {war.Since + rules.WarWearinessTurns} it will take its price for one";
        int owed = Math.Abs(lead) * rules.TributePerScore;
        if (lead >= 0)
        {
            terms.Add(new Term(White, "", lead > 0 ? "Peace, and ask nothing" : "A white peace", "Each side keeps what it holds, and no tribute is paid." + (lead > 0 ? " " + them + " will remember that you asked nothing." : ""), listens, listens ? "" : deaf));
            if (lead > 0)
            {
                var p = Payable(w, other, owed); string got = Paid(w, p);
                terms.Add(new Term(Tribute, "", $"Peace for tribute ({Money.Show(owed)})", p.unpaid == 0 ? $"Each side keeps what it holds, and {them} pays {got} in tribute ({lead} ahead × {Money.Show(rules.TributePerScore)})."
                    : $"Each side keeps what it holds, and {them} owes {Money.Show(owed)} ({lead} ahead × {Money.Show(rules.TributePerScore)}). " + (got.Length > 0 ? $"It can pay {got}; the other {Money.Show(p.unpaid)} it does not have." : "Its treasury is empty: it has nothing to pay with. Ask a world instead, or fight on."),
                    listens && got.Length > 0, !listens ? deaf : got.Length > 0 ? "" : them + " has nothing to pay with"));
            }
            var worlds = Cedable(w, other);
            bool beaten = lead >= FleetSystem.CessionLead || theirs <= mine;
            foreach (var h in worlds.Take(6))
                terms.Add(new Term(Cede, h.Id, "Peace for " + h.Name, $"{them} gives up {h.Name} ({Presentation.Census.Say(Presentation.Census.Citizens(w, h))} citizens) and the war ends.",
                    lead >= WorldLead && beaten && (listens || lead >= FleetSystem.CessionLead),
                    lead < WorldLead ? $"a world is asked for from {WorldLead} ahead; you are {lead} ahead ({WarLedger.ScoreRule})"
                    : !beaten ? $"{them} still has the stronger fleet ({Counted.Hulls(theirs)} to your {mine}) and will not give a world while it can hope to win one back: beat its fleet, or lead by {FleetSystem.CessionLead}" : listens || lead >= FleetSystem.CessionLead ? "" : deaf));
            if (worlds.Count == 0 && lead >= WorldLead) terms.Add(new Term(Cede, "", "Peace for a world", "", false, WhyNoWorld(w, other)));
        }
        else
        {
            var p = Payable(w, asker, owed); string got = Paid(w, p);
            terms.Add(new Term(White, "", "A white peace", "Each side keeps what it holds, and no tribute is paid.", suing, suing ? "" : $"{them} is ahead by {-lead}: it wants something for stopping"));
            terms.Add(new Term(Tribute, "", $"Peace, paying tribute ({Money.Show(owed)})", // the sum said once (the Fallen House playthrough, 2026-12-17: "you owe 1,500 (5 behind × 300) and pay 1,500 credits")
                p.unpaid == 0 ? $"Each side keeps what it holds, and you pay {got} in tribute ({-lead} behind × {Money.Show(rules.TributePerScore)})."
                : $"Each side keeps what it holds, and you owe {Money.Show(owed)} in tribute ({-lead} behind × {Money.Show(rules.TributePerScore)})" + (got.Length > 0 ? $": you can pay {got}, and the other {Money.Show(p.unpaid)} is let go." : ": the treasury is empty, and it is let go."),
                listens || weary, listens || weary ? "" : deafPrice));
            foreach (var h in Cedable(w, asker).OrderBy(h => h.Population).Take(4))
                terms.Add(new Term(Cede, h.Id, "Peace, giving up " + h.Name, $"You give {h.Name} ({Presentation.Census.Say(Presentation.Census.Citizens(w, h))} citizens) to {them} and the war ends. A house that smells victory will still take a world to stop.", true, ""));
        }
        // a house that will not hear of peace may hear it from a friend of both (the economic player, round 5: "buying peace through Senate allies")
        if (!listens && !(lead < 0 && weary))
        {
            var by = Mediator(w, asker, other); int fee = Fee(w, other); var purse = w.House(asker)?.Treasury;
            string peace = lead < 0 ? $"Each side keeps what it holds, and you owe {Money.Show(owed)} in tribute as well ({-lead} behind × {Money.Show(rules.TributePerScore)})." : "Each side keeps what it holds, and no tribute is paid.";
            terms.Add(by == null
                ? new Term(Mediated, "", "Peace through a friend", "", false, $"no house would carry your peace to {them}: it takes one at war with neither whose head thinks +{MediatorFriend} or better of you and +{MediatorHeard} or better of {them}'s")
                : new Term(Mediated, by.Id, $"Peace through {by.Name} ({Money.Show(fee)})", $"{by.Name}, whose head thinks well of both houses, carries your peace to {them}, and asks {Money.Credits(fee)} for it. {peace}",
                    purse != null && purse.Credits >= fee, purse != null && purse.Credits >= fee ? "" : $"{by.Name} asks {Money.Credits(fee)} to carry it, and the house has {Money.Held(purse ?? new Resources())}"));
        }
        // and every peace says what it does to the companies hired for the war (round 3, the Paradox player: "the peace dismissed both free
        // companies, and the confirm did not say it would")
        string go = CompaniesLeave(w, asker, other);
        return go.Length == 0 ? terms : terms.Select(t => t.What.Length > 0 ? t with { What = t.What + go } : t).ToList();
    }

    /// <summary>The free companies a peace between these two houses sends home, in a sentence (" The Grey Wake (yours) leaves at the peace,
    /// its war over."), or "": those hired by either house whose only war left that they were hired for is this one.</summary>
    public static string CompaniesLeave(World w, string asker, string other)
    {
        string? mine = w.Protagonist?.HouseId;
        var names = w.FreeCompanies.Values.Where(c => c.Term == 0 && (c.HiredBy == asker || c.HiredBy == other) && w.Fleets.ContainsKey(c.FleetId))
            .Where(c => { string foe = c.HiredBy == asker ? other : asker; var still = c.Against.Count == 0 ? w.EnemiesOf(c.HiredBy).ToList() : c.Against.Where(e => w.AtWar(c.HiredBy, e)).ToList(); return still.Count > 0 && still.All(e => e == foe); })
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .Select(c => $"{w.Fleets[c.FleetId].Name} ({(c.HiredBy == mine ? "yours" : (w.House(c.HiredBy)?.Name ?? c.HiredBy) + "'s")})").ToList();
        return names.Count == 0 ? "" : names.Count == 1 ? names[0].Contains("s (", StringComparison.Ordinal) ? $" {names[0]} leave at the peace, their war over." : $" {names[0]} leaves at the peace, its war over." : $" The free companies hired for this war leave at the peace: {SenateSystem.AndList(names)}.";
    }

    /// <summary>One payment a peace makes: who pays whom, in credits and goods, and what for ("tribute", "ventures sacked", "a blockade
    /// lifted"); a bill struck out of the peace (the beaten do not present bills) pays nothing and says so.</summary>
    public sealed record Payment(string From, string To, int Credits, List<(string good, int n)> Goods, string For, int Claimed, bool Struck);

    /// <summary>Every payment a peace on <paramref name="kind"/> will make, in the order it makes them (the war gamer's W-7: "the box said 'It
    /// pays 1,500 credits', and the treasury rose by 500"; the Paradox player: "two different 300s on one day"): the tribute of the terms,
    /// then the bills for blockades lifted and ventures sacked each way, as <see cref="VentureSystem.SettleClaims"/> will present them,
    /// from what each treasury will hold by then.</summary>
    /// <param name="carrier">For a peace through a friend (<see cref="Mediated"/>), the house that carries it.</param>
    public static List<Payment> Payments(World w, FleetRules rules, string asker, string other, string kind, string carrier = "")
    {
        var list = new List<Payment>(); var war = w.Wars.FirstOrDefault(x => x.Between(asker, other)); if (war == null) return list;
        int lead = war.Lead(asker); string ahead = lead >= 0 ? asker : other, behind = lead >= 0 ? other : asker;
        var cash = new Dictionary<string, int> { [asker] = w.House(asker)?.Treasury.Credits ?? 0, [other] = w.House(other)?.Treasury.Credits ?? 0 };
        int feePaid = 0;
        if (kind == Mediated && carrier.Length > 0)
        {
            feePaid = Fee(w, other); list.Add(new Payment(asker, carrier, feePaid, new(), "carrying the peace", feePaid, false)); cash[asker] -= feePaid;
            kind = lead < 0 ? Tribute : White;
        }
        if (kind == Tribute && lead != 0)
        {
            int owed = Math.Abs(lead) * rules.TributePerScore; var p = Payable(w, behind, owed, behind == asker ? feePaid : 0);
            if (p.credits > 0 || p.goods.Count > 0) { list.Add(new Payment(behind, ahead, p.credits, p.goods, "tribute", owed, false)); cash[behind] -= p.credits; cash[ahead] += p.credits; }
        }
        var claims = new Dictionary<(string, string), int>
        {
            [(war.HouseA, war.HouseB)] = w.Counter(VentureSystem.ClaimKey(war.HouseA, war.HouseB)),
            [(war.HouseB, war.HouseA)] = w.Counter(VentureSystem.ClaimKey(war.HouseB, war.HouseA)),
        };
        var siege = new Dictionary<(string, string), int>
        {
            [(war.HouseA, war.HouseB)] = w.Counter(VentureSystem.BlockadeKey(war.HouseA, war.HouseB)),
            [(war.HouseB, war.HouseA)] = w.Counter(VentureSystem.BlockadeKey(war.HouseB, war.HouseA)),
        };
        foreach (var s in w.Sieges.Values.Where(s => war.Involves(s.BesiegerId) && war.Involves(w.Holding(s.HoldingId)?.OwnerId ?? "")))
        {
            var world = w.Holding(s.HoldingId); if (world == null || s.Turns <= 0 || world.OwnerId == s.BesiegerId) continue;
            var key = (world.OwnerId, s.BesiegerId); int bill = VentureSystem.SiegeClaimATurn * s.Turns;
            claims[key] = claims.GetValueOrDefault(key) + bill; siege[key] = siege.GetValueOrDefault(key) + bill;
        }
        foreach (var (x, y) in new[] { (war.HouseA, war.HouseB), (war.HouseB, war.HouseA) })
        {
            int claim = claims.GetValueOrDefault((x, y)); if (claim <= 0) continue;
            string why = VentureSystem.ClaimFor(claim, siege.GetValueOrDefault((x, y)));
            if (VentureSystem.Beaten(war, x)) { list.Add(new Payment(y, x, 0, new(), why, claim, true)); continue; }
            int pay = Math.Min(claim, Math.Max(0, cash[y])); cash[y] -= pay; cash[x] += pay;
            list.Add(new Payment(y, x, pay, new(), why, claim, false));
        }
        return list;
    }

    /// <summary>The payments of a peace in lines, from the viewer's side, and what they come to for the viewer's treasury: "You pay House
    /// Thalen 300 credits for the ventures sacked in the war"; "Net: +300 credits and 8 materials".</summary>
    public static (List<string> Lines, string Net) PaymentsSay(World w, string viewer, List<Payment> pays)
    {
        string Nm(string id) => id == viewer ? "you" : w.House(id)?.Name ?? id;
        string Goods(List<(string good, int n)> g) => string.Join(" and ", g.Select(x => x.n + " " + Resource.Label(x.good)));
        var lines = new List<string>(); int net = 0; var goods = new Dictionary<string, int>();
        foreach (var p in pays)
        {
            string from = Nm(p.From), to = Nm(p.To); string pays_ = p.From == viewer ? "pay" : "pays";
            if (p.Struck) { lines.Add($"{Cap(to)}{(p.To == viewer ? "r" : "'s")} bill of {Money.Credits(p.Claimed)} for {p.For} is struck out: the beaten do not present bills"); continue; }
            string what = string.Join(" and ", new[] { p.Credits > 0 ? Money.Credits(p.Credits) : "", Goods(p.Goods) }.Where(x => x.Length > 0));
            if (what.Length == 0) what = "nothing";
            string of = p.For == "tribute" ? (p.Credits + (int)Math.Round(GoodsWorth(w, p.Goods)) < p.Claimed ? $", of {Money.Show(p.Claimed)} owed" : "") : p.Credits < p.Claimed ? $", of {Money.Show(p.Claimed)} claimed" : "";
            lines.Add($"{Cap(from)} {pays_} {to} {what} {(p.For == "tribute" ? "in tribute" : "for " + p.For)}{of}");
            int sign = p.To == viewer ? 1 : p.From == viewer ? -1 : 0;
            net += sign * p.Credits; foreach (var (g, n) in p.Goods) goods[g] = goods.GetValueOrDefault(g) + sign * n;
        }
        var parts = new List<string> { (net > 0 ? "+" : net < 0 ? "−" : "") + Money.Credits(Math.Abs(net)) };
        parts.AddRange(goods.Where(g => g.Value != 0).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Value > 0 ? "+" : "−") + Math.Abs(g.Value) + " " + Resource.Label(g.Key)));
        return (lines, lines.Count == 0 ? "" : "Net to your treasury: " + string.Join(", ", parts));
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Make the peace on the term named. The caller has checked it would be taken.</summary>
    public static void Conclude(World w, FleetSystem fleets, FleetRules rules, string asker, string other, string kind, string holdingId)
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(asker, other)); if (war == null) return;
        int lead = war.Lead(asker); string ahead = lead >= 0 ? asker : other, behind = lead >= 0 ? other : asker;
        string an = w.House(ahead)?.Name ?? ahead, bn = w.House(behind)?.Name ?? behind;
        var carrier = kind == Mediated ? w.House(holdingId) : null;
        if (kind == Mediated)
        {
            if (carrier != null && w.House(asker) is { } payer)
            {
                int fee = Fee(w, other); payer.Treasury.Add(Resource.Credits, -fee); carrier.Treasury.Add(Resource.Credits, fee);
                w.Log($"{carrier.Name} carried the peace of {payer.Name} to {w.House(other)?.Name ?? other}, for {Money.Credits(fee)}.");
            }
            kind = lead < 0 ? Tribute : White;
        }
        if (kind == Tribute && lead != 0)
        {
            int owed = Math.Abs(lead) * rules.TributePerScore; var p = Payable(w, behind, owed);
            var from = w.House(behind)!.Treasury; var to = w.House(ahead)!.Treasury;
            from.Add(Resource.Credits, -p.credits); to.Add(Resource.Credits, p.credits);
            foreach (var (g, n) in p.goods) { from.Add(g, -n); to.Add(g, n); }
            string got = Paid(w, p);
            w.Log(got.Length > 0 ? $"By the terms of the peace, {bn} paid {an} {got} in tribute{(p.unpaid > 0 ? $" ({Money.Show(p.unpaid)} more was owed and could not be found)" : "")}." : $"By the terms of the peace {bn} owed {an} {Money.Show(owed)} in tribute, and had nothing to pay it with.");
        }
        else if (kind == Cede && w.Holding(holdingId) is { } h && h.OwnerId == behind) fleets.CedeWorld(w, h, behind, ahead);
        string worldName = kind == Cede ? w.Holding(holdingId)?.Name ?? "a world" : "";
        war.Terms = kind; war.TermsBy = ahead;   // the terms are the side ahead's to set (round 2, H-16)
        fleets.MakePeaceTold(w, asker, other, terms: false);
        // the peace taken, said in a line, with the truce it makes (the economic player's E-log VI: "the house that had just declared war
        // took it without a word"; round 1, D-23)
        string taken = $"{w.House(other)?.Name ?? other} takes {(carrier != null ? $"the peace {carrier.Name} carried{(kind == Tribute ? ", for tribute" : "")}" : kind == White ? (lead > 0 ? "the peace, and that you asked nothing" : "the white peace") : kind == Tribute ? "the peace for tribute" : "the peace for " + worldName)}. A truce binds both houses until year {w.Turn + FleetSystem.TruceYears}.";
        // the chronicle's line in the third person and the past: the house that asked by name, not "you" (round 4)
        string what = carrier != null ? $"the peace {carrier.Name} carried{(kind == Tribute ? ", for tribute" : "")}" : kind == White ? (lead > 0 ? $"the peace, and {w.House(asker)?.Name ?? asker} asked nothing for it" : "the white peace") : kind == Tribute ? "the peace for tribute" : "the peace for " + worldName;
        w.Log($"{w.House(other)?.Name ?? other} took {what}. A truce bound both houses until year {w.Turn + FleetSystem.TruceYears}.");
        if (w.Protagonist?.HouseId is { } me && (asker == me || other == me)) w.Tell("info", taken, "military", other);
        if (kind == White && lead > 0)   // mercy is remembered by the house that was spared
            if (w.House(asker) is { } ah && Economy.HeadOf(w, ah) is { } head)
                foreach (var c in w.LivingCharacters().Where(c => c.HouseId == other))
                { RegardBook.Move(w, c.Id, head.Id, 5, RegardBook.Peace); }
    }
}
