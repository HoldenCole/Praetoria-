using Praetoria.Core.State;
using Praetoria.Core.Commands;

namespace Praetoria.Core.Systems;

/// <summary>
/// Answering a rival (docs/ALIVE_PLAN.md, item 1; the persona playtest, round 5: "the slights are a line in the brief, and then nothing").
/// A slight dealt to the head, or to one of the head's close family in the house, by one of another house waits a year on the answer, as a
/// question of the year: answered in kind, laid before the Senate, answered with a gift that shames, at their own door, or as a story told better than they told it, or let go. Each is read by the rest of
/// the Reach: the heads who think well of the slighter, and those who think ill of them, each think a little better or worse of the head for
/// it, and the one slighted, where it was not the head, thinks better of the head who stood up for them and worse of one who let it pass.
/// One slight is asked a year, the head's own first, and none more once it is answered; the rest go by unanswered, as they always did.
/// </summary>
public static class SlightSystem
{
    public const string InKind = "kind", Senate = "senate", Gift = "gift", Let = "let", Lapsed = "lapsed", Ask = "ask", Joke = "joke", Field = "field";
    /// <summary>The answers offered this time (the price trend, 2026-12-24: "the second Slight has the same four answers and the same picture"):
    /// call them out, in kind and let go always, and two of the other four, by how many slights the head has answered; the first time, the Senate and the gift.</summary>
    public static IReadOnlyList<string> Offered(World w) => (w.Counter(AnsweredKey) % 4) switch
    {
        1 => new[] { Field, InKind, Ask, Joke, Let },
        2 => new[] { Field, InKind, Senate, Ask, Let },
        3 => new[] { Field, InKind, Joke, Gift, Let },
        _ => new[] { Field, InKind, Senate, Gift, Let },
    };
    /// <summary>How many slights the head has answered.</summary>
    public const string AnsweredKey = "slights_answered";
    /// <summary>What going to their door and asking is worth with the slighter, and how ill they may think of the head and still open it.</summary>
    public const int AskRegard = 8, DoorShutAt = -50;
    /// <summary>What telling it oneself, better than they told it, wins in clout, and costs with the slighter.</summary>
    /// <summary>What a house loses when one of its own is called out over a slight, and does not come.</summary>
    public const int FieldRefused = 2;
    public const int JokeClout = 1, JokeRegard = -5;
    /// <summary>A slight dealt in a year the head has answered one already: it is dealt and felt, and not asked. The capital's talk has a
    /// season, so a slight comes to the head every other year at most (the New Man playthrough, 2026-12-16: a slight to answer eleven years
    /// running, from three houses). It is no answer: the next from the same one is asked as if it had not come.</summary>
    public const string Quiet = "quiet";
    /// <summary>What laying it before the Senate costs, in influence; answering in kind costs a slight's own (1).</summary>
    public const int SenateInfluence = 2;
    /// <summary>What the gift costs, in credits.</summary>
    public const int GiftCredits = 4;
    /// <summary>The slighter's house's legitimacy lost before the Senate, and the head's gained.</summary>
    public const int SenateTheirs = 2, SenateOurs = 1;
    /// <summary>What the slighter thinks the worse of the head when it is laid before the Senate.</summary>
    public const int SenateRegard = -12;
    /// <summary>What the slighter thinks the better of the head for the gift (it cannot be sent back), and the legitimacy their house loses
    /// by the comparison.</summary>
    public const int GiftRegard = 4, GiftTheirs = 1;
    /// <summary>How well or ill a head must think of the slighter to care how it is answered.</summary>
    public const int ReadAt = 25;
    /// <summary>What the one slighted thinks the better of the head who answered for them, or the worse of one who let it go.</summary>
    public const int StoodRegard = 6, LeftRegard = -4;
    /// <summary>How long an answered or lapsed slight is kept, in years.</summary>
    private const int KeptYears = 3;

    /// <summary>Whether a slight between the two waits on the head's answer: one of another house, not an outsider, against the head or one of
    /// the head's close family in the house, neither of them dead.</summary>
    public static bool Answerable(World w, Character by, Character to)
    {
        if (w.Protagonist is not { Alive: true } head || head.HouseId.Length == 0) return false;
        if (!by.Alive || !to.Alive || by.HouseId == head.HouseId || by.HouseId.Length == 0 || World.Outsider(by.HouseId)) return false;
        if (RegardDeeds.CloseKin(w, by, to)) return false;
        return to.Id == head.Id || (to.HouseId == head.HouseId && RegardDeeds.CloseKin(w, head, to));
    }

    /// <summary>Keep a slight that waits on the head's answer (NeedleRivalCommand): the latest from one person against another.</summary>
    public static void Dealt(World w, Character by, Character to, string record)
    {
        w.SlightsDealt.RemoveAll(s => s.Turn < w.Turn - KeptYears);
        foreach (var old in w.SlightsDealt.Where(s => s.Answer.Length == 0 && s.Turn < w.Turn - 1)) old.Answer = Lapsed;
        if (!Answerable(w, by, to)) return;
        // a second from the same one in a year stands in for the first
        if (w.SlightsDealt.FirstOrDefault(s => s.ById == by.Id && s.ToId == to.Id && s.Turn == w.Turn && s.Answer.Length == 0) is { } same) { same.Deed = record; return; }
        w.SlightsDealt.Add(new SlightDealt { ById = by.Id, ToId = to.Id, Turn = w.Turn, Deed = record, Answer = AnsweredThisYear(w) ? Quiet : "" });
    }

    /// <summary>The slights that wait on the head's answer this year (dealt this year or the last), the head's own first, then those of the heads
    /// of houses, then the latest.</summary>
    public static List<SlightDealt> Waiting(World w) => w.SlightsDealt
        .Where(s => s.Answer.Length == 0 && s.Turn >= w.Turn - 1 && w.Char(s.ById) is { } by && w.Char(s.ToId) is { } to && Answerable(w, by, to) && !Resting(w, s))
        .OrderBy(s => s.ToId == w.ProtagonistId ? 0 : 1).ThenBy(s => w.House(w.Char(s.ById)!.HouseId) is { } bh && Economy.HeadOf(w, bh)?.Id == s.ById ? 0 : 1)
        .ThenByDescending(s => s.Turn).ThenBy(s => s.ById, StringComparer.Ordinal).ThenBy(s => s.ToId, StringComparer.Ordinal).ToList();

    /// <summary>Whether a slight goes by unasked because the last from the same one to the same one, within <see cref="RestYears"/> years, was
    /// let go, answered with a gift, or left unanswered (the persona loop, round 5: the same rival's slight was a question nine years running;
    /// the Old Lion playthrough of 2026-12-17: Livia Harker's five slights in thirteen years, two of them after a handsome gift "as if nothing
    /// had happened"). One answered in kind or before the Senate asks again: a feud goes on as long as both keep it up.</summary>
    public static bool Resting(World w, SlightDealt s) => w.SlightsDealt.Any(o => o != s && o.ById == s.ById && o.ToId == s.ToId && o.Turn < s.Turn
        && o.Turn >= s.Turn - RestYears && (o.Answer is Let or Lapsed or Gift or Ask || (o.Answer.Length == 0 && o.Turn < w.Turn - 1)));
    /// <summary>How long a slight let go keeps the next from the same one from being asked.</summary>
    public const int RestYears = 3;

    /// <summary>The slight from one to another that waits on the answer, or null.</summary>
    public static SlightDealt? Waiting(World w, string byId, string toId) => Waiting(w).FirstOrDefault(s => s.ById == byId && s.ToId == toId);

    /// <summary>The deed as the head reads it: the head's own name as "you".</summary>
    public static string Yours(World w, string deed)
    {
        if (w.Protagonist is not { } p || p.Name.Length == 0) return deed;
        string s = deed.Replace(p.Name + "'s", "your", StringComparison.Ordinal).Replace(p.Name, "you", StringComparison.Ordinal);
        return s.Length > 0 && s.StartsWith("you", StringComparison.Ordinal) ? char.ToUpperInvariant(s[0]) + s[1..] : s;
    }

    /// <summary>The heads of the other houses who care how a slight of <paramref name="by"/> is answered: those who think well of them, and
    /// those who think ill, each by name.</summary>
    public static (List<Character> Friends, List<Character> Foes) Watchers(World w, Character by)
    {
        var friends = new List<Character>(); var foes = new List<Character>();
        string mine = w.Protagonist?.HouseId ?? "";
        foreach (var h in w.Houses.Values.OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (h.Id == mine || h.Id == by.HouseId || World.Outsider(h.Id) || Economy.HeadOf(w, h) is not { Alive: true } head || head.Id == by.Id) continue;
            int op = Opinion.Of(w, head.Id, by.Id);
            if (op >= ReadAt) friends.Add(head); else if (op <= -ReadAt) foes.Add(head);
        }
        return (friends, foes);
    }

    /// <summary>What the friends and the foes of the slighter think the better or worse of the head for each answer.</summary>
    public static (int Friends, int Foes) Read(string how) => how switch
    {
        InKind => (-3, 3),
        Senate => (-4, 4),
        Gift => (2, 2),
        Ask => (2, -1),
        Joke => (0, 3),
        Field => (-2, 3),
        Let => (0, -2),
        _ => (0, 0),
    };

    /// <summary>Why it cannot be answered so, or null.</summary>
    public static string? Refusal(World w, Character me, SlightDealt? s, string how, ActionPools pools)
    {
        if (s == null) return "no such slight waits on you";
        if (w.Char(s.ById) is not { } by) return "no such person";
        return how switch
        {
            InKind => ChargeSystem.Abroad(w, by) ? $"{by.Name} is abroad" : pools.Short(new Dictionary<string, int> { [Pool.Influence] = 1 }),
            Senate => pools.Short(new Dictionary<string, int> { [Pool.Influence] = SenateInfluence }),
            Gift => (w.House(me.HouseId)?.Treasury.Credits ?? 0) < GiftCredits ? $"{Money.Credits(GiftCredits)} in the treasury" : null,
            Ask => ChargeSystem.Abroad(w, by) ? $"{by.Name} is abroad" : Opinion.Of(w, by.Id, me.Id) <= DoorShutAt ? $"{by.Name} would not open the door to you" : pools.Short(new Dictionary<string, int> { [Pool.Influence] = 1 }),
            Joke => null,
            Field => ChargeSystem.Abroad(w, by) ? $"{by.Name} is abroad" : !DuelCalls.Fit(me) ? "you are in no state to take the field" : !DuelCalls.Fit(by) ? $"{by.Name} is in no state to take the field" : null,
            Let => null,
            _ => "no such answer",
        };
    }

    /// <summary>A slight laid before the Senate, in the chronicle: one of a few ways of saying it, by the slighter and the year, so a house that
    /// does it twice is not written up in the same words twice (the Old Lion playthrough of 2026-12-17, where a gift was).</summary>
    public static string SenateSays(Character me, Character by, Character? of, string theirs, int turn)
    {
        string slight = $"{by.Name}'s slight{(of != null ? " of " + of.Name : "")}";
        return (Presentation.FaceCast.Hash($"{by.Id}:{turn}:senate") % 3) switch
        {
            0 => $"{me.Name} laid {slight} before the Senate, and {theirs} lost face for it.",
            1 => $"{me.Name} had {slight} read into the record of the Senate, word for word, and {theirs} sat through the reading.",
            _ => $"{me.Name} put {slight} to the Senate, and {theirs} found that nobody on the benches would take its part.",
        };
    }
    /// <summary>A slight answered with a gift, in the chronicle, in one of a few ways (<see cref="SenateSays"/>).</summary>
    public static string GiftSays(Character me, Character by, int turn) => (Presentation.FaceCast.Hash($"{by.Id}:{turn}:gift") % 3) switch
    {
        0 => $"{me.Name} answered {by.Name}'s slight with a handsome gift, before witnesses, and the capital talked of nothing else for a week.",
        1 => $"{me.Name} sent {by.Name} a gift too fine to refuse, carried in before witnesses, and {Pronoun.He(by)} had to write a letter of thanks the whole capital read.",
        _ => $"{me.Name} answered {by.Name}'s slight with a gift, before witnesses, and let the capital decide which of the two houses it made look small.",
    };

    /// <summary>A slight answered at the slighter's own door, in the chronicle, in one of a few ways.</summary>
    public static string AskSays(Character me, Character by, int turn) => (Presentation.FaceCast.Hash($"{by.Id}:{turn}:ask") % 3) switch
    {
        0 => $"{me.Name} called on {by.Name} alone, over a slight, and asked what had been done to earn it. The answer took until dark, and most of it was about something else.",
        1 => $"{me.Name} went to {by.Name}'s door about a slight, without a clerk or a carriage. {Pronoun.HeCap(by)} had an answer ready for a letter, and none for that.",
        _ => $"{me.Name} asked {by.Name} to {Pronoun.His(by)} face what the slight had been for. Neither of them has said what {by.Name.Split(' ')[0]} replied, but there was no more of it that year.",
    };
    /// <summary>A slight the head told about themselves, in the chronicle, in one of a few ways.</summary>
    public static string JokeSays(Character me, Character by, int turn) => (Presentation.FaceCast.Hash($"{by.Id}:{turn}:joke") % 3) switch
    {
        0 => $"{me.Name} told {by.Name}'s slight at four dinners running, and did the voice. By the fourth it was the only version anyone knew.",
        1 => $"{me.Name} got to the capital's tables first with {by.Name}'s slight, and told it better. {by.Name.Split(' ')[0]} had to sit through it twice.",
        _ => $"{me.Name} made a story of {by.Name}'s slight, with a pause in the middle, and people asked for it by name.",
    };

    /// <summary>A slight let go, in the chronicle (the owner's playtest of 2026-12-17: letting it go wrote nothing, and the card said only
    /// that nothing that could be counted had changed): in one of a few ways, and whether the one slighted saw nobody speak for them.</summary>
    public static string LetSays(Character me, Character by, Character? of, int turn)
    {
        string slight = $"{by.Name}'s slight{(of != null ? " of " + of.Name : "")}", byFirst = by.Name.Split(' ')[0];
        string said = (Presentation.FaceCast.Hash($"{by.Id}:{turn}:let") % 3) switch
        {
            0 => $"{me.Name} let {slight} pass without a word. {byFirst} had the last word, and the capital noticed whose it was.",
            1 => $"{me.Name} said nothing of {slight}, in the Senate or out of it. Some called it dignity; {byFirst}'s friends called it something else.",
            _ => $"{me.Name} let {slight} go unanswered, and went about the house's business as if it had never been said.",
        };
        return of != null ? $"{said} {of.Name.Split(' ')[0]} noticed that nobody had spoken for {Pronoun.Him(of)}." : said;
    }

    /// <summary>Answer the slight: the deed, what the slighter and their house lose or gain, what the one slighted thinks of the head, and what
    /// the rest of the Reach reads in it.</summary>
    public static void Answer(CommandContext ctx, Character me, SlightDealt s, string how)
    {
        var w = ctx.World; var by = w.Char(s.ById)!; var to = w.Char(s.ToId)!;
        var mine = w.House(me.HouseId); var theirs = w.House(by.HouseId);
        bool family = to.Id != me.Id;
        switch (how)
        {
            case InKind:
                // a slight of the head's own, out of the same pool, kept and told as any slight is
                new NeedleRivalCommand(me.Id, by.Id) { InCompany = true }.Execute(ctx);
                break;
            case Senate:
                ctx.PoolsOf(me.Id).Spend(new Dictionary<string, int> { [Pool.Influence] = SenateInfluence });
                LegitimacyBook.Move(w, theirs, -SenateTheirs, LegitimacyBook.Scandal, $"{by.Name}'s slight of {to.Name}, laid before the Senate");
                LegitimacyBook.Move(w, mine, SenateOurs, LegitimacyBook.Senate, $"Laid {by.Name}'s slight before the Senate");
                RegardBook.Move(w, by.Id, me.Id, SenateRegard, RegardBook.Answered, me.Id, $"You laid {by.Name}'s slight of {(family ? to.Name : "you")} before the Senate, in year {w.Turn}.");
                w.Log(SenateSays(me, by, family ? to : null, theirs?.Name ?? "the house", w.Turn));
                break;
            case Gift:
                if (mine != null) { mine.Treasury.Credits -= GiftCredits; Presentation.TurnStages.Note(w, mine, $"A gift to {by.Name}, for a slight", -GiftCredits); }
                LegitimacyBook.Move(w, theirs, -GiftTheirs, LegitimacyBook.Scandal, $"Answered with a gift by {mine?.Name ?? "another house"}");
                RegardBook.Move(w, by.Id, me.Id, GiftRegard, RegardBook.Answered, me.Id, $"You answered {by.Name}'s slight with a handsome gift, in year {w.Turn}, before witnesses.");
                w.Log(GiftSays(me, by, w.Turn));
                break;
            case Ask:
                ctx.PoolsOf(me.Id).Spend(new Dictionary<string, int> { [Pool.Influence] = 1 });
                RegardBook.Move(w, by.Id, me.Id, AskRegard, RegardBook.Answered, me.Id, $"You went to {Pronoun.His(by)} door over a slight, in year {w.Turn}, and asked what you had done.");
                w.Log(AskSays(me, by, w.Turn));
                break;
            case Joke:
                if (mine != null) mine.Treasury.Influence += JokeClout;
                RegardBook.Move(w, by.Id, me.Id, JokeRegard, RegardBook.Answered, me.Id, $"You told {by.Name}'s slight against {(family ? to.Name : "yourself")} at every table in the capital, in year {w.Turn}, and told it better.");
                w.Log(JokeSays(me, by, w.Turn));
                break;
            case Field:
                if (FeudSystem.TakesTheField(by)) { w.WorldFlags.Add(DuelCalls.Agreed + "slight:" + by.Id); w.Log($"{me.Name} called {by.Name} out over a slight, and {Pronoun.He(by)} came."); }
                else
                {
                    LegitimacyBook.Move(w, theirs, -FieldRefused, LegitimacyBook.Family, $"{by.Name} was called out over a slight, and did not come"); LegitimacyBook.Move(w, mine, 1, LegitimacyBook.Family, $"Called {by.Name} out, who did not come"); RegardBook.Move(w, by.Id, me.Id, -6, RegardBook.Answered, me.Id, $"You called {Pronoun.Him(by)} out over a slight, in year {w.Turn}, and {Pronoun.He(by)} did not come.");
                    w.Log($"{me.Name} called {by.Name} out over a slight, and stood in the yard with {Pronoun.His(me)} seconds for an hour. {by.Name.Split(' ')[0]} sent a note about a cold.");
                }
                break;
            case Let:
                w.Log(LetSays(me, by, family ? to : null, w.Turn));
                break;
        }
        // the one slighted, where it was not the head, sees whether the head stood up for them
        if (family)
        {
            int d = how == Let ? LeftRegard : StoodRegard;
            RegardBook.Move(w, to.Id, me.Id, d, RegardBook.Family, me.Id, how == Let ? $"You let {by.Name}'s slight of {Pronoun.Him(to)} pass, in year {w.Turn}." : $"You answered {by.Name} for {Pronoun.Him(to)}, in year {w.Turn}.");
        }
        // the rest of the Reach reads it
        var (friends, foes) = Watchers(w, by); var (fr, fo) = Read(how);
        string said = how switch
        {
            InKind => $"How you answered {by.Name}'s slight of {(family ? to.Name : "you")} in kind, in year {w.Turn}.",
            Senate => $"How you laid {by.Name}'s slight before the Senate, in year {w.Turn}.",
            Gift => $"How you answered {by.Name}'s slight with a gift, in year {w.Turn}.",
            Ask => $"How you went to {by.Name}'s door over a slight, in year {w.Turn}.",
            Field => $"How you called {by.Name} out over a slight, in year {w.Turn}.",
            Joke => $"How you told {by.Name}'s slight yourself, in year {w.Turn}.",
            _ => $"How you let {by.Name}'s slight of {(family ? to.Name : "you")} go, in year {w.Turn}.",
        };
        if (fr != 0) foreach (var f in friends) RegardBook.Move(w, f.Id, me.Id, fr, RegardBook.Answered, by.Id, said);
        if (fo != 0) foreach (var f in foes) RegardBook.Move(w, f.Id, me.Id, fo, RegardBook.Answered, by.Id, said);
        s.Answer = how; s.AnsweredIn = w.Turn; w.WorldCounters[AnsweredKey] = w.Counter(AnsweredKey) + 1;
    }

    /// <summary>Whether the head has answered a slight this year: then no other is asked until the next.</summary>
    public static bool AnsweredThisYear(World w) => w.SlightsDealt.Any(s => s.AnsweredIn == w.Turn && s.Answer.Length > 0 && s.Answer != Lapsed);

    /// <summary>What the rest of the Reach makes of an answer, in a sentence for the question ("Two heads who think well of Lucan Corwin will
    /// think 3 the worse of you; one who thinks ill of him, 3 the better.").</summary>
    public static string ReadSays(World w, Character by, string how)
    {
        var (friends, foes) = Watchers(w, by); var (fr, fo) = Read(how);
        string Part(int n, string think, int d) => n == 0 || d == 0 ? "" :
            $"{Counted.Word(n)} {(n == 1 ? "head who thinks" : "heads who think")} {think} of {by.Name} will think {Math.Abs(d)} the {(d > 0 ? "better" : "worse")} of you";
        var parts = new[] { Part(friends.Count, "well", fr), Part(foes.Count, "ill", fo) }.Where(p => p.Length > 0).ToList();
        if (parts.Count == 0) return "";
        string s = string.Join("; ", parts) + ".";
        return char.ToUpperInvariant(s[0]) + s[1..];
    }
}
