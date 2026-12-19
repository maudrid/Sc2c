// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json.Nodes;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The autopilot on the host (stage 6b item 1): set and cleared as the
/// star map does, kept where UQM keeps it (in a system, out of an orbit in
/// it) and cleared where it clears it (the keys, a fresh entry into a
/// system, a QuasiSpace crossing), flying the ship straight through a system's
/// worlds and out, then on in hyperspace past a star into the one it's set
/// to; saved. UQM's own flights are the replays' (HyperFlightTests,
/// HyperEncounterTests, QuasiSpaceTests, IpFlightTests).
/// </summary>
[Trait("Topic", "world")]
public class AutopilotTests
{
    private const int Sol = 82, Earth = 2, Mars = 3;

    private static GameWorld NewWorld() => SystemGroupTests.NewWorld();

    private static void Frames(GameWorld world, int frames, ShipInput input = ShipInput.None)
    {
        for (int i = 0; i < frames; ++i)
        {
            world.SubmitInput("h", world.Frame + 1, input);
            world.Step();
        }
    }

    private static (short X, short Y) StarAt(GameWorld world, int star) =>
        (world.Systems!.Map.Stars[star].X, world.Systems.Map.Stars[star].Y);

    // Sol's flight out to star 40 passes over star 69 (a search of the stars' flights from Sol: the autopilot's
    // course bends, so no star lies on the line).
    private const int Destination = 40, PassedOver = 69;

    // Into hyperspace at Sol (as flying out of it), its spin played, no day or encounter roll meanwhile.
    private static GameWorld InHyperspace()
    {
        var world = NewWorld();
        world.PutInSystem("h", Sol);
        world.PutInHyperspace("h");
        world.Clock.FramesIntoDay = -1000000;
        world.Clock.FramesIntoRoll = -1000000;
        Frames(world, 40);
        Assert.Equal(Activity.Hyperspace, world.Host.Ship.Activity);
        return world;
    }

    [ContentFact]
    public void TheMapsPointIsSetOrAtTheShipsOwnPlaceCleared()
    {
        var world = InHyperspace();
        var flight = world.Host.Ship.Flight;
        var to = StarAt(world, Destination);
        // Set: the heading unlocked as the map closes.
        flight.Status |= HyperFlight.StatusAtMaxSpeed;
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        Assert.Equal(to, flight.Autopilot);
        Assert.Equal(0, flight.Status & HyperFlight.StatusAtMaxSpeed);
        // The ship's own place clears it.
        Assert.False(world.SetAutopilot("h", flight.UniverseX, flight.UniverseY));
        Assert.Null(flight.Autopilot);
        // In a system its own place is its star's.
        world.PutInSystem("h", Sol);
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        var sol = StarAt(world, Sol);
        Assert.False(world.SetAutopilot("h", sol.X, sol.Y));
        Assert.Null(flight.Autopilot);
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        world.ClearAutopilot("h");
        Assert.Null(flight.Autopilot);
        // The universe's range and the player.
        Assert.True(world.SetAutopilot("h", Units.MaxXUniverse, Units.MaxYUniverse));
        Assert.True(world.SetAutopilot("h", 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetAutopilot("h", -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetAutopilot("h", 0, Units.MaxYUniverse + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetAutopilot("h", Units.MaxXUniverse + 1, 0));
        Assert.Equal(((short)0, (short)0), flight.Autopilot);
        Assert.Throws<ArgumentException>(() => world.SetAutopilot("nobody", 0, 0));
        Assert.Throws<ArgumentException>(() => world.ClearAutopilot("nobody"));
    }

    [ContentFact]
    public void AFreshEntryIntoASystemClearsItAndComingBackFromAnOrbitKeepsIt()
    {
        var world = NewWorld();
        world.Clock.FramesIntoDay = -1000000;
        world.Clock.FramesIntoRoll = -1000000;
        var ship = world.Host.Ship;
        var to = StarAt(world, Destination);
        world.PutInSystem("h", Sol);
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        // Into orbit in the same system and back out of it (the system's
        // reentry, UQM's InitSolarSys with Reentry): kept, and flying on.
        world.PutInOrbit("h", Sol, Mars);
        Assert.Equal(Activity.Orbit, ship.Activity);
        Assert.Equal(to, ship.Flight.Autopilot);
        Frames(world, 1, ShipInput.Action);
        Assert.Equal(Activity.InnerSystem, ship.Activity);
        Assert.Equal(to, ship.Flight.Autopilot);
        var at = ship.Ip!.Screen;
        Frames(world, 20);
        Assert.Equal(to, ship.Flight.Autopilot);
        Assert.NotEqual(at, ship.Ip!.Screen);
        Assert.Equal(Activity.InnerSystem, ship.Activity);
        // A key leaves it (ProcessShipControls).
        Frames(world, 1, ShipInput.Left);
        Assert.Null(ship.Flight.Autopilot);
        // A fresh entry, from another system or hyperspace, clears it (InitSolarSys, not Reentry).
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        world.PutInSystem("h", Destination);
        Assert.Null(ship.Flight.Autopilot);
        Assert.True(world.SetAutopilot("h", StarAt(world, Sol).X, StarAt(world, Sol).Y));
        world.PutInOrbit("h", Sol, Mars);   // straight into another system's orbit: entered afresh
        Assert.Null(ship.Flight.Autopilot);
    }

    [ContentFact]
    public void AQuasiSpaceCrossingClearsIt()
    {
        // QuasiSpace's seventh star, a vortex, from just short of it: the crossing (UQM's InterplanetaryTransition)
        // clears the autopilot as it ends, the ship out at the vortex's exit.
        var world = InHyperspace();
        var ship = world.Host.Ship;
        var vortex = world.Systems!.Map.QuasiSpace.Stars[6];
        var exit = world.Systems.Map.QuasiExits[6];
        Assert.True(world.SetAutopilot("h", 100, 100));
        world.PutInQuasiSpace("h", (short)(vortex.X - 20), vortex.Y);
        Assert.Null(ship.Flight.Autopilot);   // put there: a crossing's end
        Assert.True(world.SetAutopilot("h", vortex.X, vortex.Y));
        Assert.True(ship.InQuasiSpace);
        for (int i = 0; i < 1000 && (ship.InQuasiSpace || ship.Entry is not null); ++i)
        {
            Frames(world, 1);
            if (ship.InQuasiSpace && ship.Entry is null)
                Assert.Equal((vortex.X, vortex.Y), ship.Flight.Autopilot);
        }
        Assert.False(ship.InQuasiSpace);
        Assert.Null(ship.Entry);
        Assert.Equal((exit.X, exit.Y), (ship.Flight.UniverseX, ship.Flight.UniverseY));
        Assert.Null(ship.Flight.Autopilot);
    }

    [ContentFact]
    public void ItFliesThroughAWorldOutOfSolAndPastAStarIntoItsOwn()
    {
        // co-op rule 10 and UQM's: in a system the autopilot thrusts straight ahead through the worlds, touching none
        // (CheckIntersect not run), out of the system; then in hyperspace it turns to its point and flies there,
        // entering only the star at its point.
        static GameWorld InSol()
        {
            var world = NewWorld();
            world.Clock.FramesIntoDay = -1000000;
            world.Clock.FramesIntoRoll = -1000000;
            world.PutInSystem("h", Sol);
            return world;
        }
        // Flown at Earth (turned to it, thrusting once facing it or nearly) until it goes into a world's inner
        // system: the control, without the autopilot.
        static ShipInput AtEarth(IpFlight ip)
        {
            var earth = ip.PlanetScreen[Earth];
            int want = UqmMath.AngleToFacing(UqmMath.ArcTan((short)(earth.X - ip.Screen.X), (short)(earth.Y - ip.Screen.Y)));
            int turn = (want - ip.Facing) & (UqmMath.Facings - 1);
            return turn is 0 or 1 or UqmMath.Facings - 1 ? ShipInput.Thrust   // near enough: no weaving at the end
                : turn > UqmMath.Facings / 2 ? ShipInput.Left : ShipInput.Right;
        }
        var control = InSol();
        var keys = new List<ShipInput>();
        var screens = new List<IpPoint>();
        for (int i = 0; i < 3000 && control.Host.Ship.Activity == Activity.OuterSystem; ++i)
        {
            keys.Add(AtEarth(control.Host.Ship.Ip!));
            Frames(control, 1, keys[^1]);
            screens.Add(control.Host.Ship.Ip!.Screen);
        }
        Assert.Equal(Activity.InnerSystem, control.Host.Ship.Activity);   // Venus's, on the way
        Assert.NotNull(control.Host.Ship.Ip!.InnerPlanet);
        int straight = keys.FindLastIndex(k => k != ShipInput.Thrust) + 1;   // thrusting straight ahead from there
        Assert.True(keys.Count - straight > 5, $"{keys.Count} {straight} {string.Join(",", keys.TakeLast(30).Select(k => (int)k))}");

        // The same flight with the autopilot set where the control's went straight ahead: the autopilot thrusts
        // there (ProcessShipControls), over the world into nothing, and on out of Sol.
        var world = InSol();
        var ship = world.Host.Ship;
        foreach (var k in keys.Take(straight))
            Frames(world, 1, k);
        var to = StarAt(world, Destination);
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        int frames = straight;
        for (; frames < keys.Count; ++frames)
        {
            Frames(world, 1);
            if (frames < keys.Count - 1)
                Assert.Equal(screens[frames], ship.Ip!.Screen);   // the control's course, to where it went in
        }
        Assert.Equal((Activity.OuterSystem, (int?)null), (ship.Activity, ship.Ip!.InnerPlanet));
        for (; frames < 5000 && ship.Activity == Activity.OuterSystem; ++frames)
        {
            Frames(world, 1);
            Assert.Equal(to, ship.Flight.Autopilot);
        }
        Assert.Equal(Activity.Hyperspace, ship.Activity);
        Assert.Equal(Sol, ship.Flight.StarJustLeft);
        Assert.Equal(to, ship.Flight.Autopilot);

        // On in hyperspace, over the star on the way, into its own.
        ship.Flight.Fuel = 100000;   // the new game's runs out short of it
        var passed = StarAt(world, PassedOver);
        bool over = false;
        for (frames = 0; frames < 5000 && ship.Activity == Activity.Hyperspace; ++frames)
        {
            Frames(world, 1);
            over |= Math.Max(Math.Abs(ship.Flight.UniverseX - passed.X), Math.Abs(ship.Flight.UniverseY - passed.Y)) <= 1;
        }
        Assert.True(over, "the flight never passed over the star on the way");
        Assert.Equal(Activity.OuterSystem, ship.Activity);
        Assert.Equal(Destination, ship.SystemStar);
        Assert.Null(ship.Flight.Autopilot);   // entered afresh
    }

    [ContentFact]
    public void TheSaveKeepsIt()
    {
        var world = InHyperspace();
        var systems = SystemGroupTests.Systems.Value;
        var to = StarAt(world, Destination);
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        string json = HostSave.ToJson(world);
        Assert.Equal(to, HostSave.FromJson(json, systems, TestContent.Shapes).Host.Ship.Flight.Autopilot);
        // None saved as none.
        world.ClearAutopilot("h");
        Assert.Null(HostSave.FromJson(HostSave.ToJson(world), systems, TestContent.Shapes).Host.Ship.Flight.Autopilot);
        // A bad one isn't loaded.
        static string With(string json, JsonNode autopilot)
        {
            var save = JsonNode.Parse(json)!;
            save["players"]![0]!["flight"]!["autopilot"] = autopilot;
            return save.ToJsonString();
        }
        Assert.Equal(to, HostSave.FromJson(With(json, new JsonArray(to.X, to.Y)), systems, TestContent.Shapes)
            .Host.Ship.Flight.Autopilot);
        foreach (var bad in new[] { new JsonArray(to.X), new JsonArray(to.X, to.Y, 0), new JsonArray(-1, to.Y),
                     new JsonArray(to.X, Units.MaxYUniverse + 1) })
            Assert.Throws<InvalidDataException>(() => HostSave.FromJson(With(json, bad), systems, TestContent.Shapes));
    }

    [ContentFact]
    public void TheirOwnClearUnlocksTheHeadingAsANewPointDoes()
    {
        var world = InHyperspace();
        var flight = world.Host.Ship.Flight;
        var to = StarAt(world, Destination);
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        flight.Status |= HyperFlight.StatusAtMaxSpeed;
        world.ClearAutopilot("h");
        Assert.Null(flight.Autopilot);
        Assert.Equal(0, flight.Status & HyperFlight.StatusAtMaxSpeed);
    }

    [ContentFact]
    public void APlayerLeavingAndRejoiningKeepsItAndFliesOn()
    {
        // UQM's save keeps GLOBAL (autopilot), and a rejoin is a loaded game's ship (reading (fn)).
        var world = InHyperspace();
        world.Join("g", "Guest");
        world.PutInSystem("g", Sol);
        world.PutInHyperspace("g");
        Frames(world, 40);
        var ship = world.Find("g")!.Ship;
        Assert.Equal(Activity.Hyperspace, ship.Activity);
        var to = StarAt(world, Destination);
        Assert.True(world.SetAutopilot("g", to.X, to.Y));
        world.Leave("g");
        Assert.Equal(to, ship.Flight.Autopilot);
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "Guest"));
        Assert.Equal(to, ship.Flight.Autopilot);
        var at = (ship.Flight.LogX, ship.Flight.LogY, ship.Flight.Facing);
        Frames(world, 60);
        Assert.Equal(to, ship.Flight.Autopilot);
        Assert.NotEqual(at, (ship.Flight.LogX, ship.Flight.LogY, ship.Flight.Facing));
    }

    [ContentFact]
    public void TheChmmrsMoveOfTheBombShipClearsItEvenInSol()
    {
        // Reading (fo): the host flying in Sol's outer system on the autopilot is taken to Earth, its autopilot gone,
        // not flying off from Earth (UQM's move is a reentry, but its ship comes from orbit, where it has none).
        var world = NewWorld();
        world.Clock.FramesIntoDay = -1000000;
        world.Clock.FramesIntoRoll = -1000000;
        var ship = world.Host.Ship;
        world.PutInSystem("h", Sol);
        var to = StarAt(world, Destination);
        Assert.True(world.SetAutopilot("h", to.X, to.Y));
        world.Story!.Set("STARBASE_AVAILABLE", 0);
        world.Story.Set("CHMMR_BOMB_STATE", 2);
        Frames(world, 1);
        Assert.Equal(Sol, ship.SystemStar);
        Assert.Equal(GameWorld.EarthPlanet, ship.Ip!.InnerPlanet);
        Assert.Null(ship.Flight.Autopilot);
    }

    [ContentFact]
    public void ADestroyedShipLosesIt()
    {
        // Reading (fu): a wreck revived waits where it is rather than flying off on its old course.
        var world = InHyperspace();
        world.Join("g", "Guest");
        var ship = world.Find("g")!.Ship;
        var to = StarAt(world, Destination);
        Assert.True(world.SetAutopilot("g", to.X, to.Y));
        ship.Destroyed = true;
        Assert.Null(ship.Flight.Autopilot);
        // Nor does a wreck take a new one (review round 2).
        Assert.False(world.SetAutopilot("g", to.X, to.Y));
        Assert.Null(ship.Flight.Autopilot);
    }

    [ContentFact]
    public void TheStartOptionSetsItInFlightAndFromOrbitLeavesOrbitAsTheMapsClosingDoes()
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(Path.Combine(AppContext.BaseDirectory, "data"), systems.Map),
            "h", "Host", systems, TestContent.Shapes);
        var world = host.World;
        var to = StarAt(world, Destination);
        // From orbit (stage 6b item 2, reading (fy)): set, and out of orbit as the star map's closing takes it.
        world.PutInOrbit("h", Sol, Mars);
        Assert.Equal($"Starting on the autopilot to {to.X}:{to.Y}, leaving orbit", host.StartAutopilot(to.X, to.Y));
        Assert.Equal(to, world.Host.Ship.Flight.Autopilot);
        Assert.Equal(Activity.InnerSystem, world.Host.Ship.Activity);
        world.PutInSystem("h", Sol);
        Assert.Equal($"Starting on the autopilot to {to.X}:{to.Y}", host.StartAutopilot(to.X, to.Y));
        Assert.Equal(to, world.Host.Ship.Flight.Autopilot);
        var sol = StarAt(world, Sol);
        Assert.Equal($"Not starting on the autopilot: {sol.X}:{sol.Y} is where the ship is", host.StartAutopilot(sol.X, sol.Y));
        Assert.Null(world.Host.Ship.Flight.Autopilot);
        Assert.Throws<ArgumentOutOfRangeException>(() => host.StartAutopilot(10000, 5));
        // Refused as the host's checks refuse a star map's: here the lander down.
        world.PutInOrbit("h", Sol, Earth, 1);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("h", 500, 150));
        var e = Assert.Throws<InvalidOperationException>(() => host.StartAutopilot(to.X, to.Y));
        Assert.Equal("the host is in Planetside: the autopilot is refused (LanderDown)", e.Message);
        Assert.Null(world.Host.Ship.Flight.Autopilot);
    }
}
