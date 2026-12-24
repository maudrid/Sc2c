// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/hyper.c: SeedUniverse's
// portals, AllocHyperElement, arilou_space_collision, arilou_space_death,
// hyper_collision, init_transition, unhyper_transition,
// InterplanetaryTransition, ArilouSpaceTransition; src/uqm/starcon.c:
// checkArilouGate; src/uqm/planets/devices.c: the portal spawner;
// src/uqm/comm.c: RaceCommunication's ARILOU_CONVERSATION in QuasiSpace),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Uqm;

namespace Crateris.Core.World;

/// <summary>
/// QuasiSpace (stage 3c item 9): each ship's side (ARILOU_SPACE_SIDE,
/// <see cref="PlayerShip.ArilouSpaceSide"/>), the portals into it (the
/// Arilou's, open from the 17th of each month for three days, and the
/// spawners', each its user's: question 7), the crossings through them
/// and out through its vortices, and the Arilou at home. QuasiSpace's
/// coordinates overlap hyperspace's: a ship there has no star, as one in
/// hyperspace, and every place check compares the side.
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// Whether a player is in hyperspace or QuasiSpace (inHQSpace): present,
    /// not a wreck, flying there or spinning into a star, a group or a
    /// crossing (<see cref="PlayerShip.Spin"/>).
    /// </summary>
    internal static bool InHqSpace(Player p) =>
        p.InWorld && !p.Ship.Destroyed && (p.Ship.Activity == Activity.Hyperspace || p.Ship.Spin is not null);

    /// <summary>Whether a ship's own spawner's portal is open and it hasn't gone through yet: it can't enter a star meanwhile (hyper_collision's PORTAL_COUNTER test, the user's own).</summary>
    private static bool KeptFromStars(PlayerShip ship) => ship.Portal is { ClosingFrames: null };

    // The portals open in a space, as SeedUniverse finds them: the
    // spawners' (hyperspace only, each its counter's frame) and the
    // Arilou's while ARILOU_SPACE_COUNTER is up (in hyperspace at
    // ARILOU_SPACE_X, Y, frame 18 + counter / 2; in QuasiSpace at its
    // QuasiSpace place, frame counter / 2).
    private IEnumerable<(short X, short Y, int Frame, string? Owner)> OpenPortals(bool quasiSpace)
    {
        if (!quasiSpace)
        {
            // Each at the size its elements were last made at (a ship joining between frames sees what the others do).
            foreach (var p in _players)
                if (p.Ship.Portal is { } portal)
                    yield return (portal.X, portal.Y, portal.ShownFrame, p.Id);
        }
        int counter = Story?.Get("ARILOU_SPACE_COUNTER") ?? 0;
        if (counter > 0)
            yield return quasiSpace
                ? (StarMap.QuasiPortalX, StarMap.QuasiPortalY, counter >> 1, null)
                : (StarMap.ArilouPortalX, StarMap.ArilouPortalY, (counter >> 1) + PortalElement.HyperspaceFirstFrame, null);
    }

    /// <summary>
    /// SeedUniverse's portals (after the clock and checkArilouGate): first a
    /// spawner's portal closes once its time is up after its user went
    /// through, or as its user's ship is lost; then each ship flying in
    /// hyperspace or QuasiSpace has the elements of the portals within its
    /// reach made for its next frame (at the size each portal is shown),
    /// those of this one kept for their deaths; then each spawner's counter
    /// goes up (to 10) and a closing one counts down.
    /// </summary>
    private void MakePortalElements()
    {
        // Closed first, so no element is made of a portal no client is sent: once its time is up after its user
        // went through (counted in the frames the world runs: not during a pause), or as its user's ship is lost.
        foreach (var p in _players)
        {
            if (p.Ship.Portal is not { } portal)
                continue;
            if (portal.ClosingFrames is int left && left <= 0 || p.Ship.Destroyed)
                p.Ship.Portal = null;
            else
                portal.Shown = portal.Counter;
        }
        foreach (var p in _players)
        {
            p.Ship.PortalElementsBefore = p.Ship.PortalElements;
            p.Ship.PortalElements = PortalElementsFor(p);
        }
        // Then each counter goes up (SeedUniverse's ++ after its element), and the closing ones count down.
        foreach (var p in _players)
        {
            if (p.Ship.Portal is not { } portal)
                continue;
            if (portal.ClosingFrames is int frames)
                portal.ClosingFrames = frames - 1;
            if (portal.Counter < SpawnedPortal.Open)
                ++portal.Counter;
        }
    }

    // The portals' elements SeedUniverse makes round a ship flying in hyperspace or QuasiSpace now (none for a
    // ship not there): those within its reach, touched by their own image while it's on a portal (side 1 or 2).
    private List<PortalElement> PortalElementsFor(Player p)
    {
        var ship = p.Ship;
        if (!p.InWorld || ship.Destroyed || ship.Activity != Activity.Hyperspace)
            return new();
        var f = ship.Spin ?? ship.Flight;
        bool death = ship.ArilouSpaceSide is 1 or 2;
        var made = new List<PortalElement>();
        foreach (var (x, y, frame, owner) in OpenPortals(ship.InQuasiSpace))
            if (StarContact.InReach(x, y, f.UniverseX, f.UniverseY))
                made.Add(new PortalElement(x, y, frame, death, owner));
        return made;
    }

    // A ship coming into hyperspace or QuasiSpace as a loaded game's (rejoining, a save's, a new escort undocking,
    // one a start option puts somewhere; not one leaving a system, which spins in: LeaveSystem): DEFY_PHYSICS and
    // APPEARING on its first frame, with the elements SeedUniverse makes round it as it appears, so a portal it's on
    // puts it on that portal rather than taking it through, and a star it's on is the star it's on (StepHyperspace).
    // Its hyperspace counts the fuel afresh, as UQM's starting again (LoadHyperspace, from Battle's InitShips).
    internal void AppearsAsLoaded(Player p)
    {
        var ship = p.Ship;
        ship.Flight.ResetFuelCounters();
        ship.DefyPhysics = ship.Activity == Activity.Hyperspace;
        ship.PortalElementsBefore = new();
        ship.PortalElements = PortalElementsFor(p);
    }

    // arilou_space_death: the elements of the frame before die first in
    // this one; one made while the ship was on a portal (ARILOU_SPACE_SIDE 1
    // or 2) and not touched then, or with the Arilou's portal shut
    // (ARILOU_SPACE_COUNTER 0), puts it off the portal (0 or 3): UQM's, for
    // the portals UQM's ship has (the Arilou's and its own spawner's). Another
    // player's spawner's portal untouched doesn't, or it would send a ship
    // sitting on another portal back through that one; it does only if the
    // ship touched none (audit finding F20, docs/differences.md row 93).
    private void PortalDeaths(Player player)
    {
        var ship = player.Ship;
        var deaths = ship.PortalElementsBefore.Where(e => e.Death).ToList();
        bool shut = (Story?.Get("ARILOU_SPACE_COUNTER") ?? 0) == 0;
        bool off = deaths.Any(e => (e.Owner is null || e.Owner == player.Id) && (!e.Collided || shut))
                   || deaths.Count > 0 && (deaths.All(e => !e.Collided) || shut);
        if (off)
            ship.ArilouSpaceSide = ship.ArilouSpaceSide <= 1 ? 0 : 3;
        ship.PortalElementsBefore = new();
    }

    // arilou_space_collision: the portals' elements the ship touches (one
    // pixel, or a portal it's on with its own image). On neither portal's
    // side (0 or 3), a ship appearing (DEFY_PHYSICS) is put on it (1 or 2);
    // any other spins into it (init_transition's ARILOU_SPACE_TRANSITION).
    private bool TouchPortals(Player player, (long X, long Y)? before, bool appearing)
    {
        var ship = player.Ship;
        if (Shapes is not { } shapes)
            return false;
        bool quasi = ship.InQuasiSpace;
        foreach (var e in ship.PortalElements)
        {
            var frame = e.Death ? shapes.Stars(quasi)[e.Frame] : shapes.HyperPoint;
            if (!StarContact.Touches(ship.Flight, shapes, frame, e.X, e.Y, before))
                continue;
            e.Collided = true;
            int side = ship.ArilouSpaceSide;
            if (side is not (0 or 3))
                continue;
            if (appearing)
            {
                ship.ArilouSpaceSide = side ^ 1;
                continue;
            }
            if (!quasi && KeptFrom(player, PlaceThing.OfPortal))
            {
                ship.ArilouSpaceSide = side ^ 1;   // on it, as a ship appearing there
                continue;
            }
            StartCrossing(player, quasi ? EntryKind.OutOfQuasiSpace : EntryKind.IntoQuasiSpace, -1, e.X, e.Y);
            return true;
        }
        return false;
    }

    // A QuasiSpace star touched (hyper_collision in QuasiSpace): a vortex
    // spins the ship in, out to hyperspace; the Arilou's homeworld spins it
    // in to their talk, unless another player is talking to them (their
    // lock) or there's no talk: then it passes over the homeworld, which
    // stays the star it's on until it leaves it, as after the talk.
    private void TouchQuasiStar(Player player, Star star)
    {
        // hyper_collision's CurStarDescPtr: the star touched is the one the ship is on.
        player.Ship.Flight.StarJustLeft = star.Number;
        if (star.Number != StarMap.ArilouHome)
        {
            StartCrossing(player, EntryKind.Vortex, star.Number, star.X, star.Y);
            return;
        }
        int race = Story!.Rules.RaceIndex("ARILOU_SHIP");
        if (!HasTalk(race) || !MayMeet(player, race))
        {
            TellWhoIsTalking(player, race);
            return;
        }
        StartCrossing(player, EntryKind.ArilouHome, star.Number, star.X, star.Y);
    }

    // init_transition: the ship spins into the star or portal touched, its
    // hyperspace (or QuasiSpace) flight drifting onto it as UQM's does
    // (unhyper_transition), still in its space until the spin's last frame.
    private void StartCrossing(Player player, EntryKind kind, int star, short x, short y)
    {
        var ship = player.Ship;
        var f = ship.Flight;
        int frames = Shapes!.HyperFlagship.Count;
        var entry = new StarEntryState(Frame, f.LogX, f.LogY, f.ViewX, f.ViewY, f.Facing, star,
            StarEntry.Turns(f.Facing, frames), Kind: kind, ToX: x, ToY: y);
        ship.Spin = StarEntry.Spin(f, Units.UniverseToLogX(x), Units.UniverseToLogY(y), frames);
        ship.Entry = entry;
        HoldInput(ship, Frame + entry.Steps + Settings.InputDelayFrames);
    }

    // A frame of a crossing's spin: the drift, or after its last frame
    // (unhyper_transition's cleanup_hyperspace) the crossing made.
    private void StepCrossing(Player player, StarEntryState crossing)
    {
        if (crossing.PlayingAt(Frame))
        {
            // Spinning, the ship touches nothing (NONSOLID): the star it
            // spins into, made the next frame with hyper_death, dies
            // untouched the frame after, and it's no longer the one it's on.
            if (Frame - crossing.ContactFrame >= 2)
                player.Ship.Flight.StarJustLeft = null;
            player.Ship.Spin!.Move();
            return;
        }
        EndCrossing(player, crossing);
    }

    // The spin over: InterplanetaryTransition in QuasiSpace (out at the
    // vortex's exit in hyperspace, or the Arilou's talk at their homeworld)
    // or ArilouSpaceTransition (into QuasiSpace at its portal's place, or
    // out at the Arilou's in hyperspace). The ship comes back facing 0
    // (ShipFacing 0: "not reentering the system"), spinning in as
    // hyperspace starts again (hyper_transition), its broadcaster's use
    // spent (USED_BROADCASTER 0); a spawner's user going through any
    // portal leaves its own to close (PORTAL_COUNTER 0: question 7's
    // seconds for the others to follow).
    private void EndCrossing(Player player, StarEntryState crossing)
    {
        var ship = player.Ship;
        // Every crossing clears the autopilot (stage 6b item 1): InterplanetaryTransition's from QuasiSpace (a
        // vortex, the Arilou's homeworld) and ArilouSpaceTransition's (a portal either way).
        ship.Flight.ClearAutopilot();
        ship.Flight.TakePlaceOf(ship.Spin!);
        ship.Spin = null;
        ship.Entry = null;
        ship.PortalElements = new();
        ship.PortalElementsBefore = new();
        ship.UsedBroadcaster = false;
        ship.Flight.Facing = 0;
        HoldInput(ship, Math.Max(ship.InputHeldUntil, Frame + Settings.InputDelayFrames));
        var (x, y, side) = crossing.Kind switch
        {
            EntryKind.Vortex => (Systems!.Map.QuasiExits[crossing.Star].X, Systems.Map.QuasiExits[crossing.Star].Y, 0),
            EntryKind.IntoQuasiSpace => (StarMap.QuasiPortalX, StarMap.QuasiPortalY, 3),
            EntryKind.OutOfQuasiSpace => (StarMap.ArilouPortalX, StarMap.ArilouPortalY, 0),
            _ => (crossing.ToX, crossing.ToY, ship.ArilouSpaceSide),   // the homeworld: where it is
        };
        _crossed.Add(new Crossed(player.Id, crossing.Kind, x, y));
        if (crossing.Kind == EntryKind.ArilouHome)
        {
            ship.Flight.StarJustLeft = StarMap.ArilouHome;
            MeetArilouAtHome(player);
            return;
        }
        Arrive(ship, x, y, side);
        if (crossing.Kind == EntryKind.IntoQuasiSpace && ship.Portal is { ClosingFrames: null } own)
            own.ClosingFrames = (int)Math.Round(Settings.PortalCloseSeconds * GameClock.FramesPerSecond);
    }

    /// <summary>
    /// What a test does in each world frame after the flights and before
    /// the clock and SeedUniverse's part (as UQM's ProcessInput comes
    /// between a frame's RedrawQueue and the next's on_battle_frame), or null.
    /// </summary>
    internal Action? BeforeEndOfFrameForTests { get; set; }

    /// <summary>A crossing made (for the host's log): whose ship, what it went through, and where it came out (universe units of its space; the homeworld's place for the Arilou's talk).</summary>
    public readonly record struct Crossed(string Player, EntryKind Kind, short X, short Y);

    private readonly List<Crossed> _crossed = new();

    /// <summary>The crossings made since last asked (the host's log), each as its spin ends.</summary>
    internal IReadOnlyList<Crossed> TakeCrossings()
    {
        var made = _crossed.ToList();
        _crossed.Clear();
        return made;
    }

    // Into hyperspace or QuasiSpace at a place (log_x, log_y from the
    // universe's), on its side, its fuel counted afresh (LoadHyperspace),
    // spinning in from its next frame.
    private void Arrive(PlayerShip ship, short x, short y, int side)
    {
        ship.Flight.PlaceAtUniverse(x, y);
        ship.Flight.StarJustLeft = null;
        ship.Flight.ResetFuelCounters();
        ship.ArilouSpaceSide = side;
        // Its first frame spinning in is the next (this one's flight is flown).
        ship.AppearFrames = AppearingFrames(ship.Flight.Facing, Shapes!.HyperFlagship.Count) - 1;
    }

    // The Arilou at their homeworld (comm.c: ARILOU_CONVERSATION with no
    // ships, in QuasiSpace): a meeting with no group and no ships under the
    // Arilou's lock (as the broadcaster's Ilwrath talk), the talk told it's
    // in QuasiSpace by the answerer's side. With the lock taken meanwhile
    // (or no talk), the ship is back on the homeworld, spinning in on it.
    private void MeetArilouAtHome(Player player)
    {
        var rules = Story!.Rules;
        int race = rules.RaceIndex("ARILOU_SHIP");
        if (!HasTalk(race) || !TakeMeetingLock(player, race, out var conversation, out _))
        {
            player.Ship.AppearFrames = AppearingFrames(player.Ship.Flight.Facing, Shapes!.HyperFlagship.Count) - 1;
            return;
        }
        var m = new Meeting(player, race, rules.Races[race], Array.Empty<EnemyFleetShip>(), NextRound())
        {
            Id = ++_meetingIds,
            Conversation = conversation,
            ArilouHome = true,
        };
        player.Ship.Meeting = m;
        _newMeetings.Add(m);
        TellMeetingBegun(m);
        BeginTalk(m);
    }

    // A player leaving mid-crossing: the crossing is dropped, the ship where
    // it touched the star or portal, on its side as it was (its spin's drift
    // gone, as a save keeps it); its own spawner's portal closes at once
    // (question 7: as its user leaves).
    private void LeaveQuasiSpace(Player player)
    {
        var ship = player.Ship;
        if (ship.Entry is { Crossing: true })
        {
            ship.Entry = null;
            ship.Spin = null;
        }
        ship.Portal = null;
    }

    /// <summary>
    /// The portal spawner used (devices.c's PORTAL_SPAWNER_DEVICE in
    /// hyperspace: PORTAL_COUNTER 1, its 10 units paid): the user's own
    /// portal opens where its ship is (question 7), growing for ten frames;
    /// the ship, on it at once, spins in on its next frame.
    /// </summary>
    private void OpenPortal(Player player, uint fuelCost)
    {
        var ship = player.Ship;
        MoveFuel(ship, -(long)fuelCost);
        ship.Portal = new SpawnedPortal(ship.Flight.UniverseX, ship.Flight.UniverseY);
    }

    /// <summary>
    /// Testing (--start-quasispace): the host's ship in QuasiSpace at
    /// universe coordinates, at rest (side 3), as a loaded game's there: on
    /// the portal home (side 2, its first frame) if it's open and the ship is
    /// put on it. A spawner's portal it had open is dropped. Only from
    /// hyperspace (InvalidOperationException).
    /// </summary>
    internal void PutInQuasiSpace(string id, short x, short y)
    {
        var player = Find(id) ?? throw new ArgumentException($"no player {id}");
        var ship = player.Ship;
        if (ship.Activity != Activity.Hyperspace || ship.Entry is not null || ship.Meeting is not null)
            throw new InvalidOperationException($"the player is in {ship.Activity}, not hyperspace");
        ship.AppearFrames = 0;
        ship.Portal = null;   // a spawner's portal is hyperspace's: one left open by a loaded game goes
        ship.Flight.PlaceAtUniverse(x, y);
        ship.Flight.Stop();
        ship.Flight.ClearAutopilot();   // hyperspace's point, not QuasiSpace's: as a crossing clears it
        ship.Flight.StarJustLeft = null;
        ship.Flight.ResetFuelCounters();
        ship.ArilouSpaceSide = 3;
        AppearsAsLoaded(player);   // as a loaded game's ship where it's put: a portal it's on puts it on it
    }
}
