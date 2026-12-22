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
using Crateris.Core.Hyperspace;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>Where a key going down goes while the star map is open (<see cref="PlayerSession.StarMapKeyFor"/>).</summary>
public enum StarMapKey
{
    /// <summary>The game's, as with the map closed (the host's pause, or what's over the map).</summary>
    Game,

    /// <summary>The map's (<see cref="PlayerSession.StarMapKeyDown"/>, <see cref="PlayerSession.StarMapType"/>).</summary>
    Map,

    /// <summary>Nowhere: the map waits under the host's pause, and nothing under it gets the key.</summary>
    Nowhere,
}

/// <summary>
/// The autopilot on the client (stage 6b item 2): the star map's messages
/// to the host (the map's opening and closing, the autopilot set or
/// cleared), and the AUTO-PILOT and OUT OF FUEL words. The map itself
/// (stage 6b item 7): opened by the hyperspace, system and orbit menus'
/// Starmap, its keys and frames, kept current with the world, closed by
/// its Esc or as the ship leaves flight, what comes of it sent to the host.
/// </summary>
public sealed partial class PlayerSession
{
    private readonly Queue<StarMapMessage> _starMap = new();
    private readonly Dictionary<string, (short X, short Y)?> _seenAutopilot = new();
    private PlayerStarMap? _map;
    private bool _mapFromOrbit;   // opened from the orbit menu (else the hyperspace or system menu)
    private int _mapPlace;   // FlightPlace as it opened from flight
    private StarMapState _mapState;   // the world as the map last had it

    /// <summary>
    /// The message box's width check for the map's search (Presentation's
    /// StarMapText.MessageFits: the tiny font's), set by the game with the
    /// content; none, every text fits.
    /// </summary>
    public Func<string, bool>? StarMapMessageFits { get; set; }

    /// <summary>A battle marker's race name on the map, by its enemy ship's id (set by the game with the content; none, the id).</summary>
    public Func<string, string>? BattleRaceName { get; set; }

    /// <summary>The player's star map while it's open (stage 6b item 7), else null.</summary>
    public PlayerStarMap? StarMap => _map is { IsOpen: true } map ? map : null;

    /// <summary>Whether the player's star map is open.</summary>
    public bool StarMapOpen => _map?.IsOpen == true;

    /// <summary>
    /// Whether the open map takes the keys and runs its frames: not under
    /// the host's pause or a story's (the map waits, as the flight menus wait
    /// for the host's; reading (hz)), nor under "Really Quit?", the giving
    /// or rescue screen, or a talk shown.
    /// </summary>
    public bool StarMapHasKeys => StarMapOpen && !HostPaused && !StoryPaused && !TalkShown && QuitBox is null && Trade is null
        && Rescue is null && GameMenu is null;

    /// <summary>
    /// The map's readout for the SIS boxes each frame it's open (stage 6b
    /// item 6's <c>StarMapReadout</c>): the title, message and status
    /// line's words and the message box's flash; null while it's closed.
    /// </summary>
    public (string? Title, SisMessage? Message, string? Status, bool Flashing)? StarMapReadout =>
        StarMap is { Screen: var m } ? (m.Title, m.Message, m.Status, m.MessageFlashing) : null;

    /// <summary>A key menu.key binds goes down on the map (<see cref="MenuKeyBindings.Of"/>: a first press, not the system's repeat).</summary>
    public void StarMapKeyDown(MenuKeys bound)
    {
        if (StarMapHasKeys && bound != MenuKeys.None)
            _map!.Screen.Input.KeyDown(bound);
    }

    /// <summary>
    /// A key comes up: taken whether the map is open or not (UQM's input
    /// sees every key come up), so a key let go under a pause, or the one
    /// that closed the map let go after it, isn't left held for the next
    /// opening (QuasiSpace's map doesn't flush the keys as it opens: review
    /// round 1).
    /// </summary>
    public void StarMapKeyUp(MenuKeys bound)
    {
        if (_map is { } map && bound != MenuKeys.None)
            map.Screen.Input.KeyUp(bound);
    }

    /// <summary>
    /// What the open map does with a key going down in the game (stage 6b
    /// item 7; review round 1 moved it here from the view to test it):
    /// <paramref name="pauseKey"/> is P or Pause, <paramref name="host"/>
    /// whether this is the host's game. P or Pause is the host's pause
    /// (<see cref="StarMapKey.Game"/>) outside the search, and always while
    /// the host's pause is on (so it can always be lifted, the search open
    /// or not); otherwise the map takes the key while it has the keys
    /// (<see cref="StarMapHasKeys"/>), and under the host's pause alone
    /// (nothing over the map: no story pause, talk, giving or rescue screen)
    /// the key goes nowhere (<see cref="StarMapKey.Nowhere"/>: the map
    /// waits, as the flight menus do, and the menu or ship under it get
    /// none); else it's the game's (what's over the map takes it).
    /// </summary>
    public StarMapKey StarMapKeyFor(bool pauseKey, bool host)
    {
        if (!StarMapOpen)
            return StarMapKey.Game;
        if (pauseKey && host && (HostPaused || _map!.Screen.Searching != true))
            return StarMapKey.Game;
        if (StarMapHasKeys)
            return StarMapKey.Map;
        if (HostPaused && !StoryPaused && !TalkShown && Rescue is null && Trade is null)
            return StarMapKey.Nowhere;
        return StarMapKey.Game;
    }

    /// <summary>Text typed on the map (the search's).</summary>
    public void StarMapType(string text)
    {
        if (StarMapHasKeys)
            _map!.Screen.Input.Type(text);
    }

    /// <summary>The keys held come up elsewhere (the window losing the focus): none is left held on the map, open or not.</summary>
    public void StarMapLetGo() => _map?.Screen.Input.Flush();

    // The menus' Starmap (planets.c's, hyper.c's and solarsys.c's STARMAP): the map opens over the menu, the host told
    // (OpenStarMap: the spheres' walk made), the model opened on the ship's place, autopilot, space and portal.
    private void ShowStarMap(bool fromOrbit)
    {
        if (Me is not { } me || _names is null)
        {
            Log("The star map can't be shown: no content or no ship");
            return;
        }
        _map ??= new PlayerStarMap(new StarMapScreen(_systems.Map, _names, Joystick, StarMapMessageFits));
        _mapFromOrbit = fromOrbit;
        _mapPlace = FlightPlace(me);
        var known = KnownArray();
        OpenStarMap();
        _mapState = MapState(me);
        _map.Open(_mapState, me.InQuasiSpace, SphereWalk, known);
        Log(SphereWalk is null ? "The star map opened" : "The star map opened, its spheres walking");
    }

    // The player's known spheres as an array by race (strength 0 for one not tracked).
    private Story.KnownSphere[] KnownArray()
    {
        var known = new Story.KnownSphere[_systems.StoryRules?.Races.Count ?? 0];
        foreach (var k in KnownSpheres?.Known ?? Array.Empty<Story.RaceSphere>())
            if (k.Race < known.Length)
                known[k.Race] = new Story.KnownSphere(k.Strength, k.X, k.Y);
        return known;
    }

    // The world as the map shows it: the ship's place (its star's in a system), the host's autopilot, the fuel, the
    // Arilou's portal (ARILOU_SPACE), the others on the map.
    private StarMapState MapState(ShipSnapshot me)
    {
        (short X, short Y) place = me.SystemStar is int star && star >= 0 && star < _systems.Map.Stars.Count
            ? (_systems.Map.Stars[star].X, _systems.Map.Stars[star].Y)
            : ((short)Math.Clamp(me.UniverseX, 0, Uqm.Units.MaxXUniverse), (short)Math.Clamp(me.UniverseY, 0, Uqm.Units.MaxYUniverse));
        bool portal = _systems.StoryRules is { } rules && Snapshot?.Story is { } story && story.Get(rules.Table, "ARILOU_SPACE") != 0;
        var targets = Snapshot is { } snap && _names is { } names
            ? StarMapTargets.Of(snap, PlayerId, me.InQuasiSpace, _systems.Map, names.Cluster, BattleRaceName)
            : new List<StarMapTarget>();
        return new StarMapState(place, me.Autopilot, me.Fuel, portal, targets);
    }

    // The map's frames for the real time passed (StarMapClock: 14 of UQM's ticks a frame at 60 a second), each with the
    // world as it is; none under a pause (the map waits). Enter's autopilot and the closing go to the host.
    private void StepStarMap(double seconds)
    {
        if (_map is not { IsOpen: true } map)
            return;
        if (!StarMapHasKeys || Me is not { } me)
        {
            map.Clock.Reset();   // waiting: no frames owed for the pause
            return;
        }
        int due = map.Clock.Due(seconds);
        for (int i = 0; i < due && map.IsOpen; ++i)
        {
            _mapState = MapState(me);
            var step = map.Frame(_mapState);
            foreach (var sound in map.Sounds)
                Sound(sound);
            if ((step & StarMapStep.AutopilotSet) != 0 && map.Screen.Autopilot is { } at)
                SetAutopilot(at.X, at.Y);
            if ((step & StarMapStep.Closed) != 0)
                StarMapClosed(aborted: false);
        }
    }

    // Closes the map as the ship leaves where it was opened (co-op rule 9): out of flight or into another place (a
    // star, a crossing, out of the system), out of orbit, a wreck, the game over (UQM's CHECK_ABORT).
    private void FollowStarMap()
    {
        if (_map is not { IsOpen: true } map)
            return;
        bool stays = Me is { } me && !GameOver
            && (_mapFromOrbit ? me.Activity == Activity.Orbit && !me.Wrecked : InFlight && FlightPlace(me) == _mapPlace);
        if (stays)
            return;
        if (Me is { } now)
            _mapState = MapState(now);
        map.Close(_mapState);
        StarMapClosed(aborted: true);
    }

    // The map has closed: the host told (from orbit with an autopilot set, it leaves orbit, rule 10); from the
    // hyperspace or system menu the menu closes with it, back to flight (hyper.c:1664-1666, solarsys.c:1940-1948),
    // the keys held then not the ship's until let go; from orbit the orbit menu is back (planets.c:430-433).
    private void StarMapClosed(bool aborted)
    {
        CloseStarMap();
        Log(aborted ? "The star map closed: the ship left where it was opened" : "The star map closed");
        if (_mapFromOrbit)
            return;
        if (FlightMenu is not null)
        {
            FlightMenu = null;
            FlightMessage = "";
            _deviceAsked = false;
            Log("Back to flight");
        }
        _waitForRelease = true;
    }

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
