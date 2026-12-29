using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// Every position in the Reach that makes law or decrees anything, from the head of a house to the throne: how it is come by, who has it
/// now, what it sets, what it may decree and what else falls to it (docs/LAW_AND_OFFICE.md). The Laws window's Positions tab reads this
/// list; a test holds that every law's scope and every decree's issuer has its place in it.
/// </summary>
public static class Positions
{
    /// <summary>A position. <paramref name="Scope"/> is the scope of the laws it sets, <paramref name="Issuer"/> the kind of decree it may issue; either may be empty.</summary>
    public sealed record Def(string Id, string Level, string Icon, string Name, string Scope, string Issuer, string How, string Does);
    /// <summary>A position as it stands for the player: who has it, the laws it sets and the decrees it may issue.</summary>
    public sealed record Card(Def Def, bool Mine, string Who, IReadOnlyList<LawDef> Laws, IReadOnlyList<EdictDef> Decrees);

    public const string House = "The house", Council = "The house's council", Region = "The region", Service = "A rank in a service", Chamber = "The chamber", Ladder = "The ladder of offices", Great = "The great offices", Top = "The head of the state";
    private static Def Post(string role, string icon) => new("post:" + role, Council, icon, HouseholdSystem.RoleName(role), "post:" + role, EdictSystem.PostPrefix + role, "The head names one of the house to it, from House, Council.", HouseholdSystem.RoleDoes(role));

    public static readonly IReadOnlyList<Def> All = new List<Def>
    {
        new("head", House, "castle", "Head of a house", "house", EdictSystem.Head, "By birth, or by the last head's will.", "speaks for the house in everything: its marriages, its money, its wars and its laws"),
        new("world", House, "ringed-planet", "Holder of worlds", "world", "", "By settling a world, buying one, winning one or marrying into one.", "sets the law of each world by itself as well, from the world's own page"),
        Post(HouseholdSystem.Steward, "abacus"), Post(HouseholdSystem.Marshal, "crossed-sabres"), Post(HouseholdSystem.Chancellor, "tied-scroll"), Post(HouseholdSystem.Spymaster, "cowled"), Post(HouseholdSystem.Envoy, "dove"), Post(HouseholdSystem.Advocate, "scales"),
        new("region", Region, "flying-flag", "First house of a region", "region", EdictSystem.Region, "By holding more there than any other house.", "its law falls on its own worlds there, and its decrees on everybody's"),
        new("officer", Service, "military", "Commander of the navy, or above", "", EdictSystem.Officer, "By years and victories in the navy.", "sails the region's lanes, drills its crews and answers to the Admiral"),
        new("judge", Service, "scales", "Judge or justice", "", EdictSystem.Judge, "By years in the law and cases well heard.", "hears the region's cases, and whatever is appealed from them"),
        new("governor", Service, "columns", "Governor or minister", "", EdictSystem.Governor, "By years at a desk in the stewards' service.", "keeps a region's accounts, and is watched for what sticks to the fingers"),
        new("senator", Chamber, "vote", "A house of the Senate", "senate", "", "Every house of the Reach has its votes.", "moves motions, votes on them, and carries the Acts that bind everybody"),
        new("bench", Chamber, "public-speaker", "Leader of a bench", "bench", EdictSystem.Bench, "By standing first in the party, or founding one.", "settles what the bench stands for, and whips its votes"),
        new("quaestor", Ladder, "coins-pile", "Quaestor", "", EdictSystem.Quaestor, "Elected every fifth year, from the age of twenty-five.", "reads the Reach's accounts, and says what is wrong with them or does not"),
        new("aedile", Ladder, "laurels", "Aedile", "", EdictSystem.Aedile, "Elected every fifth year from those who have been quaestor, from the age of thirty.", "keeps the markets honest and gives the games"),
        new("praetor", Ladder, "wax-seal", "Praetor", "", EdictSystem.Praetor, "Elected every fifth year from those who have been quaestor, from the age of thirty-four.", "sits in judgment between the houses, and says how the law will be read"),
        new("admiral", Great, "fleet", "Admiral of the Reach", "office:admiral", EdictSystem.Admiral, "The Senate commissions one, a commander of the navy.", "sails the Reach Squadron, which the chair pays for"),
        new("treasurer", Great, "treasury_pool", "Treasurer of the Reach", "office:treasurer", EdictSystem.Treasurer, "The Senate commissions one, risen in the stewards' service.", "has the keys to the Reach's coffers, and a stipend from the chair"),
        new("speaker", Great, "public-speaker", "Speaker of the Senate", "office:speaker", EdictSystem.Speaker, "The Senate commissions one, risen in the law.", "says who is heard and when, and has three votes more"),
        new("chair", Top, "office-chair", "The chair", "chair", "", "By holding the capital.", "takes the Reach's tolls, and pays its officers out of them"),
        new("consul", Top, "columns", "Consul", "", EdictSystem.State, "Two are elected every tenth year, from the age of forty, from those who have been praetor.", "presides over the chamber, speaks for the Reach abroad, and has a veto once a term"),
        new("powers", Top, "crisis", "Holder of the emergency powers", "", EdictSystem.Powers, "Voted by the Senate in the worst years, for a term.", "commands without asking, until the powers are laid down"),
        new("throne", Top, "throne-king", "Emperor", "emperor", EdictSystem.Throne, "By taking the throne, or being born to it.", "rules where the consuls did, and issues what they and the powers may issue besides"),
    };
    public static readonly string[] Levels = { House, Council, Region, Service, Chamber, Ladder, Great, Top };

    /// <summary>The positions of an age: no throne in a republic, and no consuls or ladder under a throne.</summary>
    public static List<Card> Of(World w, ContentDatabase c)
    {
        var p = w.Protagonist; var list = new List<Card>(); if (p == null || w.House(p.HouseId) is not { } house) return list;
        foreach (var d in All)
        {
            if (w.IsImperium ? d.Level == Ladder || d.Id is "consul" or "powers" : d.Id == "throne") continue;
            var laws = d.Scope.Length == 0 ? new List<LawDef>() : c.Policies.Laws.Where(l => l.Scope == d.Scope && SenateActs.Dormant(w, l.Id) == null).ToList();
            var decrees = d.Issuer.Length == 0 ? new List<EdictDef>() : c.Edicts.Defs.Where(e => e.Issuer == d.Issuer || d.Id == "throne" && e.Issuer is (EdictSystem.State or EdictSystem.Powers)).ToList();
            string? held = d.Issuer.Length > 0 ? EdictSystem.PositionOf(w, p, d.Issuer) : null;
            bool mine = held != null || d.Scope == "senate" && w.OfTheReach(house.Id) || d.Scope.Length > 0 && d.Scope != "senate" && PolicySystem.HoldsScope(w, house.Id, d.Scope);
            list.Add(new Card(d, mine, mine ? Mine(w, p, house, d, held) : Other(w, house, d), laws, decrees));
        }
        return list;
    }
    private static string Mine(World w, Character p, House house, Def d, string? held)
    {
        if (d.Level == Council) return w.Char(house.Duty(d.Id["post:".Length..])?.HolderId ?? "") is { } h ? h.Id == p.Id ? "You" : h.Name : house.Name;
        if (d.Id == "world") return Counted.Worlds(w.HoldingsOf(house.Id).Count(h => h.IsPlanet));
        if (d.Id == "region") return string.Join(", ", PolicySystem.RegionsDominated(w, house.Id).Select(r => w.Galaxy?.Region(r)?.Name ?? r));
        return d.Id switch { "senator" => "Your house", "bench" => w.Factions.FirstOrDefault(f => f.LeaderHouseId == house.Id)?.Name ?? "Your house", _ => held != null ? "You" : "Your house" };
    }
    private static string Other(World w, House house, Def d)
    {
        string Named(IEnumerable<OfficeHolding> xs) => string.Join(", ", xs.Select(x => w.Char(x.CharacterId)?.Name).Where(n => n != null));
        string who = d.Id switch
        {
            _ when d.Level == Council => "Nobody holds the post",
            _ when d.Level == Ladder => Named(LadderSystem.Holders(w, d.Issuer)),
            "admiral" or "treasurer" or "speaker" => OfficeSystem.Holding(w, d.Id) is { } o ? w.Char(o.CharacterId)?.Name ?? "" : "",
            "consul" => Named(new[] { OfficeSystem.Holding(w, "consul_senior"), OfficeSystem.Holding(w, "consul_junior") }.Where(x => x != null).Select(x => x!)),
            "chair" => RegionSystem.CapitalHolder(w)?.Name ?? "",
            "throne" => ThroneSystem.Emperor(w)?.Name ?? "",
            "powers" => EmergencySystem.Holder(w)?.Name ?? "Not in force",
            "bench" => FactionSystem.Of(w, house.Id) is { } b ? w.House(b.LeaderHouseId)?.Name ?? "" : "Your house sits on no bench",
            "world" => "Your house holds none", "region" => "Another house is first in yours",
            _ when d.Level == Service => "Not your rank", _ => ""
        };
        return who.Length > 0 ? who : "Empty";
    }
}
