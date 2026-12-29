using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The far country wakes up (docs/STIRRINGS.md). In the half of the map nobody claims, people have gone to live. A camp round a mine or a wreck becomes a town, a town says that it is nobody's, and free towns near one
/// another make a league; and somebody has to say whether they are citizens, clients, or a problem. Until then a house may trade with them, help them, raid them, take them under its hand or bring them in. RNG-free.
/// </summary>
public static class TownSystem
{
    public const string GrowsFlag = "stirs_town_grows", FreeFlag = "stirs_town_free", LeagueFlag = "stirs_town_league";
    public static readonly string[] Acts = { "trade", "help", "raid", "client", "citizens", "leave", "league_citizens", "league_clients", "league_free", "league_foes", "league_senate" };
    public static readonly string[] Facts = { "town_name", "town_trade", "town_people", "town_near", "town_league", "town_names", "town_years" };
    public const int Most = 10, Seeds = 3, NewEvery = 5, ToTown = 8, ToFree = 8, LeagueHops = 6, TradeCredits = 5, HelpCredits = 4, ClientRegard = 15, CitizenRegard = 35, RaidHulls = 3;
    public static readonly string[] StageNames = { "", "A camp", "A town", "A free town" };
    private static readonly (string Name, string Trade)[] Places =
    {
        ("Lantern", "ice"), ("Sallow's Rest", "old hulls, broken for the metal"), ("Tenpenny", "ore from one deep shaft"), ("The Ladder", "ice"), ("Far Kettle", "fuel, skimmed and boiled down"), ("Muster", "the pensions of old soldiers"),
        ("Halfway", "beds, and a repair dock"), ("Oddment", "whatever falls off ships"), ("Cold Harbour", "ice"), ("Patience", "a fungus that takes three years to ripen"), ("Nailhead", "ore, and arguments about ore"), ("Mother's Bench", "salt"),
        ("Last Orders", "drink"), ("Grievance", "a mine, and a lawsuit about the mine"), ("Thimble", "small parts, very well made"), ("Windowsill", "glass"),
    };

    public static int People(Town t) => t.People * 100;
    public static Town? Of(World w, string id) => id.Length > 0 ? w.Towns.FirstOrDefault(t => t.Id == id) : null;
    public static Town? At(World w, string systemId) => w.Towns.FirstOrDefault(t => t.SystemId == systemId);
    /// <summary>The town the year's report is of.</summary>
    public static Town? Asked(World w) => w.Towns.FirstOrDefault(t => t.Id == "town_" + w.Counter("town_asked")) ;
    public static bool Known(World w, Town t) => !UnlitSystem.IsDark(w, t.SystemId);
    /// <summary>In words, for the map and its panel: "a free town of 4,200, of the Lantern League".</summary>
    public static string Says(World w, Town t) => $"{StageNames[t.Stage].ToLowerInvariant()} of {People(t).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)}{(t.League && w.League is { } l ? $", of the {l.Name}" : "")}{(t.PatronId.Length > 0 && w.House(t.PatronId) is { } p ? $", under the hand of {(p.Id == w.Protagonist?.HouseId ? "your house" : p.Name)}" : "")}";
    /// <summary>What it pays the house whose client it is, a year.</summary>
    public static int Tribute(Town t) => t.PatronId.Length == 0 ? 0 : t.Stage;
    public static int Profit(Town t) => t.Trades ? t.Stage : 0;

    public static void Tick(World w)
    {
        if (w.Galaxy is not { } g || w.Unlit == null) return; var mine = Deeds.Mine(w); if (mine == null) return;
        // a world that somebody holds stands where it was (a colony takes it in as it is planted: Joined); a nation come to live near by does not unmake a town
        foreach (var t in w.Towns.Where(t => g.System(t.SystemId) == null || w.PlanetOf(t.SystemId) != null).ToList()) { if (w.PlanetOf(t.SystemId) is { } over) Joined(w, t, over, false); else w.Towns.Remove(t); }
        if (w.Counter("town_first") == 0) { w.WorldCounters["town_first"] = w.Turn; for (int i = 0; i < Seeds; i++) if (Found(w) is { } s) { s.Since = s.StageSince = w.Turn - 2 * i - 1; s.People += 2 * i; } }
        else if (w.Towns.Count < Most && w.Turn - w.Counter("town_last") >= NewEvery && Found(w) is { } n && Known(w, n)) w.Log($"Somebody had lit a stove at {g.System(n.SystemId)!.Name}. It was a camp of {People(n).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)}, it lived by {n.Trade}, and it called itself {n.Name}.");
        foreach (var t in w.Towns)
        {
            int age = w.Turn - t.StageSince; t.People += Math.Max(1, t.People / (t.Trades || t.Helped > 0 && w.Turn - t.Helped < 5 ? 8 : 12)); if (t.Raided > 0 && w.Turn - t.Raided < 3) t.People = Math.Max(3, t.People - t.People / 6);
            if (t.PatronId.Length > 0 && w.House(t.PatronId) is { } patron) { patron.Treasury.Credits += Tribute(t); TurnStages.Note(w, patron, $"Tribute from {t.Name}", Tribute(t)); } else t.PatronId = "";
            if (t.Trades) { mine.Treasury.Credits += Profit(t); TurnStages.Note(w, mine, $"Trade with {t.Name}", Profit(t)); if (t.Regard < 60) t.Regard++; }
            int haste = t.Trades ? 2 : 0; if (t.Helped > 0) haste++;
            if (t.Stage == 1 && age >= ToTown - haste) { Grow(w, t, 2); Ask(w, t, GrowsFlag); }
            else if (t.Stage == 2 && age >= ToFree - haste && t.PatronId != mine.Id) { t.PatronId = ""; Grow(w, t, 3); Ask(w, t, FreeFlag); }
            else if (t.Stage >= 2 && !t.League && t.PatronId.Length == 0 && age >= 2 && Deeds.Roll(w, "patron" + t.Id) % 14 == 0 && Deeds.Reach(w).Where(h => h.Id != mine.Id && h.Treasury.Credits >= 30).OrderBy(h => Far(w, t, h)).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault() is { } near && Far(w, t, near) <= 9)
            { t.PatronId = near.Id; if (Known(w, t)) { w.Log($"{near.Name} took {t.Name} under its hand, and sent a flag and a man to look after the flag."); w.Tell("info", $"{t.Name}, in the far country, has become a client of {near.Name}", "galaxy:" + t.SystemId); } }
        }
        Leagues(w, mine);
    }
    private static int Far(World w, Town t, House h) => w.HoldingsOf(h.Id).Where(x => x.SystemId.Length > 0).Select(x => w.Galaxy!.Hops(t.SystemId, x.SystemId)).Where(n => n >= 0).DefaultIfEmpty(99).Min();
    private static Town? Found(World w)
    {
        var g = w.Galaxy!; var used = w.Towns.Select(t => t.SystemId).ToHashSet(); var names = w.Towns.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
        // where somebody could have got to, and it could be heard of: a star of the wilds on the house's charts, not next door to a settled one
        var at = NationSystem.Wilds(w).Where(s => !used.Contains(s) && w.PlanetOf(s) == null && s != w.Picket?.SystemId && !UnlitSystem.IsDark(w, s) && UnlitSystem.PlaceAt(w, s) == null).OrderBy(s => g.Neighbors(s).Any(used.Contains) ? 1 : 0).ThenBy(s => Deeds.Hash(Deeds.Salt(w) + "town" + s)).FirstOrDefault();
        var p = Places.Where(p => !names.Contains(p.Name) && w.Counter("town_had:" + p.Name) == 0).OrderBy(p => Deeds.Hash(Deeds.Salt(w) + p.Name)).FirstOrDefault(); if (at == null || p.Name == null) return null;
        int n = w.Counter("towns") + 1; w.WorldCounters["towns"] = n; w.WorldCounters["town_last"] = w.Turn; w.WorldCounters["town_had:" + p.Name] = 1; var t = new Town { Id = "town_" + n, SystemId = at, Name = p.Name, Trade = p.Trade, People = 4 + (int)(Deeds.Hash(at) % 6), Since = w.Turn, StageSince = w.Turn }; w.Towns.Add(t); return t;
    }
    private static void Grow(World w, Town t, int stage)
    {
        t.Stage = stage; t.StageSince = w.Turn; t.People += t.People / 2 + 4; if (!Known(w, t)) return; string at = w.Galaxy!.System(t.SystemId)!.Name;
        w.Log(stage == 2 ? $"{t.Name}, at {at}, put up a hall, a clock and a gallows, in that order, and was a town." : $"{t.Name} took down the only flag it had, burned it for warmth, and declared that it was nobody's.");
        w.Tell("info", stage == 2 ? $"The camp at {at} has become a town, {t.Name}, of {People(t).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)}" : $"{t.Name}, in the far country, has declared itself a free town", "galaxy:" + t.SystemId); MapMarks.Add(w, MapMarks.Colony, t.SystemId, MapMarks.Sometime(w, t.SystemId), "", "", stage == 2 ? $"{t.Name} becomes a town" : $"{t.Name} declares itself free");
    }
    private static void Ask(World w, Town t, string flag) { if (!Known(w, t) || w.Turn < 4 || w.WorldFlags.Any(f => f.StartsWith("stirs_town", StringComparison.Ordinal))) return; w.WorldCounters["town_asked"] = int.Parse(t.Id[5..]); Deeds.Mark(w, flag); }

    private static void Leagues(World w, House mine)
    {
        if (w.League is { } l)
        {
            if (l.Settled.Length == 0 && w.Turn - l.Since >= Deeds.Keeps && !w.WorldFlags.Contains(LeagueFlag)) Chair(w);
            if (l.Settled == "foes" && w.Turn - l.SettledIn is > 0 and <= 5 && mine.Treasury.Credits > 0) { int n = Math.Min(2, w.Towns.Count(t => t.League)); if (n > 0) { mine.Treasury.Credits -= n; TurnStages.Note(w, mine, $"Raids out of the {l.Name}", -n); } }
            foreach (var t in w.Towns.Where(t => t.Stage == 3 && !t.League && t.PatronId.Length == 0 && w.Turn - t.StageSince >= 2 && w.Towns.Any(o => o.League && w.Galaxy!.Hops(o.SystemId, t.SystemId) is >= 0 and <= LeagueHops))) { t.League = true; w.Log($"{t.Name} joined the {l.Name}, and sent it a chair."); }
            if (w.Towns.All(t => !t.League)) w.League = null; return;
        }
        var free = w.Towns.Where(t => t.Stage == 3 && t.PatronId.Length == 0).ToList(); foreach (var a in free)
        {
            var with = free.Where(b => w.Galaxy!.Hops(a.SystemId, b.SystemId) is >= 0 and <= LeagueHops).ToList(); if (with.Count < 2) continue;
            w.League = new TownLeague { Name = Bare(with.OrderByDescending(t => t.People).First().Name) + " League", Since = w.Turn }; foreach (var t in with) t.League = true; Deeds.LowerAll(w, "stirs_town"); Deeds.Mark(w, LeagueFlag);
            w.Log($"{Deeds.List(with.Select(t => t.Name))} made a league, on one sheet of paper, and sent a copy to every house in the Reach. Most of the houses had to look them up."); w.Tell("warn", $"The free towns of the far country have made a league, the {w.League.Name}, and ask what the Reach means to call them", "galaxy:" + a.SystemId); return;
        }
    }
    private static string Bare(string n) => n.StartsWith("The ", StringComparison.Ordinal) ? n[4..] : n;
    /// <summary>Nobody else said: the one at the head of the Reach decides, by temper.</summary>
    private static void Chair(World w)
    {
        var chair = Deeds.Chair(w); if (chair == null || w.League is not { } l) return; var c = Economy.HeadOf(w, chair); if (c?.NatureTraits.Any(t => t is "Ruthless" or "Ambitious" or "Cruel") == true && chair.Id != w.Protagonist?.HouseId) { Settle(w, "clients", chair); return; } Settle(w, "free", chair);
    }
    private static List<Town> In(World w) => w.Towns.Where(t => t.League).OrderByDescending(t => t.People).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
    private static void Settle(World w, string how, House by)
    {
        var l = w.League!; l.Settled = how; l.SettledIn = w.Turn; Deeds.LowerAll(w, "stirs_town"); bool mine = by.Id == w.Protagonist?.HouseId; var all = In(w);
        switch (how)
        {
            case "clients": foreach (var t in all) { t.PatronId = by.Id; if (mine) t.Regard -= 10; } LegitimacyBook.Move(w, by, 2, LegitimacyBook.Land, $"Took the {l.Name} under its hand"); w.Log($"The {l.Name} was told that it had a protector. {by.Name} sent the terms, and a ship to wait for the answer."); break;
            case "free": LegitimacyBook.Move(w, by, 2, LegitimacyBook.Beyond, $"Called the {l.Name} free, and meant it"); if (mine) foreach (var t in all) { t.Trades = true; t.Regard += 25; } w.Log($"{by.Name} wrote to the {l.Name} as one writes to a neighbour. The letter was read aloud in {all.FirstOrDefault()?.Name}, twice."); break;
            case "citizens":
                LegitimacyBook.Move(w, by, 5, LegitimacyBook.Land, $"Made citizens of the {l.Name}"); w.Log($"The people of the {l.Name} were made citizens of {(w.IsImperium ? "the Imperium" : "the Republic")}. The clerk who took the names ran out of paper in {all.FirstOrDefault()?.Name}."); if (all.OrderByDescending(t => t.Regard).ThenByDescending(t => t.People).FirstOrDefault() is { } first) BringIn(w, first, by);
                if (mine) foreach (var t in In(w)) { t.Regard += 30; t.Trades = true; } break;
            case "foes": foreach (var t in all) { t.People = Math.Max(3, t.People / 2); t.Raided = w.Turn; t.Regard = -60; t.Trades = false; } by.Treasury.Credits += 4 * all.Count; TurnStages.Note(w, by, $"Taken out of the {l.Name}", 4 * all.Count); LegitimacyBook.Move(w, by, -4, LegitimacyBook.Beyond, $"Burned the {l.Name}"); w.Log($"{by.Name} sent ships to the {l.Name}. {all.FirstOrDefault()?.Name} had no guns, and rang its fire bell until the bell was hit."); break;
        }
        w.Tell(how == "foes" ? "warn" : "good", $"{(mine ? "You have" : by.Name + " has")} settled what the {l.Name} is: {(how == "citizens" ? "its people are citizens" : how == "clients" ? "its towns are clients" : how == "free" ? "it is free, and a neighbour" : "it is an enemy")}", "galaxy:" + (all.FirstOrDefault()?.SystemId ?? ""));
    }
    /// <summary>A town that has asked to come in, or been asked: it is a world of the house from that day, under its own name.</summary>
    private static Holding? BringIn(World w, Town t, House by)
    {
        var cat = Deeds.Of(w)?.Content.Holdings; if (cat == null) return null; var h = SystemWorks.Settle(w, cat, by, t.SystemId, asked: true); if (h != null) ProvinceSystem.Seed(w, cat); return h;
    }
    /// <summary>A town is part of a world that somebody holds: the world has its name, and what it paid in trade and in tribute is paid no more. Unless they asked for it, it is told.</summary>
    public static void Joined(World w, Town t, Holding h, bool asked)
    {
        w.Towns.Remove(t); if (h.Name.EndsWith(" Colony", StringComparison.Ordinal)) h.Name = t.Name; h.Prosperity = Math.Max(h.Prosperity, 50); if (asked || !Known(w, t)) return; bool ours = h.OwnerId == w.Protagonist?.HouseId; string by = w.House(h.OwnerId)?.Name ?? "Somebody";
        w.Log($"{by} planted its flag at {w.Galaxy?.System(t.SystemId)?.Name}, where {t.Name} had been getting on without one. {t.Name} was part of a world of {by}'s from that day, and was not asked."); w.Tell(ours ? "good" : "warn", $"{t.Name}, in the far country, is part of a world of {(ours ? "yours" : by + "'s")} now{(t.Trades && !ours ? ", and your trade with it is over" : "")}", "galaxy:" + t.SystemId);
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (Deeds.Mine(w) is not { } house || w.Protagonist is not { } me) return null; int hulls = w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.IsAway && !f.LaidUp).Sum(f => f.Strength);
        if (act.StartsWith("league_", StringComparison.Ordinal))
        {
            if (w.League is not { Settled.Length: 0 } l) return null; var all = In(w); int n = all.Count;
            return act switch
            {
                "league_citizens" => new Doing { Label = "Make citizens of them", Words = $"5 legitimacy; {all.OrderByDescending(t => t.Regard).ThenByDescending(t => t.People).FirstOrDefault()?.Name} becomes a world of yours, and the others trade with you", Chip = "Citizens", Icon = "scales", Influence = 5, Credits = 4, Said = $"make citizens of the {l.Name}", Act = () => Settle(w, "citizens", house) },
                "league_clients" => new Doing { Label = "Take them as clients", Words = $"{Counted.Of(n, "town")} under your hand, paying {Money.Credits(all.Sum(t => t.Stage))} a year", Chip = "Clients", Icon = "coins-pile", Influence = 3, Said = $"take the {l.Name} as clients", No = hulls < RaidHulls ? $"it wants {Counted.Hulls(RaidHulls)} to be believed, and you have {hulls}" : null, Act = () => Settle(w, "clients", house) },
                "league_free" => new Doing { Label = "Call them free", Words = $"2 legitimacy, and all of them trade with you ({Money.Credits(all.Sum(t => t.Stage))} a year)", Chip = "Neighbours", Icon = "dove", Influence = 1, Said = $"call the {l.Name} free", Act = () => Settle(w, "free", house) },
                "league_foes" => new Doing { Label = "Break it up", Words = $"{Money.Credits(4 * n)} taken, 4 legitimacy lost, and five years of raids after it", Chip = "An enemy", Icon = "threat", Good = false, Manpower = 5, Said = $"break up the {l.Name}", No = hulls < RaidHulls * 2 ? $"it wants {Counted.Hulls(RaidHulls * 2)}, and you have {hulls}" : null, Act = () => Settle(w, "foes", house) },
                "league_senate" => new Doing { Label = "Leave it to the one who leads the Reach", Words = Deeds.InTheChair(w) ? "that is you: the letter is put by" : $"{Deeds.Chair(w)?.Name ?? "nobody"} decides next year", Chip = "Not yours to say", Icon = "hourglass", Good = false, Said = "leave it to others", Act = () => Deeds.LowerAll(w, "stirs_town") },
                _ => null
            };
        }
        var t = target.Length > 0 ? Of(w, target) : Asked(w); if (t == null || !Known(w, t)) return null; bool ours = t.PatronId == house.Id, others = t.PatronId.Length > 0 && !ours; string name = t.Name; string patron = w.House(t.PatronId)?.Name ?? "";
        void Done() => Deeds.LowerAll(w, "stirs_town");
        switch (act)
        {
            case "trade": return new Doing { Label = "Open trade", Words = $"{Money.Credits(t.Stage)} a year from {name} while it lasts, and more as it grows", Chip = "+" + Money.Show(t.Stage) + " a year", Icon = "trade", Credits = TradeCredits, Said = $"open trade with {name}", No = t.Trades ? "you trade already" : t.Regard <= -30 ? "they will not trade with you" : null, Act = () => { t.Trades = true; t.Regard += 10; w.Log($"{house.Name} sent a ship to {name} with flour, lamp oil and a schoolteacher. The teacher stayed."); Done(); } };
            case "help": return new Doing { Label = "Send people and tools", Words = $"{name} grows faster, and thinks 20 the better of you", Chip = "+20", Icon = "population", Credits = HelpCredits, Manpower = 2, Said = $"send help to {name}", No = t.Helped > 0 && w.Turn - t.Helped < 4 ? $"you did, in year {t.Helped}" : null, Act = () => { t.Helped = w.Turn; t.People += 6; t.Regard = Math.Min(100, t.Regard + 20); w.Log($"{house.Name} sent {name} two hundred people who had asked to go, and a pump."); Done(); } };
            case "raid": return new Doing { Label = "Raid it", Words = $"{Money.Credits(2 + 2 * t.Stage)} taken, 2 legitimacy lost, and {name} will not forget it", Chip = "+" + Money.Show(2 + 2 * t.Stage), Icon = "threat", Good = false, Manpower = 2, Said = $"raid {name}", No = ours ? "it is under your own hand" : hulls < RaidHulls ? $"it wants {Counted.Hulls(RaidHulls)}, and you have {hulls}" : t.Raided > 0 && w.Turn - t.Raided < 4 ? "there is nothing left to take" : null,
                Act = () => { t.Raided = w.Turn; t.Trades = false; t.People = Math.Max(3, t.People * 2 / 3); t.Regard = -70; house.Treasury.Credits += 2 + 2 * t.Stage; LegitimacyBook.Move(w, house, -2, LegitimacyBook.Beyond, $"Raided {name}"); if (w.House(t.PatronId) is { } p && Economy.HeadOf(w, p) is { } ph) RegardBook.Move(w, ph.Id, me.Id, -15, RegardBook.Answered, $"Raided {name}, which was mine"); w.Log($"{house.Name}'s ships came to {name} at supper time. They took the strongbox and the supper."); MapMarks.Add(w, MapMarks.Raid, t.SystemId, MapMarks.Sometime(w, t.SystemId), house.Id, "", $"{house.Name} raids {name}"); Done(); } };
            case "client": return new Doing { Label = "Take it as a client", Words = $"{Money.Credits(t.Stage)} a year in tribute, and it does not go its own way", Chip = "+" + Money.Show(t.Stage) + " a year", Icon = "flying-flag", Influence = 2, Said = $"take {name} as a client", No = ours ? "it is one already" : others ? $"it is {patron}'s" : t.League ? $"it is of the {w.League?.Name}, and answers with it" : t.Stage < 2 ? "it is only a camp: there is nobody to sign" : t.Regard < ClientRegard && hulls < 6 ? $"it wants their goodwill ({t.Regard} of {ClientRegard}) or six hulls" : null,
                Act = () => { t.PatronId = house.Id; if (t.Regard < ClientRegard) t.Regard -= 15; w.Log($"{name} put its mark to a paper, and was {house.Name}'s client. The paper was hung in the hall, facing the wall."); Done(); } };
            case "citizens": return new Doing { Label = "Bring it in", Words = $"{name} becomes a world of yours", Chip = "A new world", Icon = "castle", Influence = 3, Credits = 8, Manpower = 3, Said = $"bring {name} in", No = others ? $"it is {patron}'s" : t.League ? $"it is of the {w.League?.Name}, and answers with it" : t.Stage < 2 ? "it is only a camp" : t.Regard < CitizenRegard ? $"they do not think well enough of you ({t.Regard} of {CitizenRegard})" : null, Act = () => { Done(); if (BringIn(w, t, house) != null) w.Log($"{name} voted, by a show of hands in the only warm room it had, to be {house.Name}'s. Somebody counted twice."); } };
            case "leave": return new Doing { Label = "Leave them be", Words = "", Icon = "hourglass", Good = false, Said = $"leave {name} be", Act = Done };
        }
        return null;
    }
    public static string? Fact(World w, string key) { var t = Asked(w); return key switch { "town_name" => t?.Name, "town_trade" => t?.Trade, "town_people" => t == null ? null : People(t).ToString("N0", System.Globalization.CultureInfo.InvariantCulture), "town_near" => t == null ? null : w.Galaxy?.System(t.SystemId)?.Name, "town_league" => w.League?.Name, "town_names" => w.League == null ? null : Deeds.List(In(w).Select(x => x.Name)), "town_years" => t == null ? null : Counted.Word(Math.Max(2, w.Turn - t.Since)), _ => null }; }
}
