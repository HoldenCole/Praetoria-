using Praetoria.Core.Commands;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The accounts kept for the player (docs/HOUSEHOLD.md, "Kept by your steward"). The story buyer of the price trend, 2026-12-24: "I came for the
/// people, and every year I am handed a ledger." With <see cref="World.StewardKeeps"/> on, a steward who is nobody's kin does each year what the
/// named steward and marshal of the council would: begins one work, buys the fuel and refits what is in port, always leaving a year's outgoings
/// and more in the treasury. A post the player fills by name is that person's own, and this steward leaves it alone.
/// </summary>
public sealed partial class HouseholdSystem
{
    /// <summary>What the kept accounts always leave in the treasury, in hundreds of credits, over a year's outgoings.</summary>
    public const int KeptOver = 25;

    /// <summary>The steward's post and who does its work: the council's when it is filled; else, with the accounts kept for the player, the
    /// steward without a name, whose orders are given in the head's own; else nobody.</summary>
    private (Duty? d, Character? holder) StewardOf(World w, House house)
    {
        if (house.Duty(Steward) is { } d) return (d, w.Char(d.HolderId));
        return KeptFor(w, house) && Economy.HeadOf(w, house) is { Alive: true } head ? (Keep(w, house, head), head) : (null, null);
    }
    /// <summary>The accounts of this house are kept for the player: their own house, with the setting on.</summary>
    public static bool KeptFor(World w, House house) => w.StewardKeeps && w.Protagonist is { } p && p.HouseId == house.Id && !w.InAcademy;
    private Duty Keep(World w, House house, Character head)
    {
        var kept = house.Kept ??= new Duty { Role = Steward, Since = w.Turn };
        kept.HolderId = head.Id; kept.Reserve = KeptOver + (int)Math.Clamp(HouseAccounts.Total(HouseAccounts.Outgoings(w, _holdings, house)).Credits, 0, 1000);
        return kept;
    }
    /// <summary>How many works a steward begins this year: by their skill; one, for the steward without a name.</summary>
    private static int ActsOf(World w, House house, Character holder, Duty d) => ReferenceEquals(d, house.Kept) ? 1 : StewardActsThisYear(w, holder);

    private void KeepAccounts(World w, House house, Character p, CommandExecutor executor, CommandContext ctx)
    {
        if (!KeptFor(w, house)) { house.Kept = null; return; }
        if (Economy.HeadOf(w, house) is not { Alive: true } head) return;
        var kept = Keep(w, house, head); var did = new List<string>();
        if (house.Duty(Marshal) == null)
        {
            var m = new Duty { Role = Marshal, HolderId = head.Id, Reserve = 0 }; MarshalActs(w, house, head, m, executor, ctx);
            if (m.LastReport.StartsWith("Bought", StringComparison.Ordinal) || m.LastReport.StartsWith("Put", StringComparison.Ordinal)) did.Add(m.LastReport);
        }
        if (house.Duty(Steward) == null)
        {
            StewardActs(w, house, head, kept, executor, ctx);
            if (kept.LastReport.StartsWith("Began ", StringComparison.Ordinal) && !kept.LastReport.StartsWith("Began nothing", StringComparison.Ordinal) || kept.LastReport.StartsWith("Enlarged", StringComparison.Ordinal)) did.Insert(0, kept.LastReport);
        }
        kept.LastReport = did.Count > 0 ? string.Join(" ", did) : "Nothing wanted doing that the treasury could spare the money for.";
        if (did.Count > 0) w.Tell("info", $"Your steward's year: {string.Join(" ", did)} {KeptSays[(int)(Hash(house.Id + ":kept:" + w.Turn) % KeptSays.Length)]}", "house:council");
    }
    /// <summary>How the steward without a name signs off the year's accounts.</summary>
    private static readonly string[] KeptSays =
    {
        "“You need not read the rest,” the note ends. “I have.”", "“The rest is candles and rope.”", "“Nothing in it that should keep you from your dinner.”",
        "“I have put the long version in the drawer where you put the last one.”", "“If you want it done otherwise, say so before the year turns.”", "“It balances. I did it twice.”",
        "“I would sooner have spent less, but the roof would not have.”", "“There is enough left to be unlucky once.”",
    };
}
