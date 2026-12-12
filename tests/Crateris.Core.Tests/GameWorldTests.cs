// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

[Trait("Topic", "world")]
public class GameWorldTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private static GameWorld NewWorld(GameSettings? settings = null) =>
        GameWorld.NewGame(settings ?? new GameSettings(), NewGameData.Load(DataDir), "host-id", "Host");

    [Fact]
    public void New_game_uses_uqm_starting_values()
    {
        var data = NewGameData.Load(DataDir);
        Assert.Equal((2155, 2, 17), (data.Year, data.Month, data.Day));
        Assert.Equal(new ShipLoadout(2, 2, 1, 0, 50, 1000, Landers: 1, StorageBays: 1), data.Flagship);

        var world = NewWorld();
        var f = world.Host.Ship.Flight;
        Assert.Equal((1752, 1450), ((int)f.UniverseX, (int)f.UniverseY));
        Assert.Equal(ShipDrive.ForHyperspace(2, 2), f.Drive);
        Assert.Equal(6000u, f.FuelCapacity);
        Assert.True(world.Host.Present);
    }

    [ContentFact]
    public void A_new_game_on_Sol_does_not_fall_into_Sol()
    {
        var map = StarMap.Load(DataDir);
        var world = NewWorld();
        var host = world.Host.Ship.Flight;
        Assert.Equal(map.At(1752, 1450)!.Number, host.StarJustLeft);

        world.Join("guest", "Guest");
        var guest = world.Players.Single(p => !p.IsHost).Ship.Flight;
        Assert.Equal(host.StarJustLeft, guest.StarJustLeft);

        // Thrust away from Sol: neither ship drops into it.
        for (int frame = 0; frame < 60; ++frame)
        {
            host.Step(ShipInput.Thrust);
            guest.Step(ShipInput.Thrust);
            Assert.Null(StarContact.Check(host, map, TestContent.Shapes));
            Assert.Null(StarContact.Check(guest, map, TestContent.Shapes));
        }
    }

    [Fact]
    public void Host_save_keeps_the_star_just_left()
    {
        var world = NewWorld();
        world.Host.Ship.Flight.StarJustLeft = 42;
        var loaded = HostSave.FromJson(HostSave.ToJson(world));
        Assert.Equal(42, loaded.Host.Ship.Flight.StarJustLeft);

        world.Host.Ship.Flight.StarJustLeft = null;
        loaded = HostSave.FromJson(HostSave.ToJson(world));
        Assert.Null(loaded.Host.Ship.Flight.StarJustLeft);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(18)]
    [InlineData(20)]
    public void A_save_of_another_version_is_refused(int version)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(HostSave.ToJson(NewWorld()))!;
        Assert.Equal(HostSave.Version, (int)node["version"]!);
        node["version"] = version;
        var e = Assert.Throws<InvalidDataException>(() => HostSave.FromJson(node.ToJsonString()));
        Assert.Contains($"Save version {version} is not supported", e.Message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(502)]
    [InlineData(9999)]
    public void A_save_with_an_unknown_star_just_left_is_refused(int star)
    {
        var world = NewWorld();
        world.Host.Ship.Flight.StarJustLeft = star;
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(HostSave.ToJson(world)));
    }

    [Fact]
    public void A_start_that_is_not_on_its_star_is_refused()
    {
        string dir = Path.Combine(Path.GetTempPath(), "crateris-newgame-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var f in Directory.GetFiles(DataDir, "*.json"))
                File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            string path = Path.Combine(dir, "new-game.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"start_universe_x\": 1752", "\"start_universe_x\": 1753"));
            Assert.Throws<InvalidDataException>(() => NewGameData.Load(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void First_join_starts_an_escort_at_the_host_with_undocking()
    {
        var world = NewWorld();
        for (int i = 0; i < 100; i++)
        {
            world.SubmitInput("host-id", world.Frame + 1, ShipInput.Thrust);
            world.Step();
        }
        var host = world.Host.Ship.Flight;

        Assert.Equal(JoinResult.Joined, world.Join("guest-1", "Guest"));
        var guest = world.Find("guest-1")!;
        Assert.Equal(ShipKind.Escort, guest.Ship.Kind);
        Assert.Equal((host.LogX, host.LogY, host.Facing), (guest.Ship.Flight.LogX, guest.Ship.Flight.LogY, guest.Ship.Flight.Facing));
        Assert.True(guest.UndockPending);
        Assert.True(guest.Ship.Flight.Velocity.IsZero);

        world.UndockShown("guest-1");
        Assert.False(guest.UndockPending);
    }

    [Fact]
    public void Leaving_keeps_the_ship_and_rejoining_returns_to_it()
    {
        var world = NewWorld();
        world.Join("guest-1", "Guest");
        for (int i = 0; i < 60; i++)
        {
            world.SubmitInput("guest-1", world.Frame + 1, ShipInput.Thrust);
            world.Step();
        }
        var f = world.Find("guest-1")!.Ship.Flight;
        var (x, y, fuel) = (f.LogX, f.LogY, f.Fuel);

        world.Leave("guest-1");
        Assert.DoesNotContain(world.Snapshot().Ships, s => s.Id == "guest-1");
        for (int i = 0; i < 50; i++)
            world.Step();
        Assert.Equal((x, y, fuel), (f.LogX, f.LogY, f.Fuel)); // not simulated while away

        Assert.Equal(JoinResult.Rejoined, world.Join("guest-1", "Guest again"));
        var back = world.Snapshot().Ships.Single(s => s.Id == "guest-1");
        Assert.Equal("Guest again", back.Name);
        Assert.Equal((0, 0, false), (back.VelocityX, back.VelocityY, back.Thrusting)); // waited, stopped
        Assert.True(back.UndockPending); // never shown, so still owed
        Assert.Equal(JoinResult.AlreadyPresent, world.Join("guest-1", "x"));
    }

    [Fact]
    public void At_most_four_players_at_once()
    {
        var world = NewWorld();
        Assert.Equal(JoinResult.Joined, world.Join("a", "A"));
        Assert.Equal(JoinResult.Joined, world.Join("b", "B"));
        Assert.Equal(JoinResult.Joined, world.Join("c", "C"));
        Assert.Equal(JoinResult.Full, world.Join("d", "D"));
        world.Leave("a");
        Assert.Equal(JoinResult.Joined, world.Join("d", "D"));
        Assert.Equal(5, world.Players.Count);
    }

    [Fact]
    public void Players_fly_independently_in_the_same_hyperspace()
    {
        var world = NewWorld();
        world.Join("guest-1", "Guest");
        for (int i = 0; i < 80; i++)
        {
            world.SubmitInput("host-id", world.Frame + 1, ShipInput.Thrust);
            world.SubmitInput("guest-1", world.Frame + 1, i < 8 ? ShipInput.Right : ShipInput.Thrust);
            world.Step();
        }
        var snap = world.Snapshot();
        var host = snap.Ships.Single(s => s.IsHost);
        var guest = snap.Ships.Single(s => !s.IsHost);
        Assert.Equal(0, host.Facing);
        Assert.NotEqual(0, guest.Facing);
        Assert.True(host.LogY < world.Find("guest-1")!.Ship.Flight.LogY + 1);
        Assert.NotEqual((host.LogX, host.LogY), (guest.LogX, guest.LogY));
    }

    [Fact]
    public void Input_is_applied_on_its_frame_and_repeats_until_changed()
    {
        var buffer = new InputBuffer();
        buffer.Submit(5, ShipInput.Thrust);
        buffer.Submit(8, ShipInput.Left);
        Assert.Equal(ShipInput.None, buffer.Take(4));
        Assert.Equal(ShipInput.Thrust, buffer.Take(5));
        Assert.Equal(ShipInput.Thrust, buffer.Take(7));
        Assert.Equal(ShipInput.Left, buffer.Take(8));
        buffer.Submit(3, ShipInput.Right); // late: applied on the next frame
        Assert.Equal(ShipInput.Right, buffer.Take(9));
    }

    // Audit finding F11: the last input is repeated only RepeatFrames past the frame that last took one (a lost
    // packet's cover), then let go: a client whose connection died doesn't hold its keys down until it times out.
    [Fact]
    public void Input_repeats_only_for_a_while_with_none_arriving()
    {
        var buffer = new InputBuffer();
        buffer.Submit(5, ShipInput.Thrust);
        Assert.Equal(ShipInput.Thrust, buffer.Take(5));
        Assert.Equal(ShipInput.Thrust, buffer.Take(5 + InputBuffer.RepeatFrames));
        Assert.Equal(ShipInput.None, buffer.Take(6 + InputBuffer.RepeatFrames));
        // A late input (meant for frame 6, taken on frame 30) counts from when it's taken.
        buffer.Submit(6, ShipInput.Left);
        Assert.Equal(ShipInput.Left, buffer.Take(30));
        Assert.Equal(ShipInput.Left, buffer.Take(30 + InputBuffer.RepeatFrames));
        Assert.Equal(ShipInput.None, buffer.Take(31 + InputBuffer.RepeatFrames));
    }

    [Fact]
    public void Clock_runs_at_the_constant_rate()
    {
        var world = NewWorld(new GameSettings { SecondsPerGameDay = 1 });
        for (int i = 0; i < 24 * 12; i++)
            world.Step();
        Assert.Equal((2155, 3, 1), (world.Clock.Year, world.Clock.Month, world.Clock.Day)); // 2155 isn't a leap year

        world.Clock.Paused = true;
        for (int i = 0; i < 24 * 5; i++)
            world.Step();
        Assert.Equal(1, world.Clock.Day);
    }

    [Fact]
    public void Calendar_matches_uqm_leap_years()
    {
        Assert.True(GameClock.IsLeapYear(2156));
        Assert.False(GameClock.IsLeapYear(2100));
        Assert.True(GameClock.IsLeapYear(2400));
        var c = new GameClock(2156, 2, 28);
        c.NextDay();
        Assert.Equal((2, 29), (c.Month, c.Day));
        c = new GameClock(2155, 12, 31);
        c.NextDay();
        Assert.Equal((2156, 1, 1), (c.Year, c.Month, c.Day));
    }

    [Fact]
    public void Host_save_round_trips_every_player()
    {
        var world = NewWorld();
        world.Join("guest-1", "Guest");
        world.Join("guest-2", "Away");
        for (int i = 0; i < 77; i++)
        {
            world.SubmitInput("host-id", world.Frame + 1, i % 3 == 0 ? ShipInput.Thrust | ShipInput.Left : ShipInput.Thrust);
            world.SubmitInput("guest-1", world.Frame + 1, ShipInput.Thrust);
            world.Step();
        }
        world.Leave("guest-2");

        string json = HostSave.ToJson(world);
        var loaded = HostSave.FromJson(json);
        foreach (var p in world.Players)
            world.Leave(p.Id);
        Assert.Equal(HostSave.ToJson(world), HostSave.ToJson(loaded));
        Assert.All(loaded.Players, p => Assert.False(p.Present));
        Assert.Equal(world.Frame, loaded.Frame);

        // A loaded game continues exactly like the original once everyone
        // is back (the original's players have left and rejoin too).
        foreach (var w in new[] { world, loaded })
        {
            w.Join("host-id", "Host");
            w.Join("guest-1", "Guest");
            for (int i = 0; i < 40; i++)
            {
                w.SubmitInput("host-id", w.Frame + 1, ShipInput.Thrust);
                w.Step();
            }
        }
        var a = world.Snapshot();
        var b = loaded.Snapshot();
        Assert.Equal((a.Frame, a.Year, a.Month, a.Day), (b.Frame, b.Year, b.Month, b.Day));
        Assert.Equal(a.Ships, b.Ships);
    }
}

[Trait("Topic", "world")]
public class ProtocolTests
{
    [Fact]
    public void Snapshot_and_welcome_round_trip()
    {
        var world = GameWorld.NewGame(new GameSettings(),
            NewGameData.Load(Path.Combine(AppContext.BaseDirectory, "data")), "h", "Host");
        world.Join("g", "Guest");
        world.SubmitInput("g", 1, ShipInput.Thrust);
        world.Step();
        var snap = world.Snapshot();
        var writer = new Crateris.Core.Net.WireWriter();
        Crateris.Core.Net.SnapshotCodec.Encode(writer, snap);
        var back = Crateris.Core.Net.SnapshotCodec.Decode(writer.Written);
        Assert.Equal(snap.Frame, back.Frame);
        Assert.Equal(snap.Ships, back.Ships);

        var w = new Crateris.Core.Net.Protocol.Welcome(JoinResult.Rejoined, "g", 2, "hi");
        Assert.Equal(w, Crateris.Core.Net.Protocol.Decode<Crateris.Core.Net.Protocol.Welcome>(
            Crateris.Core.Net.Protocol.Encode(w)));
    }

    // Audit finding F61: an input for a frame past the window a client sends in (its newest frame plus the input
    // delay, and slack) is dropped, not kept for as long as the guest stays; one in the window is kept and taken.
    [Fact]
    public void AnInputFarAheadIsDropped()
    {
        var world = GameWorld.NewGame(new GameSettings(),
            NewGameData.Load(Path.Combine(AppContext.BaseDirectory, "data")), "h", "Host");
        world.Join("g", "Guest");
        long last = world.Frame + world.Settings.InputDelayFrames + InputBuffer.RepeatFrames;
        Assert.Equal(last, world.InputWindow);
        for (long f = last + 1; f < last + 1000; ++f)
            world.SubmitInput("g", f, ShipInput.Thrust);
        world.SubmitInput("g", long.MaxValue, ShipInput.Thrust);
        Assert.Equal(0, world.InputsOf("g").Pending);
        world.SubmitInput("g", last, ShipInput.Thrust);
        world.SubmitInput("g", world.Frame + 1, ShipInput.Left);
        Assert.Equal(2, world.InputsOf("g").Pending);
        world.Step();
        Assert.Equal(1, world.InputsOf("g").Pending);
    }
}
