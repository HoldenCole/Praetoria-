using Praetoria.Core.Data;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>A consul takes command of the Reach's office hulls for the year, while the Reach is in a danger that would move the Senate to
/// emergency powers (ConsulSystem; persona playtest, round 2, D-01). Free.</summary>
public sealed class ConsulFleetCommand : ICommand
{
    private readonly OfficeCatalog _offices;
    public ConsulFleetCommand(string actorId, OfficeCatalog offices) { ActorId = actorId; _offices = offices; }
    public string ActorId { get; }
    public string Describe() => "take command of the Reach's fleet as consul";
    public string? Refusal(CommandContext ctx) => ConsulSystem.FleetRefusal(ctx.World, _offices, ctx.World.Char(ActorId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => ConsulSystem.TakeFleet(ctx.World, ctx.World.Char(ActorId)!);
}

/// <summary>A consul names the terms on which the Senate is to be asked for emergency powers: short, the custom, or wide (ConsulSystem;
/// persona playtest, round 2, D-01). Free; the motion that asks for them is moved in the chamber.</summary>
public sealed class EmergencyTermsCommand : ICommand
{
    private readonly OfficeCatalog _offices; private readonly string _terms;
    public EmergencyTermsCommand(string actorId, string terms, OfficeCatalog offices) { ActorId = actorId; _terms = terms; _offices = offices; }
    public string ActorId { get; }
    public string Describe() => $"name the {ConsulSystem.TermsName(_terms).ToLowerInvariant()} for emergency powers";
    public string? Refusal(CommandContext ctx) => ConsulSystem.TermsRefusal(ctx.World, _offices, ctx.World.Char(ActorId), _terms);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => ConsulSystem.NameTerms(ctx.World, ctx.World.Char(ActorId)!, _terms);
}
