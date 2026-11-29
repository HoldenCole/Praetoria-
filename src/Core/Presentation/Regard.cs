using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What a house's head and its people think of you (docs/STEAM_REVIEW.md, item 8).</summary>
/// <param name="Head">What the head thinks of the head of your house, from −100 to +100: the figure the house acts on.</param>
/// <param name="People">What the rest of the house think of you, on average; nought when no one else of it lives.</param>
/// <param name="Others">How many others of the house live, beside the head.</param>
public sealed record HouseRegard(string HouseId, string HouseName, string? HeadId, string? HeadName, int Head, int People, int Others)
{
    public bool HasHead => HeadId != null;
}

/// <summary>
/// What someone thinks of you, in words that follow the figure, on one scale for every screen (docs/STEAM_REVIEW.md, item 8, "Numbers
/// disagree"). Before this the Houses window said a house "thinks nothing of you" for anything from −20 to +20, so it stood beside
/// "+11 toward you", while its head, whose figure decides what the house does, stood at −78. Now a word never stands beside a figure it
/// contradicts: a warm word only above nought, a cold one only below it, and "indifferent" only at nought itself.
/// <para>A house has two figures, and they are said apart and labelled: what its head thinks of you, which is what the house acts on
/// (how it leans on a motion of yours, whether it makes war on you, the price it trades at, the rate it lends at), and what the rest of
/// the house think of you on average, which moves nothing by itself. The head's is said first.</para>
/// </summary>
public static class Regard
{
    /// <summary>Where the words change: devoted, a friend, well disposed, then the lean either way, and their mirror below nought.</summary>
    public const int Devoted = 60, Friend = 30, Disposed = 10;

    /// <summary>A figure in a word: devoted (60 and above), a friend (30), well disposed (10), leaning your way (1 to 9), indifferent (0),
    /// leaning against you (−1 to −9), cool (−10), hostile (−30), an enemy (−60 and below).</summary>
    public static string Word(int d) => d >= Devoted ? "devoted" : d >= Friend ? "a friend" : d >= Disposed ? "well disposed" : d > 0 ? "leaning your way"
        : d == 0 ? "indifferent" : d > -Disposed ? "leaning against you" : d > -Friend ? "cool" : d > -Devoted ? "hostile" : "an enemy";

    /// <summary>The same for one who thinks it: "thinks you an enemy", "is well disposed to you", "is indifferent to you".</summary>
    public static string Thinks(int d) => d >= Devoted ? "is devoted to you" : d >= Friend ? "thinks you a friend" : d >= Disposed ? "is well disposed to you" : d > 0 ? "leans your way"
        : d == 0 ? "is indifferent to you" : d > -Disposed ? "leans against you" : d > -Friend ? "is cool toward you" : d > -Devoted ? "is hostile to you" : "thinks you an enemy";

    /// <summary>The same for many who think it: "are well disposed to you", "lean your way", "think you an enemy".</summary>
    public static string Think(int d) => d >= Devoted ? "are devoted to you" : d >= Friend ? "think you a friend" : d >= Disposed ? "are well disposed to you" : d > 0 ? "lean your way"
        : d == 0 ? "are indifferent to you" : d > -Disposed ? "lean against you" : d > -Friend ? "are cool toward you" : d > -Devoted ? "are hostile to you" : "think you an enemy";

    /// <summary>"up" for a warm figure, "down" for a cold one, "" for one that leans only a little: the colour the screens give it.</summary>
    public static string Tone(int d) => d >= Disposed ? "up" : d <= -Disposed ? "down" : "";

    /// <summary>A figure with its sign, the true minus below nought: "+11", "−78", "0".</summary>
    public static string Signed(int d) => d > 0 ? "+" + d : Counted.Figure(d);

    /// <summary>What decides, said where the figure is: the head's regard is the one the house acts on.</summary>
    public const string Decides = "What its head thinks of you is what the house acts on: how it leans on a motion of yours, whether it makes war on you, and the price it trades and lends at.";

    /// <summary>A house's two figures toward the head of your house: its head's, the one the rules read (<see cref="DealingsSystem.RegardOf"/>),
    /// and the average of the rest of its living people.</summary>
    public static HouseRegard Of(World w, House house, House yours)
    {
        var head = Economy.HeadOf(w, house); var yourHead = Economy.HeadOf(w, yours);
        int byHead = head != null && yourHead != null && head.Id != yourHead.Id ? DealingsSystem.RegardOf(w, house, yours) : 0;
        var others = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != head?.Id && yourHead != null && c.Id != yourHead.Id).ToList();
        int people = others.Count == 0 || yourHead == null ? 0 : (int)Math.Round(others.Average(c => (double)(w.GetRelationship(c.Id, yourHead.Id)?.Disposition ?? 0)), MidpointRounding.AwayFromZero);
        return new HouseRegard(house.Id, house.Name, head?.Id, head?.Name, byHead, people, others.Count);
    }

    /// <summary>The house's two figures in one sentence, its head's first: "Maro Thalen, its head, thinks you an enemy (−78); the rest of
    /// the house, on average, are well disposed to you (+11)."</summary>
    public static string Line(HouseRegard r)
    {
        if (!r.HasHead) return r.Others == 0 ? "No one of the house lives to think anything of you." : $"It has no head. Its people, on average, {Think(r.People)} ({Signed(r.People)}).";
        string first = $"{r.HeadName}, its head, {Thinks(r.Head)} ({Signed(r.Head)})";
        return r.Others == 0 ? first + "." : $"{first}; the rest of the house, on average, {Think(r.People)} ({Signed(r.People)}).";
    }
}
