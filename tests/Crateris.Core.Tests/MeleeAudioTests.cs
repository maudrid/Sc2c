// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Audio;
using Crateris.Core.Combat;
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// What a melee sounds like on its host's computer (stage 6d item 7), from
/// the keys to the logging backend: the menus' sounds, waited for as UQM
/// waits, the battle's, its ditty, and the music.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleeAudioTests
{
    private const int Bottom = MeleeBattle.Bottom, Top = MeleeBattle.Top;

    private sealed class Banks : IEffectBanks
    {
        public int? Count(string bank) => bank == ClientAudio.MenuBank ? 4 : 20;

        public long Ticks(SoundRef sound) => sound.Bank == ClientAudio.MenuBank ? 600 : 300;
    }

    private sealed class Tracks : IMusicTracks
    {
        public bool Has(string track) => true;

        public long? Ticks(string track) => track.EndsWith("ditty", StringComparison.Ordinal) ? 5000 : MusicLengths.Endless;
    }

    private readonly ClientAudio _audio = new(new Tracks(), new Banks());
    private readonly SoundCueTally _tally = new();
    private readonly MeleeHost _m;
    private readonly MeleeAudio _sound;

    public MeleeAudioTests()
    {
        _m = new MeleeHost(new MeleeSetupScreen(new MeleeSetup(
                new MeleeSide(MeleeControl.Standard, MeleeTeam.Of("Tops", new[] { MeleeShip.Vux })),
                new MeleeSide(MeleeControl.Human, MeleeTeam.Of("Bottoms", new[] { MeleeShip.Syreen, MeleeShip.Orz }))),
            MeleeSetupScreenTests.Prebuilt, null, null, null, 0), WorldBattleTests.Kit(), () => 77);
        // The clock's the melee's own.
        _sound = new MeleeAudio(_m, _audio, () => _m.Now, _tally);
        _m.Advance(0);
    }

    private void Until(Func<bool> done, MeleeScript? script = null, int limit = 4000)
    {
        for (int frames = 0; !done(); ++frames)
        {
            Assert.True(frames < limit, $"not there in {limit} frames: {_m.Phase}, {_m.Pick?.State}");
            script?.Next(_m);
            _m.Advance(MeleeHost.FrameTicks);
            _sound.Frame();
        }
    }

    private void Play(string keys)
    {
        var script = MeleeScript.Parse(keys);
        Until(() => script.Done, script);
        script.Next(_m);
    }

    private IEnumerable<string> Heard(string what) => _audio.Log.Lines.Where(l => l.Contains(what, StringComparison.Ordinal));

    private void Kill(int side)
    {
        var ship = _m.Battle!.Sides[side].Flying!.Ship;
        ship.RaceDesc!.CrewLevel = 0;
        ship.Ship!.LifeSpan = 0;
        ship.Ship.StateFlags |= ElementFlags.NonSolid;
    }

    [Fact]
    public void AMeleeSoundsFromTheSetupScreenToTheGameOverAndBack()
    {
        Play("none:20,down,none:20,up,none:20");
        Assert.Equal(2, _audio.Log.MenuSounds["Move"]);
        Assert.Single(Heard("Music play music.meleemenu"));
        // Battle!'s sound is still playing as the fade ends (600 ticks): its end is waited for.
        Play("select");
        Until(() => _m.Phase == MeleePhase.ToBattle);
        long confirmed = _m.Now;
        Until(() => _m.Phase == MeleePhase.Battle);
        Assert.InRange(_m.Now - confirmed, 600 - 70, 600 + 70);
        Assert.Empty(Heard("music.battle"));
        // So is the pick's: the first frame, and the battle's music, come after it.
        Play("until:pick,none:20,fire");
        Until(() => _m.Battle!.Picking.Count == 0);
        Until(() => _m.BattleSoFar.Frames == 0 && _audio.Log.MenuSounds.Values.Sum() > 3);
        Assert.Empty(Heard("music.battle"));
        long picked = _m.Now;
        Until(() => _m.BattleSoFar.Frames > 0);
        Assert.InRange(_m.Now - picked, 300, 600 + 70);
        Assert.Single(Heard("Music play music.battle"));
        Play("none:30,fire:30,none:10");
        Assert.True(_tally.Cues["flushed"] > 0);
        Assert.True(_audio.Log.Effects > _audio.Log.MenuSounds.Values.Sum());
        // The winner's ditty over the lowered music, playing on over the game over and the setup screen.
        Kill(Top);
        Until(() => _m.Pick!.State == MeleePickState.Over);
        Assert.Single(_audio.Log.Ditties);
        Assert.True(_audio.Music.DittyPlayedOn);
        Assert.False(_tally.Cues.ContainsKey("BattleOver"));   // its last sounds end under the boxes
        Play("none:3,select");
        Until(() => _m.Phase == MeleePhase.FromBattle);
        Assert.Equal(1, _tally.Cues["BattleOver"]);
        Assert.False(_sound.Playing(all: true));
        Until(() => _m.Phase == MeleePhase.Setup);
        Assert.True(_audio.Music.DittyPlayedOn);
        Assert.Single(Heard("Music play music.meleemenu"));
        Until(() => !_audio.Music.DittyPlayedOn);
        Assert.Equal(2, Heard("Music play music.meleemenu").Count());
    }

    [Fact]
    public void ABattleGivenUpIsSilentAtOnceItsDittyToo()
    {
        Play("select,until:pick,fire,until:battle,none:40");
        Kill(Bottom);
        Until(() => _audio.Music.DittyPlaying is not null);
        Play("f10,none:3,menuleft,select");
        Until(() => _m.Phase == MeleePhase.FromBattle, limit: 5);
        Assert.Null(_audio.Music.DittyPlaying);
        Assert.False(_sound.Playing(all: true));
        Assert.Single(Heard("Ditty stop"));
    }

    [Fact]
    public void AYesThatGivesUpInAPickIsHeardToItsEnd()
    {
        Play("select,until:pick,none:40,f10,none:3,menuleft,none:20,select");
        Until(() => _m.Pick!.State == MeleePickState.Ended, limit: 5);
        Assert.Equal(MeleePhase.Battle, _m.Phase);
        Assert.True(_sound.Playing(all: false));
        long yes = _m.Now;
        Until(() => _m.Phase == MeleePhase.FromBattle);
        Assert.InRange(_m.Now - yes, 600 - 70, 600 + 70);
        Assert.Equal(MeleePickOutcome.GivenUp, Assert.Single(_m.Results).Outcome);
        Until(() => _m.Phase == MeleePhase.Setup);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutSoundNothingIsWaitedFor(bool off)
    {
        // Sound off in the Settings, or no sound on this computer at all.
        MeleeAudio sound = _sound;
        if (off)
            _audio.Hear(0, new SoundCue(SoundCueKind.SoundSwitch, On: false));
        else
            sound = new MeleeAudio(_m, null, () => _m.Now, _tally);
        Play("none:5,select");
        Until(() => _m.Phase == MeleePhase.ToBattle, limit: 5);
        long confirmed = _m.Now;
        Until(() => _m.Phase == MeleePhase.Battle);
        Assert.InRange(_m.Now - confirmed, MeleeHost.FadeTime - 70, MeleeHost.FadeTime + 70);
        Play("until:pick,fire");
        Until(() => _m.Battle!.Picking.Count == 0);
        Until(() => _m.BattleSoFar.Frames > 0, limit: 5);
        Assert.False(sound.Playing(all: true));
    }

    [Fact]
    public void ItsSoundsArePlacedWhereTheScreenHasThem()
    {
        _audio.Positional = true;
        var asked = new List<SoundCue>();
        var followed = new List<int>();
        _sound.SoundPlace = cue =>
        {
            asked.Add(cue);
            return (40, 5);
        };
        _sound.ElementPlace = id =>
        {
            followed.Add(id);
            return (-40, 5);
        };
        Play("select,until:pick,fire,until:battle");
        // A battle's sounds play on their own channels, not the menus'.
        Until(() => _audio.Log.PlacedEffects > 0, MeleeScript.Parse("none:60,fire:30"));
        Assert.True(_sound.Playing(all: true));
        Assert.False(_sound.Playing(all: false));
        Play("none:60,fire:30");
        Assert.NotEmpty(asked);
        Assert.All(asked, c => Assert.Equal((SoundCueKind.Sound, 1), (c.Kind, c.Battle)));
        Assert.True(_audio.Log.PlacedEffects > 0);
        Assert.Contains(asked[0].Sound.Element, followed);
        Assert.True(_audio.Log.Moves > 0);
    }
}
