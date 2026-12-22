// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/pstarmap.c StarMap:
// UpdateMap's walk before the map's first drawing and its input loop),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Hyperspace;
using Crateris.Core.Story;

namespace Crateris.Core.Session;

/// <summary>
/// What the star map asks to be drawn, in order (stage 6b item 7): one of
/// the model's drawings (<see cref="Draw"/>: <see cref="StarMapScreen.Draws"/>),
/// or a redraw of the spheres' walk as the map opens (<see cref="Walk"/>,
/// with the walk's known spheres as they were then, <see cref="Known"/>).
/// Presentation's StarMapDrawing paints each.
/// </summary>
public sealed record StarMapPaint(StarMapDraw? Draw, SphereRedraw? Walk = null, IReadOnlyList<KnownSphere>? Known = null);

/// <summary>
/// What the star map is kept current with each frame (co-op rule 9: the
/// world runs on while it's open): the ship's place (its star's in a
/// system), the host's autopilot for the ship (null none), the fuel on
/// board (hundredths of a unit), whether the Arilou's portal is open
/// (ARILOU_SPACE), and the others on the map (rule 11).
/// </summary>
public readonly record struct StarMapState((short X, short Y) ShipPlace, (short X, short Y)? Autopilot, long Fuel, bool PortalOpen,
    IReadOnlyList<StarMapTarget> Targets);

/// <summary>
/// The star map's frames (stage 6b item 7): UQM's map runs a turn of its
/// input loop each display frame at 60 frames a second, its waits in UQM's
/// ticks (840 a second: a move's sixtieth of a second, 14 ticks, a
/// frame). Its clock is counted, 14 ticks a frame, never read from the
/// wall clock (reading (gd): a frame that came a tick early by the system's
/// jitter would fall short of the map's <see cref="StarMapScreen.WakeAt"/>
/// and lose its turn). The frames are owed by the real time that passes:
/// a frame for each sixtieth of a second, owed from half of one on (so a
/// display at 60 frames a second runs one a frame through its jitter), at
/// most <see cref="MostFrames"/> at once (a stall's frames dropped).
/// </summary>
public sealed class StarMapClock
{
    /// <summary>The map's frames a second (reading (gd)).</summary>
    public const int FramesPerSecond = 60;

    /// <summary>UQM's ticks a frame: ONE_SECOND / 60.</summary>
    public const int FrameTicks = MenuInput.OneSecond / FramesPerSecond;

    /// <summary>The most frames run at once; a longer stall's are dropped.</summary>
    public const int MostFrames = 4;

    private double _owed;

    /// <summary>The map's time, in UQM's ticks: <see cref="FrameTicks"/> on at each frame.</summary>
    public long Now { get; private set; }

    /// <summary>The frames owed after <paramref name="seconds"/> more of real time; each moves <see cref="Now"/> on as it's taken (<see cref="Tick"/>).</summary>
    public int Due(double seconds)
    {
        _owed += Math.Max(0, seconds) * FramesPerSecond;
        int due = 0;
        while (_owed >= 0.5 && due < MostFrames)
        {
            _owed -= 1;
            ++due;
        }
        if (_owed >= 0.5)
            _owed = 0;   // a stall: its frames are dropped
        return due;
    }

    /// <summary>A frame: the time <see cref="FrameTicks"/> on.</summary>
    public long Tick() => Now += FrameTicks;

    /// <summary>Nothing owed (the map opening, or waiting under a pause).</summary>
    public void Reset() => _owed = 0;
}

/// <summary>
/// A player's star map on their own client (stage 6b item 7): the model
/// (<see cref="StarMapScreen"/>) with the spheres' walk before its first
/// turn, as UQM's StarMap runs UpdateMap before its first drawing and its
/// input loop (pstarmap.c:1593-1617), kept current each frame from the
/// world (<see cref="StarMapState"/>), and what it asks to be drawn
/// (<see cref="TakePaints"/>). One for the player's whole game, so the
/// flash's statics and the clock run on from one opening to the next as
/// UQM's do. The session (<see cref="PlayerSession"/>) opens it, gives it
/// the keys and frames, and sends the host what comes of them.
/// </summary>
public sealed class PlayerStarMap
{
    private readonly List<StarMapPaint> _paints = new();
    private IReadOnlyList<StarMapDraw> _opening = Array.Empty<StarMapDraw>();
    private SphereWalk? _walk;
    private (short X, short Y)? _hostAutopilot;

    public PlayerStarMap(StarMapScreen screen) => Screen = screen;

    /// <summary>The model.</summary>
    public StarMapScreen Screen { get; }

    /// <summary>The map's frames and time.</summary>
    public StarMapClock Clock { get; } = new();

    /// <summary>Whether the map is open (the walk going on, or its turns).</summary>
    public bool IsOpen => Screen.IsOpen;

    /// <summary>Whether the spheres' walk is going on (the map's turns wait for its end).</summary>
    public bool Walking => _walk is not null;

    /// <summary>
    /// The known spheres the map draws (a race's at its races.h index):
    /// the walk's end once it's over (the actual spheres), else as they were
    /// at the opening (QuasiSpace's map draws none).
    /// </summary>
    public IReadOnlyList<KnownSphere> Spheres { get; private set; } = Array.Empty<KnownSphere>();

    /// <summary>
    /// The map opens at the clock's time (StarMap's start): the model
    /// (<see cref="StarMapScreen.Open"/>, which flushes the keys as UpdateMap
    /// does as it starts), its fuel set first; then the spheres' walk, one
    /// redraw a frame (<paramref name="walk"/>; none in QuasiSpace), the
    /// map's opening drawing following it.
    /// </summary>
    /// <param name="spheres">The player's known spheres as the map opens (drawn if there's no walk).</param>
    public void Open(StarMapState state, bool quasiSpace, SphereWalk? walk, IReadOnlyList<KnownSphere> spheres)
    {
        Clock.Reset();
        _paints.Clear();
        Screen.Fuel = state.Fuel;
        Screen.Targets = state.Targets;
        Screen.Open(Clock.Now, state.ShipPlace, state.Autopilot, quasiSpace, state.PortalOpen);
        _hostAutopilot = state.Autopilot;
        _opening = Screen.Draws.ToList();
        Spheres = spheres;
        _walk = walk;
        if (walk is null)
            Paint(_opening);
    }

    /// <summary>
    /// The menu sounds the last frame played, in order (stage 6c item 7:
    /// <see cref="StarMapScreen.Sounds"/>); none while the spheres walk,
    /// whose keys only cut it short (AnyButtonPress).
    /// </summary>
    public IReadOnlyList<MenuSound> Sounds { get; private set; } = Array.Empty<MenuSound>();

    /// <summary>
    /// A frame of the open map (the clock <see cref="StarMapClock.FrameTicks"/>
    /// on), the world as it is now: during the walk its next redraw, any
    /// key held or pressed cutting it short (AnyButtonPress), and at its end
    /// the map's opening drawing; after it, a turn of the map's input loop
    /// (<see cref="StarMapScreen.Step"/>). The host's autopilot is copied
    /// into the map only when it changes (a guest's Enter isn't overwritten
    /// before the host's echo comes).
    /// </summary>
    public StarMapStep Frame(StarMapState state)
    {
        Sounds = Array.Empty<MenuSound>();
        if (!IsOpen)
            return StarMapStep.None;
        long now = Clock.Tick();
        Keep(state);
        if (_walk is { } walk)
        {
            Screen.Input.Update(now);
            if (walk.Frame(Screen.Input.Current != Session.MenuKeys.None) is { } redraw)
            {
                _paints.Add(new StarMapPaint(null, redraw, walk.Known.ToArray()));
                return StarMapStep.None;
            }
            _walk = null;
            Spheres = walk.Known.ToArray();
            Paint(_opening);
            Screen.WalkEnded(now);
            return StarMapStep.None;
        }
        var step = Screen.Step(now);
        Sounds = Screen.Sounds.ToArray();
        Paint(Screen.Draws);
        return step;
    }

    /// <summary>
    /// The map closes at once (the ship has left flight, co-op rule 9:
    /// <see cref="StarMapScreen.Close"/>, UQM's CHECK_ABORT), the world as
    /// it is now; a walk going on is given up (the copy's the host's).
    /// </summary>
    public StarMapStep Close(StarMapState state)
    {
        if (!IsOpen)
            return StarMapStep.None;
        Keep(state);
        _walk = null;
        return Screen.Close(Clock.Now);
    }

    // The live state into the model (rule 9): the ship's place, fuel, the portal and the others each frame; the host's
    // autopilot only when the host's changes.
    private void Keep(StarMapState state)
    {
        Screen.ShipPlace = state.ShipPlace;
        Screen.Fuel = state.Fuel;
        Screen.PortalOpen = state.PortalOpen;
        Screen.Targets = state.Targets;
        if (state.Autopilot != _hostAutopilot)
        {
            _hostAutopilot = state.Autopilot;
            Screen.Autopilot = state.Autopilot;
        }
    }

    private void Paint(IEnumerable<StarMapDraw> draws)
    {
        foreach (var d in draws)
            _paints.Add(new StarMapPaint(d));
    }

    /// <summary>What the map has asked to be drawn since last asked, in order (each once).</summary>
    public IReadOnlyList<StarMapPaint> TakePaints()
    {
        var all = _paints.ToList();
        _paints.Clear();
        return all;
    }
}
