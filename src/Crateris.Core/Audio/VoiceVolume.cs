// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/libs/sound/stream.c:
// SetMusicStreamFade, processMusicFade; src/libs/sound/sound.c: FadeMusic;
// src/libs/sound/music.c: SetMusicVolume), Copyright Paul Reiche, Fred
// Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Audio;

/// <summary>
/// A music voice's volume (stage 6c item 6), 0 to 255
/// (<see cref="MusicDirector.NormalVolume"/> to start), on the director's
/// clock (840 ticks a second): set at once (<see cref="Set"/>,
/// SetMusicVolume, or FadeMusic over no time, which ends a fade under way,
/// as the director's own model has it), or faded from where it is to a
/// volume over some ticks (<see cref="Fade"/>, SetMusicStreamFade), its
/// value at any time as processMusicFade works it out:
/// <c>start + delta * elapsed / interval</c> in integers, the elapsed time
/// held at the interval. The gain a voice plays at is the volume over
/// MAX_VOLUME (<see cref="Gain"/>: music.c's SetMusicVolume).
/// </summary>
public sealed class VoiceVolume
{
    /// <summary>MAX_VOLUME.</summary>
    public const int MaxVolume = 255;

    private int _start, _delta;
    private long _startTime, _interval;

    public VoiceVolume(int volume = MusicDirector.NormalVolume) => _start = volume;

    /// <summary>The volume at <paramref name="now"/>.</summary>
    public int At(long now)
    {
        if (_interval == 0)
            return _start;
        long elapsed = Math.Clamp(now - _startTime, 0, _interval);
        return (int)(_start + (long)_delta * elapsed / _interval);
    }

    /// <summary>Whether a fade is still under way at <paramref name="now"/>.</summary>
    public bool Fading(long now) => _interval != 0 && now - _startTime < _interval;

    /// <summary>The volume set at <paramref name="now"/>, a fade under way ended.</summary>
    public void Set(long now, int volume)
    {
        _start = volume;
        _delta = 0;
        _startTime = now;
        _interval = 0;
    }

    /// <summary>
    /// FadeMusic: from the volume at <paramref name="now"/> to
    /// <paramref name="volume"/> over <paramref name="ticks"/> (none or
    /// fewer: set at once, as SetMusicStreamFade rejects it).
    /// </summary>
    public void Fade(long now, int volume, long ticks)
    {
        if (ticks <= 0)
        {
            Set(now, volume);
            return;
        }
        int from = At(now);
        _start = from;
        _delta = volume - from;
        _startTime = now;
        _interval = ticks;
    }

    /// <summary>SetMusicVolume's gain for a volume: over MAX_VOLUME.</summary>
    public static float Gain(int volume) => Math.Clamp(volume, 0, MaxVolume) / (float)MaxVolume;
}
