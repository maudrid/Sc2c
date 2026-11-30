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
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The ship's velocity through a meeting (the owner's decision of
/// 2026-11-30, "fix it to match UQM"): starcon.c's loop zeroes the
/// flagship's velocity on every pass, so before and after every encounter,
/// unless CHECK_LOAD, which a device's talk fakes (the Talking Pet's, the
/// broadcaster's, Fwiffo's): those keep it both sides. In co-op it's each
/// player's own: their ship stopped going into and coming out of their own
/// meeting and battle (one joined by its marker, one left mid-battle),
/// nobody else's touched. UQM's one ship's frames are SystemGroupTests'
/// recording (tests/golden/system-groups.json).
/// </summary>
[Trait("Topic", "world")]
public class MeetingVelocityTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly StoryRules Rules = StoryRules.Load(DataDir);
    private const int UrQuanStar = 311;

    // A game whose every race's groups fly, the battles' content and the locks, no day nor roll meanwhile.
    private static GameWorld NewGame(params string[] guests)
    {
        var world = SystemGroupTests.NewWorld();
        foreach (var g in guests)
        {
            Assert.Equal(JoinResult.Joined, world.Join(g, g));
            world.UndockShown(g);
        }
        world.EncounterRaces = world.Story!.Rules.Races.ToHashSet();
        world.SystemSeeds = star => 1000u + (uint)star;
        world.Story.Set("STARBASE_AVAILABLE", 1);   // a retreat allowed
        world.Clock.FramesIntoDay = -100000;
        world.Clock.FramesIntoRoll = -100000;
        world.BattleKit = WorldBattleTests.Kit();
        world.DialogueLocks = DialogueLocks.Load(DataDir);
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

    // The host flying in the Ur-Quan's system onto one of its groups of two ships or more, at a speed: the meeting
    // begun (its encounter screen up).
    private static Meeting MeetInSystem(GameWorld world)
    {
        world.PutInSystem("h", UrQuanStar);
        Frames(world);
        var d = world.SystemGroups!.Systems[UrQuanStar];
        var target = d.Groups.First(g => g.SysLoc == 0 && world.SystemGroups.ShipsOf(d, g)!.Ships.Count >= 2);
        var ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[UrQuanStar], target.LocX, target.LocY);
        ip.Velocity.SetComponents(24, -16);
        world.Host.Ship.Ip = ip;
        Frames(world, 2);
        var m = world.MeetingOf("h")!;
        Assert.Equal(MeetingStep.Encounter, m.Step);
        return m;
    }

    [ContentFact]
    public void ATalkInASystemStopsTheShipAsItGoesInAndAsItComesOut()
    {
        var world = NewGame();
        MeetInSystem(world);
        var ip = world.Host.Ship.Ip!;
        // Into the meeting: stopped.
        Assert.True(ip.Velocity.IsZero);
        // Out of it after a talk without a battle (the hail ends it in peace): stopped again, whatever speed it
        // had meanwhile (as nothing in the port gives it one, a speed is set here), so it stays where it met the
        // group rather than drifting on.
        ip.Velocity.SetComponents(24, -16);
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.Null(world.MeetingOf("h"));
        Assert.True(world.Host.Ship.Ip!.Velocity.IsZero);
        var at = world.Host.Ship.Ip.Location;
        Frames(world, 5);
        Assert.Equal(at, world.Host.Ship.Ip.Location);
    }

    [ContentFact]
    public void ATalkInHyperspaceStopsTheShipAndItSpinsBackIn()
    {
        var world = NewGame();
        world.Host.Ship.Flight.PlaceAtUniverse(5800, 6100);
        world.Host.Ship.Flight.StarJustLeft = null;
        MeetingTests.GroupBy(world, "h", "URQUAN_SHIP");
        world.Host.Ship.Flight.Velocity.SetComponents(48, 0);
        var m = MeetingTests.Meet(world, "h");
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Assert.True(world.Host.Ship.Flight.Velocity.IsZero);   // the spin's end (unhyper_transition, starcon.c's loop)
        world.Host.Ship.Flight.Velocity.SetComponents(48, 0);
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.Null(world.MeetingOf("h"));
        Assert.True(world.Host.Ship.Flight.Velocity.IsZero);
        Assert.True(world.Host.Ship.AppearFrames > 0);   // spinning back in (hyper_transition), not as a loaded game
    }

    [ContentFact]
    public void APlayersOwnMeetingAndBattleStopItsShipAndNobodyElses()
    {
        var world = NewGame("g");
        world.PutInSystem("g", UrQuanStar);
        Frames(world);
        var guest = Ship(world, "g");
        // The guest flying in the same system, clear of the groups, at a speed of its own.
        guest.Ip!.Velocity.SetComponents(0, -8);
        var m = MeetInSystem(world);
        Assert.True(world.Host.Ship.Ip!.Velocity.IsZero);
        Assert.Equal((0, -8), ((int)guest.Ip!.Velocity.Current().dx, (int)guest.Ip.Velocity.Current().dy));
        // The host's battle: the guest flies into its marker at a speed and joins it, stopped.
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var wb = m.Battle!;
        var host = world.Host.Ship.Ip!;
        guest.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[UrQuanStar], host.Location.X, host.Location.Y);
        guest.Ip.Velocity.SetComponents(16, 16);
        Assert.True(world.LetIntoBattle("g"));
        Frames(world, 2);
        Assert.Same(wb, guest.Battle);
        Assert.True(guest.Ip.Velocity.IsZero);
        // The guest retreats mid-battle: back in flight, stopped (BackInFlight: whatever speed it had, though nothing
        // in the port gives it one in a battle, so one is set here); the host fights on.
        guest.Ip.Velocity.SetComponents(16, -16);
        guest.Flight.Velocity.SetComponents(16, -16);   // its hyperspace flight's, kept while it's in the system
        guest.Flight.FuelDistX = 7;   // and its hyperspace fuel counters part-way (a hyperspace joiner's: MeetingTests)
        guest.Flight.FuelTicks = 3;
        for (int i = 0; i < 400 && guest.Battle is not null; ++i)
        {
            if (wb.Enemy.RaceDesc is { } enemy)
                enemy.EnergyLevel = 0;   // the Ur-Quan can't fire: nobody dies meanwhile
            Frames(world, 1, id => id == "g" ? ShipInput.TakeOff : ShipInput.None);
        }
        Assert.Null(guest.Battle);
        Assert.Same(wb, world.Host.Ship.Battle);
        Assert.True(guest.Ip.Velocity.IsZero);
        Assert.True(guest.Flight.Velocity.IsZero);
        // Hyperspace starts again after a battle counting the fuel afresh (LoadHyperspace), a joiner's too.
        Assert.Equal((0, 1), ((int)guest.Flight.FuelDistX, (int)guest.Flight.FuelTicks));
        // The host leaves its battle too: its meeting over, its ship stopped.
        for (int i = 0; i < 400 && world.Host.Ship.Battle is not null; ++i)
        {
            if (wb.Enemy.RaceDesc is { } enemy)
                enemy.EnergyLevel = 0;
            Frames(world, 1, id => id == "h" ? ShipInput.TakeOff : ShipInput.None);
        }
        Assert.Null(world.MeetingOf("h"));
        Assert.True(world.Host.Ship.Ip!.Velocity.IsZero);
    }

    [ContentFact]
    public void AnotherPlayersMeetingEndingLeavesTheGuestsSpeedAlone()
    {
        var world = NewGame("g");
        world.PutInSystem("g", UrQuanStar);
        Frames(world);
        MeetInSystem(world);
        var guest = Ship(world, "g");
        guest.Ip!.Velocity.SetComponents(-8, 8);
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.Null(world.MeetingOf("h"));
        Assert.Equal((-8, 8), ((int)guest.Ip.Velocity.Current().dx, (int)guest.Ip.Velocity.Current().dy));
    }

    // ---- a device's talk (UQM's fake load): the speed kept both sides

    private static GameWorld DeviceGame()
    {
        var world = NewGame();
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        return world;
    }

    private static int Device(string name) => Rules.Devices.All.Single(d => d.Name == name).Id;

    // The Pet's talk said goodbye to and its closing lines heard.
    private static void ByeToThePet(GameWorld world)
    {
        var talk = world.MeetingOf("h")!.Talk!;
        var names = ConversationScripts.Load(DataDir)[talk.Script.Phrases.Name];
        int bye = talk.Replies.ToList().FindIndex(r => r.Phrase == names.PhraseNumber("bye_onboard"));
        Assert.True(world.ChooseReply("h", bye));
        MeetingTests.HearClosing(world, "h");
        Assert.Null(world.MeetingOf("h"));
    }

    [ContentFact]
    public void ThePetUsedInASystemsFlightKeepsTheShipsSpeed()
    {
        var world = DeviceGame();
        world.PutInSystem("h", UrQuanStar);
        Frames(world);
        var ip = world.Host.Ship.Ip!;
        ip.Velocity.SetComponents(8, -24);
        var speed = ip.Velocity;
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("h", Device("TALKING_PET_DEVICE")));
        Assert.True(world.MeetingOf("h")!.PetDevice);
        Assert.Equal(speed, ip.Velocity);
        ByeToThePet(world);
        Assert.Equal(speed, world.Host.Ship.Ip!.Velocity);
        var at = world.Host.Ship.Ip.Location;
        Frames(world, 2);
        Assert.NotEqual(at, world.Host.Ship.Ip.Location);   // flying on
    }

    [ContentFact]
    public void ThePetUsedInHyperspaceKeepsTheShipsSpeedAndItsBackAsALoadedGames()
    {
        var world = DeviceGame();
        world.Encounters!.List.Clear();
        Assert.Equal(Activity.Hyperspace, world.Host.Ship.Activity);
        var f = world.Host.Ship.Flight;
        f.TurnWait = 3;
        f.ThrustWait = 4;
        f.Status = HyperFlight.StatusAtMaxSpeed;
        f.ViewX += 40;
        f.ViewY -= 24;
        f.FuelDistX = 7;
        f.FuelTicks = 3;
        f.Velocity.SetComponents(640, 320);   // under way (with no thrust hyperspace slows it a step at a time)
        var speed = f.Velocity;
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("h", Device("TALKING_PET_DEVICE")));
        Assert.Equal(speed, f.Velocity);
        ByeToThePet(world);
        // Back at once (hyper_transition's CHECK_LOAD: no spin back in), flying on as it was.
        Assert.Equal(speed, f.Velocity);
        Assert.Equal(0, world.Host.Ship.AppearFrames);
        // A new element (spawn_ship), the view on it, the fuel counted afresh (LoadHyperspace), the speed kept.
        Assert.Equal((0, 0, 0), ((int)f.TurnWait, (int)f.ThrustWait, (int)f.Status));
        Assert.Equal((HyperFlight.CenterX, HyperFlight.CenterY), ((int)f.ViewX, (int)f.ViewY));
        Assert.Equal((0, 1), ((int)f.FuelDistX, (int)f.FuelTicks));
        var at = (f.LogX, f.LogY, f.ViewX, f.ViewY);
        Frames(world);
        Assert.NotEqual(at, (f.LogX, f.LogY, f.ViewX, f.ViewY));
    }

    [ContentFact]
    public void ABroadcastersTalkInASystemsFlightKeepsTheShipsSpeed()
    {
        var world = DeviceGame();
        int sol = world.Systems!.Map.Stars.Single(s => s.Special == "SOL_DEFINED").Number;
        world.SetDevice("h", "UMGAH_BROADCASTERS_ON_SHIP");
        world.PutInSystem("h", sol);
        Frames(world);
        // The Ilwrath's ship first among the system's groups (UseCaster's bit 5).
        world.SystemGroups!.Systems[sol].Groups.Insert(0, new IpGroup { GroupId = 91, Race = Rules.RaceIndex("ILWRATH_SHIP") });
        var ip = world.Host.Ship.Ip!;
        ip.Velocity.SetComponents(-16, -16);
        var speed = ip.Velocity;
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("h", Device("UMGAH_HYPERWAVE_DEVICE")));
        Assert.Equal(32, world.MeetingOf("h")!.CasterFlags);
        Assert.Equal(speed, ip.Velocity);
        MeetingTests.HearClosing(world, "h");
        Assert.Null(world.MeetingOf("h"));
        Assert.Equal(speed, world.Host.Ship.Ip!.Velocity);
    }
}
