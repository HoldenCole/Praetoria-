using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What the plate shows of the small thing asked for: who asks, in what words, what it comes to, where it stands, where it is done,
/// and what was said of the last one in the year after it was done ("" else).</summary>
public sealed record AskShown(Character? By, string Says, string Do, string Stands, string Target, bool Done, Character? ThanksBy, string Thanks);

/// <summary>
/// One small thing a year (docs/GOALS.md, "One small thing a year"; the price trend, 2026-12-23: "one small win within reach every year").
/// As a year opens, somebody at the head's table asks for one thing that can be done in it: an hour of the head's company, peace with
/// someone, a friend made, money put by, an empty post filled, a building begun. It is never a duty: a year in which it is not done passes
/// without a word. Done, they say so, think better of the head (<see cref="Regard"/>), and the house stands a little higher
/// (<see cref="Legitimacy"/>). RNG-free: which, by whom and in what words go by a hash of the year, and nothing comes twice running.
/// </summary>
public static class SmallAsks
{
    public const string Company = "company", Amends = "amends", Friend = "friend", Save = "save", Post = "post", Build = "build";
    public static readonly string[] Kinds = { Company, Post, Friend, Save, Amends, Build };
    /// <summary>What doing it is worth: the asker's regard, and the house's legitimacy.</summary>
    public const int Regard = 6, Legitimacy = 1;
    /// <summary>How far a regard has to rise, the regard under which peace is asked for, and the band a friend is sought in.</summary>
    public const int Rise = 6, Sore = 5, FriendFrom = -15, FriendTo = 45;
    /// <summary>How many of the last things asked are kept out.</summary>
    public const int Kept = 3;

    /// <summary>At the year's end: the last one weighed, and the next asked.</summary>
    public static void Tick(TurnController tc, ContentDatabase content)
    {
        var w = tc.World; if (w.InAcademy || w.IsDynastyDead || w.Protagonist is not { Alive: true } head || w.House(head.HouseId) is not { } house || content.Asks.All.Count == 0) return;
        var was = w.Ask; var next = new SmallAsk { Turn = w.Turn + 1, Before = was?.Before ?? new(), DoneTurn = was?.DoneTurn ?? -1, DoneById = was?.DoneById ?? "", DoneSays = was?.DoneSays ?? "", Done = was?.Done ?? 0 };
        if (was != null && was.Kind.Length > 0 && IsDone(w, content, was) && w.Char(was.ById) is { Alive: true } by && content.Asks.Of(was.Kind) is { } words)
        {
            next.Done++; next.DoneTurn = w.Turn; next.DoneById = by.Id; next.DoneSays = Put(w, content, was, words.Thanks[(was.Turn + was.Line) % words.Thanks.Count]);
            RegardBook.Move(w, by.Id, head.Id, Regard, RegardBook.Favour, "a small thing you did when they asked"); LegitimacyBook.Move(w, house, Legitimacy, LegitimacyBook.Family, "A small thing done at home");
            w.Log($"{by.Name} asked one small thing of {head.Name} this year, and it was done.");
        }
        Choose(tc, content, head, house, next); w.Ask = next;
    }

    /// <summary>What is asked: the first kind that fits, from a place in the list that goes by the year, that was not asked of late.</summary>
    private static void Choose(TurnController tc, ContentDatabase content, Character head, House house, SmallAsk ask)
    {
        var w = tc.World; var table = TableSystem.Household(w, head).Where(c => Opinion.Of(w, c.Id, head.Id) > -40).ToList(); if (table.Count == 0) return;
        ulong h = Hash($"{head.Id}|{ask.Turn}"); int from = (int)(h % (ulong)Kinds.Length);
        // none of the last few; or, in a house where little else fits, only not the last
        for (int i = 0; i < Kinds.Length * 2; i++)
        {
            string kind = Kinds[(from + i) % Kinds.Length]; if (ask.Before.Skip(i < Kinds.Length ? 0 : ask.Before.Count - 1).Any(b => b.StartsWith(kind + ":", StringComparison.Ordinal)) || content.Asks.Of(kind) is not { } words) continue;
            var by = table[(int)(h / 7 % (ulong)table.Count)]; ask.AboutId = ""; ask.Key = ""; ask.Base = ask.Want = 0;
            switch (kind)
            {
                case Company: ask.Base = Opinion.Of(w, by.Id, head.Id); if (ask.Base > 85) continue; ask.Want = ask.Base + Rise; break;
                case Amends:
                    if (table.Where(c => c.Id != by.Id && Opinion.Of(w, c.Id, head.Id) < Sore).OrderBy(c => Opinion.Of(w, c.Id, head.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() is not { } sore) continue;
                    ask.AboutId = sore.Id; ask.Base = Opinion.Of(w, sore.Id, head.Id); ask.Want = ask.Base + Rise; break;
                case Friend:
                    var known = w.Houses.Values.Where(x => x.Id != house.Id && !w.AtWar(x.Id, house.Id)).Select(x => w.Char(x.HeadId)).OfType<Character>().Where(c => c.Alive && Opinion.Of(w, c.Id, head.Id) is >= FriendFrom and <= FriendTo)
                        .OrderByDescending(c => Opinion.Of(w, c.Id, head.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).Take(6).ToList(); if (known.Count == 0) continue;
                    var friend = known[(int)(h / 31 % (ulong)known.Count)]; ask.AboutId = friend.Id; ask.Base = Opinion.Of(w, friend.Id, head.Id); ask.Want = ask.Base + Rise; break;
                case Save:
                    // a little more than the year would bring by itself, and only of a house that is not rich and not sinking
                    int have = house.Treasury.Credits, net = YearAhead.For(tc, content)?.Net.Get(Resource.Credits) ?? 0; if (have > 80 || have < 0 || net < 2) continue;
                    ask.Base = have; ask.Want = have + net + Math.Max(1, net / 5); break;
                case Post:
                    if (EmptyPosts.Of(w, content).FirstOrDefault(p => p.Best != null) is not { } post) continue; ask.Key = post.Key; break;
                case Build: if (house.Treasury.Credits < 12 || w.HoldingsOf(house.Id).Count() == 0) continue; ask.Base = Built(w, house.Id); ask.Want = ask.Base + 1; break;
            }
            ask.Kind = kind; ask.ById = by.Id; ask.Line = (int)((Hash(head.Id + "|" + kind) % 9973 + (ulong)w.Counter("ask_said:" + kind)) % (ulong)words.Says.Count); w.WorldCounters["ask_said:" + kind] = w.Counter("ask_said:" + kind) + 1;   // each kind goes through all its words before any comes back (the playtest of 2026-12-26: the umbrella, twice in three years)
            ask.Before.Add(kind + ":" + ask.Line); if (ask.Before.Count > Kept) ask.Before.RemoveRange(0, ask.Before.Count - Kept); return;
        }
    }

    /// <summary>The buildings of a house, standing and under way: one that is finished counts as it did before.</summary>
    private static int Built(World w, string houseId) => w.HoldingsOf(houseId).Sum(x => x.Buildings.Count) + w.ProjectsOf(houseId).Count(p => p.Kind == Project.Building);

    public static bool IsDone(World w, ContentDatabase content, SmallAsk a) => w.Protagonist is { } head && a.Kind switch
    {
        Company => Opinion.Of(w, a.ById, head.Id) >= a.Want,
        Amends or Friend => w.Char(a.AboutId) is { Alive: true } && Opinion.Of(w, a.AboutId, head.Id) >= a.Want,
        Save => (w.House(head.HouseId)?.Treasury.Credits ?? 0) >= a.Want,
        Build => Built(w, head.HouseId) >= a.Want,
        Post => EmptyPosts.Find(w, content, a.Key) is { Filled: true },
        _ => false
    };

    /// <summary>The thing asked this year as the plate shows it; null when nothing is asked and nothing was just done.</summary>
    public static AskShown? For(World w, ContentDatabase content)
    {
        if (w.Ask is not { } a || w.Protagonist is not { Alive: true } head) return null;
        var by = w.Char(a.ById) is { Alive: true } b ? b : null; bool fresh = a.DoneSays.Length > 0 && a.DoneTurn >= w.Turn - 1; var thanked = fresh ? w.Char(a.DoneById) : null;
        if (by == null || content.Asks.Of(a.Kind) is not { } words) return fresh ? new AskShown(null, "", "", "", "", false, thanked, a.DoneSays) : null;
        bool done = IsDone(w, content, a); int Now(string id) => Opinion.Of(w, id, head.Id);
        string stands = done ? "Done. It counts as the year ends." : a.Kind switch
        {
            Company => $"What {First(by)} thinks of you stands at {Now(a.ById)}: {a.Want} or more by the year's end.",
            Amends or Friend => w.Char(a.AboutId) is { Alive: true } x ? $"What {First(x)} thinks of you stands at {Now(x.Id)}: {a.Want} or more by the year's end." : "They are gone.",
            Save => $"The treasury holds {(w.House(head.HouseId) is { } hold ? Money.HeldCredits(hold.Treasury) : "nothing")}.",
            _ => "Not yet done."
        };
        string go = a.Kind switch { Company => "person:" + a.ById, Amends or Friend => "person:" + a.AboutId, Save => "house:ledger", Post => EmptyPosts.Go + a.Key, _ => "planets" };
        return new AskShown(by, Put(w, content, a, words.Says[a.Line % words.Says.Count]), Put(w, content, a, words.Do), stands, go, done, thanked, fresh ? a.DoneSays : "");
    }

    private static string Put(World w, ContentDatabase content, SmallAsk a, string s)
    {
        string post = a.Key.Length > 0 && EmptyPosts.Find(w, content, a.Key) is { What.Length: > 0 } p ? char.ToLowerInvariant(p.What[0]) + p.What[1..].Replace(Places.Joint, " at ") : "the empty post";
        return s.Replace("{who}", w.Char(a.ById) is { } by ? First(by) : "them").Replace("{about}", w.Char(a.AboutId) is { } x ? First(x) : "them").Replace("{sum}", Money.Credits(a.Want))
            .Replace("{post}", post).Replace("{Post}", char.ToUpperInvariant(post[0]) + post[1..]);
    }
    private static string First(Character c) => TextRenderer.First(c.Name);
    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h; }
}
