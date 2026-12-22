// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/flash.c: a highlight's
// Flash_createHighlight, Flash_setSpeed, Flash_setMergeFactors, Flash_start,
// Flash_process, Flash_setRect, Flash_terminate), Copyright the UQM
// contributors, under the GNU GPL 2 or later.

namespace Crateris.Presentation;

/// <summary>
/// A highlight's flash (flash.c, FlashType_highlight): a rectangle of the
/// screen drawn brighter and as it was in turn, fading between the two or
/// not. It keeps what was there (<see cref="UqmDrawKind.KeepFlash"/>) and
/// draws that at a strength (<see cref="UqmDrawKind.Flash"/>), only when the
/// strength changes; the strengths are flash.c's nine, evenly apart. Times
/// are UQM's ticks.
/// </summary>
public sealed class UqmFlash
{
    /// <summary>DRAW_FACTOR_1: the strength of what was there, as it was.</summary>
    public const int Whole = 0xFF;

    // Flash_DEFAULT_CACHE_SIZE: the strengths there are, the first and the last included.
    private const int Strengths = 9;

    private enum Phase { FadeIn, On, FadeOut, Off }

    private readonly UqmCanvas _c;
    private readonly int _from, _to, _denominator;
    private readonly long[] _times;   // by Phase
    private URect _rect;
    private Phase _phase = Phase.Off;
    private long _phaseAt;            // lastStateTime: 0 as it's made, so its first Process is due at once
    private int _shown;               // lastFrameIndex, -1 for none

    /// <param name="canvas">Drawn on in the context it has then, its rectangles in that context.</param>
    /// <param name="from">Its strength when off, over <paramref name="denominator"/> (Flash_setMergeFactors).</param>
    /// <param name="to">Its strength when on.</param>
    public UqmFlash(UqmCanvas canvas, int from, int to, int denominator, long fadeIn, long on, long fadeOut, long off)
    {
        _c = canvas;
        (_from, _to, _denominator) = (from, to, denominator);
        _times = new[] { fadeIn, on, fadeOut, off };
        if (_times.All(t => t <= 0))
            throw new ArgumentException("a flash takes time", nameof(fadeIn));
    }

    /// <summary>Flash_start, over a rectangle: kept; drawn unless it's as it was.</summary>
    public void Start(URect rect, long now)
    {
        _rect = rect;
        _c.KeepFlash(rect);
        _shown = 0;
        SkipPhases();
        Draw(now);
    }

    /// <summary>Flash_process: drawn anew if its strength is another by now.</summary>
    public void Process(long now)
    {
        if (now >= _phaseAt + _times[(int)_phase])
        {
            _phase = Next(_phase);
            SkipPhases();
            _phaseAt = now;
        }
        Draw(now);
    }

    /// <summary>Flash_setRect: what it flashed put back, another rectangle kept and drawn as the flash stands.</summary>
    public void Move(URect rect, long now)
    {
        _c.Flash(_rect, Whole);
        _rect = rect;
        _c.KeepFlash(rect);
        _shown = -1;
        Draw(now);
    }

    /// <summary>Flash_terminate: what it flashed put back.</summary>
    public void End() => _c.Flash(_rect, Whole);

    private static Phase Next(Phase p) => (Phase)(((int)p + 1) & 3);

    // Flash_fixState: the phases that take no time skipped.
    private void SkipPhases()
    {
        while (_times[(int)_phase] == 0)
            _phase = Next(_phase);
    }

    // Flash_drawCurrentFrame, Flash_drawCachedFrame and Flash_makeFrame's strength.
    private void Draw(long now)
    {
        long part = 0, whole = 1;
        if (_phase == Phase.On)
            part = 1;
        else if (_phase != Phase.Off)
        {
            whole = _times[(int)_phase];
            part = Math.Min(now - _phaseAt, whole);
            if (_phase == Phase.FadeOut)
                part = whole - part;
        }
        int index = (int)(((Strengths - 1) * part + whole / 2) / whole);
        if (index == _shown)
            return;
        _shown = index;
        _c.Flash(_rect, Whole * (index * _to + (Strengths - 1 - index) * _from) / ((Strengths - 1) * _denominator));
    }
}
