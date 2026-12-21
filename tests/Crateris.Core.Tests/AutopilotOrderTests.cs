// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The host's checks of a player's star map messages (stage 6b item 2,
/// co-op rule 10): the autopilot set or cleared in flight or orbit (the
/// ship's own place a clear, a clear unlocking the heading), refused for
/// another game, a player not in the game, a bad message, out of flight, a
/// wreck, the lander down, something in the way and the game over; held
/// under the pauses and taken in order as they lift (stage 6b item 7,
/// reading (hz)); from orbit, the map's closing leaving orbit on the
/// autopilot (planets.c:413-438), not with the lander down. The wire is
/// <see cref="AutopilotWireTests"/>'.
/// </summary>
[Trait("Topic", "world")]
public class AutopilotOrderTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private const int Sol = 82, Earth = 2, Luna = 1;
    private const short ToX = 2058, ToY = 475;
    private static readonly Lazy<TalkLibrary> Library =
        new(() => TestContent.With(p => TalkLibrary.Load(p, ConversationScripts.Load(DataDir))));

    private static HostSession NewHost(List<string> log)
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "host", "Host", systems, TestContent.Shapes);
        host.World.EncounterRaces = new HashSet<string>();   // no groups to meet meanwhile
        host.World.Clock.FramesIntoDay = -1000000;
        host.World.Clock.FramesIntoRoll = -1000000;
        host.Logged += log.Add;
        return host;
    }

    // A host with a guest (peer 1) put in hyperspace out of Sol, its spin back played unless asked not to.
    private static HostSession WithGuestInHyperspace(List<string> log, bool spinPlayed = true)
    {
        var host = NewHost(log);
        var world = host.World;
        host.Hello(1, "guest", "Guest", Protocol.Version);
        world.UndockShown("guest");
        world.PutInSystem("guest", Sol);
        world.PutInHyperspace("guest");
        Assert.True(world.Find("guest")!.Ship.AppearFrames > 0);
        for (int i = 0; i < 100 && spinPlayed && world.Find("guest")!.Ship.AppearFrames > 0; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(Activity.Hyperspace, world.Find("guest")!.Ship.Activity);
        return host;
    }

    private static StarMapRefusal Send(HostSession host, StarMapMessage message, int peer = 1) =>
        host.GuestStarMap(peer, message.Encode(), host.Game);

    [ContentFact]
    public void AGuestSetsItInFlightItsOwnPlaceClearsItAndItsClearUnlocksTheHeading()
    {
        var log = new List<string>();
        var host = WithGuestInHyperspace(log);
        var ship = host.World.Find("guest")!.Ship;
        var flight = ship.Flight;
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Opened));
        Assert.Contains("guest opened the star map", log);
        flight.Status |= HyperFlight.StatusAtMaxSpeed;
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Equal((ToX, ToY), flight.Autopilot);
        Assert.Equal(0, flight.Status & HyperFlight.StatusAtMaxSpeed);   // a new point unlocks the heading (rule 10)
        Assert.Contains($"guest set the autopilot to {ToX}:{ToY}", log);
        // Every client is sent it, and the ship flies to it with the map still open (question 16).
        Assert.Equal((ToX, ToY), host.World.Snapshot().Ships.Single(s => s.Id == "guest").Autopilot);
        int Distance() => Math.Abs(flight.UniverseX - ToX) + Math.Abs(flight.UniverseY - ToY);
        int before = Distance();
        for (int i = 0; i < 120; ++i)
            host.Step(ShipInput.None);
        Assert.True(Distance() < before, $"{Distance()} not nearer than {before}");
        Assert.Equal((ToX, ToY), flight.Autopilot);
        // The map's closing in flight changes nothing.
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Closed));
        Assert.Equal((ToX, ToY), flight.Autopilot);
        Assert.Equal(Activity.Hyperspace, ship.Activity);
        // The ship's own place is a clear at once (rule 10), its heading unlocked too.
        flight.Status |= HyperFlight.StatusAtMaxSpeed;
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Set(flight.UniverseX, flight.UniverseY)));
        Assert.Null(flight.Autopilot);
        Assert.Equal(0, flight.Status & HyperFlight.StatusAtMaxSpeed);
        Assert.Contains(log, l => l.StartsWith("guest set the autopilot to ") && l.EndsWith(", its own place: cleared"));
        // The player's clear unlocks the heading as a new point does (reading (fk)).
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Set(ToX, ToY)));
        flight.Status |= HyperFlight.StatusAtMaxSpeed;
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Clear));
        Assert.Null(flight.Autopilot);
        Assert.Equal(0, flight.Status & HyperFlight.StatusAtMaxSpeed);
        Assert.Contains("guest cleared the autopilot", log);
        Assert.Null(host.World.Snapshot().Ships.Single(s => s.Id == "guest").Autopilot);
        // The host's own goes the same way.
        host.World.PutInSystem("host", Sol);
        Assert.Equal(StarMapRefusal.None, host.OnStarMap("host", StarMapMessage.Set(ToX, ToY)));
        Assert.Equal((ToX, ToY), host.World.Host.Ship.Flight.Autopilot);
    }

    [ContentFact]
    public void RefusedForAnotherGameAPlayerNotInItAndABadMessageOrPoint()
    {
        var log = new List<string>();
        var host = WithGuestInHyperspace(log);
        var world = host.World;
        var flight = world.Find("guest")!.Ship.Flight;
        // Another game's (sent before a load), a peer not in the game, an unknown player.
        Assert.Equal(StarMapRefusal.OtherGame, host.GuestStarMap(1, StarMapMessage.Set(ToX, ToY).Encode(), host.Game + 1));
        Assert.Equal(StarMapRefusal.NotInGame, Send(host, StarMapMessage.Set(ToX, ToY), peer: 7));
        Assert.Equal(StarMapRefusal.NotInGame, world.OnStarMap("nobody", StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.NotInGame, host.OnStarMap("nobody", StarMapMessage.Opened));
        // A message that doesn't decode: an unknown kind, a point outside the universe, nothing at all.
        var w = new WireWriter();
        w.Byte((byte)StarMapMessageKind.Set);
        w.UInt(10000);
        w.UInt(5);
        Assert.Equal(StarMapRefusal.BadMessage, host.GuestStarMap(1, w.Written.ToArray(), host.Game));
        Assert.Equal(StarMapRefusal.BadMessage, host.GuestStarMap(1, new byte[] { 9 }, host.Game));
        Assert.Equal(StarMapRefusal.BadMessage, host.GuestStarMap(1, Array.Empty<byte>(), host.Game));
        Assert.Contains(log, l => l.StartsWith("guest's star map message is bad: "));
        Assert.Null(flight.Autopilot);
        // A player who has left: their ship waits in the world, not taking messages.
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Set(ToX, ToY)));
        host.GuestLeft(1);
        Assert.False(world.Find("guest")!.Present);
        Assert.Equal(StarMapRefusal.NotInGame, world.OnStarMap("guest", StarMapMessage.Clear));
        Assert.Equal(StarMapRefusal.NotInGame, Send(host, StarMapMessage.Clear));
        Assert.Equal((ToX, ToY), flight.Autopilot);
    }

    [ContentFact]
    public void RefusedInTheSpinBackForAWreckAndOutOfFlightAndHeldUnderThePauses()
    {
        var log = new List<string>();
        var host = WithGuestInHyperspace(log, spinPlayed: false);
        var world = host.World;
        var ship = world.Find("guest")!.Ship;
        // The spin back into hyperspace (hyper_transition): in the way, as for devices.
        Assert.Equal(StarMapRefusal.InTheWay, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.InTheWay, Send(host, StarMapMessage.Opened));
        Assert.Contains($"guest's star map refused (InTheWay): the autopilot set to {ToX}:{ToY}", log);
        for (int i = 0; i < 100 && ship.AppearFrames > 0; ++i)
            host.Step(ShipInput.None);
        // The host's own pause: held (reading (hz)), taken once it lifts.
        Assert.True(world.SetHostPause(true));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Contains($"guest's star map held for the pause: the autopilot set to {ToX}:{ToY}", log);
        host.Step(ShipInput.None);
        Assert.Null(ship.Flight.Autopilot);
        world.SetHostPause(false);
        host.Step(ShipInput.None);
        Assert.Equal((ToX, ToY), ship.Flight.Autopilot);
        Assert.Contains($"guest's star map, held through the pause, taken: the autopilot set to {ToX}:{ToY}", log);
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Clear));
        // A wreck: neither set nor cleared (reading (fu)).
        ship.Destroyed = true;
        Assert.Equal(StarMapRefusal.Wreck, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.Wreck, Send(host, StarMapMessage.Clear));
        Assert.Null(ship.Flight.Autopilot);
        ship.Destroyed = false;
        // A story pause holds everyone's messages too.
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's skip", 1));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Null(ship.Flight.Autopilot);
        Assert.Single(world.HeldStarMap);
    }

    [ContentFact]
    public void HeldUnderThePausesInOrderAClosingFromOrbitLeavingItAsTheyLiftAndALeaversDropped()
    {
        // Reading (hz): the map's messages under a pause are held and taken in order as it lifts, so the closing a
        // guest sent from orbit as the host paused leaves orbit on the autopilot set before it, as in UQM.
        var log = new List<string>();
        var host = WithGuestInHyperspace(log);
        var world = host.World;
        var ship = world.Find("guest")!.Ship;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Opened));
        Assert.True(world.SetHostPause(true));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Closed));
        for (int i = 0; i < 5; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(Activity.Orbit, ship.Activity);
        Assert.Null(ship.Flight.Autopilot);
        world.SetHostPause(false);
        host.Step(ShipInput.None);
        Assert.Equal((ToX, ToY), ship.Flight.Autopilot);
        Assert.Equal(Activity.InnerSystem, ship.Activity);
        Assert.Empty(world.HeldStarMap);
        Assert.Contains("guest's star map, held through the pause, taken: the star map closed", log);

        // Under a story pause the same, taken as it ends (review round 1).
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Clear));
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Opened));
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's skip", 1));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Closed));
        Assert.Equal(2, world.HeldStarMap.Count);
        host.Step(ShipInput.None);
        Assert.Equal(Activity.Orbit, ship.Activity);
        Assert.Null(ship.Flight.Autopilot);
        for (int i = 0; i < TimeSkip.FadeFrames + 50 && world.Pause is not null; ++i)
            host.Step(ShipInput.None);
        Assert.Null(world.Pause);
        host.Step(ShipInput.None);
        Assert.Empty(world.HeldStarMap);
        Assert.Equal((ToX, ToY), ship.Flight.Autopilot);
        Assert.Equal(Activity.InnerSystem, ship.Activity);

        // One that comes as the pause has lifted but before the held ones are taken waits its turn behind them.
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Clear));
        Assert.True(world.SetHostPause(true));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Opened));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Set(ToX, ToY)));
        world.SetHostPause(false);
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Closed));
        Assert.Equal(Activity.Orbit, ship.Activity);
        host.Step(ShipInput.None);
        Assert.Empty(world.HeldStarMap);
        Assert.Equal(Activity.InnerSystem, ship.Activity);

        // A player who leaves: theirs dropped, never taken.
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.True(world.SetHostPause(true));
        Assert.Equal(StarMapRefusal.Held, Send(host, StarMapMessage.Opened));
        Assert.Single(world.HeldStarMap);
        world.Leave("guest");
        Assert.Empty(world.HeldStarMap);
    }

    [ContentFact]
    public void RefusedInABattle()
    {
        var log = new List<string>();
        var host = NewHost(log);
        host.World.BattleKit = WorldBattleTests.Kit();
        host.StartBattle(WorldBattleTests.Ilwrath);
        Assert.Equal(Activity.Battle, host.World.Host.Ship.Activity);
        Assert.Equal(StarMapRefusal.NotInFlight, host.OnStarMap("host", StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.NotInFlight, host.OnStarMap("host", StarMapMessage.Opened));
        Assert.Null(host.World.Host.Ship.Flight.Autopilot);
    }

    [ContentFact]
    public void RefusedOnceTheGameIsOver()
    {
        var log = new List<string>();
        var host = WithGuestInHyperspace(log);
        var world = host.World;
        world.SetDevice("host", "UTWIG_BOMB_ON_SHIP");
        world.Story!.Set("UTWIG_BOMB", 1);
        int bomb = world.Story.Rules.Devices.All.Single(d => d.Name == "UTWIG_BOMB_DEVICE").Id;
        Assert.Equal(DeviceOutcome.Used, host.UseDevice("host", bomb));
        Assert.True(world.GameOver);
        Assert.Equal(StarMapRefusal.GameOver, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Null(world.Find("guest")!.Ship.Flight.Autopilot);
    }

    [ContentFact]
    public void FromOrbitTheAutopilotLeavesOrbitAsTheMapClosesNotWithTheLanderDown()
    {
        var log = new List<string>();
        var host = WithGuestInHyperspace(log);
        var world = host.World;
        var ship = world.Find("guest")!.Ship;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(Activity.Orbit, ship.Activity);
        // Set with the map open: still in orbit (the ship doesn't fly from orbit) until the map closes.
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Opened));
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Set(ToX, ToY)));
        host.Step(ShipInput.None);
        Assert.Equal(Activity.Orbit, ship.Activity);
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Closed));
        Assert.Equal(Activity.InnerSystem, ship.Activity);
        Assert.Equal((ToX, ToY), ship.Flight.Autopilot);
        Assert.Contains("guest closed the star map, leaving orbit on the autopilot", log);
        // And flies on the autopilot, straight ahead through the system (stage 6b item 1).
        var at = ship.Ip!.Location;
        for (int i = 0; i < 24; ++i)
            host.Step(ShipInput.None);
        Assert.NotEqual(at, ship.Ip!.Location);
        Assert.Equal((ToX, ToY), ship.Flight.Autopilot);

        // The map closed in orbit with none set: still in orbit (UQM redraws the orbit).
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Clear));
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Opened));
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Closed));
        Assert.Equal(Activity.Orbit, ship.Activity);
        // Reading (fx): one set at an earlier opening leaves at this closing too (StarMap returns whether one is set).
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Opened));
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Closed));
        Assert.Equal(Activity.InnerSystem, ship.Activity);

        // With the lander down: nothing set or cleared, and orbit not left.
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(Activity.Orbit, ship.Activity);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("guest", 500, 150));
        Assert.Equal(Activity.Planetside, ship.Activity);
        Assert.Equal(StarMapRefusal.LanderDown, Send(host, StarMapMessage.Closed));
        Assert.Equal(StarMapRefusal.LanderDown, Send(host, StarMapMessage.Clear));
        Assert.Equal(StarMapRefusal.LanderDown, Send(host, StarMapMessage.Set(100, 100)));
        Assert.Equal(StarMapRefusal.LanderDown, Send(host, StarMapMessage.Opened));
        Assert.Equal(Activity.Planetside, ship.Activity);
        Assert.Equal((ToX, ToY), ship.Flight.Autopilot);
        Assert.Contains("guest's star map refused (LanderDown): the star map closed", log);
    }
    // ------------------------------------------------------------ review round 1: each check on its own

    [ContentFact]
    public void RefusedDockedAtTheStarbase()
    {
        var log = new List<string>();
        var host = NewHost(log);
        host.World.TalkLibrary = Library.Value;
        host.World.DialogueLocks = DialogueLocks.Load(DataDir);
        Assert.Contains("docked", host.StartDocked());
        Assert.Equal(Activity.Starbase, host.World.Host.Ship.Activity);
        Assert.Equal(StarMapRefusal.NotInFlight, host.OnStarMap("host", StarMapMessage.Set(ToX, ToY)));
        Assert.Equal(StarMapRefusal.NotInFlight, host.OnStarMap("host", StarMapMessage.Opened));
        Assert.Null(host.World.Host.Ship.Flight.Autopilot);
    }

    [ContentFact]
    public void RefusedInAMeetingsSpinInAndAtItsEncounterScreen()
    {
        // --start-at and --start-encounter's way: a group flying at the host in hyperspace, touched.
        var log = new List<string>();
        var host = NewHost(log);
        var world = host.World;
        world.BattleKit = WorldBattleTests.Kit();
        world.DialogueLocks = DialogueLocks.Load(DataDir);
        world.TalkLibrary = Library.Value;
        host.StartAt(5800, 6100);
        host.StartEncounter("spathi:3");
        var ship = world.Host.Ship;
        for (int i = 0; i < 600 && world.MeetingOf("host") is null; ++i)
            host.Step(ShipInput.None);
        // Spinning into the group: still in hyperspace, the meeting in the way.
        Assert.Equal((MeetingStep.Spin, Activity.Hyperspace), (world.MeetingOf("host")!.Step, ship.Activity));
        Assert.Equal(StarMapRefusal.InTheWay, host.OnStarMap("host", StarMapMessage.Set(ToX, ToY)));
        // At the encounter screen: a talk's activity, not flight.
        for (int i = 0; i < 200 && world.MeetingOf("host") is { Step: MeetingStep.Spin }; ++i)
            host.Step(ShipInput.None);
        Assert.Equal((MeetingStep.Encounter, Activity.Talk), (world.MeetingOf("host")!.Step, ship.Activity));
        Assert.Equal(StarMapRefusal.NotInFlight, host.OnStarMap("host", StarMapMessage.Set(ToX, ToY)));
        Assert.Null(ship.Flight.Autopilot);
    }

    [ContentFact]
    public void RefusedWhileAStarEntryPlays()
    {
        var log = new List<string>();
        var host = WithGuestInHyperspace(log);
        var world = host.World;
        var ship = world.Find("guest")!.Ship;
        var star = world.Systems!.Map.Stars[40];
        // Flown into it on the autopilot from nearby.
        ship.Flight.PlaceAtUniverse((short)(star.X - 30), star.Y);
        Assert.Equal(StarMapRefusal.None, Send(host, StarMapMessage.Set(star.X, star.Y)));
        for (int i = 0; i < 400 && ship.Entry is null; ++i)
            host.Step(ShipInput.None);
        Assert.NotNull(ship.Entry);
        Assert.Null(ship.Meeting);
        Assert.Equal(0, ship.AppearFrames);
        Assert.Equal(StarMapRefusal.InTheWay, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Null(ship.Flight.Autopilot);
    }

    [ContentFact]
    public void RefusedForTheBombShipHeldByTheChmmr()
    {
        var log = new List<string>();
        var host = NewHost(log);
        var world = host.World;
        // CHMMR_BOMB_STATE 2 with the starbase there and no talks loaded: the ship moved and held until its visit can begin.
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.Story.Set("CHMMR_BOMB_STATE", 2);
        host.Step(ShipInput.None);
        Assert.True(world.BombShipHeld(world.Host));
        Assert.True(world.Host.Ship.Activity is Activity.OuterSystem or Activity.InnerSystem);
        Assert.Equal(StarMapRefusal.InTheWay, host.OnStarMap("host", StarMapMessage.Set(ToX, ToY)));
        Assert.Null(world.Host.Ship.Flight.Autopilot);
    }

    [ContentFact]
    public void RefusedWithTheLanderOutThoughNotOnTheSurface()
    {
        // The lander out (on its way down or up: the hold's LanderOut) with no lander on a surface.
        var log = new List<string>();
        var host = WithGuestInHyperspace(log);
        var world = host.World;
        var ship = world.Find("guest")!.Ship;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        ship.Hold.LanderLeaves();
        Assert.Null(ship.Lander);
        Assert.Equal(Activity.Orbit, ship.Activity);
        Assert.Equal(StarMapRefusal.LanderDown, Send(host, StarMapMessage.Set(ToX, ToY)));
        Assert.Null(ship.Flight.Autopilot);
    }
}
