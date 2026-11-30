// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// Leaving a system (the owner's decision of 2026-11-30, "match UQM"): the
/// ship comes into hyperspace on the star as UQM's flagship is spawned there
/// after ExploreSolarSys, not as a loaded game's: it spins in over
/// hyper_transition's frames for its facing, still, untouchable and taking
/// no keys, the star left forgotten from the spin's second frame
/// (hyper_death), and turns solid at rest on its last, on the star again
/// (hyper_collision), so it flies off without falling back in. UQM's own
/// frames for one ship are QuasiSpaceTests' recording (its "leaving a
/// system" scenarios); here, the whole flight out of a system, and co-op:
/// nobody else is touched, and a ship that leaves the game, is saved, or
/// joins at the star mid-spin doesn't fall into it.
/// </summary>
[Trait("Topic", "hyperspace")]
public class LeavingASystemTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly Lazy<SystemCatalog> Systems = new(() => SystemCatalog.Load(DataDir));

    // star_array's 14 (9708 : 250), in no race's sphere at the start: no group meets the ship there.
    private const int Star = 14;

    // A game of the host and guests, the guests in hyperspace far from the star, no day nor roll meanwhile.
    private static GameWorld NewGame(params string[] guests)
    {
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir, Systems.Value.Map), "h", "Host",
            Systems.Value, TestContent.Shapes);
        world.MeetingTalks = MeetingTests.SilentTalks(world);
        foreach (var g in guests)
        {
            Assert.Equal(JoinResult.Joined, world.Join(g, g));
            world.UndockShown(g);
            var f = world.Find(g)!.Ship.Flight;
            f.PlaceAtUniverse(3000, 3000);
            f.Stop();
            f.StarJustLeft = null;
        }
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.Story.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Clock.FramesIntoDay = -100000;
        world.Clock.FramesIntoRoll = -100000;
        return world;
    }

    private static void Frames(GameWorld world, int frames = 1, Func<string, ShipInput>? input = null)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, input?.Invoke(p.Id) ?? ShipInput.None);
            world.Step();
        }
    }

    private static PlayerShip Ship(GameWorld world, string id) => world.Find(id)!.Ship;

    private static int Spin(int facing) => GameWorld.AppearingFrames(facing, TestContent.Shapes!.HyperFlagship.Count) - 1;

    // The host flown out of the star's system by its keys: turned round from its arrival (bottom middle, facing
    // up), then thrusting off the bottom of the outer view (CheckShipLocation's END_INTERPLANETARY). Returns the
    // facing it left with.
    private static int FlyOut(GameWorld world, Func<string, ShipInput>? others = null)
    {
        world.PutInSystem("h", Star);
        var ship = Ship(world, "h");
        ShipInput Keys(string id, ShipInput mine) => id == "h" ? mine : others?.Invoke(id) ?? ShipInput.None;
        for (int i = 0; i < 300 && ship.Ip!.Facing != 8; ++i)
            Frames(world, 1, id => Keys(id, ShipInput.Right));
        int facing = ship.Ip!.Facing;
        for (int i = 0; i < 300 && ship.Ip is not null; ++i)
            Frames(world, 1, id => Keys(id, ShipInput.Thrust));
        Assert.Null(ship.Ip);
        return facing;
    }

    [ContentFact]
    public void AShipFlyingOutOfItsSystemSpinsInOnTheStarTakingNoKeysThenFliesOffWithoutFallingBackIn()
    {
        var world = NewGame("g");
        var guest = Ship(world, "g");
        int facing = FlyOut(world);
        var ship = Ship(world, "h");
        var f = ship.Flight;
        var star = Systems.Value.Map.Stars[Star];
        // Out on the star, facing as it was in the system, at rest, the star the one just left, spinning in from
        // the next frame over hyper_transition's frames for that facing (no DEFY_PHYSICS until its last).
        Assert.Equal((Activity.Hyperspace, star.X, star.Y, facing), (ship.Activity, f.UniverseX, f.UniverseY, (int)f.Facing));
        Assert.Equal((0, 0), ((int)f.Velocity.Current().Item1, (int)f.Velocity.Current().Item2));
        Assert.Equal(Star, f.StarJustLeft);
        Assert.Equal(Spin(facing), ship.AppearFrames);
        Assert.False(ship.DefyPhysics);
        uint fuel = f.Fuel;
        var at = (f.LogX, f.LogY);
        // Keys held through the spin: none taken. The guest flies on meanwhile, its keys taken.
        var guestAt = (guest.Flight.LogX, guest.Flight.LogY);
        int frames = 0;
        var left = new List<int?>();
        while (ship.AppearFrames > 0)
        {
            Frames(world, 1, id => id == "h" ? ShipInput.Thrust | ShipInput.Left : ShipInput.Thrust);
            ++frames;
            left.Add(f.StarJustLeft);
            Assert.Equal((at, facing, fuel, 0, 0), ((f.LogX, f.LogY), (int)f.Facing, f.Fuel,
                (int)f.Velocity.Current().Item1, (int)f.Velocity.Current().Item2));
            Assert.True(ship.SystemStar is null && ship.Entry is null && ship.Meeting is null, $"spin frame {frames}");
        }
        Assert.Equal(Spin(facing), frames);
        Assert.NotEqual(guestAt, (guest.Flight.LogX, guest.Flight.LogY));
        // The star just left: kept on the spin's first frame, forgotten from its second (hyper_death), the star
        // it's on again on its last (hyper_collision, at rest), as the recording has it.
        Assert.Equal(new int?[] { Star }.Concat(Enumerable.Repeat<int?>(null, frames - 2)).Append(Star), left);
        // Then it takes the keys and flies off the star without falling back in.
        Frames(world, 1, id => id == "h" ? ShipInput.Thrust | ShipInput.Left : ShipInput.None);
        Assert.NotEqual(facing, (int)f.Facing);
        for (int i = 0; i < 120 && f.StarJustLeft is not null; ++i)
        {
            Frames(world, 1, id => id == "h" ? ShipInput.Thrust : ShipInput.None);
            Assert.True(ship.Activity == Activity.Hyperspace && ship.Entry is null, $"into the star at frame {i}");
        }
        Assert.Null(f.StarJustLeft);
        Assert.NotEqual(at, (f.LogX, f.LogY));
    }

    [ContentFact]
    public void NobodyElseIsTouchedByAShipLeavingItsSystem()
    {
        // A guest in the same system stays in it, flying; one in hyperspace flies on, neither spinning.
        var world = NewGame("g", "g2");
        world.PutInSystem("g2", Star);
        Frames(world, 1);
        FlyOut(world, id => id == "g" ? ShipInput.Thrust : ShipInput.Right);
        var g = Ship(world, "g");
        var g2 = Ship(world, "g2");
        Assert.Equal((Activity.Hyperspace, 0), (g.Activity, g.AppearFrames));
        Assert.Equal(Star, g2.SystemStar);
        Assert.NotNull(g2.Ip);
        Assert.Equal(0, g2.AppearFrames);
        ushort g2Facing = g2.Ip!.Facing;
        var gAt = (g.Flight.LogX, g.Flight.LogY);
        Frames(world, 3, id => id == "g" ? ShipInput.Thrust : id == "g2" ? ShipInput.Right : ShipInput.None);
        Assert.True(Ship(world, "h").AppearFrames > 0);
        Assert.NotEqual(gAt, (g.Flight.LogX, g.Flight.LogY));
        Assert.NotEqual(g2Facing, g2.Ip!.Facing);
    }

    [ContentFact]
    public void NoDeviceIsUsedWhileTheShipSpinsIn()
    {
        // UQM's spinning ship has no postprocess, so no menu (sis_hyper_postprocess): no device either.
        var world = NewGame();
        world.Story!.Set("PORTAL_SPAWNER_ON_SHIP", 1);
        int spawner = world.Story.Rules.Devices.All.Single(d => d.Name == "PORTAL_SPAWNER_DEVICE").Id;
        FlyOut(world);
        var ship = Ship(world, "h");
        Assert.Equal(DeviceOutcome.NotNow, world.UseDevice("h", spawner));
        Frames(world, ship.AppearFrames);
        Assert.Equal(DeviceOutcome.Portal, world.UseDevice("h", spawner));
    }

    [ContentFact]
    public void AShipPutInASystemMidSpinIsNoLongerSpinning()
    {
        // (A start option, the Chmmr's move): the spin over, so its devices are taken for use there (the spawner
        // failing in a system, as UQM's).
        var world = NewGame();
        world.Story!.Set("PORTAL_SPAWNER_ON_SHIP", 1);
        int spawner = world.Story.Rules.Devices.All.Single(d => d.Name == "PORTAL_SPAWNER_DEVICE").Id;
        FlyOut(world);
        Frames(world, 3);
        Assert.Equal(DeviceOutcome.NotNow, world.UseDevice("h", spawner));
        world.PutInSystem("h", Star);
        Assert.Equal(0, Ship(world, "h").AppearFrames);
        Assert.NotNull(Ship(world, "h").Ip);
        Assert.Equal(DeviceOutcome.Failed, world.UseDevice("h", spawner));
    }

    [ContentFact]
    public void APlayerLeavingMidSpinSpinsOnAsTheyComeBack()
    {
        // As after a meeting or a crossing: the spin isn't saved but waits with the ship while its player is away.
        var world = NewGame("g");
        FlyOut(world);
        Frames(world, 3);
        var ship = Ship(world, "h");
        int left = ship.AppearFrames;
        Assert.True(left > 1);
        world.Leave("h");
        Frames(world, 5);
        Assert.Equal(left, ship.AppearFrames);
        Assert.Equal(JoinResult.Rejoined, world.Join("h", "Host"));
        var at = (ship.Flight.LogX, ship.Flight.LogY, ship.Flight.Facing);
        int frames = 0;
        while (ship.AppearFrames > 0)
        {
            Frames(world, 1, _ => ShipInput.Thrust | ShipInput.Right);
            ++frames;
            Assert.Equal(at, (ship.Flight.LogX, ship.Flight.LogY, ship.Flight.Facing));
        }
        Assert.Equal(left, frames);
        Assert.Equal(Star, ship.Flight.StarJustLeft);
        Frames(world, 30, _ => ShipInput.Thrust);
        Assert.True(ship.Activity == Activity.Hyperspace && ship.Entry is null);
    }

    [ContentFact]
    public void AShipSavedMidSpinComesBackOnTheStarNotIntoIt()
    {
        // A save made mid-spin has the ship at rest on the star, the star forgotten (hyper_death); loaded, it
        // comes back as a loaded game's, APPEARING, and hyper_collision puts it on the star whatever it does,
        // keys held on its first frame included, so it flies off without going in.
        var world = NewGame();
        FlyOut(world);
        Frames(world, 3);
        Assert.Null(Ship(world, "h").Flight.StarJustLeft);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), Systems.Value, TestContent.Shapes);
        loaded.MeetingTalks = MeetingTests.SilentTalks(loaded);
        loaded.Clock.FramesIntoDay = -100000;
        loaded.Clock.FramesIntoRoll = -100000;
        Assert.Equal(JoinResult.Rejoined, loaded.Join("h", "Host"));
        var ship = loaded.Host.Ship;
        Assert.Equal(0, ship.AppearFrames);
        Frames(loaded, 1, _ => ShipInput.Thrust | ShipInput.Right);
        Assert.True(ship.Activity == Activity.Hyperspace && ship.Entry is null, "into the star on its first frame");
        Assert.Equal(Star, ship.Flight.StarJustLeft);
        for (int i = 0; i < 120 && ship.Flight.StarJustLeft is not null; ++i)
        {
            Frames(loaded, 1, _ => ShipInput.Thrust);
            Assert.True(ship.Activity == Activity.Hyperspace && ship.Entry is null, $"into the star at frame {i}");
        }
        Assert.Null(ship.Flight.StarJustLeft);
    }

    [ContentFact]
    public void AnEscortJoiningAtTheHostMidSpinUndocksOnTheStarNotIntoIt()
    {
        // The new escort undocks where the host is (on the star, its star just left forgotten in the spin) as a
        // loaded game's ship: on the star whatever it does on its first frame.
        var world = NewGame();
        FlyOut(world);
        Frames(world, 3);
        Assert.Equal(JoinResult.Joined, world.Join("g", "g"));
        world.UndockShown("g");
        var escort = Ship(world, "g");
        Assert.Null(escort.Flight.StarJustLeft);
        Frames(world, 1, id => id == "g" ? ShipInput.Thrust | ShipInput.Right : ShipInput.None);
        Assert.True(escort.Activity == Activity.Hyperspace && escort.Entry is null, "into the star on its first frame");
        Assert.Equal(Star, escort.Flight.StarJustLeft);
    }
}
