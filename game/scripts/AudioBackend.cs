// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using Crateris.Core.Audio;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The Godot audio backend (stage 6c item 6): plays what the client's
/// <see cref="ClientAudio"/> asks. Three buses under the master, Music,
/// Effects and Speech, each at the player's volume (stage 6c item 9); the master at UQM's default
/// mixer's gain (MIX_GAIN_ADJ, 0.75: the SDL mixer UQM 0.8.0 plays through
/// by default scales every source by it). Two music voices (UQM's music
/// stream and the ditty's), each a player on the Music bus: a module
/// decoded by <see cref="ModDecoder"/> and pushed through an
/// <see cref="AudioStreamGenerator"/> (about three seconds
/// buffered, topped up every frame: a module decodes at about 700 times
/// real time), an Ogg
/// track (the 3DO music's) by Godot's own decoder. Five effect channels,
/// each a player on a bus of its own (sent to Effects) with a panner,
/// playing the content's WAVs (8-bit ones made signed, as Godot wants
/// them). A talk's speech (stage 6c item 8) is one stream on the Speech bus,
/// as UQM's is: its clips decoded by Godot a little ahead of what's heard
/// (<see cref="SpeechVoice"/>) and pushed through a generator, one after
/// another without a gap. Not made in headless runs: the <see cref="AudioLog"/> stands in.
/// </summary>
public partial class AudioBackend : Node, IAudioOutput
{
    public const string MusicBus = "Music", EffectsBus = "Effects", SpeechBus = "Speech";

    /// <summary>mixerint.h's MIX_GAIN_ADJ: UQM's default mixer's gain on every source.</summary>
    public const float MixGainAdj = 0.75f;

    /// <summary>
    /// The generators' buffer asked for, in seconds: Godot rounds its ring
    /// buffer up to a power of two frames (two seconds at 44,100 Hz, 88,200
    /// frames, becomes 131,072: about 2.97 s). It's filled once a drawn
    /// frame, where UQM's streams have a thread of their own, so it must
    /// outlast the longest frame: a hidden window may be given only one a
    /// second.
    /// </summary>
    public const float BufferSeconds = 2f;

    /// <summary>
    /// The most frames decoded in one filling (<see cref="FillBudget"/>)
    /// besides what's been heard since the last: about 0.74 s, so a track's
    /// start doesn't decode its whole buffer in one frame. A track is filled
    /// twice in its first frame (as it's played, then by the backend's own
    /// _Process), about 1.5 s, which covers a first frame a second long.
    /// </summary>
    private const int FillFrames = 32_768;

    /// <summary>The frames a generator may be filled with now, <paramref name="last"/> filled (a <see cref="System.Diagnostics.Stopwatch"/> timestamp, 0: just started): it catches up over a few frames, however long they are.</summary>
    internal static long FillBudget(ref long last, int rate)
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double seconds = last == 0 ? 0 : System.Diagnostics.Stopwatch.GetElapsedTime(last, now).TotalSeconds;
        last = now;
        return FillFrames + (long)(2 * seconds * rate);
    }

    /// <summary>
    /// The generator a pushed sound plays through, at <paramref name="rate"/>:
    /// one for each rate, made once and never freed while Godot mixes. Godot's
    /// playback of a generator points at the generator without holding it
    /// (4.7.2: a plain <c>AudioStreamGenerator *generator</c>, where the other
    /// streams' playbacks hold a reference), and the audio thread goes on
    /// mixing a stopped playback till its next step, some ten milliseconds
    /// later. A generator let go of in between, as one of its own for each
    /// track was when the next took its place, leaves the thread reading its rate from
    /// memory that's someone else's: with a rate below zero it never comes
    /// out of its loop, and the game hangs at its next call that waits for
    /// the mixer. So the audio server itself keeps them (its metadata), which
    /// goes only after its thread has ended, later than C#'s objects do. Each
    /// playing has a playback, and so a buffer, of its own.
    /// </summary>
    internal static AudioStreamGenerator Generator(int rate)
    {
        var server = AudioServer.Singleton;
        string key = $"crateris_generator_{rate}";
        if (server.HasMeta(key))
            return (AudioStreamGenerator)server.GetMeta(key);
        var generator = new AudioStreamGenerator { MixRate = rate, BufferLength = BufferSeconds };
        server.SetMeta(key, generator);
        return generator;
    }

    private readonly ContentPackage _content;
    private readonly SoundBanks _banks;
    private readonly Voice[] _voices = new Voice[2];
    private readonly AudioStreamPlayer[] _effects = new AudioStreamPlayer[EffectChannels.Count];
    private readonly AudioEffectPanner[] _panners = new AudioEffectPanner[EffectChannels.Count];
    private readonly Dictionary<SoundRef, AudioStreamWav?> _wavs = new();
    private SpeechVoice _speech = null!;

    /// <summary>Where a track couldn't be played (logged by the game).</summary>
    public event Action<string>? Problem;

    public AudioBackend(ContentPackage content, SoundBanks banks)
    {
        _content = content;
        _banks = banks;
        Name = "Audio";
    }

    public override void _Ready()
    {
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(MixGainAdj));
        Bus(MusicBus, "Master");
        Bus(EffectsBus, "Master");
        Bus(SpeechBus, "Master");
        for (int v = 0; v < _voices.Length; ++v)
        {
            var player = new AudioStreamPlayer { Bus = MusicBus, Name = $"Music{v}" };
            AddChild(player);
            _voices[v] = new Voice(player);
        }
        var speech = new AudioStreamPlayer { Bus = SpeechBus, Name = "Speech" };
        AddChild(speech);
        _speech = new SpeechVoice(speech, _content, message => Problem?.Invoke(message));
        for (int c = 0; c < EffectChannels.Count; ++c)
        {
            string name = $"Effect{c}";
            int bus = Bus(name, EffectsBus);
            _panners[c] = new AudioEffectPanner();
            AudioServer.AddBusEffect(bus, _panners[c]);
            var player = new AudioStreamPlayer { Bus = name, Name = name };
            AddChild(player);
            _effects[c] = player;
        }
    }

    // A bus by name, made if it isn't there, sending to another.
    private static int Bus(string name, string send)
    {
        int index = AudioServer.GetBusIndex(name);
        if (index < 0)
        {
            AudioServer.AddBus();
            index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, name);
        }
        AudioServer.SetBusSend(index, send);
        return index;
    }

    public override void _Process(double delta)
    {
        foreach (var v in _voices)
            v.Fill();
        _speech.Fill();
    }

    // ------------------------------------------------------------ music

    public void PlayMusic(MusicVoice voice, string track, bool loop)
    {
        var v = _voices[(int)voice];
        v.Stop();
        try
        {
            if (Resolve(track) is not var (path, format))
            {
                Problem?.Invoke($"The music {track} isn't in the content.");
                return;
            }
            byte[] file = _content.ReadFile(path);
            if (format == SoundFileFormat.Mod)
            {
                if (ModDecoder.Load(file) is not { } decoder)
                {
                    Problem?.Invoke($"The music {track} ({path}) isn't a module the game plays.");
                    return;
                }
                decoder.Looping = loop;
                v.PlayModule(decoder);
            }
            else if (format == SoundFileFormat.Ogg)
            {
                var stream = AudioStreamOggVorbis.LoadFromBuffer(file);
                if (stream is null)
                {
                    Problem?.Invoke($"The music {track} ({path}) couldn't be decoded.");
                    return;
                }
                stream.Loop = loop;
                v.PlayStream(stream);
            }
            else
                Problem?.Invoke($"The music {track} ({path}) is a format the game doesn't play.");
        }
        catch (ContentPackageException e)
        {
            Problem?.Invoke($"The music {track} couldn't be read: {e.Message}");
        }
    }

    // A MUSICRES id as the index has it with the add-ons, or a content file (a slide show's MUSIC).
    private (string Path, SoundFileFormat Format)? Resolve(string track)
    {
        if (_content.Resources.ContainsKey(track))
            return SoundData.Music(_content, track) is { } m ? (m.Path, m.Format) : null;
        return _content.HasFile(track) ? (track, SoundData.FormatOf(track)) : null;
    }

    public void StopMusic(MusicVoice voice) => _voices[(int)voice].Stop();

    public void PauseMusic(MusicVoice voice) => _voices[(int)voice].Player.StreamPaused = true;

    public void ResumeMusic(MusicVoice voice) => _voices[(int)voice].Player.StreamPaused = false;

    public void MusicGain(MusicVoice voice, float gain) => _voices[(int)voice].Player.VolumeDb = Db(gain);

    /// <summary>The player's volumes, each on its bus.</summary>
    public void Volumes(AudioVolumes volumes)
    {
        foreach (var (bus, percent) in new[] { (MusicBus, volumes.Music), (EffectsBus, volumes.Effects), (SpeechBus, volumes.Speech) })
            AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex(bus), Db(AudioVolumes.Gain(percent)));
    }

    private static float Db(float gain) => gain <= 0.0001f ? -80f : Mathf.LinearToDb(gain);

    // ------------------------------------------------------------ effects

    public void PlayEffect(int channel, SoundRef sound, EffectMix mix)
    {
        var player = _effects[channel];
        player.Stop();
        if (Wav(sound) is not { } stream)
            return;
        player.Stream = stream;
        Mix(channel, mix);
        player.Play();
        _effectsStarted++;
    }

    public void MoveEffect(int channel, EffectMix mix) => Mix(channel, mix);

    public void StopEffect(int channel) => _effects[channel].Stop();

    private void Mix(int channel, EffectMix mix)
    {
        _effects[channel].VolumeDb = Db(mix.Gain);
        _panners[channel].Pan = mix.Pan;
    }

    // ------------------------------------------------------------ speech

    public void PlaySpeech(SpeechStream speech, int run, long at) => _speech.Play(speech, run, at);

    public void StopSpeech() => _speech.Stop();

    public void PauseSpeech() => _speech.Player.StreamPaused = true;

    public void ResumeSpeech() => _speech.Player.StreamPaused = false;

    /// <summary>The speech playing: which playing of it (<see cref="SpeechNow.Run"/>) and how far it is, ticks from its lines' start; null for none.</summary>
    public (int Run, long At)? SpeechAt => _speech.At;

    // ------------------------------------------------------------ the oscilloscope

    /// <summary>
    /// What the oscilloscope draws, of <paramref name="source"/>
    /// (<see cref="Crateris.Presentation.CommScreen.Scope"/>): <paramref name="samples"/> filled, a
    /// sample a column (a stereo source's two channels added, as UQM adds
    /// them); false with nothing to draw.
    /// </summary>
    public bool Scope(Span<int> samples, ScopeSource source) => source switch
    {
        ScopeSource.Speech => _speech.Scope(samples),
        ScopeSource.Music => _voices[(int)MusicVoice.Music].Scope(samples),
        _ => false,
    };

    // The content's WAV as Godot's: 8-bit samples made signed (each less 128), 16-bit as they are.
    private AudioStreamWav? Wav(SoundRef sound)
    {
        if (_wavs.TryGetValue(sound, out var known))
            return known;
        AudioStreamWav? stream = null;
        if (_banks.Sound(sound) is { } wav && wav.Data.Length > 0)
        {
            byte[] data = wav.Data;
            if (wav.Is8Bit)
            {
                data = (byte[])data.Clone();
                for (int i = 0; i < data.Length; ++i)
                    data[i] ^= 0x80;
            }
            stream = new AudioStreamWav
            {
                Format = wav.Is8Bit ? AudioStreamWav.FormatEnum.Format8Bits : AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = wav.Frequency,
                Stereo = wav.Channels == 2,
                Data = data,
            };
        }
        _wavs[sound] = stream;
        return stream;
    }

    /// <summary>
    /// What Godot's audio server and players hold now, for the report (a
    /// windowed run's check that it plays: the buses, each voice's stream,
    /// whether it plays, where, and the module frames pushed; the effects
    /// played and playing).
    /// </summary>
    public Dictionary<string, object?> Report()
    {
        var buses = new List<string>();
        for (int i = 0; i < AudioServer.BusCount; ++i)
            buses.Add($"{AudioServer.GetBusName(i)} -> {AudioServer.GetBusSend(i)} {AudioServer.GetBusVolumeDb(i):0.##} dB");
        var voices = new List<object>();
        foreach (var v in _voices)
            voices.Add(new Dictionary<string, object?>
            {
                ["stream"] = v.Player.Stream?.GetClass(),
                ["playing"] = v.Player.Playing,
                ["paused"] = v.Player.StreamPaused,
                ["position"] = v.Player.Playing ? v.Player.GetPlaybackPosition() : 0,
                ["volume_db"] = v.Player.VolumeDb,
                ["frames_pushed"] = v.FramesPushed,
            });
        return new Dictionary<string, object?>
        {
            ["driver"] = AudioServer.GetDriverName(),
            ["mix_rate"] = AudioServer.GetMixRate(),
            ["buses"] = buses,
            ["voices"] = voices,
            ["speech"] = _speech.Report(),
            ["effects_started"] = _effectsStarted,
            ["effects_playing"] = Array.FindAll(_effects, e => e.Playing).Length,
        };
    }

    private int _effectsStarted;

    // ------------------------------------------------------------ a music voice

    private sealed class Voice
    {
        public readonly AudioStreamPlayer Player;
        private ModDecoder? _decoder;
        private AudioStreamGeneratorPlayback? _playback;
        private bool _ended;

        /// <summary>The module's frames pushed to the generator since the program began.</summary>
        public long FramesPushed { get; private set; }

        // The frames pushed last, both channels added, for the oscilloscope, and this track's count and buffer.
        private readonly PushedFrames _pushed = new();
        private int _room;
        private long _filled;   // when last (FillBudget)
        private readonly short[] _pcm = new short[ModDecoder.BufferFrames * 2];
        private readonly Vector2[] _frames = new Vector2[ModDecoder.BufferFrames];

        public Voice(AudioStreamPlayer player) => Player = player;

        public void PlayModule(ModDecoder decoder)
        {
            _decoder = decoder;
            _ended = false;
            _filled = 0;
            Player.Stream = Generator(ModDecoder.Frequency);
            Player.StreamPaused = false;
            Player.Play();
            _playback = Player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
            _room = _playback?.GetFramesAvailable() ?? 0;
            _pushed.Clear();
            Fill();
        }

        /// <summary>The module's samples as heard now, for the oscilloscope (an Ogg track's, played by Godot itself, aren't to hand: none of the talks' songs is one).</summary>
        public bool Scope(Span<int> samples)
        {
            if (_decoder is null || _playback is null || _ended || Player.StreamPaused)
                return false;
            _pushed.Read(samples, _pushed.Count - (_room - _playback.GetFramesAvailable()), Oscilloscope.Step(ModDecoder.Frequency, speech: false));
            return true;
        }

        public void PlayStream(AudioStream stream)
        {
            Player.Stream = stream;
            Player.StreamPaused = false;
            Player.Play();
        }

        public void Stop()
        {
            Player.Stop();
            Player.StreamPaused = false;
            _decoder = null;
            _playback = null;
        }

        // The module decoded a buffer at a time while the generator has room for one (none while paused: it's full).
        public void Fill()
        {
            if (_decoder is null || _playback is null || _ended)
                return;
            for (long left = FillBudget(ref _filled, ModDecoder.Frequency); left > 0 && _playback.GetFramesAvailable() >= ModDecoder.BufferFrames;)
            {
                int n = _decoder.Decode(_pcm);
                if (n == 0)
                {
                    _ended = true;   // the song's end (not looping): the generator plays silence after it
                    return;
                }
                var frames = n == _frames.Length ? _frames : new Vector2[n];
                for (int i = 0; i < n; ++i)
                {
                    frames[i] = new Vector2(_pcm[2 * i] / 32768f, _pcm[2 * i + 1] / 32768f);
                    _pushed.Add(_pcm[2 * i] + _pcm[2 * i + 1]);
                }
                _playback.PushBuffer(frames);
                FramesPushed += n;
                left -= n;
            }
        }
    }
}
