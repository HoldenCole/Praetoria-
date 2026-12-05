using System.Text.Json;
using Microsoft.JSInterop;

namespace Praetoria.Web.Services;

/// <summary>
/// The saves in this browser, through js/saves.js (docs/WEB_CLIENT.md, "Saves"): a save is packed small before it is kept, its label
/// written only once the save itself has gone in, the last three years kept by themselves, and what each takes read back for the Saves
/// window. A save the browser would not take says so (<see cref="Result.Ok"/>), so the game can tell the player.
/// </summary>
public static class SaveStore
{
    /// <summary>What came of keeping a save: whether it went in, the characters it takes, the characters it was before it was packed,
    /// how many earlier years were let go to make room, and why it failed ("full").</summary>
    public sealed record Result(bool Ok, int Stored, int Raw, int Freed, string Error);
    /// <summary>One save as the Saves window lists it.</summary>
    public sealed record Entry(string Key, string Label, int Stored, bool Packed, int Raw);
    private sealed record Listing(List<Entry> Saves, long All);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>About what a browser keeps for one site, in characters (the same in Chromium, Firefox and Safari); each is two bytes.</summary>
    public const long Room = 5L * 1024 * 1024;

    /// <summary>Keep a save under a key, packed, with its label. A label of null clears the old one, so no label outlives its save.</summary>
    public static async Task<Result> Put(IJSRuntime js, string key, string json, string? label)
    {
        try { return JsonSerializer.Deserialize<Result>(await js.InvokeAsync<string>("praetoriaSaves.put", key, json, label), Json) ?? Failed(json); }
        catch { return Failed(json); }
    }
    private static Result Failed(string json) => new(false, 0, json.Length, 0, "unknown");

    /// <summary>As a year opens, or a saga begins: the running saga as it last stood becomes the first of the earlier years.</summary>
    public static async Task Roll(IJSRuntime js) { try { await js.InvokeAsync<int>("praetoriaSaves.roll"); } catch { } }

    /// <summary>Each of these keys as the Saves window shows it, and what all the game's storage takes, in characters.</summary>
    public static async Task<(IReadOnlyList<Entry> saves, long all)> Info(IJSRuntime js, IEnumerable<string> keys)
    {
        var list = keys.ToList();
        try
        {
            var l = JsonSerializer.Deserialize<Listing>(await js.InvokeAsync<string>("praetoriaSaves.info", list), Json);
            if (l != null) return (l.Saves, l.All);
        }
        catch { }
        return (list.Select(k => new Entry(k, "", 0, false, 0)).ToList(), 0);
    }

    /// <summary>Characters as the room they take: two bytes each, in KB or MB.</summary>
    public static string Size(long chars)
    {
        double bytes = chars * 2.0;
        return bytes >= 1024 * 1024 ? (bytes / (1024 * 1024)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB"
             : Math.Max(1, (int)Math.Round(bytes / 1024)) + " KB";
    }
    /// <summary>A save's text as a file of its own (an export) would be: one byte a character, near enough, for a save is mostly plain letters.</summary>
    public static string FileSize(long chars) => Size((chars + 1) / 2);
}
