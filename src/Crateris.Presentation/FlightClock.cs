// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/pl_stuff.c:
// ZoomInPlanetSphere), Copyright Paul Reiche, Fred Ford and Toys for Bob,
// Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using Crateris.Core.Planetside;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// How long this player's lander has been on its way to the planet or back
/// (<see cref="LanderFlight"/>), as it's drawn: the local clock from the
/// first snapshot with the phase, never past the frames the host's world
/// has gone on for, so it stands while the world does (the host's pause, a
/// story talk: the frames are still counted then, and left out here) and
/// goes on from there, nor far behind them.
/// </summary>
public sealed class FlightClock
{
    /// <summary>How many world frames it may be behind the newest snapshot (as <see cref="PlaybackClock"/>, late snapshots smoothed over).</summary>
    public const int MostBehind = 4;

    private long _from, _newest;

    /// <summary>The flight's phase, or null with no lander on its way.</summary>
    public LanderPhase? Phase { get; private set; }

    /// <summary>The seconds since the phase began.</summary>
    public double Seconds { get; private set; }

    /// <summary>The time since the phase began, in UQM's ticks.</summary>
    public int Ticks => (int)(Seconds * Lander.TicksPerSecond);

    /// <summary>
    /// The lander's phase in <paramref name="snapshot"/> (null, or another
    /// than a flight's: none on its way).
    /// </summary>
    public void Follow(LanderPhase? phase, WorldSnapshot snapshot)
    {
        if (phase is not (LanderPhase.Launching or LanderPhase.Returning))
            phase = null;
        long frame = snapshot.Frame;
        if (phase != Phase)
            (Phase, Seconds, _from) = (phase, 0, frame);
        else if (snapshot.HostPaused || snapshot.StoryPause is not null)
            _from += frame - _newest;   // the world stood
        _newest = frame;
    }

    /// <summary>Local time passes.</summary>
    public void Advance(double seconds)
    {
        if (Phase is null)
            return;
        double Reached(long frames) => Math.Max(0, frames) / (double)GameClock.FramesPerSecond;
        Seconds = Math.Clamp(Seconds + seconds, Reached(_newest - _from - MostBehind), Reached(_newest - _from + 1));
    }
}
