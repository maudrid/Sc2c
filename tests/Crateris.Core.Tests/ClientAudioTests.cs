// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Audio;
using Crateris.Core.Combat;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The client's sound (stage 6c item 6): UQM's channel allocator
/// (sounds.c's PlaySound, StopSound), the music voices' fades
/// (stream.c's processMusicFade), the effects' half volume and places
/// (sfx.c's UpdateSoundPosition with OpenAL's inverse distance), and the
/// cues' routing: the battle's sounds on the channels by the bank's count,
/// every one stopped at a stop and the battle's end, the music director's
/// cues on the two voices, positional effects off by default and, when on,
/// following their elements; the sound banks from the content.
/// </summary>
[Trait("Topic", "audio")]
public class ClientAudioTests
{
    private static readonly SoundRef A = new("a", 0), B = new("b", 0), C = new("c", 0), D = new("d", 0), E = new("e", 0);

    // ------------------------------------------------------------ the channels

    [Fact]
    public void AGameSoundTakesTheFirstFreeGameChannelNeverTheMenus()
    {
        var ch = new EffectChannels();
        Assert.Equal(new[] { 1, 2, 3, 4 }, new[] { A, B, C, D }.Select(s => ch.Play(s, 0, 100)));
        Assert.True(Enumerable.Range(1, 4).All(c => ch.Playing(c, 50)));
        Assert.False(ch.Playing(EffectChannels.MenuChannel, 50));
        Assert.Equal(EffectChannels.MenuChannel, ch.PlayMenu(50, 10));
        Assert.True(ch.Playing(EffectChannels.MenuChannel, 59) && !ch.Playing(EffectChannels.MenuChannel, 60));
        Assert.False(ch.Playing(1, 100));   // played its 100 ticks
    }

    [Fact]
    public void ASoundGoesBackToTheChannelThatLastPlayedItEvenWithOthersFree()
    {
        var ch = new EffectChannels();
        Assert.Equal(1, ch.Play(A, 0, 1000));
        Assert.Equal(2, ch.Play(B, 0, 1000));
        // A again: its own channel, cutting itself off, though 3 and 4 are free.
        Assert.Equal(1, ch.Play(A, 10, 1000));
        // Its own channel even once it's over and another is free before it.
        var ch2 = new EffectChannels();
        ch2.Play(A, 0, 10);
        ch2.Play(B, 0, 10);
        Assert.Equal(2, ch2.Play(B, 100, 10));
        Assert.Equal(1, ch2.Play(C, 100, 10));   // the first not playing
    }

    [Fact]
    public void WithEveryChannelPlayingTheLeastRecentlyUsedIsTaken()
    {
        var ch = new EffectChannels();
        foreach (var s in new[] { A, B, C, D })
            ch.Play(s, 0, 1000);
        Assert.Equal(new[] { 1, 2, 3, 4 }, ch.LeastRecentlyUsed);
        // A played again (its own channel) becomes the most recently used: E cuts off B, the least.
        Assert.Equal(1, ch.Play(A, 10, 1000));
        Assert.Equal(new[] { 2, 3, 4, 1 }, ch.LeastRecentlyUsed);
        Assert.Equal(2, ch.Play(E, 20, 1000));
        Assert.Equal(new[] { 3, 4, 1, 2 }, ch.LeastRecentlyUsed);
        // B's channel now plays E: B is new to every channel, and takes the least recently used, 3 (C's).
        Assert.Equal(3, ch.Play(B, 30, 1000));
        // A channel come free is taken before the least recently used.
        var ch2 = new EffectChannels();
        ch2.Play(A, 0, 1000);
        ch2.Play(B, 0, 1000);
        ch2.Play(C, 0, 50);
        ch2.Play(D, 0, 1000);
        Assert.Equal(3, ch2.Play(E, 60, 1000));
    }

    [Fact]
    public void StopSoundStopsEveryChannelEachKeepingItsLastSound()
    {
        var ch = new EffectChannels();
        foreach (var s in new[] { A, B, C, D })
            ch.Play(s, 0, 1000);
        ch.PlayMenu(0, 1000);
        ch.StopAll();
        Assert.All(Enumerable.Range(0, EffectChannels.Count), c => Assert.False(ch.Playing(c, 1)));
        Assert.Equal(4, ch.Play(D, 2, 1000));   // still D's channel
        Assert.Equal(1, ch.Play(E, 2, 1000));   // the first free
    }

    // ------------------------------------------------------------ the fades

    [Fact]
    public void AFadeGoesFromWhereTheVolumeIsInProcessMusicFadesIntegerSteps()
    {
        var v = new VoiceVolume();
        Assert.Equal(MusicDirector.NormalVolume, v.At(0));
        v.Fade(1000, 0, 420);
        Assert.Equal(160, v.At(1000));
        Assert.Equal(160, v.At(1002));   // 160 + (-160 * 2) / 420: the division truncates
        Assert.Equal(159, v.At(1003));
        Assert.Equal(80, v.At(1210));
        Assert.Equal(0, v.At(1420));
        Assert.Equal(0, v.At(5000));
        Assert.Equal(160, v.At(900));    // before it started: where it started
        Assert.True(v.Fading(1419) && !v.Fading(1420));
        // A fade over a fade starts where the first had got to.
        v.Fade(1210, 160, 840);
        Assert.Equal(80, v.At(1210));
        Assert.Equal(120, v.At(1630));
        Assert.Equal(160, v.At(2050));
        // A volume set ends the fade at once; a fade over no time is a set.
        v.Fade(3000, 0, 840);
        v.Set(3100, 100);
        Assert.Equal(100, v.At(3500));
        v.Fade(4000, 30, 0);
        Assert.Equal(30, v.At(4000));
        Assert.False(v.Fading(4000));
        Assert.Equal(160 / 255f, VoiceVolume.Gain(160));
        Assert.Equal(1f, VoiceVolume.Gain(300));
    }

    // ------------------------------------------------------------ the effects' volume and place

    [Fact]
    public void AnEffectPlaysAtHalfVolumeAndPlacedByOpenAlsInverseDistanceAndConstantPowerPanning()
    {
        static void Ears(float left, float right, EffectMix mix)
        {
            Assert.Equal(left, mix.Left, 4);
            Assert.Equal(right, mix.Right, 4);
        }
        const float H = 127 / 255f;
        Assert.Equal(H, EffectMix.HalfVolume);
        Assert.Equal(new EffectMix(H, H), EffectMix.Centre);   // positional off: half volume in both ears (mixsdl's)
        Ears(H / MathF.Sqrt(2), H / MathF.Sqrt(2), EffectMix.Of(null));   // on, but not placed: at (0, 0, -1), as OpenAL pans it
        Assert.Equal(EffectMix.Of((0, -160)), EffectMix.Of(null));
        Assert.Equal((H, 0f), (EffectMix.Centre.Gain, EffectMix.Centre.Pan));
        // 160 display pixels is OpenAL's 1: half volume, all in the right ear.
        Ears(0, H, EffectMix.Of((160, 0)));
        // Straight ahead (or behind) twice as far: half as loud, each ear 1/sqrt 2 of it (constant power).
        float half = H / 2 / MathF.Sqrt(2);
        Ears(half, half, EffectMix.Of((0, 320)));
        Ears(half, half, EffectMix.Of((0, -320)));
        // (-0.6, 0.8), distance 1: the right ear's share asin (-0.6) / pi + 1/2, about 0.2952.
        float right = MathF.Asin(-0.6f) / MathF.PI + 0.5f;
        Ears(H * MathF.Sqrt(1 - right), H * MathF.Sqrt(right), EffectMix.Of((-96, 128)));
        Assert.Equal(0.4181f, EffectMix.Of((-96, 128)).Left, 3);
        Assert.Equal(0.2706f, EffectMix.Of((-96, 128)).Right, 3);
        // The ears' powers add up to the gain's at every bearing.
        foreach (var at in new[] { (13, 150), (-150, -40), (159, 1) })
        {
            var m = EffectMix.Of(at);
            float g = H / (MathF.Sqrt(at.Item1 * at.Item1 + at.Item2 * at.Item2) / 160);
            Assert.Equal(g * g, m.Left * m.Left + m.Right * m.Right, 4);
        }
        // Nearer than 0.5 is moved out to it: twice as loud, never past 1 in either ear.
        Ears(0, 2 * H, EffectMix.Of((40, 0)));
        Ears(2 * H / MathF.Sqrt(2), 2 * H / MathF.Sqrt(2), EffectMix.Of((0, 0)));
        Ears(0, 2 * H, EffectMix.Of((1, 0)));
        // Godot's panner (v (1 - p) left, v (1 + p) right) gives the ears back.
        foreach (var at in new[] { (160, 0), (-96, 128), (1, 0), (0, 0), (-3, 1) })
        {
            var m = EffectMix.Of(at);
            Assert.Equal(m.Left, m.Gain * (1 - m.Pan), 4);
            Assert.Equal(m.Right, m.Gain * (1 + m.Pan), 4);
            Assert.True(m.Gain * (1 + Math.Abs(m.Pan)) <= 1);
        }
    }

    // ------------------------------------------------------------ the routing

    private sealed class Banks : IEffectBanks
    {
        public Dictionary<string, int> Counts { get; } = new() { ["ship.melnorme.sounds"] = 2, [SoundRef.BattleBank] = 6, ["a"] = 1 };

        public int? Count(string bank) => Counts.TryGetValue(bank, out int n) ? n : null;

        public long Ticks(SoundRef sound) => 500;
    }

    private sealed class Tracks : IMusicTracks
    {
        public bool Has(string track) => track != "music.none";

        public long? Ticks(string track) => track switch
        {
            "music.redalert" => 3648,
            "ship.vux.ditty" => 3000,
            "music.none" => null,
            _ => MusicLengths.Endless,
        };
    }

    private sealed class Output : IAudioOutput
    {
        public List<string> Calls { get; } = new();

        public void PlayMusic(MusicVoice voice, string track, bool loop) => Calls.Add($"{voice} play {track}{(loop ? " looping" : "")}");
        public void StopMusic(MusicVoice voice) => Calls.Add($"{voice} stop");
        public void PauseMusic(MusicVoice voice) => Calls.Add($"{voice} pause");
        public void ResumeMusic(MusicVoice voice) => Calls.Add($"{voice} resume");
        public void MusicGain(MusicVoice voice, float gain) => Calls.Add($"{voice} gain {gain * 255:0}");
        public void Volumes(AudioVolumes volumes) => Calls.Add($"volumes {volumes}");
        public void PlayEffect(int channel, SoundRef sound, EffectMix mix) => Calls.Add($"effect {channel} {sound} {mix.Gain:0.###} {mix.Pan:0.###}");
        public void MoveEffect(int channel, EffectMix mix) => Calls.Add($"move {channel} {mix.Gain:0.###} {mix.Pan:0.###}");
        public void StopEffect(int channel) => Calls.Add($"stop {channel}");
        public void PlaySpeech(SpeechStream speech, int run, long at) => Calls.Add($"speech play {string.Join(",", speech.Pieces.Select(p => p.Clip.Name))} run {run} at {at}");
        public void StopSpeech() => Calls.Add("speech stop");
        public void PauseSpeech() => Calls.Add("speech pause");
        public void ResumeSpeech() => Calls.Add("speech resume");

        public List<string> Take()
        {
            var taken = Calls.ToList();
            Calls.Clear();
            return taken;
        }
    }

    private static SoundCue Sound(SoundRef s, int element = 0, long frame = 1, bool atOnce = false) =>
        new(SoundCueKind.Sound, 1, frame, new BattleSoundSnapshot(s, element, 100, 100), atOnce);

    private static readonly MusicScene InBattle = new(MusicPlace.Battle, MusicDirector.BattleKey(1));

    [Fact]
    public void ABattleSoundPlaysOnAChannelItsIndexTakenRoundItsBanksCount()
    {
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output);
        Assert.False(audio.Positional);   // rule 19: off by default
        // The Melnorme's third and fourth sounds of a two-sound bank play its first and second (reading (iy)).
        audio.Hear(0, Sound(new SoundRef("ship.melnorme.sounds", 2), element: 5), (40, 0));
        audio.Hear(0, Sound(new SoundRef("ship.melnorme.sounds", 3)));
        audio.Hear(0, Sound(new SoundRef(SoundRef.BattleBank, 7)));
        // A bank the content hasn't got plays nothing, taking no channel.
        audio.Hear(0, Sound(new SoundRef("ship.none.sounds", 0)));
        Assert.Equal(new[]
        {
            "effect 1 ship.melnorme.sounds 0 0.498 0",   // not positional: half volume, centred, its place unused
            "effect 2 ship.melnorme.sounds 1 0.498 0",
            "effect 3 sounds.battle 1 0.498 0",
        }, output.Take());
        Assert.Equal(3, audio.Log.Effects);
        Assert.Equal(0, audio.Log.PlacedEffects);
        // The same sound again (by its index taken round) goes back to its channel.
        audio.Hear(10, Sound(new SoundRef("ship.melnorme.sounds", 0)));
        Assert.Equal(new[] { "effect 1 ship.melnorme.sounds 0 0.498 0" }, output.Take());
    }

    [Fact]
    public void AStopAndTheBattlesEndStopEveryEffect()
    {
        foreach (var kind in new[] { SoundCueKind.Stop, SoundCueKind.BattleOver })
        {
            var output = new Output();
            var audio = new ClientAudio(new Tracks(), new Banks(), output);
            audio.Frame(0, InBattle);
            audio.Hear(0, Sound(A));
            audio.Hear(0, Sound(new SoundRef(SoundRef.BattleBank, 0)));
            output.Take();
            audio.Hear(10, new SoundCue(kind, 1, 2));
            Assert.All(Enumerable.Range(0, EffectChannels.Count), c => Assert.False(audio.Channels.Playing(c, 10)));
            Assert.Equal(Enumerable.Range(0, EffectChannels.Count).Select(c => $"stop {c}"), output.Take());
            Assert.Equal(1, audio.Log.Stops);
            audio.Frame(20, InBattle);
            // The battle's end stops its music too (the director's); a stop leaves it playing.
            Assert.Equal(kind == SoundCueKind.BattleOver ? new[] { "Music stop" } : Array.Empty<string>(),
                output.Take().Where(c => c.StartsWith("Music")).Where(c => !c.Contains("gain")));
            Assert.Equal(kind == SoundCueKind.BattleOver ? null : MusicDirector.BattleMusic, audio.Music.Playing);
        }
    }

    [Fact]
    public void TheBattleMusicLoopsOnTheMusicVoiceAndADittyPlaysOnItsOwnOverItLowered()
    {
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output);
        audio.Frame(0, InBattle);
        Assert.Equal(new[] { "Music play music.battle looping", "Music gain 160", "Ditty gain 160" }, output.Take());
        audio.Hear(100, new SoundCue(SoundCueKind.Ditty, 1, 5, Ditty: "ship.vux.ditty"));
        audio.Frame(100, InBattle);
        Assert.Equal(new[] { "Ditty play ship.vux.ditty", "Music gain 80" }, output.Take());
        // The ditty's 3,000 ticks over (at 3,100), the battle music comes back up over a second from then, not from the
        // first frame after it (210 ticks later: a quarter of the way up already).
        audio.Frame(3100 + 210, InBattle);
        Assert.Equal(new[] { "Music gain 100" }, output.Take());
        audio.Frame(3100 + 420, InBattle);
        Assert.Equal(new[] { "Music gain 120" }, output.Take());
        Assert.Equal(120, audio.VolumeAt(MusicVoice.Music, 3100 + 420));
        audio.Frame(3100 + 840, InBattle);
        Assert.Equal(new[] { "Music gain 160" }, output.Take());
        Assert.Null(audio.Music.DittyPlaying);
    }

    [Fact]
    public void AFadeIsPlayedFromTheCuesTimeNotTheFramesAfterIt()
    {
        // The save screen's half-second fade: the voice's gain follows it from the frame it opened, then the pause.
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output);
        var system = new MusicScene(MusicPlace.System, "82");
        audio.Frame(0, system);
        output.Take();
        audio.Frame(1000, system with { SaveScreen = true });
        Assert.Empty(output.Take().Where(c => c.Contains("gain")));
        audio.Frame(1210, system with { SaveScreen = true });
        Assert.Equal(new[] { "Music gain 80" }, output.Take());
        audio.Frame(1421, system with { SaveScreen = true });
        Assert.Equal(new[] { "Music pause", "Music gain 160" }, output.Take());
        audio.Frame(2000, system);
        Assert.Equal(new[] { "Music resume" }, output.Take());
    }

    [Fact]
    public void TheRedAlertHoldsTheEncounterScreenAndPlaysOnceOnTheMusicVoice()
    {
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output);
        var meeting = new MusicScene(MusicPlace.Encounter, "7", Alert: true);
        audio.Frame(0, meeting);
        Assert.Equal("Music play music.redalert", output.Take()[0]);
        Assert.True(audio.HoldsEncounter(3647));
        audio.Frame(3648, meeting);
        Assert.False(audio.HoldsEncounter(3648));
        Assert.Equal(new[] { "Music stop" }, output.Take());
        Assert.Equal(new[] { "music.redalert" }, audio.Log.MusicTracks);
    }

    [Fact]
    public void ANewGameForgetsTheLastGamesMeetingsAndBattlesAndStopsItsSound()
    {
        // One client's sound for the whole program; every game numbers its meetings and battles from 1 again.
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output);
        var meeting = new MusicScene(MusicPlace.Encounter, "1", Alert: true);
        var hyperspace = new MusicScene(MusicPlace.Hyperspace, "h");
        audio.Frame(0, meeting);
        Assert.True(audio.HoldsEncounter(10));
        audio.Frame(5000, hyperspace);
        audio.Frame(5100, meeting);   // the same meeting's screen again in this game: no second alert
        Assert.False(audio.HoldsEncounter(5100));
        audio.Frame(5200, InBattle);
        audio.Hear(5300, new SoundCue(SoundCueKind.Ditty, 1, 5, Ditty: "ship.vux.ditty"));
        audio.Hear(5300, Sound(A));
        audio.Hear(5300, new SoundCue(SoundCueKind.BattleOver, 1, 6));
        audio.Frame(5300, InBattle);
        output.Take();
        // The game ends with the ditty playing on, an effect too: both stopped, the music too.
        audio.Hear(5310, Sound(A));
        audio.NewGame(5320);
        Assert.Equal(new[] { "stop 0", "stop 1", "stop 2", "stop 3", "stop 4", "Ditty stop" },
            output.Take().Where(c => c.StartsWith("stop") || c.StartsWith("Ditty") || c.StartsWith("Music")));
        Assert.Null(audio.Music.DittyPlaying);
        Assert.Null(audio.Music.Playing);
        // The next game: its meeting 1 alerts and holds, its battle 1 plays its music.
        audio.Frame(6000, MusicScene.Silence);
        audio.Frame(6100, hyperspace);
        audio.Frame(6200, meeting);
        Assert.True(audio.HoldsEncounter(6210));
        audio.Frame(10000, InBattle);
        Assert.Equal(MusicDirector.BattleMusic, audio.Music.Playing);
        Assert.Equal(MusicDirector.NormalVolume, audio.VolumeAt(MusicVoice.Music, 10000));
    }

    [Fact]
    public void AGameEndedUnderTheMainMenuLeavesTheMenusMusicPlaying()
    {
        // A join that failed under the join screen: the menu stayed up, its music carrying on.
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output);
        var menu = new MusicScene(MusicPlace.MainMenu);
        audio.Frame(0, menu);
        Assert.Equal("music.mainmenu", audio.Music.Playing);
        output.Take();
        audio.NewGame(1000);
        audio.Frame(1010, menu);
        Assert.DoesNotContain(output.Take(), c => c.StartsWith("Music"));
        Assert.Equal("music.mainmenu", audio.Music.Playing);
    }

    [Fact]
    public void AGameEndedAsTheCreditsFadeWithNothingPlayingLeavesTheMusicAtItsVolume()
    {
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output);
        audio.Frame(0, new MusicScene(MusicPlace.Credits));
        audio.Music.CreditsCall(9000, "fade", "black");   // no credits music on the voice: faded all the same
        audio.Frame(9100, new MusicScene(MusicPlace.Credits));
        audio.NewGame(9100);   // before the credits' "over" at 9421, which sets it back
        Assert.Equal(MusicDirector.NormalVolume, audio.VolumeAt(MusicVoice.Music, 9100));
        audio.Frame(9200, new MusicScene(MusicPlace.Hyperspace, "h"));
        Assert.Equal(MusicDirector.NormalVolume, audio.VolumeAt(MusicVoice.Music, 10000));
    }

    [Fact]
    public void WhileTheRedAlertHoldsTheEncounterScreenItsKeysAreNotTaken()
    {
        var session = new PlayerSession(SystemGroupTests.Systems.Value, null, "h", 32);
        var log = new List<string>();
        session.Logged += log.Add;
        session.Observe(new WorldSnapshot(1, 2155, 2, 17, new[]
        {
            new ShipSnapshot("h", "h", true, ShipKind.Flagship, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, Activity.Talk),
        }));
        session.ShowMeeting(new MeetingView(1, MeetingStep.Encounter, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) }));
        session.EncounterHeld = true;
        session.PressMenu(MenuKey.Down);
        session.PressMenu(MenuKey.Select);
        Assert.Equal(EncounterEntry.Hail, session.EncounterCursor);
        Assert.Null(session.TakeEncounterChoice());
        Assert.Contains("Encounter: Select while the red alert holds the screen, not taken", log);
        session.EncounterHeld = false;
        session.PressMenu(MenuKey.Down);
        session.PressMenu(MenuKey.Select);
        Assert.Equal((1, EncounterAction.Attack), session.TakeEncounterChoice());
    }

    [Fact]
    public void PositionalEffectsArePlacedAndFollowTheirElementStayingWhereTheyWereWhileItIsntThere()
    {
        var output = new Output();
        var audio = new ClientAudio(new Tracks(), new Banks(), output) { Positional = true };
        var places = new Dictionary<int, (int X, int Y)> { [5] = (160, 0) };
        (int X, int Y)? PlaceOf(int id) => places.TryGetValue(id, out var p) ? p : null;
        audio.Frame(0, MusicScene.Silence);
        output.Take();   // the voices' first gains
        audio.Hear(0, Sound(A, element: 5), (160, 0));
        audio.Hear(0, Sound(new SoundRef(SoundRef.BattleBank, 0)), null);   // not placed: straight ahead at distance 1
        Assert.Equal(new[] { "effect 1 a 0 0.249 1", "effect 2 sounds.battle 0 0.352 0" }, output.Take());
        Assert.Equal(1, audio.Log.PlacedEffects);
        audio.Frame(10, MusicScene.Silence, PlaceOf);
        Assert.Empty(output.Take());   // where it was
        places[5] = (0, -320);
        audio.Frame(20, MusicScene.Silence, PlaceOf);
        Assert.Equal(new[] { "move 1 0.176 0" }, output.Take());
        // Gone (dead, out of view, cloaked): it stays where it was.
        places.Remove(5);
        audio.Frame(30, MusicScene.Silence, PlaceOf);
        Assert.Empty(output.Take());
        // Back again: followed again.
        places[5] = (-160, 0);
        audio.Frame(40, MusicScene.Silence, PlaceOf);
        Assert.Equal(new[] { "move 1 0.249 -1" }, output.Take());
        Assert.Equal(2, audio.Log.Moves);
        // Over (its 500 ticks), or stopped: no longer followed.
        places[5] = (160, 0);
        audio.Frame(600, MusicScene.Silence, PlaceOf);
        Assert.Empty(output.Take());
        audio.Hear(700, Sound(A, element: 5), (160, 0));
        audio.Hear(700, new SoundCue(SoundCueKind.Stop, 1, 3));
        output.Take();
        places[5] = (0, 160);
        audio.Frame(710, MusicScene.Silence, PlaceOf);
        Assert.Empty(output.Take());
        // Off: a place given is ignored and nothing follows.
        audio.Positional = false;
        audio.Hear(800, Sound(A, element: 5), (160, 0));
        audio.Frame(810, MusicScene.Silence, PlaceOf);
        Assert.Equal(new[] { "effect 1 a 0 0.498 0" }, output.Take());
    }

    [Fact]
    public void ASoundsPlaceIsTheCuesFrameViewAndAnElementsTheLastFrameDrawn()
    {
        // The player's view of frame 10 (one camera) and 11 (another): a cue played at once in frame 11 is placed by
        // frame 10's view, a flushed one by 11's; an element followed is placed by the last frame drawn.
        var cam10 = new BattleCamera(2, 0, 0, 256, 2000, 1500, false);
        var cam11 = new BattleCamera(2, 0, 0, 512, 1000, 1000, false);
        BattleSnapshot At(int frame, BattleCamera camera) =>
            new(1, 8192, 7680, new BattleShipStatus("ilwrath", 22, 22, 16, 16), 5000, 4000,
                new[] { new BattleFighterSnapshot("me", new BattleShipStatus("sis_ship", 20, 20, 10, 10), 4000, 4000, true) },
                new[] { new BattleElementSnapshot(PrimType.Stamp, 4000, 4000, 0, 0, "ship.sis_ship.big", 0, 0, 3) },
                camera with { Frame = frame });
        (int X, int Y) Pan(BattleCamera c, int x, int y) =>
            (c.Display(x, c.OrgX) - (Uqm.Units.SpaceWidth >> 1), c.Display(y, c.OrgY) - (Uqm.Units.SpaceHeight >> 1));
        var view = new BattleView();
        Assert.Null(view.ElementPlace(At(10, cam10).Elements[0], 8192, 7680));
        view.Follow(At(10, cam10), "me");
        view.Follow(At(11, cam11), "me");
        var shot = new BattleSoundSnapshot(A, 3, 2100, 1600);
        Assert.Equal(Pan(cam10, 2100, 1600), view.SoundPlace(new SoundCue(SoundCueKind.Sound, 1, 11, shot, AtOnce: true), 8192, 7680));
        Assert.Equal(Pan(cam11, 2100, 1600), view.SoundPlace(new SoundCue(SoundCueKind.Sound, 1, 11, shot), 8192, 7680));
        Assert.Equal(Pan(cam11, 4000, 4000), view.ElementPlace(At(11, cam11).Elements[0], 8192, 7680));
    }

    [ContentFact]
    public void TheSoundBanksAreTheContentsAndASoundsLengthItsFrames()
    {
        TestContent.With(package =>
        {
            var banks = new SoundBanks(package);
            Assert.Equal(6, banks.Count(SoundRef.BattleBank));
            Assert.Equal(2, banks.Count("ship.melnorme.sounds"));
            Assert.Null(banks.Count("ship.none.sounds"));
            var wav = banks.Sound(new SoundRef(SoundRef.BattleBank, 1))!;
            Assert.Equal(((long)wav.Frames * 840 + wav.Frequency - 1) / wav.Frequency, banks.Ticks(new SoundRef(SoundRef.BattleBank, 1)));
            Assert.True(banks.Ticks(new SoundRef(SoundRef.BattleBank, 1)) > 0);
            Assert.Null(banks.Sound(new SoundRef(SoundRef.BattleBank, 6)));
            Assert.Same(banks.Bank(SoundRef.BattleBank), banks.Bank(SoundRef.BattleBank));   // loaded once
            // Through the client's sound: the Melnorme's fourth sound plays its second.
            var output = new Output();
            var audio = new ClientAudio(new MusicLengths(package), banks, output);
            audio.Hear(0, Sound(new SoundRef("ship.melnorme.sounds", 3)));
            Assert.Equal(new[] { "effect 1 ship.melnorme.sounds 1 0.498 0" }, output.Take());
            Assert.Equal(banks.Ticks(new SoundRef("ship.melnorme.sounds", 1)) > 1, audio.Channels.Playing(1, 1));
            return true;
        });
    }

    // ------------------------------------------------------------ the generators

    /// <summary>
    /// Godot's playback of a generator doesn't hold the generator, so one let go of while the audio thread still
    /// mixes it hangs the game (AudioBackend.Generator's summary). So the game's code names the type nowhere but in
    /// that method, which gives the one the audio server keeps, or makes one and has it kept.
    /// </summary>
    [Fact]
    public void AGeneratorIsMadeOnlyWhereItsKept()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "tests", "topics.json")))
            root = root.Parent;
        var named = Directory.EnumerateFiles(Path.Combine(root!.FullName, "game", "scripts"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => File.ReadLines(f).Select(l => l.Trim())
                .Where(l => !l.StartsWith("//", StringComparison.Ordinal)
                    && System.Text.RegularExpressions.Regex.IsMatch(l, @"\bAudioStreamGenerator\b|\bserver\.SetMeta\b"))
                .Select(l => $"{Path.GetFileName(f)}: {l}"));
        Assert.Equal(new[]
        {
            "AudioBackend.cs: internal static AudioStreamGenerator Generator(int rate)",
            "AudioBackend.cs: return (AudioStreamGenerator)server.GetMeta(key);",
            "AudioBackend.cs: var generator = new AudioStreamGenerator { MixRate = rate, BufferLength = BufferSeconds };",
            "AudioBackend.cs: server.SetMeta(key, generator);",
        }, named);
    }
}
