// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;

namespace Crateris.Core.Tests;

/// <summary>
/// Super Melee's battles (stage 6d item 2) against UQM's own
/// (tests/golden/battle-melee.json, recorded by
/// tools/extract/golden/battle.c built for melee: melee.c's StartMelee and
/// pickmele.c in UQM's battle engine): each made from its seed, controls
/// and teams, its picks answered as UQM's players and computers made them,
/// and every frame compared (<see cref="BattleReplay"/>). A class for each
/// group of battles, so they run side by side.
/// </summary>
internal static class MeleeReplay
{
    private static readonly Lazy<JsonElement> File = new(() => Golden.Load("battle-melee"));

    public static JsonElement Reference => File.Value;

    public static IEnumerable<object[]> Names(Func<string, bool> which) =>
        BattleReplay.Names("battle-melee").Where(n => which((string)n[0]));

    public static JsonElement Recorded(string name) => BattleReplay.Recorded(Reference, name);

    /// <summary>The setup a recorded battle was started from: its side 0 the setup screen's bottom.</summary>
    public static MeleeSetup Setup(JsonElement input)
    {
        MeleeSide Side(int side) => new(input.GetProperty("control")[side].GetString() switch
        {
            null => MeleeControl.Human,
            "standard" => MeleeControl.Standard,
            "good" => MeleeControl.Good,
            "awesome" => MeleeControl.Awesome,
            var other => throw new InvalidDataException($"a control {other}"),
        }, MeleeTeam.Of($"side {side}", input.GetProperty("fleets")[side].EnumerateArray()
            .Select(s => s.GetString() is { } id ? MeleeShips.Of(id)!.Value : MeleeShip.None).ToArray()));
        return new MeleeSetup(Top: Side(MeleeBattle.Top), Bottom: Side(MeleeBattle.Bottom));
    }

    /// <summary>
    /// A recorded battle replayed to its end, its picks, values and end compared too. Its picks are given to the
    /// battle, or, with <paramref name="byKeys"/>, made by it: called before each frame, with each picking side's
    /// tries and the ticks UQM's picks took.
    /// </summary>
    public static MeleeBattle Run(string name, Action<MeleeBattle>? eachFrame = null,
        Action<MeleeBattle, IReadOnlyList<(int Side, int[] Tries)>, int>? byKeys = null)
    {
        var recorded = Recorded(name);
        var input = recorded.GetProperty("input");
        var places = new List<string>();
        var zoom = input.TryGetProperty("zoom", out var z) && z.GetString() == "step" ? BattleZoom.Step : BattleZoom.Smooth;
        var melee = MeleeBattle.Start(Setup(input), BattleReplay.Kit.Value, input.GetProperty("seed").GetUInt32(), zoom, places);
        Assert.Equal(recorded.GetProperty("planet").GetInt32(), melee.Planet);
        for (int side = 0; side < 2; ++side)
        {
            // [slot, SpeciesID, cost, captain's name].
            Assert.Equal(recorded.GetProperty("fleets")[side].EnumerateArray().Select(f => (f[0].GetInt32(), f[2].GetInt32(), f[3].GetInt32())),
                melee.Sides[side].Fleet.Select(f => (f.Slot, f.Cost, (int)f.Ship.CaptainsNameIndex)));
            Assert.Equal(melee.Sides[side].Fleet.Sum(f => f.Cost), melee.Sides[side].StartingValue);
        }

        var picks = recorded.GetProperty("picks").EnumerateArray().ToList();
        int made = 0;
        var taken = new List<(int Side, int Slot)>();
        void AnswerPicks(int frame)
        {
            var want = new List<(int Side, int[] Tries, int Slot)>();
            int ticks = 0;
            for (; made < picks.Count && picks[made][0].GetInt32() == frame; ++made)
            {
                Assert.Equal(picks[made][2].Ints(), melee.Sides.Select(s => s.Value));
                // The time to the pick, in UQM's 840ths of a second, where a computer's side picked.
                if (picks[made][4].EnumerateArray().Any(p => melee.Sides[p[0].GetInt32()].Control is not MeleeControl.Human))
                    Assert.Equal(MeleeBattle.ComputerPickTime, TimeSpan.FromSeconds(picks[made][3].GetInt32() / 840.0));
                ticks = picks[made][3].GetInt32();
                want.AddRange(picks[made][4].EnumerateArray().Select(p => (p[0].GetInt32(), p[1].Ints(), p[2].GetInt32())));
            }
            if (frame == 0)
                want = want.OrderByDescending(p => p.Side).ToList();   // both at once in UQM's, the top's first
            Assert.True(want.Select(p => p.Side).SequenceEqual(melee.Picking),
                $"{name} frame {frame}: sides [{string.Join(",", melee.Picking)}] pick, UQM's [{string.Join(",", want.Select(p => p.Side))}]");
            if (byKeys is not null)
            {
                byKeys(melee, want.Select(p => (p.Side, p.Tries)).ToList(), ticks);
                Assert.Empty(melee.Picking);
                taken.AddRange(want.Select(p => (p.Side, p.Slot)));
                return;
            }
            foreach (var (side, tries, slot) in want)
            {
                foreach (int refused in tries[..^1])
                {
                    Assert.False(melee.Pick(side, refused), $"{name} frame {frame}: side {side} picked slot {refused}, which UQM refuses");
                    Assert.Contains(side, melee.Picking);
                }
                Assert.True(tries[^1] < 0 ? melee.PickRandom(side) : melee.Pick(side, tries[^1]), $"{name} frame {frame}: side {side}'s pick refused");
                Assert.DoesNotContain(side, melee.Picking);
                taken.Add((side, slot));
            }
        }

        AnswerPicks(0);
        void CheckTaken()
        {
            foreach (var (side, slot) in taken)
                Assert.Equal(slot, melee.Sides[side].Flying?.Slot);
            taken.Clear();
        }
        var ratings = melee.Sides.Select(s => s.Control switch
        {
            MeleeControl.Standard => CyborgRating.Standard,
            MeleeControl.Good => CyborgRating.Good,
            MeleeControl.Awesome => (CyborgRating?)CyborgRating.Awesome,
            _ => null,
        }).ToList();
        BattleReplay.Frames(Reference, name, melee.Battle, places, colours: true, ratings, _ =>
        {
            CheckTaken();
            eachFrame?.Invoke(melee);
        }, AnswerPicks);

        Assert.Equal(picks.Count, made);
        Assert.Equal(recorded.GetProperty("ended").GetBoolean(), melee.Over);
        if (melee.Over)
            Assert.Empty(melee.Picking);
        var over = recorded.GetProperty("over").EnumerateArray().ToList();
        for (int side = 0; side < 2; ++side)
        {
            Assert.Equal(over[side][0].GetInt32(), melee.Sides[side].Value);
            Assert.Equal(over[side][1].Ints(), melee.Sides[side].Fleet.Where(f => !f.CrossedOut).Select(f => f.Slot));
        }
        var left = Enumerable.Range(0, 2).Where(side => over[side][1].GetArrayLength() > 0).ToList();
        Assert.Equal(melee.Over && left.Count == 1 ? melee.Sides[left[0]] : null, melee.Winner);
        Assert.Equal(recorded.GetProperty("crew_floating").GetInt32(),
            melee.Battle.List.Elements.Count(e => (e.StateFlags & ElementFlags.CrewObject) != 0));
        return melee;
    }

    public static bool Rated(string name, string rating) => name.StartsWith(rating + "-");
}

/// <summary>Every race ship, fleet against fleet, the computer's at Standard on both sides.</summary>
[Trait("Topic", "melee")]
public class MeleeStandardBattleTests
{
    public static IEnumerable<object[]> Battles() => MeleeReplay.Names(n => MeleeReplay.Rated(n, "standard"));

    [ContentTheory]
    [MemberData(nameof(Battles))]
    public void TheBattleIsUqms(string name) => MeleeReplay.Run(name);
}

/// <summary>Every race ship, fleet against fleet, the computer's at Good on both sides.</summary>
[Trait("Topic", "melee")]
public class MeleeGoodBattleTests
{
    public static IEnumerable<object[]> Battles() => MeleeReplay.Names(n => MeleeReplay.Rated(n, "good"));

    [ContentTheory]
    [MemberData(nameof(Battles))]
    public void TheBattleIsUqms(string name) => MeleeReplay.Run(name);
}

/// <summary>Every race ship, fleet against fleet, the computer's at Awesome on both sides.</summary>
[Trait("Topic", "melee")]
public class MeleeAwesomeBattleTests
{
    public static IEnumerable<object[]> Battles() => MeleeReplay.Names(n => MeleeReplay.Rated(n, "awesome"));

    [ContentTheory]
    [MemberData(nameof(Battles))]
    public void TheBattleIsUqms(string name) => MeleeReplay.Run(name);
}

/// <summary>A fleet of 14 played out against 14.</summary>
[Trait("Topic", "melee")]
public class MeleeFourteenBattleTests
{
    [ContentFact]
    public void TheBattleIsUqms()
    {
        var melee = MeleeReplay.Run("fourteen");
        Assert.All(melee.Sides[MeleeBattle.Bottom].Fleet, f => Assert.True(f.CrossedOut));
        Assert.Equal(MeleeTeam.Slots, melee.Sides[MeleeBattle.Bottom].Fleet.Count);
        Assert.Same(melee.Sides[MeleeBattle.Top], melee.Winner);
    }
}

/// <summary>The other recorded battles: the Pkunk's phoenix, the Slylandro's dodging, two ships dying in one frame, scripted picks.</summary>
[Trait("Topic", "melee")]
public class MeleePicksBattleTests
{
    public static IEnumerable<object[]> Battles() => MeleeReplay.Names(n =>
        n is not ("fourteen" or "gone-shot") && !new[] { "standard", "good", "awesome" }.Any(r => MeleeReplay.Rated(n, r)));

    [ContentTheory]
    [MemberData(nameof(Battles))]
    public void TheBattleIsUqms(string name) => MeleeReplay.Run(name);

    [Fact]
    public void EveryShipIsInABattleAtEachRating()
    {
        foreach (string rating in new[] { "standard", "good", "awesome" })
        {
            var inputs = MeleeReplay.Names(n => MeleeReplay.Rated(n, rating))
                .Select(n => MeleeReplay.Recorded((string)n[0]).GetProperty("input")).ToList();
            Assert.All(inputs, i => Assert.Equal(new[] { rating, rating }, i.GetProperty("control").EnumerateArray().Select(c => c.GetString())));
            Assert.Equal(MeleeShips.All.Select(s => s.Id()).Order(), inputs.SelectMany(i => i.GetProperty("fleets").EnumerateArray())
                .SelectMany(f => f.EnumerateArray()).Select(s => s.GetString()).OfType<string>().Order());
        }
    }

    /// <summary>
    /// UQM's own code crashes in the frame after this battle's last: a dead
    /// ship's shot, found touching a ship before the elements after them
    /// were stepped, has lost its collision_func as the dead ship's element
    /// was cleaned up (cleanup_dead_ship) by the time UQM calls it. The
    /// port's battle goes on, to its end.
    /// </summary>
    [ContentFact]
    public void ADeadShipsShotWithoutACollisionDoesntStopTheBattle()
    {
        var melee = MeleeReplay.Run("gone-shot");
        Assert.False(melee.Over);
        int frames = 0;
        while (!melee.Over && ++frames < 20000)
        {
            foreach (int side in melee.Picking)
                Assert.True(melee.PickRandom(side));
            melee.Step(_ => BattleInput.None);
        }
        Assert.True(melee.Over);
    }
}
