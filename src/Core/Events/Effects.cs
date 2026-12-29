using Praetoria.Core.Systems;
using Praetoria.Core.State;

namespace Praetoria.Core.Events;

// The concrete consequence vocabulary (BuildSpec §4, GDD §15 L3). Each maps to one JSON "type".
// Crucially includes flag/gate arming and relationship writes — the levers that make a *different*
// event eligible later. Effects never invent balance numbers beyond what data specifies.

/// <summary>Set/clear a world flag. JSON: { "type": "setWorldFlag", "flag": "x", "value": true }.</summary>
public sealed class SetWorldFlagEffect : IEffect
{
    public string Flag { get; }
    public bool Value { get; }
    public SetWorldFlagEffect(string flag, bool value) { Flag = flag; Value = value; }
    public void Apply(EvalContext ctx)
    {
        if (Value) ctx.World.WorldFlags.Add(Flag);
        else ctx.World.WorldFlags.Remove(Flag);
    }
}

/// <summary>What a nation beyond the Reach thinks of the Reach, moved by an answer (−100 to +100; docs/BEYOND.md, "The far neighbours"):
/// its ports close at −30 and a warlike one raids. Nothing where the nation is not in this game or has fallen.
/// JSON: { "type": "adjustNation", "nation": "veyran", "delta": 10 }.</summary>
public sealed class AdjustNationEffect : IEffect
{
    public string NationId { get; }
    public int Delta { get; }
    public AdjustNationEffect(string nationId, int delta) { NationId = nationId; Delta = delta; }
    public void Apply(EvalContext ctx)
    { if (ctx.World.Nations.FirstOrDefault(n => n.Id == NationId && !n.Fallen) is { } n) n.Disposition = Math.Clamp(n.Disposition + Delta, -100, 100); }
}

/// <summary>Set/clear a per-character flag (arm a personal gate). JSON: { "type": "setCharFlag", "role": "rival", "flag": "feud", "value": true }.</summary>
public sealed class SetCharFlagEffect : IEffect
{
    public string Role { get; }
    public string Flag { get; }
    public bool Value { get; }
    public SetCharFlagEffect(string role, string flag, bool value) { Role = role; Flag = flag; Value = value; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c == null) return;
        if (Value) c.Flags.Add(Flag);
        else c.Flags.Remove(Flag);
    }
}

/// <summary>Nudge directed disposition (clamped −100..100). JSON: { "type": "adjustRelationship", "from": "self", "to": "rival", "delta": -20 }.</summary>
public sealed class AdjustRelationshipEffect : IEffect
{
    public string From { get; }
    public string To { get; }
    public int Delta { get; }
    public AdjustRelationshipEffect(string from, string to, int delta) { From = from; To = to; Delta = delta; }
    public void Apply(EvalContext ctx)
    {
        if (!ctx.Binding.TryGet(From, out var f) || !ctx.Binding.TryGet(To, out var t)) return;
        Systems.RegardBook.Move(ctx.World, f, t, Delta, Systems.RegardBook.Report, ctx.EventId);
    }
}

/// <summary>Forge/upgrade a formal bond. JSON: { "type": "addBond", "from": "self", "to": "ally", "bond": "sworn", "strength": 40 }.
/// Blood and sworn bonds are directed (A may swear to B without B swearing back). A <b>marriage</b> is
/// inherently mutual, so it is written on both edges — the dynasty layer (births, the <c>bond</c>
/// condition read from either side) sees it whichever spouse an event happened to bind as "from".</summary>
public sealed class AddBondEffect : IEffect
{
    public string From { get; }
    public string To { get; }
    public BondType Bond { get; }
    public int Strength { get; }
    public AddBondEffect(string from, string to, BondType bond, int strength) { From = from; To = to; Bond = bond; Strength = strength; }
    public void Apply(EvalContext ctx)
    {
        if (!ctx.Binding.TryGet(From, out var f) || !ctx.Binding.TryGet(To, out var t)) return;
        if (Bond == BondType.Marriage)
        {
            /* one living spouse each: a second "yes" in the same year marries nobody, and says so (docs/PLAYTHROUGH.md, Easy, S37) */
            var w = ctx.World;
            foreach (var (who, other) in new[] { (f, t), (t, f) })
                if (w.Relationships.FirstOrDefault(r => r.FromId == who && r.ToId != other && r.Bond == BondType.Marriage && w.Char(r.ToId) is { Alive: true }) is { } wed)
                {
                    string line = $"{w.Char(who)?.Name} was married to {w.Char(wed.ToId)?.Name} already: the match with {w.Char(other)?.Name} came to nothing.";
                    w.Log(line); if (who == w.ProtagonistId || other == w.ProtagonistId) w.Tell("warn", line, "dynasty:marriages");
                    return;
                }
        }
        Write(ctx.World, f, t);
        if (Bond == BondType.Marriage)
        {
            Write(ctx.World, t, f);
            // the marriage is made now, in the year, with its record and its mark, and not at the year's turn: so the wedding comes with it,
            // in this year's reports (docs/EVENTS.md, "Moments in the year")
            Systems.CourtshipSystem.Sync(ctx.World, announce: true);
        }
    }

    private void Write(World world, string from, string to)
    {
        var rel = world.Relationship(from, to);
        rel.Bond = Bond;
        rel.BondStrength = Math.Clamp(Strength, 0, 100);
    }
}

/// <summary>Adjust a skill. JSON: { "type": "adjustSkill", "role": "self", "skill": "tactics", "delta": 1 }.</summary>
public sealed class AdjustSkillEffect : IEffect
{
    public string Role { get; }
    public string Skill { get; }
    public int Delta { get; }
    public AdjustSkillEffect(string role, string skill, int delta) { Role = role; Skill = skill; Delta = delta; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c == null) return;
        c.Skills[Skill] = c.Skill(Skill) + Delta;
    }
}

/// <summary>Adjust stress (GDD §18, clamped 0..100). JSON: { "type": "adjustStress", "role": "self", "delta": 10 }.</summary>
public sealed class AdjustStressEffect : IEffect
{
    public string Role { get; }
    public int Delta { get; }
    public AdjustStressEffect(string role, int delta) { Role = role; Delta = delta; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c == null) return;
        c.Stress = Math.Clamp(c.Stress + AttributeSystem.Strain(c, Delta), 0, 100);   // Resolve (docs/CHARACTER.md, "Mind and body")
    }
}

/// <summary>Load torpedoes in every fleet of the role's house that lies at a world of its own, as the fleet panel's loadout does
/// (docs/MILITARY.md): they fight harder while the house has isotopes. JSON: { "type": "loadTorpedoes", "role": "self" } (round 4, the
/// veteran, W32: "Load the tubes" paid an isotope into a counter nothing read).</summary>
public sealed class LoadTorpedoesEffect : IEffect
{
    public string Role { get; }
    public LoadTorpedoesEffect(string role) { Role = role; }
    /// <summary>The fleets it would load.</summary>
    public static List<Fleet> Loads(World w, string houseId) => w.Fleets.Values
        .Where(f => f.OwnerId == houseId && !f.Moving && f.Loadout != "torpedoes" && w.Holdings.Values.Any(h => h.OwnerId == houseId && h.SystemId == f.SystemId))
        .OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
    public void Apply(EvalContext ctx)
    {
        if (ctx.Actor(Role) is not { } c) return;
        foreach (var f in Loads(ctx.World, c.HouseId)) f.Loadout = "torpedoes";
    }
}

/// <summary>Adjust a world counter (gate accumulator). JSON: { "type": "adjustCounter", "key": "unrest", "delta": 1 }.</summary>
public sealed class AdjustCounterEffect : IEffect
{
    public string Key { get; }
    public int Delta { get; }
    public AdjustCounterEffect(string key, int delta) { Key = key; Delta = delta; }
    public void Apply(EvalContext ctx)
    {
        var w = ctx.World; w.WorldCounters[Key] = w.Counter(Key) + Delta;
        // a deed that tells in the house's war counts in it: the score of each war the head's house is fighting moves by it (the card audit
        // of 2026-12-17: "the next broadside will be the one the enemy remembers", and nothing in the engine read the counter)
        if (Key == WarScoreKey && w.Protagonist is { } head)
            foreach (var war in w.Wars.Where(x => x.Involves(head.HouseId))) war.AddScore(head.HouseId, Delta);
        // what an estate thinks of the house, moved by a report, moves now as its chip says, and lasts while the offset fades (the Fallen
        // House playthrough: "+10 with the commons" on the choice, and nothing in what came of it, the regard waiting on the year's drift)
        if (Key.StartsWith(EstatePrefix, StringComparison.Ordinal) && w.Protagonist is { } p)
        {
            string key = Systems.PolicySystem.ApprovalKey(w, p.HouseId, Key[EstatePrefix.Length..]);
            w.WorldCounters[key] = Math.Clamp(w.Counter(key) + Delta, -100, 100);
        }
    }
    public const string EstatePrefix = "estate_offset:", WarScoreKey = "war_score_bonus";
}

/// <summary>Grant a trait. JSON: { "type": "addTrait", "role": "self", "trait": "Cool-Headed", "kind": "aptitude" }.</summary>
public sealed class AddTraitEffect : IEffect
{
    public string Role { get; }
    public string Trait { get; }
    public string Kind { get; }
    public AddTraitEffect(string role, string trait, string kind) { Role = role; Trait = trait; Kind = kind; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c == null) return;
        if (Kind == "nature") c.NatureTraits.Add(Trait);
        else c.AptitudeTraits.Add(Trait);
    }
}

/// <summary>Advance a character's career rank by one (GDD §13), capped at the top of the track's ladder
/// when a career catalog is loaded (a Grand Admiral is not promoted again). JSON: { "type": "advanceCareer", "role": "self" }.</summary>
public sealed class AdvanceCareerEffect : IEffect
{
    public string Role { get; }
    public AdvanceCareerEffect(string role) => Role = role;
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c == null) return;
        int? max = ctx.Content?.Careers.MaxRank(c.CareerTrack);
        if (max == null || c.CareerRank < max) c.CareerRank += 1;
    }
}

/// <summary>Move a house-treasury resource (GDD §17). Targets the house of <c>role</c> (default
/// "self"). JSON: { "type": "adjustResource", "resource": "credits", "delta": -2, "role": "self" }.
/// Non-credit resources clamp at zero; Credits may go negative (insolvency drives consequences).</summary>
public sealed class AdjustResourceEffect : IEffect
{
    public string Role { get; }
    public string ResourceKey { get; }
    public int Delta { get; }
    public AdjustResourceEffect(string role, string resourceKey, int delta)
    {
        Role = role; ResourceKey = resourceKey; Delta = delta;
    }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c == null || !ctx.World.Houses.TryGetValue(c.HouseId, out var house)) return;
        if (ResourceKey == Resource.Coin) { house.Treasury.AddCoin(Delta); return; }   // single credits: a servant's purse, not a house's (docs/MONEY.md)
        house.Treasury.Add(ResourceKey, Delta);
        if (ResourceKey != Resource.Credits) house.Treasury.ClampNonCredit();
    }
}

/// <summary>What one of the household kept of the accounts, given back to the treasury in full (the persona loop, round 2, J-12: "'return
/// the coin' returns that sum as a line"): the sum their posts have taken over the years (<see cref="Duty.Skimmed"/>), to the credit, and
/// their accounts add up again. Nothing where nothing was taken. JSON: { "type": "returnTheft", "role": "steward" }.</summary>
public sealed class ReturnTheftEffect : IEffect
{
    public string Role { get; }
    public ReturnTheftEffect(string role) { Role = role; }
    /// <summary>What would come back, in the books' hundreds.</summary>
    public int Sum(EvalContext ctx) => ctx.Actor(Role) is { } c && ctx.World.House(c.HouseId) is { } h ? Systems.HouseholdSystem.SkimmedBy(h, c.Id) : 0;
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role); if (c == null || ctx.World.House(c.HouseId) is not { } house) return;
        int sum = Systems.HouseholdSystem.SkimmedBy(house, c.Id);
        foreach (var d in house.Duties.Where(d => d.HolderId == c.Id)) d.Skimmed = 0;
        c.Flags.Remove(Systems.HouseholdSystem.SkimmingChar);
        if (sum <= 0) return;
        house.Treasury.Credits += sum;
        Presentation.TurnStages.Note(ctx.World, house, $"What {c.Name} kept of the accounts, returned", sum);
        ctx.World.Log($"{c.Name} returned the {Money.Credits(sum)} {Pronoun.He(c)} kept of the accounts of {house.Name}.");
    }
}

/// <summary>A loan, on terms, from the player's house to the house of <c>role</c>: the in-laws' family where the role married into the
/// player's house (the house they were born to), else the role's own house. Recorded as every loan between houses is (DealingsSystem.Make),
/// so it is repaid on its terms, year by year, and is listed under Ledger, Debt and lenders, Owed to you (the persona loop, round 2, J-05:
/// "'Lend it, on proper terms' (−1,500) and the ledger says 'Nothing owed'"). JSON: { "type": "lend", "role": "spouse", "amount": 15, "rate": 10 }.</summary>
public sealed class LendEffect : IEffect
{
    public string Role { get; }
    public int Amount { get; }
    public int RatePct { get; }
    public LendEffect(string role, int amount, int ratePct) { Role = role; Amount = amount; RatePct = ratePct; }
    /// <summary>The house that borrows: the family of one who married in, else the role's own.</summary>
    public House? Borrower(EvalContext ctx)
    {
        var c = ctx.Actor(Role); var mine = ctx.World.Protagonist?.HouseId; if (c == null) return null;
        string id = c.HouseId == mine && c.BornHouseId.Length > 0 && c.BornHouseId != mine ? c.BornHouseId : c.HouseId;
        return id == mine ? null : ctx.World.House(id);
    }
    public void Apply(EvalContext ctx)
    {
        var lender = ctx.World.Protagonist != null ? ctx.World.House(ctx.World.Protagonist.HouseId) : null; var borrower = Borrower(ctx);
        if (lender == null || borrower == null || Amount <= 0) return;
        if (Systems.DealingsSystem.LoanBetween(ctx.World, lender.Id, borrower.Id) is { } open)
        {
            // one loan between two houses at a time: what is lent now is added to what is owed, on the same terms
            lender.Treasury.Credits -= Amount; borrower.Treasury.Credits += Amount;
            long more = Systems.Lending.OwedExact(ctx.World, Amount, RatePct, lender.Id, borrower.Id); long now = Systems.DealingsSystem.OwedExact(open) + more;
            open.Lent += Amount; open.Owed = (int)(now / Money.PerUnit); open.OwedCoin = (int)(now % Money.PerUnit);
            return;
        }
        Systems.DealingsSystem.Make(ctx.World, lender, borrower, Amount, RatePct);
    }
}

/// <summary>Grant a house a claim to a title (GDD §13 Intrigue path — marriage/inheritance forges
/// the key the claim path needs). Targets the house of <c>role</c> (default "self"). JSON:
/// { "type": "grantClaim", "role": "self", "title": "count" }.</summary>
public sealed class GrantClaimEffect : IEffect
{
    public string Role { get; }
    public string TitleId { get; }
    public GrantClaimEffect(string role, string titleId) { Role = role; TitleId = titleId; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c != null && ctx.World.Houses.TryGetValue(c.HouseId, out var house))
            house.Claims.Add(TitleId);
    }
}

/// <summary>Remove a house's claim to a title (GDD §13) — the claim was pressed, sold, or extinguished.
/// Targets the house of <c>role</c> (default "self"). JSON: { "type": "revokeClaim", "role": "self", "title": "count" }.
/// Pair with <c>setTitle</c> when a claim is cashed, or a pressed claim stays pressable forever.</summary>
public sealed class RevokeClaimEffect : IEffect
{
    public string Role { get; }
    public string TitleId { get; }
    public RevokeClaimEffect(string role, string titleId) { Role = role; TitleId = titleId; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c != null && ctx.World.Houses.TryGetValue(c.HouseId, out var house))
            house.Claims.Remove(TitleId);
    }
}

/// <summary>Hand the seat to another living character while the current head still lives (GDD §14 —
/// abdication, a regency ending, a forced retirement). The role becomes the protagonist with a player-scale
/// action economy; the House and its title are untouched. Death-driven succession is the dynasty system's
/// job; this is the authored, voluntary path. JSON: { "type": "succeed", "role": "heir" }.</summary>
public sealed class SucceedEffect : IEffect
{
    public string Role { get; }
    public SucceedEffect(string role) => Role = role;
    public void Apply(EvalContext ctx)
    {
        var heir = ctx.Actor(Role); var head = ctx.World.Protagonist;
        if (heir is not { Alive: true } || heir.Id == ctx.World.ProtagonistId) return;
        // the seat is the house's: never to one of another house (one cast out among them), nor to one struck from the line over another who is not
        if (head != null && !Systems.DynastySystem.StandsInLine(ctx.World, head, heir)) return;
        Systems.DynastySystem.HandOver(ctx.World, heir);
    }
}

/// <summary>Adjust a house's legitimacy/standing (GDD §13, clamped ≥ 0). Targets the house of
/// <c>role</c> (default "self"). JSON: { "type": "adjustLegitimacy", "role": "self", "delta": 10 }.
/// A clean marriage raises it; a scandal lowers it. The soft-lock reads it against the title each turn.</summary>
public sealed class AdjustLegitimacyEffect : IEffect
{
    public string Role { get; }
    public int Delta { get; }
    public AdjustLegitimacyEffect(string role, int delta) { Role = role; Delta = delta; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c != null && ctx.World.Houses.TryGetValue(c.HouseId, out var house))
        {
            string title = ctx.Content?.Text(ctx.EventId)?.Title is { Length: > 0 } t ? TextRenderer.Substitute(t, ctx) : "";
            if (ctx.Standing is { } said) Systems.LegitimacyBook.Move(ctx.World, house, Delta, said.cause, said.line);
            else Systems.LegitimacyBook.Move(ctx.World, house, Delta, Systems.LegitimacyBook.Events, title.Length > 0 ? "A report: " + title : "A report answered");
        }
    }
}

/// <summary>Set a house's title outright (GDD §13) — the event-driven grant / usurpation / abdication.
/// Targets the house of <c>role</c> (default "self"). JSON: { "type": "setTitle", "role": "self", "title": "count" }.
/// Atomic: it only changes the title. Legitimacy is untouched (compose adjustLegitimacy), so a usurped
/// title above the house's standing will breed soft-lock instability on the next turn.</summary>
public sealed class SetTitleEffect : IEffect
{
    public string Role { get; }
    public string TitleId { get; }
    public SetTitleEffect(string role, string titleId) { Role = role; TitleId = titleId; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role);
        if (c != null && ctx.World.Houses.TryGetValue(c.HouseId, out var house))
            house.Title = TitleId;
    }
}

/// <summary>Kill a character (GDD §14 — assassination, duel-to-the-death, Bloody Event). If the
/// role resolves to the protagonist, the dynasty succession fires (heir takes the seat, or the
/// dynasty ends). JSON: { "type": "kill", "role": "rival" }.</summary>
public sealed class KillEffect : IEffect
{
    public string Role { get; }
    /// <summary>The role whose hand it was, if anyone's: the dead person's house then holds it against them (docs/FEUD.md).
    /// JSON: { "type": "kill", "role": "rival", "by": "self" }. A death that is nobody's doing says so: "by": "age".</summary>
    public string By { get; }
    public KillEffect(string role, string by = "") { Role = role; By = by; }
    public void Apply(EvalContext ctx)
    {
        if (!ctx.Binding.TryGet(Role, out var id)) return;
        if (By.Length > 0 && ctx.Binding.TryGet(By, out var killerId) && ctx.World.Char(id) is { Alive: true } victim && ctx.World.Char(killerId) is { } killer)
            Systems.FeudSystem.Blood(ctx.World, victim, killer.HouseId, killer.Id, "hand");
        Systems.DynastySystem.Die(ctx.World, id);
    }
}

/// <summary>Move self's house into a Great-Crisis bloc ("hegemon" | "alliance") — the player's side in the war of the
/// Reach (GDD §16). JSON: { "type": "joinBloc", "bloc": "alliance" }.</summary>
public sealed class JoinBlocEffect : IEffect
{
    public string Bloc { get; }
    public JoinBlocEffect(string bloc) => Bloc = bloc;
    public void Apply(EvalContext ctx)
    {
        var self = ctx.Actor(Binding.Self);
        var house = self != null ? ctx.World.House(self.HouseId) : null;
        if (house == null) return;
        house.Bloc = Bloc;
        ctx.World.Log($"{house.Name} declared for the {Bloc}.");
    }
}

/// <summary>Self's house declares war on the role's house (GDD §6). JSON: { "type": "declareWar", "role": "rival" }.</summary>
public sealed class DeclareWarEffect : IEffect
{
    public string Role { get; }
    public DeclareWarEffect(string role) => Role = role;
    public void Apply(EvalContext ctx)
    {
        var self = ctx.Actor(Binding.Self); var other = ctx.Actor(Role);
        if (self == null || other == null) return;
        if (self.HouseId != ctx.World.Protagonist?.HouseId && (Systems.FleetSystem.TruceBinds(ctx.World, self.HouseId, other.HouseId) || other.HouseId == ctx.World.Protagonist?.HouseId && Systems.DuelCalls.OathUntil(ctx.World, self.HouseId) > 0)) return;   // a truce binds it (round 4, W12)
        new Systems.FleetSystem(ctx.Content?.Fleets ?? Systems.FleetRules.Default).DeclareWar(ctx.World, self.HouseId, other.HouseId, self.Id);
        // whoever was in the room when it was decided does not ask at table, a year on, what it was about (the price trend, 2026-12-24)
        if (self.Id == ctx.World.ProtagonistId && ctx.World.Wars.LastOrDefault(x => x.Between(self.HouseId, other.HouseId) && x.Ended == 0) is { } war)
            foreach (var there in ctx.Binding.BoundCharIds.Select(ctx.World.Char).OfType<Character>().Where(c => c.Id != self.Id && c.Id != other.Id))
                there.Flags.Add(Systems.TableSystem.WarSpokenOf(other.HouseId, war.Since));
    }
}

/// <summary>Self's house and the role's house make peace. JSON: { "type": "makePeace", "role": "rival" }.</summary>
public sealed class MakePeaceEffect : IEffect
{
    public string Role { get; }
    public MakePeaceEffect(string role) => Role = role;
    public void Apply(EvalContext ctx)
    {
        var self = ctx.Actor(Binding.Self); var other = ctx.Actor(Role);
        if (self == null || other == null) return;
        new Systems.FleetSystem(ctx.Content?.Fleets ?? Systems.FleetRules.Default).MakePeace(ctx.World, self.HouseId, other.HouseId);
    }
}

/// <summary>Peace with the role's house on a term of <see cref="Systems.HousePeace"/>, reckoned by the war's score as the
/// Military window reckons it: "white" (nothing changes hands), "tribute" (the side behind pays what the score says, in
/// credits and then goods), "world" (the side behind gives up its most peopled world that can be given).
/// JSON: { "type": "peaceTerms", "role": "envoy", "kind": "tribute" }.</summary>
public sealed class PeaceTermsEffect : IEffect
{
    public string Role { get; }
    public string Kind { get; }
    public PeaceTermsEffect(string role, string kind) { Role = role; Kind = kind; }
    /// <summary>The world that would change hands on the "world" term: the first the other side would give, or null.</summary>
    public State.Holding? World(EvalContext ctx) =>
        new PeaceTermCondition(Role, Systems.HousePeace.Cede).Terms(ctx).FirstOrDefault(t => t.Accepted && t.HoldingId.Length > 0) is { } t ? ctx.World.Holding(t.HoldingId) : null;
    public void Apply(EvalContext ctx)
    {
        var self = ctx.Actor(Binding.Self); var other = ctx.Actor(Role);
        if (self == null || other == null) return;
        var rules = ctx.Content?.Fleets ?? Systems.FleetRules.Default;
        Systems.HousePeace.Conclude(ctx.World, new Systems.FleetSystem(rules), rules, self.HouseId, other.HouseId, Kind, Kind == Systems.HousePeace.Cede ? World(ctx)?.Id ?? "" : "");
    }
}

/// <summary>Write a line to the history log (GDD §15 L1). JSON: { "type": "log", "text": "..." } — supports {role.name} tokens.</summary>
/// <summary>Write a line into the record of a life (LifeSystem.Note), for one whose life is kept: what was said to them at the table, and
/// by whom, stays with them (docs/ALIVE_PLAN.md, item 1). JSON: { "type": "note", "role": "speaker", "kind": "table", "text": "..." }; the
/// text is rendered as a report's is, and is about the head.</summary>
public sealed class NoteEffect : IEffect
{
    public string Role { get; }
    public string Kind { get; }
    public string Text { get; }
    public NoteEffect(string role, string kind, string text) { Role = role; Kind = kind; Text = text; }
    public void Apply(EvalContext ctx)
    {
        if (ctx.Actor(Role) is not { } c) return;
        Systems.LifeSystem.Note(ctx.World, c, Kind, TextRenderer.Substitute(Text, ctx), ctx.World.ProtagonistId);
    }
}

/// <summary>What the taker of the capital tells the Senate (<see cref="Systems.CapitalFall"/>): "give", "hold" or "rule". JSON:
/// { "type": "capitalTerms", "terms": "give" }.</summary>
public sealed class CapitalTermsEffect : IEffect
{
    public string Terms { get; }
    public CapitalTermsEffect(string terms) => Terms = terms;
    public void Apply(EvalContext ctx) => Systems.CapitalFall.Answer(ctx.World, Terms);
}

/// <summary>Moves the clock of the siege the player's house presses hardest (<see cref="Systems.SiegeScenes.Pressed"/>) by years: on, or back. It
/// never brings a world down by itself. JSON: { "type": "siegeClock", "delta": 1 }.</summary>
public sealed class SiegeClockEffect : IEffect
{
    public int Years { get; }
    public SiegeClockEffect(int years) => Years = years;
    public void Apply(EvalContext ctx) { if (Systems.SiegeScenes.Pressed(ctx.World) is { } s) s.Turns += Systems.SiegeScenes.Moves(ctx.World, Years); }
}

/// <summary>One act on the Great Road (<see cref="Systems.RoadSystem.Act"/>): its lamps put out or lit, the toll at the head's gates, a gate barred or opened. JSON:
/// { "type": "road", "act": "dark", "n": 2 } ; { "type": "road", "act": "rate", "what": "light" } ; { "type": "road", "act": "bar", "role": "rival" }.</summary>
public sealed class RoadEffect : IEffect
{
    public string Act { get; } public int N { get; } public string What { get; } public string Role { get; }
    public RoadEffect(string act, int n, string what, string role) { Act = act; N = n; What = what; Role = role; }
    public void Apply(EvalContext ctx) { if (ctx.World.Protagonist?.HouseId is { } mine) Systems.RoadSystem.Act(ctx.World, mine, Act, N, What, Role.Length > 0 ? ctx.Actor(Role)?.HouseId ?? "" : ""); }
    /// <summary>What it does, for the choice's chips, or empty where it would do nothing.</summary>
    public (string words, string chip, string icon, bool good) Says(EvalContext ctx)
    {
        var w = ctx.World; if (!Systems.RoadSystem.Any(w)) return ("", "", "", true); string who = Role.Length > 0 ? w.House(ctx.Actor(Role)?.HouseId ?? "")?.Name ?? "" : "";
        return Act switch
        {
            "dark" => ($"the lamps go out at {Counted.Of(N, "station")} of the Great Road for three years", "Dark", "threat", false),
            "lit" => ("every lamp on the Great Road is lit", "Lit", "sun", true),
            "rate" => ($"your gates on the Great Road take the {(What.Length == 0 ? "customary" : What)} toll", (What.Length == 0 ? "Customary" : What == Systems.RoadSystem.Light ? "Light" : "Heavy") + " toll", "trade", true),
            "bar" when who.Length > 0 => ($"your gates on the Great Road are barred to {who}", "Barred", "castle", false),
            "open" when who.Length > 0 => ($"your gates on the Great Road are open to {who}", "Open", "castle", true),
            "let" when who.Length > 0 => ($"{who} opens its gates on the Great Road to you", "Open", "castle", true),
            _ => ("", "", "", true)
        };
    }
}

/// <summary>What the answer to a report of the empty country does (docs/UNLIT.md): JSON: { "type": "unlit", "act": "dark" }, or "guns", "run", "lost" (n, what: a name), "chart" (n lanes round the fleet),
/// "hold" (n exotics into the voyage's hold), "hulls" (n, of the fleet), "back" (the lane nobody charted is opened).</summary>
public sealed class UnlitEffect : IEffect
{
    public string Act { get; } public int N { get; } public string What { get; }
    public UnlitEffect(string act, int n, string what) { Act = act; N = n; What = what; }
    public void Apply(EvalContext ctx) => Systems.UnlitSystem.Act(ctx.World, Act, N, What);
    /// <summary>What it does, for the choice's chips, or empty where nothing is said of it.</summary>
    public (string words, string chip, string icon, bool good) Says(EvalContext ctx) => Systems.UnlitSystem.Of(ctx.World) == null ? ("", "", "", true) : Act switch
    {
        "guns" => ("a ship is lost, it is driven off, and others hear the guns", "Drives it off", "cannon", false),
        "dark" => ("the fleet lets its fires down: it goes at half its pace, and they go by it", "Goes dark", "candle-light", true),
        "run" => ("the slowest ship is left behind, and the rest lose 20 readiness", "One ship lost", "threat", false),
        "shutter" => ("your fleets know the count of the shutter: going dark costs them half the time it did", "The count", "candle-light", true),
        "chart" => ("more of the dark is on your charts", "Charts", "compass", true),
        "hold" when N > 0 => ($"{N} exotics aboard, yours when the fleet is home", $"+{N} aboard", "exotics", true),
        "hold" => ($"{-N} exotics put over the side", $"−{-N} aboard", "exotics", false),
        "hulls" when N > 0 => ($"{Counted.Hulls(N)} {(N == 1 ? "joins" : "join")} the fleet", "+" + Counted.Hulls(N), "fleet", true),
        "hulls" => ($"{Counted.Hulls(-N)} of the fleet {(N == -1 ? "is" : "are")} lost", "−" + Counted.Hulls(-N), "fleet", false),
        "back" => ("a lane that is on no chart is open to every ship that knows of it", "A new lane", "galaxy", true),
        _ => ("", "", "", true)
    };
}

/// <summary>What the answer to a report of a law defied does (docs/LAW_AND_OFFICE.md). JSON: { "type": "law", "act": "force" }, "bargain" or
/// "strike": the same three answers as in the Laws window, at the same price, or at what the house has where that is less.</summary>
public sealed class LawEffect : IEffect
{
    public string Act { get; }
    public LawEffect(string act) => Act = act;
    public void Apply(EvalContext ctx) { var cat = Systems.SenateActs.Of(ctx.World); if (Systems.LawLife.Pressing(ctx.World, cat) is { } law) Systems.LawLife.Answer(ctx.World, cat, ctx.World.Protagonist!.HouseId, law.Id, Act, true); }
    /// <summary>What it does, for the choice's chips, or empty where nothing is defied.</summary>
    public (string words, string chip, string icon, bool good) Says(EvalContext ctx)
    {
        var w = ctx.World; var cat = Systems.SenateActs.Of(w); if (Systems.LawLife.Pressing(w, cat) is not { } law || w.House(w.Protagonist!.HouseId) is not { } house) return ("", "", "", true); string named = Systems.LawLife.Named(law);
        int men = Math.Min(Systems.LawLife.ForceManpower(w, house.Id), house.Treasury.Manpower), coin = Math.Min(Systems.LawLife.BargainCredits(w, cat, house.Id, law), Math.Max(0, house.Treasury.Credits));
        return Act switch
        {
            Systems.LawLife.Force => ($"{named} is kept, for {men} manpower and {Systems.LawLife.ForceUnrest} unrest on every world of yours", $"Kept, −{men} manpower", "crossed-sabres", false),
            Systems.LawLife.Bargain => ($"{named} is kept, for {Money.Credits(coin)}", $"Kept, −{Money.Show(coin)}", "shaking-hands", true),
            Systems.LawLife.Strike => ($"{named} goes back to the custom, and {Systems.LawLife.StrikeLegitimacy} legitimacy with it", "The law is struck", "anticlockwise-rotation", false),
            _ => ("", "", "", true)
        };
    }
}

/// <summary>What the answer to a report of a rush or of trade does (docs/BOOMS.md). JSON: { "type": "rush", "act": "stake", "n": 5 } (hundreds of credits into the newest), or "sell" (out of every one the
/// house is in), "warn" (the newest falls a tenth), "cargo" (n of what there is a glut of), "captain" (a first convoy of what is dearest elsewhere).</summary>
public sealed class RushEffect : IEffect
{
    public string Act { get; } public int N { get; }
    public RushEffect(string act, int n) { Act = act; N = n; }
    public void Apply(EvalContext ctx) => Systems.RushSystem.Act(ctx.World, Act, N);
    /// <summary>What it does, for the choice's chips, or empty where it would do nothing.</summary>
    public (string words, string chip, string icon, bool good) Says(EvalContext ctx)
    {
        var w = ctx.World; string mine = w.Protagonist?.HouseId ?? "";
        switch (Act)
        {
            case "stake": return Systems.RushSystem.Newest(w) is { } r ? ($"{Money.Credits(N)} into {Systems.RushSystem.NameOf(w, r)}: shares you may sell on the Exchange, while it lasts", $"−{Money.Show(N)}, in shares", "coins-pile", false) : ("", "", "", true);
            case "sell": { long got = Systems.RushSystem.Running(w).Where(x => x.Shares.GetValueOrDefault(mine) > 0).Sum(x => (long)Systems.RushSystem.Fetch(x, mine)); return got <= 0 ? ("", "", "", true) : ($"every share sold, for {Money.Exact(got)} credits", "+" + Money.Exact(got), "credits", true); }
            case "warn": return Systems.RushSystem.Newest(w) == null ? ("", "", "", true) : ("the shares fall a tenth", "Shares fall", "coins-pile", false);
            case "cargo": return Systems.RushSystem.Glut(w) is { Length: > 0 } g ? ($"{N} {Resource.Label(g)} for your stores", $"+{N}", g, true) : ("", "", "", true);
            case "captain": return Systems.ConvoySystem.Gap(w) is { } p ? ($"{Math.Min(8, w.House(mine)?.Treasury.Get(p.good) ?? 0)} {Resource.Label(p.good)} on the way to {Counted.Mid(w.Galaxy?.Region(p.region)?.Name ?? "")}, to be sold there", "A convoy", "trade", true) : ("", "", "", true);
            default: return ("", "", "", true);
        }
    }
}

/// <summary>The readiness of every fleet of the role's house moved. JSON: { "type": "readiness", "role": "foe", "delta": -10 }.</summary>
public sealed class ReadinessEffect : IEffect
{
    public string Role { get; }
    public int Delta { get; }
    public ReadinessEffect(string role, int delta) { Role = role; Delta = delta; }
    public static List<Fleet> Of(World w, string houseId) => w.Fleets.Values.Where(f => f.OwnerId == houseId && f.Strength > 0 && !f.IsAway && !f.LaidUp).ToList();
    public void Apply(EvalContext ctx) { if (ctx.Actor(Role) is { } c) foreach (var f in Of(ctx.World, c.HouseId)) f.Readiness = Math.Clamp(f.Readiness + Delta, 10, 100); }
}

/// <summary>One act of a great turn on the world (<see cref="Systems.Upheaval.Act"/>): unrest, a house shamed, a war between two others, people taken in, the next scene at once, the end of it.
/// JSON: { "type": "upheaval", "act": "calm", "n": -10 } ; { "type": "upheaval", "act": "feud", "role": "left", "with": "right" } ; { "type": "upheaval", "act": "then", "flag": "letters_accused" }.</summary>
public sealed class UpheavalEffect : IEffect
{
    public string Act { get; }
    public int N { get; }
    public string Role { get; }
    public string With { get; }
    public string Flag { get; }
    public UpheavalEffect(string act, int n, string role, string with, string flag) { Act = act; N = n; Role = role; With = with; Flag = flag; }
    public Character? Who(EvalContext ctx) => Role.Length > 0 ? ctx.Actor(Role) : null;
    public Character? Other(EvalContext ctx) => With.Length > 0 ? ctx.Actor(With) : null;
    public void Apply(EvalContext ctx) => Systems.Upheaval.Act(ctx.World, ctx.Content?.Fleets ?? Systems.FleetRules.Default, Act, N, Who(ctx), Other(ctx), Flag);
}

/// <summary>One of the smallest ships of the role's house leaves its largest fleet for the player's largest. Nothing where either has none, or the fleet has only the one. JSON: { "type": "hullComesOver", "role": "foe" }.</summary>
public sealed class HullComesOverEffect : IEffect
{
    public string Role { get; }
    public HullComesOverEffect(string role) => Role = role;
    /// <summary>The fleet it leaves and the fleet it joins, or null.</summary>
    public static (Fleet From, Fleet To)? Way(World w, string houseId)
    {
        Fleet? Big(string h) => w.Fleets.Values.Where(f => f.OwnerId == h && f.Strength > 1 && !f.IsAway && f.Company.Length == 0 && f.Ships.Count > 0).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        return Big(houseId) is { } a && w.Protagonist is { } me && Big(me.HouseId) is { } b ? (a, b) : null;
    }
    public void Apply(EvalContext ctx)
    {
        if (ctx.Actor(Role) is not { } c || Way(ctx.World, c.HouseId) is not { } way) return; var cls = new[] { "corvette", "frigate", "cruiser" }.FirstOrDefault(k => way.From.Ships.GetValueOrDefault(k) > 0) ?? way.From.Ships.First(p => p.Value > 0).Key;
        if (--way.From.Ships[cls] <= 0) way.From.Ships.Remove(cls); way.To.Ships[cls] = way.To.Ships.GetValueOrDefault(cls) + 1; way.From.Recount(); way.To.Recount();
    }
}

/// <summary>What the player makes of a ruse of war that is in place (<see cref="Systems.Ruses.Told"/>): the chance that it works and the chance that it is traced moved, in hundredths, or the whole of it given up.
/// JSON: { "type": "ruse", "works": 10, "traced": -5 } or { "type": "ruse", "drop": true }.</summary>
public sealed class RuseEffect : IEffect
{
    public int Works { get; }
    public int Traced { get; }
    public bool Drop { get; }
    public RuseEffect(int works, int traced, bool drop) { Works = works; Traced = traced; Drop = drop; }
    public void Apply(EvalContext ctx) { if (Systems.Ruses.Told(ctx.World) is { Over: 0 } r) { r.Works += Works; r.Traced += Traced; if (Drop) Systems.Ruses.End(ctx.World, r, Systems.Ruses.Dropped); } }
}

/// <summary>Writes a line in the chronicle. JSON: { "type": "log", "text": "..." }.</summary>
public sealed class LogEffect : IEffect
{
    public string Text { get; }
    public LogEffect(string text) => Text = text;
    public void Apply(EvalContext ctx) =>
        ctx.World.Log(TextRenderer.Substitute(Text, ctx));
}

/// <summary>Move a courtship of the protagonist's house (docs/MARRIAGE.md): the one for the person bound to <c>role</c>, or every
/// suit the protagonist is pressing. JSON: { "type": "courtship", "role": "beloved", "favour": 8, "consent": 0, "rival": -10 }.</summary>
public sealed class CourtshipEffect : IEffect
{
    public string Role { get; }
    public int Favour { get; }
    public int Consent { get; }
    public int Rival { get; }
    public CourtshipEffect(string role, int favour, int consent, int rival) { Role = role; Favour = favour; Consent = consent; Rival = rival; }
    public void Apply(EvalContext ctx)
    {
        var w = ctx.World; string? target = Role.Length > 0 ? ctx.Actor(Role)?.Id : null;
        foreach (var c in w.Courtships.Where(c => !c.Incoming && !c.Betrothed && (target != null ? c.TargetId == target : c.SuitorId == w.ProtagonistId)))
        {
            if (!Systems.CourtshipSystem.IsChildMatch(w, c)) c.Favour = Math.Clamp(c.Favour + Favour, 0, 100);
            c.Consent = Math.Clamp(c.Consent + Consent, 0, 100);
            if (c.RivalId.Length > 0) c.RivalStanding = Math.Clamp(c.RivalStanding + Rival, 0, 100);
        }
    }
}

/// <summary>Warm or cool the marriage of the character bound to <c>role</c> (default "self").
/// JSON: { "type": "marriage", "role": "self", "warmth": -10 }.</summary>
public sealed class MarriageEffect : IEffect
{
    public string Role { get; }
    public int Warmth { get; }
    public MarriageEffect(string role, int warmth) { Role = role; Warmth = warmth; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role); var m = c == null ? null : ctx.World.MarriageOf(c.Id); if (m == null) return;
        m.Warmth = Math.Clamp(m.Warmth + Warmth, 0, 100);
    }
}

/// <summary>Begin a courtship between the characters bound to <c>suitor</c> (default "self") and <c>target</c>, if nothing bars
/// it, with a head start in the courted person's favour. JSON: { "type": "beginCourtship", "target": "match", "favour": 12 }.</summary>
public sealed class BeginCourtshipEffect : IEffect
{
    public string Suitor { get; }
    public string Target { get; }
    public int Favour { get; }
    public BeginCourtshipEffect(string suitor, string target, int favour) { Suitor = suitor; Target = target; Favour = favour; }
    public void Apply(EvalContext ctx)
    {
        var w = ctx.World; var s = ctx.Actor(Suitor); var t = ctx.Actor(Target); if (s == null || t == null) return;
        var head = w.House(s.HouseId) is { } h ? Systems.Economy.HeadOf(w, h) : null;
        if (Systems.CourtshipSystem.BeginRefusal(w, head, s, t) == null) Systems.CourtshipSystem.Begin(w, s, t, Favour);
    }
}

/// <summary>Take the character bound to <c>role</c> into the protagonist's household, whatever they would have said if asked
/// (the event is the asking). JSON: { "type": "takeIn", "role": "child", "as": "ward" } — as: ward, protege, companion.</summary>
public sealed class TakeInEffect : IEffect
{
    public string Role { get; }
    public string As { get; }
    public TakeInEffect(string role, string kind) { Role = role; As = kind; }
    public void Apply(EvalContext ctx)
    {
        var w = ctx.World; var p = w.Protagonist; var c = ctx.Actor(Role); if (p == null || c is not { Alive: true } || c.HouseId == p.HouseId) return;
        string kind = c.Age < Systems.DynastySystem.AgeOfMajority ? Systems.HouseholdSystem.Ward : As == Systems.HouseholdSystem.Ward ? Systems.HouseholdSystem.Companion : As;
        // the head of another house, or one married into it, does not leave it for a place in yours; nor anyone into a full household
        // or from a house at war with yours. The chronicle says they did not come, so the asking is not read as a taking
        if (Systems.HouseholdSystem.HardRefusal(w, p, c) != null) { w.Log($"{c.Name} thanked {p.Name} for the offer of a place in the household, and stayed with {w.House(c.HouseId)?.Name ?? "their own house"}."); return; }
        Systems.HouseholdSystem.TakeIn(w, p, c, kind);
    }
}

/// <summary>One of the house caught keeping two sets of books (docs/HOUSEHOLD.md, "Caught"): they carry the mark, and with
/// <c>leavePost</c> they leave every post of the house they hold, which stands empty with a line (the persona playtest, round 2, M-03).
/// JSON: { "type": "caught", "role": "steward", "leavePost": true }.</summary>
public sealed class CaughtEffect : IEffect
{
    public string Role { get; }
    public bool LeavePost { get; }
    public CaughtEffect(string role, bool leavePost) { Role = role; LeavePost = leavePost; }
    public void Apply(EvalContext ctx)
    {
        if (ctx.Actor(Role) is not { Alive: true } c) return;
        Systems.HouseholdSystem.Caught(ctx.World, c, LeavePost);
    }
}

/// <summary>One of the house walks out of it, to whoever thinks the worst of its head (Systems.DisownSystem.WalkOut). JSON: { "type": "leaveHouse", "role": "friend" }.</summary>
public sealed class LeaveHouseEffect : IEffect
{
    public string Role { get; }
    public LeaveHouseEffect(string role) { Role = role; }
    public void Apply(EvalContext ctx) { if (ctx.Actor(Role) is { Alive: true } c && ctx.Actor("self") is { } head) Systems.DisownSystem.WalkOut(ctx.World, head, c); }
}

/// <summary>Set the course a child of the house is brought up on (docs/EDUCATION.md): arms, forum, counting, or empty to let
/// them follow their own bent. JSON: { "type": "setUpbringing", "role": "child", "course": "" }.</summary>
public sealed class SetUpbringingEffect : IEffect
{
    public string Role { get; }
    public string Course { get; }
    public SetUpbringingEffect(string role, string course) { Role = role; Course = course; }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role); if (c == null || c.Age >= Systems.EducationSystem.Adult) return;
        if (Course.Length == 0 || Systems.EducationSystem.Groups.Contains(Course)) c.Upbringing = Course;
    }
}

/// <summary>Sell units of a good on the Exchange at what the Exchange pays the house today: the proceeds are the market's, not a sum
/// written in the report, and the sale moves the price as any sale does. JSON: { "type": "sellAtMarket", "resource": "helium3", "units": 4 }.
/// Sells what the house has, up to the units named.</summary>
public sealed class SellAtMarketEffect : IEffect
{
    public string Role { get; } public string ResourceKey { get; } public int Units { get; }
    public SellAtMarketEffect(string role, string resource, int units) { Role = role; ResourceKey = resource; Units = units; }
    /// <summary>What the sale would bring now, for saying so under the choice.</summary>
    public int Proceeds(EvalContext ctx)
    {
        var c = ctx.Actor(Role); var house = c == null ? null : ctx.World.House(c.HouseId); if (house == null) return 0;
        int n = Math.Min(Units, house.Treasury.Get(ResourceKey)); if (n <= 0) return 0;
        if (ctx.Content?.Trade is { } t && !t.Market.IsEmpty && ctx.World.Market != null) { var q = Systems.MarketSystem.QuoteSell(ctx.World, t, house.Id, ResourceKey, n); if (q.Refusal == null) return q.Credits; }
        return (int)Math.Floor(Systems.Economy.WorthOf(ctx.World, ResourceKey) * n * 0.8);
    }
    /// <summary>The same in single credits: the Exchange pays a sale to the single credit (docs/MONEY.md).</summary>
    public long ProceedsExact(EvalContext ctx)
    {
        var c = ctx.Actor(Role); var house = c == null ? null : ctx.World.House(c.HouseId); if (house == null) return 0;
        int n = Math.Min(Units, house.Treasury.Get(ResourceKey)); if (n <= 0) return 0;
        if (ctx.Content?.Trade is { } t && !t.Market.IsEmpty && ctx.World.Market != null) { var q = Systems.MarketSystem.QuoteSell(ctx.World, t, house.Id, ResourceKey, n); if (q.Refusal == null) return q.Exact; }
        return (long)Proceeds(ctx) * Money.PerUnit;
    }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role); var house = c == null ? null : ctx.World.House(c.HouseId); if (house == null) return;
        int n = Math.Min(Units, house.Treasury.Get(ResourceKey)); if (n <= 0) return;
        if (ctx.Content?.Trade is { } t && !t.Market.IsEmpty && ctx.World.Market != null && Systems.MarketSystem.QuoteSell(ctx.World, t, house.Id, ResourceKey, n).Refusal == null) { Systems.MarketSystem.Sell(ctx.World, t, house.Id, ResourceKey, n); return; }
        int got = Proceeds(ctx); house.Treasury.Set(ResourceKey, house.Treasury.Get(ResourceKey) - n); house.Treasury.Credits += got;
    }
}

/// <summary>Sell part of the house's own ventures to a buyer outside the Reach's houses (docs/PERSONA_PLAYTEST.md, round 1, K-15: "'a sum
/// for a third of the house's ventures'; the take option shows only credits and clout"): one in <c>of</c> of them, rounded up, the least
/// worth first, paid <c>pct</c> in the hundred of what each is worth on the Exchange (<see cref="Systems.Economy.VentureWorth"/>, the worth
/// the card shows). A venture inside a company is the company's and is not sold. What passes and for what is said under the choice.
/// JSON: { "type": "sellVentures", "role": "self", "of": 3, "pct": 125 }.</summary>
public sealed class SellVenturesEffect : IEffect
{
    public string Role { get; } public int Of { get; } public int Pct { get; }
    public SellVenturesEffect(string role, int of, int pct) { Role = role; Of = Math.Max(1, of); Pct = Math.Max(0, pct); }
    /// <summary>The ventures that would pass, each with its worth, in the books' hundreds.</summary>
    public IReadOnlyList<(Business Venture, int Worth)> Plan(EvalContext ctx)
    {
        var c = ctx.Actor(Role); var house = c == null ? null : ctx.World.House(c.HouseId); if (house == null || ctx.Content == null) return Array.Empty<(Business, int)>();
        var eco = new Systems.Economy(ctx.Content.Holdings, ctx.Content.Businesses, ctx.Content.Policies);
        var own = ctx.World.Businesses.Values.Where(b => b.OwnerId == house.Id && b.CompanyId.Length == 0)
            .Select(b => (Venture: b, Worth: eco.VentureWorth(ctx.World, b))).OrderBy(x => x.Worth).ThenBy(x => x.Venture.Id, StringComparer.Ordinal).ToList();
        return own.Take((own.Count + Of - 1) / Of).ToList();
    }
    /// <summary>What the buyer pays, in the books' hundreds.</summary>
    public int Price(EvalContext ctx) => Plan(ctx).Sum(x => x.Worth) * Pct / 100;
    /// <summary>"the Ore Refinery at Veyra and the Commodity Warehouse at Tarn pass to the buyer, worth 3,200 on the Exchange".</summary>
    public string Says(EvalContext ctx)
    {
        var plan = Plan(ctx); if (plan.Count == 0) return "no venture of the house's own to sell";
        var names = plan.Select(x => $"the {x.Venture.Name}{(ctx.World.Galaxy?.System(x.Venture.SystemId) is { } s ? " at " + s.Name : "")}").ToList();
        string list = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        return $"{list} {(plan.Count == 1 ? "passes" : "pass")} to the buyer, worth {Money.Show(plan.Sum(x => x.Worth))} on the Exchange";
    }
    public void Apply(EvalContext ctx)
    {
        var c = ctx.Actor(Role); var house = c == null ? null : ctx.World.House(c.HouseId); if (house == null) return;
        var plan = Plan(ctx); if (plan.Count == 0) return;
        int price = plan.Sum(x => x.Worth) * Pct / 100;
        foreach (var (b, _) in plan)
        {
            ctx.World.Businesses.Remove(b.Id);
            foreach (var o in ctx.World.Offers.Where(o => o.BusinessId == b.Id).ToList()) ctx.World.Offers.Remove(o);
        }
        house.Treasury.Credits += price;
    }
}


/// <summary>Something done about one of the things that stir of themselves (docs/STIRRINGS.md): a guest, a habit, houses banded for an Act, trouble round a name, a hired captain, a town of the far country.
/// JSON: { "type": "deed", "of": "guest", "act": "stay" }. It is paid for, in influence, credits or manpower, as the same deed is from the windows.</summary>
public sealed class DeedEffect : IEffect
{
    private readonly string _of, _act; public string Name => _of + "_" + _act;
    public DeedEffect(string of, string act) { _of = of; _act = act; if (!Systems.Deeds.Known(of, act)) throw new System.IO.InvalidDataException($"deed: no such act as {of}/{act}"); }
    public Systems.Doing? Of(EvalContext ctx) => Systems.Deeds.Get(ctx.World, _of, _act);
    public void Apply(EvalContext ctx) => Systems.Deeds.Do(ctx.World, _of, _act);
}
