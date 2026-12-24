using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Begin paying court (docs/MARRIAGE.md): the head, or one of the house, to someone of another house. Between children of
/// six and over it is the families sounding each other out about a promise.</summary>
public sealed class CourtCommand : ICommand
{
    private readonly string _suitorId, _targetId;
    public CourtCommand(string actorId, string suitorId, string targetId) { ActorId = actorId; _suitorId = suitorId; _targetId = targetId; }
    public string ActorId { get; }
    public string Describe() => $"court {_targetId} for {_suitorId}";
    public string? Refusal(CommandContext ctx) { var w = ctx.World; return CourtshipSystem.BeginRefusal(w, w.Char(ActorId), w.Char(_suitorId), w.Char(_targetId)); }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; CourtshipSystem.Begin(w, w.Char(_suitorId)!, w.Char(_targetId)!); }
}

/// <summary>Look further afield for a match for one of the house, when nearly everyone who could be matched with them is wed
/// (<see cref="CourtshipSystem.FindAfield"/>): a house at peace with yours brings forward someone of a lesser branch.</summary>
public sealed class SeekMatchCommand : ICommand
{
    private readonly string _suitorId; private readonly Creation.NameCatalog _names;
    public SeekMatchCommand(string actorId, string suitorId, Creation.NameCatalog names) { ActorId = actorId; _suitorId = suitorId; _names = names; }
    public string ActorId { get; }
    public string Describe() => $"look further afield for {_suitorId}";
    public string? Refusal(CommandContext ctx) { var w = ctx.World; return CourtshipSystem.AfieldRefusal(w, w.Char(ActorId), w.Char(_suitorId), ctx.PoolsOf(ActorId)); }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = CourtshipSystem.AfieldInfluence });
        var found = CourtshipSystem.FindAfield(w, w.Char(ActorId)!, w.Char(_suitorId)!, _names, ctx.Rng);
        if (w.Char(ActorId)!.HouseId == w.Protagonist?.HouseId) w.Tell("good", $"{w.House(found.HouseId)?.Name} has brought forward {found.Name}, {found.Age}, for {w.Char(_suitorId)!.Name}: Dynasty, Marriages.", "dynasty:marriages");
    }
}

/// <summary>The year's one act for a courtship: time together (free: an evening is nobody's business but yours), a gift (credits), the case put to the family
/// (2 influence), or word put about against a rival (1 agent).</summary>
public sealed class WooCommand : ICommand
{
    private readonly string _courtshipId, _act;
    public WooCommand(string actorId, string courtshipId, string act) { ActorId = actorId; _courtshipId = courtshipId; _act = act; }
    public string ActorId { get; }
    public string Describe() => $"{_act} for {_courtshipId}";
    /// <summary>"send a gift to Kessa Vane" (docs/PERSONA_PLAYTEST.md, round 1, A-03).</summary>
    public string Said(World w)
    {
        var c = w.Courtships.FirstOrDefault(x => x.Id == _courtshipId); string who = c != null ? w.Char(c.Incoming ? c.SuitorId : c.TargetId)?.Name ?? "the match" : "the match";
        return _act switch
        {
            CourtshipSystem.ActTime => $"spend time with {who}", CourtshipSystem.ActGift => $"send a gift to {who}",
            CourtshipSystem.ActFamily => $"put the case to the family of {who}", CourtshipSystem.ActRival => $"put word about against the rival for {who}",
            _ => Describe(),
        };
    }
    public static IReadOnlyDictionary<string, int> Cost(string act) => act switch
    {
        CourtshipSystem.ActFamily => new Dictionary<string, int> { [Pool.Influence] = 2 },
        CourtshipSystem.ActRival => new Dictionary<string, int> { [Pool.Agents] = 1 },
        _ => new Dictionary<string, int>()
    };
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var c = w.Courtships.FirstOrDefault(x => x.Id == _courtshipId);
        if (c == null || w.Char(c.SuitorId)?.HouseId != w.Char(ActorId)?.HouseId) return "no such suit";
        var no = CourtshipSystem.ActRefusal(w, c, _act); if (no != null) return no;
        return ctx.PoolsOf(ActorId).Short(Cost(_act));
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; ctx.PoolsOf(ActorId).Spend(Cost(_act));
        CourtshipSystem.Act(w, w.Courtships.First(x => x.Id == _courtshipId), _act);
    }
}

/// <summary>Settle a suit. <see cref="Propose"/> puts the match and its terms to the other family (or accepts a suit they brought);
/// <see cref="Elope"/> marries without their leave; <see cref="BreakOff"/> drops it or breaks a promise; <see cref="Refuse"/>
/// declines a suit brought for one of your kin.</summary>
public sealed class SettleSuitCommand : ICommand
{
    public const string Propose = "propose", Elope = "elope", BreakOff = "break", Refuse = "refuse", Wait = "wait";
    private readonly string _courtshipId, _how, _dowry, _childrenTo;
    public SettleSuitCommand(string actorId, string courtshipId, string how, string dowry = CourtshipSystem.Customary, string childrenTo = "")
    { ActorId = actorId; _courtshipId = courtshipId; _how = how; _dowry = dowry; _childrenTo = childrenTo; }
    public string ActorId { get; }
    public string Describe() => $"{_how} {_courtshipId}";
    public string Said(World w)
    {
        var c = w.Courtships.FirstOrDefault(x => x.Id == _courtshipId); string who = c != null ? w.Char(c.Incoming ? c.SuitorId : c.TargetId)?.Name ?? "the match" : "the match";
        return _how switch
        {
            Propose => $"ask for the hand of {who}", Elope => $"elope with {who}", BreakOff => $"break off the courtship of {who}",
            Refuse => $"refuse the suit of {who}", Wait => $"bid {who} wait", _ => Describe(),
        };
    }
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var c = w.Courtships.FirstOrDefault(x => x.Id == _courtshipId); var actor = w.Char(ActorId);
        if (c == null || actor?.Alive != true) return "no such suit";
        string ourSide = c.Incoming ? c.TargetId : c.SuitorId;
        if (w.Char(ourSide)?.HouseId != actor.HouseId) return "no such suit";
        return _how switch
        {
            Propose => c.Betrothed ? "the match is agreed" : c.AskedTurn >= w.Turn ? "they have given their answer for this year" : CourtshipSystem.DowryRefusal(w, c, _dowry),
            Elope => CourtshipSystem.ElopeRefusal(w, c),
            BreakOff => c.Incoming ? "it is their suit to drop" : null,
            Refuse => c.Incoming ? null : "it is your own suit",
            Wait => CourtshipSystem.WaitRefusal(w, c),
            _ => "no such way to settle it"
        };
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var c = w.Courtships.First(x => x.Id == _courtshipId);
        switch (_how)
        {
            case Wait: CourtshipSystem.TellToWait(w, c); break;
            case Propose:
                if (!CourtshipSystem.Propose(w, c, _dowry, _childrenTo)) c.AskedTurn = w.Turn;
                break;
            case Elope: CourtshipSystem.Elope(w, c); break;
            case BreakOff: CourtshipSystem.BreakOff(w, c); break;
            case Refuse: CourtshipSystem.RefuseSuit(w, c); break;
        }
    }
}

/// <summary>Give your own marriage a season's attention (free, once a year), or end it. The marriages of the rest of the
/// house are theirs.</summary>
public sealed class MarriageCommand : ICommand
{
    public const string Tend = "tend", Divorce = "divorce";
    private readonly string _whoId, _what;
    public MarriageCommand(string actorId, string whoId, string what) { ActorId = actorId; _whoId = whoId; _what = what; }
    public string ActorId { get; }
    public string Describe() => $"{_what} the marriage of {_whoId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var head = w.Char(ActorId); var who = w.Char(_whoId);
        if (head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId) return "not of your house";
        if (who.Id != head.Id && DynastySystem.Spouse(w, head)?.Id == who.Id) who = head;   /* the head's own marriage, named by the spouse who now lives in the house */
        if (who.Id != head.Id) return "their marriage is their own";
        if (_what == Divorce) return CourtshipSystem.DivorceRefusal(w, head, who);
        return CourtshipSystem.TendRefusal(w, who);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var who = w.Char(_whoId)!; if (w.Char(ActorId) is { } head && who.Id != head.Id && DynastySystem.Spouse(w, head)?.Id == who.Id) who = head;
        if (_what == Divorce) CourtshipSystem.Divorce(w, who);
        else CourtshipSystem.Tend(w, who);
    }
}

/// <summary>The head names a child of theirs born as the last year turned (Systems.NamingSystem).</summary>
public sealed class NameChildCommand : ICommand
{
    private readonly string _childId, _given, _whose;
    public NameChildCommand(string actorId, string childId, string given, string whose) { ActorId = actorId; _childId = childId; _given = given; _whose = whose; }
    public string ActorId { get; }
    public string Describe() => $"name {_childId} {_given}";
    public string Said(World w) => "the name you gave";
    public string? Refusal(CommandContext ctx) => ActorId != ctx.World.ProtagonistId ? "it is for the parent to say" : NamingSystem.Refusal(ctx.World, _childId, _given);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => NamingSystem.Name(ctx.World, _childId, _given, _whose);
}

/// <summary>An evening asked of one of the head's own, a friend or a rival (Presentation.Evenings): one a year, and it costs nothing.</summary>
public sealed class AskEveningCommand : ICommand
{
    private readonly string _with;
    public AskEveningCommand(string actorId, string with) { ActorId = actorId; _with = with; }
    public string ActorId { get; }
    public string Describe() => $"an evening with {_with}";
    public string Said(World w) => $"the evening with {w.Char(_with)?.Name}";
    public string? Refusal(CommandContext ctx) => ActorId != ctx.World.ProtagonistId || ctx.World.Char(_with) is not { } c ? "" : Presentation.Evenings.AskRefusal(ctx.World, c);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => Presentation.Evenings.Ask(ctx.World, ctx.World.Char(_with)!);
}

/// <summary>What the head says on an evening with the one they court or married (Presentation.Evenings): one of three replies.</summary>
public sealed class EveningCommand : ICommand
{
    private readonly int _reply;
    public EveningCommand(string actorId, int reply) { ActorId = actorId; _reply = reply; }
    public string ActorId { get; }
    public string Describe() => $"evening reply {_reply}";
    public string Said(World w) => Presentation.Evenings.Waiting(w) is { } e ? $"what you said to {e.With.Name}" : "what you said";
    public string? Refusal(CommandContext ctx) => ActorId != ctx.World.ProtagonistId || _reply is < 0 or > 2 || Presentation.Evenings.Waiting(ctx.World) == null ? "the evening is over" : null;
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => Presentation.Evenings.Answer(ctx.World, _reply);
}
