using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The right to pass (docs/PASSAGE.md). A nation's sky is its own. A fleet of the house that lies in one, or sails through it, without leave is an insult, and is remembered. Leave is not commonly for sale: once in a
/// while a clerk of a nation comes to the back door with a paper, and it is a private bargain that nobody mentions. It can be made ordinary, but only higher up: by an Act of the Senate (the Law of Passage, which
/// may let any house buy it, or open the skies, or forbid the bargain), or by whoever leads the Reach, in a treaty for every house of it. RNG-free.
/// </summary>
public static class PassageSystem
{
    public const string Sold = "passage_sold", OpenSkies = "passage_open", Forbidden = "passage_forbidden", LawId = "law_of_passage";
#pragma warning disable CA2255
    [System.Runtime.CompilerServices.ModuleInitializer] internal static void Register() { lock (ReachRead.Also) foreach (var k in new[] { Sold, OpenSkies, Forbidden }) ReachRead.Also.Add(k); }
#pragma warning restore CA2255
    public static readonly string[] Acts = { "buy", "apologise", "stand", "treaty", "leave" }, Facts = { "pass_nation", "pass_price", "pass_place", "pass_fleet", "pass_times" };
    /// <summary>What an insult costs in a nation's regard, the first time and after; how many years a bargain and a treaty hold; what cargo sold under leave fetches a year; how often a clerk comes, and how near.</summary>
    public const int First = 8, After = 14, Years = 4, TreatyYears = 12, Cargo = 2, OfferOneIn = 6, OfferEvery = 7, Near = 3, TreatyRegard = 0;

    /// <summary>The nations with a sky on this map, by their houses.</summary>
    public static IEnumerable<Nation> Skies(World w) => w.Nations.Where(n => n.OnMap && !n.Fallen && w.House(n.HouseId) != null).OrderBy(n => n.Id, StringComparer.Ordinal);
    public static string Name(World w, Nation n) => Counted.Mid(w.House(n.HouseId)?.Name ?? n.Id);
    /// <summary>The nation whose sky a system is in, or null.</summary>
    public static Nation? Over(World w, string systemId) => w.PlanetHolder(systemId) is { } id && Nation.IsHouse(id) ? Skies(w).FirstOrDefault(n => n.HouseId == id) : null;
    public static Passage? Leave(World w, string nationId) => w.Passages.Where(p => p.NationId == nationId && p.Until >= w.Turn).OrderByDescending(p => p.Until).FirstOrDefault();
    /// <summary>Whether the house's ships may cross a nation's sky: by leave, by the open skies, because it is a client, or because they are at war and nobody asks.</summary>
    public static bool May(World w, Nation n) => Leave(w, n.Id) != null || n.Subdued(w.Turn) || w.Protagonist is { } p && w.AtWar(p.HouseId, n.HouseId) || SenateActs.Reach(w, OpenSkies) > 0 && n.Disposition >= TreatyRegard;
    /// <summary>The nations whose skies a fleet would cross without leave as it is ordered now.</summary>
    public static List<Nation> Crosses(World w, Fleet f) => f.IsAway || f.Strength <= 0 ? new() : new[] { f.SystemId }.Concat(f.Route).Select(s => Over(w, s)).OfType<Nation>().Distinct().Where(n => !May(w, n)).ToList();
    public static int Price(World w, Nation n) => Math.Max(4, (n.Disposition < -20 ? 16 : n.Disposition < 20 ? 11 : 8) * (SenateActs.Reach(w, Sold) > 0 ? 60 : 100) / 100);
    public static bool Offered(World w, Nation n) => w.Counter("pass_offer:" + n.Id) is > 0 and var t && w.Turn - t <= 1;
    public static int Times(World w, Nation n) => w.Counter("pass_insults:" + n.Id);

    public static void Tick(World w)
    {
        w.Passages.RemoveAll(p => p.Until < w.Turn || w.Nation(p.NationId) is not { } n || n.Fallen);
        if (w.Galaxy is not { } g || Deeds.Mine(w) is not { } mine) return;
        // leave that ran out this year, by its term or with a peace: the ships that lay there by right are told of it, and have the year to come away in
        foreach (var n in Skies(w).ToList())
        {
            if (May(w, n)) { w.WorldCounters["pass_may:" + n.Id] = w.Turn; continue; }
            if (w.Counter("pass_may:" + n.Id) is var had && had > 0 && had == w.Turn - 1 && Lies(w, mine, n) is { } late) w.Tell("warn", $"Your ships have no leave now to be in the sky of {Name(w, n)}, and {late.Name} is at {g.System(late.SystemId)?.Name}: bring it out within the year, or it is an insult", "galaxy:" + late.SystemId);
        }
        // an insult: one report a year, of the nation most often insulted
        foreach (var n in Skies(w).Where(n => !May(w, n) && w.Counter("pass_may:" + n.Id) is var had && (had == 0 || had < w.Turn - 1)).OrderByDescending(n => Times(w, n)))
        {
            if (Lies(w, mine, n) is not { } fleet) continue;
            int t = w.WorldCounters["pass_insults:" + n.Id] = Times(w, n) + 1; n.Disposition = Math.Max(-100, n.Disposition - (t == 1 ? First : After)); w.WorldCounters["pass_asked"] = Index(w, n);
            Deeds.LowerAll(w, "stirs_pass"); Deeds.Mark(w, t == 1 ? "stirs_pass_insult" : "stirs_pass_again"); w.Log($"{fleet.Name} lay in the sky of {Name(w, n)} at {g.System(fleet.SystemId)?.Name}, and had not asked."); w.Tell("warn", $"{Counted.Cap(Name(w, n))} say that your ships are in their sky without leave", "galaxy:" + fleet.SystemId);
            return;
        }
        // two bargains, and it is hardly a secret: somebody says that it should be done openly
        if (w.Counter("pass_bargains") >= 2 && SenateActs.Reach(w, Sold) + SenateActs.Reach(w, OpenSkies) + SenateActs.Reach(w, Forbidden) == 0 && w.Counter("pass_usual") == 0 && Skies(w).Any(n => Leave(w, n.Id) != null)) { w.WorldCounters["pass_usual"] = w.Turn; w.WorldCounters["pass_asked"] = Index(w, Skies(w).First(n => Leave(w, n.Id) != null)); Deeds.Mark(w, "stirs_pass_usual"); return; }
        // a clerk at the back door: seldom, and only from a neighbour who does not hate the house
        if (w.Turn < 4 || SenateActs.Reach(w, Sold) + SenateActs.Reach(w, OpenSkies) + SenateActs.Reach(w, Forbidden) > 0 || w.Counter("pass_last") is > 0 and var last && w.Turn - last < OfferEvery) return;
        var from = w.HoldingsOf(mine.Id).Select(h => h.SystemId).Concat(w.Fleets.Values.Where(f => f.OwnerId == mine.Id && !f.IsAway).Select(f => f.SystemId)).Where(s => s.Length > 0).Distinct().ToList();
        foreach (var n in Skies(w).Where(n => !May(w, n) && n.Disposition > -40))
        {
            if (Deeds.Roll(w, "clerk" + n.Id) % OfferOneIn != 0 || !w.HoldingsOf(n.HouseId).Any(h => from.Any(s => g.Hops(s, h.SystemId) is >= 0 and <= Near))) continue;
            w.WorldCounters["pass_last"] = w.Turn; w.WorldCounters["pass_offer:" + n.Id] = w.Turn; w.WorldCounters["pass_asked"] = Index(w, n); Deeds.Mark(w, "stirs_pass_offer"); return;
        }
    }
    /// <summary>A fleet of the house's in a nation's sky, and not over a holding of the house's own, or null.</summary>
    private static Fleet? Lies(World w, House mine, Nation n) => w.Fleets.Values.Where(f => f.OwnerId == mine.Id && !f.IsAway && f.Strength > 0 && f.Company.Length == 0 && Over(w, f.SystemId)?.Id == n.Id && !w.HoldingsOf(mine.Id).Any(h => h.SystemId == f.SystemId)).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    private static int Index(World w, Nation n) => w.Nations.IndexOf(n) + 1;
    private static Nation? Asked(World w, string target) => target.Length > 0 ? w.Nation(target) is { OnMap: true, Fallen: false } t ? t : null : w.Counter("pass_asked") is > 0 and var i && i <= w.Nations.Count && w.Nations[i - 1] is { OnMap: true, Fallen: false } n ? n : null;

    /// <summary>What the holds of the house's ships sell on the way through, in a year that it has leave: a line for each nation, and only for a house with ships.</summary>
    public static IEnumerable<(string Source, Resources Delta)> Lines(World w, string houseId)
    {
        if (houseId != w.Protagonist?.HouseId || w.Passages.Count == 0 || !w.Fleets.Values.Any(f => f.OwnerId == houseId && f.Strength > 0)) yield break;
        foreach (var n in Skies(w).Where(n => Leave(w, n.Id) != null && !w.AtWar(houseId, n.HouseId))) yield return ($"cargo sold under leave from {Name(w, n)}", new Resources { Credits = Cargo });
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (Asked(w, target) is not { } n || Deeds.Mine(w) is not { } house) return null; string name = Name(w, n); bool war = w.AtWar(house.Id, n.HouseId); void Done() => Deeds.LowerAll(w, "stirs_pass");
        switch (act)
        {
            case "buy":
                int price = Price(w, n); bool open = SenateActs.Reach(w, Sold) > 0;
                return new Doing { Label = open ? "Buy leave to pass" : "Buy leave, and say nothing", Icon = "scroll-quill", Credits = price, Words = $"your ships may cross for {Counted.Of(Years, "year")}, and sell {Money.Credits(Cargo)} of cargo a year there", Chip = Counted.Of(Years, "year") + " of leave", Said = $"buy leave from {name}",
                    No = war ? "you are at war with them" : May(w, n) ? "your ships may cross already" : SenateActs.Reach(w, Forbidden) > 0 ? "the Law of Passage forbids a house to buy it" : !open && !Offered(w, n) ? "it is not for sale: such a bargain is private, and it is they who offer it" : null,
                    Act = () => { w.Passages.Add(new Passage { NationId = n.Id, Kind = "bought", Until = w.Turn + Years }); w.WorldCounters["pass_bargains"] = w.Counter("pass_bargains") + 1; n.Disposition = Math.Min(100, n.Disposition + 4); Done(); w.Log(open ? $"{house.Name} bought leave to cross the sky of {name}, over a counter, and was given a receipt." : $"{house.Name} came to have a paper, with the seal of {name} on it. Nobody asked how."); } };
            case "apologise": return Times(w, n) == 0 ? null : new Doing { Label = "Say that you are sorry", Icon = "dove", Influence = 1, Credits = 3, Words = $"the regard of {name} rises by {First + 4}", Chip = $"+{First + 4} regard", Said = $"make it up with {name}",
                    No = war ? "you are at war with them" : w.Counter("pass_sorry:" + n.Id) is > 0 and var s && w.Turn - s < 3 ? "you have been sorry very lately" : null, Act = () => { n.Disposition = Math.Min(100, n.Disposition + First + 4); w.WorldCounters["pass_sorry:" + n.Id] = w.Turn; w.WorldCounters["pass_insults:" + n.Id] = Math.Max(0, Times(w, n) - 1); Done(); w.Log($"{house.Name} sent a present to {name}, and a letter which said that the charts had been old."); } };
            case "stand": return new Doing { Label = "Say that the sky is nobody's", Icon = "flying-flag", Good = false, Words = $"1 legitimacy, and the regard of {name} falls by 6", Chip = "−6 regard", Said = $"answer {name} proudly",
                    Act = () => { n.Disposition = Math.Max(-100, n.Disposition - 6); LegitimacyBook.Move(w, house, 1, LegitimacyBook.Beyond, $"Gave no ground to {name}"); Done(); w.Log($"{house.Name} wrote to {name} that nobody owns a sky. It was read aloud there, twice."); } };
            case "treaty": return new Doing { Label = "Make a treaty of it", Icon = "shaking-hands", Influence = 4, Words = $"every house of the Reach may cross for {Counted.Of(TreatyYears, "year")}; 4 legitimacy, and their regard rises by 10", Chip = "Leave for all", Said = $"make a treaty of passage with {name}",
                    No = !Deeds.InTheChair(w) ? "that is for whoever leads the Reach" : war ? "you are at war with them" : Leave(w, n.Id)?.Kind == "treaty" ? "there is one already" : n.Disposition < TreatyRegard ? $"they do not think well enough of the Reach ({Counted.Signed(n.Disposition)} of 0)" : null, Act = () => { Treaty(w, n, house); Done(); } };
            case "leave": return new Doing { Label = "Say nothing about it", Icon = "hourglass", Good = false, Words = Times(w, n) > 0 ? "it is remembered" : "nothing is bought", Chip = Times(w, n) > 0 ? "Remembered" : "Nothing bought", Said = "say nothing", Act = Done };
        }
        return null;
    }
    private static void Treaty(World w, Nation n, House by)
    {
        w.Passages.RemoveAll(p => p.NationId == n.Id); w.Passages.Add(new Passage { NationId = n.Id, Kind = "treaty", Until = w.Turn + TreatyYears }); n.Disposition = Math.Min(100, n.Disposition + 10); w.WorldCounters["pass_insults:" + n.Id] = 0;
        LegitimacyBook.Move(w, by, 4, LegitimacyBook.Beyond, $"A treaty of passage with {Name(w, n)}"); w.Log($"{by.Name} made a treaty with {Name(w, n)}: a ship of the Reach might cross their sky, and one of theirs the Reach's, for {Counted.Of(TreatyYears, "year")}. The clerks who had sold it at the back door were sorry.");
    }
    public static string? Fact(World w, string key) => Asked(w, "") is not { } n ? "" : key switch
    {
        "pass_nation" => Name(w, n), "pass_price" => Money.Credits(Price(w, n)), "pass_times" => Counted.Word(Math.Max(2, Times(w, n))),
        "pass_place" => w.Fleets.Values.Where(f => f.OwnerId == w.Protagonist?.HouseId && Over(w, f.SystemId)?.Id == n.Id).OrderBy(f => f.Id, StringComparer.Ordinal).Select(f => w.Galaxy?.System(f.SystemId)?.Name).FirstOrDefault() ?? "",
        "pass_fleet" => w.Fleets.Values.Where(f => f.OwnerId == w.Protagonist?.HouseId && Over(w, f.SystemId)?.Id == n.Id).OrderBy(f => f.Id, StringComparer.Ordinal).Select(f => Counted.Mid(f.Name)).FirstOrDefault() ?? "", _ => ""
    };
}
