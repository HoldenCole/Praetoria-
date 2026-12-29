using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What a choice on a report will cost and give, and what a greyed one lacks, in words (docs/PLAYTHROUGH.md 8: every one of five
/// players said a report's choices were blind: no cost before, "requirements not met" with no requirement, no outcome after).
/// Read only. It describes what touches the player and the player's house; what a choice does to others stays in the story.
/// </summary>
public static class ChoiceStakes
{
    private static string Signed(int n) => (n > 0 ? "+" : "−") + Math.Abs(n);
    /// <summary>What a change to a figure held between <paramref name="lo"/> and <paramref name="hi"/> will really move it by, and the chip's
    /// figure: "−12", or "−7, all you have" where there is only 7 to take, or "+3, to the most" where it would pass the top.</summary>
    /// <summary>The kind of a chip for what one person thinks of another, neither of them the player: "regard_of:{whom}".</summary>
    public const string RegardOf = "regard_of:";

    /// <summary>A good the choice gives or takes, as far as the stores let it be taken: "−2 exotics", or "exotics 0, none to take" where
    /// the house holds none (round 4, the newcomer, I11: "−2 exotics" on a card, and nothing taken, for none were held).</summary>
    public static string GoodSays(string k, int delta, int held)
    {
        if (delta < 0 && held < -delta) return Resource.Label(k) + " " + Capped(delta, Math.Max(0, held), 0, int.MaxValue).figure;
        return (delta > 0 ? "+" : "−") + Money.Of(k, Math.Abs(delta)) + " " + Resource.Label(k, delta);
    }
    public static (int by, string figure) Capped(int delta, int now, int lo, int hi)
    {
        int by = Math.Clamp(now + delta, lo, hi) - now;
        if (by == delta) return (by, Signed(delta));
        if (by == 0) return (0, delta < 0 ? "0, none to take" : "0, at the most already");
        return (by, Signed(by) + (delta < 0 ? ", all you have" : ", to the most"));
    }
    private const string EstatePrefix = "estate_offset:";

    /// <summary>An effect the chips once left out, as an item: a year's standing at the academy and the standard's edge in its war game, a
    /// courtship's favour and the family's yes, a suit begun, one taken into the household, a sworn bond, a trait. Null where it moves
    /// nothing the player would see, or is not about the player.</summary>
    private static StakeItem? Unshown(IEffect e, EvalContext ctx, Character player)
    {
        var w = ctx.World;
        switch (e)
        {
            case AdjustCounterEffect st when st.Delta != 0 && st.Key == AcademySystem.StandingKey && w.Academy != null:
            {
                int now = w.Counter(st.Key);
                return new StakeItem("standing", "laurels", st.Delta, Signed(st.Delta), $"Standing in the year {Signed(st.Delta)}", st.Delta > 0, Counted.Figure(now), Counted.Figure(now + st.Delta));
            }
            case AdjustCounterEffect edge when edge.Delta != 0 && edge.Key == AcademySystem.EdgeKey && w.Academy != null:
                return new StakeItem("edge", "crossed-sabres", edge.Delta, Signed(edge.Delta), $"Your standard {Signed(edge.Delta)} in the next war game", edge.Delta > 0);
            case AdjustCounterEffect realm when RealmItem(realm.Key, w.Counter(realm.Key), realm.Delta) is { } item:
                return item;
            case CourtshipEffect co:
            {
                string? target = co.Role.Length > 0 ? ctx.Actor(co.Role)?.Id : null;
                var c = w.Courtships.Where(c => !c.Incoming && !c.Betrothed && (target != null ? c.TargetId == target : c.SuitorId == w.ProtagonistId)).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
                if (c == null || w.Char(c.TargetId) is not { } t) return null;
                var bits = new List<string>();
                if (co.Favour != 0 && !CourtshipSystem.IsChildMatch(w, c)) bits.Add($"{Events.TextRenderer.First(t.Name)}'s favour {Signed(co.Favour)}");
                if (co.Consent != 0) bits.Add($"the family's yes {Signed(co.Consent)}");
                if (co.Rival != 0 && c.RivalId.Length > 0) bits.Add($"the rival's suit {Signed(co.Rival)}");
                if (bits.Count == 0) return null;
                int net = (CourtshipSystem.IsChildMatch(w, c) ? 0 : co.Favour) + co.Consent - (c.RivalId.Length > 0 ? co.Rival : 0);
                return new StakeItem("courtship", "marriage", net, Signed(net), "The suit for " + t.Name + ": " + string.Join(", ", bits), net >= 0, PersonId: t.Id);
            }
            case BeginCourtshipEffect bc when ctx.Actor(bc.Suitor) is { } s && ctx.Actor(bc.Target) is { } t:
            {
                var head = w.House(s.HouseId) is { } h ? Economy.HeadOf(w, h) : null;
                string? no = CourtshipSystem.BeginRefusal(w, head, s, t);
                return no == null
                    ? new StakeItem("suit", "marriage", bc.Favour, "A suit", $"A suit begins: {(s.Id == player.Id ? "yours" : s.Name + "'s")} for {t.Name}, {Events.TextRenderer.First(t.Name)}'s favour {Signed(bc.Favour)} from the first", true, PersonId: t.Id)
                    : new StakeItem("suit", "marriage", 0, "No suit", "No suit can begin: " + no, false, PersonId: t.Id);
            }
            case TakeInEffect ti when ctx.Actor(ti.Role) is { Alive: true } c && c.HouseId != player.HouseId:
            {
                string? no = HouseholdSystem.HardRefusal(w, player, c);
                return no == null
                    ? new StakeItem("household", "family-house", 0, "Joins", $"{c.Name} joins your household", true, PersonId: c.Id)
                    : new StakeItem("household", "family-house", 0, "Stays", $"{c.Name} will not come: {no}", false, PersonId: c.Id);
            }
            case AddBondEffect b when b.Bond == BondType.Sworn && ctx.Binding.TryGet(b.From, out var f) && ctx.Binding.TryGet(b.To, out var to) && (f == player.Id || to == player.Id)
                && w.Char(f == player.Id ? to : f) is { } other:
                return new StakeItem("bond", "shaking-hands", 0, "Sworn", $"A sworn bond with {other.Name}, for life", true, PersonId: other.Id);
            case AddTraitEffect tr when ctx.Actor(tr.Role) is { } who && who.Id == player.Id && !who.NatureTraits.Contains(tr.Trait) && !who.AptitudeTraits.Contains(tr.Trait):
            {
                string called = ctx.Content == null ? tr.Trait : Conduct.Name(ctx.Content, tr.Trait);
                return new StakeItem("trait", "sigil", 0, called, $"You become {(tr.Trait == "Schemer" ? "a schemer" : Counted.Lower(called))}, and stay so", !IllTraits.Contains(tr.Trait));
            }
        }
        return null;
    }
    private static readonly HashSet<string> IllTraits = new(StringComparer.Ordinal) { "Cruel", "Ruthless", "Paranoid", "Wrathful", "Greedy", "Craven", "Deceitful", "Arrogant", "Reckless" };
    internal const string GoodwillKey = "goodwill", UnrestKey = "unrest", CorruptionKey = "corruption";
    /// <summary>The realm's three slow counters, in the order a result names them.</summary>
    internal static readonly string[] RealmKeys = { GoodwillKey, UnrestKey, CorruptionKey };
    /// <summary>A realm counter moved from <paramref name="was"/> by <paramref name="delta"/>: the same chip a choice shows before it, so the
    /// promise and what came of it read alike (the playthrough of 2026-12-18: "+2 goodwill" on the choice, only the credits after it).</summary>
    /// <summary>What an answer does to a nation's regard for the Reach, as it will be booked (no further than +100 or −100); null where it does nothing.</summary>
    internal static StakeItem? NationItem(World w, Data.ContentDatabase? content, string id, int delta)
    {
        if (w.Nations.FirstOrDefault(n => n.Id == id && !n.Fallen) is not { } n) return null;
        int after = Math.Clamp(n.Disposition + delta, -100, 100), moved = after - n.Disposition; if (moved == 0) return null;
        return NationMoved(content, id, n.Disposition, after);
    }
    internal static StakeItem NationMoved(Data.ContentDatabase? content, string id, int was, int now) =>
        new("nation:" + id, "shaking-hands", now - was, Signed(now - was), (content?.Nations.Def(id)?.Name ?? "A nation beyond the Reach") + " thinks " + (now > was ? "better" : "worse") + " of the Reach", now > was, Counted.Figure(was), Counted.Figure(now));
    internal static StakeItem? RealmItem(string key, int was, int delta)
    {
        if (delta == 0 || RealmSays(key, was, delta) is not { } says) return null;
        int now = Math.Max(0, was), after = Math.Max(0, now + delta);
        bool good = key == GoodwillKey ? delta > 0 : delta < 0;
        return new StakeItem(key, key == GoodwillKey ? "three-friends" : key == UnrestKey ? "crisis" : "scales", delta, Signed(delta), says, good, Counted.Figure(now), Counted.Figure(after));
    }
    /// <summary>The realm's three slow counters, which the crisis pool and the auditors read (content/crises): what a change
    /// to one means, with the line it is near; null for any other counter.</summary>
    private static string? RealmSays(string key, int now, int delta)
    {
        int after = Math.Max(0, Math.Max(0, now) + delta);
        return key switch
        {
            GoodwillKey => delta > 0 ? $"Goodwill of the commons {Signed(delta)}: banked against the day the worlds rise" : $"Goodwill of the commons {Signed(delta)}: less banked against the day the worlds rise",
            UnrestKey => delta < 0 ? $"Unrest in the Reach {Signed(delta)}" : after >= RisingAt ? $"Unrest in the Reach {Signed(delta)}: enough for the worlds to rise" : $"Unrest in the Reach {Signed(delta)}: at {RisingAt} the worlds can rise",
            CorruptionKey => delta > 0 ? $"Corruption {Signed(delta)}: a trail an auditor can follow" : $"Corruption {Signed(delta)}: less for an auditor to find",
            _ => null,
        };
    }
    /// <summary>The unrest at which a Local Revolt may break out (content/crises/human_crises.json, its gate).</summary>
    public const int RisingAt = 5;

    /// <summary>What a deed that counts in the war does: the score of the house's war, by name, or that there is no war to count it in.</summary>
    private static string WarScoreSays(World w, string houseId, int delta)
    {
        var wars = w.Wars.Where(x => x.Involves(houseId)).ToList();
        if (wars.Count == 0) return "it would count in a war, and the house is at war with nobody";
        string with = wars.Count == 1 ? "the war with " + (w.House(wars[0].Other(houseId))?.Name ?? "the enemy") : $"each of the house's {Counted.Word(wars.Count)} wars";
        return $"war score {Signed(delta)} in {with}";
    }
    private static string Op(CompareOp op) => op.ToString().ToLowerInvariant() switch { "gte" or "ge" => "at least", "gt" => "more than", "lte" or "le" => "at most", "lt" => "less than", "eq" => "exactly", "neq" or "ne" => "not", _ => "at least" };

    /// <summary>"+10 percent power in battle, and twice the risk of dying in it": what leading from the front does, by the fleet rules.</summary>
    private static string FrontSays(EvalContext ctx)
    {
        var rules = ctx.Content?.Fleets ?? Systems.FleetRules.Default;
        return $"+{(int)Math.Round(rules.FrontBonus * 100)} percent power in battle, and {Times(rules.FrontDeathMult)} the risk of dying in it";
    }
    private static string Times(double m) => m == 2 ? "twice" : m == 3 ? "three times" : m == 1.5 ? "half again" : Fig(m) + " times";
    private static string Fig(double m) => m.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>What the choice does to the player's house and person, as far as its effects say: "−5 materials · −200 credits · legitimacy +2".</summary>
    public static string Of(Choice choice, EvalContext ctx, Character player)
    {
        var parts = new List<string>(); var sums = new Dictionary<string, int>(); int legit = 0, stress = 0;
        bool Mine(string role) => ctx.Actor(role) is { } a && a.HouseId == player.HouseId;
        bool Me(string role) => ctx.Actor(role)?.Id == player.Id;
        foreach (var e in choice.Effects)
            switch (e)
            {
                case AdjustResourceEffect r when Mine(r.Role): sums[r.ResourceKey] = sums.GetValueOrDefault(r.ResourceKey) + r.Delta; break;
                case ReturnTheftEffect rt when Mine(rt.Role): sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) + rt.Sum(ctx); break;   // the sum kept, to the credit (J-12)
                case LendEffect le when le.Borrower(ctx) is { } to: sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) - le.Amount; parts.Add($"a loan to {to.Name}, repaid with interest at {le.RatePct} in the hundred"); break;   // J-05
                case SellAtMarketEffect sm when Mine(sm.Role): { long got = sm.ProceedsExact(ctx); sums[sm.ResourceKey] = sums.GetValueOrDefault(sm.ResourceKey) - sm.Units; sums[Resource.Coin] = sums.GetValueOrDefault(Resource.Coin) + (int)got; break; }   // the Exchange pays to the single credit
                case SellVenturesEffect sv when Mine(sv.Role): { sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) + sv.Price(ctx); parts.Add(sv.Says(ctx)); break; }   // the ventures that pass and their worth, against the sum (round 1, K-15)
                case AdjustLegitimacyEffect l when Mine(l.Role): legit += l.Delta; break;
                case AdjustNationEffect na when NationItem(ctx.World, ctx.Content, na.NationId, na.Delta) is { } of: parts.Add(of.Words); break;
                case AdjustStressEffect s when Me(s.Role): stress += s.Delta; break;
                case AdjustSkillEffect k when Me(k.Role) && k.Delta != 0: parts.Add(k.Skill.Replace('_', ' ') + " " + Signed(k.Delta)); break;
                case AdjustRelationshipEffect a when ctx.Binding.TryGet(a.To, out var to) && to == player.Id && ctx.Binding.TryGet(a.From, out var from) && from != player.Id && ctx.World.Char(from) is { } who && a.Delta != 0:
                    parts.Add(who.Name + " thinks " + (a.Delta > 0 ? "better" : "worse") + " of you (" + Signed(a.Delta) + ")"); break;
                case AdvanceCareerEffect c when Me(c.Role): parts.Add("a step up in the service"); break;
                case DeclareWarEffect: parts.Add("war"); break;
                case MakePeaceEffect: parts.Add("peace"); break;
                case PeaceTermsEffect pt when ctx.Actor(pt.Role) is { } foe && ctx.World.Wars.FirstOrDefault(x => x.Between(player.HouseId, foe.HouseId)) is { } war:
                {
                    int lead = war.Lead(player.HouseId); var rules = ctx.Content?.Fleets ?? Systems.FleetRules.Default; string them = ctx.World.House(foe.HouseId)?.Name ?? foe.HouseId;
                    if (pt.Kind == Systems.HousePeace.Tribute && lead != 0)
                    {
                        var p = Systems.HousePeace.Payable(ctx.World, lead > 0 ? foe.HouseId : player.HouseId, Math.Abs(lead) * rules.TributePerScore);
                        sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) + (lead > 0 ? p.credits : -p.credits);
                        foreach (var (g, n) in p.goods) sums[g] = sums.GetValueOrDefault(g) + (lead > 0 ? n : -n);
                        parts.Add(p.unpaid > 0 ? $"peace ({Money.Show(Math.Abs(lead) * rules.TributePerScore)} is owed by the score; {Money.Show(p.unpaid)} of it {(lead > 0 ? them + " does not have" : "you do not have")})" : "peace");
                    }
                    else if (pt.Kind == Systems.HousePeace.Cede && pt.World(ctx) is { } h) parts.Add(lead >= 0 ? $"peace, and {h.Name} ({Census.Say(Census.Citizens(ctx.World, h))} citizens) is yours" : $"peace, and {h.Name} is theirs");
                    else parts.Add(lead > 0 && pt.Kind == Systems.HousePeace.White ? "peace, nothing asked: " + them + " will remember it" : "peace, each side keeping what it holds");
                    break;
                }
                case TakeAimEffect ta: parts.Add($"your aim until it is met: {char.ToLowerInvariant(AimPayoff.TitleOf(ta.Aim)[0])}{AimPayoff.TitleOf(ta.Aim)[1..]}, for {AimPayoff.GainSays(ta.Aim)} every year"); break;
                case GrantClaimEffect g when Mine(g.Role): parts.Add("a claim to a higher rank"); break;
                // what an estate thinks of the player's house, and the Reach's trust in its magistrates: counters, but ones the player
                // watches on the Laws screen and the ladder's panel, so a choice that moves them says so (docs/events/war.md and votes.md)
                case AdjustCounterEffect cnt when cnt.Delta != 0 && cnt.Key.StartsWith(EstatePrefix, StringComparison.Ordinal):
                {
                    string id = cnt.Key[EstatePrefix.Length..]; string name = ctx.Content?.Policies.Estates.FirstOrDefault(x => x.Id == id)?.Name ?? id.Replace('_', ' ');
                    parts.Add((name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name[4..] : name) + " " + Signed(cnt.Delta)); break;
                }
                case AdjustCounterEffect trust when trust.Delta != 0 && trust.Key == Systems.LadderSystem.TrustKey: parts.Add("trust in the magistrates " + Signed(trust.Delta)); break;
                case AdjustCounterEffect score when score.Delta != 0 && score.Key == AdjustCounterEffect.WarScoreKey: parts.Add(WarScoreSays(ctx.World, player.HouseId, score.Delta)); break;
                case CapitalTermsEffect cap when CapitalSays(ctx.World, cap.Terms) is { Length: > 0 } csays: parts.Add(csays); break;
                case ReadinessEffect rd when ctx.Actor(rd.Role) is { } whose && ReadinessEffect.Of(ctx.World, whose.HouseId).Count > 0: parts.Add(ReadySays(ctx.World, whose, rd.Delta)); break;
                case UpheavalEffect up when Systems.Upheaval.Says(ctx.World, up.Act, up.N, up.Who(ctx), up.Other(ctx)) is { } us: parts.Add(us.Words[..1].ToLowerInvariant() + us.Words[1..]); break;
                case HullComesOverEffect hc when ctx.Actor(hc.Role) is { } from && HullComesOverEffect.Way(ctx.World, from.HouseId) is { } way: parts.Add($"a ship joins {way.To.Name}"); break;
                case RuseEffect re when Systems.Ruses.Told(ctx.World) is { Over: 0 }: parts.Add(re.Drop ? "the ruse is given up" : RuseSays(re)); break;
                case SiegeClockEffect sc when Systems.SiegeScenes.Moves(ctx.World, sc.Years) is not 0 and var sy: parts.Add(SiegeSays(ctx.World, sy)); break;
                case RoadEffect road when road.Says(ctx) is { words.Length: > 0 } rs: parts.Add(rs.words); break;
                case UnlitEffect dark when dark.Says(ctx) is { words.Length: > 0 } us: parts.Add(us.words); break;
                case LawEffect law when law.Says(ctx) is { words.Length: > 0 } kept: parts.Add(kept.words); break;
                case RushEffect rush when rush.Says(ctx) is { words.Length: > 0 } rus: parts.Add(rus.words); break;
                case DeedEffect de when de.Of(ctx) is { } deed:
                    if (deed.Credits != 0) sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) - deed.Credits; if (deed.Manpower != 0) sums[Resource.Manpower] = sums.GetValueOrDefault(Resource.Manpower) - deed.Manpower;
                    if (deed.Influence > 0) parts.Add($"{deed.Influence} influence spent"); if (deed.Words.Length > 0) parts.Add(deed.Words); break;
                case LoadTorpedoesEffect tubes when Me(tubes.Role) && LoadTorpedoesEffect.Loads(ctx.World, player.HouseId).Count is > 0 and var n: parts.Add($"torpedoes loaded in {Counted.Fleets(n)}"); break;
                case KillEffect kill when kill.By != "age" && ctx.Actor(kill.Role) is { } dead && dead.Id != player.Id: parts.Add(dead.Name + " is killed"); break;
                case CaughtEffect ce when ce.LeavePost && ctx.Actor(ce.Role) is { } gone && gone.Id != player.Id: parts.Add(gone.Name + " leaves your service"); break;
                case LeaveHouseEffect lh when ctx.Actor(lh.Role) is { } off: parts.Add(off.Name + " leaves the house"); break;
                case SetCharFlagEffect front when front.Value && front.Flag == Systems.FleetSystem.FrontFlag && Me(front.Role): parts.Add(FrontSays(ctx)); break;
                case AdjustCounterEffect or CourtshipEffect or BeginCourtshipEffect or TakeInEffect or AddBondEffect or AddTraitEffect when Unshown(e, ctx, player) is { } shown: parts.Add(Counted.Lower(shown.Words)); break;
            }
        // credits in hundreds and in single credits are said as one sum (docs/MONEY.md): "−614 credits", not "−600 credits · −14 credits"
        long creditsExact = (long)sums.GetValueOrDefault(Resource.Credits) * Money.PerUnit + sums.GetValueOrDefault(Resource.Coin);
        var held = ctx.World.House(player.HouseId)?.Treasury;
        var money = Resource.All.Where(k => k != Resource.Credits && sums.GetValueOrDefault(k) != 0).Select(k => GoodSays(k, sums[k], held?.Get(k) ?? 0)).ToList();
        if (creditsExact != 0) money.Insert(0, (creditsExact > 0 ? "+" : "−") + Money.Coin(Math.Abs(creditsExact)));
        if (legit != 0) money.Add("legitimacy " + Capped(legit, ctx.World.House(player.HouseId)?.Legitimacy ?? 0, 0, 100).figure);
        if (stress != 0) money.Add("strain " + Capped(stress, player.Stress, 0, 100).figure);
        return string.Join(" · ", money.Concat(parts));
    }

    private static string CapitalSays(World w, string terms)
    {
        int n = Systems.CapitalFall.Against(w).Count; if (n == 0 || terms == Systems.CapitalFall.Hold) return "";
        string houses = n == 1 ? "The house that spoke against you" : $"The {Counted.Word(n)} houses that spoke against you";
        return terms == Systems.CapitalFall.Give ? $"{houses} {(n == 1 ? "thinks" : "think")} better of you (+{Systems.CapitalFall.GivenBack})" : $"{houses} {(n == 1 ? "thinks" : "think")} worse of you (−{Systems.CapitalFall.KeptLoses}), and the strongest may go to war at the year’s end";
    }
    /// <summary>A siege's clock moved, as a chip: "−1 year", from 1 of 4 spent to 2 of 4.</summary>
    internal static StakeItem SiegeItem(World w, Siege s, int was, int now)
    {
        int d = now - was; string left = (d > 0 ? "−" : "+") + Math.Abs(d) + (Math.Abs(d) == 1 ? " year" : " years");
        return new StakeItem("siege", "siege", d, left, SiegeSays(w, d), d > 0, $"{was} of {s.Required}", $"{now} of {s.Required}");
    }
    private static string ReadySays(World w, Character whose, int d) => $"the readiness of {(whose.HouseId == w.Protagonist?.HouseId ? "your fleets" : w.House(whose.HouseId)?.Name ?? "their fleets")} {Signed(d)}";
    private static string RuseSays(RuseEffect r) => string.Join(", ", new[] { r.Works != 0 ? $"the chance that the ruse works {Signed(r.Works)} in 100" : "", r.Traced != 0 ? $"that it is traced to you {Signed(r.Traced)} in 100" : "" }.Where(x => x.Length > 0));
    private static string SiegeSays(World w, int d) => $"The siege of {w.Holding(Systems.SiegeScenes.Pressed(w)?.HoldingId ?? "")?.Name ?? "the world"} will be {(d == 1 || d == -1 ? "a year" : Counted.Years(Math.Abs(d)))} {(d > 0 ? "shorter" : "longer")}";

    /// <summary>What the choice does to the player's house and person as items, one to a chip on the event window and a line in its
    /// tooltip (docs/VISUAL_SYSTEM.md 6, "What this needs from Core"): the same effects <see cref="Of"/> puts in words, each with its kind,
    /// its icon, its signed amount and the figure a chip shows, whether it is good for you, what it stands at now and after, and the
    /// person it is about. The client draws from these and never parses the words.</summary>
    public static IReadOnlyList<StakeItem> Items(Choice choice, EvalContext ctx, Character player)
    {
        var items = new List<StakeItem>(); var sums = new Dictionary<string, int>(); int legit = 0, stress = 0;
        var house = ctx.World.House(player.HouseId);
        bool Mine(string role) => ctx.Actor(role) is { } a && a.HouseId == player.HouseId;
        bool Me(string role) => ctx.Actor(role)?.Id == player.Id;
        var skills = new List<StakeItem>(); var regard = new List<StakeItem>(); var other = new List<StakeItem>();
        foreach (var e in choice.Effects)
            switch (e)
            {
                case AdjustResourceEffect r when Mine(r.Role): sums[r.ResourceKey] = sums.GetValueOrDefault(r.ResourceKey) + r.Delta; break;
                case ReturnTheftEffect rt when Mine(rt.Role): sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) + rt.Sum(ctx); break;   // the sum kept, to the credit (J-12)
                case LendEffect le when le.Borrower(ctx) is { } to: sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) - le.Amount; other.Add(new StakeItem("loan", "treasury_pool", le.Amount, Money.Exact(Systems.Lending.OwedExact(ctx.World, le.Amount, le.RatePct, player.HouseId, to.Id)), $"Owed to you by {to.Name}, the sum and interest at {le.RatePct} in the hundred, repaid year by year: under Ledger, Owed to you", true)); break;   // J-05
                case SellAtMarketEffect sm when Mine(sm.Role): { long got = sm.ProceedsExact(ctx); sums[sm.ResourceKey] = sums.GetValueOrDefault(sm.ResourceKey) - sm.Units; sums[Resource.Coin] = sums.GetValueOrDefault(Resource.Coin) + (int)got; break; }   // the Exchange pays to the single credit
                case SellVenturesEffect sv when Mine(sv.Role): { sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) + sv.Price(ctx); int lost = sv.Plan(ctx).Count; if (lost > 0) other.Add(new StakeItem("ventures", "factory", -lost, "−" + lost, Cap(sv.Says(ctx)), false, Counted.Figure(ctx.World.Businesses.Values.Count(b => b.OwnerId == player.HouseId && b.CompanyId.Length == 0)), Counted.Figure(ctx.World.Businesses.Values.Count(b => b.OwnerId == player.HouseId && b.CompanyId.Length == 0) - lost))); break; }
                case AdjustLegitimacyEffect l when Mine(l.Role): legit += l.Delta; break;
                case AdjustNationEffect na when NationItem(ctx.World, ctx.Content, na.NationId, na.Delta) is { } abroad: other.Add(abroad); break;
                case AdjustStressEffect s when Me(s.Role): stress += s.Delta; break;
                case AdjustSkillEffect k when Me(k.Role) && k.Delta != 0:
                {
                    int now = player.Skill(k.Skill); string name = Cap(k.Skill.Replace('_', ' '));
                    skills.Add(new StakeItem("skill:" + k.Skill, SkillIcon(k.Skill), k.Delta, Signed(k.Delta), name + " " + Signed(k.Delta), k.Delta > 0, now.ToString(), (now + k.Delta).ToString()));
                    break;
                }
                case AdjustRelationshipEffect a when ctx.Binding.TryGet(a.To, out var to) && to == player.Id && ctx.Binding.TryGet(a.From, out var from) && from != player.Id && ctx.World.Char(from) is { } who && a.Delta != 0:
                {
                    // as it will be booked: no further than +100 or −100, and said so when it is there already (persona playtest round 1,
                    // H-23: "What She Wanted" promised "+8 regard"; the result "nothing that can be counted changed", for she was at +100)
                    int now = Opinion.Of(ctx.World, who.Id, player.Id), after = Math.Clamp(now + a.Delta, -100, 100), moved = after - now;
                    regard.Add(moved == 0 ? Changes.CappedRegard(who, now) : new StakeItem("regard", "shaking-hands", moved, Signed(moved), who.Name + " thinks " + (moved > 0 ? "better" : "worse") + " of you", moved > 0,
                        Counted.Figure(now), Counted.Figure(after), who.Id));
                    break;
                }
                // what one person thinks of another, neither of them you, when an answer says it moves ("Lucia will think the worse of
                // Tarquin"): a chip with the face of the one who thinks it (the persona playtest, round 2, M-19)
                case AdjustRelationshipEffect a when a.Delta != 0 && ctx.Binding.TryGet(a.From, out var from2) && ctx.Binding.TryGet(a.To, out var to2) && from2 != player.Id && to2 != player.Id && from2 != to2
                                                     && ctx.World.Char(from2) is { } thinker && ctx.World.Char(to2) is { } of:
                {
                    int now = ctx.World.GetRelationship(thinker.Id, of.Id)?.Disposition ?? 0, after = Math.Clamp(now + a.Delta, -100, 100), moved = after - now;
                    if (moved != 0) regard.Add(new StakeItem(RegardOf + of.Id, "shaking-hands", moved, Signed(moved), $"{thinker.Name} thinks {(moved > 0 ? "better" : "worse")} of {of.Name}", moved > 0,
                        Counted.Figure(now), Counted.Figure(after), thinker.Id));
                    break;
                }
                case AdvanceCareerEffect c when Me(c.Role):
                {
                    string era = ctx.World.Era; int rank = player.CareerRank; int? max = ctx.Content?.Careers.MaxRank(player.CareerTrack);
                    string now = ctx.Content?.Careers.RankName(player.CareerTrack, rank, era) ?? "", next = max != null && rank >= max ? now : ctx.Content?.Careers.RankName(player.CareerTrack, rank + 1, era) ?? "";
                    other.Add(new StakeItem("career", "upgrade", 1, "Step up", "A step up in the service", true, now, next));
                    break;
                }
                case DeclareWarEffect: other.Add(new StakeItem("war", "war", 0, "War", "War", false)); break;
                case MakePeaceEffect: other.Add(new StakeItem("peace", "peace", 0, "Peace", "Peace", true)); break;
                case PeaceTermsEffect pt when ctx.Actor(pt.Role) is { } foe && ctx.World.Wars.FirstOrDefault(x => x.Between(player.HouseId, foe.HouseId)) is { } war:
                {
                    int lead = war.Lead(player.HouseId); var rules = ctx.Content?.Fleets ?? Systems.FleetRules.Default; string them = ctx.World.House(foe.HouseId)?.Name ?? foe.HouseId; string words;
                    if (pt.Kind == Systems.HousePeace.Tribute && lead != 0)
                    {
                        var p = Systems.HousePeace.Payable(ctx.World, lead > 0 ? foe.HouseId : player.HouseId, Math.Abs(lead) * rules.TributePerScore);
                        sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) + (lead > 0 ? p.credits : -p.credits);
                        foreach (var (g, n) in p.goods) sums[g] = sums.GetValueOrDefault(g) + (lead > 0 ? n : -n);
                        words = p.unpaid > 0 ? $"Peace: {Money.Show(Math.Abs(lead) * rules.TributePerScore)} is owed by the score; {Money.Show(p.unpaid)} of it {(lead > 0 ? them + " does not have" : "you do not have")}" : "Peace";
                    }
                    else if (pt.Kind == Systems.HousePeace.Cede && pt.World(ctx) is { } h) words = lead >= 0 ? $"Peace, and {h.Name} ({Census.Say(Census.Citizens(ctx.World, h))} citizens) is yours" : $"Peace, and {h.Name} is theirs";
                    else words = lead > 0 && pt.Kind == Systems.HousePeace.White ? "Peace, nothing asked: " + them + " will remember it" : "Peace, each side keeping what it holds";
                    other.Add(new StakeItem("peace", "peace", 0, "Peace", words, true));
                    break;
                }
                case TakeAimEffect ta: other.Add(new StakeItem("aim", "laurels", 0, AimPayoff.TitleOf(ta.Aim), $"Your aim until it is met, or your reign ends. Met, it brings the house {AimPayoff.GainSays(ta.Aim)} every year, and {AimPayoff.GreatLegitimacy} legitimacy.", true)); break;
                case GrantClaimEffect g when Mine(g.Role): other.Add(new StakeItem("claim", "claim", 0, "Claim", "A claim to a higher rank", true)); break;
                // the same three Of says in words: an estate's regard for the house, the Reach's trust in its magistrates, a death
                case AdjustCounterEffect cnt when cnt.Delta != 0 && cnt.Key.StartsWith(EstatePrefix, StringComparison.Ordinal):
                {
                    string id = cnt.Key[EstatePrefix.Length..]; string name = ctx.Content?.Policies.Estates.FirstOrDefault(x => x.Id == id)?.Name ?? Cap(id.Replace('_', ' '));
                    int now = Systems.PolicySystem.Approval(ctx.World, player.HouseId, id);
                    other.Add(new StakeItem("estate:" + id, EstateIcon(id), cnt.Delta, Signed(cnt.Delta), name + " " + Signed(cnt.Delta), cnt.Delta > 0,
                        Counted.Figure(now), Counted.Figure(Math.Clamp(now + cnt.Delta, -100, 100))));
                    break;
                }
                case AdjustCounterEffect trust when trust.Delta != 0 && trust.Key == Systems.LadderSystem.TrustKey:
                    other.Add(new StakeItem("trust", "tied-scroll", trust.Delta, Signed(trust.Delta), "Trust in the magistrates " + Signed(trust.Delta), trust.Delta > 0)); break;
                case AdjustCounterEffect score when score.Delta != 0 && score.Key == AdjustCounterEffect.WarScoreKey:
                    other.Add(new StakeItem("war_score", "war", score.Delta, Signed(score.Delta), Cap(WarScoreSays(ctx.World, player.HouseId, score.Delta)), score.Delta > 0 && ctx.World.Wars.Any(x => x.Involves(player.HouseId)))); break;
                case CapitalTermsEffect cap when CapitalSays(ctx.World, cap.Terms) is { Length: > 0 } csays:
                    other.Add(new StakeItem("capital", cap.Terms == Systems.CapitalFall.Rule ? "war" : "shaking-hands", Systems.CapitalFall.Moves(cap.Terms), cap.Terms == Systems.CapitalFall.Rule ? "War" : Signed(Systems.CapitalFall.Moves(cap.Terms)), csays, cap.Terms != Systems.CapitalFall.Rule)); break;
                case ReadinessEffect rd when ctx.Actor(rd.Role) is { } whose && ReadinessEffect.Of(ctx.World, whose.HouseId).Count > 0: other.Add(new StakeItem("readiness", "fleet", rd.Delta, Signed(rd.Delta), Cap(ReadySays(ctx.World, whose, rd.Delta)), rd.Delta > 0 == (whose.HouseId == player.HouseId))); break;
                case UpheavalEffect up when Systems.Upheaval.Says(ctx.World, up.Act, up.N, up.Who(ctx), up.Other(ctx)) is { } us: other.Add(new StakeItem("up_" + up.Act, us.Icon, us.Delta, us.Delta != 0 ? Signed(us.Delta) : Systems.Upheaval.ChipWord(up.Act), us.Words, us.Good)); break;
                case HullComesOverEffect hc when ctx.Actor(hc.Role) is { } from && HullComesOverEffect.Way(ctx.World, from.HouseId) is { } way: other.Add(new StakeItem("hull", "fleet", 1, "+1", $"A ship leaves {way.From.Name} and joins {way.To.Name}", true)); break;
                case RuseEffect re when Systems.Ruses.Told(ctx.World) is { Over: 0 }: other.Add(new StakeItem("ruse", "cowled", re.Drop ? -1 : re.Works - re.Traced, re.Drop ? "Given up" : re.Works != 0 ? Signed(re.Works) : Signed(re.Traced), Cap(re.Drop ? "the ruse is given up" : RuseSays(re)), !re.Drop && re.Works - re.Traced > 0)); break;
                case SiegeClockEffect sc when Systems.SiegeScenes.Moves(ctx.World, sc.Years) is not 0 and var sy && Systems.SiegeScenes.Pressed(ctx.World) is { } siege: other.Add(SiegeItem(ctx.World, siege, siege.Turns, siege.Turns + sy)); break;
                case LawEffect law when law.Says(ctx) is { words.Length: > 0 } kept: other.Add(new StakeItem("law_" + law.Act, kept.icon, kept.good ? 1 : -1, kept.chip, Cap(kept.words), kept.good)); break;
                case DeedEffect de when de.Of(ctx) is { } deed:
                    if (deed.Credits != 0) sums[Resource.Credits] = sums.GetValueOrDefault(Resource.Credits) - deed.Credits; if (deed.Manpower != 0) sums[Resource.Manpower] = sums.GetValueOrDefault(Resource.Manpower) - deed.Manpower;
                    if (deed.Influence > 0) other.Add(new StakeItem("deed_influence", "public-speaker", -deed.Influence, "−" + deed.Influence, $"{deed.Influence} influence spent", false));
                    if (deed.Words.Length > 0) other.Add(new StakeItem("deed_" + de.Name, deed.Icon, deed.Good ? 1 : -1, deed.Chip, Cap(deed.Words), deed.Good)); break;
                case RushEffect rush when rush.Says(ctx) is { words.Length: > 0 } rus: other.Add(new StakeItem("rush_" + rush.Act, rus.icon, rus.good ? 1 : -1, rus.chip, Cap(rus.words), rus.good)); break;
                case UnlitEffect dark when dark.Says(ctx) is { words.Length: > 0 } us: other.Add(new StakeItem("unlit_" + dark.Act, us.icon, us.good ? 1 : -1, us.chip, Cap(us.words), us.good)); break;
                case RoadEffect road when road.Says(ctx) is { words.Length: > 0 } rs: other.Add(new StakeItem("road_" + road.Act, rs.icon, rs.good ? 1 : -1, rs.chip, Cap(rs.words), rs.good)); break;
                case LoadTorpedoesEffect tubes when Me(tubes.Role) && LoadTorpedoesEffect.Loads(ctx.World, player.HouseId).Count is > 0 and var loaded:
                    other.Add(new StakeItem("torpedoes", "isotopes", loaded, "Torpedoes", $"Torpedoes loaded in {Counted.Fleets(loaded)}: {(loaded == 1 ? "it fights" : "they fight")} harder while the house has isotopes", true)); break;
                // a death of age is nobody's doing, and no chip: at a deathbed all three answers read "Dies" (the fan's round)
                case KillEffect kill when kill.By != "age" && ctx.Actor(kill.Role) is { } dead && dead.Id != player.Id:
                    other.Add(new StakeItem("death", "plain-dagger", 0, "Dies", dead.Name + " is killed", false, PersonId: dead.Id)); break;
                // the warmth of your own marriage, on your spouse's face (M-13: "Go away together" bought a warmth no chip showed)
                case MarriageEffect me when me.Warmth != 0 && Me(me.Role) && ctx.World.MarriageOf(player.Id) is { } wed && ctx.World.Char(wed.Other(player.Id)) is { } spouse:
                {
                    int now = wed.Warmth, after = Math.Clamp(now + me.Warmth, 0, 100), by = after - now;
                    if (by != 0) other.Add(new StakeItem("warmth", "marriage", by, Signed(by), $"Your marriage to {spouse.Name} the {(by > 0 ? "warmer" : "colder")}: warmth {Signed(by)}", by > 0, now.ToString(), after.ToString(), spouse.Id));
                    break;
                }
                // one caught stealing who leaves the house's service: the post stands empty (the persona playtest, round 2, M-03)
                case CaughtEffect ce when ce.LeavePost && ctx.Actor(ce.Role) is { } gone && gone.Id != player.Id:
                    other.Add(new StakeItem("post", "office-chair", 0, "Leaves", $"{gone.Name} leaves your service: the post stands empty", false, PersonId: gone.Id)); break;
                // leading from the front, as Military says it (docs/QOL_PLAYTEST.md, item 15): more power to the fleet, and more risk to you
                // what the chips did not show before (the card audit of 2026-12-17: an academy year's standing, a courtship's favour, one
                // taken into the household, a sworn bond, all moved by the choice and none of it on the card)
                case AdjustCounterEffect or CourtshipEffect or BeginCourtshipEffect or TakeInEffect or AddBondEffect or AddTraitEffect when Unshown(e, ctx, player) is { } shown:
                    other.Add(shown); break;
                case SetCharFlagEffect front when front.Value && front.Flag == Systems.FleetSystem.FrontFlag && Me(front.Role):
                {
                    var rules = ctx.Content?.Fleets ?? Systems.FleetRules.Default; int pct = (int)Math.Round(rules.FrontBonus * 100);
                    other.Add(new StakeItem("front:power", "crossed-sabres", pct, $"+{pct}%", $"Your fleet {pct} percent the stronger in battle with you at the front", true));
                    other.Add(new StakeItem("front:risk", "plain-dagger", 0, "×" + Fig(rules.FrontDeathMult), $"{Cap(Times(rules.FrontDeathMult))} the risk of dying in battle", false));
                    break;
                }
            }
        // what the treasury holds is said one way (Money.Held, to the single credit), here and in a requirement's "it holds" alike
        // (docs/STEAM_REVIEW.md 8: a wedding's answer said 1,900 and two lines down 1,925); credits in hundreds and in single credits are one sum
        var treasury = house?.Treasury ?? new Resources(); int hundreds = sums.GetValueOrDefault(Resource.Credits), coin = sums.GetValueOrDefault(Resource.Coin);
        long exact = (long)hundreds * Money.PerUnit + coin;
        foreach (var k in Resource.All.Where(k => sums.GetValueOrDefault(k) != 0 || k == Resource.Credits && coin != 0))
        {
            if (k == Resource.Credits)
            {
                string cf = (exact > 0 ? "+" : "−") + (coin == 0 ? Money.Of(k, Math.Abs(hundreds)) : Money.Exact(Math.Abs(exact)));
                items.Add(new StakeItem(hundreds != 0 ? "resource:" + k : "resource:" + Resource.Coin, ResourceIcon(k), hundreds != 0 ? hundreds : coin, cf, (exact > 0 ? "+" : "−") + Money.Coin(Math.Abs(exact)), exact > 0,
                    Money.Held(treasury), Money.Exact(treasury.Total + exact)));
                continue;
            }
            int d = sums[k]; long held = house?.Treasury.Get(k) ?? 0;
            string fig = (d > 0 ? "+" : "−") + Money.Of(k, Math.Abs(d));
            // a good taken as far as the stores hold it, said as the legitimacy below is (I11)
            if (d < 0 && held < -d) { var (by, capped) = Capped(d, (int)Math.Max(0, held), 0, int.MaxValue); items.Add(new StakeItem("resource:" + k, ResourceIcon(k), by, by == 0 ? "0" : (by > 0 ? "+" : "−") + Money.Of(k, Math.Abs(by)), GoodSays(k, d, (int)held), false, held.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), "0")); continue; }
            items.Add(new StakeItem("resource:" + k, ResourceIcon(k), d, fig, fig + " " + Resource.Label(k, d), d > 0, held.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), Math.Max(0, held + d).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));
        }
        // what the choice will really do, held where the figure is held: "−7, all you have" of a strain of 7 that −12 would take below nought
        // (the persona playtest, round 2, M-13: the button promised −12 strain and the result said −7)
        if (legit != 0) { int now = house?.Legitimacy ?? 0; var (by, fig) = Capped(legit, now, 0, 100); items.Add(new StakeItem("legitimacy", "legitimacy", by, by == 0 ? "0" : Signed(by), "Legitimacy " + fig, legit > 0, now.ToString(), (now + by).ToString())); }
        if (stress != 0) { var (by, fig) = Capped(stress, player.Stress, 0, 100); items.Add(new StakeItem("stress", "brain", by, by == 0 ? "0" : Signed(by), by == 0 && stress < 0 ? "Eases strain, but you carry none now" : "Strain " + fig, stress < 0, player.Stress.ToString(), (player.Stress + by).ToString())); }
        items.AddRange(skills); items.AddRange(other); items.AddRange(regard);
        if (Conduct.Chip(ctx.Content, ctx.World, choice, player) is { } shows) items.Add(shows);
        return items;
    }

    /// <summary>Every requirement of a choice that can be said, and whether it holds now: a greyed choice's lacks, and for one that is open
    /// the stock it is measured against ("needs at least 1,000 credits in the treasury (it holds 2,500)"), for the choice's tooltip.</summary>
    public static IReadOnlyList<StakeNeed> Needs(Choice choice, EvalContext ctx) =>
        choice.Requirements.Select(c => { bool met = c.Evaluate(ctx); return new StakeNeed(met ? Say(c, ctx, true, true) : Say(c, ctx, true), met); })
            .Where(n => n.Words.Length > 0).GroupBy(n => n.Words).Select(g => g.First()).ToList();

    /// <summary>The glyph of a good in the house's store (docs/VISUAL_SYSTEM.md 8.3).</summary>
    public static string ResourceIcon(string k) => k switch
    {
        Resource.Credits or Resource.Coin => "credits", Resource.Materials => "materials", Resource.Manpower => "manpower", Resource.Influence => "laurels",
        Resource.Exotics => "exotics", Resource.Helium3 => "helium3", Resource.RareEarths => "rare_earths", Resource.Isotopes => "isotopes", _ => "credits"
    };
    /// <summary>The glyph of a skill (docs/VISUAL_SYSTEM.md 8.4).</summary>
    public static string SkillIcon(string skill) => skill switch
    {
        "tactics" => "target-arrows", "gunnery" => "cannon", "leadership" => "rally-the-troops", "logistics" => "cargo-crate", "discipline" => "checked-shield",
        "law" => "scales", "oratory" => "public-speaker", "diplomacy" => "shaking-hands", "charisma" => "sun", "intrigue" => "cowled",
        "administration" => "tied-scroll", "economics" => "abacus", "engineering" => "gears", _ => "upgrade"
    };
    /// <summary>The glyph of a pool of the year's actions (docs/VISUAL_SYSTEM.md 8.3).</summary>
    public static string PoolIcon(string pool) => pool switch { Pool.Influence => "public-speaker", Pool.Treasury => "scroll-quill", Pool.Agents => "cowled", _ => "hourglass" };
    /// <summary>The estate's glyph, as the Laws window draws it (LawsScreen.EstateIcon).</summary>
    public static string EstateIcon(string estate) => estate switch
    {
        "commons" => "three-friends", "merchants" => "coins-pile", "magistrates" => "tied-scroll", "old_blood" => "crown", "officers" => "crossed-sabres", "frontier" => "flag-objective", _ => "public-speaker"
    };
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>What the player's treasury would be short of if this choice were taken, or null: a choice that takes more than the
    /// house has is said to, before it is chosen.</summary>
    public static string? Overdraws(Choice choice, EvalContext ctx, Character player)
    {
        var house = ctx.World.House(player.HouseId); if (house == null) return null; int credits = 0;
        foreach (var e in choice.Effects) if (e is AdjustResourceEffect r && r.ResourceKey == Resource.Credits && ctx.Actor(r.Role) is { } a && a.HouseId == player.HouseId) credits += r.Delta;
        return credits < 0 && house.Treasury.Credits + credits < 0 ? $"this takes {Money.Credits(-credits)} and the treasury holds {Money.Held(house.Treasury)}: it would leave the house {Money.Coin(-(house.Treasury.Total + (long)credits * Money.PerUnit))} below nought" : null;
    }

    /// <summary>What a greyed choice lacks, in words: every requirement that does not hold, said plainly.</summary>
    public static string Unmet(Choice choice, EvalContext ctx)
    {
        var lacks = new List<string>();
        foreach (var c in choice.Requirements) if (!c.Evaluate(ctx)) lacks.Add(Say(c, ctx, true));
        lacks = lacks.Where(x => x.Length > 0).Distinct().ToList();
        return lacks.Count == 0 ? "not open to you as things stand" : string.Join("; ", lacks);
    }
    /// <summary>A trait as said after "one who is": an aptitude is a calling and takes its article ("a Schemer"), a nature does not ("Honorable").</summary>
    private static string TraitWord(EvalContext ctx, string id)
    {
        var apt = ctx.Content?.Traits.Aptitude.FirstOrDefault(x => x.Id == id); var nat = ctx.Content?.Traits.Personality(id);
        string name = apt?.Name ?? nat?.Name ?? id.Replace('_', ' ');
        return apt != null && !Adjective(name) ? ("AEIOU".Contains(char.ToUpperInvariant(name[0])) ? "an " : "a ") + name : name;
    }
    /// <summary>An aptitude named by an adjective ("Greedy", "Paranoid", "Brilliant") takes no article; one named by a noun ("a Schemer") does.</summary>
    private static bool Adjective(string name) =>
        new[] { "y", "id", "ant", "ent", "ous", "ful", "ive", "ic", "ble", "al" }.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));
    /// <summary>What the player is, for a refusal said to them: "Ambitious, Proud and a Tactician".</summary>
    private static string Traits(EvalContext ctx, Character c)
    {
        var all = c.NatureTraits.Concat(c.AptitudeTraits).Distinct().Select(t => TraitWord(ctx, t)).ToList();
        return all.Count == 0 ? "" : all.Count == 1 ? all[0] : string.Join(", ", all.Take(all.Count - 1)) + " and " + all[^1];
    }
    /// <summary>Why no bargain is to be had with the role's house (VoteMarks.BargainBarredChar), each cause that holds: a war (in the words
    /// the atWar requirement uses, so the two are said once), blood, a favour standing either way, a word broken to it lately.</summary>
    private static string BarredWhy(EvalContext ctx, string role)
    {
        var w = ctx.World; string? mine = w.Protagonist?.HouseId; var theirs = ctx.Actor(role) is { } bound ? w.House(bound.HouseId) : null;
        if (mine == null || theirs == null) return "not while a bargain stands between your house and theirs";
        var why = new List<string>();
        if (w.AtWar(mine, theirs.Id)) why.Add($"not while your house is at war with {theirs.Name}");
        if (Systems.FeudSystem.Between(w, mine, theirs.Id)) why.Add($"not while there is blood between your house and {theirs.Name}: it owes you nothing in the Senate");
        if (Systems.WealthSystem.FavourOwed(w, mine, theirs.Id) || Systems.WealthSystem.FavourOwed(w, theirs.Id, mine)) why.Add($"not while a favour stands between your house and {theirs.Name}, either way (a house owes another one favour at a time)");
        if (Systems.DealingsSystem.Remembered(w, Systems.DealingsSystem.PledgeBrokenKind, mine, theirs.Id).OrderByDescending(d => d.Turn).FirstOrDefault() is { } broke && w.Turn - broke.Turn < Systems.DealingsSystem.PledgeMemoryYears)
            why.Add($"not before year {broke.Turn + Systems.DealingsSystem.PledgeMemoryYears}: you broke your word on a vote to {theirs.Name} in year {broke.Turn}");
        return why.Count > 0 ? string.Join("; ", why) : $"not while a bargain stands between your house and {theirs.Name} this year";
    }
    private static string Who(EvalContext ctx, string role) => role is "self" or "" ? "you" : ctx.Actor(role)?.Name ?? "they";
    private static string Say(ICondition c, EvalContext ctx, bool want, bool met = false)
    {
        switch (c)
        {
            case AllCondition all: return string.Join("; ", all.Of.Where(x => met || x.Evaluate(ctx) != want).Select(x => Say(x, ctx, want, met)).Where(x => x.Length > 0));
            // traits asked of one person, any of them: one sentence, and what you are said once (the Imperial Court playthrough, 2026-12-17:
            // "One of: needs one who is Proud (you are Ambitious, Honourable and an Orator), or needs one who is Ruthless (you are ...)")
            case AnyCondition any when want && any.Of.Count > 1 && any.Of.All(x => x is TraitCondition { Present: true }) && any.Of.Cast<TraitCondition>().Select(t => t.Role).Distinct().Count() == 1:
            {
                var ts = any.Of.Cast<TraitCondition>().ToList(); var who = ctx.Actor(ts[0].Role);
                var words = ts.Select(t => TraitWord(ctx, t.Trait)).Distinct().ToList();
                string yours = who != null && who.Id == ctx.World.ProtagonistId ? Traits(ctx, who) : "";
                return "needs one who is " + (words.Count == 1 ? words[0] : string.Join(", ", words.Take(words.Count - 1)) + " or " + words[^1]) + (yours.Length > 0 ? $" (you are {yours})" : "")
                    + (who != null && ts.Where(t => ctx.Content?.Conduct.Way(t.Trait) != null).OrderByDescending(t => Conduct.Count(who, t.Trait)).FirstOrDefault() is { } near ? Conduct.OpensSays(ctx.Content, ctx.World, who, near.Trait) : "");
            }
            case AnyCondition any: return want ? "one of: " + string.Join(", or ", any.Of.Select(x => Say(x, ctx, true)).Where(x => x.Length > 0)) : string.Join("; ", any.Of.Where(x => x.Evaluate(ctx)).Select(x => Say(x, ctx, false)).Where(x => x.Length > 0));
            case NotCondition not: return Say(not.Of, ctx, !want, met);
            case SkillCondition s: { var a = ctx.Actor(s.Role); return want ? $"needs {s.Skill.Replace('_', ' ')} {Op(s.Op)} {s.Value} ({Who(ctx, s.Role)} {(a == null ? "have none" : "have " + a.Skill(s.Skill))})" : $"not for one with {s.Skill.Replace('_', ' ')} {Op(s.Op)} {s.Value}"; }
            case DeedCondition dc: return want ? Systems.Deeds.Refusal(ctx.World, dc.Of, dc.Act) ?? "" : "";
            case ResourceCondition r: { var a = ctx.Actor(r.Role); var h = a != null ? ctx.World.House(a.HouseId) : null; return want ? $"needs {Op(r.Op)} {Money.Of(r.ResourceKey, r.Value)} {Resource.Label(r.ResourceKey)} in {(h == null || h.Id == ctx.World.Protagonist?.HouseId ? "the" : Counted.Whose(h.Name))} treasury (it holds {(r.ResourceKey == Resource.Credits ? Money.Held(h?.Treasury ?? new Resources()) : Money.Of(r.ResourceKey, h?.Treasury.Get(r.ResourceKey) ?? 0))})" : $"only with fewer than {Money.Of(r.ResourceKey, r.Value)} {Resource.Label(r.ResourceKey)}"; }
            case TraitCondition t:
            {
                string trait = TraitWord(ctx, t.Trait); var who = ctx.Actor(t.Role);
                string yours = !met && who != null && who.Id == ctx.World.ProtagonistId ? Traits(ctx, who) : "";
                return (want == t.Present ? "needs one who is " : "not for one who is ") + trait + (yours.Length > 0 ? $" (you are {yours})" : "") + (want && t.Present && !met && who != null ? Conduct.OpensSays(ctx.Content, ctx.World, who, t.Trait) : "");
            }
            case RankCondition k:
            {
                if (!want) return "not at your rank in the service";
                if (k.VsRole != null) return "needs a higher rank in the service than " + Who(ctx, k.VsRole);
                // the rank by its name in the actor's own service, and theirs now (the Academy start's year IV: "Needs the rank of Commander.
                // Needs rank at least 3 in the service")
                var a = ctx.Actor(k.Role); string era = ctx.World.Era;
                string? need = a != null && k.Op is CompareOp.Gte or CompareOp.Eq ? ctx.Content?.Careers.RankName(a.CareerTrack, k.Value, era) : null;
                string? now = a != null ? ctx.Content?.Careers.RankName(a.CareerTrack, a.CareerRank, era) : null;
                if (need == null) return $"needs rank {Op(k.Op)} {k.Value} in the service";
                return $"needs the rank of {need}{(k.Op == CompareOp.Gte ? " or above" : "")}" + (now == null ? "" : Who(ctx, k.Role) == "you" ? $" (you are {Counted.A(now)})" : $" ({Who(ctx, k.Role)} is {Counted.A(now)})");
            }
            case RelationshipCondition rel: { ctx.Binding.TryGet(rel.From, out var f); ctx.Binding.TryGet(rel.To, out var to); int now = f != null && to != null ? Opinion.Of(ctx.World, f, to) : 0; string who = ctx.World.Char(f ?? "")?.Name ?? "they"; return want ? $"needs {who} to think {Op(rel.Op)} {Counted.Figure(rel.Value)} of {(to == ctx.World.ProtagonistId ? "you" : ctx.World.Char(to ?? "")?.Name ?? "them")} (now {Counted.Figure(now)})" : $"not while {who} thinks so of you"; }
            case WealthCondition wl: return want ? $"needs a house {Op(wl.Op)} {wl.Tier.Replace('_', ' ')} in wealth" : "not for a house so rich";
            case TitleCondition tt: return (want == tt.Present ? "needs the rank of " : "not for a ") + Progression.Title.StyleOf(tt.TitleId, ctx.World.Era);
            case ClaimCondition cl: return want == cl.Present ? "needs a claim to the rank of " + Progression.Title.StyleOf(cl.TitleId, ctx.World.Era) : "not while the house holds that claim";
            case AgeCondition ag: return want ? $"needs an age {Op(ag.Op)} {ag.Value}" : "not at that age";
            case FleetStrengthCondition fl: { var a = ctx.Actor(fl.Role); int have = a != null ? Systems.FleetSystem.StrengthOf(ctx.World, a.HouseId) : 0; return want ? $"needs {Op(fl.Op)} {Counted.Hulls(fl.Value)} (the house has {have})" : "not with a fleet of that size"; }
            case AtWarCondition aw:
                {
                    string foe = ctx.Actor(aw.Role) is { } fa && ctx.World.House(fa.HouseId) is { } foeHouse ? foeHouse.Name : "theirs";
                    // a war that has ended since the report came is said so (the playtest of 2026-12, B3: "you are not ahead", of a peace made 5 to 2)
                    return want == aw.Present ? (aw.Role is "self" or "" ? "only in a war" : $"the war with {foe} is over") : aw.Role is "self" or "" ? "not while at war" : $"not while your house is at war with {foe}";
                }
            case PeaceTermCondition pc when ctx.Actor(Binding.Self) is { } me && ctx.Actor(pc.Role) is { } them && !ctx.World.AtWar(me.HouseId, them.HouseId): return "";   // said by the war's own condition
            case PeaceTermCondition pc: { var t = pc.Terms(ctx).FirstOrDefault(); return !want ? "" : t == null ? (pc.Kind == Systems.HousePeace.Tribute ? $"tribute is asked by the side ahead in the war, and you are not ahead ({Systems.WarLedger.ScoreRule})" : pc.Kind == Systems.HousePeace.Cede && ctx.Actor(Binding.Self) is { } asks && ctx.Actor(pc.Role) is { } them && ctx.World.Wars.FirstOrDefault(x => x.Between(asks.HouseId, them.HouseId))?.Lead(asks.HouseId) >= 0
                    ? Systems.HousePeace.Cedable(ctx.World, them.HouseId).Count == 0 ? Systems.HousePeace.WhyNoWorld(ctx.World, them.HouseId) : $"a world is asked for from {Systems.HousePeace.WorldLead} ahead ({Systems.WarLedger.ScoreRule})"   // ahead, the world asked for is theirs (the price trend, 2026-12-23: the reason said "your house")
                    : pc.Kind == Systems.HousePeace.Cede && ctx.Actor(Binding.Self) is { } self && Systems.HousePeace.Cedable(ctx.World, self.HouseId).Count == 0
                    ? "your house holds no world it could give up"   // the Fallen House playthrough, with its last world lost: "There is no such term"
                    : "there is no such term to ask in this war") : t.Why.Length > 0 ? t.Why : "they will not take that term"; }
            case BondCondition: return want ? "needs a tie between the two that is not there" : "not between two so tied";
            case TrackCondition tr: return want == tr.Present ? "needs a career in " + tr.Track.Replace('_', ' ') : "not for one in " + tr.Track.Replace('_', ' ');
            case EraCondition er: return want == er.Present ? "only under the " + er.Era : "not under the " + er.Era;
            case DepositCondition dp: return want == dp.Present ? "needs " + Resource.A(dp.ResourceKey) + " deposit on a world of the house" : "";
            case SphereCondition sp: return want ? $"needs standing {Op(sp.Op)} {sp.Value} with {sp.SphereKey.Replace('_', ' ')}" : "";
            case BlocCondition bl: return want == bl.Present ? "needs a seat with " + bl.Bloc.Replace('_', ' ') : "not for one of " + bl.Bloc.Replace('_', ' ');
            // every answer that may be greyed says why (LockedAnswerTests)
            case HoldingCondition hc when want && hc.Role == Binding.Self && hc.Op == CompareOp.Gte: return hc.Spec.Length > 0 ? "your house holds no world of that kind" : hc.Value > 1 ? $"needs {Counted.Word(hc.Value)} worlds of your own" : "your house holds no world";
            case WarLeadCondition wl when want && wl.Value > 0: return $"only the side ahead in the war may ask it, and you are not ahead ({Systems.WarLedger.ScoreRule})";
            case WarLeadCondition wl when want: return "only the side behind in the war is asked it";
            case CharFlagCondition { Flag: "office:consul_senior" } when want: return "yours is the junior chair: the consul with the more votes has the senior one";
            case WorldFlagCondition { Flag: "nobody_pins", Value: true } when want: return "you did not take the pins off the plan when you had the chance";
            case WorldFlagCondition { Flag: "road_key_ours", Value: true } when want: return "you hold no key on the Great Road, so you have no bar to lower";
            case WorldFlagCondition { Flag: "no_seat", Value: false } when want: return "your house has no seat in the Senate to move it from";
            case WorldFlagCondition { Flag: "in_faction", Value: true } when want: return "you sit on no bench: join a faction first";
            case WorldFlagCondition { Flag: "is_client", Value: true } when want: return "your house is under nobody's protection";
            case WorldFlagCondition { Flag: "great_crisis:player_won", Value: true } when want: return "only for the side that won the war";
            case WorldFlagCondition { Flag: "great_crisis:player_lost", Value: true } when want: return "only for the side that lost the war";
            case CharFlagCondition cf when cf.Flag == Systems.VoteMarks.BargainBarredChar: return BarredWhy(ctx, cf.Role);
            case CharFlagCondition cf when cf.Flag == Systems.VoteMarks.VoteWantedChar && want == cf.Value: return WantedWhy(ctx, cf.Role);
            case WorldFlagCondition wf when wf.Flag == Systems.VoteMarks.FavoursToCallFlag: return want == wf.Value ? "needs a house that owes yours a favour and can vote against the motion: not the house that moved it, nor one at war with yours" : "";
            case WorldFlagCondition wf when wf.Flag == Systems.VoteMarks.ClientFlag: return want == wf.Value ? "needs a client house with no favour standing between it and yours, either way" : "";
            case WorldFlagCondition wf when wf.Flag == Systems.VoteMarks.SplittableFlag: return want == wf.Value ? "needs a house of that bench, not its leader, that would vote for the motion and has not declared" : "";
            case WorldFlagCondition wf when wf.Flag == Systems.ElectionSystem.CourtFlag: return want == wf.Value ? "needs another consul, of a third house, with a veto still to use this term" : "";
            // the marriage's own state, in words (the persona playtest, round 2, M-14: "Not open to you as things stand" with no reason)
            case WorldFlagCondition wf when wf.Flag == Systems.CourtshipSystem.ColdFlag: return want == wf.Value ? $"only in a cold marriage: yours is {(ctx.World.Protagonist is { } pm && ctx.World.MarriageOf(pm.Id) is { } mm ? Systems.CourtshipSystem.WarmthName(mm) : "not cold")}" : "not in a cold marriage";
            case WorldFlagCondition wf when wf.Flag == Systems.CourtshipSystem.WarmFlag: return want == wf.Value ? $"only in a warm marriage: yours is {(ctx.World.Protagonist is { } pw && ctx.World.MarriageOf(pw.Id) is { } mw ? Systems.CourtshipSystem.WarmthName(mw) : "not warm")}" : "not in a warm marriage";
            case WorldFlagCondition wf when wf.Flag.StartsWith(AimPayoff.OfferPrefix, StringComparison.Ordinal): return want == wf.Value ? "your house has done this already, or stands there now" : "";
            case CounterCondition k when k.Key == Systems.LadderSystem.SuitPaidKey:   // only money that came can be sent back (persona playtest E1)
                { int got = ctx.World.Counter(k.Key); return !want ? "" : got <= 0 ? "the ruling brought in nothing to send back" : $"the ruling brought in {Money.Credits(got)}, less than {Money.Credits(k.Value)}"; }
            default: return "";   // a flag, a counter, a turn: something that happened or did not, which the story has told
        }
    }
    /// <summary>Why that house may not have the player's vote on its motion now: given elsewhere already, or no such motion before the Senate.</summary>
    private static string WantedWhy(EvalContext ctx, string role)
    {
        var w = ctx.World; string? mine = w.Protagonist?.HouseId; var bound = ctx.Actor(role); var theirs = bound != null ? w.House(bound.HouseId) : null;
        if (mine == null || theirs == null) return "needs a motion of theirs before the Senate that your vote may be had on";
        var m = Systems.SenateSystem.Docket(w).FirstOrDefault(x => x.ProposerHouseId == theirs.Id);
        if (m == null) return $"{theirs.Name} has no motion before the Senate now";
        if (Systems.VoteMarks.Given(w, mine, m) is { } given) return $"your vote on the motion of {theirs.Name} is {given} already: giving it again would break that";
        return Systems.WealthSystem.StrikesAt(m, mine) ? $"the motion of {theirs.Name} strikes at your house" : "needs a motion of theirs before the Senate that your vote may be had on";
    }
}

/// <summary>One thing a choice does to the player or the house (docs/VISUAL_SYSTEM.md 6): <paramref name="Kind"/> ("resource:credits",
/// "legitimacy", "stress", "skill:tactics", "regard", "career", "war", "peace", "claim", "pool:influence"), the icon key, the signed amount (0
/// where it is not a number), the figure a chip shows ("+10", "−900", "Step up"), the line a tooltip says, whether it is good for you, what
/// it stands at before and after where that is known ("2,500" and "1,900"; "Commander" and "Captain"), and the person it is about.</summary>
public sealed record StakeItem(string Kind, string Icon, int Amount, string Figure, string Words, bool Good, string Before = "", string After = "", string PersonId = "")
{
    /// <summary>A sum of credits from the books as a chip: its figure signed with the true minus, good (green) only when it is a gain, and
    /// <paramref name="per"/> after it ("+800 a year", "−100 a year"). The one way a chip says a signed sum, so a loss is never "+−100" in
    /// green (the persona loop, round 2, A-04).</summary>
    public static StakeItem Sum(string kind, string icon, int units, string words, string per = "") =>
        new(kind, icon, units, Money.Signed(units) + per, words, units > 0);
}
/// <summary>A requirement of a choice in words, and whether it holds now.</summary>
public sealed record StakeNeed(string Words, bool Met);
