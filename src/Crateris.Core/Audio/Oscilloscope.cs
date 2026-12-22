// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/libs/sound/stream.c:
// GraphForegroundStream), Copyright Paul Reiche, Fred Ford and Toys for
// Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2 or
// later.

namespace Crateris.Core.Audio;

/// <summary>What the oscilloscope draws (GraphForegroundStream's choice): nothing, the speech as it plays, or the music.</summary>
public enum ScopeSource
{
    Blank,
    Speech,
    Music,
}

/// <summary>
/// The communication screen's oscilloscope's curve (stage 6c item 8,
/// question 32), as UQM's GraphForegroundStream works it out: the sound
/// playing now, a sample a column, at a scale that follows how loud the
/// sound has been (a running average of 16 pages of 8 frames' loudest
/// samples, quiet frames not counted), kept from one drawing to the next.
/// </summary>
public sealed class Oscilloscope
{
    private const int DefPageMax = 28000, AgcPageCount = 16, AgcFrameCount = 8, VadMinEnergy = 100;

    private readonly int[] _pages = Enumerable.Repeat(DefPageMax, AgcPageCount).ToArray();
    private int _pageSum = DefPageMax * AgcPageCount, _pageHead, _frameSum, _frames, _average = DefPageMax;

    /// <summary>
    /// How many sample frames apart the columns are: a sample at 11,025 Hz
    /// for speech, four for music, in the source's own rate.
    /// </summary>
    public static int Step(int frequency, bool speech) => Math.Max(1, frequency * (speech ? 1 : 4) / 11025);

    /// <summary>
    /// The curve: for each of the samples (16-bit; a stereo source's two
    /// channels added), its height from 0 to <paramref name="height"/> less 1.
    /// </summary>
    public byte[] Graph(ReadOnlySpan<int> samples, int height)
    {
        var data = new byte[samples.Length];
        if (samples.Length == 0)
            return data;
        int scale = _average / ((height >> 1) >> 1);
        int most = 0;
        long energy = 0;
        for (int i = 0; i < samples.Length; ++i)
        {
            int s = samples[i];
            energy += unchecked(s * s) / 0x10000;
            most = Math.Max(most, Math.Abs(s));
            // A scale of 0 (long near silence) would divide by it, as UQM's does: taken as 1.
            data[i] = (byte)Math.Clamp(s / Math.Max(scale, 1) + (height >> 1), 0, height - 1);
        }
        energy /= samples.Length;
        // Pauses in the speech aren't counted in the average.
        if (energy > VadMinEnergy)
        {
            _frameSum += most;
            if (++_frames == AgcFrameCount)
            {
                _frameSum /= AgcFrameCount;
                _pageSum += _frameSum - _pages[_pageHead];
                _pages[_pageHead] = _frameSum;
                _pageHead = (_pageHead + 1) % AgcPageCount;
                _frameSum = 0;
                _frames = 0;
                _average = _pageSum / AgcPageCount;
            }
        }
        return data;
    }
}
