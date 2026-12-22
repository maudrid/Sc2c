// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Planetside;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// Hazards on the surface (stage 2b, item 8) beyond the recorded landings
/// (LanderTests replays lander-hazards.json): every world's chances
/// against UQM's, the shields' bits, and the rules for several landers
/// (decision 3), which UQM, with its one lander, has no recording of.
/// </summary>
[Trait("Topic", "lander")]
public class HazardTests
{
    private static readonly SystemCatalog Systems = SystemCatalog.Load(Path.Combine(AppContext.BaseDirectory, "data"));

    [Fact]
    public void EveryWorldsChancesAreUqms()
    {
        // From each world's report as our own orbit gives it.
        var chances = Golden.Load("lander-hazards").GetProperty("chances").EnumerateArray().ToList();
        Assert.True(chances.Count >= 3800, $"only {chances.Count} worlds");
        foreach (var c in chances)
        {
            int star = c[0].GetInt32(), planet = c[1].GetInt32(), moon = c[2].GetInt32();
            var report = Systems[star].EnterOrbit(planet, moon < 0 ? null : moon).Report!;
            var want = c[3].Ints();
            Assert.True(new HazardChances(want[0], want[1], want[2]) == HazardChances.For(report),
                $"star {star} planet {planet} moon {moon}");
        }
        // Every rating and temperature band is reached somewhere.
        Assert.Equal(8, chances.Select(c => c[3][0].GetInt32()).Distinct().Count() + 1);   // ratings 0 and 1 share 0
        Assert.Equal(7, chances.Select(c => c[3][2].GetInt32()).Distinct().Count());
    }

    [Fact]
    public void TheShieldsAreUqmsBits()
    {
        // LANDER_SHIELDS has a bit a disaster, 1 << its number (planets.h).
        foreach (var (shield, disaster) in new[]
                 {
                     (LanderUpgrades.BioShield, LanderDisaster.Biological),
                     (LanderUpgrades.QuakeShield, LanderDisaster.Earthquake),
                     (LanderUpgrades.LightningShield, LanderDisaster.Lightning),
                     (LanderUpgrades.LavaShield, LanderDisaster.Lavaspot),
                 })
            Assert.Equal(1 << (int)disaster, (int)shield);
    }

    [Fact]
    public void AHazardSurfaceNeedsTheShapes()
    {
        Assert.Throws<ArgumentException>(() => new PlanetsideSurface(new TfbRandom(1), hazards: new HazardChances(3, 0, 0)));
        // A negative chance is refused before the shapes are asked for, so this
        // needs no content (were the order to change, the missing shapes' plain
        // ArgumentException wouldn't pass for an ArgumentOutOfRangeException).
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PlanetsideSurface(new TfbRandom(1), hazards: new HazardChances(0, -1, 0)));
    }

    [ContentFact]
    public void ANegativeChanceIsRefusedWithTheShapesToo() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PlanetsideSurface(new TfbRandom(1), shapes: TestContent.Shapes, hazards: new HazardChances(0, -1, 0)));

    private static Lander SendDown(PlanetsideSurface surface, int crew, int x, int y)
    {
        var hold = new ShipHold(new ShipLoadout(1, 1, 0, 0, crew, 0));
        hold.LanderLeaves();
        return surface.Land(hold, x, y);
    }

    // Wraps a difference east and west the nearer way round.
    private static int Across(int dx) => Math.Abs(dx) > PlanetsideMap.Width / 2 ? PlanetsideMap.Width - Math.Abs(dx) : Math.Abs(dx);

    [ContentFact]
    public void EachLanderHasItsOwnHazardsAroundIt()
    {
        // Decision 3: each lander draws its own roll a frame, and what
        // starts, starts round it; harmful lightning keeps to its own lander.
        var surface = new PlanetsideSurface(new TfbRandom(11), shapes: TestContent.Shapes,
            hazards: new HazardChances(40, 40, 40));
        var a = SendDown(surface, 50, 200, 150);
        var b = SendDown(surface, 50, 700, 150);
        var seen = new HashSet<SurfaceElement>();
        int lightning = 0;
        for (int frame = 0; frame < 120 && a.Crew > 0 && b.Crew > 0; ++frame)
        {
            surface.Step(_ => LanderInput.None);
            // Each starts within 90 units east or west of its lander (spread
            // lava 4 units on from its spot), and the landers are 500 apart.
            foreach (var e in surface.Elements.Where(e => e.Hazard && seen.Add(e)))
                Assert.Same(Across(e.X - a.X) <= Across(e.X - b.X) ? a : b, e.Owner);
            foreach (var e in surface.Elements.Where(e => e.Kind == SurfaceElementKind.Lightning
                         && e.MassPoints == (int)LanderDisaster.Lightning))
            {
                lightning++;
                Assert.Equal((e.Owner!.X, e.Owner.Y), (e.X, e.Y));
            }
        }
        Assert.True(lightning > 0, "no harmful lightning");
        Assert.Contains(seen, e => e.Owner == a);
        Assert.Contains(seen, e => e.Owner == b);
    }

    [ContentFact]
    public void AHazardsSoundIsTheLandersItCameRound()
    {
        // Stage 6c item 7: each start of lava and lightning, and each quake at its height, sounds for the lander it
        // came round, not for the other: no more than UQM's one lander hears.
        var surface = new PlanetsideSurface(new TfbRandom(11), shapes: TestContent.Shapes,
            hazards: new HazardChances(20, 20, 20));
        var a = SendDown(surface, 50, 200, 150);
        var b = SendDown(surface, 50, 700, 150);
        Assert.Equal(new[] { (a, LanderSound.Departs), (b, LanderSound.Departs) }, surface.Sounds);
        surface.ClearSounds();
        var seen = new HashSet<SurfaceElement>();
        var heard = new List<(Lander, LanderSound)>();
        for (int frame = 0; frame < 200 && a.Crew > 0 && b.Crew > 0; ++frame)
        {
            surface.Step(_ => LanderInput.None);
            var bolts = surface.Elements.Where(e => e.Kind == SurfaceElementKind.Lightning && seen.Add(e)).ToList();
            foreach (var l in surface.Landers)
            {
                int Of(LanderSound s) => surface.Sounds.Count(x => x == (l, s));
                Assert.Equal(bolts.Count(e => e.Owner == l), Of(LanderSound.LightningDisaster));
                Assert.InRange(Of(LanderSound.EarthquakeDisaster), 0, surface.Elements.Count(e => e.Kind == SurfaceElementKind.Quake && e.Owner == l));
                Assert.InRange(Of(LanderSound.LavaspotDisaster), 0, surface.Elements.Count(e => e.Kind == SurfaceElementKind.Lava && e.Owner == l));
            }
            heard.AddRange(surface.Sounds);
            surface.ClearSounds();
        }
        foreach (var sound in new[] { LanderSound.EarthquakeDisaster, LanderSound.LightningDisaster, LanderSound.LavaspotDisaster })
        {
            Assert.Contains((a, sound), heard);
            Assert.Contains((b, sound), heard);
        }
    }

    [ContentFact]
    public void TwoLandersDrawARollEachAFrame()
    {
        // With every chance 0 the hazards draw nothing but their rolls: one
        // a lander a frame, landing and taking off too.
        var surface = new PlanetsideSurface(new TfbRandom(5), shapes: TestContent.Shapes);
        SendDown(surface, 50, 200, 150);
        SendDown(surface, 50, 700, 150);
        var want = new TfbRandom(5);
        for (int i = 0; i < 2 * 3; ++i)
            want.Next();   // each landing's facing and place
        for (int frame = 0; frame < 60; ++frame)
        {
            surface.Step(_ => LanderInput.None);
            want.Next();
            want.Next();
        }
        Assert.Equal(want.Seed, surface.Random.Seed);
    }

    [ContentFact]
    public void LightningRoundALanderThatLeftStaysWhereItIs()
    {
        // A lander takes off while its lightning lasts: the lightning stays
        // where it was, no longer keeping to a lander.
        var surface = new PlanetsideSurface(new TfbRandom(3), shapes: TestContent.Shapes,
            hazards: new HazardChances(0, 255, 0));
        var leaving = SendDown(surface, 50, 200, 150);
        var staying = SendDown(surface, 50, 210, 150);
        while (leaving.Phase != LanderPhase.Ground)
            surface.Step(_ => LanderInput.None);
        while (leaving.Phase != LanderPhase.Gone)
            surface.Step(l => l == leaving ? LanderInput.TakeOff : LanderInput.None);
        var left = surface.Elements.Where(e => e.Kind == SurfaceElementKind.Lightning && e.Owner == leaving
                && e.MassPoints == (int)LanderDisaster.Lightning).ToList();
        Assert.NotEmpty(left);
        var places = left.ToDictionary(e => e, e => (e.X, e.Y));
        for (int frame = 0; frame < 3; ++frame)
        {
            surface.Step(_ => LanderInput.None);
            foreach (var e in left.Where(surface.Elements.Contains))
                Assert.Equal(places[e], (e.X, e.Y));
        }
        Assert.DoesNotContain(surface.Landers, l => l == leaving);
        Assert.Contains(staying, surface.Landers);
    }
    // Two landers on the ground with no hazards of the world's own, the
    // second put where the first is.
    private static (PlanetsideSurface, Lander, Lander) Together(uint seed, int crewA = 50)
    {
        var surface = new PlanetsideSurface(new TfbRandom(seed), shapes: TestContent.Shapes);
        var a = SendDown(surface, crewA, 400, 150);
        var b = SendDown(surface, 50, 400, 150);
        while (a.Phase != LanderPhase.Ground || b.Phase != LanderPhase.Ground)
            surface.Step(_ => LanderInput.None);
        b.PlaceForTest(a.X, a.Y);
        return (surface, a, b);
    }

    [ContentFact]
    public void HarmfulLightningStrikesOnlyItsOwnLanderAndOnceAFrame()
    {
        // Decision 3: a bolt of lightning round lander A strikes A, not B
        // under it; however many strike A in a frame, A loses one crew
        // member (KILL_CREW).
        var (surface, a, b) = Together(21);
        for (int i = 0; i < 40; ++i)
            surface.StartHazardForTest(SurfaceElementKind.Lightning, a);
        int most = 0, lost = 0;
        for (int frame = 0; frame < 8; ++frame)
        {
            most = Math.Max(most, surface.Elements.Count(e => e.Kind == SurfaceElementKind.Lightning
                && e.MassPoints == (int)LanderDisaster.Lightning));
            int crew = a.Crew;
            surface.Step(_ => LanderInput.None);
            Assert.InRange(crew - a.Crew, 0, 1);
            lost += crew - a.Crew;
        }
        Assert.True(most >= 5, $"only {most} harmful bolts at once");
        Assert.True(lost > 0, "lightning never struck its lander");
        Assert.Equal(12, b.Crew);
        Assert.Equal(0, b.DamageIndex);
    }

    [ContentFact]
    public void AQuakeRoundOneLanderHurtsAnotherThatTouchesIt()
    {
        var (surface, a, b) = Together(22);
        var quake = surface.StartHazardForTest(SurfaceElementKind.Quake, a)!;
        a.PlaceForTest((a.X + 400) % PlanetsideMap.Width, a.Y);   // well away
        b.PlaceForTest(quake.X, quake.Y);
        while (surface.Elements.Contains(quake))
            surface.Step(_ => LanderInput.None);
        Assert.True(b.Crew < 12, "the quake never hurt the lander on it");
        Assert.Equal(12, a.Crew);
    }

    [ContentFact]
    public void ALanderLostToHazardsLeavesTheOtherOnTheSurface()
    {
        var (surface, a, b) = Together(23, crewA: 1);
        var holdA = a.Hold;
        a.PlaceForTest((a.X + 400) % PlanetsideMap.Width, a.Y);
        for (int frame = 0; frame < 3000 && a.Phase != LanderPhase.Gone; ++frame)
        {
            // Lava wherever A is, until its one crew member dies.
            if (a.Crew > 0 && !surface.Elements.Any(e => e.Kind == SurfaceElementKind.Lava))
            {
                var lava = surface.StartHazardForTest(SurfaceElementKind.Lava, a)!;
                a.PlaceForTest(lava.X, lava.Y);
            }
            surface.Step(_ => LanderInput.None);
        }
        Assert.Equal(LanderPhase.Gone, a.Phase);
        Assert.Equal((0, 0), (holdA.Crew, holdA.Landers));   // lost with its crew
        Assert.Equal(new[] { b }, surface.Landers);
        Assert.Equal((12, LanderPhase.Ground), (b.Crew, b.Phase));
    }

    [ContentFact]
    public void AFullQueueStartsNothingAndDrawsNothing()
    {
        // MAX_DISPLAY_ELEMENTS: with one lander, 150 elements, nodes and all.
        var surface = new PlanetsideSurface(new TfbRandom(24), shapes: TestContent.Shapes);
        var a = SendDown(surface, 50, 400, 150);
        while (a.Phase != LanderPhase.Ground)
            surface.Step(_ => LanderInput.None);
        while (surface.Elements.Count < PlanetsideSurface.MaxElements)
            Assert.NotNull(surface.StartHazardForTest(SurfaceElementKind.Quake, a));
        uint seed = surface.Random.Seed;
        Assert.Null(surface.StartHazardForTest(SurfaceElementKind.Quake, a));
        Assert.Null(surface.StartHazardForTest(SurfaceElementKind.Lightning, a));
        Assert.Equal(seed, surface.Random.Seed);
        Assert.Throws<ArgumentException>(() => new PlanetsideSurface(new TfbRandom(1),
            Enumerable.Range(0, PlanetsideSurface.MaxElements + 1).Select(i => new SurfaceMineral(i, 10, 10, 1, 256)),
            _ => 0, TestContent.Shapes));
    }

    [ContentFact]
    public void EachLanderHasUqmsQueueToItself()
    {
        // On a shared surface each lander's queue holds the nodes and its own
        // elements, 150 in all: with 100 deposits, 50 hazards each.
        var deposits = Enumerable.Range(0, 100).Select(i => new SurfaceMineral(i, 10 + i % 50, 5 + i / 50, 1, 256));
        var surface = new PlanetsideSurface(new TfbRandom(25), deposits, _ => 0, TestContent.Shapes);
        var a = SendDown(surface, 50, 400, 150);
        var b = SendDown(surface, 50, 700, 150);
        while (a.Phase != LanderPhase.Ground)
            surface.Step(_ => LanderInput.None);
        int Fill(Lander l)
        {
            int n = 0;
            while (surface.StartHazardForTest(SurfaceElementKind.Quake, l) is not null)
                n++;
            return n;
        }
        Assert.Equal((50, 50), (Fill(a), Fill(b)));
        // When a lander leaves (its quakes outlast its take-off), what it
        // left behind takes no one's room.
        while (a.Phase != LanderPhase.Gone)
            surface.Step(l => l == a && l.Phase == LanderPhase.Ground ? LanderInput.TakeOff : LanderInput.None);
        Assert.Contains(surface.Elements, e => e.Owner == a);
        var c = SendDown(surface, 50, 100, 150);
        Assert.Equal(PlanetsideSurface.MaxElements - 100, Fill(c));
    }
}
