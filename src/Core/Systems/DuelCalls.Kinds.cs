using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The kinds of duel the head fights (docs/MILITARY.md, "Kinds of duel"): training with somebody they like, a matter of honour, a dispute between two houses settled in a chalk circle in place of a
/// court, and one that a war hangs on. (The fifth, on the field of battle, is <see cref="GroundDuel"/>'s and <see cref="SkyDuel"/>'s.)</summary>
public static partial class DuelCalls
{
    public const string SuitKey = "suit", WarKey = "war";
    /// <summary>Kept on the world: whoever waits on an answer has a fleet behind them; an oath not to make war, by house, and the year it runs to; and when a glove was last thrown down.</summary>
    public const string CallIsWarFlag = "call_is_war", OathPrefix = "oath_until:", GloveKey = "glove_in", WarCallKey = "war_call_in", OthersKey = "others_met_in";
    public const int GloveEvery = 4, GloveAt = -15, WarCallAt = -20, WarCallFirst = 4, WarCallEvery = 7, OathYears = 10, WarWonStanding = 4, WarLostStanding = 3, PricePerHull = 12, PriceLeast = 30, PriceMost = 300, OthersFirst = 4, OthersEvery = 7, OthersAt = -20;

    public static string KindOf(string key) => key.Split(':')[0] switch { "bout" => DuelKind.Training, SuitKey => DuelKind.Dispute, WarKey => DuelKind.War, _ => DuelKind.Honour };

    // ---------------- a dispute, in the circle ----------------
    public static OfficeBusiness? SuitOf(World w, string key) => key.StartsWith(SuitKey + ":", StringComparison.Ordinal) ? w.OfficeWork.FirstOrDefault(b => b.Id == Id(key) && b.Choice.Length == 0) : null;
    /// <summary>Who would stand for the other house in a suit: its head, if they are fit for it, or the best it can send.</summary>
    public static Character? SuitFoe(World w, OfficeBusiness b)
    {
        if (w.Protagonist is not { } me || w.House(LadderSystem.OtherIn(b, me.HouseId)) is not { } other) return null; var head = Economy.HeadOf(w, other);
        bool Goes(Character? c) => c != null && Fit(c) && c.Age <= 60 && FeudSystem.TakesTheField(c) && !ChargeSystem.Abroad(w, c); if (Goes(head)) return head; var best = FeudSystem.Champion(w, other.Id); return Goes(best) ? best : null;
    }
    /// <summary>Why a suit cannot be taken out of the court and into the circle, or null. The other side comes if its hand is not much the worse, if it is that sort, or if it thinks it would lose before the praetor.</summary>
    public static string? SuitRefusal(World w, Character? me, OfficeBusiness? b)
    {
        var house = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != me.Id) return "only the head of a house offers it";
        if (b == null || !b.Held || b.Choice.Length > 0 || b.HouseA != house.Id && b.HouseB != house.Id) return "no such suit is waiting"; if (Owed(w) != null) return "you have one meeting to keep already";
        if (!Fit(me)) return "you are in no state to take the field"; var other = w.House(LadderSystem.OtherIn(b, house.Id)); if (SuitFoe(w, b) is not { } foe) return $"{other?.Name} has nobody who would stand in the circle for it";
        return As(w, foe).Nature == "hot" || FeudSystem.DuelOdds(foe, me) >= 40 || LadderSystem.SuitOdds(w, b, house.Id).chance >= 55 ? null : $"{other?.Name} knows your hand with a blade, and would sooner trust the praetor";
    }
    public static void AgreeSuit(World w, Character me, OfficeBusiness b)
    {
        var foe = SuitFoe(w, b)!; w.WorldFlags.Add(Agreed + SuitKey + ":" + b.Id);
        w.Log($"{me.Name} offered {w.House(foe.HouseId)?.Name} the circle in place of the court, over {LadderSystem.MatterOf(b)}. It is an old right, and not much used. {foe.Name} took it.");
    }

    // ---------------- one that a war hangs on ----------------
    /// <summary>What the house that loses pays: a sum for every hull the other has, within reason.</summary>
    public static int Price(World w, string winnerId, string loserId) => Math.Min(Math.Clamp(FleetSystem.StrengthOf(w, winnerId) * PricePerHull, PriceLeast, PriceMost), Math.Max(0, w.House(loserId)?.Treasury.Credits ?? 0));
    /// <summary>Whether a house could go to war with the player's over a death or a refusal: it has ships, and nothing it has signed forbids it.</summary>
    public static bool CanMarch(World w, House? h) => h != null && w.Protagonist?.HouseId is { Length: > 0 } mine && h.Id != mine && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && PolitySystem.InReach(w, h.Id) && !w.AtWar(h.Id, mine) && FleetSystem.StrengthOf(w, h.Id) > 0
        && PolitySystem.TreatyBetween(w, h.Id, mine) == null && HousePacts.Between(w, h.Id, mine) == null && !GreatCrisisSystem.AtWar(w) && w.CivilWar == null;
    /// <summary>Whether the death of somebody in a duel would bring their house down on the player's: only for the one at its head.</summary>
    public static bool WarOver(World w, Character? foe) => foe != null && w.House(foe.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == foe.Id && CanMarch(w, h);
    private static bool March(World w, House h, string why)
    {
        if (!CanMarch(w, h) || w.Protagonist is not { } me) return false; w.WorldCounters.Remove(OathPrefix + h.Id);
        new FleetSystem(FleetRules.Default).DeclareWar(w, h.Id, me.HouseId, Economy.HeadOf(w, h)?.Id); if (w.Wars.LastOrDefault(x => x.Between(h.Id, me.HouseId)) is { } war) war.Why = why; return true;
    }
    /// <summary>The year to which a house has sworn not to make war on the player's, or 0.</summary>
    public static int OathUntil(World w, string houseId) => w.Counter(OathPrefix + houseId) is var y && y >= w.Turn ? y : 0;

    /// <summary>Why the head cannot call another house's head out over a war, or null: to end one, or to have one out before it begins.</summary>
    public static string? GloveRefusal(World w, Character? me, Character? foe)
    {
        if (me?.Alive != true || foe?.Alive != true || w.House(foe.HouseId) is not { } h || h.Id == me.HouseId || Economy.HeadOf(w, h)?.Id != foe.Id) return "only the head of another house can answer for it"; string first = foe.Name.Split(' ')[0];
        bool war = w.AtWar(h.Id, me.HouseId); if (Owed(w) != null) return "you have one meeting to keep already"; if (!Fit(me)) return "you are in no state to take the field"; if (!Fit(foe) || foe.Age > 60) return $"{first} is in no state to take the field"; if (ChargeSystem.Abroad(w, foe)) return $"{first} is abroad";
        if (w.Counter(GloveKey) > 0 && w.Turn - w.Counter(GloveKey) < GloveEvery) return "you have done it once lately, and it is not a thing to do often"; if (war && (CampaignSystem.StoryWar(w, h.Id, me.HouseId) || ThroneSystem.ForTheThrone(w, h.Id, me.HouseId))) return "too many others are fighting this war for two people to end it";
        if (!war && !CanMarch(w, h)) return "no war could come of it between your houses as things stand"; if (!FeudSystem.TakesTheField(foe)) return $"{first} would only laugh";
        return war && As(w, foe).Nature != "hot" && FeudSystem.DuelOdds(foe, me) < 40 && w.Wars.First(x => x.Between(h.Id, me.HouseId)).Lead(h.Id) > 0 ? $"{first} is winning the war, and knows your hand with a blade" : null;
    }
    public static void Throw(World w, Character me, Character foe)
    {
        bool war = w.AtWar(foe.HouseId, me.HouseId); w.WorldCounters[GloveKey] = w.Turn; w.WorldFlags.Add(Agreed + WarKey + ":" + foe.Id);
        w.Log(war ? $"{me.Name} sent a herald to {foe.Name} under a white flag, with an offer to end the war between the two of them, on open ground, with a blade each. {Pronoun.HeCap(foe)} said yes before the herald had finished."
            : $"{me.Name} crossed the floor of the Senate, in front of everybody, and dropped a glove in {foe.Name}'s lap. Both houses called their fleets to readiness that night.");
    }
    /// <summary>What hangs on it, in two lines: if the head wins and lets the other live, and if they do not; and if they lose.</summary>
    private static string WarSpare(World w, Character foe) => w.AtWar(foe.HouseId, w.Protagonist!.HouseId) ? $"The war is over. {w.House(foe.HouseId)?.Name} makes peace, and {foe.Name.Split(' ')[0]} owes you a life."
        : $"There is no war. {w.House(foe.HouseId)?.Name} swears to {OathYears} years of peace, and {foe.Name.Split(' ')[0]} owes you a life.";
    private static string WarKill(World w, Character foe) => w.AtWar(foe.HouseId, w.Protagonist!.HouseId) ? $"{foe.Name} dies, and the war goes on. {Pronoun.HisCap(foe)} kin will fight it harder." : $"{foe.Name} dies, and {w.House(foe.HouseId)?.Name} goes to war with you, with {Counted.Hulls(FleetSystem.StrengthOf(w, foe.HouseId))}.";
    public static string WarLose(World w, Character foe) { int p = Price(w, foe.HouseId, w.Protagonist!.HouseId); return $"Lose, and you pay {w.House(foe.HouseId)?.Name} {Money.Credits(p)}{(w.AtWar(foe.HouseId, w.Protagonist!.HouseId) ? " and the war ends on that" : " and ask pardon before the Senate")}."; }

    private static void Peace(World w, string a, string b, string line)
    {
        new FleetSystem(FleetRules.Default).MakePeaceTold(w, a, b, terms: false); w.Log(line); w.Tell("info", line, "military", a == w.Protagonist?.HouseId ? b : a);
    }
    private static void Pay(World w, string from, string to, int sum) { if (sum <= 0 || w.House(from) is not { } f || w.House(to) is not { } t) return; f.Treasury.Credits -= sum; t.Treasury.Credits += sum; TurnStages.Note(w, f, "The price of a duel", -sum); TurnStages.Note(w, t, "The price of a duel", sum); }

    private static void SettleWar(World w, DuelFight d, Character me, Character foe, string tally)
    {
        var mine = w.House(me.HouseId)!; var theirs = w.House(foe.HouseId)!; bool won = d.Winner == 0, killed = d.End == "killed", war = w.AtWar(mine.Id, theirs.Id); string f = foe.Name.Split(' ')[0]; var loser = won ? foe : me; var winner = won ? me : foe;
        LifeSystem.Note(w, winner, "victory", $"Met {loser.Name} blade to blade with a war hanging on it, and won."); winner.Flags.Add(FeudSystem.WonDuelChar);
        LegitimacyBook.Move(w, mine, won ? WarWonStanding : -WarLostStanding, LegitimacyBook.Family, won ? $"Met {foe.Name} between the ships, and won" : $"Met {foe.Name} between the ships, and lost");
        if (killed)
        {
            w.Log($"{me.Name} and {foe.Name} met on open ground, between their ships. {tally} {loser.Name} was killed."); foreach (var kin in w.LivingCharacters().Where(c => c.HouseId == loser.HouseId && c.Id != loser.Id).ToList()) RegardBook.Move(w, kin.Id, winner.Id, FeudSystem.DuelKinRegard, RegardBook.Answered, loser.Id, $"{loser.Name} died on the field, in year {w.Turn}.");
            if (won) Marks(w, d, me, foe); DynastySystem.Die(w, loser.Id, "in a duel");
            if (won && !war) { if (March(w, theirs, $"{me.Name} killed {foe.Name} in a duel")) w.Log($"{foe.Name} was carried up the ramp, and the ramp was shut. {theirs.Name} went to war before the engines were warm."); }
            else if (won) w.Log($"{theirs.Name} fought on, for {foe.Name}'s sake now, which is a harder thing to fight than a war about a border."); else if (!war) w.Log($"There was no war. {theirs.Name} sent the body home with an escort, and its flags at half height.");
            return;
        }
        Marks(w, d, me, foe);
        if (won)
        {
            RegardBook.Move(w, foe.Id, me.Id, LivedRegard, RegardBook.Answered, me.Id, $"You had {Pronoun.Him(foe)} at your feet, in year {w.Turn}, with a war hanging on it, and let {Pronoun.Him(foe)} up."); w.Log($"{me.Name} and {foe.Name} met on open ground, between their ships. {tally} {foe.Name} was beaten to the ground, and let up again.");
            if (war) Peace(w, mine.Id, theirs.Id, $"{theirs.Name} kept {f}'s word, and the war was over. It had been ended by two people, and it had taken a morning."); else { w.WorldCounters[OathPrefix + theirs.Id] = w.Turn + OathYears; w.Log($"{foe.Name} swore, with blood on {Pronoun.His(foe)} glove, that {theirs.Name} would not make war on {mine.Name} before year {w.Turn + OathYears}. The ships went home."); }
            return;
        }
        int price = Price(w, theirs.Id, mine.Id); Pay(w, mine.Id, theirs.Id, price); RegardBook.Move(w, foe.Id, me.Id, CameRegard, RegardBook.Answered, me.Id, $"You met {Pronoun.Him(foe)} on the field, in year {w.Turn}, and did not flinch.");
        w.Log($"{me.Name} and {foe.Name} met on open ground, between their ships. {tally} {me.Name} was beaten to the ground, and let up again."); string paid = price > 0 ? $"paid {theirs.Name} {Money.Credits(price)}" : "had nothing to pay with, and said so before the Senate";
        if (war) Peace(w, mine.Id, theirs.Id, $"{mine.Name} {paid}, and the war was over."); else w.Log($"{mine.Name} {paid}, and there was no war.");
    }
    /// <summary>What each carries home from it.</summary>
    private static void Marks(World w, DuelFight d, Character me, Character foe)
    {
        if (d.Me.Blood < 45) LifeSystem.Wound(w, me, $"in a duel with {foe.Name}"); else if (d.Me.Blood < 85) me.Health = Math.Max(5, me.Health - 6);
        if (d.End == "killed") return; if (d.Foe.Blood < 45) LifeSystem.Wound(w, foe, $"in a duel with {me.Name}"); else if (d.Foe.Blood < 85) foe.Health = Math.Max(5, foe.Health - 6);
    }
    private static void SettleSuit(World w, DuelFight d, Character me, Character foe, OfficeBusiness b, string tally)
    {
        bool won = d.Winner == 0; Marks(w, d, me, foe); var winner = won ? me : foe; LifeSystem.Note(w, winner, "victory", $"Won a suit in the circle against {(won ? foe : me).Name}."); winner.Flags.Add(FeudSystem.WonDuelChar);
        w.Log($"{me.Name} and {foe.Name} went into the circle over {LadderSystem.MatterOf(b)}. {tally} " + (d.End == "out" ? $"{(won ? foe : me).Name} was driven over the line, and the clerk said so." : d.End == "blood" ? $"{(won ? foe : me).Name} was cut deeply enough for the clerk to stop it." : d.End == "parted" ? "The clerk called it when neither of them could lift an arm." : $"{(won ? foe : me).Name} gave it up."));
        RegardBook.Move(w, foe.Id, me.Id, won ? 2 : CameRegard, RegardBook.Suit, me.Id, $"You settled a suit with {Pronoun.Him(foe)} in the circle, in year {w.Turn}."); LadderSystem.SettleByBlade(w, b, winner.HouseId);
    }

    /// <summary>A call with a fleet behind it: meet it, pay, or have a war.</summary>
    public static bool CallIsWar(World w) => w.WorldFlags.Contains(CallIsWarFlag) && Caller(w) is { } by && w.House(by.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == by.Id && CanMarch(w, h);
    private static bool MakesItWar(World w, Character by) => w.Turn >= WarCallFirst && (w.Counter(WarCallKey) == 0 || w.Turn - w.Counter(WarCallKey) >= WarCallEvery) && w.House(by.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == by.Id && CanMarch(w, h) && OathUntil(w, h.Id) == 0
        && !FleetSystem.TruceBinds(w, h.Id, w.Protagonist!.HouseId) && HousePacts.MarriageBar(w, h.Id) == null && !FleetSystem.Spent(w, w.Protagonist!.HouseId) && Opinion.Of(w, by.Id, w.ProtagonistId) <= WarCallAt;

    // ---------------- two others meet, and it comes to a war ----------------
    /// <summary>Now and then two heads of houses who cannot abide each other meet without the player having anything to do with it. If one is killed their house goes to war.</summary>
    private static void Others(World w)
    {
        if (w.Turn < OthersFirst || w.Counter(OthersKey) > 0 && w.Turn - w.Counter(OthersKey) < OthersEvery || GreatCrisisSystem.AtWar(w) || w.CivilWar != null || w.Rising != null || Hash($"{w.ProtagonistId}:{w.Turn}:others") / 7 % 100 >= 50) return; string mine = w.Protagonist?.HouseId ?? "";
        var heads = w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && PolitySystem.InReach(w, h.Id) && !w.Wars.Any(x => x.Involves(h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => Economy.HeadOf(w, h)).OfType<Character>()
            .Where(c => Fit(c) && c.Age <= 55 && FeudSystem.TakesTheField(c) && !ChargeSystem.Abroad(w, c) && !CampaignSystem.Spared(w, c) && c.Flags.All(f => !f.StartsWith(FamilyThread.CastPrefix, StringComparison.Ordinal))).ToList();
        var pair = heads.SelectMany((a, i) => heads.Skip(i + 1).Select(b => (a, b))).Where(p => Opinion.Of(w, p.a.Id, p.b.Id) <= OthersAt && !FeudSystem.Between(w, p.a.HouseId, p.b.HouseId) && !FleetSystem.TruceBinds(w, p.a.HouseId, p.b.HouseId) && !FleetSystem.TruceBinds(w, p.b.HouseId, p.a.HouseId) && HousePacts.Between(w, p.a.HouseId, p.b.HouseId) == null
            && PolitySystem.TreatyBetween(w, p.a.HouseId, p.b.HouseId) == null).OrderBy(p => Opinion.Of(w, p.a.Id, p.b.Id)).ThenBy(p => p.a.Id, StringComparer.Ordinal).FirstOrDefault(); if (pair.a == null) return;
        w.WorldCounters[OthersKey] = w.Turn; ulong h = Hash($"{pair.a.Id}:{pair.b.Id}:{w.Turn}:met"); bool first = (int)(h / 7 % 100) < FeudSystem.DuelOdds(pair.a, pair.b); var won = first ? pair.a : pair.b; var lost = first ? pair.b : pair.a; var house = w.House(lost.HouseId)!;
        string over = (h / 701 % 4) switch { 0 => "a remark about a portrait", 1 => "who should go through a door first", 2 => "a horse", _ => "something said at a funeral" };
        if (h / 5003 % 100 >= 55) { LifeSystem.Wound(w, lost, $"in a duel with {won.Name}"); w.Log($"{pair.a.Name} and {pair.b.Name} met with blades over {over}. {lost.Name} was wounded, and both houses let it rest there."); return; }
        w.Log($"{pair.a.Name} and {pair.b.Name} met with blades over {over}. It was meant to stop at first blood, and {lost.Name} was killed."); DynastySystem.Die(w, lost.Id, "in a duel"); bool ships = FleetSystem.StrengthOf(w, house.Id) > 0;
        if (ships) { new FleetSystem(FleetRules.Default).DeclareWar(w, house.Id, won.HouseId, Economy.HeadOf(w, house)?.Id); if (w.Wars.LastOrDefault(x => x.Between(house.Id, won.HouseId)) is { } war) war.Why = $"{won.Name} killed {lost.Name} in a duel"; }
        w.Tell("warn", $"{won.Name} has killed {lost.Name} in a duel, over {over}. {(ships ? $"{house.Name} has gone to war with {w.House(won.HouseId)?.Name} for it" : $"{house.Name} has no ships to answer it with")}.", "military", house.Id);
    }
}
