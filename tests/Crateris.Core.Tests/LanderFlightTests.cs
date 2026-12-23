// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Planetside;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;
using Crateris.Presentation;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>The lander's flight from its ship and back (AnimateLanderWarmup, AnimateLaunch), and the report it waits for.</summary>
[Trait("Topic", "lander")]
public class LanderFlightTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    [Fact]
    public void TheWarmUpShowsEachPieceAThirtiethOrTwoAfterTheLast()
    {
        const int T = LanderFlight.WarmUpTick;
        Assert.Equal((28, 38), (T, LanderFlight.FlightTick));
        // No upgrades: power, 2 steps, 12 crew a step each, 2, the gun, 2, half the engine, 2, the rest, 2, the launch.
        const LanderUpgrades none = LanderUpgrades.None;
        Assert.Equal(22 * T, LanderFlight.WarmUpTicks(12, none));
        Assert.Equal(new LanderWarmUp(0, false, 0, false), LanderFlight.WarmUpAt(0, 12, none));
        Assert.Equal(new LanderWarmUp(0, false, 0, false), LanderFlight.WarmUpAt(3 * T - 1, 12, none));
        Assert.Equal(new LanderWarmUp(1, false, 0, false), LanderFlight.WarmUpAt(3 * T, 12, none));
        Assert.Equal(new LanderWarmUp(12, false, 0, false), LanderFlight.WarmUpAt(14 * T, 12, none));
        Assert.Equal(new LanderWarmUp(12, true, 0, false), LanderFlight.WarmUpAt(16 * T, 12, none));
        Assert.Equal(new LanderWarmUp(12, true, 1, false), LanderFlight.WarmUpAt(18 * T, 12, none));
        Assert.Equal(new LanderWarmUp(12, true, 2, false), LanderFlight.WarmUpAt(20 * T, 12, none));
        // The speed upgrade's engine is one picture; the cargo pod comes last.
        Assert.Equal(22 * T, LanderFlight.WarmUpTicks(12, LanderUpgrades.All));
        Assert.Equal(new LanderWarmUp(12, true, 2, false), LanderFlight.WarmUpAt(18 * T, 12, LanderUpgrades.All));
        Assert.Equal(new LanderWarmUp(12, true, 2, true), LanderFlight.WarmUpAt(20 * T, 12, LanderUpgrades.All));
        // A short crew boards sooner.
        Assert.Equal(13 * T, LanderFlight.WarmUpTicks(3, none));
        Assert.Equal(new LanderWarmUp(3, true, 0, false), LanderFlight.WarmUpAt(7 * T, 3, none));
    }

    [Fact]
    public void TheLaunchFollowsTheWarmUpAndEachFlightEndsWithItsPictures()
    {
        const LanderUpgrades none = LanderUpgrades.None;
        int warm = LanderFlight.WarmUpTicks(12, none);
        Assert.Null(LanderFlight.LaunchPicture(warm - 1, 12, none));
        Assert.Equal(0, LanderFlight.LaunchPicture(warm, 12, none));
        Assert.Equal(27, LanderFlight.LaunchPicture(warm + 28 * 38 - 1, 12, none));
        Assert.Null(LanderFlight.LaunchPicture(warm + 28 * 38, 12, none));
        Assert.Equal((0, 19, null), (LanderFlight.ReturnPicture(0), LanderFlight.ReturnPicture(20 * 38 - 1), LanderFlight.ReturnPicture(20 * 38)));
    }

    [ContentFact]
    public void ThePicturesAreAsManyAsTheContentHas()
    {
        var sprites = TestContent.With(p => new PlanetsideSprites(p, new AnimationSheets(p)));
        Assert.Equal((LanderFlight.LaunchPictures, LanderFlight.ReturnPictures),
            (sprites.Count(PlanetsideSheet.Launch), sprites.Count(PlanetsideSheet.Return)));
    }

    [ContentFact]
    public void AFlownLanderFliesThereAndBackAndNothingGoesOnOnTheSurfaceMeanwhile()
    {
        var surface = new PlanetsideSurface(new TfbRandom(7), shapes: TestContent.Shapes, hazards: new HazardChances(255, 255, 255));
        var hold = new ShipHold(new ShipLoadout(1, 1, 0, 0, 30, 0)) { Upgrades = LanderUpgrades.All };
        hold.LanderLeaves();
        var lander = surface.Land(hold, 300, 100, flown: true);
        var seed = surface.Random.Seed;
        int frames = 0;
        while (lander.Phase == LanderPhase.Launching)
        {
            surface.Step(_ => LanderInput.Thrust | LanderInput.TakeOff);
            Assert.True(lander.Away);
            Assert.False(lander.Drawn);
            ++frames;
            // The departure's sound at the warm-up's end: 22 steps of 28 ticks, a surface frame 24.
            Assert.Equal(frames >= 26 ? new[] { (lander, LanderSound.Departs) } : Array.Empty<(Lander, LanderSound)>(), surface.Sounds);
        }
        Assert.Equal((22 * 28 + 28 * 38 + 23) / 24, frames);
        Assert.Equal((seed, 0), (surface.Random.Seed, surface.Elements.Count));   // no hazard rolled for
        while (lander.Phase == LanderPhase.Landing)
            surface.Step(_ => LanderInput.None);
        Assert.NotEmpty(surface.Elements);
        while (lander.Phase != LanderPhase.Returning)
            surface.Step(_ => LanderInput.TakeOff);
        frames = 0;
        while (lander.Phase == LanderPhase.Returning)
        {
            Assert.NotNull(hold.LanderOut);
            surface.Step(_ => LanderInput.None);
            ++frames;
        }
        Assert.Equal((20 * 38 + 23) / 24, frames);
        Assert.Equal((LanderPhase.Gone, 30), (lander.Phase, hold.Crew));
        Assert.Empty(surface.Landers);
    }

    [Fact]
    public void TheTakeOffKeyEndsAWaitForAReport()
    {
        // The report has the player's keys while it's up, so the key only comes with none shown.
        var surface = new PlanetsideSurface(new TfbRandom(7));
        var hold = new ShipHold(new ShipLoadout(1, 1, 0, 0, 30, 0));
        hold.LanderLeaves();
        var lander = surface.Land(hold, 300, 100);
        while (lander.Phase != LanderPhase.Ground)
            surface.Step(_ => LanderInput.None);
        lander.Takeoff(new LanderReport("text.moonbase"));
        for (int i = 0; i < 50; ++i)
            surface.Step(_ => LanderInput.Thrust);
        Assert.Equal((LanderPhase.Ground, true), (lander.Phase, lander.Reading));
        surface.Step(_ => LanderInput.TakeOff);
        Assert.Equal((LanderPhase.TakingOff, false), (lander.Phase, lander.Reading));
    }

    [ContentFact]
    public void TheHostIsToldOnceThePlayersReportsAreAllPutAway()
    {
        var me = new PlayerSession(Crateris.Core.Systems.SystemCatalog.Load(DataDir), null, "me", TestContent.Shapes.HyperFlagship.Count)
            { StringTables = _ => new[] { "one", "two" } };
        me.FollowReports(up: false);
        Assert.False(me.TakeReportRead());   // none yet
        me.ShowReport(new LanderReport("text.moonbase", FoundBy: "other"));
        me.FollowReports(up: false);
        Assert.False(me.TakeReportRead());   // word of another's
        me.ShowReport(new LanderReport("text.moonbase"));
        me.FollowReports(up: false);
        Assert.False(me.TakeReportRead());   // not shown yet
        Assert.NotNull(me.TakeOwnReport());
        me.FollowReports(up: true);
        Assert.False(me.TakeReportRead());
        me.FollowReports(up: false);
        Assert.True(me.TakeReportRead());
        me.FollowReports(up: false);
        Assert.False(me.TakeReportRead());
    }

    private static readonly WorldId Luna = new(82, 2, 1);

    // The host and a guest (peer 1) in orbit round Luna, its base already found, both sent a lander down.
    private static HostSession TwoOnLuna()
    {
        var systems = SystemCatalog.Load(DataDir);
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "host", "Host", systems, TestContent.Shapes);
        host.Hello(1, "guest", "Guest", Protocol.Version);
        host.World.UndockShown("guest");
        host.World.PutInOrbit("host", 82, 2, 1);
        host.World.PutInOrbit("guest", 82, 2, 1);
        host.World.Story!.Set("MOONBASE_DESTROYED", 1);
        host.World.Planets.SetRetrieved(Luna, ScanType.Energy, 0);
        Assert.Equal(DispatchRefusal.None, host.Dispatch("host", 484, 148));
        Assert.Equal(DispatchRefusal.None, host.GuestDispatch(1, 100, 60));
        return host;
    }

    private static Lander LanderOf(HostSession host, string id) => host.World.Players.Single(p => p.Id == id).Ship.Lander!;

    private static void StepTo(HostSession host, string id, LanderPhase phase)
    {
        for (int i = 0; i < 400 && LanderOf(host, id).Phase != phase; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(phase, LanderOf(host, id).Phase);
    }

    [ContentFact]
    public void AGuestsReportReadLetsItsOwnLanderGoAndNoOthers()
    {
        var host = TwoOnLuna();
        StepTo(host, "guest", LanderPhase.Ground);
        StepTo(host, "host", LanderPhase.Ground);
        var mine = LanderOf(host, "host");
        var guests = LanderOf(host, "guest");
        mine.Takeoff(new LanderReport("text.moonbase"));
        guests.Takeoff(new LanderReport("text.moonbase"));
        host.GuestReportRead(9);   // nobody's peer
        host.Step(ShipInput.None);
        Assert.True(mine.Reading && guests.Reading);
        // Read during the host's pause: it goes once the pause lifts.
        Assert.True(host.TogglePause());
        host.GuestReportRead(1);
        for (int i = 0; i < 5; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(LanderPhase.Ground, guests.Phase);
        host.TogglePause();
        StepTo(host, "guest", LanderPhase.Returning);
        Assert.Equal((LanderPhase.Ground, true), (mine.Phase, mine.Reading));
    }

    [ContentTheory]
    [InlineData(LanderPhase.Launching)]
    [InlineData(LanderPhase.Ground)]   // held for its report
    [InlineData(LanderPhase.Returning)]
    public void AGuestLeavingOrASaveMidFlightHasItsCrewAndLanderAboard(LanderPhase phase)
    {
        var host = TwoOnLuna();
        int crew = host.World.Players.Single(p => p.Id == "guest").Ship.Hold.Crew + LanderOf(host, "guest").Crew;
        if (phase != LanderPhase.Launching)
        {
            StepTo(host, "guest", LanderPhase.Ground);
            LanderOf(host, "guest").Takeoff(new LanderReport("text.moonbase"));
            host.Step(ShipInput.None);
        }
        if (phase == LanderPhase.Returning)
            host.GuestReportRead(1);
        StepTo(host, "guest", phase);
        // The save, loaded: in orbit, everyone aboard.
        var loaded = HostSession.Load(host.SaveJson()!, "Host", SystemCatalog.Load(DataDir), TestContent.Shapes);
        loaded.Hello(1, "guest", "Guest", Protocol.Version);
        var back = loaded.World.Players.Single(p => p.Id == "guest").Ship;
        Assert.Equal((crew, 1, null), (back.Hold.Crew, back.Hold.Landers, back.Lander));
        // And the guest gone and back.
        host.GuestLeft(1);
        host.Step(ShipInput.None);
        Assert.Single(host.World.SurfaceOf(Luna)!.Landers);
        host.Hello(2, "guest", "Guest", Protocol.Version);
        back = host.World.Players.Single(p => p.Id == "guest").Ship;
        Assert.Equal((crew, 1, null), (back.Hold.Crew, back.Hold.Landers, back.Lander));
    }

    [ContentFact]
    public void OneFlyingHomeHearsNoHazardLeftBehind()
    {
        var surface = new PlanetsideSurface(new TfbRandom(7), shapes: TestContent.Shapes, hazards: new HazardChances(255, 0, 0));
        ShipHold Hold()
        {
            var hold = new ShipHold(new ShipLoadout(1, 1, 0, 0, 30, 0)) { Upgrades = LanderUpgrades.All };
            hold.LanderLeaves();
            return hold;
        }
        var first = surface.Land(Hold(), 300, 100, flown: true);
        var other = surface.Land(Hold(), 100, 60, flown: true);
        // Quakes go on round both, one started every frame till the take-off's end.
        for (int i = 0; i < 120 || first.Phase != LanderPhase.Ground; ++i)
            surface.Step(_ => LanderInput.None);
        int away = 0, sounding = 0;
        while (surface.Landers.Contains(first))
        {
            surface.ClearSounds();
            surface.Step(l => l == first ? LanderInput.TakeOff : LanderInput.None);
            if (!first.Away)
                continue;
            ++away;
            Assert.DoesNotContain(surface.Sounds, s => s.Lander == first);
            sounding += surface.Sounds.Count(s => s == (other, LanderSound.EarthquakeDisaster));
        }
        Assert.True(away > 20 && sounding > 20, $"{away} frames away, {sounding} of the other's quakes heard");
    }

    [ContentTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALanderHeldForItsReportHasItsBoltsTouchNothing(bool held)
    {
        // Deposits where the lander's bolt goes: one shot, unless the lander is held as the bolt flies.
        var category = SystemCatalog.Load(DataDir).Generator.Types.ElementCategory;
        PlanetsideSurface Surface(IEnumerable<SurfaceMineral>? minerals) => new(new TfbRandom(7), minerals, category, TestContent.Shapes);
        Lander Down(PlanetsideSurface surface)
        {
            var hold = new ShipHold(new ShipLoadout(1, 1, 0, 0, 30, 0));
            hold.LanderLeaves();
            var lander = surface.Land(hold, 100, 60);
            while (lander.Phase != LanderPhase.Ground)
                surface.Step(_ => LanderInput.None);
            surface.Step(_ => LanderInput.Fire);
            return lander;
        }
        var probe = Surface(null);
        Down(probe);
        for (int i = 0; i < 6; ++i)
            probe.Step(_ => LanderInput.None);
        var bolt = probe.Elements.Single();
        var surface = Surface(Enumerable.Range(0, 9).Select(i => new SurfaceMineral(i, (bolt.X >> 2) + i % 3, (bolt.Y >> 2) + i / 3, 1, 256)));
        var lander = Down(surface);
        Assert.Empty(surface.Taken);
        if (held)
            lander.Takeoff(new LanderReport("text.moonbase"));
        bool taken = false;
        for (int i = 0; i < Lander.BoltLife; ++i)
        {
            surface.Step(_ => LanderInput.None);
            taken |= surface.Taken.Count > 0;
        }
        Assert.Equal(!held, taken);
    }
}
