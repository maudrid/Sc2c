// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Melee;
using Crateris.Core.Uqm;

namespace Crateris.Core.Tests;

/// <summary>
/// A Super Melee battle's rules as whoever runs it meets them (stage 6d item
/// 2), with plain sheets: the fleets and names, picks asked for and
/// answered between frames, ships crossed out as they die, the end. UQM's
/// own battles are in <see cref="MeleeReplay"/>'s classes.
/// </summary>
[Trait("Topic", "melee")]
public class MeleePickTests
{
    private const int Bottom = MeleeBattle.Bottom, Top = MeleeBattle.Top;
    private const uint Seed = 77;

    private static MeleeBattle Start(MeleeTeam bottom, MeleeTeam top, uint seed = Seed, List<string>? places = null,
        MeleeControl control = MeleeControl.Human) =>
        MeleeBattle.Start(new MeleeSetup(new MeleeSide(control, top), new MeleeSide(control, bottom)), WorldBattleTests.Kit(), seed,
            randomPlaces: places);

    private static MeleeTeam Team(params MeleeShip[] ships) => MeleeTeam.Of("team", ships);

    private static bool Step(MeleeBattle b) => b.Step(_ => BattleInput.None);

    // The side's ship dies in the next frame, as damage leaves one: without crew, its life over.
    private static void Kill(MeleeBattle b, int side)
    {
        var ship = b.Sides[side].Flying!.Ship;
        ship.RaceDesc!.CrewLevel = 0;
        ship.Ship!.LifeSpan = 0;
        ship.Ship.StateFlags |= ElementFlags.NonSolid;
    }

    // Until a side must pick, or the battle is over.
    private static int UntilPick(MeleeBattle b)
    {
        int frames = 0;
        while (b.Picking.Count == 0 && !b.Over)
        {
            Assert.True(++frames < 500, "no pick and no end");
            Step(b);
        }
        return frames;
    }

    private static void Settle(MeleeBattle b, int frames = 20)
    {
        for (int i = 0; i < frames; ++i)
            Assert.True(Step(b));
    }

    [Fact]
    public void TheFleetsAreTheTeamsShipsInTheirSlotsEachRacesCaptainsNamedApart()
    {
        // Sixteen names: with 14 of a race some are drawn again.
        var places = new List<string>();
        var full = MeleeTeam.Of("full", Enumerable.Repeat(MeleeShip.Syreen, MeleeTeam.Slots).ToArray());
        var gaps = MeleeTeam.Empty.With(3, MeleeShip.Vux).With(13, MeleeShip.Syreen);
        var b = Start(full, gaps, places: places);
        Assert.Equal(MeleeTeam.Slots, b.Sides[Bottom].Fleet.Select(f => f.Ship.CaptainsNameIndex).Distinct().Count());
        Assert.All(b.Sides[Bottom].Fleet, f => Assert.InRange(f.Ship.CaptainsNameIndex, 5, 20));
        Assert.Equal(new[] { 3, 13 }, b.Sides[Top].Fleet.Select(f => f.Slot));
        Assert.Equal(new[] { MeleeShip.Vux, MeleeShip.Syreen }, b.Sides[Top].Fleet.Select(f => f.Kind));
        Assert.Null(b.Sides[Top][0]);
        Assert.Equal(MeleeShip.Vux, b.Sides[Top][3]!.Kind);
        Assert.Equal((12 + 13, 12 + 13), (b.Sides[Top].Value, b.Sides[Top].StartingValue));
        Assert.Same(gaps, b.Sides[Top].Team);
        // The names, then the planet, then the arena.
        int names = places.TakeWhile(p => p == "NameCaptain").Count();
        Assert.True(names > MeleeTeam.Slots + 2, "no name was drawn again");
        Assert.Equal("StartMelee", places[names]);
        Assert.Equal("InitGalaxy", places[names + 1]);
        Assert.InRange(b.Planet, 0, 58);
    }

    [Fact]
    public void ASideWithoutShipsIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Start(MeleeTeam.Empty, Team(MeleeShip.Vux)));
        Assert.Throws<ArgumentException>(() => Start(Team(MeleeShip.Vux), MeleeTeam.Empty));
    }

    [Fact]
    public void TheClockSeedsTheHostsBattle()
    {
        var setup = new MeleeSetup(new MeleeSide(MeleeControl.Good, Team(MeleeShip.Vux)), new MeleeSide(MeleeControl.Human, Team(MeleeShip.Orz)));
        long before = Environment.TickCount64;
        var b = MeleeBattle.Start(setup, WorldBattleTests.Kit());
        long after = Environment.TickCount64;
        uint seed = b.Battle.Random.Seed;
        Assert.Contains(Enumerable.Range(0, (int)(after - before) + 1), i =>
            MeleeBattle.Start(setup, WorldBattleTests.Kit(), unchecked((uint)(before + i))).Battle.Random.Seed == seed);
        Assert.True(b.Sides[Top].Computer);
        Assert.False(b.Sides[Bottom].Computer);
    }

    [Fact]
    public void BothSidesPickBeforeTheFirstFrameTheTopFirst()
    {
        var places = new List<string>();
        var b = Start(Team(MeleeShip.Syreen, MeleeShip.Orz), Team(MeleeShip.Vux, MeleeShip.Mycon), places: places);
        Assert.Equal(new[] { Top, Bottom }, b.Picking);
        Assert.Throws<InvalidOperationException>(() => Step(b));
        Assert.All(b.Sides, s => Assert.Null(s.Flying));
        places.Clear();
        // An empty slot, or one that isn't: refused, the side still to pick, nothing drawn.
        Assert.False(b.Pick(Bottom, 5));
        Assert.False(b.Pick(Bottom, -1));
        Assert.False(b.Pick(Bottom, MeleeTeam.Slots));
        Assert.False(b.Battle.Pick(Bottom, b.Sides[Top].Fleet[0].Ship));   // the other side's
        Assert.Equal(new[] { Top, Bottom }, b.Picking);
        // Either may answer first; the ships come in once both have.
        Assert.True(b.Pick(Bottom, 1));
        Assert.False(b.Pick(Bottom, 0));   // it has picked
        Assert.False(b.PickRandom(Bottom));
        Assert.Equal(new[] { Top }, b.Picking);
        Assert.Throws<InvalidOperationException>(() => Step(b));
        Assert.All(b.Sides, s => Assert.Null(s.Flying));
        Assert.Empty(places);
        Assert.True(b.Pick(Top, 0));
        Assert.Empty(b.Picking);
        Assert.Equal(MeleeShip.Orz, b.Sides[Bottom].Flying!.Kind);
        Assert.Equal(MeleeShip.Vux, b.Sides[Top].Flying!.Kind);
        // The random ships of both sides are drawn though neither asked for one, then the ships placed.
        Assert.Equal(new[] { "GetMeleeStarShips", "GetMeleeStarShips", "spawn_ship" }, places.Take(3));
        Assert.Equal(2, places.Count(p => p == "GetMeleeStarShips"));
        Assert.True(Step(b));
        Assert.False(b.Pick(Top, 1));   // nobody picks
    }

    [Fact]
    public void ABattleGivenUpHasNoWinner()
    {
        var b = Start(Team(MeleeShip.Syreen, MeleeShip.Orz), Team(MeleeShip.Mycon));
        b.Pick(Top, 0);
        b.Pick(Bottom, 0);
        Settle(b);
        b.Battle.UninitShips();
        Assert.True(b.Over);
        Assert.Null(b.Winner);
        Assert.Empty(b.Picking);
        // While a side picks, too.
        b = Start(Team(MeleeShip.Syreen, MeleeShip.Orz), Team(MeleeShip.Mycon));
        b.Battle.UninitShips();
        Assert.Equal((true, 0), (b.Over, b.Picking.Count));
        Assert.Null(b.Winner);
        Assert.False(b.Pick(Top, 0));
        Assert.False(b.PickRandom(Bottom));
    }

    [Fact]
    public void ASideThatIsntOneIsRefusedAPick()
    {
        var b = Start(Team(MeleeShip.Syreen), Team(MeleeShip.Mycon));
        foreach (int side in new[] { -1, 2 })
        {
            Assert.False(b.Pick(side, 0));
            Assert.False(b.PickRandom(side));
        }
        Assert.False(b.Pick(Top, -1));
        Assert.False(b.Pick(Top, MeleeTeam.Slots));
        Assert.Equal(new[] { Top, Bottom }, b.Picking);
    }

    [Fact]
    public void AShipIsCrossedOutAsItDiesAndItsSidePicksOnceItsGone()
    {
        var places = new List<string>();
        var b = Start(Team(MeleeShip.Syreen, MeleeShip.Orz), Team(MeleeShip.Mycon), places: places);
        b.Pick(Top, 0);
        b.Pick(Bottom, 0);
        Assert.Equal(12, b.Sides[Bottom].Flying!.Ship.RaceDesc!.CrewLevel);   // a Syreen's 12 of 42
        Settle(b);
        Assert.Equal((13 + 23, false), (b.Sides[Bottom].Value, b.Sides[Bottom][0]!.CrossedOut));
        Kill(b, Bottom);
        Assert.True(Step(b));
        // Dead: crossed out and worth nothing while it still explodes, its side not picking yet.
        Assert.True(b.Sides[Bottom][0]!.CrossedOut);
        Assert.True(b.Sides[Bottom][0]!.Flying);
        Assert.Equal((23, 36), (b.Sides[Bottom].Value, b.Sides[Bottom].StartingValue));
        Assert.Empty(b.Picking);
        UntilPick(b);
        Assert.Equal(new[] { Bottom }, b.Picking);
        Assert.Throws<InvalidOperationException>(() => Step(b));
        Assert.False(b.Pick(Bottom, 0));   // crossed out
        Assert.False(b.Pick(Top, 0));   // not picking
        Assert.Equal(new[] { Bottom }, b.Picking);
        places.Clear();
        Assert.True(b.Pick(Bottom, 1));
        Assert.Empty(places);   // drawn in the frame
        Assert.True(Step(b));
        Assert.Equal(new[] { "GetMeleeStarShips", "GetMeleeStarShips" }, places.Where(p => p == "GetMeleeStarShips"));
        Assert.Equal(MeleeShip.Orz, b.Sides[Bottom].Flying!.Kind);
        Assert.Null(b.Sides[Bottom][0]!.Ship.RaceDesc);
        // The last one dies: the battle is over without a pick, the top's.
        Settle(b);
        Kill(b, Bottom);
        Assert.False(b.Over);
        Assert.Null(b.Winner);
        UntilPick(b);
        Assert.True(b.Over);
        Assert.Empty(b.Picking);
        Assert.Same(b.Sides[Top], b.Winner);
        Assert.Equal(0, b.Sides[Bottom].Value);
    }

    [Fact]
    public void ARandomPickIsAShipLeft()
    {
        var seen = new HashSet<int>();
        for (uint seed = 1; seed <= 12; ++seed)
        {
            var b = Start(Team(MeleeShip.Syreen, MeleeShip.Orz, MeleeShip.Orz), Team(MeleeShip.Mycon), seed);
            b.PickRandom(Top);
            b.Pick(Bottom, 1);
            Settle(b);
            Kill(b, Bottom);
            UntilPick(b);
            Assert.True(b.PickRandom(Bottom));
            Step(b);
            int slot = b.Sides[Bottom].Flying!.Slot;
            Assert.NotEqual(1, slot);
            seen.Add(slot);
        }
        Assert.Equal(new[] { 0, 2 }, seen.Order());
    }

    // Both sides' ships cleared away in one frame: both pick before it, the bottom's first (its element is first in the list).
    [Fact]
    public void TwoShipsGoneInOneFrameBothPickBeforeIt()
    {
        var b = Start(Team(MeleeShip.Syreen, MeleeShip.Orz), Team(MeleeShip.Mycon, MeleeShip.Orz));
        b.Pick(Top, 0);
        b.Pick(Bottom, 0);
        Settle(b);
        Kill(b, Bottom);
        Kill(b, Top);
        Assert.True(Step(b));
        UntilPick(b);
        Assert.Equal(new[] { Bottom, Top }, b.Picking);
        Assert.True(b.Pick(Top, 1));
        Assert.Throws<InvalidOperationException>(() => Step(b));
        Assert.True(b.Pick(Bottom, 1));
        Assert.True(Step(b));
        Assert.All(b.Sides, s => Assert.Equal(1, s.Flying!.Slot));
    }

    [Fact]
    public void BothSidesLastShipsDyingLeaveNoWinner()
    {
        var b = Start(Team(MeleeShip.Syreen), Team(MeleeShip.Mycon));
        b.PickRandom(Top);
        b.PickRandom(Bottom);
        Settle(b);
        Kill(b, Bottom);
        Kill(b, Top);
        UntilPick(b);
        Assert.True(b.Over);
        Assert.Null(b.Winner);
    }

    // The frame that would bring a side's next ship in is the one the other's last ship dies in: whether new_ship asks for a
    // pick is by which is first in the list, the dying ship's counted out before it or not.
    [Theory]
    [InlineData(Bottom)]
    [InlineData(Top)]
    public void TheOthersLastShipDyingInTheSameFrame(int picker)
    {
        int other = 1 - picker;
        var two = Team(MeleeShip.Syreen, MeleeShip.Orz);
        var one = Team(MeleeShip.Mycon);
        var b = Start(picker == Bottom ? two : one, picker == Bottom ? one : two);
        b.Pick(picker, 0);
        b.Pick(other, 0);
        Settle(b);
        Kill(b, picker);
        // The frame before the pick is asked for: the dead ship's element with a frame of its wait left.
        var wreck = b.Sides[picker].Flying!.Ship.Ship!;
        while (!(wreck.LifeSpan == 1 && (wreck.StateFlags & ElementFlags.PlayerShip) == 0))
        {
            Assert.True(Step(b));
            Assert.Empty(b.Picking);
        }
        // It dies in the pick's frame: its life ends in the one stepped now (its crew gone, its life two frames).
        var last = b.Sides[other].Flying!.Ship;
        last.RaceDesc!.CrewLevel = 0;
        last.Ship!.StateFlags |= ElementFlags.FiniteLife | ElementFlags.NonSolid;
        last.Ship.LifeSpan = 1;
        Assert.True(Step(b));
        if (picker == Top)
        {
            // The bottom's ship is first in the list: counted out by the time the top's would pick.
            Assert.Empty(b.Picking);
            Assert.False(Step(b));
            Assert.True(b.Over);
            Assert.False(b.Sides[Top].Fleet[1].Flying);
        }
        else
        {
            Assert.Equal(new[] { Bottom }, b.Picking);
            Assert.True(b.Pick(Bottom, 1));
            Assert.True(Step(b));
            Assert.Equal(1, b.Sides[Bottom].Flying!.Slot);
            UntilPick(b);
            Assert.Empty(b.Picking);
        }
        Assert.True(b.Over);
        Assert.Same(b.Sides[picker], b.Winner);
    }

    // As above, but the other's last ship is a Pkunk with its phoenix, which dies to be reborn: its side isn't out of
    // ships, so the pick is asked for, and the Pkunk comes back, not crossed out, its side picking nothing.
    [Fact]
    public void ARebornPkunkDyingInThePicksFrameIsntItsSidesEnd()
    {
        MeleeBattle b;
        uint seed = 0;
        do
        {
            Assert.True(++seed < 50, "no Pkunk had a phoenix");
            b = Start(Team(MeleeShip.Pkunk), Team(MeleeShip.Syreen, MeleeShip.Orz), seed);
            b.Pick(Top, 0);
            b.Pick(Bottom, 0);
            Settle(b);
        } while (!b.Sides[Bottom].Flying!.Ship.RebirthPending!());
        Kill(b, Top);
        var wreck = b.Sides[Top].Flying!.Ship.Ship!;
        while (!(wreck.LifeSpan == 1 && (wreck.StateFlags & ElementFlags.PlayerShip) == 0))
            Assert.True(Step(b));
        var pkunk = b.Sides[Bottom].Flying!.Ship;
        // Killed as the frame ends, as a shot kills it: its phoenix has already had its step.
        var postprocess = pkunk.Ship!.PostprocessFunc;
        pkunk.Ship.PostprocessFunc = e =>
        {
            e.PostprocessFunc = postprocess;
            pkunk.RaceDesc!.CrewLevel = 0;
            e.StateFlags |= ElementFlags.NonSolid;
            e.LifeSpan = 0;
        };
        Assert.True(Step(b));
        Assert.True(pkunk.RebirthPending!());
        Assert.Equal(new[] { Top }, b.Picking);
        Assert.True(b.Pick(Top, 1));
        for (int i = 0; i < 60; ++i)
        {
            Assert.True(Step(b));
            Assert.Empty(b.Picking);
        }
        Assert.False(b.Sides[Bottom].Fleet[0].CrossedOut);
        Assert.Equal(8, pkunk.RaceDesc!.CrewLevel);
        Assert.Equal(MeleeShip.Orz, b.Sides[Top].Flying!.Kind);
    }

    // Row B5: a dead ship's shot and a rock found touching, the dead ship's element (after them in the list) cleaned up as
    // the elements after them are stepped: the shot has no collision any more, which UQM calls and crashes. Only the rock's is.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADeadShipsShotClearedAsItTouchesARock(bool shotFirst)
    {
        var b = Start(Team(MeleeShip.Syreen, MeleeShip.Orz), Team(MeleeShip.Mycon));
        b.PickRandom(Top);
        b.Pick(Bottom, 0);
        Settle(b);
        Kill(b, Bottom);
        var dead = b.Sides[Bottom].Flying!.Ship;
        do
            Assert.True(Step(b));
        while (dead.Ship!.LifeSpan > 0);   // its explosion's last frame
        var list = b.Battle.List;
        Element Rock(int x, short velocity)
        {
            var e = list.Alloc()!;
            e.PlayerNr = Battle.NeutralPlayerNum;
            e.MassPoints = 3;
            e.LifeSpan = Battle.NormalLife;
            e.Current.FrameArray = b.Battle.Arena.Asteroid;
            e.Current.Frame = b.Battle.Arena.Asteroid[0];
            e.Current.X = (short)x;
            e.Current.Y = 400;
            e.Next = e.Current;
            e.Velocity.SetComponents((short)Velocity.WorldToVelocity(velocity), 0);
            Battle.InitIntersectStartPoint(e);
            Battle.InitIntersectEndPoint(e);
            Battle.InitIntersectFrame(e);
            return e;
        }
        // The first moves onto the second, touching it partway through the frame.
        Element first = Rock(400, 64), second = Rock(400 + Battle.DisplayToWorld(18), 0);
        var (shot, rock) = shotFirst ? (first, second) : (second, first);
        shot.PlayerNr = Bottom;
        shot.Parent = dead;
        int shots = 0, rocks = 0;
        shot.CollisionFunc = (_, _, _, _) => ++shots;
        rock.CollisionFunc = (_, _, other, _) => rocks += other == shot ? 1 : 100;
        list.Insert(second, list.Head);
        list.Insert(first, list.Head);
        Assert.True(Step(b));
        Assert.Null(shot.CollisionFunc);
        Assert.Equal((0, 1), (shots, rocks));
    }

    [Fact]
    public void NobodyRetreatsJoinsOrLeaves()
    {
        var b = Start(Team(MeleeShip.Syreen), Team(MeleeShip.Mycon));
        b.PickRandom(Top);
        b.PickRandom(Bottom);
        Settle(b);
        for (int i = 0; i < 100; ++i)
            Assert.True(b.Step(_ => BattleInput.Escape));
        Assert.All(b.Sides, s => Assert.True(s.Flying!.Ship.RaceDesc!.CrewLevel > 0 && !b.Battle.RunningAway(s.Flying.Ship)));
        var orz = Start(Team(MeleeShip.Orz), Team(MeleeShip.Mycon)).Sides[Bottom].Fleet[0].Ship;
        Assert.Throws<InvalidOperationException>(() => b.Battle.Join(orz));
        Assert.Throws<InvalidOperationException>(() => b.Battle.Leave(b.Sides[Bottom].Flying!.Ship));
        Assert.Equal(BattleZoom.Smooth, b.Battle.Zoom);
        Assert.Equal(ArenaSize.Uqm, b.Battle.Size);
    }

    [Fact]
    public void TheComputersSidesFlyThemselvesTheOthersByTheirKeys()
    {
        var b = Start(Team(MeleeShip.Syreen), Team(MeleeShip.Mycon));
        b.PickRandom(Top);
        b.PickRandom(Bottom);
        var asked = new List<int>();
        b.Step(side => { asked.Add(side); return BattleInput.None; });
        Assert.Equal(new[] { Bottom, Top }, asked);
        foreach (var (control, rating) in new[] { (MeleeControl.Standard, CyborgRating.Standard), (MeleeControl.Good, CyborgRating.Good),
                     (MeleeControl.Awesome, CyborgRating.Awesome) })
        {
            asked.Clear();
            b.Sides[Top].Control = control;   // a guest gone, its side the computer's
            b.Step(side => { asked.Add(side); return BattleInput.None; });
            Assert.Equal(new[] { Bottom }, asked);
            Assert.Equal(rating, b.Sides[Top].Flying!.Ship.Rating);
        }
    }

    // The branches melee takes in the ships' code: the VUX comes in beside its enemy and facing it, if there is one.
    [Fact]
    public void AVuxWarpsInBesideItsEnemy()
    {
        for (uint seed = 1; seed <= 20; ++seed)
        {
            var places = new List<string>();
            var b = Start(Team(MeleeShip.Orz), Team(MeleeShip.Vux), seed, places);
            b.PickRandom(Top);
            b.PickRandom(Bottom);
            places.Clear();
            Step(b);
            Assert.Contains("vux_preprocess", places);
            var vux = b.Sides[Top].Flying!.Ship;
            var enemy = b.Sides[Bottom].Flying!.Ship.Ship!;
            Assert.True(Math.Abs(b.Battle.WrapDeltaX(vux.Ship!.Current.X - enemy.Current.X)) <= 1664 / 2 + 4, $"seed {seed}: far off");
            Assert.True(Math.Abs(b.Battle.WrapDeltaY(vux.Ship.Current.Y - enemy.Current.Y)) <= 1664 / 2 + 4, $"seed {seed}: far off");
            Assert.Null(vux.RaceDesc!.Preprocess);
            Assert.Null(vux.Ship.Target);
        }
    }
}
