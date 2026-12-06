using System.Runtime.CompilerServices;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// One notice for one event (docs/QOL_PLAYTEST.md, item 2; docs/WEB_CLIENT.md, "Quiet by default"). A death in the close family used to
/// come as a card, a toast and an alert at once. Now each line of the year's news is told in one place:
/// <list type="bullet">
/// <item>on the year's card, when it is one of the grave moments that stand in front after End Year (<see cref="YearMoments.Cards"/>);</item>
/// <item>by the alert that stands while it lasts, when there is one (kin who are ill: the health alert, which opens the physicians);</item>
/// <item>otherwise by a toast in the corner, which fades.</item>
/// </list>
/// The alerts row holds what stands, not the news (<see cref="Alerts.For"/>). Every line is still in the year in brief and the Chronicle.
/// </summary>
public static class Notices
{
    public const string OnCard = "card", OnAlert = "alert", OnToast = "toast";

    /// <summary>Where a line of this year's news is told: <see cref="OnCard"/>, <see cref="OnAlert"/> or <see cref="OnToast"/>.</summary>
    public static string Of(World w, ContentDatabase content, NewsItem n)
    {
        if (n.SubjectId.Length > 0 && Carded(w, content).Contains(n.SubjectId)) return OnCard;
        if (Alerts.FromNews(w, n).Kind == Alerts.Health) return OnAlert;
        return OnToast;
    }

    /// <summary>The year's news a toast tells, newest last.</summary>
    public static List<NewsItem> Toasted(World w, ContentDatabase content) => w.NewsNow().Where(n => Of(w, content, n) == OnToast).ToList();

    /// <summary>Who or what the year's cards are about (the dead, the house that declared war, the world besieged or lost): their news is
    /// on the card. Read once a year: a card is of the year just ended and does not change while this one is played.</summary>
    public static HashSet<string> Carded(World w, ContentDatabase content)
    {
        string stamp = $"{w.Turn}:{w.ProtagonistId}:{w.NewsFrom}:{w.Deaths.Count}:{w.Deaths.LastOrDefault()?.PersonId}";   // a death in the year is carded when it is told
        if (Cache.TryGetValue(w, out var held) && held.Stamp == stamp) return held.Subjects;
        var subjects = YearMoments.Cards(w, content).Select(m => m.Subject).Where(s => s.Length > 0).Concat(YearMoments.CardedToCome(w)).ToHashSet();   // and a death of this year, carded when it is told (round 2, B-02)
        Cache.AddOrUpdate(w, new Held(stamp, subjects));
        return subjects;
    }
    private sealed record Held(string Stamp, HashSet<string> Subjects);
    private static readonly ConditionalWeakTable<World, Held> Cache = new();
}
