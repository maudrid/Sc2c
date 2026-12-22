// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Audio;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Planetside;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The sound options' effects (stage 6c item 9), as the logging backend and
/// an output hear them: Setup's volumes and positional effects taken up as
/// it's left (<see cref="ClientAudio.Use"/>); the in-game Settings' Sound
/// and Music through the player's own cues (settings.c's ToggleSoundEffect
/// and ToggleMusic), Music off leaving nothing to wait for (no red alert's
/// hold, no ditty) and coming back with the screen's music from the top; the
/// 3DO music's and speech's add-ons loaded or not, as the settings have it.
/// </summary>
[Trait("Topic", "audio")]
public class SoundOptionsTests
{
    private sealed class Banks : IEffectBanks
    {
        public int? Count(string bank) => bank switch { ClientAudio.MenuBank => 4, ClientAudio.LanderBank => 13, SoundRef.BattleBank => 6, _ => null };

        public long Ticks(SoundRef sound) => 100;
    }

    private sealed class Tracks : IMusicTracks
    {
        public bool Has(string track) => true;

        public long? Ticks(string track) => track switch
        {
            MusicDirector.RedAlertMusic => 3648,
            "ship.vux.ditty" => 3000,
            _ => MusicLengths.Endless,
        };
    }

    private sealed class Output : IAudioOutput
    {
        private readonly List<string> _calls = new();

        public void PlayMusic(MusicVoice voice, string track, bool loop) => _calls.Add($"{voice} play {track}");
        public void StopMusic(MusicVoice voice) => _calls.Add($"{voice} stop");
        public void PauseMusic(MusicVoice voice) => _calls.Add($"{voice} pause");
        public void ResumeMusic(MusicVoice voice) => _calls.Add($"{voice} resume");
        public void MusicGain(MusicVoice voice, float gain) { }
        public void Volumes(AudioVolumes volumes) => _calls.Add($"volumes {volumes}");
        public void PlayEffect(int channel, SoundRef sound, EffectMix mix) => _calls.Add($"effect {channel} {sound} pan {mix.Pan:0.##}");
        public void MoveEffect(int channel, EffectMix mix) => _calls.Add($"move {channel}");
        public void StopEffect(int channel) => _calls.Add($"stop {channel}");
        public void PlaySpeech(SpeechStream speech, int run, long at) { }
        public void StopSpeech() { }
        public void PauseSpeech() { }
        public void ResumeSpeech() { }

        public string[] Take()
        {
            var taken = _calls.ToArray();
            _calls.Clear();
            return taken;
        }
    }

    private readonly Output _output = new();
    private readonly ClientAudio _audio;

    public SoundOptionsTests() => _audio = new ClientAudio(new Tracks(), new Banks(), _output);

    private static readonly MusicScene Hyperspace = new(MusicPlace.Hyperspace), InBattle = new(MusicPlace.Battle, MusicDirector.BattleKey(1));

    private static SoundCue Shot => new(SoundCueKind.Sound, 1, 1, new BattleSoundSnapshot(new SoundRef(SoundRef.BattleBank, 1), 5, 0, 0));

    private static SoundCue Ditty => new(SoundCueKind.Ditty, 1, 5, Ditty: "ship.vux.ditty");

    private void MusicTo(long now, bool on) => _audio.Hear(now, new SoundCue(SoundCueKind.MusicSwitch, On: on));

    // ------------------------------------------------------------ Setup's

    [Fact]
    public void TheVolumesAreTakenUpAtOnceOnlyWhenTheyChange()
    {
        Assert.Equal(AudioVolumes.Full, _audio.Volumes);
        _audio.Use(0, new ClientSettings(), false);
        Assert.Empty(_output.Take());   // the defaults: nothing to do
        Assert.Empty(_audio.Log.Lines);
        var settings = new ClientSettings { MusicVolume = 50, EffectsVolume = 0, SpeechVolume = 75 };
        _audio.Use(10, settings, false);
        _audio.Use(20, settings with { Port = 30000 }, false);
        Assert.Equal(new[] { "volumes music 50%, effects 0%, speech 75%" }, _output.Take());
        Assert.Equal(new[] { "10 volumes music 50%, effects 0%, speech 75%" }, _audio.Log.Lines);
        Assert.Equal(new AudioVolumes(50, 0, 75), _audio.Volumes);
        Assert.Equal(new[] { 0f, 0.5f, 1f, 1f }, new[] { 0, 50, 100, 120 }.Select(AudioVolumes.Gain));
    }

    [Fact]
    public void PositionalEffectsComeWithTheNextSound()
    {
        _audio.Hear(0, Shot, (160, 0));
        _audio.Use(500, new ClientSettings { PositionalSound = true }, true);
        Assert.True(_audio.Positional);
        _audio.Hear(1000, Shot, (160, 0));
        _audio.Use(1500, new ClientSettings(), false);
        _audio.Hear(2000, Shot, (160, 0));
        Assert.Equal(new[] { "effect 1 sounds.battle 1 pan 0", "effect 1 sounds.battle 1 pan 1", "effect 1 sounds.battle 1 pan 0" }, _output.Take());
        Assert.Equal(1, _audio.Log.PlacedEffects);
    }

    [Fact]
    public void TheSettingsSoundAndMusicOffHoldFromTheProgramsStart()
    {
        _audio.Use(0, new ClientSettings { SoundOn = false, MusicOn = false }, false);
        Assert.Equal((false, false), (_audio.SoundOn, _audio.Music.MusicOn));
        _audio.Frame(10, Hyperspace);
        _audio.Hear(10, Shot);
        Assert.Empty(_output.Take());
        Assert.Equal((0, 1), (_audio.Log.Effects, _audio.Log.EffectsOff));
    }

    // ------------------------------------------------------------ the in-game Sound

    [Fact]
    public void SoundOffSilencesEveryEffectNotTheMusicAndAPlayingOnePlaysOut()
    {
        _audio.Frame(0, Hyperspace);
        _audio.Hear(0, Shot);
        _output.Take();
        _audio.Hear(10, new SoundCue(SoundCueKind.SoundSwitch, On: false));
        Assert.True(_audio.Channels.Playing(1, 50));   // ToggleSoundEffect stops nothing
        foreach (var cue in new[]
                 {
                     Shot, new SoundCue(SoundCueKind.Menu, Menu: MenuSound.Failure), new SoundCue(SoundCueKind.ReportClick),
                     new SoundCue(SoundCueKind.Lander, Frame: 1, Lander: LanderSound.Full),
                 })
            _audio.Hear(20, cue);
        _audio.Frame(20, new MusicScene(MusicPlace.System, "82"));
        Assert.Equal(new[] { "Music stop", "Music play music.space" }, _output.Take());
        Assert.Equal((1, 4), (_audio.Log.Effects, _audio.Log.EffectsOff));
        Assert.True(_audio.Log.MenuSounds.Count == 0 && _audio.Log.LanderSounds.Count == 0 && _audio.Log.ReportClicks == 0);
        _audio.Hear(30, new SoundCue(SoundCueKind.SoundSwitch, On: true));
        _audio.Hear(30, new SoundCue(SoundCueKind.Menu, Menu: MenuSound.Move));
        Assert.Equal(new[] { "effect 0 sounds.menu 0 pan 0" }, _output.Take());
    }

    [Fact]
    public void TheSettingsOwnKeysTurnThemTheKeysSoundHeardAsSoundGoesOffNotAsItComesOn()
    {
        var me = new PlayerSession(SystemGroupTests.Systems.Value, null, "g", 32);
        me.Observe(new WorldSnapshot(1, 2155, 2, 17, new[]
        {
            new ShipSnapshot("g", "g", false, ShipKind.Escort, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, Activity.Hyperspace),
        }));
        string[] Press(params MenuKey[] keys)
        {
            foreach (var key in keys)
                me.PressMenu(key);
            foreach (var cue in me.Heard.Take())
                _audio.Hear(1000, cue);
            return _output.Take();
        }
        _audio.Frame(0, Hyperspace);
        Press(MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.Equal(SettingsItem.Sound, me.Settings!.Selected);
        const string success = "effect 0 sounds.menu 1 pan 0", move = "effect 0 sounds.menu 0 pan 0";
        Assert.Equal(new[] { success }, Press(MenuKey.Select));   // DoInput sounds the key, then DoSettings turns it off
        Assert.False(_audio.SoundOn);
        Assert.Empty(Press(MenuKey.Down, MenuKey.Up));
        Assert.Empty(Press(MenuKey.Select));
        Assert.True(_audio.SoundOn);
        Assert.Equal(new[] { move, success, "Music stop" }, Press(MenuKey.Down, MenuKey.Select));
        Assert.Equal(new[] { success, "Music play music.hyperspace" }, Press(MenuKey.Select));
        Assert.True(_audio.Music.MusicOn && me.MusicOn && me.SoundOn);
    }

    // ------------------------------------------------------------ the in-game Music

    [Fact]
    public void MusicOffStopsItAndOnStartsTheScreensOwnFromTheTop()
    {
        _audio.Frame(0, Hyperspace);
        MusicTo(10, false);
        MusicTo(11, false);   // already off: nothing more
        Assert.Equal(new[] { "Music play music.hyperspace", "Music stop" }, _output.Take());
        Assert.Null(_audio.Music.Playing);
        // Screens come and go in silence; on again, the one shown now.
        _audio.Frame(20, new MusicScene(MusicPlace.System, "82"));
        _audio.Frame(30, new MusicScene(MusicPlace.Orbit, "82:3", PlanetType: 1));
        Assert.Empty(_output.Take());
        MusicTo(40, true);
        Assert.Equal(new[] { "Music play music.orbit2" }, _output.Take());
        // On a screen with none of its own, none.
        MusicTo(50, false);
        _audio.Frame(60, MusicScene.Silence);
        _output.Take();
        MusicTo(70, true);
        Assert.Empty(_output.Take());
        // The next screen's as ever.
        _audio.Frame(80, Hyperspace);
        Assert.Equal(new[] { "Music play music.hyperspace" }, _output.Take());
    }

    [Fact]
    public void WithMusicOffTheRedAlertHoldsNothingAndIsNotPlayedLate()
    {
        var meeting = new MusicScene(MusicPlace.Encounter, "7", Alert: true);
        MusicTo(0, false);
        _audio.Frame(10, meeting);
        Assert.False(_audio.HoldsEncounter(10));   // WaitForSoundEnd: nothing plays
        MusicTo(20, true);
        _audio.Frame(30, meeting);
        Assert.False(_audio.HoldsEncounter(30));
        Assert.Empty(_output.Take());
        // Turned off while it plays: the hold ends with it.
        _audio.Frame(40, meeting with { Key = "8" });
        Assert.True(_audio.HoldsEncounter(50));
        MusicTo(50, false);
        Assert.False(_audio.HoldsEncounter(50));
        Assert.Equal(new[] { "Music play music.redalert", "Music stop" }, _output.Take());
    }

    [Fact]
    public void ADittyStopsWithTheMusicAndTheScreensMusicWaitsForItNoLonger()
    {
        _audio.Frame(0, InBattle);
        _audio.Hear(100, Ditty);
        _audio.Hear(150, new SoundCue(SoundCueKind.BattleOver, 1, 6));
        _audio.Frame(200, Hyperspace);   // the ditty plays on over it, its music waiting
        Assert.True(_audio.Music.DittyPlayedOn);
        _output.Take();
        MusicTo(300, false);
        Assert.Equal(new[] { "Ditty stop" }, _output.Take());
        Assert.Null(_audio.Music.DittyPlaying);
        MusicTo(400, true);
        Assert.Equal(new[] { "Music play music.hyperspace" }, _output.Take());
        _audio.Frame(4000, Hyperspace);   // the stopped ditty's end does nothing
        Assert.Empty(_output.Take());
        // Off, a battle's ditty isn't heard, and lowers nothing.
        MusicTo(4100, false);
        _audio.Frame(4200, InBattle);
        _audio.Hear(4300, Ditty);
        _output.Take();
        MusicTo(4400, true);
        Assert.Equal(new[] { "Music play music.battle" }, _output.Take());
        Assert.Equal(MusicDirector.NormalVolume, _audio.VolumeAt(MusicVoice.Music, 4400));
        // The battle over but still shown: on again, its music stays stopped.
        _audio.Hear(4500, new SoundCue(SoundCueKind.BattleOver, 1, 9));
        MusicTo(4600, false);
        MusicTo(4700, true);
        Assert.Equal(new[] { "Music stop" }, _output.Take().Where(c => c.StartsWith("Music")));
    }

    [Fact]
    public void MusicTurnedOnUnderTheSaveScreenStartsAsItCloses()
    {
        _audio.Frame(0, Hyperspace);
        _audio.Frame(10, Hyperspace with { SaveScreen = true });
        _audio.Frame(1000, Hyperspace with { SaveScreen = true });
        _output.Take();
        MusicTo(1010, false);
        MusicTo(1020, true);
        Assert.Equal(new[] { "Music stop" }, _output.Take());
        _audio.Frame(1100, Hyperspace);
        Assert.Equal(new[] { "Music play music.hyperspace" }, _output.Take());
    }

    // ------------------------------------------------------------ the add-ons

    [MusicFact]
    public void The3doMusicOffLeavesItsAddonUnloadedTheOriginalMusicPlaying()
    {
        foreach (bool on in new[] { true, false })
        {
            // As the game loads the music: by itself, the voices after.
            using var content = ContentPackage.Open(TestContent.Package);
            Assert.Equal(new AddonsLoaded(on, false), content.LoadAddons(new AddonOptions(TestAddons.MusicPath, on, null, false)));
            Assert.Equal(on ? SoundFileFormat.Ogg : SoundFileFormat.Mod, SoundData.Music(content, MusicDirector.BattleMusic)!.Format);
        }
    }

    [VoiceFact]
    public void SpeechOffLeavesTheVoicesUnloadedTheMusicLoadedBeforeThem()
    {
        foreach (bool on in new[] { true, false })
        {
            using var content = ContentPackage.Open(TestContent.Package);
            content.LoadAddons(new AddonOptions(TestAddons.MusicPath, true, null, false));   // where it's here too
            Assert.Equal(new AddonsLoaded(false, on), content.LoadAddons(new AddonOptions(null, false, TestAddons.VoicePath, on)));
        }
    }
}
