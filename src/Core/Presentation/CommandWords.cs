using System.Text.RegularExpressions;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What a command is said as to the player: the Undo's tooltip ("Take back the last thing you did this year: ..."), the notice when it is
/// taken back, and the line when it could not be done (docs/PERSONA_PLAYTEST.md, round 1, A-03). A command says itself by its
/// <see cref="ICommand.Said"/>; most of the engine's commands say themselves by ids ("declare war on oriel", "plead the suit biz_1_ferro"),
/// so whatever is left of an id is put back into the name the screens give it: a house with "House", a world, a fleet, a person, a motion
/// by its title, a venture or a building by its name. A sign the engine writes for itself ("→", "=") is said in words.
/// </summary>
public static class CommandWords
{
    private static readonly Regex Token = new(@"[A-Za-z][A-Za-z0-9]*(?:[_#@:][A-Za-z0-9]+)*", RegexOptions.Compiled);

    /// <summary>The command in the player's words.</summary>
    public static string Of(World w, ContentDatabase? content, ICommand c) => Plain(w, content, c.Said(w));

    /// <summary>A command's own account of itself, with the name of each thing in place of its id.</summary>
    public static string Plain(World w, ContentDatabase? content, string what)
    {
        string s = what.Replace(" → ", " to ").Replace("→", " to ").Replace(" ⚭ ", " and ").Replace(" = ", " to ");
        s = Token.Replace(s, m => Name(w, content, m.Value) ?? (m.Value.Contains('_') ? m.Value.Replace('_', ' ') : m.Value));
        return Regex.Replace(s, @"\s{2,}", " ").Trim();
    }

    /// <summary>The name of the thing an id names, or null when the word is not an id (an ordinary word of the sentence).</summary>
    public static string? Name(World w, ContentDatabase? content, string id)
    {
        if (id.Length < 2 || char.IsUpper(id[0])) return null;   // ids are written in lower case; a word with a capital is a name already
        if (w.House(id) is { } h) return h.Name;
        if (w.Char(id) is { } c) return c.Name;
        if (w.Fleets.TryGetValue(id, out var f)) return f.Name;
        if (w.Holding(id) is { } hold) return hold.Name;
        if (w.Galaxy?.System(id) is { } sys) return sys.Name;
        if (w.Company(id) is { } co) return co.Name;
        if (w.Businesses.TryGetValue(id, out var b)) return Counted.The(b.Name);
        if (w.Nation(id) is { } && content?.Nations.Def(id) is { } nd) return Systems.SenateActs.InASentence(nd.Name);
        if (w.Motions.FirstOrDefault(m => m.Id == id) is { } motion) return Obligations.MotionName(w, motion, content);
        if (w.Galaxy?.Region(id) is { } region) return region.Name;
        if (w.Projects.FirstOrDefault(p => p.Id == id) is { } project) return project.Name;
        // the matters a command answers, by whom they are with: "plead the suit with House Ferro", "press the courtship of Kessa Vane"
        string mine = w.Char(w.ProtagonistId)?.HouseId ?? "";
        string HouseOf(string houseId) => w.House(houseId)?.Name ?? "another house";
        string Person(string charId) => w.Char(charId)?.Name ?? "one now gone";
        if (w.OfficeWork.FirstOrDefault(b => b.Id == id) is { } suit)
            return suit.HouseA == mine || suit.HouseB == mine ? $"with {HouseOf(Systems.LadderSystem.OtherIn(suit, mine))} over {Systems.LadderSystem.MatterOf(suit)}"
                : $"between {HouseOf(suit.HouseA)} and {HouseOf(suit.HouseB)} over {Systems.LadderSystem.MatterOf(suit)}";
        if (w.Courtships.FirstOrDefault(c => c.Id == id) is { } court) return $"the courtship of {Person(court.TargetId)}";
        if (w.Feuds.FirstOrDefault(f => f.Id == id) is { } feud) return $"the death of {Person(feud.VictimId)}";
        if (w.Indictments.FirstOrDefault(x => x.Id == id) is { } charge) return $"against {Person(charge.AccusedId)}";
        if (w.TradeDeals.FirstOrDefault(d => d.Id == id) is { } deal) return $"the deal between {HouseOf(deal.SellerId)} and {HouseOf(deal.BuyerId)}";
        if (w.WillSuits.FirstOrDefault(x => x.Id == id) is { } will) return $"the suit over the will of {Person(will.DeceasedId)}";
        if (w.GoldOffers.FirstOrDefault(g => g.Id == id) is { } gold) return content?.Nations.Def(gold.NationId) is { } gn ? Systems.SenateActs.InASentence(gn.Name) : "a foreign power";
        // a definition's id is taken for one only with an underscore in it: a single word may be English ("levy" in "levy on the houses")
        return content != null && id.Contains('_') ? Def(content, id) : null;
    }

    private static string? Def(ContentDatabase content, string id)
    {
        if (content.Motions.Def(id) is { } md) return Counted.The(md.Name);
        if (content.Businesses.Def(id) is { } bd) return Counted.A(bd.Name.ToLowerInvariant());
        if (content.Holdings.Work(id) is { } wd) return Counted.The(wd.Name);
        if (content.Holdings.Building(id) is { } bu) return Counted.The(bu.Name);
        if (content.ShipClasses.ById(id) is { } sc) return sc.Name.ToLowerInvariant();
        if (content.Policies.Law(id) is { } law) return Counted.Lower(law.Name);
        if (content.Edicts.Def(id) is { } ed) return Counted.The(ed.Name);
        if (content.Offices.Def(id) is { } od) return od.Name;
        if (content.Offices.Rung(id) is { } rung) return rung.Name.ToLowerInvariant();
        if (content.Policies.Estate(id) is { } est) return Counted.Lower(est.Name);
        if (content.Companies.Def(id) is { } fc) return fc.Name;
        if (content.Nations.Def(id) is { } nd) return Systems.SenateActs.InASentence(nd.Name);
        return null;
    }
}
