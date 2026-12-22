// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using Crateris.Core.Audio;
using Crateris.Core.Content;
using Godot;

namespace Crateris.Game;

/// <summary>The last frames pushed to a generator, one number each, by their count from the start: what the oscilloscope reads.</summary>
internal sealed class PushedFrames
{
    private const int Size = 1 << 16;   // more than a generator holds
    private readonly int[] _frames = new int[Size];

    public long Count { get; private set; }

    public void Clear() => Count = 0;

    public void Add(int frame) => _frames[Count++ & (Size - 1)] = frame;

    /// <summary>A frame every <paramref name="step"/> from <paramref name="from"/>; 0 where none was pushed (or it's gone).</summary>
    public void Read(Span<int> samples, long from, int step)
    {
        for (int i = 0; i < samples.Length; ++i)
        {
            long at = from + (long)i * step;
            samples[i] = at >= 0 && at < Count && at >= Count - Size ? _frames[at & (Size - 1)] : 0;
        }
    }
}

/// <summary>
/// A talk's speech played (stage 6c item 8): the lines' clips
/// (<see cref="SpeechStream"/>) as one stream, as UQM's track player plays
/// them, through an <see cref="AudioStreamGenerator"/> at the audio
/// server's own rate. Each clip is opened as the filling reaches it and
/// decoded by Godot a push at a time (<see cref="AudioStreamPlayback.MixAudio"/>),
/// about three quarters of a second ahead of what's heard, so no clip is
/// ever decoded whole on the game's thread. Where it is
/// (<see cref="At"/>) is what the audio server has really taken, which the
/// communication screen's pages keep to.
/// </summary>
internal sealed class SpeechVoice
{
    private const int Push = 1024;

    public readonly AudioStreamPlayer Player;
    private readonly ContentPackage _content;
    private readonly Action<string> _problem;
    private readonly PushedFrames _pushed = new();
    private readonly Vector2[] _block = new Vector2[Push];

    private AudioStreamGeneratorPlayback? _playback;
    private SpeechStream? _speech;
    private int _run, _rate, _room;
    private long _from;       // the stream's frame the generator's first is
    private int _piece;       // the clip being decoded, or next
    private AudioStreamPlayback? _clip;
    private bool _opened;

    // For the report: clips opened, the longest one took to open, the longest filling.
    private int _clipsOpened, _streams;
    private double _openMs, _fillMs, _startMs;

    public SpeechVoice(AudioStreamPlayer player, ContentPackage content, Action<string> problem)
    {
        Player = player;
        _content = content;
        _problem = problem;
    }

    private long Frames(long ticks) => ticks * _rate / MusicDirector.OneSecond;

    public void Play(SpeechStream speech, int run, long at)
    {
        long began = Stopwatch.GetTimestamp();
        Stop();
        _speech = speech;
        _run = run;
        _rate = (int)AudioServer.GetMixRate();
        _from = Frames(at);
        _piece = 0;
        while (_piece < speech.Pieces.Count && speech.Pieces[_piece].End <= at)
            ++_piece;
        _pushed.Clear();
        Player.Stream = new AudioStreamGenerator { MixRate = _rate, BufferLength = AudioBackend.BufferSeconds };
        Player.StreamPaused = false;
        Player.Play();
        _playback = Player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
        _room = _playback?.GetFramesAvailable() ?? 0;
        _streams++;
        Fill();
        _startMs = Math.Max(_startMs, Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    public void Stop()
    {
        Player.Stop();
        Player.StreamPaused = false;
        _speech = null;
        _playback = null;
        CloseClip();
    }

    private void CloseClip()
    {
        _clip?.Dispose();
        _clip = null;
        _opened = false;
    }

    // The stream's frame the audio server takes next.
    private long Heard => _playback is null ? 0 : _from + _pushed.Count - (_room - _playback.GetFramesAvailable());

    public (int Run, long At)? At => _speech is null || _playback is null ? null
        : (_run, Math.Min(Heard * MusicDirector.OneSecond / _rate, _speech.Ticks));

    /// <summary>A clip sounds now, or is about to (none under a line without one).</summary>
    public bool Voiced
    {
        get
        {
            if (At is not { } now)
                return false;
            foreach (var piece in _speech!.Pieces)
                if (now.At < piece.End)
                    return now.At >= piece.Start;
            return true;   // the last clip's end
        }
    }

    public bool Scope(Span<int> samples)
    {
        if (_speech is null || _playback is null || Player.StreamPaused)
            return false;
        _pushed.Read(samples, Heard - _from, Oscilloscope.Step(_rate, speech: true));
        return true;
    }

    // The stream pushed a block at a time while the generator has room for one, to its end.
    public void Fill()
    {
        if (_speech is null || _playback is null)
            return;
        long end = Frames(_speech.Ticks);
        if (Heard >= end)
        {
            Stop();   // OnStreamEnd: all of it taken
            return;
        }
        if (_from + _pushed.Count >= end || _playback.GetFramesAvailable() < Push)
            return;
        long began = Stopwatch.GetTimestamp();
        while (_from + _pushed.Count < end && _playback.GetFramesAvailable() >= Push)
        {
            Array.Clear(_block);
            Mix(_from + _pushed.Count);
            _playback.PushBuffer(_block);
            foreach (var f in _block)
                _pushed.Add((int)(f.X * 32767));   // the clips are mono: one ear's
        }
        _fillMs = Math.Max(_fillMs, Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    // The block from the stream's frame <at>: each clip that's in it decoded into its place, silence elsewhere.
    private void Mix(long at)
    {
        int done = 0;
        while (done < Push && _piece < _speech!.Pieces.Count)
        {
            var piece = _speech.Pieces[_piece];
            long start = Frames(piece.Start), stop = Frames(piece.End);
            long now = at + done;
            if (now < start)
            {
                done = (int)Math.Min(Push, done + start - now);
                continue;
            }
            int take = (int)Math.Min(Push - done, stop - now);
            if (take > 0)
            {
                if (!_opened)
                    Open(piece, piece.From + (now - start) / (double)_rate);
                if (_clip is not null)
                {
                    var frames = _clip.MixAudio(1f, take);   // fewer at the clip's end
                    Array.Copy(frames, 0, _block, done, Math.Min(frames.Length, take));
                }
                done += take;
            }
            if (at + done >= stop)
            {
                CloseClip();
                ++_piece;
            }
        }
    }

    private void Open(SpeechPiece piece, double from)
    {
        long began = Stopwatch.GetTimestamp();
        _opened = true;
        try
        {
            using var stream = AudioStreamOggVorbis.LoadFromBuffer(_content.ReadFile(piece.Clip.Path));
            _clip = stream?.InstantiatePlayback();
            if (_clip is null)
                _problem($"The voice clip {piece.Clip.Name} couldn't be decoded.");
            else
                _clip.Start(from);
        }
        catch (ContentPackageException e)
        {
            _problem($"The voice clip {piece.Clip.Name} couldn't be read: {e.Message}");
        }
        _clipsOpened++;
        _openMs = Math.Max(_openMs, Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    public Dictionary<string, object?> Report() => new()
    {
        ["playing"] = Player.Playing,
        ["paused"] = Player.StreamPaused,
        ["at"] = At?.At,
        ["ticks"] = _speech?.Ticks,
        ["frames_pushed"] = _pushed.Count,
        ["skips"] = _playback?.GetSkips(),
        ["streams"] = _streams,
        ["clips_opened"] = _clipsOpened,
        ["longest_open_ms"] = _openMs,
        ["longest_fill_ms"] = _fillMs,
        ["longest_start_ms"] = _startMs,
    };
}
