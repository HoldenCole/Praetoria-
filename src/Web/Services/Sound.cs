using System.Text.Json;
using Microsoft.JSInterop;
using Praetoria.Core.Commands;
using Praetoria.Core.Presentation;

namespace Praetoria.Web.Services;

/// <summary>
/// The game's sound and music, from the C# side (docs/WEB_CLIENT.md, "Sound and music"). The sounds are made in the browser by
/// <c>js/sound.js</c>; Core's <see cref="Soundscape"/> chooses which one a moment calls for; this service carries the choice across, so a
/// place that makes a sound says so in one line (<c>Sfx.Play(Soundscape.Answer)</c>). It also follows the game by itself: the music's mood
/// (at war, mourning, at peace) whenever the world changes, an act's own cue (a war declared, a law sealed) as it is done, and the coin
/// whenever the treasury or the purse moves within a year. Nothing here throws or waits: where the page has no sound, nothing is heard.
/// </summary>
public sealed class Sound : IDisposable
{
    private readonly IJSRuntime _js; private readonly GameClient _g;
    private DotNetObjectReference<Sound>? _self;

    public Sound(IJSRuntime js, GameClient g)
    {
        _js = js; _g = g;
        _g.Changed += Follow; _g.Acted += Acted;
    }

    /// <summary>The settings as the browser keeps them (<c>praetoria.sound</c>): the master, the music and the effects, from 0 to 100,
    /// and whether the sound is off. The defaults are moderate and are the script's own (<c>DEFAULTS</c> in js/sound.js).</summary>
    public sealed record Levels(int Master, int Music, int Effects, bool Muted)
    {
        public static readonly Levels Default = new(80, 50, 70, false);
        public static Levels Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return Default;
            try
            {
                using var doc = JsonDocument.Parse(json); var r = doc.RootElement;
                int N(string k, int d) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? Math.Clamp(i, 0, 100) : d;
                return new(N("master", Default.Master), N("music", Default.Music), N("effects", Default.Effects), r.TryGetProperty("muted", out var m) && m.ValueKind == JsonValueKind.True);
            }
            catch { return Default; }
        }
    }
    /// <summary>The names of the settings, as js/sound.js keeps them.</summary>
    public const string Master = "master", Music = "music", Effects = "effects", Muted = "muted";
    public Levels Now { get; private set; } = Levels.Default;
    /// <summary>A setting changed; true when it was changed by its key (N), so the page can say so.</summary>
    public event Action<bool>? Changed;

    /// <summary>Play a cue by its name (<see cref="Soundscape"/>), now or after <paramref name="delay"/> seconds. A polite cue (a toast)
    /// gives way to any other heard in the last few seconds.</summary>
    public void Play(string? cue, double delay = 0, bool polite = false) { if (cue != null) _ = Call("praetoriaSound.play", cue, delay, polite); }
    /// <summary>A moment of the year as its card opens.</summary>
    public void Card(Moment m) => Play(Soundscape.ForMoment(m.Kind, m.Bad));
    /// <summary>What follows the bell of End Year once the year has turned: a vote's gavel, and the year's moment when no card stands for it.</summary>
    public void AfterYear() { if (_g.World is { } w && _g.Content is { } c) foreach (var (cue, delay) in Soundscape.AfterYear(w, c)) Play(cue, delay); }

    private string _mood = "", _moodKey = "", _moneyKey = ""; private long _treasury, _purse;
    /// <summary>The music follows the game: the mood is read again when the saga, the year, the wars or the line change, and the coin is
    /// heard when the treasury or the purse has moved within the same year (the turn of a year is the bell's, and Undo is silent).</summary>
    public void Follow()
    {
        try
        {
            var w = _g.World;
            string key = _g.Turn == null || w == null ? Soundscape.Title : $"{_g.Seed}|{w.ProtagonistId}|{w.Turn}|{w.InAcademy}|{w.IsDynastyDead}|{w.Wars.Count}|{w.Nations.Count(n => n.AtWar)}";
            if (key != _moodKey) { _moodKey = key; Mood(_g.Turn == null ? Soundscape.Title : Soundscape.Mood(w, _g.Content)); }
            if (w?.Protagonist is { } me && w.House(me.HouseId) is { } house && !w.InAcademy)
            {
                string mk = $"{_g.Seed}|{me.Id}|{w.Turn}"; long t = house.Treasury.Total, p = me.Purse;
                bool undone = _g.LastNotice?.StartsWith("Taken back", StringComparison.Ordinal) == true;   // money put back by Undo is not heard as earned
                if (mk == _moneyKey && (t != _treasury || p != _purse) && !undone) Play(t != _treasury ? Soundscape.ForMoney(_treasury, t) : Soundscape.ForMoney(_purse, p));
                _moneyKey = mk; _treasury = t; _purse = p;
            }
            else _moneyKey = "";
        }
        catch { /* the sound never stands in the game's way */ }
    }
    /// <summary>The music's mood, sent only when it changes.</summary>
    public void Mood(string mood) { if (mood == _mood) return; _mood = mood; _ = Call("praetoriaSound.mood", mood); }
    /// <summary>The mood sent last.</summary>
    public string MoodNow => _mood;
    private void Acted(ICommand command) => Play(Soundscape.ForAct(command));

    /// <summary>Read the settings, and be told when the key changes them.</summary>
    public async Task Watch()
    {
        _self ??= DotNetObjectReference.Create(this);
        try { Now = Levels.Parse(await _js.InvokeAsync<string>("praetoriaSound.watch", _self)); } catch { }
    }
    /// <summary>Set one of the settings ("master", "music", "effects" or "muted"): the browser keeps it and the sound follows at once.</summary>
    public async Task Set(string key, object value)
    {
        try { Now = Levels.Parse(await _js.InvokeAsync<string>("praetoriaSound.set", key, value)); } catch { }
        Changed?.Invoke(false);
    }
    /// <summary>The sound was turned off or on by its key (N), in the page.</summary>
    [JSInvokable]
    public void SoundSet(string json) { Now = Levels.Parse(json); Changed?.Invoke(true); }

    private async Task Call(string fn, params object?[] args) { try { await _js.InvokeVoidAsync(fn, args); } catch { } }
    public void Dispose() { _g.Changed -= Follow; _g.Acted -= Acted; _self?.Dispose(); }
}
