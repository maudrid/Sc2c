// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (sis.c DrawAutoPilotMessage: AUTO-PILOT
// or OUT OF FUEL in flight), Copyright Paul Reiche, Fred Ford and Toys for
// Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>
/// The autopilot on the client (stage 6b item 2): the star map's messages
/// to the host (the map's opening and closing, the autopilot set or
/// cleared), and the AUTO-PILOT and OUT OF FUEL words. The map itself is
/// 6b items 3 and 7's: until then a script's steps send the messages.
/// </summary>
public sealed partial class PlayerSession
{
    private readonly Queue<StarMapMessage> _starMap = new();
    private readonly Dictionary<string, (short X, short Y)?> _seenAutopilot = new();

    /// <summary>
    /// The player's star map opens: the host is told (outside QuasiSpace it
    /// sets their known spheres to the actual ones, rule 12), and the
    /// spheres' walk from the known values to the actual ones starts
    /// (<see cref="SphereWalk"/>, <see cref="NewSphereWalk"/>: none in
    /// QuasiSpace), for the map's view to step a redraw a frame (6b item 7).
    /// </summary>
    public void OpenStarMap()
    {
        SphereWalk = NewSphereWalk();
        SendStarMap(StarMapMessage.Opened);
    }

    /// <summary>The spheres' walk of the player's last map opening (<see cref="OpenStarMap"/>), or null.</summary>
    public Hyperspace.SphereWalk? SphereWalk { get; private set; }

    /// <summary>The player's star map closes (the host is told: from orbit, an autopilot set leaves orbit, rule 10).</summary>
    public void CloseStarMap() => SendStarMap(StarMapMessage.Closed);

    /// <summary>The player sets the autopilot to a universe point of their space (the map's Enter; their own place a clear).</summary>
    public void SetAutopilot(short x, short y) => SendStarMap(StarMapMessage.Set(x, y));

    /// <summary>The player clears the autopilot.</summary>
    public void ClearAutopilot() => SendStarMap(StarMapMessage.Clear);

    private void SendStarMap(StarMapMessage message)
    {
        _starMap.Enqueue(message);
        Log($"Star map: {message}");
    }

    /// <summary>The star map messages to send to the host, each once, in order (protocol 53).</summary>
    public IReadOnlyList<StarMapMessage> TakeStarMapMessages()
    {
        var all = _starMap.ToList();
        _starMap.Clear();
        return all;
    }

    /// <summary>
    /// The message box's words in flight (DrawAutoPilotMessage, sis.c:1528-1584):
    /// "OUT OF FUEL" with no fuel aboard, whether or not an autopilot is set,
    /// else "AUTO-PILOT" while one is; null otherwise, and out of flight
    /// (UQM draws them in hyperspace's and QuasiSpace's frames and a
    /// system's, not in orbit, and not for a lost flagship, CrewEnlisted ~0:
    /// here a wreck). UQM's game strings, NAVIGATION_STRING_BASE + 2 and 3.
    /// The report's (the network test reads them); the game draws them
    /// blinking in the message box (6b item 6: Presentation's FlightBoxes,
    /// from the ship in the snapshot), no longer in the status panel.
    /// </summary>
    public string? AutopilotWords()
    {
        if (Me is not { Wrecked: false, Activity: Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem } me)
            return null;
        if (me.Fuel == 0)
            return _names?.GameString(GameStrings.NavigationBase + 2) ?? "OUT OF FUEL";
        return me.Autopilot is not null ? _names?.GameString(GameStrings.NavigationBase + 3) ?? "AUTO-PILOT" : null;
    }

    private Story.PlayerSpheres? _seenSpheres;

    // This player's known spheres as the snapshots show them, logged as they change (the network test reads it: stage
    // 6b item 4): each race tracked in their copy, by its number, at its known strength and centre.
    private void NoteSpheres(WorldSnapshot snapshot)
    {
        var now = snapshot.SpheresOf(PlayerId);
        if (Equals(now, _seenSpheres))
            return;
        _seenSpheres = now;
        Log("Known spheres: " + (now is null ? "none"
            : string.Join("; ", now.Known.Select(k => $"race {k.Race} {k.Strength} at {k.X}:{k.Y}"))) + $" at frame {snapshot.Frame}");
    }

    // Each ship's autopilot as the snapshots show it, logged as it changes (the network test reads it: stage 6b item 2).
    private void NoteAutopilots(WorldSnapshot snapshot)
    {
        foreach (var s in snapshot.Ships)
        {
            bool seen = _seenAutopilot.TryGetValue(s.Id, out var last);
            if (seen ? last == s.Autopilot : s.Autopilot is null)
            {
                _seenAutopilot[s.Id] = s.Autopilot;
                continue;
            }
            _seenAutopilot[s.Id] = s.Autopilot;
            Log((s.Autopilot is { } to ? $"Saw {s.Id}'s autopilot set to {to.X}:{to.Y}" : $"Saw {s.Id}'s autopilot off")
                + $" at frame {snapshot.Frame}, the ship at {s.UniverseX}:{s.UniverseY}");
        }
    }
}
