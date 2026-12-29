using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The posting nobody wants (docs/PICKET.md): a station at the edge of the dark, older than anybody's grandmother, with a lamp, a gun nobody has fired and a keeper who was sent there for saying the wrong thing.
/// Its crew and its stores run down a little every year, because nobody sends anything. Anyone may: men, stores, or one of their own to keep it. Once in a long while the year comes that it is for, and what was
/// sent, and who was there, is all that stands between the dark and the nearest worlds. Only where the map has a dark to stand at the edge of. RNG-free.
/// </summary>
public static class PicketSystem
{
    public static readonly string[] Acts = { "stores", "men", "send", "home", "relight", "leave" };
    public static readonly string[] Facts = { "picket_name", "picket_state", "picket_for", "picket_years", "picket_near" };
    public const string KeeperChar = "stir_picket", AskedFlag = "stirs_picket_asks", WarnFlag = "stirs_picket_warns", HeldFlag = "stirs_picket_held", LostFlag = "stirs_picket_lost", HomeFlag = "stirs_picket_home";
    /// <summary>The year it opens; how long until the year it is for, at the soonest, and how much later it may be; what runs down in a year; how long one of the house serves there.</summary>
    public const int First = 4, Soonest = 8, Spread = 7, CrewFalls = 5, StoresFall = 7, Term = 5;
    public const int StoresCost = 8, StoresGive = 35, MenCost = 2, MenGive = 25, RelightCost = 20, RelightMen = 4;
    private static readonly string[] Names = { "The Sill", "Last Lamp But One", "The Doorstep", "Cold Shoulder", "The Far Hook" };
    private static readonly string[] Sins = { "said the wrong thing at the right dinner", "found the money, and then asked whose it was", "won a fight that somebody important had ordered lost", "wrote a very funny letter about an admiral", "married somebody twice, and one of them had an uncle", "refused to fire, and was right" };

    public static Character? Keeper(World w) => w.Picket is { } p && w.Char(p.KeeperId) is { Alive: true } c ? c : null;
    public static bool Ours(World w) => Keeper(w) is { } c && c.HouseId == w.Protagonist?.HouseId;
    public static bool Serves(World w, Character c) => w.Picket is { State: "standing" } p && p.KeeperId == c.Id;
    public static int Skill(Character? c) => c == null ? 0 : Math.Min(30, 3 * (c.Skill("discipline") + c.Skill("leadership") + c.Skill("tactics")));
    /// <summary>What it would hold with tonight: half of the crew, half of the stores, and the keeper.</summary>
    public static int Strength(World w) => w.Picket is not { State: "standing" } p ? 0 : p.Crew / 2 + p.Stores / 2 + Skill(Keeper(w));
    /// <summary>What it needs, on the night: more, the oftener it has been held.</summary>
    public static int Need(Picket p) => Math.Min(100, 60 + 8 * p.Held);
    public static string At(World w) => w.Picket is { } p ? w.Galaxy?.System(p.SystemId)?.Name ?? "" : "";
    private static int Near(World w, Picket p, Holding h) { int n = w.Galaxy!.Hops(p.SystemId, h.SystemId); return n < 0 ? 999 : n; }

    public static void Tick(World w)
    {
        if (w.Unlit == null || w.Galaxy is not { } g || Deeds.Mine(w) is not { } mine) return;
        if (w.Picket == null) { if (w.Turn < First) return; Open(w); if (w.Picket == null) return; }
        var p = w.Picket; if (p.State == "dark") return; var k = Keeper(w);
        if (k != null && k.HouseId.Length > 0 && (k.HouseId != mine.Id || k.Id == w.ProtagonistId || ChargeSystem.Abroad(w, k))) { Home(w, p, k, $"{k.Name} left {Counted.Mid(p.Name)} to whoever was sent next, having other business now."); k = Keeper(w); }
        if (k == null || k.HouseId.Length > 0 && w.House(k.HouseId) == null) { if (p.KeeperId.Length > 0) p.Log.Add($"Year {w.Turn}: the keeper died, and the clerk wrote it down."); k = Post(w, p); }
        p.Crew = Math.Max(5, p.Crew - CrewFalls); p.Stores = Math.Max(0, p.Stores - StoresFall);
        if (Ours(w))
        {
            if ((w.Turn - p.KeeperSince) % 2 == 0) k.Skills["discipline"] = Math.Min(10, k.Skill("discipline") + 1);
            if (w.Turn - p.KeeperSince >= Term) { Home(w, p, k, $"{k.Name} had served {Counted.Of(Term, "year")} at {p.Name}, and was sent home, thinner, with a habit of listening before speaking."); Named(w, k); Deeds.Mark(w, HomeFlag); return; }
        }
        // somebody who leads the Reach remembers it, now and then
        else if (p.Stores < 25 && Deeds.Roll(w, "picket_sent") % 4 == 0) { p.Stores += 20; p.Log.Add($"Year {w.Turn}: a ship came, with half of what was asked for."); }
        if (w.Turn >= p.Due) { Night(w, p, k, mine); return; }
        if (w.Turn == p.Due - 1 && !p.Warned) { p.Warned = true; p.Log.Add($"Year {w.Turn}: the lamp flickers, and there is singing in the hull. Wrote to everybody."); Deeds.LowerAll(w, "stirs_picket"); Named(w, k); Deeds.Mark(w, WarnFlag); w.Tell("warn", $"The keeper of {p.Name} writes that something is coming in from the dark", "galaxy:" + p.SystemId); return; }
        if (w.Turn - p.Acted >= 6 && p.Due - w.Turn > 1 && !Ours(w) && Strength(w) < 60 && w.Turn - w.Counter("picket_asked") >= 6) { w.WorldCounters["picket_asked"] = w.Turn; Named(w, k); Deeds.Mark(w, AskedFlag); }
    }
    private static void Open(World w)
    {
        var g = w.Galaxy!; var u = w.Unlit!; string cap = g.Capital;
        // a star on the charts with the dark on the other side of it, that nobody holds and nobody has built a town at: the nearest such to the capital
        var at = g.Systems.Keys.Where(s => !u.Dark.Contains(s) && w.PlanetOf(s) == null && NationSystem.Wild(w, s) && TownSystem.At(w, s) == null && g.Neighbors(s).Any(u.Dark.Contains)).Select(s => (s, n: cap.Length > 0 ? g.Hops(s, cap) : 0)).Where(x => x.n >= 0).OrderBy(x => x.n).ThenBy(x => x.s, StringComparer.Ordinal).Select(x => x.s).FirstOrDefault(); if (at == null) return;
        var p = w.Picket = new Picket { SystemId = at, Name = Names[Deeds.Hash(Deeds.Salt(w) + "picket") % (uint)Names.Length], Crew = 45, Stores = 40, Due = w.Turn + Soonest + (int)(Deeds.Hash(Deeds.Salt(w) + "picket_due") % Spread) }; Post(w, p);
        w.Log($"A clerk in the capital found that the station at {g.System(at)!.Name} was still on the books. It was called {p.Name}. Nobody could say who had built it, or when it had last been paid.");
    }
    /// <summary>Whom the reports of the station are about: one person at a time, whoever keeps it or, for the year, whoever has come home from it.</summary>
    private static void Named(World w, Character c) { foreach (var x in w.Characters.Values) x.Flags.Remove(KeeperChar); c.Flags.Add(KeeperChar); }
    /// <summary>The keeper is wanted at home, to be the head of it.</summary>
    public static void Recall(World w, Character c) { if (w.Picket is { } p && Serves(w, c)) Home(w, p, c, $"{c.Name} was fetched home from {Counted.Mid(p.Name)}, having a house to lead."); }
    private static Character Post(World w, Picket p)
    {
        foreach (var x in w.Characters.Values) x.Flags.Remove(KeeperChar); int n = w.Counter("picket_keepers") + 1; w.WorldCounters["picket_keepers"] = n; uint r = Deeds.Hash(Deeds.Salt(w) + "keeper" + n);
        var c = Deeds.Make(w, "keeper_" + n, KeeperChar, 38, "military", 3, new() { ["discipline"] = 2 + (int)(r % 2), ["leadership"] = 2, ["tactics"] = 1 + (int)(r / 3 % 3) }, r % 2 == 0 ? new[] { "Honest", "Patient" } : new[] { "Proud", "Honorable" });
        p.KeeperId = c.Id; p.KeeperSince = w.Turn; p.For = Sins[r / 5 % (uint)Sins.Length]; p.Log.Add($"Year {w.Turn}: {c.Name} came to keep it, having {p.For}."); return c;
    }
    private static void Home(World w, Picket p, Character c, string line) { c.Flags.Remove(KeeperChar); p.Log.Add($"Year {w.Turn}: {c.Name} went home."); w.Log(line); p.KeeperId = ""; Post(w, p); }

    /// <summary>The year it is for.</summary>
    private static void Night(World w, Picket p, Character k, House mine)
    {
        Named(w, k); int has = Strength(w), need = Need(p); string at = At(w); Deeds.LowerAll(w, "stirs_picket"); p.Warned = false; bool ours = Ours(w); var g = w.Galaxy!;
        if (has >= need)
        {
            p.Held++; p.Crew = Math.Max(10, p.Crew - 30); p.Stores = Math.Max(0, p.Stores - 30); p.Due = w.Turn + Soonest + 4 + (int)(Deeds.Hash(Deeds.Salt(w) + "due" + p.Held) % Spread); p.Log.Add($"Year {w.Turn}: it came. The lamp stayed lit.");
            LifeSystem.Note(w, k, "picket", $"Held {p.Name} on the night it was for."); RegardBook.Move(w, k.Id, w.ProtagonistId, p.Acted > 0 ? 20 : 0, RegardBook.Office, "Sent what was asked for"); if (ours) LegitimacyBook.Move(w, mine, 6, LegitimacyBook.War, $"{k.Name} held {p.Name}"); else if (p.Acted > 0) LegitimacyBook.Move(w, mine, 2, LegitimacyBook.War, $"What you sent to {p.Name} was there on the night");
            w.Log($"Something came in from the dark at {at}, and went on coming for nine days. {k.Name} kept the lamp of {p.Name} lit with everything that would burn, and it turned away."); w.Tell("good", $"{p.Name} held, and the dark has gone by", "galaxy:" + p.SystemId); Deeds.Mark(w, HeldFlag); MapMarks.Add(w, MapMarks.Colony, p.SystemId, MapMarks.Sometime(w, p.SystemId), "", "", $"{p.Name} holds"); return;
        }
        p.State = "dark"; p.Log.Add($"Year {w.Turn}: nothing is written here."); p.Crew = 0; p.Stores = 0;
        var hit = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && w.OfTheReach(h.OwnerId)).OrderBy(h => Near(w, p, h)).ThenBy(h => h.Id, StringComparer.Ordinal).Take(3).ToList(); foreach (var h in hit) { h.Prosperity = Math.Max(0, h.Prosperity - 15); h.Unrest = Math.Min(100, h.Unrest + 12); }
        foreach (var t in w.Towns.Where(t => g.Hops(p.SystemId, t.SystemId) is >= 0 and <= 5).Take(2)) t.People = Math.Max(2, t.People / 2);
        w.Log($"The lamp of {p.Name} went out in the winter. {k.Name} was the last to write. {(hit.Count > 0 ? $"By the spring there was singing in the hulls at {Deeds.List(hit.Select(h => h.Name))}, and nobody there would put to space." : "")}".TrimEnd()); w.Tell("bad", $"{p.Name} has gone dark. {(hit.Count > 0 ? $"The fear of it has reached {Deeds.List(hit.Select(h => h.Name))}" : "Nobody has come home from it")}", "galaxy:" + p.SystemId);
        if (hit.Any(h => h.OwnerId == mine.Id)) LegitimacyBook.Move(w, mine, -2, LegitimacyBook.War, $"{p.Name} went dark, and your worlds felt it"); k.Flags.Add(KeeperChar); DynastySystem.Die(w, k.Id, $"at {p.Name}, keeping the lamp"); Deeds.Mark(w, LostFlag);
    }

    /// <summary>Who of the house could be sent: grown, not its head, with nothing else that holds them here.</summary>
    public static List<Character> CouldGo(World w) => Deeds.Mine(w) is not { } h ? new() : w.LivingCharacters().Where(c => c.HouseId == h.Id && c.Id != w.ProtagonistId && c.Age is >= DynastySystem.AgeOfMajority and <= 60 && Deeds.Free(w, c)).OrderByDescending(Skill).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Picket is not { } p || w.Protagonist is not { } me || Deeds.Mine(w) is not { } house) return null; var k = Keeper(w); bool stands = p.State == "standing"; void Done() { p.Acted = w.Turn; Deeds.LowerAll(w, AskedFlag); Deeds.LowerAll(w, WarnFlag); }
        switch (act)
        {
            case "stores": return !stands ? null : new Doing { Label = "Send stores", Icon = "trade", Credits = StoresCost, No = p.Stores >= 90 ? "the stores are full, for the first time in a century" : null, Words = $"its stores rise by {StoresGive}", Chip = $"+{StoresGive} stores", Said = $"send stores to {p.Name}",
                Act = () => { p.Stores = Math.Min(100, p.Stores + StoresGive); p.Log.Add($"Year {w.Turn}: a full ship, from {house.Name}. Counted it twice."); Done(); w.Log($"{house.Name} sent a full ship to {p.Name}, and the keeper wrote back to ask if there had been a mistake."); } };
            case "men": return !stands ? null : new Doing { Label = "Send a crew", Icon = "population", Manpower = MenCost, No = p.Crew >= 90 ? "every bunk is taken" : null, Words = $"its crew rises by {MenGive}", Chip = $"+{MenGive} crew", Said = $"send a crew to {p.Name}",
                Act = () => { p.Crew = Math.Min(100, p.Crew + MenGive); p.Log.Add($"Year {w.Turn}: two hundred new faces, from {house.Name}. Showed them the lamp."); Done(); w.Log($"{house.Name} sent two hundred of its people to {p.Name}. Some of them had volunteered."); } };
            case "send":
                var go = CouldGo(w); var who = target.Length > 0 ? go.FirstOrDefault(c => c.Id == target) : go.FirstOrDefault(); if (!stands || who == null && target.Length > 0) return null;
                return new Doing { Label = who == null ? "Send one of yours" : $"Send {Deeds.First(who)}", Icon = "spyglass", No = who == null ? "nobody of your house is free to go" : Ours(w) ? $"{k!.Name} is there already" : null, Words = who == null ? "" : $"{who.Name} keeps it for {Counted.Of(Term, "year")}, learns discipline there, and is on the station if the night comes", Chip = who == null ? "" : $"{Deeds.First(who)} keeps it", Said = who == null ? "send one of yours" : $"send {Deeds.First(who)} to {p.Name}",
                    Act = () => { if (who == null) return; k?.Flags.Remove(KeeperChar); p.KeeperId = who.Id; p.KeeperSince = w.Turn; p.For = "been asked to by you"; who.Flags.Add(KeeperChar); p.Log.Add($"Year {w.Turn}: {who.Name} of {house.Name} came to keep it, and had not been sent for anything."); RegardBook.Move(w, who.Id, me.Id, who.NatureTraits.Any(t => t is "Brave" or "Diligent" or "Honorable") ? 5 : -10, RegardBook.Office, "Sent me to the edge of the dark"); Done(); LifeSystem.Note(w, who, "picket", $"Went to keep {p.Name}."); w.Log($"{who.Name} of {house.Name} went to keep {p.Name}, which nobody could remember anyone doing on purpose."); } };
            case "home": return !stands || !Ours(w) ? null : new Doing { Label = $"Bring {Deeds.First(k)} home", Icon = "castle", Words = "somebody in disgrace is sent instead", Chip = $"{Deeds.First(k)} comes home", Said = $"bring {Deeds.First(k)} home", Act = () => { RegardBook.Move(w, k!.Id, me.Id, p.Warned ? -10 : 5, RegardBook.Office, "Called me home"); Home(w, p, k, $"{k.Name} was called home from {p.Name}{(p.Warned ? ", with the lamp flickering, and did not speak for a week" : "")}."); } };
            case "relight": return stands ? null : new Doing { Label = "Light it again", Icon = "candle-light", Credits = RelightCost, Manpower = RelightMen, Words = "the station stands again, with a new keeper, and your house is thought the better of", Chip = "The lamp is lit", Said = $"light {p.Name} again",
                Act = () => { p.State = "standing"; p.Crew = 60; p.Stores = 60; p.Due = w.Turn + Soonest + 4; Post(w, p); p.Log.Add($"Year {w.Turn}: lit again, by {house.Name}."); LegitimacyBook.Move(w, house, 4, LegitimacyBook.Works, $"Lit {p.Name} again"); foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && w.OfTheReach(h.OwnerId)).OrderBy(h => Near(w, p, h)).ThenBy(h => h.Id, StringComparer.Ordinal).Take(3)) h.Unrest = Math.Max(0, h.Unrest - 10); Done(); Deeds.LowerAll(w, LostFlag); w.Log($"{house.Name} lit the lamp of {p.Name} again."); } };
            case "leave": return !stands ? null : new Doing { Label = "Leave it as it is", Icon = "hourglass", Good = false, Words = p.Warned ? $"it meets what is coming with a strength of {Strength(w)}, and needs {Need(p)}" : "it runs down a little more", Chip = p.Warned ? $"{Strength(w)} of {Need(p)}" : "Nobody goes", Said = "leave it as it is", Act = () => { Deeds.LowerAll(w, AskedFlag); Deeds.LowerAll(w, WarnFlag); } };
        }
        return null;
    }
    public static string? Fact(World w, string key)
    {
        if (w.Picket is not { } p) return "";
        return key switch
        {
            "picket_name" => p.Name, "picket_state" => ((p.Crew + p.Stores) / 2) switch { < 25 => "a third of the bunks slept in, and the last of the tea", < 50 => "half a crew, and stores for half a year", < 75 => "a fair crew, and shelves with something on them", _ => "a full crew, and full shelves" },
            "picket_for" => p.For, "picket_years" => Counted.Of(Math.Max(1, w.Turn - p.KeeperSince), "year"), "picket_near" => At(w), _ => ""
        };
    }
}
