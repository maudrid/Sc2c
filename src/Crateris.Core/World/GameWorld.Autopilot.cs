// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/pstarmap.c: the
// autopilot set on the star map, and cleared as it closes when it's the
// ship's own place; src/uqm/planets/planets.c: from orbit, an autopilot set
// as the map closes leaves orbit), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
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
/// the Chmmr's move of the bomb ship (<c>MoveBombShip</c>, reading (fo)),
/// when the ship is destroyed (<see cref="PlayerShip.Destroyed"/>, reading
/// (fu)) and as it stops at a wreck (<c>StopAtPlace</c>). Meetings, battles, orbits, loads and a player leaving and
/// rejoining keep it. A player sets it with the star map's messages (6b
/// item 2, <see cref="OnStarMap"/>), which the host checks.
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// A player's star map message (stage 6b item 2, co-op rule 10), checked
    /// as the host takes it: the player in the world with their ship in
    /// flight (hyperspace, QuasiSpace or a system) or in orbit, nothing in the
    /// way (<see cref="StarMapRefusalFor"/>; for a Set, nor a choice at a
    /// wreck just offered). Set and Clear change the
    /// autopilot (<see cref="SetAutopilot"/>, the ship's own place a clear;
    /// <see cref="ClearAutopilot"/>); Closed, in orbit with an autopilot set,
    /// leaves orbit, as UQM's map falls through to Navigate then
    /// (planets.c:413-438: StarMap returns whether one is set, whenever it
    /// was set; reading (fx)), refused with the lander down; Opened, outside
    /// QuasiSpace, updates the player's known spheres (stage 6b item 4,
    /// rule 12: StarMap's UpdateMap while ARILOU_SPACE_SIDE is 1 or less,
    /// <see cref="Story.StoryState.UpdateMap"/>; the walk is the client's).
    /// Returns the refusal, or
    /// <see cref="StarMapRefusal.None"/> for a message taken (a Closed out of
    /// orbit, or with no autopilot, is taken and does nothing, as UQM's map
    /// closing in flight does nothing more).
    /// <para>
    /// A message that comes under the host's pause or a story's (a guest's
    /// map closed before the guest saw the pause start), or while one of the
    /// player's is held, is held (<see cref="StarMapRefusal.Held"/>) and
    /// taken as the pause lifts, in the order they came, checked then
    /// (stage 6b item 7's reading (hz)): so a Closed in orbit after a Set
    /// taken still leaves orbit, as the map's Enter and closing asked, and a
    /// Set the guest's map shows isn't dropped unseen. The client's map
    /// takes no keys under either pause, as the flight menus wait for the
    /// host's; the hold covers the messages already on their way.
    /// </para>
    /// </summary>
    public StarMapRefusal OnStarMap(string id, StarMapMessage message)
    {
        if (Find(id) is not { InWorld: true } player)
            return StarMapRefusal.NotInGame;
        if (!GameOver && (HostPaused || StoryPaused || _heldStarMap.Exists(h => h.Id == id)))
        {
            _heldStarMap.Add((id, message));
            return StarMapRefusal.Held;
        }
        if (message.Kind == StarMapMessageKind.Closed && (player.Ship.Ip?.Orbit is null || player.Ship.Flight.Autopilot is null))
            return StarMapRefusal.None;   // closed in flight, or with none set: nothing more (the own place's clear was the set's)
        if (StarMapRefusalFor(player) is var refusal && refusal != StarMapRefusal.None)
            return refusal;
        // On its way as the ship stopped at a wreck: it would fly the ship on from under the choice there. Not once the
        // choice is made (HeldUntil), though it was refused, or a battle joined has no room yet: the menu has closed.
        if (message.Kind == StarMapMessageKind.Set && StopOf(player) is { FlyingOn: false } stop && Frame < stop.HeldUntil)
            return StarMapRefusal.InTheWay;
        var ship = player.Ship;
        switch (message.Kind)
        {
            case StarMapMessageKind.Set:
                SetAutopilot(id, message.X, message.Y);   // (a message's point is in the universe: StarMapMessage.Set, Decode)
                break;
            case StarMapMessageKind.Clear:
                ClearAutopilot(id);
                break;
            case StarMapMessageKind.Closed:
                LeaveOrbit(ship);   // planets.c's STARMAP falling through to NAVIGATION
                break;
            case StarMapMessageKind.Opened:
                // pstarmap.c:1598-1599: the spheres are updated only outside QuasiSpace.
                if (ship.ArilouSpaceSide <= 1)
                    Story?.UpdateMap(id);
                break;
        }
        return StarMapRefusal.None;
    }

    // The star map messages held through a pause (reading (hz)), in the order they came, each with its player.
    private readonly List<(string Id, StarMapMessage Message)> _heldStarMap = new();

    /// <summary>The star map messages held through a pause, for tests: each with its player, in order.</summary>
    internal IReadOnlyList<(string Id, StarMapMessage Message)> HeldStarMap => _heldStarMap;

    /// <summary>
    /// The held star map messages taken as the pause lifted (<see cref="OnStarMap"/>),
    /// each with what came of it, since last asked, in order (the host's
    /// session logs them).
    /// </summary>
    public IReadOnlyList<(string Id, StarMapMessage Message, StarMapRefusal Refusal)> TakeReleasedStarMap()
    {
        var all = _releasedStarMap.ToList();
        _releasedStarMap.Clear();
        return all;
    }

    private readonly List<(string Id, StarMapMessage Message, StarMapRefusal Refusal)> _releasedStarMap = new();

    // The pause has lifted (StepFrame, before the players' frame): the star map messages held through it are taken
    // now, in the order they came, each checked as it would have been.
    private void ReleaseStarMap()
    {
        if (_heldStarMap.Count == 0)
            return;
        var held = _heldStarMap.ToList();
        _heldStarMap.Clear();
        foreach (var (id, message) in held)
            _releasedStarMap.Add((id, message, OnStarMap(id, message)));
    }

    /// <summary>
    /// Why a player's star map message is refused now, or <see cref="StarMapRefusal.None"/>:
    /// the game over, the story paused for a talk, the host's own pause (the
    /// flight menus wait for it, so a map couldn't open), a wreck, the ship
    /// not in flight or orbit (in a talk, at the starbase, in a battle), its
    /// lander down (or on its way down or up), or something else in the way:
    /// a meeting, a star entry or crossing playing, the spin back into
    /// hyperspace, the bomb ship held by the Chmmr (where devices are refused
    /// too: <see cref="UseDevice"/>). (A ship on the Talking Pet's journey or
    /// aboard the flagship isn't in the world: <see cref="StarMapRefusal.NotInGame"/>.)
    /// </summary>
    private StarMapRefusal StarMapRefusalFor(Player player)
    {
        var ship = player.Ship;
        if (GameOver)
            return StarMapRefusal.GameOver;
        if (StoryPaused)
            return StarMapRefusal.StoryPaused;
        if (HostPaused)
            return StarMapRefusal.HostPaused;
        if (ship.Destroyed)
            return StarMapRefusal.Wreck;
        if (ship.Activity is not (Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem or Activity.Orbit
                or Activity.Planetside))
            return StarMapRefusal.NotInFlight;
        if (ship.Lander is not null || ship.Hold.LanderOut is not null)
            return StarMapRefusal.LanderDown;
        if (ship.Meeting is not null || ship.Entry is not null || ship.AppearFrames > 0 || BombShipHeld(player))
            return StarMapRefusal.InTheWay;
        return StarMapRefusal.None;
    }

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

/// <summary>Why the host refuses a player's star map message (stage 6b item 2), or None.</summary>
public enum StarMapRefusal
{
    None,
    /// <summary>No such player in the game (or not in the world: away, on the Talking Pet's journey, watching the intro).</summary>
    NotInGame,
    /// <summary>A message of another game than the host's (sent before a load: stage 6a item 4).</summary>
    OtherGame,
    /// <summary>A message that doesn't decode (an unknown kind, a point outside the universe, bytes left over).</summary>
    BadMessage,
    GameOver,
    /// <summary>Not given now (since stage 6b item 7 a message under a pause is held instead: <see cref="Held"/>).</summary>
    StoryPaused,
    /// <summary>Not given now (since stage 6b item 7 a message under a pause is held instead: <see cref="Held"/>).</summary>
    HostPaused,
    /// <summary>Held through the host's or a story's pause, taken as it lifts (reading (hz)).</summary>
    Held,
    /// <summary>The ship is a wreck (reading (fu)).</summary>
    Wreck,
    /// <summary>Not in flight or orbit: in a talk, at the starbase, in a battle.</summary>
    NotInFlight,
    /// <summary>The ship's lander is down (or on its way): planets.c's map is in the orbit menu, which a landing leaves.</summary>
    LanderDown,
    /// <summary>Something else in the way: a meeting, a star entry or crossing, the spin back into hyperspace, the bomb ship held; for a point set, the choice at a wreck.</summary>
    InTheWay,
}
