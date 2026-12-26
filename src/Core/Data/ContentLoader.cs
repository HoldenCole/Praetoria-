using System.Text.Json;
using Praetoria.Core.Events;

namespace Praetoria.Core.Data;

/// <summary>
/// Reads the JSON content tree into a <see cref="ContentDatabase"/> (BuildSpec §2). Event
/// *logic* files live under /content/events; *text* files under /content/text — loaded by
/// separate passes and joined only by id, enforcing the logic/text split (GDD §15). All
/// content is data; none of it is hard-coded in Core.
/// </summary>
public static class ContentLoader
{
    private static readonly JsonDocumentOptions DocOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static ContentDatabase LoadFromDirectory(string contentRoot)
    {
        var events = new List<EventDef>();
        var texts = new Dictionary<string, EventText>();

        var eventsDir = Path.Combine(contentRoot, "events");
        if (Directory.Exists(eventsDir))
            foreach (var file in EnumerateJson(eventsDir))
                events.AddRange(LoadEventFile(file));

        var textDir = Path.Combine(contentRoot, "text");
        if (Directory.Exists(textDir))
            foreach (var file in EnumerateJson(textDir))
                foreach (var t in LoadTextFile(file))
                    texts[t.Id] = t;

        var holdings = HoldingCatalogLoader.LoadFromDirectory(contentRoot);
        var crises = CrisisLoader.LoadFromDirectory(contentRoot);
        var spheres = SphereLoader.LoadFromDirectory(contentRoot);
        var titles = TitleLoader.LoadFromDirectory(contentRoot);
        var careers = CareerLoader.LoadFromDirectory(contentRoot);
        var traits = TraitLoader.LoadFromDirectory(contentRoot);
        var backgrounds = BackgroundLoader.LoadFromDirectory(contentRoot);
        var fleets = FleetLoader.LoadFromDirectory(contentRoot);
        var shipClasses = FleetLoader.LoadClasses(contentRoot);
        var honors = HonorLoader.LoadFromDirectory(contentRoot);
        var friction = HonorLoader.LoadFriction(contentRoot);
        var names = NameLoader.LoadFromDirectory(contentRoot);
        var greatCrisis = GreatCrisisLoader.LoadFromDirectory(contentRoot);
        var recovery = CrisisLoader.LoadRecovery(contentRoot);
        var businesses = BusinessLoader.LoadFromDirectory(contentRoot);

        var motions = MotionCatalog.LoadFromDirectory(contentRoot); var offices = OfficeCatalog.LoadFromDirectory(contentRoot); var policies = PolicyCatalog.LoadFromDirectory(contentRoot); var parties = PartyCatalog.LoadFromDirectory(contentRoot); var nations = NationCatalog.LoadFromDirectory(contentRoot); var academy = AcademyCatalog.LoadFromDirectory(contentRoot); var market = MarketCatalog.LoadFromDirectory(contentRoot); var exchange = ExchangeCatalog.LoadFromDirectory(contentRoot);
        var ground = GroundCatalog.LoadFromDirectory(contentRoot);
        return new ContentDatabase(events, texts, holdings, crises, spheres, titles, careers, traits, backgrounds, fleets, shipClasses, honors, friction, names, greatCrisis, recovery, businesses, motions, offices, policies, parties, nations, academy, market, exchange) { Ancestries = AncestryCatalog.LoadFromDirectory(contentRoot), Growth = GrowthCatalog.LoadFromDirectory(contentRoot), Edicts = EdictCatalog.LoadFromDirectory(contentRoot), Companies = FreeCompanyCatalog.LoadFromDirectory(contentRoot), Ground = ground, Ruses = RuseCatalog.LoadFromDirectory(contentRoot), Sky = SkyCatalog.LoadFromDirectory(contentRoot), Landings = LandingCatalog.LoadFromDirectory(contentRoot, ground), Conquest = ConquestCatalog.LoadFromDirectory(contentRoot), Tutorial = TutorialCatalog.LoadFromDirectory(contentRoot), Prologue = PrologueCatalog.LoadFromDirectory(contentRoot), Asks = AskCatalog.LoadFromDirectory(contentRoot), Conduct = ConductCatalog.LoadFromDirectory(contentRoot).Bind(events), Campaigns = CampaignCatalog.LoadFromDirectory(contentRoot) };
    }

    private static IEnumerable<string> EnumerateJson(string dir) =>
        Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories)
                 .OrderBy(static p => p, StringComparer.Ordinal);

    // ---- events ----

    public static IReadOnlyList<EventDef> LoadEventFile(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), DocOptions);
            var arr = SectionArray(doc.RootElement, "events");
            var list = new List<EventDef>();
            foreach (var el in arr.EnumerateArray())
                list.Add(ParseEvent(el));
            return list;
        }
        catch (JsonException ex)
        {
            throw new ContentException($"Invalid JSON in '{path}': {ex.Message}", ex);
        }
    }

    private static EventDef ParseEvent(JsonElement el)
    {
        string id = ConditionParser.Str(el, "id");
        try
        {
            return new EventDef
            {
                Id = id,
                Tier = ParseTier(ConditionParser.OptStr(el, "tier", "situation")),
                Weight = el.TryGetProperty("weight", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetDouble() : 1.0,
                Repeatable = ConditionParser.Bool(el, "repeatable", false),
                Cooldown = ParseCooldown(el),
                Moment = ConditionParser.Bool(el, "moment", false),
                Scene = ConditionParser.OptStr(el, "scene", ""),
                Roles = ParseRoles(el),
                Conditions = el.TryGetProperty("when", out var when)
                    ? ConditionParser.ParseList(when)
                    : Array.Empty<ICondition>(),
                Choices = ParseChoices(el),
                Ambitions = el.TryGetProperty("ambitions", out var amb) && amb.ValueKind == JsonValueKind.Array
                    ? amb.EnumerateArray().Where(a => a.ValueKind == JsonValueKind.String).Select(a => a.GetString()!).ToList()
                    : Array.Empty<string>()
            };
        }
        catch (ContentException ex)
        {
            throw new ContentException($"In event '{id}': {ex.Message}", ex);
        }
    }

    private static IReadOnlyList<RoleDef> ParseRoles(JsonElement el)
    {
        if (!el.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array)
            return Array.Empty<RoleDef>();

        var list = new List<RoleDef>();
        foreach (var r in roles.EnumerateArray())
        {
            list.Add(new RoleDef
            {
                Name = ConditionParser.Str(r, "name"),
                Constraints = r.TryGetProperty("when", out var w)
                    ? ConditionParser.ParseList(w)
                    : Array.Empty<ICondition>(),
                Once = ConditionParser.Bool(r, "once", false), Also = ConditionParser.Bool(r, "also", false)
            });
        }
        return list;
    }

    private static IReadOnlyList<Choice> ParseChoices(JsonElement el)
    {
        if (!el.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array)
            return Array.Empty<Choice>();

        var list = new List<Choice>();
        foreach (var c in choices.EnumerateArray())
        {
            list.Add(new Choice
            {
                Id = ConditionParser.Str(c, "id"),
                Requirements = c.TryGetProperty("requires", out var req)
                    ? ConditionParser.ParseList(req)
                    : Array.Empty<ICondition>(),
                Effects = c.TryGetProperty("effects", out var eff)
                    ? EffectParser.ParseList(eff)
                    : Array.Empty<IEffect>(),
                Cost = ParseCost(c)
            });
        }
        return list;
    }

    private static IReadOnlyDictionary<string, int> ParseCost(JsonElement c)
    {
        var cost = new Dictionary<string, int>();
        if (c.TryGetProperty("cost", out var cEl) && cEl.ValueKind == JsonValueKind.Object)
            foreach (var p in cEl.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.Number)
                    cost[p.Name] = p.Value.GetInt32();
        return cost;
    }

    /// <summary>"cooldown": the years a repeatable card waits before it comes again to the same head (a whole number, 0 or more);
    /// absent, the default (<see cref="EventDef.DefaultCooldown"/>).</summary>
    private static int ParseCooldown(JsonElement el)
    {
        if (!el.TryGetProperty("cooldown", out var c)) return -1;
        if (c.ValueKind != JsonValueKind.Number || !c.TryGetInt32(out int years) || years < 0)
            throw new ContentException("'cooldown' must be a whole number of years, 0 or more.");
        return years;
    }

    private static EventTier ParseTier(string s) => s.ToLowerInvariant() switch
    {
        "ambient" => EventTier.Ambient,
        "situation" => EventTier.Situation,
        "setpiece" => EventTier.Setpiece,
        _ => throw new ContentException($"Unknown event tier '{s}'.")
    };

    // ---- text ----

    public static IReadOnlyList<EventText> LoadTextFile(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), DocOptions);
            var arr = SectionArray(doc.RootElement, "texts");
            var list = new List<EventText>();
            foreach (var el in arr.EnumerateArray())
            {
                // a card that comes back may carry other versions of its words: each a body, and its own title and choice words if it likes
                var versions = new List<TextVersion>();
                if (el.TryGetProperty("versions", out var vs) && vs.ValueKind == JsonValueKind.Array)
                    foreach (var v in vs.EnumerateArray())
                        versions.Add(new TextVersion
                        {
                            If = ConditionParser.OptStr(v, "if", ""),
                            Title = ConditionParser.OptStrOrNull(v, "title"),
                            Body = ConditionParser.OptStr(v, "body", ""),
                            Choices = ChoiceTexts(v), Replies = ReplyTexts(v)
                        });

                list.Add(new EventText
                {
                    Id = ConditionParser.Str(el, "id"),
                    Title = ConditionParser.OptStrOrNull(el, "title"),
                    Body = ConditionParser.OptStr(el, "body", ""),
                    Choices = ChoiceTexts(el), Replies = ReplyTexts(el),
                    Versions = versions
                });
            }
            return list;
        }
        catch (JsonException ex)
        {
            throw new ContentException($"Invalid JSON in '{path}': {ex.Message}", ex);
        }
    }

    private static Dictionary<string, WrittenReply> ReplyTexts(JsonElement el)
    {
        var replies = new Dictionary<string, WrittenReply>();
        if (el.TryGetProperty("replies", out var rs) && rs.ValueKind == JsonValueKind.Object)
            foreach (var p in rs.EnumerateObject())
                replies[p.Name] = p.Value.ValueKind == JsonValueKind.Object
                    ? new WrittenReply(ConditionParser.OptStr(p.Value, "by", ""), ConditionParser.OptStr(p.Value, "mood", ""), ConditionParser.OptStr(p.Value, "says", ""))
                    : new WrittenReply("", "", p.Value.GetString() ?? "");
        return replies;
    }

    private static Dictionary<string, string> ChoiceTexts(JsonElement el)
    {
        var choiceTexts = new Dictionary<string, string>();
        if (el.TryGetProperty("choices", out var ch) && ch.ValueKind == JsonValueKind.Object)
            foreach (var p in ch.EnumerateObject())
                choiceTexts[p.Name] = p.Value.GetString() ?? "";
        return choiceTexts;
    }

    private static JsonElement SectionArray(JsonElement root, string section)
    {
        // Accept either { "events": [...] } or a bare top-level [...] array.
        if (root.ValueKind == JsonValueKind.Array) return root;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(section, out var arr) && arr.ValueKind == JsonValueKind.Array)
            return arr;
        throw new ContentException($"Expected a top-level array or a '{section}' array.");
    }
}
