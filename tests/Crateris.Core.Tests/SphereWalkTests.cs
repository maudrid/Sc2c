// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using Crateris.Core.Hyperspace;
using Crateris.Core.Story;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// The spheres' walk as the star map opens (docs/plans/stage-6.md, 6b item
/// 4) against UQM's own UpdateMap (tests/golden/starmap.json's spheres,
/// recorded by golden/starmap.c running pstarmap.c's StarMap with fleets in
/// avail_race_q and AnyButtonPress's answers given call by call): each
/// redraw the port's walk makes is UQM's DrawStarMap at the same point (the
/// AnyButtonPress calls before it, whether it's the whole map or a repair,
/// the sphere drawn white, and every fleet's known strength and centre
/// then), the walk ending with the map's own whole draw at the actual
/// values, after as many AnyButtonPress calls in all as UQM's.
/// </summary>
[Trait("Topic", "hyperspace")]
public class SphereWalkTests
{
    private static readonly JsonElement Recorded = Golden.Load("starmap").GetProperty("spheres");

    public static IEnumerable<object[]> Scenarios() =>
        Recorded.EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static JsonElement Scenario(string name) =>
        Recorded.EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);

    // The scenario's fleets as the walk's known and actual spheres.
    private static (KnownSphere[] Known, KnownSphere[] Actual) Fleets(JsonElement sc)
    {
        var f = sc.GetProperty("fleets").EnumerateArray().Select(e => e.Ints()).ToList();
        return (f.Select(v => new KnownSphere(v[0], v[1], v[2])).ToArray(),
            f.Select(v => new KnownSphere(v[3], v[4], v[5])).ToArray());
    }

    private static Func<int, bool> Keys(JsonElement sc)
    {
        var ranges = sc.GetProperty("keys").EnumerateArray().Select(e => e.Ints()).ToList();
        return n => ranges.Any(r => n >= r[0] && n <= r[1]);
    }

    private static string Draw(int checks, bool clip, int? white, IEnumerable<KnownSphere> known) =>
        $"checks {checks} clip {clip} white {(white?.ToString() ?? "none")} known "
        + string.Join(" ", known.Select(k => $"[{k.Strength},{k.X},{k.Y}]"));

    private static string Draw(JsonElement d) =>
        Draw(d.GetProperty("checks").GetInt32(), d.GetProperty("clip").GetBoolean(),
            d.GetProperty("white").ValueKind == JsonValueKind.Null ? null : d.GetProperty("white").GetInt32(),
            d.GetProperty("known").EnumerateArray().Select(e => e.Ints()).Select(v => new KnownSphere(v[0], v[1], v[2])));

    // The port's walk, each AnyButtonPress answered by the scenario's keys at its call number, as the recording's
    // draws: each redraw, then the map's own whole draw once the walk has ended.
    private static (List<string> Draws, int Checks) Walk(JsonElement sc)
    {
        var (known, actual) = Fleets(sc);
        var keyAt = Keys(sc);
        var walk = new SphereWalk(known, actual);
        int n = 0;
        var draws = new List<string>();
        while (walk.Next(() => keyAt(++n)) is { } redraw)
            draws.Add(Draw(walk.Checks, !redraw.Whole, redraw.White, walk.Known));
        Assert.True(walk.Done);
        Assert.Equal(n, walk.Checks);
        draws.Add(Draw(walk.Checks, false, null, walk.Known));
        return (draws, walk.Checks);
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void TheWalkIsUqms(string name)
    {
        var sc = Scenario(name);
        var (draws, checks) = Walk(sc);
        var want = sc.GetProperty("walk").EnumerateArray().Select(Draw).ToList();
        for (int i = 0; i < Math.Min(want.Count, draws.Count); ++i)
            Assert.True(want[i] == draws[i], $"{name}, draw {i}: UQM's {want[i]}, the port's {draws[i]}");
        Assert.Equal(want.Count, draws.Count);
        Assert.Equal(sc.GetProperty("checks").GetInt32(), checks);
    }

    [Fact]
    public void TheRecordingCoversTheWalksCases()
    {
        var all = Recorded.EnumerateArray().ToList();
        Assert.True(all.Count >= 20);
        var draws = all.SelectMany(s => s.GetProperty("walk").EnumerateArray()).ToList();
        // Whole draws, repairs with a white sphere and without, a walk cut short, a walk with nothing to do, a
        // sphere shrunk to 0 and several spheres in one walk.
        Assert.Contains(draws, d => !d.GetProperty("clip").GetBoolean());
        Assert.Contains(draws, d => d.GetProperty("clip").GetBoolean() && d.GetProperty("white").ValueKind == JsonValueKind.Number);
        Assert.Contains(draws, d => d.GetProperty("clip").GetBoolean() && d.GetProperty("white").ValueKind == JsonValueKind.Null);
        Assert.Contains(all, s => s.GetProperty("walk").GetArrayLength() == 1);
        Assert.Contains(all, s => s.GetProperty("fleets").EnumerateArray().Any(f => f.Ints()[0] != 0 && f.Ints()[3] == 0));
        Assert.Contains(all, s => s.GetProperty("fleets").GetArrayLength() > 3 && s.GetProperty("keys").GetArrayLength() > 0);
        // A key cutting the walk short: the walk's draws fewer than the same fleets' with no key.
        var moves = Scenario("moves-far").GetProperty("walk").GetArrayLength();
        Assert.True(Scenario("key-at-the-third-check").GetProperty("walk").GetArrayLength() < moves);
        Assert.Equal(moves, Scenario("key-held-throughout").GetProperty("walk").GetArrayLength());
    }

    [Fact]
    public void AFrameIsARedraw()
    {
        // One redraw a frame (question 15): each Frame takes the walk to its next redraw, so the frames' redraws are
        // the walk's with no key, and a key down in a frame cuts the rest short (once the keys held as it opened
        // have come up: none here, the first frame having none).
        var sc = Scenario("several");
        var (known, actual) = Fleets(sc);
        var walk = new SphereWalk(known, actual);
        var frames = new List<string>();
        while (walk.Frame(false) is { } redraw)
            frames.Add(Draw(walk.Checks, !redraw.Whole, redraw.White, walk.Known));
        frames.Add(Draw(walk.Checks, false, null, walk.Known));
        Assert.Equal(Walk(sc).Draws, frames);

        var cut = new SphereWalk(known, actual);
        Assert.NotNull(cut.Frame(false));
        Assert.NotNull(cut.Frame(false));
        Assert.Null(cut.Frame(true));
        Assert.True(cut.Done && cut.Interrupted);
        // Cut short: every tracked sphere at its actual values at once, the untracked one (known strength 0) left.
        Assert.Equal(known.Zip(actual, (k, a) => k.Strength == 0 ? k : a), cut.Known);
    }

    [Fact]
    public void AnUntrackedSphereIsLeftAlone()
    {
        // Known strength 0 (not tracked in this copy): the walk leaves it where it is, whatever the actual sphere.
        var walk = new SphereWalk(new[] { new KnownSphere(0, 1000, 1000) }, new[] { new KnownSphere(300, 4000, 4000) });
        Assert.Null(walk.Next(() => false));
        Assert.Equal(new KnownSphere(0, 1000, 1000), walk.Known[0]);
        Assert.Equal(1, walk.Checks);
    }
}
