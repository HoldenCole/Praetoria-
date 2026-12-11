using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The sound and the music (docs/WEB_CLIENT.md, "Sound and music"; docs/STEAM_REVIEW.md, item 1). The sounds are made in the
/// browser from code (src/Web/wwwroot/js/sound.js), with no file played; Core's Soundscape chooses which one a moment calls for and the
/// music's mood. These hold the two sides to one list of cues and moods, the choosing to the game's state (war, mourning, peace), and the
/// settings to what the window shows: three levels and a switch, moderate by default, kept in the browser, and N to turn it off and on.</summary>
public class SoundTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }
    private static string Read(string rel) => File.ReadAllText(Path.Combine(Root(), rel));
    private static string Script => Read("src/Web/wwwroot/js/sound.js");

    private static readonly string ContentRoot = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentRoot);
    private static (World w, TurnController tc, House house, Character me) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentRoot, scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }

    /// <summary>The keys of the script's one-line table of how much of each cue is heard in the room (WET): one for every cue.</summary>
    private static HashSet<string> WetKeys(string js)
    {
        var line = Regex.Match(js, @"const WET = \{([^}]*)\};"); Assert.True(line.Success, "js/sound.js has its WET table");
        return Regex.Matches(line.Groups[1].Value, @"'?([a-z][a-z-]*)'?\s*:").Select(m => m.Groups[1].Value).ToHashSet();
    }

    [Fact]
    public void The_cues_and_the_moods_are_the_scripts_own()
    {
        var js = Script;
        var wet = WetKeys(js);
        Assert.Equal(Soundscape.Cues.OrderBy(x => x), wet.OrderBy(x => x));
        foreach (var cue in Soundscape.Cues)
            Assert.True(Regex.IsMatch(js, $@"^\s{{4}}'?{Regex.Escape(cue)}'?\(k, out, t\) \{{", RegexOptions.Multiline), $"js/sound.js makes no cue {cue}");
        Assert.Equal(Soundscape.Cues.Length, Soundscape.Cues.Distinct().Count());
        foreach (var mood in Soundscape.Moods) Assert.Matches(new Regex($@"^\s{{4}}{mood}: \{{", RegexOptions.Multiline), js[js.IndexOf("const MOODS = {", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void Every_moment_of_the_year_has_a_cue_and_the_cue_fits_it()
    {
        foreach (var kind in YearMoments.Kinds)
            foreach (bool bad in new[] { false, true })
                Assert.Contains(Soundscape.ForMoment(kind, bad), Soundscape.Cues);
        Assert.Equal(Soundscape.Toll, Soundscape.ForMoment(YearMoments.Death, false));
        Assert.Equal(Soundscape.Toll, Soundscape.ForMoment(YearMoments.Succession, false));
        Assert.Equal(Soundscape.Chime, Soundscape.ForMoment(YearMoments.Birth, false));
        Assert.Equal(Soundscape.Chime, Soundscape.ForMoment(YearMoments.Marriage, false));
        Assert.Equal(Soundscape.Horn, Soundscape.ForMoment(YearMoments.War, true));
        Assert.Equal(Soundscape.Drum, Soundscape.ForMoment(YearMoments.Battle, false));
        Assert.Equal(Soundscape.Victory, Soundscape.ForMoment(YearMoments.WarWon, false));
        Assert.Equal(Soundscape.Defeat, Soundscape.ForMoment(YearMoments.WarLost, true));
        Assert.Equal(Soundscape.Carried, Soundscape.ForMoment(YearMoments.Act, false));
        Assert.Equal(Soundscape.Lost, Soundscape.ForMoment(YearMoments.Act, true));
        Assert.Equal(Soundscape.Seal, Soundscape.ForMoment(YearMoments.WarOver, false));
    }

    [Fact]
    public void An_act_a_battle_and_the_money_each_have_their_sound()
    {
        static ICommand Bare<T>() where T : ICommand => (ICommand)RuntimeHelpers.GetUninitializedObject(typeof(T));
        Assert.Equal(Soundscape.Horn, Soundscape.ForAct(Bare<DeclareWarCommand>()));
        Assert.Equal(Soundscape.Seal, Soundscape.ForAct(Bare<ProposeMotionCommand>()));
        Assert.Equal(Soundscape.Seal, Soundscape.ForAct(Bare<EnactLawCommand>()));
        Assert.Equal(Soundscape.Seal, Soundscape.ForAct(Bare<SueForPeaceCommand>()));
        Assert.Null(Soundscape.ForAct(Bare<PlayTacticCommand>()));   // a round is the battle window's to sound
        Assert.Equal(Soundscape.CoinSpent, Soundscape.ForMoney(1200, 900));
        Assert.Equal(Soundscape.CoinEarned, Soundscape.ForMoney(900, 1200));
        Assert.Null(Soundscape.ForMoney(900, 900));
        Assert.Equal(Soundscape.Victory, Soundscape.ForBattle("won"));
        Assert.Equal(Soundscape.Defeat, Soundscape.ForBattle("lost"));
        Assert.Equal(Soundscape.Drum, Soundscape.ForBattle("withdrew"));
    }

    [Fact]
    public void The_music_follows_the_game_peace_war_and_grief()
    {
        Assert.Equal(Soundscape.Title, Soundscape.Mood(null, Content));
        var (w, tc, house, me) = Start();
        w.Wars.RemoveAll(x => x.Involves(house.Id)); foreach (var n in w.Nations) n.AtWar = false;
        Assert.Equal(Soundscape.Peace, Soundscape.Mood(w, Content));
        var foe = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        Assert.Equal(Soundscape.War, Soundscape.Mood(w, Content));
        // a death in the line: the year that follows grieves, war or no war, and the music goes back to war a year on
        var kin = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != me.Id && (c.FatherId == me.Id || c.MotherId == me.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        DynastySystem.Die(w, kin.Id, "of a fever");
        w.Turn++; YearInBrief.Mark(w);
        Assert.Equal(Soundscape.Grief, Soundscape.Mood(w, Content));
        w.Turn++; YearInBrief.Mark(w);
        Assert.Equal(Soundscape.War, Soundscape.Mood(w, Content));
        w.WorldFlags.Add(World.DynastyDeadFlag);
        Assert.Equal(Soundscape.Grief, Soundscape.Mood(w, Content));
    }

    [Fact]
    public void After_the_year_the_gavel_of_a_vote_follows_the_bell()
    {
        var (w, _, _, _) = Start();
        w.WorldFlags.Add("motion_passed_mine");
        var after = Soundscape.AfterYear(w, Content);
        Assert.Equal((Soundscape.Carried, 1.4), after[0]);
        Assert.All(after, a => Assert.Contains(a.Cue, Soundscape.Cues));
        Assert.All(after, a => Assert.True(a.Delay > 0, "after the bell, never on it"));
        w.WorldFlags.Remove("motion_passed_mine"); w.WorldFlags.Add("motion_failed_mine");
        Assert.Equal(Soundscape.Lost, Soundscape.AfterYear(w, Content)[0].Cue);
    }

    [Fact]
    public void Options_has_the_sound_its_three_levels_and_the_key()
    {
        var box = Read("src/Web/Components/SettingsBox.razor");
        Assert.DoesNotContain("no music or sound yet", box);
        Assert.DoesNotContain("None in the game yet", box);
        Assert.Contains("data-set-sound=", box); Assert.Contains("data-set-mute", box);
        Assert.Contains("type=\"range\"", box); Assert.Contains("data-volume=\"@k\"", box);
        foreach (var k in new[] { "Sound.Master", "Sound.Music", "Sound.Effects" }) Assert.Contains($"({k}, ", box);
        Assert.Contains("<kbd>N</kbd>", box);
        var sound = Read("src/Web/Services/Sound.cs");
        Assert.Contains("Master = \"master\", Music = \"music\", Effects = \"effects\", Muted = \"muted\"", sound);
        // the player-facing words of the rows: plain, no dash between words
        foreach (Match m in Regex.Matches(box[box.IndexOf("SoundTip =", StringComparison.Ordinal)..box.IndexOf("SetSound(string", StringComparison.Ordinal)], "\"([^\"]{12,})\""))
        { Assert.DoesNotContain("—", m.Value); Assert.DoesNotContain("–", m.Value); Assert.DoesNotContain("(s)", m.Value); }
    }

    [Fact]
    public void The_levels_are_moderate_by_default_and_the_same_on_both_sides()
    {
        var m = Regex.Match(Script, @"DEFAULTS = Object\.freeze\(\{ master: (\d+), music: (\d+), effects: (\d+), muted: (true|false) \}\)");
        Assert.True(m.Success, "js/sound.js has its DEFAULTS");
        int master = int.Parse(m.Groups[1].Value), music = int.Parse(m.Groups[2].Value), effects = int.Parse(m.Groups[3].Value);
        Assert.Equal("false", m.Groups[4].Value);
        Assert.InRange(master, 50, 85); Assert.InRange(music, 25, 60); Assert.InRange(effects, 40, 80);
        Assert.True(music < effects, "the music sits under the sounds");
        Assert.Contains($"Default = new({master}, {music}, {effects}, false)", Read("src/Web/Services/Sound.cs"));
        // kept in the browser under its own key, every touch of storage guarded
        Assert.Contains("const KEY = 'praetoria.sound'", Script);
        foreach (Match s in Regex.Matches(Script, @"localStorage\.(getItem|setItem)\(")) Assert.Contains("try {", Script[Math.Max(0, s.Index - 80)..s.Index]);
    }

    [Fact]
    public void N_turns_the_sound_off_and_is_no_other_keys()
    {
        var js = Script;
        Assert.Contains("!== 'n'", js);
        foreach (var f in new[] { "src/Web/wwwroot/index.html", "src/Web/wwwroot/js/shell.js", "src/Web/wwwroot/js/handling.js", "src/Web/Pages/Index.razor" })
        {
            var text = Read(f);
            Assert.DoesNotMatch(new Regex(@"key\s*(===|==|is)\s*['""][nN]['""]"), text);
            Assert.DoesNotContain("case 'n'", text); Assert.DoesNotContain("case 'N'", text);
        }
        var doc = Read("docs/WEB_CLIENT.md");
        Assert.Contains("## Sound and music", doc);
        Assert.Contains("**N**", doc);
    }

    [Fact]
    public void The_page_makes_every_sound_itself_and_plays_no_file()
    {
        var html = Read("src/Web/wwwroot/index.html");
        Assert.Contains("<script src=\"js/sound.js\"></script>", html);
        var js = Script;
        foreach (var no in new[] { "fetch(", "XMLHttpRequest", "new Audio(", "decodeAudioData", ".mp3", ".ogg", ".wav", "http://", "https://", "<audio" })
            Assert.DoesNotContain(no, js);
        foreach (var yes in new[] { "createConvolver", "createBiquadFilter", "createOscillator", "OfflineAudioContext" }) Assert.Contains(yes, js);
        // the context waits for the player's first touch, and a page with no sound at all still has the API, quietly
        Assert.Contains("addEventListener(g, touched, true)", js);
        Assert.Contains("if (!AC) return false;", js);
        Assert.Contains("window.praetoriaSound = {", js);
        Assert.Contains("builder.Services.AddSingleton<Sound>()", Read("src/Web/Program.cs"));
    }

    [Fact]
    public void The_client_sounds_its_moments_where_they_happen()
    {
        var index = Read("src/Web/Pages/Index.razor");
        Assert.Contains("Sfx.Play(Soundscape.Year)", index);
        Assert.Contains("Sfx.AfterYear()", index);
        Assert.Contains("Sfx.Play(Soundscape.Answer)", index);
        Assert.Contains("Sfx.Play(Soundscape.Report)", index);
        Assert.Contains("Sfx.Card(Moment)", Read("src/Web/Components/MomentCard.razor"));
        Assert.Contains("Soundscape.ForBattle(", Read("src/Web/Components/BattleWindow.razor"));
        Assert.Contains("Sfx.Play(Soundscape.Deny)", Read("src/Web/Components/EventWindow.razor"));
        Assert.Contains("Sfx.Play(Soundscape.Notify, 0, polite: true)", Read("src/Web/Components/Toasts.razor"));
        var service = Read("src/Web/Services/Sound.cs");
        Assert.Contains("Soundscape.Mood(", service); Assert.Contains("Soundscape.ForAct(", service); Assert.Contains("Soundscape.ForMoney(", service);
    }
}
