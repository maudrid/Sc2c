// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// QuasiSpace (stage 3c item 9) against UQM's own for one ship
/// (tests/golden/quasispace.json): flight there with no fuel burning, its
/// stars (a vortex out to its exit in hyperspace, the Arilou's homeworld
/// and back on it), the Arilou's portal both ways with the side's turns
/// on and off it, the portal opening and closing, and the spawner's; and
/// in hyperspace, a ship leaving a system spinning in on its star.
/// </summary>
[Trait("Topic", "hyperspace")]
public class QuasiSpaceTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly Lazy<SystemCatalog> Systems = new(() => SystemCatalog.Load(DataDir));

    // A record's fields (golden/hyperspace.c's quasi mode).
    private const int FLogX = 0, FLogY = 1, FFacing = 2, FMet = 4, FEncounters = 8, FSide = 9, FCounter = 10, FPortal = 11,
        FFuel = 12, FLeft = 13, FPortals = 14, FAutopilotX = 15, FAutopilotY = 16;

    // UQM's START_ENCOUNTER, START_INTERPLANETARY.
    private const int StartEncounter = 1 << 10, StartInterplanetary = 1 << 11;

    private static GameWorld Scenario(JsonElement input)
    {
        var systems = Systems.Value;
        int dayTicks = input.GetProperty("day_ticks").GetInt32();
        var settings = new GameSettings { SecondsPerGameDay = dayTicks / 24.0, SecondsPerEncounterRoll = dayTicks / 24.0 };
        var world = GameWorld.NewGame(settings, NewGameData.Load(DataDir, systems.Map), "h", "Host", systems, TestContent.Shapes);
        world.MeetingTalks = MeetingTests.SilentTalks(world);
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("SLYLANDRO_MULTIPLIER", 0);
        story.Set("ARILOU_SPACE", input.GetProperty("arilou").GetInt32());
        story.Set("ARILOU_SPACE_COUNTER", input.GetProperty("counter").GetInt32());
        world.Clock.FramesIntoDay = dayTicks - input.GetProperty("tick_count").GetInt32();
        world.Clock.FramesIntoRoll = world.Clock.FramesIntoDay;   // UQM's roll comes with its day
        var ship = world.Host.Ship;
        var flight = ship.Flight;
        flight.PlaceAtUniverse((short)input.GetProperty("x").GetInt32(), (short)input.GetProperty("y").GetInt32());
        flight.Facing = (ushort)input.GetProperty("facing").GetInt32();
        flight.Fuel = input.GetProperty("fuel").GetUInt32();
        flight.StarJustLeft = null;
        flight.Drive = ShipDrive.ForHyperspace(input.GetProperty("thrusters").GetInt32(), 2);
        ship.ArilouSpaceSide = input.GetProperty("side").GetInt32();
        Assert.Equal(0, input.GetProperty("portal").GetInt32());
        if (input.TryGetProperty("left", out var left))
        {
            // Leaving the star's system (not a loaded game): flown out of it facing as it was there, spinning in
            // on the star from its next frame (GameWorld's LeaveSystem).
            int star = left.GetInt32();
            Assert.Equal((systems.Map.Stars[star].X, systems.Map.Stars[star].Y),
                ((short)input.GetProperty("x").GetInt32(), (short)input.GetProperty("y").GetInt32()));
            world.PutInSystem("h", star);
            ship.Ip!.Facing = (ushort)input.GetProperty("facing").GetInt32();
            world.PutInHyperspace("h");
            Assert.Equal(star, flight.StarJustLeft);
            Assert.True(ship.AppearFrames > 0 && !ship.DefyPhysics);
            Autopilot(flight, input);   // set in the system, kept out of it (stage 6b item 1)
            return world;
        }
        Autopilot(flight, input);
        // The game is as if loaded (CHECK_LOAD): DEFY_PHYSICS on its first frame.
        ship.DefyPhysics = true;
        return world;
    }

    // The autopilot as the run starts (stage 6b item 1), none if not given.
    private static void Autopilot(HyperFlight flight, JsonElement input)
    {
        if (input.TryGetProperty("autopilot", out var autopilot))
            flight.Autopilot = ((short)autopilot[0].GetInt32(), (short)autopilot[1].GetInt32());
    }

    private static int KeysAt(JsonElement steps, int frame)
    {
        int at = 0;
        foreach (var step in steps.EnumerateArray())
        {
            var s = step.Ints();
            if (frame < at + s[0])
                return s[1];
            at += s[0];
        }
        return 0;
    }

    // The port against a record of UQM's: the place and facing (a spin's
    // while one plays), the side, the Arilou's counter, the ship's own
    // portal, the fuel, the star just left and the portals' elements (UQM
    // lists this frame's, then the last frame's still in its queue).
    private static void Match(GameWorld world, JsonElement rec, string where, List<PortalElement> before, JsonElement? next = null,
        bool intoStar = false)
    {
        var ship = world.Host.Ship;
        var f = ship.Spin ?? ship.Flight;
        // The autopilot (stage 6b item 1); spinning into a star, the port's is cleared already, its system entered
        // at the touch (EnterSystem), UQM's as the spin ends (InitSolarSys).
        var autopilot = ship.Flight.Autopilot;
        (int, int) uqmAutopilot = intoStar ? (-1, -1) : (rec[FAutopilotX].GetInt32(), rec[FAutopilotY].GetInt32());
        Assert.True((autopilot?.X ?? -1, autopilot?.Y ?? -1) == uqmAutopilot,
            $"{where}: the autopilot {autopilot}, UQM's {rec[FAutopilotX]}, {rec[FAutopilotY]}");
        Assert.True((f.LogX, f.LogY, (int)f.Facing) == (rec[FLogX].GetInt32(), rec[FLogY].GetInt32(), rec[FFacing].GetInt32()),
            $"{where}: at {(f.LogX, f.LogY, f.Facing)}, UQM's {(rec[FLogX], rec[FLogY], rec[FFacing])}");
        Assert.True(ship.ArilouSpaceSide == rec[FSide].GetInt32(), $"{where}: side {ship.ArilouSpaceSide}, UQM's {rec[FSide]}");
        Assert.True(world.Story!.Get("ARILOU_SPACE_COUNTER") == rec[FCounter].GetInt32(), $"{where}: the Arilou's counter");
        // Its spawner's portal; once its user has gone through, UQM's is shut (PORTAL_COUNTER 0), the port's left
        // open a while for the others (question 7).
        int counter = ship.Portal is { ClosingFrames: null } open ? open.Counter : 0;
        Assert.True(counter == rec[FPortal].GetInt32(), $"{where}: portal {ship.Portal?.Counter}, UQM's {rec[FPortal]}");
        Assert.True(f.Fuel == rec[FFuel].GetUInt32(), $"{where}: fuel {f.Fuel}, UQM's {rec[FFuel]}");
        int left = rec[FLeft].GetInt32();
        // UQM's vortex stays CurStarDescPtr back in hyperspace, where it's no star of its: nothing to leave there.
        int? port = left < 0 || left >= 1000 && !ship.InQuasiSpace ? null : left % 1000;
        // The port forgets the star left the frame the ship's off its image
        // (StarContact.Check, since stage 1); UQM's hyper_death the frame
        // after, as the element it last touched dies: no difference in play
        // (the ship can't be back on the star's middle a frame after).
        bool forgotten = ship.Flight.StarJustLeft is null && port is not null && next is { } n && n[FLeft].GetInt32() == -1;
        // Spinning into a hyperspace star, UQM's is the star touched (hyper_collision); the port's system is entered.
        Assert.True(ship.Flight.StarJustLeft == port || forgotten || intoStar,
            $"{where}: the star just left {ship.Flight.StarJustLeft}, UQM's {left}");
        var uqm = rec[FPortals].EnumerateArray().Select(e => e.Ints()).ToList();
        var now = ship.PortalElements.Select(e => new[] { e.X, e.Y, e.Frame, e.Death ? 1 : 0 }).ToList();
        var then = before.Select(e => new[] { e.X, e.Y, e.Frame, e.Death ? 1 : 0 }).ToList();
        Assert.True(uqm.Count == now.Count + then.Count && uqm.Take(now.Count).Zip(now).All(p => p.First.SequenceEqual(p.Second))
                    && uqm.Skip(now.Count).Zip(then).All(p => p.First.SequenceEqual(p.Second)),
            $"{where}: portals {string.Join(" ", now.Concat(then).Select(e => string.Join(",", e)))}, UQM's "
            + string.Join(" ", uqm.Select(e => string.Join(",", e))));
        Assert.Empty(rec[FEncounters].EnumerateArray());
    }

    // The port's frames against UQM's from frames[first]: the spawner's use
    // on its frame's input; a spin (into a crossing, or with intoStar a
    // hyperspace star) in the frames marked so.
    private static void Run(GameWorld world, JsonElement steps, List<JsonElement> frames, string name, int first, int portalFrame,
        bool intoStar = false)
    {
        var ship = world.Host.Ship;
        bool spinsIn = ship.AppearFrames > 0;
        for (int k = first; k < frames.Count; ++k)
        {
            int frame = k;
            world.BeforeEndOfFrameForTests = frame == portalFrame
                ? () => ship.Portal = new SpawnedPortal(ship.Flight.UniverseX, ship.Flight.UniverseY)
                : null;
            // The flagship's first frame, as it appears as a loaded game's, takes no keys (ship_preprocess); one
            // spinning in (leaving a system) is given them, and takes none in its spin.
            world.SubmitInput("h", world.Frame + 1, k == 1 && !spinsIn ? ShipInput.None : (ShipInput)KeysAt(steps, k - 1));
            var last = ship.PortalElements;
            world.Step();
            string where = $"{name}, frame {k + 1}";
            int met = frames[k][FMet].GetInt32();
            if (met == 1)
                Assert.True(ship.Spin is not null && ship.Entry is { Crossing: var crossing } && crossing != intoStar,
                    $"{where}: not spinning into a " + (intoStar ? "star" : "crossing"));
            else if (k > 0)
                Assert.True((met == 2) == (ship.AppearFrames > 0), $"{where}: spinning in {ship.AppearFrames}");
            Match(world, frames[k], where, last, k + 1 < frames.Count ? frames[k + 1] : null, intoStar && met == 1);
        }
        world.BeforeEndOfFrameForTests = null;
    }

    [ContentFact]
    public void QuasiSpaceIsUqmsForOneShip()
    {
        var golden = Golden.Load("quasispace");
        int crossings = 0, homes = 0, leaving = 0, starsEntered = 0;
        foreach (var scenario in golden.GetProperty("scenarios").EnumerateArray())
        {
            string name = scenario.GetProperty("name").GetString()!;
            var input = scenario.GetProperty("input");
            var world = Scenario(input);
            var ship = world.Host.Ship;
            int portalFrame = input.GetProperty("portal_frame").GetInt32();
            if (portalFrame == 0)
                ship.Portal = new SpawnedPortal(ship.Flight.UniverseX, ship.Flight.UniverseY);
            var frames = scenario.GetProperty("frames").EnumerateArray().ToList();
            if (input.TryGetProperty("left", out _))
                ++leaving;
            world.EndOfFrame();
            Match(world, frames[0], $"{name}, frame 1", new());
            var end = scenario.GetProperty("end").Ints();
            bool intoStar = (end[1] & StartInterplanetary) != 0;
            Run(world, input.GetProperty("steps"), frames, name, 1, portalFrame, intoStar);
            if (intoStar)
            {
                // Out of a system on the autopilot (stage 6b item 1), into the star it's set to: the spin's last
                // frame, in its system, UQM's autopilot kept until InitSolarSys, the port's cleared at the touch.
                ++starsEntered;
                world.SubmitInput("h", world.Frame + 1, ShipInput.None);
                world.Step();
                Assert.Null(ship.Spin);
                Assert.Equal(Activity.OuterSystem, ship.Activity);
                var star = Systems.Value.Map.Stars[ship.SystemStar!.Value];
                Assert.Equal((end[^2], end[^1]), (star.X, star.Y));
                Assert.Null(ship.Flight.Autopilot);
                Assert.False(scenario.TryGetProperty("after", out _));
                continue;
            }
            if (!scenario.TryGetProperty("after", out var after))
            {
                Assert.True(ship.Entry is null || ship.Entry.PlayingAt(world.Frame + 1), $"{name}: a crossing ended early");
                continue;
            }
            // The spin's last frame: the crossing made (UQM's transition, then Battle again: its first frame's record).
            var afterFrames = after.EnumerateArray().ToList();
            var afterInput = input.GetProperty("after");
            world.SubmitInput("h", world.Frame + 1, ShipInput.None);
            world.Step();
            Assert.Null(ship.Spin);
            Assert.Null(ship.Entry);
            int first;
            if ((end[1] & StartEncounter) != 0)
            {
                // The Arilou's homeworld: their talk, in QuasiSpace, the
                // ship on the homeworld; then back in QuasiSpace, spinning in on it.
                ++homes;
                var m = world.MeetingOf("h")!;
                Assert.True(m.ArilouHome && m.Ships.Count == 0 && m.Star is null, $"{name}: not the Arilou at home");
                Assert.Equal((end[2], end[3], end[4]), (ship.Flight.LogX, ship.Flight.LogY, ship.ArilouSpaceSide));
                if (m.Step == MeetingStep.Encounter)
                    Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
                MeetingTests.HearAnyClosing(world, "h");
                Assert.Equal(MeetingStep.Done, m.Step);
                Assert.True(ship.AppearFrames > 0);
                first = 0;
            }
            else
            {
                ++crossings;
                Assert.Equal((end[2], end[3], end[4]), (ship.Flight.LogX, ship.Flight.LogY, ship.ArilouSpaceSide));
                Assert.Equal((end[^2], end[^1]), (ship.Flight.Autopilot?.X ?? -1, ship.Flight.Autopilot?.Y ?? -1));
                // Battle's display list made afresh: only the first frame's elements.
                Match(world, afterFrames[0], $"{name}, after, frame 1", new());
                first = 1;
            }
            Run(world, afterInput.GetProperty("steps"), afterFrames, $"{name}, after", first, -1);
        }
        Assert.Equal((7, 1, 3, 1), (crossings, homes, leaving, starsEntered));
    }
}

/// <summary>
/// QuasiSpace with several players (stage 3c item 9): every place check
/// that took "no star" for hyperspace compares the side (the plan's eight:
/// encounter rolls, groups, battles' places and reach, wrecks and rescue,
/// fuel gifts, the snapshot, other ships drawn, star contact; and the
/// markers and containers); the spawner's portal each user's own; the
/// Arilou at home under their lock; the side and portal saved.
/// </summary>
[Trait("Topic", "hyperspace")]
public class QuasiSpaceGameTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly Lazy<SystemCatalog> Systems = new(() => SystemCatalog.Load(DataDir));

    // A game of the host and guests, all in hyperspace beside the host (the encounters' rolls off: no day passes).
    private static GameWorld NewGame(int guests = 1)
    {
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir, Systems.Value.Map), "h", "Host",
            Systems.Value, TestContent.Shapes);
        world.MeetingTalks = MeetingTests.SilentTalks(world);
        for (int i = 1; i <= guests; ++i)
        {
            Assert.Equal(JoinResult.Joined, world.Join($"g{i}", $"Guest {i}"));
            world.UndockShown($"g{i}");
        }
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.Story.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Clock.FramesIntoDay = -100000;   // no day meanwhile
        world.Clock.FramesIntoRoll = -100000;   // nor roll
        return world;
    }

    private static void Frames(GameWorld world, int frames, string? id = null, ShipInput input = ShipInput.None)
    {
        for (int i = 0; i < frames; ++i)
        {
            if (id is not null)
                world.SubmitInput(id, world.Frame + 1, input);
            world.Step();
        }
    }

    // A player's ship put somewhere in hyperspace or QuasiSpace, at rest, off any star or portal.
    private static void Put(GameWorld world, string id, short x, short y, bool quasi = false)
    {
        world.PutInHyperspace(id);
        if (quasi)
            world.PutInQuasiSpace(id, x, y);
        else
        {
            var ship = world.Find(id)!.Ship;
            ship.ArilouSpaceSide = 0;
            ship.Flight.PlaceAtUniverse(x, y);
            ship.Flight.Stop();
            ship.Flight.StarJustLeft = null;
        }
    }

    // Flown on (thrusting, facing 0) until the ship is in QuasiSpace or not, or it gives up.
    private static void FlyUntil(GameWorld world, string id, Func<PlayerShip, bool> done, int frames = 300)
    {
        var ship = world.Find(id)!.Ship;
        for (int i = 0; i < frames && !done(ship); ++i)
            Frames(world, 1, id, ShipInput.Thrust);
        Assert.True(done(ship), $"{id}: not there after {frames} frames ({ship.ArilouSpaceSide}, {ship.Flight.UniverseX}:{ship.Flight.UniverseY})");
    }

    [ContentFact]
    public void TheArilousPortalLeadsInAndOutAndOnlyWhileItsOpen()
    {
        var world = NewGame();
        var host = world.Host.Ship;
        // Shut: the ship flies over its place.
        Put(world, "h", StarMap.ArilouPortalX, StarMap.ArilouPortalY - 30);
        Frames(world, 60, "h", ShipInput.Thrust);
        Assert.Equal(0, host.ArilouSpaceSide);
        // Open (the 17th's event, ARILOU_SPACE opening): its counter climbs to 9 and a ship touching it goes in.
        world.Story!.Set("ARILOU_SPACE", Story.StoryState.ArilouOpening);
        Put(world, "h", StarMap.ArilouPortalX, StarMap.ArilouPortalY - 30);
        Frames(world, 12);
        Assert.Equal(9, world.Story.Get("ARILOU_SPACE_COUNTER"));
        FlyUntil(world, "h", s => s.Entry is { Kind: EntryKind.IntoQuasiSpace });
        Assert.Equal(Activity.Hyperspace, host.Activity);
        FlyUntil(world, "h", s => s.InQuasiSpace && s.Entry is null);
        Assert.Equal((StarMap.QuasiPortalX, StarMap.QuasiPortalY), (host.Flight.UniverseX, host.Flight.UniverseY));
        Assert.True(host.Flight.Quasi);
        // On QuasiSpace's portal as it spins in (side 2), off it once it flies away (3); back into it, out to hyperspace.
        Frames(world, 30);
        Assert.Equal(2, host.ArilouSpaceSide);
        FlyUntil(world, "h", s => s.ArilouSpaceSide == 3);
        host.Flight.Facing = 8;   // turned round, back at it
        FlyUntil(world, "h", s => s.Entry is { Kind: EntryKind.OutOfQuasiSpace });
        FlyUntil(world, "h", s => !s.InQuasiSpace && s.Entry is null);
        Assert.Equal((StarMap.ArilouPortalX, StarMap.ArilouPortalY), (host.Flight.UniverseX, host.Flight.UniverseY));
        Assert.False(host.Flight.Quasi);
        Frames(world, 30);
        Assert.Equal(1, host.ArilouSpaceSide);   // on hyperspace's portal, as it came out of it
    }

    // Audit finding F20: a ship sitting on the Arilou's portal (just out of QuasiSpace) stays on it with another
    // player's spawner portal open in reach, untouched: only the portals it touched keep it there, and it touched
    // the one it's on.
    [ContentFact]
    public void AShipOnTheArilousPortalStaysOnItWithAFriendsPortalInReach()
    {
        var world = NewGame();
        var host = world.Host.Ship;
        world.Story!.Set("ARILOU_SPACE", Story.StoryState.ArilouOpening);
        Put(world, "h", StarMap.ArilouPortalX, StarMap.ArilouPortalY - 30);
        Frames(world, 12);
        FlyUntil(world, "h", s => s.InQuasiSpace && s.Entry is null);
        Frames(world, 30);
        FlyUntil(world, "h", s => s.ArilouSpaceSide == 3);
        host.Flight.Facing = 8;
        FlyUntil(world, "h", s => !s.InQuasiSpace && s.Entry is null);
        Frames(world, 30);
        Assert.Equal(1, host.ArilouSpaceSide);
        // Another player's spawner portal opens in reach, not touching the host.
        Put(world, "g1", StarMap.ArilouPortalX + 200, StarMap.ArilouPortalY);
        world.Find("g1")!.Ship.Portal = new SpawnedPortal((short)(StarMap.ArilouPortalX + 30), StarMap.ArilouPortalY,
            SpawnedPortal.Open) { ClosingFrames = 1000 };
        for (int i = 0; i < 30; ++i)
        {
            Frames(world, 1);
            Assert.True((host.ArilouSpaceSide, host.Entry) == (1, null), $"frame {i}: side {host.ArilouSpaceSide}");
        }
        Assert.Contains(host.PortalElements, e => e.Owner == "g1");

        // Its own spawner's portal beside the Arilou's, as UQM's one ship may open it there: flying off one while
        // still on the other, the one left untouched puts it off, and it goes through the other (UQM's, review).
        world.Find("g1")!.Ship.Portal = null;
        host.Portal = new SpawnedPortal((short)(StarMap.ArilouPortalX + 6), StarMap.ArilouPortalY, SpawnedPortal.Open)
            { ClosingFrames = 1000 };
        Frames(world, 2);
        Assert.Equal(1, host.ArilouSpaceSide);
        host.Flight.Facing = 4;   // towards its own portal's side
        for (int i = 0; i < 60 && host.Entry is null; ++i)
            Frames(world, 1, "h", ShipInput.Thrust);
        Assert.Equal(EntryKind.IntoQuasiSpace, host.Entry?.Kind);
    }

    [ContentFact]
    public void QuasiSpacesVorticesLeadOutToTheirExitsAndBurnNoFuel()
    {
        var world = NewGame(guests: 0);
        var host = world.Host.Ship;
        var vortex = Systems.Value.Map.QuasiSpace.Stars[1];
        Put(world, "h", vortex.X, (short)(vortex.Y - 30), quasi: true);
        host.Flight.Fuel = 0;   // no fuel: it flies in QuasiSpace all the same
        FlyUntil(world, "h", s => s.Entry is { Kind: EntryKind.Vortex });
        Assert.Equal(1, host.Entry!.Star);
        Assert.Equal(0u, host.Flight.Fuel);
        FlyUntil(world, "h", s => s.Entry is null);
        Assert.Equal((0, Systems.Value.Map.QuasiExits[1]), (host.ArilouSpaceSide, (host.Flight.UniverseX, host.Flight.UniverseY)));
        // A QuasiSpace star's place in hyperspace is no star there: the hyperspace star at a vortex's coordinates isn't entered from QuasiSpace.
        var star = Systems.Value.Map.Stars.First(s => s.X > 1000 && s.X < 9000 && s.Y > 1000 && s.Y < 9000);
        Put(world, "h", star.X, (short)(star.Y - 30), quasi: true);
        host.Flight.Fuel = 5000;
        Frames(world, 60, "h", ShipInput.Thrust);
        Assert.Null(host.SystemStar);
        Assert.True(host.InQuasiSpace);
        Assert.Equal(5000u, host.Flight.Fuel);
    }

    [ContentFact]
    public void TheArilouAtHomeTalkUnderTheirLockAndAShipPassesOverWhileAnotherHasIt()
    {
        var world = NewGame();
        world.DialogueLocks = Comm.DialogueLocks.Load(DataDir);
        var home = Systems.Value.Map.QuasiSpace.Stars[StarMap.ArilouHome];
        Put(world, "h", home.X, (short)(home.Y - 30), quasi: true);
        FlyUntil(world, "h", s => s.Meeting is not null);
        var m = world.MeetingOf("h")!;
        Assert.True(m.ArilouHome && m.Ships.Count == 0 && m.Star is null);
        Assert.True(world.Host.Ship.InQuasiSpace);
        // Another player at the homeworld while the host talks to them: passes over it, told who's talking.
        Put(world, "g1", home.X, (short)(home.Y - 30), quasi: true);
        Frames(world, 60, "g1", ShipInput.Thrust);
        Assert.Null(world.MeetingOf("g1"));
        Assert.Contains(world.TakeNotices(), n => n.PlayerId == "g1" && n.Event == NoticeEvent.Talking);
        // The host's talk over (at peace, no ships, no battle): back on the homeworld, spinning in, which it can't
        // fall into again until it has left it.
        if (m.Step == MeetingStep.Encounter)
            Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        MeetingTests.HearAnyClosing(world, "h");
        Assert.Equal(MeetingStep.Done, m.Step);
        Assert.Null(m.Battle);
        Frames(world, 40);
        Assert.Equal(StarMap.ArilouHome, world.Host.Ship.Flight.StarJustLeft);
        Assert.Null(world.MeetingOf("h"));
    }

    [ContentFact]
    public void TheSpawnersPortalIsItsUsersOthersFollowAndItClosesAfter()
    {
        var world = NewGame(guests: 2);
        world.Story!.Set("PORTAL_SPAWNER_ON_SHIP", 1);
        Put(world, "h", 3000, 3000);
        Put(world, "g1", 3000, 3040);
        Put(world, "g2", 6000, 6000);
        world.Find("g1")!.Ship.Flight.Facing = 8;   // facing the portal to be, below it
        int spawner = world.Story.Rules.Devices.All.Single(d => d.Name == "PORTAL_SPAWNER_DEVICE").Id;
        Assert.Equal(DeviceOutcome.Portal, world.UseDevice("h", spawner));
        var portal = world.Host.Ship.Portal!;
        Assert.Equal(((short)3000, (short)3000), (portal.X, portal.Y));
        // Its user is on it, and spins in at once; the portal grows to its full size.
        FlyUntil(world, "h", s => s.Entry is { Kind: EntryKind.IntoQuasiSpace });
        Frames(world, 12);
        Assert.Equal(SpawnedPortal.Open, portal.Counter);
        // Every other ship sees it (in hyperspace: the host's ship carries it in the snapshot).
        var snap = world.Snapshot().Ships.Single(s => s.Id == "h");
        Assert.Equal((10, 3000, 3000), (snap.PortalCounter, snap.PortalX, snap.PortalY));
        FlyUntil(world, "h", s => s.InQuasiSpace && s.Entry is null);
        // Gone through: it stays open for the others the setting's seconds, and a friend close by follows.
        Assert.NotNull(portal.ClosingFrames);
        FlyUntil(world, "g1", s => s.InQuasiSpace, frames: 100);
        Assert.Equal((StarMap.QuasiPortalX, StarMap.QuasiPortalY), (world.Find("g1")!.Ship.Flight.UniverseX, world.Find("g1")!.Ship.Flight.UniverseY));
        Frames(world, (int)(world.Settings.PortalCloseSeconds * GameClock.FramesPerSecond) + 2);
        Assert.Null(world.Host.Ship.Portal);
        // Nobody else's portal: the far guest never had one.
        Assert.Null(world.Find("g2")!.Ship.Portal);
    }

    [ContentFact]
    public void ASpawnersUserIsKeptFromStarsUntilItGoesThroughAndItsPortalClosesAsItLeaves()
    {
        var world = NewGame();
        world.Story!.Set("PORTAL_SPAWNER_ON_SHIP", 1);
        var star = Systems.Value.Map.Stars.First(s => s.X > 1000 && s.X < 9000 && s.Y > 1000 && s.Y < 9000);
        Put(world, "g1", star.X, (short)(star.Y - 30));
        // A portal of its own open far away (as if left behind at speed): it doesn't enter the star.
        world.Find("g1")!.Ship.Portal = new SpawnedPortal(100, 100);
        Frames(world, 80, "g1", ShipInput.Thrust);
        Assert.Null(world.Find("g1")!.Ship.SystemStar);
        // Leaving the game closes it at once.
        world.Leave("g1");
        Assert.Null(world.Find("g1")!.Ship.Portal);
    }

    [ContentFact]
    public void EveryPlaceCheckComparesTheSide()
    {
        var world = NewGame(guests: 2);
        var host = world.Host;
        Put(world, "h", 5800, 6100);
        Put(world, "g1", 5800, 6100, quasi: true);   // the same coordinates, in QuasiSpace
        Put(world, "g2", 5810, 6100, quasi: true);
        Frames(world, 2);
        var g1 = world.Find("g1")!;
        // Fuel gifts (Gift.CloseBy): not across the sides, but within QuasiSpace.
        Assert.False(GameWorld.CloseBy(host, g1));
        Assert.True(GameWorld.CloseBy(g1, world.Find("g2")!));
        Assert.False(Gift.CloseBy(null, 5800, 6100, null, 5800, 6100, false, true));
        // The encounters: a QuasiSpace ship isn't in hyperspace (no roll, no group flies at it or meets it).
        Assert.True(GameWorld.InHyperspace(host));
        Assert.False(GameWorld.InHyperspace(g1));
        Assert.True(GameWorld.InHqSpace(g1));
        Put(world, "h", 1000, 1000);   // the host out of the way
        var group = MeetingTests.GroupBy(world, "g1", "SPATHI_SHIP");
        Frames(world, 60);
        Assert.Null(world.MeetingOf("g1"));
        Assert.Null(group.MeetingPlayer);
        // No element made round a ship in QuasiSpace (AddEncounterElement): with nobody in hyperspace near, it goes.
        Assert.True(!world.Encounters!.List.Contains(group) || group.Element is null);
        // The snapshot: each ship's side; the groups seen only from hyperspace.
        var snapshot = world.Snapshot();
        Assert.Equal((0, 3), (snapshot.Ships.Single(s => s.Id == "h").ArilouSide, snapshot.Ships.Single(s => s.Id == "g1").ArilouSide));
        Assert.True(snapshot.Ships.Single(s => s.Id == "g1").InQuasiSpace);
        foreach (var g in snapshot.Groups ?? Array.Empty<GroupSnapshot>())
            Assert.False(GroupSnapshot.Sees(snapshot.Ships.Single(s => s.Id == "g1"), g));
        // A group in hyperspace at a QuasiSpace ship's very coordinates isn't seen from there; from hyperspace it is.
        var seenBy = snapshot.Ships.Single(s => s.Id == "g1");
        var at = new GroupSnapshot(1, null, 0, 0, seenBy.LogX, seenBy.LogY);
        Assert.False(GroupSnapshot.Sees(seenBy, at));
        Assert.True(GroupSnapshot.Sees(seenBy with { ArilouSide = 0 }, at));
        // Notices' nearness: a QuasiSpace ship isn't near a hyperspace place, nor a hyperspace ship near QuasiSpace's.
        Assert.False(world.IsNear(g1, null, 5800, 6100));
        Assert.True(world.IsNear(g1, null, 5800, 6100, quasi: true));
        Assert.False(world.IsNear(host, null, 5800, 6100, quasi: true));
    }

    [ContentFact]
    public void ABattlesMarkerAndAWreckAreNotReachedFromQuasiSpace()
    {
        var world = NewGame(guests: 2);
        world.BattleKit = WorldBattleTests.Kit();
        Put(world, "h", 5800, 6100);
        Put(world, "g1", 5800, 6100, quasi: true);
        Put(world, "g2", 5800, 6200, quasi: true);
        var wb = world.StartBattle("h", WorldBattleTests.Ilwrath);
        Assert.False(wb.Place.Quasi);
        // A QuasiSpace ship flying over the battle's coordinates doesn't join it.
        Assert.False(world.LetIntoBattle("g2"));
        Frames(world, 60, "g2", ShipInput.Thrust);
        Assert.Null(world.Find("g2")!.Ship.Battle);
        // The rescue screen's wrecks: only those in the ship's own space.
        var me = world.Snapshot().Ships.Single(s => s.Id == "g1");
        var wreck = me with { Id = "w", Wrecked = true, ArilouSide = 0 };
        var snapshot = world.Snapshot() with { Ships = new[] { me, wreck } };
        Assert.Empty(Session.RescueScreen.WrecksHere(snapshot, "g1"));
        snapshot = snapshot with { Ships = new[] { me, wreck with { ArilouSide = 3 } } };
        Assert.Single(Session.RescueScreen.WrecksHere(snapshot, "g1"));
    }

    [ContentFact]
    public void ALeaversContainerInQuasiSpaceIsTakenOnlyFromThere()
    {
        var world = NewGame(guests: 2);
        Put(world, "g1", 5800, 6100, quasi: true);
        world.SetDevice("g1", "MAIDENS_ON_SHIP");
        world.Leave("g1");
        var c = Assert.Single(world.Containers);
        Assert.True(c.Place.Quasi && c.Place.Star is null);
        Assert.True(Assert.Single(world.Snapshot().Containers!).Quasi);
        // A ship in hyperspace flying over its coordinates doesn't take it; one in QuasiSpace does.
        Put(world, "g2", 5800, 6050);
        world.Find("g2")!.Ship.Flight.Facing = 0;   // toward it, and over it
        Frames(world, 300, "g2", ShipInput.Thrust);
        Assert.True(world.Find("g2")!.Ship.Flight.UniverseY > 6120,
            $"{world.Find("g2")!.Ship.Activity} {world.Find("g2")!.Ship.SystemStar} {world.Find("g2")!.Ship.Flight.UniverseX}:{world.Find("g2")!.Ship.Flight.UniverseY}");
        Assert.Single(world.Containers);
        Put(world, "g2", 5800, 6050, quasi: true);
        world.Find("g2")!.Ship.Flight.Facing = 0;
        Frames(world, 300, "g2", ShipInput.Thrust);
        Assert.Empty(world.Containers);
        Assert.Contains(world.Story!.Rules.Devices.All.Single(d => d.Field == "MAIDENS_ON_SHIP").Id, world.Find("g2")!.Ship.Hold.Devices);
    }

    [ContentFact]
    public void TheSideThePortalAndAQuasiSpaceContainerAreSavedAndLoaded()
    {
        var world = NewGame(guests: 2);
        Put(world, "h", 5100, 5100, quasi: true);
        Put(world, "g1", 3000, 3000);
        world.Find("g1")!.Ship.Portal = new SpawnedPortal(3000, 3000, 4);
        Put(world, "g2", 5000, 5200, quasi: true);
        world.SetDevice("g2", "MAIDENS_ON_SHIP");
        world.Leave("g2");
        string json = HostSave.ToJson(world);
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        Assert.Equal(HostSave.Version, node["version"]!.GetValue<int>());
        var loaded = HostSave.FromJson(json, Systems.Value, TestContent.Shapes);
        Assert.Equal(3, loaded.Host.Ship.ArilouSpaceSide);
        Assert.True(loaded.Host.Ship.Flight.Quasi);
        Assert.Equal((4, (short)3000, (short)3000), (loaded.Find("g1")!.Ship.Portal!.Counter, loaded.Find("g1")!.Ship.Portal!.X,
            loaded.Find("g1")!.Ship.Portal!.Y));
        Assert.True(loaded.Containers.Single(c => c.Owner == "g2").Place.Quasi);
        // Refused: a side out of range; a ship in QuasiSpace in a system; a spawner's portal in QuasiSpace, or with
        // its counter or place out of range; a star just left that isn't one of QuasiSpace's.
        void Refused(Action<System.Text.Json.Nodes.JsonNode> spoil, string what)
        {
            var bad = System.Text.Json.Nodes.JsonNode.Parse(json)!;
            spoil(bad);
            var e = Assert.Throws<InvalidDataException>(() => HostSave.FromJson(bad.ToJsonString(), Systems.Value, TestContent.Shapes));
            Assert.Contains(what, e.Message);
        }
        System.Text.Json.Nodes.JsonNode Player(System.Text.Json.Nodes.JsonNode save, string id) =>
            save["players"]!.AsArray().Single(p => p!["id"]!.GetValue<string>() == id)!;
        System.Text.Json.Nodes.JsonNode Node(string text) => System.Text.Json.Nodes.JsonNode.Parse(text)!;
        Refused(s => Player(s, "g1")["quasi"] = Node("{\"side\": 9}"), "QuasiSpace side");
        Refused(s =>
        {
            var g1 = Player(s, "g1");
            g1["quasi"] = Node("{\"side\": 3}");
            g1["system_star"] = 82;
        }, "QuasiSpace side");
        Refused(s => Player(s, "h")["quasi"] = Node("{\"side\": 3, \"portal_counter\": 2, \"portal_x\": 100, \"portal_y\": 100}"),
            "spawner's portal");
        Refused(s => Player(s, "g1")["quasi"] = Node("{\"side\": 0, \"portal_counter\": 11, \"portal_x\": 100, \"portal_y\": 100}"),
            "spawner's portal");
        Refused(s => Player(s, "g1")["quasi"] = Node("{\"side\": 0, \"portal_counter\": 2, \"portal_x\": 10000, \"portal_y\": 100}"),
            "spawner's portal");
        Refused(s => Player(s, "h")["flight"]!["star_just_left"] = 16, "star_just_left");
        // In QuasiSpace a star just left of its 16 loads (the homeworld, 15).
        var home = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        Player(home, "h")["flight"]!["star_just_left"] = 15;
        Assert.Equal(15, HostSave.FromJson(home.ToJsonString(), Systems.Value, TestContent.Shapes).Host.Ship.Flight.StarJustLeft);
    }

    [ContentFact]
    public void AGuestJoiningTheHostInQuasiSpaceUndocksThere()
    {
        var world = NewGame(guests: 0);
        Put(world, "h", 5100, 5100, quasi: true);
        Assert.Equal(JoinResult.Joined, world.Join("g9", "Late"));
        var ship = world.Find("g9")!.Ship;
        Assert.True(ship.InQuasiSpace);
        Assert.Equal((world.Host.Ship.Flight.LogX, world.Host.Ship.Flight.LogY), (ship.Flight.LogX, ship.Flight.LogY));
    }

    [ContentFact]
    public void TheMarkersInAndToQuasiSpaceGoByTheWayThere()
    {
        var world = NewGame(guests: 2);
        var map = Systems.Value.Map;
        Put(world, "h", 3000, 3000);
        Put(world, "g1", 5100, 5100, quasi: true);
        Put(world, "g2", 4000, 7700);   // near the first vortex's exit (4091 : 7748)
        Frames(world, 2);
        var snapshot = world.Snapshot();
        var host = world.Host.Ship.Flight;
        // From hyperspace, the guest in QuasiSpace has no marker while no portal is open...
        var targets = EdgeMarkers.InHyperspace(snapshot, "h", host.LogX, host.LogY, map, s => "star");
        Assert.DoesNotContain(targets, t => t.Label.StartsWith("Guest 1"));
        // ...and is pointed at by the Arilou's portal while it's open.
        targets = EdgeMarkers.InHyperspace(snapshot, "h", host.LogX, host.LogY, map, s => "star", quasi: false, arilouCounter: 9);
        var g1 = targets.Single(t => t.Label.StartsWith("Guest 1"));
        Assert.Contains("QuasiSpace, by the portal", g1.Label);
        // The portal (438 : 6372) lies up and left of the host at 3000 : 3000.
        var toPortal = EdgeMarkers.Place(g1, IpGeometry.ScreenWidth, IpGeometry.ScreenHeight, 4)!;
        Assert.True(toPortal.AtEdge && toPortal.DirX < 0 && toPortal.DirY < 0, $"{toPortal}");
        // From QuasiSpace, the guest in hyperspace by the vortex whose exit is nearest it (the first's).
        var q = world.Find("g1")!.Ship.Flight;
        targets = EdgeMarkers.InHyperspace(snapshot, "g1", q.LogX, q.LogY, map, s => "star", quasi: true);
        var g2 = targets.Single(t => t.Label.StartsWith("Guest 2"));
        Assert.Contains("by a vortex", g2.Label);
        // The first vortex (4760 : 4580) lies down and left of the guest at 5100 : 5100 (universe y up, the screen's down).
        var way = EdgeMarkers.Place(g2, IpGeometry.ScreenWidth, IpGeometry.ScreenHeight, 4)!;
        Assert.True(way.AtEdge && way.DirX < 0 && way.DirY > 0, $"{way}");
        // Not drawn as if in hyperspace at its coordinates: the host isn't on the QuasiSpace guest's screen.
        Put(world, "h", 5100, 5100);
        Frames(world, 2);
        snapshot = world.Snapshot();
        targets = EdgeMarkers.InHyperspace(snapshot, "g1", q.LogX, q.LogY, map, s => "star", quasi: true);
        Assert.False(targets.Single(t => t.Label.StartsWith("Host")).Drawn);
    }

    [ContentFact]
    public void TheSpawnersUseClosesTheMenuAndThePanelSaysQuasiSpace()
    {
        var world = NewGame();
        world.Story!.Set("PORTAL_SPAWNER_ON_SHIP", 1);
        Put(world, "g1", 3000, 3000);
        Frames(world, 1);
        var me = new Session.PlayerSession(Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        me.Observe(world.Snapshot());
        me.PressMenu(Crateris.Core.Systems.MenuKey.Cancel);   // the hyperspace menu
        Assert.NotNull(me.FlightMenu);
        int spawner = world.Story.Rules.Devices.All.Single(d => d.Name == "PORTAL_SPAWNER_DEVICE").Id;
        me.DeviceUsed(world.UseDevice("g1", spawner));
        Assert.Null(me.FlightMenu);   // DoHyperspaceMenu's PORTAL_COUNTER test: back to flight, spinning in
        // Spinning in: "entering a portal"; through: the panel's place is QuasiSpace's.
        for (int i = 0; i < 300 && !world.Find("g1")!.Ship.InQuasiSpace; ++i)
        {
            world.Step();
            me.Observe(world.Snapshot());
            if (world.Find("g1")!.Ship.Entry is { Kind: EntryKind.IntoQuasiSpace } && me.Entering)
                Assert.Contains(me.StatusLines(), l => l.StartsWith("You: entering a portal to QuasiSpace, hyperspace 300.0 : 300.0"));
        }
        Frames(world, 1);
        me.Observe(world.Snapshot());
        Assert.Contains("You: QuasiSpace 500.0 : 500.0", me.StatusLines());
        // The host, still in hyperspace, listed there.
        Assert.Contains(me.StatusLines(), l => l.Contains("Host") && l.Contains("hyperspace"));
        // A menu opened in QuasiSpace stays while it flies there, and closes as the ship is back in hyperspace
        // (another place, at the same coordinates).
        Frames(world, 30);
        me.Observe(world.Snapshot());
        me.PressMenu(Crateris.Core.Systems.MenuKey.Cancel);
        Assert.NotNull(me.FlightMenu);
        Frames(world, 1);
        me.Observe(world.Snapshot());
        Assert.NotNull(me.FlightMenu);
        world.Find("g1")!.Ship.ArilouSpaceSide = 0;
        Frames(world, 1);
        me.Observe(world.Snapshot());
        Assert.Null(me.FlightMenu);
    }

    [ContentFact]
    public void APlayerLeavingMidCrossingStaysWhereItTouchedOnItsSide()
    {
        var world = NewGame();
        world.Story!.Set("ARILOU_SPACE", Story.StoryState.ArilouOpening);
        world.Story.Set("ARILOU_SPACE_COUNTER", 9);
        Put(world, "g1", StarMap.ArilouPortalX, StarMap.ArilouPortalY - 30);
        FlyUntil(world, "g1", s => s.Entry is { Crossing: true });
        var ship = world.Find("g1")!.Ship;
        var (x, y) = (ship.Flight.LogX, ship.Flight.LogY);
        world.Leave("g1");
        Assert.Null(ship.Entry);
        Assert.Null(ship.Spin);
        Assert.Equal((0, x, y), (ship.ArilouSpaceSide, ship.Flight.LogX, ship.Flight.LogY));
        // Back: on the portal it touched, as a loaded game's ship (CHECK_LOAD), not taken through at once
        // (review round 1: with frames passing while it's away, its first frame back has the portal's elements).
        Frames(world, 5);
        Assert.Equal(JoinResult.Rejoined, world.Join("g1", "Guest 1"));
        Frames(world, 5);
        Assert.Equal(1, ship.ArilouSpaceSide);
        Assert.Null(ship.Entry);
        // Saved mid-crossing (the save keeps it where it touched, side 0), loaded and joined: the same; and the
        // guest saved at side 0 on the portal itself (review round 2), joining a few frames after the host.
        Put(world, "h", StarMap.ArilouPortalX, StarMap.ArilouPortalY - 30);
        FlyUntil(world, "h", s => s.Entry is { Crossing: true });
        Put(world, "g1", StarMap.ArilouPortalX, StarMap.ArilouPortalY);
        Assert.Equal(0, ship.ArilouSpaceSide);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), Systems.Value, TestContent.Shapes);
        loaded.Story!.Set("STARBASE_AVAILABLE", 1);
        loaded.Clock.FramesIntoDay = -100000;
        loaded.Clock.FramesIntoRoll = -100000;
        Assert.Equal(JoinResult.Rejoined, loaded.Join("h", "Host"));
        Frames(loaded, 3);
        Assert.Equal(JoinResult.Rejoined, loaded.Join("g1", "Guest 1"));
        Frames(loaded, 5);
        Assert.Equal((1, 1), (loaded.Host.Ship.ArilouSpaceSide, loaded.Find("g1")!.Ship.ArilouSpaceSide));
        Assert.Null(loaded.Host.Ship.Entry);
        Assert.Null(loaded.Find("g1")!.Ship.Entry);
    }

    [ContentFact]
    public void ANewEscortUndockingByTheHostMidCrossingIsPutOnThePortal()
    {
        var world = NewGame(guests: 0);
        world.Story!.Set("ARILOU_SPACE", Story.StoryState.ArilouOpening);
        world.Story.Set("ARILOU_SPACE_COUNTER", 9);
        Put(world, "h", StarMap.ArilouPortalX, StarMap.ArilouPortalY - 30);
        FlyUntil(world, "h", s => s.Entry is { Crossing: true });
        Assert.Equal(JoinResult.Joined, world.Join("g9", "Late"));
        var ship = world.Find("g9")!.Ship;
        Frames(world, 5);
        Assert.Equal(1, ship.ArilouSpaceSide);
        Assert.Null(ship.Entry);
    }

    [ContentFact]
    public void AShipAtRestOnAHyperspaceStarIsOnItAndDoesntFallInAsItMoves()
    {
        // Reading (as): hyper_collision's CurStarDescPtr for a ship at rest on a star (as a loaded game's, or one
        // back from a meeting or out of a vortex there): it flies off the star, not into it.
        var world = NewGame(guests: 0);
        var star = Systems.Value.Map.Stars.First(s => s.X > 1000 && s.X < 9000 && s.Y > 1000 && s.Y < 9000);
        Put(world, "h", star.X, star.Y);
        var host = world.Host.Ship;
        Frames(world, 2);
        Assert.Equal(star.Number, host.Flight.StarJustLeft);
        Frames(world, 60, "h", ShipInput.Thrust);
        Assert.Null(host.SystemStar);
        Assert.Null(host.Entry);
        Assert.Null(host.Flight.StarJustLeft);   // off it: forgotten
    }

    [ContentFact]
    public void ASpawnersPortalLeftForTheOthersDoesntCloseDuringAPause()
    {
        var world = NewGame(guests: 0);
        Put(world, "h", 3000, 3000);
        var portal = new SpawnedPortal(1000, 1000, SpawnedPortal.Open) { ClosingFrames = 10 };
        world.Host.Ship.Portal = portal;
        world.SetHostPause(true);
        Frames(world, 200);
        world.SetHostPause(false);
        Frames(world, 5);
        Assert.Same(portal, world.Host.Ship.Portal);
        Frames(world, 10);
        Assert.Null(world.Host.Ship.Portal);
    }

    [ContentFact]
    public void TheClientDrawsTheSpawnersPortalAsTheWorldMadeItsElement()
    {
        // Review round 1: the snapshot's counter is the one SeedUniverse made the elements with (before it goes
        // up), so the client's frame and place are the world's, frame by frame as it grows.
        var world = NewGame();
        Put(world, "h", 3000, 3000);
        Put(world, "g1", 3000, 3020);
        var portal = world.Host.Ship.Portal = new SpawnedPortal(3005, 3005);
        var g1 = world.Find("g1")!;
        void Same()
        {
            var drawn = Portals.Open(world.Snapshot(), quasiSpace: false, arilouCounter: 0);
            var made = g1.Ship.PortalElements;
            Assert.Equal(made.Select(e => (e.X, e.Y, e.Frame)), drawn.Select(p => (p.X, p.Y, p.Frame)));
        }
        for (int i = 0; i < 12; ++i)
        {
            Frames(world, 1);
            Same();
        }
        // Closing (review round 2): no element of a portal no client is sent, the frame it goes and after.
        portal.ClosingFrames = 3;
        for (int i = 0; i < 6; ++i)
        {
            Frames(world, 1);
            Same();
        }
        Assert.Null(world.Host.Ship.Portal);
        Assert.Empty(g1.Ship.PortalElements);
        // A ship joining as a portal grows sees it at the size the others do (its elements made at once).
        world.Host.Ship.Portal = new SpawnedPortal(3005, 3005);
        Frames(world, 2);   // made at 2, raised to 3: a size apart
        world.Leave("g1");
        Assert.Equal(JoinResult.Rejoined, world.Join("g1", "Guest 1"));
        Same();
    }

    [ContentFact]
    public void StartQuasiSpacePutsTheHostThereAndStartAtTakesItOut()
    {
        var host = Session.HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Value.Map), "h", "Host",
            Systems.Value, TestContent.Shapes);
        var world = host.World;
        world.MeetingTalks = MeetingTests.SilentTalks(world);
        world.DialogueLocks = Comm.DialogueLocks.Load(DataDir);
        Assert.Equal("Starting in QuasiSpace at 5100:5200", host.StartInQuasiSpace(5100, 5200));
        Assert.Equal((3, (short)5100, (short)5200), (world.Host.Ship.ArilouSpaceSide, world.Host.Ship.Flight.UniverseX, world.Host.Ship.Flight.UniverseY));
        // No group comes to QuasiSpace (--start-encounter's; the options refuse the two together).
        Assert.Throws<InvalidOperationException>(() => world.AddEncounterNear("h", world.Story!.Rules.RaceIndex("SPATHI_SHIP"), 1));
        host.StartAt(3000, 3000);
        Assert.Equal(0, world.Host.Ship.ArilouSpaceSide);
        // A spawner's portal open in hyperspace (a loaded game's) doesn't follow the ship into QuasiSpace: dropped, so
        // nothing keeps it from QuasiSpace's stars and the save loads.
        world.Host.Ship.Portal = new SpawnedPortal(3000, 3000, 5);
        host.StartInQuasiSpace(5100, 5200);
        Assert.Null(world.Host.Ship.Portal);
        Assert.Null(HostSave.FromJson(HostSave.ToJson(world), Systems.Value, TestContent.Shapes).Host.Ship.Portal);
        // Review round 2: put on an open portal by either option (a loaded game's, already joined elsewhere), the
        // ship is as a loaded game's there: on the portal, not taken through. --start-at drops a spawner's portal
        // left open by the save too (it would keep the ship from the stars).
        world.Story!.Set("ARILOU_SPACE", Story.StoryState.ArilouOpening);
        world.Story.Set("ARILOU_SPACE_COUNTER", 9);
        world.Host.Ship.Portal = new SpawnedPortal(1000, 1000, 5);
        host.StartAt(StarMap.ArilouPortalX, StarMap.ArilouPortalY);
        Assert.Null(world.Host.Ship.Portal);
        Frames(world, 5);
        Assert.Equal(1, world.Host.Ship.ArilouSpaceSide);
        Assert.Null(world.Host.Ship.Entry);
        host.StartInQuasiSpace(StarMap.QuasiPortalX, StarMap.QuasiPortalY);
        Frames(world, 5);
        Assert.Equal(2, world.Host.Ship.ArilouSpaceSide);
        Assert.Null(world.Host.Ship.Entry);
    }

    [Fact]
    public void TheSnapshotCarriesTheSideThePortalTheCrossingAndAContainersSide()
    {
        var ship = new ShipSnapshot("a", "A", false, ShipKind.Escort, 1, 2, 3, 4, 5, 6, 7, 8, 9, false, false,
            Entry: new StarEntryState(10, 1, 2, 3, 4, 5, -1, 20, null, EntryKind.IntoQuasiSpace, 438, 6372),
            ArilouSide: 2, PortalCounter: 7, PortalX: 3000, PortalY: 4000);
        var snap = new WorldSnapshot(11, 2155, 3, 17, new[] { ship },
            Containers: new[] { new ContainerSnapshot(1, "B", null, null, 50, 60, 2, Quasi: true) });
        var w = new Net.WireWriter();
        Net.SnapshotCodec.Encode(w, snap);
        var back = Net.SnapshotCodec.Decode(w.Written);
        var s = Assert.Single(back.Ships);
        Assert.Equal((2, 7, 3000, 4000), (s.ArilouSide, s.PortalCounter, s.PortalX, s.PortalY));
        Assert.Equal(ship.Entry, s.Entry);
        Assert.True(Assert.Single(back.Containers!).Quasi);
    }

    [Fact]
    public void TheSnapshotRefusesBadQuasiSpaceFields()
    {
        static byte[] Encode(WorldSnapshot s)
        {
            var w = new Net.WireWriter();
            Net.SnapshotCodec.Encode(w, s);
            return w.Written.ToArray();
        }
        var ship = new ShipSnapshot("a", "A", false, ShipKind.Escort, 0, 0, 0, 0, 0, 0, 0, 0, 0, false, false, ArilouSide: 3);
        var ok = new WorldSnapshot(1, 2155, 3, 17, new[] { ship });
        Assert.Equal(3, Net.SnapshotCodec.Decode(Encode(ok)).Ships[0].ArilouSide);
        // A portal's counter past 10.
        Assert.Throws<InvalidDataException>(() => Net.SnapshotCodec.Decode(Encode(ok with { Ships = new[] { ship with { PortalCounter = 11 } } })));
        // A container in QuasiSpace and a system.
        Assert.Throws<InvalidDataException>(() => Net.SnapshotCodec.Decode(Encode(ok with
        {
            Containers = new[] { new ContainerSnapshot(1, "B", 82, null, 0, 0, 1, Quasi: true) },
        })));
        // An entry of no kind.
        Assert.Throws<InvalidDataException>(() => Net.SnapshotCodec.Decode(Encode(ok with
        {
            Ships = new[] { ship with { Entry = new StarEntryState(1, 0, 0, 0, 0, 0, 1, 20, Kind: (EntryKind)9) } },
        })));
        // The ship's flags past bit 11: the escort's (1 << 3) and side 3 (3 << 10) as written, bit 12 added.
        var bytes = Encode(ok);
        byte[] flags = { 0x90, 0x30 }, spoilt = { 0x90, 0x70 };   // zigzag varints of 3080 and 3080 | 1 << 12
        int at = bytes.AsSpan().IndexOf(flags);
        Assert.True(at > 0);
        spoilt.CopyTo(bytes, at);
        var e = Assert.Throws<InvalidDataException>(() => Net.SnapshotCodec.Decode(bytes));
        Assert.Contains("flags", e.Message);
    }

    [ContentFact]
    public void AShipLeavingASystemOntoAFriendsPortalIsPutOnIt()
    {
        // Review round 2: UQM's flagship comes into hyperspace APPEARING, spinning in NONSOLID and turning solid
        // with DEFY_PHYSICS on the spin's last frame (ship.c, hyper_transition): a spawner's portal at the star's
        // place puts the ship leaving the system on it then, untouched by it before (since 2026-11-30, the spin).
        var world = NewGame();
        var star = Systems.Value.Map.Stars.First(s => s.X > 1000 && s.X < 9000 && s.Y > 1000 && s.Y < 9000);
        world.PutInSystem("h", star.Number);
        Frames(world, 2);
        Put(world, "g1", (short)(star.X + 100), star.Y);
        world.Find("g1")!.Ship.Portal = new SpawnedPortal(star.X, star.Y, SpawnedPortal.Open) { ClosingFrames = 1000 };
        Frames(world, 1);
        world.PutInHyperspace("h");
        var host = world.Host.Ship;
        int spin = GameWorld.AppearingFrames(host.Flight.Facing, TestContent.Shapes!.HyperFlagship.Count) - 1;
        Assert.Equal(spin, host.AppearFrames);
        for (int i = 1; i < spin; ++i)
        {
            Frames(world, 1);
            Assert.True((host.ArilouSpaceSide, host.Entry, host.AppearFrames) == (0, null, spin - i), $"spin frame {i}");
        }
        // From the spin's last frame: put on it (side 1) for two frames, not taken through at once; then, the
        // Arilou's portal being shut (ARILOU_SPACE_COUNTER 0), arilou_space_death puts it off and it's taken
        // through, as the recording's "spawner's portal at rest" has UQM's loaded ship do.
        var sides = new List<(int, EntryKind?)>();
        for (int i = 0; i < 4; ++i)
        {
            Frames(world, 1);
            sides.Add((host.ArilouSpaceSide, host.Entry?.Kind));
        }
        Assert.Equal(new (int, EntryKind?)[] { (1, null), (1, null), (0, EntryKind.IntoQuasiSpace), (0, EntryKind.IntoQuasiSpace) }, sides);
        Assert.Null(host.SystemStar);
    }

    [ContentFact]
    public void DefyPhysicsIsSpentOnTheShipsNextFrameWhateverItDoes()
    {
        // Review rounds 3 and 4: a ship rejoining as it spins back in (its player gone mid-spin after a meeting
        // or a crossing, as the set-up here stands for) spends DEFY_PHYSICS on its first frame, a spin frame, as
        // UQM's spinning-in ship has it only on the frame it turns solid; it isn't carried on to its first frame
        // of flight. The gate opening as the spin ends (its first element made with that frame), the next frame's
        // touch takes it through, not puts it on the portal (the old carried-over flag did).
        var world = NewGame(guests: 0);
        Put(world, "h", StarMap.ArilouPortalX, StarMap.ArilouPortalY);   // the Arilou's portal shut
        var host = world.Host.Ship;
        host.DefyPhysics = true;
        host.AppearFrames = 1;
        world.Story!.Set("ARILOU_SPACE", Story.StoryState.ArilouOpening);
        world.Story.Set("ARILOU_SPACE_COUNTER", 9);
        Frames(world, 1);   // the spin in's last frame: no element yet to touch
        Assert.False(host.DefyPhysics);
        Frames(world, 2);
        Assert.Equal((0, EntryKind.IntoQuasiSpace), (host.ArilouSpaceSide, host.Entry?.Kind));
    }

}
