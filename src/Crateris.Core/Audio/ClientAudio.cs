// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// The effects' channels, half volume and places are The Ur-Quan Masters
// 0.8.0's (src/uqm/sounds.c: PlaySound, UpdateSoundPositions,
// RemoveSoundsForObject; src/libs/sound/sound.c: StopSound;
// src/libs/sound/sfx.c), Copyright Paul Reiche, Fred Ford and Toys for
// Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Session;

namespace Crateris.Core.Audio;

/// <summary>
/// What plays the client's sound (stage 6c item 6): the game's Godot
/// backend, or nothing but the <see cref="AudioLog"/> (headless runs).
/// Music goes on two voices (<see cref="MusicVoice"/>: UQM's music stream
/// and the ditty's over the lowered battle music, question 30), each a
/// MUSICRES resource or a content file (a slide show's), at a gain (the
/// volume over 255); effects on UQM's five channels
/// (<see cref="EffectChannels"/>), each a bank's sound (its index already
/// taken round the bank's count) at a gain in each ear (<see cref="EffectMix"/>).
/// </summary>
public interface IAudioOutput
{
    /// <summary>The track from its start on the voice, in place of what it played (looping or not).</summary>
    void PlayMusic(MusicVoice voice, string track, bool loop);

    void StopMusic(MusicVoice voice);

    void PauseMusic(MusicVoice voice);

    void ResumeMusic(MusicVoice voice);

    /// <summary>The voice's gain from now (0 to 1, before the Music bus's volume).</summary>
    void MusicGain(MusicVoice voice, float gain);

    /// <summary>The sound from its start on the channel, in place of what it played.</summary>
    void PlayEffect(int channel, SoundRef sound, EffectMix mix);

    /// <summary>The channel's sound moved (its gain and pan), as it follows its element.</summary>
    void MoveEffect(int channel, EffectMix mix);

    void StopEffect(int channel);
}

/// <summary>
/// The client's effects' banks (stage 6c item 6): how many sounds a bank
/// has (null with none: a SNDRES the content hasn't got, or none of whose
/// sounds load) and how long one plays.
/// </summary>
public interface IEffectBanks
{
    /// <summary>The bank's count of sounds, or null if it has none.</summary>
    int? Count(string bank);

    /// <summary>How long the sound plays, in ticks (840 a second), its index within the bank.</summary>
    long Ticks(SoundRef sound);
}

/// <summary>
/// The client's sound (stage 6c item 6): the <see cref="MusicDirector"/>'s
/// cues played on the music voices, each voice's volume and fades
/// (<see cref="VoiceVolume"/>); the sounds the player hears
/// (<see cref="SoundCue"/>s) on UQM's channels at half volume, every one
/// stopped at each stop and as the player's battle ends; with positional
/// effects on (<see cref="Positional"/>, off by default as UQM's, rule 19)
/// each placed by its element's place on the player's own screen, following
/// the element as it moves (UpdateSoundPositions, the port's by the element's
/// number in the snapshots) and staying where it last was while the element
/// isn't there (RemoveSoundsForObject: gone, or not in the player's view).
/// Everything played is told to the output (if any) and the
/// <see cref="Log"/>. Each frame: <see cref="Hear"/> the cues taken, then
/// <see cref="Frame"/>.
/// </summary>
public sealed class ClientAudio
{
    private readonly IEffectBanks _banks;
    private readonly IAudioOutput? _output;
    private readonly VoiceVolume[] _volumes = { new(), new() };
    private readonly float[] _sentGain = { -1, -1 };

    // The element each channel's sound follows (0 for none) and where it last was.
    private readonly int[] _following = new int[EffectChannels.Count];
    private readonly (int X, int Y)?[] _placed = new (int X, int Y)?[EffectChannels.Count];
    private readonly EffectMix[] _mix = new EffectMix[EffectChannels.Count];

    public ClientAudio(IMusicTracks tracks, IEffectBanks banks, IAudioOutput? output = null)
    {
        Music = new MusicDirector(tracks);
        _banks = banks;
        _output = output;
    }

    /// <summary>The music's rules (stage 6c item 5), fed by <see cref="Frame"/> and <see cref="Hear"/>, and directly with the slides' and credits' calls.</summary>
    public MusicDirector Music { get; }

    /// <summary>UQM's channels.</summary>
    public EffectChannels Channels { get; } = new();

    /// <summary>Everything played, as the logging backend keeps it (headless runs have only this).</summary>
    public AudioLog Log { get; } = new();

    /// <summary>Positional effects (UQM's optStereoSFX): off by default (rule 19).</summary>
    public bool Positional { get; set; }

    /// <summary>The music voice's volume at <paramref name="now"/> as played (0 to 255).</summary>
    public int VolumeAt(MusicVoice voice, long now) => _volumes[(int)voice].At(now);

    /// <summary>
    /// A cue the player heard (<see cref="HeardSounds"/>): a battle's sound
    /// played (at <paramref name="place"/>, display pixels from the space
    /// window's centre as the player's view places it, if positional
    /// effects are on and it has one); a stop, or the battle's end, every
    /// effect stopped (StopSound); a ditty and the battle's end told to the
    /// music. A lander's sound waits for stage 6c item 7.
    /// </summary>
    public void Hear(long now, SoundCue cue, (int X, int Y)? place = null)
    {
        Log.Now = now;
        switch (cue.Kind)
        {
            case SoundCueKind.Sound:
                PlayBattleSound(now, cue, place);
                break;
            case SoundCueKind.Stop:
                StopEffects();
                break;
            case SoundCueKind.BattleOver:
                StopEffects();
                Music.Hear(now, cue);
                break;
            case SoundCueKind.Ditty:
                Music.Hear(now, cue);
                break;
            case SoundCueKind.Lander:
                Log.Note($"lander {cue.Lander} (not played until stage 6c item 7)");
                break;
        }
    }

    /// <summary>
    /// The frame at <paramref name="now"/>: the screen shown, as the music
    /// sees it (<see cref="MusicDirector.Show"/>), the placed effects moved
    /// to their elements' places (<paramref name="elementPlace"/>: an
    /// element's place on the player's screen by its number, null where
    /// it isn't), then the music's cues played, each voice at its volume.
    /// </summary>
    public void Frame(long now, MusicScene scene, Func<int, (int X, int Y)?>? elementPlace = null)
    {
        Log.Now = now;
        Music.Show(now, scene);
        Follow(now, elementPlace);
        PlayMusicCues(now);
    }

    /// <summary>
    /// A game over for this client (its end, or a load in the session):
    /// every effect stopped, the music director's game forgotten
    /// (<see cref="MusicDirector.NewGame"/>), its cues played.
    /// </summary>
    public void NewGame(long now)
    {
        Log.Now = now;
        StopEffects();
        Music.NewGame(now);
        PlayMusicCues(now);
    }

    /// <summary>The music's cues due by <paramref name="now"/> played (after a slide show's or the credits' calls), the voices at their volumes.</summary>
    public void Advance(long now)
    {
        Log.Now = now;
        PlayMusicCues(now);
    }

    /// <summary>Whether the encounter screen is held for the red alert (rule 18).</summary>
    public bool HoldsEncounter(long now) => Music.HoldsEncounter(now);

    // ------------------------------------------------------------ effects

    private void PlayBattleSound(long now, SoundCue cue, (int X, int Y)? place)
    {
        var asked = cue.Sound.Sound;
        if (_banks.Count(asked.Bank) is not int count || count <= 0)
        {
            Log.Note($"no sound {asked}: its bank isn't in the content");
            return;   // PlaySound (0, ...): nothing
        }
        // SetAbsSoundIndex: the index (a COUNT) taken round the bank's count.
        var sound = new SoundRef(asked.Bank, (ushort)asked.Index % count);
        int channel = Channels.Play(sound, now, _banks.Ticks(sound));
        bool positional = Positional && cue.Sound.Placed;
        _following[channel] = positional ? cue.Sound.Element : 0;
        _placed[channel] = positional ? place : null;
        var mix = Positional ? EffectMix.Of(place) : EffectMix.Centre;
        _mix[channel] = mix;
        Log.Effect(channel, sound, mix, cue.Sound.Element, positional && place is not null);
        _output?.PlayEffect(channel, sound, mix);
    }

    private void StopEffects()
    {
        Channels.StopAll();
        Array.Clear(_following);
        Log.EffectsStopped();
        for (int i = 0; i < EffectChannels.Count; ++i)
            _output?.StopEffect(i);
    }

    // UpdateSoundPositions: each playing channel's sound at its element's place now; one whose element isn't there
    // stays where it was.
    private void Follow(long now, Func<int, (int X, int Y)?>? elementPlace)
    {
        if (!Positional || elementPlace is null)
            return;
        for (int i = 0; i < EffectChannels.Count; ++i)
        {
            if (_following[i] == 0 || !Channels.Playing(i, now))
                continue;
            if (elementPlace(_following[i]) is not { } place || place == _placed[i])
                continue;
            _placed[i] = place;
            var mix = EffectMix.Of(place);
            if (mix == _mix[i])
                continue;
            _mix[i] = mix;
            Log.Moved(i, mix);
            _output?.MoveEffect(i, mix);
        }
    }

    // ------------------------------------------------------------ music

    private void PlayMusicCues(long now)
    {
        Music.Advance(now);
        foreach (var cue in Music.Take())
        {
            var volume = _volumes[(int)cue.Voice];
            switch (cue.Kind)
            {
                case MusicCueKind.Play:
                    _output?.PlayMusic(cue.Voice, cue.Track!, cue.Loop);
                    break;
                case MusicCueKind.Stop:
                    _output?.StopMusic(cue.Voice);
                    break;
                case MusicCueKind.Pause:
                    _output?.PauseMusic(cue.Voice);
                    break;
                case MusicCueKind.Resume:
                    _output?.ResumeMusic(cue.Voice);
                    break;
                case MusicCueKind.Volume:
                    volume.Set(cue.Time, cue.Volume);
                    break;
                case MusicCueKind.Fade:
                    volume.Fade(cue.Time, cue.Volume, cue.Ticks);
                    break;
            }
            Log.Music(cue);
        }
        for (int v = 0; v < _volumes.Length; ++v)
        {
            float gain = VoiceVolume.Gain(_volumes[v].At(now));
            if (gain == _sentGain[v])
                continue;
            _sentGain[v] = gain;
            _output?.MusicGain((MusicVoice)v, gain);
        }
    }
}

/// <summary>
/// The logging backend (stage 6c item 6): what the client's sound played,
/// kept for headless runs (which play nothing) and every run's report
/// (<c>--report</c>'s <c>audio</c>, which the network test checks): the
/// music's cues as they were played, each voice's tracks in order, the
/// effects played, moved and stopped, and the last lines in words.
/// </summary>
public sealed class AudioLog
{
    /// <summary>The most lines and tracks kept (the oldest go).</summary>
    public const int MostKept = 400;

    private readonly List<string> _lines = new();
    private readonly List<string> _music = new(), _ditties = new();

    /// <summary>The clock as the last thing was played (ticks).</summary>
    public long Now { get; set; }

    /// <summary>The music voice's tracks, in the order played.</summary>
    public IReadOnlyList<string> MusicTracks => _music;

    /// <summary>The ditty voice's tracks, in the order played.</summary>
    public IReadOnlyList<string> Ditties => _ditties;

    /// <summary>The effects played.</summary>
    public int Effects { get; private set; }

    /// <summary>The effects played at a place (positional, placed by the player's view).</summary>
    public int PlacedEffects { get; private set; }

    /// <summary>The effects moved as their elements moved.</summary>
    public int Moves { get; private set; }

    /// <summary>The times every effect was stopped (a stop, a battle's end).</summary>
    public int Stops { get; private set; }

    /// <summary>Each channel's effects played (0 the menus').</summary>
    public int[] ByChannel { get; } = new int[EffectChannels.Count];

    /// <summary>The music's cues played, by kind and voice (<c>Music play</c>, <c>Ditty fade</c>).</summary>
    public Dictionary<string, int> MusicCues { get; } = new();

    /// <summary>The last lines, oldest first.</summary>
    public IReadOnlyList<string> Lines => _lines;

    public void Music(MusicCue cue)
    {
        string key = $"{cue.Voice} {cue.Kind.ToString().ToLowerInvariant()}";
        MusicCues[key] = MusicCues.GetValueOrDefault(key) + 1;
        if (cue.Kind == MusicCueKind.Play)
            Keep(cue.Voice == MusicVoice.Music ? _music : _ditties, cue.Track!);
        Line(cue.ToString());
    }

    public void Effect(int channel, SoundRef sound, EffectMix mix, int element, bool placed)
    {
        Effects++;
        ByChannel[channel]++;
        if (placed)
            PlacedEffects++;
        Line($"{Now} effect {channel} play {sound}{(element != 0 ? $" at element {element}" : "")} gain {mix.Gain:0.###} pan {mix.Pan:0.###}");
    }

    public void Moved(int channel, EffectMix mix)
    {
        Moves++;
        Line($"{Now} effect {channel} moved gain {mix.Gain:0.###} pan {mix.Pan:0.###}");
    }

    public void EffectsStopped()
    {
        Stops++;
        Line($"{Now} effects stop");
    }

    public void Note(string note) => Line($"{Now} {note}");

    private void Line(string line) => Keep(_lines, line);

    private static void Keep(List<string> list, string item)
    {
        if (list.Count >= MostKept)
            list.RemoveAt(0);
        list.Add(item);
    }
}
