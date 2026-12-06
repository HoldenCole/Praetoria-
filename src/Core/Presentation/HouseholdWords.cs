using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What the things a head can do with a child of the house are for, said on the button (docs/PLAYTHROUGH.md, Easy: "what
/// fostering is for"). Each clause is a rule: a hidden child cannot be bound into a report, courted or reached by a knife.</summary>
public static class HouseholdWords
{
    /// <summary>The words on the button; <paramref name="child"/>, when known, is he or she by sex (the persona loop, round 2, A-01: "While
    /// they are away no knife can find them" of a named child).</summary>
    public static string Tip(string optionId, Character? child = null)
    {
        string he = child != null ? Pronoun.He(child) : "they", him = child != null ? Pronoun.Him(child) : "them", his = child != null ? Pronoun.His(child) : "their";
        string He = child != null ? Pronoun.HeCap(child) : "They", His = child != null ? Pronoun.HisCap(child) : "Their";
        string Is = child != null ? Pronoun.Is(child) : "are", Come = child != null ? Pronoun.Verb(child, "come", "comes") : "come";
        return optionId switch
        {
            "foster" => $"Sent to be raised far from the capital under another name. While {he} {Is} away no knife can find {him}, no feud can reach {him} and no report can name {him}; {he} cannot be promised in a match either. {His} schooling goes on. {He} {Come} home of {(child != null ? Pronoun.Himself(child) : "themselves")} at {DynastySystem.AgeOfMajority}, or when you recall {him}. Costs 1 agent this year.",
            "recall" => $"Brought home before {his} time: at your table again, and within reach of everything a child of the house is within reach of.",
            _ => "",
        };
    }
}
