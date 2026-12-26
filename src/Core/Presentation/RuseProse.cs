using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>The words of a ruse of war, with who and where filled in (content/war/ruses.json).</summary>
public static class RuseProse
{
    /// <summary>{foe}, {blame}, {place}: the houses and what it was laid against. {lead}, {first}, {he}, {him}, {his}: who saw to it, or the one who was hired. {admiral}, {captain}: who has the enemy's fleet.</summary>
    public static string Fill(World w, Ruse r, string text)
    {
        var lead = w.Char(r.LeadId); w.Fleets.TryGetValue(r.TargetId, out var f); var battle = FleetSystem.BattleWith(w, r.FoeId); var adm = f != null ? Ruses.Commander(w, f) : battle != null ? FleetSystem.InCommand(w, battle.Other(battle.HandOf)) : null;
        string he = lead != null ? Pronoun.He(lead) : "she", name = lead?.Name ?? "The woman you hired", first = lead != null ? TextRenderer.First(lead.Name) : "She", at = f != null ? w.Galaxy?.System(f.SystemId)?.Name ?? f.Name : Ruses.Place(w, r);
        if (lead == null) text = System.Text.RegularExpressions.Regex.Replace(text.Replace("tells {first}", "tells her"), @"(?<=[\p{Ll},;] )\{(lead|leads|first)\}", m => m.Groups[1].Value switch { "lead" => "the woman you hired", "leads" => "the woman you hired's", _ => "she" });   // no capital inside a sentence
        return text.Replace("{foe}", w.House(r.FoeId)?.Name ?? "the enemy").Replace("{blame}", w.House(r.BlameId)?.Name ?? "another house").Replace("{place}", Ruses.Place(w, r)).Replace("{at}", at).Replace("{leads}", Counted.Whose(name)).Replace("{lead}", name).Replace("{first}", first)
            .Replace("{he}", he).Replace("{He}", char.ToUpperInvariant(he[0]) + he[1..]).Replace("{him}", lead != null ? Pronoun.Him(lead) : "her").Replace("{his}", lead != null ? Pronoun.His(lead) : "her")
            .Replace("{admiral}", adm?.Name ?? "Their commander").Replace("{ahe}", adm != null ? Pronoun.He(adm) : "they").Replace("{aHe}", adm != null ? Pronoun.HeCap(adm) : "They").Replace("{ahis}", adm != null ? Pronoun.His(adm) : "their").Replace("{ahim}", adm != null ? Pronoun.Him(adm) : "them");
    }
    /// <summary>How it goes, told: each ruse is written twice over, and one laid again is told the other way (which of them is first differs from one saga to the next).</summary>
    public static string Scene(World w, Ruse r, RuseDef d, bool works)
    {
        bool other = (MomentWords.Salt(w) / 7 + w.Ruses.Count(x => x.Kind == r.Kind && x.Id != r.Id && x.Over > 0 && x.Told.Count > 0)) % 2 == 1; string again = works ? d.Again : d.FailsAgain; return other && again.Length > 0 ? again : works ? d.Works : d.Fails;
    }
    /// <summary>What a ruse stands at, for its row: when it will be ready, or that it is, and the odds.</summary>
    public static string Says(World w, Ruse r) => r.Ready == 0 ? $"It will be ready in year {r.Since + 1}, unless they find it first: {Ruses.FoundAt(w, r.FoeId)} in 100." : $"It is ready, and keeps until year {r.Ready + Ruses.Lasts - 1}. {Odds(w, r)}";
    public static string Odds(World w, Ruse r) => $"{Ruses.WorksAt(w, r)} in 100 that it works{(r.Kind == Ruses.Lamp ? ", and everybody will know" : Ruses.TracedAt(w, r) is > 0 and var t ? $", {t} in 100 that it is traced to you" : "")}.";
}
