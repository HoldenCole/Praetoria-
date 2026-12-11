using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>
/// What clout buys (docs/WEALTH.md, "What clout buys"; the persona playtest: "Clout piles up with nothing to spend it on"). The house's
/// political capital in store, spent on a person's goodwill or an estate's backing, once of each kind a year:
/// <list type="bullet">
/// <item><b>favour</b>: the head of another house thinks <see cref="FavourRegard"/> better of you: their goodwill, not a favour owed.</item>
/// <item><b>estates</b>: every estate backs your laws: its regard is pushed <see cref="EstatesPush"/> up, and wears off a little a year.</item>
/// <item><b>governor</b>: the governor of one of your worlds thinks <see cref="GovernorRegard"/> better of you (a loyal governor neither skims nor sells the world).</item>
/// <item><b>court</b>: every praetor on the bench thinks <see cref="CourtRegard"/> better of you, which leans a doubtful suit your way.</item>
/// <item><b>calm</b>: one of your worlds' unrest falls by <see cref="CalmUnrest"/> (the persona loop, round 2, L-08: "a world's unrest calmed").</item>
/// <item><b>vote</b>: another house owes you a favour, called in as its vote for your next motion (L-08: "the estates' backing for a motion").</item>
/// </list>
/// What the favour, the governor and the praetors buy is regard bought (<see cref="BoughtRegard"/>): noted by name and year, it does not
/// stack, it is only topped back up to its figure when bought again, and it fades over <see cref="BoughtRegard.FadeYears"/> years.
/// When the store passes <see cref="Presentation.CloutUses.BestAt"/>, the House window and the top bar say its best use now (<see cref="Presentation.CloutUses.Best"/>).
/// RNG-free.
/// </summary>
public sealed class SpendCloutCommand : ICommand
{
    public const string Favour = "favour", Estates = "estates", Governor = "governor", Court = "court", Calm = "calm", Vote = "vote";
    public static readonly string[] Kinds = { Favour, Vote, Estates, Governor, Calm, Court };
    public const int FavourRegard = 20, EstatesPush = 15, GovernorRegard = 25, CourtRegard = 20, CalmUnrest = 15;
    /// <summary>What each costs in clout.</summary>
    public static int Price(string kind) => kind switch { Favour => 6, Estates => 10, Governor => 4, Court => 8, Calm => 5, Vote => 12, _ => 0 };
    public static string Name(string kind) => kind switch
    {
        Favour => "the goodwill of a house's head", Estates => "the estates' backing for your laws", Governor => "a governor's loyalty", Court => "the ear of the praetors",
        Calm => "a world's unrest calmed", Vote => "a house's vote for your next motion", _ => kind
    };
    public static string Effect(string kind) => kind switch
    {
        Favour => $"its head thinks {FavourRegard} better of you, fading by {BoughtRegard.Step(Favour)} a year; bought again, it is topped up to {FavourRegard}, never past it",
        Estates => $"every estate's regard for your laws +{EstatesPush}, wearing off a little a year",
        Governor => $"the governor thinks {GovernorRegard} better of you, and neither skims nor sells the world; it fades by {BoughtRegard.Step(Governor)} a year",
        Court => $"every praetor thinks {CourtRegard} better of you, which leans a doubtful suit your way; it fades by {BoughtRegard.Step(Court)} a year",
        Calm => $"the world's unrest −{CalmUnrest}: largesse, a feast day and a governor seen in the streets",
        Vote => "it owes your house a favour, called in as its vote for the next motion your house moves (You, Promises)",
        _ => ""
    };
    public static string UsedKey(string kind, string houseId) => $"clout_{kind}:{houseId}";

    private readonly string _kind, _targetId; private readonly PolicyCatalog _policies;
    /// <param name="targetId">The house (favour, vote) or the world (governor, calm) it is spent on; "" for the estates and the court.</param>
    public SpendCloutCommand(string actorId, string kind, string targetId, PolicyCatalog? policies = null) { ActorId = actorId; _kind = kind; _targetId = targetId; _policies = policies ?? PolicyCatalog.Empty; }
    public string ActorId { get; }
    public string Describe() => $"spend clout on {_kind} {_targetId}".Trim();
    public string Said(World w) => $"Spend {Price(_kind)} clout on {Name(_kind)}{(Target(w) is { Length: > 0 } t ? ": " + t : "")}";
    private string Target(World w) => _kind is Favour or Vote ? w.House(_targetId)?.Name ?? "" : _kind is Governor or Calm ? w.Holdings.GetValueOrDefault(_targetId)?.Name ?? "" : "";
    /// <summary>Does this kind take a house, or one of your worlds?</summary>
    public static bool TakesHouse(string kind) => kind is Favour or Vote;
    public static bool TakesWorld(string kind) => kind is Governor or Calm;

    /// <summary>Those whose regard it buys: the head of the house, the governor of the world, the praetors on the bench.</summary>
    public static List<Character> Whose(World w, string kind, string targetId, string houseId) => kind switch
    {
        Favour => w.House(targetId) is { } h && Economy.HeadOf(w, h) is { Alive: true } hd ? new List<Character> { hd } : new List<Character>(),
        Governor => w.Holdings.GetValueOrDefault(targetId) is { } hold && hold.OwnerId == houseId && w.Char(hold.GovernorId) is { Alive: true } gov ? new List<Character> { gov } : new List<Character>(),
        Court => w.Magistrates.Concat(w.Offices).Where(o => o.OfficeId == LadderSystem.Praetor).Select(o => w.Char(o.CharacterId)).Where(c => c is { Alive: true } && c.HouseId != houseId).Select(c => c!).DistinctBy(c => c.Id).ToList(),
        _ => new List<Character>()
    };

    /// <summary>What it buys now, for the one it is spent on, where clout has bought of them before and it would only top that up:
    /// "Livia Aurelian thinks 4 better of you: 16 of the last stands still". "" where it buys the whole figure, or buys no regard.</summary>
    public string Gives(World w)
    {
        if (_kind is not (Favour or Governor or Court) || w.Char(ActorId) is not { } actor || w.House(actor.HouseId) is not { } house) return "";
        var whose = Whose(w, _kind, _targetId, house.Id); if (whose.Count == 0) return "";
        int figure = BoughtRegard.Figure(_kind);
        if (whose.All(c => BoughtRegard.Adds(w, _kind, c.Id, actor.Id) == figure)) return "";
        if (whose.Count == 1) { var c = whose[0]; int adds = BoughtRegard.Adds(w, _kind, c.Id, actor.Id); return $"{c.Name} thinks {adds} better of you: {figure - adds} of the last stands still"; }
        return $"the praetors think {whose.Min(c => BoughtRegard.Adds(w, _kind, c.Id, actor.Id))} to {figure} better of you: some of the last stands still";
    }

    public string? Refusal(CommandContext ctx) => RefusalIn(ctx.World);
    /// <summary>The same, read from the world alone (for the best use: <see cref="Presentation.CloutUses.Best"/>).</summary>
    public string? RefusalIn(World w)
    {
        var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no one to spend it";
        if (Price(_kind) == 0) return "nothing to buy";
        if (w.Counter(UsedKey(_kind, house.Id)) == w.Turn) return "spent on that already this year";
        if (house.Treasury.Influence < Price(_kind)) return $"needs {Price(_kind)} clout";
        switch (_kind)
        {
            case Favour:
                if (_targetId == house.Id || w.House(_targetId) is not { } other || World.Outsider(other.Id)) return "choose a house";
                if (w.AtWar(house.Id, other.Id)) return $"you are at war with {other.Name}";
                if (Whose(w, _kind, _targetId, house.Id) is not [var hd]) return $"{other.Name} has no head to ask";
                if (BoughtRegard.Adds(w, _kind, hd.Id, actor.Id) == 0) return $"{hd.Name} has your goodwill still, whole";
                break;
            case Governor:
                var hold = w.Holdings.GetValueOrDefault(_targetId);
                if (hold == null || hold.OwnerId != house.Id) return "choose one of your worlds";
                if (hold.GovernorId == actor.Id || Whose(w, _kind, _targetId, house.Id) is not [var gov]) return "you govern it yourself";
                if (BoughtRegard.Adds(w, _kind, gov.Id, actor.Id) == 0) return $"{gov.Name}'s loyalty stands whole still";
                break;
            case Court:
                if (Whose(w, _kind, _targetId, house.Id) is not { Count: > 0 } praetors) return "no praetor sits who is not of your house";
                if (praetors.All(c => BoughtRegard.Adds(w, _kind, c.Id, actor.Id) == 0)) return "the praetors' ear is yours still";
                break;
            case Calm:
                var world = w.Holdings.GetValueOrDefault(_targetId);
                if (world == null || world.OwnerId != house.Id || !world.IsPlanet) return "choose one of your worlds";
                if (world.Unrest <= 0) return $"{world.Name} is quiet already";
                break;
            case Vote:
                if (_targetId == house.Id || w.House(_targetId) is not { } voter || World.Outsider(voter.Id)) return "choose a house";
                if (w.AtWar(house.Id, voter.Id)) return $"you are at war with {voter.Name}";
                if (WealthSystem.FavourOwed(w, voter.Id, house.Id)) return $"{voter.Name} owes you a favour already";
                if (Economy.HeadOf(w, voter) == null) return $"{voter.Name} has no head to ask";
                break;
            case Estates:
                if (_policies.Estates.Count == 0) return "no estates in this age";
                if (house.Id != w.Protagonist?.HouseId) return "only your own house's estates";
                break;
        }
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var house = w.House(actor.HouseId)!;
        house.Treasury.Influence -= Price(_kind); w.WorldCounters[UsedKey(_kind, house.Id)] = w.Turn;
        if (_kind == Estates)
            foreach (var e in _policies.Estates) { string key = "estate_offset:" + e.Id; w.WorldCounters[key] = Math.Clamp(w.Counter(key) + EstatesPush, -100, 100); }
        else if (_kind == Calm) { var world = w.Holdings[_targetId]; world.Unrest = Math.Max(0, world.Unrest - CalmUnrest); }
        else if (_kind == Vote) WealthSystem.OweFor(w, _targetId, house.Id);
        else
        {
            // regard bought: topped up to its figure, noted by name and year, fading (BoughtRegard)
            string deed = $"{actor.Name} spent {Price(_kind)} clout on it.";
            foreach (var c in Whose(w, _kind, _targetId, house.Id)) BoughtRegard.Buy(w, _kind, c.Id, actor.Id, deed);
        }
        w.Log($"{actor.Name} spends {Price(_kind)} clout on {Name(_kind)}{(Target(w) is { Length: > 0 } t ? ": " + t : "")}.");
    }
}
