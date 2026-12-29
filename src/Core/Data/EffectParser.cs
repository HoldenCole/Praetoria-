using System.Text.Json;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Data;

/// <summary>
/// Parses the JSON consequence mini-language into <see cref="IEffect"/> objects. Mirror of
/// <see cref="ConditionParser"/>. AI/authoring writes effects here; the engine can only do what
/// this vocabulary exposes, which is what keeps AI-written content from inventing balance
/// (GDD §15 "AI never invents consequences").
/// </summary>
public static class EffectParser
{
    public static IReadOnlyList<IEffect> ParseList(JsonElement array)
    {
        if (array.ValueKind == JsonValueKind.Undefined || array.ValueKind == JsonValueKind.Null)
            return Array.Empty<IEffect>();
        if (array.ValueKind != JsonValueKind.Array)
            throw new ContentException("Expected a JSON array of effects.");

        var list = new List<IEffect>();
        foreach (var el in array.EnumerateArray())
            list.Add(Parse(el));
        return list;
    }

    public static IEffect Parse(JsonElement el)
    {
        string type = ConditionParser.Req(el, "type").GetString()
            ?? throw new ContentException("Effect 'type' must be a string.");

        switch (type)
        {
            case "setWorldFlag":
                return new SetWorldFlagEffect(S(el, "flag"), B(el, "value", true));
            case "takeAim":
                return new Presentation.TakeAimEffect(S(el, "aim"));
            case "setCharFlag":
                return new SetCharFlagEffect(S(el, "role"), S(el, "flag"), B(el, "value", true));
            case "adjustRelationship":
                return new AdjustRelationshipEffect(S(el, "from"), S(el, "to"), I(el, "delta", 0));
            case "addBond":
                return new AddBondEffect(S(el, "from"), S(el, "to"), BondOf(el), I(el, "strength", 50));
            case "adjustSkill":
                return new AdjustSkillEffect(S(el, "role"), S(el, "skill"), I(el, "delta", 0));
            case "adjustStress":
                return new AdjustStressEffect(S(el, "role"), I(el, "delta", 0));
            case "leaveHouse":
                return new LeaveHouseEffect(S(el, "role"));
            case "adjustCounter":
                return new AdjustCounterEffect(S(el, "key"), I(el, "delta", 0));
            case "capitalTerms":
                return new CapitalTermsEffect(S(el, "terms"));
            case "upheaval":
                return new UpheavalEffect(Systems.Upheaval.Acts.Contains(S(el, "act")) ? S(el, "act") : throw new System.IO.InvalidDataException("upheaval: no such act as " + S(el, "act")), I(el, "n", 0), ConditionParser.OptStr(el, "role", ""), ConditionParser.OptStr(el, "with", ""), ConditionParser.OptStr(el, "flag", ""));
            case "ruse":
                return new RuseEffect(I(el, "works", 0), I(el, "traced", 0), el.TryGetProperty("drop", out var drop) && drop.ValueKind == System.Text.Json.JsonValueKind.True);
            case "readiness":
                return new ReadinessEffect(ConditionParser.OptStr(el, "role", "self"), I(el, "delta", 0));
            case "hullComesOver":
                return new HullComesOverEffect(ConditionParser.OptStr(el, "role", "foe"));
            case "road":
                return new RoadEffect(Systems.RoadSystem.Acts.Contains(S(el, "act")) ? S(el, "act") : throw new System.IO.InvalidDataException("road: no such act as " + S(el, "act")), I(el, "n", 1), ConditionParser.OptStr(el, "what", ""), ConditionParser.OptStr(el, "role", ""));
            case "law": return new LawEffect(Systems.LawLife.Answers.Contains(S(el, "act")) ? S(el, "act") : throw new System.IO.InvalidDataException("law: no such answer as " + S(el, "act")));   // the answer to a law defied (docs/LAW_AND_OFFICE.md)
            case "deed":
                return new DeedEffect(S(el, "of"), S(el, "act"));   // something done about one of the things that stir of themselves (docs/STIRRINGS.md)
            case "rush":
                return new RushEffect(Systems.RushSystem.Acts.Contains(S(el, "act")) ? S(el, "act") : throw new System.IO.InvalidDataException("rush: no such act as " + S(el, "act")), I(el, "n", 0));
            case "unlit":
                return new UnlitEffect(Systems.UnlitSystem.Acts.Contains(S(el, "act")) ? S(el, "act") : throw new System.IO.InvalidDataException("unlit: no such act as " + S(el, "act")), I(el, "n", 1), ConditionParser.OptStr(el, "what", ""));
            case "siegeClock":
                return new SiegeClockEffect(I(el, "delta", 0));
            case "loadTorpedoes":
                return new LoadTorpedoesEffect(ConditionParser.OptStr(el, "role", "self"));
            case "addTrait":
                return new AddTraitEffect(S(el, "role"), S(el, "trait"), ConditionParser.OptStr(el, "kind", "aptitude"));
            case "advanceCareer":
                return new AdvanceCareerEffect(S(el, "role"));
            case "kill":
                return new KillEffect(S(el, "role"), ConditionParser.OptStr(el, "by", ""));
            case "sellAtMarket":
                return new SellAtMarketEffect(ConditionParser.OptStr(el, "role", "self"), S(el, "resource"), I(el, "units", 1));
            case "sellVentures":
                return new SellVenturesEffect(ConditionParser.OptStr(el, "role", "self"), I(el, "of", 3), I(el, "pct", 100));
            case "lend":
                return new LendEffect(S(el, "role"), I(el, "amount", 0), I(el, "rate", 10));
            case "returnTheft":
                return new ReturnTheftEffect(S(el, "role"));
            case "adjustResource":
                return new AdjustResourceEffect(
                    ConditionParser.OptStr(el, "role", "self"), S(el, "resource"), I(el, "delta", 0));
            case "grantClaim":
                return new GrantClaimEffect(ConditionParser.OptStr(el, "role", "self"), S(el, "title"));
            case "revokeClaim":
                return new RevokeClaimEffect(ConditionParser.OptStr(el, "role", "self"), S(el, "title"));
            case "succeed":
                return new SucceedEffect(S(el, "role"));
            case "setUpbringing":
                return new SetUpbringingEffect(S(el, "role"), ConditionParser.OptStr(el, "course", ""));
            case "takeIn":
                return new TakeInEffect(S(el, "role"), ConditionParser.OptStr(el, "as", "companion"));
            case "caught":
                return new CaughtEffect(S(el, "role"), B(el, "leavePost", false));
            case "courtship":
                return new CourtshipEffect(ConditionParser.OptStr(el, "role", ""), I(el, "favour", 0), I(el, "consent", 0), I(el, "rival", 0));
            case "marriage":
                return new MarriageEffect(ConditionParser.OptStr(el, "role", "self"), I(el, "warmth", 0));
            case "beginCourtship":
                return new BeginCourtshipEffect(ConditionParser.OptStr(el, "suitor", "self"), S(el, "target"), I(el, "favour", 0));
            case "adjustLegitimacy":
                return new AdjustLegitimacyEffect(ConditionParser.OptStr(el, "role", "self"), I(el, "delta", 0));
            case "adjustNation":
                return new AdjustNationEffect(S(el, "nation"), I(el, "delta", 0));
            case "setTitle":
                return new SetTitleEffect(ConditionParser.OptStr(el, "role", "self"), S(el, "title"));
            case "joinBloc":
                return new JoinBlocEffect(S(el, "bloc"));
            case "declareWar":
                return new DeclareWarEffect(S(el, "role"));
            case "peaceTerms":
                return new PeaceTermsEffect(S(el, "role"), ConditionParser.OptStr(el, "kind", "white"));
            case "makePeace":
                return new MakePeaceEffect(S(el, "role"));
            case "note":
                return new NoteEffect(ConditionParser.OptStr(el, "role", "self"), ConditionParser.OptStr(el, "kind", "table"), S(el, "text"));
            case "log":
                return new LogEffect(S(el, "text"));

            default:
                throw new ContentException($"Unknown effect type '{type}'.");
        }
    }

    private static string S(JsonElement el, string n) => ConditionParser.Str(el, n);
    private static int I(JsonElement el, string n, int f) => ConditionParser.Int(el, n, f);
    private static bool B(JsonElement el, string n, bool f) => ConditionParser.Bool(el, n, f);

    private static BondType BondOf(JsonElement el) => (S(el, "bond").ToLowerInvariant()) switch
    {
        "blood" => BondType.Blood,
        "sworn" => BondType.Sworn,
        "marriage" => BondType.Marriage,
        _ => throw new ContentException("addBond 'bond' must be 'blood', 'sworn', or 'marriage'.")
    };
}
