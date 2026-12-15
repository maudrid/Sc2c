// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/pstarmap.c: the
// autopilot set on the star map, and cleared as it closes when it's the
// ship's own place), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Uqm;

namespace Crateris.Core.World;

/// <summary>
/// The autopilot (stage 6b item 1, co-op rule 10): each ship's own
/// (<see cref="Hyperspace.HyperFlight.Autopilot"/>), run by the host. It
/// flies the ship in hyperspace, QuasiSpace and systems
/// (<c>StepHyperspace</c>, <c>StepSystem</c>) and is cleared where UQM
/// clears it: the keys, arriving, the point off the locked heading, a fresh
/// entry into a system (<c>EnterSystem</c>) and every QuasiSpace crossing
/// (<c>EndCrossing</c>, <c>PutInQuasiSpace</c>); the port clears it too on
/// the Chmmr's move of the bomb ship (<c>MoveBombShip</c>, reading (fo)) and
/// when the ship is destroyed (<see cref="PlayerShip.Destroyed"/>, reading
/// (fu)). Meetings, battles, orbits, loads and a player leaving and
/// rejoining keep it.
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// Sets a player's autopilot to a universe point of their ship's space
    /// (hyperspace's or QuasiSpace's), as the star map's Enter and its
    /// closing do: a point at the ship's own place (in a system, its star's;
    /// elsewhere its universe place) is taken as a clear, and either way
    /// the heading is unlocked (<see cref="Hyperspace.HyperFlight.SetAutopilot"/>).
    /// Returns whether an autopilot is set. The checks of where the ship
    /// may set one (in flight or orbit, nothing in the way) are the message's
    /// (6b item 2): here only the point's range, 0 to MAX_X_UNIVERSE and
    /// MAX_Y_UNIVERSE (ArgumentOutOfRangeException), the player
    /// (ArgumentException), and a destroyed ship, which takes none (reading
    /// (fu): false, nothing set).
    /// </summary>
    public bool SetAutopilot(string id, short x, short y)
    {
        var player = Find(id) ?? throw new ArgumentException($"no player {id}");
        if (x is < 0 or > Units.MaxXUniverse || y is < 0 or > Units.MaxYUniverse)
            throw new ArgumentOutOfRangeException(nameof(x), $"{x}:{y} is outside the universe");
        var ship = player.Ship;
        if (ship.Destroyed)
            return false;
        var flight = ship.Flight;
        (short X, short Y) place = ship.SystemStar is int star && Systems is not null
            ? (Systems.Map.Stars[star].X, Systems.Map.Stars[star].Y)
            : (flight.UniverseX, flight.UniverseY);
        return flight.SetAutopilot(x, y, place);
    }

    /// <summary>
    /// Clears a player's autopilot as the player's own choice (item 2's
    /// clear), unlocking the heading as a new point does (reading (fk);
    /// ArgumentException if there's no such player). The world's own clears
    /// (a system entered, a crossing) leave the status alone, as UQM's do.
    /// </summary>
    public void ClearAutopilot(string id)
    {
        var flight = (Find(id) ?? throw new ArgumentException($"no player {id}")).Ship.Flight;
        flight.ClearAutopilot();
        flight.Status &= unchecked((ushort)~Hyperspace.HyperFlight.StatusAtMaxSpeed);
    }
}
