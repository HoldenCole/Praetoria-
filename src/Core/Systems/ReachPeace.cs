using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The Peace of the Reach kept, and a war on a fellow senator answered in the Senate (persona playtest, round 1, C-14 and C-15: "let a
/// rival's war be answered politically: censure, recall, a trial for breaking the Senate's peace"). When the Senate imposes its peace
/// on a house's wars, the peace STANDS between each pair it parted for <see cref="Years"/> years. A house that declares war on the
/// other while it stands has broken the Senate's peace: the deed goes on the courts' record ("broke the Senate's peace in year 12"),
/// where any other house may charge its head before a praetor like a magistrate's misdeed; a sitting consul cannot be touched until
/// his term is over, but may be recalled by a motion. A house that has made war on a house of the Senate in the last
/// <see cref="RecallYears"/> years is thought the less of by the benches that value peace, on a censure of it and on the recall of
/// its consul. RNG-free.
/// </summary>
public static class ReachPeace
{
    public const int Years = 5, RecallYears = 5, PeaceMinded = 2;
    /// <summary>The deed on the courts' record (<see cref="OfficeDeed.What"/>).</summary>
    public const string Deed = "broke_peace";
    /// <summary>World flag for the player's house: a house broke the Senate's peace to make war on it this year.</summary>
    public const string BrokenOnMeFlag = "reach_peace_broken_on_me";

    /// <summary>The counter that holds the year the Senate imposed its peace between two houses (unordered pair).</summary>
    public static string Key(string a, string b) => "reach_peace:" + (string.CompareOrdinal(a, b) <= 0 ? a + ":" + b : b + ":" + a);
    /// <summary>The counter that holds the last year a house broke the Senate's peace: a record on the world for the year in brief.</summary>
    public static string BrokenKey(string houseId) => "reach_peace_broken:" + houseId;

    /// <summary>The Senate's peace laid between two houses this year (SenateSystem, the Peace of the Reach carried).</summary>
    public static void Imposed(World w, string a, string b) => w.WorldCounters[Key(a, b)] = w.Turn;

    /// <summary>The year the Senate's peace was laid between two houses, if it still stands at <paramref name="atTurn"/> (the year
    /// after it was laid to <see cref="Years"/> years on); 0 if none stands.</summary>
    public static int Stands(World w, string a, string b, int atTurn)
    {
        int t = w.Counter(Key(a, b));
        return t > 0 && atTurn >= t && atTurn - t <= Years ? t : 0;
    }
    /// <summary>The year the Senate's peace stands until between two houses (the last year a war between them breaks it), or 0.</summary>
    public static int Until(World w, string a, string b) => Stands(w, a, b, w.Turn) is var t and > 0 ? t + Years : 0;

    /// <summary>A war begun lately that broke the Senate's peace is written on the courts' record, against the head of the house that
    /// declared it, once. Called every year from the Senate's step, after the year's wars are declared.</summary>
    public static void Watch(World w, OfficeCatalog offices)
    {
        var mine = w.Protagonist?.HouseId;
        var lately = w.Wars.Select(x => (war: x, standing: true)).Concat(w.PastWars.Select(x => (war: x, standing: false)))
            .Where(p => p.war.Since >= w.Turn - 1).OrderBy(p => p.war.Since).ThenBy(p => p.war.HouseA, StringComparer.Ordinal).ThenBy(p => p.war.HouseB, StringComparer.Ordinal).ToList();
        foreach (var (war, standing) in lately)
        {
            int t = Stands(w, war.HouseA, war.HouseB, war.Since); if (t == 0) continue;
            if (war.Since < t || (!standing && war.Since == t && war.Ended <= t)) continue;   // begun before the peace was laid: the peace ended it, it did not break it
            string id = $"deed_peace_{war.HouseA}_{war.HouseB}_{war.Since}";
            if (w.OfficeRecord.Any(d => d.Id == id)) continue;
            var by = w.House(war.HouseA); var victim = w.House(war.HouseB); if (by == null || victim == null || World.Outsider(by.Id)) continue;
            var head = Economy.HeadOf(w, by); if (head == null) continue;
            // a consul who breaks it cannot be touched while he sits (LadderSystem.Chargeable): the deed is written against the chair he holds
            string chair = ElectionSystem.ConsulOffices(offices).FirstOrDefault(d => OfficeSystem.Holding(w, d.Id)?.CharacterId == head.Id)?.Id ?? "";
            w.OfficeRecord.Add(new OfficeDeed { Id = id, CharacterId = head.Id, HouseId = by.Id, RungId = chair, Turn = war.Since, What = Deed, AgainstId = victim.Id, Answered = false });
            w.WorldCounters[BrokenKey(by.Id)] = war.Since;
            if (victim.Id == mine) w.WorldFlags.Add(BrokenOnMeFlag);
            w.Log($"{head.Name} of {by.Name} breaks the Peace of the Reach the Senate laid on the house in year {t}, by making war on {victim.Name}. It is written on the courts' record.");
        }
    }

    /// <summary>What a deed of this kind is said as on the courts' record.</summary>
    public static string DeedSays(World w, OfficeDeed d) =>
        $"broke the Senate's peace in year {d.Turn}" + (w.House(d.AgainstId) is { } v ? $", making war on {v.Name}" : "") + (d.RungId.Length > 0 ? ", while consul" : "");

    /// <summary>Whether a war just declared breaks the Senate's peace, said with the declaration: " It breaks the Peace of the Reach the
    /// Senate laid on the two houses in year 7, and is written on the courts' record." With <paramref name="sayNone"/>, the sentence
    /// when none stood (persona playtest, round 1, C-14: say whether a peace stands).</summary>
    public static string Says(World w, War war, bool sayNone = false)
    {
        int t = Stands(w, war.HouseA, war.HouseB, war.Since);
        if (t > 0) return $" It breaks the Peace of the Reach the Senate laid on the two houses in year {t}, and it is written on the courts' record: any house may charge {w.House(war.HouseA)?.Name ?? "the house"} with it before a praetor.";
        return sayNone ? " No peace of the Senate stood between the two houses; the Senate may yet impose one." : "";
    }

    /// <summary>The last war a house declared on a house of the Senate since <paramref name="sinceTurn"/> (by default, within
    /// <see cref="RecallYears"/> years), standing or ended; null if none.</summary>
    public static War? WarOnSenator(World w, string houseId, int? sinceTurn = null)
    {
        int from = sinceTurn ?? w.Turn - RecallYears + 1;
        return w.Wars.Concat(w.PastWars).Where(x => x.HouseA == houseId && x.Since >= from && x.HouseB != houseId && !World.Outsider(x.HouseB) && w.House(x.HouseB) != null)
            .OrderByDescending(x => x.Since).ThenBy(x => x.HouseB, StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>Whether that war broke the Senate's peace (it is on the courts' record).</summary>
    public static bool Broke(World w, War war) => w.OfficeRecord.Any(d => d.What == Deed && d.HouseId == war.HouseA && d.AgainstId == war.HouseB && d.Turn == war.Since);

    /// <summary>How a house leans on a censure of <paramref name="targetId"/>, or the recall of its consul, for the war it made on a house
    /// of the Senate: +2 on a bench that values peace (its platform is for the Peace of the Reach), one more if the house warred on has no
    /// fleet, one more if the war broke the Senate's peace; a bench that does not value peace minds only a peace broken (+1). Nothing
    /// for the house warred on itself, which has its own reasons. Said as a part of the lean (C-03).</summary>
    public static (int by, string said) CensureLean(World w, string voterId, string targetId)
    {
        var war = WarOnSenator(w, targetId); if (war == null || war.HouseB == voterId || voterId == targetId) return (0, "");
        string vn = w.House(war.HouseB)?.Name ?? war.HouseB; bool broke = Broke(w, war);
        var f = FactionSystem.Of(w, voterId); bool minded = f != null && f.Platform.GetValueOrDefault("peace") > 0;
        if (!minded) return broke ? (1, $"it made war on {vn} while the Senate's peace stood") : (0, "");
        bool noFleet = FleetSystem.StrengthOf(w, war.HouseB) == 0;
        int by = PeaceMinded + (noFleet ? 1 : 0) + (broke ? 1 : 0);
        return (by, $"it made war on {vn}{(noFleet ? ", which has no fleet" : ", a house of the Senate")}{(broke ? ", breaking the Senate's peace" : "")}, and {f!.Name} value peace");
    }

    /// <summary>Why the consul of a house may not be recalled, or null: the house holds a consulship, and its consul has made war on a
    /// house of the Senate since taking the chair.</summary>
    public static string? RecallRefusal(World w, OfficeCatalog offices, House t)
    {
        var chair = ElectionSystem.ConsulOffices(offices).Select(d => OfficeSystem.Holding(w, d.Id)).FirstOrDefault(h => h != null && h.HouseId == t.Id);
        if (chair == null) return $"{t.Name} holds no consulship";
        return WarOnSenator(w, t.Id, chair.SinceTurn) == null ? $"the consul of {t.Name} has made war on no house of the Senate since taking the chair" : null;
    }

    /// <summary>The Senate recalls a house's consul: the chair falls empty until the next election, and the house is not elected
    /// again before its turn. Returns who was recalled, or null.</summary>
    public static Character? Recall(World w, OfficeCatalog offices, House t)
    {
        var def = ElectionSystem.ConsulOffices(offices).FirstOrDefault(d => OfficeSystem.Holding(w, d.Id)?.HouseId == t.Id); if (def == null) return null;
        var who = w.Char(OfficeSystem.Holding(w, def.Id)!.CharacterId);
        var war = WarOnSenator(w, t.Id);
        OfficeSystem.Strip(w, def, $"the Senate has recalled {(who != null ? Pronoun.Him(who) : "the consul")} for making war on {(war != null ? w.House(war.HouseB)?.Name ?? "a house of the Senate" : "a house of the Senate")}, and the chair stands empty until the next election", false);
        w.WorldCounters["consul_recalled:" + t.Id] = w.Turn;   // a record on the world for the year in brief
        return who;
    }
}
