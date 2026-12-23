// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Crateris.Core.Content;
using Crateris.Core.Starbase;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// UQM's screen round the space window in flight, orbit, talks and landings:
/// the frame (DrawSISFrame) and the status area at the right with this
/// player's own ship in it (DeltaSISGauges: the captain's and ship's names,
/// the landers, the fuel, the modules, the crew, the storage bays, the
/// host's fleet ships round the flagship) and the date
/// (DrawStatusMessage), drawn again only when what it shows changes.
/// </summary>
public sealed class FlightPanel
{
    private readonly UqmCanvas _canvas;
    private readonly StarbaseScreens _screens;
    private readonly GameStrings _strings;
    private readonly Func<string, int> _raceIndex;
    private string? _shown;

    /// <param name="canvas">A canvas of its own, which <paramref name="screens"/> draws on.</param>
    /// <param name="raceIndex">A race's number, by its name (the fleet's ships' races).</param>
    public FlightPanel(UqmCanvas canvas, StarbaseScreens screens, GameStrings strings, Func<string, int> raceIndex)
    {
        _canvas = canvas;
        _screens = screens;
        _strings = strings;
        _raceIndex = raceIndex;
    }

    /// <summary>
    /// A frame, with the player's ship as their snapshot has it: whether
    /// anything was drawn (on the canvas, to be painted over the picture as
    /// it stands). A snapshot without the ship's modules or hold draws nothing.
    /// </summary>
    /// <param name="crewToBoard">The crew gone to the lander who are still to be seen boarding it (AnimateLanderWarmup): the ship's yet.</param>
    public bool Frame(ShipSnapshot ship, int month, int day, int year, int crewToBoard = 0)
    {
        if (ship is not { Modules: not null, Hold: { } hold })
            return false;
        var fleet = ship.Fleet?.Ships.Select(s => new HangarShip(s.Slot, _raceIndex(s.Race), s.Crew)).ToArray() ?? Array.Empty<HangarShip>();
        var sis = RosterFollower.Sis(ship, hold.Crew + crewToBoard, fleet, _strings);
        string date = SisBoxes.Date(month, day, year, i => _strings[i]);
        string shows = Shows(sis, date);
        if (shows == _shown)
            return false;
        _screens.Ship = sis;
        if (_shown is null)
            _screens.Frame();
        _screens.SummaryStatus(date, date);
        _shown = shows;
        return true;
    }

    // What the status area shows of a ship, as one string to compare.
    private static string Shows(SisState s, string date) => string.Join('\u0001', new[]
    {
        Convert.ToHexString(s.Modules), Convert.ToHexString(s.Drives), Convert.ToHexString(s.Jets), Number(s.Crew),
        Number(s.Fuel / 100), Number(s.Landers), Number(s.MineralMass), s.ShipName, s.Captain, date,
    }.Concat((IEnumerable<string>)(s.Fleet ?? Array.Empty<HangarShip>()).Select(f => Number(f.Race))));

    private static string Number(long n) => n.ToString(CultureInfo.InvariantCulture);
}
