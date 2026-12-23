// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Planetside;
using Crateris.Core.Session;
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
}
