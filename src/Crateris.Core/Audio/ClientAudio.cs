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

    /// <summary>The player's volumes from now: a gain of its own (0 to 1) on all the music, all the effects and the speech.</summary>
    void Volumes(AudioVolumes volumes);

    /// <summary>The sound from its start on the channel, in place of what it played.</summary>
    void PlayEffect(int channel, SoundRef sound, EffectMix mix);

    /// <summary>The channel's sound moved (its gain and pan), as it follows its element.</summary>
    void MoveEffect(int channel, EffectMix mix);

    void StopEffect(int channel);

    /// <summary>
    /// The speech from <paramref name="at"/> ticks into the lines (stage 6c
    /// item 8), in place of what it played: the stream's clips, each at its
    /// time. <paramref name="run"/> names this playing of it (<see cref="SpeechNow.Run"/>).
    /// </summary>
    void PlaySpeech(SpeechStream speech, int run, long at);

    void StopSpeech();

    void PauseSpeech();

    void ResumeSpeech();
}

/// <summary>
/// The player's volumes (stage 6c item 9), in percent of UQM's own:
/// musicVolumeScale, sfxVolumeScale and speechVolumeScale (libs/sound), which
/// scale every volume the game sets.
/// </summary>
public readonly record struct AudioVolumes(int Music, int Effects, int Speech)
{
    /// <summary>uqm.c's defaults.</summary>
    public static readonly AudioVolumes Full = new(ClientSettings.MostVolume, ClientSettings.MostVolume, ClientSettings.MostVolume);

    /// <summary>A volume's gain, 0 to 1.</summary>
    public static float Gain(int percent) => Math.Clamp(percent, 0, ClientSettings.MostVolume) / (float)ClientSettings.MostVolume;

    public override string ToString() => $"music {Music}%, effects {Effects}%, speech {Speech}%";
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
/// The player's lander's sounds and their report's clicks go on the game's
/// channels too, not placed; their menu sounds on the menus' own (stage 6c item 7).
/// A talk's lines' voices play on the speech stream (stage 6c item 8:
/// <see cref="Speak"/>), as the communication screen has them.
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

    /// <summary>Whether the player's effects play (stage 6c item 9: the in-game Settings' Sound, UQM's SOUND_DISABLED not set); switched by a cue (<see cref="SoundCueKind.SoundSwitch"/>).</summary>
    public bool SoundOn { get; private set; } = true;

    /// <summary>The player's volumes, as last set (<see cref="Use"/>).</summary>
    public AudioVolumes Volumes { get; private set; } = AudioVolumes.Full;

    /// <summary>
    /// The player's sound settings taken up at <paramref name="now"/> (rule
    /// 19: as the program starts, and as Setup is left): the volumes, on
    /// what plays too (setupmenu.c's PropagateResults: SetMusicVolume,
    /// SetSpeechVolume), positional effects from the next sound,
    /// and the in-game Settings' Sound and Music. The 3DO music and speech
    /// aren't here: they load as the program starts.
    /// </summary>
    /// <param name="positional">Positional effects (the setting's, or the command line's).</param>
    public void Use(long now, ClientSettings settings, bool positional)
    {
        Log.Now = now;
        var volumes = new AudioVolumes(settings.MusicVolume, settings.EffectsVolume, settings.SpeechVolume);
        if (volumes != Volumes)
        {
            Volumes = volumes;
            Log.Note($"volumes {volumes}");
            _output?.Volumes(volumes);
        }
        if (positional != Positional)
        {
            Positional = positional;
            Log.Note($"positional sound {(positional ? "on" : "off")}");
        }
        if (settings.SoundOn != SoundOn)
            Hear(now, new SoundCue(SoundCueKind.SoundSwitch, On: settings.SoundOn));
        if (settings.MusicOn != Music.MusicOn)
            Hear(now, new SoundCue(SoundCueKind.MusicSwitch, On: settings.MusicOn));
    }

    /// <summary>The music voice's volume at <paramref name="now"/> as played (0 to 255).</summary>
    public int VolumeAt(MusicVoice voice, long now) => _volumes[(int)voice].At(now);

    /// <summary>
    /// A cue the player heard (<see cref="HeardSounds"/>): a battle's sound
    /// played (at <paramref name="place"/>, display pixels from the space
    /// window's centre as the player's view places it, if positional
    /// effects are on and it has one); a stop, or the battle's end, every
    /// effect stopped (StopSound); a ditty and the battle's end told to the
    /// music; the lander's sounds and the report's clicks as any game sound
    /// that isn't placed (PlaySound, NotPositional), a menu sound on the
    /// menus' channel, in place of the one playing there (PlayMenuSound);
    /// the player's Sound or Music switched on or off (stage 6c item 9:
    /// ToggleSoundEffect, ToggleMusic). With Sound off no effect plays,
    /// a menu's, a lander's or a report's neither (PlaySoundEffect).
    /// </summary>
    public void Hear(long now, SoundCue cue, (int X, int Y)? place = null)
    {
        Log.Now = now;
        switch (cue.Kind)
        {
            case SoundCueKind.Sound:
                PlaySound(now, cue.Sound.Sound, cue.Sound.Placed ? cue.Sound.Element : 0, place);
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
                if (PlaySound(now, new SoundRef(LanderBank, (int)cue.Lander), 0, null))
                    Log.LanderSound(cue.Lander);
                break;
            case SoundCueKind.ReportClick:
                if (PlaySound(now, new SoundRef(MenuBank, 0), 0, null))
                    Log.ReportClick();
                break;
            case SoundCueKind.Menu:
                PlayMenuSound(now, cue.Menu);
                break;
            case SoundCueKind.SoundSwitch:
                // ToggleSoundEffect: the flag alone; a sound playing plays out.
                SoundOn = cue.On;
                Log.Note($"sound {(cue.On ? "on" : "off")}");
                break;
            case SoundCueKind.MusicSwitch:
                Log.Note($"music {(cue.On ? "on" : "off")}");
                Music.Switch(now, cue.On);
                PlayMusicCues(now);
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
    /// every effect and the speech stopped, the music director's game forgotten
    /// (<see cref="MusicDirector.NewGame"/>), its cues played.
    /// </summary>
    public void NewGame(long now)
    {
        Log.Now = now;
        StopEffects();
        Speak(now, null);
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

    /// <summary>LANDER_SOUNDS and MENU_SOUNDS (isndres.h): the lander's bank and the menus'.</summary>
    public const string LanderBank = "sounds.lander", MenuBank = "sounds.menu";

    // PlaySound: on a game channel, placed at an element's place (0: none, not placed) if positional effects are on.
    private bool PlaySound(long now, SoundRef asked, int element, (int X, int Y)? place)
    {
        if (InBank(asked) is not { } sound)
            return false;
        if (!SoundOn)
        {
            Log.EffectOff();
            return false;
        }
        int channel = Channels.Play(sound, now, _banks.Ticks(sound));
        bool positional = Positional && element != 0;
        _following[channel] = positional ? element : 0;
        _placed[channel] = positional ? place : null;
        Start(channel, sound, Positional ? EffectMix.Of(place) : EffectMix.Centre, element, positional && place is not null);
        return true;
    }

    // PlayMenuSound: on the menus' channel, not placed.
    private void PlayMenuSound(long now, MenuSound menu)
    {
        if (InBank(new SoundRef(MenuBank, (int)menu)) is not { } sound)
            return;
        if (!SoundOn)
        {
            Log.EffectOff();
            return;
        }
        int channel = Channels.PlayMenu(now, _banks.Ticks(sound));
        _following[channel] = 0;
        _placed[channel] = null;
        Start(channel, sound, Positional ? EffectMix.Of(null) : EffectMix.Centre, 0, false);
        Log.MenuSound(menu);
    }

    // SetAbsSoundIndex: the index (a COUNT) taken round the bank's count; null for a bank the content hasn't got.
    private SoundRef? InBank(SoundRef asked)
    {
        if (_banks.Count(asked.Bank) is int count && count > 0)
            return new SoundRef(asked.Bank, (ushort)asked.Index % count);
        Log.Note($"no sound {asked}: its bank isn't in the content");
        return null;   // PlaySound (0, ...): nothing
    }

    private void Start(int channel, SoundRef sound, EffectMix mix, int element, bool placed)
    {
        _mix[channel] = mix;
        Log.Effect(channel, sound, mix, element, placed);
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

    // ------------------------------------------------------------ speech

    private SpeechNow? _speech;
    private int _spoken;   // the stream's clips started
    private int? _heardRun;   // the last playing heard
    private bool _speechPaused;

    /// <summary>
    /// The speech this frame (stage 6c item 8), as the communication
    /// screen has it (<see cref="SpeechNow"/>; null for none): one starting,
    /// or starting again, played from where it begins (the lines' start, or
    /// the page gone back or on to: <see cref="SpeechNow.From"/>), however far the screen has
    /// got (it starts the lines a frame before the sound sees them, and that
    /// frame may be a slow one: no first word is cut, and the screen's pages
    /// go where the stream is, CommScreen.FollowStream); one heard before,
    /// its screen hidden meanwhile, from where it is; one gone before its end
    /// (skipped, its lines replaced, the talk left) stopped; one at its end
    /// left to play out. While the host pauses the game it's paused
    /// (PauseTrack; rule 17).
    /// </summary>
    public void Speak(long now, SpeechNow? speech, bool paused = false)
    {
        Log.Now = now;
        bool same = speech is { } s && _speech is { } p && ReferenceEquals(s.Stream, p.Stream) && s.Run == p.Run;
        if (!same)
        {
            if (_speech is { } old && old.At < old.Stream.Ticks)
            {
                Log.SpeechStopped();
                _output?.StopSpeech();
            }
            _speechPaused = false;
            if (speech is { } started && started.At < started.Stream.Ticks)
            {
                long from = started.Run == _heardRun ? started.At : started.From;
                _heardRun = started.Run;
                _spoken = started.Stream.Pieces.TakeWhile(c => c.End <= from).Count();
                Log.SpeechStarted();
                _output?.PlaySpeech(started.Stream, started.Run, from);
                LogSpoken(started.Stream, from);
            }
            else if (speech is { } over)
                _spoken = over.Stream.Pieces.Count;
        }
        _speech = speech;
        if (speech is not { } playing)
            return;
        if (same)
            LogSpoken(playing.Stream, playing.At);
        if (paused == _speechPaused)
            return;
        _speechPaused = paused;
        Log.Note(paused ? "speech pause" : "speech resume");
        if (paused)
            _output?.PauseSpeech();
        else
            _output?.ResumeSpeech();
    }

    private void LogSpoken(SpeechStream stream, long at)
    {
        for (; _spoken < stream.Pieces.Count && stream.Pieces[_spoken].Start <= at; ++_spoken)
            Log.Spoken(stream.Pieces[_spoken].Clip.Name);
    }

    /// <summary>
    /// A talk's lines said at once (a headless run, which has no screen to
    /// play them): each of its clips logged, in order.
    /// </summary>
    public void SpeakAtOnce(long now, SpeechStream speech)
    {
        Log.Now = now;
        Log.SpeechStarted();
        foreach (var piece in speech.Pieces)
            Log.Spoken(piece.Clip.Name);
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
    private readonly List<string> _music = new(), _ditties = new(), _speech = new();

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

    /// <summary>The effects asked for with the player's Sound off, not played (stage 6c item 9).</summary>
    public int EffectsOff { get; private set; }

    /// <summary>The effects moved as their elements moved.</summary>
    public int Moves { get; private set; }

    /// <summary>The times every effect was stopped (a stop, a battle's end).</summary>
    public int Stops { get; private set; }

    /// <summary>Each channel's effects played (0 the menus').</summary>
    public int[] ByChannel { get; } = new int[EffectChannels.Count];

    /// <summary>The menu sounds played, by name (stage 6c item 7).</summary>
    public Dictionary<string, int> MenuSounds { get; } = new();

    /// <summary>The player's lander's sounds played, by name (stage 6c item 7).</summary>
    public Dictionary<string, int> LanderSounds { get; } = new();

    /// <summary>The lander reports' clicks played (stage 6c item 7).</summary>
    public int ReportClicks { get; private set; }

    /// <summary>The voice clips played, in order (stage 6c item 8).</summary>
    public IReadOnlyList<string> SpeechClips => _speech;

    /// <summary>The times a talk's lines' speech started, or started again.</summary>
    public int SpeechStarts { get; private set; }

    /// <summary>The times it was stopped before its end (skipped, replaced, the talk left).</summary>
    public int SpeechStops { get; private set; }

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

    public void EffectOff() => EffectsOff++;

    public void MenuSound(MenuSound sound) =>
        MenuSounds[sound.ToString()] = MenuSounds.GetValueOrDefault(sound.ToString()) + 1;

    public void LanderSound(Planetside.LanderSound sound) =>
        LanderSounds[sound.ToString()] = LanderSounds.GetValueOrDefault(sound.ToString()) + 1;

    public void ReportClick() => ReportClicks++;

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

    public void SpeechStarted()
    {
        SpeechStarts++;
        Line($"{Now} speech start");
    }

    public void SpeechStopped()
    {
        SpeechStops++;
        Line($"{Now} speech stop");
    }

    public void Spoken(string clip)
    {
        Keep(_speech, clip);
        Line($"{Now} speech play {clip}");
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
