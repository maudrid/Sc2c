// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Presentation;

/// <summary>
/// The communication screen's clock (stage 6c item 8): the real one, less
/// all the time the host has had the game paused, so its lines, speech and
/// animations stand still through a pause and go on from where they were
/// (rule 17; UQM's PauseTrack and ResumeTrack, whose start time moves by
/// the pause).
/// </summary>
public sealed class HeldClock
{
    private long _held;
    private long? _since;

    /// <summary>The clock at the real clock's <paramref name="real"/>, held or not from now on.</summary>
    public long At(long real, bool held)
    {
        if (held)
            _since ??= real;
        else if (_since is { } since)
        {
            _held += real - since;
            _since = null;
        }
        return Of(_since ?? real);
    }

    /// <summary>A time of the real clock's on this one, the pauses so far taken off.</summary>
    public long Of(long real) => real - _held;
}
