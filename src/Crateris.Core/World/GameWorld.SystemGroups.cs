// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (solarsys.c's InitSolarSys,
// IP_frame and UninitSolarSys around the system's groups: initNpcs,
// RedrawQueue, uninitNpcs, and the meeting's GetGroupInfo and
// reinitNpcs), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Hyperspace;
using Crateris.Core.Story;
using Crateris.Core.Systems;

namespace Crateris.Core.World;

/// <summary>
/// System groups (docs/plans/stage-3b.md, item 4): the players coming
/// into and leaving systems (each system's draw kept for those who were
/// in it, decision 7), and each system frame's groups after the flights
/// of the players flying there.
/// </summary>
public sealed partial class GameWorld
{
    private SystemGroups? _systemGroups;
    private StoryState? _systemGroupsOf;
    private Dictionary<string, int> _inSystemBefore = new();
    private readonly Dictionary<string, ShipInput> _systemInput = new();

    /// <summary>The groups kept with the systems, or null without a story.</summary>
    public SystemGroups? SystemGroups
    {
        get
        {
            if (Story is null)
                return null;
            if (_systemGroupsOf != Story)
            {
                _systemGroups = new SystemGroups(Story.Rules);
                _systemGroupsOf = Story;
            }
            _systemGroups!.Ported = EncounterRaces;
            // A player in a meeting meets no other group, nor does one while
            // another player holds the group's race's lock (decision 5), but
            // for the Melnorme's rescue-only talk (question 7).
            // Only a ship flying in the system (one that reached a world in
            // this frame among them: the encounter wins, ReachedWorld).
            _systemGroups.CanMeet ??= (id, race) => Find(id) is { InWorld: true, Ship: { Meeting: null } ship } p
                && (ship.Activity is Activity.OuterSystem or Activity.InnerSystem || _reachedWorld.ContainsKey(ship))
                && MayMeetOrRescue(p, race);
            _systemGroups.OneLock ??= (a, b) => LockOf(a) is { } la && la == LockOf(b);
            return _systemGroups;
        }
    }

    /// <summary>
    /// The seed of a system's random numbers as a player comes into it with
    /// nobody there (UQM's TFB_Random goes on from hyperspace's): from the
    /// frame and the star. Tests set their own.
    /// </summary>
    internal Func<int, uint>? SystemSeeds { get; set; }

    /// <summary>
    /// What a new game adds to those seeds (<see cref="Session.HostSession.BeginInSystem"/>):
    /// it starts in Sol on the same frame every time, where UQM's TFB_Random
    /// is seeded from the clock (restart.c). 0 for a loaded game, whose
    /// players come into systems on frames of their own.
    /// </summary>
    internal uint SystemSalt { get; set; }

    /// <summary>Whether each system's random numbers note where each is drawn (tests).</summary>
    internal bool TraceSystemRandom { get; set; }

    /// <summary>
    /// The meetings in systems so far: who touched which group (by its race
    /// and number in the draw), in which system, on which frame; each starts
    /// the player's <see cref="Meeting"/> (GameWorld.Meetings.cs).
    /// </summary>
    internal List<(long Frame, string Player, int Star, int Race, int Group)> SystemMeetings { get; } = new();

    /// <summary>Called after each system frame's groups, with the system's star (tests).</summary>
    internal Action<int>? AfterSystemFrame { get; set; }

    private HyperspaceRandom NewSystemRandom(int star)
    {
        uint seed = SystemSeeds?.Invoke(star) ?? unchecked((uint)Frame * 2246822519u + (uint)star * 3266489917u + 0x49504752u + SystemSalt);
        var r = new HyperspaceRandom(seed);
        if (TraceSystemRandom)
            r.Places = new List<string>();
        return r;
    }

    private GameDate Today => new(Clock.Year, Clock.Month, Clock.Day);

    // Who is in which system for its groups: a ship there whose entry has
    // played out, present or away, a wreck too.
    private Dictionary<string, int> InSystems() =>
        _players.Where(p => p.Ship.SystemStar is not null && p.Ship.Entry is null && p.Ship.Ip is not null)
            .ToDictionary(p => p.Id, p => p.Ship.SystemStar!.Value);

    // Players leaving systems (the last out keeps the draw a week), then
    // those coming into one (InitSolarSys's initNpcs, if nobody's there).
    private void SyncSystemPlayers()
    {
        if (SystemGroups is not { } sg || Systems is null)
            return;
        var now = InSystems();
        foreach (var (id, star) in _inSystemBefore)
        {
            if (!now.TryGetValue(id, out int s) || s != star)
                sg.Depart(star, id, Today);
        }
        foreach (var (id, star) in now)
        {
            if (_inSystemBefore.TryGetValue(id, out int s) && s == star)
                continue;
            var ship = Find(id)!.Ship;
            sg.Arrive(Systems[star], id, ship.Ip!, Today, Story!, () => NewSystemRandom(star));
        }
        _inSystemBefore = now;
    }

    /// <summary>
    /// The players' flights in systems this world frame, a system frame at a
    /// time: each player flying there steps, then each system's groups fly
    /// for those who flew in it (with nobody flying there, the groups wait
    /// without elements), and those who met a group meet it; then the worlds
    /// reached in the frame are entered by those who met none (UQM lets the
    /// encounter win the frame).
    /// </summary>
    private void StepSystems(int systemFrames)
    {
        SyncSystemPlayers();
        ForgetTurnings();
        var sg = SystemGroups;
        for (int i = 0; i < systemFrames; ++i)
        {
            var flying = _players.Where(p => _systemInput.ContainsKey(p.Id)
                                             && p.Ship.Activity is Activity.OuterSystem or Activity.InnerSystem)
                .Select(p => (Player: p, Star: p.Ship.SystemStar!.Value, Flight: p.Ship.Ip!)).ToList();
            if (flying.Count == 0)
            {
                // Nobody flies in any system: the groups keep no elements.
                foreach (var d in sg?.Systems.Values ?? Enumerable.Empty<SystemDraw>())
                    d.Elements = null;
                break;
            }
            _reachedWorld.Clear();
            foreach (var (p, _, _) in flying)
                if (StepSystem(p.Ship, _systemInput[p.Id]))
                    _reachedWorld[p.Ship] = p.Ship.Meeting;
            // A ship that flew out of its system meets nothing there.
            flying.RemoveAll(f => f.Player.Ship.Ip != f.Flight);
            if (sg is not null && Systems is not null && Shapes is not null)
                FrameSystemGroups(sg, flying);
            // The worlds reached, but by a ship whose meeting began
            // (MeetInSystem took it back from the world). A ship can fly
            // in a meeting that began before (its battle fought on by
            // others): that one doesn't count.
            foreach (var (ship, before) in _reachedWorld)
                if (ship.Meeting == before)
                    ReachedWorld(ship);
            _reachedWorld.Clear();
        }
        _systemInput.Clear();
    }

    // The ships that reached a world in this system frame, waiting on the
    // system's groups (StepSystems), each with the meeting it had then.
    private readonly Dictionary<PlayerShip, Meeting?> _reachedWorld = new();

    // Each system's groups fly a frame for those flying there, and those
    // who met a group meet it.
    private void FrameSystemGroups(SystemGroups sg, List<(Player Player, int Star, IpFlight Flight)> flying)
    {
        foreach (var d in sg.Systems.Values.ToList())
        {
            var flyers = flying.Where(f => f.Star == d.Star)
                .Select(f => new SystemFlyer(f.Player.Id, f.Flight)).ToList();
            if (flyers.Count == 0 || !d.Present.Overlaps(flyers.Select(f => f.Id)))
            {
                d.Elements = null;
                continue;
            }
            sg.Frame(d, Systems![d.Star], flyers, Shapes!);
            TellTurned(d);
            foreach (var f in flyers.Where(f => f.Met is not null))
                MeetInSystem(sg, d, f);
            foreach (var f in flyers.Where(f => f.PassedThrough is not null))
                TellWhoIsTalking(Find(f.Id)!, f.PassedThrough!.Value);
            AfterSystemFrame?.Invoke(d.Star);
        }
    }

    /// <summary>
    /// Puts a player in a system as a ship arriving from hyperspace has
    /// it, its entry played (a new game's start in Sol:
    /// <see cref="Session.HostSession.BeginInSystem"/>; testing and
    /// debugging); out of any other system first.
    /// </summary>
    internal void PutInSystem(string id, int star)
    {
        var player = Find(id) ?? throw new ArgumentException($"no player {id}");
        var ship = player.Ship;
        EndSpin(player);
        ship.Entry = null;
        ship.Ip = null;
        EnterSystem(ship, Systems!.Map.Stars[star]);
    }

    /// <summary>Takes a player's ship out of its system into hyperspace, as flying off its edge does (for testing).</summary>
    internal void PutInHyperspace(string id)
    {
        var ship = (Find(id) ?? throw new ArgumentException($"no player {id}")).Ship;
        if (ship.Ip is null)
            return;
        LeaveSystem(ship);
    }

    /// <summary>
    /// A loaded game: the players in systems were there as it was saved;
    /// their systems' groups go on as saved. A player in a system the save
    /// keeps no draw for comes into it on the next frame as a ship arriving
    /// does, finding it drawn.
    /// </summary>
    internal void LoadedInSystems()
    {
        _inSystemBefore = InSystems();
        if (SystemGroups is not { } sg)
            return;
        foreach (var (id, star) in _inSystemBefore.ToList())
        {
            if (!sg.Systems.TryGetValue(star, out var d))
            {
                _inSystemBefore.Remove(id);
                continue;
            }
            d.Present.Add(id);
            d.Visitors.Add(id);
        }
    }
}
