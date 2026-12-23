// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using Crateris.Core.Audio;
using Crateris.Core.Content;
using Crateris.Core.Comm;
using Crateris.Core.Session;
using Crateris.Core.Starbase;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The music director (stage 6c item 5): screen sequences in, cue lists
/// out (tracks, volumes, times), by UQM's rules and the port's (questions
/// 29 and 30); the slide shows' and the credits' recorded calls fed
/// unchanged, their music as UQM's recorded (golden/presentation.json and
/// credits.json); the tracks' lengths from the content; the session's and
/// the main menu's scenes.
/// </summary>
[Trait("Topic", "audio")]
public class MusicDirectorTests
{
    // Lengths in ticks: every screen's track, a 3,000-tick ditty, a 3,648-tick red alert (redalert.mod's), the main
    // menu's (which no package has, as a test asks).
    private static readonly Dictionary<string, long> Known = new()
    {
        ["music.hyperspace"] = MusicLengths.Endless, ["music.quasispace"] = 60000, ["music.space"] = 50000,
        ["music.battle"] = 90000, ["music.meleemenu"] = 40000, ["music.starbase"] = 40000, ["music.outfit"] = 40000, ["music.shipyard"] = 40000,
        ["music.orbit1"] = 40000, ["music.orbit2"] = 40000, ["music.orbit3"] = 40000, ["music.orbit4"] = 40000,
        ["music.orbit5"] = 40000, ["music.redalert"] = 3648, ["music.mainmenu"] = 30000, ["music.zoq"] = MusicLengths.Endless,
        ["ship.vux.ditty"] = 3000, ["ship.spathi.ditty"] = 2000, ["music.credits"] = 80000, ["song"] = 99999,
    };

    // The content's tracks, the lengths asked for counted.
    private sealed class Tracks : IMusicTracks
    {
        private readonly Func<string, long?> _length;

        public Tracks(Func<string, long?> length) => _length = length;

        public List<string> Measured { get; } = new();

        public bool Has(string track) => _length(track) is not null;

        public long? Ticks(string track)
        {
            Measured.Add(track);
            return _length(track);
        }
    }

    private static MusicDirector New(params string[] missing) => New(out _, missing);

    private static MusicDirector New(out Tracks tracks, params string[] missing) =>
        new(tracks = new Tracks(t => Known.TryGetValue(t, out long n) && !missing.Contains(t) ? n : null));

    private static string[] Cues(MusicDirector d) => d.Take().Select(c => c.ToString()).ToArray();

    private static readonly MusicScene Hyper = new(MusicPlace.Hyperspace);

    private static MusicScene Battle(int id) => new(MusicPlace.Battle, MusicDirector.BattleKey(id));

    private static SoundCue Ditty(int battle, string ditty) => new(SoundCueKind.Ditty, battle, Ditty: ditty);

    private static SoundCue Over(int battle) => new(SoundCueKind.BattleOver, battle);

    // ------------------------------------------------------------ the screens

    [Fact]
    public void EachScreensMusicStartsFromTheTopAsItComesAndCarriesOnWhileItStays()
    {
        var d = New();
        d.Show(0, Hyper);
        d.Show(50, Hyper);
        d.Show(100, new MusicScene(MusicPlace.System, "5"));
        d.Show(200, new MusicScene(MusicPlace.System, "5"));
        d.Show(300, new MusicScene(MusicPlace.Orbit, "5:2:", PlanetType: 3));
        d.Show(400, new MusicScene(MusicPlace.Orbit, "5:2:", PlanetType: 3));   // the surface: the orbit's carries on
        d.Show(500, new MusicScene(MusicPlace.System, "5"));
        d.Show(600, new MusicScene(MusicPlace.System, "6"));
        d.Show(700, new MusicScene(MusicPlace.QuasiSpace));
        d.Show(800, Hyper);
        Assert.Equal(new[]
        {
            "0 Music play music.hyperspace looping",
            "100 Music stop", "100 Music play music.space looping",
            "300 Music stop", "300 Music play music.orbit4 looping",
            "500 Music stop", "500 Music play music.space looping",
            "600 Music stop", "600 Music play music.space looping",
            "700 Music stop", "700 Music play music.quasispace looping",
            "800 Music stop", "800 Music play music.hyperspace looping",
        }, Cues(d));
        Assert.Equal("music.hyperspace", d.Playing);
    }

    [Theory]
    [InlineData(0, "music.orbit1")]
    [InlineData(4, "music.orbit5")]
    [InlineData(5, "music.orbit1")]
    [InlineData(13, "music.orbit4")]
    [InlineData(0x80 | 7, "music.orbit3")]   // the shield bit off: 7, not 135
    [InlineData(0x80 | 64, "music.orbit5")]
    public void OrbitsMusicIsByTheWorldsTypeTheShieldBitOff(int type, string track) =>
        Assert.Equal(track, MusicDirector.OrbitTrack(type));

    [Fact]
    public void TheStarbasesMenuStartsAgainAfterOutfittingOrTheShipyard()
    {
        var d = New();
        d.Show(0, new MusicScene(MusicPlace.Starbase));
        d.Show(100, new MusicScene(MusicPlace.Outfit));
        d.Show(200, new MusicScene(MusicPlace.Starbase));
        d.Show(300, new MusicScene(MusicPlace.Shipyard));
        Assert.Equal(new[]
        {
            "0 Music play music.starbase looping",
            "100 Music stop", "100 Music play music.outfit looping",
            "200 Music stop", "200 Music play music.starbase looping",
            "300 Music stop", "300 Music play music.shipyard looping",
        }, Cues(d));
    }

    [Fact]
    public void ATrackTheContentHasntGotPlaysNothingAndASilentScreenStopsTheMusic()
    {
        var d = New("music.space");
        d.Show(0, Hyper);
        d.Show(100, new MusicScene(MusicPlace.System, "5"));
        d.Show(200, Hyper);
        d.Show(300, MusicScene.Silence);
        d.Show(400, MusicScene.Silence);
        Assert.Equal(new[]
        {
            "0 Music play music.hyperspace looping",
            "100 Music stop",
            "200 Music play music.hyperspace looping",
            "300 Music stop",
        }, Cues(d));
        Assert.Null(d.Playing);
    }

    // ------------------------------------------------------------ the battle and its ditty (questions 29, 30)

    [Fact]
    public void ADeathsDittyLowersTheBattleMusicAtOnceAndItComesBackUpOverASecondWhenTheDittyEnds()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        Assert.Equal(MusicDirector.UnderDittyVolume, d.VolumeAt(1000));
        d.Show(2000, Battle(3));
        d.Advance(5000);
        Assert.Equal(MusicDirector.UnderDittyVolume + (160 - 80) * 500 / 840, d.VolumeAt(4500));
        Assert.Equal(160, d.VolumeAt(4840));
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "4000 Music fade to 160 over 840",
        }, Cues(d));
        // Never stopped: the battle's music plays on through the death and the next ship.
        Assert.Equal("music.battle", d.Playing);

        // A second ditty over the first takes its place; the music stays down until the last ends.
        d.Hear(6000, Ditty(3, "ship.vux.ditty"));
        d.Hear(7000, Ditty(3, "ship.spathi.ditty"));
        d.Advance(10000);
        Assert.Equal(new[]
        {
            "6000 Ditty play ship.vux.ditty", "6000 Music volume 80",
            "7000 Ditty play ship.spathi.ditty",
            "9000 Music fade to 160 over 840",
        }, Cues(d));
    }

    [Fact]
    public void AtTheBattlesEndItsMusicStopsAndTheDittyPlaysOnTheNextScreensMusicStartingAfterIt()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        // The battle ends 72 frames after the ditty began (question 29: no longer), the ditty 3,000 ticks long.
        long end = 1000 + 72 * (MusicDirector.OneSecond / 24);
        Assert.Equal(3520, end);
        d.Hear(end, Over(3));
        d.Show(end, Battle(3));   // still shown a moment: not started again
        Assert.True(d.DittyPlayedOn);
        d.Show(end + 35, new MusicScene(MusicPlace.System, "5"));   // UQM's ResetSolarSys: only if none plays
        d.Show(3800, new MusicScene(MusicPlace.System, "5"));
        Assert.Null(d.Playing);
        d.Advance(5000);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "3520 Music stop", "3520 Music volume 160",
            "4000 Music play music.space looping",
        }, Cues(d));
        Assert.False(d.DittyPlayedOn);
    }

    [Theory]
    [InlineData(MusicPlace.Hyperspace, "music.hyperspace")]
    [InlineData(MusicPlace.QuasiSpace, "music.quasispace")]
    public void TheDittyPlaysOnOverTheBattleWonAndHyperspace(MusicPlace next, string track)
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Show(2000, MusicScene.Silence);   // the battle won, without its end heard first: the screen's going ends it
        d.Show(3000, new MusicScene(next));
        d.Advance(5000);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "2000 Music stop", "2000 Music volume 160",
            $"4000 Music play {track} looping",
        }, Cues(d));
    }

    [Fact]
    public void TheGameOversSilenceAndANewBattleTakeTheDittyAsTheyFindIt()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        d.Show(1200, MusicScene.Silence);   // the game lost
        d.Advance(4000);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
        }, Cues(d));
        Assert.Null(d.DittyPlaying);

        // Another battle's end for a battle not shown changes nothing; a ditty heard after its battle's end plays on.
        d.Show(5000, Battle(4));
        d.Hear(5100, Over(9));
        d.Hear(5200, Over(4));
        d.Hear(5300, Ditty(4, "ship.spathi.ditty"));
        d.Show(5400, Hyper);
        d.Advance(8000);
        Assert.Equal(new[]
        {
            "5000 Music play music.battle looping",
            "5200 Music stop",
            "5300 Ditty play ship.spathi.ditty",
            "7300 Music play music.hyperspace looping",
        }, Cues(d));
    }

    // ------------------------------------------------------------ the red alert

    [Fact]
    public void TheRedAlertPlaysOnceForAMeetingHoldingItsScreenThenSilence()
    {
        var d = New();
        d.Show(0, Hyper);
        var alert = new MusicScene(MusicPlace.Encounter, "7", Alert: true);
        d.Show(100, alert);
        Assert.True(d.HoldsEncounter(100));
        Assert.True(d.HoldsEncounter(3747));
        Assert.False(d.HoldsEncounter(3748));
        d.Show(2000, alert);
        d.Show(4000, alert);
        d.Show(4100, new MusicScene(MusicPlace.Comm, "spathi", Song: "music.zoq", Speaking: true));
        d.Show(4200, alert);   // the same meeting's screen again: no second alert
        Assert.False(d.HoldsEncounter(4200));
        d.Show(4300, new MusicScene(MusicPlace.Encounter, "8", Alert: false));   // a meeting past its choice
        d.Show(4400, new MusicScene(MusicPlace.Encounter, "9", Alert: true));
        Assert.Equal(new[]
        {
            "0 Music play music.hyperspace looping",
            "100 Music stop", "100 Music play music.redalert",
            "3748 Music stop",
            "4100 Music play music.zoq looping", "4100 Music volume 160",
            "4200 Music stop", "4200 Music volume 160",
            "4400 Music play music.redalert",
        }, Cues(d));
        Assert.True(d.HoldsEncounter(4400));
    }

    [Fact]
    public void TheRedAlertCutsADittyPlayedOnAndWithoutItsTrackNothingWaits()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        d.Show(1200, new MusicScene(MusicPlace.Encounter, "7", Alert: true));
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "1200 Ditty stop", "1200 Music play music.redalert",
        }, Cues(d));

        var none = New("music.redalert");
        none.Show(0, new MusicScene(MusicPlace.Encounter, "7", Alert: true));
        Assert.False(none.HoldsEncounter(0));
        Assert.Empty(Cues(none));
    }

    // ------------------------------------------------------------ the talk

    [Theory]
    [InlineData(true, 80)]
    [InlineData(false, 160)]
    public void ATalksSongDucksUnderTheLinesAndFadesOutAtTheClosingLines(bool speech, int background)
    {
        var d = New();
        d.Speech = speech;
        var talk = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq", Speaking: true);
        d.Show(0, talk);
        d.Show(1000, talk with { Speaking = false });
        d.Show(2000, talk);
        d.Show(3000, talk with { Speaking = false });
        d.Show(4000, talk with { Speaking = false, Closing = true });
        d.Show(7000, Hyper);
        Assert.Equal(new[]
        {
            "0 Music play music.zoq looping", $"0 Music volume {background}",
            "1000 Music fade to 160 over 840",
            $"2000 Music fade to {background} over 840",
            "3000 Music fade to 160 over 840",
            "4000 Music fade to 0 over 2520",
            "7000 Music stop", "7000 Music volume 160",
            "7000 Music play music.hyperspace looping",
        }, Cues(d));
    }

    [Fact]
    public void TheClosingLinesLastReplayFadesOver3SecondsThen2AfterAReplay()
    {
        var d = New();
        d.Speech = true;
        var closing = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq", Speaking: true, Closing: true);
        d.Show(0, closing with { Closing = false });
        d.Show(500, closing);   // the reply chosen: the closing lines
        d.Show(1000, closing with { Speaking = false });
        Assert.Equal(40, d.VolumeAt(1000 + 1260));   // the rise replaced at once by the fade out, from 80
        d.Show(2000, closing);   // played again (or the summary)
        d.Show(2500, closing with { Speaking = false });
        d.Show(2600, closing);
        d.Show(2700, closing with { Speaking = false });
        Assert.Equal(new[]
        {
            "0 Music play music.zoq looping", "0 Music volume 80",
            "1000 Music fade to 160 over 840", "1000 Music fade to 0 over 2520",
            "2000 Music fade to 80 over 840",
            "2500 Music fade to 0 over 1680",
            "2600 Music fade to 80 over 840",
            "2700 Music fade to 0 over 1680",
        }, Cues(d));
    }

    [Fact]
    public void ATalksSongStartsWhenItsKnownAndATalkWithNoneIsSilent()
    {
        var d = New();
        var talk = new MusicScene(MusicPlace.Comm, "spathi\u00017", Speaking: true);
        d.Show(0, talk);
        d.Show(100, talk with { Song = "music.zoq" });
        d.Show(200, talk with { Song = "music.zoq", Key = "spathi\u00018" });
        Assert.Equal(new[]
        {
            "100 Music play music.zoq looping", "100 Music volume 160",
            "200 Music stop", "200 Music volume 160",
            "200 Music play music.zoq looping", "200 Music volume 160",
        }, Cues(d));
    }

    // ------------------------------------------------------------ the save screen

    [Fact]
    public void TheSaveScreenFadesTheMusicOverHalfASecondPausesItAndResumesItAsItCloses()
    {
        var d = New();
        d.Show(0, Hyper);
        d.Show(1000, Hyper with { SaveScreen = true });
        Assert.Equal(80, d.VolumeAt(1210));
        d.Show(1400, Hyper with { SaveScreen = true });
        d.Show(1500, Hyper with { SaveScreen = true });
        d.Show(3000, Hyper);
        // Closed before its fade is done: the volume back, nothing paused.
        d.Show(4000, Hyper with { SaveScreen = true });
        d.Show(4200, Hyper);
        d.Advance(5000);
        Assert.Equal(new[]
        {
            "0 Music play music.hyperspace looping",
            "1000 Music fade to 0 over 420",
            "1421 Music pause", "1421 Music volume 160",
            "3000 Music resume",
            "4000 Music fade to 0 over 420",
            "4200 Music volume 160",
        }, Cues(d));
    }

    [Fact]
    public void TheSaveScreenHoldsADittyPlayedOnItsEndComingThatMuchLater()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        d.Show(1200, Hyper);
        d.Show(2000, Hyper with { SaveScreen = true });
        d.Show(5000, Hyper);
        d.Advance(9000);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "2000 Ditty fade to 0 over 420",
            "2421 Ditty pause", "2421 Ditty volume 160",
            "5000 Ditty resume",
            "6579 Music play music.hyperspace looping",   // 1,579 ticks of the ditty left at the pause
        }, Cues(d));
    }

    // ------------------------------------------------------------ Super Melee (stage 6d item 7)

    /// <summary>The setup screen's plays while it's up, goes out over half a second with it, and starts again after the battle; a ditty played on over it first.</summary>
    [Fact]
    public void SuperMeleesSetupsMusicFadesAsABattleStartsAndWaitsForTheLastsDitty()
    {
        var d = New();
        d.Show(0, new MusicScene(MusicPlace.MeleeSetup, "1"));
        d.Show(500, new MusicScene(MusicPlace.MeleeSetupFading, "1"));
        d.Show(940, MusicScene.Silence);
        d.Show(2000, Battle(1));
        d.Hear(3000, new SoundCue(SoundCueKind.Ditty, 1, 9, Ditty: "ship.vux.ditty"));
        d.Show(3100, MusicScene.Silence);   // the game over
        d.Hear(3200, new SoundCue(SoundCueKind.BattleOver, 1, 9));
        d.Show(3700, new MusicScene(MusicPlace.MeleeSetup, "2"));
        Assert.True(d.DittyPlayedOn);
        var cues = Cues(d);
        Assert.Equal(new[]
        {
            "0 Music play music.meleemenu looping", "500 Music fade to 0 over 420", "940 Music stop", "940 Music volume 160",
            "2000 Music play music.battle looping", "3000 Ditty play ship.vux.ditty", "3000 Music volume 80",
            "3100 Music stop", "3100 Music volume 160",
        }, cues);
        d.Show(20000, new MusicScene(MusicPlace.MeleeSetup, "2"));
        Assert.Contains("Music play music.meleemenu looping", Assert.Single(Cues(d)), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------ the main menu

    [Fact]
    public void TheMainMenusMusicFadesOverASecondAsItsIdleTimeRunsOut()
    {
        var d = New();
        d.Show(0, new MusicScene(MusicPlace.MainMenu));
        d.Show(500, new MusicScene(MusicPlace.MainMenu));
        d.Show(1000, new MusicScene(MusicPlace.MainMenuFading));
        d.Show(1840, MusicScene.Silence);
        d.Show(2000, new MusicScene(MusicPlace.MainMenu));
        Assert.Equal(new[]
        {
            "0 Music play music.mainmenu looping",
            "1000 Music fade to 0 over 840",
            "1840 Music stop", "1840 Music volume 160",
            "2000 Music play music.mainmenu looping",
        }, Cues(d));
    }

    [Theory]
    [InlineData(MainMenuPhase.Title, MusicPlace.Silent)]
    [InlineData(MainMenuPhase.MenuIn, MusicPlace.MainMenu)]
    [InlineData(MainMenuPhase.Menu, MusicPlace.MainMenu)]
    [InlineData(MainMenuPhase.IdleWait, MusicPlace.MainMenuFading)]
    [InlineData(MainMenuPhase.IdleOut, MusicPlace.Silent)]
    [InlineData(MainMenuPhase.Credits, MusicPlace.Credits)]
    public void TheMainMenusScenesFollowItsPhases(MainMenuPhase phase, MusicPlace place) =>
        Assert.Equal(place, MainMenu.MusicSceneOf(phase).Place);

    // ------------------------------------------------------------ the slide shows and the credits, as UQM's

    private static readonly JsonElement Presentation = Golden.Load("presentation");
    private static readonly JsonElement CreditsGolden = Golden.Load("credits");

    public static IEnumerable<object[]> PresentationScenarios =>
        Presentation.GetProperty("scenarios").EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    public static IEnumerable<object[]> CreditsScenarios =>
        CreditsGolden.GetProperty("scenarios").EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static JsonElement Scenario(JsonElement golden, string name) =>
        golden.GetProperty("scenarios").EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);

    // UQM's music calls as the director's cues: FadeMusic over no time is the volume set.
    private static string[] Recorded(JsonElement scenario) => scenario.GetProperty("music").EnumerateArray().Select(m =>
    {
        long t = m[0].GetInt64();
        string name = m[1].GetString()!;
        return name switch
        {
            "play" => $"{t} Music play {m[2].GetString()}{(m[3].GetInt32() == 1 ? " looping" : "")}",
            "stop" => $"{t} Music stop",
            "fade" when m[3].GetInt32() == 0 => $"{t} Music volume {m[2].GetInt32()}",
            "fade" => $"{t} Music fade to {m[2].GetInt32()} over {m[3].GetInt32()}",
            "volume" => $"{t} Music volume {m[2].GetInt32()}",
            _ => throw new InvalidOperationException(name),
        };
    }).ToArray();

    private static (long Time, string Name, string? Arg) Call(JsonElement c) =>
        (c[0].GetInt64(), c[1].GetString()!, c.GetArrayLength() > 2 && c[2].ValueKind == JsonValueKind.String ? c[2].GetString() : null);

    [Theory]
    [MemberData(nameof(PresentationScenarios))]
    public void ASlideShowsMusicIsUqmsFromItsCalls(string name)
    {
        var scenario = Scenario(Presentation, name);
        var d = new MusicDirector(new Tracks(_ => 10000));
        d.Show(0, new MusicScene(MusicPlace.Slides));
        long last = 0;
        foreach (var c in scenario.GetProperty("calls").EnumerateArray())
        {
            var (t, n, arg) = Call(c);
            d.Slide(t, n, arg);
            last = t;
        }
        d.Advance(last + 10 * MusicDirector.OneSecond);
        Assert.Equal(Recorded(scenario), Cues(d));
    }

    [Theory]
    [MemberData(nameof(CreditsScenarios))]
    public void TheCreditsMusicAndTheOutTakesSongsAreUqmsFromTheirCalls(string name)
    {
        var scenario = Scenario(CreditsGolden, name);
        var d = New();
        d.OutTakeSong = _ => "song";   // the recording's stand-in for each out-take's song
        d.Show(0, new MusicScene(MusicPlace.Credits));
        foreach (var c in scenario.GetProperty("calls").EnumerateArray())
        {
            var (t, n, arg) = Call(c);
            d.CreditsCall(t, n, arg);
        }
        Assert.Equal(Recorded(scenario), Cues(d));
    }

    [Fact]
    public void WithoutTheCreditsMusicOnlyTheOutTakesSongsPlayAndASongTheContentHasntGotIsSilent()
    {
        var d = New("music.credits");
        d.OutTakeSong = c => c == "ORZ_CONVERSATION" ? "music.zoq" : "music.none";
        foreach (var (t, n, arg) in new (long, string, string?)[]
        {
            (0, "music", "music.credits"), (0, "outtake", "ZOQFOTPIK_CONVERSATION"), (440, "lines", null),
            (900, "talked", null), (3000, "outtakeend", null), (3000, "outtake", "ORZ_CONVERSATION"),
            (3440, "lines", null), (4000, "talked", null), (6000, "outtakeend", null), (6000, "playmusic", null),
            (9000, "fade", "black"), (9421, "over", null),
        })
            d.CreditsCall(t, n, arg);
        Assert.Equal(new[]
        {
            "440 Music volume 160", "900 Music fade to 160 over 840", "900 Music fade to 0 over 2520",
            "2986 Music stop", "2986 Music volume 160",
            "3440 Music play music.zoq looping", "3440 Music volume 160",
            "4000 Music fade to 160 over 840", "4000 Music fade to 0 over 2520",
            "5986 Music stop", "5986 Music volume 160",
            "9000 Music fade to 0 over 420",
            "9421 Music volume 160",
        }, Cues(d));
    }

    [Fact]
    public void ASlideShowsTrackCutsADittyPlayedOn()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        d.Show(1200, new MusicScene(MusicPlace.Slides));
        d.Slide(1300, "begin", "base/cutscene/ending/ending.txt");
        d.Slide(1300, "music", "song");
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "1300 Ditty stop", "1300 Music play song",
        }, Cues(d));
    }

    // ------------------------------------------------------------ review round 1

    [Fact]
    public void ATalksSongStartsAsItsLinesDoNotBeforeThem()
    {
        var d = New();
        d.Speech = true;
        var talk = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq");
        d.Show(0, talk);   // the intro's transition, or a frame shown before the lines start
        d.Show(300, talk);
        Assert.Null(d.Playing);
        d.Show(500, talk with { Speaking = true });
        d.Show(1500, talk);
        Assert.Equal(new[]
        {
            "500 Music play music.zoq looping", "500 Music volume 80",
            "1500 Music fade to 160 over 840",
        }, Cues(d));
    }

    [Fact]
    public void ATalkAtItsClosingLinesShownAFrameBeforeTheyPlayRisesThenFadesOver3Seconds()
    {
        // A talk with no replies is at its closing lines from its first frame; a frame before its lines play changes
        // nothing: they start at 80, rise at their end, then the last replay's 3-s fade (comm.c), not 2 s.
        var d = New();
        d.Speech = true;
        var closing = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq", Closing: true);
        d.Show(0, closing);
        d.Show(35, closing with { Speaking = true });
        d.Show(2000, closing);
        Assert.Equal(new[]
        {
            "35 Music play music.zoq looping", "35 Music volume 80",
            "2000 Music fade to 160 over 840", "2000 Music fade to 0 over 2520",
        }, Cues(d));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATalkWithItsLinesOverOrNoneRaisesItsSongAtOnceAndAtTheClosingLinesFadesItOut(bool closing)
    {
        var d = New();
        d.Speech = true;
        d.Show(0, new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq", LinesOver: true, Closing: closing));
        var expected = new List<string> { "0 Music play music.zoq looping", "0 Music volume 80", "0 Music fade to 160 over 840" };
        if (closing)
            expected.Add("0 Music fade to 0 over 2520");
        Assert.Equal(expected, Cues(d));
    }

    [Fact]
    public void ATalksSongPutOffByADittyPlayedOnStartsAsItEndsThoughTheFirstLinesAreOver()
    {
        var d = New();
        d.Speech = true;
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        var talk = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq");
        d.Show(1200, talk);
        d.Show(1300, talk with { Speaking = true });
        d.Show(2300, talk);   // the first lines over before the ditty
        d.Advance(6000);
        d.Show(7000, talk with { Speaking = true });
        d.Show(8000, talk);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "4000 Music play music.zoq looping", "4000 Music volume 80", "4000 Music fade to 160 over 840",
            "7000 Music fade to 80 over 840",
            "8000 Music fade to 160 over 840",
        }, Cues(d));
    }

    [Fact]
    public void ATalksSongPutOffByTheSaveScreenStartsAsItClosesThoughTheFirstLinesAreOver()
    {
        var d = New();
        d.Speech = true;
        var talk = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq", SaveScreen: true);
        d.Show(1000, talk);
        d.Show(1100, talk with { Speaking = true });
        d.Show(2000, talk);
        d.Show(3000, talk with { SaveScreen = false });
        Assert.Equal(new[]
        {
            "3000 Music play music.zoq looping", "3000 Music volume 80", "3000 Music fade to 160 over 840",
        }, Cues(d));
    }

    [Fact]
    public void TheNextTalksSongWaitsForItsOwnLines()
    {
        var d = New();
        var first = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq", Speaking: true);
        d.Show(0, first);
        d.Show(1000, first with { Key = "zoqfot\u00012", Speaking = false });   // the next talk, its lines not yet playing
        d.Show(1100, first with { Key = "zoqfot\u00012" });
        Assert.Equal(new[]
        {
            "0 Music play music.zoq looping", "0 Music volume 160",
            "1000 Music stop", "1000 Music volume 160",
            "1100 Music play music.zoq looping", "1100 Music volume 160",
        }, Cues(d));
    }

    [Fact]
    public void ATalksLinesEndedUnplayedStartItsSongRaised()
    {
        // A client whose talk screen never plays the lines (its script can't be shown) never says Speaking: the
        // replier's skip or summary ending them (LinesOver) starts the song, raised at once.
        var d = New();
        d.Speech = true;
        var talk = new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq");
        d.Show(0, talk);
        d.Show(500, talk);
        d.Show(1000, talk with { LinesOver = true });
        Assert.Equal(new[] { "1000 Music play music.zoq looping", "1000 Music volume 80", "1000 Music fade to 160 over 840" }, Cues(d));

        // Put off by a ditty played on: as it ends.
        var e = New();
        e.Speech = true;
        e.Show(0, Battle(3));
        e.Hear(1000, Ditty(3, "ship.vux.ditty"));
        e.Hear(1100, Over(3));
        e.Show(1200, talk);
        e.Show(1500, talk with { LinesOver = true });
        e.Advance(5000);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "4000 Music play music.zoq looping", "4000 Music volume 80", "4000 Music fade to 160 over 840",
        }, Cues(e));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\0after")]
    [InlineData("\n")]
    [InlineData(" ")]
    [InlineData("Hello")]
    [InlineData("Hello\nthere")]
    public void ALinesPagesAreTheCommunicationScreens(string line) =>
        Assert.Equal(Crateris.Presentation.CommText.SplitPages(System.Text.Encoding.UTF8.GetBytes(line)).Count > 0, PlayerSession.HasPages(line));

    [Fact]
    public void OnlyTheTimedTracksLengthsAreAskedFor()
    {
        var d = New(out var tracks);
        d.Show(0, Hyper);
        d.Show(100, new MusicScene(MusicPlace.System, "5"));
        d.Show(200, new MusicScene(MusicPlace.Orbit, "5:2:", PlanetType: 3));
        d.Show(300, new MusicScene(MusicPlace.Starbase));
        d.Show(400, new MusicScene(MusicPlace.Comm, "zoqfot\u00011", Song: "music.zoq", Speaking: true));
        d.Show(500, new MusicScene(MusicPlace.Encounter, "7", Alert: true));
        d.Show(5000, Battle(3));
        d.Hear(5100, Ditty(3, "ship.vux.ditty"));
        d.Show(9000, new MusicScene(MusicPlace.MainMenu));
        d.Show(9100, new MusicScene(MusicPlace.Slides));
        d.Slide(9100, "begin", "x.txt");
        d.Slide(9100, "music", "song");
        d.CreditsCall(9200, "music", "music.credits");
        d.CreditsCall(9200, "playmusic");
        Assert.Equal(new[] { "music.redalert", "ship.vux.ditty" }, tracks.Measured);
    }

    [Fact]
    public void ABattleComeWhileAnEarlierOnesDittyPlaysOnStartsItsMusicWithItsOwnDitty()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        d.Show(1200, Battle(4));   // its music waits for battle 3's ditty
        d.Hear(2000, Ditty(4, "ship.spathi.ditty"));
        d.Advance(60000);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "2000 Ditty play ship.spathi.ditty", "2000 Music play music.battle looping", "2000 Music volume 80",
            "4000 Music fade to 160 over 840",
        }, Cues(d));
        Assert.Equal("music.battle", d.Playing);

        // Battle 3's ditty ending with battle 4's music waiting starts it, as before.
        var e = New();
        e.Show(0, Battle(3));
        e.Hear(1000, Ditty(3, "ship.vux.ditty"));
        e.Hear(1100, Over(3));
        e.Show(1200, Battle(4));
        e.Advance(5000);
        Assert.Equal("4000 Music play music.battle looping", Cues(e)[^1]);
    }

    [Fact]
    public void ADittyPlayedOnEndingUnderTheSaveScreensFadeLetsTheScreensMusicStartAsItCloses()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        d.Show(1200, Hyper);
        d.Show(3900, Hyper with { SaveScreen = true });
        d.Advance(4050);   // the ditty over, the fade not done
        d.Show(4100, Hyper);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "3900 Ditty fade to 0 over 420",
            "4100 Ditty volume 160",
            "4100 Music play music.hyperspace looping",
        }, Cues(d));
    }

    [Fact]
    public void TheScreenChangingUnderTheSaveScreenStartsItsMusicAsItCloses()
    {
        var d = New();
        d.Show(0, Hyper);
        d.Show(1000, Hyper with { SaveScreen = true });
        d.Show(2000, new MusicScene(MusicPlace.System, "5", SaveScreen: true));
        d.Show(3000, new MusicScene(MusicPlace.System, "5"));
        Assert.Equal(new[]
        {
            "0 Music play music.hyperspace looping",
            "1000 Music fade to 0 over 420",
            "1421 Music pause", "1421 Music volume 160",
            "2000 Music stop",
            "3000 Music play music.space looping",
        }, Cues(d));
    }

    [Theory]
    [InlineData(0)]     // at the calls' own times
    [InlineData(1)]     // by a frames' clock (headless), the next show a tick early
    [InlineData(841)]   // in one frame, a stall's
    public void AShowsEndNeverStopsTheNextShowsTrack(int early)
    {
        var d = New();
        d.Show(0, new MusicScene(MusicPlace.Slides));
        d.Slide(0, "begin", "x.txt");
        d.Slide(0, "music", "song");
        d.Slide(3500, "end");
        int next = 3500 + 841 - early;
        d.Slide(next, "begin", "y.txt");
        d.Slide(next, "music", "music.zoq");
        d.Advance(9000);
        Assert.Equal(new[]
        {
            "0 Music play song", "3500 Music fade to 0 over 840",
            $"{next} Music stop", $"{next} Music volume 160", $"{next} Music play music.zoq",
        }, Cues(d));
    }

    [Fact]
    public void ASecondMusicCommandInAShowStopsItsFirstTrack()
    {
        var d = New();
        d.Show(0, new MusicScene(MusicPlace.Slides));
        d.Slide(0, "begin", "x.txt");
        d.Slide(100, "music", "song");
        d.Slide(200, "music", "music.zoq");
        Assert.Equal(new[] { "100 Music play song", "200 Music stop", "200 Music play music.zoq" }, Cues(d));
    }

    [Fact]
    public void TheMainMenusLoadGameStopsItsMusicAndACancelStartsItAgainFromTheTop()
    {
        // The real phases: Load Game's choice ends the menu (RestartMenu's StopMusic), the Load screen silent, its
        // cancel a fresh menu state (black, then DoRestart's first pass).
        var d = New();
        var menu = MainMenu.AtStart();
        long now = 0;
        var phases = new List<MainMenuPhase>();
        void Run(long ticks)
        {
            for (long end = now + ticks; now < end;)
            {
                now += MainMenu.OneSecond / 24;
                menu.Advance(MainMenu.OneSecond / 24);
                d.Show(now, menu.MusicScene);
                if (phases.Count == 0 || phases[^1] != menu.Phase)
                    phases.Add(menu.Phase);
            }
        }
        menu.Press(null);
        Run(MainMenu.OneSecond * 2);
        Assert.Equal(MainMenuPhase.Menu, menu.Phase);
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Select);
        long chosen = now;
        Run(MainMenu.OneSecond * 3);
        Assert.Equal(MainMenuPhase.Load, menu.Phase);
        menu.LoadClosed();
        long closed = now;
        Run(MainMenu.OneSecond * 2);
        Assert.Equal(MainMenuPhase.Menu, menu.Phase);
        Assert.Equal(new[]
        {
            MainMenuPhase.TitleOut, MainMenuPhase.Black, MainMenuPhase.MenuIn, MainMenuPhase.Menu, MainMenuPhase.Leaving,
            MainMenuPhase.Load, MainMenuPhase.Black, MainMenuPhase.MenuIn, MainMenuPhase.Menu,
        }, phases);
        var cues = d.Take();
        Assert.Equal(new[] { "play", "stop", "play" }, cues.Select(c => c.Kind.ToString().ToLowerInvariant()));
        Assert.True(cues[0].Time < chosen);
        Assert.Equal(chosen + MainMenu.OneSecond / 24, cues[1].Time);   // the first frame after the choice: Leaving
        Assert.True(cues[2].Time >= closed + MainMenu.FadeTicks);   // after the black
        Assert.Equal(MusicScene.Silence, MainMenu.MusicSceneOf(MainMenuPhase.Load));
    }

    [Fact]
    public void ADittyEndingUnderTheSaveScreensFadeHasItsVolumeSetBackAtThePauseWithNothingPaused()
    {
        var d = New();
        d.Show(0, Battle(3));
        d.Hear(1000, Ditty(3, "ship.vux.ditty"));
        d.Hear(1100, Over(3));
        d.Show(1200, Hyper);
        d.Show(3900, Hyper with { SaveScreen = true });
        d.Advance(5000);
        Assert.Equal(new[]
        {
            "0 Music play music.battle looping",
            "1000 Ditty play ship.vux.ditty", "1000 Music volume 80",
            "1100 Music stop", "1100 Music volume 160",
            "3900 Ditty fade to 0 over 420",
            "4321 Ditty volume 160",
        }, Cues(d));
        d.Show(6000, Hyper);
        Assert.Equal(new[] { "6000 Music play music.hyperspace looping" }, Cues(d));
    }

    [Fact]
    public void ARedAlertOrADittyThatNeverEndsIsCutAtTenSeconds()
    {
        var d = new MusicDirector(new Tracks(t => t is "music.redalert" or "ship.vux.ditty" ? MusicLengths.Endless
            : Known.TryGetValue(t, out long n) ? n : null));
        d.Show(0, new MusicScene(MusicPlace.Encounter, "7", Alert: true));
        Assert.True(d.HoldsEncounter(8399));
        Assert.False(d.HoldsEncounter(8400));
        d.Show(9000, Battle(3));
        d.Hear(10000, Ditty(3, "ship.vux.ditty"));
        d.Hear(10100, Over(3));
        d.Show(10200, Hyper);
        d.Advance(30000);
        Assert.Equal(new[]
        {
            "0 Music play music.redalert",
            "8400 Music stop",
            "9000 Music play music.battle looping",
            "10000 Ditty play ship.vux.ditty", "10000 Music volume 80",
            "10100 Music stop", "10100 Music volume 160",
            "18400 Ditty stop",
            "18400 Music play music.hyperspace looping",
        }, Cues(d));
    }

    // ------------------------------------------------------------ the session's scenes

    private static readonly SystemCatalog Systems = SystemCatalog.Load(Path.Combine(AppContext.BaseDirectory, "data"));
    private const int Sol = 82;
    private static long _frame;

    private static ShipSnapshot Ship(Activity activity) =>
        new("h", "h", true, ShipKind.Flagship, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, activity);

    private static MusicScene SceneAt(ShipSnapshot ship, bool saveScreen = false)
    {
        var s = new PlayerSession(Systems, null, ship.Id, 32);
        s.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { ship }));
        return s.MusicScene(saveScreen: saveScreen);
    }

    [Fact]
    public void TheSessionsScreensAreTheMusicsPlaces()
    {
        Assert.Equal(new MusicScene(MusicPlace.Hyperspace), SceneAt(Ship(Activity.Hyperspace)));
        Assert.Equal(new MusicScene(MusicPlace.QuasiSpace), SceneAt(Ship(Activity.Hyperspace) with { ArilouSide = 2 }));
        Assert.Equal(new MusicScene(MusicPlace.Hyperspace, SaveScreen: true), SceneAt(Ship(Activity.Hyperspace), saveScreen: true));
        Assert.Equal(new MusicScene(MusicPlace.System, "82"),
            SceneAt(Ship(Activity.InnerSystem) with { SystemStar = Sol, InnerPlanet = 2, ZoomRadius = 1024 }));
        Assert.Equal(new MusicScene(MusicPlace.System, "82"), SceneAt(Ship(Activity.OuterSystem) with { SystemStar = Sol }));

        // Orbit and the surface under it: the world's type, as the system has it (the shield bit and all).
        var sol = Systems[Sol];
        var luna = SceneAt(Ship(Activity.Orbit) with { SystemStar = Sol, OrbitPlanet = 2, OrbitMoon = 1 });
        Assert.Equal(new MusicScene(MusicPlace.Orbit, "82:2:1", PlanetType: sol.Moons(2)[1].DataIndex), luna);
        var mars = SceneAt(Ship(Activity.Orbit) with { SystemStar = Sol, OrbitPlanet = 3 });
        Assert.Equal(new MusicScene(MusicPlace.Orbit, "82:3:", PlanetType: sol.Planets[3].DataIndex), mars);
        Assert.NotEqual(MusicDirector.OrbitTrack(luna.PlanetType), MusicDirector.OrbitTrack(mars.PlanetType));
        Assert.Equal(mars, SceneAt(Ship(Activity.Planetside) with { SystemStar = Sol, OrbitPlanet = 3 }));
    }

    private static PlayerSession SessionAt(ShipSnapshot ship, IReadOnlyList<BattleSnapshot>? battles = null)
    {
        var s = new PlayerSession(Systems, null, ship.Id, 32);
        s.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { ship }) { Battles = battles });
        return s;
    }

    private static readonly EnemyFleetShip[] Spathi = { new("spathi", 30) };

    [Fact]
    public void TheSessionsMeetingsTalksBattlesStarbaseAndEndsAreTheMusicsPlaces()
    {
        // The encounter screen: its red alert due only at its choice.
        var meeting = SessionAt(Ship(Activity.Talk));
        meeting.ShowMeeting(new MeetingView(4, MeetingStep.Encounter, "SPATHI_SHIP", Spathi));
        Assert.Equal(new MusicScene(MusicPlace.Encounter, "4", Alert: true), meeting.MusicScene());
        meeting.ShowMeeting(new MeetingView(4, MeetingStep.Talk, "SPATHI_SHIP", Spathi));
        Assert.Equal(new MusicScene(MusicPlace.Encounter, "4"), meeting.MusicScene());

        // The talk: its song, script and meeting; speaking and its intro as the presentation says; its closing lines.
        meeting.ShowTalk(new TalkView(VisitStep.Meeting, "spathi", new[] { "Hello" }, new[] { "What?" }, Replier: "h", Song: "comm.spathi.music"));
        Assert.Equal(new MusicScene(MusicPlace.Comm, "spathi\u00014", Song: "comm.spathi.music", Speaking: true),
            meeting.MusicScene(speaking: true));
        meeting.ShowMeeting(new MeetingView(4, MeetingStep.Closing, "SPATHI_SHIP", Spathi));
        meeting.ShowTalk(new TalkView(VisitStep.Meeting, "spathi", new[] { "Bye" }, Array.Empty<string>(), Replier: "h", Song: "comm.spathi.music"));
        Assert.Equal(new MusicScene(MusicPlace.Comm, "spathi\u00014", Song: "comm.spathi.music", Closing: true), meeting.MusicScene());
        meeting.ShowTalk(new TalkView(VisitStep.Meeting, "spathi", Array.Empty<string>(), Array.Empty<string>(), Replier: "h", Song: "comm.spathi.music"));
        Assert.Equal(new MusicScene(MusicPlace.Comm, "spathi\u00014", Song: "comm.spathi.music", Closing: true, LinesOver: true), meeting.MusicScene());

        // A talk first shown with its lines skipped (a player joining, the replier's screen reopened): its screen
        // never plays them, so they're over; played again, they aren't; summarised, they are.
        var story = SessionAt(Ship(Activity.Starbase) with { SystemStar = Sol, InnerPlanet = 2 });
        var told = new TalkView(VisitStep.Story, "starbas", new[] { "Hello" }, new[] { "Yes" }, Replier: "h", Song: "comm.commander.music");
        story.ShowTalk(told with { Paging = new[] { TalkPage.Skip } });
        Assert.Equal(new MusicScene(MusicPlace.Comm, "starbas\u0001", Song: "comm.commander.music", LinesOver: true), story.MusicScene());
        story.ShowTalk(told with { Paging = new[] { TalkPage.Skip, TalkPage.Replay } });
        Assert.False(story.MusicScene().LinesOver);
        story.ShowTalk(told with { Paging = new[] { TalkPage.Skip, TalkPage.Replay, TalkPage.Summary, TalkPage.SummaryTurn } });
        Assert.True(story.MusicScene().LinesOver);
        story.ShowTalk(told with { Paging = new[] { TalkPage.Replay, TalkPage.SummaryTurn } });
        Assert.False(story.MusicScene().LinesOver);
        // Lines the screen makes no pages of (all empty) never play, a replay of them neither.
        var blank = told with { Lines = new[] { "", "" } };
        story.ShowTalk(blank);
        Assert.True(story.MusicScene().LinesOver);
        story.ShowTalk(blank with { Paging = new[] { TalkPage.Skip, TalkPage.Replay } });
        Assert.True(story.MusicScene().LinesOver);
        story.ShowTalk(told with { Lines = new[] { "", "Hello" } });
        Assert.False(story.MusicScene().LinesOver);

        // The battle the player is in.
        var status = new BattleShipStatus("spathi", 30, 30, 10, 10);
        var battle = new BattleSnapshot(9, 100, 100, status, 0, 0, new[] { new BattleFighterSnapshot("h", status, 0, 0) },
            Array.Empty<BattleElementSnapshot>());
        Assert.Equal(new MusicScene(MusicPlace.Battle, "9"), SessionAt(Ship(Activity.Battle), new[] { battle }).MusicScene());

        // The starbase's menu and its two screens.
        var starbase = SessionAt(Ship(Activity.Starbase) with { SystemStar = Sol, InnerPlanet = 2 });
        var menu = new StarbaseView(StarbaseScreen.Menu, StarbaseMenu.OutfitStarship, OutfitMenu.SaveLoad, 0, false, 0,
            YardMode.Menu, ShipyardMenu.Flagship, "", 0);
        foreach (var (screen, place) in new[]
        {
            (StarbaseScreen.Menu, MusicPlace.Starbase), (StarbaseScreen.Outfit, MusicPlace.Outfit), (StarbaseScreen.Shipyard, MusicPlace.Shipyard),
        })
        {
            starbase.ShowStarbase(menu with { Screen = screen });
            Assert.Equal(new MusicScene(place), starbase.MusicScene());
        }

        // The intro's slides; the game won's slides, then its credits; the game lost, silent.
        var intro = SessionAt(Ship(Activity.Hyperspace));
        intro.PlayIntro();
        Assert.Equal(new MusicScene(MusicPlace.Slides), intro.MusicScene());
        var won = SessionAt(Ship(Activity.Hyperspace));
        won.ShowBattleNotice(new BattleNotice(BattleNoticeKind.Victory));
        Assert.Equal(new MusicScene(MusicPlace.Slides), won.MusicScene());
        Assert.Equal(new MusicScene(MusicPlace.Credits), won.MusicScene(credits: true));
        var lost = SessionAt(Ship(Activity.Hyperspace));
        lost.ShowBattleNotice(new BattleNotice(BattleNoticeKind.GameOver));
        Assert.Equal(MusicScene.Silence, lost.MusicScene());
        Assert.Equal(MusicScene.Silence, lost.MusicScene(credits: true));
    }
}

/// <summary>The music's lengths from the content (stage 6c item 5): the client's own, as UQM's decoders play them.</summary>
[Trait("Topic", "audio")]
public class MusicLengthsContentTests
{
    // A module's frames to its end not looping (golden/music.json's eof), in ticks rounded up.
    private static long Ticks(long frames) => (frames * MusicDirector.OneSecond + ModDecoder.Frequency - 1) / ModDecoder.Frequency;

    [ContentFact]
    public void TheRedAlertsAndADittysLengthsAreTheirModulesAndTheNeverEndingOnesNeverEnd()
    {
        var modules = Golden.Load("music").GetProperty("modules");
        TestContent.With(package =>
        {
            var lengths = new MusicLengths(package);
            Assert.Equal(Ticks(modules.GetProperty("base/ui/redalert.mod").GetProperty("eof").GetInt64()), lengths.Ticks("music.redalert"));
            Assert.Equal(3648, lengths.Ticks("music.redalert"));
            Assert.Equal(Ticks(modules.GetProperty("base/ships/vux/intruder.mod").GetProperty("eof").GetInt64()), lengths.Ticks("ship.vux.ditty"));
            // Whether it's there asks nothing of the file; a length is measured once a file (the orbit's five are one).
            int measured = lengths.Measured;
            Assert.True(lengths.Has("music.orbit1") && lengths.Has("base/cutscene/intro/introx.mod"));
            Assert.False(lengths.Has("music.mainmenu") || lengths.Has("base/cutscene/intro/none.mod") || lengths.Has("base/ui/credits.txt"));
            Assert.Equal(measured, lengths.Measured);
            Assert.Equal(MusicLengths.Endless, lengths.Ticks("music.orbit1"));
            Assert.Equal(MusicLengths.Endless, lengths.Ticks("music.orbit3"));
            Assert.Equal(MusicLengths.Endless, lengths.Ticks("base/nav/orbit.mod"));
            Assert.Equal(measured + 1, lengths.Measured);
            Assert.Equal(MusicLengths.Endless, lengths.Ticks("base/cutscene/intro/introx.mod"));   // a slide show's file
            Assert.Equal(Ticks(modules.GetProperty("base/cutscene/ending/victory1.mod").GetProperty("eof").GetInt64()),
                lengths.Ticks("base/cutscene/ending/victory1.mod"));
            // None: the credits' and the main menu's music (in no base package), a file that isn't there.
            Assert.Null(lengths.Ticks("music.credits"));
            Assert.Null(lengths.Ticks("music.mainmenu"));
            Assert.Null(lengths.Ticks("base/cutscene/intro/none.mod"));
            return true;
        });
    }

    [MusicFact]
    public void TheThreeDoMusicsTracksAreTheirOggLengths()
    {
        TestAddons.WithMusic(package =>
        {
            var lengths = new MusicLengths(package);
            var credits = OggVorbis.ReadInfo(package.ReadFile(SoundData.Music(package, "music.credits")!.Path))!;
            Assert.Equal((long)Math.Ceiling(credits.Seconds * MusicDirector.OneSecond), lengths.Ticks("music.credits"));
            Assert.InRange(lengths.Ticks("music.credits")!.Value, 60 * MusicDirector.OneSecond, 20 * 60 * MusicDirector.OneSecond);
            Assert.Equal(3648, lengths.Ticks("music.redalert"));   // the base's still
            return true;
        });
    }
}
