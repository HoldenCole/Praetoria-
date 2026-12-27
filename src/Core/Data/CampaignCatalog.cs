using System.Text.Json;

namespace Praetoria.Core.Data;

/// <summary>One telling of a chapter's words, read when <see cref="If"/> holds (CampaignSystem.Holds).</summary>
public sealed record CampaignTelling(string If);

/// <summary>A chapter of a campaign (docs/CAMPAIGNS.md): the report that tells it, the first year it may come, what must have been chosen
/// for it to come at all (<see cref="If"/>), which version of its words it comes in (<see cref="Tellings"/>: the first that holds is version
/// 0, 1, ... of the text; none: the text's own body), and two houses that are at war while it is told (<see cref="War"/>).</summary>
public sealed record CampaignChapter(string Event, int Year, string If, IReadOnlyList<CampaignTelling> Tellings, IReadOnlyList<string> War)
{
    /// <summary>The world flag the chapter's report is drawn by.</summary>
    public string Flag => "campaign:" + Event;
}

/// <summary>A scene of a story that waits on a deed and not on a year: told the first year the head's house holds <see cref="Holding"/>.</summary>
public sealed record CampaignAside(string Event, string Holding, string If) { public string Flag => "campaign:" + Event; }

/// <summary>A written story, chosen on the title before a game begins (docs/CAMPAIGNS.md): its start (a scenario marked with the campaign's
/// id, not offered among the open starts), the words on its plate, and its chapters in order.</summary>
public sealed record Campaign(string Id, string Name, string Line, string Pitch, string Start, string Scene, IReadOnlyList<CampaignChapter> Chapters, IReadOnlyList<string> Keep)
{
    public IReadOnlyList<CampaignAside> Asides { get; init; } = Array.Empty<CampaignAside>();
}

/// <summary>The campaigns (content/campaigns/*.json).</summary>
public sealed class CampaignCatalog
{
    public IReadOnlyList<Campaign> All { get; init; } = Array.Empty<Campaign>();
    public static CampaignCatalog Empty { get; } = new();

    public Campaign? OfStart(string start) => start.Length == 0 ? null : All.FirstOrDefault(c => c.Start == start);
    /// <summary>The campaign, and the place in it (from 1), a report is a chapter of; null for any other report.</summary>
    public (Campaign Campaign, int Number)? ChapterOf(string eventId)
    {
        foreach (var c in All) for (int i = 0; i < c.Chapters.Count; i++) if (c.Chapters[i].Event == eventId) return (c, i + 1);
        return null;
    }

    public static CampaignCatalog LoadFromDirectory(string contentRoot)
    {
        var dir = Path.Combine(contentRoot, "campaigns"); if (!Directory.Exists(dir)) return Empty;
        var all = new List<Campaign>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var root = doc.RootElement; var chapters = new List<CampaignChapter>();
            foreach (var c in Items(root, "chapters"))
                chapters.Add(new CampaignChapter(ConditionParser.Str(c, "event"), ConditionParser.Int(c, "year", 1), ConditionParser.OptStr(c, "if", ""),
                    Items(c, "tellings").Select(t => new CampaignTelling(ConditionParser.OptStr(t, "if", ""))).ToList(),
                    Items(c, "war").Select(x => x.GetString() ?? "").ToList()));
            all.Add(new Campaign(ConditionParser.Str(root, "id"), ConditionParser.Str(root, "name"), ConditionParser.OptStr(root, "line", ""), ConditionParser.OptStr(root, "pitch", ""),
                ConditionParser.Str(root, "start"), ConditionParser.OptStr(root, "scene", "title"), chapters, Items(root, "keep").Select(x => x.GetString() ?? "").ToList())
            { Asides = Items(root, "asides").Select(a => new CampaignAside(ConditionParser.Str(a, "event"), ConditionParser.Str(a, "holding"), ConditionParser.OptStr(a, "if", ""))).ToList() });
        }
        return new CampaignCatalog { All = all };
    }
    private static IEnumerable<JsonElement> Items(JsonElement el, string name) =>
        el.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : Enumerable.Empty<JsonElement>();
}
