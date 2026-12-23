// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Follows The Ur-Quan Masters 0.8.0 (the SIS boxes' callers: starcon.c's
// activity loop and on_battle_frame, hyper.c's LoadHyperspace and
// SeedUniverse, solarsys.c's ExploreSolarSys, DrawInnerSystem,
// DrawOuterSystem and IP frame, planets.c's orbit, comm.c's and
// encount.c's redraw on leaving, clock.c's day, pstarmap.c's StarMap and
// its readout), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using Crateris.Core.Content;
using Crateris.Core.Hyperspace;

namespace Crateris.Presentation;

/// <summary>Where a player's flight boxes are (<see cref="FlightBoxState"/>).</summary>
public enum FlightView
{
    /// <summary>A screen of its own (a talk, an encounter, a battle, the starbase, the lander...): nothing drawn.</summary>
    None,
    Hyperspace,
    QuasiSpace,
    /// <summary>A system's outer view: the title the star's coordinates.</summary>
    OuterSystem,
    /// <summary>A planet's inner system: the title the planet's name.</summary>
    InnerSystem,
    /// <summary>In orbit: the title the planet's name, no blink.</summary>
    Orbit,
}

/// <summary>
/// The star map's readout as its model last drew it (<see cref="StarMapScreen.Title"/>,
/// <see cref="StarMapScreen.Message"/>, <see cref="StarMapScreen.Status"/>):
/// each null for nothing drawn since the map opened; and whether the
/// message box flashes (<see cref="StarMapScreen.MessageFlashing"/>: the
/// search's DSME_SETFR and DSME_CLEARFR as the model's message calls left
/// it, a turn's last message not always carrying the flag that cleared it).
/// </summary>
public sealed record StarMapReadout(string? Title, SisMessage? Message, string? Status, bool Flashing = false);

/// <summary>
/// A player's ship as its flight boxes show it, a frame: the view, the
/// universe point the title shows (the ship's in hyperspace and
/// QuasiSpace, the star's in a system), the system's name
/// (<paramref name="Cluster"/>, GetClusterName) and the planet's
/// (<paramref name="Planet"/>, GLOBAL_SIS (PlanetName)), the autopilot set,
/// no fuel aboard, the flagship lost (a wreck), the date, and the star
/// map's readout while the player's map is open (null closed).
/// </summary>
public sealed record FlightBoxState(FlightView View, (short X, short Y) Universe, string Cluster, string Planet,
    bool Autopilot, bool OutOfFuel, bool Lost, int Month, int Day, int Year, StarMapReadout? Map = null);

/// <summary>
/// A player's SIS boxes in flight (stage 6b item 6): what UQM's callers of
/// sis.c draw in the title, message and status boxes as the player's ship
/// flies, each frame given as a <see cref="FlightBoxState"/>
/// (<see cref="Frame"/>), drawn through the <see cref="SisBoxes"/>
/// functions onto a canvas whose picture is kept between frames (a box
/// shows what was last drawn in it, as UQM's screen does). The event
/// methods are the callers' sequences (golden/sisboxes.c's composite
/// steps); <see cref="Frame"/> calls them as the state changes. Each
/// client keeps one for its own player, from its snapshot.
/// </summary>
public sealed class FlightBoxes
{
    private readonly Func<int, string> _gs;
    private readonly UqmFont? _tiny;
    private FlightView _view = FlightView.None;
    private (short X, short Y)? _stamp;   // GLOBAL (ShipStamp.origin) in hyperspace: SeedUniverse's last place
    private (int Month, int Day, int Year)? _date;
    private StarMapReadout? _map;   // what of the map's readout is drawn, while it's open

    public FlightBoxes(Func<int, string> gameString, UqmFont? tiny = null)
    {
        _gs = gameString;
        _tiny = tiny;
    }

    /// <summary>DrawAutoPilotMessage's statics.</summary>
    public AutopilotMessage Blink { get; } = new();

    /// <summary>The message box's flashing highlight (the map's search: DSME_SETFR), in the screen's pixels, or null.</summary>
    public URect? Flash { get; private set; }

    /// <summary>
    /// A frame at <paramref name="now"/> (UQM's ticks): the boxes drawn as
    /// UQM's callers draw them for the change from the last frame's state.
    /// </summary>
    public void Frame(UqmCanvas c, FlightBoxState s, long now)
    {
        var from = _view;
        _view = s.View;
        if (s.View == FlightView.None)
        {   // an activity over: starcon.c:288's SetFlashRect (NULL)
            _map = null;
            Flash = null;
            return;
        }
        string place = PlaceMessage(s);
        bool fromFlight = from != FlightView.None;
        bool hyper = s.View is FlightView.Hyperspace or FlightView.QuasiSpace;
        if (s.View != from)
        {
            if (!fromFlight)
            {   // back from a screen of its own (or the first frame): comm.c's and encount.c's redraw, and the status area
                if (s.View == FlightView.InnerSystem || s.View == FlightView.Orbit)
                    ReturnInner(c, place, s.Planet);
                else
                    Return(c, place, s.Universe, hyper);
                Day(c, s.Month, s.Day, s.Year);
            }
            switch (s.View)
            {
                case FlightView.Hyperspace or FlightView.QuasiSpace:
                    EnterHyperspace(c, place, s.Autopilot);
                    break;
                case FlightView.OuterSystem when from is FlightView.InnerSystem or FlightView.Orbit:
                    Outer(c, s.Universe);
                    break;
                case FlightView.OuterSystem:
                    EnterSystem(c, place, s.Universe);
                    break;
                case FlightView.InnerSystem when from == FlightView.OuterSystem:
                    Inner(c, s.Planet);
                    break;
                case FlightView.InnerSystem when from == FlightView.Orbit:
                    LeaveOrbit(c, s.Planet);
                    break;
                case FlightView.InnerSystem:
                    EnterInner(c, place, s.Planet);
                    break;
                case FlightView.Orbit:
                    EnterOrbit(c, place, s.Planet);
                    break;
            }
        }
        if (s.Map is { } map)
        {   // the map's readout: what it draws, as it draws it (no blink, title or day meanwhile)
            MapReadout(c, map);
            return;
        }
        if (_map is not null)
        {
            _map = null;
            MapClosed(c, s.Universe, place, s.Month, s.Day, s.Year);
            switch (s.View)
            {   // the menu's redraw after StarMap
                case FlightView.OuterSystem:
                    Outer(c, s.Universe);   // solarsys.c:1940-1945's TransitionSystemIn: DrawOuterSystem
                    break;
                case FlightView.InnerSystem:
                    Inner(c, s.Planet);   // the same: DrawInnerSystem
                    break;
                case FlightView.Orbit:
                    // planets.c:430-432: DrawOrbitalDisplay (DRAW_ORBITAL_FULL). UQM's menu leaves orbit instead when
                    // the map set an autopilot; here it's drawn all the same, since the snapshot's autopilot may not
                    // be what the host does (a guest's clear not yet echoed, a Closed refused under a pause) and the
                    // ship may stay; if it leaves, LeaveOrbit draws the same title, the picture UQM's.
                    EnterOrbit(c, place, s.Planet);
                    break;
            }   // hyperspace's menu draws nothing more (hyper.c:1664-1666)
        }
        if (_date != (s.Month, s.Day, s.Year))
            Day(c, s.Month, s.Day, s.Year);
        if (hyper)
            HyperFrame(c, now, s.Universe, s.Autopilot, s.OutOfFuel, !s.Lost, place);
        else if (s.View != FlightView.Orbit)
            Blink.Draw(c, now, s.Autopilot, s.OutOfFuel, !s.Lost, place, _gs);
    }

    /// <summary>The starbase commander's talk (comm.c, with the starbase the player's): "Starbase Commander" and "Starbase".</summary>
    public void Commander(UqmCanvas c)
    {
        SisBoxes.Message(c, _gs(GameStrings.StarbaseBase + 1));
        SisBoxes.Title(c, _gs(GameStrings.StarbaseBase));
    }

    /// <summary>Another screen's with nothing left by the flight (comm.c's default titles): the place's name and the planet's.</summary>
    public void Place(UqmCanvas c, SisPlace place, string cluster, string planet)
    {
        SisBoxes.Message(c, SisBoxes.PlaceMessage(place, cluster, _gs));
        SisBoxes.Title(c, planet);
    }

    private string PlaceMessage(FlightBoxState s) => SisBoxes.PlaceMessage(s.View switch
    {
        FlightView.Hyperspace => SisPlace.Hyperspace,
        FlightView.QuasiSpace => SisPlace.QuasiSpace,
        FlightView.OuterSystem or FlightView.InnerSystem or FlightView.Orbit => SisPlace.System,
        _ => SisPlace.Other,
    }, s.Cluster, _gs);

    // ---------------------------------------------------------------- the callers' sequences

    /// <summary>
    /// Entering hyperspace or QuasiSpace (starcon.c:279-284 then
    /// LoadHyperspace, hyper.c:352-355): DrawAutoPilotMessage (TRUE), then
    /// the place's message only with no autopilot set; the title waits for
    /// the first frame (ShipStamp.origin, a place on the system's screen
    /// before, isn't the ship's).
    /// </summary>
    public void EnterHyperspace(UqmCanvas c, string placeMessage, bool autopilot)
    {
        Blink.Reset();
        if (!autopilot)
            SisBoxes.Message(c, placeMessage);
        _stamp = null;
    }

    /// <summary>
    /// A hyperspace frame (on_battle_frame, starcon.c:84-90): SeedUniverse's
    /// title when the ship's place differs from the last drawn
    /// (hyper.c:1614-1619), then DrawAutoPilotMessage (FALSE).
    /// </summary>
    public void HyperFrame(UqmCanvas c, long now, (short X, short Y) universe, bool autopilot, bool outOfFuel, bool canDraw,
        string placeMessage)
    {
        if (_stamp != universe)
        {
            _stamp = universe;
            SisBoxes.HyperCoords(c, universe);
        }
        Blink.Draw(c, now, autopilot, outOfFuel, canDraw, placeMessage, _gs);
    }

    /// <summary>
    /// Entering a system's outer view (starcon.c:270-275, then
    /// ExploreSolarSys, solarsys.c:1379 and DrawOuterSystem, :1218):
    /// DrawAutoPilotMessage (TRUE), the system's name, the star's coordinates.
    /// </summary>
    public void EnterSystem(UqmCanvas c, string placeMessage, (short X, short Y) star)
    {
        Blink.Reset();
        SisBoxes.Message(c, placeMessage);
        SisBoxes.HyperCoords(c, star);
    }

    /// <summary>Entering a system in a planet's inner system (DrawInnerSystem's title, solarsys.c:1210).</summary>
    public void EnterInner(UqmCanvas c, string placeMessage, string planet)
    {
        Blink.Reset();
        SisBoxes.Message(c, placeMessage);
        SisBoxes.Title(c, planet);
    }

    /// <summary>The outer view's title (DrawOuterSystem: leaving an inner system).</summary>
    public void Outer(UqmCanvas c, (short X, short Y) star) => SisBoxes.HyperCoords(c, star);

    /// <summary>The inner system's title (DrawInnerSystem: entering it from the outer view).</summary>
    public void Inner(UqmCanvas c, string planet) => SisBoxes.Title(c, planet);

    /// <summary>
    /// Back from a screen of its own (comm.c:1329-1333, encount.c:569-573):
    /// the place's message, then the coordinates (the ship's in hyperspace,
    /// kept as ShipStamp.origin; the star's in a system's outer view).
    /// </summary>
    public void Return(UqmCanvas c, string placeMessage, (short X, short Y) universe, bool hyperspace)
    {
        SisBoxes.Message(c, placeMessage);
        SisBoxes.HyperCoords(c, universe);
        if (hyperspace)
            _stamp = universe;
    }

    /// <summary>Back from a screen of its own at a planet (comm.c:1335): the message, then the planet's name.</summary>
    public void ReturnInner(UqmCanvas c, string placeMessage, string planet)
    {
        SisBoxes.Message(c, placeMessage);
        SisBoxes.Title(c, planet);
    }

    /// <summary>
    /// Out of orbit into the planet's inner system (solarsys.c:1302-1310:
    /// the system reloaded, TransitionSystemIn's DrawInnerSystem): the
    /// planet's name in the title.
    /// </summary>
    public void LeaveOrbit(UqmCanvas c, string planet) => SisBoxes.Title(c, planet);

    /// <summary>Into orbit (planets.c:200-201): the system's name, the planet's.</summary>
    public void EnterOrbit(UqmCanvas c, string placeMessage, string planet)
    {
        SisBoxes.Message(c, placeMessage);
        SisBoxes.Title(c, planet);
    }

    /// <summary>
    /// The star map closed (pstarmap.c:1620-1622): the coordinates of the
    /// ship's place (its star's in a system), the place's message, the date;
    /// the search's flashing stopped. The menu that opened it draws its
    /// view again at once (<see cref="Frame"/>: a system's outer view its
    /// coordinates, an inner system its planet's name, orbit its message
    /// and planet's name, even with an autopilot set: reading (ht)).
    /// </summary>
    public void MapClosed(UqmCanvas c, (short X, short Y) universe, string placeMessage, int month, int day, int year)
    {
        SisBoxes.HyperCoords(c, universe);
        SisBoxes.Message(c, placeMessage);
        Day(c, month, day, year);
        Flash = null;
    }

    /// <summary>The day changed (clock.c:84): DrawStatusMessage (NULL), the date.</summary>
    public void Day(UqmCanvas c, int month, int day, int year)
    {
        _date = (month, day, year);
        SisBoxes.Status(c, SisBoxes.Date(month, day, year, _gs));
    }

    /// <summary>
    /// The star map's readout (6b item 7's view gives it each frame the map
    /// is open): each of its parts drawn as the model's drawing of it
    /// changes (UpdateCursorInfo's DrawHyperCoords and DrawSISMessage,
    /// UpdateFuelRequirement's DrawStatusMessage, the search's
    /// DrawSISMessageEx with its cursor, completion and flash).
    /// </summary>
    public void MapReadout(UqmCanvas c, StarMapReadout map)
    {
        var drawn = _map ?? new StarMapReadout(null, null, null);
        if (map.Title is { } title && title != drawn.Title)
            SisBoxes.Title(c, title);
        if (map.Message is { } m && m != drawn.Message)
        {
            URect? flash = null;   // the model's flag says whether it flashes (a turn's flags may have been overwritten)
            SisBoxes.MessageEx(c, _tiny, m.Text, m.CursorPos, m.ExPos, m.Flags, ref flash);
        }
        Flash = map.Flashing ? SisBoxes.MessageRect : null;
        if (map.Status is { } status && status != drawn.Status)
            SisBoxes.Status(c, status);
        _map = map;
    }
}
