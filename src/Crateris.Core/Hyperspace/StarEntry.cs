// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (hyper.c init_transition and
// unhyper_transition), Copyright Paul Reiche, Fred Ford and Toys for Bob,
// Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Uqm;

namespace Crateris.Core.Hyperspace;

/// <summary>
/// The flagship's entry into a star, as UQM plays it before the system
/// loads (init_transition, then unhyper_transition each frame): the ship
/// turns clockwise to facing 0, then plays the frames of its hyperspace
/// sheet after the 16 facings, while drifting onto the star at a steady
/// velocity that brings it there in that many frames. The server puts the
/// ship in the system at once (docs/differences.md row 24); clients play
/// this where the ship was.
/// </summary>
public static class StarEntry
{
    private const int Facings = UqmMath.Facings;

    /// <summary>One frame of the entry: the sheet's frame, and where the sprite is in hyperspace's logical units.</summary>
    public readonly record struct Step(int Frame, long X, long Y);

    /// <summary>
    /// init_transition's num_turns: how many frames the entry plays (the
    /// steps of <see cref="Animate"/>): the frames after the facings, and
    /// the turn to facing 0. At least 1 (frameCount &gt; Facings), so UQM's
    /// "if (num_turns == 0)" can't happen.
    /// </summary>
    public static int Turns(int facing, int frameCount)
    {
        if (frameCount <= Facings)
            throw new ArgumentException("the hyperspace flagship has no frames after its facings", nameof(frameCount));
        return frameCount - Facings + UqmMath.NormalizeFacing(Facings - facing);
    }

    // init_transition: the velocity that covers the distance in num_turns frames.
    private static Velocity EntryVelocity(long spriteX, long spriteY, int facing, Star star, int frameCount) =>
        EntryVelocity(spriteX, spriteY, facing, Units.UniverseToLogX(star.X), Units.UniverseToLogY(star.Y), frameCount);

    private static Velocity EntryVelocity(long spriteX, long spriteY, int facing, long toX, long toY, int frameCount)
    {
        short dx = (short)Velocity.WorldToVelocity((int)(toX - spriteX));
        short dy = (short)Velocity.WorldToVelocity((int)(toY - spriteY));
        int turns = Turns(facing, frameCount);
        var velocity = default(Velocity);
        velocity.SetComponents((short)(dx / turns), (short)(dy / turns));
        return velocity;
    }

    /// <summary>
    /// The ship's hyperspace flight as its entry moves it, from contact: a
    /// copy of <paramref name="flight"/> given init_transition's velocity,
    /// which <see cref="HyperFlight.Move"/> then flies a frame at a time
    /// (the ship drifting, the view scrolling after it and the hyperspace
    /// place with the view, as UQM's flagship is still in hyperspace until
    /// the spin's last frame).
    /// </summary>
    public static HyperFlight Spin(HyperFlight flight, Star star, int frameCount)
    {
        var spin = flight.Copy();
        var (x, y) = HyperFlight.SpriteAt(flight.LogX, flight.LogY, flight.ViewX, flight.ViewY);
        spin.Velocity = EntryVelocity(x, y, flight.Facing, star, frameCount);
        return spin;
    }

    /// <summary>
    /// The ship's hyperspace flight as it spins into a group it has touched
    /// (encounter_collision's init_transition, RANDOM_ENCOUNTER_TRANSITION):
    /// as <see cref="Spin(HyperFlight, Star, int)"/>, the drift aimed at
    /// the group's place (<paramref name="toX"/>, <paramref name="toY"/>: its
    /// element's next.location, in hyperspace's logical units).
    /// </summary>
    public static HyperFlight Spin(HyperFlight flight, long toX, long toY, int frameCount)
    {
        var spin = flight.Copy();
        var (x, y) = HyperFlight.SpriteAt(flight.LogX, flight.LogY, flight.ViewX, flight.ViewY);
        spin.Velocity = EntryVelocity(x, y, flight.Facing, toX, toY, frameCount);
        return spin;
    }

    /// <summary>
    /// The frames after contact, one a hyperspace frame, until the system
    /// loads (the frame after the last). <paramref name="frameCount"/> is
    /// the hyperspace flagship sheet's frame count (34 in 0.8.0).
    /// </summary>
    public static IReadOnlyList<Step> Animate(long spriteX, long spriteY, int facing, Star star, int frameCount) =>
        Animate(spriteX, spriteY, facing, Units.UniverseToLogX(star.X), Units.UniverseToLogY(star.Y), frameCount);

    /// <summary>
    /// <see cref="Animate(long, long, int, Star, int)"/> onto a place in
    /// logical units (<paramref name="toX"/>, <paramref name="toY"/>): a
    /// QuasiSpace crossing's (stage 3c item 9), the same spin.
    /// </summary>
    public static IReadOnlyList<Step> Animate(long spriteX, long spriteY, int facing, long toX, long toY, int frameCount)
    {
        var velocity = EntryVelocity(spriteX, spriteY, facing, toX, toY, frameCount);
        var steps = new List<Step>();
        int frame = facing;
        long x = spriteX, y = spriteY;
        while (true)
        {
            // unhyper_transition, then the move (PreProcess).
            if (frame == 0)
                frame += Facings;
            else if (frame < Facings)
                frame = UqmMath.NormalizeFacing(frame + 1);
            else if (++frame == frameCount)
                return steps;
            var (mx, my) = velocity.Next(1);
            x += mx;
            y += my;
            steps.Add(new Step(frame, x, y));
        }
    }
}
