using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>
/// What clout buys (docs/WEALTH.md, "What clout buys"; the persona playtest: "Clout piles up with nothing to spend it on"). The house's
/// political capital in store, spent on a person's goodwill or an estate's backing, once of each kind a year:
/// <list type="bullet">
/// <item><b>favour</b>: the head of another house thinks <see cref="FavourRegard"/> better of you.</item>
/// <item><b>estates</b>: every estate backs your laws: its regard is pushed <see cref="EstatesPush"/> up, and wears off a little a year.</item>
/// <item><b>governor</b>: the governor of one of your worlds thinks <see cref="GovernorRegard"/> better of you (a loyal governor neither skims nor sells the world).</item>
/// <item><b>court</b>: every praetor on the bench thinks <see cref="CourtRegard"/> better of you, which leans a doubtful suit your way.</item>
/// </list>
/// RNG-free.
/// </summary>
public sealed class SpendCloutCommand : ICommand
{
    public const string Favour = "favour", Estates = "estates", Governor = "governor", Court = "court";
    public static readonly string[] Kinds = { Favour, Estates, Governor, Court };
    public const int FavourRegard = 20, EstatesPush = 15, GovernorRegard = 25, CourtRegard = 20;
    /// <summary>What each costs in clout.</summary>
    public static int Price(string kind) => kind switch { Favour => 6, Estates => 10, Governor => 4, Court => 8, _ => 0 };
    public static string Name(string kind) => kind switch
    {
        Favour => "a favour from a house", Estates => "the estates' backing for your laws", Governor => "a governor's loyalty", Court => "the ear of the praetors", _ => kind
    };
    public static string Effect(string kind) => kind switch
    {
        Favour => $"its head thinks {FavourRegard} better of you",
        Estates => $"every estate's regard for your laws +{EstatesPush}, wearing off a little a year",
        Governor => $"the governor thinks {GovernorRegard} better of you, and neither skims nor sells the world",
        Court => $"every praetor thinks {CourtRegard} better of you, which leans a doubtful suit your way",
        _ => ""
    };
    public static string UsedKey(string kind, string houseId) => $"clout_{kind}:{houseId}";

    private readonly string _kind, _targetId; private readonly PolicyCatalog _policies;
    /// <param name="targetId">The house (favour) or the world (governor) it is spent on; "" for the estates and the court.</param>
    public SpendCloutCommand(string actorId, string kind, string targetId, PolicyCatalog? policies = null) { ActorId = actorId; _kind = kind; _targetId = targetId; _policies = policies ?? PolicyCatalog.Empty; }
    public string ActorId { get; }
    public string Describe() => $"spend clout on {_kind} {_targetId}".Trim();
    public string Said(World w) => $"Spend {Price(_kind)} clout on {Name(_kind)}{(Target(w) is { Length: > 0 } t ? ": " + t : "")}";
    private string Target(World w) => _kind == Favour ? w.House(_targetId)?.Name ?? "" : _kind == Governor ? w.Holdings.GetValueOrDefault(_targetId)?.Name ?? "" : "";

    /// <summary>Those whose regard it buys: the head of the house, the governor of the world, the praetors on the bench.</summary>
    public static List<Character> Whose(World w, string kind, string targetId, string houseId) => kind switch
    {
        Favour => w.House(targetId) is { } h && Economy.HeadOf(w, h) is { Alive: true } hd ? new List<Character> { hd } : new List<Character>(),
        Governor => w.Holdings.GetValueOrDefault(targetId) is { } hold && hold.OwnerId == houseId && w.Char(hold.GovernorId) is { Alive: true } gov ? new List<Character> { gov } : new List<Character>(),
        Court => w.Magistrates.Concat(w.Offices).Where(o => o.OfficeId == LadderSystem.Praetor).Select(o => w.Char(o.CharacterId)).Where(c => c is { Alive: true } && c.HouseId != houseId).Select(c => c!).DistinctBy(c => c.Id).ToList(),
        _ => new List<Character>()
    };

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no one to spend it";
        if (Price(_kind) == 0) return "nothing to buy";
        if (w.Counter(UsedKey(_kind, house.Id)) == w.Turn) return "spent on that already this year";
        if (house.Treasury.Influence < Price(_kind)) return $"needs {Price(_kind)} clout";
        switch (_kind)
        {
            case Favour:
                if (_targetId == house.Id || w.House(_targetId) is not { } other || World.Outsider(other.Id)) return "choose a house";
                if (w.AtWar(house.Id, other.Id)) return $"you are at war with {other.Name}";
                if (Whose(w, _kind, _targetId, house.Id).Count == 0) return $"{other.Name} has no head to ask";
                break;
            case Governor:
                var hold = w.Holdings.GetValueOrDefault(_targetId);
                if (hold == null || hold.OwnerId != house.Id) return "choose one of your worlds";
                if (hold.GovernorId == actor.Id || Whose(w, _kind, _targetId, house.Id).Count == 0) return "you govern it yourself";
                break;
            case Court:
                if (Whose(w, _kind, _targetId, house.Id).Count == 0) return "no praetor sits who is not of your house";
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
        else
        {
            int by = _kind switch { Favour => FavourRegard, Governor => GovernorRegard, _ => CourtRegard };
            foreach (var c in Whose(w, _kind, _targetId, house.Id)) { var rel = w.Relationship(c.Id, actor.Id); rel.Disposition = Math.Clamp(rel.Disposition + by, -100, 100); }
        }
        w.Log($"{actor.Name} spends {Price(_kind)} clout on {Name(_kind)}{(Target(w) is { Length: > 0 } t ? ": " + t : "")}.");
    }
}
